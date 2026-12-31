using System.Globalization;
using System.Text;
using System.Xml.Linq;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the filter on an element in the SVG translator: the element alone is drawn as pixels by the rasterizer that the
///     caller supplied (here a recording fake), clipped to its filter region, and placed in the drawing as an image by the
///     transform of the element while the rest of the picture stays vector; the stand-alone SVG that the rasterizer is given
///     (the region as its view box, the definitions, the inherited properties, no style sheet); the limits on the number and
///     the pixels of the elements; and every filter that still returns a reason.
/// </summary>
public class SvgTranslatorFilterRasterTests
{
    private const string Shadow = "<defs><filter id=\"s\"><feDropShadow dx=\"3\" dy=\"3\" stdDeviation=\"2\"/></filter></defs>";

    /// <summary>
    ///     The file of the issue: a drop shadow on a rounded rectangle.
    /// </summary>
    private const string IssueFile = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"80\" viewBox=\"0 0 240 80\"><defs><filter id=\"s\"><feDropShadow dx=\"3\" dy=\"3\" stdDeviation=\"2\"/></filter></defs><rect x=\"20\" y=\"10\" width=\"160\" height=\"50\" rx=\"8\" fill=\"#eef\" stroke=\"#336\" filter=\"url(#s)\"/></svg>";

    private static readonly XNamespace Ns = "http://www.w3.org/2000/svg";

    private static string Svg(string body, string attributes = "") => SvgTestKit.Svg(body, attributes);

    /// <summary>
    ///     A rasterizer that records what it was asked for and answers with a one pixel image (or a refusal).
    /// </summary>
    private sealed class Recorder(string? refusal = null)
    {
        private static readonly PdfImage Pixel = PdfImage.FromPixels([1, 2, 3, 4], 1, 1, PdfPixelFormat.Rgba32);

        public List<SvgElementRaster> Requests { get; } = [];

        public SvgElementRasterizer Rasterizer => Draw;

        private PdfImage? Draw(SvgElementRaster request, out string problem)
        {
            Requests.Add(request);
            problem = refusal ?? string.Empty;
            return refusal is null ? Pixel : null;
        }
    }

    private static VectorDrawing Translate(string svg, Recorder recorder, int width = 200, int height = 100, int maxOperations = SvgTranslator.DefaultMaxOperations, SvgPlacement? placement = null)
    {
        var translated = SvgTranslator.TryTranslate(svg, width, height, SvgTestKit.Fonts, maxOperations, out var drawing, out var reason, placement, recorder.Rasterizer);
        Assert.True(translated, reason);
        return drawing!;
    }

    private static string Refused(string svg, Recorder recorder, int width = 200, int height = 100)
    {
        var translated = SvgTranslator.TryTranslate(svg, width, height, SvgTestKit.Fonts, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason, null, recorder.Rasterizer);
        Assert.False(translated);
        Assert.Null(drawing);
        Assert.NotEmpty(reason);
        return reason;
    }

    private static XElement Parse(SvgElementRaster request) => XDocument.Parse(request.Svg).Root!;

    private static double[] ViewBox(XElement root) =>
        [.. ((string)root.Attribute("viewBox")!).Split(' ').Select(part => double.Parse(part, CultureInfo.InvariantCulture))];

    private static VectorImage OnlyImage(VectorDrawing drawing) => Assert.IsType<VectorImage>(Assert.Single(drawing.Ops));

    private static void AssertPlaced(VectorImage image, params double[] expected) =>
        SvgTestKit.AssertNumbers(expected, [image.A, image.B, image.C, image.D, image.E, image.F], 1e-9);

    // ----- the file of the issue -----

    /// <summary>
    ///     Proves that the file of the issue is a drawing: one image placed over the filter region (ten percent beyond the box on
    ///     each side), at four times the size of the drawing in pixels, and no reason that would make the picture pixels.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_IssueFilterFile_OneImageOverTheFilterRegion()
    {
        // Arrange
        var recorder = new Recorder();

        // Act
        var drawing = Translate(IssueFile, recorder, 240, 80);

        // Assert: the box is (20, 10, 160, 50), so the region is (4, 5, 192, 60)
        var image = OnlyImage(drawing);
        AssertPlaced(image, 192, 0, 0, 60, 4, 5);
        Assert.Equal(1, image.Opacity);
        var request = Assert.Single(recorder.Requests);
        Assert.Equal((768, 240, "rect"), (request.PixelWidth, request.PixelHeight, request.Element));
    }

    /// <summary>
    ///     Proves that the stand-alone SVG of the element is the region as its view box at the size of the image, with the
    ///     definitions and the element with its filter, in the coordinates of the element, and nothing the translator applies
    ///     itself.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_IssueFilterFile_StandAloneSvgHasTheRegionTheDefinitionsAndTheElement()
    {
        // Arrange
        var recorder = new Recorder();

        // Act
        Translate(IssueFile, recorder, 240, 80);

        // Assert
        var root = Parse(Assert.Single(recorder.Requests));
        Assert.Equal([4.0, 5.0, 192.0, 60.0], ViewBox(root));
        Assert.Equal(("768", "240", "none"), (root.Attribute("width")!.Value, root.Attribute("height")!.Value, root.Attribute("preserveAspectRatio")!.Value));
        var filter = Assert.Single(root.Element(Ns + "defs")!.Elements(Ns + "filter"));
        Assert.Equal("s", (string?)filter.Attribute("id"));
        Assert.Equal("feDropShadow", Assert.Single(filter.Elements()).Name.LocalName);
        var rect = root.Element(Ns + "g")!.Element(Ns + "rect")!;
        Assert.Equal("url(#s)", (string?)rect.Attribute("filter"));
        Assert.Equal(("20", "10", "160", "50", "8"), ((string?)rect.Attribute("x"), (string?)rect.Attribute("y"), (string?)rect.Attribute("width"), (string?)rect.Attribute("height"), (string?)rect.Attribute("rx")));
        Assert.Null(rect.Attribute("transform"));
        Assert.Null(rect.Attribute("clip-path"));
        Assert.Null(rect.Attribute("opacity"));
    }

