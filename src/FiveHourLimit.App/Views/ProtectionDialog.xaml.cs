// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Windows;
using FiveHourLimit.App.ViewModels;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Protection;

namespace FiveHourLimit.App.Views;

public partial class ProtectionDialog : Window
{
    public ProtectionDialog(ProtectionDialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Title = AppInfo.Name;
    }

    public ProtectionOutcome? Outcome => ViewModel.Outcome;

    public string? EnteredPassword => ViewModel.EnteredPassword;

    private ProtectionDialogViewModel ViewModel => (ProtectionDialogViewModel)DataContext;

    private void OnPasswordChanged(object sender, RoutedEventArgs e) => ViewModel.Password = PasswordBox.Password;

    private async void OnSubmit(object sender, RoutedEventArgs e)
    {
        try
        {
            if (await ViewModel.SubmitAsync())
            {
                DialogResult = true;
            }
        }
        catch (Exception exception)
        {
            ViewModel.Message = Loc.Format("Protection.Failed", exception.Message);
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
