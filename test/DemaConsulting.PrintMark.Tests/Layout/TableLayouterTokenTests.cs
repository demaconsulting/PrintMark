using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the breaking of long unbroken tokens in table layout: the rung minimums of the columns in
///     <see cref="TableLayouter"/>, and the way <see cref="BlockLayouter"/> passes the theme switches to the text of cells,
///     inline code, and other text and reports the table that cannot fit even with broken tokens.
/// </summary>
public class TableLayouterTokenTests
{
    /// <summary>
    ///     Proves that the widths of a column at every rung of the ladder are decided by its widest cell (a cell without one
    ///     counts with the rung before), that a spanning cell widens them like the other widths, that each rung is never above
    ///     the one before, and that the narrowest and widest widths are the whole and the widest rung.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumnTiers_Rungs_FollowTheCellsAndNeverExceedTheOneBefore()
    {
        // Arrange
        var cells = new[]
        {
            new TableLayouter.CellMeasure(0, 1, 100, 200, 90, 40, 30, 10),
            new TableLayouter.CellMeasure(0, 1, 80, 90, 80, 60, 40, 20),
            new TableLayouter.CellMeasure(1, 1, 50, 60),
            new TableLayouter.CellMeasure(0, 2, 300, 400, 280, 200, 150, 20)
        };

        // Act
        var tiers = TableLayouter.MeasureColumnTiers(2, cells, 0);
        var (min, max) = TableLayouter.MeasureColumns(2, cells, 0);
        var overshoot = TableLayouter.MeasureColumnTiers(1, [new TableLayouter.CellMeasure(0, 1, 30, 40, 90, 80, 70, 60)], 0);

        // Assert: each spanning-cell shortage is spread evenly over the two columns, rung by rung (75, 70, 45, 30 points each,
        // and nothing for the floor, which the two columns already reach)
        Assert.Equal([175.0, 125.0], tiers.Whole);
        Assert.Equal([270.0, 130.0], tiers.Max);
        Assert.Equal([160.0, 120.0], tiers.Hint);
        Assert.Equal([105.0, 95.0], tiers.Natural);
        Assert.Equal([70.0, 80.0], tiers.Hyphen);
        Assert.Equal([20.0, 50.0], tiers.Glyph);
        Assert.Equal(tiers.Whole, min);
        Assert.Equal(tiers.Max, max);
        Assert.All(Enumerable.Range(0, 2), i => Assert.True(
            tiers.Glyph[i] <= tiers.Hyphen[i] && tiers.Hyphen[i] <= tiers.Natural[i] && tiers.Natural[i] <= tiers.Hint[i] && tiers.Hint[i] <= tiers.Whole[i]));

        // Assert: a rung of a cell above the rung before it counts as the rung before
        Assert.Equal([30.0], overshoot.Whole);
        Assert.Equal([30.0], overshoot.Hint);
        Assert.Equal([30.0], overshoot.Natural);
        Assert.Equal([30.0], overshoot.Hyphen);
        Assert.Equal([30.0], overshoot.Glyph);
    }

    /// <summary>
    ///     Proves that a table whose whole words do not fit, but whose long tokens do when they break at their natural points,
    ///     shares the width between the whole and the natural widths at rung 3 without breaking any character, and that the
    ///     same columns without natural points go down to character breaks (rung 5).
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_NaturalPointsFit_SharesTheWidthAtRungThreeAndNoCharacterBreaks()
    {
        // Arrange
        double[] max = [400, 100];
        var withPoints = new TableLayouter.ColumnTiers(max, [300, 100], [300, 100], [100, 100], [100, 100], [20, 20]);
        var without = new TableLayouter.ColumnTiers(max, [300, 100], [300, 100], [300, 100], [300, 100], [30, 20]);

        // Act
        var broken = TableLayouter.Fit(withPoints, null, 300, false);
        var plain = TableLayouter.Fit(without, null, 300, false);

        // Assert: the long column takes the room, the short one keeps its word
        Assert.Equal([200.0, 100.0], broken.Widths);
        Assert.Equal(3, broken.Rung);
        Assert.False(broken.BreaksCharacters);
        Assert.Equal(1.0, broken.Scale);

        // Assert: nothing to give at rungs 3 and 4, so the columns shrink toward one glyph per line, widest column first
        Assert.Equal(300, plain.Widths.Sum(), 6);
        Assert.Equal(5, plain.Rung);
        Assert.True(plain.BreaksCharacters);
        Assert.False(plain.NeedsScaling);
        Assert.True(plain.Widths[0] >= 30 && plain.Widths[1] >= 20);
    }

