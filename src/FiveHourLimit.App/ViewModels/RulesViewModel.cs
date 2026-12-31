// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FiveHourLimit.App.Views;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.App.ViewModels;

public sealed partial class RulesViewModel : ObservableObject, IDisposable
{
    private readonly AppServices _services;
    private readonly AppController _controller;
    private bool _disposed;

    public RulesViewModel(AppServices services, AppController controller)
    {
        _services = services;
        _controller = controller;

        _services.Store.Changed += OnStoreChanged;
        _services.Monitor.SnapshotChanged += OnSnapshotChanged;
        Loc.Instance.PropertyChanged += OnLanguageChanged;

        Rebuild();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _services.Store.Changed -= OnStoreChanged;
        _services.Monitor.SnapshotChanged -= OnSnapshotChanged;
        Loc.Instance.PropertyChanged -= OnLanguageChanged;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => OnUiThread(Rebuild);

    private void OnSnapshotChanged(object? sender, EventArgs e) => OnUiThread(UpdateLive);

    public ObservableCollection<RuleRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    private bool _hasRules;

    [ObservableProperty]
    private string _summary = "";

    [RelayCommand]
    private async System.Threading.Tasks.Task AddRuleAsync()
    {
        var editor = new RuleEditorViewModel(_services, null);
        if (RuleEditorWindow.Show(MainWindow, editor) != true)
        {
            return;
        }

        await _controller.SaveRuleAsync(editor.BuildRule(), isNew: true);
    }

    [RelayCommand]
    private async System.Threading.Tasks.Task EditRuleAsync(RuleRowViewModel row)
    {
        var editor = new RuleEditorViewModel(_services, row.Rule);
        if (RuleEditorWindow.Show(MainWindow, editor) != true)
        {
            return;
        }

        await _controller.SaveRuleAsync(editor.BuildRule(), isNew: false);
    }

    [RelayCommand]
    private async System.Threading.Tasks.Task DeleteRuleAsync(RuleRowViewModel row) =>
        await _controller.DeleteRuleAsync(row.Rule);

    [RelayCommand]
    private async System.Threading.Tasks.Task ResetUsageAsync(RuleRowViewModel row) =>
        await _controller.ResetUsageAsync(row.Rule);

    [RelayCommand]
    private async System.Threading.Tasks.Task TogglePauseAsync(RuleRowViewModel row) =>
        await _controller.TogglePauseAsync(row.Rule);

    [RelayCommand]
    private async System.Threading.Tasks.Task RequestDelayAsync(RuleRowViewModel row) =>
        await _controller.RequestDelayAsync(row.Rule);

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => OnUiThread(Rebuild);

    private static void OnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }

    private void Rebuild()
    {
        if (_disposed)
        {
            return;
        }

        Rows.Clear();
        foreach (var rule in _services.Store.GetRules())
        {
            Rows.Add(new RuleRowViewModel(rule, _services.Registry));
        }

        HasRules = Rows.Count > 0;
        UpdateLive();
    }

    private void UpdateLive()
    {
        if (_disposed)
        {
            return;
        }

        var snapshot = _services.Monitor.Snapshot;
        var statuses = snapshot.Rules.ToDictionary(status => status.Rule.Id);
        foreach (var row in Rows)
        {
            if (statuses.TryGetValue(row.Rule.Id, out var status))
            {
                row.Update(status, snapshot.Now);
            }
        }

        var active = snapshot.Rules.Count(status => !status.IsPaused);
        Summary = Loc.Format("Rules.Summary", Rows.Count, active);
    }

    private static Window? MainWindow => Application.Current?.MainWindow;
}
