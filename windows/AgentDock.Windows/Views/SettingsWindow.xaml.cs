using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;
using AgentDock.Windows.Services;
using AgentDock.Windows.State;
using AgentDock.Windows.Themes;
using Microsoft.Win32;

namespace AgentDock.Windows.Views;

public partial class SettingsWindow : Window
{
    private readonly DockViewModel _vm;
    private int _selectedTab;
    private IntPtr _hwnd;
    private bool _suppressRebuild;
    private bool _isModalDialogOpen;
    private bool _pendingRebuild;

    private string _customSvcName = string.Empty;
    private string _customSvcPort = string.Empty;
    private string _customSvcPath = "/health";

    public SettingsWindow(DockViewModel vm, int initialTab = 0)
    {
        _vm = vm;
        _selectedTab = Math.Clamp(initialTab, 0, 2);
        InitializeComponent();

        _vm.StateUpdated += OnVmStateUpdated;
        Closed += (_, _) => _vm.StateUpdated -= OnVmStateUpdated;

        RebuildAll();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        ApplyWindowChrome();
    }

    public void SelectTab(int tabIndex)
    {
        _selectedTab = Math.Clamp(tabIndex, 0, 2);
        RebuildAll();
    }

    private void OnVmStateUpdated()
    {
        if (_suppressRebuild) return;
        // Never destroy active TextBoxes or interrupt CJK IME composition while typing or when a modal dialog is open!
        if (_isModalDialogOpen || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)
        {
            _pendingRebuild = true;
            return;
        }
        RebuildAll();
    }

    private void ApplyWindowChrome()
    {
        if (_hwnd == IntPtr.Zero) return;
        bool dark = _vm.Palette.IsEffectiveDark;
        Win32Native.ApplyWindows11Chrome(_hwnd, dark, Win32Native.DWMSBT_MAINWINDOW, roundedCorners: true);
    }

    private void RebuildAll()
    {
        DockThemePalette p = _vm.Palette;
        bool dark = p.IsEffectiveDark;

        Background = dark ? DockThemePalette.CreateBrush("#161920") : DockThemePalette.CreateBrush("#F6F4EF");
        TabPillBar.Background = p.SubSurfaceBrush;
        TabPillBar.BorderBrush = p.CardBorderBrush;
        HeaderDivider.Fill = p.HairlineBrush;
        ApplyWindowChrome();

        BuildTopTabBar(p);
        TabBodyHost.Content = _selectedTab switch
        {
            0 => BuildAppearanceTab(p),
            1 => BuildToolsTab(p),
            _ => BuildIntegrationTab(p)
        };
    }

