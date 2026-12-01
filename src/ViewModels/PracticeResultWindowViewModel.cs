using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.Input;

using PentaGrammata.Models;
using PentaGrammata.Services;

namespace PentaGrammata.ViewModels;

/// <summary>
/// Shows a checked practice result: the sent and received items side by side with their
/// differences and the summary. It only displays; saving the result is the main window's
/// "Save result" button (<see cref="PracticeViewModel.SaveResultCommand"/>).
/// </summary>
public sealed class PracticeResultWindowViewModel : ViewModelBase
{
    public ObservableCollection<PracticeResultRowViewModel> Rows { get; }

    public string CharacterCountText { get; }
    public string ErrorsText { get; }
    public string ErrorRateText { get; }
    public StatusLevel ResultStatus { get; }
    public IRelayCommand CloseCommand { get; }

    public event Action? CloseRequested;

    public PracticeResultWindowViewModel(PracticeResult result)
    {
        Rows = new ObservableCollection<PracticeResultRowViewModel>(
            result.Rows.Select(row => new PracticeResultRowViewModel
            {
                // A multi-word item is shown with spaces that do not break: never the "_"
                // that joins its words in the sent text.
                SentGroup = PracticeItems.ToDisplay(row.SentGroup.ToUpperInvariant()),
                ReceivedGroup = PracticeItems.ToDisplay(row.ReceivedGroup.ToUpperInvariant()),
                DifferenceSegments = ParseDifferenceSegments(row.Difference)
            }));

        CharacterCountText = result.CharacterCount.ToString(CultureInfo.InvariantCulture);
        ErrorsText = result.ErrorCount.ToString(CultureInfo.InvariantCulture);
        ErrorRateText = $"{result.ErrorRatePercent:F2}%";
        ResultStatus = result.IsSuccessful ? StatusLevel.Success : StatusLevel.Error;
        CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
    }

    private static ObservableCollection<PracticeResultDiffSegmentViewModel> ParseDifferenceSegments(string difference)
    {
        var segments = new ObservableCollection<PracticeResultDiffSegmentViewModel>();
        if (string.IsNullOrEmpty(difference))
        {
            return segments;
        }

        var i = 0;
        while (i < difference.Length)
        {
            if (difference[i] == '[' && i + 2 < difference.Length && TryGetTokenKind(difference[i + 1], out var tokenKind))
            {
                // Search from i + 2 so a substituted "]" is taken as content, not as the terminator.
                var end = difference.IndexOf(']', i + 3);
                if (end > i)
                {
                    var tokenContent = difference.Substring(i + 2, end - (i + 2));
                    segments.Add(new PracticeResultDiffSegmentViewModel
                    {
                        Text = tokenContent,
                        Kind = tokenKind
                    });
                    i = end + 1;
                    continue;
                }
            }

            var ch = difference[i];
            segments.Add(new PracticeResultDiffSegmentViewModel
            {
                Text = ch.ToString(),
                Kind = ch switch
                {
                    '.' => DiffSegmentKind.Unchanged,
                    ' ' => DiffSegmentKind.Unchanged,
                    _ => DiffSegmentKind.Substituted
                }
            });
            i++;
        }

        return segments;
    }

    private static bool TryGetTokenKind(char marker, out DiffSegmentKind kind)
    {
        switch (marker)
        {
            case '+':
                kind = DiffSegmentKind.Inserted;
                return true;
            case '-':
                kind = DiffSegmentKind.Deleted;
                return true;
            case '!':
                kind = DiffSegmentKind.Substituted;
                return true;
            default:
                kind = DiffSegmentKind.Unchanged;
                return false;
        }
    }
}

public sealed class PracticeResultRowViewModel
{
    public string SentGroup { get; init; } = string.Empty;
    public string ReceivedGroup { get; init; } = string.Empty;
    public ObservableCollection<PracticeResultDiffSegmentViewModel> DifferenceSegments { get; init; } = [];
}

public sealed class PracticeResultDiffSegmentViewModel
{
    public string Text { get; init; } = string.Empty;
    public DiffSegmentKind Kind { get; init; } = DiffSegmentKind.Unchanged;
}
