using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the signatory blocks that <see cref="BlockLayouter"/> lays out: the group heading, the column header,
///     one row per signer with the lines to sign and date on, the empty state, the e-signature anchors, the optional
///     signature fields, the repeated heading, and the reports for a style that is not defined and for columns that are
///     too narrow.
/// </summary>
public class BlockLayouterSignatoryTests
{
    private const double Width = 468;

    private static MetaMap People(string key, params string[] names) =>
        new([new KeyValuePair<string, MetaValue>(key, new MetaList(names.Select(name => (MetaValue)new MetaScalar(name))))]);

    private static SignatoryRequest Request(
        Theme theme,
        MetaMap metadata,
        bool anchors = true,
        bool explicitGroups = false,
        bool signatureFields = false,
        double width = Width,
        string? title = null)
    {
        var style = theme.Signatories;
        var groups = SignatoryModel.Resolve(style, metadata, []);
        return new SignatoryRequest(groups, style.Columns, width, anchors, explicitGroups, new FieldContext(metadata), title)
        {
            SignatureFields = signatureFields
        };
    }

    private static List<string> TextOf(IEnumerable<FlowRow> rows) =>
        rows.SelectMany(row => row.Items).OfType<RowText>().Where(text => !text.Decoration).Select(text => text.Line.Text).ToList();

    private static List<RowText> AnchorsOf(IEnumerable<FlowRow> rows) =>
        rows.SelectMany(row => row.Items).OfType<RowText>().Where(text => text.Decoration).ToList();

    /// <summary>
    ///     Proves that a group is laid out as its heading, the column header, and one row per signer, and that each signer
    ///     row has a line to sign on and a line to date on.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Group_HeadingHeaderAndOneRowPerSigner()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var request = Request(theme, People("approver", "Ann Author", "Bob Boss"));

        // Act
        var rows = layouter.BuildSignatoryRows(request, 0);

