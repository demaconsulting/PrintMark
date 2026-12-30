using System.Collections.Frozen;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A whole Markdown document in the form every later stage consumes: an ordered list of blocks, independent of
///     Markdown syntax and of PDF output.
/// </summary>
/// <remarks>
///     <para>
///         The model exists so that parsing, layout, and rendering never see each other's types: the parser fills it,
///         layout reads it, and each stage handles the block and inline kinds it knows, so a stage never needs the
///         kinds that do not concern it.
///     </para>
///     <para>
///         All model types are immutable and safe to share between threads. Every collection is exposed as a read-only
///         list that the type copied when it was created (or when a variant was derived with <c>with</c>), so a
///         producer that changes its own list afterwards cannot change the model.
///     </para>
/// </remarks>
/// <param name="SourceNames">Names of the sources the document was built from, in the order supplied.</param>
/// <param name="Blocks">The top-level blocks of all sources, in reading order.</param>
internal sealed record Document(IReadOnlyList<string> SourceNames, IReadOnlyList<Block> Blocks)
{
    /// <summary>
    ///     The copied names of the sources.
    /// </summary>
    private readonly IReadOnlyList<string> _sourceNames = ReadOnlyCopy.Of(SourceNames);

    /// <summary>
    ///     The copied top-level blocks.
    /// </summary>
    private readonly IReadOnlyList<Block> _blocks = ReadOnlyCopy.Of(Blocks);

