using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for tables across pages: page rollover, the repeated header (drawn as an artifact, not in the structure),
///     rows kept whole, a row taller than a page, captions staying with their table, and tables without a header.
/// </summary>
public class TablePaginationTests
{
    private static IEnumerable<PlacedText> HeaderCopies(Page page) =>
        page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Decoration);

    private static IEnumerable<string> BodyRowIds(Page page) =>
        LayoutTestSupport.ContentOf(page).Select(text => text.Text.Trim()).Where(text => text.StartsWith('R') && text.Length <= 5 && text.Skip(1).All(char.IsDigit));

    /// <summary>
    ///     Proves that a long table runs over several pages with every row on exactly one page, in order.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_LongTable_SpansPagesEveryRowOnce()
    {
        // Act
        var layout = TableTestSupport.Layout(TableTestSupport.Rows(120));

        // Assert
        Assert.True(layout.Pages.Count >= 3, $"{layout.Pages.Count}");
        var ids = layout.Pages.SelectMany(BodyRowIds).ToList();
        Assert.Equal(Enumerable.Range(1, 120).Select(i => $"R{i}"), ids);
    }

    /// <summary>
    ///     Proves that a page that continues a table starts with a copy of the header, drawn as decoration (an artifact), and
    ///     that the first page has no such copy.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_ContinuationPage_RepeatsHeaderAsDecoration()
    {
        // Act
        var layout = TableTestSupport.Layout(TableTestSupport.Rows(120));

        // Assert
        Assert.DoesNotContain(HeaderCopies(layout.Pages[0]), text => text.Text.Contains("Description", StringComparison.Ordinal));
        for (var i = 1; i < layout.Pages.Count; i++)
        {
            var copy = HeaderCopies(layout.Pages[i]).Where(text => text.Role == ItemRole.Decoration && text.Node is null).ToList();
            Assert.Contains(copy, text => text.Text.Contains("Description", StringComparison.Ordinal));
        }

        // The header is also in the file as an artifact and not in the structure: three TH, however many pages
        using var pdf = TableTestSupport.Pdf(TableTestSupport.Rows(120));
        var structure = RenderingReadback.Structure(pdf);
        Assert.Equal(3, structure.Count(element => RenderingReadback.TypeOf(element) == "TH"));
        Assert.Equal(1, structure.Count(element => RenderingReadback.TypeOf(element) == "Table"));
        Assert.Equal(1, structure.Count(element => RenderingReadback.TypeOf(element) == "THead"));
        var second = pdf.Letters(1).Where(letter => letter.Text is "D" && RenderingReadback.IsArtifact(letter));
        Assert.NotEmpty(second);
    }

    /// <summary>
    ///     Proves that a continuation page has at least two body rows beside the header, and that no page ends with a single row of the table.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_EveryPage_HasAtLeastTwoBodyRows()
    {
        // Act: tables of many lengths, so that every possible break position is tried
        for (var rows = 20; rows < 70; rows += 3)
        {
            var layout = TableTestSupport.Layout("Intro.\n\n" + TableTestSupport.Rows(rows));
            var counts = layout.Pages.Select(page => BodyRowIds(page).Count()).Where(count => count > 0).ToList();

            // Assert
            Assert.All(counts, count => Assert.True(count >= 2, $"{rows} rows: {string.Join(",", counts)}"));
        }
    }

    /// <summary>
    ///     Proves that a caption above the table never ends a page alone: the caption is on the page of the header, wherever the table starts.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_CaptionAbove_StaysWithHeader()
    {
        for (var filler = 1; filler <= 45; filler++)
        {
            // Arrange: more and more text before the table moves the table across the end of the page
            var markdown = string.Join("\n\n", Enumerable.Range(0, filler).Select(i => $"Filler {i} " + LayoutTestSupport.Words(14))) + "\n\nTable: A caption\n\n" + TableTestSupport.Rows(8);

            // Act
            var layout = TableTestSupport.Layout(markdown);

            // Assert
            var captionPage = layout.Pages.First(page => LayoutTestSupport.ContentOf(page).Any(text => text.Text.StartsWith("Table 1:", StringComparison.Ordinal)));
            Assert.Contains(LayoutTestSupport.ContentOf(captionPage), text => text.Text.Trim() == "ID");
        }
    }

    /// <summary>
    ///     Proves that a caption below the table is on the page of the last row of the table.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_CaptionBelow_StaysWithLastRow()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles: {table: {caption: below}}", out _);
        for (var filler = 1; filler <= 45; filler++)
        {
            var markdown = string.Join("\n\n", Enumerable.Range(0, filler).Select(i => $"Filler {i} " + LayoutTestSupport.Words(14))) + "\n\n" + TableTestSupport.Rows(8) + "\nTable: A caption\n";

            // Act
            var layout = TableTestSupport.Layout(markdown, theme);

            // Assert
            var captionPage = layout.Pages.First(page => LayoutTestSupport.ContentOf(page).Any(text => text.Text.StartsWith("Table 1:", StringComparison.Ordinal)));
            Assert.Contains(BodyRowIds(captionPage), id => id == "R8");
        }
    }

    /// <summary>
    ///     Proves that no row of a table is cut by a page break and that rows keep their own text and their order: on each
    ///     page every row id is followed by its own complete description and its own result, and the rows of the pages
    ///     together are the rows of the table once, in order.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_WrappedRows_AreAtomic()
    {
        // Arrange: every row takes three lines, and each description ends with a marker that names its row
        var description = LayoutTestSupport.Words(28);
        var rows = string.Concat(Enumerable.Range(1, 60).Select(i => $"| R{i} | {description} u{i} | x |\n"));
        var markdown = "| ID | Description | Result |\n|---|---|---|\n" + rows;

        // Act
        var layout = TableTestSupport.Layout(markdown);

        // Assert: the pages hold the rows once in order, and on each page every row is complete and unmixed
        Assert.True(layout.Pages.Count > 2);
        Assert.Equal(Enumerable.Range(1, 60).Select(i => $"R{i}"), layout.Pages.SelectMany(BodyRowIds));
        foreach (var page in layout.Pages)
        {
            var text = string.Join(' ', LayoutTestSupport.ContentOf(page).Select(line => line.Text.Trim()));
            foreach (var id in BodyRowIds(page))
            {
                var number = id[1..];
                Assert.Contains($"{id} {description} u{number} x", text, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    ///     Proves that a row taller than a page is split across pages, loses no text, and does not fail.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_RowTallerThanPage_SplitsWithoutLosingText()
    {
        // Arrange: one cell of many hundreds of words
        var words = Enumerable.Range(0, 1500).Select(i => $"w{i}x");
        var markdown = "| ID | Text |\n|---|---|\n| first | start |\n| big | " + string.Join(' ', words) + " |\n| last | end |\n";

        // Act
        var layout = TableTestSupport.Layout(markdown);
        using var pdf = TableTestSupport.Pdf(markdown);

        // Assert
        Assert.True(layout.Pages.Count >= 3);
        var text = pdf.FoldedAllText;
        Assert.Contains("w0x", text, StringComparison.Ordinal);
        Assert.Contains("w1499x", text, StringComparison.Ordinal);
        Assert.Contains("last end", text, StringComparison.Ordinal);
        Assert.Equal(1500, System.Text.RegularExpressions.Regex.Matches(text, @"w\d+x", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
    }

    /// <summary>
    ///     Proves that a table with <c>repeat-header: false</c> has no copy of the header on its continuation pages.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_RepeatHeaderOff_NoHeaderCopies()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles: {table: {repeat-header: false}}", out _);

        // Act
        var layout = TableTestSupport.Layout(TableTestSupport.Rows(120), theme);

        // Assert
        Assert.True(layout.Pages.Count > 1);
        Assert.All(layout.Pages, page => Assert.DoesNotContain(HeaderCopies(page), text => text.Text.Contains("Description", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a table without a header paginates and repeats nothing.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_NoHeader_NothingRepeated()
    {
        // Arrange: a table model with body rows only
        var cell = (string text) => new TableCellData([new TextRun(text)], 1);
        var body = Enumerable.Range(1, 120).Select(i => new TableRowData([cell($"R{i}"), cell("value")])).ToList();
        var table = new TableBlock([new TableColumnInfo(ColumnAlign.Default, null), new TableColumnInfo(ColumnAlign.Default, null)], [], body, null, "t.md", 1);

        // Act
        var layout = LayoutTestSupport.Paginate(LayoutTestSupport.Doc(table));

        // Assert
        Assert.True(layout.Pages.Count > 1);
        Assert.All(layout.Pages, page => Assert.Empty(HeaderCopies(page)));
        Assert.Equal(120, layout.Pages.SelectMany(BodyRowIds).Count());
    }

    /// <summary>
    ///     Proves that a table that fits the rest of the page stays on it, and one that does not is not pushed to the
    ///     next page as a whole when it can be split.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TablePagination_TableAfterText_StartsOnSamePageAndContinues()
    {
        // Act
        var layout = TableTestSupport.Layout("Some text before.\n\n" + TableTestSupport.Rows(60));

        // Assert
        Assert.Contains(LayoutTestSupport.ContentOf(layout.Pages[0]), text => text.Text.Contains("Some text", StringComparison.Ordinal));
        Assert.NotEmpty(BodyRowIds(layout.Pages[0]));
        Assert.NotEmpty(BodyRowIds(layout.Pages[1]));
    }
}
