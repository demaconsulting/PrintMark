using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Help;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the PrintMarkLibrary features that arrived with projects, themes, and navigation. Like the
///     tests of <see cref="PrintMarkLibraryTests"/> they use only the public API (a project that is written to a scratch
///     folder, or Markdown text) and read the resulting PDF file back with the PDF library, without knowing the stages.
/// </summary>
public class PrintMarkLibraryFeatureTests
{
    /// <summary>
    ///     The date that the PDF/A and attachment scenarios give to the options.
    /// </summary>
    private static readonly DateTimeOffset GivenDate = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     The options that keep the streams of the file readable, so that a test can look at the drawing operators.
    /// </summary>
    private static CompileOptions Uncompressed => new() { CompressStreams = false };

    /// <summary>
    ///     Writes a project file to a scratch folder, compiles it, and opens the result.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="yaml">The text of the project file <c>printmark.yaml</c>.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="options">The options, or <see langword="null"/> for uncompressed streams.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Build(ScratchDirectory scratch, string yaml, out CompileResult result, CompileOptions? options = null)
    {
        Write(scratch, "printmark.yaml", yaml);
        return CompileProject(scratch, "printmark.yaml", out result, options ?? Uncompressed);
    }

    /// <summary>
    ///     Writes and compiles a project like <see cref="Build"/> but returns only the result, for a build that is expected to
    ///     fail and therefore has no PDF file to read back.
    /// </summary>
    /// <param name="scratch">The folder.</param>
    /// <param name="yaml">The text of the project.</param>
    /// <returns>The result of the compilation.</returns>
    private static CompileResult BuildResult(ScratchDirectory scratch, string yaml)
    {
        Write(scratch, "printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        _ = new PrintMarkCompiler(Uncompressed).Compile(loaded, out var result);
        return result;
    }

    /// <summary>
    ///     Finds the horizontal extent of a text on a page by looking for it in the glyphs of the page, in content order.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur once.</param>
    /// <returns>The left edge of its first glyph and the right edge of its last glyph.</returns>
    private static (double Left, double Right) Extent(PdfReadback pdf, int page, string text)
    {
        var letters = pdf.Letters(page);
        var all = new StringBuilder();
        var starts = new List<int>();
        foreach (var letter in letters)
        {
            starts.Add(all.Length);
            all.Append(letter.Text ?? string.Empty);
        }

        var index = all.ToString().IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        var first = starts.FindLastIndex(start => start <= index);
        var last = starts.FindLastIndex(start => start < index + text.Length);
        return (letters[first].Bounds.Left, letters[last].Bounds.Right);
    }

    /// <summary>
    ///     Finds the distance of the foot of the first glyph of a text from the top of the page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur on the page.</param>
    /// <returns>The distance in points.</returns>
    private static double FootOf(PdfReadback pdf, int page, string text)
    {
        var letters = pdf.Letters(page);
        var all = new StringBuilder();
        var starts = new List<int>();
        foreach (var letter in letters)
        {
            starts.Add(all.Length);
            all.Append(letter.Text ?? string.Empty);
        }

        var index = all.ToString().IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        return pdf.Document.Pages[page].MediaBox.Height - letters[starts.FindLastIndex(start => start <= index)].Bounds.Bottom;
    }

    /// <summary>
    ///     Gets the distinct distances of the feet of the glyphs right of a position from the top of the page, upwards first.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="minLeft">The glyphs must start right of this x.</param>
    /// <returns>The distances in points, rounded to a tenth.</returns>
    private static List<double> FeetRightOf(PdfReadback pdf, int page, double minLeft)
    {
        var height = pdf.Document.Pages[page].MediaBox.Height;
        return [.. pdf.Letters(page)
            .Where(letter => !string.IsNullOrWhiteSpace(letter.Text) && letter.Bounds.Left > minLeft)
            .Select(letter => Math.Round(height - letter.Bounds.Bottom, 1))
            .Distinct()
            .Order()];
    }

    /// <summary>
    ///     Gets the destination that a link annotation goes to.
    /// </summary>
    /// <param name="link">The link annotation.</param>
    /// <returns>The destination of its go-to action.</returns>
    private static PdfDestination DestinationOf(PdfLinkAnnotation link) =>
        Assert.IsType<PdfGoToAction>(link.Action).Destination ?? throw new InvalidOperationException("The link has no destination.");

    /// <summary>
    ///     Lists the page labels of a file, separated by commas.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The label of every page.</returns>
    private static string Labels(PdfReadback pdf) =>
        string.Join(",", Enumerable.Range(0, pdf.PageCount).Select(i => pdf.Document.GetPageLabel(i)));

    /// <summary>
    ///     Counts the distinct fill colors that the page contents of an uncompressed file set.
    /// </summary>
    /// <param name="pdf">The file, compiled without stream compression.</param>
    /// <returns>The number of distinct <c>rg</c> operands.</returns>
    private static int FillColors(PdfReadback pdf) =>
        Regex.Matches(pdf.Raw, @"[\d.]+ [\d.]+ [\d.]+ rg", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Value).Distinct().Count();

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
        var project = PrintMarkProject.Load(scope, "book/printmark.yaml", null, TestContext.Current.CancellationToken);
        var result = new PrintMarkCompiler().Compile(project, scope);
        var bad = PrintMarkProject.Load(scope, "bad/printmark.yaml", null, TestContext.Current.CancellationToken);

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
    ///     Proves that plain Markdown sources read their front matter the way a project does: the front matter is the lowest
    ///     level of the metadata, so it gives the title, authors, subject, keywords, and language of the file when the caller
    ///     gives none, a later source wins over an earlier one, and a value of the caller wins over it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MetadataLayers_PlainSourcesFrontMatter_IsTheLowestLevel()
    {
        // Arrange: two sources whose front matter overlaps, and a heading that differs from the title
        MarkdownSource[] sources =
        [
            new("one.md", "---\ntitle: First Title\nauthor: [{name: First Author}, Second Author]\nsubject: First Subject\nkeywords: [alpha, beta]\nlang: de-DE\n---\n# Heading One\n\nText.\n"),
            new("two.md", "---\ntitle: Later Title\n---\n# Heading Two\n\nMore text.\n")
        ];

        // Act
        using var plain = Compile(sources, new CompileOptions(), out var result);
        using var withOptions = Compile(sources, new CompileOptions { Title = "From Options", Author = "Option Author" }, out _);

        // Assert: the front matter fills the document information, the later source wins, and nothing of it is printed
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("Later Title", plain.Document.Info.Title);
        Assert.Equal("First Author, Second Author", plain.Document.Info.Author);
        Assert.Equal("First Subject", plain.Document.Info.Subject);
        Assert.Equal("alpha, beta", plain.Document.Info.Keywords);
        Assert.Equal("de-DE", plain.Document.Language);
        Assert.DoesNotContain("First Title", plain.FoldedAllText, StringComparison.Ordinal);

        // Assert: the values of the caller win, and what the caller leaves unset still comes from the front matter
        Assert.Equal("From Options", withOptions.Document.Info.Title);
        Assert.Equal("Option Author", withOptions.Document.Info.Author);
        Assert.Equal("First Subject", withOptions.Document.Info.Subject);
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
    ///     The Markdown of the vector picture scenarios: an SVG file, and a Mermaid, a PlantUML, and a Vega-Lite diagram.
    /// </summary>
    private const string VectorPictures =
        "# Pictures\n\n![A badge](badge.svg)\n\n"
        + "```mermaid {caption=\"The flow\"}\ngraph LR\n  A[Parse] --> B[Layout] --> C[Render]\n```\n\n"
        + "```plantuml {caption=\"The talk\"}\n@startuml\nAlice -> Bob: Hello\n@enduml\n```\n\n"
        + "```vega-lite {caption=\"The sales\"}\n{\"title\":\"Quarterly\",\"data\":{\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    /// <summary>
    ///     The SVG file of the vector picture scenarios: a rounded dashed rectangle, a translucent circle, and bold text.
    /// </summary>
    private const string BadgeSvg =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">"
        + "<rect x=\"10\" y=\"10\" width=\"120\" height=\"60\" rx=\"8\" fill=\"#2060c0\" stroke=\"#000\" stroke-width=\"3\" stroke-dasharray=\"6 3\"/>"
        + "<circle cx=\"150\" cy=\"50\" r=\"30\" fill=\"#ff0000\" fill-opacity=\"0.4\"/>"
        + "<text x=\"20\" y=\"90\" font-family=\"Arial\" font-size=\"14\" font-weight=\"bold\">Badge text</text></svg>";

    /// <summary>
    ///     Counts the image objects of a PDF file, which are the pictures that are drawn as pixels.
    /// </summary>
    /// <param name="pdf">The file; compiled without stream compression.</param>
    /// <returns>The number of image objects.</returns>
    private static int ImageObjectCount(PdfReadback pdf) =>
        Regex.Matches(pdf.Raw, @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)).Count;

    /// <summary>
    ///     Proves that the diagrams (Mermaid, PlantUML, Vega-Lite) and the SVG file of a document, compiled through the public
    ///     compiler with a trusted file scope, are vector graphics: paths and real text and no image object, each in a figure
    ///     element with its alternative text, and the file passes the accessibility check.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_VectorPictures_DiagramsAndSvgFile_ArePathsAndTextWithAlternativeText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "badge.svg", BadgeSvg);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Compile([new MarkdownSource("doc.md", VectorPictures)], new CompileOptions { ImageScope = scope, CompressStreams = false }, out var result);

        // Assert: no image object and no image drawn; paths painted and text shown
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(0, ImageObjectCount(pdf));
        var operators = Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Operators).ToList();
        Assert.DoesNotContain("Do", operators);
        Assert.Contains("m", operators);
        Assert.Contains("c", operators);
        Assert.Contains("d", operators);
        Assert.Contains("BT", operators);
        Assert.Contains(operators, op => op is "Tj" or "TJ");
        Assert.Contains(operators, op => op is "f" or "S" or "B");

        // The labels of the pictures are text that a reader can extract
        foreach (var label in new[] { "Badge text", "Parse", "Layout", "Render", "Alice", "Bob", "Quarterly" })
        {
            Assert.Contains(label, pdf.FoldedAllText, StringComparison.Ordinal);
        }

        // Each picture is a figure with its alternative text (the caption for a diagram), and the file is accessible
        Assert.Equal(["A badge", "The flow", "The talk", "The sales"], pdf.Elements.Where(e => e.Type == "Figure").Select(e => e.Alt));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a document with vector pictures that asks for PDF/A-3 in strict mode has no finding of the PDF/A check
    ///     or of the accessibility check, still has no image object, and carries the PDF/A identification.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_VectorPictures_PdfA3StrictProject_ReportsNoFinding()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "badge.svg", BadgeSvg);
        Write(scratch, "a.md", VectorPictures);

