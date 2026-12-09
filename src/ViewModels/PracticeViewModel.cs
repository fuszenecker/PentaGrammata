using System;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

using PentaGrammata.Exceptions;
using PentaGrammata.Interfaces;
using PentaGrammata.Configuration;
using PentaGrammata.Models;
using PentaGrammata.Presentation;
using PentaGrammata.Services;

namespace PentaGrammata.ViewModels;

/// <summary>
/// Owns a single practice session: the running/stopped state, the received-text input, the
/// practice timer, the next-session WPM readout, and the start/stop/check/save-result commands.
/// Split out of <see cref="MainWindowViewModel"/> so the session lifecycle has a focused,
/// testable home and the shell view model is left with navigation and dialog orchestration.
/// </summary>
public partial class PracticeViewModel : ViewModelBase
{
    private readonly IPracticeController _practiceController;
    private readonly IPracticeResultWindowService _practiceResultWindowService;
    private readonly IConfigurationService _configurationService;
    private readonly IPracticeResultStatisticsService _statisticsService;
    private readonly IConfusionObservationExtractor _confusionExtractor;
    private readonly IInfoDialogService _infoDialogService;
    private readonly ILogger<PracticeViewModel> _logger;

    private bool hasPracticeStarted;

    // Whether the current session's result has already been saved: a session is saved once,
    // so the save button stays disabled afterwards. Reset when a new session starts.
    private bool _resultSavedForCurrentSession;
    private bool _isSavingResult;
    private Guid _currentSessionId;
    private PracticeResult? _completedResult;
    // The copy _completedResult was scored from: a correction to the received text after
    // checking the result makes the next check score the corrected copy.
    private string? _completedResultReceivedText;
    private AppConfiguration? _completedSettings;

    private CancellationTokenSource? _practiceTimerCancellationTokenSource;

    public IAsyncRelayCommand StartPracticeCommand { get; }
    public IRelayCommand StopPracticeCommand { get; }
    public IAsyncRelayCommand CheckResultCommand { get; }
    public IAsyncRelayCommand SaveResultCommand { get; }

    [ObservableProperty]
    private bool isPracticeRunning;

    // Remains true until StartAsync has fully drained after Stop, so settings cannot
    // change while the player is still winding down the current session.
    [ObservableProperty]
    private bool isPracticeOperationActive;

    [ObservableProperty]
    private string receivedText = string.Empty;

    [ObservableProperty]
    private string timeCounterText = "00:00";

    [ObservableProperty]
    private StatusLevel timeCounterStatus = StatusLevel.Neutral;

    [ObservableProperty]
    private int practiceDuration = 5;

    // WPM the next session will use. Reflects the in-memory dynamic WPM when auto-adjust is
    // on, otherwise the configured WPM. Refreshed after a session is scored (adjustment) and
    // after settings are applied (reset to configured).
    [ObservableProperty]
    private int nextCharacterWpm;

    [ObservableProperty]
    private int nextAverageWpm;

    /// <summary>
    /// The signal-to-noise ratio and QSB depth the next session will use, for the status bar
    /// (" / SNR 12 dB / QSB 10 dB"); a part is left out while its noise or QSB is off.
    /// </summary>
    [ObservableProperty]
    private string nextLevelsText = string.Empty;

    public PracticeViewModel(
        IPracticeController practiceController,
        IPracticeResultWindowService practiceResultWindowService,
        IConfigurationService configurationService,
        IPracticeResultStatisticsService statisticsService,
        IConfusionObservationExtractor confusionExtractor,
        IInfoDialogService infoDialogService,
        ILogger<PracticeViewModel> logger)
    {
        _practiceController = practiceController;
        _practiceResultWindowService = practiceResultWindowService;
        _configurationService = configurationService;
        _statisticsService = statisticsService;
        _confusionExtractor = confusionExtractor;
        _infoDialogService = infoDialogService;
        _logger = logger;

        PracticeDuration = _practiceController.PracticeDurationMins;
        RefreshNextWpm();

        StartPracticeCommand = new AsyncRelayCommand(StartPracticeAsync, CanStartPractice);
        StopPracticeCommand = new RelayCommand(StopPractice, CanStopPractice);
        CheckResultCommand = new AsyncRelayCommand(OpenResultWindowAsync, CanCheckResult);
        SaveResultCommand = new AsyncRelayCommand(SaveResultAsync, CanSaveResult);
        UpdateCommandStates();
    }

