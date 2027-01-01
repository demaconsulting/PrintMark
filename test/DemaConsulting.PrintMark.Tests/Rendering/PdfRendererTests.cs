using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Rendering.RenderingTestSupport;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Unit tests for the PdfRenderer unit: how a laid-out page becomes a tagged PDF page, with each kind of placed
///     item, the metadata, and the document-level behavior, using hand-built layouts.
/// </summary>
public class PdfRendererTests
{
    /// <summary>
    ///     Creates a layout from pages of items (the support helper of the same name cannot be used directly because
    ///     the test namespace of the layout tests has the same name).
    /// </summary>
    /// <param name="pages">The items of each page.</param>
    /// <returns>The layout.</returns>
    private static PageLayout Layout(params PlacedItem[][] pages) => RenderingTestSupport.Layout(pages);

    /// <summary>
    ///     The replacement character: a valid character that XML allows and that a user may have written on purpose.
    /// </summary>
    private const char Replacement = (char)65533;

    /// <summary>
    ///     A character that is not a valid XML character although it is a valid UTF-16 code unit.
    /// </summary>
    private const char NonCharacter = (char)65534;

    /// <summary>
    ///     Asserts that a rectangle is drawn as layout decoration: inside an artifact sequence of the type layout, so
    ///     that it is not part of the document structure.
    /// </summary>
    /// <param name="rectangle">The rectangle read back from the page content.</param>
    private static void AssertIsLayoutArtifact(MarkedRectangle rectangle)
    {
        Assert.Equal("Artifact", rectangle.Tag);
        Assert.Equal("Layout", rectangle.ArtifactType);
    }

    /// <summary>
    ///     Proves that a page of the layout becomes a page of the file with the same size, with its text drawn at the
    ///     position the layout gave (converted to the PDF coordinate system), in the font, size, and color of each run,
    ///     and the file free of accessibility findings.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition()
    {
        // Arrange: one paragraph line with its top at 100 points from the top of the page, made of a plain run and a
        // bold, larger, colored run that starts further right
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var bold = FontLibrary.Default.Resolve("Liberation Sans", true, false);
        var red = new Rgb(200, 10, 20);
        var plain = Run("Hello world");
        var emphasized = new PlacedRun("Bold", bold, 14, red, 200, bold.Measure("Bold", 14), false, false, null, null);
        var line = Line(paragraph, 100, 0, plain, emphasized);

        // Act
        using var pdf = Render(Layout([line]), out _);

        // Assert: page size and text
        Assert.Equal(1, pdf.PageCount);
        Assert.Equal(612, pdf.Document.Pages[0].MediaBox.Width, 0.001);
        Assert.Equal(792, pdf.Document.Pages[0].MediaBox.Height, 0.001);
        Assert.Equal("Hello worldBold", pdf.Lines(0).Single().Text);

        // Assert: each run starts at the layout x and at the baseline (112 points from the top, 680 from the bottom)
        var letters = pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ToList();
        var first = letters[0];
        var second = letters[^4];
        Assert.Equal(72, first.Origin.X, 0.01);
        Assert.Equal(680, first.Origin.Y, 0.01);
        Assert.Equal(11, first.FontSize, 0.001);
        Assert.EndsWith("+LiberationSans", first.FontName, StringComparison.Ordinal);
        Assert.Equal((0x1F, 0x23, 0x28), RenderingReadback.Color(first));
        Assert.Equal("B", second.Text);
        Assert.Equal(200, second.Origin.X, 0.01);
        Assert.Equal(680, second.Origin.Y, 0.01);
        Assert.Equal(14, second.FontSize, 0.001);
        Assert.EndsWith("+LiberationSans-Bold", second.FontName, StringComparison.Ordinal);
        Assert.Equal((200, 10, 20), RenderingReadback.Color(second));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a line of running text ends with a blank space glyph so that text extraction keeps the words of
    ///     consecutive lines apart, and that code does not get one.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LineEnds_RunningTextGetsTrailingSpaceButCodeDoesNot()
    {
        // Arrange: two lines of one paragraph and two lines of one code block
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var code = new StructureNode(StructureKind.CodeBlock, null);
        PlacedItem[] items =
        [
            Line(paragraph, 100, 0, Run("alpha")),
            Line(paragraph, 120, 0, Run("beta")),
            Line(code, 140, 0, Run("x = 1")),
            Line(code, 160, 0, Run("y = 2"))
        ];

        // Act
        using var pdf = Render(Layout(items), out _);

        // Assert
        Assert.Equal("alpha beta x = 1y = 2", pdf.Text(0).Trim());
    }

    /// <summary>
    ///     Proves that every metadata field reaches both the information dictionary and the XMP packet with the value that
    ///     was given, together with the language, the producer, and the PDF/UA identification.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp()
    {
        // Arrange: a value for every field
        var date = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2));
        var settings = new RenderSettings("The Title", "An Author", "The subject", ["one", "two"], "en-GB", date);

        // Act
        using var pdf = Render(Layout([[]]), out _, settings);

        // Assert: information dictionary
        var info = pdf.Document.Info;
        Assert.Equal("The Title", info.Title);
        Assert.Equal("An Author", info.Author);
        Assert.Equal("The subject", info.Subject);
        Assert.Equal("one, two", info.Keywords);
        Assert.Equal(PdfRenderer.Producer, info.Producer);
        Assert.Equal(date, info.CreationDate);
        Assert.Equal(date, info.ModificationDate);

        // Assert: XMP packet, with the same values
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.True(xmp.IsWellFormed);
        Assert.Equal("The Title", xmp.Title);
        Assert.Equal(["An Author"], xmp.Creators);
        Assert.Equal("The subject", xmp.Description);
        Assert.Equal("one, two", xmp.Keywords);
        Assert.Equal(["en-GB"], xmp.Languages);
        Assert.Equal(PdfRenderer.Producer, xmp.Producer);
        Assert.Equal(PdfRenderer.Producer, xmp.CreatorTool);
        Assert.Equal(date, xmp.CreationDate);
        Assert.Equal(date, xmp.ModificationDate);
        Assert.Equal(1, xmp.PdfUaPart);

