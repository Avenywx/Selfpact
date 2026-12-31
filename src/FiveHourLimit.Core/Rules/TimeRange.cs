// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core.Rules;

public readonly record struct TimeRange(DateTimeOffset Start, DateTimeOffset End)
{
    public bool IsEmpty => End <= Start;

    public TimeSpan Duration => End - Start;

    public TimeRange Clip(DateTimeOffset from, DateTimeOffset to)
    {
        var start = Start > from ? Start : from;
        var end = End < to ? End : to;
        return new TimeRange(start, end);
    }

    /// <summary>Total time of <paramref name="ranges"/> that falls inside [from, to].</summary>
    public static TimeSpan TotalDuration(IReadOnlyList<TimeRange> ranges, DateTimeOffset from, DateTimeOffset to)
    {
        long ticks = 0;
        foreach (var range in ranges)
        {
            var clipped = range.Clip(from, to);
            if (!clipped.IsEmpty)
            {
                ticks += (clipped.End - clipped.Start).Ticks;
            }
        }

        return TimeSpan.FromTicks(ticks);
    }

    /// <summary>Removes <paramref name="hole"/> from every range, returning the pieces that remain.</summary>
    public static List<TimeRange> Subtract(IEnumerable<TimeRange> ranges, TimeRange hole)
    {
        var result = new List<TimeRange>();
        foreach (var range in ranges)
        {
            if (range.IsEmpty)
            {
                continue;
            }

            if (hole.IsEmpty || hole.End <= range.Start || hole.Start >= range.End)
            {
                result.Add(range);
                continue;
            }

            if (hole.Start > range.Start)
            {
                result.Add(new TimeRange(range.Start, hole.Start));
            }

            if (hole.End < range.End)
            {
                result.Add(new TimeRange(hole.End, range.End));
            }
        }

        return result;
    }
}
