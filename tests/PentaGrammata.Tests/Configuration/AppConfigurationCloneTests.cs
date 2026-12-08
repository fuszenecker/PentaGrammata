using PentaGrammata.Configuration;

namespace PentaGrammata.Tests.Configuration;

[TestClass]
public sealed class AppConfigurationCloneTests
{
    [TestMethod]
    public void Clone_CopiesAllScalarValues()
    {
        var original = CreateSample();

        var clone = original.Clone();

        Assert.AreEqual(original.Practice.DefaultDurationMins, clone.Practice.DefaultDurationMins);
        Assert.AreEqual(original.Practice.CharacterWpm, clone.Practice.CharacterWpm);
        Assert.AreEqual(original.Practice.AverageWpm, clone.Practice.AverageWpm);
        Assert.AreEqual(original.Practice.DefaultCharacterSet, clone.Practice.DefaultCharacterSet);
        Assert.AreEqual(original.Practice.ErrorThreshold, clone.Practice.ErrorThreshold);
        Assert.AreEqual(original.Practice.CustomText, clone.Practice.CustomText);
        Assert.AreEqual(original.Practice.AutoAdjustWpm, clone.Practice.AutoAdjustWpm);
        Assert.AreEqual(original.Practice.AutoAdjustWindowSize, clone.Practice.AutoAdjustWindowSize);
        Assert.AreEqual(original.Practice.AutoAdjustSnr, clone.Practice.AutoAdjustSnr);
        Assert.AreEqual(original.Practice.AutoAdjustSnrStepDb, clone.Practice.AutoAdjustSnrStepDb);
        Assert.AreEqual(original.Practice.AutoAdjustQsb, clone.Practice.AutoAdjustQsb);
        Assert.AreEqual(original.Practice.AutoAdjustQsbStepDb, clone.Practice.AutoAdjustQsbStepDb);
        Assert.AreEqual(original.UiPreferences.Analytics.ConfusionsHalfLifeDays, clone.UiPreferences.Analytics.ConfusionsHalfLifeDays);
        Assert.AreEqual(original.Audio.SampleRate, clone.Audio.SampleRate);
        Assert.AreEqual(original.Audio.Frequency, clone.Audio.Frequency);
        Assert.AreEqual(original.Audio.VolumeDb, clone.Audio.VolumeDb);
        Assert.AreEqual(original.Audio.BeepRampMs, clone.Audio.BeepRampMs);
        Assert.AreEqual(original.Audio.Noise.Type, clone.Audio.Noise.Type);
        Assert.AreEqual(original.Audio.Noise.LevelDb, clone.Audio.Noise.LevelDb);
        Assert.AreEqual(original.Audio.Noise.BandwidthHz, clone.Audio.Noise.BandwidthHz);
        Assert.AreEqual(original.Audio.Noise.AgcEnabled, clone.Audio.Noise.AgcEnabled);
        Assert.AreEqual(original.Audio.Noise.AgcDelaySeconds, clone.Audio.Noise.AgcDelaySeconds);
        Assert.AreEqual(original.Audio.Noise.AgcMaxGainDb, clone.Audio.Noise.AgcMaxGainDb);
        Assert.AreEqual(original.Audio.Noise.ApfEnabled, clone.Audio.Noise.ApfEnabled);
        Assert.AreEqual(original.Audio.Noise.ApfBandwidthHz, clone.Audio.Noise.ApfBandwidthHz);
        Assert.AreEqual(original.Audio.Noise.ApfPeakGainDb, clone.Audio.Noise.ApfPeakGainDb);
        Assert.AreEqual(original.Audio.Noise.QsbEnabled, clone.Audio.Noise.QsbEnabled);
        Assert.AreEqual(original.Audio.Noise.QsbDepthDb, clone.Audio.Noise.QsbDepthDb);
        Assert.AreEqual(original.Audio.Noise.QsbPeriodSeconds, clone.Audio.Noise.QsbPeriodSeconds);
        Assert.AreEqual(original.UiPreferences.Practice.ReceivedTextFontFamily, clone.UiPreferences.Practice.ReceivedTextFontFamily);
        Assert.AreEqual(original.UiPreferences.Practice.ReceivedTextFontSize, clone.UiPreferences.Practice.ReceivedTextFontSize);
        Assert.AreEqual(original.UiPreferences.Practice.RevealSentTextAfterPractice, clone.UiPreferences.Practice.RevealSentTextAfterPractice);
        Assert.AreEqual(original.UiPreferences.Practice.RevealSentTextInLowercase, clone.UiPreferences.Practice.RevealSentTextInLowercase);
        Assert.AreEqual(original.UiPreferences.Trends.ErrorRateCeilingPercent, clone.UiPreferences.Trends.ErrorRateCeilingPercent);
        CollectionAssert.AreEqual(original.UiPreferences.SuppressedDialogs, clone.UiPreferences.SuppressedDialogs);
        CollectionAssert.AreEqual(
            new[] { "Default" },
            new List<string>(clone.CharacterSets.Keys));
        Assert.AreEqual("ABCDE", clone.CharacterSets["Default"]);
    }

    [TestMethod]
    public void Clone_ProducesIndependentNestedInstances()
    {
        var original = CreateSample();

        var clone = original.Clone();

        Assert.AreNotSame(original.Practice, clone.Practice);
        Assert.AreNotSame(original.UiPreferences.Analytics, clone.UiPreferences.Analytics);
        Assert.AreNotSame(original.Audio, clone.Audio);
        Assert.AreNotSame(original.Audio.Noise, clone.Audio.Noise);
        Assert.AreNotSame(original.UiPreferences, clone.UiPreferences);
        Assert.AreNotSame(original.CharacterSets, clone.CharacterSets);
        Assert.AreNotSame(original.UiPreferences.SuppressedDialogs, clone.UiPreferences.SuppressedDialogs);
    }

