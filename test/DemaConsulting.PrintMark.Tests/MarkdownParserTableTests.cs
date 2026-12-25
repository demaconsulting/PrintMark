using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests for how the Markdown parser reads tables: pipe and grid tables into the table model with header, body,
///     alignment, column spans, inline formatting, relative widths, and captions.
/// </summary>
public class MarkdownParserTableTests
{
    /// <summary>
    ///     Proves that a pipe table gives a header row, body rows, and the alignment of each column from the separator row.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_PipeTable_ReadsHeaderBodyAndAlignment()
    {
        // Arrange
        const string markdown = "| Name | Qty | Note |\n|:-----|----:|:----:|\n| apple | 3 | red |\n| pear | 12 | green |\n";

        // Act
        var result = TableTestSupport.Parse(markdown);
        var table = result.Document.Blocks.OfType<TableBlock>().Single();

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Single(table.Header);
        Assert.Equal(2, table.Body.Count);
        Assert.Equal(
            [ColumnAlign.Left, ColumnAlign.Right, ColumnAlign.Center],
            table.Columns.Select(column => column.Align));
        Assert.Equal(["Name", "Qty", "Note"], table.Header[0].Cells.Select(cell => InlineText.ToPlainText(cell.Content)));
        Assert.Equal("pear", InlineText.ToPlainText(table.Body[1].Cells[0].Content));
        Assert.Equal(1, table.Line);
        Assert.Equal("t.md", table.SourceName);
    }

    /// <summary>
    ///     Proves that a column without alignment colons has the default alignment.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_NoAlignmentColons_DefaultAlignment()
    {
        // Act
        var table = TableTestSupport.Table("| a | b |\n|---|---|\n| 1 | 2 |\n");

        // Assert
        Assert.All(table.Columns, column => Assert.Equal(ColumnAlign.Default, column.Align));
    }

    /// <summary>
    ///     Proves that formatting and links inside cells are kept as inline content.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_CellFormatting_KeptAsInlines()
    {
        // Act
        var table = TableTestSupport.Table("| a | b | c |\n|---|---|---|\n| **bold** and *it* | `code` | [site](https://example.org) |\n");

        // Assert
        var cells = table.Body[0].Cells;
        Assert.Contains(cells[0].Content, inline => inline is Strong);
        Assert.Contains(cells[0].Content, inline => inline is Emphasis);
        Assert.Contains(cells[1].Content, inline => inline is CodeSpan { Text: "code" });
        Assert.Contains(cells[2].Content, inline => inline is Link { Uri: "https://example.org/" });
    }

    /// <summary>
    ///     Proves that a cell that spans two columns of a grid table keeps its column span.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_GridTableColumnSpan_SpansColumns()
    {
        // Arrange
        const string markdown = "+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n| x   | y   |\n+-----+-----+\n";

        // Act
        var table = TableTestSupport.Table(markdown);

        // Assert
        Assert.Single(table.Body[0].Cells);
        Assert.Equal(2, table.Body[0].Cells[0].ColumnSpan);
        Assert.Equal(2, table.Body[1].Cells.Count);
    }

    /// <summary>
    ///     Proves that a grid table gives its header (the rows above the double rule) and body rows.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_GridTable_ReadsHeaderAndBody()
    {
        // Arrange
        const string markdown = "+-------+-------+\n| Name  | Value |\n+=======+=======+\n| one   | 1     |\n+-------+-------+\n| two   | 2     |\n+-------+-------+\n";

        // Act
        var table = TableTestSupport.Table(markdown);

        // Assert
        Assert.Single(table.Header);
        Assert.Equal(2, table.Body.Count);
        Assert.Equal("Value", InlineText.ToPlainText(table.Header[0].Cells[1].Content));
        Assert.Equal("two", InlineText.ToPlainText(table.Body[1].Cells[0].Content));
    }

    /// <summary>
    ///     Proves that a table without a header separator is not a pipe table, and that a table may have no body.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_HeaderOnly_HasNoBody()
    {
        // Act
        var table = TableTestSupport.Table("| a | b |\n|---|---|\n");

        // Assert
        Assert.Single(table.Header);
        Assert.Empty(table.Body);
    }

    /// <summary>
    ///     Proves that short tables size their columns by content and that a table with a long line takes relative
    ///     widths from the dashes of the separator row.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_RelativeWidths_OnlyWhenALineIsLong()
    {
        // Arrange: the same table with a short and with a very long separator row
        var shortTable = TableTestSupport.Table("| a | b |\n|--|------|\n| 1 | 2 |\n");
        var longLine = "| a | b |\n|" + new string('-', 20) + "|" + new string('-', 60) + "|\n| 1 | 2 |\n";
        var longTable = TableTestSupport.Table(longLine);

        // Assert
        Assert.All(shortTable.Columns, column => Assert.Null(column.RelativeWidth));
        Assert.Equal(2, longTable.Columns.Count);
        Assert.Equal(0.25, longTable.Columns[0].RelativeWidth!.Value, 2);
        Assert.Equal(0.75, longTable.Columns[1].RelativeWidth!.Value, 2);
    }

