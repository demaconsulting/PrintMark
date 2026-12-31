using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the placement of an SVG picture in a size other than its natural size, and on a background: the
///     <c>scale</c>, <c>size</c>, and <c>background</c> options of an SVG file, which CanvasNet leaves to the caller. The
///     translator takes SVG text, so none of these tests needs CanvasNet or a file.
/// </summary>
public class SvgTranslatorPlacementTests
{
    private static readonly FontLibrary Fonts = FontLibrary.Default;

    /// <summary>
    ///     An SVG of 100 by 50 units with a viewBox and one rectangle that fills it.
    /// </summary>
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" viewBox=\"0 0 100 50\"><rect width=\"100\" height=\"50\" fill=\"#0000ff\" stroke=\"#ff0000\" stroke-width=\"2\"/></svg>";

    private static bool Translate(string svg, SvgPlacement? placement, out VectorDrawing? drawing, out string reason) =>
        SvgTranslator.TryTranslate(svg, 100, 50, Fonts, SvgTranslator.DefaultMaxOperations, out drawing, out reason, placement);

    /// <summary>
    ///     Proves that without a placement the drawing is the natural size, and that a placement of the natural size and no
    ///     background is the same drawing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_NoPlacementOrNaturalPlacement_IsTheNaturalDrawing()
    {
        // Act
        var plain = Translate(Svg, null, out var natural, out var reason);
        var same = Translate(Svg, new SvgPlacement(100, 50, null), out var placed, out _);

        // Assert
        Assert.True(plain, reason);
        Assert.True(same);
        Assert.Equal((100d, 50d), (natural!.Width, natural.Height));
        Assert.Equal(((100d, 50d), natural.Ops.Count), ((placed!.Width, placed.Height), placed.Ops.Count));
        Assert.Equal(Assert.IsType<VectorPath>(natural.Ops[0]).Coordinates, Assert.IsType<VectorPath>(placed.Ops[0]).Coordinates);
    }

    /// <summary>
    ///     Proves that a placement of twice the size scales the whole drawing, the coordinates and the width of the line alike.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_PlacementOfTwiceTheSize_ScalesCoordinatesAndStrokes()
    {
        // Act
        var translated = Translate(Svg, new SvgPlacement(200, 100, null), out var drawing, out var reason);

        // Assert
        Assert.True(translated, reason);
        Assert.Equal((200d, 100d), (drawing!.Width, drawing.Height));
        var path = Assert.IsType<VectorPath>(Assert.Single(drawing.Ops));
        Assert.Equal(new[] { 0d, 0d, 200d, 0d, 200d, 100d, 0d, 100d }, path.Coordinates);
        Assert.Equal(4d, path.StrokeWidth, 9);
    }

    /// <summary>
    ///     Proves that a box with other proportions fits the whole picture into it, centered, with its proportions kept: the
    ///     wide picture in a square is as wide as the square and centered between its top and bottom.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_PlacementInAnotherBox_FitsTheWholePictureCentered()
    {
        // Act
        var translated = Translate(Svg, new SvgPlacement(300, 300, null), out var drawing, out var reason);

        // Assert
        Assert.True(translated, reason);
        Assert.Equal((300d, 300d), (drawing!.Width, drawing.Height));
        var path = Assert.IsType<VectorPath>(Assert.Single(drawing.Ops));
        Assert.Equal(new[] { 0d, 75d, 300d, 75d, 300d, 225d, 0d, 225d }, path.Coordinates);
    }

    /// <summary>
    ///     Proves that a placement of a picture that has no viewBox (the user units are pixels) scales it too, which a picture
    ///     at its natural size needs no transform for.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_PlacementOfAPictureWithoutAViewBox_Scales()
    {
        // Arrange
        const string plain = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\"><rect width=\"100\" height=\"50\" fill=\"#0000ff\"/></svg>";

        // Act
        var translated = Translate(plain, new SvgPlacement(50, 25, null), out var drawing, out var reason);

        // Assert
        Assert.True(translated, reason);
        Assert.Equal(new[] { 0d, 0d, 50d, 0d, 50d, 25d, 0d, 25d }, Assert.IsType<VectorPath>(Assert.Single(drawing!.Ops)).Coordinates);
    }

