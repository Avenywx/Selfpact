// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Protection;

namespace FiveHourLimit.Core.Models;

public sealed class AppSettings
{
    /// <summary>UI language: "en" or "zh-CN".</summary>
    public string Language { get; set; } = "en";

    /// <summary>"system", "light" or "dark".</summary>
    public string Theme { get; set; } = "system";

    public string Accent { get; set; } = "teal";

    public List<int> DefaultReminderMinutes { get; set; } = [5, 1];

    public OsdSettings Osd { get; set; } = new();

    public bool AutoStart { get; set; } = true;

    public ProtectionSettings Protection { get; set; } = new();

    public AiSettings Ai { get; set; } = new();

    public PasswordRecord? Password { get; set; }

    /// <summary>When the AI reviewer last said no; drives the cooldown.</summary>
    public DateTimeOffset? LastAiDenialUtc { get; set; }
}

public sealed record OsdSettings
{
    public const int MinFontSize = 12;
    public const int MaxFontSize = 96;

    public bool Enabled { get; init; }
    public int FontSize { get; init; } = 32;
    public int XPercent { get; init; } = 95;
    public int YPercent { get; init; } = 5;
    public bool RelativeToWindow { get; init; }
}

public sealed class ProtectionSettings
{
    public ProtectionLevel RequestDelay { get; set; } = ProtectionLevel.None;
    public ProtectionLevel TogglePause { get; set; } = ProtectionLevel.None;
    public ProtectionLevel EditRules { get; set; } = ProtectionLevel.None;
    public ProtectionLevel ExitApp { get; set; } = ProtectionLevel.None;
    public ProtectionLevel EditProtection { get; set; } = ProtectionLevel.None;
    public ProtectionLevel? ResetUsage { get; set; }

    public ProtectionLevel Get(ProtectedAction action) => action switch
    {
        ProtectedAction.RequestDelay => RequestDelay,
        ProtectedAction.TogglePause => TogglePause,
        ProtectedAction.EditRules => EditRules,
        ProtectedAction.ResetUsage => ResetUsage ?? EditRules,
        ProtectedAction.ExitApp => ExitApp,
        ProtectedAction.EditProtection => EditProtection,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public void Set(ProtectedAction action, ProtectionLevel level)
    {
        switch (action)
        {
            case ProtectedAction.RequestDelay: RequestDelay = level; break;
            case ProtectedAction.TogglePause: TogglePause = level; break;
            case ProtectedAction.EditRules: EditRules = level; break;
            case ProtectedAction.ResetUsage: ResetUsage = level; break;
            case ProtectedAction.ExitApp: ExitApp = level; break;
            case ProtectedAction.EditProtection: EditProtection = level; break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }
}

public sealed class AiSettings
{
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";

    /// <summary>API key encrypted with DPAPI for the current Windows user, base64-encoded.</summary>
    public string EncryptedApiKey { get; set; } = "";

    /// <summary>The user's own goal, appended to the built-in system prompt.</summary>
    public string Goal { get; set; } = "";

    public int CooldownMinutes { get; set; } = 10;
    public int MaxMinutesPerApproval { get; set; } = 30;
}

public sealed class PasswordRecord
{
    public string Salt { get; set; } = "";
    public string Hash { get; set; } = "";
    public int Iterations { get; set; }
}
