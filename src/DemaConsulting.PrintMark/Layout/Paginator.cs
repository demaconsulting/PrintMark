using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Places the rows of a document on pages and adds the running header and footer: the entry point of the layout
///     stage.
/// </summary>
/// <remarks>
///     <para>
///         The paginator exists to hold every decision about where pages end: how much room a page has, which rows may
///         be separated, and what repeats on every page. It asks <see cref="BlockLayouter"/> for the rows of the
///         document and then fills pages top to bottom.
///     </para>
///     <para>
///         A page break goes as late as possible, but never between a row and the next one when the row asks to stay with
///         it (headings), and never so that a paragraph leaves fewer than two lines at the bottom of a page or at the top
///         of the next one (orphans and widows). When no such position exists on a page, the rule gives way and the
///         page breaks where the content stops fitting, so that every row is placed and layout always ends.
///     </para>
///     <para>
///         The function is pure: the same document, theme, fonts, and title always give the same layout. This is what
///         allows later features that depend on page numbers (a table of contents) to run it twice.
///     </para>
/// </remarks>
internal static class Paginator
{
    /// <summary>
    ///     The least number of lines of a paragraph that may stay at the bottom of a page (orphan control).
    /// </summary>
    private const int MinimumOrphanLines = 2;

    /// <summary>
    ///     The least number of lines of a paragraph that may move to the top of the next page (widow control).
    /// </summary>
    private const int MinimumWidowLines = 2;

    /// <summary>
    ///     Tolerance in points when testing whether a row still fits, so that rounding cannot push a row that fits
    ///     exactly to the next page.
    /// </summary>
    private const double Tolerance = 0.001;

    /// <summary>
    ///     The ellipsis that marks running text that was shortened to fit.
    /// </summary>
    private const string Ellipsis = "\u2026";

    /// <summary>
    ///     Lays a document out as pages.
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
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(title);

        // Step 1: measure and arrange every block as rows, independent of the pages
        var layouter = new BlockLayouter(theme, fonts);
        var rows = layouter.Layout(document);

        // Step 2: decide which rows go on which page
        var area = ContentArea(theme);
        var pageRows = SplitIntoPages(rows, area.Bottom - area.Top);

        // Step 3: position the rows of each page and add the running header and footer
        var pages = new List<Page>(pageRows.Count);
        for (var i = 0; i < pageRows.Count; i++)
        {
            var items = PlaceRows(pageRows[i], theme.Page, area.Top);
            AddRunningText(items, theme, fonts, layouter, title, i + 1, pageRows.Count);
            pages.Add(new Page(i + 1, items));
        }