    /// <summary>
    ///     Proves that a separator row whose dashes carry no ratio (equal dash counts, or every count at most three) gives no
    ///     relative widths even when a line of the table is long, so that the content decides the columns, while distinct
    ///     dash counts stay explicit ratios (the Pandoc rule).
    /// </summary>
    [Theory]
    [InlineData("| --- | --- | ---: | --- |", false)]
    [InlineData("|---|---|---:|---|", false)]
    [InlineData("|:-|:-|-:|:-:|", false)]
    [InlineData("|-|--|---|--|", false)]
    [InlineData("| ------ | ------ | ------ | ------ |", false)]
    [InlineData("|----|------------|----|---|", true)]
    [InlineData("| - | ---------- | - | - |", true)]
    public void MarkdownParser_Table_SeparatorDashes_CarryARatioOnlyWhenTheyDiffer(string separator, bool ratio)
    {
        // Arrange: a line longer than the plain-table limit, so that only the dashes can decide
        var markdown = $"| Review ID | Title | Files | Fingerprint |\n{separator}\n| Example-App-Host-Conversation-Lifecycle-Restore | Review that the Host is Correct | 14 | abcd |\n";

        // Act
        var table = TableTestSupport.Table(markdown);

        // Assert
        Assert.Equal(4, table.Columns.Count);
        Assert.Equal(ratio, table.Columns.All(column => column.RelativeWidth is > 0));
        Assert.Equal(ratio, table.Columns.Any(column => column.RelativeWidth is not null));
    }

    /// <summary>
    ///     Proves that the distinct dash counts of a long table become the ratios of the columns in proportion, also in a
    ///     block quote and in a list item, and that an escaped pipe does not add a cell to the separator.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_SeparatorDashes_RatiosInQuoteListAndWithEscapedPipe()
    {
        // Arrange
        const string Row = "| a very long cell text that makes the line much longer than the plain table limit | b |";
        var plain = TableTestSupport.Table("| Name | Value |\n|-----------|---|\n" + Row + "\n");
        var quoted = Assert.IsType<TableBlock>(Assert.IsType<BlockQuote>(TableTestSupport.Parse("> | Name | Value |\n> |-----------|---|\n> " + Row + "\n").Document.Blocks.Single()).Blocks.Single());
        var listed = Assert.IsType<TableBlock>(Assert.IsType<ListBlock>(TableTestSupport.Parse("- item\n\n  | Name | Value |\n  |-----------|---|\n  " + Row + "\n").Document.Blocks.Single()).Items[0].Blocks[^1]);
        var equalInQuote = Assert.IsType<TableBlock>(Assert.IsType<BlockQuote>(TableTestSupport.Parse("> | Name | Value |\n> |---|---|\n> " + Row + "\n").Document.Blocks.Single()).Blocks.Single());
        var escaped = TableTestSupport.Table("| Name | Value |\n|-----------|---|\n| a \\| b | very long cell text that makes the line much longer than the plain table limit |\n");

        // Assert
        foreach (var table in new[] { plain, quoted, listed, escaped })
        {
            Assert.Equal(11.0 / 14, table.Columns[0].RelativeWidth!.Value, 2);
            Assert.Equal(3.0 / 14, table.Columns[1].RelativeWidth!.Value, 2);
        }

        Assert.All(equalInQuote.Columns, column => Assert.Null(column.RelativeWidth));
    }

    /// <summary>
    ///     Proves that a grid table keeps its behavior: its ruler is not read as a pipe-table separator, so the rule for
    ///     separator dashes leaves it alone.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_SeparatorDashes_GridTableUnchanged()
    {
        // Arrange
        const string Grid = "+----------------------------------------------+------+\n| Name of a long grid table column heading     | Qty  |\n+==============================================+======+\n| apple                                        | 3    |\n+----------------------------------------------+------+\n";

        // Act
        var table = TableTestSupport.Table(Grid);

        // Assert: the widths of a grid table come from its ruler as before
        Assert.Equal(2, table.Columns.Count);
        Assert.Equal(table.Columns[0].RelativeWidth is null, table.Columns[1].RelativeWidth is null);
    }

    /// <summary>
    ///     Proves that a span in a table cell, a table caption, and a header cell is kept as a span inline.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_Span_InCellHeaderAndCaption()
    {
        // Act
        var result = TableTestSupport.Parse("Table: Stock of [pears]{.caps}\n\n| Fruit | [Weight]{.label} |\n|---|---|\n| [Pippin]{.placeholder} | 120 |\n");

        // Assert
        Assert.Empty(result.Diagnostics);
        var table = result.Document.Blocks.OfType<TableBlock>().Single();
        Assert.Equal("Stock of pears", InlineText.ToPlainText(table.Caption!));
        Assert.Contains(table.Caption!, inline => inline is Span { ClassName: "caps" });
        Assert.Equal("label", Assert.IsType<Span>(Assert.Single(table.Header[0].Cells[1].Content)).ClassName);
        Assert.Equal("placeholder", Assert.IsType<Span>(Assert.Single(table.Body[0].Cells[0].Content)).ClassName);
    }

