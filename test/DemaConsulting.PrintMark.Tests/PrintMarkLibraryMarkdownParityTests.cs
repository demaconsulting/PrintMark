using System.Text.RegularExpressions;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the Markdown extensions of PrintMarkLibrary (definition lists, superscript and subscript,
///     task lists, and the table captions that share the colon syntax with definitions): they use only the public API and
///     read the resulting PDF file back with the PDF library, checking the text a reader extracts, the logical structure
///     that assistive technology reads, the accessibility and PDF/A checks, and the determinism of the output.
/// </summary>
public class PrintMarkLibraryMarkdownParityTests
{
    /// <summary>
    ///     A document with a definition list, a task list, and scripts, used by the tests that look at the whole result.
    /// </summary>
    private const string Document =
        "# Terms and Checks\n\n"
        + "## Glossary\n\n"
        + "PDF/UA\n: The accessibility standard for PDF files.\n\n"
        + "Tagged PDF\n: A PDF file with a logical structure.\n: A requirement of PDF/UA.\n\n"
        + "## Checklist\n\n"
        + "- [x] Build the sources\n- [ ] Sign the release\n- Plain item\n\n"
        + "## Units\n\n"
        + "The area is 4 m^2^, water is H~2~O, and ~~old~~ text is struck.\n";

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, CompileOptions? options, out CompileResult result) =>
        PdfReadback.Open(new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result));

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown) => Compile(markdown, null, out _);

    /// <summary>
    ///     Finds the first glyph of a page with a text that lies on a line that has the given surrounding text.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="before">The text of the glyph before it, which tells the place in the line.</param>
    /// <param name="glyph">The text of the glyph.</param>
    /// <returns>The glyph and the glyph before it.</returns>
    private static (PdfLetter Letter, PdfLetter Previous) Glyph(PdfReadback pdf, string before, string glyph)
    {
        var letters = pdf.Letters(0);
        for (var i = 1; i < letters.Count; i++)
        {
            if (letters[i].Text == glyph && letters[i - 1].Text == before)
            {
                return (letters[i], letters[i - 1]);
            }
        }

        throw new InvalidOperationException($"No glyph '{glyph}' after '{before}' on the page.");
    }

    /// <summary>
    ///     Proves that a definition list is printed with its terms and definitions in reading order, that a term has several
    ///     definitions, and that the terms are bold and the definitions indented.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_DefinitionList_TermsAndDefinitions_AreExtractedInOrder()
    {
        // Act
        using var pdf = Compile(Document, null, out var result);

        // Assert: no warning of any kind, the text in reading order, and the definitions indented below the terms
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        Assert.Contains("PDF/UA The accessibility standard for PDF files. Tagged PDF A PDF file with a logical structure. A requirement of PDF/UA.", text, StringComparison.Ordinal);
        var term = pdf.Lines(0).Single(l => l.Text == "Tagged PDF");
        var definition = pdf.Lines(0).Single(l => l.Text.StartsWith("A PDF file with", StringComparison.Ordinal));
        Assert.True(definition.Left > term.Left + 10);
        Assert.True(definition.Top > term.Bottom - 1);
        Assert.Contains("Bold", term.FontName, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bold", definition.FontName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that the logical structure of a definition list is a list of items: the term is the label of the first item
    ///     of its definitions and each definition is the body of an item, and that the accessibility checker has no finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_DefinitionList_Structure_IsListWithLabelsAndBodies()
    {
        // Act
        using var pdf = Compile("Term\n: First.\n: Second.\n\nOther\n: Third.\n");
        var elements = pdf.Elements.ToList();

        // Assert: one list, three items (one for each definition), two labels, and three bodies
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Single(elements, e => e.Type == "L");
        Assert.Equal(3, elements.Count(e => e.Type == "LI"));
        Assert.Equal(["Term", "Other"], elements.Where(e => e.Type == "Lbl").Select(e => e.Text));
        Assert.Equal(["First.", "Second.", "Third."], elements.Where(e => e.Type == "LBody").Select(e => e.Text));
        var list = elements.IndexOf(elements.Single(e => e.Type == "L"));
        Assert.Equal("LI", elements[list + 1].Type);
        Assert.Equal("Lbl", elements[list + 2].Type);
        Assert.Equal("LBody", elements[list + 3].Type);
        Assert.Equal("P", elements[list + 4].Type);
    }

    /// <summary>
    ///     Proves that a task list prints a box of each kind in place of the bullet, drawn from the fallback fonts and
    ///     extracted as the box characters, and that the structure is a list with the box as the label.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TaskList_Boxes_AreDrawnFromFallbackFontsAndLabeled()
    {
        // Act
        using var pdf = Compile(Document, null, out var result);
        var labels = pdf.Elements.Where(e => e.Type == "Lbl").Select(e => e.Text).ToList();

        // Assert: no replacement character, no report, and the boxes are the labels of the items
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.DoesNotContain('?', pdf.AllText);
        Assert.Contains("\u2611", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("\u2610", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("\u2611", labels);
        Assert.Contains("\u2610", labels);
        Assert.Contains("\u2022", labels);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a superscript is smaller and raised above the baseline of the line, a subscript is smaller and lowered,
    ///     and the text around them is extracted in order without extra spaces.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Scripts_SuperscriptAndSubscript_AreSmallerAndShifted()
    {
        // Act
        using var pdf = Compile("Area 4 m^2^ and H~2~O.\n");
        var (raised, beforeRaised) = Glyph(pdf, "m", "2");
        var (lowered, beforeLowered) = Glyph(pdf, "H", "2");

        // Assert: the text reads as typed, the script glyphs are smaller, and they sit above and below the baseline (PDF
        // coordinates grow upward)
        Assert.Contains("Area 4 m2 and H2O.", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.True(raised.FontSize < beforeRaised.FontSize * 0.8);
        Assert.True(lowered.FontSize < beforeLowered.FontSize * 0.8);
        Assert.True(raised.Bounds.Bottom > beforeRaised.Bounds.Bottom + 2);
        Assert.True(lowered.Bounds.Bottom < beforeLowered.Bounds.Bottom - 0.5);
    }

    /// <summary>
    ///     Proves the reproduction of #67: the HTML scripts of a table cell and a paragraph are drawn exactly like the Pandoc
    ///     forms (the same size and rise), nothing is reported, the text reads without the tags, the output is
    ///     deterministic, and the PDF/A and accessibility checks pass.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Scripts_HtmlSupAndSub_AreDrawnLikeTheMarkdownForms(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero) };
        const string html = "| Quantity | Value |\n|---|---|\n| Rate | 10<sup>7</sup> s<sup>-1</sup> |\n| Water | H<sub>2</sub>O |\n\nAcceleration in mm/s<sup>2</sup>, CO<sub>2</sub>.\n";
        const string pandoc = "| Quantity | Value |\n|---|---|\n| Rate | 10^7^ s^-1^ |\n| Water | H~2~O |\n\nAcceleration in mm/s^2^, CO~2~.\n";

        // Act
        using var fromHtml = Compile(html, options, out var result);
        using var fromPandoc = Compile(pandoc, options, out _);
        using var again = Compile(html, options, out _);

        // Assert: no report of any kind, the text without tags, and the same glyph sizes and rises as the Pandoc forms
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("107 s-1", fromHtml.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("<", fromHtml.AllText, StringComparison.Ordinal);
        var htmlLetters = fromHtml.Letters(0).Select(l => (l.Text, Math.Round(l.FontSize, 3), Math.Round(l.Bounds.Bottom, 3))).ToList();
        var pandocLetters = fromPandoc.Letters(0).Select(l => (l.Text, Math.Round(l.FontSize, 3), Math.Round(l.Bounds.Bottom, 3))).ToList();
        Assert.Equal(pandocLetters, htmlLetters);
        var (raised, beforeRaised) = Glyph(fromHtml, "0", "7");
        var (lowered, beforeLowered) = Glyph(fromHtml, "H", "2");
        Assert.True(raised.FontSize < beforeRaised.FontSize * 0.8);
        Assert.True(raised.Bounds.Bottom > beforeRaised.Bounds.Bottom + 2);
        Assert.True(lowered.FontSize < beforeLowered.FontSize * 0.8);
        Assert.True(lowered.Bounds.Bottom < beforeLowered.Bounds.Bottom - 0.5);
        Assert.Empty(fromHtml.AccessibilityIssues);
        Assert.Equal(level == PdfALevel.A3a ? "A" : "U", fromHtml.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(PrintMarkCompiler.CheckPdfA(new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", html)], out _), true));
        Assert.Equal(
            new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", html)], out _),
            new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", html)], out _));
    }

    /// <summary>
    ///     Proves the remaining contexts of #67 through the whole pipeline: HTML scripts in a heading, link text, emphasis, a
    ///     table cell, and a table caption, which also reach the generated table of contents, the list of tables, and the
    ///     bookmarks, are drawn on every page exactly like the Pandoc forms (the same glyphs, sizes, and rises), the
    ///     heading script is raised and the link script lowered, the structure is the same element for element, the one web
    ///     link goes to its address, the bookmark and the contents read the plain text, nothing is reported in a strict
    ///     project, the output is deterministic, and the PDF/A and accessibility checks pass.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Scripts_HtmlSupAndSubInHeadingLinkEmphasisTableAndContents_AreDrawnLikeTheMarkdownForms(PdfALevel level)
    {
        // Arrange: the same document with HTML tags and with the Pandoc forms, in a strict project with contents and a
        // list of tables
        const string html =
            "# Rate 10<sup>7</sup> of H<sub>2</sub>O\n\n"
            + "See the [H<sub>2</sub>O data](https://example.com/water), *CO<sub>2</sub> in emphasis*, and **x<sup>2</sup> strong**.\n\n"
            + "| Quantity | Value |\n|---|---|\n| Rate | 10<sup>7</sup> s<sup>-1</sup> |\n\n"
            + "Table: Rates in s<sup>-1</sup>\n";
        var pandoc = Regex.Replace(
            Regex.Replace(html, "<sup>(.*?)</sup>", "^$1^", RegexOptions.None, TimeSpan.FromSeconds(5)),
            "<sub>(.*?)</sub>",
            "~$1~",
            RegexOptions.None,
            TimeSpan.FromSeconds(5));
        var options = new CompileOptions { PdfA = level, AttachSources = false, CompressStreams = false, CreationDate = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero) };

        // Act
        var fromHtml = CompileScriptsProject(html, options, out var result);
        var fromPandoc = CompileScriptsProject(pandoc, options, out _);
        var again = CompileScriptsProject(html, options, out _);

        // Assert: nothing is reported, and the output is the same on every run
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}")));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(fromHtml, again);
        using var pdf = PdfReadback.Open(fromHtml);
        using var reference = PdfReadback.Open(fromPandoc);

        // Assert: every page, the contents and the list of tables included, has the glyphs, sizes, and rises of the Pandoc
        // forms, and the structure is the same element for element
        Assert.Equal(reference.PageCount, pdf.PageCount);
        for (var page = 0; page < pdf.PageCount; page++)
        {
            Assert.Equal(GlyphsOf(reference, page), GlyphsOf(pdf, page));
        }

        Assert.Equal(reference.Elements.Select(e => (e.Type, e.Depth, e.Text)), pdf.Elements.Select(e => (e.Type, e.Depth, e.Text)));

        // Assert: the contents and the list of tables read the plain text, and the bookmark of the heading is that text
        Assert.Contains("Rate 107 of H2O", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains("Rates in s-1", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Rate 107 of H2O", pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.DoesNotContain("<", pdf.AllText, StringComparison.Ordinal);

        // Assert: on the body page the heading script is raised and the script of the link text lowered
        var body = pdf.PageCount - 1;
        var letters = pdf.Letters(body);
        var raised = Enumerable.Range(1, letters.Count - 1).First(i => letters[i].Text == "7" && letters[i - 1].Text == "0");
        Assert.True(letters[raised].FontSize < letters[raised - 1].FontSize * 0.8);
        Assert.True(letters[raised].Bounds.Bottom > letters[raised - 1].Bounds.Bottom + 2);
        var lowered = Enumerable.Range(1, letters.Count - 1).First(i => letters[i].Text == "2" && letters[i - 1].Text == "H" && letters[i].FontSize < 11);
        Assert.True(letters[lowered].Bounds.Bottom < letters[lowered - 1].Bounds.Bottom - 0.5);

        // Assert: the one web link goes to its address, the heading is one H1 with the plain text, and the checks pass
        var web = Assert.Single(Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Links), link => link.Action is PdfUriAction);
        Assert.Equal("https://example.com/water", ((PdfUriAction)web.Action!).Uri);
        Assert.Single(pdf.Elements, element => element.Type == "H1" && element.Text == "Rate 107 of H2O");
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Equal(level == PdfALevel.A3a ? "A" : "U", pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
    }

    /// <summary>
    ///     Compiles a strict project of one Markdown file with a table of contents and a list of tables before the body.
    /// </summary>
    /// <param name="markdown">The text of the Markdown file.</param>
    /// <param name="options">The compile options.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file.</returns>
    private static byte[] CompileScriptsProject(string markdown, CompileOptions options, out CompileResult result)
    {
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nstrict: true\nmetadata: {title: Scripts}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n"
            + "  - {id: tables, kind: list-of-tables, title: Tables}\n  - {id: body, files: [a.md], start: next}\n");
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options).Compile(project, out result);
    }

    /// <summary>
    ///     Gets the glyphs of a page with their size and the bottom of their box, rounded, for comparing two files.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The index of the page.</param>
    /// <returns>The glyphs in the order of the content.</returns>
    private static List<(string? Text, double Size, double Bottom)> GlyphsOf(PdfReadback pdf, int page) =>
        [.. pdf.Letters(page).Select(l => (l.Text, Math.Round(l.FontSize, 3), Math.Round(l.Bounds.Bottom, 3)))];

    /// <summary>
    ///     Proves the reproduction of #68: an interval bracket that starts no link is printed as a bracket also when a real
    ///     link follows in the paragraph, nothing is reported, and the PDF/A and accessibility checks pass.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Brackets_UnmatchedBeforeLink_ArePrintedAsText(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero) };
        const string markdown = "The half-open interval [0, 360) and the interval (0, 1] and a closed [0, 1] are fine.\n\nAnother half-open interval: [10, 20) next to a [link](https://example.com).\n";

        // Act
        using var pdf = Compile(markdown, options, out var result);

        // Assert: no report of any kind, every bracket printed, a link annotation, and clean checks
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("[0, 360) and the interval (0, 1] and a closed [0, 1] are fine.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("[10, 20) next to a link.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(level == PdfALevel.A3a ? "A" : "U", pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Equal(
            new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _),
            new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _));
    }

    /// <summary>
    ///     Proves that <c>&lt;del&gt;</c> is drawn as the line through the text that <c>~~x~~</c> draws, with no report.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Scripts_HtmlDelSAndStrike_DrawTheStrikethroughLine()
    {
        // Arrange
        var options = new CompileOptions { CompressStreams = false };

        // Act
        using var plain = Compile("an old text here\n", options, out _);
        using var del = Compile("an <del>old</del> text here\n", options, out var delResult);
        using var strike = Compile("an <s>old</s> and <strike>new</strike> text\n", options, out var strikeResult);

        // Assert: one more painted line for each struck word, and nothing reported
        Assert.Equal(plain.Rectangles(0).Count + 1, del.Rectangles(0).Count);
        Assert.Equal(plain.Rectangles(0).Count + 2, strike.Rectangles(0).Count);
        Assert.DoesNotContain(delResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(strikeResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that two tildes are still strikethrough (a line is drawn through the text) and one tilde is not: it
    ///     lowers its text and draws no line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Scripts_DoubleTildeStrikes_SingleTildeLowers()
    {
        // Arrange
        var options = new CompileOptions { CompressStreams = false };

        // Act
        using var plain = Compile("an old text here\n", options, out _);
        using var struck = Compile("an ~~old~~ text here\n", options, out _);
        using var single = Compile("an ~old~ text here\n", options, out _);

        // Assert: the struck document has one more painted line, the single tilde adds none, and its text sits lower
        Assert.Equal(plain.Rectangles(0).Count + 1, struck.Rectangles(0).Count);
        Assert.Equal(plain.Rectangles(0).Count, single.Rectangles(0).Count);
        Assert.Contains("an old text here", struck.FoldedText(0), StringComparison.Ordinal);
        var (lowered, before) = Glyph(single, " ", "o");
        Assert.True(lowered.Bounds.Bottom < before.Bounds.Bottom - 0.5);
    }

    /// <summary>
    ///     Proves that the table captions of the colon syntax still number and print the table in every position, with the
    ///     definition lists on: the caption is printed once as "Table 1", and no definition list is made of it.
    /// </summary>
    /// <param name="markdown">The document with one captioned table.</param>
    [Theory]
    [InlineData("Intro.\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n: Timing {#tbl:t}\n")]
    [InlineData("Intro.\n\n: Timing {#tbl:t}\n\n| a | b |\n|---|---|\n| 1 | 2 |\n")]
    [InlineData("# Heading\n\n: Timing {#tbl:t}\n\n| a | b |\n|---|---|\n| 1 | 2 |\n")]
    [InlineData("| a | b |\n|---|---|\n| 1 | 2 |\n\nTable: Timing {#tbl:t}\n")]
    [InlineData("+---+---+\n| a | b |\n+===+===+\n| 1 | 2 |\n+---+---+\n\n: Timing {#tbl:t}\n")]
    public void PrintMarkLibrary_TableCaption_ColonSyntax_StillCaptionsTheTable(string markdown)
    {
        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Table 1: Timing", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("{#tbl", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Type == "L");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a document with all three extensions is identical when compiled twice.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownExtensions_CompileTwice_ByteIdentical()
    {
        // Act
        using var first = Compile(Document);
        using var second = Compile(Document);

        // Assert
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves that the output stays a valid PDF/A-3 file that passes the accessibility checks, with the structure of the
    ///     definition list, the boxes, and the scripts in it.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    /// <param name="conformance">The conformance letter that the file must carry.</param>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PrintMarkLibrary_MarkdownExtensions_PdfA3_IsIdentifiedAndAccessible(PdfALevel level, string conformance)
    {
        // Act
        using var pdf = Compile(Document, new CompileOptions { PdfA = level, AttachSources = false }, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(conformance, pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a document with the three extensions compiles without a warning under the strict switch of the
    ///     project (a theme that sets the new keys, so the keys of the theme are checked too).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownExtensions_ThemeKeys_AreHonoredInThePdf()
    {
        // Arrange: a theme that sets the boxes, the indent of the definitions, and the script size
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "Term\n: Definition.\n\n- [x] Done\n\nm^2^\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "theme.yaml"),
            "printmark-theme: 1\nstyles:\n  list: {task-checked: \"\u2714\"}\n  definitions: {indent: 60}\ntypography: {script-scale: 0.5}\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\ntheme: [theme.yaml]\nmetadata: {title: Doc}\nfiles: [a.md]\n");
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);

        // Act
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out var result));

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("\u2714", pdf.Text(0), StringComparison.Ordinal);
        var term = pdf.Lines(0).Single(l => l.Text == "Term");
        var definition = pdf.Lines(0).Single(l => l.Text == "Definition.");
        Assert.True(definition.Left - term.Left > 55);
        var (script, before) = Glyph(pdf, "m", "2");
        Assert.True(script.FontSize < before.FontSize * 0.6);
    }

    /// <summary>
    ///     A document with a note, an inline note, and notes in a table, a list, and an admonition, used by the footnote
    ///     tests that look at the whole result.
    /// </summary>
    private const string FootnoteDocument =
        "# Field Report\n\n"
        + "The unit passed the test.[^test] It was then shipped.^[By road, in one lot.]\n\n"
        + "[^test]: The test ran for 48 hours.\n\n    The log is kept with the report.\n\n"
        + "| Check | Result |\n| --- | --- |\n| Seal | Intact[^seal] |\n\n"
        + "[^seal]: Checked by a second person.\n\n"
        + "- Hand over the unit.^[Signed on delivery.]\n\n"
        + "::: note\nKeep the receipt.[^receipt]\n:::\n\n"
        + "[^receipt]: Filed with the order.\n";

    /// <summary>
    ///     Proves that the notes are drawn at the bottom of the page under the text, in the order of their references, with
    ///     their numbers, and that nothing of the definitions is left in the body of the page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_NotesAreAtTheBottomOfThePageInReadingOrder()
    {
        // Act
        using var pdf = Compile(FootnoteDocument, null, out var result);

        // Assert: no warning, the numbers in the text, and the notes below the body, in order
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(1, pdf.PageCount);
        var lines = pdf.Lines(0);
        Assert.Contains(lines, l => l.Text == "The unit passed the test.");
        Assert.Contains(lines, l => l.Text == "It was then shipped." || l.Text == " It was then shipped.");
        var numbers = lines.Where(l => l.Text is "1" or "2" && l.FontSize < 9).ToList();
        Assert.Equal(2, numbers.Count(l => l.Top < 200));
        var notes = new[] { "The test ran for 48 hours.", "The log is kept with the report.", "By road, in one lot.", "Checked by a second person.", "Signed on delivery.", "Filed with the order." };

        // The label and the first line of a note are one line of text in the file ("1 The test ran ...")
        var noteLines = notes.Select(note => lines.Single(l => l.Text.EndsWith(note, StringComparison.Ordinal))).ToList();
        Assert.Equal(noteLines.OrderBy(l => l.Top).Select(l => l.Text[^10..]), notes.Select(note => note[^10..]));
        var lastBody = lines.Where(l => !noteLines.Contains(l) && l.Text.Length > 3 && !l.Text.StartsWith("Page ", StringComparison.Ordinal)).Max(l => l.Bottom);
        Assert.True(noteLines.Min(l => l.Top) > lastBody + 20);
        Assert.DoesNotContain("[^", pdf.AllText, StringComparison.Ordinal);
        Assert.True(noteLines.Max(l => l.FontSize) < lines.Single(l => l.Text.StartsWith("The unit passed", StringComparison.Ordinal)).FontSize);
    }

    /// <summary>
    ///     Proves that the logical structure has a Note element for each note, with the label as a link in an Lbl and the text
    ///     in paragraphs, a Reference element with a link for each number in the text, in the right containers (a table cell,
    ///     a list item), and no finding of the accessibility checker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_Structure_HasNotesLabelsAndReferences()
    {
        // Act
        using var pdf = Compile(FootnoteDocument);
        var elements = pdf.Elements.ToList();

        // Assert
        Assert.Empty(pdf.AccessibilityIssues);
        var notes = elements.Where(e => e.Type == "Note").ToList();
        Assert.Equal(5, notes.Count);
        Assert.Equal(5, elements.Count(e => e.Type == "Reference"));
        Assert.Equal(["1", "2", "3", "4", "5"], elements.Where(e => e.Type == "Reference").Select(e => e.Text));

        // The first note: a label with a link, then two paragraphs
        var first = elements.IndexOf(notes[0]);
        Assert.Equal(["Lbl", "Link", "P", "P"], elements.Skip(first + 1).Take(4).Select(e => e.Type));
        Assert.Equal("1", elements[first + 1].Text);
        Assert.Equal(notes[0].Depth + 1, elements[first + 1].Depth);

        // The notes stand after the body, and every reference is a Reference with a Link inside
        Assert.True(first > elements.FindLastIndex(e => e.Type == "P" && e.Text.StartsWith("Hand over", StringComparison.Ordinal)));
        var cell = elements.Single(e => e.Type == "TD" && e.Text.StartsWith("Intact", StringComparison.Ordinal));
        var reference = elements[elements.IndexOf(cell) + 1];
        Assert.Equal("Reference", reference.Type);
        Assert.Equal("Link", elements[elements.IndexOf(reference) + 1].Type);
    }

    /// <summary>
    ///     Proves that every number in the text links to its note and every label links back to the number, and that all the
    ///     links are internal links to destinations that exist on the page that holds them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_LinksGoBothWays()
    {
        // Act
        using var pdf = Compile(FootnoteDocument);
        var targets = pdf.Links(0).Select(link => Assert.IsType<PdfGoToAction>(link.Action).Destination!).ToList();

        // Assert: ten links, half to notes and half back, all resolved on the first page
        Assert.Equal(10, targets.Count);
        Assert.Equal(5, targets.Count(target => target.Name!.StartsWith("pm:fn-", StringComparison.Ordinal)));
        Assert.Equal(5, targets.Count(target => target.Name!.StartsWith("pm:fnref-", StringComparison.Ordinal)));
        Assert.All(targets, target => Assert.True(target.IsResolved));
        Assert.All(targets, target => Assert.Equal(0, target.PageIndex));
        var ids = targets.Select(target => target.Name![(target.Name!.IndexOf('-', StringComparison.Ordinal) + 1)..]).ToList();
        Assert.Equal(5, ids.Distinct().Count());
        Assert.All(ids.GroupBy(id => id), group => Assert.Equal(2, group.Count()));
    }

    /// <summary>
    ///     Proves that a note whose reference is on a later page stands on that page, that a note too long for one page is
    ///     split and carries to the next page, and that the text of the note is in the file once and in order.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_PagesHoldTheNotesOfTheirLines()
    {
        // Arrange: enough text for three pages, a note on the second, and a long note on the last
        var filler = string.Join("\n\n", Enumerable.Range(1, 90).Select(i => $"Paragraph number {i} of the filler text."));
        var longNote = string.Join(' ', Enumerable.Range(1, 400).Select(i => "word" + i));
        var markdown = filler + "\n\nSecond-page marker.[^a]\n\n" + filler + "\n\nLast marker.[^b]\n\n[^a]: Short note.\n[^b]: " + longNote + "\n";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var markerPage = Enumerable.Range(0, pdf.PageCount).First(p => pdf.Text(p).Contains("Second-page marker.", StringComparison.Ordinal));
        Assert.Contains("Short note.", pdf.Text(markerPage), StringComparison.Ordinal);
        Assert.Equal(1, Enumerable.Range(0, pdf.PageCount).Count(p => pdf.Text(p).Contains("Short note.", StringComparison.Ordinal)));
        var words = Regex.Matches(pdf.AllText, @"word\d+", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Value).ToList();
        Assert.Equal(Enumerable.Range(1, 400).Select(i => "word" + i), words);
        var notes = pdf.Elements.Where(e => e.Type == "Note").ToList();
        var continued = notes.First(e => e.Text.Contains("word400", StringComparison.Ordinal));
        Assert.DoesNotContain("Short note.", continued.Text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every note element has an identifier that is unique in the file (PDF/UA-1 requires one for each note),
    ///     also for the note that continues on another page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_NoteElements_HaveUniqueIdentifiers()
    {
        // Arrange: three notes, the last of them too long for one page
        var longNote = string.Join(' ', Enumerable.Range(1, 900).Select(i => "word" + i));
        var markdown = "One.[^a] Two.[^b]\n\nThree.[^c]\n\n[^a]: First.\n[^b]: Second.\n[^c]: " + longNote + "\n";

        // Act
        using var pdf = Compile(markdown, new CompileOptions { CompressStreams = false }, out var result);
        var identifiers = Regex.Matches(pdf.Raw, @"/ID\s*\((pm-fn-[0-9-]+)\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Groups[1].Value).ToList();

        // Assert: one identifier for each note element, none twice
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(pdf.Elements.Count(e => e.Type == "Note"), identifiers.Count);
        Assert.True(identifiers.Count >= 3);
        Assert.Equal(identifiers.Count, identifiers.Distinct().Count());
        Assert.Contains("pm-fn-1", identifiers);
    }

    /// <summary>
    ///     Proves that a document with footnotes is identical when compiled twice.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_CompileTwice_ByteIdentical()
    {
        // Act
        using var first = Compile(FootnoteDocument);
        using var second = Compile(FootnoteDocument);

        // Assert
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves that a document with footnotes stays a valid PDF/A-3 file that passes the accessibility checks.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    /// <param name="conformance">The conformance letter that the file must carry.</param>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3u, "U")]
    [InlineData(PdfALevel.A3b, "B")]
    public void PrintMarkLibrary_Footnotes_PdfA3_IsIdentifiedAndAccessible(PdfALevel level, string conformance)
    {
        // Act
        using var pdf = Compile(FootnoteDocument, new CompileOptions { PdfA = level, AttachSources = false }, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(conformance, pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a strict project with a theme that sets every footnote key compiles without a warning, and that the
    ///     keys show in the file: the label with a dot, the numbering of each part, and the text of the notes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Footnotes_ThemeKeys_AreHonoredInThePdf()
    {
        // Arrange: two parts with one note each, a theme that numbers by part and writes the label as "n."
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# One\n\nFirst.[^a]\n\n[^a]: Alpha.\n");
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), "# Two\n\nSecond.[^a]\n\n[^a]: Beta.\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "theme.yaml"),
            "printmark-theme: 1\nfootnotes:\n  numbering: part\n  reference: {scale: 0.6, rise: 0.3, bold: true, link: true}\n  text: {size: 8, indent: 12}\n  label: {format: \"{n}.\", scale: 1, rise: 0, gap: 4}\n  rule: {width: 1, length: 50%, space-before: 8, space-after: 2}\n  gap: 3\n  max-height: 0.3\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nstrict: true\ntheme: [theme.yaml]\nmetadata: {title: Doc}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: b, files: [b.md], start: next}\n");
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);

        // Act
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out var result));

        // Assert: both notes are numbered 1, with the label from the theme, at the size of the theme, indented
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, pdf.PageCount);
        foreach (var (page, text) in new[] { (0, "1. Alpha."), (1, "1. Beta.") })
        {
            var line = pdf.Lines(page).Single(l => l.Text == text);
            Assert.Equal(8, line.FontSize, 3);
            Assert.True(line.Left > 72 + 11);
        }
    }
}
