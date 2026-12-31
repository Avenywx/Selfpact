// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace FiveHourLimit.App.Services;

/// <summary>
/// Wires native-feeling Windows 10 caption button commands and maximize inset margins for custom WindowChrome windows.
/// </summary>
public static class Win10Window
{
    public static readonly DependencyProperty EnableChromeProperty = DependencyProperty.RegisterAttached(
        "EnableChrome",
        typeof(bool),
        typeof(Win10Window),
        new PropertyMetadata(false, OnEnableChromeChanged));

    public static bool GetEnableChrome(Window window) => (bool)window.GetValue(EnableChromeProperty);

    public static void SetEnableChrome(Window window, bool value) => window.SetValue(EnableChromeProperty, value);

    public static readonly DependencyProperty MaximizePaddingProperty = DependencyProperty.RegisterAttached(
        "MaximizePadding",
        typeof(Thickness),
        typeof(Win10Window),
        new PropertyMetadata(new Thickness(0)));

    public static Thickness GetMaximizePadding(Window window) => (Thickness)window.GetValue(MaximizePaddingProperty);

    public static void SetMaximizePadding(Window window, Thickness value) => window.SetValue(MaximizePaddingProperty, value);

    private static void OnEnableChromeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Window window || e.NewValue is not true)
        {
            return;
        }

        window.CommandBindings.Add(new CommandBinding(
            SystemCommands.CloseWindowCommand,
            (_, _) => SystemCommands.CloseWindow(window)));
        window.CommandBindings.Add(new CommandBinding(
            SystemCommands.MinimizeWindowCommand,
            (_, _) => SystemCommands.MinimizeWindow(window),
            (_, args) => args.CanExecute = window.ResizeMode != ResizeMode.NoResize));
        window.CommandBindings.Add(new CommandBinding(
            SystemCommands.MaximizeWindowCommand,
            (_, _) => SystemCommands.MaximizeWindow(window),
            (_, args) => args.CanExecute = window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip));
        window.CommandBindings.Add(new CommandBinding(
            SystemCommands.RestoreWindowCommand,
            (_, _) => SystemCommands.RestoreWindow(window),
            (_, args) => args.CanExecute = window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip));

        window.StateChanged += (_, _) => UpdateMaximizePadding(window);
        window.Loaded += (_, _) => UpdateMaximizePadding(window);
        window.SourceInitialized += (_, _) =>
        {
            if (window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip)
            {
                HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)?.AddHook(MaximizeHook);
            }
        };
    }

    private static void UpdateMaximizePadding(Window window)
    {
        if (window.WindowState == WindowState.Maximized)
        {
            // Prevent content from bleeding under the taskbar/screen edges when maximizing a WindowChrome window.
            var frame = SystemParameters.WindowResizeBorderThickness;
            SetMaximizePadding(window, new Thickness(frame.Left + 3, frame.Top + 3, frame.Right + 3, frame.Bottom + 3));
        }
        else
        {
            SetMaximizePadding(window, new Thickness(0));
        }
    }

    private static System.IntPtr MaximizeHook(
        System.IntPtr hwnd, int msg, System.IntPtr wParam, System.IntPtr lParam, ref bool handled)
    {
        const int WmGetMinMaxInfo = 0x0024;
        if (msg == WmGetMinMaxInfo)
        {
            WmGetMinMaxInfoHandler(hwnd, lParam);
            handled = true;
        }

        return System.IntPtr.Zero;
    }

    private static void WmGetMinMaxInfoHandler(System.IntPtr hwnd, System.IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor != System.IntPtr.Zero)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                var work = info.Work;
                var full = info.Monitor;
                mmi.MaxPosition.X = work.Left - full.Left;
                mmi.MaxPosition.Y = work.Top - full.Top;
                mmi.MaxSize.X = work.Right - work.Left;
                mmi.MaxSize.Y = work.Bottom - work.Top;
            }
        }

        Marshal.StructureToPtr(mmi, lParam, true);
    }

    private const int MonitorDefaultToNearest = 0x00000002;

    [DllImport("user32.dll")]
    private static extern System.IntPtr MonitorFromWindow(System.IntPtr hwnd, int flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(System.IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Point Reserved;
        public Point MaxSize;
        public Point MaxPosition;
        public Point MinTrackSize;
        public Point MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public int Flags;
    }
}
