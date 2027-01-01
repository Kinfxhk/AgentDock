using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;
using AgentDock.Windows.Services;
using AgentDock.Windows.Themes;
using Forms = System.Windows.Forms;

namespace AgentDock.Windows.State;

public sealed class DockViewModel : IDisposable
{
    public const int MaxRailSlots = 11;

    public ConfigStore ConfigStore { get; } = new();
    public AppDiscoveryService DiscoveryService { get; } = new();
    public AppIconService IconService { get; } = new();
    public RoutingService RoutingService { get; } = new();
    public WindowFitService WindowFitService { get; } = new();
    public GlobalHotKeyService HotKeyService { get; } = new();
    public StartupService StartupService { get; } = new();
    public WorkspaceMonitor WorkspaceMonitor { get; } = new();
    public LocalServiceProbe ServiceProbe { get; } = new();
    public NamedPipeEventServer PipeServer { get; } = new();

    public AgentDockConfig Config { get; private set; }
    public string? ConfigLoadWarning { get; private set; }

    public HashSet<string> RunningProcesses { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    public string? ForegroundProcess { get; private set; }
    public string? BouncingSlotId { get; private set; }

    public ActiveDrawerKind ActiveDrawer { get; private set; } = ActiveDrawerKind.None;
    public string? ResumeSlotId { get; private set; }
    public double DrawerAnchorNormalizedY { get; private set; } = 0.08;
    public StagedDropItem? StagedDrop { get; set; }

    public bool IsGivingWay { get; private set; }
    public int GiveWaySecondsRemaining { get; private set; }
    public string? ToastMessage { get; private set; }

    public List<WorkItem> WorkItems { get; } = new();
    public List<LocalServiceStatus> ServiceStatuses { get; private set; } = new();
    public List<InstalledAppInfo> InstalledApps { get; private set; } = new();
    public bool IsPipeListening { get; private set; }
    public bool StartWithWindowsEnabled { get; private set; }

    private readonly DispatcherTimer _periodicTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _giveWayTimer;
    private readonly Dispatcher _dispatcher;

    public event Action? StateUpdated;
    public event Action? PresenceUpdated;
    public event Action? DiagnosticsUpdated;
    public event Action? ToastUpdated;
    public event Action? LayoutUpdated;
    public event Action<ActiveDrawerKind, double>? DrawerChanged;
    public event Action<bool>? GiveWayChanged;
    public event Action<int>? OpenSettingsRequested;

    public DockViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;

        ConfigLoadResult loaded = ConfigStore.LoadDetailed();
        switch (loaded.Status)
        {
            case ConfigLoadStatus.Loaded when loaded.Config is not null:
                if (!loaded.Config.HasCompletedInitialDiscovery && loaded.Config.Slots.Count == 0)
                {
                    loaded.Config.Slots = AppDiscoveryService.DiscoverInitialSlots();
                    loaded.Config.HasCompletedInitialDiscovery = true;
                    ConfigStore.Save(loaded.Config);
                }
                Config = loaded.Config;
                break;

            case ConfigLoadStatus.Missing:
                var fresh = new AgentDockConfig
                {
                    Slots = AppDiscoveryService.DiscoverInitialSlots(),
                    HasCompletedInitialDiscovery = true
                };
                ConfigStore.Save(fresh);
                Config = fresh;
                break;

            default:
                Config = new AgentDockConfig
                {
                    Slots = AppDiscoveryService.DiscoverInitialSlots(),
                    HasCompletedInitialDiscovery = false
                };
                ConfigLoadWarning = $"設定檔讀取失敗（{loaded.ErrorMessage}），為保護原有設定未有自動覆寫。";
                break;
        }

        StartWithWindowsEnabled = Services.StartupService.IsEnabled();
        InstalledApps = AppDiscoveryService.ScanInstalledApplications();

        _periodicTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _periodicTimer.Tick += async (_, _) => await RefreshLiveDiagnosticsAsync();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastMessage = null;
            ToastUpdated?.Invoke();
        };

