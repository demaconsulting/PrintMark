namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the table part of the PandocPreprocessor unit: simple, headerless, and multiline tables in, a
///     placeholder line and a table out, and text that looks like a table left alone and reported.
/// </summary>
public class PandocPreprocessorTableTests
{
    /// <summary>
    ///     The placeholder line of the first table.
    /// </summary>
    private static readonly string FirstPlaceholder = PandocPreprocessor.TablePlaceholder(1);

    /// <summary>
    ///     Proves that a simple table with a header gives its columns, its alignment, and its rows, and that the lines of the
    ///     table become a placeholder and empty lines.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_SimpleTableWithHeader_ColumnsAlignmentsAndRows()
    {
        // Arrange: a table with a header and two rows, after a paragraph
        const string text = "Intro\n\n  Name   Qty   Note\n-------- ---- ------\nApples    12   red\nPears      3   green\n\nAfter\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: one table, three columns, the header and two rows, and nothing else changed
        var table = Assert.Single(result.Tables).Value;
        Assert.Equal(3, table.Line);
        Assert.Equal(["Name", "Qty", "Note"], table.Header!.Cells);
        Assert.Equal(["Apples", "12", "red"], table.Rows[0].Cells);
        Assert.Equal(["Pears", "3", "green"], table.Rows[1].Cells);
        Assert.Equal(5, table.Rows[0].Line);
        Assert.False(table.Multiline);
        Assert.Equal($"Intro\n\n  {FirstPlaceholder}\n\n\n\n\nAfter\n", result.Text);
        Assert.Empty(result.Problems);
    }

    /// <summary>
    ///     Proves that the alignment follows the position of the header text over the dashes, in all four ways.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_AlignmentFromHeaderPosition_AllFour()
    {
        // Arrange: header text flush right, flush left, flush with both ends, and in the middle of the dashes (8, 7, 9, and 10 dashes)
        const string text = "   Right Left    Full-wide   Center\n-------- ------- --------- ----------\n1\n";

        // Act
        var table = Assert.Single(PandocPreprocessor.Run(text).Tables).Value;

        // Assert: "Right" ends at the dashes, "Left" starts with them, "Full-wide" fills them, and "Center" has room on both sides
        Assert.Equal([ColumnAlign.Right, ColumnAlign.Left, ColumnAlign.Default, ColumnAlign.Center], table.Alignments);
    }

    /// <summary>
    ///     Proves that a headerless table takes its alignment from the first row and has no header.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_HeaderlessTable_UsesFirstRowForAlignment()
    {
        // Arrange: dash groups, two rows, a closing line
        const string text = "------- ------ ------\nleft     mid    right\n1         2     3\n------- ------ ------\n";

        // Act
        var table = Assert.Single(PandocPreprocessor.Run(text).Tables).Value;

        // Assert: no header; the first row is flush left, centered, and flush right
        Assert.Null(table.Header);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(["left", "mid", "right"], table.Rows[0].Cells);
        Assert.Equal([ColumnAlign.Left, ColumnAlign.Center, ColumnAlign.Right], table.Alignments);
        Assert.False(table.Multiline);
    }

    /// <summary>
    ///     Proves that the lines of a multiline cell are joined with a space and that the widths follow the dashes.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_MultilineTable_JoinsLinesAndKeepsRelativeWidths()
    {
        // Arrange: a multiline table with a header; the second column is three times as wide as the first
        const string text = "-----------------------\n Id   Description\n---- ------------------\n 1    First line of\n      the description\n\n 2    Short\n-----------------------\n";

        // Act
        var table = Assert.Single(PandocPreprocessor.Run(text).Tables).Value;

        // Assert
        Assert.True(table.Multiline);
        Assert.Equal(["Id", "Description"], table.Header!.Cells);
        Assert.Equal(["1", "First line of the description"], table.Rows[0].Cells);
        Assert.Equal(["2", "Short"], table.Rows[1].Cells);
        Assert.Equal(4.0 / 22, table.Widths[0], 6);
        Assert.Equal(18.0 / 22, table.Widths[1], 6);
    }

