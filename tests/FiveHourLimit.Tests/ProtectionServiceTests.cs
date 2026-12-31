// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Protection;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Tests;

public class ProtectionServiceTests
{
    private sealed class StubAi(AiDecision decision) : IAiReviewService
    {
        public int Calls { get; private set; }

        public Task<AiDecision> ReviewAsync(
            AiSettings settings, string actionDescription, string reason, string language, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(decision);
        }
    }

    private static ProtectionService Create(TempDirectory directory, IAiReviewService ai, out SettingsService settings)
    {
        settings = new SettingsService(directory.File("config.json"));
        return new ProtectionService(settings, new PasswordService(settings), ai);
    }

    [Fact]
    public async Task Approval_GrantsTheMinutesTheModelChose()
    {
        using var directory = new TempDirectory();
        var protection = Create(directory, new StubAi(new AiDecision(true, 12, "ok")), out _);

        var outcome = await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "need", default);

        Assert.True(outcome.Granted);
        Assert.Equal(12, outcome.Minutes);
        Assert.Equal("ok", outcome.Message);
    }

    [Fact]
    public async Task Approval_AboveTheCap_IsClamped()
    {
        using var directory = new TempDirectory();
        var protection = Create(directory, new StubAi(new AiDecision(true, 120, "ok")), out var settings);
        settings.Current.Ai.MaxMinutesPerApproval = 30;

        var outcome = await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "need", default);

        Assert.True(outcome.Granted);
        Assert.Equal(30, outcome.Minutes);
    }

    [Fact]
    public async Task Approval_WithoutMinutes_IsADenial()
    {
        using var directory = new TempDirectory();
        var protection = Create(directory, new StubAi(new AiDecision(true, 0, "hmm")), out _);

        var outcome = await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "need", default);

        Assert.False(outcome.Granted);
    }

    [Theory]
    [InlineData(ProtectionLevel.None)]
    [InlineData(ProtectionLevel.Password)]
    [InlineData(ProtectionLevel.AiReview)]
    public void ResetUsage_InheritsLegacyEditProtectionAndSupportsIndependentSettings(ProtectionLevel level)
    {
        using var directory = new TempDirectory();
        var path = directory.File("config.json");
        File.WriteAllText(path, """{"protection":{"editRules":"Password"}}""");
        var settings = new SettingsService(path);
        Assert.Equal(ProtectionLevel.Password, settings.Current.Protection.Get(ProtectedAction.ResetUsage));

        settings.Current.Protection.Set(ProtectedAction.ResetUsage, level);
        settings.Save();
        var saved = new SettingsService(path).Current.Protection;
        Assert.Equal(level, saved.Get(ProtectedAction.ResetUsage));
        Assert.Equal(ProtectionLevel.Password, saved.Get(ProtectedAction.EditRules));
    }

    [Theory]
    [InlineData(ProtectedAction.ExitApp)]
    [InlineData(ProtectedAction.ResetUsage)]
    public async Task NonDelayActions_IgnoreMinutes(ProtectedAction action)
    {
        using var directory = new TempDirectory();
        var protection = Create(directory, new StubAi(new AiDecision(true, 20, "ok")), out _);

        var outcome = await protection.ReviewWithAiAsync(action, "operation", "need", default);

        Assert.True(outcome.Granted);
        Assert.Equal(0, outcome.Minutes);
    }

    [Fact]
    public async Task ADenial_StartsTheCooldown()
    {
        using var directory = new TempDirectory();
        var ai = new StubAi(new AiDecision(false, 0, "no"));
        var protection = Create(directory, ai, out var settings);
        settings.Current.Ai.CooldownMinutes = 10;

        var first = await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "want", default);
        var second = await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "want", default);

        Assert.False(first.Granted);
        Assert.Equal("no", first.Message);
        Assert.False(second.Granted);
        Assert.Equal(1, ai.Calls);
        Assert.True(protection.GetCooldownRemaining(DateTimeOffset.UtcNow) > TimeSpan.FromMinutes(9));
    }

    [Fact]
    public async Task TheCooldown_EndsAfterTheConfiguredTime()
    {
        using var directory = new TempDirectory();
        var ai = new StubAi(new AiDecision(false, 0, "no"));
        var protection = Create(directory, ai, out var settings);
        settings.Current.Ai.CooldownMinutes = 10;

        await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "want", default);
        settings.Current.LastAiDenialUtc = DateTimeOffset.UtcNow.AddMinutes(-11);

        Assert.Equal(TimeSpan.Zero, protection.GetCooldownRemaining(DateTimeOffset.UtcNow));
        var again = await protection.ReviewWithAiAsync(ProtectedAction.RequestDelay, "extra time", "want", default);

        Assert.False(again.Granted);
        Assert.Equal(2, ai.Calls);
    }
}
