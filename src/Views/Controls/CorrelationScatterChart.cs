using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using PentaGrammata.Configuration;
using PentaGrammata.Models;

namespace PentaGrammata.Views.Controls;

/// <summary>
/// Scatter plot of one quantity (horizontal: average speed in WPM, signal-to-noise ratio or QSB
/// depth in dB, as <see cref="ErrorCorrelation.Axis"/> says) against error rate (vertical,
/// percent) for the sessions inside the analysis window, with the least-squares line drawn through them.
/// One mark per session and one annotation line, so there is no series cycling: the dots carry
/// the data and the line carries the trend.
/// </summary>
public sealed class CorrelationScatterChart : Control
{
    public static readonly StyledProperty<ErrorCorrelation?> CorrelationProperty =
        AvaloniaProperty.Register<CorrelationScatterChart, ErrorCorrelation?>(nameof(Correlation));

    public static readonly StyledProperty<double> ErrorThresholdPercentProperty =
        AvaloniaProperty.Register<CorrelationScatterChart, double>(nameof(ErrorThresholdPercent));

    public static readonly StyledProperty<double> ErrorRateCeilingPercentProperty =
        AvaloniaProperty.Register<CorrelationScatterChart, double>(nameof(ErrorRateCeilingPercent), TrendsPreferences.DefaultErrorRateCeilingPercent);

    private const double LeftAxisWidth = 52;
    private const double RightPadding = 18;
    private const double TopPadding = 10;
    // Reserved band above the plot for the "Error %" axis title, which is drawn just above
    // chartRect.Top and would otherwise be clipped off the top edge.
    private const double AxisTitleHeight = 18;
    private const double TimeAxisHeight = 22;
    // Band below the value axis for its title ("Average speed (WPM)" and the like).
    private const double BottomTitleHeight = 18;
    private const double BottomPadding = 6;

    // Marker geometry: an 8 px dot (the accessible minimum) plus a 2 px surface-colored ring,
    // so two sessions landing on the same spot still read as two marks.
    private const double MarkerRadius = 4;
    private const double MarkerRingThickness = 2;

    // Hover picks the nearest session within this many pixels of the cursor.
    private const double HoverRadius = 14;

    private const int TickCount = 5;

    // How much of the marker color the oldest session in the window keeps: the dots are faded
    // towards the surface by age, so the newest one is at full strength and the oldest is this
    // fraction of the way there. Not zero, because a mark that reaches the background is a mark
    // that has disappeared.
    private const double OldestMarkerStrength = 0.3;

    private bool _isHovering;
    private Point _hoverPoint;

    // Same validated dark-surface palette as the trends chart: the blue categorical slot for
    // the session marks, the amber one for the fitted line, so the annotation never reads as
    // a second data series.
    private static readonly Color SurfaceColor = Color.Parse("#0F111A");
    private static readonly Color MarkerColor = Color.Parse("#3987E5");
    // Today's sessions, in a brighter and more saturated yellow than the fitted line's amber so
    // the two do not read as the same thing: the line is an annotation, these are data.
    private static readonly Color TodayMarkerColor = Color.Parse("#FFD24A");
    private static readonly Color FitColor = Color.Parse("#C98500");
    private static readonly Color ThresholdColor = Color.Parse("#E66767");

    public ErrorCorrelation? Correlation
    {
        get => GetValue(CorrelationProperty);
        set => SetValue(CorrelationProperty, value);
    }

    /// <summary>
    /// The error threshold currently configured for practice, in percent, drawn as a horizontal
    /// red line. Only the current value is shown: the per-session thresholds a session was
    /// actually judged against belong to the trends chart, not here.
    /// </summary>
    public double ErrorThresholdPercent
    {
        get => GetValue(ErrorThresholdPercentProperty);
        set => SetValue(ErrorThresholdPercentProperty, value);
    }

