// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Tests;

public class DailyCapRuleTypeTests
{
    private readonly DailyCapRuleType _type = new();

    private static RuleParameters Parameters(int quotaMinutes) =>
        RuleParameters.FromValues(new Dictionary<string, int> { ["quotaMinutes"] = quotaMinutes });

    [Fact]
    public void CountsUsageSinceLocalMidnight()
    {
        var verdict = _type.Evaluate(
            [
                TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 11, 0)),
                TestData.Range(TestData.At(1, 13, 0), TestData.At(1, 13, 30)),
                TestData.Range(TestData.At(1, 0, 0) - TimeSpan.FromHours(1), TestData.At(1, 0, 0) - TimeSpan.FromMinutes(30))
            ],
            Parameters(120),
            TestData.At(1, 15, 0),
            TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(90), verdict.Used);
        Assert.False(verdict.IsBlocked);
    }

    [Fact]
    public void AtQuota_IsBlockedUntilTheNextMidnight()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 10, 0), TestData.At(1, 12, 0))],
            Parameters(120),
            TestData.At(1, 15, 0),
            TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TestData.At(2, 0, 0), verdict.NextAvailableAt);
    }

    [Fact]
    public void TheDayFollowsTheGivenTimeZone()
    {
        // 17:00 UTC is 01:00 on 2 June in UTC+8, so usage from 15:00 to 16:00 UTC (23:00 to 24:00 local) is yesterday's.
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 15, 0), TestData.At(1, 16, 0))],
            Parameters(120),
            TestData.At(1, 17, 0),
            TestData.Plus8);

        Assert.Equal(TimeSpan.Zero, verdict.Used);
    }

    [Fact]
    public void UsageStraddlingMidnight_CountsOnlyThePartAfterMidnight()
    {
        var verdict = _type.Evaluate(
            [TestData.Range(TestData.At(1, 15, 30), TestData.At(1, 17, 0))],
            Parameters(120),
            TestData.At(1, 17, 0),
            TestData.Plus8);

        Assert.Equal(TimeSpan.FromMinutes(60), verdict.Used);
    }
}
