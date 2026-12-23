using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Marker for everything that can be placed inside a <see cref="FlowRow"/>, positioned relative to the left edge of the content area and
///     the top edge of the row.
/// </summary>
internal interface IRowItem;

/// <summary>
///     One line of text inside a row.
/// </summary>
/// <param name="X">Distance of the line origin from the left edge of the content area, after alignment.</param>
/// <param name="Top">Distance of the top of the line box from the top of the row.</param>
/// <param name="Height">Height of the line box.</param>
/// <param name="Baseline">Distance of the baseline from <paramref name="Top"/>.</param>
/// <param name="Line">The line to draw.</param>
/// <param name="Node">The structure element the line belongs to.</param>
internal sealed record RowText(double X, double Top, double Height, double Baseline, TextLine Line, StructureNode Node) : IRowItem
{
    /// <summary>
    ///     Gets a value indicating whether the text is decoration (a line number) that is drawn but not part of the structure.
    /// </summary>
    public bool Decoration { get; init; }
}

/// <summary>
///     A filled rectangle spanning the full height of its row (a code panel or a quotation bar).
/// </summary>
/// <param name="X">Distance of the left edge from the left edge of the content area.</param>
/// <param name="Width">Width of the rectangle.</param>
/// <param name="Color">Fill color.</param>
/// <param name="JoinsPrevious">
///     Whether the rectangle continues the one of the row above, so that it also covers the space between the two rows
///     (unless a page break separates them).
/// </param>
internal sealed record RowFill(double X, double Width, Rgb Color, bool JoinsPrevious) : IRowItem;

/// <summary>
///     A horizontal rule filling its row.
/// </summary>
/// <param name="X">Distance of the left edge from the left edge of the content area.</param>
/// <param name="Width">Width of the rule.</param>
/// <param name="Color">Color of the rule.</param>
internal sealed record RowRule(double X, double Width, Rgb Color) : IRowItem;

/// <summary>
///     A filled rectangle at a position inside its row (a thin line of a table border).
/// </summary>
/// <param name="X">Distance of the left edge from the left edge of the content area.</param>
/// <param name="Top">Distance of the top edge from the top of the row.</param>
/// <param name="Width">Width of the rectangle.</param>
/// <param name="Height">Height of the rectangle.</param>
/// <param name="Color">Fill color.</param>
internal sealed record RowBox(double X, double Top, double Width, double Height, Rgb Color) : IRowItem;

/// <summary>
///     A vertical hairline of a table of contents connector: it starts at the top of its row (and so also covers the
///     space between the two rows unless a page break separates them) and ends inside the row.
/// </summary>
/// <param name="X">Distance of the left edge from the left edge of the content area.</param>
/// <param name="Width">Thickness of the hairline.</param>
/// <param name="Bottom">Distance of the lower end from the top of the row.</param>
/// <param name="Color">Fill color.</param>
/// <param name="JoinsPrevious">Whether the hairline also covers the space above the row, up to the row above it.</param>
internal sealed record RowStem(double X, double Width, double Bottom, Rgb Color, bool JoinsPrevious) : IRowItem;

/// <summary>
///     A picture at a position inside its row (the image of a figure).
/// </summary>
/// <param name="X">Distance of the left edge from the left edge of the content area.</param>
/// <param name="Top">Distance of the top edge from the top of the row.</param>
/// <param name="Width">Width the picture is drawn at.</param>
/// <param name="Height">Height the picture is drawn at.</param>
/// <param name="Image">The image, or <see langword="null"/> for a picture that is a <paramref name="Drawing"/>.</param>
/// <param name="Node">The figure element, or <see langword="null"/> for a decorative picture (an artifact).</param>
/// <param name="Drawing">The picture as paths and text, or <see langword="null"/> for a picture that is an <paramref name="Image"/>; exactly one of the two is set.</param>
/// <param name="Inline">Whether the picture stands in a line of text: it is then drawn in the reading order of the text around it, not before it.</param>
internal sealed record RowImage(double X, double Top, double Width, double Height, DemaConsulting.PdfKit.PdfImage? Image, StructureNode? Node, VectorDrawing? Drawing = null, bool Inline = false) : IRowItem;

/// <summary>
///     An empty table cell, which draws nothing but belongs to the structure.
/// </summary>
/// <param name="X">Distance of the left edge of the cell from the left edge of the content area.</param>
/// <param name="Width">Width of the cell.</param>
/// <param name="Node">The cell element.</param>
internal sealed record RowCellAnchor(double X, double Width, StructureNode Node) : IRowItem;

/// <summary>
///     An empty PDF signature field at a position inside its row (the field a person signs with in a PDF reader).
/// </summary>
/// <param name="X">Distance of the left edge from the left edge of the content area.</param>
/// <param name="Top">Distance of the top edge from the top of the row.</param>
/// <param name="Width">Width of the field.</param>
/// <param name="Height">Height of the field.</param>
/// <param name="Name">The name of the field, unique in the document.</param>
/// <param name="Node">The table cell the field belongs to in the structure.</param>
internal sealed record RowSignatureField(double X, double Top, double Width, double Height, string Name, StructureNode Node) : IRowItem;

