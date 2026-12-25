using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Pandoc tables of the MarkdownParser unit: simple, headerless, and multiline tables become table
///     blocks (never a heading), their cells are Markdown, and text that is no table is reported.
/// </summary>
public class MarkdownParserPandocTableTests
{
    /// <summary>
    ///     A simple table with a header, two rows, and a caption below it.
    /// </summary>
    private const string SimpleTable = "  Name   Qty   Note\n-------- ---- ------\nApples    12   red\nPears      3   green\n";

    /// <summary>
    ///     Parses one Markdown text as a single source.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <param name="strict">Whether the document is built strict.</param>
    /// <returns>The parse result.</returns>
    private static ParseResult Parse(string text, bool strict = false)
    {
        var sources = new List<MarkdownSource> { new("test.md", text) };
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, null, string.Empty, strict));
    }

    /// <summary>
    ///     Gets the plain text of every cell of a row.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The text of the cells.</returns>
    private static string[] CellTexts(TableRowData row) =>
        [.. row.Cells.Select(cell => InlineText.ToPlainText(cell.Content))];

    /// <summary>
    ///     Proves the failing case of the issue: the line above the dashes is a header row, never a heading.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SimpleTable_IsTableBlockNotHeading()
    {
        // Act
        var result = Parse("Before the table.\n\n" + SimpleTable + "\nAfter the table.\n");

        // Assert: paragraph, table, paragraph; no heading and no rule, and nothing reported
        Assert.Equal(3, result.Document.Blocks.Count);
        Assert.IsType<Paragraph>(result.Document.Blocks[0]);
        var table = Assert.IsType<TableBlock>(result.Document.Blocks[1]);
        Assert.IsType<Paragraph>(result.Document.Blocks[2]);
        Assert.DoesNotContain(result.Document.Blocks, block => block is Heading or ThematicBreak);
        Assert.Equal(3, table.Line);
        Assert.Equal(3, table.Columns.Count);
        Assert.Equal(["Name", "Qty", "Note"], CellTexts(Assert.Single(table.Header)));
        Assert.Equal(["Apples", "12", "red"], CellTexts(table.Body[0]));
        Assert.Equal(["Pears", "3", "green"], CellTexts(table.Body[1]));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the cells are Markdown: emphasis, links, code, and spans work in them.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CellInlines_EmphasisLinkSpan()
    {
        // Arrange: one row with emphasis, a link, code, and a bracketed span, each in a column of its own
        var text = "A".PadRight(9) + "B".PadRight(19) + "C".PadRight(8) + "D\n"
            + "-------- ------------------ ------- ------------\n"
            + "*bold*".PadRight(9) + "[x](https://a.b)".PadRight(19) + "`c`".PadRight(8) + "[s]{.note}\n";

        // Act
        var result = Parse(text);

        // Assert
        var table = Assert.IsType<TableBlock>(Assert.Single(result.Document.Blocks));
        var cells = table.Body[0].Cells;
        Assert.IsType<Emphasis>(Assert.Single(cells[0].Content));
        Assert.IsType<Link>(Assert.Single(cells[1].Content));
        Assert.IsType<CodeSpan>(Assert.Single(cells[2].Content));
        Assert.IsType<Span>(Assert.Single(cells[3].Content));
    }

    /// <summary>
    ///     Proves that a table without a header has an empty header and only body rows.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeaderlessTable_EmptyHeader()
    {
        // Act
        var result = Parse("------- -------\nfirst    second\nthird    fourth\n------- -------\n");

        // Assert
        var table = Assert.IsType<TableBlock>(Assert.Single(result.Document.Blocks));
        Assert.Empty(table.Header);
        Assert.Equal(2, table.Body.Count);
        Assert.Equal(["first", "second"], CellTexts(table.Body[0]));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a cell that Markdown would read as something else than text is kept as text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CellThatLooksLikeABlock_IsKeptAsText()
    {
        // Arrange: a number sign, a bullet, and a quotation mark at the start of cells
        const string text = "  A       B       C\n------- ------- -------\n# one   - two   > three\n";

        // Act
        var result = Parse(text);

        // Assert
        var table = Assert.IsType<TableBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal(["# one", "- two", "> three"], CellTexts(table.Body[0]));
    }

    /// <summary>
    ///     Proves that a caption before or after the table belongs to it, and that its label is not part of the text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_TableCaption_BeforeAndAfter_AreAttached()
    {
        // Act
        var after = Parse(SimpleTable + "\nTable: Fruit in stock {#tbl:fruit}\n");
        var before = Parse(": Fruit in stock\n\n" + SimpleTable);

        // Assert: one table with the caption in both places, and no paragraph left over
        var afterTable = Assert.IsType<TableBlock>(Assert.Single(after.Document.Blocks));
        var beforeTable = Assert.IsType<TableBlock>(Assert.Single(before.Document.Blocks));
        Assert.Equal("Fruit in stock", InlineText.ToPlainText(afterTable.Caption!));
        Assert.Equal("Fruit in stock", InlineText.ToPlainText(beforeTable.Caption!));
    }

    /// <summary>
    ///     Proves that the relative widths are set for a multiline table and for a table that is wider than a pipe table may
    ///     be, and only then.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Widths_OnlyForMultilineOrLongLines()
    {
        // Arrange: a short simple table, a multiline table, and a simple table with a line of more than 72 characters
        var longRow = "x    " + new string('y', 80) + "\n";
        var simple = Parse(SimpleTable);
        var multiline = Parse("-----------------------\n Id   Description\n---- ------------------\n 1    First\n\n 2    Second\n-----------------------\n");
        var wide = Parse("  A    B\n----- ----\n" + longRow);

        // Assert: no widths for the short simple table; the dashes give the others
        Assert.All(Assert.IsType<TableBlock>(Assert.Single(simple.Document.Blocks)).Columns, column => Assert.Null(column.RelativeWidth));
        var multilineColumns = Assert.IsType<TableBlock>(Assert.Single(multiline.Document.Blocks)).Columns;
        Assert.Equal(4.0 / 22, multilineColumns[0].RelativeWidth!.Value, 6);
        Assert.Equal(18.0 / 22, multilineColumns[1].RelativeWidth!.Value, 6);
        Assert.All(Assert.IsType<TableBlock>(Assert.Single(wide.Document.Blocks)).Columns, column => Assert.NotNull(column.RelativeWidth));
    }

    /// <summary>
    ///     Proves that the alignment of the columns reaches the table block.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Alignment_ReachesTheColumns()
    {
        // Act
        var result = Parse("   Right Left    Full-wide   Center\n-------- ------- --------- ----------\n1\n");

        // Assert
        var table = Assert.IsType<TableBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal([ColumnAlign.Right, ColumnAlign.Left, ColumnAlign.Default, ColumnAlign.Center], table.Columns.Select(column => column.Align));
    }

    /// <summary>
    ///     Proves that a problem in a cell is reported at the line of the row, not at the line of the table.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CellDiagnostic_NamesTheLineOfTheRow()
    {
        // Arrange: a remote image in the third line of the table
        const string text = "  A     B\n------- -------\nx       y\nz       ![alt](https://example.com/a.png)\n";

        // Act
        var result = Parse(text);

        // Assert: the image is reported (PM0002) and the report names line 4
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedImage);
        Assert.Equal(4, report.Line);
    }

    /// <summary>
    ///     Proves that text that looks like a table and is none is reported as PM0050: a warning, and an error in strict mode.
    /// </summary>
    /// <param name="strict">Whether the document is strict.</param>
    /// <param name="severity">The expected severity.</param>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Warning)]
    [InlineData(true, DiagnosticSeverity.Error)]
    public void MarkdownParser_Parse_IncompleteTable_PM0050_WarningAndErrorInStrict(bool strict, DiagnosticSeverity severity)
    {
        // Arrange: a header and a line of dash groups without any row
        const string text = "Intro\n\n  A    B\n----- ----\n\nAfter\n";

        // Act
        var result = Parse(text, strict);

        // Assert: the text stays text, and the report names the line, the reason, and the way out
        Assert.DoesNotContain(result.Document.Blocks, block => block is TableBlock);
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PandocTableNotRecognized);
        Assert.Equal("PM0050", report.Code);
        Assert.Equal(severity, report.Severity);
        Assert.Equal(3, report.Line);
        Assert.Contains("markdown/tables", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that no row ever becomes a heading, even when the table is not recognized.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnrecognizedTable_NeverMakesAHeading()
    {
        // Arrange: a header over dash groups with a word that crosses a column boundary
        const string text = "  A    B\n----- ----\nlonger   x\n";

        // Act
        var result = Parse(text);

        // Assert
        Assert.DoesNotContain(result.Document.Blocks, block => block is Heading);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.PandocTableNotRecognized);
    }

    /// <summary>
    ///     Proves that a heading with a single dash group and a rule of single dashes are not reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SetextHeadingAndRule_AreNotTables()
    {
        // Act
        var result = Parse("Heading\n-------\n\ntext\n\n- - -\n\nmore\n");

        // Assert
        Assert.Contains(result.Document.Blocks, block => block is Heading);
        Assert.Contains(result.Document.Blocks, block => block is ThematicBreak);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves the report of the issue as the parser sees it: the cell of a multiline table that wraps over two source
    ///     lines is one cell of one body row (never an extra row with empty first cells), the table is still a multiline
    ///     table with the relative widths of its dashes and the alignment of its header, and nothing is reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MultilineTableContinuationLine_IsOneCellOfOneRow()
    {
        // Arrange: the second column is right aligned; the last cell of the first row wraps over two lines
        var text =
            new string('-', 30) + "\n"
            + " Id".PadRight(5) + "Count".PadLeft(8) + " Description\n"
            + "---- -------- --------------\n"
            + " 1        12   First line of\n"
            + "               the description\n"
            + " 2         3   Short\n"
            + new string('-', 30) + "\n";

        // Act
        var result = Parse(text);

        // Assert
        var table = Assert.IsType<TableBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal(["Id", "Count", "Description"], CellTexts(Assert.Single(table.Header)));
        Assert.Equal(2, table.Body.Count);
        Assert.Equal(["1", "12", "First line of the description"], CellTexts(table.Body[0]));
        Assert.Equal(["2", "3", "Short"], CellTexts(table.Body[1]));
        Assert.Equal(4.0 / 26, table.Columns[0].RelativeWidth!.Value, 6);
        Assert.Equal(8.0 / 26, table.Columns[1].RelativeWidth!.Value, 6);
        Assert.Equal(ColumnAlign.Right, table.Columns[1].Align);
        Assert.Empty(result.Diagnostics);
    }
}
