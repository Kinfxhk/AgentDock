using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

public sealed class RoutingService
{
    public static bool IsAutoJumpSafeUrl(string? urlString)
    {
        if (string.IsNullOrWhiteSpace(urlString)) return false;
        if (!Uri.TryCreate(urlString.Trim(), UriKind.Absolute, out Uri? uri)) return false;
        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSafeWebUrl(string? urlString)
    {
        if (string.IsNullOrWhiteSpace(urlString)) return false;
        if (!Uri.TryCreate(urlString.Trim(), UriKind.Absolute, out Uri? uri)) return false;

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return uri.IsLoopback;
        }

        return false;
    }

    public static string? OpenSlot(DockSlot slot, TerminalPreference terminal)
    {
        return slot.Destination.Kind switch
        {
            DestinationKind.NativeApp => OpenNativeApp(slot),
            DestinationKind.CliSession => OpenCliSession(slot, terminal),
            DestinationKind.WebWorkspace => OpenWebWorkspace(slot),
            DestinationKind.PinnedWork => OpenWebOrPath(slot.Destination.WebUrl, slot.Destination.WorkingDirectory),
            _ => null
        };
    }

    public static string? OpenFilesWithSlot(IReadOnlyList<string> filePaths, DockSlot slot)
    {
        if (filePaths.Count == 0) return null;
        if (slot.Destination.Kind != DestinationKind.NativeApp || string.IsNullOrWhiteSpace(slot.Destination.AppPath))
        {
            return "此目標不支援直接開啟檔案";
        }

        try
        {
            string appPath = slot.Destination.AppPath;
            if (!File.Exists(appPath))
            {
                return $"找不到應用程式：{slot.DisplayLabel}";
            }

            string joinedArgs = string.Join(" ", filePaths.Select(QuoteArg));
            var psi = new ProcessStartInfo
            {
                FileName = appPath,
                Arguments = joinedArgs,
                UseShellExecute = true
            };
            Process.Start(psi);
            return null;
        }
        catch (Exception ex)
        {
            return $"無法開啟檔案：{ex.Message}";
        }
    }

