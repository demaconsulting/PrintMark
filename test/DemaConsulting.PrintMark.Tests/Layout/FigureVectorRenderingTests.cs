using System.Text.RegularExpressions;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for figures that are drawn as vector graphics in the finished PDF file: a Mermaid, a PlantUML, and a Vega-Lite
///     diagram and an SVG file as paths and real text with no image object; the tagging (Figure element with alternative text
///     and bounding box, or an artifact), PDF/UA and PDF/A, repeatable bytes, the same layout as the pixels, every fallback to
///     pixels with its Warning, and the errors that stay errors.
/// </summary>
public class FigureVectorRenderingTests
{
    private const string Flow = "```mermaid {caption=\"Flow\"}\nflowchart LR\n  A[Start] --> B{Check}\n  B -->|yes| C(Done)\n  B -.->|no| D((Retry))\n```\n";

    private const string Sequence = "```plantuml {caption=\"Talk\"}\n@startuml\nAlice -> Bob: Hello\nBob --> Alice: Hi\n@enduml\n```\n";

    private const string Chart = "```vega-lite {caption=\"Sales\"}\n{\"title\":\"Quarterly\",\"data\":{\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    private const string RichSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"40\" rx=\"6\" fill=\"#2060c0\" stroke=\"#000\" stroke-width=\"3\" stroke-dasharray=\"6 3\"/><circle cx=\"150\" cy=\"50\" r=\"30\" fill=\"#ff0000\" fill-opacity=\"0.4\"/><path d=\"M10 90 Q50 60 90 90 T170 90\" fill=\"none\" stroke=\"green\" stroke-width=\"2\"/><path d=\"M120 10 a10 10 0 0 1 20 0\" fill=\"none\" stroke=\"#e8e8e880\"/><text x=\"100\" y=\"20\" text-anchor=\"middle\" font-family=\"Arial\" font-size=\"14\" font-weight=\"bold\">Hello SVG</text></svg>";

    private static IReadOnlyList<PdfLogicalElement> Structure(PdfReadback pdf) => RenderingReadback.Structure(pdf);

