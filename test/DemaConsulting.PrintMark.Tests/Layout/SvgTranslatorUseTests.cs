using System.Text;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.SvgTestKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the <c>use</c> element of the SVG translator: an element of the picture drawn again at <c>x</c> and
///     <c>y</c>, with the properties that the <c>use</c> element inherits, a group and a nest of uses, a <c>symbol</c> or
///     <c>svg</c> in its viewport, and a reason (and no drawing) for a reference to another file, a reference that is not
///     defined or leads back to itself, too much reuse, and a viewport that cannot be worked out exactly.
/// </summary>
public class SvgTranslatorUseTests
{
    // ----- what is drawn -----

    /// <summary>
    ///     Proves that a <c>use</c> draws the referenced element moved by <c>x</c> and <c>y</c> after the transform of the
    ///     <c>use</c>, for <c>href</c> and for <c>xlink:href</c>, whether the element is defined before or after the use or in
    ///     <c>defs</c>.
    /// </summary>
    [Theory]
    [InlineData("<defs><rect id=\"a\" width=\"10\" height=\"10\"/></defs><use href=\"#a\" x=\"20\" y=\"30\"/>")]
    [InlineData("<defs><rect id=\"a\" width=\"10\" height=\"10\"/></defs><use xlink:href=\"#a\" x=\"20\" y=\"30\"/>")]
    [InlineData("<use href=\"#a\" x=\"20\" y=\"30\"/><defs><rect id=\"a\" width=\"10\" height=\"10\"/></defs>")]
    public void SvgTranslator_TryTranslate_Use_SimpleElement_MovedByXAndY(string body)
    {
        // Act
        var path = OnlyPath(Translate(Svg(body)));

        // Assert
        AssertNumbers([20, 30, 30, 30, 30, 40, 20, 40], path.Coordinates);
    }