    public static void OpenWorkItem(WorkItem item, IEnumerable<DockSlot> slots)
    {
        if (!string.IsNullOrWhiteSpace(item.RouteUrl) && IsSafeWebUrl(item.RouteUrl))
        {
            LaunchUrl(item.RouteUrl);
            return;
        }

        if (!string.IsNullOrWhiteSpace(item.AppId))
        {
            DockSlot? matched = slots.FirstOrDefault(s =>
                string.Equals(s.Destination.AppId, item.AppId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(s.Destination.ProcessName, item.AppId, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                _ = OpenSlot(matched, TerminalPreference.WindowsTerminal);
                return;
            }
        }

        DockSlot? byName = slots.FirstOrDefault(s =>
            string.Equals(s.CanonicalName, item.AppDisplayName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(s.DisplayLabel, item.AppDisplayName, StringComparison.OrdinalIgnoreCase));
        if (byName is not null)
        {
            _ = OpenSlot(byName, TerminalPreference.WindowsTerminal);
            return;
        }

        if (!string.IsNullOrWhiteSpace(item.OutputFilePath) && (File.Exists(item.OutputFilePath) || Directory.Exists(item.OutputFilePath)))
        {
            RevealInExplorer(item.OutputFilePath);
        }
    }

    public static void OpenPinnedWork(PinnedWorkDestination pin, DockSlot? slot)
    {
        if (!string.IsNullOrWhiteSpace(pin.RouteUrl) && IsSafeWebUrl(pin.RouteUrl))
        {
            LaunchUrl(pin.RouteUrl);
            return;
        }

        if (!string.IsNullOrWhiteSpace(pin.FolderPath) && Directory.Exists(pin.FolderPath))
        {
            if (slot is not null && slot.Destination.Kind == DestinationKind.NativeApp && !string.IsNullOrWhiteSpace(slot.Destination.AppPath) && File.Exists(slot.Destination.AppPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = slot.Destination.AppPath,
                        Arguments = QuoteArg(pin.FolderPath),
                        UseShellExecute = true
                    });
                    return;
                }
                catch
                {
                    // Fallback to Explorer
                }
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = QuoteArg(pin.FolderPath),
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore
            }
        }
    }

    public static void RevealInExplorer(DockSlot slot)
    {
        string? target = slot.Destination.AppPath ?? slot.Destination.WorkingDirectory;
        if (!string.IsNullOrWhiteSpace(target))
        {
            RevealInExplorer(target);
        }
    }

    public static void RevealInExplorer(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,{QuoteArg(path)}",
                    UseShellExecute = true
                });
            }
            else if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = QuoteArg(path),
                    UseShellExecute = true
                });
            }
        }
        catch
        {
            // Ignore shell failures
        }
    }

    public static void CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch
        {
            // Clipboard may transiently be locked by another process
        }
    }

    private static string? OpenNativeApp(DockSlot slot)
    {
        string? procName = slot.Destination.ProcessName;
        if (string.IsNullOrWhiteSpace(procName) && !string.IsNullOrWhiteSpace(slot.Destination.AppPath))
        {
            procName = Path.GetFileNameWithoutExtension(slot.Destination.AppPath);
        }

        // First try activating an existing window for this running process
        if (!string.IsNullOrWhiteSpace(procName) && TryBringProcessToFront(procName))
        {
            return null;
        }

        // Launch MSIX / Store App cleanly via explorer.exe shell:AppsFolder\<AUMID>
        if (!string.IsNullOrWhiteSpace(slot.Destination.AppUserModelId) && IsSafeAumid(slot.Destination.AppUserModelId))
        {
            if (string.IsNullOrWhiteSpace(slot.Destination.AppPath) || !File.Exists(slot.Destination.AppPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"shell:AppsFolder\\{slot.Destination.AppUserModelId.Trim()}",
                        UseShellExecute = true
                    });
                    return null;
                }
                catch (Exception ex)
                {
                    return $"啟動 {slot.DisplayLabel} 失敗：{ex.Message}";
                }
            }
        }

        string? appPath = slot.Destination.AppPath;
        if (string.IsNullOrWhiteSpace(appPath) || !File.Exists(appPath))
        {
            return $"找不到程式：{slot.DisplayLabel}";
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = appPath,
                Arguments = slot.Destination.Arguments ?? string.Empty,
                UseShellExecute = true
            };
            Process.Start(psi);
            return null;
        }
        catch (Exception ex)
        {
            return $"啟動 {slot.DisplayLabel} 失敗：{ex.Message}";
        }
    }

    private static bool TryBringProcessToFront(string processName)
    {
        try
        {
            Process[] procs = Process.GetProcessesByName(processName);
            try
            {
                foreach (Process p in procs)
                {
                    IntPtr hwnd = p.MainWindowHandle;
                    if (hwnd != IntPtr.Zero && Win32Native.IsWindow(hwnd))
                    {
                        if (Win32Native.IsIconic(hwnd))
                        {
                            _ = Win32Native.ShowWindow(hwnd, Win32Native.SW_RESTORE);
                        }
                        else
                        {
                            _ = Win32Native.ShowWindow(hwnd, Win32Native.SW_SHOW);
                        }
                        _ = Win32Native.SetForegroundWindow(hwnd);
                        return true;
                    }
                }
            }
            finally
            {
                foreach (Process p in procs) p.Dispose();
            }
        }
        catch
        {
            // Ignore enumeration errors
        }
        return false;
    }

    private static string? OpenCliSession(DockSlot slot, TerminalPreference terminal)
    {
        string cmd = (slot.Destination.CliCommand ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cmd))
        {
            return "未設定 CLI 指令";
        }

        string workDir = !string.IsNullOrWhiteSpace(slot.Destination.WorkingDirectory) && Directory.Exists(slot.Destination.WorkingDirectory)
            ? slot.Destination.WorkingDirectory
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        try
        {
            if (terminal == TerminalPreference.WindowsTerminal && IsCommandAvailable("wt.exe"))
            {
                string psShell = IsCommandAvailable("pwsh.exe") ? "pwsh.exe" : "powershell.exe";
                Process.Start(new ProcessStartInfo
                {
                    FileName = "wt.exe",
                    Arguments = $"-d {QuoteArg(workDir)} {psShell} -NoExit -Command {QuoteArg(cmd)}",
                    UseShellExecute = true
                });
                return null;
            }

            if (terminal == TerminalPreference.Cmd)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/K {cmd}",
                    WorkingDirectory = workDir,
                    UseShellExecute = true
                });
                return null;
            }

            string shellExe = IsCommandAvailable("pwsh.exe") ? "pwsh.exe" : "powershell.exe";
            Process.Start(new ProcessStartInfo
            {
                FileName = shellExe,
                Arguments = $"-NoExit -Command {QuoteArg(cmd)}",
                WorkingDirectory = workDir,
                UseShellExecute = true
            });
            return null;
        }
        catch (Exception ex)
        {
            return $"無法開啟終端機：{ex.Message}";
        }
    }

    private static string? OpenWebWorkspace(DockSlot slot)
    {
        if (!IsSafeWebUrl(slot.Destination.WebUrl))
        {
            return "不安全的網址（僅支援 https:// 或本機 http://）";
        }

        LaunchUrl(slot.Destination.WebUrl!);
        return null;
    }

    private static string? OpenWebOrPath(string? webUrl, string? path)
    {
        if (!string.IsNullOrWhiteSpace(webUrl) && IsSafeWebUrl(webUrl))
        {
            LaunchUrl(webUrl);
            return null;
        }

        if (!string.IsNullOrWhiteSpace(path))
        {
            RevealInExplorer(path);
        }
        return null;
    }

    private static void LaunchUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore browser launch error
        }
    }

    private static bool IsCommandAvailable(string exeName)
    {
        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (string dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (File.Exists(Path.Combine(dir, exeName)))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsSafeAumid(string aumid)
    {
        string trimmed = aumid.Trim();
        if (trimmed.Length is < 2 or > 220) return false;
        foreach (char c in trimmed)
        {
            bool allowed = char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or '!' or '\\' or '{' or '}' or ':' or ' ';
            if (!allowed) return false;
        }
        return true;
    }

    private static string QuoteArg(string value)
    {
        string escaped = value.Replace("\"", "\\\"");
        return $"\"{escaped}\"";
    }
}
