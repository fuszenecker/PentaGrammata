using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using AppConfig = PentaGrammata.Configuration.AppConfiguration;
using PentaGrammata.Configuration;
using PentaGrammata.Interfaces;
using PentaGrammata.Presentation;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class MainWindowViewModelTests
{
    [TestMethod]
    public async Task OpenSettingsDialogAsync_WhenApplyFails_ShowsErrorOnPracticeStatusBar()
    {
        var practiceController = CreateController();
        var settingsDialogService = Substitute.For<IMorseSettingsDialogService>();

        var snapshot = CreateConfig("Default", 5, 20, 15);
        var newSettings = CreateConfig("Custom", 8, 24, 18);

        practiceController.CreateSettingsSnapshot().Returns(snapshot);
        settingsDialogService.ShowSettingsDialogAsync(snapshot).Returns(newSettings);
        practiceController.TryApplySettings(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = "Invalid settings";
                return false;
            });

        var sut = CreateSut(practiceController, settingsDialogService: settingsDialogService);

        await sut.OpenSettingsDialogAsync();

        Assert.AreEqual("Invalid settings", sut.Practice.TimeCounterText);
    }

    [TestMethod]
    public async Task OpenSettingsDialogAsync_WhenApplySucceeds_RefreshesCharacterSetsAndPracticeDuration()
    {
        var practiceController = CreateController();
        var settingsDialogService = Substitute.For<IMorseSettingsDialogService>();

        var initialSets = new List<KeyValuePair<string, string>> { new("Default", "ABCDE") };
        var updatedSets = new List<KeyValuePair<string, string>>
        {
            new("Custom", "XYZ"),
            new("Numbers", "12345"),
        };

        practiceController.PracticeDurationMins.Returns(5, 9);
        practiceController.CharacterSets.Returns(initialSets, updatedSets);
        practiceController.SelectedCharacterSet.Returns("Default", "Custom");

        var snapshot = CreateConfig("Default", 5, 20, 15);
        var newSettings = CreateConfig("Custom", 9, 24, 18);

        practiceController.CreateSettingsSnapshot().Returns(snapshot);
        settingsDialogService.ShowSettingsDialogAsync(snapshot).Returns(newSettings);
        practiceController.TryApplySettings(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = CreateSut(practiceController, settingsDialogService: settingsDialogService);

        await sut.OpenSettingsDialogAsync();

        CollectionAssert.AreEqual(new[] { "Custom", "Numbers" }, sut.CharacterSets);
        Assert.AreEqual("Custom", sut.SelectedCharacterSet);
        Assert.AreEqual(9, sut.Practice.PracticeDuration);
    }

    [TestMethod]
    public async Task PracticeInProgress_DisablesConfigurationChangesUntilPlaybackDrains()
    {
        var practiceController = CreateController();
        var playback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        practiceController.StartAsync().Returns(playback.Task);
        var sut = CreateSut(practiceController);

        var startTask = sut.Practice.StartPracticeAsync();

        Assert.IsFalse(sut.OpenSettingsCommand.CanExecute(null));
        Assert.IsFalse(sut.OpenUiSettingsCommand.CanExecute(null));
        Assert.IsFalse(sut.ImportCommand.CanExecute(null));
        Assert.IsFalse(sut.RestoreCommand.CanExecute(null));
        Assert.IsFalse(sut.OpenConfusionsCommand.CanExecute(null));

        // Stop marks the UI as stopped immediately, but the controller is still draining.
        sut.Practice.StopPractice();
        Assert.IsFalse(sut.OpenSettingsCommand.CanExecute(null));

        playback.SetResult();
        await startTask;

        Assert.IsTrue(sut.OpenSettingsCommand.CanExecute(null));
        Assert.IsTrue(sut.ImportCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task OpenAboutAsync_DelegatesToService()
    {
        var practiceController = CreateController();
        var aboutDialogService = Substitute.For<IAboutDialogService>();
        aboutDialogService.ShowAboutAsync().Returns(Task.CompletedTask);

        var sut = CreateSut(practiceController, aboutDialogService: aboutDialogService);

        await sut.OpenAboutAsync();

        await aboutDialogService.Received(1).ShowAboutAsync();
    }

    [TestMethod]
    [DataRow(UserGuideLanguage.English)]
    [DataRow(UserGuideLanguage.Hungarian)]
    public async Task OpenUserGuideCommand_Opened_OpensThatLanguageWithoutDialog(UserGuideLanguage language)
    {
        var userGuideService = Substitute.For<IUserGuideService>();
        userGuideService.OpenAsync(language).Returns(true);
        var infoDialogService = Substitute.For<IInfoDialogService>();
        var sut = CreateSut(CreateController(), infoDialogService: infoDialogService, userGuideService: userGuideService);

        await sut.OpenUserGuideCommand.ExecuteAsync(language);

        await userGuideService.Received(1).OpenAsync(language);
        await infoDialogService.DidNotReceiveWithAnyArgs().ShowInfoAsync(default!, default!);
    }

    [TestMethod]
    public async Task OpenUserGuideCommand_NotOpened_TellsWhereTheFileIs()
    {
        var userGuideService = Substitute.For<IUserGuideService>();
        userGuideService.OpenAsync(UserGuideLanguage.Hungarian).Returns(false);
        userGuideService.GetPath(UserGuideLanguage.Hungarian).Returns("/app/docs/guide.pdf");
        var infoDialogService = Substitute.For<IInfoDialogService>();
        var sut = CreateSut(CreateController(), infoDialogService: infoDialogService, userGuideService: userGuideService);

        await sut.OpenUserGuideCommand.ExecuteAsync(UserGuideLanguage.Hungarian);

        await infoDialogService.Received(1).ShowInfoAsync(
            "User guide", "The user guide could not be opened.\n/app/docs/guide.pdf", detailHeading: "File");
    }

    [TestMethod]
    public async Task OpenConfusionsAsync_WhenBoundListWritesStaleSelectionBack_KeepsNewlyCreatedSet()
    {
        var practiceController = Substitute.For<IPracticeController>();
        var confusionsDialogService = Substitute.For<IConfusionsDialogService>();
        var logger = Substitute.For<ILogger<MainWindowViewModel>>();

        var initialSets = new List<KeyValuePair<string, string>> { new("Default", "ABCDE") };
        var setsWithConfusions = new List<KeyValuePair<string, string>>
        {
            new("Default", "ABCDE"),
            new("Practice confusions", "BBB666KKK"),
        };

        // The controller is a thin facade over the configuration, so model its state:
        // the dialog switches the selection to the set it just created.
        var selected = "Default";
        var writes = new List<string?>();
        practiceController.PracticeDurationMins.Returns(5);
        practiceController.CharacterSets.Returns(initialSets, setsWithConfusions);
        practiceController.SelectedCharacterSet.Returns(_ => selected);
        practiceController.When(x => x.SelectedCharacterSet = Arg.Any<string>())
            .Do(call =>
            {
                selected = call.Arg<string>();
                writes.Add(selected);
            });
        confusionsDialogService.ShowConfusionsAsync().Returns(_ =>
        {
            selected = "Practice confusions";
            return Task.CompletedTask;
        });

        var sut = CreateSut(practiceController, confusionsDialogService: confusionsDialogService, logger: logger);

        // A ComboBox bound to CharacterSets/SelectedItem reacts to a replaced ItemsSource by
        // clearing SelectedItem and then pushing its own now-stale selection back into the view
        // model (verified against Avalonia: it writes null, then the previous item). Reproduce
        // that sequence so the refresh cannot silently regress to the previously selected set.
        var staleWriteBackDone = false;
        sut.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(MainWindowViewModel.CharacterSets) || staleWriteBackDone)
            {
                return;
            }

            staleWriteBackDone = true;
            sut.SelectedCharacterSet = null!;
            sut.SelectedCharacterSet = "Default";
        };

        writes.Clear();

        await sut.OpenConfusionsAsync();

        Assert.AreEqual("Practice confusions", sut.SelectedCharacterSet);
        Assert.AreEqual("Practice confusions", practiceController.SelectedCharacterSet);
        CollectionAssert.AreEqual(new[] { "Default", "Practice confusions" }, sut.CharacterSets);

        // The stale write-back must never reach the controller, since each write there persists
        // the configuration; only the intended selection may be pushed through.
        CollectionAssert.AreEqual(new[] { "Practice confusions" }, writes);
    }

    [TestMethod]
    public async Task ExportAsync_DelegatesToBackupDialogService()
    {
        var practiceController = CreateController();
        var backupDialogService = Substitute.For<IBackupDialogService>();
        backupDialogService.ShowExportAsync().Returns(BackupDialogOutcome.Completed);

        var sut = CreateSut(practiceController, backupDialogService: backupDialogService);

        await sut.ExportAsync();

        await backupDialogService.Received(1).ShowExportAsync();
    }

    [TestMethod]
    public async Task ImportAsync_WhenCancelled_DoesNotApplySettings()
    {
        var practiceController = CreateController();
        var backupDialogService = Substitute.For<IBackupDialogService>();
        backupDialogService.ShowImportAsync(Arg.Any<Action?>()).Returns(BackupDialogOutcome.Cancelled);

        var sut = CreateSut(practiceController, backupDialogService: backupDialogService);

        await sut.ImportAsync();

        practiceController.DidNotReceive().TryApplySettings(Arg.Any<AppConfig>(), out Arg.Any<string>());
    }

    [TestMethod]
    public async Task ImportAsync_WhenCompleted_AppliesReloadedConfigToController()
    {
        var practiceController = CreateController();
        var backupDialogService = Substitute.For<IBackupDialogService>();
        backupDialogService.ShowImportAsync(Arg.Any<Action?>()).Returns(BackupDialogOutcome.Completed);

        var initialSets = new List<KeyValuePair<string, string>> { new("Default", "ABCDE") };
        var importedSets = new List<KeyValuePair<string, string>>
        {
            new("Custom", "XYZ"),
            new("Numbers", "12345"),
        };
        practiceController.PracticeDurationMins.Returns(5, 9);
        practiceController.CharacterSets.Returns(initialSets, importedSets);
        practiceController.SelectedCharacterSet.Returns("Default", "Custom");
        practiceController.TryApplySettings(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var configService = Substitute.For<IConfigurationService>();
        configService.Current.Returns(new AppConfig
        {
            Practice = new Practice { DefaultDurationMins = 9, DefaultCharacterSet = "Custom" },
            UiPreferences = new UiPreferences { Practice = new PracticePreferences { ReceivedTextFontFamily = "Comic Sans", ReceivedTextFontSize = 42 } },
            CharacterSets = new CharacterSets { ["Custom"] = "XYZ" },
        });

        var sut = CreateSut(practiceController, configService: configService, backupDialogService: backupDialogService);

        await sut.ImportAsync();

        practiceController.Received(1).TryApplySettings(
            Arg.Is<AppConfig>(config => config.Practice.DefaultCharacterSet == "Custom"), out _);
        CollectionAssert.AreEqual(new[] { "Custom", "Numbers" }, sut.CharacterSets);
        Assert.AreEqual("Custom", sut.SelectedCharacterSet);
        Assert.AreEqual(9, sut.Practice.PracticeDuration);
        Assert.AreEqual("Comic Sans", sut.ReceivedTextFontFamily);
        Assert.AreEqual(42, sut.ReceivedTextFontSize);
        Assert.AreEqual("Backup imported.", sut.Practice.TimeCounterText);
    }

    [TestMethod]
    public async Task ImportAsync_WhenApplyFails_ShowsErrorOnPracticeStatusBar()
    {
        var practiceController = CreateController();
        var backupDialogService = Substitute.For<IBackupDialogService>();
        backupDialogService.ShowImportAsync(Arg.Any<Action?>()).Returns(BackupDialogOutcome.Completed);
        practiceController.TryApplySettings(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = "Invalid settings";
                return false;
            });

        var sut = CreateSut(practiceController, backupDialogService: backupDialogService);

        await sut.ImportAsync();

        Assert.AreEqual("Invalid settings", sut.Practice.TimeCounterText);
    }

    [TestMethod]
    public void SelectedTopic_StartsFromTheControllerAndListsEveryTopic()
    {
        var practiceController = CreateController();
        practiceController.SelectedTopic.Returns(PracticeTopic.Cities);

        var sut = CreateSut(practiceController);

        Assert.AreEqual(PracticeTopic.Cities, sut.SelectedTopic.Topic);
        CollectionAssert.AreEqual(Enum.GetValues<PracticeTopic>(), sut.Topics.Select(t => t.Topic).ToArray());
        practiceController.DidNotReceiveWithAnyArgs().SelectedTopic = default;
    }

    [TestMethod]
    public void SelectingATopic_IsPushedToTheController()
    {
        var practiceController = CreateController();
        var sut = CreateSut(practiceController);

        sut.SelectedTopic = sut.Topics.Single(t => t.Topic == PracticeTopic.Names);

        practiceController.Received(1).SelectedTopic = PracticeTopic.Names;
    }

    [TestMethod]
    [DataRow(PracticeTopic.Groups, true, true)]
    [DataRow(PracticeTopic.Mixed, true, true)]
    [DataRow(PracticeTopic.CallsignsEmea, false, true)]
    [DataRow(PracticeTopic.Cities, false, true)]
    [DataRow(PracticeTopic.CustomText, false, false)]
    public void Topic_DecidesWhetherCharacterSetAndDurationApply(PracticeTopic topic, bool characterSet, bool duration)
    {
        var sut = CreateSut(CreateController());
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.SelectedTopic = sut.Topics.Single(t => t.Topic == topic);

        Assert.AreEqual(characterSet, sut.CanSelectCharacterSet);
        Assert.AreEqual(duration, sut.CanChangeDuration);
        if (topic != PracticeTopic.Groups)
        {
            Assert.Contains(nameof(MainWindowViewModel.CanSelectCharacterSet), changed);
            Assert.Contains(nameof(MainWindowViewModel.CanChangeDuration), changed);
        }
    }

    [TestMethod]
    public void NullTopicPushFromTheComboBox_KeepsTheTopic()
    {
        var practiceController = CreateController();
        practiceController.SelectedTopic.Returns(PracticeTopic.Names);
        var sut = CreateSut(practiceController);

        sut.SelectedTopic = null!;

        Assert.AreEqual(PracticeTopic.Names, sut.SelectedTopic.Topic);
    }

    [TestMethod]
    public async Task ShowStartupNoticesAsync_TellsWhenTheSettingsWereSetAside()
    {
        var configService = CreateConfigService();
        configService.SetAsideSettingsBackupPath.Returns("/profile/backups/old.prmt");
        var infoDialogService = Substitute.For<IInfoDialogService>();
        var sut = CreateSut(CreateController(), configService: configService, infoDialogService: infoDialogService);

        await sut.ShowStartupNoticesAsync();

        await infoDialogService.Received(1).ShowInfoAsync(
            "Settings reset",
            Arg.Is<string>(m => m.EndsWith("\n/profile/backups/old.prmt", StringComparison.Ordinal)),
            Arg.Any<string?>(),
            "Old settings file");
    }

    [TestMethod]
    public async Task ShowStartupNoticesAsync_SaysNothingWhenNothingWasSetAside()
    {
        var infoDialogService = Substitute.For<IInfoDialogService>();
        var sut = CreateSut(CreateController(), infoDialogService: infoDialogService);

        await sut.ShowStartupNoticesAsync();

        await infoDialogService.DidNotReceiveWithAnyArgs().ShowInfoAsync(default!, default!);
    }

    [TestMethod]
    public async Task ShowStartupNoticesAsync_SwallowsADialogFailure()
    {
        var configService = CreateConfigService();
        configService.SetAsideSettingsBackupPath.Returns("/profile/backups/old.prmt");
        var infoDialogService = Substitute.For<IInfoDialogService>();
        infoDialogService.ShowInfoAsync(default!, default!).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("no window")));
        var sut = CreateSut(CreateController(), configService: configService, infoDialogService: infoDialogService);

        await sut.ShowStartupNoticesAsync();
    }

    private static IPracticeController CreateController()
    {
        var practiceController = Substitute.For<IPracticeController>();
        practiceController.PracticeDurationMins.Returns(5);
        practiceController.CharacterSets.Returns(new List<KeyValuePair<string, string>>
        {
            new("Default", "ABCDE"),
        });
        practiceController.SelectedCharacterSet.Returns("Default");
        return practiceController;
    }

    private static MainWindowViewModel CreateSut(
        IPracticeController practiceController,
        IMorseSettingsDialogService? settingsDialogService = null,
        IAboutDialogService? aboutDialogService = null,
        IConfusionsDialogService? confusionsDialogService = null,
        ILogger<MainWindowViewModel>? logger = null,
        bool revealSentText = true,
        bool revealInLowercase = false,
        IConfigurationService? configService = null,
        IBackupDialogService? backupDialogService = null,
        IInfoDialogService? infoDialogService = null,
        IUserGuideService? userGuideService = null)
    {
        configService ??= CreateConfigService(revealSentText, revealInLowercase);
        var practice = new PracticeViewModel(
            practiceController,
            Substitute.For<IPracticeResultWindowService>(),
            configService,
            Substitute.For<IPracticeResultStatisticsService>(),
            Substitute.For<IConfusionObservationExtractor>(),
            infoDialogService ?? Substitute.For<IInfoDialogService>(),
            Substitute.For<ILogger<PracticeViewModel>>());
        return new MainWindowViewModel(
            practiceController,
            configService,
            settingsDialogService ?? Substitute.For<IMorseSettingsDialogService>(),
            Substitute.For<IUiSettingsDialogService>(),
            aboutDialogService ?? Substitute.For<IAboutDialogService>(),
            Substitute.For<ITrendsDialogService>(),
            confusionsDialogService ?? Substitute.For<IConfusionsDialogService>(),
            Substitute.For<ICorrelationDialogService>(),
            userGuideService ?? Substitute.For<IUserGuideService>(),
            Substitute.For<IUpdateChecker>(),
            infoDialogService ?? Substitute.For<IInfoDialogService>(),
            backupDialogService ?? Substitute.For<IBackupDialogService>(),
            practice,
            logger ?? Substitute.For<ILogger<MainWindowViewModel>>());
    }

    private static IConfigurationService CreateConfigService(bool revealSentText = true, bool revealInLowercase = false)
    {
        var configService = Substitute.For<IConfigurationService>();
        configService.Current.Returns(new AppConfig
        {
            UiPreferences = new UiPreferences
            {
                Practice = new PracticePreferences
                {
                    RevealSentTextAfterPractice = revealSentText,
                    RevealSentTextInLowercase = revealInLowercase,
                },
            },
        });
        return configService;
    }

    private static AppConfig CreateConfig(string defaultSet, int duration, int charWpm, int avgWpm)
    {
        return new AppConfig
        {
            Practice = new Practice
            {
                DefaultDurationMins = duration,
                CharacterWpm = charWpm,
                AverageWpm = avgWpm,
                DefaultCharacterSet = defaultSet,
                ErrorThreshold = 10,
            },
            Audio = new Audio
            {
                SampleRate = 44100,
                Frequency = 523.25,
                VolumeDb = -3,
                BeepRampMs = 4,
            },
            CharacterSets = new CharacterSets
            {
                [defaultSet] = "ABCDE",
            },
        };
    }
}
