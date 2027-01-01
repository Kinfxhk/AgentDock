using System;
using System.Collections.Generic;
using System.Globalization;
using DrawingRectangle = System.Drawing.Rectangle;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;
using AgentDock.Windows.State;
using AgentDock.Windows.Themes;
using Forms = System.Windows.Forms;

namespace AgentDock.Windows.Views;

public partial class RailWindow : Window
{
    private readonly DockViewModel _vm;
    private IntPtr _hwnd;
    private int? _hoveredSlotIndex;
    private string? _dropTargetedSlotId;
    private readonly List<(Border Tile, ScaleTransform Scale, TranslateTransform Translate, int Index)> _slotVisuals = new();
    private ToastOverlayWindow? _toastWindow;

    public RailWindow(DockViewModel vm)
    {
        _vm = vm;
        InitializeComponent();

        _vm.StateUpdated += OnStateUpdated;
        _vm.PresenceUpdated += OnPresenceOrDiagnosticsUpdated;
        _vm.DiagnosticsUpdated += OnPresenceOrDiagnosticsUpdated;
        _vm.ToastUpdated += SyncToastBanner;
        _vm.LayoutUpdated += OnLayoutUpdated;
        _vm.GiveWayChanged += OnGiveWayChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        MouseLeave += (_, _) =>
        {
            _hoveredSlotIndex = null;
            UpdateWaveMagnification();
        };

        Closed += (_, _) =>
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _toastWindow?.Close();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;

        // WS_EX_NOACTIVATE + WS_EX_TOOLWINDOW -> Never steals focus, never clutters Taskbar or Alt+Tab!
        Win32Native.SetFloatingToolWindowStyles(_hwnd, noActivate: true, clickThrough: false);
        Win32Native.ApplyWindows11Chrome(_hwnd, _vm.Palette.IsEffectiveDark, Win32Native.DWMSBT_NONE, roundedCorners: false);

        _vm.StartServices(_hwnd);
        RebuildRail();
        PositionRailOnTargetMonitor();
    }

    public Rect GetRailBoundsInDips()
    {
        return new Rect(Left, Top + 8, _vm.SizePreset.RailWidth(), Math.Max(120, Height - 16));
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(PositionRailOnTargetMonitor);
    }

    private void OnLayoutUpdated()
    {
        RebuildRail();
        PositionRailOnTargetMonitor();
    }

    private void OnStateUpdated()
    {
        RebuildRail();
        SyncToastBanner();
    }

    private void OnPresenceOrDiagnosticsUpdated()
    {
        RebuildRail();
    }

    private void OnGiveWayChanged(bool givingWay)
    {
        if (_hwnd != IntPtr.Zero)
        {
            Win32Native.SetFloatingToolWindowStyles(_hwnd, noActivate: true, clickThrough: givingWay);
        }

        double targetOpacity = givingWay ? 0.16 : 1.0;
        var anim = new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        RailShell.BeginAnimation(OpacityProperty, anim);
    }

    public void PositionRailOnTargetMonitor()
    {
        Forms.Screen screen = _vm.GetTargetScreen();
        // CRITICAL: Anchor strictly to physical Screen.Bounds (NOT WorkingArea!)
        // so auto-hiding the Windows Taskbar NEVER causes the rail to jump or jitter.
        DrawingRectangle bounds = screen.Bounds;
        double dpi = Win32Native.GetMonitorDpiScale(bounds);

        double screenLeftDip = bounds.Left / dpi;
        double screenTopDip = bounds.Top / dpi;
        double screenHeightDip = bounds.Height / dpi;

        double railWidth = _vm.SizePreset.RailWidth();
        double rowHeight = _vm.SizePreset.RowHeight();
        int totalSlots = _vm.RailSlots.Count;

        int separators = 0;
        if (_vm.RailAgentSlots.Count > 0 && _vm.RailStudioSlots.Count > 0) separators++;
        if ((_vm.RailAgentSlots.Count > 0 || _vm.RailStudioSlots.Count > 0) && _vm.RailCustomSlots.Count > 0) separators++;

        // Top Inbox (66) + Bottom More (64) + 2 main separators (26) + slot rows + padding
        double desiredShellHeight = 166 + (Math.Max(totalSlots, 1) * rowHeight) + (separators * 13);
        double maxShellHeight = Math.Max(320, screenHeightDip - 48);
        double shellHeight = Math.Min(desiredShellHeight, maxShellHeight);

        Width = railWidth + 12; // 12px right space for drop shadow
        Height = shellHeight + 16; // 8px top + 8px bottom space for drop shadow
        RailShell.Width = railWidth;

        Left = screenLeftDip + _vm.EffectiveSeamInset;
        Top = screenTopDip + (screenHeightDip - Height) / 2.0;

        if (_hwnd != IntPtr.Zero)
        {
            Win32Native.ApplyWindows11Chrome(_hwnd, _vm.Palette.IsEffectiveDark, Win32Native.DWMSBT_NONE, roundedCorners: false);
        }
    }

