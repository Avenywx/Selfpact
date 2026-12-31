// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Tests;

public class RuleEngineTests
{
    private readonly RuleEngine _engine = new(new RuleTypeRegistry());

    [Theory]
    [InlineData(SlidingWindowRuleType.TypeId)]
    [InlineData(FixedSlotRuleType.TypeId)]
    [InlineData(DailyCapRuleType.TypeId)]
    public void ResetUsage_ClipsOnlyTheSelectedRuleAtTheResetTime(string ruleType)
    {
        var rule = ruleType switch
        {
            SlidingWindowRuleType.TypeId => TestData.Sliding(60, 8, "a.exe", "b.exe"),
            FixedSlotRuleType.TypeId => TestData.FixedSlot(60, 0, 8, "a.exe", "b.exe"),
            _ => TestData.DailyCap(8, "a.exe", "b.exe")
        };
        var other = TestData.DailyCap(8, "a.exe");
        var now = TestData.At(1, 13, 14);
        UsageSegment[] usage =
        [
            TestData.Use("a.exe", TestData.At(1, 13, 0), TestData.At(1, 13, 10)),
            TestData.Use("b.exe", TestData.At(1, 13, 10), now)
        ];

        Assert.True(_engine.Evaluate(rule, usage, [], now, TestData.Utc).IsBlocked);
        rule.UsageResetAt = TestData.At(1, 13, 7);
        var result = _engine.Evaluate(rule, usage, [], now, TestData.Utc);
        var unaffected = _engine.Evaluate(other, usage, [], now, TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(7), result.Used);
        Assert.False(result.IsBlocked);
        Assert.Equal(TimeSpan.FromMinutes(10), unaffected.Used);
        Assert.True(unaffected.IsBlocked);
        Assert.Equal(TestData.At(1, 13, 0), usage[0].Start);
    }

    [Fact]
    public void ApplicationsOfOneRule_ShareTheQuota()
    {
        var rule = TestData.DailyCap(60, "a.exe", "b.exe");
        var usage = new[]
        {
            TestData.Use("a.exe", TestData.At(1, 10, 0), TestData.At(1, 10, 40)),
            TestData.Use("b.exe", TestData.At(1, 11, 0), TestData.At(1, 11, 30))
        };

        var verdict = _engine.Evaluate(rule, usage, [], TestData.At(1, 12, 0), TestData.Utc);

        Assert.True(verdict.IsBlocked);
        Assert.Equal(TimeSpan.FromMinutes(70), verdict.Used);
    }

    [Fact]
    public void UsageOfOtherApplications_IsIgnored()
    {
        var rule = TestData.DailyCap(60, "a.exe");
        var usage = new[] { TestData.Use("c.exe", TestData.At(1, 10, 0), TestData.At(1, 11, 0)) };

        var verdict = _engine.Evaluate(rule, usage, [], TestData.At(1, 12, 0), TestData.Utc);

        Assert.Equal(TimeSpan.Zero, verdict.Used);
    }

    [Fact]
    public void ExecutableNamesAreMatchedWithoutCase()
    {
        var rule = TestData.DailyCap(60, "chrome.exe");
        var usage = new[] { TestData.Use("Chrome.EXE", TestData.At(1, 10, 0), TestData.At(1, 10, 30)) };

        var verdict = _engine.Evaluate(rule, usage, [], TestData.At(1, 12, 0), TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(30), verdict.Used);
    }

    [Fact]
    public void UsageDuringAPause_NeverCounts()
    {
        var rule = TestData.DailyCap(60, "a.exe");
        var usage = new[]
        {
            TestData.Use("a.exe", TestData.At(1, 10, 0), TestData.At(1, 10, 30)),
            TestData.Use("a.exe", TestData.At(1, 11, 0), TestData.At(1, 11, 30))
        };
        var pause = new Exemption
        {
            Kind = ExemptionKind.Pause,
            RuleId = rule.Id,
            Start = TestData.At(1, 10, 45),
            End = TestData.At(1, 11, 45)
        };

        var verdict = _engine.Evaluate(rule, usage, [pause], TestData.At(1, 12, 0), TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(30), verdict.Used);
        Assert.False(verdict.IsBlocked);
    }

    [Fact]
    public void AnOpenPause_SwitchesTheRuleOff()
    {
        var rule = TestData.DailyCap(60, "a.exe");
        var usage = new[] { TestData.Use("a.exe", TestData.At(1, 10, 0), TestData.At(1, 11, 0)) };
        var pause = new Exemption { Kind = ExemptionKind.Pause, RuleId = rule.Id, Start = TestData.At(1, 9, 0) };
        var verdict = _engine.Evaluate(rule, usage, [pause], TestData.At(1, 12, 0), TestData.Utc);

        Assert.True(RuleEngine.IsPaused(rule, [pause]));
        Assert.False(RuleEngine.IsBlockedForApp(rule, "a.exe", verdict, [pause], TestData.At(1, 12, 0)));
    }

