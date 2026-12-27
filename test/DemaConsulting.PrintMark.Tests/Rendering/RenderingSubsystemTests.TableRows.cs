using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Subsystem-level tests of Rendering for the structure of table rows that a page break cuts (issue 77): documents go
///     through layout and the whole rendering subsystem, and the file is read back the way a consumer would read it.
/// </summary>
public partial class RenderingSubsystemTests
{
    /// <summary>
    ///     Proves that a table whose rows are cut by a page break, with the long text in the middle column (so that the cell
    ///     that continues is entered again after the cell after it was drawn), is tagged with one cell for each column in every
    ///     row, in column order, with the text of the long cell whole, and that the accessibility checker has no finding.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_TableRows_RowCutByPageBreak_KeepsOneCellPerColumnInOrder()
    {
        // Arrange: three rows, each taller than half a page
        const int words = 360;

        // Act
        using var pdf = TableTestSupport.Pdf(TableRowSplitStructureTests.Table(3, words, longInMiddle: true));

        // Assert: a row runs over two pages, yet every row has its three cells
        Assert.True(pdf.PageCount >= 2, $"{pdf.PageCount} pages");
        var rows = TableRowSplitStructureTests.RowsOf(pdf);
        Assert.Equal(4, rows.Count);
        Assert.All(rows, row => Assert.Equal(3, row.Count));
        for (var r = 1; r <= 3; r++)
        {
            Assert.Equal([$"R{r}", $"S{r}"], [rows[r][0].Text, rows[r][2].Text]);
            Assert.StartsWith($"w{r}x0 ", rows[r][1].Text, StringComparison.Ordinal);
            Assert.EndsWith($"w{r}x{words - 1}", rows[r][1].Text, StringComparison.Ordinal);
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the renderer reports the tables whose rows span different numbers of columns in the file, in the order
    ///     of the file with the source file and line of each, and reports none for a table whose rows agree.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_TableAudit_TablesWithUnequalRows_AreReportedWithTheirSource()
    {
        // Arrange / Act: two tables that are written wrongly, and a good table from layout
        _ = RenderingTestSupport.Render(RenderingTestSupport.UnequalRowTables(("a.md", 4), ("b.md", 30)), out var bad);
        var goodLayout = TableTestSupport.Layout(TableRowSplitStructureTests.Table(2, 5));
        _ = RenderingTestSupport.Render(goodLayout, out var good);

        // Assert
        Assert.Equal([new TableLocation("a.md", 4), new TableLocation("b.md", 30)], bad.InconsistentTables);
        Assert.Empty(good.InconsistentTables);
    }
}
