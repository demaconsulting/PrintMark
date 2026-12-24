using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     The helpers that the tests of the SVG translator share: a picture of a fixed size around a body of SVG, translating a
///     picture and failing the test with the reason when no drawing is made, and the data address of an image.
/// </summary>
internal static class SvgTestKit
{
    /// <summary>
    ///     Gets the fonts that the text of the pictures is drawn with.
    /// </summary>
    public static FontLibrary Fonts { get; } = FontLibrary.Default;

    /// <summary>
    ///     Wraps SVG content in a root element of 200 by 100 units whose viewBox is the same.
    /// </summary>
    /// <param name="body">The content.</param>
    /// <param name="attributes">More attributes of the root element, each with a space in front.</param>
    /// <returns>The SVG text.</returns>
    public static string Svg(string body, string attributes = "") =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"{attributes}>{body}</svg>";

    /// <summary>
    ///     Translates an SVG and fails the test with the reason when no drawing is made.
    /// </summary>
    /// <param name="svg">The SVG text.</param>
    /// <param name="width">The natural width.</param>
    /// <param name="height">The natural height.</param>
    /// <param name="maxOperations">The limit of operations.</param>
    /// <returns>The drawing.</returns>
    public static VectorDrawing Translate(string svg, int width = 200, int height = 100, int maxOperations = SvgTranslator.DefaultMaxOperations)
    {
        var translated = SvgTranslator.TryTranslate(svg, width, height, Fonts, maxOperations, out var drawing, out var reason);
        Assert.True(translated, reason);
        return drawing!;
    }

    /// <summary>
    ///     Translates an SVG that cannot be drawn and returns the reason, after checking that no drawing was made.
    /// </summary>
    /// <param name="svg">The SVG text.</param>
    /// <param name="width">The natural width.</param>
    /// <param name="height">The natural height.</param>
    /// <param name="maxOperations">The limit of operations.</param>
    /// <returns>The reason.</returns>
    public static string Refused(string svg, int width = 200, int height = 100, int maxOperations = SvgTranslator.DefaultMaxOperations)
    {
        var translated = SvgTranslator.TryTranslate(svg, width, height, Fonts, maxOperations, out var drawing, out var reason);
        Assert.False(translated);
        Assert.Null(drawing);
        Assert.NotEmpty(reason);
        return reason;
    }

    /// <summary>
    ///     Gets the one operation of a drawing, which must be a path.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <returns>The path.</returns>
    public static VectorPath OnlyPath(VectorDrawing drawing) => Assert.IsType<VectorPath>(Assert.Single(drawing.Ops));

    /// <summary>
    ///     Makes the data address of an image.
    /// </summary>
    /// <param name="bytes">The file.</param>
    /// <param name="mime">The media type.</param>
    /// <returns>The address.</returns>
    public static string DataUri(byte[] bytes, string mime) => $"data:{mime};base64,{Convert.ToBase64String(bytes)}";

    /// <summary>
    ///     Checks numbers against expected numbers.
    /// </summary>
    /// <param name="expected">The expected numbers.</param>
    /// <param name="actual">The numbers.</param>
    /// <param name="tolerance">The largest difference.</param>
    public static void AssertNumbers(IReadOnlyList<double> expected, IReadOnlyList<double> actual, double tolerance = 1e-9)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance, $"Element {i}: expected {expected[i]}, actual {actual[i]}");
        }
    }
}
