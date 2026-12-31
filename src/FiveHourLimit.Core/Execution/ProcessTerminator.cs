// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Diagnostics;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Core.Execution;

public interface IProcessTerminator
{
    /// <summary>Ends every process with this executable name. Returns how many were asked to end.</summary>
    int KillAll(string exeName);
}

/// <summary>Ends processes by executable name, without asking them to close first.</summary>
public sealed class ProcessTerminator : IProcessTerminator
{
    public int KillAll(string exeName)
    {
        var name = Path.GetFileNameWithoutExtension(exeName);
        var killed = 0;
        foreach (var process in Process.GetProcessesByName(name))
        {
            try
            {
                if (process.HasExited)
                {
                    continue;
                }

                process.Kill();
                killed++;
            }
            catch (Exception exception)
            {
                Log.Warn($"Could not end {exeName} (pid {process.Id}): {exception.Message}");
            }
            finally
            {
                process.Dispose();
            }
        }

        return killed;
    }
}
