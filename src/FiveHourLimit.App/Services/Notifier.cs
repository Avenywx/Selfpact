// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using FiveHourLimit.App.Views;
using FiveHourLimit.Core.Execution;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.App.Services;

public sealed class Notifier(TrayIcon tray, SettingsService settings) : INotifier, IDisposable
{
    private OsdReminderWindow? _osd;

    public void Notify(string title, string message) => tray.ShowBalloon(title, message);

    public void NotifyReminder(ReminderMessage reminder)
    {
        Notify(reminder.Title, reminder.Body);
        var options = settings.Current.Osd;
        if (!options.Enabled)
        {
            return;
        }

        var (window, exeName) = WindowInspector.GetForegroundApp();
        if (exeName is not null && reminder.Apps.Contains(exeName, StringComparer.OrdinalIgnoreCase))
        {
            ShowOsd(window, reminder.MinutesLeft, options);
        }
    }

    public void PreviewOsd(Window owner, OsdSettings options) => ShowOsd(new WindowInteropHelper(owner).Handle, 5, options);

    public void HideOsd() => OnUiThread(() => _osd?.HideReminder());

    public void Dispose() => OnUiThread(() =>
    {
        _osd?.Close();
        _osd = null;
    });

    private void ShowOsd(IntPtr target, int minutes, OsdSettings options) => OnUiThread(() =>
        (_osd ??= new OsdReminderWindow()).ShowOn(target, Loc.Format("Duration.Minutes", minutes), options));

    private static void OnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
        {
            return;
        }

        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }
}
