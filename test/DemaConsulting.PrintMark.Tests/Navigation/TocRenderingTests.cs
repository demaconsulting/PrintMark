using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests of the table of contents in the PDF file, read back with the PDF library: the structure
///     (table of contents, entry, and link elements), the links, the page template, and a project compiled end to end.
/// </summary>
public class TocRenderingTests
{
    private static PdfReadback Render(PageLayout layout) => RenderingTestSupport.Render(layout, out _);

    /// <summary>
    ///     Proves that every entry is an entry element holding a Link inside the TOC element, and the file passes the
    ///     accessibility checker even when the table of contents is several pages long.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocRendering_Structure_IsTocItemLinkAndAccessible()
    {
        // Arrange: two pages of table of contents
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: 1), TocTestSupport.Body(TocTestSupport.Chapters(50))]);

        // Act
        using var pdf = Render(layout);
        var elements = pdf.Elements;

        // Assert
        Assert.Contains(elements, element => element.Type == "TOC");
        var items = elements.Where(element => element.Type == "TOCI").ToList();
        Assert.Equal(50, items.Count);
        Assert.Equal(50, elements.Count(element => element.Type == "Link"));
        for (var i = 0; i < elements.Count; i++)
        {
            if (elements[i].Type == "TOCI")
            {
                Assert.Equal("Link", elements[i + 1].Type);
                Assert.Equal(elements[i].Depth + 1, elements[i + 1].Depth);
            }
        }

        Assert.Contains(elements, element => element.Type == "H1" && element.Text == "Contents");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that each entry links to the named destination of its heading, with a click area over the whole line.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocRendering_Links_GoToHeadingsAndCoverTheWholeEntry()
    {
        // Arrange
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body("# Alpha\n\ntext\n\n## Beta\n\ntext\n")]);
        var destinations = layout.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Select(d => d.Name).ToList();

        // Act
        using var pdf = Render(layout);
        var links = pdf.Links(0);

        // Assert
        Assert.Equal(destinations, links.Select(link => Assert.IsType<PdfGoToAction>(link.Action).Destination?.Name));
        Assert.All(links, link => Assert.True(Assert.IsType<PdfGoToAction>(link.Action).Destination!.IsResolved));
        Assert.Equal([72, 86], links.Select(link => Math.Round(link.Rectangle.Left, 1)));
        Assert.All(links, link => Assert.Equal(TocTestSupport.RightEdge, link.Rectangle.Right, 0.5));
        Assert.Equal(["Alpha", "Beta"], links.Select(link => link.Contents!.Split(' ')[0]));
    }

    /// <summary>
    ///     Proves that the table of contents is not an entry of the outline and lists none of its own headings.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocRendering_Outline_HasNoTocEntry()
    {
        // Arrange
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body("# Alpha\n\ntext\n")]);

        // Act
        using var pdf = Render(layout);

        // Assert
        Assert.Equal(["Alpha"], pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal(1, pdf.Elements.Count(element => element.Type == "TOCI"));
    }

    /// <summary>
    ///     Proves that the table of contents has the toc page template (no furniture) and that a theme can give that
    ///     template a footer.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocRendering_Template_NoFurnitureByDefaultAndOverridable()
    {
        // Arrange
        var inherited = TableTestSupport.BindTheme("page-templates:\n  toc:\n    footer:\n      all: {center: \"Contents page {page}\"}\n", out var diagnostics);
        PartInput[] parts = [TocTestSupport.Generated(), TocTestSupport.Body("# Alpha\n\ntext\n")];

        // Act
        using var plain = Render(TocTestSupport.Lay(parts, TableTestSupport.BindTheme("name: plain\n", out _)));
        using var furnished = Render(TocTestSupport.Lay(parts, inherited));

        // Assert
        Assert.Empty(diagnostics);
        Assert.DoesNotContain("Contents page", plain.Text(0), StringComparison.Ordinal);
        Assert.Contains("Contents page 1", furnished.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that two renderings of the same layout give the same bytes.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocRendering_Render_IsDeterministic()
    {
        // Arrange
        PartInput[] parts = [TocTestSupport.Generated(), TocTestSupport.Body(TocTestSupport.Chapters(40, sections: true))];

        // Act
        using var first = Render(TocTestSupport.Lay(parts));
        using var second = Render(TocTestSupport.Lay(parts));

        // Assert
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     End to end: a native project with a table of contents and a list of tables compiles to a PDF whose first pages are
    ///     those lists, with working links, no warnings, and an accessible structure.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocRendering_Project_TocAndListOfTables_CompileEndToEnd()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# Intro\n\nSee [the appendix](b.md#appendix).\n\nTable: Results\n\n| a |\n|---|\n| 1 |\n");
        folder.WriteText("b.md", "# Appendix\n\n## Details\n\nText.\n");
        folder.WriteText(
            "printmark.yaml",
            "printmark: 1\nheading-numbers: {enabled: true}\ntoc: {depth: 2}\nparts:\n  - {id: toc, kind: toc}\n  - {id: lot, kind: list-of-tables}\n  - {id: body, files: [a.md, b.md]}\n");

        // Act
        var project = PrintMarkProject.Load(folder.Scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Contents", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("1 Intro", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains("2.1 Details", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains("List of Tables", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Table 1: Results", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Equal(4, pdf.Links(0).Count);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(["1 Intro", "2 Appendix", "2.1 Details"], pdf.Document.Outline.Descendants().Select(item => item.Title));
    }
}
