using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the transforms of the SVG translator that scale the two axes unevenly or skew: the
///     <c>preserveAspectRatio</c> of the root element (<c>none</c> and the nine alignments with <c>meet</c> and <c>slice</c>),
///     the transforms of elements, and the stroke, which is drawn under the transform (in the coordinates of the shape) so that
///     it is distorted as SVG renderers distort it, while a transform that keeps the shape (a similarity) gives the output it
///     always gave.
/// </summary>
public class SvgTranslatorScaleTests
{
    private const string Stroked = "fill=\"none\" stroke=\"#000\"";

    private static string Svg(string body, string attributes = "") => SvgTestKit.Svg(body, attributes);

    private static VectorPath[] Paths(VectorDrawing drawing) => [.. drawing.Ops.OfType<VectorPath>()];

    private static void AssertTransform(VectorTransform? actual, params double[] expected)
    {
        Assert.NotNull(actual);
        SvgTestKit.AssertNumbers(expected, [actual.A, actual.B, actual.C, actual.D, actual.E, actual.F], 1e-9);
    }

    // ----- the exact file of the issue -----

    /// <summary>
    ///     Proves that the file of the issue (300 by 100 over a 100 by 100 view box with <c>preserveAspectRatio="none"</c>) is a
    ///     drawing: the rectangle is a fill in the drawing and a stroke under the scale of (3, 1) in the coordinates of the
    ///     rectangle with the width as written, and the circle (no fill) is a stroke of four curves under the same scale.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_IssueUnevenScaleFile_FillsInTheDrawingAndStrokesUnderTheScale()
    {
        // Arrange: un.svg of the issue
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" fill=\"#eef\" stroke=\"#336\" stroke-width=\"4\"/><circle cx=\"50\" cy=\"50\" r=\"25\" fill=\"none\" stroke=\"#933\" stroke-width=\"3\"/></svg>";

        // Act
        var drawing = SvgTestKit.Translate(svg, 300, 100);

        // Assert
        var paths = Paths(drawing);
        Assert.Equal(3, drawing.Ops.Count);
        Assert.Equal(3, paths.Length);
        var (fill, rectangleStroke, circleStroke) = (paths[0], paths[1], paths[2]);
        Assert.NotNull(fill.Fill);
        Assert.Null(fill.Stroke);
        Assert.Null(fill.Transform);
        SvgTestKit.AssertNumbers([30, 10, 270, 10, 270, 90, 30, 90], fill.Coordinates);
        Assert.Null(rectangleStroke.Fill);
        Assert.NotNull(rectangleStroke.Stroke);
        AssertTransform(rectangleStroke.Transform, 3, 0, 0, 1, 0, 0);
        Assert.Equal(4, rectangleStroke.StrokeWidth);
        SvgTestKit.AssertNumbers([10, 10, 90, 10, 90, 90, 10, 90], rectangleStroke.Coordinates);
        Assert.Null(circleStroke.Fill);
        AssertTransform(circleStroke.Transform, 3, 0, 0, 1, 0, 0);
        Assert.Equal(3, circleStroke.StrokeWidth);
        Assert.Contains(PathVerb.CurveTo, circleStroke.Verbs);
        Assert.Equal(75, circleStroke.Coordinates[0], 9);
        Assert.Equal(50, circleStroke.Coordinates[1], 9);
    }

    // ----- the root: preserveAspectRatio -----

    /// <summary>
    ///     Proves that <c>none</c> scales each axis by itself and honors the origin of the view box.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_RootNone_EachAxisHasItsOwnScaleAndTheViewBoxOriginMoves()
    {
        // Arrange: a view box of 100 by 50 at (10, 20) over 200 by 200 pixels: scales of 2 and 4
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"200\" viewBox=\"10 20 100 50\" preserveAspectRatio=\"none\"><rect x=\"10\" y=\"20\" width=\"10\" height=\"5\"/></svg>";

        // Act
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(svg, 200, 200));

