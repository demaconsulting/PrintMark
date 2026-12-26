using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the alignment of table cells as <see cref="BlockLayouter"/> places them when the theme sets
///     <c>header-align</c> and <c>align</c>: the reproduction of issue 86, the whole precedence (the Markdown alignment of a
///     column wins for the data cells, then <c>align</c>, then left; <c>header-align</c> wins for every header cell; a header
///     cell without it follows the data cells of its column), wrapped and spanning headers, a table that no key touches, and
///     the generated tables (the revision table and the signer table).
/// </summary>
public class BlockLayouterTableAlignTests
{
    /// <summary>
    ///     The four columns of the matrix table: centered, right aligned, explicitly left aligned, and with no marker.
    /// </summary>
    private const string Matrix =
        "| H1 | H2 | H3 | H4 |\n|:---:|---:|:---|---|\n| a1 | a2 | a3 | a4 |\n| wide cell one | wide cell two | wide cell three | wide cell four |\n";

    private static readonly string[] Wide = ["wide cell one", "wide cell two", "wide cell three", "wide cell four"];

    private static List<FlowRow> LayOut(string markdown, string? themeYaml = null)
    {
        var theme = themeYaml is null ? LayoutTestSupport.DefaultTheme() : TableTestSupport.BindTheme(themeYaml, out _);
        return [.. new BlockLayouter(theme, FontLibrary.Default).Layout(TableTestSupport.Parse(markdown).Document)];
    }

    private static Dictionary<string, RowText> Cells(IEnumerable<FlowRow> rows) =>
        rows.SelectMany(row => row.Items.OfType<RowText>()).ToDictionary(text => text.Line.Text);

    /// <summary>
    ///     Names how a cell sits against the widest cell of its column: the widest cell fills the column from padding to
    ///     padding, so a narrower cell is left when it starts where the widest starts, right when it ends where the widest ends,
    ///     and centered when the middles agree.
    /// </summary>
    private static string Where(RowText cell, RowText widest)
    {
        if (Math.Abs(cell.X - widest.X) < 0.01)
        {
            return "left";
        }

        if (Math.Abs((cell.X + cell.Line.Width) - (widest.X + widest.Line.Width)) < 0.01)
        {
            return "right";
        }

        return Math.Abs((cell.X + (cell.Line.Width / 2)) - (widest.X + (widest.Line.Width / 2))) < 0.01 ? "center" : "elsewhere";
    }

    private static string[] HeaderPlaces(Dictionary<string, RowText> cells) =>
        [.. Enumerable.Range(1, 4).Select(c => Where(cells[$"H{c}"], cells[Wide[c - 1]]))];

    private static string[] DataPlaces(Dictionary<string, RowText> cells) =>
        [.. Enumerable.Range(1, 4).Select(c => Where(cells[$"a{c}"], cells[Wide[c - 1]]))];

    /// <summary>
    ///     Proves the reproduction of issue 86: with a header fill theme and <c>header-align: center</c>, the header cells of
    ///     <c>| Name | Value |</c> are centered over their columns while the data cells stay left; without the key the header
    ///     cells are left as before.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_Issue86Repro_CentersTheHeaderCellsAndLeavesTheData()
    {
        // Arrange
        const string markdown = "| Name | Value |\n| --- | --- |\n| a | 1 |\n| a much longer name | a much longer value |\n";
        const string fill = "styles: {table: {width: auto, header-fill: \"#0066C6\", header-color: \"#FFFFFF\", header-bold: true";

        // Act
        var plain = Cells(LayOut(markdown, fill + "}}"));
        var centered = Cells(LayOut(markdown, fill + ", header-align: center}}"));

        // Assert: before, the header cells are left
        Assert.Equal("left", Where(plain["Name"], plain["a much longer name"]));
        Assert.Equal("left", Where(plain["Value"], plain["a much longer value"]));

        // Assert: with the key the header cells are centered and the data cells stay left
        Assert.Equal("center", Where(centered["Name"], centered["a much longer name"]));
        Assert.Equal("center", Where(centered["Value"], centered["a much longer value"]));
        Assert.Equal("left", Where(centered["a"], centered["a much longer name"]));
        Assert.Equal("left", Where(centered["1"], centered["a much longer value"]));
    }

