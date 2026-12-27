using System.Collections.Immutable;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The keys that one place of a theme file accepts: a place in the YAML tree plus its keys.
/// </summary>
/// <remarks>
///     <para>
///         A place is written as a path of segments joined with <c>.</c>; the root of the file is the empty path. A segment
///         is a plain key name, or one of these forms:
///     </para>
///     <list type="bullet">
///         <item><description><c>*</c>: any name that the author chooses (a font family, a page template, a span class, or an admonition kind).</description></item>
///         <item><description><c>name[]</c>: each item of the list that <c>name</c> holds (the items are maps).</description></item>
///         <item><description><c>(a|b)</c>: one of the alternatives; the place exists once for each alternative.</description></item>
///         <item><description><c>{custom}</c>: a style name that is not one of the fixed style names.</description></item>
///         <item><description><c>segment?</c>: the segment may be absent (a cell may sit in a row or directly in its header or footer).</description></item>
///     </list>
///     <para>
///         Every other key at the place is reported as unknown; a key that starts with <c>x-</c> is free everywhere and is
///         not part of any set. The sets are data only: <see cref="ThemeBinder"/> reads its keys from them, so the table
///         cannot drift from the keys that the binder accepts.
///     </para>
/// </remarks>
/// <param name="Path">The place in the tree, in the form described above.</param>
/// <param name="Keys">The keys that the place accepts, in the order that the help names them.</param>
/// <param name="Kind">
///     The <c>kind</c> of the layer that a place in a page layer needs (a place inside a layer carries the kind of the layer
///     that holds it); <see langword="null"/> for a place outside the layers or one that every kind has.
/// </param>
/// <param name="Ignored">
///     The accepted keys that the binder only reports as a feature of a later release (their value is ignored); the
///     default value means none.
/// </param>
/// <param name="Open">Whether any other key is accepted too (the open set of custom style names), so that no key is unknown here.</param>
internal sealed record ThemeKeySet(
    string Path,
    ImmutableArray<string> Keys,
    string? Kind = null,
    ImmutableArray<string> Ignored = default,
    bool Open = false)
{
    /// <summary>
    ///     Gets a value that tells whether a key is accepted only to report that it belongs to a later release.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key is one of <see cref="Ignored"/>.</returns>
    public bool IsIgnored(string key) => !Ignored.IsDefaultOrEmpty && Ignored.Contains(key);
}

/// <summary>
///     The table of the keys that a theme file accepts, by place: the single list that <see cref="ThemeBinder"/> checks
///     every map of a theme against.
/// </summary>
/// <remarks>
///     <para>
///         Each place that the binder checks has one set (see <see cref="ThemeKeySet"/> for the path grammar), and
///         <see cref="All"/> lists them. A binder that needs the keys of a place takes the set from here instead of writing
///         the keys again, so the table and the binder cannot disagree; the tests of the table bind a theme that has every
///         key of each set and a made-up key, and expect the made-up key to be the only one reported.
///     </para>
///     <para>
///         The names of the fixed styles are constants here too, so that the switch that reads the <c>styles</c> section
///         and the set of style names use the same words.
///     </para>
/// </remarks>
internal static class ThemeKeys
{
    /// <summary>
    ///     The name of the body style.
    /// </summary>
    public const string StyleBody = "body";

    /// <summary>
    ///     The name of the code block style.
    /// </summary>
    public const string StyleCode = "code";

    /// <summary>
    ///     The name of the block quotation style.
    /// </summary>
    public const string StyleQuote = "quote";

    /// <summary>
    ///     The name of the list style.
    /// </summary>
    public const string StyleList = "list";

    /// <summary>
    ///     The name of the thematic break style.
    /// </summary>
    public const string StyleRule = "rule";

    /// <summary>
    ///     The name of the link style.
    /// </summary>
    public const string StyleLink = "link";

    /// <summary>
    ///     The name of the table style.
    /// </summary>
    public const string StyleTable = "table";

    /// <summary>
    ///     The name of the caption style.
    /// </summary>
    public const string StyleCaption = "caption";

    /// <summary>
    ///     The name of the admonition styles.
    /// </summary>
    public const string StyleAdmonitions = "admonitions";

    /// <summary>
    ///     The name of the inline code style.
    /// </summary>
    public const string StyleInlineCode = "inline-code";

