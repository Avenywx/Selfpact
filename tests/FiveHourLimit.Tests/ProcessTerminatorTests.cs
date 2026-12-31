// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;
using FiveHourLimit.Core.Execution;

namespace FiveHourLimit.Tests;

public class ProcessTerminatorTests
{
    [Fact]
    public void EndsEveryProcessWithThatName()
    {
        using var directory = new TempDirectory();
        var target = directory.File("fhl-test-target.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), target);

        using var process = Process.Start(new ProcessStartInfo(target, "-n 60 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        })!;
        Assert.False(process.WaitForExit(2000));

        var killed = new ProcessTerminator().KillAll("fhl-test-target.exe");

        Assert.Equal(1, killed);
        Assert.True(process.WaitForExit(5000));
    }

    [Fact]
    public void UnknownNames_EndNothing()
    {
        Assert.Equal(0, new ProcessTerminator().KillAll("fhl-no-such-process.exe"));
    }
}
