using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using AppConfig = PentaGrammata.Configuration.AppConfiguration;
using PentaGrammata.Models;
using PentaGrammata.Configuration;
using PentaGrammata.Exceptions;
using PentaGrammata.Interfaces;
using PentaGrammata.Services;

namespace PentaGrammata.Tests.Services;

[TestClass]
public sealed class ConfigurationServiceTests
{
    [TestMethod]
    public void Current_ReturnsConfigurationLoadedFromStore()
    {
        var store = Substitute.For<IConfigurationStore>();
        var loaded = CreateConfig();
        store.Load().Returns(loaded);

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        Assert.AreSame(loaded, sut.Current);
        store.Received(1).Load();
    }

    [TestMethod]
    public async Task SaveAsync_PersistsAnIsolatedSnapshot_NotTheLiveInstance()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        AppConfig? persisted = null;
        store.SaveAsync(Arg.Do<AppConfig>(c => persisted = c)).Returns(Task.CompletedTask);

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        await sut.SaveAsync();

        Assert.IsNotNull(persisted);
        // A snapshot, not the live Current, so later mutations can't affect the write.
        Assert.AreNotSame(sut.Current, persisted);
        Assert.AreEqual(sut.Current.Practice.CharacterWpm, persisted!.Practice.CharacterWpm);
    }

    [TestMethod]
    public async Task SaveAsync_SnapshotReflectsStateAtCallTime_NotLaterMutations()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        AppConfig? persisted = null;
        store.SaveAsync(Arg.Do<AppConfig>(c => persisted = c)).Returns(Task.CompletedTask);

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        sut.Current.Practice.CharacterWpm = 33;

        var saveTask = sut.SaveAsync();
        // Mutate after the snapshot was taken; the persisted value must be the old one.
        sut.Current.Practice.CharacterWpm = 99;
        await saveTask;

        Assert.AreEqual(33, persisted!.Practice.CharacterWpm);
    }

    [TestMethod]
    public async Task SaveAsync_WhenStoreThrows_PropagatesAndLaterSaveCanSucceed()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.FromException(new System.IO.IOException("disk full")));

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        var exception = await Assert.ThrowsExactlyAsync<ConfigurationPersistenceException>(() => sut.SaveAsync());
        Assert.IsInstanceOfType<System.IO.IOException>(exception.InnerException);

        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        await sut.SaveAsync();
    }

    [TestMethod]
    public void IsDialogSuppressed_TrueWhenKeyPresent_FalseOtherwise()
    {
        var store = Substitute.For<IConfigurationStore>();
        var config = CreateConfig();
        config.UiPreferences.SuppressedDialogs.Add("ResultsSaved");
        store.Load().Returns(config);

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        Assert.IsTrue(sut.IsDialogSuppressed("ResultsSaved"));
        Assert.IsFalse(sut.IsDialogSuppressed("Other"));
        Assert.IsFalse(sut.IsDialogSuppressed(string.Empty));
    }

    [TestMethod]
    public async Task SuppressDialogAsync_AddsKeyToCurrentAndPersists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        await sut.SuppressDialogAsync("ResultsSaved");

        Assert.Contains("ResultsSaved", sut.Current.UiPreferences.SuppressedDialogs);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task SuppressDialogAsync_WhenAlreadySuppressed_DoesNotDuplicateOrSave()
    {
        var store = Substitute.For<IConfigurationStore>();
        var config = CreateConfig();
        config.UiPreferences.SuppressedDialogs.Add("ResultsSaved");
        store.Load().Returns(config);

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        await sut.SuppressDialogAsync("ResultsSaved");

        Assert.HasCount(1, sut.Current.UiPreferences.SuppressedDialogs);
        await store.DidNotReceive().SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public void Constructor_WhenCharacterSetsAreEmpty_AddsDefaultSetAndSelectsIt()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(new AppConfig
        {
            Practice = new Practice { DefaultCharacterSet = null! },
            CharacterSets = new CharacterSets(),
        });

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        Assert.HasCount(1, sut.Current.CharacterSets);
        Assert.IsTrue(sut.Current.CharacterSets.ContainsKey("Default"));
        Assert.AreEqual("Default", sut.Current.Practice.DefaultCharacterSet);
    }

    [TestMethod]
    public void Constructor_WhenDefaultCharacterSetIsBlank_SelectsFirstAvailableSet()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(new AppConfig
        {
            Practice = new Practice { DefaultCharacterSet = "   " },
            CharacterSets = new CharacterSets { ["Letters"] = "ABCDE", ["Numbers"] = "12345" },
        });

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        Assert.AreEqual("Letters", sut.Current.Practice.DefaultCharacterSet);
    }

    [TestMethod]
    public async Task SetPracticeDuration_WhenChanged_PersistsAndIsNoOpWhenUnchanged()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        sut.SetPracticeDuration(42);
        await sut.FlushAsync();

        Assert.AreEqual(42, sut.Current.Practice.DefaultDurationMins);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());

        sut.SetPracticeDuration(42);
        await sut.FlushAsync();
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>()); // still only one save
    }

    [TestMethod]
    public async Task SetSelectedCharacterSet_WhenChanged_Persists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        sut.SetSelectedCharacterSet("Other");
        await sut.FlushAsync();

        Assert.AreEqual("Other", sut.Current.Practice.DefaultCharacterSet);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task ApplyPracticeSettings_CopiesAllFieldsDropsBlankSetsAndPersists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        var newSettings = new AppConfig
        {
            Practice = new Practice
            {
                DefaultDurationMins = 7,
                CharacterWpm = 30,
                AverageWpm = 18,
                DefaultCharacterSet = "Custom",
                ErrorThreshold = 12.5,
                CustomText = "CQ DE",
                AutoAdjustWpm = true,
                AutoAdjustWindowSize = 5,
                AutoAdjustSnr = true,
                AutoAdjustSnrStepDb = 2.5,
                AutoAdjustQsb = true,
                AutoAdjustQsbStepDb = 1.5,
            },
            Audio = new Audio
            {
                SampleRate = 48000,
                Frequency = 700,
                VolumeDb = -10,
                BeepRampMs = 6,
                Noise = new NoiseSettings
                {
                    Type = NoiseType.Uniform,
                    LevelDb = -8,
                    BandwidthHz = 350,
                    AgcEnabled = false,
                    AgcDelaySeconds = 0.9,
                    ApfEnabled = false,
                    ApfBandwidthHz = 70,
                    ApfPeakGainDb = -4,
                    QsbEnabled = true,
                    QsbDepthDb = 11,
                    QsbPeriodSeconds = 4.5,
                },
            },
            CharacterSets = new CharacterSets
            {
                ["Custom"] = "ABCDE",
                ["Bad"] = "   ",
            },
        };

        sut.ApplyPracticeSettings(newSettings);
        await sut.FlushAsync();

        Assert.AreEqual(7, sut.Current.Practice.DefaultDurationMins);
        Assert.AreEqual(30, sut.Current.Practice.CharacterWpm);
        Assert.AreEqual(18, sut.Current.Practice.AverageWpm);
        Assert.AreEqual("Custom", sut.Current.Practice.DefaultCharacterSet);
        Assert.AreEqual(12.5, sut.Current.Practice.ErrorThreshold);
        Assert.AreEqual("CQ DE", sut.Current.Practice.CustomText);
        Assert.IsTrue(sut.Current.Practice.AutoAdjustWpm);
        Assert.AreEqual(5, sut.Current.Practice.AutoAdjustWindowSize);
        Assert.IsTrue(sut.Current.Practice.AutoAdjustSnr);
        Assert.AreEqual(2.5, sut.Current.Practice.AutoAdjustSnrStepDb);
        Assert.IsTrue(sut.Current.Practice.AutoAdjustQsb);
        Assert.AreEqual(1.5, sut.Current.Practice.AutoAdjustQsbStepDb);
        Assert.AreEqual(48000, sut.Current.Audio.SampleRate);
        Assert.AreEqual(700, sut.Current.Audio.Frequency);
        Assert.AreEqual(-10, sut.Current.Audio.VolumeDb);
        Assert.AreEqual(6, sut.Current.Audio.BeepRampMs);
        Assert.AreEqual(NoiseType.Uniform, sut.Current.Audio.Noise.Type);
        Assert.AreEqual(-8, sut.Current.Audio.Noise.LevelDb);
        Assert.AreEqual(350, sut.Current.Audio.Noise.BandwidthHz);
        Assert.IsFalse(sut.Current.Audio.Noise.AgcEnabled);
        Assert.AreEqual(0.9, sut.Current.Audio.Noise.AgcDelaySeconds);
        Assert.IsFalse(sut.Current.Audio.Noise.ApfEnabled);
        Assert.AreEqual(70, sut.Current.Audio.Noise.ApfBandwidthHz);
        Assert.AreEqual(-4, sut.Current.Audio.Noise.ApfPeakGainDb);
        Assert.IsTrue(sut.Current.Audio.Noise.QsbEnabled);
        Assert.AreEqual(11, sut.Current.Audio.Noise.QsbDepthDb);
        Assert.AreEqual(4.5, sut.Current.Audio.Noise.QsbPeriodSeconds);
        Assert.HasCount(1, sut.Current.CharacterSets);
        Assert.AreEqual("ABCDE", sut.Current.CharacterSets["Custom"]);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task ApplyUiPreferencesAsync_ReplacesPreferencesAndPersists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        var newPrefs = new UiPreferences
        {
            Practice = new PracticePreferences { ReceivedTextFontFamily = "Comic Sans", ReceivedTextFontSize = 42, RevealSentTextInLowercase = true },
            Trends = new TrendsPreferences { ErrorRateCeilingPercent = 50 },
        };

        await sut.ApplyUiPreferencesAsync(newPrefs);

        Assert.AreEqual("Comic Sans", sut.Current.UiPreferences.Practice.ReceivedTextFontFamily);
        Assert.AreEqual(42, sut.Current.UiPreferences.Practice.ReceivedTextFontSize);
        Assert.IsTrue(sut.Current.UiPreferences.Practice.RevealSentTextInLowercase);
        Assert.AreEqual(50, sut.Current.UiPreferences.Trends.ErrorRateCeilingPercent);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
        // The persisted graph must be an independent copy, not the caller's instance.
        Assert.AreNotSame(newPrefs, sut.Current.UiPreferences);
    }

    [TestMethod]
    public async Task SetConfusionsHalfLife_WhenChanged_Persists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        sut.SetConfusionsHalfLife(14);
        await sut.FlushAsync();

        Assert.AreEqual(14, sut.Current.UiPreferences.Analytics.ConfusionsHalfLifeDays);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task SetTrendsPreferences_WhenChanged_PersistsACopy()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        var prefs = new TrendsPreferences { VisibleDays = 7.4, ShowSnr = false };

        sut.SetTrendsPreferences(prefs);
        await sut.FlushAsync();

        Assert.AreEqual(7, sut.Current.UiPreferences.Trends.VisibleDays);
        Assert.IsFalse(sut.Current.UiPreferences.Trends.ShowSnr);
        Assert.IsTrue(sut.Current.UiPreferences.Trends.ShowQsbDepth);
        Assert.AreNotSame(prefs, sut.Current.UiPreferences.Trends);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task SetTrendsPreferences_Unchanged_DoesNotSave()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        sut.SetTrendsPreferences(new TrendsPreferences());
        await sut.FlushAsync();

        await store.DidNotReceive().SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public void ReloadFromDisk_ReplacesContentsOfTheSameCurrentInstance()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        var liveInstance = sut.Current;

        var reloaded = new AppConfig
        {
            Practice = new Practice { CharacterWpm = 40, AverageWpm = 25, DefaultCharacterSet = "Letters" },
            UiPreferences = new UiPreferences
            {
                Analytics = new Analytics { ConfusionsHalfLifeDays = 21 },
                Practice = new PracticePreferences { ReceivedTextFontSize = 33 },
            },
            CharacterSets = new CharacterSets { ["Letters"] = "ABCDEF" },
        };
        store.Load().Returns(reloaded);

        sut.ReloadFromDisk();

        // Consumers hold the same instance, so the reload must be visible through it.
        Assert.AreSame(liveInstance, sut.Current);
        Assert.AreEqual(40, sut.Current.Practice.CharacterWpm);
        Assert.AreEqual(25, sut.Current.Practice.AverageWpm);
        Assert.AreEqual("Letters", sut.Current.Practice.DefaultCharacterSet);
        Assert.AreEqual(21, sut.Current.UiPreferences.Analytics.ConfusionsHalfLifeDays);
        Assert.AreEqual(33, sut.Current.UiPreferences.Practice.ReceivedTextFontSize);
        Assert.AreEqual("ABCDEF", sut.Current.CharacterSets["Letters"]);
        store.Received(2).Load();
    }

    [TestMethod]
    public void ReloadFromDisk_RenormalizesConfigWithNoUsableCharacterSet()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        store.Load().Returns(new AppConfig
        {
            Practice = new Practice { DefaultCharacterSet = null! },
            CharacterSets = new CharacterSets(),
        });

        sut.ReloadFromDisk();

        Assert.HasCount(1, sut.Current.CharacterSets);
        Assert.IsTrue(sut.Current.CharacterSets.ContainsKey("Default"));
        Assert.AreEqual("Default", sut.Current.Practice.DefaultCharacterSet);
    }

    [TestMethod]
    public async Task ApplyImported_DeepCopiesFromSource()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        var imported = new AppConfig
        {
            Practice = new Practice { CharacterWpm = 40, DefaultCharacterSet = "Letters" },
            CharacterSets = new CharacterSets { ["Letters"] = "ABCDEF" },
        };

        sut.ApplyImported(imported);

        // Mutating the source afterwards must not leak into the live configuration.
        imported.Practice.CharacterWpm = 99;
        imported.CharacterSets["Letters"] = "XXXXX";

        Assert.AreEqual(40, sut.Current.Practice.CharacterWpm);
        Assert.AreEqual("ABCDEF", sut.Current.CharacterSets["Letters"]);
        Assert.AreEqual("Letters", sut.Current.Practice.DefaultCharacterSet);
        await store.DidNotReceive().SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task UpsertCharacterSetAndSelectAsync_AddsSetSelectsItAndPersists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        await sut.UpsertCharacterSetAndSelectAsync("Practice confusions", "AABBCC");

        Assert.AreEqual("AABBCC", sut.Current.CharacterSets["Practice confusions"]);
        Assert.AreEqual("Practice confusions", sut.Current.Practice.DefaultCharacterSet);
        await store.Received(1).SaveAsync(Arg.Any<AppConfig>());
    }

    [TestMethod]
    public async Task UpsertCharacterSetAndSelectAsync_SwitchesTheTopicToGroups()
    {
        var store = Substitute.For<IConfigurationStore>();
        var config = CreateConfig();
        config.Practice.Topic = PracticeTopic.Cities;
        store.Load().Returns(config);
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        await sut.UpsertCharacterSetAndSelectAsync("Practice confusions", "AABBCC");

        Assert.AreEqual(PracticeTopic.Groups, sut.Current.Practice.Topic);
    }

    [TestMethod]
    public void SetAsideSettingsBackupPath_ComesFromTheStoreLoad()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.LastSetAsideBackupPath.Returns("/profile/backups/old.prmt");

        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        Assert.AreEqual("/profile/backups/old.prmt", sut.SetAsideSettingsBackupPath);
    }

    [TestMethod]
    public async Task SetSelectedTopic_WhenChanged_PersistsAndIsNoOpWhenUnchanged()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());

        sut.SetSelectedTopic(PracticeTopic.Groups);
        await sut.FlushAsync();
        await store.DidNotReceive().SaveAsync(Arg.Any<AppConfig>());

        sut.SetSelectedTopic(PracticeTopic.Names);
        await sut.FlushAsync();
        Assert.AreEqual(PracticeTopic.Names, sut.Current.Practice.Topic);
        await store.Received(1).SaveAsync(Arg.Is<AppConfig>(c => c.Practice.Topic == PracticeTopic.Names));
    }

    [TestMethod]
    public void ApplyPracticeSettings_CopiesTopicSettingsAsAnIndependentCopy()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        var settings = sut.Current.Clone();
        settings.Practice.Topic = PracticeTopic.CustomText;
        settings.Practice.ShuffleCustomText = true;
        settings.Topics.Names = ["LACI"];

        sut.ApplyPracticeSettings(settings);
        settings.Topics.Names.Add("LEAKED");

        Assert.AreEqual(PracticeTopic.CustomText, sut.Current.Practice.Topic);
        Assert.IsTrue(sut.Current.Practice.ShuffleCustomText);
        CollectionAssert.AreEqual(new[] { "LACI" }, sut.Current.Topics.Names);
    }

    [TestMethod]
    public void ApplyImported_ReplacesTheTopicLists()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        var imported = CreateConfig();
        imported.Topics.Cities = ["WIEN"];

        sut.ApplyImported(imported);

        CollectionAssert.AreEqual(new[] { "WIEN" }, sut.Current.Topics.Cities);
        Assert.AreNotSame(imported.Topics, sut.Current.Topics);
    }

    [TestMethod]
    public void ApplyPracticeSettings_CopiesTheRepetitionsAsAnIndependentCopy()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        var settings = sut.Current.Clone();
        settings.Topics.Repetitions.Names = new Repetition(3, 5);

        sut.ApplyPracticeSettings(settings);
        settings.Topics.Repetitions.Names.Maximum = 9;

        Assert.AreEqual(3, sut.Current.Topics.Repetitions.Names.Minimum);
        Assert.AreEqual(5, sut.Current.Topics.Repetitions.Names.Maximum);
        Assert.AreNotSame(settings.Topics.Repetitions, sut.Current.Topics.Repetitions);
    }

    [TestMethod]
    public void ApplyImported_ReplacesTheRepetitions()
    {
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        var imported = CreateConfig();
        imported.Topics.Repetitions.Cities = new Repetition(1, 4);

        sut.ApplyImported(imported);

        Assert.AreEqual(1, sut.Current.Topics.Repetitions.Cities.Minimum);
        Assert.AreEqual(4, sut.Current.Topics.Repetitions.Cities.Maximum);
        Assert.AreNotSame(imported.Topics.Repetitions.Cities, sut.Current.Topics.Repetitions.Cities);
    }

    [TestMethod]
    public void ApplyPracticeSettings_WhenPassedTheLiveCurrentItself_KeepsCharacterSets()
    {
        // The backup-import path re-applies the live config through the same wholesale
        // copy, with settings and Current being the same object. Clearing and then
        // enumerating the same shared collection would wipe every character set and
        // persist the loss.
        var store = Substitute.For<IConfigurationStore>();
        store.Load().Returns(CreateConfig());
        store.SaveAsync(Arg.Any<AppConfig>()).Returns(Task.CompletedTask);
        var sut = new ConfigurationService(store, Substitute.For<ILogger<ConfigurationService>>());
        sut.Current.CharacterSets["Letters"] = "ABCDE";

        sut.ApplyPracticeSettings(sut.Current);

        Assert.HasCount(2, sut.Current.CharacterSets);
        Assert.AreEqual("ABCDE", sut.Current.CharacterSets["Default"]);
        Assert.AreEqual("ABCDE", sut.Current.CharacterSets["Letters"]);
        Assert.AreEqual("Default", sut.Current.Practice.DefaultCharacterSet);
    }

    private static AppConfig CreateConfig()
    {
        return new AppConfig
        {
            Practice = new Practice { CharacterWpm = 20, AverageWpm = 15, DefaultCharacterSet = "Default" },
            CharacterSets = new CharacterSets { ["Default"] = "ABCDE" },
        };
    }
}