    private void BuildTopTabBar(DockThemePalette p)
    {
        TabButtonsPanel.Children.Clear();
        string[] labels = { "外觀與細節", "加減工具顯示", "整合與快捷鍵" };

        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            bool selected = _selectedTab == idx;
            var tab = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = selected ? p.HoverSurfaceBrush : Brushes.Transparent,
                Padding = new Thickness(18, 7, 18, 7),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = labels[i],
                    FontSize = 13,
                    FontWeight = selected ? FontWeights.SemiBold : FontWeights.Medium,
                    Foreground = selected ? p.PrimaryTextBrush : p.SecondaryTextBrush
                }
            };
            tab.MouseLeftButtonUp += (_, _) =>
            {
                _selectedTab = idx;
                RebuildAll();
            };
            TabButtonsPanel.Children.Add(tab);
        }
    }

    // =========================================================================
    // Tab 1: 外觀與細節 (Appearance, Glass & Geometry Tuning)
    // =========================================================================
    private StackPanel BuildAppearanceTab(DockThemePalette p)
    {
        var page = new StackPanel();

        // Section 1: 5 Themes
        page.Children.Add(CreateSectionTitle("液態玻璃主題（Windows 11 Glass & 5 套精選配色）", p));
        var themeGrid = new Grid();
        for (int i = 0; i < 5; i++) themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (int i = 0; i < ThemeRegistry.AllThemes.Count; i++)
        {
            DockThemeId tid = ThemeRegistry.AllThemes[i];
            DockThemePalette tp = ThemeRegistry.GetPalette(tid);
            bool selected = _vm.ThemeId == tid;

            var cardBg = tid == DockThemeId.NativeGlass
                ? (Brush)new LinearGradientBrush(
                    DockThemePalette.ParseHex("#4B5566", 0.55),
                    DockThemePalette.ParseHex("#2A303C", 0.65),
                    new Point(0, 0),
                    new Point(1, 1))
                : tp.OpaqueFallbackBrush;

            var dots = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            dots.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = tp.FocusBrush, Margin = new Thickness(3) });
            dots.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = tp.AttentionBrush, Margin = new Thickness(3) });
            dots.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = tp.SuccessBrush, Margin = new Thickness(3) });

            var swatch = new Border
            {
                Height = 46,
                CornerRadius = new CornerRadius(14),
                Background = cardBg,
                BorderBrush = selected ? tp.FocusBrush : p.CardBorderBrush,
                BorderThickness = new Thickness(selected ? 2.5 : 1),
                Child = dots
            };

            var colStack = new StackPanel { Margin = new Thickness(4, 0, 4, 0), Cursor = Cursors.Hand };
            colStack.Children.Add(swatch);
            colStack.Children.Add(new TextBlock
            {
                Text = tp.DisplayName,
                FontSize = 11.5,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = selected ? p.PrimaryTextBrush : p.SecondaryTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 6, 0, 0)
            });

            DockThemeId captured = tid;
            colStack.MouseLeftButtonUp += (_, _) => _vm.SetTheme(captured);

            Grid.SetColumn(colStack, i);
            themeGrid.Children.Add(colStack);
        }
        page.Children.Add(WrapInCard(themeGrid, p));

        // Section 2: Size, Corner Radius, Seam Inset, Scrim, Speed
        page.Children.Add(CreateSectionTitle("尺寸、圓角與玻璃細節微調", p, topMargin: 18));
        var geomStack = new StackPanel();

        // Size Preset
        geomStack.Children.Add(CreateSettingRow("側欄尺寸", CreateSegmentedButtons(
            new[] { ("標準 (94px)", _vm.SizePreset == RailSizePreset.Standard, (Action)(() => _vm.SetSizePreset(RailSizePreset.Standard))),
                    ("大尺寸 (104px)", _vm.SizePreset == RailSizePreset.Large, (Action)(() => _vm.SetSizePreset(RailSizePreset.Large))) },
            p), p, addBottomBorder: true));

        // Seam inset slider (4-24)
        geomStack.Children.Add(CreateSliderRow(
            "左邊接縫留白（防雙螢幕跨屏誤觸）",
            _vm.Config.SeamInset, 4, 24, 1,
            v => $"{(int)Math.Round(v)} px",
            v => { _suppressRebuild = true; _vm.SetSeamInset(v); _suppressRebuild = false; },
            p, addBottomBorder: true));

        // Corner radius delta (-6..+6)
        geomStack.Children.Add(CreateSliderRow(
            $"同心圓角曲率微調（外框 {(int)_vm.EffectiveOuterCornerRadius}px / 內格 {(int)_vm.EffectiveInnerCornerRadius}px）",
            _vm.Config.CornerRadiusDelta, -6, 6, 1,
            v => v >= 0 ? $"+{(int)Math.Round(v)}" : $"{(int)Math.Round(v)}",
            v => { _suppressRebuild = true; _vm.SetCornerRadiusDelta(v); _suppressRebuild = false; },
            p, addBottomBorder: true));

        // Scrim opacity slider (0-160%)
        geomStack.Children.Add(CreateSliderRow(
            "玻璃承托底層濃度（文字對比 vs 透光度）",
            _vm.Config.GlassScrimScale, 0.0, 1.6, 0.05,
            v => $"{(int)Math.Round(v * 100)}%",
            v => { _suppressRebuild = true; _vm.SetGlassScrimScale(v); _suppressRebuild = false; },
            p, addBottomBorder: true));

        // Animation speed
        geomStack.Children.Add(CreateSettingRow("展開特效速度", CreateSegmentedButtons(
            new[] { ("俐落", _vm.Config.AnimationSpeed == AnimationSpeedPreset.Snappy, (Action)(() => _vm.SetAnimationSpeed(AnimationSpeedPreset.Snappy))),
                    ("原生標準", _vm.Config.AnimationSpeed == AnimationSpeedPreset.Standard, (Action)(() => _vm.SetAnimationSpeed(AnimationSpeedPreset.Standard))),
                    ("柔和", _vm.Config.AnimationSpeed == AnimationSpeedPreset.Gentle, (Action)(() => _vm.SetAnimationSpeed(AnimationSpeedPreset.Gentle))) },
            p), p, addBottomBorder: false));

        page.Children.Add(WrapInCard(geomStack, p, padding: new Thickness(16, 4, 16, 4)));

        // Section 3: Tactile & Visual Feedback
        page.Children.Add(CreateSectionTitle("視覺回饋與手感", p, topMargin: 18));
        var feelStack = new StackPanel();
        feelStack.Children.Add(CreateToggleRow("圖示下方顯示文字名稱（方便分辨相似圖示）", _vm.Config.ShowLabels, v => _vm.SetShowLabels(v), p, true));
        feelStack.Children.Add(CreateToggleRow("滑鼠停駐時圖示向右微推 2.5px", _vm.Config.EnableHoverNudge, v => _vm.SetHoverNudge(v), p, true));
        feelStack.Children.Add(CreateToggleRow("啟動未開啟程式時播放彈跳動畫", _vm.Config.EnableLaunchBounce, v => _vm.SetLaunchBounce(v), p, true));
        feelStack.Children.Add(CreateToggleRow("開啟波浪放大效果（多螢幕跨屏建議關閉）", _vm.Config.EnableWaveMagnification, v => _vm.SetWaveMagnification(v), p, false));
        page.Children.Add(WrapInCard(feelStack, p, padding: new Thickness(16, 4, 16, 4)));

        // Section 4: Display & Windows Startup
        page.Children.Add(CreateSectionTitle("顯示器與 Windows 啟動", p, topMargin: 18));
        var sysStack = new StackPanel();

        List<MonitorOption> monitors = DockViewModel.GetAvailableMonitors();
        var monCombo = new ComboBox
        {
            Width = 250,
            DisplayMemberPath = nameof(MonitorOption.DisplayTitle),
            ItemsSource = monitors,
            SelectedItem = monitors.FirstOrDefault(m => string.Equals(m.DeviceName, _vm.Config.PreferredDisplayName ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                ?? monitors[0]
        };
        monCombo.SelectionChanged += (_, _) =>
        {
            if (monCombo.SelectedItem is MonitorOption opt)
            {
                _vm.SetPreferredDisplay(opt.DeviceName);
            }
        };
        sysStack.Children.Add(CreateSettingRow("常駐螢幕位置（鎖定實體 Screen.Bounds，不隨工作列跳動）", monCombo, p, true));
        sysStack.Children.Add(CreateToggleRow("登入 Windows 11 時自動啟動 AgentDock", _vm.StartWithWindowsEnabled, v => _vm.SetStartWithWindows(v), p, false));
        page.Children.Add(WrapInCard(sysStack, p, padding: new Thickness(16, 4, 16, 4)));

        return page;
    }

    // =========================================================================
    // Tab 2: 加減工具顯示 (Tools Management)
    // =========================================================================
    private StackPanel BuildToolsTab(DockThemePalette p)
    {
        var page = new StackPanel();

        page.Children.Add(new TextBlock
        {
            Text = $"主欄與工具庫管理（已顯示 {_vm.RailSlots.Count} / {DockViewModel.MaxRailSlots} 格）",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = p.PrimaryTextBrush
        });
        page.Children.Add(new TextBlock
        {
            Text = "切換右側開關即可決定工具常駐左側主欄或收納於「更多」，亦可隨時新增本機程式、CLI 指令、網頁 AI、調整分組與別名。",
            FontSize = 12,
            Foreground = p.SecondaryTextBrush,
            Margin = new Thickness(0, 3, 0, 14),
            TextWrapping = TextWrapping.Wrap
        });

        // Action Buttons Toolbar
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(rightBtns, Dock.Right);
        rightBtns.Children.Add(CreateActionButton("重新掃描", p.PrimaryTextBrush, p.SubSurfaceBrush, () => _vm.RescanInstalledTools(), marginRight: 6));
        rightBtns.Children.Add(CreateActionButton("重設預設", p.SecondaryTextBrush, p.SubSurfaceBrush, () => _vm.ResetToDefaults()));
        bar.Children.Add(rightBtns);

        var leftBtns = new StackPanel { Orientation = Orientation.Horizontal };
        leftBtns.Children.Add(CreateActionButton("+ 加本機程式 (.exe/.lnk)", p.FocusInkBrush, p.FocusBrush, OpenAddLocalAppDialog, marginRight: 8));
        leftBtns.Children.Add(CreateActionButton("+ 加 CLI 命令", p.PrimaryTextBrush, p.HoverSurfaceBrush, OpenAddCliDialog, marginRight: 8));
        leftBtns.Children.Add(CreateActionButton("+ 加網頁 AI", p.PrimaryTextBrush, p.HoverSurfaceBrush, OpenAddWebDialog));
        bar.Children.Add(leftBtns);
        page.Children.Add(bar);

        // Slots List
        var listStack = new StackPanel();
        for (int i = 0; i < _vm.Config.Slots.Count; i++)
        {
            DockSlot slot = _vm.Config.Slots[i];
            listStack.Children.Add(BuildSlotManagementRow(slot, p, addDivider: i < _vm.Config.Slots.Count - 1));
        }

        if (_vm.Config.Slots.Count == 0)
        {
            listStack.Children.Add(new TextBlock
            {
                Text = "尚未加入任何工具，請點擊上方按鈕新增本機程式、CLI 或網頁 AI。",
                Foreground = p.SecondaryTextBrush,
                Margin = new Thickness(0, 12, 0, 12)
            });
        }

        page.Children.Add(WrapInCard(listStack, p, padding: new Thickness(14, 6, 14, 6)));
        return page;
    }

    private StackPanel BuildSlotManagementRow(DockSlot slot, DockThemePalette p, bool addDivider)
    {
        var wrap = new StackPanel();
        var row = new Grid { Margin = new Thickness(0, 7, 0, 7) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Icon
        var iconHost = new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Child = UiHelper.CreateSlotArtwork(slot, 28, p, _vm.IconService) };
        Grid.SetColumn(iconHost, 0);
        row.Children.Add(iconHost);

        // Name + kind
        var nameStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) };
        nameStack.Children.Add(new TextBlock { Text = slot.CanonicalName, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = p.PrimaryTextBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        string kindText = slot.Destination.Kind switch
        {
            DestinationKind.NativeApp => "Windows App",
            DestinationKind.CliSession => $"CLI · {slot.Destination.CliCommand}",
            DestinationKind.WebWorkspace => $"Web · {slot.Destination.WebUrl}",
            _ => "工作捷徑"
        };
        nameStack.Children.Add(new TextBlock { Text = kindText, FontSize = 10.5, Foreground = p.TertiaryTextBrush, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(nameStack, 1);
        row.Children.Add(nameStack);

        // Group ComboBox
        var groupCombo = new ComboBox { Width = 84, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        foreach (DockGroup g in Enum.GetValues<DockGroup>())
        {
            groupCombo.Items.Add(new ComboBoxItem { Content = g.ShortName(), Tag = g });
        }
        groupCombo.SelectedIndex = (int)slot.Group;
        groupCombo.SelectionChanged += (_, _) =>
        {
            if (groupCombo.SelectedItem is ComboBoxItem ci && ci.Tag is DockGroup grp)
            {
                _vm.SetSlotGroup(slot.Id, grp);
            }
        };
        Grid.SetColumn(groupCombo, 2);
        row.Children.Add(groupCombo);

        // Alias TextBox
        var aliasBox = new TextBox
        {
            Text = slot.CustomAlias ?? string.Empty,
            ToolTip = "自訂側欄顯示別名（按 Enter 或離開欄位儲存）",
            Width = 102,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(6, 4, 6, 4),
            Background = p.SubSurfaceBrush,
            Foreground = p.PrimaryTextBrush,
            CaretBrush = p.FocusBrush,
            BorderBrush = p.HairlineBrush,
            BorderThickness = new Thickness(1),
            FontSize = 11.5
        };
        aliasBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Keyboard.ClearFocus();
                e.Handled = true;
            }
        };
        aliasBox.LostFocus += (_, _) =>
        {
            if (aliasBox.Text != (slot.CustomAlias ?? string.Empty))
            {
                _suppressRebuild = true;
                _vm.UpdateAlias(slot.Id, aliasBox.Text);
                _suppressRebuild = false;
            }
            if (_pendingRebuild && !_isModalDialogOpen)
            {
                _pendingRebuild = false;
                RebuildAll();
            }
        };
        Grid.SetColumn(aliasBox, 3);
        row.Children.Add(aliasBox);

        // Reorder + Pin Switch + Delete
        var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(CreateSquareIconBtn("up", p.SecondaryTextBrush, p, "同組上移", () => _vm.MoveSlotUp(slot.Id)));
        controls.Children.Add(CreateSquareIconBtn("down", p.SecondaryTextBrush, p, "同組下移", () => _vm.MoveSlotDown(slot.Id)));

        var pinSwitch = CreatePillSwitch(slot.IsPinnedToRail, p, _ => _vm.TogglePinToRail(slot.Id));
        pinSwitch.Margin = new Thickness(8, 0, 8, 0);
        pinSwitch.ToolTip = slot.IsPinnedToRail ? "已顯示於左側主欄" : "收納於「更多」工具庫";
        controls.Children.Add(pinSwitch);

        controls.Children.Add(CreateSquareIconBtn("trash", p.FailureBrush, p, "移除此項目", () => _vm.RemoveSlot(slot.Id)));
        Grid.SetColumn(controls, 4);
        row.Children.Add(controls);

        wrap.Children.Add(row);
        if (addDivider)
        {
            wrap.Children.Add(new Rectangle { Fill = p.HairlineBrush, Height = 1 });
        }
        return wrap;
    }

    // =========================================================================
    // Tab 3: 整合與快捷鍵 (Hotkeys, Terminal, Custom Loopback Ports, Named Pipe)
    // =========================================================================
    private StackPanel BuildIntegrationTab(DockThemePalette p)
    {
        var page = new StackPanel();

        // Global Hotkeys
        page.Children.Add(CreateSectionTitle("全域快捷鍵（可逐個獨立開關 · 支援衝突檢測）", p));
        var hkStack = new StackPanel();
        DockHotKeyAction[] actions = Enum.GetValues<DockHotKeyAction>();
        for (int i = 0; i < actions.Length; i++)
        {
            DockHotKeyAction action = actions[i];
            bool enabled = _vm.IsHotKeyEnabled(action);
            bool conflict = _vm.HasHotKeyConflict(action);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (conflict)
            {
                right.Children.Add(new TextBlock
                {
                    Text = "系統衝突",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = p.FailureBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                });
            }
            right.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = p.SubSurfaceBrush,
                BorderBrush = p.HairlineBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 12, 0),
                Child = new TextBlock
                {
                    Text = action.ShortcutLabel(),
                    FontFamily = UiHelper.MonoFont,
                    FontSize = 11,
                    Foreground = p.SecondaryTextBrush
                }
            });
            DockHotKeyAction captured = action;
            right.Children.Add(CreatePillSwitch(enabled, p, val => _vm.SetHotKeyEnabled(captured, val)));

            hkStack.Children.Add(CreateSettingRow(action.Title(), right, p, addBottomBorder: i < actions.Length - 1));
        }
        page.Children.Add(WrapInCard(hkStack, p, padding: new Thickness(16, 4, 16, 4)));

        // Terminal Preference
        page.Children.Add(CreateSectionTitle("CLI 終端機偏好", p, topMargin: 18));
        var termStack = new StackPanel();
        termStack.Children.Add(CreateSettingRow("啟動 CLI Agent 使用的終端機", CreateSegmentedButtons(
            new[] { ("Windows Terminal", _vm.Config.PreferredTerminal == TerminalPreference.WindowsTerminal, (Action)(() => _vm.SetPreferredTerminal(TerminalPreference.WindowsTerminal))),
                    ("PowerShell", _vm.Config.PreferredTerminal == TerminalPreference.PowerShell, (Action)(() => _vm.SetPreferredTerminal(TerminalPreference.PowerShell))),
                    ("cmd", _vm.Config.PreferredTerminal == TerminalPreference.Cmd, (Action)(() => _vm.SetPreferredTerminal(TerminalPreference.Cmd))) },
            p), p, addBottomBorder: false));
        page.Children.Add(WrapInCard(termStack, p, padding: new Thickness(16, 4, 16, 4)));

        // Custom Loopback Ports
        page.Children.Add(CreateSectionTitle("自訂本機引擎室健康探測端點（嚴格限制 127.0.0.1）", p, topMargin: 18));
        var epStack = new StackPanel();

        var addRow = new Grid { Margin = new Thickness(0, 6, 0, 8) };
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameBox = CreateInputBox(_customSvcName, "服務名稱（如 vLLM）", p);
        nameBox.Margin = new Thickness(0, 0, 8, 0);
        nameBox.TextChanged += (_, _) => _customSvcName = nameBox.Text;
        Grid.SetColumn(nameBox, 0);
        addRow.Children.Add(nameBox);

        var portBox = CreateInputBox(_customSvcPort, "Port", p);
        portBox.Margin = new Thickness(0, 0, 8, 0);
        portBox.TextChanged += (_, _) => _customSvcPort = portBox.Text;
        Grid.SetColumn(portBox, 1);
        addRow.Children.Add(portBox);

        var pathBox = CreateInputBox(_customSvcPath, "/health", p);
        pathBox.Margin = new Thickness(0, 0, 8, 0);
        pathBox.TextChanged += (_, _) => _customSvcPath = pathBox.Text;
        Grid.SetColumn(pathBox, 2);
        addRow.Children.Add(pathBox);

        var addBtn = CreateActionButton("加入", p.FocusInkBrush, p.FocusBrush, () =>
        {
            if (int.TryParse(_customSvcPort.Trim(), out int port) && !string.IsNullOrWhiteSpace(_customSvcName))
            {
                _vm.AddCustomServiceEndpoint(_customSvcName, port, _customSvcPath);
                _customSvcName = string.Empty;
                _customSvcPort = string.Empty;
                _customSvcPath = "/health";
                RebuildAll();
            }
        });
        Grid.SetColumn(addBtn, 3);
        addRow.Children.Add(addBtn);
        epStack.Children.Add(addRow);

        foreach (LocalServiceEndpoint ep in _vm.Config.CustomServiceEndpoints)
        {
            LocalServiceEndpoint captured = ep;
            var epRow = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var del = CreateSquareIconBtn("trash", p.FailureBrush, p, "移除", () => _vm.RemoveCustomServiceEndpoint(captured.Id));
            DockPanel.SetDock(del, Dock.Right);
            epRow.Children.Add(del);

            var addr = new TextBlock
            {
                Text = $"{ep.Host}:{ep.Port}{ep.HealthPath}",
                FontFamily = UiHelper.MonoFont,
                FontSize = 11.5,
                Foreground = p.SecondaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            DockPanel.SetDock(addr, Dock.Right);
            epRow.Children.Add(addr);

            epRow.Children.Add(new TextBlock
            {
                Text = ep.Name,
                FontSize = 12.5,
                Foreground = p.PrimaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            epStack.Children.Add(epRow);
        }
        page.Children.Add(WrapInCard(epStack, p, padding: new Thickness(16, 8, 16, 10)));

        // Named Pipe Hook Bus
        page.Children.Add(CreateSectionTitle("本機 Named Pipe Hook 匯流排（僅限目前使用者 SID 存取）", p, topMargin: 18));
        var pipeStack = new StackPanel();
        pipeStack.Children.Add(CreateToggleRow(
            $"啟用本機 Named Pipe 監聽（{(_vm.IsPipeListening ? "運行中" : "已停用")}）",
            _vm.Config.EnableNamedPipeServer,
            v => _vm.SetNamedPipeEnabled(v),
            p, addBottomBorder: true));

        var pathDisplay = new TextBox
        {
            Text = _vm.PipeServer.PipeFullPath,
            IsReadOnly = true,
            FontFamily = UiHelper.MonoFont,
            FontSize = 12,
            Background = p.SubSurfaceBrush,
            Foreground = p.PrimaryTextBrush,
            BorderBrush = p.HairlineBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 10, 0, 10)
        };
        pipeStack.Children.Add(pathDisplay);

        var snippetBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        snippetBtns.Children.Add(CreateActionButton("複製 PowerShell Hook 範例", p.PrimaryTextBrush, p.HoverSurfaceBrush, () =>
        {
            string ps = "$p = [System.IO.Pipes.NamedPipeClientStream]::new('.', '" + _vm.PipeServer.PipeName + "', [System.IO.Pipes.PipeDirection]::Out); " +
                        "$p.Connect(1000); $w = [System.IO.StreamWriter]::new($p); " +
                        "$w.WriteLine('{\"id\":\"hook-1\",\"source\":\"hook\",\"appName\":\"Hermes\",\"title\":\"需要批准執行指令\",\"event\":\"waiting_input\"}'); " +
                        "$w.Flush(); $p.Dispose()";
            RoutingService.CopyToClipboard(ps);
            _vm.ShowToast("已複製 PowerShell Named Pipe 範例");
        }, marginRight: 8));

        snippetBtns.Children.Add(CreateActionButton("複製 Python Hook 範例", p.PrimaryTextBrush, p.HoverSurfaceBrush, () =>
        {
            string py = "python -c \"import json; open(r'" + _vm.PipeServer.PipeFullPath + "', 'w', encoding='utf-8').write(json.dumps({'id':'hook-1','source':'hook','appName':'Hermes','title':'需要批准執行指令','event':'waiting_input'}) + '\\n')\"";
            RoutingService.CopyToClipboard(py);
            _vm.ShowToast("已複製 Python Named Pipe 範例");
        }, marginRight: 8));

        snippetBtns.Children.Add(CreateActionButton("發送測試提醒", p.FocusInkBrush, p.FocusBrush, () => _vm.InjectDemoAttentionEvent()));
        pipeStack.Children.Add(snippetBtns);

        page.Children.Add(WrapInCard(pipeStack, p, padding: new Thickness(16, 4, 16, 12)));
        return page;
    }

    // =========================================================================
    // Modal Dialogs for Adding Local App / CLI / Web AI
    // =========================================================================
    private void OpenAddLocalAppDialog()
    {
        DockThemePalette p = _vm.Palette;
        var dlg = CreateModalDialog("加入本機 Windows 程式 (.exe / .lnk)", 500, 460, p);
        var root = new DockPanel { Margin = new Thickness(16) };

        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var browseBtn = CreateActionButton("瀏覽 .exe / .lnk…", p.FocusInkBrush, p.FocusBrush, () =>
        {
            var ofd = new OpenFileDialog
            {
                Title = "選擇本機程式或捷徑",
                Filter = "應用程式與捷徑 (*.exe;*.lnk)|*.exe;*.lnk|所有檔案 (*.*)|*.*"
            };
            if (ofd.ShowDialog(dlg) == true)
            {
                InstalledAppInfo? info = AppDiscoveryService.CreateFromFilePath(ofd.FileName);
                if (info is not null)
                {
                    _vm.AddInstalledApp(info, pinToRail: true);
                    dlg.Close();
                }
            }
        });
        DockPanel.SetDock(browseBtn, Dock.Right);
        topBar.Children.Add(browseBtn);

        var searchBox = CreateInputBox(string.Empty, "搜尋已偵測程式…", p);
        searchBox.Margin = new Thickness(0, 0, 8, 0);
        topBar.Children.Add(searchBox);
        DockPanel.SetDock(topBar, Dock.Top);
        root.Children.Add(topBar);

        var listStack = new StackPanel();
        void FillList(string q)
        {
            listStack.Children.Clear();
            foreach (InstalledAppInfo app in _vm.InstalledApps.Where(a => string.IsNullOrWhiteSpace(q) || a.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(40))
            {
                InstalledAppInfo captured = app;
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var pinBtn = CreateActionButton("釘上主欄", p.FocusBrush, p.FocusTintBrush, () => { _vm.AddInstalledApp(captured, true); dlg.Close(); }, marginRight: 4);
                var libBtn = CreateActionButton("放工具庫", p.SecondaryTextBrush, p.SubSurfaceBrush, () => { _vm.AddInstalledApp(captured, false); dlg.Close(); });
                var btns = new StackPanel { Orientation = Orientation.Horizontal };
                btns.Children.Add(pinBtn);
                btns.Children.Add(libBtn);
                DockPanel.SetDock(btns, Dock.Right);
                row.Children.Add(btns);

                var bmp = _vm.IconService.GetIconForApp(captured);
                if (bmp is not null)
                {
                    var img = new Image { Source = bmp, Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    DockPanel.SetDock(img, Dock.Left);
                    row.Children.Add(img);
                }
                row.Children.Add(new TextBlock { Text = captured.Name, Foreground = p.PrimaryTextBrush, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });

                listStack.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = p.SubSurfaceBrush, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 5), Child = row });
            }
        }
        searchBox.TextChanged += (_, _) => FillList(searchBox.Text);
        FillList(string.Empty);

        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = listStack });
        dlg.Content = root;
        dlg.Loaded += (_, _) => { dlg.Activate(); Keyboard.Focus(searchBox); };
        ShowModalSafely(dlg);
    }

    private void OpenAddCliDialog()
    {
        DockThemePalette p = _vm.Palette;
        var dlg = CreateModalDialog("新增 CLI Agent / 命令捷徑", 440, 310, p);
        var stack = new StackPanel { Margin = new Thickness(18) };

        var titleBox = CreateInputBox(string.Empty, "顯示名稱（例如 Codex CLI）", p);
        var cmdBox = CreateInputBox(string.Empty, "執行指令（例如 codex 或 claude）", p);
        var dirBox = CreateInputBox(string.Empty, "預設工作資料夾（可留空）", p);
        var monoBox = CreateInputBox(string.Empty, "兩字簡稱（例如 CX）", p);

        AddLabeledField(stack, "顯示名稱", titleBox, p);
        AddLabeledField(stack, "執行指令", cmdBox, p);
        AddLabeledField(stack, "工作資料夾（可選）", dirBox, p);
        AddLabeledField(stack, "圖示簡稱（2 字）", monoBox, p);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        btns.Children.Add(CreateActionButton("取消", p.SecondaryTextBrush, p.SubSurfaceBrush, () => dlg.Close(), marginRight: 8));
        btns.Children.Add(CreateActionButton("加入並釘上主欄", p.FocusInkBrush, p.FocusBrush, () =>
        {
            if (!string.IsNullOrWhiteSpace(titleBox.Text) && !string.IsNullOrWhiteSpace(cmdBox.Text))
            {
                _vm.AddCustomCliSlot(titleBox.Text, cmdBox.Text, dirBox.Text, monoBox.Text, true);
                dlg.Close();
            }
        }));
        stack.Children.Add(btns);

        dlg.Content = stack;
        dlg.Loaded += (_, _) => { dlg.Activate(); Keyboard.Focus(titleBox); };
        ShowModalSafely(dlg);
    }

    private void OpenAddWebDialog()
    {
        DockThemePalette p = _vm.Palette;
        var dlg = CreateModalDialog("新增網頁 AI 工作區", 430, 270, p);
        var stack = new StackPanel { Margin = new Thickness(18) };

        var titleBox = CreateInputBox(string.Empty, "名稱（例如 Claude Web）", p);
        var urlBox = CreateInputBox(string.Empty, "網址（例如 https://claude.ai）", p);
        var monoBox = CreateInputBox(string.Empty, "兩字簡稱（例如 CL）", p);

        AddLabeledField(stack, "名稱", titleBox, p);
        AddLabeledField(stack, "網址 (https://)", urlBox, p);
        AddLabeledField(stack, "圖示簡稱（2 字）", monoBox, p);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        btns.Children.Add(CreateActionButton("取消", p.SecondaryTextBrush, p.SubSurfaceBrush, () => dlg.Close(), marginRight: 8));
        btns.Children.Add(CreateActionButton("加入並釘上主欄", p.FocusInkBrush, p.FocusBrush, () =>
        {
            if (!string.IsNullOrWhiteSpace(titleBox.Text) && !string.IsNullOrWhiteSpace(urlBox.Text))
            {
                _vm.AddWebWorkspace(titleBox.Text, urlBox.Text, monoBox.Text, true);
                dlg.Close();
            }
        }));
        stack.Children.Add(btns);

        dlg.Content = stack;
        dlg.Loaded += (_, _) => { dlg.Activate(); Keyboard.Focus(titleBox); };
        ShowModalSafely(dlg);
    }

    private void ShowModalSafely(Window dlg)
    {
        _isModalDialogOpen = true;
        try
        {
            dlg.ShowDialog();
        }
        finally
        {
            _isModalDialogOpen = false;
            if (_pendingRebuild)
            {
                _pendingRebuild = false;
                RebuildAll();
            }
        }
    }

    // =========================================================================
    // Styled Control Helpers
    // =========================================================================
    private Window CreateModalDialog(string title, double w, double h, DockThemePalette p)
    {
        var dlg = new Window
        {
            Title = title,
            Width = w,
            Height = h,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = p.IsEffectiveDark ? DockThemePalette.CreateBrush("#181C24") : DockThemePalette.CreateBrush("#F6F4EF"),
            FontFamily = UiHelper.UiFont
        };
        dlg.SourceInitialized += (_, _) =>
        {
            IntPtr hDlg = new WindowInteropHelper(dlg).Handle;
            Win32Native.ApplyWindows11Chrome(hDlg, p.IsEffectiveDark, Win32Native.DWMSBT_MAINWINDOW, roundedCorners: true);
        };
        return dlg;
    }

    private static void AddLabeledField(StackPanel parent, string label, TextBox box, DockThemePalette p)
    {
        parent.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = p.SecondaryTextBrush, Margin = new Thickness(0, 0, 0, 3) });
        box.Margin = new Thickness(0, 0, 0, 9);
        parent.Children.Add(box);
    }

    private static TextBlock CreateSectionTitle(string text, DockThemePalette p, double topMargin = 0) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.SemiBold,
        Foreground = p.PrimaryTextBrush,
        Margin = new Thickness(4, topMargin, 0, 8)
    };

    private static Border WrapInCard(UIElement child, DockThemePalette p, Thickness? padding = null) => new()
    {
        CornerRadius = new CornerRadius(14),
        Background = p.SubSurfaceBrush,
        BorderBrush = p.CardBorderBrush,
        BorderThickness = new Thickness(1),
        Padding = padding ?? new Thickness(14),
        Child = child
    };

    private static StackPanel CreateSettingRow(string label, UIElement rightControl, DockThemePalette p, bool addBottomBorder)
    {
        var wrap = new StackPanel();
        var dp = new DockPanel { Margin = new Thickness(0, 10, 0, 10) };
        DockPanel.SetDock(rightControl, Dock.Right);
        dp.Children.Add(rightControl);
        dp.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12.5,
            Foreground = p.PrimaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        wrap.Children.Add(dp);
        if (addBottomBorder) wrap.Children.Add(new Rectangle { Fill = p.HairlineBrush, Height = 1 });
        return wrap;
    }

    private static StackPanel CreateToggleRow(string label, bool value, Action<bool> onChanged, DockThemePalette p, bool addBottomBorder)
    {
        return CreateSettingRow(label, CreatePillSwitch(value, p, onChanged), p, addBottomBorder);
    }

    private static StackPanel CreateSliderRow(
        string label,
        double currentValue,
        double min,
        double max,
        double step,
        Func<double, string> formatter,
        Action<double> onChanged,
        DockThemePalette p,
        bool addBottomBorder)
    {
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var readout = new TextBlock
        {
            Text = formatter(currentValue),
            FontFamily = UiHelper.MonoFont,
            FontSize = 11.5,
            Foreground = p.SecondaryTextBrush,
            Width = 48,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(currentValue, min, max),
            TickFrequency = step,
            IsSnapToTickEnabled = true,
            Width = 155,
            VerticalAlignment = VerticalAlignment.Center
        };
        slider.ValueChanged += (_, e) =>
        {
            readout.Text = formatter(e.NewValue);
            onChanged(e.NewValue);
        };
        right.Children.Add(slider);
        right.Children.Add(readout);

        return CreateSettingRow(label, right, p, addBottomBorder);
    }

    private static Border CreateSegmentedButtons((string Label, bool Active, Action OnClick)[] options, DockThemePalette p)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var opt in options)
        {
            Action click = opt.OnClick;
            var btn = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = opt.Active ? p.FocusBrush : Brushes.Transparent,
                Padding = new Thickness(12, 5, 12, 5),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = opt.Label,
                    FontSize = 11.5,
                    FontWeight = opt.Active ? FontWeights.SemiBold : FontWeights.Medium,
                    Foreground = opt.Active ? p.FocusInkBrush : p.SecondaryTextBrush
                }
            };
            btn.MouseLeftButtonUp += (_, _) => click();
            panel.Children.Add(btn);
        }

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = p.HoverSurfaceBrush,
            Padding = new Thickness(2),
            Child = panel
        };
    }

    private static Border CreatePillSwitch(bool isOn, DockThemePalette p, Action<bool> onToggled)
    {
        var knob = new Ellipse
        {
            Width = 16,
            Height = 16,
            Fill = Brushes.White,
            HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2)
        };
        var track = new Border
        {
            Width = 38,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = isOn ? p.FocusBrush : p.HoverSurfaceBrush,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Child = knob
        };
        track.MouseLeftButtonUp += (_, _) => onToggled(!isOn);
        return track;
    }

    private static Button CreateActionButton(string text, Brush fg, Brush bg, Action onClick, double marginRight = 0)
    {
        var btn = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, marginRight, 0),
            Content = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = bg,
                Padding = new Thickness(12, 6, 12, 6),
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiHelper.UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = fg
                }
            }
        };
        btn.Template = UiHelper.CreateCleanButtonTemplate();
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button CreateSquareIconBtn(string iconName, Brush fg, DockThemePalette p, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 26,
            Height = 26,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Margin = new Thickness(2, 0, 2, 0),
            Content = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(7),
                Background = p.SubSurfaceBrush,
                Child = UiHelper.CreateVectorIcon(iconName, 12, fg)
            }
        };
        btn.Template = UiHelper.CreateCleanButtonTemplate();
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static TextBox CreateInputBox(string initial, string placeholder, DockThemePalette p) => new()
    {
        Text = initial,
        ToolTip = placeholder,
        Background = p.SubSurfaceBrush,
        Foreground = p.PrimaryTextBrush,
        CaretBrush = p.FocusBrush,
        BorderBrush = p.HairlineBrush,
        BorderThickness = new Thickness(1),
        Padding = new Thickness(8, 6, 8, 6),
        FontFamily = UiHelper.UiFont,
        FontSize = 12
    };
}