    /// <summary>
    ///     Proves the whole precedence over a table whose columns are centered, right, explicitly left, and without a marker:
    ///     the data cells take the Markdown alignment, then <c>align</c>, then left (an explicit left is a Markdown alignment
    ///     and beats <c>align</c>); <c>header-align</c> beats the Markdown alignment of every header cell; and a header cell
    ///     without <c>header-align</c> follows the data cells of its column.
    /// </summary>
    /// <param name="themeKeys">The keys of the table style.</param>
    /// <param name="expectedData">The place of the data cells of the four columns.</param>
    /// <param name="expectedHeader">The place of the header cells of the four columns.</param>
    [Theory]
    [InlineData("", "center,right,left,left", "center,right,left,left")]
    [InlineData("align: center", "center,right,left,center", "center,right,left,center")]
    [InlineData("align: right", "center,right,left,right", "center,right,left,right")]
    [InlineData("align: left", "center,right,left,left", "center,right,left,left")]
    [InlineData("header-align: center", "center,right,left,left", "center,center,center,center")]
    [InlineData("header-align: right", "center,right,left,left", "right,right,right,right")]
    [InlineData("header-align: left", "center,right,left,left", "left,left,left,left")]
    [InlineData("header-align: right, align: center", "center,right,left,center", "right,right,right,right")]
    [InlineData("header-align: left, align: right", "center,right,left,right", "left,left,left,left")]
    public void BlockLayouter_TableAlign_Precedence_MarkdownThenAlignThenLeft_HeaderAlignOverAll(string themeKeys, string expectedData, string expectedHeader)
    {
        // Arrange
        var yaml = themeKeys.Length == 0 ? "styles: {table: {width: auto}}" : $"styles: {{table: {{width: auto, {themeKeys}}}}}";

        // Act
        var cells = Cells(LayOut(Matrix, yaml));

        // Assert
        Assert.Equal(expectedData.Split(','), DataPlaces(cells));
        Assert.Equal(expectedHeader.Split(','), HeaderPlaces(cells));
    }

    /// <summary>
    ///     Proves that the rows of a table that no key touches, and of a table whose theme states only the alignment that every
    ///     cell has by default (left), are the same: the same positions, widths, and heights.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_NoKeys_RowsAreUnchanged()
    {
        // Arrange
        var rows = TableTestSupport.Rows(6) + "\n";

        // Act
        var plain = LayOut(rows);
        var restated = LayOut(rows, "styles: {table: {align: left, header-align: left}}");
        var dataOnly = LayOut(rows, "styles: {table: {align: left}}");

        // Assert: left is the alignment of every cell without any key
        Assert.Equal(Describe(plain), Describe(restated));
        Assert.Equal(Describe(plain), Describe(dataOnly));
    }

    private static List<RowText> HeaderLines(IEnumerable<FlowRow> rows)
    {
        string[] words = ["Alpha", "Beta", "Gamma", "Delta", "Epsilon"];
        return [.. rows.SelectMany(row => row.Items.OfType<RowText>()).Where(text => text.Line.Text.Split(' ').All(word => words.Contains(word)))];
    }

    private static string Describe(IEnumerable<FlowRow> rows) =>
        string.Join("|", rows.Select(row => $"{row.Height:F3}:" + string.Join(";", row.Items.OfType<RowText>().Select(text => $"{text.X:F3},{text.Top:F3},{text.Line.Text}"))));

    /// <summary>
    ///     Proves that a header that wraps in a narrow column is centered line by line: every line of the header cell has its
    ///     middle on the middle of the column.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_WrappedHeader_IsAlignedLineByLine()
    {
        // Arrange: the second column has so much text that the first is squeezed to a few words per line
        var markdown = "| Alpha Beta Gamma Delta Epsilon | Description |\n|---|---|\n| a | " + LayoutTestSupport.Words(60) + " |\n";

        // Act
        var plain = LayOut(markdown, "styles: {table: {width: 30%}}");
        var centered = LayOut(markdown, "styles: {table: {width: 30%, header-align: center}}");

        // Assert: the header cell has several lines (one per row slice); before, every line starts at the left padding;
        // after, the middles agree
        var plainLines = HeaderLines(plain);
        var lines = HeaderLines(centered);
        Assert.True(plainLines.Count > 1, "the header should wrap");
        Assert.All(plainLines, text => Assert.Equal(plainLines[0].X, text.X, 3));
        Assert.Equal(plainLines.Count, lines.Count);
        var middles = lines.Select(text => text.X + (text.Line.Width / 2)).ToList();
        Assert.All(middles, middle => Assert.Equal(middles[0], middle, 3));
        Assert.Contains(lines, text => text.X > plainLines[0].X + 0.5);
    }

