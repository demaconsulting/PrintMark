using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the line breaks of a field value (<c>&lt;br&gt;</c>, or the line ending of a quoted or block scalar) in
///     a stacked signatory row that <see cref="BlockLayouter"/> lays out in columns: the row breaks at the line break, the
///     next line hangs where the text starts (after a gap, a field of a fixed width, or a line), and a line break that cannot
///     be honored stands as a space and never joins two words (issue 100).
/// </summary>
public class BlockLayouterSignatoryLineBreakTests
{
    private const double Width = 468;

    private const string Groups = "  groups: [{id: a, key: author, heading: Author}, {id: b, key: approver, heading: Approver}]\n";

    private const string GapRows = "  rows: [\"{group:99pt:right}{gap:20pt}{signature-line:167pt}   Date:  {date-line:90pt}\", \"{gap:119pt}{name}{?, {role}}{?, {company}}\"]\n";

    private static MetaMap Person(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, MetaValue>(field.Key, new MetaScalar(field.Value))));

    private static MetaMap People(params (string Key, MetaMap[] Persons)[] lists) =>
        new(lists.Select(list => new KeyValuePair<string, MetaValue>(list.Key, new MetaList([.. list.Persons.Select(person => (MetaValue)person)]))));

    /// <summary>The reproduction of issue 100: one role with a break tag and one over two lines of a block scalar.</summary>
    private static readonly MetaMap Reproduction = People(
        ("author", [Person(("name", "Doe, Jane"), ("role", "Job Title <br> Program Role"), ("company", "Example Co."))]),
        ("approver", [Person(("name", "Roe, Rick"), ("role", "Job Title\nProgram Role\n"), ("company", "Example Co."))]));

    private static Theme Stacked(string rows, string extra = "")
    {
        var theme = TableTestSupport.BindTheme("signatories:\n  layout: stacked\n  group-headings: false\n" + extra + rows + Groups, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static List<FlowRow> Lay(Theme theme, MetaMap metadata, double width = Width)
    {
        var broken = FieldTemplate.WithLineBreaks(metadata);
        var style = theme.Signatories;
        var groups = SignatoryModel.Resolve(style, broken, []);
        var request = new SignatoryRequest(groups, style.Columns, width, false, false, new FieldContext(broken, null, false));
        return [.. new BlockLayouter(theme, FontLibrary.Default).BuildSignatoryLayout(request, 0).Rows];
    }

    private static List<RowText> TextsOf(FlowRow row) =>
        [.. row.Items.OfType<RowText>().Where(text => !text.Decoration)];

    /// <summary>The name rows: those without a signing line.</summary>
    private static List<FlowRow> NameRows(IEnumerable<FlowRow> rows) =>
        [.. rows.Where(row => !row.Items.OfType<RowBox>().Any())];

    /// <summary>
    ///     Proves the reproduction of issue 100: in a row that starts with a gap, a break tag and the line ending of a block
    ///     scalar break the row into two lines, the second line starts at the x of the first (after the gap) and no word is
    ///     joined to another or to a space.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_GapRow_BreaksAtTheLineBreakAndHangsAfterTheGap()
    {
        // Arrange
        var theme = Stacked(GapRows);

        // Act
        var names = NameRows(Lay(theme, Reproduction));

        // Assert: two name rows, each of two lines (the row is as tall as the two lines) and no word joined or doubled space
        Assert.Equal(2, names.Count);
        foreach (var row in names)
        {
            var items = TextsOf(row);
            Assert.Equal(2, items.Count);
            Assert.True(row.Height >= items[1].Top + items[1].Height - 0.001);
            Assert.All(items, item => Assert.DoesNotContain("  ", item.Line.Text, StringComparison.Ordinal));
            Assert.All(items, item => Assert.DoesNotContain("TitleProgram", item.Line.Text, StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Proves the text, the count and the x of the lines of the reproduction of issue 100 as they are drawn.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_GapRow_LinesHaveTheTextAndTheXOfTheIndent()
    {
        // Arrange
        var theme = Stacked(GapRows);

        // Act
        var names = NameRows(Lay(theme, Reproduction));

        // Assert
        var expected = new[] { new[] { "Doe, Jane, Job Title", "Program Role, Example Co." }, new[] { "Roe, Rick, Job Title", "Program Role, Example Co." } };
        for (var i = 0; i < 2; i++)
        {
            var items = names[i].Items.OfType<RowText>().ToList();
            Assert.Equal(expected[i], items.Select(item => item.Line.Text).ToArray());
            Assert.All(items, item => Assert.Equal(119, item.X, 6));
            Assert.True(items[1].Top > items[0].Top);
        }
    }

    /// <summary>
    ///     Proves that a row without a gap but with a field of a fixed width breaks the same way, the second line hanging where
    ///     the text of the first line starts, after the field.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_RowWithoutGap_SecondLineStartsUnderTheFirstLineText()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{group:60pt}{name}{?, {role}}\"]\n");

        // Act
        var rows = Lay(theme, Reproduction);

        // Assert: the field of 60 points holds the label; the text starts after it and hangs there
        Assert.Equal(2, rows.Count);
        foreach (var row in rows)
        {
            var texts = row.Items.OfType<RowText>().Where(item => item.X >= 60 - 0.001).ToList();
            Assert.Equal(2, texts.Count);
            Assert.Equal(texts[0].X, texts[1].X, 6);
            Assert.True(texts[1].Top > texts[0].Top);
            Assert.Equal("Program Role", texts[1].Line.Text);
        }

        Assert.Equal("Doe, Jane, Job Title", rows[0].Items.OfType<RowText>().First(item => item.X >= 60 - 0.001).Line.Text);
    }

    /// <summary>
    ///     Proves that a text before a line is not broken (nothing hangs under a line): its line break is a space, so the two
    ///     words of the value are never joined, and the row stays one line.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BreakThatIsNotHonored_IsASpaceAndNeverNothing()
    {
        // Arrange: the text of the name is followed by a line, so only the text after the line could break
        var theme = Stacked("  rows: [\"{name}, {role} {signature-line:100pt}\"]\n");

        // Act
        var rows = Lay(theme, Reproduction);

        // Assert
        Assert.Equal(2, rows.Count);
        Assert.Equal("Doe, Jane, Job Title Program Role", Assert.Single(TextsOf(rows[0])).Line.Text);
        Assert.Equal("Roe, Rick, Job Title Program Role", Assert.Single(TextsOf(rows[1])).Line.Text);
        Assert.All(rows, row => Assert.Single(TextsOf(row)));
    }

    /// <summary>
    ///     Proves that a break in a text that has no room is a space too: the room that is left is less than a point, so the
    ///     text is not wrapped and its two words stay apart.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BreakWithoutRoom_IsASpace()
    {
        // Arrange: the gap takes the whole block
        var theme = Stacked("  rows: [\"{gap:468pt}{role}\"]\n");

        // Act
        var rows = Lay(theme, Reproduction);

        // Assert
        Assert.Equal(2, rows.Count);
        Assert.Equal("Job Title Program Role", Assert.Single(TextsOf(rows[0])).Line.Text);
        Assert.Equal("Job Title Program Role", Assert.Single(TextsOf(rows[1])).Line.Text);
    }

    /// <summary>
    ///     Proves that a fixed-width field keeps its behavior: its text breaks inside its width, one cell with two lines.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_FixedWidthField_StillBreaksInsideItsWidth()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{gap:20pt}{role:200pt}\"]\n");

        // Act
        var rows = Lay(theme, Reproduction);

        // Assert
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.Equal(["Job Title", "Program Role"], TextsOf(row).Select(item => item.Line.Text).ToArray()));
        Assert.All(rows, row => Assert.All(TextsOf(row), item => Assert.Equal(20, item.X, 6)));
    }

    /// <summary>
    ///     Proves that a value without a line break lays out as it did: one line for the text of the row.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_ValueWithoutBreak_StaysOneLine()
    {
        // Arrange
        var theme = Stacked(GapRows);
        var metadata = People(("author", [Person(("name", "Doe, Jane"), ("role", "Job Title"), ("company", "Example Co."))]));

        // Act
        var names = NameRows(Lay(theme, metadata));

        // Assert
        var row = Assert.Single(names, r => TextsOf(r).Any(item => item.Line.Text.StartsWith("Doe", StringComparison.Ordinal)));
        var text = Assert.Single(TextsOf(row));
        Assert.Equal("Doe, Jane, Job Title, Example Co.", text.Line.Text);
        Assert.Equal(119, text.X, 6);
    }

    /// <summary>
    ///     Proves that a value that has a line break and is also too long for the room that is left breaks at the line break
    ///     and wraps each part in the room, every line hanging at the x of the indent, and that the row is as tall as all the
    ///     lines.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_LongValueWithBreak_BreaksThenWrapsAndHangs()
    {
        // Arrange: 150 points of room after the gap, a first line that fits and a second one that does not
        var theme = Stacked("  rows: [\"{gap:119pt}{name}{?, {role}}\"]\n");
        var metadata = People(("author", [Person(
            ("name", "Doe, Jane"),
            ("role", "Job Title <br> Program Role Leader of the Long Running Program Office"))]));

        // Act
        var rows = Lay(theme, metadata, 269);

        // Assert
        var row = rows[0];
        var items = TextsOf(row);
        Assert.True(items.Count >= 3, $"the long second line wraps: {string.Join(" | ", items.Select(item => item.Line.Text))}");
        Assert.Equal("Doe, Jane, Job Title", items[0].Line.Text);
        Assert.StartsWith("Program Role", items[1].Line.Text, StringComparison.Ordinal);
        Assert.Equal("Program Role Leader of the Long Running Program Office", string.Join(" ", items.Skip(1).Select(item => item.Line.Text)));
        Assert.All(items, item => Assert.Equal(119, item.X, 6));
        Assert.All(items, item => Assert.True(item.Line.Width <= 150 + 0.001, $"'{item.Line.Text}' is {item.Line.Width} wide"));
        for (var i = 1; i < items.Count; i++)
        {
            Assert.True(items[i].Top > items[i - 1].Top);
        }

        Assert.True(row.Height >= items[^1].Top + items[^1].Height - 0.001);
    }

    /// <summary>
    ///     Proves several breaks of one value, with an empty line between two of them: every part is a line of its own at the
    ///     x of the indent, the empty line keeps its height, and no line starts or ends with a space.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_SeveralBreaksAndAnEmptyLine_KeepEveryLineAtTheIndent()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{gap:119pt}{name}{?, {role}}\"]\n");
        var metadata = People(("author", [Person(("name", "Doe, Jane"), ("role", "Lead<br>Program Role<br><br>Office"))]));

        // Act
        var rows = Lay(theme, metadata);

        // Assert: the lines of the value are 'Doe, Jane, Lead', 'Program Role', an empty line, and 'Office'
        var row = rows[0];
        var items = row.Items.OfType<RowText>().ToList();
        Assert.Equal(["Doe, Jane, Lead", "Program Role", string.Empty, "Office"], items.Select(item => item.Line.Text).ToArray());
        Assert.All(items, item => Assert.Equal(119, item.X, 6));
        for (var i = 1; i < items.Count; i++)
        {
            Assert.Equal(items[i].Top - items[i - 1].Top, items[1].Top - items[0].Top, 6);
        }

        Assert.True(row.Height >= items[^1].Top + items[^1].Height - 0.001);
    }

    /// <summary>
    ///     Proves that a line ending of Windows (CR LF) and a lone carriage return break a line exactly like a line feed, with
    ///     no carriage return left in a line.
    /// </summary>
    [Theory]
    [InlineData("Job Title\r\nProgram Role")]
    [InlineData("Job Title\rProgram Role")]
    [InlineData("Job Title\r\nProgram Role\r\n")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_CarriageReturnLineEnding_BreaksLikeALineFeed(string role)
    {
        // Arrange
        var theme = Stacked("  rows: [\"{gap:119pt}{name}{?, {role}}\"]\n");
        var metadata = People(("author", [Person(("name", "Doe, Jane"), ("role", role))]));

        // Act
        var row = Lay(theme, metadata)[0];

        // Assert
        var items = row.Items.OfType<RowText>().ToList();
        Assert.Equal(["Doe, Jane, Job Title", "Program Role"], items.Select(item => item.Line.Text).ToArray());
        Assert.All(items, item => Assert.DoesNotContain('\r', item.Line.Text));
        Assert.All(items, item => Assert.Equal(119, item.X, 6));
    }

    /// <summary>
    ///     Proves a break in a text that is not the last one of the row, with another text and a line after it: the break is a
    ///     space (never nothing, never two spaces), the row stays one line, and the later text is untouched.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BreakInAnEarlierText_IsASpaceAndTheLaterTextFollows()
    {
        // Arrange: the role (with the break) is an earlier text; the company is the last text, after a gap
        var theme = Stacked("  rows: [\"{gap:20pt}{role}{gap:10pt}{company} {signature-line:80pt}\"]\n");

        // Act
        var rows = Lay(theme, Reproduction);

        // Assert
        Assert.Equal(2, rows.Count);
        foreach (var row in rows)
        {
            var items = TextsOf(row);
            Assert.Equal(["Job Title Program Role", "Example Co."], items.Select(item => item.Line.Text).ToArray());
            Assert.All(items, item => Assert.DoesNotContain("  ", item.Line.Text, StringComparison.Ordinal));
            Assert.Equal(items[0].Top, items[1].Top, 6);
        }
    }

    /// <summary>
    ///     Proves a break in an earlier text and another break in the last text of the same row: only the last text breaks,
    ///     hanging where it starts, and the earlier one stands as a space.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BreakInEarlierAndLastText_OnlyTheLastBreaks()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{gap:20pt}{role}{gap:10pt}{company}\"]\n");
        var metadata = People(("author", [Person(("name", "Doe, Jane"), ("role", "Job Title<br>Program Role"), ("company", "Example<br>Co."))]));

        // Act
        var row = Lay(theme, metadata)[0];

        // Assert
        var items = row.Items.OfType<RowText>().ToList();
        Assert.Equal(["Job Title Program Role", "Example", "Co."], items.Select(item => item.Line.Text).ToArray());
        Assert.Equal(items[1].X, items[2].X, 6);
        Assert.True(items[2].Top > items[1].Top);
        Assert.Equal(items[0].Top, items[1].Top, 6);
    }
}
