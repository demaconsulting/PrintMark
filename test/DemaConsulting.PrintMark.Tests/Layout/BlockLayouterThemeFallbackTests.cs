using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the message of <see cref="BlockLayouter"/> about a character that no font has (PM0035) when the theme
///     names fallback fonts: the suggestion order (the theme fallback fonts first, then <c>--system-fonts</c>) and the
///     fonts that the message names as searched. A character that a theme fallback font has is not reported at all.
/// </summary>
public class BlockLayouterThemeFallbackTests
{
    /// <summary>
    ///     Makes a layouter over a library whose theme fallback font is the fixture CJK font.
    /// </summary>
    /// <param name="systemFonts">The installed fonts, or <see langword="null"/> for none.</param>
    /// <param name="library">Receives the library.</param>
    /// <returns>The layouter.</returns>
    private static BlockLayouter Layouter(SystemFonts? systemFonts, out FontLibrary library)
    {
        var custom = FontLibraryThemeFallbackTests.Load([], ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        library = new FontLibrary(kerning: false, custom, systemFonts, ["Cjk"]);
        return new BlockLayouter(LayoutTestSupport.DefaultTheme(), library);
    }

    /// <summary>
    ///     Proves that a character that a theme fallback font has is neither replaced nor reported, and that a character of
    ///     a script that no font has is reported with the theme fallback fonts named as searched, the advice to add a font
    ///     to the list, and then the option for installed fonts with its note, in that order.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_ThemeFallbackFonts_AreSearchedAndSuggestedBeforeInstalledFonts()
    {
        // Arrange: the CJK font has U+65E5 and not the Hangul syllable U+D55C
        var layouter = Layouter(null, out var library);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        var shown = layouter.MakeShowable(face, "\u65E5 \uD55C", null, 1);

        // Assert
        Assert.Equal("\u65E5 ?", shown);
        var warning = Assert.Single(layouter.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph), (warning.Severity, warning.Code));
        var message = warning.Message;
        Assert.Contains("U+D55C is not in any of the bundled fonts or the fallback fonts of the theme and was replaced", message, StringComparison.Ordinal);
        Assert.Contains("Hangul text: add a font that has it to 'typography.fallback-fonts' of the theme", message, StringComparison.Ordinal);
        Assert.True(message.IndexOf("typography.fallback-fonts", StringComparison.Ordinal) < message.IndexOf("--system-fonts", StringComparison.Ordinal));
        Assert.Contains("depends on the fonts installed on the machine", message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that with installed fonts on the message names the three kinds of fonts that were searched and gives no
    ///     suggestion, as before.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_ThemeFallbackFontsAndInstalledFonts_NamesAllThatWereSearched()
    {
        // Arrange: no installed fixture has the private-use character
        var layouter = Layouter(FontLibrarySystemFontTests.Machine(), out var library);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        _ = layouter.MakeShowable(face, "\u65E5 \uD55C \uE000", null, 1);

        // Assert: the Hangul syllable is drawn by the installed fixture, so only the private-use character is reported
        var warning = Assert.Single(layouter.Diagnostics);
        Assert.Contains("U+E000 is not in any of the bundled fonts or the fallback fonts of the theme or of the installed fonts that may be embedded", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("--system-fonts", warning.Message, StringComparison.Ordinal);
    }
}
