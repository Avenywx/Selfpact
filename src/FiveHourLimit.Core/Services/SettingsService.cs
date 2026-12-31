// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Core.Services;

public sealed class SettingsService
{
    private readonly JsonFileStore<AppSettings> _store;
    private readonly Lock _gate = new();

    public SettingsService(string? path = null)
    {
        _store = new JsonFileStore<AppSettings>(path ?? AppPaths.ConfigFile);
        Current = _store.Load();
    }

    public AppSettings Current { get; private set; }

    public event EventHandler? Changed;

    public void Save()
    {
        lock (_gate)
        {
            _store.Save(Current);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Replace(AppSettings settings)
    {
        Current = settings;
        Save();
    }
}
