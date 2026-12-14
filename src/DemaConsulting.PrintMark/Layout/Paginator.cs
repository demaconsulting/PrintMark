using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     One part of a document as the paginator receives it: its identity, the page template it asks for, whether it
///     must start a new page, and its content.
/// </summary>
/// <param name="Id">The identifier of the part.</param>
/// <param name="Index">The zero-based index of the part.</param>
/// <param name="Template">The name of the page template, or <see langword="null"/> for the default of the theme.</param>
/// <param name="StartsNewPage">Whether the part starts on a new page (<c>start: next</c>) instead of following the previous part.</param>
/// <param name="Document">The content of the part.</param>
internal sealed record PartInput(string Id, int Index, string? Template, bool StartsNewPage, Document Document);

/// <summary>
///     Places the rows of a document on pages and adds the page furniture: the entry point of the layout stage.
/// </summary>
/// <remarks>
///     <para>
///         The paginator holds every decision about where pages end: how much room a page has, which rows may be
///         separated, and what repeats on every page. It works in two passes. <b>Pass 1</b> (flow) asks
///         <see cref="BlockLayouter"/> for the rows of each part (the width comes from the page template of the part),
///         joins the parts into one stream of rows, and fills pages top to bottom, recording which heading starts on
///         which page. <b>Pass 2</b> (resolve) gives every page its <see cref="PageIdentity"/>, computes the late fields
///         (<c>{page}</c>, <c>{pages}</c>, <c>{section}</c>, ...) from what pass 1 recorded, places the rows at the
///         position that the side of the page gives the content frame (a mirrored gutter moves it), and paints the header
///         and footer with <see cref="LayerPainters"/>. Pass 1 never reads a late field, so there is no cycle.
///     </para>
///     <para>
///         A page break goes as late as possible, but never between a row and the next one when the row asks to stay with
///         it (headings), and never so that a paragraph leaves fewer lines than the theme's orphan and widow settings at
///         the bottom or the top of a page. When no such position exists on a page the rule gives way, so that every row
///         is placed and layout always ends. A part with <c>start: next</c>, a part with another page template than the
///         one before it, and a heading whose style says <c>start: next</c> start a new page.
///     </para>
///     <para>
///         A theme without page templates (the shape of the theme that existed before page templates) is laid out through
///         a template made from its <c>Page</c> and <c>Furniture</c>, so there is one code path. The function is pure: the
///         same input always gives the same layout.
///     </para>
/// </remarks>
internal static class Paginator
{
    /// <summary>
    ///     Tolerance in points when testing whether a row still fits, so that rounding cannot push a row that fits
    ///     exactly to the next page.
    /// </summary>
    private const double Tolerance = 0.001;

    /// <summary>
    ///     The name of the main page run, the only one in this release.
    /// </summary>
    private const string MainRun = "main";

    /// <summary>
    ///     One row with where it belongs.
    /// </summary>
    private sealed record Entry(FlowRow Row, int PartIndex, PageTemplate Template, bool ForceBreak, bool FirstOfPart);

    /// <summary>
    ///     Lays a document out as pages with the page template of the theme (or its <c>Page</c> and <c>Furniture</c>).
    /// </summary>
    /// <param name="document">The document to lay out. Must not be null.</param>
    /// <param name="theme">The theme that provides the page geometry and styles. Must not be null.</param>
    /// <param name="fonts">The fonts to measure with. Must not be null.</param>
    /// <param name="title">
    ///     The document title that fills the <c>{title}</c> field of the header and footer. Must not be null; may be empty.
    /// </param>
    /// <returns>The pages (at least one, even for an empty document) and the diagnostics found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static PageLayout Paginate(Document document, Theme theme, FontLibrary fonts, string title)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(title);

