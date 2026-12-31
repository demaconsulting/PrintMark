using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     A rectangle on a page in points, measured from the top-left corner of the page with the vertical axis pointing
///     down (the way text flows), not the PDF convention of a bottom-left origin.
/// </summary>
/// <remarks>
///     Layout works top-down, so this orientation keeps every computation free of sign flips; the renderer converts
///     once, when it draws. The struct is immutable and safe to share between threads.
/// </remarks>
/// <param name="X">Distance of the left edge from the left edge of the page.</param>
/// <param name="Y">Distance of the top edge from the top edge of the page.</param>
/// <param name="Width">Width of the rectangle; never negative.</param>
/// <param name="Height">Height of the rectangle; never negative.</param>
internal readonly record struct Area(double X, double Y, double Width, double Height)
{
    /// <summary>
    ///     Gets the distance of the right edge from the left edge of the page.
    /// </summary>
    public double Right => X + Width;

    /// <summary>
    ///     Gets the distance of the bottom edge from the top edge of the page.
    /// </summary>
    public double Bottom => Y + Height;
}

/// <summary>
///     The role that a piece of content plays in the structure of the document, which the renderer turns into the
///     matching tag of a tagged PDF file.
/// </summary>
internal enum StructureKind
{
    /// <summary>A heading; the node carries the level as written in the source.</summary>
    Heading,

    /// <summary>A paragraph of running text.</summary>
    Paragraph,

    /// <summary>A list.</summary>
    List,

    /// <summary>One item of a list.</summary>
    ListItem,

    /// <summary>The marker (bullet or number) of a list item.</summary>
    Label,

    /// <summary>The content of a list item.</summary>
    ListBody,

    /// <summary>A quotation.</summary>
    BlockQuote,

    /// <summary>A block of code.</summary>
    CodeBlock,

    /// <summary>A box that sets a note or warning apart from the text.</summary>
    Division,

    /// <summary>A hyperlink; the node carries the target address.</summary>
    Link,

    /// <summary>A table.</summary>
    Table,

    /// <summary>The header rows of a table.</summary>
    TableHead,

    /// <summary>The body rows of a table.</summary>
    TableBody,

    /// <summary>One row of a table.</summary>
    TableRow,

    /// <summary>A header cell of a table.</summary>
    TableHeaderCell,

    /// <summary>A data cell of a table.</summary>
    TableCell,

    /// <summary>The caption of a table or figure.</summary>
    Caption,

    /// <summary>A figure: an image or diagram; the node carries its alternative text.</summary>
    Figure,

    /// <summary>A table of contents or a list of figures or tables.</summary>
    Toc,

    /// <summary>One entry of a table of contents.</summary>
    TocItem,

    /// <summary>A footnote at the bottom of a page: its label, then its paragraphs, lists, and code.</summary>
    Note,

    /// <summary>The reference to a footnote in the running text; it holds the link to the note.</summary>
    Reference,

    /// <summary>A mathematical formula (TeX math): drawn as vector graphics, with the TeX text as its alternative text; the node carries it.</summary>
    Formula
}

