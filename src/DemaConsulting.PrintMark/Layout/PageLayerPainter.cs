using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Turns the layers of a page template (rectangles, images, text, lines, and the background) into placed
///     decoration for one page. Pass 2 of the layout paints the layers; pass 1 only asks which signers of a signatories
///     layer do not fit its box (<see cref="PlanRollover"/>), so that the paginator can add the pages that carry them.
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
///         <see cref="DiagnosticCodes.TextOverflow"/>. There is no automatic shrinking of text. The signer blocks of a
///         signatories layer are never cut: the blocks that fit the box are drawn, and the others continue on later pages.
///     </para>
/// </remarks>
internal static partial class PageLayerPainter
{
    /// <summary>
    ///     The slack in points when a height or width is compared with the room of a box.
    /// </summary>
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

        // A length in em in the box of a layer is of the size of the body text of the theme in use
        var em = (template.ScopedTheme ?? context.Theme).Body.Text.Size;

        // A layer that is placed against another layer gets its distances from where that layer actually is on this page
        foreach (var layer in ResolveEdges(template, page, content, em, side, fields, context, context.Diagnostics))
        {
            if (!IsVisible(layer, side, fields, context.Diagnostics))
            {
                continue;
            }

            var items = layer.Z == LayerZ.Over ? over : under;
            var isOver = layer.Z == LayerZ.Over;
            switch (layer)
            {
                case RectLayer rect:
                    PaintRect(rect, page, content, em, isOver, items);
                    break;
                case LineLayer line:
                    PaintLine(line, page, content, em, isOver, items);
                    break;
                case ImageLayer image:
                    PaintImage(image, template, page, content, em, fields, context, isOver, items);
                    break;
                case TextLayer text:
                    PaintText(text, template, page, content, em, fields, context, isOver, items);
                    break;
                case SignatoriesLayer signatories:
                    PaintSignatories(signatories, template, page, content, em, fields, context, isOver, items);
                    break;
            }
        }
    }

    /// <summary>
    ///     Tells whether a layer is drawn on a page: it is not restricted to the other side, and its <c>when</c> field, when
    ///     it has one, is not empty.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="diagnostics">Receives the problems of expanding the condition.</param>
    /// <returns><see langword="true"/> when the layer is drawn.</returns>
    private static bool IsVisible(Layer layer, PageSide side, PageFieldContext fields, List<Diagnostic> diagnostics)
    {
        if (layer.On is { } on && on != side)
        {
            return false;
        }

        if (layer.When is not { } when)
        {
            return true;
        }

        var (source, line) = fields.PlaceOfTemplate(when, "page layer");
        return FieldTemplate.Expand(when, fields, diagnostics, source, line).Trim().Length > 0;
    }

    /// <summary>
    ///     Paints a rectangle layer as one shape; a layer without fill and stroke, or with no area, adds nothing.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="over">Whether the layer is drawn over the content.</param>
    /// <param name="items">Receives the shape.</param>
    private static void PaintRect(RectLayer layer, Area page, Area content, double em, bool over, List<PlacedItem> items)
    {
        if (layer.Fill is null && layer.Stroke is null)
        {
            return;
        }

        var area = BoxMath.Resolve(layer.Box, page, content, fontSize: em);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        items.Add(new PlacedShape(area, over, layer.Opacity, 0, layer.Fill, layer.Stroke, layer.StrokeWidth, layer.Radius));
    }

    /// <summary>
    ///     Paints a line layer as one thin shape, or two for a double rule; the longer side of the box is the length of the line.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="over">Whether the layer is drawn over the content.</param>
    /// <param name="items">Receives the shapes.</param>
    private static void PaintLine(LineLayer layer, Area page, Area content, double em, bool over, List<PlacedItem> items)
    {
        // A line has no thickness of its own in the box: the missing size of the thin axis is zero
        var area = BoxMath.Resolve(layer.Box, page, content, 0, 0, em);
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

    /// <summary>
    ///     Paints an image layer: the picture fitted to its box. A picture that cannot be used is reported and the layer is left out.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="template">The template, for the message.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="fields">The field values that fill the path of the image.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="over">Whether the layer is drawn over the content.</param>
    /// <param name="items">Receives the picture.</param>
    private static void PaintImage(
        ImageLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        double em,
        PageFieldContext fields,
        FurnitureContext context,
        bool over,
        List<PlacedItem> items)
    {
        var (templateSource, templateLine) = fields.PlaceOfTemplate(layer.Src, "page layer");
        var source = FieldTemplate.Expand(layer.Src, fields, context.Diagnostics, templateSource, templateLine).Trim();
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

        var area = BoxMath.Resolve(layer.Box, page, content, fontSize: em);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var draw = BoxMath.FitImage(area, image.Width, image.Height, layer.Fit, layer.FocusX, layer.FocusY);
        items.Add(new PlacedPicture(area, over, layer.Opacity, layer.Rotate, image, draw));
    }

    /// <summary>
    ///     Paints a text layer: the text wrapped to its box, aligned, and cut to the box. Text that does not fit, or that has no
    ///     box to be drawn in, is reported as <see cref="DiagnosticCodes.TextOverflow"/>.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="template">The template.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="fields">The field values that fill the text.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="over">Whether the layer is drawn over the content.</param>
    /// <param name="items">Receives the placed text and its background.</param>
    private static void PaintText(
        TextLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        double em,
        PageFieldContext fields,
        FurnitureContext context,
        bool over,
        List<PlacedItem> items)
    {
        var padding = layer.Padding;
        var (area, blocks, textHeight) = MeasureText(layer, template, page, content, em, fields, context);
        if (blocks.Count == 0)
        {
            return;
        }

        var innerWidth = Math.Max(0, area.Width - padding.Left - padding.Right);

        if (area.Width <= 0 || area.Height <= 0)
        {
            // The text has no room at all and would be dropped silently: say so, like any other text that does not fit
            ReportOverflow(layer, template, area, context);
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
                    runs.Add(new PlacedRun(segment.Text, segment.Style.Face, segment.Style.Size, segment.Style.Color, runX, segment.Width, false, false, segment.Style.Background, null, segment.Style.LetterSpacing));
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
            ReportOverflow(layer, template, area, context);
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
    ///     Wraps the text of a layer and finds its box: the box of the layer, or for a box without a height the height of the
    ///     text.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="template">The template.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="fields">The field values that fill the text.</param>
    /// <param name="context">The shared context.</param>
    /// <returns>The box, the wrapped blocks (none when the layer has no text), and the height of the text in points.</returns>
    private static (Area Area, List<Block> Blocks, double TextHeight) MeasureText(
        TextLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        double em,
        PageFieldContext fields,
        FurnitureContext context)
    {
        var theme = template.ScopedTheme ?? context.Theme;
        var reference = layer.Box.Of == BoxReference.Content ? content : page;
        double? autoWidth = layer.Rotate == 0 ? null : Math.Sqrt((reference.Width * reference.Width) + (reference.Height * reference.Height));

        var area = BoxMath.Resolve(layer.Box, page, content, autoWidth, 0, em);
        var padding = layer.Padding;
        var innerWidth = Math.Max(0, area.Width - padding.Left - padding.Right);
        var blocks = Layout(layer, template, theme, fields, context, innerWidth);
        if (blocks.Count == 0)
        {
            return (area, blocks, 0);
        }

        var textHeight = blocks.Sum(block => block.Lines.Count * block.LineHeight) + (layer.Gap * (blocks.Count - 1));
        if (!HasHeight(layer.Box))
        {
            area = BoxMath.Resolve(layer.Box, page, content, autoWidth, textHeight + padding.Top + padding.Bottom, em);
        }

        return (area, blocks, textHeight);
    }

    /// <summary>
    ///     Reports that the text of a layer does not fit its box (or that the box has no area at all) as a warning.
    /// </summary>
    /// <param name="layer">The text layer.</param>
    /// <param name="template">The template of the page.</param>
    /// <param name="area">The box of the layer.</param>
    /// <param name="context">The shared context that receives the diagnostic.</param>
    private static void ReportOverflow(TextLayer layer, PageTemplate template, Area area, FurnitureContext context) =>
        context.Diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.TextOverflow,
            $"The text of the layer '{layer.Id ?? "(unnamed)"}' of the page template '{template.Name}' does not fit its box ({area.Width.ToString("0.#", CultureInfo.InvariantCulture)} x {area.Height.ToString("0.#", CultureInfo.InvariantCulture)} pt) and is clipped; make the box larger or the text shorter.",
            null,
            null));

    /// <summary>
    ///     What a signatories layer shows on its own page and what it leaves to the pages that follow: the box, the rows that
    ///     fit it, and the layout they were cut from.
    /// </summary>
    /// <param name="Request">What was laid out.</param>
    /// <param name="RowSet">All rows of the request with the position of every group and signer.</param>
    /// <param name="Box">The box of the layer on the page.</param>
    /// <param name="Kept">The rows that are drawn on the page of the layer, whole signer blocks only.</param>
    /// <param name="Used">The height of the kept rows in points.</param>
    /// <param name="Padding">The space between the box and the blocks.</param>
    internal sealed record SignatoryPlan(
        SignatoryRequest Request,
        SignatoryRowSet RowSet,
        Area Box,
        IReadOnlyList<FlowRow> Kept,
        double Used,
        Insets Padding);

    /// <summary>
    ///     A signatories layer that has signers that do not fit its box, with what has to be drawn for them on the pages that
    ///     follow the page of the layer.
    /// </summary>
    /// <param name="Layer">The layer.</param>
    /// <param name="Theme">The theme that styles the blocks (the one of the template of the layer).</param>
    /// <param name="Rest">The request for the signers that remain; its width and title are those of the layer and are for the caller to change.</param>
    /// <param name="PlacedAny">Whether some signer is drawn on the page of the layer, so that a continued heading is true.</param>
    internal sealed record SignatoryRollover(SignatoriesLayer Layer, Theme Theme, SignatoryRequest Rest, bool PlacedAny);

    /// <summary>
    ///     Lays out the signer blocks of a layer and decides which of them fit its box.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This is the one place that decides the cut: pass 1 asks it which signers remain (to make the continuation
    ///         pages) and pass 2 asks it which rows to draw, so the two passes cannot disagree. The room is the height of the
    ///         box; a box without a height is limited by <see cref="BoxMath.AutoHeightLimit"/> (the content frame, or its
    ///         <c>max-height</c>), so that signers do not run off the page, and its box is found after the cut, from the rows
    ///         that are kept. Rows are kept while they fit; a row that stays with the
    ///         next one (a group heading, the rows of one stacked signer) is not kept without it, so a signer is whole or
    ///         not on the page at all. Nothing is dropped here: the caller continues what is not kept.
    ///     </para>
    ///     <para>
    ///         Problems of reading the signers and of laying them out are added to <paramref name="diagnostics"/>. A box that has
    ///         signers but no width for them (a zero width, or padding as wide as the box) is an error (PM0032) and has no plan,
    ///         so that signers are never dropped without a report. A box too low for one signer is not a problem here: it
    ///         keeps no row and every signer continues on the pages that follow.
    ///     </para>
    /// </remarks>
    /// <param name="layer">The layer.</param>
    /// <param name="template">The template that holds the layer.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The plan, or <see langword="null"/> when the layer has no width (reported as an error when it has signers) or nothing to show.</returns>
    private static SignatoryPlan? PlanSignatories(
        SignatoriesLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        double em,
        PageFieldContext fields,
        FurnitureContext context,
        List<Diagnostic> diagnostics)
    {
        var theme = template.ScopedTheme ?? context.Theme;
        var style = theme.Signatories;
        var padding = layer.Padding;
        var first = BoxMath.Resolve(layer.Box, page, content, null, 0, em);
        var innerWidth = Math.Max(0, first.Width - padding.Left - padding.Right);
        var groups = SignatoryModel.Select(SignatoryModel.Resolve(style, FieldTemplate.WithLineBreaks(fields.Metadata), diagnostics), layer.Groups);
        if (innerWidth <= 0)
        {
            // A box that cannot hold even one signer column (no width, or padding as wide as the box) would print nothing, so
            // the signers would be dropped without a word: it is an error that no mode downgrades, and nothing is printed
            if (groups.Any(group => group.Signers.Count > 0))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Error,
                    DiagnosticCodes.SignatoryProblem,
                    $"The signatories layer '{layer.Id ?? "(unnamed)"}' of the page template '{template.Name}' has no room for a signer: its box is {first.Width:0.##} points wide with {padding.Left + padding.Right:0.##} points of padding, so the signers cannot be printed. Widen the box or reduce the padding.",
                    null,
                    null));
            }

            return null;
        }

        IReadOnlyList<SignatoryColumn> columns = layer.Columns is null
            ? style.Columns
            : layer.Columns
                .Select(field => style.Columns.FirstOrDefault(column => column.Field == field) ?? new SignatoryColumn(field, char.ToUpperInvariant(field[0]) + field[1..], 1))
                .ToList();
        var layouter = context.Layouter;
        var known = layouter.Diagnostics.Count;
        layouter.UseTheme(theme);
        var request = new SignatoryRequest(groups, columns, innerWidth, layer.Anchors ?? style.Anchors.Enabled, layer.Groups is not null, fields, layer.Title, layer.TitleStyle)
        {
            Layout = layer.Layout,
            Rows = layer.Rows,
            EmptyRows = layer.EmptyRows
        };
        var layout = layouter.BuildSignatoryLayout(request, 0);
        diagnostics.AddRange(layouter.Diagnostics.Skip(known));
        var rows = layout.Rows;
        if (rows.Count == 0)
        {
            return null;
        }

        // The room: the height of the box, else the limit of a box that takes the height of its signers (see
        // BoxMath.AutoHeightLimit: the content frame below the top, or above the bottom, of the box, or its max-height)
        var used = rows.Select((row, i) => row.Height + (i == 0 ? 0 : row.GapBefore)).Sum();
        var hasHeight = HasHeight(layer.Box);
        var verticalPadding = padding.Top + padding.Bottom;
        var limit = hasHeight ? first.Height : BoxMath.AutoHeightLimit(layer.Box, page, content, em);
        var room = Math.Max(0, limit - verticalPadding);

        IReadOnlyList<FlowRow> kept = rows;
        if (used > room + Tolerance)
        {
            // Keep the rows that fit
            var fitting = new List<FlowRow>();
            var cursor = 0.0;
            foreach (var row in rows)
            {
                var next = cursor + (fitting.Count == 0 ? 0 : row.GapBefore) + row.Height;
                if (next > room + Tolerance)
                {
                    break;
                }

                fitting.Add(row);
                cursor = next;
            }

            // A signer block is whole or not at all: rows that stay with the next row (the rows of one stacked signer, a
            // group heading), and the lines of a paragraph that is cut in the middle, are not kept without the row they go with
            while (fitting.Count > 0 && (fitting[^1].KeepWithNext || fitting[^1].GroupLine + 1 < fitting[^1].GroupLineCount))
            {
                fitting.RemoveAt(fitting.Count - 1);
            }

            kept = fitting;
            used = kept.Select((row, i) => row.Height + (i == 0 ? 0 : row.GapBefore)).Sum();
        }

        // The box is found after the cut, from the height of the rows that are kept: a box that is fixed at its bottom must
        // end there however many rows it keeps, so its top moves with the rows. The least height raises the box (empty
        // space inside the border) but never beyond the limit.
        var area = first;
        if (!hasHeight)
        {
            var height = used + verticalPadding;
            if (layer.Box.MinHeight is { } least)
            {
                height = Math.Max(height, least.ToPoints(ReferenceOf(layer.Box, page, content).Height, em));
            }

            area = BoxMath.Resolve(layer.Box with { MinHeight = null }, page, content, null, Math.Min(height, limit), em);
        }

        return new SignatoryPlan(request, layout, area, kept, used, padding);
    }

    /// <summary>
    ///     Gets the rectangle that a box is positioned in.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <returns>The content frame or the page.</returns>
    private static Area ReferenceOf(Box box, Area page, Area content) => box.Of == BoxReference.Content ? content : page;

    /// <summary>
    ///     Finds the signatories layers of a template whose signers do not all fit the box on the page, and the request that
    ///     draws the signers that remain.
    /// </summary>
    /// <remarks>
    ///     The paginator asks this in pass 1 for every page it makes, with the identity that the page had in the last pass (a
    ///     provisional one in the first), and adds the pages that carry the rest; it asks again with the final identity and
    ///     lays the pages out once more when the answer differs, so what is planned is what is painted. The same gate as for
    ///     painting applies (the side and the <c>when</c> field of the layer), so a layer that is hidden on a page adds no
    ///     page. The problems are added to <paramref name="diagnostics"/>; pass 2 reports them again for the page, and the
    ///     callers remove duplicates.
    /// </remarks>
    /// <param name="template">The template of the page.</param>
    /// <param name="geometry">The size of the page.</param>
    /// <param name="frame">The content frame of the page.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>One entry for each layer with signers left, in the order of the layers; empty when everything fits.</returns>
    internal static IReadOnlyList<SignatoryRollover> PlanRollover(
        PageTemplate template,
        PageGeometry geometry,
        PageFrame frame,
        PageSide side,
        PageFieldContext fields,
        FurnitureContext context,
        List<Diagnostic> diagnostics)
    {
        var result = new List<SignatoryRollover>();
        if (!template.Layers.Any(layer => layer is SignatoriesLayer))
        {
            return result;
        }

        var page = new Area(0, 0, geometry.Width, geometry.Height);
        var content = new Area(frame.X, frame.Y, frame.Width, frame.Height);
        var theme = template.ScopedTheme ?? context.Theme;
        var em = theme.Body.Text.Size;

        // The same edges as the painting of the page resolves, so that the cut is the one that is painted
        var effective = ResolveEdges(template, page, content, em, side, fields, context, diagnostics);
        for (var i = 0; i < template.Layers.Count; i++)
        {
            if (template.Layers[i] is not SignatoriesLayer layer || effective[i] is not SignatoriesLayer placed)
            {
                continue;
            }

            if (!IsVisible(layer, side, fields, diagnostics)
                || PlanSignatories(placed, template, page, content, em, fields, context, diagnostics) is not { } plan
                || BlockLayouter.RestAfter(plan.Request, plan.RowSet, plan.Kept.Count) is not { } rest)
            {
                continue;
            }

            result.Add(new SignatoryRollover(layer, theme, rest, plan.Kept.Count > 0));
        }

        return result;
    }

    /// <summary>
    ///     Paints the signatory blocks of a layer: the rows of the block layouter that fit the box, placed in it as content
    ///     of the document (tagged), with the signature lines and the anchors.
    /// </summary>
    /// <remarks>
    ///     The signers that do not fit a box are not drawn here and not left out: the paginator found them with
    ///     <see cref="PlanRollover"/> and put them on the pages that follow this one.
    /// </remarks>
    /// <param name="layer">The layer.</param>
    /// <param name="template">The template.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="over">Whether the layer is drawn over the content.</param>
    /// <param name="items">Receives the placed rows and the border.</param>
    private static void PaintSignatories(
        SignatoriesLayer layer,
        PageTemplate template,
        Area page,
        Area content,
        double em,
        PageFieldContext fields,
        FurnitureContext context,
        bool over,
        List<PlacedItem> items)
    {
        if (PlanSignatories(layer, template, page, content, em, fields, context, context.Diagnostics) is not { } plan || plan.Kept.Count == 0)
        {
            return;
        }

        // The box is the one of the plan: its height is that of the rows that were kept (or the height that the layer gives)
        var area = plan.Box;
        var padding = plan.Padding;
        if (layer.BorderColor is { } border && layer.BorderWidth > 0)
        {
            items.Add(BorderShape(area, over, layer.Opacity, border, layer.BorderWidth));
        }

        items.AddRange(Paginator.PlaceRows([.. plan.Kept], area.X + padding.Left, area.Y + padding.Top));
    }

    /// <summary>
    ///     Makes the border that a signatories layer draws around its box: on the page of the layer and, with the border of
    ///     the continuation pages, around the rows of each of them, so that the two are made one way.
    /// </summary>
    /// <param name="area">The rectangle that the border surrounds.</param>
    /// <param name="over">Whether the layer is drawn over the content.</param>
    /// <param name="opacity">The opacity of the layer.</param>
    /// <param name="color">The color of the border.</param>
    /// <param name="width">The width of the border in points.</param>
    /// <returns>The shape.</returns>
    internal static PlacedShape BorderShape(Area area, bool over, double opacity, Rgb color, double width) =>
        new(area, over, opacity, 0, null, color, width, 0);

    /// <summary>
    ///     Finds the border that a signatories layer draws around the rows of a continuation page: its own
    ///     <c>continuation-border</c> when it has one, otherwise the <c>border</c> of the layer.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <returns>The color and width, or <see langword="null"/> when the continuation pages have no border.</returns>
    internal static (Rgb Color, double Width)? ContinuationBorderOf(SignatoriesLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);

        var (color, width) = layer.ContinuationBorder is { } own ? (own.Color, own.Width) : (layer.BorderColor, layer.BorderWidth);
        return color is { } found && width > 0 ? (found, width) : null;
    }

    /// <summary>
    ///     Resolves the box of a signatories layer on a continuation page: the rectangle that the rows of the page are laid out
    ///     in, less the padding, and that the border surrounds.
    /// </summary>
    /// <remarks>
    ///     The box is resolved against the page and the content frame of the continuation template, on the side of the page
    ///     that it is drawn on, as the box of the layer is on its own page, so a layer whose box is the content frame is
    ///     resolved to the content frame. Only the horizontal place and the width are used: the rows start at the top of the
    ///     content area, and the page ends where its rows end. A box that is placed against another layer moves only
    ///     vertically, so it has the same width and left edge as it would without the edge.
    /// </remarks>
    /// <param name="layer">The layer.</param>
    /// <param name="continuation">The template of the continuation page.</param>
    /// <param name="side">The side of the continuation page.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <returns>The rectangle of the box on the page.</returns>
    internal static Area ContinuationBox(SignatoriesLayer layer, PageTemplate continuation, PageSide side, double em)
    {
        ArgumentNullException.ThrowIfNull(layer);
        ArgumentNullException.ThrowIfNull(continuation);

        var geometry = continuation.Geometry;
        var frame = continuation.Margins.Frame(geometry, side);
        return BoxMath.Resolve(layer.Box, new Area(0, 0, geometry.Width, geometry.Height), new Area(frame.X, frame.Y, frame.Width, frame.Height), null, 0, em);
    }

    /// <summary>
    ///     One entry of a text layer after wrapping: its lines with the face and style they were measured with.
    /// </summary>
    /// <param name="Lines">The wrapped lines.</param>
    /// <param name="Face">The face of the text.</param>
    /// <param name="Size">The font size in points.</param>
    /// <param name="LineHeight">The line height in points.</param>
    /// <param name="Align">The horizontal alignment of the lines.</param>
    private sealed record Block(IReadOnlyList<TextLine> Lines, FontFace Face, double Size, double LineHeight, TextAlignment Align);

    /// <summary>
    ///     Expands, makes showable, and wraps the entries of a text layer to a width.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="template">The template, whose style is the default of the entries.</param>
    /// <param name="theme">The theme that provides the styles.</param>
    /// <param name="fields">The field values.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="width">The width of the text area in points.</param>
    /// <returns>The blocks of the entries that have text.</returns>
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
            var face = context.Fonts.Resolve(style.Family, style.Weight, style.Italic);
            var run = new RunStyle(face, style.Size, style.Color, false, false, null, null, TextTransform.None, style.LetterSpacing, style.SmallCaps, style.SmallCapsSize);
            var items = new List<IInlineItem>();

            // Conditional groups are decided before the entry is split into spans, so that no span can start inside a group
            var (entrySource, entryLine) = fields.PlaceOfTemplate(entry.Text, "page layer");
            var entryText = FieldTemplate.ResolveGroups(entry.Text, fields, context.Diagnostics, entrySource, entryLine);
            var pieces = FieldTemplate.SplitSpans(entryText);
            if (pieces is [{ Class: null }])
            {
                var expanded = FieldTemplate.Expand(entryText, fields, context.Diagnostics, entrySource, entryLine);
                var text = context.MakeShowable(face, TextTransforms.Apply(expanded.Replace("\r\n", "\n", StringComparison.Ordinal), style.Transform));
                if (text.Trim().Length == 0)
                {
                    continue;
                }

                var parts = text.Split('\n');
                for (var i = 0; i < parts.Length; i++)
                {
                    if (i > 0)
                    {
                        items.Add(new ForcedBreak());
                    }

                    items.Add(new TextItem(parts[i], run));
                }
            }
            else
            {
                // The pieces are made one by one, each in the style of its span: the fields are expanded per piece, so that a
                // field value can never write a span, and the entry transform is the one of the entry style
                var plain = new StringBuilder();
                var baseRun = run with { Transform = style.Transform };
                foreach (var piece in pieces)
                {
                    var pieceRun = LayerPainters.SpanRun(baseRun, piece.Class, theme, context);
                    var expanded = FieldTemplate.Expand(piece.Text, fields, context.Diagnostics, entrySource, entryLine);
                    var text = context.MakeShowable(pieceRun.Face, TextTransforms.Apply(expanded.Replace("\r\n", "\n", StringComparison.Ordinal), pieceRun.Transform));
                    plain.Append(text);
                    var parts = text.Split('\n');
                    for (var i = 0; i < parts.Length; i++)
                    {
                        if (i > 0)
                        {
                            items.Add(new ForcedBreak());
                        }

                        if (parts[i].Length > 0)
                        {
                            items.Add(new TextItem(parts[i], pieceRun with { Transform = TextTransform.None }));
                        }
                    }
                }

                if (plain.ToString().Trim().Length == 0)
                {
                    continue;
                }
            }

            var lines = LineBreaker.Break(items, Math.Max(width, 1), false);
            if (lines.Count > 0)
            {
                blocks.Add(new Block(lines, face, style.Size, style.LineHeight * style.Size, entry.Align ?? layer.Align));
            }
        }

        return blocks;
    }

    /// <summary>
    ///     Determines whether a box has a height of its own (given or from top and bottom) rather than taking the height of its content.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <returns><see langword="true"/> when the height is given.</returns>
    private static bool HasHeight(Box box) =>
        box switch
        {
            EdgeBox edges => edges.Height is not null || (edges.Top is not null && edges.Bottom is not null && !edges.FitHeight),
            AnchorBox anchored => anchored.Height is not null,
            _ => false
        };
}
