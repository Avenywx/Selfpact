// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Windows;
using FiveHourLimit.App.ViewModels;

namespace FiveHourLimit.App;

public partial class MainWindow : Window
{
    private readonly AppServices _services;
    private readonly AppController _controller;

    public MainWindow(AppServices services, AppController? controller = null)
    {
        InitializeComponent();
        _services = services;
        _controller = controller ?? new AppController(services);
        DataContext = new MainViewModel(services, _controller);
    }

    public void ShowInitialPassword()
    {
        if (!_services.Passwords.HasPassword && _controller.EnsurePassword())
        {
            ((MainViewModel)DataContext).Settings.Reload();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is IDisposable disposable)
        {
            disposable.Dispose();
        }

        DataContext = null;
        base.OnClosed(e);
    }
}
