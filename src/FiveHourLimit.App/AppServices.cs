// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.IO;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Execution;
using FiveHourLimit.Core.Protection;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;
using FiveHourLimit.App.Services;

namespace FiveHourLimit.App;

/// <summary>Builds the application's services once and owns their lifetime.</summary>
public sealed class AppServices : IDisposable
{
    public AppServices()
    {
        AppPaths.EnsureDataDirectory();

        Settings = new SettingsService();
        Passwords = new PasswordService(Settings);
        Protection = new ProtectionService(Settings, Passwords, new AiReviewService());
        Engine = new RuleEngine(Registry);
        Database = new UsageDatabase(AppPaths.UsageDatabaseFile);
        Store = new LimitStore(Database);
        Store.Load();
        Tray = new TrayIcon();
        Notifier = new Notifier(Tray, Settings);
        Monitor = new UsageMonitor(Store, Database, Engine, new ProcessTerminator(), Notifier);
    }

    public SettingsService Settings { get; }

    public PasswordService Passwords { get; }

    public ProtectionService Protection { get; }

    public AiConnectionTester AiConnection { get; } = new();

    public RuleTypeRegistry Registry { get; } = new();

    public RuleEngine Engine { get; }

    public UsageDatabase Database { get; }

    public LimitStore Store { get; }

    public UsageMonitor Monitor { get; }

    public AutostartService Autostart { get; } = new();

    public TrayIcon Tray { get; }

    public Notifier Notifier { get; }

    public void Start()
    {
        Monitor.LoadUsage(DateTimeOffset.Now);
        Monitor.Start();

        if (Settings.Current.AutoStart)
        {
            try
            {
                Autostart.EnsureEnabled();
            }
            catch (Exception exception)
            {
                Log.Error("Could not ensure the autostart task.", exception);
            }
        }
    }

    /// <summary>Deletes every rule, record and setting, then starts over with defaults.</summary>
    public void ResetAllData()
    {
        Monitor.Stop();
        Monitor.ClearUsage();
        Notifier.HideOsd();

        foreach (var file in new[] { AppPaths.ConfigFile, AppPaths.RulesFile, AppPaths.UsageDatabaseFile })
        {
            foreach (var path in new[] { file, file + "-wal", file + "-shm" })
            {
                File.Delete(path);
            }
        }

        Database.EnsureSchema();
        var language = Settings.Current.Language;
        var theme = Settings.Current.Theme;
        var accent = Settings.Current.Accent;
        Settings.Replace(new Core.Models.AppSettings { Language = language, Theme = theme, Accent = accent });
        Store.Load();

        if (Settings.Current.AutoStart)
        {
            try
            {
                Autostart.EnsureEnabled();
            }
            catch (Exception exception)
            {
                Log.Error("Could not ensure the autostart task after reset.", exception);
            }
        }

        Monitor.Start();
    }

    /// <summary>Stops enforcement, removes autostart, deletes local data, and schedules exe self-deletion.</summary>
    public void UninstallAndDeleteData()
    {
        Monitor.Stop();
        Monitor.ClearUsage();
        Notifier.HideOsd();

        try
        {
            Autostart.Disable();
        }
        catch (Exception exception)
        {
            Log.Warn($"Could not remove the autostart task during uninstall: {exception.Message}");
        }

        var dataDirectory = AppPaths.DataDirectory;
        UninstallService.TryDeleteDataDirectory(dataDirectory);
        UninstallService.ScheduleCleanupAfterExit(Environment.ProcessPath, dataDirectory);
    }

    public void Dispose()
    {
        Monitor.Dispose();
        Notifier.Dispose();
        Tray.Dispose();
    }
}
