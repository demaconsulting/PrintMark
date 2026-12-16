using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     What the layout of signatory blocks needs: the groups to draw, the columns, the width, and the switches of the
///     surface that draws them (a part or a cover layer).
/// </summary>
/// <param name="Groups">The groups to draw, in order, with their numbered signers.</param>
/// <param name="Columns">The columns of the signer table.</param>
/// <param name="Width">The width of the blocks in points.</param>
/// <param name="Anchors">Whether the surface writes the e-signature anchors.</param>
/// <param name="ExplicitGroups">Whether the surface names its groups, which then print even when empty and <c>show-empty</c> is off.</param>
/// <param name="Fields">The values that the empty text of a group is expanded with.</param>
/// <param name="Title">A title to print above the groups, or <see langword="null"/> for none (a part has its own heading).</param>
/// <param name="TitleStyle">The name of the style of the title, or <see langword="null"/> for the style of the group headings.</param>
internal sealed record SignatoryRequest(
    IReadOnlyList<SignerGroup> Groups,
    IReadOnlyList<SignatoryColumn> Columns,
    double Width,
    bool Anchors,
    bool ExplicitGroups,
    FieldContext Fields,
    string? Title = null,
    string? TitleStyle = null)
{
    /// <summary>
    ///     Gets a value indicating whether the surface writes an empty PDF signature field on every signature line.
    /// </summary>
    public bool SignatureFields { get; init; }
}

