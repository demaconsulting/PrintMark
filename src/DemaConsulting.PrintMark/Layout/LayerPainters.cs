using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The values that the page furniture of one page is filled from: the static fields of the document and the late
///     fields that only the finished flow can supply.
/// </summary>
/// <remarks>
///     Late fields: <c>{page}</c> (the label of the page in its run), <c>{page.number}</c>, <c>{pages}</c> (the pages
///     of the run), <c>{pages.total}</c> (the pages of the file), <c>{physical-page}</c>, <c>{section}</c> and
///     <c>{section-number}</c> (the last level-1 heading that starts on or before the page), and <c>{part}</c> (the
///     identifier of the part).
/// </remarks>
internal sealed class PageFieldContext : FieldContext
{
    /// <summary>
    ///     The late fields by name; the values are fixed when the page is known.
    /// </summary>
    private readonly Dictionary<string, string> _late;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PageFieldContext"/> class.
    /// </summary>
    /// <param name="metadata">The metadata tree.</param>
    /// <param name="part">The static fields of the part of the page.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="identity">The identity of the page.</param>
    /// <param name="pagesInRun">The number of pages in the run of the page.</param>
    /// <param name="pagesTotal">The number of pages in the file.</param>
    /// <param name="section">The text of the current section heading, or empty.</param>
    /// <param name="sectionNumber">The number of the current section heading, or empty.</param>
    /// <param name="constants">The theme constants by name without the <c>theme.</c> prefix, or null for none.</param>
    public PageFieldContext(
        MetaMap metadata,
        IReadOnlyDictionary<string, string> part,
        bool strict,
        PageIdentity identity,
        int pagesInRun,
        int pagesTotal,
        string section,
        string sectionNumber,
        IReadOnlyDictionary<string, string>? constants = null)
        : base(metadata, part, strict, constants)
    {
        var invariant = CultureInfo.InvariantCulture;
        _late = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["page"] = identity.Label,
            ["page.number"] = identity.Number.ToString(invariant),
            ["pages"] = pagesInRun.ToString(invariant),
            ["pages.total"] = pagesTotal.ToString(invariant),
            ["physical-page"] = identity.PhysicalIndex.ToString(invariant),
            ["section"] = section,
            ["section-number"] = sectionNumber,
            ["part"] = identity.PartId
        };
    }

    /// <inheritdoc />
    public override bool TryGetLateField(string name, out string value) => _late.TryGetValue(name, out value!);
}

/// <summary>
///     What the painters of the page furniture need besides the page itself.
/// </summary>
/// <param name="Theme">The theme, for style names.</param>
/// <param name="Fonts">The fonts to measure with.</param>
/// <param name="Layouter">The layouter that makes text showable and reports characters that cannot be shown.</param>
/// <param name="Diagnostics">Receives the problems found; the caller removes duplicates.</param>
/// <param name="Images">The images that layers draw, or <see langword="null"/> for none.</param>
internal sealed record FurnitureContext(Theme Theme, FontLibrary Fonts, BlockLayouter Layouter, List<Diagnostic> Diagnostics, ImageLibrary? Images = null)
{
    /// <summary>
    ///     Makes the text of the page furniture or a layer showable with a face and forwards what the layouter reports
    ///     about it (a character that no font has, replaced by a question mark) to the diagnostics of the page, so that
    ///     no character is replaced without the warning that the requirement asks for.
    /// </summary>
    /// <param name="face">The face the text is drawn with. Must not be null.</param>
    /// <param name="text">The text. Must not be null.</param>
    /// <returns>The text with unshowable characters replaced.</returns>
    public string MakeShowable(FontFace face, string text)
    {
        var known = Layouter.Diagnostics.Count;
        var result = Layouter.MakeShowable(face, text, null, null);
        Diagnostics.AddRange(Layouter.Diagnostics.Skip(known));
        return result;
    }

    /// <summary>
    ///     Reports a span class that the theme does not define, once for each class in a layout: the layouter remembers the
    ///     classes it reported (the body text as well as the furniture), and its report is forwarded to the diagnostics of
    ///     the page.
    /// </summary>
    /// <param name="className">The class name. Must not be null.</param>
    /// <param name="run">The style of the surrounding text, which the text keeps.</param>
    /// <returns>The given style, unchanged.</returns>
    public RunStyle ReportUnknownSpan(string className, RunStyle run)
    {
        var known = Layouter.Diagnostics.Count;
        var result = Layouter.ReportUnknownSpan(className, run, null, null);
        Diagnostics.AddRange(Layouter.Diagnostics.Skip(known));
        return result;
    }
}