/// <summary>
///     One element of the document structure (a paragraph, a list item, a link, and so on) that placed content belongs
///     to, linked to its parent so the nesting is known.
/// </summary>
/// <remarks>
///     <para>
///         Nodes exist so that layout, which knows what each box means, can tell the renderer, which only draws, how to
///         tag it. A node is identified by reference: all boxes of one paragraph, on any number of lines and pages,
///         point to the same node object, which is how the renderer knows that they belong to one element.
///     </para>
///     <para>
///         Content that belongs directly to the document (a top-level paragraph, list, or quotation) has a node whose
///         <see cref="Parent"/> is <see langword="null"/>. A node is immutable and safe to share between threads.
///     </para>
/// </remarks>
internal sealed class StructureNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureNode"/> class.
    /// </summary>
    /// <param name="kind">The role of the element.</param>
    /// <param name="parent">The enclosing element, or <see langword="null"/> for an element directly in the document.</param>
    /// <param name="headingLevel">
    ///     The heading level (1 through 6) as written in the source for a <see cref="StructureKind.Heading"/>; 0 for
    ///     every other kind.
    /// </param>
    /// <param name="uri">The target address for a <see cref="StructureKind.Link"/>; <see langword="null"/> otherwise.</param>
    /// <param name="outlineLevel">
    ///     The depth of a heading in the outline of the document (1 for a top-level heading); 0 for every other kind.
    /// </param>
    /// <param name="columnSpan">The number of columns a table cell spans; 1 for every other kind.</param>
    /// <param name="alt">The alternative text of a <see cref="StructureKind.Figure"/>, or the TeX text of a <see cref="StructureKind.Formula"/>; <see langword="null"/> for every other kind.</param>
    /// <param name="dest">The name of the destination of a <see cref="StructureKind.Link"/> inside the document; <see langword="null"/> otherwise.</param>
    /// <param name="id">The identifier of the element in the file (a <see cref="StructureKind.Note"/> needs one); <see langword="null"/> for none.</param>
    public StructureNode(
        StructureKind kind,
        StructureNode? parent,
        int headingLevel = 0,
        string? uri = null,
        int outlineLevel = 0,
        int columnSpan = 1,
        string? alt = null,
        string? dest = null,
        string? id = null)
    {
        Alt = alt;
        Dest = dest;
        Id = id;
        Kind = kind;
        Parent = parent;
        HeadingLevel = headingLevel;
        Uri = uri;
        OutlineLevel = outlineLevel;
        ColumnSpan = columnSpan;
    }

    /// <summary>
    ///     Gets the name of the destination inside the document that a link goes to; <see langword="null"/> for other
    ///     kinds and for a link to an address.
    /// </summary>
    public string? Dest { get; }

    /// <summary>
    ///     Gets the identifier that the element has in the file (<c>/ID</c>): a note needs one, which is unique in the document
    ///     (PDF/UA requires it); <see langword="null"/> for every other kind. An element that is begun again for the same node
    ///     (a note that continues on another page) gets the identifier with a counter.
    /// </summary>
    public string? Id { get; }

    /// <summary>
    ///     Gets the number of columns a table cell spans; 1 for every other kind.
    /// </summary>
    public int ColumnSpan { get; }

    /// <summary>
    ///     Gets the alternative text of a figure, or the TeX text of a formula; <see langword="null"/> for every other kind.
    /// </summary>
    public string? Alt { get; }

    /// <summary>
    ///     Gets the role of the element.
    /// </summary>
    public StructureKind Kind { get; }

    /// <summary>
    ///     Gets the enclosing element, or <see langword="null"/> for an element directly in the document.
    /// </summary>
    public StructureNode? Parent { get; }

    /// <summary>
    ///     Gets the name of the source file that the element was written in, so that a finding about the element in the
    ///     finished file can name the place to fix; <see langword="null"/> when layout does not know it (set for a
    ///     <see cref="StructureKind.Table"/> that came from Markdown).
    /// </summary>
    public string? SourceName { get; init; }

    /// <summary>
    ///     Gets the 1-based line in <see cref="SourceName"/> where the element starts; 0 when unknown.
    /// </summary>
    public int Line { get; init; }

    /// <summary>
    ///     Gets the heading level as written in the source (1 through 6) for a heading; 0 for other kinds. Adjusting
    ///     levels for accessibility is the renderer's concern, so the level as written is kept.
    /// </summary>
    public int HeadingLevel { get; }

    /// <summary>
    ///     Gets the target address of a link; <see langword="null"/> for other kinds.
    /// </summary>
    public string? Uri { get; }

    /// <summary>
    ///     Gets the depth of a heading in the outline of the document (1 for a top-level heading); 0 for other kinds.
    /// </summary>
    /// <remarks>
    ///     A heading is one level below the nearest earlier heading with a smaller written level, so the depth never
    ///     skips a level and never exceeds the previous depth by more than 1. A renderer can use it as the level of the
    ///     heading in the structure of the document.
    /// </remarks>
    public int OutlineLevel { get; }

    /// <summary>
    ///     Gets the number of ancestors of the element: 0 for an element directly in the document.
    /// </summary>
    public int Depth => Parent is null ? 0 : Parent.Depth + 1;

    /// <summary>
    ///     Lists the element and all its ancestors from the outermost to the element itself.
    /// </summary>
    /// <remarks>
    ///     The renderer compares this path with the elements that are currently open to decide which to close and which
    ///     to open before drawing a box, so the order (outermost first) is part of the contract.
    /// </remarks>
    /// <returns>The path, outermost element first and this element last.</returns>
    public IReadOnlyList<StructureNode> PathFromRoot()
    {
        // Walk up to the root collecting ancestors, then reverse so that the outermost element comes first
        var path = new List<StructureNode>();
        for (var node = this; node is not null; node = node.Parent)
        {
            path.Add(node);
        }

        path.Reverse();
        return path;
    }
}