/// <summary>
///     Layout of the signatory blocks: groups of signers as tables with a line to sign on and a line to date, with the
///     group heading and the column header repeating where a group continues on the next page.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The height of the line box of an anchor as a multiple of its font size.
    /// </summary>
    private const double AnchorLineHeight = 1.2;

    /// <summary>
    ///     The style names already reported as unknown, so that each is reported once.
    /// </summary>
    private readonly HashSet<string> _reportedStyles = [];

    /// <summary>
    ///     Appends the signatory blocks of a part to the rows laid out so far and returns all rows of the part.
    /// </summary>
    /// <param name="request">What to draw.</param>
    /// <returns>All rows of the part: those laid out before (its heading) and the blocks.</returns>
    public IReadOnlyList<FlowRow> AppendSignatories(SignatoryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        _rows.AddRange(BuildSignatoryRows(request, _pending));
        _pending = 0;
        return _rows.ToArray();
    }

    /// <summary>
    ///     Builds the rows of signatory blocks without touching the rows of the layouter, so that a layer can use it too.
    /// </summary>
    /// <param name="request">What to draw.</param>
    /// <param name="gapBefore">The space above the first row in points.</param>
    /// <returns>The rows.</returns>
    public IReadOnlyList<FlowRow> BuildSignatoryRows(SignatoryRequest request, double gapBefore)
    {
        ArgumentNullException.ThrowIfNull(request);

        var style = _theme.Signatories;
        var table = _theme.EffectiveTable;
        var rows = new List<FlowRow>();
        var pending = gapBefore;
        var headingStyle = FindBlockStyle(style.GroupHeadingStyle);
        var emptyStyle = FindBlockStyle(style.EmptyStyle);

        if (request.Title is { Length: > 0 } title)
        {
            var titleStyle = request.TitleStyle is null ? headingStyle : FindBlockStyle(request.TitleStyle);
            var node = new StructureNode(StructureKind.Paragraph, null);
            rows.AddRange(TextRows(title, titleStyle, node, request.Width, Math.Max(pending, titleStyle.SpaceBefore), true, null));
            pending = titleStyle.SpaceAfter;
        }

        var visible = request.Groups
            .Where(group => group.Signers.Count > 0 || group.Definition.ShowEmpty || request.ExplicitGroups)
            .ToList();
        var columns = request.Columns;
        var columnX = ColumnPositions(visible, columns, table, request.Width, out var squeezed);
        if (squeezed)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TableTooNarrow,
                "The columns of the signatory table are too narrow for their longest words, so some words are broken between characters; use fewer columns or a smaller table font.",
                null,
                null));
        }

        foreach (var group in visible)
        {
            var definition = group.Definition;
            var flow = new TableFlow();
            var headingNode = new StructureNode(StructureKind.Paragraph, null);
            var heading = TextRows(definition.Heading, headingStyle, headingNode, request.Width, Math.Max(pending, headingStyle.SpaceBefore), true, flow);
            rows.AddRange(heading);

            if (group.Signers.Count == 0)
            {
                var emptyText = FieldTemplate.Expand(definition.Empty, request.Fields, _diagnostics, "signatories");
                var emptyNode = new StructureNode(StructureKind.Paragraph, null);
                var empty = TextRows(emptyText, emptyStyle, emptyNode, request.Width, headingStyle.SpaceAfter, false, null);
                rows.AddRange(empty);
                pending = emptyStyle.SpaceAfter;
                continue;
            }

            var tableNode = new StructureNode(StructureKind.Table, null);
            var repeat = new List<FlowRow>();
            if (style.ColumnHeaders)
            {
                var headNode = new StructureNode(StructureKind.TableHead, tableNode);
                var header = BuildHeaderRow(columns, columnX, table, headNode, headingStyle.SpaceAfter, flow);
                rows.Add(header);
                if (style.RepeatHeadings && table.RepeatHeader)
                {
                    repeat.AddRange(heading.Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null }));
                    repeat.Add(header with { GapBefore = headingStyle.SpaceAfter, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null });
                }
            }
            else if (style.RepeatHeadings && table.RepeatHeader)
            {
                repeat.AddRange(heading.Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null }));
            }

            flow.RepeatHeader = repeat;
            var bodyNode = new StructureNode(StructureKind.TableBody, tableNode);
            for (var i = 0; i < group.Signers.Count; i++)
            {
                var first = i == 0;
                var last = i == group.Signers.Count - 1;
                rows.Add(BuildSignerRow(
                    group.Signers[i],
                    columns,
                    columnX,
                    table,
                    bodyNode,
                    request.Anchors,
                    request.SignatureFields,
                    first && !style.ColumnHeaders,
                    last,
                    first && !style.ColumnHeaders ? headingStyle.SpaceAfter : 0,
                    flow));
            }

            pending = table.SpaceAfter;
        }

        return rows;
    }

    /// <summary>
    ///     Finds a block style by name: a heading (<c>h1</c> to <c>h6</c>), <c>body</c>, or a custom style; the body style
    ///     for a name the theme does not define (reported once).
    /// </summary>
    private BlockStyle FindBlockStyle(string name)
    {
        if (_theme.Styles.TryGetValue(name, out var custom))
        {
            return custom;
        }

        if (name is ['h', >= '1' and <= '6'])
        {
            return _theme.GetHeading(name[1] - '0');
        }

        if (name != "body" && _reportedStyles.Add(name))
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.SignatoryProblem,
                $"The signatory style '{name}' is not defined under 'styles'; the body style is used instead.",
                null,
                null));
        }

        return _theme.Body;
    }

    /// <summary>
    ///     Breaks a text into rows of one paragraph with a style.
    /// </summary>
    private List<FlowRow> TextRows(
        string text,
        BlockStyle style,
        StructureNode node,
        double width,
        double gapBefore,
        bool keepWithNext,
        TableFlow? flow)
    {
        var run = CreateRunStyle(style.Text, null);
        var lines = LineBreaker.Break([new TextItem(MakeShowable(run.Face, TextTransforms.Apply(text, run.Transform), null, null), run)], Math.Max(width, 1), false);
        var lineHeight = style.Text.LineHeight * style.Text.Size;
        var baseline = run.Face.BaselineOffset(style.Text.Size, lineHeight);
        var rows = new List<FlowRow>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var x = AlignmentOffset(style.Alignment, width, lines[i].Width);
            IRowItem[] items = [new RowText(x, 0, lineHeight, baseline, lines[i], node)];
            rows.Add(new FlowRow(i == 0 ? gapBefore : 0, lineHeight, items, keepWithNext || i < lines.Count - 1, i, lines.Count)
            {
                Table = flow,
                IsTableHeader = flow is not null
            });
        }

        return rows;
    }

    /// <summary>
    ///     Computes the left edges of the columns from their weights and the width of their content, over all groups drawn.
    /// </summary>
    private double[] ColumnPositions(
        IReadOnlyList<SignerGroup> groups,
        IReadOnlyList<SignatoryColumn> columns,
        TableStyle style,
        double width,
        out bool squeezed)
    {
        var padSides = style.PadLeft + style.PadRight;
        var headerRun = CreateRunStyle(style.Text with { Bold = style.HeaderBold || style.Text.Bold, Size = style.HeaderSize ?? style.Text.Size }, null);
        var bodyRun = CreateRunStyle(style.Text, null);
        var measures = new List<TableLayouter.CellMeasure>();
        for (var c = 0; c < columns.Count; c++)
        {
            var column = columns[c];
            var (headMin, headMax) = LineBreaker.NaturalWidths([new TextItem(MakeShowable(headerRun.Face, TextTransforms.Apply(column.Header, headerRun.Transform), null, null), headerRun)]);
            measures.Add(new TableLayouter.CellMeasure(c, 1, headMin + padSides, headMax + padSides));
            if (column.IsLine)
            {
                continue;
            }

            foreach (var signer in groups.SelectMany(group => group.Signers))
            {
                if (signer.Fields.TryGetValue(column.Field, out var text) && text.Length > 0)
                {
                    var (min, max) = LineBreaker.NaturalWidths([new TextItem(MakeShowable(bodyRun.Face, text, null, null), bodyRun)]);
                    measures.Add(new TableLayouter.CellMeasure(c, 1, min + padSides, max + padSides));
                }
            }
        }

        var (minWidths, maxWidths) = TableLayouter.MeasureColumns(columns.Count, measures, padSides + 1);
        double?[] relative = [.. columns.Select(column => (double?)column.Weight)];
        var widths = TableLayouter.AllocateWidths(minWidths, maxWidths, relative, width, true, out squeezed);
        var edges = new double[columns.Count + 1];
        for (var i = 0; i < columns.Count; i++)
        {
            edges[i + 1] = edges[i] + widths[i];
        }

        return edges;
    }

    /// <summary>
    ///     Builds the header row of a signer table.
    /// </summary>
    private FlowRow BuildHeaderRow(
        IReadOnlyList<SignatoryColumn> columns,
        double[] columnX,
        TableStyle style,
        StructureNode headNode,
        double gapBefore,
        TableFlow flow)
    {
        var headerText = style.Text with
        {
            Bold = style.HeaderBold || style.Text.Bold,
            Color = style.HeaderColor,
            Size = style.HeaderSize ?? style.Text.Size
        };
        var run = CreateRunStyle(headerText, null);
        var rowNode = new StructureNode(StructureKind.TableRow, headNode);
        var cells = columns.Select(_ => new StructureNode(StructureKind.TableHeaderCell, rowNode)).ToArray();
        var wrapped = new List<IReadOnlyList<TextLine>>();
        for (var c = 0; c < columns.Count; c++)
        {
            var cellWidth = columnX[c + 1] - columnX[c];
            wrapped.Add(LineBreaker.Break([new TextItem(MakeShowable(run.Face, TextTransforms.Apply(columns[c].Header, run.Transform), null, null), run)], Math.Max(cellWidth - (style.PadLeft + style.PadRight), 1), false));
        }

        var lineHeight = headerText.LineHeight * headerText.Size;
        var baseline = run.Face.BaselineOffset(headerText.Size, lineHeight);
        var height = (wrapped.Max(lines => lines.Count) * lineHeight) + (style.PadTop + style.PadBottom);
        var items = new List<IRowItem>();
        if (style.HeaderFill is { } fill)
        {
            items.Add(new RowFill(columnX[0], columnX[^1] - columnX[0], fill, false));
        }

        AddBorders(items, style, EdgeColumns(columns.Count), columnX, height, true, style.Borders == TableBorders.None ? null : (style.HeaderRuleWidth, style.HeaderRuleColor));
        for (var c = 0; c < columns.Count; c++)
        {
            var cellX = columnX[c];
            var cellWidth = columnX[c + 1] - cellX;
            if (wrapped[c].Count == 0)
            {
                items.Add(new RowCellAnchor(cellX, cellWidth, cells[c]));
                continue;
            }

            for (var l = 0; l < wrapped[c].Count; l++)
            {
                var x = cellX + style.PadLeft + AlignmentOffset(columns[c].Align, cellWidth - (style.PadLeft + style.PadRight), wrapped[c][l].Width);
                items.Add(new RowText(x, style.PadTop + (l * lineHeight), lineHeight, baseline, wrapped[c][l], cells[c]));
            }
        }

        return new FlowRow(gapBefore, height, items, true, 0, 1)
        {
            Table = flow,
            IsTableHeader = true,
            RowGroup = new TableRowGroup(cells)
        };
    }

    /// <summary>
    ///     Builds the row of one signer: the text cells, the lines to sign and date on, and the anchors.
    /// </summary>
    private FlowRow BuildSignerRow(
        Signer signer,
        IReadOnlyList<SignatoryColumn> columns,
        double[] columnX,
        TableStyle style,
        StructureNode bodyNode,
        bool anchors,
        bool signatureFields,
        bool topOfTable,
        bool last,
        double gapBefore,
        TableFlow flow)
    {
        var signatory = _theme.Signatories;
        var run = CreateRunStyle(style.Text, null);
        var lineHeight = style.Text.LineHeight * style.Text.Size;
        var baseline = run.Face.BaselineOffset(style.Text.Size, lineHeight);
        var rowNode = new StructureNode(StructureKind.TableRow, bodyNode);
        var cells = columns.Select(_ => new StructureNode(StructureKind.TableCell, rowNode)).ToArray();

        // Wrap the text cells; the row is as tall as its tallest cell, but never shorter than the least row height
        var wrapped = new List<IReadOnlyList<TextLine>>();
        for (var c = 0; c < columns.Count; c++)
        {
            var text = columns[c].IsLine || !signer.Fields.TryGetValue(columns[c].Field, out var value) ? string.Empty : value;
            var cellWidth = columnX[c + 1] - columnX[c];
            wrapped.Add(text.Length == 0
                ? []
                : LineBreaker.Break([new TextItem(MakeShowable(run.Face, text, null, null), run)], Math.Max(cellWidth - (style.PadLeft + style.PadRight), 1), false));
        }

        var height = Math.Max(signatory.RowHeight, (wrapped.Max(lines => lines.Count) * lineHeight) + (style.PadTop + style.PadBottom));
        var items = new List<IRowItem>();
        (double Width, Rgb Color)? bottom = null;
        if (style.Borders != TableBorders.None)
        {
            if (last)
            {
                bottom = (style.OuterBorderWidth, style.OuterColor);
            }
            else if (style.Borders is TableBorders.Horizontal or TableBorders.Grid)
            {
                bottom = (style.BorderWidth, style.BorderColor);
            }
        }

        AddBorders(items, style, EdgeColumns(columns.Count), columnX, height, topOfTable, bottom);
        var line = signatory.Line;
        var anchor = signatory.Anchors;
        for (var c = 0; c < columns.Count; c++)
        {
            var cellX = columnX[c];
            var cellWidth = columnX[c + 1] - cellX;
            if (columns[c].IsLine)
            {
                var lineTop = height - line.BottomGap - line.Width;
                var lineX = cellX + line.Inset;
                items.Add(new RowBox(lineX, lineTop, Math.Max(cellWidth - (2 * line.Inset), 1), line.Width, line.Color));
                items.Add(new RowCellAnchor(cellX, cellWidth, cells[c]));
                if (signatureFields && columns[c].Field == "signature")
                {
                    var fieldHeight = Math.Min(signatory.Fields.Height, lineTop);
                    var name = SignatoryModel.Expand(signatory.Fields.Name, signer).Replace('.', '_');
                    items.Add(new RowSignatureField(lineX, lineTop - fieldHeight, Math.Max(cellWidth - (2 * line.Inset), 1), fieldHeight, name, cells[c]));
                }

                var pattern = columns[c].Field == "signature" ? anchor.Signature : anchor.Date;
                if (anchors && pattern is { Length: > 0 })
                {
                    items.Add(AnchorText(SignatoryModel.Expand(pattern, signer), anchor, cells[c], lineX + anchor.OffsetX, lineTop + anchor.OffsetY));
                }

                continue;
            }

            if (wrapped[c].Count == 0)
            {
                items.Add(new RowCellAnchor(cellX, cellWidth, cells[c]));
                continue;
            }

            for (var l = 0; l < wrapped[c].Count; l++)
            {
                var x = cellX + style.PadLeft + AlignmentOffset(columns[c].Align, cellWidth - (style.PadLeft + style.PadRight), wrapped[c][l].Width);
                items.Add(new RowText(x, style.PadTop + (l * lineHeight), lineHeight, baseline, wrapped[c][l], cells[c]));
            }
        }

        return new FlowRow(gapBefore, height, items, false, 0, 1)
        {
            Table = flow,
            RowGroup = new TableRowGroup(cells)
        };
    }

    /// <summary>
    ///     Makes the invisible anchor text of a signature or date line: decoration (so it is an artifact of the PDF file,
    ///     not content) whose baseline lies on the given distance from the top of the row and whose first letter starts at the given x.
    /// </summary>
    private RowText AnchorText(string text, AnchorStyle anchor, StructureNode cell, double x, double baselineY)
    {
        var face = _fonts.Resolve(_theme.Furniture.Text.Family, false, false);
        var run = new RunStyle(face, anchor.Size, anchor.Color, false, false, null, null);
        var shown = MakeShowable(face, text, null, null);
        var width = face.Measure(shown, anchor.Size);
        var boxHeight = AnchorLineHeight * anchor.Size;
        var offset = face.BaselineOffset(anchor.Size, boxHeight);
        return new RowText(x, baselineY - offset, boxHeight, offset, new TextLine([new LineSegment(shown, run, width)], width, 0), cell)
        {
            Decoration = true
        };
    }

    /// <summary>
    ///     Gets the set of column indexes at which a cell starts, for the vertical lines of a grid.
    /// </summary>
    private static HashSet<int> EdgeColumns(int count) => [.. Enumerable.Range(0, count)];
}
