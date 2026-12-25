using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Tests for the two things that the vector painter writes for text and strokes that the SVG translator used to refuse:
///     character and word spacing of text (the character spacing operator, and position adjustments after the spaces, because
///     the word spacing operator does nothing in an embedded font), and a stroke under a transform of its own (an uneven scale
///     distorts the stroke), with the pen settings that were known before put back and the output the same every time.
/// </summary>
public class VectorPainterSpacingTests
{
    private const double PageHeight = 792;

    private static readonly Rgb Black = new(0, 0, 0);

    private static FontFace Sans => FontLibrary.Default.Resolve(BuiltInTheme.SansFamily, false, false);

    private static VectorPath Line(Rgb stroke, double width, VectorTransform? transform = null, double[]? dash = null) =>
        new(
            [PathVerb.MoveTo, PathVerb.LineTo],
            [10, 20, 90, 20],
            null,
            1,
            false,
            stroke,
            1,
            width,
            VectorCap.Butt,
            VectorJoin.Miter,
            4,
            dash ?? [],
            0,
            null,
            transform);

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

    private static PdfReadback PaintToFile(VectorDrawing drawing)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight));
        var content = page.BeginContent();
        VectorPainter.Draw(content, drawing, 72, 100, 100, 50, PageHeight);
        content.Finish();
        using var stream = new MemoryStream();
        document.Save(stream, new PdfSaveOptions());
        return PdfReadback.Open(stream.ToArray());
    }

    private static double[] Numbers(PdfContentOperation operation) => [.. operation.Operands.Select(operand => ((PdfNumber)operand).ToDouble())];

    // ----- a stroke under a transform -----

    /// <summary>
    ///     Proves that a path with a transform is drawn inside its own saved state under that transform, with the segments and
    ///     the stroke width in the coordinates of the path (the width is written as it is, so that the transform distorts it),
    ///     and the stroke painted last.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_PathWithTransform_StrokeUnderTheTransformInItsOwnSavedState()
    {
        // Arrange
        var drawing = Drawing(Line(new Rgb(255, 0, 0), 4, new VectorTransform(3, 0, 0, 1, 5, 6), [2, 1]));

        // Act
        var operations = Paint(drawing);

        // Assert: after the page transform: q, the transform, the settings, the segments, the stroke, Q, and the Q of the page
        var start = operations.FindIndex(operation => operation.Operator == "cm");
        var tail = operations.Skip(start + 1).Select(operation => operation.Operator).ToList();
        Assert.Equal(["q", "cm"], tail.Take(2));
        Assert.Equal(["m", "l", "S", "Q", "Q"], tail.TakeLast(5));
        Assert.Contains("w", tail);
        Assert.Contains("d", tail);
        var inner = operations.Skip(start + 2).ToList();
        Assert.Equal([3.0, 0.0, 0.0, 1.0, 5.0, 6.0], Numbers(inner[0]));
        Assert.Equal([4.0], Numbers(inner.First(operation => operation.Operator == "w")));
        Assert.Equal([10.0, 20.0], Numbers(inner.First(operation => operation.Operator == "m")));
        Assert.Equal([90.0, 20.0], Numbers(inner.First(operation => operation.Operator == "l")));
    }

    /// <summary>
    ///     Proves that the stroke lands where the transform puts it: the points of the path in the page are the points of the
    ///     path in its own coordinates through the transform and then through the placement of the drawing.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_PathWithTransform_PointsLandThroughBothTransforms()
    {
        // Arrange: a stroke scaled by 3 along x, moved by (5, 6), in a 200 by 100 drawing placed at 72, 100 in a 100 by 50 box
        var drawing = Drawing(Line(Black, 2, new VectorTransform(3, 0, 0, 1, 5, 6)));

        // Act
        using var pdf = PaintToFile(drawing);
        var (paints, _) = PageContentReadback.Read(pdf.Document.Pages[0], pdf.Document);

        // Assert
        static (double X, double Y) Place(double x, double y) => (72 + (((3 * x) + 5) * 0.5), PageHeight - 100 - ((y + 6) * 0.5));
        // Assert: the stroke of the transformed path is the only paint after the white backing
        var stroke = Assert.Single(paints.Skip(1));
        Assert.Equal("S", stroke.Operator);
        Assert.Equal(2, stroke.Points.Count);
        Assert.Equal(Place(10, 20).X, stroke.Points[0].X, 6);
        Assert.Equal(Place(10, 20).Y, stroke.Points[0].Y, 6);
        Assert.Equal(Place(90, 20).X, stroke.Points[1].X, 6);
        Assert.Equal(Place(90, 20).Y, stroke.Points[1].Y, 6);
    }

    /// <summary>
    ///     Proves that the settings that were known before a path with a transform are still known after it: the saved state
    ///     brings them back, so the path after it writes only what differs from them, and the path inside does not write a
    ///     setting that already holds.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_PathWithTransform_PenStateBeforeItIsRestored()
    {
        // Arrange: a stroke of width 2 in black, one under a transform in red with width 5, and the first again
        var drawing = Drawing(
            Line(Black, 2),
            Line(new Rgb(255, 0, 0), 5, new VectorTransform(2, 0, 0, 1, 0, 0)),
            Line(Black, 2));

        // Act
        var operations = Paint(drawing);
        var widths = operations.Where(operation => operation.Operator == "w").Select(operation => Numbers(operation)[0]).ToList();
        var colors = operations.Where(operation => operation.Operator == "RG").Select(Numbers).ToList();

        // Assert: the first writes both; the transformed one writes its own; the last writes neither (both are as they were)
        Assert.Equal([2.0, 5.0], widths);
        Assert.Equal(2, colors.Count);
        Assert.Equal([1.0, 0.0, 0.0], colors[1]);
        Assert.Equal(3, operations.Count(operation => operation.Operator == "S"));
    }

    /// <summary>
    ///     Proves that a path with a transform and an opacity is drawn with that opacity inside its saved state, and that the
    ///     opacity does not leak to the path after it.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_PathWithTransform_OpacityStaysInsideItsState()
    {
        // Arrange
        var faded = Line(Black, 2, new VectorTransform(2, 0, 0, 1, 0, 0)) with { StrokeAlpha = 0.4 };
        var drawing = Drawing(faded, Line(Black, 2));

        // Act
        using var pdf = PaintToFile(drawing);
        var (paints, _) = PageContentReadback.Read(pdf.Document.Pages[0], pdf.Document);

        // Assert
        Assert.Equal([1.0, 0.4, 1.0], paints.Select(paint => paint.StrokeAlpha));
    }

    /// <summary>
    ///     Proves that a path with a transform and a fill is drawn filled and stroked under the transform (the painter handles a
    ///     fill, though the translator makes it a separate operation), and that one with neither draws only the stroke operator
    ///     it was given.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_PathWithTransform_FillAndStrokeTogether()
    {
        // Arrange
        var both = Line(Black, 2, new VectorTransform(2, 0, 0, 1, 0, 0)) with { Fill = new Rgb(1, 2, 3) };

        // Act
        var operations = Paint(Drawing(both));

        // Assert
        Assert.Contains(operations, operation => operation.Operator == "B");
        Assert.Contains(operations, operation => operation.Operator == "rg");
    }

    // ----- character and word spacing -----

    private static VectorText Text(string text, double charSpacing = 0, double wordSpacing = 0, double alpha = 1) =>
        new(text, Sans, 16, 1, 0, 0, 1, 20, 40, Black, alpha, charSpacing, wordSpacing);

    /// <summary>
    ///     Proves that character spacing is written before the text inside the text object and put back to zero after it, and
    ///     that a run without spacing writes no spacing operator at all (its output is as it was).
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_CharacterSpacing_WrittenInsideTheTextObjectAndPutBack()
    {
        // Act
        var spaced = Paint(Drawing(Text("Hello", charSpacing: 3)));
        var plain = Paint(Drawing(Text("Hello")));

        // Assert
        var inside = spaced.SkipWhile(operation => operation.Operator != "BT").TakeWhile(operation => operation.Operator != "ET").ToList();
        Assert.Equal(["BT", "Tf", "Tm", "Tc", "Tj", "Tc"], inside.Select(operation => operation.Operator));
        Assert.Equal([3.0], Numbers(inside[3]));
        Assert.Equal([0.0], Numbers(inside[5]));
        Assert.DoesNotContain(plain, operation => operation.Operator is "Tc" or "TJ" or "Tw");
    }

    /// <summary>
    ///     Proves that negative character spacing is written as it is.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_CharacterSpacing_Negative_WrittenAsItIs()
    {
        // Act
        var operations = Paint(Drawing(Text("Hello", charSpacing: -1.5)));

        // Assert
        Assert.Equal([-1.5], Numbers(operations.First(operation => operation.Operator == "Tc")));
    }

    /// <summary>
    ///     Proves that every glyph is moved by the spacing: the distance between the origins of two letters is the advance of the
    ///     first plus the spacing, in the scale of the page.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_CharacterSpacing_EveryGlyphIsMovedBySpacing()
    {
        // Act: a drawing of 200 units in 100 points is scaled by one half
        using var spaced = PaintToFile(Drawing(Text("Hello", charSpacing: 4)));
        using var plain = PaintToFile(Drawing(Text("Hello")));
        var s = spaced.Letters(0);
        var p = plain.Letters(0);

        // Assert
        Assert.Equal("Hello", string.Concat(s.Select(letter => letter.Text)));
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(((Sans.MeasureUnkerned("Hello"[i].ToString(), 16)) + 4) * 0.5, s[i + 1].Origin.X - s[i].Origin.X, 4);
            Assert.Equal(Sans.MeasureUnkerned("Hello"[i].ToString(), 16) * 0.5, p[i + 1].Origin.X - p[i].Origin.X, 4);
        }
    }

    /// <summary>
    ///     Proves that word spacing is written as position adjustments after each space (the word spacing operator does nothing
    ///     in an embedded font), with the adjustment in thousandths of the font size and negative for extra width, and that the
    ///     spaces stay in the text.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_WordSpacing_AdjustmentAfterEachSpace()
    {
        // Act
        var operations = Paint(Drawing(Text("a b c", wordSpacing: 6)));

        // Assert
        Assert.DoesNotContain(operations, operation => operation.Operator == "Tw");
        var show = Assert.Single(operations, operation => operation.Operator == "TJ");
        var items = ((PdfArray)show.Operands[0]).Cast<PdfObject>().ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal(-6.0 / 16 * 1000, ((PdfNumber)items[1]).ToDouble(), 6);
        Assert.Equal(-6.0 / 16 * 1000, ((PdfNumber)items[3]).ToDouble(), 6);
        Assert.IsType<PdfString>(items[0]);
        Assert.IsType<PdfString>(items[4]);
    }

    /// <summary>
    ///     Proves that word spacing moves the word after a space by the spacing, that a negative spacing moves it back, and that
    ///     the letters of the text are read back whole.
    /// </summary>
    /// <param name="spacing">The word spacing.</param>
    [Theory]
    [InlineData(6.0)]
    [InlineData(-2.0)]
    public void VectorPainter_Draw_WordSpacing_NextWordMovesBySpacing(double spacing)
    {
        // Act
        using var spaced = PaintToFile(Drawing(Text("a b", wordSpacing: spacing)));
        using var plain = PaintToFile(Drawing(Text("a b")));
        var s = spaced.Letters(0).Where(letter => letter.Text != " ").ToList();
        var p = plain.Letters(0).Where(letter => letter.Text != " ").ToList();

        // Assert
        Assert.Equal(2, s.Count);
        Assert.Equal("ab", string.Concat(s.Select(letter => letter.Text)));
        Assert.Equal(spacing * 0.5, (s[1].Origin.X - s[0].Origin.X) - (p[1].Origin.X - p[0].Origin.X), 4);
    }

    /// <summary>
    ///     Proves that both spacings together, a no-break space, and a text of several faces (a symbol from the fallback fonts)
    ///     are drawn, and that spacing set inside a translucent run does not leak out of it.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Spacing_BothFallbackFaceAndOpacity_DoNotLeak()
    {
        // Arrange
        var drawing = Drawing(Text("a\u00A0b \u2713 c", charSpacing: 2, wordSpacing: 3, alpha: 0.5), Text("after"));

        // Act
        var operations = Paint(drawing);
        using var pdf = PaintToFile(drawing);

        // Assert: Tc is set and put back inside the translucent state; the later run writes none; the text reads back whole
        Assert.Equal(2, operations.Count(operation => operation.Operator == "Tc"));
        Assert.Contains(operations, operation => operation.Operator == "TJ");
        Assert.Equal(operations.Count(operation => operation.Operator == "q"), operations.Count(operation => operation.Operator == "Q"));
        Assert.Contains("after", pdf.AllText, StringComparison.Ordinal);
        var lastText = operations.Last(operation => operation.Operator is "Tj" or "TJ");
        Assert.Equal("Tj", lastText.Operator);
    }

    /// <summary>
    ///     Proves that the same drawing gives the same bytes on every run, spacing and transformed strokes included: the
    ///     drawing is built twice from scratch, each is painted into its own PDF file, and the two complete files (and the
    ///     operators of their pages) are compared.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_SpacingAndTransformedStrokes_AreDeterministic()
    {
        // Arrange: a drawing with a transformed dashed stroke and spaced text, made anew for each run
        static VectorDrawing Build() => Drawing(Line(Black, 2, new VectorTransform(3, 0, 0, 1, 0, 0), [3, 1]), Text("Same text here", 1.5, 4));

        static byte[] Render(VectorDrawing drawing)
        {
            using var document = PdfDocument.Create();
            var page = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight));
            var content = page.BeginContent();
            VectorPainter.Draw(content, drawing, 72, 100, 100, 50, PageHeight);
            content.Finish();
            return document.ToArray(new PdfSaveOptions { CompressStreams = false });
        }

        // Act: two independent runs, each with its own drawing and its own document
        var first = Render(Build());
        var second = Render(Build());

        // Assert: the files are byte for byte the same, and they hold the spacing and the transformed stroke
        Assert.NotEmpty(first);
        Assert.Equal(first, second);
        using var readback = PdfReadback.Open(first);
        var operators = readback.Operators(0);
        Assert.Contains("Tc", operators);
        Assert.Contains("cm", operators);
        Assert.Contains("Same", readback.AllText, StringComparison.Ordinal);
    }
}
