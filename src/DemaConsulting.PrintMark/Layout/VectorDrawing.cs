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
///     The shape of a <see cref="VectorGradient"/>.
/// </summary>
internal enum VectorGradientKind : byte
{
    /// <summary>The colors change along a line (an SVG <c>linearGradient</c>).</summary>
    Axial,

    /// <summary>The colors change from a start circle to an end circle (an SVG <c>radialGradient</c>).</summary>
    Radial
}

/// <summary>
///     One color stop of a <see cref="VectorGradient"/>.
/// </summary>
/// <param name="Offset">The position along the gradient, 0 through 1; the offsets of a gradient never decrease.</param>
/// <param name="Color">The color at the position.</param>
/// <param name="Opacity">The opacity at the position, 0 through 1 (the opacity of the stop color, the opacity of the stop, and the opacity of the filled shape together).</param>
internal sealed record VectorGradientStop(double Offset, Rgb Color, double Opacity);

/// <summary>
///     A gradient that fills a path: two points or two circles in a coordinate system of its own, the transform from that
///     system into the drawing, and the stops. The gradient continues with the color of its first and last stop beyond its
///     ends (the SVG spread method <c>pad</c>, the only one that is drawn).
/// </summary>
/// <param name="Kind">Whether the gradient is axial or radial.</param>
/// <param name="X1">The x coordinate where the first stop applies: the start point of an axial gradient, the center of the start circle (the focal point) of a radial one.</param>
/// <param name="Y1">The y coordinate where the first stop applies.</param>
/// <param name="R1">The radius of the start circle; 0 for an axial gradient.</param>
/// <param name="X2">The x coordinate where the last stop applies: the end point of an axial gradient, the center of the end circle of a radial one.</param>
/// <param name="Y2">The y coordinate where the last stop applies.</param>
/// <param name="R2">The radius of the end circle, more than 0; 0 for an axial gradient.</param>
/// <param name="A">The first element of the transform from the system of the gradient into the drawing.</param>
/// <param name="B">The second element of the transform.</param>
/// <param name="C">The third element of the transform.</param>
/// <param name="D">The fourth element of the transform.</param>
/// <param name="E">The fifth element of the transform.</param>
/// <param name="F">The sixth element of the transform.</param>
/// <param name="Stops">At least two stops, with offsets that never decrease.</param>
internal sealed record VectorGradient(
    VectorGradientKind Kind,
    double X1,
    double Y1,
    double R1,
    double X2,
    double Y2,
    double R2,
    double A,
    double B,
    double C,
    double D,
    double E,
    double F,
    IReadOnlyList<VectorGradientStop> Stops);

/// <summary>
///     One thing a <see cref="VectorDrawing"/> draws, in drawing order: a <see cref="VectorPath"/>, a <see cref="VectorText"/>,
///     a <see cref="VectorImage"/>, or the start or end of a clip (<see cref="VectorClipStart"/> and <see cref="VectorClipEnd"/>).
/// </summary>
internal interface IVectorOp
{
}

/// <summary>
///     A transform that a stroke is drawn under: the six numbers of an SVG <c>matrix(a b c d e f)</c> from the coordinates of a
///     path into the drawing.
/// </summary>
/// <param name="A">The first element of the transform.</param>
/// <param name="B">The second element of the transform.</param>
/// <param name="C">The third element of the transform.</param>
/// <param name="D">The fourth element of the transform.</param>
/// <param name="E">The fifth element of the transform (the x translation).</param>
/// <param name="F">The sixth element of the transform (the y translation).</param>
internal sealed record VectorTransform(double A, double B, double C, double D, double E, double F);

