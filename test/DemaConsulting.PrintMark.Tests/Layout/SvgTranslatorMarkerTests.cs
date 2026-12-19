using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the markers of the SVG translator (<c>marker-start</c>, <c>marker-mid</c>, <c>marker-end</c> on a path, line,
///     polyline, or polygon): placement, direction, units, view box, clip, inheritance, every use that cannot be drawn exactly
///     returning a reason and no drawing, and hostile input (a marker that uses a marker, huge counts). The translator takes SVG
///     text, so none of these tests needs CanvasNet or a file.
/// </summary>
public class SvgTranslatorMarkerTests
{
    private const string Arrow = "<marker id=\"a\" markerWidth=\"10\" markerHeight=\"7\" refX=\"10\" refY=\"3.5\" orient=\"auto\"><polygon points=\"0 0, 10 3.5, 0 7\" fill=\"#000\"/></marker>";

    private static readonly FontLibrary Fonts = FontLibrary.Default;

    private static string Svg(string body, string attributes = "") =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"{attributes}>{body}</svg>";

    private static VectorDrawing Translate(string svg, int maxOperations = SvgTranslator.DefaultMaxOperations)
    {
        var translated = SvgTranslator.TryTranslate(svg, 200, 100, Fonts, maxOperations, out var drawing, out var reason);
        Assert.True(translated, reason);
        return drawing!;
    }

    private static string Refused(string svg, int maxOperations = SvgTranslator.DefaultMaxOperations)
    {
        var translated = SvgTranslator.TryTranslate(svg, 200, 100, Fonts, maxOperations, out var drawing, out var reason);
        Assert.False(translated);
        Assert.Null(drawing);
        Assert.NotEmpty(reason);
        return reason;
    }

    private static void AssertNumbers(IReadOnlyList<double> expected, IReadOnlyList<double> actual, double tolerance = 1e-9)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance, $"Element {i}: expected {expected[i]}, actual {actual[i]}");
        }
    }

    private static IEnumerable<VectorPath> Paths(VectorDrawing drawing) => drawing.Ops.OfType<VectorPath>();

    /// <summary>
    ///     Writes the kinds of the operations in order (P path, T text, [ clip start, ] clip end).
    /// </summary>
    private static string Kinds(VectorDrawing drawing) =>
        string.Concat(drawing.Ops.Select(op => op switch { VectorPath => 'P', VectorText => 'T', VectorClipStart => '[', VectorClipEnd => ']', _ => '?' }));

    // ----- placement -----

    /// <summary>
    ///     Proves that the end marker of a horizontal line sits with its reference point on the end of the line, in a clip of
    ///     its box that is drawn after the line, with the shape moved by exactly the offset of the reference point.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerEnd_Horizontal_ReferencePointOnTheEndInAClip()
    {
        // Arrange
        var svg = Svg($"<defs>{Arrow}</defs><path d=\"M 20 50 L 120 50\" stroke=\"#000\" stroke-width=\"1\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the line, then the clip of the box (10 by 7 with the reference point 10, 3.5 on the end), the head, the end of the clip
        Assert.Equal("P[P]", Kinds(drawing));
        var clip = (VectorClipStart)drawing.Ops[1];
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], clip.Verbs);
        AssertNumbers([110, 46.5, 120, 46.5, 120, 53.5, 110, 53.5], clip.Coordinates);
        var head = (VectorPath)drawing.Ops[2];
        AssertNumbers([110, 46.5, 120, 50, 110, 53.5], head.Coordinates.Take(6).ToArray());
        Assert.Equal(new Rgb(0, 0, 0), head.Fill);
        Assert.Null(head.Stroke);
    }

    /// <summary>
    ///     Proves that <c>orient="auto"</c> turns the marker along the line: on a line that goes down, the head points down.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerEnd_AutoOnALineGoingDown_TurnedByNinetyDegrees()
    {
        // Arrange
        var svg = Svg($"<defs>{Arrow}</defs><line x1=\"50\" y1=\"10\" x2=\"50\" y2=\"60\" stroke=\"#000\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the tip is on the end of the line and the base is above it
        var head = (VectorPath)drawing.Ops[2];
        AssertNumbers([53.5, 50, 50, 60, 46.5, 50], head.Coordinates.Take(6).ToArray());
    }

    /// <summary>
    ///     Proves that the marker is scaled by the stroke width of the shape by default and keeps its size with
    ///     <c>markerUnits="userSpaceOnUse"</c>.
    /// </summary>
    [Theory]
    [InlineData("", 2.0)]
    [InlineData(" markerUnits=\"strokeWidth\"", 2.0)]
    [InlineData(" markerUnits=\"userSpaceOnUse\"", 1.0)]
    public void SvgTranslator_TryTranslate_Marker_Units_ScaleByStrokeWidthOrNot(string units, double scale)
    {
        // Arrange
        var marker = Arrow.Replace("<marker id=\"a\"", "<marker id=\"a\"" + units, StringComparison.Ordinal);
        var svg = Svg($"<defs>{marker}</defs><path d=\"M 20 50 L 120 50\" stroke=\"#000\" stroke-width=\"2\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the base of the head is the length of the marker (10) times the scale behind the end
        var head = (VectorPath)drawing.Ops[2];
        AssertNumbers([120 - (10 * scale), 50 - (3.5 * scale)], head.Coordinates.Take(2).ToArray());
        var clip = (VectorClipStart)drawing.Ops[1];
        AssertNumbers([120 - (10 * scale), 50 - (3.5 * scale)], clip.Coordinates.Take(2).ToArray());
    }

    /// <summary>
    ///     Proves that a <c>viewBox</c> scales the content into the box (here 10 units into 6) and that the reference point is
    ///     given in the units of the <c>viewBox</c>.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_ViewBox_ContentScaledIntoTheBox()
    {
        // Arrange
        var svg = Svg("<defs><marker id=\"a\" viewBox=\"0 0 10 10\" markerWidth=\"6\" markerHeight=\"6\" refX=\"10\" refY=\"5\" orient=\"auto\"><path d=\"M0 0 L10 5 L0 10 z\" fill=\"#ea580c\"/></marker></defs><path d=\"M 20 50 L 100 50\" stroke=\"#000\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the tip (10, 5) of the head is on the end of the line; the whole head is 6 units long
        var clip = (VectorClipStart)drawing.Ops[1];
        AssertNumbers([94, 47, 100, 47, 100, 53, 94, 53], clip.Coordinates);
        var head = (VectorPath)drawing.Ops[2];
        AssertNumbers([94, 47, 100, 50, 94, 53], [head.Coordinates[0], head.Coordinates[1], head.Coordinates[2], head.Coordinates[3], head.Coordinates[4], head.Coordinates[5]]);
    }

    /// <summary>
    ///     Proves that a view box that does not have the shape of the box is centered with the whole content visible: the box
    ///     is 20 by 20, the view box 10 by 5 scales by 2 and is shifted down by 5.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_ViewBoxOfAnotherShape_CenteredAndWholeContentVisible()
    {
        // Arrange: the reference point is the middle of the left edge of the view box (0, 2.5), the stroke width scales by 0.5
        var svg = Svg("<defs><marker id=\"a\" viewBox=\"0 0 10 5\" markerWidth=\"20\" markerHeight=\"20\" refX=\"0\" refY=\"2.5\"><path d=\"M0 0 L1 0 L1 1 z\" fill=\"#000\"/></marker></defs><path d=\"M 50 50 L 80 50\" stroke=\"#000\" stroke-width=\"0.5\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the clip is the whole box (20 by 20 scaled by 0.5) around the reference point, which is centered vertically
        var clip = (VectorClipStart)drawing.Ops[1];
        AssertNumbers([80, 45, 90, 45, 90, 55, 80, 55], clip.Coordinates);
        var head = (VectorPath)drawing.Ops[2];
        AssertNumbers([80, 47.5, 81, 47.5, 81, 48.5], head.Coordinates.Take(6).ToArray());
    }

    /// <summary>
    ///     Proves that a marker with <c>overflow="visible"</c> (or <c>auto</c>) is not clipped, and that the default (and
    ///     <c>hidden</c> and <c>scroll</c>) is.
    /// </summary>
    [Theory]
    [InlineData("", "P[P]")]
    [InlineData(" overflow=\"hidden\"", "P[P]")]
    [InlineData(" overflow=\"scroll\"", "P[P]")]
    [InlineData(" overflow=\"visible\"", "PP")]
    [InlineData(" overflow=\"auto\"", "PP")]
    public void SvgTranslator_TryTranslate_Marker_Overflow_ClipOnlyWhenNotVisible(string overflow, string expected)
    {
        // Arrange
        var marker = Arrow.Replace("<marker id=\"a\"", "<marker id=\"a\"" + overflow, StringComparison.Ordinal);
        var svg = Svg($"<defs>{marker}</defs><path d=\"M 20 50 L 120 50\" stroke=\"#000\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(expected, Kinds(drawing));
    }

    /// <summary>
    ///     Proves that the start, middle, and end markers of a polyline are placed at the first vertex, every vertex between,
    ///     and the last vertex, in that order, with the middle ones counted exactly.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Polyline_StartMidEnd_FirstMiddleLastVertices()
    {
        // Arrange: four vertices; three different markers that are one dot each
        var svg = Svg(
            "<defs><marker id=\"s\" markerWidth=\"2\" markerHeight=\"2\" refX=\"1\" refY=\"1\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#f00\"/></marker>"
            + "<marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" refX=\"1\" refY=\"1\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#0f0\"/></marker>"
            + "<marker id=\"e\" markerWidth=\"2\" markerHeight=\"2\" refX=\"1\" refY=\"1\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#00f\"/></marker></defs>"
            + "<polyline points=\"10,10 30,10 30,40 60,40\" fill=\"none\" stroke=\"#000\" marker-start=\"url(#s)\" marker-mid=\"url(#m)\" marker-end=\"url(#e)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the line, the start (red) at 10,10, the middle (green) at 30,10 and 30,40, the end (blue) at 60,40
        var dots = Paths(drawing).Skip(1).ToList();
        Assert.Equal([new Rgb(255, 0, 0), new Rgb(0, 255, 0), new Rgb(0, 255, 0), new Rgb(0, 0, 255)], dots.Select(dot => dot.Fill!.Value).ToArray());
        Assert.Equal([9.0, 9.0], dots[0].Coordinates.Take(2).ToArray());
        Assert.Equal([29.0, 9.0], dots[1].Coordinates.Take(2).ToArray());
        Assert.Equal([29.0, 39.0], dots[2].Coordinates.Take(2).ToArray());
        Assert.Equal([59.0, 39.0], dots[3].Coordinates.Take(2).ToArray());
    }

    /// <summary>
    ///     Proves that a middle vertex is turned halfway between the incoming and the outgoing direction.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerMid_AtACorner_HalfwayBetweenTheDirections()
    {
        // Arrange: the corner at (10, 0) turns from east to south: 45 degrees; the marker is a unit stroke along its x axis
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" orient=\"auto\" overflow=\"visible\"><path d=\"M0 0 L1 0\" stroke=\"#000\"/></marker></defs><polyline points=\"0,0 10,0 10,10\" fill=\"none\" marker-mid=\"url(#m)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the only path is the marker's (the polyline has no stroke); it starts at the corner and points at 45 degrees
        var mark = Assert.Single(Paths(drawing));
        AssertNumbers([10, 0, 10 + Math.Cos(Math.PI / 4), Math.Sin(Math.PI / 4)], mark.Coordinates);
    }

    /// <summary>
    ///     Proves that the start of a polygon takes the direction between the closing segment and the first segment, and that
    ///     the end marker is on the same vertex with the same direction.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Polygon_StartAndEnd_SameVertexBothSidesOfTheClosingSegment()
    {
        // Arrange: a square; at the first corner the closing segment arrives going north and the first segment leaves going east
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" orient=\"auto\" overflow=\"visible\"><path d=\"M0 0 L1 0\" stroke=\"#000\"/></marker></defs><polygon points=\"10,10 30,10 30,30 10,30\" fill=\"none\" marker-start=\"url(#m)\" marker-end=\"url(#m)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: both markers are at (10, 10) and point 45 degrees toward north-east (-45 degrees)
        var marks = Paths(drawing).ToList();
        Assert.Equal(2, marks.Count);
        Assert.All(marks, mark => AssertNumbers([10, 10, 10 + Math.Cos(-Math.PI / 4), 10 + Math.Sin(-Math.PI / 4)], mark.Coordinates));
    }

    /// <summary>
    ///     Proves that <c>orient="auto-start-reverse"</c> turns the start marker around and leaves the end marker, and that a
    ///     fixed angle turns the marker by that angle whatever the path does.
    /// </summary>
    [Theory]
    [InlineData("auto-start-reverse", -1.0, 0.0, 11.0, 0.0)]
    [InlineData("auto", 1.0, 0.0, 11.0, 0.0)]
    [InlineData("90", 0.0, 1.0, 10.0, 1.0)]
    [InlineData("90deg", 0.0, 1.0, 10.0, 1.0)]
    [InlineData("0", 1.0, 0.0, 11.0, 0.0)]
    public void SvgTranslator_TryTranslate_Marker_Orient_StartAndEndDirections(string orient, double startX, double startY, double endX, double endY)
    {
        // Arrange: a horizontal line from (0, 0) to (10, 0) with a unit marker at both ends
        var svg = Svg($"<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" orient=\"{orient}\" overflow=\"visible\"><path d=\"M0 0 L1 0\" stroke=\"#000\"/></marker></defs><line x1=\"0\" y1=\"0\" x2=\"10\" y2=\"0\" marker-start=\"url(#m)\" marker-end=\"url(#m)\"/>");

        // Act
        var marks = Paths(Translate(svg)).ToList();

        // Assert: each marker's unit stroke goes from the vertex in the direction that the orientation gives
        AssertNumbers([0, 0, startX, startY], marks[0].Coordinates);
        AssertNumbers([10, 0, endX, endY], marks[1].Coordinates);
    }

    /// <summary>
    ///     Proves that the curves that an arc is split into are one vertex: a middle marker on a path with one arc is not
    ///     placed at the joints of the curves.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerMid_OnAnArc_NotAtTheJointsOfItsCurves()
    {
        // Arrange: a half circle is two curves; the path has only the two vertices at its ends
        var svg = Svg($"<defs>{Arrow}</defs><path d=\"M 20 50 A 20 20 0 0 1 60 50\" fill=\"none\" stroke=\"#000\" marker-mid=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: no marker at all, and the arc itself is drawn
        Assert.Equal("P", Kinds(drawing));
    }

    /// <summary>
    ///     Proves that markers sit on the ends of every command of a path with lines and curves, including a move in the middle
    ///     (a vertex that is a middle vertex) and a closed subpath, and that the vertex count is exact.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerMid_PathWithMoveCurveAndClose_OneMarkerPerVertex()
    {
        // Arrange: vertices: M(0,0) L(10,0) C..(20,10) M(30,30) L(40,30) Z(30,30) = six; middle ones are the four between
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" overflow=\"visible\"><rect width=\"2\" height=\"2\"/></marker></defs><path d=\"M0 0 L10 0 C12 0 20 5 20 10 M30 30 L40 30 Z\" fill=\"none\" marker-mid=\"url(#m)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(4, Paths(drawing).Count());
    }

    /// <summary>
    ///     Proves that a marker on a curve follows the tangent of the curve at its end (the direction from the last control
    ///     point), not the line from the start to the end.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerEnd_OnACurve_FollowsTheFinalTangent()
    {
        // Arrange: the last control point is straight above the end, so the curve arrives going down (90 degrees)
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" orient=\"auto\" overflow=\"visible\"><path d=\"M0 0 L1 0\" stroke=\"#000\"/></marker></defs><path d=\"M 10 10 C 40 10 50 10 50 40\" fill=\"none\" marker-end=\"url(#m)\"/>");

        // Act
        var mark = Assert.Single(Paths(Translate(svg)));

        // Assert
        AssertNumbers([50, 40, 50, 41], mark.Coordinates);
    }

    /// <summary>
    ///     Proves that a final control point equal to the end takes the direction from the previous distinct control point.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_MarkerEnd_ControlPointOnTheEnd_UsesThePreviousDistinctPoint()
    {
        // Arrange: the second control point is the end; the first is straight above it
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" orient=\"auto\" overflow=\"visible\"><path d=\"M0 0 L1 0\" stroke=\"#000\"/></marker></defs><path d=\"M 10 10 C 50 10 50 40 50 40\" fill=\"none\" marker-end=\"url(#m)\"/>");

        // Act
        var mark = Assert.Single(Paths(Translate(svg)));

        // Assert: from (50, 10) to (50, 40) is straight down
        AssertNumbers([50, 40, 50, 41], mark.Coordinates);
    }

    // ----- where markers come from -----

    /// <summary>
    ///     Proves that a marker may be defined after the shape that uses it, that it may sit outside <c>defs</c> (it is never
    ///     drawn by itself), and that the first of two markers with the same id is the one used.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_DefinedLaterOutsideDefsAndDuplicated_FirstOneUsedAndNeverDrawnItself()
    {
        // Arrange
        var svg = Svg(
            "<path d=\"M 20 50 L 120 50\" stroke=\"#000\" marker-end=\"url(#a)\"/>"
            + "<marker id=\"a\" markerWidth=\"2\" markerHeight=\"2\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#f00\"/></marker>"
            + "<marker id=\"a\" markerWidth=\"2\" markerHeight=\"2\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#00f\"/></marker>");

        // Act
        var paths = Paths(Translate(svg)).ToList();

        // Assert: the line and one red marker, and nothing from the marker elements themselves
        Assert.Equal(2, paths.Count);
        Assert.Equal(new Rgb(255, 0, 0), paths[1].Fill);
    }

    /// <summary>
    ///     Proves that markers are inherited: from a group, from the <c>style</c> attribute, and from the shorthand property
    ///     <c>marker</c> (which sets all three), and that shapes that cannot have markers ignore them.
    /// </summary>
    [Theory]
    [InlineData("<g marker-end=\"url(#a)\"><path d=\"M 20 50 L 120 50\" stroke=\"#000\"/><rect width=\"5\" height=\"5\"/></g>", 3)]
    [InlineData("<path d=\"M 20 50 L 120 50\" stroke=\"#000\" style=\"marker-end:url(#a)\"/>", 2)]
    [InlineData("<path d=\"M 20 50 L 70 50 L 120 50\" stroke=\"#000\" style=\"marker:url(#a)\"/>", 4)]
    [InlineData("<g marker-end=\"url(#a)\"><path d=\"M 20 50 L 120 50\" stroke=\"#000\" marker-end=\"none\"/></g>", 1)]
    public void SvgTranslator_TryTranslate_Marker_Inherited_AndShapesWithoutMarkersIgnoreIt(string body, int operations)
    {
        // Arrange: the marker is not clipped, so that a head is one operation
        var svg = Svg($"<defs>{Arrow.Replace("orient=\"auto\"", "orient=\"auto\" overflow=\"visible\"", StringComparison.Ordinal)}</defs>{body}");

        // Act
        var drawing = Translate(svg);

        // Assert: lines, rectangles, and heads
        Assert.Equal(operations, drawing.Ops.Count);
    }

    /// <summary>
    ///     Proves that the content of a marker takes what it inherits from its own surroundings (the root here), not from the
    ///     shape that uses it.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_ContentInheritsFromTheMarkersSurroundingsNotFromTheShape()
    {
        // Arrange: the root fills red; the shape fills blue; the marker's shape has no fill of its own
        var svg = Svg(
            "<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" overflow=\"visible\"><rect width=\"2\" height=\"2\"/></marker></defs>"
            + "<path d=\"M 10 10 L 50 10\" fill=\"#0000ff\" stroke=\"#000\" marker-end=\"url(#m)\"/>",
            " fill=\"#ff0000\"");

        // Act
        var paths = Paths(Translate(svg)).ToList();

        // Assert
        Assert.Equal(new Rgb(255, 0, 0), paths[1].Fill);
    }

    /// <summary>
    ///     Proves that the transform of the shape and the scaling of the root apply to the markers and to the stroke width of
    ///     their content.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_UnderTransformAndScaledRoot_FollowsBoth()
    {
        // Arrange: the root view box is half the size of the picture (scale 2); the group moves by (5, 5); the marker has a
        // stroked unit line, and the shape has a stroke width of 3 (so the marker line is 3 wide, 6 in the drawing)
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 100 50\">"
            + "<defs><marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" overflow=\"visible\"><path d=\"M0 0 L1 0\" stroke=\"#000\" stroke-width=\"1\"/></marker></defs>"
            + "<g transform=\"translate(5 5)\"><path d=\"M 10 10 L 30 10\" stroke=\"#000\" stroke-width=\"3\" marker-end=\"url(#m)\"/></g></svg>";

        // Act
        var paths = Paths(Translate(svg)).ToList();

        // Assert: the end is (30 + 5, 10 + 5) times 2; the marker line goes 3 units (6 in the drawing) to the right and is 6 wide
        AssertNumbers([70, 30, 76, 30], paths[1].Coordinates);
        Assert.Equal(6, paths[1].StrokeWidth, 9);
        Assert.Equal(6, paths[0].StrokeWidth, 9);
    }

    /// <summary>
    ///     Proves that the dashes of a stroked marker are scaled with the marker.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_StrokedContentWithDashes_DashesScaledWithTheMarker()
    {
        // Arrange
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"4\" markerHeight=\"4\" overflow=\"visible\"><path d=\"M0 0 L4 0\" stroke=\"#000\" stroke-dasharray=\"2 1\" stroke-dashoffset=\"0.5\"/></marker></defs><path d=\"M 10 10 L 50 10\" stroke=\"#000\" stroke-width=\"3\" marker-end=\"url(#m)\"/>");

        // Act
        var mark = Paths(Translate(svg)).ElementAt(1);

        // Assert
        AssertNumbers([6, 3], mark.Dash);
        Assert.Equal(1.5, mark.DashPhase, 9);
    }

    /// <summary>
    ///     Proves that text in a marker is placed with the transform of the marker.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_TextContent_PlacedWithTheMarkerTransform()
    {
        // Arrange: the marker is a letter of size 2 that is scaled by the stroke width 4
        var svg = Svg("<defs><marker id=\"m\" markerWidth=\"3\" markerHeight=\"3\" overflow=\"visible\"><text x=\"0\" y=\"2\" font-size=\"2\">A</text></marker></defs><path d=\"M 10 10 L 50 10\" stroke=\"#000\" stroke-width=\"4\" marker-end=\"url(#m)\"/>");

        // Act
        var text = Assert.Single(Translate(svg).Ops.OfType<VectorText>());

        // Assert: scale 4, then the baseline (0, 2) is at (50, 10 + 8)
        AssertNumbers([4, 0, 0, 4], [text.A, text.B, text.C, text.D]);
        Assert.Equal(50, text.E, 9);
        Assert.Equal(18, text.F, 9);
        Assert.Equal(2, text.Size);
    }

    /// <summary>
    ///     Proves that a marker with no box is not drawn and a marker that has no content draws nothing, and that the shape
    ///     itself is still drawn.
    /// </summary>
    [Theory]
    [InlineData("<marker id=\"a\" markerWidth=\"0\" markerHeight=\"5\"><rect width=\"2\" height=\"2\"/></marker>")]
    [InlineData("<marker id=\"a\" markerWidth=\"5\" markerHeight=\"-1\"><rect width=\"2\" height=\"2\"/></marker>")]
    [InlineData("<marker id=\"a\" markerWidth=\"5\" markerHeight=\"5\"/>")]
    public void SvgTranslator_TryTranslate_Marker_NoBoxOrNoContent_OnlyTheShapeIsDrawn(string marker)
    {
        // Arrange
        var svg = Svg($"<defs>{marker}</defs><path d=\"M 20 50 L 120 50\" stroke=\"#000\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal("P", Kinds(drawing));
    }

    /// <summary>
    ///     Proves that a marker is not placed when the stroke width of the shape is zero (the marker is scaled to nothing), and
    ///     that a shape that is not drawn (no stroke and no fill) still gets its markers.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_ZeroStrokeWidthNone_ShapeWithoutPaintStillHasMarkers()
    {
        // Arrange
        var svg = Svg($"<defs>{Arrow}</defs><path d=\"M 20 50 L 120 50\" fill=\"none\" stroke-width=\"0\" marker-end=\"url(#a)\"/><path d=\"M 20 80 L 120 80\" fill=\"none\" marker-end=\"url(#a)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: only the second path's head (inside its clip): no line is drawn without a stroke
        Assert.Equal("[P]", Kinds(drawing));
    }

    // ----- what falls back -----

    /// <summary>
    ///     Proves that every use of a marker that cannot be drawn exactly returns a reason that says why, and no drawing.
    /// </summary>
    [Theory]
    [InlineData("<path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(#nope)\"/>", "marker 'nope'")]
    [InlineData("<path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(other.svg#a)\"/>", "not a reference")]
    [InlineData("<path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"banana\"/>", "not a reference")]
    [InlineData("<path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(#a) url(#a)\"/>", "not a reference")]
    [InlineData("<path d=\"M 0 0 L 9 9\" stroke=\"#000\" opacity=\"0.5\" marker-end=\"url(#a)\"/>", "opacity")]
    [InlineData("<path d=\"M 0 0\" stroke=\"#000\" marker-end=\"url(#a)\"/>", "single point")]
    [InlineData("<path d=\"M 0 0 L 9 9\" fill=\"none\" transform=\"scale(2 1)\" marker-end=\"url(#s)\"/>", "unevenly")]
    public void SvgTranslator_TryTranslate_Marker_UseThatCannotBeDrawn_ReasonNoDrawing(string body, string expected)
    {
        // Arrange: a good marker "a" and a stroked one "s"
        var svg = Svg($"<defs>{Arrow}<marker id=\"s\" markerWidth=\"5\" markerHeight=\"5\"><path d=\"M0 0 L5 5\" stroke=\"#000\"/></marker></defs>{body}");

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a marker with an attribute value that is not understood returns a reason, and no drawing.
    /// </summary>
    [Theory]
    [InlineData(" orient=\"banana\"", "orient")]
    [InlineData(" orient=\"1rad\"", "orient")]
    [InlineData(" markerUnits=\"em\"", "markerUnits")]
    [InlineData(" overflow=\"inherit\"", "overflow")]
    [InlineData(" preserveAspectRatio=\"none\" viewBox=\"0 0 5 5\"", "preserveAspectRatio")]
    [InlineData(" viewBox=\"0 0 0 5\"", "viewBox")]
    [InlineData(" viewBox=\"0 0 5\"", "viewBox")]
    [InlineData(" transform=\"scale(2)\"", "transform")]
    [InlineData(" clip-path=\"url(#c)\"", "clip-path")]
    [InlineData(" refX=\"50%\"", "refX")]
    [InlineData(" fill=\"url(#g)\"", "gradient")]
    public void SvgTranslator_TryTranslate_Marker_AttributeNotUnderstood_ReasonNoDrawing(string attributes, string expected)
    {
        // Arrange
        var svg = Svg($"<defs><marker id=\"a\" markerWidth=\"5\" markerHeight=\"5\"{attributes}><rect width=\"2\" height=\"2\"/></marker></defs><path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(#a)\"/>");

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a marker whose content uses a marker returns a reason (which also keeps a marker that refers to itself
    ///     from repeating without end), whether the reference is written in the marker or inherited from its surroundings.
    /// </summary>
    [Theory]
    [InlineData("<defs><marker id=\"a\" markerWidth=\"5\" markerHeight=\"5\"><path d=\"M0 0 L5 5\" stroke=\"#000\" marker-end=\"url(#a)\"/></marker></defs><path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(#a)\"/>", "")]
    [InlineData("<defs><marker id=\"a\" markerWidth=\"5\" markerHeight=\"5\"><path d=\"M0 0 L5 5\" stroke=\"#000\" marker-start=\"url(#b)\"/></marker><marker id=\"b\" markerWidth=\"5\" markerHeight=\"5\"><path d=\"M0 0 L5 5\" stroke=\"#000\" marker-end=\"url(#a)\"/></marker></defs><path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(#a)\"/>", "")]
    [InlineData("<defs><marker id=\"a\" markerWidth=\"5\" markerHeight=\"5\"><polyline points=\"0 0 5 5\" stroke=\"#000\"/></marker></defs><path d=\"M 0 0 L 9 9\" stroke=\"#000\" marker-end=\"url(#a)\"/>", " marker-end=\"url(#a)\"")]
    public void SvgTranslator_TryTranslate_Marker_UsesAMarker_ReasonNoDrawingAndNoRecursion(string body, string rootAttributes)
    {
        // Act
        var reason = Refused(Svg(body, rootAttributes));

        // Assert
        Assert.Contains("marker that uses markers", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a marker nested too deeply to read returns a reason, and a document that defines too many markers too.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_NestedTooDeeplyOrTooManyDefinitions_ReasonNoDrawing()
    {
        // Arrange
        var deep = Svg("<defs><marker id=\"a\">" + string.Concat(Enumerable.Repeat("<g>", 80)) + string.Concat(Enumerable.Repeat("</g>", 80)) + "</marker></defs>");
        var many = Svg("<defs>" + string.Concat(Enumerable.Range(0, 300).Select(i => $"<marker id=\"m{i}\"/>")) + "</defs>");

        // Act
        var deepReason = Refused(deep);
        var manyReason = Refused(many);

        // Assert
        Assert.Contains("nested too deeply", deepReason, StringComparison.Ordinal);
        Assert.Contains("too many markers", manyReason, StringComparison.Ordinal);
    }

    // ----- hostile input -----

    /// <summary>
    ///     Proves that the markers of a path with two subpaths are placed as the SVG defines it: one start marker at the first
    ///     vertex of the path, one end marker at its last vertex, and a middle marker at every other vertex, which includes the
    ///     end of the first subpath and the start of the second (what the pixel drawing of CanvasNet does as well).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_TwoSubpaths_StartOnceEndOnceMidAtEveryOtherVertex()
    {
        // Arrange: four vertices, M(10,10) L(30,10) M(50,10) L(70,10); three markers that are one dot each
        var svg = Svg(
            "<defs><marker id=\"s\" markerWidth=\"2\" markerHeight=\"2\" refX=\"1\" refY=\"1\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#f00\"/></marker>"
            + "<marker id=\"m\" markerWidth=\"2\" markerHeight=\"2\" refX=\"1\" refY=\"1\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#0f0\"/></marker>"
            + "<marker id=\"e\" markerWidth=\"2\" markerHeight=\"2\" refX=\"1\" refY=\"1\" overflow=\"visible\"><rect width=\"2\" height=\"2\" fill=\"#00f\"/></marker></defs>"
            + "<path d=\"M10 10 L30 10 M50 10 L70 10\" fill=\"none\" stroke=\"#000\" marker-start=\"url(#s)\" marker-mid=\"url(#m)\" marker-end=\"url(#e)\"/>");

        // Act
        var dots = Paths(Translate(svg)).Skip(1).ToList();

        // Assert: the start (red) once, the two middle (green) ones at the join of the subpaths, the end (blue) once
        Assert.Equal([new Rgb(255, 0, 0), new Rgb(0, 255, 0), new Rgb(0, 255, 0), new Rgb(0, 0, 255)], dots.Select(dot => dot.Fill!.Value).ToArray());
        Assert.Equal([[9.0, 9.0], [29.0, 9.0], [49.0, 9.0], [69.0, 9.0]], dots.Select(dot => dot.Coordinates.Take(2).ToArray()).ToArray());
    }

    /// <summary>
    ///     Proves that a number of a marker that a scale makes out of range is refused: the four factors of the text of a marker
    ///     and the dashes of its stroke are checked like the numbers of the shape itself.
    /// </summary>
    [Theory]
    [InlineData("<text x=\"0\" y=\"0\">A</text>")]
    [InlineData("<path d=\"M0 0 L0 0\" fill=\"none\" stroke=\"#000\" stroke-width=\"1e-5\" stroke-dasharray=\"1 1\"/>")]
    public void SvgTranslator_TryTranslate_Marker_ContentScaledOutOfRange_ReasonNoDrawing(string content)
    {
        // Arrange: the marker is scaled by the stroke width of the shape, which is huge and the stroke of which is none
        var svg = Svg($"<defs><marker id=\"m\" markerWidth=\"10\" markerHeight=\"10\" overflow=\"visible\">{content}</marker></defs><path d=\"M10 10 L20 20\" fill=\"none\" stroke=\"none\" stroke-width=\"1e8\" marker-end=\"url(#m)\"/>");

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains("out of range", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a shape with more vertices than the operation limit allows returns a reason without drawing: a path of a
    ///     quarter of a million segments (read once, no marker is placed), and a polyline whose markers alone are too many.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_HugeCounts_ReasonNoDrawing()
    {
        // Arrange
        var path = new StringBuilder("M0 0");
        for (var i = 0; i < 250_000; i++)
        {
            path.Append(" L1 1");
        }

        var hugePath = Svg($"<defs>{Arrow}</defs><path d=\"{path}\" stroke=\"#000\" marker-end=\"url(#a)\"/>");
        var points = string.Join(' ', Enumerable.Range(0, 2000).Select(i => string.Create(CultureInfo.InvariantCulture, $"{i % 200},{i % 100}")));
        var manyMarkers = Svg($"<defs>{Arrow}</defs><polyline points=\"{points}\" fill=\"none\" marker-mid=\"url(#a)\"/>");

        // Act
        var hugeReason = Refused(hugePath);
        var markersReason = Refused(manyMarkers, 1000);

        // Assert
        Assert.Contains("too many operations", hugeReason, StringComparison.Ordinal);
        Assert.Contains("too many operations", markersReason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that many vertices that lie on one point (no direction at all) are handled in one pass, so that a hostile
    ///     polyline cannot make the translator slow, and that every one gets its marker.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_ManyVerticesWithoutLength_AllPlacedWithoutSlowdown()
    {
        // Arrange
        var points = string.Join(' ', Enumerable.Repeat("5,5", 40_000));
        var svg = Svg($"<defs><marker id=\"m\" markerWidth=\"1\" markerHeight=\"1\" overflow=\"visible\"><rect width=\"1\" height=\"1\"/></marker></defs><polyline points=\"{points}\" fill=\"none\" marker-mid=\"url(#m)\"/>");

        // Act
        var drawing = Translate(svg, 1_000_000);

        // Assert: 39998 middle vertices
        Assert.Equal(39_998, Paths(drawing).Count());
    }

    /// <summary>
    ///     Proves that the same SVG gives the same drawing every time, markers included.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Marker_SameInputTwice_EqualDrawings()
    {
        // Arrange
        var svg = Svg($"<defs>{Arrow}</defs><polyline points=\"10,10 50,20 90,80\" fill=\"none\" stroke=\"#000\" marker-start=\"url(#a)\" marker-mid=\"url(#a)\" marker-end=\"url(#a)\"/>");

        // Act
        var first = Dump(Translate(svg));
        var second = Dump(Translate(svg));

        // Assert: every field of every operation is the same, clips and text included
        Assert.Equal(first, second);
        Assert.Contains("[ MoveTo", first, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Writes a drawing as text with every field of every operation, so that two drawings can be compared exactly.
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
}
