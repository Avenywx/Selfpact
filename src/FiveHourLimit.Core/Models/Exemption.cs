// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Core.Models;

public enum ExemptionKind
{
    /// <summary>A rule is switched off. Applies to the rule only; usage during the pause never counts for it.</summary>
    Pause,

    /// <summary>Extra time granted for one application. Applies to every rule that covers that application.</summary>
    Delay
}

/// <summary>
/// A stretch of time during which a rule does not count usage. An open-ended exemption (no end) is a rule
/// that is currently paused.
/// </summary>
public sealed class Exemption
{
    public long Id { get; set; }
    public ExemptionKind Kind { get; set; }
    public Guid? RuleId { get; set; }
    public string? Exe { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset? End { get; set; }

    public bool IsActiveAt(DateTimeOffset time) => Start <= time && (End is null || time < End);

    public TimeRange ToRange() => new(Start, End ?? DateTimeOffset.MaxValue);
}