    /// <summary>
    ///     Proves that a multiline table without a header is read, with rows that span lines.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_MultilineTableWithoutHeader()
    {
        // Arrange
        const string text = "---- ----------\n 1   one\n     more\n\n 2   two\n---- ----------\n";

        // Act
        var table = Assert.Single(PandocPreprocessor.Run(text).Tables).Value;

        // Assert
        Assert.Null(table.Header);
        Assert.True(table.Multiline);
        Assert.Equal(["1", "one more"], table.Rows[0].Cells);
        Assert.Equal(["2", "two"], table.Rows[1].Cells);
    }

    /// <summary>
    ///     Proves that an empty cell is empty and that the last column keeps text that is longer than its dashes.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_EmptyCell_IsEmpty_AndLastColumnLongerThanDashes_IsKept()
    {
        // Arrange: the first row has no value in the middle column and a long text in the last one
        const string text = "  A     B    C\n----- ---- ---\nx          a text that goes far past the dashes\n";

        // Act
        var table = Assert.Single(PandocPreprocessor.Run(text).Tables).Value;

        // Assert
        Assert.Equal(["x", string.Empty, "a text that goes far past the dashes"], table.Rows[0].Cells);
    }

    /// <summary>
    ///     Proves that a single group of dashes under a line is a heading and a line of single dashes is a rule: neither is a
    ///     table, and nothing is reported.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("Heading\n-------\n\nBody\n")]
    [InlineData("Heading\n- - -\n\nBody\n")]
    [InlineData("Text\n\n---\n\nMore text\n")]
    [InlineData("Text\n\n- - -\n\nMore text\n")]
    [InlineData("Text\n\n---\n\nMiddle text\n\n---\n")]
    [InlineData("Text\n\n---\nHeading line\n---\n\nBody\n")]
    public void PandocPreprocessor_Run_SingleDashGroupAndRules_AreNotATable(string text)
    {
        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: the text is untouched and nothing is reported
        Assert.Equal(text, result.Text);
        Assert.Empty(result.Tables);
        Assert.Empty(result.Problems);
    }

    /// <summary>
    ///     Proves that a table inside a code fence, an indented code block, a comment, or front matter is not touched.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_TableInsideFenceOrIndentedCode_IsUntouched()
    {
        // Arrange: the same table in a fence, in a tilde fence, in a comment, in front matter, and indented as code
        const string table = "  A     B\n----- ----\n x     y\n";
        var text = $"---\ntitle: x\nnote: |\n{table}---\n\n```\n{table}```\n\n~~~text\n{table}~~~\n\n<!--\n{table}-->\n\n    code\n\n        A     B\n        ----- ----\n         x     y\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert
        Assert.Equal(text, result.Text);
        Assert.Empty(result.Tables);
        Assert.Empty(result.Problems);
    }

    /// <summary>
    ///     Proves that a table inside a list item is found, with the indent of the placeholder kept.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_TableInsideListItem_IsRecognized()
    {
        // Arrange: a table that belongs to the item (indented by its text column)
        const string text = "- item\n\n  A    B\n  --- ---\n  1    2\n\nafter\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert
        var table = Assert.Single(result.Tables).Value;
        Assert.Equal(["A", "B"], table.Header!.Cells);
        Assert.Equal(["1", "2"], table.Rows[0].Cells);
        Assert.Equal($"- item\n\n  {FirstPlaceholder}\n\n\n\nafter\n", result.Text);
    }

    /// <summary>
    ///     Proves that every line after a table is where it was, whichever line break the text uses.
    /// </summary>
    /// <param name="lineBreak">The line break.</param>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void PandocPreprocessor_Run_LineNumbersAfterTable_Unchanged(string lineBreak)
    {
        // Arrange: a table of five lines between two paragraphs
        var text = string.Join(lineBreak, "one", string.Empty, "  A    B", "----- ----", "  1    2", "  3    4", string.Empty, "two", string.Empty);

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: the same number of lines, and the paragraph after the table is on its old line
        Assert.Single(result.Tables);
        var before = text.Split(lineBreak);
        var after = result.Text.Split(lineBreak);
        Assert.Equal(before.Length, after.Length);
        Assert.Equal("two", after[7]);
        Assert.Equal("two", before[7]);
        Assert.Equal("  " + FirstPlaceholder, after[2]);
        Assert.All(after[3..6], line => Assert.Equal(string.Empty, line));
    }

