using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using PentaGrammata.Configuration;

namespace PentaGrammata.ViewModels;

public partial class UiSettingsDialogViewModel : ViewModelBase
{

    [ObservableProperty]
    private string receivedTextFontFamily = string.Empty;

    [ObservableProperty]
    private double receivedTextFontSize;

    [ObservableProperty]
    private bool revealSentTextAfterPractice;

    [ObservableProperty]
    private bool revealSentTextInLowercase;

    [ObservableProperty]
    private double errorRateCeilingPercent;

    public IReadOnlyList<string> AvailableFonts { get; }

    public IRelayCommand SaveCommand { get; }
    public IRelayCommand CancelCommand { get; }

    public event Action<bool>? CloseRequested;

    // Carries what the dialog does not edit (the suppressed dialogs, the trends chart's
    // state) through a save unchanged.
    private readonly UiPreferences _preferences;

    public UiSettingsDialogViewModel(UiPreferences prefs, IReadOnlyList<string> availableFonts)
    {
        _preferences = prefs.Clone();
        ReceivedTextFontFamily = prefs.Practice.ReceivedTextFontFamily;
        ReceivedTextFontSize = prefs.Practice.ReceivedTextFontSize;
        RevealSentTextAfterPractice = prefs.Practice.RevealSentTextAfterPractice;
        RevealSentTextInLowercase = prefs.Practice.RevealSentTextInLowercase;
        ErrorRateCeilingPercent = _preferences.Trends.ErrorRateCeilingPercent;

        AvailableFonts = availableFonts;

        SaveCommand = new RelayCommand(() => CloseRequested?.Invoke(true));
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
    }

    public UiPreferences BuildPreferences()
    {
        var preferences = _preferences.Clone();
        preferences.Practice = new PracticePreferences
        {
            ReceivedTextFontFamily = ReceivedTextFontFamily,
            ReceivedTextFontSize = ReceivedTextFontSize,
            RevealSentTextAfterPractice = RevealSentTextAfterPractice,
            RevealSentTextInLowercase = RevealSentTextInLowercase,
        };
        preferences.Trends.ErrorRateCeilingPercent = Math.Clamp(ErrorRateCeilingPercent, TrendsPreferences.MinErrorRateCeilingPercent, TrendsPreferences.MaxErrorRateCeilingPercent);
        return preferences;
    }
}
