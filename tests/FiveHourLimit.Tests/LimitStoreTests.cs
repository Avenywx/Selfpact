// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Tests;

public class LimitStoreTests
{
    private static LimitStore Create(TempDirectory directory) =>
        new(new UsageDatabase(directory.File("usage.db")), directory.File("rules.json"));

    [Fact]
    public void ResetUsage_PersistsAcrossReloadAndEditWithoutDeletingHistory()
    {
        using var directory = new TempDirectory();
        var database = new UsageDatabase(directory.File("usage.db"));
        var rule = TestData.DailyCap(60, "a.exe");
        var other = TestData.DailyCap(30, "a.exe");
        var start = TestData.At(1, 10, 0);
        var resetAt = start.AddMinutes(10);
        database.InsertUsage("a.exe", start, resetAt);

        var store = Create(directory);
        store.AddRule(rule);
        store.AddRule(other);
        store.Pause(rule.Id, resetAt);
        store.ResetUsage(rule.Id, resetAt);

        var edited = TestData.DailyCap(45, "a.exe");
        edited.Id = rule.Id;
        store.UpdateRule(edited);

        var reloaded = Create(directory);
        reloaded.Load();
        Assert.Equal(resetAt, reloaded.GetRules().Single(r => r.Id == rule.Id).UsageResetAt);
        Assert.Null(reloaded.GetRules().Single(r => r.Id == other.Id).UsageResetAt);
        Assert.True(reloaded.IsPaused(rule.Id));
        Assert.Single(database.LoadUsageSince(start));
    }

    [Fact]
    public void RulesAndExemptions_SurviveAReload()
    {
        using var directory = new TempDirectory();
        var rule = TestData.DailyCap(60, "a.exe");
        var now = TestData.At(1, 10, 0);

        var store = Create(directory);
        store.Load();
        store.AddRule(rule);
        store.Pause(rule.Id, now);

        var reloaded = Create(directory);
        reloaded.Load();

        Assert.Equal(rule.Id, Assert.Single(reloaded.GetRules()).Id);
        Assert.True(reloaded.IsPaused(rule.Id));
    }

    [Fact]
    public void Resume_ClosesThePause()
    {
        using var directory = new TempDirectory();
        var rule = TestData.DailyCap(60, "a.exe");
        var store = Create(directory);
        store.Load();
        store.AddRule(rule);

        store.Pause(rule.Id, TestData.At(1, 10, 0));
        store.Resume(rule.Id, TestData.At(1, 11, 0));

        Assert.False(store.IsPaused(rule.Id));
        var pause = Assert.Single(store.GetExemptions());
        Assert.Equal(TestData.At(1, 11, 0), pause.End);
    }

    [Fact]
    public void PausingTwice_KeepsTheOriginalStart()
    {
        using var directory = new TempDirectory();
        var rule = TestData.DailyCap(60, "a.exe");
        var store = Create(directory);
        store.Load();
        store.AddRule(rule);

        store.Pause(rule.Id, TestData.At(1, 10, 0));
        store.Pause(rule.Id, TestData.At(1, 10, 30));

        Assert.Equal(TestData.At(1, 10, 0), Assert.Single(store.GetExemptions()).Start);
    }

    [Fact]
    public void DeletingARule_RemovesItsPauseButKeepsDelaysOfTheApplication()
    {
        using var directory = new TempDirectory();
        var rule = TestData.DailyCap(60, "a.exe");
        var store = Create(directory);
        store.Load();
        store.AddRule(rule);
        store.Pause(rule.Id, TestData.At(1, 10, 0));
        store.GrantDelay("a.exe", TestData.At(1, 11, 0), TimeSpan.FromMinutes(10));

        store.DeleteRule(rule.Id);

        Assert.Empty(store.GetRules());
        var remaining = Assert.Single(store.GetExemptions());
        Assert.Equal(ExemptionKind.Delay, remaining.Kind);

        var reloaded = Create(directory);
        reloaded.Load();
        Assert.Single(reloaded.GetExemptions());
    }

    [Fact]
    public void GrantDelay_StoresTheEndTime()
    {
        using var directory = new TempDirectory();
        var store = Create(directory);
        store.Load();

        store.GrantDelay("a.exe", TestData.At(1, 11, 0), TimeSpan.FromMinutes(15));

        var delay = Assert.Single(store.GetExemptions());
        Assert.Equal(ExemptionKind.Delay, delay.Kind);
        Assert.Null(delay.RuleId);
        Assert.Equal(TestData.At(1, 11, 15), delay.End);
    }
}
