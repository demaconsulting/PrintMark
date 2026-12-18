using System.Text.RegularExpressions;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for tables in the finished PDF file: the tagged structure (Table, Caption, THead, TBody, TR, TH, TD), the
///     accessibility check, painted fills and lines, caption position, and caption numbering.
/// </summary>
public class TableRenderingTests
{
    private const string Sample = "Table: Results\n\n| Name | Qty | Note |\n|:--|--:|:-:|\n| apple | **3** | red |\n| pear |  | [site](https://example.org) |\n| plum | 7 | |\n";

    private static List<(string Type, int Depth, string Text)> Tree(PdfReadback pdf, string root)
    {
        var elements = RenderingReadback.Structure(pdf);
        var start = elements.ToList().FindIndex(element => RenderingReadback.TypeOf(element) == root);
        var rootDepth = elements[start].Depth;
        var result = new List<(string, int, string)>();
        for (var i = start; i < elements.Count && (i == start || elements[i].Depth > rootDepth); i++)
        {
            result.Add((RenderingReadback.TypeOf(elements[i]), elements[i].Depth - rootDepth, RenderingReadback.FoldedText(elements[i])));
        }

        return result;
    }

    // ----- structure -----

    /// <summary>
    ///     Proves the structure of a table: Table with its Caption, THead with a row of TH, TBody with rows of TD, one
    ///     cell for every column of every row, including the empty ones.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableStructure_TableCaptionHeadBodyRowsCells()
    {
        // Act
        using var pdf = TableTestSupport.Pdf(Sample);
        var tree = Tree(pdf, "Table");

        // Assert: the types with their depth below the table
        var shape = tree.Where(entry => entry.Type != "Link").Select(entry => (entry.Type, entry.Depth)).ToList();
        Assert.Equal(
            [
                ("Table", 0), ("Caption", 1),
                ("THead", 1), ("TR", 2), ("TH", 3), ("TH", 3), ("TH", 3),
                ("TBody", 1), ("TR", 2), ("TD", 3), ("TD", 3), ("TD", 3),
                ("TR", 2), ("TD", 3), ("TD", 3), ("TD", 3),
                ("TR", 2), ("TD", 3), ("TD", 3), ("TD", 3)
            ],
            shape);
        Assert.Equal("Table 1: Results", tree[1].Text);
        Assert.Equal(["Name", "Qty", "Note"], tree.Where(entry => entry.Type == "TH").Select(entry => entry.Text));
        Assert.Equal(["apple", "3", "red", "pear", string.Empty, "site", "plum", "7", string.Empty], tree.Where(entry => entry.Type == "TD").Select(entry => entry.Text));
    }

