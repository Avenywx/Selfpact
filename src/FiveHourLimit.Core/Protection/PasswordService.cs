// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Security.Cryptography;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Core.Protection;

/// <summary>The single password that guards every operation set to "password".</summary>
public sealed class PasswordService
{
    public const string Prefix = "sp-";
    public const int RandomLength = 96;

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    private readonly SettingsService _settings;

    public PasswordService(SettingsService settings) => _settings = settings;

    public bool HasPassword => _settings.Current.Password is not null;

    public bool EnsureInitialized(Func<string, bool> confirmSaved)
    {
        if (HasPassword)
        {
            return true;
        }

        var password = Generate();
        if (!confirmSaved(password))
        {
            return false;
        }

        _settings.Current.Password = PasswordHasher.Create(password);
        _settings.Save();
        return true;
    }

    public bool Verify(string? input)
    {
        var record = _settings.Current.Password;
        var trimmed = input?.Trim();
        return record is not null && !string.IsNullOrEmpty(trimmed) && PasswordHasher.Verify(trimmed, record);
    }

    public bool Regenerate(string oldPassword, out string newPassword)
    {
        newPassword = "";
        if (!Verify(oldPassword))
        {
            return false;
        }

        newPassword = Generate();
        _settings.Current.Password = PasswordHasher.Create(newPassword);
        _settings.Save();
        return true;
    }

    public static string Generate() => Prefix + RandomNumberGenerator.GetString(Alphabet, RandomLength);

    public static bool HasValidFormat(string password) =>
        password.Length == Prefix.Length + RandomLength
        && password.StartsWith(Prefix, StringComparison.Ordinal)
        && password.AsSpan(Prefix.Length).ToArray().All(Alphabet.Contains);
}
