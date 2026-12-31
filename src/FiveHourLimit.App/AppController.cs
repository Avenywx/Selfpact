// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using FiveHourLimit.App.ViewModels;
using FiveHourLimit.App.Views;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Protection;
using FiveHourLimit.Core.Tracking;

namespace FiveHourLimit.App;

/// <summary>
/// The operations that change what the application enforces. Each one first passes the protection gate
/// configured for it in settings.
/// </summary>
public sealed class AppController
{
    private readonly AppServices _services;

    public AppController(AppServices services) => _services = services;

    public async Task<bool> SaveRuleAsync(Rule rule, bool isNew)
    {
        var description = Loc.Format(isNew ? "Ai.AddRule" : "Ai.EditRule", Describe(rule));
        if (!await AuthorizeAsync(ProtectedAction.EditRules, description, asksForMinutes: false))
        {
            return false;
        }

        if (isNew)
        {
            _services.Store.AddRule(rule);
        }
        else
        {
            _services.Store.UpdateRule(rule);
        }

        Refresh();
        return true;
    }

    public async Task<bool> DeleteRuleAsync(Rule rule)
    {
        if (!MessageWindow.Confirm(MainWindow, Loc.Get("Delete.Title"), Loc.Format("Delete.Message", Describe(rule)), Loc.Get("Common.Delete"), danger: true))
        {
            return false;
        }

        if (!await AuthorizeAsync(ProtectedAction.EditRules, Loc.Format("Ai.DeleteRule", Describe(rule)), asksForMinutes: false))
        {
            return false;
        }

        _services.Store.DeleteRule(rule.Id);
        Refresh();
        return true;
    }

    public async Task<bool> ResetUsageAsync(Rule rule)
    {
        if (!await AuthorizeAsync(ProtectedAction.ResetUsage, Loc.Format("Ai.ResetUsage", Describe(rule)), asksForMinutes: false))
        {
            return false;
        }

        _services.Store.ResetUsage(rule.Id, DateTimeOffset.Now);
        Refresh();
        return true;
    }

    public async Task<bool> TogglePauseAsync(Rule rule)
    {
        var paused = _services.Store.IsPaused(rule.Id);
        if (paused)
        {
            _services.Store.Resume(rule.Id, DateTimeOffset.Now);
            Refresh();
            return true;
        }

        var apps = string.Join(", ", rule.Apps);
        var description = Loc.Format("Ai.Pause", apps);
        if (!await AuthorizeAsync(ProtectedAction.TogglePause, description, asksForMinutes: false))
        {
            return false;
        }

        _services.Store.Pause(rule.Id, DateTimeOffset.Now);
        Refresh();
        return true;
    }

    public async Task<bool> RequestDelayAsync(Rule rule)
    {
        var app = rule.Apps.Count == 1 ? rule.Apps[0] : AppPickerWindow.Pick(MainWindow, rule.Apps);
        if (app is null)
        {
            return false;
        }

        var description = Loc.Format("Ai.Delay", app, Describe(rule));
        var outcome = await AskAsync(ProtectedAction.RequestDelay, description, asksForMinutes: true);
        if (!outcome.Granted)
        {
            return false;
        }

        _services.Store.GrantDelay(app, DateTimeOffset.Now, TimeSpan.FromMinutes(outcome.Minutes));
        Refresh();

        var message = Loc.Format("Delay.Granted", AppDisplay.GetDisplayName(app), outcome.Minutes);
        if (!string.IsNullOrWhiteSpace(outcome.Message))
        {
            message += Environment.NewLine + Environment.NewLine + outcome.Message;
        }

        MessageWindow.Show(MainWindow, Loc.Get("Delay.GrantedTitle"), message);
        return true;
    }

    public async Task<bool> ExitAsync()
    {
        if (!await AuthorizeAsync(ProtectedAction.ExitApp, Loc.Get("Ai.Exit"), asksForMinutes: false))
        {
            return false;
        }

        App.ShutdownNow();
        return true;
    }

    public async Task<bool> SaveProtectionAsync(ProtectionSettings proposed)
    {
        if (!await AuthorizeAsync(ProtectedAction.EditProtection, Loc.Get("Ai.EditProtection"), asksForMinutes: false))
        {
            return false;
        }

        var needsPassword = Enum.GetValues<ProtectedAction>().Any(action => proposed.Get(action) == ProtectionLevel.Password);
        if (needsPassword && !EnsurePassword())
        {
            return false;
        }

        _services.Settings.Current.Protection = proposed;
        _services.Settings.Save();

        MessageWindow.Show(MainWindow, Loc.Get("Protection.SavedTitle"), Loc.Get("Protection.Saved"));
        return true;
    }

    public async Task<bool> RegeneratePasswordAsync()
    {
        var dialog = new ProtectionDialog(new ProtectionDialogViewModel(
            _services.Protection, ProtectedAction.EditProtection, Loc.Get("Password.RegeneratePrompt"), asksForMinutes: false, passwordOnly: true))
        {
            Owner = MainWindow
        };

        if (dialog.ShowDialog() != true || dialog.EnteredPassword is null)
        {
            return false;
        }

        if (!_services.Passwords.Regenerate(dialog.EnteredPassword, out var newPassword))
        {
            return false;
        }

        PasswordRevealWindow.Show(MainWindow, newPassword);
        return true;
    }

    public Task<bool> ResetAllDataAsync()
    {
        if (!MessageWindow.Confirm(MainWindow, Loc.Get("Reset.Title"), Loc.Get("Reset.Message"), Loc.Get("Reset.Confirm"), danger: true))
        {
            return Task.FromResult(false);
        }

        _services.ResetAllData();
        return Task.FromResult(true);
    }

    public Task<bool> UninstallAsync()
    {
        if (!MessageWindow.Confirm(MainWindow, Loc.Get("Uninstall.Title"), Loc.Get("Uninstall.Message"), Loc.Get("Uninstall.Confirm"), danger: true))
        {
            return Task.FromResult(false);
        }

        _services.UninstallAndDeleteData();
        App.ShutdownNow();
        return Task.FromResult(true);
    }

    public bool EnsurePassword() =>
        _services.Passwords.EnsureInitialized(password => PasswordRevealWindow.Show(MainWindow, password));

    private async Task<bool> AuthorizeAsync(ProtectedAction action, string description, bool asksForMinutes) =>
        (await AskAsync(action, description, asksForMinutes)).Granted;

    private Task<ProtectionOutcome> AskAsync(ProtectedAction action, string description, bool asksForMinutes)
    {
        if (_services.Protection.GetLevel(action) == ProtectionLevel.None && !asksForMinutes)
        {
            return Task.FromResult(ProtectionOutcome.Allow());
        }

        var owner = MainWindow;
        var dialog = new ProtectionDialog(new ProtectionDialogViewModel(_services.Protection, action, description, asksForMinutes))
        {
            Owner = owner,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner
        };
        dialog.ShowDialog();
        return Task.FromResult(dialog.Outcome ?? ProtectionOutcome.Deny());
    }

    /// <summary>Evaluates the rules right away so the window reflects a change without waiting for the next tick.</summary>
    private void Refresh() => _services.Monitor.Tick();

    private string Describe(Rule rule)
    {
        var type = _services.Registry.Get(rule.TypeId);
        return $"{string.Join(", ", rule.Apps)} ({Loc.Get("RuleType." + rule.TypeId)}: {type.FormatParameters(rule.Parameters)})";
    }

    private static Window? MainWindow => Application.Current?.MainWindow;
}
