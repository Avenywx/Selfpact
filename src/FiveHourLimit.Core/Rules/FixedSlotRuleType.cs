// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.Core.Rules;

/// <summary>
/// The day is cut into equal slots starting at an alignment time; each slot allows Q minutes of use.
/// The last slot of a day is shorter when the slot length does not divide the day.
/// </summary>
public sealed class FixedSlotRuleType : IRuleType
{
    public const string TypeId = "fixed-slot";

    public static readonly ParameterField SlotLength = ParameterField.Duration("slotMinutes", 60, 1, 24 * 60);
    public static readonly ParameterField AlignStart = ParameterField.TimeOfDay("alignMinute", 0);
    public static readonly ParameterField Quota = ParameterField.Duration("quotaMinutes", 30, 1, 24 * 60);

    public string Id => TypeId;

    public IReadOnlyList<ParameterField> Fields { get; } = [SlotLength, AlignStart, Quota];

    public string FormatParameters(RuleParameters parameters) => Loc.Format(
        "Param.FixedSlot",
        Loc.FormatMinutes(parameters.Get(SlotLength)),
        Loc.FormatTimeOfDay(parameters.Get(AlignStart)),
        Loc.FormatMinutes(parameters.Get(Quota)));

    public string? ValidateParameters(RuleParameters parameters) =>
        parameters.Get(Quota) > parameters.Get(SlotLength) ? Loc.Get("Validation.FixedSlotQuota") : null;

    public RuleVerdict Evaluate(IReadOnlyList<TimeRange> usage, RuleParameters parameters, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var slotLength = TimeSpan.FromMinutes(parameters.Get(SlotLength));
        var quota = TimeSpan.FromMinutes(parameters.Get(Quota));

        var local = TimeZoneInfo.ConvertTime(now, timeZone).DateTime;
        var dayAnchor = local.Date + TimeSpan.FromMinutes(parameters.Get(AlignStart));
        var slotIndex = (long)Math.Floor((local - dayAnchor).Ticks / (double)slotLength.Ticks);
        var slotStartLocal = dayAnchor.AddTicks(slotIndex * slotLength.Ticks);
        var dayEndLocal = dayAnchor.AddDays(1);
        var slotEndLocal = slotStartLocal + slotLength;
        if (slotEndLocal > dayEndLocal)
        {
            slotEndLocal = dayEndLocal;
        }

        var slotStart = new DateTimeOffset(slotStartLocal, timeZone.GetUtcOffset(slotStartLocal));
        var slotEnd = new DateTimeOffset(slotEndLocal, timeZone.GetUtcOffset(slotEndLocal));
        var used = TimeRange.TotalDuration(usage, slotStart, slotEnd);

        return new RuleVerdict
        {
            IsBlocked = used >= quota,
            Used = used,
            Quota = quota,
            NextAvailableAt = used >= quota ? slotEnd : null
        };
    }
}