        _giveWayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _giveWayTimer.Tick += (_, _) =>
        {
            GiveWaySecondsRemaining--;
            if (GiveWaySecondsRemaining <= 0)
            {
                _giveWayTimer.Stop();
                IsGivingWay = false;
                GiveWaySecondsRemaining = 0;
                GiveWayChanged?.Invoke(false);
            }
            PresenceUpdated?.Invoke();
        };
    }

    // Computed Theme & Concentric Geometry
    public DockThemeId ThemeId => ThemeRegistry.FromRawId(Config.ThemeId);
    public DockThemePalette Palette => ThemeRegistry.GetPalette(ThemeId);
    public RailSizePreset SizePreset => Config.SizePreset;
    public double EffectiveSeamInset => Math.Clamp(Config.SeamInset, 4, 24);
    public double EffectiveOuterCornerRadius => Math.Clamp(SizePreset.OuterCornerRadius() + Config.CornerRadiusDelta, 18, 38);
    public double EffectiveInnerCornerRadius => Math.Max(10, EffectiveOuterCornerRadius - 10);
    public double EffectiveDrawerCornerRadius => Math.Clamp(24 + Config.CornerRadiusDelta * 0.5, 16, 30);
    public double EffectiveFitMargin => SizePreset.RailWidth() + EffectiveSeamInset + 10;
    public bool CanUndoWindowFit => WindowFitService.CanUndo;

    public List<DockSlot> RailSlots => Config.Slots.Where(s => s.IsPinnedToRail).ToList();
    public List<DockSlot> RailAgentSlots => RailSlots.Where(s => s.Group == DockGroup.Agents).ToList();
    public List<DockSlot> RailStudioSlots => RailSlots.Where(s => s.Group == DockGroup.Studio).ToList();
    public List<DockSlot> RailCustomSlots => RailSlots.Where(s => s.Group == DockGroup.Custom).ToList();
    public List<DockSlot> LibrarySlots => Config.Slots.Where(s => !s.IsPinnedToRail).ToList();

    public List<WorkItem> HumanAttentionItems => WorkItems
        .Where(w => w.State == WorkStateKind.WaitingForHuman)
        .OrderByDescending(w => w.UpdatedAt)
        .ToList();

    public List<WorkItem> ActionableErrorItems => WorkItems
        .Where(w => w.State == WorkStateKind.ActionableError)
        .OrderByDescending(w => w.UpdatedAt)
        .ToList();

    public List<WorkItem> RecentCompletedItems => WorkItems
        .Where(w => w.State == WorkStateKind.Completed)
        .OrderByDescending(w => w.IsWatched)
        .ThenByDescending(w => w.UpdatedAt)
        .ToList();

    public List<WorkItem> RunningWorkItems => WorkItems
        .Where(w => w.State == WorkStateKind.Running)
        .OrderByDescending(w => w.UpdatedAt)
        .ToList();

    public int AttentionCount => HumanAttentionItems.Count;

    public bool IsRunning(DockSlot slot)
    {
        if (slot.Destination.Kind != DestinationKind.NativeApp) return false;
        string? proc = GetEffectiveProcessName(slot);
        return !string.IsNullOrEmpty(proc) && RunningProcesses.Contains(proc);
    }

    public bool IsForeground(DockSlot slot)
    {
        if (slot.Destination.Kind != DestinationKind.NativeApp) return false;
        string? proc = GetEffectiveProcessName(slot);
        return !string.IsNullOrEmpty(proc) && string.Equals(ForegroundProcess, proc, StringComparison.OrdinalIgnoreCase);
    }

    public bool HasAttention(DockSlot slot) => HumanAttentionItems.Any(item => MatchesSlot(item, slot));
    public bool HasError(DockSlot slot) => ActionableErrorItems.Any(item => MatchesSlot(item, slot));

    private static string? GetEffectiveProcessName(DockSlot slot)
    {
        if (!string.IsNullOrWhiteSpace(slot.Destination.ProcessName)) return slot.Destination.ProcessName;
        if (!string.IsNullOrWhiteSpace(slot.Destination.AppPath)) return Path.GetFileNameWithoutExtension(slot.Destination.AppPath);
        return null;
    }

    private static bool MatchesSlot(WorkItem item, DockSlot slot)
    {
        if (!string.IsNullOrWhiteSpace(item.AppId))
        {
            if (string.Equals(item.AppId, slot.Destination.AppId, StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.AppId, slot.Destination.ProcessName, StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.AppId, slot.Id, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return string.Equals(item.AppDisplayName, slot.CanonicalName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.AppDisplayName, slot.DisplayLabel, StringComparison.OrdinalIgnoreCase);
    }

    public void StartServices(IntPtr railHwnd)
    {
        WorkspaceMonitor.StateChanged += (running, fg) =>
        {
            _dispatcher.BeginInvoke(() =>
            {
                RunningProcesses = new HashSet<string>(running, StringComparer.OrdinalIgnoreCase);
                ForegroundProcess = fg;
                PresenceUpdated?.Invoke();
            });
        };
        WorkspaceMonitor.Start();

        PipeServer.EventReceived += evt =>
        {
            _dispatcher.BeginInvoke(() => IngestExternalEvent(evt));
        };
        PipeServer.ListenStateChanged += listening =>
        {
            _dispatcher.BeginInvoke(() =>
            {
                IsPipeListening = listening;
                StateUpdated?.Invoke();
            });
        };
        if (Config.EnableNamedPipeServer)
        {
            PipeServer.Start();
        }

        HotKeyService.Attach(railHwnd);
        HotKeyService.HotKeyPressed += action => _dispatcher.BeginInvoke(() => HandleHotKey(action));
        ReregisterHotKeys();

        _ = RefreshLiveDiagnosticsAsync();
        _periodicTimer.Start();
    }

    public void StopServices()
    {
        _periodicTimer.Stop();
        _toastTimer.Stop();
        _giveWayTimer.Stop();
        WorkspaceMonitor.Stop();
        PipeServer.Stop();
        HotKeyService.Detach();
    }

    public void Persist()
    {
        if (ConfigLoadWarning is null)
        {
            ConfigStore.Save(Config);
        }
    }

    // Monitor Selection (Strictly Screen.Bounds, NEVER WorkingArea!)
    public Forms.Screen GetTargetScreen()
    {
        Forms.Screen[] all = Forms.Screen.AllScreens;
        if (!string.IsNullOrWhiteSpace(Config.PreferredDisplayName))
        {
            Forms.Screen? match = all.FirstOrDefault(s =>
                string.Equals(s.DeviceName, Config.PreferredDisplayName, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        return Forms.Screen.PrimaryScreen ?? all[0];
    }

    public static List<MonitorOption> GetAvailableMonitors()
    {
        Forms.Screen[] all = Forms.Screen.AllScreens;
        var list = new List<MonitorOption>
        {
            new() { DeviceName = string.Empty, DisplayTitle = "主顯示器（自動跟隨）", IsPrimary = true }
        };

        for (int i = 0; i < all.Length; i++)
        {
            Forms.Screen s = all[i];
            string primaryTag = s.Primary ? " · 主螢幕" : string.Empty;
            list.Add(new MonitorOption
            {
                DeviceName = s.DeviceName,
                DisplayTitle = $"顯示器 {i + 1} ({s.Bounds.Width}×{s.Bounds.Height}){primaryTag}",
                IsPrimary = s.Primary
            });
        }
        return list;
    }

    // Rail Click & Drawer Actions
    public void HandleSlotPrimaryClick(DockSlot slot, double anchorNormalizedY)
    {
        if (IsForeground(slot))
        {
            OpenResumeDrawer(slot, anchorNormalizedY);
            return;
        }

        if (Config.EnableLaunchBounce && slot.Destination.Kind == DestinationKind.NativeApp && !IsRunning(slot))
        {
            BouncingSlotId = slot.Id;
            StateUpdated?.Invoke();
            var clearTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(680) };
            clearTimer.Tick += (_, _) =>
            {
                clearTimer.Stop();
                if (BouncingSlotId == slot.Id)
                {
                    BouncingSlotId = null;
                    StateUpdated?.Invoke();
                }
            };
            clearTimer.Start();
        }

        CloseDrawer();
        string? err = Services.RoutingService.OpenSlot(slot, Config.PreferredTerminal);
        if (!string.IsNullOrEmpty(err))
        {
            ShowToast(err);
        }
    }

    public void OpenResumeDrawer(DockSlot slot, double anchorNormalizedY = 0.5)
    {
        if (ActiveDrawer == ActiveDrawerKind.Resume && ResumeSlotId == slot.Id)
        {
            CloseDrawer();
            return;
        }
        ResumeSlotId = slot.Id;
        ActiveDrawer = ActiveDrawerKind.Resume;
        DrawerAnchorNormalizedY = anchorNormalizedY;
        DrawerChanged?.Invoke(ActiveDrawer, anchorNormalizedY);
        StateUpdated?.Invoke();
    }

    public void ToggleDrawer(ActiveDrawerKind kind, double anchorNormalizedY = 0.08)
    {
        if (ActiveDrawer == kind)
        {
            CloseDrawer();
        }
        else
        {
            ActiveDrawer = kind;
            DrawerAnchorNormalizedY = anchorNormalizedY;
            DrawerChanged?.Invoke(kind, anchorNormalizedY);
            StateUpdated?.Invoke();
            if (kind is ActiveDrawerKind.Inbox or ActiveDrawerKind.More)
            {
                _ = RefreshLiveDiagnosticsAsync();
            }
        }
    }

    public void CloseDrawer()
    {
        if (ActiveDrawer == ActiveDrawerKind.None) return;
        ActiveDrawer = ActiveDrawerKind.None;
        ResumeSlotId = null;
        DrawerChanged?.Invoke(ActiveDrawerKind.None, DrawerAnchorNormalizedY);
        StateUpdated?.Invoke();
    }

    public void HandleHotKey(DockHotKeyAction action)
    {
        switch (action)
        {
            case DockHotKeyAction.JumpInbox:
                List<WorkItem> waiting = HumanAttentionItems;
                if (waiting.Count == 1)
                {
                    WorkItem only = waiting[0];
                    bool routeSafe = string.IsNullOrWhiteSpace(only.RouteUrl) || Services.RoutingService.IsAutoJumpSafeUrl(only.RouteUrl);
                    if (routeSafe)
                    {
                        Services.RoutingService.OpenWorkItem(only, Config.Slots);
                        ShowToast($"已跳轉至：{only.Title}");
                        return;
                    }
                }
                ToggleDrawer(ActiveDrawerKind.Inbox, 0.08);
                break;

            case DockHotKeyAction.QuickPalette:
                ToggleDrawer(ActiveDrawerKind.QuickPalette, 0.5);
                break;

            case DockHotKeyAction.GiveWay:
                TriggerGiveWay(5);
                break;

            case DockHotKeyAction.FitWindow:
                FitFrontWindowBesideRail();
                break;
        }
    }

    public bool HandleNumericShortcut(int digit)
    {
        int index = digit - 1;
        if (index < 0 || index > 8) return false;

        if (ActiveDrawer == ActiveDrawerKind.Inbox)
        {
            List<WorkItem> combined = HumanAttentionItems
                .Concat(ActionableErrorItems)
                .Concat(RecentCompletedItems)
                .ToList();
            if (index >= combined.Count) return false;
            WorkItem target = combined[index];
            CloseDrawer();
            Services.RoutingService.OpenWorkItem(target, Config.Slots);
            return true;
        }

        if (ActiveDrawer == ActiveDrawerKind.Resume && !string.IsNullOrEmpty(ResumeSlotId))
        {
            (List<PinnedWorkDestination> pins, List<WorkItem> liveWork) = GetResumeDestinations(ResumeSlotId);
            if (index < pins.Count)
            {
                DockSlot? slot = Config.Slots.FirstOrDefault(s => s.Id == ResumeSlotId);
                CloseDrawer();
                Services.RoutingService.OpenPinnedWork(pins[index], slot);
                return true;
            }
            int workIdx = index - pins.Count;
            if (workIdx >= 0 && workIdx < liveWork.Count)
            {
                CloseDrawer();
                Services.RoutingService.OpenWorkItem(liveWork[workIdx], Config.Slots);
                return true;
            }
        }

        return false;
    }

    public (List<PinnedWorkDestination> Pins, List<WorkItem> LiveWork) GetResumeDestinations(string slotId)
    {
        DockSlot? slot = Config.Slots.FirstOrDefault(s => s.Id == slotId);
        List<PinnedWorkDestination> pins = Config.PinnedWork.Where(p => p.SlotId == slotId).ToList();
        List<WorkItem> live = slot is null
            ? new List<WorkItem>()
            : WorkItems.Where(w => MatchesSlot(w, slot)).OrderByDescending(w => w.UpdatedAt).ToList();
        return (pins, live);
    }

    // Safe 3-Tier Drag-and-Drop Staging
    public void StageDrop(IReadOnlyList<string> filePaths, string? droppedText, DockSlot targetSlot, double anchorNormalizedY)
    {
        bool canOpenDirectly = targetSlot.Destination.Kind == DestinationKind.NativeApp && filePaths.Count > 0;
        string? warning = filePaths.Count > 0
            ? "只會引用本機路徑或由你確認開啟，絕不會自動上傳至雲端模型；如目標為遠端工作站，請先確認對應專案路徑。"
            : null;

        StagedDrop = new StagedDropItem
        {
            TargetSlot = targetSlot,
            FilePaths = filePaths.ToList(),
            DroppedText = droppedText,
            PromptNote = droppedText ?? string.Empty,
            CanOpenDirectly = canOpenDirectly,
            WarningMessage = warning
        };

        ActiveDrawer = ActiveDrawerKind.DropStaging;
        DrawerAnchorNormalizedY = anchorNormalizedY;
        DrawerChanged?.Invoke(ActiveDrawerKind.DropStaging, anchorNormalizedY);
        StateUpdated?.Invoke();
    }

    public void ConfirmDropOpenDirectly()
    {
        StagedDropItem? drop = StagedDrop;
        if (drop is null) return;
        string? err = Services.RoutingService.OpenFilesWithSlot(drop.FilePaths, drop.TargetSlot);
        StagedDrop = null;
        CloseDrawer();
        ShowToast(err ?? $"已用 {drop.TargetSlot.DisplayLabel} 開啟 {drop.PrimaryFilename}");
    }

    public void ConfirmDropCopyDraftAndSwitch()
    {
        StagedDropItem? drop = StagedDrop;
        if (drop is null) return;

        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(drop.PromptNote))
        {
            lines.Add(drop.PromptNote.Trim());
        }
        if (drop.FilePaths.Count > 0)
        {
            if (lines.Count > 0) lines.Add(string.Empty);
            lines.Add("Files:");
            foreach (string path in drop.FilePaths)
            {
                lines.Add($"- {path}");
            }
        }

        if (lines.Count > 0)
        {
            Services.RoutingService.CopyToClipboard(string.Join(Environment.NewLine, lines));
        }

        _ = Services.RoutingService.OpenSlot(drop.TargetSlot, Config.PreferredTerminal);
        StagedDrop = null;
        CloseDrawer();
        ShowToast($"已複製草稿與路徑，並切換至 {drop.TargetSlot.DisplayLabel}");
    }

    // Give-Way & Fit Beside Rail
    public void TriggerGiveWay(int seconds = 5)
    {
        CloseDrawer();
        IsGivingWay = true;
        GiveWaySecondsRemaining = seconds;
        GiveWayChanged?.Invoke(true);
        _giveWayTimer.Stop();
        _giveWayTimer.Start();
        ShowToast($"暫時讓位 {seconds} 秒（滑鼠可直接穿透點擊底層視窗）");
        StateUpdated?.Invoke();
    }

    public void FitFrontWindowBesideRail()
    {
        Forms.Screen screen = GetTargetScreen();
        double dpi = Win32Native.GetMonitorDpiScale(screen.Bounds);
        string msg = WindowFitService.FitWindowBesideRail(
            WorkspaceMonitor.LastExternalForegroundHwnd,
            screen.Bounds,
            EffectiveFitMargin,
            dpi);
        ShowToast(msg);
    }

    public void UndoWindowFit()
    {
        ShowToast(WindowFitService.UndoLastFit());
    }

    // Appearance & Settings Mutations
    public void SetTheme(DockThemeId theme)
    {
        Config.ThemeId = ThemeRegistry.ToRawId(theme);
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetSizePreset(RailSizePreset preset)
    {
        Config.SizePreset = preset;
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetShowLabels(bool show)
    {
        Config.ShowLabels = show;
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetHoverNudge(bool enabled)
    {
        Config.EnableHoverNudge = enabled;
        Persist();
        StateUpdated?.Invoke();
    }

    public void SetLaunchBounce(bool enabled)
    {
        Config.EnableLaunchBounce = enabled;
        Persist();
        StateUpdated?.Invoke();
    }

    public void SetWaveMagnification(bool enabled)
    {
        Config.EnableWaveMagnification = enabled;
        Persist();
        StateUpdated?.Invoke();
    }

    public void SetSeamInset(double value)
    {
        Config.SeamInset = Math.Round(Math.Clamp(value, 4, 24));
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetCornerRadiusDelta(double value)
    {
        Config.CornerRadiusDelta = Math.Round(Math.Clamp(value, -6, 6));
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetGlassScrimScale(double value)
    {
        Config.GlassScrimScale = Math.Round(Math.Clamp(value, 0.0, 1.6), 2);
        Persist();
        StateUpdated?.Invoke();
    }

    public void SetAnimationSpeed(AnimationSpeedPreset speed)
    {
        Config.AnimationSpeed = speed;
        Persist();
        StateUpdated?.Invoke();
    }

    public void SetPreferredDisplay(string? deviceName)
    {
        Config.PreferredDisplayName = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName;
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetStartWithWindows(bool enabled)
    {
        bool ok = Services.StartupService.SetEnabled(enabled);
        StartWithWindowsEnabled = Services.StartupService.IsEnabled();
        ShowToast(ok
            ? (StartWithWindowsEnabled ? "已啟用開機自動啟動" : "已關閉開機自動啟動")
            : "無法更新開機啟動登錄檔項目");
        StateUpdated?.Invoke();
    }

    public void SetPreferredTerminal(TerminalPreference terminal)
    {
        Config.PreferredTerminal = terminal;
        Persist();
        StateUpdated?.Invoke();
    }

    public bool IsHotKeyEnabled(DockHotKeyAction action) => !Config.DisabledHotKeys.Contains((int)action);

    public bool HasHotKeyConflict(DockHotKeyAction action) =>
        IsHotKeyEnabled(action) && HotKeyService.Conflicts.TryGetValue(action, out bool conflict) && conflict;

    public void SetHotKeyEnabled(DockHotKeyAction action, bool enabled)
    {
        if (enabled)
        {
            Config.DisabledHotKeys.RemoveAll(v => v == (int)action);
        }
        else if (!Config.DisabledHotKeys.Contains((int)action))
        {
            Config.DisabledHotKeys.Add((int)action);
        }
        Persist();
        ReregisterHotKeys();
        StateUpdated?.Invoke();
    }

    public void ReregisterHotKeys()
    {
        var disabled = new HashSet<DockHotKeyAction>(
            Config.DisabledHotKeys
                .Where(v => Enum.IsDefined(typeof(DockHotKeyAction), v))
                .Select(v => (DockHotKeyAction)v));
        HotKeyService.RegisterAll(disabled);
    }

    public void SetNamedPipeEnabled(bool enabled)
    {
        Config.EnableNamedPipeServer = enabled;
        Persist();
        if (enabled) PipeServer.Start();
        else PipeServer.Stop();
        StateUpdated?.Invoke();
    }

    // Slot CRUD & Ordering
    public void TogglePinToRail(string slotId)
    {
        DockSlot? slot = Config.Slots.FirstOrDefault(s => s.Id == slotId);
        if (slot is null) return;
        if (!slot.IsPinnedToRail && RailSlots.Count >= MaxRailSlots)
        {
            ShowToast($"主欄已達建議上限（{MaxRailSlots} 格），請先移走一個項目再釘上。");
            return;
        }
        slot.IsPinnedToRail = !slot.IsPinnedToRail;
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void SetSlotGroup(string slotId, DockGroup group)
    {
        DockSlot? slot = Config.Slots.FirstOrDefault(s => s.Id == slotId);
        if (slot is null) return;
        slot.Group = group;
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void UpdateAlias(string slotId, string alias)
    {
        DockSlot? slot = Config.Slots.FirstOrDefault(s => s.Id == slotId);
        if (slot is null) return;
        string cleaned = alias.Trim();
        slot.CustomAlias = string.IsNullOrEmpty(cleaned) ? null : cleaned;
        Persist();
        StateUpdated?.Invoke();
    }

    public void MoveSlotUp(string slotId)
    {
        int idx = Config.Slots.FindIndex(s => s.Id == slotId);
        if (idx <= 0) return;
        DockSlot target = Config.Slots[idx];
        for (int i = idx - 1; i >= 0; i--)
        {
            if (Config.Slots[i].Group == target.Group && Config.Slots[i].IsPinnedToRail == target.IsPinnedToRail)
            {
                (Config.Slots[idx], Config.Slots[i]) = (Config.Slots[i], Config.Slots[idx]);
                Persist();
                LayoutUpdated?.Invoke();
                StateUpdated?.Invoke();
                return;
            }
        }
    }

    public void MoveSlotDown(string slotId)
    {
        int idx = Config.Slots.FindIndex(s => s.Id == slotId);
        if (idx < 0 || idx >= Config.Slots.Count - 1) return;
        DockSlot target = Config.Slots[idx];
        for (int i = idx + 1; i < Config.Slots.Count; i++)
        {
            if (Config.Slots[i].Group == target.Group && Config.Slots[i].IsPinnedToRail == target.IsPinnedToRail)
            {
                (Config.Slots[idx], Config.Slots[i]) = (Config.Slots[i], Config.Slots[idx]);
                Persist();
                LayoutUpdated?.Invoke();
                StateUpdated?.Invoke();
                return;
            }
        }
    }

    public void RemoveSlot(string slotId)
    {
        Config.Slots.RemoveAll(s => s.Id == slotId);
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
    }

    public void AddInstalledApp(InstalledAppInfo app, bool pinToRail = true)
    {
        DockSlot? existing = Config.Slots.FirstOrDefault(s =>
            s.Destination.Kind == DestinationKind.NativeApp
            && ((!string.IsNullOrWhiteSpace(app.Path) && string.Equals(s.Destination.AppPath, app.Path, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(app.AppUserModelId) && string.Equals(s.Destination.AppUserModelId, app.AppUserModelId, StringComparison.OrdinalIgnoreCase))));
        if (existing is not null)
        {
            if (pinToRail && !existing.IsPinnedToRail && RailSlots.Count < MaxRailSlots)
            {
                existing.IsPinnedToRail = true;
                Persist();
                LayoutUpdated?.Invoke();
                StateUpdated?.Invoke();
            }
            ShowToast($"{app.Name} 已在主欄清單中");
            return;
        }

        bool canPin = pinToRail && RailSlots.Count < MaxRailSlots;
        Config.Slots.Add(new DockSlot
        {
            Id = $"{app.Id}-{Guid.NewGuid().ToString("N")[..4]}",
            CanonicalName = app.Name,
            Group = app.SuggestedGroup,
            Destination = new DockDestination
            {
                Kind = DestinationKind.NativeApp,
                AppId = app.Id,
                ProcessName = app.ProcessName,
                AppPath = string.IsNullOrWhiteSpace(app.Path) ? null : app.Path,
                AppUserModelId = app.AppUserModelId,
                IconSourcePath = app.IconSourcePath,
                Arguments = app.Arguments
            },
            IsPinnedToRail = canPin
        });

        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
        ShowToast(canPin ? $"已將 {app.Name} 釘上主欄" : $"已將 {app.Name} 加入「更多」工具庫");
    }

    public void AddCustomCliSlot(string title, string command, string? workingDir, string monogram, bool pinToRail = true)
    {
        string cleanTitle = title.Trim();
        string cleanCmd = command.Trim();
        if (string.IsNullOrEmpty(cleanTitle) || string.IsNullOrEmpty(cleanCmd)) return;

        bool canPin = pinToRail && RailSlots.Count < MaxRailSlots;
        string cleanMono = string.IsNullOrWhiteSpace(monogram)
            ? cleanTitle[..Math.Min(2, cleanTitle.Length)].ToUpperInvariant()
            : monogram.Trim()[..Math.Min(2, monogram.Trim().Length)].ToUpperInvariant();

        Config.Slots.Add(new DockSlot
        {
            Id = $"cli-{Guid.NewGuid().ToString("N")[..8]}",
            CanonicalName = cleanTitle,
            Group = DockGroup.Custom,
            Destination = new DockDestination
            {
                Kind = DestinationKind.CliSession,
                AppId = cleanCmd.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? cleanTitle,
                CliCommand = cleanCmd,
                WorkingDirectory = string.IsNullOrWhiteSpace(workingDir) ? null : workingDir.Trim(),
                BadgeGlyph = "terminal",
                BadgeMonogram = cleanMono
            },
            IsPinnedToRail = canPin
        });

        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
        ShowToast(canPin ? $"已將 CLI「{cleanTitle}」釘上主欄" : $"已將 CLI「{cleanTitle}」加入工具庫");
    }

    public void AddWebWorkspace(string title, string urlString, string monogram, bool pinToRail = true)
    {
        string cleanTitle = title.Trim();
        string rawUrl = urlString.Trim();
        if (string.IsNullOrEmpty(cleanTitle) || string.IsNullOrEmpty(rawUrl)) return;

        string normalized = rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? rawUrl
            : $"https://{rawUrl}";

        if (!Services.RoutingService.IsSafeWebUrl(normalized))
        {
            ShowToast("網址無效（請使用有效 https:// 網址）");
            return;
        }

        bool canPin = pinToRail && RailSlots.Count < MaxRailSlots;
        string cleanMono = string.IsNullOrWhiteSpace(monogram)
            ? cleanTitle[..Math.Min(2, cleanTitle.Length)].ToUpperInvariant()
            : monogram.Trim()[..Math.Min(2, monogram.Trim().Length)].ToUpperInvariant();

        Config.Slots.Add(new DockSlot
        {
            Id = $"web-{Guid.NewGuid().ToString("N")[..8]}",
            CanonicalName = cleanTitle,
            Group = DockGroup.Custom,
            Destination = new DockDestination
            {
                Kind = DestinationKind.WebWorkspace,
                WebUrl = normalized,
                BadgeGlyph = "globe",
                BadgeMonogram = cleanMono
            },
            IsPinnedToRail = canPin
        });

        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
        ShowToast(canPin ? $"已將「{cleanTitle}」釘上主欄" : $"已將「{cleanTitle}」放入工具庫");
    }

    public void PinFolderDestination(string slotId, string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return;
        string trimmed = folderPath.TrimEnd('\\', '/');
        string folderName = Path.GetFileName(trimmed);
        string parentName = Path.GetFileName(Path.GetDirectoryName(trimmed) ?? string.Empty);

        Config.PinnedWork.Add(new PinnedWorkDestination
        {
            SlotId = slotId,
            Title = string.IsNullOrEmpty(folderName) ? trimmed : folderName,
            Subtitle = string.IsNullOrEmpty(parentName) ? "本機資料夾" : parentName,
            EnvironmentName = "Local",
            FolderPath = folderPath
        });
        Persist();
        StateUpdated?.Invoke();
        ShowToast($"已釘選工作資料夾：{folderName}");
    }

    public void RemovePinnedWork(string pinId)
    {
        Config.PinnedWork.RemoveAll(p => p.Id == pinId);
        Persist();
        StateUpdated?.Invoke();
    }

    public void RescanInstalledTools()
    {
        InstalledApps = AppDiscoveryService.ScanInstalledApplications();
        List<DockSlot> discoveredClis = AppDiscoveryService.DiscoverCliSlots();
        foreach (DockSlot cli in discoveredClis)
        {
            if (!Config.Slots.Any(s => string.Equals(s.Id, cli.Id, StringComparison.OrdinalIgnoreCase)))
            {
                Config.Slots.Add(cli);
            }
        }
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
        ShowToast($"已完成掃描（偵測到 {InstalledApps.Count} 個本機程式）");
    }

    public void ResetToDefaults()
    {
        Config.Slots = AppDiscoveryService.DiscoverInitialSlots();
        Config.SeamInset = 8;
        Config.GlassScrimScale = 1.0;
        Config.CornerRadiusDelta = 0;
        Config.AnimationSpeed = AnimationSpeedPreset.Standard;
        Persist();
        LayoutUpdated?.Invoke();
        StateUpdated?.Invoke();
        ShowToast("已重設為自動偵測預設清單");
    }

    // Engine Room Custom Endpoints
    public void AddCustomServiceEndpoint(string name, int port, string healthPath)
    {
        string cleanName = name.Trim();
        if (string.IsNullOrEmpty(cleanName) || port is < 1 or > 65535) return;
        string cleanPath = string.IsNullOrWhiteSpace(healthPath) ? "/health" : healthPath.Trim();
        if (!cleanPath.StartsWith('/')) cleanPath = "/" + cleanPath;

        Config.CustomServiceEndpoints.Add(new LocalServiceEndpoint
        {
            Name = cleanName,
            Host = "127.0.0.1",
            Port = port,
            HealthPath = cleanPath
        });
        Persist();
        _ = RefreshLiveDiagnosticsAsync();
        StateUpdated?.Invoke();
    }

    public void RemoveCustomServiceEndpoint(string id)
    {
        Config.CustomServiceEndpoints.RemoveAll(e => e.Id == id);
        Persist();
        _ = RefreshLiveDiagnosticsAsync();
        StateUpdated?.Invoke();
    }

    public async Task RefreshLiveDiagnosticsAsync()
    {
        List<LocalServiceStatus> statuses = await ServiceProbe.ProbeAllAsync(Config.CustomServiceEndpoints);
        await _dispatcher.InvokeAsync(() =>
        {
            ServiceStatuses = statuses;
            DiagnosticsUpdated?.Invoke();
        });
    }

    // Hook Bus & WorkItem Management
    public void IngestExternalEvent(IncomingHookEvent evt)
    {
        string kind = (evt.Event ?? string.Empty).Trim().ToLowerInvariant();
        string eventId = Truncate(evt.Id ?? $"evt-{evt.Source ?? "hook"}-{evt.Title ?? Guid.NewGuid().ToString("N")[..8]}", 120);

        if (kind == "clear")
        {
            WorkItems.Clear();
            DiagnosticsUpdated?.Invoke();
            return;
        }

        if (kind == "resolved")
        {
            WorkItems.RemoveAll(w => string.Equals(w.Id, eventId, StringComparison.OrdinalIgnoreCase));
            DiagnosticsUpdated?.Invoke();
            return;
        }

        WorkStateKind? mapped = kind switch
        {
            "waiting_input" or "waiting" or "approval" => WorkStateKind.WaitingForHuman,
            "error" or "failed" => WorkStateKind.ActionableError,
            "completed" or "done" => WorkStateKind.Completed,
            "running" or "started" => WorkStateKind.Running,
            _ => null
        };
        if (mapped is null) return;

        string? validatedRoute = !string.IsNullOrWhiteSpace(evt.RouteUrl) && Services.RoutingService.IsSafeWebUrl(evt.RouteUrl)
            ? evt.RouteUrl.Trim()
            : null;

        var item = new WorkItem
        {
            Id = eventId,
            Source = Truncate(evt.Source ?? "hook", 32),
            AppId = TruncateNullable(evt.AppId ?? evt.AppBundleId, 120),
            AppDisplayName = Truncate(evt.AppName ?? "AI Agent", 48),
            Title = Truncate(evt.Title ?? "Agent 通知", 140),
            Subtitle = Truncate(evt.Subtitle ?? (mapped == WorkStateKind.WaitingForHuman ? "等你回覆 / 批准" : "狀態更新"), 180),
            EnvironmentName = Truncate(evt.Environment ?? "Local", 48),
            State = mapped.Value,
            RouteUrl = validatedRoute,
            OutputFilePath = TruncateNullable(evt.OutputFilePath, 512),
            IsWatched = evt.Watched ?? Config.WatchedWorkIds.Contains(eventId),
            UpdatedAt = DateTimeOffset.Now
        };

        int existingIdx = WorkItems.FindIndex(w => string.Equals(w.Id, item.Id, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
        {
            WorkItems[existingIdx] = item;
        }
        else
        {
            WorkItems.Insert(0, item);
            if (WorkItems.Count > 100)
            {
                WorkItems.RemoveRange(100, WorkItems.Count - 100);
            }
        }

        DiagnosticsUpdated?.Invoke();
    }

    public void DismissWorkItem(string id)
    {
        WorkItems.RemoveAll(w => string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase));
        DiagnosticsUpdated?.Invoke();
    }

    public void ToggleWatchWorkItem(string id)
    {
        if (!Config.WatchedWorkIds.Remove(id))
        {
            Config.WatchedWorkIds.Add(id);
        }

        WorkItem? item = WorkItems.FirstOrDefault(w => w.Id == id);
        if (item is not null)
        {
            item.IsWatched = Config.WatchedWorkIds.Contains(id);
        }
        Persist();
        DiagnosticsUpdated?.Invoke();
    }

    public void InjectDemoAttentionEvent()
    {
        DockSlot? firstAgent = RailAgentSlots.FirstOrDefault() ?? RailSlots.FirstOrDefault();
        IngestExternalEvent(new IncomingHookEvent
        {
            Id = "demo-attention-1",
            Source = "demo",
            AppId = firstAgent?.Destination.AppId ?? firstAgent?.Id,
            AppName = firstAgent?.DisplayLabel ?? "AI Agent",
            Title = "示範任務 · 等待你的審核確認",
            Subtitle = "點擊可即刻跳轉或按 ✕ 清除此測試項目",
            Environment = "Local",
            Event = "waiting_input",
            Watched = true
        });
        ShowToast("已加入測試待處理項目（可隨時清除）");
    }

    public void RequestOpenSettings(int tabIndex = 0)
    {
        OpenSettingsRequested?.Invoke(tabIndex);
    }

    public void ShowToast(string message)
    {
        ToastMessage = message;
        _toastTimer.Stop();
        _toastTimer.Start();
        ToastUpdated?.Invoke();
    }

    private static string Truncate(string input, int maxLen) =>
        input.Length <= maxLen ? input : input[..maxLen];

    private static string? TruncateNullable(string? input, int maxLen) =>
        string.IsNullOrWhiteSpace(input) ? null : Truncate(input.Trim(), maxLen);

    public void Dispose()
    {
        StopServices();
        WorkspaceMonitor.Dispose();
        PipeServer.Dispose();
        ServiceProbe.Dispose();
        HotKeyService.Dispose();
    }
}
