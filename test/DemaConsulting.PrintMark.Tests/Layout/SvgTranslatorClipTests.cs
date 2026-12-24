using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.SvgTestKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the clip paths of the SVG translator: <c>clip-path="url(#id)"</c> with a <c>clipPath</c> of a rectangle, a
///     path, a circle, an ellipse, or a polygon, in user space or in the units of the bounding box, with the clip rule and the
///     transforms of the element, the group, and the clip path, and a reason that names what cannot be drawn exactly.
/// </summary>
public class SvgTranslatorClipTests
{
    private const string RectangleClip = "<clipPath id=\"c\"><rect x=\"10\" y=\"20\" width=\"30\" height=\"40\"/></clipPath>";

    private static List<string> Describe(VectorDrawing drawing) =>
        [.. drawing.Ops.Select(op => op switch
        {
            VectorClipStart => "[",
            VectorClipEnd => "]",
            VectorPath => "P",
            VectorText => "T",
            _ => "?"
        })];

    // ----- what is drawn -----

    /// <summary>
    ///     Proves that a shape with the clip path of a rectangle is drawn between the start and the end of a clip whose path
    ///     is the rectangle, in the coordinates of the drawing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_Rectangle_ClipAroundTheShape()
    {
        // Arrange
        var svg = Svg($"<defs>{RectangleClip}</defs><rect width=\"100\" height=\"50\" fill=\"#f00\" clip-path=\"url(#c)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(["[", "P", "]"], Describe(drawing));
        var clip = Assert.IsType<VectorClipStart>(drawing.Ops[0]);
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], clip.Verbs);
        AssertNumbers([10, 20, 40, 20, 40, 60, 10, 60], clip.Coordinates);
        Assert.False(clip.EvenOdd);
    }

    /// <summary>
    ///     Proves that a path, a circle, an ellipse, and a polygon are clip shapes, with the clip rule of the shape (or of the
    ///     <c>clipPath</c>), and that a shape that is not displayed adds nothing.
    /// </summary>
    /// <param name="clipPath">The <c>clipPath</c> element.</param>
    /// <param name="verbs">The number of segments of the clip path.</param>
    /// <param name="evenOdd">Whether the clip rule is even-odd.</param>
    [Theory]
    [InlineData("<clipPath id=\"c\"><path d=\"M10 10 L50 10 L30 50 Z\"/></clipPath>", 4, false)]
    [InlineData("<clipPath id=\"c\"><path clip-rule=\"evenodd\" d=\"M10 10 L50 10 L30 50 Z\"/></clipPath>", 4, true)]
    [InlineData("<clipPath id=\"c\" clip-rule=\"evenodd\"><path d=\"M10 10 L50 10 L30 50 Z\"/></clipPath>", 4, true)]
    [InlineData("<clipPath id=\"c\"><circle cx=\"30\" cy=\"30\" r=\"20\"/></clipPath>", 6, false)]
    [InlineData("<clipPath id=\"c\"><ellipse cx=\"30\" cy=\"30\" rx=\"20\" ry=\"10\"/></clipPath>", 6, false)]
    [InlineData("<clipPath id=\"c\"><polygon points=\"10,10 50,10 30,50\"/></clipPath>", 4, false)]
    [InlineData("<clipPath id=\"c\"><polyline points=\"10,10 50,10 30,50\"/></clipPath>", 3, false)]
    [InlineData("<clipPath id=\"c\"><rect width=\"10\" height=\"10\" display=\"none\"/><circle cx=\"30\" cy=\"30\" r=\"20\"/></clipPath>", 6, false)]
    [InlineData("<clipPath id=\"c\"><title>t</title><rect width=\"0\" height=\"10\"/><rect width=\"10\" height=\"10\"/></clipPath>", 5, false)]
    public void SvgTranslator_TryTranslate_ClipPath_PathCircleEllipsePolygon_ShapeAndRule(string clipPath, int verbs, bool evenOdd)
    {
        // Arrange
        var svg = Svg($"<defs>{clipPath}</defs><rect width=\"100\" height=\"50\" clip-path=\"url(#c)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var clip = Assert.IsType<VectorClipStart>(drawing.Ops[0]);
        Assert.Equal(verbs, clip.Verbs.Count);
        Assert.Equal(evenOdd, clip.EvenOdd);
    }

    /// <summary>
    ///     Proves that the clip path of a group limits all that the group draws (one clip around the children), and that the
    ///     transforms that apply to the group (its own and the ones above) apply to the clip path as well: the user space of a
    ///     clip path is that of the element that is clipped.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_Group_NestedTransformsApplyToTheClip()
    {
        // Arrange
        var svg = Svg($"<defs>{RectangleClip}</defs><g transform=\"translate(100 0)\"><g transform=\"scale(2)\" clip-path=\"url(#c)\"><rect width=\"5\" height=\"5\"/><circle cx=\"20\" cy=\"20\" r=\"3\"/></g></g>");

        // Act
        var drawing = Translate(svg);

        // Assert: translate then scale: x' = 100 + 2x, y' = 2y
        Assert.Equal(["[", "P", "P", "]"], Describe(drawing));
        var clip = Assert.IsType<VectorClipStart>(drawing.Ops[0]);
        AssertNumbers([120, 40, 180, 40, 180, 120, 120, 120], clip.Coordinates);
    }

    /// <summary>
    ///     Proves that the transform of the <c>clipPath</c> and the transform of its shape both apply (in that order), and that
    ///     the transform of the clipped element itself applies to the clip path (the user space of the element is the one after
    ///     its transform).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_TransformsOfTheClipPathItsShapeAndTheElement()
    {
        // Arrange
        var svg = Svg(
            "<defs><clipPath id=\"c\" transform=\"translate(10 0)\"><rect width=\"10\" height=\"10\" transform=\"scale(2)\"/></clipPath></defs>"
            + "<rect width=\"5\" height=\"5\" transform=\"translate(0 50)\" clip-path=\"url(#c)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the shape (10 by 10) is scaled to 20 by 20, then the clip path moves it by 10, then the element by 50
        var clip = Assert.IsType<VectorClipStart>(drawing.Ops[0]);
        AssertNumbers([10, 50, 30, 50, 30, 70, 10, 70], clip.Coordinates);
    }

    /// <summary>
    ///     Proves that a clip path in the units of the bounding box is the fraction of the box of the shape that is clipped (a
    ///     shape whose box is known), with the exact box of a curved shape, and that a shape with no width has nothing left.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_ObjectBoundingBox_FractionOfTheBoxOfTheShape()
    {
        // Arrange
        var svg = Svg(
            "<defs><clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect x=\"0.25\" y=\"0\" width=\"0.5\" height=\"1\"/></clipPath></defs>"
            + "<rect x=\"10\" y=\"20\" width=\"40\" height=\"20\" clip-path=\"url(#c)\"/>"
            + "<circle cx=\"100\" cy=\"50\" r=\"10\" clip-path=\"url(#c)\"/>"
            + "<path d=\"M0 0 H0 V10 Z\" clip-path=\"url(#c)\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: the rectangle is the middle half of the box; the circle's box is 90..110 by 40..60; the third has no width
        Assert.Equal(["[", "P", "]", "[", "P", "]"], Describe(drawing));
        AssertNumbers([20, 20, 40, 20, 40, 40, 20, 40], ((VectorClipStart)drawing.Ops[0]).Coordinates);
        AssertNumbers([95, 40, 105, 40, 105, 60, 95, 60], ((VectorClipStart)drawing.Ops[3]).Coordinates);
    }

    /// <summary>
    ///     Proves that a clip around nothing that was drawn is not left in the drawing, that an element whose clip path has no
    ///     shape draws nothing, that a clip path that is defined after its use is found, that <c>none</c> is no clip, and that
    ///     clips nest.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_EmptyNoneForwardReferenceAndNesting()
    {
        // Arrange
        var svg = Svg(
            "<rect width=\"5\" height=\"5\" fill=\"none\" clip-path=\"url(#c)\"/>"
            + "<rect width=\"5\" height=\"5\" clip-path=\"none\"/>"
            + "<g clip-path=\"url(#c)\"><g clip-path=\"url(#d)\"><rect width=\"5\" height=\"5\"/></g></g>"
            + "<rect width=\"5\" height=\"5\" clip-path=\"url(#empty)\"/>"
            + "<defs>" + RectangleClip + "<clipPath id=\"d\"><circle cx=\"5\" cy=\"5\" r=\"5\"/></clipPath><clipPath id=\"empty\"></clipPath></defs>");

        // Act
        var drawing = Translate(svg);

        // Assert: the rectangle without a clip, then the two clips around the one rectangle; nothing for the empty clip path
        Assert.Equal(["P", "[", "[", "P", "]", "]"], Describe(drawing));
    }

    /// <summary>
    ///     Proves that the clip path of text clips the text, and that a clip path on the root and on a part of a text, which the
    ///     translator does not draw, return a reason.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_TextIsClipped()
    {
        // Arrange
        var svg = Svg($"<defs>{RectangleClip}</defs><text x=\"10\" y=\"30\" clip-path=\"url(#c)\">Hi</text>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(["[", "T", "]"], Describe(drawing));
    }

    // ----- what is refused -----

    /// <summary>
    ///     Proves that a clip path that cannot be drawn exactly returns a reason that names it: an unknown clip path, several
    ///     shapes, text or a use in the clip path, a clip path that is itself clipped (or has a clipped shape), a clip rule or
    ///     units that are not understood, a clip path that is not a reference, the units of the bounding box on a group, text,
    ///     or <c>use</c>, a clip path inside a marker, and a clip path on the root or on a part of a text.
    /// </summary>
    /// <param name="body">The content of the picture.</param>
    /// <param name="expected">What the reason names.</param>
    [Theory]
    [InlineData("<rect width=\"9\" height=\"9\" clip-path=\"url(#nope)\"/>", "clip path 'nope'")]
    [InlineData("<defs><clipPath id=\"c\"><rect width=\"5\" height=\"5\"/><rect width=\"6\" height=\"6\"/></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "more than one shape")]
    [InlineData("<defs><clipPath id=\"c\"><text>A</text></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "'text'")]
    [InlineData("<defs><clipPath id=\"c\"><use href=\"#x\"/></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "'use'")]
    [InlineData("<defs><clipPath id=\"c\" clip-path=\"url(#d)\"><rect width=\"5\" height=\"5\"/></clipPath><clipPath id=\"d\"><rect width=\"5\" height=\"5\"/></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "itself clipped")]
    [InlineData("<defs><clipPath id=\"c\"><rect width=\"5\" height=\"5\" clip-path=\"url(#d)\"/></clipPath><clipPath id=\"d\"><rect width=\"5\" height=\"5\"/></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "shape that is itself clipped")]
    [InlineData("<defs><clipPath id=\"c\"><rect width=\"5\" height=\"5\" clip-rule=\"sometimes\"/></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "clip-rule")]
    [InlineData("<defs><clipPath id=\"c\" clipPathUnits=\"page\"><rect width=\"5\" height=\"5\"/></clipPath></defs><rect width=\"9\" height=\"9\" clip-path=\"url(#c)\"/>", "clipPathUnits")]
    [InlineData("<rect width=\"9\" height=\"9\" clip-path=\"circle(5px)\"/>", "clip-path")]
    [InlineData("<defs><clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\"1\" height=\"1\"/></clipPath></defs><g clip-path=\"url(#c)\"><rect width=\"9\" height=\"9\"/></g>", "bounding box of a group")]
    [InlineData("<defs><clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\"1\" height=\"1\"/></clipPath></defs><text clip-path=\"url(#c)\">A</text>", "bounding box of a group")]
    [InlineData("<defs><marker id=\"m\" markerWidth=\"4\" markerHeight=\"4\"><rect width=\"2\" height=\"2\" clip-path=\"url(#c)\"/></marker><clipPath id=\"c\"><rect width=\"1\" height=\"1\"/></clipPath></defs><path d=\"M0 0 L9 9\" stroke=\"#000\" marker-end=\"url(#m)\"/>", "marker")]
    [InlineData("<text x=\"0\" y=\"10\"><tspan clip-path=\"url(#c)\">A</tspan></text>", "clip-path")]
    public void SvgTranslator_TryTranslate_ClipPath_CannotBeDrawnExactly_ReasonNamesIt(string body, string expected)
    {
        // Act
        var reason = Refused(Svg(body));

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a clip path on the root element returns a reason, because the root is not drawn as an element.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_OnTheRoot_ReasonNoDrawing()
    {
        // Act
        var reason = Refused(Svg($"<defs>{RectangleClip}</defs><rect width=\"9\" height=\"9\"/>", " clip-path=\"url(#c)\""));

        // Assert
        Assert.Contains("clip-path", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same picture with clips gives the same drawing every time.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ClipPath_SameInput_SameDrawing()
    {
        // Arrange
        var svg = Svg($"<defs>{RectangleClip}</defs><g clip-path=\"url(#c)\"><rect width=\"50\" height=\"50\"/></g>");

        // Act
        var first = Translate(svg);
        var second = Translate(svg);

        // Assert
        Assert.Equal(first.Ops.Count, second.Ops.Count);
        Assert.Equal(((VectorClipStart)first.Ops[0]).Coordinates, ((VectorClipStart)second.Ops[0]).Coordinates);
    }
}
