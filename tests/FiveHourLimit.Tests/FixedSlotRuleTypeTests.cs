// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Tests;

public class FixedSlotRuleTypeTests
{
    private readonly FixedSlotRuleType _type = new();

    private static RuleParameters Parameters(int slotMinutes, int alignMinute, int quotaMinutes) =>
        RuleParameters.FromValues(new Dictionary<string, int>
        {
            ["slotMinutes"] = slotMinutes,
            ["alignMinute"] = alignMinute,
            ["quotaMinutes"] = quotaMinutes
        });

    [Fact]
    public void EachSlotStartsWithAFreshQuota()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 10, 30))],
            Parameters(60, 0, 30),
            TestData.At(1, 10, 45),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TestData.At(1, 11, 0), verdict.NextAvailableAt);
    }

    [Fact]
    public void UsageFromThePreviousSlot_IsIgnored()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 9, 0), TestData.At(1, 9, 30))],
            Parameters(60, 0, 30),
            TestData.At(1, 10, 5),
            TestData.Utc);

        Assert.Equal(TimeSpan.Zero, verdict.Used);
        Assert.False(verdict.IsBlocked);
    }

    [Fact]
    public void UsageStraddlingASlotBoundary_CountsOnlyTheCurrentSlot()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 9, 50), TestData.At(1, 10, 10))],
            Parameters(60, 0, 30),
            TestData.At(1, 10, 10),
            TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(10), verdict.Used);
    }

    [Fact]
    public void SlotsStartAtTheAlignmentTime()
    {
        // 90 minute slots from 00:30: 00:30, 02:00, 03:30 ... At 02:00 exactly the 02:00 slot begins.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 1, 0), TestData.At(1, 1, 40))],
            Parameters(90, 30, 30),
            TestData.At(1, 2, 0),
            TestData.Utc);

        Assert.Equal(TimeSpan.Zero, verdict.Used);
    }

    [Fact]
    public void BeforeTheAlignmentTime_TheSlotBelongsToThePreviousDay()
    {
        // 60 minute slots from 00:30; at 00:10 the current slot is 23:30 to 00:30.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 0, 0) - TimeSpan.FromMinutes(20), TestData.At(1, 0, 0) - TimeSpan.FromMinutes(5))],
            Parameters(60, 30, 30),
            TestData.At(1, 0, 10),
            TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(15), verdict.Used);
    }

    [Fact]
    public void TheLastSlotOfTheDay_EndsAtMidnight()
    {
        // 100 minute slots: the last one starts at 23:20 and is only 40 minutes long.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 23, 20), TestData.At(1, 23, 40))],
            Parameters(100, 0, 15),
            TestData.At(1, 23, 45),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TestData.At(2, 0, 0), verdict.NextAvailableAt);
    }

    [Fact]
    public void SlotsFollowTheGivenTimeZone()
    {
        // 16:30 UTC is 00:30 in UTC+8, so the usage from 23:30 to 00:30 local falls half into the 00:00 slot.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 15, 30), TestData.At(1, 16, 30))],
            Parameters(60, 0, 30),
            TestData.At(1, 16, 30),
            TestData.Plus8);

        Assert.Equal(TimeSpan.FromMinutes(30), verdict.Used);
    }

    [Fact]
    public void QuotaCannotBeLongerThanASlot()
    {
        Assert.NotNull(_type.ValidateParameters(Parameters(30, 0, 60)));
        Assert.Null(_type.ValidateParameters(Parameters(30, 0, 30)));
    }
}
