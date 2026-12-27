using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem tests for the structure of a table row that is cut by a page break (issue 77): a table of three rows that are
///     each taller than half a page cannot break between rows (a break after the first or before the last body row is not
///     allowed), so a row is split across two pages. Every cell of such a row must stay one element, the cells of every row
///     must be in column order, and the accessibility checker must find no row with another number of cells. All text is
///     generated; the tables have nothing to do with any real document.
/// </summary>
public class TableRowSplitStructureTests
{
    /// <summary>
    ///     The theme of a table with every key that the issue mentions, with the vertical alignment of the cells given.
    /// </summary>
    /// <param name="valign">The vertical alignment: <c>top</c>, <c>middle</c>, or <c>bottom</c>.</param>
    /// <returns>The YAML of the theme without the version line.</returns>
    private static string ThemeOf(string valign) =>
        $"styles:\n  table: {{valign: {valign}, repeat-header: true, stripe-fill: \"#EEEEEE\", padding: [3, 4.5], width: 99%}}\n";

    /// <summary>
    ///     Writes a three-column pipe table (an identifier, a short text, and a long text) of generated rows. The long text of a
    ///     row is made of tokens <c>w{row}x{n}</c>, so every token says which row and which place it is.
    /// </summary>
    /// <param name="rows">The number of body rows.</param>
    /// <param name="words">The number of tokens in the long text of every row.</param>
    /// <param name="longInMiddle">
    ///     Whether the long text is in the middle column (the columns are then <c>ID</c>, <c>Long</c>, <c>Short</c>); otherwise it
    ///     is in the last column (<c>ID</c>, <c>Short</c>, <c>Long</c>).
    /// </param>
    /// <returns>The table in Markdown.</returns>
    internal static string Table(int rows, int words, bool longInMiddle = false)
    {
        var text = new StringBuilder(longInMiddle ? "| ID | Long | Short |\n|---|---|---|\n" : "| ID | Short | Long |\n|---|---|---|\n");
        for (var r = 1; r <= rows; r++)
        {
            var longText = string.Join(' ', Enumerable.Range(0, words).Select(n => $"w{r}x{n}"));
            text.Append(CultureInfo.InvariantCulture, $"| R{r} | {(longInMiddle ? longText : $"S{r}")} | {(longInMiddle ? $"S{r}" : longText)} |\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Reads the cells of every row of every table of a file, as the structure tree gives them: the type and the text of
    ///     each cell element, in the order of the elements.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>For every <c>TR</c> element, its cells.</returns>
    internal static IReadOnlyList<IReadOnlyList<(string Type, string Text)>> RowsOf(PdfReadback pdf)
    {
        var elements = pdf.Elements;
        var rows = new List<IReadOnlyList<(string Type, string Text)>>();
        for (var i = 0; i < elements.Count; i++)
        {
            if (elements[i].Type != "TR")
            {
                continue;
            }

            var cells = new List<(string Type, string Text)>();
            for (var j = i + 1; j < elements.Count && elements[j].Depth > elements[i].Depth; j++)
            {
                if (elements[j].Depth == elements[i].Depth + 1)
                {
                    cells.Add((elements[j].Type, elements[j].Text));
                }
            }

            rows.Add(cells);
        }

        return rows;
    }

    /// <summary>
    ///     Finds the pages where the text of a row stands, by the first and the last token of its long text.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="row">The one-based number of the body row.</param>
    /// <param name="words">The number of tokens of the long text.</param>
    /// <returns>The zero-based page of the first token and the page of the last token.</returns>
    private static (int First, int Last) PagesOf(PdfReadback pdf, int row, int words)
    {
        var first = -1;
        var last = -1;
        for (var page = 0; page < pdf.PageCount; page++)
        {
            var text = pdf.FoldedText(page);
            if (first < 0 && text.Contains($"w{row}x0 ", StringComparison.Ordinal))
            {
                first = page;
            }

            if (text.Contains($"w{row}x{words - 1}", StringComparison.Ordinal))
            {
                last = page;
            }
        }

        return (first, last);
    }

    /// <summary>
    ///     Checks what a well-formed table has in the file: a header row and the body rows, each with its three cells in column
    ///     order, each cell whole (all the text of its source cell, however many pages it runs over), and no finding about
    ///     tables from the accessibility checker.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="rows">The number of body rows.</param>
    /// <param name="words">The number of tokens in the long text of every row.</param>
    /// <param name="longInMiddle">Whether the long text is in the middle column, as in <see cref="Table"/>.</param>
    private static void AssertWellFormed(PdfReadback pdf, int rows, int words, bool longInMiddle = false)
    {
        var tableRows = RowsOf(pdf);
        Assert.Equal(rows + 1, tableRows.Count);
        Assert.All(tableRows, row => Assert.Equal(3, row.Count));
        Assert.Equal(["TH", "TH", "TH"], tableRows[0].Select(cell => cell.Type));
        Assert.Equal(longInMiddle ? ["ID", "Long", "Short"] : ["ID", "Short", "Long"], tableRows[0].Select(cell => cell.Text));
        var (shortAt, longAt) = longInMiddle ? (2, 1) : (1, 2);
        for (var r = 1; r <= rows; r++)
        {
            var cells = tableRows[r];
            Assert.Equal(["TD", "TD", "TD"], cells.Select(cell => cell.Type));
            Assert.Equal($"R{r}", cells[0].Text);
            Assert.Equal($"S{r}", cells[shortAt].Text);
            Assert.StartsWith($"w{r}x0 ", cells[longAt].Text, StringComparison.Ordinal);
            Assert.EndsWith($"w{r}x{words - 1}", cells[longAt].Text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(pdf.AccessibilityIssues, issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the issue: three generated rows, each taller than half a page,, so that a row is split by a page break,
    ///     give every row exactly three cells in column order for every vertical alignment, and the accessibility checker has
    ///     nothing to say about the table (before the fix a split row had a fourth cell on the next page).
    /// </summary>
    /// <param name="valign">The vertical alignment of the cells.</param>
    [Theory]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void LayoutSubsystem_TableRowSplit_ThreeTallRows_EveryRowHasOneCellPerColumnInOrder(string valign)
    {
        // Arrange: three rows, each taller than half a page, so that no page break between rows is allowed
        const int words = 360;
        var theme = TableTestSupport.BindTheme(ThemeOf(valign), out _);

        // Act
        using var pdf = TableTestSupport.Pdf(Table(3, words), theme);

        // Assert: the mechanism is present (a row runs over two pages) and the structure is still well-formed
        Assert.True(pdf.PageCount >= 2, $"{pdf.PageCount} pages");
        var split = Enumerable.Range(1, 3).Select(row => PagesOf(pdf, row, words)).ToList();
        Assert.Contains(split, pages => pages.First >= 0 && pages.Last > pages.First);
        AssertWellFormed(pdf, 3, words);
    }

    /// <summary>
    ///     Proves the same for a long cell in the middle column: the cell that continues on the next page is then followed by a
    ///     short cell of its row, so it is entered again after another cell was drawn (before the fix this gave a second
    ///     element for the cell for every vertical alignment, not only the middle and bottom ones).
    /// </summary>
    /// <param name="valign">The vertical alignment of the cells.</param>
    [Theory]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void LayoutSubsystem_TableRowSplit_LongCellInMiddleColumn_EveryRowHasOneCellPerColumnInOrder(string valign)
    {
        // Arrange
        const int words = 360;
        var theme = TableTestSupport.BindTheme(ThemeOf(valign), out _);

        // Act
        using var pdf = TableTestSupport.Pdf(Table(3, words, longInMiddle: true), theme);

        // Assert: a row runs over two pages and the structure is well-formed
        Assert.True(pdf.PageCount >= 2, $"{pdf.PageCount} pages");
        var split = Enumerable.Range(1, 3).Select(row => PagesOf(pdf, row, words)).ToList();
        Assert.Contains(split, pages => pages.First >= 0 && pages.Last > pages.First);
        AssertWellFormed(pdf, 3, words, longInMiddle: true);
    }

    /// <summary>
    ///     Proves that a single row taller than a page, which runs over three pages with every cell continuing, is still one
    ///     row of three cells for every vertical alignment (the shape that a very long table with one huge row has).
    /// </summary>
    /// <param name="valign">The vertical alignment of the cells.</param>
    [Theory]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void LayoutSubsystem_TableRowSplit_RowTallerThanPage_StaysOneRowOfThreeCells(string valign)
    {
        // Arrange: one body row of about 2.5 pages and a short row after it
        const int words = 1500;
        var theme = TableTestSupport.BindTheme(ThemeOf(valign), out _);
        var markdown = Table(1, words) + "| R2 | S2 | w2x0 w2x1 |\n";

        // Act
        using var pdf = TableTestSupport.Pdf(markdown, theme);

        // Assert
        Assert.True(pdf.PageCount >= 3, $"{pdf.PageCount} pages");
        var (first, last) = PagesOf(pdf, 1, words);
        Assert.True(last - first >= 2, $"{first}..{last}");
        var rows = RowsOf(pdf);
        Assert.Equal(3, rows.Count);
        Assert.All(rows, row => Assert.Equal(3, row.Count));
        Assert.Equal(["R1", "S1"], rows[1].Take(2).Select(cell => cell.Text));
        Assert.EndsWith($"w1x{words - 1}", rows[1][2].Text, StringComparison.Ordinal);
        Assert.Equal(["R2", "S2", "w2x0 w2x1"], rows[2].Select(cell => cell.Text));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a table in which two rows are split by page breaks (a longer table of tall rows) is well-formed too.
    /// </summary>
    /// <param name="valign">The vertical alignment of the cells.</param>
    [Theory]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void LayoutSubsystem_TableRowSplit_TwoSplitRows_AllRowsHaveThreeCells(string valign)
    {
        // Arrange: seven rows, each about half a page
        const int words = 300;
        var theme = TableTestSupport.BindTheme(ThemeOf(valign), out _);

        // Act
        using var pdf = TableTestSupport.Pdf(Table(7, words), theme);

        // Assert: at least two rows are split by a page break, and the structure is well-formed
        var split = Enumerable.Range(1, 7).Count(row =>
        {
            var (first, last) = PagesOf(pdf, row, words);
            return last > first;
        });
        Assert.True(split >= 2, $"{split} split rows");
        AssertWellFormed(pdf, 7, words);
    }

    /// <summary>
    ///     Proves that a short cell in the middle of the row is in its place in the structure when the long cell is in the last
    ///     column: with middle or bottom alignment the short cell has no text in the first line of the row, but its element is
    ///     still begun before the element of the long cell, so the order is the order of the columns.
    /// </summary>
    /// <param name="valign">The vertical alignment of the cells.</param>
    [Theory]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void LayoutSubsystem_TableRowSplit_LowerAlignedShortCells_AreBeforeTheLongCell(string valign)
    {
        // Arrange: a row with a long cell in the last column only, in a table that does not split
        var theme = TableTestSupport.BindTheme(ThemeOf(valign), out _);

        // Act
        using var pdf = TableTestSupport.Pdf(Table(2, 30), theme);

        // Assert
        AssertWellFormed(pdf, 2, 30);
    }

    /// <summary>
    ///     Proves that the first line of a table row holds an anchor for each cell whose text starts lower (the short cells of a
    ///     middle or bottom aligned row), so that every cell is begun on the first page of the row, and holds none for a top
    ///     aligned row, whose cells all have text in the first line.
    /// </summary>
    /// <param name="valign">The vertical alignment of the cells.</param>
    /// <param name="anchors">The number of anchors in the first line of the first body row.</param>
    [Theory]
    [InlineData("top", 0)]
    [InlineData("middle", 2)]
    [InlineData("bottom", 2)]
    public void BlockLayouter_Layout_TableRow_FirstLineAnchorsTheCellsThatStartLower(string valign, int anchors)
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(ThemeOf(valign), out _);

        // Act
        var rows = new BlockLayouter(theme, FontLibrary.Default).Layout(TableTestSupport.Parse(Table(2, 60)).Document);

        // Assert: the first line of the first body row (a row of several lines) has the anchors of the short cells only
        var body = rows.Where(row => row.RowGroup is not null && !row.IsTableHeader).ToList();
        var firstRow = body.Where(row => ReferenceEquals(row.RowGroup, body[0].RowGroup)).ToList();
        Assert.True(firstRow.Count > 3, $"{firstRow.Count} lines");
        Assert.Equal(anchors, firstRow[0].Items.OfType<RowCellAnchor>().Count());
        Assert.Empty(firstRow.Skip(1).SelectMany(row => row.Items.OfType<RowCellAnchor>()));
    }

    /// <summary>
    ///     Proves that the table node of the structure carries the source file and the line where the table starts, so that a
    ///     finding about the table can name them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Table_NodeCarriesSourceFileAndLine()
    {
        // Arrange: a paragraph, then a table that starts at line 3
        var markdown = "Intro text.\n\n" + Table(2, 5);

        // Act
        var rows = new BlockLayouter(LayoutTestSupport.DefaultTheme(), FontLibrary.Default).Layout(TableTestSupport.Parse(markdown).Document);

        // Assert
        var node = rows
            .SelectMany(row => row.Items.OfType<RowText>())
            .Select(text => text.Node)
            .Where(node => node is not null)
            .SelectMany(node => node.PathFromRoot())
            .First(node => node.Kind == StructureKind.Table);
        Assert.Equal("t.md", node.SourceName);
        Assert.Equal(3, node.Line);
    }
}