    /// <summary>
    ///     Proves that a header cell that spans two columns takes <c>header-align</c> and, without it, the alignment of the
    ///     column it starts in.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_SpanningHeaderCell_FollowsItsFirstColumn()
    {
        // Arrange
        const string markdown = "| Span || Third |\n|:---:|---|---|\n| a | b | c |\n";

        // Act
        var byColumn = Cells(LayOut(markdown, "styles: {table: {width: 80%}}"));
        var centered = Cells(LayOut(markdown, "styles: {table: {width: 80%, header-align: right}}"));

        // Assert: the header cell is moved by header-align, and its alignment follows the first column otherwise
        Assert.True(centered["Span"].X > byColumn["Span"].X);
        Assert.True(centered["Third"].X > byColumn["Third"].X);
    }

    /// <summary>
    ///     Proves that the header cells and the data cells of columns without a Markdown marker follow <c>align</c>.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_NoMarkerColumns_FollowTheStyleAlign()
    {
        // Arrange
        const string markdown = "| H1 | H2 |\n|---|---|\n| a1 | a2 |\n| wide cell one | wide cell two |\n";

        // Act
        var cells = Cells(LayOut(markdown, "styles: {table: {width: auto, align: right}}"));

        // Assert: the header cells and the data cells of both columns are right aligned
        Assert.Equal("right", Where(cells["H1"], cells["wide cell one"]));
        Assert.Equal("right", Where(cells["H2"], cells["wide cell two"]));
        Assert.Equal("right", Where(cells["a1"], cells["wide cell one"]));
        Assert.Equal("right", Where(cells["a2"], cells["wide cell two"]));
    }

    // ----- generated tables -----

    private static readonly PartSpec RevisionPart = new("rev", PartKind.Revisions, null, null, PartStart.Any, ProjectFile.DefaultRun, false, []);

    private static MetaMap RevisionMetadata() => new(
    [
        new KeyValuePair<string, MetaValue>(
            "revisions",
            new MetaList(
            [
                new MetaMap([new KeyValuePair<string, MetaValue>("v", new MetaScalar("A")), new KeyValuePair<string, MetaValue>("what", new MetaScalar("First")), new KeyValuePair<string, MetaValue>("version", new MetaScalar("V1")), new KeyValuePair<string, MetaValue>("description", new MetaScalar("Initial text"))]),
                new MetaMap([new KeyValuePair<string, MetaValue>("v", new MetaScalar("Revision B")), new KeyValuePair<string, MetaValue>("what", new MetaScalar("Second change of the text")), new KeyValuePair<string, MetaValue>("version", new MetaScalar("Rev 22")), new KeyValuePair<string, MetaValue>("description", new MetaScalar("A much longer description text"))])
            ]))
    ]);

    private const string Columns =
        "revisions:\n  columns: [{field: v, header: Rev, width: 1, align: right}, {field: what, header: Change, width: 1}]\n";

    private static Dictionary<string, RowText> RevisionCells(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        var rows = new BlockLayouter(theme, FontLibrary.Default).Layout(GeneratedParts.Revisions(RevisionPart, theme, RevisionMetadata()));
        return Cells(rows);
    }

    /// <summary>
    ///     Proves that an <c>align</c> of a revision column acts like Markdown alignment: it wins over <c>align</c> of the table
    ///     style for the data cells, while a column without one takes <c>align</c> of the style.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_RevisionColumns_ExplicitAlignWinsAndUnsetFollowsTheStyle()
    {
        // Arrange / Act
        var cells = RevisionCells(Columns + "styles: {table: {align: center}}\n");

        // Assert: the column that says right is right; the column that says nothing is centered
        Assert.Equal("right", Where(cells["A"], cells["Revision B"]));
        Assert.Equal("center", Where(cells["First"], cells["Second change of the text"]));
    }