    /// <summary>
    ///     The name of the character styles.
    /// </summary>
    public const string StyleSpans = "spans";

    /// <summary>
    ///     The name of the figure style.
    /// </summary>
    public const string StyleFigure = "figure";

    /// <summary>
    ///     The name of the definition list style.
    /// </summary>
    public const string StyleDefinitions = "definitions";

    /// <summary>
    ///     The name of the style of the table of contents title.
    /// </summary>
    public const string StyleTocTitle = "toc-title";

    /// <summary>
    ///     The name of the style of the title of the revision history.
    /// </summary>
    public const string StyleRevisionsTitle = "revisions-title";

    /// <summary>
    ///     The name of the style of the title of the signatories part.
    /// </summary>
    public const string StyleSignatoriesTitle = "signatories-title";

    /// <summary>
    ///     The name of the style of the title of every list of figures and list of tables.
    /// </summary>
    public const string StyleListTitle = "list-title";

    /// <summary>
    ///     The name of the style of the title of a list of figures.
    /// </summary>
    public const string StyleListOfFiguresTitle = "list-of-figures-title";

    /// <summary>
    ///     The name of the style of the title of a list of tables.
    /// </summary>
    public const string StyleListOfTablesTitle = "list-of-tables-title";

    /// <summary>
    ///     The names of the six heading styles, in level order.
    /// </summary>
    public static readonly ImmutableArray<string> HeadingNames = ["h1", "h2", "h3", "h4", "h5", "h6"];

    /// <summary>
    ///     The names of the styles of the titles of the generated parts other than the table of contents (which has
    ///     <c>toc-title</c>): the revision history, the signatories, and the lists of figures and tables, in the order in
    ///     which the binder reads them (each name falls back to one that is read before it).
    /// </summary>
    public static readonly ImmutableArray<string> TitleStyleNames =
        [StyleListTitle, StyleListOfFiguresTitle, StyleListOfTablesTitle, StyleRevisionsTitle, StyleSignatoriesTitle];

    /// <summary>
    ///     The names of the table-of-contents styles: the title and one for each of the six levels.
    /// </summary>
    public static readonly ImmutableArray<string> TocStyleNames = [StyleTocTitle, "toc-1", "toc-2", "toc-3", "toc-4", "toc-5", "toc-6"];

    /// <summary>
    ///     The kinds of layers that a page template may have.
    /// </summary>
    public static readonly ImmutableArray<string> LayerKinds = ["rect", "image", "text", "rule", "watermark", "signatories"];

    /// <summary>
    ///     The place of the <c>styles</c> section: at the root of the theme or inside a page template.
    /// </summary>
    private const string Styles = "(styles|page-templates.*.styles)";

    /// <summary>
    ///     The place of the header or footer of a page template.
    /// </summary>
    private const string SlotPlace = "page-templates.*.(header|footer)";

    /// <summary>
    ///     The place of a cell of a header or footer: in a row, or directly in the header or footer.
    /// </summary>
    private const string CellPlace = SlotPlace + ".(all|odd|even|first)?.(left|center|right)";

    /// <summary>
    ///     The place of one layer of a page template.
    /// </summary>
    private const string LayerPlace = "page-templates.*.layers[]";

    /// <summary>
    ///     The keys of a text style: font, size, color, line height, weight, bold, and italic.
    /// </summary>
    private static readonly ImmutableArray<string> TextKeys = ["font", "size", "color", "line-height", "weight", "bold", "italic"];

    /// <summary>
    ///     The keys of a block style: the text keys plus spacing, alignment, page-start, and letter keys.
    /// </summary>
    private static readonly ImmutableArray<string> BlockKeys =
        [.. TextKeys, "space-before", "space-after", "align", "keep-with-next", "start", "letter-spacing", "text-transform", "font-variant", "small-caps-size", "keep-space-at-top"];

    /// <summary>
    ///     The keys that every kind of layer has.
    /// </summary>
    private static readonly ImmutableArray<string> LayerCommonKeys = ["id", "kind", "box", "z", "on", "when", "enabled", "opacity"];

    /// <summary>
    ///     The keys of the root of a theme file.
    /// </summary>
    public static readonly ThemeKeySet Root = new(
        string.Empty,
        ["printmark-theme", "extends", "name", "palette", "fonts", "constants", "typography", "heading-numbers", "navigation", "signatories", "revisions", "styles", "defaults", "page-templates", "footnotes", "cross-references"]);

