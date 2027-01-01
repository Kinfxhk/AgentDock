using System;
using System.Drawing;
using AgentDock.Windows.Interop;

namespace AgentDock.Windows.Services;

public sealed class WindowFitService
{
    private IntPtr _lastWindowHwnd;
    private Win32Native.RECT _lastOriginalRect;
    private bool _hasUndo;

    public bool CanUndo => _hasUndo && _lastWindowHwnd != IntPtr.Zero && Win32Native.IsWindow(_lastWindowHwnd);

    public string FitWindowBesideRail(IntPtr targetHwnd, Rectangle monitorBounds, double fitMarginDips, double dpiScale)
    {
        if (targetHwnd == IntPtr.Zero || !Win32Native.IsWindow(targetHwnd) || !Win32Native.IsWindowVisible(targetHwnd))
        {
            return "找不到可調整的目標視窗";
        }

        if (!Win32Native.GetWindowRect(targetHwnd, out Win32Native.RECT currentRect))
        {
            return "無法讀取目前視窗位置";
        }

        if (Win32Native.IsIconic(targetHwnd))
        {
            _ = Win32Native.ShowWindow(targetHwnd, Win32Native.SW_RESTORE);
        }

        int marginPx = (int)Math.Round(fitMarginDips * dpiScale);
        int targetLeft = monitorBounds.Left + marginPx;
        int targetTop = monitorBounds.Top + (int)Math.Round(12 * dpiScale);
        int targetWidth = Math.Max(420, monitorBounds.Width - marginPx - (int)Math.Round(12 * dpiScale));
        int targetHeight = Math.Max(360, monitorBounds.Height - (int)Math.Round(24 * dpiScale));

        _lastWindowHwnd = targetHwnd;
        _lastOriginalRect = currentRect;
        _hasUndo = true;

        bool ok = Win32Native.SetWindowPos(
            targetHwnd,
            IntPtr.Zero,
            targetLeft,
            targetTop,
            targetWidth,
            targetHeight,
            Win32Native.SWP_NOZORDER | Win32Native.SWP_SHOWWINDOW);

        return ok ? "已將視窗貼齊側欄（可於系統匣一鍵還原）" : "無法調整該視窗位置（可能需管理員權限）";
    }

    public string UndoLastFit()
    {
        if (!CanUndo)
        {
            return "沒有可還原的視窗位置";
        }

        bool ok = Win32Native.SetWindowPos(
            _lastWindowHwnd,
            IntPtr.Zero,
            _lastOriginalRect.Left,
            _lastOriginalRect.Top,
            _lastOriginalRect.Width,
            _lastOriginalRect.Height,
            Win32Native.SWP_NOZORDER | Win32Native.SWP_SHOWWINDOW);

        _hasUndo = false;
        return ok ? "已還原視窗原本位置" : "無法還原視窗位置";
    }
}
