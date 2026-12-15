using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="FontLibrary"/> and <see cref="FontFace"/>: face resolution, measurement, glyph
///     coverage, and substitution of characters that cannot be shown. The bundled fonts and PdfKit are documented
///     dependencies and are used for real.
/// </summary>
public class FontLibraryTests
{
    /// <summary>
    ///     The bundled family names.
    /// </summary>
    private static readonly string[] Families = ["Liberation Sans", "Liberation Serif", "Liberation Mono"];

    /// <summary>
    ///     Proves that every family in every weight and slant resolves to a face that reports what was asked for, and
    ///     that only the mono family is fixed-pitch.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_EachFamilyWeightAndSlant_ReturnsMatchingFace()
    {
        // Arrange
        var library = new FontLibrary();

        foreach (var family in Families)
        {
            foreach (var bold in new[] { false, true })
            {
                foreach (var italic in new[] { false, true })
                {
                    // Act
                    var face = library.Resolve(family, bold, italic);

                    // Assert: the face reports the request, the font has the weight, and pitch follows the family
                    Assert.Equal(family, face.Family);
                    Assert.Equal(bold, face.Bold);
                    Assert.Equal(italic, face.Italic);
                    Assert.Equal(bold ? 700 : 400, face.Font.Weight);
                    Assert.Equal(family == "Liberation Mono", face.Font.Metrics.IsFixedPitch);
                }
            }
        }
    }

    /// <summary>
    ///     Proves that asking twice for the same face gives the same instance, in one library and through the shared
    ///     default library.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_SameFaceTwice_ReturnsSameInstance()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var first = library.Resolve("Liberation Sans", true, false);
        var second = library.Resolve("Liberation Sans", true, false);
        var viaDefault = FontLibrary.Default.Resolve("Liberation Sans", true, false);

