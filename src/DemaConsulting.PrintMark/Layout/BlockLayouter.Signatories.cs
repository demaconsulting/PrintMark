using System.Globalization;
using System.Text;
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

    /// <summary>
    ///     Gets how the signers are arranged on the surface, or <see langword="null"/> for the layout of the theme.
    /// </summary>
    public SignatoryLayout? Layout { get; init; }

    /// <summary>
    ///     Gets the row templates of the stacked layout on the surface, or <see langword="null"/> for the rows of the theme.
    /// </summary>
    public IReadOnlyList<string>? Rows { get; init; }

    /// <summary>
    ///     Gets the row templates of the stacked layout for a group without signers on the surface, or <see langword="null"/>
    ///     for those of the theme (and with none there, the empty text of the group is one paragraph).
    /// </summary>
    public IReadOnlyList<string>? EmptyRows { get; init; }

    /// <summary>
    ///     Gets the identifiers of the groups whose heading (and the heading that repeats on a following page) carries the
    ///     continued marker, because an earlier page already showed signers of the group; <see langword="null"/> for none.
    /// </summary>
    public IReadOnlySet<string>? ContinuedGroups { get; init; }

    /// <summary>
    ///     Gets the groups that the widths of the columns are measured over, so that the blocks of a continuation page have
    ///     the same column proportions as the first page; <see langword="null"/> to measure the groups that are drawn.
    /// </summary>
    public IReadOnlyList<SignerGroup>? MeasureGroups { get; init; }

    /// <summary>
    ///     Gets the height in points of the pages that the rows will be placed on, or <see langword="null"/> when the surface
    ///     does not report: a block that cannot fit such a page even when it is alone on it is reported
    ///     (<see cref="DiagnosticCodes.TextOverflow"/>).
    /// </summary>
    public double? PageHeight { get; init; }

    /// <summary>
    ///     Gets the text that every page after the first page of the rows repeats at its top, or <see langword="null"/> for
    ///     none: the title of a layer whose signers go on over several pages, so that each of those pages says what it
    ///     continues (the text of <see cref="Title"/> is only the first row of the first of them).
    /// </summary>
    public string? RepeatTitle { get; init; }
}

/// <summary>
///     Where the rows of one group of a signatory layout are: the first row of the group (its heading) and the first row of
///     each of its signers, so that a cut between two rows can be turned into the signers that remain.
/// </summary>
/// <param name="Group">The group, with all its signers.</param>
/// <param name="FirstRow">The index of the first row of the group (the first row of its heading, or of its first signer when the heading is hidden).</param>
/// <param name="SignerRows">The index of the first row of each signer of the group, in order.</param>
internal sealed record SignatoryGroupSpan(SignerGroup Group, int FirstRow, IReadOnlyList<int> SignerRows);

/// <summary>
///     The rows of a signatory layout and where its groups and signers are in them.
/// </summary>
/// <param name="Rows">The rows in order.</param>
/// <param name="Spans">One span for each group that is drawn, in order.</param>
internal sealed record SignatoryRowSet(IReadOnlyList<FlowRow> Rows, IReadOnlyList<SignatoryGroupSpan> Spans)
{
    /// <summary>
    ///     Gets the rows (artifact copies of the title, never tagged) that every page after the first page of
    ///     <see cref="Rows"/> starts with; empty when the request repeats no title.
    /// </summary>
    public IReadOnlyList<FlowRow> RepeatTitle { get; init; } = [];

    /// <summary>
    ///     Gets the space in points that the repeated title leaves below it, as the title of the first page does.
    /// </summary>
    public double RepeatTitleGap { get; init; }

    /// <summary>
    ///     Gets the number of rows at the start of <see cref="Rows"/> that are the title of the request (none when it has no
    ///     title), so that a caller can set the title apart from the blocks.
    /// </summary>
    public int TitleRowCount { get; init; }

    /// <summary>
    ///     Gets the space in points that the title of the request leaves below it (the space after of its style); 0 when the
    ///     request has no title.
    /// </summary>
    public double TitleGap { get; init; }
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
    public IReadOnlyList<FlowRow> BuildSignatoryRows(SignatoryRequest request, double gapBefore) =>
        BuildSignatoryLayout(request, gapBefore).Rows;

