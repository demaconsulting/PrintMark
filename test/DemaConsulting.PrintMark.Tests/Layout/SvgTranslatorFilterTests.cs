using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the one filter that the SVG translator draws, the flat color box behind text (<c>feFlood</c> and
///     <c>feComposite</c> of the source over it): the exact region from the bounding box of the text, the color and opacity,
///     and every other filter, and every use of this one that cannot be drawn exactly, returning a reason and no drawing.
/// </summary>
public class SvgTranslatorFilterTests
{
    private const string Label = "<filter id=\"label-bg\" x=\"-0.05\" y=\"-0.05\" width=\"1.1\" height=\"1.1\"><feFlood flood-color=\"#FFFFFF\"/><feComposite in=\"SourceGraphic\" operator=\"over\"/></filter>";

    private static readonly FontLibrary Fonts = FontLibrary.Default;

    private static FontFace Sans => Fonts.Resolve(BuiltInTheme.SansFamily, false, false);

    private static string Svg(string body, string attributes = "") =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"{attributes}>{body}</svg>";

    private static VectorDrawing Translate(string svg)
    {
        var translated = SvgTranslator.TryTranslate(svg, 200, 100, Fonts, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason);
        Assert.True(translated, reason);
        return drawing!;
    }

    private static string Refused(string svg)
    {
        var translated = SvgTranslator.TryTranslate(svg, 200, 100, Fonts, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason);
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

    /// <summary>
    ///     Computes the box that a filter region has for one run of text: the advance of the text by the ascent and descent of
    ///     the face, extended by the fractions of the filter.
    /// </summary>
    private static double[] Box(double left, double baseline, string text, double size, double x, double y, double w, double h)
    {
        var width = Sans.Font.MeasureWidth(text, size, false);
        var top = baseline - Sans.Ascent(size);
        var height = Sans.Ascent(size) + Sans.Descent(size);
        var x0 = left + (x * width);
        var y0 = top + (y * height);
        var x1 = x0 + (w * width);
        var y1 = y0 + (h * height);
        return [x0, y0, x1, y0, x1, y1, x0, y1];
    }

    // ----- the label background -----

    /// <summary>
    ///     Proves that the label filter of the design views is a white box behind the text, exactly the bounding box of the
    ///     text (the advance by ascent and descent of the face) reduced by five percent on each side, drawn before the text.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LabelFilter_WhiteBoxBehindTheTextFromItsBoundingBox()
    {
        // Arrange: centered text on the baseline y = 50
        var svg = Svg($"<defs>{Label}</defs><text x=\"100\" y=\"50\" font-size=\"12\" text-anchor=\"middle\" filter=\"url(#label-bg)\">depend</text>");
        var width = Sans.Font.MeasureWidth("depend", 12, false);

        // Act
        var drawing = Translate(svg);

        // Assert: the box first, then the text; the box is filled white and has no stroke
        Assert.Equal(2, drawing.Ops.Count);
        var box = Assert.IsType<VectorPath>(drawing.Ops[0]);
        Assert.IsType<VectorText>(drawing.Ops[1]);
        Assert.Equal([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], box.Verbs);
        AssertNumbers(Box(100 - (width / 2), 50, "depend", 12, -0.05, -0.05, 1.1, 1.1), box.Coordinates);
        Assert.Equal(new Rgb(255, 255, 255), box.Fill);
        Assert.Equal(1, box.FillAlpha);
        Assert.Null(box.Stroke);
    }

    /// <summary>
    ///     Proves that the box follows the baseline that <c>dominant-baseline="middle"</c> gives the text (as in the design
    ///     views), because the bounding box is relative to the baseline where the text is drawn.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LabelFilter_DominantBaselineMiddle_BoxFollowsTheText()
    {
        // Arrange
        var svg = Svg($"<defs>{Label}</defs><text x=\"100\" y=\"50\" font-size=\"12\" text-anchor=\"middle\" dominant-baseline=\"middle\" filter=\"url(#label-bg)\">depend</text>");
        var width = Sans.Font.MeasureWidth("depend", 12, false);
        var shift = Sans.Font.Metrics.XHeight * 12 / 2000.0;

        // Act
        var drawing = Translate(svg);

        // Assert
        var box = Assert.IsType<VectorPath>(drawing.Ops[0]);
        var text = Assert.IsType<VectorText>(drawing.Ops[1]);
        AssertNumbers(Box(100 - (width / 2), 50 + shift, "depend", 12, -0.05, -0.05, 1.1, 1.1), box.Coordinates);
        Assert.Equal(50 + shift, text.F, 9);
    }

    /// <summary>
    ///     Proves that the flood color and opacity are used, that a missing region is the initial one of SVG (ten percent
    ///     beyond the box on each side), and that the opacity of the color itself counts.
    /// </summary>
    [Theory]
    [InlineData("<filter id=\"f\"><feFlood flood-color=\"#ff8000\" flood-opacity=\"0.5\"/><feComposite in=\"SourceGraphic\"/></filter>", 255, 128, 0, 0.5)]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite in=\"SourceGraphic\" operator=\"over\"/></filter>", 0, 0, 0, 1.0)]
    [InlineData("<filter id=\"f\"><feFlood style=\"flood-color:rgba(0,0,255,0.5);flood-opacity:0.5\"/><feComposite in=\"SourceGraphic\"/></filter>", 0, 0, 255, 0.25)]
    public void SvgTranslator_TryTranslate_Filter_FloodColorAndOpacity_InTheBox(string filter, byte red, byte green, byte blue, double alpha)
    {
        // Arrange
        var svg = Svg($"<defs>{filter}</defs><text x=\"20\" y=\"50\" font-size=\"10\" filter=\"url(#f)\">Hi</text>");

        // Act
        var box = Assert.IsType<VectorPath>(Translate(svg).Ops[0]);

        // Assert: the default region reaches ten percent beyond the box
        AssertNumbers(Box(20, 50, "Hi", 10, -0.1, -0.1, 1.2, 1.2), box.Coordinates);
        Assert.Equal(new Rgb(red, green, blue), box.Fill);
        Assert.Equal(alpha, box.FillAlpha, 9);
    }

    /// <summary>
    ///     Proves that a filter that is defined after the text, with a percentage region and a named flood result used as the
    ///     second input, is the same filter, and that <c>style</c> can name the filter.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_DefinedLaterPercentRegionNamedResultAndStyleProperty_Works()
    {
        // Arrange
        var svg = Svg(
            "<text x=\"20\" y=\"50\" font-size=\"10\" style=\"filter:url(#f)\">Hi</text>"
            + "<filter id=\"f\" x=\"-5%\" y=\"-5%\" width=\"110%\" height=\"110%\" filterUnits=\"objectBoundingBox\" primitiveUnits=\"userSpaceOnUse\" color-interpolation-filters=\"sRGB\">"
            + "<title>Label</title><feFlood flood-color=\"white\" result=\"bg\"/><feComposite in=\"SourceGraphic\" in2=\"bg\" operator=\"over\" result=\"out\"/></filter>");

        // Act
        var box = Assert.IsType<VectorPath>(Translate(svg).Ops[0]);

        // Assert
        AssertNumbers(Box(20, 50, "Hi", 10, -0.05, -0.05, 1.1, 1.1), box.Coordinates);
        Assert.Equal(new Rgb(255, 255, 255), box.Fill);
    }

    /// <summary>
    ///     Proves that the box is scaled and moved by the transform of the picture and of the text, and that the bounding box
    ///     of text with several chunks is the union of all of them.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_ScaledRootTransformAndTwoChunks_BoxIsTheUnionInTheDrawing()
    {
        // Arrange: the picture is scaled by 2; the text moved by (3, 4); two chunks, the second one 20 lower
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 100 50\">"
            + $"<defs>{Label}</defs><text transform=\"translate(3 4)\" x=\"10\" y=\"15\" font-size=\"10\" filter=\"url(#label-bg)\">AB<tspan x=\"30\" y=\"35\">C</tspan></text></svg>";
        var ascent = Sans.Ascent(10);
        var descent = Sans.Descent(10);
        var left = 10.0;
        var right = 30 + Sans.Font.MeasureWidth("C", 10, false);
        var top = 15 - ascent;
        var bottom = 35 + descent;
        var width = right - left;
        var height = bottom - top;

        // Act
        var drawing = Translate(svg);

        // Assert: three operations (the box and two runs); the box is the union with the five percent margins, scaled by 2
        var box = Assert.IsType<VectorPath>(drawing.Ops[0]);
        Assert.Equal(3, drawing.Ops.Count);
        var x0 = (left - (0.05 * width) + 3) * 2;
        var y0 = (top - (0.05 * height) + 4) * 2;
        var x1 = (left + (1.05 * width) + 3) * 2;
        var y1 = (top + (1.05 * height) + 4) * 2;
        AssertNumbers([x0, y0, x1, y0, x1, y1, x0, y1], box.Coordinates);
    }

    /// <summary>
    ///     Proves that text that draws nothing (no characters) has no box, that a hidden one has none, and that the rest of the
    ///     picture is drawn.
    /// </summary>
    [Theory]
    [InlineData("<text x=\"20\" y=\"50\" filter=\"url(#label-bg)\"> </text>")]
    [InlineData("<text x=\"20\" y=\"50\" filter=\"url(#label-bg)\"></text>")]
    [InlineData("<text x=\"20\" y=\"50\" visibility=\"hidden\" filter=\"url(#label-bg)\">Hi</text>")]
    public void SvgTranslator_TryTranslate_Filter_TextThatDrawsNothing_NoBox(string text)
    {
        // Arrange
        var svg = Svg($"<defs>{Label}</defs><rect width=\"5\" height=\"5\"/>{text}");

        // Act
        var drawing = Translate(svg);

        // Assert: only the rectangle
        Assert.IsType<VectorPath>(Assert.Single(drawing.Ops));
    }

    // ----- what falls back -----

    /// <summary>
    ///     Proves that every filter that is not exactly a flood with the source over it, and every use of one that cannot be
    ///     drawn as a box, returns a reason that says why, and no drawing.
    /// </summary>
    [Theory]
    [InlineData("<filter id=\"f\"><feGaussianBlur stdDeviation=\"2\"/></filter>", "not a flood")]
    [InlineData("<filter id=\"f\"><feFlood/></filter>", "not a flood")]
    [InlineData("<filter id=\"f\"><feComposite in=\"SourceGraphic\"/><feFlood/></filter>", "not a flood")]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite in=\"SourceGraphic\"/><feOffset/></filter>", "not a flood")]
    [InlineData("<filter id=\"f\"/>", "not a flood")]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite in=\"SourceGraphic\" operator=\"in\"/></filter>", "operator 'in'")]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite in=\"SourceGraphic\" operator=\"arithmetic\" k1=\"1\"/></filter>", "attribute 'k1'")]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite/></filter>", "first input")]
    [InlineData("<filter id=\"f\"><feFlood result=\"r\"/><feComposite in=\"r\" in2=\"SourceGraphic\"/></filter>", "first input")]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite in=\"SourceGraphic\" in2=\"BackgroundImage\"/></filter>", "second input")]
    [InlineData("<filter id=\"f\"><feFlood result=\"r\"/><feComposite in=\"SourceGraphic\" in2=\"other\"/></filter>", "second input")]
    [InlineData("<filter id=\"f\"><feFlood x=\"0\" width=\"5\"/><feComposite in=\"SourceGraphic\"/></filter>", "attribute 'x'")]
    [InlineData("<filter id=\"f\"><feFlood/><feComposite in=\"SourceGraphic\" width=\"5\"/></filter>", "attribute 'width'")]
    [InlineData("<filter id=\"f\" filterUnits=\"userSpaceOnUse\"><feFlood/><feComposite in=\"SourceGraphic\"/></filter>", "filterUnits")]
    [InlineData("<filter id=\"f\" primitiveUnits=\"objectBoundingBox\"><feFlood/><feComposite in=\"SourceGraphic\"/></filter>", "primitiveUnits")]
    [InlineData("<filter id=\"f\" href=\"#g\"><feFlood/><feComposite in=\"SourceGraphic\"/></filter>", "attribute 'href'")]
    [InlineData("<filter id=\"f\" width=\"0\"><feFlood/><feComposite in=\"SourceGraphic\"/></filter>", "without size")]
    [InlineData("<filter id=\"f\" color-interpolation-filters=\"fast\"><feFlood/><feComposite in=\"SourceGraphic\"/></filter>", "color-interpolation-filters")]
    [InlineData("<filter id=\"f\"><feFlood flood-color=\"none\"/><feComposite in=\"SourceGraphic\"/></filter>", "no color")]
    [InlineData("<filter id=\"f\"><feFlood flood-color=\"currentColor\"/><feComposite in=\"SourceGraphic\"/></filter>", "color")]
    [InlineData("<filter id=\"f\"><feFlood flood-opacity=\"lots\"/><feComposite in=\"SourceGraphic\"/></filter>", "opacity")]
    public void SvgTranslator_TryTranslate_Filter_NotTheFlatBackground_ReasonNoDrawing(string filter, string expected)
    {
        // Arrange
        var svg = Svg($"<defs>{filter}</defs><text x=\"20\" y=\"50\" filter=\"url(#f)\">Hi</text>");

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a filter on anything but a <c>text</c> element, a reference that cannot be followed, text that is turned
    ///     or has an opacity, and a filter on a <c>tspan</c> return a reason and no drawing.
    /// </summary>
    [Theory]
    [InlineData("<rect width=\"5\" height=\"5\" filter=\"url(#label-bg)\"/>", "not on text")]
    [InlineData("<g filter=\"url(#label-bg)\"><text x=\"1\" y=\"9\">Hi</text></g>", "not on text")]
    [InlineData("<text x=\"1\" y=\"9\">Hi<tspan filter=\"url(#label-bg)\">there</tspan></text>", "filter")]
    [InlineData("<text x=\"1\" y=\"9\" filter=\"url(#missing)\">Hi</text>", "filter 'missing'")]
    [InlineData("<text x=\"1\" y=\"9\" filter=\"url(other.svg#label-bg)\">Hi</text>", "not a reference")]
    [InlineData("<text x=\"1\" y=\"9\" filter=\"url(#label-bg) url(#label-bg)\">Hi</text>", "not a reference")]
    [InlineData("<text x=\"1\" y=\"9\" filter=\"blur(2px)\">Hi</text>", "not a reference")]
    [InlineData("<text x=\"1\" y=\"9\" opacity=\"0.5\" filter=\"url(#label-bg)\">Hi</text>", "opacity")]
    [InlineData("<text x=\"1\" y=\"9\" transform=\"rotate(10)\" filter=\"url(#label-bg)\">Hi</text>", "turns or skews")]
    [InlineData("<text x=\"1\" y=\"9\" transform=\"skewX(10)\" filter=\"url(#label-bg)\">Hi</text>", "turns or skews")]
    public void SvgTranslator_TryTranslate_Filter_UseThatCannotBeDrawn_ReasonNoDrawing(string body, string expected)
    {
        // Arrange
        var svg = Svg($"<defs>{Label}</defs>{body}");

        // Act
        var reason = Refused(svg);

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a filter with the value <c>none</c> is no filter, and that a document with a filter that is never used is
    ///     drawn without it.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_NoneAndUnused_NoBox()
    {
        // Arrange: the unused filter would be refused if it were used (a blur), but nothing refers to it
        var svg = Svg("<defs><filter id=\"unused\"><feGaussianBlur stdDeviation=\"2\"/></filter></defs><text x=\"1\" y=\"9\" filter=\"none\">Hi</text>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.IsType<VectorText>(Assert.Single(drawing.Ops));
    }

    /// <summary>
    ///     Proves that the same label filter used by several texts is read once and gives each its own box.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Filter_SeveralTexts_EachHasItsOwnBox()
    {
        // Arrange
        var svg = Svg($"<defs>{Label}</defs><text x=\"10\" y=\"20\" filter=\"url(#label-bg)\">One</text><text x=\"10\" y=\"60\" filter=\"url(#label-bg)\">Two</text>");

        // Act
        var drawing = Translate(svg);

        // Assert: box, text, box, text
        Assert.Equal(["VectorPath", "VectorText", "VectorPath", "VectorText"], drawing.Ops.Select(op => op.GetType().Name));
        AssertNumbers(Box(10, 60, "Two", 16, -0.05, -0.05, 1.1, 1.1), ((VectorPath)drawing.Ops[2]).Coordinates);
    }
}