/// <summary>
///     What a piece of placed text is for, which decides whether it is content of the document or page decoration.
/// </summary>
internal enum ItemRole
{
    /// <summary>Text of the document, which belongs to a structure element and is tagged.</summary>
    Content,

    /// <summary>Running header text, which is page decoration and is not part of the document structure.</summary>
    Header,

    /// <summary>Running footer text, which is page decoration and is not part of the document structure.</summary>
    Footer,

    /// <summary>Text of a layer that is decoration (a badge number, a watermark); drawn as an artifact.</summary>
    Decoration
}

/// <summary>
///     Something drawn on a page at a known position.
/// </summary>
/// <remarks>
///     Items of a page are listed in drawing order, which for content is also reading order: the renderer draws them
///     in sequence and derives the tagged structure from the same sequence.
/// </remarks>
/// <param name="Bounds">The rectangle the item occupies on the page.</param>
internal abstract record PlacedItem(Area Bounds);

/// <summary>
///     A stretch of text of one style placed on a line.
/// </summary>
/// <param name="Text">The text to draw; every character can be shown by <paramref name="Face"/>.</param>
/// <param name="Face">The font face to draw with.</param>
/// <param name="Size">Font size in points.</param>
/// <param name="Color">Text color.</param>
/// <param name="X">Distance of the left edge of the run from the left edge of the page, after any justification.</param>
/// <param name="Width">
///     Width of the run in points, including the extra space added to its spaces when the line is justified.
/// </param>
/// <param name="Underline">Whether the run is underlined.</param>
/// <param name="Strikethrough">Whether the run is struck through.</param>
/// <param name="Background">Color of a panel behind the run, or <see langword="null"/> for none.</param>
/// <param name="Link">The link element the run is part of, or <see langword="null"/> when it is not a link.</param>
/// <param name="LetterSpacing">
///     Extra space in points that the renderer adds after every character of the run (it is part of
///     <paramref name="Width"/>); 0 for none.
/// </param>
/// <param name="Rise">How far in points the run is raised above the baseline (negative: lowered); 0 for none.</param>
/// <param name="Fragment">
///     The long word that the run is a piece of when a line broke it inside, or <see langword="null"/>; the renderer keeps
///     the word whole for text extraction through it.
/// </param>
/// <param name="WordContinues">
///     Whether the word that the run ends goes on in the next line, so that the renderer adds no line-end space.
/// </param>
internal sealed record PlacedRun(
    string Text,
    FontFace Face,
    double Size,
    Rgb Color,
    double X,
    double Width,
    bool Underline,
    bool Strikethrough,
    Rgb? Background,
    StructureNode? Link,
    double LetterSpacing = 0,
    double Rise = 0,
    TokenFragment? Fragment = null,
    bool WordContinues = false);

