// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Core.Tracking;

/// <summary>
/// Samples the foreground window once per tick and records one usage segment per stretch of foreground time.
/// The open segment is written through to the database on every tick, so a crash loses at most one second.
/// </summary>
public sealed class ForegroundTracker
{
    /// <summary>A longer pause between ticks means the machine was suspended; that time is not usage.</summary>
    private const double MaxTickGapSeconds = 5;

    private readonly UsageDatabase _database;
    private readonly List<UsageSegment> _segments;
    private readonly IForegroundProbe _probe;
    private UsageSegment? _open;
    private DateTimeOffset? _lastTick;

    public ForegroundTracker(UsageDatabase database, List<UsageSegment> segments, IForegroundProbe probe)
    {
        _database = database;
        _segments = segments;
        _probe = probe;
    }

    public void Tick(DateTimeOffset now, IReadOnlySet<string> trackedExes)
    {
        string? exe = null;
        try
        {
            if (_probe.IsSessionActive())
            {
                exe = _probe.GetForegroundExeName();
            }
        }
        catch (Exception exception)
        {
            Log.Error("Could not read the foreground window.", exception);
        }

        if (exe is not null && !trackedExes.Contains(exe))
        {
            exe = null;
        }

        var gap = _lastTick is null ? 0 : (now - _lastTick.Value).TotalSeconds;
        if (_open is not null && (exe != _open.Exe || gap > MaxTickGapSeconds))
        {
            Close(gap > MaxTickGapSeconds ? _lastTick!.Value : now);
        }

        if (exe is not null)
        {
            if (_open is null)
            {
                _open = new UsageSegment { Exe = exe, Start = now, End = now };
                _open.Id = _database.InsertUsage(exe, now, now);
                _segments.Add(_open);
            }
            else
            {
                _open.End = now;
                _database.UpdateUsageEnd(_open.Id, now);
            }
        }

        _lastTick = now;
    }

    public void Reset()
    {
        _open = null;
        _lastTick = null;
    }

    private void Close(DateTimeOffset end)
    {
        _open!.End = end;
        _database.UpdateUsageEnd(_open.Id, end);
        _open = null;
    }
}