    /// <summary>
    /// The highest full scale of the error rate axis (<see cref="TrendsPreferences.ErrorRateCeilingPercent"/>),
    /// the same ceiling as the trends chart's: a session or threshold above it rides along the top edge.
    /// </summary>
    public double ErrorRateCeilingPercent
    {
        get => GetValue(ErrorRateCeilingPercentProperty);
        set => SetValue(ErrorRateCeilingPercentProperty, value);
    }

    public CorrelationScatterChart()
    {
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        // Bounds is parent-relative, so its origin is where the control sits in the dialog grid,
        // not (0, 0) of the drawing space. Everything below is drawn in local coordinates, so the
        // surface has to be the control's own size or the fill lands offset from the diagram.
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(new SolidColorBrush(SurfaceColor), bounds);

        var correlation = Correlation;
        var points = correlation?.Points;
        if (points is null || points.Count == 0)
        {
            DrawEmptyMessage(context, bounds, correlation?.Axis ?? CorrelationAxis.AverageSpeed);
            return;
        }

        var chartRect = new Rect(
            LeftAxisWidth,
            TopPadding + AxisTitleHeight,
            Math.Max(1, bounds.Width - LeftAxisWidth - RightPadding),
            Math.Max(1, bounds.Height - TopPadding - AxisTitleHeight - TimeAxisHeight - BottomTitleHeight - BottomPadding));

        var threshold = ErrorThresholdPercent;
        var speedScale = GetValueScale(points);
        var errorMax = GetErrorMax(points, threshold, ErrorRateCeilingPercent);

        DrawGrid(context, chartRect, speedScale, errorMax, correlation!.Axis);
        DrawThresholdLine(context, chartRect, threshold, errorMax);
        DrawFitLine(context, chartRect, correlation!, speedScale, errorMax);
        DrawMarkers(context, chartRect, points, speedScale, errorMax);

        if (_isHovering)
        {
            DrawHoverOverlay(context, chartRect, points, speedScale, errorMax, correlation.Axis);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        _hoverPoint = e.GetPosition(this);
        _isHovering = true;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _isHovering = false;
        InvalidateVisual();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == CorrelationProperty
            || change.Property == ErrorThresholdPercentProperty
            || change.Property == ErrorRateCeilingPercentProperty)
        {
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Horizontal domain, in WPM or dB. Padded by one unit on each side so marks never sit on the
    /// axis line, then the span is rounded up to a whole multiple of <see cref="TickCount"/> so
    /// every tick falls on an integer: speed is set and read as whole words per minute and the
    /// levels are usually set in whole decibels, so a 17.8 WPM gridline would be a value the
    /// user can never have practised at. The multiple is at least <see cref="TickCount"/>, which
    /// also spreads a window where every session ran within a unit or two of the others instead
    /// of stacking it in one column. The domain stops at zero unless a value is negative (a
    /// signal-to-noise ratio can be).
    /// </summary>
    internal static (double Min, double Max) GetValueScale(IReadOnlyList<ErrorCorrelationPoint> points)
    {
        var lowest = points.Min(p => p.Value);
        var min = Math.Floor(lowest) - 1;
        if (lowest >= 0)
        {
            min = Math.Max(0, min);
        }

        var max = Math.Ceiling(points.Max(p => p.Value)) + 1;

        var steps = Math.Max(1, Math.Ceiling((max - min) / TickCount));
        return (min, min + steps * TickCount);
    }

    /// <summary>
    /// Vertical full scale in percent: always anchored at zero (an error rate is a magnitude,
    /// so the baseline has to be zero) and rounded up to the next multiple of five, with five
    /// percent as the floor so a clean window is not drawn on a hairline scale. The threshold
    /// is part of the domain, so a window where every session stayed well under it still shows
    /// the line instead of hiding it above the top edge. Never above the error rate axis ceiling
    /// of the UI settings (clamped to its 5 to 100 % range, the default when not finite), exactly
    /// like the trends chart: a session above it is drawn on the top edge.
    /// </summary>
    internal static double GetErrorMax(IReadOnlyList<ErrorCorrelationPoint> points, double thresholdPercent, double ceilingPercent)
    {
        var ceiling = double.IsFinite(ceilingPercent)
            ? Math.Clamp(ceilingPercent, TrendsPreferences.MinErrorRateCeilingPercent, TrendsPreferences.MaxErrorRateCeilingPercent)
            : TrendsPreferences.DefaultErrorRateCeilingPercent;

        var max = 0.0;
        foreach (var point in points)
        {
            if (double.IsFinite(point.ErrorRatePercent))
            {
                max = Math.Max(max, point.ErrorRatePercent);
            }
        }

        if (double.IsFinite(thresholdPercent))
        {
            max = Math.Max(max, thresholdPercent);
        }

        return Math.Min(Math.Max(5, Math.Ceiling(max / 5.0) * 5.0), ceiling);
    }

    private static void DrawGrid(DrawingContext context, Rect chartRect, (double Min, double Max) speedScale, double errorMax, CorrelationAxis axis)
    {
        var axisPen = new Pen(new SolidColorBrush(Color.Parse("#6B7280")), 1);
        var gridPen = new Pen(new SolidColorBrush(Color.Parse("#2A2D3A")), 1);

        context.DrawLine(axisPen, new Point(chartRect.Left, chartRect.Top), new Point(chartRect.Left, chartRect.Bottom));
        context.DrawLine(axisPen, new Point(chartRect.Left, chartRect.Bottom), new Point(chartRect.Right, chartRect.Bottom));

        for (var i = 0; i <= TickCount; i++)
        {
            var ratio = (double)i / TickCount;

            var y = chartRect.Bottom - ratio * chartRect.Height;
            context.DrawLine(gridPen, new Point(chartRect.Left, y), new Point(chartRect.Right, y));
            var errorLabel = CreateText($"{ratio * errorMax:0.#}%", 10, "#CBD5E1");
            context.DrawText(errorLabel, new Point(Math.Max(0, chartRect.Left - errorLabel.Width - 8), y - errorLabel.Height / 2));

            var x = chartRect.Left + ratio * chartRect.Width;
            context.DrawLine(gridPen, new Point(x, chartRect.Top), new Point(x, chartRect.Bottom));
            context.DrawLine(axisPen, new Point(x, chartRect.Bottom), new Point(x, chartRect.Bottom + 4));
            var speedValue = speedScale.Min + ratio * (speedScale.Max - speedScale.Min);
            var speedLabel = CreateText(speedValue.ToString("0", CultureInfo.InvariantCulture), 9.5, "#CBD5E1");
            context.DrawText(speedLabel, new Point(x - speedLabel.Width / 2, chartRect.Bottom + 5));
        }

        var errorTitle = CreateText("Error %", 10.5, "#FCA5A5");
        context.DrawText(errorTitle, new Point(Math.Max(0, chartRect.Left - errorTitle.Width - 8), chartRect.Top - errorTitle.Height - 4));

        var speedTitle = CreateText(AxisTitle(axis), 10.5, "#93C5FD");
        context.DrawText(
            speedTitle,
            new Point(
                chartRect.Left + Math.Max(0, (chartRect.Width - speedTitle.Width) / 2),
                chartRect.Bottom + TimeAxisHeight));
    }

    /// <summary>
    /// Draws one dot per session, faded towards the surface with age: the newest session in the
    /// window is at full marker color and the oldest is dimmed to
    /// <see cref="OldestMarkerStrength"/> of it, so the direction of travel is readable without
    /// a legend. The fade runs on the timestamps rather than on list position, so a cluster of
    /// sessions practised in one evening reads as one age, and the points arrive oldest first so
    /// the brighter recent dots are the ones on top where they overlap.
    /// <para>
    /// Sessions recorded today are drawn in <see cref="TodayMarkerColor"/> at full strength
    /// instead: today is the run the user is actually in the middle of, so it is picked out by
    /// hue rather than left to the last step of a brightness ramp. The day boundary is the local
    /// calendar day, which is the one the user practises against.
    /// </para>
    /// </summary>
    private static void DrawMarkers(
        DrawingContext context,
        Rect chartRect,
        IReadOnlyList<ErrorCorrelationPoint> points,
        (double Min, double Max) speedScale,
        double errorMax)
    {
        var ring = new Pen(new SolidColorBrush(SurfaceColor), MarkerRingThickness);

        var oldest = points.Min(p => p.RecordedAt).UtcTicks;
        var span = (double)(points.Max(p => p.RecordedAt).UtcTicks - oldest);
        var today = DateTimeOffset.Now.LocalDateTime.Date;

        foreach (var point in points)
        {
            var isToday = point.RecordedAt.ToLocalTime().Date == today;

            // A single session, or several recorded at the same instant, have no age to show and
            // are all drawn as the newest.
            var age = span > 0 ? (point.RecordedAt.UtcTicks - oldest) / span : 1.0;

            var center = ProjectSession(chartRect, point, speedScale, errorMax);
            context.DrawEllipse(
                isToday ? MarkerBrush(TodayMarkerColor, 1) : MarkerBrush(MarkerColor, age),
                ring,
                center,
                MarkerRadius,
                MarkerRadius);
        }
    }

    /// <summary>
    /// The marker fill for a session at <paramref name="recency"/> of the window's age range
    /// (0 oldest, 1 newest). Blends the color towards the opaque surface instead of lowering its
    /// alpha, so two overlapping dots do not add up to a third, brighter shade.
    /// </summary>
    private static IBrush MarkerBrush(Color color, double recency)
    {
        var strength = OldestMarkerStrength + (1 - OldestMarkerStrength) * Math.Clamp(recency, 0, 1);

        static byte Blend(byte from, byte to, double amount) =>
            (byte)Math.Round(from + (to - from) * amount);

        return new SolidColorBrush(
            Color.FromArgb(
                255,
                Blend(SurfaceColor.R, color.R, strength),
                Blend(SurfaceColor.G, color.G, strength),
                Blend(SurfaceColor.B, color.B, strength)));
    }

    /// <summary>
    /// Draws the configured error threshold as a horizontal red line across the plot, labelled
    /// with its value. Sessions above it are the ones that failed, so the line tells apart the
    /// dots without needing a per-session marker. Skipped for a negative or non-finite value,
    /// which cannot be a rate at all.
    /// </summary>
    private static void DrawThresholdLine(DrawingContext context, Rect chartRect, double thresholdPercent, double errorMax)
    {
        if (!double.IsFinite(thresholdPercent) || thresholdPercent < 0)
        {
            return;
        }

        // A threshold above the ceiling rides along the top edge, like the sessions above it;
        // the label still names its real value.
        var y = chartRect.Bottom - Math.Min(thresholdPercent, errorMax) / Math.Max(0.001, errorMax) * chartRect.Height;

        context.DrawLine(
            new Pen(new SolidColorBrush(ThresholdColor), 1.5),
            new Point(chartRect.Left, y),
            new Point(chartRect.Right, y));

        var label = CreateText(
            string.Format(CultureInfo.InvariantCulture, "threshold {0:0.##}%", thresholdPercent),
            10,
            "#F2A3A3");

        // Above the line normally, below it when the line sits too close to the top edge for the
        // label to fit, so the text is never clipped by ClipToBounds.
        var labelY = y - label.Height - 2;
        if (labelY < chartRect.Top)
        {
            labelY = y + 2;
        }

        context.DrawText(label, new Point(Math.Max(chartRect.Left + 2, chartRect.Right - label.Width - 2), labelY));
    }

    /// <summary>
    /// Draws the least-squares line across the whole speed domain, over a ribbon spanning one
    /// residual standard deviation either side of it: the band's constant thickness is how far
    /// a typical session sits from the line, so roughly two thirds of the dots land inside it.
    /// Both are drawn in data space under a clip, so a steep fit leaves through the top or
    /// bottom edge instead of being flattened along it.
    /// </summary>
    private static void DrawFitLine(
        DrawingContext context,
        Rect chartRect,
        ErrorCorrelation correlation,
        (double Min, double Max) speedScale,
        double errorMax)
    {
        if (!correlation.HasFit)
        {
            return;
        }

        var x0 = speedScale.Min;
        var x1 = speedScale.Max;
        var y0 = correlation.Intercept + correlation.Slope * x0;
        var y1 = correlation.Intercept + correlation.Slope * x1;

        using (context.PushClip(chartRect))
        {
            var sigma = correlation.ResidualStandardDeviation;
            if (sigma > 0)
            {
                var band = new StreamGeometry();
                using (var gc = band.Open())
                {
                    gc.BeginFigure(Project(chartRect, x0, y0 + sigma, speedScale, errorMax), true);
                    gc.LineTo(Project(chartRect, x1, y1 + sigma, speedScale, errorMax));
                    gc.LineTo(Project(chartRect, x1, y1 - sigma, speedScale, errorMax));
                    gc.LineTo(Project(chartRect, x0, y0 - sigma, speedScale, errorMax));
                    gc.EndFigure(true);
                }

                // Kept to a faint wash: the band covers a large area, so at a heavier alpha it
                // reads as a filled region of its own rather than as context behind the dots.
                context.DrawGeometry(
                    new SolidColorBrush(Color.FromArgb(28, FitColor.R, FitColor.G, FitColor.B)),
                    null,
                    band);
            }

            context.DrawLine(
                new Pen(new SolidColorBrush(FitColor), 2),
                Project(chartRect, x0, y0, speedScale, errorMax),
                Project(chartRect, x1, y1, speedScale, errorMax));
        }
    }

    private void DrawHoverOverlay(
        DrawingContext context,
        Rect chartRect,
        IReadOnlyList<ErrorCorrelationPoint> points,
        (double Min, double Max) speedScale,
        double errorMax,
        CorrelationAxis axis)
    {
        ErrorCorrelationPoint? nearest = null;
        var nearestCenter = default(Point);
        var nearestDistance = double.MaxValue;

        foreach (var point in points)
        {
            var center = ProjectSession(chartRect, point, speedScale, errorMax);
            var distance = Math.Sqrt(
                (center.X - _hoverPoint.X) * (center.X - _hoverPoint.X) +
                (center.Y - _hoverPoint.Y) * (center.Y - _hoverPoint.Y));

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = point;
                nearestCenter = center;
            }
        }

        if (nearest is null || nearestDistance > HoverRadius)
        {
            return;
        }

        context.DrawEllipse(
            null,
            new Pen(new SolidColorBrush(Color.Parse("#F9FAFB")), 1.5),
            nearestCenter,
            MarkerRadius + 3,
            MarkerRadius + 3);

        var texts = TooltipLines(nearest, axis).Select(line => CreateText(line, 11, "#F9FAFB")).ToArray();

        var width = texts.Max(t => t.Width) + 14;
        var height = texts.Sum(t => t.Height) + 12;

        var tooltipX = nearestCenter.X + 12;
        if (tooltipX + width > chartRect.Right)
        {
            tooltipX = nearestCenter.X - width - 12;
        }

        var tooltipY = Math.Clamp(nearestCenter.Y + 12, chartRect.Top + 2, Math.Max(chartRect.Top + 2, chartRect.Bottom - height - 2));

        var tooltipRect = new Rect(tooltipX, tooltipY, width, height);
        context.FillRectangle(new SolidColorBrush(Color.FromArgb(235, 17, 24, 39)), tooltipRect);
        context.DrawRectangle(new Pen(new SolidColorBrush(Color.Parse("#374151"))), tooltipRect);

        var drawY = tooltipRect.Top + 6;
        foreach (var text in texts)
        {
            context.DrawText(text, new Point(tooltipRect.Left + 7, drawY));
            drawY += text.Height;
        }
    }

    /// <summary>
    /// The pixel of a session's dot. A session worse than the error rate axis ceiling is drawn
    /// on the top edge rather than above the plot, as the trends chart does; its tooltip still
    /// tells the real error rate.
    /// </summary>
    private static Point ProjectSession(
        Rect chartRect,
        ErrorCorrelationPoint point,
        (double Min, double Max) speedScale,
        double errorMax) =>
        Project(chartRect, point.Value, Math.Min(point.ErrorRatePercent, errorMax), speedScale, errorMax);

    /// <summary>
    /// Maps a (speed, error rate) pair to a pixel in the plot. Deliberately not clamped to the
    /// plot: the horizontal scale covers every session and <see cref="ProjectSession"/> keeps the
    /// dots under the ceiling, so only the fit and its band can fall outside, and those are drawn
    /// under a clip that cuts them at the edge.
    /// </summary>
    private static Point Project(
        Rect chartRect,
        double averageWpm,
        double errorRatePercent,
        (double Min, double Max) speedScale,
        double errorMax)
    {
        var speedRange = Math.Max(0.001, speedScale.Max - speedScale.Min);
        var x = chartRect.Left + (averageWpm - speedScale.Min) / speedRange * chartRect.Width;
        var y = chartRect.Bottom - errorRatePercent / Math.Max(0.001, errorMax) * chartRect.Height;
        return new Point(x, y);
    }

    private static FormattedText CreateText(string text, double fontSize, string colorHex)
    {
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface("Inter"),
            fontSize,
            new SolidColorBrush(Color.Parse(colorHex)));
    }

