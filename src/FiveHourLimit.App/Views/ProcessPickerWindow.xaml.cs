// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using FiveHourLimit.App.Services;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Tracking;
using Microsoft.Win32;

namespace FiveHourLimit.App.Views;

public sealed record RunningAppRow(RunningApp App)
{
    public ImageSource Icon => IconExtractor.GetIcon(App.ExeName, App.Path);

    public string Title => App.WindowTitle.Length > 0 ? App.WindowTitle : Loc.Get("Picker.NoVisibleWindow");

    public string ExeName => App.ExeName;

    public string Path => App.Path;
}

/// <summary>Lists the programs that are running, or lets the user pick an executable file instead.</summary>
public partial class ProcessPickerWindow : Window
{
    private readonly ICollectionView _apps;

    private ProcessPickerWindow()
    {
        InitializeComponent();
        Title = AppInfo.Name;
        var rows = ProcessCatalog.GetRunningApps().Select(app => new RunningAppRow(app)).ToList();
        _apps = CollectionViewSource.GetDefaultView(rows);
        _apps.Filter = item =>
        {
            var row = (RunningAppRow)item;
            var search = SearchBox.Text.Trim();
            return row.ExeName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || row.App.WindowTitle.Contains(search, StringComparison.OrdinalIgnoreCase);
        };
        AppList.ItemsSource = _apps;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => _apps?.Refresh();

    private RunningApp? Selected { get; set; }

    public static RunningApp? Pick(Window? owner)
    {
        var window = new ProcessPickerWindow { Owner = owner };
        return window.ShowDialog() == true ? window.Selected : null;
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = Loc.Get("Editor.FileFilter"),
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            Selected = new RunningApp(Path.GetFileName(dialog.FileName), dialog.FileName, "");
            DialogResult = true;
        }
    }

    private void OnSelect(object sender, RoutedEventArgs e) => SelectCurrent();

    private void OnListDoubleClick(object sender, RoutedEventArgs e) => SelectCurrent();

    private void SelectCurrent()
    {
        if (AppList.SelectedItem is RunningAppRow row)
        {
            Selected = row.App;
            DialogResult = true;
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
