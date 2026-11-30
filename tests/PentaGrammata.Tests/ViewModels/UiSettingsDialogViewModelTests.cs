using Microsoft.VisualStudio.TestTools.UnitTesting;

using PentaGrammata.Configuration;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class UiSettingsDialogViewModelTests
{
    [TestMethod]
    public void ErrorRateCeiling_IsReadFromAndWrittenToThePreferences()
    {
        var sut = new UiSettingsDialogViewModel(new UiPreferences { ErrorRateCeilingPercent = 40 }, ["Cascadia Mono"]);

        Assert.AreEqual(40d, sut.ErrorRateCeilingPercent);
        sut.ErrorRateCeilingPercent = 75;
        Assert.AreEqual(75d, sut.BuildPreferences().ErrorRateCeilingPercent);
    }

    [TestMethod]
    [DataRow(0d, 5d)]
    [DataRow(250d, 100d)]
    public void BuildPreferences_ClampsTheErrorRateCeiling(double entered, double expected)
    {
        var sut = new UiSettingsDialogViewModel(new UiPreferences(), ["Cascadia Mono"]) { ErrorRateCeilingPercent = entered };

        Assert.AreEqual(expected, sut.BuildPreferences().ErrorRateCeilingPercent);
    }

    [TestMethod]
    public void NewPreferences_DefaultTheCeilingTo25()
    {
        Assert.AreEqual(25d, new UiPreferences().ErrorRateCeilingPercent);
    }
}
