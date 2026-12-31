// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace FiveHourLimit.Core.Localization;

/// <summary>
/// Looks up UI text in the string resource files. Bindings go through the indexer so that switching the
/// language at runtime refreshes every bound text.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private static readonly ResourceManager Resources = new(
        "FiveHourLimit.Core.Resources.Strings",
        typeof(Loc).Assembly);

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Get(key);

    public static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string Format(string key, params object?[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), arguments);

    public void SetLanguage(string cultureName)
    {
        var culture = string.IsNullOrWhiteSpace(cultureName) ? CultureInfo.InvariantCulture : new CultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    public static string FormatMinutes(int totalMinutes)
    {
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        if (hours == 0)
        {
            return Format("Duration.Minutes", minutes);
        }

        return minutes == 0 ? Format("Duration.Hours", hours) : Format("Duration.HoursMinutes", hours, minutes);
    }

    public static string FormatTimeOfDay(int minuteOfDay) =>
        string.Format(CultureInfo.CurrentCulture, "{0:00}:{1:00}", minuteOfDay / 60, minuteOfDay % 60);

    /// <summary>Clock-style duration, e.g. 1:05:09 or 12:30.</summary>
    public static string FormatClock(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        var totalSeconds = (long)Math.Ceiling(duration.TotalSeconds);
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;
        return hours > 0
            ? string.Format(CultureInfo.CurrentCulture, "{0}:{1:00}:{2:00}", hours, minutes, seconds)
            : string.Format(CultureInfo.CurrentCulture, "{0:00}:{1:00}", minutes, seconds);
    }
}
