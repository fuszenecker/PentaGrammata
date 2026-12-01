using Avalonia.Controls;
using Avalonia.Headless;
using PentaGrammata.Interfaces;
using PentaGrammata.ViewModels;
using PentaGrammata.Views;
using Microsoft.Extensions.DependencyInjection;

namespace PentaGrammata.Tests.Headless;

[TestClass, DoNotParallelize]
public sealed class HeadlessAvaloniaTests
{
    private static Task Run(Func<ScenarioDesktop, Task> scenario) => ScenarioRunner.Run(scenario);

    [TestMethod]
    public Task UserSavesFromTheMainWindowOnlyWhatWasChecked() => Run(async app =>
    {
        var save = ScenarioDesktop.Button(app.Main, "Save result");
        Assert.IsFalse(save.IsEffectivelyEnabled);
        await app.Practice("TEXT");
        Assert.IsFalse(save.IsEffectivelyEnabled, "Nothing can be saved before the copy is checked.");
        var result = await app.Result();
        Assert.IsFalse(ScenarioDesktop.Controls<Button>(result).Any(b => Equals(b.Content, "Save results")));
        await app.CloseResult(result);
        Assert.IsFalse(result.IsVisible);
        Assert.IsTrue(save.IsEffectivelyEnabled);
        ScenarioDesktop.Text(app.Main, app.Main.FindControl<TextBox>("ReceivedTextBox")!, "TEST");
        Assert.IsFalse(save.IsEffectivelyEnabled, "A corrected copy must be checked again before it is saved.");
        result = await app.Result();
        await app.SaveResult(result);
        var records = await app.Services.GetRequiredService<IPracticeResultStatisticsService>().GetStatisticsRecordsAsync();
        Assert.AreEqual(0, records.Single().ErrorCount);
    });

    [TestMethod]
    public Task UserCopiesCustomTextSavesAndReopensResults() => Run(async app =>
    {
        await app.Practice("TEST");
        var result = await app.Result();
        var summary = (PracticeResultWindowViewModel)result.DataContext!;
        Assert.AreEqual("0", summary.ErrorsText);
        Assert.AreEqual(StatusLevel.Success, summary.ResultStatus);
        await app.SaveResult(result);
        await app.CloseResult(result);
        result = await app.Result();
        Assert.IsFalse(ScenarioDesktop.Button(app.Main, "Save result").IsEffectivelyEnabled);
        await app.CloseResult(result);
        var records = await app.Services.GetRequiredService<IPracticeResultStatisticsService>().GetStatisticsRecordsAsync();
        Assert.HasCount(1, records);
        Assert.AreEqual(4, records[0].CharacterCount);
        Assert.IsTrue(File.Exists(Path.Combine(app.DirectoryPath, "practice-results.db")));
    });
}