    /// <summary>
    ///     Proves that header cells say they head a column, and that the link in a cell is a Link element inside the cell.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableStructure_HeaderScopeColumnAndLinkInCell()
    {
        // Act
        using var pdf = TableTestSupport.Pdf(Sample);

        // Assert
        Assert.Equal(3, Regex.Matches(pdf.Raw, @"/Scope\s*/Column", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        var tree = Tree(pdf, "Table");
        var link = tree.FindIndex(entry => entry.Type == "Link");
        Assert.True(link > 0);
        Assert.Equal("TD", tree[link - 1].Type);
        Assert.Single(pdf.Links(0));
    }

    /// <summary>
    ///     Proves that the accessibility checker finds nothing in tables: a sample with a caption, an empty cell and a
    ///     link, a table across pages with a repeated header, and a table with a spanning cell.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableAccessibility_CheckerFindsNothing()
    {
        // Arrange
        const string grid = "# Grid\n\n+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n| x   | y   |\n+-----+-----+\n";

        // Act
        using var sample = TableTestSupport.Pdf("# Title\n\n" + Sample);
        using var long_ = TableTestSupport.Pdf("# Title\n\n" + TableTestSupport.Rows(100));
        using var spanning = TableTestSupport.Pdf(grid);

        // Assert
        Assert.Empty(sample.AccessibilityIssues);
        Assert.Empty(long_.AccessibilityIssues);
        Assert.Empty(spanning.AccessibilityIssues);
        Assert.Equal(1, RenderingReadback.Structure(long_).Count(element => RenderingReadback.TypeOf(element) == "Table"));
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(long_));
    }

    /// <summary>
    ///     Proves that all the text of the cells is in the structure or artifacts: no untagged letters on a table page.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableText_AllTaggedOrArtifact()
    {
        // Act
        using var pdf = TableTestSupport.Pdf(TableTestSupport.Rows(90));

        // Assert
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Contains("R90", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a cell that spans two columns is tagged with the span.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableStructure_SpanningCellHasColSpan()
    {
        // Arrange
        const string grid = "+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n";

        // Act
        using var pdf = TableTestSupport.Pdf(grid);

        // Assert
        Assert.Matches(new Regex(@"/ColSpan\s+2", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
    }

    // ----- painting -----

    /// <summary>
    ///     Proves that fills and lines are painted by the border and fill settings: nothing for none, more for grid than
    ///     for horizontal, and two stripe rectangles fewer without a stripe fill.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TablePainting_FillsAndBorders()
    {
        // Arrange
        const string table = "| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |\n| 5 | 6 |\n| 7 | 8 |\n| 9 | 0 |\n";
        static int Rectangles(string style)
        {
            using var pdf = TableTestSupport.Pdf(table, TableTestSupport.BindTheme($"styles: {{table: {{{style}}}}}", out _));
            return pdf.Rectangles(0).Count;
        }

        // Act
        var none = Rectangles("borders: none, header-fill: none, stripe-fill: none");
        var noStripes = Rectangles("stripe-fill: none");
        var striped = Rectangles("borders: horizontal");
        var grid = Rectangles("borders: grid");
        var noBorderStripes = Rectangles("borders: none");

        // Assert: header fill (1) + 2 stripe rows (rows 2 and 4 of the body) + lines
        Assert.Equal(0, none);
        Assert.Equal(striped - 2, noStripes);
        Assert.True(grid > striped);
        Assert.Equal(3, noBorderStripes);
    }

    /// <summary>
    ///     Proves that the borders are layout artifacts and that the fills are not tagged content.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TablePainting_RectanglesAreArtifacts()
    {
        // Act
        using var pdf = TableTestSupport.Pdf(Sample);
        var rectangles = RenderingReadback.Rectangles(pdf, 0);

        // Assert
        Assert.NotEmpty(rectangles);
        Assert.All(rectangles, rectangle => Assert.Equal("Layout", rectangle.ArtifactType));
    }

    /// <summary>
    ///     Proves where the caption goes: above the table by default and below it when the theme says so.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableCaption_AboveOrBelow()
    {
        // Arrange
        var below = TableTestSupport.BindTheme("styles: {table: {caption: below}}", out _);
        const string markdown = "Table: Cap\n\n| a | b |\n|---|---|\n| 1 | 2 |\n";

        // Act
        using var above = TableTestSupport.Pdf(markdown);
        using var underneath = TableTestSupport.Pdf(markdown, below);

        // Assert
        static double Top(PdfReadback pdf, string start) => pdf.Lines(0).First(line => line.Text.StartsWith(start, StringComparison.Ordinal)).Top;
        Assert.True(Top(above, "Table 1") < Top(above, "a"));
        Assert.True(Top(underneath, "Table 1") > Top(underneath, "1"));
        var tree = Tree(underneath, "Table");
        Assert.Equal("Caption", tree[^1].Type);
    }

    // ----- numbering -----

    /// <summary>
    ///     Proves that captions are numbered in document order, with the label of the theme, and that the label is bold.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableNumbering_CountsTablesInOrder()
    {
        // Act
        using var pdf = TableTestSupport.Pdf("Table: First\n\n| a |\n|---|\n| 1 |\n\nTable: Second\n\n| b |\n|---|\n| 2 |\n\nTable: Third\n\n| c |\n|---|\n| 3 |\n");

        // Assert
        var text = pdf.FoldedAllText;
        Assert.Contains("Table 1: First", text, StringComparison.Ordinal);
        Assert.Contains("Table 2: Second", text, StringComparison.Ordinal);
        Assert.Contains("Table 3: Third", text, StringComparison.Ordinal);
        var label = pdf.Letters(0).First(letter => letter.Text == "T" && !RenderingReadback.IsArtifact(letter));
        Assert.Contains("Bold", label.FontName, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that numbering can be switched off (the caption is the text alone and does not count), and that the
    ///     label can be changed, including the position of the number in it.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableNumbering_OffAndCustomLabel()
    {
        // Arrange
        const string markdown = "Table: First\n\n| a |\n|---|\n| 1 |\n\nTable: Second\n\n| b |\n|---|\n| 2 |\n";

        // Act
        using var off = TableTestSupport.Pdf(markdown, TableTestSupport.BindTheme("styles: {table: {number: false}}", out _));
        using var custom = TableTestSupport.Pdf(markdown, TableTestSupport.BindTheme("styles: {table: {label: 'Tab. {n} - '}}", out _));

        // Assert
        Assert.DoesNotContain("Table 1", off.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("First", off.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Tab. 1 - First", custom.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Tab. 2 - Second", custom.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a table without a caption takes no number and that the next caption is still number 1.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableNumbering_TableWithoutCaptionTakesNoNumber()
    {
        // Act
        using var pdf = TableTestSupport.Pdf("| a |\n|---|\n| 1 |\n\nTable: Only\n\n| b |\n|---|\n| 2 |\n");

        // Assert
        Assert.Contains("Table 1: Only", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Table 2", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Equal(2, RenderingReadback.Structure(pdf).Count(element => RenderingReadback.TypeOf(element) == "Table"));
    }

    /// <summary>
    ///     Proves that the table numbers continue from one part of a document to the next.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TableNumbering_ContinuesAcrossParts()
    {
        // Arrange
        var first = TableTestSupport.Parse("# One\n\nTable: A\n\n| a |\n|---|\n| 1 |\n").Document;
        var second = TableTestSupport.Parse("# Two\n\nTable: B\n\n| b |\n|---|\n| 2 |\n").Document;
        var parts = new[] { new PartInput("one", 0, null, false, first), new PartInput("two", 1, null, true, second) };

        // Act
        var layout = Paginator.Paginate(parts, LayoutTestSupport.DefaultTheme(), FontLibrary.Default, MetaMap.Empty);

        // Assert
        var lines = LayoutTestSupport.ContentLines(layout);
        Assert.Contains(lines, line => line.StartsWith("Table 1: A", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Table 2: B", StringComparison.Ordinal));
    }
}
