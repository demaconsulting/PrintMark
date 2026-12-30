namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for <see cref="LineSpec"/>: reading the <c>lines</c> of a listing (ranges such as <c>10-40,55</c>) and
///     choosing those lines from the text of a file.
/// </summary>
public class LineSpecTests
{
    /// <summary>
    ///     Proves that well-formed text is read as ranges in the order written, with white space around items ignored and a
    ///     single number as a range of one line.
    /// </summary>
    [Fact]
    public void LineSpec_TryParse_WellFormedText_GivesRangesInOrderWritten()
    {
        // Act
        var ok = LineSpec.TryParse(" 10-40 , 55,3 - 4,7-7", out var ranges, out var problem);

        // Assert
        Assert.True(ok);
        Assert.Equal(string.Empty, problem);
        Assert.Equal([new LineRange(10, 40), new LineRange(55, 55), new LineRange(3, 4), new LineRange(7, 7)], ranges);
    }

    /// <summary>
    ///     Proves that text that is not a list of ranges is refused with a message that shows the accepted form, and gives no
    ///     range: an empty text or item, zero, a sign, a range that runs backwards, an open range, three numbers, and words.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("1,,2")]
    [InlineData("1,")]
    [InlineData("0")]
    [InlineData("0-5")]
    [InlineData("-3")]
    [InlineData("+3")]
    [InlineData("40-10")]
    [InlineData("10-")]
    [InlineData("1-2-3")]
    [InlineData("a-b")]
    [InlineData("1;2")]
    [InlineData("1 2")]
    [InlineData("99999999999")]
    public void LineSpec_TryParse_MalformedText_IsRefusedWithMessage(string text)
    {
        // Act
        var ok = LineSpec.TryParse(text, out var ranges, out var problem);

        // Assert
        Assert.False(ok);
        Assert.Empty(ranges);
        Assert.Contains("10-40,55", problem, StringComparison.Ordinal);
        Assert.Contains($"'{text}'", problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that no range, or an empty list, chooses the whole file with no problem.
    /// </summary>
    [Fact]
    public void LineSpec_Select_NoRanges_ChoosesTheWholeFile()
    {
        // Act
        var none = LineSpec.Select("a\nb\nc", null);
        var empty = LineSpec.Select("a\nb\nc", []);

        // Assert
        Assert.Equal(new LineSelection("a\nb\nc", 1, null), none);
        Assert.Equal(new LineSelection("a\nb\nc", 1, null), empty);
    }

    /// <summary>
    ///     Proves that the lines of the ranges are shown in the order of the file, once each, however the ranges are written
    ///     or overlap, and that the first line chosen is where a diagnostic about the text is located.
    /// </summary>
    [Fact]
    public void LineSpec_Select_Ranges_ChoosesLinesInFileOrderOnce()
    {
        // Arrange
        const string text = "l1\nl2\nl3\nl4\nl5\nl6";

        // Act
        var selection = LineSpec.Select(text, [new LineRange(5, 6), new LineRange(2, 3), new LineRange(3, 4)]);

        // Assert
        Assert.Equal("l2\nl3\nl4\nl5\nl6", selection.Text);
        Assert.Equal(2, selection.FirstLine);
        Assert.Null(selection.Problem);
    }

    /// <summary>
    ///     Proves that a range that runs past the end of the file is cut there and reported, while the lines that exist are
    ///     still shown.
    /// </summary>
    [Fact]
    public void LineSpec_Select_RangePastTheEnd_IsCutAndReported()
    {
        // Act
        var selection = LineSpec.Select("a\nb\nc", [new LineRange(2, 9)]);

        // Assert
        Assert.Equal("b\nc", selection.Text);
        Assert.Equal(2, selection.FirstLine);
        Assert.Equal("lines 2-9 (cut at the end of the file); the file has 3 lines.", selection.Problem);
    }

    /// <summary>
    ///     Proves that a range that starts past the end adds nothing and is reported, and that when no line is chosen at
    ///     all the whole file is shown (and the report says so).
    /// </summary>
    [Fact]
    public void LineSpec_Select_NoLineChosen_ShowsTheWholeFileAndReports()
    {
        // Act
        var some = LineSpec.Select("a\nb", [new LineRange(1, 1), new LineRange(7, 8)]);
        var none = LineSpec.Select("a", [new LineRange(7, 7)]);
        var empty = LineSpec.Select(string.Empty, [new LineRange(1, 1)]);

        // Assert
        Assert.Equal(new LineSelection("a", 1, "lines 7-8 (past the end of the file); the file has 2 lines."), some);
        Assert.Equal(new LineSelection("a", 1, "line 7 (past the end of the file); the file has 1 line and no line was chosen, so the whole file is shown."), none);
        Assert.Equal(string.Empty, empty.Text);
        Assert.Contains("the file has 0 lines and no line was chosen", empty.Problem, StringComparison.Ordinal);
    }
}