        // Assert: the corner of the view box is the corner of the picture
        SvgTestKit.AssertNumbers([0, 0, 20, 0, 20, 20, 0, 20], path.Coordinates);
    }

    /// <summary>
    ///     Proves every alignment of <c>meet</c> along both axes: the view box is fitted whole and placed at the start, middle,
    ///     or end of the free space.
    /// </summary>
    /// <param name="aspect">The <c>preserveAspectRatio</c>.</param>
    /// <param name="width">The view box width.</param>
    /// <param name="height">The view box height.</param>
    /// <param name="x">The expected x of the corner of the rectangle at the view box origin.</param>
    /// <param name="y">The expected y of that corner.</param>
    [Theory]
    [InlineData("xMinYMin meet", 100, 50, 0.0, 0.0)]
    [InlineData("xMidYMin", 100, 50, 0.0, 0.0)]
    [InlineData("xMaxYMin meet", 100, 50, 0.0, 0.0)]
    [InlineData("xMinYMid meet", 100, 50, 0.0, 50.0)]
    [InlineData("xMidYMid meet", 100, 50, 0.0, 50.0)]
    [InlineData("xMidYMid", 100, 50, 0.0, 50.0)]
    [InlineData("xMinYMax meet", 100, 50, 0.0, 100.0)]
    [InlineData("xMaxYMax", 100, 50, 0.0, 100.0)]
    [InlineData("xMinYMin meet", 50, 100, 0.0, 0.0)]
    [InlineData("xMidYMin meet", 50, 100, 50.0, 0.0)]
    [InlineData("xMaxYMid meet", 50, 100, 100.0, 0.0)]
    [InlineData("xMaxYMax meet", 50, 100, 100.0, 0.0)]
    public void SvgTranslator_TryTranslate_RootMeet_Alignment_PlacesTheViewBox(string aspect, int width, int height, double x, double y)
    {
        // Arrange: 200 by 200 pixels, so the scale is 2 whichever side is the longer
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"200\" viewBox=\"0 0 {width} {height}\" preserveAspectRatio=\"{aspect}\"><rect width=\"10\" height=\"10\"/></svg>";

        // Act
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(svg, 200, 200));

        // Assert
        SvgTestKit.AssertNumbers([x, y, x + 20, y, x + 20, y + 20, x, y + 20], path.Coordinates);
    }

    /// <summary>
    ///     Proves <c>slice</c>: the view box covers the picture (the larger scale) and is aligned, and what reaches beyond the
    ///     picture is left to the clip of the drawing box.
    /// </summary>
    /// <param name="aspect">The <c>preserveAspectRatio</c>.</param>
    /// <param name="x">The expected x of the corner of the rectangle at the view box origin.</param>
    /// <param name="y">The expected y of that corner.</param>
    [Theory]
    [InlineData("xMinYMin slice", 0.0, 0.0)]
    [InlineData("xMidYMid slice", 0.0, -50.0)]
    [InlineData("xMinYMax slice", 0.0, -100.0)]
    [InlineData("xMaxYMax slice", 0.0, -100.0)]
    public void SvgTranslator_TryTranslate_RootSlice_CoversThePictureAndAligns(string aspect, double x, double y)
    {
        // Arrange: a square view box over 200 by 100 pixels covers with a scale of 2
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"{aspect}\"><rect width=\"10\" height=\"10\"/></svg>";

        // Act
        var drawing = SvgTestKit.Translate(svg);

        // Assert: one path and no clip of its own (the box of the drawing cuts it)
        var path = SvgTestKit.OnlyPath(drawing);
        SvgTestKit.AssertNumbers([x, y, x + 20, y, x + 20, y + 20, x, y + 20], path.Coordinates);
    }

    /// <summary>
    ///     Proves that <c>slice</c> in a picture that is placed in a larger drawing is cut at the edge of the picture by a clip,
    ///     because the edge of the drawing is then beyond it, and that <c>meet</c> has no such clip.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_RootSlice_WithPlacement_IsClippedAtThePicture()
    {
        // Arrange
        var slice = Svg("<rect width=\"10\" height=\"10\"/>", " preserveAspectRatio=\"xMinYMin slice\"").Replace("viewBox=\"0 0 200 100\"", "viewBox=\"0 0 100 100\"", StringComparison.Ordinal);
        var meet = slice.Replace("slice", "meet", StringComparison.Ordinal);
        var placement = new SvgPlacement(400, 200, null);

        // Act
        Assert.True(SvgTranslator.TryTranslate(slice, 200, 100, SvgTestKit.Fonts, 1000, out var sliced, out var reason1, placement, cancellationToken: TestContext.Current.CancellationToken), reason1);
        Assert.True(SvgTranslator.TryTranslate(meet, 200, 100, SvgTestKit.Fonts, 1000, out var met, out var reason2, placement, cancellationToken: TestContext.Current.CancellationToken), reason2);

        // Assert: a clip of the natural picture (200 by 100, scaled by 2 into the 400 by 200 drawing) around the rectangle
        Assert.Equal(3, sliced.Ops.Count);
        var clip = Assert.IsType<VectorClipStart>(sliced.Ops[0]);
        SvgTestKit.AssertNumbers([0, 0, 400, 0, 400, 200, 0, 200], clip.Coordinates);
        Assert.IsType<VectorPath>(sliced.Ops[1]);
        Assert.IsType<VectorClipEnd>(sliced.Ops[2]);
        Assert.IsType<VectorPath>(Assert.Single(met.Ops));
    }

    /// <summary>
    ///     Proves that a <c>slice</c> whose scale equals the one of <c>meet</c> (the view box has the proportions of the picture)
    ///     adds no clip, and that the default and <c>xMidYMid meet</c> give the very same drawing as before.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Root_DefaultAndSameProportions_NoClipAndTheOldDrawing()
    {
        // Arrange
        var placement = new SvgPlacement(400, 200, null);
        var same = Svg("<rect width=\"10\" height=\"10\" stroke=\"#000\"/>", " preserveAspectRatio=\"xMinYMin slice\"");
        var plain = Svg("<rect width=\"10\" height=\"10\" stroke=\"#000\"/>");
        var meet = Svg("<rect width=\"10\" height=\"10\" stroke=\"#000\"/>", " preserveAspectRatio=\"xMidYMid meet\"");

        // Act
        Assert.True(SvgTranslator.TryTranslate(same, 200, 100, SvgTestKit.Fonts, 1000, out var one, out var r1, placement, cancellationToken: TestContext.Current.CancellationToken), r1);
        Assert.True(SvgTranslator.TryTranslate(plain, 200, 100, SvgTestKit.Fonts, 1000, out var two, out var r2, placement, cancellationToken: TestContext.Current.CancellationToken), r2);
        Assert.True(SvgTranslator.TryTranslate(meet, 200, 100, SvgTestKit.Fonts, 1000, out var three, out var r3, placement, cancellationToken: TestContext.Current.CancellationToken), r3);

        // Assert
        var expected = SvgTestKit.OnlyPath(two);
        Assert.Null(expected.Transform);
        Assert.Equal(2, expected.StrokeWidth, 9);
        foreach (var other in new[] { SvgTestKit.OnlyPath(one), SvgTestKit.OnlyPath(three) })
        {
            Assert.Equal(expected.Coordinates, other.Coordinates);
            Assert.Equal(expected.StrokeWidth, other.StrokeWidth);
            Assert.Null(other.Transform);
        }
    }

    /// <summary>
    ///     Proves that a <c>preserveAspectRatio</c> that is not understood on the root still returns a reason, with or without a
    ///     view box.
    /// </summary>
    /// <param name="aspect">The value.</param>
    /// <param name="viewBox">The view box attribute, or an empty string.</param>
    [Theory]
    [InlineData("xMidYMid cover", " viewBox=\"0 0 200 100\"")]
    [InlineData("xmidymid", " viewBox=\"0 0 200 100\"")]
    [InlineData("none slice meet", "")]
    [InlineData("defer xMidYMid", " viewBox=\"0 0 200 100\"")]
    public void SvgTranslator_TryTranslate_RootAspectRatio_NotUnderstood_Refused(string aspect, string viewBox)
    {
        // Act
        var reason = SvgTestKit.Refused($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\"{viewBox} preserveAspectRatio=\"{aspect}\"/>");

        // Assert
        Assert.Contains("preserveAspectRatio", reason, StringComparison.Ordinal);
    }

    // ----- the transforms of elements -----

    /// <summary>
    ///     Proves that a group that scales unevenly, a skew, a nested pair of transforms (which multiply), and a rotation with an
    ///     uneven scale each give the stroke the matrix of the whole chain, with the width and the dashes as they are in the shape.
    /// </summary>
    /// <param name="body">The content.</param>
    /// <param name="a">The expected first element of the transform.</param>
    /// <param name="b">The expected second element.</param>
    /// <param name="c">The expected third element.</param>
    /// <param name="d">The expected fourth element.</param>
    /// <param name="e">The expected fifth element.</param>
    /// <param name="f">The expected sixth element.</param>
    [Theory]
    [InlineData("<g transform=\"scale(2 1)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"3\"/></g>", 2.0, 0.0, 0.0, 1.0, 0.0, 0.0)]
    [InlineData("<line x2=\"9\" stroke=\"#000\" stroke-width=\"3\" transform=\"scale(1 4)\"/>", 1.0, 0.0, 0.0, 4.0, 0.0, 0.0)]
    [InlineData("<g transform=\"scale(2 1)\"><g transform=\"translate(5 5) scale(1 3)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"3\"/></g></g>", 2.0, 0.0, 0.0, 3.0, 10.0, 5.0)]
    [InlineData("<g transform=\"rotate(90) scale(2 1)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"3\"/></g>", 0.0, 2.0, -1.0, 0.0, 0.0, 0.0)]
    [InlineData("<g transform=\"skewX(45)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"3\"/></g>", 1.0, 0.0, 1.0, 1.0, 0.0, 0.0)]
    [InlineData("<g transform=\"matrix(2 0 0 1 7 8)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"3\"/></g>", 2.0, 0.0, 0.0, 1.0, 7.0, 8.0)]
    public void SvgTranslator_TryTranslate_Transform_UnevenOrSkewed_StrokeUnderTheWholeChain(string body, double a, double b, double c, double d, double e, double f)
    {
        // Act: the root maps 200 by 100 to 200 by 100 (the identity)
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(Svg(body)));

        // Assert
        AssertTransform(path.Transform, a, b, c, d, e, f);
        Assert.Equal(3, path.StrokeWidth, 9);
        SvgTestKit.AssertNumbers([0, 0, 9, 0], path.Coordinates);
    }

    /// <summary>
    ///     Proves that the root scale and an element scale multiply: the uneven root scale of (2, 1) and a group scale of (1, 3)
    ///     give (2, 3) for the stroke.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_RootNoneAndGroup_Multiply()
    {
        // Arrange
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><g transform=\"translate(10 0) scale(1 3)\"><line x2=\"9\" stroke=\"#000\"/></g></svg>";

        // Act
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(svg));

        // Assert
        AssertTransform(path.Transform, 2, 0, 0, 3, 20, 0);
    }

    /// <summary>
    ///     Proves that the dashes and the offset stay in the coordinates of the shape under an uneven scale (the painter distorts
    ///     them with the stroke), and that the cap, join, and miter limit are unchanged.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_Uneven_DashesStayInTheShapeUnits()
    {
        // Arrange
        var body = "<g transform=\"scale(3 1)\"><polyline points=\"0 0 10 0 10 10\" fill=\"none\" stroke=\"#000\" stroke-width=\"2\" stroke-dasharray=\"4 2\" stroke-dashoffset=\"1\" stroke-linecap=\"round\" stroke-linejoin=\"bevel\" stroke-miterlimit=\"7\"/></g>";

        // Act
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(Svg(body)));

        // Assert
        SvgTestKit.AssertNumbers([4, 2], path.Dash);
        Assert.Equal(1, path.DashPhase, 9);
        Assert.Equal((VectorCap.Round, VectorJoin.Bevel, 7.0), (path.Cap, path.Join, path.MiterLimit));
        SvgTestKit.AssertNumbers([0, 0, 10, 0, 10, 10], path.Coordinates);
    }

    /// <summary>
    ///     Proves that a shape with both a fill and a stroke is two operations under an uneven scale, the fill first (in the
    ///     drawing) and the stroke over it (under the transform), each with its own opacity.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_Uneven_FillThenStroke()
    {
        // Arrange
        var body = "<g transform=\"scale(2 1)\"><rect x=\"1\" y=\"1\" width=\"5\" height=\"5\" fill=\"#ff0000\" fill-opacity=\"0.5\" stroke=\"#0000ff\" stroke-opacity=\"0.25\" stroke-width=\"2\"/></g>";

        // Act
        var paths = Paths(SvgTestKit.Translate(Svg(body)));

        // Assert
        Assert.Equal(2, paths.Length);
        Assert.Equal((new Rgb(255, 0, 0), null), (paths[0].Fill, paths[0].Stroke));
        Assert.Equal(0.5, paths[0].FillAlpha, 9);
        Assert.Null(paths[0].Transform);
        SvgTestKit.AssertNumbers([2, 1, 12, 1, 12, 6, 2, 6], paths[0].Coordinates);
        Assert.Equal((null, new Rgb(0, 0, 255)), (paths[1].Fill, paths[1].Stroke));
        Assert.Equal(0.25, paths[1].StrokeAlpha, 9);
        AssertTransform(paths[1].Transform, 2, 0, 0, 1, 0, 0);
        SvgTestKit.AssertNumbers([1, 1, 6, 1, 6, 6, 1, 6], paths[1].Coordinates);
    }

    /// <summary>
    ///     Proves that a gradient fill and a stroke under an uneven scale are a gradient fill in the drawing (with the transform
    ///     in its own matrix) and a stroke under the transform.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_Uneven_GradientFillAndStroke()
    {
        // Arrange
        var body = "<defs><linearGradient id=\"g\" x1=\"0\" x2=\"1\" y1=\"0\" y2=\"0\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient></defs>"
            + "<g transform=\"scale(3 1)\"><rect width=\"10\" height=\"10\" fill=\"url(#g)\" stroke=\"#000\"/></g>";

        // Act
        var paths = Paths(SvgTestKit.Translate(Svg(body)));

        // Assert: the gradient maps its unit box through the shape's box and the scale
        Assert.Equal(2, paths.Length);
        var gradient = Assert.IsType<VectorGradient>(paths[0].FillGradient);
        Assert.Equal(30, gradient.A, 9);
        Assert.Equal(10, gradient.D, 9);
        Assert.Null(paths[0].Stroke);
        Assert.Null(paths[1].FillGradient);
        AssertTransform(paths[1].Transform, 3, 0, 0, 1, 0, 0);
    }

    /// <summary>
    ///     Proves that an opacity on a shape with both a fill and a stroke is still refused (the two would need a group), whether
    ///     or not the scale is even.
    /// </summary>
    [Theory]
    [InlineData("scale(2)")]
    [InlineData("scale(2 1)")]
    public void SvgTranslator_TryTranslate_Transform_OpacityOnFillAndStroke_StillRefused(string transform)
    {
        // Act
        var reason = SvgTestKit.Refused(Svg($"<rect width=\"5\" height=\"5\" fill=\"red\" stroke=\"blue\" opacity=\"0.5\" transform=\"{transform}\"/>"));

        // Assert
        Assert.Contains("opacity", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a shape under a transform that squashes it to a line or a point (it has no inverse) draws nothing and does
    ///     not make the picture pixels, and that the shapes around it are drawn.
    /// </summary>
    /// <param name="transform">The transform.</param>
    [Theory]
    [InlineData("scale(0 1)")]
    [InlineData("scale(1 0)")]
    [InlineData("matrix(1 1 1 1 0 0)")]
    [InlineData("matrix(0 0 0 0 5 5)")]
    public void SvgTranslator_TryTranslate_Transform_Singular_DrawsNothingForThatShape(string transform)
    {
        // Arrange
        var body = $"<rect width=\"5\" height=\"5\" {Stroked} transform=\"{transform}\"/><rect width=\"6\" height=\"6\"/>";

        // Act
        var drawing = SvgTestKit.Translate(Svg(body));

        // Assert: only the second rectangle
        var path = SvgTestKit.OnlyPath(drawing);
        SvgTestKit.AssertNumbers([0, 0, 6, 0, 6, 6, 0, 6], path.Coordinates);
    }

    /// <summary>
    ///     Proves that a transform that keeps the shape (translation, rotation, an even scale, a mirror, and combinations) is
    ///     drawn as it always was: one operation with the coordinates in the drawing, the width and the dashes scaled by the one
    ///     factor, and no transform of its own.
    /// </summary>
    /// <param name="transform">The transform.</param>
    /// <param name="factor">The factor that lengths are scaled by.</param>
    [Theory]
    [InlineData("translate(10 20)", 1.0)]
    [InlineData("scale(2)", 2.0)]
    [InlineData("scale(-3 3)", 3.0)]
    [InlineData("rotate(30) scale(2)", 2.0)]
    [InlineData("translate(10 20) rotate(45) scale(0.5)", 0.5)]
    [InlineData("matrix(0 2 -2 0 1 1)", 2.0)]
    public void SvgTranslator_TryTranslate_Transform_Similarity_OneOperationAsBefore(string transform, double factor)
    {
        // Arrange
        var body = $"<g transform=\"{transform}\"><rect x=\"1\" y=\"2\" width=\"5\" height=\"6\" fill=\"#fc0\" stroke=\"#000\" stroke-width=\"1.5\" stroke-dasharray=\"2 1\" stroke-dashoffset=\"1\"/></g>";

        // Act
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(Svg(body)));

        // Assert: the fill and the stroke together in one operation, the lengths scaled by one factor
        Assert.Null(path.Transform);
        Assert.NotNull(path.Fill);
        Assert.NotNull(path.Stroke);
        Assert.Equal(1.5 * factor, path.StrokeWidth, 9);
        SvgTestKit.AssertNumbers([2 * factor, 1 * factor], path.Dash);
        Assert.Equal(factor, path.DashPhase, 9);
        Assert.Equal(8, path.Coordinates.Count);
    }

    /// <summary>
    ///     Proves that a fill needs nothing special under an uneven scale: one operation in the drawing with the points moved.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_UnevenFillOnly_OneOperationInTheDrawing()
    {
        // Act
        var path = SvgTestKit.OnlyPath(SvgTestKit.Translate(Svg("<g transform=\"scale(2 3) skewX(10)\"><circle cx=\"5\" cy=\"5\" r=\"4\"/></g>")));

        // Assert
        Assert.Null(path.Transform);
        Assert.NotNull(path.Fill);
        Assert.Equal(4, path.Verbs.Count(verb => verb == PathVerb.CurveTo));
    }

    /// <summary>
    ///     Proves that text under an uneven scale keeps its matrix (the text is scaled with the drawing as it was).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_UnevenText_KeepsItsMatrix()
    {
        // Act
        var drawing = SvgTestKit.Translate(Svg("<g transform=\"scale(3 1)\"><text x=\"2\" y=\"10\">A</text></g>"));

        // Assert
        var text = Assert.IsType<VectorText>(Assert.Single(drawing.Ops));
        SvgTestKit.AssertNumbers([3, 0, 0, 1, 6, 10], [text.A, text.B, text.C, text.D, text.E, text.F]);
    }

    /// <summary>
    ///     Proves that the two operations of a stroked and filled shape under an uneven scale count against the limit of
    ///     operations, and a picture at exactly the limit is drawn.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_UnevenFillAndStroke_CountsTwoOperations()
    {
        // Arrange
        var svg = Svg("<g transform=\"scale(2 1)\"><rect width=\"5\" height=\"5\" fill=\"red\" stroke=\"blue\"/></g>");

        // Act
        var enough = SvgTestKit.Translate(svg, maxOperations: 2);
        var reason = SvgTestKit.Refused(svg, maxOperations: 1);

        // Assert
        Assert.Equal(2, enough.Ops.Count);
        Assert.Contains("too many operations", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that numbers that are out of range after the matrix is applied are still refused for the stroke.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_UnevenOutOfRange_Refused()
    {
        // Act
        var reason = SvgTestKit.Refused(Svg("<g transform=\"scale(1e9 1)\"><line x2=\"9\" stroke=\"#000\"/></g>"));

        // Assert
        Assert.Contains("out of range", reason, StringComparison.Ordinal);
    }

    // ----- markers -----

    /// <summary>
    ///     Proves that a stroked marker is drawn under an uneven root scale: the stroke of the marker is under the matrix of the
    ///     marker (in its own coordinates), like the stroke of the line that carries it, and the fill of a marker stays a fill.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_UnderRootNone_StrokesUnderTheScale()
    {
        // Arrange: a line with a stroked and a filled head, under the uneven scale (2, 1)
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\">"
            + "<defs><marker id=\"m\" markerWidth=\"10\" markerHeight=\"10\" refX=\"5\" refY=\"5\" orient=\"0\"><polyline points=\"0 0 10 5 0 10\" fill=\"#fc0\" stroke=\"#000\"/></marker></defs>"
            + "<line x1=\"10\" y1=\"10\" x2=\"50\" y2=\"10\" stroke=\"#000\" marker-end=\"url(#m)\"/></svg>";

        // Act
        var drawing = SvgTestKit.Translate(svg);

        // Assert: the line, then the clip of the marker box around the head's fill and stroke
        var paths = Paths(drawing);
        Assert.Equal(3, paths.Length);
        Assert.All(paths.Where(path => path.Stroke is not null), path => AssertTransform(path.Transform, 2, 0, 0, 1, path.Transform!.E, path.Transform.F));
        Assert.Single(paths, path => path.Fill is not null && path.Stroke is null && path.Transform is null);
        Assert.Equal(2, paths.Count(path => path.Stroke is not null && path.Transform is not null));
        Assert.Equal(1, paths[^1].StrokeWidth, 9);
    }

    /// <summary>
    ///     Proves that a marker that sits on a shape under a transform that squashes it draws nothing, and does not make the
    ///     picture pixels.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_UnderSingularTransform_DrawsNothing()
    {
        // Arrange
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"10\" markerHeight=\"10\"><path d=\"M0 0 L9 9\" stroke=\"#000\"/></marker></defs><g transform=\"scale(0 1)\"><line x2=\"9\" stroke=\"#000\" marker-end=\"url(#m)\"/></g>");

        // Act
        var drawing = SvgTestKit.Translate(svg);

        // Assert
        Assert.Empty(drawing.Ops);
    }

    /// <summary>
    ///     Proves that a stroke inside a marker that has a transform of its own under an uneven scale (a path that is scaled
    ///     inside the marker) goes under both: the transform of the marker and that of the path.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_InnerUnevenTransform_StrokeGoesUnderBoth()
    {
        // Arrange: inside the marker the path is scaled by (1, 2); the marker itself is under the scale (3, 1)
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\">"
            + "<defs><marker id=\"m\" markerWidth=\"10\" markerHeight=\"10\" orient=\"0\" markerUnits=\"userSpaceOnUse\"><path d=\"M0 0 L9 0\" transform=\"scale(1 2)\" stroke=\"#000\"/></marker></defs>"
            + "<line x1=\"10\" y1=\"10\" x2=\"50\" y2=\"10\" marker-end=\"url(#m)\"/></svg>";

        // Act
        var paths = Paths(SvgTestKit.Translate(svg, 300, 100));

        // Assert: the path has the default black fill (a line has no area, but the fill is still the translator's to emit) and
        // the stroke, which has the scale (3, 2): the root scale (3, 1) times the scale (1, 2) of the path inside the marker
        var stroked = Assert.Single(paths, path => path.Stroke is not null);
        Assert.Equal(3, stroked.Transform!.A, 9);
        Assert.Equal(2, stroked.Transform.D, 9);
        Assert.Single(paths, path => path.Stroke is null && path.Transform is null);
    }
}
