using System;
using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;
using AgentDock.Windows.State;
using AgentDock.Windows.Themes;
using Forms = System.Windows.Forms;

namespace AgentDock.Windows.Views;

public partial class DrawerWindow : Window
{
    private readonly DockViewModel _vm;
    private readonly RailWindow _railWindow;
    private readonly DrawerContentBuilder _builder;
    private IntPtr _hwnd;
    private bool _suppressDeactivateClose;

    public DrawerWindow(DockViewModel vm, RailWindow railWindow)
    {
        _vm = vm;
        _railWindow = railWindow;
        _builder = new DrawerContentBuilder(vm, () => _suppressDeactivateClose = true, () => _suppressDeactivateClose = false);

        InitializeComponent();

        _vm.DrawerChanged += OnDrawerChanged;
        _vm.StateUpdated += OnStateUpdated;
        _vm.DiagnosticsUpdated += OnDiagnosticsUpdated;
        _vm.LayoutUpdated += OnLayoutUpdated;

        PreviewKeyDown += OnPreviewKeyDown;
        Deactivated += (_, _) =>
        {
            if (!_suppressDeactivateClose && _vm.ActiveDrawer != ActiveDrawerKind.None && IsVisible)
            {
                // Keep open if running in automated/isolated screenshot mode
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AGENTDOCK_KEEP_DRAWER_OPEN")))
                {
                    _vm.CloseDrawer();
                }
            }
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Win32Native.SetFloatingToolWindowStyles(_hwnd, noActivate: false, clickThrough: false);
        Win32Native.ApplyWindows11Chrome(_hwnd, _vm.Palette.IsEffectiveDark, Win32Native.DWMSBT_NONE, roundedCorners: false);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _vm.CloseDrawer();
            return;
        }

        // 1-9 numeric quick jump in Inbox and Resume drawers (unless typing inside a TextBox)
        if (Keyboard.FocusedElement is not System.Windows.Controls.TextBox)
        {
            int digit = e.Key switch
            {
                >= Key.D1 and <= Key.D9 => (e.Key - Key.D1) + 1,
                >= Key.NumPad1 and <= Key.NumPad9 => (e.Key - Key.NumPad1) + 1,
                _ => 0
            };
            if (digit > 0 && _vm.HandleNumericShortcut(digit))
            {
                e.Handled = true;
            }
        }
    }

    private void OnDrawerChanged(ActiveDrawerKind kind, double anchorNormalizedY)
    {
        if (kind == ActiveDrawerKind.None)
        {
            Hide();
            DrawerContentHost.Content = null;
            return;
        }

        ApplyDrawerStyling();
        DrawerContentHost.Content = _builder.Build(kind);
        PositionDrawer(kind, anchorNormalizedY);

        if (!IsVisible)
        {
            Show();
        }
        Activate();
        PlayOpenAnimation();
    }

    private void OnStateUpdated()
    {
        if (_vm.ActiveDrawer == ActiveDrawerKind.None || !IsVisible) return;
        ApplyDrawerStyling();
        // Never tear down an active TextBox (or CJK IME composition) while the user is typing!
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;
        if (_vm.ActiveDrawer is ActiveDrawerKind.Inbox or ActiveDrawerKind.More or ActiveDrawerKind.Resume)
        {
            DrawerContentHost.Content = _builder.Build(_vm.ActiveDrawer);
        }
    }

    private void OnDiagnosticsUpdated()
    {
        if (_vm.ActiveDrawer == ActiveDrawerKind.None || !IsVisible) return;
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;
        if (_vm.ActiveDrawer is ActiveDrawerKind.Inbox or ActiveDrawerKind.More)
        {
            DrawerContentHost.Content = _builder.Build(_vm.ActiveDrawer);
        }
    }

    private void OnLayoutUpdated()
    {
        if (_vm.ActiveDrawer == ActiveDrawerKind.None || !IsVisible) return;
        ApplyDrawerStyling();
        PositionDrawer(_vm.ActiveDrawer, _vm.DrawerAnchorNormalizedY);
    }

    private void ApplyDrawerStyling()
    {
        DockThemePalette palette = _vm.Palette;
        DrawerShell.CornerRadius = new CornerRadius(_vm.EffectiveDrawerCornerRadius);
        DrawerShell.Background = palette.CreateSurfaceBrush(_vm.Config.GlassScrimScale);
        DrawerShell.BorderBrush = palette.SpecularRimBrush;
        if (_hwnd != IntPtr.Zero)
        {
            Win32Native.ApplyWindows11Chrome(_hwnd, palette.IsEffectiveDark, Win32Native.DWMSBT_NONE, roundedCorners: false);
        }
    }

    private void PositionDrawer(ActiveDrawerKind kind, double anchorNormalizedY)
    {
        (double contentW, double contentH) = kind switch
        {
            ActiveDrawerKind.Inbox => (388, 470),
            ActiveDrawerKind.More => (408, 520),
            ActiveDrawerKind.Resume => (368, 430),
            ActiveDrawerKind.DropStaging => (396, 370),
            ActiveDrawerKind.QuickPalette => (430, 440),
            _ => (380, 440)
        };

        Forms.Screen screen = _vm.GetTargetScreen();
        Rectangle bounds = screen.Bounds;
        double dpi = Win32Native.GetMonitorDpiScale(bounds);
        double screenTopDip = bounds.Top / dpi;
        double screenBottomDip = bounds.Bottom / dpi;

        Rect railRect = _railWindow.GetRailBoundsInDips();
        double desiredHeight = Math.Min(contentH, Math.Max(300, (screenBottomDip - screenTopDip) - 44));

        Width = contentW + 20;
        Height = desiredHeight + 22;

        // Positioned 12px right of the rail (matching macOS concentric gap)
        Left = railRect.Right + 12 - 6;

        double anchorY = railRect.Top + (railRect.Height * Math.Clamp(anchorNormalizedY, 0.0, 1.0));
        double topY;
        if (anchorNormalizedY < 0.2)
        {
            topY = railRect.Top - 8;
        }
        else if (anchorNormalizedY > 0.8)
        {
            topY = railRect.Bottom - Height + 14;
        }
        else
        {
            topY = anchorY - Height / 2.0;
        }

        double minTop = screenTopDip + 12;
        double maxTop = screenBottomDip - Height - 12;
        Top = Math.Clamp(topY, minTop, Math.Max(minTop, maxTop));
    }

    private void PlayOpenAnimation()
    {
        double mult = _vm.Config.AnimationSpeed.DurationMultiplier();
        TimeSpan dur = TimeSpan.FromMilliseconds(210 * mult);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        DrawerShell.Opacity = 0;
        DrawerTranslate.X = -14;
        DrawerScale.ScaleX = 0.96;
        DrawerScale.ScaleY = 0.96;

        DrawerShell.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        DrawerTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, new DoubleAnimation(-14, 0, dur) { EasingFunction = ease });
        DrawerScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1.0, dur) { EasingFunction = ease });
        DrawerScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1.0, dur) { EasingFunction = ease });
    }
}
