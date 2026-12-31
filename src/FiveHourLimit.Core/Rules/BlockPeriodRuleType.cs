// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.Core.Rules;

/// <summary>No use between two clock times every day. The period may cross midnight, e.g. 21:00 to 6:00.</summary>
public sealed class BlockPeriodRuleType : IRuleType
{
    public const string TypeId = "block-period";

    public static readonly ParameterField Start = ParameterField.TimeOfDay("startMinute", 21 * 60);
    public static readonly ParameterField End = ParameterField.TimeOfDay("endMinute", 6 * 60);

    public string Id => TypeId;

    public IReadOnlyList<ParameterField> Fields { get; } = [Start, End];

    public string FormatParameters(RuleParameters parameters) =>
        Loc.Format("Param.BlockPeriod", Loc.FormatTimeOfDay(parameters.Get(Start)), Loc.FormatTimeOfDay(parameters.Get(End)));

    public string? ValidateParameters(RuleParameters parameters) =>
        parameters.Get(Start) == parameters.Get(End) ? Loc.Get("Validation.BlockPeriodEqual") : null;

    public RuleVerdict Evaluate(IReadOnlyList<TimeRange> usage, RuleParameters parameters, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var start = parameters.Get(Start);
        var end = parameters.Get(End);
        var local = TimeZoneInfo.ConvertTime(now, timeZone).DateTime;
        var minuteOfDay = local.Hour * 60 + local.Minute;

        var blocked = start < end
            ? minuteOfDay >= start && minuteOfDay < end
            : minuteOfDay >= start || minuteOfDay < end;

        return new RuleVerdict
        {
            IsBlocked = blocked,
            NextAvailableAt = blocked ? NextOccurrence(end, local, timeZone) : null,
            NextBlockAt = blocked ? null : NextOccurrence(start, local, timeZone)
        };
    }

    private static DateTimeOffset NextOccurrence(int minuteOfDay, DateTime localNow, TimeZoneInfo timeZone)
    {
        var candidate = localNow.Date.AddMinutes(minuteOfDay);
        if (candidate <= localNow)
        {
            candidate = candidate.AddDays(1);
        }

        return new DateTimeOffset(candidate, timeZone.GetUtcOffset(candidate));
    }
}
