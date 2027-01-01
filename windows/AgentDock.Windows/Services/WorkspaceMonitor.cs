using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Timers;
using AgentDock.Windows.Interop;

namespace AgentDock.Windows.Services;

public sealed class WorkspaceMonitor : IDisposable
{
    private readonly Timer _timer;
    private readonly int _ownPid;
    private HashSet<string> _lastRunning = new(StringComparer.OrdinalIgnoreCase);
    private string? _lastForegroundProcess;
    private IntPtr _lastExternalForegroundHwnd;

    public event Action<IReadOnlySet<string>, string?>? StateChanged;

    public IntPtr LastExternalForegroundHwnd => _lastExternalForegroundHwnd;

    public WorkspaceMonitor()
    {
        _ownPid = Environment.ProcessId;
        _timer = new Timer(1200) { AutoReset = true };
        _timer.Elapsed += (_, _) => Poll();
    }

    public void Start()
    {
        Poll();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    private void Poll()
    {
        var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (Process proc in Process.GetProcesses())
            {
                try
                {
                    if (!string.IsNullOrEmpty(proc.ProcessName))
                    {
                        running.Add(proc.ProcessName);
                    }
                }
                catch
                {
                    // Ignore inaccessible processes
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
            // Ignore transient snapshot errors
        }

        string? foregroundProc = _lastForegroundProcess;
        try
        {
            IntPtr hwnd = Win32Native.GetForegroundWindow();
            if (hwnd != IntPtr.Zero)
            {
                _ = Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid > 0 && pid != (uint)_ownPid)
                {
                    _lastExternalForegroundHwnd = hwnd;
                    using Process p = Process.GetProcessById((int)pid);
                    foregroundProc = p.ProcessName;
                }
            }
        }
        catch
        {
            // Process may have exited between GetForegroundWindow and GetProcessById
        }

        bool changed = !string.Equals(foregroundProc, _lastForegroundProcess, StringComparison.OrdinalIgnoreCase)
            || !running.SetEquals(_lastRunning);

        if (changed)
        {
            _lastRunning = running;
            _lastForegroundProcess = foregroundProc;
            StateChanged?.Invoke(running, foregroundProc);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
    }
}
