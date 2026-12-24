using System.Text;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.SvgTestKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the gradients of the SVG translator: <c>linearGradient</c> and <c>radialGradient</c> as the fill of a shape,
///     in the units of the bounding box and of user space, with <c>gradientTransform</c>, stops that are inherited through
///     <c>href</c>, the opacity of the stops, the shape, and the fill, the colors that come from a style sheet, and a reason
///     (and no drawing) for what cannot be drawn exactly: another spread method, a gradient used as a stroke or as the fill of
///     text, a focal circle outside its circle, and the paint servers that are not gradients.
/// </summary>
public class SvgTranslatorPaintTests
{
    private const string RedBlue = "<stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/>";

    private static VectorGradient OnlyGradient(VectorDrawing drawing)
    {
        var path = OnlyPath(drawing);
        Assert.Null(path.Fill);
        return Assert.IsType<VectorGradient>(path.FillGradient);
    }

    private static double[] Transform(VectorGradient gradient) => [gradient.A, gradient.B, gradient.C, gradient.D, gradient.E, gradient.F];

    // ----- linear gradients -----

    /// <summary>
    ///     Proves that a linear gradient in the units of the bounding box (the default, from the left edge to the right edge of
    ///     the box) is the gradient of the unit square carried to the box of the shape, with its stops.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LinearGradient_BoundingBoxUnits_UnitSquareCarriedToTheBox()
    {
        // Arrange
        var svg = Svg($"<defs><linearGradient id=\"g\">{RedBlue}</linearGradient></defs><rect x=\"10\" y=\"20\" width=\"30\" height=\"40\" fill=\"url(#g)\"/>");

        // Act
        var gradient = OnlyGradient(Translate(svg));

        // Assert
        Assert.Equal(VectorGradientKind.Axial, gradient.Kind);
        AssertNumbers([0, 0, 1, 0], [gradient.X1, gradient.Y1, gradient.X2, gradient.Y2]);
        AssertNumbers([30, 0, 0, 40, 10, 20], Transform(gradient));
        Assert.Equal([new VectorGradientStop(0, new Rgb(255, 0, 0), 1), new VectorGradientStop(1, new Rgb(0, 0, 255), 1)], gradient.Stops);
    }

