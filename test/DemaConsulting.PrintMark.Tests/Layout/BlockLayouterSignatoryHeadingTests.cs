using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the hidden group headings of the signatory blocks that <see cref="BlockLayouter"/> lays out: the
///     theme switch <c>group-headings</c>, the choice <c>show-heading</c> of a group, the heading that is neither drawn nor
///     repeated nor marked as continued, the <c>{group}</c> field that keeps its text, and the space around the first row of
///     a group that has no heading.
/// </summary>
public class BlockLayouterSignatoryHeadingTests
{
    private const double Width = 468;

    private const string Groups = "  groups: [{id: a, key: a, heading: Author}, {id: b, key: b, heading: Approver}]\n";

    private const string LabelRows = "  rows: [\"{group}  {signature-line:100pt}\", \"{name}\"]\n";

    private static MetaMap People(params (string Key, string[] Names)[] lists) =>
        new(lists.Select(list => new KeyValuePair<string, MetaValue>(
            list.Key,
            new MetaList(list.Names.Select(name => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar(name))]))))));

    private static Theme Bind(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static Theme Stacked(string extra = "", string rows = LabelRows) =>
        Bind("signatories:\n  layout: stacked\n" + extra + rows + Groups);

    private static Theme Table(string extra = "") =>
        Bind("signatories:\n" + extra + Groups);

    private static SignatoryRequest Request(Theme theme, MetaMap metadata, bool explicitGroups = false)
    {
        var style = theme.Signatories;
        var groups = SignatoryModel.Resolve(style, metadata, []);
        return new SignatoryRequest(groups, style.Columns, Width, false, explicitGroups, new FieldContext(metadata));
    }

    private static SignatoryRowSet Layout(Theme theme, MetaMap metadata, bool explicitGroups = false) =>
        new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryLayout(Request(theme, metadata, explicitGroups), 0);

    private static List<string> TextOf(IEnumerable<FlowRow> rows) =>
        rows.SelectMany(row => row.Items).OfType<RowText>().Where(text => !text.Decoration).Select(text => text.Line.Text).ToList();

    private static readonly MetaMap Metadata = People(("a", ["Jane Doe"]), ("b", ["John Smith", "Mary Major"]));

    /// <summary>
    ///     Proves that a stacked layout with the group headings off prints no heading row, that the <c>{group}</c> field of
    ///     the rows still prints the heading text of every signer, that every row is a row of a signer (nothing is drawn for a
    ///     heading, hidden or not), and that the headings are printed again when the switch is not written.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_GroupHeadingsOff_PrintsNoHeadingAndKeepsGroupField()
    {
        // Arrange
        var hidden = Stacked("  group-headings: false\n");
        var shown = Stacked();

        // Act
        var off = Layout(hidden, Metadata);
        var on = Layout(shown, Metadata);

        // Assert: the label is in the rows only; three signers with two rows each and no row for a heading
        Assert.Equal(["Author", "Jane Doe", "Approver", "John Smith", "Approver", "Mary Major"], TextOf(off.Rows));
        Assert.Equal(3 * 2, off.Rows.Count);
        Assert.All(off.Rows, row => Assert.All(row.Items.OfType<RowText>(), text => Assert.False(text.Decoration)));
        Assert.All(off.Rows, row => Assert.False(row.Artifact));

        // Assert: the headings print above each group otherwise, so the label is there twice
        Assert.Equal(["Author", "Author", "Jane Doe", "Approver", "Approver", "John Smith", "Approver", "Mary Major"], TextOf(on.Rows));
        Assert.Equal(["a", "b"], off.Spans.Select(span => span.Group.Definition.Id));
        Assert.Equal(0, off.Spans[0].FirstRow);
        Assert.All(off.Spans, span => Assert.Equal(span.FirstRow, span.SignerRows[0]));
    }

    /// <summary>
    ///     Proves that a table with the headings off keeps the column header and the signer rows, prints no heading text, and
    ///     that the column header repeated on a following page has no heading above it; with column headers off the first
    ///     signer row is the first row of the group.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Table_GroupHeadingsOff_KeepsColumnHeaderAndDropsHeading()
    {
        // Arrange
        var hidden = Table("  group-headings: false\n");
        var bare = Table("  group-headings: false\n  column-headers: false\n");

        // Act
        var withHeader = Layout(hidden, Metadata);
        var withoutHeader = Layout(bare, Metadata);

        // Assert: the header row is the first row of each group, and no text is a heading
        var header = new[] { "Name", "Role", "Company", "Signature", "Date" };
        Assert.Equal([.. header, "Jane Doe", .. header, "John Smith", "Mary Major"], TextOf(withHeader.Rows));
        Assert.All(withHeader.Spans, span => Assert.True(withHeader.Rows[span.FirstRow].IsTableHeader));
        Assert.Equal(["Name", "Role", "Company", "Signature", "Date"], TextOf(withHeader.Rows[0].Table!.RepeatHeader));
        Assert.Equal(0, withHeader.Rows[0].Table!.RepeatHeader[0].GapBefore);

        // Assert: without column headers the rows are the signers alone
        Assert.Equal(["Jane Doe", "John Smith", "Mary Major"], TextOf(withoutHeader.Rows));
        Assert.Equal(3, withoutHeader.Rows.Count);
        Assert.Empty(withoutHeader.Rows[0].Table!.RepeatHeader);
        Assert.All(withoutHeader.Spans, span => Assert.Equal(span.FirstRow, span.SignerRows[0]));
    }

    /// <summary>
    ///     Proves that the <c>show-heading</c> choice of a group wins over the theme in both directions: a group can print its
    ///     heading when the theme hides them, and hide it when the theme prints them.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_PerGroupShowHeading_OverridesTheThemeBothWays()
    {
        // Arrange
        var themeOff = Bind("signatories:\n  group-headings: false\n  groups: [{id: a, key: a, heading: Author, show-heading: true}, {id: b, key: b, heading: Approver}]\n");
        var themeOn = Bind("signatories:\n  groups: [{id: a, key: a, heading: Author}, {id: b, key: b, heading: Approver, show-heading: false}]\n");
        var singles = People(("a", ["Jane Doe"]), ("b", ["John Smith"]));

        // Act
        var off = TextOf(Layout(themeOff, singles).Rows);
        var on = TextOf(Layout(themeOn, singles).Rows);

        // Assert: only the group with the heading shows it
        var header = new[] { "Name", "Role", "Company", "Signature", "Date" };
        Assert.Equal(["Author", .. header, "Jane Doe", .. header, "John Smith"], off);
        Assert.Equal(["Author", .. header, "Jane Doe", .. header, "John Smith"], on);
    }

    /// <summary>
    ///     Proves that a hidden heading is neither repeated on a following page nor marked as continued: the flow of a
    ///     stacked group carries nothing to repeat, the flow of a table carries the column header alone, also when the group
    ///     is one that an earlier page started, and the group of a layer's continuation shows no marker in its rows.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_GroupHeadingsOff_RepeatHeaderHasNoHeadingOrContinuedMarker()
    {
        // Arrange
        var stacked = Stacked("  group-headings: false\n");
        var table = Table("  group-headings: false\n");
        var continued = new HashSet<string> { "a", "b" };

        // Act
        var stackedRequest = Request(stacked, Metadata) with { ContinuedGroups = continued };
        var tableRequest = Request(table, Metadata) with { ContinuedGroups = continued };
        var stackedRows = new BlockLayouter(stacked, FontLibrary.Default).BuildSignatoryLayout(stackedRequest, 0).Rows;
        var tableRows = new BlockLayouter(table, FontLibrary.Default).BuildSignatoryLayout(tableRequest, 0).Rows;

        // Assert: nothing repeats in the stacked flow, and no text carries the marker
        Assert.All(stackedRows, row => Assert.Empty(row.Table!.RepeatHeader));
        Assert.DoesNotContain(TextOf(stackedRows), text => text.Contains("continued", StringComparison.Ordinal));
        Assert.Equal(["Author", "Jane Doe", "Approver", "John Smith", "Approver", "Mary Major"], TextOf(stackedRows));

        // Assert: the table repeats the column header alone, and no text carries the marker
        Assert.Equal(["Name", "Role", "Company", "Signature", "Date"], TextOf(tableRows[0].Table!.RepeatHeader));
        Assert.DoesNotContain(TextOf(tableRows), text => text.Contains("continued", StringComparison.Ordinal));
        Assert.DoesNotContain(TextOf(tableRows.SelectMany(row => row.Table!.RepeatHeader)), text => text.Contains("continued", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a group without signers prints its empty text without a heading when the headings are off, and the
    ///     heading with the empty text when the group chooses <c>show-heading: true</c>.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_GroupHeadingsOff_EmptyGroupPrintsEmptyTextWithoutHeading()
    {
        // Arrange
        var hidden = Bind("signatories:\n  group-headings: false\n  groups: [{id: a, key: a, heading: Author, empty: None listed}]\n");
        var kept = Bind("signatories:\n  group-headings: false\n  groups: [{id: a, key: a, heading: Author, empty: None listed, show-heading: true}]\n");
        var nobody = People(("a", []));

        // Act
        var without = TextOf(Layout(hidden, nobody).Rows);
        var with = TextOf(Layout(kept, nobody).Rows);

        // Assert
        Assert.Equal(["None listed"], without);
        Assert.Equal(["Author", "None listed"], with);
    }

    /// <summary>
    ///     Proves the space around the first row of a group that has no heading: the space the caller leaves for the first
    ///     group, the gap between two signers above a later group of the stacked layout (so two groups are as far apart as
    ///     two signers), and the space after the table above a later table; with the heading printed the space is that of
    ///     the heading.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_GroupHeadingsOff_GapBetweenGroupsEqualsSignerGap()
    {
        // Arrange
        var theme = Stacked("  group-headings: false\n  signer-gap: 20\n");
        var one = People(("a", ["Jane Doe"]), ("b", ["John Smith"]));

        // Act
        var layout = Layout(theme, one);
        var shifted = new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryLayout(Request(theme, one), 7);
        var tables = Layout(Table("  group-headings: false\n"), one);

        // Assert: the first row takes the space of the caller, a later group the gap between two signers
        Assert.Equal(0, layout.Rows[0].GapBefore);
        Assert.Equal(7, shifted.Rows[0].GapBefore);
        Assert.Equal(20, layout.Rows[layout.Spans[1].FirstRow].GapBefore);
        Assert.Equal(0, layout.Rows[1].GapBefore);

        // Assert: a table follows the space after the previous table
        var table = Bind("signatories:\n  group-headings: false\n" + Groups).EffectiveTable;
        Assert.Equal(0, tables.Rows[0].GapBefore);
        Assert.Equal(table.SpaceAfter, tables.Rows[tables.Spans[1].FirstRow].GapBefore);
    }

    /// <summary>
    ///     Proves that a cut after any row of a layout with hidden headings keeps every signer exactly once: the signers
    ///     whose first row is before the cut are shown, the rest are in the request that remains, in order.
    /// </summary>
    [Fact]
    public void BlockLayouter_RestAfter_GroupHeadingsOff_ContinuesEverySignerOnce()
    {
        // Arrange
        var theme = Stacked("  group-headings: false\n");
        var request = Request(theme, Metadata);
        var layout = Layout(theme, Metadata);

        for (var shown = 0; shown <= layout.Rows.Count; shown++)
        {
            // Act
            var rest = BlockLayouter.RestAfter(request, layout, shown);

            // Assert: shown plus remaining is every signer
            var shownSigners = layout.Spans.SelectMany(span => span.SignerRows).Count(row => row < shown);
            var remaining = rest?.Groups.Sum(group => group.Signers.Count) ?? 0;
            Assert.Equal(3, shownSigners + remaining);
            Assert.All(rest?.Groups ?? [], group => Assert.Equal(group.Signers.Select(signer => signer.Number).Order(), group.Signers.Select(signer => signer.Number)));
        }
    }
}