        // Assert: heading and header first (the author group is shown empty before them), then the two signer rows
        var approvers = rows.SkipWhile(row => !TextOf([row]).Contains("Approvers")).ToList();
        Assert.Equal(["Approvers"], TextOf(approvers.Take(1)));
        Assert.True(approvers[1].IsTableHeader);
        Assert.Equal(["Name", "Role", "Company", "Signature", "Date"], TextOf(approvers.Skip(1).Take(1)));
        var signerRows = approvers.Skip(2).ToList();
        Assert.Equal(2, signerRows.Count);
        Assert.Equal(["Ann Author", "Bob Boss"], signerRows.SelectMany(row => TextOf([row])));
        Assert.All(signerRows, row => Assert.Equal(2, row.Items.OfType<RowBox>().Count(box => box.Height < 1 && box.Width is > 20 and < 200)));
        Assert.All(rows.SelectMany(row => row.Items).OfType<RowBox>(), box => Assert.InRange(box.X + box.Width, 0, Width + 0.01));
    }

    /// <summary>
    ///     Proves that the signatory tables follow the sides of the table padding and the frame color of the table style
    ///     (they share it), and that restating the default padding on four sides changes nothing.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_PaddingPerSideAndFrameColor_FollowTheTableStyle()
    {
        // Arrange
        var baseTheme = DefaultTheme();
        var restated = baseTheme with { Table = baseTheme.EffectiveTable with { CellPadding = new Insets(3, 5, 3, 5) } };
        var own = baseTheme with { Table = baseTheme.EffectiveTable with { CellPadding = new Insets(1, 2, 9, 12), OuterBorderColor = new Rgb(0xFF, 0, 0) } };

        static List<FlowRow> Rows(Theme theme) =>
            [.. new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryRows(Request(theme, People("approver", "Ann Author")), 0)];

        // Act
        var plain = Rows(baseTheme);
        var same = Rows(restated);
        var shifted = Rows(own);

        // Assert: the same sides give the same rows (height, text positions)
        Assert.Equal(plain.Select(row => row.Height), same.Select(row => row.Height));
        Assert.Equal(
            plain.SelectMany(row => row.Items).OfType<RowText>().Select(text => (text.X, text.Top)),
            same.SelectMany(row => row.Items).OfType<RowText>().Select(text => (text.X, text.Top)));

        // Assert: other sides move the text and change the height of the header row (padding top 1 and bottom 9 against 3 and 3)
        var header = plain.First(row => row.Items.OfType<RowText>().Any(text => text.Line.Text == "Name"));
        var shiftedHeader = shifted.First(row => row.Items.OfType<RowText>().Any(text => text.Line.Text == "Name"));
        Assert.Equal(header.Height + 4, shiftedHeader.Height, 3);
        Assert.Equal(1, shiftedHeader.Items.OfType<RowText>().First().Top, 3);
        Assert.Equal(12, shiftedHeader.Items.OfType<RowText>().First().X, 3);

        // Assert: the frame has the color of its own
        Assert.Contains(shifted.SelectMany(row => row.Items).OfType<RowBox>(), box => box.Color == new Rgb(0xFF, 0, 0));
        Assert.DoesNotContain(plain.SelectMany(row => row.Items).OfType<RowBox>(), box => box.Color == new Rgb(0xFF, 0, 0));
    }

    /// <summary>
    ///     Proves that the column headers of the signatory table follow the text transform of the table style before they
    ///     are measured and wrapped (so the columns fit the capitals that are drawn), while the data of the signers and the
    ///     group heading (a body style) are not changed by it, and that a lower-case transform gives lower-case headers.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_ColumnHeaders_FollowTheTableTextTransform()
    {
        // Arrange
        var baseTheme = DefaultTheme();
        Theme WithTransform(TextTransform transform) =>
            baseTheme with { Table = baseTheme.EffectiveTable with { Text = baseTheme.EffectiveTable.Text with { Transform = transform } } };

        static List<FlowRow> Rows(Theme theme, double width = Width) =>
            [.. new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryRows(Request(theme, People("approver", "Ann Author"), width: width), 0)];

        // Act
        var plain = Rows(baseTheme);
        var upper = Rows(WithTransform(TextTransform.Uppercase));
        var lower = Rows(WithTransform(TextTransform.Lowercase));
        var narrowUpper = Rows(WithTransform(TextTransform.Uppercase), 230);

        // Assert: the header cells change, the signer's name and the group heading do not
        static List<RowText> Header(List<FlowRow> rows) => [.. rows.First(row => row.IsTableHeader && row.Items.OfType<RowText>().Count() >= 5).Items.OfType<RowText>()];
        Assert.Equal(["NAME", "ROLE", "COMPANY", "SIGNATURE", "DATE"], Header(upper).Select(text => text.Line.Text));
        Assert.Equal(["name", "role", "company", "signature", "date"], Header(lower).Select(text => text.Line.Text));
        Assert.Contains("Ann Author", TextOf(upper));
        Assert.Contains("Approvers", TextOf(upper));

        // Assert: the text that is placed is as wide as the capitals that are drawn, so the measure saw the capitals
        Assert.All(Header(upper).Zip(Header(plain)), pair => Assert.True(pair.First.Line.Width > pair.Second.Line.Width, pair.First.Line.Text));

        // Assert: in a narrow table the capitals still stay inside the width of the table
        Assert.All(narrowUpper.SelectMany(row => row.Items).OfType<RowText>(), text => Assert.InRange(text.X + text.Line.Width, 0, 230.01));
    }

    /// <summary>
    ///     Proves that a group without signers prints its empty text when the group is shown when empty, stays out otherwise,
    ///     and prints when the surface names its groups.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_EmptyGroups_PrintedOnlyWhenShownOrNamed()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var shown = TextOf(layouter.BuildSignatoryRows(Request(theme, MetaMap.Empty), 0));
        var named = TextOf(layouter.BuildSignatoryRows(Request(theme, MetaMap.Empty, explicitGroups: true), 0));

        // Assert: reviewers are not shown when empty unless the surface names its groups
        Assert.Equal(["Authors", "N/A", "Approvers", "N/A"], shown);
        Assert.Equal(["Authors", "N/A", "Reviewers", "N/A", "Approvers", "N/A"], named);
    }

    /// <summary>
    ///     Proves that the anchors are invisible decoration on the signature line and the date line of each signer, numbered
    ///     over the document, and that they are left out when the surface does not write them.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Anchors_OnBothLinesOfEverySignerInOrder()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var metadata = People("approver", "Ann Author", "Bob Boss");

        // Act
        var with = layouter.BuildSignatoryRows(Request(theme, metadata), 0);
        var without = layouter.BuildSignatoryRows(Request(theme, metadata, anchors: false), 0);

        // Assert
        Assert.Equal([@"\s1\", @"\d1\", @"\s2\", @"\d2\"], AnchorsOf(with).Select(anchor => anchor.Line.Text));
        Assert.Empty(AnchorsOf(without));
    }

    /// <summary>
    ///     Proves that an empty signature field is placed on the signature line of each signer, named from the pattern, only
    ///     when the surface asks for fields.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_SignatureFields_OnePerSignerOnlyWhenAsked()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var metadata = People("approver", "Ann Author", "Bob Boss");

        // Act
        var with = layouter.BuildSignatoryRows(Request(theme, metadata, signatureFields: true), 0);
        var without = layouter.BuildSignatoryRows(Request(theme, metadata), 0);

        // Assert
        Assert.Equal(["Signature1", "Signature2"], with.SelectMany(row => row.Items).OfType<RowSignatureField>().Select(field => field.Name));
        Assert.Empty(without.SelectMany(row => row.Items).OfType<RowSignatureField>());
    }

    /// <summary>
    ///     Proves that the rows of a group share one table flow that carries artifact copies of the heading, marked as
    ///     continued, and the column header for a page that continues the group, that no marker is added when the theme's
    ///     marker is empty, and that none are made when the theme turns repeating off.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Group_FlowCarriesArtifactCopiesOfHeadings()
    {
        // Arrange
        var theme = DefaultTheme();
        var metadata = People("approver", "Ann Author");
        var off = theme with { Signatories = theme.Signatories with { RepeatHeadings = false } };

        // Act
        var rows = new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryRows(Request(theme, metadata), 0);
        var plain = new BlockLayouter(off, FontLibrary.Default).BuildSignatoryRows(Request(off, metadata), 0);

        // Assert
        var flow = rows[^1].Table!;
        Assert.Same(flow, rows[^2].Table);
        Assert.Same(flow, rows[^3].Table);
        Assert.Equal(["Approvers (continued)", "Name"], TextOf(flow.RepeatHeader).Take(2));
        Assert.All(flow.RepeatHeader, row => Assert.True(row.Artifact));
        Assert.Empty(plain[^1].Table!.RepeatHeader);

        // Assert: an empty marker repeats the heading as it is written
        var bare = theme with { Signatories = theme.Signatories with { ContinuedMarker = string.Empty } };
        var unmarked = new BlockLayouter(bare, FontLibrary.Default).BuildSignatoryRows(Request(bare, metadata), 0);
        Assert.Equal(["Approvers", "Name"], TextOf(unmarked[^1].Table!.RepeatHeader).Take(2));
    }

    /// <summary>
    ///     Proves that the title, the heading of a group, and the empty text of a group take character styles from
    ///     <c>[text]{.class}</c> (the fields of the empty text are filled in per piece), that a text without a span is laid out
    ///     as one run as before, and that a class that is not defined is reported once and drawn plain.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Spans_StyleTitleHeadingAndEmptyText()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            """
            styles:
              spans:
                label: {bold: true}
                ph: {color: "#1F5FBF", italic: true}
                caps: {text-transform: uppercase}
            signatories:
              groups:
                - {id: approver, heading: "[Approvers]{.label}", empty: "[N/A]{.ph} for {docnumber|none}"}
                - {id: reviewer, heading: "Reviewers", empty: "plain [x]"}
            """,
            out var diagnostics);
        var metadata = new MetaMap([new KeyValuePair<string, MetaValue>("docnumber", new MetaScalar("HL-1"))]);
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, metadata, explicitGroups: true, title: "Sign-off [now]{.caps}"), 0);
        var texts = rows.SelectMany(row => row.Items).OfType<RowText>().Where(text => !text.Decoration).ToList();

        // Assert: the title has its capitals, the heading its weight, and the empty text its color and a field of the metadata
        Assert.Empty(diagnostics);
        Assert.Equal(["Sign-off NOW", "Approvers", "N/A for HL-1", "Reviewers", "plain [x]"], texts.Select(text => text.Line.Text));
        Assert.Equal(["Sign-off ", "NOW"], texts[0].Line.Segments.Select(segment => segment.Text));
        Assert.True(texts[1].Line.Segments[0].Style.Face.Bold);
        Assert.Equal(["N/A", " for HL-1"], texts[2].Line.Segments.Select(segment => segment.Text));
        Assert.Equal((true, Rgb.FromHex("#1F5FBF")), (texts[2].Line.Segments[0].Style.Face.Italic, texts[2].Line.Segments[0].Style.Color));
        Assert.False(texts[2].Line.Segments[1].Style.Face.Italic);

        // Assert: text without a span is one run, and the width of every line is the width of its runs
        Assert.Single(texts[3].Line.Segments);
        Assert.Single(texts[4].Line.Segments);
        Assert.All(texts, text => Assert.Equal(text.Line.Segments.Sum(segment => segment.Style.Measure(segment.Text)), text.Line.Width, 6));
        Assert.Empty(layouter.Diagnostics);

        // Act: the same request when the theme has lost its classes
        var lost = new BlockLayouter(theme with { Spans = new Dictionary<string, SpanStyle>() }, FontLibrary.Default);
        var plainRows = lost.BuildSignatoryRows(Request(theme, metadata, explicitGroups: true, title: "Sign-off [now]{.caps}"), 0);

        // Assert: each class is reported once, and the text is plain
        var reports = lost.Diagnostics.Where(d => d.Code == DiagnosticCodes.SpanClassUnknown).ToList();
        Assert.Equal(3, reports.Count);
        Assert.Contains("Sign-off now", TextOf(plainRows));
        Assert.All(plainRows.SelectMany(row => row.Items).OfType<RowText>().Where(text => text.Line.Text.StartsWith("N/A", StringComparison.Ordinal)), text => Assert.Single(text.Line.Segments));
    }

    /// <summary>
    ///     Proves that a title is printed above the groups when the surface gives one.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Title_PrintedAboveTheGroups()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, MetaMap.Empty, title: "Approvals"), 0);

        // Assert
        Assert.Equal("Approvals", TextOf(rows)[0]);
    }

    /// <summary>
    ///     Proves that a request with a repeated title makes artifact rows of it beside the rows (never in them, so the tagged
    ///     title stays the one of the request), in the style of the title with the space that the style leaves below it,
    ///     that a request without one (or with an empty text) makes none, that the title of the rows is unchanged, and that the
    ///     height of the repeated title is taken off the page height that the oversized blocks are measured against.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_RepeatTitle_IsArtifactRowsBesideTheRowsAndTakesItsRoom()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var metadata = People("approver", "Ann Writer");

        // Act
        var plain = layouter.BuildSignatoryLayout(Request(theme, metadata, title: "Approvals"), 0);
        var repeated = layouter.BuildSignatoryLayout(Request(theme, metadata, title: "Approvals (continued)") with { RepeatTitle = "Approvals (continued)" }, 0);
        var empty = layouter.BuildSignatoryLayout(Request(theme, metadata, title: "Approvals") with { RepeatTitle = string.Empty }, 0);

        // Assert: the rows are those of a request without it, and the repeat is a decoration row of the same text and style
        Assert.Empty(plain.RepeatTitle);
        Assert.Empty(empty.RepeatTitle);
        Assert.Equal(TextOf(plain.Rows).Skip(1), TextOf(repeated.Rows).Skip(1));
        var row = Assert.Single(repeated.RepeatTitle);
        Assert.Equal(["Approvals (continued)"], TextOf(repeated.RepeatTitle));
        Assert.True(row.Artifact);
        Assert.Null(row.Table);
        Assert.True(row.KeepWithNext);
        Assert.Equal(0, row.GapBefore);
        Assert.Equal(theme.GetHeading(3).SpaceAfter, repeated.RepeatTitleGap);
        Assert.Equal(TextOf(repeated.Rows)[0], Assert.Single(TextOf(repeated.RepeatTitle)));
        Assert.DoesNotContain(repeated.Rows, r => ReferenceEquals(r, row));

        // Assert: a block that fits a page alone no longer fits once the repeated title takes its room
        var chains = new List<double>();
        var start = 0;
        while (start < plain.Rows.Count)
        {
            var end = start;
            var height = plain.Rows[start].Height;
            while (plain.Rows[end].KeepWithNext && end + 1 < plain.Rows.Count)
            {
                end++;
                height += plain.Rows[end].GapBefore + plain.Rows[end].Height;
            }

            chains.Add(height);
            start = end + 1;
        }

        var tallest = chains.Max();
        var fits = new BlockLayouter(theme, FontLibrary.Default);
        _ = fits.BuildSignatoryLayout(Request(theme, metadata) with { PageHeight = tallest + 0.5 }, 0);
        Assert.DoesNotContain(fits.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        var tight = new BlockLayouter(theme, FontLibrary.Default);
        _ = tight.BuildSignatoryLayout(Request(theme, metadata) with { RepeatTitle = "Approvals (continued)", PageHeight = tallest + 0.5 }, 0);
        Assert.Contains(tight.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
    }

    /// <summary>
    ///     Proves that a style name that the theme does not define falls back to the body style and is reported once, however
    ///     many groups use it.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_UndefinedStyle_ReportedOnceAndBodyUsed()
    {
        // Arrange
        var theme = DefaultTheme();
        var broken = theme with { Signatories = theme.Signatories with { GroupHeadingStyle = "undefined-style" } };
        var layouter = new BlockLayouter(broken, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(broken, MetaMap.Empty), 0);

        // Assert
        var warning = Assert.Single(layouter.Diagnostics);
        Assert.Equal(DiagnosticCodes.SignatoryProblem, warning.Code);
        Assert.Contains("undefined-style", warning.Message, StringComparison.Ordinal);
        var heading = rows.SelectMany(row => row.Items).OfType<RowText>().First(text => text.Line.Text == "Authors");
        Assert.Equal(broken.Body.Text.Size, heading.Line.Segments[0].Style.Size);
    }

    /// <summary>
    ///     Proves that columns that cannot hold their longest words are reported as too narrow.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_VeryNarrowWidth_ReportsTableTooNarrow()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        _ = layouter.BuildSignatoryRows(Request(theme, People("approver", "Ann Author"), width: 60), 0);

        // Assert
        Assert.Contains(layouter.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.TableTooNarrow);
    }

    /// <summary>
    ///     Proves that appending the blocks of a part keeps the rows laid out before them (its heading) and returns all of them.
    /// </summary>
    [Fact]
    public void BlockLayouter_AppendSignatories_AfterHeading_ReturnsHeadingAndBlocks()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var heading = layouter.Layout(Doc(Head(1, "Signatures"))).Count;

        // Act
        var all = layouter.AppendSignatories(Request(theme, People("approver", "Ann Author")));

        // Assert
        Assert.True(all.Count > heading);
        Assert.Equal("Signatures", TextOf(all)[0]);
        Assert.Contains("Ann Author", TextOf(all));
    }

    /// <summary>
    ///     Proves that a null request is rejected.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_NullRequest_ThrowsArgumentNullException()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => layouter.BuildSignatoryRows(null!, 0));
        Assert.Throws<ArgumentNullException>(() => layouter.AppendSignatories(null!));
    }

    private const string StackedGroup = "signatories:\n  layout: stacked\n  groups: [{id: g, key: g, heading: Signers}]\n";

    private static Theme StackedTheme(string extra = "")
    {
        var theme = TableTestSupport.BindTheme(StackedGroup + extra, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static MetaMap Signers(params string[][] people) =>
        new([
            new KeyValuePair<string, MetaValue>(
                "g",
                new MetaList(people.Select(person => (MetaValue)new MetaMap(person.Select(pair =>
                {
                    var at = pair.IndexOf('=', StringComparison.Ordinal);
                    return new KeyValuePair<string, MetaValue>(pair[..at], new MetaScalar(pair[(at + 1)..]));
                })))))
        ]);

    private static List<FlowRow> StackedRows(Theme theme, MetaMap metadata, bool anchors = true, bool signatureFields = false, double width = Width)
    {
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        return [.. layouter.BuildSignatoryRows(Request(theme, metadata, anchors, false, signatureFields, width), 0)];
    }

    /// <summary>
    ///     Proves that the stacked layout writes one block for each signer from the row templates: a row with the signature and
    ///     date lines (two drawn rules of the default length, with the anchors of the signer on them), then the name and the
    ///     role, that a row whose fields have no value is left out, that every row of a signer shares one division of the
    ///     structure with a paragraph of its own, that the rows of a signer are kept together, and that the space above a
    ///     signer is the signer gap (the space of the heading for the first).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_RowsLinesAnchorsAndKeepTogether()
    {
        // Arrange
        var theme = StackedTheme();
        var metadata = Signers(["name=Ann Author", "role=Writer"], ["name=Bob Boss"]);

        // Act
        var rows = StackedRows(theme, metadata);

        // Assert: the heading, then three rows for the first signer (company is empty and left out), then two for the second
        Assert.Equal(["Signers", "Ann Author", "Writer", "Bob Boss"], TextOf(rows));
        Assert.Equal(1 + 3 + 2, rows.Count);
        // The rows of the group share one flow, which repeats the heading (marked as continued) on a page that continues the group
        var flow = rows[0].Table!;
        Assert.All(rows, row => Assert.Same(flow, row.Table));
        Assert.Equal(["Signers (continued)"], TextOf(flow.RepeatHeader));
        Assert.All(flow.RepeatHeader, row => Assert.True(row.Artifact));
        var first = rows.Skip(1).Take(3).ToList();
        var second = rows.Skip(4).ToList();

        // Assert: the lines of the first row are two rules of 160 points, under the baseline of the row, with the anchors
        var rules = first[0].Items.OfType<RowBox>().ToList();
        Assert.Equal(2, rules.Count);
        Assert.All(rules, rule => Assert.Equal((160d, 0.75), (rule.Width, rule.Height)));
        Assert.True(rules[1].X > rules[0].X + 160, "a space between the lines");
        Assert.Equal([@"\s1\", @"\d1\"], AnchorsOf(first).Select(anchor => anchor.Line.Text));
        Assert.Equal([rules[0].X, rules[1].X], AnchorsOf(first).Select(anchor => anchor.X));
        Assert.Equal([@"\s2\", @"\d2\"], AnchorsOf(second).Select(anchor => anchor.Line.Text));
        Assert.Empty(first[0].Items.OfType<RowSignatureField>());

        // Assert: the structure is a division for each signer with a paragraph for each row of text
        var nodes = rows.Skip(1).SelectMany(row => row.Items).OfType<RowText>().Where(text => !text.Decoration).Select(text => text.Node).ToList();
        Assert.All(nodes, node => Assert.Equal(StructureKind.Paragraph, node.Kind));
        Assert.Equal(StructureKind.Division, nodes[0].Parent!.Kind);
        Assert.Same(nodes[0].Parent, nodes[1].Parent);
        Assert.NotSame(nodes[0].Parent, nodes[2].Parent);
        Assert.NotSame(nodes[0], nodes[1]);

        // Assert: the rows of one signer stay on a page, and the space above each signer
        Assert.Equal([true, true, false], first.Select(row => row.KeepWithNext));
        Assert.Equal([true, false], second.Select(row => row.KeepWithNext));
        Assert.Equal(theme.GetHeading(3).SpaceAfter, first[0].GapBefore);
        Assert.Equal(theme.Signatories.SignerGap, second[0].GapBefore);
        Assert.All(first.Skip(1).Concat(second.Skip(1)), row => Assert.Equal(0, row.GapBefore));
        Assert.All(rows.SelectMany(row => row.Items).OfType<RowBox>(), box => Assert.InRange(box.X + box.Width, 0, Width + 0.01));
    }

    /// <summary>
    ///     Proves that a drawn rule lies just below the baseline of its row (by the drop) with the thickness and color of the
    ///     line, that the underscore style draws the stated number of underscore characters in the font of the row as
    ///     decoration (an artifact) instead, and that a length in characters is that many underscores wide in both styles.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_RuleVsUnderscore_Artifact()
    {
        // Arrange
        const string rowsYaml = "  rows: [\"Sign {signature-line:20ch} on {date-line:50pt}\"]\n";
        var rule = StackedTheme(rowsYaml + "  line: {color: \"#112233\", width: 1.5, drop: 2}\n");
        var underscore = StackedTheme(rowsYaml + "  line: {style: underscore, color: \"#112233\"}\n");
        var metadata = Signers(["name=Ann Author"]);

        // Act
        var ruleRow = StackedRows(rule, metadata, anchors: false)[1];
        var underscoreRow = StackedRows(underscore, metadata, anchors: false)[1];

        // Assert: the rule is a box of the line's thickness and color, 20 underscore widths and 50 points wide
        var texts = ruleRow.Items.OfType<RowText>().ToList();
        Assert.Equal(["Sign", "on"], texts.Select(text => text.Line.Text));
        var style = texts[0].Line.Segments[0].Style;
        var boxes = ruleRow.Items.OfType<RowBox>().ToList();
        Assert.Equal(20 * style.Measure("_"), boxes[0].Width, 6);
        Assert.Equal(50, boxes[1].Width, 6);
        Assert.All(boxes, box => Assert.Equal((1.5, Rgb.FromHex("#112233")), (box.Height, box.Color)));
        Assert.All(boxes, box => Assert.Equal(texts[0].Baseline + 2, box.Top, 6));
        Assert.True(ruleRow.Height >= boxes[0].Top + 1.5);

        // Assert: the line starts after the text and its space
        Assert.True(boxes[0].X > texts[0].X + texts[0].Line.Width);

        // Assert: the underscores are decoration in the line's color, 20 of them, and 50 points rounded to whole characters
        Assert.Empty(underscoreRow.Items.OfType<RowBox>());
        var marks = underscoreRow.Items.OfType<RowText>().Where(text => text.Decoration).ToList();
        Assert.Equal(2, marks.Count);
        Assert.Equal(new string('_', 20), marks[0].Line.Text);
        Assert.Equal(Math.Round(50 / style.Measure("_")), marks[1].Line.Text.Length);
        Assert.All(marks, mark => Assert.Equal(Rgb.FromHex("#112233"), mark.Line.Segments[0].Style.Color));
        Assert.All(marks, mark => Assert.Equal(mark.Line.Segments[0].Style.Measure(mark.Line.Text), mark.Line.Width, 6));
        Assert.Equal(["Sign", "on"], underscoreRow.Items.OfType<RowText>().Where(text => !text.Decoration).Select(text => text.Line.Text));
    }

    /// <summary>
    ///     Proves that a letter spacing that makes an underscore as wide as nothing, or narrower, cannot turn a line into a
    ///     negative width or an endless string: a line in points has one underscore (a line in characters keeps its count),
    ///     the width of a line and of its underscores is never negative, a line that has no width is not drawn, and a rule in
    ///     points keeps its length.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_LettersSpacedBeyondTheUnderscore_KeepNonNegativeLines()
    {
        // Arrange, Act, Assert: both line styles, one after the other
        AssertLinesStayNonNegativeUnderSpacing("rule");
        AssertLinesStayNonNegativeUnderSpacing("underscore");
    }

    /// <summary>
    ///     Checks that a spacing that cancels or exceeds the underscore keeps the lines of one style finite and not negative.
    /// </summary>
    /// <param name="style">The line style.</param>
    private static void AssertLinesStayNonNegativeUnderSpacing(string style)
    {
        // Arrange: a spacing that cancels the underscore exactly, and one that is wider than it
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        const string rowsYaml = "  rows: [\"Sign {signature-line:1ch}\"]\n  row-style: tight\n";
        var plain = StackedTheme(rowsYaml + "styles:\n  tight: {size: 8}\n");
        var plainRow = StackedRows(plain, Signers(["name=Ann Author"]), anchors: false)[1];
        var unit = plainRow.Items.OfType<RowBox>().Single().Width;
        var metadata = Signers(["name=Ann Author"]);

        foreach (var spacing in new[] { unit.ToString("R", invariant), "5" })
        {
            var template = $"  rows: [\"Sign {{signature-line:100pt}} {{date-line:3ch}}\"]\n  row-style: tight\n  line: {{style: {style}}}\nstyles:\n  tight: {{size: 8, letter-spacing: -{spacing}pt}}\n";
            var theme = StackedTheme(template);

            // Act
            var row = StackedRows(theme, metadata, anchors: false)[1];

            // Assert: no line has a negative or endless width; a line that has no width is not drawn, and a rule in
            // points keeps its length
            var widths = style == "rule"
                ? row.Items.OfType<RowBox>().Select(box => box.Width).ToList()
                : [.. row.Items.OfType<RowText>().Where(text => text.Decoration).Select(text => text.Line.Width)];
            Assert.All(widths, width => Assert.True(width >= 0 && double.IsFinite(width), $"width {width}"));
            if (style == "rule")
            {
                Assert.Equal(100, Assert.Single(widths), 6);
            }
            else
            {
                Assert.All(row.Items.OfType<RowText>().Where(text => text.Decoration), mark => Assert.InRange(mark.Line.Text.Length, 1, 3));
            }
        }
    }

    /// <summary>
    ///     Proves when a row of the stacked layout is left out: a row with fields of which none has a value (an empty value, a
    ///     field that neither the signer nor the document has, or both) is left out even when it also has literal text, a row of
    ///     white space only is left out, and a row stays when it holds literal text only, a field with a value, two braces, or a
    ///     signature or date line (whatever its fields hold); no note is made about a missing field.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_RowEmptiness_LeavesOutOnlyRowsWithoutValueOrText()
    {
        // Arrange
        var theme = StackedTheme(
            "  rows:\n    - \"Fixed text\"\n    - \"Role: {role}\"\n    - \"{ghost}{role}\"\n    - \"{blank}\"\n    - \"{name}{role}\"\n"
            + "    - \"{signature-line:10ch}\"\n    - \"{role}{signature-line:10ch}\"\n    - \"{{x}}\"\n");
        var metadata = Signers(["name=Ann Author", "blank= "], ["name=Bob Boss", "role=Writer"]);
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, metadata), 0).ToList();

        // Assert: the signer without a role keeps its literal rows, the row with a value, and the rows with lines
        Assert.Equal(
            ["Signers", "Fixed text", "Ann Author", "{x}", "Fixed text", "Role: Writer", "Writer", "Bob BossWriter", "Writer", "{x}"],
            TextOf(rows));
        Assert.Equal([2, 2], new[] { rows.Skip(1).Take(5), rows.Skip(6) }.Select(block => block.Count(row => row.Items.OfType<RowBox>().Any())));
        Assert.Equal(1 + 5 + 7, rows.Count);

        // Assert: the only report is the one for the field that nothing defines (issue 60); the other rows say nothing
        var report = Assert.Single(layouter.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.MissingField), (report.Severity, report.Code));
        Assert.Contains("'{ghost}'", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves how a row template is expanded: the fields of the signer win over those of the document, a field that only
    ///     the document has is read from it, a row whose fields are all empty is left out without a note about the missing
    ///     fields, a row of literal text stays, two braces are one brace, and the character styles of a row are applied.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_RowTemplate_ExpandsFieldsAndDropsEmptyRows()
    {
        // Arrange
        var theme = StackedTheme(
            "  rows:\n    - \"Name: {name}\"\n    - \"Role: {role}\"\n    - \"{company}, {{x}}\"\n    - \"Fixed text\"\n    - \"[Doc]{.label} {docnumber|none}\"\n"
            + "styles:\n  spans:\n    label: {bold: true}\n");
        var people = Signers(["name=Ann Author", "company=Signer Co"], ["name=Bob Boss"]);
        var metadata = people.Merge(new MetaMap([new KeyValuePair<string, MetaValue>("company", new MetaScalar("Document Co")), new KeyValuePair<string, MetaValue>("docnumber", new MetaScalar("HL-1"))]));
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, metadata), 0);

        // Assert: no role row for anybody, and the signer's company before the document's
        Assert.Equal(["Signers", "Name: Ann Author", "Signer Co, {x}", "Fixed text", "Doc HL-1", "Name: Bob Boss", "Document Co, {x}", "Fixed text", "Doc HL-1"], TextOf(rows));
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Empty(layouter.Diagnostics);

        // Assert: the span makes its piece bold
        var doc = rows.SelectMany(row => row.Items).OfType<RowText>().First(text => text.Line.Text == "Doc HL-1");
        Assert.Equal(["Doc", " HL-1"], doc.Line.Segments.Select(segment => segment.Text));
        Assert.True(doc.Line.Segments[0].Style.Face.Bold);
        Assert.False(doc.Line.Segments[1].Style.Face.Bold);
    }

    /// <summary>
    ///     Proves how a cut between two rows is turned into the signers that remain: the signers from the first row on, with
    ///     their document numbers and the group marked as continued when some of its signers were shown, everything and no
    ///     marker when nothing was shown, nothing at all when every row was shown, and the rest laid out under a continued
    ///     heading with the column widths of the whole.
    /// </summary>
    [Fact]
    public void BlockLayouter_RestAfter_CutInsideAGroup_KeepsTheLaterSignersAndMarksTheGroupContinued()
    {
        // Arrange
        var theme = DefaultTheme();
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var request = Request(theme, People("approver", "Ann Author", "Bob Boss", "Cy Close"));
        var layout = layouter.BuildSignatoryLayout(request, 0);
        var span = layout.Spans.Single(s => s.Group.Definition.Id == "approvers");

        // Act
        var afterFirst = BlockLayouter.RestAfter(request, layout, span.SignerRows[1]);
        var nothingShown = BlockLayouter.RestAfter(request, layout, 0);
        var everythingShown = BlockLayouter.RestAfter(request, layout, layout.Rows.Count);

        // Assert: the later signers keep their numbers, and the group is continued
        var rest = Assert.IsType<SignatoryRequest>(afterFirst);
        var group = Assert.Single(rest.Groups);
        Assert.Equal(["Bob Boss", "Cy Close"], group.Signers.Select(signer => signer.Fields["name"]));
        Assert.Equal([2, 3], group.Signers.Select(signer => signer.Number));
        Assert.Equal(["approvers"], rest.ContinuedGroups!);
        Assert.Equal(request.Groups, rest.MeasureGroups);

        // Assert: nothing shown keeps everything and marks nothing; everything shown leaves nothing
        Assert.Equal(["authors", "approvers"], nothingShown!.Groups.Select(g => g.Definition.Id));
        Assert.Empty(nothingShown.ContinuedGroups!);
        Assert.Null(everythingShown);

        // Assert: the rest is laid out under the continued heading, with the signers that remain
        var rows = layouter.BuildSignatoryRows(rest, 0);
        Assert.Equal(["Approvers (continued)", "Name", "Role", "Company", "Signature", "Date", "Bob Boss", "Cy Close"], TextOf(rows));
    }

    /// <summary>
    ///     Proves that a block that is taller than a page is reported once with the name of its signer, as the text overflow
    ///     warning, and still laid out whole, while blocks that fit a page are not reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_PageHeightSmallerThanABlock_ReportsTheBlockAndKeepsItsRows()
    {
        // Arrange: a page of 40 points is shorter than the heading with the first block, and than the second block
        var theme = StackedTheme("  rows: [\"{name}\", \"{role}\", \"{signature-line:20ch}\"]\n");
        var metadata = Signers(["name=Ann Author", "role=Writer"], ["name=Bob Boss", "role=Editor"]);
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var request = Request(theme, metadata) with { PageHeight = 40 };
        var roomy = Request(theme, metadata) with { PageHeight = 600 };

        // Act
        var layout = layouter.BuildSignatoryLayout(request, 0);
        var diagnostics = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.TextOverflow).ToList();
        var fitting = new BlockLayouter(theme, FontLibrary.Default);
        fitting.BuildSignatoryLayout(roomy, 0);

        // Assert
        Assert.Equal(["Signers", "Ann Author", "Writer", "Bob Boss", "Editor"], TextOf(layout.Rows));
        Assert.Equal(DiagnosticSeverity.Warning, diagnostics[0].Severity);
        Assert.Contains("'Ann Author'", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Equal(2, diagnostics.Count);
        Assert.Contains("'Bob Boss'", diagnostics[1].Message, StringComparison.Ordinal);
        Assert.Empty(fitting.Diagnostics);
    }

    /// <summary>
    ///     Proves that a conditional group in a row template is left out with its literal text when its fields are empty
    ///     (issue 38), that a row of only an omitted group is left out, and that a line token in a group is a line and not
    ///     a field.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_ConditionalGroups_DecideTextAndRows()
    {
        // Arrange
        var theme = StackedTheme(
            "  rows:\n    - \"{name}{?, {role}}\"\n    - \"{?Company: {company}}\"\n    - \"{?[Doc]{.label} {docnumber}}\"\n    - \"x{? {signature-line:10ch}}\"\n"
            + "styles:\n  spans:\n    label: {bold: true}\n");
        var metadata = Signers(["name=Ann Author", "role=Writer", "company=Signer Co"], ["name=Bob Boss"]);
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, metadata), 0);

        // Assert: Bob has no role and no company, so his second row is only the name and the company row is not there
        var text = TextOf(rows);
        Assert.Equal(["Signers", "Ann Author, Writer", "Company: Signer Co", "x", "Bob Boss", "x"], text);
        Assert.Equal(2, rows.SelectMany(row => row.Items).OfType<RowBox>().Count(box => box.Height < 1));

        // Assert: the only report is the one for the field that nothing defines (issue 60); a group left out is not one
        var report = Assert.Single(layouter.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.MissingField), (report.Severity, report.Code));
        Assert.Contains("'{docnumber}'", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a row with lines that is wider than the block has its lines shortened in proportion so that it fits,
    ///     that a line cannot be shortened below nothing so that a row of text that is too wide by itself is reported
    ///     (PM0032), that a row without a line wraps like a paragraph, that a malformed field is reported, and that the
    ///     alignment of the row style aligns a row with lines.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_WideRows_ShortenLinesWrapTextAndReport()
    {
        // Arrange
        var metadata = Signers(["name=Ann Author"]);
        var wide = StackedTheme("  rows: [\"Sign {signature-line:400pt} {date-line:200pt}\"]\n");
        var tooWide = StackedTheme("  rows: [\"A very long label that cannot fit in a block of this little width {signature-line:100pt}\"]\n");
        var wrapping = StackedTheme("  rows: [\"{name} signs this procedure after the review is done by everyone\"]\n");
        var broken = StackedTheme("  rows: [\"{name} } {oops\"]\n");
        var centered = StackedTheme("  rows: [\"{signature-line:100pt}\"]\n  row-style: centered\nstyles:\n  centered: {align: center}\n");

        // Act
        var wideLayouter = new BlockLayouter(wide, FontLibrary.Default);
        var shortened = wideLayouter.BuildSignatoryRows(Request(wide, metadata, width: 300), 0)[1];
        var tooWideLayouter = new BlockLayouter(tooWide, FontLibrary.Default);
        _ = tooWideLayouter.BuildSignatoryRows(Request(tooWide, metadata, width: 120), 0);
        var wrapped = StackedRows(wrapping, metadata, width: 150);
        var brokenLayouter = new BlockLayouter(broken, FontLibrary.Default);
        _ = brokenLayouter.BuildSignatoryRows(Request(broken, metadata), 0);
        var centeredRow = StackedRows(centered, metadata)[1];

        // Assert: the lines of 400 and 200 points shrink by the same factor, the row ends at the block's edge, nothing reported
        var boxes = shortened.Items.OfType<RowBox>().ToList();
        Assert.Equal(2, boxes.Count);
        Assert.Equal(2, boxes[0].Width / boxes[1].Width, 6);
        Assert.Equal(300, boxes[1].X + boxes[1].Width, 4);
        Assert.Empty(wideLayouter.Diagnostics);

        // Assert: the row that is too wide without its line is reported once, and its line is not drawn
        var report = Assert.Single(tooWideLayouter.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.SignatoryProblem), (report.Severity, report.Code));
        Assert.Contains("wider than the block", report.Message, StringComparison.Ordinal);

        // Assert: the row of text only is a paragraph of several lines of one group
        var lines = wrapped.Skip(1).ToList();
        Assert.True(lines.Count > 1);
        Assert.Equal(Enumerable.Range(0, lines.Count), lines.Select(row => row.GroupLine));
        Assert.All(lines, row => Assert.Equal(lines.Count, row.GroupLineCount));
        Assert.All(lines.SelectMany(row => row.Items).OfType<RowText>(), text => Assert.InRange(text.X + text.Line.Width, 0, 150.01));

        // Assert: a malformed field is an error of the field template
        Assert.Contains(brokenLayouter.Diagnostics, d => d.Code == DiagnosticCodes.BadField);

        // Assert: the alignment of the row style moves the row
        Assert.Equal((Width - 100) / 2, centeredRow.Items.OfType<RowBox>().Single().X, 6);
    }

    /// <summary>
    ///     Proves that a signature field is placed above the first signature line of a signer only when the surface asks for
    ///     fields, as a form element under the division of the signer (not under a paragraph), with the width of the line and
    ///     the height of the theme, with its bottom on the line, and that the row grows so that the field stays inside it.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_SignatureField_ParentedToTheSignerDivision()
    {
        // Arrange
        var theme = StackedTheme("  rows: [\"{signature-line:100pt} {signature-line:50pt} {date-line:50pt}\", \"{name}\"]\n  signature-fields: {height: 30}\n");
        var metadata = Signers(["name=Ann Author"], ["name=Bob Boss"]);

        // Act
        var with = StackedRows(theme, metadata, signatureFields: true);
        var without = StackedRows(theme, metadata);

        // Assert: one field for each signer on the first signature line, the second signature line has none
        var fields = with.SelectMany(row => row.Items).OfType<RowSignatureField>().ToList();
        Assert.Equal(["Signature1", "Signature2"], fields.Select(field => field.Name));
        Assert.Empty(without.SelectMany(row => row.Items).OfType<RowSignatureField>());
        Assert.All(fields, field => Assert.Equal(StructureKind.Division, field.Node.Kind));
        Assert.All(fields, field => Assert.Equal((100d, 30d), (field.Width, field.Height)));

        // Assert: the field ends on the line and starts inside the row, which grew; without fields the row is as high as a line of text
        var signRow = with[1];
        var rule = signRow.Items.OfType<RowBox>().First();
        Assert.Equal(rule.Top, fields[0].Top + fields[0].Height, 6);
        Assert.True(fields[0].Top >= 0);
        Assert.True(signRow.Height > without[1].Height);
        Assert.Equal(fields[0].X, rule.X, 6);

        // Assert: the anchors are written for the first line of each kind only
        Assert.Equal([@"\s1\", @"\d1\", @"\s2\", @"\d2\"], AnchorsOf(with).Select(anchor => anchor.Line.Text));
    }

    /// <summary>
    ///     Proves that the empty text of a group is placed in the block as the theme says: aligned right or in the center of
    ///     the area, narrowed by the inset, and, in the table layout, between the text of the first and the last column that
    ///     are named; that columns that are not drawn are reported once and the whole width is used; and that a theme that
    ///     states nothing places the text as before.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_EmptyText_AlignInsetAndColumns_PlaceTheText()
    {
        // Arrange
        const string group = "signatories:\n  groups: [{id: g, key: g, heading: Signers, empty: \"Nobody\"}]\n";
        var plain = TableTestSupport.BindTheme(group, out _);
        var right = TableTestSupport.BindTheme(group + "  empty-text: {align: right, inset: {left: 10, right: 20}}\n", out _);
        var center = TableTestSupport.BindTheme(group + "  empty-text: {align: center}\n", out _);
        var columns = TableTestSupport.BindTheme(group + "  empty-text: {align: left, columns: [role, signature], inset: {left: 3}}\n", out _);
        var columnsFlush = TableTestSupport.BindTheme(group + "  empty-text: {align: left, columns: [role, signature]}\n", out _);
        var columnsRight = TableTestSupport.BindTheme(group + "  empty-text: {align: right, columns: [role, date], inset: {right: 2}}\n", out _);
        var missing = TableTestSupport.BindTheme(group + "  empty-text: {columns: [role, ghost]}\n", out _);
        var stacked = TableTestSupport.BindTheme(group + "  layout: stacked\n  empty-text: {align: right, columns: [role, signature]}\n", out _);

        static RowText Empty(Theme theme, out BlockLayouter layouter)
        {
            layouter = new BlockLayouter(theme, FontLibrary.Default);
            return layouter.BuildSignatoryRows(Request(theme, MetaMap.Empty, explicitGroups: true), 0).SelectMany(row => row.Items).OfType<RowText>().Single(text => text.Line.Text == "Nobody");
        }

        // Act
        var normal = Empty(plain, out _);
        var atRight = Empty(right, out _);
        var atCenter = Empty(center, out _);
        var inColumns = Empty(columns, out _);
        var flush = Empty(columnsFlush, out _);
        var columnsAtRight = Empty(columnsRight, out _);
        var lost = Empty(missing, out var lostLayouter);
        var inStacked = Empty(stacked, out _);

        // Assert: the default is the left edge, as before
        Assert.Equal(0, normal.X);
        var wordWidth = normal.Line.Width;
        Assert.Equal(Width - 20 - wordWidth, atRight.X, 6);
        Assert.Equal((Width - wordWidth) / 2, atCenter.X, 6);

        // Assert: the area of the columns starts at the text of the role column (after the cell padding) plus the inset, and
        // ends at the text of the last column
        var pad = plain.EffectiveTable;
        Assert.InRange(flush.X, 100, 200);
        Assert.Equal(flush.X + 3, inColumns.X, 6);
        Assert.Equal(Width - pad.PadRight - 2, columnsAtRight.X + wordWidth, 6);

        // Assert: columns that are not both drawn in this order are reported once and the whole width is used
        Assert.Equal(0, lost.X);
        var report = Assert.Single(lostLayouter.Diagnostics);
        Assert.Equal(DiagnosticCodes.SignatoryProblem, report.Code);
        Assert.Contains("ghost", report.Message, StringComparison.Ordinal);

        // Assert: the stacked layout has no columns and uses the width of the block
        Assert.Equal(Width - inStacked.Line.Width, inStacked.X, 6);
    }

    /// <summary>
    ///     Describes rows by their space above, height, kept-together flag, and what they draw, so that two layouts compare as a whole.
    /// </summary>
    private static string DescribeSigners(IEnumerable<FlowRow> rows) => string.Join(
        "|",
        rows.Select(row => $"{row.GapBefore:F3},{row.Height:F3},{row.KeepWithNext},{row.GroupLine}/{row.GroupLineCount}," + string.Join(
            ";",
            row.Items.Select(item => item switch
            {
                RowText text => $"T{text.X:F3},{text.Line.Text}",
                RowBox box => $"B{box.X:F3},{box.Top:F3},{box.Width:F3}",
                _ => item.GetType().Name
            }))));

    /// <summary>
    ///     Proves that the row gap of the stacked layout opens the space above every row template of a signer after the first
    ///     one that has something to show (the first row of a signer keeps the space of the signer gap, a template that is left
    ///     out adds none, and a template that wraps has the gap above its first line only), that every other row keeps no space,
    ///     that a gap of 0 lays out the rows as without the key, and that the rows differ from those without a gap by the gap only.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_RowGap_OpensTheSpaceAboveEveryTemplateAfterTheFirstOneShown()
    {
        // Arrange: the signers leave out the name, the role, or the company, and the last one has the name only
        const string rows = "  rows: [\"{name}\", \"{role}\", \"{company}\"]\n";
        var gapped = StackedTheme(rows + "  row-gap: 7\n");
        var plain = StackedTheme(rows);
        var zero = StackedTheme(rows + "  row-gap: 0\n");
        var metadata = Signers(
            ["name=Ann Author", "role=Writer", "company=Signer Co"],
            ["role=Editor", "company=Doc Co"],
            ["name=Cy Case", "company=Third Co"],
            ["name=Di Dunn"]);

        // Act
        var withGap = StackedRows(gapped, metadata, anchors: false);
        var without = StackedRows(plain, metadata, anchors: false);
        var restated = StackedRows(zero, metadata, anchors: false);

        // Assert: one row for each text, in order
        Assert.Equal(["Signers", "Ann Author", "Writer", "Signer Co", "Editor", "Doc Co", "Cy Case", "Third Co", "Di Dunn"], TextOf(withGap));
        var signer = gapped.Signatories.SignerGap;
        var head = gapped.GetHeading(3).SpaceAfter;

        // Assert: the first row of each signer has the space of the caller, the others the gap of 7, and none adds it twice
        Assert.Equal([head, 7, 7, signer, 7, signer, 7, signer], withGap.Skip(1).Select(row => row.GapBefore));
        Assert.Equal([head, 0, 0, signer, 0, signer, 0, signer], without.Skip(1).Select(row => row.GapBefore));

        // Assert: the heights and the order are those of the layout without a gap, and a gap of 0 changes nothing
        Assert.Equal(without.Select(row => row.Height), withGap.Select(row => row.Height));
        Assert.Equal(without.Select(row => row.KeepWithNext), withGap.Select(row => row.KeepWithNext));
        Assert.Equal(DescribeSigners(without), DescribeSigners(restated));
        Assert.NotEqual(DescribeSigners(without), DescribeSigners(withGap));

        // Assert: a template that wraps has the gap above its first line only, and the next template is a gap below its last
        var wrapping = StackedTheme("  rows: [\"{name} signs this procedure after the whole review is done by everybody who must see it first\", \"{role}\"]\n  row-gap: 7\n");
        var wrapped = StackedRows(wrapping, Signers(["name=Ann Author", "role=Writer"]), anchors: false).Skip(1).ToList();
        Assert.True(wrapped.Count > 2);
        Assert.Equal([wrapped[0].GapBefore, .. Enumerable.Repeat(0d, wrapped.Count - 2), 7], wrapped.Select(row => row.GapBefore));
    }

    /// <summary>
    ///     Proves that the table layout ignores the row gap: the rows of a table of signers are the same with and without it.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Table_IgnoresTheRowGap()
    {
        // Arrange
        const string group = "signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n";
        var plain = TableTestSupport.BindTheme(group, out _);
        var gapped = TableTestSupport.BindTheme(group + "  row-gap: 9\n", out var diagnostics);
        var metadata = People("g", "Ann Author", "Bob Boss");

        // Act
        var before = new BlockLayouter(plain, FontLibrary.Default).BuildSignatoryRows(Request(plain, metadata), 0);
        var after = new BlockLayouter(gapped, FontLibrary.Default).BuildSignatoryRows(Request(gapped, metadata), 0);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["Signers", "Name", "Role", "Company", "Signature", "Date"], TextOf(before.Take(2)));
        Assert.Equal(DescribeSigners(before), DescribeSigners(after));
    }

    /// <summary>
    ///     Proves that small capitals reach the text of a stacked row that has a signature or date line: the text before the
    ///     line is made of pieces (the lower case letters as capitals at the small size, everything else at the full size)
    ///     that are as wide as they are measured, the line starts after the text, and a row template without a line is laid
    ///     out the same way as other text.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_SmallCaps_SplitTheTextOfRowsWithLines()
    {
        // Arrange
        var theme = StackedTheme("  rows: [\"Task by {name} {signature-line:100pt}\", \"{role} and more\"]\n  row-style: caps\nstyles:\n  caps: {font-variant: small-caps, small-caps-size: 70%}\n");
        var metadata = Signers(["name=Ann Bell", "role=Writer"]);

        // Act
        var rows = StackedRows(theme, metadata, anchors: false);

        // Assert: the text before the line is capitals at 70% and the capital letters of the names at the full size
        var line = rows[1].Items.OfType<RowText>().Single();
        var segments = line.Line.Segments;
        var size = segments[0].Style.Size;
        Assert.Equal("TASK BY ANN BELL", line.Line.Text.TrimEnd());
        Assert.Equal(["T", "ASK", " ", "BY", " A", "NN", " B", "ELL"], segments.Select(segment => segment.Text).Take(8));
        Assert.All(segments, segment => Assert.Contains(segment.Style.Size, new[] { size, size * 0.7 }));
        Assert.All(segments, segment => Assert.Equal(segment.Style.Measure(segment.Text), segment.Width, 9));
        Assert.All(segments, segment => Assert.False(segment.Style.SmallCaps));
        Assert.Equal(segments.Sum(segment => segment.Width), line.Line.Width, 9);

        // Assert: the line is drawn after the text
        var box = rows[1].Items.OfType<RowBox>().Single();
        Assert.Equal((100d, 0.75), (box.Width, box.Height));
        Assert.True(box.X >= line.X + line.Line.Width - 0.001);

        // Assert: a row without a line is a paragraph of the pieces
        var plainRow = rows[2].Items.OfType<RowText>().Single();
        Assert.Equal("WRITER AND MORE", plainRow.Line.Text);
        Assert.Equal(plainRow.Line.Segments.Sum(segment => segment.Width), plainRow.Line.Width, 9);
        Assert.Contains(plainRow.Line.Segments, segment => Math.Abs(segment.Style.Size - (size * 0.7)) < 1e-9);
    }

    private const string TwoGroups = "signatories:\n  layout: stacked\n  groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]\n";

    private static MetaMap TwoGroupMetadata(MetaValue author, MetaValue approver, params (string Key, string Value)[] more) =>
        new(new[]
            {
                new KeyValuePair<string, MetaValue>("author", author),
                new KeyValuePair<string, MetaValue>("approver", approver)
            }.Concat(more.Select(pair => new KeyValuePair<string, MetaValue>(pair.Key, new MetaScalar(pair.Value)))));

    private static MetaMap Person(params (string Key, string Value)[] fields) =>
        new(fields.Select(pair => new KeyValuePair<string, MetaValue>(pair.Key, new MetaScalar(pair.Value))));

    private static MetaList Persons(params MetaMap[] people) => new(people);

    private static string RowText(FlowRow row) => string.Concat(row.Items.OfType<RowText>().Where(text => !text.Decoration).Select(text => text.Line.Text));

    /// <summary>
    ///     Proves the issue 60 reproduction at the layouter: a row <c>{group}  line  Date line</c> starts every signing line
    ///     with the heading of the group of its signer (Author, Approver), not once for the group, and reports nothing.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_GroupField_StartsEverySigningLineWithTheHeading()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(TwoGroups + "  rows: [\"{group}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}{?, {role}}\"]\n", out var bound);
        Assert.Empty(bound);
        var metadata = TwoGroupMetadata(
            Persons(Person(("name", "Ada Quill"), ("role", "Lead"))),
            Persons(Person(("name", "Sam Reed")), Person(("name", "Pat Nair"))));
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, metadata), 0);

        // Assert: three signing lines, each starting with its own group heading and holding the date line
        var signing = rows.Where(row => row.Items.OfType<RowBox>().Any(box => box.Height < 1)).Select(RowText).ToList();
        Assert.Equal(3, signing.Count);
        Assert.StartsWith("Author", signing[0], StringComparison.Ordinal);
        Assert.StartsWith("Approver", signing[1], StringComparison.Ordinal);
        Assert.StartsWith("Approver", signing[2], StringComparison.Ordinal);
        Assert.All(signing, text => Assert.Contains("Date", text, StringComparison.Ordinal));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that <c>{index}</c> restarts at 1 in every group, that <c>{n}</c> counts over the document, that both work
    ///     inside a conditional group, that the signer's own key beats a built-in of the same name, and that a built-in beats a
    ///     key of the document metadata.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_IndexAndNumber_RestartPerGroupAndInGroups()
    {
        // Arrange: the third signer has an index key of its own; the document has a group key and an n key
        var theme = TableTestSupport.BindTheme(TwoGroups + "  rows: [\"{group} {index}/{n}{? [{note}]}\"]\n", out var bound);
        Assert.Empty(bound);
        var metadata = TwoGroupMetadata(
            Persons(Person(("name", "A"), ("note", "x"))),
            Persons(Person(("name", "B")), Person(("name", "C"), ("index", "own"))),
            ("group", "meta"),
            ("n", "meta"));
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.BuildSignatoryRows(Request(theme, metadata), 0);

        // Assert
        Assert.Equal(["Author", "Author 1/1 [x]", "Approver", "Approver 1/2", "Approver own/3"], TextOf(rows).Select(text => text.TrimEnd()));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the table layout shows the built-in fields <c>group</c>, <c>index</c>, and <c>n</c> as columns, and that
    ///     a key of the signer wins there too.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Table_BuiltInFieldColumns_ShowGroupIndexAndNumber()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  layout: table\n  groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]\n"
            + "  columns: [{field: group, header: Role}, {field: index, header: No}, {field: n, header: All}, {field: name, header: Who}]\n",
            out var bound);
        Assert.Empty(bound);
        var metadata = TwoGroupMetadata(
            Persons(Person(("name", "Ann"))),
            Persons(Person(("name", "Bob")), Person(("name", "Cy"), ("index", "own"))));

        // Act
        var rows = new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryRows(Request(theme, metadata), 0);

        // Assert: one cell text per column and signer row
        var cells = rows.Where(row => row.Items.OfType<RowText>().Count() == 4 && !row.IsTableHeader).Select(row => TextOf([row])).ToList();
        Assert.Equal([["Author", "1", "1", "Ann"], ["Approver", "1", "2", "Bob"], ["Approver", "own", "3", "Cy"]], cells);
    }

    /// <summary>
    ///     Proves that a field of a stacked row that nothing defines is reported with PM0015 once (information; a warning when
    ///     the run is strict, never an error), also inside a conditional group that is left out, and that a field is not
    ///     reported when it has a default, when a signer has the key, when it is built in, a late field, a constant, a part
    ///     field, or in the metadata.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_UnknownField_IsReportedAsInfoOrStrictWarning()
    {
        // Arrange: heading and group.heading are not fields; nickname is only in a group that is left out; badge is only a key of the second signer
        const string rows = "  rows: [\"{group.heading} {heading} {heading}\", \"{name}{?, {nickname}}\", \"{x|} {role} {badge} {title} {part.p|} {theme.t|} {page} {n} {author.0.name}\"]\n";
        var theme = TableTestSupport.BindTheme(TwoGroups + rows, out var bound);
        Assert.Empty(bound);
        var metadata = TwoGroupMetadata(
            Persons(Person(("name", "Ann"))),
            Persons(Person(("name", "Bob"), ("badge", "7"))),
            ("title", "T"));
        var groups = SignatoryModel.Resolve(theme.Signatories, metadata, []);
        SignatoryRequest Make(bool strict) => new(groups, theme.Signatories.Columns, Width, true, false, new FieldContext(metadata, null, strict), null);
        var warning = new BlockLayouter(theme, FontLibrary.Default);
        var strictLayouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        _ = warning.BuildSignatoryRows(Make(false), 0);
        _ = strictLayouter.BuildSignatoryRows(Make(true), 0);

        // Assert: three fields, each once, in the order of the templates
        var reported = warning.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Equal(3, reported.Count);
        Assert.All(reported, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.Contains("{group.heading}", reported[0].Message, StringComparison.Ordinal);
        Assert.Contains("{heading}", reported[1].Message, StringComparison.Ordinal);
        Assert.Contains("'{nickname}'", reported[2].Message, StringComparison.Ordinal);
        Assert.All(reported, d => Assert.Contains("'{group}'", d.Message, StringComparison.Ordinal));
        Assert.All(strictLayouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField), d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Equal(3, strictLayouter.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingField));
    }

    /// <summary>
    ///     Proves that a misspelled name under <c>part.</c> or <c>theme.</c> in a stacked row is reported with PM0015
    ///     (information; a warning when the run is strict) instead of printing nothing, and that a name the part or the theme
    ///     defines is silent.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_UnknownPartAndThemeField_IsReportedAsInfoOrStrictWarning()
    {
        // Arrange: the row uses a valid and a misspelled part field, and a valid and a misspelled theme constant
        const string rows = "  rows: [\"{part.approver} {part.approvers}\", \"{theme.company} {theme.companies}\"]\n";
        var theme = TableTestSupport.BindTheme(TwoGroups + rows, out var bound);
        Assert.Empty(bound);
        var metadata = TwoGroupMetadata(Persons(Person(("name", "Ann"))), Persons());
        var groups = SignatoryModel.Resolve(theme.Signatories, metadata, []);
        var part = new Dictionary<string, string> { ["approver"] = "Bob" };
        var constants = new Dictionary<string, string> { ["company"] = "Acme" };
        SignatoryRequest Make(bool strict) =>
            new(groups, theme.Signatories.Columns, Width, true, false, new FieldContext(metadata, part, strict, constants), null);
        var warning = new BlockLayouter(theme, FontLibrary.Default);
        var strictLayouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        _ = warning.BuildSignatoryRows(Make(false), 0);
        _ = strictLayouter.BuildSignatoryRows(Make(true), 0);

        // Assert: only the two misspelled names are reported, each once, in the order of the templates
        var reported = warning.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Equal(2, reported.Count);
        Assert.All(reported, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.Contains("{part.approvers}", reported[0].Message, StringComparison.Ordinal);
        Assert.Contains("{theme.companies}", reported[1].Message, StringComparison.Ordinal);
        var strictReported = strictLayouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Equal(2, strictReported.Count);
        Assert.All(strictReported, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
    }

    /// <summary>
    ///     Proves that fields of the part and constants of the theme that exist are not reported, even when their value is
    ///     empty (a value that exists but is empty is deliberate).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_Stacked_DefinedPartAndThemeFields_AreNotReported()
    {
        // Arrange
        const string rows = "  rows: [\"{part.approver} {part.blank}\", \"{theme.company} {theme.legal.line}\"]\n";
        var theme = TableTestSupport.BindTheme(TwoGroups + rows, out var bound);
        Assert.Empty(bound);
        var metadata = TwoGroupMetadata(Persons(Person(("name", "Ann"))), Persons());
        var groups = SignatoryModel.Resolve(theme.Signatories, metadata, []);
        var part = new Dictionary<string, string> { ["approver"] = "Bob", ["blank"] = string.Empty };
        var constants = new Dictionary<string, string> { ["company"] = "Acme", ["legal.line"] = "All rights reserved" };
        var request = new SignatoryRequest(groups, theme.Signatories.Columns, Width, true, false, new FieldContext(metadata, part, true, constants), null);
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        _ = layouter.BuildSignatoryRows(request, 0);

        // Assert
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
    }

    /// <summary>
    ///     Proves the boundaries of the unknown field report: with no signer at all the shown empty groups still report a
    ///     misspelled field once, a table layout never reports (it has no row templates), and a row with a default for the
    ///     unknown field (also the empty default) is silent.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryRows_UnknownField_ZeroSignersTableAndDefaults_Boundaries()
    {
        // Arrange
        var stacked = TableTestSupport.BindTheme(TwoGroups + "  rows: [\"{typo}\", \"{typo}\"]\n", out _);
        var defaults = TableTestSupport.BindTheme(TwoGroups + "  rows: [\"{typo|}{other|none}\"]\n", out _);
        var table = TableTestSupport.BindTheme("signatories:\n  layout: table\n  groups: [{id: authors, key: author, heading: Author}]\n", out _);
        var none = TwoGroupMetadata(Persons(), Persons());
        var one = TwoGroupMetadata(Persons(Person(("name", "Ann"))), Persons());

        // Act
        var emptyLayouter = new BlockLayouter(stacked, FontLibrary.Default);
        _ = emptyLayouter.BuildSignatoryRows(Request(stacked, none), 0);
        var oneLayouter = new BlockLayouter(stacked, FontLibrary.Default);
        _ = oneLayouter.BuildSignatoryRows(Request(stacked, one), 0);
        var defaultLayouter = new BlockLayouter(defaults, FontLibrary.Default);
        _ = defaultLayouter.BuildSignatoryRows(Request(defaults, one), 0);
        var tableLayouter = new BlockLayouter(table, FontLibrary.Default);
        _ = tableLayouter.BuildSignatoryRows(Request(table, one), 0);

        // Assert
        Assert.Single(emptyLayouter.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Single(oneLayouter.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Empty(defaultLayouter.Diagnostics);
        Assert.Empty(tableLayouter.Diagnostics);
    }
}