/// <summary>
///     One line of text placed on a page.
/// </summary>
/// <remarks>
///     <para>
///         Justification is recorded rather than applied: the runs carry the text and the positions after
///         justification, and <paramref name="ExtraSpace"/> says how much was added to each space, because a PDF
///         file cannot widen spaces of embedded fonts with word spacing and the renderer must therefore draw the
///         spaces with explicit adjustments.
///     </para>
///     <para>
///         <paramref name="Node"/> is the structure element the line belongs to for <see cref="ItemRole.Content"/>
///         text (a paragraph, a heading, a list marker) and <see langword="null"/> for header and footer text.
///     </para>
/// </remarks>
/// <param name="Bounds">The line box: its left edge, top edge, width, and full line height.</param>
/// <param name="Baseline">Distance of the baseline from the top edge of the page.</param>
/// <param name="Runs">The runs of the line from left to right.</param>
/// <param name="ExtraSpace">Points added to every space character of the line by justification; 0 when not justified.</param>
/// <param name="Role">Whether the text is document content or page decoration.</param>
/// <param name="Node">The structure element of content text; <see langword="null"/> for header and footer text.</param>
internal sealed record PlacedText(
    Area Bounds,
    double Baseline,
    IReadOnlyList<PlacedRun> Runs,
    double ExtraSpace,
    ItemRole Role,
    StructureNode? Node) : PlacedItem(Bounds)
{
    /// <summary>
    ///     Gets the runs of the line from left to right, as a read-only snapshot of the collection that was given.
    /// </summary>
    public IReadOnlyList<PlacedRun> Runs { get; init; } = Snapshot.Of(Runs);

    /// <summary>
    ///     Gets the text of the line: the text of all runs joined.
    /// </summary>
    public string Text => string.Concat(Runs.Select(run => run.Text));

    /// <summary>
    ///     Gets the number of space characters in the line, which is the number of places that justification widened.
    /// </summary>
    public int SpaceCount => Runs.Sum(run => run.Text.Count(c => c == ' '));
}

/// <summary>
///     An empty PDF signature field placed on a page, which belongs to a cell of the structure.
/// </summary>
/// <param name="Bounds">The rectangle of the field.</param>
/// <param name="Name">The name of the field.</param>
/// <param name="Node">The table cell the field belongs to.</param>
internal sealed record PlacedSignatureField(Area Bounds, string Name, StructureNode Node) : PlacedItem(Bounds);

/// <summary>
///     A horizontal rule: a thin filled rectangle that separates parts of the document and carries no content.
/// </summary>
/// <param name="Bounds">The rectangle of the rule.</param>
/// <param name="Color">The color of the rule.</param>
internal sealed record PlacedRule(Area Bounds, Rgb Color) : PlacedItem(Bounds);

/// <summary>
///     A filled rectangle behind or beside content (the panel behind code, the bar beside a quotation); decoration only.
/// </summary>
/// <param name="Bounds">The rectangle to fill.</param>
/// <param name="Color">The fill color.</param>
internal sealed record PlacedFill(Area Bounds, Rgb Color) : PlacedItem(Bounds);

/// <summary>
///     Decoration of a page that a layer paints, behind or in front of the content: a shape, a picture, or a block of
///     text. Decoration is drawn as artifacts (text that is content of the document excepted), so the structure of the
///     document is untouched.
/// </summary>
/// <param name="Bounds">The rectangle of the item; pictures and text are clipped to it.</param>
/// <param name="Over">Whether the item is drawn after the content (otherwise before it).</param>
/// <param name="Opacity">The opacity from 0 to 1.</param>
/// <param name="Rotate">The rotation about the center of <paramref name="Bounds"/> in degrees, counterclockwise.</param>
internal abstract record PlacedDecoration(Area Bounds, bool Over, double Opacity, double Rotate) : PlacedItem(Bounds);