    /// <summary>
    ///     Proves that a "Table:" paragraph before the table is its caption and is not a paragraph of its own.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_CaptionBefore_BecomesCaption()
    {
        // Act
        var result = TableTestSupport.Parse("Text.\n\nTable: Sales by *region*\n\n| a | b |\n|---|---|\n| 1 | 2 |\n");

        // Assert
        var table = result.Document.Blocks.OfType<TableBlock>().Single();
        Assert.Equal("Sales by region", InlineText.ToPlainText(table.Caption!));
        Assert.Contains(table.Caption!, inline => inline is Emphasis);
        Assert.Single(result.Document.Blocks.OfType<Paragraph>());
    }

    /// <summary>
    ///     Proves that a caption after the table, in the colon form, with a cross-reference label, is read and the label dropped.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_CaptionAfter_ColonFormAndLabelDropped()
    {
        // Act
        var result = TableTestSupport.Parse("| a | b |\n|---|---|\n| 1 | 2 |\n\n: Results {#tbl:results}\n\nNext paragraph.\n");

        // Assert
        var table = result.Document.Blocks.OfType<TableBlock>().Single();
        Assert.Equal("Results", InlineText.ToPlainText(table.Caption!));
        Assert.Equal(["Next paragraph."], result.Document.Blocks.OfType<Paragraph>().Select(p => InlineText.ToPlainText(p.Content)));
    }

    /// <summary>
    ///     Proves that a table without a caption has none, and that a paragraph starting with "Table:" that is not beside
    ///     a table stays a paragraph.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_NoCaption_StaysNullAndPlainParagraphKept()
    {
        // Act
        var result = TableTestSupport.Parse("Table: not beside a table\n\nText.\n\n| a |\n|---|\n| 1 |\n");

        // Assert
        Assert.Null(result.Document.Blocks.OfType<TableBlock>().Single().Caption);
        Assert.Equal(2, result.Document.Blocks.OfType<Paragraph>().Count());
    }

    /// <summary>
    ///     Proves that a caption belongs to the nearest table: a caption below the first table is not taken by the second.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_CaptionBetweenTables_BelongsToPrecedingTableWithoutCaption()
    {
        // Act
        var result = TableTestSupport.Parse("| a |\n|---|\n| 1 |\n\nTable: First\n\n| b |\n|---|\n| 2 |\n");
        var tables = result.Document.Blocks.OfType<TableBlock>().ToList();

        // Assert
        Assert.Equal("First", InlineText.ToPlainText(tables[0].Caption!));
        Assert.Null(tables[1].Caption);
    }

    /// <summary>
    ///     Proves that block content inside a grid table cell is written as plain text and reported as information.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_BlockContentInCell_PlainTextWithInfo()
    {
        // Arrange: a grid table cell with a bullet list
        const string markdown = "+-------+----------+\n| Name  | Items    |\n+=======+==========+\n| one   | - alpha  |\n|       | - beta   |\n+-------+----------+\n";

        // Act
        var result = TableTestSupport.Parse(markdown);

        // Assert
        var table = result.Document.Blocks.OfType<TableBlock>().Single();
        var text = InlineText.ToPlainText(table.Body[0].Cells[1].Content);
        Assert.Contains("alpha", text, StringComparison.Ordinal);
        Assert.Contains("beta", text, StringComparison.Ordinal);
        Assert.All(result.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
    }

    /// <summary>
    ///     Proves decision D6: a row span of a grid table is not supported, so the cell is written in its own row and the
    ///     fallback is reported once as an information diagnostic (PM0001) with the source and line, while the column span
    ///     of another table is kept without a diagnostic.
    /// </summary>
    [Fact]
    public void MarkdownParser_Table_RowSpan_FallsBackToOneRowAndReportsInfo()
    {
        // Arrange: a grid table whose first cell covers two rows
        const string rowSpan = "+-------+-------+\n| one   | 1     |\n+       +-------+\n|       | 2     |\n+-------+-------+\n";
        const string columnSpan = "+-------+-------+\n| Name  | Value |\n+=======+=======+\n| both columns  |\n+-------+-------+\n";

        // Act
        var spanned = TableTestSupport.Parse(rowSpan);
        var columns = TableTestSupport.Parse(columnSpan);

        // Assert: one table, the content survives, and exactly one PM0001 Info names the source and the line
        var table = spanned.Document.Blocks.OfType<TableBlock>().Single();
        Assert.Contains("one", string.Join(' ', table.Body.SelectMany(row => row.Cells).Select(cell => InlineText.ToPlainText(cell.Content))), StringComparison.Ordinal);
        Assert.Contains("2", string.Join(' ', table.Body.SelectMany(row => row.Cells).Select(cell => InlineText.ToPlainText(cell.Content))), StringComparison.Ordinal);
        var info = Assert.Single(spanned.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedTable);
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Equal("t.md", info.Source);
        Assert.True(info.Line > 0);
        Assert.DoesNotContain(columns.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedTable);
    }
}
