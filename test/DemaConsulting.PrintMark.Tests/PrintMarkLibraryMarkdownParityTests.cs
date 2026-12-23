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
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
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
}
