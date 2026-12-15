using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Navigation;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests of the navigation in the PDF file, read back with the PDF library: the outline (bookmarks), the named
///     destinations, and the links that jump inside the document.
/// </summary>
public class NavigationRenderingTests
{
    private static string Filler(int paragraphs) =>
        string.Join("\n\n", Enumerable.Range(0, paragraphs).Select(i => LayoutTestSupport.Words(60 + i)));

    private static (byte[] Bytes, CompileResult Result) Compile(bool numbered, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        var compiler = new PrintMarkCompiler(new CompileOptions { NumberHeadings = numbered });
        var bytes = compiler.Compile(sources, out var result);
        return (bytes, result);
    }

    /// <summary>
    ///     Proves that the outline lists the headings of all files with number and text, the nesting by depth, only the
    ///     top level open, and each item leading to the page of its heading.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Compile_Headings_WriteOutlineWithNumbersAndPages()
    {
        // Arrange: the second file starts after a long first file, so its heading is on a later page
        var (bytes, result) = Compile(
            true,
            ("a.md", "# Intro\n\n" + Filler(2) + "\n\n## Details\n\ntext\n"),
            ("b.md", Filler(40) + "\n\n# Appendix\n\ntext\n"));

        // Act
        using var pdf = PdfReadback.Open(bytes);
        var items = pdf.Document.Outline.Descendants().ToList();

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(["1 Intro", "1.1 Details", "2 Appendix"], items.Select(item => item.Title));
        Assert.Equal([0, 1, 0], items.Select(item => item.Level));
        // Only an item with children can be shown open, which a reader sees as a positive count
        Assert.Equal([true, false, false], items.Select(item => item.IsOpen));
        Assert.Equal(0, items[0].PageIndex);
        Assert.True(items[2].PageIndex > 0);
        Assert.All(items, item => Assert.True(item.Destination?.IsResolved));
        Assert.Contains("Appendix", pdf.Text(items[2].PageIndex!.Value), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link to a heading of another file becomes an internal link annotation that goes to the page of
    ///     that heading through its named destination, and that the document stays accessible.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Compile_CrossFileLink_GoesToNamedDestinationOnTheRightPage()
    {
        // Arrange
        var (bytes, result) = Compile(
            false,
            ("a.md", "# Start\n\nSee [the appendix](b.md#appendix) and [back](#start).\n\n" + Filler(3)),
            ("b.md", Filler(40) + "\n\n# Appendix\n\ntext\n"));

        // Act
        using var pdf = PdfReadback.Open(bytes);
        var links = pdf.Links(0);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, links.Count);
        var forward = Assert.IsType<PdfGoToAction>(links[0].Action);
        var target = Assert.IsType<PdfDestination>(forward.Destination);
        Assert.Equal("s2#appendix", target.Name);
        Assert.True(target.IsResolved);
        Assert.True(target.PageIndex > 0);
        Assert.Contains("Appendix", pdf.Text(target.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        var back = Assert.IsType<PdfGoToAction>(links[1].Action);
        Assert.Equal(0, back.Destination?.PageIndex);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains(pdf.Elements, element => element.Type == "Link" && element.Text.Contains("the appendix", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that two compilations of the same input give the same bytes with navigation in the file.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Compile_Navigation_IsDeterministic()
    {
        // Arrange
        (string, string)[] files = [("a.md", "# One\n\n[two](b.md#two)\n"), ("b.md", "# Two\n\n[one](a.md)\n")];

        // Act and assert
        Assert.Equal(Compile(true, files).Bytes, Compile(true, files).Bytes);

        // The names of the files are not written into the destinations, so the same content in other files gives the same bytes
        Assert.Equal(
            Compile(true, files).Bytes,
            Compile(true, ("x.md", "# One\n\n[two](y.md#two)\n"), ("y.md", "# Two\n\n[one](x.md)\n")).Bytes);
    }

    /// <summary>
    ///     Proves that a theme that turns the bookmarks off gives a file without an outline, whose links still work.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Render_BookmarksDisabled_WritesNoOutline()
    {
        // Arrange
        var theme = LayoutTestSupport.DefaultTheme();
        theme = theme with { Navigation = theme.Navigation with { Bookmarks = theme.Navigation.Bookmarks with { Enabled = false } } };
        var link = new Link(string.Empty, [new TextRun("x")]) { Destination = "s1#one" };
        var layout = Paginator.Paginate(
            LayoutTestSupport.Doc(
                new Heading(1, [new TextRun("One")], "one", LayoutTestSupport.Source, 1) { Anchor = "one", Destination = "s1#one" },
                LayoutTestSupport.ParaOf(link)),
            theme,
            FontLibrary.Default,
            "Test");

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out _);

        // Assert
        Assert.Empty(pdf.Document.Outline);
        Assert.IsType<PdfGoToAction>(Assert.Single(pdf.Links(0)).Action);
    }

    /// <summary>
    ///     Proves that a link to a destination that no page defines is reported and written as text.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_UnknownDestination_ReportsAndWritesNoLink()
    {
        // Arrange
        var node = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, node, dest: "nowhere");
        var run = RenderingTestSupport.Run("lost", 72, link);
        var line = RenderingTestSupport.Line(link, 100, 0, run);
        var layout = RenderingTestSupport.Layout([line, RenderingTestSupport.Area(line, link, run, run)]);

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out var rendered);

        // Assert
        Assert.Empty(pdf.Links(0));
        Assert.Contains(rendered.Diagnostics, d => d.Code == DiagnosticCodes.LinkNotWritten);
    }

    /// <summary>
    ///     Proves that a custom heading identifier names the destination of the heading.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Compile_CustomIdentifier_NamesTheDestination()
    {
        // Arrange
        var (bytes, _) = Compile(false, ("a.md", "# Getting Started {#start}\n\n[go](#getting-started) [id](#start)\n"));

        // Act
        using var pdf = PdfReadback.Open(bytes);

        // Assert: both spellings reach the destination named by the identifier
        Assert.Equal(["s1#start", "s1#start"], pdf.Links(0).Select(link => ((PdfGoToAction)link.Action!).Destination?.Name));
        Assert.Equal("Getting Started", Assert.Single(pdf.Document.Outline).Title);
        Assert.Equal("s1#start", AnchorTable.DestinationName("s1", "start"));
    }
}