    public async Task StartPracticeAsync()
    {
        if (IsPracticeOperationActive)
        {
            return;
        }

        hasPracticeStarted = true;
        IsPracticeRunning = true;
        IsPracticeOperationActive = true;
        _resultSavedForCurrentSession = false;
        _currentSessionId = Guid.NewGuid();
        _completedResult = null;
        _completedResultReceivedText = null;
        _completedSettings = null;
        UpdateCommandStates();
        ReceivedText = string.Empty;
        TimeCounterText = "Starting practice...";
        TimeCounterStatus = StatusLevel.Info;
        _practiceTimerCancellationTokenSource = new CancellationTokenSource();

        var timerTask = RunPracticeTimerAsync(_practiceTimerCancellationTokenSource.Token);

        try
        {
            await _practiceController.StartAsync();
            TimeCounterText = "Practice completed.";
            TimeCounterStatus = StatusLevel.Success;
            if (_configurationService.Current.UiPreferences.Practice.RevealSentTextAfterPractice
                && string.IsNullOrEmpty(ReceivedText))
            {
                var revealedText = PracticeItems.ToPlain(_practiceController.LastGeneratedText);
                ReceivedText = _configurationService.Current.UiPreferences.Practice.RevealSentTextInLowercase
                    ? revealedText.ToLowerInvariant()
                    : revealedText;
            }
        }
        catch (OperationCanceledException)
        {
            TimeCounterText = "Stopped.";
            TimeCounterStatus = StatusLevel.Error;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Practice session failed unexpectedly");
            TimeCounterText = "Practice failed. Check logs for details.";
            TimeCounterStatus = StatusLevel.Error;
        }
        finally
        {
            if (_practiceTimerCancellationTokenSource != null && !_practiceTimerCancellationTokenSource.IsCancellationRequested)
            {
                _practiceTimerCancellationTokenSource.Cancel();
            }

            try
            {
                await timerTask;
            }
            catch (OperationCanceledException)
            {
            }

            IsPracticeRunning = false;
            IsPracticeOperationActive = false;
            UpdateCommandStates();
        }
    }

    public void StopPractice()
    {
        if (!IsPracticeRunning)
        {
            return;
        }

        _practiceController.Stop();

        if (_practiceTimerCancellationTokenSource != null && !_practiceTimerCancellationTokenSource.IsCancellationRequested)
        {
            _practiceTimerCancellationTokenSource.Cancel();
        }

        IsPracticeRunning = false;
        UpdateCommandStates();
        TimeCounterText = "Stopped.";
        TimeCounterStatus = StatusLevel.Error;
    }

    public async Task OpenResultWindowAsync()
    {
        var result = await GetCurrentResultAsync();
        await _practiceResultWindowService.ShowPracticeResultAsync(result);
    }

    // Scores the copy as it stands; an unchanged copy reuses the previous score, a correction
    // is scored again.
    private async Task<PracticeResult> GetCurrentResultAsync()
    {
        if (_completedResult is null || !string.Equals(_completedResultReceivedText, ReceivedText, StringComparison.Ordinal))
        {
            var receivedText = ReceivedText;
            _completedResult = await _practiceController.BuildResultAsync(receivedText);
            _completedResultReceivedText = receivedText;
        }

        _completedSettings ??= _practiceController.CreateSettingsSnapshot();
        return _completedResult;
    }

    /// <summary>
    /// Scores the copy as it stands and saves the result of the current session to the
    /// statistics database, once per session. Checking the result first is not needed.
    /// </summary>
    public async Task SaveResultAsync()
    {
        if (!CanSaveResult())
        {
            return;
        }

        _isSavingResult = true;
        UpdateCommandStates();
        try
        {
            var result = await GetCurrentResultAsync();
            await _statisticsService.SaveAsync(CreateStatisticsRecord(result));
            _resultSavedForCurrentSession = true;
            // Saving is what moves the auto-adjusted speed and levels; refresh the status-bar readout.
            _practiceController.RecordSavedResult(result);
            RefreshNextWpm();
            await _infoDialogService.ShowInfoAsync(
                "Results saved",
                $"Statistics were saved to:\n{_statisticsService.DatabasePath}",
                "ResultsSaved",
                detailHeading: "Database location");
        }
        catch (StatisticsStoreException ex)
        {
            // Surface the underlying cause (e.g. "Database is locked") rather than the
            // generic wrapper message, without leaking the storage exception type.
            var detail = ex.InnerException?.Message ?? ex.Message;
            await _infoDialogService.ShowInfoAsync(
                "Save failed",
                $"Could not save statistics:\n{detail}");
        }
        finally
        {
            _isSavingResult = false;
            UpdateCommandStates();
        }
    }

