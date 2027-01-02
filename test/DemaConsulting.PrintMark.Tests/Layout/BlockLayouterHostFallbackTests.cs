using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the message of <see cref="BlockLayouter"/> about a character that no font has (PM0035) when the host
///     gave fallback fonts: the fonts that the message names as searched and the advice, which name the host route only
///     when the host uses it. Without host fonts the message is exactly what it always was.
/// </summary>
public class BlockLayouterHostFallbackTests
{
    /// <summary>
    ///     Makes a layouter over a library that has the fixture CJK font as a host fallback font, and optionally as a
    ///     theme fallback font and installed fonts.
    /// </summary>
    /// <param name="host">Whether the host gave the CJK fixture font.</param>
    /// <param name="theme">Whether the theme names the script fixture font as a fallback font.</param>
    /// <param name="systemFonts">The installed fonts, or <see langword="null"/> for none.</param>
    /// <param name="library">Receives the library.</param>
    /// <returns>The layouter.</returns>
    private static BlockLayouter Layouter(bool host, bool theme, SystemFonts? systemFonts, out FontLibrary library)
    {
        var diagnostics = new List<Diagnostic>();
        var custom = theme
            ? FontLibraryThemeFallbackTests.Load(diagnostics, ("Scripts", "PrintMarkTestScripts-Regular.ttf"))
            : CustomFonts.None;
        if (host)
        {
            custom = custom.WithHostFallback(CustomFontsHostFallbackTests.LoadHost(diagnostics, "PrintMarkTestCjk-Regular.ttf"));
        }

        Assert.Empty(diagnostics);
        library = new FontLibrary(kerning: false, custom, systemFonts, theme ? ["Scripts"] : null);
        return new BlockLayouter(LayoutTestSupport.DefaultTheme(), library);
    }

    /// <summary>
    ///     Proves that a character that a host font has is neither replaced nor reported, and that a character that no font
    ///     has is reported with the fonts of the compilation named as searched and the host route named in the advice, before
    ///     <c>--system-fonts</c>.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_HostFallbackFonts_AreSearchedAndSuggested()
    {
        // Arrange: the CJK font has U+65E5 and not the Hangul syllable U+D55C
        var layouter = Layouter(true, false, null, out var library);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        var shown = layouter.MakeShowable(face, "\u65E5 \uD55C", null, 1);

        // Assert
        Assert.Equal("\u65E5 ?", shown);
        var warning = Assert.Single(layouter.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph), (warning.Severity, warning.Code));
        var message = warning.Message;
        Assert.Contains("U+D55C is not in any of the bundled fonts or the fallback fonts of the compilation and was replaced", message, StringComparison.Ordinal);
        Assert.Contains("Hangul text: add a font that has it to 'typography.fallback-fonts' of the theme or to 'CompileOptions.FallbackFonts' (the font is read from the theme or given by the host, so the output is the same on every machine)", message, StringComparison.Ordinal);
        Assert.True(message.IndexOf("CompileOptions.FallbackFonts", StringComparison.Ordinal) < message.IndexOf("--system-fonts", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that with theme and host fonts both the message names both kinds as searched.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_ThemeAndHostFallbackFonts_NamesBothAsSearched()
    {
        // Arrange: no fixture has the private-use character
        var layouter = Layouter(true, true, null, out var library);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        _ = layouter.MakeShowable(face, "\uE000", null, 1);

        // Assert
        var warning = Assert.Single(layouter.Diagnostics);
        Assert.Contains("U+E000 is not in any of the bundled fonts or the fallback fonts of the theme and of the compilation and was replaced", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that with installed fonts on the message names the host fonts and the installed fonts that were searched
    ///     and gives no suggestion.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_HostFallbackFontsAndInstalledFonts_NamesAllThatWereSearched()
    {
        // Arrange: no installed fixture has the private-use character
        var layouter = Layouter(true, false, FontLibrarySystemFontTests.Machine(), out var library);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        _ = layouter.MakeShowable(face, "\uE000", null, 1);

        // Assert
        var warning = Assert.Single(layouter.Diagnostics);
        Assert.Contains("U+E000 is not in any of the bundled fonts or the fallback fonts of the compilation or of the installed fonts that may be embedded", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("--system-fonts", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that without host fonts the message never mentions them: it is character for character the message of a
    ///     library that has no fallback fonts at all.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_WithoutHostFallbackFonts_MessageIsUnchanged()
    {
        // Arrange
        var layouter = Layouter(false, false, null, out var library);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        _ = layouter.MakeShowable(face, "\uD55C \uE000", null, 1);

        // Assert
        Assert.Equal(
            [
                "The character U+D55C is not in any of the bundled fonts and was replaced by '?'. It is Hangul text: name a font that has it in 'typography.fallback-fonts' of the theme "
                    + "(the font is read from the theme, so the output is the same on every machine), or use --system-fonts (CompileOptions.UseSystemFonts) to draw it with an installed font; "
                    + "the output then depends on the fonts installed on the machine that builds the document.",
                "The character U+E000 is not in any of the bundled fonts and was replaced by '?'."
            ],
            layouter.Diagnostics.Select(d => d.Message));
    }
}
