using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="PageLayerPainter"/> and the header and footer rows of <see cref="LayerPainters"/>: the
///     decoration that the layers and slots of a page template add to a page. The layers come from YAML themes and are
///     laid out through the paginator, which is the only caller; the line breaker, fonts, and box arithmetic are used
///     for real.
/// </summary>
public class PageLayerPainterTests
{
    private const string Margins = "margins: {top: 72, bottom: 72, left: 72, right: 72}";

    /// <summary>
    ///     Binds a theme with one page template that has the given layers and extra keys.
    /// </summary>
    /// <param name="layers">The layers, written as YAML list items under <c>layers:</c>; empty for none.</param>
    /// <param name="extra">Further keys of the template, written with four spaces of indentation.</param>
    /// <returns>The bound theme.</returns>
    private static Theme ThemeWithLayers(string layers, string extra = "")
    {
        var diagnostics = new List<Diagnostic>();
        var layerText = layers.Length == 0 ? string.Empty : $"    layers:\n{layers}";
        var yaml = $"printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n    {Margins}\n{extra}{layerText}";
        var tree = ThemeLayers.FromText(yaml, "test.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return theme;
    }

    /// <summary>
    ///     Lays out one short part, followed by further short parts that each start a new page.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="pages">The number of parts, which is the number of pages.</param>
    /// <param name="metadata">Metadata keys with their values.</param>
    /// <returns>The layout.</returns>
    private static PageLayout Lay(Theme theme, int pages = 1, params (string Key, string Value)[] metadata)
    {
        var map = MetaMap.Empty.With("title", new MetaScalar("Layers"));
        foreach (var (key, value) in metadata)
        {
            map = map.With(key, new MetaScalar(value));
        }

        var parts = new List<PartInput> { new("a", 0, null, false, Doc(Para("Body text."))) };
        for (var i = 1; i < pages; i++)
        {
            parts.Add(new PartInput("p" + i, i, null, false, Doc(Para("More text."))) { Start = PartStart.Next });
        }

        return Paginator.Paginate(parts, theme, FontLibrary.Default, map);
    }

    /// <summary>
    ///     Lists the shapes of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The shapes in drawing order.</returns>
    private static IReadOnlyList<PlacedShape> Shapes(Page page) => page.Items.OfType<PlacedShape>().ToList();

    /// <summary>
    ///     Lays out one part with a long paragraph, so that it takes several pages.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="words">The number of words of the paragraph.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayLong(Theme theme, int words)
    {
        var map = MetaMap.Empty.With("title", new MetaScalar("Layers"));
        return Paginator.Paginate([new PartInput("a", 0, null, false, Doc(Para(Words(words))))], theme, FontLibrary.Default, map);
    }

    /// <summary>
    ///     Lays out one short part with image layers that read their pictures through a scratch folder.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="scope">The file scope of the scratch folder.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayWithImages(Theme theme, DemaConsulting.FileScope.Scope scope) =>
        Paginator.Paginate(
            [new PartInput("a", 0, null, false, Doc(Para("Body.")))],
            theme,
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Layers")),
            false,
            LayoutOptions.Default with { Images = new ImageLibrary(scope, ["."]) });

    /// <summary>
    ///     Proves that a rectangle layer becomes a filled shape with its box, color, and opacity, and that a double rule
    ///     layer becomes two thin shapes of the box width.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_RectAndRuleLayers_PlaceShapes()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - {id: band, kind: rect, fill: "#102030", opacity: 0.5, box: {left: 0, right: 0, top: 0, height: 50}}
                  - {id: rule, kind: rule, style: double, color: "#333333", thickness: 4pt, box: {left: 72, right: 72, top: 100}}
            """);

        // Act
        var shapes = Shapes(Lay(theme).Pages[0]);

        // Assert
        Assert.Equal(3, shapes.Count);
        Assert.Equal(new Area(0, 0, 612, 50), shapes[0].Bounds);
        Assert.Equal(new Rgb(0x10, 0x20, 0x30), shapes[0].Fill);
        Assert.Equal(0.5, shapes[0].Opacity);
        Assert.All(shapes.Skip(1), shape => Assert.Equal(468, shape.Bounds.Width, 0.01));
        Assert.All(shapes.Skip(1), shape => Assert.Equal(new Rgb(0x33, 0x33, 0x33), shape.Fill));
        Assert.True(shapes[2].Bounds.Y > shapes[1].Bounds.Y, "the second line lies below the first");
    }

    /// <summary>
    ///     Proves that the side restriction and the condition field of a layer decide on which pages it is drawn.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_OnAndWhen_SelectThePages()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - {id: verso, kind: rect, fill: "#FF0000", on: verso, box: {left: 0, width: 10, top: 0, height: 10}}
                  - {id: flagged, kind: rect, fill: "#00FF00", when: "{flag}", box: {left: 20, width: 10, top: 0, height: 10}}
            """);

        // Act
        var without = Lay(theme, 2);
        var with = Lay(theme, 2, ("flag", "yes"));

