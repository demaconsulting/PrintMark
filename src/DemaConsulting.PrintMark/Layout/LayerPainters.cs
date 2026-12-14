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
    public PageFieldContext(
        MetaMap metadata,
        IReadOnlyDictionary<string, string> part,
        bool strict,
        PageIdentity identity,
        int pagesInRun,
        int pagesTotal,
        string section,
        string sectionNumber)
        : base(metadata, part, strict)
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
internal sealed record FurnitureContext(Theme Theme, FontLibrary Fonts, BlockLayouter Layouter, List<Diagnostic> Diagnostics, ImageLibrary? Images = null);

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

    private const double Tolerance = 0.001;

    private const double CellGap = 12;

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

        return height + (slots.Rule is { } rule ? RulePadding + rule.Thickness + RulePadding : 0);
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
    /// <returns>The text itself when it fits, otherwise its longest prefix that fits together with an ellipsis.</returns>
    public static string FitToWidth(string text, FontFace face, double size, double width)
    {
        if (face.Measure(text, size) <= width + Tolerance)
        {
            return text;
        }

        // Cut whole characters (not halves of surrogate pairs) from the end until the shortened text fits
        var runes = text.EnumerateRunes().ToList();
        while (runes.Count > 0)
        {
            runes.RemoveAt(runes.Count - 1);
            var candidate = string.Concat(runes.Select(rune => rune.ToString())).TrimEnd() + Ellipsis;
            if (face.Measure(candidate, size) <= width + Tolerance)
            {
                return candidate;
            }
        }

        return string.Empty;
    }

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

        if (slots.Rule is { } rule)
        {
            layers.Add(new RuleLayer(null, LayerZ.Under, null, null, 1, box, rule, footer));
        }
    }

    private static TextStyle StyleText(string name, FurnitureContext context) =>
        context.Theme.FindText(name) ?? context.Theme.Furniture.Text;

    private static (double Top, double Bottom)? PaintRow(
        RowLayer layer,
        PageTemplate template,
        PageFrame frame,
        PageFieldContext fields,
        FurnitureContext context,
        List<PlacedItem> items)
    {
        var role = layer.IsFooter ? ItemRole.Footer : ItemRole.Header;
        var cells = new List<(SlotCell Cell, int Position, TextStyle Style, FontFace Face, List<string> Lines)>();
        var position = 0;
        foreach (var cell in new[] { layer.Row.Left, layer.Row.Center, layer.Row.Right })
        {
            if (cell is not null)
            {
                var style = StyleText(cell.Style ?? layer.Style, context);
                var face = context.Fonts.Resolve(style.Family, style.Bold, style.Italic);
                var lines = new List<string>();
                foreach (var line in cell.Lines)
                {
                    // The fields come from the author, so the result is made showable and kept on one line
                    var expanded = FieldTemplate.Expand(line, fields, context.Diagnostics, "page furniture");
                    var text = context.Layouter.MakeShowable(face, CollapseWhitespace(expanded), null, null);
                    if (text.Length > 0)
                    {
                        lines.Add(text);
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

        // A cell takes the room its text needs (and its box the padding around it); when the row is too full the widest
        // cell gives way first
        var extra = cells.Select(c => c.Cell.Box is { } box ? box.Padding.Left + box.Padding.Right : 0).ToArray();
        var natural = cells
            .Select((c, i) => c.Cell.Box is { } box
                ? box.Width ?? Math.Max(box.MinWidth, c.Lines.Max(line => c.Face.Measure(line, c.Style.Size)) + extra[i])
                : c.Lines.Max(line => c.Face.Measure(line, c.Style.Size)))
            .ToArray();
        var limits = natural.ToArray();
        foreach (var index in Enumerable.Range(0, cells.Count).OrderByDescending(i => natural[i]))
        {
            var others = limits.Where((_, i) => i != index).Sum();
            var allowed = frame.Width - others - (CellGap * (cells.Count - 1));
            limits[index] = Math.Min(natural[index], Math.Max(allowed, frame.Width / cells.Count));
        }

        for (var i = 0; i < cells.Count; i++)
        {
            var (cell, cellPosition, style, face, lines) = cells[i];
            var lineHeight = style.LineHeight * style.Size;
            var box = cell.Box;
            var outer = limits[i];
            var outerX = cellPosition switch
            {
                1 => frame.X + ((frame.Width - outer) / 2),
                2 => frame.X + frame.Width - outer,
                _ => frame.X
            };
            var padding = box?.Padding ?? new Insets(0, 0, 0, 0);
            var linesHeight = lines.Count * lineHeight;
            var boxHeight = Math.Max(box?.Height ?? 0, linesHeight + padding.Top + padding.Bottom);
            if (box is { Background: { } background })
            {
                items.Add(new PlacedShape(new Area(outerX, top, outer, boxHeight), false, 1, 0, background, null, 0, box.Radius));
            }

            var textTop = top + (box is null ? 0 : padding.Top + Math.Max(0, (boxHeight - padding.Top - padding.Bottom - linesHeight) / 2));
            for (var k = 0; k < lines.Count; k++)
            {
                var text = FitToWidth(lines[k], face, style.Size, outer - (box is null ? 0 : padding.Left + padding.Right));
                if (text.Length == 0)
                {
                    continue;
                }

                var width = face.Measure(text, style.Size);
                var x = box is null
                    ? outerX + (cellPosition switch { 1 => (outer - width) / 2, 2 => outer - width, _ => 0 })
                    : outerX + padding.Left + ((outer - padding.Left - padding.Right - width) / 2);
                var lineTop = textTop + (k * lineHeight);
                var baseline = lineTop + face.BaselineOffset(style.Size, lineHeight);
                var run = new PlacedRun(text, face, style.Size, style.Color, x, width, false, false, null, null);
                items.Add(new PlacedText(new Area(x, lineTop, width, lineHeight), baseline, [run], 0, role, null));
            }

            if (cell.Rule is { } rule)
            {
                var y = top + boxHeight + CellRuleGap;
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

    private const double CellRuleGap = 2;

    /// <summary>
    ///     Computes the height of a cell: its lines, the padding of its box, a fixed box height, and its rule.
    /// </summary>
    private static double BlockHeight(SlotCell cell, TextStyle style, int lineCount)
    {
        var height = lineCount * style.LineHeight * style.Size;
        if (cell.Box is { } box)
        {
            height = Math.Max(box.Height ?? 0, height + box.Padding.Top + box.Padding.Bottom);
        }

        return cell.Rule is { } rule ? height + CellRuleGap + rule.Thickness : height;
    }

    private static void PaintRule(RuleLayer layer, PageTemplate template, PageFrame frame, (double Top, double Bottom)? extent, List<PlacedItem> items)
    {
        var rule = layer.Rule;

        // The rule goes on the content side of the row; without a row it keeps the place the row would have had
        double y;
        if (layer.IsFooter)
        {
            var top = extent?.Top ?? (template.Geometry.Height - template.FooterDistance);
            y = top - RulePadding - rule.Thickness;
        }
        else
        {
            var bottom = extent?.Bottom ?? template.HeaderDistance;
            y = bottom + RulePadding;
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
