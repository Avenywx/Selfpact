// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FiveHourLimit.Core;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Protection;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.App.ViewModels;

public sealed partial class ProtectionRowViewModel : ObservableObject
{
    private static readonly Choice[] LevelChoices =
    [
        new("None", ProtectionLevel.None, () => Loc.Get("Level.None")),
        new("Password", ProtectionLevel.Password, () => Loc.Get("Level.Password")),
        new("AiReview", ProtectionLevel.AiReview, () => Loc.Get("Level.AiReview"))
    ];

    private Choice _choice;

    public ProtectionRowViewModel(ProtectedAction action, ProtectionLevel level)
    {
        Action = action;
        _choice = LevelChoices.First(choice => (ProtectionLevel)choice.Value == level);
    }

    public ProtectedAction Action { get; }

    public string Name => Loc.Get("Action." + Action);

    public IReadOnlyList<Choice> Levels => LevelChoices;

    public Choice Level
    {
        get => _choice;
        set
        {
            if (value != _choice && SetProperty(ref _choice, value))
            {
                LevelChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? LevelChanged;
}

public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly AppServices _services;
    private readonly AppController _controller;

    /// <summary>True while <see cref="Reload"/> assigns properties, so their change handlers stay quiet.</summary>
    private bool _loading;

    public void Dispose()
    {
        foreach (var row in ProtectionRows)
        {
            row.LevelChanged -= OnProtectionRowChanged;
        }
    }

    public SettingsViewModel(AppServices services, AppController controller)
    {
        _services = services;
        _controller = controller;

        Languages = [new Choice("en", "en", () => "English"), new Choice("zh-CN", "zh-CN", () => "简体中文")];
        Themes =
        [
            new Choice("system", "system", () => Loc.Get("Theme.system")),
            new Choice("light", "light", () => Loc.Get("Theme.light")),
            new Choice("dark", "dark", () => Loc.Get("Theme.dark"))
        ];
        Accents = Services.ThemeManager.Accents.Select(palette => new Choice(palette.Code, new SolidColorBrush(palette.Swatch),
            () => Loc.Get("Accent." + palette.Code))).ToList();

        Reload();
    }

    public IReadOnlyList<Choice> Languages { get; }

    public IReadOnlyList<Choice> Themes { get; }

    public IReadOnlyList<Choice> Accents { get; }

    [ObservableProperty]
    private Choice _language = null!;

    [ObservableProperty]
    private Choice _theme = null!;

    [ObservableProperty]
    private Choice _accent = null!;

    [ObservableProperty]
    private string _defaultRemindersText = "";

    [ObservableProperty]
    private string _reminderMessage = "";

    [ObservableProperty]
    private bool _osdEnabled;

    [ObservableProperty]
    private bool _osdRelativeToWindow;

    [ObservableProperty]
    private string _osdFontSize = "";

    [ObservableProperty]
    private string _osdX = "";

    [ObservableProperty]
    private string _osdY = "";

    public ObservableCollection<ProtectionRowViewModel> ProtectionRows { get; } = [];

    [ObservableProperty]
    private bool _hasPassword;

    [ObservableProperty]
    private string _passwordStatus = "";

    [ObservableProperty]
    private bool _showsProtectionWarning;

    [ObservableProperty]
    private string _protectionMessage = "";

    [ObservableProperty]
    private string _aiBaseUrl = "";

    [ObservableProperty]
    private string _aiModel = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ApiKeyPlaceholder))]
    private string _apiKey = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ApiKeyPlaceholder))]
    private string _storedKeyPreview = "";

    public string ApiKeyPlaceholder => ApiKey.Length == 0 ? StoredKeyPreview : "";

    [ObservableProperty]
    private bool _hasStoredKey;

    [ObservableProperty]
    private string _aiGoal = "";

    [ObservableProperty]
    private string _aiCooldownText = "";

    [ObservableProperty]
    private string _aiMaxText = "";

    [ObservableProperty]
    private string _aiMessage = "";

    [ObservableProperty]
    private bool _autoStart;

    [ObservableProperty]
    private string _otherMessage = "";

    public string VersionText => Loc.Format("About.Version", AppInfo.Version);

    public string CopyrightText => Loc.Get("About.Copyright");

    public string LicenseText => Loc.Format("About.License", AppInfo.LicenseIdentifier);

    public string NoWarrantyText => Loc.Get("About.NoWarranty");

    public bool HasRepository => TryGetRepositoryUri(out _);

    public string RepositoryUrl => AppInfo.RepositoryUrl;

    public string RepositoryText => HasRepository
        ? Loc.Format("About.Repository", AppInfo.RepositoryUrl)
        : Loc.Get("About.NoRepository");

    public string ThirdPartyNotices { get; } = LoadThirdPartyNotices();

    /// <summary>Reads every setting back from the store, discarding unsaved edits.</summary>
    public void Reload()
    {
        var settings = _services.Settings.Current;

        _loading = true;
        try
        {
            Language = Languages.FirstOrDefault(choice => choice.Code == settings.Language) ?? Languages[0];
            Theme = Themes.FirstOrDefault(choice => choice.Code == settings.Theme) ?? Themes[0];
            Accent = Accents.FirstOrDefault(choice => choice.Code == settings.Accent) ?? Accents[0];
            AutoStart = settings.AutoStart;
        }
        finally
        {
            _loading = false;
        }

        DefaultRemindersText = string.Join(", ", settings.DefaultReminderMinutes);
        OsdEnabled = settings.Osd.Enabled;
        OsdRelativeToWindow = settings.Osd.RelativeToWindow;
        OsdFontSize = settings.Osd.FontSize.ToString(CultureInfo.CurrentCulture);
        OsdX = settings.Osd.XPercent.ToString(CultureInfo.CurrentCulture);
        OsdY = settings.Osd.YPercent.ToString(CultureInfo.CurrentCulture);

        foreach (var row in ProtectionRows)
        {
            row.LevelChanged -= OnProtectionRowChanged;
        }

        ProtectionRows.Clear();
        foreach (var action in Enum.GetValues<ProtectedAction>().OrderBy(action => action == ProtectedAction.EditProtection))
        {
            var row = new ProtectionRowViewModel(action, settings.Protection.Get(action));
            row.LevelChanged += OnProtectionRowChanged;
            ProtectionRows.Add(row);
        }

        HasPassword = _services.Passwords.HasPassword;
        PasswordStatus = Loc.Get(HasPassword ? "Protection.PasswordSet" : "Protection.PasswordNotSet");
        UpdateProtectionWarning();

        AiBaseUrl = settings.Ai.BaseUrl;
        AiModel = settings.Ai.Model;
        ApiKey = "";
        RefreshSavedKey(settings.Ai.EncryptedApiKey);
        AiGoal = settings.Ai.Goal;
        AiCooldownText = settings.Ai.CooldownMinutes.ToString(CultureInfo.CurrentCulture);
        AiMaxText = settings.Ai.MaxMinutesPerApproval.ToString(CultureInfo.CurrentCulture);
        AiMessage = "";
    }

    [RelayCommand]
    private void SaveReminders()
    {
        var minutes = new List<int>();
        foreach (var part in DefaultRemindersText.Split([',', '，', ';', '；', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var value)
                || value is < 1 or > 24 * 60)
            {
                ReminderMessage = Loc.Get("Settings.BadReminders");
                return;
            }

            minutes.Add(value);
        }

        if (!TryReadOsd(out var osd))
        {
            return;
        }

        _services.Settings.Current.DefaultReminderMinutes = minutes.Distinct().OrderByDescending(value => value).ToList();
        _services.Settings.Current.Osd = osd;
        _services.Settings.Save();
        if (!osd.Enabled)
        {
            _services.Notifier.HideOsd();
        }

        DefaultRemindersText = string.Join(", ", _services.Settings.Current.DefaultReminderMinutes);
        ReminderMessage = Loc.Get("Common.Saved");
    }

    [RelayCommand]
    private void PreviewOsd()
    {
        if (TryReadOsd(out var settings) && Application.Current.MainWindow is { } window)
        {
            ReminderMessage = "";
            _services.Notifier.PreviewOsd(window, settings);
        }
    }

    private bool TryReadOsd(out OsdSettings settings)
    {
        if (int.TryParse(OsdFontSize, out var fontSize) && fontSize is >= OsdSettings.MinFontSize and <= OsdSettings.MaxFontSize
            && int.TryParse(OsdX, out var x) && x is >= 0 and <= 100
            && int.TryParse(OsdY, out var y) && y is >= 0 and <= 100)
        {
            settings = new OsdSettings
            {
                Enabled = OsdEnabled, FontSize = fontSize, XPercent = x, YPercent = y, RelativeToWindow = OsdRelativeToWindow
            };
            return true;
        }

        settings = _services.Settings.Current.Osd;
        ReminderMessage = Loc.Format("Settings.OsdInvalid", OsdSettings.MinFontSize, OsdSettings.MaxFontSize);
        return false;
    }

    [RelayCommand]
    private async Task SaveProtectionAsync()
    {
        var proposed = new ProtectionSettings();
        foreach (var row in ProtectionRows)
        {
            proposed.Set(row.Action, (ProtectionLevel)row.Level.Value);
        }

        await _controller.SaveProtectionAsync(proposed);
        Reload();
    }

    [RelayCommand]
    private async Task RegeneratePasswordAsync()
    {
        await _controller.RegeneratePasswordAsync();
        Reload();
    }

    [RelayCommand]
    private async Task TestAiConnectionAsync()
    {
        AiMessage = Loc.Get("Ai.Test.Checking");
        AiMessage = await _services.AiConnection.TestAsync(AiBaseUrl, AiModel, ApiKey, _services.Settings.Current.Ai);
    }

    partial void OnAiBaseUrlChanged(string value) => AiMessage = "";

    partial void OnAiModelChanged(string value) => AiMessage = "";

    partial void OnApiKeyChanged(string value) => AiMessage = "";

    [RelayCommand]
    private void SaveAi()
    {
        if (!int.TryParse(AiCooldownText.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var cooldown)
            || cooldown is < 0 or > 24 * 60
            || !int.TryParse(AiMaxText.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var maximum)
            || maximum is < 1 or > 24 * 60)
        {
            AiMessage = Loc.Get("Settings.BadAiNumbers");
            return;
        }

        var ai = _services.Settings.Current.Ai;
        var baseUrl = AiBaseUrl.Trim();
        var key = ApiKey.Trim();
        if (key.Length == 0 && !string.IsNullOrEmpty(ai.EncryptedApiKey) && !AiConnectionTester.HasSameEndpoint(ai.BaseUrl, baseUrl))
        {
            AiMessage = Loc.Get("Ai.Test.KeyForNewAddress");
            return;
        }

        var encryptedKey = key.Length == 0 ? ai.EncryptedApiKey : SecureStorage.Protect(key);
        ai.BaseUrl = baseUrl;
        ai.Model = AiModel.Trim();
        ai.Goal = AiGoal.Trim();
        ai.CooldownMinutes = cooldown;
        ai.MaxMinutesPerApproval = maximum;
        ai.EncryptedApiKey = encryptedKey;

        _services.Settings.Save();
        ApiKey = "";
        RefreshSavedKey(ai.EncryptedApiKey);
        AiMessage = Loc.Get("Common.Saved");
    }

    private void RefreshSavedKey(string encryptedKey)
    {
        HasStoredKey = !string.IsNullOrEmpty(encryptedKey);
        StoredKeyPreview = SecureStorage.GetMaskedKeyPreview(encryptedKey);
    }

    [RelayCommand]
    private async Task ResetDataAsync()
    {
        if (await _controller.ResetAllDataAsync())
        {
            Reload();
        }
    }

    [RelayCommand]
    private Task UninstallAsync() => _controller.UninstallAsync();

    [RelayCommand]
    private void OpenRepository()
    {
        if (!TryGetRepositoryUri(out var uri))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception)
        {
            Log.Warn($"Could not open repository URL: {exception.Message}");
        }
    }

    private static bool TryGetRepositoryUri(out Uri uri)
    {
        if (Uri.TryCreate(AppInfo.RepositoryUrl, UriKind.Absolute, out var parsed)
            && parsed.Scheme == Uri.UriSchemeHttps)
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }

    partial void OnLanguageChanged(Choice value)
    {
        if (_loading || value.Code == _services.Settings.Current.Language)
        {
            return;
        }

        _services.Settings.Current.Language = value.Code;
        _services.Settings.Save();
        Loc.Instance.SetLanguage(value.Code);
        _services.Tray.RefreshTexts();
        PasswordStatus = Loc.Get(HasPassword ? "Protection.PasswordSet" : "Protection.PasswordNotSet");
        OnPropertyChanged(nameof(VersionText));
        OnPropertyChanged(nameof(CopyrightText));
        OnPropertyChanged(nameof(LicenseText));
        OnPropertyChanged(nameof(NoWarrantyText));
        OnPropertyChanged(nameof(RepositoryText));
    }

    partial void OnThemeChanged(Choice value)
    {
        if (_loading)
        {
            return;
        }

        _services.Settings.Current.Theme = value.Code;
        _services.Settings.Save();
        Services.ThemeManager.Apply(value.Code, _services.Settings.Current.Accent);
    }

    partial void OnAccentChanged(Choice value)
    {
        if (_loading)
        {
            return;
        }

        _services.Settings.Current.Accent = value.Code;
        _services.Settings.Save();
        Services.ThemeManager.Apply(_services.Settings.Current.Theme, value.Code);
    }

    partial void OnAutoStartChanged(bool value)
    {
        if (_loading || value == _services.Settings.Current.AutoStart)
        {
            return;
        }

        try
        {
            if (value)
            {
                _services.Autostart.Enable();
            }
            else
            {
                _services.Autostart.Disable();
            }

            _services.Settings.Current.AutoStart = value;
            _services.Settings.Save();
            OtherMessage = "";
        }
        catch (Exception exception)
        {
            OtherMessage = Loc.Format("Settings.AutoStartFailed", exception.Message);
            _loading = true;
            AutoStart = !value;
            _loading = false;
        }
    }

    private void OnProtectionRowChanged(object? sender, EventArgs e) => UpdateProtectionWarning();

    private void UpdateProtectionWarning()
    {
        var editProtection = ProtectionRows.FirstOrDefault(row => row.Action == ProtectedAction.EditProtection);
        ShowsProtectionWarning = editProtection is not null && (ProtectionLevel)editProtection.Level.Value == ProtectionLevel.None;
    }

    private static string LoadThirdPartyNotices()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("FiveHourLimit.App.Resources.ThirdPartyNotices.txt");
        if (stream is null)
        {
            return "";
        }

        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }
}