/// <summary>
///     What all rows of one table share: the header that a page repeats when it continues the table.
/// </summary>
internal sealed class TableFlow
{
    /// <summary>
    ///     Gets or sets the artifact copies of the header rows; empty when the table has no header or does not repeat it.
    /// </summary>
    public IReadOnlyList<FlowRow> RepeatHeader { get; set; } = [];
}

/// <summary>
///     The cells of one table row in reading order, so that the paginator can draw the text of a row cell by cell.
/// </summary>
/// <param name="Cells">The cell elements of the row, left to right.</param>
internal sealed record TableRowGroup(IReadOnlyList<StructureNode> Cells);

/// <summary>
///     The smallest piece of vertical flow: one line of a block, with the space above it and the rules for where a page
///     may break around it.
/// </summary>
/// <remarks>
///     <para>
///         Rows are what the block layouter hands to the paginator: the layouter knows what a block looks like but not
///         where the pages end, and the paginator knows where pages end but not what a block is. A row says how much
///         space it needs and where it may be separated from its neighbors, nothing more.
///     </para>
///     <para>
///         A row is immutable. The paginator may drop <see cref="GapBefore"/> (at the top of a page) but never
///         changes anything else.
///     </para>
/// </remarks>
/// <param name="GapBefore">
///     Space between the previous row and this one in points, already combined from the spacing of both blocks; ignored
///     at the top of a page.
/// </param>
/// <param name="Height">Height of the row in points.</param>
/// <param name="Items">What the row draws, in drawing order.</param>
/// <param name="KeepWithNext">Whether a page may not break between this row and the next one.</param>
/// <param name="GroupLine">The zero-based index of this row within its group of lines (for example one paragraph).</param>
/// <param name="GroupLineCount">
///     The number of rows of the group; 1 for a row that is a block of its own. Widow and orphan control applies to
///     groups of more than one row.
/// </param>
internal sealed record FlowRow(
    double GapBefore,
    double Height,
    IReadOnlyList<IRowItem> Items,
    bool KeepWithNext,
    int GroupLine,
    int GroupLineCount)
{
    /// <summary>
    ///     Gets the heading that starts at this row, or <see langword="null"/> for any other row.
    /// </summary>
    public HeadingMark? Mark { get; init; }

    /// <summary>
    ///     Gets the destination that starts at this row (a heading, or the caption of a table or figure), or
    ///     <see langword="null"/> for any other row.
    /// </summary>
    public NavMark? Nav { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the row always starts a new page (a heading whose style says <c>start: next</c>).
    /// </summary>
    public bool StartsPage { get; init; }

    /// <summary>
    ///     Gets the side that the page of this row must be on (<c>start: recto</c> or <c>verso</c> of the heading style), or
    ///     <see langword="null"/> for no requirement.
    /// </summary>
    public Theming.PageSide? StartSide { get; init; }

    /// <summary>
    ///     Gets what the rows of the table share when this row belongs to a table; <see langword="null"/> otherwise.
    /// </summary>
    public TableFlow? Table { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the row belongs to the header of a table.
    /// </summary>
    public bool IsTableHeader { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the row is a repeated header: decoration that is drawn but not part of the structure.
    /// </summary>
    public bool Artifact { get; init; }

    /// <summary>
    ///     Gets the cells of the table row this row is a slice of, or <see langword="null"/> for a row that is not part of a table row.
    /// </summary>
    public TableRowGroup? RowGroup { get; init; }

    /// <summary>
    ///     Gets the space in points that is kept above the row when it is the first row of a page (<c>keep-space-at-top</c>);
    ///     0 by default, which drops the space of <see cref="GapBefore"/> there.
    /// </summary>
    public double TopSpace { get; init; }
}

/// <summary>
///     A heading as the page furniture sees it: what <c>{section}</c> and <c>{section-number}</c> show.
/// </summary>
/// <param name="Level">The level of the heading as written.</param>
/// <param name="Text">The text of the heading without its number.</param>
/// <param name="Number">The section number printed with the heading, or <see langword="null"/> when headings are not numbered.</param>
internal sealed record HeadingMark(int Level, string Text, string? Number);

/// <summary>
///     What a navigation destination is for.
/// </summary>
internal enum NavKind
{
    /// <summary>A heading.</summary>
    Heading,

    /// <summary>The caption of a table.</summary>
    Table,

    /// <summary>The caption of a figure.</summary>
    Figure
}

/// <summary>
///     A destination that a link, a bookmark, or an entry of a table of contents can go to.
/// </summary>
/// <param name="Kind">What the destination is.</param>
/// <param name="Dest">The name of the destination, unique in the document.</param>
/// <param name="Label">The section number of a heading or the label of a caption (<c>Table 3</c>); empty when there is none.</param>
/// <param name="Text">The text of the heading or caption.</param>
/// <param name="Depth">The depth of a heading in the outline, 1 for a top-level heading; 0 for a caption.</param>
/// <param name="Listed">Whether a table of contents lists the heading; <see langword="false"/> for a heading written with <c>{.unlisted}</c>.</param>
internal sealed record NavMark(NavKind Kind, string Dest, string Label, string Text, int Depth, bool Listed = true);
