// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Runtime.CompilerServices;
using FiveHourLimit.Core;

namespace FiveHourLimit.Tests;

internal static class TestSetup
{
    /// <summary>Keeps test log output out of the real user data folder.</summary>
    [ModuleInitializer]
    internal static void Initialize() =>
        AppPaths.OverrideDataDirectory(Path.Combine(Path.GetTempPath(), "fhl-tests"));
}