        // Assert: the document language of the structure
        Assert.Equal("en-GB", pdf.Document.Language);
    }

    /// <summary>
    ///     Proves that a modification date of its own is written to the information dictionary and the XMP packet with its
    ///     offset, that without one the creation date is written as the modification date, and that a modification date
    ///     without a creation date is written alone.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_ModificationDate_IsItsOwnValueDefaultsToCreationAndCanStandAlone()
    {
        // Arrange
        var created = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2));
        var modified = new DateTimeOffset(2026, 3, 9, 10, 11, 12, TimeSpan.FromHours(-7));
        var both = new RenderSettings("T", null, null, [], "en-US", created, ModificationDate: modified);
        var creationOnly = new RenderSettings("T", null, null, [], "en-US", created);
        var modificationOnly = new RenderSettings("T", null, null, [], "en-US", null, ModificationDate: modified);

        // Act
        using var bothPdf = Render(Layout([[]]), out _, both);
        using var creationOnlyPdf = Render(Layout([[]]), out _, creationOnly);
        using var modificationOnlyPdf = Render(Layout([[]]), out _, modificationOnly);

        // Assert: its own value, in both places
        Assert.Equal((created, modified), (bothPdf.Document.Info.CreationDate, bothPdf.Document.Info.ModificationDate));
        Assert.Equal((created, modified), (bothPdf.Document.GetXmpInfo()?.CreationDate, bothPdf.Document.GetXmpInfo()?.ModificationDate));

        // Assert: by default the creation date
        Assert.Equal(created, creationOnlyPdf.Document.Info.ModificationDate);
        Assert.Equal(created, creationOnlyPdf.Document.GetXmpInfo()?.ModificationDate);

        // Assert: alone
        Assert.Null(modificationOnlyPdf.Document.Info.CreationDate);
        Assert.Equal(modified, modificationOnlyPdf.Document.Info.ModificationDate);
        Assert.Null(modificationOnlyPdf.Document.GetXmpInfo()?.CreationDate);
        Assert.Equal(modified, modificationOnlyPdf.Document.GetXmpInfo()?.ModificationDate);
    }

    /// <summary>
    ///     Proves that a document identifier is the permanent part of the file identifier in the trailer, that the changing
    ///     part is derived from the content by the PDF library (another layout gives another one), and that without an
    ///     identifier the permanent part is derived from the content too.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_DocumentId_IsThePermanentPartOfTheFileIdentifier()
    {
        // Arrange
        const string Id = "00112233445566778899AABBCCDDEEFF";
        var with = new RenderSettings("T", null, null, [], "en-US", null, DocumentId: Id);
        var without = new RenderSettings("T", null, null, [], "en-US", null);

        static (string Permanent, string Changing) ReadId(PdfReadback pdf)
        {
            var id = Assert.IsType<DemaConsulting.PdfKit.Objects.PdfArray>(pdf.Document.Trailer[new DemaConsulting.PdfKit.Objects.PdfName("ID")]);
            return (
                Convert.ToHexString(Assert.IsType<DemaConsulting.PdfKit.Objects.PdfString>(id[0]).Bytes.Span),
                Convert.ToHexString(Assert.IsType<DemaConsulting.PdfKit.Objects.PdfString>(id[1]).Bytes.Span));
        }

        // Act
        using var set = Render(Layout([[]]), out _, with);
        using var setOther = Render(Layout([[], []]), out _, with);
        using var derived = Render(Layout([[]]), out _, without);

        // Assert
        Assert.Equal(Id, ReadId(set).Permanent);
        Assert.Equal(Id, ReadId(setOther).Permanent);
        Assert.NotEqual(ReadId(set).Changing, ReadId(setOther).Changing);
        Assert.NotEqual(Id, ReadId(derived).Permanent);
        Assert.Equal(ReadId(set).Changing, ReadId(derived).Changing);
    }

    /// <summary>
    ///     Proves that the producer text is the name of the library followed by its version without build metadata, and
    ///     that the information dictionary and the XMP packet carry exactly the same text (PDF/A requires them to agree).
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Producer_CarriesTheLibraryVersionInInfoAndXmp()
    {
        // Arrange: settings that leave the producer unset, so that the default of the library applies
        var settings = Settings();

        // Act
        using var pdf = Render(Layout([[]]), out _, settings);

        // Assert: the name, a space, and a version that has no build metadata
        var producer = PdfRenderer.Producer;
        Assert.StartsWith("DemaConsulting.PrintMark ", producer, StringComparison.Ordinal);
        Assert.DoesNotContain('+', producer);
        Assert.Equal(producer.Trim(), producer);

        // Assert: the information dictionary and both XMP fields hold the same text
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.Equal(producer, pdf.Document.Info.Producer);
        Assert.Equal(producer, xmp.Producer);
        Assert.Equal(producer, xmp.CreatorTool);
    }

    /// <summary>
    ///     Proves that a producer text in the settings replaces the default in the information dictionary and in the
    ///     XMP packet alike.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_ProducerSetting_ReplacesTheDefaultEverywhere()
    {
        // Arrange: a fixed producer text
        var settings = Settings() with { Producer = "Fixed Producer 9.9" };

        // Act
        using var pdf = Render(Layout([[]]), out _, settings);

        // Assert
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.Equal("Fixed Producer 9.9", pdf.Document.Info.Producer);
        Assert.Equal("Fixed Producer 9.9", xmp.Producer);
        Assert.Equal("Fixed Producer 9.9", xmp.CreatorTool);
    }

    /// <summary>
    ///     Proves that the producer text is built from a version by dropping the build metadata after the plus sign, and
    ///     that the name alone is used when there is no version.
    /// </summary>
    /// <param name="version">The informational version.</param>
    /// <param name="expected">The expected producer text.</param>
    [Theory]
    [InlineData("0.1.0", "DemaConsulting.PrintMark 0.1.0")]
    [InlineData("0.1.0+abc123", "DemaConsulting.PrintMark 0.1.0")]
    [InlineData("0.1.0-rc.1+abc123", "DemaConsulting.PrintMark 0.1.0-rc.1")]
    [InlineData("0.0.0-run.42+0123456789abcdef0123456789abcdef01234567", "DemaConsulting.PrintMark 0.0.0-run.42")]
    [InlineData(" 1.2.3 ", "DemaConsulting.PrintMark 1.2.3")]
    [InlineData("+abc123", "DemaConsulting.PrintMark")]
    [InlineData("", "DemaConsulting.PrintMark")]
    [InlineData("   ", "DemaConsulting.PrintMark")]
    [InlineData(null, "DemaConsulting.PrintMark")]
    public void PdfRenderer_FormatProducer_Version_StripsBuildMetadataAndFallsBackToTheName(string? version, string expected)
    {
        // Arrange / Act: format the producer text of the version
        var producer = PdfRenderer.FormatProducer(version);

        // Assert
        Assert.Equal(expected, producer);
    }

    /// <summary>
    ///     Proves that the creation date is written to the information dictionary and to the XMP packet with its offset
    ///     and to the whole second, and that it is the only date in the file.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CreationDate_IsWrittenToTheSecondWithOffset()
    {
        // Arrange: a date with an offset from UTC and a fraction of a second
        var date = new DateTimeOffset(2025, 12, 31, 23, 59, 58, 750, TimeSpan.FromHours(-5));
        var settings = Settings() with { CreationDate = date };

        // Act
        using var pdf = Render(Layout([[]]), out _, settings);

        // Assert: the whole second and the offset are kept in both places; the modification date is the same
        var whole = new DateTimeOffset(2025, 12, 31, 23, 59, 58, TimeSpan.FromHours(-5));
        Assert.Equal(whole, pdf.Document.Info.CreationDate);
        Assert.Equal(whole, pdf.Document.Info.ModificationDate);
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.Equal(whole, xmp.CreationDate);
        Assert.Equal(whole, xmp.ModificationDate);
    }

    /// <summary>
    ///     Proves that user text in the metadata is escaped for XML and never makes the packet invalid: markup characters
    ///     are kept as text, characters that XML cannot hold (control characters, unpaired surrogates) are dropped, and
    ///     valid characters, including the replacement character U+FFFD and characters outside the basic plane, are kept.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Metadata_EscapesUserTextAndKeepsValidCharacters()
    {
        // Arrange: markup, quotes, a control character, an unpaired high and low surrogate, U+FFFE (not allowed in XML),
        // a genuine U+FFFD, and an emoji (a valid surrogate pair)
        var settings = new RenderSettings(
            "A & B <C> \"q\" 'a'",
            $"Au\u0001th\uD800or {Replacement} \uD83D\uDE00 \uDC00!{NonCharacter}",
            "</dc:description><x/> &amp;",
            ["k1", "k<2>&"],
            "en-GB",
            null);

        // Act
        using var pdf = Render(Layout([[]]), out _, settings);

        // Assert: the packet is well-formed and holds the text as written, minus the characters XML cannot hold
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.True(xmp.IsWellFormed);
        Assert.Equal("A & B <C> \"q\" 'a'", xmp.Title);
        Assert.Equal([$"Author {Replacement} \uD83D\uDE00 !"], xmp.Creators);
        Assert.Equal("</dc:description><x/> &amp;", xmp.Description);
        Assert.Equal("k1, k<2>&", xmp.Keywords);

        // Assert: the information dictionary holds the text unchanged for the fields that carry no XML
        Assert.Equal("A & B <C> \"q\" 'a'", pdf.Document.Info.Title);
        Assert.Equal("</dc:description><x/> &amp;", pdf.Document.Info.Subject);
        Assert.Equal("k1, k<2>&", pdf.Document.Info.Keywords);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that optional metadata is left out when it is not given: no author, subject, keywords, or dates.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_NoOptionalMetadata_WritesNoDatesAndNoOptionalFields()
    {
        // Act
        using var pdf = Render(Layout([[]]), out _);

        // Assert
        var info = pdf.Document.Info;
        Assert.Null(info.Author);
        Assert.Null(info.Subject);
        Assert.Null(info.Keywords);
        Assert.Null(info.CreationDate);
        Assert.Null(info.ModificationDate);
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.Empty(xmp.Creators);
        Assert.Null(xmp.Description);
        Assert.Null(xmp.Keywords);
        Assert.Null(xmp.CreationDate);
        Assert.DoesNotContain("/CreationDate", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that invalid arguments are rejected: null layout or settings, and an empty title or language.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_InvalidArguments_Throw()
    {
        // Arrange
        var layout = Layout([[]]);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PdfRenderer.Render(null!, Settings()));
        Assert.Throws<ArgumentNullException>(() => PdfRenderer.Render(layout, null!));
        Assert.Throws<ArgumentException>(() => PdfRenderer.Render(layout, Settings(string.Empty)));
        Assert.Throws<ArgumentException>(() => PdfRenderer.Render(layout, Settings("  ")));
        Assert.Throws<ArgumentException>(() => PdfRenderer.Render(layout, Settings() with { Language = string.Empty }));
    }

    /// <summary>
    ///     Proves that a content line without a structure element is a contract violation that is reported rather than
    ///     drawn untagged.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_ContentWithoutStructure_ThrowsInvalidOperationException()
    {
        // Arrange: a content line that has text but no node
        var line = Line(null, 100, 0, Run("orphan"));

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => PdfRenderer.Render(Layout([line]), Settings()));
    }

    /// <summary>
    ///     Proves that a content line that has no runs and no structure element is refused as well, so that the
    ///     defect of the layout is not hidden because the line would draw nothing.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_EmptyContentLineWithoutStructure_ThrowsInvalidOperationException()
    {
        // Arrange: a content line with no runs and no node, after a valid line on the first page and alone on a second
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var valid = Line(paragraph, 100, 0, Run("valid"));
        var empty = new PlacedText(new Area(72, 120, 0, 16), 132, [], 0, ItemRole.Content, null);

        // Act / Assert: refused wherever it is
        Assert.Throws<InvalidOperationException>(() => PdfRenderer.Render(Layout([valid, empty]), Settings()));
        Assert.Throws<InvalidOperationException>(() => PdfRenderer.Render(Layout([valid], [empty]), Settings()));
    }

    /// <summary>
    ///     Proves that a content line without runs but with a structure element is accepted and draws nothing, so that
    ///     the refusal above is about the missing element and not about the missing text.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_EmptyContentLineWithStructure_IsAcceptedAndDrawsNothing()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var empty = new PlacedText(new Area(72, 120, 0, 16), 132, [], 0, ItemRole.Content, paragraph);

        // Act
        using var pdf = Render(Layout([empty]), out _);

        // Assert
        Assert.Equal(1, pdf.PageCount);
        Assert.Empty(pdf.Letters(0));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every glyph of a run with letter spacing stands the spacing further from the start of the run than
    ///     it would without the spacing, once per glyph before it, and that the line starts where the run does and ends
    ///     the spacing of its glyphs further away; a negative spacing draws the glyphs closer together.
    /// </summary>
    /// <param name="spacing">The letter spacing of the run in points.</param>
    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.5)]
    public void PdfRenderer_Render_LetterSpacing_PlacesEveryGlyphBySpacingAndMovesLineEnd(double spacing)
    {
        // Arrange: one run with and without the spacing, laid out at the same place
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var plainRun = Run("spaced text");
        var spacedRun = plainRun with { Width = plainRun.Width + (11 * spacing), LetterSpacing = spacing };

        // Act
        using var pdf = Render(Layout([Line(paragraph, 100, 0, spacedRun)]), out _);
        using var reference = Render(Layout([Line(paragraph, 100, 0, plainRun)]), out _);

        // Assert: glyph i is i times the spacing further from the start of the run than without the spacing (the eleven
        // characters and the blank that ends a line of running text)
        var letters = pdf.Letters(0);
        var baseline = reference.Letters(0);
        Assert.Equal(12, baseline.Count);
        Assert.Equal(baseline.Count, letters.Count);
        for (var i = 0; i < letters.Count; i++)
        {
            Assert.Equal(baseline[i].Bounds.Left + (i * spacing), letters[i].Bounds.Left, 0.05);
        }

        // Assert: the line starts at the run, ends the spacing of its ten gaps away, and keeps its vertical bounds
        var line = Assert.Single(pdf.Lines(0));
        var referenceLine = Assert.Single(reference.Lines(0));
        Assert.Equal(referenceLine.Left, line.Left, 0.05);
        Assert.Equal(referenceLine.Right + (10 * spacing), line.Right, 0.1);
        Assert.Equal(referenceLine.Top, line.Top, 0.05);
        Assert.Equal(referenceLine.Bottom, line.Bottom, 0.05);
        Assert.Equal(Math.Sign(spacing), Math.Sign(line.Right - referenceLine.Right));
    }

    /// <summary>
    ///     Proves that the spacing of one run does not reach the runs around it: the plain runs before and after a spaced
    ///     run on the same line, and the next line, are drawn exactly where they are drawn without any spacing.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LetterSpacing_DoesNotSpaceTheRunsAroundIt()
    {
        // Arrange: three runs on a line, the middle one spaced, and a plain line below; the reference has no spacing
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var before = Run("before ");
        var middle = Run("spaced", before.X + before.Width);
        var spacedMiddle = middle with { Width = middle.Width + (6 * 2), LetterSpacing = 2 };
        var after = Run(" after", spacedMiddle.X + spacedMiddle.Width);
        var below = Line(paragraph, 130, 0, Run("next line"));

        // Act
        using var pdf = Render(Layout([Line(paragraph, 100, 0, before, spacedMiddle, after), below]), out _);
        using var reference = Render(Layout([Line(paragraph, 100, 0, before, middle, after), below]), out _);

        // Assert: the letters of the runs before and after, and of the next line, are where they are without spacing
        var letters = pdf.Letters(0);
        var baseline = reference.Letters(0);
        Assert.Equal(baseline.Count, letters.Count);
        for (var i = 0; i < letters.Count; i++)
        {
            var inMiddle = i >= 7 && i < 13;
            if (inMiddle)
            {
                Assert.Equal(baseline[i].Bounds.Left + ((i - 7) * 2), letters[i].Bounds.Left, 0.05);
            }
            else
            {
                Assert.Equal(baseline[i].Bounds.Left, letters[i].Bounds.Left, 0.01);
                Assert.Equal(baseline[i].Bounds.Top, letters[i].Bounds.Top, 0.01);
            }
        }

        // Assert: as a supplement, the spacing is set to the value and back to zero once, and never left set
        var spacing = pdf.Document.Pages[0].GetContentOperations().Where(operation => operation.Operator == "Tc").ToList();
        Assert.Equal([2.0, 0.0], spacing.Select(operation => ((DemaConsulting.PdfKit.Objects.PdfNumber)Assert.Single(operation.Operands)).ToDouble()));
    }

    /// <summary>
    ///     Proves that the text a reader extracts from a spaced run is the text as written, for a wide and a negative
    ///     spacing, and that the file passes the accessibility checker.
    /// </summary>
    /// <param name="spacing">The letter spacing of the run in points.</param>
    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.5)]
    public void PdfRenderer_Render_LetterSpacing_ExtractedTextIsUnchanged(double spacing)
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var plainRun = Run("spaced text");
        var spacedRun = plainRun with { Width = plainRun.Width + (11 * spacing), LetterSpacing = spacing };

        // Act
        using var pdf = Render(Layout([Line(paragraph, 100, 0, spacedRun), Line(paragraph, 130, 0, Run("next line"))]), out _);

        // Assert
        Assert.Equal(["spaced text", "next line"], pdf.Lines(0).Select(line => line.Text));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a run without letter spacing is drawn exactly as before the feature existed: a spacing of zero gives
    ///     the same file as no spacing and no spacing state is written.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_ZeroLetterSpacing_FileEqualsFileWithoutSpacing()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var plainRun = Run("one two three");

        // Act
        using var plain = Render(Layout([Line(paragraph, 100, 0, plainRun)]), out _);
        using var explicitZero = Render(Layout([Line(paragraph, 100, 0, plainRun with { LetterSpacing = 0 })]), out _);

        // Assert: the bytes are those of a run that never heard of the spacing
        Assert.Equal(plain.Bytes, explicitZero.Bytes);
        Assert.DoesNotContain("Tc", plain.Operators(0));
    }

    /// <summary>
    ///     Proves that a raised run sets the text rise for that run only and puts it back, that a lowered run uses a
    ///     negative rise, that the rise moves the glyphs and not the text of the line, and that a run without a rise writes
    ///     no rise operator and gives the file of a run that never heard of it.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Rise_IsSetForTheRunAndPutBack()
    {
        // Arrange: a line of three runs where the middle one is raised, one where it is lowered, and the plain reference
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var before = Run("before ");
        var middle = Run("2", before.X + before.Width);
        var after = Run(" after", middle.X + middle.Width);

        // Act
        using var raised = Render(Layout([Line(paragraph, 100, 0, before, middle with { Rise = 4 }, after)]), out _);
        using var lowered = Render(Layout([Line(paragraph, 100, 0, before, middle with { Rise = -2 }, after)]), out _);
        using var plain = Render(Layout([Line(paragraph, 100, 0, before, middle, after)]), out _);
        using var explicitZero = Render(Layout([Line(paragraph, 100, 0, before, middle with { Rise = 0 }, after)]), out _);

        // Assert: the rise is set to the value and back to zero once, the glyph of the run is higher or lower, and the
        // text is the same
        static List<double> Rises(PdfReadback pdf) => pdf.Document.Pages[0].GetContentOperations()
            .Where(operation => operation.Operator == "Ts")
            .Select(operation => ((DemaConsulting.PdfKit.Objects.PdfNumber)Assert.Single(operation.Operands)).ToDouble())
            .ToList();
        Assert.Equal([4.0, 0.0], Rises(raised));
        Assert.Equal([-2.0, 0.0], Rises(lowered));
        Assert.Contains("before 2 after", raised.FoldedText(0), StringComparison.Ordinal);
        var plainGlyph = plain.Letters(0).Single(l => l.Text == "2");
        Assert.Equal(plainGlyph.Bounds.Bottom + 4, raised.Letters(0).Single(l => l.Text == "2").Bounds.Bottom, 0.05);
        Assert.Equal(plainGlyph.Bounds.Bottom - 2, lowered.Letters(0).Single(l => l.Text == "2").Bounds.Bottom, 0.05);
        Assert.Equal(plain.Bytes, explicitZero.Bytes);
        Assert.DoesNotContain("Ts", plain.Operators(0));
        Assert.Empty(raised.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a justified spaced line still fills the line: the words after each space are the extra space
    ///     further right than in the same line unjustified, on top of the spacing, and the line ends the extra space of
    ///     all its spaces further right.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_JustifiedSpacedLine_ExtraSpaceAddsToTheSpacing()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var plainRun = Run("one two three");
        var spacedRun = plainRun with { Width = plainRun.Width + (13 * 1), LetterSpacing = 1 };

        // Act
        using var justified = Render(Layout([Line(paragraph, 100, 6, spacedRun)]), out _);
        using var unjustified = Render(Layout([Line(paragraph, 100, 0, spacedRun)]), out _);

        // Assert: the second and third word start 6 and 12 points further right when justified, whatever the spacing
        static double StartOf(PdfReadback pdf, int index) => pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ElementAt(index).Bounds.Left;
        Assert.Equal(StartOf(unjustified, 3) + 6, StartOf(justified, 3), 0.01);
        Assert.Equal(StartOf(unjustified, 6) + 12, StartOf(justified, 6), 0.01);
        Assert.Equal(unjustified.Lines(0).Single().Right + 12, justified.Lines(0).Single().Right, 0.1);
        Assert.Equal("one two three", justified.Lines(0).Single().Text);
    }

    /// <summary>
    ///     Proves that a justified line is drawn with an adjustment at each space: the words after a space move right by
    ///     the extra space, the line text is unchanged, and the first word stays where it was.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_JustifiedLine_WidensEachSpaceByExtraSpace()
    {
        // Arrange: the same line without and with 6 points of extra space for each of its two spaces
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var plainLine = Line(paragraph, 100, 0, Run("one two three"));
        var justifiedLine = Line(paragraph, 100, 6, Run("one two three"));

        // Act
        using var plain = Render(Layout([plainLine]), out _);
        using var justified = Render(Layout([justifiedLine]), out _);

        // Assert: letters 'o', 't', 't' start the words; later words are shifted by 6 and 12 points
        Assert.Equal("one two three", justified.Lines(0).Single().Text);
        static double StartOf(PdfReadback pdf, int index) => pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ElementAt(index).Bounds.Left;
        Assert.Equal(StartOf(plain, 0), StartOf(justified, 0), 0.01);
        Assert.Equal(StartOf(plain, 3) + 6, StartOf(justified, 3), 0.01);
        Assert.Equal(StartOf(plain, 6) + 12, StartOf(justified, 6), 0.01);
        Assert.Contains("TJ", justified.Operators(0));
        Assert.Empty(justified.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that fills and rules are drawn as rectangles at the layout position, converted to the PDF coordinate
    ///     system, as artifacts that the accessibility checker accepts without tags.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FillAndRule_AreDrawnAsArtifactRectangles()
    {
        // Arrange
        PlacedItem[] items =
        [
            new PlacedFill(new Area(72, 200, 468, 40), new Rgb(240, 240, 240)),
            new PlacedRule(new Area(72, 300, 468, 0.75), new Rgb(200, 200, 200))
        ];

        // Act
        using var pdf = Render(Layout(items), out _);

        // Assert: two rectangles at the given distances from the top, and nothing for the checker
        var rectangles = pdf.Rectangles(0);
        Assert.Equal(2, rectangles.Count);
        Assert.Equal((72, 200, 468, 40), rectangles[0]);
        Assert.Equal(72, rectangles[1].Left, 0.001);
        Assert.Equal(300, rectangles[1].Top, 0.001);
        Assert.Equal(0.75, rectangles[1].Height, 0.001);
        Assert.All(RenderingReadback.Rectangles(pdf, 0), AssertIsLayoutArtifact);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that underline, strike-through, and a background panel of a run are drawn as rectangles in the color of
    ///     the text (or the panel color) at the places the font metrics give, without changing the text.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_RunDecorations_AreDrawnAroundTheText()
    {
        // Arrange: a run with all three decorations
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var run = Run("decorated", underline: true, strike: true, background: new Rgb(250, 250, 200));
        var line = Line(paragraph, 100, 0, run);

        // Act
        using var pdf = Render(Layout([line]), out _);

        // Assert: the panel covers the line box, the underline lies below the baseline, the strike line above it
        var rectangles = pdf.Rectangles(0);
        Assert.Equal(3, rectangles.Count);
        var panel = rectangles[0];
        Assert.Equal((72, 100, run.Width, 16), (panel.Left, panel.Top, panel.Width, panel.Height));
        var baseline = 112.0;
        var underline = rectangles[1];
        var strike = rectangles[2];
        Assert.True(underline.Top > baseline - 1);
        Assert.True(strike.Top < baseline - 1);
        Assert.Equal(run.Width, underline.Width, 0.001);
        Assert.Equal(run.Width, strike.Width, 0.001);
        Assert.Equal("decorated", pdf.Lines(0).Single().Text);
        Assert.All(RenderingReadback.Rectangles(pdf, 0), AssertIsLayoutArtifact);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that fills that touch each other and have the same left edge, width, and color are drawn as one
    ///     rectangle (so that no seam shows between the lines of a panel), and that fills that differ in color, in
    ///     position, or by a gap stay apart.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_ContiguousFills_AreDrawnAsOneRectangle()
    {
        // Arrange: three rows of one panel, a row of another color directly below, and a row after a gap
        var gray = new Rgb(240, 240, 240);
        PlacedItem[] items =
        [
            new PlacedFill(new Area(72, 100, 468, 14), gray),
            new PlacedFill(new Area(72, 114, 468, 14), gray),
            new PlacedFill(new Area(72, 128, 468, 14), gray),
            new PlacedFill(new Area(72, 142, 468, 14), new Rgb(10, 10, 10)),
            new PlacedFill(new Area(72, 160, 468, 14), gray)
        ];

        // Act
        using var pdf = Render(Layout([items]), out _);

        // Assert
        var rectangles = pdf.Rectangles(0);
        Assert.Equal(3, rectangles.Count);
        Assert.Contains(rectangles, r => Math.Abs(r.Top - 100) < 0.001 && Math.Abs(r.Height - 42) < 0.001);
        Assert.Contains(rectangles, r => Math.Abs(r.Top - 142) < 0.001 && Math.Abs(r.Height - 14) < 0.001);
        Assert.Contains(rectangles, r => Math.Abs(r.Top - 160) < 0.001 && Math.Abs(r.Height - 14) < 0.001);
        Assert.All(RenderingReadback.Rectangles(pdf, 0), AssertIsLayoutArtifact);
    }

    /// <summary>
    ///     Proves that header and footer text is drawn as page decoration: it is on the page but not in the structure.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_HeaderAndFooter_AreArtifactsOutsideTheStructure()
    {
        // Arrange: one paragraph and a header and footer line
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        PlacedItem[] items =
        [
            Line(paragraph, 100, 0, Run("Body")),
            Text(ItemRole.Header, null, 36, 0, Run("Running header")),
            Text(ItemRole.Footer, null, 740, 0, Run("Page 1 of 1"))
        ];

        // Act
        using var pdf = Render(Layout(items), out _);

        // Assert: all three lines are on the page, only the body is in the structure, the others are pagination artifacts
        var texts = pdf.Lines(0).Select(l => l.Text).ToList();
        Assert.Equal(3, texts.Count);
        Assert.Contains("Running header", texts);
        Assert.Contains("Body", texts);
        Assert.Contains("Page 1 of 1", texts);
        Assert.Equal("Body", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
        Assert.DoesNotContain("Running", pdf.Elements[0].Text, StringComparison.Ordinal);

        // Assert: the header and footer glyphs are pagination artifacts with their own subtype, the body is not
        var artifacts = pdf.Letters(0).Where(RenderingReadback.IsArtifact).ToList();
        Assert.All(artifacts, l => Assert.Equal("Pagination", RenderingReadback.ArtifactType(l)));
        Assert.Equal("Running header", string.Concat(artifacts.Where(l => RenderingReadback.ArtifactSubtype(l) == "Header").Select(l => l.Text)).Trim());
        Assert.Equal("Page 1 of 1", string.Concat(artifacts.Where(l => RenderingReadback.ArtifactSubtype(l) == "Footer").Select(l => l.Text)).Trim());
        Assert.Equal(artifacts.Count, artifacts.Count(l => RenderingReadback.ArtifactSubtype(l) is "Header" or "Footer"));
        Assert.All(pdf.Letters(0).Where(l => !RenderingReadback.IsArtifact(l)), l => Assert.NotNull(l.MarkedContent));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link is tagged as a link element inside its paragraph, with a clickable area at the layout
    ///     position, a description, and the target address, and that the text before and after it belongs to the
    ///     paragraph.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Link_HasAnnotationInsideLinkElement()
    {
        // Arrange: "See the site now" with the middle part linked
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, uri: "https://example.com/a b");
        var before = Run("See ");
        var linked = Run("the site", before.X + before.Width, link, underline: true);
        var after = Run(" now", linked.X + linked.Width);
        var line = Line(paragraph, 100, 0, before, linked, after);
        var area = Area(line, link, linked, linked);

        // Act
        using var pdf = Render(Layout([line, area]), out var rendered);

        // Assert: one annotation with the target (spaces escaped), a description, and the area of the linked text
        var annotation = Assert.Single(pdf.Links(0));
        Assert.Equal("URI", annotation.Action?.Type?.Value);
        Assert.Equal("the site", annotation.Contents);
        Assert.Contains("/URI (https://example.com/a%20b)", pdf.Raw, StringComparison.Ordinal);
        Assert.Equal(linked.X, annotation.Rectangle.Left, 0.01);
        Assert.Equal(linked.X + linked.Width, annotation.Rectangle.Right, 0.01);
        Assert.Equal(792 - area.Bounds.Bottom, annotation.Rectangle.Bottom, 0.01);
        Assert.Equal(792 - area.Bounds.Y, annotation.Rectangle.Top, 0.01);

        // Assert: the structure is paragraph with a link inside; the paragraph text stays whole
        Assert.Equal("See the site now", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
        Assert.Equal("the site", Assert.Single(pdf.Elements, e => e.Type == "Link").Text);

        // Assert: the annotation is part of the link element, and of no other element
        var structure = RenderingReadback.Structure(pdf);
        var linkElement = Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "Link");
        Assert.Equal("P", RenderingReadback.TypeOf(linkElement.Parent!));
        Assert.Equal(1, linkElement.Content.Count(c => c.Kind == PdfLogicalContentKind.Annotation));
        Assert.Equal(1, structure.Sum(e => e.Content.Count(c => c.Kind == PdfLogicalContentKind.Annotation)));
        Assert.Empty(rendered.Diagnostics);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link that wraps over two lines is one link element with a clickable area on each line, and
    ///     that a missing area in the layout is derived from the text.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_WrappedLink_IsOneElementWithAnAreaPerLine()
    {
        // Arrange: a link that ends the first line and starts the second; the second line has no area in the layout
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, uri: "https://example.com/");
        var first = Line(paragraph, 100, 0, Run("go to", 72, null), Run(" the", 72 + Sans.Measure("go to", 11), link));
        var second = Line(paragraph, 116, 0, Run("link text", 72, link), Run(" ends", 72 + Sans.Measure("link text", 11)));

        // Act
        using var pdf = Render(Layout([first, Area(first, link, first.Runs[1], first.Runs[1]), second]), out _);

        // Assert: two areas with the same address, each described by the text of its own line; the second area is derived
        // from the text because the layout gave none
        var annotations = pdf.Links(0);
        Assert.Equal(2, annotations.Count);
        Assert.All(annotations, a => Assert.Equal("https://example.com/", ((PdfUriAction)a.Action!).Uri));
        Assert.Equal(["the", "link text"], annotations.Select(a => a.Contents));
        var link2 = annotations[1];
        Assert.Equal(72, link2.Rectangle.Left, 0.01);
        Assert.Equal(72 + Sans.Measure("link text", 11), link2.Rectangle.Right, 0.01);
        Assert.Equal(792 - second.Bounds.Bottom, link2.Rectangle.Bottom, 0.01);
        Assert.Equal(792 - second.Bounds.Y, link2.Rectangle.Top, 0.01);
        var link1 = annotations[0];
        Assert.Equal(first.Runs[1].X, link1.Rectangle.Left, 0.01);
        Assert.Equal(792 - first.Bounds.Bottom, link1.Rectangle.Bottom, 0.01);

        // Assert: one link element holds both annotations, and the paragraph text is whole
        var element = Assert.Single(pdf.Elements, e => e.Type == "Link");
        Assert.Equal("the link text", element.Text);
        Assert.Equal("go to the link text ends", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
        var linkElement = Assert.Single(RenderingReadback.Structure(pdf), e => RenderingReadback.TypeOf(e) == "Link");
        Assert.Equal(2, linkElement.Content.Count(c => c.Kind == PdfLogicalContentKind.Annotation));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link target that cannot be written as an address is reported with a warning, and that the link
    ///     text is still drawn.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_UnwritableLinkTarget_ReportsWarningAndKeepsText()
    {
        // Arrange: a link without a usable address, and one without any address
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var bad = new StructureNode(StructureKind.Link, paragraph, uri: "not an absolute address");
        var none = new StructureNode(StructureKind.Link, paragraph);
        var a = Run("bad", 72, bad);
        var b = Run("none", 72 + a.Width + 10, none);
        var line = Line(paragraph, 100, 0, a, b);

        // Act
        using var pdf = Render(Layout([line]), out var rendered);

        // Assert
        Assert.Equal(2, rendered.Diagnostics.Count);
        Assert.All(rendered.Diagnostics, d =>
        {
            Assert.Equal("PM0010", d.Code);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
        });
        Assert.Contains("not an absolute address", rendered.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Empty(pdf.Links(0));
        var text = pdf.Lines(0).Single().Text;
        Assert.StartsWith("bad", text, StringComparison.Ordinal);
        Assert.EndsWith("none", text, StringComparison.Ordinal);
        Assert.Equal(["bad", "none"], pdf.Elements.Where(e => e.Type == "Link").Select(e => e.Text));
    }

    /// <summary>
    ///     Proves that elements that run over a page break stay one element: a paragraph with a line on each of two pages
    ///     is a single paragraph element whose content is on both pages.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_ParagraphOverPageBreak_IsOneElementOnTwoPages()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var page1 = Line(paragraph, 700, 0, Run("first page part"));
        var page2 = Line(paragraph, 80, 0, Run("second page part"));

        // Act
        using var pdf = Render(Layout([page1], [page2]), out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        var element = Assert.Single(pdf.Elements, e => e.Type == "P");
        Assert.Equal("first page part second page part", element.Text);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that on one runtime the same layout rendered twice gives identical bytes, and that the stream compression
    ///     setting changes the bytes but not the content.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_SameLayout_GivesIdenticalBytes()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var layout = Layout([Line(paragraph, 100, 0, Run("Deterministic"))]);

        // Act
        var first = PdfRenderer.Render(layout, Settings());
        var second = PdfRenderer.Render(layout, Settings());
        var uncompressed = PdfRenderer.Render(layout, Settings() with { CompressStreams = false });

        // Assert: the same settings give the same bytes; the setting changes the bytes but not what the file says
        Assert.Equal(first.Bytes, second.Bytes);
        Assert.NotEqual(first.Bytes, uncompressed.Bytes);
        using var compressedPdf = PdfReadback.Open(first.Bytes);
        using var plainPdf = PdfReadback.Open(uncompressed.Bytes);
        Assert.Equal("Deterministic", plainPdf.Lines(0).Single().Text);
        Assert.Equal(compressedPdf.AllText, plainPdf.AllText);
    }

    /// <summary>
    ///     Proves that a layout with no items still gives a valid page, and that the font of a run is embedded as a subset.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_EmptyPageAndEmbeddedFont_AreValid()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);

        // Act
        using var empty = Render(Layout([[]]), out _);
        using var withText = Render(Layout([Line(paragraph, 100, 0, Run("subset"))]), out _);

        // Assert
        Assert.Equal(1, empty.PageCount);
        Assert.Empty(empty.AccessibilityIssues);
        Assert.All(withText.Letters(0), letter =>
        {
            Assert.NotNull(letter.Font.Program);
            Assert.Matches("^[A-Z]{6}\\+LiberationSans", letter.FontName);
        });
    }

    /// <summary>
    ///     Proves that each face of the layout is embedded once as a subset with a glyph for every character that is drawn
    ///     with it, and that the subset holds only the glyphs that are used: a font program for a few characters is far
    ///     smaller than one for the whole printable range.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_EmbeddedFonts_AreSubsetsWithGlyphsForEveryDrawnCharacter()
    {
        // Arrange: a few characters in the regular face and in the bold face, and a second document with all printable ASCII
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var bold = FontLibrary.Default.Resolve("Liberation Sans", true, false);
        var regular = Run("Hi hi");
        var strong = new PlacedRun("Hi", bold, 11, Ink, 200, bold.Measure("Hi", 11), false, false, null, null);
        var allAscii = string.Concat(Enumerable.Range(33, 94).Select(c => (char)c));

        // Act
        using var small = Render(Layout([Line(paragraph, 100, 0, regular, strong)]), out _);
        using var large = Render(Layout([Line(paragraph, 100, 0, Run(allAscii))]), out _);

        // Assert: two embedded TrueType subsets, one per face, each named with a subset tag
        var letters = small.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ToList();
        var fonts = letters.GroupBy(l => l.FontName).ToList();
        Assert.Equal(2, fonts.Count);
        Assert.Single(fonts, f => f.Key.EndsWith("+LiberationSans", StringComparison.Ordinal));
        Assert.Single(fonts, f => f.Key.EndsWith("+LiberationSans-Bold", StringComparison.Ordinal));
        Assert.All(fonts, f => Assert.Equal(PdfFontProgramKind.TrueType, f.First().Font.Program?.Kind));

        // Assert: every drawn character has a glyph of its own that maps back to the character: three different
        // characters in the regular face (H, i, h) and two in the bold face (H, i)
        Assert.Equal(["H", "i", "h", "i", "H", "i"], letters.Select(l => l.Text));
        Assert.All(letters, l =>
        {
            Assert.True(l.HasUnicode);
            Assert.False(l.IsPrivateUse);
            Assert.True(l.GlyphId > 0);
        });
        var regularLetters = letters.Where(l => l.FontName.EndsWith("+LiberationSans", StringComparison.Ordinal)).ToList();
        var boldLetters = letters.Where(l => l.FontName.EndsWith("+LiberationSans-Bold", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, regularLetters.Select(l => l.GlyphId).Distinct().Count());
        Assert.Equal(2, boldLetters.Select(l => l.GlyphId).Distinct().Count());

        // Assert: only the glyphs that are used are embedded: the program grows with the glyphs and stays small
        static int ProgramSize(PdfReadback pdf) =>
            pdf.Letters(0).First(l => l.FontName.EndsWith("+LiberationSans", StringComparison.Ordinal)).Font.Program!.GetData(pdf.Document).Length;
        var smallSize = ProgramSize(small);
        var largeSize = ProgramSize(large);
        Assert.InRange(smallSize, 1, 20_000);
        Assert.True(largeSize > 2 * smallSize);
    }

    /// <summary>
    ///     Proves that a page of another size than the setup gets its own page size, and that the page labels of the layout
    ///     are written as ranges in the style and with the prefix and start number that the layout gives.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_PageGeometryAndLabels_AreWrittenFromTheLayout()
    {
        // Arrange
        Page[] pages =
        [
            new Page(1, []) { Geometry = new PageGeometry(792, 612) },
            new Page(2, []),
            new Page(3, [])
        ];
        var layout = new PageLayout(Setup, pages, [])
        {
            Labels = [new PageLabelRange(0, PageNumberStyle.LowerRoman, null, 1), new PageLabelRange(2, PageNumberStyle.Arabic, "A-", 5)]
        };

        // Act
        using var pdf = Render(layout, out _);

        // Assert
        Assert.Equal((792.0, 612.0), (pdf.Document.Pages[0].MediaBox.Width, pdf.Document.Pages[0].MediaBox.Height));
        Assert.Equal((612.0, 792.0), (pdf.Document.Pages[1].MediaBox.Width, pdf.Document.Pages[1].MediaBox.Height));
        Assert.Equal(["i", "ii", "A-5"], Enumerable.Range(0, 3).Select(i => pdf.Document.GetPageLabel(i)).ToArray());
    }

    /// <summary>
    ///     Proves that a PDF/A conformance level identifies the file next to the PDF/UA identification, that the files to
    ///     embed are attached with their name, media type, relationship, and the fixed date, and that the file passes the
    ///     checkers.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_PdfALevelAndAttachments_IdentifyTheFileAndEmbedTheFiles()
    {
        // Arrange
        var date = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var source = System.Text.Encoding.UTF8.GetBytes("# Source\n");
        var settings = Settings() with
        {
            PdfA = PdfAConformance.A3u,
            CreationDate = date,
            CompressStreams = false,
            Attachments = [new AttachmentFile("docs/a.md", source, "text/markdown", "The source", PdfAssociatedFileRelationship.Source)],
            AttachmentDate = date
        };
        var line = Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Text"));

        // Act
        using var pdf = Render(Layout([line]), out var rendered, settings);
        using var plain = Render(Layout([line]), out _);

        // Assert
        var claim = pdf.Document.GetXmpInfo()?.PdfA;
        Assert.Equal((3, "U"), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        var file = Assert.Single(pdf.Document.EmbeddedFiles);
        Assert.Equal(("docs/a.md", "text/markdown", "Source"), (file.Name, file.MediaType, file.Relationship?.ToString()));
        Assert.Equal((date, date), (file.CreationDate, file.ModificationDate));
        Assert.True(file.VerifyCheckSum());
        Assert.Equal(source, file.GetBytes().ToArray());
        Assert.Null(plain.Document.GetXmpInfo()?.PdfA);
        Assert.Empty(plain.Document.EmbeddedFiles);
        Assert.Empty(rendered.Diagnostics);
    }

    /// <summary>
    ///     Proves that an empty signature field is added on the page at the rectangle of the layout and becomes a form
    ///     element of its table cell, and that a field name that is used twice is reported and left out.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_SignatureFields_AreFormElementsOfTheirCellAndDuplicatesAreReported()
    {
        // Arrange
        var table = new StructureNode(StructureKind.Table, null);
        var row = new StructureNode(StructureKind.TableRow, table);
        var first = new StructureNode(StructureKind.TableCell, row);
        var second = new StructureNode(StructureKind.TableCell, row);
        var layout = Layout([
            new PlacedSignatureField(new Area(100, 200, 150, 30), "Sig-1", first),
            new PlacedSignatureField(new Area(300, 200, 150, 30), "Sig-1", second)
        ]);

        // Act
        using var pdf = Render(layout, out var rendered);

        // Assert
        var widget = Assert.Single(pdf.Document.Pages[0].GetAnnotations(), annotation => annotation.Subtype?.Value == "Widget");
        Assert.Equal(100, widget.Rectangle.Left, 0.01);
        Assert.Equal(792 - 230, widget.Rectangle.Bottom, 0.01);
        var warning = Assert.Single(rendered.Diagnostics);
        Assert.Equal(DiagnosticCodes.SignatoryProblem, warning.Code);
        Assert.Contains("Sig-1", warning.Message, StringComparison.Ordinal);
        Assert.Contains(RenderingReadback.Structure(pdf), element => RenderingReadback.TypeOf(element) == "Form");
    }

    /// <summary>
    ///     Proves that layer decoration is drawn as artifacts: a shape as a layout rectangle, and a watermark as text with
    ///     the watermark subtype, so that neither is part of the structure.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LayerDecoration_IsDrawnAsArtifacts()
    {
        // Arrange
        var shape = new PlacedShape(new Area(0, 0, 612, 50), false, 0.5, 0, new Rgb(0x10, 0x20, 0x30), new Rgb(255, 0, 0), 2, 6);
        var watermarkLine = new PlacedText(new Area(100, 300, 300, 60), 350, [Run("DRAFT", 100)], 0, ItemRole.Decoration, null);
        var block = new PlacedTextBlock(new Area(100, 300, 300, 60), true, 0.2, 45, [watermarkLine], true);
        var layout = Layout([shape, Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Body")), block]);

        // Act
        using var pdf = Render(layout, out _);

        // Assert
        Assert.All(RenderingReadback.Rectangles(pdf, 0).Where(r => r.Width > 600), AssertIsLayoutArtifact);
        var watermark = pdf.Letters(0).Where(l => RenderingReadback.ArtifactSubtype(l) == "Watermark").ToList();
        Assert.Equal(5, watermark.Count);
        Assert.All(watermark, l => Assert.Equal("Pagination", RenderingReadback.ArtifactType(l)));
        Assert.DoesNotContain(RenderingReadback.Structure(pdf), element => RenderingReadback.FoldedText(element).Contains("DRAFT", StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the picture of a figure is drawn inside its figure element with the alternative text, that a picture
    ///     without an element is drawn as an artifact, and that the file stays accessible.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureImages_AreTaggedWithAlternativeTextOrDrawnAsArtifacts()
    {
        // Arrange
        var figure = new StructureNode(StructureKind.Figure, null, alt: "Build pipeline");
        var image = PdfImage.FromPng(TestImages.Png(40, 20));
        var layout = Layout([new PlacedImage(new Area(72, 100, 200, 100), image, figure), new PlacedImage(new Area(72, 300, 100, 50), image, null)]);

        // Act
        using var pdf = Render(layout, out _);

        // Assert
        var figures = RenderingReadback.Structure(pdf).Where(element => RenderingReadback.TypeOf(element) == "Figure").ToList();
        Assert.Equal("Build pipeline", Assert.Single(figures).AlternateDescription);
        Assert.Equal(2, pdf.Operators(0).Count(op => op == "Do"));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that an empty table cell, which draws nothing, still exists in the structure, so that every row of a
    ///     table has all its cells.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_EmptyTableCell_IsPartOfTheStructure()
    {
        // Arrange
        var table = new StructureNode(StructureKind.Table, null);
        var body = new StructureNode(StructureKind.TableBody, table);
        var row = new StructureNode(StructureKind.TableRow, body);
        var filled = new StructureNode(StructureKind.TableCell, row);
        var empty = new StructureNode(StructureKind.TableCell, row);
        var layout = Layout([Line(filled, 100, 0, Run("Cell")), new PlacedCellAnchor(new Area(200, 100, 100, 16), empty)]);

        // Act
        using var pdf = Render(layout, out _);

        // Assert
        var cells = RenderingReadback.Structure(pdf).Where(element => RenderingReadback.TypeOf(element) == "TD").ToList();
        Assert.Equal(2, cells.Count);
        Assert.Equal(["Cell", string.Empty], cells.Select(RenderingReadback.FoldedText).ToArray());
    }

    /// <summary>
    ///     Builds a layout of two pages whose destinations <c>a</c> (page 1) and <c>b</c> and <c>c</c> (page 2) have a
    ///     known place, for the tests of the outline and of the internal links.
    /// </summary>
    /// <returns>The layout without an outline.</returns>
    private static PageLayout LayoutWithDestinations() => Layout(
        [new PlacedDestination(new Area(72, 100, 100, 16), "a")],
        [new PlacedDestination(new Area(72, 200, 100, 16), "b"), new PlacedDestination(new Area(72, 400, 100, 16), "c")]);

    /// <summary>
    ///     Proves that the outline entries of the layout become the bookmarks of the file, nested by their depth, with
    ///     the open state that the entry asks for, each going to the page of its named destination, and that an entry
    ///     whose destination no page defines is left out.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Outline_NestsByDepthAndLeadsToDestinationPages()
    {
        // Arrange
        var layout = LayoutWithDestinations() with
        {
            Outline =
            [
                new OutlineEntry("Alpha", 1, "a", true),
                new OutlineEntry("Beta", 2, "b"),
                new OutlineEntry("Lost", 2, "nowhere"),
                new OutlineEntry("Gamma", 1, "c")
            ]
        };

        // Act
        using var pdf = Render(layout, out _);

        // Assert
        var items = pdf.Document.Outline.Descendants().ToList();
        Assert.Equal(["Alpha", "Beta", "Gamma"], items.Select(item => item.Title).ToArray());
        Assert.Equal([0, 1, 0], items.Select(item => item.Level).ToArray());
        Assert.Equal([true, false, false], items.Select(item => item.IsOpen).ToArray());
        Assert.Equal([0, 1, 1], items.Select(item => item.PageIndex).ToArray());
        Assert.All(items, item => Assert.True(item.Destination?.IsResolved));
    }

    /// <summary>
    ///     Proves that a layout without outline entries gives a file without an outline, although its pages define destinations.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_NoOutlineEntries_WritesNoOutline()
    {
        // Arrange / Act
        using var pdf = Render(LayoutWithDestinations(), out var rendered);

        // Assert
        Assert.Empty(pdf.Document.Outline);
        Assert.Empty(rendered.Diagnostics);
    }

    /// <summary>
    ///     Proves that a link to a place inside the document is a clickable area that goes to the named destination on
    ///     its page, also when that page is later than the page of the link, and that nothing is reported.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_InternalLink_GoesToNamedDestinationOnLaterPage()
    {
        // Arrange: a link on page 1 to the destination "b" on page 2
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, dest: "b");
        var run = Run("see below", 72, link);
        var line = Line(link, 100, 0, run);
        var layout = Layout(
            [line, Area(line, link, run, run)],
            [new PlacedDestination(new Area(72, 200, 100, 16), "b")]);

        // Act
        using var pdf = Render(layout, out var rendered);

        // Assert: one link, to a resolved destination of that name on the second page, with its description
        var annotation = Assert.Single(pdf.Links(0));
        var destination = Assert.IsType<PdfGoToAction>(annotation.Action).Destination;
        Assert.Equal("b", destination?.Name);
        Assert.True(destination?.IsResolved);
        Assert.Equal(1, destination?.PageIndex);
        Assert.Equal("see below", annotation.Contents);
        Assert.Empty(rendered.Diagnostics);
    }

    /// <summary>
    ///     Proves that a PDF/A level together with an empty signature field is an error with no PDF/A identification in
    ///     the file, because an empty field has no appearance, and that the field is still written.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_PdfAWithSignatureFields_ReportsErrorAndWritesNoPdfAClaim()
    {
        // Arrange
        var table = new StructureNode(StructureKind.Table, null);
        var row = new StructureNode(StructureKind.TableRow, table);
        var cell = new StructureNode(StructureKind.TableCell, row);
        var layout = Layout([new PlacedSignatureField(new Area(100, 200, 150, 30), "Sig-1", cell), new PlacedSignatureField(new Area(300, 200, 150, 30), "Sig-2", cell)]);

        // Act
        using var pdf = Render(layout, out var rendered, Settings() with { PdfA = PdfAConformance.A3u });

        // Assert: exactly one error that names PDF/A and the requirement, no claim, and both fields are in the file
        var error = Assert.Single(rendered.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.SignatoryProblem), (error.Severity, error.Code));
        Assert.Contains("PDF/A", error.Message, StringComparison.Ordinal);
        Assert.Contains("6.3.3", error.Message, StringComparison.Ordinal);
        Assert.Null(pdf.Document.GetXmpInfo()?.PdfA);
        Assert.Equal(2, pdf.Document.Pages[0].GetAnnotations().Count(annotation => annotation.Subtype?.Value == "Widget"));
    }

    /// <summary>
    ///     Proves that empty signature fields without a PDF/A level raise no diagnostic, and that a PDF/A level without
    ///     fields keeps its identification and raises none.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_SignatureFieldsOrPdfAAlone_RaiseNoDiagnostic()
    {
        // Arrange
        var cell = new StructureNode(StructureKind.TableCell, new StructureNode(StructureKind.TableRow, new StructureNode(StructureKind.Table, null)));
        var withField = Layout([new PlacedSignatureField(new Area(100, 200, 150, 30), "Sig-1", cell)]);
        var withoutField = Layout([Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Text"))]);

        // Act
        using var fieldOnly = Render(withField, out var fieldResult);
        using var pdfAOnly = Render(withoutField, out var pdfAResult, Settings() with { PdfA = PdfAConformance.A3b });

        // Assert
        Assert.Empty(fieldResult.Diagnostics);
        Assert.Empty(pdfAResult.Diagnostics);
        Assert.Equal((3, "B"), (pdfAOnly.Document.GetXmpInfo()?.PdfA?.Part ?? 0, pdfAOnly.Document.GetXmpInfo()?.PdfA?.Conformance));
    }

    /// <summary>
    ///     Proves that each PDF/A-3 conformance level is written exactly as asked, next to the PDF/UA identification, and
    ///     that the file passes the PDF/A checker and has no accessibility finding.
    /// </summary>
    [Theory]
    [InlineData(PdfAConformance.A3a, "A")]
    [InlineData(PdfAConformance.A3b, "B")]
    [InlineData(PdfAConformance.A3u, "U")]
    public void PdfRenderer_Render_PdfALevel_IsIdentifiedNextToPdfUa(PdfAConformance level, string letter)
    {
        // Arrange
        var layout = Layout([Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Archive"))]);

        // Act
        using var pdf = Render(layout, out var rendered, Settings() with { PdfA = level });

        // Assert
        var info = pdf.Document.GetXmpInfo();
        Assert.Equal((3, letter), (info?.PdfA?.Part ?? 0, info?.PdfA?.Conformance));
        Assert.Equal(1, info?.PdfUaPart);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(rendered.Diagnostics);
    }

    /// <summary>
    ///     Creates the settings and the layout of the attachment tests: two attachments, one with a description and
    ///     one without, and a fixed attachment date.
    /// </summary>
    /// <param name="date">The fixed attachment date.</param>
    /// <param name="first">The bytes of the first attachment.</param>
    /// <param name="second">The bytes of the second attachment.</param>
    /// <returns>The settings that identify the file as PDF/A-3u and attach both files.</returns>
    private static RenderSettings AttachmentSettings(DateTimeOffset date, byte[] first, byte[] second) => Settings() with
    {
        PdfA = PdfAConformance.A3u,
        AttachmentDate = date,
        Attachments =
        [
            new AttachmentFile("docs/a.md", first, "text/markdown", "The source", PdfAssociatedFileRelationship.Source),
            new AttachmentFile("data/b.yaml", second, "application/yaml", null, PdfAssociatedFileRelationship.Data)
        ]
    };

    /// <summary>
    ///     Proves that every attachment is written under its name with its media type, description, and relationship,
    ///     and that a missing description stays missing.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Attachments_WriteNameMediaTypeDescriptionAndRelationship()
    {
        // Arrange
        var settings = AttachmentSettings(new DateTimeOffset(2026, 11, 30, 12, 30, 15, TimeSpan.Zero), [1], [2]);
        var layout = Layout([Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Text"))]);

        // Act
        using var pdf = Render(layout, out _, settings);

        // Assert
        var files = pdf.Document.EmbeddedFiles.OrderBy(file => file.Name, StringComparer.Ordinal).ToList();
        Assert.Equal(["data/b.yaml", "docs/a.md"], files.Select(file => file.Name).ToArray());
        Assert.Equal(["application/yaml", "text/markdown"], files.Select(file => file.MediaType).ToArray());
        Assert.Equal(["Data", "Source"], files.Select(file => file.Relationship?.ToString()).ToArray());
        Assert.True(string.IsNullOrEmpty(files[0].Description));
        Assert.Equal("The source", files[1].Description);
    }

    /// <summary>
    ///     Proves that the creation date and the modification date of every attachment are the fixed date of the settings.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Attachments_DatesAreTheFixedDateOfTheSettings()
    {
        // Arrange
        var date = new DateTimeOffset(2026, 11, 30, 12, 30, 15, TimeSpan.Zero);
        var layout = Layout([Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Text"))]);

        // Act
        using var pdf = Render(layout, out _, AttachmentSettings(date, [1], [2]));

        // Assert
        Assert.Equal(2, pdf.Document.EmbeddedFiles.Count);
        Assert.All(pdf.Document.EmbeddedFiles, file => Assert.Equal((date, date), (file.CreationDate, file.ModificationDate)));
    }

    /// <summary>
    ///     Proves that every attachment carries a valid checksum and holds exactly the bytes that were given.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Attachments_HaveValidChecksumAndTheGivenBytes()
    {
        // Arrange
        var first = System.Text.Encoding.UTF8.GetBytes("# Source\n");
        var second = System.Text.Encoding.UTF8.GetBytes("key: value\n");
        var layout = Layout([Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Text"))]);

        // Act
        using var pdf = Render(layout, out _, AttachmentSettings(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero), first, second));

        // Assert
        var files = pdf.Document.EmbeddedFiles.OrderBy(file => file.Name, StringComparer.Ordinal).ToList();
        Assert.All(files, file => Assert.True(file.VerifyCheckSum()));
        Assert.Equal(second, files[0].GetBytes().ToArray());
        Assert.Equal(first, files[1].GetBytes().ToArray());
    }

    /// <summary>
    ///     Creates a layout with a rotated, translucent picture behind the body text and a translucent text block in
    ///     front of it, which the layer decoration tests read back.
    /// </summary>
    /// <returns>The layout.</returns>
    private static PageLayout LayerLayout()
    {
        var image = PdfImage.FromPng(TestImages.Png(40, 20));
        var picture = new PlacedPicture(new Area(100, 100, 200, 100), false, 0.5, 30, image, new Area(100, 100, 200, 100));
        var frontLine = new PlacedText(new Area(100, 300, 200, 20), 315, [Run("Front", 100)], 0, ItemRole.Decoration, null);
        var block = new PlacedTextBlock(new Area(100, 300, 200, 20), true, 0.3, 0, [frontLine], false);
        var body = Line(new StructureNode(StructureKind.Paragraph, null), 400, 0, Run("Body"));
        return Layout([body, picture, block]);
    }

    /// <summary>
    ///     Proves that a picture and a text block of a layer are clipped to their box and drawn as artifacts, so that
    ///     they are not part of the structure.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LayerPictureAndTextBlock_AreClippedArtifacts()
    {
        // Arrange / Act
        using var pdf = Render(LayerLayout(), out _);

        // Assert: one clip for each, and the image operator sits inside a marked-content sequence for an artifact
        var operators = pdf.Operators(0);
        Assert.Equal(2, operators.Count(op => op == "W"));
        var imageIndex = operators.ToList().IndexOf("Do");
        Assert.True(imageIndex > 0);
        var beforeImage = operators.Take(imageIndex).ToList();
        Assert.True(beforeImage.LastIndexOf("BDC") > beforeImage.LastIndexOf("EMC"));

        // Assert: the text of the block is an artifact of the layout type, and the file is accessible
        var front = pdf.Letters(0).Where(RenderingReadback.IsArtifact).ToList();
        Assert.Equal("Front", string.Concat(front.Select(letter => letter.Text)));
        Assert.All(front, letter => Assert.Equal("Layout", RenderingReadback.ArtifactType(letter)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the opacity of a layer below 1 sets a graphics state for that layer alone, and that its rotation
    ///     is written as a rotation matrix.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LayerOpacityAndRotation_AreAppliedToTheLayerAlone()
    {
        // Arrange / Act
        using var pdf = Render(LayerLayout(), out _);

        // Assert: one graphics state for each translucent layer, none for the body text
        Assert.Equal(2, pdf.Operators(0).Count(op => op == "gs"));

        // Assert: the rotation of 30 degrees is in the content, as a matrix with cosine and sine
        var matrices = pdf.Document.Pages[0].GetContentOperations().Where(operation => operation.Operator == "cm")
            .Select(operation => operation.Operands.Select(operand => ((DemaConsulting.PdfKit.Objects.PdfNumber)operand).ToDouble()).ToArray())
            .ToList();
        Assert.Contains(matrices, m => Math.Abs(m[0] - Math.Cos(Math.PI / 6)) < 0.001 && Math.Abs(m[1] - Math.Sin(Math.PI / 6)) < 0.001);
    }

    /// <summary>
    ///     Proves that a layer behind the content is drawn before the body text and a layer in front of it after the
    ///     body text.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LayerBehindAndInFront_AreDrawnBeforeAndAfterTheContent()
    {
        // Arrange / Act
        using var pdf = Render(LayerLayout(), out _);

        // Assert: the image of the layer behind comes before the first glyph of the body, the text in front after it
        var operators = pdf.Operators(0).ToList();
        var firstText = operators.FindIndex(op => op is "Tj" or "TJ");
        Assert.True(operators.IndexOf("Do") < firstText);
        var text = string.Concat(pdf.Letters(0).Select(letter => letter.Text));
        Assert.True(text.IndexOf("Body", StringComparison.Ordinal) < text.IndexOf("Front", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a run of a header and a run of a text layer that state a background get their panel, as a layout
    ///     artifact drawn before the text of the line and sized as the run, that a run without a background gets none, and
    ///     that the text is still an artifact and the file passes the accessibility checker.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FurnitureAndLayerRunsWithBackground_DrawTheirPanelsAsArtifactsBeforeTheText()
    {
        // Arrange: a header line of a tinted run and a plain run, and a layer line with one tinted run
        var panel = new Rgb(0xEE, 0xF3, 0xFB);
        var tinted = Run("Tinted", 72, background: panel);
        var plain = Run(" plain", 72 + tinted.Width);
        var header = Text(ItemRole.Header, null, 30, 0, tinted, plain);
        var layerRun = Run("Layer", 100, background: panel);
        var layerLine = new PlacedText(new Area(100, 300, 200, 16), 312, [layerRun], 0, ItemRole.Decoration, null);
        var block = new PlacedTextBlock(new Area(100, 300, 200, 20), false, 1, 0, [layerLine], false);
        var body = Line(new StructureNode(StructureKind.Paragraph, null), 400, 0, Run("Body"));

        // Act
        using var pdf = Render(Layout([header, block, body]), out _);

        // Assert: exactly two panels, each the size of its run and the height of its line, and both layout artifacts
        var panels = RenderingReadback.Rectangles(pdf, 0).Where(rectangle => rectangle.ArtifactType is not null).ToList();
        Assert.Equal(2, panels.Count);
        Assert.All(panels, AssertIsLayoutArtifact);
        Assert.Contains(panels, p => Math.Abs(p.Left - 72) < 0.01 && Math.Abs(p.Width - tinted.Width) < 0.01 && Math.Abs(p.Top - 30) < 0.01 && Math.Abs(p.Height - 16) < 0.01);
        Assert.Contains(panels, p => Math.Abs(p.Left - 100) < 0.01 && Math.Abs(p.Width - layerRun.Width) < 0.01 && Math.Abs(p.Top - 300) < 0.01);

        // Assert: each panel is painted before the text of its line, in the order of the page items
        var operators = pdf.Operators(0).ToList();
        var firstPanel = operators.IndexOf("re");
        var firstText = operators.IndexOf("BT");
        Assert.True(firstPanel >= 0 && firstPanel < firstText);
        Assert.Equal(3, operators.Count(op => op == "re"));

        // Assert: the text of the header and the layer is still decoration, the body is content
        Assert.Equal("LayerTinted plain", string.Concat(pdf.Letters(0).Where(RenderingReadback.IsArtifact).Select(letter => letter.Text)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the rendering result lists the tables whose rows span different numbers of columns with the source file
    ///     and line of each, in the order of the file, and lists nothing when every table has rows that agree.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TablesWithUnequalRows_ReportsTheirSource()
    {
        // Arrange: two tables written wrongly, and a page with no table
        var bad = RenderingTestSupport.UnequalRowTables(("one.md", 2), ("two.md", 40));
        var plain = RenderingTestSupport.Layout([RenderingTestSupport.Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, RenderingTestSupport.Run("Plain"))]);

        // Act
        var flagged = PdfRenderer.Render(bad, RenderingTestSupport.Settings());
        var none = PdfRenderer.Render(plain, RenderingTestSupport.Settings());

        // Assert
        Assert.Equal([new TableLocation("one.md", 2), new TableLocation("two.md", 40)], flagged.InconsistentTables);
        Assert.Empty(none.InconsistentTables);
    }
}
