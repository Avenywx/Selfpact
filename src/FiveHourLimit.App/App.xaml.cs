// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FiveHourLimit.App.Services;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.App;

public partial class App : Application
{
    private Mutex? _mutex;
    private AppServices? _services;
    private AppController? _controller;

    public static bool IsShuttingDown { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Software rendering avoids loading Direct3D and GPU drivers for a flat utility UI, saving ~60 MB.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        base.OnStartup(e);

        _mutex = new Mutex(true, AppInfo.MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Unhandled error on the UI thread.", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled error.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task error.", args.Exception);
            args.SetObserved();
        };

        try
        {
            _services = new AppServices();
            _controller = new AppController(_services);
            Loc.Instance.SetLanguage(_services.Settings.Current.Language);
            ThemeManager.Apply(_services.Settings.Current.Theme, _services.Settings.Current.Accent);
            _services.Start();

            _services.Tray.OpenRequested += (_, _) => OpenMainWindow();
            _services.Tray.ExitRequested += async (_, _) => await _controller.ExitAsync();

            var startInBackground = e.Args.Any(arg =>
                string.Equals(arg, AutostartService.BackgroundArgument, StringComparison.OrdinalIgnoreCase));

            if (!startInBackground || !_services.Passwords.HasPassword)
            {
                OpenMainWindow(showInitialPassword: true);
            }
            else
            {
                ScheduleMemoryTrim();
            }
        }
        catch (Exception exception)
        {
            Log.Error("Startup failed.", exception);
            MessageBox.Show(
                Loc.Format("Startup.Failed", exception.Message),
                AppInfo.Name,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }

    private void OpenMainWindow(bool showInitialPassword = false)
    {
        if (_services is null || _controller is null)
        {
            return;
        }

        if (MainWindow is MainWindow existing)
        {
            existing.Show();
            existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        var window = new MainWindow(_services, _controller);
        window.Closed += OnMainWindowClosed;
        MainWindow = window;
        window.Show();
        window.Activate();
        if (showInitialPassword)
        {
            window.ShowInitialPassword();
        }
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is MainWindow window)
        {
            window.Closed -= OnMainWindowClosed;
            if (ReferenceEquals(MainWindow, window))
            {
                MainWindow = null;
            }
        }

        if (!IsShuttingDown)
        {
            ScheduleMemoryTrim();
        }
    }

    private void ScheduleMemoryTrim() =>
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, TrimWorkingSet);

    private static void TrimWorkingSet()
    {
        try
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            using var process = Process.GetCurrentProcess();
            EmptyWorkingSet(process.Handle);
        }
        catch (Exception)
        {
            // Trimming is best-effort only.
        }
    }

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr process);

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    public static void ShutdownNow()
    {
        IsShuttingDown = true;
        Current.Shutdown();
    }
}
