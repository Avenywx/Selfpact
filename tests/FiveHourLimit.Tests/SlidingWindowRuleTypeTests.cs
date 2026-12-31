// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Tests;

public class SlidingWindowRuleTypeTests
{
    private readonly SlidingWindowRuleType _type = new();

    private static RuleParameters Parameters(int windowMinutes, int quotaMinutes) => RuleParameters.FromValues(
        new Dictionary<string, int> { ["windowMinutes"] = windowMinutes, ["quotaMinutes"] = quotaMinutes });

    [Fact]
    public void UnderQuota_IsAllowed()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 11, 0), TestData.At(1, 11, 30))],
            Parameters(120, 60),
            TestData.At(1, 12, 0),
            TestData.Utc);

        Assert.False(verdict.IsBlocked);
        Assert.Equal(TimeSpan.FromMinutes(30), verdict.Used);
        Assert.Equal(TimeSpan.FromMinutes(30), verdict.Remaining);
        Assert.Null(verdict.NextAvailableAt);
    }

    [Fact]
    public void AtQuota_IsBlocked()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 11, 0), TestData.At(1, 12, 0))],
            Parameters(120, 60),
            TestData.At(1, 12, 0),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TimeSpan.Zero, verdict.Remaining);
    }

    [Fact]
    public void UsageBeforeTheWindow_IsIgnored()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 11, 0), TestData.At(1, 12, 0))],
            Parameters(120, 60),
            TestData.At(1, 14, 0),
            TestData.Utc);

        Assert.Equal(TimeSpan.Zero, verdict.Used);
        Assert.False(verdict.IsBlocked);
    }

    [Fact]
    public void UsageStraddlingTheWindowEdge_IsClipped()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 10, 30), TestData.At(1, 11, 30))],
            Parameters(120, 60),
            TestData.At(1, 13, 0),
            TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(30), verdict.Used);
    }

    [Fact]
    public void NextAvailable_ForOneLongSegment_IsWhenEnoughOfItAgesOut()
    {
        // 70 minutes used from 10:00 to 11:10 in a 2 h window with a 60 minute quota.
        // The segment starts leaving the window at 12:00; 10 minutes must age out, which takes 10 more minutes.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 11, 10))],
            Parameters(120, 60),
            TestData.At(1, 11, 10),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TestData.At(1, 12, 10, 1), verdict.NextAvailableAt);
    }

    [Fact]
    public void NextAvailable_ForTwoSegments_IsWhenTheOlderOneAgesOutEnough()
    {
        // 30 minutes from 10:00 and 40 minutes from 10:40. The first leaves between 12:00 and 12:30;
        // after 10 of its 30 minutes have aged out only 60 minutes remain, so the crossing is at 12:10.
        var verdict = _type.Evaluate(
            [
                TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 10, 30)),
                TestData.Range(TestData.At(1, 10, 40), TestData.At(1, 11, 20))
            ],
            Parameters(120, 60),
            TestData.At(1, 11, 20),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TestData.At(1, 12, 10, 1), verdict.NextAvailableAt);
    }

    [Fact]
    public void NextAvailable_WhenTheWholeSegmentMustLeave_IsWhenItStartsToLeave()
    {
        // Exactly 60 minutes used from 10:00 to 11:00. Any moment after 12:00 the window holds less than 60.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 11, 0))],
            Parameters(120, 60),
            TestData.At(1, 11, 0),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TestData.At(1, 12, 0, 1), verdict.NextAvailableAt);
    }

    [Fact]
    public void AtNextAvailable_TheRuleIsAllowedAgain()
    {
        var usage = new List<TimeRange>
        {
            TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 10, 30)),
            TestData.Range(TestData.At(1, 10, 40), TestData.At(1, 11, 20))
        };
        var blocked = _type.Evaluate(usage, Parameters(120, 60), TestData.At(1, 11, 20), TestData.Utc);

        var later = _type.Evaluate(usage, Parameters(120, 60), blocked.NextAvailableAt!.Value, TestData.Utc);

        Assert.False(later.IsBlocked);
        Assert.True(later.Used < TimeSpan.FromMinutes(60));
    }

    [Fact]
    public void QuotaMustBeShorterThanTheWindow()
    {
        Assert.NotNull(_type.ValidateParameters(Parameters(60, 60)));
        Assert.NotNull(_type.ValidateParameters(Parameters(60, 90)));
        Assert.Null(_type.ValidateParameters(Parameters(120, 60)));
    }

    [Fact]
    public void Timeline_MapsWindowEdgesAndMergesOverlappingSpans()
    {
        // Window is [10:00, 12:00] (120 min).
        // Ranges: before window (09:00-09:30), straddling left edge (09:45-10:30),
        // overlapping/touching (10:30-10:45, 11:00-11:30, 11:15-11:45), straddling right edge (11:55-12:10).
        var verdict = _type.Evaluate(
            [
                TestData.Range(TestData.At(1, 11, 15), TestData.At(1, 11, 45)),
                TestData.Range(TestData.At(1, 9, 0), TestData.At(1, 9, 30)),
                TestData.Range(TestData.At(1, 10, 30), TestData.At(1, 10, 45)),
                TestData.Range(TestData.At(1, 11, 55), TestData.At(1, 12, 10)),
                TestData.Range(TestData.At(1, 9, 45), TestData.At(1, 10, 30)),
                TestData.Range(TestData.At(1, 11, 0), TestData.At(1, 11, 30))
            ],
            Parameters(120, 119),
            TestData.At(1, 12, 0),
            TestData.Utc);

        Assert.Equal(3, verdict.TimelineSpans.Count);
        AssertSpan(verdict.TimelineSpans[0], 0.0, 45.0 / 120.0);
        AssertSpan(verdict.TimelineSpans[1], 60.0 / 120.0, 45.0 / 120.0);
        AssertSpan(verdict.TimelineSpans[2], 115.0 / 120.0, 5.0 / 120.0);
    }

    [Fact]
    public void Timeline_EmptyWhenNoUsageFallsInsideWindow()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 8, 0), TestData.At(1, 9, 0))],
            Parameters(120, 60),
            TestData.At(1, 12, 0),
            TestData.Utc);

        Assert.Empty(verdict.TimelineSpans);
    }

    [Fact]
    public void Timeline_ZeroOrNegativeWindowReturnsEmpty()
    {
        var spans = SlidingWindowRuleType.BuildTimeline(
            [TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 11, 0))],
            TestData.At(1, 12, 0),
            TestData.At(1, 12, 0));

        Assert.Empty(spans);
    }

    private static void AssertSpan(TimelineSpan actual, double expectedStart, double expectedLength)
    {
        Assert.InRange(actual.Start, expectedStart - 1e-9, expectedStart + 1e-9);
        Assert.InRange(actual.Length, expectedLength - 1e-9, expectedLength + 1e-9);
    }
}
