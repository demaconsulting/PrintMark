using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     What a path segment of a <see cref="VectorPath"/> does.
/// </summary>
internal enum PathVerb : byte
{
    /// <summary>Starts a subpath at a point (one coordinate pair).</summary>
    MoveTo,

    /// <summary>Draws a straight line to a point (one coordinate pair).</summary>
    LineTo,

    /// <summary>Draws a cubic Bézier curve through two control points to a point (three coordinate pairs).</summary>
    CurveTo,

    /// <summary>Closes the subpath with a straight line to its start (no coordinates).</summary>
    Close
}

/// <summary>
///     How the end of an open stroked line looks.
/// </summary>
internal enum VectorCap : byte
{
    /// <summary>The line ends at the end point.</summary>
    Butt,

    /// <summary>The line ends with a half circle.</summary>
    Round,

    /// <summary>The line ends with a square that reaches half a line width past the end point.</summary>
    Square
}

/// <summary>
///     How two stroked segments are joined.
/// </summary>
internal enum VectorJoin : byte
{
    /// <summary>The outer edges are extended to a point (up to the miter limit).</summary>
    Miter,

    /// <summary>The corner is rounded.</summary>
    Round,

    /// <summary>The corner is cut off.</summary>
    Bevel
}

/// <summary>
///     One thing a <see cref="VectorDrawing"/> draws, in drawing order: a <see cref="VectorPath"/>, a <see cref="VectorText"/>,
///     or the start or end of a clip (<see cref="VectorClipStart"/> and <see cref="VectorClipEnd"/>).
/// </summary>
internal interface IVectorOp
{
}

/// <summary>
///     A filled and/or stroked path, in the coordinates of the drawing (y grows downward), with every transform of the
///     source already applied.
/// </summary>
/// <param name="Verbs">The segments of the path in order.</param>
/// <param name="Coordinates">The coordinate pairs of the segments in order (x then y): two numbers for a move or a line, six for a curve, none for a close.</param>
/// <param name="Fill">The fill color, or <see langword="null"/> for no fill.</param>
/// <param name="FillAlpha">The opacity of the fill, 0 through 1.</param>
/// <param name="EvenOdd">Whether the fill uses the even-odd rule (otherwise non-zero winding).</param>
/// <param name="Stroke">The stroke color, or <see langword="null"/> for no stroke.</param>
/// <param name="StrokeAlpha">The opacity of the stroke, 0 through 1.</param>
/// <param name="StrokeWidth">The width of the stroke in drawing units; more than 0 when there is a stroke.</param>
/// <param name="Cap">The line cap of the stroke.</param>
/// <param name="Join">The line join of the stroke.</param>
/// <param name="MiterLimit">The miter limit of the stroke, at least 1.</param>
/// <param name="Dash">The dash pattern of the stroke (lengths of dashes and gaps alternating), or an empty list for a solid line.</param>
/// <param name="DashPhase">The distance into the dash pattern where the stroke starts.</param>
internal sealed record VectorPath(
    IReadOnlyList<PathVerb> Verbs,
    IReadOnlyList<double> Coordinates,
    Rgb? Fill,
    double FillAlpha,
    bool EvenOdd,
    Rgb? Stroke,
    double StrokeAlpha,
    double StrokeWidth,
    VectorCap Cap,
    VectorJoin Join,
    double MiterLimit,
    IReadOnlyList<double> Dash,
    double DashPhase) : IVectorOp;

/// <summary>
///     One run of text that is drawn with a bundled face: real text, not outlines.
/// </summary>
/// <param name="Text">The text; every character can be shown by <paramref name="Face"/>.</param>
/// <param name="Face">The face to draw with.</param>
/// <param name="Size">The font size in drawing units.</param>
/// <param name="A">The first element of the matrix that places the text: it maps the text (origin at the start of the baseline, y growing downward) to the drawing.</param>
/// <param name="B">The second element of the matrix.</param>
/// <param name="C">The third element of the matrix.</param>
/// <param name="D">The fourth element of the matrix.</param>
/// <param name="E">The fifth element of the matrix: the x position of the start of the baseline in the drawing.</param>
/// <param name="F">The sixth element of the matrix: the y position of the start of the baseline in the drawing.</param>
/// <param name="Color">The color of the text.</param>
/// <param name="Alpha">The opacity of the text, 0 through 1.</param>
internal sealed record VectorText(
    string Text,
    FontFace Face,
    double Size,
    double A,
    double B,
    double C,
    double D,
    double E,
    double F,
    Rgb Color,
    double Alpha) : IVectorOp;

/// <summary>
///     Starts a clip: everything drawn until the matching <see cref="VectorClipEnd"/> is limited to the inside of a path (the
///     clip of a marker: its box, turned and scaled with the marker). Clips nest like brackets.
/// </summary>
/// <param name="Verbs">The segments of the clip path in order.</param>
/// <param name="Coordinates">The coordinate pairs of the segments, as in <see cref="VectorPath.Coordinates"/>, in the coordinates of the drawing.</param>
internal sealed record VectorClipStart(IReadOnlyList<PathVerb> Verbs, IReadOnlyList<double> Coordinates) : IVectorOp;

/// <summary>
///     Ends the innermost clip that <see cref="VectorClipStart"/> began.
/// </summary>
internal sealed record VectorClipEnd : IVectorOp;

/// <summary>
///     A picture as drawing operations: paths, text, and clips, with no PDF and no CanvasNet types, so that layout can hold it
///     and the renderer can replay it.
/// </summary>
/// <remarks>
///     The coordinates are in the units of the natural size of the picture (pixels of 1/96 inch; y grows downward), and the
///     picture is white where nothing is drawn, like the pixels it replaces. The renderer scales the whole drawing to the
///     size the picture is placed at.
/// </remarks>
/// <param name="Width">The natural width in drawing units, more than 0.</param>
/// <param name="Height">The natural height in drawing units, more than 0.</param>
/// <param name="Ops">The operations in drawing order.</param>
internal sealed record VectorDrawing(double Width, double Height, IReadOnlyList<IVectorOp> Ops);