    private static List<string> AllOperators(PdfReadback pdf) =>
        [.. Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Operators)];

    private static IEnumerable<Diagnostic> InfoVectorFallbacks(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.Where(d => d.Code == DiagnosticCodes.VectorFallback);

    /// <summary>
    ///     Asserts that a document has paths painted and text shown and no image object, the proof that a figure is vector.
    /// </summary>
    private static void AssertVector(PdfReadback pdf)
    {
        var operators = AllOperators(pdf);
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(pdf));
        Assert.DoesNotContain("Do", operators);
        Assert.Contains("m", operators);
        Assert.Contains("BT", operators);
        Assert.Contains("Tf", operators);
        Assert.Contains(operators, op => op is "Tj" or "TJ");
        Assert.Contains(operators, op => op is "f" or "S" or "B");
    }

    // ----- vector evidence -----

    /// <summary>
    ///     Proves that a Mermaid flowchart is paths and text with no image object, and that its labels are extractable.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_MermaidFlowchart_PathsAndTextNoImage()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        using var pdf = workspace.Pdf(Flow);

        // Assert
        AssertVector(pdf);
        Assert.Contains("c", AllOperators(pdf));
        foreach (var label in new[] { "Start", "Check", "Done", "Retry", "yes", "no" })
        {
            Assert.Contains(label, pdf.FoldedAllText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a PlantUML sequence diagram is paths and text with no image object.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_PlantUmlSequence_PathsAndTextNoImage()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        using var pdf = workspace.Pdf(Sequence);

        // Assert
        AssertVector(pdf);
        foreach (var label in new[] { "Alice", "Bob", "Hello", "Hi" })
        {
            Assert.Contains(label, pdf.FoldedAllText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a Vega-Lite chart is paths and text with no image object.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_VegaLiteBar_PathsAndTextNoImage()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        using var pdf = workspace.Pdf(Chart);

        // Assert
        AssertVector(pdf);
        Assert.Contains("Quarterly", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SVG file with a rounded dashed rectangle, a translucent circle, curves, an arc, and bold text is paths
    ///     and text, with the dash and the opacity written, and the text extractable.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_SvgFile_ShapesDashOpacityAndText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);

        // Act
        using var pdf = workspace.Pdf("![Rich picture](rich.svg)\n");

        // Assert
        AssertVector(pdf);
        var operators = AllOperators(pdf);
        Assert.Contains("d", operators);
        Assert.Contains("gs", operators);
        Assert.Contains("c", operators);
        Assert.Contains("Hello SVG", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a picture in the style of the design views that sysml2tools renders (arrowhead and diamond markers, a
    ///     label with the white background filter) is vector with no fallback note: the markers are clipped shapes, the label
    ///     has its white box before its text, the text is extractable, and the file is accessible.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_DesignView_MarkersAndLabelBackground_NoFallbackNote()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("view.svg", FigureWorkspace.DesignViewSvg);

        // Act
        var bytes = workspace.Compile("# Title\n\n![Design view](view.svg)\n", out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        using var pdf = PdfReadback.Open(bytes);
        AssertVector(pdf);

        // The box of the figure and the two markers are clips
        Assert.True(AllOperators(pdf).Count(op => op == "W") >= 3);
        Assert.Contains("Left node", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("depend", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that fonts of the drawing are embedded (no font without a font file) so the file can be PDF/A.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Text_UsesOnlyEmbeddedFonts()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        using var pdf = workspace.Pdf(Flow);

        // Assert
        Assert.Contains("/FontFile2", pdf.Raw, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"/BaseFont\s*/(Helvetica|Arial|Times|Courier)", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.All(pdf.Lines(0), line => Assert.Contains("Liberation", line.FontName, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the embedded font subset of a document whose only text is the label of a drawing holds exactly the
    ///     glyphs that are drawn (the label, the header, and the footer): every glyph of the drawing is in the subset, and no
    ///     glyph that nothing draws is, so a larger label gives a larger subset that has the extra glyphs.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Text_SubsetHoldsExactlyTheGlyphsOfTheDrawing()
    {
        // Arrange: the same face with a small label and with a large one
        using var small = SvgLabelPdf("ab");
        using var large = SvgLabelPdf("abcdefghijklmnopqrstuvwxyz ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789");

        // Act
        var smallFonts = EmbeddedFontReadback.ByFont(small);
        var largeFonts = EmbeddedFontReadback.ByFont(large);

        // Assert: in each document every font holds exactly what is drawn with it
        foreach (var fonts in new[] { smallFonts, largeFonts })
        {
            Assert.All(fonts.Values, font =>
            {
                Assert.NotEmpty(font.Drawn);
                Assert.Equal(font.Drawn.Order(), font.Embedded.Order());
            });
        }

        // The large label adds glyphs that the small subset does not have, and its program is the larger one
        var smallFont = Assert.Single(smallFonts, font => font.Key.EndsWith("+LiberationSans", StringComparison.Ordinal)).Value;
        var largeFont = Assert.Single(largeFonts, font => font.Key.EndsWith("+LiberationSans", StringComparison.Ordinal)).Value;
        Assert.True(largeFont.Embedded.Count > smallFont.Embedded.Count + 40);
        Assert.Subset(largeFont.Embedded.ToHashSet(), smallFont.Embedded.ToHashSet());
    }

    /// <summary>
    ///     Proves that a document with ordinary text and the label of a drawing in the same face embeds one font program for
    ///     the face, with the union of the glyphs of both (and nothing else), so that the text of the drawing neither opens
    ///     a second subset nor is missing from the first.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Text_MixedWithOrdinaryText_OneSubsetWithTheUnionOfTheGlyphs()
    {
        // Arrange: the paragraph and the label use different letters
        using var workspace = new FigureWorkspace();
        workspace.WriteText("label.svg", SvgWithLabel("Zyx"));

        // Act
        using var pdf = workspace.Pdf("Plain words.\n\n![Label](label.svg)\n");
        var fonts = EmbeddedFontReadback.ByFont(pdf);

        // Assert: one program per face, once in the file
        var regular = Assert.Single(fonts, font => font.Key.EndsWith("LiberationSans", StringComparison.Ordinal));
        Assert.Equal(fonts.Count, System.Text.RegularExpressions.Regex.Matches(pdf.Raw, "/FontFile2", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);

        // The subset holds what the paragraph draws and what the drawing draws, and nothing else
        var figureGlyphs = pdf.Letters(0).Where(letter => letter.MarkedContent?.Tag?.Value == "Figure" && !string.IsNullOrWhiteSpace(letter.Text)).Select(letter => letter.GlyphId ?? -1).ToHashSet();
        var paragraphGlyphs = pdf.Letters(0).Where(letter => letter.MarkedContent?.Tag?.Value == "P" && !string.IsNullOrWhiteSpace(letter.Text)).Select(letter => letter.GlyphId ?? -1).ToHashSet();
        Assert.Equal(3, figureGlyphs.Count);
        Assert.Empty(figureGlyphs.Intersect(paragraphGlyphs));
        Assert.Equal(regular.Value.Drawn.Order(), regular.Value.Embedded.Order());
        Assert.Subset(regular.Value.Embedded.ToHashSet(), figureGlyphs.Union(paragraphGlyphs).ToHashSet());
        Assert.Subset(regular.Value.Drawn.ToHashSet(), figureGlyphs.Union(paragraphGlyphs).ToHashSet());
    }

    /// <summary>
    ///     Proves that the label of a drawing with an emoji, an emoji sequence joined by a zero-width joiner, a check mark,
    ///     and a warning sign is text in the PDF file: each symbol is in the text of the Figure, each face that draws one is
    ///     embedded once with exactly the glyphs that are drawn with it, no joiner is drawn as an empty box, and the file
    ///     is accessible.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Text_EmojiJoinerAndSymbols_OneSubsetPerFaceWithTheDrawnGlyphs()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("label.svg", SvgWithLabel("Go \U0001F389 \U0001F468\u200D\U0001F469 \u2713 \u26A0"));

        // Act
        using var pdf = workspace.Pdf("![Label](label.svg)\n");
        var fonts = EmbeddedFontReadback.ByFont(pdf);
        var figureText = TextOf(pdf.Letters(0).Where(letter => TagOf(letter) == "Figure"));

        // Assert: the symbols are text, the joiner is not drawn, and the faces are the fallback faces of the symbols
        Assert.Contains("\U0001F389", figureText, StringComparison.Ordinal);
        Assert.Contains("\u2713", figureText, StringComparison.Ordinal);
        Assert.Contains("\u26A0", figureText, StringComparison.Ordinal);
        Assert.Contains("Go", figureText, StringComparison.Ordinal);
        Assert.Contains(fonts.Keys, name => name.Contains("NotoEmoji", StringComparison.Ordinal));
        Assert.Contains(fonts.Keys, name => name.Contains("NotoSansSymbols2", StringComparison.Ordinal));
        Assert.Contains(fonts.Keys, name => name.Contains("LiberationSans", StringComparison.Ordinal));

        // Assert: one program per face, each with exactly the glyphs drawn with it
        Assert.Equal(fonts.Count, Regex.Matches(pdf.Raw, "/FontFile2", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.All(fonts.Values, font => Assert.NotEmpty(font.Drawn));

        // Every glyph in a subset is drawn. The emoji face maps the zero-width joiner to an empty glyph (no outline, so it is
        // not in the set of glyphs with an outline), which is the only glyph drawn without being in that set: nothing is
        // drawn as an empty box
        Assert.All(fonts.Values, font => Assert.Subset(font.Drawn.ToHashSet(), font.Embedded.ToHashSet()));
        Assert.All(fonts.Where(font => !font.Key.Contains("NotoEmoji", StringComparison.Ordinal)), font => Assert.Equal(font.Value.Drawn.Order(), font.Value.Embedded.Order()));
        Assert.True(fonts.Where(font => font.Key.Contains("NotoEmoji", StringComparison.Ordinal)).All(font => font.Value.Drawn.Count - font.Value.Embedded.Count <= 1));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    private static string TagOf(PdfLetter letter) => letter.MarkedContent?.Tag?.Value ?? string.Empty;

    private static string TextOf(IEnumerable<PdfLetter> glyphs) => PdfReadback.Fold(string.Concat(glyphs.Select(letter => letter.Text)));

    private static string SvgWithLabel(string label) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"60\" viewBox=\"0 0 400 60\"><text x=\"5\" y=\"30\" font-family=\"Arial\" font-size=\"14\">{label}</text></svg>";

    private static PdfReadback SvgLabelPdf(string label)
    {
        using var workspace = new FigureWorkspace();
        workspace.WriteText("label.svg", SvgWithLabel(label));
        return workspace.Pdf("![Label](label.svg)\n");
    }

    // ----- tagging -----

    /// <summary>
    ///     Proves that a drawing is inside a Figure element with the alternative text and a caption next to it, that the
    ///     figure has a bounding box, and that the file is accessible.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Tagged_FigureWithAltCaptionAndNoFindings()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![Rich picture](rich.svg)\n\n" + Flow + "\nAfter.\n");
        var elements = Structure(pdf);
        var figures = elements.Where(element => RenderingReadback.TypeOf(element) == "Figure").ToList();

        // Assert
        Assert.Equal(2, figures.Count);
        Assert.Equal("Rich picture", figures[0].AlternateDescription);
        Assert.Equal("Flow", figures[1].AlternateDescription);
        Assert.Equal(2, elements.Count(element => RenderingReadback.TypeOf(element) == "Caption"));
        Assert.Matches(new Regex(@"/BBox\s*\[", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
    }

    /// <summary>
    ///     Proves that a drawing with gradients, a clip, and embedded images is inside its Figure element: the shadings, the
    ///     clips, and the images are drawn inside the marked content of the figure (nothing is left untagged), the figure has its
    ///     alternative text, and the file is accessible.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_SvgFeatures_ShadingsClipsAndImagesInsideTheFigure()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("features.svg", PrintMarkCompilerSvgFeatureTests.Features);

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![Features picture](features.svg)\n");
        var figure = Assert.Single(Structure(pdf), element => RenderingReadback.TypeOf(element) == "Figure");
        var operators = pdf.Operators(0);

        // Assert
        Assert.Equal("Features picture", figure.AlternateDescription);
        Assert.Equal(2, operators.Count(@operator => @operator == "sh"));
        Assert.Equal(3, operators.Count(@operator => @operator == "Do"));
        Assert.Contains("W", operators);
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a drawing with gradients (one with a stop opacity, which PdfKit writes with a soft mask) and images (one with
    ///     an alpha channel) is valid PDF/A-3 for every level, with no finding of the checkers for PDF/A and for accessibility.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3u)]
    [InlineData(PdfALevel.A3b)]
    public void PdfRenderer_Render_FigureVector_SvgFeatures_PdfA_NoFindings(PdfALevel level)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("features.svg", PrintMarkCompilerSvgFeatureTests.Features);
        var options = new CompileOptions { CompressStreams = false, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), Title = "Test", PdfA = level };

        // Act
        var result = new PrintMarkCompiler(options).Compile([new MarkdownSource(FigureWorkspace.Source, "# Title\n\n![Features picture](features.svg)\n")], workspace.Scope, "out.pdf");
        using var pdf = PdfReadback.Open(File.ReadAllBytes(workspace.PathOf("out.pdf")));

        // Assert
        Assert.True(result.Success);
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains("/SMask", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a drawing without alternative text and without a caption is decoration: drawn as an artifact with no
    ///     Figure element, with its text not part of the structure.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Decorative_ArtifactNoFigure()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![](rich.svg)\n\nText.\n");

        // Assert
        AssertVector(pdf);
        Assert.DoesNotContain(Structure(pdf), element => RenderingReadback.TypeOf(element) is "Figure" or "Caption");
        Assert.Contains("/Artifact", pdf.Raw, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the association of the drawing text with the structure, glyph by glyph: every glyph of a described drawing
    ///     is in the marked content of its Figure element (and of no other element, and in no artifact), the Figure element
    ///     holds exactly those glyphs as its own text with no element of its own below it, the alternative text is the
    ///     description of the picture and the labels stay extractable text next to it, and no glyph is untagged.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Tagged_EveryDiagramGlyphIsMarkedContentOfItsFigureElement()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);
        string[] labels = ["Hello SVG", "Start", "Check", "Done", "Retry", "yes", "no"];

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![Rich picture](rich.svg)\n\n" + Flow + "\nAfter.\n");
        var elements = Structure(pdf);
        var figures = elements.Where(element => RenderingReadback.TypeOf(element) == "Figure").ToList();
        var letters = Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Letters).ToList();
        var figureText = TextOf(letters.Where(letter => TagOf(letter) == "Figure"));

        // Assert: every glyph is marked content of exactly one structure element or an artifact (the content that the
        // drawing wrote is in Figure sequences), and no glyph is outside the structure
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.All(letters, letter => Assert.Contains(TagOf(letter), new[] { "H1", "Figure", "Caption", "P", "Artifact" }));

        // The labels are drawn by the Figure sequences, and nowhere else
        foreach (var label in labels)
        {
            Assert.Contains(label, figureText, StringComparison.Ordinal);
            Assert.DoesNotContain(label, TextOf(letters.Where(letter => TagOf(letter) != "Figure")), StringComparison.Ordinal);
        }

        // The Figure elements own those glyphs as their text, in order, and have no child element of their own
        Assert.Equal(2, figures.Count);
        Assert.Equal(figureText.Replace(" ", string.Empty, StringComparison.Ordinal), string.Concat(figures.Select(figure => RenderingReadback.FoldedText(figure))).Replace(" ", string.Empty, StringComparison.Ordinal));
        Assert.Equal("Hello SVG", PdfReadback.Fold(figures[0].GetText()));
        Assert.All(figures, figure => Assert.DoesNotContain(elements, element => ReferenceEquals(element.Parent, figure)));

        // The alternative text is the description of the picture, and it does not replace the drawn text
        Assert.Equal("Rich picture", figures[0].AlternateDescription);
        Assert.Equal("Flow", figures[1].AlternateDescription);
        Assert.NotEqual(figures[1].AlternateDescription, PdfReadback.Fold(figures[1].GetText()));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every glyph of a decorative drawing is an artifact of the layout type, in no element of the structure
    ///     (not even in a Figure), so that assistive technology skips it, while the text stays in the file.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Decorative_EveryDiagramGlyphIsALayoutArtifactOutsideTheStructure()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![](rich.svg)\n\nText.\n");
        var letters = pdf.Letters(0);
        var layoutGlyphs = letters.Where(letter => RenderingReadback.ArtifactType(letter) == "Layout").ToList();

        // Assert: the label is drawn, all of it as layout artifact glyphs, and the structure never holds it
        Assert.Equal("Hello SVG", string.Concat(layoutGlyphs.Select(letter => letter.Text)));
        Assert.All(layoutGlyphs, letter => Assert.True(RenderingReadback.IsArtifact(letter)));
        Assert.DoesNotContain(Structure(pdf), element => RenderingReadback.FoldedText(element).Contains("Hello", StringComparison.Ordinal));
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the opacity of a picture as the SVG states it, read from the resources of the finished page: the circle
    ///     with <c>fill-opacity</c> 0.4 has a fill opacity of 0.4 and a stroke opacity of 1, the arc with an eight-digit
    ///     color has the stroke opacity of its alpha channel, and everything else is opaque, so no opacity leaks.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_SvgFile_OpacityValuesAreThoseOfTheSvgAndDoNotLeak()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);

        // Act
        using var pdf = workspace.Pdf("![Rich picture](rich.svg)\n");
        var (paints, texts) = PageContentReadback.Read(pdf.Document.Pages[0], pdf.Document);

        // Assert: the white backing, the rectangle, the circle, the curve, and the arc are painted in this order
        Assert.Equal(5, paints.Count);
        Assert.Equal([1.0, 1.0, 0.4, 1.0, 1.0], paints.Select(paint => paint.FillAlpha));
        Assert.Equal([1.0, 1.0, 1.0, 1.0], paints.Take(4).Select(paint => paint.StrokeAlpha));
        Assert.Equal(128 / 255.0, paints[4].StrokeAlpha, 4);
        Assert.NotEmpty(texts);
        Assert.All(texts, text => Assert.Equal(1.0, text.FillAlpha));
    }

    /// <summary>
    ///     Proves at the level of the renderer that a placed drawing is drawn inside its Figure element with the bounding box
    ///     of its area, that a decorative one is an artifact, and that neither writes an image.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureDrawings_AreTaggedWithAlternativeTextOrDrawnAsArtifacts()
    {
        // Arrange
        var face = FontLibrary.Default.Resolve(BuiltInTheme.SansFamily, false, false);
        var drawing = new VectorDrawing(
            100,
            50,
            [
                new VectorPath([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], [0, 0, 100, 0, 50, 50], new Rgb(10, 20, 30), 1, false, null, 1, 0, VectorCap.Butt, VectorJoin.Miter, 4, [], 0),
                new VectorText("Label", face, 12, 1, 0, 0, 1, 5, 20, new Rgb(0, 0, 0), 1)
            ]);
        var figure = new StructureNode(StructureKind.Figure, null, alt: "A triangle");
        var layout = RenderingTestSupport.Layout([new PlacedImage(new Area(72, 100, 200, 100), null, figure, drawing), new PlacedImage(new Area(72, 300, 100, 50), null, null, drawing)]);

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out _, new RenderSettings("Test", null, null, [], "en-US", null, false));

        // Assert
        var figures = Structure(pdf).Where(element => RenderingReadback.TypeOf(element) == "Figure").ToList();
        Assert.Equal("A triangle", Assert.Single(figures).AlternateDescription);
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(pdf));
        Assert.DoesNotContain("Do", AllOperators(pdf));
        Assert.Matches(new Regex(@"/BBox\s*\[\s*72\s+592\s+272\s+692\s*\]", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Contains("/Artifact", pdf.Raw, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    // ----- PDF/A -----

    /// <summary>
    ///     Proves that a document with each kind of vector figure and translucent colors has no PDF/A finding and no
    ///     accessibility finding at every supported PDF/A-3 level (a, b, and u), carries that identification, and does
    ///     contain translucent drawing (so the check exercises transparency).
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3u, "U")]
    [InlineData(PdfALevel.A3b, "B")]
    public void PdfRenderer_Render_FigureVector_PdfA_NoFindings(PdfALevel level, string conformance)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);
        workspace.WriteText("view.svg", FigureWorkspace.DesignViewSvg);
        var markdown = "# Title\n\n![Rich picture](rich.svg)\n\n![Design view](view.svg)\n\n" + Flow + "\n" + Sequence + "\n" + Chart;
        var options = new CompileOptions { CompressStreams = false, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), Title = "Test", PdfA = level };

        // Act
        var result = new PrintMarkCompiler(options).Compile([new MarkdownSource(FigureWorkspace.Source, markdown)], workspace.Scope, "out.pdf");
        using var pdf = PdfReadback.Open(File.ReadAllBytes(workspace.PathOf("out.pdf")));

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "PM0034" or "PM0011");
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(pdf));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        var info = pdf.Document.GetXmpInfo();
        Assert.Equal((3, conformance), (info?.PdfA?.Part ?? 0, info?.PdfA?.Conformance));
        Assert.Equal(1, info?.PdfUaPart);

        // The document has translucent fills and strokes, so the checker did look at transparency
        var paints = Enumerable.Range(0, pdf.PageCount).SelectMany(page => PageContentReadback.Read(pdf.Document.Pages[page], pdf.Document).Paints).ToList();
        Assert.Contains(paints, paint => paint.FillAlpha < 1);
        Assert.Contains(paints, paint => paint.StrokeAlpha < 1);
    }

    // ----- repeatable bytes -----

    /// <summary>
    ///     Proves that the same document gives the same bytes twice in one folder, and in two different scratch folders (the
    ///     random name of the folder that the export uses is nowhere in the file).
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_SameInput_SameBytesAcrossScratchFolders()
    {
        // Arrange
        var markdown = "# Title\n\n" + Flow + "\n" + Sequence + "\n" + Chart;
        using var first = new FigureWorkspace();
        using var second = new FigureWorkspace();

        // Act
        var a = first.Compile(markdown, out _);
        var b = first.Compile(markdown, out _);
        var c = second.Compile(markdown, out _);

        // Assert
        Assert.Equal(a, b);
        Assert.Equal(a, c);
    }

    // ----- layout -----

    /// <summary>
    ///     A vector renderer that draws every diagram as CanvasNet does but adds an attribute that the translator refuses, so
    ///     that the diagram is drawn as pixels (the pixel drawing is the baseline of the layout); an SVG file stays as it is.
    /// </summary>
    private static ViewerSvg DiagramsAsPixels(Stream content, ContentLocation location, ViewerRenderOptions options)
    {
        var svg = PictureRenderer.Vector(content, location, options);
        return location.Extension == ".svg"
            ? svg
            : svg with { Text = svg.Text.Replace("</svg>", "<defs><pattern id=\"poison\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"1\" height=\"1\" fill=\"url(#poison)\"/></svg>", StringComparison.Ordinal) };
    }

    /// <summary>
    ///     Proves that the figures are placed exactly where their pixel drawing places them, with the same pages, so that
    ///     documents paginate the same whichever way a picture is drawn.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Layout_SameAsThePixelDrawing()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);
        var markdown = "![One](rich.svg)\n\n" + Flow + "\n" + Sequence + "\n" + Chart + "\n![Two](rich.svg){width=50%}\n\n" + Flow;
        var theme = LayoutTestSupport.DefaultTheme();
        PageLayout Lay(ImageLibrary images) => Paginator.Paginate(
            [new PartInput("body", 0, null, false, FigureWorkspace.Parse(markdown).Document)],
            theme,
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Test")),
            false,
            LayoutOptions.Default with { Images = images });

        // Act
        var vector = Lay(workspace.Library);
        var pixels = Lay(new ImageLibrary(workspace.Scope, [], null, DiagramsAsPixels));

        // Assert: placed at the same places, on the same pages (the pixel drawing of the diagrams is the baseline)
        var vectorImages = FigureWorkspace.Images(vector);
        var pixelImages = FigureWorkspace.Images(pixels);
        Assert.Equal(pixelImages.Count, vectorImages.Count);
        Assert.All(vectorImages, placed => Assert.NotNull(placed.Image.Drawing));
        Assert.Contains(pixelImages, placed => placed.Image.Image is not null);
        Assert.Equal(pixelImages.Select(placed => placed.Page), vectorImages.Select(placed => placed.Page));
        for (var i = 0; i < vectorImages.Count; i++)
        {
            // The SVG file is a drawing in both; the diagrams are pixels only in the second layout
            Assert.Equal(pixelImages[i].Image.Bounds.X, vectorImages[i].Image.Bounds.X, 6);
            Assert.Equal(pixelImages[i].Image.Bounds.Y, vectorImages[i].Image.Bounds.Y, 6);
            Assert.Equal(pixelImages[i].Image.Bounds.Width, vectorImages[i].Image.Bounds.Width, 6);
            Assert.Equal(pixelImages[i].Image.Bounds.Height, vectorImages[i].Image.Bounds.Height, 6);
        }

        Assert.Equal(vector.Pages.Count, pixels.Pages.Count);
    }

    // ----- fallbacks -----

    /// <summary>
    ///     Proves that an SVG with a pattern or an attribute that cannot be drawn, an image that is not embedded, or a character outside the bundled fonts is drawn as pixels
    ///     with one Warning PM0038 that has the line, and that the document is otherwise as before.
    /// </summary>
    [Theory]
    [InlineData("<defs><pattern id=\"g\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/>", "pattern")]
    [InlineData("<rect width=\"200\" height=\"100\" fill=\"#ccc\"/><image href=\"missing.png\" width=\"10\" height=\"10\"/>", "image")]
    [InlineData("<rect width=\"200\" height=\"100\" fill=\"#ccc\"/><text x=\"5\" y=\"30\">\u65E5\u672C\u8A9E</text>", "U+65E5")]
    [InlineData("<path d=\"M 10 10 L 100 50\" stroke=\"#000\" marker-end=\"url(#nope)\"/>", "marker 'nope'")]
    public void PdfRenderer_Render_FigureVector_Fallback_SvgFile_PixelsWithWarningPM0038(string body, string expected)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("pic.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">{body}</svg>");

        // Act
        var bytes = workspace.Compile("# Title\n\n![Picture](pic.svg)\n", out var result);

        // Assert
        var note = Assert.Single(InfoVectorFallbacks(result.Diagnostics));
        Assert.Equal(DiagnosticSeverity.Warning, note.Severity);
        Assert.Equal(3, note.Line);
        Assert.Equal(FigureWorkspace.Source, note.Source);
        Assert.Contains(expected, note.Message, StringComparison.Ordinal);
        Assert.Contains("is drawn as pixels, not as vectors", note.Message, StringComparison.Ordinal);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that a diagram compiled with no file scope is still a vector drawing (paths and extractable labels, no image
    ///     object) and gives no PM0038: it is drawn in memory, whatever the scope.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_NoScope_DiagramIsVectorNoFallback()
    {
        // Act
        var bytes = new PrintMarkCompiler().Compile([new MarkdownSource("doc.md", "# Title\n\n" + Flow)], out var result);

        // Assert
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var pdf = PdfReadback.Open(bytes);
        AssertVector(pdf);
        Assert.Contains("Start", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a diagram compiled through a scope that confines file access (within and block) is a vector drawing as
    ///     well, like the SVG file through the same scope, with no PM0038.
    /// </summary>
    [Theory]
    [InlineData(LinkMode.Within)]
    [InlineData(LinkMode.Block)]
    public void PdfRenderer_Render_FigureVector_ContainedScope_DiagramAndSvgAreVector(LinkMode mode)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("rich.svg", RichSvg);
        using var contained = Scope.Contained(scratch.Path, [scratch.Path], mode);
        var compiler = new PrintMarkCompiler(new CompileOptions { ImageScope = contained, CompressStreams = false });

        // Act
        var bytes = compiler.Compile([new MarkdownSource("doc.md", "# Title\n\n![Rich](rich.svg)\n\n" + Flow + "\n" + Chart)], out var result);

        // Assert
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        using var pdf = PdfReadback.Open(bytes);
        AssertVector(pdf);
        Assert.Contains("Hello SVG", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Start", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Quarterly", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a diagram whose SVG cannot be drawn as vectors gives pixels and a Warning PM0038 (not an error), and
    ///     that the strict layout stage makes the same diagnostic an error.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_Fallback_UntranslatableDiagram_PixelsWithWarningPM0038()
    {
        // Arrange: a library whose renderer gives an SVG with an attribute that cannot be drawn as vectors
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" viewBox=\"0 0 100 50\"><defs><pattern id=\"g\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"100\" height=\"50\" fill=\"url(#g)\"/></svg>";
        var library = new ImageLibrary(null, [], null, (_, _, _) => new ViewerSvg(svg, 100, 50, "svg", []));
        var layout = Paginator.Paginate(
            [new PartInput("body", 0, null, false, FigureWorkspace.Parse("# Title\n\n" + Flow).Document)],
            LayoutTestSupport.DefaultTheme(),
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Test")),
            false,
            LayoutOptions.Default with { Images = library });

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out _, new RenderSettings("Test", null, null, [], "en-US", null, false));
        var strict = PrintMarkCompiler.ApplyStrictToLayout(layout.Diagnostics, true);
        var lax = PrintMarkCompiler.ApplyStrictToLayout(layout.Diagnostics, false);

        // Assert
        var note = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(DiagnosticSeverity.Warning, note.Severity);
        Assert.Contains("pattern", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity > DiagnosticSeverity.Warning);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lax, d => d.Code == DiagnosticCodes.VectorFallback).Severity);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict, d => d.Code == DiagnosticCodes.VectorFallback).Severity);
    }

    /// <summary>
    ///     Proves that a document of vector figures has no PM0038 note.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_AllVector_NoFallbackNote()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("rich.svg", RichSvg);

        // Act
        workspace.Compile("# Title\n\n![Rich](rich.svg)\n\n" + Flow + "\n" + Sequence + "\n" + Chart, out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
    }

    // ----- errors -----

    /// <summary>
    ///     Proves that a diagram with a mistake is a Warning PM0026 with the line and no scratch folder in the message, the same
    ///     message as without a scope, the source shown as code, and no PM0038.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_BadDiagram_WarningPM0026WithLineAndNoScratchPath()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        const string markdown = "# Title\n\n```mermaid\nthis is ( not valid\n```\n";

        // Act
        var bytes = workspace.Compile(markdown, out var result);
        new PrintMarkCompiler().Compile([new MarkdownSource(FigureWorkspace.Source, markdown)], out var pixelResult);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        var pixelWarning = Assert.Single(pixelResult.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(3, warning.Line);
        Assert.Equal(pixelWarning.Message, warning.Message);
        Assert.DoesNotContain("pm_vec_", warning.Message, StringComparison.Ordinal);
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("is ( not valid", pdf.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a missing SVG file is PM0024 and a corrupt one PM0025, as before, with the document still produced.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_MissingAndCorruptSvg_PM0024AndPM0025()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("corrupt.svg", "this is not svg at all");

        // Act
        var bytes = workspace.Compile("# Title\n\n![Gone](gone.svg)\n\n![Bad](corrupt.svg)\n", out var result);

        // Assert
        Assert.Equal(
            [DiagnosticCodes.ImageNotFound, DiagnosticCodes.ImageNotDecodable],
            result.Diagnostics.Where(d => d.Code is "PM0024" or "PM0025").Select(d => d.Code));
        Assert.Equal([3, 5], result.Diagnostics.Where(d => d.Code is "PM0024" or "PM0025").Select(d => d.Line!.Value));
        Assert.Empty(InfoVectorFallbacks(result.Diagnostics));
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("[Image: Gone]", pdf.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a hostile SVG (a document type declaration with entities) does not stop the document and reads no file.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureVector_HostileSvg_DocumentStillProduced()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("bomb.svg", "<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\"><text x=\"0\" y=\"10\">&b;</text></svg>");

        // Act
        var bytes = workspace.Compile("# Title\n\n![Bomb](bomb.svg)\n\nAfter the picture.\n", out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("After the picture.", pdf.AllText, StringComparison.Ordinal);
    }

    // ----- text spacing, font sizes, uneven scales, and filters on an element -----

    /// <summary>
    ///     Proves that figures whose SVG has letter spacing, the font size <c>initial</c>, and an uneven scale (a picture of 300 by
    ///     100 over a square view box with <c>preserveAspectRatio="none"</c>, at its natural size) are placed as drawings of paths and text
    ///     with no pixels and no PM0038, at the size that the picture has, and that the document is otherwise as it was.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureVector_SpacingFontSizeAndUnevenScale_PlacedAsDrawingsWithNoNote()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("ls.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"36\" font-family=\"sans-serif\" font-size=\"18\" letter-spacing=\"3\">SPACED LABEL</text></svg>");
        workspace.WriteText("fi.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"36\" font-family=\"sans-serif\" style=\"font-size:initial\">INITIAL SIZE</text></svg>");
        workspace.WriteText("un.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" fill=\"#eef\" stroke=\"#336\" stroke-width=\"4\"/><circle cx=\"50\" cy=\"50\" r=\"25\" fill=\"none\" stroke=\"#933\" stroke-width=\"3\"/></svg>");

        // Act
        var layout = workspace.Layout("![One](ls.svg)\n\n![Two](fi.svg)\n\n![Three](un.svg)\n");

        // Assert
        var images = FigureWorkspace.Images(layout);
        Assert.Equal(3, images.Count);
        Assert.All(images, placed => Assert.NotNull(placed.Image.Drawing));
        Assert.All(images, placed => Assert.Null(placed.Image.Image));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        var uneven = images[2].Image.Drawing!.Ops.OfType<VectorPath>().ToList();
        Assert.Equal(225, images[2].Image.Bounds.Width, 6);
        Assert.Equal(75, images[2].Image.Bounds.Height, 6);
        Assert.Equal(3, uneven.Count);
        Assert.Equal(2, uneven.Count(path => path.Transform is not null));
        Assert.Contains(images[0].Image.Drawing!.Ops, op => op is VectorText { CharSpacing: 3 });
    }

    /// <summary>
    ///     Proves that a figure whose SVG has a filter on a shape is placed as a drawing that holds the shape as one image (the
    ///     element alone, clipped to its filter region) between vector shapes and text, with one note (information, not PM0038)
    ///     that says that only the element is pixels.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureVector_FilterOnAShape_DrawingWithTheElementAsOneImageAndANote()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("flt.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"80\" viewBox=\"0 0 240 80\"><defs><filter id=\"s\"><feDropShadow dx=\"3\" dy=\"3\" stdDeviation=\"2\"/></filter></defs><rect width=\"240\" height=\"80\" fill=\"#fff\" stroke=\"#999\"/><rect x=\"20\" y=\"10\" width=\"160\" height=\"50\" rx=\"8\" fill=\"#eef\" stroke=\"#336\" filter=\"url(#s)\"/><text x=\"20\" y=\"75\" font-size=\"10\">Label</text></svg>");

        // Act
        var layout = workspace.Layout("![Shadow](flt.svg)\n");

        // Assert
        var placed = Assert.Single(FigureWorkspace.Images(layout)).Image;
        Assert.Null(placed.Image);
        Assert.Equal(["VectorPath", "VectorImage", "VectorText"], placed.Drawing!.Ops.Select(op => op.GetType().Name));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        var note = Assert.Single(layout.Diagnostics, d => d.Message.Contains("for that element only", StringComparison.Ordinal));
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
    }
}
