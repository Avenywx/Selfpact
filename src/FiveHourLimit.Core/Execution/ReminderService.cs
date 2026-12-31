// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.Core.Execution;

public sealed record ReminderMessage(string Title, string Body, int MinutesLeft, IReadOnlyList<string> Apps);

/// <summary>
/// Fires each reminder threshold once per episode: when the quota is about to run out, or when a blocked
/// period is about to start.
/// </summary>
public sealed class ReminderService
{
    private readonly Dictionary<Guid, (DateTimeOffset? ResetAt, HashSet<int> Thresholds)> _fired = [];

    public void Reset() => _fired.Clear();

    public IReadOnlyList<ReminderMessage> Evaluate(IReadOnlyList<RuleStatus> statuses, DateTimeOffset now)
    {
        var messages = new List<ReminderMessage>();

        foreach (var status in statuses)
        {
            if (status.IsPaused || status.DelayUntil is not null || status.Verdict.IsBlocked)
            {
                continue;
            }

            var timeLeft = status.Verdict.Quota is not null
                ? status.Verdict.Remaining
                : status.Verdict.NextBlockAt - now;
            if (timeLeft is null)
            {
                continue;
            }

            var due = status.Rule.ReminderMinutes
                .Where(minutes => minutes > 0 && timeLeft <= TimeSpan.FromMinutes(minutes))
                .OrderBy(minutes => minutes)
                .ToList();

            if (due.Count == 0)
            {
                _fired.Remove(status.Rule.Id);
                continue;
            }

            if (!_fired.TryGetValue(status.Rule.Id, out var fired) || fired.ResetAt != status.Rule.UsageResetAt)
            {
                _fired[status.Rule.Id] = fired = (status.Rule.UsageResetAt, []);
            }

            var next = due.FirstOrDefault(minutes => !fired.Thresholds.Contains(minutes));
            if (next == 0)
            {
                continue;
            }

            // Every threshold that is already due counts as announced; only the closest one is worth a notification.
            foreach (var minutes in due)
            {
                fired.Thresholds.Add(minutes);
            }

            var app = AppDisplay.GetDisplayName(status.Rule.Apps[0]);
            var minutesLeft = Math.Max(1, (int)Math.Ceiling(timeLeft.Value.TotalMinutes));
            var text = status.Verdict.Quota is not null
                ? Loc.Format("Reminder.Quota", app, minutesLeft)
                : Loc.Format("Reminder.Block", app, minutesLeft);
            messages.Add(new ReminderMessage(AppInfo.Name, text, minutesLeft, status.Rule.Apps));
        }

        foreach (var ruleId in _fired.Keys.Where(id => statuses.All(s => s.Rule.Id != id)).ToList())
        {
            _fired.Remove(ruleId);
        }

        return messages;
    }
}
