using System;
using System.Collections.Generic;
using Avalonia.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using PentaGrammata.Models;
using PentaGrammata.Views.Controls;

namespace PentaGrammata.Tests.Views.Controls;

[TestClass]
public sealed class TrendsTimelineChartTests
{
    private static PracticeTrendPoint Point(double errorRate, double threshold = 5) =>
        new() { RecordedAt = DateTimeOffset.UnixEpoch, ErrorRatePercent = errorRate, ErrorThresholdPercent = threshold };

    [TestMethod]
    public void GetPercentScale_CleanSessions_ShrinksToOneStep()
    {
        Assert.AreEqual(5, TrendsTimelineChart.GetPercentScale([Point(1.2), Point(3)], 25));
    }

    [TestMethod]
    public void GetPercentScale_StretchesToTheWorstSessionRoundedUpToFive()
    {
        Assert.AreEqual(15, TrendsTimelineChart.GetPercentScale([Point(2), Point(11.5)], 25));
    }

    [TestMethod]
    public void GetPercentScale_CoversTheHighestThreshold()
    {
        Assert.AreEqual(10, TrendsTimelineChart.GetPercentScale([Point(1, threshold: 8)], 25));
    }

    [TestMethod]
    [DataRow(25d, 25d)]
    [DataRow(60d, 60d)]
    [DataRow(100d, 80d)]
    public void GetPercentScale_StopsAtTheCeiling(double ceiling, double expected)
    {
        Assert.AreEqual(expected, TrendsTimelineChart.GetPercentScale([Point(80)], ceiling));
    }

    [TestMethod]
    [DataRow(1d, 5d)]
    [DataRow(500d, 100d)]
    [DataRow(double.NaN, 25d)]
    public void GetPercentScale_CeilingOutOfRange_IsClampedOrDefaulted(double ceiling, double expected)
    {
        Assert.AreEqual(expected, TrendsTimelineChart.GetPercentScale([Point(150)], ceiling));
    }

    [TestMethod]
    public void GetPercentScale_NoSessions_IsOneStep()
    {
        Assert.AreEqual(5, TrendsTimelineChart.GetPercentScale(null, 25));
        Assert.AreEqual(5, TrendsTimelineChart.GetPercentScale([], 25));
    }

    [TestMethod]
    public void GetPercentScale_IgnoresNonFiniteValues()
    {
        Assert.AreEqual(10, TrendsTimelineChart.GetPercentScale([Point(double.NaN, double.NaN), Point(7)], 25));
    }

    private static PracticeTrendPoint At(DateTime localTime, double noiseLevelDb = -10) =>
        new() { RecordedAt = new DateTimeOffset(localTime, TimeZoneInfo.Local.GetUtcOffset(localTime)), NoiseLevelDb = noiseLevelDb };

    [TestMethod]
    public void GetSnrRange_SkipsSessionsWithoutNoise()
    {
        var day = new DateTime(2026, 12, 1, 12, 0, 0);
        var range = TrendsTimelineChart.GetSnrRange([At(day, -10), At(day, double.NaN), At(day, -20)]);

        Assert.AreEqual((10.0, 20.0), range);
    }

    [TestMethod]
    public void GetSnrRange_NoSessionWithNoise_IsNull()
    {
        var day = new DateTime(2026, 12, 1, 12, 0, 0);

        Assert.IsNull(TrendsTimelineChart.GetSnrRange([At(day, double.NaN), At(day, double.NaN)]));
        Assert.IsNull(TrendsTimelineChart.GetSnrRange([]));
    }

