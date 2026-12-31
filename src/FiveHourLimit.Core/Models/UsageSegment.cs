// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core.Models;

/// <summary>A stretch of time during which one application held the foreground.</summary>
public sealed class UsageSegment
{
    public long Id { get; set; }
    public string Exe { get; set; } = "";
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
}
