using System.Globalization;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Tests for the vector painter: the operators that a drawing becomes in the content of a page (paths, strokes, text,
///     opacity, clip, and the white backing), read back from the page content, and that it is deterministic.
/// </summary>
public class VectorPainterTests
{
    private const double PageHeight = 792;

    private static FontFace Sans => FontLibrary.Default.Resolve(BuiltInTheme.SansFamily, false, false);

    private static VectorPath Rectangle(
        Rgb? fill,
        Rgb? stroke = null,
        double fillAlpha = 1,
        double strokeAlpha = 1,
        bool evenOdd = false,
        double[]? dash = null,
        VectorCap cap = VectorCap.Butt,
        VectorJoin join = VectorJoin.Miter,
        double width = 1,
        double miterLimit = 4) =>
        new(
            [PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close],
            [10, 20, 40, 20, 40, 60, 10, 60],
            fill,
            fillAlpha,
            evenOdd,
            stroke,
            strokeAlpha,
            stroke is null ? 0 : width,
            cap,
            join,
            miterLimit,
            dash ?? [],
            0);

    private static VectorDrawing Drawing(params IVectorOp[] ops) => new(200, 100, ops);

    /// <summary>
    ///     Paints a drawing into a box of 100 by 50 points whose top left is (72, 100) on a page of 792 points, and reads the
    ///     operations of the page content back.
    /// </summary>
    private static List<PdfContentOperation> Paint(VectorDrawing drawing)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight));
        var content = page.BeginContent();
        VectorPainter.Draw(content, drawing, 72, 100, 100, 50, PageHeight);
        content.Finish();
        return [.. page.GetContentOperations()];
    }

    /// <summary>
    ///     Paints a drawing into a box on a page of 792 points, saves the file, and reads it back the way a consumer would:
    ///     the paths and the text with every transform applied, and the glyphs with their places.
    /// </summary>
    private static PdfReadback PaintToFile(VectorDrawing drawing, double x, double yTop, double width, double height)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight));
        var content = page.BeginContent();
        VectorPainter.Draw(content, drawing, x, yTop, width, height, PageHeight);
        content.Finish();
        using var stream = new MemoryStream();
        document.Save(stream, new PdfSaveOptions());
        return PdfReadback.Open(stream.ToArray());
    }

    private static string Operators(IEnumerable<PdfContentOperation> operations) => string.Join(' ', operations.Select(operation => operation.Operator));

    private static double[] Numbers(PdfContentOperation operation) => [.. operation.Operands.Select(operand => ((PdfNumber)operand).ToDouble())];

    private static string Describe(PdfContentOperation operation) =>
        operation.Operator + " " + string.Join(' ', operation.Operands.Select(operand => operand switch
        {
            PdfNumber number => number.ToDouble().ToString("R", CultureInfo.InvariantCulture),
            PdfName name => "/" + name.Value,
            _ => operand.ToString() ?? string.Empty
        }));

    /// <summary>
    ///     Proves that a drawing is wrapped in one saved graphics state, clipped to its box, backed by an opaque white
    ///     rectangle of the box, and scaled and flipped by one transform before anything is drawn.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Box_ClippedBackedWhiteAndTransformedOnce()
    {
        // Arrange: a drawing of 200 by 100 units placed into 100 by 50 points
        var drawing = Drawing(Rectangle(new Rgb(255, 0, 0)));

        // Act
        var operations = Paint(drawing);

        // Assert: the box is the clip and the white backing; the transform scales by a half and flips y at the top of the box
        Assert.Equal("q", operations[0].Operator);
        Assert.Equal("Q", operations[^1].Operator);
        var box = new[] { 72.0, PageHeight - 100 - 50, 100, 50 };
        Assert.Equal(box, Numbers(operations[1]));
        Assert.Equal(["re", "W", "n"], operations.Skip(1).Take(3).Select(operation => operation.Operator));
        var backing = operations.Skip(4).TakeWhile(operation => operation.Operator != "cm").ToList();
        Assert.Contains(backing, operation => operation.Operator == "re" && Numbers(operation).SequenceEqual(box));
        Assert.Equal("f", backing[^1].Operator);
        var transforms = operations.Where(operation => operation.Operator == "cm").ToList();
        Assert.Equal([0.5, 0, 0, -0.5, 72, PageHeight - 100], Numbers(Assert.Single(transforms)));
    }

    /// <summary>
    ///     Proves that a transparent drawing (an equation, which stands in text on the color of its background) is clipped to its
    ///     box and transformed like any drawing but has no white backing: the box is not painted before the drawing is.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_TransparentDrawing_HasNoWhiteBacking()
    {
        // Arrange
        var drawing = new VectorDrawing(200, 100, [Rectangle(new Rgb(255, 0, 0))], Transparent: true);

        // Act
        var operations = Paint(drawing);

        // Assert: the clip of the box and the transform, and the first paint is the path of the drawing, not the box
        Assert.Equal(["q", "re", "W", "n", "cm"], operations.Take(5).Select(operation => operation.Operator));
        var firstPaint = operations.First(operation => operation.Operator is "f" or "S" or "B");
        var beforeFirstPaint = operations.TakeWhile(operation => !ReferenceEquals(operation, firstPaint)).ToList();
        Assert.DoesNotContain(beforeFirstPaint.Skip(4), operation => operation.Operator == "re");
        Assert.Equal(1, operations.Count(operation => operation.Operator == "cm"));
        Assert.Equal("Q", operations[^1].Operator);
    }

    /// <summary>
    ///     Proves that no image is drawn: the picture is paths and text only.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Drawing_NoImageOperators()
    {
        // Arrange
        var drawing = Drawing(Rectangle(new Rgb(0, 0, 0), new Rgb(1, 2, 3)), new VectorText("Hi", Sans, 12, 1, 0, 0, 1, 5, 20, new Rgb(0, 0, 0), 1));

        // Act
        var operators = Operators(Paint(drawing)).Split(' ');

        // Assert
        Assert.DoesNotContain("Do", operators);
        Assert.DoesNotContain("BI", operators);
    }

    /// <summary>
    ///     Proves that the segments of a path are written in order with the paint operator that the fill and stroke call for,
    ///     and the fill rule.
    /// </summary>
    [Theory]
    [InlineData(true, false, false, "f")]
    [InlineData(true, false, true, "f*")]
    [InlineData(false, true, false, "S")]
    [InlineData(true, true, false, "B")]
    [InlineData(true, true, true, "B*")]
    public void VectorPainter_Draw_Path_PaintOperatorFollowsFillStrokeAndRule(bool fill, bool stroke, bool evenOdd, string expected)
    {
        // Arrange
        var path = Rectangle(fill ? new Rgb(10, 20, 30) : null, stroke ? new Rgb(40, 50, 60) : null, evenOdd: evenOdd);

        // Act
        var operations = Paint(Drawing(path));
        var afterTransform = operations.SkipWhile(operation => operation.Operator != "cm").Skip(1).ToList();

        // Assert: after the transform come the colors, then the segments, then the paint operator, then the restore
        Assert.Equal(["m", "l", "l", "l", "h", expected, "Q"], afterTransform.Where(operation => operation.Operator is "m" or "l" or "h" or "f" or "f*" or "S" or "B" or "B*" or "Q").Select(operation => operation.Operator));
        Assert.Equal([10.0, 20.0], Numbers(afterTransform.First(operation => operation.Operator == "m")));
    }

    /// <summary>
    ///     Proves that a curve is written as a cubic curve with all six numbers.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Path_CurveWritesSixNumbers()
    {
        // Arrange
        var path = new VectorPath([PathVerb.MoveTo, PathVerb.CurveTo], [0, 0, 1, 2, 3, 4, 5, 6], null, 1, false, new Rgb(0, 0, 0), 1, 2, VectorCap.Butt, VectorJoin.Miter, 4, [], 0);

        // Act
        var curve = Paint(Drawing(path)).Single(operation => operation.Operator == "c");

        // Assert
        Assert.Equal([1.0, 2, 3, 4, 5, 6], Numbers(curve));
    }

    /// <summary>
    ///     Proves that the line width, cap, join, miter limit, and dash are written for a stroke, and not written again
    ///     while they stay the same.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Stroke_SettingsWrittenOnceWhileUnchanged()
    {
        // Arrange: two strokes with the same settings, then one with a different width
        var first = Rectangle(null, new Rgb(0, 0, 0), dash: [4, 2], cap: VectorCap.Round, join: VectorJoin.Bevel, width: 3, miterLimit: 7);
        var second = Rectangle(null, new Rgb(0, 0, 0), dash: [4, 2], cap: VectorCap.Round, join: VectorJoin.Bevel, width: 3, miterLimit: 7);
        var third = Rectangle(null, new Rgb(0, 0, 0), dash: [4, 2], cap: VectorCap.Round, join: VectorJoin.Bevel, width: 5, miterLimit: 7);

        // Act
        var operations = Paint(Drawing(first, second, third));

        // Assert
        Assert.Equal([3.0, 5.0], operations.Where(operation => operation.Operator == "w").Select(operation => Numbers(operation)[0]));
        Assert.Single(operations, operation => operation.Operator == "J");
        Assert.Equal(1.0, Numbers(operations.Single(operation => operation.Operator == "J"))[0]);
        Assert.Equal(2.0, Numbers(operations.Single(operation => operation.Operator == "j"))[0]);
        Assert.Equal(7.0, Numbers(operations.Single(operation => operation.Operator == "M"))[0]);
        Assert.Single(operations, operation => operation.Operator == "d");
        Assert.Equal(3, operations.Count(operation => operation.Operator == "S"));
    }

    /// <summary>
    ///     Proves that a solid line after a dashed one resets the dash pattern.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Stroke_SolidAfterDashedResetsTheDash()
    {
        // Arrange
        var dashed = Rectangle(null, new Rgb(0, 0, 0), dash: [4, 2]);
        var solid = Rectangle(null, new Rgb(0, 0, 0));

        // Act
        var dashes = Paint(Drawing(dashed, solid)).Where(operation => operation.Operator == "d").ToList();

        // Assert
        Assert.Equal(2, dashes.Count);
        Assert.Empty(((PdfArray)dashes[1].Operands[0]));
    }

    /// <summary>
    ///     Proves that colors are written only when they change.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Colors_WrittenOnlyWhenTheyChange()
    {
        // Arrange: the same fill twice, then another
        var drawing = Drawing(Rectangle(new Rgb(255, 0, 0)), Rectangle(new Rgb(255, 0, 0)), Rectangle(new Rgb(0, 0, 255)));

        // Act
        var colors = Paint(drawing).Where(operation => operation.Operator == "rg").ToList();

        // Assert: red once, blue once (the white of the backing is a gray, not an rgb color)
        Assert.Equal(2, colors.Count);
        Assert.Equal([1.0, 0, 0], Numbers(colors[0]));
        Assert.Equal([0.0, 0, 1], Numbers(colors[1]));
    }

    /// <summary>
    ///     Proves that a translucent fill or stroke is drawn inside its own saved state with a graphics state, that the same
    ///     opacity uses the same graphics state resource, and that an opaque path after it is not translucent.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Opacity_GraphicsStateInsideSavedStateAndShared()
    {
        // Arrange
        var drawing = Drawing(
            Rectangle(new Rgb(0, 0, 0), fillAlpha: 0.5),
            Rectangle(new Rgb(0, 0, 0), fillAlpha: 0.5),
            Rectangle(new Rgb(0, 0, 0)),
            Rectangle(null, new Rgb(0, 0, 0), strokeAlpha: 0.25));

        // Act
        var operations = Paint(drawing);
        var states = operations.Where(operation => operation.Operator == "gs").Select(operation => ((PdfName)operation.Operands[0]).Value).ToList();

        // Assert: three translucent paths, two of them with the same state; each is bracketed by q and Q
        Assert.Equal(3, states.Count);
        Assert.Equal(states[0], states[1]);
        Assert.NotEqual(states[0], states[2]);
        Assert.Equal(4, operations.Count(operation => operation.Operator == "q"));
        Assert.Equal(operations.Count(operation => operation.Operator == "q"), operations.Count(operation => operation.Operator == "Q"));
    }

    /// <summary>
    ///     Proves that the colors that were set inside a translucent path are set again for the next path, because the
    ///     restored state does not keep them.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Opacity_ColorSetAgainAfterTheRestore()
    {
        // Arrange: red translucent, then red opaque
        var drawing = Drawing(Rectangle(new Rgb(255, 0, 0), fillAlpha: 0.5), Rectangle(new Rgb(255, 0, 0)));

        // Act
        var colors = Paint(drawing).Where(operation => operation.Operator == "rg").Select(Numbers).ToList();

        // Assert: red inside the translucent state, then red again outside it
        Assert.Equal(2, colors.Count);
        Assert.Equal([1.0, 0, 0], colors[0]);
        Assert.Equal([1.0, 0, 0], colors[1]);
    }

    /// <summary>
    ///     Proves that a run of text is one text object with the font and size, the text matrix of the drawing with the
    ///     glyph flip applied, the text, and the color.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Text_FontSizeMatrixAndText()
    {
        // Arrange: a run at (5, 20) in the drawing, as a rotated matrix
        var text = new VectorText("Hello", Sans, 16, 0, -1, 1, 0, 5, 20, new Rgb(51, 51, 51), 1);

        // Act
        var operations = Paint(Drawing(text));
        var begin = operations.FindIndex(operation => operation.Operator == "BT");
        var end = operations.FindIndex(operation => operation.Operator == "ET");

        // Assert
        Assert.True(begin > 0 && end > begin);
        var inside = operations.Skip(begin + 1).Take(end - begin - 1).ToList();
        Assert.Equal(["Tf", "Tm", "Tj"], inside.Select(operation => operation.Operator));
        Assert.Equal(16.0, ((PdfNumber)inside[0].Operands[1]).ToDouble());
        Assert.Equal([0.0, -1, -1, -0, 5, 20], Numbers(inside[1]));
        Assert.NotEmpty(inside[2].Operands);
        Assert.Equal([0.2, 0.2, 0.2], Numbers(operations.Take(begin).Last(operation => operation.Operator == "rg")), new DoubleComparer());
    }

    /// <summary>
    ///     Proves that translucent text is bracketed by its own saved state and graphics state.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Text_TranslucentInsideSavedState()
    {
        // Arrange
        var text = new VectorText("Hi", Sans, 12, 1, 0, 0, 1, 5, 20, new Rgb(0, 0, 0), 0.5);

        // Act
        var operators = Paint(Drawing(text)).Select(operation => operation.Operator).ToList();

        // Assert: the saved state is opened before the text object and closed after it
        var gs = operators.IndexOf("gs");
        Assert.True(gs > 0);
        Assert.Equal("q", operators[gs - 1]);
        Assert.True(operators.IndexOf("BT") > gs);
        Assert.True(operators.IndexOf("ET") < operators.FindLastIndex(operator_ => operator_ == "Q"));
        Assert.Equal(operators.Count(operator_ => operator_ == "q"), operators.Count(operator_ => operator_ == "Q"));
    }

    /// <summary>
    ///     Proves that a path that has only a move draws nothing, because PDF has no operator for a lone point.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Path_OnlyAMove_DrawsNothing()
    {
        // Arrange
        var path = new VectorPath([PathVerb.MoveTo], [1, 2], new Rgb(0, 0, 0), 1, false, null, 1, 0, VectorCap.Butt, VectorJoin.Miter, 4, [], 0);

        // Act
        var operators = Paint(Drawing(path)).Select(operation => operation.Operator).ToList();

        // Assert
        Assert.DoesNotContain("m", operators);
    }

    /// <summary>
    ///     Proves that painting the same drawing twice writes the same operations.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_SameDrawing_SameOperations()
    {
        // Arrange
        var drawing = Drawing(
            Rectangle(new Rgb(1, 2, 3), new Rgb(4, 5, 6), fillAlpha: 0.3, dash: [3, 1]),
            new VectorText("Same", Sans, 11, 1, 0, 0, 1, 3, 9, new Rgb(7, 8, 9), 0.9));

        // Act
        var first = Paint(drawing).Select(Describe).ToList();
        var second = Paint(drawing).Select(Describe).ToList();

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a clip is written as a saved state, the path of the clip, and the clip operators, with everything it
    ///     holds drawn inside, and that the state is restored at its end; and that the settings that the painter remembers are
    ///     the ones that are in force after the restore (a color set inside the clip is written again outside it).
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Clip_SavedStateClipPathAndRestoredSettings()
    {
        // Arrange: a red stroke, a clip with a blue stroke inside, then red again (still set) and blue (set again)
        var red = new Rgb(255, 0, 0);
        var blue = new Rgb(0, 0, 255);
        var clip = new VectorClipStart([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], [1, 2, 3, 2, 3, 4, 1, 4]);
        var drawing = Drawing(Rectangle(null, red), clip, Rectangle(null, blue), new VectorClipEnd(), Rectangle(null, red), Rectangle(null, blue));

        // Act
        var operations = Paint(drawing);

        // Assert: the clip path is written between a save and the clip operators, once, with its own coordinates
        var operators = operations.Select(operation => operation.Operator).ToList();
        var clipAt = operators.IndexOf("W", 4);
        Assert.Equal(["q", "m", "l", "l", "l", "h", "W", "n"], operators.Skip(clipAt - 6).Take(8));
        Assert.Equal([1.0, 2.0], Numbers(operations[clipAt - 5]));
        Assert.Equal(operators.Count(op => op == "q"), operators.Count(op => op == "Q"));

        // The colors: red, blue inside the clip, and blue again after the restore (red is in force there, so only blue is written)
        var strokeColors = operations.Where(operation => operation.Operator == "RG").Select(Numbers).ToList();
        Assert.Equal([[1.0, 0.0, 0.0], [0.0, 0.0, 1.0], [0.0, 0.0, 1.0]], strokeColors);
    }

    /// <summary>
    ///     Proves that a drawing that starts a clip and never ends it is still written as balanced content, and that the end of
    ///     a clip that was not started changes nothing.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_UnbalancedClips_StillBalancedContent()
    {
        // Arrange
        var clip = new VectorClipStart([PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close], [0, 0, 10, 0, 10, 10]);
        var open = Drawing(clip, clip, Rectangle(new Rgb(1, 2, 3)));
        var stray = Drawing(new VectorClipEnd(), Rectangle(new Rgb(1, 2, 3)));

        // Act
        var openOperators = Paint(open).Select(operation => operation.Operator).ToList();
        var strayOperators = Paint(stray).Select(operation => operation.Operator).ToList();

        // Assert
        Assert.Equal(openOperators.Count(op => op == "q"), openOperators.Count(op => op == "Q"));
        Assert.Equal(3, openOperators.Count(op => op == "W"));
        Assert.Equal(strayOperators.Count(op => op == "q"), strayOperators.Count(op => op == "Q"));
        Assert.Equal(1, strayOperators.Count(op => op == "W"));
    }

    /// <summary>
    ///     Proves the opacity values themselves, resolved from the graphics states in the resources of the page: a fill, a
    ///     stroke, a path with both, and text each get exactly the opacity of the drawing for the right operation (the fill
    ///     opacity is the non-stroking <c>ca</c>, the stroke opacity the stroking <c>CA</c>, never swapped), and the
    ///     operation that follows each translucent one is fully opaque, so no opacity leaks past its restore.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_Opacity_ValuesAreExactForFillStrokeBothAndTextAndDoNotLeak()
    {
        // Arrange: every translucent item is followed by an opaque one of the same kind
        var black = new Rgb(0, 0, 0);
        var drawing = Drawing(
            Rectangle(black, fillAlpha: 0.5),
            Rectangle(black),
            Rectangle(null, black, strokeAlpha: 0.25),
            Rectangle(null, black),
            Rectangle(black, new Rgb(1, 2, 3), fillAlpha: 0.3, strokeAlpha: 0.7),
            Rectangle(black, new Rgb(1, 2, 3)),
            Rectangle(black, new Rgb(1, 2, 3), strokeAlpha: 0.4),
            Rectangle(black, new Rgb(1, 2, 3)),
            new VectorText("Hi", Sans, 12, 1, 0, 0, 1, 5, 20, black, 0.6),
            new VectorText("Hi", Sans, 12, 1, 0, 0, 1, 5, 20, black, 1));

        // Act
        using var pdf = PaintToFile(drawing, 72, 100, 100, 50);
        var (paints, texts) = PageContentReadback.Read(pdf.Document.Pages[0], pdf.Document);

        // Assert: the first paint is the white backing (opaque); then the fill and stroke opacity in force for each path
        Assert.Equal((1.0, 1.0), (paints[0].FillAlpha, paints[0].StrokeAlpha));
        Assert.Equal(
            [(0.5, 1.0), (1.0, 1.0), (1.0, 0.25), (1.0, 1.0), (0.3, 0.7), (1.0, 1.0), (1.0, 0.4), (1.0, 1.0)],
            paints.Skip(1).Select(paint => (paint.FillAlpha, paint.StrokeAlpha)));
        Assert.Equal([0.6, 1.0], texts.Select(text => text.FillAlpha));
    }

    /// <summary>
    ///     Proves that a drawing is placed exactly: every coordinate of a path lands at the box origin plus the drawing
    ///     coordinate scaled to the box, with the top of the drawing at the top of the box (y flipped), for boxes with
    ///     different origins, sizes, and aspect ratios, and the clip and the white backing are the box itself.
    /// </summary>
    [Theory]
    [InlineData(200, 100, 72, 100, 100, 50)]
    [InlineData(200, 100, 10, 5, 120, 30)]
    [InlineData(96, 96, 300, 400, 50, 200)]
    [InlineData(40, 400, 0, 0, 612, 792)]
    public void VectorPainter_Draw_Box_EveryCoordinateLandsAtTheScaledPlaceInThePage(double drawingWidth, double drawingHeight, double x, double yTop, double width, double height)
    {
        // Arrange: a rectangle and a curve with known coordinates
        var rectangle = Rectangle(new Rgb(1, 2, 3));
        var curve = new VectorPath([PathVerb.MoveTo, PathVerb.CurveTo], [4, 8, 12, 16, 20, 24, 28, 32], null, 1, false, new Rgb(0, 0, 0), 1, 1, VectorCap.Butt, VectorJoin.Miter, 4, [], 0);
        var drawing = new VectorDrawing(drawingWidth, drawingHeight, [rectangle, curve]);

        // Act
        using var pdf = PaintToFile(drawing, x, yTop, width, height);
        var (paints, _) = PageContentReadback.Read(pdf.Document.Pages[0], pdf.Document);

        // Assert: independent of the painter, a point (px, py) of the drawing is at (x + px w / dw, 792 - yTop - py h / dh)
        (double X, double Y) Place(double px, double py) => (x + (px * width / drawingWidth), PageHeight - yTop - (py * height / drawingHeight));
        var backing = paints[0];
        AssertPoints([(x, PageHeight - yTop - height), (x + width, PageHeight - yTop - height), (x + width, PageHeight - yTop), (x, PageHeight - yTop)], backing.Points);
        AssertPoints([Place(10, 20), Place(40, 20), Place(40, 60), Place(10, 60)], paints[1].Points);
        AssertPoints([Place(4, 8), Place(12, 16), Place(20, 24), Place(28, 32)], paints[2].Points);
    }

    /// <summary>
    ///     Proves that text is placed and oriented by the text matrix of the drawing through the whole page transform: the
    ///     first glyph starts at the transformed point of the matrix, the baseline runs in the transformed direction (upright
    ///     for the identity, downward for a quarter turn, upward for the opposite quarter turn, and squashed for a diagonal
    ///     in a box of another aspect ratio), and the text is not mirrored.
    /// </summary>
    [Theory]
    [InlineData(1, 0, 0, 1, 0)]
    [InlineData(0, 1, -1, 0, 90)]
    [InlineData(0, -1, 1, 0, 270)]
    [InlineData(-1, 0, 0, -1, 180)]
    [InlineData(0.7071067811865476, 0.7071067811865476, -0.7071067811865476, 0.7071067811865476, 26.56505117707799)]
    public void VectorPainter_Draw_Text_FirstGlyphAtTheTransformedPointAndBaselineInTheTransformedDirection(double a, double b, double c, double d, double expectedDegrees)
    {
        // Arrange: a drawing of 200 by 100 units in a box of 120 by 30 points, so that the scale is not uniform (0.6 by 0.3)
        const double x = 40, yTop = 60, width = 120, height = 30;
        var drawing = Drawing(new VectorText("Hello", Sans, 16, a, b, c, d, 50, 60, new Rgb(0, 0, 0), 1));

        // Act
        using var pdf = PaintToFile(drawing, x, yTop, width, height);
        var letters = pdf.Letters(0);

        // Assert: the origin is the matrix translation (50, 60) of the drawing, placed in the page
        Assert.Equal("Hello", string.Concat(letters.Select(letter => letter.Text)));
        Assert.Equal(x + (50 * width / 200), letters[0].Origin.X, 6);
        Assert.Equal(PageHeight - yTop - (60 * height / 100), letters[0].Origin.Y, 6);

        // The baseline direction is the (a, b) direction of the matrix scaled by the box, clockwise on the page, for every glyph
        Assert.All(letters, letter => Assert.Equal(expectedDegrees, letter.Rotation, 4));

        // Not mirrored: the glyph body lies on the "up" side of its baseline. Up is the direction of (0, -1) in the text
        // matrix, which is (-c, -d) in the drawing and (-c sx, d sy) on the page (the page y axis points up)
        var upX = -c * width / 200;
        var upY = d * height / 100;
        var letter = letters[0];
        var centerX = (letter.Bounds.Left + letter.Bounds.Right) / 2;
        var centerY = (letter.Bounds.Bottom + letter.Bounds.Top) / 2;
        Assert.True(((centerX - letter.Origin.X) * upX) + ((centerY - letter.Origin.Y) * upY) > 0, "The glyph must lie on the up side of its baseline.");
    }

    private static void AssertPoints(IReadOnlyList<(double X, double Y)> expected, IReadOnlyList<(double X, double Y)> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].X, actual[i].X, 6);
            Assert.Equal(expected[i].Y, actual[i].Y, 6);
        }
    }

    /// <summary>
    ///     Proves that a null content builder or drawing is a programming error that throws.
    /// </summary>
    [Fact]
    public void VectorPainter_Draw_NullArguments_Throw()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var content = document.AddPage(new PdfRectangle(0, 0, 612, PageHeight)).BeginContent();

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => VectorPainter.Draw(null!, Drawing(), 0, 0, 1, 1, PageHeight));
        Assert.Throws<ArgumentNullException>(() => VectorPainter.Draw(content, null!, 0, 0, 1, 1, PageHeight));
    }

    /// <summary>
    ///     Compares numbers with a small tolerance (colors are fractions of 255).
    /// </summary>
    private sealed class DoubleComparer : IEqualityComparer<double[]>
    {
        /// <inheritdoc/>
        public bool Equals(double[]? x, double[]? y) =>
            x is not null && y is not null && x.Length == y.Length && x.Zip(y, (a, b) => Math.Abs(a - b) < 1e-3).All(close => close);

        /// <inheritdoc/>
        public int GetHashCode(double[] obj) => obj.Length;
    }
}
