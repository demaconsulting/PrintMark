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
/// <param name="Link">The link that the picture is the text of (an equation inside link text), or <see langword="null"/>; the clickable area of the link then covers the picture too.</param>
internal sealed record RowImage(double X, double Top, double Width, double Height, DemaConsulting.PdfKit.PdfImage? Image, StructureNode? Node, VectorDrawing? Drawing = null, bool Inline = false, StructureNode? Link = null) : IRowItem;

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

    /// <summary>
    ///     Gets the names of the destinations that start at this row without being listed in the contents (the first row of a
    ///     footnote), or <see langword="null"/> for none.
    /// </summary>
    public IReadOnlyList<string>? Anchors { get; init; }
}

/// <summary>
///     A footnote as the layout hands it to the paginator: the rows of the note laid out once at the full width of the
///     content, and the names of its two destinations.
/// </summary>
/// <remarks>
///     <para>
///         A note is derived data of the rows that hold its reference: the layout puts the note on the style of the
///         reference (<see cref="RunStyle.Note"/>), the paginator reserves the room of the notes of a page while it fills
///         the page, and the placer draws them at the bottom. The first row of the note takes no space above it and the
///         rows after it keep theirs, so a note is as tall as <see cref="Height"/> says wherever it stands.
///     </para>
///     <para>
///         The object is compared by reference (one object for each reference in the text) and is not changed after
///         layout, so it is safe to share.
///     </para>
/// </remarks>
internal sealed class FootnoteBody
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FootnoteBody"/> class.
    /// </summary>
    /// <param name="number">The number of the note.</param>
    /// <param name="destination">The name of the destination at the first row of the note, which the reference goes to.</param>
    /// <param name="referenceDestination">The name of the destination at the reference, which the label of the note goes back to.</param>
    /// <param name="rows">The rows of the note; at least one.</param>
    /// <exception cref="ArgumentNullException">Thrown when a name or the rows are null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="rows"/> is empty.</exception>
    public FootnoteBody(int number, string destination, string referenceDestination, IReadOnlyList<FlowRow> rows)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(referenceDestination);
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            throw new ArgumentException("A footnote has at least one row.", nameof(rows));
        }

        Number = number;
        Destination = destination;
        ReferenceDestination = referenceDestination;
        Rows = rows;
    }

    /// <summary>
    ///     Gets the number of the note.
    /// </summary>
    public int Number { get; }

    /// <summary>
    ///     Gets the name of the destination at the first row of the note.
    /// </summary>
    public string Destination { get; }

    /// <summary>
    ///     Gets the name of the destination at the reference in the text.
    /// </summary>
    public string ReferenceDestination { get; }

    /// <summary>
    ///     Gets the rows of the note.
    /// </summary>
    public IReadOnlyList<FlowRow> Rows { get; }

    /// <summary>
    ///     Gets the height of the whole note in points.
    /// </summary>
    public double Height => HeightOf(Rows, 0, Rows.Count);

    /// <summary>
    ///     Computes the height of a stretch of rows of a note: the first row takes no space above it, the others keep theirs.
    /// </summary>
    /// <param name="rows">The rows of the note.</param>
    /// <param name="start">The index of the first row of the stretch.</param>
    /// <param name="end">The index after the last row of the stretch.</param>
    /// <returns>The height in points; 0 for an empty stretch.</returns>
    public static double HeightOf(IReadOnlyList<FlowRow> rows, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var height = 0.0;
        for (var i = start; i < end; i++)
        {
            height += rows[i].Height + (i > start ? rows[i].GapBefore : 0);
        }

        return height;
    }

    /// <summary>
    ///     Finds the notes whose references stand in a row, in reading order, each once.
    /// </summary>
    /// <param name="row">The row. Must not be null.</param>
    /// <returns>The notes; none for a repeated table header (a copy that is only decoration) and for a row without references.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="row"/> is null.</exception>
    public static IReadOnlyList<FootnoteBody> Of(FlowRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (row.Artifact)
        {
            return [];
        }

        List<FootnoteBody>? notes = null;
        foreach (var text in row.Items.OfType<RowText>())
        {
            foreach (var segment in text.Line.Segments)
            {
                if (segment.Style.Note is { } note && (notes is null || !notes.Contains(note)))
                {
                    (notes ??= []).Add(note);
                }
            }
        }

        return notes ?? [];
    }
}

/// <summary>
///     A heading as the page furniture sees it: what <c>{section}</c> and <c>{section-number}</c> show.
/// </summary>
/// <param name="Level">The level of the heading as written.</param>
/// <param name="Text">The text of the heading without its number.</param>
/// <param name="Number">The section number printed with the heading, with the suffix of its level, or <see langword="null"/> when headings are not numbered.</param>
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
/// <param name="IsAppendix">Whether the heading is an appendix or part of one, so that its number is a letter.</param>
/// <param name="Listed">Whether a table of contents lists the heading; <see langword="false"/> for a heading written with <c>{.unlisted}</c>.</param>
internal sealed record NavMark(NavKind Kind, string Dest, string Label, string Text, int Depth, bool IsAppendix = false, bool Listed = true)
{
    /// <summary>
    ///     Gets the inline content of the heading or caption when it holds TeX math, so that a table of contents or a list of
    ///     figures or tables, which lays its entries out as lines of text, draws the math; <see langword="null"/> for a title
    ///     without math, which is <see cref="Text"/>. The outline (the bookmarks) never draws: it shows <see cref="Text"/>.
    /// </summary>
    public IReadOnlyList<IInline>? Content { get; init; }

    /// <summary>
    ///     Gets the block that the title is from (the heading, the table, or the figure), which names the place in the diagnostics of
    ///     <see cref="Content"/>; <see langword="null"/> when there is no content.
    /// </summary>
    public Block? Origin { get; init; }
}
