using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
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
    ///     Proves that the library names the families of the standard fallback chain (the Liberation families first), so
    ///     that a theme can name any of them.
    /// </summary>
    [Fact]
    public void FontLibrary_BundledFamilies_ListsTheFamiliesOfTheStandardChain()
    {
        // Act / Assert: Liberation first, then the Noto families in the order of the chain, and Montserrat last
        Assert.Equal(
            [.. Families, "Noto Sans", "Noto Sans Math", "Noto Sans Symbols", "Noto Sans Symbols 2", "Noto Emoji", "Montserrat"],
            FontLibrary.BundledFamilies);
    }

    /// <summary>
    ///     Proves that Montserrat is a bundled family whose regular, bold, italic, and bold italic faces resolve to the
    ///     real faces of the family (not to a face of another family and not to the regular face), with no custom font
    ///     of the theme.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_Montserrat_FourStylesAreTheRealFaces()
    {
        // Arrange
        var library = new FontLibrary();

        foreach (var bold in new[] { false, true })
        {
            foreach (var italic in new[] { false, true })
            {
                // Act
                var face = library.Resolve("Montserrat", bold, italic);

                // Assert: the face of the family in the weight and slant asked for, with the weight in the font
                Assert.Equal("Montserrat", face.Family);
                Assert.Equal("Montserrat", face.Source!.Family);
                Assert.Equal(bold ? 700 : 400, face.Source.Weight);
                Assert.Equal(italic, face.Source.IsItalic);
                Assert.Equal(bold, face.Bold);
                Assert.Equal(italic, face.Italic);
                Assert.Same(face, library.Resolve("montserrat", bold, italic));
            }
        }
    }

    /// <summary>
    ///     Proves that Montserrat is wider than Liberation Sans, so that its faces are measured with their own advance
    ///     widths and not those of another family.
    /// </summary>
    [Fact]
    public void FontLibrary_Measure_Montserrat_IsMeasuredWithItsOwnWidths()
    {
        // Arrange
        var library = new FontLibrary();
        const string text = "Montserrat headings are wide";

        // Act
        var montserrat = library.Resolve("Montserrat", false, false).Measure(text, 12);
        var liberation = library.Resolve("Liberation Sans", false, false).Measure(text, 12);

        // Assert
        Assert.True(montserrat > liberation);
    }

    /// <summary>
    ///     Proves that the bold, italic, and bold italic faces of Noto Sans are the real faces of the family and not the
    ///     regular face drawn for every style.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_NotoSans_FourStylesAreTheRealFaces()
    {
        // Arrange
        var library = new FontLibrary();

        foreach (var bold in new[] { false, true })
        {
            foreach (var italic in new[] { false, true })
            {
                // Act
                var face = library.Resolve("Noto Sans", bold, italic);

                // Assert: the face of the family in the weight and slant asked for
                Assert.Equal("Noto Sans", face.Source!.Family);
                Assert.Equal(bold ? 700 : 400, face.Source.Weight);
                Assert.Equal(italic, face.Source.IsItalic);
            }
        }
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
    public void FontLibrary_MakeShowable_ShowableText_ReturnsSameString()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var missing = new List<int>();
        const string text = "Caf\u00E9 \u2014 \u201C" + "quoted" + "\u201D \u2022";

        // Act
        var result = face.MakeShowable(text, missing);

        // Assert
        Assert.Same(text, result);
        Assert.Empty(missing);
    }

    /// <summary>
    ///     Proves that every character that no face of the chain can show (including a character outside the basic plane,
    ///     which is one character, not two) is replaced by one question mark and reported, while the rest of the text
    ///     stays, and that a symbol that another face of the chain has stays and is not reported.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_UncoveredCharacter_ReplacedAndReported()
    {
        // Arrange: U+E000 and U+F0000 are private-use characters that no bundled font has; the snowman and the emoji are
        // in the Noto fonts
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var result = face.MakeShowable("ok \uE000 and \U000F0000! \u2603 \U0001F600", missing);

        // Assert: one question mark per replaced character, in order; the covered symbols stay
        Assert.Equal("ok ? and ?! \u2603 \U0001F600", result);
        Assert.Equal([0xE000, 0xF0000], missing);
    }

    /// <summary>
    ///     Proves that the common status symbols (check marks, crosses, warning sign) are no longer replaced: another
    ///     face of the chain has each of them, so they stay in the text and nothing is reported, while the invisible
    ///     emoji selector that no face of the symbol maps is dropped without a report.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_StatusSymbols_AreCoveredByTheChain()
    {
        // Arrange
        foreach (var family in Families)
        {
            var face = new FontLibrary().Resolve(family, false, false);
            var missing = new List<int>();

            // Act: a check mark, a heavy check mark, a ballot box, a cross, a cross mark, and a warning sign with a selector
            var result = face.MakeShowable("\u2713\u2714\u2705 \u2717\u274C \u26A0\uFE0F", missing);

            // Assert: the symbols are kept, nothing is missing, and the selector is dropped if no face maps it
            Assert.Empty(missing);
            Assert.StartsWith("\u2713\u2714\u2705 \u2717\u274C \u26A0", result, StringComparison.Ordinal);
            Assert.All(face.Runs(result), run => Assert.All(run.Text.EnumerateRunes(), rune => Assert.True(run.Face.CanShow(rune.Value), $"U+{rune.Value:X4} in {run.Face.Family}")));
        }
    }

    /// <summary>
    ///     Proves that a face without the characters the chain has still gets them from the chain: a theme font with
    ///     printable ASCII only draws a check mark, a cross, and a warning sign with faces of the chain, and nothing is
    ///     reported.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_StatusSymbolsWithAsciiOnlyThemeFont_AreDrawnByTheChain()
    {
        // Arrange: the test font has only printable ASCII
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "ascii.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Ascii", "ascii.otf", null, null, null)], scope, []);
        var face = new FontLibrary(kerning: false, custom).Resolve("Ascii", false, false);
        var missing = new List<int>();

        // Act
        var result = face.MakeShowable("\u2713 \u274C \u26A0", missing);
        var runs = face.Runs(result);

        // Assert: nothing is missing, the spaces stay with the theme font, and each symbol has a face of the chain
        Assert.False(face.CanShow(0x2713));
        Assert.Equal("\u2713 \u274C \u26A0", result);
        Assert.Empty(missing);
        Assert.Equal(["\u2713", " ", "\u274C", " ", "\u26A0"], runs.Select(run => run.Text));
        Assert.Same(face, runs[1].Face);
        Assert.Same(face, runs[3].Face);
        Assert.All(new[] { 0, 2, 4 }, index => Assert.NotSame(face, runs[index].Face));
    }

    /// <summary>
    ///     Proves that white space that layout turns into spaces is not replaced, and that the replaced characters need
    ///     not be collected.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_BreakingWhitespaceAndNoCollection_LeavesWhitespaceAlone()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act
        var whitespace = face.MakeShowable("a\tb\nc\u2003d", null);
        var withoutCollection = face.MakeShowable("x\uE000", null);

        // Assert: tabs, line feeds, and wide spaces survive; replacement works without a collection
        Assert.Equal("a\tb\nc\u2003d", whitespace);
        Assert.Equal("x?", withoutCollection);
    }

    /// <summary>
    ///     Proves that a null text is rejected.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_NullText_ThrowsArgumentNullException()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => face.MakeShowable(null!));
        Assert.Throws<ArgumentNullException>(() => face.Runs(null!));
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
    ///     Proves the order in which a custom family that has only some of its faces gives the nearest face, which is the
    ///     matching of CSS Fonts Level 4 that the Fonts package applies: the slant that was asked for first (an italic
    ///     face is never replaced by an upright one when the family has an italic face, and an upright face is never
    ///     replaced by an italic one when the family has an upright face), then the nearest weight; a family without a
    ///     face of the slant gives its upright (or italic) faces by the nearest weight.
    /// </summary>
    /// <param name="supplied">The faces that the family has: R (regular), B (bold), I (italic), BI (bold italic).</param>
    /// <param name="bold">Whether the bold face is asked for.</param>
    /// <param name="italic">Whether the italic face is asked for.</param>
    /// <param name="expected">The face of the family that must be given.</param>
    [Theory]
    [InlineData("R,I", true, false, "R")]
    [InlineData("R,I", true, true, "I")]
    [InlineData("R,B", false, true, "R")]
    [InlineData("R,B", true, true, "B")]
    [InlineData("R,BI", true, false, "R")]
    [InlineData("R,BI", false, true, "BI")]
    [InlineData("R,BI", true, true, "BI")]
    [InlineData("R,B,I", true, true, "I")]
    [InlineData("R,I,BI", true, false, "R")]
    [InlineData("R,B,BI", false, true, "BI")]
    [InlineData("R", true, true, "R")]
    public void FontLibrary_Resolve_PartialCustomFamily_FallsBackInTheDocumentedOrder(string supplied, bool bold, bool italic, string expected)
    {
        // Arrange: one font file for each face that the family has (every file is a separate font instance)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var files = new Dictionary<string, string?> { ["R"] = null, ["B"] = null, ["I"] = null, ["BI"] = null };
        foreach (var face in supplied.Split(','))
        {
            files[face] = $"{face}.ttf";
            File.WriteAllBytes(Path.Join(scratch.Path, files[face]!), LiberationSansBytes());
        }

        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();
        var custom = CustomFonts.Load([new FontSpec("Partial", files["R"]!, files["B"], files["I"], files["BI"])], scope, diagnostics);
        var library = new FontLibrary(kerning: false, custom);
        var exact = new Dictionary<string, PdfEmbeddedFont>
        {
            ["R"] = library.Resolve("Partial", false, false).Font,
            ["B"] = library.Resolve("Partial", true, false).Font,
            ["I"] = library.Resolve("Partial", false, true).Font,
            ["BI"] = library.Resolve("Partial", true, true).Font
        };

        // Act
        var given = library.Resolve("Partial", bold, italic);

        // Assert: the face that was asked for (with its weight and slant) wraps the font of the expected face
        Assert.Empty(diagnostics);
        Assert.Equal(bold, given.Bold);
        Assert.Equal(italic, given.Italic);
        Assert.Same(exact[expected], given.Font);

        // The faces that the family has are separate fonts, so the identity above tells them apart
        var own = supplied.Split(',').Select(face => exact[face]).ToList();
        Assert.Equal(own.Count, own.Distinct().Count());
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

    /// <summary>
    ///     Reads the bytes of the bundled sans-serif regular font, the source of the modified font files of the tests.
    /// </summary>
    /// <returns>The bytes of a valid TrueType font.</returns>
    private static byte[] LiberationSansBytes() => DemaConsulting.Fonts.Liberation.LiberationFonts.SansRegular.ReadAllBytes();

    /// <summary>
    ///     Finds the offset of a table of a font file.
    /// </summary>
    /// <param name="font">The bytes of the font.</param>
    /// <param name="tag">The four-letter name of the table.</param>
    /// <returns>The offset of the table from the start of the file.</returns>
    private static int TableOffset(byte[] font, string tag)
    {
        var tables = (font[4] << 8) | font[5];
        for (var i = 0; i < tables; i++)
        {
            var record = 12 + (16 * i);
            if (System.Text.Encoding.ASCII.GetString(font, record, 4) == tag)
            {
                return (font[record + 8] << 24) | (font[record + 9] << 16) | (font[record + 10] << 8) | font[record + 11];
            }
        }

        throw new InvalidOperationException($"The font has no '{tag}' table.");
    }

    /// <summary>
    ///     Makes a copy of the font with another embedding license (the <c>fsType</c> field of the <c>OS/2</c> table).
    /// </summary>
    /// <param name="font">The bytes of the font.</param>
    /// <param name="fsType">The license bits.</param>
    /// <returns>The modified copy.</returns>
    private static byte[] WithEmbeddingLicense(byte[] font, int fsType)
    {
        var copy = (byte[])font.Clone();
        var offset = TableOffset(copy, "OS/2") + 8;
        copy[offset] = (byte)(fsType >> 8);
        copy[offset + 1] = (byte)fsType;
        return copy;
    }

    /// <summary>
    ///     Wraps a font in a font collection with two faces that are both that font.
    /// </summary>
    /// <param name="font">The bytes of a single font.</param>
    /// <returns>The bytes of a TrueType collection.</returns>
    private static byte[] AsCollection(byte[] font)
    {
        // The header takes 20 bytes, so every table offset of the font moves up by that much
        const int header = 20;
        var tables = (font[4] << 8) | font[5];
        var bytes = new byte[header + font.Length];
        Array.Copy(font, 0, bytes, header, font.Length);
        System.Text.Encoding.ASCII.GetBytes("tt" + "cf").CopyTo(bytes, 0);
        bytes[5] = 1;
        bytes[11] = 2;
        bytes[15] = header;
        bytes[19] = header;
        for (var i = 0; i < tables; i++)
        {
            var offset = header + 12 + (16 * i) + 8;
            var moved = ((bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3]) + header;
            bytes[offset] = (byte)(moved >> 24);
            bytes[offset + 1] = (byte)(moved >> 16);
            bytes[offset + 2] = (byte)(moved >> 8);
            bytes[offset + 3] = (byte)moved;
        }

        return bytes;
    }

    /// <summary>
    ///     Proves that each kind of font file that cannot be used (a font collection, a license that forbids embedding, a
    ///     format that the PDF library does not support) is reported as an error with the file name and the reason, that a
    ///     font that must be embedded whole is reported as information and is still defined, and that usable families
    ///     still load next to the failed ones.
    /// </summary>
    [Fact]
    public void FontLibrary_CustomFonts_Load_CollectionLicenseAndFormatProblems_AreReportedWithTheirSeverity()
    {
        // Arrange
        var sans = LiberationSansBytes();
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "good.otf"));
        File.WriteAllBytes(Path.Join(scratch.Path, "pair.ttc"), AsCollection(sans));
        File.WriteAllBytes(Path.Join(scratch.Path, "restricted.ttf"), WithEmbeddingLicense(sans, 0x0002));
        File.WriteAllBytes(Path.Join(scratch.Path, "whole.ttf"), WithEmbeddingLicense(sans, 0x0100));
        File.WriteAllBytes(Path.Join(scratch.Path, "web.woff"), [0x77, 0x4F, 0x46, 0x46, 0, 1, 0, 0, 0, 0, 0, 0]);
        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();

        // Act
        var custom = CustomFonts.Load(
            [
                new FontSpec("Good", "good.otf", null, null, null),
                new FontSpec("Pair", "pair.ttc", null, null, null),
                new FontSpec("Restricted", "restricted.ttf", null, null, null),
                new FontSpec("Web", "web.woff", null, null, null),
                new FontSpec("Whole", "whole.ttf", null, null, null)
            ],
            scope,
            diagnostics);

        // Assert: the usable families are defined, the failed ones are not and each failure names its file and reason
        Assert.True(custom.Contains("Good"));
        Assert.True(custom.Contains("Whole"));
        Assert.False(custom.Contains("Pair"));
        Assert.False(custom.Contains("Restricted"));
        Assert.False(custom.Contains("Web"));
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticCodes.FontProblem, d.Code));
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(3, errors.Count);
        Assert.Contains(errors, d => d.Message.Contains("pair.ttc", StringComparison.Ordinal) && d.Message.Contains("collection", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("restricted.ttf", StringComparison.Ordinal) && d.Message.Contains("license", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, d => d.Message.Contains("web.woff", StringComparison.Ordinal) && d.Message.Contains("WOFF", StringComparison.Ordinal));
        var info = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Info);
        Assert.Contains("whole.ttf", info.Message, StringComparison.Ordinal);
        Assert.Contains("embedded whole", info.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text in a family whose font files could not be used is still drawn, with the bundled sans-serif
    ///     face of the same weight and slant, that the problem stays reported by the load, and that a family that nothing
    ///     defines is still rejected.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_FamilyWhoseFontsFailedToLoad_FallsBackToTheBundledSansFace()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "junk.ttf"), "this is not a font");
        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();
        var custom = CustomFonts.Load([new FontSpec("Broken", "junk.ttf", null, null, null)], scope, diagnostics);
        var library = new FontLibrary(kerning: false, custom);

        // Act
        var regular = library.Resolve("broken", false, false);
        var boldItalic = library.Resolve("Broken", true, true);

        // Assert: the bundled face answers, the diagnostic of the failed load is kept, other unknown families are still rejected
        Assert.True(custom.IsUnusable("Broken"));
        Assert.Equal("Liberation Sans", regular.Family);
        Assert.Same(library.Resolve("Liberation Sans", false, false), regular);
        Assert.Equal(("Liberation Sans", true, true), (boldItalic.Family, boldItalic.Bold, boldItalic.Italic));
        Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("junk.ttf", StringComparison.Ordinal));
        Assert.Throws<ArgumentException>(() => library.Resolve("Never Defined", false, false));
    }

    /// <summary>
    ///     Proves that loading custom fonts with no file scope never throws: every face that the specifications name is
    ///     reported as a PM0018 error saying that there is no file scope, the family is unusable, and text in it is drawn
    ///     with the bundled sans-serif face.
    /// </summary>
    [Fact]
    public void FontLibrary_CustomFonts_NullScope_ReportsFacesAndFallsBackToBundledFont()
    {
        // Arrange: one family with two faces and one with a single face
        var diagnostics = new List<Diagnostic>();

        // Act
        var custom = CustomFonts.Load(
            [new FontSpec("Brand", "fonts/brand.ttf", "fonts/brand-bold.ttf", null, null), new FontSpec("Other", "other.otf", null, null, null)],
            null,
            diagnostics);
        var library = new FontLibrary(kerning: false, custom);

        // Assert: one error per face, naming the file and the reason
        Assert.Equal(3, diagnostics.Count);
        Assert.All(diagnostics, d =>
        {
            Assert.Equal((DiagnosticCodes.FontProblem, DiagnosticSeverity.Error), (d.Code, d.Severity));
            Assert.Contains("no file scope", d.Message, StringComparison.Ordinal);
            Assert.Equal(d.Source, d.Message.Split('\'')[1]);
        });
        Assert.Equal(["fonts/brand.ttf", "fonts/brand-bold.ttf", "other.otf"], diagnostics.Select(d => d.Source));

        // Assert: the families are unusable and resolve to the bundled sans face, never an exception
        Assert.Equal(0, custom.Count);
        Assert.True(custom.IsUnusable("Brand"));
        Assert.True(custom.IsUnusable("other"));
        Assert.Equal("Liberation Sans", library.Resolve("Brand", false, false).Family);
        Assert.Equal(("Liberation Sans", true), (library.Resolve("Other", true, false).Family, library.Resolve("Other", true, false).Bold));
    }

    /// <summary>
    ///     Proves that the list of bundled families cannot be changed by a caller: it is a read-only view, so the shared
    ///     names that validate and resolve families stay as they are.
    /// </summary>
    [Fact]
    public void FontLibrary_BundledFamilies_CallerCannotChangeTheSharedList()
    {
        // Arrange
        var families = FontLibrary.BundledFamilies;

        // Act
        var asList = (IList<string>)families;

        // Assert
        Assert.False(families is string[], "the backing array must not be exposed");
        Assert.True(asList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => asList[0] = "Comic Sans");
        Assert.Equal(Families, FontLibrary.BundledFamilies.Take(Families.Length));
        Assert.Equal("Liberation Sans", FontLibrary.Default.Resolve("Liberation Sans", false, false).Family);
    }

    /// <summary>
    ///     Proves that a face that a theme font lacks symbols for gets them from the chain (no look-alike substitution is
    ///     left): see <see cref="FontLibrary_MakeShowable_StatusSymbolsWithAsciiOnlyThemeFont_AreDrawnByTheChain"/>.
    ///     This test proves the converse for the bundled sans face: its own glyphs are used when it has them.
    /// </summary>
    [Fact]
    public void FontLibrary_Runs_CharactersOfThePrimaryFace_AreOneStretchOfThatFace()
    {
        // Arrange
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act
        var runs = face.Runs("Caf\u00E9 \u2014 \u20AC 1.5");

        // Assert
        var run = Assert.Single(runs);
        Assert.Same(face, run.Face);
        Assert.Equal("Caf\u00E9 \u2014 \u20AC 1.5", run.Text);
        Assert.Empty(face.Runs(string.Empty));
    }

    /// <summary>
    ///     Proves the rule for invisible format characters: characters that only control breaking (word joiner, zero-width
    ///     no-break space) are dropped without a report when no face maps them, the selector or joiner of a replaced
    ///     character goes with that character without a report of its own, and a selector that stands alone is
    ///     invisible, so it is dropped without a report too (an invisible character is never a missing glyph).
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_InvisibleFormatCharacters_AreDroppedWithoutAReport()
    {
        // Arrange: the bundled sans face has no glyph for U+2060, U+FEFF, U+FE0E, and U+FE0F
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var breakOnly = face.MakeShowable("a\u2060b\uFEFFc", missing);
        var withSymbol = face.MakeShowable("\uE000\uFE0F \u2713\uFE0F", missing);
        var standalone = face.MakeShowable("x\uFE0Fy", missing);

        // Assert
        Assert.False(face.CanShow(0x2060));
        Assert.False(face.CanShow(0xFE0F));
        Assert.Equal("abc", breakOnly);
        Assert.Equal("? \u2713", withSymbol);
        Assert.Equal("xy", standalone);
        Assert.Equal([0xE000], missing);
    }

    /// <summary>
    ///     Proves that the selector or joiner of a replaced character goes with that character also when the face has a
    ///     glyph of its own for it (as a custom font may), and that the same characters after a character that was shown,
    ///     or alone, are still judged by the glyphs of the face.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_SelectorsAfterReplacedCharacter_AreDroppedEvenWhenTheFaceHasAGlyph()
    {
        // Arrange: a custom family whose font has glyphs for the zero-width joiner and non-joiner (the font of the bundled
        // sans face, loaded as a custom font), so that the face can show both
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "joiners.ttf"), LiberationSansBytes());
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Joiners", "joiners.ttf", null, null, null)], scope, []);
        var face = new FontLibrary(kerning: false, custom).Resolve("Joiners", false, false);
        var missing = new List<int>();

        // Act
        var afterReplaced = face.MakeShowable("\uE000\u200D\uE000\u200C x", missing);
        var afterShown = face.MakeShowable("a\u200Db\u200C", missing);
        var standalone = face.MakeShowable("\u200D", missing);

        // Assert: the face can show both characters, the ones behind a replaced character are dropped without a report, and
        // the ones behind a shown character or standing alone are kept because the face has a glyph for them
        Assert.True(face.CanShow(0x200D));
        Assert.True(face.CanShow(0x200C));
        Assert.Equal("?? x", afterReplaced);
        Assert.Equal("a\u200Db\u200C", afterShown);
        Assert.Equal("\u200D", standalone);
        Assert.Equal([0xE000, 0xE000], missing);
    }

    /// <summary>
    ///     Proves that text in a theme font that has no space glyph keeps the advance of its spaces: the space is drawn
    ///     with the first face of the fallback chain that has it, so the stretches measure, break, and draw the text with
    ///     its spaces, and no space is dropped.
    /// </summary>
    [Fact]
    public void FontLibrary_Runs_ThemeFontWithoutSpace_DrawsTheSpaceWithAChainFace()
    {
        // Arrange: a theme font with the printable ASCII letters but no space and no no-break space
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestNoSpace-Regular.otf"), Path.Join(scratch.Path, "nospace.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("NoSpace", "nospace.otf", null, null, null)], scope, []);
        var face = new FontLibrary(kerning: false, custom).Resolve("NoSpace", false, false);
        var style = new RunStyle(face, 11, new Rgb(0, 0, 0), false, false, null, null);

        // Act
        var runs = face.Runs("ab cd");
        var shown = face.MakeShowable("ab cd\u00A0ef", null);
        var lines = LineBreaker.Break([new TextItem("ab cd ef gh", style)], face.Measure("ab cd", 11) + 0.5, false);

        // Assert: the font lacks the space, and the stretches keep it: letters in the theme font, the space in a chain face
        Assert.False(face.CanShow(' '));
        Assert.Equal(["ab", " ", "cd"], runs.Select(run => run.Text));
        Assert.Same(face, runs[0].Face);
        Assert.NotSame(face, runs[1].Face);
        Assert.True(runs[1].Face.CanShow(' '));
        Assert.Same(face, runs[2].Face);
        Assert.Equal(face.Measure("ab", 11) + runs[1].Face.Measure(" ", 11) + face.Measure("cd", 11), face.Measure("ab cd", 11), 6);
        Assert.True(face.Measure("ab cd", 11) > face.Measure("abcd", 11));

        // Assert: nothing is replaced, a no-break space is drawn with the chain face too, and the breaker measures the spaces
        Assert.Equal("ab cd\u00A0ef", shown);
        Assert.Equal(["ab cd", "ef gh"], lines.Select(line => line.Text));
        Assert.Equal(face.Measure("ab cd", 11), lines[0].Width, 6);
    }

    /// <summary>
    ///     Proves that a combining mark that no face has and that has no character to belong to (at the start of a text,
    ///     or after white space) is a missing glyph like any other: it becomes a question mark and is reported, while a
    ///     mark that follows a shown character is dropped with a report, and a mark that follows a replaced character goes
    ///     with it without a second question mark.
    /// </summary>
    [Fact]
    public void FontLibrary_MakeShowable_StandaloneUncoveredCombiningMark_BecomesQuestionMarkAndIsReported()
    {
        // Arrange: U+1AB0 (combining doubled circumflex accent above) is in no bundled font
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var atStart = face.MakeShowable("\u1AB0 start", missing);
        var afterSpace = face.MakeShowable("a \u1AB0 b", missing);
        var afterBase = face.MakeShowable("e\u1AB0x", missing);
        var afterReplaced = face.MakeShowable("\uE000\u1AB0", missing);

        // Assert
        Assert.Equal("? start", atStart);
        Assert.Equal("a ? b", afterSpace);
        Assert.Equal("ex", afterBase);
        Assert.Equal("?", afterReplaced);
        Assert.Equal([0x1AB0, 0x1AB0, 0x1AB0, 0xE000], missing);
    }

    /// <summary>
    ///     Proves that a custom theme font given as an additional face wins over the bundled family of the same name, that
    ///     the style slots of the theme (not the file) decide which face is bold or italic, and that the standard
    ///     fallback chain fills the gaps of the theme font: the symbols the font lacks are drawn by faces of the chain
    ///     and the Latin text by the theme font.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_ThemeFontViaAdditionalFaces_WinsAndChainFillsItsGaps()
    {
        // Arrange: the ASCII-only test font is the regular and the bold face of the theme family "Liberation Sans" (the
        // name of a bundled family) and a family "Brand"
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "theme.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();
        var custom = CustomFonts.Load(
            [new FontSpec("Liberation Sans", "theme.otf", "theme.otf", null, null), new FontSpec("Brand", "theme.otf", null, null, null)],
            scope,
            diagnostics);
        var library = new FontLibrary(kerning: false, custom);
        var bundled = new FontLibrary().Resolve("Liberation Sans", false, false);

        // Act
        var regular = library.Resolve("Liberation Sans", false, false);
        var bold = library.Resolve("Liberation Sans", true, false);
        var brand = library.Resolve("Brand", false, false);
        var runs = regular.Runs("Status \u2713 \u00E9 \u26A0 done");

        // Assert: the theme face wins over the bundled family, and its slots decide the style
        Assert.Empty(diagnostics);
        Assert.Equal(3, custom.Faces.Count);
        Assert.NotSame(bundled, regular);
        Assert.NotSame(bundled.Font, regular.Font);
        Assert.NotSame(regular.Font, bold.Font);
        Assert.Equal(("Liberation Sans", false, false), (regular.Source!.Family, regular.Source.IsBold, regular.Source.IsItalic));
        Assert.Equal(("Liberation Sans", true, false), (bold.Source!.Family, bold.Source.IsBold, bold.Source.IsItalic));
        Assert.Equal("Brand", brand.Family);

        // Assert: the chain is never a target of a theme family, but fills the gaps of the theme font: the theme font draws
        // the ASCII text, the chain draws the check mark, the accented letter (the test font is ASCII only), and the warning sign
        Assert.Equal("Status \u2713 \u00E9 \u26A0 done", string.Concat(runs.Select(run => run.Text)));
        Assert.Same(regular, runs[0].Face);
        Assert.Equal("Status ", runs[0].Text);
        Assert.NotSame(regular, runs[1].Face);
        Assert.Same(regular, runs[^1].Face);
        Assert.All(runs, run => Assert.All(run.Text.EnumerateRunes(), rune => Assert.True(run.Face.CanShow(rune.Value))));
        Assert.Empty(regular.FindMissing("Status \u2713 \u00E9 \u26A0 done"));
        Assert.Equal([0xE000], regular.FindMissing("a \uE000"));
    }

    /// <summary>
    ///     Proves that text with symbols that another face draws is measured, broken into lines, and justified
    ///     consistently: the width of a text is the sum of the widths of its stretches, the line breaker treats a word
    ///     with a symbol in it as one word of one style (it never breaks inside it), every line fits, no words are lost,
    ///     and the extra space of justification is spread over the spaces so that the lines fill the width exactly.
    /// </summary>
    [Fact]
    public void FontLibrary_Runs_MixedFaces_MeasureAndLineBreakAgree()
    {
        // Arrange: a paragraph with symbols from three fallback faces, some glued to words (no space around them)
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var style = new RunStyle(face, 11, new Rgb(0, 0, 0), false, false, null, null);
        const string text = "Passed \u2713 and failed\u274C twice, careful \u26A0 with the arrow\u2192next and the party \U0001F389 words go on and on until the line must wrap here";

        // Act
        var runs = face.Runs(text);
        var measured = face.Measure(text, 11);
        var lines = LineBreaker.Break([new TextItem(text, style)], 150, false);
        var justified = LineBreaker.Break([new TextItem(text, style)], 150, true);

        // Assert: the stretches hold every character once, and the width is the sum of the widths of the stretches
        Assert.Equal(text, string.Concat(runs.Select(run => run.Text)));
        Assert.Contains(runs, run => !ReferenceEquals(run.Face, face));
        Assert.Equal(runs.Sum(run => run.Face.Measure(run.Text, 11)), measured, 6);
        Assert.True(measured > face.Measure("Passed  and failed twice", 11));

        // Assert: the lines fit, hold all the words in order, and a word with a symbol glued to it is never split
        Assert.True(lines.Count > 2);
        Assert.All(lines, line => Assert.True(line.Width <= 150.001, line.Text));
        Assert.All(lines, line => Assert.Equal(line.Width, line.Segments.Sum(segment => segment.Width), 6));
        Assert.All(lines, line => Assert.Equal(line.Width, face.Measure(line.Text, 11), 6));
        Assert.Equal(text.Split(' '), string.Join(' ', lines.Select(line => line.Text)).Split(' '));
        Assert.Contains(lines, line => line.Text.Contains("failed\u274C", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.Contains("arrow\u2192next", StringComparison.Ordinal));

        // Assert: justification widens only the spaces (which stay in the text face), and fills every full line
        Assert.All(justified.Take(justified.Count - 1), line => Assert.Equal(150, line.JustifiedWidth, 3));
        Assert.Equal(lines.Select(line => line.Text), justified.Select(line => line.Text));
        Assert.All(justified.Where(line => line.ExtraSpace > 0), line => Assert.True(line.SpaceCount > 0));
    }
}
