// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.ComponentModel;
using System.Windows;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.App.Views;

/// <summary>Shows a new password once. It cannot be closed until the user confirms it has been saved.</summary>
public partial class PasswordRevealWindow : Window
{
    private bool _confirmed;

    private PasswordRevealWindow(string password)
    {
        InitializeComponent();
        Title = AppInfo.Name;
        PasswordText.Text = password;
    }

    public static bool Show(Window? owner, string password)
    {
        var window = new PasswordRevealWindow(password) { Owner = owner };
        return window.ShowDialog() == true;
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(PasswordText.Text);
        CopyButton.Content = Loc.Get("Password.Copied");
    }

    private void OnSavedChanged(object sender, RoutedEventArgs e) => OkButton.IsEnabled = SavedCheck.IsChecked == true;

    private void OnOk(object sender, RoutedEventArgs e)
    {
        _confirmed = true;
        DialogResult = true;
    }

    private void OnClosing(object sender, CancelEventArgs e)
    {
        if (!_confirmed)
        {
            e.Cancel = true;
        }
    }
}