    [Fact]
    public void UsageDuringADelay_OfThatApplicationOnly_IsExcluded()
    {
        var rule = TestData.DailyCap(60, "a.exe", "b.exe");
        var usage = new[]
        {
            TestData.Use("a.exe", TestData.At(1, 10, 0), TestData.At(1, 10, 50)),
            TestData.Use("b.exe", TestData.At(1, 11, 0), TestData.At(1, 11, 20))
        };
        var wholeDelay = new Exemption
        {
            Kind = ExemptionKind.Delay,
            Exe = "A.EXE",
            Start = TestData.At(1, 9, 50),
            End = TestData.At(1, 11, 0)
        };
        var partialDelay = new Exemption
        {
            Kind = ExemptionKind.Delay,
            Exe = "A.EXE",
            Start = TestData.At(1, 9, 50),
            End = TestData.At(1, 10, 10)
        };

        var whole = _engine.Evaluate(rule, usage, [wholeDelay], TestData.At(1, 12, 0), TestData.Utc);
        var partial = _engine.Evaluate(rule, usage, [partialDelay], TestData.At(1, 12, 0), TestData.Utc);

        Assert.Equal(TimeSpan.FromMinutes(20), whole.Used);
        Assert.Equal(TimeSpan.FromMinutes(60), partial.Used);
    }

    [Fact]
    public void AnActiveDelay_UnblocksEveryRuleOfTheApplication()
    {
        var now = TestData.At(1, 23, 0);
        var dailyCap = TestData.DailyCap(60, "a.exe");
        var blockPeriod = TestData.Block(21 * 60, 6 * 60, "a.exe");
        var delay = new Exemption
        {
            Kind = ExemptionKind.Delay,
            Exe = "a.exe",
            Start = TestData.At(1, 22, 0),
            End = TestData.At(1, 23, 30)
        };
        var usage = new[] { TestData.Use("a.exe", TestData.At(1, 10, 0), TestData.At(1, 11, 0)) };

        var capVerdict = _engine.Evaluate(dailyCap, usage, [delay], now, TestData.Utc);
        var blockVerdict = _engine.Evaluate(blockPeriod, usage, [delay], now, TestData.Utc);

        Assert.True(capVerdict.IsBlocked);
        Assert.True(blockVerdict.IsBlocked);
        Assert.False(RuleEngine.IsBlockedForApp(dailyCap, "a.exe", capVerdict, [delay], now));
        Assert.False(RuleEngine.IsBlockedForApp(blockPeriod, "a.exe", blockVerdict, [delay], now));
        Assert.Equal(TestData.At(1, 23, 30), RuleEngine.GetActiveDelayEnd("a.exe", [delay], now));
        Assert.Null(RuleEngine.GetActiveDelayEnd("a.exe", [delay], TestData.At(1, 23, 30)));
    }

    [Fact]
    public void AFinishedDelay_BlocksAgain()
    {
        var now = TestData.At(1, 23, 45);
        var rule = TestData.Block(21 * 60, 6 * 60, "a.exe");
        var delay = new Exemption
        {
            Kind = ExemptionKind.Delay,
            Exe = "a.exe",
            Start = TestData.At(1, 22, 0),
            End = TestData.At(1, 23, 30)
        };

        var verdict = _engine.Evaluate(rule, [], [delay], now, TestData.Utc);

        Assert.True(RuleEngine.IsBlockedForApp(rule, "a.exe", verdict, [delay], now));
    }

    [Fact]
    public void Validate_RejectsIncompleteRules()
    {
        Assert.NotEmpty(_engine.Validate(TestData.DailyCap(60)));
        Assert.NotEmpty(_engine.Validate(TestData.DailyCap(60, @"C:\folder\a.exe")));
        Assert.NotEmpty(_engine.Validate(TestData.DailyCap(60, "a.txt")));
        Assert.NotEmpty(_engine.Validate(TestData.DailyCap(60, "a.exe", "A.EXE")));
        Assert.NotEmpty(_engine.Validate(TestData.Sliding(60, 60, "a.exe")));
        Assert.NotEmpty(_engine.Validate(TestData.Block(600, 600, "a.exe")));

        var unknownType = TestData.DailyCap(60, "a.exe");
        unknownType.TypeId = "no-such-type";
        Assert.NotEmpty(_engine.Validate(unknownType));

        var badReminder = TestData.DailyCap(60, "a.exe");
        badReminder.ReminderMinutes = [0];
        Assert.NotEmpty(_engine.Validate(badReminder));
    }

    [Fact]
    public void Validate_AcceptsAProperRule()
    {
        var rule = TestData.DailyCap(60, "a.exe", "b.exe");
        rule.ReminderMinutes = [5, 1];

        Assert.Empty(_engine.Validate(rule));
    }
}
