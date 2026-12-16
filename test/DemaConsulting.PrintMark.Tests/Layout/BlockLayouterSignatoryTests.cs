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

        List<FlowRow> Rows(Theme theme) =>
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

        List<FlowRow> Rows(Theme theme, double width = Width) =>
            [.. new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryRows(Request(theme, People("approver", "Ann Author"), width: width), 0)];

        // Act
        var plain = Rows(baseTheme);
        var upper = Rows(WithTransform(TextTransform.Uppercase));
        var lower = Rows(WithTransform(TextTransform.Lowercase));
        var narrowUpper = Rows(WithTransform(TextTransform.Uppercase), 230);

        // Assert: the header cells change, the signer's name and the group heading do not
        List<RowText> Header(List<FlowRow> rows) => [.. rows.First(row => row.IsTableHeader && row.Items.OfType<RowText>().Count() >= 5).Items.OfType<RowText>()];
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
    ///     Proves that the rows of a group share one table flow that carries artifact copies of the heading and the column
    ///     header for a page that continues the group, and that none are made when the theme turns repeating off.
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
        Assert.Equal(["Approvers", "Name"], TextOf(flow.RepeatHeader).Take(2));
        Assert.All(flow.RepeatHeader, row => Assert.True(row.Artifact));
        Assert.Empty(plain[^1].Table!.RepeatHeader);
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
}
