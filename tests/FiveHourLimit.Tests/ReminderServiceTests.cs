// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Execution;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Tests;

public class ReminderServiceTests
{
    private readonly ReminderService _reminders = new();

    // The service remembers what it has announced per rule, so a test drives one rule through several states.
    private static Rule QuotaRule(params int[] reminderMinutes)
    {
        var rule = TestData.DailyCap(60, "a.exe");
        rule.ReminderMinutes = [.. reminderMinutes];
        return rule;
    }

    private static RuleStatus QuotaStatus(Rule rule, double minutesLeft) => new(
        rule,
        new RuleVerdict
        {
            Used = TimeSpan.FromMinutes(60 - minutesLeft),
            Quota = TimeSpan.FromMinutes(60)
        },
        false,
        null);

    private static Rule BlockRule(params int[] reminderMinutes)
    {
        var rule = TestData.Block(21 * 60, 6 * 60, "a.exe");
        rule.ReminderMinutes = [.. reminderMinutes];
        return rule;
    }

    private static RuleStatus BlockStatus(Rule rule, DateTimeOffset now, int minutesUntilBlock) =>
        new(rule, new RuleVerdict { NextBlockAt = now.AddMinutes(minutesUntilBlock) }, false, null);

    [Fact]
    public void EachThreshold_FiresOnce()
    {
        var rule = QuotaRule(5, 1);
        var now = TestData.At(1, 12, 0);

        Assert.Empty(_reminders.Evaluate([QuotaStatus(rule, 6)], now));
        Assert.Single(_reminders.Evaluate([QuotaStatus(rule, 5)], now));
        Assert.Empty(_reminders.Evaluate([QuotaStatus(rule, 4)], now));
        Assert.Empty(_reminders.Evaluate([QuotaStatus(rule, 2)], now));
        Assert.Single(_reminders.Evaluate([QuotaStatus(rule, 1)], now));
        Assert.Empty(_reminders.Evaluate([QuotaStatus(rule, 0)], now));
    }

    [Fact]
    public void ReminderCarriesAllTargetExecutablesAndActualLeadTime()
    {
        var rule = QuotaRule(5);
        rule.Apps.Add("b.exe");
        var now = TestData.At(1, 12, 0);

        var message = Assert.Single(_reminders.Evaluate([QuotaStatus(rule, 3.2)], now));

        Assert.Equal(4, message.MinutesLeft);
        Assert.Equal(new[] { "a.exe", "b.exe" }, message.Apps);
    }

    [Fact]
    public void StartingLate_FiresOnlyTheSmallestDueThreshold()
    {
        var rule = QuotaRule(5, 1);
        var now = TestData.At(1, 12, 0);

        Assert.Single(_reminders.Evaluate([QuotaStatus(rule, 0.5)], now));
        Assert.Empty(_reminders.Evaluate([QuotaStatus(rule, 0.2)], now));
    }

    [Fact]
    public void ResetUsage_RearmsOnlyTheResetRulesReminders()
    {
        var rule = QuotaRule(5);
        var other = QuotaRule(5);
        other.Apps = ["b.exe"];
        var now = TestData.At(1, 12, 0);
        var statuses = new[] { QuotaStatus(rule, 4), QuotaStatus(other, 4) };
        Assert.Equal(2, _reminders.Evaluate(statuses, now).Count);
        Assert.Empty(_reminders.Evaluate(statuses, now));

        rule.UsageResetAt = now;
        var renewed = Assert.Single(_reminders.Evaluate(statuses, now));
        Assert.Equal("a.exe", Assert.Single(renewed.Apps));
    }

    [Fact]
    public void ARecoveredQuota_ArmsTheThresholdsAgain()
    {
        var rule = QuotaRule(5);
        var now = TestData.At(1, 12, 0);

        Assert.Single(_reminders.Evaluate([QuotaStatus(rule, 5)], now));
        Assert.Empty(_reminders.Evaluate([QuotaStatus(rule, 6)], now));
        Assert.Single(_reminders.Evaluate([QuotaStatus(rule, 5)], now));
    }

    [Fact]
    public void ABlockedPeriod_IsAnnouncedBeforeItStarts()
    {
        var rule = BlockRule(5, 1);
        var now = TestData.At(1, 20, 0);

        Assert.Empty(_reminders.Evaluate([BlockStatus(rule, now, 6)], now));
        Assert.Single(_reminders.Evaluate([BlockStatus(rule, now, 5)], now));
        Assert.Empty(_reminders.Evaluate([BlockStatus(rule, now, 3)], now));
        Assert.Single(_reminders.Evaluate([BlockStatus(rule, now, 1)], now));
    }

    [Fact]
    public void PausedDelayedOrBlockedRules_AreNotAnnounced()
    {
        var rule = QuotaRule(1);
        var now = TestData.At(1, 12, 0);
        var paused = QuotaStatus(rule, 1) with { IsPaused = true };
        var delayed = QuotaStatus(rule, 1) with { DelayUntil = now.AddMinutes(10) };
        var blocked = QuotaStatus(rule, 1) with
        {
            Verdict = new RuleVerdict { IsBlocked = true, Quota = TimeSpan.FromMinutes(60) }
        };

        Assert.Empty(_reminders.Evaluate([paused, delayed, blocked], now));
    }

    [Fact]
    public void RulesWithoutReminders_AreSilent()
    {
        Assert.Empty(_reminders.Evaluate([QuotaStatus(QuotaRule(), 1)], TestData.At(1, 12, 0)));
    }
}
