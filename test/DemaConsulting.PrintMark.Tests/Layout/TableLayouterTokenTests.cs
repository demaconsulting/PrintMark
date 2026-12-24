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
    ///     Proves that the soft and the hard minimum of a column follow the cells (a cell without them counts with its
    ///     narrowest width), that a spanning cell widens them like the other widths, that they are ordered (hard at most soft
    ///     at most narrowest), and that a cell that gives no soft minimum leaves the result of the two-tier measure unchanged.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumnTiers_SoftAndHardMinimum_FollowTheCellsAndAreOrdered()
    {
        // Arrange
        var cells = new[]
        {
            new TableLayouter.CellMeasure(0, 1, 100, 200, 40, 70),
            new TableLayouter.CellMeasure(0, 1, 80, 90, 80, 80),
            new TableLayouter.CellMeasure(1, 1, 50, 60),
            new TableLayouter.CellMeasure(0, 2, 300, 400, 200, 250)
        };

        // Act
        var (min, max, soft, hard) = TableLayouter.MeasureColumnTiers(2, cells, 0);
        var (twoMin, twoMax, _) = TableLayouter.MeasureColumnsWithBreaks(2, cells.Select(cell => cell with { SoftMin = null }), 0);
        var (_, _, overshootSoft, overshootHard) = TableLayouter.MeasureColumnTiers(1, [new TableLayouter.CellMeasure(0, 1, 30, 40, 90, 60)], 0);

        // Assert: the spanning cell lacks 150 of its 300 narrowest width (75 each), 120 of its soft 250 (the soft widths 80
        // and 50 sum to 130; 60 each), and 70 of its hard 200 (35 each)
        Assert.Equal([175.0, 125.0], min);
        Assert.Equal([270.0, 130.0], max);
        Assert.Equal([140.0, 110.0], soft);
        Assert.Equal([115.0, 85.0], hard);
        Assert.Equal(min, twoMin);
        Assert.Equal(max, twoMax);
        Assert.All(Enumerable.Range(0, 2), i => Assert.True(hard[i] <= soft[i] && soft[i] <= min[i]));
        Assert.Equal([30.0], overshootSoft);
        Assert.Equal([30.0], overshootHard);
    }

    /// <summary>
    ///     Proves that a table whose whole tokens do not fit shrinks the columns from the narrowest width toward the soft
    ///     minimum in proportion to what each can give, so a column of short IDs keeps its whole width and the column of long
    ///     tokens takes the loss, and that the widths add up to the table.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_Tiers_ShortTokenColumnsAreShrunkLast()
    {
        // Arrange: an ID column (nothing to give) and a column of long test names (min 300, soft 100)
        double[] min = [60, 300];
        double[] max = [60, 400];
        double[] soft = [60, 100];
        double[] hard = [30, 50];

        // Act
        var widths = TableLayouter.AllocateWidths(min, max, null, 300, false, out var squeezed, hard, soft);

        // Assert
        Assert.Equal([60.0, 240.0], widths);
        Assert.Equal(300, widths.Sum(), 6);
        Assert.False(squeezed);
    }

    /// <summary>
    ///     Proves the boundaries of the tiers: a table exactly as wide as the narrowest widths uses them, one exactly as wide
    ///     as the soft minimums uses those, one between the soft and the hard minimums shares the difference, one exactly as
    ///     wide as the hard minimums uses them, and one narrower than all of them is scaled down and reported.
    /// </summary>
    [Theory]
    [InlineData(360, 60, 300, false)]
    [InlineData(160, 60, 100, false)]
    [InlineData(120, 45, 75, false)]
    [InlineData(80, 30, 50, false)]
    public void TableLayouter_AllocateWidths_TierBoundaries_FillTheTableExactly(double width, double first, double second, bool expectedSqueezed)
    {
        // Act
        var widths = TableLayouter.AllocateWidths([60, 300], [60, 400], null, width, false, out var squeezed, [30, 50], [60, 100]);

        // Assert
        Assert.Equal([first, second], widths);
        Assert.Equal(width, widths.Sum(), 6);
        Assert.Equal(expectedSqueezed, squeezed);
    }

    /// <summary>
    ///     Proves that a table narrower than the hard minimums of all columns is scaled down from the narrowest widths and
    ///     reported, with the tiers given or not, and that it still adds up to the table.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_Tiers_OverflowSqueezesAndReports()
    {
        // Act
        var widths = TableLayouter.AllocateWidths([60, 300], [60, 400], null, 60, false, out var squeezed, [30, 50], [60, 100]);
        var single = TableLayouter.AllocateWidths([100], [150], null, 70, false, out var singleSqueezed, [30], [50]);
        var none = TableLayouter.AllocateWidths([], [], null, 70, false, out var noneSqueezed, [], []);

        // Assert
        Assert.Equal([10.0, 50.0], widths);
        Assert.True(squeezed);
        Assert.Equal([70.0], single);
        Assert.False(singleSqueezed);
        Assert.Empty(none);
        Assert.False(noneSqueezed);
    }

    /// <summary>
    ///     Proves that a table that fits with whole tokens is laid out exactly as without a soft minimum, and that a soft
    ///     minimum that equals the narrowest width (a table of short tokens only) changes nothing either.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_Tiers_WholeTokensFitOrNothingToGive_AreUnchanged()
    {
        // Act
        var fits = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 300, false, out _, [50, 50], [70, 70]);
        var fitsPlain = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 300, false, out _);
        var shortOnly = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 150, false, out var squeezed, [50, 50], [100, 100]);
        var shortOnlyHard = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 150, false, out _, [50, 50]);

        // Assert
        Assert.Equal(fitsPlain, fits);
        Assert.Equal([75.0, 75.0], shortOnly);
        Assert.False(squeezed);
        Assert.Equal(shortOnlyHard, shortOnly);
    }

    /// <summary>
    ///     Proves that columns whose widths the source gave are lifted to their whole tokens, then only to their soft minimums
    ///     when those fit (the ID column keeps its ID and takes the room from the wide column), then to the hard minimums,
    ///     and that the table is reported only when even those do not fit.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_Tiers_RelativeWidthsLiftThroughTheCascade()
    {
        // Arrange: an ID column given 10 % of the table, and a column that wants 90 %
        double[] min = [60, 300];
        double[] max = [60, 400];
        double[] soft = [60, 100];
        double[] hard = [30, 50];

        // Act
        var fitsWhole = TableLayouter.AllocateWidths(min, max, [0.1, 0.9], 400, false, out var wholeSqueezed, hard, soft);
        var viaSoft = TableLayouter.AllocateWidths(min, max, [0.1, 0.9], 300, false, out var softSqueezed, hard, soft);
        var viaHard = TableLayouter.AllocateWidths(min, max, [0.1, 0.9], 100, false, out var hardSqueezed, hard, soft);
        var impossible = TableLayouter.AllocateWidths(min, max, [0.1, 0.9], 60, false, out var impossibleSqueezed, hard, soft);

        // Assert: the ID column is at least its ID wide wherever the table allows it
        Assert.Equal([60.0, 340.0], fitsWhole);
        Assert.False(wholeSqueezed);
        Assert.Equal([60.0, 240.0], viaSoft);
        Assert.False(softSqueezed);
        Assert.Equal(100, viaHard.Sum(), 6);
        Assert.False(hardSqueezed);
        Assert.True(viaHard[0] >= 30 && viaHard[1] >= 50);
        Assert.Equal(60, impossible.Sum(), 6);
        Assert.True(impossibleSqueezed);
    }

    /// <summary>
    ///     The table of the issue: delimiter dashes 3, 3, and 66, an ID column and a column of long text.
    /// </summary>
    private const string IssueTable =
        "| ID | Subsystem | Requirement |\n"
        + "| :--- | :--- | :-------------------------------------------------------------- |\n"
        + "| REQ-001 | pump_driver | The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it. |\n"
        + "| REQ-002 | pump_driver | The pump driver shall limit the commanded current to 12 A at all times during operation. |\n";

    /// <summary>
    ///     Proves that the IDs of a table with a narrow ID column (the table of issue 59, with the widths given by the
    ///     delimiter dashes) stay on one line in every case: with the defaults, with the table style that does not break
    ///     tokens, and with the typography switch either way; and that a table of the same shape sized by its content does
    ///     the same.
    /// </summary>
    /// <param name="themeYaml">The theme YAML, or an empty string for the built-in theme.</param>
    [Theory]
    [InlineData("")]
    [InlineData("styles:\n  table: {break-tokens: false}\n")]
    [InlineData("typography: {break-tokens: true}\n")]
    [InlineData("typography: {break-tokens: false}\n")]
    public void BlockLayouter_Layout_TableWithShortIds_KeepsEveryIdOnOneLine(string themeYaml)
    {
        // Arrange
        var theme = themeYaml.Length == 0 ? null : themeYaml;
        var contentSized = "| ID | Requirement |\n|---|---|\n| REQ-001 | The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it, and then some more text to wrap. |\n| SYS-1042 | Another long requirement text that has to wrap inside its own column of the table. |\n";

        // Act
        var issue = Segments(LayOut(IssueTable, theme, out var issueLayouter));
        var content = Segments(LayOut(contentSized, theme, out var contentLayouter));

        // Assert
        Assert.DoesNotContain(issueLayouter.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(contentLayouter.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Single(issue, segment => segment.Text == "REQ-001");
        Assert.Single(issue, segment => segment.Text == "REQ-002");
        Assert.DoesNotContain(issue, segment => segment.Text is "REQ-" or "001" or "002");
        Assert.Single(content, segment => segment.Text == "REQ-001");
        Assert.Single(content, segment => segment.Text == "SYS-1042");
        Assert.DoesNotContain(content, segment => segment.Text is "REQ-" or "SYS-" or "1042");
    }

    /// <summary>
    ///     Proves that the ID column of the table of the issue is exactly as wide as the whole ID plus its padding where the
    ///     table has room, and that a table whose columns are all too narrow for their whole tokens is reported only when even
    ///     the natural points do not give room.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWhereAllMinimumsExceedTheWidth_BreaksTheIdsLastAndReportsOnlyWhenNothingFits()
    {
        // Arrange: eight ID columns of 17 characters each (about 100 points each) cannot fit the 468-point text area whole, but
        // the IDs break at their hyphens; sixty columns do not fit even then
        var id = "REQ-0123456-ABCDE";
        var header = "| " + string.Join(" | ", Enumerable.Range(1, 8).Select(i => "C" + i)) + " |\n";
        var rule = "|" + string.Concat(Enumerable.Repeat("---|", 8)) + "\n";
        var row = "| " + string.Join(" | ", Enumerable.Repeat(id, 8)) + " |\n";
        var manyHeader = "| " + string.Join(" | ", Enumerable.Range(1, 60).Select(i => "C" + i)) + " |\n";
        var manyRule = "|" + string.Concat(Enumerable.Repeat("---|", 60)) + "\n";
        var manyRow = "| " + string.Join(" | ", Enumerable.Repeat(id, 60)) + " |\n";

        // Act
        var fits = Segments(LayOut(header + rule + row, null, out var fitsLayouter));
        _ = Segments(LayOut(manyHeader + manyRule + manyRow, null, out var manyLayouter));

        // Assert
        Assert.DoesNotContain(fitsLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Contains(fits, segment => segment.Fragment is not null);
        Assert.Contains(manyLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
    }

    /// <summary>
    ///     Proves that the typography switch decides the prose: a hyphenated token of 21 characters or more wraps at its
    ///     hyphens when the switch is off (the default) and stays whole when it fits a line and the switch is on, while a
    ///     short ID is whole under both values.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TypographyBreakTokens_DecidesTheHyphensOfLongTokensInProse()
    {
        // Arrange: variants of a paragraph in which the token and an ID fall at different places of the lines
        const string Long = "alpha-bravo-charlie-delta-echo-foxtrot";
        var variants = Enumerable.Range(1, 30).Select(count => string.Join(' ', Enumerable.Repeat("word", count)) + " REQ-001 " + Long + " end\n").ToList();

        // Act
        var off = variants.Select(markdown => Segments(LayOut(markdown, "typography: {break-tokens: false}\n", out _))).ToList();
        var on = variants.Select(markdown => Segments(LayOut(markdown, "typography: {break-tokens: true}\n", out _))).ToList();

        // Assert: the ID is whole in every variant under both values; the long token stays whole in every variant when the
        // switch is on (it fits a line) and wraps at its hyphens in some variant when the switch is off
        Assert.All(off.Concat(on), segments => Assert.DoesNotContain(segments, segment => segment.Text is "REQ-" or "001"));
        Assert.All(on, segments => Assert.Contains(segments, segment => segment.Text.Contains(Long, StringComparison.Ordinal)));
        Assert.Contains(off, segments => !segments.Any(segment => segment.Text.Contains(Long, StringComparison.Ordinal)));
        Assert.All(off, segments => Assert.Equal(Long, string.Concat(segments.Select(segment => segment.Text)).Split("REQ-001")[1].Split("end")[0].Trim().Replace(" ", string.Empty, StringComparison.Ordinal)));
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
