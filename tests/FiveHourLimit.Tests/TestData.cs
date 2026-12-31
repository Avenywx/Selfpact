// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Tests;

internal static class TestData
{
    public static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    public static readonly TimeZoneInfo Plus8 =
        TimeZoneInfo.CreateCustomTimeZone("test+8", TimeSpan.FromHours(8), "test+8", "test+8");

    /// <summary>A UTC instant on 1 June 2026.</summary>
    public static DateTimeOffset At(int day, int hour, int minute, int second = 0) =>
        new(new DateTime(2026, 6, day, hour, minute, second), TimeSpan.Zero);

    public static UsageSegment Use(string exe, DateTimeOffset start, DateTimeOffset end) =>
        new() { Exe = exe, Start = start, End = end };

    public static TimeRange Range(DateTimeOffset start, DateTimeOffset end) => new(start, end);

    public static Rule Sliding(int windowMinutes, int quotaMinutes, params string[] apps) => Rule(
        SlidingWindowRuleType.TypeId,
        new Dictionary<string, int> { ["windowMinutes"] = windowMinutes, ["quotaMinutes"] = quotaMinutes },
        apps);

    public static Rule FixedSlot(int slotMinutes, int alignMinute, int quotaMinutes, params string[] apps) => Rule(
        FixedSlotRuleType.TypeId,
        new Dictionary<string, int>
        {
            ["slotMinutes"] = slotMinutes,
            ["alignMinute"] = alignMinute,
            ["quotaMinutes"] = quotaMinutes
        },
        apps);

    public static Rule Block(int startMinute, int endMinute, params string[] apps) => Rule(
        BlockPeriodRuleType.TypeId,
        new Dictionary<string, int> { ["startMinute"] = startMinute, ["endMinute"] = endMinute },
        apps);

    public static Rule DailyCap(int quotaMinutes, params string[] apps) => Rule(
        DailyCapRuleType.TypeId,
        new Dictionary<string, int> { ["quotaMinutes"] = quotaMinutes },
        apps);

    private static Rule Rule(string typeId, Dictionary<string, int> parameters, string[] apps) => new()
    {
        TypeId = typeId,
        Parameters = RuleParameters.FromValues(parameters),
        Apps = [.. apps]
    };
}

internal sealed class TempDirectory : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "fhl-tests-" + Guid.NewGuid().ToString("N"));

    public TempDirectory() => Directory.CreateDirectory(_path);

    public string File(string name) => Path.Combine(_path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_path, recursive: true);
        }
        catch (IOException)
        {
            // A file may still be held by SQLite for a moment; the temp folder is harmless.
        }
    }
}
