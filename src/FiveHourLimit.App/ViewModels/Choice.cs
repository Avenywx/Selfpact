// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.ComponentModel;
using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.App.ViewModels;

/// <summary>An entry of a combo box whose label comes from the string table and follows the language.</summary>
public sealed class Choice : INotifyPropertyChanged
{
    private readonly Func<string> _label;

    public Choice(string code, object value, Func<string> label)
    {
        Code = code;
        Value = value;
        _label = label;
        // Weak subscription so recreated windows do not leak Choice instances via static Loc.Instance.
        PropertyChangedEventManager.AddHandler(Loc.Instance, OnLocalizationChanged, string.Empty);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Code { get; }

    public object Value { get; }

    public string Name => _label();

    private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
}
