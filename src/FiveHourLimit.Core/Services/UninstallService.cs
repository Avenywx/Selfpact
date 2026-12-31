// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;

namespace FiveHourLimit.Core.Services;

/// <summary>
/// Removes the scheduled startup task, deletes the data folder, and schedules deletion of the running
/// executable itself once the process exits. Never touches sibling files in the executable's folder.
/// </summary>
public static class UninstallService
{
    public static bool CanDeleteExecutable(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            return false;
        }

        var name = Path.GetFileName(exePath);
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
               && !name.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)
               && !name.Equals("testhost.exe", StringComparison.OrdinalIgnoreCase);
    }

    public static ProcessStartInfo BuildCleanupProcessStartInfo(string? exePath, string dataDirectory)
    {
        var deleteExe = CanDeleteExecutable(exePath);
        var script = deleteExe
            ? "for /L %i in (1,1,30) do (del /f /q \"!FHL_EXE!\" 2>nul & rmdir /s /q \"!FHL_DATA!\" 2>nul & (if not exist \"!FHL_EXE!\" if not exist \"!FHL_DATA!\" exit /b 0) & ping -n 2 127.0.0.1 >nul)"
            : "for /L %i in (1,1,30) do (rmdir /s /q \"!FHL_DATA!\" 2>nul & (if not exist \"!FHL_DATA!\" exit /b 0) & ping -n 2 127.0.0.1 >nul)";

        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = $"/v:on /c \"{script}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath()
        };

        startInfo.Environment["FHL_DATA"] = dataDirectory;
        if (deleteExe)
        {
            startInfo.Environment["FHL_EXE"] = exePath!;
        }

        return startInfo;
    }

    public static void TryDeleteDataDirectory(string dataDirectory)
    {
        if (!Directory.Exists(dataDirectory))
        {
            return;
        }

        try
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
        catch (Exception)
        {
            // Any file still open (such as the log) is removed by the post-exit cleanup process.
        }
    }

    public static string? FindInnoUninstaller(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return null;
        }

        var directory = Path.GetDirectoryName(exePath);
        if (string.IsNullOrEmpty(directory))
        {
            return null;
        }

        var candidate = Path.Combine(directory, "unins000.exe");
        return File.Exists(candidate) ? candidate : null;
    }

    public static ProcessStartInfo BuildInnoCleanupProcessStartInfo(string uninstallerPath, string dataDirectory)
    {
        // Wait briefly for the main executable to exit before invoking Inno Setup's uninstaller, then
        // retry removing the data folder so files that were still open (such as app.log) are deleted.
        const string script =
            "ping -n 3 127.0.0.1 >nul & \"!FHL_UNINS!\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART " +
            "& for /L %i in (1,1,30) do (rmdir /s /q \"!FHL_DATA!\" 2>nul & (if not exist \"!FHL_DATA!\" exit /b 0) & ping -n 2 127.0.0.1 >nul)";

        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = $"/v:on /c \"{script}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath()
        };

        startInfo.Environment["FHL_UNINS"] = uninstallerPath;
        startInfo.Environment["FHL_DATA"] = dataDirectory;
        return startInfo;
    }

    public static void ScheduleCleanupAfterExit(string? exePath, string dataDirectory)
    {
        var uninstaller = FindInnoUninstaller(exePath);
        var startInfo = uninstaller is not null
            ? BuildInnoCleanupProcessStartInfo(uninstaller, dataDirectory)
            : BuildCleanupProcessStartInfo(exePath, dataDirectory);
        Process.Start(startInfo)?.Dispose();
    }
}