    /// <summary>
    ///     The keys of one font family: the faces, one key for each weight and slant (see <see cref="FontWeight.FaceSlots"/>).
    /// </summary>
    public static readonly ThemeKeySet Fonts = new("fonts.*", [.. FontWeight.FaceSlots.Select(slot => slot.Key)]);

    /// <summary>
    ///     The keys of the <c>typography</c> section.
    /// </summary>
    public static readonly ThemeKeySet Typography = new(
        "typography",
        ["kerning", "justify", "widows", "orphans", "script-scale", "superscript-rise", "subscript-drop", "break-tokens", "fallback-fonts"]);

    /// <summary>
    ///     The keys of the <c>heading-numbers</c> section.
    /// </summary>
    public static readonly ThemeKeySet HeadingNumbers = new("heading-numbers", ["format", "depth", "enabled", "gap", "suffix", "appendix"]);

    /// <summary>
    ///     The keys of the <c>heading-numbers.appendix</c> section.
    /// </summary>
    public static readonly ThemeKeySet HeadingNumbersAppendix = new("heading-numbers.appendix", ["prefix", "style"]);

    /// <summary>
    ///     The keys of the <c>navigation</c> section.
    /// </summary>
    public static readonly ThemeKeySet Navigation = new("navigation", ["bookmarks", "toc"]);

    /// <summary>
    ///     The keys of the <c>navigation.bookmarks</c> section.
    /// </summary>
    public static readonly ThemeKeySet Bookmarks = new("navigation.bookmarks", ["enabled", "depth", "open-depth"]);

    /// <summary>
    ///     The keys of the <c>navigation.toc</c> section.
    /// </summary>
    public static readonly ThemeKeySet Toc = new(
        "navigation.toc",
        ["depth", "leader", "indent", "page-gap", "title", "page-numbers", "connector", "number-gap"]);

    /// <summary>
    ///     The keys of the leader of the table of contents.
    /// </summary>
    public static readonly ThemeKeySet TocLeader = new("navigation.toc.leader", ["glyph", "spacing"]);

    /// <summary>
    ///     The keys of the connector of the table of contents.
    /// </summary>
    public static readonly ThemeKeySet TocConnector = new("navigation.toc.connector", ["glyph", "color", "levels", "style", "width", "length"]);

    /// <summary>
    ///     The keys of the <c>signatories</c> section.
    /// </summary>
    public static readonly ThemeKeySet Signatories = new(
        "signatories",
        [
            "title", "groups", "columns", "column-headers", "row-height", "group-heading-style", "group-headings", "empty-style", "line", "repeat-headings", "anchors",
            "signature-fields", "layout", "rows", "empty-rows", "row-style", "signer-gap", "row-gap", "empty-text", "continued-marker", "continuation-template"
        ]);

    /// <summary>
    ///     The keys of the placement of the empty text of the signatories.
    /// </summary>
    public static readonly ThemeKeySet EmptyText = new("signatories.empty-text", ["align", "inset", "columns"]);

    /// <summary>
    ///     The keys of the inset of the empty text of the signatories, written as a map.
    /// </summary>
    public static readonly ThemeKeySet EmptyTextInset = new("signatories.empty-text.inset", ["left", "right"]);

    /// <summary>
    ///     The keys of one signatory group.
    /// </summary>
    public static readonly ThemeKeySet SignatoryGroup = new("signatories.groups[]", ["id", "key", "heading", "empty", "show-empty", "show-heading"]);

    /// <summary>
    ///     The keys of one column of the signatories or of the revisions.
    /// </summary>
    public static readonly ThemeKeySet Columns = new("(signatories|revisions).columns[]", ["field", "header", "width", "align"]);

    /// <summary>
    ///     The keys of the signature line of the signatories.
    /// </summary>
    public static readonly ThemeKeySet SignatoryLine = new("signatories.line", ["color", "width", "inset", "bottom-gap", "style", "length", "drop"]);

    /// <summary>
    ///     The keys of the anchors of the signature fields.
    /// </summary>
    public static readonly ThemeKeySet Anchors = new("signatories.anchors", ["enabled", "signature", "date", "color", "size", "offset-x", "offset-y"]);

