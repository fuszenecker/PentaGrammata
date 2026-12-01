using Microsoft.VisualStudio.TestTools.UnitTesting;
using PentaGrammata.Models;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Tests.ViewModels;

[TestClass]
public sealed class PracticeResultWindowViewModelTests
{
    [TestMethod]
    public void Constructor_MapsRowsAndSummaryFields()
    {
        var result = new PracticeResult
        {
            CharacterCount = 12,
            ErrorCount = 3,
            ErrorRatePercent = 25.0,
            IsSuccessful = false,
            Rows =
            [
                new PracticeResultRow
                {
                    SentGroup = "abc",
                    ReceivedGroup = "abd",
                    Difference = "..[!C]",
                },
            ],
        };

        var sut = new PracticeResultWindowViewModel(result);

        Assert.HasCount(1, sut.Rows);
        Assert.AreEqual("ABC", sut.Rows[0].SentGroup);
        Assert.AreEqual("ABD", sut.Rows[0].ReceivedGroup);
        Assert.AreEqual("12", sut.CharacterCountText);
        Assert.AreEqual("3", sut.ErrorsText);
        Assert.AreEqual("25.00%", sut.ErrorRateText);
        Assert.AreEqual(StatusLevel.Error, sut.ResultStatus);
    }

    [TestMethod]
    public void Constructor_ParsesDifferenceIntoColoredSegments()
    {
        var result = new PracticeResult
        {
            CharacterCount = 5,
            ErrorCount = 1,
            ErrorRatePercent = 20,
            IsSuccessful = true,
            Rows =
            [
                new PracticeResultRow
                {
                    SentGroup = "abc",
                    ReceivedGroup = "axc",
                    Difference = ".[+yz][-q][!A] ",
                },
            ],
        };

        var sut = new PracticeResultWindowViewModel(result);
        var segments = sut.Rows[0].DifferenceSegments;

        Assert.HasCount(5, segments);
        Assert.AreEqual(".", segments[0].Text);
        Assert.AreEqual(DiffSegmentKind.Unchanged, segments[0].Kind);

        Assert.AreEqual("yz", segments[1].Text);
        Assert.AreEqual(DiffSegmentKind.Inserted, segments[1].Kind);

        Assert.AreEqual("q", segments[2].Text);
        Assert.AreEqual(DiffSegmentKind.Deleted, segments[2].Kind);

        Assert.AreEqual("A", segments[3].Text);
        Assert.AreEqual(DiffSegmentKind.Substituted, segments[3].Kind);

        Assert.AreEqual(" ", segments[4].Text);
        Assert.AreEqual(DiffSegmentKind.Unchanged, segments[4].Kind);
        Assert.AreEqual(StatusLevel.Success, sut.ResultStatus);
    }

    [TestMethod]
    public void Constructor_SubstitutedPunctuation_IsColoredAsSubstitutedNotUnchanged()
    {
        // Regression: a substituted "." used to parse as the "match" marker and render
        // gray, making punctuation errors invisible in the differences column.
        var sut = BuildViewModelForDifference(".[!.][!,].");
        var segments = sut.Rows[0].DifferenceSegments;

        Assert.HasCount(4, segments);
        Assert.AreEqual(".", segments[0].Text);
        Assert.AreEqual(DiffSegmentKind.Unchanged, segments[0].Kind);

        Assert.AreEqual(".", segments[1].Text);
        Assert.AreEqual(DiffSegmentKind.Substituted, segments[1].Kind);

        Assert.AreEqual(",", segments[2].Text);
        Assert.AreEqual(DiffSegmentKind.Substituted, segments[2].Kind);

        Assert.AreEqual(".", segments[3].Text);
        Assert.AreEqual(DiffSegmentKind.Unchanged, segments[3].Kind);
    }

    [TestMethod]
    public void Constructor_SubstitutedProsign_IsKeptAsOneSubstitutedSegment()
    {
        var sut = BuildViewModelForDifference("[!<bk>]");
        var segments = sut.Rows[0].DifferenceSegments;

        Assert.HasCount(1, segments);
        Assert.AreEqual("<bk>", segments[0].Text);
        Assert.AreEqual(DiffSegmentKind.Substituted, segments[0].Kind);
    }

    [TestMethod]
    public void CloseCommand_RaisesCloseRequested()
    {
        var sut = new PracticeResultWindowViewModel(new PracticeResult());
        var closeRequests = 0;
        sut.CloseRequested += () => closeRequests++;

        sut.CloseCommand.Execute(null);

        Assert.AreEqual(1, closeRequests);
    }

    [TestMethod]
    public void Rows_ShowMultiWordItemsWithSpacesThatDoNotBreak_NeverUnderscores()
    {
        var result = new PracticeResult
        {
            CharacterCount = 7,
            Rows = [new PracticeResultRow { SentGroup = "new_york", ReceivedGroup = "new_yorx", Difference = "... ...[!K]" }],
        };

        var sut = new PracticeResultWindowViewModel(result);

        Assert.AreEqual("NEW\u00A0YORK", sut.Rows[0].SentGroup);
        Assert.AreEqual("NEW\u00A0YORX", sut.Rows[0].ReceivedGroup);
        Assert.DoesNotContain("_", sut.Rows[0].SentGroup + sut.Rows[0].ReceivedGroup);
    }

    private static PracticeResultWindowViewModel BuildViewModelForDifference(string difference)
    {
        var result = new PracticeResult
        {
            CharacterCount = 5,
            ErrorCount = 1,
            ErrorRatePercent = 20,
            IsSuccessful = true,
            Rows = [new PracticeResultRow { SentGroup = "a", ReceivedGroup = "b", Difference = difference }],
        };

        return new PracticeResultWindowViewModel(result);
    }
}
