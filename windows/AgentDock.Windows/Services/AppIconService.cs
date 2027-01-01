using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

public sealed class AppIconService
{
    private const int DesiredIconSize = 256;

    private readonly ConcurrentDictionary<string, BitmapSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public BitmapSource? GetIcon(DockSlot slot)
    {
        if (slot.Destination.Kind != DestinationKind.NativeApp)
        {
            return null;
        }

        // 1. Prefer explicit IconSourcePath (.lnk / .ico / Squirrel icon target / shell:AppsFolder\...)
        if (!string.IsNullOrWhiteSpace(slot.Destination.IconSourcePath))
        {
            BitmapSource? fromIconSource = GetIconForSource(slot.Destination.IconSourcePath);
            if (fromIconSource is not null) return fromIconSource;
        }

        // 2. MSIX / Store App User Model ID via shell:AppsFolder\<AUMID>
        if (!string.IsNullOrWhiteSpace(slot.Destination.AppUserModelId))
        {
            BitmapSource? fromAumid = GetIconForSource($"shell:AppsFolder\\{slot.Destination.AppUserModelId.Trim()}");
            if (fromAumid is not null) return fromAumid;
        }

        // 3. Standard executable path
        return GetIconForPath(slot.Destination.AppPath);
    }

    public BitmapSource? GetIconForApp(InstalledAppInfo app)
    {
        if (!string.IsNullOrWhiteSpace(app.IconSourcePath))
        {
            BitmapSource? fromIconSource = GetIconForSource(app.IconSourcePath);
            if (fromIconSource is not null) return fromIconSource;
        }

        if (!string.IsNullOrWhiteSpace(app.AppUserModelId))
        {
            BitmapSource? fromAumid = GetIconForSource($"shell:AppsFolder\\{app.AppUserModelId.Trim()}");
            if (fromAumid is not null) return fromAumid;
        }

        return GetIconForPath(app.Path);
    }

    public BitmapSource? GetIconForPath(string? filePath)
    {
        return GetIconForSource(filePath);
    }

    public BitmapSource? GetIconForSource(string? sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return null;
        }

        string cleaned = NormalizeIconPath(sourcePath);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return null;
        }

        return _cache.GetOrAdd(cleaned, ExtractBestIconBitmap);
    }

    public static string NormalizeIconPath(string rawPath)
    {
        string trimmed = rawPath.Trim().Trim('"');
        if (trimmed.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        // Strip trailing ",index" from Windows shortcut IconLocation strings (e.g. "app.exe,0")
        int commaIdx = trimmed.LastIndexOf(',');
        if (commaIdx > 0)
        {
            string suffix = trimmed[(commaIdx + 1)..].Trim();
            if (int.TryParse(suffix, out _))
            {
                trimmed = trimmed[..commaIdx].Trim().Trim('"');
            }
        }

        return Environment.ExpandEnvironmentVariables(trimmed);
    }

    private static BitmapSource? ExtractBestIconBitmap(string parsingName)
    {
        bool isShellUri = parsingName.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
        if (!isShellUri && !File.Exists(parsingName))
        {
            return null;
        }

        // 1. Primary path: 256x256 HD icon via IShellItemImageFactory (supports .exe, .lnk, .ico, AND shell:AppsFolder\<AUMID>)
        BitmapSource? hdBitmap = ExtractViaShellItemImageFactory(parsingName, isShellUri);
        if (hdBitmap is not null)
        {
            return hdBitmap;
        }

        if (isShellUri)
        {
            return null;
        }

        // 2. Fallback: SHGetFileInfo large icon
        try
        {
            int hrSize = Marshal.SizeOf<Win32Native.SHFILEINFO>();
            IntPtr res = Win32Native.SHGetFileInfo(
                parsingName,
                0,
                out Win32Native.SHFILEINFO shinfo,
                (uint)hrSize,
                Win32Native.SHGFI_ICON | Win32Native.SHGFI_LARGEICON);

            if (res != IntPtr.Zero && shinfo.hIcon != IntPtr.Zero)
            {
                try
                {
                    BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                        shinfo.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bmp.Freeze();
                    return bmp;
                }
                finally
                {
                    _ = Win32Native.DestroyIcon(shinfo.hIcon);
                }
            }
        }
        catch
        {
            // Fall through to ExtractAssociatedIcon
        }

        // 3. Final fallback: Icon.ExtractAssociatedIcon
        try
        {
            using Icon? icon = Icon.ExtractAssociatedIcon(parsingName);
            if (icon is not null)
            {
                BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                return bmp;
            }
        }
        catch
        {
            // Ignore unreadable icons
        }

        return null;
    }

    private static BitmapSource? ExtractViaShellItemImageFactory(string parsingName, bool isShellUri)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            return ExtractShellBitmapOnSta(parsingName, isShellUri);
        }

        BitmapSource? result = null;
        var staThread = new Thread(() =>
        {
            result = ExtractShellBitmapOnSta(parsingName, isShellUri);
        })
        {
            IsBackground = true
        };
        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join(1500);
        return result;
    }

    private static BitmapSource? ExtractShellBitmapOnSta(string parsingName, bool isShellUri)
    {
        Win32Native.IShellItemImageFactory? factory = null;
        try
        {
            Guid iid = Win32Native.IID_IShellItemImageFactory;
            int hr = Win32Native.SHCreateItemFromParsingName(parsingName, IntPtr.Zero, in iid, out factory);
            if (hr != 0 || factory is null)
            {
                return null;
            }

            var size = new Win32Native.SIZE(DesiredIconSize, DesiredIconSize);
            IntPtr hBitmap = IntPtr.Zero;

            // For shell:AppsFolder MSIX apps, BIGGERSIZEOK without ICONONLY retrieves the crisp 256x256 package logo.
            // For regular .exe/.lnk/.ico files, try ICONONLY | BIGGERSIZEOK first so we never get file thumbnails.
            uint primaryFlags = isShellUri
                ? Win32Native.SIIGBF_BIGGERSIZEOK
                : (Win32Native.SIIGBF_ICONONLY | Win32Native.SIIGBF_BIGGERSIZEOK);

            uint secondaryFlags = isShellUri
                ? (Win32Native.SIIGBF_ICONONLY | Win32Native.SIIGBF_BIGGERSIZEOK)
                : Win32Native.SIIGBF_BIGGERSIZEOK;

            int imgHr = factory.GetImage(size, primaryFlags, out hBitmap);
            if ((imgHr != 0 || hBitmap == IntPtr.Zero) && secondaryFlags != primaryFlags)
            {
                imgHr = factory.GetImage(size, secondaryFlags, out hBitmap);
            }

            if (imgHr != 0 || hBitmap == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                BitmapSource bmp = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                return bmp;
            }
            finally
            {
                _ = Win32Native.DeleteObject(hBitmap);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            if (factory is not null && Marshal.IsComObject(factory))
            {
                Marshal.ReleaseComObject(factory);
            }
        }
    }
}
