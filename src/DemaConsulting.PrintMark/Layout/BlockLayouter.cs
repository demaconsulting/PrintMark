using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Turns the blocks of a document into rows: lines of text, panels, bars, and rules with their sizes, spacing, and
///     the rules for where a page may break, without knowing where the pages end.
/// </summary>
/// <remarks>
///     <para>
///         The layouter exists to hold everything that depends on what a block is (how a list is indented and marked,
///         how a quotation is set apart, how code is wrapped, how headings are numbered) in one place that can be
///         tested without pages. Its output is a flat list of <see cref="FlowRow"/> values in reading order, each already
///         positioned horizontally; the paginator only has to place them vertically.
///     </para>
///     <para>
///         Spacing follows the usual rule that the space between two blocks is the larger of the space below the first
///         and the space above the second, not their sum. Lines are measured with the bundled fonts, and characters
///         that a font cannot show are replaced by a question mark and reported once per distinct character.
///     </para>
///     <para>
///         Thread safety: an instance holds the state of one layout run and must not be used by several threads at the
///         same time; create one instance per document. The theme and font library are shared read-only.
///     </para>
/// </remarks>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     Space in points between a list marker and the text of its item.
    /// </summary>
    private const double MarkerGap = 4;

    /// <summary>
    ///     The narrowest width in points that nested content is given, so that very deep nesting cannot leave no room
    ///     for text at all.
    /// </summary>
    private const double MinimumWidth = 36;

    /// <summary>
    ///     Distance between tab stops in code, in characters.
    /// </summary>
    private const int TabWidth = 4;

    /// <summary>
    ///     The theme that provides all styles and the page geometry.
    /// </summary>
    private Theme _theme;

    /// <summary>
    ///     The fonts used to measure text.
    /// </summary>
    private readonly FontLibrary _fonts;

    /// <summary>
    ///     The images that figures draw.
    /// </summary>
    private readonly ImageLibrary _images;

    /// <summary>
    ///     The token of the compilation, checked at the start of every block.
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    ///     The height of the content area that a figure is limited by, in points.
    /// </summary>
    private double _contentHeight;

    /// <summary>
    ///     The rows produced so far.
    /// </summary>
    private readonly List<FlowRow> _rows = [];

    /// <summary>
    ///     The diagnostics produced so far.
    /// </summary>
    private readonly List<Diagnostic> _diagnostics = [];

    /// <summary>
    ///     The characters already reported as not showable, so that each is reported once.
    /// </summary>
    private readonly HashSet<int> _reported = [];

    /// <summary>
    ///     The section number counters by heading depth, used when headings are numbered.
    /// </summary>
    private readonly int[] _counters = new int[6];

    /// <summary>
    ///     The space below the previous block, which combines with the space above the next one.
    /// </summary>
    private double _pending;

    /// <summary>
    ///     Whether the headings of the part being laid out take section numbers (when numbering is on at all).
    /// </summary>
    private bool _numbered = true;

    /// <summary>
    ///     The written levels of the headings that are open in the outline, outermost first.
    /// </summary>
    private readonly List<int> _outline = [];

    /// <summary>
    ///     The number of headings without an anchor so far, which names the destinations of such headings.
    /// </summary>
    private int _anonymousHeadings;
    /// <summary>
    ///     Where content is placed: left edge, width, and the context it appears in.
    /// </summary>
    /// <param name="X">Distance of the left edge from the left edge of the content area.</param>
    /// <param name="Width">Available width.</param>
    /// <param name="Tight">Whether the content is in an item of a tight list, which asks for compact spacing.</param>
    /// <param name="TextColor">Color that replaces the body text color (inside a quotation), or <see langword="null"/>.</param>
    /// <param name="ListDepth">Number of enclosing lists, which selects the bullet.</param>
    private sealed record Frame(double X, double Width, bool Tight, Rgb? TextColor, int ListDepth);

    /// <summary>
    ///     Initializes a new instance of the <see cref="BlockLayouter"/> class.
    /// </summary>
    /// <param name="theme">The theme that styles the blocks. Must not be null.</param>
    /// <param name="fonts">The fonts to measure with. Must not be null.</param>
    /// <param name="images">The images that figures draw, or <see langword="null"/> for none (every figure then falls back to text).</param>
    /// <param name="cancellationToken">The token of the compilation; the layout stops at the next block once it is cancelled.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="theme"/> or <paramref name="fonts"/> is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown, by the layout methods, when <paramref name="cancellationToken"/> is cancelled.</exception>
    public BlockLayouter(Theme theme, FontLibrary fonts, ImageLibrary? images = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(fonts);

        _theme = theme;
        _fonts = fonts;
        _images = images ?? ImageLibrary.None;
        _cancellationToken = cancellationToken;
    }

    /// <summary>
    ///     Gets the diagnostics found by the layout so far (characters that could not be shown, unsupported blocks).
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>
    ///     Lays out all blocks of a document.
    /// </summary>
    /// <param name="document">The document. Must not be null.</param>
    /// <returns>The rows in reading order; empty for an empty document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    public IReadOnlyList<FlowRow> Layout(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);

        // Start from a clean state so that an instance describes exactly one run
        Reset();
        return Continue(document, _theme.Page.ContentWidth);
    }

    /// <summary>
    ///     Switches to another theme for the parts that follow (the theme of a page template that has its own styles).
    /// </summary>
    /// <param name="theme">The theme. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="theme"/> is null.</exception>
    public void UseTheme(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _theme = theme;
    }

    /// <summary>
    ///     Forgets everything that was laid out: the rows, diagnostics, section, table, figure, and listing numbers, the
    ///     destination counters, the reported unknown styles and span classes, and the outline.
    /// </summary>
    /// <param name="keepLabels">
    ///     Whether the labels of the cross-references registered so far (and the page labels) are kept as the earlier ones, so
    ///     that a reference that looks ahead resolves in the next run; the default forgets them.
    /// </param>
    public void Reset(bool keepLabels = false)
    {
        _rows.Clear();
        _diagnostics.Clear();
        _reported.Clear();
        Array.Clear(_counters);
        _tableNumber = 0;
        _figureNumber = 0;
        _tableDestinations = 0;
        _figureDestinations = 0;
        _equationNumber = 0;
        _equationDestinations = 0;
        _listingNumber = 0;
        _reportedStyles.Clear();
        _reportedSpans.Clear();
        _emptyColumnsReported = false;
        _pending = 0;
        _outline.Clear();
        _anonymousHeadings = 0;
        ResetNotes();
        ResetAppendices();
        ResetReferences(keepLabels);
        _pageBreaks.Clear();
    }

    /// <summary>
    ///     Lays out the blocks of a document after what was laid out before, continuing the section numbers, the outline,
    ///     and the diagnostics: the way the parts of one document are laid out one after the other.
    /// </summary>
    /// <param name="document">The document (or the part of it). Must not be null.</param>
    /// <param name="contentWidth">The width of the content frame in points.</param>
    /// <param name="numbered">Whether the headings of this part take section numbers when numbering is on.</param>
    /// <param name="contentHeight">The height of the content area of the pages in points, which limits the height of a figure; <see langword="null"/> for the content height of the page setup of the theme.</param>
    /// <param name="appendix">Whether all headings of this part are appendices (<c>appendix: true</c>), lettered A, B, C when numbering is on.</param>
    /// <returns>The rows of this document only, in reading order; empty for an empty document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    public IReadOnlyList<FlowRow> Continue(Document document, double contentWidth, bool numbered = true, double? contentHeight = null, bool appendix = false)
    {
        ArgumentNullException.ThrowIfNull(document);

        // The space below the last block of the previous part must not leak into the first block of this one
        _rows.Clear();
        _pending = 0;
        _pageBreaks.Clear();
        _numbered = numbered;
        BeginAppendices(appendix, document.SourceNames.Count > 0 ? document.SourceNames[0] : null);
        _contentHeight = contentHeight ?? _theme.Page.ContentHeight;
        BeginNotes(contentWidth);
        try
        {
            LayoutBlocks(document.Blocks, new Frame(0, contentWidth, false, null, 0), null);
            ApplyPageBreaks();
        }
        finally
        {
            _numbered = true;
            _appendixMode = false;
        }

        return _rows.ToArray();
    }

    /// <summary>
    ///     Replaces the characters that neither a face nor the fallback chain can show by a question mark and reports each
    ///     distinct character once.
    /// </summary>
    /// <remarks>
    ///     The paginator uses the same method for the header and footer text, so that one character is reported once
    ///     for the whole document. A symbol that only another face of the fallback chain has (a check mark, an arrow, an
    ///     emoji) stays in the text and is drawn with that face, so it is not reported.
    /// </remarks>
    /// <param name="face">The face the text is drawn with. Must not be null.</param>
    /// <param name="text">The text. Must not be null.</param>
    /// <param name="source">The source the text came from, or <see langword="null"/> when it applies to the document.</param>
    /// <param name="line">The line the text came from, or <see langword="null"/>.</param>
    /// <returns>The text with the characters that no face has replaced.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="face"/> or <paramref name="text"/> is null.</exception>
    public string MakeShowable(FontFace face, string text, string? source, int? line)
    {
        ArgumentNullException.ThrowIfNull(face);

        var missing = new List<int>();
        var result = face.MakeShowable(text, missing);

        // Report each distinct character once, at the first place it was found (Warning, like any other change of what the
        // author wrote; a strict build makes it an error)
        foreach (var codePoint in missing.Distinct().Where(candidate => !_reported.Contains(candidate)).ToList())
        {
            _reported.Add(codePoint);
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.MissingGlyph,
                MissingGlyphMessage(codePoint),
                source,
                line));
        }

        return result;
    }

    /// <summary>
    ///     Words the message about a character that no font has. A character of a script that fonts commonly cover (CJK,
    ///     Hangul, Thai, Devanagari, Arabic, and so on) gets the suggestions to name a theme font that has it (the output
    ///     stays the same on every machine) and, with installed fonts off, to turn them on. When the host gave fallback fonts
    ///     the message names them too (the fonts of the compilation), and the advice names the host route as well.
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value of the character.</param>
    /// <returns>The message.</returns>
    private string MissingGlyphMessage(int codePoint)
    {
        var name = $"U+{codePoint.ToString("X4", CultureInfo.InvariantCulture)}";
        var theme = (_fonts.HasThemeFallbackFonts, _fonts.HasHostFallbackFonts) switch
        {
            (true, true) => " or the fallback fonts of the theme and of the compilation",
            (true, false) => " or the fallback fonts of the theme",
            (false, true) => " or the fallback fonts of the compilation",
            _ => string.Empty
        };
        if (_fonts.UsesSystemFonts)
        {
            return $"The character {name} is not in any of the bundled fonts{theme} or of the installed fonts that may be embedded, and was replaced by '?'.";
        }

        var message = $"The character {name} is not in any of the bundled fonts{theme} and was replaced by '?'.";
        var themeAdvice = _fonts.HasThemeFallbackFonts || _fonts.HasHostFallbackFonts ? "add a font that has it to" : "name a font that has it in";

        // The host route is named only when the host uses it, so that a message without host fonts reads as it always did
        var hostAdvice = _fonts.HasHostFallbackFonts ? " or to 'CompileOptions.FallbackFonts'" : string.Empty;
        var origin = _fonts.HasHostFallbackFonts ? "the font is read from the theme or given by the host" : "the font is read from the theme";
        return SystemFonts.ScriptOf(codePoint) is { } script
            ? $"{message} It is {script} text: {themeAdvice} 'typography.fallback-fonts' of the theme{hostAdvice} ({origin}, so the output is the same on every machine), "
                + "or use --system-fonts (CompileOptions.UseSystemFonts) to draw it with an installed font; "
                + "the output then depends on the fonts installed on the machine that builds the document."
            : message;
    }

    /// <summary>
    ///     Creates the frame of nested content: the given frame moved in from the left by an indent, as far as that
    ///     leaves the minimum width.
    /// </summary>
    /// <remarks>
    ///     The right edge of the new frame is always the right edge of the given frame, so that however deep content is
    ///     nested it stays inside the content area; when the indent would leave less than the minimum width, the indent
    ///     is reduced instead of moving the frame past the edge.
    /// </remarks>
    /// <param name="frame">The enclosing frame.</param>
    /// <param name="indent">The wanted indent in points.</param>
    /// <param name="tight">Whether the nested content is in an item of a tight list.</param>
    /// <param name="textColor">The text color of the nested content, or <see langword="null"/>.</param>
    /// <param name="listDepth">The number of enclosing lists of the nested content.</param>
    /// <param name="appliedIndent">The indent that was applied, which is less than wanted at extreme nesting depth.</param>
    /// <returns>The frame of the nested content.</returns>
    private static Frame Indent(
        Frame frame,
        double indent,
        bool tight,
        Rgb? textColor,
        int listDepth,
        out double appliedIndent)
    {
        appliedIndent = Math.Clamp(indent, 0, Math.Max(frame.Width - MinimumWidth, 0));
        return new Frame(frame.X + appliedIndent, frame.Width - appliedIndent, tight, textColor, listDepth);
    }

    /// <summary>
    ///     Lays out a sequence of sibling blocks.
    /// </summary>
    /// <param name="blocks">The blocks in order.</param>
    /// <param name="frame">Where the blocks are placed.</param>
    /// <param name="parent">The structure element that contains the blocks, or <see langword="null"/> for the document.</param>
    private void LayoutBlocks(IReadOnlyList<Block> blocks, Frame frame, StructureNode? parent)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            // A block boundary: a part of thousands of blocks, or of many diagrams, stops at the next block once cancelled
            _cancellationToken.ThrowIfCancellationRequested();

            // Inside a tight list item, blocks are separated by the compact item spacing instead of paragraph spacing
            if (i > 0 && frame.Tight)
            {
                _pending = Math.Max(_pending, _theme.List.TightItemSpacing);
            }

            switch (blocks[i])
            {
                case Heading heading:
                    LayoutHeading(heading, frame, parent);
                    break;
                case Paragraph paragraph:
                    LayoutParagraph(paragraph, frame, parent);
                    break;
                case ListBlock list:
                    LayoutList(list, frame, parent);
                    break;
                case DefinitionList definitions:
                    LayoutDefinitionList(definitions, frame, parent);
                    break;
                case BlockQuote quote:
                    LayoutQuote(quote, frame, parent);
                    break;
                case CodeBlock code:
                    LayoutCode(code, frame, parent);
                    break;
                case Admonition box:
                    LayoutAdmonition(box, frame, parent);
                    break;
                case ThematicBreak:
                    LayoutRule(frame);
                    break;
                case PageBreak:
                    LayoutPageBreak();
                    break;
                case TableBlock table:
                    LayoutTable(table, frame, parent);
                    break;
                case FigureBlock figure:
                    LayoutFigure(figure, frame, parent);
                    break;
                case MathBlock math:
                    LayoutMathBlock(math, frame, parent);
                    break;
                default:
                    // A block kind that layout does not know must not fail the document: skip it and say so
                    _diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning,
                        DiagnosticCodes.UnsupportedConstruct,
                        $"A block of kind '{blocks[i].GetType().Name}' cannot be laid out and was skipped.",
                        blocks[i].SourceName,
                        blocks[i].Line));
                    break;
            }
        }
    }

    /// <summary>
    ///     Lays out a heading, with its section number when headings are numbered.
    /// </summary>
    /// <param name="heading">The heading.</param>
    /// <param name="frame">Where the heading is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutHeading(Heading heading, Frame frame, StructureNode? parent)
    {
        var level = Math.Clamp(heading.Level, 1, _theme.Headings.Count);
        var style = heading.TitleStyle is { } titleStyleName ? _theme.GetTitleStyle(titleStyleName) : _theme.GetHeading(level);
        var depth = NextOutlineDepth(level);
        var node = new StructureNode(StructureKind.Heading, parent, heading.Level, outlineLevel: depth);
        var run = CreateRunStyle(style.Text, frame.TextColor);

        var items = new List<IInlineItem>();

        // The number is part of the heading text, so that it is read and extracted with the heading; with a number gap it
        // stands in a column of its own in front of the first line of the title (a row item of the same heading element)
        var number = heading.Numbered ? NextHeadingNumber(depth, heading) : null;
        NumberColumn? column = null;
        if (number is not null)
        {
            if (_theme.HeadingNumbers.Gap is { } gaps)
            {
                column = new NumberColumn(number.Text, run, Math.Max(gaps.For(depth), run.Measure(number.Text + " ")));
            }
            else
            {
                items.Add(new TextItem(number.Text + " ", run));
            }
        }

        Flatten(heading.Content, run, node, heading, items);

        // The page furniture can show the current section, so a level-1 heading is marked on its first row
        var plain = string.Join(' ', PlainOf(heading.Content).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var mark = new HeadingMark(heading.Level, plain, number?.Text);

        // Every heading is a place that links and bookmarks can go to
        var destination = heading.Destination is { Length: > 0 } named ? named : $"heading-{++_anonymousHeadings}";
        if (number is not null)
        {
            RecordNumberedHeading(heading, destination, number, depth);
        }

        RegisterHeadingLabel(heading, destination, number, depth, plain);

        var nav = new NavMark(NavKind.Heading, destination, number?.Text ?? string.Empty, plain, depth, number?.IsAppendix ?? false, heading.Listed)
        {
            // A title with math is drawn with its math in the table of contents; the plain text above stays what the outline shows
            Content = InlineText.ContainsMath(heading.Content) ? heading.Content : null,
            Origin = heading
        };
        AppendText(node, items, style, frame, style.SpaceBefore, style.SpaceAfter, style.KeepWithNext ?? true, mark, style.StartsPage, style.StartSide, nav, column);
    }

    /// <summary>
    ///     The number of a heading in a column of its own (<c>heading-numbers.gap</c>): the title starts one gap after the
    ///     start of the number and its lines hang there.
    /// </summary>
    /// <param name="Text">The number such as <c>2.1</c>.</param>
    /// <param name="Run">How the number looks: the style of the heading.</param>
    /// <param name="Gap">
    ///     The distance in points from the start of the number to the start of the title; never less than the number and a
    ///     space need.
    /// </param>
    private sealed record NumberColumn(string Text, RunStyle Run, double Gap);

    /// <summary>
    ///     Lays out a paragraph.
    /// </summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="frame">Where the paragraph is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutParagraph(Paragraph paragraph, Frame frame, StructureNode? parent)
    {
        var style = _theme.Body;

        // The paragraphs of list items may have a line height of their own
        if (frame.ListDepth > 0 && _theme.List.LineHeight is { } listLineHeight)
        {
            style = style with { Text = style.Text with { LineHeight = listLineHeight } };
        }

        var node = new StructureNode(StructureKind.Paragraph, parent);
        var run = CreateRunStyle(style.Text, frame.TextColor);

        // The context of the paragraph is restored afterwards: a footnote reference lays its note out, with paragraphs, while
        // the text of the paragraph that holds the reference is still being flattened
        var items = new List<IInlineItem>();
        var outer = _inline;
        _inline = new InlineContext(frame, style.Text.LineHeight * style.Text.Size);
        try
        {
            Flatten(paragraph.Content, run, node, paragraph, items);
        }
        finally
        {
            _inline = outer;
        }

        // In a tight list the item spacing alone separates paragraphs from their neighbors
        var before = frame.Tight ? 0 : style.SpaceBefore;
        var after = frame.Tight ? 0 : style.SpaceAfter;
        AppendText(node, items, style, frame, before, after, style.KeepWithNext ?? false);
    }

    /// <summary>
    ///     Lays out a list: a marker for each item and the item content indented beside it.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="frame">Where the list is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutList(ListBlock list, Frame frame, StructureNode? parent)
    {
        var style = _theme.List;
        var listNode = new StructureNode(StructureKind.List, parent);
        var bodyText = _theme.Body.Text;
        var face = _fonts.Resolve(bodyText.Family, bodyText.Weight, false);
        var markerStyle = new RunStyle(face, bodyText.Size, frame.TextColor ?? bodyText.Color, false, false, null, null, TextTransform.None, bodyText.LetterSpacing);

        // An outermost list is set apart from its neighbors; a nested list is spaced by the item that holds it
        if (frame.ListDepth == 0)
        {
            _pending = Math.Max(_pending, style.SpaceBefore);
        }

        // Prepare all markers first: the widest one decides how far the content is indented. A task shows its box in place
        // of the bullet or number; the box is drawn with whichever bundled face has it (the body face has none)
        var markers = new string[list.Items.Count];
        for (var i = 0; i < markers.Length; i++)
        {
            var marker = list.Items[i].Task switch
            {
                TaskState.Checked => style.TaskChecked,
                TaskState.Unchecked => style.TaskUnchecked,
                _ => list.Ordered
                    ? FormatListMarker(list, list.StartNumber + i)
                    : style.Bullets[frame.ListDepth % style.Bullets.Count]
            };
            markers[i] = MakeShowable(face, marker, list.SourceName, list.Line);
        }

        var widest = 0.0;
        foreach (var marker in markers)
        {
            widest = Math.Max(widest, markerStyle.Measure(marker));
        }

        var indent = Math.Max(style.Indent, widest + MarkerGap);

        for (var i = 0; i < list.Items.Count; i++)
        {
            if (i > 0)
            {
                _pending = Math.Max(_pending, list.Tight ? style.TightItemSpacing : style.LooseItemSpacing);
            }

            // The boxes of tasks may have a color of their own
            var itemMarker = list.Items[i].Task != TaskState.None && style.TaskColor is { } taskColor
                ? markerStyle with { Color = taskColor }
                : markerStyle;
            LayoutListItem(list.Items[i], markers[i], listNode, frame, indent, list.Tight, itemMarker);
        }

        if (frame.ListDepth == 0)
        {
            _pending = Math.Max(_pending, style.SpaceAfter);
        }
    }

    /// <summary>
    ///     Lays out one list item and puts its marker beside its first row.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="marker">The marker text.</param>
    /// <param name="listNode">The structure element of the list.</param>
    /// <param name="frame">The frame of the list.</param>
    /// <param name="indent">How far the content is indented from the left edge of the list.</param>
    /// <param name="tight">Whether the list is tight.</param>
    /// <param name="markerStyle">How the marker looks.</param>
    private void LayoutListItem(
        ListItem item,
        string marker,
        StructureNode listNode,
        Frame frame,
        double indent,
        bool tight,
        RunStyle markerStyle)
    {
        var itemNode = new StructureNode(StructureKind.ListItem, listNode);
        var labelNode = new StructureNode(StructureKind.Label, itemNode);
        var bodyNode = new StructureNode(StructureKind.ListBody, itemNode);
        var itemFrame = Indent(frame, indent, tight, frame.TextColor, frame.ListDepth + 1, out var appliedIndent);

        var start = _rows.Count;
        LayoutBlocks(item.Blocks, itemFrame, bodyNode);

        // An item without content still shows its marker, on a row of its own
        var lineHeight = (_theme.List.LineHeight ?? _theme.Body.Text.LineHeight) * markerStyle.Size;
        if (_rows.Count == start)
        {
            _rows.Add(new FlowRow(_pending, lineHeight, [], false, 0, 1));
            _pending = 0;
        }

        // Place the marker, right-aligned in the indent, on the baseline of the first line of the item
        var first = _rows[start];
        var firstText = first.Items.OfType<RowText>().FirstOrDefault();
        var top = firstText?.Top ?? 0;
        var height = firstText?.Height ?? first.Height;
        var baseline = firstText?.Baseline ?? markerStyle.Face.BaselineOffset(markerStyle.Size, height);

        var width = markerStyle.Measure(marker);
        var line = new TextLine([new LineSegment(marker, markerStyle, width)], width, 0);
        // When deep nesting has used up the indent, the marker stays at the left edge of the frame instead of leaving it
        var markerX = Math.Max(frame.X + appliedIndent - MarkerGap - width, frame.X);
        var markerItem = new RowText(markerX, top, height, baseline, line, labelNode);
        _rows[start] = first with { Items = [markerItem, .. first.Items] };
    }

    /// <summary>
    ///     Lays out a quotation: its blocks indented, with a bar along their left side.
    /// </summary>
    /// <param name="quote">The quotation.</param>
    /// <param name="frame">Where the quotation is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutQuote(BlockQuote quote, Frame frame, StructureNode? parent)
    {
        var style = _theme.Quote;
        var node = new StructureNode(StructureKind.BlockQuote, parent);
        _pending = Math.Max(_pending, style.SpaceBefore);

        var inner = Indent(frame, style.Indent, false, style.TextColor, frame.ListDepth, out _);
        var start = _rows.Count;
        LayoutBlocks(quote.Blocks, inner, node);

        // The bar runs along every row of the quotation and joins the rows, so that it is one line down the left side
        for (var i = start; i < _rows.Count; i++)
        {
            var bar = new RowFill(frame.X, style.BarWidth, style.BarColor, JoinsPrevious: i > start);
            _rows[i] = _rows[i] with { Items = [bar, .. _rows[i].Items] };
        }

        _pending = Math.Max(_pending, style.SpaceAfter);
    }

    /// <summary>
    ///     Lays out a horizontal rule.
    /// </summary>
    /// <param name="frame">Where the rule is placed.</param>
    private void LayoutRule(Frame frame)
    {
        var style = _theme.Rule;
        IRowItem[] items = [new RowRule(frame.X, frame.Width, style.Color)];
        _rows.Add(new FlowRow(Math.Max(_pending, style.SpaceBefore), style.Thickness, items, false, 0, 1));
        _pending = style.SpaceAfter;
    }

    /// <summary>
    ///     Breaks the items of a text block into lines and adds one row per line.
    /// </summary>
    /// <param name="node">The structure element of the block.</param>
    /// <param name="items">The inline content as flat items.</param>
    /// <param name="style">The style of the block.</param>
    /// <param name="frame">Where the block is placed.</param>
    /// <param name="before">Space above the block.</param>
    /// <param name="after">Space below the block.</param>
    /// <param name="keepWithNext">Whether the block must stay on the page of the block that follows it.</param>
    /// <param name="mark">The heading mark of the first row, or <see langword="null"/>.</param>
    /// <param name="startsPage">Whether the block always starts a new page.</param>
    /// <param name="startSide">The side that the page of the block must be on, or <see langword="null"/>.</param>
    /// <param name="nav">The destination that starts at the first row, or <see langword="null"/>.</param>
    /// <param name="column">
    ///     The number of a heading in a column of its own, or <see langword="null"/> for none: the text is broken in the
    ///     width after the column and its lines start there, and the number is placed on the first row.
    /// </param>
    /// <param name="anchor">The name of a destination that is not listed in the contents and starts at the first row (a labeled listing), or <see langword="null"/>.</param>
    private void AppendText(
        StructureNode node,
        List<IInlineItem> items,
        BlockStyle style,
        Frame frame,
        double before,
        double after,
        bool keepWithNext,
        HeadingMark? mark = null,
        bool startsPage = false,
        PageSide? startSide = null,
        NavMark? nav = null,
        NumberColumn? column = null,
        string? anchor = null)
    {
        // The column never takes so much of the frame that less than the minimum width is left for the text
        var columnWidth = column is null ? 0 : Math.Clamp(column.Gap, 0, Math.Max(frame.Width - MinimumWidth, 0));
        var textFrame = column is null ? frame : frame with { X = frame.X + columnWidth, Width = frame.Width - columnWidth };
        var lines = LineBreaker.Break(FitPictures(items, textFrame.Width), textFrame.Width, style.Alignment == TextAlignment.Justify);
        if (lines.Count == 0)
        {
            // A numbered heading without a title still shows its number
            if (column is null)
            {
                return;
            }

            lines = [new TextLine([], 0, 0)];
        }

        var text = style.Text;
        var face = _fonts.Resolve(text.Family, text.Weight, text.Italic);
        var lineHeight = text.LineHeight * text.Size;
        var baseline = face.BaselineOffset(text.Size, lineHeight);

        for (var i = 0; i < lines.Count; i++)
        {
            var x = textFrame.X + AlignmentOffset(style.Alignment, textFrame.Width, lines[i].JustifiedWidth);

            // A numbered heading without a title has only its number on the first row
            IRowItem[] rowItems = column is not null && lines[i].Segments.Count == 0 ? [] : [new RowText(x, 0, lineHeight, baseline, lines[i], node)];

            // A line with inline pictures is cut into pieces of text and the pictures; the row grows for a tall picture
            var grow = 0.0;
            var growDown = 0.0;
            if (lines[i].Segments.Any(segment => segment.Picture is not null))
            {
                rowItems = ImageLineItems(lines[i], x, lineHeight, baseline, node, out grow, out growDown);
            }

            if (column is not null && i == 0)
            {
                var numberWidth = column.Run.Measure(column.Text);
                var numberLine = new TextLine([new LineSegment(column.Text, column.Run, numberWidth)], numberWidth, 0);
                // The number stands on the baseline of the first line, which a tall equation of the title has moved down
                rowItems = [new RowText(frame.X, grow, lineHeight, baseline, numberLine, node), .. rowItems];
            }

            _rows.Add(new FlowRow(i == 0 ? Math.Max(_pending, before) : 0, lineHeight + grow + growDown, rowItems, keepWithNext, i, lines.Count)
            {
                Mark = i == 0 ? mark : null,
                Nav = i == 0 ? nav : null,
                Anchors = i == 0 && anchor is not null ? [anchor] : null,
                StartsPage = i == 0 && startsPage,
                StartSide = i == 0 ? startSide : null,
                TopSpace = i == 0 && style.KeepSpaceAtTop ? before : 0
            });
        }

        _pending = after;
    }

    /// <summary>
    ///     Flattens inline content into text items and forced breaks, applying the formatting of each inline.
    /// </summary>
    /// <param name="inlines">The inline content.</param>
    /// <param name="style">The style in effect.</param>
    /// <param name="parent">The structure element that contains links found in the content.</param>
    /// <param name="block">The block the content belongs to, for diagnostics.</param>
    /// <param name="items">The list that receives the items.</param>
    private void Flatten(
        IReadOnlyList<IInline> inlines,
        RunStyle style,
        StructureNode parent,
        Block block,
        List<IInlineItem> items)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case TextRun text:
                    AddText(text.Text, style, block, items);
                    break;
                case Emphasis emphasis:
                    // Emphasis inside italic text turns back to upright, as in print
                    Flatten(
                        emphasis.Content,
                        style with { Face = _fonts.Resolve(style.Face.Family, style.Face.Weight, !style.Face.Italic) },
                        parent,
                        block,
                        items);
                    break;
                case Strong strong:
                    Flatten(
                        strong.Content,
                        style with { Face = _fonts.Resolve(style.Face.Family, FontWeight.Strong(style.Face.Weight), style.Face.Italic) },
                        parent,
                        block,
                        items);
                    break;
                case Strikethrough strike:
                    Flatten(strike.Content, style with { Strikethrough = true }, parent, block, items);
                    break;
                case Superscript superscript:
                    // Smaller text raised from the baseline; the rise follows the size of the text around it
                    Flatten(
                        superscript.Content,
                        style with
                        {
                            Size = style.Size * _theme.Typography.ScriptScale,
                            Rise = style.Rise + (style.Size * _theme.Typography.SuperscriptRise)
                        },
                        parent,
                        block,
                        items);
                    break;
                case Subscript subscript:
                    Flatten(
                        subscript.Content,
                        style with
                        {
                            Size = style.Size * _theme.Typography.ScriptScale,
                            Rise = style.Rise - (style.Size * _theme.Typography.SubscriptDrop)
                        },
                        parent,
                        block,
                        items);
                    break;
                case Span span:
                    // A class the theme does not define is reported once and the content is drawn as it is
                    Flatten(
                        span.Content,
                        _theme.Spans.TryGetValue(span.ClassName, out var spanStyle) ? ApplySpan(_fonts, style, spanStyle) : ReportUnknownSpan(span.ClassName, style, block.SourceName, block.Line),
                        parent,
                        block,
                        items);
                    break;
                case CodeSpan code:
                    // Inline code uses the code family at a scaled size (or at the absolute size of the theme), keeping
                    // the weight class (regular or bold, so that the code family is never asked for a weight it lacks)
                    // and the slant around it
                    AddText(
                        code.Text,
                        style with
                        {
                            Face = _fonts.Resolve(_theme.InlineCode.Family, FontWeight.Class(style.Face.Weight), style.Face.Italic),
                            Size = _theme.InlineCode.Size ?? style.Size * _theme.InlineCode.SizeScale,
                            Color = _theme.InlineCode.Color ?? style.Color,
                            Background = _theme.InlineCode.Background ?? style.Background,
                            BreakTokens = _theme.InlineCode.BreakTokens
                        },
                        block,
                        items);
                    break;
                case Link link:
                    // One element per link, shared by all its runs, so that a link over several lines stays one link
                    var linkNode = new StructureNode(StructureKind.Link, parent, 0, link.Uri.Length == 0 ? null : link.Uri, dest: link.Destination);
                    Flatten(
                        link.Content,
                        style with { Color = _theme.Link.Color, Underline = _theme.Link.Underline, Link = linkNode },
                        parent,
                        block,
                        items);
                    break;
                case SoftBreak:
                    items.Add(new TextItem(" ", style));
                    break;
                case FootnoteRef footnote:
                    AddFootnoteReference(footnote, style, parent, block, items);
                    break;
                case CrossReference reference:
                    AddCrossReference(reference, style, parent, block, items);
                    break;
                case InlineImage image:
                    FlattenImage(image, style, parent, block, items);
                    break;
                case InlineMath math:
                    FlattenMath(math, style, parent, block, items);
                    break;
                case HardBreak:
                    items.Add(new ForcedBreak());
                    break;
                default:
                    // An inline kind that layout does not know still contributes the text a reader would see
                    AddText(inline.PlainText, style, block, items);
                    break;
            }
        }
    }

    /// <summary>
    ///     Adds a text item after making its text showable; empty text adds nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="block">The block the text belongs to, for diagnostics.</param>
    /// <param name="items">The list that receives the item.</param>
    private void AddText(string text, RunStyle style, Block block, List<IInlineItem> items) =>
        AddText(text, style, block.SourceName, block.Line, items);

    /// <summary>
    ///     Adds a text item after making its text showable; empty text adds nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="source">The source the text came from, for diagnostics, or <see langword="null"/>.</param>
    /// <param name="line">The line the text came from, or <see langword="null"/>.</param>
    /// <param name="items">The list that receives the item.</param>
    private void AddText(string text, RunStyle style, string? source, int? line, List<IInlineItem> items)
    {
        if (text.Length > 0)
        {
            // The letters change first, so that the width of what is drawn is what the line breaker measures
            var changed = TextTransforms.Apply(text, style.Transform);
            items.Add(new TextItem(MakeShowableKeepingHints(style.Face, changed, source, line), style));
        }
    }

    /// <summary>
    ///     Makes text showable like <see cref="MakeShowable"/> and keeps the break hints of the author (the zero-width space
    ///     and the soft hyphen) in it, whatever the face covers.
    /// </summary>
    /// <remarks>
    ///     The line breaker consumes the hints, so they are never measured or drawn as characters, but a face without a glyph
    ///     for one (Liberation Mono has none for the zero-width space) would drop it, and the hint would be lost in code. Only
    ///     the text that goes to the line breaker keeps them; code blocks and the text of headers, footers, and layers are made
    ///     showable as before.
    /// </remarks>
    /// <param name="face">The face the text is drawn with.</param>
    /// <param name="text">The text.</param>
    /// <param name="source">The source the text came from, or <see langword="null"/>.</param>
    /// <param name="line">The line the text came from, or <see langword="null"/>.</param>
    /// <returns>The text that can be drawn, with its break hints.</returns>
    private string MakeShowableKeepingHints(FontFace face, string text, string? source, int? line)
    {
        if (LineBreaker.RemoveBreakHints(text).Length == text.Length)
        {
            return MakeShowable(face, text, source, line);
        }

        var result = new StringBuilder(text.Length);
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '\u200B' or '\u00AD')
            {
                result.Append(MakeShowable(face, text[start..i], source, line)).Append(text[i]);
                start = i + 1;
            }
        }

        return result.Append(MakeShowable(face, text[start..], source, line)).ToString();
    }

    /// <summary>
    ///     The classes of spans already reported as not defined, so that each is reported once.
    /// </summary>
    private readonly HashSet<string> _reportedSpans = [];

    /// <summary>
    ///     Applies a character style to the style of the surrounding text: every value that the span states replaces the
    ///     one of the text, and every other value is kept.
    /// </summary>
    /// <remarks>
    ///     One helper serves the Markdown text, the cells of the header and footer, the text layers, and the signatory text,
    ///     so that a span looks the same everywhere. A size that is a multiple is a multiple of the surrounding size; a
    ///     letter spacing that is a multiple is a multiple of the size of the span; the letter spacing is held to the range
    ///     of the theme key (-5 to 50 points). The links and the faces of nested emphasis are applied by the caller, so the
    ///     innermost style wins.
    /// </remarks>
    /// <param name="fonts">The fonts that resolve the face of the span.</param>
    /// <param name="style">The style of the surrounding text.</param>
    /// <param name="span">The character style.</param>
    /// <returns>The style of the text of the span.</returns>
    internal static RunStyle ApplySpan(FontLibrary fonts, RunStyle style, SpanStyle span)
    {
        var face = style.Face;
        if (span.Family is not null || span.Weight is not null || span.Italic is not null)
        {
            face = fonts.Resolve(span.Family ?? face.Family, span.Weight ?? face.Weight, span.Italic ?? face.Italic);
        }

        var size = span.Size is { } sized ? sized.Resolve(style.Size) : style.Size;
        var spacing = span.LetterSpacing is { } spaced ? Math.Clamp(spaced.Resolve(size), -5, 50) : style.LetterSpacing;
        return style with
        {
            Face = face,
            Size = size,
            Color = span.Color ?? style.Color,
            Background = span.ClearBackground ? null : span.Background ?? style.Background,
            Transform = span.Transform ?? style.Transform,
            LetterSpacing = spacing,
            SmallCaps = span.SmallCaps ?? style.SmallCaps,
            SmallCapsSize = span.SmallCapsSize ?? style.SmallCapsSize
        };
    }

    /// <summary>
    ///     Reports a span class that the theme does not define, once for each class.
    /// </summary>
    /// <param name="className">The class name.</param>
    /// <param name="style">The style of the surrounding text, which the text keeps.</param>
    /// <param name="source">The source of the text, or <see langword="null"/>.</param>
    /// <param name="line">The line of the text, or <see langword="null"/>.</param>
    /// <returns>The given style, unchanged.</returns>
    internal RunStyle ReportUnknownSpan(string className, RunStyle style, string? source, int? line)
    {
        if (_reportedSpans.Add(className))
        {
            // A block that no file line stands for (the generated heading of a part) names no line
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.SpanClassUnknown,
                $"The span class '{className}' is not defined under 'styles.spans' of the theme; the text was drawn without it.",
                source,
                line is > 0 ? line : null));
        }

        return style;
    }

    /// <summary>
    ///     Turns the pieces of a template (see <see cref="FieldTemplate.SplitSpans"/>) into text items, each in the style of its
    ///     span: the fields of a piece are expanded when it is made, so that a field value can never write a span.
    /// </summary>
    /// <param name="pieces">The pieces of the template.</param>
    /// <param name="run">The style of the text outside a span.</param>
    /// <param name="fields">The values that expand the fields, or <see langword="null"/> to keep the text as written.</param>
    /// <param name="source">The name of the place the template is from, for diagnostics.</param>
    /// <param name="line">The line of the template in that file when the source is a file of the theme, or <see langword="null"/>.</param>
    /// <returns>The text items; empty pieces add none.</returns>
    private List<IInlineItem> TemplateItems(IReadOnlyList<TemplateSpan> pieces, RunStyle run, FieldContext? fields, string source, int? line = null)
    {
        var items = new List<IInlineItem>();
        foreach (var piece in pieces)
        {
            var style = run;
            if (piece.Class is not null)
            {
                style = _theme.Spans.TryGetValue(piece.Class, out var spanStyle) ? ApplySpan(_fonts, run, spanStyle) : ReportUnknownSpan(piece.Class, run, null, null);
            }
            var text = fields is null ? piece.Text : FieldTemplate.Expand(piece.Text, fields, _diagnostics, source, line);
            AddText(text, style, null, null, items);
        }

        return items;
    }

    /// <summary>
    ///     Creates the run style that a text style describes, in a color that may be overridden.
    /// </summary>
    /// <param name="text">The text style.</param>
    /// <param name="color">A color that replaces the one of the text style, or <see langword="null"/> for none.</param>
    /// <returns>The run style.</returns>
    private RunStyle CreateRunStyle(TextStyle text, Rgb? color) =>
        new(_fonts.Resolve(text.Family, text.Weight, text.Italic), text.Size, color ?? text.Color, false, false, null, null, text.Transform, text.LetterSpacing, text.SmallCaps, text.SmallCapsSize, BreakTokens: _theme.Typography.BreakTokens);

    /// <summary>
    ///     Computes the depth of the next heading in the outline of the document.
    /// </summary>
    /// <remarks>
    ///     A heading is one level below the nearest earlier heading that has a smaller written level, and a heading
    ///     with no such predecessor is at the top. The depth therefore never skips a level (a document that starts at
    ///     level 2 or jumps from level 1 to level 3 still has a gap-free outline) and a heading is a sibling of an
    ///     earlier heading of the same written level.
    /// </remarks>
    /// <param name="level">The level of the heading as written.</param>
    /// <returns>The depth, 1 for a top-level heading.</returns>
    private int NextOutlineDepth(int level)
    {
        // Close every open section that is not a parent of this heading, then open the section of this heading
        while (_outline.Count > 0 && _outline[^1] >= level)
        {
            _outline.RemoveAt(_outline.Count - 1);
        }

        _outline.Add(level);
        return _outline.Count;
    }

    /// <summary>
    ///     Computes the section number of a heading and advances the numbering.
    /// </summary>
    /// <remarks>
    ///     Numbers follow the outline depth, so they never have gaps such as "1.0.1" and siblings are numbered one after
    ///     the other.
    /// </remarks>
    /// <param name="depth">The depth of the heading in the outline, from <see cref="NextOutlineDepth"/>.</param>
    /// <param name="heading">The heading, whose class <c>appendix</c> starts the appendices.</param>
    /// <returns>The number such as <c>2.1</c> or <c>Appendix A</c>, or <see langword="null"/> when headings are not numbered.</returns>
    private HeadingNumber? NextHeadingNumber(int depth, Heading heading)
    {
        // A level-1 heading with the class appendix turns the appendices on for the rest of the part (like \appendix)
        if (heading.StartsAppendices)
        {
            _appendixMode = true;
        }

        if (!_theme.NumberHeadings || !_numbered)
        {
            if (_appendixMode)
            {
                ReportAppendixIgnored(heading.SourceName, heading.Line);
            }

            return null;
        }

        return _appendixMode ? NextAppendixNumber(depth) : NextBodyNumber(depth);
    }

    /// <summary>
    ///     Computes how far a line is moved from the left edge for an alignment.
    /// </summary>
    /// <param name="alignment">The alignment.</param>
    /// <param name="available">The available width.</param>
    /// <param name="lineWidth">The width of the line.</param>
    /// <returns>The offset; 0 for left alignment and justified text, never negative.</returns>
    private static double AlignmentOffset(TextAlignment alignment, double available, double lineWidth) =>
        alignment switch
        {
            TextAlignment.Center => Math.Max((available - lineWidth) / 2, 0),
            TextAlignment.Right => Math.Max(available - lineWidth, 0),
            _ => 0
        };

    /// <summary>
    ///     Prepares a line of code for measuring: expands tabs to tab stops and folds other white space into spaces.
    /// </summary>
    /// <param name="line">One line of code.</param>
    /// <returns>The line with only ordinary spaces as white space.</returns>
    private static string NormalizeCodeText(string line)
    {
        var result = new StringBuilder(line.Length);
        var column = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            if (rune.Value == '\t')
            {
                // A tab moves to the next multiple of the tab width
                var spaces = TabWidth - (column % TabWidth);
                result.Append(' ', spaces);
                column += spaces;
            }
            else
            {
                result.Append(FontLibrary.IsBreakingWhitespace(rune) ? new Rune(' ') : rune);
                column++;
            }
        }

        return result.ToString();
    }
}
