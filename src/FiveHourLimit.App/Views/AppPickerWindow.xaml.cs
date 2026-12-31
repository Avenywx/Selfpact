// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FiveHourLimit.App.Services;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.App.Views;

public sealed record AppChoice(string ExeName)
{
    public string DisplayName => AppDisplay.GetDisplayName(ExeName);

    public ImageSource Icon => IconExtractor.GetIcon(ExeName);
}

/// <summary>Asks which of a rule's applications a delay is for.</summary>
public partial class AppPickerWindow : Window
{
    private AppPickerWindow()
    {
        InitializeComponent();
        Title = AppInfo.Name;
        DataContext = this;
    }

    public ObservableCollection<AppChoice> Apps { get; } = [];

    private string? Selected { get; set; }

    public static string? Pick(Window? owner, IReadOnlyList<string> apps)
    {
        var window = new AppPickerWindow { Owner = owner };
        foreach (var app in apps)
        {
            window.Apps.Add(new AppChoice(app));
        }

        return window.ShowDialog() == true ? window.Selected : null;
    }

    private void OnSelect(object sender, RoutedEventArgs e) => SelectCurrent();

    private void OnListDoubleClick(object sender, RoutedEventArgs e) => SelectCurrent();

    private void SelectCurrent()
    {
        if (AppList.SelectedItem is AppChoice choice)
        {
            Selected = choice.ExeName;
            DialogResult = true;
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
