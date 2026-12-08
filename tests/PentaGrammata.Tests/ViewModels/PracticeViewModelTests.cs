using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using AppConfig = PentaGrammata.Configuration.AppConfiguration;
using PentaGrammata.Configuration;
using PentaGrammata.Exceptions;
using PentaGrammata.Interfaces;
using PentaGrammata.Presentation;
using PentaGrammata.Models;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class PracticeViewModelTests
{
    [TestMethod]
    public async Task StartPracticeAsync_DelegatesToController_AndUnlocksResultCheckAfterInput()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns(string.Empty);

        var sut = CreateSut(practiceController);
        sut.ReceivedText = "TO_BE_CLEARED";

        await sut.StartPracticeAsync();

        await practiceController.Received(1).StartAsync();
        Assert.IsFalse(sut.IsPracticeRunning);
        Assert.AreEqual(string.Empty, sut.ReceivedText);
        Assert.IsTrue(sut.StartPracticeCommand.CanExecute(null));
        Assert.IsFalse(sut.StopPracticeCommand.CanExecute(null));
        Assert.IsFalse(sut.CheckResultCommand.CanExecute(null));

        sut.ReceivedText = "RX";
        Assert.IsTrue(sut.CheckResultCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenControllerThrows_ShowsFailureMessage()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(_ => throw new InvalidOperationException("boom"));

        var sut = CreateSut(practiceController);

        await sut.StartPracticeAsync();

        Assert.AreEqual("Practice failed. Check logs for details.", sut.TimeCounterText);
        Assert.IsFalse(sut.IsPracticeRunning);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenRevealEnabledAndReceivedTextEmpty_FillsWithGeneratedText()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("ABCDE FGHIJ");

        var sut = CreateSut(practiceController, revealSentText: true);

        await sut.StartPracticeAsync();

        Assert.AreEqual("ABCDE FGHIJ", sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_RevealedTextUsesOrdinarySpaces()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("NEW_YORK WIEN");

        var sut = CreateSut(practiceController, revealSentText: true);

        await sut.StartPracticeAsync();

        Assert.AreEqual("NEW YORK WIEN", sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenRevealDisabledAndReceivedTextEmpty_DoesNotFill()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("ABCDE FGHIJ");

        var sut = CreateSut(practiceController, revealSentText: false);

        await sut.StartPracticeAsync();

        Assert.AreEqual(string.Empty, sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenRevealEnabledAndReceivedTextNotEmpty_DoesNotOverwriteWithGeneratedText()
    {
        var practiceController = CreateController();
        practiceController.LastGeneratedText.Returns("ABCDE FGHIJ");

        // Simulate the user typing during practice by setting ReceivedText after StartAsync is awaited.
        practiceController.StartAsync().Returns(async _ =>
        {
            await Task.Yield();
        });

        var sut = CreateSut(practiceController, revealSentText: true);

        var startTask = sut.StartPracticeAsync();
        // At this point StartAsync has yielded; set ReceivedText to simulate user input.
        sut.ReceivedText = "MY COPY";
        await startTask;

        Assert.AreEqual("MY COPY", sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenLowercaseRevealEnabled_FillsWithLowercasedGeneratedText()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("ABCDE FGHIJ");

        var sut = CreateSut(practiceController, revealSentText: true, revealInLowercase: true);

        await sut.StartPracticeAsync();

        Assert.AreEqual("abcde fghij", sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenLowercaseRevealDisabled_KeepsGeneratedTextCasing()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("ABCDE FGHIJ");

        var sut = CreateSut(practiceController, revealSentText: true, revealInLowercase: false);

        await sut.StartPracticeAsync();

        Assert.AreEqual("ABCDE FGHIJ", sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenLowercaseRevealEnabled_KeepsProsignsIntact()
    {
        var practiceController = CreateController();
        practiceController.CharacterSets.Returns(new List<KeyValuePair<string, string>>
        {
            new("Full", "AB<ar><sk>"),
        });
        practiceController.SelectedCharacterSet.Returns("Full");
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("AB<ar> CD<sk>");

        var sut = CreateSut(practiceController, revealSentText: true, revealInLowercase: true);

        await sut.StartPracticeAsync();

        Assert.AreEqual("ab<ar> cd<sk>", sut.ReceivedText);
    }

    [TestMethod]
    public async Task StartPracticeAsync_WhenLowercaseRevealEnabledButRevealDisabled_DoesNotFill()
    {
        var practiceController = CreateController();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns("ABCDE FGHIJ");

        var sut = CreateSut(practiceController, revealSentText: false, revealInLowercase: true);

        await sut.StartPracticeAsync();

        Assert.AreEqual(string.Empty, sut.ReceivedText);
    }

    [TestMethod]
    public async Task OpenResultWindowAsync_BuildsAndShowsPracticeResult()
    {
        var practiceController = CreateController();
        var resultWindowService = Substitute.For<IPracticeResultWindowService>();

        var result = new PracticeResult { CharacterCount = 10, ErrorCount = 1, ErrorRatePercent = 10, IsSuccessful = true };
        practiceController.BuildResultAsync("RX").Returns(Task.FromResult(result));
        practiceController.CreateSettingsSnapshot().Returns(CreateConfig("Default", 5, 20, 15));

        var sut = CreateSut(practiceController, resultWindowService);
        sut.ReceivedText = "RX";

        await sut.OpenResultWindowAsync();

        await practiceController.Received(1).BuildResultAsync("RX");
        await resultWindowService.Received(1).ShowPracticeResultAsync(result);
    }

    [TestMethod]
    public async Task SaveResultAsync_WithoutACheck_ScoresTheCopyAndSavesIt()
    {
        var practiceController = CreateController();
        var resultWindowService = Substitute.For<IPracticeResultWindowService>();
        var statisticsService = Substitute.For<IPracticeResultStatisticsService>();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns(string.Empty);
        var result = new PracticeResult { CharacterCount = 10, ErrorCount = 1, ErrorRatePercent = 10, IsSuccessful = true };
        practiceController.BuildResultAsync("RX").Returns(Task.FromResult(result));
        practiceController.CreateSettingsSnapshot().Returns(CreateConfig("Default", 5, 20, 15));

        var sut = CreateSut(practiceController, resultWindowService, statisticsService: statisticsService);
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null));
        await sut.StartPracticeAsync();
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null), "An empty copy cannot be saved.");
        sut.ReceivedText = "RX";
        Assert.IsTrue(sut.SaveResultCommand.CanExecute(null));

        await sut.SaveResultCommand.ExecuteAsync(null);

        await practiceController.Received(1).BuildResultAsync("RX");
        await resultWindowService.DidNotReceive().ShowPracticeResultAsync(Arg.Any<PracticeResult>());
        await statisticsService.Received(1).SaveAsync(Arg.Any<PracticeResultStatisticsRecord>(), Arg.Any<CancellationToken>());
        practiceController.Received(1).RecordSavedResult(result);
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task SaveResultAsync_SavesTheCheckedResultOnce_WithTheWpmAndLevelsActuallyUsed()
    {
        var practiceController = CreateController();
        var statisticsService = Substitute.For<IPracticeResultStatisticsService>();
        var infoDialogService = Substitute.For<IInfoDialogService>();
        statisticsService.DatabasePath.Returns("/tmp/practice-results.db");
        var result = new PracticeResult { CharacterCount = 8, ErrorCount = 2, ErrorRatePercent = 25, IsSuccessful = false };
        practiceController.BuildResultAsync("RX").Returns(Task.FromResult(result));
        practiceController.CreateSettingsSnapshot().Returns(CreateConfig("Default", 5, 20, 15));
        practiceController.LastUsedCharacterWpm.Returns(24);
        practiceController.LastUsedAverageWpm.Returns(18);
        practiceController.LastUsedNoise.Returns(new NoiseSettings { LevelDb = -12, QsbEnabled = true, QsbDepthDb = 9 });
        practiceController.CurrentAverageWpm.Returns(18, 17);

        var sut = CreateSut(practiceController, statisticsService: statisticsService, infoDialogService: infoDialogService);
        await sut.StartPracticeAsync();
        sut.ReceivedText = "RX";
        await sut.OpenResultWindowAsync();

        await sut.SaveResultCommand.ExecuteAsync(null);

        await statisticsService.Received(1).SaveAsync(
            Arg.Is<PracticeResultStatisticsRecord>(record =>
                record.CharacterWpm == 24 && record.AverageWpm == 18
                && record.CharacterCount == 8 && record.ErrorCount == 2 && record.ErrorRatePercent == 25
                && record.ErrorThresholdPercent == 10
                && record.NoiseLevelDb == -12 && record.QsbEnabled && record.QsbDepthDb == 9),
            Arg.Any<CancellationToken>());
        await infoDialogService.Received(1).ShowInfoAsync("Results saved", "Statistics were saved to:\n/tmp/practice-results.db", "ResultsSaved", "Database location");
        // Saving is what moves the auto-adjusted speed; the status bar shows the new one.
        practiceController.Received(1).RecordSavedResult(result);
        Assert.AreEqual(17, sut.NextAverageWpm);
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null));

        // Checking again after the save does not make the session savable again.
        await sut.OpenResultWindowAsync();
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task SaveResultAsync_WhenSaveFails_ShowsErrorAndKeepsSaveEnabled()
    {
        var practiceController = CreateController();
        var statisticsService = Substitute.For<IPracticeResultStatisticsService>();
        var infoDialogService = Substitute.For<IInfoDialogService>();
        statisticsService.SaveAsync(Arg.Any<PracticeResultStatisticsRecord>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new StatisticsStoreException(
                "Could not save practice statistics.",
                new IOException("Database is locked"))));
        var result = new PracticeResult { CharacterCount = 8, ErrorCount = 2, ErrorRatePercent = 25, IsSuccessful = false };
        practiceController.BuildResultAsync("RX").Returns(Task.FromResult(result));
        practiceController.CreateSettingsSnapshot().Returns(CreateConfig("Default", 5, 20, 15));

        var sut = CreateSut(practiceController, statisticsService: statisticsService, infoDialogService: infoDialogService);
        await sut.StartPracticeAsync();
        sut.ReceivedText = "RX";
        await sut.OpenResultWindowAsync();

        await sut.SaveResultCommand.ExecuteAsync(null);

        await infoDialogService.Received(1).ShowInfoAsync("Save failed", "Could not save statistics:\nDatabase is locked");
        practiceController.DidNotReceive().RecordSavedResult(Arg.Any<PracticeResult>());
        Assert.IsTrue(sut.SaveResultCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task SaveResultAsync_AfterACheckAndACorrection_SavesTheCorrectedCopy()
    {
        var practiceController = CreateController();
        var resultWindowService = Substitute.For<IPracticeResultWindowService>();
        var statisticsService = Substitute.For<IPracticeResultStatisticsService>();

        var wrong = new PracticeResult { CharacterCount = 4, ErrorCount = 1, ErrorRatePercent = 25, IsSuccessful = false };
        var corrected = new PracticeResult { CharacterCount = 4, ErrorCount = 0, ErrorRatePercent = 0, IsSuccessful = true };
        practiceController.BuildResultAsync("TEXT").Returns(Task.FromResult(wrong));
        practiceController.BuildResultAsync("TEST").Returns(Task.FromResult(corrected));
        practiceController.CreateSettingsSnapshot().Returns(CreateConfig("Default", 5, 20, 15));

        var sut = CreateSut(practiceController, resultWindowService, statisticsService: statisticsService);
        await sut.StartPracticeAsync();
        sut.ReceivedText = "TEXT";
        await sut.OpenResultWindowAsync();
        await sut.OpenResultWindowAsync();

        sut.ReceivedText = "TEST";
        Assert.IsTrue(sut.SaveResultCommand.CanExecute(null));
        await sut.SaveResultCommand.ExecuteAsync(null);

        // An unchanged copy is scored once, however often it is checked.
        await practiceController.Received(1).BuildResultAsync("TEXT");
        await practiceController.Received(1).BuildResultAsync("TEST");
        await resultWindowService.Received(2).ShowPracticeResultAsync(wrong);
        await statisticsService.Received(1).SaveAsync(
            Arg.Is<PracticeResultStatisticsRecord>(record => record.ErrorCount == 0), Arg.Any<CancellationToken>());
        practiceController.Received(1).RecordSavedResult(corrected);
        practiceController.DidNotReceive().RecordSavedResult(wrong);
    }

    [TestMethod]
    public async Task StartPracticeAsync_ResetsResultSavedStateForTheNewSession()
    {
        var practiceController = CreateController();
        var statisticsService = Substitute.For<IPracticeResultStatisticsService>();
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns(string.Empty);

        var result = new PracticeResult { CharacterCount = 10, ErrorCount = 1, ErrorRatePercent = 10, IsSuccessful = true };
        practiceController.BuildResultAsync("RX").Returns(Task.FromResult(result));
        practiceController.CreateSettingsSnapshot().Returns(CreateConfig("Default", 5, 20, 15));

        var sut = CreateSut(practiceController, statisticsService: statisticsService);
        await sut.StartPracticeAsync();
        sut.ReceivedText = "RX";
        await sut.OpenResultWindowAsync();
        await sut.SaveResultCommand.ExecuteAsync(null);
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null));

        // A new session resets the per-session save state (and clears ReceivedText), so its
        // result can be saved after a check, under a new session ID.
        await sut.StartPracticeAsync();
        Assert.IsFalse(sut.SaveResultCommand.CanExecute(null));
        sut.ReceivedText = "RX";
        await sut.OpenResultWindowAsync();
        Assert.IsTrue(sut.SaveResultCommand.CanExecute(null));
        await sut.SaveResultCommand.ExecuteAsync(null);

        var sessionIds = statisticsService.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IPracticeResultStatisticsService.SaveAsync))
            .Select(call => ((PracticeResultStatisticsRecord)call.GetArguments()[0]!).SessionId)
            .ToArray();
        Assert.HasCount(2, sessionIds);
        Assert.AreNotEqual(sessionIds[0], sessionIds[1]);
    }

    [TestMethod]
    [DataRow(12.0, 10.0, " / SNR 12 dB / QSB 10 dB")]
    [DataRow(12.5, null, " / SNR 12.5 dB")]
    [DataRow(null, 7.0, " / QSB 7 dB")]
    [DataRow(-3.0, null, " / SNR -3 dB")]
    [DataRow(null, null, "")]
    public void NextLevelsText_ShowsOnlyTheLevelsInUse(double? snr, double? qsb, string expected)
    {
        var practiceController = CreateController();
        practiceController.CurrentSnrDb.Returns(snr);
        practiceController.CurrentQsbDepthDb.Returns(qsb);

        var sut = CreateSut(practiceController);

        Assert.AreEqual(expected, sut.NextLevelsText);
    }

    [TestMethod]
    public void RefreshFromAppliedSettings_ReReadsTheLevels()
    {
        var practiceController = CreateController();
        practiceController.CurrentSnrDb.Returns(15.0);
        practiceController.CurrentQsbDepthDb.Returns((double?)null);
        var sut = CreateSut(practiceController);

        practiceController.CurrentSnrDb.Returns((double?)null);
        practiceController.CurrentQsbDepthDb.Returns(4.0);
        sut.RefreshFromAppliedSettings();

        Assert.AreEqual(" / QSB 4 dB", sut.NextLevelsText);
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
        practiceController.LastUsedNoise.Returns(new NoiseSettings());
        practiceController.StartAsync().Returns(Task.CompletedTask);
        practiceController.LastGeneratedText.Returns(string.Empty);
        return practiceController;
    }

    private static PracticeViewModel CreateSut(
        IPracticeController practiceController,
        IPracticeResultWindowService? resultWindowService = null,
        bool revealSentText = true,
        bool revealInLowercase = false,
        IPracticeResultStatisticsService? statisticsService = null,
        IInfoDialogService? infoDialogService = null)
    {
        return new PracticeViewModel(
            practiceController,
            resultWindowService ?? Substitute.For<IPracticeResultWindowService>(),
            CreateConfigService(revealSentText, revealInLowercase),
            statisticsService ?? Substitute.For<IPracticeResultStatisticsService>(),
            Substitute.For<IConfusionObservationExtractor>(),
            infoDialogService ?? Substitute.For<IInfoDialogService>(),
            Substitute.For<ILogger<PracticeViewModel>>());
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