        var metadata = MetaMap.Empty.With("title", new MetaScalar(title));
        return Paginate([new PartInput("body", 0, null, false, document)], theme, fonts, metadata);
    }

    /// <summary>
    ///     Lays the parts of a document out as pages.
    /// </summary>
    /// <param name="parts">The content parts in order. Must not be null.</param>
    /// <param name="theme">The theme. Must not be null.</param>
    /// <param name="fonts">The fonts to measure with. Must not be null.</param>
    /// <param name="metadata">The metadata that the static fields of the furniture are filled from. Must not be null.</param>
    /// <param name="strict">Whether a missing field is a warning instead of a note.</param>
    /// <returns>The pages and the diagnostics found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static PageLayout Paginate(IReadOnlyList<PartInput> parts, Theme theme, FontLibrary fonts, MetaMap metadata, bool strict = false)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(metadata);

        var layouter = new BlockLayouter(theme, fonts);
        layouter.Reset();
        var diagnostics = new List<Diagnostic>();
        var context = new FurnitureContext(theme, fonts, layouter, diagnostics);
        IReadOnlyDictionary<string, PageTemplate> templates = theme.Templates.Count == 0
            ? new Dictionary<string, PageTemplate>(StringComparer.Ordinal) { ["default"] = LegacyTemplate(theme) }
            : theme.Templates;

        // Pass 1: rows of each part, one stream, one list of pages
        var entries = new List<Entry>();
        PageTemplate? previous = null;
        PageGeometry? geometry = null;
        var geometryReported = false;
        foreach (var part in parts)
        {
            var template = ChooseTemplate(part, theme, templates, diagnostics);
            geometry ??= template.Geometry;
            if (template.Geometry != geometry && !geometryReported)
            {
                geometryReported = true;
                diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Error,
                    DiagnosticCodes.GeometryMismatch,
                    $"The page template '{template.Name}' of part '{part.Id}' has another page size than the templates before it; all templates of a document must have the same size.",
                    null,
                    null));
            }

            var width = template.Margins.Frame(template.Geometry, PageSide.Recto).Width;
            var rows = layouter.Continue(part.Document, width);
            for (var i = 0; i < rows.Count; i++)
            {
                var force = entries.Count > 0
                    && ((i == 0 && (part.StartsNewPage || !ReferenceEquals(previous, template)))
                        || rows[i].StartsPage);
                entries.Add(new Entry(rows[i], part.Index, template, force, i == 0));
            }

            previous = template;
        }

        diagnostics.InsertRange(0, layouter.Diagnostics);
        var firstPart = parts.Count > 0 ? parts[0] : null;
        var firstTemplate = entries.Count > 0
            ? entries[0].Template
            : ChooseTemplate(firstPart, theme, templates, diagnostics);
        geometry ??= firstTemplate.Geometry;
        var pageEntries = SplitIntoPages(entries, entry => ContentArea(entry.Template, context), theme.Typography);
        if (pageEntries.Count == 0)
        {
            pageEntries.Add([]);
        }

        // Pass 2: identity, late fields, position, furniture
        var identities = new List<(PageIdentity Id, PageTemplate Template, List<Entry> Rows)>();
        for (var i = 0; i < pageEntries.Count; i++)
        {
            var rows = pageEntries[i];
            var template = rows.Count > 0 ? rows[0].Template : firstTemplate;
            var partIndex = rows.Count > 0 ? rows[0].PartIndex : 0;
            var partId = parts.Count > 0 ? parts[Math.Min(partIndex, parts.Count - 1)].Id : "body";
            var number = i + 1;
            var side = number % 2 == 1 ? PageSide.Recto : PageSide.Verso;
            var role = rows.Count > 0 && rows[0].FirstOfPart ? PageRole.First : PageRole.Body;
            var label = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            identities.Add((new PageIdentity(number, side, partId, partIndex, role, MainRun, number, label), template, rows));
        }

        var total = identities.Count;
        var section = (Text: string.Empty, Number: string.Empty);
        var pages = new List<Page>(total);
        foreach (var (identity, template, rows) in identities)
        {
            // The current section is the last level-1 heading that starts on or before this page
            foreach (var mark in rows.Select(entry => entry.Row.Mark).Where(mark => mark is { Level: 1 }))
            {
                section = (mark!.Text, mark.Number ?? string.Empty);
            }

            var frame = template.Margins.Frame(template.Geometry, identity.Side);
            var area = ContentArea(template, context);
            var items = PlaceRows(rows.Select(entry => entry.Row).ToList(), frame.X, area.Top);

            var part = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["id"] = identity.PartId,
                ["index"] = (identity.PartIndex + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
            };
            var fields = new PageFieldContext(metadata, part, strict, identity, total, total, section.Text, section.Number);
            var layers = LayerPainters.Lower(template, identity.Side, identity.Role);
            items.AddRange(LayerPainters.Paint(layers, template, frame, fields, context));
            pages.Add(new Page(identity.PhysicalIndex, items) { Identity = identity });
        }

        var setup = theme.Templates.Count == 0
            ? theme.Page
            : new PageSetup(geometry.Width, geometry.Height, theme.Page.Margins);
        return new PageLayout(setup, pages, RemoveDuplicates(diagnostics));
    }

    /// <summary>
    ///     Makes the template that stands for the <c>Page</c> and <c>Furniture</c> of a theme without page templates.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The template.</returns>
    private static PageTemplate LegacyTemplate(Theme theme)
    {
        var page = theme.Page;
        var furniture = theme.Furniture;
        var margins = new Margins(
            Length.Points(page.Margins.Top),
            Length.Points(page.Margins.Right),
            Length.Points(page.Margins.Bottom),
            Length.Points(page.Margins.Left),
            Length.Zero,
            false);

        static SlotSet? Slots(RunningText? running)
        {
            if (running is null)
            {
                return null;
            }

            var cell = new SlotCell([running.Template], null);
            var row = running.Alignment switch
            {
                TextAlignment.Center => new SlotRow(null, cell, null),
                TextAlignment.Right => new SlotRow(null, null, cell),
                _ => new SlotRow(cell, null, null)
            };
            return new SlotSet(null, null, row, row, null, false);
        }

        return new PageTemplate(
            "default",
            new PageGeometry(page.Width, page.Height),
            margins,
            new ContentSpec(ContentValign.Top),
            Slots(furniture.Header),
            Slots(furniture.Footer),
            "furn",
            furniture.HeaderDistance,
            furniture.FooterDistance,
            []);
    }

    /// <summary>
    ///     Chooses the page template of a part.
    /// </summary>
    private static PageTemplate ChooseTemplate(
        PartInput? part,
        Theme theme,
        IReadOnlyDictionary<string, PageTemplate> templates,
        List<Diagnostic> diagnostics)
    {
        var name = part?.Template ?? theme.Defaults.ContentTemplate;
        if (templates.TryGetValue(name, out var found))
        {
            return found;
        }

        // The built-in default names the template 'body'; a theme that defines only 'default' still works
        if (part?.Template is not null)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Error,
                DiagnosticCodes.UnknownTemplate,
                $"The part '{part.Id}' uses the page template '{name}', which the theme does not define; the templates are {string.Join(", ", templates.Keys.OrderBy(key => key, StringComparer.Ordinal))}.",
                null,
                null));
        }

        return templates.TryGetValue("default", out var fallback) ? fallback : templates.Values.First();
    }

    /// <summary>
    ///     Computes the vertical extent of the content area of a template: the page between its margins, shortened where
    ///     the header or footer (with its rule) would otherwise reach into it.
    /// </summary>
    private static (double Top, double Bottom) ContentArea(PageTemplate template, FurnitureContext context)
    {
        var frame = template.Margins.Frame(template.Geometry, PageSide.Recto);
        var top = frame.Y;
        var bottom = frame.Y + frame.Height;

        if (template.Header is not null)
        {
            top = Math.Max(top, template.HeaderDistance + LayerPainters.ReservedHeight(template.Header, template, context));
        }

        if (template.Footer is not null)
        {
            bottom = Math.Min(bottom, template.Geometry.Height - template.FooterDistance - LayerPainters.ReservedHeight(template.Footer, template, context));
        }

        return (top, bottom);
    }

    /// <summary>
    ///     Decides which rows go on which page.
    /// </summary>
    private static List<List<Entry>> SplitIntoPages(
        IReadOnlyList<Entry> entries,
        Func<Entry, (double Top, double Bottom)> areaOf,
        Typography typography)
    {
        var pages = new List<List<Entry>>();
        var index = 0;
        while (index < entries.Count)
        {
            var (top, bottom) = areaOf(entries[index]);
            var available = bottom - top;

            // The first row of a page is always placed, even if it is taller than the page, so that layout progresses
            var used = entries[index].Row.Height;
            var next = index + 1;
            while (next < entries.Count
                && !entries[next].ForceBreak
                && used + entries[next].Row.GapBefore + entries[next].Row.Height <= available + Tolerance)
            {
                used += entries[next].Row.GapBefore + entries[next].Row.Height;
                next++;
            }

            // Rows up to (not including) 'next' fit; move the break earlier if the rules forbid breaking there
            var end = next < entries.Count && !entries[next].ForceBreak ? ChooseBreak(entries, index, next, typography) : next;
            pages.Add(entries.Skip(index).Take(end - index).ToList());
            index = end;
        }

        return pages;
    }

    /// <summary>
    ///     Chooses the row at which the next page starts, as late as the rules allow.
    /// </summary>
    private static int ChooseBreak(IReadOnlyList<Entry> entries, int first, int limit, Typography typography)
    {
        for (var candidate = limit; candidate > first; candidate--)
        {
            if (BreakAllowed(entries[candidate - 1].Row, typography))
            {
                return candidate;
            }
        }

        // No allowed break on this page (for example a heading followed by an unbreakable block that is too long):
        // break where the content stops fitting rather than loop or drop content
        return limit;
    }

    /// <summary>
    ///     Determines whether a page may break after a row.
    /// </summary>
    private static bool BreakAllowed(FlowRow row, Typography typography)
    {
        if (row.KeepWithNext)
        {
            return false;
        }

        // A break inside a paragraph (or code block) must leave enough lines on both sides
        var linesAbove = row.GroupLine + 1;
        var linesBelow = row.GroupLineCount - linesAbove;
        return linesBelow == 0 || (linesAbove >= typography.Orphans && linesBelow >= typography.Widows);
    }

    /// <summary>
    ///     Positions the rows of one page and converts them to placed items.
    /// </summary>
    private static List<PlacedItem> PlaceRows(List<FlowRow> rows, double left, double top)
    {
        var items = new List<PlacedItem>();
        var cursor = top;

        for (var i = 0; i < rows.Count; i++)
        {
            // The space above a row is dropped at the top of a page, where it would only waste room
            var row = rows[i];
            var gap = i == 0 ? 0 : row.GapBefore;
            var rowTop = cursor + gap;

            // Panels and rules go first so that the text of the row is drawn on top of them
            foreach (var item in row.Items)
            {
                switch (item)
                {
                    case RowFill fill:
                        var joins = fill.JoinsPrevious && i > 0;
                        var fillTop = joins ? rowTop - gap : rowTop;
                        items.Add(new PlacedFill(
                            new Area(left + fill.X, fillTop, fill.Width, row.Height + (joins ? gap : 0)),
                            fill.Color));
                        break;
                    case RowRule rule:
                        items.Add(new PlacedRule(new Area(left + rule.X, rowTop, rule.Width, row.Height), rule.Color));
                        break;
                }
            }

            foreach (var text in row.Items.OfType<RowText>())
            {
                AddText(items, text, left, rowTop);
            }

            cursor = rowTop + row.Height;
        }

        return items;
    }

    /// <summary>
    ///     Places one line of text and adds the clickable rectangles of its links.
    /// </summary>
    private static void AddText(List<PlacedItem> items, RowText text, double left, double rowTop)
    {
        // A blank line (for example an empty line of code) has nothing to draw
        var line = text.Line;
        if (line.Segments.Count == 0)
        {
            return;
        }

        // Lay the segments out from the origin; every space of a justified line carries its share of the extra width
        var runs = new List<PlacedRun>(line.Segments.Count);
        var x = left + text.X;
        foreach (var segment in line.Segments)
        {
            var width = segment.Width + (line.ExtraSpace * segment.Text.Count(c => c == ' '));
            var style = segment.Style;
            runs.Add(new PlacedRun(
                segment.Text,
                style.Face,
                style.Size,
                style.Color,
                x,
                width,
                style.Underline,
                style.Strikethrough,
                style.Background,
                style.Link));
            x += width;
        }

        var bounds = new Area(left + text.X, rowTop + text.Top, x - left - text.X, text.Height);
        items.Add(new PlacedText(bounds, rowTop + text.Top + text.Baseline, runs, line.ExtraSpace, ItemRole.Content, text.Node));

        // One clickable rectangle for each stretch of the line that belongs to the same link
        var start = 0;
        while (start < runs.Count)
        {
            var link = runs[start].Link;
            var end = start + 1;
            while (end < runs.Count && ReferenceEquals(runs[end].Link, link))
            {
                end++;
            }

            if (link is not null)
            {
                var linkLeft = runs[start].X;
                var linkRight = runs[end - 1].X + runs[end - 1].Width;
                items.Add(new PlacedLink(new Area(linkLeft, bounds.Y, linkRight - linkLeft, bounds.Height), link));
            }

            start = end;
        }
    }

    /// <summary>
    ///     Removes repeated diagnostics (the furniture of every page reports the same missing field).
    /// </summary>
    private static List<Diagnostic> RemoveDuplicates(List<Diagnostic> diagnostics)
    {
        var seen = new HashSet<(DiagnosticSeverity, string, string)>();
        return diagnostics.Where(d => seen.Add((d.Severity, d.Code, d.Message))).ToList();
    }
}
