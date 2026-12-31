// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Execution;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.Tests;

public class UsageMonitorTests
{
    private sealed class FakeProbe : IForegroundProbe
    {
        public bool SessionActive { get; set; } = true;
        public string? Foreground { get; set; }

        public bool IsSessionActive() => SessionActive;

        public string? GetForegroundExeName() => Foreground;
    }

    private sealed class FakeTerminator : IProcessTerminator
    {
        public List<string> Killed { get; } = [];

        public int KillAll(string exeName)
        {
            Killed.Add(exeName);
            return 1;
        }
    }

    private sealed class FakeNotifier : INotifier
    {
        public List<(string Title, string Message)> Messages { get; } = [];

        public void Notify(string title, string message) => Messages.Add((title, message));

        public void NotifyReminder(ReminderMessage reminder) => Notify(reminder.Title, reminder.Body);
    }

    private sealed class Harness : IDisposable
    {
        private readonly TempDirectory _directory = new();

        public Harness(int quotaMinutes, params string[] apps)
        {
            Database = new UsageDatabase(_directory.File("usage.db"));
            Store = new LimitStore(Database, _directory.File("rules.json"));
            Store.Load();
            Rule = TestData.DailyCap(quotaMinutes, apps);
            Store.AddRule(Rule);
            Now = LocalNoon();
            Monitor = new UsageMonitor(
                Store, Database, new RuleEngine(new RuleTypeRegistry()), Terminator, Notifier, Probe, () => Now);
            Monitor.LoadUsage(Now);
        }

        public UsageDatabase Database { get; }
        public LimitStore Store { get; }
        public Rule Rule { get; }
        public FakeProbe Probe { get; } = new();
        public FakeTerminator Terminator { get; } = new();
        public FakeNotifier Notifier { get; } = new();
        public UsageMonitor Monitor { get; }
        public DateTimeOffset Now { get; set; }

        /// <summary>Ticks once per second for the given number of seconds, ending at the last tick.</summary>
        public void TickSeconds(int seconds)
        {
            for (var i = 0; i < seconds; i++)
            {
                Monitor.Tick();
                Now = Now.AddSeconds(1);
            }
        }

        public void Dispose()
        {
            Monitor.Dispose();
            _directory.Dispose();
        }
    }

    private static DateTimeOffset LocalNoon()
    {
        var local = DateTime.Today.AddHours(12);
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }

    [Fact]
    public void TheQuotaIsExhaustedAfterOneMinuteOfForegroundTime()
    {
        using var harness = new Harness(quotaMinutes: 1, "game.exe");
        harness.Probe.Foreground = "game.exe";

        harness.TickSeconds(60);

        Assert.Empty(harness.Terminator.Killed);
        Assert.Equal(TimeSpan.FromSeconds(59), harness.Monitor.Snapshot.Rules[0].Verdict.Used);

        harness.TickSeconds(1);

        Assert.Equal(["game.exe"], harness.Terminator.Killed);
        Assert.Single(harness.Notifier.Messages);
    }

    [Fact]
    public void ABlockedApplicationIsEnded_InTheBackgroundAndWhenLaunchedAgain()
    {
        using var harness = new Harness(quotaMinutes: 1, "game.exe");
        harness.Probe.Foreground = "game.exe";
        harness.TickSeconds(61);

        harness.Probe.Foreground = null;
        harness.TickSeconds(3);
        harness.Probe.Foreground = "game.exe";
        harness.TickSeconds(3);

        Assert.Equal(7, harness.Terminator.Killed.Count);
        Assert.All(harness.Terminator.Killed, exe => Assert.Equal("game.exe", exe));
        Assert.Single(harness.Notifier.Messages);
    }

    [Fact]
    public void ADelayStopsTheKillingUntilItRunsOut()
    {
        using var harness = new Harness(quotaMinutes: 1, "game.exe");
        harness.Probe.Foreground = "game.exe";
        harness.TickSeconds(61);
        var killedBefore = harness.Terminator.Killed.Count;

        var delayEnd = harness.Now.AddMinutes(10);
        harness.Store.GrantDelay("game.exe", harness.Now, TimeSpan.FromMinutes(10));
        harness.TickSeconds(5);
        var status = harness.Monitor.Snapshot.Rules[0];

        Assert.Equal(killedBefore, harness.Terminator.Killed.Count);
        Assert.Equal(delayEnd, status.DelayUntil);

        harness.Now = harness.Now.AddMinutes(11);
        harness.TickSeconds(2);

        Assert.Equal(killedBefore + 2, harness.Terminator.Killed.Count);
    }

    [Fact]
    public void APausedRuleNeitherCountsNorKills()
    {
        using var harness = new Harness(quotaMinutes: 1, "game.exe");
        harness.Probe.Foreground = "game.exe";
        harness.TickSeconds(61);
        var killedBefore = harness.Terminator.Killed.Count;

        harness.Store.Pause(harness.Rule.Id, harness.Now);
        harness.TickSeconds(5);

        Assert.Equal(killedBefore, harness.Terminator.Killed.Count);
        Assert.True(harness.Monitor.Snapshot.Rules[0].IsPaused);
    }

    [Fact]
    public void UsageOfApplicationsWithoutAnActiveRule_IsNotRecorded()
    {
        using var harness = new Harness(quotaMinutes: 1, "game.exe");
        harness.Probe.Foreground = "other.exe";

        harness.TickSeconds(10);

        Assert.Empty(harness.Database.LoadUsageSince(harness.Now.AddDays(-1)));
    }

    [Fact]
    public void ALockedSession_IsNotUsage()
    {
        using var harness = new Harness(quotaMinutes: 1, "game.exe");
        harness.Probe.Foreground = "game.exe";
        harness.Probe.SessionActive = false;

        harness.TickSeconds(10);

        Assert.Empty(harness.Database.LoadUsageSince(harness.Now.AddDays(-1)));
    }

    [Fact]
    public void UsageIsWrittenToTheDatabaseAsItHappens()
    {
        using var harness = new Harness(quotaMinutes: 10, "game.exe");
        harness.Probe.Foreground = "game.exe";

        harness.TickSeconds(30);

        var segment = Assert.Single(harness.Database.LoadUsageSince(harness.Now.AddDays(-1)));
        Assert.Equal("game.exe", segment.Exe);
        Assert.Equal(TimeSpan.FromSeconds(29), segment.End - segment.Start);
    }

    [Fact]
    public void ASuspendedMachine_DoesNotCountAsUsage()
    {
        using var harness = new Harness(quotaMinutes: 10, "game.exe");
        harness.Probe.Foreground = "game.exe";
        harness.TickSeconds(10);
        var before = harness.Monitor.Snapshot.Rules[0].Verdict.Used;

        harness.Now = harness.Now.AddHours(2);
        harness.TickSeconds(5);

        Assert.Equal(before.Add(TimeSpan.FromSeconds(4)), harness.Monitor.Snapshot.Rules[0].Verdict.Used);
    }
}
