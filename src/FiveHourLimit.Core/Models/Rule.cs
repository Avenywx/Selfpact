// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Rules;

namespace FiveHourLimit.Core.Models;

public sealed class Rule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Identifier of the rule type, see <see cref="IRuleType.Id"/>.</summary>
    public string TypeId { get; set; } = "";

    public RuleParameters Parameters { get; set; } = RuleParameters.Empty;

    /// <summary>Executable file names (no path), matched case-insensitively.</summary>
    public List<string> Apps { get; set; } = [];

    /// <summary>Minutes of lead time at which to remind before the quota runs out or the blocked period starts.</summary>
    public List<int> ReminderMinutes { get; set; } = [];

    // The rule can start counting again without erasing history shared with other rules.
    public DateTimeOffset? UsageResetAt { get; set; }

    public bool AppliesTo(string exeName) =>
        Apps.Any(a => string.Equals(a, exeName, StringComparison.OrdinalIgnoreCase));
}
