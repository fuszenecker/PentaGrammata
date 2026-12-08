using Promptuarium.Serializer;

namespace PentaGrammata.Configuration;

[PromptuariumComment("What the trends chart shows when it opens, as it was left when last closed")]
public sealed class TrendsPreferences
{
    public const double DefaultErrorRateCeilingPercent = 25.0;
    public const double MinErrorRateCeilingPercent = 5.0;
    public const double MaxErrorRateCeilingPercent = 100.0;

    [PromptuariumComment("The highest the error rate axis of the trends and correlation charts stretches to, in percent (5 to 100)")]
    public double ErrorRateCeilingPercent { get; set; } = DefaultErrorRateCeilingPercent;

    [PromptuariumComment("How many days the chart showed when it was last zoomed, counted back from the newest session, in days; 0 shows every session")]
    public double VisibleDays { get; set; }

    [PromptuariumComment("Whether the character speed series is shown")]
    public bool ShowCharacterSpeed { get; set; } = true;

    [PromptuariumComment("Whether the average speed series is shown")]
    public bool ShowAverageSpeed { get; set; } = true;

    [PromptuariumComment("Whether the daily speed range band is shown")]
    public bool ShowDailySpeedRange { get; set; } = true;

    [PromptuariumComment("Whether the error rate series is shown")]
    public bool ShowErrorRate { get; set; } = true;

    [PromptuariumComment("Whether the error threshold series is shown")]
    public bool ShowErrorThreshold { get; set; } = true;

    [PromptuariumComment("Whether the signal-to-noise ratio band is shown")]
    public bool ShowSnr { get; set; } = true;

    [PromptuariumComment("Whether the QSB depth series is shown")]
    public bool ShowQsbDepth { get; set; } = true;

    public TrendsPreferences Clone() => (TrendsPreferences)MemberwiseClone();

    public bool ValueEquals(TrendsPreferences other) =>
        ErrorRateCeilingPercent == other.ErrorRateCeilingPercent
        && VisibleDays == other.VisibleDays
        && ShowCharacterSpeed == other.ShowCharacterSpeed
        && ShowAverageSpeed == other.ShowAverageSpeed
        && ShowDailySpeedRange == other.ShowDailySpeedRange
        && ShowErrorRate == other.ShowErrorRate
        && ShowErrorThreshold == other.ShowErrorThreshold
        && ShowSnr == other.ShowSnr
        && ShowQsbDepth == other.ShowQsbDepth;
}
