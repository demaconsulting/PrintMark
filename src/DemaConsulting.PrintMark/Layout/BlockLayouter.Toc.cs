using System.Globalization;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Layout of the generated parts of the block layouter: the table of contents and the lists of figures and tables.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The width of a number column is the widest number of the level plus this share of the font size.
    /// </summary>
    private const double NumberGapEm = 0.6;

    /// <summary>
    ///     Added to the level of a level-1 appendix entry to name its own number column (the levels are below this).
    /// </summary>
    private const int AppendixColumn = 10;

    /// <summary>
    ///     The least width in points that the title of an entry keeps, however narrow the page is.
    /// </summary>
    private const double LeastTitleWidth = 30;

    /// <summary>
    ///     The space above an entry of a list of figures or tables in points when the style gives less.
    /// </summary>
    private const double ListEntrySpace = 3;

    /// <summary>
    ///     Lays out a table of contents or a list of figures or tables.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every entry is one structure element <c>TOCI</c> holding one <c>Link</c> to the destination, and all of its
    ///         text (number, title, leader, page label) belongs to that link, so the whole line is one clickable area. The
    ///         page label is right aligned at the right edge of the content, the leader dots of all entries end at the
    ///         same place so that they line up, and the numbers of one level start a column in which the titles line up.
    ///         Every line of an entry but the last stays with the next one, so an entry never splits across pages.
    ///     </para>
    /// </remarks>
    /// <param name="kind">The kind of the part: a table of contents or a list.</param>
    /// <param name="title">The title, or <see langword="null"/> for the default of the kind.</param>
    /// <param name="depth">The deepest heading level a table of contents lists, or <see langword="null"/> for the theme's depth.</param>
    /// <param name="items">The destinations of the document in order.</param>
    /// <param name="labels">The label of the page that each destination is on, by destination name; a missing one prints as 0.</param>
    /// <param name="contentWidth">The width of the content frame in points.</param>
    /// <returns>The rows of the part.</returns>
    public IReadOnlyList<FlowRow> LayoutGenerated(
        PartKind kind,
        string? title,
        int? depth,
        IReadOnlyList<NavMark> items,
        IReadOnlyDictionary<string, string> labels,
        double contentWidth)
    {
        _rows.Clear();
        _pending = 0;

        var isToc = kind == PartKind.Toc;
        var toc = _theme.Navigation.Toc;
        var limit = depth ?? toc.Depth;
        var wanted = kind switch
        {
            PartKind.ListOfFigures => NavKind.Figure,
            PartKind.ListOfTables => NavKind.Table,
            _ => NavKind.Heading
        };
        var entries = items.Where(item => item.Kind == wanted && (!isToc || item.Depth <= limit)).ToList();

        // The title is a heading of its own, outside the list and not a destination
        var defaultTitle = kind switch
        {
            PartKind.ListOfFigures => "List of Figures",
            PartKind.ListOfTables => "List of Tables",
            _ => toc.Title ?? "Contents"
        };
        var titleText = title is { Length: > 0 } ? title : defaultTitle;
        // The lists have their own title styles, which fall back to the style of the contents title
        var titleStyle = kind switch
        {
            PartKind.ListOfFigures => _theme.GetTitleStyle(ThemeKeys.StyleListOfFiguresTitle),
            PartKind.ListOfTables => _theme.GetTitleStyle(ThemeKeys.StyleListOfTablesTitle),
            _ => _theme.TocTitleStyle
        };
        var titleRun = CreateRunStyle(titleStyle.Text, null);
        var titleNode = new StructureNode(StructureKind.Heading, null, 1, outlineLevel: 1);
        AppendText(
            titleNode,
            [new TextItem(MakeShowable(titleRun.Face, TextTransforms.Apply(titleText, titleRun.Transform), null, null), titleRun)],
            titleStyle,
            new Frame(0, contentWidth, false, null, 0),
            titleStyle.SpaceBefore,
            titleStyle.SpaceAfter,
            true);

        if (entries.Count == 0)
        {
            var what = kind switch
            {
                PartKind.ListOfFigures => "list of figures is empty: the document has no figures with captions",
                PartKind.ListOfTables => "list of tables is empty: the document has no tables with captions",
                _ => $"table of contents is empty: the document has no headings up to level {limit}"
            };
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Info,
                DiagnosticCodes.NothingToList,
                $"The {what}.",
                null,
                null));
            return _rows.ToArray();
        }

        var tocNode = new StructureNode(StructureKind.Toc, null);
        var pages = entries.Select(entry => labels.TryGetValue(entry.Dest, out var label) ? label : "0").ToList();

        // Measure what the columns need: the widest page label, and the widest number of each level (a table of contents
        // without page numbers has no label column, and so reserves nothing for it)
        int LevelOf(NavMark entry) => isToc ? Math.Clamp(entry.Depth, 1, Theme.HeadingLevels) : 2;

        // The number column of a level is shared by its entries; the level-1 entries of appendices ("Appendix A") have a
        // column of their own, so that their long label does not widen the column of the numbers of the body
        int ColumnOf(NavMark entry) => LevelOf(entry) + (isToc && entry.IsAppendix && entry.Depth == 1 ? AppendixColumn : 0);
        var labelWidth = 0.0;
        var numberWidth = new Dictionary<int, double>();

        // What a stated number gap needs at least: the widest number of a level and one space of the entry font
        var numberNeed = new Dictionary<int, double>();
        var represented = new HashSet<int>();
        for (var i = 0; i < entries.Count; i++)
        {
            var level = LevelOf(entries[i]);
            var column = ColumnOf(entries[i]);
            represented.Add(column);
            var style = EntryStyle(isToc, level);
            var face = _fonts.Resolve(style.Text.Family, style.Text.Weight, style.Text.Italic);
            if (toc.PageNumbers)
            {
                labelWidth = Math.Max(labelWidth, TextMeasure.Width(face, pages[i], style.Text.Size, style.Text.LetterSpacing));
            }

            if (isToc && entries[i].Label.Length > 0)
            {
                var raw = TextMeasure.Width(face, Showable(face, entries[i].Label), style.Text.Size, style.Text.LetterSpacing);
                var width = raw + (style.Text.Size * NumberGapEm);
                numberWidth[column] = Math.Max(numberWidth.GetValueOrDefault(column), width);
                numberNeed[column] = Math.Max(numberNeed.GetValueOrDefault(column), raw + TextMeasure.Width(face, " ", style.Text.Size, style.Text.LetterSpacing));
            }
        }

        // A number gap states the column of the numbers of a level, which is never narrower than the widest number and one
        // space (the title always stands one space after its number; without a gap the column keeps 0.6 em after it); a level
        // whose entries have no numbers has no floor but keeps the column that was stated for it
        if (isToc && toc.NumberGap is { } numberGaps)
        {
            foreach (var column in represented)
            {
                numberWidth[column] = Math.Max(numberNeed.GetValueOrDefault(column), numberGaps.For(column % AppendixColumn));
            }
        }

        var reserved = toc.PageNumbers ? labelWidth + toc.PageGap : 0;

        // A drawn connector runs on from an entry to the next entry of its level, through the rows of the deeper entries between
        // them, so the entries of a level hang from one line; the stems that are open at an entry are kept here
        bool Drawn(int level) => isToc && toc.Connector is { Style: TocConnectorStyle.Line } line && line.Levels.Contains(level);
        bool RunsOn(int index)
        {
            var own = LevelOf(entries[index]);
            if (!Drawn(own))
            {
                return false;
            }

            var next = index + 1;
            while (next < entries.Count && LevelOf(entries[next]) > own)
            {
                next++;
            }

            return next < entries.Count && LevelOf(entries[next]) == own;
        }

        var openStems = new List<(double X, int Level, Rgb Color, double Width)>();
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var level = LevelOf(entry);
            openStems.RemoveAll(stem => stem.Level >= level);
            var style = EntryStyle(isToc, level);
            var itemNode = new StructureNode(StructureKind.TocItem, tocNode);
            var linkNode = new StructureNode(StructureKind.Link, itemNode, 0, null, dest: entry.Dest);
            var run = CreateRunStyle(style.Text, null) with { Link = linkNode };

            // The leader glyph is shown with the face of the entry like any other text: one the fonts cannot show is replaced
            // (and reported once) instead of being measured and drawn as a missing glyph
            var entryToc = toc.PageNumbers && toc.Leader != " " ? toc with { Leader = Showable(run.Face, toc.Leader) } : toc;
            var indent = isToc ? style.Indent ?? ((level - 1) * toc.Indent) : 0;
            var numberColumn = isToc ? numberWidth.GetValueOrDefault(ColumnOf(entry)) : 0;
            var number = isToc ? Showable(run.Face, entry.Label) : string.Empty;

            // The connector goes before the number; the title lines up after both. A glyph (and the space after it) is text;
            // a drawn connector reserves its length instead and is drawn as hairlines on the first line
            var connector = isToc && toc.Connector is { } candidate && candidate.Levels.Contains(level) ? candidate : null;
            var drawn = connector is { Style: TocConnectorStyle.Line };
            var connectorRun = connector is null ? run : run with { Color = connector.Color ?? run.Color };
            var connectorText = connector is null || drawn ? string.Empty : Showable(run.Face, connector.Glyph) + " ";
            var connectorWidth = 0.0;
            if (connector is not null)
            {
                connectorWidth = drawn ? connector.Length ?? style.Text.Size : run.Measure(connectorText);
            }


            // The letters of the title change as the entry style says; the label of a list entry and the number do not
            var shown = TextTransforms.Apply(entry.Text, run.Transform);
            var text = isToc || entry.Label.Length == 0 ? shown : entry.Label + " " + shown;
            var titleWidth = Math.Max(contentWidth - indent - connectorWidth - numberColumn - reserved, LeastTitleWidth);

            // The title is laid out as lines of text like any other text, so the math of a heading or caption is drawn in it
            List<IInlineItem> titleItems;
            if (entry.Content is { } titleContent && entry.Origin is { } origin)
            {
                titleItems = [];
                if (!isToc && entry.Label.Length > 0)
                {
                    titleItems.Add(new TextItem(MakeShowable(run.Face, entry.Label + " ", null, null), run));
                }

                FlattenTitle(titleContent, run, itemNode, origin, titleItems);
            }
            else
            {
                titleItems = [new TextItem(MakeShowable(run.Face, text, null, null), run)];
            }

            var lines = LineBreaker.Break(FitPictures(titleItems, titleWidth), titleWidth, false);
            if (lines.Count == 0)
            {
                lines = [new TextLine([], 0, 0)];
            }

            var lineHeight = style.Text.LineHeight * style.Text.Size;
            var baseline = run.Face.BaselineOffset(style.Text.Size, lineHeight);
            var runsOn = drawn && RunsOn(i);
            for (var l = 0; l < lines.Count; l++)
            {
                var last = l == lines.Count - 1;
                var segments = new List<LineSegment>();

                // The first line starts with the connector and the number, and the lines of the title start in the
                // column after them
                var x = indent;
                var used = 0.0;
                if (l == 0 && (number.Length > 0 || connector is not null))
                {
                    if (drawn)
                    {
                        AddSpace(segments, run, connectorWidth);
                        used = connectorWidth;
                    }
                    else if (connector is not null)
                    {
                        segments.Add(new LineSegment(connectorText, connectorRun, connectorWidth));
                        used = connectorWidth;
                    }

                    if (number.Length > 0)
                    {
                        var width = run.Measure(number);
                        segments.Add(new LineSegment(number, run, width));
                        used += width;
                    }

                    AddSpace(segments, run, connectorWidth + numberColumn - used);
                    used = connectorWidth + numberColumn;
                }
                else
                {
                    x += connectorWidth + numberColumn;
                }

                segments.AddRange(lines[l].Segments);
                used += lines[l].Width;
                if (last && toc.PageNumbers)
                {
                    AddLeaderAndPage(segments, run, entryToc, x, used, contentWidth, reserved, pages[i]);
                }

                var width2 = segments.Sum(segment => segment.Width);
                var entryLine = new TextLine(segments, width2, 0);

                // A line with equations is cut into pieces of text and the equations; the row grows for a tall one
                var grow = 0.0;
                var rowHeight = lineHeight;
                IRowItem[] entryItems = [new RowText(x, 0, lineHeight, baseline, entryLine, itemNode)];
                if (segments.Any(segment => segment.Picture is not null))
                {
                    entryItems = ImageLineItems(entryLine, x, lineHeight, baseline, itemNode, out grow, out var growDown);
                    rowHeight = lineHeight + grow + growDown;
                }

                var rowItems = new List<IRowItem>(openStems.Select(open => (IRowItem)new RowStem(open.X, open.Width, rowHeight, open.Color, true)));
                if (drawn && l == 0)
                {
                    rowItems.AddRange(ConnectorLines(connector!, connectorRun.Color, indent, connectorWidth, baseline + grow, style.Text.Size, runsOn ? rowHeight : null));
                }
                else if (runsOn)
                {
                    rowItems.Add(new RowStem(indent, connector!.Width, rowHeight, connectorRun.Color, true));
                }

                rowItems.AddRange(entryItems);
                var spaceBefore = isToc ? style.SpaceBefore : Math.Max(style.SpaceBefore, ListEntrySpace);
                var gap = l == 0 ? Math.Max(_pending, spaceBefore) : 0;
                _rows.Add(new FlowRow(gap, rowHeight, rowItems, !last, l, lines.Count));
            }

            if (runsOn)
            {
                openStems.Add((indent, level, connectorRun.Color, connector!.Width));
            }

            _pending = style.SpaceAfter;
        }

        return _rows.ToArray();
    }

    /// <summary>
    ///     The height of the horizontal tick of a drawn connector above the baseline, as a share of the font size: about the
    ///     middle of the lower case letters.
    /// </summary>
    private const double ConnectorTickRise = 0.26;

    /// <summary>
    ///     Makes the hairlines of a drawn connector: a vertical stem from the top of the row (and over the space above it,
    ///     unless a page begins there) to a horizontal tick that runs from the stem to the number. The stem ends at the tick,
    ///     or runs on to the bottom of the row when the entry has a next entry of its level.
    /// </summary>
    /// <param name="connector">The connector.</param>
    /// <param name="color">The color of the hairlines.</param>
    /// <param name="x">The left edge of the entry.</param>
    /// <param name="length">The width reserved before the number.</param>
    /// <param name="baseline">The distance of the baseline of the first line from the top of the row.</param>
    /// <param name="size">The font size of the entry.</param>
    /// <param name="runsOnTo">The height of the row when the stem runs on to its bottom, or <see langword="null"/> to end it at the tick.</param>
    /// <returns>The stem and the tick, drawn under the text of the row.</returns>
    private static IRowItem[] ConnectorLines(TocConnector connector, Rgb color, double x, double length, double baseline, double size, double? runsOnTo)
    {
        var tickTop = baseline - (ConnectorTickRise * size) - (connector.Width / 2);
        return
        [
            new RowStem(x, connector.Width, runsOnTo ?? tickTop + connector.Width, color, true),
            new RowBox(x, tickTop, length, connector.Width, color)
        ];
    }

    /// <summary>
    ///     Gets the style of the entries of a level; the lists use the plain second level.
    /// </summary>
    private BlockStyle EntryStyle(bool isToc, int level) => _theme.GetTocEntryStyle(isToc ? level : 2);

    /// <summary>
    ///     Makes text showable with a face, reporting what it could not show as everywhere else.
    /// </summary>
    private string Showable(FontFace face, string text) => MakeShowable(face, text, null, null);

    /// <summary>
    ///     Adds a stretch of empty space to a line as a segment of explicit width.
    /// </summary>
    private static void AddSpace(List<LineSegment> segments, RunStyle run, double width)
    {
        if (width > 0.001)
        {
            segments.Add(new LineSegment(" ", run, width));
        }
    }

    /// <summary>
    ///     Adds the leader of a stated spacing: the space up to its start and one segment of the leader character.
    /// </summary>
    /// <param name="segments">The segments of the line so far.</param>
    /// <param name="run">The run style of the entry.</param>
    /// <param name="toc">The table of contents style.</param>
    /// <param name="spacing">The distance from the start of one character to the start of the next, in points.</param>
    /// <param name="end">The right end of the line so far, from the left edge of the content.</param>
    /// <param name="leaderEnd">The right end of the leader column, before the page gap.</param>
    private static void AddPitchedLeader(List<LineSegment> segments, RunStyle run, TocStyle toc, double spacing, double end, double leaderEnd)
    {
        if (toc.Leader == " ")
        {
            return;
        }

        // Characters never overlap: the pitch is at least the advance of the character
        var advance = run.Measure(toc.Leader);
        var pitch = Math.Max(spacing, advance);
        var count = pitch > 0 ? (int)Math.Floor((leaderEnd - toc.PageGap - end) / pitch) : 0;
        if (count > 0)
        {
            var leaderStart = leaderEnd - toc.PageGap - (count * pitch);
            AddSpace(segments, run, leaderStart - end);
            var spaced = run with { LetterSpacing = run.LetterSpacing + (pitch - advance) };
            segments.Add(new LineSegment(string.Concat(Enumerable.Repeat(toc.Leader, count)), spaced, count * pitch));
        }
    }

    /// <summary>
    ///     Adds the leader and the page label to the last line of an entry: the dots end at the same place on every line
    ///     (before the widest label), and the label ends at the right edge.
    /// </summary>
    /// <param name="segments">The segments of the line so far.</param>
    /// <param name="run">The run style of the entry.</param>
    /// <param name="toc">The table of contents style.</param>
    /// <param name="x">The left edge of the line.</param>
    /// <param name="used">The width of the line so far.</param>
    /// <param name="contentWidth">The width of the content frame.</param>
    /// <param name="reserved">The width of the page label column: the widest label plus the page gap.</param>
    /// <param name="page">The page label of the entry.</param>
    private static void AddLeaderAndPage(
        List<LineSegment> segments,
        RunStyle run,
        TocStyle toc,
        double x,
        double used,
        double contentWidth,
        double reserved,
        string page)
    {
        var pageWidth = run.Measure(page);
        var labelStart = contentWidth - pageWidth;
        var leaderEnd = contentWidth - reserved + toc.PageGap;
        var end = x + used;

        // A stated spacing sets the distance from one leader character to the next: one run of the characters whose letter
        // spacing makes up the difference, ending a page gap before the widest label on every line
        if (toc.LeaderSpacing is { } spacing)
        {
            AddPitchedLeader(segments, run, toc, spacing, end, leaderEnd);
            end = segments.Sum(segment => segment.Width) + x;
            AddSpace(segments, run, labelStart - end);
            segments.Add(new LineSegment(page, run, pageWidth));
            return;
        }

        // The leader is a run of "dot and space" units that ends at the same place on every line
        var unit = toc.Leader == " " ? string.Empty : toc.Leader + " ";
        var unitWidth = unit.Length == 0 ? 0 : run.Measure(unit);
        var count = unitWidth > 0 ? (int)Math.Floor((leaderEnd - toc.PageGap - end) / unitWidth) : 0;
        if (count > 0)
        {
            var leaderStart = leaderEnd - (count * unitWidth);
            AddSpace(segments, run, leaderStart - end);
            segments.Add(new LineSegment(string.Concat(Enumerable.Repeat(unit, count)), run, count * unitWidth));
            end = leaderEnd;
        }

        AddSpace(segments, run, labelStart - end);
        segments.Add(new LineSegment(page, run, pageWidth));
    }
}
