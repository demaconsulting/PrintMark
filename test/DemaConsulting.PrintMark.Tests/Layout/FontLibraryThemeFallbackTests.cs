using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the theme fallback fonts of <see cref="FontLibrary"/> (<c>typography.fallback-fonts</c>): the chain
///     order (bundled fonts, theme fallback fonts, installed fonts, <c>?</c>), the characters that each stage draws, and
///     the families that contribute nothing. The fonts are the fixtures of <c>Fixtures/Fonts</c>: a subset of an open CJK
///     font (<c>PrintMarkTestCjk-Regular.ttf</c>, family "Cjk" in these tests), and the script fixtures that stand for a
///     second theme font and for installed fonts.
/// </summary>
public class FontLibraryThemeFallbackTests
{
    /// <summary>
    ///     The text of the acceptance case of the feature: Latin words with Japanese and Chinese words.
    /// </summary>
    private const string Acceptance = "Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.";

    /// <summary>
    ///     The ideograph (U+4E2D) that the CJK fixture and the script fixture both have.
    /// </summary>
    private const string Both = "\u4E2D";

    /// <summary>
    ///     The Hangul syllable (U+D55C) that only the script fixture has.
    /// </summary>
    private const string Hangul = "\uD55C";

    /// <summary>
    ///     Loads fixture fonts as the custom fonts of a theme, each family with its regular file.
    /// </summary>
    /// <param name="diagnostics">Receives the problems of loading.</param>
    /// <param name="fonts">The families and the fixture file name of the regular face of each.</param>
    /// <returns>The custom fonts.</returns>
    internal static CustomFonts Load(List<Diagnostic> diagnostics, params (string Family, string File)[] fonts)
    {
        using var scope = Scope.Trusted(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts"));
        return CustomFonts.Load(fonts.Select(font => new FontSpec(font.Family, font.File, null, null, null)), scope, diagnostics);
    }

    /// <summary>
    ///     Makes a library whose theme names the fixture CJK font as the only fallback font.
    /// </summary>
    /// <param name="systemFonts">The installed fonts, or <see langword="null"/> for none.</param>
    /// <returns>The library.</returns>
    private static FontLibrary CjkLibrary(SystemFonts? systemFonts = null)
    {
        var diagnostics = new List<Diagnostic>();
        var custom = Load(diagnostics, ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        Assert.Empty(diagnostics);
        return new FontLibrary(kerning: false, custom, systemFonts, ["Cjk"]);
    }

    /// <summary>
    ///     Proves the acceptance case at the level of the library: the Latin words keep the font of the style, the
    ///     Japanese and Chinese words are drawn with the theme font, nothing is replaced or reported, and the text is the
    ///     same when the stretches are put together.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_Runs_LatinKeepsTheStyleFontAndCjkUsesTheThemeFont()
    {
        // Arrange
        var library = CjkLibrary();
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable(Acceptance, missing);
        var runs = face.Runs(shown);

        // Assert
        Assert.True(library.HasThemeFallbackFonts);
        Assert.Equal(Acceptance, shown);
        Assert.Empty(missing);
        Assert.Empty(face.FindMissing(Acceptance));
        Assert.Equal(["Japanese ", "\u65E5\u672C\u8A9E", " and Chinese ", "\u4E2D\u6587", "."], runs.Select(run => run.Text));
        Assert.Equal(Acceptance, string.Concat(runs.Select(run => run.Text)));
        Assert.Equal(["Liberation Sans", "Cjk", "Liberation Sans", "Cjk", "Liberation Sans"], runs.Select(run => run.Face.Family));
        Assert.Same(face, runs[0].Face);
        Assert.Same(face, runs[2].Face);
        Assert.All(runs, run => Assert.All(run.Text.EnumerateRunes(), rune => Assert.True(run.Face.CanShow(rune.Value))));
        Assert.True(face.Measure(Acceptance, 11) > face.Measure("Japanese  and Chinese .", 11));
    }

    /// <summary>
    ///     Proves that without the fallback font the same text still has its characters replaced and reported, so the
    ///     feature changes nothing for a theme that does not use it: <c>new FontLibrary()</c> and a library whose list
    ///     names no usable family behave as before.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_NotNamed_BehavesAsBefore()
    {
        // Arrange: the font is defined but not named, a name that nothing defines, and the plain library
        var diagnostics = new List<Diagnostic>();
        var custom = Load(diagnostics, ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var libraries = new[]
        {
            new FontLibrary(),
            new FontLibrary(kerning: false, custom),
            new FontLibrary(kerning: false, custom, null, []),
            new FontLibrary(kerning: false, custom, null, ["Nothing"]),
            new FontLibrary(kerning: false, null, null, ["Cjk"])
        };

        foreach (var library in libraries)
        {
            var face = library.Resolve("Liberation Sans", false, false);
            var missing = new List<int>();

            // Act
            var shown = face.MakeShowable(Acceptance, missing);

            // Assert
            Assert.False(library.HasThemeFallbackFonts);
            Assert.Equal("Japanese ??? and Chinese ??.", shown);
            Assert.Equal([0x65E5, 0x672C, 0x8A9E, 0x4E2D, 0x6587], missing);
        }

        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves the order of the chain: a character that a bundled font has is never drawn with a theme fallback font
    ///     (a check mark, an accented letter, a Latin letter that the fixture also has), even when the fallback font is
    ///     listed and has a glyph for it.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_CharacterOfABundledFont_IsNeverDrawnWithAThemeFont()
    {
        // Arrange: a fallback font that has the Latin letter A, and the CJK font
        var diagnostics = new List<Diagnostic>();
        var custom = Load(diagnostics, ("Scripts", "PrintMarkTestScripts-Regular.ttf"), ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var library = new FontLibrary(kerning: false, custom, null, ["Scripts", "Cjk"]);
        var face = library.Resolve("Liberation Sans", false, false);
        const string text = "A \u2713 \u00E9 \u2192 \u65E5 A";

        // Act
        var runs = face.Runs(text);

        // Assert: only the ideograph is drawn with a theme font
        Assert.Empty(diagnostics);
        Assert.Equal(text, string.Concat(runs.Select(run => run.Text)));
        Assert.All(runs.Where(run => !run.Text.Contains('\u65E5', StringComparison.Ordinal)), run =>
            Assert.DoesNotContain(run.Face.Family, new[] { "Scripts", "Cjk" }));
        Assert.Equal("Cjk", Assert.Single(runs, run => run.Text.Contains('\u65E5', StringComparison.Ordinal)).Face.Family);
        Assert.Equal("A \u2713 \u00E9 \u2192 ", string.Concat(runs.TakeWhile(run => !run.Text.Contains('\u65E5', StringComparison.Ordinal)).Select(run => run.Text)));
    }

    /// <summary>
    ///     Proves that the order of the list decides which fallback font draws a character that several have: the first
    ///     font listed that has it wins, and a character that only a later font has is drawn with that one.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_TwoFontsWithTheCharacter_TheFirstListedWins()
    {
        // Arrange: both fixtures have the ideograph U+4E2D; only the CJK font has U+65E5; only the script font has U+D55C
        var diagnostics = new List<Diagnostic>();
        var custom = Load(diagnostics, ("Scripts", "PrintMarkTestScripts-Regular.ttf"), ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var scriptsFirst = new FontLibrary(kerning: false, custom, null, ["Scripts", "Cjk"]).Resolve("Liberation Sans", false, false);
        var cjkFirst = new FontLibrary(kerning: false, custom, null, ["Cjk", "Scripts"]).Resolve("Liberation Sans", false, false);
        var text = $"{Both}\u65E5{Hangul}";

        // Act
        var scripts = scriptsFirst.Runs(text);
        var cjk = cjkFirst.Runs(text);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["Scripts", "Cjk", "Scripts"], scripts.Select(run => run.Face.Family));
        Assert.Equal(["Cjk", "Scripts"], cjk.Select(run => run.Face.Family));
        Assert.Equal([Both + "\u65E5", Hangul], cjk.Select(run => run.Text));
    }

    /// <summary>
    ///     Proves that installed fonts stay behind the theme fonts: the theme font draws what it has, the installed font
    ///     draws only what the theme font lacks (and is reported), and the question mark is left for what nothing has.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_WithInstalledFonts_InstalledFontDrawsOnlyWhatTheThemeFontLacks()
    {
        // Arrange: U+4E2D is in the theme font and in the installed fixture; U+D55C only in the installed fixture; U+0E01 too
        var library = CjkLibrary(FontLibrarySystemFontTests.Machine());
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable($"{Both}{Hangul}\uE000", missing);
        var runs = face.Runs($"{Both}{Hangul}");
        var report = library.SystemFontReport();

        // Assert
        Assert.Equal($"{Both}{Hangul}?", shown);
        Assert.Equal([0xE000], missing);
        Assert.Equal(["Cjk", "PrintMark Test Scripts"], runs.Select(run => run.Face.Family));
        var note = Assert.Single(report);
        Assert.Contains("U+D55C", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("U+4E2D", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that no installed font is read when the theme font covers the text, even with installed fonts on: the
    ///     source of installed faces is asked only for what nothing earlier has.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_CoveredByTheThemeFont_NeverReadsTheInstalledFonts()
    {
        // Arrange: a source that fails when it is read
        var reads = 0;
        var library = CjkLibrary(new SystemFonts(() =>
        {
            reads++;
            throw new InvalidOperationException("The installed fonts must not be read.");
        }));
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        var shown = face.MakeShowable(Acceptance);
        var runs = face.Runs(Acceptance);

        // Assert
        Assert.Equal(Acceptance, shown);
        Assert.Equal(5, runs.Count);
        Assert.Equal(0, reads);
        Assert.Empty(library.SystemFontReport());
    }

    /// <summary>
    ///     Proves that a family that could not be loaded (a font file that is not there) contributes nothing: the library
    ///     is made without error, the family that works still draws, the characters of the failed one are replaced, and the
    ///     load reported the problem once.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_UnusableFamily_ContributesNothingAndIsReportedOnce()
    {
        // Arrange: "Gone" names a file that does not exist; "Cjk" works
        var diagnostics = new List<Diagnostic>();
        var custom = Load(diagnostics, ("Gone", "no-such-font.ttf"), ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var onlyGone = new FontLibrary(kerning: false, custom, null, ["Gone"]);
        var both = new FontLibrary(kerning: false, custom, null, ["Gone", "Cjk"]);

        // Act
        var lost = onlyGone.Resolve("Liberation Sans", false, false).MakeShowable("a\u65E5b");
        var drawn = both.Resolve("Liberation Sans", false, false).MakeShowable("a\u65E5b");

        // Assert
        var problem = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.FontProblem, problem.Code);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Contains("no-such-font.ttf", problem.Message, StringComparison.Ordinal);
        Assert.False(onlyGone.HasThemeFallbackFonts);
        Assert.True(both.HasThemeFallbackFonts);
        Assert.Equal("a?b", lost);
        Assert.Equal("a\u65E5b", drawn);
    }

    /// <summary>
    ///     Proves that a font file that PdfKit refuses to load is reported by the load and contributes nothing to the
    ///     chain, so that a damaged font does not stop the document and the next font in the list still draws.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_DamagedFontFile_IsReportedAndTheNextFontStillDraws()
    {
        // Arrange: the broken fixture has the ideographs U+4E2D and U+4E2F; the CJK font has U+4E2D
        var diagnostics = new List<Diagnostic>();
        var custom = Load(diagnostics, ("Broken", "PrintMarkTestBroken-Regular.ttf"), ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var library = new FontLibrary(kerning: false, custom, null, ["Broken", "Cjk"]);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        var runs = face.Runs($"a{Both}\u4E2Fb");
        var shown = face.MakeShowable($"a{Both}\u4E2Fb");

        // Assert: the damaged family is reported once as a font problem, never drawn with
        Assert.NotEmpty(diagnostics);
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticCodes.FontProblem, d.Code));
        Assert.Contains(runs, run => run.Face.Family == "Cjk" && run.Text == Both);
        Assert.DoesNotContain(runs, run => run.Face.Family == "Broken");
        Assert.Equal("a" + Both + "?b", shown);
    }

    /// <summary>
    ///     Proves that a bold or italic request with a fallback family that has only a regular face is drawn with the
    ///     regular face (the face of the family that fits best), and that a fallback family that is also the font of a
    ///     style draws its own characters with the primary face of that style.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_BoldWithOnlyARegularFace_UsesItAndTheFamilyAsPrimaryIsItself()
    {
        // Arrange
        var library = CjkLibrary();
        var bold = library.Resolve("Liberation Sans", true, true);
        var primary = library.Resolve("Cjk", false, false);

        // Act
        var boldRuns = bold.Runs("a\u65E5");
        var primaryRuns = primary.Runs("a\u65E5");

        // Assert
        Assert.Equal(["Liberation Sans", "Cjk"], boldRuns.Select(run => run.Face.Family));
        Assert.True(boldRuns[0].Face.Bold);
        Assert.False(boldRuns[1].Face.Bold);
        Assert.Equal("Cjk", primaryRuns.Single(run => run.Text == "\u65E5").Face.Family);
        Assert.Same(primary, primaryRuns.Single(run => run.Text == "\u65E5").Face);
        Assert.Equal("Liberation Sans", primaryRuns.Single(run => run.Text == "a").Face.Family);
    }

    /// <summary>
    ///     Proves that a script that no font in the theme has is still reported as missing (the question mark stays the
    ///     last resort) and that the white space of the text keeps its advance, so that the chain extension does not change
    ///     the spaces.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_CharacterNoFontHas_IsStillReplaced()
    {
        // Arrange
        var library = CjkLibrary();
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable("a \u4E2E b\u00A0c \u65E5", missing);

        // Assert
        Assert.Equal("a ? b\u00A0c \u65E5", shown);
        Assert.Equal([0x4E2E], missing);
    }

    /// <summary>
    ///     Proves that the library is deterministic: two libraries made from the same fonts and the same list give the
    ///     same stretches and the same widths for the same text.
    /// </summary>
    [Fact]
    public void FontLibrary_ThemeFallback_SameInput_GivesTheSameStretchesAndWidths()
    {
        // Arrange
        var first = CjkLibrary().Resolve("Liberation Serif", false, false);
        var second = CjkLibrary().Resolve("Liberation Serif", false, false);

        // Act
        var firstRuns = first.Runs(Acceptance).Select(run => (run.Text, run.Face.Family)).ToList();
        var secondRuns = second.Runs(Acceptance).Select(run => (run.Text, run.Face.Family)).ToList();

        // Assert
        Assert.Equal(firstRuns, secondRuns);
        Assert.Equal(first.Measure(Acceptance, 12), second.Measure(Acceptance, 12));
    }
}
