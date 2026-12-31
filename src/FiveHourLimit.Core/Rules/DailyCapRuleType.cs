// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.Core.Rules;

/// <summary>At most Q minutes of use per calendar day, resetting at local midnight.</summary>
public sealed class DailyCapRuleType : IRuleType
{
    public const string TypeId = "daily-cap";

    public static readonly ParameterField Quota = ParameterField.Duration("quotaMinutes", 120, 1, 24 * 60);

    public string Id => TypeId;

    public IReadOnlyList<ParameterField> Fields { get; } = [Quota];

    public string FormatParameters(RuleParameters parameters) =>
        Loc.Format("Param.DailyCap", Loc.FormatMinutes(parameters.Get(Quota)));

    public string? ValidateParameters(RuleParameters parameters) => null;

    public RuleVerdict Evaluate(IReadOnlyList<TimeRange> usage, RuleParameters parameters, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var quota = TimeSpan.FromMinutes(parameters.Get(Quota));
        var local = TimeZoneInfo.ConvertTime(now, timeZone).DateTime;
        var dayStartLocal = local.Date;
        var dayEndLocal = dayStartLocal.AddDays(1);
        var dayStart = new DateTimeOffset(dayStartLocal, timeZone.GetUtcOffset(dayStartLocal));
        var dayEnd = new DateTimeOffset(dayEndLocal, timeZone.GetUtcOffset(dayEndLocal));

        var used = TimeRange.TotalDuration(usage, dayStart, dayEnd);

        return new RuleVerdict
        {
            IsBlocked = used >= quota,
            Used = used,
            Quota = quota,
            NextAvailableAt = used >= quota ? dayEnd : null
        };
    }
}
