using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using NSubstitute;

using PentaGrammata.Configuration;
using PentaGrammata.Interfaces;
using PentaGrammata.Models;
using PentaGrammata.Presentation;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class TrendsDialogViewModelTests
{
    private static TrendsDialogViewModel Create(IReadOnlyList<PracticeResultStatisticsRecord> records, TrendsPreferences? preferences = null)
    {
        var statistics = Substitute.For<IPracticeResultStatisticsService>();
        statistics.GetStatisticsRecordsAsync(default).ReturnsForAnyArgs(Task.FromResult(records));
        var dispatcher = Substitute.For<IUiDispatcher>();
        dispatcher.InvokeAsync(Arg.Any<Action>()).Returns(call =>
        {
            call.Arg<Action>()();
            return Task.CompletedTask;
        });

        return new TrendsDialogViewModel(
            statistics,
            Substitute.For<IPracticeStatisticsExporter>(),
            Substitute.For<ITrendsCsvExportService>(),
            dispatcher,
            preferences: preferences);
    }

    [TestMethod]
    public async Task InitializeAsync_SessionWithoutNoise_HasNoSnr()
    {
        var time = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var sut = Create(
        [
            new() { RecordedAt = time, NoiseType = NoiseType.None, NoiseLevelDb = -10 },
            new() { RecordedAt = time.AddHours(1), NoiseType = NoiseType.Gaussian, NoiseLevelDb = -12 },
        ]);

        await sut.InitializeAsync();

        Assert.IsTrue(double.IsNaN(sut.Points[0].NoiseLevelDb));
        Assert.AreEqual(-12, sut.Points[1].NoiseLevelDb);
    }

    [TestMethod]
    public void Preferences_RoundTripThroughTheDialog()
    {
        var prefs = new TrendsPreferences
        {
            VisibleDays = 14,
            ShowCharacterSpeed = false,
            ShowAverageSpeed = true,
            ShowDailySpeedRange = false,
            ShowErrorRate = true,
            ShowErrorThreshold = false,
            ShowSnr = false,
            ShowQsbDepth = true,
        };

        var sut = Create([], prefs);

        Assert.IsFalse(sut.ShowCharacterSeries);
        Assert.IsFalse(sut.ShowNoiseSeries);
        Assert.AreEqual(14, sut.VisibleDays);
        Assert.IsTrue(prefs.ValueEquals(sut.BuildPreferences()));

        sut.ShowNoiseSeries = true;
        sut.VisibleDays = 3;
        var changed = sut.BuildPreferences();
        Assert.IsTrue(changed.ShowSnr);
        Assert.AreEqual(3, changed.VisibleDays);
    }

    [TestMethod]
    public void NoPreferences_ShowsEverythingAndEverySession()
    {
        var sut = Create([]);

        Assert.IsTrue(new TrendsPreferences().ValueEquals(sut.BuildPreferences()));
    }
}
