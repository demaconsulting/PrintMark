using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Compiler-level tests for the opt-in use of installed fonts (<see cref="CompileOptions.UseSystemFonts"/>): the last
///     resort for a character that no bundled and no theme font has, the note about each installed font that was used
///     (PM0046), and the suggestion of the option in the message about a missing character (PM0035). The installed fonts
///     are the fixture fonts that the tests give through the face source of the compiler options, never the fonts of the
///     machine that runs the tests.
/// </summary>
public class PrintMarkCompilerSystemFontTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Makes options that use the fixture fonts as the installed fonts.
    /// </summary>
    /// <param name="pdfa">The PDF/A level, or <see langword="null"/> for none.</param>
    /// <returns>The options.</returns>
    private static CompileOptions WithInstalledFonts(PdfALevel? pdfa = null) =>
        new()
        {
            UseSystemFonts = true,
            SystemFaceSource = () =>
            [
                FontLibrarySystemFontTests.Installed("PrintMarkTestScripts-Regular.ttf"),
                FontLibrarySystemFontTests.Installed("PrintMarkTestBroken-Regular.ttf"),
                FontLibrarySystemFontTests.Installed("PrintMarkTestScripts-Bold.ttf"),
                FontLibrarySystemFontTests.Installed("PrintMarkTestLocked-Regular.ttf")
            ],
            CreationDate = Date,
            PdfA = pdfa
        };

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c>.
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
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] CompileStrictProject(string markdown, CompileOptions options, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options).Compile(project, out result);
    }

    /// <summary>
    ///     Proves that with the option off nothing about the installed fonts is consulted: a face source that fails when it
    ///     is asked is never asked, the output is the same bytes as without the source, and the character that no bundled
    ///     font has is replaced and reported as missing, without a note about an installed font.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_Off_NeverConsultsTheInstalledFonts()
    {
        // Arrange: a text with a CJK character, a source that counts and fails, and the default options with and without it
        const string markdown = "Text \u4E2D end.\n";
        var asked = 0;
        var guarded = new CompileOptions
        {
            SystemFaceSource = () =>
            {
                asked++;
                throw new InvalidOperationException("The installed fonts must not be consulted.");
            },
            CreationDate = Date
        };

        // Act
        var bytes = Compile(markdown, guarded, out var result);
        var plain = Compile(markdown, new CompileOptions { CreationDate = Date }, out _);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.False(guarded.UseSystemFonts);
        Assert.Equal(0, asked);
        Assert.Equal(plain, bytes);
        Assert.Contains("Text ? end.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that with the option on a character that only an installed font has is drawn with it: no PM0035, the
    ///     character is in the text of the PDF file (the text mapping is right), the surrounding text keeps its bundled
    ///     font, and the installed font is reported once as information.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_On_InstalledFontDrawsTheCharacterOnlyItHas()
    {
        // Arrange
        const string markdown = "Text \u4E2D end.\n";

        // Act
        var bytes = Compile(markdown, WithInstalledFonts(), out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Contains("Text \u4E2D end.", pdf.FoldedAllText, StringComparison.Ordinal);
        var letters = pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ToList();
        var ideograph = Assert.Single(letters, l => l.Text == "\u4E2D");
        Assert.NotEqual(letters[0].FontName, ideograph.FontName);
        Assert.Contains("LiberationSans", letters[0].FontName, StringComparison.Ordinal);
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Contains("PrintMarkTestScripts-Regular.ttf", note.Message, StringComparison.Ordinal);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that an installed font that is used many times (in a heading, in body text, bold, in a table, in a list)
    ///     is reported once for the document.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_On_UsedManyTimes_IsReportedOnce()
    {
        // Arrange
        const string markdown = "# Title \u4E2D\n\nBody \u4E2D and \u6587, **bold \u4E2D**.\n\n- item \u4E2D\n\n| A |\n| - |\n| \u6587 |\n";

        // Act
        _ = Compile(markdown, WithInstalledFonts(), out var result);

        // Assert: one note for the regular face and one for the bold face (two installed faces are used), each once
        var notes = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.SystemFontUsed).ToList();
        Assert.Equal(2, notes.Count);
        Assert.Single(notes, n => n.Message.Contains("PrintMarkTestScripts-Regular.ttf", StringComparison.Ordinal));
        Assert.Single(notes, n => n.Message.Contains("PrintMarkTestScripts-Bold.ttf", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
    }

    /// <summary>
    ///     Proves that a strict project accepts the note about an installed font (information never fails a strict build),
    ///     and that a character that no installed font has is still an error there: PM0035 stays, without the suggestion of
    ///     the option that is on.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_On_StrictProject_AcceptsTheNoteAndKeepsPM0035ForTheRest()
    {
        // Act: a character an installed font has, then one that only the face that forbids embedding has
        _ = CompileStrictProject("Text \u4E2D.\n", WithInstalledFonts(), out var covered);
        _ = CompileStrictProject("Text \u4E2E.\n", WithInstalledFonts(), out var uncovered);

        // Assert
        Assert.True(covered.Success);
        Assert.DoesNotContain(covered.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Single(covered.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed && d.Severity == DiagnosticSeverity.Info);
        Assert.False(uncovered.Success);
        var error = Assert.Single(uncovered.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("U+4E2E", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("--system-fonts", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(uncovered.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
    }

    /// <summary>
    ///     Proves that the option reaches a compilation of a loaded project (the option belongs to the compiler, not to the
    ///     project file): the project draws the character with the installed font and reports it, and the same project
    ///     compiled without the option reports PM0035.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_Project_OptionOfTheCompilerApplies()
    {
        // Act
        _ = CompileStrictProject("Text \u4E2D.\n", WithInstalledFonts(), out var on);
        _ = CompileStrictProject("Text \u4E2D.\n", new CompileOptions { CreationDate = Date }, out var off);

        // Assert
        Assert.Single(on.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.DoesNotContain(on.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Single(off.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.DoesNotContain(off.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
    }

    /// <summary>
    ///     Proves that a document with a character of an installed font is a valid PDF/A-3 file at every level (the PDF/A
    ///     checker finds nothing, so the installed font is embedded with its text mapping), that the accessibility checker
    ///     finds nothing, and that the character is text.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_SystemFonts_On_PdfAAndAccessibilityPass(PdfALevel level)
    {
        // Arrange: the character in a heading, body text, bold text, a list, and a table
        const string markdown = "# Status \u4E2D\n\nBody \u4E2D \u6587, **bold \u4E2D**.\n\n- \u4E2D item\n\n| A | B |\n| - | - |\n| \u4E2D | \u6587 |\n";

        // Act
        using var pdf = PdfReadback.Open(Compile(markdown, WithInstalledFonts(level), out var result));

        // Assert: no warning or error (PM0046 is information), the text has the characters, and the checker is satisfied
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("\u4E2D", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("\u6587", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);

        // The installed fonts are embedded with the glyphs that the pages draw (PDF/A needs every font embedded)
        var embedded = EmbeddedFontReadback.ByFont(pdf);
        Assert.True(embedded.Count >= 3, "the bundled font and the regular and bold installed fonts are embedded");
        Assert.All(embedded.Values, font => Assert.Equal(font.Drawn.Order(), font.Embedded.Order()));
    }

    /// <summary>
    ///     Proves that the output is deterministic: the same input with the option on and the same installed fonts gives
    ///     the same bytes twice, and text that the bundled fonts cover gives exactly the bytes of a compilation without the
    ///     option, so the option changes nothing that the bundled fonts decide.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_On_OutputIsDeterministicAndBundledTextIsUnchanged()
    {
        // Arrange
        const string withCjk = "# Status \u2713\n\nPassed \u2713, **failed \u274C**, and \u4E2D.\n";
        const string bundledOnly = "# Status \u2713\n\nPassed \u2713, **failed \u274C**, `code \u2192`, A, and \u221E.\n";

        // Act
        var first = Compile(withCjk, WithInstalledFonts(), out _);
        var second = Compile(withCjk, WithInstalledFonts(), out _);
        var onBundled = Compile(bundledOnly, WithInstalledFonts(), out var bundledResult);
        var offBundled = Compile(bundledOnly, new CompileOptions { CreationDate = Date }, out _);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(offBundled, onBundled);
        Assert.DoesNotContain(bundledResult.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
    }

    /// <summary>
    ///     Proves that a character that both a bundled font and an installed font have is drawn with the bundled font,
    ///     also when the installed font is on: the installed font has a letter A, and the text with it uses the bundled
    ///     font and gives no note.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_On_BundledFontWinsForACharacterBothHave()
    {
        // Act
        using var pdf = PdfReadback.Open(Compile("AAA A\n", WithInstalledFonts(), out var result));

        // Assert
        Assert.All(pdf.Letters(0).Where(l => l.Text == "A"), l => Assert.Contains("LiberationSans", l.FontName, StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
    }

    /// <summary>
    ///     Proves that a font of the theme still wins with the option on: text in the family of a custom font is drawn with
    ///     it and the installed font draws only the character that neither the custom font nor the bundled fonts have.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_On_ThemeFontStillWins()
    {
        // Arrange: the custom font of the tests as the body font of a theme
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes", "fonts"));
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.otf"));
        File.WriteAllText(Path.Join(scratch.Path, "themes", "t.yaml"), "printmark-theme: 1\nfonts: {body: {regular: fonts/Body-Regular.otf}}\nstyles: {body: {font: body}}\n");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "Custom text \u4E2D end.\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(WithInstalledFonts()).Compile(project, out var result));

        // Assert: the first letter is in the custom font (not a bundled one), the ideograph in the installed fixture
        var letters = pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ToList();
        var first = letters[0];
        var ideograph = Assert.Single(letters, l => l.Text == "\u4E2D");
        Assert.DoesNotContain("Liberation", first.FontName, StringComparison.Ordinal);
        Assert.NotEqual(first.FontName, ideograph.FontName);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph || d.Code == DiagnosticCodes.FontProblem);
    }

    /// <summary>
    ///     Proves that with the option off the message about a missing character of a script that installed fonts commonly
    ///     cover (CJK, Hangul, Thai, Devanagari, Arabic) suggests the option and says that the output then depends on the
    ///     installed fonts, and that the code, the severity, and the replacement do not change.
    /// </summary>
    [Theory]
    [InlineData("\u4E2D", "U+4E2D", "CJK")]
    [InlineData("\u3042", "U+3042", "CJK")]
    [InlineData("\uD55C", "U+D55C", "Hangul")]
    [InlineData("\u0E01", "U+0E01", "Thai")]
    [InlineData("\u093E", "U+093E", "Devanagari")]
    [InlineData("\u0750", "U+0750", "Arabic")]
    public void PrintMarkCompiler_SystemFonts_Off_MissingCharacterOfACommonScript_SuggestsTheOption(string character, string name, string script)
    {
        // Act
        _ = Compile($"Text {character} end.\n", new CompileOptions(), out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains(name, warning.Message, StringComparison.Ordinal);
        Assert.Contains(script, warning.Message, StringComparison.Ordinal);
        Assert.Contains("--system-fonts", warning.Message, StringComparison.Ordinal);
        Assert.Contains("CompileOptions.UseSystemFonts", warning.Message, StringComparison.Ordinal);
        Assert.Contains("depends on the fonts installed on the machine", warning.Message, StringComparison.Ordinal);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that the suggestion is not given for a character of no such script (a private-use character, a combining
    ///     mark) with the option off, and not for any character with the option on: a character that no installed font
    ///     has keeps the message about a missing character without the suggestion, as a warning.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SystemFonts_MissingCharacter_SuggestionOnlyForAScriptAndOnlyWhenOff()
    {
        // Act
        _ = Compile("Private \uE000 end.\n", new CompileOptions(), out var privateUse);
        _ = Compile("Mark \u1AB0 end.\n", new CompileOptions(), out var mark);
        _ = Compile("Locked \u4E2E end.\n", WithInstalledFonts(), out var stillMissing);
        _ = Compile("Private \uE000 end.\n", WithInstalledFonts(), out var privateOn);

        // Assert
        Assert.DoesNotContain("--system-fonts", Assert.Single(privateUse.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Message, StringComparison.Ordinal);
        Assert.DoesNotContain("--system-fonts", Assert.Single(mark.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Message, StringComparison.Ordinal);
        var kept = Assert.Single(stillMissing.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(DiagnosticSeverity.Warning, kept.Severity);
        Assert.Contains("U+4E2E", kept.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("--system-fonts", kept.Message, StringComparison.Ordinal);
        Assert.Single(privateOn.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
    }
}
