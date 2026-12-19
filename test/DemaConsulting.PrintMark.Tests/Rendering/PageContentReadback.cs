using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     A path that a page paints, as read back from the content stream with every transform of the page applied.
/// </summary>
/// <param name="Operator">The paint operator, for example <c>f</c>, <c>S</c>, or <c>B</c>.</param>
/// <param name="Points">The end points and control points of the path in page coordinates (points from the bottom-left corner).</param>
/// <param name="FillAlpha">The fill opacity in force when the path is painted (1 when no graphics state changed it).</param>
/// <param name="StrokeAlpha">The stroke opacity in force when the path is painted (1 when no graphics state changed it).</param>
internal sealed record ReadPaint(string Operator, IReadOnlyList<(double X, double Y)> Points, double FillAlpha, double StrokeAlpha)
{
    /// <summary>
    ///     Gets the smallest x of the path.
    /// </summary>
    public double MinX => Points.Min(point => point.X);

    /// <summary>
    ///     Gets the largest x of the path.
    /// </summary>
    public double MaxX => Points.Max(point => point.X);

    /// <summary>
    ///     Gets the smallest y of the path.
    /// </summary>
    public double MinY => Points.Min(point => point.Y);

    /// <summary>
    ///     Gets the largest y of the path.
    /// </summary>
    public double MaxY => Points.Max(point => point.Y);
}

/// <summary>
///     A run of text that a page shows, with the opacity in force.
/// </summary>
/// <param name="FillAlpha">The fill opacity in force when the text is shown.</param>
internal sealed record ReadShownText(double FillAlpha);

/// <summary>
///     What a page content stream paints: the paths with their coordinates after the transforms of the page, and the text
///     with its opacity. A small interpreter of the graphics state (<c>q</c>, <c>Q</c>, <c>cm</c>, and <c>gs</c>) written
///     from the PDF specification and independent of the renderer under test, so that a test can state where a drawing
///     ends up on the page and which opacity each operation has.
/// </summary>
internal static class PageContentReadback
{
    /// <summary>
    ///     Reads the paints of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="resolver">The document, which resolves the references of the resource dictionary.</param>
    /// <returns>The paths and the shown text in drawing order.</returns>
    public static (IReadOnlyList<ReadPaint> Paints, IReadOnlyList<ReadShownText> Texts) Read(PdfPage page, IPdfObjectResolver resolver)
    {
        var graphicsStates = page.Resources.Get<PdfDictionary>("ExtGState", resolver);
        var paints = new List<ReadPaint>();
        var texts = new List<ReadShownText>();
        var stack = new Stack<(Matrix Ctm, double Fill, double Stroke)>();
        var ctm = Matrix.Identity;
        double fillAlpha = 1, strokeAlpha = 1;
        var points = new List<(double X, double Y)>();

        foreach (var operation in page.GetContentOperations())
        {
            var n = operation.Operands.Select(operand => operand is PdfNumber number ? number.ToDouble() : 0).ToArray();
            switch (operation.Operator)
            {
                case "q":
                    stack.Push((ctm, fillAlpha, strokeAlpha));
                    break;
                case "Q":
                    (ctm, fillAlpha, strokeAlpha) = stack.Pop();
                    break;
                case "cm":
                    // The new matrix is applied first, then the matrix that was in force
                    ctm = new Matrix(n[0], n[1], n[2], n[3], n[4], n[5]).Then(ctm);
                    break;
                case "gs":
                    var state = graphicsStates?.Get<PdfDictionary>(((PdfName)operation.Operands[0]).Value, resolver);
                    fillAlpha = state?.Get("ca") is PdfNumber ca ? ca.ToDouble() : fillAlpha;
                    strokeAlpha = state?.Get("CA") is PdfNumber stroke ? stroke.ToDouble() : strokeAlpha;
                    break;
                case "m":
                case "l":
                    points.Add(ctm.Apply(n[0], n[1]));
                    break;
                case "c":
                    points.Add(ctm.Apply(n[0], n[1]));
                    points.Add(ctm.Apply(n[2], n[3]));
                    points.Add(ctm.Apply(n[4], n[5]));
                    break;
                case "re":
                    points.Add(ctm.Apply(n[0], n[1]));
                    points.Add(ctm.Apply(n[0] + n[2], n[1]));
                    points.Add(ctm.Apply(n[0] + n[2], n[1] + n[3]));
                    points.Add(ctm.Apply(n[0], n[1] + n[3]));
                    break;
                case "f":
                case "F":
                case "f*":
                case "S":
                case "s":
                case "B":
                case "B*":
                case "b":
                case "b*":
                    paints.Add(new ReadPaint(operation.Operator, [.. points], fillAlpha, strokeAlpha));
                    points.Clear();
                    break;
                case "n":
                    points.Clear();
                    break;
                case "Tj":
                case "TJ":
                    texts.Add(new ReadShownText(fillAlpha));
                    break;
            }
        }

        return (paints, texts);
    }

    /// <summary>
    ///     An affine transform in the PDF convention: a point maps to <c>(a x + c y + e, b x + d y + f)</c>.
    /// </summary>
    /// <param name="A">The first element.</param>
    /// <param name="B">The second element.</param>
    /// <param name="C">The third element.</param>
    /// <param name="D">The fourth element.</param>
    /// <param name="E">The horizontal translation.</param>
    /// <param name="F">The vertical translation.</param>
    private readonly record struct Matrix(double A, double B, double C, double D, double E, double F)
    {
        /// <summary>
        ///     Gets the transform that changes nothing.
        /// </summary>
        public static Matrix Identity => new(1, 0, 0, 1, 0, 0);

        /// <summary>
        ///     Maps a point.
        /// </summary>
        /// <param name="x">The x of the point.</param>
        /// <param name="y">The y of the point.</param>
        /// <returns>The mapped point.</returns>
        public (double X, double Y) Apply(double x, double y) => (A * x + C * y + E, B * x + D * y + F);

        /// <summary>
        ///     Gets the transform that applies this transform first and then another one.
        /// </summary>
        /// <param name="next">The transform that is applied second.</param>
        /// <returns>The combined transform.</returns>
        public Matrix Then(Matrix next) => new(
            A * next.A + B * next.C,
            A * next.B + B * next.D,
            C * next.A + D * next.C,
            C * next.B + D * next.D,
            E * next.A + F * next.C + next.E,
            E * next.B + F * next.D + next.F);
    }
}
