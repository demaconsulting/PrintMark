using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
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
    ///     Proves that a page of the layout becomes a page of the file with the same size, with its text drawn at the
    ///     position the layout gave (converted to the PDF coordinate system) and the file free of accessibility findings.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition()
    {
        // Arrange: one paragraph line with its top at 100 points from the top of the page
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var line = Line(paragraph, 100, 0, Run("Hello world"));

        // Act
        using var pdf = Render(Layout([line]), out _);

        // Assert: page size, text, and the baseline 112 points from the top (680 from the bottom)
        Assert.Equal(1, pdf.PageCount);
        Assert.Equal(612, pdf.Document.Pages[0].MediaBox.Width, 0.001);
        Assert.Equal(792, pdf.Document.Pages[0].MediaBox.Height, 0.001);
        Assert.Equal("Hello world", pdf.Lines(0).Single().Text);
        var letter = pdf.Letters(0)[0];
        Assert.Equal(72, letter.Bounds.Left, 0.5);
        Assert.Equal(792 - 112, letter.Bounds.Bottom + (Sans.Descent(11)), 0.5);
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
    ///     Proves that the metadata reaches the information dictionary, the XMP packet, and the language entry, that user
    ///     text is escaped for XML (and characters XML cannot hold are dropped), and that only the given date is written.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp()
    {
        // Arrange
        var settings = new RenderSettings(
            "A & B <C>",
            "Author \u0001 \"Quoted\" \uD83D\uDE00",
            "Scope & aims",
            ["k1", "k<2>"],
            "en-GB",
            new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2)));

        // Act
        using var pdf = Render(Layout([[]]), out _, settings);

        // Assert: information dictionary
        var info = pdf.Document.Info;
        Assert.Equal("A & B <C>", info.Title);
        Assert.Equal("DemaConsulting.PrintMark", info.Producer);
        Assert.Equal("Scope & aims", info.Subject);
        Assert.Equal("k1, k<2>", info.Keywords);
        Assert.Equal(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2)), info.CreationDate);
        Assert.Equal(info.CreationDate, info.ModificationDate);

        // Assert: XMP parses and agrees, the control character is dropped and the emoji kept
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.True(xmp.IsWellFormed);
        Assert.Equal("A & B <C>", xmp.Title);
        Assert.Equal(["Author  \"Quoted\" \uD83D\uDE00"], xmp.Creators);
        Assert.Equal("Scope & aims", xmp.Description);
        Assert.Equal("k1, k<2>", xmp.Keywords);
        Assert.Equal(["en-GB"], xmp.Languages);
        Assert.Equal("DemaConsulting.PrintMark", xmp.CreatorTool);
        Assert.NotNull(xmp.CreateDate);
        Assert.Equal(1, xmp.PdfUaPart);
        Assert.Equal("en-GB", pdf.Document.Language);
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
        Assert.Null(xmp.CreateDate);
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
        // Arrange: a content line that has no node
        var line = Line(null, 100, 0, Run("orphan"));

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => PdfRenderer.Render(Layout([line]), Settings()));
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
        double StartOf(PdfReadback pdf, int index) => pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).ElementAt(index).Bounds.Left;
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
            new PlacedFill(new Box(72, 200, 468, 40), new Rgb(240, 240, 240)),
            new PlacedRule(new Box(72, 300, 468, 0.75), new Rgb(200, 200, 200))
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
        Assert.Contains("BDC", pdf.Operators(0));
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
            new PlacedFill(new Box(72, 100, 468, 14), gray),
            new PlacedFill(new Box(72, 114, 468, 14), gray),
            new PlacedFill(new Box(72, 128, 468, 14), gray),
            new PlacedFill(new Box(72, 142, 468, 14), new Rgb(10, 10, 10)),
            new PlacedFill(new Box(72, 160, 468, 14), gray)
        ];

        // Act
        using var pdf = Render(Layout([items]), out _);

        // Assert
        var rectangles = pdf.Rectangles(0);
        Assert.Equal(3, rectangles.Count);
        Assert.Contains(rectangles, r => Math.Abs(r.Top - 100) < 0.001 && Math.Abs(r.Height - 42) < 0.001);
        Assert.Contains(rectangles, r => Math.Abs(r.Top - 142) < 0.001 && Math.Abs(r.Height - 14) < 0.001);
        Assert.Contains(rectangles, r => Math.Abs(r.Top - 160) < 0.001 && Math.Abs(r.Height - 14) < 0.001);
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
        using var pdf = Render(Layout(items), out _, Settings() with { CompressStreams = false });

        // Assert: all three lines are on the page, only the body is in the structure, the others are pagination artifacts
        var texts = pdf.Lines(0).Select(l => l.Text).ToList();
        Assert.Equal(3, texts.Count);
        Assert.Contains("Running header", texts);
        Assert.Contains("Body", texts);
        Assert.Contains("Page 1 of 1", texts);
        Assert.Equal("Body", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
        Assert.DoesNotContain("Running", pdf.Elements[0].Text, StringComparison.Ordinal);
        Assert.Matches("/Artifact\\s*<<[^>]*/Subtype\\s*/Header", pdf.Raw);
        Assert.Matches("/Artifact\\s*<<[^>]*/Subtype\\s*/Footer", pdf.Raw);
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

        // Assert: the structure is paragraph with a link inside; the paragraph text stays whole
        Assert.Equal("See the site now", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
        Assert.Equal("the site", Assert.Single(pdf.Elements, e => e.Type == "Link").Text);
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

        // Assert
        Assert.Equal(2, pdf.Links(0).Count);
        var link2 = pdf.Links(0)[1];
        Assert.Equal(72, link2.Rectangle.Left, 0.01);
        Assert.Equal(792 - second.Bounds.Bottom, link2.Rectangle.Bottom, 0.01);
        var element = Assert.Single(pdf.Elements, e => e.Type == "Link");
        Assert.Equal("the link text", element.Text);
        Assert.Equal("go to the link text ends", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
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
    ///     Proves that the same layout rendered twice gives identical bytes, and that the stream compression setting
    ///     changes the bytes but not the content.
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

        // Assert
        Assert.Equal(first.Bytes, second.Bytes);
        Assert.NotEqual(first.Bytes, uncompressed.Bytes);
        using var pdf = PdfReadback.Open(uncompressed.Bytes);
        Assert.Equal("Deterministic", pdf.Lines(0).Single().Text);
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
}
