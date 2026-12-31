// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core.Rules;

public sealed class RuleTypeRegistry
{
    private readonly Dictionary<string, IRuleType> _types;

    public static IReadOnlyList<IRuleType> BuiltIn { get; } =
    [
        new SlidingWindowRuleType(),
        new FixedSlotRuleType(),
        new BlockPeriodRuleType(),
        new DailyCapRuleType()
    ];

    public RuleTypeRegistry(IEnumerable<IRuleType>? types = null)
    {
        var list = (types ?? BuiltIn).ToList();
        _types = list.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        All = list;
    }

    public IReadOnlyList<IRuleType> All { get; }

    public bool TryGet(string id, out IRuleType type) => _types.TryGetValue(id, out type!);

    public IRuleType Get(string id) =>
        _types.TryGetValue(id, out var type) ? type : throw new KeyNotFoundException($"Unknown rule type '{id}'.");
}
