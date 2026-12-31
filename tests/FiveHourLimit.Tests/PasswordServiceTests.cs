// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Protection;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Tests;

public class PasswordServiceTests
{
    private static (PasswordService Passwords, SettingsService Settings) Create(TempDirectory directory)
    {
        var settings = new SettingsService(directory.File("config.json"));
        return (new PasswordService(settings), settings);
    }

    private static string InitializePassword(PasswordService passwords)
    {
        string? initialPassword = null;
        Assert.True(passwords.EnsureInitialized(password =>
        {
            initialPassword = password;
            return true;
        }));
        return Assert.IsType<string>(initialPassword);
    }

    [Fact]
    public void GeneratedPassword_HasTheRequiredFormat()
    {
        var password = PasswordService.Generate();

        Assert.Equal(99, password.Length);
        Assert.StartsWith("sp-", password);
        Assert.True(PasswordService.HasValidFormat(password));
        Assert.NotEqual(password, PasswordService.Generate());
    }

    [Fact]
    public void OnlyTheHashIsStored()
    {
        using var directory = new TempDirectory();
        var (passwords, settings) = Create(directory);

        var password = InitializePassword(passwords);

        Assert.True(passwords.HasPassword);
        Assert.DoesNotContain(password, File.ReadAllText(directory.File("config.json")));
    }

    [Fact]
    public void Verify_AcceptsTheExactPasswordOnly()
    {
        using var directory = new TempDirectory();
        var (passwords, _) = Create(directory);
        var password = InitializePassword(passwords);

        Assert.True(passwords.Verify(password));
        Assert.True(passwords.Verify($"  {password}\r\n"));
        Assert.False(passwords.Verify(password.ToUpperInvariant()));
        Assert.False(passwords.Verify(password[1..]));
        Assert.False(passwords.Verify(""));
        Assert.False(passwords.Verify(null));
    }

    [Fact]
    public void Verify_FailsWhenNoPasswordExists()
    {
        using var directory = new TempDirectory();
        var (passwords, _) = Create(directory);

        Assert.False(passwords.HasPassword);
        Assert.False(passwords.Verify("anything"));
    }

    [Fact]
    public void Regenerate_RequiresTheOldPassword()
    {
        using var directory = new TempDirectory();
        var (passwords, _) = Create(directory);
        var oldPassword = InitializePassword(passwords);

        Assert.False(passwords.Regenerate("wrong", out _));
        Assert.True(passwords.Verify(oldPassword));

        Assert.True(passwords.Regenerate(oldPassword, out var newPassword));
        Assert.NotEqual(oldPassword, newPassword);
        Assert.False(passwords.Verify(oldPassword));
        Assert.True(passwords.Verify(newPassword));
    }

    [Fact]
    public void ExistingPassword_IsNotShownOrReplacedOnRestart()
    {
        using var directory = new TempDirectory();
        var (firstRun, _) = Create(directory);
        var password = InitializePassword(firstRun);
        var (secondRun, _) = Create(directory);
        var prompted = false;

        Assert.True(secondRun.EnsureInitialized(_ =>
        {
            prompted = true;
            return false;
        }));

        Assert.False(prompted);
        Assert.True(secondRun.Verify(password));
    }

    [Fact]
    public void UnconfirmedPassword_IsNotSavedAndCanBeShownAgainOnRestart()
    {
        using var directory = new TempDirectory();
        var (firstRun, _) = Create(directory);

        Assert.False(firstRun.EnsureInitialized(_ => false));
        Assert.False(File.Exists(directory.File("config.json")));

        var (secondRun, settings) = Create(directory);
        var password = InitializePassword(secondRun);

        Assert.True(secondRun.Verify(password));
        Assert.All(Enum.GetValues<ProtectedAction>(), action =>
            Assert.Equal(ProtectionLevel.None, settings.Current.Protection.Get(action)));
    }
}