/// <summary>
///     Turns the header and footer of a page template into placed items: the one place that knows how a slot row and a
///     rule are drawn. Pass 2 of the layout is the only caller.
/// </summary>
/// <remarks>
///     <para>
///         A header or footer is first lowered to layers (a <see cref="RowLayer"/> and a <see cref="RuleLayer"/>) and the
///         layers are then painted, so that the layers of a later release are painted by the same loop. A row spans the
///         content width of the page (a mirrored gutter moves it with the frame), hangs from the top edge at the header
///         distance or stands on the bottom edge at the footer distance, and has up to three cells (left, center, right)
///         of one or more lines; a line whose fields expand to nothing is dropped. The rule is drawn on the content
///         side of the row.
///     </para>
///     <para>
///         The rows are placed as <see cref="PlacedText"/> with the role header or footer and the rules as
///         <see cref="PlacedRule"/>, so the renderer draws them as page decoration (artifacts) and the structure of the
///         document is untouched.
///     </para>
/// </remarks>
internal static class LayerPainters
{
    /// <summary>
    ///     The space between the text of a row and its rule, in points.
    /// </summary>
    public const double RulePadding = 3;

    /// <summary>
    ///     The slack in points when a width is compared with the room that is available.
    /// </summary>
    private const double Tolerance = 0.001;

    /// <summary>
    ///     The least space in points between two cells of a row.
    /// </summary>
    private const double CellGap = 12;

    /// <summary>
    ///     The text that marks a cut-off cell text.
    /// </summary>
    private const string Ellipsis = "\u2026";

    /// <summary>
    ///     Lowers the header and footer of a template to layers for one page.
    /// </summary>
    /// <param name="template">The template of the page.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="role">The role of the page.</param>
    /// <returns>The layers in painting order: header row and rule, then footer row and rule.</returns>
    public static IReadOnlyList<Layer> Lower(PageTemplate template, PageSide side, PageRole role)
    {
        var layers = new List<Layer>();
        Lower(template.Header, false, template.HeaderDistance, template, side, role, layers);
        Lower(template.Footer, true, template.FooterDistance, template, side, role, layers);
        return layers;
    }

    /// <summary>
    ///     Paints the layers of one page.
    /// </summary>
    /// <param name="layers">The layers from <c>Lower</c>.</param>
    /// <param name="template">The template of the page.</param>
    /// <param name="frame">The content frame of the page.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <returns>The items in drawing order.</returns>
    public static List<PlacedItem> Paint(
        IReadOnlyList<Layer> layers,
        PageTemplate template,
        PageFrame frame,
        PageFieldContext fields,
        FurnitureContext context)
    {
        var items = new List<PlacedItem>();
        (double Top, double Bottom)? headerExtent = null;
        (double Top, double Bottom)? footerExtent = null;
        foreach (var layer in layers)
        {
            switch (layer)
            {
                case RowLayer row:
                    var extent = PaintRow(row, template, frame, fields, context, items);
                    if (row.IsFooter)
                    {
                        footerExtent = extent;
                    }
                    else
                    {
                        headerExtent = extent;
                    }

                    break;
                case RuleLayer rule:
                    PaintRule(rule, template, frame, rule.IsFooter ? footerExtent : headerExtent, items);
                    break;
            }
        }

        return items;
    }

    /// <summary>
    ///     Computes the height that the header or footer of a template reserves at the edge of the content area.
    /// </summary>
    /// <param name="slots">The header or footer, or <see langword="null"/>.</param>
    /// <param name="template">The template.</param>
    /// <param name="context">The shared context.</param>
    /// <returns>The height in points, from the page edge to the content side of the rule (0 for none).</returns>
    public static double ReservedHeight(SlotSet? slots, PageTemplate template, FurnitureContext context)
    {
        if (slots is null)
        {
            return 0;
        }

        // The styles of the template (its own 'styles') decide the text of its header and footer
        context = Scoped(template, context);
        var rows = new[] { slots.Odd, slots.Even, slots.First }.Where(row => row is not null).Cast<SlotRow>().ToList();
        double height = 0;
        foreach (var row in rows)
        {
            foreach (var cell in new[] { row.Left, row.Center, row.Right }.Where(cell => cell is not null).Cast<SlotCell>())
            {
                var text = StyleText(cell.Style ?? slots.Style ?? template.Style, context);
                height = Math.Max(height, BlockHeight(cell, text, cell.Lines.Count));
            }
        }

        if (height == 0 && slots.Rule is null)
        {
            return 0;
        }

        return height + (slots.Rule is { } rule ? (rule.Offset ?? RulePadding) + rule.Thickness + (rule.ContentGap ?? RulePadding) : 0);
    }

