// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Runtime.InteropServices;
using System.Text;

namespace FiveHourLimit.Core.Tracking;

public static class WindowsSession
{
    /// <summary>
    /// False while the workstation is locked or the session is disconnected. A display that is merely asleep
    /// keeps the session active, which is what the requirements ask for.
    /// </summary>
    public static bool IsActive()
    {
        if (NativeMethods.WTSQuerySessionInformation(
                NativeMethods.WtsCurrentServerHandle,
                NativeMethods.WtsCurrentSession,
                NativeMethods.WtsConnectState,
                out var buffer,
                out _)
            && buffer != IntPtr.Zero)
        {
            try
            {
                if (Marshal.ReadInt32(buffer) != NativeMethods.WtsActive)
                {
                    return false;
                }
            }
            finally
            {
                NativeMethods.WTSFreeMemory(buffer);
            }
        }

        // While locked, the input desktop belongs to the logon UI and cannot be opened by ordinary processes.
        var desktop = NativeMethods.OpenInputDesktop(0, false, NativeMethods.DesktopReadObjects);
        if (desktop == IntPtr.Zero)
        {
            return Marshal.GetLastWin32Error() != NativeMethods.ErrorAccessDenied;
        }

        NativeMethods.CloseDesktop(desktop);
        return true;
    }
}

public static class WindowInspector
{
    public static string? GetForegroundExeName() => GetForegroundApp().ExeName;

    public static (IntPtr Window, string? ExeName) GetForegroundApp()
    {
        var window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero)
        {
            return (IntPtr.Zero, null);
        }

        var processId = GetOwningProcessId(window);
        var path = processId == 0 ? null : GetProcessImagePath(processId);
        return (window, path is null ? null : Path.GetFileName(path));
    }

    public static uint GetOwningProcessId(IntPtr window)
    {
        NativeMethods.GetWindowThreadProcessId(window, out var processId);

        // The visible window of a store app belongs to ApplicationFrameHost; the app itself owns a child window.
        if (GetClassName(window) == "ApplicationFrameWindow")
        {
            uint appProcessId = 0;
            NativeMethods.EnumChildWindows(
                window,
                (child, _) =>
                {
                    if (GetClassName(child) != "Windows.UI.Core.CoreWindow")
                    {
                        return true;
                    }

                    NativeMethods.GetWindowThreadProcessId(child, out appProcessId);
                    return false;
                },
                IntPtr.Zero);

            if (appProcessId != 0)
            {
                return appProcessId;
            }
        }

        return processId;
    }

    public static string? GetProcessImagePath(uint processId)
    {
        var process = NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = new StringBuilder(1024);
            uint size = (uint)buffer.Capacity;
            return NativeMethods.QueryFullProcessImageName(process, 0, buffer, ref size)
                ? buffer.ToString(0, (int)size)
                : null;
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }

    private static string GetClassName(IntPtr window)
    {
        var buffer = new StringBuilder(256);
        var length = NativeMethods.GetClassName(window, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString(0, length) : "";
    }
}
