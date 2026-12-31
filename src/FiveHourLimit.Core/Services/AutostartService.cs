// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;
using System.Text;

namespace FiveHourLimit.Core.Services;

/// <summary>
/// Starts the application at logon through Task Scheduler with the highest privileges, so no UAC prompt
/// appears at every start.
/// </summary>
public sealed class AutostartService
{
    public const string BackgroundArgument = "--background";

    private readonly string _exePath;

    public AutostartService(string? exePath = null) =>
        _exePath = exePath ?? Environment.ProcessPath ?? throw new InvalidOperationException("Unknown executable path.");

    public bool IsEnabled() => Run($"/Query /TN \"{AppInfo.ScheduledTaskName}\" /XML", out var output) == 0
                               && GetXmlElement(output, "Command") is not null;

    /// <summary>True when the registered task starts this very executable in background mode.</summary>
    public bool PointsToCurrentExecutable()
    {
        if (Run($"/Query /TN \"{AppInfo.ScheduledTaskName}\" /XML", out var output) != 0)
        {
            return false;
        }

        var command = GetXmlElement(output, "Command")?.Trim().Trim('"');
        var arguments = GetXmlElement(output, "Arguments")?.Trim();
        return string.Equals(command, _exePath, StringComparison.OrdinalIgnoreCase)
               && string.Equals(arguments, BackgroundArgument, StringComparison.OrdinalIgnoreCase);
    }

    public void Enable()
    {
        var arguments = $"/Create /TN \"{AppInfo.ScheduledTaskName}\" /TR \"\\\"{_exePath}\\\" {BackgroundArgument}\" /SC ONLOGON /RL HIGHEST /F";
        var exitCode = Run(arguments, out var output);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"schtasks failed with exit code {exitCode}: {output.Trim()}");
        }
    }

    public void Disable() => Run($"/Delete /TN \"{AppInfo.ScheduledTaskName}\" /F", out _);

    /// <summary>Creates or updates the startup task so it points to the current executable.</summary>
    public void EnsureEnabled()
    {
        if (!PointsToCurrentExecutable())
        {
            Enable();
        }
    }

    private static string? GetXmlElement(string taskXml, string tag)
    {
        var open = $"<{tag}>";
        var close = $"</{tag}>";
        var start = taskXml.IndexOf(open, StringComparison.Ordinal);
        var end = taskXml.IndexOf(close, StringComparison.Ordinal);
        return start < 0 || end <= start ? null : taskXml[(start + open.Length)..end];
    }

    private static int Run(string arguments, out string output)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8
        };

        using var process = Process.Start(startInfo)!;
        output = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode;
    }
}
