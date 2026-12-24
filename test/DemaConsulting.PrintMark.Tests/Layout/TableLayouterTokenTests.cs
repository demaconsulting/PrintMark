using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the breaking of long unbroken tokens in table layout: the hard minimum of the columns in
///     <see cref="TableLayouter"/>, and the way <see cref="BlockLayouter"/> passes the theme switches to the text of cells,
///     inline code, and other text and reports the table that cannot fit even with broken tokens.
/// </summary>
public class TableLayouterTokenTests
{
    /// <summary>
    ///     Proves that the hard minimum of a column is decided by its widest cell (a cell without one counts with its
    ///     narrowest width), that a spanning cell widens it like the other widths, and that it is never above the narrowest
    ///     width.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumnsWithBreaks_HardMinimum_FollowsTheCellsAndNeverExceedsTheNarrowest()
    {
        // Arrange
        var cells = new[]
        {
            new TableLayouter.CellMeasure(0, 1, 100, 200, 40),
            new TableLayouter.CellMeasure(0, 1, 80, 90, 80),
            new TableLayouter.CellMeasure(1, 1, 50, 60),
            new TableLayouter.CellMeasure(0, 2, 300, 400, 200)
        };

        // Act
        var (min, max, hard) = TableLayouter.MeasureColumnsWithBreaks(2, cells, 0);
        var (twoMin, twoMax) = TableLayouter.MeasureColumns(2, cells, 0);
        var (_, _, overshoot) = TableLayouter.MeasureColumnsWithBreaks(1, [new TableLayouter.CellMeasure(0, 1, 30, 40, 90)], 0);

        // Assert: the spanning cell lacks 150 of its 300 narrowest width, so each column gets 75 more; its hard minimum 200
        // lacks 70 of the hard widths 80 and 50, so each gets 35 more
        Assert.Equal([175.0, 125.0], min);
        Assert.Equal([270.0, 130.0], max);
        Assert.Equal([115.0, 85.0], hard);
        Assert.Equal(min, twoMin);
        Assert.Equal(max, twoMax);
        Assert.Equal([30.0], overshoot);
    }

    /// <summary>
    ///     Proves that a table whose whole words do not fit, but whose tokens do when they break, shares the width between
    ///     the hard minimums without a report, and that the same columns without a hard minimum are scaled and reported.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_HardMinimumFits_SharesTheWidthAndIsNotSqueezed()
    {
        // Arrange
        double[] min = [300, 100];
        double[] max = [400, 100];
        double[] hard = [100, 100];

        // Act
        var broken = TableLayouter.AllocateWidths(min, max, null, 300, false, out var brokenSqueezed, hard);
        var whole = TableLayouter.AllocateWidths(min, max, null, 300, false, out var wholeSqueezed);

        // Assert: the long column takes the room, the short one keeps its word
        Assert.Equal([200.0, 100.0], broken);
        Assert.False(brokenSqueezed);
        Assert.Equal([225.0, 75.0], whole);
        Assert.True(wholeSqueezed);
    }

