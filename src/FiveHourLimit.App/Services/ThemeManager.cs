// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace FiveHourLimit.App.Services;

public static class ThemeManager
{
    private const int ThemeDictionaryIndex = 1;

    public sealed record AccentPalette(string Code, Color Swatch, Color Light, Color Dark);

    public static IReadOnlyList<AccentPalette> Accents { get; } =
    [
        new("teal",   Rgb(0x008575), Rgb(0x0E6B5A), Rgb(0x45B89F)),
        new("blue",   Rgb(0x0078D4), Rgb(0x0065B5), Rgb(0x69B6FF)),
        new("purple", Rgb(0x744DA9), Rgb(0x6B45A6), Rgb(0xC2A3F0)),
        new("pink",   Rgb(0xE3008C), Rgb(0xA50B63), Rgb(0xF88CC9)),
        new("red",    Rgb(0xD13438), Rgb(0xB12C31), Rgb(0xFF8790)),
        new("orange", Rgb(0xFF8C00), Rgb(0xA84400), Rgb(0xFFAD68)),
        new("gold",   Rgb(0xFFB900), Rgb(0x805B00), Rgb(0xF7CD5E)),
        new("green",  Rgb(0x107C10), Rgb(0x227321), Rgb(0x82CE76))
    ];

    public static string Current { get; private set; } = "system";

    public static void Apply(string theme, string accentCode)
    {
        Current = theme;
        var dark = theme == "dark" || (theme != "light" && IsSystemDark());
        var palette = Accents.FirstOrDefault(accent => accent.Code == accentCode) ?? Accents[0];
        var accentColor = dark ? palette.Dark : palette.Light;
        var resolved = dark ? "Dark" : "Light";
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var assembly = typeof(ThemeManager).Assembly.GetName().Name;
        var colors = new ResourceDictionary { Source = new Uri($"/{assembly};component/Themes/{resolved}.xaml", UriKind.Relative) };
        var surfaceColor = ((SolidColorBrush)colors["SurfaceBrush"]).Color;
        colors["AccentBrush"] = new SolidColorBrush(accentColor);
        colors["AccentSoftBrush"] = new SolidColorBrush(Blend(surfaceColor, accentColor));
        if (dictionaries.Count > ThemeDictionaryIndex)
        {
            dictionaries[ThemeDictionaryIndex] = colors;
        }
        else
        {
            dictionaries.Add(colors);
        }
    }

    private static Color Rgb(int hex) => Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    private static Color Blend(Color surface, Color accent) => Color.FromRgb(
        (byte)((4 * surface.R + accent.R) / 5),
        (byte)((4 * surface.G + accent.G) / 5),
        (byte)((4 * surface.B + accent.B) / 5));

    private static bool IsSystemDark() =>
        Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme",
            1) is 0;
}
