using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

using PentaGrammata.Configuration;
using PentaGrammata.Models;

namespace PentaGrammata.Views.Controls;

public sealed class TrendsTimelineChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<PracticeTrendPoint>?> ItemsProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, IReadOnlyList<PracticeTrendPoint>?>(nameof(Items));

    public static readonly StyledProperty<bool> ShowCharacterSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowCharacterSeries), true);

    public static readonly StyledProperty<bool> ShowAverageSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowAverageSeries), true);

    public static readonly StyledProperty<bool> ShowErrorSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowErrorSeries), true);

    public static readonly StyledProperty<bool> ShowLimitSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowLimitSeries), true);

    public static readonly StyledProperty<bool> ShowNoiseSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowNoiseSeries), true);

    public static readonly StyledProperty<bool> ShowDailyRangeSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowDailyRangeSeries), true);

    public static readonly StyledProperty<bool> ShowQsbSeriesProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, bool>(nameof(ShowQsbSeries), true);

    public static readonly StyledProperty<double> ErrorRateCeilingPercentProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, double>(nameof(ErrorRateCeilingPercent), TrendsPreferences.DefaultErrorRateCeilingPercent);

    private const double LeftAxisWidth = 52;
    private const double RightAxisWidth = 58;
    private const double TopPadding = 10;
    // Reserved band above the plot for the "WPM" / "Percent" axis titles, which are
    // drawn just above chartRect.Top and would otherwise be clipped off the top edge.
    private const double AxisTitleHeight = 18;
    private const double BottomPadding = 8;
    // The band carries two series (the SNR area and the QSB line) plus two stacked axis
    // titles, so it gets double the height a single-series strip would need.
    /// <summary>
    /// How many calendar days the chart shows, counted back from the newest session's day; 0
    /// (or less) shows every session. Applied when it or <see cref="Items"/> is set from
    /// outside; written back by the chart after every zoom and pan, so binding it two-way
    /// lets the dialog remember the zoom.
    /// </summary>
    public static readonly StyledProperty<double> VisibleDaysProperty =
        AvaloniaProperty.Register<TrendsTimelineChart, double>(nameof(VisibleDays), 0, defaultBindingMode: BindingMode.TwoWay);

    private const double NoiseBandHeight = 68;
    private const double TimeAxisHeight = 26;

    // The percent axis grows in steps of this size to fit the error rates and thresholds,
    // up to ErrorRateCeilingPercent.
    private const double PercentScaleStep = 5;

    // Hairline height, in pixels, the daily band keeps when a day's passing minimum equals its
    // maximum, so a day with a single passing session is still visible instead of collapsing.
    private const double MinDailyBandThickness = 1.5;

    // Full-scale QSB fade depth for the noise band, matching the settings dialog's maximum.
    // Fixed rather than data-derived so the line's height is comparable across zoom levels.
    private const double QsbDepthScaleDb = 40;

    private double _viewStart;
    private double _viewSpan = 1;
    private bool _isPanning;
    private bool _isReportingVisibleDays;
    private Point _panStartPoint;
    private double _panStartViewStart;
    private bool _isHovering;
    private Point _hoverPoint;

    // Categorical palette validated (dark surface #0F111A) for CVD separation and the
    // lightness band — see the dataviz skill's palette reference. The speed series stay
    // in cool/warm slots far enough apart that character (blue) and average (orange) no
    // longer read as the same color.
    private static readonly Color CharacterColor = Color.Parse("#DC2626");
    private static readonly Color AverageColor = Color.Parse("#3987E5");
    private static readonly Color DailyRangeFillColor = Color.FromArgb(28, 250, 204, 21);
    private static readonly Color ErrorColor = Color.Parse("#E66767");
    private static readonly Color LimitColor = Color.Parse("#C98500");
    private static readonly Color NoiseColor = Color.Parse("#008300");

    // QSB shares the noise band with the SNR area, so it needs a hue that separates from
    // the green fill at a glance: a solid, bright red line drawn on top of it.
    private static readonly Color QsbColor = Color.Parse("#FF4D4D");

    public IReadOnlyList<PracticeTrendPoint>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public bool ShowCharacterSeries
    {
        get => GetValue(ShowCharacterSeriesProperty);
        set => SetValue(ShowCharacterSeriesProperty, value);
    }

    public bool ShowAverageSeries
    {
        get => GetValue(ShowAverageSeriesProperty);
        set => SetValue(ShowAverageSeriesProperty, value);
    }

    public bool ShowErrorSeries
    {
        get => GetValue(ShowErrorSeriesProperty);
        set => SetValue(ShowErrorSeriesProperty, value);
    }

    public bool ShowLimitSeries
    {
        get => GetValue(ShowLimitSeriesProperty);
        set => SetValue(ShowLimitSeriesProperty, value);
    }

    public bool ShowNoiseSeries
    {
        get => GetValue(ShowNoiseSeriesProperty);
        set => SetValue(ShowNoiseSeriesProperty, value);
    }

    public bool ShowDailyRangeSeries
    {
        get => GetValue(ShowDailyRangeSeriesProperty);
        set => SetValue(ShowDailyRangeSeriesProperty, value);
    }

    public bool ShowQsbSeries
    {
        get => GetValue(ShowQsbSeriesProperty);
        set => SetValue(ShowQsbSeriesProperty, value);
    }

    /// <summary>The highest full scale of the percent axis (<see cref="TrendsPreferences.ErrorRateCeilingPercent"/>).</summary>
    public double ErrorRateCeilingPercent
    {
        get => GetValue(ErrorRateCeilingPercentProperty);
        set => SetValue(ErrorRateCeilingPercentProperty, value);
    }

    public double VisibleDays
    {
        get => GetValue(VisibleDaysProperty);
        set => SetValue(VisibleDaysProperty, value);
    }

    public TrendsTimelineChart()
    {
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        // Bounds is parent-relative, so its origin is where the control sits in the dialog grid,
        // not (0, 0) of the drawing space. Everything below is drawn in local coordinates, so the
        // surface has to be the control's own size or the fill lands offset from the chart.
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(new SolidColorBrush(Color.Parse("#0F111A")), bounds);

        var points = Items;
        if (points is null || points.Count == 0)
        {
            return;
        }

        var ordered = points.OrderBy(x => x.RecordedAt).ToArray();
        var visible = GetVisibleSlice(ordered);
        if (visible.Count == 0)
        {
            return;
        }

        var chartRect = new Rect(
            LeftAxisWidth,
            TopPadding + AxisTitleHeight,
            Math.Max(1, bounds.Width - LeftAxisWidth - RightAxisWidth),
            Math.Max(1, bounds.Height - TopPadding - AxisTitleHeight - BottomPadding - NoiseBandHeight - TimeAxisHeight));

        var noiseRect = new Rect(
            chartRect.Left,
            chartRect.Bottom + 6,
            chartRect.Width,
            NoiseBandHeight - 6);

        var xAxisY = noiseRect.Bottom + 4;

        if (!AnySeriesEnabled())
        {
            DrawNoSeriesMessage(context, bounds);
            return;
        }

        DrawAxes(context, chartRect);
        DrawSpeedSeries(context, chartRect, visible);
        DrawDailyRangeSeries(context, chartRect, visible);
        DrawPercentSeries(context, chartRect, visible);
        DrawNoiseBand(context, noiseRect, visible);
        DrawQsbSeries(context, noiseRect, visible);
        DrawTimeAxis(context, chartRect, xAxisY, visible);

        if (_isHovering)
        {
            DrawHoverOverlay(context, chartRect, noiseRect, xAxisY, visible);
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        var delta = e.Delta.Y;
        if (Math.Abs(delta) < double.Epsilon)
        {
            return;
        }

        // Ctrl + wheel zooms (anchored at the cursor); plain wheel pans. This keeps a
        // touchpad's fast wheel bursts from zooming by accident.
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            var cursorX = e.GetPosition(this).X;
            Zoom(delta > 0, Bounds.Width > 0 ? Math.Clamp(cursorX / Bounds.Width, 0, 1) : 0.5);
        }
        else
        {
            // Wheel up scrolls toward earlier sessions, wheel down toward later ones.
            Pan(later: delta < 0);
        }
    }

    /// <summary>
    /// Pans (Left, Right) or zooms (Ctrl + Right in, Ctrl + Left out; Cmd works too, because
    /// macOS keeps Ctrl + arrows for itself) by the same steps as the wheel. The dialog calls
    /// it for the keys pressed anywhere in the window. Returns whether the key was one of these.
    /// </summary>
    internal bool HandleKey(Key key, KeyModifiers modifiers)
    {
        if (key is not (Key.Left or Key.Right))
        {
            return false;
        }

        switch (modifiers)
        {
            case KeyModifiers.None:
                Pan(later: key == Key.Right);
                return true;
            case KeyModifiers.Control or KeyModifiers.Meta:
                // There is no cursor to anchor to: the latest visible session stays in place,
                // so zooming in from the full view closes in on the newest work.
                Zoom(zoomIn: key == Key.Right, anchor: 1);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Zooms by one step, keeping the point at <paramref name="anchor"/> (0 the left edge of
    /// the view, 1 the right one) in place.
    /// </summary>
    private void Zoom(bool zoomIn, double anchor)
    {
        // Don't allow zooming in past two visible samples: a narrower window can fall
        // between sparse sessions and select no points, which used to blank the chart.
        var count = Items?.Count ?? 0;
        var minSpan = count > 2 ? Math.Min(1.0, 2.0 / count) : 1.0;
        var pivot = _viewStart + _viewSpan * anchor;
        _viewSpan = Math.Clamp(_viewSpan * (zoomIn ? 0.85 : 1.15), minSpan, 1.0);
        _viewStart = Math.Clamp(pivot - _viewSpan * anchor, 0, 1 - _viewSpan);
        ReportVisibleDays();
        InvalidateVisual();
    }

    /// <summary>
    /// Pans by a fraction of the visible span, so the step feels the same at any zoom.
    /// </summary>
    private void Pan(bool later)
    {
        _viewStart = Math.Clamp(_viewStart + _viewSpan * 0.15 * (later ? 1 : -1), 0, 1 - _viewSpan);
        ReportVisibleDays();
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _isPanning = true;
            _panStartPoint = e.GetPosition(this);
            _panStartViewStart = _viewStart;
            e.Pointer.Capture(this);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_isPanning)
        {
            _isPanning = false;
            e.Pointer.Capture(null);
            ReportVisibleDays();
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        _hoverPoint = e.GetPosition(this);
        _isHovering = true;

        if (!_isPanning)
        {
            InvalidateVisual();
            return;
        }

        var current = e.GetPosition(this);
        var dx = current.X - _panStartPoint.X;
        if (Bounds.Width <= 0)
        {
            return;
        }

        var delta = -dx / Bounds.Width * _viewSpan;
        _viewStart = Math.Clamp(_panStartViewStart + delta, 0, 1 - _viewSpan);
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

        if (change.Property == ItemsProperty
            || (change.Property == VisibleDaysProperty && !_isReportingVisibleDays))
        {
            var ordered = (Items ?? []).OrderBy(x => x.RecordedAt).ToArray();
            (_viewStart, _viewSpan) = GetViewForDays(ordered, VisibleDays);
            InvalidateVisual();
            return;
        }

        if (change.Property == ShowCharacterSeriesProperty
            || change.Property == ShowAverageSeriesProperty
            || change.Property == ShowErrorSeriesProperty
            || change.Property == ShowLimitSeriesProperty
            || change.Property == ShowNoiseSeriesProperty
            || change.Property == ShowDailyRangeSeriesProperty
            || change.Property == ShowQsbSeriesProperty
            || change.Property == ErrorRateCeilingPercentProperty)
        {
            InvalidateVisual();
        }
    }

    private bool AnySeriesEnabled()
    {
        return ShowCharacterSeries
            || ShowAverageSeries
            || ShowErrorSeries
            || ShowLimitSeries
            || ShowNoiseSeries
            || ShowDailyRangeSeries
            || ShowQsbSeries;
    }

    private void DrawAxes(DrawingContext context, Rect chartRect)
    {
        var axisPen = new Pen(new SolidColorBrush(Color.Parse("#6B7280")), 1);
        var gridPen = new Pen(new SolidColorBrush(Color.Parse("#2A2D3A")), 1);

        context.DrawLine(axisPen, new Point(chartRect.Left, chartRect.Top), new Point(chartRect.Left, chartRect.Bottom));
        context.DrawLine(axisPen, new Point(chartRect.Right, chartRect.Top), new Point(chartRect.Right, chartRect.Bottom));

        var speedMax = GetSpeedMax();
        var percentMax = GetPercentMax();
        const int tickCount = 5;

        for (var i = 0; i <= tickCount; i++)
        {
            var ratio = (double)i / tickCount;
            var y = chartRect.Bottom - ratio * chartRect.Height;

            context.DrawLine(gridPen, new Point(chartRect.Left, y), new Point(chartRect.Right, y));

            var speedValue = ratio * speedMax;
            var speedLabel = CreateText(speedValue.ToString("0", CultureInfo.InvariantCulture), 10, "#CBD5E1");
            context.DrawText(speedLabel, new Point(Math.Max(0, chartRect.Left - speedLabel.Width - 8), y - speedLabel.Height / 2));

            var percentValue = ratio * percentMax;
            var percentLabel = CreateText($"{percentValue:0.#}%", 10, "#CBD5E1");
            context.DrawText(percentLabel, new Point(chartRect.Right + 8, y - percentLabel.Height / 2));
        }

        var leftTitle = CreateText("WPM", 10.5, "#93C5FD");
        context.DrawText(leftTitle, new Point(chartRect.Left - leftTitle.Width - 8, chartRect.Top - leftTitle.Height - 4));

        var rightTitle = CreateText("Percent", 10.5, "#FCA5A5");
        context.DrawText(rightTitle, new Point(chartRect.Right + 8, chartRect.Top - rightTitle.Height - 4));
    }

    private void DrawSpeedSeries(DrawingContext context, Rect chartRect, IReadOnlyList<PracticeTrendPoint> visible)
    {
        var speedMax = GetSpeedMax();
        if (speedMax <= 0)
        {
            return;
        }

        if (ShowCharacterSeries)
        {
            DrawLineSeries(context, chartRect, visible, p => p.CharacterWpm, 0, speedMax, CharacterColor);
        }

        if (ShowAverageSeries)
        {
            DrawLineSeries(context, chartRect, visible, p => p.AverageWpm, 0, speedMax, AverageColor);
        }
    }

    private void DrawDailyRangeSeries(DrawingContext context, Rect chartRect, IReadOnlyList<PracticeTrendPoint> visible)
    {
        if (!ShowDailyRangeSeries)
        {
            return;
        }

        var speedMax = GetSpeedMax();
        if (speedMax <= 0)
        {
            return;
        }

        var range = Math.Max(0.001, speedMax);

        // Daily max and daily min are per-day values repeated on every session of the day, so
        // the band's top and bottom edges each trace their daily value as a step. NaN marks
        // days with no passing session; the band breaks there, so each contiguous run of valid
        // points becomes its own shaded lobe. Every point in the run is included so both edges
        // follow the real daily profile rather than a straight line run-start→run-end.
        var fillGeometry = new StreamGeometry();
        using (var fillGc = fillGeometry.Open())
        {
            var topPoints = new List<Point>();
            var bottomPoints = new List<Point>();
            for (var i = 0; i < visible.Count; i++)
            {
                var max = visible[i].DailyMaxWpm;
                var min = visible[i].DailyMinWpm;
                if (double.IsNaN(max) || double.IsNaN(min))
                {
                    CloseFillRun(fillGc, topPoints, bottomPoints);
                    topPoints.Clear();
                    bottomPoints.Clear();
                    continue;
                }

                var x = chartRect.Left + (double)i / Math.Max(1, visible.Count - 1) * chartRect.Width;
                topPoints.Add(new Point(x, chartRect.Bottom - Math.Clamp(max / range, 0, 1) * chartRect.Height));
                bottomPoints.Add(new Point(x, chartRect.Bottom - Math.Clamp(min / range, 0, 1) * chartRect.Height));
            }

            CloseFillRun(fillGc, topPoints, bottomPoints);
        }

        context.DrawGeometry(new SolidColorBrush(DailyRangeFillColor), null, fillGeometry);
    }

    private static void CloseFillRun(StreamGeometryContext gc, List<Point> topPoints, List<Point> bottomPoints)
    {
        if (topPoints.Count == 0)
        {
            return;
        }

        // Each gap-free run is one closed ribbon: along the daily maxima left→right, then back
        // along the daily minima right→left.
        // A day whose only passing session is also its fastest has min == max, which would
        // collapse the ribbon to an invisible zero-height line, so the lower edge is pushed
        // down by a hairline to keep such a day on screen.
        gc.BeginFigure(topPoints[0], true);
        for (var i = 1; i < topPoints.Count; i++)
        {
            gc.LineTo(topPoints[i]);
        }

        for (var i = bottomPoints.Count - 1; i >= 0; i--)
        {
            var bottom = bottomPoints[i];
            var y = Math.Max(bottom.Y, topPoints[i].Y + MinDailyBandThickness);
            gc.LineTo(new Point(bottom.X, y));
        }

        gc.EndFigure(true);
    }

    private void DrawPercentSeries(DrawingContext context, Rect chartRect, IReadOnlyList<PracticeTrendPoint> visible)
    {
        // DrawLineSeries clamps to the range, so a session worse than the ceiling rides
        // along the top of the plot rather than disappearing.
        var percentMax = GetPercentMax();
        if (ShowErrorSeries)
        {
            DrawLineSeries(context, chartRect, visible, p => p.ErrorRatePercent, 0, percentMax, ErrorColor);
        }

        if (ShowLimitSeries)
        {
            DrawLineSeries(context, chartRect, visible, p => p.ErrorThresholdPercent, 0, percentMax, LimitColor, isDashed: true);
        }
    }

    private void DrawNoiseBand(DrawingContext context, Rect noiseRect, IReadOnlyList<PracticeTrendPoint> visible)
    {
        var panelBrush = new SolidColorBrush(Color.Parse("#111827"));
        context.FillRectangle(panelBrush, noiseRect);
        context.DrawRectangle(new Pen(new SolidColorBrush(Color.Parse("#374151"))), noiseRect);

        if (!ShowNoiseSeries || visible.Count == 0)
        {
            DrawNoiseBandLabels(context, noiseRect, snrMin: null, snrMax: null);
            return;
        }

        // Scaled over the whole data set, not the visible slice, so the band keeps one
        // fixed scale while zooming and panning: the labelled extremes stay put and a
        // session's height stays comparable with every other session's.
        var snrRange = GetSnrRange();
        if (snrRange is not var (min, max))
        {
            // Every session ran without noise: nothing to draw, and no scale to label.
            DrawNoiseBandLabels(context, noiseRect, snrMin: null, snrMax: null);
            return;
        }

        var range = Math.Max(0.001, max - min);
        var fillBrush = new SolidColorBrush(Color.FromArgb(100, NoiseColor.R, NoiseColor.G, NoiseColor.B));
        var pen = new Pen(new SolidColorBrush(NoiseColor), 1.4);
        var runPoints = new List<Point>();

        // A session without noise (NaN level) breaks the area, like the QSB line breaks
        // across sessions without fading: the band shows noise only where noise was mixed in.
        for (var i = 0; i < visible.Count; i++)
        {
            var level = visible[i].NoiseLevelDb;
            if (!double.IsFinite(level))
            {
                DrawNoiseRun(context, noiseRect, fillBrush, pen, runPoints);
                runPoints.Clear();
                continue;
            }

            var x = noiseRect.Left + (double)i / Math.Max(1, visible.Count - 1) * noiseRect.Width;
            var normalized = (-level - min) / range;
            var y = noiseRect.Bottom - normalized * (noiseRect.Height - 6);
            runPoints.Add(new Point(x, y));
        }

        DrawNoiseRun(context, noiseRect, fillBrush, pen, runPoints);

        DrawNoiseBandLabels(context, noiseRect, snrMin: min, snrMax: max);
    }

    /// <summary>
    /// Fills one run of consecutive sessions with noise down to the bottom of the band. A run
    /// of one session gets a narrow column so it stays visible.
    /// </summary>
    private static void DrawNoiseRun(DrawingContext context, Rect noiseRect, IBrush fill, Pen pen, List<Point> runPoints)
    {
        if (runPoints.Count == 0)
        {
            return;
        }

        var geometry = new StreamGeometry();
        using (var gc = geometry.Open())
        {
            if (runPoints.Count == 1)
            {
                var point = runPoints[0];
                gc.BeginFigure(new Point(point.X - 2, noiseRect.Bottom), true);
                gc.LineTo(new Point(point.X - 2, point.Y));
                gc.LineTo(new Point(point.X + 2, point.Y));
                gc.LineTo(new Point(point.X + 2, noiseRect.Bottom));
            }
            else
            {
                gc.BeginFigure(new Point(runPoints[0].X, noiseRect.Bottom), true);
                foreach (var point in runPoints)
                {
                    gc.LineTo(point);
                }

                gc.LineTo(new Point(runPoints[^1].X, noiseRect.Bottom));
            }

            gc.EndFigure(true);
        }

        context.DrawGeometry(fill, pen, geometry);
    }

    /// <summary>
    /// Axis titles and value scales for the shared noise band, matching the "WPM"/"Percent"
    /// gutters of the main plot: the SNR scale sits in the left gutter, the QSB scale in the
    /// right one. The SNR scale is derived from the whole data set
    /// (<paramref name="snrMin"/> to <paramref name="snrMax"/>), so it is omitted while the
    /// series is off; the QSB scale is the fixed 0 to <see cref="QsbDepthScaleDb"/> dB range
    /// the line is drawn against. Neither depends on the zoom window.
    /// </summary>
    private void DrawNoiseBandLabels(DrawingContext context, Rect noiseRect, double? snrMin, double? snrMax)
    {
        // Both series inset their top by 6 px (see DrawNoiseBand / DrawQsbSeries), so the
        // scale extremes have to line up with that same plot area, not the band border.
        var plotTop = noiseRect.Top + 6;

        var snrTitle = CreateText("SNR (dB)", 9.5, snrMin.HasValue ? "#BBF7D0" : "#6B7280");
        DrawGutterTitle(context, snrTitle, noiseRect, isLeftGutter: true);

        if (snrMin.HasValue && snrMax.HasValue)
        {
            // A single SNR value across every session collapses the scale: the area is
            // drawn along the bottom, so that value is labelled there and the top is left
            // blank rather than repeating the same number twice.
            var isFlat = Math.Abs(snrMax.Value - snrMin.Value) < 0.05;
            if (!isFlat)
            {
                DrawScaleValue(context, snrMax.Value, plotTop, noiseRect, "#BBF7D0", isLeftGutter: true, isTop: true);
            }

            DrawScaleValue(context, snrMin.Value, noiseRect.Bottom, noiseRect, "#BBF7D0", isLeftGutter: true, isTop: false);
        }

        if (!ShowQsbSeries)
        {
            return;
        }

        var qsbTitle = CreateText("QSB (dB)", 9.5, "#FCA5A5");
        DrawGutterTitle(context, qsbTitle, noiseRect, isLeftGutter: false);
        DrawScaleValue(context, QsbDepthScaleDb, plotTop, noiseRect, "#FCA5A5", isLeftGutter: false, isTop: true);
        DrawScaleValue(context, 0, noiseRect.Bottom, noiseRect, "#FCA5A5", isLeftGutter: false, isTop: false);
    }

    private static void DrawGutterTitle(DrawingContext context, FormattedText title, Rect noiseRect, bool isLeftGutter)
    {
        var x = isLeftGutter
            ? Math.Max(0, noiseRect.Left - title.Width - 8)
            : noiseRect.Right + 8;

        context.DrawText(title, new Point(x, noiseRect.Top + (noiseRect.Height - title.Height) / 2));
    }

    /// <summary>
    /// Draws one end of a noise-band scale in the gutter. The label is pinned inside the band
    /// (top edge for the maximum, bottom edge for the minimum) rather than centered on the
    /// tick, so it never spills over the band border into the time axis or the plot above.
    /// </summary>
    private static void DrawScaleValue(
        DrawingContext context,
        double value,
        double tickY,
        Rect noiseRect,
        string colorHex,
        bool isLeftGutter,
        bool isTop)
    {
        var text = CreateText(value.ToString("0.#", CultureInfo.InvariantCulture), 9, colorHex);

        var x = isLeftGutter
            ? Math.Max(0, noiseRect.Left - text.Width - 8)
            : noiseRect.Right + 8;

        var y = isTop
            ? Math.Max(noiseRect.Top, tickY - text.Height)
            : Math.Min(noiseRect.Bottom - text.Height, tickY - text.Height);

        context.DrawText(text, new Point(x, y));
    }

    /// <summary>
    /// Draws the QSB fade depth as a solid red line inside the noise band, on top of the SNR
    /// area. The scale is fixed at 0 to <see cref="QsbDepthScaleDb"/> dB — the range the
    /// settings dialog allows — so the height means the same thing at any zoom level and
    /// stays comparable between sessions. NaN depth (fading off for that session) breaks the
    /// line, so a run of faded sessions reads as its own segment.
    /// </summary>
    private void DrawQsbSeries(DrawingContext context, Rect noiseRect, IReadOnlyList<PracticeTrendPoint> visible)
    {
        if (!ShowQsbSeries || visible.Count == 0)
        {
            return;
        }

        var pen = new Pen(new SolidColorBrush(QsbColor), 1.8);
        var runPoints = new List<Point>();

        for (var i = 0; i < visible.Count; i++)
        {
            var depth = visible[i].QsbDepthDb;
            if (double.IsNaN(depth))
            {
                DrawQsbRun(context, pen, runPoints);
                runPoints.Clear();
                continue;
            }

            var x = noiseRect.Left + (double)i / Math.Max(1, visible.Count - 1) * noiseRect.Width;
            var normalized = Math.Clamp(depth / QsbDepthScaleDb, 0, 1);
            var y = noiseRect.Bottom - normalized * (noiseRect.Height - 6);
            runPoints.Add(new Point(x, y));
        }

        DrawQsbRun(context, pen, runPoints);
    }

    private static void DrawQsbRun(DrawingContext context, Pen pen, List<Point> runPoints)
    {
        if (runPoints.Count == 0)
        {
            return;
        }

        // A single faded session surrounded by clean ones is a one-point run, which a
        // polyline cannot show. Give it a short horizontal stub so it is still visible.
        if (runPoints.Count == 1)
        {
            var point = runPoints[0];
            context.DrawLine(pen, new Point(point.X - 2, point.Y), new Point(point.X + 2, point.Y));
            return;
        }

        var geometry = new StreamGeometry();
        using (var gc = geometry.Open())
        {
            gc.BeginFigure(runPoints[0], false);
            for (var i = 1; i < runPoints.Count; i++)
            {
                gc.LineTo(runPoints[i]);
            }

            gc.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    private static void DrawTimeAxis(
        DrawingContext context,
        Rect chartRect,
        double axisY,
        IReadOnlyList<PracticeTrendPoint> visible)
    {
        if (visible.Count == 0)
        {
            return;
        }

        var axisPen = new Pen(new SolidColorBrush(Color.Parse("#6B7280")), 1);
        context.DrawLine(axisPen, new Point(chartRect.Left, axisY), new Point(chartRect.Right, axisY));

        var tickCount = Math.Min(6, Math.Max(2, visible.Count));
        for (var tick = 0; tick < tickCount; tick++)
        {
            var ratio = tickCount == 1 ? 0 : (double)tick / (tickCount - 1);
            var x = chartRect.Left + ratio * chartRect.Width;
            var index = (int)Math.Round(ratio * Math.Max(0, visible.Count - 1), MidpointRounding.AwayFromZero);
            index = Math.Clamp(index, 0, visible.Count - 1);

            context.DrawLine(axisPen, new Point(x, axisY), new Point(x, axisY + 4));

            var label = CreateText(
                visible[index].RecordedAt.ToLocalTime().ToString("MM-dd HH:mm", CultureInfo.InvariantCulture),
                9.5,
                "#CBD5E1");
            context.DrawText(label, new Point(x - label.Width / 2, axisY + 4));
        }
    }

    private void DrawHoverOverlay(
        DrawingContext context,
        Rect chartRect,
        Rect noiseRect,
        double xAxisY,
        IReadOnlyList<PracticeTrendPoint> visible)
    {
        if (visible.Count == 0)
        {
            return;
        }

        var hoverBounds = new Rect(chartRect.Left, chartRect.Top, chartRect.Width, xAxisY - chartRect.Top + 20);
        if (!hoverBounds.Contains(_hoverPoint))
        {
            return;
        }

        var ratio = Math.Clamp((_hoverPoint.X - chartRect.Left) / chartRect.Width, 0, 1);
        var index = (int)Math.Round(ratio * Math.Max(0, visible.Count - 1), MidpointRounding.AwayFromZero);
        index = Math.Clamp(index, 0, visible.Count - 1);

        var point = visible[index];
        var x = chartRect.Left + (double)index / Math.Max(1, visible.Count - 1) * chartRect.Width;

        var crossPen = new Pen(new SolidColorBrush(Color.Parse("#9CA3AF")), 1, dashStyle: new DashStyle([4, 4], 0));
        context.DrawLine(crossPen, new Point(x, chartRect.Top), new Point(x, xAxisY + 2));

        var lines = new List<string>
        {
            point.RecordedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
        };

        if (ShowCharacterSeries)
        {
            lines.Add($"Character speed: {point.CharacterWpm:0.##} WPM");
        }

        if (ShowAverageSeries)
        {
            lines.Add($"Average speed: {point.AverageWpm:0.##} WPM");
        }

        if (ShowDailyRangeSeries)
        {
            lines.Add(double.IsNaN(point.DailyMaxWpm) || double.IsNaN(point.DailyMinWpm)
                ? "Daily range: no passing session"
                : $"Daily range: {point.DailyMinWpm:0.##} to {point.DailyMaxWpm:0.##} WPM");
        }

        if (ShowErrorSeries)
        {
            lines.Add($"Error rate: {point.ErrorRatePercent:0.##}%");
        }

        if (ShowLimitSeries)
        {
            lines.Add($"Error threshold: {point.ErrorThresholdPercent:0.##}%");
        }

        if (ShowNoiseSeries)
        {
            lines.Add(double.IsFinite(point.NoiseLevelDb)
                ? $"SNR: {-point.NoiseLevelDb:0.##} dB"
                : "SNR: off");
        }

        if (ShowQsbSeries)
        {
            lines.Add(point.QsbEnabled
                ? $"QSB: {point.QsbDepthDb:0.##} dB depth, {point.QsbPeriodSeconds:0.##} s period"
                : "QSB: off");
        }

        var texts = lines.Select(line => CreateText(line, 11, "#F9FAFB")).ToArray();
        var width = texts.Max(x => x.Width) + 14;
        var height = texts.Sum(x => x.Height) + 12;

        var tooltipX = x + 10;
        if (tooltipX + width > chartRect.Right)
        {
            tooltipX = x - width - 10;
        }

        var tooltipY = Math.Clamp(_hoverPoint.Y + 10, chartRect.Top + 2, noiseRect.Bottom - height - 2);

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
    /// SNR range across the sessions of the whole data set that ran with noise, or
    /// <c>null</c> when none did. Like <see cref="GetSpeedMax"/> this reads
    /// <see cref="Items"/> rather than the visible slice, so zooming and panning never
    /// rescale the noise band under the user.
    /// </summary>
    private (double Min, double Max)? GetSnrRange() => GetSnrRange(Items);

    internal static (double Min, double Max)? GetSnrRange(IReadOnlyList<PracticeTrendPoint>? points)
    {
        // Stored noise_level_db is relative to the CW signal; the UI shows the
        // signal-to-noise ratio, which is its negation (SNR = -NoiseLevelDb).
        var snrs = (points ?? [])
            .Where(x => double.IsFinite(x.NoiseLevelDb))
            .Select(x => -x.NoiseLevelDb)
            .ToArray();
        return snrs.Length == 0 ? null : (snrs.Min(), snrs.Max());
    }

    private double GetSpeedMax()
    {
        var points = Items;
        if (points is null || points.Count == 0)
        {
            return 10;
        }

        var maxSpeed = points.Max(x => Math.Max((double)x.CharacterWpm, x.AverageWpm));
        if (maxSpeed <= 0)
        {
            return 10;
        }

        return Math.Max(10, Math.Ceiling(maxSpeed / 5.0) * 5.0);
    }

    private double GetPercentMax() => GetPercentScale(Items, ErrorRateCeilingPercent);

    /// <summary>
    /// The full scale of the percent axis: the highest error rate or threshold of all the sessions,
    /// rounded up to a multiple of <see cref="PercentScaleStep"/>, at least one step and at most the ceiling.
    /// </summary>
    internal static double GetPercentScale(IReadOnlyList<PracticeTrendPoint>? points, double ceilingPercent)
    {
        var ceiling = double.IsFinite(ceilingPercent)
            ? Math.Clamp(ceilingPercent, TrendsPreferences.MinErrorRateCeilingPercent, TrendsPreferences.MaxErrorRateCeilingPercent)
            : TrendsPreferences.DefaultErrorRateCeilingPercent;

        var highest = 0.0;
        foreach (var point in points ?? [])
        {
            if (double.IsFinite(point.ErrorRatePercent))
            {
                highest = Math.Max(highest, point.ErrorRatePercent);
            }

            if (double.IsFinite(point.ErrorThresholdPercent))
            {
                highest = Math.Max(highest, point.ErrorThresholdPercent);
            }
        }

        return Math.Min(Math.Max(PercentScaleStep, Math.Ceiling(highest / PercentScaleStep) * PercentScaleStep), ceiling);
    }

    /// <summary>
    /// The view (start and span, fractions of the session index range) that shows the
    /// sessions of the last <paramref name="days"/> calendar days, counted back from the
    /// newest session's local day: the newest session always ends the view, so an opening
    /// after a break still shows the latest work. At least two sessions stay visible, like
    /// the zoom allows; 0 or less (or too few sessions) shows them all.
    /// </summary>
    internal static (double Start, double Span) GetViewForDays(IReadOnlyList<PracticeTrendPoint> ordered, double days)
    {
        if (!double.IsFinite(days) || days < 1 || ordered.Count <= 2)
        {
            return (0, 1);
        }

        var lastIndex = ordered.Count - 1;
        var firstDay = ordered[lastIndex].RecordedAt.ToLocalTime().Date.AddDays(-(Math.Round(days) - 1));
        var startIndex = 0;
        while (startIndex < lastIndex && ordered[startIndex].RecordedAt.ToLocalTime().Date < firstDay)
        {
            startIndex++;
        }

        startIndex = Math.Min(startIndex, lastIndex - 1);
        var start = (double)startIndex / lastIndex;
        return (start, 1 - start);
    }

    /// <summary>
    /// The calendar days a run of sessions covers, from the first one's local day to the last
    /// one's, both included; 0 for no sessions.
    /// </summary>
    internal static double CountDays(IReadOnlyList<PracticeTrendPoint> visible)
    {
        if (visible.Count == 0)
        {
            return 0;
        }

        return (visible[^1].RecordedAt.ToLocalTime().Date - visible[0].RecordedAt.ToLocalTime().Date).Days + 1;
    }

    /// <summary>
    /// Writes the days the user is now looking at back to <see cref="VisibleDays"/> without
    /// moving the view, after a zoom or a pan. While the whole data set is visible (never
    /// zoomed in) it keeps whatever it held, so merely opening and closing changes nothing.
    /// </summary>
    private void ReportVisibleDays()
    {
        var points = Items;
        if (points is null || points.Count <= 2)
        {
            return;
        }

        var ordered = points.OrderBy(x => x.RecordedAt).ToArray();
        var visible = GetVisibleSlice(ordered);
        var days = visible.Count == ordered.Length && VisibleDays <= 0 ? 0 : CountDays(visible);

        _isReportingVisibleDays = true;
        try
        {
            VisibleDays = days;
        }
        finally
        {
            _isReportingVisibleDays = false;
        }
    }

    private IReadOnlyList<PracticeTrendPoint> GetVisibleSlice(IReadOnlyList<PracticeTrendPoint> ordered)
    {
        if (ordered.Count <= 2)
        {
            return ordered;
        }

        // Slice by index rather than by absolute time. The series are drawn evenly spaced
        // by index, so slicing the same way keeps zoom/pan consistent and — crucially —
        // always yields at least two points, even when the window lands in a time gap
        // between sparse sessions (which previously blanked the chart).
        var lastIndex = ordered.Count - 1;
        // The epsilon keeps a view set exactly on an index (GetViewForDays) from rounding
        // one session too far out.
        var startIndex = (int)Math.Floor(_viewStart * lastIndex + 1e-9);
        var endIndex = (int)Math.Ceiling((_viewStart + _viewSpan) * lastIndex - 1e-9);

        startIndex = Math.Clamp(startIndex, 0, lastIndex - 1);
        endIndex = Math.Clamp(endIndex, startIndex + 1, lastIndex);

        var slice = new PracticeTrendPoint[endIndex - startIndex + 1];
        for (var i = 0; i < slice.Length; i++)
        {
            slice[i] = ordered[startIndex + i];
        }

        return slice;
    }

    private static void DrawLineSeries(
        DrawingContext context,
        Rect rect,
        IReadOnlyList<PracticeTrendPoint> points,
        Func<PracticeTrendPoint, double> selector,
        double min,
        double max,
        Color color,
        bool isDashed = false)
    {
        if (points.Count == 0)
        {
            return;
        }

        var range = Math.Max(0.001, max - min);

        var geometry = new StreamGeometry();
        using (var gc = geometry.Open())
        {
            for (var i = 0; i < points.Count; i++)
            {
                var x = rect.Left + (double)i / Math.Max(1, points.Count - 1) * rect.Width;
                var normalized = (selector(points[i]) - min) / range;
                normalized = Math.Clamp(normalized, 0, 1);
                var y = rect.Bottom - normalized * rect.Height;

                if (i == 0)
                {
                    gc.BeginFigure(new Point(x, y), false);
                }
                else
                {
                    gc.LineTo(new Point(x, y));
                }
            }
        }

        var pen = isDashed
            ? new Pen(new SolidColorBrush(color), 1.6, dashStyle: new DashStyle([5, 4], 0))
            : new Pen(new SolidColorBrush(color), 1.8);

        context.DrawGeometry(null, pen, geometry);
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

    private static void DrawNoSeriesMessage(DrawingContext context, Rect bounds)
    {
        var text = CreateText("No active series. Enable at least one checkbox above.", 13, "#D1D5DB");
        context.DrawText(
            text,
            new Point(
                Math.Max(8, (bounds.Width - text.Width) / 2),
                Math.Max(8, (bounds.Height - text.Height) / 2)));
    }
}
