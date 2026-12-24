using System.Text.RegularExpressions;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Tests for the gradients, images, and clip rules that the vector painter writes: a gradient is a shading that fills the
///     path as a clip, an image is drawn into its place, and the clip rule of a clip is the rule of the clip path; read back
///     from the content of the page and from the saved file, and the same drawing gives the same file.
/// </summary>
public class VectorPainterShadingTests
{
    private const double PageHeight = 792;

    private static readonly VectorGradientStop[] RedBlue =
    [
        new VectorGradientStop(0, new Rgb(255, 0, 0), 1),
        new VectorGradientStop(1, new Rgb(0, 0, 255), 1)
    ];

    private static VectorPath Square(VectorGradient? gradient, Rgb? stroke = null, bool evenOdd = false) =>
        new(
            [PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close],
            [10, 20, 40, 20, 40, 60, 10, 60],
            null,
            1,
            evenOdd,
            stroke,
            1,
            stroke is null ? 0 : 2,
            VectorCap.Butt,
            VectorJoin.Miter,
            4,
            [],
            0,
            gradient);

    private static VectorGradient Axial(IReadOnlyList<VectorGradientStop>? stops = null) =>
        new(VectorGradientKind.Axial, 0, 0, 0, 1, 0, 0, 30, 0, 0, 40, 10, 20, stops ?? RedBlue);

    private static VectorGradient Radial(IReadOnlyList<VectorGradientStop>? stops = null) =>
        new(VectorGradientKind.Radial, 0.5, 0.5, 0, 0.5, 0.5, 0.5, 30, 0, 0, 40, 10, 20, stops ?? RedBlue);

    private static VectorDrawing Drawing(params IVectorOp[] ops) => new(200, 100, ops);

