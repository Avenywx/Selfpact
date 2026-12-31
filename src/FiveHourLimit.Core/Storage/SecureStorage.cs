// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Security.Cryptography;
using System.Text;

namespace FiveHourLimit.Core.Storage;

/// <summary>Encrypts secrets for the current Windows user with DPAPI, so they cannot be read on another machine.</summary>
public static class SecureStorage
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Selfpact");

    public static string Protect(string plainText)
    {
        var protectedBytes = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(plainText), Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protectedBytes);
    }

    public static string GetMaskedKeyPreview(string protectedText)
    {
        var key = Unprotect(protectedText)?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return "";
        }

        return key.Length > 4 ? "••••••••" + key[^4..] : "••••••••";
    }

    public static string? Unprotect(string protectedText)
    {
        if (string.IsNullOrEmpty(protectedText))
        {
            return null;
        }

        try
        {
            var bytes = ProtectedData.Unprotect(
                Convert.FromBase64String(protectedText), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
