using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the layout of tables into rows: natural text widths, row slices, alignment, padding, wrapping,
///     relative and spanning columns, fills, lines, empty cells, and the squeeze diagnostic.
/// </summary>
public class TableLayoutTests
{
    private const double FrameWidth = 468;

    private static List<FlowRow> LayOut(string markdown, string? themeYaml = null, BlockLayouter? layouter = null)
    {
        var theme = themeYaml is null ? LayoutTestSupport.DefaultTheme() : TableTestSupport.BindTheme(themeYaml, out _);
        layouter ??= new BlockLayouter(theme, FontLibrary.Default);
        return [.. layouter.Layout(TableTestSupport.Parse(markdown).Document)];
    }

    private static IEnumerable<RowText> Texts(IEnumerable<FlowRow> rows) => rows.SelectMany(row => row.Items.OfType<RowText>());

    // ----- natural widths -----

    /// <summary>
    ///     Proves that the narrowest width is the widest word and the widest width is the whole text on one line.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidths_Words_MinIsWidestWordMaxIsWholeLine()
    {
        // Act
        var (min, max) = LineBreaker.NaturalWidths([LayoutTestSupport.Run("alpha beta  gamma")]);

        // Assert
        Assert.Equal(LayoutTestSupport.Width("gamma"), min, 6);
        Assert.Equal(LayoutTestSupport.Width("alpha beta gamma"), max, 6);
    }

    /// <summary>
    ///     Proves that a break after a hyphen of a long token makes a narrower narrowest width, that a short hyphenated token is one unbreakable chunk, and that a forced break ends the widest line.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidths_HyphenAndForcedBreak_BreakOpportunitiesCount()
    {
        // Act
        var (hyphenMin, hyphenMax) = LineBreaker.NaturalWidths([LayoutTestSupport.Run("straightforward-wellknown")]);
        var (shortMin, shortMax) = LineBreaker.NaturalWidths([LayoutTestSupport.Run("well-known")]);
        var (_, forcedMax) = LineBreaker.NaturalWidths([LayoutTestSupport.Run("aa bb"), new ForcedBreak(), LayoutTestSupport.Run("cccccccc")]);
        var (emptyMin, emptyMax) = LineBreaker.NaturalWidths([]);

        // Assert
        Assert.Equal(Math.Max(LayoutTestSupport.Width("straightforward-"), LayoutTestSupport.Width("wellknown")), hyphenMin, 6);
        Assert.Equal(LayoutTestSupport.Width("straightforward-wellknown"), hyphenMax, 6);
        Assert.Equal(LayoutTestSupport.Width("well-known"), shortMin, 6);
        Assert.Equal(LayoutTestSupport.Width("well-known"), shortMax, 6);
        Assert.Equal(LayoutTestSupport.Width("cccccccc"), forcedMax, 6);
        Assert.Equal(0, emptyMin);
        Assert.Equal(0, emptyMax);
    }

    // ----- rows -----

    /// <summary>
    ///     Proves that the header and the body rows of a table are rows of one table flow, with the header marked.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableRows_AreTableRowsWithHeaderMarked()
    {
        // Act
        var rows = LayOut("| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |\n");

        // Assert
        Assert.Equal(3, rows.Count);
        Assert.All(rows, row => Assert.NotNull(row.Table));
        Assert.Single(rows.Select(row => row.Table).Distinct());
        Assert.Equal([true, false, false], rows.Select(row => row.IsTableHeader));
        Assert.All(rows, row => Assert.NotNull(row.RowGroup));
    }

    /// <summary>
    ///     Proves that a cell whose text wraps makes its row taller by one slice per line, that the slices of a row are kept
    ///     together, and that the other cells of the row put their text on the first slice only.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWrappedCell_RowHasOneSlicePerLineAndKeepsTogether()
    {
        // Arrange: a narrow description column forces wrapping
        var markdown = "| ID | Text |\n|---|---|\n| X1 | " + LayoutTestSupport.Words(80) + " |\n| X2 | short |\n";

        // Act
        var rows = LayOut(markdown);

        // Assert
        var first = rows.Where(row => !row.IsTableHeader && ReferenceEquals(row.RowGroup, rows.First(r => !r.IsTableHeader).RowGroup)).ToList();
        Assert.True(first.Count > 2);
        Assert.All(first.Take(first.Count - 1), row => Assert.True(row.KeepWithNext));
        Assert.Equal(first.Count, first.Sum(row => row.Items.OfType<RowText>().Count(text => text.Line.Text.Length > 0 && text.X > 100)));
        Assert.Single(Texts(first), text => text.Line.Text == "X1");

        // The last slice carries the body row index and count, which is how orphan and widow control sees rows
        Assert.Equal(0, first[^1].GroupLine);
        Assert.Equal(2, first[^1].GroupLineCount);
    }