    /// <summary>
    ///     Proves that a revision table with no key is left aligned as before, and that an explicit <c>left</c> of a column
    ///     beats <c>align</c> of the style.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_RevisionColumns_DefaultsAreLeftAndExplicitLeftWins()
    {
        // Arrange / Act
        var plain = RevisionCells("name: Plain\n");
        var explicitLeft = RevisionCells("revisions:\n  columns: [{field: v, header: Rev, width: 1, align: left}, {field: what, header: Change, width: 1}]\nstyles: {table: {align: right}}\n");

        // Assert
        Assert.Equal("left", Where(plain["V1"], plain["Rev 22"]));
        Assert.Equal("left", Where(plain["Initial text"], plain["A much longer description text"]));
        Assert.Equal("left", Where(explicitLeft["A"], explicitLeft["Revision B"]));
        Assert.Equal("right", Where(explicitLeft["First"], explicitLeft["Second change of the text"]));
    }

    /// <summary>
    ///     Proves that <c>header-align</c> applies to every header cell of the revision table, including the column that has
    ///     an alignment of its own.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_RevisionHeader_HeaderAlignAppliesToEveryHeaderCell()
    {
        // Arrange / Act
        var cells = RevisionCells(Columns + "styles: {table: {header-align: center}}\n");

        // Assert: the data keep their columns' alignment; the header of the right aligned column is centered between the
        // padding and the right edge of its text, and the header of the other column moved off the left padding
        Assert.Equal("right", Where(cells["A"], cells["Revision B"]));
        Assert.Equal("left", Where(cells["First"], cells["Second change of the text"]));
        var padLeft = LayoutTestSupport.DefaultTheme().EffectiveTable.PadLeft;
        var inner = cells["Revision B"].X + cells["Revision B"].Line.Width;
        Assert.Equal((padLeft + inner) / 2, cells["Rev"].X + (cells["Rev"].Line.Width / 2), 3);
        Assert.True(cells["Change"].X > cells["Second change of the text"].X + 1);
    }

    private static List<PlacedText> SignerTexts(string yaml)
    {
        var people = new MetaValue[]
        {
            new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar("Ann Author")), new KeyValuePair<string, MetaValue>("role", new MetaScalar("Lead"))]),
            new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar("Bartholomew Wilkinson")), new KeyValuePair<string, MetaValue>("role", new MetaScalar("Quality Manager"))])
        };
        var metadata = new MetaMap([new KeyValuePair<string, MetaValue>("approver", new MetaList(people))]);
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        PartInput[] parts = [new PartInput("sign", 0, null, false, LayoutTestSupport.Doc()) { Kind = PartKind.Signatories }];
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, metadata, false, null);
        return [.. layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>())];
    }

    private const string SignerColumns = "signatories:\n  columns: [{field: name, header: Who, width: 1}, {field: role, header: Position, width: 1, align: right}]\n";

    /// <summary>
    ///     Proves that the signer table, a generated table, takes the keys too: <c>header-align</c> moves its header cells,
    ///     the data keep the alignment of their columns, and a column without one takes <c>align</c> of the style.
    /// </summary>
    [Fact]
    public void BlockLayouter_TableAlign_SignerTable_TakesHeaderAlignAndAlign()
    {
        // Arrange / Act
        var plain = SignerTexts(SignerColumns);
        var styled = SignerTexts(SignerColumns + "styles: {table: {header-align: center, align: center}}\n");

        // Assert: the header "Who" was at the cell start and is moved; the header of the right aligned column is moved too
        static double X(List<PlacedText> texts, string text) => texts.First(t => t.Text == text).Bounds.X;
        static double Right(List<PlacedText> texts, string text) => texts.First(t => t.Text == text).Bounds.X + texts.First(t => t.Text == text).Bounds.Width;
        Assert.True(X(styled, "Who") > X(plain, "Who") + 1);
        Assert.NotEqual(Right(plain, "Position"), Right(styled, "Position"));

        // Assert: the name column had no alignment: it follows align (center) now; the role column keeps its own right alignment
        Assert.True(X(styled, "Ann Author") > X(plain, "Ann Author") + 1);
        Assert.Equal(Right(plain, "Quality Manager"), Right(styled, "Quality Manager"), 3);
        Assert.Equal(Right(plain, "Lead"), Right(styled, "Lead"), 3);
    }
}