/// <summary>
///     A filled and/or outlined (rounded) rectangle.
/// </summary>
/// <param name="Bounds">The rectangle.</param>
/// <param name="Over">Whether the shape is drawn over the content.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Rotate">The rotation.</param>
/// <param name="Fill">The fill color, or <see langword="null"/>.</param>
/// <param name="Stroke">The outline color, or <see langword="null"/>.</param>
/// <param name="StrokeWidth">The outline width in points.</param>
/// <param name="Radius">The corner radius in points.</param>
internal sealed record PlacedShape(Area Bounds, bool Over, double Opacity, double Rotate, Rgb? Fill, Rgb? Stroke, double StrokeWidth, double Radius)
    : PlacedDecoration(Bounds, Over, Opacity, Rotate);

/// <summary>
///     An image drawn into a rectangle and clipped to a box.
/// </summary>
/// <param name="Bounds">The box that clips the image.</param>
/// <param name="Over">Whether the image is drawn over the content.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Rotate">The rotation.</param>
/// <param name="Image">The image.</param>
/// <param name="Draw">The rectangle that the whole image is drawn in (larger than <paramref name="Bounds"/> for a cover fit).</param>
internal sealed record PlacedPicture(Area Bounds, bool Over, double Opacity, double Rotate, DemaConsulting.PdfKit.PdfImage Image, Area Draw)
    : PlacedDecoration(Bounds, Over, Opacity, Rotate);

/// <summary>
///     Lines of text of a text layer, clipped to a box.
/// </summary>
/// <param name="Bounds">The box that clips the text.</param>
/// <param name="Over">Whether the text is drawn over the content.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Rotate">The rotation.</param>
/// <param name="Lines">The lines; those of document content carry their structure element and role <see cref="ItemRole.Content"/>.</param>
/// <param name="Watermark">Whether the text is decoration and is marked as a watermark.</param>
internal sealed record PlacedTextBlock(Area Bounds, bool Over, double Opacity, double Rotate, IReadOnlyList<PlacedText> Lines, bool Watermark)
    : PlacedDecoration(Bounds, Over, Opacity, Rotate)
{
    /// <summary>
    ///     Gets the lines, as a read-only snapshot of the collection that was given, so that the layout cannot change
    ///     after it was made.
    /// </summary>
    public IReadOnlyList<PlacedText> Lines { get; init; } = Snapshot.Of(Lines);
}

/// <summary>
///     The clickable rectangle of a hyperlink on one line.
/// </summary>
/// <remarks>
///     A link that wraps over several lines has one rectangle per line, all with the same link element. The target is
///     the <see cref="StructureNode.Uri"/> of <paramref name="Node"/>.
/// </remarks>
/// <param name="Bounds">The rectangle covering the linked text of the line.</param>
/// <param name="Node">The link element the rectangle belongs to.</param>
internal sealed record PlacedLink(Area Bounds, StructureNode Node) : PlacedItem(Bounds);

/// <summary>
///     The place a link inside the document can jump to: the top of a heading, a table, or a figure. It draws nothing.
/// </summary>
/// <param name="Bounds">The area of the row the destination marks; its top edge is where the jump lands.</param>
/// <param name="Name">The name of the destination, unique in the document.</param>
internal sealed record PlacedDestination(Area Bounds, string Name) : PlacedItem(Bounds);

/// <summary>
///     One entry of the outline (the bookmarks) of the document.
/// </summary>
/// <param name="Title">The text of the bookmark: the section number and the heading text.</param>
/// <param name="Depth">The depth of the entry, 1 for a top-level heading.</param>
/// <param name="Dest">The name of the destination of the heading.</param>
/// <param name="IsOpen">Whether the bookmark is shown expanded (it matters only for a bookmark with children).</param>
internal sealed record OutlineEntry(string Title, int Depth, string Dest, bool IsOpen = false);