    /// <summary>
    ///     Folds every run of white space into one space and trims the ends, so that a title with line breaks or leading
    ///     spaces cannot disturb a one-line cell.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text on one line.</returns>
    public static string CollapseWhitespace(string text)
    {
        var result = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (FontLibrary.IsBreakingWhitespace(rune))
            {
                pendingSpace = result.Length > 0;
            }
            else
            {
                if (pendingSpace)
                {
                    result.Append(' ');
                    pendingSpace = false;
                }

                result.Append(rune);
            }
        }

        return result.ToString();
    }

    /// <summary>
    ///     Shortens a text with an ellipsis until it fits a width.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="face">The face it is drawn with.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The available width.</param>
    /// <param name="letterSpacing">The extra space after every character in points; 0 for none.</param>
    /// <returns>The text itself when it fits, otherwise its longest prefix that fits together with an ellipsis.</returns>
    public static string FitToWidth(string text, FontFace face, double size, double width, double letterSpacing = 0)
    {
        if (TextMeasure.Width(face, text, size, letterSpacing) <= width + Tolerance)
        {
            return text;
        }

        // Cut whole characters (not halves of surrogate pairs) from the end until the shortened text fits
        var runes = text.EnumerateRunes().ToList();
        while (runes.Count > 0)
        {
            runes.RemoveAt(runes.Count - 1);
            var candidate = string.Concat(runes.Select(rune => rune.ToString())).TrimEnd() + Ellipsis;
            if (TextMeasure.Width(face, candidate, size, letterSpacing) <= width + Tolerance)
            {
                return candidate;
            }
        }

        return string.Empty;
    }

    /// <summary>
    ///     A stretch of one cell line in one style: the text and everything the renderer needs to draw and measure it.
    /// </summary>
    /// <param name="Text">The showable text.</param>
    /// <param name="Face">The font face.</param>
    /// <param name="Size">The font size in points.</param>
    /// <param name="Color">The text color.</param>
    /// <param name="Background">The color of a panel behind the text, or <see langword="null"/> for none.</param>
    /// <param name="LetterSpacing">The extra space after every character in points.</param>
    private sealed record CellSegment(string Text, FontFace Face, double Size, Rgb Color, Rgb? Background, double LetterSpacing)
    {
        /// <summary>
        ///     Gets the width of the text as it is drawn, with its letter spacing.
        /// </summary>
        public double Width => TextMeasure.Width(Face, Text, Size, LetterSpacing);
    }

    /// <summary>
    ///     Makes the segments of a stretch of cell text: one segment, or with small capitals the pieces that
    ///     <see cref="SmallCaps.Split"/> makes of it, so that the width of every piece is the width it is drawn at.
    /// </summary>
    /// <param name="text">The showable text.</param>
    /// <param name="run">The style of the text.</param>
    /// <returns>The segments in order.</returns>
    private static IEnumerable<CellSegment> CellSegments(string text, RunStyle run) =>
        SmallCaps.Split(text, run).Select(piece => new CellSegment(piece.Text, piece.Style.Face, piece.Style.Size, piece.Style.Color, piece.Style.Background, piece.Style.LetterSpacing));

    /// <summary>
    ///     One line of a header or footer cell: its stretches in their styles, from left to right.
    /// </summary>
    /// <param name="Segments">The segments; one for a line without a span.</param>
    private sealed record CellLine(IReadOnlyList<CellSegment> Segments)
    {
        /// <summary>
        ///     Gets the width of the line: the sum of the widths of its segments.
        /// </summary>
        public double Width => Segments.Sum(segment => segment.Width);
    }

    /// <summary>
    ///     Makes the line of a cell: the template is split into its spans, the fields of every piece are expanded, white space
    ///     is folded across the pieces, and each piece is made showable in its own face.
    /// </summary>
    /// <param name="line">The line as written, which may hold <c>[text]{.class}</c>.</param>
    /// <param name="style">The text style of the cell.</param>
    /// <param name="face">The face of the cell style.</param>
    /// <param name="theme">The theme whose spans name the classes.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <returns>The line, or <see langword="null"/> when it has no text.</returns>
    private static CellLine? MakeCellLine(string line, TextStyle style, FontFace face, Theme theme, PageFieldContext fields, FurnitureContext context)
    {
        // The place of the template in the theme (as written, before any group is resolved) names where a field is read
        var (source, templateLine) = fields.PlaceOfTemplate(line, "page furniture");

        // Conditional groups are decided before the line is split into spans, so that no span can start inside a group
        line = FieldTemplate.ResolveGroups(line, fields, context.Diagnostics, source, templateLine);
        var pieces = FieldTemplate.SplitSpans(line);
        if (pieces is [{ Class: null }])
        {
            // The fields come from the author, so the result is made showable and kept on one line
            var expanded = FieldTemplate.Expand(line, fields, context.Diagnostics, source, templateLine);
            var text = context.MakeShowable(face, TextTransforms.Apply(CollapseWhitespace(expanded), style.Transform));
            if (style.SmallCaps && text.Length > 0)
            {
                var whole = new RunStyle(face, style.Size, style.Color, false, false, null, null, style.Transform, style.LetterSpacing, true, style.SmallCapsSize);
                return new CellLine([.. CellSegments(text, whole)]);
            }

            return text.Length > 0 ? new CellLine([new CellSegment(text, face, style.Size, style.Color, null, style.LetterSpacing)]) : null;
        }

        var baseRun = new RunStyle(face, style.Size, style.Color, false, false, null, null, style.Transform, style.LetterSpacing, style.SmallCaps, style.SmallCapsSize);
        var runs = new List<RunStyle>(pieces.Count);
        var raw = new List<string>(pieces.Count);
        foreach (var piece in pieces)
        {
            runs.Add(SpanRun(baseRun, piece.Class, theme, context));
            raw.Add(FieldTemplate.Expand(piece.Text, fields, context.Diagnostics, source, templateLine));
        }

        var collapsed = CollapseAcross(raw);
        var segments = new List<CellSegment>();
        for (var i = 0; i < collapsed.Length; i++)
        {
            if (collapsed[i].Length == 0)
            {
                continue;
            }

            var shown = context.MakeShowable(runs[i].Face, TextTransforms.Apply(collapsed[i], runs[i].Transform));
            if (shown.Length > 0)
            {
                segments.AddRange(CellSegments(shown, runs[i]));
            }
        }

        return segments.Count > 0 ? new CellLine(segments) : null;
    }

    /// <summary>
    ///     Finds the style of the text of a span: the style of the surrounding text with the character style applied.
    /// </summary>
    /// <param name="run">The style of the surrounding text.</param>
    /// <param name="className">The class of the span, or <see langword="null"/> for text outside a span.</param>
    /// <param name="theme">The theme whose <c>styles.spans</c> names the classes.</param>
    /// <param name="context">The shared context, which receives the report of a class that is not defined.</param>
    /// <returns>The style; the given one for text outside a span and for a class that is not defined.</returns>
    internal static RunStyle SpanRun(RunStyle run, string? className, Theme theme, FurnitureContext context)
    {
        if (className is null)
        {
            return run;
        }

        if (theme.Spans.TryGetValue(className, out var span))
        {
            return BlockLayouter.ApplySpan(context.Fonts, run, span);
        }

        // The layouter keeps the classes already reported (and forgets them on Reset), so a class is reported once for the layout
        return context.ReportUnknownSpan(className, run);
    }

    /// <summary>
    ///     Folds the white space of the pieces of one line as <see cref="CollapseWhitespace"/> does for one text: every run of
    ///     white space becomes one space, which stays with the piece where the run began, and the ends of the line are trimmed.
    /// </summary>
    /// <param name="texts">The expanded text of each piece.</param>
    /// <returns>The folded text of each piece.</returns>
    private static string[] CollapseAcross(IReadOnlyList<string> texts)
    {
        var builders = texts.Select(_ => new StringBuilder()).ToArray();
        var pending = -1;
        var any = false;
        for (var i = 0; i < texts.Count; i++)
        {
            foreach (var rune in texts[i].EnumerateRunes())
            {
                if (FontLibrary.IsBreakingWhitespace(rune))
                {
                    if (any && pending < 0)
                    {
                        pending = i;
                    }
                }
                else
                {
                    if (pending >= 0)
                    {
                        builders[pending].Append(' ');
                        pending = -1;
                    }

                    builders[i].Append(rune);
                    any = true;
                }
            }
        }

        return [.. builders.Select(builder => builder.ToString())];
    }

    /// <summary>
    ///     Shortens a cell line with an ellipsis until it fits a width, cutting from the end across its segments; the
    ///     ellipsis takes the style of the last segment that is kept.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="width">The available width.</param>
    /// <returns>The line itself when it fits, otherwise its longest prefix that fits together with an ellipsis; no segments when nothing fits.</returns>
    private static CellLine FitCellLine(CellLine line, double width)
    {
        if (line.Segments.Count == 1)
        {
            var only = line.Segments[0];
            var text = FitToWidth(only.Text, only.Face, only.Size, width, only.LetterSpacing);
            if (text.Length == 0)
            {
                return new CellLine([]);
            }

            return text == only.Text ? line : new CellLine([only with { Text = text }]);
        }

        if (line.Width <= width + Tolerance)
        {
            return line;
        }

        var kept = line.Segments.ToList();
        while (kept.Count > 0)
        {
            var runes = kept[^1].Text.EnumerateRunes().ToList();
            runes.RemoveAt(runes.Count - 1);
            if (runes.Count == 0)
            {
                kept.RemoveAt(kept.Count - 1);
            }
            else
            {
                kept[^1] = kept[^1] with { Text = string.Concat(runes.Select(rune => rune.ToString())) };
            }

            var candidate = kept.ToList();
            while (candidate.Count > 0)
            {
                var trimmed = candidate[^1].Text.TrimEnd();
                if (trimmed.Length == 0)
                {
                    candidate.RemoveAt(candidate.Count - 1);
                }
                else
                {
                    candidate[^1] = candidate[^1] with { Text = trimmed };
                    break;
                }
            }

            if (candidate.Count > 0)
            {
                candidate[^1] = candidate[^1] with { Text = candidate[^1].Text + Ellipsis };
            }
            else
            {
                candidate.Add(line.Segments[0] with { Text = Ellipsis });
            }

            var result = new CellLine(candidate);
            if (result.Width <= width + Tolerance)
            {
                return result;
            }
        }

        return new CellLine([]);
    }

    /// <summary>
    ///     Lowers the header or the footer of a template to the layers of one page: its row (when the page has one) and its rule.
    /// </summary>
    /// <remarks>
    ///     A first page of a part whose slot is suppressed (<c>first: none</c>) has neither text nor rule: the rule belongs
    ///     to the row, so a page without the row does not draw it. The space that the slot reserves stays, so that the
    ///     content of the first page starts where it does on every other page of the template.
    /// </remarks>
    /// <param name="slots">The header or footer, or <see langword="null"/> for none.</param>
    /// <param name="footer">Whether this is the footer.</param>
    /// <param name="distance">The distance of the row from the edge of the page in points.</param>
    /// <param name="template">The template of the page.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="role">The role of the page.</param>
    /// <param name="layers">Receives the layers.</param>
    private static void Lower(SlotSet? slots, bool footer, double distance, PageTemplate template, PageSide side, PageRole role, List<Layer> layers)
    {
        if (slots is null)
        {
            return;
        }

        var box = new EdgeBox(BoxReference.Content, Length.Zero, Length.Zero, footer ? null : Length.Points(distance), footer ? Length.Points(distance) : null, null, null);
        if (slots.RowFor(side, role) is { } row)
        {
            layers.Add(new RowLayer(null, LayerZ.Under, null, null, 1, box, row, slots.Style ?? template.Style, footer));
        }

        // The rule goes with the row: a first page that has no header or footer (first: none) has no rule either
        if (slots.Rule is { } rule && !(role == PageRole.First && slots.SuppressFirst))
        {
            layers.Add(new RuleLayer(null, LayerZ.Under, null, null, 1, box, rule, footer));
        }
    }

    /// <summary>
    ///     Gives the context the theme of a template: the theme with the <c>styles</c> of the template applied, or the theme
    ///     of the document for a template that has none.
    /// </summary>
    /// <param name="template">The template.</param>
    /// <param name="context">The shared context.</param>
    /// <returns>The context whose theme resolves the styles and span classes of the template.</returns>
    private static FurnitureContext Scoped(PageTemplate template, FurnitureContext context) =>
        template.ScopedTheme is { } scoped && !ReferenceEquals(scoped, context.Theme) ? context with { Theme = scoped } : context;

    /// <summary>
    ///     Finds the text style of a name, or the furniture style when the theme has no style of that name.
    /// </summary>
    /// <param name="name">The style name.</param>
    /// <param name="context">The shared context.</param>
    /// <returns>The text style.</returns>
    private static TextStyle StyleText(string name, FurnitureContext context) =>
        context.Theme.FindText(name) ?? context.Theme.Furniture.Text;

    /// <summary>
    ///     Places the center cell of a row: centered in the frame, moved right or left only as far as needed to keep a gap
    ///     to the left and right cells.
    /// </summary>
    /// <param name="frame">The content frame.</param>
    /// <param name="width">The width of the center cell.</param>
    /// <param name="leftEnd">The right edge of the left cell, or <see langword="null"/> when the row has none.</param>
    /// <param name="rightStart">The left edge of the right cell, or <see langword="null"/> when the row has none.</param>
    /// <returns>The left edge of the center cell.</returns>
    private static double CenterClear(PageFrame frame, double width, double? leftEnd, double? rightStart)
    {
        var x = frame.X + ((frame.Width - width) / 2);
        if (rightStart is { } start)
        {
            x = Math.Min(x, start - CellGap - width);
        }

        // The left neighbor wins when both cannot be kept (only when the row is overfull beyond the budget)
        return leftEnd is { } end ? Math.Max(x, end + CellGap) : x;
    }

    /// <summary>
    ///     Paints the row of a header or footer: the cells with their boxes and cell rules.
    /// </summary>
    /// <remarks>
    ///     The row is as high as its tallest cell. Each cell is a block (its box, its lines of text, and its cell rule)
    ///     that stands at the top of the row, in the middle of it, or at the bottom of it, as the <c>valign</c> of the
    ///     cell, else of the row, else top says. Only the position of the block changes: the extent of the row, the
    ///     widths, and the artifact roles of the placed items stay the same.
    /// </remarks>
    /// <param name="layer">The row layer.</param>
    /// <param name="template">The template of the page.</param>
    /// <param name="frame">The content frame of the page.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="items">Receives the placed items.</param>
    /// <returns>The top and bottom of the row, or <see langword="null"/> when every cell is empty.</returns>
    private static (double Top, double Bottom)? PaintRow(
        RowLayer layer,
        PageTemplate template,
        PageFrame frame,
        PageFieldContext fields,
        FurnitureContext context,
        List<PlacedItem> items)
    {
        var role = layer.IsFooter ? ItemRole.Footer : ItemRole.Header;
        context = Scoped(template, context);
        var theme = context.Theme;
        var cells = new List<(SlotCell Cell, int Position, TextStyle Style, FontFace Face, List<CellLine> Lines)>();
        var position = 0;
        foreach (var cell in new[] { layer.Row.Left, layer.Row.Center, layer.Row.Right })
        {
            if (cell is not null)
            {
                var style = StyleText(cell.Style ?? layer.Style, context);
                var face = context.Fonts.Resolve(style.Family, style.Weight, style.Italic);
                var lines = new List<CellLine>();
                foreach (var line in cell.Lines)
                {
                    if (MakeCellLine(line, style, face, theme, fields, context) is { } cellLine)
                    {
                        lines.Add(cellLine);
                    }
                }

                if (lines.Count > 0)
                {
                    cells.Add((cell, position, style, face, lines));
                }
            }

            position++;
        }

        if (cells.Count == 0)
        {
            return null;
        }

        var rowHeight = cells.Max(c => BlockHeight(c.Cell, c.Style, c.Lines.Count));
        var top = layer.IsFooter ? template.Geometry.Height - template.FooterDistance - rowHeight : template.HeaderDistance;

        // The inset of the header or footer narrows (or widens) the row on both sides; the cells share what is left
        var rowFrame = InsetFrame(frame, layer.IsFooter ? template.Footer : template.Header);

        // A cell takes the room its text needs (and its box the padding around it); when the row is too full the widest
        // cells give way first, within one budget: the content width less the gaps between the cells
        var extra = cells.Select(c => c.Cell.Box is { } box ? box.Padding.Left + box.Padding.Right : 0).ToArray();
        var natural = cells
            .Select((c, i) => c.Cell.Box is { } box
                ? box.Width ?? Math.Max(box.MinWidth, c.Lines.Max(line => line.Width) + extra[i])
                : c.Lines.Max(line => line.Width))
            .ToArray();
        var minimum = cells.Select((c, i) => c.Cell.Box is { } box ? Math.Min(box.MinWidth, natural[i]) : 0).ToArray();
        var limits = AllocateWidths(natural, minimum, rowFrame.Width - (CellGap * (cells.Count - 1)));

        // The left and right cells stand at the edges; the center cell is centered unless that would run into a
        // neighbor, in which case it moves just clear of it (the budget above leaves room for that)
        var leftEnd = cells.Select((c, i) => (c.Position, End: rowFrame.X + limits[i])).Where(c => c.Position == 0).Select(c => (double?)c.End).FirstOrDefault();
        var rightStart = cells.Select((c, i) => (c.Position, Start: rowFrame.X + rowFrame.Width - limits[i])).Where(c => c.Position == 2).Select(c => (double?)c.Start).FirstOrDefault();
        for (var i = 0; i < cells.Count; i++)
        {
            var (cell, cellPosition, style, face, lines) = cells[i];
            var lineHeight = style.LineHeight * style.Size;
            var box = cell.Box;
            var outer = limits[i];
            var outerX = cellPosition switch
            {
                1 => CenterClear(rowFrame, outer, leftEnd, rightStart),
                2 => rowFrame.X + rowFrame.Width - outer,
                _ => rowFrame.X
            };
            var padding = box?.Padding ?? new Insets(0, 0, 0, 0);
            var linesHeight = lines.Count * lineHeight;
            var boxHeight = Math.Max(box?.Height ?? 0, linesHeight + padding.Top + padding.Bottom);

            // The whole block of the cell (box, text, and cell rule) moves down inside the row height as one: nothing
            // for top (the default), half of the free height for middle, all of it for bottom
            var freeHeight = rowHeight - BlockHeight(cell, style, lines.Count);
            var cellTop = top + ((cell.Valign ?? layer.Row.Valign ?? ContentValign.Top) switch
            {
                ContentValign.Middle => freeHeight / 2,
                ContentValign.Bottom => freeHeight,
                _ => 0
            });
            if (box is { Background: { } background })
            {
                items.Add(new PlacedShape(new Area(outerX, cellTop, outer, boxHeight), false, 1, 0, background, null, 0, box.Radius));
            }

            var textTop = cellTop + (box is null ? 0 : padding.Top + Math.Max(0, (boxHeight - padding.Top - padding.Bottom - linesHeight) / 2));
            for (var k = 0; k < lines.Count; k++)
            {
                var fitted = FitCellLine(lines[k], outer - (box is null ? 0 : padding.Left + padding.Right));
                if (fitted.Segments.Count == 0)
                {
                    continue;
                }

                var width = fitted.Width;

                // The alignment of the cell (else its position) places each line inside the width the cell is given; a
                // boxed cell works inside its padding and is centered unless it says otherwise
                var align = cell.Align ?? (box is not null ? TextAlignment.Center : cellPosition switch
                {
                    1 => TextAlignment.Center,
                    2 => TextAlignment.Right,
                    _ => TextAlignment.Left
                });
                var innerX = box is null ? outerX : outerX + padding.Left;
                var innerWidth = box is null ? outer : outer - padding.Left - padding.Right;
                var x = innerX + (align switch
                {
                    TextAlignment.Center => (innerWidth - width) / 2,
                    TextAlignment.Right => innerWidth - width,
                    _ => 0
                });
                var lineTop = textTop + (k * lineHeight);
                var baseline = lineTop + face.BaselineOffset(style.Size, lineHeight);
                var runs = new List<PlacedRun>(fitted.Segments.Count);
                var runX = x;
                foreach (var segment in fitted.Segments)
                {
                    runs.Add(new PlacedRun(segment.Text, segment.Face, segment.Size, segment.Color, runX, segment.Width, false, false, segment.Background, null, segment.LetterSpacing));
                    runX += segment.Width;
                }

                items.Add(new PlacedText(new Area(x, lineTop, width, lineHeight), baseline, runs, 0, role, null));
            }

            if (cell.Rule is { } rule)
            {
                var y = cellTop + boxHeight + (rule.Offset ?? CellRuleGap);
                if (rule.Style == RuleLineStyle.Single)
                {
                    items.Add(new PlacedRule(new Area(outerX, y, outer, rule.Thickness), rule.Color));
                }
                else
                {
                    var thin = (rule.Thickness - rule.Gap) / 2;
                    items.Add(new PlacedRule(new Area(outerX, y, outer, thin), rule.Color));
                    items.Add(new PlacedRule(new Area(outerX, y + thin + rule.Gap, outer, thin), rule.Color));
                }
            }
        }

        return (top, top + rowHeight);
    }

    /// <summary>
    ///     The distance in points between the rule of a cell and its box.
    /// </summary>
    private const double CellRuleGap = 2;

    /// <summary>
    ///     Shares a width budget between the cells of a row: every cell keeps its natural width when all fit, otherwise
    ///     the widest cells give way first until the widths together fit the budget, and no cell goes below its minimum
    ///     width unless even the minimums do not fit.
    /// </summary>
    /// <param name="natural">The width each cell would like.</param>
    /// <param name="minimum">The least width each cell keeps while the budget allows; never above its natural width.</param>
    /// <param name="budget">The width available to all cells together (after the gaps).</param>
    /// <returns>The width of each cell; together never more than the budget (0 for each when the budget is not positive).</returns>
    internal static double[] AllocateWidths(double[] natural, double[] minimum, double budget)
    {
        budget = Math.Max(budget, 0);
        if (natural.Sum() <= budget + Tolerance)
        {
            return natural.ToArray();
        }

        // Even the minimums do not fit: they share the budget in proportion
        var floors = minimum.Sum();
        if (floors >= budget)
        {
            var scale = floors > 0 ? budget / floors : 0;
            return minimum.Select(width => width * scale).ToArray();
        }

        // Find the common cap L at which the capped widths (never below the minimum) together fill the budget
        double low = 0;
        double high = natural.Max();
        for (var step = 0; step < 60; step++)
        {
            var cap = (low + high) / 2;
            var total = natural.Select((width, i) => Math.Max(Math.Min(width, cap), minimum[i])).Sum();
            if (total > budget)
            {
                high = cap;
            }
            else
            {
                low = cap;
            }
        }

        return natural.Select((width, i) => Math.Max(Math.Min(width, low), minimum[i])).ToArray();
    }

    /// <summary>
    ///     Computes the height of a cell: its lines, the padding of its box, a fixed box height, and its rule.
    /// </summary>
    /// <param name="cell">The cell.</param>
    /// <param name="style">The text style of the cell.</param>
    /// <param name="lineCount">The number of lines of the cell.</param>
    /// <returns>The height in points.</returns>
    private static double BlockHeight(SlotCell cell, TextStyle style, int lineCount)
    {
        var height = lineCount * style.LineHeight * style.Size;
        if (cell.Box is { } box)
        {
            height = Math.Max(box.Height ?? 0, height + box.Padding.Top + box.Padding.Bottom);
        }

        return cell.Rule is { } rule ? height + (rule.Offset ?? CellRuleGap) + rule.Thickness : height;
    }

    /// <summary>
    ///     Narrows or widens the content frame by the inset of a header or footer.
    /// </summary>
    /// <param name="frame">The content frame of the page.</param>
    /// <param name="slots">The header or footer, or <see langword="null"/>.</param>
    /// <returns>The frame itself without an inset, otherwise the frame moved in from (or out of) its left and right edge.</returns>
    private static PageFrame InsetFrame(PageFrame frame, SlotSet? slots) =>
        slots?.Inset is { } inset
            ? new PageFrame(frame.X + inset.Left, frame.Y, Math.Max(0, frame.Width - inset.Left - inset.Right), frame.Height)
            : frame;

    /// <summary>
    ///     Paints the rule of a header or footer on the content side of its row.
    /// </summary>
    /// <param name="layer">The rule layer.</param>
    /// <param name="template">The template of the page.</param>
    /// <param name="frame">The content frame of the page.</param>
    /// <param name="extent">The top and bottom of the row, or <see langword="null"/> when the page has no row.</param>
    /// <param name="items">Receives the rule.</param>
    private static void PaintRule(RuleLayer layer, PageTemplate template, PageFrame frame, (double Top, double Bottom)? extent, List<PlacedItem> items)
    {
        var rule = layer.Rule;
        frame = InsetFrame(frame, layer.IsFooter ? template.Footer : template.Header);

        // The rule goes on the content side of the row; without a row it keeps the place the row would have had
        double y;
        if (layer.IsFooter)
        {
            var top = extent?.Top ?? (template.Geometry.Height - template.FooterDistance);
            y = top - (rule.Offset ?? RulePadding) - rule.Thickness;
        }
        else
        {
            var bottom = extent?.Bottom ?? template.HeaderDistance;
            y = bottom + (rule.Offset ?? RulePadding);
        }

        if (rule.Style == RuleLineStyle.Single)
        {
            items.Add(new PlacedRule(new Area(frame.X, y, frame.Width, rule.Thickness), rule.Color));
            return;
        }

        var line = (rule.Thickness - rule.Gap) / 2;
        items.Add(new PlacedRule(new Area(frame.X, y, frame.Width, line), rule.Color));
        items.Add(new PlacedRule(new Area(frame.X, y + line + rule.Gap, frame.Width, line), rule.Color));
    }
}
