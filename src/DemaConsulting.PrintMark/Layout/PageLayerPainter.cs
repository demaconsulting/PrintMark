using System.Globalization;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Turns the layers of a page template (rectangles, images, text, lines, and the background) into placed
///     decoration for one page. Pass 2 of the layout is the only caller.
/// </summary>
/// <remarks>
///     <para>
///         Every layer is first tested against the side of the page (<c>on</c>) and its <c>when</c> field (drawn only
///         when the field is not empty), then its box is resolved against the page or the content frame (see
///         <see cref="BoxMath"/>) and the layer is turned into <see cref="PlacedDecoration"/>s. Layers with
///         <see cref="LayerZ.Under"/> are painted before the content of the page and layers with
///         <see cref="LayerZ.Over"/> after it, each group in the order of the layers.
///     </para>
///     <para>
///         Text is wrapped to the width of its box (less the padding) with the line breaker, broken into one structure
///         element per paragraph when it is document content, and cut to its box: lines that begin below the box are
///         left out, the line that crosses the bottom edge is clipped by the renderer, and either case is reported as
///         <see cref="DiagnosticCodes.TextOverflow"/>. There is no automatic shrinking of text.
///     </para>
/// </remarks>
internal static class PageLayerPainter
{
    private const double Tolerance = 0.01;

    /// <summary>
    ///     Paints the layers of a page.
    /// </summary>
    /// <param name="template">The template of the page.</param>
    /// <param name="geometry">The size of the page.</param>
    /// <param name="frame">The content frame of the page.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="under">Receives the decoration that is drawn before the content.</param>
    /// <param name="over">Receives the decoration that is drawn after the content.</param>
    public static void Paint(
        PageTemplate template,
        PageGeometry geometry,
        PageFrame frame,
        PageSide side,
        PageFieldContext fields,
        FurnitureContext context,
        List<PlacedItem> under,
        List<PlacedItem> over)
    {
        var page = new Area(0, 0, geometry.Width, geometry.Height);
        var content = new Area(frame.X, frame.Y, frame.Width, frame.Height);
        foreach (var layer in template.Layers)
        {
            if (layer.On is { } on && on != side)
            {
                continue;
            }

            if (layer.When is { } when
                && FieldTemplate.Expand(when, fields, context.Diagnostics, "page layer").Trim().Length == 0)
            {
                continue;
            }

            var items = layer.Z == LayerZ.Over ? over : under;
            var isOver = layer.Z == LayerZ.Over;
            switch (layer)
            {
                case RectLayer rect:
                    PaintRect(rect, page, content, isOver, items);
                    break;
                case LineLayer line:
                    PaintLine(line, page, content, isOver, items);
                    break;
                case ImageLayer image:
                    PaintImage(image, template, page, content, fields, context, isOver, items);
                    break;
                case TextLayer text:
                    PaintText(text, template, page, content, fields, context, isOver, items);
                    break;
                case SignatoriesLayer signatories:
                    PaintSignatories(signatories, template, page, content, fields, context, isOver, items);
                    break;
            }
        }
    }

    private static void PaintRect(RectLayer layer, Area page, Area content, bool over, List<PlacedItem> items)
    {
        if (layer.Fill is null && layer.Stroke is null)
        {
            return;
        }

        var area = BoxMath.Resolve(layer.Box, page, content);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        items.Add(new PlacedShape(area, over, layer.Opacity, 0, layer.Fill, layer.Stroke, layer.StrokeWidth, layer.Radius));
    }

    private static void PaintLine(LineLayer layer, Area page, Area content, bool over, List<PlacedItem> items)
    {
        // A line has no thickness of its own in the box: the missing size of the thin axis is zero
        var area = BoxMath.Resolve(layer.Box, page, content, 0, 0);
        var rule = layer.Rule;
        var horizontal = area.Height <= area.Width;
        var extent = horizontal ? area.Width : area.Height;
        if (extent <= 0)
        {
            return;
        }

        var center = horizontal ? area.Y + (area.Height / 2) : area.X + (area.Width / 2);
        var lines = rule.Style == RuleLineStyle.Single ? 1 : 2;
        var thickness = lines == 1 ? rule.Thickness : (rule.Thickness - rule.Gap) / 2;
        var start = center - (rule.Thickness / 2);
        for (var i = 0; i < lines; i++)
        {
            var offset = start + (i * (thickness + rule.Gap));
            var bounds = horizontal
                ? new Area(area.X, offset, area.Width, thickness)
                : new Area(offset, area.Y, thickness, area.Height);
            items.Add(new PlacedShape(bounds, over, layer.Opacity, 0, rule.Color, null, 0, 0));
        }
    }

