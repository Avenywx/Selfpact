// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.IO;
using System.Windows;
using FiveHourLimit.App.ViewModels;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;
using Microsoft.Win32;

namespace FiveHourLimit.App.Views;

public partial class RuleEditorWindow : Window
{
    public RuleEditorWindow()
    {
        InitializeComponent();
        Title = AppInfo.Name;
    }

    private RuleEditorViewModel ViewModel => (RuleEditorViewModel)DataContext;

    public static bool? Show(Window? owner, RuleEditorViewModel viewModel)
    {
        var window = new RuleEditorWindow { DataContext = viewModel, Owner = owner };
        return window.ShowDialog();
    }

    private void OnPickRunning(object sender, RoutedEventArgs e)
    {
        var app = ProcessPickerWindow.Pick(this);
        if (app is not null)
        {
            ViewModel.AddApp(app.ExeName, app.Path);
        }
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
            ViewModel.AddApp(Path.GetFileName(dialog.FileName), dialog.FileName);
        }
    }

    private void OnRemoveApp(object sender, RoutedEventArgs e) =>
        ViewModel.RemoveApp((AppEntry)((FrameworkElement)sender).Tag);

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (ViewModel.TryBuildRule() is not null)
        {
            DialogResult = true;
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
