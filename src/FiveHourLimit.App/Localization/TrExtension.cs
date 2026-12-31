// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Windows.Data;
using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.App.Localization;

/// <summary>
/// XAML usage: Text="{loc:Tr Rules.Title}". Produces a binding to the string table, so text follows the
/// language chosen in settings without reloading the window.
/// </summary>
public sealed class TrExtension : Binding
{
    public TrExtension(string key)
        : base($"[{key}]")
    {
        Source = Loc.Instance;
        Mode = BindingMode.OneWay;
    }
}