    private void RebuildRail()
    {
        DockThemePalette palette = _vm.Palette;
        RailSizePreset preset = _vm.SizePreset;
        double outerRadius = _vm.EffectiveOuterCornerRadius;
        double innerRadius = _vm.EffectiveInnerCornerRadius;

        RailShell.Width = preset.RailWidth();
        RailShell.CornerRadius = new CornerRadius(outerRadius);
        RailShell.Background = palette.CreateSurfaceBrush(_vm.Config.GlassScrimScale);
        RailShell.BorderBrush = palette.SpecularRimBrush;

        TopSeparator.Fill = palette.HairlineBrush;
        BottomSeparator.Fill = palette.HairlineBrush;

        BuildInboxCapsule(palette, preset, innerRadius);
        BuildSlotsList(palette, preset, innerRadius);
        BuildMoreCapsule(palette, preset, innerRadius);
    }

    private void BuildInboxCapsule(DockThemePalette palette, RailSizePreset preset, double innerRadius)
    {
        int count = _vm.AttentionCount;
        bool isOpen = _vm.ActiveDrawer == ActiveDrawerKind.Inbox;

        Brush fg = count > 0
            ? palette.AttentionBrush
            : (isOpen ? palette.FocusBrush : palette.PrimaryTextBrush);

        Brush restBg = isOpen
            ? (count > 0 ? palette.AttentionTintBrush : palette.FocusTintBrush)
            : Brushes.Transparent;

        var topRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        topRow.Children.Add(UiHelper.CreateVectorIcon("tray", 16, fg));

        if (count > 0)
        {
            topRow.Children.Add(new TextBlock
            {
                Text = count.ToString(CultureInfo.InvariantCulture),
                FontFamily = UiHelper.MonoFont,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = fg,
                Margin = new Thickness(5, -1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var contentStack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        contentStack.Children.Add(topRow);
        contentStack.Children.Add(new TextBlock
        {
            Text = count > 0 ? "待處理" : "工作匣",
            FontFamily = UiHelper.UiFont,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = fg,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0)
        });

        var scale = new ScaleTransform(1, 1);
        var border = new Border
        {
            Width = preset.RailWidth() - 14,
            Height = 56,
            CornerRadius = new CornerRadius(innerRadius),
            Background = restBg,
            Cursor = Cursors.Hand,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = scale,
            ToolTip = "工作匣 / 待處理（Ctrl+Shift+Alt+J）",
            Child = contentStack
        };

        AttachTactileInteractions(border, scale, restBg, palette.HoverSurfaceBrush, () =>
        {
            _vm.ToggleDrawer(ActiveDrawerKind.Inbox, 0.08);
        });

        InboxCapsuleHost.Child = border;
    }

    private void BuildMoreCapsule(DockThemePalette palette, RailSizePreset preset, double innerRadius)
    {
        bool isOpen = _vm.ActiveDrawer == ActiveDrawerKind.More;
        Brush fg = isOpen ? palette.FocusBrush : palette.PrimaryTextBrush;
        Brush restBg = isOpen ? palette.FocusTintBrush : Brushes.Transparent;

        var stack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        stack.Children.Add(UiHelper.CreateVectorIcon("grid", 16, fg));
        stack.Children.Add(new TextBlock
        {
            Text = "更多",
            FontFamily = UiHelper.UiFont,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = fg,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0)
        });

        var scale = new ScaleTransform(1, 1);
        var border = new Border
        {
            Width = preset.RailWidth() - 14,
            Height = 54,
            CornerRadius = new CornerRadius(innerRadius),
            Background = restBg,
            Cursor = Cursors.Hand,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = scale,
            ToolTip = "更多工具、引擎室與設定（Ctrl+Shift+Alt+K 快速搜尋）",
            Child = stack
        };

        AttachTactileInteractions(border, scale, restBg, palette.HoverSurfaceBrush, () =>
        {
            _vm.ToggleDrawer(ActiveDrawerKind.More, 0.92);
        });

        MoreCapsuleHost.Child = border;
    }

    private void BuildSlotsList(DockThemePalette palette, RailSizePreset preset, double innerRadius)
    {
        SlotsPanel.Children.Clear();
        _slotVisuals.Clear();

        List<DockSlot> agents = _vm.RailAgentSlots;
        List<DockSlot> studio = _vm.RailStudioSlots;
        List<DockSlot> custom = _vm.RailCustomSlots;
        int totalCount = Math.Max(1, agents.Count + studio.Count + custom.Count);
        int globalIndex = 0;

        void AddGroup(List<DockSlot> groupSlots, bool addLeadingSeparator)
        {
            if (groupSlots.Count == 0) return;
            if (addLeadingSeparator)
            {
                SlotsPanel.Children.Add(new Rectangle
                {
                    Fill = palette.HairlineBrush,
                    Width = preset.RailWidth() - 34,
                    Height = 1,
                    Margin = new Thickness(0, 5, 0, 5),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            foreach (DockSlot slot in groupSlots)
            {
                double normY = (globalIndex + 1.0) / (totalCount + 2.0);
                UIElement tile = CreateSlotTile(slot, globalIndex, normY, palette, preset, innerRadius);
                SlotsPanel.Children.Add(tile);
                globalIndex++;
            }
        }

        AddGroup(agents, addLeadingSeparator: false);
        AddGroup(studio, addLeadingSeparator: agents.Count > 0);
        AddGroup(custom, addLeadingSeparator: agents.Count > 0 || studio.Count > 0);
    }

    private Border CreateSlotTile(
        DockSlot slot,
        int index,
        double anchorNormalizedY,
        DockThemePalette palette,
        RailSizePreset preset,
        double innerRadius)
    {
        bool isRunning = _vm.IsRunning(slot);
        bool isFocused = _vm.IsForeground(slot);
        bool needsAttention = _vm.HasAttention(slot);
        bool hasError = _vm.HasError(slot);
        bool isResumeOpen = _vm.ActiveDrawer == ActiveDrawerKind.Resume && _vm.ResumeSlotId == slot.Id;
        bool isDropTargeted = _dropTargetedSlotId == slot.Id;
        bool isBouncing = _vm.BouncingSlotId == slot.Id;

        Brush restBg = isDropTargeted
            ? DockThemePalette.CreateBrush(palette.FocusHex, 0.24)
            : (isFocused
                ? palette.FocusTintBrush
                : (isResumeOpen ? palette.HoverSurfaceBrush : Brushes.Transparent));

        var grid = new Grid();

        // Left-edge status indicator: Focus vertical pill OR neutral running dot
        if (isFocused)
        {
            grid.Children.Add(new Border
            {
                Width = 3.5,
                Height = 18,
                CornerRadius = new CornerRadius(2),
                Background = palette.FocusBrush,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0)
            });
        }
        else if (isRunning)
        {
            grid.Children.Add(new Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = palette.RunningDotBrush,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3.5, 0, 0, 0)
            });
        }

        // Center icon + optional label
        var iconScale = new ScaleTransform(1, 1);
        var iconTranslate = new TranslateTransform(0, isBouncing ? -5 : 0);
        var iconGroup = new TransformGroup();
        iconGroup.Children.Add(iconScale);
        iconGroup.Children.Add(iconTranslate);

        UIElement artwork = UiHelper.CreateSlotArtwork(slot, preset.IconBox(), palette, _vm.IconService);
        var artworkHost = new Border
        {
            Width = preset.IconBox(),
            Height = preset.IconBox(),
            HorizontalAlignment = HorizontalAlignment.Center,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = iconGroup,
            Child = artwork
        };

        var centerStack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        centerStack.Children.Add(artworkHost);

        if (_vm.Config.ShowLabels)
        {
            centerStack.Children.Add(new TextBlock
            {
                Text = slot.DisplayLabel,
                FontFamily = UiHelper.UiFont,
                FontSize = preset.LabelSize(),
                FontWeight = isFocused ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = isFocused ? palette.FocusBrush : palette.PrimaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = preset.RailWidth() - 18,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(3, 2, 3, 0)
            });
        }

        grid.Children.Add(centerStack);

        // Upper-right Attention Diamond (Amber) OR Error Dot (Red) with cutout stroke
        if (hasError)
        {
            grid.Children.Add(new Ellipse
            {
                Width = 11,
                Height = 11,
                Fill = palette.FailureBrush,
                Stroke = palette.BadgeCutoutBrush,
                StrokeThickness = 2,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 7, 8, 0)
            });
        }
        else if (needsAttention)
        {
            grid.Children.Add(new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(2.5),
                Background = palette.AttentionBrush,
                BorderBrush = palette.BadgeCutoutBrush,
                BorderThickness = new Thickness(1.8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 8, 9, 0),
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = new RotateTransform(45)
            });
        }

        var tileScale = new ScaleTransform(1, 1);
        var tile = new Border
        {
            Width = preset.RailWidth() - 12,
            Height = preset.RowHeight() - 2,
            Margin = new Thickness(6, 1, 6, 1),
            CornerRadius = new CornerRadius(innerRadius),
            Background = restBg,
            BorderBrush = isDropTargeted ? palette.FocusBrush : Brushes.Transparent,
            BorderThickness = new Thickness(isDropTargeted ? 1.5 : 0),
            Cursor = Cursors.Hand,
            AllowDrop = true,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = tileScale,
            ToolTip = BuildTooltip(slot, isRunning, needsAttention),
            Child = grid
        };

        _slotVisuals.Add((tile, iconScale, iconTranslate, index));

        // Hover nudge + Wave magnification + Press compression
        tile.MouseEnter += (_, _) =>
        {
            _hoveredSlotIndex = index;
            if (!isFocused && !isDropTargeted) tile.Background = palette.HoverSurfaceBrush;
            if (_vm.Config.EnableHoverNudge)
            {
                AnimateDouble(iconTranslate, TranslateTransform.XProperty, 2.5, 140);
            }
            UpdateWaveMagnification();
        };

        tile.MouseLeave += (_, _) =>
        {
            if (_hoveredSlotIndex == index) _hoveredSlotIndex = null;
            tile.Background = restBg;
            AnimateDouble(iconTranslate, TranslateTransform.XProperty, 0, 160);
            AnimateScale(tileScale, 1.0, 120);
            UpdateWaveMagnification();
        };

        tile.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            AnimateScale(tileScale, 0.94, 90);
        };

        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            AnimateScale(tileScale, 1.0, 120);
            _vm.HandleSlotPrimaryClick(slot, anchorNormalizedY);
        };

        // Safe 3-Tier Drag-and-Drop
        tile.DragEnter += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText))
            {
                e.Effects = DragDropEffects.Copy;
                _dropTargetedSlotId = slot.Id;
                tile.Background = DockThemePalette.CreateBrush(palette.FocusHex, 0.24);
                tile.BorderBrush = palette.FocusBrush;
                tile.BorderThickness = new Thickness(1.5);
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        };

        tile.DragLeave += (_, _) =>
        {
            if (_dropTargetedSlotId == slot.Id)
            {
                _dropTargetedSlotId = null;
                tile.Background = restBg;
                tile.BorderBrush = Brushes.Transparent;
                tile.BorderThickness = new Thickness(0);
            }
        };

        tile.Drop += (_, e) =>
        {
            e.Handled = true;
            _dropTargetedSlotId = null;
            tile.Background = restBg;
            tile.BorderBrush = Brushes.Transparent;
            tile.BorderThickness = new Thickness(0);

            var files = new List<string>();
            string? text = null;

            if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] droppedFiles)
            {
                files.AddRange(droppedFiles);
            }
            else if (e.Data.GetDataPresent(DataFormats.UnicodeText) && e.Data.GetData(DataFormats.UnicodeText) is string droppedText)
            {
                text = droppedText;
            }

            if (files.Count > 0 || !string.IsNullOrWhiteSpace(text))
            {
                _vm.StageDrop(files, text, slot, anchorNormalizedY);
            }
        };

        // Right-click Context Menu
        tile.ContextMenu = BuildSlotContextMenu(slot, anchorNormalizedY);

        return tile;
    }

    private ContextMenu BuildSlotContextMenu(DockSlot slot, double anchorNormalizedY)
    {
        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = $"開啟 / 切換到 {slot.DisplayLabel}" };
        openItem.Click += (_, _) =>
        {
            string? err = Services.RoutingService.OpenSlot(slot, _vm.Config.PreferredTerminal);
            if (!string.IsNullOrEmpty(err)) _vm.ShowToast(err);
        };
        menu.Items.Add(openItem);

        var resumeItem = new MenuItem { Header = "接續工作與釘選資料夾…" };
        resumeItem.Click += (_, _) => _vm.OpenResumeDrawer(slot, anchorNormalizedY);
        menu.Items.Add(resumeItem);

        menu.Items.Add(new Separator());

        var revealItem = new MenuItem { Header = "在檔案總管顯示" };
        revealItem.Click += (_, _) => Services.RoutingService.RevealInExplorer(slot);
        menu.Items.Add(revealItem);

        var upItem = new MenuItem { Header = "向上移動" };
        upItem.Click += (_, _) => _vm.MoveSlotUp(slot.Id);
        menu.Items.Add(upItem);

        var downItem = new MenuItem { Header = "向下移動" };
        downItem.Click += (_, _) => _vm.MoveSlotDown(slot.Id);
        menu.Items.Add(downItem);

        menu.Items.Add(new Separator());

        var moveLib = new MenuItem { Header = "移至「更多」工具庫" };
        moveLib.Click += (_, _) => _vm.TogglePinToRail(slot.Id);
        menu.Items.Add(moveLib);

        var settingsItem = new MenuItem { Header = "開啟偏好設定…" };
        settingsItem.Click += (_, _) => _vm.RequestOpenSettings(0);
        menu.Items.Add(settingsItem);

        return menu;
    }

    private void UpdateWaveMagnification()
    {
        bool enabled = _vm.Config.EnableWaveMagnification;
        foreach ((_, ScaleTransform scale, _, int index) in _slotVisuals)
        {
            double target = 1.0;
            if (enabled && _hoveredSlotIndex.HasValue)
            {
                int dist = Math.Abs(index - _hoveredSlotIndex.Value);
                target = dist switch
                {
                    0 => 1.15,
                    1 => 1.06,
                    _ => 1.0
                };
            }
            AnimateScale(scale, target, 160);
        }
    }

    private void SyncToastBanner()
    {
        if (string.IsNullOrWhiteSpace(_vm.ToastMessage))
        {
            _toastWindow?.Hide();
            return;
        }

        _toastWindow ??= new ToastOverlayWindow();
        Rect railRect = GetRailBoundsInDips();
        _toastWindow.ShowMessage(_vm.ToastMessage, _vm.Palette, railRect.Right + 12, railRect.Bottom - 44);
    }

    private static string BuildTooltip(DockSlot slot, bool isRunning, bool needsAttention)
    {
        string label = string.IsNullOrWhiteSpace(slot.CustomAlias) || slot.CustomAlias == slot.CanonicalName
            ? slot.CanonicalName
            : $"{slot.CustomAlias} ({slot.CanonicalName})";
        if (needsAttention) return $"{label} · 等你回覆";
        if (isRunning) return $"{label} · 運行中";
        return label;
    }

    private static void AttachTactileInteractions(Border target, ScaleTransform scale, Brush restBg, Brush hoverBg, Action onClick)
    {
        target.MouseEnter += (_, _) => target.Background = hoverBg;
        target.MouseLeave += (_, _) =>
        {
            target.Background = restBg;
            AnimateScale(scale, 1.0, 120);
        };
        target.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            AnimateScale(scale, 0.95, 90);
        };
        target.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            AnimateScale(scale, 1.0, 120);
            onClick();
        };
    }

    private static void AnimateScale(ScaleTransform transform, double target, double ms)
    {
        var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    private static void AnimateDouble(Animatable target, DependencyProperty prop, double value, double ms)
    {
        var anim = new DoubleAnimation(value, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        target.BeginAnimation(prop, anim);
    }
}

internal sealed class ToastOverlayWindow : Window
{
    private readonly Border _pill;
    private readonly TextBlock _label;

    public ToastOverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;

        _label = new TextBlock
        {
            FontFamily = UiHelper.UiFont,
            FontSize = 12,
            FontWeight = FontWeights.Medium
        };

        _pill = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 8, 14, 8),
            Margin = new Thickness(4),
            Child = _label
        };

        Content = _pill;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        Win32Native.SetFloatingToolWindowStyles(hwnd, noActivate: true, clickThrough: true);
    }

    public void ShowMessage(string text, DockThemePalette palette, double leftDip, double topDip)
    {
        _label.Text = text;
        _label.Foreground = palette.PrimaryTextBrush;
        _pill.Background = palette.CreateSurfaceBrush(1.1);
        _pill.BorderBrush = palette.SpecularRimBrush;

        Left = leftDip;
        Top = topDip;
        if (!IsVisible) Show();
    }
}