    private static void PaintImage(
        ImageLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        PageFieldContext fields,
        FurnitureContext context,
        bool over,
        List<PlacedItem> items)
    {
        var source = FieldTemplate.Expand(layer.Src, fields, context.Diagnostics, "page layer").Trim();
        var images = context.Images ?? ImageLibrary.None;
        if (!images.TryGet(source, out var image, out var problem))
        {
            context.Diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ImageProblem,
                $"{problem} The image layer '{layer.Id ?? "(unnamed)"}' of the page template '{template.Name}' is left out.",
                null,
                null));
            return;
        }

        var area = BoxMath.Resolve(layer.Box, page, content);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var draw = BoxMath.FitImage(area, image.Width, image.Height, layer.Fit, layer.FocusX, layer.FocusY);
        items.Add(new PlacedPicture(area, over, layer.Opacity, layer.Rotate, image, draw));
    }

    private static void PaintText(
        TextLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        PageFieldContext fields,
        FurnitureContext context,
        bool over,
        List<PlacedItem> items)
    {
        var theme = template.ScopedTheme ?? context.Theme;
        var reference = layer.Box.Of == BoxReference.Content ? content : page;
        double? autoWidth = layer.Rotate == 0 ? null : Math.Sqrt((reference.Width * reference.Width) + (reference.Height * reference.Height));

        var area = BoxMath.Resolve(layer.Box, page, content, autoWidth, 0);
        var padding = layer.Padding;
        var innerWidth = Math.Max(0, area.Width - padding.Left - padding.Right);
        var blocks = Layout(layer, template, theme, fields, context, innerWidth);
        if (blocks.Count == 0)
        {
            return;
        }

        var textHeight = blocks.Sum(block => block.Lines.Count * block.LineHeight) + (layer.Gap * (blocks.Count - 1));
        if (!HasHeight(layer.Box))
        {
            area = BoxMath.Resolve(layer.Box, page, content, autoWidth, textHeight + padding.Top + padding.Bottom);
        }

        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var innerTop = area.Y + padding.Top;
        var innerHeight = Math.Max(0, area.Height - padding.Top - padding.Bottom);
        var free = Math.Max(0, innerHeight - textHeight);
        var top = innerTop + (layer.Valign switch
        {
            ContentValign.Middle => free / 2,
            ContentValign.Bottom => free,
            _ => 0
        });

        var lines = new List<PlacedText>();
        var overflow = textHeight > innerHeight + Tolerance;
        var role = layer.Artifact ? ItemRole.Decoration : ItemRole.Content;
        var cursor = top;
        for (var b = 0; b < blocks.Count; b++)
        {
            var block = blocks[b];
            var node = layer.Artifact ? null : new StructureNode(StructureKind.Paragraph, null);
            foreach (var line in block.Lines)
            {
                var lineTop = cursor;
                cursor += block.LineHeight;
                if (lineTop >= area.Bottom - Tolerance)
                {
                    // Entirely below the box: nothing of it would be visible
                    continue;
                }

                var x = block.Align switch
                {
                    TextAlignment.Center => area.X + padding.Left + ((innerWidth - line.Width) / 2),
                    TextAlignment.Right => area.X + padding.Left + innerWidth - line.Width,
                    _ => area.X + padding.Left
                };
                overflow |= line.Width > innerWidth + Tolerance;
                var runs = new List<PlacedRun>();
                var runX = x;
                foreach (var segment in line.Segments)
                {
                    runs.Add(new PlacedRun(segment.Text, segment.Style.Face, segment.Style.Size, segment.Style.Color, runX, segment.Width, false, false, null, null));
                    runX += segment.Width;
                }

                if (runs.Count == 0)
                {
                    continue;
                }

                var baseline = lineTop + block.Face.BaselineOffset(block.Size, block.LineHeight);
                lines.Add(new PlacedText(new Area(x, lineTop, line.Width, block.LineHeight), baseline, runs, 0, role, node));
            }

            cursor += b < blocks.Count - 1 ? layer.Gap : 0;
        }

        if (overflow)
        {
            context.Diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TextOverflow,
                $"The text of the layer '{layer.Id ?? "(unnamed)"}' of the page template '{template.Name}' does not fit its box ({area.Width.ToString("0.#", CultureInfo.InvariantCulture)} x {area.Height.ToString("0.#", CultureInfo.InvariantCulture)} pt) and is clipped; make the box larger or the text shorter.",
                null,
                null));
        }

        if (layer.Background is { } background)
        {
            items.Add(new PlacedShape(area, over, layer.Opacity, layer.Rotate, background, null, 0, layer.Radius));
        }

        if (lines.Count > 0)
        {
            items.Add(new PlacedTextBlock(area, over, layer.Opacity, layer.Rotate, lines, layer.Artifact));
        }
    }

    /// <summary>
    ///     Paints the signatory blocks of a layer: the rows of the block layouter placed in the box, as content of the
    ///     document (tagged), with the signature lines and the anchors. Rows that do not fit a box with a height are left out.
    /// </summary>
    private static void PaintSignatories(
        SignatoriesLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        PageFieldContext fields,
        FurnitureContext context,
        bool over,
        List<PlacedItem> items)
    {
        var theme = template.ScopedTheme ?? context.Theme;
        var style = theme.Signatories;
        var padding = layer.Padding;
        var first = BoxMath.Resolve(layer.Box, page, content, null, 0);
        var innerWidth = Math.Max(0, first.Width - padding.Left - padding.Right);
        if (innerWidth <= 0)
        {
            return;
        }

        IReadOnlyList<SignatoryColumn> columns = layer.Columns is null
            ? style.Columns
            : layer.Columns
                .Select(field => style.Columns.FirstOrDefault(column => column.Field == field) ?? new SignatoryColumn(field, char.ToUpperInvariant(field[0]) + field[1..], 1))
                .ToList();
        var layouter = context.Layouter;
        var known = layouter.Diagnostics.Count;
        layouter.UseTheme(theme);
        var groups = SignatoryModel.Select(SignatoryModel.Resolve(style, fields.Metadata, context.Diagnostics), layer.Groups);
        var request = new SignatoryRequest(groups, columns, innerWidth, layer.Anchors ?? style.Anchors.Enabled, layer.Groups is not null, fields, layer.Title, layer.TitleStyle);
        var rows = layouter.BuildSignatoryRows(request, 0).ToList();
        context.Diagnostics.AddRange(layouter.Diagnostics.Skip(known));
        if (rows.Count == 0)
        {
            return;
        }

        var used = rows.Select((row, i) => row.Height + (i == 0 ? 0 : row.GapBefore)).Sum();
        var area = HasHeight(layer.Box) ? first : BoxMath.Resolve(layer.Box, page, content, null, used + padding.Top + padding.Bottom);
        var innerHeight = Math.Max(0, area.Height - padding.Top - padding.Bottom);
        if (HasHeight(layer.Box) && used > innerHeight + Tolerance)
        {
            var kept = new List<FlowRow>();
            var cursor = 0.0;
            foreach (var row in rows)
            {
                var next = cursor + (kept.Count == 0 ? 0 : row.GapBefore) + row.Height;
                if (next > innerHeight + Tolerance)
                {
                    break;
                }

                kept.Add(row);
                cursor = next;
            }

            context.Diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TextOverflow,
                $"The signatory blocks of the layer '{layer.Id ?? "(unnamed)"}' of the page template '{template.Name}' do not fit its box ({area.Width.ToString("0.#", CultureInfo.InvariantCulture)} x {area.Height.ToString("0.#", CultureInfo.InvariantCulture)} pt); the rows that do not fit are left out. Make the box taller, or use a part of kind 'signatories', which continues on the next page.",
                null,
                null));
            rows = kept;
            used = cursor;
        }

        if (layer.BorderColor is { } border && layer.BorderWidth > 0)
        {
            var height = HasHeight(layer.Box) ? area.Height : used + padding.Top + padding.Bottom;
            items.Add(new PlacedShape(new Area(area.X, area.Y, area.Width, height), over, layer.Opacity, 0, null, border, layer.BorderWidth, 0));
        }

        items.AddRange(Paginator.PlaceRows(rows, area.X + padding.Left, area.Y + padding.Top));
    }

    private sealed record Block(IReadOnlyList<TextLine> Lines, FontFace Face, double Size, double LineHeight, TextAlignment Align);

    private static List<Block> Layout(
        TextLayer layer,
        PageTemplate template,
        Theme theme,
        PageFieldContext fields,
        FurnitureContext context,
        double width)
    {
        var blocks = new List<Block>();
        foreach (var entry in layer.Entries)
        {
            var styleName = entry.Style ?? template.Style;
            var style = theme.FindText(styleName) ?? theme.Furniture.Text;
            var face = context.Fonts.Resolve(style.Family, style.Bold, style.Italic);
            var expanded = FieldTemplate.Expand(entry.Text, fields, context.Diagnostics, "page layer");
            var text = context.Layouter.MakeShowable(face, expanded.Replace("\r\n", "\n", StringComparison.Ordinal), null, null);
            if (text.Trim().Length == 0)
            {
                continue;
            }

            var run = new RunStyle(face, style.Size, style.Color, false, false, null, null);
            var items = new List<IInlineItem>();
            var parts = text.Split('\n');
            for (var i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    items.Add(new ForcedBreak());
                }

                items.Add(new TextItem(parts[i], run));
            }

            var lines = LineBreaker.Break(items, Math.Max(width, 1), false);
            if (lines.Count > 0)
            {
                blocks.Add(new Block(lines, face, style.Size, style.LineHeight * style.Size, entry.Align ?? layer.Align));
            }
        }

        return blocks;
    }

    private static bool HasHeight(Box box) =>
        box switch
        {
            EdgeBox edges => edges.Height is not null || (edges.Top is not null && edges.Bottom is not null),
            AnchorBox anchored => anchored.Height is not null,
            _ => false
        };
}
