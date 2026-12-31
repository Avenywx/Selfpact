// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.Tests;

public class ProcessCatalogTests
{
    [Fact]
    public void IncludesWindowlessProcessByItsFullExeName()
    {
        using var directory = new TempDirectory();
        var exeName = $"fhl.catalog.{Guid.NewGuid():N}.exe";
        var path = directory.File(exeName);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), path);

        using var process = Process.Start(new ProcessStartInfo(path, "-n 15 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        })!;

        try
        {
            var app = Assert.Single(ProcessCatalog.GetRunningApps(), app => app.ExeName == exeName);
            Assert.Equal(path, app.Path, ignoreCase: true);
            Assert.Empty(app.WindowTitle);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit();
            }
        }
    }
}