    /// <summary>
    ///     Builds the rows of signatory blocks and records where each group and each signer starts, so that a caller that
    ///     can show only some of the rows (a layer with a box of a fixed height) knows which signers are left.
    /// </summary>
    /// <remarks>
    ///     A group heading, a column header, and the first signer of a table stay together, and the rows of one stacked
    ///     signer stay together, so a cut between two rows never splits a signer. A heading that continues on another page
    ///     (a group in <see cref="SignatoryRequest.ContinuedGroups"/>, and the heading that a following page repeats as an
    ///     artifact) ends with the continued marker of the theme. A block that cannot fit on a page of
    ///     <see cref="SignatoryRequest.PageHeight"/> even when it is alone on it is reported once, and still laid out.
    ///     A group whose heading is hidden (<see cref="SignatoryStyle.GroupHeadings"/>, <see cref="SignatoryGroup.ShowHeading"/>)
    ///     has no heading rows at all, so there is nothing to repeat and no continued marker on any page; its first row is
    ///     then the first signer row (or the column header) and takes the space that the heading would leave.
    /// </remarks>
    /// <param name="request">What to draw. Must not be null.</param>
    /// <param name="gapBefore">The space above the first row in points.</param>
    /// <returns>The rows and the position of every group and signer in them.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="request"/> is null.</exception>
    public SignatoryRowSet BuildSignatoryLayout(SignatoryRequest request, double gapBefore)
    {
        ArgumentNullException.ThrowIfNull(request);

        var style = _theme.Signatories;
        var table = _theme.EffectiveTable;
        var rows = new List<FlowRow>();
        var spans = new List<SignatoryGroupSpan>();
        var pending = gapBefore;
        var headingStyle = FindBlockStyle(style.GroupHeadingStyle);
        var emptyStyle = FindBlockStyle(style.EmptyStyle);

        List<FlowRow> repeatTitle = [];
        var repeatTitleGap = 0.0;
        var titleRowCount = 0;
        var titleGap = 0.0;
        if (request.Title is { Length: > 0 } title)
        {
            var titleStyle = request.TitleStyle is null ? headingStyle : FindBlockStyle(request.TitleStyle);
            var node = new StructureNode(StructureKind.Paragraph, null);
            rows.AddRange(TextRows(title, titleStyle, node, request.Width, Math.Max(pending, titleStyle.SpaceBefore), true, null, request.Fields));
            titleRowCount = rows.Count;
            pending = titleStyle.SpaceAfter;
            titleGap = titleStyle.SpaceAfter;
        }

        if (request.RepeatTitle is { Length: > 0 } repeated)
        {
            // The title that every later page starts with is decoration (like the heading that a page repeats), so the one
            // tagged title stays the one of the first page; it is laid out in the style and at the width of the first title
            var repeatStyle = request.TitleStyle is null ? headingStyle : FindBlockStyle(request.TitleStyle);
            repeatTitle = TextRows(repeated, repeatStyle, new StructureNode(StructureKind.Paragraph, null), request.Width, repeatStyle.SpaceBefore, true, null, request.Fields)
                .Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null })
                .ToList();
            repeatTitleGap = repeatStyle.SpaceAfter;
        }

        var visible = request.Groups
            .Where(group => group.Signers.Count > 0 || group.Definition.ShowEmpty || request.ExplicitGroups)
            .ToList();
        var columns = request.Columns;
        var stacked = (request.Layout ?? style.Layout) == SignatoryLayout.Stacked;
        var squeezed = false;
        var columnX = stacked ? new double[] { 0, request.Width } : ColumnPositions(request.MeasureGroups ?? visible, columns, table, request.Width, out squeezed);
        if (squeezed)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TableTooNarrow,
                "The columns of the signatory table are too narrow for their longest words, so some words are broken between characters; use fewer columns or a smaller table font.",
                null,
                null));
        }

        if (stacked && visible.Count > 0)
        {
            ReportUnknownRowFields(request.Rows ?? style.Rows, request);
            ReportBadRowWidths(request.Rows ?? style.Rows, request);
            if ((request.EmptyRows ?? style.EmptyRows) is { } checkedEmptyRows)
            {
                ReportEmptyRowFields(checkedEmptyRows, request);
                ReportBadRowWidths(checkedEmptyRows, request);
            }
        }

        foreach (var group in visible)
        {
            var definition = group.Definition;
            var flow = new TableFlow();
            var firstRow = rows.Count;
            var signerRows = new List<int>();
            spans.Add(new SignatoryGroupSpan(group, firstRow, signerRows));

            // A hidden heading is no block at all (no text of any kind is drawn), so there is nothing to repeat on a following
            // page, no continued marker to print, and the first row of the group takes the space that the heading would leave
            var showHeading = style.ShowsHeading(definition);
            var firstGroup = spans.Count == 1;
            var lead = showHeading ? headingStyle.SpaceAfter : HiddenHeadingLead(pending, firstGroup, stacked, style);

            // The heading of a group that an earlier page started ends with the marker; the heading that a later page
            // repeats always does
            var marker = style.ContinuedMarker;
            var continuedText = marker.Length == 0 ? definition.Heading : definition.Heading + " " + marker;
            var alreadyContinued = request.ContinuedGroups?.Contains(definition.Id) == true;
            List<FlowRow> repeatHeading = [];
            if (showHeading)
            {
                var headingNode = new StructureNode(StructureKind.Paragraph, null);
                var heading = TextRows(alreadyContinued ? continuedText : definition.Heading, headingStyle, headingNode, request.Width, Math.Max(pending, headingStyle.SpaceBefore), true, flow);
                rows.AddRange(heading);
                repeatHeading = alreadyContinued || marker.Length == 0
                    ? heading
                    : TextRows(continuedText, headingStyle, new StructureNode(StructureKind.Paragraph, null), request.Width, 0, true, flow);
            }

            if (group.Signers.Count == 0)
            {
                // With row templates for an empty group (stacked layout only), the group is laid out by the row machinery like a
                // signer, so its label and text line up with the rows of the signers; without them the empty text is one paragraph
                if (stacked && (request.EmptyRows ?? style.EmptyRows) is { } emptyTemplates)
                {
                    var emptyRowStyle = FindBlockStyle(style.RowStyle);
                    var emptyContext = new EmptyGroupFieldContext(request.Fields, definition, ExpandEmptyText(definition.Empty, request.Fields));
                    rows.AddRange(BuildStackedSigner(PlaceholderSigner(definition), emptyTemplates, emptyRowStyle, request, lead, emptyContext)
                        .Select(row => row with { Table = flow }));
                    pending = emptyRowStyle.SpaceAfter;
                    continue;
                }

                var emptyNode = new StructureNode(StructureKind.Paragraph, null);
                var empty = EmptyTextRows(definition.Empty, emptyStyle, emptyNode, request, columns, columnX, stacked, table, lead);
                rows.AddRange(empty);
                pending = emptyStyle.SpaceAfter;
                continue;
            }

            if (stacked)
            {
                // The rows of a signer share the flow of the group, so that a page that continues the group repeats its heading
                var rowStyle = FindBlockStyle(style.RowStyle);
                var templates = request.Rows ?? style.Rows;
                flow.RepeatHeader = style.RepeatHeadings
                    ? repeatHeading.Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null }).ToList()
                    : [];
                for (var i = 0; i < group.Signers.Count; i++)
                {
                    signerRows.Add(rows.Count);
                    rows.AddRange(BuildStackedSigner(group.Signers[i], templates, rowStyle, request, i == 0 ? lead : style.SignerGap)
                        .Select(row => row with { Table = flow }));
                }

                pending = rowStyle.SpaceAfter;
                continue;
            }

            var tableNode = new StructureNode(StructureKind.Table, null);
            var repeat = new List<FlowRow>();
            if (style.ColumnHeaders)
            {
                var headNode = new StructureNode(StructureKind.TableHead, tableNode);
                var header = BuildHeaderRow(columns, columnX, table, headNode, lead, flow);
                rows.Add(header);
                if (style.RepeatHeadings && table.RepeatHeader)
                {
                    repeat.AddRange(repeatHeading.Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null }));
                    repeat.Add(header with { GapBefore = showHeading ? headingStyle.SpaceAfter : 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null });
                }
            }
            else if (style.RepeatHeadings && table.RepeatHeader)
            {
                repeat.AddRange(repeatHeading.Select(row => row with { GapBefore = 0, Artifact = true, RowGroup = null, KeepWithNext = true, Table = null }));
            }

            flow.RepeatHeader = repeat;
            var bodyNode = new StructureNode(StructureKind.TableBody, tableNode);
            for (var i = 0; i < group.Signers.Count; i++)
            {
                var first = i == 0;
                var last = i == group.Signers.Count - 1;
                signerRows.Add(rows.Count);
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
                    first && !style.ColumnHeaders ? lead : 0,
                    flow));
            }

            pending = table.SpaceAfter;
        }

        if (request.PageHeight is { } pageHeight)
        {
            // Every page after the first one also holds the repeated title, which leaves that much less room for a block
            var lead = repeatTitle.Count == 0 ? 0 : repeatTitle.Sum(row => row.Height) + repeatTitleGap;
            ReportOversizedBlocks(rows, spans, Math.Max(pageHeight - lead, 1));
        }

        return new SignatoryRowSet(rows, spans) { RepeatTitle = repeatTitle, RepeatTitleGap = repeatTitleGap, TitleRowCount = titleRowCount, TitleGap = titleGap };
    }

    /// <summary>
    ///     Works out the space above the first row of a group whose heading is not printed: the space that the caller or the
    ///     title leaves for the first group, and, for a later group, the space that already follows the group before it, but
    ///     in the stacked layout never less than the gap between two signers, so that two groups are as far apart as two
    ///     signers are.
    /// </summary>
    /// <param name="pending">The space that follows what was laid out before, in points.</param>
    /// <param name="firstGroup">Whether no group was laid out before this one.</param>
    /// <param name="stacked">Whether the signers are stacked blocks of rows.</param>
    /// <param name="style">The signatory style of the theme.</param>
    /// <returns>The space above the first row of the group in points.</returns>
    private static double HiddenHeadingLead(double pending, bool firstGroup, bool stacked, SignatoryStyle style) =>
        !firstGroup && stacked ? Math.Max(pending, style.SignerGap) : pending;

    /// <summary>
    ///     Reports each stretch of rows that must stay together (a heading, a column header, and the first signer of a table,
    ///     or the rows of one stacked signer) and is taller than a page, as the text overflow warning: such a block cannot be
    ///     placed without being split, although it is still laid out and never dropped.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="spans">The position of the groups and signers, to name the block.</param>
    /// <param name="pageHeight">The height of the pages that the rows are placed on, in points.</param>
    private void ReportOversizedBlocks(IReadOnlyList<FlowRow> rows, IReadOnlyList<SignatoryGroupSpan> spans, double pageHeight)
    {
        var start = 0;
        while (start < rows.Count)
        {
            // A chain is the rows from here up to and including the first row that a page may break after
            var end = start;
            var height = rows[start].Height;
            while (rows[end].KeepWithNext && end + 1 < rows.Count)
            {
                end++;
                height += rows[end].GapBefore + rows[end].Height;
            }

            if (height > pageHeight + 0.01)
            {
                var who = NameBlock(spans, start, end);
                _diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.TextOverflow,
                    $"The signatory block of {who} is {height.ToString("0.#", CultureInfo.InvariantCulture)} pt tall, more than the {pageHeight.ToString("0.#", CultureInfo.InvariantCulture)} pt of a page, so it cannot be placed without being split; shorten its text or its row templates.",
                    null,
                    null));
            }

            start = end + 1;
        }
    }

    /// <summary>
    ///     Names the block that a chain of rows belongs to for a message: the first signer that starts in it, else the group.
    /// </summary>
    private static string NameBlock(IReadOnlyList<SignatoryGroupSpan> spans, int start, int end)
    {
        foreach (var span in spans)
        {
            for (var i = 0; i < span.SignerRows.Count; i++)
            {
                if (span.SignerRows[i] >= start && span.SignerRows[i] <= end)
                {
                    var signer = span.Group.Signers[i];
                    var name = signer.Fields.GetValueOrDefault("name", string.Empty);
                    return name.Length > 0
                        ? $"'{name}' (group '{span.Group.Definition.Id}')"
                        : $"signer {signer.Number.ToString(CultureInfo.InvariantCulture)} (group '{span.Group.Definition.Id}')";
                }
            }

            if (span.FirstRow >= start && span.FirstRow <= end)
            {
                return $"the group '{span.Group.Definition.Id}'";
            }
        }

        return "the signatories";
    }

    /// <summary>
    ///     Works out which signers did not fit when only the first rows of a layout could be shown, and what has to be drawn
    ///     on the pages that follow.
    /// </summary>
    /// <remarks>
    ///     A signer is shown when its first row is among the shown rows (its rows stay together, so the rest of it is shown
    ///     too). The groups that still have signers keep only those signers, with their numbers; a group that was started
    ///     on the shown rows is marked as continued, so that its heading says so. A group without signers is shown when its
    ///     heading is. A rest that has no row at all (only groups without signers whose empty text has no row, such as
    ///     blank text with the heading hidden) is no rest: there is nothing to continue, so no page with a title and
    ///     nothing under it follows. A group without a row that stands among groups with rows stays in the rest, as it
    ///     stood on the first page, so that the space after it is the same on every page. The width, title, and page
    ///     height of the result are those of the request and are for the caller to change.
    /// </remarks>
    /// <param name="request">The request that made <paramref name="layout"/>. Must not be null.</param>
    /// <param name="layout">The rows that were laid out. Must not be null.</param>
    /// <param name="shownRows">How many of the first rows are shown.</param>
    /// <returns>The request for the signers that remain, or <see langword="null"/> when every signer is shown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static SignatoryRequest? RestAfter(SignatoryRequest request, SignatoryRowSet layout, int shownRows)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(layout);

        var rest = new List<SignerGroup>();
        var continued = new HashSet<string>(StringComparer.Ordinal);

        // Whether anything in the rest can show a row: a group with signers, or a group without signers that has a row. A rest
        // of groups that have no row at all would only be a page with the title and nothing under it
        var hasRows = false;
        foreach (var (span, spanIndex) in layout.Spans.Select((span, i) => (span, i)))
        {
            var group = span.Group;
            if (group.Signers.Count == 0)
            {
                // A group without signers continues when its first row is not shown
                if (span.FirstRow >= shownRows)
                {
                    rest.Add(group);
                    var end = spanIndex + 1 < layout.Spans.Count ? layout.Spans[spanIndex + 1].FirstRow : layout.Rows.Count;
                    hasRows |= end > span.FirstRow;
                }

                continue;
            }

            var remaining = group.Signers.Where((_, i) => span.SignerRows[i] >= shownRows).ToList();
            if (remaining.Count == 0)
            {
                continue;
            }

            if (remaining.Count < group.Signers.Count)
            {
                continued.Add(group.Definition.Id);
            }

            rest.Add(new SignerGroup(group.Definition, remaining));
            hasRows = true;
        }

        if (!hasRows)
        {
            return null;
        }

        return request with
        {
            Groups = rest,
            ContinuedGroups = continued,
            MeasureGroups = request.MeasureGroups ?? request.Groups
        };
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
    /// <remarks>
    ///     The text may hold character styles written <c>[text]{.class}</c>; they are split off before any field is
    ///     expanded (so that a field value can never write one). When <paramref name="fields"/> is given the fields of every
    ///     piece are expanded with it.
    /// </remarks>
    private List<FlowRow> TextRows(
        string text,
        BlockStyle style,
        StructureNode node,
        double width,
        double gapBefore,
        bool keepWithNext,
        TableFlow? flow,
        FieldContext? fields = null,
        double left = 0,
        TextAlignment? align = null)
    {
        var run = CreateRunStyle(style.Text, null);

        // The place of the template in the theme (as written) names where a field is read
        var (source, templateLine) = fields?.PlaceOfTemplate(text, "signatories") ?? ("signatories", null);

        // Conditional groups are decided before the template is split into character styles, so no span can start inside a group
        if (fields is not null)
        {
            text = FieldTemplate.ResolveGroups(text, fields, _diagnostics, source, templateLine);
        }

        var pieces = FieldTemplate.SplitSpans(text);
        List<IInlineItem> textItems;
        if (pieces is [{ Class: null }])
        {
            var plain = fields is null ? text : FieldTemplate.Expand(text, fields, _diagnostics, source, templateLine);
            textItems = [new TextItem(MakeShowable(run.Face, TextTransforms.Apply(plain, run.Transform), null, null), run)];
        }
        else
        {
            textItems = TemplateItems(pieces, run, fields, source, templateLine);
        }

        var lines = LineBreaker.Break(textItems, Math.Max(width, 1), false);
        var lineHeight = style.Text.LineHeight * style.Text.Size;
        var baseline = run.Face.BaselineOffset(style.Text.Size, lineHeight);
        var rows = new List<FlowRow>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var x = left + AlignmentOffset(align ?? style.Alignment, width, lines[i].Width);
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
    ///     Whether the columns that bound the area of the empty text were reported as not found.
    /// </summary>
    private bool _emptyColumnsReported;

    /// <summary>
    ///     Breaks the empty text of a group into rows inside its area: the width of the block (or the span of the columns the
    ///     theme names for it), narrowed by the inset, and aligned as the theme states.
    /// </summary>
    /// <remarks>
    ///     A theme that states no placement gets the whole width and the alignment of the empty style, as before. The area
    ///     of a column span starts at the text of the first column (after its padding) and ends at the text of the last; the
    ///     stacked layout has no columns and uses the width of the block. Columns that are not among the columns drawn, or
    ///     that are in the wrong order, are reported once and the whole width is used.
    /// </remarks>
    private List<FlowRow> EmptyTextRows(
        string text,
        BlockStyle style,
        StructureNode node,
        SignatoryRequest request,
        IReadOnlyList<SignatoryColumn> columns,
        double[] columnX,
        bool stacked,
        TableStyle table,
        double gapBefore)
    {
        var placement = _theme.Signatories.EmptyText;
        var start = 0.0;
        var end = request.Width;
        if (!stacked && placement.Columns is [var firstName, var lastName])
        {
            var first = FindColumn(columns, firstName);
            var last = FindColumn(columns, lastName);
            if (first < 0 || last < first)
            {
                if (!_emptyColumnsReported)
                {
                    _emptyColumnsReported = true;
                    _diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning,
                        DiagnosticCodes.SignatoryProblem,
                        $"The columns '{firstName}' and '{lastName}' of 'empty-text' are not two of the columns drawn, in this order; the empty text uses the whole width.",
                        null,
                        null));
                }
            }
            else
            {
                start = columnX[first] + table.PadLeft;
                end = columnX[last + 1] - table.PadRight;
            }
        }

        var left = start + placement.InsetLeft;
        var width = Math.Max(end - placement.InsetRight - left, 1);
        return TextRows(text, style, node, width, gapBefore, false, null, request.Fields, left, placement.Align);
    }

    /// <summary>
    ///     Reports each field of the row templates that no signer, no built-in row field, and no metadata defines, and that has
    ///     no default: a misspelled name would otherwise show nothing without a word.
    /// </summary>
    /// <remarks>
    ///     The check reads the names from the templates (also inside a conditional group that is removed for a signer), and
    ///     counts as defined: <c>group</c>, <c>index</c>, <c>n</c>, a late field, a field of the part (<c>part.</c>) or a constant
    ///     of the theme (<c>theme.</c>) that exists, a key of any signer of any group of the theme (and <c>name</c>, <c>role</c>, <c>company</c>), and a path or wildcard
    ///     that the metadata has. A field with a default (<c>{x|}</c> too) is deliberate. The severity is that of every
    ///     missing field: information, and a warning when the surface is strict, never an error. A malformed name is left to the expansion, which reports it. The one exception
    ///     is <c>{empty}</c>, which is reserved to <c>empty-rows</c>: it is reported here whatever the metadata or a signer has.
    /// </remarks>
    /// <param name="templates">The row templates.</param>
    /// <param name="request">What to draw; its fields tell the metadata and whether the run is strict.</param>
    private void ReportUnknownRowFields(IReadOnlyList<string> templates, SignatoryRequest request)
    {
        var known = SignatoryModel.KnownKeys(_theme.Signatories, request.Fields.Metadata);
        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            foreach (var field in FieldTemplate.FieldNames(template, SignatoryRowToken.IsNotAField, widths: true))
            {
                // The name '{empty}' is reserved to empty-rows: no signer and no metadata key of that name can define it here
                var reserved = RootOf(field.Name) == EmptyFieldName;
                if (field.HasDefault || !reported.Add(field.Name) || (!reserved && IsKnownRowField(field.Name, known, request.Fields)))
                {
                    continue;
                }

                var (reportSource, reportLine) = ReportPlace(request.Fields, field.Name, template);
                _diagnostics.Add(new Diagnostic(
                    request.Fields.Strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info,
                    DiagnosticCodes.MissingField,
                    (reserved
                        ? $"The field '{{{field.Name}}}' in a signatory row shows nothing: '{{empty}}' is a field of 'empty-rows' only (the text of a group without signers) and is reserved to it, so a key of the metadata or of a signer with the same name does not give it a value in a row of a signer; write '{{{field.Name}|}}' when it is meant to be optional."
                        : $"The field '{{{field.Name}}}' in a signatory row is defined by no signer and by no metadata, so it shows nothing; the row fields built in are '{{group}}' (the group heading), '{{index}}', and '{{n}}', and a key of a signer such as 'name', 'role', or 'company' is a field too; write '{{{field.Name}|}}' when it is meant to be optional.")
                    + TemplateAt(request.Fields, template),
                    reportSource,
                    reportLine));
            }
        }
    }

    /// <summary>
    ///     Gives the place that a report of a field with no value names as its file and line, as a missing field of any other
    ///     template does: for a theme constant, the theme file and line of the template when they are known (the metadata is
    ///     not what is missing); for any other field, where the metadata of its nearest existing key was written (so that
    ///     <c>author.0.email</c> with only <c>email</c> absent names the file and line of <c>author.0</c>), then the place of
    ///     the metadata of the document, and otherwise the surface (<c>signatories</c>) with no line.
    /// </summary>
    /// <param name="fields">The values of the surface.</param>
    /// <param name="name">The dotted name of the field.</param>
    /// <param name="template">The template as it is written, which names the theme place of a constant.</param>
    /// <returns>The source and the line of the diagnostic.</returns>
    private static (string Source, int? Line) ReportPlace(FieldContext fields, string name, string template)
    {
        SourcePlace? place;
        if (name.StartsWith("theme.", StringComparison.Ordinal))
        {
            place = fields.TemplateOrigins is not null && fields.TemplateOrigins.TryGet(template, out var origin)
                ? origin
                : fields.MetadataPlace;
        }
        else
        {
            place = fields.PlaceOfField(name);
        }

        return place is null ? ("signatories", null) : (place.File, place.Line);
    }

    /// <summary>
    ///     Names the file and line of the theme where a template is written, as a sentence that ends a message.
    /// </summary>
    /// <param name="fields">The values of the surface, which know where the templates were read from.</param>
    /// <param name="template">The template as it is written.</param>
    /// <returns>The sentence, or nothing when the place is not known.</returns>
    private static string TemplateAt(FieldContext fields, string template) =>
        fields.TemplateOrigins is not null && fields.TemplateOrigins.TryGet(template, out var place)
            ? $" The template is at {place}."
            : string.Empty;

    /// <summary>
    ///     The name of the field of <c>empty-rows</c> that is the empty text of the group.
    /// </summary>
    private const string EmptyFieldName = "empty";

    /// <summary>
    ///     The names that only a signer has (<c>index</c>, <c>n</c>: every built-in row field but <c>group</c>), which are
    ///     reserved to the rows of a signer: a group without signers has none, whatever the metadata has under the name.
    /// </summary>
    private static readonly string[] SignerOnlyFieldNames =
        [.. SignatoryModel.BuiltInFields.Where(name => name != "group")];

    /// <summary>
    ///     Gets the first segment of a dotted field name (the metadata key that the name starts at).
    /// </summary>
    private static string RootOf(string name)
    {
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? name : name[..dot];
    }

    /// <summary>
    ///     Makes a copy of the metadata without the keys of the given names (the paths below them go with them), so that a
    ///     reserved field name is no value of the metadata: a field with a default then uses its default.
    /// </summary>
    private static MetaMap WithoutKeys(MetaMap metadata, IReadOnlyCollection<string> names) =>
        metadata.Entries.Keys.Any(key => names.Contains(key))
            ? new MetaMap(metadata.Entries.Where(entry => !names.Contains(entry.Key)))
            : metadata;

    /// <summary>
    ///     Makes the value of the field <c>{empty}</c>: the empty text of a group with its conditional groups resolved, its
    ///     fields expanded, and its character styles taken off, as plain text that the row machinery never parses again, so
    ///     that the text of a group can never write a line, a gap, or a span into a row.
    /// </summary>
    /// <param name="text">The empty text of the group.</param>
    /// <param name="fields">The values of the surface.</param>
    /// <returns>The plain text.</returns>
    private string ExpandEmptyText(string text, FieldContext fields)
    {
        var (source, templateLine) = fields.PlaceOfTemplate(text, "signatories");
        var resolved = FieldTemplate.ResolveGroups(text, fields, _diagnostics, source, templateLine);
        var plain = new StringBuilder();
        foreach (var piece in FieldTemplate.SplitSpans(resolved))
        {
            plain.Append(FieldTemplate.Expand(piece.Text, fields, _diagnostics, source, templateLine));
        }

        return plain.ToString();
    }

    /// <summary>
    ///     Makes the signer that the rows of a group without signers are laid out for: it has the group and no fields, so that
    ///     nothing but the group and the empty text is a value of the rows.
    /// </summary>
    private static Signer PlaceholderSigner(SignatoryGroup definition) =>
        new(definition.Id, 0, 0, new Dictionary<string, string>(StringComparer.Ordinal), definition.Heading);

    /// <summary>
    ///     Reports what a template of <c>empty-rows</c> has that a group without signers cannot give: a field that only a signer
    ///     has (a name, a role, <c>{index}</c>, <c>{n}</c>), as <see cref="DiagnosticCodes.MissingField"/>, and a signature or
    ///     date line, as <see cref="DiagnosticCodes.SignatoryProblem"/> (the line is left out).
    /// </summary>
    /// <remarks>
    ///     <c>{group}</c>, <c>{empty}</c>, a late field, a field of the part or a constant of the theme that exists, and a path
    ///     that the metadata has are defined; a field with a default (<c>{x|}</c> too) is deliberate. The names that only a
    ///     signer has (<c>{index}</c>, <c>{n}</c>) are reserved to the rows of a signer: they are reported whatever the metadata
    ///     has under the name. Each name is reported once
    ///     for the run of this call. The severity of a field report is that of every missing field (information, and a
    ///     warning when the surface is strict, never an error); the line report is a warning, and an error when the surface
    ///     is strict.
    /// </remarks>
    /// <param name="templates">The templates of <c>empty-rows</c>.</param>
    /// <param name="request">What to draw; its fields tell the metadata and whether the run is strict.</param>
    private void ReportEmptyRowFields(IReadOnlyList<string> templates, SignatoryRequest request)
    {
        var severity = request.Fields.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
        var fieldSeverity = request.Fields.Strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info;
        var none = new HashSet<string>(StringComparer.Ordinal);
        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            var lines = new List<string>();
            var fields = FieldTemplate.FieldNames(
                template,
                expression =>
                {
                    if (SignatoryLineToken.TryParse(expression, out var token, out _) && token is not null)
                    {
                        lines.Add(token.Kind == SignatoryLineKind.Signature ? "signature-line" : "date-line");
                    }

                    return SignatoryRowToken.IsNotAField(expression);
                },
                widths: true);
            foreach (var line in lines.Where(line => reported.Add("line:" + line)))
            {
                _diagnostics.Add(new Diagnostic(
                    severity,
                    DiagnosticCodes.SignatoryProblem,
                    $"The line '{{{line}}}' in 'empty-rows' has nothing to sign: a group without signers has no signer to ask for a signature or a date, so the line is left out and no anchor or signature field is written for it.",
                    "signatories",
                    null));
            }

            foreach (var field in fields)
            {
                // A name that only a signer has is reserved to the rows of a signer: no key of the metadata gives it a value here
                var reserved = SignerOnlyFieldNames.Contains(RootOf(field.Name), StringComparer.Ordinal);
                var defined = !reserved
                    && (field.Name is "group" or EmptyFieldName || IsKnownRowField(field.Name, none, request.Fields));
                if (field.HasDefault || defined || !reported.Add(field.Name))
                {
                    continue;
                }

                var (reportSource, reportLine) = ReportPlace(request.Fields, field.Name, template);
                _diagnostics.Add(new Diagnostic(
                    fieldSeverity,
                    DiagnosticCodes.MissingField,
                    $"The field '{{{field.Name}}}' in 'empty-rows' has no value for a group without signers, so it shows nothing; only '{{group}}' (the group heading), '{{empty}}' (the empty text of the group), a field of the metadata, '{{part.x}}', and '{{theme.x}}' have one"
                    + (reserved ? $" ('{{{string.Join("}', '{", SignerOnlyFieldNames)}}}' belong to a signer and are reserved to the rows of a signer, so a key of the metadata with the same name does not give a value)" : string.Empty)
                    + $"; write '{{{field.Name}|}}' when it is meant to be optional."
                    + TemplateAt(request.Fields, template),
                    reportSource,
                    reportLine));
            }
        }
    }

    /// <summary>
    ///     Reports each width and each alignment word of a row template that is malformed (<c>{group:60xx}</c>,
    ///     <c>{name:0pt}</c>, <c>{gap:-5pt}</c>, <c>{group:60pt:middle}</c>): the field is then written without a width, or
    ///     aligned left, and a malformed gap is left out, so nothing a signer has is dropped.
    /// </summary>
    /// <remarks>
    ///     Each distinct width and alignment of each template is reported once, with the code of the field template family
    ///     (<see cref="DiagnosticCodes.BadField"/>): a warning, and an error when the surface is strict. The scan reads the
    ///     templates without values, also inside a conditional group.
    /// </remarks>
    /// <param name="templates">The row templates.</param>
    /// <param name="request">What to draw; its fields tell whether the run is strict.</param>
    private void ReportBadRowWidths(IReadOnlyList<string> templates, SignatoryRequest request)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            var gaps = new List<string>();
            var fields = FieldTemplate.FieldNames(
                template,
                expression =>
                {
                    if (SignatoryRowToken.IsGap(expression, out var gapWidth))
                    {
                        gaps.Add(gapWidth!);
                    }

                    return SignatoryRowToken.IsNotAField(expression);
                },
                widths: true);
            foreach (var gap in gaps)
            {
                ReportBadRowWidth("gap", gap, "the gap is left out", reported, request);
            }

            foreach (var field in fields.Where(field => field.Width is not null))
            {
                ReportBadRowWidth(field.Name, field.Width!, "the field is written without a width", reported, request);
                if (field.Align is not null && SignatoryRowWidth.TryParse(field.Width, out _, out _))
                {
                    ReportBadRowAlign(field.Name, field.Width!, field.Align, reported, request);
                }
            }
        }
    }

    /// <summary>
    ///     Reports one alignment word when it is not <c>left</c>, <c>center</c>, or <c>right</c> and was not reported before.
    /// </summary>
    private void ReportBadRowAlign(string name, string width, string align, HashSet<string> reported, SignatoryRequest request)
    {
        if (SignatoryRowAlign.TryParse(align, out _, out var problem) || !reported.Add(name + ":" + width + ":" + align))
        {
            return;
        }

        _diagnostics.Add(new Diagnostic(
            request.Fields.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
            DiagnosticCodes.BadField,
            $"The alignment '{align}' of '{{{name}:{width}:{align}}}' in a signatory row {problem}; the field is aligned left.",
            "signatories",
            null));
    }

    /// <summary>
    ///     Reports one width when it is malformed and was not reported before.
    /// </summary>
    private void ReportBadRowWidth(string name, string width, string consequence, HashSet<string> reported, SignatoryRequest request)
    {
        if (SignatoryRowWidth.TryParse(width, out _, out var problem) || !reported.Add(name + ":" + width))
        {
            return;
        }

        _diagnostics.Add(new Diagnostic(
            request.Fields.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
            DiagnosticCodes.BadField,
            $"The width '{width}' of '{{{name}:{width}}}' in a signatory row {problem}; {consequence}.",
            "signatories",
            null));
    }

    /// <summary>
    ///     Tells whether a row field is defined: built in, late, a constant or a field of the part, a key of a signer, or in the
    ///     metadata.
    /// </summary>
    private static bool IsKnownRowField(string name, IReadOnlySet<string> signerKeys, FieldContext context)
    {
        var segments = name.Split('.');
        if (name.Length == 0 || segments.Any(segment => segment.Length == 0))
        {
            return true;
        }

        if (SignatoryModel.BuiltInFields.Contains(name, StringComparer.Ordinal)
            || FieldContext.LateFieldNames.Contains(name)
            || signerKeys.Contains(name))
        {
            return true;
        }

        // A name under part. or theme. is resolved like the expansion does (the part fields, the theme constants, never the
        // metadata), so a misspelled suffix is unknown here and reported instead of printing nothing
        const string partPrefix = "part.";
        if (name.StartsWith(partPrefix, StringComparison.Ordinal))
        {
            return context.Part.ContainsKey(name[partPrefix.Length..]);
        }

        const string themePrefix = "theme.";
        if (name.StartsWith(themePrefix, StringComparison.Ordinal))
        {
            return context.Constants.ContainsKey(name[themePrefix.Length..]);
        }

        return segments.Contains("*") ? context.Metadata.Select(segments).Any() : context.Metadata.TryGet(name, out _);
    }

    /// <summary>
    ///     Finds the index of the column that shows a field.
    /// </summary>
    private static int FindColumn(IReadOnlyList<SignatoryColumn> columns, string field)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Field == field)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    ///     The values of the row templates of a group without signers: the metadata of the document, the heading of the group
    ///     (<c>{group}</c>), and the empty text of the group already expanded (<c>{empty}</c>). The signer fields (<c>{index}</c>,
    ///     <c>{n}</c>, a name) are not defined, and a key of the document of the same name does not win over the two. A key of
    ///     the document named like a signer-only field (<c>index</c>, <c>n</c>) is hidden, so that the field has no value (a
    ///     default is used).
    /// </summary>
    private sealed class EmptyGroupFieldContext : FieldContext
    {
        /// <summary>
        ///     The context of the surface, which knows the late fields (the page number).
        /// </summary>
        private readonly FieldContext _surface;

        /// <summary>
        ///     Initializes a new instance of the <see cref="EmptyGroupFieldContext"/> class.
        /// </summary>
        /// <param name="surface">The context of the surface.</param>
        /// <param name="group">The group without signers.</param>
        /// <param name="emptyText">The expanded empty text of the group.</param>
        public EmptyGroupFieldContext(FieldContext surface, SignatoryGroup group, string emptyText)
            : base(
                WithoutKeys(surface.Metadata, SignerOnlyFieldNames).Merge(new MetaMap(
                [
                    new KeyValuePair<string, MetaValue>("group", new MetaScalar(group.Heading)),
                    new KeyValuePair<string, MetaValue>(EmptyFieldName, new MetaScalar(emptyText))
                ])),
                surface.Part,
                false,
                surface.Constants)
        {
            _surface = surface;
            MetadataPlace = surface.MetadataPlace;
            TemplateOrigins = surface.TemplateOrigins;
        }

        /// <inheritdoc />
        public override bool TryGetLateField(string name, out string value) => _surface.TryGetLateField(name, out value);
    }

    /// <summary>
    ///     The fields of a signer in front of the metadata of the document, and the late fields of the surface: what the row
    ///     templates of a stacked block are expanded with. A field that the signer does not have comes from the document, so
    ///     that a company that is the same for all signers is written once. The built-in fields <c>group</c> (the heading of
    ///     the group), <c>index</c>, and <c>n</c> stand between the two: the signer's own key wins over them, and they win
    ///     over a key of the document. The name <c>empty</c> is reserved to the empty rows: no key of the document or of the
    ///     signer is a value of it here, so that the field has no value (a default is used).
    /// </summary>
    private sealed class SignerFieldContext : FieldContext
    {
        /// <summary>
        ///     The context of the surface, which knows the late fields (the page number).
        /// </summary>
        private readonly FieldContext _surface;

        /// <summary>
        ///     Initializes a new instance of the <see cref="SignerFieldContext"/> class.
        /// </summary>
        /// <param name="surface">The context of the surface.</param>
        /// <param name="signer">The signer whose fields win.</param>
        public SignerFieldContext(FieldContext surface, Signer signer)
            : base(
                WithoutKeys(surface.Metadata, [EmptyFieldName]).Merge(new MetaMap(Values(signer).Select(field => new KeyValuePair<string, MetaValue>(field.Key, new MetaScalar(field.Value))))),
                surface.Part,
                false,
                surface.Constants)
        {
            _surface = surface;
            MetadataPlace = surface.MetadataPlace;
            TemplateOrigins = surface.TemplateOrigins;
        }

        /// <inheritdoc />
        public override bool TryGetLateField(string name, out string value) => _surface.TryGetLateField(name, out value);

        /// <summary>
        ///     Lists the built-in fields of a signer, then the fields of the signer, which replace a built-in one of the same name.
        /// </summary>
        private static List<KeyValuePair<string, string>> Values(Signer signer)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var name in SignatoryModel.BuiltInFields)
            {
                values[name] = SignatoryModel.FieldValue(signer, name)!;
            }

            foreach (var (key, value) in signer.Fields)
            {
                // '{empty}' is reserved to the empty rows, so no key of a signer gives it a value either
                if (key != EmptyFieldName)
                {
                    values[key] = value;
                }
            }

            return [.. values];
        }
    }

    /// <summary>
    ///     A stretch of one row template of the stacked layout after its fields were expanded: text in a style, a line, a text
    ///     field of a fixed width, or a gap.
    /// </summary>
    /// <param name="Text">The showable text (already changed by the text transform); empty for a line and a gap.</param>
    /// <param name="Style">The style of the text, or of the line (its font measures the underscores).</param>
    /// <param name="Line">The line token, or <see langword="null"/> for text.</param>
    private sealed record RowAtom(string Text, RunStyle Style, SignatoryLineToken? Line)
    {
        /// <summary>
        ///     Gets the width in points of a text field (<c>{group:60pt}</c>) or a gap, or <see langword="null"/> for text and
        ///     lines that have no width of their own.
        /// </summary>
        public double? Width { get; init; }

        /// <summary>
        ///     Gets the alignment of the text inside <see cref="Width"/> (<c>{group:60pt:right}</c>); left when none is given.
        /// </summary>
        public TextAlignment Align { get; init; }

        /// <summary>
        ///     Gets a value indicating whether the atom is a gap (<c>{gap:60pt}</c>): empty space of <see cref="Width"/>.
        /// </summary>
        public bool IsGap { get; init; }
    }

    /// <summary>
    ///     A piece of a row with lines as it is laid out from left to right: a gap, text, a field of a fixed width, or a line.
    /// </summary>
    private sealed class RowPart
    {
        /// <summary>Gets or sets the width of the piece in points.</summary>
        public double Width { get; set; }

        /// <summary>Gets or sets the segments of a piece of text on one line; <see langword="null"/> for a gap, a line, or text on several lines.</summary>
        public IReadOnlyList<LineSegment>? Segments { get; set; }

        /// <summary>Gets or sets the unbroken text of a piece of text with its styles, so that it can be wrapped; <see langword="null"/> for the others.</summary>
        public IReadOnlyList<(string Text, RunStyle Style)>? Source { get; set; }

        /// <summary>Gets or sets a value indicating whether the text of the piece holds a line feed (a line break of a field value).</summary>
        public bool HasLineFeed { get; set; }

        /// <summary>
        ///     Gets or sets the lines of a text field of a fixed width, or of text that wraps in the room that is left; the first
        ///     line is on the line of the row and the others follow below it. <see langword="null"/> for the other pieces.
        /// </summary>
        public IReadOnlyList<TextLine>? Lines { get; set; }

        /// <summary>Gets or sets the alignment of each line of a text field inside <see cref="Width"/>; left for the other pieces.</summary>
        public TextAlignment Align { get; set; }
        /// <summary>Gets or sets the line token of a line; <see langword="null"/> for a gap or text.</summary>
        public SignatoryLineToken? Token { get; set; }

        /// <summary>Gets or sets the style of a line.</summary>
        public RunStyle? Style { get; set; }

        /// <summary>Gets or sets the number of underscores of a line in the underscore style.</summary>
        public int Characters { get; set; }
    }

    /// <summary>
    ///     Which lines of a signer already carry the anchor and the signature field: only the first signature line and the
    ///     first date line do, so that the anchors and the field names stay unique.
    /// </summary>
    private sealed class SignerLines
    {
        /// <summary>Gets or sets a value indicating whether the first signature line was laid out.</summary>
        public bool Signature { get; set; }

        /// <summary>Gets or sets a value indicating whether the first date line was laid out.</summary>
        public bool Date { get; set; }
    }

    /// <summary>
    ///     Lays out the block of one signer in the stacked layout: a division with one row for each row template that has
    ///     something to show, kept together on one page.
    /// </summary>
    /// <param name="signer">The signer.</param>
    /// <param name="templates">The row templates.</param>
    /// <param name="rowStyle">The block style of the rows.</param>
    /// <param name="request">What to draw.</param>
    /// <param name="gapBefore">The space above the first row in points.</param>
    /// <param name="emptyGroup">
    ///     The values of a group without signers, or <see langword="null"/> for a signer: the rows are then those of
    ///     <c>empty-rows</c>, whose line tokens are left out, so nothing a signer would be asked for (a line, an anchor, a
    ///     signature field) is ever written for a group that has nobody to sign.
    /// </param>
    /// <returns>The rows; empty when no row has anything to show.</returns>
    private List<FlowRow> BuildStackedSigner(Signer signer, IReadOnlyList<string> templates, BlockStyle rowStyle, SignatoryRequest request, double gapBefore, EmptyGroupFieldContext? emptyGroup = null)
    {
        var division = new StructureNode(StructureKind.Division, null);
        FieldContext context = emptyGroup is not null ? emptyGroup : new SignerFieldContext(request.Fields, signer);
        var done = new SignerLines();
        var built = new List<FlowRow>();
        var rowGap = _theme.Signatories.RowGap;
        foreach (var template in templates)
        {
            var rows = BuildStackedRow(template, signer, rowStyle, division, context, request, done, emptyGroup is not null);

            // The row gap opens the space above every template after the first one that has something to show
            if (rowGap > 0 && rows.Count > 0 && built.Count > 0)
            {
                rows[0] = rows[0] with { GapBefore = rowGap };
            }

            built.AddRange(rows);
        }

        // The rows of one signer stay on one page, and the space above the block is that of the caller
        for (var i = 0; i < built.Count; i++)
        {
            built[i] = built[i] with { GapBefore = i == 0 ? gapBefore : built[i].GapBefore, KeepWithNext = i < built.Count - 1 };
        }

        return built;
    }

    /// <summary>
    ///     Lays out one row template of a signer: one line when it holds a signature or date line, a text field of a fixed
    ///     width, or a gap (the row is then laid out in columns), otherwise a paragraph that wraps; a row whose fields are all
    ///     empty is left out unless it holds a line.
    /// </summary>
    private List<FlowRow> BuildStackedRow(
        string template,
        Signer signer,
        BlockStyle rowStyle,
        StructureNode division,
        FieldContext context,
        SignatoryRequest request,
        SignerLines done,
        bool emptyGroup = false)
    {
        var run = CreateRunStyle(rowStyle.Text, null);
        var atoms = ReadRowAtoms(template, run, context, out var fieldCount, out var filled, emptyGroup);
        var hasLine = atoms.Any(atom => atom.Line is not null);

        // A row with a text field of a fixed width or a gap is laid out in columns, like a row with lines
        var columnar = atoms.Any(atom => atom.Width is not null || atom.IsGap);
        if (!hasLine && ((fieldCount > 0 && filled == 0) || atoms.All(atom => atom.Text.Trim().Length == 0)))
        {
            return [];
        }

        var node = new StructureNode(StructureKind.Paragraph, division);
        var lineHeight = rowStyle.Text.LineHeight * rowStyle.Text.Size;
        var baseline = run.Face.BaselineOffset(rowStyle.Text.Size, lineHeight);
        if (hasLine || columnar)
        {
            return [BuildLineRow(template, atoms, rowStyle, node, division, signer, request, done, lineHeight, baseline)];
        }

        var lines = LineBreaker.Break([.. atoms.Select(atom => (IInlineItem)new TextItem(atom.Text, atom.Style))], Math.Max(request.Width, 1), false);
        var rows = new List<FlowRow>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var x = AlignmentOffset(rowStyle.Alignment, request.Width, lines[i].Width);
            IRowItem[] items = [new RowText(x, 0, lineHeight, baseline, lines[i], node)];
            rows.Add(new FlowRow(0, lineHeight, items, true, i, lines.Count));
        }

        return rows;
    }

    /// <summary>
    ///     Expands the fields of a row template and cuts it into text and lines, in the character styles it names.
    /// </summary>
    /// <remarks>
    ///     The template is split into character styles before any field is expanded, so that a value can never write a
    ///     span. A field the signer and the document do not have expands to nothing (the row is then left out when none of
    ///     its fields has a value) and its missing value is not reported here, because <see cref="ReportUnknownRowFields"/>
    ///     reports a field that nothing defines once for the template; a malformed field is an error, as everywhere. A text
    ///     field with a width (<c>{group:60pt}</c>) becomes an atom of that width (also when it is empty) and a gap
    ///     (<c>{gap:60pt}</c>) an empty atom of its width; a malformed width gives a field without a width and no gap, and is
    ///     reported by <see cref="ReportBadRowWidths"/>.
    /// </remarks>
    /// <param name="template">The row template.</param>
    /// <param name="run">The style of the row outside a span.</param>
    /// <param name="context">The values.</param>
    /// <param name="fieldCount">Receives the number of fields of the template.</param>
    /// <param name="filled">Receives the number of those fields that have a value.</param>
    /// <param name="dropLines">Whether the line tokens are left out (the row of a group without signers).</param>
    /// <returns>The text and the lines in order.</returns>
    private List<RowAtom> ReadRowAtoms(string template, RunStyle run, FieldContext context, out int fieldCount, out int filled, bool dropLines = false)
    {
        var atoms = new List<RowAtom>();
        fieldCount = 0;
        filled = 0;
        var literal = new StringBuilder();

        // The place of the template in the theme (as written) names where a malformed field is read
        var (source, templateLine) = context.PlaceOfTemplate(template, "signatories");

        // Conditional groups are decided first (the line tokens are not fields), so that only the groups that stay are read
        template = FieldTemplate.ResolveGroups(
            template,
            context,
            _diagnostics,
            source,
            templateLine,
            isNotAField: SignatoryRowToken.IsNotAField,
            widths: true);
        foreach (var piece in FieldTemplate.SplitSpans(template))
        {
            var style = run;
            if (piece.Class is not null)
            {
                style = _theme.Spans.TryGetValue(piece.Class, out var spanStyle) ? ApplySpan(_fonts, run, spanStyle) : ReportUnknownSpan(piece.Class, run, null, null);
            }

            var text = piece.Text;
            var index = 0;
            while (index < text.Length)
            {
                var c = text[index];
                if ((c == '{' || c == '}') && index + 1 < text.Length && text[index + 1] == c)
                {
                    literal.Append(c);
                    index += 2;
                }
                else if (c == '}')
                {
                    _ = FieldTemplate.Expand("}", context, _diagnostics, source, templateLine);
                    index++;
                }
                else if (c == '{')
                {
                    var end = text.IndexOf('}', index + 1);
                    if (end < 0)
                    {
                        _ = FieldTemplate.Expand(text[index..], context, _diagnostics, source, templateLine);
                        break;
                    }

                    var expression = text.Substring(index + 1, end - index - 1);
                    if (SignatoryLineToken.TryParse(expression, out var token, out _) && token is not null)
                    {
                        // A group without signers has nothing to sign: the line is left out (and reported by the caller)
                        if (!dropLines)
                        {
                            AddAtom(atoms, literal, style);
                            atoms.Add(new RowAtom(string.Empty, style, token));
                        }
                    }
                    else if (SignatoryRowToken.IsGap(expression, out var gapText))
                    {
                        // A malformed gap is reported once for the template and is left out
                        if (SignatoryRowWidth.TryParse(gapText, out var gapWidth, out _))
                        {
                            AddAtom(atoms, literal, style);
                            atoms.Add(new RowAtom(string.Empty, style, null) { Width = gapWidth.ToPoints(style.Measure("0")), IsGap = true });
                        }
                    }
                    else
                    {
                        fieldCount++;
                        var scratch = new List<Diagnostic>();
                        var value = FieldTemplate.Expand("{" + expression + "}", context, scratch, source, templateLine, widths: true);
                        _diagnostics.AddRange(scratch.Where(diagnostic => diagnostic.Code != DiagnosticCodes.MissingField));
                        if (value.Length > 0)
                        {
                            filled++;
                        }

                        // A field with a width is a cell of that width (also when it is empty, so that the columns stay in
                        // place); a malformed width is reported once for the template and the field has none
                        var bar = expression.IndexOf('|', StringComparison.Ordinal);
                        _ = FieldTemplate.SplitWidth(bar < 0 ? expression : expression[..bar], out var widthText, out var alignText);
                        if (widthText is not null && SignatoryRowWidth.TryParse(widthText, out var cellWidth, out _))
                        {
                            AddAtom(atoms, literal, style);
                            var shown = MakeShowable(style.Face, TextTransforms.Apply(value, style.Transform), null, null);

                            // A bad alignment word is reported once for the template and the field is aligned left
                            _ = SignatoryRowAlign.TryParse(alignText, out var cellAlign, out _);
                            atoms.Add(new RowAtom(shown, style, null) { Width = cellWidth.ToPoints(style.Measure("0")), Align = cellAlign });
                        }
                        else
                        {
                            literal.Append(value);
                        }
                    }

                    index = end + 1;
                }
                else
                {
                    literal.Append(c);
                    index++;
                }
            }

            AddAtom(atoms, literal, style);
        }

        return atoms;
    }

    /// <summary>
    ///     Adds the collected text as an atom of a style (after the text transform and the replacement of characters the
    ///     font cannot show) and clears it.
    /// </summary>
    private void AddAtom(List<RowAtom> atoms, StringBuilder literal, RunStyle style)
    {
        if (literal.Length == 0)
        {
            return;
        }

        var shown = MakeShowable(style.Face, TextTransforms.Apply(literal.ToString(), style.Transform), null, null);
        literal.Clear();
        atoms.Add(new RowAtom(shown, style, null));
    }

    /// <summary>
    ///     Lays out a row that holds signature or date lines, text fields of a fixed width, or gaps as one line (taller when a
    ///     text field wraps): the texts at their natural width, the fields and gaps at their width, and the lines at their
    ///     length, from the left edge (or as the row style aligns them).
    /// </summary>
    /// <remarks>
    ///     When the row is wider than the block the last text wraps in the room that is left (a row in columns only), the lines
    ///     are shortened in proportion (never below nothing); a row that still does not fit is reported. The first signature
    ///     line of a signer carries the anchor, the date line carries the date anchor, and a signature line carries the
    ///     signature field when the surface asks for fields; they all sit on the first line of text, so the lines of every
    ///     row start at the same place. The lines
    ///     (rules and underscores) and the anchors are artifacts; the texts belong to the paragraph of the row.
    /// </remarks>
    private FlowRow BuildLineRow(
        string template,
        List<RowAtom> atoms,
        BlockStyle rowStyle,
        StructureNode node,
        StructureNode division,
        Signer signer,
        SignatoryRequest request,
        SignerLines done,
        double lineHeight,
        double baseline)
    {
        var signatory = _theme.Signatories;
        var line = signatory.Line;
        var anchor = signatory.Anchors;
        var underscore = line.Style == SignatoryLineStyle.Underscore;
        var parts = CutRow(atoms, line, underscore);

        // A line break of a value ends the line of the last text, which then hangs where it starts
        BreakAtLineFeed(parts, request.Width);

        // A row in columns that is wider than the block wraps its last text in the room that is left, under its own start
        var columnar = atoms.Any(atom => atom.Width is not null || atom.IsGap);
        if (columnar && parts.Sum(part => part.Width) > request.Width + 0.001)
        {
            WrapLastText(parts, request.Width);
        }

        // Shorten the lines in proportion when the row is wider than the block
        var total = parts.Sum(part => part.Width);
        var lines = parts.Where(part => part.Token is not null).ToList();
        var lineWidths = lines.Sum(part => part.Width);
        if (total > request.Width + 0.001 && lineWidths > 0)
        {
            var factor = Math.Max(lineWidths - (total - request.Width), 0) / lineWidths;
            foreach (var part in lines)
            {
                if (underscore)
                {
                    part.Characters = Math.Max((int)Math.Floor(part.Characters * factor), 0);
                    part.Width = part.Characters == 0 ? 0 : part.Style!.Measure(new string('_', part.Characters));
                }
                else
                {
                    part.Width *= factor;
                }
            }

            total = parts.Sum(part => part.Width);
        }

        if (total > request.Width + 0.01)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.SignatoryProblem,
                $"The row '{template}' of the stacked signatory block is wider than the block ({request.Width.ToString("0.#", CultureInfo.InvariantCulture)} pt) even without its lines; shorten the texts or the row.",
                null,
                null));
        }

        // The signature field sits above the line, so the row makes room for it
        var ruleTop = baseline + line.Drop;
        var lineY = underscore ? baseline : ruleTop;
        var fieldHeight = signatory.Fields.Height;
        var wantsField = request.SignatureFields && !done.Signature
            && lines.Any(part => part.Token!.Kind == SignatoryLineKind.Signature && part.Width > 0);
        var pad = wantsField ? Math.Max(0, fieldHeight - lineY) : 0;

        // The lines sit on the first text line; a text field that wraps makes the row grow downward
        var textExtent = lineHeight * Math.Max(parts.Select(part => part.Lines?.Count ?? 1).DefaultIfEmpty(1).Max(), 1);
        var height = pad + (lines.Count > 0 && !underscore ? Math.Max(textExtent, ruleTop + line.Width) : textExtent);

        var items = new List<IRowItem>();
        var x = AlignmentOffset(rowStyle.Alignment, request.Width, total);
        foreach (var part in parts)
        {
            if (part.Lines is not null)
            {
                for (var i = 0; i < part.Lines.Count; i++)
                {
                    // Each line stands inside the width of the field by the alignment of the field; the width alone moves the next piece
                    items.Add(new RowText(x + AlignmentOffset(part.Align, part.Width, part.Lines[i].Width), pad + (i * lineHeight), lineHeight, baseline, part.Lines[i], node));
                }
            }
            else if (part.Segments is not null)
            {
                items.Add(new RowText(x, pad, lineHeight, baseline, new TextLine(part.Segments, part.Width, 0), node));
            }
            else if (part.Token is { } token && part.Width > 0)
            {
                AddLine(items, part, token, x, pad, lineHeight, baseline, ruleTop, line, anchor, division, signer, request, done, fieldHeight);
            }

            x += part.Width;
        }

        return new FlowRow(0, height, items, true, 0, 1);
    }

    /// <summary>
    ///     Adds the items of one signature or date line to a row: the rule or the underscores, and for the first line of its
    ///     kind the anchor and (for a signature line) the signature field.
    /// </summary>
    private void AddLine(
        List<IRowItem> items,
        RowPart part,
        SignatoryLineToken token,
        double x,
        double pad,
        double lineHeight,
        double baseline,
        double ruleTop,
        SignatoryLine line,
        AnchorStyle anchor,
        StructureNode division,
        Signer signer,
        SignatoryRequest request,
        SignerLines done,
        double fieldHeight)
    {
        var underscore = line.Style == SignatoryLineStyle.Underscore;
        if (underscore)
        {
            var style = part.Style! with { Color = line.Color };
            var text = new string('_', part.Characters);
            items.Add(new RowText(x, pad, lineHeight, baseline, new TextLine([new LineSegment(text, style, part.Width)], part.Width, 0), division) { Decoration = true });
        }
        else
        {
            items.Add(new RowBox(x, pad + ruleTop, part.Width, line.Width, line.Color));
        }

        var isSignature = token.Kind == SignatoryLineKind.Signature;
        if (isSignature ? done.Signature : done.Date)
        {
            return;
        }

        if (isSignature)
        {
            done.Signature = true;
        }
        else
        {
            done.Date = true;
        }

        var lineY = pad + (underscore ? baseline : ruleTop);
        if (isSignature && request.SignatureFields)
        {
            var name = SignatoryModel.Expand(_theme.Signatories.Fields.Name, signer).Replace('.', '_');
            items.Add(new RowSignatureField(x, lineY - fieldHeight, part.Width, fieldHeight, name, division));
        }

        var pattern = isSignature ? anchor.Signature : anchor.Date;
        if (request.Anchors && pattern is { Length: > 0 })
        {
            items.Add(AnchorText(SignatoryModel.Expand(pattern, signer), anchor, division, x + anchor.OffsetX, lineY + anchor.OffsetY));
        }
    }

    /// <summary>
    ///     The narrowest underscore in points from which a length in points is turned into a count of underscores; a letter
    ///     spacing can make an underscore narrower, and then a line has one underscore (or the characters it names) and
    ///     never a negative or huge width.
    /// </summary>
    private const double MinUnderscoreWidth = 0.5;

    /// <summary>
    ///     Wraps the last text of a row in columns in the room that is left to the right edge of the block, hanging at the
    ///     place where the text starts, so that a long name after a gap runs under the indent and not off the block.
    /// </summary>
    /// <remarks>
    ///     Only the last text is wrapped, and only when nothing but empty space follows it; the other texts keep their natural
    ///     width, and a row that is still too wide is reported by the caller. When the pieces in front of the text leave no
    ///     room (less than one point) the text is not wrapped.
    /// </remarks>
    /// <param name="parts">The pieces of the row; the last text is replaced by its wrapped form.</param>
    /// <param name="width">The width of the block in points.</param>
    private static void WrapLastText(List<RowPart> parts, double width)
    {
        var last = parts.FindLastIndex(part => part.Source is not null);
        if (last < 0 || parts.Skip(last + 1).Any(part => part.Token is not null || part.Lines is not null || part.Segments is not null))
        {
            return;
        }

        var room = width - parts.Take(last).Sum(part => part.Width);
        if (room < 1)
        {
            return;
        }

        var wrapped = LineBreaker.Break([.. parts[last].Source!.Select(piece => (IInlineItem)new TextItem(piece.Text, piece.Style))], room, false);
        parts[last].Lines = wrapped;
        parts[last].Segments = null;
        parts[last].Width = wrapped.Count == 0 ? 0 : wrapped.Max(l => l.Width);
    }

    /// <summary>
    ///     Breaks the last text of a row at the line feeds of its value (a <c>&lt;br&gt;</c> or the line ending of a quoted or
    ///     block scalar), in the room that is left, hanging at the place where the text starts.
    /// </summary>
    /// <remarks>
    ///     Only the last text is broken, and only when nothing but empty space follows it, as for <see cref="WrapLastText"/>.
    ///     A line feed of any other text, or of a text that has no room, is not honored: it stands as a space (see
    ///     <see cref="FlattenLineFeeds"/>), so two words are never joined.
    /// </remarks>
    /// <param name="parts">The pieces of the row; the last text is replaced by its broken form when it holds a line feed.</param>
    /// <param name="width">The width of the block in points.</param>
    private static void BreakAtLineFeed(List<RowPart> parts, double width)
    {
        var last = parts.FindLastIndex(part => part.Source is not null);
        if (last >= 0 && parts[last].HasLineFeed)
        {
            WrapLastText(parts, width);
        }
    }

    /// <summary>
    ///     Turns every run of white space that holds a line feed into one space, so that a line feed that is not honored never
    ///     joins two words (or leaves two spaces where an author wrote a break next to one).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with a space in place of each line feed and the white space around it.</returns>
    private static string FlattenLineFeeds(string text)
    {
        if (!text.Contains('\n', StringComparison.Ordinal))
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            if (!char.IsWhiteSpace(text[i]))
            {
                result.Append(text[i++]);
                continue;
            }

            var start = i;
            var hasLineFeed = false;
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                hasLineFeed |= text[i] == '\n';
                i++;
            }

            result.Append(hasLineFeed ? " " : text[start..i]);
        }

        return result.ToString();
    }

    /// <summary>
    ///     Cuts the atoms of a row with lines into the pieces that are laid out from left to right: texts (without the white
    ///     space at their ends, which becomes a gap), gaps, text fields of a fixed width (wrapped inside it, never cut), and
    ///     lines with their width.
    /// </summary>
    private List<RowPart> CutRow(List<RowAtom> atoms, SignatoryLine line, bool underscore)
    {
        var parts = new List<RowPart>();
        var group = new List<(string Text, RunStyle Style)>();

        void Flush()
        {
            if (group.Count == 0)
            {
                return;
            }

            var lead = 0.0;
            while (group.Count > 0)
            {
                var (text, style) = group[0];
                var trimmed = text.TrimStart();
                lead += style.Measure(text[..(text.Length - trimmed.Length)]);
                if (trimmed.Length > 0)
                {
                    group[0] = (trimmed, style);
                    break;
                }

                group.RemoveAt(0);
            }

            var trail = 0.0;
            while (group.Count > 0)
            {
                var (text, style) = group[^1];
                var trimmed = text.TrimEnd();
                trail += style.Measure(text[trimmed.Length..]);
                if (trimmed.Length > 0)
                {
                    group[^1] = (trimmed, style);
                    break;
                }

                group.RemoveAt(group.Count - 1);
            }

            if (lead > 0)
            {
                parts.Add(new RowPart { Width = lead });
            }

            if (group.Count > 0)
            {
                // Small capitals are split here, as everywhere that text becomes segments, so the measured piece is the drawn piece
                // A line feed (a line break of a field value) stands as a space in the text on one line: it never joins two
                // words, and the part is wrapped at the line feed when there is room (see BreakAtLineFeed)
                var segments = group
                    .SelectMany(entry => SmallCaps.Split(FlattenLineFeeds(entry.Text), entry.Style))
                    .Select(piece => new LineSegment(piece.Text, piece.Style, piece.Style.Measure(piece.Text)))
                    .ToList();
                parts.Add(new RowPart
                {
                    Segments = segments,
                    Width = segments.Sum(segment => segment.Width),
                    Source = [.. group],
                    HasLineFeed = group.Any(entry => entry.Text.Contains('\n', StringComparison.Ordinal))
                });
            }

            if (trail > 0)
            {
                parts.Add(new RowPart { Width = trail });
            }

            group.Clear();
        }

        foreach (var atom in atoms)
        {
            if (atom.IsGap)
            {
                Flush();
                parts.Add(new RowPart { Width = Math.Max(atom.Width ?? 0, 0) });
                continue;
            }

            if (atom.Width is { } cellWidth && atom.Line is null)
            {
                // A text field of a fixed width takes exactly that width: shorter text stands at its left edge, longer text wraps
                // inside it (the break ladder goes down to single characters) and is never cut, so the row grows taller
                Flush();
                var cellLines = atom.Text.Length == 0
                    ? []
                    : LineBreaker.Break([new TextItem(atom.Text, atom.Style)], Math.Max(cellWidth, 1), false);
                parts.Add(new RowPart { Width = cellWidth, Lines = cellLines, Align = atom.Align });
                continue;
            }

            if (atom.Line is not { } token)
            {
                group.Add((atom.Text, atom.Style));
                continue;
            }

            Flush();
            var unit = atom.Style.Measure("_");
            var part = new RowPart { Token = token, Style = atom.Style };
            if (underscore)
            {
                // A letter spacing can make an underscore as wide as nothing, or narrower: then the count cannot come
                // from the length, so a line has the characters it names, or one, and never a negative width
                part.Characters = token.Characters ?? (unit >= MinUnderscoreWidth ? Math.Max((int)Math.Round((token.Points ?? line.Length) / unit), 1) : 1);
                part.Width = Math.Max(atom.Style.Measure(new string('_', part.Characters)), 0);
            }
            else
            {
                part.Width = Math.Max(token.Characters is { } characters ? characters * unit : token.Points ?? line.Length, 0);
            }

            parts.Add(part);
        }

        Flush();
        return parts;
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
        var headerRun = CreateRunStyle(style.Text with { Weight = style.HeaderBold ? FontWeight.Strong(style.Text.Weight) : style.Text.Weight, Size = style.HeaderSize ?? style.Text.Size }, null);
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
                if (SignatoryModel.FieldValue(signer, column.Field) is { Length: > 0 } text)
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
    ///     Gets the alignment of a cell of a signer table, which is a generated table that takes the same alignment keys
    ///     of the table style as a Markdown table.
    /// </summary>
    /// <remarks>
    ///     A header cell takes the <c>header-align</c> of the style when it has one; every other cell, and a header cell
    ///     without it, takes the <c>align</c> of its column, then the <c>align</c> of the style, then left.
    /// </remarks>
    /// <param name="style">The table style of the signer table.</param>
    /// <param name="column">The alignment the theme gives the column, or <see langword="null"/>.</param>
    /// <param name="isHeader">Whether the cell is a header cell.</param>
    private static TextAlignment SignatoryAlignment(TableStyle style, TextAlignment? column, bool isHeader) =>
        (isHeader ? style.HeaderAlign : null) ?? column ?? style.Align ?? TextAlignment.Left;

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
            Weight = style.HeaderBold ? FontWeight.Strong(style.Text.Weight) : style.Text.Weight,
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
                var x = cellX + style.PadLeft + AlignmentOffset(SignatoryAlignment(style, columns[c].Align, true), cellWidth - (style.PadLeft + style.PadRight), wrapped[c][l].Width);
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
            var text = columns[c].IsLine ? string.Empty : SignatoryModel.FieldValue(signer, columns[c].Field) ?? string.Empty;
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
                var x = cellX + style.PadLeft + AlignmentOffset(SignatoryAlignment(style, columns[c].Align, false), cellWidth - (style.PadLeft + style.PadRight), wrapped[c][l].Width);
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
