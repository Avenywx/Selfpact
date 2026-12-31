// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using FiveHourLimit.App.Services;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.App.ViewModels;

/// <summary>One line of the rule list. Static text is set once; live values are refreshed once per second.</summary>
public sealed partial class RuleRowViewModel : ObservableObject
{
    private const double MinutesPerDay = 24 * 60;

    private readonly RuleTypeRegistry _registry;

    public RuleRowViewModel(Rule rule, RuleTypeRegistry registry)
    {
        Rule = rule;
        _registry = registry;

        var type = registry.Get(rule.TypeId);
        TypeName = Loc.Get("RuleType." + rule.TypeId);
        Parameters = type.FormatParameters(rule.Parameters);

        var names = rule.Apps.Select(AppDisplay.GetDisplayName).ToList();
        AppNames = string.Join(", ", names.Take(2));
        MoreApps = names.Count > 2 ? $"+{names.Count - 2}" : "";
        AppDetail = string.Join(", ", rule.Apps);
        Icon = IconExtractor.GetIcon(rule.Apps[0]);

        if (type is SlidingWindowRuleType)
        {
            HasTimeline = true;
            TimelineToolTip = Loc.Format("Rules.SlidingTimelineHint", Loc.FormatMinutes(rule.Parameters.Get(SlidingWindowRuleType.Window)));
        }
        else if (type is BlockPeriodRuleType)
        {
            var start = rule.Parameters.Get(BlockPeriodRuleType.Start);
            var end = rule.Parameters.Get(BlockPeriodRuleType.End);
            HasStrip = true;
            if (start < end)
            {
                StripAStart = start / MinutesPerDay;
                StripALength = (end - start) / MinutesPerDay;
            }
            else
            {
                StripAStart = start / MinutesPerDay;
                StripALength = (MinutesPerDay - start) / MinutesPerDay;
                HasStripB = true;
                StripBLength = end / MinutesPerDay;
            }
        }
    }

    public Rule Rule { get; }

    public ImageSource Icon { get; }

    public string AppNames { get; }

    public string MoreApps { get; }

    public string AppDetail { get; }

    public string TypeName { get; }

    public string Parameters { get; }

    public bool HasTimeline { get; }

    public string TimelineToolTip { get; } = "";

    public bool HasStrip { get; }

    public bool HasStripB { get; }

    public double StripAStart { get; }

    public double StripALength { get; }

    public double StripBLength { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGaugeBar))]
    private bool _hasGauge;

    public bool HasGaugeBar => HasGauge && !HasTimeline;

    [ObservableProperty]
    private IReadOnlyList<TimelineSpan> _timelineSegments = [];

    [ObservableProperty]
    private double _gaugeValue;

    [ObservableProperty]
    private string _gaugeBrushKey = "AccentBrush";

    [ObservableProperty]
    private string _usageText = "";

    [ObservableProperty]
    private string _nextText = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _statusBrushKey = "AccentBrush";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseLabel))]
    private bool _isPaused;

    [ObservableProperty]
    private bool _isBlocked;

    public string PauseLabel => Loc.Get(IsPaused ? "Rules.Resume" : "Rules.Pause");

    public void Update(RuleStatus status, DateTimeOffset now)
    {
        var verdict = status.Verdict;
        IsPaused = status.IsPaused;
        IsBlocked = verdict.IsBlocked && !status.IsPaused && status.DelayUntil is null;

        if (verdict.Quota is { } quota)
        {
            HasGauge = true;
            GaugeValue = quota <= TimeSpan.Zero ? 1 : Math.Clamp(verdict.Used / quota, 0, 1);
            GaugeBrushKey = verdict.IsBlocked ? "DangerBrush" : GaugeValue >= 0.8 ? "WarnBrush" : "AccentBrush";
            UsageText = Loc.Format("Rules.Usage", Loc.FormatClock(verdict.Used), Loc.FormatClock(verdict.Remaining!.Value));
        }
        else
        {
            HasGauge = false;
            UsageText = "";
        }

        if (HasTimeline && TimelineChanged(TimelineSegments, verdict.TimelineSpans))
        {
            TimelineSegments = verdict.TimelineSpans;
        }

        if (status.IsPaused)
        {
            StatusText = Loc.Get("Status.Paused");
            StatusBrushKey = "MutedBrush";
            NextText = "—";
        }
        else if (status.DelayUntil is { } delayEnd)
        {
            StatusText = Loc.Format("Status.Delay", Loc.FormatClock(delayEnd - now));
            StatusBrushKey = "AccentBrush";
            NextText = Loc.Get("Rules.Now");
        }
        else if (verdict.IsBlocked)
        {
            StatusText = Loc.Get(verdict.Quota is not null ? "Status.Exhausted" : "Status.Blocked");
            StatusBrushKey = "DangerBrush";
            NextText = verdict.NextAvailableAt is { } available ? FormatTime(available, now) : "—";
        }
        else
        {
            StatusText = Loc.Get("Status.Active");
            StatusBrushKey = "AccentBrush";
            NextText = Loc.Get("Rules.Now");
        }
    }

    private static bool TimelineChanged(IReadOnlyList<TimelineSpan> previous, IReadOnlyList<TimelineSpan> next)
    {
        if (previous.Count != next.Count)
        {
            return true;
        }

        const double Epsilon = 0.0005;
        for (var i = 0; i < previous.Count; i++)
        {
            if (Math.Abs(previous[i].Start - next[i].Start) >= Epsilon
                || Math.Abs(previous[i].Length - next[i].Length) >= Epsilon)
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatTime(DateTimeOffset time, DateTimeOffset now)
    {
        var format = time.Date == now.Date ? "HH:mm" : "MM-dd HH:mm";
        return time.ToString(format, CultureInfo.CurrentCulture);
    }
}
