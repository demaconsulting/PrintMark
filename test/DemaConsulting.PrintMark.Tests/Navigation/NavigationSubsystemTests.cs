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
    private static ParseResult Parse(string? baseUrl, bool strict, params (string Name, string Text)[] files) =>
        ParseUnder(baseUrl, string.Empty, strict, files);

    /// <summary>
    ///     Parses sources given as name and text pairs, with link targets made from their names and a root folder that
    ///     paths under a base address are relative to.
    /// </summary>
    private static ParseResult ParseUnder(string? baseUrl, string rootFolder, bool strict, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, baseUrl, rootFolder, strict));
    }

    /// <summary>
    ///     Gets the plain text of every paragraph of a parse result, in order.
    /// </summary>
    private static List<string> ParagraphTexts(ParseResult result) =>
        [.. result.Document.Blocks.OfType<Paragraph>().Select(paragraph => InlineText.ToPlainText(paragraph.Content))];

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
    ///     Proves that a link to an anchor of a file in another folder that is written with dot segments, from a file in
    ///     a nested folder, goes to the heading of that file.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_RelativePathWithDotSegments_ResolvesAgainstTheLinkingFile()
    {
        // Act
        var result = Parse(
            null,
            false,
            ("docs/a/one.md", "# One\n\n[x](./sub/../../b/two.md#deep) and [y](../b/./two.md)\n"),
            ("docs/b/two.md", "# Two\n\n## Deep\n"));

        // Assert
        Assert.Equal(["s2#deep", "s2#two"], LinksOf(result).Select(link => link.Destination));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a link to a file without an anchor goes to the first heading of that file, also when that
    ///     file's first heading is not at the top, and that a file without headings gives a report.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_LinkToFileWithoutAnchor_GoesToTheFirstHeadingOfThatFile()
    {
        // Act
        var result = Parse(
            null,
            false,
            ("a.md", "# A\n\n[b](b.md) and [c](c.md)\n"),
            ("b.md", "Intro text first.\n\n## Real start\n\n## Later\n"),
            ("c.md", "No headings.\n"));

        // Assert: the link to b goes to its first heading; the link to c has no target, is reported, and keeps its text
        Assert.Equal(["s2#real-start"], LinksOf(result).Select(link => link.Destination));
        var report = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, report.Code);
        Assert.Contains("b and c", ParagraphTexts(result)[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link to a file that is not part of the document, when there is no base address, is reported and
    ///     the text of the link is kept as plain text.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_FileOutsideDocumentWithoutBase_ReportsAndKeepsTheLinkText()
    {
        // Act
        var result = Parse(null, false, ("docs/a.md", "# A\n\nSee [the code](../src/code.cs) now.\n"));

        // Assert
        Assert.Empty(LinksOf(result));
        var report = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, report.Code);
        Assert.Contains("See the code now.", ParagraphTexts(result)[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link to a file outside the root folder of the document gets an address that steps up from the
    ///     base address, like a link to a file inside the root folder gets one under it, and that nothing is reported.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_FileOutsideRootFolder_ResolvesAgainstBase()
    {
        // Arrange: the document lives in docs; src/inside.cs is under the root folder src, and ../other/x.cs is not
        var text = "# A\n\n[in](../src/inside.cs) and [out](../other/x.cs)\n";

        // Act
        var result = ParseUnder("https://example.com/repo", "src", false, ("docs/a.md", text));

        // Assert: both links have an address, the one outside the root folder steps up from the base folder repo
        Assert.Equal(["https://example.com/repo/inside.cs", "https://example.com/other/x.cs"], LinksOf(result).Select(link => link.Uri));
        Assert.Empty(result.Diagnostics);
        Assert.Contains("in and out", ParagraphTexts(result)[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the report of a target that has no address names the base address as the remedy only when none
    ///     is set: the project folder itself has no address under a base address that is set.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_TargetWithoutAddress_WithBaseUrl_DoesNotAskToSetIt()
    {
        // Arrange: ../docs is the root folder itself
        var text = "# A\n\n[folder](../docs)\n";

        // Act
        var withBase = ParseUnder("https://example.com/repo/", "docs", false, ("docs/a.md", text));
        var withoutBase = ParseUnder(null, "docs", false, ("docs/a.md", text));

        // Assert
        var based = Assert.Single(withBase.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, based.Code);
        Assert.DoesNotContain("link-base-url", based.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("set", based.Message, StringComparison.Ordinal);
        Assert.Empty(LinksOf(withBase));
        var unset = Assert.Single(withoutBase.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, unset.Code);
        Assert.Contains("link-base-url", unset.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link whose anchor or file heading is missing keeps its original text, both in lenient and in
    ///     strict mode, so that the sentence still reads.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_MissingTarget_KeepsTheOriginalLinkText()
    {
        // Arrange
        var files = new[] { ("a.md", "# Intro\n\nGo to [the anchor](b.md#nope), [here](#nope), and [the file](c.md) now.\n"), ("b.md", "# B\n"), ("c.md", "Just text.\n") };

        // Act
        var lenient = Parse(null, false, files);
        var strict = Parse(null, true, files);

        // Assert
        Assert.Equal("Go to the anchor, here, and the file now.", ParagraphTexts(lenient)[0]);
        Assert.Equal("Go to the anchor, here, and the file now.", ParagraphTexts(strict)[0]);
        Assert.Equal(3, lenient.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.Equal(3, strict.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>
    ///     Proves that the destination names of headings are unique in the document and do not depend on the names of
    ///     the files: the same content under other file names gives the same destination names.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Parse_DestinationNames_AreUniqueAndIndependentOfFileNames()
    {
        // Arrange: two files with the same headings, and the same content under other names
        const string text = "# Intro\n\n## Intro\n\n# Intro\n";

        // Act
        var first = Parse(null, false, ("one.md", text), ("two.md", text));
        var renamed = Parse(null, false, ("alpha/x.md", text), ("beta/y.md", text));
        var names = first.Document.Blocks.OfType<Heading>().Select(heading => heading.Destination).ToList();

        // Assert
        Assert.Equal(6, names.Count);
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(names, renamed.Document.Blocks.OfType<Heading>().Select(heading => heading.Destination));
        Assert.DoesNotContain(names, name => name!.Contains(".md", StringComparison.Ordinal));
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
        var project = PrintMarkProject.Load(folder.Scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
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

    /// <summary>
    ///     End to end: a theme file that states a drawn connector, a tight leader, and a number gap of 0 shapes the contents of
    ///     a compiled project: a hairline stem and tick before each second level entry (and no glyph), the dots of the leader
    ///     one dot advance apart, and each title one space after the widest number of its level; and the entries stay links.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Compile_TocConnectorLeaderAndNumberGap_FromThemeFile_ShapeTheContents()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# Alpha Grove\n\nText.\n\n## Beta Row\n\nText.\n\n## Gamma Row\n\nText.\n");
        folder.WriteText(
            "t.theme.yaml",
            "printmark-theme: 1\nheading-numbers: {enabled: true}\nnavigation:\n  toc:\n    depth: 2\n    leader: {glyph: \".\", spacing: 0}\n    connector: {style: line, width: 1pt, length: 8pt}\n    number-gap: 0\n");
        folder.WriteText("printmark.yaml", "printmark: 1\ntheme: [t.theme.yaml]\nparts:\n  - {id: toc, kind: toc}\n  - {id: body, files: [a.md], start: next}\n");

        // Act
        var project = PrintMarkProject.Load(folder.Scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.DoesNotContain('└', pdf.Text(0));

        // One tick (8 points long, 1 point thick) and one stem before each of the two second level entries, at the indent of 14
        var ticks = pdf.Rectangles(0).Where(r => Math.Abs(r.Width - 8) < 0.01 && Math.Abs(r.Height - 1) < 0.01).ToList();
        var stems = pdf.Rectangles(0).Where(r => Math.Abs(r.Width - 1) < 0.01 && r.Height > 1.5).ToList();
        Assert.Equal(2, ticks.Count);
        Assert.Equal(2, stems.Count);
        Assert.All(ticks.Concat(stems), r => Assert.Equal(72 + 14, r.Left, 0.01));

        // The titles start one space after their numbers (1.1 and 1.2 after 8 points of corner; 1 at the margin)
        var letters = pdf.Letters(0);
        var starts = new List<int>();
        var text = new System.Text.StringBuilder();
        foreach (var letter in letters)
        {
            starts.Add(text.Length);
            text.Append(letter.Text ?? string.Empty);
        }

        PdfLetter First(string needle) => letters[starts.FindLastIndex(start => start <= text.ToString().IndexOf(needle, StringComparison.Ordinal))];
        var font = DemaConsulting.PrintMark.Layout.FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var size = First("Beta Row").FontSize;
        Assert.Equal(72 + 14 + 8, First("1.1").Origin.X, 0.05);
        Assert.Equal(72 + 14 + 8 + font.Measure("1.1", size) + font.Measure(" ", size), First("Beta Row").Origin.X, 0.05);

        // The dots of the leader (right of the longest title) are one advance apart
        var dots = letters.Where(letter => letter.Text == "." && letter.Origin.X > 250 && Math.Abs(letter.Origin.Y - First("Gamma Row").Origin.Y) < 1).OrderBy(letter => letter.Origin.X).ToList();
        Assert.True(dots.Count > 20);
        Assert.All(dots.Zip(dots.Skip(1)), pair => Assert.Equal(font.Measure(".", size), pair.Second.Origin.X - pair.First.Origin.X, 0.02));
        Assert.Equal(3, pdf.Links(0).Count);
    }
}