    /// <summary>
    ///     The keys of the signature fields.
    /// </summary>
    public static readonly ThemeKeySet SignatureFields = new("signatories.signature-fields", ["enabled", "name", "height"]);

    /// <summary>
    ///     The keys of the <c>revisions</c> section.
    /// </summary>
    public static readonly ThemeKeySet Revisions = new("revisions", ["title", "key", "columns", "empty", "newest-first"]);

    /// <summary>
    ///     The names that the <c>styles</c> section knows: the fixed styles; any other name is a custom style, so the set is open.
    /// </summary>
    public static readonly ThemeKeySet StyleNames = new(
        Styles,
        [
            StyleBody, StyleCode, StyleQuote, StyleList, StyleRule, StyleLink, StyleTable, StyleCaption, StyleAdmonitions,
            StyleInlineCode, StyleSpans, StyleFigure, StyleDefinitions, .. HeadingNames, .. TocStyleNames, .. TitleStyleNames
        ],
        Open: true);

    /// <summary>
    ///     The keys of a block style: the body, a heading, the table of contents title, or a custom style.
    /// </summary>
    public static readonly ThemeKeySet Block = new(
        Styles + ".(body|h1|h2|h3|h4|h5|h6|toc-title|{custom})",
        BlockKeys);

    /// <summary>
    ///     The keys of a style of one level of the table of contents: a block style with an indent.
    /// </summary>
    public static readonly ThemeKeySet TocBlock = new(
        Styles + ".(toc-1|toc-2|toc-3|toc-4|toc-5|toc-6)",
        [.. BlockKeys, "indent"]);

    /// <summary>
    ///     The keys of a table style.
    /// </summary>
    public static readonly ThemeKeySet Table = new(
        Styles + ".table",
        [
            .. TextKeys,
            "header-fill", "header-color", "header-bold", "header-size", "stripe-fill", "border-color", "border-width",
            "outer-border-width", "outer-border-color", "header-rule-width", "header-rule-color", "borders", "padding", "width",
            "valign", "stripe-start", "space-before", "space-after", "repeat-header", "caption", "number", "label", "text-transform", "letter-spacing", "font-variant", "small-caps-size", "break-tokens",
            "header-align", "align"
        ]);

    /// <summary>
    ///     The keys of a figure style.
    /// </summary>
    public static readonly ThemeKeySet Figure = new(
        Styles + ".figure",
        ["align", "max-height", "caption", "number", "label", "space-before", "space-after", "dpi", "max-pixel-width"]);

    /// <summary>
    ///     The keys of a caption style: the block keys without the page-start and keep keys, plus the bold label.
    /// </summary>
    public static readonly ThemeKeySet Caption = new(
        Styles + ".caption",
        [.. BlockKeys.Where(key => key is not ("start" or "keep-with-next" or "keep-space-at-top")), "label-bold"]);

    /// <summary>
    ///     The keys that the block reader accepts for a caption, which is wider than <see cref="Caption"/> (the caption
    ///     check reports the three keys that a caption never uses before the block reader sees them). It is the same place
    ///     as <see cref="Caption"/> and so not part of <see cref="All"/>; the tests probe it by name as the second check
    ///     that the binder makes of a caption.
    /// </summary>
    internal static readonly ThemeKeySet CaptionBlock = Block with { Path = Caption.Path, Keys = [.. BlockKeys, "label-bold"] };

    /// <summary>
    ///     The keys of a code block style.
    /// </summary>
    public static readonly ThemeKeySet Code = new(
        Styles + ".code",
        [.. TextKeys, "background", "padding", "space-before", "space-after", "tokens", "highlight", "line-number-color", "number", "label"]);

    /// <summary>
    ///     The keys of the syntax colors of a code block style: one for each kind of token.
    /// </summary>
    public static readonly ThemeKeySet CodeTokens = new(
        Styles + ".code.tokens",
        ["keyword", "type", "string", "comment", "number", "preprocessor", "property", "tag", "variable", "punctuation"]);

    /// <summary>
    ///     The keys of the style of one kind of admonition.
    /// </summary>
    public static readonly ThemeKeySet Admonition = new(Styles + ".admonitions.*", ["fill", "border", "bar", "title", "title-color"]);

    /// <summary>
    ///     The keys of the block quotation style.
    /// </summary>
    public static readonly ThemeKeySet Quote = new(
        Styles + ".quote",
        ["color", "bar-color", "bar-width", "indent", "space-before", "space-after"]);

