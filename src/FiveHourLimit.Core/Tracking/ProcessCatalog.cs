// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;
using System.Text;

namespace FiveHourLimit.Core.Tracking;

public sealed record RunningApp(string ExeName, string Path, string WindowTitle);

public static class ProcessCatalog
{
    public static IReadOnlyList<RunningApp> GetRunningApps()
    {
        using var current = Process.GetCurrentProcess();
        var sessionId = current.SessionId;
        var titles = GetVisibleWindowTitles();
        var apps = new Dictionary<string, RunningApp>(StringComparer.OrdinalIgnoreCase);

        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                var pid = (uint)process.Id;
                if (pid == Environment.ProcessId
                    || !NativeMethods.ProcessIdToSessionId(pid, out var processSessionId)
                    || processSessionId != sessionId)
                {
                    continue;
                }

                var path = WindowInspector.GetProcessImagePath(pid);
                if (path is null || !Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var exeName = Path.GetFileName(path);
                var title = titles.GetValueOrDefault(pid) ?? "";
                if (!apps.TryGetValue(exeName, out var existing) || (existing.WindowTitle.Length == 0 && title.Length != 0))
                {
                    apps[exeName] = new RunningApp(exeName, path, title);
                }
            }
        }

        return apps.Values.OrderBy(app => app.WindowTitle.Length == 0)
            .ThenBy(app => app.ExeName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static Dictionary<uint, string> GetVisibleWindowTitles()
    {
        var titles = new Dictionary<uint, string>();
        NativeMethods.EnumWindows(
            (window, _) =>
            {
                if (NativeMethods.IsWindowVisible(window)
                    && NativeMethods.GetWindow(window, NativeMethods.GwOwner) == IntPtr.Zero
                    && (NativeMethods.GetWindowLong(window, NativeMethods.GwlExStyle) & NativeMethods.WsExToolWindow) == 0
                    && !IsCloaked(window))
                {
                    var title = GetWindowText(window);
                    if (!string.IsNullOrWhiteSpace(title))
                    {
                        titles.TryAdd(WindowInspector.GetOwningProcessId(window), title);
                    }
                }

                return true;
            },
            IntPtr.Zero);
        return titles;
    }

    private static string GetWindowText(IntPtr window)
    {
        var buffer = new StringBuilder(512);
        var length = NativeMethods.GetWindowText(window, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString(0, length) : "";
    }

    private static bool IsCloaked(IntPtr window) =>
        NativeMethods.DwmGetWindowAttribute(window, NativeMethods.DwmwaCloaked, out var cloaked, sizeof(int)) == 0
        && cloaked != 0;
}
