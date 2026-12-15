using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the PrintMarkLibrary features that arrived with projects, themes, and navigation. Like the
///     tests of <see cref="PrintMarkLibraryTests"/> they use only the public API (a project that is written to a scratch
///     folder, or Markdown text) and read the resulting PDF file back with the PDF library, without knowing the stages.
/// </summary>
public class PrintMarkLibraryFeatureTests
{
    /// <summary>
    ///     Writes a text file below a scratch folder, creating its folders.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path relative to the folder.</param>
    /// <param name="text">The content.</param>
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, out CompileResult result) =>
        Compile([new MarkdownSource("doc.md", markdown)], new CompileOptions(), out result);

    /// <summary>
    ///     Compiles sources with options and opens the result.
    /// </summary>
    /// <param name="sources">The sources.</param>
    /// <param name="options">The options.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(IReadOnlyList<MarkdownSource> sources, CompileOptions options, out CompileResult result) =>
        PdfReadback.Open(new PrintMarkCompiler(options).Compile(sources, out result));

    /// <summary>
    ///     Compiles a project of a scratch folder and opens the result.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="project">The path of the project file.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback CompileProject(ScratchDirectory scratch, string project, out CompileResult result, CompileOptions? options = null)
    {
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, project);
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler(options).Compile(loaded, out result));
    }

    /// <summary>
    ///     Proves that a project compiles to one document with the parts in the order that the project lists them, the
    ///     metadata and the output name of the project, and a mistake in the project reported with file and line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ProjectFile_PartsMetadataAndOutput_CompileInOrder()
    {
        // Arrange: contents, a body that lists a file and a pattern, and a generated revision history
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "book/printmark.yaml", """
            printmark: 1
            output: "out/{title}.pdf"
            metadata:
              title: Handbook
              revisions:
                - {version: "1.0", date: 2026-01-02, description: First release., author: Ann}
            parts:
              - {id: contents, kind: toc, title: Contents, start: next}
              - {id: body, start: next, files: [intro.md, "chapters/*.md"]}
              - {id: rev, kind: revisions}
            """);
        Write(scratch, "book/intro.md", "# Intro\n\nIntro text.\n");
        Write(scratch, "book/chapters/b.md", "# Bee\n\nSecond chapter.\n");
        Write(scratch, "book/chapters/a.md", "# Ay\n\nFirst chapter.\n");
        Write(scratch, "bad/printmark.yaml", "printmark: 1\nfiles: [a.md]\nbogus: 1\n");
        Write(scratch, "bad/a.md", "text\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "book/printmark.yaml");
        var result = new PrintMarkCompiler().Compile(project, scope);
        var bad = PrintMarkProject.Load(scope, "bad/printmark.yaml");

        // Assert: the file is named from the metadata, the parts follow each other, and the metadata is in the file
        Assert.False(project.HasErrors);
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "book", "out", "Handbook.pdf")));
        Assert.Equal("Handbook", pdf.Document.Info.Title);
        var text = pdf.FoldedAllText;
        var order = new[] { "Intro text.", "First chapter.", "Second chapter.", "First release." }
            .Select(part => text.IndexOf(part, StringComparison.Ordinal)).ToList();
        Assert.All(order, index => Assert.True(index >= 0));
        Assert.Equal(order.OrderBy(index => index), order);
        Assert.StartsWith("Contents", text, StringComparison.Ordinal);

        // A mistake in the project is a diagnostic with the file and the line of the key
        var unknown = Assert.Single(bad.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal(3, unknown.Line);
        Assert.EndsWith("bad/printmark.yaml", unknown.Source?.Replace('\\', '/'), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a Pandoc defaults file and its title file import as a project: the inputs, the metadata, and the
    ///     numbering of sections arrive, and the keys that have no meaning here are reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocImport_DefinitionAndTitle_CompileWithMetadata()
    {
        // Arrange: the layout of the documentation sets of this repository (paths relative to the working folder)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide/definition.yaml", "input-files:\n  - docs/guide/title.txt\n  - docs/guide/intro.md\ntemplate: template.html\ntable-of-contents: true\nnumber-sections: true\n");
        Write(scratch, "docs/guide/title.txt", "---\ntitle: Guide\nauthor: DEMA Consulting\nlang: en-US\n---\n");
        Write(scratch, "docs/guide/intro.md", "# Intro\n\nHello.\n");

        // Act
        using var pdf = CompileProject(scratch, "docs/guide/definition.yaml", out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Code == "PM0014");
        Assert.Equal("Guide", pdf.Document.Info.Title);
        Assert.Equal("DEMA Consulting", pdf.Document.Info.Author);
        Assert.Equal("en-US", pdf.Document.Language);
        Assert.Contains("1 Intro", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the order of precedence of the metadata: a value of the caller wins over the project, the project wins over
    ///     the front matter of a Markdown file, and the resolved title is printed in the header and written to the file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MetadataLayers_FrontMatterProjectAndOptions_WinInThatOrder()
    {
        // Arrange: the same keys at all three levels, and one key at the lowest level only
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: From Project, author: Project Author}\n");
        Write(scratch, "a.md", "---\ntitle: From Front Matter\nauthor: Front Author\nsubject: Front Subject\n---\n# Heading\n\nText.\n");

        // Act
        using var withoutOptions = CompileProject(scratch, "printmark.yaml", out _);
        using var withOptions = CompileProject(scratch, "printmark.yaml", out _, new CompileOptions { Title = "From Options" });

        // Assert
        Assert.Equal("From Project", withoutOptions.Document.Info.Title);
        Assert.Equal("Project Author", withoutOptions.Document.Info.Author);
        Assert.Equal("From Options", withOptions.Document.Info.Title);
        Assert.Equal("Project Author", withOptions.Document.Info.Author);
        Assert.Contains("From Options", withOptions.FoldedText(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Front Matter", withOptions.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a pipe table is laid out with the cells of its header and body in the tagged structure, that a long
    ///     table continues over pages with its header repeated as page decoration, and that the file stays accessible.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_PipeTable_IsTaggedWithHeaderAndDataCells()
    {
        // Arrange: a table of 150 rows, so that it needs several pages
        var rows = string.Join('\n', Enumerable.Range(1, 150).Select(i => $"| row{i} | {i} |"));
        var markdown = "Table: The numbers\n\n| Name | Value |\n|:-----|------:|\n" + rows + "\n";

        // Act
        using var pdf = Compile(markdown, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.True(pdf.PageCount > 1);
        Assert.Contains(pdf.Elements, e => e.Type == "Table");
        Assert.Equal(["Name", "Value"], pdf.Elements.Where(e => e.Type == "TH").Select(e => e.Text));
        Assert.Equal(150, pdf.Elements.Count(e => e.Type == "TD" && e.Text.StartsWith("row", StringComparison.Ordinal)));
        Assert.Contains("NameValue", pdf.FoldedText(1).Replace(" ", string.Empty), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a raster picture next to the Markdown file becomes a figure with its caption and alternative text,
    ///     and that a missing picture is reported and replaced by text without stopping the document.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Images_PngFigure_IsTaggedWithAlternativeTextAndCaption()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide.md", "# Guide\n\n![A red square](pic.png \"The red square\")\n\n![A missing picture](gone.png)\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "pic.png"), TestImages.Png(40, 40));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], new CompileOptions { ImageScope = scope }, out var result);

        // Assert: one figure with its caption, the missing picture reported as text
        Assert.True(result.Success);
        Assert.Single(pdf.Elements, e => e.Type == "Figure");
        Assert.Contains("Figure 1: A red square", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("A missing picture", pdf.FoldedAllText, StringComparison.Ordinal);
        var problem = Assert.Single(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning);
        Assert.Equal(("docs/guide.md", 5), (problem.Source?.Replace('\\', '/'), problem.Line));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a Mermaid diagram written in a code fence is drawn as a figure with its caption.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Diagrams_MermaidFence_IsDrawnAsFigureWithCaption()
    {
        // Arrange
        const string Markdown = "# Flow\n\n```mermaid {caption=\"The flow\"}\ngraph LR\n  A[Parse] --> B[Layout] --> C[Render]\n```\n";

        // Act
        using var pdf = Compile(Markdown, out var result);

        // Assert: drawn (a figure, not the source as code) and captioned
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Single(pdf.Elements, e => e.Type == "Figure");
        Assert.Contains("The flow", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("graph LR", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that captions are numbered in order, separately for figures and tables, and that the lists of figures and
    ///     tables of a project name them with their numbers.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FigureTableNumbering_Captions_AreNumberedAndListed()
    {
        // Arrange: two diagrams and one table, and a list of each
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: lof, kind: list-of-figures, title: Figures}
              - {id: lot, kind: list-of-tables, title: Tables, start: next}
              - {id: body, files: [a.md], start: next}
            """);
        Write(scratch, "a.md", "# Doc\n\n```mermaid {caption=\"First flow\"}\ngraph LR\n  A --> B\n```\n\n```mermaid {caption=\"Second flow\"}\ngraph LR\n  B --> C\n```\n\nTable: Sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n");

        // Act
        using var pdf = CompileProject(scratch, "printmark.yaml", out var result);

        // Assert: the lists come before the body, and each caption has its number, counted per kind
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var text = pdf.FoldedAllText;
        foreach (var expected in new[] { "Figure 1", "First flow", "Figure 2", "Second flow", "Table 1", "Sizes" })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        Assert.True(text.IndexOf("Figure 1", StringComparison.Ordinal) < text.IndexOf("Figure 2", StringComparison.Ordinal));
        Assert.Equal(2, new System.Text.RegularExpressions.Regex("First flow", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Matches(text).Count);
    }

    /// <summary>
    ///     Proves that a code fence with attributes reaches the file: the line numbers, the caption, and the colors of the
    ///     tokens, and that the characters of the code are not changed by the highlighting.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeHighlighting_FenceOptions_ReachThePdfWithoutChangingTheCode()
    {
        // Arrange
        const string Markdown = "```{.cs line-numbers first-line=10 caption=\"A listing\"}\nvar total = 1 + 2; // sum\nreturn \"done\";\n```\n";

        // Act
        using var pdf = Compile([new MarkdownSource("doc.md", Markdown)], new CompileOptions { CompressStreams = false }, out var result);

        // Assert: the caption and the numbers 10 and 11 are on the page, the code is unchanged, and the listing has colors
        Assert.True(result.Success);
        var text = pdf.FoldedText(0);
        Assert.Contains("A listing", text, StringComparison.Ordinal);
        Assert.Matches(@"10\s*var total = 1 \+ 2; // sum", text);
        Assert.Matches(@"11\s*return ""done"";", text);
        var colors = System.Text.RegularExpressions.Regex.Matches(pdf.Raw, @"[\d.]+ [\d.]+ [\d.]+ rg", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Value).Distinct().Count();
        Assert.True(colors >= 4, "keywords, strings, numbers, and comments are drawn in colors that differ from the code color");
    }

    /// <summary>
    ///     Proves that notes and warnings are boxes with a title and the text, and that the boxes do not hurt accessibility.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Admonitions_NoteAndWarning_AreBoxedWithTitles()
    {
        // Arrange
        const string Markdown = "::: note\nThe note text.\n:::\n\n::: warning\nThe warning text.\n:::\n";

        // Act
        using var pdf = Compile(Markdown, out var result);

        // Assert: both titles and texts, and one filled rectangle behind each box
        Assert.True(result.Success);
        var text = pdf.FoldedText(0);
        foreach (var expected in new[] { "Note", "The note text.", "Warning", "The warning text." })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        Assert.True(pdf.Rectangles(0).Count >= 2);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a contents part lists the headings with the page numbers of the finished document, as links to the
    ///     headings, and that the numbers are the ones of the pages that the headings are on.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableOfContents_TocPart_ListsHeadingsWithPageNumbersAsLinks()
    {
        // Arrange: three chapters of several pages each, after the contents on its own page
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n");
        var filler = string.Join("\n\n", Enumerable.Range(0, 30).Select(i => string.Join(' ', Enumerable.Repeat("filler", 60))));
        Write(scratch, "a.md", $"# Alpha\n\n{filler}\n\n# Beta\n\n{filler}\n\n# Gamma\n\n{filler}\n");

        // Act
        using var pdf = CompileProject(scratch, "printmark.yaml", out var result);

        // Assert: one entry per heading, a link for each, and the number printed in the contents is the page of the heading
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var contents = pdf.FoldedText(0);
        Assert.Contains("Alpha", contents, StringComparison.Ordinal);
        Assert.Contains("Beta", contents, StringComparison.Ordinal);
        Assert.Contains("Gamma", contents, StringComparison.Ordinal);
        Assert.Equal(3, pdf.Links(0).Count);
        var gamma = pdf.Document.Outline.Descendants().Single(item => item.Title == "Gamma");
        var gammaPage = gamma.PageIndex!.Value;
        Assert.Matches($@"Gamma\W*{gammaPage + 1}\b", contents);
    }

    /// <summary>
    ///     Proves that the headings are written as an outline with their pages and as named destinations, and that links of
    ///     the document go to those destinations.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Bookmarks_Headings_AreOutlineWithNamedDestinations()
    {
        // Arrange
        var filler = string.Join("\n\n", Enumerable.Range(0, 30).Select(i => string.Join(' ', Enumerable.Repeat("filler", 60))));
        var markdown = $"# Start\n\nGo to [the end](#the-end).\n\n{filler}\n\n## The End\n\ntext\n";

        // Act
        using var pdf = Compile(markdown, out var result);

        // Assert: the outline has both headings at the right levels and pages, and the link reaches the second one
        Assert.True(result.Success);
        var items = pdf.Document.Outline.Descendants().ToList();
        Assert.Equal(["Start", "The End"], items.Select(item => item.Title));
        Assert.Equal([0, 1], items.Select(item => item.Level));
        Assert.True(items[1].PageIndex > 0);
        var link = Assert.Single(pdf.Links(0));
        var action = Assert.IsType<PdfGoToAction>(link.Action);
        Assert.True(action.Destination?.IsResolved);
        Assert.Equal(items[1].PageIndex, action.Destination?.PageIndex);
    }

    /// <summary>
    ///     Proves that a link to a heading of another file becomes an internal link, that a link to a file outside the
    ///     document is an external link on the base address, and that strict mode turns a missing target into an error.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossFileLinks_FileAnchor_IsInternalLinkAndStrictModeReportsMissingTargets()
    {
        // Arrange: two files that link to each other, one link to a file outside the document, one link to nowhere
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nSee [the appendix](b.md#appendix), [the policy](policy/security.md), and [nowhere](b.md#no-such-heading).\n");
        Write(scratch, "b.md", "# Beta\n\n## Appendix\n\ntext\n");
        using var scope = Scope.Trusted(scratch.Path);
        MarkdownSource[] sources = [MarkdownSource.FromFile(scope, "a.md"), MarkdownSource.FromFile(scope, "b.md")];
        var options = new CompileOptions { ImageScope = scope, LinkBaseUrl = "https://example.com/repo/blob/main/" };

        // Act
        using var pdf = Compile(sources, options, out var result);
        var strictProject = PrintMarkProject.LoadFiles(scope, ["a.md", "b.md"], new ProjectOverrides { Strict = true });
        new PrintMarkCompiler(options).Compile(strictProject, out var strictResult);

        // Assert: one internal link to the heading, one external link on the base address, and the missing target warned
        var links = pdf.Links(0);
        Assert.Equal(2, links.Count);
        Assert.IsType<PdfGoToAction>(links[0].Action);
        Assert.Contains("https://example.com/repo/blob/main/policy/security.md", pdf.Raw, StringComparison.Ordinal);
        var missing = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
        Assert.Equal(DiagnosticSeverity.Warning, missing.Severity);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound).Severity);
        Assert.False(strictResult.Success);
    }
}
