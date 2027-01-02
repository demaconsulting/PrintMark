using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Compiler-level tests for the fallback fonts of the host (<see cref="CompileOptions.FallbackFonts"/>): the acceptance
///     case (Japanese and Chinese words, no theme, no scope for fonts, no installed font), both kinds of compilation (plain
///     sources and a project), the order with the theme fonts and the installed fonts, the places that draw text, the
///     messages, the diagnostics of a font that cannot be used, the split between theme fonts (read through the content
///     scope) and host fonts (never read through it), and the determinism and validity (PDF/A and PDF/UA) of the output.
///     The fonts are fixtures; the tests never look at the fonts of the machine.
/// </summary>
public class PrintMarkCompilerHostFallbackFontTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     The text of the acceptance case: Japanese and Chinese words in Latin text.
    /// </summary>
    private const string Acceptance = "Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.\n";

    /// <summary>
    ///     The theme that defines the CJK fixture font next to the theme and does not name it.
    /// </summary>
    private const string DefinedOnlyTheme = "printmark-theme: 1\nfonts: {Cjk: {regular: PrintMarkTestCjk-Regular.ttf}}\n";

    /// <summary>
    ///     Gets the CJK fixture font as a host font.
    /// </summary>
    private static FontSource Cjk => CustomFontsHostFallbackTests.Host("PrintMarkTestCjk-Regular.ttf");

    /// <summary>
    ///     Makes the options of a compilation with host fonts and no installed font (a face source that fails when asked).
    /// </summary>
    /// <param name="fonts">The host fonts.</param>
    /// <returns>The options.</returns>
    private static CompileOptions Options(params FontSource[] fonts) => new()
    {
        FallbackFonts = fonts,
        CreationDate = Date,
        SystemFaceSource = () => throw new InvalidOperationException("The installed fonts must not be consulted.")
    };

    /// <summary>
    ///     Compiles one Markdown text without a theme.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] Compile(string markdown, CompileOptions options, out CompileResult result) =>
        new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result);

    /// <summary>
    ///     Compiles a strict project of one Markdown file below a scratch folder.
    /// </summary>
    /// <param name="markdown">The text of the Markdown file.</param>
    /// <param name="options">The compiler options.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="extraProject">More lines of the project file.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] CompileStrictProject(string markdown, CompileOptions options, out CompileResult result, string extraProject = "")
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\nfiles: [a.md]\n" + extraProject);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options).Compile(project, out result);
    }

    /// <summary>
    ///     Gets the letters that the pages draw, without white space.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The letters.</returns>
    private static List<PdfLetter> VisibleLetters(PdfReadback pdf) =>
        Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Letters).Where(letter => !string.IsNullOrWhiteSpace(letter.Text)).ToList();

    /// <summary>
    ///     Reads a fixture font.
    /// </summary>
    /// <param name="name">The file name of the fixture.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", name));

    /// <summary>
    ///     Proves the acceptance case: plain sources, a host CJK font, no theme, no resolver for fonts, and no installed font
    ///     draw <c>Japanese 日本語 and Chinese 中文.</c> without a diagnostic, the Latin text keeps its style font (Liberation
    ///     Sans), the ideographs are drawn with the host font, the text of the file has them (so the text mapping is right),
    ///     and the embedded subset holds the glyphs that are drawn.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostFallbackFonts_AcceptanceText_IsCleanAndLatinKeepsStyleFont()
    {
        // Act
        var bytes = Compile(Acceptance, Options(Cjk), out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: nothing to report
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.MissingGlyph or DiagnosticCodes.FontProblem or DiagnosticCodes.SystemFontUsed);
        Assert.Contains("Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.", pdf.FoldedAllText, StringComparison.Ordinal);

        // Assert: the Latin letters use Liberation Sans, the ideographs one other font that is the host font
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
    ///     Proves that the option reaches a compilation of a loaded project as well (the options of a compilation are copied
    ///     field by field, and a field that is not copied is silently ignored): a strict project is clean, and a font that
    ///     cannot be used is reported in it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_ProjectCompile_AppliesTheFontsToo()
    {
        // Act
        var bytes = CompileStrictProject(Acceptance, Options(Cjk), out var result);
        using var pdf = PdfReadback.Open(bytes);
        _ = CompileStrictProject(Acceptance, Options(CustomFontsHostFallbackTests.Host("PrintMarkTestLocked-Regular.ttf")), out var refused);

        // Assert: the project draws the ideographs with the host font and is strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.All(VisibleLetters(pdf).Where(l => l.Text is "\u65E5" or "\u4E2D"), l => Assert.Contains("PrintMarkTestCJK", l.FontName, StringComparison.Ordinal));

        // Assert: the font that cannot be used is reported in the project compilation too, and the strict project fails
        Assert.False(refused.Success);
        Assert.Contains(refused.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error && d.Source == "PrintMarkTestLocked-Regular.ttf");
        Assert.Equal(5, refused.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
    }

    /// <summary>
    ///     Proves that a character that the host font lacks is still replaced by a question mark and reported once as PM0035,
    ///     with the fonts of the compilation named as searched and the host route in the advice, and that a strict project
    ///     fails.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_UncoveredCharacter_StillPM0035AndNamesTheHostFonts()
    {
        // Act: Hangul, which the CJK fixture does not have
        var bytes = Compile("Hangul \uD55C \uD55C and \u65E5.\n", Options(Cjk), out var result);
        _ = CompileStrictProject("Hangul \uD55C.\n", Options(Cjk), out var strict);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("U+D55C", warning.Message, StringComparison.Ordinal);
        Assert.Contains("the fallback fonts of the compilation", warning.Message, StringComparison.Ordinal);
        Assert.Contains("'typography.fallback-fonts' of the theme or to 'CompileOptions.FallbackFonts'", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Hangul ? ? and \u65E5.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.False(strict.Success);
        Assert.Single(strict.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that text that the bundled fonts cover is not changed by the option: the same Latin text gives the same
    ///     bytes with a host font and without, because a font that draws nothing is not embedded.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostFallbackFonts_BundledText_IsByteIdenticalWithAndWithoutTheOption()
    {
        // Arrange
        const string markdown = "# Title\n\nPlain text with a check \u2713 and an arrow \u2192, caf\u00E9.\n";

        // Act
        var with = Compile(markdown, Options(Cjk), out _);
        var without = Compile(markdown, Options(), out _);

        // Assert
        Assert.Equal(without, with);
    }

    /// <summary>
    ///     Proves the order of the chain: the theme fallback font draws what it has (the ideograph that both have), the host
    ///     font draws what the theme font lacks (Hangul), nothing is replaced, and the embedded font names show which drew
    ///     what.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_ThemeFontsComeFirstThenHostFonts()
    {
        // Arrange: the theme names the CJK font (U+4E2D, and no Hangul) and the host gives the script font (U+4E2D and Hangul)
        var theme = "printmark-theme: 1\nfonts: {Cjk: {regular: PrintMarkTestCjk-Regular.ttf}}\ntypography: {fallback-fonts: [Cjk]}\n";
        var options = new CompileOptions
        {
            Resources = new MemoryResources().Add("PrintMarkTestCjk-Regular.ttf", Fixture("PrintMarkTestCjk-Regular.ttf")),
            Themes = [new ThemeSource("theme", theme)],
            FallbackFonts = [CustomFontsHostFallbackTests.Host("PrintMarkTestScripts-Regular.ttf")],
            CreationDate = Date,
            SystemFaceSource = () => throw new InvalidOperationException("The installed fonts must not be consulted.")
        };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", "Text \u4E2D \uD55C end.\n")], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var letters = VisibleLetters(pdf);
        Assert.Contains("PrintMarkTestCJK", Assert.Single(letters, l => l.Text == "\u4E2D").FontName, StringComparison.Ordinal);
        // The script fixture has no PostScript name, so the font of the Hangul syllable is the one that is neither of the others
        var hangul = Assert.Single(letters, l => l.Text == "\uD55C").FontName;
        Assert.DoesNotContain("PrintMarkTestCJK", hangul, StringComparison.Ordinal);
        Assert.DoesNotContain("LiberationSans", hangul, StringComparison.Ordinal);
        Assert.Contains("Text \u4E2D \uD55C end.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the host fonts come before the installed fonts: with both, the host font draws what it has and the
    ///     installed font draws only the rest and is reported once for that alone.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_WithSystemFonts_HostFontDrawsWhatItHasAndInstalledFontTheRest()
    {
        // Arrange: U+4E2D is in the host font and in the installed fixture, the Hangul syllable only in the installed fixture
        var options = new CompileOptions
        {
            FallbackFonts = [Cjk],
            CreationDate = Date,
            UseSystemFonts = true,
            SystemFaceSource = () => [FontLibrarySystemFontTests.Installed("PrintMarkTestScripts-Regular.ttf")]
        };

        // Act
        var bytes = Compile("Text \u4E2D \uD55C end.\n", options, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.Contains("U+D55C", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("U+4E2D", note.Message, StringComparison.Ordinal);
        var letters = VisibleLetters(pdf);
        Assert.Contains("PrintMarkTestCJK", Assert.Single(letters, l => l.Text == "\u4E2D").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("PrintMarkTestCJK", Assert.Single(letters, l => l.Text == "\uD55C").FontName, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that with the option set and installed fonts off no installed font is ever consulted, for text that the
    ///     host font covers and for text that nothing covers.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_WithoutSystemFonts_NeverConsultsTheInstalledFonts()
    {
        // Arrange: the face source of Options fails when asked
        var options = Options(Cjk);

        // Act
        _ = Compile(Acceptance, options, out var covered);
        _ = Compile("Hangul \uD55C.\n", options, out var uncovered);

        // Assert
        Assert.DoesNotContain(covered.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Single(uncovered.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
    }

    /// <summary>
    ///     Proves that fonts that cannot be used (a license that forbids embedding, a damaged font, empty content) are each
    ///     reported as PM0018 (Error) with the name of the font, in every compilation of the compiler and once in each, that
    ///     the fonts that can be used still draw, and that a character that only a bad font had is reported as PM0035.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_FontProblems_AreReportedOncePerCompilationAsPM0018()
    {
        // Arrange: three fonts that cannot be used and the CJK font; the locked font has U+4E2E, which nothing else has
        var compiler = new PrintMarkCompiler(Options(
            CustomFontsHostFallbackTests.Host("PrintMarkTestLocked-Regular.ttf"),
            CustomFontsHostFallbackTests.Host("PrintMarkTestBroken-Regular.ttf"),
            new FontSource("empty.ttf", ReadOnlyMemory<byte>.Empty),
            Cjk));
        var sources = new[] { new MarkdownSource("doc.md", "Words \u65E5\u672C and \u4E2E.\n") };

        // Act: twice with one compiler
        var firstBytes = compiler.Compile(sources, out var first);
        var secondBytes = compiler.Compile(sources, out var second);
        using var pdf = PdfReadback.Open(firstBytes);

        // Assert: each result reports each font once, in the order of the list
        foreach (var result in new[] { first, second })
        {
            var problems = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.FontProblem).ToList();
            Assert.Equal(["PrintMarkTestLocked-Regular.ttf", "PrintMarkTestBroken-Regular.ttf", "empty.ttf"], problems.Select(d => d.Source));
            Assert.All(problems, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
            Assert.False(result.Success);

            // The character that only the locked font has is missing; the ideographs of the good font are drawn
            var missing = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
            Assert.Contains("U+4E2E", missing.Message, StringComparison.Ordinal);
        }

        Assert.Equal(firstBytes, secondBytes);
        Assert.Contains("Words \u65E5\u672C and ?.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that constructing a compiler with a font that cannot be used does not throw or read anything (the fonts are
    ///     loaded by the first compilation), and that a font of the options is never read through the resolver or the scope
    ///     of the content.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_BadFontDoesNotThrow_AndTheContentResolverIsNeverAsked()
    {
        // Arrange: a resolver that fails when asked for anything
        var options = new CompileOptions
        {
            FallbackFonts = [new FontSource("garbage.ttf", new byte[] { 1, 2, 3, 4 }), Cjk],
            Resources = new ThrowingResolver(),
            CreationDate = Date
        };

        // Act
        var compiler = new PrintMarkCompiler(options);
        var bytes = compiler.Compile([new MarkdownSource("doc.md", "\u65E5\u672C\n")], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.Equal("garbage.ttf", Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem).Source);
        Assert.Contains("\u65E5\u672C", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the split between the fonts of the content and the fonts of the host: a font that the theme names is read
    ///     through the content scope, which refuses a file outside of its roots (PM0018), while the same bytes given by the
    ///     host are not read through the scope and draw the characters, in one compilation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_HostFontIsNotReadByTheContentScope()
    {
        // Arrange: the font file lies outside the root of the content scope; the host has its own scope for it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "content"));
        Directory.CreateDirectory(Path.Join(scratch.Path, "fonts"));
        File.WriteAllBytes(Path.Join(scratch.Path, "fonts", "cjk.ttf"), Fixture("PrintMarkTestCjk-Regular.ttf"));
        using var contentScope = Scope.Contained(Path.Join(scratch.Path, "content"), ["."], LinkMode.Within);
        using var hostScope = Scope.Trusted(Path.Join(scratch.Path, "fonts"));
        var theme = new ThemeSource("theme", "printmark-theme: 1\nfonts: {Cjk: {regular: ../fonts/cjk.ttf}}\ntypography: {fallback-fonts: [Cjk]}\n");

        // Act: the theme route is refused by the scope of the content; the host route is not subject to it
        var themeOnly = new PrintMarkCompiler(new CompileOptions { Resources = contentScope, Themes = [theme], CreationDate = Date });
        _ = themeOnly.Compile([new MarkdownSource("doc.md", Acceptance)], out var refused);
        var hostOnly = new PrintMarkCompiler(new CompileOptions { Resources = contentScope, FallbackFonts = [FontSource.FromFile(hostScope, "cjk.ttf")], CreationDate = Date });
        var bytes = hostOnly.Compile([new MarkdownSource("doc.md", Acceptance)], out var drawn);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        var problem = Assert.Single(refused.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Equal(5, refused.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
        Assert.DoesNotContain(drawn.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that no name selects a host font: the text of a picture that asks for the family that the font declares (and
    ///     for the relabeled family) gets the bundled face, and a host font that declares the family of the text it draws
    ///     does not change the face of that text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostFallbackFonts_HostFontIsNotSelectableByName()
    {
        // Arrange: Latin text in an SVG that asks for the declared family of the host font, and for the relabeled family
        var svg = System.Text.Encoding.UTF8.GetBytes(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\">"
            + "<text x=\"10\" y=\"20\" font-size=\"16\" font-family=\"PrintMark Test CJK\">Declared</text>"
            + "<text x=\"10\" y=\"44\" font-size=\"16\" font-family=\"host-fallback: PrintMark Test CJK\">Relabeled</text></svg>");
        var options = new CompileOptions
        {
            FallbackFonts = [Cjk],
            Resources = new MemoryResources().Add("names.svg", svg),
            CreationDate = Date
        };

        // Act
        var bytes = Compile("![Names](names.svg)\n", options, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: every letter is drawn with a bundled font, and the host font is not even embedded
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Declared", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Relabeled", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.All(VisibleLetters(pdf), l => Assert.DoesNotContain("PrintMarkTestCJK", l.FontName, StringComparison.Ordinal));
        Assert.DoesNotContain("PrintMarkTestCJK", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every place that draws text uses the host fallback font: body text, a heading and its bookmark, a
    ///     table cell and its header, a list item, a block quotation, an admonition, inline code, a figure caption, the
    ///     header and the footer of the page template, and the text of a vector picture, with no diagnostic and with each
    ///     ideograph drawn.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostFallbackFonts_EveryPlaceThatDrawsText_UsesTheHostFont()
    {
        // Arrange
        const string theme = "printmark-theme: 1\n"
            + "constants: {org: \"\u65E5\u672C\"}\n"
            + "page-templates:\n  default:\n    size: letter\n    header:\n      all:\n        left: {text: \"{theme.org}\"}\n"
            + "    footer:\n      all:\n        center: {text: \"\u4E2D\u6587 {page}\"}\n";
        const string markdown = "# Heading \u65E5\n\nBody \u672C text.\n\n| Key \u8A9E | Value |\n| --- | --- |\n| cell \u4E2D | x |\n\n"
            + "- item \u6587\n\n> quote \u65E5\n\n::: note\nadmonition \u672C\n:::\n\nInline `code \u8A9E` here.\n";
        var svg = System.Text.Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"40\" viewBox=\"0 0 200 40\"><rect width=\"200\" height=\"40\" fill=\"#eee\"/><text x=\"10\" y=\"28\" font-size=\"20\" font-family=\"Liberation Sans\">Label \u4E2D</text></svg>");
        var options = new CompileOptions
        {
            FallbackFonts = [Cjk],
            Resources = new MemoryResources().Add("label.svg", svg),
            Themes = [new ThemeSource("theme", theme)],
            CreationDate = Date,
            SystemFaceSource = () => throw new InvalidOperationException("The installed fonts must not be consulted.")
        };

        // Act
        var bytes = Compile(markdown + "\n![Caption \u6587](label.svg)\n", options, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        foreach (var expected in new[] { "Heading \u65E5", "Body \u672C text.", "Key \u8A9E", "cell \u4E2D", "item \u6587", "quote \u65E5", "admonition \u672C", "code \u8A9E", "\u4E2D\u6587 1", "Label \u4E2D" })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("?", text, StringComparison.Ordinal);
        var drawn = VisibleLetters(pdf).Where(l => l.Text is { Length: > 0 } t && t[0] >= '\u3000').ToList();
        Assert.True(drawn.Count >= 13, $"every ideograph is drawn, found {drawn.Count}");
        Assert.All(drawn, l => Assert.Contains("PrintMarkTestCJK", l.FontName, StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the output is byte-deterministic: the same input compiled twice gives the same bytes, with and without
    ///     PDF/A, and that a PDF/A-3 file at each level has no finding and is accessible, with the characters as text and the
    ///     embedded subsets holding what is drawn.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_HostFallbackFonts_OutputIsDeterministicAndValid(PdfALevel? level)
    {
        // Arrange: the characters in a heading, body text, bold text, a list, and a table
        const string markdown = "# Status \u65E5\n\nBody \u4E2D \u6587, **bold \u672C**.\n\n- \u4E2D item\n\n| A | B |\n| - | - |\n| \u4E2D | \u8A9E |\n";
        var options = new CompileOptions { FallbackFonts = [Cjk], CreationDate = Date, PdfA = level };

        // Act
        var first = Compile(markdown, options, out var result);
        var second = Compile(markdown, options, out _);
        var third = new PrintMarkCompiler(new CompileOptions { FallbackFonts = [Cjk], CreationDate = Date, PdfA = level }).Compile([new MarkdownSource("doc.md", markdown)], out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(first, third);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Contains("\u65E5", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("\u8A9E", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
        var embedded = EmbeddedFontReadback.ByFont(pdf);
        Assert.True(embedded.Count >= 2, "the bundled font and the host font are embedded");
        Assert.All(embedded.Values, font => Assert.Equal(font.Drawn.Order(), font.Embedded.Order()));
    }

    /// <summary>
    ///     Proves that compilations that run at the same time on one compiler share the loaded fonts safely: every one gives
    ///     the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_ParallelCompiles_SharedFontsGiveTheSameBytes()
    {
        // Arrange
        var compiler = new PrintMarkCompiler(Options(Cjk));
        var sources = new[] { new MarkdownSource("doc.md", Acceptance) };
        var expected = compiler.Compile(sources, out _);
        var results = new byte[8][];

        // Act
        Parallel.For(0, results.Length, new ParallelOptions { CancellationToken = TestContext.Current.CancellationToken }, index => results[index] = compiler.Compile(sources, out _));

        // Assert
        Assert.All(results, bytes => Assert.Equal(expected, bytes));
    }

    /// <summary>
    ///     Proves that the fonts of a project that the compiler shares are not changed by a compilation with host fonts: the
    ///     same project compiled by a compiler without host fonts afterwards has the characters replaced again.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_HostFallbackFonts_ProjectFontsAreNotChanged_ByACompilationWithHostFonts()
    {
        // Arrange: a project whose theme defines (and does not name) a font, loaded once
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes"));
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "PrintMarkTestCjk-Regular.ttf"), Fixture("PrintMarkTestCjk-Regular.ttf"));
        File.WriteAllText(Path.Join(scratch.Path, "themes", "t.yaml"), DefinedOnlyTheme);
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), Acceptance);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        _ = new PrintMarkCompiler(Options(Cjk)).Compile(project, out var withHost);
        _ = new PrintMarkCompiler(Options()).Compile(project, out var without);

        // Assert
        Assert.DoesNotContain(withHost.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(5, without.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
    }
}