    /// <summary>
    ///     Proves that the shape is replaced by the image (a filter may change or remove what it is given, so the shape is not
    ///     drawn under it as well) and that the rest of the picture stays vector, in order.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_RestOfThePictureStaysVectorAroundTheImage()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<rect width=\"200\" height=\"100\" fill=\"#fff\"/><rect x=\"20\" y=\"10\" width=\"60\" height=\"30\" filter=\"url(#s)\"/><text x=\"5\" y=\"90\">After</text>");

        // Act
        var drawing = Translate(svg, recorder);

        // Assert
        Assert.Equal(["VectorPath", "VectorImage", "VectorText"], drawing.Ops.Select(op => op.GetType().Name));
    }

    // ----- the region -----

    /// <summary>
    ///     Proves every way of writing the region: fractions of the box, percentages, the initial region, and the units of the
    ///     picture (numbers and percentages of the viewport).
    /// </summary>
    /// <param name="filter">The attributes of the filter.</param>
    /// <param name="x">The expected left edge of the region.</param>
    /// <param name="y">The expected top edge.</param>
    /// <param name="width">The expected width.</param>
    /// <param name="height">The expected height.</param>
    [Theory]
    [InlineData("", 10.0, 25.0, 120.0, 60.0)]
    [InlineData(" x=\"0\" y=\"0\" width=\"1\" height=\"1\"", 20.0, 30.0, 100.0, 50.0)]
    [InlineData(" x=\"-0.5\" y=\"-1\" width=\"2\" height=\"3\"", -30.0, -20.0, 200.0, 150.0)]
    [InlineData(" x=\"-10%\" y=\"-20%\" width=\"150%\" height=\"140%\"", 10.0, 20.0, 150.0, 70.0)]
    [InlineData(" filterUnits=\"userSpaceOnUse\" x=\"5\" y=\"6\" width=\"70\" height=\"80\"", 5.0, 6.0, 70.0, 80.0)]
    [InlineData(" filterUnits=\"userSpaceOnUse\" x=\"10%\" y=\"20%\" width=\"50%\" height=\"50%\"", 20.0, 20.0, 100.0, 50.0)]
    [InlineData(" filterUnits=\"userSpaceOnUse\"", -20.0, -10.0, 240.0, 120.0)]
    [InlineData(" filterUnits=\"objectBoundingBox\" x=\"0.1\"", 30.0, 25.0, 120.0, 60.0)]
    public void SvgTranslator_TryTranslate_Filter_Region_IsTheBoxWithTheFractionsOrTheUnitsOfThePicture(string filter, double x, double y, double width, double height)
    {
        // Arrange: a box of (20, 30, 100, 50) in a picture of 200 by 100
        var recorder = new Recorder();
        var svg = Svg($"<defs><filter id=\"f\"{filter}><feOffset dx=\"1\"/></filter></defs><rect x=\"20\" y=\"30\" width=\"100\" height=\"50\" filter=\"url(#f)\"/>");

        // Act
        var image = OnlyImage(Translate(svg, recorder));

        // Assert
        AssertPlaced(image, width, 0, 0, height, x, y);
        Assert.Equal([x, y, width, height], ViewBox(Parse(Assert.Single(recorder.Requests))));
    }

    /// <summary>
    ///     Proves that a filter with a region that has no size, a filter on a shape that has no width or height (a horizontal
    ///     line has no bounding box to take a fraction of), and an element under a transform that squashes it draw nothing, and
    ///     the rasterizer is not asked.
    /// </summary>
    /// <param name="body">The content.</param>
    [Theory]
    [InlineData("<defs><filter id=\"f\" width=\"0\"><feOffset/></filter></defs><rect width=\"9\" height=\"9\" filter=\"url(#f)\"/>")]
    [InlineData("<defs><filter id=\"f\" height=\"-1\"><feOffset/></filter></defs><rect width=\"9\" height=\"9\" filter=\"url(#f)\"/>")]
    [InlineData("<defs><filter id=\"f\" filterUnits=\"userSpaceOnUse\" width=\"0\"><feOffset/></filter></defs><rect width=\"9\" height=\"9\" filter=\"url(#f)\"/>")]
    [InlineData("<defs><filter id=\"f\"><feOffset/></filter></defs><line x2=\"50\" stroke=\"#000\" filter=\"url(#f)\"/>")]
    [InlineData("<defs><filter id=\"f\"><feOffset/></filter></defs><g filter=\"url(#f)\"/>")]
    [InlineData("<defs><filter id=\"f\"><feOffset/></filter></defs><rect width=\"9\" height=\"9\" transform=\"scale(0 1)\" filter=\"url(#f)\"/>")]
    [InlineData("<defs><filter id=\"f\"><feOffset/></filter></defs><rect width=\"0\" height=\"9\" filter=\"url(#f)\"/>")]
    public void SvgTranslator_TryTranslate_Filter_NothingToDraw_NoImageAndNoRequest(string body)
    {
        // Arrange
        var recorder = new Recorder();

        // Act
        var drawing = Translate(Svg(body), recorder);

        // Assert
        Assert.Empty(drawing.Ops);
        Assert.Empty(recorder.Requests);
    }

    // ----- what the element is -----

    /// <summary>
    ///     Proves that a filter on a group takes the bounding box of what the group draws: the union of its shapes with their own
    ///     transforms, and the box of the text from the ascent to the descent of its face.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_Group_BoundingBoxIsTheUnionOfWhatItDraws()
    {
        // Arrange: a rectangle (10, 10, 20, 10), a circle moved by (50, 0), and text whose box is its advance by ascent and descent
        var recorder = new Recorder();
        var face = SvgTestKit.Fonts.ResolveList("sans-serif", false, false);
        var svg = Svg($"{Shadow}<g filter=\"url(#s)\"><rect x=\"10\" y=\"10\" width=\"20\" height=\"10\"/><circle cx=\"10\" cy=\"10\" r=\"5\" transform=\"translate(50 0)\"/><text x=\"20\" y=\"60\" font-size=\"10\">Hi</text></g>");

        // Act
        var image = OnlyImage(Translate(svg, recorder));

        // Assert: the box spans x from 10 to 65 and y from 5 to the descent of the text; the default region is a tenth beyond
        var left = 10.0;
        var right = 65.0;
        var top = 5.0;
        var bottom = 60 + face.Descent(10);
        var width = right - left;
        var height = bottom - top;
        AssertPlaced(image, 1.2 * width, 0, 0, 1.2 * height, left - (0.1 * width), top - (0.1 * height));
        Assert.Equal("g", Assert.Single(recorder.Requests).Element);
    }

    /// <summary>
    ///     Proves that a filter on text is drawn as pixels when it is not the flat background (a blur), with the box of the text.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_TextWithBlur_BoxOfTheText()
    {
        // Arrange
        var recorder = new Recorder();
        var face = SvgTestKit.Fonts.ResolveList("sans-serif", false, false);
        var svg = Svg("<defs><filter id=\"b\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"><feGaussianBlur stdDeviation=\"1\"/></filter></defs><text x=\"20\" y=\"40\" font-size=\"16\" filter=\"url(#b)\">Blur</text>");

        // Act
        var image = OnlyImage(Translate(svg, recorder));

        // Assert
        AssertPlaced(image, face.MeasureUnkerned("Blur", 16), 0, 0, face.Ascent(16) + face.Descent(16), 20, 40 - face.Ascent(16));
        Assert.Equal("text", Assert.Single(recorder.Requests).Element);
    }

    /// <summary>
    ///     Proves that the flat background of text (a flood and the source over it) stays vector, with no request to the
    ///     rasterizer, though one is supplied, and that the same text with an opacity or turned (which a box cannot show exactly)
    ///     is drawn as pixels instead of refused.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_FlatBackground_StaysVectorUnlessTurnedOrFaded()
    {
        // Arrange
        const string label = "<defs><filter id=\"bg\" x=\"-0.05\" y=\"-0.05\" width=\"1.1\" height=\"1.1\"><feFlood flood-color=\"#fff\"/><feComposite in=\"SourceGraphic\" operator=\"over\"/></filter></defs>";
        var plain = new Recorder();
        var faded = new Recorder();
        var turned = new Recorder();

        // Act
        var vector = Translate(Svg($"{label}<text x=\"20\" y=\"50\" filter=\"url(#bg)\">Hi</text>"), plain);
        var fadedDrawing = Translate(Svg($"{label}<text x=\"20\" y=\"50\" opacity=\"0.5\" filter=\"url(#bg)\">Hi</text>"), faded);
        var turnedDrawing = Translate(Svg($"{label}<text x=\"20\" y=\"50\" transform=\"rotate(10)\" filter=\"url(#bg)\">Hi</text>"), turned);

        // Assert
        Assert.Equal(["VectorPath", "VectorText"], vector.Ops.Select(op => op.GetType().Name));
        Assert.Empty(plain.Requests);
        Assert.Equal(0.5, OnlyImage(fadedDrawing).Opacity);
        Assert.Single(faded.Requests);
        Assert.IsType<VectorImage>(Assert.Single(turnedDrawing.Ops));
        Assert.Single(turned.Requests);
    }

    /// <summary>
    ///     Proves that a filter on an image element takes the box of the image, and that a filter on every kind of shape is
    ///     drawn.
    /// </summary>
    /// <param name="shape">The shape.</param>
    [Theory]
    [InlineData("<rect x=\"20\" y=\"10\" width=\"60\" height=\"30\"")]
    [InlineData("<circle cx=\"50\" cy=\"25\" r=\"30\"")]
    [InlineData("<ellipse cx=\"50\" cy=\"25\" rx=\"30\" ry=\"20\"")]
    [InlineData("<line x1=\"10\" y1=\"10\" x2=\"90\" y2=\"60\" stroke=\"#000\"")]
    [InlineData("<polyline points=\"10,10 60,10 60,60\" fill=\"none\" stroke=\"#000\"")]
    [InlineData("<polygon points=\"10,10 60,10 60,60\"")]
    [InlineData("<path d=\"M10 10 C 30 0 50 0 70 10 L 70 40 Z\"")]
    public void SvgTranslator_TryTranslate_Filter_EveryShape_IsOneImageNamedForTheElement(string shape)
    {
        // Arrange
        var recorder = new Recorder();

        // Act
        var drawing = Translate(Svg($"{Shadow}{shape} filter=\"url(#s)\"/>"), recorder);

        // Assert
        Assert.IsType<VectorImage>(Assert.Single(drawing.Ops));
        Assert.Equal(shape.Split(' ')[0][1..], Assert.Single(recorder.Requests).Element);
    }

    /// <summary>
    ///     Proves that a filter on an image element is drawn as pixels with the box of the image.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_ImageElement_BoxOfTheImage()
    {
        // Arrange
        var recorder = new Recorder();
        var png = SvgTestKit.DataUri(TestImages.Png(40, 20, 30, 120, 200), "image/png");
        var svg = Svg($"{Shadow}<image href=\"{png}\" x=\"10\" y=\"20\" width=\"80\" height=\"40\" filter=\"url(#s)\"/>");

        // Act
        var drawing = Translate(svg, recorder);

        // Assert: the box is (10, 20, 80, 40); the default region is a tenth beyond
        var image = Assert.IsType<VectorImage>(Assert.Single(drawing.Ops));
        AssertPlaced(image, 96, 0, 0, 48, 2, 16);
        Assert.Contains("data:image/png;base64,", Assert.Single(recorder.Requests).Svg, StringComparison.Ordinal);
    }

    // ----- transform, opacity, clip -----

    /// <summary>
    ///     Proves that the image is placed by the transform of the element (scale, rotation, skew, and the transform of the
    ///     groups around it), that the resolution follows the scale, and that the element is copied without its transform.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_Transform_ImageIsPlacedByTheMatrixAndTheResolutionFollowsTheScale()
    {
        // Arrange: a group scaled by 2 around an element moved by (5, 5) and turned by a quarter
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<g transform=\"scale(2)\"><rect x=\"0\" y=\"0\" width=\"10\" height=\"10\" transform=\"translate(5 5) rotate(90)\" filter=\"url(#s)\"/></g>");

        // Act
        var image = OnlyImage(Translate(svg, recorder));

        // Assert: the region is (-1, -1, 12, 12) in the coordinates of the element; the matrix is scale(2) translate(5 5) rotate(90),
        // which is (0, 2, -2, 0, 10, 10), and the longer side of the unit square after it is 2, so 8 pixels for a unit
        var request = Assert.Single(recorder.Requests);
        Assert.Equal((96, 96), (request.PixelWidth, request.PixelHeight));
        AssertPlaced(image, 0, 24, -24, 0, 12, 8);
        var root = Parse(request);
        Assert.Equal([-1.0, -1.0, 12.0, 12.0], ViewBox(root));
        Assert.Null(root.Descendants(Ns + "rect").Single().Attribute("transform"));
    }

    /// <summary>
    ///     Proves that a skew and an uneven scale place the image too (the image matrix is the whole transform of the element),
    ///     and the resolution is that of the longer side of the unit square after the transform.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_UnevenScale_ResolutionOfTheLongerSide()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<rect width=\"10\" height=\"10\" transform=\"scale(3 1) skewX(20)\" filter=\"url(#s)\"/>");

        // Act
        var image = OnlyImage(Translate(svg, recorder));

        // Assert: the longer side of the unit square after scale(3 1) skewX(20) is 3 (the x axis), so 12 pixels for a unit
        var request = Assert.Single(recorder.Requests);
        Assert.Equal((12 * 12, 12 * 12), (request.PixelWidth, request.PixelHeight));
        Assert.Equal(3 * 12, image.A, 9);
    }

    /// <summary>
    ///     Proves that the opacity of the element is the opacity of the image (applied after the filter, as SVG says), and that
    ///     the copy has no opacity.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_Opacity_IsTheOpacityOfTheImage()
    {
        // Arrange
        var recorder = new Recorder();

        // Act
        var image = OnlyImage(Translate(Svg($"{Shadow}<rect width=\"10\" height=\"10\" opacity=\"0.4\" filter=\"url(#s)\"/>"), recorder));

        // Assert
        Assert.Equal(0.4, image.Opacity, 9);
        Assert.Null(Parse(Assert.Single(recorder.Requests)).Descendants(Ns + "rect").Single().Attribute("opacity"));
    }

    /// <summary>
    ///     Proves that an element that is fully transparent draws nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_ZeroOpacity_NothingAndNoRequest()
    {
        // Arrange
        var recorder = new Recorder();

        // Act
        var drawing = Translate(Svg($"{Shadow}<rect width=\"10\" height=\"10\" opacity=\"0\" filter=\"url(#s)\"/>"), recorder);

        // Assert
        Assert.Empty(drawing.Ops);
        Assert.Empty(recorder.Requests);
    }

    /// <summary>
    ///     Proves that the clip path of the element is a vector clip around the image (the clip comes after the filter), in the
    ///     coordinates of the element, also in the units of its bounding box, and that the copy has no clip.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_ClipPath_IsAVectorClipAroundTheImage()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<defs><clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\"0.5\" height=\"1\"/></clipPath></defs><rect x=\"10\" y=\"10\" width=\"40\" height=\"20\" clip-path=\"url(#c)\" filter=\"url(#s)\"/>");

        // Act
        var drawing = Translate(svg, recorder);

        // Assert: the clip is the left half of the box (10, 10, 20, 20), and the image is inside it
        Assert.Equal(["VectorClipStart", "VectorImage", "VectorClipEnd"], drawing.Ops.Select(op => op.GetType().Name));
        var clip = Assert.IsType<VectorClipStart>(drawing.Ops[0]);
        SvgTestKit.AssertNumbers([10, 10, 30, 10, 30, 30, 10, 30], clip.Coordinates);
        Assert.Null(Parse(Assert.Single(recorder.Requests)).Element(Ns + "g")!.Element(Ns + "rect")!.Attribute("clip-path"));
    }

    /// <summary>
    ///     Proves that a clip path that clips everything away leaves nothing of the element, with no request to the rasterizer
    ///     wasted on the image: the request is made, the image is not placed.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_EmptyClipPath_NothingPlaced()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<defs><clipPath id=\"c\"/></defs><rect width=\"10\" height=\"10\" clip-path=\"url(#c)\" filter=\"url(#s)\"/>");

        // Act
        var drawing = Translate(svg, recorder);

        // Assert
        Assert.Empty(drawing.Ops);
    }

    // ----- what travels with the element -----

    /// <summary>
    ///     Proves that the definitions an element refers to (a gradient, a clip, a marker) are in the stand-alone SVG, and that a
    ///     style sheet is not: what it gave the element, and what it gave the elements inside it, is written on them (the
    ///     transform of the element from the sheet is applied by the matrix and left off the copy).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_StyleSheetAndDefinitions_WrittenOnTheElementsAndDefinitionsCopied()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg(
            "<style>.box{fill:url(#g);stroke:#336;transform:translate(10,0)}.in{stroke-width:3}</style>"
            + $"{Shadow}<defs><linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient>"
            + "<marker id=\"m\" markerWidth=\"4\" markerHeight=\"4\"><circle r=\"2\"/></marker></defs>"
            + "<g class=\"box\" filter=\"url(#s)\"><line class=\"in\" x2=\"20\" y2=\"20\" marker-end=\"url(#m)\"/></g>");

        // Act
        var image = OnlyImage(Translate(svg, recorder));

        // Assert: the transform of the sheet moves the image (the box of the line is (0, 0, 20, 20), without its marker, so the
        // region is (-2, -2, 24, 24) moved by (10, 0)); it is not on the copy, and the sheet is not in the copy, its rules are on
        // the elements
        AssertPlaced(image, 24, 0, 0, 24, 8, -2);
        var root = Parse(Assert.Single(recorder.Requests));
        Assert.Empty(root.Descendants(Ns + "style"));
        var group = root.Element(Ns + "g")!.Element(Ns + "g")!;
        Assert.Equal(("url(#g)", "#336"), ((string?)group.Attribute("fill"), (string?)group.Attribute("stroke")));
        Assert.Null(group.Attribute("transform"));
        Assert.Null(group.Attribute("style"));
        var line = group.Element(Ns + "line")!;
        Assert.Equal("3", (string?)line.Attribute("stroke-width"));
        var defs = root.Element(Ns + "defs")!;
        Assert.Equal(["filter", "linearGradient", "marker"], defs.Elements().Select(element => element.Name.LocalName));
    }

    /// <summary>
    ///     Proves that the properties that an element inherits from the elements around it are written on a group around it, with
    ///     the font size, weight, and spacing as the numbers they were worked out to.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_InheritedProperties_OnAGroupAroundTheElement()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<g fill=\"#c00\" font-size=\"20\" font-weight=\"bold\" letter-spacing=\"2\"><g font-size=\"1.5em\" stroke-linecap=\"round\"><text x=\"5\" y=\"40\" filter=\"url(#s)\">Hi</text></g></g>", " fill=\"#00c\" stroke-width=\"2\"");

        // Act
        Translate(svg, recorder);

        // Assert
        var wrapper = Parse(Assert.Single(recorder.Requests)).Element(Ns + "g")!;
        Assert.Equal(("#c00", "round", "2"), ((string?)wrapper.Attribute("fill"), (string?)wrapper.Attribute("stroke-linecap"), (string?)wrapper.Attribute("stroke-width")));
        Assert.Equal(("30", "700", "2", "0"), ((string?)wrapper.Attribute("font-size"), (string?)wrapper.Attribute("font-weight"), (string?)wrapper.Attribute("letter-spacing"), (string?)wrapper.Attribute("word-spacing")));
        Assert.Equal("Hi", wrapper.Element(Ns + "text")!.Value);
    }

    /// <summary>
    ///     Proves that the stand-alone SVG of filtered text, drawn by the real CanvasNet, shows the face that the translator picks
    ///     for the same text without a filter: the family, the weight (also a <c>bolder</c> or <c>lighter</c> one, which is worked
    ///     out from the parent that the stand-alone SVG hands over as a number), and the slant. The face is told by the width of
    ///     the ink of a long text, which differs between every face of Montserrat by more than the side bearings do.
    /// </summary>
    /// <param name="parentAttributes">The attributes of the group around the text.</param>
    /// <param name="textAttributes">The attributes of the text.</param>
    [Theory]
    [InlineData("", "font-weight=\"300\"")]
    [InlineData("", "")]
    [InlineData("", "font-weight=\"bold\"")]
    [InlineData("", "font-weight=\"800\"")]
    [InlineData("", "font-weight=\"700\" font-style=\"italic\"")]
    [InlineData("font-weight=\"300\"", "font-weight=\"bolder\"")]
    [InlineData("font-weight=\"700\"", "font-weight=\"lighter\"")]
    [InlineData("font-weight=\"300\"", "")]
    public void SvgTranslator_TryTranslate_Filter_TextFace_CanvasNetDrawsTheFaceOfTheVectorText(string parentAttributes, string textAttributes)
    {
        // Arrange: the same text with and without a filter (one that changes nothing), long enough that the faces differ in width
        const string sample = "Sphinx of black quartz judge my vow. Sphinx of black quartz judge my vow. Sphinx of black quartz judge my vow";
        const double size = 20;
        string Picture(string filter) =>
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1400\" height=\"100\" viewBox=\"0 0 1400 100\"><defs><filter id=\"s\" x=\"-10%\" y=\"-30%\" width=\"120%\" height=\"160%\"><feOffset dx=\"0\" dy=\"0\"/></filter></defs>"
            + $"<g font-family=\"Montserrat\" font-size=\"{size}\" {parentAttributes}><text x=\"10\" y=\"50\" {textAttributes}{filter}>{sample}</text></g></svg>";
        var recorder = new Recorder();

        // Act: the face of the vector text, and the ink that CanvasNet draws for the stand-alone SVG of the filtered text
        var vectorFace = Assert.Single(SvgTestKit.Translate(Picture(string.Empty), 1400, 100).Ops.OfType<VectorText>()).Face;
        Translate(Picture(" filter=\"url(#s)\""), recorder, 1400, 100);
        var request = Assert.Single(recorder.Requests);
        var inkWidth = InkWidth(request);

        // Assert: of the faces that Montserrat has, the one that the translator picked is the one whose width the ink is nearest to
        var faces = new[] { 300, 400, 700, 800 }
            .SelectMany(weight => new[] { false, true }.Select(italic => SvgTestKit.Fonts.ResolveList("Montserrat", weight, italic)))
            .DistinctBy(face => face.Font)
            .ToList();
        var nearest = faces.MinBy(face => Math.Abs(face.MeasureUnkerned(sample, size) - inkWidth))!;
        Assert.Same(vectorFace.Font, nearest.Font);
    }

    /// <summary>
    ///     Draws the stand-alone SVG of a request with CanvasNet the way the library does (transparent background, no file) and
    ///     measures the width of what is drawn.
    /// </summary>
    /// <param name="request">The request that the translator made.</param>
    /// <returns>The width of the ink in units of the drawing.</returns>
    private static double InkWidth(SvgElementRaster request)
    {
        var options = new PictureRequest(NoResources.Instance, null, [new KeyValuePair<string, string>("background", "transparent")]);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(request.Svg));
        using var rendered = CanvasNetViewer.Render(stream, ContentLocation.Parse("element.svg"), PictureRenderer.Options(options, request.PixelWidth, request.PixelHeight));
        var surface = rendered.Surface;
        int left = int.MaxValue, right = -1;
        for (var y = 0; y < surface.Height; y++)
        {
            var row = surface.GetRowSpanBytes(y);
            for (var x = 0; x < surface.Width; x++)
            {
                if (row[(x * 4) + 3] > 127)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }
        }

        Assert.True(right >= left, "CanvasNet drew no text for the filtered element.");
        var pixelsPerUnit = request.PixelWidth / ViewBox(Parse(request))[2];
        return (right - left + 1) / pixelsPerUnit;
    }

    /// <summary>
    ///     Proves that the filter named in a <c>style</c> attribute works, and that two filtered elements are two requests with the
    ///     same definitions.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_StyleAttributeAndTwoElements_TwoImages()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<rect width=\"10\" height=\"10\" style=\"filter:url(#s)\"/><circle cx=\"50\" cy=\"50\" r=\"10\" filter=\"url(#s)\"/>");

        // Act
        var drawing = Translate(svg, recorder);

        // Assert
        Assert.Equal(["VectorImage", "VectorImage"], drawing.Ops.Select(op => op.GetType().Name));
        Assert.Equal(["rect", "circle"], recorder.Requests.Select(request => request.Element));
        Assert.Equal(
            Parse(recorder.Requests[0]).Element(Ns + "defs")!.ToString(),
            Parse(recorder.Requests[1]).Element(Ns + "defs")!.ToString());
    }

    /// <summary>
    ///     Proves that the same input gives the same stand-alone SVG every time (the rasterizer gets the same bytes).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_SameInput_SameStandAloneSvg()
    {
        // Arrange
        var first = new Recorder();
        var second = new Recorder();

        // Act
        Translate(IssueFile, first, 240, 80);
        Translate(IssueFile, second, 240, 80);

        // Assert
        Assert.Equal(first.Requests, second.Requests);
    }

    /// <summary>
    ///     Proves that a filter inside a group that is itself filtered is left to the rasterizer (it is part of the element) and
    ///     does not take part in the bounding box, so there is one request.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_FilterInsideAFilteredGroup_OneRequest()
    {
        // Arrange
        var recorder = new Recorder();
        var svg = Svg($"{Shadow}<g filter=\"url(#s)\"><rect width=\"10\" height=\"10\" filter=\"url(#s)\"/></g>");

        // Act
        var drawing = Translate(svg, recorder);

        // Assert
        Assert.IsType<VectorImage>(Assert.Single(drawing.Ops));
        var request = Assert.Single(recorder.Requests);
        Assert.Equal(2, Parse(request).Descendants().Count(element => (string?)element.Attribute("filter") == "url(#s)"));
    }

    // ----- limits -----

    /// <summary>
    ///     Proves that a picture with 16 elements that have a filter is drawn and one with 17 is refused with the number, so that
    ///     the whole picture is pixels.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_SixteenElements_Drawn_SeventeenRefused()
    {
        // Arrange
        static string Elements(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"<rect x=\"{i}\" y=\"0\" width=\"1\" height=\"1\" filter=\"url(#s)\"/>"));
        var ok = new Recorder();
        var over = new Recorder();

        // Act
        var drawing = Translate(Svg(Shadow + Elements(16)), ok);
        var reason = Refused(Svg(Shadow + Elements(17)), over);

        // Assert
        Assert.Equal(16, drawing.Ops.OfType<VectorImage>().Count());
        Assert.Contains("more than 16", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a region that has more pixels than one element may have is drawn at a lower resolution, not refused, and
    ///     that its image has no more than 4 million pixels and no side beyond 8192.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_LargeRegion_ResolutionIsLowered()
    {
        // Arrange: 4800 by 4800 units at four times the resolution would be 19200 pixels across
        var recorder = new Recorder();
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"4000\" height=\"4000\" viewBox=\"0 0 4000 4000\">" + Shadow + "<rect width=\"4000\" height=\"4000\" filter=\"url(#s)\"/></svg>";

        // Act
        Translate(svg, recorder, 4000, 4000);

        // Assert
        var request = Assert.Single(recorder.Requests);
        Assert.True((long)request.PixelWidth * request.PixelHeight <= SvgTranslator.MaxRasterPixelsPerElement, $"{request.PixelWidth} x {request.PixelHeight}");
        Assert.InRange(request.PixelWidth, 1900, 2100);
        Assert.Equal(request.PixelWidth, request.PixelHeight);
    }

    /// <summary>
    ///     Proves that a region that would get less than one pixel for four units is refused with a reason that says so, and that
    ///     an extreme proportion is limited on its side without being refused.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_HugeRegionRefused_ExtremeProportionLimitedOnItsSide()
    {
        // Arrange
        var huge = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"9000\" height=\"9000\" viewBox=\"0 0 9000 9000\">" + Shadow + "<rect width=\"9000\" height=\"9000\" filter=\"url(#s)\"/></svg>";
        var thin = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20000\" height=\"10\" viewBox=\"0 0 20000 10\">" + Shadow + "<rect width=\"20000\" height=\"10\" filter=\"url(#s)\"/></svg>";
        var refused = new Recorder();
        var limited = new Recorder();

        // Act
        var reason = Refused(huge, refused, 9000, 9000);
        Translate(thin, limited, 20000, 10);

        // Assert
        Assert.Contains("too large", reason, StringComparison.Ordinal);
        Assert.Empty(refused.Requests);
        var request = Assert.Single(limited.Requests);
        Assert.True(request.PixelWidth <= ImageLibrary.MaxPixelSide, $"{request.PixelWidth}");
        Assert.True(request.PixelHeight >= 1);
    }

    /// <summary>
    ///     Proves that the elements of a picture share 16 million pixels: the fifth element of 4 million is refused.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_PixelsInAll_FifthLargeElementRefused()
    {
        // Arrange: each element fills the whole 4000 by 4000 picture, about 4 million pixels at the lowered resolution
        var recorder = new Recorder();
        var element = "<rect width=\"4000\" height=\"4000\" filter=\"url(#s)\"/>";
        var four = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"4000\" height=\"4000\" viewBox=\"0 0 4000 4000\">" + Shadow + string.Concat(Enumerable.Repeat(element, 4)) + "</svg>";
        var five = four.Replace("</svg>", element + "</svg>", StringComparison.Ordinal);

        // Act
        Translate(four, recorder, 4000, 4000);
        var reason = Refused(five, new Recorder(), 4000, 4000);

        // Assert
        Assert.Equal(4, recorder.Requests.Count);
        Assert.Contains("pixels", reason, StringComparison.Ordinal);
    }

    // ----- what is refused -----

    /// <summary>
    ///     Proves that a filter that the rasterizer refuses returns a reason with the problem it gave, so that the whole picture
    ///     is pixels as it was, and that the element is named.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_RasterizerRefuses_ReasonWithTheProblem()
    {
        // Act
        var reason = Refused(Svg($"{Shadow}<rect width=\"10\" height=\"10\" filter=\"url(#s)\"/>"), new Recorder("the renderer failed"));

        // Assert
        Assert.Contains("'rect'", reason, StringComparison.Ordinal);
        Assert.Contains("the renderer failed", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves every filter that is still drawn as pixels as a whole, with a reason that says why: one that is not defined, a
    ///     CSS filter function, a list, a filter in another file, a filter inside a <c>use</c> or a marker, one that contains a
    ///     <c>use</c>, one that takes its region from another filter, one with other units, and a filter on the root.
    /// </summary>
    /// <param name="body">The content.</param>
    /// <param name="expected">What the reason says.</param>
    [Theory]
    [InlineData("<rect width=\"9\" height=\"9\" filter=\"url(#missing)\"/>", "does not define")]
    [InlineData("<rect width=\"9\" height=\"9\" filter=\"blur(2px)\"/>", "not a reference")]
    [InlineData("<rect width=\"9\" height=\"9\" filter=\"url(#s) url(#s)\"/>", "not a reference")]
    [InlineData("<rect width=\"9\" height=\"9\" filter=\"url(other.svg#s)\"/>", "not a reference")]
    [InlineData("<defs><g id=\"t\"><rect width=\"9\" height=\"9\" filter=\"url(#s)\"/></g></defs><use href=\"#t\"/>", "inside a use")]
    [InlineData("<defs><marker id=\"m\" markerWidth=\"5\" markerHeight=\"5\"><rect width=\"2\" height=\"2\" filter=\"url(#s)\"/></marker></defs><path d=\"M0 0 L9 9\" stroke=\"#000\" marker-end=\"url(#m)\"/>", "inside a use or a marker")]
    [InlineData("<defs><g id=\"t\"><rect width=\"9\" height=\"9\"/></g></defs><g filter=\"url(#s)\"><use href=\"#t\"/></g>", "uses another element")]
    [InlineData("<defs><g id=\"t\"><rect width=\"9\" height=\"9\"/></g></defs><use href=\"#t\" filter=\"url(#s)\"/>", "a filter on a use")]
    [InlineData("<defs><filter id=\"h\" href=\"#s\"/></defs><rect width=\"9\" height=\"9\" filter=\"url(#h)\"/>", "refers to another filter")]
    [InlineData("<defs><filter id=\"u\" filterUnits=\"bogus\"/></defs><rect width=\"9\" height=\"9\" filter=\"url(#u)\"/>", "filterUnits")]
    [InlineData("<defs><filter id=\"u\" x=\"wide\"/></defs><rect width=\"9\" height=\"9\" filter=\"url(#u)\"/>", "attribute 'x'")]
    [InlineData("<foreignObject width=\"9\" height=\"9\" filter=\"url(#s)\"/>", "foreignObject")]
    [InlineData("<g mask=\"url(#k)\" filter=\"url(#s)\"><rect width=\"9\" height=\"9\"/></g>", "mask")]
    public void SvgTranslator_TryTranslate_Filter_CannotBeDrawnForTheElement_ReasonNoDrawing(string body, string expected)
    {
        // Act
        var reason = Refused(Svg(Shadow + body), new Recorder());

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a filter on the root element is still refused (it filters the whole picture, which is the picture as
    ///     pixels), whether or not a rasterizer is there.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_OnTheRoot_StillRefused()
    {
        // Act
        var reason = Refused(Svg($"{Shadow}<rect width=\"9\" height=\"9\"/>", " filter=\"url(#s)\""), new Recorder());

        // Assert
        Assert.Contains("filter", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that content that is hostile or too large in a filtered element never throws: a nesting beyond the limit, and
    ///     more elements than the copies may have, return a reason.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_HostileSubtree_ReasonNeverAnException()
    {
        // Arrange
        var deep = string.Concat(Enumerable.Repeat("<g>", 80)) + "<rect width=\"1\" height=\"1\"/>" + string.Concat(Enumerable.Repeat("</g>", 80));
        var wide = string.Concat(Enumerable.Repeat("<rect width=\"1\" height=\"1\"/>", 300));

        // Act
        var deepReason = Refused(Svg($"{Shadow}<g filter=\"url(#s)\">{deep}</g>"), new Recorder());
        var wideDrawing = Translate(Svg($"{Shadow}<g filter=\"url(#s)\">{wide}</g>"), new Recorder());

        // Assert
        Assert.Contains("nested too deeply", deepReason, StringComparison.Ordinal);
        Assert.IsType<VectorImage>(Assert.Single(wideDrawing.Ops));
    }

    /// <summary>
    ///     Proves that the image counts as one operation against the limit.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_ImageCountsAsAnOperation()
    {
        // Arrange
        var one = Svg($"{Shadow}<rect width=\"10\" height=\"10\" filter=\"url(#s)\"/>");
        var two = Svg($"{Shadow}<rect width=\"10\" height=\"10\" filter=\"url(#s)\"/><rect x=\"1\" width=\"10\" height=\"10\" filter=\"url(#s)\"/>");

        // Act
        var enough = Translate(one, new Recorder(), maxOperations: 1);
        var translated = SvgTranslator.TryTranslate(two, 200, 100, SvgTestKit.Fonts, 1, out _, out var reason, null, new Recorder().Rasterizer, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(enough.Ops);
        Assert.False(translated);
        Assert.Contains("too many operations", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that without a rasterizer the translator keeps the reason it always had for a filter on an element, which names
    ///     the element and says that it is not on text.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_NoRasterizer_TheOldReason()
    {
        // Act
        var reason = SvgTestKit.Refused(Svg($"{Shadow}<rect width=\"9\" height=\"9\" filter=\"url(#s)\"/>"));

        // Assert
        Assert.Contains("a filter on the element 'rect'", reason, StringComparison.Ordinal);
    }
}
