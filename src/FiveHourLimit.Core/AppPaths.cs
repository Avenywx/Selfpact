// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core;

public static class AppPaths
{
    private static string? _dataDirectoryOverride;

    /// <summary>Tests point this at a temporary folder so they never touch real user data.</summary>
    public static void OverrideDataDirectory(string? directory) => _dataDirectoryOverride = directory;

    public static string DataDirectory => _dataDirectoryOverride
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.DataFolderName);

    public static string ConfigFile => Path.Combine(DataDirectory, "config.json");
    public static string RulesFile => Path.Combine(DataDirectory, "rules.json");
    public static string UsageDatabaseFile => Path.Combine(DataDirectory, "usage.db");
    public static string LogFile => Path.Combine(DataDirectory, "logs", "app.log");

    public static void EnsureDataDirectory() => Directory.CreateDirectory(DataDirectory);
}
