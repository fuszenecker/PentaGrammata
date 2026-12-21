using System.Text.Json;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PentaGrammata.Configuration;
using PentaGrammata.Interfaces;
using PentaGrammata.ViewModels;
using PentaGrammata.Views;
using PentaGrammata.Stores;
using Promptuarium.Serializer;

namespace PentaGrammata.Tests.Headless;

public sealed partial class UserJourneyScenarios
{
    public static IEnumerable<object[]> ReceiverCombinations()
    {
        foreach (var noise in Enum.GetValues<NoiseType>())
        foreach (var agc in new[] { false, true })
        foreach (var apf in new[] { false, true })
        foreach (var qsb in new[] { false, true })
            yield return [noise, agc, apf, qsb];
    }

    [TestMethod]
    [DynamicData(nameof(ReceiverCombinations))]
    public Task UserPracticesWithEachReceiverToggleCombination(NoiseType noise, bool agc, bool apf, bool qsb) => Run(async app =>
    {
        var settings = await Settings(app);
        ScenarioDesktop.Tab(settings, ScenarioDesktop.NoiseTab);
        var noiseChoice = ScenarioDesktop.Tip<ComboBox>(settings, "Background noise added");
        // Configure the receiver before turning noise off: values must survive disabled controls.
        noiseChoice.SelectedItem = NoiseType.Gaussian;
        var checks = ScenarioDesktop.Controls<CheckBox>(settings).ToArray();
        checks.Single(c => Equals(c.Content, "AGC enabled")).IsChecked = agc;
        checks.Single(c => Equals(c.Content, "APF enabled")).IsChecked = apf;
        checks.Single(c => Equals(c.Content, "QSB enabled")).IsChecked = qsb;
        noiseChoice.SelectedItem = noise;
        Assert.AreEqual(noise != NoiseType.None && agc,
            ScenarioDesktop.Tip<NumericUpDown>(settings, "AGC release").IsEffectivelyEnabled);
        Assert.AreEqual(noise != NoiseType.None && apf,
            ScenarioDesktop.Tip<NumericUpDown>(settings, "Width of the audio peak").IsEffectivelyEnabled);
        Assert.AreEqual(qsb, ScenarioDesktop.Tip<NumericUpDown>(settings, "Deepest fade").IsEffectivelyEnabled);
        Assert.AreEqual(qsb, ScenarioDesktop.Tip<NumericUpDown>(settings, "Seconds per fade").IsEffectivelyEnabled);
        await ApplySettings(app, settings);
        await ScoreAndSave(app, "E");
        Assert.IsTrue(app.Audio.Samples.Any(s => s != 0));
        var record = (await app.Services.GetRequiredService<IPracticeResultStatisticsService>().GetStatisticsRecordsAsync()).Single();
        Assert.AreEqual(noise, record.NoiseType);
        Assert.AreEqual(agc, record.AgcEnabled);
        Assert.AreEqual(apf, record.ApfEnabled);
        Assert.AreEqual(qsb, record.QsbEnabled);
        settings = await Settings(app);
        ScenarioDesktop.Tab(settings, ScenarioDesktop.NoiseTab);
        checks = ScenarioDesktop.Controls<CheckBox>(settings).ToArray();
        Assert.AreEqual(agc, checks.Single(c => Equals(c.Content, "AGC enabled")).IsChecked);
        Assert.AreEqual(apf, checks.Single(c => Equals(c.Content, "APF enabled")).IsChecked);
        Assert.AreEqual(qsb, checks.Single(c => Equals(c.Content, "QSB enabled")).IsChecked);
        ScenarioDesktop.Click(settings, "Cancel");
    }, c => c.Practice.CustomText = "E");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task UserCanRetryClosingAnalysisAfterSettingsCannotBeSaved(bool confusions) => Run(async app =>
    {
        app.Menu(confusions ? "_Confusions" : "C_orrelation");
        Window dialog = confusions ? await app.Dialog<ConfusionsDialog>() : await app.Dialog<CorrelationDialog>();
        ScenarioDesktop.Controls<NumericUpDown>(dialog).Single().Value = 31;
        // Changing the value starts a background save; let it land before the settings file is
        // swapped for a directory, or it can recreate the file in between (seen on CI).
        await app.Configuration.FlushAsync();
        var path = Path.Combine(app.DirectoryPath, "settings.prmt");
        var original = File.ReadAllBytes(path);
        File.Delete(path);
        Directory.CreateDirectory(path);
        try
        {
            ScenarioDesktop.Click(dialog, "Close");
            await ScenarioDesktop.Until(() => confusions
                ? !((ConfusionsDialogViewModel)dialog.DataContext!).CloseCommand.IsRunning
                : !((CorrelationDialogViewModel)dialog.DataContext!).CloseCommand.IsRunning, "report analysis save failure");
            Assert.IsTrue(dialog.IsVisible);
            var message = confusions ? ((ConfusionsDialogViewModel)dialog.DataContext!).SummaryText
                : ((CorrelationDialogViewModel)dialog.DataContext!).StatusText;
            StringAssert.StartsWith(message, "Could not save settings:");
            Assert.IsTrue(ScenarioDesktop.Controls<TextBlock>(dialog).Any(t => t.Text == message && t.IsVisible));
        }
        finally
        {
            Directory.Delete(path);
            File.WriteAllBytes(path, original);
        }
        ScenarioDesktop.Click(dialog, "Close");
        await ScenarioDesktop.Until(() => !dialog.IsVisible, "retry closing analysis");
        var persisted = PromptuariumSerializer.Deserialize<AppConfiguration>(File.ReadAllBytes(path), ConfigurationFormat.Options)!;
        Assert.AreEqual(31d, confusions ? persisted.UiPreferences.Analytics.ConfusionsHalfLifeDays : persisted.UiPreferences.Analytics.CorrelationWindowDays);
    });

