using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using AppConfig = PentaGrammata.Configuration.AppConfiguration;
using PentaGrammata.Configuration;
using PentaGrammata.Interfaces;
using PentaGrammata.Models;
using PentaGrammata.Services;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class MorseSettingsDialogViewModelTests
{
    [TestMethod]
    public void WpmUnlocked_EnablingLock_SetsAverageWpmToCharacterWpm()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(30, 20, "Default"), validator, Analyzer(), new CharacterSetTextCodec());

        Assert.IsFalse(sut.WpmLocked);
        Assert.AreEqual(30, sut.CharacterWpm);
        Assert.AreEqual(20, sut.AverageWpm);

        sut.WpmLocked = true;

        Assert.AreEqual(30, sut.CharacterWpm);
        Assert.AreEqual(30, sut.AverageWpm);
    }

    [TestMethod]
    public void WpmLocked_ChangingOneWpm_UpdatesTheOther()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 20, "Default"), validator, Analyzer(), new CharacterSetTextCodec());

        Assert.IsTrue(sut.WpmLocked);

        sut.CharacterWpm = 25;
        Assert.AreEqual(25, sut.AverageWpm);

        sut.AverageWpm = 22;
        Assert.AreEqual(22, sut.CharacterWpm);
    }

    [TestMethod]
    public void WpmUnlocked_CharacterWpmDrop_ClampsAverageWpm()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(30, 20, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            AverageWpm = 28,
        };

        Assert.IsFalse(sut.WpmLocked);

        sut.CharacterWpm = 24;

        Assert.AreEqual(24, sut.AverageWpm);
    }

    [TestMethod]
    public void TryBuildSettings_WhenCharacterSetsTextInvalid_ReturnsFalseAndParserError()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CharacterSetsText = "invalid line",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsFalse(success);
        Assert.AreEqual("Character set lines must use Name = Value format.", sut.ErrorMessage);
        Assert.IsNotNull(settings);
        validator.DidNotReceive().TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>());
    }

    [TestMethod]
    public void TryBuildSettings_WhenValidationFails_ReturnsFalseAndValidationError()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = "Validation failed";
                return false;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CharacterSetsText = "Alpha = ABCDE",
        };

        var success = sut.TryBuildSettings(out _);

        Assert.IsFalse(success);
        Assert.AreEqual("Validation failed", sut.ErrorMessage);
    }

    [TestMethod]
    public void TryBuildSettings_WhenValid_ReturnsBuiltConfigWithFallbackDefaultSet()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "MissingDefault"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CharacterWpm = 28,
            AverageWpm = 17,
            SelectedSampleRate = 48000,
            Frequency = 700,
            VolumeDb = -6,
            BeepRampMs = 8,
            ErrorThreshold = 12.5,
            CharacterSetsText = "Alpha = ABCDE\nBeta = FGHIJ",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsTrue(success);
        Assert.AreEqual(string.Empty, sut.ErrorMessage);
        Assert.AreEqual(28, settings.Practice.CharacterWpm);
        Assert.AreEqual(17, settings.Practice.AverageWpm);
        Assert.AreEqual(48000, settings.Audio.SampleRate);
        Assert.AreEqual(700, settings.Audio.Frequency);
        Assert.AreEqual(-6, settings.Audio.VolumeDb);
        Assert.AreEqual(8, settings.Audio.BeepRampMs);
        Assert.AreEqual(12.5, settings.Practice.ErrorThreshold);
        Assert.AreEqual("Alpha", settings.Practice.DefaultCharacterSet);
        Assert.HasCount(2, settings.CharacterSets);
    }

    [TestMethod]
    public void TryBuildSettings_CarriesNoiseSettingsThrough()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            SelectedNoiseType = NoiseType.Pink,
            NoiseSnrDb = 14,
            NoiseBandwidthHz = 250,
            AgcEnabled = false,
            AgcDelaySeconds = 0.6,
            ApfEnabled = false,
            ApfBandwidthHz = 100,
            ApfPeakGainDb = -2,
            QsbEnabled = true,
            QsbDepthDb = 12,
            QsbPeriodSeconds = 3.5,
            CharacterSetsText = "Default = ABCDE",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsTrue(success);
        Assert.AreEqual(NoiseType.Pink, settings.Audio.Noise.Type);
        // SNR of +14 dB is stored as a noise level 14 dB below the signal.
        Assert.AreEqual(-14, settings.Audio.Noise.LevelDb);
        Assert.AreEqual(250, settings.Audio.Noise.BandwidthHz);
        Assert.IsFalse(settings.Audio.Noise.AgcEnabled);
        Assert.AreEqual(0.6, settings.Audio.Noise.AgcDelaySeconds);
        Assert.IsFalse(settings.Audio.Noise.ApfEnabled);
        Assert.AreEqual(100, settings.Audio.Noise.ApfBandwidthHz);
        Assert.AreEqual(-2, settings.Audio.Noise.ApfPeakGainDb);
        Assert.IsTrue(settings.Audio.Noise.QsbEnabled);
        Assert.AreEqual(12, settings.Audio.Noise.QsbDepthDb);
        Assert.AreEqual(3.5, settings.Audio.Noise.QsbPeriodSeconds);
    }

    [TestMethod]
    public void Constructor_ReadsNoiseSettingsFromConfig()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var config = CreateConfig(20, 15, "Default");
        config.Audio.Noise = new NoiseSettings
        {
            Type = NoiseType.Uniform,
            LevelDb = -5,
            BandwidthHz = 600,
            AgcEnabled = false,
            AgcDelaySeconds = 0.25,
            ApfEnabled = false,
            ApfBandwidthHz = 150,
            ApfPeakGainDb = -1,
            QsbEnabled = true,
            QsbDepthDb = 17,
            QsbPeriodSeconds = 7.25,
        };

        var sut = new MorseSettingsDialogViewModel(config, validator, Analyzer(), new CharacterSetTextCodec());

        Assert.AreEqual(NoiseType.Uniform, sut.SelectedNoiseType);
        // Config stores level -5 dB rel. signal, shown to the user as a +5 dB SNR.
        Assert.AreEqual(5, sut.NoiseSnrDb);
        Assert.AreEqual(600, sut.NoiseBandwidthHz);
        Assert.IsFalse(sut.AgcEnabled);
        Assert.AreEqual(0.25, sut.AgcDelaySeconds);
        Assert.IsFalse(sut.ApfEnabled);
        Assert.AreEqual(150, sut.ApfBandwidthHz);
        Assert.AreEqual(-1, sut.ApfPeakGainDb);
        Assert.IsTrue(sut.QsbEnabled);
        Assert.AreEqual(17, sut.QsbDepthDb);
        Assert.AreEqual(7.25, sut.QsbPeriodSeconds);
    }

    [TestMethod]
    public void TryBuildSettings_QsbDefaultsToDisabledWithHouseDefaults()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CharacterSetsText = "Default = ABCDE",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsTrue(success);
        Assert.IsFalse(sut.QsbEnabled);
        Assert.IsFalse(settings.Audio.Noise.QsbEnabled);
        Assert.AreEqual(10, settings.Audio.Noise.QsbDepthDb);
        Assert.AreEqual(5, settings.Audio.Noise.QsbPeriodSeconds);
    }

    [TestMethod]
    public void Constructor_ReadsCustomTextFromConfig()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var config = CreateConfig(20, 15, "Default");
        config.Practice.CustomText = "CQ CQ DE HA5XYZ";

        var sut = new MorseSettingsDialogViewModel(config, validator, Analyzer(), new CharacterSetTextCodec());

        Assert.AreEqual("CQ CQ DE HA5XYZ", sut.CustomText);
    }

    [TestMethod]
    public void Constructor_ReadsAutoAdjustSettingsFromConfig()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var config = CreateConfig(20, 15, "Default");
        config.Practice.AutoAdjustWpm = true;
        config.Practice.AutoAdjustWindowSize = 8;
        config.Practice.AutoAdjustSnr = true;
        config.Practice.AutoAdjustSnrStepDb = 2.5;
        config.Practice.AutoAdjustQsb = true;
        config.Practice.AutoAdjustQsbStepDb = 1.5;

        var sut = new MorseSettingsDialogViewModel(config, validator, Analyzer(), new CharacterSetTextCodec());

        Assert.IsTrue(sut.AutoAdjustWpm);
        Assert.AreEqual(8, sut.AutoAdjustWindowSize);
        Assert.IsTrue(sut.AutoAdjustSnr);
        Assert.AreEqual(2.5, sut.AutoAdjustSnrStepDb);
        Assert.IsTrue(sut.AutoAdjustQsb);
        Assert.AreEqual(1.5, sut.AutoAdjustQsbStepDb);
    }

    [TestMethod]
    public void AutoAdjustSnr_IsDisabledWithoutNoise_AndKeepsItsValue()
    {
        var config = CreateConfig(20, 15, "Default");
        config.Audio.Noise.Type = NoiseType.None;
        config.Practice.AutoAdjustSnr = true;

        var sut = new MorseSettingsDialogViewModel(config, Substitute.For<IPracticeSettingsValidator>(), Analyzer(), new CharacterSetTextCodec());
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.IsFalse(sut.CanAutoAdjustSnr);
        Assert.IsFalse(sut.IsAutoAdjustSnrStepEnabled);
        Assert.IsTrue(sut.AutoAdjustSnr);

        sut.SelectedNoiseType = NoiseType.Pink;

        Assert.IsTrue(sut.CanAutoAdjustSnr);
        Assert.IsTrue(sut.IsAutoAdjustSnrStepEnabled);
        CollectionAssert.Contains(changed, nameof(MorseSettingsDialogViewModel.CanAutoAdjustSnr));
        CollectionAssert.Contains(changed, nameof(MorseSettingsDialogViewModel.IsAutoAdjustSnrStepEnabled));

        sut.AutoAdjustSnr = false;

        Assert.IsTrue(sut.CanAutoAdjustSnr);
        Assert.IsFalse(sut.IsAutoAdjustSnrStepEnabled);
    }

    [TestMethod]
    public void AutoAdjustQsb_IsDisabledWithoutQsb_AndKeepsItsValue()
    {
        var config = CreateConfig(20, 15, "Default");
        config.Audio.Noise.QsbEnabled = false;
        config.Practice.AutoAdjustQsb = true;

        var sut = new MorseSettingsDialogViewModel(config, Substitute.For<IPracticeSettingsValidator>(), Analyzer(), new CharacterSetTextCodec());
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.IsFalse(sut.CanAutoAdjustQsb);
        Assert.IsFalse(sut.IsAutoAdjustQsbStepEnabled);
        Assert.IsTrue(sut.AutoAdjustQsb);

        sut.QsbEnabled = true;

        Assert.IsTrue(sut.CanAutoAdjustQsb);
        Assert.IsTrue(sut.IsAutoAdjustQsbStepEnabled);
        CollectionAssert.Contains(changed, nameof(MorseSettingsDialogViewModel.CanAutoAdjustQsb));
        CollectionAssert.Contains(changed, nameof(MorseSettingsDialogViewModel.IsAutoAdjustQsbStepEnabled));
    }

    [TestMethod]
    public void TryBuildSettings_CarriesAutoAdjustSettingsThrough()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            AutoAdjustWpm = true,
            AutoAdjustWindowSize = 4,
            AutoAdjustSnr = true,
            AutoAdjustSnrStepDb = 3,
            AutoAdjustQsb = true,
            AutoAdjustQsbStepDb = 2,
            CharacterSetsText = "Default = ABCDE",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsTrue(success);
        Assert.IsTrue(settings.Practice.AutoAdjustWpm);
        Assert.AreEqual(4, settings.Practice.AutoAdjustWindowSize);
        Assert.IsTrue(settings.Practice.AutoAdjustSnr);
        Assert.AreEqual(3, settings.Practice.AutoAdjustSnrStepDb);
        Assert.IsTrue(settings.Practice.AutoAdjustQsb);
        Assert.AreEqual(2, settings.Practice.AutoAdjustQsbStepDb);
    }

    [TestMethod]
    public void TryBuildSettings_CarriesTrimmedCustomTextThrough()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CustomText = "  CQ DE HA5XYZ  ",
            CharacterSetsText = "Default = ABCDE",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsTrue(success);
        Assert.AreEqual("CQ DE HA5XYZ", settings.Practice.CustomText);
    }

    [TestMethod]
    public void TryBuildSettings_WhenCustomTextLeftEmpty_YieldsEmptyCustomText()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CharacterSetsText = "Default = ABCDE",
        };

        var success = sut.TryBuildSettings(out var settings);

        Assert.IsTrue(success);
        Assert.AreEqual(string.Empty, settings.Practice.CustomText);
    }

    [TestMethod]
    public void SaveCommand_WhenConfigValid_RaisesCloseRequestedTrue()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>())
            .Returns(callInfo =>
            {
                callInfo[1] = string.Empty;
                return true;
            });

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec())
        {
            CharacterSetsText = "Default = ABCDE",
        };

        bool? closeResult = null;
        sut.CloseRequested += saved => closeResult = saved;

        sut.SaveCommand.Execute(null);

        Assert.IsTrue(closeResult);
    }

    [TestMethod]
    public void CancelCommand_RaisesCloseRequestedFalse()
    {
        var validator = Substitute.For<IPracticeSettingsValidator>();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), validator, Analyzer(), new CharacterSetTextCodec());

        bool? closeResult = null;
        sut.CloseRequested += saved => closeResult = saved;

        sut.CancelCommand.Execute(null);

        Assert.IsFalse(closeResult);
    }

    [TestMethod]
    public async Task Constructor_WithHeadroomToSpare_ShowsNoDistortionWarning()
    {
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), Substitute.For<IPracticeSettingsValidator>(), Analyzer(), new CharacterSetTextCodec());

        await WaitForWarningAsync(sut, warning => warning.Length == 0);
        Assert.AreEqual(string.Empty, sut.DistortionWarning);
    }

    [TestMethod]
    public async Task Constructor_WhenChainClips_ShowsDistortionWarningWithPeakAndShare()
    {
        var analyzer = Analyzer(new AudioHeadroomReport(5.3, 0.024, 6.0));

        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), Substitute.For<IPracticeSettingsValidator>(), analyzer, new CharacterSetTextCodec());

        await WaitForWarningAsync(sut, warning => warning.Contains("+5.3 dB", StringComparison.Ordinal));
        StringAssert.Contains(sut.DistortionWarning, "+5.3 dB");
        StringAssert.Contains(sut.DistortionWarning, "2.4 %");
    }

    [TestMethod]
    public async Task ChangingAnAudioSetting_ReanalyzesHeadroomWithTheNewValue()
    {
        var analyzer = Substitute.For<IAudioHeadroomAnalyzer>();
        analyzer.Analyze(Arg.Any<MorsePlaybackSettings>(), Arg.Any<CancellationToken>()).Returns(new AudioHeadroomReport(-6.0, 0.0, 6.0));
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), Substitute.For<IPracticeSettingsValidator>(), analyzer, new CharacterSetTextCodec());
        await WaitForWarningAsync(sut, warning => warning.Length == 0);

        analyzer.ClearReceivedCalls();
        analyzer.Analyze(Arg.Any<MorsePlaybackSettings>(), Arg.Any<CancellationToken>()).Returns(new AudioHeadroomReport(2.0, 0.5, 6.0));
        sut.VolumeDb = 0;

        await WaitForWarningAsync(sut, warning => warning.Contains("+2 dB", StringComparison.Ordinal));
        analyzer.Received().Analyze(Arg.Is<MorsePlaybackSettings>(s => s.VolumeDb == 0), Arg.Any<CancellationToken>());
        StringAssert.Contains(sut.DistortionWarning, "+2 dB");
    }

    [TestMethod]
    public async Task ChangingANonAudioSetting_DoesNotReanalyzeHeadroom()
    {
        var analyzer = Analyzer();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), Substitute.For<IPracticeSettingsValidator>(), analyzer, new CharacterSetTextCodec());
        await WaitForWarningAsync(sut, warning => warning.Length == 0);

        analyzer.ClearReceivedCalls();
        sut.CustomText = "cq cq";

        analyzer.DidNotReceive().Analyze(Arg.Any<MorsePlaybackSettings>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task HeadroomAnalysis_SeesTheNoiseLevelNegatedFromTheDisplayedSnr()
    {
        // The dialog shows an SNR (higher = cleaner); the chain wants the noise level
        // relative to the signal, which is its negation.
        var analyzer = Analyzer();
        var sut = new MorseSettingsDialogViewModel(CreateConfig(20, 15, "Default"), Substitute.For<IPracticeSettingsValidator>(), analyzer, new CharacterSetTextCodec());
        await WaitForWarningAsync(sut, warning => warning.Length == 0);

        analyzer.ClearReceivedCalls();
        sut.NoiseSnrDb = 12;

        await WaitForWarningAsync(sut, warning => warning.Length == 0);
        analyzer.Received().Analyze(Arg.Is<MorsePlaybackSettings>(s => s.NoiseLevelDb == -12), Arg.Any<CancellationToken>());
    }

    /// <summary>A headroom analyzer that always reports 6 dB of headroom, so no warning shows.</summary>
    [TestMethod]
    public void TopicLists_AreShownOnePerLineAndSavedBackParsed()
    {
        var config = CreateConfig(20, 15, "Default");
        config.Practice.Topic = PracticeTopic.Names;
        config.Practice.ShuffleCustomText = true;
        config.Topics = new Topics
        {
            CallsignPatternsEmea = ["HA#xyz", "DL#xy"],
            CallsignPatternsGlobal = ["W#xy"],
            Cities = ["WIEN", "CAPE TOWN"],
            Names = ["LACI"],
            Abbreviations = ["QRZ"],
        };
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>()).Returns(true);
        var sut = new MorseSettingsDialogViewModel(config, validator, Analyzer(), new CharacterSetTextCodec());

        // The editors show the lists in alphabetical order.
        Assert.AreEqual("DL#xy" + Environment.NewLine + "HA#xyz", sut.CallsignPatternsEmeaText);
        Assert.AreEqual("CAPE TOWN" + Environment.NewLine + "WIEN", sut.CitiesText);
        Assert.IsTrue(sut.ShuffleCustomText);

        sut.CallsignPatternsGlobalText = " VK#xyz \n\nJA#xyz";
        sut.NamesText = "PISTA\nLACI\npista";
        sut.AbbreviationsText = string.Empty;
        sut.ShuffleCustomText = false;

        Assert.IsTrue(sut.TryBuildSettings(out var settings));
        Assert.AreEqual(PracticeTopic.Names, settings.Practice.Topic);
        Assert.IsFalse(settings.Practice.ShuffleCustomText);
        CollectionAssert.AreEqual(new[] { "DL#xy", "HA#xyz" }, settings.Topics.CallsignPatternsEmea);
        CollectionAssert.AreEqual(new[] { "JA#xyz", "VK#xyz" }, settings.Topics.CallsignPatternsGlobal);
        CollectionAssert.AreEqual(new[] { "CAPE TOWN", "WIEN" }, settings.Topics.Cities);
        CollectionAssert.AreEqual(new[] { "LACI", "PISTA" }, settings.Topics.Names);
        Assert.IsEmpty(settings.Topics.Abbreviations);
    }

    [TestMethod]
    public void TopicRepetitions_AreShownAndSavedBack()
    {
        var config = CreateConfig(20, 15, "Default");
        config.Topics.Repetitions = new TopicRepetitions { Names = new(2, 3), CustomText = new(1, 1) };
        var validator = Substitute.For<IPracticeSettingsValidator>();
        validator.TryValidate(Arg.Any<AppConfig>(), out Arg.Any<string>()).Returns(true);
        var sut = new MorseSettingsDialogViewModel(config, validator, Analyzer(), new CharacterSetTextCodec());

        Assert.AreEqual(2, sut.NamesRepetition.Minimum);
        Assert.AreEqual(3, sut.NamesRepetition.Maximum);
        Assert.AreEqual(2, sut.CitiesRepetition.Minimum, "The default of the cities.");

        sut.CustomTextRepetition.Maximum = 4;
        sut.AbbreviationsRepetition.Minimum = 3;

        Assert.IsTrue(sut.TryBuildSettings(out var settings));
        Assert.AreEqual(2, settings.Topics.Repetitions.Names.Minimum);
        Assert.AreEqual(3, settings.Topics.Repetitions.Names.Maximum);
        Assert.AreEqual(1, settings.Topics.Repetitions.CustomText.Minimum);
        Assert.AreEqual(4, settings.Topics.Repetitions.CustomText.Maximum);
        Assert.AreEqual(3, settings.Topics.Repetitions.Abbreviations.Minimum);
        Assert.AreEqual(3, settings.Topics.Repetitions.Abbreviations.Maximum, "Raising the minimum raises the maximum.");
        Assert.AreEqual(2, settings.Topics.Repetitions.CallsignsEmea.Maximum);
    }

    [TestMethod]
    public void RepetitionEditor_KeepsTheMinimumNotAboveTheMaximum()
    {
        var sut = new RepetitionViewModel(new Repetition(2, 2));

        sut.Maximum = 1;
        Assert.AreEqual(1, sut.Minimum);

        sut.Minimum = 5;
        Assert.AreEqual(5, sut.Maximum);
    }

    [TestMethod]
    public void RepetitionEditor_OffersOneToNine_AndStartsFromOnceWithoutASetting()
    {
        var sut = new RepetitionViewModel(null);

        Assert.AreEqual(Repetition.Limit, sut.Limit);
        Assert.AreEqual(9, sut.Limit);
        Assert.AreEqual(1, sut.Minimum);
        Assert.AreEqual(1, sut.Maximum);
        Assert.AreEqual(1, sut.ToRepetition().Maximum);
    }

    [TestMethod]
    public void RepetitionEditor_RaisesPropertyChangedForTheFollowingBound()
    {
        var sut = new RepetitionViewModel(new Repetition(2, 2));
        var changed = new System.Collections.Generic.List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.Minimum = 4;

        CollectionAssert.AreEquivalent(new[] { nameof(RepetitionViewModel.Minimum), nameof(RepetitionViewModel.Maximum) }, changed);
    }

    [TestMethod]
    public void TopicRepetitions_EditsBeforeCancelDoNotTouchTheConfiguration()
    {
        var config = CreateConfig(20, 15, "Default");
        var sut = new MorseSettingsDialogViewModel(config, Substitute.For<IPracticeSettingsValidator>(), Analyzer(), new CharacterSetTextCodec());

        sut.NamesRepetition.Maximum = 7;

        Assert.AreEqual(2, config.Topics.Repetitions.Names.Maximum);
    }

    [TestMethod]
    public void TryBuildSettings_ReportsTopicValidationErrors()
    {
        var config = CreateConfig(20, 15, "Default");
        config.Practice.Topic = PracticeTopic.Cities;
        config.Topics.Cities = ["WIEN"];
        var sut = new MorseSettingsDialogViewModel(config, new PracticeSettingsValidator(), Analyzer(), new CharacterSetTextCodec());

        sut.CitiesText = "  ";

        Assert.IsFalse(sut.TryBuildSettings(out _));
        Assert.AreEqual("The selected topic needs at least one entry in the list of cities.", sut.ErrorMessage);
    }

    private static IAudioHeadroomAnalyzer Analyzer() => Analyzer(new AudioHeadroomReport(-6.0, 0.0, 6.0));

    private static IAudioHeadroomAnalyzer Analyzer(AudioHeadroomReport report)
    {
        var analyzer = Substitute.For<IAudioHeadroomAnalyzer>();
        analyzer.Analyze(Arg.Any<MorsePlaybackSettings>(), Arg.Any<CancellationToken>()).Returns(report);
        return analyzer;
    }

    private static async Task WaitForWarningAsync(MorseSettingsDialogViewModel viewModel, Func<string, bool> predicate)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!predicate(viewModel.DistortionWarning))
        {
            if (DateTime.UtcNow >= deadline)
            {
                Assert.Fail("Headroom warning did not reach the expected state.");
            }

            await Task.Delay(10);
        }
    }

    private static AppConfig CreateConfig(int charWpm, int avgWpm, string defaultSet)
    {
        return new AppConfig
        {
            Practice = new Practice
            {
                DefaultDurationMins = 5,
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
                ["Default"] = "ABCDE",
            },
        };
    }
}
