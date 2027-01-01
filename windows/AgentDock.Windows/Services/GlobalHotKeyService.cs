using System;
using System.Collections.Generic;
using System.Windows.Interop;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

public sealed class GlobalHotKeyService : IDisposable
{
    private IntPtr _hwnd;
    private HwndSource? _hwndSource;
    private readonly HashSet<DockHotKeyAction> _registered = new();
    private readonly Dictionary<DockHotKeyAction, bool> _conflicts = new();

    public event Action<DockHotKeyAction>? HotKeyPressed;

    public IReadOnlyDictionary<DockHotKeyAction, bool> Conflicts => _conflicts;

    public void Attach(IntPtr hwnd)
    {
        Detach();
        _hwnd = hwnd;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    public void Detach()
    {
        UnregisterAll();
        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }
        _hwnd = IntPtr.Zero;
    }

    public void RegisterAll(ISet<DockHotKeyAction> disabledActions)
    {
        UnregisterAll();
        _conflicts.Clear();

        if (_hwnd == IntPtr.Zero) return;

        uint mods = Win32Native.MOD_CONTROL | Win32Native.MOD_SHIFT | Win32Native.MOD_ALT | Win32Native.MOD_NOREPEAT;
        foreach (DockHotKeyAction action in Enum.GetValues<DockHotKeyAction>())
        {
            if (disabledActions.Contains(action)) continue;

            bool ok = Win32Native.RegisterHotKey(_hwnd, (int)action, mods, action.VirtualKey());
            if (ok)
            {
                _registered.Add(action);
                _conflicts[action] = false;
            }
            else
            {
                _conflicts[action] = true;
            }
        }
    }

    public void UnregisterAll()
    {
        if (_hwnd != IntPtr.Zero)
        {
            foreach (DockHotKeyAction action in _registered)
            {
                _ = Win32Native.UnregisterHotKey(_hwnd, (int)action);
            }
        }
        _registered.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Native.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (Enum.IsDefined(typeof(DockHotKeyAction), id))
            {
                HotKeyPressed?.Invoke((DockHotKeyAction)id);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Detach();
    }
}
