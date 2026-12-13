using System.Reflection;
using DemaConsulting.PdfKit;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the Liberation Fonts that PrintMark bundles are usable as intended: every face
///     loads through PdfKit, may be embedded and subset, covers the characters the output needs, measures predictably,
///     and survives a round trip through a saved PDF document. The tests read the font files that are embedded in
///     this test assembly from the library sources, so they test exactly the files that ship.
/// </summary>
public class LiberationFontsTests
{
    /// <summary>
    ///     The three families and four styles that make up the twelve faces.
    /// </summary>
    private static readonly string[] Families = ["Sans", "Serif", "Mono"];

    /// <summary>
    ///     The four style names that Liberation Fonts uses in file names.
    /// </summary>
    private static readonly string[] Styles = ["Regular", "Bold", "Italic", "BoldItalic"];

    /// <summary>
    ///     Enumerates every face as a (family, style) pair, in a fixed order.
    /// </summary>
    /// <returns>The twelve (family, style) pairs.</returns>
    private static IEnumerable<(string Family, string Style)> AllFaces() =>
        Families.SelectMany(family => Styles.Select(style => (family, style)));

    /// <summary>
    ///     Reads the bytes of one embedded font file.
    /// </summary>
    /// <param name="family">The family: Sans, Serif, or Mono.</param>
    /// <param name="style">The style: Regular, Bold, Italic, or BoldItalic.</param>
    /// <returns>The font file bytes.</returns>
    private static byte[] ReadFace(string family, string style)
    {
        var name = $"Fonts.Liberation{family}-{style}.ttf";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The embedded font '{name}' is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Loads one face through PdfKit.
    /// </summary>
    /// <param name="family">The family: Sans, Serif, or Mono.</param>
    /// <param name="style">The style: Regular, Bold, Italic, or BoldItalic.</param>
    /// <returns>The loaded font.</returns>
    private static PdfEmbeddedFont LoadFace(string family, string style) =>
        PdfEmbeddedFont.Load(ReadFace(family, style));

    /// <summary>
    ///     Proves that all twelve faces (three families in four styles) are present and load as TrueType fonts whose
    ///     license permits embedding and subsetting.
    /// </summary>
    [Fact]
    public void LiberationFonts_Load_EachFace_LoadsAsEmbeddableSubsettableFont()
    {
        foreach (var (family, style) in AllFaces())
        {
            // Act: load the face; PdfKit refuses fonts that are malformed or whose license forbids embedding
            var font = LoadFace(family, style);

            // Assert: a real font that documents may subset
            Assert.True(font.GlyphCount > 500, $"{family} {style}");
            Assert.True(font.IsSubsettable, $"{family} {style}");
            Assert.Equal(PdfFontOutlineFormat.TrueType, font.OutlineFormat);
            Assert.Equal(2048, font.UnitsPerEm);
        }
    }

    /// <summary>
    ///     Proves that the bold faces report a bold weight and the regular faces a regular weight, so the style names
    ///     in the file names can be relied on.
    /// </summary>
    [Fact]
    public void LiberationFonts_Load_EachFace_ReportsWeightMatchingItsStyle()
    {
        foreach (var (family, style) in AllFaces())
        {
            // Act
            var font = LoadFace(family, style);

            // Assert: 700 for bold styles, 400 otherwise
            Assert.True(
                font.Weight == (style.StartsWith("Bold", StringComparison.Ordinal) ? 700 : 400),
                $"{family} {style} has weight {font.Weight}");
        }
    }

    /// <summary>
    ///     Proves that the mono family is fixed-pitch and the sans and serif families are proportional, so code
    ///     keeps its columns and text does not.
    /// </summary>
    [Fact]
    public void LiberationFonts_Load_EachFace_PitchMatchesFamily()
    {
        foreach (var (family, style) in AllFaces())
        {
            // Act
            var font = LoadFace(family, style);

            // Assert: only Mono is fixed-pitch
            Assert.True(font.Metrics.IsFixedPitch == (family == "Mono"), $"{family} {style}");
        }
    }

    /// <summary>
    ///     Proves that every face maps the printable ASCII and Latin-1 characters and the punctuation, bullets, and
    ///     symbols that PrintMark output uses, so ordinary documents never hit a missing glyph.
    /// </summary>
    [Fact]
    public void LiberationFonts_Coverage_EachFace_CoversLatinPunctuationAndBullets()
    {
        // Arrange: ASCII and Latin-1 letters, typographic punctuation, the list bullets, an arrow, and the euro sign
        var required = Enumerable.Range(0x20, 0x7F - 0x20)
            .Concat(Enumerable.Range(0xA0, 0x100 - 0xA0))
            .Concat([0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2026, 0x2022, 0x25E6, 0x25AA, 0x2192, 0x20AC])
            .ToList();

        foreach (var (family, style) in AllFaces())
        {
            var font = LoadFace(family, style);

            // Act: find the characters without a glyph
            var missing = required.Where(codePoint => !HasGlyph(font, codePoint)).ToList();

            // Assert: none are missing
            Assert.True(missing.Count == 0, $"{family} {style} lacks U+{(missing.Count > 0 ? missing[0] : 0):X4}");
        }
    }

    /// <summary>
    ///     Proves that every face maps the basic Greek and Cyrillic letters: the capital and small Greek letters
    ///     U+0391 to U+03A9 and U+03B1 to U+03C9, and the Cyrillic letters U+0410 to U+044F.
    /// </summary>
    [Fact]
    public void LiberationFonts_Coverage_EachFace_CoversBasicGreekAndCyrillic()
    {
        // Arrange: the Greek capitals (U+03A2 is unassigned), the Greek small letters, and the basic Cyrillic letters
        var required = Enumerable.Range(0x391, 0x3A9 - 0x391 + 1).Where(codePoint => codePoint != 0x3A2)
            .Concat(Enumerable.Range(0x3B1, 0x3C9 - 0x3B1 + 1))
            .Concat(Enumerable.Range(0x410, 0x44F - 0x410 + 1))
            .ToList();

        foreach (var (family, style) in AllFaces())
        {
            var font = LoadFace(family, style);

            // Act: find the letters without a glyph
            var missing = required.Where(codePoint => !HasGlyph(font, codePoint)).ToList();

            // Assert: none are missing
            Assert.True(missing.Count == 0, $"{family} {style} lacks U+{(missing.Count > 0 ? missing[0] : 0):X4}");
        }
    }

    /// <summary>
    ///     Proves that characters outside the fonts' coverage are reported as unmapped in every face, which is what lets
    ///     PrintMark substitute them before drawing.
    /// </summary>
    [Fact]
    public void LiberationFonts_Coverage_UncoveredCharacters_AreReportedUnmapped()
    {
        foreach (var (family, style) in AllFaces())
        {
            // Arrange
            var font = LoadFace(family, style);

            // Act / Assert: an emoji, a check mark, and the replacement character have no glyph; covered text encodes
            Assert.False(HasGlyph(font, 0x1F600), $"{family} {style} emoji");
            Assert.False(HasGlyph(font, 0x2713), $"{family} {style} check mark");
            Assert.False(HasGlyph(font, 0xFFFD), $"{family} {style} replacement character");
            Assert.False(font.CanEncode("\U0001F600"), $"{family} {style} emoji text");
            Assert.True(font.CanEncode("Caf\u00E9 \u2014 \u201C" + "quoted" + "\u201D"), $"{family} {style} covered text");
        }
    }

    /// <summary>
    ///     Proves that text widths of every face are positive and scale linearly with the font size.
    /// </summary>
    [Fact]
    public void LiberationFonts_Metrics_Widths_ScaleWithSize()
    {
        // Arrange
        const string sample = "The quick brown fox jumps over the lazy dog";

        foreach (var (family, style) in AllFaces())
        {
            var font = LoadFace(family, style);

            // Act: measure at two sizes with kerning off, the way layout does
            var at10 = font.MeasureWidth(sample, 10, kerning: false);
            var at20 = font.MeasureWidth(sample, 20, kerning: false);

            // Assert: positive and linear in size
            Assert.True(at10 > 0, $"{family} {style}");
            Assert.Equal(at10 * 2, at20, 6);
        }
    }

    /// <summary>
    ///     Proves that in every family bold text is wider than regular text and bold italic text is wider than italic
    ///     text.
    /// </summary>
    [Fact]
    public void LiberationFonts_Metrics_BoldFaces_AreWiderThanRegularFaces()
    {
        // Arrange
        const string sample = "The quick brown fox jumps over the lazy dog";

        foreach (var family in Families.Where(family => family != "Mono"))
        {
            // Act: measure the four styles at one size
            double Width(string style) => LoadFace(family, style).MeasureWidth(sample, 10, kerning: false);

            // Assert: bold is wider than regular, and bold italic wider than italic
            Assert.True(Width("Bold") > Width("Regular"), $"{family} bold");
            Assert.True(Width("BoldItalic") > Width("Italic"), $"{family} bold italic");
        }
    }

    /// <summary>
    ///     Proves that every style of the mono family gives every character the same width, so the columns of code line
    ///     up.
    /// </summary>
    [Fact]
    public void LiberationFonts_Metrics_MonoFaces_GiveEveryCharacterTheSameWidth()
    {
        foreach (var style in Styles)
        {
            // Arrange
            var mono = LoadFace("Mono", style);

            // Act: measure six narrow, six wide, and six mixed characters
            var narrow = mono.MeasureWidth("iiiiii", 10, kerning: false);
            var wide = mono.MeasureWidth("MMMMMM", 10, kerning: false);
            var mixed = mono.MeasureWidth("i.M-W,", 10, kerning: false);

            // Assert: equal widths, and positive
            Assert.True(narrow > 0, $"Mono {style}");
            Assert.Equal(narrow, wide, 6);
            Assert.Equal(narrow, mixed, 6);
        }
    }

    /// <summary>
    ///     Proves that the same measurement always gives the same width, which layout needs for reproducible pages.
    /// </summary>
    [Fact]
    public void LiberationFonts_Metrics_Widths_AreDeterministic()
    {
        // Arrange: two independent loads of the same face
        var first = LoadFace("Serif", "Italic");
        var second = LoadFace("Serif", "Italic");

        // Act / Assert: identical results for the same text
        Assert.Equal(first.MeasureWidth("Hello, world", 11, kerning: false), second.MeasureWidth("Hello, world", 11, kerning: false));
    }

    /// <summary>
    ///     Proves that each of the twelve faces is embedded in a saved PDF document as a subset: a font program with a
    ///     tagged name of the face, far smaller than the font file.
    /// </summary>
    [Fact]
    public void LiberationFonts_Embed_EachFace_IsSavedAsSubsetOfTheFace()
    {
        foreach (var (family, style) in AllFaces())
        {
            // Arrange: a document that shows a line in this face only
            var face = LoadFace(family, style);
            using var document = PdfDocument.Create();
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            content.BeginText().SetFont(face, 12).MoveText(72, 700).ShowText("Subset \u2022 Caf\u00E9").EndText();
            content.Finish();

            // Act: save the document
            var bytes = document.ToArray();
            var raw = System.Text.Encoding.Latin1.GetString(bytes);

            // Assert: one embedded font program, named after the face with a subset tag, and much smaller than the file
            Assert.Equal(PostScriptName(family, style), face.BaseFontName);
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{PostScriptName(family, style)}\\b", raw);
            Assert.Equal(1, CountOccurrences(raw, "/FontFile2"));
            Assert.True(bytes.Length < ReadFace(family, style).Length / 2, $"{family} {style} is not a subset");
        }
    }

    /// <summary>
    ///     Proves that a document that uses all twelve faces embeds twelve different subsets, one per face.
    /// </summary>
    [Fact]
    public void LiberationFonts_Embed_AllFaces_SavedDocumentHoldsOneSubsetPerFace()
    {
        // Arrange: a one-page document that shows a line in each of the twelve faces
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var y = 740.0;
        foreach (var (family, style) in AllFaces())
        {
            content.BeginText().SetFont(LoadFace(family, style), 12).MoveText(72, y).ShowText($"{family} {style}").EndText();
            y -= 20;
        }

        content.Finish();

        // Act: save the document
        var bytes = document.ToArray();
        var raw = System.Text.Encoding.Latin1.GetString(bytes);

        // Assert: twelve font programs and a differently named subset for every face, far smaller than the font files
        Assert.Equal(12, CountOccurrences(raw, "/FontFile2"));
        foreach (var (family, style) in AllFaces())
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{PostScriptName(family, style)}\\b", raw);
        }

        var fullSize = AllFaces().Sum(face => ReadFace(face.Family, face.Style).Length);
        Assert.True(bytes.Length < fullSize / 4, "Subsetting keeps the document far smaller than the twelve full font files.");
    }