    /// <summary>
    ///     Proves that the header stays with the first body row.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableHeader_KeepsWithFirstBodyRow()
    {
        // Act
        var rows = LayOut("| a | b |\n|---|---|\n| 1 | 2 |\n");

        // Assert
        Assert.True(rows[0].KeepWithNext);
        Assert.False(rows[1].KeepWithNext);
    }

    // ----- alignment, padding -----

    /// <summary>
    ///     Proves that right-aligned text ends at the same distance from the column edge, and centered text is centered in it.
    /// </summary>
    [Theory]
    [InlineData("--:", true)]
    [InlineData(":-:", false)]
    public void BlockLayouter_Layout_TableAlignment_RightAndCenter_PlacedInColumn(string separator, bool right)
    {
        // Arrange: an automatic-width table, so that the column is as wide as its widest cell plus padding
        var markdown = $"| head |\n|{separator}|\n| a |\n| a much longer cell text |\n";

        // Act
        var rows = LayOut(markdown, "styles: {table: {width: auto}}");

        // Assert
        var cells = Texts(rows).ToList();
        var shortCell = cells.Single(text => text.Line.Text == "a");
        var longCell = cells.Single(text => text.Line.Text == "a much longer cell text");
        Assert.Equal(5, longCell.X, 3);
        if (right)
        {
            Assert.Equal(longCell.X + longCell.Line.Width, shortCell.X + shortCell.Line.Width, 3);
        }
        else
        {
            Assert.Equal(longCell.X + (longCell.Line.Width / 2), shortCell.X + (shortCell.Line.Width / 2), 3);
        }
    }

    /// <summary>
    ///     Proves that the padding of the table style moves the text and adds to the height of the row.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TablePadding_MovesTextAndAddsHeight()
    {
        // Act
        var plain = LayOut("| a |\n|---|\n| 1 |\n", "styles: {table: {padding: 0}}");
        var padded = LayOut("| a |\n|---|\n| 1 |\n", "styles: {table: {padding: [10, 20]}}");

        // Assert: one line of 9.5 pt text at line height 1.3
        var lineHeight = 9.5 * 1.3;
        Assert.Equal(lineHeight, plain[1].Height, 3);
        Assert.Equal(lineHeight + 20, padded[1].Height, 3);
        Assert.Equal(20, Texts([padded[1]]).Single().X, 3);
        Assert.Equal(10, Texts([padded[1]]).Single().Top, 3);
        Assert.Equal(0, Texts([plain[1]]).Single().X, 3);
    }

    // ----- widths -----

    /// <summary>
    ///     Proves that a full-width table fills the frame (its header fill is as wide as the frame) and that an automatic
    ///     width table is as wide as its content.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWidth_FullFillsFrameAutoFitsContent()
    {
        // Act
        var full = LayOut("| a | b |\n|---|---|\n| 1 | 2 |\n");
        var auto = LayOut("| a | b |\n|---|---|\n| 1 | 2 |\n", "styles: {table: {width: auto}}");

        // Assert
        Assert.Equal(FrameWidth, full[0].Items.OfType<RowFill>().Single().Width, 3);
        var natural = auto[0].Items.OfType<RowFill>().Single().Width;
        Assert.True(natural < 60, $"{natural}");
    }

