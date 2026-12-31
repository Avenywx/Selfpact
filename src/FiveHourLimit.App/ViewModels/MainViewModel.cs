// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FiveHourLimit.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    public MainViewModel(AppServices services, AppController controller)
    {
        Rules = new RulesViewModel(services, controller);
        Settings = new SettingsViewModel(services, controller);
    }

    public RulesViewModel Rules { get; }

    public SettingsViewModel Settings { get; }

    public void Dispose()
    {
        Rules.Dispose();
        Settings.Dispose();
    }

    [ObservableProperty]
    private bool _isRulesSelected = true;

    [ObservableProperty]
    private bool _isSettingsSelected;

    [RelayCommand]
    private void ShowRules()
    {
        IsRulesSelected = true;
        IsSettingsSelected = false;
    }

    [RelayCommand]
    private void ShowSettings()
    {
        IsRulesSelected = false;
        IsSettingsSelected = true;
    }
}