    /// <summary>
    ///     Proves that two tables get their own placeholders and that every table-like text that fits no form is left alone
    ///     and reported with its line.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The expected line of the problem.</param>
    [Theory]
    [InlineData("Para\n\n  A    B\n----- ----\n\nnext\n", 3)]
    [InlineData("---- ----\n a    b\n c    d\n\n", 1)]
    [InlineData("-------------\n A     B\n----- ------\n 1     2\n\n 3     4\n", 1)]
    [InlineData("Para\n\n  A    B\n----- ----\nlonger   x\n", 3)]
    [InlineData("---- ----\n\n", 1)]
    public void PandocPreprocessor_Run_TableLikeTextWithoutForm_IsReportedAndLeftAlone(string text, int line)
    {
        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: nothing was replaced and the problem names the first line
        Assert.Equal(text, result.Text);
        Assert.Empty(result.Tables);
        var problem = Assert.Single(result.Problems);
        Assert.Equal(line, problem.Line);
        Assert.False(string.IsNullOrWhiteSpace(problem.Reason));
    }

    /// <summary>
    ///     Proves that several tables are numbered in order.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_TwoTables_GetTheirOwnPlaceholders()
    {
        // Arrange
        const string text = "  A    B\n----- ----\n  1    2\n\nbetween\n\n  C    D\n----- ----\n  3    4\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert
        Assert.Equal([1, 2], result.Tables.Keys.Order());
        Assert.Equal(["A", "B"], result.Tables[1].Header!.Cells);
        Assert.Equal(["C", "D"], result.Tables[2].Header!.Cells);
        Assert.StartsWith("  " + PandocPreprocessor.TablePlaceholder(1), result.Text, StringComparison.Ordinal);
        Assert.Contains(PandocPreprocessor.TablePlaceholder(2), result.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a table needs a blank line before it, so that text that goes on into dashes is not a table.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_TableWithoutBlankLineBefore_IsNotRecognized()
    {
        // Arrange: the header line is the second line of a paragraph
        const string text = "Some words\n  A    B\n----- ----\n  1    2\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert
        Assert.Equal(text, result.Text);
        Assert.Empty(result.Tables);
    }

    /// <summary>
    ///     Proves that a tab in a row counts as the tab stop it moves to.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_TabInRow_IsExpandedToTabStops()
    {
        // Arrange: the second row starts with a tab, which is four columns
        const string text = "  A     B\n------- ----\n\tx    y\n";

        // Act
        var table = Assert.Single(PandocPreprocessor.Run(text).Tables).Value;

        // Assert: the tab takes the text to column four, which is still the first column
        Assert.Equal(["x", "y"], table.Rows[0].Cells);
    }

    /// <summary>
    ///     Proves that the same text always gives the same result.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_Tables_SameInput_SameOutput()
    {
        // Arrange
        const string text = "x\n\n  A    B\n----- ----\n  1    2\n\n---- ----\n a    b\n---- ----\n";

        // Act
        var first = PandocPreprocessor.Run(text);
        var second = PandocPreprocessor.Run(text);

        // Assert
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(first.Tables.Keys, second.Tables.Keys);
        Assert.Equal(first.Tables[1].Rows[0].Cells, second.Tables[1].Rows[0].Cells);
        Assert.Equal(first.Tables[2].Alignments, second.Tables[2].Alignments);
    }

    /// <summary>
    ///     Proves that text that is made of the placeholder characters alone does not read as a table placeholder.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it reads as a placeholder.</param>
    [Theory]
    [InlineData("\uE000PMTABLE:12\uE000", true)]
    [InlineData("PMTABLE:12", false)]
    [InlineData("\uE000PMTABLE:x\uE000", false)]
    [InlineData("\uE000PMTABLE:\uE000", false)]
    [InlineData("", false)]
    public void PandocPreprocessor_TryReadTablePlaceholder_OnlyThePlaceholderForm(string text, bool expected)
    {
        // Act and assert
        Assert.Equal(expected, PandocPreprocessor.TryReadTablePlaceholder(text, out var number));
        Assert.Equal(expected ? 12 : 0, number);
    }
}
