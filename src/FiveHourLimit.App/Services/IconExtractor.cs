// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.App.Services;

/// <summary>Loads the icon Windows shows for an executable, falling back to the generic application icon.</summary>
public static class IconExtractor
{
    private const uint FileAttributeNormal = 0x80;
    private const uint FlagsIcon = 0x100;
    private const uint FlagsSmallIcon = 0x1;
    private const uint FlagsUseFileAttributes = 0x10;

    private static readonly ConcurrentDictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource GetIcon(string exeName, string? knownPath = null) =>
        Cache.GetOrAdd(knownPath ?? exeName, static (_, source) => LoadIcon(source.knownPath ?? AppDisplay.ResolvePath(source.exeName)), (knownPath, exeName));

    private static ImageSource LoadIcon(string? path)
    {
        var handle = path is null ? GetGenericIcon() : GetIconHandle(path, useFileAttributes: false);
        if (handle == IntPtr.Zero)
        {
            handle = GetGenericIcon();
        }

        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static IntPtr GetGenericIcon() => GetIconHandle("app.exe", useFileAttributes: true);

    private static IntPtr GetIconHandle(string path, bool useFileAttributes)
    {
        var info = new ShFileInfo();
        var flags = FlagsIcon | FlagsSmallIcon | (useFileAttributes ? FlagsUseFileAttributes : 0);
        return SHGetFileInfo(path, useFileAttributes ? FileAttributeNormal : 0, ref info, (uint)Marshal.SizeOf(info), flags) == IntPtr.Zero
            ? IntPtr.Zero
            : info.IconHandle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(
        string path, uint fileAttributes, ref ShFileInfo fileInfo, uint fileInfoSize, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileInfo
    {
        public IntPtr IconHandle;
        public int IconIndex;
        public uint Attributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string TypeName;
    }
}
