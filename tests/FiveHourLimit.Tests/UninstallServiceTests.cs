// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Tests;

public class UninstallServiceTests
{
    [Fact]
    public void CanDeleteExecutable_RejectsHostsAndNonExecutables()
    {
        using var directory = new TempDirectory();
        var textFile = directory.File("readme.txt");
        File.WriteAllText(textFile, "keep");
        var dotnetHost = directory.File("dotnet.exe");
        File.WriteAllBytes(dotnetHost, [0]);
        var realApp = directory.File("Selfpact.exe");
        File.WriteAllBytes(realApp, [0]);

        Assert.False(UninstallService.CanDeleteExecutable(null));
        Assert.False(UninstallService.CanDeleteExecutable(""));
        Assert.False(UninstallService.CanDeleteExecutable(directory.File("missing.exe")));
        Assert.False(UninstallService.CanDeleteExecutable(textFile));
        Assert.False(UninstallService.CanDeleteExecutable(dotnetHost));
        Assert.True(UninstallService.CanDeleteExecutable(realApp));
    }

    [Fact]
    public void Cleanup_DeletesLockedExeAfterExitAndDataFolderWhileKeepingSiblingFiles()
    {
        using var directory = new TempDirectory();
        var appFolder = Path.Combine(directory.File("folder with spaces"), "sub");
        var dataFolder = Path.Combine(directory.File("data with spaces"), "Selfpact");
        Directory.CreateDirectory(appFolder);
        Directory.CreateDirectory(Path.Combine(dataFolder, "logs"));

        var targetExe = Path.Combine(appFolder, "fhl-uninstall-target.exe");
        var siblingFile = Path.Combine(appFolder, "keep-me.txt");
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), targetExe);
        File.WriteAllText(siblingFile, "must survive");
        File.WriteAllText(Path.Combine(dataFolder, "config.json"), "{}");
        File.WriteAllText(Path.Combine(dataFolder, "logs", "app.log"), "log");

        // Keep the exe locked briefly while cleanup starts, mimicking a running app exiting.
        using var running = Process.Start(new ProcessStartInfo(targetExe, "-n 2 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        })!;

        UninstallService.ScheduleCleanupAfterExit(targetExe, dataFolder);
        Assert.True(running.WaitForExit(5000));

        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while ((File.Exists(targetExe) || Directory.Exists(dataFolder)) && DateTimeOffset.UtcNow < deadline)
        {
            Thread.Sleep(200);
        }

        Assert.False(File.Exists(targetExe));
        Assert.False(Directory.Exists(dataFolder));
        Assert.True(File.Exists(siblingFile));
    }

    [Fact]
    public void FindInnoUninstaller_ReturnsPathOnlyWhenPresentBesideExecutable()
    {
        using var directory = new TempDirectory();
        var appExe = directory.File("Selfpact.exe");
        File.WriteAllBytes(appExe, [0]);

        Assert.Null(UninstallService.FindInnoUninstaller(null));
        Assert.Null(UninstallService.FindInnoUninstaller(""));
        Assert.Null(UninstallService.FindInnoUninstaller(appExe));

        var uninstaller = directory.File("unins000.exe");
        File.WriteAllBytes(uninstaller, [0]);

        Assert.Equal(uninstaller, UninstallService.FindInnoUninstaller(appExe));

        var startInfo = UninstallService.BuildInnoCleanupProcessStartInfo(uninstaller, directory.File("data"));
        Assert.Equal(uninstaller, startInfo.Environment["FHL_UNINS"]);
        Assert.Equal(directory.File("data"), startInfo.Environment["FHL_DATA"]);
        Assert.Contains("/VERYSILENT", startInfo.Arguments);
    }
}
