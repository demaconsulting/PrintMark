using System.Globalization;
using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the SVG translator: every supported feature by example with exact numbers, every feature that is not
///     supported returning a reason and no drawing, the limits, hostile input, and repeatable output. The translator
///     takes SVG text, so none of these tests needs CanvasNet or a file.
/// </summary>
public class SvgTranslatorTests
{
    private static readonly FontLibrary Fonts = FontLibrary.Default;

    /// <summary>
    ///     Wraps SVG content in a root element of 200 by 100 units whose viewBox is the same.
    /// </summary>
    private static string Svg(string body, string attributes = "") =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"{attributes}>{body}</svg>";

    /// <summary>
    ///     Translates an SVG and fails the test with the reason when no drawing is made.
    /// </summary>
    private static VectorDrawing Translate(string svg, int width = 200, int height = 100, int maxOperations = SvgTranslator.DefaultMaxOperations)
    {
        var translated = SvgTranslator.TryTranslate(svg, width, height, Fonts, maxOperations, out var drawing, out var reason);
        Assert.True(translated, reason);
        return drawing!;
    }

    /// <summary>
    ///     Translates an SVG that cannot be drawn and returns the reason, after checking that no drawing was made.
    /// </summary>
    private static string Refused(string svg, int width = 200, int height = 100, int maxOperations = SvgTranslator.DefaultMaxOperations)
    {
        var translated = SvgTranslator.TryTranslate(svg, width, height, Fonts, maxOperations, out var drawing, out var reason);
        Assert.False(translated);
        Assert.Null(drawing);
        Assert.NotEmpty(reason);
        return reason;
    }

    private static VectorPath OnlyPath(VectorDrawing drawing) => Assert.IsType<VectorPath>(Assert.Single(drawing.Ops));

    private static VectorText OnlyText(VectorDrawing drawing) => Assert.IsType<VectorText>(Assert.Single(drawing.Ops));

