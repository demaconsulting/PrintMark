using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Compiler-level tests for the theme fallback fonts (<c>typography.fallback-fonts</c>): the acceptance case (Japanese
///     and Chinese words, strict clean, with no installed font, the Latin text keeping its style font), the places that
///     draw text (body, table, heading, caption, inline code, admonition, header and footer, SVG text), the order with
///     installed fonts, the messages, the diagnostics of a name or a font that is wrong, and the determinism and validity
///     (PDF/A and PDF/UA) of the output. The fonts are fixtures; the tests never look at the fonts of the machine.
/// </summary>
public class PrintMarkCompilerThemeFallbackFontTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     The text of the acceptance case: Japanese and Chinese words in Latin text.
    /// </summary>
    private const string Acceptance = "Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.\n";

    /// <summary>
    ///     The theme that defines the CJK fixture font and names it as the fallback font.
    /// </summary>
    private const string FallbackTheme = "printmark-theme: 1\nfonts: {Cjk: {regular: PrintMarkTestCjk-Regular.ttf}}\ntypography: {fallback-fonts: [Cjk]}\n";

    /// <summary>
    ///     The theme that defines the CJK fixture font and does not name it.
    /// </summary>
    private const string DefinedOnlyTheme = "printmark-theme: 1\nfonts: {Cjk: {regular: PrintMarkTestCjk-Regular.ttf}}\n";

    /// <summary>
    ///     Reads a fixture font.
    /// </summary>
    /// <param name="name">The file name of the fixture.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", name));

    /// <summary>
    ///     Makes the resources of a compilation: the CJK fixture font beside the theme, and more files.
    /// </summary>
    /// <param name="files">The extra files by name.</param>
    /// <returns>The resources.</returns>
    private static MemoryResources Resources(params (string Name, byte[] Bytes)[] files)
    {
        var memory = new MemoryResources().Add("PrintMarkTestCjk-Regular.ttf", Fixture("PrintMarkTestCjk-Regular.ttf"));
        foreach (var (name, bytes) in files)
        {
            memory = memory.Add(name, bytes);
        }

        return memory;
    }

    /// <summary>
    ///     Compiles one Markdown text with a theme from memory.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The text of the theme.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="pdfa">The PDF/A level, or <see langword="null"/> for none.</param>
    /// <param name="files">The extra resources.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] Compile(string markdown, string theme, out CompileResult result, PdfALevel? pdfa = null, params (string Name, byte[] Bytes)[] files)
    {
        var options = new CompileOptions
        {
            Resources = Resources(files),
            Themes = [new ThemeSource("fallback", theme)],
            CreationDate = Date,
            PdfA = pdfa,
            SystemFaceSource = () => throw new InvalidOperationException("The installed fonts must not be consulted.")
        };
        return new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result);
    }

    /// <summary>
    ///     Compiles a strict project of one Markdown file with a theme file and the CJK font below a scratch folder, with no
    ///     installed font.
    /// </summary>
    /// <param name="markdown">The text of the Markdown file.</param>
    /// <param name="theme">The text of the theme.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="options">The compiler options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] CompileStrictProject(string markdown, string theme, out CompileResult result, CompileOptions? options = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes"));
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCjk-Regular.ttf"), Path.Join(scratch.Path, "themes", "PrintMarkTestCjk-Regular.ttf"));
        File.WriteAllText(Path.Join(scratch.Path, "themes", "t.yaml"), theme);
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\nfiles: [a.md]\ntheme: [themes/t.yaml]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options ?? new CompileOptions { CreationDate = Date }).Compile(project, out result);
    }

    /// <summary>
    ///     Gets the letters that the pages draw, without white space.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The letters.</returns>
    private static List<PdfLetter> VisibleLetters(PdfReadback pdf) =>
        Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Letters).Where(letter => !string.IsNullOrWhiteSpace(letter.Text)).ToList();

    /// <summary>
    ///     Proves the acceptance case: a strict project with the CJK font named as the fallback font and no installed font
    ///     draws <c>Japanese 日本語 and Chinese 中文.</c> without a diagnostic, the Latin text keeps its style font
    ///     (Liberation Sans), the ideographs are drawn with the theme font, the text of the file has them (so the text
    ///     mapping is right), and the embedded subset holds the glyphs that are drawn.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FallbackFonts_AcceptanceText_IsStrictCleanAndLatinKeepsStyleFont()
    {
        // Act: no installed font can be asked (a face source that fails), strict
        var guarded = new CompileOptions
        {
            SystemFaceSource = () => throw new InvalidOperationException("The installed fonts must not be consulted."),
            CreationDate = Date
        };
        var bytes = CompileStrictProject(Acceptance, FallbackTheme, out var result, guarded);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.MissingGlyph or DiagnosticCodes.FontProblem or DiagnosticCodes.SystemFontUsed);
        Assert.Contains("Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.", pdf.FoldedAllText, StringComparison.Ordinal);

        // Assert: the Latin letters use Liberation Sans, the ideographs one other font that is the theme font
        var letters = VisibleLetters(pdf);
        var ideographs = letters.Where(l => l.Text is { } t && "\u65E5\u672C\u8A9E\u4E2D\u6587".Contains(t, StringComparison.Ordinal)).ToList();
        Assert.Equal(5, ideographs.Count);
        Assert.All(letters.Except(ideographs), l => Assert.Contains("LiberationSans", l.FontName, StringComparison.Ordinal));
        Assert.All(ideographs, l => Assert.Contains("PrintMarkTestCJK", l.FontName, StringComparison.Ordinal));
        Assert.Single(ideographs.Select(l => l.FontName).Distinct());

        // Assert: the embedded subsets hold what is drawn, and the file is accessible
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.All(EmbeddedFontReadback.ByFont(pdf).Values, font => Assert.Equal(font.Drawn.Order(), font.Embedded.Order()));
    }

    /// <summary>
    ///     Proves the same input without the key: the characters are replaced and reported once each (PM0035), the message
    ///     names the theme fallback fonts before <c>--system-fonts</c>, and a strict project fails.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeFallbackFonts_WithoutTheKey_ReportsPM0035WithTheThemeSuggestionFirst()
    {
        // Act: the font is defined but no list names it
        _ = CompileStrictProject(Acceptance, DefinedOnlyTheme, out var strict);
        var bytes = Compile(Acceptance, DefinedOnlyTheme, out var plain);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        var warnings = plain.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingGlyph).ToList();
        Assert.Equal(5, warnings.Count);
        Assert.All(warnings, w => Assert.Equal(DiagnosticSeverity.Warning, w.Severity));
        var message = warnings[0].Message;
        Assert.Contains("U+65E5", message, StringComparison.Ordinal);
        Assert.Contains("'typography.fallback-fonts'", message, StringComparison.Ordinal);
        Assert.Contains("--system-fonts", message, StringComparison.Ordinal);
        Assert.True(message.IndexOf("typography.fallback-fonts", StringComparison.Ordinal) < message.IndexOf("--system-fonts", StringComparison.Ordinal));
        Assert.Contains("Japanese ??? and Chinese ??.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.False(strict.Success);
        Assert.Equal(5, strict.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph && d.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>
    ///     Proves that every place that draws text uses the theme fallback font: body text, a heading and its bookmark, a
    ///     table cell and its header, a list item, a block quotation, an admonition, inline code, a figure caption, and the
    ///     header and the footer of the page template (a field text with the characters in it), with no diagnostic and
    ///     with each ideograph drawn.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FallbackFonts_EveryPlaceThatDrawsText_UsesTheThemeFont()
    {
        // Arrange
        const string theme = FallbackTheme
            + "constants: {org: \"\u65E5\u672C\"}\n"
            + "page-templates:\n  default:\n    size: letter\n    header:\n      all:\n        left: {text: \"{theme.org}\"}\n"
            + "    footer:\n      all:\n        center: {text: \"\u4E2D\u6587 {page}\"}\n";
        const string markdown = "# Heading \u65E5\n\nBody \u672C text.\n\n| Key \u8A9E | Value |\n| --- | --- |\n| cell \u4E2D | x |\n\n"
            + "- item \u6587\n\n> quote \u65E5\n\n::: note\nadmonition \u672C\n:::\n\nInline `code \u8A9E` here.\n";
        var svg = System.Text.Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"40\" viewBox=\"0 0 200 40\"><rect width=\"200\" height=\"40\" fill=\"#eee\"/><text x=\"10\" y=\"28\" font-size=\"20\" font-family=\"Liberation Sans\">Label \u4E2D</text></svg>");

        // Act
        var bytes = Compile(markdown + "\n![Caption \u6587](label.svg)\n", theme, out var result, null, ("label.svg", svg));
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        foreach (var expected in new[] { "Heading \u65E5", "Body \u672C text.", "Key \u8A9E", "cell \u4E2D", "item \u6587", "quote \u65E5", "admonition \u672C", "code \u8A9E", "\u4E2D\u6587 1" })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("?", text, StringComparison.Ordinal);
        var drawn = VisibleLetters(pdf).Where(l => l.Text is { Length: > 0 } t && t[0] >= '\u3000').ToList();
        Assert.True(drawn.Count >= 12, $"every ideograph is drawn, found {drawn.Count}");
        Assert.All(drawn, l => Assert.Contains("PrintMarkTestCJK", l.FontName, StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the text of a vector picture (an SVG file) is drawn with the theme fallback font as text of the
    ///     page: no pixel fallback (no PM0038, no image in the file), no question mark, the characters are in the text of
    ///     the file, and the Latin label keeps its font.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FallbackFonts_SvgText_IsVectorTextWithTheThemeFont()
    {
        // Arrange: a diagram-like SVG with a box and a label that has Latin and CJK words
        var svg = System.Text.Encoding.UTF8.GetBytes(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#fff\" stroke=\"#000\"/>"
            + "<text x=\"120\" y=\"36\" font-size=\"20\" text-anchor=\"middle\" font-family=\"Liberation Sans\">Start \u65E5\u672C\u8A9E</text></svg>");

        // Act
        var bytes = Compile("![Flow](flow.svg)\n", FallbackTheme, out var result, null, ("flow.svg", svg));
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.VectorFallback or DiagnosticCodes.MissingGlyph);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain("/Subtype /Image", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains("Start \u65E5\u672C\u8A9E", pdf.FoldedAllText, StringComparison.Ordinal);
        var letters = VisibleLetters(pdf);
        Assert.All(letters.Where(l => l.Text is "\u65E5" or "\u672C" or "\u8A9E"), l => Assert.Contains("PrintMarkTestCJK", l.FontName, StringComparison.Ordinal));
        Assert.All(letters.Where(l => l.Text is "S" or "t" or "a" or "r"), l => Assert.Contains("LiberationSans", l.FontName, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the same SVG without the key is not drawn as vector text: the picture falls back to pixels (PM0038)
    ///     with the character named, because no font has it, so that the theme key is what keeps the picture vector.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FallbackFonts_SvgText_WithoutTheKey_FallsBackToPixelsNamingTheCharacter()
    {
        // Arrange
        var svg = System.Text.Encoding.UTF8.GetBytes(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><text x=\"10\" y=\"36\" font-size=\"20\" font-family=\"Liberation Sans\">Start \u65E5</text></svg>");

        // Act
        _ = Compile("![Flow](flow.svg)\n", DefinedOnlyTheme, out var result, null, ("flow.svg", svg));

        // Assert
        var fallback = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Contains("U+65E5", fallback.Message, StringComparison.Ordinal);
        Assert.Contains("fallback fonts of the theme", fallback.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the order with installed fonts: with the key and <c>UseSystemFonts</c> both, the theme font draws what it
    ///     has (the installed font does not draw it and is not reported for it), the installed font draws the rest and is
    ///     reported once, and nothing is replaced.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeFallbackFonts_WithSystemFonts_ThemeFontDrawsWhatItHasAndInstalledFontTheRest()
    {
        // Arrange: U+4E2D is in the theme font and in the installed fixture, the Hangul syllable only in the installed fixture
        var options = new CompileOptions
        {
            Resources = Resources(),
            Themes = [new ThemeSource("fallback", FallbackTheme)],
            CreationDate = Date,
            UseSystemFonts = true,
            SystemFaceSource = () => [FontLibrarySystemFontTests.Installed("PrintMarkTestScripts-Regular.ttf")]
        };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", "Text \u4E2D \uD55C end.\n")], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.Contains("U+D55C", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("U+4E2D", note.Message, StringComparison.Ordinal);
        var letters = VisibleLetters(pdf);
        Assert.Contains("PrintMarkTestCJK", Assert.Single(letters, l => l.Text == "\u4E2D").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("PrintMarkTestCJK", Assert.Single(letters, l => l.Text == "\uD55C").FontName, StringComparison.Ordinal);
        Assert.Contains("Text \u4E2D \uD55C end.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that with the key set and installed fonts off no installed font is ever consulted: the face source of
    ///     the compiler options is never asked, for text that the theme font covers and for text that nothing covers.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeFallbackFonts_KeyWithoutSystemFonts_NeverConsultsTheInstalledFonts()
    {
        // Arrange
        var asked = 0;
        var options = new CompileOptions
        {
            Resources = Resources(),
            Themes = [new ThemeSource("fallback", FallbackTheme)],
            CreationDate = Date,
            SystemFaceSource = () =>
            {
                asked++;
                throw new InvalidOperationException("The installed fonts must not be consulted.");
            }
        };

        // Act: the second text has a character that no font has
        _ = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", Acceptance)], out var covered);
        _ = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", "Hangul \uD55C.\n")], out var uncovered);

        // Assert
        Assert.Equal(0, asked);
        Assert.DoesNotContain(covered.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        var warning = Assert.Single(uncovered.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Contains("U+D55C", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Hangul", warning.Message, StringComparison.Ordinal);
        Assert.Contains("not in any of the bundled fonts or the fallback fonts of the theme", warning.Message, StringComparison.Ordinal);
        Assert.Contains("add a font that has it to 'typography.fallback-fonts'", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text that the bundled fonts cover is not changed by the key: the same Latin text gives the same
    ///     bytes with the key and without it (the font is defined in both), so the key only acts on missing characters.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FallbackFonts_BundledText_IsByteIdenticalWithAndWithoutTheKey()
    {
        // Arrange
        const string markdown = "# Title\n\nPlain text with a check \u2713 and an arrow \u2192, caf\u00E9.\n";

        // Act
        var with = Compile(markdown, FallbackTheme, out _);
        var without = Compile(markdown, DefinedOnlyTheme, out _);

        // Assert: the key lists the font, which is embedded only when it draws something, so the files are the same
        Assert.Equal(without, with);
    }

    /// <summary>
    ///     Proves that the output is byte-deterministic: the same input compiled twice gives the same bytes, with and
    ///     without PDF/A, and that a PDF/A-3 file at each level has no finding and is accessible, with the characters as
    ///     text and the embedded subsets holding what is drawn.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_ThemeFallbackFonts_OutputIsDeterministicAndValid(PdfALevel? level)
    {
        // Arrange: the characters in a heading, body text, bold text, a list, and a table
        const string markdown = "# Status \u65E5\n\nBody \u4E2D \u6587, **bold \u672C**.\n\n- \u4E2D item\n\n| A | B |\n| - | - |\n| \u4E2D | \u8A9E |\n";

        // Act
        var first = Compile(markdown, FallbackTheme, out var result, level);
        var second = Compile(markdown, FallbackTheme, out _, level);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("\u65E5", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("\u8A9E", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
        var embedded = EmbeddedFontReadback.ByFont(pdf);
        Assert.True(embedded.Count >= 2, "the bundled font and the theme font are embedded");
        Assert.All(embedded.Values, font => Assert.Equal(font.Drawn.Order(), font.Embedded.Order()));
    }

    /// <summary>
    ///     Proves that a name that the theme does not define under <c>fonts</c> is an error that names the key and the name
    ///     (the compilation fails), and that the other text is still drawn with the question mark and PM0035, so one wrong
    ///     name does not hide the finding about the characters.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeFallbackFonts_UnknownName_IsAnErrorAndTheCharactersAreReported()
    {
        // Arrange
        const string theme = "printmark-theme: 1\ntypography: {fallback-fonts: [NoSuchFont]}\n";

        // Act
        var bytes = Compile(Acceptance, theme, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.False(result.Success);
        var error = Assert.Single(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("'fallback-fonts'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'NoSuchFont'", error.Message, StringComparison.Ordinal);
        Assert.Equal(5, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
        Assert.Contains("Japanese ??? and Chinese ??.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a font file that is not there is reported once as a font problem (an error), that the family then
    ///     draws nothing, and that the characters are reported as missing (the theme key does not hide the problem).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeFallbackFonts_MissingFontFile_IsReportedOnceAndCharactersAreMissing()
    {
        // Arrange
        const string theme = "printmark-theme: 1\nfonts: {Cjk: {regular: gone/Missing.ttf}}\ntypography: {fallback-fonts: [Cjk]}\n";

        // Act
        var bytes = Compile("Text \u65E5 \u4E2D.\n", theme, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Contains("Missing.ttf", problem.Message, StringComparison.Ordinal);
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
        Assert.False(result.Success);
        Assert.Contains("Text ? ?.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a layered theme works through the compiler: the font and the list can be in different themes, and a
    ///     later theme that says <c>none</c> removes the fallback fonts, which brings PM0035 back.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeFallbackFonts_LayeredThemes_ListInOneAndFontInAnother()
    {
        // Arrange
        var options = new CompileOptions
        {
            Resources = Resources(),
            Themes = [new ThemeSource("fonts", DefinedOnlyTheme), new ThemeSource("list", "printmark-theme: 1\ntypography: {fallback-fonts: Cjk}\n")],
            CreationDate = Date
        };
        var cleared = new CompileOptions
        {
            Resources = Resources(),
            Themes = [.. options.Themes, new ThemeSource("clear", "printmark-theme: 1\ntypography: {fallback-fonts: none}\n")],
            CreationDate = Date
        };

        // Act
        _ = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", Acceptance)], out var drawn);
        _ = new PrintMarkCompiler(cleared).Compile([new MarkdownSource("doc.md", Acceptance)], out var removed);

        // Assert
        Assert.DoesNotContain(drawn.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(5, removed.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
    }
}