    /// <summary>
    ///     Proves that a long cell takes the room the short columns do not need (for a table the source gives no widths).
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWidth_ShortColumnsStayShortLongColumnGetsTheRest()
    {
        // Arrange: a table model without relative widths, with a grid so that the lines between the columns show where they are
        var cell = (string text) => new TableCellData([new TextRun(text)], 1);
        var table = new TableBlock(
            [new TableColumnInfo(ColumnAlign.Default, null), new TableColumnInfo(ColumnAlign.Default, null)],
            [new TableRowData([cell("ID"), cell("Description")])],
            [new TableRowData([cell("7"), cell(LayoutTestSupport.Words(60))])],
            null,
            "t.md",
            1);
        var theme = TableTestSupport.BindTheme("styles: {table: {borders: grid}}", out _);

        // Act
        var rows = new BlockLayouter(theme, FontLibrary.Default).Layout(LayoutTestSupport.Doc(table));

        // Assert: the line between the columns is close to the left, so the second column has most of the width
        var inner = rows[0].Items.OfType<RowBox>().Single(box => box.X > 1 && box.X < FrameWidth - 5);
        Assert.True(inner.X < 60, $"{inner.X}");
    }

    /// <summary>
    ///     Proves that relative widths from a long separator row are honored, with the lines between columns where they say.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWidth_RelativeWidthsHonored()
    {
        // Arrange: widths 25% and 75% by the dashes
        var markdown = "| a | b |\n|" + new string('-', 20) + "|" + new string('-', 60) + "|\n| 1 | 2 |\n";

        // Act
        var rows = LayOut(markdown, "styles: {table: {borders: grid}}");

        // Assert
        var inner = rows[0].Items.OfType<RowBox>().Single(box => box.X > 5 && box.X < FrameWidth - 5);
        Assert.Equal(FrameWidth * 0.25, inner.X + (inner.Width / 2), 3);
    }

    /// <summary>
    ///     Proves that squeezed columns are reported and the table still fills the frame.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableTooNarrow_ReportsAndFillsFrame()
    {
        // Arrange: twelve columns of long unbreakable words
        var word = new string('W', 18);
        var header = "|" + string.Concat(Enumerable.Repeat(" h |", 12));
        var separator = "|" + string.Concat(Enumerable.Repeat("---|", 12));
        var body = "|" + string.Concat(Enumerable.Repeat($" {word} |", 12));
        var theme = LayoutTestSupport.DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = LayOut($"{header}\n{separator}\n{body}\n", null, layouter);

        // Assert
        var diagnostic = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("t.md", diagnostic.Source);
        Assert.Equal(1, diagnostic.Line);
        Assert.Equal(FrameWidth, rows[0].Items.OfType<RowFill>().Single().Width, 3);

        // Words were broken between characters, so a body row has several slices
        Assert.True(rows.Count > 2);
    }

    /// <summary>
    ///     Proves that a cell that spans two columns of a grid table starts at the first column, and that the grid has no
    ///     line across it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableColumnSpan_NoLineAcrossSpanningCell()
    {
        // Arrange
        const string markdown = "+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n| x   | y   |\n+-----+-----+\n";

        // Act
        var rows = LayOut(markdown, "styles: {table: {borders: grid}}");

        // Assert: the header and the third row have an inner line; the spanning row has none
        static int Inner(FlowRow row) => row.Items.OfType<RowBox>().Count(box => box.X > 5 && box.X < FrameWidth - 5 && box.Height > 5);
        Assert.Equal(1, Inner(rows[0]));
        Assert.Equal(0, Inner(rows[1]));
        Assert.Equal(1, Inner(rows[2]));
        Assert.Equal(5, Texts([rows[1]]).Single().X, 3);
    }

    // ----- fills and lines -----

    /// <summary>
    ///     Proves that the header has the header fill and every second body row the stripe fill.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableFills_HeaderAndStripes()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles: {table: {header-fill: '#112233', stripe-fill: '#445566'}}", out _);

        // Act
        var rows = LayOut("| a |\n|---|\n| 1 |\n| 2 |\n| 3 |\n| 4 |\n", "styles: {table: {header-fill: '#112233', stripe-fill: '#445566'}}");

