// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Core.Protection;

public enum ProtectedAction
{
    RequestDelay,
    TogglePause,
    EditRules,
    ExitApp,
    EditProtection,
    ResetUsage
}

public enum ProtectionLevel
{
    None,
    Password,
    AiReview
}

public sealed record ProtectionOutcome(bool Granted, int Minutes, string? Message)
{
    public static ProtectionOutcome Allow(int minutes = 0, string? message = null) => new(true, minutes, message);

    public static ProtectionOutcome Deny(string? message = null) => new(false, 0, message);
}

/// <summary>
/// Decides what a protected operation has to pass: nothing, the password, or an AI review. It never shows UI;
/// the caller collects the password or the reason and comes back.
/// </summary>
public sealed class ProtectionService
{
    private readonly SettingsService _settings;
    private readonly PasswordService _passwords;
    private readonly IAiReviewService _ai;

    public ProtectionService(SettingsService settings, PasswordService passwords, IAiReviewService ai)
    {
        _settings = settings;
        _passwords = passwords;
        _ai = ai;
    }

    public ProtectionLevel GetLevel(ProtectedAction action) => _settings.Current.Protection.Get(action);

    public int MaxDelayMinutes => Math.Max(1, _settings.Current.Ai.MaxMinutesPerApproval);

    public bool VerifyPassword(string? input) => _passwords.Verify(input);

    public TimeSpan GetCooldownRemaining(DateTimeOffset now)
    {
        var deniedAt = _settings.Current.LastAiDenialUtc;
        if (deniedAt is null)
        {
            return TimeSpan.Zero;
        }

        var remaining = deniedAt.Value.AddMinutes(Math.Max(0, _settings.Current.Ai.CooldownMinutes)) - now;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public Task<ProtectionOutcome> ReviewWithAiAsync(
        ProtectedAction action,
        string description,
        string reason,
        CancellationToken cancellationToken)
    {
        var cooldown = GetCooldownRemaining(DateTimeOffset.UtcNow);
        if (cooldown > TimeSpan.Zero)
        {
            return Task.FromResult(ProtectionOutcome.Deny(
                Loc.Format("Protection.Cooldown", Loc.FormatClock(cooldown))));
        }

        return ReviewCoreAsync(action, description, reason, cancellationToken);
    }

    private async Task<ProtectionOutcome> ReviewCoreAsync(
        ProtectedAction action,
        string description,
        string reason,
        CancellationToken cancellationToken)
    {
        var language = _settings.Current.Language == "zh-CN" ? "Simplified Chinese" : "English";
        var decision = await _ai.ReviewAsync(_settings.Current.Ai, description, reason, language, cancellationToken);

        var minutes = 0;
        if (decision.Approved && action == ProtectedAction.RequestDelay)
        {
            minutes = Math.Min(decision.Minutes, MaxDelayMinutes);
            if (minutes < 1)
            {
                decision = AiDecision.Denied(decision.Message);
            }
        }

        if (!decision.Approved)
        {
            _settings.Current.LastAiDenialUtc = DateTimeOffset.UtcNow;
            _settings.Save();
            var message = string.IsNullOrWhiteSpace(decision.Message) ? Loc.Get("Protection.Denied") : decision.Message;
            return ProtectionOutcome.Deny(message);
        }

        return ProtectionOutcome.Allow(minutes, decision.Message);
    }
}
