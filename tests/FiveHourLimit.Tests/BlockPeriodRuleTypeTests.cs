// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Tests;

public class BlockPeriodRuleTypeTests
{
    private readonly BlockPeriodRuleType _type = new();

    private static RuleParameters Parameters(int startMinute, int endMinute) => RuleParameters.FromValues(
        new Dictionary<string, int> { ["startMinute"] = startMinute, ["endMinute"] = endMinute });

    [Theory]
    [InlineData(8, 59, false)]
    [InlineData(9, 0, true)]
    [InlineData(16, 59, true)]
    [InlineData(17, 0, false)]
    public void PeriodWithinOneDay(int hour, int minute, bool expected)
    {
        var verdict = _type.Evaluate([], Parameters(9 * 60, 17 * 60), TestData.At(1, hour, minute), TestData.Utc);

        Assert.Equal(expected, verdict.IsBlocked);
        Assert.Null(verdict.Quota);
    }

    [Theory]
    [InlineData(20, 59, false)]
    [InlineData(21, 0, true)]
    [InlineData(23, 59, true)]
    [InlineData(0, 0, true)]
    [InlineData(5, 59, true)]
    [InlineData(6, 0, false)]
    public void PeriodAcrossMidnight(int hour, int minute, bool expected)
    {
        var verdict = _type.Evaluate([], Parameters(21 * 60, 6 * 60), TestData.At(1, hour, minute), TestData.Utc);

        Assert.Equal(expected, verdict.IsBlocked);
    }

    [Fact]
    public void WhenBlocked_NextAvailableIsTheEndOfThePeriod()
    {
        var beforeMidnight = _type.Evaluate([], Parameters(21 * 60, 6 * 60), TestData.At(1, 23, 0), TestData.Utc);
        var afterMidnight = _type.Evaluate([], Parameters(21 * 60, 6 * 60), TestData.At(2, 2, 0), TestData.Utc);

        Assert.Equal(TestData.At(2, 6, 0), beforeMidnight.NextAvailableAt);
        Assert.Equal(TestData.At(2, 6, 0), afterMidnight.NextAvailableAt);
    }

    [Fact]
    public void WhenAllowed_NextBlockIsTheStartOfThePeriod()
    {
        var verdict = _type.Evaluate([], Parameters(21 * 60, 6 * 60), TestData.At(1, 7, 0), TestData.Utc);

        Assert.False(verdict.IsBlocked);
        Assert.Equal(TestData.At(1, 21, 0), verdict.NextBlockAt);
    }

    [Fact]
    public void StartAndEndMustDiffer()
    {
        Assert.NotNull(_type.ValidateParameters(Parameters(600, 600)));
        Assert.Null(_type.ValidateParameters(Parameters(600, 601)));
    }
}