    [TestMethod]
    public Task UserRetriesCreatingAConfusionPaletteAfterSettingsCannotBeSaved() => Run(async app =>
    {
        await ScoreAndSave(app, "TEXT");
        app.Menu("_Confusions");
        var dialog = await app.Dialog<ConfusionsDialog>();
        var vm = (ConfusionsDialogViewModel)dialog.DataContext!;
        await app.Configuration.FlushAsync();
        var path = Path.Combine(app.DirectoryPath, "settings.prmt");
        var original = File.ReadAllBytes(path);
        File.Delete(path);
        Directory.CreateDirectory(path);
        try
        {
            ScenarioDesktop.Click(dialog, "Practice confusions");
            await ScenarioDesktop.Until(() => !vm.PracticeConfusionsCommand.IsRunning, "report palette save failure");
            Assert.IsTrue(dialog.IsVisible);
            StringAssert.StartsWith(vm.SummaryText, "Could not save settings:");
        }
        finally
        {
            Directory.Delete(path);
            File.WriteAllBytes(path, original);
        }
        ScenarioDesktop.Click(dialog, "Practice confusions");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenConfusionsCommand.IsRunning, "retry creating confusion palette");
        Assert.AreEqual("Practice confusions", app.CharacterSetBox.SelectedItem);
        var persisted = PromptuariumSerializer.Deserialize<AppConfiguration>(File.ReadAllBytes(path), ConfigurationFormat.Options)!;
        Assert.AreEqual("Practice confusions", persisted.Practice.DefaultCharacterSet);
        Assert.IsNotEmpty(persisted.CharacterSets["Practice confusions"]);
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task UserClosesEditedSettingsFromTheTitleBarWithoutApplyingThem(bool ui) => Run(async app =>
    {
        if (ui)
        {
            app.Menu("_UI settings");
            var dialog = await app.Dialog<UiSettingsDialog>();
            ScenarioDesktop.Controls<NumericUpDown>(dialog).First().Value = 72;
            dialog.Close();
            await ScenarioDesktop.Until(() => !app.ViewModel.OpenUiSettingsCommand.IsRunning, "cancel display edits via title bar");
            Assert.AreNotEqual(72d, app.Main.FindControl<TextBox>("ReceivedTextBox")!.FontSize);
        }
        else
        {
            var dialog = await Settings(app);
            ScenarioDesktop.Text(dialog, ScenarioDesktop.CustomText(dialog), "CHANGED");
            dialog.Close();
            await ScenarioDesktop.Until(() => !app.ViewModel.OpenSettingsCommand.IsRunning, "cancel Morse edits via title bar");
            Assert.AreEqual("TEST", app.Configuration.Current.Practice.CustomText);
        }
        await app.Practice("TEST");
        var result = await app.Result();
        Assert.AreEqual("0", ((PracticeResultWindowViewModel)result.DataContext!).ErrorsText);
        await app.CloseResult(result);
    });

    [TestMethod]
    [DataRow(5)]
    [DataRow(100)]
    public Task UserSavesTheLowestAndHighestErrorRateAxisCeilingAndTheTrendsChartUsesIt(int ceiling) => Run(async app =>
    {
        app.Menu("_UI settings");
        var dialog = await app.Dialog<UiSettingsDialog>();
        Assert.AreEqual(25m, ScenarioDesktop.Controls<NumericUpDown>(dialog).Last().Value);
        ScenarioDesktop.Controls<NumericUpDown>(dialog).Last().Value = ceiling;
        ScenarioDesktop.Click(dialog, "Save");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenUiSettingsCommand.IsRunning, "save error rate axis ceiling");
        await app.Configuration.FlushAsync();

        var persisted = PromptuariumSerializer.Deserialize<AppConfiguration>(File.ReadAllBytes(Path.Combine(app.DirectoryPath, "settings.prmt")), ConfigurationFormat.Options)!;
        Assert.AreEqual((double)ceiling, persisted.UiPreferences.Trends.ErrorRateCeilingPercent);

        app.Menu("_UI settings");
        dialog = await app.Dialog<UiSettingsDialog>();
        Assert.AreEqual((decimal)ceiling, ScenarioDesktop.Controls<NumericUpDown>(dialog).Last().Value);
        ScenarioDesktop.Click(dialog, "Cancel");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenUiSettingsCommand.IsRunning, "reopen error rate axis ceiling");

        // A session far worse than any ceiling: the axis stretches to the ceiling and stops there.
        await app.Practice("XXXXXXXXXXXXXXXXXXXX");
        var result = await app.Result();
        await app.SaveResult(result);
        app.Menu("_Trends");
        var trends = await app.Dialog<TrendsDialog>();
        await ScenarioDesktop.Until(() => ((TrendsDialogViewModel)trends.DataContext!).Points.Count > 0, "load trends");
        var chart = ScenarioDesktop.Controls<PentaGrammata.Views.Controls.TrendsTimelineChart>(trends).Single();
        Assert.AreEqual((double)ceiling, chart.ErrorRateCeilingPercent);
        Assert.AreEqual((double)ceiling, PentaGrammata.Views.Controls.TrendsTimelineChart.GetPercentScale(chart.Items, chart.ErrorRateCeilingPercent));
        trends.Close();
    });

    [TestMethod]
    public Task UserSeesTheUiSettingsWithoutOverlapAtTheirSmallestSize() => Run(async app =>
    {
        app.Menu("_UI settings");
        var dialog = await app.Dialog<UiSettingsDialog>();
        dialog.Width = dialog.MinWidth;
        dialog.Height = dialog.MinHeight;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        double Top(Control c) => Avalonia.VisualExtensions.TranslatePoint(c, new Avalonia.Point(0, 0), dialog)!.Value.Y;
        double Bottom(Control c) => Top(c) + c.Bounds.Height;
        var groups = ScenarioDesktop.Controls<GroupBox>(dialog).ToArray();
        var text = groups.Single(g => Equals(g.Header, "Text display"));
        var charts = groups.Single(g => Equals(g.Header, "Charts"));
        var save = ScenarioDesktop.Button(dialog, "Save");
        Assert.IsTrue(Bottom(text) <= Top(charts), $"Text display ends at {Bottom(text)}, Charts starts at {Top(charts)}");
        Assert.IsTrue(Bottom(charts) <= Top(save), $"Charts ends at {Bottom(charts)}, Save starts at {Top(save)}");
        Assert.IsTrue(Bottom(save) <= dialog.ClientSize.Height, $"Save ends at {Bottom(save)}, the window is {dialog.ClientSize.Height} high");
        ScenarioDesktop.Click(dialog, "Cancel");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenUiSettingsCommand.IsRunning, "close UI settings");
    });

    [TestMethod]
    [DataRow(6)]
    [DataRow(72)]
    public Task UserSavesTheSmallestAndLargestTextSize(int size) => Run(async app =>
    {
        app.Menu("_UI settings");
        var dialog = await app.Dialog<UiSettingsDialog>();
        ScenarioDesktop.Controls<NumericUpDown>(dialog).First().Value = size;
        ScenarioDesktop.Click(dialog, "Save");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenUiSettingsCommand.IsRunning, "save font size boundary");
        Assert.AreEqual((double)size, app.Main.FindControl<TextBox>("ReceivedTextBox")!.FontSize);
        app.Menu("_UI settings");
        dialog = await app.Dialog<UiSettingsDialog>();
        Assert.AreEqual((decimal)size, ScenarioDesktop.Controls<NumericUpDown>(dialog).First().Value);
        ScenarioDesktop.Click(dialog, "Cancel");
    });

    [TestMethod]
    [DataRow("")]
    [DataRow("# only a comment")]
    [DataRow("Broken=AB")]
    [DataRow(" = AB")]
    [DataRow("Broken = ")]
    public Task UserSeesCharacterSetParserErrorsAndCanRepairTheirEdits(string invalid) => Run(async app =>
    {
        var settings = await Settings(app);
        ScenarioDesktop.Tab(settings, ScenarioDesktop.CharacterSetsTab);
        var editor = ScenarioDesktop.Tip<TextBox>(settings, "Format: name");
        ScenarioDesktop.Text(settings, editor, invalid);
        ScenarioDesktop.Click(settings, "Save");
        var vm = (MorseSettingsDialogViewModel)settings.DataContext!;
        Assert.IsTrue(settings.IsVisible);
        Assert.IsNotEmpty(vm.ErrorMessage);
        Assert.IsTrue(ScenarioDesktop.Controls<TextBlock>(settings).Any(t => t.Text == vm.ErrorMessage && t.IsVisible));
        Assert.IsFalse(app.Configuration.Current.CharacterSets.ContainsKey("Broken"));
        ScenarioDesktop.Text(settings, editor, "# my alphabet\n\nRepaired = KM<ar>\n");
        await ApplySettings(app, settings);
        Assert.AreEqual("Repaired", app.CharacterSetBox.SelectedItem);
        Assert.AreEqual("KM<ar>", app.Configuration.Current.CharacterSets["Repaired"]);
    });

    [TestMethod]
    [DataRow("TEST", " ", 4)]
    [DataRow("TEST CQ", "TEST", 2)]
    [DataRow("TEST", "TEST CQ", 2)]
    [DataRow("<ar>", "<sk>", 1)]
    public Task UserScoresEmptyMissingExtraGroupsAndProsigns(string sent, string copy, int errors) => Run(async app =>
    {
        await app.Practice(copy);
        var result = await app.Result();
        var vm = (PracticeResultWindowViewModel)result.DataContext!;
        Assert.AreEqual(errors.ToString(System.Globalization.CultureInfo.InvariantCulture), vm.ErrorsText);
        Assert.AreEqual(StatusLevel.Error, vm.ResultStatus);
        Assert.IsTrue(ScenarioDesktop.Controls<TextBlock>(result).Any(t => t.Text == vm.ErrorRateText));
        await app.SaveResult(result);
        await app.CloseResult(result);
        var saved = (await app.Services.GetRequiredService<IPracticeResultStatisticsService>().GetStatisticsRecordsAsync()).Single();
        Assert.AreEqual(errors, saved.ErrorCount);
    }, c => c.Practice.CustomText = sent);

    [TestMethod]
    public Task UserTypesTheCopyInTheBundledDmMonoByDefault() => Run(app =>
    {
        var input = app.Main.FindControl<TextBox>("ReceivedTextBox")!;
        Assert.AreEqual("DM Mono", app.Services.GetRequiredService<IConfigurationService>().Current.UiPreferences.Practice.ReceivedTextFontFamily);
        Assert.IsTrue(Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(new Avalonia.Media.Typeface(input.FontFamily), out var glyphs),
            "The bundled font loads from the assets, whether or not the system has it.");
        Assert.AreEqual("DM Mono", glyphs.FamilyName);
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task UserMustEnterACopyBeforeCheckingResults() => Run(async app =>
    {
        Assert.IsFalse(ScenarioDesktop.Button(app.Main, "Check result").IsEffectivelyEnabled);
        await app.Practice("");
        Assert.IsFalse(ScenarioDesktop.Button(app.Main, "Check result").IsEffectivelyEnabled);
        var input = app.Main.FindControl<TextBox>("ReceivedTextBox")!;
        ScenarioDesktop.Text(app.Main, input, "TEST");
        Assert.IsTrue(ScenarioDesktop.Button(app.Main, "Check result").IsEffectivelyEnabled);
        ScenarioDesktop.Text(app.Main, input, "");
        Assert.IsFalse(ScenarioDesktop.Button(app.Main, "Check result").IsEffectivelyEnabled);
        ScenarioDesktop.Text(app.Main, input, "TEST");
        var result = await app.Result();
        await app.CloseResult(result);
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task UserSavesAndReopensEveryReceiverNumericControlAtItsLimits(bool maximum) => Run(async app =>
    {
        var settings = await Settings(app);
        ScenarioDesktop.Tab(settings, ScenarioDesktop.NoiseTab);
        ScenarioDesktop.Tip<ComboBox>(settings, "Background noise added").SelectedItem = NoiseType.Pink;
        foreach (var caption in new[] { "QSB enabled", "AGC enabled", "APF enabled" })
            ScenarioDesktop.Controls<CheckBox>(settings).Single(c => Equals(c.Content, caption)).IsChecked = true;
        var prefixes = new[] { "Deepest fade", "Seconds per fade", "How much louder", "Width of the shared",
            "AGC release", "Maximum amount the AGC", "Width of the audio peak", "How much of the narrow" };
        var expected = new Dictionary<string, decimal>();
        foreach (var prefix in prefixes)
        {
            var control = ScenarioDesktop.Tip<NumericUpDown>(settings, prefix);
            Assert.IsTrue(control.IsEffectivelyEnabled);
            var value = maximum ? control.Maximum : control.Minimum;
            expected[prefix] = value;
            control.Value = value;
        }
        await ApplySettings(app, settings);
        settings = await Settings(app);
        ScenarioDesktop.Tab(settings, ScenarioDesktop.NoiseTab);
        foreach (var prefix in prefixes)
        {
            // The settings are doubles. Since .NET 11 a double converts to decimal exactly (0.01 becomes
            // 0.0100000000000000002...), so compare in the stored type.
            Assert.AreEqual((double)expected[prefix], (double?)ScenarioDesktop.Tip<NumericUpDown>(settings, prefix).Value, prefix);
        }
        ScenarioDesktop.Click(settings, "Cancel");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenSettingsCommand.IsRunning, "close receiver boundary settings");
        await app.Practice("E");
        Assert.IsNotEmpty(app.Audio.Samples);
        var result = await app.Result();
        await app.SaveResult(result);
        await app.CloseResult(result);
        var saved = (await app.Services.GetRequiredService<IPracticeResultStatisticsService>().GetStatisticsRecordsAsync()).Single();
        Assert.AreEqual((double)expected["Deepest fade"], saved.QsbDepthDb);
        Assert.AreEqual((double)expected["Seconds per fade"], saved.QsbPeriodSeconds);
        Assert.AreEqual(-(double)expected["How much louder"], saved.NoiseLevelDb);
        Assert.AreEqual((double)expected["Width of the shared"], saved.NoiseBandwidthHz);
        Assert.AreEqual((double)expected["AGC release"], saved.AgcDelaySeconds);
        Assert.AreEqual((double)expected["Maximum amount the AGC"], saved.AgcMaxGainDb);
        Assert.AreEqual((double)expected["Width of the audio peak"], saved.ApfBandwidthHz);
        Assert.AreEqual((double)expected["How much of the narrow"], saved.ApfPeakGainDb);
    }, c => c.Practice.CustomText = "E");
}
