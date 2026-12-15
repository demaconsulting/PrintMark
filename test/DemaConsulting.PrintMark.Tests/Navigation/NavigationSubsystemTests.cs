using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Navigation;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Subsystem tests of the Navigation subsystem: the AnchorSlug and LinkTargets units working together with the
///     parser, layout, and renderer, the way the compiler uses them. The tests of the lists, bookmarks, and page
///     numbers in the other test files of this folder are subsystem tests too and carry the same prefix.
/// </summary>
public class NavigationSubsystemTests
{
    /// <summary>
    ///     Parses sources given as name and text pairs, with link targets made from their names.
    /// </summary>
    private static ParseResult Parse(string? baseUrl, bool strict, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, baseUrl, string.Empty, strict));
    }

    /// <summary>
    ///     Finds the links of every paragraph of a parse result, in order.
    /// </summary>
    private static List<Link> LinksOf(ParseResult result) =>
        result.Document.Blocks.OfType<Paragraph>().SelectMany(paragraph => paragraph.Content).OfType<Link>().ToList();

    /// <summary>
    ///     Proves that headings get GitHub anchors, repeated headings of one file are numbered, a custom identifier
    ///     replaces the slug, and the same title in another file is not numbered.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_Headings_GetGitHubAnchorsWithNumberedRepeatsAndCustomIds()
    {
        // Act
        var result = Parse(
            null,
            false,
            ("a.md", "# Hello, World!\n\n## Intro\n\n## Intro\n\n## Getting Started {#start}\n\nSee [go](#getting-started).\n"),
            ("b.md", "# Intro\n"));

        // Assert
        var headings = result.Document.Blocks.OfType<Heading>().ToList();
        Assert.Equal(["hello-world", "intro", "intro-1", "start", "intro"], headings.Select(heading => heading.Anchor));
        Assert.Equal(["s1#hello-world", "s1#intro", "s1#intro-1", "s1#start", "s2#intro"], headings.Select(heading => heading.Destination));
        Assert.Equal("s1#start", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that links between the files of a document, written relative to the linking file, go to the heading
    ///     that the anchor names, to the first heading of a file without an anchor, and to a heading of the same file.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_LinksBetweenFiles_ResolveToHeadingDestinations()
    {
        // Act
        var result = Parse(
            null,
            false,
            ("docs/guide/a.md", "# Top\n\nSee [one](../design/b.md#second-part), [two](../design/b.md), and [three](#top).\n"),
            ("docs/design/b.md", "# First\n\n## Second part\n"));

        // Assert
        Assert.Equal(["s2#second-part", "s2#first", "s1#top"], LinksOf(result).Select(link => link.Destination));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a link to a file that is not part of the document becomes an absolute address under the base
    ///     address when there is one, and is reported and written as text when there is none.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_FileOutsideDocument_BecomesAddressOrWarning()
    {
        // Arrange
        var file = ("docs/a.md", "[x](../src/code.cs#L10)");

        // Act
        var withBase = Parse("https://example.com/repo/", false, file);
        var withoutBase = Parse(null, false, file);

        // Assert
        var link = Assert.Single(LinksOf(withBase));
        Assert.Equal("https://example.com/repo/src/code.cs#L10", link.Uri);
        Assert.Null(link.Destination);
        Assert.Empty(withBase.Diagnostics);
        Assert.Empty(LinksOf(withoutBase));
        var diagnostic = Assert.Single(withoutBase.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, diagnostic.Code);
        Assert.Contains("link-base-url", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link whose anchor or file has no heading is reported with the code PM0028 as a warning, and as
    ///     an error in strict mode.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_MissingTarget_WarnsAndStrictModeReportsError()
    {
        // Arrange
        var files = new[] { ("a.md", "# Intro\n\n[x](b.md#nope) [y](#nope) [z](c.md)"), ("b.md", "# B\n"), ("c.md", "Just text.\n") };

        // Act
        var lenient = Parse(null, false, files);
        var strict = Parse(null, true, files);

        // Assert
        Assert.Empty(LinksOf(lenient));
        Assert.Equal(3, lenient.Diagnostics.Count);
        Assert.All(lenient.Diagnostics, d =>
        {
            Assert.Equal(DiagnosticCodes.LinkTargetNotFound, d.Code);
            Assert.Equal("PM0028", d.Code);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
        });
        Assert.Equal(3, strict.Diagnostics.Count);
        Assert.All(strict.Diagnostics, d =>
        {
            Assert.Equal(DiagnosticCodes.LinkTargetNotFound, d.Code);
            Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        });
    }

    /// <summary>
    ///     End to end: a project with a table of contents, a list of figures, and a list of tables compiles to a PDF
    ///     whose lists name the numbered captions of figures and tables, with working links to the named destinations
    ///     of the captions and headings, and a code listing is numbered in its own series.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Compile_ListsAndCaptions_AreNumberedAndLinked()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("pic.png", TestImages.Png(40, 20));
        folder.WriteText(
            "a.md",
            "# Intro\n\nSee [the appendix](b.md#appendix).\n\n![Logo](pic.png)\n\nTable: One\n\n| a |\n|---|\n| 1 |\n\n"
            + "Table: Two\n\n| b |\n|---|\n| 2 |\n\n```{.cs caption=\"Demo\"}\nvar a = 1;\n```\n");
        folder.WriteText("b.md", "# Appendix\n\ntext\n");
        folder.WriteText(
            "printmark.yaml",
            "printmark: 1\ntoc: {depth: 1}\nparts:\n  - {id: toc, kind: toc}\n  - {id: lof, kind: list-of-figures}\n  - {id: lot, kind: list-of-tables}\n  - {id: body, files: [a.md, b.md]}\n");

        // Act
        var project = PrintMarkProject.Load(folder.Scope, "printmark.yaml");
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        var front = pdf.FoldedText(0);
        Assert.Contains("List of Figures", front, StringComparison.Ordinal);
        Assert.Contains("Figure 1: Logo", front, StringComparison.Ordinal);
        Assert.Contains("List of Tables", front, StringComparison.Ordinal);
        Assert.Contains("Table 1: One", front, StringComparison.Ordinal);
        Assert.Contains("Table 2: Two", front, StringComparison.Ordinal);
        Assert.DoesNotContain("Listing 1", front, StringComparison.Ordinal);
        Assert.Contains("Listing 1: Demo", pdf.FoldedAllText, StringComparison.Ordinal);

        // One link for each heading, figure, and table of the lists, each going to a resolved destination on a content page
        var links = pdf.Links(0);
        Assert.Equal(5, links.Count);
        Assert.All(links, link =>
        {
            var destination = Assert.IsType<PdfGoToAction>(link.Action).Destination;
            Assert.True(destination!.IsResolved);
            Assert.True(destination.PageIndex > 0);
        });
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
