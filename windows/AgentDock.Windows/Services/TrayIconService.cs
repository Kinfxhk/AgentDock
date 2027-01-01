using System;
using System.Drawing;
using System.Windows;
using AgentDock.Windows.Models;
using AgentDock.Windows.State;
using AgentDock.Windows.Themes;
using Forms = System.Windows.Forms;

namespace AgentDock.Windows.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly DockViewModel _vm;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Icon? _ownedIcon;

    public TrayIconService(DockViewModel vm)
    {
        _vm = vm;
        _menu = new Forms.ContextMenuStrip();
        _menu.Opening += (_, _) => RebuildMenu();

        _ownedIcon = LoadAppIcon();
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "AgentDock — Windows 11 AI Dock",
            Icon = _ownedIcon ?? SystemIcons.Application,
            ContextMenuStrip = _menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                Application.Current.Dispatcher.Invoke(() => _vm.ToggleDrawer(ActiveDrawerKind.Inbox, 0.08));
            }
        };

        RebuildMenu();
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();

        var openInbox = new Forms.ToolStripMenuItem("開啟工作匣 (Ctrl+Shift+Alt+J)");
        openInbox.Click += (_, _) => Dispatch(() => _vm.ToggleDrawer(ActiveDrawerKind.Inbox, 0.08));
        _menu.Items.Add(openInbox);

        var openPalette = new Forms.ToolStripMenuItem("快速搜尋 (Ctrl+Shift+Alt+K)");
        openPalette.Click += (_, _) => Dispatch(() => _vm.ToggleDrawer(ActiveDrawerKind.QuickPalette, 0.5));
        _menu.Items.Add(openPalette);

        _menu.Items.Add(new Forms.ToolStripSeparator());

        var themeMenu = new Forms.ToolStripMenuItem("外觀主題");
        foreach (DockThemeId themeId in ThemeRegistry.AllThemes)
        {
            DockThemePalette pal = ThemeRegistry.GetPalette(themeId);
            var item = new Forms.ToolStripMenuItem(pal.DisplayName)
            {
                Checked = _vm.ThemeId == themeId
            };
            DockThemeId captured = themeId;
            item.Click += (_, _) => Dispatch(() => _vm.SetTheme(captured));
            themeMenu.DropDownItems.Add(item);
        }
        _menu.Items.Add(themeMenu);

        var sizeMenu = new Forms.ToolStripMenuItem("側欄尺寸");
        foreach (RailSizePreset preset in Enum.GetValues<RailSizePreset>())
        {
            var item = new Forms.ToolStripMenuItem(preset.DisplayName())
            {
                Checked = _vm.SizePreset == preset
            };
            RailSizePreset captured = preset;
            item.Click += (_, _) => Dispatch(() => _vm.SetSizePreset(captured));
            sizeMenu.DropDownItems.Add(item);
        }
        _menu.Items.Add(sizeMenu);

        _menu.Items.Add(new Forms.ToolStripSeparator());

        var giveWay = new Forms.ToolStripMenuItem("暫時讓位 5 秒 (Ctrl+Shift+Alt+L)");
        giveWay.Click += (_, _) => Dispatch(() => _vm.TriggerGiveWay(5));
        _menu.Items.Add(giveWay);

        var fitWin = new Forms.ToolStripMenuItem("視窗貼齊側欄 (Ctrl+Shift+Alt+F)");
        fitWin.Click += (_, _) => Dispatch(() => _vm.FitFrontWindowBesideRail());
        _menu.Items.Add(fitWin);

        if (_vm.CanUndoWindowFit)
        {
            var undoFit = new Forms.ToolStripMenuItem("還原上一次貼齊視窗");
            undoFit.Click += (_, _) => Dispatch(() => _vm.UndoWindowFit());
            _menu.Items.Add(undoFit);
        }

        _menu.Items.Add(new Forms.ToolStripSeparator());

        var settings = new Forms.ToolStripMenuItem("偏好設定…");
        settings.Click += (_, _) => Dispatch(() => _vm.RequestOpenSettings(0));
        _menu.Items.Add(settings);

        var exit = new Forms.ToolStripMenuItem("結束 AgentDock");
        exit.Click += (_, _) => Dispatch(() => Application.Current.Shutdown());
        _menu.Items.Add(exit);
    }

    private static void Dispatch(Action action)
    {
        Application.Current?.Dispatcher.Invoke(action);
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            Uri uri = new("pack://application:,,,/Assets/AgentDock.ico", UriKind.Absolute);
            var streamInfo = Application.GetResourceStream(uri);
            if (streamInfo?.Stream is not null)
            {
                using var stream = streamInfo.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
            // Fallback to system icon
        }
        return null;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _ownedIcon?.Dispose();
    }
}