    /// <summary>
    ///     Proves that the background is a filled rectangle over the whole placement drawn before everything else, in the
    ///     color and with the opacity of the color (a named color, a hexadecimal color with an alpha part, and rgba), and that
    ///     the picture is drawn over it.
    /// </summary>
    /// <param name="color">The CSS color.</param>
    /// <param name="red">The expected red.</param>
    /// <param name="green">The expected green.</param>
    /// <param name="blue">The expected blue.</param>
    /// <param name="alpha">The expected opacity.</param>
    [Theory]
    [InlineData("red", 255, 0, 0, 1.0)]
    [InlineData("#00ff0080", 0, 255, 0, 0.502)]
    [InlineData("#fc0", 255, 204, 0, 1.0)]
    [InlineData("rgba(0, 0, 255, 0.25)", 0, 0, 255, 0.25)]
    public void SvgTranslator_TryTranslate_Background_IsTheFirstFilledRectangleOverThePlacement(string color, byte red, byte green, byte blue, double alpha)
    {
        // Act
        var translated = Translate(Svg, new SvgPlacement(200, 100, color), out var drawing, out var reason);

        // Assert
        Assert.True(translated, reason);
        Assert.Equal(2, drawing!.Ops.Count);
        var background = Assert.IsType<VectorPath>(drawing.Ops[0]);
        Assert.Equal(new Rgb(red, green, blue), background.Fill);
        Assert.Equal(alpha, background.FillAlpha, 3);
        Assert.Null(background.Stroke);
        Assert.Equal(new[] { 0d, 0d, 200d, 0d, 200d, 100d, 0d, 100d }, background.Coordinates);
        Assert.Equal(new Rgb(0, 0, 255), Assert.IsType<VectorPath>(drawing.Ops[1]).Fill);
    }

    /// <summary>
    ///     Proves that a transparent background draws nothing, and that a background on a picture that is not displayed is
    ///     still drawn (the picture is the background alone).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_TransparentBackground_DrawsNothingExtra()
    {
        // Arrange
        const string hidden = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" display=\"none\"><rect width=\"100\" height=\"50\"/></svg>";

        // Act
        var transparent = Translate(Svg, new SvgPlacement(100, 50, "transparent"), out var drawing, out _);
        var onNothing = Translate(hidden, new SvgPlacement(100, 50, "#ffeecc"), out var background, out _);

        // Assert
        Assert.True(transparent);
        Assert.Single(drawing!.Ops);
        Assert.True(onNothing);
        Assert.Equal(new Rgb(255, 238, 204), Assert.IsType<VectorPath>(Assert.Single(background!.Ops)).Fill);
    }

    /// <summary>
    ///     Proves that a background color that the translator does not understand gives no drawing and a reason, so that the
    ///     caller draws the picture as pixels, which CanvasNet paints, instead of dropping the background.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_BackgroundColorNotUnderstood_NoDrawingAndAReason()
    {
        // Act
        var translated = Translate(Svg, new SvgPlacement(100, 50, "hsl(10, 20%, 30%)"), out var drawing, out var reason);

        // Assert
        Assert.False(translated);
        Assert.Null(drawing);
        Assert.Contains("color", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the background counts as an operation, so that a limit of no operations leaves no room for it, and that
    ///     the same input and placement give equal drawings.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Background_CountsAsAnOperationAndIsRepeatable()
    {
        // Act
        var tooMany = SvgTranslator.TryTranslate(Svg, 100, 50, Fonts, 1, out var none, out var reason, new SvgPlacement(100, 50, "red"), cancellationToken: TestContext.Current.CancellationToken);
        Translate(Svg, new SvgPlacement(200, 100, "red"), out var first, out _);
        Translate(Svg, new SvgPlacement(200, 100, "red"), out var second, out _);

        // Assert
        Assert.False(tooMany);
        Assert.Null(none);
        Assert.Contains("operations", reason, StringComparison.Ordinal);
        Assert.Equal(first!.Ops.Count, second!.Ops.Count);
        Assert.Equal(
            first.Ops.OfType<VectorPath>().Select(path => string.Join(',', path.Coordinates)),
            second.Ops.OfType<VectorPath>().Select(path => string.Join(',', path.Coordinates)));
    }
}