    // The WPM and receiver settings recorded are the ones actually used during the session
    // (the dynamic values when auto-adjust is on), not the configured starting point.
    private PracticeResultStatisticsRecord CreateStatisticsRecord(PracticeResult result)
    {
        var settings = _completedSettings ??= _practiceController.CreateSettingsSnapshot();
        var noise = _practiceController.LastUsedNoise;
        // UTC so the recorded timestamp is consistent with the UTC basis used for confusion
        // half-life decay, regardless of the user's locale.
        var recordedAt = DateTimeOffset.UtcNow;
        return new PracticeResultStatisticsRecord
        {
            SessionId = _currentSessionId,
            RecordedAt = recordedAt,
            CharacterWpm = _practiceController.LastUsedCharacterWpm,
            AverageWpm = _practiceController.LastUsedAverageWpm,
            CharacterCount = result.CharacterCount,
            ErrorCount = result.ErrorCount,
            ErrorRatePercent = result.ErrorRatePercent,
            ErrorThresholdPercent = settings.Practice.ErrorThreshold,
            QsbEnabled = noise.QsbEnabled,
            QsbDepthDb = noise.QsbDepthDb,
            QsbPeriodSeconds = noise.QsbPeriodSeconds,
            NoiseType = noise.Type,
            NoiseLevelDb = noise.LevelDb,
            NoiseBandwidthHz = noise.BandwidthHz,
            AgcEnabled = noise.AgcEnabled,
            AgcDelaySeconds = noise.AgcDelaySeconds,
            AgcMaxGainDb = noise.AgcMaxGainDb,
            ApfEnabled = noise.ApfEnabled,
            ApfBandwidthHz = noise.ApfBandwidthHz,
            ApfPeakGainDb = noise.ApfPeakGainDb,
            Confusions = _confusionExtractor.Extract(result.Rows, recordedAt)
        };
    }

    /// <summary>
    /// Re-reads the next-session WPM from the controller so the status bar reflects the
    /// current dynamic WPM (after an adjustment or a settings reset).
    /// </summary>
    private void RefreshNextWpm()
    {
        NextCharacterWpm = _practiceController.CurrentCharacterWpm;
        NextAverageWpm = _practiceController.CurrentAverageWpm;
        var levels = new System.Text.StringBuilder();
        if (_practiceController.CurrentSnrDb is { } snr)
        {
            levels.Append(System.Globalization.CultureInfo.InvariantCulture, $" / SNR {snr:0.#} dB");
        }

        if (_practiceController.CurrentQsbDepthDb is { } depth)
        {
            levels.Append(System.Globalization.CultureInfo.InvariantCulture, $" / QSB {depth:0.#} dB");
        }

        NextLevelsText = levels.ToString();
    }

    /// <summary>
    /// Called by the shell after settings are applied: refreshes the practice-duration value
    /// and the next-session WPM readout (applying settings resets the dynamic WPM to the
    /// configured values).
    /// </summary>
    public void RefreshFromAppliedSettings()
    {
        PracticeDuration = _practiceController.PracticeDurationMins;
        RefreshNextWpm();
    }

    /// <summary>
    /// Shows a transient status message on the practice status bar. Used by the shell to
    /// surface settings-apply errors without the practice view model owning the settings dialog.
    /// </summary>
    public void DisplayStatusMessage(string text, StatusLevel level)
    {
        TimeCounterText = text;
        TimeCounterStatus = level;
    }

    partial void OnPracticeDurationChanged(int value)
    {
        _practiceController.PracticeDurationMins = value;
    }

    partial void OnReceivedTextChanged(string value)
    {
        UpdateCommandStates();
    }

    private async Task RunPracticeTimerAsync(CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        TimeCounterText = "Ready.";
        TimeCounterStatus = StatusLevel.Neutral;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var elapsed = DateTime.UtcNow - startedAt;
                TimeCounterText = $"Practicing: {(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}";
                TimeCounterStatus = StatusLevel.Info;
                await Task.Delay(1000, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private bool CanStartPractice()
    {
        return !IsPracticeOperationActive;
    }

    private bool CanStopPractice()
    {
        return IsPracticeRunning;
    }

    private bool CanCheckResult()
    {
        return !IsPracticeOperationActive && hasPracticeStarted && !string.IsNullOrEmpty(ReceivedText);
    }

    private bool CanSaveResult()
    {
        return !IsPracticeOperationActive
            && !_isSavingResult
            && !_resultSavedForCurrentSession
            && hasPracticeStarted
            && !string.IsNullOrEmpty(ReceivedText);
    }

    private void UpdateCommandStates()
    {
        StartPracticeCommand.NotifyCanExecuteChanged();
        StopPracticeCommand.NotifyCanExecuteChanged();
        CheckResultCommand.NotifyCanExecuteChanged();
        SaveResultCommand.NotifyCanExecuteChanged();
    }
}
