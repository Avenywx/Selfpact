// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using FiveHourLimit.App.Services;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.App.ViewModels;

public sealed record AppEntry(string ExeName, string DisplayName, ImageSource Icon);

public sealed class RuleTypeOption(IRuleType type)
{
    public IRuleType Type { get; } = type;

    public string Name => Loc.Get("RuleType." + Type.Id);
}

public sealed partial class ParameterFieldViewModel : ObservableObject
{
    public ParameterFieldViewModel(ParameterField field, int value)
    {
        Field = field;
        _valueText = field.Kind == ParameterKind.TimeOfDay
            ? Loc.FormatTimeOfDay(value)
            : value.ToString(CultureInfo.CurrentCulture);
        UpdateHint();
    }

    public ParameterField Field { get; }

    public string Label => Loc.Get("Field." + Field.Key);

    public bool IsDuration => Field.Kind == ParameterKind.DurationMinutes;

    [ObservableProperty]
    private string _valueText;

    [ObservableProperty]
    private string _hint = "";

    public bool TryGetValue(out int value)
    {
        value = 0;
        var text = ValueText.Trim();
        if (Field.Kind == ParameterKind.TimeOfDay)
        {
            var parts = text.Split(':');
            if (parts.Length == 2
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.CurrentCulture, out var hours)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.CurrentCulture, out var minutes)
                && hours is >= 0 and <= 23
                && minutes is >= 0 and <= 59)
            {
                value = hours * 60 + minutes;
                return true;
            }

            return false;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.CurrentCulture, out value);
    }

    partial void OnValueTextChanged(string value) => UpdateHint();

    private void UpdateHint()
    {
        Hint = IsDuration && TryGetValue(out var minutes) && minutes > 0 ? Loc.FormatMinutes(minutes) : "";
    }
}

public sealed partial class RuleEditorViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Rule? _original;

    public RuleEditorViewModel(AppServices services, Rule? original)
    {
        _services = services;
        _original = original;
        RuleTypes = services.Registry.All.Select(type => new RuleTypeOption(type)).ToList();

        if (original is null)
        {
            _remindersText = string.Join(", ", services.Settings.Current.DefaultReminderMinutes);
            _selectedType = RuleTypes[0];
        }
        else
        {
            foreach (var app in original.Apps)
            {
                Apps.Add(CreateEntry(app, null));
            }

            _remindersText = string.Join(", ", original.ReminderMinutes);
            _selectedType = RuleTypes.First(option => option.Type.Id == original.TypeId);
        }

        HasApps = Apps.Count > 0;
        RebuildFields();
    }

    public bool IsNew => _original is null;

    public string Title => Loc.Get(IsNew ? "Editor.AddTitle" : "Editor.EditTitle");

    public ObservableCollection<AppEntry> Apps { get; } = [];

    public IReadOnlyList<RuleTypeOption> RuleTypes { get; }

    public ObservableCollection<ParameterFieldViewModel> Fields { get; } = [];

    [ObservableProperty]
    private RuleTypeOption _selectedType;

    [ObservableProperty]
    private string _remindersText;

    [ObservableProperty]
    private string _errorMessage = "";

    [ObservableProperty]
    private bool _hasApps;

    public bool AddApp(string exeName, string? path)
    {
        if (Apps.Any(app => string.Equals(app.ExeName, exeName, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        Apps.Add(CreateEntry(exeName, path));
        HasApps = true;
        return true;
    }

    public void RemoveApp(AppEntry entry)
    {
        Apps.Remove(entry);
        HasApps = Apps.Count > 0;
    }

    /// <summary>Builds the edited rule. Returns null and fills <see cref="ErrorMessage"/> when it is not valid.</summary>
    public Rule? TryBuildRule()
    {
        var parameters = new RuleParameters();
        foreach (var field in Fields)
        {
            if (!field.TryGetValue(out var value))
            {
                ErrorMessage = Loc.Format("Editor.BadValue", field.Label);
                return null;
            }

            parameters.Set(field.Field, value);
        }

        var reminders = new List<int>();
        foreach (var part in RemindersText.Split([',', '，', ';', '；', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var minutes))
            {
                ErrorMessage = Loc.Format("Editor.BadReminder", part);
                return null;
            }

            reminders.Add(minutes);
        }

        var rule = new Rule
        {
            Id = _original?.Id ?? Guid.NewGuid(),
            TypeId = SelectedType.Type.Id,
            Parameters = parameters,
            Apps = Apps.Select(app => app.ExeName).ToList(),
            ReminderMinutes = reminders.Distinct().OrderByDescending(minutes => minutes).ToList()
        };

        var errors = _services.Engine.Validate(rule);
        if (errors.Count > 0)
        {
            ErrorMessage = string.Join(Environment.NewLine, errors);
            return null;
        }

        ErrorMessage = "";
        return rule;
    }

    public Rule BuildRule() => TryBuildRule() ?? throw new InvalidOperationException("The rule is not valid.");

    partial void OnSelectedTypeChanged(RuleTypeOption value) => RebuildFields();

    private void RebuildFields()
    {
        Fields.Clear();
        foreach (var field in SelectedType.Type.Fields)
        {
            var value = _original is not null && _original.TypeId == SelectedType.Type.Id
                ? _original.Parameters.Get(field)
                : field.DefaultValue;
            Fields.Add(new ParameterFieldViewModel(field, value));
        }
    }

    private static AppEntry CreateEntry(string exeName, string? path)
    {
        AppDisplay.Remember(exeName, path);
        return new AppEntry(exeName, AppDisplay.GetDisplayName(exeName), IconExtractor.GetIcon(exeName));
    }
}
