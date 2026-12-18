namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     How a figure (an image or diagram on a line of its own) is placed: alignment, the largest height, the caption,
///     spacing, and the resolution that a picture is drawn at when it cannot be vector graphics.
/// </summary>
/// <param name="Align">Where a picture narrower than the content is placed (left, center, or right).</param>
/// <param name="MaxHeight">The tallest a picture may be; a percentage is of the height of the content area.</param>
/// <param name="CaptionPosition">Where the caption is placed.</param>
/// <param name="Number">Whether captions are numbered.</param>
/// <param name="Label">The label before the caption; <c>{n}</c> is replaced by the number.</param>
/// <param name="SpaceBefore">Space above the figure in points.</param>
/// <param name="SpaceAfter">Space below the figure in points.</param>
/// <param name="Dpi">The resolution in pixels per inch that a diagram or SVG picture is drawn at when it is drawn as pixels (a drawing as vector graphics has no resolution).</param>
/// <param name="MaxPixelWidth">The most pixels across that a picture drawn as pixels from a diagram or SVG is given.</param>
internal sealed record FigureStyle(
    TextAlignment Align,
    Length MaxHeight,
    CaptionPosition CaptionPosition,
    bool Number,
    string Label,
    double SpaceBefore,
    double SpaceAfter,
    double Dpi,
    int MaxPixelWidth)
{
    /// <summary>
    ///     The label of a figure caption when the theme gives none.
    /// </summary>
    public const string DefaultLabel = "Figure {n}: ";

    /// <summary>
    ///     Gets the style a theme has when it says nothing about figures.
    /// </summary>
    public static FigureStyle Default { get; } = new(
        TextAlignment.Center,
        new Length(80, LengthUnit.Percent),
        CaptionPosition.Below,
        true,
        DefaultLabel,
        8,
        12,
        300,
        3600);
}
