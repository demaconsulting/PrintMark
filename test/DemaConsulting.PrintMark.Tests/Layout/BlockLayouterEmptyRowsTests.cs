using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the <c>empty-rows</c> of the stacked signatory layout as <see cref="BlockLayouter"/> lays it out (issue
///     94): a group without signers is laid out by the row machinery of the signers, so that its label (<c>{group}</c>)
///     and its text (<c>{empty}</c>) line up with the rows of the signers; nothing a signer is asked for is ever written for
///     it; the table layout and a theme without the key are as they were; the diagnostics for what a group without signers
///     cannot give.
/// </summary>
public class BlockLayouterEmptyRowsTests
{
    private const double Width = 468;

    private const string SignerRow = "\"{group:99pt:right}{gap:20pt}{signature-line:160pt}\"";

    private const string EmptyRow = "\"{group:99pt:right}{gap:20pt}{empty}\"";

    private static MetaMap Person(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, MetaValue>(field.Key, new MetaScalar(field.Value))));

    private static MetaMap Metadata(params (string Key, MetaValue Value)[] more) =>
        new([
            new KeyValuePair<string, MetaValue>("a", new MetaList([Person(("name", "A. Writer"), ("role", "Lead"))])),
            .. more.Select(item => new KeyValuePair<string, MetaValue>(item.Key, item.Value))
        ]);

    /// <summary>
    ///     Binds a theme with the groups Author (signers) and Approver (none unless the metadata lists some).
    /// </summary>
    private static Theme Make(
        string? emptyRows = EmptyRow,
        string rows = SignerRow,
        string layout = "stacked",
        string extra = "",
        string empty = "N/A: reason",
        string approver = "")
    {
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  layout: " + layout + "\n  group-headings: false\n  rows: [" + rows + "]\n"
            + (emptyRows is null ? string.Empty : "  empty-rows: [" + emptyRows + "]\n")
            + extra
            + "  groups: [{id: a, key: a, heading: \"Author:\"}, {id: b, key: b, heading: \"Approver:\", empty: \"" + empty + "\"" + approver + "}]\n"
            + "styles:\n  spans:\n    label: {bold: true}\n",
            out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static SignatoryRowSet Lay(
        Theme theme,
        MetaMap metadata,
        out BlockLayouter layouter,
        bool strict = false,
        bool anchors = false,
        bool fields = false,
        IReadOnlyList<string>? emptyRows = null,
        double? pageHeight = null)
    {
        var style = theme.Signatories;
        var groups = SignatoryModel.Resolve(style, metadata, []);
        var request = new SignatoryRequest(groups, style.Columns, Width, anchors, false, new FieldContext(metadata, null, strict))
        {
            EmptyRows = emptyRows,
            SignatureFields = fields,
            PageHeight = pageHeight
        };
        layouter = new BlockLayouter(theme, FontLibrary.Default);
        return layouter.BuildSignatoryLayout(request, 0);
    }

    private static SignatoryRowSet Lay(Theme theme, MetaMap metadata) => Lay(theme, metadata, out _);

    /// <summary>
    ///     Gets the rows of the second group (Approver).
    /// </summary>
    private static List<FlowRow> ApproverRows(SignatoryRowSet set) => [.. set.Rows.Skip(set.Spans[1].FirstRow)];

    private static List<RowText> Texts(FlowRow row) => [.. row.Items.OfType<RowText>().Where(text => !text.Decoration)];

    /// <summary>
    ///     Proves the reproduction of the issue: the label of the empty group ends at the right edge of the 99-point label
    ///     column (as the labels of the signers do) and the empty text starts where the signing lines of the signers start,
    ///     the 119 points of the label and the gap, which the plain empty text cannot do (it starts at the left edge).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRows_LabelEndsInTheColumnAndTextStartsAtTheSigningLine()
    {
        // Act
        var set = Lay(Make(), Metadata(), out var layouter);

        // Assert: the signer row for reference
        var signer = set.Rows[0];
        Assert.Equal(119, signer.Items.OfType<RowBox>().Single().X, 6);
        var signerLabel = Texts(signer).Single();
        Assert.Equal(99, signerLabel.X + signerLabel.Line.Width, 6);

        // Assert: the empty group is one row with the label and the text
        var empty = ApproverRows(set);
        var row = Assert.Single(empty);
        var texts = Texts(row);
        Assert.Equal(["Approver:", "N/A: reason"], texts.Select(text => text.Line.Text));
        Assert.Equal(99, texts[0].X + texts[0].Line.Width, 6);
        Assert.Equal(119, texts[1].X, 6);
        Assert.Empty(row.Items.OfType<RowBox>());
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a theme without <c>empty-rows</c> gives the empty text as one paragraph at the left edge, as before.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_NoEmptyRows_IsOneParagraphAtTheLeftEdge()
    {
        // Act
        var set = Lay(Make(emptyRows: null), Metadata(), out var layouter);

        // Assert
        var row = Assert.Single(ApproverRows(set));
        var text = Assert.Single(Texts(row));
        Assert.Equal(("N/A: reason", 0.0), (text.Line.Text, text.X));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the table layout ignores <c>empty-rows</c>: the rows are those of the same theme without the key.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_TableLayout_IgnoresEmptyRows()
    {
        // Arrange
        var with = Make(layout: "table");
        var without = Make(emptyRows: null, layout: "table");

        // Act
        var a = Lay(with, Metadata(), out var layouterA);
        var b = Lay(without, Metadata(), out var layouterB);

        // Assert
        Assert.Equal(b.Rows.Count, a.Rows.Count);
        Assert.Equal(
            b.Rows.Select(row => (row.GapBefore, row.Height, Texts: Texts(row).Select(text => (text.X, text.Line.Text)).ToList())),
            a.Rows.Select(row => (row.GapBefore, row.Height, Texts: Texts(row).Select(text => (text.X, text.Line.Text)).ToList())));
        Assert.Equal(layouterB.Diagnostics.Select(d => d.Message), layouterA.Diagnostics.Select(d => d.Message));
    }

    /// <summary>
    ///     Proves that a text that is wider than the room wraps under its own start (not under the label) and makes the row
    ///     taller, as a long name after a gap does.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRows_LongTextWrapsUnderItsOwnStart()
    {
        // Arrange
        var theme = Make(empty: "N/A: this approval is not needed because the change touches only the documentation of the tool and nothing that ships to a customer");

        // Act
        var set = Lay(theme, Metadata());

        // Assert
        var row = Assert.Single(ApproverRows(set));
        var lines = Texts(row).Skip(1).ToList();
        Assert.True(lines.Count >= 2, $"{lines.Count} lines");
        Assert.All(lines, line => Assert.Equal(119, line.X, 6));
        Assert.True(row.Height > lines[0].Height * 1.5, $"{row.Height}");
    }

    /// <summary>
    ///     Proves that the empty rows of a request (a layer) win over those of the theme.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_RequestEmptyRows_WinOverTheTheme()
    {
        // Act
        var set = Lay(Make(), Metadata(), out _, emptyRows: ["{group:50pt}{empty}"]);

        // Assert
        var texts = Texts(Assert.Single(ApproverRows(set)));
        Assert.Equal(0, texts[0].X, 6);
        Assert.Equal(50, texts[1].X, 6);
    }

    /// <summary>
    ///     Proves two templates with a row gap: two rows, the gap above the second, the first kept with the second, and the
    ///     rows tagged as the rows of a signer are (one division, the flow of the group).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_TwoEmptyRows_AreKeptTogetherWithTheRowGap()
    {
        // Arrange
        var theme = Make(emptyRows: EmptyRow + ", \"{gap:119pt}[{empty}]{.label}\"", extra: "  row-gap: 5\n");

        // Act
        var set = Lay(theme, Metadata());

        // Assert
        var rows = ApproverRows(set);
        Assert.Equal(2, rows.Count);
        Assert.Equal(5, rows[1].GapBefore, 6);
        Assert.Equal((true, false), (rows[0].KeepWithNext, rows[1].KeepWithNext));
        Assert.All(rows, row => Assert.NotNull(row.Table));
        Assert.Equal(119, Texts(rows[1]).Single().X, 6);
    }

    /// <summary>
    ///     Proves what <c>{empty}</c> is: the empty text with its conditional groups resolved and its fields expanded, as
    ///     plain text (the character styles are taken off), and never parsed again by the rows, so that a gap written in it
    ///     leaves no space in the row (it is a field of the empty text, not a token of the row).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyField_IsTheExpandedPlainEmptyText()
    {
        // Arrange
        var theme = Make(empty: "[N/A]{.label}{? - {why}} {gap:300pt}{{x}}");

        // Act
        var withWhy = Lay(theme, Metadata(("why", new MetaScalar("minor change"))), out _);
        var withoutWhy = Lay(theme, Metadata(), out _);

        // Assert
        Assert.Equal("N/A - minor change {x}", Texts(Assert.Single(ApproverRows(withWhy)))[1].Line.Text);
        Assert.StartsWith("N/A ", Texts(Assert.Single(ApproverRows(withoutWhy)))[1].Line.Text, StringComparison.Ordinal);
        Assert.Equal(119, Texts(Assert.Single(ApproverRows(withWhy)))[1].X, 6);
    }

    /// <summary>
    ///     Proves that nothing a signer is asked for is ever written for an empty group: with anchors and signature fields
    ///     on, and with line tokens in the templates and in the empty text, the rows of the group have no line, no anchor, and
    ///     no signature field, while the signer of the other group has all three.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRows_NeverWriteLinesAnchorsOrSignatureFields()
    {
        // Arrange
        var theme = Make(
            emptyRows: "\"{group:99pt:right}{signature-line:100pt}{empty}\", \"{date-line:50pt}\", \"{group}  {signature-line} {date-line}\"",
            empty: "N/A {signature-line:50pt}");

        // Act
        var set = Lay(theme, Metadata(), out _, anchors: true, fields: true);

        // Assert: the signer has the line, the anchor, and the field
        Assert.Single(set.Rows[0].Items.OfType<RowBox>());
        Assert.Single(set.Rows[0].Items.OfType<RowSignatureField>());
        Assert.Contains(set.Rows[0].Items.OfType<RowText>(), text => text.Line.Text.StartsWith(@"\s", StringComparison.Ordinal));

        // Assert: the empty group has only its texts
        var rows = ApproverRows(set);
        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.All(row.Items, item => Assert.True(item is RowText { Decoration: false })));
        Assert.DoesNotContain(rows.SelectMany(Texts), text => text.Line.Text.StartsWith(@"\", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves the signer-only fields: <c>{name}</c> and <c>{index}</c> in the empty rows are reported once each as
    ///     PM0015 (information, a warning under strict) and show nothing, a field with a default or a field of the metadata is not
    ///     reported, and <c>{group}</c> and <c>{empty}</c> are not.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info)]
    [InlineData(true, DiagnosticSeverity.Warning)]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRowsWithSignerFields_ReportsMissingFieldOnce(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        var theme = Make(emptyRows: "\"{group:99pt:right}{name} {index}\", \"{name}{n}{role|}{title}{empty}\"");

        // Act
        var set = Lay(theme, Metadata(("title", new MetaScalar("Plan"))), out var layouter, strict);

        // Assert
        var missing = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Equal(["name", "index", "n"], missing.Select(d => d.Message.Split('\'')[1].Trim('{', '}')));
        Assert.All(missing, d => Assert.Equal(severity, d.Severity));
        Assert.Contains("'empty-rows'", missing[0].Message, StringComparison.Ordinal);
        Assert.Equal("Approver:", Texts(ApproverRows(set)[0])[0].Line.Text);
    }

    /// <summary>
    ///     Proves that the field <c>{empty}</c> in the rows of a signer is reported as PM0015 with the hint that it belongs to
    ///     <c>empty-rows</c>.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyFieldInSignerRows_IsReportedWithAHint()
    {
        // Arrange
        var theme = Make(rows: "\"{group:99pt:right}{empty}\", \"{signature-line:20ch}\"");

        // Act
        _ = Lay(theme, Metadata(), out var layouter);

        // Assert
        var problem = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal(DiagnosticSeverity.Info, problem.Severity);
        Assert.Contains("'empty-rows' only", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>{empty}</c> is reserved to <c>empty-rows</c>: with a key <c>empty</c> in the metadata it is still
    ///     reported in the rows of a signer as PM0015 (information, a warning under strict) with the hint, and it shows nothing
    ///     (the metadata value is not seen), while <c>{empty|default}</c> is deliberate: it is not reported and gives its
    ///     default.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info)]
    [InlineData(true, DiagnosticSeverity.Warning)]
    public void BlockLayouter_BuildSignatoryLayout_EmptyFieldInSignerRowsWithMetadataKey_IsStillReportedAndShowsNothing(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        var theme = Make(rows: "\"{group:99pt:right}{empty}\", \"{empty|fallback}\"");

        // Act
        var set = Lay(theme, Metadata(("empty", new MetaScalar("LEAKED"))), out var layouter, strict);

        // Assert
        var problem = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal(severity, problem.Severity);
        Assert.Contains("'empty-rows' only", problem.Message, StringComparison.Ordinal);
        var signer = set.Rows.Take(set.Spans[1].FirstRow).SelectMany(Texts).Select(text => text.Line.Text).ToList();
        Assert.Equal(["Author:", "fallback"], signer);
    }

    /// <summary>
    ///     Proves that <c>{index}</c> and <c>{n}</c> are reserved to the rows of a signer: with keys <c>index</c> and <c>n</c>
    ///     in the metadata they are still reported in the empty rows as PM0015 (information, a warning under strict) and show
    ///     nothing for the group without signers, a field with a default is not reported and gives its default, and an
    ///     ordinary key of the metadata still has its value there.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info)]
    [InlineData(true, DiagnosticSeverity.Warning)]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRowsWithIndexAndNInMetadata_AreStillReportedAndShowNothing(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        var theme = Make(emptyRows: "\"{group:99pt:right}{index}{n}{empty}\", \"{index|x}{n|y}\", \"{title}\"");
        var metadata = Metadata(
            ("index", new MetaScalar("LEAKED-INDEX")),
            ("n", new MetaScalar("LEAKED-N")),
            ("title", new MetaScalar("Plan")));

        // Act
        var set = Lay(theme, metadata, out var layouter, strict);

        // Assert
        var missing = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Equal(["index", "n"], missing.Select(d => d.Message.Split('\'')[1].Trim('{', '}')));
        Assert.All(missing, d => Assert.Equal(severity, d.Severity));
        Assert.Contains("reserved", missing[0].Message, StringComparison.Ordinal);
        var texts = ApproverRows(set).SelectMany(Texts).Select(text => text.Line.Text).ToList();
        Assert.Equal(["Approver:", "N/A: reason", "xy", "Plan"], texts);

        // Assert: no value of the metadata under a reserved name is seen anywhere
        Assert.DoesNotContain(set.Rows.SelectMany(Texts), text => text.Line.Text.Contains("LEAKED", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the reserved names change nothing for a signer: the built-in fields <c>{index}</c> and <c>{n}</c> in the
    ///     rows of a signer still show the values of the signer while the metadata has keys of the same names, and nothing
    ///     is reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_IndexAndNInSignerRowsWithMetadataKeys_ShowTheSignerValues()
    {
        // Arrange
        var theme = Make(rows: "\"{index}/{n}\"");

        // Act
        var set = Lay(theme, Metadata(("index", new MetaScalar("LEAKED-INDEX")), ("n", new MetaScalar("LEAKED-N"))), out var layouter);

        // Assert
        Assert.Equal("1/1", Texts(set.Rows[0])[0].Line.Text);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a signature or date line in the empty rows is reported as PM0032 once for each kind (a warning, an
    ///     error under strict) and left out.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Warning)]
    [InlineData(true, DiagnosticSeverity.Error)]
    public void BlockLayouter_BuildSignatoryLayout_LineInEmptyRows_IsReportedAndLeftOut(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        var theme = Make(emptyRows: "\"{group:99pt:right}{signature-line:100pt}{empty}\", \"{signature-line}{date-line:2cm}\"");

        // Act
        var set = Lay(theme, Metadata(), out var layouter, strict);

        // Assert
        var problems = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.SignatoryProblem).ToList();
        Assert.Equal(2, problems.Count);
        Assert.Contains("signature-line", problems[0].Message, StringComparison.Ordinal);
        Assert.Contains("date-line", problems[1].Message, StringComparison.Ordinal);
        Assert.All(problems, d => Assert.Equal(severity, d.Severity));
        Assert.Empty(ApproverRows(set).SelectMany(row => row.Items.OfType<RowBox>()));
    }

    /// <summary>
    ///     Proves that a width that is not a width in the empty rows is reported as PM0016 and the field is written without
    ///     the width.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_BadWidthInEmptyRows_IsReported()
    {
        // Arrange
        var theme = Make(emptyRows: "\"{group:99xx:right}{empty}\"");

        // Act
        var set = Lay(theme, Metadata(), out var layouter);

        // Assert
        var problem = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
        Assert.Contains("99xx", problem.Message, StringComparison.Ordinal);
        Assert.Equal(["Approver:N/A: reason"], Texts(Assert.Single(ApproverRows(set))).Select(text => text.Line.Text));
    }

    /// <summary>
    ///     Proves that a group with <c>show-empty: false</c> is still left out when the theme has empty rows.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRowsAndShowEmptyFalse_LeavesTheGroupOut()
    {
        // Arrange
        var theme = Make(approver: ", show-empty: false");

        // Act
        var set = Lay(theme, Metadata());

        // Assert
        Assert.Single(set.Spans);
        Assert.Single(set.Rows);
    }

    /// <summary>
    ///     Proves that the space above an empty group with a hidden heading is the space above the first signer of such a
    ///     group (the larger of the space after the group before and the signer gap), and the space after it that of a signer.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRows_SpaceAboveIsThatOfASigner()
    {
        // Arrange
        var theme = Make(extra: "  signer-gap: 22\n");
        var signed = Metadata(("b", new MetaList([Person(("name", "B. Boss"))])));

        // Act
        var empty = Lay(theme, Metadata());
        var withSigner = Lay(theme, signed);

        // Assert
        Assert.Equal(22, ApproverRows(empty)[0].GapBefore, 6);
        Assert.Equal(ApproverRows(withSigner)[0].GapBefore, ApproverRows(empty)[0].GapBefore, 6);
    }

    /// <summary>
    ///     Proves that a shown heading stays with the empty rows (a chain of keep-with-next rows), and that the rows are
    ///     laid out in the row style, so that they line up with the signers.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRowsWithHeading_HeadingStaysWithTheRows()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  layout: stacked\n  rows: [" + SignerRow + "]\n  empty-rows: [" + EmptyRow + "]\n  groups: [{id: b, key: b, heading: \"Approver:\", empty: \"None\"}]\n",
            out var diagnostics);
        Assert.Empty(diagnostics);

        // Act
        var set = Lay(theme, MetaMap.Empty);

        // Assert
        Assert.Equal(2, set.Rows.Count);
        Assert.True(set.Rows[0].KeepWithNext);
        Assert.False(set.Rows[1].KeepWithNext);
        Assert.Equal(["None"], Texts(set.Rows[1]).Skip(1).Select(text => text.Line.Text));
    }

    /// <summary>
    ///     Proves that an empty group whose rows are taller than a page is reported as a text overflow, as a signer is.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_OversizedEmptyRows_AreReported()
    {
        // Act
        _ = Lay(Make(), Metadata(), out var layouter, pageHeight: 3);

        // Assert
        Assert.Contains(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
    }

    /// <summary>
    ///     Proves that a template whose fields all have no value leaves the row out, and that a group with no row at all
    ///     has nothing that continues on a following page (<see cref="BlockLayouter.RestAfter"/>).
    /// </summary>
    [Fact]
    public void BlockLayouter_RestAfter_EmptyGroupWithoutRows_HasNothingToContinue()
    {
        // Arrange
        var theme = Make(emptyRows: "\"{empty}\"", empty: string.Empty);
        var metadata = Metadata();
        var style = theme.Signatories;
        var request = new SignatoryRequest(SignatoryModel.Resolve(style, metadata, []), style.Columns, Width, false, false, new FieldContext(metadata, null, false));
        var layout = new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryLayout(request, 0);

        // Assert
        Assert.Empty(ApproverRows(layout));
        Assert.Null(BlockLayouter.RestAfter(request, layout, layout.Rows.Count));
    }

    /// <summary>
    ///     Proves that the same holds without <c>empty-rows</c> (the empty text is one paragraph): blank text with no heading
    ///     is no row, so there is nothing to continue and no page that holds only the title (the 0.1.8 layout continued
    ///     such a group).
    /// </summary>
    [Fact]
    public void BlockLayouter_RestAfter_EmptyGroupWithoutRowsAndWithoutEmptyRows_HasNothingToContinue()
    {
        // Arrange
        var theme = Make(emptyRows: null, empty: string.Empty);
        var metadata = Metadata();
        var style = theme.Signatories;
        var request = new SignatoryRequest(SignatoryModel.Resolve(style, metadata, []), style.Columns, Width, false, false, new FieldContext(metadata, null, false));
        var layout = new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryLayout(request, 0);

        // Assert
        Assert.Empty(ApproverRows(layout));
        Assert.Null(BlockLayouter.RestAfter(request, layout, layout.Rows.Count));
    }

    /// <summary>
    ///     Proves that a group without a row that stands between groups with rows stays in the rest, as it stood in the
    ///     layout, so that the space after it is the same on the page that continues the layer.
    /// </summary>
    [Fact]
    public void BlockLayouter_RestAfter_EmptyGroupWithoutRowsBetweenGroupsWithRows_StaysInTheRest()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  layout: stacked\n  group-headings: false\n  rows: [\"{name}\"]\n"
            + "  groups: [{id: a, key: a, heading: A}, {id: b, key: b, heading: B, empty: \"\"}, {id: c, key: c, heading: C}]\n",
            out _);
        var metadata = new MetaMap(
        [
            new KeyValuePair<string, MetaValue>("a", new MetaList([Person(("name", "A1")), Person(("name", "A2"))])),
            new KeyValuePair<string, MetaValue>("c", new MetaList([Person(("name", "C1"))]))
        ]);
        var style = theme.Signatories;
        var request = new SignatoryRequest(SignatoryModel.Resolve(style, metadata, []), style.Columns, Width, false, false, new FieldContext(metadata, null, false));
        var layout = new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryLayout(request, 0);

        // Act: only the first signer is shown
        var rest = BlockLayouter.RestAfter(request, layout, layout.Spans[0].SignerRows[1]);

        // Assert
        Assert.NotNull(rest);
        Assert.Equal(["a", "b", "c"], rest.Groups.Select(group => group.Definition.Id));
    }

    /// <summary>
    ///     Proves that the layout is deterministic.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_EmptyRows_IsDeterministic()
    {
        // Act
        var first = Lay(Make(), Metadata());
        var second = Lay(Make(), Metadata());

        // Assert
        Assert.Equal(
            first.Rows.Select(row => (row.GapBefore, row.Height, Texts: Texts(row).Select(text => (text.X, text.Line.Text)).ToList())),
            second.Rows.Select(row => (row.GapBefore, row.Height, Texts: Texts(row).Select(text => (text.X, text.Line.Text)).ToList())));
    }
}
