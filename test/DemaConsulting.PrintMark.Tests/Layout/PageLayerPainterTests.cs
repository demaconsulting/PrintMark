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

    private static IReadOnlyList<PlacedShape> Shapes(Page page) => page.Items.OfType<PlacedShape>().ToList();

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
}