    /// <summary>
    ///     Proves that a <c>use</c> element that has a transform and a position moves the used element by the transform first
    ///     and then the position, and that the used element keeps its own transform.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_TransformOfTheUseThenPositionThenTheOwnTransform()
    {
        // Arrange
        var svg = Svg("<defs><rect id=\"a\" width=\"10\" height=\"10\" transform=\"translate(1 2)\"/></defs><use href=\"#a\" x=\"5\" y=\"0\" transform=\"scale(2)\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert: x' = 2 (5 + 1 + x), y' = 2 (0 + 2 + y)
        AssertNumbers([12, 4, 32, 4, 32, 24, 12, 24], path.Coordinates);
    }

    /// <summary>
    ///     Proves that the used element inherits the properties of the <c>use</c> (and not those of the place where it is
    ///     defined), except for what it states itself.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_InheritsFromTheUseNotFromTheDefinition()
    {
        // Arrange
        var svg = Svg(
            "<g fill=\"#f00\"><defs><rect id=\"a\" width=\"5\" height=\"5\"/><rect id=\"b\" width=\"5\" height=\"5\" fill=\"#0f0\"/></defs></g>"
            + "<use href=\"#a\" fill=\"#00f\"/><use href=\"#b\" fill=\"#00f\"/><use href=\"#a\"/>");

        // Act
        var fills = Translate(svg).Ops.OfType<VectorPath>().Select(path => path.Fill).ToArray();

        // Assert
        Assert.Equal([new Rgb(0, 0, 255), new Rgb(0, 255, 0), new Rgb(0, 0, 0)], fills);
    }

    /// <summary>
    ///     Proves that a used group draws its whole subtree (shapes, text, and nested groups with their transforms), and that
    ///     a use of a use of a use draws it three times moved.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_GroupSubtreeAndNestedUses()
    {
        // Arrange
        var svg = Svg(
            "<defs><g id=\"icon\"><rect width=\"4\" height=\"4\"/><g transform=\"translate(10 0)\"><circle r=\"2\"/></g><text x=\"0\" y=\"9\">A</text></g>"
            + "<g id=\"row\"><use href=\"#icon\"/><use href=\"#icon\" x=\"0\" y=\"20\"/></g></defs>"
            + "<use href=\"#row\" x=\"100\" y=\"0\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: two icons of a rectangle, a circle, and text each
        Assert.Equal(6, drawing.Ops.Count);
        Assert.Equal(2, drawing.Ops.OfType<VectorText>().Count());
        AssertNumbers([100, 0], drawing.Ops.OfType<VectorPath>().First().Coordinates.Take(2).ToArray());
        AssertNumbers([100, 20], drawing.Ops.OfType<VectorPath>().Skip(2).First().Coordinates.Take(2).ToArray());
    }

    /// <summary>
    ///     Proves that a <c>symbol</c> that is used with a size is drawn in a viewport of that size: its <c>viewBox</c> is
    ///     fitted into it (centered, the whole picture visible) and what is outside the viewport is cut off.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_SymbolWithViewBoxAndSize_FittedAndCutOff()
    {
        // Arrange: a 10 by 10 icon in a 40 by 20 viewport: scale 2, centered across
        var svg = Svg("<defs><symbol id=\"s\" viewBox=\"0 0 10 10\"><rect width=\"10\" height=\"10\"/></symbol></defs><use href=\"#s\" x=\"50\" y=\"10\" width=\"40\" height=\"20\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.IsType<VectorClipStart>(drawing.Ops[0]);
        AssertNumbers([50, 10, 90, 10, 90, 30, 50, 30], ((VectorClipStart)drawing.Ops[0]).Coordinates);
        AssertNumbers([60, 10, 80, 10, 80, 30, 60, 30], ((VectorPath)drawing.Ops[1]).Coordinates);
        Assert.IsType<VectorClipEnd>(drawing.Ops[2]);
    }

    /// <summary>
    ///     Proves that a <c>symbol</c> without a size takes the whole viewport of the picture (so that it is cut off at the
    ///     picture), that <c>overflow: visible</c> draws without a cut, and that a nested <c>svg</c> element with a size of its
    ///     own is a viewport as well.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_SymbolWithoutSizeOverflowAndSvgElement()
    {
        // Arrange
        var svg = Svg(
            "<defs><symbol id=\"s\"><rect width=\"10\" height=\"10\"/></symbol><symbol id=\"v\" overflow=\"visible\"><rect width=\"10\" height=\"10\"/></symbol>"
            + "<svg id=\"n\" x=\"5\" width=\"30\" height=\"30\"><rect width=\"10\" height=\"10\"/></svg></defs>"
            + "<use href=\"#s\" x=\"20\" y=\"20\"/><use href=\"#v\"/><use href=\"#n\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert: [clip, rect, end] for the first, a bare rect for the second, [clip, rect, end] for the third
        Assert.Equal(7, drawing.Ops.Count);
        AssertNumbers([20, 20, 220, 20, 220, 120, 20, 120], ((VectorClipStart)drawing.Ops[0]).Coordinates);
        Assert.IsType<VectorPath>(drawing.Ops[3]);
        AssertNumbers([5, 0, 35, 0, 35, 30, 5, 30], ((VectorClipStart)drawing.Ops[4]).Coordinates);
    }

    // ----- what is refused -----

    /// <summary>
    ///     Proves that a use that cannot be drawn exactly returns a reason that names it: another file or address, an element
    ///     that is not defined, a reference that leads back to an element that is being drawn (directly, through other uses,
    ///     or from inside the element), a <c>symbol</c> that has a transform or another <c>preserveAspectRatio</c>, a size
    ///     inside another symbol that is not known, an overflow that is not understood, a use inside a marker, and an opacity on
    ///     a use.
    /// </summary>
    /// <param name="body">The content of the picture.</param>
    /// <param name="expected">What the reason names.</param>
    [Theory]
    [InlineData("<use href=\"other.svg#a\"/>", "outside the picture")]
    [InlineData("<use href=\"https://example.com/a.svg#a\"/>", "outside the picture")]
    [InlineData("<use xlink:href=\"file:///x.svg#a\"/>", "outside the picture")]
    [InlineData("<use href=\"#missing\"/>", "does not define")]
    [InlineData("<g id=\"a\"><use href=\"#a\"/></g><use href=\"#a\"/>", "from inside itself")]
    [InlineData("<defs><g id=\"a\"><use href=\"#b\"/></g><g id=\"b\"><use href=\"#a\"/></g></defs><use href=\"#a\"/>", "from inside itself")]
    [InlineData("<defs><symbol id=\"s\" transform=\"scale(2)\"><rect width=\"1\" height=\"1\"/></symbol></defs><use href=\"#s\"/>", "transform")]
    [InlineData("<defs><symbol id=\"s\" viewBox=\"0 0 1 1\" preserveAspectRatio=\"none\"><rect width=\"1\" height=\"1\"/></symbol></defs><use href=\"#s\" width=\"5\" height=\"5\"/>", "preserveAspectRatio")]
    [InlineData("<defs><symbol id=\"s\" overflow=\"sideways\"><rect width=\"1\" height=\"1\"/></symbol></defs><use href=\"#s\"/>", "overflow")]
    [InlineData("<defs><symbol id=\"t\"><rect width=\"1\" height=\"1\"/></symbol><symbol id=\"s\"><use href=\"#t\"/></symbol></defs><use href=\"#s\"/>", "without a size inside another symbol")]
    [InlineData("<defs><rect id=\"a\" width=\"1\" height=\"1\"/><marker id=\"m\" markerWidth=\"4\" markerHeight=\"4\"><use href=\"#a\"/></marker></defs><path d=\"M0 0 L9 9\" stroke=\"#000\" marker-end=\"url(#m)\"/>", "marker")]
    [InlineData("<defs><rect id=\"a\" width=\"1\" height=\"1\"/></defs><use href=\"#a\" opacity=\"0.5\"/>", "opacity on a use")]
    [InlineData("<defs><rect id=\"a\" width=\"1\" height=\"1\"/></defs><use href=\"#a\" x=\"5%\"/>", "attribute 'x'")]
    public void SvgTranslator_TryTranslate_Use_CannotBeDrawnExactly_ReasonNamesIt(string body, string expected)
    {
        // Act
        var reason = Refused(Svg(body));

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a use without a reference draws nothing, and a use of an element that is not displayed draws nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_NoReferenceOrHiddenElement_DrawsNothing()
    {
        // Act
        var drawing = Translate(Svg("<use x=\"5\"/><defs><rect id=\"a\" width=\"1\" height=\"1\" display=\"none\"/></defs><use href=\"#a\"/>"));

        // Assert
        Assert.Empty(drawing.Ops);
    }

    // ----- size guards -----

    /// <summary>
    ///     Proves that reuse is bounded: uses that expand each other into a drawing of exponential size (a chain of ten groups
    ///     that each use the next ten times) end in a reason after a bounded amount of work, with no operations to speak of, and
    ///     a nest of uses deeper than the nesting limit ends in a reason too.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_ExponentialExpansionAndDeepNesting_BoundedWithAReason()
    {
        // Arrange: the groups draw nothing themselves, so only the work of expanding them is limited
        var bomb = new StringBuilder("<defs><g id=\"g0\"/>");
        for (var level = 1; level <= 12; level++)
        {
            bomb.Append($"<g id=\"g{level}\">").Append(string.Concat(Enumerable.Repeat($"<use href=\"#g{level - 1}\"/>", 10))).Append("</g>");
        }

        bomb.Append("</defs><use href=\"#g12\"/>");
        var deep = new StringBuilder("<defs><rect id=\"r\" width=\"1\" height=\"1\"/>");
        for (var level = 1; level <= SvgTranslator.MaxDepth + 2; level++)
        {
            deep.Append($"<g id=\"d{level}\"><use href=\"#{(level == 1 ? "r" : $"d{level - 1}")}\"/></g>");
        }

        deep.Append($"</defs><use href=\"#d{SvgTranslator.MaxDepth + 2}\"/>");

        // Act
        var bombReason = Refused(Svg(bomb.ToString()));
        var deepReason = Refused(Svg(deep.ToString()));

        // Assert
        Assert.Contains("so often", bombReason, StringComparison.Ordinal);
        Assert.Contains("nested too deeply", deepReason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the elements that may be reused are limited in number, and that the operations of the used elements
    ///     count against the limit of operations like any others.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_TooManyReusedElementsAndOperations_ReasonNoDrawing()
    {
        // Arrange
        var many = new StringBuilder("<defs>");
        var uses = new StringBuilder();
        for (var i = 0; i < 300; i++)
        {
            many.Append($"<rect id=\"r{i}\" width=\"1\" height=\"1\"/>");
            uses.Append($"<use href=\"#r{i}\"/>");
        }

        many.Append("</defs>");
        var repeated = Svg("<defs><rect id=\"r\" width=\"1\" height=\"1\"/></defs>" + string.Concat(Enumerable.Repeat("<use href=\"#r\"/>", 10)));

        // Act
        var tooMany = Refused(Svg(many + uses.ToString()));
        var ok = Translate(repeated, maxOperations: 10);
        var tooManyOperations = Refused(repeated, maxOperations: 9);

        // Assert
        Assert.Contains("too many", tooMany, StringComparison.Ordinal);
        Assert.Equal(10, ok.Ops.Count);
        Assert.Contains("too many operations", tooManyOperations, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same picture with uses gives the same drawing every time.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Use_SameInput_SameDrawing()
    {
        // Arrange
        var svg = Svg("<defs><g id=\"i\"><rect width=\"4\" height=\"4\"/><text x=\"0\" y=\"9\">A</text></g></defs><use href=\"#i\" x=\"5\"/><use href=\"#i\" x=\"50\"/>");

        // Act
        var first = Translate(svg);
        var second = Translate(svg);

        // Assert
        Assert.Equal(first.Ops.Count, second.Ops.Count);
        Assert.Equal(first.Ops.OfType<VectorPath>().First().Coordinates, second.Ops.OfType<VectorPath>().First().Coordinates);
    }
}