    /// <summary>
    ///     The keys of the list style.
    /// </summary>
    public static readonly ThemeKeySet List = new(
        Styles + ".list",
        ["indent", "bullets", "item-spacing", "loose-item-spacing", "space-before", "space-after", "line-height", "task-unchecked", "task-checked", "task-color"]);

    /// <summary>
    ///     The keys of the definition list style.
    /// </summary>
    public static readonly ThemeKeySet Definitions = new(
        Styles + ".definitions",
        ["term", "indent", "term-gap", "item-spacing", "space-before", "space-after"]);

    /// <summary>
    ///     The keys of the style of the terms of a definition list: the text keys of a block style.
    /// </summary>
    public static readonly ThemeKeySet DefinitionTerm = new(
        Styles + ".definitions.term",
        [.. TextKeys, "letter-spacing", "text-transform", "font-variant", "small-caps-size"]);

    /// <summary>
    ///     The keys of the <c>footnotes</c> section.
    /// </summary>
    public static readonly ThemeKeySet Footnotes = new(
        "footnotes",
        ["numbering", "reference", "text", "label", "rule", "gap", "max-height"]);

    /// <summary>
    ///     The keys of the number of a footnote in the text.
    /// </summary>
    public static readonly ThemeKeySet FootnoteReference = new("footnotes.reference", ["scale", "rise", "color", "bold", "link"]);

    /// <summary>
    ///     The keys of the text of the notes: the text keys of a block style and the indent of the notes.
    /// </summary>
    public static readonly ThemeKeySet FootnoteText = new(
        "footnotes.text",
        [.. TextKeys, "letter-spacing", "text-transform", "font-variant", "small-caps-size", "indent"]);

    /// <summary>
    ///     The keys of the number in front of a note.
    /// </summary>
    public static readonly ThemeKeySet FootnoteLabel = new("footnotes.label", ["format", "scale", "rise", "gap"]);

    /// <summary>
    ///     The keys of the rule above the notes of a page.
    /// </summary>
    public static readonly ThemeKeySet FootnoteRule = new("footnotes.rule", ["color", "width", "length", "space-before", "space-after"]);

    /// <summary>
    ///     The keys of the <c>cross-references</c> section.
    /// </summary>
    public static readonly ThemeKeySet CrossReferences = new(
        "cross-references",
        ["prefixes", "link", "ranges", "delimiter", "range-delimiter", "page", "color", "underline"]);

    /// <summary>
    ///     The keys of the prefixes of cross-references: one for each kind of label.
    /// </summary>
    public static readonly ThemeKeySet CrossReferencePrefixes = new("cross-references.prefixes", ["fig", "tbl", "sec", "eq", "lst", "app"]);

    /// <summary>
    ///     The keys of the prefix words of one kind of label.
    /// </summary>
    public static readonly ThemeKeySet CrossReferencePrefix = new("cross-references.prefixes.(fig|tbl|sec|eq|lst|app)", ["singular", "plural"]);

    /// <summary>
    ///     The keys of the inline code style.
    /// </summary>
    public static readonly ThemeKeySet InlineCode = new(Styles + ".inline-code", ["font", "size", "scale", "color", "background", "break-tokens"]);

    /// <summary>
    ///     The keys of one character style (a span class).
    /// </summary>
    public static readonly ThemeKeySet Span = new(
        Styles + ".spans.*",
        ["font", "size", "weight", "bold", "italic", "color", "background", "text-transform", "letter-spacing", "font-variant", "small-caps-size"]);

    /// <summary>
    ///     The keys of the thematic break style.
    /// </summary>
    public static readonly ThemeKeySet Rule = new(Styles + ".rule", ["color", "thickness", "space-before", "space-after"]);

    /// <summary>
    ///     The keys of the link style.
    /// </summary>
    public static readonly ThemeKeySet Link = new(Styles + ".link", ["color", "underline"]);

    /// <summary>
    ///     The keys of the <c>defaults</c> section.
    /// </summary>
    public static readonly ThemeKeySet Defaults = new("defaults", ["parts", "blank-template"]);

    /// <summary>
    ///     The keys of the <c>defaults.parts</c> section: the page template of each kind of part.
    /// </summary>
    public static readonly ThemeKeySet DefaultsParts = new("defaults.parts", ["content", "cover", "back-cover", "toc"]);