    [TestMethod]
    public void Clone_MutatingCloneDoesNotAffectOriginalCollections()
    {
        var original = CreateSample();
        var clone = original.Clone();

        clone.CharacterSets["Extra"] = "XYZ";
        clone.CharacterSets["Default"] = "CHANGED";
        clone.UiPreferences.SuppressedDialogs.Add("AnotherDialog");
        clone.Practice.CharacterWpm = 99;
        clone.UiPreferences.Analytics.ConfusionsHalfLifeDays = 99;

        Assert.HasCount(1, original.CharacterSets);
        Assert.AreEqual("ABCDE", original.CharacterSets["Default"]);
        CollectionAssert.AreEqual(new[] { "ResultsSaved" }, original.UiPreferences.SuppressedDialogs);
        Assert.AreEqual(20, original.Practice.CharacterWpm);
        Assert.AreEqual(7, original.UiPreferences.Analytics.ConfusionsHalfLifeDays);
    }

    [TestMethod]
    public void Clone_IncludesTheReceivedTextSettingsAndTrends()
    {
        // Regression guard: an earlier hand-written snapshot dropped UiPreferences.
        var original = CreateSample();
        original.UiPreferences.Practice.ReceivedTextFontFamily = "Ubuntu Mono";
        original.UiPreferences.Practice.ReceivedTextFontSize = 42.0;
        original.UiPreferences.Practice.RevealSentTextAfterPractice = false;
        original.UiPreferences.Practice.RevealSentTextInLowercase = false;

        var clone = original.Clone();

        Assert.AreEqual("Ubuntu Mono", clone.UiPreferences.Practice.ReceivedTextFontFamily);
        Assert.AreEqual(42.0, clone.UiPreferences.Practice.ReceivedTextFontSize);
        Assert.IsFalse(clone.UiPreferences.Practice.RevealSentTextAfterPractice);
        Assert.IsFalse(clone.UiPreferences.Practice.RevealSentTextInLowercase);
        Assert.AreNotSame(original.UiPreferences.Practice, clone.UiPreferences.Practice);
        Assert.AreNotSame(original.UiPreferences.Trends, clone.UiPreferences.Trends);
        Assert.IsTrue(original.UiPreferences.Trends.ValueEquals(clone.UiPreferences.Trends));
    }

    private static AppConfiguration CreateSample()
    {
        return new AppConfiguration
        {
            Practice = new Practice
            {
                DefaultDurationMins = 5,
                CharacterWpm = 20,
                AverageWpm = 15,
                DefaultCharacterSet = "Default",
                ErrorThreshold = 10,
                CustomText = "CQ CQ DE HA5XYZ",
                AutoAdjustWpm = true,
                AutoAdjustWindowSize = 7,
                AutoAdjustSnr = true,
                AutoAdjustSnrStepDb = 2.5,
                AutoAdjustQsb = true,
                AutoAdjustQsbStepDb = 3.5,
            },
            Audio = new Audio
            {
                SampleRate = 44100,
                Frequency = 523.25,
                VolumeDb = -3,
                BeepRampMs = 4,
                Noise = new NoiseSettings
                {
                    Type = NoiseType.Pink,
                    LevelDb = -12.5,
                    BandwidthHz = 400,
                    AgcEnabled = false,
                    AgcDelaySeconds = 0.8,
                    AgcMaxGainDb = 24.0,
                    ApfEnabled = false,
                    ApfBandwidthHz = 90,
                    ApfPeakGainDb = -6,
                    QsbEnabled = true,
                    QsbDepthDb = 13,
                    QsbPeriodSeconds = 2.5,
                },
            },
            CharacterSets = new CharacterSets
            {
                ["Default"] = "ABCDE",
            },
            UiPreferences = new UiPreferences
            {
                SuppressedDialogs = { "ResultsSaved" },
                Trends = new TrendsPreferences { ErrorRateCeilingPercent = 40.0, VisibleDays = 7, ShowSnr = false },
                Analytics = new Analytics { ConfusionsHalfLifeDays = 7 },
                Practice = new PracticePreferences
                {
                    ReceivedTextFontFamily = "Cascadia Mono",
                    ReceivedTextFontSize = 20.0,
                    RevealSentTextAfterPractice = true,
                    RevealSentTextInLowercase = true,
                },
            },
        };
    }

    [TestMethod]
    public void Clone_CopiesTopicSettingsIntoIndependentLists()
    {
        var original = new AppConfiguration
        {
            Practice = new Practice { Topic = PracticeTopic.Mixed, ShuffleCustomText = true },
            Topics = new Topics { CallsignPatternsEmea = ["HA#xyz"], CallsignPatternsGlobal = ["W#xy"], Cities = ["WIEN"], Names = ["LACI"], Abbreviations = ["QRZ"] },
        };

        var clone = original.Clone();
        clone.Topics.Cities.Add("ROMA");

        Assert.AreEqual(PracticeTopic.Mixed, clone.Practice.Topic);
        Assert.IsTrue(clone.Practice.ShuffleCustomText);
        CollectionAssert.AreEqual(new[] { "HA#xyz" }, clone.Topics.CallsignPatternsEmea);
        CollectionAssert.AreEqual(new[] { "W#xy" }, clone.Topics.CallsignPatternsGlobal);
        CollectionAssert.AreEqual(new[] { "LACI" }, clone.Topics.Names);
        CollectionAssert.AreEqual(new[] { "QRZ" }, clone.Topics.Abbreviations);
        CollectionAssert.AreEqual(new[] { "WIEN" }, original.Topics.Cities);
    }
}
