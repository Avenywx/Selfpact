// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;

namespace FiveHourLimit.Core.Rules;

/// <summary>
/// Turns the usage record into verdicts. Every method is a pure function of its arguments, so the whole
/// enforcement logic can be unit tested without a clock, a database or a running process.
/// </summary>
public sealed class RuleEngine
{
    private readonly RuleTypeRegistry _registry;

    public RuleEngine(RuleTypeRegistry registry) => _registry = registry;

    public static bool IsPaused(Rule rule, IEnumerable<Exemption> exemptions) =>
        exemptions.Any(e => e.Kind == ExemptionKind.Pause && e.RuleId == rule.Id && e.End is null);

    public static bool HasActiveDelay(string exeName, IEnumerable<Exemption> exemptions, DateTimeOffset now) =>
        GetActiveDelayEnd(exeName, exemptions, now) is not null;

    public static DateTimeOffset? GetActiveDelayEnd(string exeName, IEnumerable<Exemption> exemptions, DateTimeOffset now) =>
        exemptions
            .Where(e => e.Kind == ExemptionKind.Delay
                        && string.Equals(e.Exe, exeName, StringComparison.OrdinalIgnoreCase)
                        && e.IsActiveAt(now))
            .Select(e => e.End)
            .Max();

    /// <summary>
    /// Usage of the rule's applications with pauses of the rule and delays of each application cut out.
    /// </summary>
    public static IReadOnlyList<TimeRange> GetEffectiveUsage(
        Rule rule,
        IReadOnlyList<UsageSegment> usage,
        IReadOnlyList<Exemption> exemptions)
    {
        var pauses = exemptions
            .Where(e => e.Kind == ExemptionKind.Pause && e.RuleId == rule.Id)
            .Select(e => e.ToRange())
            .ToList();

        var result = new List<TimeRange>();
        foreach (var segment in usage)
        {
            if (!rule.AppliesTo(segment.Exe))
            {
                continue;
            }

            var period = new TimeRange(segment.Start, segment.End);
            if (rule.UsageResetAt is { } resetAt)
            {
                period = period.Clip(resetAt, DateTimeOffset.MaxValue);
            }

            if (period.IsEmpty)
            {
                continue;
            }

            var pieces = new List<TimeRange> { period };
            foreach (var pause in pauses)
            {
                pieces = TimeRange.Subtract(pieces, pause);
            }

            foreach (var delay in exemptions.Where(e =>
                         e.Kind == ExemptionKind.Delay
                         && string.Equals(e.Exe, segment.Exe, StringComparison.OrdinalIgnoreCase)))
            {
                pieces = TimeRange.Subtract(pieces, delay.ToRange());
            }

            result.AddRange(pieces);
        }

        return result;
    }

    public RuleVerdict Evaluate(
        Rule rule,
        IReadOnlyList<UsageSegment> usage,
        IReadOnlyList<Exemption> exemptions,
        DateTimeOffset now,
        TimeZoneInfo timeZone)
    {
        var type = _registry.Get(rule.TypeId);
        var effectiveUsage = GetEffectiveUsage(rule, usage, exemptions);
        return type.Evaluate(effectiveUsage, rule.Parameters, now, timeZone);
    }

    /// <summary>
    /// Whether one application of the rule must be terminated now. A paused rule and an application with an
    /// active delay are never blocked, whatever the verdict says.
    /// </summary>
    public static bool IsBlockedForApp(
        Rule rule,
        string exeName,
        RuleVerdict verdict,
        IReadOnlyList<Exemption> exemptions,
        DateTimeOffset now) =>
        verdict.IsBlocked && !IsPaused(rule, exemptions) && !HasActiveDelay(exeName, exemptions, now);

    public IReadOnlyList<string> Validate(Rule rule)
    {
        var errors = new List<string>();

        if (rule.Apps.Count == 0)
        {
            errors.Add(Loc.Get("Validation.NoApps"));
        }

        foreach (var app in rule.Apps)
        {
            if (string.IsNullOrWhiteSpace(app)
                || app.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(Loc.Format("Validation.BadApp", app));
            }
        }

        if (rule.Apps.Distinct(StringComparer.OrdinalIgnoreCase).Count() != rule.Apps.Count)
        {
            errors.Add(Loc.Get("Validation.DuplicateApps"));
        }

        if (!_registry.TryGet(rule.TypeId, out var type))
        {
            errors.Add(Loc.Format("Validation.UnknownType", rule.TypeId));
            return errors;
        }

        foreach (var field in type.Fields)
        {
            var value = rule.Parameters.Get(field);
            if (!field.Contains(value))
            {
                errors.Add(Loc.Format("Validation.ParameterRange", field.Key, field.Min, field.Max));
            }
        }

        var typeError = type.ValidateParameters(rule.Parameters);
        if (typeError is not null)
        {
            errors.Add(typeError);
        }

        foreach (var minutes in rule.ReminderMinutes)
        {
            if (minutes < 1 || minutes > 24 * 60)
            {
                errors.Add(Loc.Format("Validation.ReminderRange", minutes));
            }
        }

        return errors;
    }
}