        // Assert
        Assert.Equal(new Rgb(0x11, 0x22, 0x33), theme.EffectiveTable.HeaderFill);
        Assert.Equal(new Rgb(0x11, 0x22, 0x33), rows[0].Items.OfType<RowFill>().Single().Color);
        Assert.Empty(rows[1].Items.OfType<RowFill>());
        Assert.Equal(new Rgb(0x44, 0x55, 0x66), rows[2].Items.OfType<RowFill>().Single().Color);
        Assert.Empty(rows[3].Items.OfType<RowFill>());
        Assert.Equal(new Rgb(0x44, 0x55, 0x66), rows[4].Items.OfType<RowFill>().Single().Color);
    }

    /// <summary>
    ///     Proves what each border mode draws: nothing, the lines along the rows, those and the frame, or every cell.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableBorders_ModesDrawTheirLines()
    {
        // Arrange
        const string markdown = "| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |\n";

        // Act
        static int Count(string mode, Func<RowBox, bool> select) =>
            LayOut(markdown, $"styles: {{table: {{borders: {mode}}}}}").SelectMany(row => row.Items.OfType<RowBox>()).Count(select);
        static bool Vertical(RowBox box) => box.Width < 2 && box.Height > 5;
        static bool Horizontal(RowBox box) => box.Height < 2 && box.Width > 100;

        // Assert: horizontal = top + header rule + one line between rows + bottom; a box has no line between rows;
        // grid adds 3 vertical lines per row; box has the 2 vertical lines of its frame per row
        Assert.Equal(0, Count("none", _ => true));
        Assert.Equal(4, Count("horizontal", Horizontal));
        Assert.Equal(0, Count("horizontal", Vertical));
        Assert.Equal(3, Count("box", Horizontal));
        Assert.Equal(6, Count("box", Vertical));
        Assert.Equal(9, Count("grid", Vertical));
    }

    /// <summary>
    ///     Proves that the line under the header uses the header rule width and color.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableHeaderRule_UsesItsWidthAndColor()
    {
        // Act
        var rows = LayOut("| a |\n|---|\n| 1 |\n", "styles: {table: {header-rule-width: 3, header-rule-color: '#FF0000'}}");

        // Assert
        var rule = rows[0].Items.OfType<RowBox>().Single(box => box.Color == new Rgb(0xFF, 0, 0));
        Assert.Equal(3, rule.Height, 3);
        Assert.Equal(rows[0].Height - 3, rule.Top, 3);
    }

    // ----- vertical lines, frame color, alignment, padding, stripes, width -----

    /// <summary>
    ///     Gets the distance of the text of a cell from the top of its table row, over the slices of the row.
    /// </summary>
    private static double TextY(IEnumerable<FlowRow> slices, string text)
    {
        var y = 0.0;
        foreach (var slice in slices)
        {
            if (slice.Items.OfType<RowText>().FirstOrDefault(item => item.Line.Text == text) is { } found)
            {
                return y + found.Top;
            }

            y += slice.Height;
        }

        throw new InvalidOperationException($"The row has no text '{text}'.");
    }

    /// <summary>
    ///     Describes the rows of a layout as text (positions, sizes, colors, and text), so that two layouts can be compared.
    /// </summary>
    private static string Describe(IEnumerable<FlowRow> rows) =>
        string.Join(
            "|",
            rows.Select(row => $"{row.GapBefore:R}/{row.Height:R}/{row.KeepWithNext}:" + string.Join(
                ",",
                row.Items.Select(item => item switch
                {
                    RowText text => $"T{text.X:R},{text.Top:R},{text.Line.Text}",
                    RowFill fill => $"F{fill.X:R},{fill.Width:R},{fill.Color},{fill.JoinsPrevious}",
                    RowBox box => $"B{box.X:R},{box.Top:R},{box.Width:R},{box.Height:R},{box.Color}",
                    _ => item.GetType().Name
                }))));

    /// <summary>
    ///     Proves that the vertical border mode draws the frame and the lines between the columns, with the line under the
    ///     header and the lines along the top and bottom, but no line between body rows.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableVerticalBorders_DrawsFrameAndColumnLines()
    {
        // Act
        var rows = LayOut("| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |\n", "styles: {table: {borders: vertical}}");

        // Assert: top, the line under the header, and the bottom are the only lines along the rows
        var boxes = rows.SelectMany(row => row.Items.OfType<RowBox>()).ToList();
        Assert.Equal(3, boxes.Count(box => box.Height < 2 && box.Width > 100));

        // Assert: every row has the two lines of the frame and one line between the two columns
        Assert.All(rows, row => Assert.Equal(3, row.Items.OfType<RowBox>().Count(box => box.Width < 2 && box.Height > 5)));
        Assert.All(rows, row => Assert.Single(row.Items.OfType<RowBox>(), box => box.Width < 2 && box.X > 5 && box.X < FrameWidth - 5));
        Assert.Equal(0, rows[1].Items.OfType<RowBox>().Count(box => box.Height < 2 && box.Width > 100));
    }

    /// <summary>
    ///     Proves that the frame color changes the top, bottom, left, and right lines only, and that the lines between
    ///     columns and the line under the header keep their own colors.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableOuterBorderColor_ColorsOnlyTheFrame()
    {
        // Act
        var rows = LayOut(
            "| a | b |\n|---|---|\n| 1 | 2 |\n",
            "styles: {table: {borders: vertical, outer-border-color: '#FF0000', border-color: '#00FF00', header-rule-color: '#0000FF'}}");

        // Assert: top and two sides on the header row; two sides and the bottom on the body row
        var red = new Rgb(0xFF, 0, 0);
        Assert.Equal(3, rows[0].Items.OfType<RowBox>().Count(box => box.Color == red));
        Assert.Equal(3, rows[1].Items.OfType<RowBox>().Count(box => box.Color == red));

        // Assert: the line between columns is green and the line under the header blue
        Assert.All(rows, row => Assert.Single(row.Items.OfType<RowBox>(), box => box.Color == new Rgb(0, 0xFF, 0)));
        Assert.Single(rows[0].Items.OfType<RowBox>(), box => box.Color == new Rgb(0, 0, 0xFF) && box.Width > 100);
        Assert.DoesNotContain(rows[1].Items.OfType<RowBox>(), box => box.Color == new Rgb(0, 0, 0xFF));
    }

    /// <summary>
    ///     Proves that a cell whose text is shorter than the row is placed at the top, in the middle (half the missing
    ///     lines lower), or at the bottom (the missing lines lower) of the row, in every case on the slice that holds the
    ///     line, and that the other cell keeps its place at the top.
    /// </summary>
    [Theory]
    [InlineData("top", 0.0)]
    [InlineData("middle", 0.5)]
    [InlineData("bottom", 1.0)]
    public void BlockLayouter_Layout_TableValign_TopMiddleBottom_ShiftWholeAndHalfLines(string valign, double share)
    {
        // Arrange: a long text in the second column makes the row several lines tall
        var markdown = "| ID | Text |\n|---|---|\n| X1 | " + LayoutTestSupport.Words(80) + " |\n";

        // Act
        var rows = LayOut(markdown, $"styles: {{table: {{valign: {valign}}}}}");

        // Assert
        var body = rows.Where(row => !row.IsTableHeader).ToList();
        Assert.True(body.Count > 3);
        var lineHeight = 9.5 * 1.3;
        Assert.Equal(3 + (share * (body.Count - 1) * lineHeight), TextY(body, "X1"), 3);

        // The header cell is one line, so every alignment puts it at the top padding
        Assert.Equal(3, TextY(rows.Where(row => row.IsTableHeader), "ID"), 3);

        // Every line of the long cell is still on its own slice at the top padding or a whole line below it
        Assert.All(body.SelectMany(row => row.Items.OfType<RowText>()).Where(text => text.X > 100), text => Assert.True(text.Top is 0 or 3, $"{text.Top}"));
    }

    /// <summary>
    ///     Proves that the four sides of the padding move the text and add to the height of the row each by its own value.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TablePaddingPerSide_ChangesRowHeightAndTextPosition()
    {
        // Act
        var rows = LayOut("| a |\n|---|\n| 1 |\n", "styles: {table: {padding: [2, 7, 11, 13]}}");

        // Assert: one line of 9.5 pt text at line height 1.3, 2 above and 11 below, and the text 13 from the left edge
        Assert.Equal((9.5 * 1.3) + 13, rows[1].Height, 3);
        var text = Texts([rows[1]]).Single();
        Assert.Equal((13, 2), (text.X, text.Top));
    }

    /// <summary>
    ///     Proves that the left and right padding narrow the room of the text, so that a text wraps earlier, and that they
    ///     are part of the width that the columns need.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TablePaddingPerSide_LeftAndRightNarrowTheText()
    {
        // Arrange: the same words with a small and a large padding at the sides
        var markdown = "| a |\n|---|\n| " + LayoutTestSupport.Words(80) + " |\n";

        // Act
        var narrow = LayOut(markdown, "styles: {table: {padding: [3, 2, 3, 2]}}").Count;
        var wide = LayOut(markdown, "styles: {table: {padding: [3, 2, 3, 100]}}").Count;

        // Assert
        Assert.True(wide > narrow, $"{wide} rows with the wide padding against {narrow}");
    }

    /// <summary>
    ///     Proves that stripes start at the first body row when asked, and at the second one by default.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableStripeStart_OddShadesFirstBodyRow()
    {
        // Arrange
        const string markdown = "| a |\n|---|\n| 1 |\n| 2 |\n| 3 |\n| 4 |\n";
        const string stripes = "stripe-fill: '#445566'";

        // Act
        var odd = LayOut(markdown, $"styles: {{table: {{{stripes}, stripe-start: odd}}}}");
        var even = LayOut(markdown, $"styles: {{table: {{{stripes}, stripe-start: even}}}}");
        var plain = LayOut(markdown, $"styles: {{table: {{{stripes}}}}}");

        // Assert
        static bool[] Shaded(List<FlowRow> rows) => [.. rows.Skip(1).Select(row => row.Items.OfType<RowFill>().Any())];
        Assert.Equal([true, false, true, false], Shaded(odd));
        Assert.Equal([false, true, false, true], Shaded(even));
        Assert.Equal(Describe(even), Describe(plain));
    }

    /// <summary>
    ///     Proves that a percentage width makes the table that share of the frame, that 100% is the full width, and that
    ///     <c>auto</c> and <c>full</c> take a percentage back.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWidthPercent_NarrowsTheTable()
    {
        // Arrange
        const string markdown = "| a | b |\n|---|---|\n| 1 | 2 |\n";
        static double Width(string width) => LayOut(markdown, $"styles: {{table: {{width: {width}}}}}")[0].Items.OfType<RowFill>().Single().Width;

        // Assert
        Assert.Equal(FrameWidth * 0.5, Width("50%"), 3);
        Assert.Equal(FrameWidth * 0.96, Width("96%"), 3);
        Assert.Equal(FrameWidth, Width("100%"), 3);
        Assert.Equal(FrameWidth, Width("full"), 3);
        Assert.True(Width("auto") < 100);
    }

    /// <summary>
    ///     Proves that a theme that states every new table key at its default value lays the table out exactly as a theme
    ///     that states none of them (every position, size, color, and text).
    /// </summary>
    [Theory]
    [InlineData("padding: [3, 5]")]
    [InlineData("padding: [3, 5, 3, 5]")]
    [InlineData("padding: 3 5")]
    public void BlockLayouter_Layout_TableDefaultsRestated_IsIdentical(string padding)
    {
        // Arrange
        var markdown = TableTestSupport.Rows(6) + "\nTable: Plants\n";
        var restated = $"styles: {{table: {{borders: horizontal, {padding}, valign: top, stripe-start: even, width: full, outer-border-color: '#C9CED6'}}}}";

        // Act
        var plain = LayOut(markdown);
        var same = LayOut(markdown, restated);

        // Assert
        Assert.NotEmpty(Describe(plain));
        Assert.Equal(Describe(plain), Describe(same));
    }

    // ----- structure -----

    /// <summary>
    ///     Proves that an empty cell gets an anchor, so that every row of the structure has a cell for every column, and
    ///     that the structure nodes are Table, THead, TBody, TR, TH, and TD in the right nesting.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableStructure_EveryRowHasAllCellsEmptyOnesAnchored()
    {
        // Act
        var rows = LayOut("| a | b | c |\n|---|---|---|\n| 1 |   | 3 |\n");

        // Assert
        var body = rows[1];
        Assert.Equal(3, body.RowGroup!.Cells.Count);
        var anchor = Assert.Single(body.Items.OfType<RowCellAnchor>());
        Assert.Same(body.RowGroup.Cells[1], anchor.Node);
        Assert.Equal(StructureKind.TableCell, anchor.Node.Kind);
        Assert.Equal(StructureKind.TableRow, anchor.Node.Parent!.Kind);
        Assert.Equal(StructureKind.TableBody, anchor.Node.Parent.Parent!.Kind);
        Assert.Equal(StructureKind.Table, anchor.Node.Parent.Parent.Parent!.Kind);
        Assert.All(rows[0].RowGroup!.Cells, cell => Assert.Equal(StructureKind.TableHeaderCell, cell.Kind));
        Assert.Equal(StructureKind.TableHead, rows[0].RowGroup!.Cells[0].Parent!.Parent!.Kind);
    }

    /// <summary>
    ///     Proves that a short row is padded with empty cells and that a spanning cell remembers its span.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableStructure_ShortRowPaddedSpanRecorded()
    {
        // Arrange: a grid table whose spanning row has one cell
        const string markdown = "+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n";

        // Act
        var rows = LayOut(markdown);

        // Assert
        var cells = rows[1].RowGroup!.Cells;
        Assert.Single(cells);
        Assert.Equal(2, cells[0].ColumnSpan);
    }

    /// <summary>
    ///     Proves that the cell text takes the header style in header cells: bold, in the header color.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableHeaderText_BoldInHeaderColor()
    {
        // Act
        var rows = LayOut("| head |\n|---|\n| body |\n", "styles: {table: {header-color: '#0000FF'}}");

        // Assert
        var head = Texts([rows[0]]).Single().Line.Segments.Single().Style;
        var body = Texts([rows[1]]).Single().Line.Segments.Single().Style;
        Assert.True(head.Face.Bold);
        Assert.Equal(new Rgb(0, 0, 0xFF), head.Color);
        Assert.False(body.Face.Bold);
        Assert.NotEqual(head.Color, body.Color);
    }

    /// <summary>
    ///     Proves that the caption of a table is laid out above it by default and below it when the style says so, with the
    ///     label and the number of the table, in a caption element, and that a table without a caption takes no number.
    /// </summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("styles: {table: {caption: below}}", false)]
    public void BlockLayouter_Layout_TableCaption_NumberedAboveByDefaultOrBelow(string yaml, bool above)
    {
        // Arrange
        var markdown = "Intro.\n\nTable: Data\n\n| b |\n|---|\n| 2 |\n\nOutro.\n\n| c |\n|---|\n| 3 |\n";

        // Act
        var rows = LayOut(markdown, yaml.Length == 0 ? null : yaml);

        // Assert
        var captions = Texts(rows).Where(text => text.Node.Kind == StructureKind.Caption).ToList();
        var caption = Assert.Single(captions);
        Assert.Equal("Table 1: Data", caption.Line.Text);
        var captionRow = rows.First(row => row.Items.Contains(caption));
        var cellOfSecond = rows.First(row => Texts([row]).Any(text => text.Line.Text == "b"));
        Assert.Equal(above, rows.ToList().IndexOf(captionRow) < rows.ToList().IndexOf(cellOfSecond));
    }

    /// <summary>
    ///     Proves that a caption below a table that wraps over several lines is kept together: the last row of the table
    ///     and every caption line except the final one stay with the row after them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableCaptionBelow_MultiLineCaption_KeepsAllLinesTogether()
    {
        // Arrange: a caption of about forty words, which wraps over several lines
        var markdown = "| b |\n|---|\n| 2 |\n\nTable: " + LayoutTestSupport.Words(40) + "\n";

        // Act
        var rows = LayOut(markdown, "styles: {table: {caption: below}}");

        // Assert: the table row, then the caption lines; all but the final caption line keep with the next row
        var captionRows = rows.Where(row => Texts([row]).Any(text => text.Node.Kind == StructureKind.Caption)).ToList();
        Assert.True(captionRows.Count > 1, "the caption wraps");
        Assert.True(rows[rows.IndexOf(captionRows[0]) - 1].KeepWithNext);
        Assert.All(captionRows.Take(captionRows.Count - 1), row => Assert.True(row.KeepWithNext));
        Assert.False(captionRows[^1].KeepWithNext);
    }

    /// <summary>
    ///     Proves that inline formatting and links in a cell are laid out with their styles and link elements.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableCellInlines_FormattingAndLinks()
    {
        // Act
        var rows = LayOut("| a |\n|---|\n| **b** `c` [d](https://example.org) |\n");

        // Assert
        var segments = Texts([rows[1]]).Single().Line.Segments;
        Assert.Contains(segments, segment => segment.Text.Contains('b', StringComparison.Ordinal) && segment.Style.Face.Bold);
        Assert.Contains(segments, segment => segment.Style.Face.Family == "Liberation Mono");
        var link = Assert.Single(segments, segment => segment.Style.Link is not null).Style.Link!;
        Assert.Equal("https://example.org/", link.Uri);
        Assert.Equal(StructureKind.Link, link.Kind);
    }
}
