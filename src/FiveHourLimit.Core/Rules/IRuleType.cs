// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core.Rules;

/// <summary>A normalized horizontal span within a rule's timeline bar, where Start and Length are in [0, 1].</summary>
public readonly record struct TimelineSpan(double Start, double Length);

/// <summary>Outcome of evaluating one rule against the usage record.</summary>
public sealed record RuleVerdict
{
    public bool IsBlocked { get; init; }

    /// <summary>Usage that counts for the rule in the current window, slot or day.</summary>
    public TimeSpan Used { get; init; }

    /// <summary>Allowed usage in the current window, or null for rule types without a quota.</summary>
    public TimeSpan? Quota { get; init; }

    public TimeSpan? Remaining => Quota is null ? null : Quota.Value - Used;

    /// <summary>When the rule is blocked: the moment it becomes usable again, if known.</summary>
    public DateTimeOffset? NextAvailableAt { get; init; }

    /// <summary>When the rule is not blocked: the moment it will start blocking, if known.</summary>
    public DateTimeOffset? NextBlockAt { get; init; }

    /// <summary>Normalized foreground spans inside the current sliding window ([now - window, now]).</summary>
    public IReadOnlyList<TimelineSpan> TimelineSpans { get; init; } = [];
}

/// <summary>
/// One kind of rule. Implementations are pure: the same usage, parameters and clock always give the same verdict.
/// Adding a type means adding a class here and registering it; collection and storage stay untouched.
/// </summary>
public interface IRuleType
{
    /// <summary>Stable identifier persisted with the rule.</summary>
    string Id { get; }

    IReadOnlyList<ParameterField> Fields { get; }

    /// <summary>Human-readable summary of the parameters, e.g. "5 h window, 60 min".</summary>
    string FormatParameters(RuleParameters parameters);

    /// <summary>Returns an error message when the parameters do not make sense, otherwise null.</summary>
    string? ValidateParameters(RuleParameters parameters);

    RuleVerdict Evaluate(IReadOnlyList<TimeRange> usage, RuleParameters parameters, DateTimeOffset now, TimeZoneInfo timeZone);
}
