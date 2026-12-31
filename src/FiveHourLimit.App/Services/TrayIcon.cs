// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Drawing;
using System.Windows.Forms;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;

namespace FiveHourLimit.App.Services;

/// <summary>The always-present tray icon and its menu.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _exitItem;

    public TrayIcon()
    {
        _openItem = new ToolStripMenuItem(Loc.Get("Tray.Open"));
        _openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _exitItem = new ToolStripMenuItem(Loc.Get("Tray.Exit"));
        _exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_openItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _icon = new NotifyIcon
        {
            Text = AppInfo.Name,
            Icon = LoadIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public void ShowBalloon(string title, string message) =>
        _icon.ShowBalloonTip(5000, title, message, ToolTipIcon.Info);

    public void RefreshTexts()
    {
        _openItem.Text = Loc.Get("Tray.Open");
        _exitItem.Text = Loc.Get("Tray.Exit");
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }

    private static Icon LoadIcon()
    {
        var path = Environment.ProcessPath;
        if (path is null)
        {
            return SystemIcons.Application;
        }

        try
        {
            return Icon.ExtractAssociatedIcon(path) ?? SystemIcons.Application;
        }
        catch (Exception)
        {
            return SystemIcons.Application;
        }
    }
}