    /// <summary>The title under the horizontal axis.</summary>
    public static string AxisTitle(CorrelationAxis axis) => $"{AxisName(axis)} ({AxisUnit(axis)})";

    private static string AxisName(CorrelationAxis axis) => axis switch
    {
        CorrelationAxis.SignalToNoise => "Signal-to-noise ratio",
        CorrelationAxis.QsbDepth => "QSB fade depth",
        _ => "Average speed",
    };

    private static string AxisUnit(CorrelationAxis axis) => axis == CorrelationAxis.AverageSpeed ? "WPM" : "dB";

    /// <summary>The hover tooltip of a session: its time, its value with the axis unit, its error rate.</summary>
    internal static string[] TooltipLines(ErrorCorrelationPoint point, CorrelationAxis axis) =>
    [
        point.RecordedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        string.Format(CultureInfo.InvariantCulture, "{0}: {1:0.##} {2}", AxisName(axis), point.Value, AxisUnit(axis)),
        string.Format(CultureInfo.InvariantCulture, "Error rate: {0:0.##}%", point.ErrorRatePercent),
    ];

    /// <summary>What an empty chart says, naming the sessions the axis needs.</summary>
    internal static string EmptyMessage(CorrelationAxis axis) => axis switch
    {
        CorrelationAxis.SignalToNoise => "No sessions with noise in the analysis window.",
        CorrelationAxis.QsbDepth => "No sessions with QSB in the analysis window.",
        _ => "No sessions in the analysis window.",
    };

    private static void DrawEmptyMessage(DrawingContext context, Rect bounds, CorrelationAxis axis)
    {
        var text = CreateText(EmptyMessage(axis), 13, "#D1D5DB");
        context.DrawText(
            text,
            new Point(
                Math.Max(8, (bounds.Width - text.Width) / 2),
                Math.Max(8, (bounds.Height - text.Height) / 2)));
    }
}
