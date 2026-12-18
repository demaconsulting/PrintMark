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
    ///     Proves the order in which a custom family that has only some of its faces gives the nearest face: an italic face
    ///     that is missing gives the upright face of the same weight, then the regular weight of the same slant, then the
    ///     regular face, and an upright face is never replaced by an italic one.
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
    [InlineData("R,BI", false, true, "R")]
    [InlineData("R,BI", true, true, "BI")]
    [InlineData("R,B,I", true, true, "B")]
    [InlineData("R,I,BI", true, false, "R")]
    [InlineData("R,B,BI", false, true, "R")]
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
    private static byte[] LiberationSansBytes()
    {
        using var stream = typeof(FontLibrary).Assembly.GetManifestResourceStream("DemaConsulting.PrintMark.Fonts.LiberationSans-Regular.ttf")
            ?? throw new InvalidOperationException("The bundled font is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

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
        Assert.Equal(Families, FontLibrary.BundledFamilies);
        Assert.Equal("Liberation Sans", FontLibrary.Default.Resolve("Liberation Sans", false, false).Family);
    }

    /// <summary>
    ///     Proves that a look-alike that the face lacks is not used: with a face that has neither the square root sign
    ///     nor the multiplication sign, a check mark and a cross each become a question mark and are reported as replaced
    ///     with their own code point, and none is reported as substituted.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_StatusSymbolsWithoutLookAlikeInFace_BecomeQuestionMarksAndAreReported()
    {
        // Arrange: the test font has only printable ASCII, so it lacks U+221A and U+00D7
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "ascii.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Ascii", "ascii.otf", null, null, null)], scope, []);
        var face = new FontLibrary(kerning: false, custom).Resolve("Ascii", false, false);
        var replaced = new List<int>();
        var substituted = new List<(int CodePoint, string Replacement)>();

        // Act
        var result = FontLibrary.Substitute(face, "\u2713 \u274C \u26A0", replaced, substituted);

        // Assert: the face lacks the stand-ins for the check and the cross, but has '!' for the warning sign
        Assert.False(face.CanShow(0x221A));
        Assert.False(face.CanShow(0x00D7));
        Assert.Equal("? ? !", result);
        Assert.Equal([0x2713, 0x274C], replaced);
        Assert.Equal([0x26A0], substituted.Select(entry => entry.CodePoint));
    }

    /// <summary>
    ///     Proves the rule for invisible format characters: characters that only control breaking (zero-width space, word
    ///     joiner, zero-width no-break space) are dropped without a report when the face lacks them, the selector or joiner
    ///     of a replaced symbol goes with that symbol without a report of its own, and the same character standing alone
    ///     is an unsupported character that is replaced and reported.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_InvisibleFormatCharacters_AreDroppedOnlyWhenBreakOnlyOrPartOfASymbol()
    {
        // Arrange: the bundled sans face has no glyph for U+2060, U+FEFF, U+FE0E, and U+FE0F
        var face = new FontLibrary().Resolve("Liberation Sans", false, false);
        var replaced = new List<int>();
        var substituted = new List<(int CodePoint, string Replacement)>();

        // Act
        var breakOnly = FontLibrary.Substitute(face, "a\u2060b\uFEFFc", replaced, substituted);
        var withSymbol = FontLibrary.Substitute(face, "\u2603\uFE0F \u2713\uFE0F", replaced, substituted);
        var standalone = FontLibrary.Substitute(face, "x\uFE0Fy", replaced, substituted);

        // Assert
        Assert.Equal("abc", breakOnly);
        Assert.Equal("? \u221A", withSymbol);
        Assert.Equal("x?y", standalone);
        Assert.Equal([0x2603, 0xFE0F], replaced);
        Assert.Equal([0x2713], substituted.Select(entry => entry.CodePoint));
    }

    /// <summary>
    ///     Proves that the selector or joiner of a replaced symbol goes with that symbol also when the face has a glyph of
    ///     its own for it (as a custom font may), and that the same characters after a character that was shown, or alone,
    ///     are still judged by the glyphs of the face.
    /// </summary>
    [Fact]
    public void FontLibrary_Substitute_SelectorsAfterReplacedSymbol_AreDroppedEvenWhenTheFaceHasAGlyph()
    {
        // Arrange: a custom family whose font has glyphs for the zero-width joiner and non-joiner (the font of the bundled
        // sans face, loaded as a custom font), so that the face can show both
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "joiners.ttf"), LiberationSansBytes());
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Joiners", "joiners.ttf", null, null, null)], scope, []);
        var face = new FontLibrary(kerning: false, custom).Resolve("Joiners", false, false);
        var replaced = new List<int>();

        // Act
        var afterReplaced = FontLibrary.Substitute(face, "\u2603\u200D\u2603\u200C x", replaced);
        var afterShown = FontLibrary.Substitute(face, "a\u200Db\u200C", replaced);
        var standalone = FontLibrary.Substitute(face, "\u200D", replaced);

        // Assert: the face can show both characters, the ones behind a replaced symbol are dropped without a report, and
        // the ones behind a shown character or standing alone are kept because the face has a glyph for them
        Assert.True(face.CanShow(0x200D));
        Assert.True(face.CanShow(0x200C));
        Assert.Equal("?? x", afterReplaced);
        Assert.Equal("a\u200Db\u200C", afterShown);
        Assert.Equal("\u200D", standalone);
        Assert.Equal([0x2603, 0x2603], replaced);
    }
}