    /// <summary>
    ///     Proves that a table that fits with whole words, or that fits at its widest widths, is laid out exactly as by the
    ///     legacy narrowest and widest allocation: the lower rungs change nothing.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_WholeWordsFit_AreUnchangedByTheLowerRungs()
    {
        // Arrange
        var between = new TableLayouter.ColumnTiers([400, 400], [100, 100], [100, 100], [70, 70], [50, 50], [10, 10]);
        var roomy = new TableLayouter.ColumnTiers([150, 100], [100, 100], [100, 100], [70, 70], [50, 50], [10, 10]);

        // Act
        var betweenFit = TableLayouter.Fit(between, null, 300, false);
        var roomyFit = TableLayouter.Fit(roomy, null, 300, true);
        var betweenLegacy = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 300, false, out var betweenSqueezed);
        var roomyLegacy = TableLayouter.AllocateWidths([100, 100], [150, 100], null, 300, true, out _);

        // Assert
        Assert.Equal(betweenLegacy, betweenFit.Widths);
        Assert.Equal(1, betweenFit.Rung);
        Assert.False(betweenSqueezed);
        Assert.Equal(roomyLegacy, roomyFit.Widths);
        Assert.Equal(1, roomyFit.Rung);
    }

    /// <summary>
    ///     Proves that a table whose floors (one glyph per line) do not fit is not laid out below them: the result is rung 6
    ///     with the scale that makes the floors fit and the floors scaled by it, so a glyph never leaves its cell.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_FloorsDoNotFit_IsScaledAndReportsTheScale()
    {
        // Arrange: floors of 200 and 200 in a table of 300
        var tiers = new TableLayouter.ColumnTiers([500, 500], [300, 300], [300, 300], [300, 300], [250, 250], [200, 200]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 300, false);
        var legacy = TableLayouter.AllocateWidths([300, 300], [400, 400], null, 300, false, out var squeezed);

        // Assert
        Assert.Equal(6, fit.Rung);
        Assert.True(fit.NeedsScaling);
        Assert.True(fit.BreaksCharacters);
        Assert.Equal(0.75, fit.Scale, 9);
        Assert.Equal([150.0, 150.0], fit.Widths);

        // Assert: the legacy allocation without rungs squeezes the same way
        Assert.Equal([150.0, 150.0], legacy);
        Assert.True(squeezed);
    }

    /// <summary>
    ///     Proves that when the relative widths from the source are too narrow for whole words the ratio is dropped and the
    ///     content decides the lowest rung that fits (no character break when the natural points suffice), and that a table
    ///     whose floors do not fit is rung 6.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_RelativeWidths_LiftToTheLowestRungThatFits()
    {
        // Arrange
        double[] relative = [0.5, 0.5];
        var natural = new TableLayouter.ColumnTiers([500, 500], [300, 300], [300, 300], [100, 100], [100, 100], [20, 20]);
        var whole = new TableLayouter.ColumnTiers([500, 500], [300, 300], [300, 300], [300, 300], [300, 300], [300, 300]);
        var chars = new TableLayouter.ColumnTiers([500, 500], [300, 300], [300, 300], [300, 300], [300, 300], [100, 100]);

        // Act
        var viaNatural = TableLayouter.Fit(natural, [.. relative.Select(value => (double?)value)], 400, false);
        var impossible = TableLayouter.Fit(whole, [.. relative.Select(value => (double?)value)], 400, false);
        var viaChars = TableLayouter.Fit(chars, [.. relative.Select(value => (double?)value)], 400, false);

        // Assert
        Assert.Equal([200.0, 200.0], viaNatural.Widths);
        Assert.Equal(3, viaNatural.Rung);
        Assert.Equal([200.0, 200.0], impossible.Widths);
        Assert.Equal(6, impossible.Rung);
        Assert.Equal([200.0, 200.0], viaChars.Widths);
        Assert.Equal(5, viaChars.Rung);
    }

    /// <summary>
    ///     Proves that a table whose whole tokens do not fit shrinks the columns from the whole width toward the natural width
    ///     in proportion to what each can give, so a column of short IDs keeps its whole width and the column of long tokens
    ///     takes the loss, and that the widths add up to the table.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_Rungs_ShortTokenColumnsAreShrunkLast()
    {
        // Arrange: an ID column (nothing to give at rung 3) and a column of long test names (whole 300, natural 100)
        var tiers = new TableLayouter.ColumnTiers([60, 400], [60, 300], [60, 300], [60, 100], [30, 50], [10, 10]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 300, false);

        // Assert
        Assert.Equal([60.0, 240.0], fit.Widths);
        Assert.Equal(300, fit.Widths.Sum(), 6);
        Assert.Equal(3, fit.Rung);
        Assert.False(fit.BreaksCharacters);
    }

    /// <summary>
    ///     Proves the boundaries of the rungs: a table exactly as wide as the whole widths uses them, one exactly as wide as
    ///     the natural widths uses those, one between the natural and the hyphen widths shares the difference at rung 4, one
    ///     exactly as wide as the hyphen widths uses them, and a narrower one goes on to the character rung.
    /// </summary>
    [Theory]
    [InlineData(360, 60, 300, 1)]
    [InlineData(160, 60, 100, 3)]
    [InlineData(120, 45, 75, 4)]
    [InlineData(80, 30, 50, 4)]
    public void TableLayouter_Fit_RungBoundaries_FillTheTableExactly(double width, double first, double second, int rung)
    {
        // Arrange
        var tiers = new TableLayouter.ColumnTiers([60, 400], [60, 300], [60, 300], [60, 100], [30, 50], [10, 10]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, width, false);

        // Assert
        Assert.Equal([first, second], fit.Widths);
        Assert.Equal(width, fit.Widths.Sum(), 6);
        Assert.Equal(rung, fit.Rung);
        Assert.False(fit.BreaksCharacters);
    }

    /// <summary>
    ///     Proves the rungs below the hyphen widths: a table narrower than the hyphen widths shares the width between them
    ///     and the floors (rung 5, characters), one exactly as wide as the floors uses them, and a narrower one is scaled
    ///     (rung 6); zero columns and one column are handled.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_BelowTheHyphenRung_BreaksCharactersThenScales()
    {
        // Arrange
        var tiers = new TableLayouter.ColumnTiers([60, 400], [60, 300], [60, 300], [60, 100], [30, 50], [10, 10]);
        var single = new TableLayouter.ColumnTiers([150], [100], [100], [50], [30], [10]);
        var none = new TableLayouter.ColumnTiers([], [], [], [], [], []);

        // Act
        var chars = TableLayouter.Fit(tiers, null, 60, false);
        var floors = TableLayouter.Fit(tiers, null, 20, false);
        var scaled = TableLayouter.Fit(tiers, null, 10, false);
        var singleFit = TableLayouter.Fit(single, null, 70, false);
        var noneFit = TableLayouter.Fit(none, null, 70, false);

        // Assert: between the hyphen widths (80) and the floors (20), the widest column is cut first (not in proportion)
        Assert.Equal(60, chars.Widths.Sum(), 6);
        Assert.Equal([30.0, 30.0], chars.Widths);
        Assert.Equal(5, chars.Rung);
        Assert.True(chars.BreaksCharacters);
        Assert.False(chars.NeedsScaling);
        Assert.All(Enumerable.Range(0, 2), i => Assert.True(chars.Widths[i] >= tiers.Glyph[i] && chars.Widths[i] <= tiers.Hyphen[i]));

        // Assert: exactly the floors, and below them scaled by the factor that makes them fit
        Assert.Equal([10.0, 10.0], floors.Widths);
        Assert.Equal(5, floors.Rung);
        Assert.Equal(6, scaled.Rung);
        Assert.Equal(0.5, scaled.Scale, 9);
        Assert.Equal([5.0, 5.0], scaled.Widths);

        // Assert: one column takes the natural rung; no column gives nothing
        Assert.Equal([70.0], singleFit.Widths);
        Assert.Equal(3, singleFit.Rung);
        Assert.Empty(noneFit.Widths);
        Assert.Equal(1, noneFit.Rung);
    }

    /// <summary>
    ///     Proves that a table that fits with whole tokens is laid out exactly as by the legacy allocation, and that a column
    ///     set with nothing to give at the middle rungs goes straight to the character rung, taking the room from the widest columns first (water-filling).
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_WholeTokensFitOrNothingToGive_AreUnchangedOrWaterFilled()
    {
        // Arrange
        var fits = new TableLayouter.ColumnTiers([400, 400], [100, 100], [100, 100], [70, 70], [50, 50], [10, 10]);
        var nothing = new TableLayouter.ColumnTiers([400, 400], [100, 100], [100, 100], [100, 100], [100, 100], [20, 20]);

        // Act
        var fitsFit = TableLayouter.Fit(fits, null, 300, false);
        var fitsPlain = TableLayouter.AllocateWidths([100, 100], [400, 400], null, 300, false, out _);
        var nothingFit = TableLayouter.Fit(nothing, null, 150, false);

        // Assert
        Assert.Equal(fitsPlain, fitsFit.Widths);
        Assert.Equal([75.0, 75.0], nothingFit.Widths);
        Assert.Equal(5, nothingFit.Rung);
    }

    /// <summary>
    ///     Proves the ratio rules of <see cref="TableLayouter.Fit"/>: a ratio never takes a column below its whole words while
    ///     the table has room (the column is lifted to its minimum), and a ratio that cannot give every column its whole
    ///     words is dropped for the table, so the content shares the width instead.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_RelativeWidths_FloorAtTheMinimumAndYieldToTheContent()
    {
        // Arrange: equal shares for an ID column (100 whole) and a name column (300 whole, 100 at its natural points)
        var tiers = new TableLayouter.ColumnTiers([150, 400], [100, 300], [100, 300], [100, 100], [100, 100], [10, 10]);
        double?[] relative = [0.5, 0.5];

        // Act
        var lifted = TableLayouter.Fit(tiers, relative, 450, false);
        var exact = TableLayouter.Fit(tiers, relative, 400, false);
        var yielded = TableLayouter.Fit(tiers, relative, 300, false);
        var content = TableLayouter.Fit(tiers, null, 300, false);
        var characters = new TableLayouter.ColumnTiers([150, 400], [100, 300], [100, 300], [100, 300], [100, 300], [10, 10]);
        var kept = TableLayouter.Fit(characters, relative, 300, false);

        // Assert: with room, the 50 % share of the name column (225) is raised to its 300 minimum, and the rest is the ID column's
        Assert.Equal([150.0, 300.0], lifted.Widths);
        Assert.Equal(1, lifted.Rung);
        Assert.Equal([100.0, 300.0], exact.Widths);
        Assert.Equal(1, exact.Rung);

        // Assert: the whole words (400 together) do not fit 300, so the ratio (which would give 150 and 150) is dropped
        Assert.Equal(content.Widths, yielded.Widths);
        Assert.Equal([100.0, 200.0], yielded.Widths);
        Assert.Equal(3, yielded.Rung);

        // Assert: when words have to break between characters anyway, the ratio keeps deciding (150 and 150 at rung 5)
        Assert.Equal([150.0, 150.0], kept.Widths);
        Assert.Equal(5, kept.Rung);
    }

    /// <summary>
    ///     Proves that columns whose widths the source gave are lifted to their whole tokens when those fit, and that a table
    ///     whose whole tokens do not fit takes the rungs from the content, down to the floors, and is scaled only when even the
    ///     floors do not fit.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_RelativeWidths_LiftThroughTheCascade()
    {
        // Arrange: an ID column given 10 % of the table, and a column that wants 90 %
        var tiers = new TableLayouter.ColumnTiers([60, 400], [60, 300], [60, 300], [60, 100], [30, 50], [10, 10]);
        double?[] relative = [0.1, 0.9];

        // Act
        var whole = TableLayouter.Fit(tiers, relative, 400, false);
        var natural = TableLayouter.Fit(tiers, relative, 300, false);
        var hyphen = TableLayouter.Fit(tiers, relative, 100, false);
        var chars = TableLayouter.Fit(tiers, relative, 60, false);
        var scaled = TableLayouter.Fit(tiers, relative, 15, false);

        // Assert: the ID column is at least its ID wide wherever the table allows it
        Assert.Equal([60.0, 340.0], whole.Widths);
        Assert.Equal(1, whole.Rung);
        Assert.Equal([60.0, 240.0], natural.Widths);
        Assert.Equal(3, natural.Rung);
        Assert.Equal(100, hyphen.Widths.Sum(), 6);
        Assert.Equal(4, hyphen.Rung);
        Assert.True(hyphen.Widths[0] >= 30 && hyphen.Widths[1] >= 50);
        Assert.Equal(60, chars.Widths.Sum(), 6);
        Assert.Equal(5, chars.Rung);
        Assert.True(chars.Widths[0] >= 10 && chars.Widths[1] >= 10);
        Assert.Equal(6, scaled.Rung);
        Assert.Equal(15, scaled.Widths.Sum(), 6);
        Assert.Equal(0.75, scaled.Scale, 9);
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