    /// <summary>
    ///     Gets the names of the sources the document was built from, in the order supplied.
    /// </summary>
    public IReadOnlyList<string> SourceNames
    {
        get => _sourceNames;
        init => _sourceNames = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the top-level blocks of all sources, in reading order.
    /// </summary>
    public IReadOnlyList<Block> Blocks
    {
        get => _blocks;
        init => _blocks = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A block-level element of a document (a heading, paragraph, list, and so on).
/// </summary>
/// <remarks>
///     Every block remembers the source and line it came from so that later stages can report problems at the text
///     that caused them. The <see cref="Attributes"/> bag holds optional extension attributes (identifiers, classes, and
///     layout hints); it is empty for every block the parser creates and no stage reads it.
/// </remarks>
/// <param name="SourceName">Name of the source the block came from.</param>
/// <param name="Line">One-based line number in the source where the block starts.</param>
internal abstract record Block(string SourceName, int Line)
{
    /// <summary>
    ///     The shared, empty attribute bag every block starts with.
    /// </summary>
    private static readonly FrozenDictionary<string, string> NoAttributes = FrozenDictionary<string, string>.Empty;

    /// <summary>
    ///     The attributes of the block, copied into a frozen bag.
    /// </summary>
    private readonly IReadOnlyDictionary<string, string> _attributes = NoAttributes;

    /// <summary>
    ///     Gets the extension attributes of the block; empty unless a producer sets them. The bag that is set is
    ///     copied, so changing the producer's dictionary afterwards has no effect.
    /// </summary>
    public IReadOnlyDictionary<string, string> Attributes
    {
        get => _attributes;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _attributes = value.ToFrozenDictionary(StringComparer.Ordinal);
        }
    }
}

/// <summary>
///     A heading of level 1 (most important) to 6.
/// </summary>
/// <param name="Level">Heading level, 1 through 6, as written in the source (the visual level).</param>
/// <param name="Content">The inline content of the heading.</param>
/// <param name="Id">
///     Identifier derived from the heading text, unique within the document, so that the heading can be linked to; a
///     heading whose text has no letters or digits gets the identifier <c>heading</c> (made unique like any other).
/// </param>
/// <param name="SourceName">Name of the source the heading came from.</param>
/// <param name="Line">One-based line number of the heading.</param>
internal sealed record Heading(
    int Level,
    IReadOnlyList<IInline> Content,
    string Id,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the inline content of the heading.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the anchor other text links to: the GitHub-style slug of the heading text, unique within its source, or
    ///     the custom identifier written as a trailing <c>{#id}</c>; <see langword="null"/> for a heading that was not
    ///     made by the parser.
    /// </summary>
    public string? Anchor { get; init; }

    /// <summary>
    ///     Gets the name of the destination of the heading in the document, which links jump to; <see langword="null"/> for
    ///     a heading that was not made by the parser. The name identifies the source by its position, not by its name, so
    ///     that the same content gives the same file wherever it is stored.
    /// </summary>
    public string? Destination { get; init; }

    /// <summary>
    ///     Gets the name of the style that draws the heading in place of the style of its level (<c>revisions-title</c> or
    ///     <c>signatories-title</c> for the title of a generated part); <see langword="null"/> for every other heading. Only
    ///     the look differs: the heading stays a heading of its <see cref="Level"/> in the structure, the outline, and the
    ///     table of contents.
    /// </summary>
    public string? TitleStyle { get; init; }

    /// <summary>
    ///     The class that turns a level-1 heading into the start of the appendices: <c>{.appendix}</c>.
    /// </summary>
    public const string AppendixClass = "appendix";

    /// <summary>
    ///     The copied classes.
    /// </summary>
    private readonly IReadOnlyList<string> _classes = [];

    /// <summary>
    ///     Gets the classes written in the attribute block of the heading, such as <c>appendix</c> for <c>{.appendix}</c>
    ///     (without the dot); empty when there are none.
    /// </summary>
    public IReadOnlyList<string> Classes
    {
        get => _classes;
        init => _classes = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets a value indicating whether the heading is marked as the start of the appendices: a level-1 heading with the
    ///     class <c>appendix</c>.
    /// </summary>
    public bool StartsAppendices => Level == 1 && Classes.Contains(AppendixClass, StringComparer.Ordinal);

    /// <summary>
    ///     Gets a value indicating whether the heading takes a section number when headings are numbered; <see langword="false"/>
    ///     for a heading written with <c>{-}</c> or <c>{.unnumbered}</c>, which does not advance the numbers either.
    /// </summary>
    public bool Numbered { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether the heading is listed in the table of contents; <see langword="false"/> for a
    ///     heading written with <c>{.unlisted}</c>, which stays in the outline and the bookmarks.
    /// </summary>
    public bool Listed { get; init; } = true;
}

/// <summary>
///     A page break written in the text (<c>\newpage</c>, <c>&lt;pagebreak/&gt;</c>): the next block starts on a new page.
/// </summary>
/// <param name="SourceName">Name of the source the page break came from.</param>
/// <param name="Line">One-based line number of the page break.</param>
internal sealed record PageBreak(string SourceName, int Line) : Block(SourceName, Line);

/// <summary>
///     A paragraph of running text.
/// </summary>
/// <param name="Content">The inline content of the paragraph.</param>
/// <param name="SourceName">Name of the source the paragraph came from.</param>
/// <param name="Line">One-based line number where the paragraph starts.</param>
internal sealed record Paragraph(
    IReadOnlyList<IInline> Content,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the inline content of the paragraph.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A bulleted or numbered list.
/// </summary>
/// <param name="Ordered"><see langword="true"/> for a numbered list, <see langword="false"/> for a bulleted list.</param>
/// <param name="StartNumber">Number of the first item of a numbered list; 1 for a bulleted list.</param>
/// <param name="Tight">
///     <see langword="true"/> when the items are written without blank lines between them, which asks layout for
///     compact spacing.
/// </param>
/// <param name="Items">The items of the list, in order.</param>
/// <param name="SourceName">Name of the source the list came from.</param>
/// <param name="Line">One-based line number where the list starts.</param>
internal sealed record ListBlock(
    bool Ordered,
    int StartNumber,
    bool Tight,
    IReadOnlyList<ListItem> Items,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied items.
    /// </summary>
    private readonly IReadOnlyList<ListItem> _items = ReadOnlyCopy.Of(Items);

    /// <summary>
    ///     Gets the items of the list, in order.
    /// </summary>
    public IReadOnlyList<ListItem> Items
    {
        get => _items;
        init => _items = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the kind of the numbers of a numbered list; <see cref="ListNumbering.Decimal"/> unless the list was written with
    ///     letters or roman numerals (the Pandoc way). Ignored for a bulleted list.
    /// </summary>
    public ListNumbering Numbering { get; init; } = ListNumbering.Decimal;

    /// <summary>
    ///     Gets what surrounds a number of a numbered list; <see cref="ListDelimiter.Period"/> unless the list was written
    ///     with parentheses (the Pandoc way). Ignored for a bulleted list.
    /// </summary>
    public ListDelimiter Delimiter { get; init; } = ListDelimiter.Period;
}

/// <summary>
///     The kind of the numbers of a numbered list.
/// </summary>
internal enum ListNumbering
{
    /// <summary>The numbers 1, 2, 3.</summary>
    Decimal,

    /// <summary>The letters a, b, c.</summary>
    LowerAlpha,

    /// <summary>The letters A, B, C.</summary>
    UpperAlpha,

    /// <summary>The roman numerals i, ii, iii.</summary>
    LowerRoman,

    /// <summary>The roman numerals I, II, III.</summary>
    UpperRoman
}

/// <summary>
///     What surrounds the number of an item of a numbered list.
/// </summary>
internal enum ListDelimiter
{
    /// <summary>A period after the number: <c>1.</c>.</summary>
    Period,

    /// <summary>A closing parenthesis after the number: <c>1)</c>.</summary>
    OneParen,

    /// <summary>Parentheses around the number: <c>(1)</c>.</summary>
    TwoParens
}

/// <summary>
///     Whether a list item is a task of a task list (<c>- [ ]</c> and <c>- [x]</c>), and if so whether it is done.
/// </summary>
internal enum TaskState
{
    /// <summary>The item is an ordinary list item.</summary>
    None,

    /// <summary>The item is a task that is not done (<c>[ ]</c>).</summary>
    Unchecked,

    /// <summary>The item is a task that is done (<c>[x]</c>).</summary>
    Checked
}

/// <summary>
///     One item of a <see cref="ListBlock"/>, holding blocks of its own (so items may contain paragraphs, nested lists,
///     and code).
/// </summary>
/// <param name="Blocks">The blocks of the item, in order.</param>
/// <param name="SourceName">Name of the source the item came from.</param>
/// <param name="Line">One-based line number where the item starts.</param>
internal sealed record ListItem(
    IReadOnlyList<Block> Blocks,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     Gets whether the item is a task and whether it is done; <see cref="TaskState.None"/> for an ordinary item. A
    ///     task item shows a box in place of its bullet or number.
    /// </summary>
    public TaskState Task { get; init; } = TaskState.None;

    /// <summary>
    ///     The copied blocks.
    /// </summary>
    private readonly IReadOnlyList<Block> _blocks = ReadOnlyCopy.Of(Blocks);

    /// <summary>
    ///     Gets the blocks of the item, in order.
    /// </summary>
    public IReadOnlyList<Block> Blocks
    {
        get => _blocks;
        init => _blocks = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A definition list: terms, each with one or more definitions (the Pandoc <c>Term</c> and <c>: Definition</c> form).
/// </summary>
/// <param name="Items">The items of the list, in order; each holds the term or terms and the definitions that belong to them.</param>
/// <param name="SourceName">Name of the source the list came from.</param>
/// <param name="Line">One-based line number where the list starts.</param>
internal sealed record DefinitionList(
    IReadOnlyList<DefinitionItem> Items,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied items.
    /// </summary>
    private readonly IReadOnlyList<DefinitionItem> _items = ReadOnlyCopy.Of(Items);

    /// <summary>
    ///     Gets the items of the list, in order.
    /// </summary>
    public IReadOnlyList<DefinitionItem> Items
    {
        get => _items;
        init => _items = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     One entry of a <see cref="DefinitionList"/>: the term or terms (several terms share their definitions) and the
///     definitions of them.
/// </summary>
/// <param name="Terms">The terms, one for each line of terms in the source; at least one for an item the parser creates.</param>
/// <param name="Definitions">The definitions, in order; each holds blocks, so a definition may have several paragraphs, lists, and code.</param>
internal sealed record DefinitionItem(
    IReadOnlyList<DefinitionTerm> Terms,
    IReadOnlyList<DefinitionBody> Definitions)
{
    /// <summary>
    ///     The copied terms.
    /// </summary>
    private readonly IReadOnlyList<DefinitionTerm> _terms = ReadOnlyCopy.Of(Terms);

    /// <summary>
    ///     The copied definitions.
    /// </summary>
    private readonly IReadOnlyList<DefinitionBody> _definitions = ReadOnlyCopy.Of(Definitions);

    /// <summary>
    ///     Gets the terms of the item.
    /// </summary>
    public IReadOnlyList<DefinitionTerm> Terms
    {
        get => _terms;
        init => _terms = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the definitions of the item.
    /// </summary>
    public IReadOnlyList<DefinitionBody> Definitions
    {
        get => _definitions;
        init => _definitions = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A term of a definition list: one line of inline content.
/// </summary>
/// <param name="Content">The inline content of the term.</param>
internal sealed record DefinitionTerm(IReadOnlyList<IInline> Content)
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the inline content of the term.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     One definition of a term: a sequence of blocks.
/// </summary>
/// <param name="Blocks">The blocks of the definition, in order.</param>
internal sealed record DefinitionBody(IReadOnlyList<Block> Blocks)
{
    /// <summary>
    ///     The copied blocks.
    /// </summary>
    private readonly IReadOnlyList<Block> _blocks = ReadOnlyCopy.Of(Blocks);

    /// <summary>
    ///     Gets the blocks of the definition, in order.
    /// </summary>
    public IReadOnlyList<Block> Blocks
    {
        get => _blocks;
        init => _blocks = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A quotation set apart from the surrounding text; may contain any blocks.
/// </summary>
/// <param name="Blocks">The blocks of the quotation, in order.</param>
/// <param name="SourceName">Name of the source the quotation came from.</param>
/// <param name="Line">One-based line number where the quotation starts.</param>
internal sealed record BlockQuote(
    IReadOnlyList<Block> Blocks,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied blocks.
    /// </summary>
    private readonly IReadOnlyList<Block> _blocks = ReadOnlyCopy.Of(Blocks);

    /// <summary>
    ///     Gets the blocks of the quotation, in order.
    /// </summary>
    public IReadOnlyList<Block> Blocks
    {
        get => _blocks;
        init => _blocks = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A block of preformatted code (fenced or indented).
/// </summary>
/// <param name="Text">The code lines joined by line feeds, without a trailing line feed.</param>
/// <param name="Language">The language named after the opening fence, or <see langword="null"/> when none was given.</param>
/// <param name="SourceName">Name of the source the code came from.</param>
/// <param name="Line">One-based line number where the code block starts.</param>
/// <param name="Options">What the fence attributes ask for, or <see langword="null"/> for none.</param>
internal sealed record CodeBlock(
    string Text,
    string? Language,
    string SourceName,
    int Line,
    CodeOptions? Options = null) : Block(SourceName, Line);

/// <summary>
///     A range of line numbers of a code block, counted from 1; both ends are included.
/// </summary>
/// <param name="From">The first line.</param>
/// <param name="To">The last line.</param>
internal sealed record LineRange(int From, int To);

/// <summary>
///     What the attributes of a code fence ask for, such as <c>{.csharp font-size=8pt line-numbers highlight=3-5}</c>.
/// </summary>
/// <param name="FontSize">The font size in points that replaces the one of the theme, or <see langword="null"/>.</param>
/// <param name="LineNumbers">Whether the lines are numbered.</param>
/// <param name="FirstLine">The number of the first line when lines are numbered.</param>
/// <param name="Highlight">The lines (as numbered by <paramref name="FirstLine"/>) that stand out on a colored background.</param>
/// <param name="Wrap">Whether long lines wrap (<see langword="true"/>), or are made to fit by shrinking (<see langword="false"/>); <see langword="null"/> for the default (wrap).</param>
/// <param name="Caption">The caption text, or <see langword="null"/> for none.</param>
/// <param name="Label">The cross-reference label as written (<c>lst:main</c> for <c>{#lst:main}</c>), or <see langword="null"/> for none.</param>
internal sealed record CodeOptions(
    double? FontSize,
    bool LineNumbers,
    int FirstLine,
    IReadOnlyList<LineRange> Highlight,
    bool? Wrap,
    string? Caption,
    string? Label = null)
{
    /// <summary>
    ///     The copied highlighted line ranges.
    /// </summary>
    private readonly IReadOnlyList<LineRange> _highlight = ReadOnlyCopy.Of(Highlight);

    /// <summary>
    ///     Gets the lines (as numbered by <c>FirstLine</c>) that stand out on a colored background: a read-only copy, so
    ///     changing the list that was passed in later does not change the model.
    /// </summary>
    public IReadOnlyList<LineRange> Highlight
    {
        get => _highlight;
        init => _highlight = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A box that sets a note, warning, or similar apart from the text (a fenced div of Pandoc).
/// </summary>
/// <param name="Kind">The lower-case name that selects the style (<c>note</c>, <c>warning</c>, and so on).</param>
/// <param name="Title">The title the author gave, or <see langword="null"/> for the title of the style.</param>
/// <param name="Blocks">The content.</param>
/// <param name="SourceName">Name of the source the box came from.</param>
/// <param name="Line">One-based line number where the box starts.</param>
internal sealed record Admonition(
    string Kind,
    string? Title,
    IReadOnlyList<Block> Blocks,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied blocks.
    /// </summary>
    private readonly IReadOnlyList<Block> _blocks = ReadOnlyCopy.Of(Blocks);

    /// <summary>
    ///     Gets the content: a read-only copy, so changing the list that was passed in later does not change the model.
    /// </summary>
    public IReadOnlyList<Block> Blocks
    {
        get => _blocks;
        init => _blocks = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A horizontal rule separating parts of the document.
/// </summary>
/// <param name="SourceName">Name of the source the rule came from.</param>
/// <param name="Line">One-based line number of the rule.</param>
internal sealed record ThematicBreak(string SourceName, int Line) : Block(SourceName, Line);

/// <summary>
///     How the text of a table column is aligned, as the table source states it.
/// </summary>
internal enum ColumnAlign
{
    /// <summary>The source states no alignment; the table style decides (its <c>align</c>, then left).</summary>
    Default,

    /// <summary>Left aligned.</summary>
    Left,

    /// <summary>Centered.</summary>
    Center,

    /// <summary>Right aligned.</summary>
    Right
}

/// <summary>
///     What the source says about one column of a table.
/// </summary>
/// <param name="Align">The alignment of the cells of the column.</param>
/// <param name="RelativeWidth">The width of the column as a fraction of the table (0 to 1), or <see langword="null"/> to size the column by its content.</param>
internal sealed record TableColumnInfo(ColumnAlign Align, double? RelativeWidth);

/// <summary>
///     One cell of a table row.
/// </summary>
/// <param name="Content">The inline content of the cell; paragraphs of the cell are separated by hard breaks.</param>
/// <param name="ColumnSpan">The number of columns the cell spans, at least 1.</param>
internal sealed record TableCellData(IReadOnlyList<IInline> Content, int ColumnSpan)
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the inline content of the cell.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     One row of a table.
/// </summary>
/// <param name="Cells">The cells of the row, left to right; a row may have fewer cells than the table has columns.</param>
internal sealed record TableRowData(IReadOnlyList<TableCellData> Cells)
{
    /// <summary>
    ///     The copied cells.
    /// </summary>
    private readonly IReadOnlyList<TableCellData> _cells = ReadOnlyCopy.Of(Cells);

    /// <summary>
    ///     Gets the cells of the row.
    /// </summary>
    public IReadOnlyList<TableCellData> Cells
    {
        get => _cells;
        init => _cells = ReadOnlyCopy.Of(value);
    }
}

/// <summary>
///     A table with an optional header, body rows, and an optional caption.
/// </summary>
/// <param name="Columns">What the source says about each column.</param>
/// <param name="Header">The header rows (usually one, possibly none).</param>
/// <param name="Body">The body rows.</param>
/// <param name="Caption">The caption inline content as written (without a label or number), or <see langword="null"/> for none.</param>
/// <param name="SourceName">Name of the source the table came from.</param>
/// <param name="Line">One-based line number where the table starts.</param>
internal sealed record TableBlock(
    IReadOnlyList<TableColumnInfo> Columns,
    IReadOnlyList<TableRowData> Header,
    IReadOnlyList<TableRowData> Body,
    IReadOnlyList<IInline>? Caption,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied columns.
    /// </summary>
    private readonly IReadOnlyList<TableColumnInfo> _columns = ReadOnlyCopy.Of(Columns);

    /// <summary>
    ///     The copied header rows.
    /// </summary>
    private readonly IReadOnlyList<TableRowData> _header = ReadOnlyCopy.Of(Header);

    /// <summary>
    ///     The copied body rows.
    /// </summary>
    private readonly IReadOnlyList<TableRowData> _body = ReadOnlyCopy.Of(Body);

    /// <summary>
    ///     The copied caption.
    /// </summary>
    private readonly IReadOnlyList<IInline>? _caption = Caption is null ? null : ReadOnlyCopy.Of(Caption);

    /// <summary>
    ///     Gets what the source says about each column.
    /// </summary>
    public IReadOnlyList<TableColumnInfo> Columns
    {
        get => _columns;
        init => _columns = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the header rows.
    /// </summary>
    public IReadOnlyList<TableRowData> Header
    {
        get => _header;
        init => _header = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the body rows.
    /// </summary>
    public IReadOnlyList<TableRowData> Body
    {
        get => _body;
        init => _body = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the caption inline content, or <see langword="null"/> for a table without a caption.
    /// </summary>
    public IReadOnlyList<IInline>? Caption
    {
        get => _caption;
        init => _caption = value is null ? null : ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the cross-reference label of the table as written after the caption (<c>tbl:timing</c> for
    ///     <c>{#tbl:timing}</c>), or <see langword="null"/> for none.
    /// </summary>
    public string? Label { get; init; }
}

/// <summary>
///     Where the picture of a figure comes from and how large the author asked for it to be.
/// </summary>
/// <param name="Path">The path of the file as written (relative to the Markdown file) without its fragment, or <see langword="null"/> for a diagram written inline.</param>
/// <param name="Text">The source text of an inline diagram (a fenced code block), or <see langword="null"/> for a file.</param>
/// <param name="Extension">The kind of the picture as a file extension with the dot, in lower case (<c>.png</c>, <c>.svg</c>, <c>.mmd</c>, <c>.puml</c>, <c>.vl.json</c>, <c>.pdf</c>, <c>.pptx</c>, <c>.vsdx</c>, <c>.scad</c>).</param>
/// <param name="Title">The title of the image as written in Markdown, or <see langword="null"/>.</param>
/// <param name="Width">The requested width (a percentage is of the content width), or <see langword="null"/> for the natural size.</param>
/// <param name="Height">The requested height (a percentage is of the content height), or <see langword="null"/>.</param>
/// <param name="Fragment">The text after the first <c>#</c> of the address (<c>page=2</c>, <c>slide=3&amp;view=front</c>) as written, without the <c>#</c> and without percent-decoding, which CanvasNet reads; <see langword="null"/> for none.</param>
/// <param name="Options">The picture parameters written as attributes after the image (<c>{page=2}</c>), in the order written with the names as written, or <see langword="null"/> for none; the <paramref name="Fragment"/> wins over an option of the same name.</param>
internal sealed record PictureRef(
    string? Path,
    string? Text,
    string Extension,
    string? Title,
    Theming.Length? Width,
    Theming.Length? Height,
    string? Fragment = null,
    IReadOnlyList<KeyValuePair<string, string>>? Options = null)
{
    /// <summary>
    ///     The lowest resolution in pixels per inch that <c>dpi</c> may ask for (the same as the <c>dpi</c> of a figure style).
    /// </summary>
    public const double MinDpi = 36;

    /// <summary>
    ///     The highest resolution in pixels per inch that <c>dpi</c> may ask for (the same as the <c>dpi</c> of a figure style).
    /// </summary>
    public const double MaxDpi = 1200;

    /// <summary>
    ///     Tells whether a picture of a kind is drawn from a page that has a resolution: a PDF page, a PowerPoint slide, or a
    ///     Visio page (the only kinds whose pixels <c>dpi</c> sets).
    /// </summary>
    /// <param name="extension">The kind of the picture as a file extension with the dot, in any case.</param>
    /// <returns><see langword="true"/> for the kinds that take <c>dpi</c>.</returns>
    public static bool TakesDpi(string extension) =>
        extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
        || extension.Equals(".pptx", StringComparison.OrdinalIgnoreCase)
        || extension.Equals(".vsdx", StringComparison.OrdinalIgnoreCase)
        || extension.Equals(".vsdm", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Reads the value of <c>dpi</c>: a number from 36 to 1200 written with a point as the decimal separator.
    /// </summary>
    /// <param name="text">The value as written.</param>
    /// <param name="dpi">Receives the resolution.</param>
    /// <returns><see langword="true"/> when the text is a number in range.</returns>
    public static bool TryReadDpi(string text, out double dpi) =>
        double.TryParse(text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dpi) && dpi >= MinDpi && dpi <= MaxDpi;

    /// <summary>
    ///     Reads a width or height as written in Markdown or a project file: a number of pixels (<c>400</c> or <c>400px</c>)
    ///     or a length with a unit (<c>8cm</c>, <c>50%</c>), more than zero.
    /// </summary>
    /// <param name="text">The size as written.</param>
    /// <returns>The length, or <see langword="null"/> when the text is not a size above zero.</returns>
    public static Theming.Length? ReadSize(string text)
    {
        var trimmed = text.Trim();
        var pixels = trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase) ? trimmed[..^2] : trimmed;
        if (double.TryParse(pixels, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0 && double.IsFinite(value))
        {
            return Theming.Length.Points(value * 0.75);
        }

        return Theming.Length.TryParse(trimmed, out var length) && length is { Value: > 0 } ? length : null;
    }

    /// <summary>
    ///     Gets the address of the picture as the author wrote it (the path and its fragment), for messages; <see langword="null"/>
    ///     for a diagram written inline.
    /// </summary>
    public string? DisplayPath
    {
        get
        {
            if (Path is null || string.IsNullOrEmpty(Fragment))
            {
                return Path;
            }

            return $"{Path}#{Fragment}";
        }
    }
}

/// <summary>
///     A picture on a line of its own, with an optional caption: an image paragraph or a diagram code block.
/// </summary>
/// <param name="Picture">The picture and its requested size.</param>
/// <param name="Alt">The alternative text for readers who cannot see the picture; empty for a decorative picture.</param>
/// <param name="Caption">The caption (the text that gets a number and the label), or an empty list for a figure without a caption.</param>
/// <param name="Fallback">For a diagram written inline: the code block to show when the diagram cannot be rendered; otherwise <see langword="null"/>.</param>
/// <param name="SourceName">Name of the source the figure came from.</param>
/// <param name="Line">One-based line number where the figure starts.</param>
internal sealed record FigureBlock(
    PictureRef Picture,
    string Alt,
    IReadOnlyList<IInline> Caption,
    CodeBlock? Fallback,
    string SourceName,
    int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     The copied caption.
    /// </summary>
    private readonly IReadOnlyList<IInline> _caption = ReadOnlyCopy.Of(Caption);

    /// <summary>
    ///     Gets the caption inline content; empty for a figure without a caption.
    /// </summary>
    public IReadOnlyList<IInline> Caption
    {
        get => _caption;
        init => _caption = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the cross-reference label of the figure as written in its attributes (<c>fig:boot</c> for
    ///     <c>{#fig:boot}</c>), or <see langword="null"/> for none.
    /// </summary>
    public string? Label { get; init; }
}

/// <summary>
///     An inline element: a piece of text or formatting inside a heading, paragraph, or similar block.
/// </summary>
internal interface IInline
{
    /// <summary>
    ///     Gets the text a reader would see for this inline, ignoring all formatting.
    /// </summary>
    /// <remarks>
    ///     Used wherever the formatting is irrelevant: heading identifiers, the document title, and the text
    ///     fallbacks for unsupported constructs. A soft or hard break is a single space so that words on either
    ///     side stay separate.
    /// </remarks>
    string PlainText { get; }
}

/// <summary>
///     Plain text.
/// </summary>
/// <param name="Text">The text, with Markdown escapes and entities already resolved.</param>
internal sealed record TextRun(string Text) : IInline
{
    /// <inheritdoc/>
    public string PlainText => Text;
}

/// <summary>
///     Emphasized (italic) content.
/// </summary>
/// <param name="Content">The emphasized inline content.</param>
internal sealed record Emphasis(IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the emphasized inline content.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Strongly emphasized (bold) content.
/// </summary>
/// <param name="Content">The strongly emphasized inline content.</param>
internal sealed record Strong(IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the strongly emphasized inline content.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Content marked as deleted (struck through).
/// </summary>
/// <param name="Content">The struck-through inline content.</param>
internal sealed record Strikethrough(IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the struck-through inline content.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Content raised above the baseline in a smaller size (a superscript, written <c>x^2^</c> in Markdown).
/// </summary>
/// <param name="Content">The raised inline content.</param>
internal sealed record Superscript(IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the raised inline content.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Content lowered below the baseline in a smaller size (a subscript, written <c>H~2~O</c> in Markdown).
/// </summary>
/// <param name="Content">The lowered inline content.</param>
internal sealed record Subscript(IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the lowered inline content.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Content marked with a named character style, written <c>[text]{.class}</c> in Markdown.
/// </summary>
/// <remarks>
///     The class names a style under <c>styles.spans</c> of the theme; the document model does not know whether the theme
///     defines it (layout reports an undefined class and draws the text as it is).
/// </remarks>
/// <param name="ClassName">The class name, without the dot (a letter followed by letters, digits, underscores, and hyphens).</param>
/// <param name="Content">The inline content the style applies to.</param>
internal sealed record Span(string ClassName, IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the inline content the style applies to.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     A short piece of code inside running text.
/// </summary>
/// <param name="Text">The code text exactly as written between the backticks.</param>
internal sealed record CodeSpan(string Text) : IInline
{
    /// <inheritdoc/>
    public string PlainText => Text;
}

/// <summary>
///     A hyperlink to an absolute address.
/// </summary>
/// <param name="Uri">The normalized absolute address (an ASCII string with an <c>http</c>, <c>https</c>, or <c>mailto</c> scheme).</param>
/// <param name="Content">The inline content shown as the link text.</param>
internal sealed record Link(string Uri, IReadOnlyList<IInline> Content) : IInline
{
    /// <summary>
    ///     The copied inline content.
    /// </summary>
    private readonly IReadOnlyList<IInline> _content = ReadOnlyCopy.Of(Content);

    /// <summary>
    ///     Gets the inline content shown as the link text.
    /// </summary>
    public IReadOnlyList<IInline> Content
    {
        get => _content;
        init => _content = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the name of the destination inside the document that the link goes to (<c>source#anchor</c>); the
    ///     <see cref="Uri"/> is then empty. <see langword="null"/> for a link to an address.
    /// </summary>
    public string? Destination { get; init; }

    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     A reference to a footnote: a number in the text and the note itself, which the layout places at the bottom of the
///     page that holds the reference (<c>[^label]</c> with its definition, or the inline note <c>^[text]</c>).
/// </summary>
/// <remarks>
///     The note travels with its reference, so a definition that several references use is a separate note for each of them
///     (Pandoc does the same). The reference has no text of its own: the number is given by the layout, which counts the
///     references in reading order.
/// </remarks>
/// <param name="Label">The label that the author wrote (<c>1</c> for <c>[^1]</c>); empty for an inline note.</param>
/// <param name="Blocks">The content of the note: the blocks of the definition, or the one paragraph of an inline note.</param>
internal sealed record FootnoteRef(string Label, IReadOnlyList<Block> Blocks) : IInline
{
    /// <summary>
    ///     The copied blocks.
    /// </summary>
    private readonly IReadOnlyList<Block> _blocks = ReadOnlyCopy.Of(Blocks);

    /// <summary>
    ///     Gets the content of the note.
    /// </summary>
    public IReadOnlyList<Block> Blocks
    {
        get => _blocks;
        init => _blocks = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the text of the reference as a reader of the running text sees it: none, because the number is not text of
    ///     the author and the note is not part of the sentence.
    /// </summary>
    public string PlainText => string.Empty;
}

/// <summary>
///     A local picture inside running text (<c>text ![x](a.svg) text</c>), drawn on the line.
/// </summary>
/// <param name="Picture">The picture and the size the author asked for (<c>{width=.. height=..}</c> after the image).</param>
/// <param name="Alt">The alternative text for readers who cannot see the picture; empty for a decorative picture.</param>
internal sealed record InlineImage(PictureRef Picture, string Alt) : IInline
{
    /// <inheritdoc/>
    public string PlainText => Alt;
}

/// <summary>
///     TeX math inside running text: <c>$x^2$</c> (inline) or <c>$$x^2$$</c> (display) as the Pandoc rules of
///     <c>tex_math_dollars</c> read it, drawn as vector graphics on the line by the layout.
/// </summary>
/// <remarks>
///     A display equation that stands in a paragraph with other text ends the text before it and starts the text after it
///     (the parser splits the paragraph, so the equation is a <see cref="MathBlock"/>); an <see cref="InlineMath"/> with
///     <see cref="Display"/> only remains where a block cannot be made (a heading, a table cell, a caption, a term, a link),
///     and the layout sets it like inline math there. The layout draws the math wherever it lays inline content out as text
///     lines; it writes <see cref="Source"/> (so nothing the author typed is lost) where the math has a problem and reports it,
///     and the places that only hold plain text (the outline, the document title, an anchor, an alternative text) read
///     <see cref="PlainText"/>, which is the same source, without a report.
/// </remarks>
/// <param name="Tex">The TeX text between the dollar signs, trimmed.</param>
/// <param name="Display">Whether the math was written with two dollar signs on each side.</param>
/// <param name="Source">The math as typed, with its dollar signs (and the <c>{#eq:label}</c> of a labeled display equation), which stands where the math is not drawn.</param>
internal sealed record InlineMath(string Tex, bool Display, string Source) : IInline
{
    /// <summary>
    ///     Gets the label of a display equation (<c>eq:energy</c> for <c>{#eq:energy}</c>), or <see langword="null"/> for none.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    ///     Gets the one-based line in the source where the math starts, or 0 when it is not known.
    /// </summary>
    public int Line { get; init; }

    /// <summary>
    ///     Gets the text a reader sees where the equation is not drawn: the math as typed.
    /// </summary>
    public string PlainText => Source;
}

/// <summary>
///     A display equation on a row of its own, centered, with an equation number when it has a label: <c>$$E=mc^2$$</c> or
///     <c>$$E=mc^2$$ {#eq:energy}</c>.
/// </summary>
/// <param name="Tex">The TeX text between the double dollar signs, trimmed.</param>
/// <param name="Source">The math as typed, with its double dollar signs, which stands where the math cannot be drawn.</param>
/// <param name="SourceName">Name of the source the equation came from.</param>
/// <param name="Line">One-based line number where the equation starts.</param>
internal sealed record MathBlock(string Tex, string Source, string SourceName, int Line) : Block(SourceName, Line)
{
    /// <summary>
    ///     Gets the cross-reference label of the equation as written in its attribute (<c>eq:energy</c> for <c>{#eq:energy}</c>),
    ///     or <see langword="null"/> for an equation without a number.
    /// </summary>
    public string? Label { get; init; }
}

/// <summary>
///     A line break inside a paragraph that the author wrote only to wrap the source; it renders as a space.
/// </summary>
internal sealed record SoftBreak : IInline
{
    /// <inheritdoc/>
    public string PlainText => " ";
}

/// <summary>
///     A line break the author asked for explicitly (two trailing spaces or a backslash); it ends the line.
/// </summary>
internal sealed record HardBreak : IInline
{
    /// <inheritdoc/>
    public string PlainText => " ";
}

/// <summary>
///     Copies a list into a read-only snapshot, so that a model type never shares a list that its producer can change.
/// </summary>
internal static class ReadOnlyCopy
{
    /// <summary>
    ///     Copies a list.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The list to copy. Must not be null.</param>
    /// <returns>A read-only list with the same elements in the same order; later changes to <paramref name="source"/> do not show in it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public static IReadOnlyList<T> Of<T>(IReadOnlyList<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var copy = new T[source.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            copy[index] = source[index];
        }

        return Array.AsReadOnly(copy);
    }
}

/// <summary>
///     Helpers that flatten inline content to text.
/// </summary>
internal static class InlineText
{
    /// <summary>
    ///     Flattens inline content to the plain text a reader would see, ignoring all formatting.
    /// </summary>
    /// <param name="inlines">The inline content to flatten. Must not be null.</param>
    /// <returns>The concatenated <see cref="IInline.PlainText"/> of all inlines, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="inlines"/> is null.</exception>
    public static string ToPlainText(IReadOnlyList<IInline> inlines)
    {
        ArgumentNullException.ThrowIfNull(inlines);

        return string.Concat(inlines.Select(inline => inline.PlainText));
    }

    /// <summary>
    ///     Flattens inline content to the text that names something (a title, an outline entry, an alternative description):
    ///     the plain text without the break hints of the author (a zero-width space, a soft hyphen), which a name must not
    ///     hold.
    /// </summary>
    /// <param name="inlines">The inline content to flatten. Must not be null.</param>
    /// <returns>The plain text without U+200B and U+00AD.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="inlines"/> is null.</exception>
    public static string ToTitleText(IReadOnlyList<IInline> inlines) =>
        Layout.LineBreaker.RemoveBreakHints(ToPlainText(inlines));

    /// <summary>
    ///     Tells whether inline content holds TeX math anywhere, also inside emphasis, a span, or a link.
    /// </summary>
    /// <remarks>
    ///     The plain text of math (<see cref="InlineMath.Source"/>, the math as typed) is the text of the places that are only
    ///     text (the outline, the document title, an anchor); the places that lay inline content out as text lines draw the
    ///     math, and ask this first so that content without math keeps the plain text path.
    /// </remarks>
    /// <param name="inlines">The inline content. Must not be null.</param>
    /// <returns><see langword="true"/> when an <see cref="InlineMath"/> is in the content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="inlines"/> is null.</exception>
    public static bool ContainsMath(IReadOnlyList<IInline> inlines)
    {
        ArgumentNullException.ThrowIfNull(inlines);

        return inlines.Any(inline => inline switch
        {
            InlineMath => true,
            Emphasis emphasis => ContainsMath(emphasis.Content),
            Strong strong => ContainsMath(strong.Content),
            Strikethrough strike => ContainsMath(strike.Content),
            Superscript superscript => ContainsMath(superscript.Content),
            Subscript subscript => ContainsMath(subscript.Content),
            Span span => ContainsMath(span.Content),
            Link link => ContainsMath(link.Content),
            _ => false
        });
    }
}

/// <summary>
///     What a cross-reference label names: the prefix of the label (<c>fig</c>, <c>tbl</c>, <c>sec</c>, <c>eq</c>,
///     <c>lst</c>) in the syntax of pandoc-crossref.
/// </summary>
internal enum LabelKind
{
    /// <summary>A figure (<c>fig:</c>).</summary>
    Figure,

    /// <summary>A table (<c>tbl:</c>).</summary>
    Table,

    /// <summary>A section or appendix (<c>sec:</c>).</summary>
    Section,

    /// <summary>A numbered equation (<c>eq:</c>).</summary>
    Equation,

    /// <summary>A code listing (<c>lst:</c>).</summary>
    Listing
}

/// <summary>
///     One reference of a cross-reference: <c>@fig:boot</c> or one entry of <c>[@fig:a; @fig:b]</c>.
/// </summary>
/// <param name="Kind">What the label names.</param>
/// <param name="Name">The label without its prefix (<c>boot</c> for <c>@fig:boot</c>).</param>
/// <param name="Capitalize">Whether the prefix was written with a capital letter (<c>@Fig:boot</c>), so that the words of the prefix start with one.</param>
/// <param name="SuppressPrefix">Whether the prefix is left out (<c>[-@fig:boot]</c>) and only the number is written.</param>
/// <param name="Prefix">The prefix that replaces the one of the theme (<c>[Panel @fig:boot]</c>), or <see langword="null"/> for the prefix of the theme.</param>
/// <param name="Page">Whether the page of the target is written too (<c>[@fig:boot, page]</c>).</param>
internal sealed record ReferenceItem(LabelKind Kind, string Name, bool Capitalize, bool SuppressPrefix, string? Prefix, bool Page);

/// <summary>
///     A numbered cross-reference in the text (<c>@fig:boot</c>, <c>[@tbl:a; @tbl:b]</c>): the layout replaces it by linked
///     text such as "Figure 3" once it knows the numbers.
/// </summary>
/// <param name="Items">The references, in the order written; at least one.</param>
/// <param name="Text">The reference as written, which stands for it where the layout is not available (a heading identifier).</param>
internal sealed record CrossReference(IReadOnlyList<ReferenceItem> Items, string Text) : IInline
{
    /// <summary>
    ///     The copied references.
    /// </summary>
    private readonly IReadOnlyList<ReferenceItem> _items = ReadOnlyCopy.Of(Items);

    /// <summary>
    ///     Gets the references, in the order written.
    /// </summary>
    public IReadOnlyList<ReferenceItem> Items
    {
        get => _items;
        init => _items = ReadOnlyCopy.Of(value);
    }

    /// <summary>
    ///     Gets the text as written; the layout writes the number and the prefix instead.
    /// </summary>
    public string PlainText => Text;
}
