// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Execution;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Storage;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.Core.Services;

public sealed record RuleStatus(
    Rule Rule,
    RuleVerdict Verdict,
    bool IsPaused,
    DateTimeOffset? DelayUntil);

public sealed record MonitorSnapshot(DateTimeOffset Now, IReadOnlyList<RuleStatus> Rules)
{
    public static readonly MonitorSnapshot Empty = new(DateTimeOffset.Now, []);
}

/// <summary>
/// The once-per-second loop: sample the foreground, evaluate every rule, end what must end, send reminders.
/// </summary>
public sealed class UsageMonitor : IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan KillNoticeInterval = TimeSpan.FromMinutes(1);

    /// <summary>Longer than the longest sliding window a rule may ask for, so no rule ever lacks history.</summary>
    private static readonly TimeSpan UsageLookback = TimeSpan.FromDays(31);

    private readonly LimitStore _store;
    private readonly UsageDatabase _database;
    private readonly RuleEngine _engine;
    private readonly IProcessTerminator _terminator;
    private readonly ReminderService _reminders = new();
    private readonly INotifier _notifier;
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<UsageSegment> _usage = [];
    private readonly ForegroundTracker _tracker;
    private readonly Dictionary<string, DateTimeOffset> _lastKillNotice = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _snapshotGate = new();

    private CancellationTokenSource? _cancellation;
    private Task? _loop;
    private MonitorSnapshot _snapshot = MonitorSnapshot.Empty;

    public UsageMonitor(
        LimitStore store,
        UsageDatabase database,
        RuleEngine engine,
        IProcessTerminator terminator,
        INotifier notifier,
        IForegroundProbe? probe = null,
        Func<DateTimeOffset>? clock = null)
    {
        _store = store;
        _database = database;
        _engine = engine;
        _terminator = terminator;
        _notifier = notifier;
        _clock = clock ?? (() => DateTimeOffset.Now);
        _tracker = new ForegroundTracker(database, _usage, probe ?? new WindowsForegroundProbe());
    }

    public event EventHandler? SnapshotChanged;

    public MonitorSnapshot Snapshot
    {
        get
        {
            lock (_snapshotGate)
            {
                return _snapshot;
            }
        }
    }

    /// <summary>Loads recent usage into memory. Usage older than the longest possible window is never needed.</summary>
    public void LoadUsage(DateTimeOffset now) => _usage.AddRange(_database.LoadUsageSince(now - UsageLookback));

    /// <summary>Forgets everything in memory, for when the stored data has been deleted.</summary>
    public void ClearUsage()
    {
        _usage.Clear();
        _tracker.Reset();
        _reminders.Reset();
        _lastKillNotice.Clear();
    }

    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;
        _loop = Task.Run(() => RunAsync(token), token);
    }

    public void Stop()
    {
        var cancellation = _cancellation;
        var loop = _loop;
        _cancellation = null;
        _loop = null;

        if (cancellation is not null)
        {
            cancellation.Cancel();
            try
            {
                loop?.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // Cancellation on stop is expected.
            }
            finally
            {
                cancellation.Dispose();
            }
        }
    }

    public void Dispose() => Stop();

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TickInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                try
                {
                    Tick();
                }
                catch (Exception exception)
                {
                    Log.Error("The usage monitor tick failed.", exception);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Stopping is not an error.
        }
    }

    /// <summary>Runs one cycle. Public so tests can drive the monitor without a timer.</summary>
    public void Tick()
    {
        var now = _clock();
        var rules = _store.GetRules();
        var exemptions = _store.GetExemptions();

        var tracked = rules
            .Where(rule => !RuleEngine.IsPaused(rule, exemptions))
            .SelectMany(rule => rule.Apps)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        _tracker.Tick(now, tracked);

        var statuses = new List<RuleStatus>(rules.Count);
        foreach (var rule in rules)
        {
            var verdict = _engine.Evaluate(rule, _usage, exemptions, now, TimeZoneInfo.Local);
            var paused = RuleEngine.IsPaused(rule, exemptions);

            DateTimeOffset? delayUntil = null;
            foreach (var app in rule.Apps)
            {
                var delay = RuleEngine.GetActiveDelayEnd(app, exemptions, now);
                if (delay is not null && (delayUntil is null || delay > delayUntil))
                {
                    delayUntil = delay;
                }
            }

            statuses.Add(new RuleStatus(rule, verdict, paused, delayUntil));

            if (paused || !verdict.IsBlocked)
            {
                continue;
            }

            foreach (var app in rule.Apps.Where(app => !RuleEngine.HasActiveDelay(app, exemptions, now)))
            {
                if (_terminator.KillAll(app) > 0)
                {
                    NotifyKilled(app, verdict, now);
                }
            }
        }

        foreach (var message in _reminders.Evaluate(statuses, now))
        {
            _notifier.NotifyReminder(message);
        }

        lock (_snapshotGate)
        {
            _snapshot = new MonitorSnapshot(now, statuses);
        }

        SnapshotChanged?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyKilled(string exeName, RuleVerdict verdict, DateTimeOffset now)
    {
        if (_lastKillNotice.TryGetValue(exeName, out var last) && now - last < KillNoticeInterval)
        {
            return;
        }

        _lastKillNotice[exeName] = now;
        var app = AppDisplay.GetDisplayName(exeName);
        var reason = verdict.Quota is not null ? Loc.Get("Kill.Quota") : Loc.Get("Kill.Blocked");
        _notifier.Notify(AppInfo.Name, $"{app}: {reason}");
    }
}
