// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Rules;
using FiveHourLimit.Core.Services;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Tests;

public class StorageTests
{
    [Fact]
    public void AppearanceAndOsd_HaveDefaultsAndPersistWhenSaved()
    {
        using var directory = new TempDirectory();
        var file = directory.File("config.json");
        File.WriteAllText(file, """{"language":"zh-CN","osd":{"enabled":true,"xPercent":76}}""");
        var settings = new SettingsService(file);
        Assert.True(settings.Current.Osd.Enabled);
        Assert.Equal(76, settings.Current.Osd.XPercent);
        Assert.False(settings.Current.Osd.RelativeToWindow);
        Assert.Equal("teal", settings.Current.Accent);
        Assert.True(settings.Current.AutoStart);

        var options = new OsdSettings { Enabled = true, FontSize = 48, XPercent = 22, YPercent = 75, RelativeToWindow = true };
        settings.Current.Osd = options;
        settings.Current.Accent = "purple";
        settings.Current.AutoStart = false;
        settings.Save();

        var reloaded = new SettingsService(file).Current;
        Assert.Equal(options, reloaded.Osd);
        Assert.Equal("purple", reloaded.Accent);
        Assert.False(reloaded.AutoStart);
        Assert.Equal("zh-CN", reloaded.Language);
    }

    [Theory]
    [InlineData("  scratch-test-X9p2  ", "••••••••X9p2")]
    [InlineData("X9p2", "••••••••")]
    [InlineData("Q", "••••••••")]
    [InlineData("", "")]
    public void SavedKeyPreview_OnlyRevealsTheSuffixOfLongerKeys(string dummyKey, string expected)
    {
        Assert.Equal(expected, SecureStorage.GetMaskedKeyPreview(SecureStorage.Protect(dummyKey)));
        Assert.Empty(SecureStorage.GetMaskedKeyPreview("not-an-encrypted-key"));
    }

    [Fact]
    public void UsageSegments_AreStoredAndExtended()
    {
        using var directory = new TempDirectory();
        var database = new UsageDatabase(directory.File("usage.db"));

        var id = database.InsertUsage("a.exe", TestData.At(1, 10, 0), TestData.At(1, 10, 0));
        database.UpdateUsageEnd(id, TestData.At(1, 10, 30));
        var segments = database.LoadUsageSince(TestData.At(1, 0, 0));

        var segment = Assert.Single(segments);
        Assert.Equal(id, segment.Id);
        Assert.Equal("a.exe", segment.Exe);
        Assert.Equal(TestData.At(1, 10, 0), segment.Start);
        Assert.Equal(TestData.At(1, 10, 30), segment.End);
    }

    [Fact]
    public void UsageSegments_AreLoadedFromACutoff()
    {
        using var directory = new TempDirectory();
        var database = new UsageDatabase(directory.File("usage.db"));
        database.InsertUsage("a.exe", TestData.At(1, 8, 0), TestData.At(1, 9, 0));
        database.InsertUsage("a.exe", TestData.At(1, 10, 0), TestData.At(1, 11, 0));

        var segments = database.LoadUsageSince(TestData.At(1, 9, 30));

        Assert.Single(segments);
        Assert.Equal(TestData.At(1, 10, 0), segments[0].Start);
    }

    [Fact]
    public void Exemptions_AreStoredAndClosed()
    {
        using var directory = new TempDirectory();
        var database = new UsageDatabase(directory.File("usage.db"));
        var ruleId = Guid.NewGuid();
        var pause = new Exemption { Kind = ExemptionKind.Pause, RuleId = ruleId, Start = TestData.At(1, 10, 0) };
        pause.Id = database.InsertExemption(pause);
        var delay = new Exemption
        {
            Kind = ExemptionKind.Delay,
            Exe = "a.exe",
            Start = TestData.At(1, 11, 0),
            End = TestData.At(1, 11, 15)
        };
        database.InsertExemption(delay);

        database.UpdateExemptionEnd(pause.Id, TestData.At(1, 10, 30));
        var exemptions = database.LoadExemptions();

        Assert.Equal(2, exemptions.Count);
        Assert.Equal(TestData.At(1, 10, 30), exemptions[0].End);
        Assert.Equal(ruleId, exemptions[0].RuleId);
        Assert.Equal("a.exe", exemptions[1].Exe);
        Assert.Equal(TestData.At(1, 11, 15), exemptions[1].End);

        database.DeleteExemptionsForRule(ruleId);
        Assert.Single(database.LoadExemptions());
    }

    [Fact]
    public void JsonStore_RoundTripsRulesWithNestedParameters()
    {
        using var directory = new TempDirectory();
        var path = directory.File("rules.json");
        var store = new JsonFileStore<RuleSet>(path);
        var rule = TestData.Sliding(120, 60, "a.exe");
        rule.ReminderMinutes = [5, 1];

        store.Save(new RuleSet { Rules = [rule] });
        var loaded = store.Load().Rules.Single();

        Assert.Contains("\"parameters\": {", File.ReadAllText(path));
        Assert.Equal(rule.Id, loaded.Id);
        Assert.Equal(SlidingWindowRuleType.TypeId, loaded.TypeId);
        Assert.Equal(120, loaded.Parameters.Get(SlidingWindowRuleType.Window));
        Assert.Equal(60, loaded.Parameters.Get(SlidingWindowRuleType.Quota));
        Assert.Equal(["a.exe"], loaded.Apps);
        Assert.Equal([5, 1], loaded.ReminderMinutes);
    }

    [Fact]
    public void JsonStore_KeepsADamagedFileAside()
    {
        using var directory = new TempDirectory();
        var path = directory.File("config.json");
        File.WriteAllText(path, "{ this is not json");

        var loaded = new JsonFileStore<AppSettings>(path).Load();

        Assert.NotNull(loaded);
        Assert.False(File.Exists(path));
        Assert.Single(Directory.GetFiles(directory.File(""), "config.json.damaged-*"));
    }

    [Fact]
    public void SecureStorage_RoundTripsASecret()
    {
        var protectedText = SecureStorage.Protect("sk-secret");

        Assert.DoesNotContain("sk-secret", protectedText);
        Assert.Equal("sk-secret", SecureStorage.Unprotect(protectedText));
    }

    [Fact]
    public void SecureStorage_ReturnsNullForUnreadableInput()
    {
        Assert.Null(SecureStorage.Unprotect(""));
        Assert.Null(SecureStorage.Unprotect("not base64!!"));
        Assert.Null(SecureStorage.Unprotect(Convert.ToBase64String("plain text"u8.ToArray())));
    }
}
