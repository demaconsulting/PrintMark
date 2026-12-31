using System.Text.RegularExpressions;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of TeX math in every place that lays inline text out: headings, table cells,
///     captions, list items, admonitions, block quotes, footnotes, definition lists, link text, emphasis, and the table of
///     contents and the lists. Each place draws a vector formula inside the right element of the structure, a valid PDF/A-3 file
///     that passes the accessibility checks, the plain places (the bookmarks, the document title) keep the TeX source without a
///     diagnostic, a real problem is PM0045 (an error in a strict project) in every place, and the switch
///     <c>canvasnet-math: false</c> turns math off everywhere.
/// </summary>
public class PrintMarkCompilerMathContextTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Everywhere =
        "# Heading $E$ title\n\n"
        + "Paragraph with a [link $a$ text](https://example.com/) and a note.[^1]\n\n"
        + "| Head $h$ | Plain |\n|----------|-------|\n| $\\frac{a}{b}$ | cell $c$ |\n\n"
        + "Table: Caption $\\alpha$ of the table\n\n"
        + "1. ordered $o$\n2. second\n\n"
        + "- unordered $u$\n- [ ] task $t$\n\n"
        + "> quote $q$\n\n"
        + "::: warning\nBox $b$\n:::\n\n"
        + "Term $d$\n:   Definition $e$\n\n"
        + "Emphasis *em $m$* and **strong $s$**.\n\n"
        + "[^1]: Footnote $n$ body.\n";

    private static readonly (string Alt, string Parent)[] EverywhereFormulas =
    [
        ("E", "H1"), ("a", "Link"), ("h", "TH"), ("\\frac{a}{b}", "TD"), ("c", "TD"), ("\\alpha", "Caption"),
        ("o", "P"), ("u", "P"), ("t", "P"), ("q", "P"), ("b", "P"), ("d", "Lbl"), ("e", "P"), ("m", "P"), ("s", "P"), ("n", "P")
    ];

    private static CompileOptions Options(PdfALevel? pdfa = null) => new() { CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    private static byte[] Compile(string markdown, out CompileResult result, PdfALevel? pdfa = null) =>
        new PrintMarkCompiler(Options(pdfa)).Compile([new MarkdownSource("doc/report.md", markdown)], out result);

    /// <summary>
    ///     Gets the formulas of the structure with the type of the element each one is inside of.
    /// </summary>
    private static List<(string Alt, string Parent)> Formulas(PdfReadback readback)
    {
        var elements = readback.Elements;
        var formulas = new List<(string Alt, string Parent)>();
        for (var i = 0; i < elements.Count; i++)
        {
            if (elements[i].Type == "Formula")
            {
                var depth = elements[i].Depth;
                formulas.Add((elements[i].Alt ?? string.Empty, elements.Take(i).Last(candidate => candidate.Depth == depth - 1).Type));
            }
        }

        return formulas;
    }

    private static IEnumerable<(string Alt, string Parent)> Sorted(IEnumerable<(string Alt, string Parent)> formulas) =>
        formulas.OrderBy(formula => formula.Alt, StringComparer.Ordinal).ThenBy(formula => formula.Parent, StringComparer.Ordinal);

    private static string WithoutMath(string markdown) => Regex.Replace(markdown, @"\$[^$\n]*\$", "x", RegexOptions.None, TimeSpan.FromSeconds(5));

    /// <summary>
    ///     Writes the project of a document that has math in every place, with a table of contents and lists, and the picture of
    ///     its figure.
    /// </summary>
    private static void WriteProject(ScratchDirectory folder, string markdown, string metadata = "")
    {
        folder.WriteText("all.md", markdown + "\n![A figure with $\\beta$ caption](fig.svg)\n");
        folder.WriteText("fig.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\"><rect width=\"40\" height=\"20\" fill=\"#0088ff\"/></svg>");
        folder.WriteText(
            "printmark.yaml",
            "printmark: 1\nmetadata: {title: Report, date: 2026-01-02" + metadata + "}\nheading-numbers: {enabled: true}\nparts:\n"
            + "  - {id: contents, kind: toc, title: Contents}\n  - {id: tables, kind: list-of-tables}\n  - {id: figures, kind: list-of-figures}\n"
            + "  - {id: body, files: [all.md], start: next}\n");
    }

    /// <summary>
    ///     Proves that a document with math in every place compiles with nothing reported, that each equation is a formula
    ///     element with the TeX as its alternative text inside the element of its place (the heading, the link, the header and body
    ///     cell, the caption, the paragraphs of the list items, the quote, the box, and the definition, the term, the emphasis, and
    ///     the footnote), that no dollar sign is written, and that the file is accessible.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MathInEveryPlace_IsAFormulaInTheElementOfItsPlace()
    {
        // Act
        var pdf = Compile(Everywhere, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(Sorted(EverywhereFormulas), Sorted(Formulas(readback)));
        // The running header shows the title taken from the heading: plain text, with the TeX source as typed
        Assert.DoesNotContain("$", readback.FoldedAllText.Replace("Heading $E$ title", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Figure");
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that math changes nothing of the reading order: the elements of the structure other than the formulas are the
    ///     same, in the same order, as for the same document with a letter in place of each equation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MathInEveryPlace_KeepsTheReadingOrderOfTheStructure()
    {
        // Act
        var withMath = Compile(Everywhere, out _);
        var plain = Compile(WithoutMath(Everywhere), out _);

        // Assert
        using var math = PdfReadback.Open(withMath);
        using var letters = PdfReadback.Open(plain);
        Assert.Equal(
            letters.Elements.Select(element => (element.Type, element.Depth)),
            math.Elements.Where(element => element.Type != "Formula").Select(element => (element.Type, element.Depth)));
    }

    /// <summary>
    ///     Proves that every equation is a drawing in the content stream (paths and glyphs of the math font, not the TeX as text):
    ///     the page of a document with a fraction in a heading, a cell, and a caption has more filled paths than the page of the same
    ///     document with plain text in their place, and no image.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MathInEveryPlace_IsDrawnWithOperationsInTheContentStream()
    {
        // Arrange
        const string markdown = "# Head $\\frac{a}{b}$\n\n| Cell $\\frac{c}{d}$ |\n|---|\n| body |\n\nTable: Caption $\\frac{e}{f}$\n";

        // Act
        var withMath = Compile(markdown, out var result);
        var plain = Compile(WithoutMath(markdown), out _);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var math = PdfReadback.Open(withMath);
        using var letters = PdfReadback.Open(plain);
        Assert.Equal(3, math.Operators(0).Count(op => op == "f") - letters.Operators(0).Count(op => op == "f"));
        Assert.DoesNotContain("Do", math.Operators(0));
        Assert.DoesNotContain("/Subtype /Image", math.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an equation has no white box of its own: on a colored background (the filled header of a table) the drawing
    ///     of the equation adds only the clip of its box to the page, and no rectangle that is painted white.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MathOnAColoredBackground_DrawsNoWhiteBox()
    {
        // Arrange
        const string markdown = "| Head $x$ |\n|----------|\n| body |\n";

        // Act
        var withMath = Compile(markdown, out var result);
        var plain = Compile(WithoutMath(markdown), out _);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var math = PdfReadback.Open(withMath);
        using var letters = PdfReadback.Open(plain);
        Assert.Equal(1, math.Operators(0).Count(op => op == "re") - letters.Operators(0).Count(op => op == "re"));
    }

    /// <summary>
    ///     Proves the plain places: the bookmarks and the document title that is taken from the first heading read the heading
    ///     with its TeX source as typed, and report nothing, also in a strict project, while the heading itself draws the equation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HeadingMath_BookmarksAndTitleArePlainTexWithoutADiagnostic()
    {
        // Act
        var pdf = Compile("# The $x^2$ law\n\n## Sub $\\alpha$ part\n\ntext\n", out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal("The $x^2$ law", readback.Document.Info.Title);
        Assert.Equal(["The $x^2$ law", "Sub $\\alpha$ part"], readback.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal(["x^2", "\\alpha"], readback.Elements.Where(element => element.Type == "Formula").Select(element => element.Alt));
    }

    /// <summary>
    ///     Proves that the title of the document from the metadata is plain text too: the dollar signs of a title are kept as
    ///     typed, and nothing is reported.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MetadataTitleWithDollarSigns_IsKeptAsTyped()
    {
        // Act
        var pdf = Compile("---\ntitle: The $E=mc^2$ law\n---\n\n# Body\n\ntext $x$\n", out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal("The $E=mc^2$ law", readback.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that a project with math in every place (with a table of contents and the lists of tables and figures, whose
    ///     entries are lines of text and draw the equations, and a figure with an equation in its caption) is strict clean at
    ///     every PDF/A level, valid PDF/A-3, accessible, and has the formulas in the right elements: inside the link of each entry
    ///     of the contents and of the lists, and inside the caption of the figure.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_ProjectWithMathInEveryPlace_IsStrictCleanPdfAAndAccessible(PdfALevel level)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteProject(folder, Everywhere);
        using var scope = Scope.Trusted(folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);

        // Act
        var pdf = new PrintMarkCompiler(Options(level)).Compile(project, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        var formulas = Formulas(readback);
        Assert.Contains(("E", "H1"), formulas);
        Assert.Contains(("\\beta", "Caption"), formulas);
        Assert.Contains(("E", "Link"), formulas);
        Assert.Contains(("\\alpha", "Link"), formulas);
        Assert.Contains(("\\beta", "Link"), formulas);

        // The alternative text of the figure is the plain text of its caption: the TeX source as typed
        Assert.Contains(readback.Elements, element => element.Type == "Figure" && element.Alt == "A figure with $\\beta$ caption");
        Assert.DoesNotContain("$", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("1 Heading $E$ title", readback.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the same project gives the same bytes every time, and that the equations change the output.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ProjectWithMathInEveryPlace_IsDeterministic()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteProject(folder, Everywhere);
        using var plainFolder = ScratchDirectory.Create("printmark_test_");
        WriteProject(plainFolder, WithoutMath(Everywhere));
        using var scope = Scope.Trusted(folder.Path);
        using var plainScope = Scope.Trusted(plainFolder.Path);

        // Act
        var first = new PrintMarkCompiler(Options()).Compile(PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken), out _);
        var second = new PrintMarkCompiler(Options()).Compile(PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken), out _);
        var plain = new PrintMarkCompiler(Options()).Compile(PrintMarkProject.Load(plainScope, "printmark.yaml", null, TestContext.Current.CancellationToken), out _);

        // Assert
        Assert.Equal(first, second);
        Assert.NotEqual(first, plain);
    }

    /// <summary>
    ///     Proves that the in-memory compile (a list of sources, no files) draws math in every place at every PDF/A level and is
    ///     valid and accessible.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_InMemoryMathInEveryPlace_IsPdfAAndAccessible(PdfALevel level)
    {
        // Act
        var pdf = Compile(Everywhere, out var result, level);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(EverywhereFormulas.Length, readback.Elements.Count(element => element.Type == "Formula"));
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that math in link text keeps the link: the equation is inside the link element, the file has clickable areas
    ///     for the text before it, the equation (described by its TeX), and the text after it, and together they cover the whole
    ///     link text without a gap wider than a space.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_LinkMath_KeepsTheLinkAreaOverTheEquation()
    {
        // Act
        var pdf = Compile("See [the link $\\frac{a}{b}$ text](https://example.com/) now.\n", out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        var links = readback.Links(0).OrderBy(link => link.Rectangle.Left).ToList();
        Assert.Equal(3, links.Count);
        Assert.Contains(links, link => link.Contents == "\\frac{a}{b}");
        Assert.All(links, link => Assert.Equal("URI", link.Action?.Type?.Value));
        for (var i = 1; i < links.Count; i++)
        {
            Assert.InRange(links[i].Rectangle.Left - links[i - 1].Rectangle.Right, -0.01, 5);
        }

        Assert.Equal([("\\frac{a}{b}", "Link")], Formulas(readback));
        Assert.Single(readback.Elements, element => element.Type == "Link");
    }

    /// <summary>
    ///     Proves that a footnote with math, a definition list with math in the term and the definition, and an admonition with
    ///     math are formulas inside the note, the label of the term, and the box, with nothing reported.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FootnoteDefinitionAndAdmonitionMath_AreFormulasInTheirElements()
    {
        // Act
        var pdf = Compile("Text.[^n]\n\nTerm $t$\n:   Def $d$\n\n::: note\nBox $b$\n:::\n\n[^n]: Note $n$ here.\n", out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(Sorted([("t", "Lbl"), ("d", "P"), ("b", "P"), ("n", "P")]), Sorted(Formulas(readback)));
        var note = readback.Elements.Select((element, index) => (element, index)).First(entry => entry.element.Type == "Note");
        Assert.Contains(readback.Elements.Skip(note.index + 1).TakeWhile(element => element.Depth > note.element.Depth), element => element is { Type: "Formula", Alt: "n" });
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>canvasnet-math: false</c> turns math off in every place: the dollar signs stay plain text everywhere
    ///     (also in the headings, the cells, and the captions), there is no formula, nothing is reported, and the document is not the
    ///     one that draws math.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MathOffInEveryPlace_LeavesTheDollarSignsAsText()
    {
        // Arrange
        var markdown = "---\ncanvasnet-math: false\n---\n\n" + Everywhere;

        // Act
        var off = Compile(markdown, out var result);
        var on = Compile(markdown.Replace("canvasnet-math: false", "canvasnet-math: true", StringComparison.Ordinal), out _);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(off);
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Formula");
        Assert.Contains("Heading $E$ title", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Head $h$", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Caption $\\alpha$ of the table", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Term $d$", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.NotEqual(off, on);
    }

    /// <summary>
    ///     Proves that an equation with a problem (an unsupported command) is shown as its TeX source with the dollar signs and is
    ///     PM0045, a warning (an error in a strict project that fails the build), in every place: a heading, a pipe table cell, a
    ///     caption, a list item, a definition term, a definition, a link, a footnote, and an admonition.
    /// </summary>
    /// <param name="markdown">The Markdown with one equation that has a problem.</param>
    [Theory]
    [InlineData("# Head $x \\foo y$ end\n")]
    [InlineData("| a |\n|---|\n| $x \\foo y$ |\n")]
    [InlineData("| a |\n|---|\n| b |\n\nTable: Caption $x \\foo y$\n")]
    [InlineData("- item $x \\foo y$\n")]
    [InlineData("Term $x \\foo y$\n:   Definition\n")]
    [InlineData("Term\n:   Definition $x \\foo y$\n")]
    [InlineData("[the $x \\foo y$ link](https://example.com/)\n")]
    [InlineData("Text.[^n]\n\n[^n]: Note $x \\foo y$ here.\n")]
    [InlineData("::: note\nBox $x \\foo y$\n:::\n")]
    public void PrintMarkCompiler_Compile_MathProblemInEveryPlace_IsPM0045AndAnErrorWhenStrict(string markdown)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# A\n\n" + markdown);
        using var scope = Scope.Trusted(folder.Path);
        var compiler = new PrintMarkCompiler(Options());

        // Act
        var pdf = compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides(), TestContext.Current.CancellationToken), out var lax);
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var strict);

        // Assert
        var warning = Assert.Single(lax.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.True(lax.Success, Describe(lax));
        Assert.False(strict.Success, Describe(strict));
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem).Severity);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("$x \\foo y$", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Formula");
    }

    /// <summary>
    ///     Proves that a heading with an equation that has a problem is reported once (where the heading is), not again for its
    ///     entry in the table of contents, and that the entry shows the source.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HeadingMathProblem_IsReportedOnceAlsoWithATableOfContents()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteProject(folder, "# Bad $x \\foo y$ head\n\ntext\n");
        using var scope = Scope.Trusted(folder.Path);

        // Act
        var pdf = new PrintMarkCompiler(Options()).Compile(PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken), out var result);

        // Assert
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("Bad $x \\foo y$ head", readback.Text(0).Replace("\n", " ", StringComparison.Ordinal), StringComparison.Ordinal);
    }
}