/// <summary>
///     An empty table cell: it draws nothing but belongs to the structure, so that every row of a table has all its cells.
/// </summary>
/// <param name="Bounds">The area of the cell.</param>
/// <param name="Node">The cell element.</param>
internal sealed record PlacedCellAnchor(Area Bounds, StructureNode Node) : PlacedItem(Bounds);

/// <summary>
///     A picture of a figure: an image or a drawn diagram.
/// </summary>
/// <param name="Bounds">The rectangle the picture is drawn in.</param>
/// <param name="Image">The image, or <see langword="null"/> for a picture that is a <paramref name="Drawing"/>.</param>
/// <param name="Node">The figure element the picture belongs to, or <see langword="null"/> for a decorative picture that is drawn as an artifact.</param>
/// <param name="Drawing">The picture as paths and text, or <see langword="null"/> for a picture that is an <paramref name="Image"/>; exactly one of the two is set.</param>
/// <param name="Link">The link that the picture is the text of (an equation inside link text), or <see langword="null"/>; the renderer adds a clickable area of the link over the picture.</param>
internal sealed record PlacedImage(Area Bounds, DemaConsulting.PdfKit.PdfImage? Image, StructureNode? Node, VectorDrawing? Drawing = null, StructureNode? Link = null) : PlacedItem(Bounds);

/// <summary>
///     One page of a laid-out document: its number and the items to draw.
/// </summary>
/// <param name="Number">The one-based page number.</param>
/// <param name="Items">The items in drawing order (content in reading order, then header and footer).</param>
internal sealed record Page(int Number, IReadOnlyList<PlacedItem> Items)
{
    /// <summary>
    ///     Gets the items in drawing order, as a read-only snapshot of the collection that was given.
    /// </summary>
    public IReadOnlyList<PlacedItem> Items { get; init; } = Snapshot.Of(Items);

    /// <summary>
    ///     Gets the identity of the page (side, part, role, number), or <see langword="null"/> for a page that was made
    ///     without one.
    /// </summary>
    public PageIdentity? Identity { get; init; }

    /// <summary>
    ///     Gets the size of this page, or <see langword="null"/> when it has the size of the layout's setup.
    /// </summary>
    public PageGeometry? Geometry { get; init; }
}

/// <summary>
///     One range of pages of the PDF page labels: the pages from <paramref name="StartPageIndex"/> to the start of the next
///     range are numbered in one style, counting up from <paramref name="FirstNumber"/>.
/// </summary>
/// <param name="StartPageIndex">The zero-based physical index of the first page of the range.</param>
/// <param name="Style">The numbering style, or <see langword="null"/> for pages with no number (the label is the prefix alone).</param>
/// <param name="Prefix">The text before the number, or <see langword="null"/>.</param>
/// <param name="FirstNumber">The number of the first page of the range.</param>
internal sealed record PageLabelRange(int StartPageIndex, PageNumberStyle? Style, string? Prefix, int FirstNumber);

/// <summary>
///     Who a page is: where it is in the document and in its part, which side of an open book it is on, and how it is
///     numbered. Page furniture is chosen and filled from the identity.
/// </summary>
/// <remarks>
///     A frozen contract type: later steps add members and numbering runs, never change what is here. In this release
///     every page belongs to the one arabic run <c>main</c>, so <paramref name="Number"/> equals
///     <paramref name="PhysicalIndex"/> and the cover (when it is a content part) counts as page 1.
/// </remarks>
/// <param name="PhysicalIndex">The one-based position of the page in the file.</param>
/// <param name="Side">Recto for odd physical pages and verso for even ones.</param>
/// <param name="PartId">The identifier of the part of the page's first content.</param>
/// <param name="PartIndex">The zero-based index of that part.</param>
/// <param name="Role">First page of the part, or any other page.</param>
/// <param name="Run">The name of the page run the page is numbered in.</param>
/// <param name="Number">The number of the page in its run.</param>
/// <param name="Label">The number as printed.</param>
internal sealed record PageIdentity(
    int PhysicalIndex,
    PageSide Side,
    string PartId,
    int PartIndex,
    PageRole Role,
    string Run,
    int Number,
    string Label);

