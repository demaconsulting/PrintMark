using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Shared helpers for the layout tests: short ways to build documents and to read the boxes of a layout, so that
///     each test shows only what it is about.
/// </summary>
internal static class LayoutTestSupport
{
    /// <summary>
    ///     The name of the source that test documents claim to come from.
    /// </summary>
    public const string Source = "test.md";

    /// <summary>
    ///     Creates the default theme for US Letter.
    /// </summary>
    /// <returns>The theme.</returns>
    public static Theme DefaultTheme() => BuiltInTheme.Create(PageSize.Letter);

    /// <summary>
    ///     Creates a document from blocks.
    /// </summary>
    /// <param name="blocks">The blocks in order.</param>
    /// <returns>The document.</returns>
    public static Document Doc(params Block[] blocks) => new([Source], blocks);

    /// <summary>
    ///     Creates a paragraph of plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The source line, to tell paragraphs apart in diagnostics.</param>
    /// <returns>The paragraph.</returns>
    public static Paragraph Para(string text, int line = 1) => new([new TextRun(text)], Source, line);

    /// <summary>
    ///     Creates a paragraph from inlines.
    /// </summary>
    /// <param name="content">The inline content.</param>
    /// <returns>The paragraph.</returns>
    public static Paragraph ParaOf(params IInline[] content) => new(content, Source, 1);

    /// <summary>
    ///     Creates a heading of plain text.
    /// </summary>
    /// <param name="level">The level, 1 through 6.</param>
    /// <param name="text">The heading text.</param>
    /// <returns>The heading.</returns>
    public static Heading Head(int level, string text) => new(level, [new TextRun(text)], string.Empty, Source, 1);

    /// <summary>
    ///     Creates a list whose items are paragraphs of plain text.
    /// </summary>
    /// <param name="ordered">Whether the list is numbered.</param>
    /// <param name="tight">Whether the list is tight.</param>
    /// <param name="items">The text of the items.</param>
    /// <returns>The list.</returns>
    public static ListBlock ListOf(bool ordered, bool tight, params string[] items) =>
        new(ordered, 1, tight, items.Select(text => Item(Para(text))).ToArray(), Source, 1);

    /// <summary>
    ///     Creates a list item from blocks.
    /// </summary>
    /// <param name="blocks">The blocks of the item.</param>
    /// <returns>The item.</returns>
    public static ListItem Item(params Block[] blocks) => new(blocks, Source, 1);

    /// <summary>
    ///     Creates a quotation from blocks.
    /// </summary>
    /// <param name="blocks">The blocks of the quotation.</param>
    /// <returns>The quotation.</returns>
    public static BlockQuote Quote(params Block[] blocks) => new(blocks, Source, 1);

    /// <summary>
    ///     Creates a block of code.
    /// </summary>
    /// <param name="text">The code, lines joined by line feeds.</param>
    /// <returns>The code block.</returns>
    public static CodeBlock Code(string text) => new(text, null, Source, 1);

    /// <summary>
    ///     Creates a horizontal rule.
    /// </summary>
    /// <returns>The rule.</returns>
    public static ThematicBreak Rule() => new(Source, 1);

    /// <summary>
    ///     Creates text of a given number of words, deterministic and with words of varying length.
    /// </summary>
    /// <param name="count">The number of words.</param>
    /// <returns>The words separated by single spaces.</returns>
    public static string Words(int count)
    {
        string[] vocabulary = ["alpha", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel", "india", "kilo"];
        return string.Join(' ', Enumerable.Range(0, count).Select(i => vocabulary[(i * 7) % vocabulary.Length]));
    }

    /// <summary>
    ///     Lists the content text (not header or footer) of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The content lines in reading order.</returns>
    public static List<PlacedText> ContentOf(Page page) =>
        page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Content).ToList();

    /// <summary>
    ///     Gets the text of every content line of a layout, page by page, in reading order.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The text of each content line.</returns>
    public static IReadOnlyList<string> ContentLines(PageLayout layout) =>
        layout.Pages.SelectMany(ContentOf).Select(text => text.Text).ToList();

    /// <summary>
    ///     Lays out a document with the default theme and fonts and the title "Test".
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The layout.</returns>
    public static PageLayout Paginate(Document document) =>
        Paginator.Paginate(document, DefaultTheme(), FontLibrary.Default, "Test");

    /// <summary>
    ///     Creates a style for measuring and breaking text in tests, in the body face at 11 points.
    /// </summary>
    /// <param name="bold">Whether to use the bold face.</param>
    /// <param name="link">The link element of the style, or <see langword="null"/>.</param>
    /// <returns>The style.</returns>
    public static RunStyle Style(bool bold = false, StructureNode? link = null) =>
        new(FontLibrary.Default.Resolve("Liberation Sans", bold, false), 11, new Rgb(0, 0, 0), false, false, null, link);

    /// <summary>
    ///     Creates a text item in a style.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The style; the plain style when omitted.</param>
    /// <returns>The item.</returns>
    public static TextItem Run(string text, RunStyle? style = null) => new(text, style ?? Style());

    /// <summary>
    ///     Measures text in the plain test style.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The width in points.</returns>
    public static double Width(string text) => Style().Face.Measure(text, 11);
}