    /// <summary>
    ///     Proves that the points of the line are read in the units that the gradient has (fractions and percentages of the box,
    ///     or numbers and percentages of the viewport in user space), and that the transform of the shape and the
    ///     <c>gradientTransform</c> both go into the transform of the gradient, in that order (the transform of the shape
    ///     last applied, the <c>gradientTransform</c> first).
    /// </summary>
    [Theory]
    [InlineData("x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"", "", 0, 0, 0, 1, 30, 0, 0, 40, 10, 20)]
    [InlineData("x1=\"25%\" y1=\"10%\" x2=\"75%\" y2=\"50%\"", "", 0.25, 0.1, 0.75, 0.5, 30, 0, 0, 40, 10, 20)]
    [InlineData("gradientUnits=\"userSpaceOnUse\" x1=\"10\" y1=\"5\" x2=\"50\" y2=\"5\"", "", 10, 5, 50, 5, 1, 0, 0, 1, 0, 0)]
    [InlineData("gradientUnits=\"userSpaceOnUse\" x1=\"10%\" y1=\"10%\" x2=\"50%\" y2=\"50%\"", "", 20, 10, 100, 50, 1, 0, 0, 1, 0, 0)]
    [InlineData("gradientTransform=\"translate(5 6)\"", "", 0, 0, 1, 0, 30, 0, 0, 40, 160, 260)]
    [InlineData("gradientUnits=\"userSpaceOnUse\" x1=\"0\" x2=\"10\" gradientTransform=\"scale(2)\"", "", 0, 0, 10, 0, 2, 0, 0, 2, 0, 0)]
    [InlineData("gradientUnits=\"userSpaceOnUse\" x1=\"0\" x2=\"10\"", "transform=\"translate(7 8)\"", 0, 0, 10, 0, 1, 0, 0, 1, 7, 8)]
    public void SvgTranslator_TryTranslate_LinearGradient_UnitsAndTransforms(string attributes, string shapeAttributes, double x1, double y1, double x2, double y2, double a, double b, double c, double d, double e, double f)
    {
        // Arrange
        var svg = Svg($"<defs><linearGradient id=\"g\" {attributes}>{RedBlue}</linearGradient></defs><rect x=\"10\" y=\"20\" width=\"30\" height=\"40\" fill=\"url(#g)\" {shapeAttributes}/>");

        // Act
        var gradient = OnlyGradient(Translate(svg));

        // Assert
        AssertNumbers([x1, y1, x2, y2], [gradient.X1, gradient.Y1, gradient.X2, gradient.Y2]);
        AssertNumbers([a, b, c, d, e, f], Transform(gradient));
    }

    // ----- radial gradients -----

    /// <summary>
    ///     Proves that a radial gradient has the center, radius, and focal point of the SVG with the defaults (the middle of the
    ///     box, half of it, and the focal point in the middle), and that a focal point and a focal radius are kept.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_RadialGradient_DefaultsFocalPointAndFocalRadius()
    {
        // Arrange
        var svg = Svg(
            $"<defs><radialGradient id=\"d\">{RedBlue}</radialGradient>"
            + $"<radialGradient id=\"f\" cx=\"0.5\" cy=\"0.5\" r=\"0.4\" fx=\"0.6\" fy=\"0.5\" fr=\"0.1\">{RedBlue}</radialGradient></defs>"
            + "<circle cx=\"50\" cy=\"50\" r=\"20\" fill=\"url(#d)\"/><circle cx=\"150\" cy=\"50\" r=\"20\" fill=\"url(#f)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the box of the first circle is 30..70, so the transform is a scale of 40 and a move of (30, 30)
        var first = Assert.IsType<VectorGradient>(((VectorPath)drawing.Ops[0]).FillGradient);
        var second = Assert.IsType<VectorGradient>(((VectorPath)drawing.Ops[1]).FillGradient);
        Assert.Equal(VectorGradientKind.Radial, first.Kind);
        AssertNumbers([0.5, 0.5, 0, 0.5, 0.5, 0.5], [first.X1, first.Y1, first.R1, first.X2, first.Y2, first.R2]);
        AssertNumbers([40, 0, 0, 40, 30, 30], Transform(first));
        AssertNumbers([0.6, 0.5, 0.1, 0.5, 0.5, 0.4], [second.X1, second.Y1, second.R1, second.X2, second.Y2, second.R2]);
        AssertNumbers([40, 0, 0, 40, 130, 30], Transform(second));
    }

    /// <summary>
    ///     Proves that a radial gradient in user space has its numbers in user units (with percentages of the viewport) and
    ///     the transform of the shape, and that a gradient with a radius of 0 paints the last stop color alone.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_RadialGradient_UserSpaceAndZeroRadius()
    {
        // Arrange
        var svg = Svg(
            $"<defs><radialGradient id=\"u\" gradientUnits=\"userSpaceOnUse\" cx=\"50%\" cy=\"50%\" r=\"10\">{RedBlue}</radialGradient>"
            + $"<radialGradient id=\"z\" r=\"0\">{RedBlue}</radialGradient></defs>"
            + "<rect width=\"200\" height=\"100\" fill=\"url(#u)\"/><rect width=\"10\" height=\"10\" fill=\"url(#z)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var user = Assert.IsType<VectorGradient>(((VectorPath)drawing.Ops[0]).FillGradient);
        AssertNumbers([100, 50, 0, 100, 50, 10], [user.X1, user.Y1, user.R1, user.X2, user.Y2, user.R2]);
        AssertNumbers([1, 0, 0, 1, 0, 0], Transform(user));
        var zero = (VectorPath)drawing.Ops[1];
        Assert.Null(zero.FillGradient);
        Assert.Equal(new Rgb(0, 0, 255), zero.Fill);
    }

    // ----- stops, inheritance, opacity -----

    /// <summary>
    ///     Proves that the stops take their offsets as numbers or percentages, never decreasing, that the color and opacity of
    ///     a stop come from its attributes, its <c>style</c> attribute, or a rule of a style sheet, and that the opacity of the
    ///     color, of the stop, of the fill, and of the shape multiply.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Gradient_StopsOffsetsColorsAndOpacityFromAttributesStyleAndSheet()
    {
        // Arrange
        var svg = Svg(
            "<style>.s2{stop-color:#00ff00;stop-opacity:0.5}</style>"
            + "<defs><linearGradient id=\"g\"><stop offset=\"20%\" stop-color=\"#ff0000\"/><stop offset=\"0.1\" style=\"stop-color:rgba(0,0,255,0.5);stop-opacity:0.5\"/>"
            + "<stop class=\"s2\" offset=\"1\"/></linearGradient></defs>"
            + "<rect width=\"10\" height=\"10\" fill=\"url(#g)\" fill-opacity=\"0.5\" opacity=\"0.5\"/>");

        // Act
        var gradient = OnlyGradient(Translate(svg));

        // Assert: offsets 0.2, then 0.1 raised to 0.2, then 1; the opacities are multiplied by 0.25 (fill opacity times opacity)
        Assert.Equal([0.2, 0.2, 1.0], gradient.Stops.Select(stop => stop.Offset));
        Assert.Equal([new Rgb(255, 0, 0), new Rgb(0, 0, 255), new Rgb(0, 255, 0)], gradient.Stops.Select(stop => stop.Color));
        AssertNumbers([0.25, 0.25 * 0.25, 0.25 * 0.5], gradient.Stops.Select(stop => stop.Opacity).ToArray());
    }

    /// <summary>
    ///     Proves that a gradient that refers to another by <c>href</c> (also <c>xlink:href</c>) takes the stops it has none of,
    ///     and the units, transform, and numbers that it does not state, and keeps its own; that the numbers of a line are not
    ///     taken from a radial gradient (or the other way round); and that the chain has a limit.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Gradient_HrefInheritsStopsAndAttributes()
    {
        // Arrange
        var svg = Svg(
            "<defs>"
            + $"<linearGradient id=\"base\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" x2=\"100\" gradientTransform=\"translate(1 0)\">{RedBlue}</linearGradient>"
            + "<linearGradient id=\"own\" xlink:href=\"#base\" x2=\"50\"/>"
            + "<linearGradient id=\"deep\" href=\"#own\" gradientTransform=\"translate(2 0)\"/>"
            + "<radialGradient id=\"radial\" href=\"#base\" r=\"0.5\"/>"
            + "</defs>"
            + "<rect width=\"10\" height=\"10\" fill=\"url(#own)\"/><rect width=\"10\" height=\"10\" fill=\"url(#deep)\"/><rect width=\"10\" height=\"10\" fill=\"url(#radial)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var own = Assert.IsType<VectorGradient>(((VectorPath)drawing.Ops[0]).FillGradient);
        AssertNumbers([0, 0, 50, 0], [own.X1, own.Y1, own.X2, own.Y2]);
        AssertNumbers([1, 0, 0, 1, 1, 0], Transform(own));
        Assert.Equal(2, own.Stops.Count);
        var deep = Assert.IsType<VectorGradient>(((VectorPath)drawing.Ops[1]).FillGradient);
        AssertNumbers([1, 0, 0, 1, 2, 0], Transform(deep));
        var radial = Assert.IsType<VectorGradient>(((VectorPath)drawing.Ops[2]).FillGradient);
        Assert.Equal(VectorGradientKind.Radial, radial.Kind);
        AssertNumbers([1, 0, 0, 1, 1, 0], Transform(radial));
        AssertNumbers([100, 50, 0.5], [radial.X2, radial.Y2, radial.R2]);
    }

    /// <summary>
    ///     Proves that a gradient with no stop paints nothing, with one stop paints that color (with its opacity), with a line
    ///     that has no length paints the last stop, that a shape with no width or height has no gradient in the units of the
    ///     bounding box, and that the fill that a group gives is inherited by its shapes.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Gradient_ZeroOneStopNoLengthNoBoxAndInheritedFill()
    {
        // Arrange
        var svg = Svg(
            "<defs><linearGradient id=\"none\"/><linearGradient id=\"one\"><stop offset=\"0\" stop-color=\"#0f0\" stop-opacity=\"0.5\"/></linearGradient>"
            + $"<linearGradient id=\"point\" x1=\"0.3\" x2=\"0.3\" y1=\"0.5\" y2=\"0.5\">{RedBlue}</linearGradient>"
            + $"<linearGradient id=\"g\">{RedBlue}</linearGradient></defs>"
            + "<rect width=\"10\" height=\"10\" fill=\"url(#none)\"/><rect width=\"10\" height=\"10\" fill=\"url(#one)\"/><rect width=\"10\" height=\"10\" fill=\"url(#point)\"/>"
            + "<path d=\"M0 0 H20\" fill=\"url(#g)\"/><g fill=\"url(#g)\"><circle r=\"5\"/><rect width=\"4\" height=\"4\" fill=\"#f0f\"/></g>");

        // Act
        var paths = Translate(svg).Ops.OfType<VectorPath>().ToArray();

        // Assert: nothing for the first and the flat path; a color for the next two; a gradient and a color for the group
        Assert.Equal(4, paths.Length);
        Assert.Equal(new Rgb(0, 255, 0), paths[0].Fill);
        Assert.Equal(0.5, paths[0].FillAlpha, 9);
        Assert.Equal(new Rgb(0, 0, 255), paths[1].Fill);
        Assert.NotNull(paths[2].FillGradient);
        Assert.Equal(new Rgb(255, 0, 255), paths[3].Fill);
    }

    /// <summary>
    ///     Proves that one gradient used by two shapes has the box of each shape, that a gradient on a shape with a stroke keeps
    ///     the stroke, and that the same SVG gives the same drawing every time.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Gradient_ReusedGradientHasEachBoxAndTheStrokeIsKept()
    {
        // Arrange
        var svg = Svg($"<defs><linearGradient id=\"g\">{RedBlue}</linearGradient></defs><rect width=\"10\" height=\"10\" fill=\"url(#g)\" stroke=\"#000\"/><rect x=\"50\" width=\"20\" height=\"20\" fill=\"url(#g)\"/>");

        // Act
        var drawing = Translate(svg);
        var again = Translate(svg);

        // Assert
        var first = (VectorPath)drawing.Ops[0];
        var second = (VectorPath)drawing.Ops[1];
        Assert.Equal(new Rgb(0, 0, 0), first.Stroke);
        AssertNumbers([10, 0, 0, 10, 0, 0], Transform(first.FillGradient!));
        AssertNumbers([20, 0, 0, 20, 50, 0], Transform(second.FillGradient!));
        Assert.Equal(Transform(((VectorPath)again.Ops[1]).FillGradient!), Transform(second.FillGradient!));
    }

    /// <summary>
    ///     Proves that the transform of the root (the viewBox) and of the groups go into the transform of the gradient.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Gradient_RootAndGroupTransformsAreInTheGradientTransform()
    {
        // Arrange: a viewBox of half the size doubles everything, and the group moves by (3, 4)
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 100 50\">"
            + $"<defs><linearGradient id=\"g\">{RedBlue}</linearGradient></defs><g transform=\"translate(3 4)\"><rect width=\"10\" height=\"10\" fill=\"url(#g)\"/></g></svg>";

        // Act
        var gradient = OnlyGradient(Translate(svg));

        // Assert: x' = 2 (3 + 10 u), y' = 2 (4 + 10 v)
        AssertNumbers([20, 0, 0, 20, 6, 8], Transform(gradient));
    }

    // ----- what is refused -----

    /// <summary>
    ///     Proves that a gradient or paint that cannot be drawn exactly returns a reason that names it: another spread method,
    ///     a stroke or text that is painted with a gradient, a focal circle that is not inside its circle, a negative radius,
    ///     units or colors that are not understood, a chain of references that leads back to itself or to another file, a
    ///     gradient that is not defined, too many stops, an element that is not a stop among them, a gradient in a marker, a
    ///     gradient that blends in the linearRGB color space, a transform that cannot be inverted, and a pattern.
    /// </summary>
    /// <param name="defs">The definitions.</param>
    /// <param name="shape">The shape that is painted.</param>
    /// <param name="expected">What the reason names.</param>
    [Theory]
    [InlineData("<linearGradient id=\"g\" spreadMethod=\"repeat\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "spreadMethod 'repeat'")]
    [InlineData("<linearGradient id=\"g\" spreadMethod=\"reflect\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "spreadMethod 'reflect'")]
    [InlineData("<linearGradient id=\"g\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"none\" stroke=\"url(#g)\"/>", "strokes with a gradient")]
    [InlineData("<linearGradient id=\"g\">STOPS</linearGradient>", "<text x=\"0\" y=\"10\" fill=\"url(#g)\">A</text>", "text with a gradient")]
    [InlineData("<radialGradient id=\"g\" cx=\"0.5\" cy=\"0.5\" r=\"0.2\" fx=\"0.9\" fy=\"0.5\">STOPS</radialGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "focal circle")]
    [InlineData("<radialGradient id=\"g\" r=\"0.3\" fr=\"0.3\">STOPS</radialGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "focal circle")]
    [InlineData("<radialGradient id=\"g\" r=\"-1\">STOPS</radialGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "radius")]
    [InlineData("<linearGradient id=\"g\" gradientUnits=\"page\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "gradientUnits")]
    [InlineData("<linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"nonsense\"/></linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "color")]
    [InlineData("<linearGradient id=\"g\" href=\"#h\">STOPS</linearGradient><linearGradient id=\"h\" href=\"#g\"/>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "refers to itself")]
    [InlineData("<linearGradient id=\"g\" href=\"other.svg#h\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "not an element of the SVG")]
    [InlineData("<linearGradient id=\"g\" href=\"#nope\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "does not define")]
    [InlineData("<linearGradient id=\"g\">STOPS<animate/></linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "among its stops")]
    [InlineData("<linearGradient id=\"g\" color-interpolation=\"linearRGB\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "linearRGB")]
    [InlineData("<linearGradient id=\"g\" gradientTransform=\"scale(0 1)\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "cannot be inverted")]
    [InlineData("<linearGradient id=\"g\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#missing)\"/>", "not a linear or radial gradient")]
    [InlineData("<pattern id=\"g\" width=\"2\" height=\"2\" patternUnits=\"userSpaceOnUse\"><rect width=\"1\" height=\"1\"/></pattern>", "<rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "pattern")]
    [InlineData("<linearGradient id=\"g\">STOPS</linearGradient>", "<rect width=\"9\" height=\"9\" fill=\"url(#g) red\"/>", "not a reference")]
    [InlineData("<linearGradient id=\"g\">STOPS</linearGradient><marker id=\"m\" markerWidth=\"4\" markerHeight=\"4\"><rect width=\"2\" height=\"2\" fill=\"url(#g)\"/></marker>", "<path d=\"M0 0 L9 9\" stroke=\"#000\" marker-end=\"url(#m)\"/>", "marker")]
    public void SvgTranslator_TryTranslate_Gradient_CannotBeDrawnExactly_ReasonNamesIt(string defs, string shape, string expected)
    {
        // Arrange
        var svg = Svg($"<defs>{defs.Replace("STOPS", RedBlue, StringComparison.Ordinal)}</defs>{shape}");

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a gradient with too many stops, and one chained to too many others, return a reason, and that one with the
    ///     most stops that is allowed is drawn.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Gradient_StopAndChainLimits()
    {
        // Arrange
        static string Stops(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"<stop offset=\"{i / (double)count:R}\" stop-color=\"#000\"/>"));
        var chain = new StringBuilder($"<linearGradient id=\"c0\">{RedBlue}</linearGradient>");
        for (var i = 1; i <= 20; i++)
        {
            chain.Append($"<linearGradient id=\"c{i}\" href=\"#c{i - 1}\"/>");
        }

        // Act
        var atLimit = Translate(Svg($"<defs><linearGradient id=\"g\">{Stops(SvgTranslator.MaxGradientStops)}</linearGradient></defs><rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>"));
        var tooMany = Refused(Svg($"<defs><linearGradient id=\"g\">{Stops(SvgTranslator.MaxGradientStops + 1)}</linearGradient></defs><rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>"));
        var tooLong = Refused(Svg($"<defs>{chain}</defs><rect width=\"9\" height=\"9\" fill=\"url(#c20)\"/>"));

        // Assert
        Assert.Equal(SvgTranslator.MaxGradientStops, OnlyGradient(atLimit).Stops.Count);
        Assert.Contains("stops", tooMany, StringComparison.Ordinal);
        Assert.Contains("too many gradients", tooLong, StringComparison.Ordinal);
    }
}
