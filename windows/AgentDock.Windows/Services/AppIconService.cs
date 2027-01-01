using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using AgentDock.Windows.Interop;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

public sealed class AppIconService
{
    private readonly ConcurrentDictionary<string, BitmapSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public BitmapSource? GetIcon(DockSlot slot)
    {
        if (slot.Destination.Kind != DestinationKind.NativeApp)
        {
            return null;
        }
        return GetIconForPath(slot.Destination.AppPath);
    }

    public BitmapSource? GetIconForPath(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        string normalized = filePath.Trim().Trim('"');
        return _cache.GetOrAdd(normalized, ExtractIconBitmap);
    }

    private static BitmapSource? ExtractIconBitmap(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        // First try SHGetFileInfo for shell-resolved large icon
        try
        {
            var shinfo = new Win32Native.SHFILEINFO();
            IntPtr res = Win32Native.SHGetFileInfo(
                filePath,
                0,
                out shinfo,
                (uint)Marshal.SizeOf<Win32Native.SHFILEINFO>(),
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
            // Fall through to Icon.ExtractAssociatedIcon
        }

        try
        {
            using Icon? icon = Icon.ExtractAssociatedIcon(filePath);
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
}
