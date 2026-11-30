using System;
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
}
