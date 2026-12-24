using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the parts of <see cref="BlockLayouter"/> that set definition lists, the boxes of task lists, and
///     superscript and subscript: where the terms and definitions stand, the structure elements they belong to, and the
///     size and rise of the script runs.
/// </summary>
public class BlockLayouterDefinitionTests
{
    /// <summary>
    ///     Lays out Markdown text with a theme.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The rows in reading order.</returns>
    private static List<FlowRow> Rows(string markdown, Theme? theme = null) =>
        [.. new BlockLayouter(theme ?? LayoutTestSupport.DefaultTheme(), FontLibrary.Default).Layout(TableTestSupport.Parse(markdown).Document)];

    /// <summary>
    ///     Gets the lines of text of the rows.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The text items in reading order.</returns>
    private static List<RowText> Texts(IEnumerable<FlowRow> rows) => [.. rows.SelectMany(row => row.Items).OfType<RowText>()];

    /// <summary>
    ///     Finds the text item that holds a text.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="text">The text of the line.</param>
    /// <returns>The item.</returns>
    private static RowText Find(IEnumerable<FlowRow> rows, string text) => Texts(rows).Single(item => item.Line.Text == text);

    /// <summary>
    ///     Gets the kinds of the structure elements from the element of an item up to the root, innermost first.
    /// </summary>
    /// <param name="item">The text item.</param>
    /// <returns>The kinds.</returns>
    private static List<StructureKind> Chain(RowText item)
    {
        var kinds = new List<StructureKind>();
        for (var node = item.Node; node is not null; node = node.Parent)
        {
            kinds.Add(node.Kind);
        }

        return kinds;
    }

    /// <summary>
    ///     Proves that a term stands at the left edge in bold and its definition is indented below it, by the indent of the style.
    /// </summary>
    [Fact]
    public void BlockLayouter_DefinitionList_TermAndDefinition_TermBoldAndDefinitionIndented()
    {
        // Act
        var rows = Rows("Term\n: The definition.\n");
        var term = Find(rows, "Term");
        var definition = Find(rows, "The definition.");

        // Assert
        Assert.Equal(0, term.X);
        Assert.True(term.Line.Segments[0].Style.Face.Bold);
        Assert.Equal(DefinitionStyle.Default.Indent, definition.X);
        Assert.False(definition.Line.Segments[0].Style.Face.Bold);
        Assert.True(rows.Single(row => row.Items.Contains(term)).KeepWithNext);
    }

    /// <summary>
    ///     Proves that the structure of a definition list is a list with one item for each definition: the term is the
    ///     label of the first item and each definition is the body of an item, so no item holds two bodies.
    /// </summary>
    [Fact]
    public void BlockLayouter_DefinitionList_Structure_IsListItemsWithLabelAndBody()
    {
        // Act
        var rows = Rows("Term\n: First.\n: Second.\n\nOther\n: Third.\n");
        var term = Find(rows, "Term");
        var first = Find(rows, "First.");
        var second = Find(rows, "Second.");
        var third = Find(rows, "Third.");

        // Assert: label, body (with the paragraph of the definition inside), and item structure
        Assert.Equal([StructureKind.Label, StructureKind.ListItem, StructureKind.List], Chain(term));
        Assert.Equal([StructureKind.Paragraph, StructureKind.ListBody, StructureKind.ListItem, StructureKind.List], Chain(first));
        Assert.Equal([StructureKind.Paragraph, StructureKind.ListBody, StructureKind.ListItem, StructureKind.List], Chain(second));
        var firstItem = first.Node.Parent!.Parent;
        var secondItem = second.Node.Parent!.Parent;
        Assert.Same(term.Node.Parent, firstItem);
        Assert.NotSame(firstItem, secondItem);
        Assert.Same(firstItem!.Parent, third.Node.Parent!.Parent!.Parent);
        Assert.Equal(StructureKind.Label, Chain(Find(rows, "Other"))[0]);
    }

