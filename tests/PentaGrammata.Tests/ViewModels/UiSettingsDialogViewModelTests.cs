using Microsoft.VisualStudio.TestTools.UnitTesting;

using PentaGrammata.Configuration;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class UiSettingsDialogViewModelTests
{
    [TestMethod]
    public void ErrorRateCeiling_IsReadFromAndWrittenToTheTrendsPreferences()
    {
        var sut = new UiSettingsDialogViewModel(new UiPreferences { Trends = new TrendsPreferences { ErrorRateCeilingPercent = 40 } }, ["Cascadia Mono"]);

        Assert.AreEqual(40d, sut.ErrorRateCeilingPercent);
        sut.ErrorRateCeilingPercent = 75;
        Assert.AreEqual(75d, sut.BuildPreferences().Trends.ErrorRateCeilingPercent);
    }

    [TestMethod]
    [DataRow(0d, 5d)]
    [DataRow(250d, 100d)]
    public void BuildPreferences_ClampsTheErrorRateCeiling(double entered, double expected)
    {
        var sut = new UiSettingsDialogViewModel(new UiPreferences(), ["Cascadia Mono"]) { ErrorRateCeilingPercent = entered };

        Assert.AreEqual(expected, sut.BuildPreferences().Trends.ErrorRateCeilingPercent);
    }

    [TestMethod]
    public void BuildPreferences_KeepsWhatTheDialogDoesNotEdit()
    {
        var preferences = new UiPreferences
        {
            SuppressedDialogs = { "ResultsSaved" },
            Trends = new TrendsPreferences { VisibleDays = 7, ShowSnr = false },
        };
        var sut = new UiSettingsDialogViewModel(preferences, ["Cascadia Mono"]) { ReceivedTextFontSize = 30 };

        var built = sut.BuildPreferences();

        CollectionAssert.AreEqual(new[] { "ResultsSaved" }, built.SuppressedDialogs);
        Assert.AreEqual(7d, built.Trends.VisibleDays);
        Assert.IsFalse(built.Trends.ShowSnr);
        Assert.AreEqual(30d, built.Practice.ReceivedTextFontSize);
    }

    [TestMethod]
    public void NewPreferences_DefaultTheCeilingTo25()
    {
        Assert.AreEqual(25d, new TrendsPreferences().ErrorRateCeilingPercent);
    }
}
