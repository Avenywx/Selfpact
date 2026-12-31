// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FiveHourLimit.Core.Models;
using Forms = System.Windows.Forms;
using Rectangle = System.Drawing.Rectangle;

namespace FiveHourLimit.App.Views;

internal sealed class OsdReminderWindow : Window
{
    private const int ExtendedFrameBounds = 9;
    private const int ExtendedStyle = -20;
    private const int Transparent = 0x00000020;
    private const int ToolWindow = 0x00000080;
    private const int NoActivate = 0x08000000;
    private const uint MoveOnlyNoActivate = 0x0001 | 0x0004 | 0x0010;
    private const int DurationMilliseconds = 4000;

    private readonly TextBlock _label;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(125) };
    private IntPtr _target;
    private long _hideAt;

    public OsdReminderWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;

        _label = new TextBlock
        {
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 247, 244)),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Content = new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(228, 16, 16, 16)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 96, 96, 96)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(14, 6, 14, 7),
            ClipToBounds = true,
            Child = _label
        };

        _timer.Tick += (_, _) =>
        {
            if (Environment.TickCount64 >= _hideAt || GetForegroundWindow() != _target)
            {
                HideReminder();
            }
        };
        Closed += (_, _) => _timer.Stop();
    }

    public void ShowOn(IntPtr target, string text, OsdSettings settings)
    {
        if (target == IntPtr.Zero || GetForegroundWindow() != target)
        {
            return;
        }

        var screen = Forms.Screen.FromHandle(target).Bounds;
        var bounds = screen;
        if (settings.RelativeToWindow)
        {
            if (DwmGetWindowAttribute(target, ExtendedFrameBounds, out var targetRect, Marshal.SizeOf<Rect>()) != 0
                && !GetWindowRect(target, out targetRect))
            {
                return;
            }

            bounds = Rectangle.Intersect(targetRect.ToRectangle(), screen);
        }

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        Opacity = 0;
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        Move(hwnd, bounds.Left, bounds.Top);

        var dpi = VisualTreeHelper.GetDpi(this);
        MaxWidth = bounds.Width / dpi.DpiScaleX;
        MaxHeight = bounds.Height / dpi.DpiScaleY;
        _label.Text = text;
        _label.FontSize = Math.Clamp(settings.FontSize, OsdSettings.MinFontSize, OsdSettings.MaxFontSize);
        Show();
        UpdateLayout();

        if (!GetWindowRect(hwnd, out var overlayRect) || GetForegroundWindow() != target)
        {
            HideReminder();
            return;
        }

        var overlaySize = overlayRect.ToRectangle().Size;
        var x = bounds.Left + GetOffset(bounds.Width, overlaySize.Width, settings.XPercent);
        var y = bounds.Top + GetOffset(bounds.Height, overlaySize.Height, settings.YPercent);
        Move(hwnd, x, y);
        Opacity = 1;
        _target = target;
        _hideAt = Environment.TickCount64 + DurationMilliseconds;
        _timer.Start();
    }

    public void HideReminder()
    {
        _timer.Stop();
        Hide();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        // Layered windows need a native style for clicks to reach a different process.
        SetWindowLongW(hwnd, ExtendedStyle, GetWindowLongW(hwnd, ExtendedStyle) | Transparent | ToolWindow | NoActivate);
    }

    private static int GetOffset(int size, int overlaySize, int percent) =>
        Math.Max(0, size - overlaySize) * Math.Clamp(percent, 0, 100) / 100;

    private static void Move(IntPtr hwnd, int x, int y) => SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, MoveOnlyNoActivate);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Rect value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLongW(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLongW(IntPtr hwnd, int index, int value);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }
}
