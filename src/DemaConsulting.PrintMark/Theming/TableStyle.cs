namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     Which lines a table draws.
/// </summary>
internal enum TableBorders
{
    /// <summary>The outer top and bottom lines, a line between rows, and the header rule; no vertical lines.</summary>
    Horizontal,

    /// <summary>Every cell is boxed: all horizontal and vertical lines.</summary>
    Grid,

    /// <summary>Only a frame around the whole table (and the header rule).</summary>
    Box,

    /// <summary>No lines at all.</summary>
    None,

    /// <summary>A frame around the whole table, the lines between columns, and the header rule; no lines between body rows.</summary>
    Vertical
}

/// <summary>
///     Which body rows of a table take the stripe fill.
/// </summary>
internal enum StripeStart
{
    /// <summary>The second, fourth, ... body row (the first body row stays plain).</summary>
    Even,

    /// <summary>The first, third, ... body row.</summary>
    Odd
}

/// <summary>
///     Where the caption of a table or figure is placed relative to it.
/// </summary>
internal enum CaptionPosition
{
    /// <summary>The caption is above the table or figure.</summary>
    Above,

    /// <summary>The caption is below the table or figure.</summary>
    Below
}

/// <summary>
///     How a table looks: cell text, header, stripes, lines, padding, size, and caption.
/// </summary>
/// <param name="Text">The text style of the cells.</param>
/// <param name="HeaderFill">The fill of the header cells, or <see langword="null"/> for none.</param>
/// <param name="HeaderColor">The text color of the header cells.</param>
/// <param name="HeaderBold">Whether the header text is bold.</param>
/// <param name="HeaderSize">The font size of the header text, or <see langword="null"/> for the size of the cells.</param>
/// <param name="StripeFill">The fill of every second body row, or <see langword="null"/> for none.</param>
/// <param name="BorderColor">The color of the lines between cells.</param>
/// <param name="BorderWidth">The width of the lines between cells in points.</param>
/// <param name="OuterBorderWidth">The width of the outer lines of the table in points.</param>
/// <param name="HeaderRuleWidth">The width of the line under the header in points.</param>
/// <param name="HeaderRuleColor">The color of the line under the header.</param>
/// <param name="Borders">Which lines are drawn.</param>
/// <param name="PaddingVertical">Space above and below the text of a cell in points.</param>
/// <param name="PaddingHorizontal">Space left and right of the text of a cell in points.</param>
/// <param name="FullWidth">Whether the table always fills the width (otherwise it is as wide as its content needs, at most the full width).</param>
/// <param name="SpaceBefore">Space above the table in points.</param>
/// <param name="SpaceAfter">Space below the table in points.</param>
/// <param name="RepeatHeader">Whether the header is repeated on every page that continues the table.</param>
/// <param name="CaptionPosition">Where the caption is placed.</param>
/// <param name="Number">Whether captions are numbered.</param>
/// <param name="Label">The label before the caption; <c>{n}</c> is replaced by the number.</param>
internal sealed record TableStyle(
    TextStyle Text,
    Rgb? HeaderFill,
    Rgb HeaderColor,
    bool HeaderBold,
    double? HeaderSize,
    Rgb? StripeFill,
    Rgb BorderColor,
    double BorderWidth,
    double OuterBorderWidth,
    double HeaderRuleWidth,
    Rgb HeaderRuleColor,
    TableBorders Borders,
    double PaddingVertical,
    double PaddingHorizontal,
    bool FullWidth,
    double SpaceBefore,
    double SpaceAfter,
    bool RepeatHeader,
    CaptionPosition CaptionPosition,
    bool Number,
    string Label)
{
    /// <summary>
    ///     The label of a table caption when the theme gives none.
    /// </summary>
    public const string DefaultLabel = "Table {n}: ";

    /// <summary>
    ///     Gets the color of the frame of the table (top, bottom, left, and right) when it differs from the lines between cells;
    ///     <see langword="null"/> uses <c>BorderColor</c>.
    /// </summary>
    public Rgb? OuterBorderColor { get; init; }

    /// <summary>
    ///     Gets where the text of every cell sits in the height of its row.
    /// </summary>
    public ContentValign CellValign { get; init; } = ContentValign.Top;

    /// <summary>
    ///     Gets which body rows take the stripe fill.
    /// </summary>
    public StripeStart StripeStart { get; init; } = StripeStart.Even;

    /// <summary>
    ///     Gets the padding of each side when the four sides differ; <see langword="null"/> means the symmetric
    ///     <c>PaddingVertical</c> and <c>PaddingHorizontal</c>.
    /// </summary>
    public Insets? CellPadding { get; init; }

    /// <summary>
    ///     Gets whether a long unbroken word in a cell (a test name, an identifier, a path) may break at its natural points
    ///     (after <c>_ . / \ - :</c> and at camelCase boundaries) when it is wider than its column; on by default.
    /// </summary>
    public bool BreakTokens { get; init; } = true;

    /// <summary>
    ///     Gets the part of the content width that the table takes (greater than 0, less than 1); <see langword="null"/> uses the whole width.
    /// </summary>
    public double? WidthFraction { get; init; }

    /// <summary>
    ///     Gets the alignment of the text of every header cell, including the cells of a column that the Markdown aligns;
    ///     <see langword="null"/> lets a header cell follow the alignment of the cells of its column
    ///     (see <see cref="Align"/>).
    /// </summary>
    public TextAlignment? HeaderAlign { get; init; }

    /// <summary>
    ///     Gets the alignment of the cells of a column that states none itself (no Markdown alignment marker and no
    ///     <c>align</c> of a generated column); <see langword="null"/> means left.
    /// </summary>
    public TextAlignment? Align { get; init; }

    /// <summary>
    ///     Gets the color of the frame of the table.
    /// </summary>
    public Rgb OuterColor => OuterBorderColor ?? BorderColor;

    /// <summary>
    ///     Gets the space above the text of a cell in points.
    /// </summary>
    public double PadTop => CellPadding?.Top ?? PaddingVertical;

    /// <summary>
    ///     Gets the space right of the text of a cell in points.
    /// </summary>
    public double PadRight => CellPadding?.Right ?? PaddingHorizontal;

    /// <summary>
    ///     Gets the space below the text of a cell in points.
    /// </summary>
    public double PadBottom => CellPadding?.Bottom ?? PaddingVertical;

    /// <summary>
    ///     Gets the space left of the text of a cell in points.
    /// </summary>
    public double PadLeft => CellPadding?.Left ?? PaddingHorizontal;

    /// <summary>
    ///     Creates the default table style for a body text style: cells in the family and color of the body text.
    /// </summary>
    /// <param name="body">The body text style the cells follow.</param>
    /// <returns>The default style.</returns>
    public static TableStyle For(TextStyle body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var ink = body.Color;
        return new TableStyle(
            new TextStyle(body.Family, 9.5, FontWeight.Regular, false, ink, 1.3, body.Transform, body.LetterSpacing, body.SmallCaps, body.SmallCapsSize),
            Rgb.FromHex("#E8ECF1"),
            ink,
            true,
            null,
            Rgb.FromHex("#F6F7F9"),
            Rgb.FromHex("#C9CED6"),
            0.5,
            0.75,
            1.0,
            Rgb.FromHex("#1F2328"),
            TableBorders.Horizontal,
            3,
            5,
            true,
            8,
            12,
            true,
            CaptionPosition.Above,
            true,
            DefaultLabel);
    }
}

/// <summary>
///     How the caption of a table or figure looks.
/// </summary>
/// <param name="Block">The text style, spacing, and alignment of the caption block.</param>
/// <param name="LabelBold">Whether the label and number ("Table 1: ") are set in bold.</param>
/// <param name="AlignGiven">Whether the theme states the alignment (otherwise a figure caption is centered and a table caption left aligned).</param>
internal sealed record CaptionStyle(BlockStyle Block, bool LabelBold, bool AlignGiven = false)
{
    /// <summary>
    ///     Creates the default caption style for a body text style.
    /// </summary>
    /// <param name="body">The body text style the caption follows.</param>
    /// <returns>The default style.</returns>
    public static CaptionStyle For(TextStyle body)
    {
        ArgumentNullException.ThrowIfNull(body);

        return new CaptionStyle(
            new BlockStyle(new TextStyle(body.Family, 9.5, FontWeight.Regular, false, Rgb.FromHex("#3F4752"), 1.3, body.Transform, body.LetterSpacing, body.SmallCaps, body.SmallCapsSize), 4, 6, TextAlignment.Left),
            true);
    }
}
