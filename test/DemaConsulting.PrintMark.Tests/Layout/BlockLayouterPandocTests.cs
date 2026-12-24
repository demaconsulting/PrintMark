using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Navigation;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the Pandoc constructs of <see cref="BlockLayouter"/>: the markers of fancy lists, headings without a
///     number or contents entry, and page breaks.
/// </summary>
public class BlockLayouterPandocTests
{
    /// <summary>
    ///     Lays a document out with a theme and returns the rows.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="theme">The theme; the default theme when omitted.</param>
    /// <returns>The rows.</returns>
    private static IReadOnlyList<FlowRow> Rows(Document document, Theme? theme = null) =>
        new BlockLayouter(theme ?? DefaultTheme(), FontLibrary.Default).Layout(document);

    /// <summary>
    ///     Makes a numbered list of paragraphs with the style of a list written the Pandoc way.
    /// </summary>
    /// <param name="numbering">The numbering.</param>
    /// <param name="delimiter">The delimiter.</param>
    /// <param name="start">The number of the first item.</param>
    /// <param name="items">The number of items.</param>
    /// <returns>The list.</returns>
    private static ListBlock Fancy(ListNumbering numbering, ListDelimiter delimiter, int start, int items) =>
        ListOf(true, true, Enumerable.Range(1, items).Select(i => $"Item {i}").ToArray())
            with
        { Numbering = numbering, Delimiter = delimiter, StartNumber = start };

    /// <summary>
    ///     Gets the text of the markers of the items of lists: the text lines that stand in the label of an item.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The marker texts in order.</returns>
    private static string[] Markers(IEnumerable<FlowRow> rows) =>
        rows.SelectMany(row => row.Items).OfType<RowText>().Where(text => text.Node.Kind == StructureKind.Label).Select(text => text.Line.Text).ToArray();

    /// <summary>
    ///     Lists all text lines of rows in order.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The text items.</returns>
    private static List<RowText> TextsOf(IEnumerable<FlowRow> rows) => rows.SelectMany(row => row.Items).OfType<RowText>().ToList();

    /// <summary>
    ///     Proves the text of a marker for each numbering and delimiter.
    /// </summary>
    /// <param name="numbering">The numbering.</param>
    /// <param name="delimiter">The delimiter.</param>
    /// <param name="number">The number of the item.</param>
    /// <param name="expected">The expected marker.</param>
    [Theory]
    [InlineData("Decimal", "Period", 7, "7.")]
    [InlineData("Decimal", "TwoParens", 10, "(10)")]
    [InlineData("Decimal", "OneParen", 2, "2)")]
    [InlineData("LowerAlpha", "TwoParens", 2, "(b)")]
    [InlineData("LowerAlpha", "OneParen", 4, "d)")]
    [InlineData("LowerAlpha", "Period", 26, "z.")]
    [InlineData("LowerAlpha", "Period", 27, "aa.")]
    [InlineData("LowerAlpha", "Period", 52, "az.")]
    [InlineData("UpperAlpha", "Period", 1, "A.")]
    [InlineData("UpperAlpha", "Period", 28, "AB.")]
    [InlineData("LowerRoman", "OneParen", 4, "iv)")]
    [InlineData("LowerRoman", "TwoParens", 9, "(ix)")]
    [InlineData("UpperRoman", "Period", 4, "IV.")]
    [InlineData("UpperRoman", "Period", 3999, "MMMCMXCIX.")]
    [InlineData("UpperRoman", "Period", 4000, "4000.")]
    [InlineData("LowerRoman", "Period", 0, "0.")]
    [InlineData("LowerAlpha", "Period", -3, "-3.")]
    public void BlockLayouter_FormatListMarker_Numbering_FormatsNumberAndDelimiter(string numbering, string delimiter, int number, string expected)
    {
        // Arrange
        var list = Fancy(Enum.Parse<ListNumbering>(numbering), Enum.Parse<ListDelimiter>(delimiter), 1, 1);

        // Act / Assert
        Assert.Equal(expected, BlockLayouter.FormatListMarker(list, number));
    }

    /// <summary>
    ///     Proves that a laid-out list shows the markers of its style, counted from its start.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FancyList_MarkersFormatted()
    {
        // Act
        var letters = Markers(Rows(Doc(Fancy(ListNumbering.LowerAlpha, ListDelimiter.TwoParens, 3, 3))));
        var romans = Markers(Rows(Doc(Fancy(ListNumbering.UpperRoman, ListDelimiter.Period, 1, 4))));
        var plain = Markers(Rows(Doc(ListOf(true, true, "a", "b"))));

        // Assert: an ordinary list keeps its numbers
        Assert.Equal(["(c)", "(d)", "(e)"], letters);
        Assert.Equal(["I.", "II.", "III.", "IV."], romans);
        Assert.Equal(["1.", "2."], plain);
    }

    /// <summary>
    ///     Proves that the markers are right-aligned in the indent, whose width follows the widest marker.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FancyList_WideMarkerPushesTextRight()
    {
        // Act
        var narrow = Rows(Doc(Fancy(ListNumbering.Decimal, ListDelimiter.Period, 1, 2)));
        var wide = Rows(Doc(Fancy(ListNumbering.LowerRoman, ListDelimiter.TwoParens, 6, 3)));

        // Assert: the item text starts further in for (viii); the markers end before the text
        var narrowText = narrow.SelectMany(row => row.Items).OfType<RowText>().First(text => text.Node.Kind == StructureKind.Paragraph).X;
        var wideText = wide.SelectMany(row => row.Items).OfType<RowText>().First(text => text.Node.Kind == StructureKind.Paragraph).X;
        Assert.True(wideText >= narrowText);
        var label = wide.SelectMany(row => row.Items).OfType<RowText>().First(text => text.Node.Kind == StructureKind.Label);
        Assert.True(label.X + label.Line.Width <= wideText);
    }

