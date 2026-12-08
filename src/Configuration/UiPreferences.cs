using System.Collections.Generic;

using Promptuarium.Serializer;

namespace PentaGrammata.Configuration;

[PromptuariumComment("The appearance and behavior of the user interface")]
public sealed class UiPreferences
{
    [PromptuariumComment("The dialogs the user asked not to show again")]
    public List<string> SuppressedDialogs { get; set; } = [];


    [PromptuariumComment("What the trends chart shows when it opens: its zoom and its series")]
    public TrendsPreferences Trends { get; set; } = new();

    [PromptuariumComment("How the main window shows the copy and the sent text")]
    public PracticePreferences Practice { get; set; } = new();

    [PromptuariumComment("The statistics dialogs")]
    public Analytics Analytics { get; set; } = new();

    public UiPreferences Clone() => new()
    {
        Practice = (Practice ?? new PracticePreferences()).Clone(),
        Analytics = (Analytics ?? new Analytics()).Clone(),
        SuppressedDialogs = [.. SuppressedDialogs],
        Trends = Trends.Clone(),
    };
}
