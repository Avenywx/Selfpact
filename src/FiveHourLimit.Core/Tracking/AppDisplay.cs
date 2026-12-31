// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32;

namespace FiveHourLimit.Core.Tracking;

/// <summary>Finds a readable name for an executable file name. Falls back to the file name without extension.</summary>
public static class AppDisplay
{
    private static readonly ConcurrentDictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);

    public static string GetDisplayName(string exeName) =>
        Names.GetOrAdd(exeName, static exe => Describe(exe, ResolvePath(exe)));

    /// <summary>Remembers the name of an executable the user just picked, even when it is not running.</summary>
    public static void Remember(string exeName, string? path)
    {
        if (path is not null)
        {
            Names[exeName] = Describe(exeName, path);
        }
    }

    public static string? ResolvePath(string exeName)
    {
        try
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exeName));
            try
            {
                foreach (var process in processes)
                {
                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(path))
                        {
                            return path;
                        }
                    }
                    catch (Exception)
                    {
                        // The process may be protected; try the next one.
                    }
                }
            }
            finally
            {
                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }
        }
        catch (Exception)
        {
            // Enumerating processes can fail; the registry lookup below is the fallback.
        }

        var keyPath = $@"Software\Microsoft\Windows\CurrentVersion\App Paths\{exeName}";
        using var key = Registry.CurrentUser.OpenSubKey(keyPath) ?? Registry.LocalMachine.OpenSubKey(keyPath);
        var registered = key?.GetValue(null) as string;
        return string.IsNullOrWhiteSpace(registered) ? null : Environment.ExpandEnvironmentVariables(registered.Trim('"'));
    }

    private static string Describe(string exeName, string? path)
    {
        var fallback = Path.GetFileNameWithoutExtension(exeName);
        if (path is null)
        {
            return fallback;
        }

        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            var name = string.IsNullOrWhiteSpace(info.FileDescription) ? info.ProductName : info.FileDescription;
            return string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