    /// <summary>
    ///     Proves that several terms share their definitions and each is a line of the label, without extra space between them.
    /// </summary>
    [Fact]
    public void BlockLayouter_DefinitionList_SeveralTerms_ShareTheLabelOfTheFirstItem()
    {
        // Act
        var rows = Rows("Alpha\nBeta\n: Shared.\n");
        var alpha = Find(rows, "Alpha");
        var beta = Find(rows, "Beta");

        // Assert
        Assert.Same(alpha.Node, beta.Node);
        var betaRow = rows.Single(row => row.Items.Contains(beta));
        Assert.Equal(0, betaRow.GapBefore);
    }

    /// <summary>
    ///     Proves that the spacing keys of the style take effect: the gap between a term and its definition, and the
    ///     space between two entries.
    /// </summary>
    [Fact]
    public void BlockLayouter_DefinitionList_ThemeSpacing_SetsTheGapsAndTheIndent()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  definitions: {indent: 40, term-gap: 5, item-spacing: 13}\n", out var diagnostics);

        // Act
        var rows = Rows("One\n: First.\n\nTwo\n: Second.\n", theme);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(40, Find(rows, "First.").X);
        Assert.Equal(5, rows.Single(row => row.Items.Contains(Find(rows, "First."))).GapBefore);
        Assert.Equal(13, rows.Single(row => row.Items.Contains(Find(rows, "Two"))).GapBefore);
    }

    /// <summary>
    ///     Proves that a definition of several blocks keeps the spacing of its paragraphs, and that a definition that
    ///     holds a list lays the list out inside the indent.
    /// </summary>
    [Fact]
    public void BlockLayouter_DefinitionList_DefinitionOfSeveralBlocks_KeepsParagraphSpacing()
    {
        // Act
        var rows = Rows("Term\n: First paragraph.\n\n    Second paragraph.\n\n    - nested item\n");
        var first = rows.Single(row => row.Items.Contains(Find(rows, "First paragraph.")));
        var second = rows.Single(row => row.Items.Contains(Find(rows, "Second paragraph.")));

        // Assert
        Assert.True(second.GapBefore >= LayoutTestSupport.DefaultTheme().Body.SpaceAfter);
        Assert.Equal(DefinitionStyle.Default.Indent, Find(rows, "Second paragraph.").X);
        Assert.Contains(Texts(rows), item => item.Line.Text == "nested item" && item.X > DefinitionStyle.Default.Indent);
        Assert.NotNull(first);
    }

    /// <summary>
    ///     Proves that the terms follow the term style of the theme and that a key that the term map leaves out keeps the
    ///     bold body text.
    /// </summary>
    [Fact]
    public void BlockLayouter_DefinitionList_TermStyle_FollowsTheThemeAndKeepsWhatItLeavesOut()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  definitions:\n    term: {size: 14, italic: true}\n", out var diagnostics);

        // Act
        var term = Find(Rows("Term\n: Text.\n", theme), "Term").Line.Segments[0].Style;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(14, term.Size);
        Assert.True(term.Face.Italic);
        Assert.True(term.Face.Bold);
    }

    /// <summary>
    ///     Proves that a task item shows its box in place of the bullet, that the open and the done box differ, and that
    ///     an ordinary item of the same list keeps its bullet.
    /// </summary>
    [Fact]
    public void BlockLayouter_TaskList_Items_ShowBoxesInPlaceOfBullets()
    {
        // Act
        var rows = Rows("- [ ] open\n- [x] done\n- plain\n");
        var markers = Texts(rows).Where(item => item.Node.Kind == StructureKind.Label).Select(item => item.Line.Text).ToList();

        // Assert
        Assert.Equal(["\u2610", "\u2611", "\u2022"], markers);
    }

    /// <summary>
    ///     Proves that the boxes and their color come from the list style of the theme.
    /// </summary>
    [Fact]
    public void BlockLayouter_TaskList_ThemeBoxesAndColor_AreUsed()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  list: {task-unchecked: \"[ ]\", task-checked: \"[x]\", task-color: \"#AA0000\"}\n", out var diagnostics);

        // Act
        var rows = Rows("- [ ] open\n- [x] done\n- plain\n", theme);
        var labels = Texts(rows).Where(item => item.Node.Kind == StructureKind.Label).ToList();

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["[ ]", "[x]", "\u2022"], labels.Select(item => item.Line.Text));
        Assert.Equal(Rgb.FromHex("#AA0000"), labels[0].Line.Segments[0].Style.Color);
        Assert.NotEqual(Rgb.FromHex("#AA0000"), labels[2].Line.Segments[0].Style.Color);
    }

    /// <summary>
    ///     Proves that the box of a task is drawn by a face that has it: the width of the marker is measured and the text
    ///     of the item stays right of it.
    /// </summary>
    [Fact]
    public void BlockLayouter_TaskList_BoxWiderThanABullet_ContentStaysRightOfTheBox()
    {
        // Act
        var rows = Rows("- [x] done\n");
        var box = Texts(rows).Single(item => item.Node.Kind == StructureKind.Label);
        var content = Find(rows, "done");

        // Assert
        Assert.True(box.X + box.Line.Width < content.X);
    }

    /// <summary>
    ///     Proves that a superscript is smaller and raised and a subscript is smaller and lowered, by the factors of the
    ///     typography, and that the text around them is untouched.
    /// </summary>
    [Fact]
    public void BlockLayouter_Scripts_SuperscriptAndSubscript_AreSmallerAndShifted()
    {
        // Act
        var line = Find(Rows("x^2^ and H~2~O"), "x2 and H2O").Line;
        var styles = line.Segments.Select(segment => segment.Style).ToList();

        // Assert: x, 2 (raised), " and H", 2 (lowered), O
        Assert.Equal(5, styles.Count);
        var body = styles[0];
        Assert.Equal(0, body.Rise);
        Assert.Equal(body.Size * Typography.DefaultScriptScale, styles[1].Size, 6);
        Assert.Equal(body.Size * Typography.DefaultSuperscriptRise, styles[1].Rise, 6);
        Assert.Equal(body.Size * Typography.DefaultScriptScale, styles[3].Size, 6);
        Assert.Equal(-body.Size * Typography.DefaultSubscriptDrop, styles[3].Rise, 6);
        Assert.Equal(0, styles[4].Rise);
    }

    /// <summary>
    ///     Proves that the typography keys change the size, the rise, and the drop, and that a rise and a drop of the theme apply to the runs.
    /// </summary>
    [Fact]
    public void BlockLayouter_Scripts_ThemeTypography_ChangesScaleRiseAndDrop()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("typography: {script-scale: 0.5, superscript-rise: 0.5, subscript-drop: 0.25}\n", out var diagnostics);

        // Act
        var styles = Find(Rows("a^b^ c~d~", theme), "ab cd").Line.Segments.Select(segment => segment.Style).ToList();

        // Assert
        Assert.Empty(diagnostics);
        var body = styles[0];
        Assert.Contains(styles, s => Math.Abs(s.Size - (body.Size * 0.5)) < 1e-9 && Math.Abs(s.Rise - (body.Size * 0.5)) < 1e-9);
        Assert.Contains(styles, s => Math.Abs(s.Size - (body.Size * 0.5)) < 1e-9 && Math.Abs(s.Rise + (body.Size * 0.25)) < 1e-9);
    }

    /// <summary>
    ///     Proves that a raised run never merges with plain text of the same face, so that the renderer can set the rise for
    ///     exactly that run.
    /// </summary>
    [Fact]
    public void BlockLayouter_Scripts_RaisedRun_IsASegmentOfItsOwn()
    {
        // Act
        var segments = Find(Rows("m^2^"), "m2").Line.Segments;

        // Assert
        Assert.Equal(["m", "2"], segments.Select(segment => segment.Text));
    }
}