    /// <summary>
    ///     The keys of one page template.
    /// </summary>
    public static readonly ThemeKeySet Template = new(
        "page-templates.*",
        ["inherits", "size", "orientation", "margins", "style", "header-distance", "footer-distance", "content", "header", "footer", "background", "styles", "layers"]);

    /// <summary>
    ///     The keys of the size of a page template.
    /// </summary>
    public static readonly ThemeKeySet Size = new("page-templates.*.size", ["width", "height"]);

    /// <summary>
    ///     The keys of the margins of a page template.
    /// </summary>
    public static readonly ThemeKeySet Margins = new("page-templates.*.margins", ["top", "right", "bottom", "left", "gutter", "mirror"]);

    /// <summary>
    ///     The keys of the content placement of a page template; <c>columns</c> is read but reported as a later feature.
    /// </summary>
    public static readonly ThemeKeySet Content = new("page-templates.*.content", ["valign", "columns"], Ignored: ["columns"]);

    /// <summary>
    ///     The keys of the background of a page template.
    /// </summary>
    public static readonly ThemeKeySet Background = new("page-templates.*.background", ["color", "image", "fit", "focus", "opacity"]);

    /// <summary>
    ///     The keys of the focus of the background image of a page template.
    /// </summary>
    public static readonly ThemeKeySet BackgroundFocus = new("page-templates.*.background.focus", ["x", "y"]);

    /// <summary>
    ///     The keys of a header or footer: its style, rule, the vertical alignment of its cells, and the rows and cells.
    /// </summary>
    public static readonly ThemeKeySet Slot = new(
        SlotPlace,
        ["style", "rule", "valign", "inset", "all", "odd", "even", "first", "left", "center", "right"]);

    /// <summary>
    ///     The keys of the inset of a header or footer, written as a map.
    /// </summary>
    public static readonly ThemeKeySet SlotInset = new(SlotPlace + ".inset", ["left", "right"]);

    /// <summary>
    ///     The keys of a header or footer row: the three cells and the vertical alignment of the cells of the row.
    /// </summary>
    public static readonly ThemeKeySet Row = new(SlotPlace + ".(all|odd|even|first)", ["left", "center", "right", "valign"]);

    /// <summary>
    ///     The keys of one cell of a header or footer row.
    /// </summary>
    public static readonly ThemeKeySet Cell = new(CellPlace, ["text", "style", "box", "rule", "valign", "align"]);

    /// <summary>
    ///     The keys of the badge box behind the text of a cell.
    /// </summary>
    public static readonly ThemeKeySet CellBox = new(CellPlace + ".box", ["background", "padding", "min-width", "width", "height", "radius"]);

    /// <summary>
    ///     The keys of the rule of a cell.
    /// </summary>
    public static readonly ThemeKeySet CellRule = new(CellPlace + ".rule", ["style", "color", "thickness", "gap", "offset"]);

    /// <summary>
    ///     The keys of the rule of a header or footer: those of a cell rule plus the gap to the content.
    /// </summary>
    public static readonly ThemeKeySet SlotRule = new(
        SlotPlace + ".rule",
        ["style", "color", "thickness", "gap", "offset", "content-gap"]);

    /// <summary>
    ///     The keys of the box of a layer.
    /// </summary>
    public static readonly ThemeKeySet LayerBox = new(
        LayerPlace + ".box",
        ["of", "left", "right", "top", "bottom", "width", "height", "min-height", "max-height", "inset", "anchor", "x", "y"]);

    /// <summary>
    ///     The keys of a <c>top</c> of a layer box that is placed below another layer.
    /// </summary>
    public static readonly ThemeKeySet LayerBoxTop = new(LayerPlace + ".box.top", ["below", "gap"]);

    /// <summary>
    ///     The keys of a <c>bottom</c> of a layer box that is placed above another layer.
    /// </summary>
    public static readonly ThemeKeySet LayerBoxBottom = new(LayerPlace + ".box.bottom", ["above", "gap"]);

    /// <summary>
    ///     The keys of the outline of a rect layer.
    /// </summary>
    public static readonly ThemeKeySet LayerStroke = new(LayerPlace + ".stroke", ["color", "width"], "rect");