        // Assert: one instance per library, and the default library is a single shared instance
        Assert.Same(first, second);
        Assert.Same(FontLibrary.Default, FontLibrary.Default);
        Assert.Same(viaDefault, FontLibrary.Default.Resolve("Liberation Sans", true, false));
    }

    /// <summary>
    ///     Proves that the family name is matched without regard to case.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_FamilyNameInOtherCase_ReturnsTheBundledFace()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var face = library.Resolve("liberation MONO", false, false);

        // Assert: the canonical family name is reported
        Assert.Equal("Liberation Mono", face.Family);
    }

    /// <summary>
    ///     Proves that an unknown family and a null family are rejected.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_UnknownOrNullFamily_ThrowsArgumentException()
    {
        // Arrange
        var library = new FontLibrary();

        // Act / Assert
        Assert.Throws<ArgumentException>(() => library.Resolve("Comic Sans", false, false));
        Assert.Throws<ArgumentNullException>(() => library.Resolve(null!, false, false));
    }

    /// <summary>
    ///     Proves that the library names exactly the three bundled families.
    /// </summary>
    [Fact]
    public void FontLibrary_BundledFamilies_ListsTheThreeFamilies()
    {
        // Act / Assert
        Assert.Equal(Families, FontLibrary.BundledFamilies);
    }

    /// <summary>
    ///     Proves that text widths scale with the font size, that the width of joined text is the sum of the widths
    ///     of its parts (which line breaking relies on), and that the same measurement always gives the same width.
    /// </summary>
    [Fact]
    public void FontLibrary_Measure_Text_ScalesWithSizeAndIsAdditiveAndRepeatable()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Serif", false, false);

        // Act
        var at10 = face.Measure("Hello, world", 10);
        var at20 = face.Measure("Hello, world", 20);
        var parts = face.Measure("Hello,", 10) + face.Measure(" world", 10);

        // Assert
        Assert.True(at10 > 0);
        Assert.Equal(at10 * 2, at20, 6);
        Assert.Equal(at10, parts, 6);
        Assert.Equal(at10, face.Measure("Hello, world", 10));
        Assert.Equal(0, face.Measure(string.Empty, 10));
    }

    /// <summary>
    ///     Proves that bold text is wider than regular text and that the mono family gives every character the same
    ///     width.
    /// </summary>
    [Fact]
    public void FontLibrary_Measure_BoldAndMono_DifferByStyleAndPitch()
    {
        // Arrange
        var library = new FontLibrary();
        var regular = library.Resolve("Liberation Sans", false, false);
        var bold = library.Resolve("Liberation Sans", true, false);
        var mono = library.Resolve("Liberation Mono", false, false);

        // Act / Assert
        Assert.True(bold.Measure("Weighty text", 12) > regular.Measure("Weighty text", 12));
        Assert.Equal(mono.Measure("iiiiii", 10), mono.Measure("MMMMMM", 10), 6);
    }

    /// <summary>
    ///     Proves that ascent and descent are positive, scale with the size, and that the baseline offset centers the
    ///     glyphs in a line box.
    /// </summary>
    [Fact]
    public void FontLibrary_LineMetrics_AscentDescentAndBaseline_ScaleAndCenter()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act
        var ascent = face.Ascent(10);
        var descent = face.Descent(10);

        // Assert: positive, proportional to size, and a line box exactly as tall as the glyphs has no leading
        Assert.True(ascent > 0);
        Assert.True(descent > 0);
        Assert.Equal(ascent * 2, face.Ascent(20), 6);
        Assert.Equal(ascent, face.BaselineOffset(10, ascent + descent), 6);
        Assert.Equal(ascent + 5, face.BaselineOffset(10, ascent + descent + 10), 6);
    }

    /// <summary>
    ///     Proves that the face reports which characters it can show: Latin text, typographic punctuation, and bullets
    ///     yes; an emoji, a check mark, and the replacement character no.
    /// </summary>
    [Fact]
    public void FontLibrary_CanShow_Characters_ReportsCoverage()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act / Assert: covered characters
        Assert.All(new[] { 'A', 'z', '0', '\u00E9', '\u2014', '\u201C', '\u2022', '\u25E6', '\u20AC' }, c => Assert.True(face.CanShow(c), $"U+{(int)c:X4}"));

        // Act / Assert: characters outside the coverage
        Assert.All(new[] { 0x1F600, 0x2603, 0xFFFD }, codePoint => Assert.False(face.CanShow(codePoint), $"U+{codePoint:X4}"));
    }

    /// <summary>
    ///     Proves that text the face can show completely is returned unchanged, as the same string.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_ShowableText_ReturnsSameString()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var replaced = new List<int>();
        const string text = "Caf\u00E9 \u2014 \u201C" + "quoted" + "\u201D \u2022";

        // Act
        var result = FontLibrary.Substitute(face, text, replaced);

        // Assert
        Assert.Same(text, result);
        Assert.Empty(replaced);
    }

    /// <summary>
    ///     Proves that every character the face cannot show (including a character outside the basic plane, which is
    ///     one character, not two) is replaced by one question mark and reported, while the rest of the text stays.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_UnshowableCharacters_AreReplacedByQuestionMarkAndReported()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var replaced = new List<int>();

        // Act
        var result = FontLibrary.Substitute(face, "ok \u2603 and \U0001F600!", replaced);

        // Assert: one question mark per replaced character, in order
        Assert.Equal("ok ? and ?!", result);
        Assert.Equal([0x2603, 0x1F600], replaced);
    }

    /// <summary>
    ///     Proves that the common status symbols (check marks, crosses, warning sign) are replaced by substitutes that the
    ///     bundled faces have, are collected as substituted (not as replaced), and that the invisible emoji selector
    ///     that follows them is dropped without a report.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_StatusSymbols_AreReplacedByLookAlikes()
    {
        // Arrange
        foreach (var family in FontLibrary.BundledFamilies)
        {
            var face = new FontLibrary().Resolve(family, false, false);
            var replaced = new List<int>();
            var substituted = new List<(int CodePoint, string Replacement)>();

            // Act: a check mark, a heavy check mark, a ballot box, a cross, a cross mark, and a warning sign with a selector
            var result = FontLibrary.Substitute(face, "\u2713\u2714\u2705 \u2717\u274C \u26A0\uFE0F", replaced, substituted);

            // Assert: substitutes in place, nothing replaced by a question mark, the selector dropped and not reported
            Assert.Equal("\u221A\u221A\u221A \u00D7\u00D7 !", result);
            Assert.Empty(replaced);
            Assert.Equal([0x2713, 0x2714, 0x2705, 0x2717, 0x274C, 0x26A0], substituted.Select(entry => entry.CodePoint));
            Assert.Equal(["\u221A", "\u221A", "\u221A", "\u00D7", "\u00D7", "!"], substituted.Select(entry => entry.Replacement));
        }
    }

    /// <summary>
    ///     Proves that a symbol whose look-alike the face cannot show falls back to a question mark and is reported as
    ///     replaced.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_LookAlikeMissingInFace_FallsBackToQuestionMark()
    {
        // Arrange: a symbol with no table entry next to one that has a look-alike
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var replaced = new List<int>();
        var substituted = new List<(int CodePoint, string Replacement)>();

        // Act: the snowman has no look-alike in the table
        var result = FontLibrary.Substitute(face, "\u2603\u2713", replaced, substituted);

        // Assert
        Assert.Equal("?\u221A", result);
        Assert.Equal([0x2603], replaced);
        Assert.Equal([0x2713], substituted.Select(entry => entry.CodePoint));
    }

    /// <summary>
    ///     Proves that white space that layout turns into spaces is not replaced, and that the replaced characters need
    ///     not be collected.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_BreakingWhitespaceAndNoCollection_LeavesWhitespaceAlone()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act
        var whitespace = FontLibrary.Substitute(face, "a\tb\nc\u2003d", null);
        var withoutCollection = FontLibrary.Substitute(face, "x\u2603", null);

        // Assert: tabs, line feeds, and wide spaces survive; replacement works without a collection
        Assert.Equal("a\tb\nc\u2003d", whitespace);
        Assert.Equal("x?", withoutCollection);
    }

    /// <summary>
    ///     Proves that null arguments of the substitution are rejected.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => FontLibrary.Substitute(null!, "text"));
        Assert.Throws<ArgumentNullException>(() => FontLibrary.Substitute(face, null!));
    }

    /// <summary>
    ///     Proves that non-breaking spaces are not folded into ordinary spaces, while other white space is.
    /// </summary>
    [Fact]
    public void FontLibrary_IsBreakingWhitespace_Characters_ClassifiesBreakingAndNonBreaking()
    {
        // Act / Assert
        Assert.True(FontLibrary.IsBreakingWhitespace(new System.Text.Rune(' ')));
        Assert.True(FontLibrary.IsBreakingWhitespace(new System.Text.Rune('\t')));
        Assert.True(FontLibrary.IsBreakingWhitespace(new System.Text.Rune(0x2003)));
        Assert.False(FontLibrary.IsBreakingWhitespace(new System.Text.Rune(0xA0)));
        Assert.False(FontLibrary.IsBreakingWhitespace(new System.Text.Rune('a')));
    }

    /// <summary>
    ///     Proves that a library with kerning measures a word with the pair adjustments of the font, never applies a
    ///     pair across a space, and gives the same widths as a library without kerning when asked not to kern.
    /// </summary>
    [Fact]
    public void FontLibrary_Measure_Kerning_AppliesPairsInsideWordsButNeverAcrossSpaces()
    {
        // Arrange
        var plain = new FontLibrary().Resolve("Liberation Sans", false, false);
        var kerned = new FontLibrary(kerning: true).Resolve("Liberation Sans", false, false);

        // Act
        var plainWord = plain.Measure("AVATAR", 12);
        var kernedWord = kerned.Measure("AVATAR", 12);
        var kernedPhrase = kerned.Measure("AVATAR AVATAR", 12);

        // Assert: the word is narrower with its pairs, and the phrase is exactly two words and one space
        Assert.True(kerned.Kerning);
        Assert.False(plain.Kerning);
        Assert.True(kernedWord < plainWord - 0.5, "the pairs of AVATAR narrow the word");
        Assert.Equal((2 * kernedWord) + kerned.Measure(" ", 12), kernedPhrase, 0.0001);
        Assert.Equal(plain.Measure("AVATAR AVATAR", 12), (2 * plainWord) + plain.Measure(" ", 12), 0.0001);
    }

    /// <summary>
    ///     Proves that a custom family wins over a bundled family of the same name, that a face that the family lacks is
    ///     replaced by the nearest face it has, and that the same font asked for two slants is wrapped for each.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_CustomFamily_WinsOverBundledAndFallsBackToNearestFace()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "custom.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();
        var custom = CustomFonts.Load([new FontSpec("Liberation Sans", "custom.otf", null, null, null), new FontSpec("Brand", "custom.otf", null, null, null)], scope, diagnostics);
        var library = new FontLibrary(kerning: false, custom);

        // Act
        var replaced = library.Resolve("liberation sans", false, false);
        var brandRegular = library.Resolve("Brand", false, false);
        var brandBold = library.Resolve("Brand", true, false);
        var brandItalic = library.Resolve("Brand", false, true);
        var bundledMono = library.Resolve("Liberation Mono", false, false);

        // Assert
        Assert.Empty(diagnostics);
        Assert.NotSame(FontLibrary.Default.Resolve("Liberation Sans", false, false).Font, replaced.Font);
        Assert.Same(brandRegular.Font, brandBold.Font);
        Assert.True(brandBold.Bold);
        Assert.True(brandItalic.Italic);
        Assert.NotSame(brandBold, brandItalic);
        Assert.Equal(FontLibrary.Default.Resolve("Liberation Mono", false, false).Measure("Wide", 12), bundledMono.Measure("Wide", 12), 0.0001);
        Assert.Equal(2, custom.Count);
    }

    /// <summary>
    ///     Proves that a face file that cannot be read, is not a font, or has a face missing is reported as an error with
    ///     its name, that the usable faces of the other families still load, and that a family without a regular face
    ///     is not defined.
    /// </summary>
    [Fact]
    public void FontLibrary_CustomFonts_Load_UnusableFiles_AreReportedAndTheRestLoads()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "good.otf"));
        File.WriteAllText(Path.Join(scratch.Path, "junk.ttf"), "this is not a font");
        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();

        // Act
        var custom = CustomFonts.Load(
            [
                new FontSpec("Good", "good.otf", "junk.ttf", null, null),
                new FontSpec("Broken", "junk.ttf", null, null, null),
                new FontSpec("Absent", "absent.otf", null, null, null)
            ],
            scope,
            diagnostics);

        // Assert
        Assert.True(custom.Contains("Good"));
        Assert.False(custom.Contains("Broken"));
        Assert.False(custom.Contains("Absent"));
        Assert.Equal(3, diagnostics.Count(d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error));
        Assert.Contains(diagnostics, d => d.Message.Contains("junk.ttf", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("absent.otf", StringComparison.Ordinal));
    }
}
