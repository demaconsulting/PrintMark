using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the accessibility pass of the Compiler unit when a finding is about a table (issue 77): the checker
///     of the PDF library gives no page and no object for such a finding, so the compiler names the source file and line of
///     the table from the list of tables whose rows differ in the file, by order, and leaves the finding without a place
///     when that list cannot be matched to the findings.
/// </summary>
public class PrintMarkCompilerAccessibilityTests
{
    /// <summary>
    ///     Renders a hand-built layout with a number of tables, each of two rows with a different number of cells (so that
    ///     the checker finds one problem in each), and returns the file with the audit of the renderer.
    /// </summary>
    /// <param name="places">The source file and line of each table.</param>
    /// <returns>The rendering result.</returns>
    private static RenderedPdf RenderBadTables(params (string Source, int Line)[] places)
    {
        _ = RenderingTestSupport.Render(RenderingTestSupport.UnequalRowTables(places), out var rendered);
        return rendered;
    }
    /// <summary>
    ///     Gets the findings about table rows.
    /// </summary>
    /// <param name="findings">All findings.</param>
    /// <returns>The findings whose message is about the rows of a table.</returns>
    private static List<Diagnostic> TableFindings(IEnumerable<Diagnostic> findings) =>
        [.. findings.Where(finding => finding.Message.Contains("table row spans", StringComparison.Ordinal))];

    /// <summary>
    ///     Proves that a finding about a table names the source file and line of the table, with the message unchanged, when the
    ///     renderer flagged the table.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CheckAccessibility_TableFinding_NamesSourceAndLineOfTheTable()
    {
        // Arrange: one table whose rows differ, written in docs.md at line 14
        var rendered = RenderBadTables(("docs.md", 14));

        // Act
        var findings = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes, rendered.InconsistentTables));

        // Assert: PM0011 with the place, and the text of the checker as before
        var finding = Assert.Single(findings);
        Assert.Equal(DiagnosticCodes.AccessibilityFinding, finding.Code);
        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Equal("docs.md", finding.Source);
        Assert.Equal(14, finding.Line);
        Assert.StartsWith("Accessibility check: A table row spans 3 column(s) but an earlier row spans 2;", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that findings about several tables take the places of the flagged tables one for one, in the order of the file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CheckAccessibility_SeveralTableFindings_TakePlacesInOrder()
    {
        // Arrange: two tables in two files
        var rendered = RenderBadTables(("a.md", 4), ("b.md", 30));

        // Act
        var findings = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes, rendered.InconsistentTables));

        // Assert
        Assert.Equal(2, findings.Count);
        Assert.Equal([("a.md", 4), ("b.md", 30)], findings.Select(finding => (finding.Source!, finding.Line!.Value)));
    }

    /// <summary>
    ///     Proves that findings stay without a place when no table list is given or when the number of flagged tables does not
    ///     match the number of findings (more than one), rather than naming a table that may be the wrong one; and that a single
    ///     flagged table is the place of every table finding.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CheckAccessibility_TableListThatDoesNotMatch_LeavesFindingsUnlocated()
    {
        // Arrange: two bad tables in the file
        var rendered = RenderBadTables(("a.md", 4), ("b.md", 30));
        var three = new[] { new TableLocation("a.md", 4), new TableLocation("b.md", 30), new TableLocation("c.md", 50) };
        var one = new[] { new TableLocation("only.md", 7) };

        // Act
        var none = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes));
        var empty = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes, []));
        var mismatch = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes, three));
        var single = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes, one));

        // Assert
        Assert.All(new[] { none, empty, mismatch }, findings =>
        {
            Assert.Equal(2, findings.Count);
            Assert.All(findings, finding => Assert.Null(finding.Source));
            Assert.All(findings, finding => Assert.Null(finding.Line));
        });
        Assert.Equal(2, single.Count);
        Assert.All(single, finding => Assert.Equal(("only.md", 7), (finding.Source, finding.Line)));
    }

    /// <summary>
    ///     Proves that a table without a known source (an empty name or no line) is not named, and that findings about the
    ///     document as a whole never get a place from the table list.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CheckAccessibility_UnknownTableSourceAndDocumentFindings_StayUnlocated()
    {
        // Arrange: a bad table with no source, and a plain PDF file with no tags, title, or language
        var rendered = RenderBadTables((string.Empty, 0));
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        var plain = document.ToArray();
        var places = new[] { new TableLocation("docs.md", 3) };

        // Act
        var unnamed = TableFindings(PrintMarkCompiler.CheckAccessibility(rendered.Bytes, rendered.InconsistentTables));
        var wholeDocument = PrintMarkCompiler.CheckAccessibility(plain, places);

        // Assert
        Assert.Single(unnamed);
        Assert.Null(unnamed[0].Source);
        Assert.Null(unnamed[0].Line);
        Assert.NotEmpty(wholeDocument);
        Assert.All(wholeDocument, finding => Assert.Null(finding.Source));
    }
}
