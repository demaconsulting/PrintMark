using System.Collections.Frozen;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A whole Markdown document in the form every later stage consumes: an ordered list of blocks, independent of
///     Markdown syntax and of PDF output.
/// </summary>
/// <remarks>
///     <para>
///         The model exists so that parsing, layout, and rendering never see each other's types: the parser fills it,
///         layout reads it, and later steps (tables, images, a table of contents, code highlighting) extend it with
///         new block and inline kinds without touching the stages that do not need them.
///     </para>
///     <para>
///         All model types are immutable and safe to share between threads. Collections are exposed as read-only
///         lists; the producer must not modify a list after handing it to a model type.
///     </para>
/// </remarks>
/// <param name="SourceNames">Names of the sources the document was built from, in the order supplied.</param>
/// <param name="Blocks">The top-level blocks of all sources, in reading order.</param>
internal sealed record Document(IReadOnlyList<string> SourceNames, IReadOnlyList<Block> Blocks);

/// <summary>
///     A block-level element of a document (a heading, paragraph, list, and so on).
/// </summary>
/// <remarks>
///     Every block remembers the source and line it came from so that later stages can report problems at the text
///     that caused them. The <see cref="Attributes"/> bag is reserved for later steps (identifiers, classes, and
///     layout hints from theme files and attribute syntax); nothing reads it yet.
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
    ///     Gets the extension attributes of the block; empty unless a later step sets them.
    /// </summary>
    public IReadOnlyDictionary<string, string> Attributes { get; init; } = NoAttributes;
}

/// <summary>
///     A heading of level 1 (most important) to 6.
/// </summary>
/// <param name="Level">Heading level, 1 through 6, as written in the source (the visual level).</param>
/// <param name="Content">The inline content of the heading.</param>
/// <param name="Id">
///     Identifier derived from the heading text, unique within the document, so that later steps can link to the
///     heading; may be empty when the text contains no letters or digits.
/// </param>
/// <param name="SourceName">Name of the source the heading came from.</param>
/// <param name="Line">One-based line number of the heading.</param>
internal sealed record Heading(
    int Level,
    IReadOnlyList<IInline> Content,
    string Id,
    string SourceName,
    int Line) : Block(SourceName, Line);

/// <summary>
///     A paragraph of running text.
/// </summary>
/// <param name="Content">The inline content of the paragraph.</param>
/// <param name="SourceName">Name of the source the paragraph came from.</param>
/// <param name="Line">One-based line number where the paragraph starts.</param>
internal sealed record Paragraph(
    IReadOnlyList<IInline> Content,
    string SourceName,
    int Line) : Block(SourceName, Line);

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
    int Line) : Block(SourceName, Line);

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
    int Line) : Block(SourceName, Line);

/// <summary>
///     A quotation set apart from the surrounding text; may contain any blocks.
/// </summary>
/// <param name="Blocks">The blocks of the quotation, in order.</param>
/// <param name="SourceName">Name of the source the quotation came from.</param>
/// <param name="Line">One-based line number where the quotation starts.</param>
internal sealed record BlockQuote(
    IReadOnlyList<Block> Blocks,
    string SourceName,
    int Line) : Block(SourceName, Line);

/// <summary>
///     A block of preformatted code (fenced or indented).
/// </summary>
/// <param name="Text">The code lines joined by line feeds, without a trailing line feed.</param>
/// <param name="Language">The language named after the opening fence, or <see langword="null"/> when none was given.</param>
/// <param name="SourceName">Name of the source the code came from.</param>
/// <param name="Line">One-based line number where the code block starts.</param>
internal sealed record CodeBlock(
    string Text,
    string? Language,
    string SourceName,
    int Line) : Block(SourceName, Line);

/// <summary>
///     A horizontal rule separating parts of the document.
/// </summary>
/// <param name="SourceName">Name of the source the rule came from.</param>
/// <param name="Line">One-based line number of the rule.</param>
internal sealed record ThematicBreak(string SourceName, int Line) : Block(SourceName, Line);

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
    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Strongly emphasized (bold) content.
/// </summary>
/// <param name="Content">The strongly emphasized inline content.</param>
internal sealed record Strong(IReadOnlyList<IInline> Content) : IInline
{
    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
}

/// <summary>
///     Content marked as deleted (struck through).
/// </summary>
/// <param name="Content">The struck-through inline content.</param>
internal sealed record Strikethrough(IReadOnlyList<IInline> Content) : IInline
{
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
    /// <inheritdoc/>
    public string PlainText => InlineText.ToPlainText(Content);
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
}
