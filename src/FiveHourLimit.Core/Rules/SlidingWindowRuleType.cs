// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.Core.Rules;

/// <summary>At most Q minutes of use in any W-hour window that ends now.</summary>
public sealed class SlidingWindowRuleType : IRuleType
{
    public const string TypeId = "sliding-window";

    public static readonly ParameterField Window = ParameterField.Duration("windowMinutes", 300);
    public static readonly ParameterField Quota = ParameterField.Duration("quotaMinutes", 60);

    public string Id => TypeId;

    public IReadOnlyList<ParameterField> Fields { get; } = [Window, Quota];

    public string FormatParameters(RuleParameters parameters) =>
        Loc.Format("Param.SlidingWindow", Loc.FormatMinutes(parameters.Get(Window)), Loc.FormatMinutes(parameters.Get(Quota)));

    public string? ValidateParameters(RuleParameters parameters) =>
        parameters.Get(Quota) >= parameters.Get(Window) ? Loc.Get("Validation.SlidingWindowQuota") : null;

    public RuleVerdict Evaluate(IReadOnlyList<TimeRange> usage, RuleParameters parameters, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var window = TimeSpan.FromMinutes(parameters.Get(Window));
        var quota = TimeSpan.FromMinutes(parameters.Get(Quota));
        var windowStart = now - window;
        var used = TimeRange.TotalDuration(usage, windowStart, now);
        var timeline = BuildTimeline(usage, windowStart, now);

        if (used < quota)
        {
            return new RuleVerdict { Used = used, Quota = quota, TimelineSpans = timeline };
        }

        return new RuleVerdict
        {
            IsBlocked = true,
            Used = used,
            Quota = quota,
            NextAvailableAt = NextAvailableAt(usage, now, window, quota),
            TimelineSpans = timeline
        };
    }

    /// <summary>
    /// Clips usage ranges to [<paramref name="from"/>, <paramref name="to"/>], merges overlapping or touching spans,
    /// and maps each span into [0, 1] where 0 is <paramref name="from"/> and 1 is <paramref name="to"/>.
    /// </summary>
    public static IReadOnlyList<TimelineSpan> BuildTimeline(
        IReadOnlyList<TimeRange> usage,
        DateTimeOffset from,
        DateTimeOffset to)
    {
        var totalTicks = (to - from).Ticks;
        if (totalTicks <= 0 || usage.Count == 0)
        {
            return [];
        }

        var clipped = new List<TimeRange>();
        foreach (var range in usage)
        {
            var piece = range.Clip(from, to);
            if (!piece.IsEmpty)
            {
                clipped.Add(piece);
            }
        }

        if (clipped.Count == 0)
        {
            return [];
        }

        clipped.Sort((a, b) => a.Start.CompareTo(b.Start));

        var merged = new List<TimeRange>(clipped.Count) { clipped[0] };
        for (var i = 1; i < clipped.Count; i++)
        {
            var current = clipped[i];
            var last = merged[^1];
            if (current.Start <= last.End)
            {
                if (current.End > last.End)
                {
                    merged[^1] = new TimeRange(last.Start, current.End);
                }
            }
            else
            {
                merged.Add(current);
            }
        }

        var spans = new TimelineSpan[merged.Count];
        for (var i = 0; i < merged.Count; i++)
        {
            var start = Math.Clamp((double)(merged[i].Start - from).Ticks / totalTicks, 0, 1);
            var end = Math.Clamp((double)(merged[i].End - from).Ticks / totalTicks, start, 1);
            spans[i] = new TimelineSpan(start, end - start);
        }

        return spans;
    }

    /// <summary>
    /// Earliest moment after <paramref name="now"/> at which the window holds less than the quota, assuming no
    /// further use. The total is piecewise linear between the moments when a segment enters or leaves the window
    /// edge, so the crossing is found from the two surrounding edge points.
    /// </summary>
    private static DateTimeOffset? NextAvailableAt(IReadOnlyList<TimeRange> usage, DateTimeOffset now, TimeSpan window, TimeSpan quota)
    {
        var edges = new List<DateTimeOffset>();
        foreach (var range in usage)
        {
            var startEdge = range.Start + window;
            var endEdge = range.End + window;
            if (startEdge > now)
            {
                edges.Add(startEdge);
            }

            if (endEdge > now)
            {
                edges.Add(endEdge);
            }
        }

        edges.Sort();

        var previousTime = now;
        var previousTotal = TimeRange.TotalDuration(usage, now - window, now).Ticks;

        foreach (var edge in edges)
        {
            var total = TimeRange.TotalDuration(usage, edge - window, edge).Ticks;
            if (total < quota.Ticks)
            {
                var needed = previousTotal - quota.Ticks;
                var fraction = (double)needed / (previousTotal - total);
                var result = previousTime.AddTicks((long)Math.Ceiling(fraction * (edge - previousTime).Ticks));

                // The crossing can land exactly on the quota, so report the next whole second.
                return result.AddTicks(TimeSpan.TicksPerSecond - result.UtcTicks % TimeSpan.TicksPerSecond);
            }

            previousTime = edge;
            previousTotal = total;
        }

        return null;
    }
}