        return new PageLayout(theme.Page, pages, layouter.Diagnostics);
    }

    /// <summary>
    ///     Computes the vertical extent of the content area: the page between its margins, shortened where the running
    ///     header or footer would otherwise reach into it.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The distances of the top and bottom edges of the content area from the top of the page.</returns>
    private static (double Top, double Bottom) ContentArea(Theme theme)
    {
        var page = theme.Page;
        var top = page.Margins.Top;
        var bottom = page.Height - page.Margins.Bottom;

        // Reserve the space that header and footer occupy, in case they were placed so close to the content that the
        // margin alone would not keep them apart
        var furniture = theme.Furniture;
        var lineHeight = furniture.Text.LineHeight * furniture.Text.Size;
        if (furniture.Header is not null)
        {
            top = Math.Max(top, furniture.HeaderDistance + lineHeight);
        }

        if (furniture.Footer is not null)
        {
            bottom = Math.Min(bottom, page.Height - furniture.FooterDistance - lineHeight);
        }

        return (top, bottom);
    }

    /// <summary>
    ///     Decides which rows go on which page.
    /// </summary>
    /// <param name="rows">All rows in reading order.</param>
    /// <param name="available">The height of the content area in points.</param>
    /// <returns>The rows of each page in order; one empty page when there are no rows.</returns>
    private static List<List<FlowRow>> SplitIntoPages(IReadOnlyList<FlowRow> rows, double available)
    {
        var pages = new List<List<FlowRow>>();
        var index = 0;
        while (index < rows.Count)
        {
            // The first row of a page is always placed, even if it is taller than the page, so that layout progresses
            var used = rows[index].Height;
            var next = index + 1;
            while (next < rows.Count && used + rows[next].GapBefore + rows[next].Height <= available + Tolerance)
            {
                used += rows[next].GapBefore + rows[next].Height;
                next++;
            }

            // Rows up to (not including) 'next' fit; move the break earlier if the rules forbid breaking there
            var end = next < rows.Count ? ChooseBreak(rows, index, next) : next;
            pages.Add(rows.Skip(index).Take(end - index).ToList());
            index = end;
        }

        // A document without content still has one (blank) page, which carries the header and footer
        if (pages.Count == 0)
        {
            pages.Add([]);
        }

        return pages;
    }

    /// <summary>
    ///     Chooses the row at which the next page starts, as late as the rules allow.
    /// </summary>
    /// <param name="rows">All rows.</param>
    /// <param name="first">The index of the first row of the page.</param>
    /// <param name="limit">The index of the first row that does not fit on the page.</param>
    /// <returns>
    ///     The index of the first row of the next page: the latest allowed break not after <paramref name="limit"/> and
    ///     after <paramref name="first"/>, or <paramref name="limit"/> when the rules allow none.
    /// </returns>
    private static int ChooseBreak(IReadOnlyList<FlowRow> rows, int first, int limit)
    {
        for (var candidate = limit; candidate > first; candidate--)
        {
            if (BreakAllowed(rows[candidate - 1]))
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
    /// <param name="row">The last row that would stay on the page.</param>
    /// <returns><see langword="true"/> when the break respects keep-with-next and widow and orphan control.</returns>
    private static bool BreakAllowed(FlowRow row)
    {
        if (row.KeepWithNext)
        {
            return false;
        }

        // A break inside a paragraph (or code block) must leave enough lines on both sides
        var linesAbove = row.GroupLine + 1;
        var linesBelow = row.GroupLineCount - linesAbove;
        return linesBelow == 0 || (linesAbove >= MinimumOrphanLines && linesBelow >= MinimumWidowLines);
    }

    /// <summary>
    ///     Positions the rows of one page and converts them to placed items.
    /// </summary>
    /// <param name="rows">The rows of the page.</param>
    /// <param name="setup">The page geometry.</param>
    /// <param name="top">The distance of the content area from the top of the page.</param>
    /// <returns>The items in drawing order: for each row its panels, rules, and text, in reading order.</returns>
    private static List<PlacedItem> PlaceRows(List<FlowRow> rows, PageSetup setup, double top)
    {
        var items = new List<PlacedItem>();
        var left = setup.Margins.Left;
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
                            new Box(left + fill.X, fillTop, fill.Width, row.Height + (joins ? gap : 0)),
                            fill.Color));
                        break;
                    case RowRule rule:
                        items.Add(new PlacedRule(new Box(left + rule.X, rowTop, rule.Width, row.Height), rule.Color));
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
    /// <param name="items">The list of the page that receives the items.</param>
    /// <param name="text">The line, relative to its row.</param>
    /// <param name="left">The distance of the content area from the left edge of the page.</param>
    /// <param name="rowTop">The distance of the row from the top of the page.</param>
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

        var bounds = new Box(left + text.X, rowTop + text.Top, x - left - text.X, text.Height);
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
                items.Add(new PlacedLink(new Box(linkLeft, bounds.Y, linkRight - linkLeft, bounds.Height), link));
            }

            start = end;
        }
    }

    /// <summary>
    ///     Adds the running header and footer of a page.
    /// </summary>
    /// <param name="items">The list of the page that receives the items.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="fonts">The fonts.</param>
    /// <param name="layouter">The block layouter, which reports characters that cannot be shown.</param>
    /// <param name="title">The document title.</param>
    /// <param name="number">The page number.</param>
    /// <param name="count">The number of pages.</param>
    private static void AddRunningText(
        List<PlacedItem> items,
        Theme theme,
        FontLibrary fonts,
        BlockLayouter layouter,
        string title,
        int number,
        int count)
    {
        var furniture = theme.Furniture;
        var style = furniture.Text;
        var face = fonts.Resolve(style.Family, style.Bold, style.Italic);
        var lineHeight = style.LineHeight * style.Size;

        if (furniture.Header is { } header)
        {
            var top = furniture.HeaderDistance;
            AddRunningLine(items, header, ItemRole.Header, top, theme, face, layouter, title, number, count);
        }

        if (furniture.Footer is { } footer)
        {
            var top = theme.Page.Height - furniture.FooterDistance - lineHeight;
            AddRunningLine(items, footer, ItemRole.Footer, top, theme, face, layouter, title, number, count);
        }
    }

    /// <summary>
    ///     Adds one line of running text: fills in its fields, shortens it to fit, and places it by its alignment.
    /// </summary>
    /// <param name="items">The list of the page that receives the item.</param>
    /// <param name="running">The running text definition.</param>
    /// <param name="role">Whether it is the header or the footer.</param>
    /// <param name="top">The distance of the top of the line from the top of the page.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="face">The face of the running text.</param>
    /// <param name="layouter">The block layouter, which reports characters that cannot be shown.</param>
    /// <param name="title">The document title.</param>
    /// <param name="number">The page number.</param>
    /// <param name="count">The number of pages.</param>
    private static void AddRunningLine(
        List<PlacedItem> items,
        RunningText running,
        ItemRole role,
        double top,
        Theme theme,
        FontFace face,
        BlockLayouter layouter,
        string title,
        int number,
        int count)
    {
        var style = theme.Furniture.Text;
        var page = theme.Page;

        // Fill in the fields; the title comes from the author, so it is made showable and may need shortening
        var text = running.Template
            .Replace("{title}", title, StringComparison.Ordinal)
            .Replace("{page}", number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{pages}", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        text = layouter.MakeShowable(face, CollapseWhitespace(text), null, null);
        text = FitToWidth(text, face, style.Size, page.ContentWidth);
        if (text.Length == 0)
        {
            return;
        }

        var width = face.Measure(text, style.Size);
        var x = running.Alignment switch
        {
            TextAlignment.Center => page.Margins.Left + ((page.ContentWidth - width) / 2),
            TextAlignment.Right => page.Width - page.Margins.Right - width,
            _ => page.Margins.Left
        };

        var lineHeight = style.LineHeight * style.Size;
        var baseline = top + face.BaselineOffset(style.Size, lineHeight);
        var run = new PlacedRun(text, face, style.Size, style.Color, x, width, false, false, null, null);
        items.Add(new PlacedText(new Box(x, top, width, lineHeight), baseline, [run], 0, role, null));
    }

    /// <summary>
    ///     Folds every run of white space into one space and trims the ends, so that a title with line breaks or leading
    ///     spaces cannot disturb the one-line running text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text on one line.</returns>
    private static string CollapseWhitespace(string text)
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
    private static string FitToWidth(string text, FontFace face, double size, double width)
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
}
