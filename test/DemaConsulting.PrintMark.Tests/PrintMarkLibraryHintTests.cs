using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the break hints of the author (<c>&lt;wbr&gt;</c>, the zero-width space U+200B, and the soft
///     hyphen <c>&amp;shy;</c> / U+00AD): they use only the public API and read the PDF back with the PDF library, checking that a
///     token breaks at its hints in a paragraph, a table cell, and inline code, that a hyphen is drawn only where a soft hyphen
///     broke a line, that text extraction gives the token back without hint characters or hyphens, that column widths account
///     for the pieces, and that the accessibility and PDF/A checks and the determinism of the output hold.
/// </summary>
public class PrintMarkLibraryHintTests
{
    /// <summary>
    ///     The pieces of a long token: together far wider than a line, each piece far narrower.
    /// </summary>
    private static readonly string[] Pieces =
    [
        "ConfigurationManager", "RepositoryFactory", "ControllerService", "ProviderBuilder",
        "ValidationHandler", "SerializationContext", "DispatcherRegistry", "ResolverStrategy"
    ];

    /// <summary>
    ///     The whole token as a reader copies it: the pieces without hints.
    /// </summary>
    private static readonly string Whole = string.Concat(Pieces);

    /// <summary>
    ///     The width of the page in points (US Letter), for the checks of the margins.
    /// </summary>
    private const double PageWidth = 612;

    /// <summary>
    ///     Gets the Markdown text of a hint, by the name of the kind.
    /// </summary>
    /// <param name="kind">The kind: <c>wbr</c>, <c>zws</c>, or <c>shy</c>.</param>
    /// <returns>The text that is written between two pieces.</returns>
    private static string HintOf(string kind) => kind switch
    {
        "wbr" => "<wbr>",
        "zws" => "\u200B",
        _ => "&shy;"
    };

    /// <summary>
    ///     Writes the long token with a kind of hint between its pieces.
    /// </summary>
    /// <param name="kind">The kind of hint.</param>
    /// <returns>The token as typed.</returns>
    private static string TokenOf(string kind) => string.Join(HintOf(kind), Pieces);

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, out CompileResult result) =>
        PdfReadback.Open(new PrintMarkCompiler().Compile([new MarkdownSource("doc.md", markdown)], out result));

    /// <summary>
    ///     Checks what every document of these tests must have: nothing reported, nothing outside the margins, no hint
    ///     character in the drawn text or the extracted text, the token whole in the extracted text, and the hyphens that were
    ///     drawn only where the kind of hint draws them (a soft hyphen draws a hyphen at the end of a line, the others never).
    /// </summary>
    /// <param name="pdf">The PDF read back.</param>
    /// <param name="result">The compile result.</param>
    /// <param name="kind">The kind of hint.</param>
    /// <param name="expectedText">The text that the extraction must hold, spaces folded.</param>
    private static void AssertBrokenAtHints(PdfReadback pdf, CompileResult result, string kind, string expectedText)
    {
        // Nothing is reported (not even for <wbr>), and nothing leaves the margins
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));

        // Extraction gives the token whole, and no hint character or hyphen of the drawing
        Assert.Contains(expectedText, pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u00AD", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("-", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(lines, line => line.Text.Contains('\u200B', StringComparison.Ordinal) || line.Text.Contains('\u00AD', StringComparison.Ordinal));

        // The token is drawn over several lines, each break at a hint; only a soft hyphen draws a hyphen, at the line end
        var pieceLines = lines.Where(line => Pieces.Any(piece => line.Text.Contains(piece[..6], StringComparison.Ordinal))).ToList();
        Assert.True(pieceLines.Count >= 2, "The token must break over several lines.");
        var hyphenated = pieceLines.Where(line => line.Text.EndsWith('-')).ToList();
        if (kind == "shy")
        {
            Assert.NotEmpty(hyphenated);
            Assert.All(hyphenated, line => Assert.Matches("[a-z]-$", line.Text));
            Assert.Equal(hyphenated.Count, pieceLines.Count(line => line.Text.Contains('-', StringComparison.Ordinal)));
        }
        else
        {
            Assert.Empty(hyphenated);
            Assert.DoesNotContain(lines, line => line.Text.Contains('-', StringComparison.Ordinal));
        }

        // Each break is at a hint: every line but the last ends with a whole piece, every line but the first starts with one
        // (no piece is cut inside, because the hints give enough places to break)
        Assert.All(pieceLines.Take(pieceLines.Count - 1), line => Assert.True(Pieces.Any(piece => line.Text.TrimEnd('-').EndsWith(piece, StringComparison.Ordinal)), line.Text));
        Assert.All(pieceLines.Skip(1), line => Assert.True(Pieces.Any(piece => line.Text.StartsWith(piece, StringComparison.Ordinal)), line.Text));
    }

    /// <summary>
    ///     Proves that the three hints break a long token in a paragraph, that a hyphen is drawn only for the soft hyphen, that
    ///     extraction gives the token whole, and that <c>&lt;wbr&gt;</c> is not reported.
    /// </summary>
    /// <param name="kind">The kind of hint.</param>
    [Theory]
    [InlineData("wbr")]
    [InlineData("zws")]
    [InlineData("shy")]
    public void PrintMarkLibrary_BreakHints_Paragraph_BreakAtTheHintsAndExtractWhole(string kind)
    {
        // Act
        using var pdf = Compile($"Start {TokenOf(kind)} end of the paragraph.\n", out var result);

        // Assert
        AssertBrokenAtHints(pdf, result, kind, $"Start {Whole} end of the paragraph.");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the three hints work in a pipe-table cell, and that the table fits without a report because the pieces
    ///     between hints are what its column needs.
    /// </summary>
    /// <param name="kind">The kind of hint.</param>
    [Theory]
    [InlineData("wbr")]
    [InlineData("zws")]
    [InlineData("shy")]
    public void PrintMarkLibrary_BreakHints_TableCell_BreakAtTheHintsAndExtractWhole(string kind)
    {
        // Act
        using var pdf = Compile($"| Name | Note |\n| --- | --- |\n| {TokenOf(kind)} | short |\n", out var result);

        // Assert
        AssertBrokenAtHints(pdf, result, kind, $"{Whole} short");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the three hints work in inline code: the HTML element form with the tag, and the typed characters in a
    ///     backtick code span; the extraction gives the code text whole.
    /// </summary>
    /// <param name="kind">The kind of hint.</param>
    [Theory]
    [InlineData("wbr")]
    [InlineData("zws")]
    [InlineData("shy")]
    public void PrintMarkLibrary_BreakHints_InlineCode_BreakAtTheHintsAndExtractWhole(string kind)
    {
        // Arrange: the element form takes the tag and the entity; a backtick span needs the characters themselves
        var element = $"See <code>{TokenOf(kind)}</code> for details.\n";
        var typed = $"See `{string.Join(kind == "shy" ? "\u00AD" : "\u200B", Pieces)}` for details.\n";

        foreach (var markdown in new[] { element, typed })
        {
            // Act
            using var pdf = Compile(markdown, out var result);

            // Assert: the element form reports its code tags as before (PM0004), which is not about the hint
            Assert.DoesNotContain(result.Diagnostics, d => d.Message.Contains("wbr", StringComparison.Ordinal));
            var lines = pdf.Lines(0);
            Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
            Assert.Contains($"See {Whole} for details.", pdf.FoldedAllText, StringComparison.Ordinal);
            Assert.DoesNotContain("\u200B", pdf.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("\u00AD", pdf.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("-", pdf.AllText, StringComparison.Ordinal);
            Assert.True(lines.Count(line => Pieces.Any(piece => line.Text.Contains(piece[..6], StringComparison.Ordinal))) >= 2);
            Assert.Equal(kind == "shy", lines.Any(line => line.Text.EndsWith('-')));

            // Every break is at a hint: each line but the last ends with a whole piece, each line but the first starts with one
            var pieceLines = lines.Where(line => Pieces.Any(piece => line.Text.Contains(piece[..6], StringComparison.Ordinal))).ToList();
            Assert.All(pieceLines.Take(pieceLines.Count - 1), line => Assert.True(Pieces.Any(piece => line.Text.TrimEnd('-').EndsWith(piece, StringComparison.Ordinal)), line.Text));
            Assert.All(pieceLines.Skip(1), line => Assert.True(Pieces.Any(piece => line.Text.StartsWith(piece, StringComparison.Ordinal)), line.Text));
            Assert.Empty(pdf.AccessibilityIssues);
        }
    }

    /// <summary>
    ///     Proves decision D4: in a backtick code span the markup stays literal, so the text <c>&lt;wbr&gt;</c> and
    ///     <c>&amp;shy;</c> is drawn as typed and extracted as typed.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BreakHints_BacktickCodeSpan_KeepsTheMarkupLiteral()
    {
        // Act
        using var pdf = Compile("Write `a<wbr>b` or `c&shy;d` to break a word.\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Write a<wbr>b or c&shy;d to break a word.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a table whose columns together are too wide for the page fits without a report when the pieces between
    ///     hints fit their columns: every column breaks at its hints, the minimum of a column is the widest piece (with the
    ///     hyphen for a soft hyphen), the text is complete, and the output is inside the margins.
    /// </summary>
    /// <param name="kind">The kind of hint.</param>
    [Theory]
    [InlineData("wbr")]
    [InlineData("zws")]
    [InlineData("shy")]
    public void PrintMarkLibrary_BreakHints_CrowdedTable_ColumnsNeedOnlyTheWidestPiece(string kind)
    {
        // Arrange: four columns, each with a token of three 12-letter pieces; the tokens together are wider than the page, the pieces are not
        string[] pieces = ["AlphaServiceX", "BravoServiceY", "CharlieServiceZ"];
        var whole = string.Concat(pieces);
        var token = string.Join(HintOf(kind), pieces);
        var header = "| " + string.Join(" | ", Enumerable.Range(1, 4).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat(" --- |", 4)) + "\n";
        var row = "| " + string.Join(" | ", Enumerable.Repeat(token, 4)) + " |\n";

        // Act
        using var pdf = Compile(header + row, out var result);

        // Assert: no PM0027, nothing outside the margins, the token whole in every column
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.Contains(string.Join(' ', Enumerable.Repeat(whole, 4)), pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u00AD", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("-", pdf.AllText, StringComparison.Ordinal);

        // Assert: the tokens are broken (no line holds a whole token) and the hyphens are drawn only for the soft hyphen
        Assert.DoesNotContain(lines, line => line.Text.Contains(whole, StringComparison.Ordinal));
        Assert.Equal(kind == "shy", lines.Any(line => line.Text.Contains("X-", StringComparison.Ordinal) || line.Text.Contains("Y-", StringComparison.Ordinal)));

        // Assert: every column broke at its hints and nowhere else (a piece has camelCase points, which come after the hints)
        var serviceLines = lines.Where(line => line.Text.Contains("Service", StringComparison.Ordinal)).ToList();
        Assert.Equal(12, serviceLines.Count);
        Assert.All(serviceLines, line => Assert.Matches("^(AlphaServiceX|BravoServiceY|CharlieServiceZ)-?$", line.Text));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a hint is tried before the natural points of a token in a table cell: pieces with underscores break
    ///     at the hint, never at an underscore, as long as a piece fits the line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BreakHints_TableCell_HintComesBeforeNaturalPoints()
    {
        // Arrange: each piece has underscores (natural points); the cell is a single column of the page width
        string[] pieces = ["Alpha_Beta_Gamma_Delta_Epsilon_Zeta", "Eta_Theta_Iota_Kappa_Lambda_Mu", "Nu_Xi_Omicron_Pi_Rho_Sigma_Tau", "Upsilon_Phi_Chi_Psi_Omega_One_Two"];
        var token = string.Join("<wbr>", pieces);

        // Act
        using var pdf = Compile($"| Name |\n| --- |\n| {token} |\n", out var result);

        // Assert: every line holds whole pieces; no line ends or starts inside a piece
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0).Where(line => pieces.Any(piece => line.Text.Contains(piece[..5], StringComparison.Ordinal))).ToList();
        Assert.True(lines.Count >= 2);
        Assert.All(lines, line => Assert.True(
            pieces.Any(piece => line.Text.StartsWith(piece, StringComparison.Ordinal)) && pieces.Any(piece => line.Text.EndsWith(piece, StringComparison.Ordinal)),
            line.Text));
        Assert.Contains(string.Concat(pieces), pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a soft hyphen in a heading and a hint in the title do not reach a name: the document title, taken from the
    ///     first heading, has no hint characters, and the heading is drawn and extracted without them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BreakHints_Heading_TitleAndAnchorHaveNoHints()
    {
        // Act
        using var pdf = Compile("# Head<wbr>ing&shy;Name\n\nText.\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("HeadingName", pdf.Document.Info.Title);
        Assert.Contains("HeadingName", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u00AD", pdf.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a break hint never reaches a name: the title of the document (from the first heading when the project
    ///     has none), the bookmarks, the entries of the contents and of the lists of figures and tables, the captions, and the
    ///     alternative text of a figure and of an inline picture are the text without hint characters and without a hyphen,
    ///     while the headings and captions still draw and extract the same text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BreakHints_Names_TitleOutlineContentsCaptionsAndAltTextHaveNoHints()
    {
        // Arrange: a heading, a long heading that breaks at its soft hyphens, a table caption, a figure caption, and a picture in text
        var markdown =
            "# Head<wbr>ing&shy;Name\n\n"
            + $"## {TokenOf("shy")}\n\n"
            + "Table: Cap<wbr>tion&shy;Table\n\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\n"
            + "![Cap<wbr>tion&shy;Figure](pic.png)\n\n"
            + "Inline ![Inline<wbr>&shy;Alt](pic.png) picture.\n";
        const string Yaml = """
            printmark: 1
            parts:
              - {id: contents, kind: toc, title: Contents}
              - {id: lof, kind: list-of-figures, title: Figures, start: next}
              - {id: lot, kind: list-of-tables, title: Tables, start: next}
              - {id: body, files: [a.md], start: next}
            """;

        // Act
        using var pdf = BuildProject(Yaml, markdown, out var result);

        // Assert: the title comes from the first heading, without hints
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("HeadingName", pdf.Document.Info.Title);

        // Assert: the bookmarks are the heading texts without hints
        Assert.Equal(["HeadingName", Whole], pdf.Document.Outline.Descendants().Select(item => item.Title));

        // Assert: no hint character and no drawn hyphen in any extracted text; the names are whole
        Assert.DoesNotContain("\u200B", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("\u00AD", pdf.AllText, StringComparison.Ordinal);
        Assert.False(Regex.IsMatch(pdf.AllText, "[A-Za-z]-", RegexOptions.None, TimeSpan.FromSeconds(5)), "No hyphen was drawn at a soft hyphen that is part of the text.");
        var contents = pdf.FoldedText(0);
        Assert.Contains("HeadingName", contents, StringComparison.Ordinal);

        // The entry of the long heading is drawn from its plain text (the contents do not use the hints), so it may break
        // between characters; the letters are all there, and none is a hint or a hyphen
        Assert.Contains(Whole, contents.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("Figure 1: CaptionFigure", pdf.FoldedText(1), StringComparison.Ordinal);
        Assert.Contains("Table 1: CaptionTable", pdf.FoldedText(2), StringComparison.Ordinal);
        Assert.Contains("Figure 1: CaptionFigure", pdf.FoldedText(3), StringComparison.Ordinal);
        Assert.Contains("Table 1: CaptionTable", pdf.FoldedText(3), StringComparison.Ordinal);

        // Assert: the entries of the contents and of the lists are links whose description has no hint and no drawn hyphen
        foreach (var page in new[] { 0, 1, 2 })
        {
            var links = pdf.Links(page);
            Assert.NotEmpty(links);
            Assert.All(links, link => Assert.DoesNotMatch("[\u200B\u00AD]|[A-Za-z]-", link.Contents ?? string.Empty));
        }

        Assert.Contains(pdf.Links(0), link => link.Contents!.Contains("HeadingName", StringComparison.Ordinal));
        Assert.Contains(pdf.Links(1), link => link.Contents!.Contains("CaptionFigure", StringComparison.Ordinal));
        Assert.Contains(pdf.Links(2), link => link.Contents!.Contains("CaptionTable", StringComparison.Ordinal));

        // Assert: the alternative text of the figure (from its caption) and of the inline picture have no hints
        var figures = pdf.Elements.Where(element => element.Type == "Figure").ToList();
        Assert.Equal(["CaptionFigure", "InlineAlt"], figures.Select(figure => figure.Alt));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link whose text a line broke at a hint has the original text as its description (the /Contents of
    ///     its annotation), on every line of the link: no piece of the word and, for a soft hyphen, not the hyphen that was
    ///     drawn at the end of the line.
    /// </summary>
    /// <param name="kind">The kind of hint.</param>
    [Theory]
    [InlineData("wbr")]
    [InlineData("zws")]
    [InlineData("shy")]
    public void PrintMarkLibrary_BreakHints_LinkText_DescriptionIsTheOriginalTextWithoutAHyphen(string kind)
    {
        // Act
        using var pdf = Compile($"See [{TokenOf(kind)}](https://example.com/x) and [short<wbr>er&shy;link](https://example.com/y) now.\n", out var result);

        // Assert: the link is drawn over several lines, with a hyphen only for the soft hyphen
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(kind == "shy", pdf.Lines(0).Any(line => line.Text.EndsWith('-')));

        // Assert: every area of the long link says the whole original word, the short one says its text without hints
        var links = pdf.Links(0);
        var broken = links.Where(link => link.Contents!.Length > 20).ToList();
        Assert.True(broken.Count >= 2, "The link must break over several lines.");
        Assert.All(broken, link => Assert.Equal(Whole, link.Contents));
        Assert.Contains(links, link => link.Contents == string.Concat("short", "er", "link"));
        Assert.DoesNotContain(links, link => link.Contents!.Contains('-', StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Writes a project and its files to a scratch folder, compiles it, and opens the result.
    /// </summary>
    /// <param name="yaml">The text of the project file; the file <c>a.md</c> and a picture <c>pic.png</c> are next to it.</param>
    /// <param name="markdown">The text of <c>a.md</c>.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback BuildProject(string yaml, string markdown, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        File.WriteAllBytes(Path.Join(scratch.Path, "pic.png"), TestImages.Png(40, 40));
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler().Compile(project, out result));
    }

    /// <summary>
    ///     Proves that the hints do not make the output depend on anything but the input: two builds give the same bytes, and
    ///     the PDF/A checks and the accessibility checks pass for a document with every kind of hint in a paragraph, a table, a
    ///     heading, and inline code.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    public void PrintMarkLibrary_BreakHints_Output_IsDeterministicAndPdfAAndPdfUaValid(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero) };
        var markdown =
            "# Hints<wbr>and&shy;more\n\n"
            + $"One {TokenOf("wbr")} two {TokenOf("shy")} three {TokenOf("zws")}.\n\n"
            + $"| Name | Note |\n| --- | --- |\n| {TokenOf("shy")} | {TokenOf("wbr")} |\n\n"
            + $"Code <code>{TokenOf("shy")}</code> and `{string.Join("\u00AD", Pieces)}`.\n";

        // Act
        var first = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out var result);
        var second = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Matches(new Regex("One " + Whole + " two " + Whole + " three " + Whole, RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.FoldedAllText);
    }
}
