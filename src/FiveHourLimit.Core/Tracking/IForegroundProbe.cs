// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core.Tracking;

/// <summary>What the tracker needs to know about the desktop. Lets tests drive the tracker without Windows.</summary>
public interface IForegroundProbe
{
    bool IsSessionActive();

    /// <summary>File name of the executable that owns the foreground window, or null when there is none.</summary>
    string? GetForegroundExeName();
}

public sealed class WindowsForegroundProbe : IForegroundProbe
{
    public bool IsSessionActive() => WindowsSession.IsActive();

    public string? GetForegroundExeName() => WindowInspector.GetForegroundExeName();
}