        // Assert
        Assert.Empty(Shapes(without.Pages[0]));
        Assert.Equal([new Rgb(0xFF, 0, 0)], Shapes(without.Pages[1]).Select(shape => shape.Fill!.Value).ToArray());
        Assert.Equal([new Rgb(0, 0xFF, 0)], Shapes(with.Pages[0]).Select(shape => shape.Fill!.Value).ToArray());
        Assert.Equal(2, Shapes(with.Pages[1]).Count);
    }

    /// <summary>
    ///     Proves that layers under the content come before the content of the page and layers over it come after, each
    ///     group in the order of the layers.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_UnderAndOver_GoBeforeAndAfterTheContent()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - {id: top, kind: rect, fill: "#0000FF", z: over, box: {left: 0, width: 10, top: 0, height: 10}}
                  - {id: back, kind: rect, fill: "#FF0000", z: under, box: {left: 0, width: 10, top: 0, height: 10}}
            """);

        // Act
        var items = Lay(theme).Pages[0].Items;

        // Assert
        var text = items.ToList().FindIndex(item => item is PlacedText { Role: ItemRole.Content });
        var under = items.ToList().FindIndex(item => item is PlacedShape { Over: false });
        var over = items.ToList().FindIndex(item => item is PlacedShape { Over: true });
        Assert.True(under >= 0 && under < text, "the shape under the content is drawn first");
        Assert.True(over > text, "the shape over the content is drawn after it");
    }

    /// <summary>
    ///     Proves that a text layer is wrapped to its box, centered, and filled with fields, and that its lines are
    ///     content of the document with a structure element.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TextLayer_WrapsAlignsAndFillsFields()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - id: note
                    kind: text
                    align: center
                    box: {left: 72, width: 120, top: 72, height: 200}
                    text: "{title} alpha beta gamma delta epsilon zeta eta theta"
            """);

        // Act
        var block = Lay(theme).Pages[0].Items.OfType<PlacedTextBlock>().Single();

        // Assert
        Assert.True(block.Lines.Count > 1, "the text wraps inside the box");
        Assert.StartsWith("Layers alpha", block.Lines[0].Text, StringComparison.Ordinal);
        Assert.All(block.Lines, line => Assert.True(line.Bounds.Width <= 120.01, line.Text));
        Assert.All(block.Lines, line => Assert.Equal(72 + ((120 - line.Bounds.Width) / 2), line.Bounds.X, 0.05));
        Assert.All(block.Lines, line => Assert.Equal(ItemRole.Content, line.Role));
        Assert.All(block.Lines, line => Assert.Equal(StructureKind.Paragraph, line.Node!.Kind));
        Assert.False(block.Watermark);
    }

    /// <summary>
    ///     Proves that text that does not fit its box is cut to the box and reported, and that it is never shrunk.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TextTooLongForItsBox_IsClippedAndReported()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - id: small
                    kind: text
                    box: {left: 72, width: 100, top: 72, height: 20}
                    text: "alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi"
            """);

        // Act
        var layout = Lay(theme);

        // Assert
        var warning = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        var block = layout.Pages[0].Items.OfType<PlacedTextBlock>().Single();
        Assert.All(block.Lines, line => Assert.True(line.Bounds.Y < 92, "no line begins below the box"));
        Assert.All(block.Lines.SelectMany(line => line.Runs), run => Assert.Equal(FontLibrary.Default.Resolve("Liberation Sans", false, false).Font, run.Face.Font));
    }

    /// <summary>
    ///     Proves that an image layer whose picture cannot be found is reported as a warning and left out, while the page
    ///     and its other layers are still drawn.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_MissingImage_IsWarningAndLayerIsLeftOut()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - {id: logo, kind: image, src: missing.png, box: {left: 72, width: 50, top: 10, height: 50}}
                  - {id: band, kind: rect, fill: "#102030", box: {left: 0, right: 0, top: 0, height: 5}}
            """);

        // Act
        var layout = Lay(theme);

        // Assert
        var warning = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("logo", warning.Message, StringComparison.Ordinal);
        Assert.Empty(layout.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Single(Shapes(layout.Pages[0]));
    }

    /// <summary>
    ///     Proves that an image layer draws its picture clipped to the box of the layer, scaled to cover the box or to be
    ///     contained in it, with the picture centered on its focus.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_ImageLayer_FitsThePictureInItsBox()
    {
        // Arrange: a 2:1 picture in a 200 x 200 box
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "wide.png"), TestImages.Png(40, 20));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var options = LayoutOptions.Default with { Images = new ImageLibrary(scope, ["."]) };
        PartInput[] parts = [new("a", 0, null, false, Doc(Para("Body.")))];
        PageLayout LayWith(string fit) => Paginator.Paginate(
            parts,
            ThemeWithLayers($"      - {{id: logo, kind: image, src: wide.png, fit: {fit}, box: {{left: 50, top: 100, width: 200, height: 200}}}}\n"),
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Layers")),
            false,
            options);

        // Act
        var covered = LayWith("cover");
        var contained = LayWith("contain");

        // Assert
        var cover = Assert.Single(covered.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Equal(new Area(50, 100, 200, 200), cover.Bounds);
        Assert.Equal((400.0, 200.0, -50.0), (cover.Draw.Width, cover.Draw.Height, cover.Draw.X));
        var contain = Assert.Single(contained.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Equal(new Area(50, 150, 200, 100), contain.Draw);
        Assert.DoesNotContain(covered.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the painter expands {theme.name} in the three places where a layer reads fields besides the text:
    ///     the source of an image layer, the condition of a layer, and the text of a layer, with the constants of the
    ///     theme, so that a constant chooses the picture, switches a layer, and fills its text.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_ThemeConstants_ExpandInImageSourceConditionAndText()
    {
        // Arrange: a constant names the tall picture, another is set (the layer is drawn) and a third is not defined
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "wide.png"), TestImages.Png(40, 20));
        File.WriteAllBytes(Path.Join(scratch.Path, "tall.png"), TestImages.Png(20, 40));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var options = LayoutOptions.Default with { Images = new ImageLibrary(scope, ["."]) };
        var diagnostics = new List<Diagnostic>();
        var yaml = $"printmark-theme: 1\nconstants: {{logo: tall, show: yes, label: FROM-THEME}}\npage-templates:\n  default:\n    size: letter\n    {Margins}\n    layers:\n"
            + "      - {id: logo, kind: image, src: \"{theme.logo}.png\", fit: contain, box: {left: 50, top: 100, width: 100, height: 100}}\n"
            + "      - {id: on, kind: text, when: \"{theme.show}\", text: \"{theme.label} on\", box: {left: 50, top: 300, width: 300, height: 40}}\n"
            + "      - {id: off, kind: text, when: \"{theme.absent|}\", text: \"{theme.label} off\", box: {left: 50, top: 400, width: 300, height: 40}}\n";
        var tree = ThemeLayers.FromText(yaml, "test.yaml", diagnostics)!;
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);

        // Act
        var layout = Paginator.Paginate(
            [new("a", 0, null, false, Doc(Para("Body.")))],
            theme,
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Layers")),
            false,
            options);

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var picture = Assert.Single(layout.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Equal((50.0, 100.0), (picture.Draw.Width, picture.Draw.Height));
        var lines = layout.Pages[0].Items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines).Select(line => line.Text).ToList();
        Assert.Equal(["FROM-THEME on"], lines);
    }

    /// <summary>
    ///     Proves that a watermark layer is rotated, translucent decoration that is not content of the document.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_WatermarkLayer_IsRotatedDecorationText()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - {id: mark, kind: watermark, text: DRAFT, rotate: 45, opacity: 0.2, style: h1}
            """);

        // Act
        var block = Lay(theme).Pages[0].Items.OfType<PlacedTextBlock>().Single();

        // Assert
        Assert.True(block.Watermark);
        Assert.Equal(45, block.Rotate);
        Assert.Equal(0.2, block.Opacity);
        Assert.Equal("DRAFT", Assert.Single(block.Lines).Text);
        Assert.Equal(ItemRole.Decoration, block.Lines[0].Role);
        Assert.Null(block.Lines[0].Node);
    }

    /// <summary>
    ///     Proves that the cells of a header row are placed left, centered, and right inside the content width with a rule
    ///     on the content side, as header text outside the structure.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_HeaderRow_PlacesCellsAndRule()
    {
        // Arrange
        var theme = ThemeWithLayers(
            string.Empty,
            "    header:\n      rule: {style: single, color: \"#444444\", thickness: 1pt}\n      all: {left: \"Left\", center: \"Middle\", right: \"Right\"}\n");

        // Act
        var page = Lay(theme).Pages[0];

        // Assert
        var cells = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Header).OrderBy(text => text.Bounds.X).ToList();
        Assert.Equal(["Left", "Middle", "Right"], cells.Select(cell => cell.Text).ToArray());
        Assert.Equal(72, cells[0].Bounds.X, 0.01);
        Assert.Equal(306, cells[1].Bounds.X + (cells[1].Bounds.Width / 2), 0.05);
        Assert.Equal(540, cells[2].Bounds.Right, 0.05);
        Assert.All(cells, cell => Assert.Null(cell.Node));
        var rule = Assert.Single(page.Items.OfType<PlacedRule>());
        Assert.Equal(468, rule.Bounds.Width, 0.01);
        Assert.Equal(new Rgb(0x44, 0x44, 0x44), rule.Color);
        Assert.True(rule.Bounds.Y >= cells[0].Bounds.Bottom, "the rule lies below the header text, on the content side");
    }

    /// <summary>
    ///     Proves that an image layer with a PNG that has an alpha channel (which the PDF library cannot embed as it is) is
    ///     drawn, with its transparency, like the picture of a figure, instead of being left out with PM0019.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_ImageLayerWithAlphaPng_IsDrawnWithItsTransparency()
    {
        // Arrange
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "alpha.png"), TestImages.PngTranslucent(16, 8));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var theme = ThemeWithLayers("      - {id: logo, kind: image, src: alpha.png, box: {left: 50, top: 100, width: 200, height: 100}}\n");

        // Act
        var layout = LayWithImages(theme, scope);

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        var picture = Assert.Single(layout.Pages[0].Items.OfType<PlacedPicture>());
        Assert.True(picture.Image.HasAlpha);
        Assert.Equal(new Area(50, 100, 200, 100), picture.Bounds);
    }

    /// <summary>
    ///     Proves that an image layer with a valid interlaced PNG (which the PDF library cannot embed as it is, and which
    ///     CanvasNet decodes) is drawn like the picture of a figure, instead of being left out with PM0019.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_ImageLayerWithInterlacedPng_IsDrawn()
    {
        // Arrange
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "lace.png"), TestImages.PngInterlaced(37, 21));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var theme = ThemeWithLayers("      - {id: logo, kind: image, src: lace.png, box: {left: 50, top: 100, width: 200, height: 100}}\n");

        // Act
        var layout = LayWithImages(theme, scope);

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        var picture = Assert.Single(layout.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Equal(new Area(50, 100, 200, 100), picture.Bounds);
    }

    /// <summary>
    ///     Proves that an image layer with a PNG that cannot be decoded at all (a damaged one) is reported as a warning with the same reason as for a figure, and the layer is left out.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_ImageLayerWithDamagedPng_ReportsTheReasonOfTheFigurePath()
    {
        // Arrange
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "bad.png"), TestImages.WithBadCrc(TestImages.Png(20, 10)));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var theme = ThemeWithLayers("      - {id: logo, kind: image, src: bad.png, box: {left: 50, top: 100, width: 200, height: 100}}\n");

        // Act
        var layout = LayWithImages(theme, scope);

        // Assert
        var warning = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Matches("(?i)damaged", warning.Message);
        Assert.Empty(layout.Pages[0].Items.OfType<PlacedPicture>());
    }

    /// <summary>
    ///     Proves that text in a layer whose box has no width or no height is not dropped silently: the overflow is
    ///     reported (PM0022) and nothing is drawn.
    /// </summary>
    [Theory]
    [InlineData("{left: 72, width: 0, top: 72, height: 50}")]
    [InlineData("{left: 72, width: 100, top: 72, height: 0}")]
    public void PageLayerPainter_Paint_TextInZeroAreaBox_IsReportedAsOverflow(string box)
    {
        // Arrange
        var theme = ThemeWithLayers($"      - {{id: empty-box, kind: text, text: \"Some text\", box: {box}}}\n");

        // Act
        var layout = Lay(theme);

        // Assert
        var warning = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("empty-box", warning.Message, StringComparison.Ordinal);
        Assert.Empty(layout.Pages[0].Items.OfType<PlacedTextBlock>());
    }

    /// <summary>
    ///     Proves that characters that no font has in the text of a layer are reported (and replaced) as PM0035, and that
    ///     a status symbol that a fallback face has stays and is not reported.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_UnshowableCharactersInTextLayer_AreReported()
    {
        // Arrange
        var theme = ThemeWithLayers("      - {id: note, kind: text, text: \"Snow \uE000 done \u2713\", box: {left: 72, width: 300, top: 72, height: 50}}\n");

        // Act
        var layout = Lay(theme);

        // Assert
        var block = layout.Pages[0].Items.OfType<PlacedTextBlock>().Single();
        Assert.Equal("Snow ? done \u2713", block.Lines[0].Text);
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph && d.Severity == DiagnosticSeverity.Warning && d.Message.Contains("U+E000", StringComparison.Ordinal));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Message.Contains("U+2713", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the same reports are made for characters that no font has in the header and footer of a
    ///     page, which come from fields and can hold any character.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_UnshowableCharactersInHeaderAndFooter_AreReported()
    {
        // Arrange
        var theme = ThemeWithLayers(
            string.Empty,
            "    header:\n      all: {left: \"Snow \uE000\"}\n    footer:\n      all: {right: \"Passed \u274C\"}\n");

        // Act
        var layout = Lay(theme);

        // Assert
        var texts = layout.Pages[0].Items.OfType<PlacedText>().Where(text => text.Role is ItemRole.Header or ItemRole.Footer).Select(text => text.Text).ToList();
        Assert.Contains("Snow ?", texts);
        Assert.Contains("Passed \u274C", texts);
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph && d.Message.Contains("U+E000", StringComparison.Ordinal));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Message.Contains("U+274C", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a header whose first page is suppressed (<c>first: none</c>) has neither text nor rule on the first
    ///     page of the part, that the other pages keep both, and that the content starts at the same place on all of them.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_HeaderFirstNone_FirstPageHasNoTextAndNoRule()
    {
        // Arrange
        var theme = ThemeWithLayers(
            string.Empty,
            "    header:\n      rule: {style: single, color: \"#444444\", thickness: 1pt}\n      all: {left: \"Running head\"}\n      first: none\n");

        // Act
        var layout = LayLong(theme, 1500);

        // Assert: page 1 is plain, page 2 has the header text and the rule
        Assert.True(layout.PageCount >= 2, "the part takes several pages");
        var first = layout.Pages[0];
        var second = layout.Pages[1];
        Assert.DoesNotContain(first.Items, item => item is PlacedText { Role: ItemRole.Header });
        Assert.Empty(first.Items.OfType<PlacedRule>());
        Assert.Contains(second.Items, item => item is PlacedText { Role: ItemRole.Header });
        Assert.Single(second.Items.OfType<PlacedRule>());
        Assert.Equal(first.Items.OfType<PlacedText>().First(text => text.Role == ItemRole.Content).Bounds.Y, second.Items.OfType<PlacedText>().First(text => text.Role == ItemRole.Content).Bounds.Y, 0.001);
    }

    /// <summary>
    ///     Proves that the footer works the same way: a footer with <c>first: none</c> draws no rule on the first page of
    ///     the part.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_FooterFirstNone_FirstPageHasNoRule()
    {
        // Arrange
        var theme = ThemeWithLayers(
            string.Empty,
            "    footer:\n      rule: {style: single, color: \"#444444\", thickness: 1pt}\n      all: {center: \"Page {page}\"}\n      first: none\n");

        // Act
        var layout = LayLong(theme, 1500);

        // Assert
        Assert.Empty(layout.Pages[0].Items.OfType<PlacedRule>());
        Assert.DoesNotContain(layout.Pages[0].Items, item => item is PlacedText { Role: ItemRole.Footer });
        Assert.Single(layout.Pages[1].Items.OfType<PlacedRule>());
    }

    /// <summary>
    ///     Lays out one page with the given footer rows (written with six spaces of indentation under the footer) and a
    ///     footer rule, and lists the placed footer text by its text.
    /// </summary>
    /// <param name="footer">The keys of the footer.</param>
    /// <returns>The page.</returns>
    private static Page FooterPage(string footer) =>
        Lay(ThemeWithLayers(string.Empty, "    footer-distance: 36\n    footer:\n      rule: {style: single, color: \"#444444\", thickness: 1pt}\n      all: none\n" + footer)).Pages[0];

    /// <summary>
    ///     Finds the placed footer line with a text.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="text">The text of the line.</param>
    /// <returns>The placed line.</returns>
    private static PlacedText FooterLine(Page page, string text) =>
        page.Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Footer && item.Text == text);

    /// <summary>
    ///     Proves that the cells of a footer row with different numbers of lines stand at the top, in the middle, or at the
    ///     bottom of the row height, as the alignment of the cell says: the row is as tall as its tallest cell and the last
    ///     line of a bottom-aligned cell is on the bottom line of the row.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_FooterCellsOfDifferentHeight_AlignTopMiddleBottom()
    {
        // Arrange: a left cell of three lines (top by default), a middle cell of one line, a right cell of two lines
        var page = FooterPage("      odd:\n        left: [L1, L2, L3]\n        center: {text: M, valign: middle}\n        right: {text: [R1, R2], valign: bottom}\n");

        // Act
        var l1 = FooterLine(page, "L1");
        var lineHeight = l1.Bounds.Height;

        // Assert: the top-aligned cell starts the row; the middle cell is centered in it; the bottom cell ends it
        Assert.Equal(l1.Bounds.Y + lineHeight, FooterLine(page, "L2").Bounds.Y, 0.001);
        Assert.Equal(l1.Bounds.Y + lineHeight, FooterLine(page, "M").Bounds.Y, 0.001);
        Assert.Equal(l1.Bounds.Y + lineHeight, FooterLine(page, "R1").Bounds.Y, 0.001);
        Assert.Equal(FooterLine(page, "L3").Bounds.Bottom, FooterLine(page, "R2").Bounds.Bottom, 0.001);
        Assert.Equal(792 - 36, FooterLine(page, "L3").Bounds.Bottom, 0.001);
    }

    /// <summary>
    ///     Proves that a bottom-aligned cell with a badge box and a rule under it moves as one block: the box, the text,
    ///     and the cell rule shift down together by the free height of the row, and the baseline of the text keeps its
    ///     place in the box.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_BottomAlignedCellWithBoxAndRule_MovesAsOneBlock()
    {
        // Arrange: the same footer with the badge cell at the top and at the bottom of a three-line row
        const string cell = "        center: {{text: B, valign: {0}, box: {{background: \"#102030\", padding: 2}}, rule: {{style: single, color: \"#444444\", thickness: 1pt}}}}\n";
        var rows = "      odd:\n        left: [L1, L2, L3]\n";
        var top = FooterPage(rows + string.Format(System.Globalization.CultureInfo.InvariantCulture, cell, "top"));
        var bottom = FooterPage(rows + string.Format(System.Globalization.CultureInfo.InvariantCulture, cell, "bottom"));

        // Act
        static double Shift(IEnumerable<PlacedItem> before, IEnumerable<PlacedItem> after) => after.Single().Bounds.Y - before.Single().Bounds.Y;
        var boxShift = Shift(Shapes(top).Where(shape => shape.Fill is { } fill && fill == new Rgb(0x10, 0x20, 0x30)), Shapes(bottom).Where(shape => shape.Fill is { } fill && fill == new Rgb(0x10, 0x20, 0x30)));
        var textShift = FooterLine(bottom, "B").Bounds.Y - FooterLine(top, "B").Bounds.Y;
        var ruleShift = Shift(
            top.Items.OfType<PlacedRule>().Where(rule => rule.Color == new Rgb(0x44, 0x44, 0x44) && rule.Bounds.Width < 300),
            bottom.Items.OfType<PlacedRule>().Where(rule => rule.Color == new Rgb(0x44, 0x44, 0x44) && rule.Bounds.Width < 300));

        // Assert: one shift for the whole block, and it is the free height of the row
        Assert.True(boxShift > 1, "the block moves down");
        Assert.Equal(boxShift, textShift, 0.001);
        Assert.Equal(boxShift, ruleShift, 0.001);
        var lineHeight = FooterLine(top, "L1").Bounds.Height;
        var rowBottom = 792 - 36;
        Assert.Equal(rowBottom, Shapes(bottom).Single(shape => shape.Fill == new Rgb(0x10, 0x20, 0x30)).Bounds.Bottom + 2 + 1, 0.001);
        Assert.True(boxShift < 3 * lineHeight);
    }

    /// <summary>
    ///     Proves that aligning cells changes only where the blocks stand: the text stays footer text outside the document
    ///     structure (role footer, no structure node), the decoration stays decoration, and the extent of the row, so the
    ///     rule above it, is the same.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_CellValign_KeepsHeaderFooterRoleAndRowExtent()
    {
        // Arrange
        const string rows = "      odd:\n        left: [L1, L2]\n        right: R\n";
        var topPage = FooterPage(rows);
        var bottomPage = FooterPage("      odd:\n        valign: bottom\n        left: [L1, L2]\n        right: R\n");
        var headerPage = Lay(ThemeWithLayers(string.Empty, "    header:\n      all: none\n      odd: {valign: middle, left: [H1, H2], right: H}\n")).Pages[0];

        // Assert: the roles and the missing structure node
        var footerText = bottomPage.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Footer).ToList();
        Assert.Equal(3, footerText.Count);
        Assert.All(footerText, item => Assert.Null(item.Node));
        var headerText = headerPage.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).ToList();
        Assert.Equal(3, headerText.Count);
        Assert.Equal(headerText.Single(item => item.Text == "H1").Bounds.Y + headerText[0].Bounds.Height, headerText.Single(item => item.Text == "H2").Bounds.Y, 0.001);

        // Assert: the rule of the footer and the rows of the two lines of the tallest cell stay where they were
        Assert.Equal(topPage.Items.OfType<PlacedRule>().Single().Bounds, bottomPage.Items.OfType<PlacedRule>().Single().Bounds);
        Assert.Equal(FooterLine(topPage, "L1").Bounds, FooterLine(bottomPage, "L1").Bounds);
        Assert.Equal(FooterLine(topPage, "L2").Bounds, FooterLine(bottomPage, "L2").Bounds);

        // Assert: the short cell moved down to the bottom line; the cell of a header row is in the middle (one line
        // in a two-line row, half a line below the first line)
        Assert.Equal(FooterLine(bottomPage, "L2").Bounds.Y, FooterLine(bottomPage, "R").Bounds.Y, 0.001);
        Assert.True(FooterLine(topPage, "R").Bounds.Y < FooterLine(bottomPage, "R").Bounds.Y);
        var h = headerText.Single(item => item.Text == "H");
        var h1 = headerText.Single(item => item.Text == "H1");
        Assert.Equal(h1.Bounds.Y + (h1.Bounds.Height / 2), h.Bounds.Y, 0.001);
    }

    /// <summary>
    ///     Proves that a row without any alignment is laid out exactly like a row of top-aligned cells: the same bounds
    ///     for every placed item.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_NoValign_IsIdenticalToTopAlignment()
    {
        // Arrange
        const string plain = "      odd:\n        left: [L1, L2, L3]\n        center: C\n        right: {text: [R1, R2], box: {background: \"#102030\", padding: 2}}\n";
        const string explicitTop = "      odd:\n        valign: top\n        left: [L1, L2, L3]\n        center: {text: C, valign: top}\n        right: {text: [R1, R2], valign: top, box: {background: \"#102030\", padding: 2}}\n";

        // Act
        var without = FooterPage(plain).Items.Select(item => (item.GetType(), item.Bounds)).ToList();
        var with = FooterPage(explicitTop).Items.Select(item => (item.GetType(), item.Bounds)).ToList();

        // Assert
        Assert.NotEmpty(without);
        Assert.Equal(without, with);
    }

    /// <summary>
    ///     Lays out one page with the given header (written with six spaces of indentation under the header) and a header
    ///     rule of one point, so that the rule and the cells can be measured. The header stands 60 points from the edge, so
    ///     that the space it reserves is larger than the top margin and moves the content.
    /// </summary>
    /// <param name="header">The keys of the header, after the rule line.</param>
    /// <param name="rule">The text of the <c>rule</c> map of the header.</param>
    /// <returns>The page.</returns>
    private static Page HeaderPage(string header, string rule = "{style: single, color: \"#444444\", thickness: 1pt}") =>
        Lay(ThemeWithLayers(string.Empty, $"    header-distance: 60\n    header:\n      rule: {rule}\n      all: none\n" + header)).Pages[0];

    /// <summary>
    ///     Finds the placed header line with a text.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="text">The text of the line.</param>
    /// <returns>The placed line.</returns>
    private static PlacedText HeaderLine(Page page, string text) =>
        page.Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Header && item.Text == text);

    /// <summary>
    ///     Finds the top of the first line of flowing content.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The top in points.</returns>
    private static double ContentTop(Page page) =>
        page.Items.OfType<PlacedText>().First(item => item.Role == ItemRole.Content).Bounds.Y;

    /// <summary>
    ///     Proves that the offset of a header or footer rule moves the rule away from (or toward) its row, and that the
    ///     space reserved at the page edge, so the content, follows by the same amount, while a rule without an offset
    ///     keeps the three points it always had.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_RuleOffset_MovesRuleAndReservedHeight()
    {
        // Arrange
        const string row = "      odd: {left: L}\n";

        // Act
        var plain = HeaderPage(row);
        var far = HeaderPage(row, "{style: single, color: \"#444444\", thickness: 1pt, offset: 10pt}");
        var near = HeaderPage(row, "{style: single, color: \"#444444\", thickness: 1pt, offset: 0}");
        var footerDefault = FooterPage("      odd: {left: L}\n").Items.OfType<PlacedRule>().Single();
        var footerOffset = Lay(ThemeWithLayers(string.Empty, "    footer:\n      rule: {style: single, color: \"#444444\", thickness: 1pt, offset: 8pt}\n      all: none\n      odd: {left: L}\n")).Pages[0];

        // Assert: the header rule lies the offset below the row; the content starts as far below as the rule moved
        var line = HeaderLine(plain, "L");
        Assert.Equal(line.Bounds.Bottom + 3, plain.Items.OfType<PlacedRule>().Single().Bounds.Y, 0.001);
        Assert.Equal(line.Bounds.Bottom + 10, far.Items.OfType<PlacedRule>().Single().Bounds.Y, 0.001);
        Assert.Equal(line.Bounds.Bottom, near.Items.OfType<PlacedRule>().Single().Bounds.Y, 0.001);
        Assert.Equal(ContentTop(plain) + 7, ContentTop(far), 0.001);
        Assert.Equal(ContentTop(plain) - 3, ContentTop(near), 0.001);

        // Assert: the footer rule lies the offset above the row
        var footerLine = FooterLine(footerOffset, "L");
        var rule = footerOffset.Items.OfType<PlacedRule>().Single();
        Assert.Equal(footerLine.Bounds.Y - 8, rule.Bounds.Bottom, 0.001);
        Assert.Equal(footerLine.Bounds.Y - 3, footerDefault.Bounds.Bottom, 0.001);
    }

    /// <summary>
    ///     Proves that the offset of the rule of a cell replaces the two points between the cell and its rule, and that the
    ///     row grows with it.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_CellRuleOffset_ReplacesTheGapUnderTheCell()
    {
        // Arrange
        const string rule = "rule: {style: single, color: \"#555555\", thickness: 1pt, offset: 6pt}";
        const string plainRule = "rule: {style: single, color: \"#555555\", thickness: 1pt}";

        // Act
        var plain = HeaderPage($"      odd:\n        left: {{text: L, {plainRule}}}\n");
        var moved = HeaderPage($"      odd:\n        left: {{text: L, {rule}}}\n");

        // Assert
        var cellRule = CellRule(plain);
        var movedRule = CellRule(moved);
        Assert.Equal(HeaderLine(plain, "L").Bounds.Bottom + 2, cellRule.Bounds.Y, 0.001);
        Assert.Equal(HeaderLine(moved, "L").Bounds.Bottom + 6, movedRule.Bounds.Y, 0.001);
        Assert.Equal(ContentTop(plain) + 4, ContentTop(moved), 0.001);

        static PlacedRule CellRule(Page page) => page.Items.OfType<PlacedRule>().Single(item => item.Color == new Rgb(0x55, 0x55, 0x55));
    }

    /// <summary>
    ///     Proves that the inset narrows the header row and its rule on both sides (a single length), on one side (a map),
    ///     and widens it for a negative value, that the cells share the width that is left, and that the footer takes its
    ///     own inset.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_RowInset_NarrowsAndWidensRowAndRule()
    {
        // Arrange
        const string row = "      odd: {left: L, center: C, right: R}\n";

        // Act
        var plain = HeaderPage(row);
        var both = HeaderPage("      inset: 12pt\n" + row);
        var sides = HeaderPage("      inset: {left: 10pt, right: 20pt}\n" + row);
        var wider = HeaderPage("      inset: {left: -6pt, right: -9pt}\n" + row);
        var footer = Lay(ThemeWithLayers(string.Empty, "    footer:\n      rule: {style: single, color: \"#444444\", thickness: 1pt}\n      inset: {right: 30pt}\n      all: none\n      odd: {left: L, right: R}\n")).Pages[0];

        // Assert: both sides by the length
        Assert.Equal(84, HeaderLine(both, "L").Bounds.X, 0.01);
        Assert.Equal(528, HeaderLine(both, "R").Bounds.Right, 0.01);
        Assert.Equal(new Area(84, plain.Items.OfType<PlacedRule>().Single().Bounds.Y, 444, 1), both.Items.OfType<PlacedRule>().Single().Bounds);

        // Assert: one side each
        Assert.Equal(82, HeaderLine(sides, "L").Bounds.X, 0.01);
        Assert.Equal(520, HeaderLine(sides, "R").Bounds.Right, 0.01);
        Assert.Equal(82, sides.Items.OfType<PlacedRule>().Single().Bounds.X, 0.01);
        Assert.Equal(438, sides.Items.OfType<PlacedRule>().Single().Bounds.Width, 0.01);

        // Assert: the center cell is centered in the narrowed row
        Assert.Equal((82 + 520) / 2.0, HeaderLine(sides, "C").Bounds.X + (HeaderLine(sides, "C").Bounds.Width / 2), 0.05);

        // Assert: negative values reach beyond the margins
        Assert.Equal(66, HeaderLine(wider, "L").Bounds.X, 0.01);
        Assert.Equal(549, HeaderLine(wider, "R").Bounds.Right, 0.01);
        Assert.Equal(483, wider.Items.OfType<PlacedRule>().Single().Bounds.Width, 0.01);

        // Assert: the footer keeps its own inset, and the header was not touched by it; the content does not move
        Assert.Equal(72, FooterLine(footer, "L").Bounds.X, 0.01);
        Assert.Equal(510, FooterLine(footer, "R").Bounds.Right, 0.01);
        Assert.Equal(438, footer.Items.OfType<PlacedRule>().Single().Bounds.Width, 0.01);
        Assert.Equal(ContentTop(plain), ContentTop(both), 0.001);
        Assert.Equal(ContentTop(plain), ContentTop(wider), 0.001);
    }

    /// <summary>
    ///     Proves that the alignment of a cell places each line inside the width the cell is given: the lines of a
    ///     two-line cell line up on the left, center, or right edge of the cell, and a boxed cell aligns inside its padding
    ///     and is centered when it says nothing.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_CellAlign_LeftCenterRightInsideCell_AndBoxed()
    {
        // Arrange: the long first line gives the cell its width; the short second line is the one that moves
        static string Row(string align) => $"      odd:\n        left: {{text: [\"A much longer line\", Hi], align: {align}}}\n";

        // Act
        var left = HeaderPage(Row("left"));
        var center = HeaderPage(Row("center"));
        var right = HeaderPage(Row("right"));
        var plainLeft = HeaderPage("      odd:\n        left: [\"A much longer line\", Hi]\n");
        var rightCell = HeaderPage("      odd:\n        right: {text: [\"A much longer line\", Hi], align: left}\n");
        const string boxed = "box: {background: \"#102030\", padding: [2pt, 6pt], width: 120pt}";
        var boxedDefault = HeaderPage($"      odd:\n        left: {{text: Hi, {boxed}}}\n");
        var boxedLeft = HeaderPage($"      odd:\n        left: {{text: Hi, align: left, {boxed}}}\n");
        var boxedRight = HeaderPage($"      odd:\n        left: {{text: Hi, align: right, {boxed}}}\n");

        // Assert: the cell is as wide as its longest line and starts at the left edge of the frame
        var longLine = HeaderLine(left, "A much longer line");
        Assert.Equal(72, longLine.Bounds.X, 0.01);
        Assert.Equal(72, HeaderLine(left, "Hi").Bounds.X, 0.01);
        Assert.Equal(longLine.Bounds.Right, HeaderLine(right, "Hi").Bounds.Right, 0.01);
        Assert.Equal(longLine.Bounds.X + (longLine.Bounds.Width / 2), HeaderLine(center, "Hi").Bounds.X + (HeaderLine(center, "Hi").Bounds.Width / 2), 0.01);
        Assert.Equal(HeaderLine(plainLeft, "Hi").Bounds, HeaderLine(left, "Hi").Bounds);

        // Assert: a right cell can be aligned left inside its own width
        Assert.Equal(HeaderLine(rightCell, "A much longer line").Bounds.X, HeaderLine(rightCell, "Hi").Bounds.X, 0.01);

        // Assert: a boxed cell is 120 points wide; its text is centered by default and moves inside the 6-point padding
        var width = HeaderLine(boxedDefault, "Hi").Bounds.Width;
        Assert.Equal(72 + 6 + ((108 - width) / 2), HeaderLine(boxedDefault, "Hi").Bounds.X, 0.01);
        Assert.Equal(72 + 6, HeaderLine(boxedLeft, "Hi").Bounds.X, 0.01);
        Assert.Equal(72 + 120 - 6, HeaderLine(boxedRight, "Hi").Bounds.Right, 0.01);
    }

    /// <summary>
    ///     Proves that a theme that writes the defaults of the new keys (the three-point rule offset, the two-point cell rule
    ///     offset, no inset, and the alignment that each position has anyway) lays out every item exactly as a theme that
    ///     writes none of them.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_NoNewKeys_IsIdenticalToDefaults()
    {
        // Arrange
        const string cells = "left: {text: [L1, L2], RULE}, center: {text: C, box: {background: \"#102030\", padding: 2}}, right: R";
        var plain = HeaderPage($"      odd: {{{cells.Replace("RULE", "rule: {style: single, color: \"#555555\", thickness: 1pt}")}}}\n");
        var restated = HeaderPage(
            "      inset: {left: 0, right: 0}\n      odd:\n        left: {text: [L1, L2], align: left, rule: {style: single, color: \"#555555\", thickness: 1pt, offset: 2pt}}\n"
            + "        center: {text: C, align: center, box: {background: \"#102030\", padding: 2}}\n        right: {text: R, align: right}\n",
            "{style: single, color: \"#444444\", thickness: 1pt, offset: 3pt}");

        // Act
        var before = plain.Items.Select(item => (item.GetType(), item.Bounds)).ToList();
        var after = restated.Items.Select(item => (item.GetType(), item.Bounds)).ToList();

        // Assert
        Assert.NotEmpty(before);
        Assert.Equal(before, after);
    }

    /// <summary>
    ///     Proves that the new keys change only where the items stand: the text keeps the header role and stays outside the
    ///     structure, and the rule and the boxes stay decoration.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_HeaderGeometry_KeepsHeaderRoleAndNoStructureNode()
    {
        // Arrange and act
        var page = HeaderPage(
            "      inset: 10pt\n      odd:\n        left: {text: [L1, L2], align: right, rule: {style: single, color: \"#555555\", thickness: 1pt, offset: 5pt}}\n        right: R\n",
            "{style: single, color: \"#444444\", thickness: 1pt, offset: 9pt}");

        // Assert
        var text = page.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).ToList();
        Assert.Equal(3, text.Count);
        Assert.All(text, item => Assert.Null(item.Node));
        Assert.Equal(2, page.Items.OfType<PlacedRule>().Count());
    }

    /// <summary>
    ///     Proves that when the cells of a header row are together wider than the content frame, they share one width
    ///     budget: every cell stays inside the frame, the cells keep a gap between them, and the center cell does not run
    ///     into a neighbor.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_OverfullHeaderRow_CellsStayInsideFrameWithGaps()
    {
        // Arrange: two long cells around a short one, together far wider than the 468-point frame
        var wide = new string('x', 80);
        var theme = ThemeWithLayers(string.Empty, $"    header:\n      all: {{left: \"{wide}\", center: \"Middle\", right: \"{wide}\"}}\n");

        // Act
        var cells = Lay(theme).Pages[0].Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Header).OrderBy(text => text.Bounds.X).ToList();

        // Assert
        Assert.Equal(3, cells.Count);
        Assert.All(cells, cell => Assert.InRange(cell.Bounds.X, 72 - 0.01, 540 + 0.01));
        Assert.All(cells, cell => Assert.InRange(cell.Bounds.Right, 72 - 0.01, 540 + 0.01));
        Assert.True(cells[1].Bounds.X - cells[0].Bounds.Right >= 11.99, "a gap separates the left and the center cell");
        Assert.True(cells[2].Bounds.X - cells[1].Bounds.Right >= 11.99, "a gap separates the center and the right cell");
        Assert.EndsWith("\u2026", cells[0].Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves how the width of a row is shared: cells that fit keep their widths, otherwise the widest cells give way
    ///     first and the widths together are the budget, a minimum width is kept while the budget allows, and when even
    ///     the minimums do not fit they share the budget in proportion.
    /// </summary>
    [Fact]
    public void LayerPainters_AllocateWidths_FitsShrinksWidestFirstAndHonorsMinimums()
    {
        // Act
        var fits = LayerPainters.AllocateWidths([100, 50, 100], [0, 0, 0], 300);
        var shrunk = LayerPainters.AllocateWidths([400, 100, 400], [0, 0, 0], 444);
        var withMinimum = LayerPainters.AllocateWidths([400, 100, 400], [0, 0, 300], 600);
        var minimumsDoNotFit = LayerPainters.AllocateWidths([400, 400], [200, 200], 100);
        var noBudget = LayerPainters.AllocateWidths([10, 10], [0, 0], -5);

        // Assert
        Assert.Equal([100.0, 50.0, 100.0], fits);
        Assert.Equal(444, shrunk.Sum(), 0.001);
        Assert.Equal(100, shrunk[1], 0.001);
        Assert.Equal(shrunk[0], shrunk[2], 0.001);
        Assert.Equal(600, withMinimum.Sum(), 0.001);
        Assert.True(withMinimum[2] >= 300);
        Assert.Equal([50.0, 50.0], minimumsDoNotFit.Select(width => Math.Round(width, 6)));
        Assert.Equal([0.0, 0.0], noBudget);
    }

    /// <summary>
    ///     Proves that a length in em in the box of a layer is of the size of the body text of the theme, so the same
    ///     layer scales with the text size.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_EmLengthInBox_IsOfTheBodyTextSize()
    {
        // Arrange
        var theme = ThemeWithLayers("      - {id: bar, kind: rect, fill: \"#102030\", box: {left: 2em, width: 3em, top: 0, height: 10}}\n");
        var large = theme with { Body = theme.Body with { Text = theme.Body.Text with { Size = 20 } } };

        // Act
        var normal = Shapes(Lay(theme).Pages[0]).Single();
        var scaled = Shapes(Lay(large).Pages[0]).Single();

        // Assert
        Assert.Equal((2 * theme.Body.Text.Size, 3 * theme.Body.Text.Size), (normal.Bounds.X, normal.Bounds.Width));
        Assert.Equal((40.0, 60.0), (scaled.Bounds.X, scaled.Bounds.Width));
    }

    /// <summary>
    ///     Proves that the text of a header, a footer, and a text layer takes the <c>text-transform</c> of its style after
    ///     its fields are expanded, that the placed lines keep the header and footer roles and no structure element, and
    ///     that a style without the key is drawn as written.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TransformedFurnitureText_KeepsHeaderFooterRole()
    {
        // Arrange: the furniture style is in capitals (the style of the header and footer cells and of the layer)
        const string furniture = "    header:\n      all: {left: \"Orchard {title}\", right: \"Page {page}\"}\n    footer:\n      all: {center: \"Fruit {page}\"}\n";
        var plain = ThemeWithLayers("      - {id: note, kind: text, text: \"Quiet Lane\", box: {left: 72, width: 300, top: 300, height: 40}}\n", furniture);
        var upperFurn = plain.Furniture.Text with { Transform = TextTransform.Uppercase };
        var styles = new Dictionary<string, BlockStyle>(plain.Styles, StringComparer.Ordinal) { ["furn"] = new BlockStyle(upperFurn, 0, 0, TextAlignment.Left) };
        var theme = plain with { Styles = styles, Furniture = plain.Furniture with { Text = upperFurn } };

        // Act
        var page = Lay(theme).Pages[0];
        var unchanged = Lay(plain).Pages[0];

        // Assert
        var texts = page.Items.OfType<PlacedText>().ToList();
        Assert.Equal(["ORCHARD LAYERS", "PAGE 1"], texts.Where(item => item.Role == ItemRole.Header).Select(item => item.Text));
        Assert.Equal(["FRUIT 1"], texts.Where(item => item.Role == ItemRole.Footer).Select(item => item.Text));
        Assert.All(texts.Where(item => item.Role is ItemRole.Header or ItemRole.Footer), item => Assert.Null(item.Node));
        Assert.Contains(page.Items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines), line => line.Text == "QUIET LANE");
        Assert.Equal(["Orchard Layers", "Page 1"], unchanged.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).Select(item => item.Text));
    }

    /// <summary>
    ///     Proves that the content gap of a header or footer rule moves the body, not the rule: the header body starts the
    ///     stated space below the rule (zero is a space), the footer body stops that far above its rule, and a rule that
    ///     states none keeps the three points it always had.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_RuleContentGap_MovesTheBodyAndKeepsTheRule()
    {
        // Arrange
        const string row = "      odd: {left: L}\n";
        const string footerKeys = "    footer-distance: 60\n    footer:\n      rule: {style: single, color: \"#444444\", thickness: 1pt, GAP}\n      all: none\n      odd: {left: L}\n";

        // Act
        var plain = HeaderPage(row);
        var tight = HeaderPage(row, "{style: single, color: \"#444444\", thickness: 1pt, content-gap: 0}");
        var roomy = HeaderPage(row, "{style: single, color: \"#444444\", thickness: 1pt, content-gap: 12pt}");
        static PageLayout Footer(string gap) => LayLong(ThemeWithLayers(string.Empty, footerKeys.Replace("GAP", gap, StringComparison.Ordinal)), 900);
        var footerDefault = Footer("offset: 3pt");
        var footerGap = Footer("content-gap: 20pt");

        // Assert: the rule stays where it is; the body moves by the difference of the gaps
        var ruleY = plain.Items.OfType<PlacedRule>().Single().Bounds.Y;
        Assert.Equal(ruleY, tight.Items.OfType<PlacedRule>().Single().Bounds.Y, 0.001);
        Assert.Equal(ruleY, roomy.Items.OfType<PlacedRule>().Single().Bounds.Y, 0.001);
        Assert.Equal(ContentTop(plain) - 3, ContentTop(tight), 0.001);
        Assert.Equal(ContentTop(plain) + 9, ContentTop(roomy), 0.001);

        // Assert: the body of every page of the footer layout stops above the rule by the stated gap
        foreach (var (layout, gap) in new[] { (footerDefault, 3d), (footerGap, 20d) })
        {
            Assert.All(layout.Pages, page =>
            {
                var rule = page.Items.OfType<PlacedRule>().Single();
                Assert.All(page.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Content), line => Assert.True(line.Bounds.Bottom <= rule.Bounds.Y - gap + 0.01, $"{line.Bounds.Bottom} against {rule.Bounds.Y - gap}"));
            });
        }

        Assert.Equal(footerDefault.Pages[0].Items.OfType<PlacedRule>().Single().Bounds, footerGap.Pages[0].Items.OfType<PlacedRule>().Single().Bounds);
        Assert.True(footerGap.Pages.Count >= footerDefault.Pages.Count);
    }

    /// <summary>
    ///     Proves that the letter spacing of the furniture style is part of the width of the cells of a header: the placed
    ///     runs carry it, the width of each line is the width of its text plus the spacing of every character, a right
    ///     aligned cell still ends at the right edge, and a text that is too long is shortened by the spaced width.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_FurnitureLetterSpacing_WidensCellsAndFitsThem()
    {
        // Arrange
        var plain = ThemeWithLayers(string.Empty, "    header:\n      all: {left: Orchard, right: \"Plot {page}\", center: \"xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx\"}\n");
        var spacedFurn = plain.Furniture.Text with { LetterSpacing = 1 };
        var spaced = plain with
        {
            Furniture = plain.Furniture with { Text = spacedFurn },
            Styles = new Dictionary<string, BlockStyle>(plain.Styles, StringComparer.Ordinal) { ["furn"] = new BlockStyle(spacedFurn, 0, 0, TextAlignment.Left) }
        };

        // Act
        var before = Lay(plain).Pages[0].Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).OrderBy(item => item.Bounds.X).ToList();
        var after = Lay(spaced).Pages[0].Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).OrderBy(item => item.Bounds.X).ToList();

        // Assert: every run carries the spacing, and the line is wider by the spacing of each of its characters
        Assert.All(before.SelectMany(item => item.Runs), run => Assert.Equal(0, run.LetterSpacing));
        Assert.All(after.SelectMany(item => item.Runs), run => Assert.Equal(1, run.LetterSpacing));
        var left = after.Single(item => item.Text == "Orchard");
        Assert.Equal(before.Single(item => item.Text == "Orchard").Bounds.Width + 7, left.Bounds.Width, 0.001);
        Assert.Equal(left.Runs[0].Width, left.Bounds.Width, 0.001);

        // Assert: the right cell keeps its right edge on the frame, the long cell is cut to fit with its spacing
        var right = after.Single(item => item.Text.StartsWith("Plot", StringComparison.Ordinal));
        Assert.Equal(540, right.Bounds.Right, 0.01);
        var cut = after.Single(item => item.Text.StartsWith('x'));
        Assert.EndsWith("\u2026", cut.Text, StringComparison.Ordinal);
        Assert.True(cut.Bounds.Right <= right.Bounds.X + 0.01 && cut.Bounds.X >= left.Bounds.Right - 0.01);
        Assert.Equal(cut.Runs[0].Width, cut.Bounds.Width, 0.001);
    }

    /// <summary>
    ///     Proves that the lines of a text layer are broken by the width that includes the letter spacing of their style and
    ///     are placed with runs that carry it, so that they never exceed the box.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TextLayerLetterSpacing_WrapsBySpacedWidth()
    {
        // Arrange
        const string layer = "styles:\n  note: {size: 10, letter-spacing: SPACING}\npage-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    layers:\n      - id: note\n        kind: text\n        box: {left: 72, width: 150, top: 72, height: 300}\n        text: [{text: \"alpha beta gamma delta epsilon zeta eta theta iota kappa\", style: note}]\n";
        var spaced = TableTestSupport.BindTheme(layer.Replace("SPACING", "1.5pt", StringComparison.Ordinal), out var diagnostics);
        var plain = TableTestSupport.BindTheme(layer.Replace("SPACING", "0", StringComparison.Ordinal), out _);

        // Act
        var wide = Lay(spaced).Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;
        var narrow = Lay(plain).Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;

        // Assert
        Assert.Empty(diagnostics);
        Assert.True(wide.Count > narrow.Count);
        Assert.All(wide, line => Assert.True(line.Bounds.Width <= 150.01, line.Text));
        Assert.All(wide.SelectMany(line => line.Runs), run => Assert.Equal(1.5, run.LetterSpacing));
        Assert.All(narrow.SelectMany(line => line.Runs), run => Assert.Equal(0, run.LetterSpacing));
        Assert.All(wide, line => Assert.Equal(line.Runs.Sum(run => run.Width), line.Bounds.Width, 0.001));
        Assert.Equal(string.Join(' ', narrow.Select(line => line.Text)), string.Join(' ', wide.Select(line => line.Text)));
    }

    /// <summary>
    ///     The theme of the character style scenarios: three classes and a header with a span in each of its three cells.
    /// </summary>
    private const string SpanTheme = """
        styles:
          furn: {size: 10}
          note: {size: 10, color: "#202020"}
          spans:
            label: {bold: true}
            ph: {color: "#1F5FBF", italic: true, background: "#EEF3FB"}
            caps: {text-transform: uppercase, size: 80%, letter-spacing: 0.1em}
        page-templates:
          default:
            size: letter
            margins: {top: 72, bottom: 72, left: 72, right: 72}
            header:
              all:
                left: "[Document: ]{.label}{docnumber}"
                center: "a [note]{.caps} b"
                right: "[Page ]{.label}[{page}]{.ph}"
        """;

    /// <summary>
    ///     Lists the placed header lines of a page from left to right.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The lines.</returns>
    private static List<PlacedText> HeaderLines(Page page) =>
        [.. page.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).OrderBy(item => item.Bounds.X)];

    /// <summary>
    ///     Proves that a header cell with spans is placed as one line of several runs, each in the style of its class (weight,
    ///     slant, color, panel, size, transform, and spacing), that the runs follow each other without a gap and the line is
    ///     as wide as they are, that fields inside and outside a span are filled in, and that a cell without a span is one run
    ///     in the style of its cell.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_CellSpans_MixStylesInOneLine()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(SpanTheme, out var diagnostics);

        // Act
        var layout = Lay(theme, 1, ("docnumber", "HL-100"));
        var lines = HeaderLines(layout.Pages[0]);

        // Assert
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(["Document: HL-100", "a NOTE b", "Page 1"], lines.Select(line => line.Text));

        // Assert: the left line is a bold label and a regular value that follow each other
        var left = lines[0];
        Assert.Equal(["Document: ", "HL-100"], left.Runs.Select(run => run.Text));
        Assert.Equal([true, false], left.Runs.Select(run => run.Face.Bold));
        Assert.Equal(left.Runs[0].X + left.Runs[0].Width, left.Runs[1].X, 0.001);
        Assert.Equal(left.Runs.Sum(run => run.Width), left.Bounds.Width, 0.001);

        // Assert: the middle line has capitals at 80% of the size with the spacing of a tenth of that size, and is centered
        var middle = lines[1];
        Assert.Equal(["a ", "NOTE", " b"], middle.Runs.Select(run => run.Text));
        Assert.Equal((10d, 8d), (middle.Runs[0].Size, middle.Runs[1].Size));
        Assert.Equal((0d, 0.8, 0d), (middle.Runs[0].LetterSpacing, middle.Runs[1].LetterSpacing, middle.Runs[2].LetterSpacing));
        Assert.Equal(middle.Runs.Sum(run => run.Width), middle.Bounds.Width, 0.001);
        Assert.Equal(306, middle.Bounds.X + (middle.Bounds.Width / 2), 0.01);

        // Assert: the right line keeps its right edge on the frame, and its field inside the span has the panel and the color
        var right = lines[2];
        Assert.Equal(540, right.Bounds.Right, 0.01);
        Assert.Equal(["Page ", "1"], right.Runs.Select(run => run.Text));
        Assert.Equal((Rgb.FromHex("#1F5FBF"), (Rgb?)Rgb.FromHex("#EEF3FB"), true), (right.Runs[1].Color, right.Runs[1].Background, right.Runs[1].Face.Italic));
        Assert.Null(right.Runs[0].Background);

        // Assert: every line is header text without a structure element, and the cells all share one baseline
        Assert.All(lines, line => Assert.Null(line.Node));
        Assert.Single(lines.Select(line => line.Baseline).Distinct());
    }

    /// <summary>
    ///     Proves that white space is folded across the pieces of a cell line (leading and trailing white space is dropped, a
    ///     run of it is one space that stays with the piece where it began), so that a line with spans is as tidy as one without.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_CellSpans_FoldWhiteSpaceAcrossPieces()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(SpanTheme.Replace("a [note]{.caps} b", "  [A ]{.label}  [ B]{.ph}   ", StringComparison.Ordinal), out _);

        // Act
        var middle = HeaderLines(Lay(theme, 1, ("docnumber", "x")).Pages[0])[1];

        // Assert
        Assert.Equal("A B", middle.Text);
        Assert.Equal(["A ", "B"], middle.Runs.Select(run => run.Text));
        Assert.True(middle.Runs[0].Face.Bold);
        Assert.True(middle.Runs[1].Face.Italic);
    }

    /// <summary>
    ///     Proves that a cell line with spans that is too long for its cell is cut from the end across its segments and ends
    ///     with an ellipsis in the style of the last segment that is kept, whether the cut is inside a later segment or has
    ///     removed all of the later ones, and that the line never leaves its cell.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_CellSpans_EllipsisKeepsTheStyleOfTheLastKeptSegment()
    {
        // Arrange: a center cell far too long for the row, once cut inside the second segment and once inside the first
        const string longText = "xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx";
        var later = TableTestSupport.BindTheme(SpanTheme.Replace("a [note]{.caps} b", $"[Tag ]{{.label}}[{longText}]{{.ph}}", StringComparison.Ordinal), out _);
        var first = TableTestSupport.BindTheme(SpanTheme.Replace("a [note]{.caps} b", $"[{longText}]{{.label}}[tail]{{.ph}}", StringComparison.Ordinal), out _);

        // Act
        var cutLater = HeaderLines(Lay(later, 1, ("docnumber", "HL-100")).Pages[0])[1];
        var cutFirst = HeaderLines(Lay(first, 1, ("docnumber", "HL-100")).Pages[0])[1];
        var left = HeaderLines(Lay(later, 1, ("docnumber", "HL-100")).Pages[0])[0];
        var right = HeaderLines(Lay(later, 1, ("docnumber", "HL-100")).Pages[0])[2];

        // Assert: the first cut keeps the label, and ends in the panel style of the long text
        Assert.EndsWith("\u2026", cutLater.Text, StringComparison.Ordinal);
        Assert.Equal(["Tag ", cutLater.Runs[1].Text], cutLater.Runs.Select(run => run.Text));
        Assert.Equal((true, Rgb.FromHex("#1F5FBF")), (cutLater.Runs[0].Face.Bold, cutLater.Runs[1].Color));
        Assert.EndsWith("\u2026", cutLater.Runs[1].Text, StringComparison.Ordinal);

        // Assert: the second cut has lost the whole tail, and the ellipsis is bold like the label
        Assert.EndsWith("\u2026", cutFirst.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("tail", cutFirst.Text, StringComparison.Ordinal);
        Assert.Single(cutFirst.Runs);
        Assert.True(cutFirst.Runs[0].Face.Bold);

        // Assert: the cut line is as wide as its runs and stays between its neighbors
        Assert.Equal(cutLater.Runs.Sum(run => run.Width), cutLater.Bounds.Width, 0.001);
        Assert.True(cutLater.Bounds.X >= left.Bounds.Right - 0.01 && cutLater.Bounds.Right <= right.Bounds.X + 0.01);
    }

    /// <summary>
    ///     Proves that the entries of a text layer with spans are wrapped as one paragraph of runs in different styles (a line
    ///     can hold several), that a span keeps its panel color on the placed run, that fields inside and outside spans are
    ///     filled in, that the width of a line is the width of its runs, and that no line leaves the box.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TextLayerSpans_WrapMixedRuns()
    {
        // Arrange
        const string layer = """
            styles:
              note: {size: 10, color: "#202020"}
              spans:
                label: {bold: true}
                ph: {color: "#1F5FBF", italic: true, background: "#EEF3FB"}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - id: note
                    kind: text
                    style: note
                    box: {left: 72, width: 150, top: 72, height: 300}
                    text:
                      - "Alpha [beta gamma delta]{.ph} epsilon zeta eta theta iota kappa lambda"
                      - "Page [{page}]{.label} of {pages}"
            """;
        var theme = TableTestSupport.BindTheme(layer, out var diagnostics);

        // Act
        var layout = Lay(theme);
        var lines = layout.Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;

        // Assert
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("Alpha beta gamma delta epsilon zeta eta theta iota kappa lambda Page 1 of 1", string.Join(' ', lines.Select(line => line.Text)));
        Assert.All(lines, line => Assert.True(line.Bounds.Width <= 150.01, line.Text));
        Assert.All(lines, line => Assert.Equal(line.Runs.Sum(run => run.Width), line.Bounds.Width, 0.001));

        // Assert: the panel and color are on the runs of the span, in whatever lines it was wrapped over
        var tinted = lines.SelectMany(line => line.Runs).Where(run => run.Background is not null).ToList();
        Assert.Equal("beta gamma delta", string.Concat(tinted.Select(run => run.Text)).Trim().Replace("  ", " ", StringComparison.Ordinal));
        Assert.All(tinted, run => Assert.Equal((Rgb.FromHex("#1F5FBF"), true), (run.Color, run.Face.Italic)));
        Assert.Contains(lines, line => line.Runs.Count > 1);

        // Assert: the second entry is its own paragraph with the number in bold
        var last = lines[^1];
        Assert.Equal("Page 1 of 1", last.Text);
        Assert.Equal(["Page ", "1", " of 1"], last.Runs.Select(run => run.Text));
        Assert.Equal([false, true, false], last.Runs.Select(run => run.Face.Bold));
    }

    /// <summary>
    ///     Proves that a class that is not defined when the page is painted is drawn as the text around it and reported once
    ///     (PM0036, a warning), for a cell and for a text layer, however often it is used.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_SpanClassNotDefined_IsReportedAndDrawnPlain()
    {
        // Arrange: a theme that was bound with the classes and then lost them
        var theme = TableTestSupport.BindTheme(SpanTheme, out _);
        var broken = theme with { Spans = new Dictionary<string, SpanStyle>() };

        // Act
        var layout = Lay(broken, 2, ("docnumber", "HL-100"));

        // Assert
        var reports = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.SpanClassUnknown).ToList();
        Assert.Equal(["caps", "label", "ph"], reports.Select(d => System.Text.RegularExpressions.Regex.Match(d.Message, "'([^']+)'", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Groups[1].Value).Order());
        Assert.All(reports, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        var left = HeaderLines(layout.Pages[0])[0];
        Assert.Equal("Document: HL-100", left.Text);
        Assert.DoesNotContain(left.Runs, run => run.Face.Bold);
    }

    /// <summary>
    ///     Proves that a text layer entry whose class is not defined when the page is painted is drawn as its plain text (the
    ///     markers are not shown) and reported once (PM0036, a warning) with the name of the class, however often it is
    ///     used, and that the entries are laid out as before.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TextLayerUndefinedClass_IsReportedOnceAndDrawnPlain()
    {
        // Arrange: a theme that was bound with the class and then lost it
        const string layer = """
            styles:
              spans:
                ghost: {bold: true}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - id: note
                    kind: text
                    box: {left: 72, width: 300, top: 72, height: 300}
                    text:
                      - "Alpha [beta]{.ghost} gamma"
                      - "Again [delta]{.ghost}"
            """;
        var theme = TableTestSupport.BindTheme(layer, out var diagnostics);
        var broken = theme with { Spans = new Dictionary<string, SpanStyle>() };

        // Act
        var layout = Lay(broken);
        var lines = layout.Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;

        // Assert
        Assert.Empty(diagnostics);
        var report = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.SpanClassUnknown);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("'ghost'", report.Message, StringComparison.Ordinal);
        Assert.Equal(["Alpha beta gamma", "Again delta"], lines.Select(line => line.Text));
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.False(run.Face.Bold));
    }

    /// <summary>
    ///     Proves that the painters report a class that the theme does not define once for each class and layout, however
    ///     many cells, text layer entries, and pages ask for it (the report is made by the painter, not only by the removal
    ///     of repeated diagnostics at the end), that a class that the body text already reported is not reported again, that
    ///     another class is reported on its own, and that a new layout (after a reset) reports a class again.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_SpanClassNotDefined_IsReportedOncePerClassAndLayout()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(SpanTheme, out _) with { Spans = new Dictionary<string, SpanStyle>() };
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var reports = new List<Diagnostic>();
        var context = new FurnitureContext(theme, FontLibrary.Default, layouter, reports);
        var style = theme.Furniture.Text;
        var run = new RunStyle(FontLibrary.Default.Resolve(style.Family, style.Bold, style.Italic), style.Size, style.Color, false, false, null, null, TextTransform.None, style.LetterSpacing);
        var reportedByBody = layouter.ReportUnknownSpan("body", run, "doc.md", 7);

        // Act: the same class for two entries on three pages, a class of the body text, and another class
        var results = new List<RunStyle>();
        for (var page = 0; page < 3; page++)
        {
            results.Add(LayerPainters.SpanRun(run, "ghost", theme, context));
            results.Add(LayerPainters.SpanRun(run, "ghost", theme, context));
        }

        results.Add(LayerPainters.SpanRun(run, "body", theme, context));
        results.Add(LayerPainters.SpanRun(run, "other", theme, context));
        results.Add(LayerPainters.SpanRun(run, null, theme, context));
        var once = reports.Select(d => d.Message).ToList();
        layouter.Reset();
        reports.Clear();
        LayerPainters.SpanRun(run, "ghost", theme, context);

        // Assert
        Assert.Equal(run, reportedByBody);
        Assert.All(results, result => Assert.Equal(run, result));
        Assert.Equal(2, once.Count);
        Assert.Contains("'ghost'", once[0], StringComparison.Ordinal);
        Assert.Contains("'other'", once[1], StringComparison.Ordinal);
        var again = Assert.Single(reports);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.SpanClassUnknown), (again.Severity, again.Code));
        Assert.Contains("'ghost'", again.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the header and footer of a page template that has styles of its own are set with those styles: the
    ///     size and letter spacing of the cell style and the character style of a class that the template changes decide the
    ///     cells, with no report, and the larger text reserves more room at the top, while the same template without them
    ///     gives the cells of the theme and a higher body.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_ScopedTemplateStyles_DecideHeaderFooterCellsAndReservedHeight()
    {
        // Arrange
        const string slots = "    header: {all: {left: \"Orchard [Row]{.tint}\"}}\n    footer: {all: {left: \"Rev [A]{.tint}\"}}\n";
        const string head = "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n";
        const string global = "styles:\n  spans: {tint: {italic: true}}\n";
        var scoped = TableTestSupport.BindTheme(global + head + "    styles:\n      furn: {size: 50, letter-spacing: 2}\n      spans: {tint: {color: \"#1F5FBF\"}}\n" + slots, out var diagnostics);
        var plain = TableTestSupport.BindTheme(global + head + slots, out _);

        // Act
        var layout = Lay(scoped);
        var reference = Lay(plain);

        // Assert: the cells use the size and spacing of the template, and the class has the color of the template
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var header = HeaderLines(layout.Pages[0])[0];
        var footer = layout.Pages[0].Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Footer).OrderBy(item => item.Bounds.X).First();
        Assert.Equal("Orchard Row", header.Text);
        Assert.All(header.Runs.Concat(footer.Runs), run => Assert.Equal((50d, 2d), (run.Size, run.LetterSpacing)));
        Assert.Equal([false, true], header.Runs.Select(run => run.Face.Italic));
        Assert.Equal(Rgb.FromHex("#1F5FBF"), header.Runs[1].Color);
        Assert.Equal(Rgb.FromHex("#1F5FBF"), footer.Runs[1].Color);

        // Assert: the template without styles of its own sets the cells in the style of the theme, and the larger text of
        // the template reserves more room, so that the body starts lower
        var small = HeaderLines(reference.Pages[0])[0];
        Assert.NotEqual(Rgb.FromHex("#1F5FBF"), small.Runs[1].Color);
        Assert.True(header.Bounds.Height > small.Bounds.Height);
        Assert.True(ContentOf(layout.Pages[0])[0].Bounds.Y > ContentOf(reference.Pages[0])[0].Bounds.Y);
        Assert.DoesNotContain(reference.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Lays out a short part with a stacked signatories layer of three rows for each of three signers in a box of a stated
    ///     height at the top of the page.
    /// </summary>
    /// <param name="height">The height of the box in points, or <see langword="null"/> for a box that grows with its content.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayStackedLayer(double? height)
    {
        var box = height is { } h ? $"box: {{left: 72, width: 300, top: 100, height: {h.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}" : "box: {left: 72, width: 300, top: 100}";
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  layout: stacked\n  signer-gap: 10\n  groups: [{id: g, key: g, heading: Signers}]\n  rows: [\"{name}\", \"{role}\", \"{signature-line:20ch}\"]\n"
            + "page-templates:\n  default:\n    size: letter\n    " + Margins + "\n    layers:\n      - {id: sign, kind: signatories, " + box + "}\n",
            out var diagnostics);
        Assert.Empty(diagnostics);
        var people = Enumerable.Range(1, 3).Select(n => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Name {n}")), new KeyValuePair<string, MetaValue>("role", new MetaScalar($"Role {n}"))]));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Layers")).With("g", new MetaList(people));
        return Paginator.Paginate([new PartInput("a", 0, null, false, Doc(Para("Body text.")))], theme, FontLibrary.Default, metadata);
    }

    /// <summary>
    ///     Gets the text of the content lines of the first page that belong to the signatories layer (the lines in its box).
    /// </summary>
    private static List<string> LayerLines(PageLayout layout) =>
        [.. layout.Pages[0].Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Content && item.Bounds.Y >= 99 && item.Bounds.X >= 71).Select(item => item.Text)];

    /// <summary>
    ///     Gets the text of the content lines of a page after the first (a continuation page) in reading order.
    /// </summary>
    private static List<string> PageLines(PageLayout layout, int pageIndex) =>
        [.. ContentOf(layout.Pages[pageIndex]).Select(item => item.Text)];

    /// <summary>
    ///     Proves that a stacked signatories layer whose fixed-height box cannot hold every signer keeps the signers that fit
    ///     completely, with every row of each, and continues the next signer (not even its first rows, which would fit) and
    ///     those after it, whole, on a page that follows with the heading marked as continued and no report, and that a box
    ///     that grows with its content keeps every signer on one page.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_StackedBoxTooShort_ContinuesWholeSignerBlocksOnTheNextPage()
    {
        // Arrange: the second signer's name and role fit the box, the line below them does not
        var full = LayStackedLayer(null);
        var role2 = full.Pages[0].Items.OfType<PlacedText>().Single(item => item.Text == "Role 2");
        var height = role2.Bounds.Bottom - 100 + 0.5;

        // Act
        var layout = LayStackedLayer(height);

        // Assert: the box holds the heading and the first signer, and the page after it the other two, whole
        Assert.Equal(["Signers", "Name 1", "Role 1", "Name 2", "Role 2", "Name 3", "Role 3"], LayerLines(full));
        Assert.Single(full.Pages);
        Assert.Equal(["Signers", "Name 1", "Role 1"], LayerLines(layout));
        Assert.Equal(2, layout.Pages.Count);
        Assert.Equal(["Signers (continued)", "Name 2", "Role 2", "Name 3", "Role 3"], PageLines(layout, 1));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
    }

    /// <summary>
    ///     Proves that a stacked signatories layer whose fixed-height box cannot hold even the first signer draws nothing of
    ///     the layer on its own page (no heading, no part of a block), puts every signer on the page that follows without a
    ///     continued marker (nothing was shown before), and reports nothing.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_StackedBoxTooShortForOneBlock_ContinuesEverythingWithoutAMarker()
    {
        // Arrange: room for the heading and the name of the first signer only
        var full = LayStackedLayer(null);
        var name1 = full.Pages[0].Items.OfType<PlacedText>().Single(item => item.Text == "Name 1");

        // Act
        var layout = LayStackedLayer(name1.Bounds.Bottom - 100 + 0.5);

        // Assert
        Assert.Empty(LayerLines(layout));
        Assert.Contains(layout.Pages[0].Items.OfType<PlacedText>(), item => item.Text == "Body text.");
        Assert.Equal(["Signers", "Name 1", "Role 1", "Name 2", "Role 2", "Name 3", "Role 3"], PageLines(layout, 1));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
    }

    /// <summary>
    ///     Proves that a header with no span is placed exactly as before when the theme defines character styles that it does
    ///     not use: the same items, one run for each line, and no report.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_UnusedSpans_PlaceTheHeaderAsBefore()
    {
        // Arrange
        const string header = "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    header:\n      all: {left: \"Orchard {docnumber} [draft]\", center: \"{{braces}}\", right: \"Page {page}\"}\n";
        var plain = TableTestSupport.BindTheme(header, out _);
        var defined = TableTestSupport.BindTheme("styles:\n  spans: {label: {bold: true, letter-spacing: 1pt}}\n" + header, out var diagnostics);

        // Act
        var before = Lay(plain, 1, ("docnumber", "HL-100")).Pages[0].Items;
        var layout = Lay(defined, 1, ("docnumber", "HL-100"));
        var after = layout.Pages[0].Items;

        // Assert
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(before.Count, after.Count);
        Assert.Equal(before.OfType<PlacedText>().Select(item => (item.Bounds, item.Text, item.Runs.Count)), after.OfType<PlacedText>().Select(item => (item.Bounds, item.Text, item.Runs.Count)));
        Assert.All(after.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header), item => Assert.Single(item.Runs));
    }

    /// <summary>
    ///     Proves that a theme that writes the defaults of the new keys (no letter spacing, the three-point gap of the rule)
    ///     lays out every item of a header exactly as a theme that writes none of them.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_LetterSpacingAndContentGapDefaults_AreIdenticalToNoKeys()
    {
        // Arrange
        const string row = "      odd: {left: L, center: C, right: R}\n";
        var plain = HeaderPage(row);
        var restated = HeaderPage(row, "{style: single, color: \"#444444\", thickness: 1pt, content-gap: 3pt}");

        // Act
        var before = plain.Items.Select(item => (item.GetType(), item.Bounds)).ToList();
        var after = restated.Items.Select(item => (item.GetType(), item.Bounds)).ToList();

        // Assert
        Assert.NotEmpty(before);
        Assert.Equal(before, after);
        Assert.All(restated.Items.OfType<PlacedText>().SelectMany(item => item.Runs), run => Assert.Equal(0, run.LetterSpacing));
    }

    /// <summary>
    ///     The theme of the small capitals scenarios: small capitals in the furniture style and in a layer style of their own,
    ///     a header with a text in each cell, and one class that resets the variant.
    /// </summary>
    private const string CapsTheme = """
        styles:
          furn: {size: 10, font-variant: small-caps}
          note: {size: 10, font-variant: small-caps, small-caps-size: 60%}
          spans:
            label: {bold: true}
            plain: {font-variant: normal}
        page-templates:
          default:
            size: letter
            margins: {top: 72, bottom: 72, left: 72, right: 72}
            header:
              all:
                left: "Harbor Row {docnumber}"
                center: "[Tag ]{.label}note [Fine]{.plain} end"
                right: "p. {page}"
        """;

    /// <summary>
    ///     Proves that the cells of a header whose style is small capitals are placed as several runs: the capitals at the small
    ///     size and everything else at the full size, each run as wide as its text at its own size, the runs following each
    ///     other without a gap, the line as wide as its runs, and the right cell still ending at the right edge. A span that
    ///     resets the variant draws its text as written, and the weight of a span goes to both sizes.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_HeaderCellsWithSmallCaps_PlaceSeveralRunsAtTheirOwnSizes()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(CapsTheme, out var diagnostics);

        // Act
        var layout = Lay(theme, 1, ("docnumber", "hl-100"));
        var lines = HeaderLines(layout.Pages[0]);

        // Assert
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(["HARBOR ROW HL-100", "TAG NOTE Fine END", "P. 1"], lines.Select(line => line.Text));

        // Assert: the left cell is the capitals at 8 points between the pieces at 10, in order, with no gap
        var left = lines[0];
        Assert.Equal(["H", "ARBOR", " R", "OW", " ", "HL", "-100"], left.Runs.Select(run => run.Text));
        Assert.Equal([10d, 8, 10, 8, 10, 8, 10], left.Runs.Select(run => run.Size));
        Assert.All(left.Runs, run => Assert.Equal(run.Face.Measure(run.Text, run.Size), run.Width, 9));
        for (var i = 1; i < left.Runs.Count; i++)
        {
            Assert.Equal(left.Runs[i - 1].X + left.Runs[i - 1].Width, left.Runs[i].X, 6);
        }

        Assert.Equal(left.Runs.Sum(run => run.Width), left.Bounds.Width, 6);
        Assert.Equal(72, left.Bounds.X, 6);

        // Assert: the middle cell has the bold label in both sizes, the capitals of the plain text, and the span that resets
        var middle = lines[1];
        Assert.Equal(["T", "AG", " ", "NOTE", " ", "Fine", " ", "END"], middle.Runs.Select(run => run.Text));
        Assert.Equal([10d, 8, 10, 8, 10, 10, 10, 8], middle.Runs.Select(run => run.Size));
        Assert.Equal([true, true, true, false, false, false, false, false], middle.Runs.Select(run => run.Face.Bold));
        Assert.Equal(306, middle.Bounds.X + (middle.Bounds.Width / 2), 0.01);

        // Assert: the right cell ends at the frame
        var right = lines[2];
        Assert.Equal(["P", ". 1"], right.Runs.Select(run => run.Text));
        Assert.Equal(540, right.Bounds.Right, 0.01);
    }

    /// <summary>
    ///     Proves that a footer cell whose style is small capitals is made the same way as a header cell, with the variant
    ///     taken from the style of the cell, and that a cell without the variant is one run as before.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_FooterCellWithSmallCaps_SplitsAndPlainFooterStaysOneRun()
    {
        // Arrange
        const string template = "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    footer:\n      all: {center: \"Pear tree {page}\"}\n";
        var caps = TableTestSupport.BindTheme("styles:\n  furn: {size: 10, font-variant: small-caps, small-caps-size: 0.7em}\n" + template, out _);
        var plain = TableTestSupport.BindTheme(template, out _);

        // Act
        var split = Lay(caps).Pages[0].Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Footer);
        var whole = Lay(plain).Pages[0].Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Footer);

        // Assert
        Assert.Equal("PEAR TREE 1", split.Text);
        Assert.Equal(["P", "EAR", " ", "TREE", " 1"], split.Runs.Select(run => run.Text));
        Assert.Equal([10d, 7, 10, 7, 10], split.Runs.Select(run => run.Size));
        Assert.Equal(split.Runs.Sum(run => run.Width), split.Bounds.Width, 6);
        Assert.Equal(306, split.Bounds.X + (split.Bounds.Width / 2), 0.01);
        Assert.Single(whole.Runs);
        Assert.Equal("Pear tree 1", whole.Text);
    }

    /// <summary>
    ///     Proves that a cell of several segments that is too long for its cell (small capitals make segments of one text) is
    ///     cut from the end across its segments, that the ellipsis takes the style (and the small size) of the last segment
    ///     that is kept, that the full-size first segment stays, and that the line is as wide as its runs and stays between its
    ///     neighbors.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_HeaderCellWithSmallCapsTooLong_IsCutAcrossItsSegmentsWithAnEllipsis()
    {
        // Arrange: a capital and lower case letters make a segment at 10 points and one at 8
        var theme = TableTestSupport.BindTheme(CapsTheme.Replace("[Tag ]{.label}note [Fine]{.plain} end", "A" + new string('x', 120), StringComparison.Ordinal), out var diagnostics);

        // Act
        var lines = HeaderLines(Lay(theme, 1, ("docnumber", "hl-100")).Pages[0]);
        var cut = lines[1];

        // Assert
        Assert.Empty(diagnostics);
        Assert.EndsWith("\u2026", cut.Text, StringComparison.Ordinal);
        Assert.Equal(2, cut.Runs.Count);
        Assert.Equal(("A", 10d), (cut.Runs[0].Text, cut.Runs[0].Size));
        Assert.Equal(8, cut.Runs[1].Size);
        Assert.StartsWith("XXXX", cut.Runs[1].Text, StringComparison.Ordinal);
        Assert.EndsWith("X\u2026", cut.Runs[1].Text, StringComparison.Ordinal);
        Assert.True(cut.Runs[1].Text.Length < 120);
        Assert.Equal(cut.Runs.Sum(run => run.Width), cut.Bounds.Width, 6);
        Assert.True(cut.Bounds.X >= lines[0].Bounds.Right - 0.01 && cut.Bounds.Right <= lines[2].Bounds.X + 0.01);
    }

    /// <summary>
    ///     Proves that the lines of a text layer whose style is small capitals are wrapped by the width of their pieces (the
    ///     capitals at the small size, the capital letters at the full size), that no line is wider than the box, that every
    ///     run is as wide as its text at its size, and that the text of the lines is the text with its lower case letters
    ///     as capitals.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_TextLayerWithSmallCaps_WrapsByTheWidthOfThePieces()
    {
        // Arrange
        const string layer = "styles:\n  note: {size: 10, font-variant: small-caps, small-caps-size: 60%}\npage-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    layers:\n      - id: note\n        kind: text\n        box: {left: 72, width: 150, top: 72, height: 300}\n        text: [{text: \"alpha Beta gamma delta epsilon zeta eta theta iota kappa lambda\", style: note}]\n";
        var theme = TableTestSupport.BindTheme(layer, out var diagnostics);
        var plain = TableTestSupport.BindTheme(layer.Replace("font-variant: small-caps, small-caps-size: 60%", "font-variant: normal", StringComparison.Ordinal), out _);

        // Act
        var lines = Lay(theme).Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;
        var normal = Lay(plain).Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;

        // Assert: the capitals are drawn at 6 points and only the capital letter at 10
        Assert.Empty(diagnostics);
        Assert.Equal("ALPHA BETA GAMMA DELTA EPSILON ZETA ETA THETA IOTA KAPPA LAMBDA", string.Join(' ', lines.Select(line => line.Text)));
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.Contains(run.Size, new[] { 10d, 6d }));
        Assert.Contains(lines.SelectMany(line => line.Runs), run => Math.Abs(run.Size - 6) < 1e-9);
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.Equal(run.Face.Measure(run.Text, run.Size), run.Width, 9));

        // Assert: every line fits the box and is as wide as its runs, and the words stay whole
        Assert.All(lines, line => Assert.True(line.Bounds.Width <= 150.01, line.Text));
        Assert.All(lines, line => Assert.Equal(line.Runs.Sum(run => run.Width), line.Bounds.Width, 6));
        Assert.All(lines, line => Assert.Equal(line.Text.Trim(), line.Text));
        Assert.True(lines.Count <= normal.Count);
        Assert.All(normal.SelectMany(line => line.Runs), run => Assert.Equal(10, run.Size));
    }

    // ----- layers that are placed against other layers (issue 61) -----

    private const string Anchor = """
                  - {id: low, kind: rect, fill: "#334455", box: {left: 72, right: 72, bottom: {above: mid, gap: 4pt}, height: 5}}
                  - {id: mid, kind: rect, fill: "#223344", box: {left: 72, right: 72, top: {below: note, gap: 10pt}, height: 20}}
                  - {id: note, kind: text, text: [Hello], background: "#EEEEEE", box: {left: 72, right: 72, top: 100}}
            """;

    /// <summary>
    ///     Proves that a layer follows the actual edge of the layer it is placed against, whatever the order of the layers: a
    ///     text layer that is as tall as its text, a rectangle 10 points below it, and a rectangle 4 points above that.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_LayerRelativeEdges_FollowTheActualEdgeOfTheOtherLayer()
    {
        // Arrange
        var theme = ThemeWithLayers(Anchor);

        // Act
        var layout = Lay(theme);
        var shapes = Shapes(layout.Pages[0]);

        // Assert: the layers are painted in their own order (low, mid, note)
        Assert.Empty(layout.Diagnostics);
        var note = shapes[2].Bounds;
        Assert.Equal(100, note.Y);
        Assert.True(note.Height is > 5 and < 30, $"the note is as tall as its text: {note.Height}");
        Assert.Equal(new Area(72, note.Bottom + 10, 468, 20), shapes[1].Bounds);
        Assert.Equal(shapes[1].Bounds.Y - 4, shapes[0].Bounds.Bottom, 0.001);
        Assert.Equal(5, shapes[0].Bounds.Height, 0.001);
    }

    /// <summary>
    ///     Proves that a layer that is not drawn on the page (restricted to the other side) is a box without height at its
    ///     own anchor edge, so the layer that is placed against it sits there, and that a reference in a box that is
    ///     positioned in the content is the same place.
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_LayerRelativeEdges_HiddenTargetIsAZeroHeightBoxAtItsAnchor()
    {
        // Arrange
        var theme = ThemeWithLayers("""
                  - {id: note, kind: text, text: [Hello], on: verso, box: {left: 72, right: 72, top: 100}}
                  - {id: page, kind: rect, fill: "#223344", box: {left: 72, right: 72, top: {below: note, gap: 10pt}, height: 20}}
                  - {id: frame, kind: rect, fill: "#223344", box: {of: content, left: 0, right: 0, top: {below: note, gap: 10pt}, height: 20}}
            """);

        // Act
        var shapes = Shapes(Lay(theme).Pages[0]);

        // Assert: recto page; the note is hidden, so both rectangles start at 100 + 10
        Assert.Equal(2, shapes.Count);
        Assert.Equal(110, shapes[0].Bounds.Y, 0.001);
        Assert.Equal(110, shapes[1].Bounds.Y, 0.001);
        Assert.Equal(72, shapes[1].Bounds.X, 0.001);
    }

    /// <summary>
    ///     Proves that a template that a theme object (not a theme file) has with layers that are placed against each other in
    ///     a circle, against themselves, or against a layer that is not there, is reported as an error and laid out as if the
    ///     edge was not written (the binder refuses the same theme file earlier).
    /// </summary>
    [Fact]
    public void PageLayerPainter_Paint_HandBuiltBadReferences_AreReportedAndIgnored()
    {
        // Arrange: the layers are made without the binder, which would refuse them
        var theme = ThemeWithLayers("""
                  - {id: placeholder, kind: rect, fill: "#223344", box: {left: 0, top: 0, width: 10, height: 10}}
            """);
        var template = theme.Templates["default"];
        static EdgeBox Box(LayerEdge? top, LayerEdge? bottom) => new(BoxReference.Page, Length.Points(72), Length.Points(72), null, null, null, Length.Points(10)) { TopEdge = top, BottomEdge = bottom };
        static RectLayer Rect(string id, Box box) => new(id, LayerZ.Under, null, null, 1, box, new Rgb(1, 2, 3), null, 0, 0);
        var layers = new Layer[]
        {
            Rect("a", Box(new LayerEdge("b", Length.Zero), null)),
            Rect("b", Box(null, new LayerEdge("a", Length.Zero))),
            Rect("c", Box(new LayerEdge("c", Length.Zero), null)),
            Rect("d", Box(new LayerEdge("ghost", Length.Zero), null))
        };
        var cyclic = theme with { Templates = new Dictionary<string, PageTemplate> { ["default"] = template with { Layers = layers } } };

        // Act
        var layout = Lay(cyclic);

        // Assert: one error for each of the three problems, the page still has its four rectangles
        var errors = layout.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.ProjectFileProblem).Select(d => d.Message).Distinct().ToList();
        Assert.Contains(errors, message => message.Contains("a -> b -> a", StringComparison.Ordinal));
        Assert.Contains(errors, message => message.Contains("against itself", StringComparison.Ordinal));
        Assert.Contains(errors, message => message.Contains("'ghost'", StringComparison.Ordinal));
        Assert.Equal(4, Shapes(layout.Pages[0]).Count);
    }
}
