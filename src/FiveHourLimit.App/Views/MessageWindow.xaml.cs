// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Windows;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.App.Views;

/// <summary>A message with one button, or a question with a cancel button.</summary>
public partial class MessageWindow : Window
{
    private MessageWindow()
    {
        InitializeComponent();
    }

    public static void Show(Window? owner, string title, string message, string? okText = null)
    {
        var window = Create(owner, title, message, okText ?? Loc.Get("Common.Ok"), null, danger: false);
        window.ShowDialog();
    }

    public static bool Confirm(Window? owner, string title, string message, string confirmText, bool danger = false)
    {
        var window = Create(owner, title, message, confirmText, Loc.Get("Common.Cancel"), danger);
        return window.ShowDialog() == true;
    }

    private static MessageWindow Create(
        Window? owner, string title, string message, string okText, string? cancelText, bool danger)
    {
        var window = new MessageWindow
        {
            Owner = owner,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Title = AppInfo.Name
        };
        window.TitleText.Text = title;
        window.MessageText.Text = message;
        window.OkButton.Content = okText;
        window.CancelButton.Content = cancelText;
        window.CancelButton.Visibility = cancelText is null ? Visibility.Collapsed : Visibility.Visible;
        if (danger)
        {
            window.OkButton.Style = (Style)window.FindResource("DangerButton");
        }

        return window;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