    /// <summary>
    ///     The keys of the border of a signatories layer.
    /// </summary>
    public static readonly ThemeKeySet LayerBorder = new(LayerPlace + ".border", ["color", "width"], "signatories");

    /// <summary>
    ///     The keys of the focus of an image layer.
    /// </summary>
    public static readonly ThemeKeySet LayerFocus = new(LayerPlace + ".focus", ["x", "y"], "image");

    /// <summary>
    ///     The keys of one entry of the <c>text</c> of a text layer, written as a map.
    /// </summary>
    public static readonly ThemeKeySet LayerTextEntry = new(LayerPlace + ".text[]", ["text", "style", "align"], "text");

    /// <summary>
    ///     The keys of a rect layer.
    /// </summary>
    public static readonly ThemeKeySet LayerRect = new(LayerPlace, [.. LayerCommonKeys, "fill", "stroke", "radius"], "rect");

    /// <summary>
    ///     The keys of an image layer.
    /// </summary>
    public static readonly ThemeKeySet LayerImage = new(LayerPlace, [.. LayerCommonKeys, "src", "fit", "focus", "rotate"], "image");

    /// <summary>
    ///     The keys of a text layer.
    /// </summary>
    public static readonly ThemeKeySet LayerText = new(
        LayerPlace,
        [.. LayerCommonKeys, "text", "style", "align", "valign", "gap", "background", "padding", "rotate", "artifact", "radius"],
        "text");

    /// <summary>
    ///     The keys of a rule layer.
    /// </summary>
    public static readonly ThemeKeySet LayerRule = new(LayerPlace, [.. LayerCommonKeys, "style", "color", "thickness", "gap"], "rule");

    /// <summary>
    ///     The keys of a watermark layer: those of an image layer and of a text layer.
    /// </summary>
    public static readonly ThemeKeySet LayerWatermark = new(
        LayerPlace,
        [.. LayerCommonKeys, "src", "fit", "focus", "text", "style", "align", "valign", "gap", "background", "padding", "rotate", "artifact", "radius"],
        "watermark");

    /// <summary>
    ///     The keys of a signatories layer.
    /// </summary>
    public static readonly ThemeKeySet LayerSignatories = new(
        LayerPlace,
        [.. LayerCommonKeys, "groups", "columns", "title", "title-style", "anchors", "padding", "border", "layout", "rows", "empty-rows", "continuation-template", "continuation-title", "continuation-title-position", "continuation-border"],
        "signatories");

    /// <summary>
    ///     Every set of the table, one for each place that the binder checks the keys of.
    /// </summary>
    public static readonly ImmutableArray<ThemeKeySet> All =
    [
        Root, Fonts, Typography, HeadingNumbers, Navigation, Bookmarks, Toc, TocLeader, TocConnector,
        Signatories, EmptyText, EmptyTextInset, SignatoryGroup, Columns, SignatoryLine, Anchors, SignatureFields, Revisions,
        StyleNames, Block, TocBlock, Table, Figure, Caption, Code, CodeTokens, Admonition, Quote, List, InlineCode, Span, Rule, Link, Definitions, DefinitionTerm,
        Defaults, DefaultsParts,
        Template, Size, Margins, Content, Background, BackgroundFocus,
        Slot, SlotInset, Row, Cell, CellBox, CellRule, SlotRule,
        LayerBox, LayerBoxTop, LayerBoxBottom, LayerStroke, LayerBorder, LayerFocus, LayerTextEntry,
        LayerRect, LayerImage, LayerText, LayerRule, LayerWatermark, LayerSignatories,
        Footnotes, FootnoteReference, FootnoteText, FootnoteLabel, FootnoteRule, HeadingNumbersAppendix,
        CrossReferences, CrossReferencePrefixes, CrossReferencePrefix
    ];

    /// <summary>
    ///     Gets the keys of a layer of a kind: the keys of every layer plus those of the kind.
    /// </summary>
    /// <param name="kind">The kind of the layer; one of <see cref="LayerKinds"/>.</param>
    /// <returns>The set; a kind that is none of the others (the watermark) gets the keys of a watermark.</returns>
    public static ThemeKeySet Layer(string kind) => kind switch
    {
        "rect" => LayerRect,
        "image" => LayerImage,
        "text" => LayerText,
        "rule" => LayerRule,
        "signatories" => LayerSignatories,
        _ => LayerWatermark
    };
}