    private static List<PdfContentOperation> Paint(VectorDrawing drawing)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight));
        var content = page.BeginContent();
        VectorPainter.Draw(content, drawing, 72, 100, 100, 50, PageHeight);
        content.Finish();
        return [.. page.GetContentOperations()];
    }

    private static byte[] PaintToBytes(VectorDrawing drawing)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight));
        var content = page.BeginContent();
        VectorPainter.Draw(content, drawing, 72, 100, 100, 50, PageHeight);
        content.Finish();
        using var stream = new MemoryStream();
        document.Save(stream, new PdfSaveOptions());
        return stream.ToArray();
    }

    private static string[] Operators(IEnumerable<PdfContentOperation> operations) => [.. operations.Select(operation => operation.Operator)];

    private static double[] Numbers(PdfContentOperation operation) => [.. operation.Operands.Select(operand => ((PdfNumber)operand).ToDouble())];

    // ----- shadings -----

    /// <summary>
    ///     Proves that a gradient fill is a saved graphics state that holds the clip of the path, the transform of the gradient,
    ///     and the shading (<c>sh</c>), restored afterwards, with no fill operator for the path, and that the transform is the
    ///     one of the drawing.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_GradientFill_PathClipTransformAndShadingInOneSavedState()
    {
        // Arrange
        var drawing = Drawing(Square(Axial()));

        // Act
        var operations = Paint(drawing);

        // Assert: after the box clip, the white backing, and the transform of the drawing comes the gradient
        var afterDrawingTransform = operations.SkipWhile(operation => operation.Operator != "cm").Skip(1).ToList();
        Assert.Equal(["q", "m", "l", "l", "l", "h", "W", "n", "cm", "sh", "Q", "Q"], Operators(afterDrawingTransform));
        Assert.Equal([30.0, 0, 0, 40, 10, 20], Numbers(afterDrawingTransform[8]));
        Assert.DoesNotContain(operations.Skip(4), operation => operation.Operator is "f" && operations.IndexOf(operation) > 6);
    }

    /// <summary>
    ///     Proves that the file has the shading that the gradient states: an axial shading (type 2) with the two points and an
    ///     exponential color function for two stops, a radial shading (type 3) with its two circles, extended beyond both
    ///     ends (the spread method pad), and that a stop with an opacity gives a soft mask for the shading.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_GradientFill_FileHasTheAxialAndTheRadialShadingExtendedAndAMaskForOpacity()
    {
        // Arrange
        var translucent = new[] { new VectorGradientStop(0, new Rgb(255, 0, 0), 1), new VectorGradientStop(1, new Rgb(0, 0, 255), 0.25) };
        var drawing = Drawing(Square(Axial()), Square(Radial()), Square(Axial(translucent)));

        // Act
        var raw = System.Text.Encoding.Latin1.GetString(PaintToBytes(drawing));

        // Assert
        Assert.Contains("/ShadingType 2", raw, StringComparison.Ordinal);
        Assert.Contains("/ShadingType 3", raw, StringComparison.Ordinal);
        Assert.Contains("/Extend [true true]", raw, StringComparison.Ordinal);
        Assert.Contains("/SMask", raw, StringComparison.Ordinal);
        Assert.Contains("/Luminosity", raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a path that has a gradient and a stroke is filled with the gradient and then stroked with its color and
    ///     line width, and that the stroke is not part of the gradient's saved state.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_GradientFill_WithAStrokeTheStrokeIsDrawnAfterTheGradient()
    {
        // Arrange
        var drawing = Drawing(Square(Axial(), new Rgb(0, 0, 0)));

        // Act
        var operators = Operators(Paint(drawing));

        // Assert: the shading comes before the stroke operator, and the path is written again for the stroke
        var shading = Array.IndexOf(operators, "sh");
        var stroke = Array.IndexOf(operators, "S");
        Assert.True(shading > 0 && stroke > shading, string.Join(' ', operators));
        Assert.Equal(2, operators.Count(@operator => @operator == "h"));
        Assert.Equal(1, operators.Count(@operator => @operator == "sh"));
    }

    /// <summary>
    ///     Proves that a gradient fill uses the fill rule of its path for its clip, and that a gradient on a path of one point
    ///     draws nothing.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_GradientFill_UsesTheFillRuleOfThePathAndNothingForAPoint()
    {
        // Arrange
        var point = new VectorPath([PathVerb.MoveTo], [1, 1], null, 1, false, null, 1, 0, VectorCap.Butt, VectorJoin.Miter, 4, [], 0, Axial());

        // Act
        var evenOdd = Operators(Paint(Drawing(Square(Axial(), evenOdd: true))));
        var nothing = Operators(Paint(Drawing(point)));

        // Assert
        Assert.Contains("W*", evenOdd);
        Assert.Contains("sh", evenOdd);
        Assert.DoesNotContain("sh", nothing);
    }

    // ----- images -----

    /// <summary>
    ///     Proves that an image is drawn (<c>Do</c>) inside a saved graphics state with the transform of its place and a turn
    ///     that puts its top edge at the top of the unit square, and that an opacity below one is a graphics state around it
    ///     (with nothing after it translucent).
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Image_TransformedAndTurnedInASavedStateWithItsOpacity()
    {
        // Arrange
        var image = PdfImage.FromPng(TestImages.Png(4, 2));
        var drawing = Drawing(new VectorImage(image, 100, 0, 0, 50, 10, 20, 1), new VectorImage(image, 20, 0, 0, 10, 60, 5, 0.5));

        // Act
        var operations = Paint(drawing);

        // Assert
        var afterDrawingTransform = operations.SkipWhile(operation => operation.Operator != "cm").Skip(1).ToList();
        Assert.Equal(["q", "cm", "cm", "Do", "Q", "q", "gs", "cm", "cm", "Do", "Q", "Q"], Operators(afterDrawingTransform));
        Assert.Equal([100.0, 0, 0, 50, 10, 20], Numbers(afterDrawingTransform[1]));
        Assert.Equal([1.0, 0, 0, -1, 0, 1], Numbers(afterDrawingTransform[2]));
    }

    /// <summary>
    ///     Proves that the file has an image object with the pixels of the image once, however often it is drawn, and that an
    ///     image with an alpha channel has its soft mask.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Image_FileHasTheImageObjectOnceAndTheMaskOfAnAlphaChannel()
    {
        // Arrange
        var image = PdfImage.FromPng(TestImages.Png(4, 2));
        var pixels = new byte[4 * 2 * 4];
        for (var i = 0; i < 8; i++)
        {
            pixels[i * 4] = 200;
            pixels[(i * 4) + 3] = (byte)(i % 2 == 0 ? 255 : 100);
        }

        var translucent = PdfImage.FromPixels(pixels, 4, 2, PdfPixelFormat.Rgba32);
        var drawing = Drawing(new VectorImage(image, 10, 0, 0, 5, 0, 0, 1), new VectorImage(image, 10, 0, 0, 5, 20, 0, 1), new VectorImage(translucent, 10, 0, 0, 5, 40, 0, 1));

        // Act
        var raw = System.Text.Encoding.Latin1.GetString(PaintToBytes(drawing));

        // Assert: the image of the first two (once), the image of the third, and the mask of the third are three image objects
        Assert.Equal(3, Regex.Matches(raw, @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Contains("/SMask", raw, StringComparison.Ordinal);
    }

    // ----- clip rule -----

    /// <summary>
    ///     Proves that a clip uses the rule of its clip path: non-zero winding by default and even-odd when the clip says so.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Clip_UsesTheRuleOfTheClipPath()
    {
        // Arrange
        var verbs = new[] { PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close };
        double[] coordinates = [0, 0, 50, 0, 25, 40];
        var nonZero = Drawing(new VectorClipStart(verbs, coordinates), Square(null, new Rgb(0, 0, 0)), new VectorClipEnd());
        var evenOdd = Drawing(new VectorClipStart(verbs, coordinates, true), Square(null, new Rgb(0, 0, 0)), new VectorClipEnd());

        // Act
        var plain = Operators(Paint(nonZero));
        var odd = Operators(Paint(evenOdd));

        // Assert: the clip of the box is the first W; the clip path is the second
        Assert.Equal(2, plain.Count(@operator => @operator == "W"));
        Assert.DoesNotContain("W*", plain);
        Assert.Equal(1, odd.Count(@operator => @operator == "W"));
        Assert.Equal(1, odd.Count(@operator => @operator == "W*"));
    }

    // ----- determinism -----

    /// <summary>
    ///     Proves that the same drawing with a gradient, an image, and a clip gives the same file twice.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_GradientImageAndClip_SameDrawingSameFile()
    {
        // Arrange
        var image = PdfImage.FromPng(TestImages.Png(4, 2));
        var drawing = Drawing(
            Square(Radial([new VectorGradientStop(0, new Rgb(255, 255, 0), 1), new VectorGradientStop(1, new Rgb(255, 0, 255), 0.5)])),
            new VectorClipStart([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], [0, 0, 50, 0, 25, 40], true),
            new VectorImage(image, 40, 0, 0, 20, 5, 5, 0.75),
            new VectorClipEnd());

        // Act
        var first = PaintToBytes(drawing);
        var second = PaintToBytes(drawing);

        // Assert
        Assert.Equal(first, second);
    }
}