    /// <summary>
    ///     Proves that a table that fits with whole words, or that fits at its widest widths, is laid out exactly as without a
    ///     hard minimum.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_WholeWordsFit_AreUnchangedByTheHardMinimum()
    {
        // Act
        var between = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 300, false, out var betweenSqueezed, [50, 50]);
        var betweenPlain = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 300, false, out _);
        var roomy = TableLayouter.AllocateWidths([100, 100], [150, 100], null, 300, true, out _, [50, 50]);
        var roomyPlain = TableLayouter.AllocateWidths([100, 100], [150, 100], null, 300, true, out _);

        // Assert
        Assert.Equal(betweenPlain, between);
        Assert.False(betweenSqueezed);
        Assert.Equal(roomyPlain, roomy);
    }

    /// <summary>
    ///     Proves that a table whose columns do not fit even at their hard minimums is scaled down and reported, as a table
    ///     without a hard minimum is.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_HardMinimumDoesNotFit_IsSqueezed()
    {
        // Act
        var widths = TableLayouter.AllocateWidths([300, 300], [400, 400], null, 300, false, out var squeezed, [200, 200]);

        // Assert
        Assert.Equal([150.0, 150.0], widths);
        Assert.True(squeezed);
    }

    /// <summary>
    ///     Proves that columns whose relative widths from the source are too narrow for whole words are lifted only to their
    ///     hard minimums when those fit, and are reported only when they do not.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_RelativeWidths_LiftToTheHardMinimumBeforeSqueezing()
    {
        // Act
        var broken = TableLayouter.AllocateWidths([300, 300], [500, 500], [0.5, 0.5], 400, false, out var brokenSqueezed, [100, 100]);
        var whole = TableLayouter.AllocateWidths([300, 300], [500, 500], [0.5, 0.5], 400, false, out var wholeSqueezed);
        var impossible = TableLayouter.AllocateWidths([300, 300], [500, 500], [0.5, 0.5], 400, false, out var impossibleSqueezed, [250, 250]);

        // Assert
        Assert.Equal([200.0, 200.0], broken);
        Assert.False(brokenSqueezed);
        Assert.Equal([200.0, 200.0], whole);
        Assert.True(wholeSqueezed);
        Assert.Equal([200.0, 200.0], impossible);
        Assert.True(impossibleSqueezed);
    }

    /// <summary>
    ///     Lays out Markdown text with the built-in theme or one given as YAML.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="themeYaml">The theme YAML, or <see langword="null"/>.</param>
    /// <param name="layouter">Receives the layouter, for its diagnostics.</param>
    /// <returns>The rows.</returns>
    private static List<FlowRow> LayOut(string markdown, string? themeYaml, out BlockLayouter layouter)
    {
        var theme = themeYaml is null ? LayoutTestSupport.DefaultTheme() : TableTestSupport.BindTheme(themeYaml, out _);
        layouter = new BlockLayouter(theme, FontLibrary.Default);
        return [.. layouter.Layout(TableTestSupport.Parse(markdown).Document)];
    }

    /// <summary>
    ///     Gets the text segments of rows.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The segments in order.</returns>
    private static List<LineSegment> Segments(IEnumerable<FlowRow> rows) =>
        [.. rows.SelectMany(row => row.Items.OfType<RowText>()).SelectMany(text => text.Line.Segments)];

    /// <summary>
    ///     Proves that a table of long test names that cannot fit with whole words is laid out inside the frame without a
    ///     report, that the names are broken into fragments, and that the table style switch turns it back into the report
    ///     of before.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWithLongTokens_FitsWithoutReportUnlessSwitchedOff()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";
        var table = $"| A | B | C |\n|---|---|---|\n| {Name} | {Name} | {Name} |\n";

        // Act
        var on = LayOut(table, null, out var onLayouter);
        var off = LayOut(table, "styles:\n  table: {break-tokens: false}\n", out var offLayouter);

        // Assert
        Assert.DoesNotContain(onLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Single(offLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var fragments = Segments(on).Where(segment => segment.Fragment is not null).ToList();
        Assert.Equal(3, fragments.Count(segment => segment.Fragment!.IsFirst));
        Assert.All(fragments, segment => Assert.Equal(Name, segment.Fragment!.Whole));
        Assert.DoesNotContain(Segments(off), segment => segment.Fragment is not null);
        Assert.True(Segments(off).Count > 0);
    }

    /// <summary>
    ///     Proves that the flag of the text style follows the theme: table cells the table switch, inline code the inline
    ///     code switch, and other text the typography switch, each with its default.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_BreakTokensFlag_FollowsTheThemeSwitches()
    {
        // Arrange: a paragraph with plain and code text, and a table with both
        const string Markdown = "plain `code` text\n\n| h |\n|---|\n| cell `inside` |\n";

        // Act
        var defaults = Segments(LayOut(Markdown, null, out _));
        var flipped = Segments(LayOut(
            Markdown,
            "typography: {break-tokens: true}\nstyles:\n  table: {break-tokens: false}\n  inline-code: {break-tokens: false}\n",
            out _));

        // Assert: [plain, code, text, header, cell, inside]
        static bool Flag(List<LineSegment> segments, string text) => segments.First(segment => segment.Text.Contains(text, StringComparison.Ordinal)).Style.BreakTokens;
        Assert.False(Flag(defaults, "plain"));
        Assert.True(Flag(defaults, "code"));
        Assert.True(Flag(defaults, "h"));
        Assert.True(Flag(defaults, "cell"));
        Assert.True(Flag(defaults, "inside"));
        Assert.True(Flag(flipped, "plain"));
        Assert.False(Flag(flipped, "code"));
        Assert.False(Flag(flipped, "h"));
        Assert.False(Flag(flipped, "cell"));
        Assert.False(Flag(flipped, "inside"));
    }
}