/// <summary>
///     A filled and/or stroked path, in the coordinates of the drawing (y grows downward), with every transform of the
///     source already applied, except for a stroke under a transform that scales unevenly or skews (see
///     <paramref name="Transform"/>).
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
/// <param name="FillGradient">A gradient that fills the path instead of a color, or <see langword="null"/>; when it is set <paramref name="Fill"/> is <see langword="null"/>, and the gradient carries its own opacity in its stops.</param>
/// <param name="Transform">
///     The transform that the path is drawn under, or <see langword="null"/> (the usual case) when the coordinates are already in the
///     drawing. It is set only for a path that has a stroke and no fill, under a transform that scales the two axes unevenly or
///     skews (a stroke is as wide as the transform makes it in each direction, which is how SVG renderers draw it): the
///     <paramref name="Verbs"/> and <paramref name="Coordinates"/> then stay in the coordinates of the element, and so do the
///     <paramref name="StrokeWidth"/>, the <paramref name="Dash"/>, and the <paramref name="DashPhase"/>; the painter draws the
///     whole path under the transform, so that the stroke is distorted with it.
/// </param>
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
    double DashPhase,
    VectorGradient? FillGradient = null,
    VectorTransform? Transform = null) : IVectorOp;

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
/// <param name="CharSpacing">The space added after every character (the <c>letter-spacing</c> of SVG) in the units of the text, which the matrix scales with it; 0 for none, negative to draw the characters closer.</param>
/// <param name="WordSpacing">The space added after every space character (the <c>word-spacing</c> of SVG) in the units of the text; 0 for none.</param>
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
    double Alpha,
    double CharSpacing = 0,
    double WordSpacing = 0) : IVectorOp;

/// <summary>
///     Starts a clip: everything drawn until the matching <see cref="VectorClipEnd"/> is limited to the inside of a path (the
///     clip of a marker: its box, turned and scaled with the marker). Clips nest like brackets.
/// </summary>
/// <param name="Verbs">The segments of the clip path in order.</param>
/// <param name="Coordinates">The coordinate pairs of the segments, as in <see cref="VectorPath.Coordinates"/>, in the coordinates of the drawing.</param>
/// <param name="EvenOdd">Whether the inside of the clip path follows the even-odd rule (otherwise non-zero winding), the <c>clip-rule</c> of the SVG.</param>
internal sealed record VectorClipStart(IReadOnlyList<PathVerb> Verbs, IReadOnlyList<double> Coordinates, bool EvenOdd = false) : IVectorOp;

/// <summary>
///     Ends the innermost clip that <see cref="VectorClipStart"/> began.
/// </summary>
internal sealed record VectorClipEnd : IVectorOp;

/// <summary>
///     A picture that the SVG embeds (a PNG or a JPEG file in a data address), placed by a transform.
/// </summary>
/// <param name="Image">The image, ready for the PDF file (the decoded and checked form that the figures use).</param>
/// <param name="A">The first element of the transform from the unit square of the image (the top-left corner is (0, 0), the bottom-right corner is (1, 1), y grows downward) into the drawing.</param>
/// <param name="B">The second element of the transform.</param>
/// <param name="C">The third element of the transform.</param>
/// <param name="D">The fourth element of the transform.</param>
/// <param name="E">The fifth element of the transform.</param>
/// <param name="F">The sixth element of the transform.</param>
/// <param name="Opacity">The opacity of the image, 0 through 1.</param>
internal sealed record VectorImage(DemaConsulting.PdfKit.PdfImage Image, double A, double B, double C, double D, double E, double F, double Opacity) : IVectorOp;

/// <summary>
///     A picture as drawing operations: paths, text, embedded images, and clips, with no CanvasNet types, so that layout can
///     hold it and the renderer can replay it.
/// </summary>
/// <remarks>
///     The coordinates are in the units of the natural size of the picture (pixels of 1/96 inch; y grows downward), and the
///     picture is white where nothing is drawn, like the pixels it replaces, unless it is transparent (an equation stands in
///     text on whatever color the text has). The renderer scales the whole drawing to the size the picture is placed at.
/// </remarks>
/// <param name="Width">The natural width in drawing units, more than 0.</param>
/// <param name="Height">The natural height in drawing units, more than 0.</param>
/// <param name="Ops">The operations in drawing order.</param>
/// <param name="Transparent">Whether nothing is drawn where the picture draws nothing, instead of an opaque white background.</param>
internal sealed record VectorDrawing(double Width, double Height, IReadOnlyList<IVectorOp> Ops, bool Transparent = false);