    private static PracticeTrendPoint[] DailySessions(int days, int perDay)
    {
        var points = new List<PracticeTrendPoint>();
        var first = new DateTime(2026, 11, 1, 9, 0, 0);
        for (var d = 0; d < days; d++)
        {
            for (var s = 0; s < perDay; s++)
            {
                points.Add(At(first.AddDays(d).AddHours(s)));
            }
        }

        return [.. points];
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-3.0)]
    [DataRow(double.NaN)]
    public void GetViewForDays_NoDays_ShowsEverySession(double days)
    {
        Assert.AreEqual((0.0, 1.0), TrendsTimelineChart.GetViewForDays(DailySessions(10, 2), days));
    }

    [TestMethod]
    public void GetViewForDays_ShowsTheLastDaysCountedBackFromTheNewestSession()
    {
        var points = DailySessions(10, 2); // 20 sessions, 2 a day
        var (start, span) = TrendsTimelineChart.GetViewForDays(points, 3);

        // The last three days hold sessions 14 to 19 of 0 to 19.
        Assert.AreEqual(14.0 / 19, start, 1e-12);
        Assert.AreEqual(1 - 14.0 / 19, span, 1e-12);
    }

    [TestMethod]
    public void GetViewForDays_MoreDaysThanTheData_ShowsEverySession()
    {
        Assert.AreEqual((0.0, 1.0), TrendsTimelineChart.GetViewForDays(DailySessions(5, 2), 30));
    }

    [TestMethod]
    public void GetViewForDays_KeepsAtLeastTwoSessions()
    {
        var points = DailySessions(5, 1);
        var (start, _) = TrendsTimelineChart.GetViewForDays(points, 1);

        Assert.AreEqual(3.0 / 4, start, 1e-12);
    }

    [TestMethod]
    public void CountDays_CountsCalendarDaysBothIncluded()
    {
        var points = DailySessions(4, 3);

        Assert.AreEqual(4, TrendsTimelineChart.CountDays(points));
        Assert.AreEqual(1, TrendsTimelineChart.CountDays(points[..2]));
        Assert.AreEqual(0, TrendsTimelineChart.CountDays([]));
    }

    [TestMethod]
    [DataRow(KeyModifiers.Control)]
    [DataRow(KeyModifiers.Meta)]
    public void HandleKey_CommandArrows_ZoomInToTwoSessionsAndBackOutToAll(KeyModifiers modifiers)
    {
        var chart = new TrendsTimelineChart { Items = DailySessions(20, 1) };

        for (var i = 0; i < 50; i++) Assert.IsTrue(chart.HandleKey(Key.Right, modifiers));
        Assert.IsTrue(chart.VisibleDays is 2 or 3, $"zoomed in to {chart.VisibleDays} days");

        for (var i = 0; i < 50; i++) Assert.IsTrue(chart.HandleKey(Key.Left, modifiers));
        Assert.AreEqual(20d, chart.VisibleDays);
    }

    [TestMethod]
    public void HandleKey_PlainArrowsOnTheUnzoomedChart_KeepShowingEverySession()
    {
        var chart = new TrendsTimelineChart { Items = DailySessions(20, 1) };

        Assert.IsTrue(chart.HandleKey(Key.Left, KeyModifiers.None));
        Assert.IsTrue(chart.HandleKey(Key.Right, KeyModifiers.None));

        Assert.AreEqual(0d, chart.VisibleDays);
    }

    [TestMethod]
    [DataRow(Key.Up, KeyModifiers.None)]
    [DataRow(Key.Enter, KeyModifiers.Control)]
    [DataRow(Key.Right, KeyModifiers.Shift)]
    [DataRow(Key.Left, KeyModifiers.Alt)]
    [DataRow(Key.Right, KeyModifiers.Control | KeyModifiers.Shift)]
    public void HandleKey_AnythingElse_IsLeftToTheWindow(Key key, KeyModifiers modifiers)
    {
        var chart = new TrendsTimelineChart { Items = DailySessions(20, 1), VisibleDays = 5 };

        Assert.IsFalse(chart.HandleKey(key, modifiers));
        Assert.AreEqual(5d, chart.VisibleDays);
    }

    [TestMethod]
    public void HandleKey_WithoutSessions_DoesNothingHarmful()
    {
        var chart = new TrendsTimelineChart();

        Assert.IsTrue(chart.HandleKey(Key.Right, KeyModifiers.Control));
        Assert.IsTrue(chart.HandleKey(Key.Left, KeyModifiers.None));
        Assert.AreEqual(0d, chart.VisibleDays);
    }
}