    private static void AssertNumbers(IReadOnlyList<double> expected, IReadOnlyList<double> actual, double tolerance = 1e-9)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance, $"Element {i}: expected {expected[i]}, actual {actual[i]}");
        }
    }

    /// <summary>
    ///     Writes a drawing as text with every number, so that two drawings can be compared and a difference is readable.
    /// </summary>
    private static string Dump(VectorDrawing drawing)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{drawing.Width}x{drawing.Height}\n");
        foreach (var op in drawing.Ops)
        {
            switch (op)
            {
                case VectorPath path:
                    text.Append(CultureInfo.InvariantCulture, $"P {string.Join(',', path.Verbs)} [{string.Join(',', path.Coordinates)}] fill={path.Fill}/{path.FillAlpha} eo={path.EvenOdd} stroke={path.Stroke}/{path.StrokeAlpha}/{path.StrokeWidth} {path.Cap} {path.Join} {path.MiterLimit} dash=[{string.Join(',', path.Dash)}]@{path.DashPhase}\n");
                    break;
                case VectorText run:
                    text.Append(CultureInfo.InvariantCulture, $"T '{run.Text}' {run.Face.Family} b={run.Face.Bold} i={run.Face.Italic} {run.Size} [{run.A},{run.B},{run.C},{run.D},{run.E},{run.F}] {run.Color}/{run.Alpha}\n");
                    break;
                case VectorClipStart clip:
                    text.Append(CultureInfo.InvariantCulture, $"[ {string.Join(',', clip.Verbs)} [{string.Join(',', clip.Coordinates)}]\n");
                    break;
                case VectorClipEnd:
                    text.Append("]\n");
                    break;
            }
        }

        return text.ToString();
    }

    private static double Width(string text, double size, bool bold = false, bool italic = false, string family = BuiltInTheme.SansFamily) =>
        Fonts.Resolve(family, bold, italic).Font.MeasureWidth(text, size, false);

    // ----- shapes -----

    /// <summary>
    ///     Proves that a rectangle becomes one closed path of four corners with its fill and stroke.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Rect_FilledAndStroked_OneClosedPath()
    {
        // Arrange
        var svg = Svg("<rect x=\"10\" y=\"20\" width=\"30\" height=\"40\" fill=\"#ff0000\" stroke=\"#00ff00\" stroke-width=\"2\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var path = OnlyPath(drawing);
        Assert.Equal((200, 100), (drawing.Width, drawing.Height));
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], path.Verbs);
        AssertNumbers([10, 20, 40, 20, 40, 60, 10, 60], path.Coordinates);
        Assert.Equal(new Rgb(255, 0, 0), path.Fill);
        Assert.Equal(new Rgb(0, 255, 0), path.Stroke);
        Assert.Equal(2, path.StrokeWidth, 9);
    }

    /// <summary>
    ///     Proves that a rectangle with a corner radius has four curves, and that a radius is limited to half a side.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Rect_RoundedCorners_CurvesLimitedToHalfTheSide()
    {
        // Arrange: the radius of 50 is limited to 10, half the height
        var svg = Svg("<rect x=\"0\" y=\"0\" width=\"100\" height=\"20\" rx=\"50\" fill=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: the straight top starts after the corner (a horizontal radius of 50 is limited to 50, a vertical one to 10)
        Assert.Equal(4, path.Verbs.Count(verb => verb == PathVerb.CurveTo));
        AssertNumbers([50, 0], path.Coordinates.Take(2).ToArray());
    }

    /// <summary>
    ///     Proves that a circle is four curves that start at the rightmost point.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Circle_FourCurvesFromTheRightmostPoint()
    {
        // Arrange
        var svg = Svg("<circle cx=\"50\" cy=\"40\" r=\"10\" fill=\"#123456\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Equal([PathVerb.MoveTo, PathVerb.CurveTo, PathVerb.CurveTo, PathVerb.CurveTo, PathVerb.CurveTo, PathVerb.Close], path.Verbs);
        AssertNumbers([60, 40], path.Coordinates.Take(2).ToArray());
        Assert.Equal(new Rgb(0x12, 0x34, 0x56), path.Fill);
    }

    /// <summary>
    ///     Proves that an ellipse reaches its four extreme points.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Ellipse_ReachesItsExtremes()
    {
        // Arrange
        var svg = Svg("<ellipse cx=\"100\" cy=\"50\" rx=\"40\" ry=\"20\" fill=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: the end points of the four curves are the bottom, left, top, and right extremes
        var ends = new[] { (path.Coordinates[6], path.Coordinates[7]), (path.Coordinates[12], path.Coordinates[13]), (path.Coordinates[18], path.Coordinates[19]), (path.Coordinates[24], path.Coordinates[25]) };
        Assert.Equal([(100.0, 70.0), (60.0, 50.0), (100.0, 30.0), (140.0, 50.0)], ends);
    }

    /// <summary>
    ///     Proves that a line has a stroke and no fill, although the initial fill of SVG is black.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Line_StrokeOnly()
    {
        // Arrange
        var svg = Svg("<line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"10\" stroke=\"#000\" stroke-width=\"2\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Null(path.Fill);
        Assert.Equal(new Rgb(0, 0, 0), path.Stroke);
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo], path.Verbs);
    }

    /// <summary>
    ///     Proves that a polygon is closed and a polyline is not, and that both take the initial black fill.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_PolygonAndPolyline_ClosedAndOpen()
    {
        // Arrange
        var svg = Svg("<polygon points=\"0,0 10,0 10,10\"/><polyline points=\"0 0 5 5 10 0\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var polygon = Assert.IsType<VectorPath>(drawing.Ops[0]);
        var polyline = Assert.IsType<VectorPath>(drawing.Ops[1]);
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], polygon.Verbs);
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo], polyline.Verbs);
        Assert.Equal(new Rgb(0, 0, 0), polyline.Fill);
    }

    /// <summary>
    ///     Proves that shapes without size or without paint draw nothing.
    /// </summary>
    [Theory]
    [InlineData("<rect width=\"0\" height=\"10\"/>")]
    [InlineData("<circle r=\"0\"/>")]
    [InlineData("<ellipse rx=\"5\" ry=\"0\"/>")]
    [InlineData("<rect width=\"10\" height=\"10\" fill=\"none\"/>")]
    [InlineData("<rect width=\"10\" height=\"10\" fill=\"transparent\"/>")]
    [InlineData("<rect width=\"10\" height=\"10\" display=\"none\"/>")]
    [InlineData("<rect width=\"10\" height=\"10\" visibility=\"hidden\"/>")]
    [InlineData("<rect width=\"10\" height=\"10\" opacity=\"0\"/>")]
    [InlineData("<g display=\"none\"><rect width=\"10\" height=\"10\"/></g>")]
    [InlineData("<defs><rect width=\"10\" height=\"10\"/></defs>")]
    [InlineData("<title>Hello</title><desc>World</desc><metadata/>")]
    public void SvgTranslator_TryTranslate_ShapeThatDrawsNothing_NoOperations(string body)
    {
        // Act
        var drawing = Translate(Svg(body));

        // Assert
        Assert.Empty(drawing.Ops);
    }

    // ----- path data -----

    /// <summary>
    ///     Proves that absolute and relative lines, horizontal and vertical lines, and close are read exactly.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_LinesRelativeAndAbsolute()
    {
        // Arrange
        var svg = Svg("<path d=\"M10 10 h20 v20 H10 z\" fill=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], path.Verbs);
        AssertNumbers([10, 10, 30, 10, 30, 30, 10, 30], path.Coordinates);
    }

    /// <summary>
    ///     Proves that a smooth curve reflects the previous control point.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_SmoothCurve_ReflectsTheControlPoint()
    {
        // Arrange
        var svg = Svg("<path d=\"M0 0 C10 0 20 10 30 10 S50 20 60 20\" fill=\"none\" stroke=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: the second curve starts with the control point (40, 10), the reflection of (20, 10) about (30, 10)
        AssertNumbers([0, 0, 10, 0, 20, 10, 30, 10, 40, 10, 50, 20, 60, 20], path.Coordinates);
    }

    /// <summary>
    ///     Proves that a quadratic curve becomes the cubic curve that draws the same shape, also for the smooth form.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_QuadraticCurves_BecomeEquivalentCubicCurves()
    {
        // Arrange
        var svg = Svg("<path d=\"M0 0 Q30 0 30 30 T60 60\" fill=\"none\" stroke=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: Q: controls at two thirds toward (30, 0); T: the control (30, 60) is the reflection of (30, 0) about (30, 30)
        AssertNumbers([0, 0, 20, 0, 30, 10, 30, 30, 30, 50, 40, 60, 60, 60], path.Coordinates);
    }

    /// <summary>
    ///     Proves that a half circle given as an arc becomes curves that end at the end point of the arc.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_Arc_BecomesCurvesEndingAtTheEndPoint()
    {
        // Arrange
        var svg = Svg("<path d=\"M0 0 A10 10 0 0 1 20 0\" fill=\"none\" stroke=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.True(path.Verbs.Count(verb => verb == PathVerb.CurveTo) >= 2);
        AssertNumbers([20, 0], path.Coordinates.TakeLast(2).ToArray(), 1e-3);
    }

    /// <summary>
    ///     Proves that numbers written without separators, with exponents, and arc flags written without separators are read.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_CompactNumbers_Read()
    {
        // Arrange: M(10, -5.5) then an implicit lineto (0.5, 0.5), a lineto (10, 2), and an arc with its flags run together
        var svg = Svg("<path d=\"M10-5.5.5.5L1e1 2a5 5 0 0110 0\" fill=\"none\" stroke=\"#000\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        AssertNumbers([10, -5.5, 0.5, 0.5, 10, 2], path.Coordinates.Take(6).ToArray());
        AssertNumbers([20, 2], path.Coordinates.TakeLast(2).ToArray(), 1e-3);
    }

    /// <summary>
    ///     Proves that path data that is not well formed is not drawn in part: the picture returns a reason.
    /// </summary>
    [Theory]
    [InlineData("M 10")]
    [InlineData("L 1 1")]
    [InlineData("M 1 1 L")]
    [InlineData("M 1 1 X 2 2")]
    [InlineData("M 1 1 A 5 5 0 2 0 9 9")]
    [InlineData("M 1 1 L 2 e")]
    [InlineData("M 1 1 Z 3 3")]
    public void SvgTranslator_TryTranslate_Path_MalformedData_ReasonNoDrawing(string data)
    {
        // Act
        var reason = Refused(Svg($"<path d=\"{data}\" fill=\"#000\"/>"));

        // Assert
        Assert.Contains("path", reason, StringComparison.Ordinal);
    }

    // ----- transforms and viewBox -----

    /// <summary>
    ///     Proves that nested transforms are applied to the points in the right order.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_TranslateAndScale_AppliedToPoints()
    {
        // Arrange: the scale is applied first, then the translation
        var svg = Svg("<g transform=\"translate(10 20) scale(2)\"><rect x=\"1\" y=\"1\" width=\"2\" height=\"3\"/></g>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        AssertNumbers([12, 22, 16, 22, 16, 28, 12, 28], path.Coordinates);
    }

    /// <summary>
    ///     Proves that rotation, a matrix, and skew give the exact points.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_RotateMatrixSkew_ExactPoints()
    {
        // Arrange
        var rotated = Svg("<rect x=\"10\" y=\"0\" width=\"10\" height=\"5\" transform=\"rotate(90)\"/>");
        var matrix = Svg("<rect x=\"1\" y=\"1\" width=\"1\" height=\"1\" transform=\"matrix(2 0 0 3 4 5)\"/>");
        var skewed = Svg("<rect x=\"0\" y=\"10\" width=\"10\" height=\"10\" transform=\"skewX(45)\"/>");

        // Act
        var rotatedPath = OnlyPath(Translate(rotated));
        var matrixPath = OnlyPath(Translate(matrix));
        var skewedPath = OnlyPath(Translate(skewed));

        // Assert: rotate(90) turns (x, y) into (-y, x); matrix(2 0 0 3 4 5) is x * 2 + 4 and y * 3 + 5; skewX(45) adds y to x
        AssertNumbers([0, 10, 0, 20, -5, 20, -5, 10], rotatedPath.Coordinates);
        AssertNumbers([6, 8, 8, 8, 8, 11, 6, 11], matrixPath.Coordinates);
        AssertNumbers([10, 10, 20, 10, 30, 20, 20, 20], skewedPath.Coordinates);
    }

    /// <summary>
    ///     Proves that rotation about a point turns the point onto itself.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Transform_RotateAboutPoint_KeepsThePoint()
    {
        // Arrange: the lower left corner of the rectangle is the center of rotation
        var svg = Svg("<rect x=\"50\" y=\"50\" width=\"10\" height=\"10\" transform=\"rotate(90 50 50)\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: (50, 50) stays; (60, 50) goes to (50, 60)
        AssertNumbers([50, 50, 50, 60, 40, 60, 40, 50], path.Coordinates);
    }

    /// <summary>
    ///     Proves that the viewBox is scaled to the natural size, and centered when the proportions differ.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ViewBox_ScaledAndCentered()
    {
        // Arrange: half the size, and a square view box in a wide picture, and a view box with an offset
        var half = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 50\"><rect x=\"10\" y=\"10\" width=\"10\" height=\"10\"/></svg>";
        var square = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect x=\"10\" y=\"10\" width=\"10\" height=\"10\"/></svg>";
        var offset = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"10 10 100 50\"><rect x=\"10\" y=\"10\" width=\"10\" height=\"10\"/></svg>";

        // Act
        var halfPath = OnlyPath(Translate(half));
        var squarePath = OnlyPath(Translate(square));
        var offsetPath = OnlyPath(Translate(offset));

        // Assert
        AssertNumbers([20, 20, 40, 20, 40, 40, 20, 40], halfPath.Coordinates);
        AssertNumbers([60, 10, 70, 10, 70, 20, 60, 20], squarePath.Coordinates);
        AssertNumbers([0, 0, 20, 0, 20, 20, 0, 20], offsetPath.Coordinates);
    }

    /// <summary>
    ///     Proves that an SVG with a size and no viewBox is drawn in pixels when the natural size is that size, and that a
    ///     different natural size or no size at all returns a reason.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_NoViewBox_PixelsWhenTheSizeAgrees()
    {
        // Arrange
        var sized = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200px\" height=\"100\"><rect x=\"1\" y=\"2\" width=\"3\" height=\"4\"/></svg>";
        var unsized = "<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"3\" height=\"4\"/></svg>";

        // Act
        var path = OnlyPath(Translate(sized));
        var differs = Refused(sized, 300, 100);
        var missing = Refused(unsized);

        // Assert
        AssertNumbers([1, 2, 4, 2, 4, 6, 1, 6], path.Coordinates);
        Assert.Contains("size", differs, StringComparison.Ordinal);
        Assert.Contains("viewBox", missing, StringComparison.Ordinal);
    }

    // ----- paint -----

    /// <summary>
    ///     Proves that the forms of a color are read: three, four, six, and eight hexadecimal digits, rgb and rgba, percentages,
    ///     and names, with the opacity that the color itself carries.
    /// </summary>
    [Theory]
    [InlineData("#f80", 255, 136, 0, 1.0)]
    [InlineData("#f808", 255, 136, 0, 0.5333333333)]
    [InlineData("#112233", 0x11, 0x22, 0x33, 1.0)]
    [InlineData("#11223380", 0x11, 0x22, 0x33, 0.5019607843)]
    [InlineData("rgb(10, 20, 30)", 10, 20, 30, 1.0)]
    [InlineData("rgb(100%, 0%, 50%)", 255, 0, 128, 1.0)]
    [InlineData("rgba(0, 0, 0, 0.5)", 0, 0, 0, 0.5)]
    [InlineData("RED", 255, 0, 0, 1.0)]
    [InlineData("navy", 0, 0, 128, 1.0)]
    public void SvgTranslator_TryTranslate_Fill_ColorForms_Read(string color, int red, int green, int blue, double alpha)
    {
        // Act
        var path = OnlyPath(Translate(Svg($"<rect width=\"10\" height=\"10\" fill=\"{color}\"/>")));

        // Assert
        Assert.Equal(new Rgb((byte)red, (byte)green, (byte)blue), path.Fill);
        Assert.Equal(alpha, path.FillAlpha, 6);
    }

    /// <summary>
    ///     Proves that the style attribute wins over the presentation attribute, and that fill, stroke, and stroke width are
    ///     inherited from a group.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Style_AttributeAndInheritance()
    {
        // Arrange
        var svg = Svg("<g fill=\"#0000ff\" stroke=\"#ff0000\" stroke-width=\"3\"><rect width=\"5\" height=\"5\"/><rect width=\"5\" height=\"5\" fill=\"red\" style=\"fill:#00ff00; stroke-width: 4\"/></g>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var inherited = Assert.IsType<VectorPath>(drawing.Ops[0]);
        var styled = Assert.IsType<VectorPath>(drawing.Ops[1]);
        Assert.Equal((new Rgb(0, 0, 255), new Rgb(255, 0, 0), 3.0), (inherited.Fill, inherited.Stroke, inherited.StrokeWidth));
        Assert.Equal((new Rgb(0, 255, 0), new Rgb(255, 0, 0), 4.0), (styled.Fill, styled.Stroke, styled.StrokeWidth));
    }

    /// <summary>
    ///     Proves that the opacities of fill and stroke multiply the opacity of the color, and that the even-odd rule is kept.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Opacity_FillStrokeAndColorMultiply()
    {
        // Arrange
        var svg = Svg("<rect width=\"5\" height=\"5\" fill=\"#ff000080\" fill-opacity=\"0.5\" stroke=\"#000\" stroke-opacity=\"0.25\" fill-rule=\"evenodd\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Equal(0.5 * 128 / 255.0, path.FillAlpha, 9);
        Assert.Equal(0.25, path.StrokeAlpha, 9);
        Assert.True(path.EvenOdd);
    }

    /// <summary>
    ///     Proves that the opacity of a shape that is only filled is applied, and that opacity on a shape with both fill and
    ///     stroke, or on a group, is not exact and returns a reason.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Opacity_Element_AppliedOnlyWhereExact()
    {
        // Act
        var path = OnlyPath(Translate(Svg("<rect width=\"5\" height=\"5\" fill=\"red\" opacity=\"0.5\"/>")));
        var both = Refused(Svg("<rect width=\"5\" height=\"5\" fill=\"red\" stroke=\"blue\" opacity=\"0.5\"/>"));
        var group = Refused(Svg("<g opacity=\"0.5\"><rect width=\"5\" height=\"5\"/></g>"));
        var root = Refused(Svg("<rect width=\"5\" height=\"5\"/>", " opacity=\"0.5\""));

        // Assert
        Assert.Equal(0.5, path.FillAlpha, 9);
        Assert.Contains("opacity", both, StringComparison.Ordinal);
        Assert.Contains("opacity", group, StringComparison.Ordinal);
        Assert.Contains("opacity", root, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the line cap, join, miter limit, and dashes are read, and that a dash list of odd length is repeated.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Stroke_CapJoinMiterAndDash()
    {
        // Arrange
        var svg = Svg("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"0\" stroke=\"#000\" stroke-linecap=\"round\" stroke-linejoin=\"bevel\" stroke-miterlimit=\"7\" stroke-dasharray=\"4 2 1\" stroke-dashoffset=\"3\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Equal((VectorCap.Round, VectorJoin.Bevel, 7.0), (path.Cap, path.Join, path.MiterLimit));
        AssertNumbers([4, 2, 1, 4, 2, 1], path.Dash);
        Assert.Equal(3, path.DashPhase, 9);
    }

    /// <summary>
    ///     Proves that a stroke width, the dashes, and the dash offset are scaled with the shape, that a stroke under a transform
    ///     that scales unevenly is drawn under that transform in the coordinates of the shape (so that it is distorted with it),
    ///     and that a fill needs no such thing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Stroke_ScaledWithTheTransform()
    {
        // Arrange
        var scaled = Svg("<g transform=\"scale(2)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"1.5\" stroke-dasharray=\"3 1\" stroke-dashoffset=\"1\"/></g>");
        var uneven = Svg("<g transform=\"scale(2 1)\"><line x2=\"9\" stroke=\"#000\" stroke-width=\"3\" stroke-dasharray=\"3 1\" stroke-dashoffset=\"1\"/></g>");
        var unevenFill = Svg("<g transform=\"scale(2 1)\"><rect width=\"5\" height=\"5\"/></g>");

        // Act
        var path = OnlyPath(Translate(scaled));
        var distorted = OnlyPath(Translate(uneven));
        var fillPath = OnlyPath(Translate(unevenFill));

        // Assert: the even scale scales the width; the uneven one leaves the width, the dashes, and the points as they are in the
        // shape and carries the transform for the painter
        Assert.Null(path.Transform);
        Assert.Equal(3, path.StrokeWidth, 9);
        AssertNumbers([6, 2], path.Dash);
        Assert.Equal(2, path.DashPhase, 9);
        Assert.NotNull(distorted.Transform);
        AssertNumbers([2, 0, 0, 1, 0, 0], [distorted.Transform.A, distorted.Transform.B, distorted.Transform.C, distorted.Transform.D, distorted.Transform.E, distorted.Transform.F]);
        Assert.Equal(3, distorted.StrokeWidth, 9);
        AssertNumbers([3, 1], distorted.Dash);
        Assert.Equal(1, distorted.DashPhase, 9);
        AssertNumbers([0, 0, 9, 0], distorted.Coordinates);
        Assert.Null(fillPath.Transform);
        AssertNumbers([0, 0, 10, 0, 10, 5, 0, 5], fillPath.Coordinates);
    }

    // ----- text -----

    /// <summary>
    ///     Proves that a text becomes one run of real text with the Liberation Sans face, the size, the color, and the position.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_SimpleRun_FaceSizeColorAndPosition()
    {
        // Arrange
        var svg = Svg("<text x=\"10\" y=\"20\" font-size=\"16\" fill=\"#333333\">Hello</text>");

        // Act
        var text = OnlyText(Translate(svg));

        // Assert
        Assert.Equal("Hello", text.Text);
        Assert.Equal((BuiltInTheme.SansFamily, false, false), (text.Face.Family, text.Face.Bold, text.Face.Italic));
        Assert.Equal(16, text.Size);
        Assert.Equal(new Rgb(0x33, 0x33, 0x33), text.Color);
        AssertNumbers([1, 0, 0, 1, 10, 20], [text.A, text.B, text.C, text.D, text.E, text.F]);
    }

    /// <summary>
    ///     Proves that the text that CanvasNet writes for a Mermaid node (inside a translated group, with the font family
    ///     chain and preserved white space) is placed where the group and the x and y put it.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_AsCanvasNetWritesIt_PlacedByTheGroup()
    {
        // Arrange
        var svg = Svg("<g class=\"mermaid-node-group\" transform=\"translate(54.898438 109)\"><text class=\"mermaid-label\" x=\"-16.898438\" y=\"5\" xml:space=\"preserve\" fill=\"#333333\" font-family=\"'Liberation Sans', Arial, Helvetica, sans-serif\" font-size=\"16\" font-weight=\"400\" font-style=\"normal\">Start</text></g>");

        // Act
        var text = OnlyText(Translate(svg));

        // Assert
        Assert.Equal("Start", text.Text);
        Assert.Equal(38.0, text.E, 5);
        Assert.Equal(114.0, text.F, 5);
        Assert.False(text.Face.Bold);
    }

    /// <summary>
    ///     Proves that a middle or end anchor moves the run by half or all of its measured width.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_AnchorMiddleAndEnd_ShiftByTheMeasuredWidth()
    {
        // Arrange
        var svg = Svg("<text x=\"100\" y=\"20\" font-size=\"10\" text-anchor=\"middle\">Hello</text><text x=\"100\" y=\"40\" font-size=\"10\" text-anchor=\"end\">Hello</text>");
        var width = Width("Hello", 10);

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(100 - (width / 2), Assert.IsType<VectorText>(drawing.Ops[0]).E, 6);
        Assert.Equal(100 - width, Assert.IsType<VectorText>(drawing.Ops[1]).E, 6);
    }

    /// <summary>
    ///     Proves that the text of a picture in a theme font is drawn with the theme font when the family list names it
    ///     (the theme font wins over a bundled family and an alias), and that a theme font without a space glyph keeps the
    ///     advance of its spaces, so the anchor moves the run by the measured width with the spaces.
    /// </summary>
    [Fact]
    public void SvgTranslator_Text_ThemeFontWithoutSpace_WinsAndKeepsTheSpaceAdvance()
    {
        // Arrange: a theme family "Arial" (an alias of a bundled family) whose font has no space glyph
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestNoSpace-Regular.otf"), Path.Join(scratch.Path, "nospace.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Arial", "nospace.otf", null, null, null)], scope, []);
        var library = new FontLibrary(kerning: false, custom);
        var svg = Svg("<text x=\"100\" y=\"20\" font-family=\"Arial, sans-serif\" font-size=\"10\" text-anchor=\"end\">ab cd</text>");

        // Act
        var translated = SvgTranslator.TryTranslate(svg, 200, 100, library, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the theme face is the face of the run, the space is a stretch of its own in a chain face, and the width has it
        Assert.True(translated, reason);
        var text = OnlyText(drawing!);
        Assert.Equal("Arial", text.Face.Source!.Family);
        var stretches = text.Face.Runs(text.Text);
        Assert.Equal(["ab", " ", "cd"], stretches.Select(stretch => stretch.Text));
        Assert.NotSame(text.Face, stretches[1].Face);
        Assert.Equal(100 - stretches.Sum(stretch => stretch.Face.MeasureUnkerned(stretch.Text, 10)), text.E, 6);
    }

    /// <summary>
    ///     Proves that an emoji (a surrogate pair), an emoji sequence with a zero-width joiner, and a check mark in the
    ///     text of a picture stay text: the picture is drawn as a vector, each stretch has a face that has all its
    ///     characters, a joiner that no face maps is not drawn, and the measured width is the sum of the stretches.
    /// </summary>
    [Fact]
    public void SvgTranslator_Text_EmojiAndJoinerSequences_AreTextOfTheFallbackFaces()
    {
        // Arrange: a party popper, a man and a woman joined by a zero-width joiner, and a check mark
        const string label = "Go \U0001F389 \U0001F468\u200D\U0001F469 \u2713";
        var svg = Svg($"<text x=\"150\" y=\"20\" font-size=\"10\" text-anchor=\"end\">{label}</text>");

        // Act
        var text = OnlyText(Translate(svg));
        var stretches = text.Face.Runs(text.Text);

        // Assert: several faces, every character of every stretch drawable by its face, no joiner left that nothing maps
        Assert.True(stretches.Select(stretch => stretch.Face).Distinct().Count() >= 3);
        Assert.All(stretches, stretch => Assert.All(stretch.Text.EnumerateRunes(), rune => Assert.True(stretch.Face.CanShow(rune.Value), $"U+{rune.Value:X4} in {stretch.Face.Family}")));
        Assert.Contains(stretches, stretch => stretch.Text.Contains("\U0001F389", StringComparison.Ordinal));
        Assert.Contains(stretches, stretch => stretch.Text.Contains("\U0001F468", StringComparison.Ordinal) && stretch.Text.Contains("\U0001F469", StringComparison.Ordinal));
        Assert.Equal(150 - stretches.Sum(stretch => stretch.Face.MeasureUnkerned(stretch.Text, 10)), text.E, 6);
    }

    /// <summary>
    ///     Proves that the weight and the slant choose the bold and italic faces, and that the family chain chooses the
    ///     first family that a bundled face stands for.
    /// </summary>
    [Theory]
    [InlineData("'Liberation Sans', Arial, Helvetica, sans-serif", "700", "normal", BuiltInTheme.SansFamily, true, false)]
    [InlineData("'Liberation Mono', 'Courier New', Courier, monospace", "400", "italic", BuiltInTheme.MonoFamily, false, true)]
    [InlineData("Times New Roman, serif", "bold", "oblique", BuiltInTheme.SerifFamily, true, true)]
    [InlineData("Papyrus", "599", "normal", BuiltInTheme.SansFamily, false, false)]
    [InlineData("Papyrus, monospace", "600", "normal", BuiltInTheme.MonoFamily, true, false)]
    [InlineData("'Noto Sans Math', serif", "400", "normal", "Noto Sans Math", false, false)]
    [InlineData("'Noto Sans', Arial", "400", "normal", "Noto Sans", false, false)]
    [InlineData("'Segoe UI', Verdana, sans-serif", "400", "normal", BuiltInTheme.SansFamily, false, false)]
    [InlineData("Georgia, 'Times New Roman'", "400", "italic", BuiltInTheme.SerifFamily, false, true)]
    [InlineData("Consolas, 'Courier New', monospace", "700", "normal", BuiltInTheme.MonoFamily, true, false)]
    public void SvgTranslator_TryTranslate_Text_FontChainWeightAndSlant_ChooseTheBundledFace(string family, string weight, string style, string expectedFamily, bool bold, bool italic)
    {
        // Arrange
        var svg = Svg($"<text x=\"0\" y=\"10\" font-family=\"{family}\" font-weight=\"{weight}\" font-style=\"{style}\">A</text>");

        // Act
        var text = OnlyText(Translate(svg));

        // Assert
        Assert.Equal((expectedFamily, bold, italic), (text.Face.Family, text.Face.Bold, text.Face.Italic));
    }

    /// <summary>
    ///     Proves that a symbol in the text of a diagram (a check mark between words) stays text: the run is one drawing
    ///     operation, its symbol is drawn with a face of the fallback chain, the words around it with the face of the font
    ///     family, and the measured width is the sum of the widths of the stretches, so the anchor moves the run by it.
    /// </summary>
    [Fact]
    public void SvgTranslator_Text_SymbolInDiagramText_RendersWithFallbackFace()
    {
        // Arrange
        var svg = Svg("<text x=\"100\" y=\"20\" font-family=\"Arial, sans-serif\" font-size=\"10\" text-anchor=\"end\">Pass \u2713 ok</text>");

        // Act
        var drawing = Translate(svg);

        // Assert: one text operation with its symbol (no fall back to pixels), in three stretches of two faces
        var text = OnlyText(drawing);
        Assert.Equal("Pass \u2713 ok", text.Text);
        var stretches = text.Face.Runs(text.Text);
        Assert.Equal(["Pass ", "\u2713", " ok"], stretches.Select(stretch => stretch.Text));
        Assert.Same(text.Face, stretches[0].Face);
        Assert.NotSame(text.Face, stretches[1].Face);
        Assert.Same(text.Face, stretches[2].Face);
        Assert.Equal(100 - stretches.Sum(stretch => stretch.Face.MeasureUnkerned(stretch.Text, 10)), text.E, 6);
    }

    /// <summary>
    ///     Proves that white space is collapsed and trimmed by default and kept when it is preserved.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_WhiteSpace_CollapsedUnlessPreserved()
    {
        // Arrange
        var svg = Svg("<text x=\"0\" y=\"10\">  a   b\n  c  </text><text x=\"0\" y=\"20\" xml:space=\"preserve\">a  b</text>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal("a b c", Assert.IsType<VectorText>(drawing.Ops[0]).Text);
        Assert.Equal("a  b", Assert.IsType<VectorText>(drawing.Ops[1]).Text);
    }

    /// <summary>
    ///     Proves that the pieces of a text with tspan elements are runs that follow each other, with their own weight, and
    ///     that a tspan with a position starts where it says and dx and dy shift the run.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_Tspan_RunsFollowAndCanBePositioned()
    {
        // Arrange
        var svg = Svg("<text x=\"10\" y=\"20\" font-size=\"16\">Ab<tspan font-weight=\"bold\">Cd</tspan><tspan x=\"100\" y=\"50\">E</tspan><tspan dx=\"5\" dy=\"3\">F</tspan></text>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var runs = drawing.Ops.Cast<VectorText>().ToList();
        Assert.Equal(["Ab", "Cd", "E", "F"], runs.Select(run => run.Text));
        Assert.Equal(10, runs[0].E, 6);
        Assert.Equal(10 + Width("Ab", 16), runs[1].E, 6);
        Assert.True(runs[1].Face.Bold);
        Assert.Equal((100.0, 50.0), (runs[2].E, runs[2].F));
        Assert.Equal(100 + Width("E", 16) + 5, runs[3].E, 6);
        Assert.Equal(53, runs[3].F, 6);
    }

    /// <summary>
    ///     Proves that the dominant baseline moves the alphabetic baseline by the metrics of the face.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_DominantBaseline_MiddleAndCentral()
    {
        // Arrange
        var svg = Svg("<text x=\"0\" y=\"50\" font-size=\"20\" dominant-baseline=\"middle\">x</text><text x=\"0\" y=\"50\" font-size=\"20\" dominant-baseline=\"central\">x</text>");
        var face = Fonts.Resolve(BuiltInTheme.SansFamily, false, false);

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(50 + (face.Font.Metrics.XHeight * 20 / 2000.0), Assert.IsType<VectorText>(drawing.Ops[0]).F, 6);
        Assert.Equal(50 + ((face.Ascent(20) - face.Descent(20)) / 2), Assert.IsType<VectorText>(drawing.Ops[1]).F, 6);
    }

    /// <summary>
    ///     Proves that a rotated group (as Vega-Lite writes axis labels) places the text through the whole matrix.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_RotatedGroup_MatrixPlacesTheRun()
    {
        // Arrange
        var svg = Svg("<g transform=\"matrix(0 -1 1 0 2.5 16.5)\"><text x=\"9.5\" y=\"10\" font-size=\"10\" text-anchor=\"end\">A</text></g>");
        var width = Width("A", 10);

        // Act
        var text = OnlyText(Translate(svg));

        // Assert: the run starts at x = 9.5 - width, y = 10 in its own units; the matrix maps those to the drawing
        AssertNumbers([0, -1, 1, 0], [text.A, text.B, text.C, text.D]);
        Assert.Equal(12.5, text.E, 6);
        Assert.Equal(16.5 - (9.5 - width), text.F, 6);
    }

    /// <summary>
    ///     Proves that text that no bundled face can show returns a reason that names the character, and draws nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Text_CharacterOutsideTheBundledFonts_ReasonNamesIt()
    {
        // Act
        var reason = Refused(Svg("<text x=\"0\" y=\"10\">Hello \u65E5\u672C</text>"));

        // Assert
        Assert.Contains("U+65E5", reason, StringComparison.Ordinal);
    }

    // ----- what is not drawn as vectors -----

    /// <summary>
    ///     Proves that each feature that the translator cannot draw exactly (including text with an outline, with a position for each character, or with a percentage as spacing or a decoration) returns a reason that names it, and no drawing.
    /// </summary>
    [InlineData("<text x=\"0\" y=\"10\" stroke=\"#000\">A</text>", "outline")]
    [InlineData("<text x=\"0 5 10\" y=\"10\">ABC</text>", "single characters")]
    [InlineData("<text x=\"0\" y=\"10\" letter-spacing=\"50%\">A</text>", "letter-spacing")]
    [InlineData("<text x=\"0\" y=\"10\" letter-spacing=\"2mm\">A</text>", "letter-spacing")]
    [InlineData("<text x=\"0\" y=\"10\" word-spacing=\"10%\">A</text>", "word-spacing")]
    [InlineData("<text x=\"0\" y=\"10\" letter-spacing=\"wide\">A</text>", "letter-spacing")]
    [InlineData("<text x=\"0\" y=\"10\" text-decoration=\"underline\">A</text>", "text-decoration")]
    [InlineData("<text x=\"0\" y=\"10\" font-size=\"0\">A</text>", "font-size")]
    [InlineData("<text x=\"0\" y=\"10\" font-size=\"2rem\">A</text>", "font-size")]
    [InlineData("<text x=\"0\" y=\"10\" font-size=\"2ex\">A</text>", "font-size")]
    [InlineData("<text x=\"0\" y=\"10\" font-size=\"-1em\">A</text>", "font-size")]
    [InlineData("<text x=\"0\" y=\"10\" font-size=\"huge\">A</text>", "font-size")]
    [InlineData("<text x=\"0\" y=\"10\" dominant-baseline=\"ideographic\">A</text>", "dominant-baseline")]
    [InlineData("<text x=\"0\" y=\"10\"><textPath href=\"#p\">A</textPath></text>", "textPath")]
    [Theory]
    [InlineData("<defs><pattern id=\"g\"/></defs><rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "pattern")]
    [InlineData("<defs><linearGradient id=\"g\" spreadMethod=\"reflect\"><stop offset=\"0\"/><stop offset=\"1\"/></linearGradient></defs><rect width=\"9\" height=\"9\" fill=\"url(#g)\"/>", "spreadMethod")]
    [InlineData("<defs><linearGradient id=\"g\"/></defs><rect width=\"9\" height=\"9\" fill=\"none\" stroke=\"url(#g)\"/>", "strokes with a gradient")]
    [InlineData("<defs><linearGradient id=\"g\"><stop offset=\"0\"/><stop offset=\"1\"/></linearGradient></defs><text x=\"0\" y=\"10\" fill=\"url(#g)\">A</text>", "text with a gradient")]
    [InlineData("<rect width=\"9\" height=\"9\" style=\"fill:url(#g)\"/>", "gradient")]
    [InlineData("<pattern id=\"p\"/>", "pattern")]
    [InlineData("<rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "clip path 'c'")]
    [InlineData("<rect width=\"9\" height=\"9\" clip-path=\"inset(1px)\"/>", "clip-path")]
    [InlineData("<rect width=\"9\" height=\"9\" mask=\"url(#m)\"/>", "mask")]
    [InlineData("<rect width=\"9\" height=\"9\" filter=\"url(#f)\"/>", "filter")]
    [InlineData("<path d=\"M0 0 L5 5\" stroke=\"#000\" marker-end=\"url(#a)\"/>", "marker 'a'")]
    [InlineData("<image href=\"x.png\" width=\"9\" height=\"9\"/>", "image")]
    [InlineData("<use href=\"#a\"/>", "use")]
    [InlineData("<use href=\"other.svg#a\"/>", "outside the picture")]
    [InlineData("<style>g rect{fill:red}</style>", "descendant combinator")]
    [InlineData("<defs><g><style>@import url(x.css);</style></g></defs>", "@-rule")]
    [InlineData("<foreignObject width=\"9\" height=\"9\"/>", "foreignObject")]
    [InlineData("<svg width=\"9\" height=\"9\"/>", "svg")]
    [InlineData("<switch/>", "switch")]
    [InlineData("<rect width=\"9\" height=\"9\" color=\"not-a-color\"/>", "color")]
    [InlineData("<rect width=\"9\" height=\"9\" fill=\"not-a-color\"/>", "color")]
    [InlineData("<rect width=\"9\" height=\"9\" stroke=\"#000\" stroke-linejoin=\"miter-clip\"/>", "stroke-linejoin")]
    [InlineData("<rect width=\"9\" height=\"9\" stroke=\"#000\" stroke-linejoin=\"arcs\"/>", "stroke-linejoin")]
    [InlineData("<text x=\"0\" y=\"10\" font-weight=\"0\">A</text>", "font-weight")]
    [InlineData("<text x=\"0\" y=\"10\" font-weight=\"1001\">A</text>", "font-weight")]
    [InlineData("<rect width=\"9\" height=\"9\" style=\"fill:blue !imp\"/>", "style")]
    [InlineData("<rect width=\"9\" height=\"9\" style=\"fill:blue!important!important\"/>", "style")]
    [InlineData("<rect width=\"9\" height=\"9\" fill=\"#12\"/>", "color")]
    [InlineData("<rect width=\"9\" height=\"9\" transform=\"bogus(1)\"/>", "transform")]
    [InlineData("<rect width=\"9\" height=\"9\" transform=\"matrix(1 2 3)\"/>", "transform")]
    [InlineData("<rect width=\"9%\" height=\"9\"/>", "attribute 'width'")]
    [InlineData("<rect width=\"9\" height=\"9\" stroke=\"#000\" stroke-linecap=\"weird\"/>", "stroke-linecap")]
    [InlineData("<polyline points=\"a b c d\"/>", "point")]
    public void SvgTranslator_TryTranslate_UnsupportedFeature_ReasonNamesItNoDrawing(string body, string expected)
    {
        // Act
        var reason = Refused(Svg(body));

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a root element that changes the placement (an alignment that is not understood, a transform), or that is
    ///     not an SVG, returns a reason.
    /// </summary>
    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\" preserveAspectRatio=\"xMidYMid cover\"/>", "preserveAspectRatio")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\" preserveAspectRatio=\"defer none\"/>", "preserveAspectRatio")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\" transform=\"scale(2)\"/>", "transform")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 0 100\"/>", "viewBox")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1\"/>", "viewBox")]
    [InlineData("<svg width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"/>", "not an SVG")]
    [InlineData("<html xmlns=\"http://www.w3.org/2000/svg\"/>", "not an SVG")]
    public void SvgTranslator_TryTranslate_RootThatCannotBePlaced_ReasonNoDrawing(string svg, string expected)
    {
        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a reference to a style sheet before the root element returns a reason, because the sheet would change
    ///     how shapes are drawn.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheetReference_ReasonNoDrawing()
    {
        // Act
        var reason = Refused("<?xml version=\"1.0\"?><?xml-stylesheet href=\"x.css\" type=\"text/css\"?>" + Svg("<rect width=\"5\" height=\"5\"/>"));

        // Assert
        Assert.Contains("style sheet", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that elements of other namespaces (the data of editors) are skipped with their content.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ForeignNamespaceElement_Skipped()
    {
        // Arrange
        var svg = Svg("<meta:thing xmlns:meta=\"urn:example\"><rect width=\"1\" height=\"1\"/></meta:thing><rect width=\"9\" height=\"9\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Single(drawing.Ops);
    }

    // ----- limits and hostile input -----

    /// <summary>
    ///     Proves that a drawing with more operations than the limit returns a reason, and one at the limit does not.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_TooManyOperations_ReasonNoDrawing()
    {
        // Arrange: ten rectangles, and the same ten as one path of ten lines
        var rectangles = Svg(string.Concat(Enumerable.Repeat("<rect width=\"1\" height=\"1\"/>", 10)));
        var path = Svg($"<path d=\"M0 0{string.Concat(Enumerable.Repeat(" l1 1", 10))}\" stroke=\"#000\"/>");

        // Act
        var ok = Translate(rectangles, maxOperations: 10);
        var reasonRectangles = Refused(rectangles, maxOperations: 9);
        var reasonPath = Refused(path, maxOperations: 5);

        // Assert
        Assert.Equal(10, ok.Ops.Count);
        Assert.Contains("too many operations", reasonRectangles, StringComparison.Ordinal);
        Assert.Contains("too many operations", reasonPath, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an arc counts for the curves it becomes, so that arcs cannot get around the limit.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ManyArcs_CountedByTheirCurves()
    {
        // Arrange: each full-turn half circle pair is at least two curves
        var svg = Svg($"<path d=\"M0 0{string.Concat(Enumerable.Repeat(" a5 5 0 1 1 10 0", 20))}\" stroke=\"#000\"/>");

        // Act
        var reason = Refused(svg, maxOperations: 30);

        // Assert
        Assert.Contains("too many operations", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that elements nested deeper than the limit return a reason instead of exhausting the stack.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_DeepNesting_ReasonNoDrawing()
    {
        // Arrange
        var svg = Svg(string.Concat(Enumerable.Repeat("<g>", 100_000)) + string.Concat(Enumerable.Repeat("</g>", 100_000)));

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains("nested too deeply", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document type declaration is refused (no DTD, so no entity expansion), and that an external entity
    ///     is never read.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_DocumentTypeDeclaration_RefusedNothingExpanded()
    {
        // Arrange
        var bomb = "<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><text x=\"0\" y=\"10\">&b;</text></svg>";
        var external = "<!DOCTYPE svg [<!ENTITY x SYSTEM \"file:///C:/Windows/win.ini\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><text x=\"0\" y=\"10\">&x;</text></svg>";

        // Act
        var bombReason = Refused(bomb);
        var externalReason = Refused(external);

        // Assert
        Assert.Contains("XML", bombReason, StringComparison.Ordinal);
        Assert.Contains("XML", externalReason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text that is not XML, an empty text, and an SVG that is too large return a reason and do not throw.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_NotXmlEmptyOrTooLarge_ReasonNoDrawing()
    {
        // Act
        var broken = Refused("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\"><rect");
        var empty = Refused(string.Empty);
        var large = Refused(new string(' ', SvgTranslator.MaxSvgLength + 1));
        var noSize = SvgTranslator.TryTranslate(Svg(string.Empty), 0, 100, Fonts, 10, out var drawing, out var reason, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("XML", broken, StringComparison.Ordinal);
        Assert.Contains("XML", empty, StringComparison.Ordinal);
        Assert.Contains("too large", large, StringComparison.Ordinal);
        Assert.False(noSize);
        Assert.Null(drawing);
        Assert.Contains("no size", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that numbers that are huge, not finite, or have too many digits, and a path with a number that overflows,
    ///     return a reason instead of an exception or a damaged drawing.
    /// </summary>
    [Theory]
    [InlineData("<rect width=\"1e308\" height=\"1e308\"/>")]
    [InlineData("<rect width=\"NaN\" height=\"1\"/>")]
    [InlineData("<rect width=\"Infinity\" height=\"1\"/>")]
    [InlineData("<path d=\"M0 0 L1e400 5\" stroke=\"#000\"/>")]
    [InlineData("<path d=\"M0 0 L1e30 5\" stroke=\"#000\"/>")]
    [InlineData("<g transform=\"scale(1e200)\"><rect width=\"1e200\" height=\"1\"/></g>")]
    [InlineData("<g transform=\"translate(1e30)\"><circle r=\"1\"/></g>")]
    [InlineData("<text x=\"1e30\" y=\"0\">A</text>")]
    public void SvgTranslator_TryTranslate_HugeOrNonFiniteNumbers_ReasonNoDrawing(string body)
    {
        // Act
        var reason = Refused(Svg(body));

        // Assert
        Assert.NotEmpty(reason);
    }

    /// <summary>
    ///     Proves that garbage in every kind of attribute never throws: the translator returns a reason or a drawing.
    /// </summary>
    [Theory]
    [InlineData("<rect width=\"5\" height=\"5\" style=\"::;;fill\"/>")]
    [InlineData("<rect width=\"5\" height=\"5\" style=\"fill\"/>")]
    [InlineData("<path d=\"\"/>")]
    [InlineData("<path/>")]
    [InlineData("<polygon points=\"\"/>")]
    [InlineData("<polygon points=\"1\"/>")]
    [InlineData("<g transform=\"\"><rect width=\"5\" height=\"5\"/></g>")]
    [InlineData("<g transform=\"translate()\"><rect width=\"5\" height=\"5\"/></g>")]
    [InlineData("<line stroke=\"#000\" stroke-dasharray=\"a b\"/>")]
    [InlineData("<line stroke=\"#000\" stroke-dasharray=\"-1 -2\"/>")]
    [InlineData("<line x2=\"5\" stroke=\"#000\" stroke-width=\"-3\"/>")]
    [InlineData("<rect width=\"5\" height=\"5\" fill-opacity=\"high\"/>")]
    [InlineData("<text font-size=\"-5\">A</text>")]
    [InlineData("<text font-weight=\"heavy\">A</text>")]
    [InlineData("<text></text>")]
    [InlineData("<text x=\"\" y=\"\"> </text>")]
    [InlineData("<text><tspan/></text>")]
    [InlineData("<circle cx=\"a\" cy=\"b\" r=\"c\"/>")]
    public void SvgTranslator_TryTranslate_GarbageValues_NeverThrow(string body)
    {
        // Act
        var translated = SvgTranslator.TryTranslate(Svg(body), 200, 100, Fonts, 1000, out var drawing, out var reason, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: either a drawing or a reason, never both and never an exception
        Assert.Equal(translated, drawing is not null);
        Assert.Equal(translated, reason.Length == 0);
    }

    // ----- cascade, colors, and arcs that must be exact -----

    /// <summary>
    ///     Proves that a declaration marked <c>!important</c> wins over the other declarations of the same <c>style</c> attribute
    ///     whatever their order, as CSS defines, with any white space and letter case in the marker, and that it still wins over
    ///     the presentation attribute.
    /// </summary>
    [Theory]
    [InlineData("fill:blue!important;fill:green", 0, 0, 255)]
    [InlineData("fill:green;fill:blue!important", 0, 0, 255)]
    [InlineData("fill:blue ! important; fill:green", 0, 0, 255)]
    [InlineData("fill:blue !IMPORTANT;fill:green", 0, 0, 255)]
    [InlineData("fill:blue!important;fill:green!important", 0, 128, 0)]
    [InlineData("fill:green;fill:blue", 0, 0, 255)]
    public void SvgTranslator_TryTranslate_Style_Important_WinsOverLaterDeclarations(string style, int red, int green, int blue)
    {
        // Act
        var path = OnlyPath(Translate(Svg($"<rect width=\"5\" height=\"5\" fill=\"#ff0000\" style=\"{style}\"/>")));

        // Assert
        Assert.Equal(new Rgb((byte)red, (byte)green, (byte)blue), path.Fill);
    }

    /// <summary>
    ///     Proves that every one of the 148 color names of CSS is read to the color that the platform's own table gives it, so
    ///     that a picture is not drawn as pixels for the use of a valid name.
    /// </summary>
    [Theory]
    [MemberData(nameof(CssColorNames))]
    public void SvgTranslator_TryTranslate_Fill_EveryCssColorName_ReadExactly(string name, int red, int green, int blue)
    {
        // Act
        var path = OnlyPath(Translate(Svg($"<rect width=\"5\" height=\"5\" fill=\"{name}\"/>")));

        // Assert
        Assert.Equal(new Rgb((byte)red, (byte)green, (byte)blue), path.Fill);
        Assert.Equal(1, path.FillAlpha, 9);
    }

    /// <summary>
    ///     Gets the names of the CSS colors with their colors from the table of the platform (the grey spellings of the gray
    ///     names too), independent of the table that the translator holds.
    /// </summary>
    /// <returns>The theory data: name, red, green, blue.</returns>
    public static TheoryData<string, int, int, int> CssColorNames()
    {
        var data = new TheoryData<string, int, int, int>();
        foreach (var known in Enum.GetValues<System.Drawing.KnownColor>())
        {
            var color = System.Drawing.Color.FromKnownColor(known);
            if (color.IsSystemColor || known == System.Drawing.KnownColor.Transparent)
            {
                continue;
            }

            var name = color.Name.ToLowerInvariant();
            data.Add(name, color.R, color.G, color.B);
            if (name.EndsWith("gray", StringComparison.Ordinal))
            {
                data.Add(string.Concat(name.AsSpan(0, name.Length - 4), "grey"), color.R, color.G, color.B);
            }
        }

        return data;
    }

    /// <summary>
    ///     Proves that <c>currentColor</c> is the value of the <c>color</c> property of the element that is painted (the keyword
    ///     is inherited, not the color it stood for), whatever the order of the attributes, with the opacity that the color
    ///     carries, for fill, stroke, and text.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Paint_CurrentColor_FollowsTheColorOfTheElement()
    {
        // Arrange
        var svg = Svg(
            "<g color=\"#ff0000\">"
            + "<rect width=\"5\" height=\"5\" fill=\"currentColor\" stroke=\"CURRENTCOLOR\"/>"
            + "<rect width=\"5\" height=\"5\" fill=\"currentColor\" color=\"#00ff00\"/>"
            + "<rect width=\"5\" height=\"5\" color=\"currentColor\" fill=\"currentColor\"/>"
            + "<rect width=\"5\" height=\"5\" color=\"rgba(0, 0, 255, 0.5)\" fill=\"currentColor\"/>"
            + "<text x=\"0\" y=\"9\" fill=\"currentColor\">A</text>"
            + "</g>"
            + "<g fill=\"currentColor\" color=\"#ff0000\"><rect width=\"5\" height=\"5\" color=\"#0000ff\"/><rect width=\"5\" height=\"5\"/></g>"
            + "<rect width=\"5\" height=\"5\" fill=\"currentColor\"/>");

        // Act
        var ops = Translate(svg).Ops;

        // Assert: red for both paints, the own color wins, "currentColor" as a color keeps the inherited color, the color's own
        // opacity is carried, the text takes it too, the inherited keyword uses the color of the child, and black without a color
        var both = Assert.IsType<VectorPath>(ops[0]);
        Assert.Equal((new Rgb(255, 0, 0), new Rgb(255, 0, 0)), (both.Fill, both.Stroke));
        Assert.Equal(new Rgb(0, 255, 0), Assert.IsType<VectorPath>(ops[1]).Fill);
        Assert.Equal(new Rgb(255, 0, 0), Assert.IsType<VectorPath>(ops[2]).Fill);
        var translucent = Assert.IsType<VectorPath>(ops[3]);
        Assert.Equal((new Rgb(0, 0, 255), 0.5), (translucent.Fill, translucent.FillAlpha));
        Assert.Equal(new Rgb(255, 0, 0), Assert.IsType<VectorText>(ops[4]).Color);
        Assert.Equal(new Rgb(0, 0, 255), Assert.IsType<VectorPath>(ops[5]).Fill);
        Assert.Equal(new Rgb(255, 0, 0), Assert.IsType<VectorPath>(ops[6]).Fill);
        Assert.Equal(new Rgb(0, 0, 0), Assert.IsType<VectorPath>(ops[7]).Fill);
    }

    /// <summary>
    ///     Proves that a relative font weight is worked out from the weight of the parent as CSS defines (so that a light parent
    ///     is not made bold by <c>bolder</c>), and that the weight of a parent is inherited.
    /// </summary>
    [Theory]
    [InlineData("300", "bolder", false)]
    [InlineData("400", "bolder", true)]
    [InlineData("normal", "bolder", true)]
    [InlineData("500", "bolder", true)]
    [InlineData("700", "bolder", true)]
    [InlineData("900", "lighter", true)]
    [InlineData("800", "lighter", true)]
    [InlineData("700", "lighter", false)]
    [InlineData("bold", "lighter", false)]
    [InlineData("400", "lighter", false)]
    [InlineData("100", "bolder", false)]
    public void SvgTranslator_TryTranslate_Text_RelativeFontWeight_FollowsTheParentWeight(string parent, string weight, bool bold)
    {
        // Arrange
        var svg = Svg($"<g font-weight=\"{parent}\"><text x=\"0\" y=\"10\" font-weight=\"{weight}\">A</text></g>");

        // Act
        var text = OnlyText(Translate(svg));

        // Assert
        Assert.Equal(bold, text.Face.Bold);
    }

    /// <summary>
    ///     Proves that an arc between points far from the origin keeps its end point exactly and its control points to the
    ///     precision of a double (the coordinates are not narrowed to single precision on the way).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_Arc_FarFromTheOrigin_KeepsDoublePrecision()
    {
        // Arrange: a half circle of radius 1000.5 whose start is 9 million units from the origin; the numbers have fractions
        // that a single-precision number at that distance cannot hold
        const double x0 = 9_000_000.5 - 8_999_000;
        const double y0 = 5_000_000.25 - 4_999_000;
        const double r = 1000.5;
        const double k = 0.5522847498307936 * r;
        var svg = Svg("<path d=\"M 9000000.5 5000000.25 A 1000.5 1000.5 0 0 1 9002001.5 5000000.25\" fill=\"none\" stroke=\"#000\"/>")
            .Replace("viewBox=\"0 0 200 100\"", "viewBox=\"8999000 4999000 3000 1500\"", StringComparison.Ordinal);

        // Act
        var path = OnlyPath(Translate(svg, 3000, 1500));

        // Assert: the root puts the view box at the origin (an exact translation), so the numbers are compared in the view box:
        // two quarter curves around the center (x0 + r, y0), going over the top
        double[] expected =
        [
            x0, y0,
            x0, y0 - k, x0 + r - k, y0 - r, x0 + r, y0 - r,
            x0 + r + k, y0 - r, x0 + (2 * r), y0 - k, x0 + (2 * r), y0
        ];
        AssertNumbers(expected, path.Coordinates, 1e-6);
    }

    /// <summary>
    ///     Proves that the arcs are the arcs that CanvasNet draws as pixels (large and small, both sweeps, a turned ellipse, radii
    ///     that are too small and so are enlarged, and a negative radius) by comparing the curves with its converter.
    /// </summary>
    [Theory]
    [InlineData(10, 10, 0, false, true, 20, 20)]
    [InlineData(10, 10, 0, true, true, 20, 20)]
    [InlineData(10, 10, 0, true, false, 20, 20)]
    [InlineData(10, 10, 0, false, false, 20, 20)]
    [InlineData(30, 15, 30, true, true, 60, 30)]
    [InlineData(30, 15, -45, false, false, 60, 30)]
    [InlineData(2, 3, 20, false, true, 50, 10)]
    [InlineData(-10, -20, 0, false, true, 20, 5)]
    [InlineData(25, 25, 0, true, true, 80, 40.5)]
    public void SvgTranslator_TryTranslate_Path_Arc_SameCurvesAsTheCanvasNetConverter(double rx, double ry, double rotation, bool large, bool sweep, double x, double y)
    {
        // Arrange
        var flags = $"{(large ? 1 : 0)} {(sweep ? 1 : 0)}";
        var svg = Svg(string.Create(CultureInfo.InvariantCulture, $"<path d=\"M 5 7 A {rx} {ry} {rotation} {flags} {x} {y}\" fill=\"none\" stroke=\"#000\"/>"));
        var expected = new List<(System.Numerics.Vector2, System.Numerics.Vector2, System.Numerics.Vector2)>();
        DemaConsulting.CanvasNet.Geometry.SvgArcConverter.ToBeziers(new(5, 7), new((float)rx, (float)ry), (float)rotation, large, sweep, new((float)x, (float)y), expected);

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: the move, then the same curves
        Assert.Equal(expected.Count, path.Verbs.Count(verb => verb == PathVerb.CurveTo));
        var coordinates = path.Coordinates.Skip(2).ToArray();
        for (var i = 0; i < expected.Count; i++)
        {
            var (control1, control2, end) = expected[i];
            AssertNumbers([control1.X, control1.Y, control2.X, control2.Y, end.X, end.Y], coordinates.Skip(i * 6).Take(6).ToArray(), 1e-3);
        }
    }

    /// <summary>
    ///     Proves that an arc with a radius of zero is a straight line to its end point, and that an arc whose end point is its
    ///     start draws nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Path_Arc_ZeroRadiusOrNoDistance_LineOrNothing()
    {
        // Act
        var line = OnlyPath(Translate(Svg("<path d=\"M 5 7 A 0 10 0 0 1 20 30\" fill=\"none\" stroke=\"#000\"/>")));
        var nothing = OnlyPath(Translate(Svg("<path d=\"M 5 7 A 10 10 0 0 1 5 7\" fill=\"none\" stroke=\"#000\"/>")));

        // Assert
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo], line.Verbs);
        AssertNumbers([5, 7, 20, 30], line.Coordinates);
        Assert.Equal([PathVerb.MoveTo], nothing.Verbs);
    }

    // ----- the root element -----

    /// <summary>
    ///     Proves that a root element that is not displayed draws nothing (the SVG definition, and what the pixels show), whether
    ///     <c>display</c> is an attribute or in the style, and that a hidden or visible root with <c>visibility</c> follows the
    ///     inheritance of that property.
    /// </summary>
    [Theory]
    [InlineData(" display=\"none\"", 0)]
    [InlineData(" style=\"display:none\"", 0)]
    [InlineData(" style=\"visibility:hidden\"", 0)]
    [InlineData(" visibility=\"hidden\"", 0)]
    [InlineData(" display=\"inline\"", 1)]
    public void SvgTranslator_TryTranslate_Root_DisplayNoneOrHidden_DrawsNothing(string attributes, int operations)
    {
        // Act
        var drawing = Translate(Svg("<rect width=\"9\" height=\"9\" fill=\"#f00\"/>", attributes));

        // Assert
        Assert.Equal(operations, drawing.Ops.Count);
        Assert.Equal((200, 100), (drawing.Width, drawing.Height));
    }

    /// <summary>
    ///     Proves that a child of a hidden root that says it is visible is drawn (visibility, unlike display, can be overridden),
    ///     and that a root that is not displayed is displayed by a rule of its style sheet that says so (a rule beats the
    ///     attribute), while a rule that does not select the root leaves it hidden.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Root_VisibilityOverriddenOrStyleSheetInHiddenRoot_FollowsTheSvg()
    {
        // Act
        var drawing = Translate(Svg("<rect width=\"9\" height=\"9\" visibility=\"visible\"/><rect width=\"9\" height=\"9\"/>", " visibility=\"hidden\""));
        var shown = Translate(Svg("<style>svg{display:block}</style><rect width=\"9\" height=\"9\"/>", " display=\"none\""));
        var hidden = Translate(Svg("<style>.other{display:block}</style><rect width=\"9\" height=\"9\"/>", " display=\"none\""));

        // Assert
        Assert.Single(drawing.Ops);
        Assert.Single(shown.Ops);
        Assert.Empty(hidden.Ops);
    }

    // ----- derived numbers and the size of shapes -----

    /// <summary>
    ///     Proves that the segments of a polyline and a polygon count against the limit of operations like those of a path (a
    ///     move or a line is one, the closing of a polygon is one, and the shape is one more), exactly at the limit.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_PolylineAndPolygon_EverySegmentCountsAgainstTheLimit()
    {
        // Arrange: ten points
        var points = string.Join(' ', Enumerable.Range(0, 10).Select(i => $"{i},{i * 2}"));
        var polyline = Svg($"<polyline points=\"{points}\" fill=\"none\" stroke=\"#000\"/>");
        var polygon = Svg($"<polygon points=\"{points}\" fill=\"none\" stroke=\"#000\"/>");

        // Act
        var lineAtLimit = Translate(polyline, maxOperations: 11);
        var polygonAtLimit = Translate(polygon, maxOperations: 12);
        var lineOver = Refused(polyline, maxOperations: 10);
        var polygonOver = Refused(polygon, maxOperations: 11);

        // Assert
        Assert.Single(lineAtLimit.Ops);
        Assert.Single(polygonAtLimit.Ops);
        Assert.Contains("too many operations", lineOver, StringComparison.Ordinal);
        Assert.Contains("too many operations", polygonOver, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a polyline and a polygon of a quarter of a million points (without markers, one path in the drawing)
    ///     return a reason with the default limit instead of a drawing of that many segments.
    /// </summary>
    [Theory]
    [InlineData("polyline")]
    [InlineData("polygon")]
    public void SvgTranslator_TryTranslate_HugePolyline_ReasonNoDrawing(string element)
    {
        // Arrange
        var points = string.Join(' ', Enumerable.Range(0, 250_000).Select(i => string.Create(CultureInfo.InvariantCulture, $"{i % 200},{i % 100}")));

        // Act
        var reason = Refused(Svg($"<{element} points=\"{points}\" fill=\"none\" stroke=\"#000\"/>"));

        // Assert
        Assert.Contains("too many operations", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every number that is derived from the input and put into the drawing is checked after the transforms are
    ///     applied: dashes and their offset that a scale makes infinite or too large, a miter limit, the four factors of a text
    ///     matrix (from a scale, from nested scales, and from an extreme view box), whose origin stays small, return a reason.
    /// </summary>
    [Theory]
    [InlineData("<line stroke=\"#000\" stroke-width=\"1e-10\" stroke-dasharray=\"1e300 1\" transform=\"scale(1e10)\"/>", "")]
    [InlineData("<line stroke=\"#000\" stroke-width=\"1e-5\" stroke-dasharray=\"1e5 1\" transform=\"scale(1e5)\"/>", "")]
    [InlineData("<line stroke=\"#000\" stroke-width=\"1e-5\" stroke-dasharray=\"1 1\" stroke-dashoffset=\"1e5\" transform=\"scale(1e5)\"/>", "")]
    [InlineData("<line stroke=\"#000\" stroke-miterlimit=\"1e300\"/>", "")]
    [InlineData("<g transform=\"scale(1e100)\"><text x=\"0\" y=\"0\">A</text></g>", "")]
    [InlineData("<g transform=\"scale(1e4)\"><g transform=\"scale(1e4)\"><text x=\"0\" y=\"0\">A</text></g></g>", "")]
    [InlineData("<text x=\"0\" y=\"0\">A</text>", " viewBox=\"0 0 1e-300 1e-300\"")]
    public void SvgTranslator_TryTranslate_DerivedNumbersOutOfRange_ReasonNoDrawing(string body, string viewBox)
    {
        // Arrange: the view box of the root is replaced when the case brings its own
        var svg = Svg(body);
        if (viewBox.Length > 0)
        {
            svg = svg.Replace(" viewBox=\"0 0 200 100\"", viewBox, StringComparison.Ordinal);
        }

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains("out of range", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a dash list of more entries than a drawing can use is refused, so that a long list cannot be copied into
    ///     every path of a picture.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_DashListTooLong_ReasonNoDrawing()
    {
        // Arrange
        var list = string.Join(' ', Enumerable.Repeat("1", 300));

        // Act
        var reason = Refused(Svg($"<line x2=\"9\" stroke=\"#000\" stroke-dasharray=\"{list}\"/>"));

        // Assert
        Assert.Contains("dash", reason, StringComparison.Ordinal);
    }

    // ----- lists of numbers -----

    /// <summary>
    ///     Proves that a <c>viewBox</c> with more than its four numbers is refused for the root and for a marker, however long
    ///     the list, with a reason and no drawing, and that a list of millions of numbers is refused when the fifth is read
    ///     (it is neither collected nor parsed).
    /// </summary>
    [Theory]
    [InlineData(5, "root")]
    [InlineData(2_000_000, "root")]
    [InlineData(5, "marker")]
    [InlineData(2_000_000, "marker")]
    public void SvgTranslator_TryTranslate_ViewBoxWithMoreThanFourNumbers_ReasonNoDrawing(int count, string where)
    {
        // Arrange: a viewBox that starts with a valid box and goes on
        var list = "0 0 200 100" + string.Concat(Enumerable.Repeat(" 1", count - 4));
        var svg = where == "root"
            ? Svg("<rect width=\"5\" height=\"5\"/>").Replace("viewBox=\"0 0 200 100\"", $"viewBox=\"{list}\"", StringComparison.Ordinal)
            : Svg($"<defs><marker id=\"a\" viewBox=\"{list}\" markerWidth=\"6\" markerHeight=\"6\"><rect width=\"1\" height=\"1\"/></marker></defs><path d=\"M 20 50 L 100 50\" stroke=\"#000\" marker-end=\"url(#a)\"/>");

        // Act
        var reason = Refused(svg);

        // Assert: refused because of the count, not because a number is wrong
        Assert.Contains("viewBox list has more than 4 numbers", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the arguments of a transform function are limited to the count that the function takes (6 for
    ///     <c>matrix</c>, 3 for <c>rotate</c>, 2 for <c>translate</c> and <c>scale</c>, 1 for <c>skewX</c> and <c>skewY</c>):
    ///     one more is refused with a reason and no drawing, and so is a list of millions of numbers.
    /// </summary>
    [Theory]
    [InlineData("matrix", 6)]
    [InlineData("rotate", 3)]
    [InlineData("translate", 2)]
    [InlineData("scale", 2)]
    [InlineData("skewX", 1)]
    [InlineData("skewY", 1)]
    public void SvgTranslator_TryTranslate_TransformWithTooManyArguments_ReasonNoDrawing(string function, int maximum)
    {
        // Arrange
        var oneMore = string.Join(' ', Enumerable.Repeat("1", maximum + 1));
        var millions = string.Concat(Enumerable.Repeat("1 ", 2_000_000));

        // Act
        var reason = Refused(Svg($"<rect width=\"5\" height=\"5\" transform=\"{function}({oneMore})\"/>"));
        var hugeReason = Refused(Svg($"<rect width=\"5\" height=\"5\" transform=\"{function}({millions})\"/>"));

        // Assert
        Assert.Contains($"transform argument list has more than {maximum} numbers", reason, StringComparison.Ordinal);
        Assert.Contains($"transform argument list has more than {maximum} numbers", hugeReason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a transform function that is not known is refused as not understood, without its arguments being read,
    ///     however many there are.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_UnknownTransformFunctionWithMillionsOfArguments_NotUnderstood()
    {
        // Arrange
        var millions = string.Concat(Enumerable.Repeat("1 ", 2_000_000));

        // Act
        var reason = Refused(Svg($"<rect width=\"5\" height=\"5\" transform=\"wobble({millions})\"/>"));

        // Assert
        Assert.Contains("is not understood", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the lists of the largest valid length still work: a <c>matrix</c> of six numbers, a <c>rotate</c> of
    ///     three, and a <c>viewBox</c> of four, with separators of commas and white space in any mix.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ListsOfTheLargestValidLength_AreRead()
    {
        // Arrange
        var svg = Svg("<rect width=\"5\" height=\"5\" transform=\"matrix(1,0 ,0\t1\n10,20) rotate(0 , 0 0)\"/>").Replace("viewBox=\"0 0 200 100\"", "viewBox=\"0,0 200\t100\"", StringComparison.Ordinal);

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: the matrix moved the rectangle by 10 and 20
        Assert.Equal(10, path.Coordinates[0], 9);
        Assert.Equal(20, path.Coordinates[1], 9);
    }

    // ----- keyword properties -----

    /// <summary>
    ///     Proves that a <c>fill-rule</c> that is not <c>nonzero</c> or <c>evenodd</c> is ignored, so that the rule of the
    ///     parent is kept (the property is inherited), whether the invalid value is an attribute or in a style; that a valid
    ///     value (in any case) replaces the inherited one; and that an invalid value without a parent rule leaves the initial
    ///     <c>nonzero</c>.
    /// </summary>
    [Theory]
    [InlineData("<g fill-rule=\"evenodd\"><rect width=\"5\" height=\"5\" fill-rule=\"invalid\"/></g>", true)]
    [InlineData("<g fill-rule=\"evenodd\"><rect width=\"5\" height=\"5\" style=\"fill-rule: bogus\"/></g>", true)]
    [InlineData("<g fill-rule=\"evenodd\"><rect width=\"5\" height=\"5\" fill-rule=\"\"/></g>", true)]
    [InlineData("<g fill-rule=\"evenodd\"><rect width=\"5\" height=\"5\" fill-rule=\"nonzero\"/></g>", false)]
    [InlineData("<g fill-rule=\"nonzero\"><rect width=\"5\" height=\"5\" fill-rule=\"EvenOdd\"/></g>", true)]
    [InlineData("<g fill-rule=\"evenodd\"><g fill-rule=\"nonsense\"><rect width=\"5\" height=\"5\"/></g></g>", true)]
    [InlineData("<rect width=\"5\" height=\"5\" fill-rule=\"invalid\"/>", false)]
    public void SvgTranslator_TryTranslate_FillRule_InvalidValueIsIgnoredAndTheInheritedRuleKept(string body, bool evenOdd)
    {
        // Act
        var path = OnlyPath(Translate(Svg(body)));

        // Assert
        Assert.Equal(evenOdd, path.EvenOdd);
    }

    /// <summary>
    ///     Proves that the other keyword properties (<c>text-anchor</c>, <c>font-style</c>, and <c>visibility</c>) keep the
    ///     value that they inherit when their own value is invalid, as CSS says, and are not reset to their initial values
    ///     (<c>xml:space</c> needs no case: the XML reader refuses an invalid value, and the SVG is drawn as pixels).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_KeywordProperties_InvalidValueIsIgnoredAndTheInheritedValueKept()
    {
        // Arrange: a group with each property, and a text and a rectangle in it that give an invalid value of their own
        var svg = Svg(
            "<g text-anchor=\"middle\" font-style=\"italic\" xml:space=\"preserve\">" +
            "<text x=\"100\" y=\"20\" font-size=\"10\" text-anchor=\"sideways\" font-style=\"slanted\">a  b</text></g>" +
            "<g visibility=\"hidden\"><rect width=\"5\" height=\"5\" visibility=\"maybe\"/></g>" +
            "<rect x=\"10\" width=\"5\" height=\"5\" visibility=\"maybe\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the text is centered, italic, and keeps its white space; the rectangle in the hidden group stays hidden;
        // the rectangle of its own has the initial visibility (visible)
        Assert.Equal(2, drawing.Ops.Count);
        var text = Assert.IsType<VectorText>(drawing.Ops[0]);
        Assert.Equal("a  b", text.Text);
        Assert.True(text.Face.Italic);
        Assert.Equal(100 - (Width("a  b", 10, italic: true) / 2), text.E, 6);
        Assert.Equal(10, Assert.IsType<VectorPath>(drawing.Ops[1]).Coordinates[0], 9);
    }

    // ----- repeatable output -----

    /// <summary>
    ///     Proves that the same SVG gives the same drawing every time, so that the PDF file is the same.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_SameInput_SameDrawing()
    {
        // Arrange
        var svg = Svg("<g transform=\"translate(5 5)\"><path d=\"M0 0 C10 0 20 10 30 10 A5 5 0 0 1 40 10 Z\" fill=\"#ececff\" stroke=\"#9370db\"/><text x=\"3\" y=\"4\" text-anchor=\"middle\">Check</text></g>");

        // Act
        var first = Dump(Translate(svg));
        var second = Dump(Translate(svg));

        // Assert
        Assert.Equal(first, second);
        Assert.Contains("T 'Check'", first, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a null argument is refused with an exception that names it (a programming error, not a content error).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_NullArguments_Throw()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => SvgTranslator.TryTranslate(null!, 1, 1, Fonts, 1, out _, out _, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => SvgTranslator.TryTranslate("<svg/>", 1, 1, null!, 1, out _, out _, cancellationToken: TestContext.Current.CancellationToken));
    }
}