        // Act
        using var pdf = Build(scratch, "printmark: 1\nstrict: true\nmetadata: {title: Doc, date: 2026-01-01}\npdfa: a3u\nfiles: [a.md]\n", out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(0, ImageObjectCount(pdf));
        Assert.Equal("U", pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the same document compiled twice, each time through a file scope of its own (so that the private
    ///     temporary folder of each diagram has another random name), gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_VectorPictures_SameInputTwice_GivesIdenticalBytes()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "badge.svg", BadgeSvg);

        // Act
        byte[] Run()
        {
            using var scope = Scope.Trusted(scratch.Path);
            var options = new CompileOptions { ImageScope = scope, CreationDate = GivenDate, Title = "Doc" };
            return new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", VectorPictures)], out _);
        }

        var first = Run();
        var second = Run();

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a diagram compiled with no file scope, which must touch no file, is a vector drawing (no image object, the
    ///     labels as text) with no PM0038, because the private scratch folder of the tool is open whatever the scope.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_VectorDiagram_DiagramWithoutFileScope_IsVectorWithNoPM0038()
    {
        // Act
        using var pdf = Compile("# Flow\n\n```mermaid {caption=\"The flow\"}\ngraph LR\n  A[Parse] --> B[Layout]\n```\n", out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(0, ImageObjectCount(pdf));
        Assert.Contains("Parse", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Equal("The flow", Assert.Single(pdf.Elements, e => e.Type == "Figure").Alt);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the diagrams compiled through a scope that confines file access (within and block) are vector drawings
    ///     as well, with real labels and no PM0038, and that the SVG file read through the same scope stays a vector drawing.
    /// </summary>
    /// <param name="mode">The link mode of the contained scope.</param>
    [Theory]
    [InlineData(LinkMode.Within)]
    [InlineData(LinkMode.Block)]
    public void PrintMarkLibrary_VectorDiagram_ContainedScope_DiagramsAndSvgFileAreVector(LinkMode mode)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "badge.svg", BadgeSvg);
        using var contained = Scope.Contained(scratch.Path, [scratch.Path], mode);

        // Act
        using var pdf = Compile([new MarkdownSource("doc.md", VectorPictures)], new CompileOptions { ImageScope = contained, CompressStreams = false }, out var result);

        // Assert: no image object at all, and no note
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(0, ImageObjectCount(pdf));
        Assert.Contains("Badge text", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SVG file that a vector drawing cannot show exactly (a pattern) is drawn as pixels with one Warning
    ///     PM0038 that names the reason, which a strict project makes an error (no PDF), while the same file in a project
    ///     that is not strict still builds.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_VectorFallback_SvgWithPattern_WarningAndAStrictProjectFails()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "fade.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><pattern id=\"g\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#2060c0\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/></svg>");
        Write(scratch, "a.md", "# Alpha\n\n![A fade](fade.svg)\n");

        // Act
        using var lax = Build(scratch, "printmark: 1\nmetadata: {title: Doc, date: 2026-01-01}\nfiles: [a.md]\n", out var laxResult);
        var strictResult = BuildResult(scratch, "printmark: 1\nstrict: true\nmetadata: {title: Doc, date: 2026-01-01}\nfiles: [a.md]\n");

        // Assert
        Assert.True(laxResult.Success, string.Join("; ", laxResult.Diagnostics.Select(d => d.Message)));
        var note = Assert.Single(laxResult.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(DiagnosticSeverity.Warning, note.Severity);
        Assert.Contains("pattern", note.Message, StringComparison.Ordinal);
        Assert.Equal(3, note.Line);
        Assert.Equal(1, ImageObjectCount(lax));
        Assert.Equal("A fade", Assert.Single(lax.Elements, e => e.Type == "Figure").Alt);
        Assert.False(strictResult.Success);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback).Severity);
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
        var strictProject = PrintMarkProject.LoadFiles(scope, ["a.md", "b.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);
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

    /// <summary>
    ///     Proves that a figure whose image is missing is a warning that still writes the document with the placeholder
    ///     line by default, and an error that makes the result unsuccessful in a strict project (issue 28).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StrictImages_MissingFigureImage_WarnsAndWritesTheDocumentOrFailsWhenStrict()
    {
        // Arrange: one file with a figure whose image does not exist
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\n![Architecture](missing/arch.png)\n");
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler();

        // Act: the same file as a default project and as a strict project
        var lenientBytes = compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], null, TestContext.Current.CancellationToken), out var lenient);
        var strictBytes = compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var strict);

        // Assert: PM0024 is a warning with a successful result by default and an error with an unsuccessful result when strict,
        // and the document carries the placeholder line in both
        var warning = Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Equal((DiagnosticSeverity.Warning, "a.md", 3), (warning.Severity, warning.Source, warning.Line ?? 0));
        Assert.True(lenient.Success);
        var error = Assert.Single(strict.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Equal((DiagnosticSeverity.Error, "a.md", 3), (error.Severity, error.Source, error.Line ?? 0));
        Assert.False(strict.Success);
        foreach (var bytes in new[] { lenientBytes, strictBytes })
        {
            using var pdf = PdfReadback.Open(bytes);
            Assert.Contains("[Image: Architecture]", pdf.FoldedAllText, StringComparison.Ordinal);
        }
    }

    // ----- Themes, page templates, header fields, page numbering, and part starts -----

    /// <summary>
    ///     Proves that the result reports the number of pages of the finished document, for a document of several pages and
    ///     for the three forms of delivery.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageCount_Result_IsTheNumberOfPagesOfTheFile()
    {
        // Arrange: enough text for several pages
        var markdown = string.Join("\n\n", Enumerable.Range(0, 40).Select(i => string.Join(' ', Enumerable.Repeat($"para{i}", 60))));
        MarkdownSource[] sources = [new("doc.md", markdown)];
        var compiler = new PrintMarkCompiler();
        using var stream = new MemoryStream();

        // Act
        var bytes = compiler.Compile(sources, out var bytesResult);
        var streamResult = compiler.Compile(sources, stream);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        Assert.True(pdf.PageCount > 2);
        Assert.Equal(pdf.PageCount, bytesResult.PageCount);
        Assert.Equal(pdf.PageCount, streamResult.PageCount);
    }

    /// <summary>
    ///     Proves that the look of a document is layered: the built-in theme, then the theme files of the project, then the
    ///     overrides of the project, each changing only what it names.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Themes_BuiltInThemeFileAndOverrides_LayerInThatOrder()
    {
        // Arrange: three projects over the same file: no theme, a theme file for the footer, and the same with an override
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    footer: {all: {center: \"Theme {page}\"}}\n");
        Write(scratch, "builtin.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Guide}\n");
        Write(scratch, "theme.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Guide}\ntheme: [t.yaml]\n");
        Write(scratch, "override.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Guide}\ntheme: [t.yaml]\noverrides:\n  page-templates:\n    default:\n      footer: {all: {center: \"Override {page}\"}}\n");

        // Act
        using var builtIn = CompileProject(scratch, "builtin.yaml", out _);
        using var themed = CompileProject(scratch, "theme.yaml", out _);
        using var overridden = CompileProject(scratch, "override.yaml", out _);

        // Assert: the footer follows the highest layer that names it, and the header of the built-in theme stays everywhere
        Assert.Contains("Page 1 of 1", builtIn.Text(0), StringComparison.Ordinal);
        Assert.Contains("Theme 1", themed.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Page 1 of 1", themed.Text(0), StringComparison.Ordinal);
        Assert.Contains("Override 1", overridden.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Theme 1", overridden.Text(0), StringComparison.Ordinal);
        Assert.All([builtIn, themed, overridden], pdf => Assert.Contains("Guide", pdf.Lines(0).First(l => l.Top < 72).Text, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a misspelled key and an invalid value of a theme file are reported with the file and the line, and
    ///     that the project that names the theme cannot be compiled until the value is fixed.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Themes_UnknownKeyAndInvalidValue_AreReportedWithFileAndLine()
    {
        // Arrange: line 2 is a misspelled section, and line 4 is a size that is not a number
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "t.yaml", "printmark-theme: 1\ntypographic: {kerning: false}\nstyles:\n  body: {size: huge}\n");
        Write(scratch, "a.md", "Text.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: the unknown key is a warning with a hint, the invalid value is an error, both name file and line
        var unknown = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal((DiagnosticSeverity.Warning, 2), (unknown.Severity, unknown.Line));
        Assert.EndsWith("t.yaml", unknown.Source, StringComparison.Ordinal);
        Assert.Contains("typography", unknown.Message, StringComparison.Ordinal);
        var invalid = Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(4, invalid.Line);
        Assert.EndsWith("t.yaml", invalid.Source, StringComparison.Ordinal);
        Assert.Contains("'size'", invalid.Message, StringComparison.Ordinal);
        Assert.True(project.HasErrors);
    }

    /// <summary>
    ///     Proves the look of the sample theme, which is a page template: a mirrored footer <c>Page X of Y</c>, a double rule
    ///     under the header and a single rule above the footer, header text swapped on left-hand pages, and a frame that
    ///     moves with the gutter.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageTemplates_SampleTheme_DrawsFurnitureRulesAndMirroredFrame()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Samples", "themes", "build-notes.theme.yaml"), Path.Join(scratch.Path, "t.yaml"));
        var body = string.Join(' ', Enumerable.Range(0, 40).Select(i => "word" + (i % 17)));
        Write(scratch, "a.md", $"# Alpha\n\nAlpha text. {body}\n\n# Beta\n\nBeta text. {body}\n\n# Gamma\n\nGamma text. {body}\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            theme: [t.yaml]
            metadata: {title: Guide, docnumber: DN, version: "1", company: Acme, customer: Client, company-address: Addr, docrev: B}
            files: [a.md]
            """, out var result);

        // Assert: three pages (every level-1 heading starts a page), and "Page X of Y" counts all of them
        Assert.Equal(3, pdf.PageCount);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains("Page 1 of 3", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.True(pdf.Lines(0).First(l => l.Text.Contains("DN-1", StringComparison.Ordinal)).Left < 100, "the right-hand page header id starts at the left");
        Assert.True(pdf.Lines(1).First(l => l.Text.Contains("DN-1", StringComparison.Ordinal)).Left > 300, "the left-hand page header id is on the right");
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);

        // The rules: two header lines and one footer line, as wide as the frame, which moves by the gutter
        var recto = pdf.Rectangles(0);
        var verso = pdf.Rectangles(1);
        Assert.Equal(3, recto.Count);
        Assert.All(recto, r => Assert.Equal(450, r.Width, 0.5));
        Assert.All(recto, r => Assert.Equal(90, r.Left, 0.5));
        Assert.All(verso, r => Assert.Equal(72, r.Left, 0.5));
    }

    /// <summary>
    ///     Proves that each part of a document gets the pages of the template that it names: a part with another template
    ///     starts a page, a part without one continues with the default template, and the page count covers all parts.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageTemplates_PartsUseTheirTemplatesAndCountTogether()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "c.md", "Third part.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            parts:
              - {id: one, files: [a.md], template: plain}
              - {id: two, files: [b.md]}
              - {id: three, files: [c.md], start: next}
            overrides:
              page-templates:
                plain: {footer: {all: {center: "P{page}/{pages} {part}"}}}
            """, out var result);

        // Assert: a different template and start: next both start pages; the other parts use the default footer
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("P1/3 one", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Second part.", pdf.Text(1), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a page template with a landscape orientation gives its part pages of that size in the same file,
    ///     with the footer centered on the wide page and inside it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageTemplates_LandscapeTemplate_GivesItsPartItsOwnMediaBox()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Portrait part.\n");
        Write(scratch, "b.md", "Landscape part.\n");
        Write(scratch, "c.md", "Back to portrait.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], template: wide}
              - {id: three, files: [c.md], template: body, start: next}
            overrides: {page-templates: {wide: {orientation: landscape}}}
            """, out var result);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Equal((612.0, 792.0), (Math.Round(pdf.Document.Pages[0].MediaBox.Width), Math.Round(pdf.Document.Pages[0].MediaBox.Height)));
        Assert.Equal((792.0, 612.0), (Math.Round(pdf.Document.Pages[1].MediaBox.Width), Math.Round(pdf.Document.Pages[1].MediaBox.Height)));
        Assert.Equal(612, pdf.Document.Pages[2].MediaBox.Width, 0.01);
        Assert.Contains("Landscape part.", pdf.Text(1), StringComparison.Ordinal);
        var footer = pdf.Lines(1).First(l => l.Text.Contains("Page 2 of 3", StringComparison.Ordinal));
        Assert.Equal(396, (footer.Left + footer.Right) / 2, 2);
        Assert.True(footer.Top > 500 && footer.Top < 612);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a template that does not exist is reported, and that a first-page template with another content width
    ///     than its part is reported too, both with the name of the template.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageTemplates_UnknownTemplateAndWidthMismatch_AreReported()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "A.\n");
        Write(scratch, "b.md", "B.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            parts:
              - {id: one, files: [a.md], template: missing}
              - {id: two, files: [b.md], template: big, first-template: narrow, start: next}
            overrides:
              page-templates:
                big: {size: a4}
                narrow: {size: a4, margins: {left: 3in}}
            """, out var result);

        // Assert: a different page size alone is fine; a first-page template with another content width is not
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Message.Contains("missing", StringComparison.Ordinal));
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.GeometryMismatch && d.Message.Contains("narrow", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the fields of a header and a footer are replaced by the title, the document number, the version, the
    ///     date, the page numbers, and any other metadata key of the document.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFields_NamedFieldsAndAnyMetadataKey_AreSubstituted()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            files: [a.md]
            metadata: {title: Guide, docnumber: DN-7, version: "3", date: 2026-03-04, customer: Acme}
            overrides:
              page-templates:
                default:
                  header: {all: {left: "{title}|{docnumber}|{version}|{date}", right: "{customer}"}}
                  footer: {all: {center: "{page}/{pages}"}}
            """, out var result);

        // Assert
        var header = pdf.Lines(0).First(l => l.Text.Contains("DN-7", StringComparison.Ordinal));
        Assert.Matches(@"Guide\|DN-7\|3\|2026", header.Text);
        Assert.Contains("Acme", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("1/1", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a conditional group <c>{? Rev {docrev}}</c> in a header cell shows "TBD00000 Rev B" when the
    ///     revision is set and only "TBD00000" when it is not, so that no dangling "Rev" is printed (issue 38).
    /// </summary>
    [Theory]
    [InlineData("docrev: B", "H TBD00000 Rev B", true)]
    [InlineData("title: Guide", "H TBD00000", false)]
    public void PrintMarkLibrary_ConditionalFields_RevisionGroup_AppearsOnlyWhenTheFieldIsSet(string extra, string expected, bool shown)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            files: [a.md]
            metadata: {docnumber: TBD00000, EXTRA}
            overrides:
              page-templates:
                default:
                  header: {all: {left: "H {docnumber}{? Rev {docrev}}"}}
            """.Replace("EXTRA", extra, StringComparison.Ordinal), out var result);

        // Assert
        var text = pdf.Text(0);
        Assert.Contains(expected, text, StringComparison.Ordinal);
        Assert.Equal(shown, text.Contains("Rev", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the field <c>{section}</c> follows the level-one headings, so that each page names its chapter.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFields_SectionField_FollowsLevelOneHeadings()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nAlpha text.\n\n# Beta\n\nBeta text.\n\n# Gamma\n\nGamma text.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            files: [a.md]
            overrides:
              styles: {h1: {start: next}}
              page-templates: {default: {header: {all: {left: "Sec: {section}"}}}}
            """, out _);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("Sec: Alpha", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Sec: Beta", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Sec: Gamma", pdf.Text(2), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves page runs: a cover and a preface in lower Roman numerals, the body in Arabic numerals from 1, with the PDF
    ///     page labels and <c>Page X of Y</c> counted per run.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageNumbering_PageRuns_WriteLabelsAndCountPerRun()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "pref.md", "Preface.\n");
        Write(scratch, "a.md", "Body one.\n\n## More\n\nBody two.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            page-runs:
              front: {style: lower-roman}
              main: {style: arabic, start: 1}
            parts:
              - {id: cover, kind: cover, run: front}
              - {id: preface, files: [pref.md], run: front, template: body, start: next}
              - {id: body, files: [a.md], start: next}
            overrides: {styles: {h2: {start: next}}}
            """, out var result);

        // Assert: cover i, preface ii, body 1 and 2
        Assert.Equal(4, pdf.PageCount);
        Assert.Equal("i,ii,1,2", Labels(pdf));
        Assert.Contains("Page ii of 2", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 1 of 2", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", pdf.Text(3), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the other label settings of a run: a prefix, a start value, upper-case letters, and a run that restarts.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageNumbering_PrefixStartAndRestart_ShapeTheLabels()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        foreach (var name in new[] { "a", "b", "c", "d", "e" })
        {
            Write(scratch, $"{name}.md", $"{name.ToUpperInvariant()}.\n");
        }

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            page-runs:
              main: {style: arabic, start: 5}
              app: {style: upper-alpha, prefix: "App-", start: 1}
            parts:
              - {id: a, files: [a.md]}
              - {id: b, files: [b.md], start: next}
              - {id: c, files: [c.md], start: next, run: app}
              - {id: d, files: [d.md], start: next, run: app}
              - {id: e, files: [e.md], start: next, run: app, restart: true}
            """, out _);

        // Assert
        Assert.Equal("5,6,App-A,App-B,App-A", Labels(pdf));
        Assert.Contains("Page App-B of 2", pdf.Text(3), StringComparison.Ordinal);
        Assert.Contains("Page 6 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that without page runs no page labels are written, and that the cover counts as page 1.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageNumbering_NoPageRuns_NoLabels_CoverCountsAsPageOne()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nparts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [a.md]}\n", out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.False(pdf.Document.PageLabels.IsPresent);
        Assert.Equal(string.Empty, pdf.Text(0).Trim());
        Assert.Contains("Page 2 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a part that asks to start on a right-hand page gets a blank left-hand page in front of it when the
    ///     previous part ends on a right-hand page, that the blank page has no furniture, and that it takes a number.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PartTemplates_StartRecto_InsertsCountedBlankVerso()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nparts:\n  - {id: one, files: [a.md]}\n  - {id: two, files: [b.md], start: recto}\n", out var result);

        // Assert: page 2 is blank and counts, so the next page is page 3 of 3
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("First part.", pdf.Text(0), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(1).Trim());
        Assert.Contains("Second part.", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a part that asks to start on a left-hand page and would begin on page 1 starts on page 2, behind a
    ///     blank page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PartTemplates_StartVerso_FirstPart_GetsBlankPageInFront()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Only part.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nparts:\n  - {id: one, files: [a.md], start: verso}\n", out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Equal(string.Empty, pdf.Text(0).Trim());
        Assert.Contains("Only part.", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the numbering of a run decides whether an inserted blank page is numbered: with <c>blanks: skip</c>
    ///     the blank page has no label and is not counted.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PartTemplates_BlanksSkip_BlankPageTakesNoNumber()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            page-runs: {main: {style: arabic, start: 1, blanks: skip}}
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], start: recto}
            """, out _);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Equal("1,,2", Labels(pdf));
        Assert.Contains("Page 1 of 2", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", pdf.Text(2), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that with one part per file every file starts on a right-hand page behind blank left-hand pages, with
    ///     the fields of the part (chapter number, title, identifier, and file) in each header.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PartTemplates_EachFile_MakesOnePartPerFileWithBlankVersos()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "chapters/one.md", "# Alpha\n\nText one.\n");
        Write(scratch, "chapters/two.md", "# Beta\n\nText two.\n");
        Write(scratch, "chapters/three.md", "---\ntitle: Gamma Title\n---\n\n# Gamma\n\nText three.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            parts:
              - {id: ch, files: ["chapters/*.md"], each-file: true, start: recto}
            overrides:
              page-templates: {default: {header: {all: {left: "Ch {part.chapter}: {part.title} [{part.id}] {part.file}"}}}}
            """, out var result);

        // Assert: files in ordinal order (one, three, two), chapters on pages 1, 3, 5
        Assert.Equal(5, pdf.PageCount);
        Assert.Contains("Ch 1: Alpha [ch-1] one", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Ch 2: Gamma Title [ch-2] three", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Ch 3: Beta [ch-3] two", pdf.Text(4), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(1).Trim());
        Assert.Equal(string.Empty, pdf.Text(3).Trim());
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    // ----- Attachments, PDF/A, and custom fonts -----

    /// <summary>
    ///     Creates the two sources of the attachment and PDF/A scenarios, which sit in a folder.
    /// </summary>
    /// <returns>The sources.</returns>
    private static MarkdownSource[] AttachmentSources() =>
        [new("docs/a.md", "# Alpha\n\nAlpha text with a [link](https://example.com).\n"), new("docs/b.md", "# Beta\n\nBeta \u00E9\u00E8 text.\n")];

    /// <summary>
    ///     Proves that the source files are embedded as associated files that state their relation to the document: each
    ///     under its name relative to the common folder of the sources (never the working folder), as UTF-8 text with the
    ///     media type of Markdown, with a valid checksum.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Attachments_Sources_AreEmbeddedAsAssociatedFiles()
    {
        // Arrange
        var sources = AttachmentSources();

        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { AttachSources = true, CreationDate = GivenDate }).Compile(sources, out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var files = pdf.Document.EmbeddedFiles.ToList();
        Assert.Equal(["a.md", "b.md"], files.Select(f => f.Name));
        for (var i = 0; i < files.Count; i++)
        {
            Assert.Equal("text/markdown", files[i].MediaType);
            Assert.Equal("Source", files[i].Relationship?.ToString());
            Assert.Equal(GivenDate, files[i].CreationDate);
            Assert.True(files[i].VerifyCheckSum());
            Assert.Equal(new UTF8Encoding(false).GetBytes(sources[i].Text), files[i].GetBytes().ToArray());
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a project lists the files to embed: the sources, the project and theme files, and extra files with
    ///     the name, description, media type, and relationship that the project gives them, and that without the settings
    ///     nothing is embedded.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Attachments_Project_EmbedsSourcesProjectFilesAndExtraFiles()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\ntext\n");
        Write(scratch, "t.theme.yaml", "printmark-theme: 1\nname: T\n");
        Write(scratch, "data/results.csv", "a,b\n1,2\n");
        const string Yaml = """
            printmark: 1
            metadata: {title: P, date: 2026-11-30}
            theme: [t.theme.yaml]
            pdfa: a3b
            attachments:
              sources: true
              project-files: true
              files:
                - data/results.csv
                - {path: a.md, name: extra/readme.md, description: A copy, media-type: text/plain, relationship: supplement}
            parts: [{id: a, files: [a.md]}]
            """;

        // Act
        using var pdf = Build(scratch, Yaml, out _);
        using var off = Build(scratch, Yaml, out _, new CompileOptions { PdfA = PdfALevel.None, AttachSources = false, CompressStreams = false });
        Write(scratch, "none.yaml", "printmark: 1\nparts: [{id: a, files: [a.md]}]\n");
        using var none = CompileProject(scratch, "none.yaml", out _);

        // Assert
        var files = pdf.Document.EmbeddedFiles.ToDictionary(f => f.Name!);
        Assert.Equal(["a.md", "data/results.csv", "extra/readme.md", "printmark.yaml", "t.theme.yaml"], files.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Source", files["a.md"].Relationship?.ToString());
        Assert.Equal("Source", files["printmark.yaml"].Relationship?.ToString());
        Assert.Equal("text/csv", files["data/results.csv"].MediaType);
        Assert.Equal("Supplement", files["data/results.csv"].Relationship?.ToString());
        Assert.Equal(("text/plain", "A copy"), (files["extra/readme.md"].MediaType, files["extra/readme.md"].Description));
        Assert.All(files.Values, f => Assert.Equal(GivenDate, f.ModificationDate));

        // The options win over the project, and a project without the settings embeds nothing
        Assert.DoesNotContain(off.Document.EmbeddedFiles, f => f.Name == "a.md");
        Assert.Empty(none.Document.EmbeddedFiles);
    }

    /// <summary>
    ///     Proves that a file that cannot be embedded is reported when the project is loaded: a missing file is an error, and
    ///     so is a name that two attachments share.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Attachments_MissingFileAndDuplicateName_AreReported()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n");
        Write(scratch, "x/data.csv", "1\n");
        Write(scratch, "y/data.csv", "2\n");
        Write(scratch, "missing.yaml", "printmark: 1\nattachments: {files: [missing.bin]}\nparts: [{id: a, files: [a.md]}]\n");
        Write(scratch, "dup.yaml", "printmark: 1\nattachments:\n  files:\n    - {path: x/data.csv, name: data.csv}\n    - {path: y/data.csv, name: data.csv}\nparts: [{id: a, files: [a.md]}]\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var missing = PrintMarkProject.Load(scope, "missing.yaml", null, TestContext.Current.CancellationToken);
        var duplicate = PrintMarkProject.Load(scope, "dup.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(missing.HasErrors);
        Assert.Contains(missing.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("missing.bin", StringComparison.Ordinal));
        Assert.True(duplicate.HasErrors);
        Assert.Contains(duplicate.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'data.csv' is used more than once", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that each PDF/A-3 level (a3a, a3b, a3u) identifies the file with its conformance letter next to the
    ///     PDF/UA identification, that the checkers of the file find nothing, and that the given dates are kept.
    /// </summary>
    /// <param name="level">The conformance level to ask for.</param>
    /// <param name="letter">The conformance letter that the file must carry.</param>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3b, "B")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PrintMarkLibrary_PdfA_EachLevel_IdentifiesTheFileAndPassesTheCheckers(PdfALevel level, string letter)
    {
        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { PdfA = level, CreationDate = GivenDate, CompressStreams = false, Title = "Doc" })
            .Compile(AttachmentSources(), out var result);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var claim = pdf.Document.GetXmpInfo()?.PdfA;
        Assert.Equal((3, letter), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(GivenDate, pdf.Document.Info.CreationDate);
        Assert.Equal(GivenDate, pdf.Document.Info.ModificationDate);
    }

    /// <summary>
    ///     Proves that a document that nobody asked to identify as PDF/A carries no PDF/A identification, no attachment, and
    ///     the same bytes as a document compiled with the settings off.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PdfA_Default_LeavesTheOutputAsItWas()
    {
        // Act
        var plain = new PrintMarkCompiler(Uncompressed).Compile(AttachmentSources(), out _);
        var none = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, PdfA = PdfALevel.None, AttachSources = false }).Compile(AttachmentSources(), out _);

        // Assert
        Assert.Equal(plain, none);
        using var pdf = PdfReadback.Open(plain);
        Assert.Null(pdf.Document.GetXmpInfo()?.PdfA);
        Assert.Empty(pdf.Document.EmbeddedFiles);
        Assert.DoesNotContain("pdfaid", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the one exception to "a date only when supplied": a PDF/A file needs a date, so without one the fixed date
    ///     1970-01-01 is recorded and reported with an information, the clock is never read (two compiles are identical),
    ///     and a file without PDF/A and without a date has no date at all.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PdfA_WithoutDate_RecordsTheFixedDateAndNeverTheClock()
    {
        // Arrange
        var archive = new CompileOptions { PdfA = PdfALevel.A3u, CompressStreams = false };

        // Act
        var first = new PrintMarkCompiler(archive).Compile(AttachmentSources(), out var result);
        var second = new PrintMarkCompiler(archive).Compile(AttachmentSources(), out _);
        using var plain = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(AttachmentSources(), out var plainResult));

        // Assert
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(DateTimeOffset.UnixEpoch, pdf.Document.Info.CreationDate);
        var info = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Null(plain.Document.Info.CreationDate);
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
    }

    /// <summary>
    ///     Proves that a PDF/A level together with empty signature fields is refused: an error, and the file carries no
    ///     PDF/A claim, because an empty field has no appearance and a claim that cannot be met is worse than none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PdfA_WithSignatureFields_IsAnErrorAndWritesNoClaim()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            metadata:
              title: Doc
              date: 2026-01-01
              approver:
                - {name: Person 1, role: Role}
            pdfa: a3u
            parts:
              - {id: a, files: [a.md]}
              - {id: sign, kind: signatories, signature-fields: true}
            """, out var result);

        // Assert
        Assert.False(result.Success);
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem && d.Message.Contains("6.3.3", StringComparison.Ordinal));
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Null(pdf.Document.GetXmpInfo()?.PdfA);
        Assert.DoesNotContain("pdfaid", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the PDF/A check finds nothing to report in a document that follows its rules, also when strict mode
    ///     would turn a finding into an error.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PdfA_ConformingDocument_ReportsNoFindingEvenWhenStrict()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nstrict: true\nmetadata: {title: Doc, date: 2026-01-01}\npdfa: a3u\nfiles: [a.md]\n", out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.PdfAFinding);
        Assert.Equal("U", pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
    }

    /// <summary>
    ///     Proves that a TrueType family named by a theme is found next to the theme file, used by a style, and embedded,
    ///     and that a font file that is not a font is reported as an error.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomFonts_TrueTypeFont_IsLoadedUsedAndBadFontIsReported()
    {
        // Arrange: a copy of a bundled TrueType font under another name stands for a custom font
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes", "fonts"));
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());

        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {body: {regular: fonts/Body-Regular.ttf}}\nstyles: {body: {font: body}}\n");
        Write(scratch, "a.md", "Custom font text.\n");
        Write(scratch, "themes/bad.yaml", "printmark-theme: 1\nfonts: {junk: {regular: fonts/junk.ttf}}\n");
        Write(scratch, "themes/fonts/junk.ttf", "this is not a font");
        Write(scratch, "bad.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [themes/bad.yaml]\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\n", out var result);
        var bad = PrintMarkProject.Load(scope, "bad.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("LiberationSerif", pdf.Lines(0).First(l => l.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.True(bad.HasErrors);
        Assert.Contains(bad.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("junk.ttf", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an OpenType family with CFF outlines (<c>.otf</c>) is used and embedded as a subset of its characters:
    ///     no diagnostic, a subset tag on the font, and a font program that is a fraction of the font file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomFonts_CffFont_IsSubsetWithoutDiagnostic()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes", "fonts"));
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.otf"));
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {body: {regular: fonts/Body-Regular.otf}}\nstyles: {body: {font: body}}\n");
        Write(scratch, "a.md", "Custom CFF font text AVATAR.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\n", out var result);

        // Assert: no PM0018 of any severity, the text is drawn with the CFF font, embedded as a subset
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Matches("^[A-Z]{6}\\+", pdf.Lines(0).First(l => l.Text.Contains("Custom", StringComparison.Ordinal)).FontName);
        var fontSize = new FileInfo(Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.otf")).Length;
        var program = Regex.Match(pdf.Raw, "/Subtype /CIDFontType0C[^>]*?/Length (\\d+)");
        Assert.True(program.Success, "the font program is a CID-keyed CFF subset");
        Assert.True(long.Parse(program.Groups[1].Value, CultureInfo.InvariantCulture) < fontSize / 2, $"the font program holds a subset of the {fontSize} byte font");
    }

    /// <summary>
    ///     Proves that a font file outside the allowed roots of the file scope is refused when the project is loaded.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomFonts_FontOutsideTheScope_IsRefused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var outside = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/t.yaml", $"printmark-theme: 1\nfonts: {{body: {{regular: \"{outside.Path.Replace('\\', '/')}/x.ttf\"}}}}\n");
        Write(outside, "x.ttf", "x");
        Write(scratch, "p/a.md", "A.\n");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
        using var scope = Scope.Create(new ScopeOptions { BaseDirectory = Path.Join(scratch.Path, "p"), LinkMode = LinkMode.Within, Roots = ["."] });

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
    }

    // ----- Content constructs: pictures, code, admonitions, tables, contents, destinations, project parts -----

    /// <summary>
    ///     Proves that raster pictures (PNG and JPEG) and a vector picture (SVG) that are found next to the Markdown file and
    ///     stand alone in a paragraph are embedded as numbered figures with their captions, each as an image of the file
    ///     with its alternative text in the structure.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Images_RasterAndVectorFigures_AreEmbeddedWithCaptionsAndAlternativeText()
    {
        // Arrange: a PNG, a JPEG, and an SVG picture, each in a paragraph of its own, and a picture with neither alternative
        // text nor title
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide.md", "# Guide\n\n![Red square](red.png)\n\n![Photo](photo.jpg)\n\n![Blue logo](logo.svg)\n\n![](deco.png)\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "red.png"), TestImages.Png(20, 20));
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "deco.png"), TestImages.Png(10, 10));
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "photo.jpg"), TestImages.Jpeg(30, 18));
        Write(scratch, "docs/logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"60\" height=\"30\" viewBox=\"0 0 60 30\"><rect width=\"60\" height=\"30\" fill=\"#2060c0\"/></svg>");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], new CompileOptions { ImageScope = scope }, out var result);

        // Assert: three images in the file (the SVG is a vector drawing with no image object), three figures with numbered
        // captions and alternative text, and a decorative fourth picture
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, Regex.Matches(pdf.Raw, @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(["Red square", "Photo", "Blue logo"], pdf.Elements.Where(e => e.Type == "Figure").Select(e => e.Alt));
        var text = pdf.FoldedAllText;
        foreach (var caption in new[] { "Figure 1: Red square", "Figure 2: Photo", "Figure 3: Blue logo" })
        {
            Assert.Contains(caption, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Figure 4", text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a page of a PDF file, a slide, a page of a Visio drawing, and an OpenSCAD model, each chosen by the
    ///     fragment of its address, are numbered figures that are drawn as images with their alternative text, with no
    ///     diagnostic, in a document that passes the accessibility check.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Images_PageSlideAndModelFigures_AreDrawnTaggedAndNothingIsReported()
    {
        // Arrange: one picture of each kind that CanvasNet draws as pixels, each in a paragraph of its own
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide.md", "# Guide\n\n![Spec page](spec.pdf#page=2)\n\n![Slide](deck.pptx#slide=2)\n\n![Flow](flow.vsdx#page=2)\n\n![Bracket](part.scad#view=top)\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "spec.pdf"), TestFormats.Pdf());
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "deck.pptx"), TestFormats.Pptx());
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "flow.vsdx"), TestFormats.Vsdx());
        Write(scratch, "docs/part.scad", TestFormats.Scad());
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], new CompileOptions { Resources = scope }, out var result);

        // Assert: four images in the file, four figures with their alternative text and numbered captions, and nothing reported
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(4, Regex.Matches(pdf.Raw, @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(["Spec page", "Slide", "Flow", "Bracket"], pdf.Elements.Where(e => e.Type == "Figure").Select(e => e.Alt));
        Assert.Contains("Figure 4: Bracket", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a picture inside a table cell, which is not placed, is replaced by its alternative text in the cell
    ///     and reported once with the file and the line, and that the report is an error when the project is strict.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineImages_PictureInTableCell_IsReplacedByItsAlternativeTextAndReported()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide.md", "# Guide\n\n| Name | Picture |\n| --- | --- |\n| red | ![red square](red.png) |\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "red.png"), TestImages.Png(20, 20));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], new CompileOptions { ImageScope = scope }, out var result);

        // Assert: the cell reads on with the alternative text, no image is embedded, and one warning names the line
        Assert.Matches(@"red\s+red square", pdf.FoldedText(0));
        Assert.DoesNotContain("/Subtype /Image", pdf.Raw, StringComparison.Ordinal);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, "docs/guide.md", 5), (warning.Severity, warning.Source?.Replace('\\', '/'), warning.Line));
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that a picture that cannot be found, a raster file that cannot be decoded, and a vector file that cannot
    ///     be drawn are each reported as a warning with the file and the line of the picture, and each is replaced by a
    ///     line of text (the alternative text) without stopping the document.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PictureProblems_MissingCorruptAndBrokenVector_AreReportedAndReplacedByText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide.md", "# Guide\n\n![Gone picture](gone.png)\n\n![Broken raster](broken.png)\n\n![Broken vector](broken.svg)\n\nThe end.\n");
        Write(scratch, "docs/broken.png", "not a png at all");
        Write(scratch, "docs/broken.svg", "<svg><this is not closed");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var pdf = Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], new CompileOptions { ImageScope = scope }, out var result);

        // Assert: three warnings at lines 3, 5, and 7 of the file, the text in place of each picture, and a complete document
        var problems = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning).ToList();
        Assert.Equal([3, 5, 7], problems.Select(d => d.Line.GetValueOrDefault()));
        Assert.All(problems, d => Assert.Equal("docs/guide.md", d.Source?.Replace('\\', '/')));
        Assert.Equal(DiagnosticCodes.ImageNotFound, problems[0].Code);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problems[1].Code);
        Assert.Contains(problems[2].Code, new[] { DiagnosticCodes.ImageNotDecodable, DiagnosticCodes.DiagramRenderFailed });
        var text = pdf.FoldedAllText;
        foreach (var expected in new[] { "Gone picture", "Broken raster", "Broken vector", "The end." })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(pdf.Elements, e => e.Type == "Figure");
    }

    /// <summary>
    ///     Proves that a code fence in each of the supported languages is highlighted with colors that a plain fence of the
    ///     same code does not have, and that the characters of the code are the same with and without highlighting.
    /// </summary>
    /// <param name="language">The language that the fence names.</param>
    /// <param name="code">The code, with at least one token of every highlighted kind of its language.</param>
    [Theory]
    [InlineData("csharp", "var total = 1 + 2; // sum\nreturn \"done\";")]
    [InlineData("powershell", "$items = Get-ChildItem -Path . # list\nWrite-Output \"done $items\"")]
    [InlineData("json", "{\"name\": \"value\", \"count\": 42, \"ok\": true, \"none\": null}")]
    [InlineData("yaml", "# comment\nname: value\ncount: 42\nlist: [a, b]\nflag: true")]
    [InlineData("xml", "<root attr=\"v\">text<!-- note --><![CDATA[raw]]></root>")]
    [InlineData("bash", "#!/bin/bash\nset -e\necho \"hello $USER\" # greet")]
    [InlineData("toml", "# comment\n[table]\nname = \"x\"\ncount = 42\nok = true")]
    [InlineData("ini", "; comment\n[section]\nkey = value\ncount = 42")]
    [InlineData("markdown", "# Title\nSome *emphasis* and `code`.\n- item")]
    [InlineData("python", "@decorator\ndef f(x):\n    return \"s\"  # comment")]
    [InlineData("js", "const a = 1; // comment\nreturn `text`;")]
    [InlineData("ts", "interface A { n: number } // comment\nconst s = 'x';")]
    [InlineData("sql", "SELECT id FROM users WHERE name = 'x' -- comment")]
    [InlineData("dockerfile", "# comment\nFROM node:20 AS build\nENV A=1")]
    [InlineData("diff", "--- a\n+++ b\n@@ -1 +1 @@\n-old\n+new")]
    [InlineData("groovy", "def x = 'a' // comment\npipeline { agent any }")]
    [InlineData("nginx", "# comment\nserver { listen 80; }")]
    [InlineData("jsonl", "{\"a\": \"x\", \"n\": 1, \"ok\": true}\n{\"a\": \"y\", \"none\": null}")]
    public void PrintMarkLibrary_CodeHighlighting_EachLanguage_ColorsTokensAndKeepsTheCode(string language, string code)
    {
        // Act
        using var highlighted = Compile([new MarkdownSource("doc.md", $"```{language}\n{code}\n```\n")], Uncompressed, out var result);
        using var plain = Compile([new MarkdownSource("doc.md", $"```text\n{code}\n```\n")], Uncompressed, out _);

        // Assert: the code lines are the same, and the highlighted listing has more colors than the plain one
        Assert.True(result.Success);
        var codeLines = code.Split('\n');
        Assert.Equal(codeLines, highlighted.Lines(0).Where(l => l.FontName.Contains("Mono", StringComparison.Ordinal)).Select(l => l.Text));
        Assert.Equal(plain.FoldedText(0), highlighted.FoldedText(0));
        Assert.True(FillColors(highlighted) >= FillColors(plain) + 2, $"{language}: {FillColors(highlighted)} colors against {FillColors(plain)} without highlighting");
    }

    /// <summary>
    ///     Proves that a bash fence and a TOML fence in one document compile with no diagnostic and keep the file accessible.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeHighlighting_ShellAndTomlFences_SameDocument_CompileCleanAndAccessible()
    {
        // Arrange
        const string Markdown = "```bash\n#!/bin/bash\nset -e\necho \"hi $USER\"\n```\n\n```toml\n[server]\nport = 8080\nname = \"x\"\n```\n";

        // Act
        using var pdf = Compile(Markdown, out var result);

        // Assert: no diagnostics, the code is on the page, and the file has no accessibility issue
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.Empty(pdf.AccessibilityIssues);
        var text = pdf.FoldedText(0);
        Assert.Matches(@"set\s*-e", text);
        Assert.Matches(@"port\s*=\s*8080", text);
    }

    /// <summary>
    ///     Proves that a block of a custom style (one that the theme defines) is a box with the title and the text of the
    ///     theme, and that its content is one division of the tagged structure.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Admonitions_CustomStyle_IsBoxedWithThemeTitleAndTagged()
    {
        // Arrange: a theme that defines the style "verdict", and a note next to it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "::: verdict\nThe verdict text.\n:::\n\n::: note\nThe note text.\n:::\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\noverrides:\n  styles:\n    admonitions:\n      verdict: {title: Final Verdict, fill: \"#FFF3C4\", bar: \"#AA6600\"}\n", out var result);

        // Assert: the title of the theme and the text on a filled box, and the content is a division in the structure
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var text = pdf.FoldedText(0);
        Assert.Contains("Final Verdict", text, StringComparison.Ordinal);
        Assert.Contains("The verdict text.", text, StringComparison.Ordinal);
        Assert.True(pdf.Rectangles(0).Count >= 2);
        var division = Assert.Single(pdf.Elements, e => e.Type == "Div" && e.Text.Contains("The verdict text.", StringComparison.Ordinal));
        Assert.Contains("Final Verdict", division.Text, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "Div" && e.Text.Contains("The note text.", StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a grid table with a cell that spans columns keeps the span: the wide cell is one data cell in the
    ///     tagged structure, next to the header cells.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_GridTableColumnSpan_IsOneCellInTheStructure()
    {
        // Arrange
        const string Markdown = "+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n| x   | y   |\n+-----+-----+\n";

        // Act
        using var pdf = Compile(Markdown, out var result);

        // Assert: two header cells, one cell that holds "wide", and the two cells of the last row
        Assert.True(result.Success);
        Assert.Equal(["a", "b"], pdf.Elements.Where(e => e.Type == "TH").Select(e => e.Text));
        Assert.Equal(["wide", "x", "y"], pdf.Elements.Where(e => e.Type == "TD").Select(e => e.Text));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedTable);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a row span is not supported: the cell is written once, in its own row, none of the content is lost,
    ///     and the author is told once with an information that names the file and the line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableRowSpans_RowSpan_FallsBackToOneRowAndReportsInfo()
    {
        // Arrange: a grid table whose first cell covers two rows
        const string Markdown = "Intro.\n\n+-------+-------+\n| one   | 1     |\n+       +-------+\n|       | 2     |\n+-------+-------+\n";

        // Act
        using var pdf = Compile([new MarkdownSource("t.md", Markdown)], new CompileOptions(), out var result);

        // Assert: every cell is in the document once, and exactly one information explains the fallback
        var cells = pdf.Elements.Where(e => e.Type is "TD" or "TH").Select(e => e.Text).ToList();
        Assert.Equal(1, cells.Count(c => c == "one"));
        Assert.Contains("1", cells);
        Assert.Contains("2", cells);
        var info = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedTable);
        Assert.Equal((DiagnosticSeverity.Info, "t.md"), (info.Severity, info.Source));
        Assert.True(info.Line > 0);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that tabs of a code block are expanded to four-column tab stops, that the blank lines at the end of the
    ///     block are dropped, and that every other character of every line is kept.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_TabsAndTrailingBlankLines_AreExpandedAndDropped()
    {
        // Arrange: a tab at the start of a line and inside a line, and two blank lines at the end of the block
        const string Markdown = "```\n\tindented\nab\tc\n\n\n```\n\nAfter.\n";

        // Act
        using var pdf = Compile(Markdown, out _);

        // Assert: spaces up to the next tab stop of four columns, and no row for the trailing blank lines
        var code = pdf.Lines(0).Where(l => l.FontName.Contains("Mono", StringComparison.Ordinal)).ToList();
        Assert.Equal(["    indented", "ab  c"], code.Select(l => l.Text));
        var after = pdf.Lines(0).First(l => l.Text == "After.");
        Assert.True(after.Top - code[^1].Top < 4 * (code[1].Top - code[0].Top), "the blank lines at the end of the block take no vertical space");
    }

    /// <summary>
    ///     Proves that a comment of HTML is dropped without a trace: no text, no warning, and no change of the text around
    ///     it, in a block of its own and inside a paragraph.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HtmlComments_BlockAndInline_AreDroppedSilently()
    {
        // Arrange
        const string Markdown = "Before.\n\n<!-- a hidden block comment -->\n\nAfter <!-- hidden inline --> text.\n";

        // Act
        using var pdf = Compile(Markdown, out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        var text = pdf.FoldedAllText;
        Assert.DoesNotContain("hidden", text, StringComparison.Ordinal);
        Assert.Contains("Before.", text, StringComparison.Ordinal);
        Assert.Matches(@"After\s+text\.", text);
    }

    /// <summary>
    ///     Proves that the break-only zero-width characters (zero-width space, word joiner, byte-order mark) are not
    ///     unsupported characters: they are neither replaced nor reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_UnencodableCharacters_ZeroWidthBreakCharacters_AreNotReported()
    {
        // Arrange: a zero-width space, a word joiner, and a byte-order mark inside words
        var zeroWidth = new[] { 0x200B, 0x2060, 0xFEFF }.Select(char.ConvertFromUtf32).ToArray();
        var markdown = $"Long{zeroWidth[0]}identifier{zeroWidth[1]}name and{zeroWidth[2]} more.";

        // Act
        using var pdf = Compile(markdown, out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.DoesNotContain("?", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("identifier", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the constants of a theme are layered like the theme, where the overrides of the project may change
    ///     them, and that no document metadata (project metadata, front matter, or a map named theme) changes them, the
    ///     file being accessible in all cases.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ThemeConstants_OverridesMayChangeAndMetadataCannot()
    {
        // Arrange: the theme file defines the constants; one project overrides one; the metadata tries to set them
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntheme: {rev: FRONT-MATTER}\nrev: FRONT-MATTER\n---\nBody text.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\nconstants: {pn: PN-1, rev: A}\npage-templates:\n  default:\n    footer: {all: {left: \"Const {theme.pn} {theme.rev}\", right: \"Meta {rev|none}\"}}\n");
        const string common = "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n";
        const string metadata = "metadata: {title: Guide, rev: FROM-PROJECT, theme: {pn: FROM-PROJECT}}\n";

        // Act
        using var themed = Build(scratch, common + metadata, out var themedResult);
        using var overridden = Build(scratch, common + "overrides: {constants: {rev: Z}}\n" + metadata, out _);

        // Assert: the constants of the file; the overrides change one; the metadata changes none
        Assert.Contains("Const PN-1 A", themed.Text(0), StringComparison.Ordinal);
        Assert.Contains("Const PN-1 Z", overridden.Text(0), StringComparison.Ordinal);
        Assert.Contains("Meta FROM-PROJECT", overridden.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Const FROM", themed.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("FRONT-MATTER", themed.Text(0), StringComparison.Ordinal);

        // Assert: the hidden metadata key is reported as a warning, and the files are accessible
        Assert.Contains(themedResult.Diagnostics, d => d is { Code: DiagnosticCodes.BadField, Severity: DiagnosticSeverity.Warning } && d.Message.Contains("theme.pn", StringComparison.Ordinal));
        Assert.Empty(themed.AccessibilityIssues);
        Assert.Empty(overridden.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a footer can show the identity of the template (from the constants of the theme) beside the identity
    ///     of the document (from the metadata), on two lines of one cell.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ThemeConstants_FooterShowsTemplateIdentityBesideDocumentIdentity()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\nconstants: {template-pn: OI-TPL-2207, template-rev: D}\npage-templates:\n  default:\n    footer:\n      all: none\n      odd:\n        left: [\"{docnumber} Rev {docrev}\", \"Template: {theme.template-pn} Rev {theme.template-rev}\"]\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide, docnumber: OCU-BN-0117, docrev: B}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        var document = lines.Single(line => line.Text.Contains("OCU-BN-0117 Rev B", StringComparison.Ordinal));
        var template = lines.Single(line => line.Text.Contains("Template: OI-TPL-2207 Rev D", StringComparison.Ordinal));
        Assert.True(template.Top > document.Top, "the template identity is on the second line");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a footer whose left cell has two lines and whose right cell is aligned to the bottom puts the page
    ///     number on the second line, and that without the alignment it stays on the first line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooter_CellValign_BottomAlignsThePageNumber()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        const string footer = "page-templates:\n  default:\n    footer:\n      all: none\n      odd:\n{0}        left: [Confidential, \"Template X\"]\n        right: \"Page {{page}} of {{pages}}\"\n";
        Write(scratch, "top.yaml", "printmark-theme: 1\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, footer, string.Empty));
        Write(scratch, "bottom.yaml", "printmark-theme: 1\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, footer, "        valign: bottom\n"));

        // Act
        using var top = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [top.yaml]\nmetadata: {title: Guide}\n", out _);
        using var bottom = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [bottom.yaml]\nmetadata: {title: Guide}\n", out _);

        // Assert
        static double Top(PdfReadback pdf, string text) => pdf.Lines(0).Single(line => line.Text.Contains(text, StringComparison.Ordinal)).Top;
        Assert.Equal(Top(top, "Confidential"), Top(top, "Page 1 of 1"), 0.5);
        Assert.Equal(Top(bottom, "Template X"), Top(bottom, "Page 1 of 1"), 0.5);
        Assert.True(Top(bottom, "Page 1 of 1") > Top(bottom, "Confidential") + 4, "the page number is on the second line");
        Assert.Empty(bottom.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a header and a footer row with a two-line cell and a one-line cell put the one-line cell at the top,
    ///     in the middle, or at the bottom of the row, as the theme says, on every page of a document of three pages, and
    ///     that a theme without alignment puts it at the top, as with top.
    /// </summary>
    /// <param name="valign">The alignment written in the theme, or <c>none</c> for no alignment.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void PrintMarkLibrary_HeaderFooter_CellValign_TopMiddleBottomAndNone_PlaceTheCellOnEveryPage(string valign)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        foreach (var name in new[] { "a", "b", "c" })
        {
            Write(scratch, name + ".md", $"Body {name}.\n");
        }

        var line = valign == "none" ? string.Empty : $"        valign: {valign}\n";
        Write(
            scratch,
            "t.yaml",
            "printmark-theme: 1\npage-templates:\n  default:\n"
            + $"    header:\n      all:\n{line}        left: [HeadOne, HeadTwo]\n        right: HeadNum\n"
            + $"    footer:\n      all:\n{line}        left: [FootOne, FootTwo]\n        right: FootNum\n");

        // Act
        using var pdf = Build(
            scratch,
            "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: b, files: [b.md], start: next}\n  - {id: c, files: [c.md], start: next}\n",
            out var result);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        for (var page = 0; page < pdf.PageCount; page++)
        {
            double Top(string text) => pdf.Lines(page).Single(l => l.Text.Contains(text, StringComparison.Ordinal)).Top;
            foreach (var (first, second, number) in new[] { ("HeadOne", "HeadTwo", "HeadNum"), ("FootOne", "FootTwo", "FootNum") })
            {
                var expected = valign switch
                {
                    "middle" => (Top(first) + Top(second)) / 2,
                    "bottom" => Top(second),
                    _ => Top(first)
                };
                Assert.True(Top(second) > Top(first) + 4, "the second line is below the first");
                Assert.Equal(expected, Top(number), 0.6);
            }
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a header can be placed with its own geometry: the rule stands the given distance from the row, the row
    ///     and the rule are set in on one side and out on the other, and the lines of a cell are aligned right, while the
    ///     same theme without those keys draws the header where it always was.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooterGeometry_OffsetInsetAndAlign_PlaceRowRuleAndCells()
    {
        // Arrange: the same header twice; the second one states the geometry
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        const string cells = "      all:\n        left: {text: [\"Orchard Lane Nursery\", \"Hi\"]ALIGN}\n        right: \"Page {page}\"\n";
        Write(scratch, "plain.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      rule: {color: \"#2F6B3A\", thickness: 1pt}\n" + cells.Replace("ALIGN", string.Empty, StringComparison.Ordinal).Replace("ZZ", string.Empty, StringComparison.Ordinal));
        Write(
            scratch,
            "placed.yaml",
            "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      rule: {color: \"#2F6B3A\", thickness: 1pt, offset: 12pt}\n      inset: {left: -10pt, right: 20pt}\n"
            + cells.Replace("ALIGN", ", align: right", StringComparison.Ordinal));

        // Act
        using var plain = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [plain.yaml]\nmetadata: {title: Guide}\n", out var plainResult);
        using var placed = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [placed.yaml]\nmetadata: {title: Guide}\n", out var placedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(placedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        static (double Left, double Right) Line(PdfReadback pdf, string text) => Extent(pdf, 0, text);
        static (double Left, double Top, double Width, double Height) Rule(PdfReadback pdf) => pdf.Rectangles(0).Single(r => r.Height is > 0.9 and < 1.1 && r.Top < 100);

        // The rule moves from 3 to 12 points under the row, and spans the frame moved by the inset (72-(-10) .. 540-20)
        Assert.Equal(468, Rule(plain).Width, 0.05);
        Assert.Equal(72, Rule(plain).Left, 0.05);
        Assert.Equal(Rule(plain).Top + 9, Rule(placed).Top, 0.05);
        Assert.Equal(62, Rule(placed).Left, 0.05);
        Assert.Equal(458, Rule(placed).Width, 0.05);

        // The right cell stands at the end of the narrowed row; the left cell starts at its widened start
        Assert.Equal(520, Line(placed, "Page 1").Right, 0.5);
        Assert.Equal(540, Line(plain, "Page 1").Right, 0.5);
        Assert.Equal(62, Line(placed, "Orchard Lane Nursery").Left, 0.5);

        // The short second line of the left cell is aligned with the right edge of the longer first line
        Assert.Equal(Line(placed, "Orchard Lane Nursery").Right, Line(placed, "Hi").Right, 0.5);
        Assert.Equal(Line(plain, "Orchard Lane Nursery").Left, Line(plain, "Hi").Left, 0.5);
        Assert.Empty(placed.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a theme that states every new header and footer key at its default value produces the same file, byte
    ///     for byte, as a theme that states none of them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooterGeometry_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Title\n\nBody text.\n");
        const string template = "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      rule: {color: \"#444444\", thickness: 1pt RULE}\n{HEAD}      all:\n        left: {text: [\"{title}\", Second], rule: {style: single, color: \"#555555\", thickness: 1pt UNDER}ALIGN}\n        right: \"Page {page}\"\n    footer:\n      rule: {color: \"#444444\", thickness: 1pt RULE}\n{FOOT}      all: {center: {text: \"Page {page} of {pages}\"ZZ}}\n";
        Write(scratch, "none.yaml", template.Replace("UNDER", string.Empty, StringComparison.Ordinal).Replace("RULE", string.Empty, StringComparison.Ordinal).Replace("{HEAD}", string.Empty, StringComparison.Ordinal).Replace("{FOOT}", string.Empty, StringComparison.Ordinal).Replace("ALIGN", string.Empty, StringComparison.Ordinal).Replace("ZZ", string.Empty, StringComparison.Ordinal));
        Write(scratch, "restated.yaml", template.Replace("UNDER", ", offset: 2pt", StringComparison.Ordinal).Replace("RULE", ", offset: 3pt", StringComparison.Ordinal).Replace("{HEAD}", "      inset: {left: 0, right: 0pt}\n", StringComparison.Ordinal).Replace("{FOOT}", "      inset: 0\n", StringComparison.Ordinal).Replace("ALIGN", ", align: left", StringComparison.Ordinal).Replace("ZZ", ", align: center", StringComparison.Ordinal));

        // Act
        using var none = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [none.yaml]\nmetadata: {title: Guide}\n", out var noneResult);
        using var restated = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [restated.yaml]\nmetadata: {title: Guide}\n", out var restatedResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(restatedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Guide", none.AllText, StringComparison.Ordinal);
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a cover template that says <c>header: inherit</c> and <c>footer: inherit</c> shows the header and footer
    ///     of the template it inherits, while the same cover without the words keeps having none (the built-in cover has no
    ///     header or footer, and a theme that inherits the body does not change that).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CoverFurniture_InheritKeyword_ShowsHeaderAndFooterOnTheCover()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        const string theme = "printmark-theme: 1\npage-templates:\n  body:\n    header: {all: {left: \"Orchard {title}\"}}\n    footer: {all: {right: \"Lane Page {page}\"}}\n  cover:\n    inherits: body\n";
        Write(scratch, "with.yaml", theme + "    header: inherit\n    footer: inherit\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: cover, kind: cover, template: cover}\n  - {id: body, files: [a.md], template: body, start: next}\n";

        // Act
        using var with = Build(scratch, project.Replace("THEME", "with.yaml", StringComparison.Ordinal), out var withResult);
        Write(scratch, "without.yaml", theme);
        using var without = Build(scratch, project.Replace("THEME", "without.yaml", StringComparison.Ordinal), out var withoutResult);

        // Assert: the cover (page 1) shows the furniture of the body, as the second page does
        Assert.DoesNotContain(withResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(withoutResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, with.PageCount);
        Assert.Contains("Orchard Guide", with.Text(0), StringComparison.Ordinal);
        Assert.Contains("Lane Page 1", with.Text(0), StringComparison.Ordinal);
        Assert.Contains("Orchard Guide", with.Text(1), StringComparison.Ordinal);
        Assert.Empty(with.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a cover without the words has no header or footer, as before.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CoverFurniture_WithoutKeyword_StillHasNone()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\npage-templates:\n  body:\n    header: {all: {left: \"Orchard {title}\"}}\n    footer: {all: {right: \"Lane Page {page}\"}}\n  cover:\n    inherits: body\n");

        // Act
        using var pdf = Build(
            scratch,
            "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: cover, kind: cover, template: cover}\n  - {id: body, files: [a.md], template: body, start: next}\n",
            out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain("Orchard", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Lane Page", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Orchard Guide", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the table of contents can be printed without page numbers, with a connector glyph before the entries
    ///     of the chosen levels, and with a level offset of its own, while the entries stay links, and that the same theme
    ///     without those keys prints the numbers and the leader as before.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Toc_NoPageNumbersConnectorAndLevelIndent_AreApplied()
    {
        // Arrange: the same document twice; the second theme states the contents options
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n\n## Beta\n\nText.\n\n### Gamma\n\nText.\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(
            scratch,
            "listed.yaml",
            "printmark-theme: 1\nnavigation:\n  toc:\n    page-numbers: false\n    connector: {glyph: \"└\", color: \"#2F6B3A\", levels: [2, 3]}\nstyles:\n  toc-2: {indent: 30}\n  toc-3: {indent: 60}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var listed = Build(scratch, project.Replace("THEME", "listed.yaml", StringComparison.Ordinal), out var listedResult);

        // Assert: the plain contents end every entry with a leader and the page; the other has neither
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(listedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Matches(@"Alpha\W*\.\W*2$", plain.Lines(0).Single(l => l.Text.StartsWith("Alpha", StringComparison.Ordinal)).Text);
        Assert.Equal("Alpha", listed.Lines(0).Single(l => l.Text.Contains("Alpha", StringComparison.Ordinal)).Text);

        // The connector stands before the entries of levels 2 and 3, and the entries are offset as the levels say
        var beta = listed.Lines(0).Single(l => l.Text.Contains("Beta", StringComparison.Ordinal));
        var gamma = listed.Lines(0).Single(l => l.Text.Contains("Gamma", StringComparison.Ordinal));
        Assert.Equal("└ Beta", beta.Text);
        Assert.Equal("└ Gamma", gamma.Text);
        Assert.Equal(72 + 30, beta.Left, 1.5);
        Assert.Equal(72 + 60, gamma.Left, 1.5);

        // The entries are still one link each
        Assert.Equal(3, listed.Links(0).Count);
        Assert.Empty(listed.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a part with <c>toc: false</c> keeps its headings out of the contents (a revision history, a
    ///     signatories part, and a content part), while the part keeps its place in the outline of the file, and that a
    ///     part without the key stays listed.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Toc_PartToc_False_OmitsRevisionHistory()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n");
        Write(scratch, "b.md", "# Appendix Note\n\nText.\n");
        const string project = "printmark: 1\nmetadata:\n  title: Guide\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n  approver:\n    - {name: Person One, role: Lead}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n  - {id: note, files: [b.md], start: next, toc: SWITCH}\n  - {id: sign, kind: signatories, start: next, toc: SWITCH}\n  - {id: rev, kind: revisions, start: next, toc: SWITCH}\n";

        // Act
        using var listed = Build(scratch, project.Replace("SWITCH", "true", StringComparison.Ordinal), out var listedResult);
        using var hidden = Build(scratch, project.Replace("SWITCH", "false", StringComparison.Ordinal), out var hiddenResult);

        // Assert: with the key true every heading is in the contents; with false only the first content part is
        Assert.DoesNotContain(listedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(hiddenResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var shown = listed.Text(0);
        Assert.Contains("Alpha", shown, StringComparison.Ordinal);
        Assert.Contains("Appendix Note", shown, StringComparison.Ordinal);
        Assert.Contains("Revision History", shown, StringComparison.Ordinal);
        var omitted = hidden.Text(0);
        Assert.Contains("Alpha", omitted, StringComparison.Ordinal);
        Assert.DoesNotContain("Appendix Note", omitted, StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", omitted, StringComparison.Ordinal);
        Assert.Single(hidden.Links(0));

        // The parts are still in the file and in its outline
        Assert.Contains("First release.", hidden.AllText, StringComparison.Ordinal);
        var titles = hidden.Document.Outline.Descendants().Select(item => item.Title).ToList();
        Assert.Contains("Appendix Note", titles);
        Assert.Contains("Revision History", titles);
        Assert.Empty(hidden.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a theme that states the new contents keys at their default values produces the same file, byte for
    ///     byte, as a theme that states none of them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Toc_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n\n## Beta\n\nText.\n\n### Gamma\n\nText.\n\nTable: Sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n```mermaid {caption=\"The flow\"}\ngraph LR\n  A --> B\n```\n");
        Write(scratch, "none.yaml", "printmark-theme: 1\n");
        Write(
            scratch,
            "restated.yaml",
            "printmark-theme: 1\nnavigation:\n  toc: {page-numbers: true, connector: none}\nstyles:\n  body: {text-transform: none}\n  h1: {text-transform: none}\n  toc-1: {text-transform: none, indent: 0}\n  toc-2: {indent: 14}\n  toc-3: {indent: 28}\n  table: {text-transform: none}\n  caption: {text-transform: none}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: lof, kind: list-of-figures, title: Figures, start: next}\n  - {id: lot, kind: list-of-tables, title: Tables, start: next}\n  - {id: body, files: [a.md], start: next, toc: true}\n  - {id: rev, kind: revisions, start: next, toc: true}\n";

        // Act
        using var none = Build(scratch, project.Replace("THEME", "none.yaml", StringComparison.Ordinal), out var noneResult);
        using var restated = Build(scratch, project.Replace("THEME", "restated.yaml", StringComparison.Ordinal), out var restatedResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(restatedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Beta", none.Text(0), StringComparison.Ordinal);
        Assert.Contains("Figure 1: The flow", none.Text(1), StringComparison.Ordinal);
        Assert.Contains("Table 1: Sizes", none.Text(2), StringComparison.Ordinal);
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that switches page numbers off also prints the lists of figures and tables without page
    ///     labels and leaders, wraps a long entry over lines that carry neither, keeps every entry a link to its caption,
    ///     and draws the connector on the contents only, while the same document with the built-in look ends every entry
    ///     with a leader and the label.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Toc_NoPageNumbersAndConnector_ApplyToContentsAndListsOfFiguresAndTables()
    {
        // Arrange: a heading structure, a figure and a table with captions that are long enough to wrap in a list
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(
            scratch,
            "a.md",
            "# Alpha\n\nText.\n\n## Beta\n\nText.\n\n```mermaid {caption=\"The flow of fruit through the packing house and onward to the cold store for the winter months and the long road back to the orchard in spring when the buds open\"}\ngraph LR\n  A --> B\n```\n\n"
            + "Table: Apple sizes by variety and the long measured weights that the packing house recorded each autumn for every orchard on the estate and all of the neighboring farms\n\n| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "listed.yaml", "printmark-theme: 1\nnavigation:\n  toc:\n    page-numbers: false\n    connector: {glyph: \"└\", color: \"#2F6B3A\", levels: [2]}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: lof, kind: list-of-figures, title: Figures, start: next}\n  - {id: lot, kind: list-of-tables, title: Tables, start: next}\n  - {id: body, files: [a.md], start: next}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var listed = Build(scratch, project.Replace("THEME", "listed.yaml", StringComparison.Ordinal), out var listedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(listedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        static List<ReadLine> Entries(PdfReadback pdf, int page) => [.. pdf.Lines(page).Where(l => l.Top > 70 && l.Bottom < 700)];

        foreach (var (page, caption) in new[] { (1, "open"), (2, "farms") })
        {
            // The built-in look ends the wrapped entry with a leader and the label of the page of the body (page 4)
            Assert.Matches(@"\.\s*4$", Entries(plain, page)[^1].Text);

            // Without page numbers the entry has the same text on lines that end with the last word, and no leader
            var lines = Entries(listed, page).Skip(1).ToList();
            Assert.True(lines.Count >= 2, "the long entry wraps");
            Assert.EndsWith(caption, lines[^1].Text, StringComparison.Ordinal);
            Assert.All(lines, line => Assert.DoesNotMatch(@"\.\s*\.|\d$", line.Text));
            Assert.DoesNotContain("└", listed.Text(page), StringComparison.Ordinal);

            // The entry is a link (every line of it) to the page that shows its caption
            var links = listed.Links(page);
            Assert.NotEmpty(links);
            Assert.All(links, link =>
            {
                var destination = DestinationOf(link);
                Assert.True(destination.IsResolved);
                Assert.Equal(3, destination.PageIndex);
            });
        }

        // Assert: the contents lose their leaders and labels, gain the glyph at level 2, and every entry is a link to its heading
        var contents = Entries(listed, 0).Select(l => l.Text).ToList();
        Assert.Equal(["Contents", "Alpha", "└ Beta"], contents);
        Assert.Equal(2, listed.Links(0).Count);
        Assert.Matches(@"Beta(\s*\.)+\s*4", plain.FoldedText(0));
        Assert.Empty(listed.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a part with <c>toc: false</c> that holds a captioned table and figure stays out of the contents but
    ///     keeps its entries in the lists of figures and tables, with the same text as when the part is listed, keeps its
    ///     heading as a destination (a link from another file reaches it), and keeps its outline entry.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Toc_PartToc_False_KeepsFiguresTablesLinksAndOutline()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nSee [the note](b.md) for the sizes.\n");
        Write(scratch, "b.md", "# Appendix Note\n\nSizes follow.\n\nTable: Hidden sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n```mermaid {caption=\"Hidden flow\"}\ngraph LR\n  A --> B\n```\n");
        const string project = "printmark: 1\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: lof, kind: list-of-figures, title: Figures, start: next}\n  - {id: lot, kind: list-of-tables, title: Tables, start: next}\n  - {id: body, files: [a.md], start: next}\n  - {id: note, files: [b.md], start: next, toc: SWITCH}\n";

        // Act
        using var listed = Build(scratch, project.Replace("SWITCH", "true", StringComparison.Ordinal), out var listedResult);
        using var hidden = Build(scratch, project.Replace("SWITCH", "false", StringComparison.Ordinal), out var hiddenResult);

        // Assert: the heading is out of the contents only
        Assert.DoesNotContain(listedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(hiddenResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Appendix Note", listed.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Appendix Note", hidden.Text(0), StringComparison.Ordinal);
        Assert.Contains("Alpha", hidden.Text(0), StringComparison.Ordinal);

        // Assert: both lists keep the entries of the excluded part, as they have them when it is listed, and link to the captions
        foreach (var (page, entry) in new[] { (1, "Figure 1: Hidden flow"), (2, "Table 1: Hidden sizes") })
        {
            Assert.Contains(entry, hidden.FoldedText(page), StringComparison.Ordinal);
            Assert.Equal(listed.FoldedText(page), hidden.FoldedText(page));
            var destination = DestinationOf(Assert.Single(hidden.Links(page)));
            Assert.True(destination.IsResolved);
            Assert.Contains(entry, hidden.FoldedText(destination.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        }

        // Assert: the link of another file reaches the excluded heading, and the outline still lists it
        var link = DestinationOf(Assert.Single(hidden.Links(3)));
        Assert.True(link.IsResolved);
        Assert.Contains("Appendix Note", hidden.FoldedText(link.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        Assert.Contains("Appendix Note", hidden.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Empty(hidden.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>text-transform: uppercase</c> reaches what is drawn and what is extracted in headings, contents
    ///     entries and title, running header text, and table cells and captions, while paragraphs, the outline, and the
    ///     numbers keep what was written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextTransform_Uppercase_AppliesToHeadingsContentsFurnitureAndCells()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Orchard Notes\n\nMixed Case body.\n\nTable: Apple sizes\n\n| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n");
        Write(
            scratch,
            "t.yaml",
            "printmark-theme: 1\nstyles:\n  h1: {text-transform: uppercase}\n  toc-title: {text-transform: uppercase}\n  toc-1: {text-transform: uppercase}\n  furn: {text-transform: uppercase}\n  table: {text-transform: uppercase}\n  caption: {text-transform: uppercase}\n"
            + "page-templates:\n  default:\n    header: {all: {left: \"Orchard {title}\"}}\n");

        // Act
        using var pdf = Build(
            scratch,
            "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n",
            out var result);

        // Assert: the transformed texts are drawn in capitals, the paragraph is not
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var contents = pdf.Text(0);
        Assert.Contains("CONTENTS", contents, StringComparison.Ordinal);
        Assert.Contains("ORCHARD NOTES", contents, StringComparison.Ordinal);
        var body = pdf.Text(1);
        Assert.Contains("ORCHARD GUIDE", body, StringComparison.Ordinal);
        Assert.Contains("ORCHARD NOTES", body, StringComparison.Ordinal);
        Assert.Contains("Mixed Case body.", body, StringComparison.Ordinal);
        Assert.Contains("APPLE SIZES", body, StringComparison.Ordinal);
        Assert.Contains("PIPPIN", body, StringComparison.Ordinal);
        Assert.Contains("FRUIT", body, StringComparison.Ordinal);

        // The outline keeps the heading as written, and the structure holds the capitals that are drawn
        Assert.Contains("Orchard Notes", pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Contains(pdf.Elements, e => e.Type == "H1" && e.Text == "ORCHARD NOTES");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> on the body style reaches the paragraphs with their inline text (emphasis,
    ///     strong text, code spans, and the text of a link) and the items of a list, in capitals or in lower case, in what
    ///     is drawn and in what is tagged, while a code block, the digits, the list marker, and a heading of a style
    ///     that states no transform are drawn as written.
    /// </summary>
    [Theory]
    [InlineData("uppercase", "MIXED CASE BODY WITH EMPHASIS, STRONG, CODE SPAN, AND A LINK IN 12 ROWS.", "FIRST ITEM")]
    [InlineData("lowercase", "mixed case body with emphasis, strong, code span, and a link in 12 rows.", "first item")]
    public void PrintMarkLibrary_TextTransform_ParagraphsInlineAndCodeSpans_FollowTheStyleButNotCodeBlocks(string transform, string paragraph, string item)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Orchard Notes\n\nMixed Case body with *emphasis*, **strong**, `code Span`, and [a link](https://example.com/x) in 12 rows.\n\n1. First Item\n\n```text\nlet Orchard = 1\n```\n");
        Write(scratch, "t.yaml", $"printmark-theme: 1\nstyles:\n  body: {{text-transform: {transform}}}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n", out var result);

        // Assert: the paragraph and its inline text, the list item, and the structure that is tagged
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedText(0);
        Assert.Contains(paragraph, text, StringComparison.Ordinal);
        Assert.Contains(item, text, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "P" && e.Text.Contains(paragraph, StringComparison.Ordinal));
        Assert.Single(pdf.Links(0));

        // Assert: what is not transformed stays as written
        Assert.Contains("let Orchard = 1", text, StringComparison.Ordinal);
        Assert.Contains("1.", text, StringComparison.Ordinal);
        Assert.Contains("Orchard Notes", text, StringComparison.Ordinal);
        Assert.Contains("Orchard Notes", pdf.Document.Outline.Descendants().Select(entry => entry.Title));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>text-transform: lowercase</c> on the heading, contents, and furniture styles reaches the heading,
    ///     the title and entries of the contents, the text of a header and a footer and of a text layer after their fields
    ///     are expanded, and that the page labels of the contents entries, the page labels of the file, and the titles of
    ///     the outline are as written (upper-case Roman numerals, a prefix with letters, and a mixed-case title).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextTransform_Lowercase_AppliesToFurnitureAndTextLayerButNotLabelsOrOutline()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Orchard Notes\n\nText.\n");
        Write(
            scratch,
            "t.yaml",
            "printmark-theme: 1\nstyles:\n  h1: {text-transform: lowercase}\n  toc-title: {text-transform: lowercase}\n  toc-1: {text-transform: lowercase}\n  furn: {text-transform: lowercase}\n"
            + "page-templates:\n  default:\n    header: {all: {left: \"Orchard {title}\"}}\n    footer: {all: {left: \"Rev {docrev} Of {title}\", center: none, right: none}}\n    layers:\n      - {id: q, kind: text, box: {left: 72, width: 300, top: 600, height: 20}, text: \"Quiet Lane {title}\"}\n");

        // Act
        using var pdf = Build(
            scratch,
            "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: Guide, docrev: B7}\npage-runs:\n  front: {style: upper-roman}\n  main: {style: upper-alpha, prefix: \"App-\", start: 1}\n"
            + "parts:\n  - {id: contents, kind: toc, title: Contents, run: front}\n  - {id: body, files: [a.md], start: next, run: main}\n",
            out var result);

        // Assert: the contents and the body page, in lower case where the styles say so
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var contents = pdf.FoldedText(0);
        Assert.Contains("contents", contents, StringComparison.Ordinal);
        Assert.Contains("orchard notes", contents, StringComparison.Ordinal);
        Assert.DoesNotContain("Contents", contents, StringComparison.Ordinal);
        var body = pdf.FoldedText(1);
        Assert.Contains("orchard notes", body, StringComparison.Ordinal);
        Assert.Contains("orchard guide", body, StringComparison.Ordinal);
        Assert.Contains("rev b7 of guide", body, StringComparison.Ordinal);
        Assert.Contains("quiet lane guide", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Orchard", body, StringComparison.Ordinal);

        // Assert: the label that the contents print for the heading, the labels of the file, and the outline are as written
        Assert.Matches(@"orchard notes(\s*\.)+\s*App-A", contents);
        Assert.Equal("I,App-A", Labels(pdf));
        Assert.Contains("Orchard Notes", pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Contains(pdf.Elements, e => e.Type == "H1" && e.Text == "orchard notes");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> on the table style reaches the column headers of the table of the signatories
    ///     and the cells and header of the table of the revisions, while the data of the signers and the group heading are
    ///     as written, and that a table style without the key draws them as written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextTransform_SignatoryAndRevisionTables_FollowTheTableStyle()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "upper.yaml", "printmark-theme: 1\nstyles:\n  table: {text-transform: uppercase}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata:\n  title: Guide\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n  approver:\n    - {name: Person One, role: Lead}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n  - {id: rev, kind: revisions, start: next}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var upper = Build(scratch, project.Replace("THEME", "upper.yaml", StringComparison.Ordinal), out var upperResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(upperResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Name", plain.FoldedText(1), StringComparison.Ordinal);
        var signatures = upper.FoldedText(1);
        Assert.Contains("NAME", signatures, StringComparison.Ordinal);
        Assert.Contains("ROLE", signatures, StringComparison.Ordinal);
        Assert.Contains("Person One", signatures, StringComparison.Ordinal);
        Assert.DoesNotContain("PERSON ONE", signatures, StringComparison.Ordinal);
        Assert.Contains("Approvers", signatures, StringComparison.Ordinal);
        Assert.Contains("REVISION DATE DESCRIPTION AUTHOR", upper.FoldedText(2), StringComparison.Ordinal);
        Assert.Contains("FIRST RELEASE.", upper.FoldedText(2), StringComparison.Ordinal);
        Assert.Contains("First release.", plain.FoldedText(2), StringComparison.Ordinal);
        Assert.Empty(upper.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a document that states no <c>text-transform</c> anywhere is drawn as written (the style that is not
    ///     stated is not changed), in the headings, the paragraphs, the contents, the furniture, and the tables.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextTransform_NotStated_DrawsEveryStyleAsWritten()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Orchard Notes\n\nMixed Case body.\n\nTable: Apple sizes\n\n| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    header: {all: {left: \"Orchard {title}\"}}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Contents", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Orchard Notes", pdf.Text(0), StringComparison.Ordinal);
        foreach (var written in new[] { "Orchard Guide", "Orchard Notes", "Mixed Case body.", "Apple sizes", "Pippin", "Fruit" })
        {
            Assert.Contains(written, pdf.Text(1), StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the code style does not take <c>text-transform</c>: the key is an unknown-key warning with its line,
    ///     and the code is drawn as written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextTransform_Code_IsNotTransformed()
    {
        // Arrange: a theme that asks for capitals on the code style, and code with lower case letters
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "```text\nlet orchard = 1\n```\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\nstyles:\n  code: {text-transform: uppercase}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n", out var result);

        // Assert
        var unknown = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal(3, unknown.Line);
        Assert.Contains("text-transform", unknown.Message, StringComparison.Ordinal);
        Assert.Contains("let orchard = 1", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("ORCHARD", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the constants of a theme reach every field of the page: the cells of a header and a footer, a text
    ///     layer, a watermark, the source of an image layer, and the condition of a layer (a layer whose condition reads a
    ///     constant that is set is drawn; one whose condition reads a constant that is not defined, with an empty default,
    ///     is not).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ThemeConstants_ReachFurnitureLayersWatermarkImagesAndConditions()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "wide.png"), TestImages.Png(40, 20));
        File.WriteAllBytes(Path.Join(scratch.Path, "tall.png"), TestImages.Png(20, 40));
        Write(
            scratch,
            "t.yaml",
            "printmark-theme: 1\nconstants: {pn: OI-7, mark: WATERMARK-X, logo: tall, show: yes}\npage-templates:\n  default:\n"
            + "    header: {all: {left: \"Head {theme.pn}\"}}\n    footer: {all: {right: \"Foot {theme.pn}\"}}\n    layers:\n"
            + "      - {id: logo, kind: image, src: \"{theme.logo}.png\", fit: contain, box: {left: 72, top: 100, width: 100, height: 100}}\n"
            + "      - {id: mark, kind: watermark, text: \"{theme.mark}\"}\n"
            + "      - {id: on, kind: text, when: \"{theme.show}\", text: \"Layer {theme.pn} on\", box: {left: 72, top: 300, width: 300, height: 40}}\n"
            + "      - {id: off, kind: text, when: \"{theme.absent|}\", text: \"Layer {theme.pn} off\", box: {left: 72, top: 400, width: 300, height: 40}}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedText(0);
        Assert.Contains("Head OI-7", text, StringComparison.Ordinal);
        Assert.Contains("Foot OI-7", text, StringComparison.Ordinal);
        Assert.Contains("WATERMARK-X", text, StringComparison.Ordinal);
        Assert.Contains("Layer OI-7 on", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Layer OI-7 off", text, StringComparison.Ordinal);

        // Assert: the picture that the constant names (20 x 40, contained in a square box of 100 points) is drawn
        var operations = pdf.Document.Pages[0].GetContentOperations().ToList();
        var drawn = operations.FindIndex(o => o.Operator == "Do");
        Assert.True(drawn > 0, "the page draws the image");
        var numbers = Regex.Matches(operations.Take(drawn).Last(o => o.Operator == "cm").ToString(), @"-?\d+(\.\d+)?", RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))
            .ToArray();
        Assert.Equal((50.0, 100.0), (Math.Round(numbers[0], 1), Math.Round(numbers[3], 1)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the output name of a project reads the constants of the theme: those of the theme file, those
    ///     that the overrides of the project change, and not the metadata of the document, which holds the same names.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ThemeConstants_OutputName_ReadsConstantsAndNotMetadata()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntheme: {site: FRONT-MATTER}\n---\nBody text.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\nconstants: {site: Plant-A, rev: B}\n");
        const string common = "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\noutput: \"{title}-{theme.site}-{theme.rev}.pdf\"\n";
        const string metadata = "metadata: {title: Doc, theme: {site: FROM-PROJECT}, site: FROM-PROJECT}\n";
        Write(scratch, "plain.yaml", common + metadata);
        Write(scratch, "changed.yaml", common + "overrides: {constants: {rev: C}}\n" + metadata);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var plain = PrintMarkProject.Load(scope, "plain.yaml", null, TestContext.Current.CancellationToken);
        var changed = PrintMarkProject.Load(scope, "changed.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(plain.HasErrors);
        Assert.Equal("Doc-Plant-A-B.pdf", plain.ResolvedOutputPath);
        Assert.Equal("Doc-Plant-A-C.pdf", changed.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that a cover page and a body page of a project differ in their furniture: the page template of the cover
    ///     defines none and the body pages carry the running header and the footer, with the cover counted as page 1.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooter_CoverTemplate_HasNoFurnitureAndBodyKeepsIt()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nmetadata: {title: Guide}\nparts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [a.md]}\n", out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.DoesNotContain("Guide", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Page 1", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Guide", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a contents part follows the depth, the leader, and the title of the theme: with the built-in theme
    ///     the contents lists three levels with dot leaders, and with a theme that asks for one level and dashes it lists
    ///     only the chapters with dash leaders.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableOfContents_ThemeDepthAndLeader_ConfigureTheAppearance()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\ntext\n\n## Alpha One\n\ntext\n\n# Beta\n\ntext\n");
        const string Parts = "parts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n";
        Write(scratch, "default.yaml", "printmark: 1\n" + Parts);
        Write(scratch, "themed.yaml", "printmark: 1\n" + Parts + "overrides:\n  navigation:\n    toc: {depth: 1, leader: \"-\"}\n");

        // Act
        using var builtIn = CompileProject(scratch, "default.yaml", out _);
        using var themed = CompileProject(scratch, "themed.yaml", out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var defaults = builtIn.FoldedText(0);
        Assert.Matches(@"Alpha(\s*\.){5,}", defaults);
        Assert.Contains("Alpha One", defaults, StringComparison.Ordinal);
        var chosen = themed.FoldedText(0);
        Assert.Matches(@"Alpha(\s*-){5,}", chosen);
        Assert.Matches(@"Beta(\s*-){5,}", chosen);
        Assert.DoesNotContain("Alpha One", chosen, StringComparison.Ordinal);
        Assert.DoesNotContain(". . . .", chosen, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the captions of figures and tables are named destinations too: the lists of figures and tables link
    ///     to them, and each link goes to the page that holds its caption.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Bookmarks_CaptionDestinations_AreReachedFromTheLists()
    {
        // Arrange: lists first, then a body with filler so that the figure and the table are on later pages
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var filler = string.Join("\n\n", Enumerable.Range(0, 30).Select(i => string.Join(' ', Enumerable.Repeat("filler", 60))));
        Write(scratch, "a.md", $"# Doc\n\n{filler}\n\n```mermaid {{caption=\"The flow\"}}\ngraph LR\n  A --> B\n```\n\n{filler}\n\nTable: The sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            parts:
              - {id: lof, kind: list-of-figures, title: Figures}
              - {id: lot, kind: list-of-tables, title: Tables, start: next}
              - {id: body, files: [a.md], start: next}
            """, out var result, new CompileOptions());

        // Assert: one link in each list, to a resolved destination of its caption, on the page that shows the caption
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var figure = Assert.IsType<PdfGoToAction>(Assert.Single(pdf.Links(0)).Action).Destination;
        var table = Assert.IsType<PdfGoToAction>(Assert.Single(pdf.Links(1)).Action).Destination;
        Assert.NotNull(figure);
        Assert.NotNull(table);
        Assert.True(figure.IsResolved);
        Assert.True(table.IsResolved);
        Assert.Contains("Figure 1: The flow", pdf.FoldedText(figure.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        Assert.Contains("Table 1: The sizes", pdf.FoldedText(table.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        Assert.NotEqual(figure.PageIndex, table.PageIndex);
    }

    /// <summary>
    ///     Proves that the metadata file sits between the front matter and the project: it wins over the front matter of the
    ///     Markdown file, and the metadata of the project wins over it, for the header and for the file properties.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MetadataLayers_MetadataFile_WinsOverFrontMatterAndLosesToTheProject()
    {
        // Arrange: three keys, each set at the levels that the name says
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntitle: Front Title\ndocnumber: FRONT\nauthor: Front Author\n---\n# Heading\n\nText.\n");
        Write(scratch, "m.yaml", "docnumber: FILE\nauthor: File Author\n");

        // Act
        using var pdf = Build(scratch, """
            printmark: 1
            files: [a.md]
            metadata-files: [m.yaml]
            metadata: {author: Project Author}
            overrides:
              page-templates: {default: {header: {all: {left: "{title}|{docnumber}|{author}"}}}}
            """, out var result);

        // Assert: the title only has the front matter, the number is the metadata file's, the author is the project's
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Matches(@"Front Title\|FILE\|Project Author", pdf.FoldedText(0));
        Assert.Equal("Front Title", pdf.Document.Info.Title);
        Assert.Equal("Project Author", pdf.Document.Info.Author);
    }

    /// <summary>
    ///     Proves that a project with a part of every kind (cover, contents, lists, body, signatories, revision history,
    ///     and back cover), with page runs, a theme, and an output name, compiles to one file in the listed order, with the
    ///     labels of the runs and every generated part in it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ProjectFile_PartOfEveryKindWithRunsAndTheme_CompileInOrder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nBody text.\n\n```mermaid {caption=\"The flow\"}\ngraph LR\n  A --> B\n```\n\nTable: The sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    footer: {all: {center: \"Theme {page}\"}}\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            output: "out/{title}.pdf"
            theme: [t.yaml]
            page-runs:
              front: {style: lower-roman}
              main: {style: arabic, start: 1}
            metadata:
              title: Handbook
              revisions:
                - {version: "1.0", date: 2026-01-02, description: First release., author: Ann}
              approver:
                - {name: Person One, role: Lead}
            parts:
              - {id: cover, kind: cover, run: front}
              - {id: contents, kind: toc, title: Contents, run: front, start: next}
              - {id: figures, kind: list-of-figures, title: Figures, run: front, start: next}
              - {id: tables, kind: list-of-tables, title: Tables, run: front, start: next}
              - {id: body, files: [a.md], start: next}
              - {id: sign, kind: signatories, start: next}
              - {id: rev, kind: revisions, start: next}
              - {id: back, kind: back-cover}
            """);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var result = new PrintMarkCompiler(Uncompressed).Compile(project, scope);

        // Assert: the file is named from the metadata and has the eight pages in the listed order
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        using var pdf = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "out", "Handbook.pdf")));
        Assert.Equal(8, pdf.PageCount);
        Assert.Equal("i,ii,iii,iv,1,2,3,4", Labels(pdf));
        Assert.Equal(string.Empty, pdf.Text(0).Trim());
        Assert.Contains("Contents", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Alpha", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Figure 1: The flow", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Table 1: The sizes", pdf.Text(3), StringComparison.Ordinal);
        Assert.Contains("Body text.", pdf.Text(4), StringComparison.Ordinal);
        Assert.Contains("Theme 1", pdf.Text(4), StringComparison.Ordinal);
        Assert.Contains("Person One", pdf.Text(5), StringComparison.Ordinal);
        Assert.Contains("First release.", pdf.Text(6), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(7).Trim());
        Assert.Equal("Handbook", pdf.Document.Info.Title);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a back-cover part is the last page of the document and carries no running header and no footer, and
    ///     that the project loads it like any other part.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ProjectFile_BackCover_IsTheLastPageWithoutFurniture()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nmetadata: {title: Guide}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: back, kind: back-cover}\n", out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Page 1 of 2", pdf.Text(0), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(1).Trim());
    }

    /// <summary>
    ///     Proves that a code line with spaces that is longer than the content width is wrapped at its spaces, so that every
    ///     word stays whole, and that the rows after the first continue under a hanging indent.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_LongLineWithSpaces_WrapsAtSpacesUnderAHangingIndent()
    {
        // Arrange: a command with many words, much wider than the page
        var words = Enumerable.Range(0, 40).Select(i => $"word{i:00}").ToList();
        var line = "run " + string.Join(' ', words);

        // Act
        using var pdf = Compile($"```\n{line}\n```\n", out _);

        // Assert: several rows, every word whole, the text complete, and the later rows start right of the first one
        var rows = pdf.Lines(0).Where(l => l.FontName.Contains("Mono", StringComparison.Ordinal)).ToList();
        Assert.True(rows.Count > 1, "The long line must wrap onto several rows");
        Assert.All(rows, row => Assert.All(row.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries), word => Assert.Matches(@"^(run|word\d\d)$", word)));
        Assert.Equal(line, string.Join(' ', rows.Select(r => r.Text.Trim())));
        Assert.All(rows.Skip(1), row => Assert.True(row.Left > rows[0].Left, $"row '{row.Text}' at {row.Left} is not indented against {rows[0].Left}"));
    }

    /// <summary>
    ///     Proves that a word that is wider than the content width is cut between characters at the content edge, so that no
    ///     character is lost and no row runs past the margin.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_WordWiderThanThePage_IsCutBetweenCharacters()
    {
        // Arrange: one word of 200 characters
        var word = string.Concat(Enumerable.Range(0, 20).Select(i => $"abcdefghi{i % 10}"));

        // Act
        using var pdf = Compile($"```\n{word}\n```\n", out _);

        // Assert
        var rows = pdf.Lines(0).Where(l => l.FontName.Contains("Mono", StringComparison.Ordinal)).ToList();
        Assert.True(rows.Count > 1);
        Assert.Equal(word, string.Concat(rows.Select(r => r.Text)));
        Assert.All(rows, row => Assert.True(row.Right <= 612 - 72 + 1.5, $"row ends at {row.Right}"));
    }

    /// <summary>
    ///     Proves that a picture at a remote address is never fetched: it is reported as a warning with the file and the line,
    ///     and its alternative text is printed in its place.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PictureProblems_RemotePicture_IsNeverFetchedAndReported()
    {
        // Arrange
        const string Markdown = "# Guide\n\n![Remote chart](https://example.invalid/chart.png)\n";

        // Act
        using var pdf = Compile([new MarkdownSource("guide.md", Markdown)], new CompileOptions(), out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, "guide.md", 3), (warning.Severity, warning.Source, warning.Line));
        Assert.Contains("Remote chart", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("/Subtype /Image", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a diagram that cannot be drawn is reported as a warning with its place, and that its source is shown
    ///     as code instead of being hidden.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Diagrams_FailingDiagram_ShowsItsSourceAndReports()
    {
        // Arrange: a Mermaid fence whose text is not a diagram
        const string Markdown = "# Flow\n\n```mermaid\nthis is @@ not a diagram\n```\n";

        // Act
        using var pdf = Compile([new MarkdownSource("flow.md", Markdown)], new CompileOptions(), out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning);
        Assert.Equal(("flow.md", 3), (warning.Source, warning.Line));
        Assert.Contains("this is @@ not a diagram", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Type == "Figure");
    }

    /// <summary>
    ///     Proves that the attributes of a code fence reach the file: a font size changes the size of the code, a
    ///     highlighted line adds a filled box behind that line, and switching wrapping off keeps a long line in one row.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeFenceOptions_FontSizeWrappingAndHighlightedLines_ReachThePdf()
    {
        // Arrange: a line that is a little wider than the page, so that switching wrapping off can shrink it to fit
        var longLine = "x = " + string.Concat(Enumerable.Range(0, 11).Select(i => $"item{i:00}, "));
        string Fence(string attributes) => $"```{{{attributes}}}\nfirst\nsecond\n{longLine}\n```\n";

        // Act
        using var plain = Compile(Fence(".txt"), out _);
        using var small = Compile(Fence(".txt font-size=7"), out _);
        using var marked = Compile(Fence(".txt highlight=2"), out _);
        using var unwrapped = Compile(Fence(".txt wrap=false"), out _);

        // Assert
        static List<ReadLine> Rows(PdfReadback pdf) => pdf.Lines(0).Where(l => l.FontName.Contains("Mono", StringComparison.Ordinal)).ToList();
        Assert.True(Rows(small).All(row => row.FontSize < Rows(plain)[0].FontSize), "the code is set in the smaller size");
        Assert.Equal(7, Rows(small)[0].FontSize, 0.01);
        Assert.True(marked.Rectangles(0).Count > plain.Rectangles(0).Count, "the highlighted line has a box of its own");
        Assert.True(Rows(plain).Count > 3, "by default the long line wraps onto more rows");
        Assert.Equal(3, Rows(unwrapped).Count);
        Assert.True(Rows(unwrapped)[2].FontSize < Rows(plain)[0].FontSize, "the text is shrunk to keep the line in one row");
    }

    /// <summary>
    ///     Proves that a theme can draw a table with the frame and the lines between the columns only (no line between the
    ///     rows), and give the frame a color of its own, while the default table keeps its lines between rows.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_VerticalBordersAndOuterColor_DrawFrameAndColumnLines()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "| Plant | Height | Bloom |\n|---|---|---|\n| Apple | 4 m | May |\n| Pear | 5 m | April |\n| Plum | 3 m | March |\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "vertical.yaml", "printmark-theme: 1\nstyles:\n  table: {borders: vertical}\n");
        Write(scratch, "framed.yaml", "printmark-theme: 1\nstyles:\n  table: {borders: vertical, outer-border-color: \"#B3261E\"}\n");
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var vertical = Build(scratch, project.Replace("THEME", "vertical.yaml", StringComparison.Ordinal), out var verticalResult);
        using var framed = Build(scratch, project.Replace("THEME", "framed.yaml", StringComparison.Ordinal), out var framedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(verticalResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(framedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        static int Columns(PdfReadback pdf) => pdf.Rectangles(0).Count(r => r.Width < 2 && r.Height > 5);
        static int Rows(PdfReadback pdf) => pdf.Rectangles(0).Count(r => r.Height < 2 && r.Width > 100);

        // The default has a line along the top, under the header, between the three body rows, and along the bottom
        Assert.Equal((0, 5), (Columns(plain), Rows(plain)));

        // The vertical mode keeps the top, the line under the header, and the bottom, and draws the frame and two column lines on all four rows
        Assert.Equal((4 * 4, 3), (Columns(vertical), Rows(vertical)));
        Assert.Equal((Columns(vertical), Rows(vertical)), (Columns(framed), Rows(framed)));

        // The frame color is one more color on the page
        Assert.Equal(FillColors(vertical) + 1, FillColors(framed));
        Assert.Empty(framed.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a theme can align the text of table cells at the middle or the bottom of their row, pad each side
    ///     separately, start the stripes at the first body row, and make the table a share of the content width.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_ValignPaddingStripeStartAndWidth_ArePlaced()
    {
        // Arrange: a tall second cell next to a short first one
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(
            scratch,
            "a.md",
            "| Item | Notes |\n|--------------------|------------------------------------------------------------|\n| Cedar | Prune lightly each winter, mulch the base well in spring, and water deeply through the dry weeks of late summer so the roots stay strong. |\n| Maple | Short. |\n");
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        foreach (var valign in new[] { "top", "middle", "bottom" })
        {
            Write(scratch, $"{valign}.yaml", $"printmark-theme: 1\nstyles:\n  table: {{valign: {valign}, padding: [2, 4, 6, 8], stripe-start: odd, width: 50%}}\n");
        }

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var top = Build(scratch, project.Replace("THEME", "top.yaml", StringComparison.Ordinal), out var topResult);
        using var middle = Build(scratch, project.Replace("THEME", "middle.yaml", StringComparison.Ordinal), out var middleResult);
        using var bottom = Build(scratch, project.Replace("THEME", "bottom.yaml", StringComparison.Ordinal), out var bottomResult);

        // Assert
        foreach (var result in new[] { plainResult, topResult, middleResult, bottomResult })
        {
            Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        }

        static double Foot(PdfReadback pdf, string text) => FootOf(pdf, 0, text);
        static List<double> NoteFeet(PdfReadback pdf) =>
            [.. FeetRightOf(pdf, 0, 120).Where(y => y > Foot(pdf, "Notes") + 1 && y < Foot(pdf, "Maple") - 1)];
        static bool Shaded(PdfReadback pdf, double foot) => pdf.Rectangles(0).Any(r => r.Height > 8 && r.Width > 200 && r.Top < foot && foot < r.Top + r.Height);

        // The table takes half the content width, or all of it
        Assert.Equal(468, plain.Rectangles(0).Where(r => r.Height > 8).Max(r => r.Width), 0.5);
        Assert.Equal(234, top.Rectangles(0).Where(r => r.Height > 8).Max(r => r.Width), 0.5);

        // The left padding puts the first column at 8 points, where the default table has 5
        Assert.Equal(72 + 8, Extent(top, 0, "Cedar").Left, 1.0);
        Assert.Equal(72 + 5, Extent(plain, 0, "Cedar").Left, 1.0);

        // The short cell is at the top, in the middle, or at the bottom of the lines of the tall cell next to it
        var notes = NoteFeet(top);
        Assert.True(notes.Count >= 4, $"{notes.Count} lines");
        var span = notes[^1] - notes[0];
        Assert.Equal(notes[0], Foot(top, "Cedar"), 1.5);
        Assert.Equal(notes[0] + (span / 2), Foot(middle, "Cedar"), 1.5);
        Assert.Equal(notes[^1], Foot(bottom, "Cedar"), 1.5);
        Assert.Equal(notes[0], NoteFeet(middle)[0], 1.5);

        // The odd stripe is on the first body row, the default one on the second
        Assert.True(Shaded(top, Foot(top, "Cedar")) && !Shaded(top, Foot(top, "Maple")), "the first body row is shaded");
        Assert.True(Shaded(plain, Foot(plain, "Maple")) && !Shaded(plain, Foot(plain, "Cedar")), "the second body row is shaded");
        Assert.Empty(middle.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every border mode of a table draws its own pattern of lines: the lines along the top, under the
    ///     header, between the body rows, and along the bottom, and the frame and the lines between the columns on every
    ///     row, so that the other modes are drawn as they were when the vertical mode was added.
    /// </summary>
    /// <param name="mode">The border mode written in the theme.</param>
    /// <param name="horizontal">The number of lines along the rows of a table of a header and three body rows.</param>
    /// <param name="vertical">The number of lines along the columns, summed over the four rows of three columns.</param>
    [Theory]
    [InlineData("horizontal", 5, 0)]
    [InlineData("grid", 5, 16)]
    [InlineData("box", 3, 8)]
    [InlineData("vertical", 3, 16)]
    [InlineData("none", 0, 0)]
    public void PrintMarkLibrary_Tables_BorderModes_DrawTheirPatternOnEveryRow(string mode, int horizontal, int vertical)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "| Plant | Height | Bloom |\n|---|---|---|\n| Apple | 4 m | May |\n| Pear | 5 m | April |\n| Plum | 3 m | March |\n");
        Write(scratch, "t.yaml", $"printmark-theme: 1\nstyles:\n  table: {{borders: {mode}}}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(horizontal, pdf.Rectangles(0).Count(r => r.Height < 2 && r.Width > 100));
        Assert.Equal(vertical, pdf.Rectangles(0).Count(r => r.Width < 2 && r.Height > 5));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a table of many rows keeps its frame on every page that holds a part of it, in the box and vertical
    ///     modes: the two sides of the frame stand on every page, there is no line between body rows, and the line along the
    ///     bottom stands only where the table ends.
    /// </summary>
    /// <param name="mode">The border mode written in the theme.</param>
    /// <param name="columnLines">The number of lines between the columns on each row.</param>
    [Theory]
    [InlineData("box", 0)]
    [InlineData("vertical", 1)]
    public void PrintMarkLibrary_Tables_BorderModes_KeepTheFrameOnEveryPageOfALongTable(string mode, int columnLines)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "| Item | Notes |\n|---|---|\n" + string.Concat(Enumerable.Range(1, 90).Select(i => $"| Item {i:000} | Note |\n")));
        Write(scratch, "t.yaml", $"printmark-theme: 1\nstyles:\n  table: {{borders: {mode}}}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(pdf.PageCount >= 2, "the table continues on a second page");
        for (var page = 0; page < pdf.PageCount; page++)
        {
            var sides = pdf.Rectangles(page).Where(r => r.Width < 2 && r.Height > 5).ToList();
            Assert.Contains(sides, r => Math.Abs(r.Left - 72) < 1);
            Assert.Contains(sides, r => Math.Abs(r.Left + r.Width - 540) < 1);
            var rows = pdf.Lines(page).Count(l => l.Text.StartsWith("Item", StringComparison.Ordinal));
            Assert.Equal(rows * (2 + columnLines), sides.Count(r => r.Top > 60 && r.Top < 730));
        }

        // The lines along the rows are the top and the line under the header (the header repeats on every page), and the bottom at the end of the table
        for (var page = 0; page < pdf.PageCount; page++)
        {
            Assert.Equal(page == pdf.PageCount - 1 ? 3 : 2, pdf.Rectangles(page).Count(r => r.Height < 2 && r.Width > 100));
        }
    }

    /// <summary>
    ///     Proves that the color of the frame (<c>outer-border-color</c>) is the color of the lines along the top and the
    ///     bottom and of the two sides of every row, and of nothing else: the line under the header keeps the color of the
    ///     header rule, and the lines between rows and between columns keep the color of the lines between cells; without
    ///     the key the frame has the color of the lines between cells.
    /// </summary>
    /// <param name="mode">The border mode written in the theme.</param>
    /// <param name="colored">Whether the theme states the color of the frame.</param>
    /// <param name="inner">The mode draws lines between body rows (horizontal and grid).</param>
    /// <param name="columns">The mode draws lines between columns (grid and vertical).</param>
    [Theory]
    [InlineData("horizontal", true, true, false)]
    [InlineData("grid", true, true, true)]
    [InlineData("box", true, false, false)]
    [InlineData("vertical", true, false, true)]
    [InlineData("grid", false, true, true)]
    public void PrintMarkLibrary_Tables_OuterBorderColor_ColorsTheFrameAndNotTheInnerLines(string mode, bool colored, bool inner, bool columns)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "| Plant | Height | Bloom |\n|---|---|---|\n| Apple | 4 m | May |\n| Pear | 5 m | April |\n| Plum | 3 m | March |\n");
        Write(scratch, "t.yaml", $"printmark-theme: 1\nstyles:\n  table: {{borders: {mode}{(colored ? ", outer-border-color: \"#B3261E\"" : string.Empty)}}}\n");
        const string frame = "#B3261E";
        const string lines = "#C9CED6";
        const string header = "#1F2328";

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide}\n", out var result);

        // Assert: along the rows, from the top: the frame, the header rule, the lines between body rows, the frame
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var own = colored ? frame : lines;
        var rows = pdf.ColoredRectangles(0).Where(r => r.Height < 2 && r.Width > 100).OrderBy(r => r.Top).Select(r => r.Color).ToList();
        string[] expectedRows = inner ? [own, header, lines, lines, own] : [own, header, own];
        Assert.Equal(expectedRows, rows);

        // Assert: along the columns, on every row: the two sides of the frame, and the lines between the columns
        var rowTops = pdf.ColoredRectangles(0).Where(r => r.Width < 2 && r.Height > 5).GroupBy(r => Math.Round(r.Top)).OrderBy(group => group.Key).ToList();
        if (mode == "horizontal")
        {
            Assert.Empty(rowTops);
            return;
        }

        Assert.Equal(4, rowTops.Count);
        string[] expectedColumns = columns ? [own, lines, lines, own] : [own, own];
        Assert.All(rowTops, row => Assert.Equal(expectedColumns, row.OrderBy(r => r.Left).Select(r => r.Color)));
    }

    /// <summary>
    ///     Proves that the cell layout of a table follows its style on every page that holds a part of it: the width is a
    ///     share of the content width, the text starts at the padding of the left side, the stripes continue from the first
    ///     body row by the number of the row, and the one-line cell stays in the middle of the lines of the taller cell.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_CellLayout_ContinuesOnEveryPageOfALongTable()
    {
        // Arrange: ninety rows with a note that wraps over two lines
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string note = "Prune lightly each winter, mulch the base well in spring, and water deeply.";
        Write(scratch, "a.md", "| Item | Notes |\n|--|-------|\n" + string.Concat(Enumerable.Range(1, 90).Select(i => $"| Item {i:000} | {note} |\n")));
        Write(scratch, "t.yaml", "printmark-theme: 1\nstyles:\n  table: {valign: middle, padding: [2, 4, 6, 8], stripe-start: odd, width: 60%}\n");

        // Act
        using var pdf = Build(scratch, "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(pdf.PageCount >= 3, "the table continues over several pages");
        var seen = 0;
        for (var page = 0; page < pdf.PageCount; page++)
        {
            var all = pdf.Lines(page);
            var items = all.Where(l => l.Text.StartsWith("Item ", StringComparison.Ordinal) && l.Text.Length == 8).ToList();
            Assert.NotEmpty(items);

            // The table is 60% of the content width on every page, and its text starts after the left padding of 8 points
            Assert.Equal(280.8, pdf.Rectangles(page).Where(r => r.Height > 8 && r.Width > 100).Max(r => r.Width), 0.5);
            Assert.All(items, item => Assert.Equal(72 + 8, item.Left, 1.0));
            foreach (var item in items)
            {
                var number = int.Parse(item.Text[5..], System.Globalization.CultureInfo.InvariantCulture);
                var y = item.Bottom;
                seen++;

                // The first body row is shaded and then every second one, counted over the whole table
                var shaded = pdf.Rectangles(page).Any(r => r.Height > 8 && r.Width > 200 && r.Top < y - 2 && y - 2 < r.Top + r.Height);
                Assert.Equal(number % 2 == 1, shaded);

                // The two lines of the note are half a line above and below the line of the one-line cell
                var note1 = all.Any(l => l.Left > 120 && Math.Abs(l.Bottom - (y - 6.175)) < 1.2);
                var note2 = all.Any(l => l.Left > 120 && Math.Abs(l.Bottom - (y + 6.175)) < 1.2);
                Assert.True(note1 && note2, $"{item.Text} is in the middle of the lines of its note");
            }
        }

        Assert.Equal(90, seen);
    }

    /// <summary>
    ///     Proves that the padding of a table is read as one, two, or four numbers: the text of a cell stands the padding of
    ///     its left side from the edge, a right-aligned cell the padding of its right side from the other edge, and the
    ///     distance of two rows grows by the padding above and below, and that the tables of the signatories and the
    ///     revision history follow the same padding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_Padding_OneTwoAndFourValues_ArePerSideAndReachGeneratedTables()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n| Pear | 5 m |\n");
        foreach (var (name, padding) in new[] { ("default", string.Empty), ("one", "padding: 6"), ("two", "padding: [2, 10]"), ("four", "padding: [1, 2, 3, 4]") })
        {
            Write(scratch, $"{name}.yaml", $"printmark-theme: 1\nstyles:\n  table: {{{padding}}}\n");
        }

        const string project = "printmark: 1\ntheme: [THEME]\nmetadata:\n  title: Guide\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n  approver:\n    - {name: Person One, role: Lead}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n  - {id: rev, kind: revisions, start: next}\n";

        // Act
        PdfReadback Compile(string name) => Build(scratch, project.Replace("THEME", $"{name}.yaml", StringComparison.Ordinal), out _);
        using var plain = Compile("default");
        using var one = Compile("one");
        using var two = Compile("two");
        using var four = Compile("four");

        // Assert: left edge, right edge of the right-aligned column, and the distance between the two body rows
        static double Pitch(PdfReadback pdf) => FootOf(pdf, 0, "Pear") - FootOf(pdf, 0, "Apple");
        foreach (var (pdf, left, right, extra) in new[] { (plain, 5d, 5d, 6d), (one, 6d, 6d, 12d), (two, 10d, 10d, 4d), (four, 4d, 2d, 4d) })
        {
            Assert.Equal(72 + left, Extent(pdf, 0, "Apple").Left, 1.0);
            Assert.Equal(540 - right, Extent(pdf, 0, "4 m").Right, 1.0);
            Assert.Equal(12.35 + extra, Pitch(pdf), 0.3);
        }

        // Assert: the generated tables put the text at the padding of the left side
        foreach (var (pdf, left) in new[] { (plain, 5d), (one, 6d), (two, 10d), (four, 4d) })
        {
            Assert.Equal(72 + left, Extent(pdf, 1, "Name").Left, 1.0);
            Assert.Equal(72 + left, Extent(pdf, 2, "1.0").Left, 1.0);
        }
    }

    /// <summary>
    ///     Proves that a theme that states every table key at its default value (including the padding on four sides) produces
    ///     the same file, byte for byte, as a theme that states none of them, for the tables of the text and for the table of
    ///     the signatories and the revision history.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LayoutFidelity_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Title\n\nTable: Plants\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n| Pear | 5 m |\n| Plum | 3 m |\n");
        Write(scratch, "none.yaml", "printmark-theme: 1\n");
        Write(
            scratch,
            "restated.yaml",
            "printmark-theme: 1\nstyles:\n  table: {borders: horizontal, padding: [3, 5, 3, 5], valign: top, stripe-start: even, width: 100%, outer-border-color: \"#C9CED6\", text-transform: none}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata:\n  title: Guide\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n  approver:\n    - {name: Person One, role: Lead}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n  - {id: rev, kind: revisions, start: next}\n";

        // Act
        using var none = Build(scratch, project.Replace("THEME", "none.yaml", StringComparison.Ordinal), out var noneResult);
        using var restated = Build(scratch, project.Replace("THEME", "restated.yaml", StringComparison.Ordinal), out var restatedResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(restatedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Person One", none.AllText, StringComparison.Ordinal);
        Assert.Contains("Apple", none.AllText, StringComparison.Ordinal);
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a footer can be placed with its own geometry on every page: the rule stands the given distance from
    ///     the row, the row and its rule are set in on one side and out on the other, and the content stops above the space
    ///     that the footer takes with that distance, while the same footer without the keys keeps its place.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooterGeometry_FooterOffsetAndInset_PlaceRowRuleAndReserveSpace()
    {
        // Arrange: three pages of filler behind the same footer, stated twice
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", string.Join(' ', Enumerable.Repeat("filler", 2600)) + "\n");
        const string footer = "printmark-theme: 1\npage-templates:\n  default:\n    footer:\n      rule: {color: \"#2F6B3A\", thickness: 1pt RULE}\nINSET      all:\n        left: Orchard Lane\n        right: \"Plot {page}\"\n";
        Write(scratch, "plain.yaml", footer.Replace("RULE", string.Empty, StringComparison.Ordinal).Replace("INSET", string.Empty, StringComparison.Ordinal));
        Write(scratch, "placed.yaml", footer.Replace("RULE", ", offset: 40pt", StringComparison.Ordinal).Replace("INSET", "      inset: {left: 30pt, right: -10pt}\n", StringComparison.Ordinal));
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var placed = Build(scratch, project.Replace("THEME", "placed.yaml", StringComparison.Ordinal), out var placedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(placedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(plain.PageCount >= 3 && placed.PageCount >= plain.PageCount);
        for (var page = 0; page < 3; page++)
        {
            (double Left, double Top, double Width, double Height) Rule(PdfReadback pdf) => pdf.Rectangles(page).Single(r => r.Height is > 0.9 and < 1.1 && r.Top > 600);
            double Gap(PdfReadback pdf) => pdf.Lines(page).Single(l => l.Text.StartsWith("Orchard Lane", StringComparison.Ordinal)).Top - (Rule(pdf).Top + Rule(pdf).Height);
            List<ReadLine> Body(PdfReadback pdf) => [.. pdf.Lines(page).Where(l => l.Text.StartsWith("filler", StringComparison.Ordinal))];

            // The rule moves from the default 3 points to 40 points from the row, and spans the frame moved by the inset
            Assert.Equal(Gap(plain) + 37, Gap(placed), 0.2);
            Assert.Equal((72d, 468d), (Rule(plain).Left, Rule(plain).Width));
            Assert.Equal(102, Rule(placed).Left, 0.05);
            Assert.Equal(448, Rule(placed).Width, 0.05);
            Assert.Equal(550, Extent(placed, page, $"Plot {page + 1}").Right, 0.5);
            Assert.Equal(540, Extent(plain, page, $"Plot {page + 1}").Right, 0.5);
            Assert.Equal(102, Extent(placed, page, "Orchard Lane").Left, 0.6);

            // The content stops above the rule that the offset moved up, which it did not before
            Assert.True(Body(placed).Max(l => l.Bottom) <= Rule(placed).Top + 0.01, "the content stays above the rule");
        }

        static double LastBody(PdfReadback pdf) => pdf.Lines(0).Where(l => l.Text.StartsWith("filler", StringComparison.Ordinal)).Max(l => l.Bottom);
        Assert.True(LastBody(placed) < LastBody(plain) - 5, $"the footer takes more space: {LastBody(placed)} against {LastBody(plain)}");
        Assert.Empty(placed.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the alignment of a cell (left, center, or right) lines up the lines of the cell inside its width, in
    ///     a header and in a footer, on every page, and that without the key the cells keep their own default alignment.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooterGeometry_CellAlign_LeftCenterAndRight_AlignLinesInTheCell()
    {
        // Arrange: three cells of two lines each, aligned right, left, and center (not the default of their place)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body one.\n");
        Write(scratch, "b.md", "Body two.\n");
        static string Cells(string tag, bool aligned) =>
            $"        left: {{text: [\"Alpha Nursery {tag}\", \"{tag}a\"]{(aligned ? ", align: right" : string.Empty)}}}\n"
            + $"        center: {{text: [\"Beta Orchard {tag}\", \"{tag}b\"]{(aligned ? ", align: left" : string.Empty)}}}\n"
            + $"        right: {{text: [\"Gamma Pear Walk {tag}\", \"{tag}c\"]{(aligned ? ", align: center" : string.Empty)}}}\n";
        static string Theme(bool aligned) => "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      all:\n" + Cells("H", aligned) + "    footer:\n      all:\n" + Cells("F", aligned);
        Write(scratch, "plain.yaml", Theme(false));
        Write(scratch, "aligned.yaml", Theme(true));
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: b, files: [b.md], start: next}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var aligned = Build(scratch, project.Replace("THEME", "aligned.yaml", StringComparison.Ordinal), out var alignedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(alignedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, aligned.PageCount);
        for (var page = 0; page < 2; page++)
        {
            foreach (var tag in new[] { "H", "F" })
            {
                var (firstL, firstR) = Extent(aligned, page, $"Alpha Nursery {tag}");
                var (shortL, shortR) = Extent(aligned, page, $"{tag}a");
                Assert.Equal(firstR, shortR, 0.6);
                Assert.True(shortL > firstL + 5, "the short line is right-aligned, not at the start");

                var (midL, _) = Extent(aligned, page, $"Beta Orchard {tag}");
                Assert.Equal(midL, Extent(aligned, page, $"{tag}b").Left, 0.6);

                var (lastL, lastR) = Extent(aligned, page, $"Gamma Pear Walk {tag}");
                var (tailL, tailR) = Extent(aligned, page, $"{tag}c");
                Assert.Equal((lastL + lastR) / 2, (tailL + tailR) / 2, 0.8);

                // The same cells without the key: the left cell starts at its edge, the right cell ends at its edge
                Assert.Equal(Extent(plain, page, $"Alpha Nursery {tag}").Left, Extent(plain, page, $"{tag}a").Left, 0.6);
                Assert.Equal(Extent(plain, page, $"Gamma Pear Walk {tag}").Right, Extent(plain, page, $"{tag}c").Right, 0.6);
            }
        }

        Assert.Empty(aligned.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a contents part whose template says <c>header: inherit</c> and <c>footer: inherit</c> shows the header
    ///     and footer of the template it inherits, and that the same contents template without the words has none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CoverFurniture_InheritKeyword_ShowsHeaderAndFooterOnTheContents()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nBody text.\n");
        const string theme = "printmark-theme: 1\npage-templates:\n  body:\n    header: {all: {left: \"Orchard {title}\"}}\n    footer: {all: {right: \"Lane Page {page}\"}}\n  toc:\n    inherits: body\n";
        Write(scratch, "with.yaml", theme + "    header: inherit\n    footer: inherit\n");
        Write(scratch, "without.yaml", theme);
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], template: body, start: next}\n";

        // Act
        using var with = Build(scratch, project.Replace("THEME", "with.yaml", StringComparison.Ordinal), out var withResult);
        using var without = Build(scratch, project.Replace("THEME", "without.yaml", StringComparison.Ordinal), out var withoutResult);

        // Assert: the contents page (page 1) shows the furniture of the body, as the second page does; without the words it has none
        Assert.DoesNotContain(withResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(withoutResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Orchard Guide", with.Text(0), StringComparison.Ordinal);
        Assert.Contains("Lane Page 1", with.Text(0), StringComparison.Ordinal);
        Assert.Contains("Alpha", with.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Orchard", without.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Lane Page", without.Text(0), StringComparison.Ordinal);
        Assert.Contains("Orchard Guide", without.Text(1), StringComparison.Ordinal);
        Assert.Empty(with.AccessibilityIssues);
    }

    /// <summary>
    ///     Finds the first glyph of a text on a page and gives its font size.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur on the page.</param>
    /// <returns>The font size of the first glyph of the text in points.</returns>
    private static double SizeOf(PdfReadback pdf, int page, string text)
    {
        var letters = pdf.Letters(page);
        var all = new StringBuilder();
        var starts = new List<int>();
        foreach (var letter in letters)
        {
            starts.Add(all.Length);
            all.Append(letter.Text ?? string.Empty);
        }

        var index = all.ToString().IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        return letters[starts.FindLastIndex(start => start <= index)].FontSize;
    }

    /// <summary>
    ///     Proves that letter spacing set in a theme widens the text of body paragraphs, headings, table cells, and the footer
    ///     by the spacing of every character (each in the spacing of its own style), keeps a line inside the page, leaves the
    ///     words that a reader extracts unchanged, and passes the accessibility checker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_Style_WidensLinesAndKeepsText()
    {
        // Arrange: spacing for the body (tables follow it), the headings (in ems), and the footer, over the same text
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Orchard Notes\n\nPear trees bloom early.\n\n| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n\nMore text follows here.\n");
        const string footer = "page-templates:\n  default:\n    footer: {all: {left: \"Orchard Lane\", center: none, right: none}}\n";
        Write(scratch, "plain.yaml", "printmark-theme: 1\n" + footer);
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: 0.5}\n  h1: {letter-spacing: 0.1em}\n  furn: {letter-spacing: 1pt}\n" + footer);
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var spaced = Build(scratch, project.Replace("THEME", "spaced.yaml", StringComparison.Ordinal), out var spacedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(spacedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: from the first glyph to the last one, a text of n characters is n - 1 spacings wider
        static double Width(PdfReadback pdf, string text) => Extent(pdf, 0, text).Right - Extent(pdf, 0, text).Left;
        Assert.Equal(Width(plain, "Pear trees bloom early.") + (22 * 0.5), Width(spaced, "Pear trees bloom early."), 0.3);
        Assert.Equal(Width(plain, "Pippin") + (5 * 0.5), Width(spaced, "Pippin"), 0.3);
        Assert.Equal(Width(plain, "Orchard Notes") + (12 * 0.1 * SizeOf(plain, 0, "Orchard Notes")), Width(spaced, "Orchard Notes"), 0.5);
        Assert.Equal(Width(plain, "Orchard Lane") + (11 * 1.0), Width(spaced, "Orchard Lane"), 0.3);

        // Assert: the words are the same, the line stays inside the margins, and the file is accessible
        Assert.Equal(plain.FoldedAllText, spaced.FoldedAllText);
        Assert.True(Extent(spaced, 0, "More text follows here.").Right <= 540);
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that letter spacing set on the body never reaches a code block: the lines of code are as wide as without the
    ///     key, and the spacing only affects the text around them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_Code_KeepsItsGrid()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Text around the code.\n\n```text\nlet Orchard = 1;\n```\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: 1pt}\n");
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out _);
        using var spaced = Build(scratch, project.Replace("THEME", "spaced.yaml", StringComparison.Ordinal), out _);

        // Assert
        Assert.Equal(Extent(plain, 0, "let Orchard = 1;"), Extent(spaced, 0, "let Orchard = 1;"));
        var around = Extent(spaced, 0, "Text around the code.");
        Assert.Equal(Extent(plain, 0, "Text around the code.").Right - Extent(plain, 0, "Text around the code.").Left + (20 * 1.0), around.Right - around.Left, 0.3);
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that inline code takes the absolute size and color of the theme in a heading and in a paragraph whatever the
    ///     size around it, and that the paragraphs of list items take the line height of the list, while the paragraph before
    ///     the list and a theme without the keys keep the body line height and the scaled code.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineCodeAndLists_SizeAndLineHeight_AreApplied()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha `lane`\n\nOrchard rows with `pear` trees.\n\n- Planting notes for the orchard that are long enough to wrap over more than one line of the page, so the pitch shows.\n- Second note.\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "themed.yaml", "printmark-theme: 1\nstyles:\n  inline-code: {size: 8, color: \"#1F4D2B\"}\n  list: {line-height: 1.8}\n");
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var themed = Build(scratch, project.Replace("THEME", "themed.yaml", StringComparison.Ordinal), out var themedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(themedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: the code spans are 8 points in the heading and in the paragraph; without the keys they scale with the text
        Assert.Equal(8, SizeOf(themed, 0, "lane"), 0.001);
        Assert.Equal(8, SizeOf(themed, 0, "pear"), 0.001);
        Assert.Equal(SizeOf(plain, 0, "Alpha") * 0.9, SizeOf(plain, 0, "lane"), 0.001);
        Assert.Equal(SizeOf(plain, 0, "Orchard rows") * 0.9, SizeOf(plain, 0, "pear"), 0.001);
        Assert.True(SizeOf(themed, 0, "Alpha") > 8);

        // Assert: the wrapped item of the list has the pitch of 1.8 lines, the paragraph above keeps the line height of the body
        static double Pitch(PdfReadback pdf)
        {
            var all = pdf.Lines(0);
            var first = all.ToList().FindIndex(line => line.Text.Contains("Planting", StringComparison.Ordinal));
            Assert.True(first >= 0 && first + 1 < all.Count, "the list item wraps");
            return all[first + 1].Bottom - all[first].Bottom;
        }

        Assert.Equal(11 * 1.8, Pitch(themed), 0.3);
        Assert.Equal(11 * 1.45, Pitch(plain), 0.3);
        Assert.Equal(plain.FoldedAllText, themed.FoldedAllText);
        Assert.Empty(themed.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the content gap of the rule of a header moves the body of every page closer to or further from the rule
    ///     (the rule stays), that a footer keeps its body above the rule by the gap, and that without the key the body keeps
    ///     the three points it always had.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ContentGap_RuleContentGap_MovesBodyUp()
    {
        // Arrange: three pages of filler behind the same header and footer, stated three ways
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", string.Join(' ', Enumerable.Repeat("filler", 2600)) + "\n");
        const string theme = "printmark-theme: 1\npage-templates:\n  default:\n    header-distance: 60\n    footer-distance: 60\n    header:\n      rule: {color: \"#2F6B3A\", thickness: 1pt GAP}\n      all:\n        left: Orchard Lane\n    footer:\n      rule: {color: \"#2F6B3A\", thickness: 1pt GAP}\n      all:\n        left: Plot {page}\n";
        Write(scratch, "plain.yaml", theme.Replace("GAP", string.Empty, StringComparison.Ordinal));
        Write(scratch, "tight.yaml", theme.Replace("GAP", ", content-gap: 0", StringComparison.Ordinal));
        Write(scratch, "roomy.yaml", theme.Replace("GAP", ", content-gap: 14pt", StringComparison.Ordinal));
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var tight = Build(scratch, project.Replace("THEME", "tight.yaml", StringComparison.Ordinal), out var tightResult);
        using var roomy = Build(scratch, project.Replace("THEME", "roomy.yaml", StringComparison.Ordinal), out var roomyResult);

        // Assert
        foreach (var result in new[] { plainResult, tightResult, roomyResult })
        {
            Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        }

        Assert.True(plain.PageCount >= 3);
        for (var page = 0; page < 3; page++)
        {
            (double Left, double Top, double Width, double Height) HeaderRule(PdfReadback pdf) => pdf.Rectangles(page).Where(r => r.Height is > 0.9 and < 1.1).MinBy(r => r.Top);
            double FirstBody(PdfReadback pdf) => pdf.Lines(page).First(l => l.Text.StartsWith("filler", StringComparison.Ordinal)).Top;
            List<ReadLine> Body(PdfReadback pdf) => [.. pdf.Lines(page).Where(l => l.Text.StartsWith("filler", StringComparison.Ordinal))];

            // The rules do not move; the first body line is 3 points nearer to the header rule, or 11 further from it
            Assert.Equal(HeaderRule(plain), HeaderRule(tight));
            Assert.Equal(HeaderRule(plain), HeaderRule(roomy));
            Assert.Equal(FirstBody(plain) - 3, FirstBody(tight), 0.6);
            Assert.Equal(FirstBody(plain) + 11, FirstBody(roomy), 0.6);

            // The body stays above the footer rule by the gap
            var footerRule = roomy.Rectangles(page).Where(r => r.Height is > 0.9 and < 1.1).MaxBy(r => r.Top);
            Assert.True(Body(roomy).Max(l => l.Bottom) <= footerRule.Top - 14 + 0.6, "the body stops above the footer rule by the gap");
        }

        Assert.Empty(roomy.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a theme that states every new key at its default value (no letter spacing, the scale and family of
    ///     inline code, the body line height for the lists, the three-point gap of the rules, the table layout and built-in rows
    ///     of the signatories, and no placement of the empty text) produces the same file, byte for byte, as a theme that states
    ///     none of them, for a document with a contents part, numbered headings, code spans, lists, a table, a header and
    ///     footer with rules, and a signatories part; also when the theme defines character styles that the document never
    ///     uses and the document has brackets and braces that are not spans.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextFidelity_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha `lane`\n\nOrchard rows with `pear` trees, [brackets], and {braces}.\n\n- First note.\n- Second note that is long enough to wrap over more than one line of the page when it is set.\n\nTable: Plants\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n\n```text\nlet x = 1;\n```\n\n## Beta\n\nMore.\n");
        const string pages = "page-templates:\n  default:\n    header: {rule: {color: \"#2F6B3A\", thickness: 1pt RULE}, all: {left: \"Orchard {title}\"}}\n    footer: {rule: {thickness: 1pt RULE}, all: {right: \"Plot {page}\"}}\n";
        Write(scratch, "none.yaml", "printmark-theme: 1\nheading-numbers: {enabled: true}\n" + pages.Replace("RULE", string.Empty, StringComparison.Ordinal));
        Write(
            scratch,
            "restated.yaml",
            "printmark-theme: 1\nheading-numbers: {enabled: true}\nstyles:\n  body: {letter-spacing: 0}\n  h1: {letter-spacing: 0pt}\n  h2: {letter-spacing: 0em}\n  furn: {letter-spacing: 0}\n  table: {letter-spacing: 0}\n  caption: {letter-spacing: 0}\n  toc-1: {letter-spacing: 0}\n"
            + "  inline-code: {scale: 0.9, font: Liberation Mono}\n  list: {line-height: 1.45}\n  spans: {unused: {bold: true, letter-spacing: 1pt}}\nsignatories:\n  layout: table\n  rows: [\"{signature-line} {date-line}\", \"{name}\", \"{role}\", \"{company}\"]\n  row-style: body\n  signer-gap: 14\n  line: {style: rule, length: 160, drop: 1.5}\n  empty-text: {inset: 0}\n" + pages.Replace("RULE", ", content-gap: 3pt", StringComparison.Ordinal));
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata:\n  title: Guide\n  approver:\n    - {name: Pat Approver, role: Chair}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n  - {id: sign, kind: signatories, start: next}\n";

        // Act
        using var none = Build(scratch, project.Replace("THEME", "none.yaml", StringComparison.Ordinal), out var noneResult);
        using var restated = Build(scratch, project.Replace("THEME", "restated.yaml", StringComparison.Ordinal), out var restatedResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(restatedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Orchard Guide", none.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Tc", none.Operators(0));
        Assert.DoesNotContain("Tc", none.Operators(1));
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that the stacked layout works in a signatories part and in the layer of a cover: one block of rows for each
    ///     signer from the row templates, with character styles in the rows and the fields of the signer and of the document,
    ///     the lines (underscores in the part, rules in the cover) kept out of the structure while the texts are tagged in
    ///     reading order, the anchors of both lines written for every signer with the same numbers on the cover and in the
    ///     part, the signature field of the part tagged as a form element, and the file free of accessibility findings.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_PartAndCoverLayer_HaveRowsLinesAnchorsAndNoAccessibilityIssues()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody text.\n");
        Write(
            scratch,
            "theme.yaml",
            """
            printmark-theme: 1
            styles:
              spans:
                label: {bold: true, color: "#1F5FBF"}
            signatories:
              layout: stacked
              groups:
                - {id: authors, key: author, heading: Authors}
                - {id: approvers, key: approver, heading: Approvers}
              rows:
                - "[Signed:]{.label} {signature-line:30ch} [Date:]{.label} {date-line:12ch}"
                - "{name}, {role}"
                - "{company}"
              line: {style: underscore}
              signature-fields: {enabled: true, height: 22}
            page-templates:
              cover:
                layers:
                  - id: approvals
                    kind: signatories
                    groups: [approvers]
                    rows: ["{name}", "{signature-line:150pt}"]
                    box: {of: content, left: 0, right: 0, top: 300}
            """);
        const string project = """
            printmark: 1
            theme: [theme.yaml]
            metadata:
              title: Guide
              company: Orchard Lane Cooperative
              author:
                - {name: Ann Author, role: Writer}
              approver:
                - {name: Pat Approver, role: Chair}
                - {name: Sam Second}
            parts:
              - {id: cover, kind: cover, template: cover}
              - {id: body, files: [a.md], start: next}
              - {id: sign, kind: signatories, start: next}
            """;

        // Act
        using var pdf = Build(scratch, project, out var result);

        // Assert: nothing to report
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the part has the blocks of the rows, the field of the document company filled in for each signer
        var last = pdf.PageCount - 1;
        var text = System.Text.RegularExpressions.Regex.Replace(pdf.FoldedText(last), @"\\[sd]\d+\\|_+", string.Empty).Replace("  ", " ", StringComparison.Ordinal);
        Assert.Contains("Authors Signed: Date: Ann Author, Writer Orchard Lane Cooperative Approvers Signed: Date: Pat Approver, Chair Orchard Lane Cooperative Signed: Date: Sam Second, Orchard Lane Cooperative", text.Replace(" , ", ", ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "Div");
        Assert.Contains(pdf.Elements, e => e.Type == "Form");
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("____", StringComparison.Ordinal));
        Assert.DoesNotContain(pdf.Elements, e => e.Type is "Table" or "TD");

        // Assert: the anchors of every signer are in the part, numbered over the document (the author is number 1)
        var anchors = pdf.Text(last);
        foreach (var n in new[] { 1, 2, 3 })
        {
            Assert.Contains($"\\s{n}\\", anchors, StringComparison.Ordinal);
            Assert.Contains($"\\d{n}\\", anchors, StringComparison.Ordinal);
        }

        // Assert: the cover has the rows of its layer (an underscore line of about 150 points under each name) with the signature anchors only
        var cover = pdf.FoldedText(0);
        Assert.Contains("Approvers Pat Approver", cover, StringComparison.Ordinal);
        Assert.Contains("Sam Second", cover, StringComparison.Ordinal);
        Assert.Contains("\\s2\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("\\s3\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("\\d2\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(pdf.Text(0), "_{20,}").Count);

        // Assert: the label span is bold and blue in the part, and the reading order is the order of the rows
        var label = LetterOf(pdf, last, "Signed:");
        Assert.Contains("Bold", label.FontName, StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(label));
    }

    /// <summary>
    ///     Proves that the empty text of a group (printed when nobody is listed) is aligned and narrowed as the theme says,
    ///     inside a range of columns for a table and inside the block for stacked rows: left by default, to the right, in the
    ///     center, and inset, with the text and its character styles kept as written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryEmptyText_AlignAndColumns_PlaceTheText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        const string theme = "printmark-theme: 1\nstyles:\n  spans: {ph: {italic: true}}\nsignatories:\n  groups: [{id: g, key: nobody, heading: Reviewers, show-empty: true, empty: \"[None]{.ph} needed\"}]\nPLACEMENT";
        Write(scratch, "plain.yaml", theme.Replace("PLACEMENT", string.Empty, StringComparison.Ordinal));
        Write(scratch, "right.yaml", theme.Replace("PLACEMENT", "  empty-text: {align: right, inset: {right: 20}}\n", StringComparison.Ordinal));
        Write(scratch, "columns.yaml", theme.Replace("PLACEMENT", "  empty-text: {align: center, columns: [role, signature]}\n", StringComparison.Ordinal));
        Write(scratch, "stacked.yaml", theme.Replace("PLACEMENT", "  layout: stacked\n  empty-text: {align: center, inset: 40}\n", StringComparison.Ordinal));
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n";

        // Act
        PdfReadback Compile(string name, out CompileResult result) => Build(scratch, project.Replace("THEME", name, StringComparison.Ordinal), out result);
        using var plain = Compile("plain.yaml", out var plainResult);
        using var right = Compile("right.yaml", out var rightResult);
        using var columns = Compile("columns.yaml", out var columnsResult);
        using var stacked = Compile("stacked.yaml", out var stackedResult);

        // Assert
        foreach (var result in new[] { plainResult, rightResult, columnsResult, stackedResult })
        {
            Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        }

        var page = plain.PageCount - 1;
        var home = Extent(plain, page, "None needed");
        var atRight = Extent(right, page, "None needed");
        var inColumns = Extent(columns, page, "None needed");
        var inStacked = Extent(stacked, page, "None needed");
        var contentLeft = Extent(plain, page, "Reviewers").Left;
        var contentRight = Extent(plain, page, "Reviewers").Left + 468;

        // Assert: the default is the left edge of the block, as before; the other placements move the text inside their area
        Assert.Equal(contentLeft, home.Left, 0.6);
        Assert.Equal(contentRight - 20, atRight.Right, 0.6);
        Assert.True(inColumns.Left > contentLeft + 80 && inColumns.Right < contentRight - 40, $"columns {inColumns}");
        Assert.Equal((contentLeft + 40 + contentRight - 40) / 2, (inStacked.Left + inStacked.Right) / 2, 0.6);
        Assert.Empty(plain.AccessibilityIssues);
        Assert.Empty(stacked.AccessibilityIssues);
    }

    /// <summary>
    ///     Finds the first glyph of a text on a page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur on the page.</param>
    /// <returns>The glyph that starts the text.</returns>
    private static PdfLetter LetterOf(PdfReadback pdf, int page, string text)
    {
        var letters = pdf.Letters(page);
        var all = new StringBuilder();
        var starts = new List<int>();
        foreach (var letter in letters)
        {
            starts.Add(all.Length);
            all.Append(letter.Text ?? string.Empty);
        }

        var index = all.ToString().IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        return letters[starts.FindLastIndex(start => start <= index)];
    }

    /// <summary>
    ///     Gives the fill color of a glyph as <c>#RRGGBB</c>.
    /// </summary>
    /// <param name="letter">The glyph.</param>
    /// <returns>The color.</returns>
    private static string ColorOf(PdfLetter letter)
    {
        var values = letter.FillColor.GetValues();
        return values.Length >= 3
            ? "#" + string.Concat(values.Take(3).Select(v => ((int)Math.Round(v * 255)).ToString("X2", CultureInfo.InvariantCulture)))
            : "#" + string.Concat(Enumerable.Repeat(((int)Math.Round(values[0] * 255)).ToString("X2", CultureInfo.InvariantCulture), 3));
    }

    /// <summary>
    ///     Proves that a character style applies to text in Markdown (a paragraph with nested strong text, a heading, a table
    ///     cell), in a header cell, and in a text layer, each in the weight, slant, color, size, capitals, spacing, and panel
    ///     of its class inside one line; that the text a reader extracts stays in reading order with the markers gone and
    ///     braces that are not spans kept; and that the file passes the accessibility checker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_MarkdownFurnitureAndLayers_MixStylesInLine()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Notes [on]{.caps} spans\n\nFill [the field]{.ph} in **bold [nested]{.label}** now and keep {title} braces.\n\n| Fruit | Weight |\n|---|---|\n| [Pippin]{.label} | 120 |\n");
        Write(scratch, "spans.yaml", """
            printmark-theme: 1
            styles:
              furn: {size: 9}
              spans:
                label: {bold: true}
                ph: {color: "#1F5FBF", italic: true, background: "#EEF3FB"}
                caps: {text-transform: uppercase, letter-spacing: 0.1em, size: 85%}
            page-templates:
              default:
                header: {all: {left: "[Document: ]{.label}{docnumber}", right: "[Page ]{.label}[{page}]{.ph}", center: none}}
                layers:
                  - {kind: text, box: {left: 72, top: 600, width: 220}, text: "Layer [text]{.ph}"}
            """);
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [spans.yaml]\nmetadata: {title: Guide, docnumber: HL-100}\n";

        // Act
        using var pdf = Build(scratch, project, out var result);

        // Assert: nothing is reported, and the text reads in order without the markers
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedText(0);
        Assert.Contains("Notes ON spans", text, StringComparison.Ordinal);
        Assert.Contains("Fill the field in bold nested now and keep {title} braces.", text, StringComparison.Ordinal);
        Assert.Contains("Document: HL-100", text, StringComparison.Ordinal);
        Assert.Contains("Page 1", text, StringComparison.Ordinal);
        Assert.Contains("Layer text", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", text, StringComparison.Ordinal);

        // Assert: the weight, slant, and color of each class are those of its glyphs, and the text around them is not
        Assert.Contains("Italic", LetterOf(pdf, 0, "the field").FontName, StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(LetterOf(pdf, 0, "the field")));
        Assert.DoesNotContain("Italic", LetterOf(pdf, 0, "Fill").FontName, StringComparison.Ordinal);
        Assert.NotEqual("#1F5FBF", ColorOf(LetterOf(pdf, 0, "Fill")));
        Assert.Contains("Bold", LetterOf(pdf, 0, "Document:").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "HL-100").FontName, StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, 0, "Pippin").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "120").FontName, StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(LetterOf(pdf, 0, "text")));

        // Assert: the capitals of the heading are 85 percent of its size and are spaced
        Assert.Equal(SizeOf(pdf, 0, "Notes") * 0.85, SizeOf(pdf, 0, "ON"), 0.001);
        Assert.Contains("Tc", pdf.Operators(0));

        // Assert: the panels of the paragraph, the header, and the layer are drawn behind their text
        var panels = pdf.ColoredRectangles(0).Where(rectangle => rectangle.Color == "#EEF3FB").ToList();
        Assert.Equal(3, panels.Count);
        var field = Extent(pdf, 0, "the field");
        Assert.Contains(panels, panel => Math.Abs(panel.Left - field.Left) < 1 && panel.Width >= field.Right - field.Left - 0.5);

        // Assert: the structure holds the paragraph with its words in order
        Assert.Contains(pdf.Elements, e => e.Type == "P" && PdfReadback.Fold(e.Text).StartsWith("Fill the field in bold nested now", StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a span with a class that the theme does not define is reported once as a warning (PM0036) with the file
    ///     and line of its block and drawn as plain text, while a span of a defined class beside it is styled.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_UnknownClass_IsReported()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Intro.\n\nThen [a ghost]{.ghost} and [another]{.ghost}, [one]{.label}.\n");
        Write(scratch, "spans.yaml", "printmark-theme: 1\nstyles:\n  spans:\n    label: {bold: true}\n");
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

        // Act
        using var pdf = Build(scratch, project.Replace("THEME", "spans.yaml", StringComparison.Ordinal), out var result);

        // Assert: one warning for the class, at the line of the paragraph, and the text is plain
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SpanClassUnknown);
        Assert.Equal((DiagnosticSeverity.Warning, "a.md", 3), (report.Severity, report.Source, report.Line ?? 0));
        Assert.Contains("ghost", report.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("Then a ghost and another, one.", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "a ghost").FontName, StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, 0, "one.").FontName, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that spans in a justified paragraph, a list item, and a table keep the words of the text in reading order
    ///     (the extracted text and the structure elements equal those of the same text without markers), and that the file
    ///     with spans passes the accessibility checker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_Spans_PdfUa_ReadingOrder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string body = "# Orchard guide\n\nAlpha MARK1beta gamma MARK2delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho sigma tau upsilon phi chi psi omega alpha beta gamma delta epsilon zeta eta theta.\n\n- A list item with MARK1one word MARK2and more words to fill the line of the page and wrap over.\n\n| Fruit | Weight |\n|---|---|\n| MARK1PippinMARK2 | 120 |\n";
        Write(scratch, "marked.md", body.Replace("MARK1", "[", StringComparison.Ordinal).Replace("MARK2", "]{.label}", StringComparison.Ordinal));
        Write(scratch, "plain.md", body.Replace("MARK1", string.Empty, StringComparison.Ordinal).Replace("MARK2", string.Empty, StringComparison.Ordinal));
        Write(scratch, "spans.yaml", "printmark-theme: 1\ntypography: {justify: true}\nstyles:\n  spans:\n    label: {bold: true, color: \"#1F5FBF\", letter-spacing: 0.5pt}\n");
        const string project = "printmark: 1\nfiles: [FILE]\ntheme: [spans.yaml]\nmetadata: {title: Guide}\n";

        // Act
        using var marked = Build(scratch, project.Replace("FILE", "marked.md", StringComparison.Ordinal), out var markedResult);
        using var plain = Build(scratch, project.Replace("FILE", "plain.md", StringComparison.Ordinal), out var plainResult);

        // Assert
        Assert.DoesNotContain(markedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(plain.FoldedAllText, marked.FoldedAllText);
        Assert.Equal(plain.Elements.Select(e => (e.Type, e.Depth)), marked.Elements.Select(e => (e.Type, e.Depth)));
        Assert.Contains(marked.Letters(0), letter => letter.FontName.Contains("Bold", StringComparison.Ordinal) && letter.Text == "b");
        Assert.Contains("Tc", marked.Operators(0));
        Assert.Empty(marked.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves what a host can rely on when it supplies the signers from code: the dotted paths of the overrides
    ///     (<c>approver.0.name</c>) address an item of the list that the project metadata holds, so a project that names a
    ///     placeholder approver shows the name of the host instead, and the index one past the end of the list adds a
    ///     signer; the project file is left as it was.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_MetaOverrides_SupplySignersFromCode()
    {
        // Arrange: a project with a body and a signatories part for the approvers, whose metadata holds one placeholder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Release\n\nApproved for production.\n");
        const string project = "printmark: 1\nmetadata:\n  title: Release\n  approver:\n    - {name: Placeholder Name, role: Placeholder Role}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: sign, kind: signatories, groups: [approvers], start: next}\n";
        Write(scratch, "printmark.yaml", project);
        using var scope = Scope.Trusted(scratch.Path);

        // Act: as written, with the first approver replaced, and with a second approver added
        var bare = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var replaced = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string> { ["approver.0.name"] = "Sam Reed", ["approver.0.role"] = "Manager" }
        }, TestContext.Current.CancellationToken);
        var second = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string> { ["approver.1.name"] = "Kim Lee" }
        }, TestContext.Current.CancellationToken);
        using var asWritten = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(bare, out var bareResult));
        using var withSigner = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(replaced, out var replacedResult));
        using var withSecond = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(second, out _));

        // Assert: the placeholder is on the signatories page as written, and the supplied name and role replace it
        Assert.Empty(bareResult.Diagnostics);
        Assert.Empty(replacedResult.Diagnostics);
        Assert.Contains("Placeholder Name", asWritten.Text(1), StringComparison.Ordinal);
        Assert.Contains("Sam Reed", withSigner.Text(1), StringComparison.Ordinal);
        Assert.Contains("Manager", withSigner.Text(1), StringComparison.Ordinal);
        Assert.DoesNotContain("Placeholder", withSigner.AllText, StringComparison.Ordinal);

        // Assert: the index one past the end of the list adds a second signer, and the file of the project was not changed
        Assert.Contains("Kim Lee", withSecond.Text(1), StringComparison.Ordinal);
        Assert.Contains("Placeholder Name", withSecond.Text(1), StringComparison.Ordinal);
        Assert.Equal(project, File.ReadAllText(Path.Join(scratch.Path, "printmark.yaml")));
    }

    /// <summary>
    ///     Proves the reproduction of issue 58 end to end: a document without revisions metadata whose revisions part says
    ///     <c>show-empty: false</c> has one page, with no heading, bookmark, or text of the part, and the footer counts one
    ///     page; the same project without the key has the two pages that it always had (the page of "No revisions
    ///     recorded." and the body), and the footer counts two.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Revisions_ShowEmptyFalse_IssueReproduction_OneNotTwoPages()
    {
        // Arrange: the project and the body of the issue, with the key and without it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/body.md", "# Introduction\n\nThis document has no revisions metadata.\n");
        const string Project = "printmark: 1\nmetadata: {title: Demo}\nparts:\n  - {id: revisions, kind: revisions, start: next KEY}\n  - {id: body, files: [body.md], start: next}\n";
        Write(scratch, "docs/printmark.yaml", Project.Replace(" KEY", string.Empty, StringComparison.Ordinal));
        Write(scratch, "docs/omit.yaml", Project.Replace("KEY", ", show-empty: false", StringComparison.Ordinal));

        // Act
        using var kept = CompileProject(scratch, "docs/printmark.yaml", out var keptResult);
        using var omitted = CompileProject(scratch, "docs/omit.yaml", out var omittedResult);

        // Assert: no diagnostic in either (so none under --strict), and 2 pages against 1
        Assert.DoesNotContain(keptResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(omittedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, kept.PageCount);
        Assert.Contains("Revision History", kept.Text(0), StringComparison.Ordinal);
        Assert.Contains("No revisions recorded.", kept.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", kept.Text(1), StringComparison.Ordinal);
        Assert.Equal(1, omitted.PageCount);
        Assert.Contains("This document has no revisions metadata.", omitted.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", omitted.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("No revisions recorded.", omitted.AllText, StringComparison.Ordinal);
        Assert.Contains("Page 1 of 1", omitted.Text(0), StringComparison.Ordinal);
        Assert.Equal(["Introduction"], omitted.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal(["Revision History", "Introduction"], kept.Document.Outline.Descendants().Select(item => item.Title));
    }

    /// <summary>
    ///     Proves that an omitted revisions part leaves no entry in the table of contents of the document and moves the
    ///     page numbers that the contents print: the same project lists "Revision History" with the page of the part when a
    ///     revision exists, and lists only the body, on the page that follows the contents, when none does.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Revisions_ShowEmptyFalse_Omitted_LeavesNoContentsEntryAndMovesPageNumbers()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n");
        const string Project = "printmark: 1\nmetadata:\n  title: Guide\n  METADATA\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: rev, kind: revisions, start: next, show-empty: false}\n  - {id: body, files: [a.md], start: next}\n";

        // Act
        using var none = Build(scratch, Project.Replace("METADATA", "author: Ann", StringComparison.Ordinal), out var noneResult);
        using var one = Build(scratch, Project.Replace("METADATA", "revisions: [{version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}]", StringComparison.Ordinal), out var oneResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(oneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, none.PageCount);
        var contentsOfNone = none.Text(0);
        Assert.Contains("Alpha", contentsOfNone, StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", contentsOfNone, StringComparison.Ordinal);
        Assert.Matches(@"Alpha[\s.]*\b2\b", contentsOfNone);
        Assert.Single(none.Links(0));
        Assert.Equal(3, one.PageCount);
        var contentsOfOne = one.Text(0);
        Assert.Matches(@"Revision History[\s.]*\b2\b", contentsOfOne);
        Assert.Matches(@"Alpha[\s.]*\b3\b", contentsOfOne);
        Assert.Equal(2, one.Links(0).Count);
        Assert.Contains("Page 2 of 2", none.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", one.Text(2), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document whose empty revisions part is omitted is a valid PDF/A-3 file at every level, passes the
    ///     accessibility check, and is identical for identical input, with and without compressed streams.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Revisions_ShowEmptyFalse_Output_IsDeterministicAndPdfAAndPdfUaValid(PdfALevel level)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nText.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: rev, kind: revisions, start: next, show-empty: false}\n  - {id: body, files: [a.md], start: next}\n");
        var options = new CompileOptions { PdfA = level, CreationDate = GivenDate };
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));

        // Act
        var first = new PrintMarkCompiler(options).Compile(loaded, out var result);
        var second = new PrintMarkCompiler(options).Compile(loaded, out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(2, pdf.PageCount);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the omission looks at the metadata that the document has after the host's overrides: a revision that
    ///     the host creates from code (<c>revisions.0.*</c>) keeps a <c>show-empty: false</c> part in the document, and
    ///     without the override the part is omitted.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Revisions_ShowEmptyFalse_MetaOverrideCreatesTheFirstRevision_KeepsThePart()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Release\n\nBody text.\n");
        Write(scratch, "none.yaml", "printmark: 1\nmetadata: {title: Release}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: rev, kind: revisions, start: next, show-empty: false}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var plain = PrintMarkProject.Load(scope, "none.yaml", null, TestContext.Current.CancellationToken);
        var created = PrintMarkProject.Load(scope, "none.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string> { ["revisions.0.version"] = "1.0", ["revisions.0.description"] = "Created from code." }
        }, TestContext.Current.CancellationToken);
        using var plainPdf = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(plain, out var plainResult));
        using var createdPdf = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(created, out var createdResult));

        // Assert
        Assert.Empty(plainResult.Diagnostics);
        Assert.Empty(createdResult.Diagnostics);
        Assert.Equal(1, plainPdf.PageCount);
        Assert.DoesNotContain("Revision History", plainPdf.AllText, StringComparison.Ordinal);
        Assert.Equal(2, createdPdf.PageCount);
        Assert.Contains("Created from code.", createdPdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves what a host can rely on when it supplies the revision history from code: an index within the history sets
    ///     a field of that entry, the index one past the end appends an entry that shows in the document, an index past that
    ///     is reported as PM0037 and leaves the three rows of the table as they were, a project with no history gets a
    ///     one-row table from index 0, strict mode makes the report an error, and the project file is never changed.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Revisions_MetaOverrides_SetAppendOrRefuseFromCode()
    {
        // Arrange: a project with three revisions, and one with none
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Release\n\nBody text.\n");
        const string withHistory = "printmark: 1\nmetadata:\n  title: Release\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n    - {version: \"1.1\", date: 2026-02-03, description: Second release., author: Bob}\n    - {version: \"1.2\", date: 2026-03-04, description: Third release., author: Cy}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: rev, kind: revisions, start: next}\n";
        const string withoutHistory = "printmark: 1\nmetadata: {title: Release}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: rev, kind: revisions, start: next}\n";
        Write(scratch, "history.yaml", withHistory);
        Write(scratch, "none.yaml", withoutHistory);
        using var scope = Scope.Trusted(scratch.Path);

        // Act: set a field and append an entry; ask for an entry past the end; create the history; and ask strictly
        var changed = PrintMarkProject.Load(scope, "history.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string>
            {
                ["revisions.1.description"] = "Second release, corrected.",
                ["revisions.3.version"] = "2.0",
                ["revisions.3.date"] = "2026-04-05",
                ["revisions.3.description"] = "Added by the host.",
                ["revisions.3.author"] = "Di"
            }
        }, TestContext.Current.CancellationToken);
        var pastEnd = PrintMarkProject.Load(scope, "history.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string> { ["revisions.7.description"] = "Never shown." }
        }, TestContext.Current.CancellationToken);
        var created = PrintMarkProject.Load(scope, "none.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string> { ["revisions.0.version"] = "1.0", ["revisions.0.description"] = "Created from code." }
        }, TestContext.Current.CancellationToken);
        var strict = PrintMarkProject.Load(scope, "history.yaml", new ProjectOverrides
        {
            Meta = new Dictionary<string, string> { ["revisions.7.description"] = "Never shown." },
            Strict = true
        }, TestContext.Current.CancellationToken);
        using var changedPdf = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(changed, out var changedResult));
        using var pastEndPdf = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(pastEnd, out var pastEndResult));
        using var createdPdf = PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(created, out var createdResult));

        // Assert: the field was set and the entry was appended, with nothing reported
        Assert.Empty(changedResult.Diagnostics);
        Assert.Contains("Second release, corrected.", changedPdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Second release.", changedPdf.AllText, StringComparison.Ordinal);
        Assert.Contains("Added by the host.", changedPdf.AllText, StringComparison.Ordinal);
        Assert.Contains("First release.", changedPdf.AllText, StringComparison.Ordinal);

        // Assert: the entry past the end is reported and ignored, and the table keeps its three rows
        var report = Assert.Single(pastEndResult.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MetaOverrideIgnored, "history.yaml"), (report.Severity, report.Code, report.Source));
        Assert.Contains("'revisions.7.description'", report.Message, StringComparison.Ordinal);
        Assert.Contains("Third release.", pastEndPdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Never shown.", pastEndPdf.AllText, StringComparison.Ordinal);

        // Assert: index 0 creates a one-row history, strict mode makes the report an error, and the files are as written
        Assert.Empty(createdResult.Diagnostics);
        Assert.Contains("Created from code.", createdPdf.AllText, StringComparison.Ordinal);
        Assert.True(strict.HasErrors);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict.Diagnostics).Severity);
        Assert.Equal(withHistory, File.ReadAllText(Path.Join(scratch.Path, "history.yaml")));
        Assert.Equal(withoutHistory, File.ReadAllText(Path.Join(scratch.Path, "none.yaml")));
    }

    /// <summary>
    ///     Proves, through the public API of the package alone, that the hosting operations for the help cards that the API
    ///     reference describes work as described: a host merges the cards of the library into a catalog of its own
    ///     (<c>PrintMarkHelp.Source</c> and <c>PrintMarkHelp.Configure</c>), lists the root cards, finds a card by id,
    ///     searches by words, renders a card in every format, filters by tag, and links to a card of the library by id.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HelpCards_HostingOperations_MergeListFindSearchRenderAndFilter()
    {
        // Arrange: the cards of a host held in memory, one that links to the library cards by local id (the host imports the
        // library source) and one that names the source of the library in the link
        var host = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: my-host\nschema: 2\n---\n",
                ["publishing.md"] = "---\ntitle: Publishing\nsummary: How this host publishes documents.\n"
                    + "tags:\n  - hosting\n---\nThe host compiles a project, see [[project]] and [[errors/codes]].\n"
            },
            "my-host").Imports(PrintMarkHelp.Source);
        var qualified = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: other-host\nschema: 2\n---\n",
                ["other.md"] = "---\ntitle: Other\nsummary: A card that names the source.\ntags:\n  - hosting\n---\n"
                    + $"See [[{PrintMarkHelp.SourceName}:project|the project card]].\n"
            },
            "other-host");

        // Act: the ready catalog of the library, and the operations of a host
        var catalog = PrintMarkHelp.Catalog;
        var codes = catalog.Find("errors/codes");
        var unknown = catalog.Find("no-such-card");
        var hits = catalog.Search("signature block", new HelpSearchOptions { MaxResults = 3 });
        var text = catalog.Render(codes!);
        var markdown = catalog.Render(codes!, new HelpRenderOptions { Format = HelpFormat.Markdown });
        var json = catalog.Render(codes!, new HelpRenderOptions { Format = HelpFormat.Json });
        var view = catalog.Filter(includeTags: [HelpTags.Markdown], excludeTags: [HelpTags.Hosting]);
        var merged = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(host));
        var mergedQualified = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(qualified));

        // Assert: the roots are listed in the documented order, and a card is found by id
        Assert.Equal(PrintMarkHelp.RootIds, catalog.Roots.Select(root => root.Id));
        Assert.Equal("errors/codes", codes!.Id);
        Assert.Null(unknown);

        // Assert: the search honors the maximum and finds the card about signatures first, with the members that the docs name
        Assert.InRange(hits.Count, 1, 3);
        Assert.Equal("signatures", hits[0].Id);
        Assert.All(hits, hit => Assert.False(string.IsNullOrWhiteSpace(hit.Title) || string.IsNullOrWhiteSpace(hit.Summary)));

        // Assert: every format shows the card, and the JSON is valid
        Assert.Contains("PM0001", text, StringComparison.Ordinal);
        Assert.Contains("PM0001", markdown, StringComparison.Ordinal);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(System.Text.Json.JsonValueKind.Object, document.RootElement.ValueKind);

        // Assert: the view has only cards tagged for Markdown and none tagged for hosting
        Assert.NotEmpty(view.Cards);
        Assert.All(view.Cards, card => Assert.Contains(HelpTags.Markdown, card.Tags));
        Assert.All(view.Cards, card => Assert.DoesNotContain(HelpTags.Hosting, card.Tags));

        // Assert: the merged catalog lists the roots of the library and then the root of the host, the card of the host
        // renders with the links to the library cards resolved, and the link by the name of the source resolves as well
        Assert.Equal([.. PrintMarkHelp.RootIds, "publishing"], merged.Roots.Select(root => root.Id));
        var publishing = merged.Render(merged.Find("publishing")!);
        Assert.Contains("Publishing", publishing, StringComparison.Ordinal);
        Assert.NotNull(merged.Find("project"));
        Assert.Contains("other", mergedQualified.Roots.Select(root => root.Id));
    }

    /// <summary>
    ///     Proves, through the public API only, that a project, a theme with its font, and a figure of the theme that lie
    ///     outside the folders the content is confined to compile into one document (the host inputs), while a picture of
    ///     the document outside those folders is refused and the file that the theme named stays out of reach of the
    ///     document.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostInputs_HostProjectAndThemeOutsideContentRoots_CompileWhileContentStaysConfined()
    {
        // Arrange: the content in "docs", and the project, the theme with its font and logo, and a picture in other folders
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# Handbook\n\nCustom font text.\n\n![outside](../secret/pic.png)\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\nmetadata: {title: Handbook}\n");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.ttf}}\nstyles: {body: {font: body}}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "Body-Regular.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "logo.png"), TestImages.Png(8, 8));
        Directory.CreateDirectory(Path.Join(scratch.Path, "secret"));
        File.WriteAllBytes(Path.Join(scratch.Path, "secret", "pic.png"), TestImages.Png(8, 8));
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")] }, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(Uncompressed).Compile(project, out var result);

        // Assert: the project loaded and compiled with the theme's font and logo
        Assert.Empty(project.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("LiberationSerif", pdf.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(pdf.Raw, "/Subtype /Image"));

        // Assert: the picture outside the content roots was refused, and nothing else
        Assert.Single(result.Diagnostics, d => d.Code == "PM0024");
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves the output folder of a host: a collection of a documentation repository imports a shared project that
    ///     names the file from the metadata (the front matter and the overrides), the host chooses a folder outside the
    ///     content scope that does not exist yet, and compiling through a scope that may write there creates the folder
    ///     and writes the file under that name, with the title of the document in it; the same project without a folder
    ///     is named beside the shared project.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_OutputDirectory_SharedProjectAndHostFolder_WritesTheNamedFileOutsideTheContentScope()
    {
        // Arrange: the repository, a staging folder beside it, a content scope that reaches only the repository's docs
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var staging = ScratchDirectory.Create("printmark_staging_");
        Write(scratch, "docs/theme/shared.yaml", "printmark: 1\noutput: \"{docnumber}-{version} {title} {subtitle} Rev {docrev}.pdf\"\nparts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [\"${input-files}\"], start: next}\n");
        Write(scratch, "docs/design/title.txt", "---\ntitle: Acme Widget Library\nsubtitle: Software Design Document\ndocnumber: \"10020002\"\ndocrev: A\n---\n");
        Write(scratch, "docs/design/design.md", "# Design\n\nThe design of the library.\n");
        Write(scratch, "docs/design/definition.yaml", "input-files: [title.txt, design.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");
        var folder = Path.Join(staging.Path, "artifacts", "documents");
        const string Name = "10020002-1.2.3 Acme Widget Library Software Design Document Rev A.pdf";
        var meta = new Dictionary<string, string> { ["version"] = "1.2.3" };
        using var content = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["docs"] });
        using var host = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(host, content, "docs/design/definition.yaml", new ProjectOverrides { OutputDirectory = folder, Meta = meta }, TestContext.Current.CancellationToken);
        var result = new PrintMarkCompiler().Compile(project, host);
        var beside = PrintMarkProject.Load(host, content, "docs/design/definition.yaml", new ProjectOverrides { Meta = meta }, TestContext.Current.CancellationToken);

        // Assert: the file is in the new folder under the name of the shared project, and says what its name says
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.True(result.Success);
        var written = Path.Join(folder, Name);
        Assert.True(File.Exists(written));
        Assert.Single(Directory.GetFiles(folder));
        using var document = PdfDocument.Open(File.ReadAllBytes(written));
        Assert.Equal("Acme Widget Library", document.Info.Title);

        // Assert: without the folder the name is joined to the shared project, as it was before the option existed
        Assert.Equal("docs/theme/" + Name, beside.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that a host that gives both an exact output file and an output folder is refused with an
    ///     <see cref="ArgumentException"/> that names the overrides, for a project loaded through a content scope and a host
    ///     scope, and that nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_OutputDirectory_WithExactOutputFile_IsRefused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/design/printmark.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nfiles: [a.md]\nmetadata: {title: Guide}\n");
        Write(scratch, "docs/design/a.md", "# Design\n");
        var folder = Path.Join(scratch.Path, "out");
        using var content = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["docs"] });
        using var host = Scope.Trusted(scratch.Path);

        // Act
        var exception = Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(host, content, "docs/design/printmark.yaml", new ProjectOverrides { OutputDirectory = folder, Output = "x.pdf" }, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("overrides", exception.ParamName);
        Assert.False(Directory.Exists(folder));
        Assert.False(File.Exists(Path.Join(scratch.Path, "x.pdf")));
    }

    /// <summary>
    ///     Proves that an empty or white-space output folder is refused with an <see cref="ArgumentException"/> that names
    ///     the overrides, before any file is read, and that nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_OutputDirectory_EmptyFolder_IsRefused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nfiles: [a.md]\nmetadata: {title: Guide}\n");
        Write(scratch, "a.md", "# Design\n");
        using var host = Scope.Trusted(scratch.Path);

        // Act
        var empty = Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(host, "printmark.yaml", new ProjectOverrides { OutputDirectory = "" }, TestContext.Current.CancellationToken));
        var blank = Assert.Throws<ArgumentException>(() => PrintMarkProject.LoadFiles(host, ["a.md"], new ProjectOverrides { OutputDirectory = "  " }, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("overrides", empty.ParamName);
        Assert.Equal("overrides", blank.ParamName);
        Assert.False(File.Exists(Path.Join(scratch.Path, "Guide.pdf")));
    }

    /// <summary>
    ///     Proves that a project that names no output file (a Pandoc defaults file, and a list of Markdown files with a
    ///     title) is a <c>PM0012</c> error when the host gives an output folder: no output path, a message that names the
    ///     missing <c>output</c>, a compile of the project that has nowhere to write (an exception), and no file name invented from
    ///     the title.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_OutputDirectory_ProjectWithoutOutput_IsAnErrorAndNoFileIsNamed()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d/title.txt", "---\ntitle: Widget Handbook\n---\n");
        Write(scratch, "d/a.md", "# Handbook\n\nText.\n");
        Write(scratch, "d/definition.yaml", "input-files: [title.txt, a.md]\nx-printmark: {base: defaults-file}\n");
        var folder = Path.Join(scratch.Path, "out");
        var overrides = new ProjectOverrides { OutputDirectory = folder, Title = "Widget Handbook" };
        using var host = Scope.Trusted(scratch.Path);

        // Act
        var defaults = PrintMarkProject.Load(host, "d/definition.yaml", overrides, TestContext.Current.CancellationToken);
        var files = PrintMarkProject.LoadFiles(host, ["d/a.md"], overrides, TestContext.Current.CancellationToken);

        // Assert
        foreach (var project in new[] { defaults, files })
        {
            Assert.True(project.HasErrors);
            Assert.Null(project.ResolvedOutputPath);
            var error = Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
            Assert.Equal("PM0012", error.Code);
            Assert.Contains("the project has no 'output'", error.Message, StringComparison.Ordinal);
        }

        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(defaults, host));
        Assert.False(Directory.Exists(folder));
    }

    /// <summary>
    ///     Proves the read log through the public API of a host: a project and a plain compilation fill one log with every
    ///     kind of file that a document reads (an include, a picture, diagram data, a theme and its parent, a metadata file),
    ///     the log tells a hard link of one of them from an unrelated file, and the overloads that write a file refuse a
    ///     path that is any of them and leave it as it was.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ReadLog_ProjectAndPlainRuns_RecordEveryFileAndRefuseAnOutputOverOne()
    {
        // Arrange: a document that includes a file, shows a picture, draws a chart from data, and uses a theme and a
        // metadata file; a hard link to the include; and a file that nothing reads
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\n```cs {include=\"inc.cs\"}\n```\n\n![A picture](pic.svg)\n\n```vega-lite\n{\"data\":{\"url\":\"values.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n");
        Write(scratch, "inc.cs", "int included = 1;\n");
        Write(scratch, "pic.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\" viewBox=\"0 0 40 20\"><rect width=\"40\" height=\"20\" fill=\"#336699\"/></svg>");
        Write(scratch, "values.csv", "a,b\nAlphaItem,3\nBetaItem,5\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\nextends: base.yaml\n");
        Write(scratch, "base.yaml", "printmark-theme: 1\n");
        Write(scratch, "meta.yaml", "title: Kept\n");
        Write(scratch, "unrelated.txt", "not read\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata-files: [meta.yaml]\n");
        var linked = scratch.CanCreateLink(LinkKind.HardLink, out var reason) && scratch.TryCreateLink(LinkKind.HardLink, "link.pdf", "inc.cs", out _, out reason);
        Assert.True(linked, reason);
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act: load and compile the project with one log, and compile the same Markdown as plain sources with another
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { ReadLog = log }, TestContext.Current.CancellationToken);
        _ = new PrintMarkCompiler(new CompileOptions { ReadLog = log }).Compile(project, out var result);
        var plainLog = new FileReadLog();
        _ = new PrintMarkCompiler(new CompileOptions { Resources = scope, ReadLog = plainLog }).Compile([MarkdownSource.FromFile(scope, "a.md")], out var plain);

        // Assert: the documents compiled, and both logs hold the files that the compilation read and not the unrelated file
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.True(result.Success);
        Assert.True(plain.Success);
        foreach (var file in new[] { "printmark.yaml", "a.md", "t.yaml", "base.yaml", "meta.yaml", "inc.cs", "pic.svg", "values.csv", "link.pdf" })
        {
            Assert.True(log.Contains(scope, file), $"{file} should be a read file of the project");
        }

        foreach (var file in new[] { "inc.cs", "pic.svg", "values.csv", "link.pdf" })
        {
            Assert.True(plainLog.Contains(scope, file), $"{file} should be a read file of the plain compilation");
        }

        Assert.False(log.Contains(scope, "unrelated.txt"));
        Assert.False(log.Contains(scope, "new.pdf"));

        // Assert: an output over any of them is refused and leaves the file as it was; an output elsewhere is written
        foreach (var file in new[] { "inc.cs", "pic.svg", "values.csv", "base.yaml", "link.pdf" })
        {
            var before = File.ReadAllBytes(Path.Join(scratch.Path, file));
            Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(project, scope, file));
            Assert.Equal(before, File.ReadAllBytes(Path.Join(scratch.Path, file)));
        }

        _ = new PrintMarkCompiler().Compile(project, scope, "new.pdf");
        Assert.True(File.Exists(Path.Join(scratch.Path, "new.pdf")));
    }
}