    /// <summary>
    ///     Proves that an unnumbered heading takes no number and does not advance the counters.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnnumberedHeading_NoNumberAndCountersDoNotAdvance()
    {
        // Arrange
        var theme = DefaultTheme() with { NumberHeadings = true };
        var document = Doc(Head(1, "A"), Head(1, "Preface") with { Numbered = false }, Head(2, "Under preface") with { Numbered = false }, Head(1, "B"), Head(2, "B one"));

        // Act
        var lines = TextsOf(Rows(document, theme)).Select(text => text.Line.Text).ToArray();

        // Assert
        Assert.Equal(["1 A", "Preface", "Under preface", "2 B", "2.1 B one"], lines);
    }

    /// <summary>
    ///     Proves that an unnumbered heading still takes its place in the outline.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnnumberedHeading_KeepsOutlineDepth()
    {
        // Arrange
        var document = Doc(Head(1, "A"), Head(2, "B") with { Numbered = false });

        // Act
        var levels = TextsOf(Rows(document)).Select(text => text.Node.OutlineLevel).ToArray();

        // Assert
        Assert.Equal([1, 2], levels);
    }

    /// <summary>
    ///     Proves that an unlisted heading is left out of the contents and stays in the bookmarks.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnlistedHeading_NotInContentsStillInBookmarks()
    {
        // Arrange: a contents part and a body with an unlisted heading
        var body = TocTestSupport.Body("# One\n\ntext\n\n# Two {.unlisted}\n\ntext\n\n# Three\n\ntext\n");

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), body]);

        // Assert: the contents list two headings, the outline all three
        var lines = TocTestSupport.TocLines(layout).Select(entry => TocTestSupport.First(entry.Line)).ToArray();
        Assert.Equal(["Contents", "One", "Three"], lines);
        Assert.Equal(["One", "Two", "Three"], layout.Outline.Select(entry => entry.Title).ToArray());
    }

    /// <summary>
    ///     Proves that a page break starts the next block on a new page.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PageBreak_StartsNewPage()
    {
        // Act
        var layout = Paginate(Doc(Para("Before"), new PageBreak(Source, 2), Para("After")));

        // Assert: one line on each of two pages
        Assert.Equal(2, layout.Pages.Count);
        Assert.Equal(["Before"], ContentLines(layout).Take(1));
        Assert.Equal("After", ContentOf(layout.Pages[1]).Single().Text);
    }

    /// <summary>
    ///     Proves that two page breaks in a row make one break and no blank page.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TwoPageBreaks_OnePage()
    {
        // Act
        var layout = Paginate(Doc(Para("Before"), new PageBreak(Source, 2), new PageBreak(Source, 3), Para("After")));

        // Assert
        Assert.Equal(2, layout.Pages.Count);
        Assert.All(layout.Pages, page => Assert.Single(ContentOf(page)));
    }

    /// <summary>
    ///     Proves that a page break at the end of the part makes no blank page.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PageBreakAtEnd_NoBlankPage()
    {
        // Act
        var layout = Paginate(Doc(Para("Only"), new PageBreak(Source, 2)));

        // Assert
        Assert.Single(layout.Pages);
    }

    /// <summary>
    ///     Proves that a page break before the first block of a document makes no blank page.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PageBreakFirstInPart_NoBlankPage()
    {
        // Act
        var layout = Paginate(Doc(new PageBreak(Source, 1), Para("First")));

        // Assert
        Assert.Single(layout.Pages);
        Assert.Equal("First", ContentOf(layout.Pages[0]).Single().Text);
    }

    /// <summary>
    ///     Proves that a page break takes no room: the rows around it are the rows without it, apart from the page flag.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PageBreak_MarksTheNextRowOnly()
    {
        // Act
        var with = Rows(Doc(Para("A"), new PageBreak(Source, 2), Para("B"), Para("C")));
        var without = Rows(Doc(Para("A"), Para("B"), Para("C")));

        // Assert: the same rows; only the one after the break starts a page
        Assert.Equal(without.Count, with.Count);
        Assert.Equal([false, true, false], with.Select(row => row.StartsPage));
        Assert.Equal(without.Select(row => row.Height), with.Select(row => row.Height));
        Assert.Equal(without.Select(row => row.GapBefore), with.Select(row => row.GapBefore));
    }

    /// <summary>
    ///     Proves that a page break inside a list item and a quotation breaks the page there.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PageBreakInsideItemAndQuote_BreaksThere()
    {
        // Act
        var listRows = Rows(Doc(new ListBlock(false, 1, true, [Item(Para("one"), new PageBreak(Source, 2), Para("two"))], Source, 1)));
        var quoteRows = Rows(Doc(Quote(Para("one"), new PageBreak(Source, 2), Para("two"))));

        // Assert
        Assert.Equal([false, true], listRows.Select(row => row.StartsPage));
        Assert.Equal([false, true], quoteRows.Select(row => row.StartsPage));
    }

    /// <summary>
    ///     Proves that a second layout of the same instance starts without the breaks of the first.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PageBreaks_DoNotLeakBetweenRuns()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        layouter.Layout(Doc(Para("A"), new PageBreak(Source, 2)));

        // Act
        var rows = layouter.Layout(Doc(Para("B"), Para("C")));

        // Assert
        Assert.All(rows, row => Assert.False(row.StartsPage));
    }
}
