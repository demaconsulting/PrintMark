using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Table layout of the block layouter: turns a table into rows, one row per line of the tallest cell of each table
///     row, so that the paginator can keep table rows whole and still split a row that is taller than a page.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The number of numbered table captions so far; the number of the next one is this plus one.
    /// </summary>
    private int _tableNumber;

    /// <summary>
    ///     The number of table destinations (<c>pm:table-n</c>) named so far; the next caption takes this plus one.
    /// </summary>
    private int _tableDestinations;

    /// <summary>
    ///     One cell of a table as it is laid out.
    /// </summary>
    /// <param name="Node">The structure element of the cell.</param>
    /// <param name="Column">The zero-based first column of the cell.</param>
    /// <param name="Span">The number of columns of the cell.</param>
    /// <param name="Items">The flat inline content of the cell.</param>
    private sealed record CellPlan(StructureNode Node, int Column, int Span, List<IInlineItem> Items);

    /// <summary>
    ///     One row of a table as it is laid out.
    /// </summary>
    /// <param name="IsHeader">Whether the row is a header row.</param>
    /// <param name="BodyIndex">The zero-based index among the body rows (0 for a header row).</param>
    /// <param name="Cells">The cells, left to right, covering every column.</param>
    /// <param name="Group">The structure cells of the row in reading order.</param>
    private sealed record RowPlan(bool IsHeader, int BodyIndex, List<CellPlan> Cells, TableRowGroup Group);

    /// <summary>
    ///     Lays out a table with its caption.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="frame">Where the table is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutTable(TableBlock table, Frame frame, StructureNode? parent)
    {
        var style = _theme.EffectiveTable;
        var captionStyle = _theme.EffectiveCaption;
        var padSides = style.PadLeft + style.PadRight;

        // The table node carries where the table was written, so a finding about the table in the finished file (PM0011) can
        // name the source file and line
        var tableNode = new StructureNode(StructureKind.Table, parent) { SourceName = table.SourceName, Line = table.Line };
        var headNode = table.Header.Count > 0 ? new StructureNode(StructureKind.TableHead, tableNode) : null;
        var bodyNode = table.Body.Count > 0 ? new StructureNode(StructureKind.TableBody, tableNode) : null;

        // Text styles of body and header cells
        var headerText = style.Text with
        {
            Weight = style.HeaderBold ? FontWeight.Strong(style.Text.Weight) : style.Text.Weight,
            Color = style.HeaderColor,
            Size = style.HeaderSize ?? style.Text.Size
        };
        var bodyRun = CreateRunStyle(style.Text, frame.TextColor) with { BreakTokens = style.BreakTokens };
        var headerRun = CreateRunStyle(headerText, null) with { BreakTokens = style.BreakTokens };

        // Plan every row: cell nodes, flat content, and padding cells for columns a short row does not reach
        var columnCount = Math.Max(
            table.Columns.Count,
            table.Header.Concat(table.Body).Select(row => row.Cells.Sum(cell => Math.Max(cell.ColumnSpan, 1))).DefaultIfEmpty(0).Max());
        if (columnCount == 0)
        {
            return;
        }

        var plans = new List<RowPlan>();
        foreach (var (rows, isHeader) in new[] { (table.Header, true), (table.Body, false) })
        {
            for (var r = 0; r < rows.Count; r++)
            {
                plans.Add(PlanRow(table, rows[r], isHeader, r, isHeader ? headNode! : bodyNode!, isHeader ? headerRun : bodyRun, columnCount));
            }
        }

        // Column widths from the content, or from the widths the source gave. The break ladder decides how narrow a column
        // may get (see TableLayouter.Fit); when even one character per line does not fit, the text of the table is scaled
        // down until the floors fit, and the rows are measured again
        var relative = table.Columns.Count == columnCount && table.Columns.All(column => column.RelativeWidth is > 0)
            ? table.Columns.Select(column => column.RelativeWidth).ToArray()
            : null;
        var available = style.WidthFraction is { } fraction ? frame.Width * fraction : frame.Width;
        var tiers = MeasureTableTiers(plans, columnCount, padSides);
        var fit = TableLayouter.Fit(tiers, relative, available, style.FullWidth);
        var scaledText = fit.NeedsScaling;
        if (scaledText)
        {
            var scale = 1.0;
            var scaledPlans = plans;
            var scaledStyle = style;
            for (var pass = 0; pass < MaxScalePasses; pass++)
            {
                // A little less than the closed form, so that rounding and the fixed 1 point floor of a column never leave
                // the floors wider than the table
                scale *= fit.Scale * ScaleMargin;
                scaledStyle = ScaleTableStyle(style, scale);
                scaledPlans = plans.Select(plan => plan with { Cells = plan.Cells.Select(cell => cell with { Items = ScaleItems(cell.Items, scale) }).ToList() }).ToList();
                tiers = MeasureTableTiers(scaledPlans, columnCount, scaledStyle.PadLeft + scaledStyle.PadRight);
                fit = TableLayouter.Fit(tiers, relative, available, style.FullWidth);
                if (!fit.NeedsScaling)
                {
                    break;
                }
            }

            plans = scaledPlans;
            style = scaledStyle;
            headerText = style.Text with
            {
                Weight = style.HeaderBold ? FontWeight.Strong(style.Text.Weight) : style.Text.Weight,
                Color = style.HeaderColor,
                Size = style.HeaderSize ?? style.Text.Size
            };
        }

        var widths = fit.Widths;
        if (scaledText)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TableTooNarrow,
                "The table has too many columns for the width of the page: the table cannot fit one character per line in every column; text is scaled. Use a landscape part or fewer columns.",
                table.SourceName,
                table.Line));
        }
        else if (fit.BreaksCharacters)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TableTooNarrow,
                "The columns of the table are too narrow for their longest words, even where long words break at their natural points and hyphens, so some words are broken between characters; shorten the text, use fewer columns or a smaller table font, or use a landscape part.",
                table.SourceName,
                table.Line));
        }

        var columnX = new double[columnCount + 1];
        columnX[0] = frame.X;
        for (var i = 0; i < columnCount; i++)
        {
            columnX[i + 1] = columnX[i] + widths[i];
        }

        // Caption: its text, the number it takes, and where it goes
        var captionAbove = style.CaptionPosition == CaptionPosition.Above;
        var captionNode = table.Caption is { Count: > 0 } ? new StructureNode(StructureKind.Caption, tableNode) : null;
        var captionLabel = string.Empty;
        var captionItems = captionNode is null ? null : BuildCaption(table.Caption!, style.Number, style.Label, captionStyle, captionNode, table, ref _tableNumber, out captionLabel);
        var captionNav = captionNode is null ? null : CaptionNav(NavKind.Table, table.Caption!, captionLabel, table);
        RegisterCaptionLabel(table.Label, LabelKind.Table, captionNode is not null && style.Number ? _tableNumber : 0, captionNav?.Dest, table.Caption, table);
        if (captionItems is not null && captionAbove)
        {
            AppendText(
                captionNode!,
                captionItems,
                captionStyle.Block,
                frame,
                Math.Max(style.SpaceBefore, captionStyle.Block.SpaceBefore),
                captionStyle.Block.SpaceAfter,
                true,
                nav: captionNav);
        }

        var flow = new TableFlow();
        var firstGap = captionItems is not null && captionAbove ? _pending : Math.Max(_pending, style.SpaceBefore);
        var headerRows = new List<FlowRow>();
        var captionBelow = captionItems is not null && !captionAbove;
        var bodyCount = table.Body.Count;
        for (var p = 0; p < plans.Count; p++)
        {
            var plan = plans[p];
            var slices = BuildRowSlices(
                plan,
                p,
                plans.Count,
                bodyCount,
                captionBelow,
                style,
                plan.IsHeader ? headerText : style.Text,
                columnX,
                table.Columns,
                p == 0 ? firstGap : 0,
                flow);
            _rows.AddRange(slices);
            if (plan.IsHeader)
            {
                headerRows.AddRange(slices);
            }
        }

        // The repeated header is a copy that is drawn but not part of the structure
        if (style.RepeatHeader && headerRows.Count > 0)
        {
            flow.RepeatHeader = headerRows
                .Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null })
                .ToArray();
        }

        _pending = style.SpaceAfter;
        if (captionBelow)
        {
            _pending = 0;
            var captionStart = _rows.Count;
            AppendText(captionNode!, captionItems!, captionStyle.Block, frame, captionStyle.Block.SpaceBefore, captionStyle.Block.SpaceAfter, false, nav: captionNav);
            KeepRowsTogether(captionStart);
            _pending = Math.Max(_pending, style.SpaceAfter);
        }
    }

    /// <summary>
    ///     The most times that the text of a table is scaled and measured again before the widths are taken as they are.
    /// </summary>
    private const int MaxScalePasses = 4;

    /// <summary>
    ///     The share of the closed-form scale that is applied, so that rounding and the fixed 1 point minimum of a column
    ///     never leave the one-glyph floors wider than the table.
    /// </summary>
    private const double ScaleMargin = 0.999;

    /// <summary>
    ///     Measures the columns of a table at every rung of the break ladder from the flat content of its cells.
    /// </summary>
    /// <param name="plans">The planned rows.</param>
    /// <param name="columnCount">The number of columns.</param>
    /// <param name="padSides">The padding left and right of the text of a cell.</param>
    /// <returns>The widths of the columns at the rungs.</returns>
    private static TableLayouter.ColumnTiers MeasureTableTiers(List<RowPlan> plans, int columnCount, double padSides)
    {
        var measures = new List<TableLayouter.CellMeasure>();
        foreach (var cell in plans.SelectMany(plan => plan.Cells))
        {
            var ladder = LineBreaker.NaturalWidthsLadder(cell.Items);
            measures.Add(new TableLayouter.CellMeasure(
                cell.Column,
                cell.Span,
                ladder.Whole + padSides,
                ladder.Max + padSides,
                ladder.Hint + padSides,
                ladder.Natural + padSides,
                ladder.Hyphen + padSides,
                ladder.Glyph + padSides));
        }

        return TableLayouter.MeasureColumnTiers(columnCount, measures, padSides + 1);
    }

    /// <summary>
    ///     Scales the text and the padding of a table style by one factor.
    /// </summary>
    /// <param name="style">The table style.</param>
    /// <param name="scale">The factor, at most 1.</param>
    /// <returns>The style with the sizes of the text and of the header text, the letter spacing, and the padding scaled.</returns>
    private static TableStyle ScaleTableStyle(TableStyle style, double scale) =>
        style with
        {
            Text = style.Text with { Size = style.Text.Size * scale, LetterSpacing = style.Text.LetterSpacing * scale },
            HeaderSize = style.HeaderSize * scale,
            PaddingVertical = style.PaddingVertical * scale,
            PaddingHorizontal = style.PaddingHorizontal * scale,
            CellPadding = style.CellPadding is { } pad
                ? new Insets(pad.Top * scale, pad.Right * scale, pad.Bottom * scale, pad.Left * scale)
                : null
        };

    /// <summary>
    ///     Scales the text and the pictures of the flat content of a cell by one factor: the size, letter spacing, and rise
    ///     of every style, and the size of every inline picture.
    /// </summary>
    /// <param name="items">The flat content.</param>
    /// <param name="scale">The factor, at most 1.</param>
    /// <returns>A copy of the content that is scaled.</returns>
    private static List<IInlineItem> ScaleItems(List<IInlineItem> items, double scale)
    {
        RunStyle Scaled(RunStyle run) => run with { Size = run.Size * scale, LetterSpacing = run.LetterSpacing * scale, Rise = run.Rise * scale };
        var scaled = new List<IInlineItem>(items.Count);
        foreach (var item in items)
        {
            scaled.Add(item switch
            {
                TextItem text => text with { Style = Scaled(text.Style) },
                InlineImageItem image => image with
                {
                    Width = image.Width * scale,
                    Picture = image.Picture with { Height = image.Picture.Height * scale, Descent = image.Picture.Descent * scale },
                    Style = Scaled(image.Style)
                },
                _ => item
            });
        }

        return scaled;
    }

    /// <summary>
    ///     Keeps the rows of a caption below its table or figure together: every row from <paramref name="start"/> on
    ///     except the last one stays on the page of the row after it, so that a page never breaks inside the caption.
    /// </summary>
    /// <remarks>
    ///     The row before the caption already stays with its first line; together this keeps the table or figure and
    ///     the whole caption on one page.
    /// </remarks>
    /// <param name="start">The index of the first row of the caption in the rows produced so far.</param>
    private void KeepRowsTogether(int start)
    {
        for (var i = start; i < _rows.Count - 1; i++)
        {
            _rows[i] = _rows[i] with { KeepWithNext = true };
        }
    }

    /// <summary>
    ///     Builds the caption content: the label with its number (when captions are numbered) and the caption text.
    /// </summary>
    /// <param name="caption">The caption inlines.</param>
    /// <param name="numbered">Whether the caption takes a number.</param>
    /// <param name="label">The label with <c>{n}</c> for the number.</param>
    /// <param name="captionStyle">The caption style.</param>
    /// <param name="node">The caption element.</param>
    /// <param name="block">The block the caption belongs to.</param>
    /// <param name="counter">The number counter, advanced when the caption takes a number.</param>
    /// <param name="labelText">Receives the label that the caption prints; empty when it takes no number.</param>
    /// <returns>The flat content of the caption.</returns>
    private List<IInlineItem> BuildCaption(
        IReadOnlyList<IInline> caption,
        bool numbered,
        string label,
        CaptionStyle captionStyle,
        StructureNode node,
        Block block,
        ref int counter,
        out string labelText)
    {
        var text = captionStyle.Block.Text;
        var run = CreateRunStyle(text, null);
        var items = new List<IInlineItem>();
        labelText = string.Empty;
        if (numbered)
        {
            counter++;
            labelText = label.Replace("{n}", counter.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
            var labelRun = captionStyle.LabelBold
                ? run with { Face = _fonts.Resolve(text.Family, FontWeight.Strong(text.Weight), text.Italic) }
                : run;
            AddText(labelText, labelRun, block, items);
        }

        Flatten(caption, run, node, block, items);
        return items;
    }

    /// <summary>
    ///     Makes the destination of a caption, so that a list of tables or figures (and a link) can go to it.
    /// </summary>
    /// <param name="kind">Table or figure.</param>
    /// <param name="caption">The caption inlines.</param>
    /// <param name="labelText">The label that the caption prints (empty when it takes no number).</param>
    /// <param name="block">The table or figure the caption is from, which names the place of the math of the caption in the table of contents.</param>
    /// <returns>The destination mark; its name counts the captions of the kind in the document.</returns>
    private NavMark CaptionNav(NavKind kind, IReadOnlyList<IInline> caption, string labelText, Block block)
    {
        var count = kind == NavKind.Table ? ++_tableDestinations : ++_figureDestinations;
        var plain = string.Join(' ', PlainOf(caption).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var name = kind == NavKind.Table ? "pm:table-" : "pm:figure-";

        // The list of tables or figures draws the math of a caption; the plain text is what the bookmarks and the search read
        return new NavMark(kind, name + count.ToString(CultureInfo.InvariantCulture), labelText.Trim(), plain, 0)
        {
            Content = InlineText.ContainsMath(caption) ? caption : null,
            Origin = block
        };
    }

    /// <summary>
    ///     Plans one table row: a structure element for the row and each cell, the flat content of the cells, and
    ///     empty cells for the columns a short row does not reach.
    /// </summary>
    private RowPlan PlanRow(
        TableBlock table,
        TableRowData row,
        bool isHeader,
        int index,
        StructureNode section,
        RunStyle run,
        int columnCount)
    {
        var rowNode = new StructureNode(StructureKind.TableRow, section);
        var cellKind = isHeader ? StructureKind.TableHeaderCell : StructureKind.TableCell;
        var cells = new List<CellPlan>();
        var column = 0;
        foreach (var cell in row.Cells)
        {
            var span = Math.Clamp(cell.ColumnSpan, 1, Math.Max(columnCount - column, 1));
            var node = new StructureNode(cellKind, rowNode, columnSpan: span);
            var items = new List<IInlineItem>();
            Flatten(cell.Content, run, node, table, items);
            cells.Add(new CellPlan(node, column, span, items));
            column += span;
        }

        // Every row of the structure has a cell for every column
        for (; column < columnCount; column++)
        {
            cells.Add(new CellPlan(new StructureNode(cellKind, rowNode), column, 1, []));
        }

        return new RowPlan(isHeader, isHeader ? 0 : index, cells, new TableRowGroup(cells.Select(cell => cell.Node).ToArray()));
    }

    /// <summary>
    ///     Builds the rows of one table row: one per line of its tallest cell, each carrying the fills, lines, and text of that line.
    /// </summary>
    private List<FlowRow> BuildRowSlices(
        RowPlan plan,
        int rowIndex,
        int rowTotal,
        int bodyCount,
        bool captionBelow,
        TableStyle style,
        TextStyle text,
        double[] columnX,
        IReadOnlyList<TableColumnInfo> columns,
        double gapBefore,
        TableFlow flow)
    {
        var padTop = style.PadTop;
        var padBottom = style.PadBottom;
        var padLeft = style.PadLeft;
        var padRight = style.PadRight;
        var tableX = columnX[0];
        var tableWidth = columnX[^1] - tableX;
        var lineHeight = text.LineHeight * text.Size;
        var baseline = _fonts.Resolve(text.Family, text.Weight, text.Italic).BaselineOffset(text.Size, lineHeight);

        // Wrap every cell to its width; the row is as tall as its tallest cell
        var wrapped = new List<IReadOnlyList<TextLine>>(plan.Cells.Count);
        foreach (var cell in plan.Cells)
        {
            var cellWidth = columnX[cell.Column + cell.Span] - columnX[cell.Column];
            wrapped.Add(LineBreaker.Break(FitPictures(cell.Items, Math.Max(cellWidth - (padLeft + padRight), 1)), Math.Max(cellWidth - (padLeft + padRight), 1), false));
        }

        var count = Math.Max(1, wrapped.Max(lines => lines.Count));

        // A row with equations has lines of different heights: a line is as tall as its tallest equation needs, and a cell
        // that is shifted down (middle or bottom alignment) is shifted by whole lines then, so that its lines stay in the slices
        var picturesInRow = wrapped.Any(lines => lines.Any(line => line.Segments.Any(segment => segment.Picture is not null)));

        var isLastRow = rowIndex == rowTotal - 1;
        var isFirstRow = rowIndex == 0;
        var lastHeader = plan.IsHeader && bodyCount > 0 && rowIndex == rowTotal - bodyCount - 1;
        (double Width, Rgb Color)? bottomLine = null;
        if (style.Borders != TableBorders.None)
        {
            if (isLastRow)
            {
                bottomLine = (style.OuterBorderWidth, style.OuterColor);
            }
            else if (lastHeader)
            {
                bottomLine = (style.HeaderRuleWidth, style.HeaderRuleColor);
            }
            else if (style.Borders is TableBorders.Horizontal or TableBorders.Grid)
            {
                bottomLine = (style.BorderWidth, style.BorderColor);
            }
        }

        var fill = plan.IsHeader ? style.HeaderFill : null;
        if (!plan.IsHeader && plan.BodyIndex % 2 == (style.StripeStart == StripeStart.Odd ? 0 : 1))
        {
            fill = style.StripeFill;
        }

        // The lines of a cell start at the top (or lower, in whole or half lines, for a middle or bottom aligned cell)
        var slack = style.CellValign switch
        {
            ContentValign.Middle => 1,
            ContentValign.Bottom => 2,
            _ => 0
        };
        var slices = new List<FlowRow>(count);

        // How far a cell is shifted down, in half lines: a row with equations shifts by whole lines
        int ShiftOf(int cellIndex)
        {
            var shift = slack * (count - wrapped[cellIndex].Count);
            return picturesInRow ? shift & ~1 : shift;
        }

        for (var s = 0; s < count; s++)
        {
            var first = s == 0;
            var last = s == count - 1;

            // The equations of the lines that stand in this slice decide how far it grows above and below its line of text
            var growUp = 0.0;
            var growDown = 0.0;
            if (picturesInRow)
            {
                for (var c = 0; c < wrapped.Count; c++)
                {
                    var at = s - (ShiftOf(c) / 2);
                    if (at >= 0 && at < wrapped[c].Count)
                    {
                        var (up, down) = PictureGrowth(wrapped[c][at], lineHeight, baseline);
                        growUp = Math.Max(growUp, up);
                        growDown = Math.Max(growDown, down);
                    }
                }
            }

            var height = lineHeight + growUp + growDown + (first ? padTop : 0) + (last ? padBottom : 0);
            var items = new List<IRowItem>();
            if (fill is { } color)
            {
                items.Add(new RowFill(tableX, tableWidth, color, JoinsPrevious: !first));
            }

            AddBorders(items, style, new HashSet<int>(plan.Cells.Select(cell => cell.Column)), columnX, height, first && isFirstRow, last ? bottomLine : null);

            // Text of this slice of every cell; an empty cell is anchored on the first slice so that it exists in the structure,
            // and so is a cell whose first line stands lower (a middle or bottom aligned cell with fewer lines than the row), so
            // that the cells of every row begin in column order on the first page of the row
            for (var c = 0; c < plan.Cells.Count; c++)
            {
                var cell = plan.Cells[c];
                var lines = wrapped[c];
                var cellX = columnX[cell.Column];
                var cellWidth = columnX[cell.Column + cell.Span] - cellX;
                var hasText = lines.Any(line => line.Segments.Count > 0);
                if (!hasText)
                {
                    if (first)
                    {
                        items.Add(new RowCellAnchor(cellX, cellWidth, cell.Node));
                    }

                    continue;
                }

                // The cell is shifted down by half lines (a middle or bottom aligned cell with fewer lines than the row):
                // the line that starts in this slice, and whether it starts half a line into it, follow from that shift
                var shift = ShiftOf(c);
                var offset = (2 * s) - shift;
                var k = (offset + 1) >> 1;
                if (first && k < 0)
                {
                    items.Add(new RowCellAnchor(cellX, cellWidth, cell.Node));
                }

                if (k >= 0 && k < lines.Count)
                {
                    var align = CellAlignment(style, columns, cell.Column, plan.IsHeader);
                    var x = cellX + padLeft + AlignmentOffset(align, cellWidth - (padLeft + padRight), lines[k].Width);
                    var top = first ? padTop : 0;
                    if (lines[k].Segments.Any(segment => segment.Picture is not null))
                    {
                        // The text and the equations of the line, cut into pieces; every cell of the slice has its text on one baseline
                        items.AddRange(ImageLineItems(lines[k], x, lineHeight, baseline, cell.Node, out _, out _, top, growUp));
                    }
                    else
                    {
                        items.Add(new RowText(x, top + growUp + ((offset & 1) * lineHeight / 2), lineHeight, baseline, lines[k], cell.Node));
                    }
                }
            }

            // A row is kept whole: all its lines stay together, and the header stays with the first body row
            var keep = !last || (plan.IsHeader && !isLastRow) || (isLastRow && captionBelow);
            var groupLine = !plan.IsHeader && last ? plan.BodyIndex : 0;
            var groupCount = !plan.IsHeader && last ? bodyCount : 1;
            slices.Add(new FlowRow(first ? gapBefore : 0, height, items, keep, groupLine, groupCount)
            {
                Table = flow,
                IsTableHeader = plan.IsHeader,
                RowGroup = plan.Group
            });
        }

        return slices;
    }

    /// <summary>
    ///     Adds the lines of a table to one line of a row.
    /// </summary>
    private static void AddBorders(
        List<IRowItem> items,
        TableStyle style,
        IReadOnlySet<int> edges,
        double[] columnX,
        double height,
        bool topOfTable,
        (double Width, Rgb Color)? bottomLine)
    {
        if (style.Borders == TableBorders.None)
        {
            return;
        }

        var tableX = columnX[0];
        var tableWidth = columnX[^1] - tableX;
        var outer = style.OuterBorderWidth;
        var inner = style.BorderWidth;
        var frameColor = style.OuterColor;

        // The lines along the rows: the top edge of the table and the line under this row
        if (topOfTable && outer > 0)
        {
            items.Add(new RowBox(tableX, 0, tableWidth, outer, frameColor));
        }

        if (bottomLine is { Width: > 0 } bottom)
        {
            items.Add(new RowBox(tableX, height - bottom.Width, tableWidth, bottom.Width, bottom.Color));
        }

        // Vertical lines: the frame, and the lines between columns for a grid or vertical table (not across a spanning cell)
        if (style.Borders is TableBorders.Grid or TableBorders.Box or TableBorders.Vertical)
        {
            if (outer > 0)
            {
                items.Add(new RowBox(tableX, 0, outer, height, frameColor));
                items.Add(new RowBox(tableX + tableWidth - outer, 0, outer, height, frameColor));
            }

            if (style.Borders is TableBorders.Grid or TableBorders.Vertical && inner > 0)
            {
                for (var c = 1; c < columnX.Length - 1; c++)
                {
                    if (edges.Contains(c))
                    {
                        items.Add(new RowBox(columnX[c] - (inner / 2), 0, inner, height, style.BorderColor));
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Gets the alignment of the text of a cell, so that a theme can align the cells of every table without the source
    ///     stating it for each column.
    /// </summary>
    /// <remarks>
    ///     A header cell takes the <c>header-align</c> of the table style when the theme gives one, even in a column the
    ///     source aligns. Every other cell, and a header cell without <c>header-align</c>, takes the alignment the source
    ///     states for its column (a Markdown marker, including an explicit left, or the <c>align</c> of a generated column),
    ///     then the <c>align</c> of the table style, then left; a table that no theme key touches therefore keeps its
    ///     look. A cell beyond the declared columns (a row longer than the header) has no column alignment.
    /// </remarks>
    /// <param name="style">The table style of the table.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <param name="column">The index of the column of the cell.</param>
    /// <param name="isHeader">Whether the cell is in a header row.</param>
    private static TextAlignment CellAlignment(TableStyle style, IReadOnlyList<TableColumnInfo> columns, int column, bool isHeader) =>
        isHeader && style.HeaderAlign is { } headerAlign
            ? headerAlign
            : DataAlignment(style, columns, column);

    /// <summary>
    ///     Gets the alignment of the data cells of a column: the alignment the source states for it, then the <c>align</c>
    ///     of the table style, then left.
    /// </summary>
    /// <param name="style">The table style of the table.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <param name="column">The index of the column.</param>
    private static TextAlignment DataAlignment(TableStyle style, IReadOnlyList<TableColumnInfo> columns, int column) =>
        (column < columns.Count ? columns[column].Align : ColumnAlign.Default) switch
        {
            ColumnAlign.Center => TextAlignment.Center,
            ColumnAlign.Right => TextAlignment.Right,
            ColumnAlign.Left => TextAlignment.Left,
            _ => style.Align ?? TextAlignment.Left
        };
}
