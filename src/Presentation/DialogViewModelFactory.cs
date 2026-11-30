using System;
using System.Linq;

using Avalonia.Media;

using AppConfig = PentaGrammata.Configuration.AppConfiguration;
using PentaGrammata.Configuration;
using PentaGrammata.Interfaces;
using PentaGrammata.Models;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Presentation;

public sealed class DialogViewModelFactory : IDialogViewModelFactory
{
    private readonly IPracticeSettingsValidator _settingsValidator;
    private readonly IAudioHeadroomAnalyzer _headroomAnalyzer;
    private readonly ICharacterSetTextCodec _characterSetTextCodec;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IPracticeResultStatisticsService _statisticsService;
    private readonly IPracticeStatisticsExporter _statisticsExporter;
    private readonly ITrendsCsvExportService _trendsCsvExportService;
    private readonly IConfusionAnalysisService _confusionAnalysisService;
    private readonly IConfusionObservationExtractor _confusionExtractor;
    private readonly ICorrelationAnalysisService _correlationAnalysisService;
    private readonly IConfigurationService _configurationService;

    public DialogViewModelFactory(
        IPracticeSettingsValidator settingsValidator,
        IAudioHeadroomAnalyzer headroomAnalyzer,
        ICharacterSetTextCodec characterSetTextCodec,
        IUiDispatcher uiDispatcher,
        IPracticeResultStatisticsService statisticsService,
        IPracticeStatisticsExporter statisticsExporter,
        ITrendsCsvExportService trendsCsvExportService,
        IConfusionAnalysisService confusionAnalysisService,
        IConfusionObservationExtractor confusionExtractor,
        ICorrelationAnalysisService correlationAnalysisService,
        IConfigurationService configurationService)
    {
        _settingsValidator = settingsValidator;
        _headroomAnalyzer = headroomAnalyzer;
        _characterSetTextCodec = characterSetTextCodec;
        _uiDispatcher = uiDispatcher;
        _statisticsService = statisticsService;
        _statisticsExporter = statisticsExporter;
        _trendsCsvExportService = trendsCsvExportService;
        _confusionAnalysisService = confusionAnalysisService;
        _confusionExtractor = confusionExtractor;
        _correlationAnalysisService = correlationAnalysisService;
        _configurationService = configurationService;
    }

    public MorseSettingsDialogViewModel CreateMorseSettings(AppConfig currentSettings)
    {
        return new MorseSettingsDialogViewModel(currentSettings, _settingsValidator, _headroomAnalyzer, _characterSetTextCodec, _uiDispatcher);
    }

    public PracticeResultWindowViewModel CreatePracticeResult(
        PracticeResult result,
        int characterWpm,
        int averageWpm,
        Guid sessionId,
        bool alreadySaved,
        double errorThresholdPercent,
        NoiseSettings noise,
        IInfoDialogService infoDialogService)
    {
        return new PracticeResultWindowViewModel(
            result,
            characterWpm,
            averageWpm,
            sessionId,
            alreadySaved,
            errorThresholdPercent,
            noise,
            _confusionExtractor,
            _statisticsService,
            infoDialogService);
    }

    public UiSettingsDialogViewModel CreateUiSettings(UiPreferences current)
    {
        var availableFonts = FontManager.Current.SystemFonts
            .Select(font => font.Name)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new UiSettingsDialogViewModel(current, availableFonts);
    }

    public AboutWindowViewModel CreateAbout()
    {
        return new AboutWindowViewModel();
    }

    public TrendsDialogViewModel CreateTrends()
    {
        return new TrendsDialogViewModel(
            _statisticsService, _statisticsExporter, _trendsCsvExportService, _uiDispatcher,
            _configurationService.Current.UiPreferences.ErrorRateCeilingPercent);
    }

    public ConfusionsDialogViewModel CreateConfusions()
    {
        return new ConfusionsDialogViewModel(_statisticsService, _configurationService, _confusionAnalysisService, _uiDispatcher);
    }

    public CorrelationDialogViewModel CreateCorrelation()
    {
        return new CorrelationDialogViewModel(_statisticsService, _configurationService, _correlationAnalysisService, _uiDispatcher);
    }

    public ConfirmDialogViewModel CreateConfirm(string title, string message, string confirmButtonText)
    {
        return new ConfirmDialogViewModel(title, message, confirmButtonText);
    }

    public InfoDialogViewModel CreateInfo(string title, string primaryMessage, string detailMessage, bool showDoNotShowAgain, string? detailHeading)
    {
        return new InfoDialogViewModel(title, primaryMessage, detailMessage, showDoNotShowAgain, detailHeading);
    }
}