    /// <summary>
    ///     Proves that text drawn with every face can be extracted again from the saved PDF document, so the glyph
    ///     mapping survives embedding.
    /// </summary>
    [Fact]
    public void LiberationFonts_Embed_AllFaces_TextIsExtractableFromSavedDocument()
    {
        // Arrange: a one-page document that shows a line in each of the twelve faces
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var expected = new List<string>();
        var y = 740.0;
        foreach (var (family, style) in AllFaces())
        {
            var line = $"{family} {style} \u2022 Caf\u00E9 \u0416\u03A9";
            expected.Add(line);
            content.BeginText().SetFont(LoadFace(family, style), 12).MoveText(72, y).ShowText(line).EndText();
            y -= 20;
        }

        content.Finish();

        // Act: save and read the document back
        var bytes = document.ToArray();
        using var reopened = PdfDocument.Open(bytes);
        var text = PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken).Text;

        // Assert: every line is extractable
        foreach (var line in expected)
        {
            Assert.Contains(line, text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Gets the PostScript name that a face carries in a PDF document: the family name, followed by the style unless
    ///     the face is the regular one.
    /// </summary>
    /// <param name="family">The family: Sans, Serif, or Mono.</param>
    /// <param name="style">The style: Regular, Bold, Italic, or BoldItalic.</param>
    /// <returns>The name, for example <c>LiberationSans-BoldItalic</c> or <c>LiberationMono</c>.</returns>
    private static string PostScriptName(string family, string style) =>
        style == "Regular" ? $"Liberation{family}" : $"Liberation{family}-{style}";

    /// <summary>
    ///     Tells whether a font has a glyph other than the missing-glyph placeholder for a character.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="codePoint">The Unicode code point.</param>
    /// <returns><see langword="true"/> when the font maps the character to a real glyph.</returns>
    private static bool HasGlyph(PdfEmbeddedFont font, int codePoint) =>
        font.TryGetGlyphId(codePoint, out var glyph) && glyph != 0;

    /// <summary>
    ///     Counts the non-overlapping occurrences of a text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The text to count.</param>
    /// <returns>The number of occurrences.</returns>
    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
