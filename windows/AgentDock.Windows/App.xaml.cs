using System;
using System.Linq;
using System.Threading;
using System.Windows;
using AgentDock.Windows.Models;
using AgentDock.Windows.Services;
using AgentDock.Windows.State;
using AgentDock.Windows.Views;

namespace AgentDock.Windows;

public partial class App : Application, IDisposable
{
    private Mutex? _singleInstanceMutex;
    private DockViewModel? _viewModel;
    private RailWindow? _railWindow;
    private DrawerWindow? _drawerWindow;
    private SettingsWindow? _settingsWindow;
    private TrayIconService? _trayService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Allow isolated instances when AGENTDOCK_CONFIG_DIR is explicitly set (for scripting/screenshots)
        bool isIsolated = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AGENTDOCK_CONFIG_DIR"));
        if (!isIsolated)
        {
            _singleInstanceMutex = new Mutex(true, "Local\\AgentDock_Windows_SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                Shutdown();
                return;
            }
        }

        _viewModel = new DockViewModel(Dispatcher);
        _railWindow = new RailWindow(_viewModel);
        _drawerWindow = new DrawerWindow(_viewModel, _railWindow);

        _viewModel.OpenSettingsRequested += tabIndex => ShowSettings(tabIndex);

        _railWindow.Show();
        _trayService = new TrayIconService(_viewModel);

        HandleStartupFlags(e.Args);
    }

    private void HandleStartupFlags(string[] args)
    {
        if (_viewModel is null || args.Length == 0) return;

        bool openInbox = args.Any(a => string.Equals(a, "--open-inbox", StringComparison.OrdinalIgnoreCase));
        bool openMore = args.Any(a => string.Equals(a, "--open-more", StringComparison.OrdinalIgnoreCase));
        bool openPalette = args.Any(a => string.Equals(a, "--open-palette", StringComparison.OrdinalIgnoreCase));
        bool openSettings = args.Any(a => string.Equals(a, "--open-settings", StringComparison.OrdinalIgnoreCase));
        bool openSettingsTools = args.Any(a => string.Equals(a, "--open-settings-tools", StringComparison.OrdinalIgnoreCase));

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (openInbox)
            {
                _viewModel.ToggleDrawer(ActiveDrawerKind.Inbox, 0.08);
            }
            else if (openMore)
            {
                _viewModel.ToggleDrawer(ActiveDrawerKind.More, 0.92);
            }
            else if (openPalette)
            {
                _viewModel.ToggleDrawer(ActiveDrawerKind.QuickPalette, 0.5);
            }

            if (openSettingsTools)
            {
                ShowSettings(1);
            }
            else if (openSettings)
            {
                ShowSettings(0);
            }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ShowSettings(int tabIndex)
    {
        if (_viewModel is null) return;
        if (_settingsWindow is null || !_settingsWindow.IsLoaded)
        {
            _settingsWindow = new SettingsWindow(_viewModel, tabIndex);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        else
        {
            _settingsWindow.SelectTab(tabIndex);
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }
            _settingsWindow.Activate();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        _trayService?.Dispose();
        _trayService = null;
        _drawerWindow?.Close();
        _drawerWindow = null;
        _settingsWindow?.Close();
        _settingsWindow = null;
        _viewModel?.Dispose();
        _viewModel = null;
        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;
        GC.SuppressFinalize(this);
    }
}
