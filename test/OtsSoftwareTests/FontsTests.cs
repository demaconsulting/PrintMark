using System.Buffers.Binary;
using DemaConsulting.Fonts;
using DemaConsulting.Fonts.Liberation;
using DemaConsulting.Fonts.Montserrat;
using DemaConsulting.Fonts.NotoEmoji;
using DemaConsulting.Fonts.NotoMath;
using DemaConsulting.Fonts.NotoSans;
using DemaConsulting.Fonts.NotoSymbols;
using DemaConsulting.PdfKit;
using FontsFace = DemaConsulting.Fonts.FontFace;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the Fonts Shared Package (the <c>DemaConsulting.Fonts</c> package
///     and its six data packages) that PrintMark relies on: the faces and license texts of the data packages, the
///     fallback from one face to another for each character, the resolution of family names and weights, faces made from font
///     bytes, and the use of the faces through PdfKit (loading, coverage, measuring, embedding, and text extraction).
///     The tests call the real packages directly, not through the PrintMark library.
/// </summary>
public class FontsTests
{
    /// <summary>
    ///     The collections of the six data packages, in the order of the standard fallback chain (Montserrat is not a
    ///     standard stage, so the chain puts it last).
    /// </summary>
    private static readonly FontCollection[] Collections =
    [
        LiberationFonts.Collection,
        NotoSansFonts.Collection,
        NotoMathFonts.Collection,
        NotoSymbolsFonts.Collection,
        NotoEmojiFonts.Collection,
        MontserratFonts.Collection
    ];

    /// <summary>
    ///     The six Montserrat faces in a fixed order: Light, Regular, Bold, ExtraBold, Italic, and Bold Italic.
    /// </summary>
    private static readonly FontsFace[] MontserratFaces =
    [
        MontserratFonts.Light, MontserratFonts.Regular, MontserratFonts.Bold, MontserratFonts.ExtraBold,
        MontserratFonts.Italic, MontserratFonts.BoldItalic
    ];

    /// <summary>
    ///     The twelve Liberation faces in a fixed order: Sans, Serif, and Mono, each regular, bold, italic, and bold
    ///     italic.
    /// </summary>
    private static readonly FontsFace[] LiberationFaces =
    [
        LiberationFonts.SansRegular, LiberationFonts.SansBold, LiberationFonts.SansItalic, LiberationFonts.SansBoldItalic,
        LiberationFonts.SerifRegular, LiberationFonts.SerifBold, LiberationFonts.SerifItalic, LiberationFonts.SerifBoldItalic,
        LiberationFonts.MonoRegular, LiberationFonts.MonoBold, LiberationFonts.MonoItalic, LiberationFonts.MonoBoldItalic
    ];

    /// <summary>
    ///     Makes the standard fallback chain over the six data packages.
    /// </summary>
    /// <returns>The chain: Liberation, Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, Noto Emoji, Montserrat.</returns>
    private static FontFallbackChain StandardChain() => FontFallbackChain.CreateStandard(Collections);

    /// <summary>
    ///     Loads a face through PdfKit.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <returns>The loaded font.</returns>
    private static PdfEmbeddedFont LoadInPdfKit(FontsFace face)
    {
        using var stream = face.Open();
        return PdfEmbeddedFont.Load(stream, face.FaceIndex);
    }

    /// <summary>
    ///     Tells whether a font has a glyph other than the missing-glyph placeholder for a character.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="codePoint">The Unicode code point.</param>
    /// <returns><see langword="true"/> when the font maps the character to a real glyph.</returns>
    private static bool HasGlyph(PdfEmbeddedFont font, int codePoint) =>
        font.TryGetGlyphId(codePoint, out var glyph) && glyph != 0;

    /// <summary>
    ///     Gets the PostScript name that a Liberation face carries in a PDF document: the family name without spaces,
    ///     followed by the style unless the face is the regular one.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <returns>The name, for example <c>LiberationSans-BoldItalic</c> or <c>LiberationMono</c>.</returns>
    private static string PostScriptName(FontsFace face)
    {
        var style = (face.IsBold ? "Bold" : string.Empty) + (face.IsItalic ? "Italic" : string.Empty);
        var family = face.Family.Replace(" ", string.Empty, StringComparison.Ordinal);
        return style.Length == 0 ? family : $"{family}-{style}";
    }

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

    /// <summary>
    ///     Proves that the six data packages expose the faces that PrintMark relies on: Liberation Sans, Serif, and
    ///     Mono in regular, bold, italic, and bold italic, Noto Sans in four styles, Noto Sans Math, Noto Sans Symbols
    ///     and Symbols 2, Noto Emoji, and Montserrat in six styles, each as a face of a collection.
    /// </summary>
    [Fact]
    public void Fonts_DataPackages_EachCollection_ExposesItsFaces()
    {
        // Act / Assert: the twelve Liberation faces, three families in four distinct styles
        Assert.Equal(12, LiberationFonts.Collection.Faces.Count);
        var families = LiberationFaces.Select(face => face.Family).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Assert.Equal(["Liberation Mono", "Liberation Sans", "Liberation Serif"], families);
        foreach (var family in families)
        {
            var styles = LiberationFaces.Where(face => face.Family == family).Select(face => (face.IsBold, face.IsItalic)).Distinct().Count();
            Assert.Equal(4, styles);
        }

        // Assert: Noto Sans has the four styles of the family (regular, bold, italic, and bold italic)
        Assert.Equal(4, NotoSansFonts.Collection.Faces.Count);
        Assert.Equal(
            [(400, false), (700, false), (400, true), (700, true)],
            new[] { NotoSansFonts.Regular, NotoSansFonts.Bold, NotoSansFonts.Italic, NotoSansFonts.BoldItalic }.Select(face => (face.Weight, face.IsItalic)));

        // Assert: one face for each other Noto collection, and the two symbol faces
        Assert.Equal("Noto Sans", NotoSansFonts.Regular.Family);
        Assert.Equal("Noto Sans Math", NotoMathFonts.Math.Family);
        Assert.Equal("Noto Sans Symbols", NotoSymbolsFonts.Symbols.Family);
        Assert.Equal("Noto Sans Symbols 2", NotoSymbolsFonts.Symbols2.Family);
        Assert.Equal("Noto Emoji", NotoEmojiFonts.Regular.Family);
        Assert.Equal(2, NotoSymbolsFonts.Collection.Faces.Count);
        Assert.Single(NotoMathFonts.Collection.Faces);
        Assert.Single(NotoEmojiFonts.Collection.Faces);

        // Assert: Montserrat has six faces of one family: Light 300, Regular 400, Bold 700, ExtraBold 800, and two italics
        Assert.Equal(6, MontserratFonts.Collection.Faces.Count);
        Assert.All(MontserratFaces, face => Assert.Equal("Montserrat", face.Family));
        Assert.Equal(
            [(300, false), (400, false), (700, false), (800, false), (400, true), (700, true)],
            MontserratFaces.Select(face => (face.Weight, face.IsItalic)));

        // Assert: every collection is found through its own faces and the faces of the collections are all readable
        foreach (var collection in Collections)
        {
            Assert.False(string.IsNullOrWhiteSpace(collection.Name));
            foreach (var face in collection.Faces)
            {
                Assert.True(face.Length > 10_000, $"{face.Family} is a real font file");
            }
        }
    }

    /// <summary>
    ///     Proves that a collection finds a face by family, weight, and slant, exactly: Montserrat has the weights 300,
    ///     400, 700, and 800 and the two italics, and a weight that the family lacks finds no face.
    /// </summary>
    [Fact]
    public void Fonts_Collection_FindByWeight_FindsTheExactFaceOnly()
    {
        // Act / Assert: each weight of Montserrat is found, the two bold weights stay apart
        Assert.Equal(MontserratFonts.Light, MontserratFonts.Collection.Find("Montserrat", 300, false));
        Assert.Equal(MontserratFonts.Regular, MontserratFonts.Collection.Find("Montserrat", 400, false));
        Assert.Equal(MontserratFonts.Bold, MontserratFonts.Collection.Find("Montserrat", 700, false));
        Assert.Equal(MontserratFonts.ExtraBold, MontserratFonts.Collection.Find("Montserrat", 800, false));
        Assert.Equal(MontserratFonts.Italic, MontserratFonts.Collection.Find("Montserrat", 400, true));
        Assert.Equal(MontserratFonts.BoldItalic, MontserratFonts.Collection.Find("Montserrat", 700, true));

        // Assert: the flags find the regular and the bold face, and a weight without a face finds nothing
        Assert.Equal(MontserratFonts.Regular, MontserratFonts.Collection.Find("Montserrat", false, false));
        Assert.Equal(MontserratFonts.Bold, MontserratFonts.Collection.Find("Montserrat", true, false));
        Assert.Null(MontserratFonts.Collection.Find("Montserrat", 600, false));
        Assert.Null(MontserratFonts.Collection.Find("Montserrat", 300, true));
        Assert.Equal(NotoSansFonts.Bold, NotoSansFonts.Collection.Find("Noto Sans", 700, false));
    }

    /// <summary>
    ///     Proves that the resolver chooses the face of the weight that was asked for, or the nearest one (600 gives
    ///     Bold, 500 gives Regular, 900 gives ExtraBold, 200 gives Light), that the flags are the weights 700 and 400,
    ///     and that a family with the two weights only gives the nearest of them.
    /// </summary>
    [Fact]
    public void Fonts_Resolver_Weight_ChoosesTheNearestFace()
    {
        // Arrange
        var resolver = new FontResolver(StandardChain(), new FontResolverOptions { MapCommonAliasesToBundled = true, UseSystemFonts = false });

        // Act / Assert: the exact weights and the nearest ones of Montserrat
        Assert.Equal(MontserratFonts.Light, resolver.Resolve("Montserrat", 300, false, out _).Face);
        Assert.Equal(MontserratFonts.ExtraBold, resolver.Resolve("Montserrat", 800, false, out _).Face);
        Assert.Equal(MontserratFonts.Bold, resolver.Resolve("Montserrat", 600, false, out _).Face);
        Assert.Equal(MontserratFonts.Regular, resolver.Resolve("Montserrat", 500, false, out _).Face);
        Assert.Equal(MontserratFonts.ExtraBold, resolver.Resolve("Montserrat", 900, false, out _).Face);
        Assert.Equal(MontserratFonts.Light, resolver.Resolve("Montserrat", 200, false, out _).Face);

        // Assert: the flags are the weights 700 and 400, so a request by flag and by weight find the same face
        Assert.Equal(resolver.Resolve("Montserrat", true, true, out _).Face, resolver.Resolve("Montserrat", 700, true, out _).Face);
        Assert.Equal(resolver.Resolve("Montserrat", false, false, out _).Face, resolver.Resolve("Montserrat", 400, false, out _).Face);

        // Assert: Noto Sans has the weights 400 and 700, so 300 gives Regular and 600 gives Bold
        Assert.Equal(NotoSansFonts.Regular, resolver.Resolve("Noto Sans", 300, false, out _).Face);
        Assert.Equal(NotoSansFonts.Bold, resolver.Resolve("Noto Sans", 600, false, out _).Face);
        Assert.Equal(NotoSansFonts.BoldItalic, resolver.Resolve("Noto Sans", true, true, out _).Face);
    }

    /// <summary>
    ///     Proves that Montserrat adds no character that the other bundled fonts lack, so that appending it to the
    ///     fallback chain can never change which face draws a character.
    /// </summary>
    [Fact]
    public void Fonts_Montserrat_NoCodePointsBeyondTheOtherBundledFonts()
    {
        // Arrange: the faces of every other data package
        var others = Collections.Where(collection => collection != MontserratFonts.Collection).SelectMany(collection => collection.Faces).ToList();

        foreach (var face in MontserratFaces)
        {
            for (var codePoint = 0; codePoint <= 0x10FFFF; codePoint++)
            {
                // Act / Assert: a character of Montserrat is also in another bundled face
                if (face.Covers(codePoint))
                {
                    Assert.True(others.Any(other => other.Covers(codePoint)), $"{face.SubfamilyName} U+{codePoint:X4} is only in Montserrat");
                }
            }
        }
    }

    /// <summary>
    ///     Proves that every data package carries the text of the license of its fonts (the SIL Open Font License) and
    ///     the provenance document, and that every face reports that its license permits embedding.
    /// </summary>
    [Fact]
    public void Fonts_DataPackages_EachCollection_CarriesLicenseTextProvenanceAndEmbeddableFaces()
    {
        foreach (var collection in Collections)
        {
            // Assert: the license text and the provenance travel with the fonts
            Assert.Contains("SIL OPEN FONT LICENSE", collection.LicenseText, StringComparison.OrdinalIgnoreCase);
            Assert.False(string.IsNullOrWhiteSpace(collection.Provenance), $"{collection.Name} provenance");

            // Assert: the license of every face allows embedding, and is the exact variant of the package: the Liberation
            // fonts have a Reserved Font Name (OFL-1.1-RFN), the Noto fonts have none (OFL-1.1-no-RFN)
            var expected = collection.Name.Contains("Liberation", StringComparison.OrdinalIgnoreCase) ? "OFL-1.1-RFN" : "OFL-1.1-no-RFN";
            foreach (var face in collection.Faces)
            {
                Assert.True(face.IsEmbeddable, $"{face.Family} {face.SubfamilyName}");
                Assert.Equal(expected, face.License);
            }
        }
    }

    /// <summary>
    ///     Proves that every Liberation face reports the weight and slant of its style, and that only the Mono faces
    ///     are fixed-pitch.
    /// </summary>
    [Fact]
    public void Fonts_Liberation_EachFace_ReportsWeightSlantAndPitchOfItsStyle()
    {
        foreach (var face in LiberationFaces)
        {
            var name = $"{face.Family} {face.SubfamilyName}";
            Assert.True(face.WeightClass == (face.IsBold ? 700 : 400), $"{name} has weight {face.WeightClass}");
            Assert.True(face.IsFixedPitch == (face.Family == "Liberation Mono"), name);
        }

        Assert.True(LiberationFonts.SansBoldItalic is { IsBold: true, IsItalic: true });
        Assert.True(LiberationFonts.SerifRegular is { IsBold: false, IsItalic: false });
    }

    /// <summary>
    ///     Proves that every Liberation face maps the printable ASCII and Latin-1 characters, the typographic
    ///     punctuation, the list bullets, the arrow, the euro sign, and the basic Greek and Cyrillic letters.
    /// </summary>
    [Fact]
    public void Fonts_Liberation_EachFace_CoversLatinPunctuationGreekAndCyrillic()
    {
        // Arrange: the characters that ordinary documents and the built-in theme need
        var required = Enumerable.Range(0x20, 0x7F - 0x20)
            .Concat(Enumerable.Range(0xA0, 0x100 - 0xA0))
            .Concat([0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2026, 0x2022, 0x25E6, 0x25AA, 0x2192, 0x20AC])
            .Concat(Enumerable.Range(0x391, 0x3A9 - 0x391 + 1).Where(codePoint => codePoint != 0x3A2))
            .Concat(Enumerable.Range(0x3B1, 0x3C9 - 0x3B1 + 1))
            .Concat(Enumerable.Range(0x410, 0x44F - 0x410 + 1))
            .ToList();

        foreach (var face in LiberationFaces)
        {
            // Act: find the characters the face does not cover
            var missing = required.Where(codePoint => !face.Covers(codePoint)).ToList();

            // Assert: none are missing
            Assert.True(missing.Count == 0, $"{face.Family} {face.SubfamilyName} lacks U+{(missing.Count > 0 ? missing[0] : 0):X4}");
        }
    }

    /// <summary>
    ///     Proves that the standard fallback chain gives a covered run of a face for the check mark, the cross, the
    ///     warning sign, the arrow, a mathematical symbol, and an emoji, and marks a private-use character as not
    ///     covered.
    /// </summary>
    [Fact]
    public void Fonts_Fallback_StandardChain_CoversSymbolsAndMarksPrivateUseUncovered()
    {
        // Arrange: the status symbols, an arrow, a mathematical symbol, an emoji
        var chain = StandardChain();
        var primary = LiberationFonts.SansRegular;

        foreach (var codePoint in new[] { 0x2713, 0x274C, 0x26A0, 0x2192, 0x2211, 0x1F600 })
        {
            // Act: split a text that holds the character between letters
            var text = "A" + char.ConvertFromUtf32(codePoint) + "B";
            var runs = GlyphFallback.SplitRuns(primary, text, chain);

            // Assert: every run is covered, and the run of the character is drawn with a face that has the glyph
            Assert.All(runs, run => Assert.True(run.IsCovered, $"U+{codePoint:X4}"));
            var run = Assert.Single(runs, item => item.Start <= 1 && item.Start + item.Length > 1);
            Assert.True(run.Face.Covers(codePoint), $"U+{codePoint:X4}");
            Assert.Equal(text.Length, runs.Sum(item => item.Length));
        }

        // Act / Assert: no face covers a private-use character, and the run says so
        var uncovered = GlyphFallback.SplitRuns(primary, "A\uE000B", chain);
        Assert.Contains(uncovered, run => !run.IsCovered);
        Assert.Equal(3, uncovered.Sum(run => run.Length));
        Assert.All(chain.Faces, face => Assert.False(face.Covers(0xE000)));
    }

    /// <summary>
    ///     Proves that white space stays on the primary face, so that the width of a space never depends on the
    ///     neighbor, and that a text the primary face covers is one run of that face.
    /// </summary>
    [Fact]
    public void Fonts_Fallback_Whitespace_StaysOnThePrimaryFace()
    {
        // Arrange
        var chain = StandardChain();
        var primary = LiberationFonts.SansRegular;

        // Act: a text whose symbols sit between spaces
        var text = "go \u2713 now \u26A0 stop";
        var runs = GlyphFallback.SplitRuns(primary, text, chain);

        // Assert: every space belongs to a run of the primary face
        var position = 0;
        foreach (var run in runs)
        {
            var piece = text.Substring(run.Start, run.Length);
            Assert.Equal(position, run.Start);
            position += run.Length;
            if (!ReferenceEquals(run.Face, primary) && !run.Face.Equals(primary))
            {
                Assert.DoesNotContain(' ', piece);
            }
        }

        Assert.Equal(text.Length, position);

        // Assert: text that the primary face covers is a single run of it
        var plain = GlyphFallback.SplitRuns(primary, "Plain text, no symbols.", chain);
        var only = Assert.Single(plain);
        Assert.True(only.IsCovered);
        Assert.Equal(primary, only.Face);
    }

    /// <summary>
    ///     Proves that the resolver maps the common family names and the generic keywords to the Liberation faces
    ///     and never consults the fonts installed on the machine.
    /// </summary>
    [Fact]
    public void Fonts_Resolver_CommonAliasesAndKeywords_ResolveToLiberationFaces()
    {
        // Arrange: the resolver as PrintMark configures it
        var resolver = new FontResolver(StandardChain(), new FontResolverOptions { MapCommonAliasesToBundled = true, UseSystemFonts = false });

        // Act / Assert: names of the system and of the web map to the Liberation family of their design
        var expected = new Dictionary<string, string>
        {
            ["Arial"] = "Liberation Sans",
            ["Segoe UI"] = "Liberation Sans",
            ["sans-serif"] = "Liberation Sans",
            ["Times New Roman"] = "Liberation Serif",
            ["serif"] = "Liberation Serif",
            ["Courier New"] = "Liberation Mono",
            ["monospace"] = "Liberation Mono",
            ["\"Segoe UI\", Arial, sans-serif"] = "Liberation Sans"
        };
        foreach (var (request, family) in expected)
        {
            var resolved = resolver.Resolve(request, false, false, out _);
            Assert.Equal(family, resolved.Family);
            Assert.Equal(FontSource.Bundled, resolved.Source);
        }

        // Assert: weight and slant select the face
        var boldItalic = resolver.Resolve("Arial", true, true, out _);
        Assert.True(boldItalic.Face.IsBold && boldItalic.Face.IsItalic);

        // Assert: a name that no bundled face has falls back to the default face, never to a font of the machine
        var unknown = resolver.Resolve("Calibri, Consolas, No Such Family", false, false, out _);
        Assert.Equal(FontSource.Bundled, unknown.Source);
        Assert.NotEqual(FontSource.System, unknown.Source);
    }

    /// <summary>
    ///     Proves that a face that the caller adds wins over a common alias and over a bundled family of the same
    ///     name, that it is found by its family name only, and that it is never used as a fallback face.
    /// </summary>
    [Fact]
    public void Fonts_Resolver_AdditionalFaces_WinOverAliasesAndAreNeverFallback()
    {
        // Arrange: a face under the family name of a common alias, and one under the name of a bundled family
        var brand = FontsFace.FromBytes(LiberationFonts.MonoRegular.ReadAllBytes(), "Brand.ttf").WithFamily("Arial");
        var named = FontsFace.FromBytes(LiberationFonts.SerifRegular.ReadAllBytes(), "Own.ttf").WithFamily("Liberation Sans");
        var chain = StandardChain();
        var resolver = new FontResolver(chain, new FontResolverOptions
        {
            AdditionalFaces = [brand, named],
            MapCommonAliasesToBundled = true,
            UseSystemFonts = false
        });

        // Act
        var alias = resolver.Resolve("Arial", false, false, out _);
        var bundled = resolver.Resolve("Liberation Sans", false, false, out _);
        var other = resolver.Resolve("Times New Roman", false, false, out _);

        // Assert: the added faces win, and they report where they came from
        Assert.Equal(FontSource.AdditionalFace, alias.Source);
        Assert.Equal(brand, alias.Face);
        Assert.Equal(FontSource.AdditionalFace, bundled.Source);
        Assert.Equal(named, bundled.Face);

        // Assert: other names are unaffected, and the added faces are not in the fallback chain
        Assert.Equal("Liberation Serif", other.Family);
        Assert.Equal(FontSource.Bundled, other.Source);
        Assert.DoesNotContain(brand, chain.Faces);
        var runs = GlyphFallback.SplitRuns(brand, "\u2713", chain);
        Assert.DoesNotContain(runs, run => run.Face.Equals(brand) && !run.Face.Covers(0x2713));
        Assert.All(runs, run => Assert.False(run.Face.Equals(named)));
    }

    /// <summary>
    ///     Proves that a face made from font bytes can be renamed and given another style, that equal faces are equal
    ///     and hash alike so that one dictionary entry serves one face, and that the embedding permission of the font is
    ///     reported.
    /// </summary>
    [Fact]
    public void Fonts_FaceFromBytes_WithFamilyAndStyle_IsEqualByDataFamilyAndStyleAndReportsEmbedding()
    {
        // Arrange: the same font data twice, as a theme slot would read it
        var bytes = LiberationFonts.SansRegular.ReadAllBytes();
        var first = FontsFace.FromBytes(bytes, "brand.ttf").WithFamily("Brand").WithStyle(true, false);
        var second = FontsFace.FromBytes((byte[])bytes.Clone(), "brand.ttf").WithFamily("Brand").WithStyle(true, false);

        // Assert: the family and style are the ones given, the original family is kept
        Assert.Equal("Brand", first.Family);
        Assert.Equal("Liberation Sans", first.OriginalFamily);
        Assert.True(first.IsBold);
        Assert.False(first.IsItalic);

        // Assert: equal by data, family, and style, so a dictionary holds one entry for the face
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        var table = new Dictionary<FontsFace, int> { [first] = 1 };
        table[second] = 2;
        Assert.Single(table);
        Assert.NotEqual(first, first.WithFamily("Other"));
        Assert.NotEqual(first, first.WithStyle(false, true));

        // Assert: the bytes and the embedding permission are those of the font
        Assert.Equal(bytes, first.ReadAllBytes());
        Assert.True(first.IsEmbeddable);

        // Assert: a font whose OS/2 table says that embedding is not permitted (fsType 2) reports it
        var restricted = (byte[])bytes.Clone();
        var tables = BinaryPrimitives.ReadUInt16BigEndian(restricted.AsSpan(4));
        for (var index = 0; index < tables; index++)
        {
            var record = 12 + (index * 16);
            if (System.Text.Encoding.ASCII.GetString(restricted, record, 4) == "OS/2")
            {
                var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(restricted.AsSpan(record + 8));
                BinaryPrimitives.WriteUInt16BigEndian(restricted.AsSpan(offset + 8), 2);
            }
        }

        Assert.False(FontsFace.FromBytes(restricted, "restricted.ttf").IsEmbeddable);
    }

    /// <summary>
    ///     Proves the features of the Fonts package that the opt-in use of installed fonts relies on: a face made from a
    ///     font file reports its file, its family, whether its license flag permits embedding, and what it covers, and the
    ///     catalog of installed fonts (read only when asked for) lists faces with the same members. The catalog is the
    ///     fonts of the machine, so only what every face must report is asserted, never which fonts exist.
    /// </summary>
    [Fact]
    public void Fonts_SystemFonts_FaceFromFileAndInstalledCatalog_ReportFileEmbeddingAndCoverage()
    {
        // Arrange: a font file, as an installed font is
        var folder = Path.Join(Path.GetTempPath(), $"printmark_fonts_{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Join(folder, "installed.ttf");
            File.WriteAllBytes(path, LiberationFonts.SansRegular.ReadAllBytes());

            // Act
            var face = FontsFace.FromFile(path);

            // Assert: the face knows its file, its family, the license flag, and the characters it covers
            Assert.Equal(path, face.FilePath);
            Assert.Equal("installed.ttf", face.FileName);
            Assert.Equal("Liberation Sans", face.Family);
            Assert.Equal(0, face.FaceIndex);
            Assert.True(face.IsEmbeddable);
            Assert.True(face.Covers('A'));
            Assert.False(face.Covers(0x4E2D));
            Assert.False(face.Covers(0xE000));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        // Assert: every installed face (none on a machine without fonts) reports a file, a family, and the answers
        foreach (var installed in SystemFontCatalog.Faces)
        {
            Assert.False(string.IsNullOrEmpty(installed.FilePath), installed.Family);
            Assert.False(string.IsNullOrEmpty(installed.FileName), installed.Family);
            Assert.False(string.IsNullOrEmpty(installed.Family), installed.FileName);
            _ = installed.IsEmbeddable;
            _ = installed.Covers('A');
        }
    }

    /// <summary>
    ///     Proves that every face loads in PdfKit from the stream and face index of the Fonts package as a font that
    ///     can be embedded and subset, and that the coverage that the face reports agrees with the glyph mapping of
    ///     PdfKit for a sample of characters.
    /// </summary>
    [Fact]
    public void Fonts_Faces_LoadInPdfKitAndCoverageAgreesWithTheGlyphMapping()
    {
        // Arrange: a sample that some faces cover and others do not
        int[] sample = [0x41, 0x7A, 0xE9, 0x20AC, 0x3A9, 0x416, 0x2013, 0x2192, 0x2211, 0x2713, 0x26A0, 0x274C, 0x1F600, 0xE000];

        foreach (var face in Collections.SelectMany(collection => collection.Faces))
        {
            // Act: load the face in PdfKit
            var font = LoadInPdfKit(face);

            // Assert: a real font that documents may subset
            var name = $"{face.Family} {face.SubfamilyName}";
            Assert.True(font.GlyphCount > 100, name);
            Assert.True(font.IsSubsettable, name);

            // Assert: the two answers about coverage agree
            foreach (var codePoint in sample)
            {
                Assert.True(face.Covers(codePoint) == HasGlyph(font, codePoint), $"{name} U+{codePoint:X4}");
            }
        }
    }

    /// <summary>
    ///     Proves that characters outside a face are reported as unmapped by PdfKit in every Liberation face, and that
    ///     text made only of covered characters can be encoded.
    /// </summary>
    [Fact]
    public void Fonts_Liberation_UncoveredCharacters_AreReportedUnmappedByPdfKit()
    {
        foreach (var face in LiberationFaces)
        {
            // Arrange
            var font = LoadInPdfKit(face);
            var name = $"{face.Family} {face.SubfamilyName}";

            // Act / Assert: a check mark, an emoji, and a private-use character have no glyph; covered text encodes
            Assert.False(HasGlyph(font, 0x2713), $"{name} check mark");
            Assert.False(HasGlyph(font, 0x1F600), $"{name} emoji");
            Assert.False(HasGlyph(font, 0xE000), $"{name} private use");
            Assert.False(font.CanEncode("\U0001F600"), $"{name} emoji text");
            Assert.True(font.CanEncode("Caf\u00E9 \u2014 \u201C" + "quoted" + "\u201D"), $"{name} covered text");
        }
    }

    /// <summary>
    ///     Proves that text widths of every Liberation face are positive and scale linearly with the font size, that
    ///     bold text is wider than regular text, that every Mono face gives every character the same width, and that
    ///     the same measurement gives the same width after the face is loaded again.
    /// </summary>
    [Fact]
    public void Fonts_Liberation_Metrics_WidthsScaleDifferByStyleAndAreRepeatable()
    {
        // Arrange
        const string sample = "The quick brown fox jumps over the lazy dog";

        foreach (var face in LiberationFaces)
        {
            // Act: measure at two sizes with kerning off, the way layout does
            var font = LoadInPdfKit(face);
            var at10 = font.MeasureWidth(sample, 10, kerning: false);
            var at20 = font.MeasureWidth(sample, 20, kerning: false);

            // Assert: positive, linear in size, and the same after loading the face again
            Assert.True(at10 > 0, $"{face.Family} {face.SubfamilyName}");
            Assert.Equal(at10 * 2, at20, 6);
            Assert.Equal(at10, LoadInPdfKit(face).MeasureWidth(sample, 10, kerning: false));

            // Assert: the fixed-pitch family gives narrow, wide, and mixed characters the same width
            if (face.IsFixedPitch)
            {
                var narrow = font.MeasureWidth("iiiiii", 10, kerning: false);
                Assert.Equal(narrow, font.MeasureWidth("MMMMMM", 10, kerning: false), 6);
                Assert.Equal(narrow, font.MeasureWidth("i.M-W,", 10, kerning: false), 6);
            }
        }

        // Assert: bold is wider than regular and bold italic wider than italic in the proportional families
        static double Width(FontsFace face) => LoadInPdfKit(face).MeasureWidth(sample, 10, kerning: false);
        Assert.True(Width(LiberationFonts.SansBold) > Width(LiberationFonts.SansRegular));
        Assert.True(Width(LiberationFonts.SansBoldItalic) > Width(LiberationFonts.SansItalic));
        Assert.True(Width(LiberationFonts.SerifBold) > Width(LiberationFonts.SerifRegular));
        Assert.True(Width(LiberationFonts.SerifBoldItalic) > Width(LiberationFonts.SerifItalic));
    }

    /// <summary>
    ///     Proves that each Liberation face is embedded in a saved PDF document as a subset (a font program with a tagged
    ///     name of the face, far smaller than the font file), and that a document that uses all twelve faces embeds
    ///     twelve different subsets.
    /// </summary>
    [Fact]
    public void Fonts_Liberation_Embed_EachFaceIsSavedAsSubsetOfTheFace()
    {
        foreach (var face in LiberationFaces)
        {
            // Arrange: a document that shows a line in this face only
            using var document = PdfDocument.Create();
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            content.BeginText().SetFont(LoadInPdfKit(face), 12).MoveText(72, 700).ShowText("Subset \u2022 Caf\u00E9").EndText();
            content.Finish();

            // Act: save the document
            var bytes = document.ToArray();
            var raw = System.Text.Encoding.Latin1.GetString(bytes);

            // Assert: one embedded font program, named after the face with a subset tag, and much smaller than the file
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{PostScriptName(face)}\\b", raw);
            Assert.Equal(1, CountOccurrences(raw, "/FontFile2"));
            Assert.True(bytes.Length < face.Length / 2, $"{face.Family} {face.SubfamilyName} is not a subset");
        }

        // Arrange: a one-page document that shows a line in each of the twelve faces
        using var all = PdfDocument.Create();
        var page = all.AddPage(PdfPageSize.Letter).BeginContent();
        var y = 740.0;
        foreach (var face in LiberationFaces)
        {
            page.BeginText().SetFont(LoadInPdfKit(face), 12).MoveText(72, y).ShowText($"{face.Family} {face.SubfamilyName}").EndText();
            y -= 20;
        }

        page.Finish();

        // Act: save the document
        var saved = System.Text.Encoding.Latin1.GetString(all.ToArray());

        // Assert: twelve font programs and a differently named subset for every face
        Assert.Equal(12, CountOccurrences(saved, "/FontFile2"));
        foreach (var face in LiberationFaces)
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{PostScriptName(face)}\\b", saved);
        }
    }

    /// <summary>
    ///     Proves that text drawn with every Liberation face, and with the fallback faces for a symbol, a mathematical
    ///     symbol, and an emoji, can be extracted again from the saved PDF document, so that the glyph mapping survives
    ///     embedding.
    /// </summary>
    [Fact]
    public void Fonts_Embed_AllFaces_TextIsExtractableFromSavedDocument()
    {
        // Arrange: a one-page document that shows a line in each of the twelve faces and one in each fallback face
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var expected = new List<string>();
        var y = 760.0;
        foreach (var face in LiberationFaces)
        {
            var line = $"{face.Family} {face.SubfamilyName} \u2022 Caf\u00E9 \u0416\u03A9";
            expected.Add(line);
            content.BeginText().SetFont(LoadInPdfKit(face), 12).MoveText(72, y).ShowText(line).EndText();
            y -= 20;
        }

        foreach (var (face, symbol) in new[]
        {
            (NotoSansFonts.Regular, "\u1EBF"),
            (NotoSansFonts.BoldItalic, "\u00E9"),
            (MontserratFonts.ExtraBold, "\u00E9"),
            (MontserratFonts.Light, "\u00E9"),
            (MontserratFonts.BoldItalic, "\u00E9"),
            (NotoMathFonts.Math, "\u2211"),
            (NotoSymbolsFonts.Symbols2, "\u2713"),
            (NotoEmojiFonts.Regular, "\U0001F600")
        })
        {
            var line = $"{face.Family} {symbol}";
            Assert.True(face.Covers(char.ConvertToUtf32(symbol, 0)), line);
            expected.Add(line);
            content.BeginText().SetFont(LoadInPdfKit(face), 12).MoveText(72, y).ShowText(line).EndText();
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
    ///     Proves that a document that uses all six Montserrat faces embeds six different subsets of them (each far
    ///     smaller than its font file), and that the text of each is extractable again.
    /// </summary>
    [Fact]
    public void Fonts_Montserrat_Embed_EachFaceIsSavedAsSubsetOfTheFace()
    {
        // Arrange: a one-page document that shows a line in each of the six faces
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var y = 740.0;
        foreach (var face in MontserratFaces)
        {
            content.BeginText().SetFont(LoadInPdfKit(face), 12).MoveText(72, y).ShowText($"{face.SubfamilyName} Caf\u00E9").EndText();
            y -= 20;
        }

        content.Finish();

        // Act: save the document and read it back
        var bytes = document.ToArray();
        var raw = System.Text.Encoding.Latin1.GetString(bytes);
        using var reopened = PdfDocument.Open(bytes);
        var text = PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken).Text;

        // Assert: six font programs, all subsets of Montserrat faces, and every line extractable
        Assert.Equal(6, CountOccurrences(raw, "/FontFile2"));
        var names = System.Text.RegularExpressions.Regex.Matches(raw, "/BaseFont\\s*/[A-Z]{6}\\+(Montserrat[A-Za-z-]*)").Select(match => match.Groups[1].Value).Distinct().Order().ToArray();
        Assert.Equal(["Montserrat-Bold", "Montserrat-BoldItalic", "Montserrat-ExtraBold", "Montserrat-Italic", "Montserrat-Light", "Montserrat-Regular"], names);
        Assert.True(bytes.Length < MontserratFaces.Sum(face => face.Length) / 2);
        foreach (var face in MontserratFaces)
        {
            Assert.Contains($"{face.SubfamilyName} Caf\u00E9", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the Fonts package is deterministic: the same inputs give the same runs and the same resolutions,
    ///     whichever chain or resolver instance is asked and however often.
    /// </summary>
    [Fact]
    public void Fonts_SameInputs_GiveSameRunsAndSameResolutions()
    {
        // Arrange: two independent chains and resolvers over the same collections
        var text = "Release \u2713 done \u274C failed \u26A0 check \u2192 next \u2211 \U0001F600 \uE000 end";
        var options = new FontResolverOptions { MapCommonAliasesToBundled = true, UseSystemFonts = false };
        var firstResolver = new FontResolver(StandardChain(), options);
        var secondResolver = new FontResolver(StandardChain(), options);

        // Act
        var first = firstResolver.Resolve("\"Segoe UI\", Arial, sans-serif", false, true, out _);
        var second = secondResolver.Resolve("\"Segoe UI\", Arial, sans-serif", false, true, out _);
        var firstRuns = GlyphFallback.SplitRuns(first.Face, text, StandardChain());
        var secondRuns = GlyphFallback.SplitRuns(second.Face, text, StandardChain());
        var again = GlyphFallback.SplitRuns(first.Face, text, StandardChain());

        // Assert: the same face, and the same runs in the same order with the same faces
        Assert.Equal(first.Face, second.Face);
        Assert.Equal(first.Family, second.Family);
        Assert.Equal(firstRuns.Count, secondRuns.Count);
        Assert.Equal(firstRuns.Count, again.Count);
        for (var index = 0; index < firstRuns.Count; index++)
        {
            Assert.Equal(firstRuns[index].Face, secondRuns[index].Face);
            Assert.Equal(firstRuns[index].Start, secondRuns[index].Start);
            Assert.Equal(firstRuns[index].Length, secondRuns[index].Length);
            Assert.Equal(firstRuns[index].IsCovered, secondRuns[index].IsCovered);
            Assert.Equal(firstRuns[index].Face, again[index].Face);
        }
    }
}
