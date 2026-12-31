// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core;

/// <summary>Identity of the application. Renaming the product means changing these constants only.</summary>
public static class AppInfo
{
    public const string Name = "Selfpact";
    public const string ExeName = "Selfpact.exe";
    public const string DataFolderName = "Selfpact";
    public const string ScheduledTaskName = "Selfpact";
    public const string MutexName = @"Global\Selfpact.SingleInstance";
    public const string Version = "1.0.0";
    public const string LicenseIdentifier = "GPL-3.0-only";

    /// <summary>Public source repository URL.</summary>
    public const string RepositoryUrl = "https://github.com/Avenywx/Selfpact";
}