/// <summary>
///     Copies a collection into a read-only snapshot, so that a layout value cannot change after it was created even if
///     its producer keeps and changes the list it passed in.
/// </summary>
internal static class Snapshot
{
    /// <summary>
    ///     Creates a read-only snapshot of the elements of a collection.
    /// </summary>
    /// <typeparam name="T">The type of the elements.</typeparam>
    /// <param name="source">The collection to copy. Must not be null.</param>
    /// <returns>A read-only list holding the elements at the time of the call.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public static IReadOnlyList<T> Of<T>(IEnumerable<T> source) => Array.AsReadOnly(source.ToArray());
}

/// <summary>
///     A whole document laid out as pages of positioned boxes: everything the renderer needs to draw it, and nothing
///     about how it is drawn.
/// </summary>
/// <remarks>
///     <para>
///         The layout is the contract between the layout stage and the renderer: it is a complete description of the
///         pages (positions in points from the top-left corner of each page, fonts, colors, and structure elements), so
///         a renderer needs no knowledge of Markdown, themes, or line breaking, and layout needs no knowledge of PDF.
///         Item kinds are added without changing the renderer's view of a page, and the layout can be run a second
///         time when page numbers are needed.
///     </para>
///     <para>
///         The layout is immutable and safe to share between threads; two layouts of the same input hold the same
///         values (the collections are compared by content, not by identity, by whoever needs to compare them).
///     </para>
/// </remarks>
/// <param name="Setup">The page size and margins every page has.</param>
/// <param name="Pages">The pages in order; at least one.</param>
/// <param name="Diagnostics">Problems found while laying out (for example characters that could not be shown).</param>
internal sealed record PageLayout(PageSetup Setup, IReadOnlyList<Page> Pages, IReadOnlyList<Diagnostic> Diagnostics)
{
    /// <summary>
    ///     Gets the pages in order, as a read-only snapshot of the collection that was given.
    /// </summary>
    public IReadOnlyList<Page> Pages { get; init; } = Snapshot.Of(Pages);

    /// <summary>
    ///     Gets the diagnostics found while laying out, as a read-only snapshot of the collection that was given.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; init; } = Snapshot.Of(Diagnostics);

    /// <summary>
    ///     Gets the number of pages.
    /// </summary>
    public int PageCount => Pages.Count;

    /// <summary>
    ///     Gets the number of parts that the layout was made of, which the progress reports of the rendering name; 0 when the
    ///     layout was not made from parts.
    /// </summary>
    public int PartCount { get; init; }

    /// <summary>
    ///     The ranges of the PDF page labels as a snapshot, or <see langword="null"/> for none.
    /// </summary>
    private readonly IReadOnlyList<PageLabelRange>? _labels;

    /// <summary>
    ///     The outline entries as a snapshot.
    /// </summary>
    private readonly IReadOnlyList<OutlineEntry> _outline = [];

    /// <summary>
    ///     Gets the ranges of the PDF page labels, or <see langword="null"/> when the document writes none (the project has
    ///     no <c>page-runs</c>). The ranges are a read-only snapshot of the collection that was assigned.
    /// </summary>
    public IReadOnlyList<PageLabelRange>? Labels
    {
        get => _labels;
        init => _labels = value is null ? null : Snapshot.Of(value);
    }

    /// <summary>
    ///     Gets the entries of the outline (the bookmarks) in document order; empty when the theme turns bookmarks off or
    ///     the document has no headings. The entries are a read-only snapshot of the collection that was assigned.
    /// </summary>
    public IReadOnlyList<OutlineEntry> Outline
    {
        get => _outline;
        init => _outline = Snapshot.Of(value ?? []);
    }
}
