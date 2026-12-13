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
    ///     Proves that every face maps all printable Latin-1 characters and the punctuation, bullets, and symbols
    ///     that PrintMark output uses, so ordinary documents never hit a missing glyph.
    /// </summary>
    [Fact]
    public void LiberationFonts_Coverage_EachFace_CoversLatinPunctuationAndBullets()
    {
        // Arrange: ASCII and Latin-1 letters, typographic punctuation, bullets, an arrow, euro, Greek, and Cyrillic
        var required = Enumerable.Range(0x20, 0x7F - 0x20)
            .Concat(Enumerable.Range(0xA0, 0x100 - 0xA0))
            .Concat([0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2026, 0x2022, 0x25E6, 0x25AA, 0x2192, 0x20AC])
            .Concat(Enumerable.Range(0x3B1, 5))
            .Concat(Enumerable.Range(0x410, 5))
            .ToList();

        foreach (var (family, style) in AllFaces())
        {
            var font = LoadFace(family, style);

            // Act: find the characters without a glyph
            var missing = required.Where(codePoint => !font.TryGetGlyphId(codePoint, out var glyph) || glyph == 0).ToList();

            // Assert: none are missing
            Assert.True(missing.Count == 0, $"{family} {style} lacks U+{(missing.Count > 0 ? missing[0] : 0):X4}");
        }
    }

    /// <summary>
    ///     Proves that characters outside the fonts' coverage are reported as unmapped, which is what lets PrintMark
    ///     substitute them before drawing.
    /// </summary>
    [Fact]
    public void LiberationFonts_Coverage_UncoveredCharacters_AreReportedUnmapped()
    {
        // Arrange
        var font = LoadFace("Sans", "Regular");

        // Act / Assert: an emoji and the replacement character have no glyph
        Assert.False(font.TryGetGlyphId(0x1F600, out var emoji) && emoji != 0);
        Assert.False(font.TryGetGlyphId(0xFFFD, out var replacement) && replacement != 0);
        Assert.False(font.CanEncode("\U0001F600"));
        Assert.True(font.CanEncode("Caf\u00E9 \u2014 \u201C" + "quoted" + "\u201D"));
    }

    /// <summary>
    ///     Proves that text widths scale linearly with the font size, that bold text is wider than regular text, and
    ///     that the mono family gives every character the same width.
    /// </summary>
    [Fact]
    public void LiberationFonts_Metrics_Widths_ScaleWithSizeAndDifferByStyle()
    {
        // Arrange
        var regular = LoadFace("Sans", "Regular");
        var bold = LoadFace("Sans", "Bold");
        var mono = LoadFace("Mono", "Regular");
        const string sample = "The quick brown fox jumps over the lazy dog";

        // Act: measure at two sizes with kerning off, the way layout does
        var at10 = regular.MeasureWidth(sample, 10, kerning: false);
        var at20 = regular.MeasureWidth(sample, 20, kerning: false);
        var boldAt10 = bold.MeasureWidth(sample, 10, kerning: false);

        // Assert: positive, linear in size, bold wider, and mono columns equal
        Assert.True(at10 > 0);
        Assert.Equal(at10 * 2, at20, 6);
        Assert.True(boldAt10 > at10);
        Assert.Equal(mono.MeasureWidth("iiiiii", 10, kerning: false), mono.MeasureWidth("MMMMMM", 10, kerning: false), 6);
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
    ///     Proves that text drawn with every face can be saved into a PDF document, that the font program is embedded
    ///     as a subset, and that the text can be extracted again.
    /// </summary>
    [Fact]
    public void LiberationFonts_Embed_AllFaces_SavedDocumentKeepsSubsetFontsAndExtractableText()
    {
        // Arrange: a one-page document that shows a line in each of the twelve faces
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        var expected = new List<string>();
        var y = 740.0;
        foreach (var family in Families)
        {
            foreach (var style in Styles)
            {
                var line = $"{family} {style} \u2022 Caf\u00E9";
                expected.Add(line);
                content.BeginText().SetFont(LoadFace(family, style), 12).MoveText(72, y).ShowText(line).EndText();
                y -= 20;
            }
        }

        content.Finish();

        // Act: save and read the document back
        var bytes = document.ToArray();
        using var reopened = PdfDocument.Open(bytes);
        var text = PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken).Text;
        var raw = System.Text.Encoding.Latin1.GetString(bytes);

        // Assert: every line is extractable, fonts are embedded as subsets (tagged names, no full 400 KB programs)
        foreach (var line in expected)
        {
            Assert.Contains(line, text, StringComparison.Ordinal);
        }

        Assert.Contains("/FontFile2", raw, StringComparison.Ordinal);
        Assert.Matches("/BaseFont\\s*/[A-Z]{6}\\+Liberation", raw);
        Assert.True(bytes.Length < 600_000, "Subsetting keeps the document far smaller than the twelve full font files.");
    }
}
