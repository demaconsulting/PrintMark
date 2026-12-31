using System.Text.RegularExpressions;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="BlockLayouter"/>: how each kind of block becomes rows (positions inside the content
///     area, styles, spacing, structure elements, and the rules for page breaks). The line breaker, theme, and fonts
///     are documented dependencies and are used for real.
/// </summary>
public class BlockLayouterTests
{
    /// <summary>
    ///     A block kind that layout does not know, to prove that it is skipped and reported.
    /// </summary>
    /// <param name="SourceName">Name of the source.</param>
    /// <param name="Line">Line of the block.</param>
    private sealed record UnknownBlock(string SourceName, int Line) : Block(SourceName, Line);

    /// <summary>
    ///     Lays a document out with the default theme and returns the rows.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="theme">The theme; the default theme when omitted.</param>
    /// <returns>The rows.</returns>
    private static IReadOnlyList<FlowRow> Rows(Document document, Theme? theme = null) =>
        new BlockLayouter(theme ?? DefaultTheme(), FontLibrary.Default).Layout(document);

    /// <summary>
    ///     Lists all text lines of rows in order.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The text items.</returns>
    private static List<RowText> TextsOf(IEnumerable<FlowRow> rows) => rows.SelectMany(row => row.Items).OfType<RowText>().ToList();

    /// <summary>
    ///     Proves that a paragraph becomes one row per line, each as wide as the line, in the body style, in the content
    ///     area, with the line count recorded for widow and orphan control.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Paragraph_BecomesRowsOfBodyLinesInsideContentWidth()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var rows = Rows(Doc(Para(Words(80))), theme);

        // Assert
        var texts = TextsOf(rows);
        Assert.True(rows.Count > 3);
        Assert.Equal(rows.Count, texts.Count);
        Assert.All(rows, row => Assert.Equal(theme.Body.Text.Size * theme.Body.Text.LineHeight, row.Height, 6));
        Assert.All(texts, text => Assert.True(text.Line.Width <= theme.Page.ContentWidth + 0.001));
        Assert.All(texts, text => Assert.Equal(0, text.X));
        Assert.All(texts, text => Assert.Equal(StructureKind.Paragraph, text.Node.Kind));
        Assert.All(texts, text => Assert.Equal("Liberation Sans", text.Line.Segments[0].Style.Face.Family));
        Assert.All(rows, row => Assert.False(row.KeepWithNext));
        Assert.Equal(Enumerable.Range(0, rows.Count), rows.Select(row => row.GroupLine));
        Assert.All(rows, row => Assert.Equal(rows.Count, row.GroupLineCount));
        Assert.Single(texts.Select(text => text.Node).Distinct());
    }

    /// <summary>
    ///     Proves that the baseline of a line is inside its line box, below the middle (glyphs sit on the baseline).
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Paragraph_BaselineLiesInsideLineBox()
    {
        // Act
        var text = TextsOf(Rows(Doc(Para("Hello")))).Single();

        // Assert
        Assert.InRange(text.Baseline, text.Height / 2, text.Height);
    }

    /// <summary>
    ///     Proves that centered, right-aligned, and justified body text is placed as the alignment says.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Alignment_CenterRightAndJustifyPlaceLines()
    {
        // Arrange
        var theme = DefaultTheme();
        var width = theme.Page.ContentWidth;
        var document = Doc(Para(Words(40)));

        // Act
        var centered = TextsOf(Rows(document, theme with { Body = theme.Body with { Alignment = TextAlignment.Center } }));
        var right = TextsOf(Rows(document, theme with { Body = theme.Body with { Alignment = TextAlignment.Right } }));
        var justified = TextsOf(Rows(document, theme with { Body = theme.Body with { Alignment = TextAlignment.Justify } }));

        // Assert: the offsets follow the line widths; justified lines fill the width except the last
        Assert.All(centered, text => Assert.Equal((width - text.Line.Width) / 2, text.X, 6));
        Assert.All(right, text => Assert.Equal(width - text.Line.Width, text.X, 6));
        Assert.All(justified.SkipLast(1), text => Assert.Equal(width, text.Line.JustifiedWidth, 3));
        Assert.Equal(0, justified[^1].Line.ExtraSpace);
    }

    /// <summary>
    ///     Proves that headings use the style of their level (size and bold face), are tagged with the written level,
    ///     and keep with the next block.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Headings_UseLevelStyleAndKeepWithNext()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var rows = Rows(Doc(Head(1, "One"), Head(3, "Three"), Head(6, "Six")), theme);

        // Assert
        var texts = TextsOf(rows);
        Assert.Equal([1, 3, 6], texts.Select(text => text.Node.HeadingLevel).ToArray());
        Assert.Equal([1, 2, 3], texts.Select(text => text.Node.OutlineLevel).ToArray());
        Assert.All(texts, text => Assert.Equal(StructureKind.Heading, text.Node.Kind));
        Assert.Equal(
            [theme.GetHeading(1).Text.Size, theme.GetHeading(3).Text.Size, theme.GetHeading(6).Text.Size],
            texts.Select(text => text.Line.Segments[0].Style.Size).ToArray());
        Assert.All(texts, text => Assert.True(text.Line.Segments[0].Style.Face.Bold));
        Assert.All(rows, row => Assert.True(row.KeepWithNext));
    }

    /// <summary>
    ///     Proves that a heading with several lines keeps all its lines together and with the next block.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LongHeading_AllLinesKeepWithNext()
    {
        // Act
        var rows = Rows(Doc(Head(1, Words(30)), Para("Text")));

        // Assert: every heading row (all rows but the paragraph) asks to stay with the next one
        Assert.True(rows.Count > 2);
        Assert.All(rows.Take(rows.Count - 1), row => Assert.True(row.KeepWithNext));
        Assert.False(rows[^1].KeepWithNext);
    }

    /// <summary>
    ///     Proves that headings are numbered by the outline: levels count up, restart below a higher level, and a
    ///     skipped level counts as the next level down.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NumberedHeadings_PrefixSectionNumbers()
    {
        // Arrange: the second heading skips from level 1 to level 3; the first heading of the document is level 2
        var theme = DefaultTheme() with { NumberHeadings = true };
        var document = Doc(Head(2, "A"), Head(2, "B"), Head(4, "C"), Head(1, "D"), Head(2, "E"), Head(2, "F"), Head(3, "G"));

        // Act
        var lines = TextsOf(Rows(document, theme)).Select(text => text.Line.Text).ToArray();

        // Assert: the first heading is depth 1 whatever its level; a skipped level is the next depth
        Assert.Equal(["1 A", "2 B", "2.1 C", "3 D", "3.1 E", "3.2 F", "3.2.1 G"], lines);
    }

    /// <summary>
    ///     Proves that the outline level of a heading never skips a level: the first heading is at the top whatever its
    ///     written level, equal levels are siblings, and a deeper level is one level below.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Headings_OutlineLevelsNeverSkipALevel()
    {
        // Arrange: the document starts at level 2 and later jumps from level 2 to level 5
        var document = Doc(Head(2, "A"), Head(2, "B"), Head(5, "C"), Head(1, "D"), Head(6, "E"));

        // Act
        var levels = TextsOf(Rows(document)).Select(text => text.Node.OutlineLevel).ToArray();

        // Assert
        Assert.Equal([1, 1, 2, 1, 2], levels);
    }

    /// <summary>
    ///     Proves that without the numbering option headings carry no number.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingsWithoutNumbering_HaveNoNumber()
    {
        // Act
        var lines = TextsOf(Rows(Doc(Head(1, "Alpha"), Head(2, "Beta")))).Select(text => text.Line.Text).ToArray();

        // Assert
        Assert.Equal(["Alpha", "Beta"], lines);
    }

    /// <summary>
    ///     Proves that inline formatting selects the matching faces, size, decorations, colors, and link element, and
    ///     that the text of the paragraph is kept.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineFormatting_SelectsMatchingStyles()
    {
        // Arrange
        var theme = DefaultTheme();
        var paragraph = ParaOf(
            new TextRun("plain "),
            new Emphasis([new TextRun("italic")]),
            new TextRun(" "),
            new Strong([new TextRun("bold")]),
            new TextRun(" "),
            new Strikethrough([new TextRun("struck")]),
            new TextRun(" "),
            new CodeSpan("code"),
            new TextRun(" "),
            new Link("https://example.com/", [new TextRun("link")]));

        // Act
        var text = TextsOf(Rows(Doc(paragraph), theme)).Single();

        // Assert
        RunStyle StyleOf(string word) => text.Line.Segments.Single(segment => segment.Text.Contains(word, StringComparison.Ordinal)).Style;
        Assert.Equal("plain italic bold struck code link", text.Line.Text);
        Assert.True(StyleOf("italic").Face.Italic);
        Assert.False(StyleOf("italic").Face.Bold);
        Assert.True(StyleOf("bold").Face.Bold);
        Assert.True(StyleOf("struck").Strikethrough);
        Assert.Equal("Liberation Mono", StyleOf("code").Face.Family);
        Assert.Equal(theme.Body.Text.Size * theme.InlineCode.SizeScale, StyleOf("code").Size, 6);
        Assert.Equal(theme.Link.Color, StyleOf("link").Color);
        Assert.True(StyleOf("link").Underline);
        Assert.Equal("https://example.com/", StyleOf("link").Link?.Uri);
        Assert.Equal(StructureKind.Link, StyleOf("link").Link?.Kind);
        Assert.Same(text.Node, StyleOf("link").Link?.Parent);
        Assert.Null(StyleOf("plain").Link);
    }

    /// <summary>
    ///     Proves that emphasis inside bold text gives the bold italic face, and emphasis inside emphasis turns back to
    ///     upright.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NestedEmphasis_CombinesAndTogglesSlant()
    {
        // Arrange
        var paragraph = ParaOf(
            new Strong([new Emphasis([new TextRun("both")])]),
            new TextRun(" "),
            new Emphasis([new TextRun("a"), new Emphasis([new TextRun("b")])]));

        // Act
        var segments = TextsOf(Rows(Doc(paragraph))).Single().Line.Segments;

        // Assert
        var both = segments.Single(segment => segment.Text == "both").Style.Face;
        Assert.True(both.Bold && both.Italic);
        Assert.True(segments.First(segment => segment.Text == "a").Style.Face.Italic);
        Assert.False(segments.First(segment => segment.Text == "b").Style.Face.Italic);
    }

    /// <summary>
    ///     Proves that a soft break is a space and a hard break ends the line.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_SoftAndHardBreaks_JoinOrSplitLines()
    {
        // Arrange
        var paragraph = ParaOf(new TextRun("one"), new SoftBreak(), new TextRun("two"), new HardBreak(), new TextRun("three"));

        // Act
        var lines = TextsOf(Rows(Doc(paragraph))).Select(text => text.Line.Text).ToArray();

        // Assert
        Assert.Equal(["one two", "three"], lines);
    }

    /// <summary>
    ///     Proves that a bulleted list has a bullet marker for each item, right-aligned next to the content, with the
    ///     content indented by the list indent, and a structure of list, item, label, and body.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_BulletList_MarkersBesideIndentedContent()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var rows = Rows(Doc(ListOf(false, true, "first", "second")), theme);

        // Assert
        var texts = TextsOf(rows);
        var markers = texts.Where(text => text.Node.Kind == StructureKind.Label).ToList();
        var contents = texts.Where(text => text.Node.Kind == StructureKind.Paragraph).ToList();
        Assert.Equal(["\u2022", "\u2022"], markers.Select(marker => marker.Line.Text).ToArray());
        Assert.Equal(["first", "second"], contents.Select(content => content.Line.Text).ToArray());
        Assert.All(contents, content => Assert.Equal(theme.List.Indent, content.X, 6));
        Assert.All(markers, marker => Assert.Equal(theme.List.Indent - 4, marker.X + marker.Line.Width, 6));
        for (var i = 0; i < 2; i++)
        {
            // The marker shares the baseline of the first line of its item and is read before it
            Assert.Equal(contents[i].Top + contents[i].Baseline, markers[i].Top + markers[i].Baseline, 6);
            Assert.Same(markers[i].Node.Parent, contents[i].Node.Parent!.Parent);
            Assert.Equal(StructureKind.ListItem, markers[i].Node.Parent!.Kind);
            Assert.Equal(StructureKind.ListBody, contents[i].Node.Parent!.Kind);
            Assert.Equal(StructureKind.List, markers[i].Node.Parent!.Parent!.Kind);
        }

        Assert.Same(markers[0].Node.Parent!.Parent, markers[1].Node.Parent!.Parent);
        Assert.Equal(2, rows.Count);
        Assert.Equal(markers[0], rows[0].Items[0]);
    }

    /// <summary>
    ///     Proves that a numbered list counts from its start number and that a wide marker widens the indent so that
    ///     the marker never touches the text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NumberedList_CountsFromStartAndWidensIndentForWideMarkers()
    {
        // Arrange: numbers 98 to 100 need wider markers than the default indent allows
        var theme = DefaultTheme();
        var list = new ListBlock(true, 98, true, [Item(Para("a")), Item(Para("b")), Item(Para("c"))], Source, 1);

        // Act
        var texts = TextsOf(Rows(Doc(list), theme));

        // Assert
        var markers = texts.Where(text => text.Node.Kind == StructureKind.Label).ToList();
        var contents = texts.Where(text => text.Node.Kind == StructureKind.Paragraph).ToList();
        Assert.Equal(["98.", "99.", "100."], markers.Select(marker => marker.Line.Text).ToArray());
        Assert.All(contents, content => Assert.True(content.X > theme.List.Indent));
        Assert.All(markers, marker => Assert.True(marker.X + marker.Line.Width < contents[0].X));
        Assert.All(markers, marker => Assert.Equal(contents[0].X - 4, marker.X + marker.Line.Width, 6));
        Assert.All(markers, marker => Assert.True(marker.X >= 0));
    }

    /// <summary>
    ///     Proves that nested lists are indented one more level, use the next bullet, and that the nested items belong
    ///     to the structure of the item that holds them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NestedList_IndentsAndUsesNextBullet()
    {
        // Arrange
        var theme = DefaultTheme();
        var nested = ListOf(false, true, "inner");
        var outer = new ListBlock(false, 1, true, [Item(Para("outer"), nested)], Source, 1);

        // Act
        var texts = TextsOf(Rows(Doc(outer), theme));

        // Assert
        var inner = texts.Single(text => text.Line.Text == "inner");
        var outerText = texts.Single(text => text.Line.Text == "outer");
        var markers = texts.Where(text => text.Node.Kind == StructureKind.Label).Select(text => text.Line.Text).ToArray();
        Assert.Equal(["\u2022", "\u25E6"], markers);
        Assert.Equal(theme.List.Indent * 2, inner.X, 6);
        Assert.Equal(theme.List.Indent, outerText.X, 6);
        Assert.Equal(StructureKind.ListBody, inner.Node.Parent!.Parent!.Parent!.Parent!.Kind);
    }

    /// <summary>
    ///     Proves that tight lists use the compact spacing between items and loose lists use the loose spacing.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TightAndLooseLists_SpaceItemsDifferently()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var tight = Rows(Doc(ListOf(false, true, "a", "b")), theme);
        var loose = Rows(Doc(ListOf(false, false, "a", "b")), theme);

        // Assert: the gap before the second item is the list's item spacing
        Assert.Equal(theme.List.TightItemSpacing, tight[1].GapBefore, 6);
        Assert.Equal(theme.List.LooseItemSpacing, loose[1].GapBefore, 6);
    }

    /// <summary>
    ///     Proves that an item without content still shows its marker, on a row of its own.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_EmptyListItem_StillShowsMarker()
    {
        // Arrange
        var list = new ListBlock(false, 1, true, [Item()], Source, 1);

        // Act
        var rows = Rows(Doc(list));

        // Assert
        var marker = Assert.Single(TextsOf(rows));
        Assert.Equal("\u2022", marker.Line.Text);
        Assert.Equal(StructureKind.Label, marker.Node.Kind);
    }

    /// <summary>
    ///     Proves that a quotation is indented, has a bar on every row that joins the rows, and uses the quotation text
    ///     color; and that nested quotations indent further with their own bars.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_BlockQuote_IndentsWithJoinedBarAndColor()
    {
        // Arrange
        var theme = DefaultTheme();
        var quote = Quote(Para(Words(60)), Para("second"), Quote(Para("nested")));

        // Act
        var rows = Rows(Doc(quote), theme);

        // Assert: text is indented and colored
        var texts = TextsOf(rows);
        var first = texts.First(text => text.Line.Text != "nested" && text.Line.Text != "second");
        Assert.Equal(theme.Quote.Indent, first.X, 6);
        Assert.Equal(theme.Quote.TextColor, first.Line.Segments[0].Style.Color);
        Assert.Equal(theme.Quote.Indent * 2, texts.Single(text => text.Line.Text == "nested").X, 6);

        // Assert: every row has the outer bar; only the first row does not join the row above
        var bars = rows.Select(row => row.Items.OfType<RowFill>().First()).ToList();
        Assert.All(bars, bar => Assert.Equal(0, bar.X));
        Assert.All(bars, bar => Assert.Equal(theme.Quote.BarWidth, bar.Width));
        Assert.All(bars, bar => Assert.Equal(theme.Quote.BarColor, bar.Color));
        Assert.False(bars[0].JoinsPrevious);
        Assert.All(bars.Skip(1), bar => Assert.True(bar.JoinsPrevious));

        // Assert: the nested quotation has a second bar, indented by one level
        var nestedRow = rows.Single(row => row.Items.OfType<RowText>().Any(text => text.Line.Text == "nested"));
        Assert.Equal([0, theme.Quote.Indent], nestedRow.Items.OfType<RowFill>().Select(bar => bar.X).ToArray());
        Assert.Equal(StructureKind.BlockQuote, texts[0].Node.Parent!.Kind);
    }

    /// <summary>
    ///     Proves that a code block keeps its lines verbatim (leading spaces, blank lines), in the code face, on a panel
    ///     with padding, as one structure element.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CodeBlock_KeepsLinesVerbatimOnPaddedPanel()
    {
        // Arrange
        var theme = DefaultTheme();
        var style = theme.Code;

        // Act
        var rows = Rows(Doc(Code("first\n    indented\n\nlast")), theme);

        // Assert: four rows; the blank line is a row without text
        Assert.Equal(4, rows.Count);
        var lineHeight = style.Text.Size * style.Text.LineHeight;
        Assert.Equal(["first", "    indented", string.Empty, "last"], TextsOf(rows).Select(text => text.Line.Text).ToArray());
        Assert.Empty(rows[2].Items.OfType<RowText>().Single().Line.Segments);
        Assert.All(TextsOf(rows).Where(text => text.Line.Segments.Count > 0), text => Assert.Equal("Liberation Mono", text.Line.Segments[0].Style.Face.Family));
        Assert.All(TextsOf(rows), text => Assert.Equal(StructureKind.CodeBlock, text.Node.Kind));
        Assert.Single(TextsOf(rows).Select(text => text.Node).Distinct());
        Assert.All(TextsOf(rows), text => Assert.Equal(style.Padding, text.X, 6));

        // Assert: the panel covers the full width on every row, joined below the first; padding is in the end rows
        var fills = rows.Select(row => row.Items.OfType<RowFill>().Single()).ToList();
        Assert.All(fills, fill => Assert.Equal(theme.Page.ContentWidth, fill.Width, 6));
        Assert.All(fills, fill => Assert.Equal(style.Background, fill.Color));
        Assert.False(fills[0].JoinsPrevious);
        Assert.All(fills.Skip(1), fill => Assert.True(fill.JoinsPrevious));
        Assert.Equal(lineHeight + style.Padding, rows[0].Height, 6);
        Assert.Equal(lineHeight, rows[1].Height, 6);
        Assert.Equal(lineHeight + style.Padding, rows[3].Height, 6);
        Assert.Equal(style.Padding, rows[0].Items.OfType<RowText>().Single().Top, 6);
    }

    /// <summary>
    ///     Proves that tabs in code expand to tab stops of four columns.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CodeWithTabs_ExpandsToTabStops()
    {
        // Act
        var lines = TextsOf(Rows(Doc(Code("\tx\nab\tc\nabcd\te")))).Select(text => text.Line.Text).ToArray();

        // Assert
        Assert.Equal(["    x", "ab  c", "abcd    e"], lines);
    }

    /// <summary>
    ///     Proves that a code line that is too long wraps inside the panel, each wrapped line is a row of the same
    ///     block, and the padding keeps the text inside the panel.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LongCodeLine_WrapsInsidePanel()
    {
        // Arrange
        var theme = DefaultTheme();
        var longLine = new string('x', 300);

        // Act
        var rows = Rows(Doc(Code(longLine)), theme);

        // Assert
        var texts = TextsOf(rows);
        Assert.True(rows.Count > 2);
        Assert.Equal(longLine, string.Concat(texts.Select(text => text.Line.Text)));
        Assert.All(texts, text => Assert.True(text.Line.Width <= theme.Page.ContentWidth - (2 * theme.Code.Padding) + 0.001));
        Assert.All(rows, row => Assert.Equal(rows.Count, row.GroupLineCount));
    }

    /// <summary>
    ///     Proves that a horizontal rule is one row as wide as the content with the theme thickness and color, spaced
    ///     by the larger of the neighboring spaces.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_ThematicBreak_IsRuleRowWithThemeStyleAndSpacing()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var rows = Rows(Doc(Para("above"), Rule(), Para("below")), theme);

        // Assert
        var rule = rows[1].Items.OfType<RowRule>().Single();
        Assert.Equal(0, rule.X);
        Assert.Equal(theme.Page.ContentWidth, rule.Width, 6);
        Assert.Equal(theme.Rule.Color, rule.Color);
        Assert.Equal(theme.Rule.Thickness, rows[1].Height, 6);
        Assert.Equal(Math.Max(theme.Body.SpaceAfter, theme.Rule.SpaceBefore), rows[1].GapBefore, 6);
        Assert.Equal(Math.Max(theme.Rule.SpaceAfter, theme.Body.SpaceBefore), rows[2].GapBefore, 6);
    }

    /// <summary>
    ///     Proves that the space between blocks is the larger of the space below the first and above the second, not
    ///     their sum, and that lines within a block have no space between them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_BlockSpacing_UsesLargerOfAdjacentSpaces()
    {
        // Arrange
        var theme = DefaultTheme();
        var h1 = theme.GetHeading(1);

        // Act
        var rows = Rows(Doc(Para(Words(60)), Head(1, "Title"), Para("after")), theme);

        // Assert
        var headingIndex = rows.ToList().FindIndex(row => row.KeepWithNext);
        Assert.Equal(Math.Max(theme.Body.SpaceAfter, h1.SpaceBefore), rows[headingIndex].GapBefore, 6);
        Assert.Equal(Math.Max(h1.SpaceAfter, theme.Body.SpaceBefore), rows[headingIndex + 1].GapBefore, 6);
        Assert.All(rows.Take(headingIndex).Skip(1), row => Assert.Equal(0, row.GapBefore));
    }

    /// <summary>
    ///     Proves that characters that no font has are replaced by a question mark and reported as a warning once per
    ///     distinct character, with the source and line of the first place they appear.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnshowableCharacters_AreReplacedAndReportedOncePerCharacter()
    {
        // Arrange: U+E000 and U+F0000 are private-use characters that no bundled font has
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var document = Doc(Para("ok \uE000 and \uE000 and \U000F0000", 4), Para("again \uE000 and \U000F0000", 9));

        // Act
        var texts = TextsOf(layouter.Layout(document));

        // Assert: the text is made showable, and each distinct character is reported once at its first place
        Assert.Equal(["ok ? and ? and ?", "again ? and ?"], texts.Select(text => text.Line.Text).ToArray());
        Assert.Equal(2, layouter.Diagnostics.Count);
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticCodes.MissingGlyph, d.Code));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(Source, d.Source));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(4, d.Line));
        Assert.Contains("U+E000", layouter.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("U+F0000", layouter.Diagnostics[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that symbols that another face of the fallback chain has (check marks, crosses, warning signs, an
    ///     emoji) stay in the text as written and are not reported, and that the invisible selector after a symbol that
    ///     no face maps does not appear.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_SymbolsOfTheFallbackChain_StayInTheTextAndAreNotReported()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var document = Doc(Para("ok \u2713 and \u2713 and \u274C", 4), Para("again \u2713 \u26A0 \U0001F600", 9));

        // Act
        var texts = TextsOf(layouter.Layout(document));

        // Assert: the symbols are drawn as written, and nothing is reported
        Assert.Equal(["ok \u2713 and \u2713 and \u274C", "again \u2713 \u26A0 \U0001F600"], texts.Select(text => text.Line.Text).ToArray());
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that Reset forgets the state of the run that is not rows or diagnostics: the numbers of captioned
    ///     listings and the styles already reported as unknown, so that a reused layouter numbers and reports as a new one.
    /// </summary>
    [Fact]
    public void BlockLayouter_Reset_AfterRun_ClearsListingNumbersAndReportedStyles()
    {
        // Arrange: a captioned listing, and a signatory heading style that the theme does not define
        var theme = DefaultTheme();
        theme = theme with { Signatories = theme.Signatories with { GroupHeadingStyle = "nowhere" } };
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var listing = new CodeBlock("a", null, Source, 1, new CodeOptions(null, false, 1, [], null, "Demo"));
        var request = new SignatoryRequest(SignatoryModel.Resolve(theme.Signatories, MetaMap.Empty, []), theme.Signatories.Columns, 468, true, true, new FieldContext(MetaMap.Empty));
        layouter.Layout(Doc(listing));
        layouter.BuildSignatoryRows(request, 0);
        var firstStyleReports = layouter.Diagnostics.Count(d => d.Message.Contains("'nowhere'", StringComparison.Ordinal));

        // Act: the same work again after a reset
        layouter.Reset();
        var rows = layouter.Layout(Doc(listing));
        layouter.Reset();
        layouter.BuildSignatoryRows(request, 0);
        var secondStyleReports = layouter.Diagnostics.Count(d => d.Message.Contains("'nowhere'", StringComparison.Ordinal));

        // Assert: the listing is number 1 again and the unknown style is reported again
        Assert.Equal("Listing 1: Demo", TextsOf(rows)[0].Line.Text);
        Assert.Equal(1, firstStyleReports);
        Assert.Equal(1, secondStyleReports);
    }

    /// <summary>
    ///     Proves that a reused layouter reports a span class that the theme does not define again after Reset (the set of
    ///     classes already reported belongs to the run), and not twice within one run.
    /// </summary>
    [Fact]
    public void BlockLayouter_Reset_AfterRun_ReportsAnUndefinedSpanClassAgain()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var document = Doc(ParaOf(new Span("ghost", [new TextRun("one")])), ParaOf(new Span("ghost", [new TextRun("two")])));

        // Act
        layouter.Layout(document);
        var first = layouter.Diagnostics.Count(d => d.Code == DiagnosticCodes.SpanClassUnknown);
        layouter.Reset();
        var cleared = layouter.Diagnostics.Count;
        layouter.Layout(document);
        var second = layouter.Diagnostics.Count(d => d.Code == DiagnosticCodes.SpanClassUnknown);

        // Assert
        Assert.Equal(1, first);
        Assert.Equal(0, cleared);
        Assert.Equal(1, second);
    }

    /// <summary>
    ///     Proves that admonitions nested far deeper than the page is wide stay inside their enclosing box and the
    ///     content area: the minimum width of nested content never pushes it past the right edge of the box it is in.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_VeryDeepNestedAdmonitions_StayInsideContentArea()
    {
        // Arrange: forty boxes, each inside the one before
        Block block = Para("deepest box text");
        for (var i = 0; i < 40; i++)
        {
            block = new Admonition("note", null, [block], Source, 1);
        }

        // Act
        var rows = Rows(Doc(block));

        // Assert: no text was lost (the narrow column breaks it between characters) and everything stays inside the area
        var all = string.Concat(TextsOf(rows).Select(text => text.Line.Text)).Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains("deepest" + "box" + "text", all, StringComparison.Ordinal);
        AssertInsideContentArea(rows, DefaultTheme().Page.ContentWidth);
    }

    /// <summary>
    ///     Proves that the characters that no face can show are replaced and reported once per distinct character over
    ///     several texts, while the symbols of the fallback chain and the zero-width space are kept and not reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_MixedUnsupportedCharacters_WarnsOncePerDistinctCharacter()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);

        // Act
        var first = layouter.MakeShowable(face, "\u2713 \uE000 \u26A0 zero" + "\u200B" + "width \U000F0000", "a.md", 3);
        var second = layouter.MakeShowable(face, "\u2713 \uE000 again", "a.md", 8);

        // Assert
        Assert.Equal("\u2713 ? \u26A0 zero" + "\u200B" + "width ?", first);
        Assert.Equal("\u2713 ? again", second);
        Assert.Equal(2, layouter.Diagnostics.Count);
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticCodes.MissingGlyph, d.Code));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(3, d.Line));
    }

    /// <summary>
    ///     Proves that the message about a character that no font has suggests the installed fonts for a script that they
    ///     commonly cover (CJK, Thai, Hangul) when installed fonts are off, never for a character of no such script, and
    ///     never when installed fonts are on, where only the character that no installed font has is reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_MissingCharacterOfAScript_SuggestsInstalledFontsOnlyWhenOff()
    {
        // Arrange: a layouter over the bundled fonts, and one over the bundled fonts and the fixture fonts as installed fonts
        var off = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var offFace = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var library = new FontLibrary(kerning: false, custom: null, FontLibrarySystemFontTests.Machine());
        var on = new BlockLayouter(DefaultTheme(), library);
        var onFace = library.Resolve("Liberation Sans", false, false);

        // Act
        _ = off.MakeShowable(offFace, "\u4E2D \u0E01 \uD55C \uE000", null, 1);
        _ = on.MakeShowable(onFace, "\u4E2D \u4E2E \uE000", null, 1);

        // Assert: off, the three scripts name the option and the script (the theme fallback fonts first, then the option), and the private-use character does not
        Assert.Equal(4, off.Diagnostics.Count);
        Assert.Contains(off.Diagnostics, d => d.Message.Contains("U+4E2D", StringComparison.Ordinal) && d.Message.Contains("CJK text: name a font that has it in 'typography.fallback-fonts' of the theme", StringComparison.Ordinal));
        Assert.Contains(off.Diagnostics, d => d.Message.Contains("U+0E01", StringComparison.Ordinal) && d.Message.Contains("Thai text: name a font that has it in 'typography.fallback-fonts' of the theme", StringComparison.Ordinal));
        Assert.Contains(off.Diagnostics, d => d.Message.Contains("U+D55C", StringComparison.Ordinal) && d.Message.Contains("Hangul text: name a font that has it in 'typography.fallback-fonts' of the theme", StringComparison.Ordinal));
        Assert.DoesNotContain("--system-fonts", off.Diagnostics.Single(d => d.Message.Contains("U+E000", StringComparison.Ordinal)).Message, StringComparison.Ordinal);
        Assert.All(off.Diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph), (d.Severity, d.Code)));

        // Assert: on, the character that an installed font has is not reported, the others are without the suggestion
        Assert.Equal(2, on.Diagnostics.Count);
        Assert.DoesNotContain(on.Diagnostics, d => d.Message.Contains("U+4E2D", StringComparison.Ordinal));
        Assert.All(on.Diagnostics, d => Assert.DoesNotContain("--system-fonts", d.Message, StringComparison.Ordinal));
        Assert.All(on.Diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph), (d.Severity, d.Code)));
    }

    /// <summary>
    ///     Proves that characters that cannot be shown in code and in list markers are handled too.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnshowableCharactersInCodeAndBullets_AreReplaced()
    {
        // Arrange: a theme whose bullet cannot be shown
        var theme = DefaultTheme();
        theme = theme with { List = theme.List with { Bullets = ["\uE000"] } };

        // Act
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var texts = TextsOf(layouter.Layout(Doc(Code("ok \uE000"), ListOf(false, true, "item"))));

        // Assert
        Assert.Equal("ok ?", texts[0].Line.Text);
        Assert.Equal("?", texts.Single(text => text.Node.Kind == StructureKind.Label).Line.Text);
        Assert.Single(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a block of a kind that layout does not know is skipped with a warning and that the blocks around
    ///     it are still laid out.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnknownBlock_IsSkippedWithWarning()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);

        // Act
        var rows = layouter.Layout(Doc(Para("before"), new UnknownBlock("other.md", 7), Para("after")));

        // Assert
        Assert.Equal(["before", "after"], TextsOf(rows).Select(text => text.Line.Text).ToArray());
        var diagnostic = Assert.Single(layouter.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedConstruct, diagnostic.Code);
        Assert.Equal("other.md", diagnostic.Source);
        Assert.Equal(7, diagnostic.Line);
    }

    /// <summary>
    ///     Proves that an empty document has no rows and that laying out twice with one instance gives the same rows
    ///     and does not add up the diagnostics.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_EmptyDocumentAndRepeatedRuns_StartFromCleanState()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var document = Doc(Head(1, "Title"), Para("text \uE000"));

        // Act
        var empty = layouter.Layout(Doc());
        var first = layouter.Layout(document);
        var second = layouter.Layout(document);

        // Assert
        Assert.Empty(empty);
        Assert.Equal(first.Count, second.Count);
        Assert.Equal(TextsOf(first).Select(text => text.Line.Text), TextsOf(second).Select(text => text.Line.Text));
        Assert.Single(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that deeply nested quotations never leave less than the minimum width, so layout always progresses.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_VeryDeepNesting_KeepsMinimumWidth()
    {
        // Arrange: far more nesting than the page is wide
        Block block = Para("deep text that must still be broken into lines");
        for (var i = 0; i < 40; i++)
        {
            block = Quote(block);
        }

        // Act
        var rows = Rows(Doc(block));
        var texts = TextsOf(rows);

        // Assert: text exists, is laid out in a column of at least the minimum width, and stays inside the content area
        Assert.NotEmpty(texts);
        Assert.Equal("deep text that must still be broken into lines", string.Join(' ', texts.Select(text => text.Line.Text)));
        AssertInsideContentArea(rows, DefaultTheme().Page.ContentWidth);
    }

    /// <summary>
    ///     Proves that very deeply nested lists (markers, paragraphs, and code) never leave the content area, even when
    ///     the indents add up to more than the page is wide.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_VeryDeepNestedLists_StayInsideContentArea()
    {
        // Arrange: forty levels of list, each indenting content, with text and code at the innermost level
        Block block = ListOf(false, true, "innermost item");
        for (var i = 0; i < 40; i++)
        {
            block = new ListBlock(false, 1, true, [Item(Para("level " + i), block)], Source, 1);
        }

        var deepest = new ListBlock(false, 1, true, [Item(Para("code follows"), Code("code line one\ncode line two"), block)], Source, 1);

        // Act
        var rows = Rows(Doc(deepest));

        // Assert: every text line, marker, and panel lies inside the content area and no text was lost
        var texts = TextsOf(rows);
        var all = string.Concat(texts.Select(text => text.Line.Text)).Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains("innermost item".Replace(" ", string.Empty, StringComparison.Ordinal), all, StringComparison.Ordinal);
        Assert.Contains("code line two".Replace(" ", string.Empty, StringComparison.Ordinal), all, StringComparison.Ordinal);
        AssertInsideContentArea(rows, DefaultTheme().Page.ContentWidth);
    }

    /// <summary>
    ///     Proves that headings and code inside a quotation take the quotation text color, as paragraphs do, and that
    ///     text outside the quotation keeps its own color.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_QuotedHeadingAndCode_UseQuoteTextColor()
    {
        // Arrange: a quotation color that differs from every theme text color
        var quoteColor = new Rgb(1, 2, 3);
        var theme = DefaultTheme();
        theme = theme with { Quote = theme.Quote with { TextColor = quoteColor } };
        var document = Doc(Quote(Head(2, "Quoted heading"), Para("quoted text"), Code("quoted code")), Head(2, "Plain heading"), Code("plain code"));

        // Act
        var texts = TextsOf(Rows(document, theme));

        // Assert
        Rgb ColorOf(string text) => texts.Single(candidate => candidate.Line.Text == text).Line.Segments[0].Style.Color;
        Assert.Equal(quoteColor, ColorOf("Quoted heading"));
        Assert.Equal(quoteColor, ColorOf("quoted text"));
        Assert.Equal(quoteColor, ColorOf("quoted code"));
        Assert.Equal(theme.GetHeading(2).Text.Color, ColorOf("Plain heading"));
        Assert.Equal(theme.Code.Text.Color, ColorOf("plain code"));
    }

    /// <summary>
    ///     Proves that a link made of several inline pieces that wraps over several lines is one structure element
    ///     shared by all its pieces on all lines.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_WrappedLinkOfSeveralPieces_IsOneStructureElement()
    {
        // Arrange: a link of plain, bold, and code pieces that is much longer than a line
        var link = new Link(
            "https://example.com/target",
            [new TextRun(Words(30) + " "), new Strong([new TextRun(Words(10))]), new TextRun(" "), new CodeSpan("code-piece")]);

        // Act
        var rows = Rows(Doc(ParaOf(new TextRun("before "), link, new TextRun(" after"))));

        // Assert
        var linkSegments = TextsOf(rows)
            .SelectMany(text => text.Line.Segments)
            .Where(segment => segment.Style.Link is not null)
            .ToList();
        var linesWithLink = TextsOf(rows).Count(text => text.Line.Segments.Any(segment => segment.Style.Link is not null));
        Assert.True(linesWithLink > 1);
        Assert.True(linkSegments.Select(segment => segment.Style.Face).Distinct().Count() > 1);
        Assert.Single(linkSegments.Select(segment => segment.Style.Link).Distinct());
        Assert.Equal("https://example.com/target", linkSegments[0].Style.Link!.Uri);
        Assert.Equal(StructureKind.Link, linkSegments[0].Style.Link!.Kind);
    }

    /// <summary>
    ///     Asserts that every text line, bar, panel, and rule of the rows lies between the left and right edges of the
    ///     content area.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="contentWidth">The width of the content area.</param>
    private static void AssertInsideContentArea(IReadOnlyList<FlowRow> rows, double contentWidth)
    {
        const double tolerance = 0.001;
        foreach (var item in rows.SelectMany(row => row.Items))
        {
            switch (item)
            {
                case RowText text:
                    Assert.True(text.X >= -tolerance, $"text '{text.Line.Text}' starts left of the content area");
                    Assert.True(text.X + text.Line.JustifiedWidth <= contentWidth + tolerance, $"text '{text.Line.Text}' ends right of the content area");
                    break;
                case RowFill fill:
                    Assert.True(fill.X >= -tolerance);
                    Assert.True(fill.X + fill.Width <= contentWidth + tolerance);
                    break;
                case RowRule rule:
                    Assert.True(rule.X >= -tolerance);
                    Assert.True(rule.X + rule.Width <= contentWidth + tolerance);
                    break;
            }
        }
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void BlockLayouter_Constructor_NullArguments_ThrowArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => new BlockLayouter(null!, FontLibrary.Default));
        Assert.Throws<ArgumentNullException>(() => new BlockLayouter(DefaultTheme(), null!));
        Assert.Throws<ArgumentNullException>(() => new BlockLayouter(DefaultTheme(), FontLibrary.Default).Layout(null!));
    }

    /// <summary>
    ///     Lays out a table of contents of given entries with a theme and returns the rows after the title.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="kind">The kind of the generated part.</param>
    /// <param name="marks">The entries: kind, destination, label, text, and depth.</param>
    /// <returns>The text lines of the entries in order.</returns>
    private static List<RowText> EntryLines(Theme theme, PartKind kind, params NavMark[] marks)
    {
        var labels = marks.ToDictionary(mark => mark.Dest, _ => "7");
        var rows = new BlockLayouter(theme, FontLibrary.Default).LayoutGenerated(kind, null, 6, marks, labels, theme.Page.ContentWidth);
        return [.. TextsOf(rows).Skip(1)];
    }

    /// <summary>
    ///     Proves that a table of contents without page numbers has no page label and no leader on any entry, that the
    ///     default still has both, and that the title may use the room that the label column left.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_NoPageNumbers_HasNoLeaderOrLabel()
    {
        // Arrange
        var plain = DefaultTheme();
        var off = plain with { Navigation = plain.Navigation with { Toc = TocStyle.Default with { PageNumbers = false } } };
        NavMark[] marks = [new(NavKind.Heading, "a", string.Empty, "Alpha", 1), new(NavKind.Heading, "b", string.Empty, "Beta", 2)];

        // Act
        var withNumbers = EntryLines(plain, PartKind.Toc, marks);
        var without = EntryLines(off, PartKind.Toc, marks);

        // Assert: the default ends every entry with a leader and the label; the other is only the title
        Assert.All(withNumbers, line => Assert.Equal("7", line.Line.Segments[^1].Text));
        Assert.All(withNumbers, line => Assert.Contains(line.Line.Segments, segment => segment.Text.StartsWith('.')));
        Assert.Equal(["Alpha", "Beta"], without.Select(line => line.Line.Text));
        Assert.All(without, line => Assert.Single(line.Line.Segments));
    }

    /// <summary>
    ///     Proves that the connector is a colored glyph and a space before the number of the entries of its levels only,
    ///     and that the lines of a long title that wraps start after it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_Connector_AddsColoredGlyphAtListedLevels()
    {
        // Arrange
        var green = Rgb.FromHex("#2F6B3A");
        var plain = DefaultTheme();
        var theme = plain with { Navigation = plain.Navigation with { Toc = TocStyle.Default with { Connector = new TocConnector("└", green, [2]) } } };
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", "Beta", 2),
            new(NavKind.Heading, "c", "1.2", Words(40), 2)
        ];

        // Act
        var lines = EntryLines(theme, PartKind.Toc, marks);
        var without = EntryLines(plain, PartKind.Toc, marks);

        // Assert: the top level has no glyph; level 2 starts with it, in its color, then the number
        Assert.Equal("1", lines[0].Line.Segments[0].Text);
        var beta = lines[1].Line.Segments;
        Assert.Equal("└ ", beta[0].Text);
        Assert.Equal(green, beta[0].Style.Color);
        Assert.Equal("1.1", beta[1].Text);
        Assert.NotEqual(green, beta[1].Style.Color);

        // Assert: the title is as far right as the glyph is wide, and so are the lines that wrap
        var glyphWidth = beta[0].Width;
        var titleX = lines[1].Line.Segments.Take(3).Sum(segment => segment.Width);
        var plainX = without[1].Line.Segments.Take(2).Sum(segment => segment.Width);
        Assert.Equal(plainX + glyphWidth, titleX, 3);
        var wrapped = lines.Skip(2).ToList();
        Assert.True(wrapped.Count > 1);
        Assert.Equal(without[3].X + glyphWidth, lines[3].X, 3);
    }

    /// <summary>
    ///     Proves that the indent of a level in its style is the offset from the left edge, while a level without one
    ///     keeps the step of the theme times the level.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_LevelIndent_OverridesStep()
    {
        // Arrange
        var plain = DefaultTheme();
        var theme = plain with { Styles = new Dictionary<string, BlockStyle> { ["toc-2"] = plain.GetTocEntryStyle(2) with { Indent = 40 } } };
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", string.Empty, "One", 1),
            new(NavKind.Heading, "b", string.Empty, "Two", 2),
            new(NavKind.Heading, "c", string.Empty, "Three", 3)
        ];

        // Act
        var lines = EntryLines(theme, PartKind.Toc, marks);

        // Assert: 0 for the top level, the style's 40 for level 2, and two steps of 14 for level 3
        Assert.Equal([0, 40, 28], lines.Select(line => line.X));
    }

    /// <summary>
    ///     Proves that a contents style that states its defaults (page numbers on, no connector, no transform, the indent
    ///     that the step gives for each level) lays out the contents and the lists with exactly the same rows as a style
    ///     that states none: the same texts, positions, widths, and links, for every kind of generated part.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_DefaultsRestated_IsIdenticalToNoKeys()
    {
        // Arrange
        var plain = DefaultTheme();
        var restated = plain with
        {
            Navigation = plain.Navigation with { Toc = TocStyle.Default with { PageNumbers = true, Connector = null } },
            Styles = new Dictionary<string, BlockStyle>
            {
                ["toc-1"] = plain.GetTocEntryStyle(1) with { Indent = 0 },
                ["toc-2"] = plain.GetTocEntryStyle(2) with { Indent = 14 },
                ["toc-3"] = plain.GetTocEntryStyle(3) with { Indent = 28 }
            }
        };
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", "Beta", 2),
            new(NavKind.Heading, "c", "1.1.1", Words(30), 3)
        ];
        static string Describe(IEnumerable<RowText> lines) =>
            string.Join("|", lines.Select(line => $"{line.X:F3},{line.Line.Text},{line.Line.Width:F3},{line.Line.Segments.Count}"));

        // Act / Assert: the table of contents and, with figure and table marks, both lists
        Assert.Equal(Describe(EntryLines(plain, PartKind.Toc, marks)), Describe(EntryLines(restated, PartKind.Toc, marks)));
        NavMark[] captions = [new(NavKind.Table, "t", "Table 1:", "Sizes", 1), new(NavKind.Table, "u", "Table 2:", Words(30), 1)];
        Assert.Equal(Describe(EntryLines(plain, PartKind.ListOfTables, captions)), Describe(EntryLines(restated, PartKind.ListOfTables, captions)));
    }

    /// <summary>
    ///     Proves that the transform of a contents style changes the title of its entries and the title of the part, and
    ///     leaves the number, the page label, and the label of a list entry as they are.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_TextTransform_ChangesEntriesNotLabels()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  toc-1: {text-transform: uppercase}\n  toc-2: {text-transform: uppercase}\n  toc-title: {text-transform: lowercase}\n", out var diagnostics);
        NavMark[] marks = [new(NavKind.Heading, "a", "1a", "Alpha Grove", 1), new(NavKind.Figure, "f", "Figure 1:", "Pear Tree", 2)];

        // Act
        var toc = EntryLines(theme, PartKind.Toc, marks[0]);
        var list = EntryLines(theme, PartKind.ListOfFigures, marks[1]);
        var titleRows = new BlockLayouter(theme, FontLibrary.Default).LayoutGenerated(PartKind.Toc, "Table Of Contents", 6, marks, new Dictionary<string, string>(), 468);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["1a", "ALPHA GROVE", "7"], toc[0].Line.Segments.Where(segment => segment.Text.Trim('.', ' ').Length > 0).Select(segment => segment.Text));
        Assert.Equal("Figure 1: PEAR TREE", list[0].Line.Segments[0].Text);
        Assert.Equal("table of contents", TextsOf(titleRows)[0].Line.Text);
    }

    /// <summary>
    ///     Proves that a heading, a paragraph, and a code span in it take the transform of their style, that the number of
    ///     a numbered heading is not changed, and that code blocks are drawn as written.
    /// </summary>
    [Fact]
    public void BlockLayouter_Heading_TextTransform_ChangesInlineTextAndCodeSpansButNotNumbers()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\nstyles:\n  h1: {text-transform: uppercase}\n  body: {text-transform: lowercase}\n", out var diagnostics);
        var document = Doc(
            new Heading(1, [new TextRun("Alpha "), new CodeSpan("lane")], string.Empty, "t.md", 1),
            ParaOf(new TextRun("Keep "), new CodeSpan("PEAR"), new TextRun(" Low")),
            Code("MixedCode()"));

        // Act
        var texts = TextsOf(Rows(document, theme));

        // Assert: "1" is the number, which is not a letter; the text and the code span follow the style
        Assert.Empty(diagnostics);
        Assert.Equal("1 ALPHA LANE", texts[0].Line.Text);
        Assert.Equal("keep pear low", texts[1].Line.Text);
        Assert.Equal("MixedCode()", texts[2].Line.Text);
    }

    /// <summary>
    ///     Proves that the cells of a table, its header, and its caption take the transform of the table and caption
    ///     styles, and that a table without the key is drawn as written.
    /// </summary>
    [Fact]
    public void BlockLayouter_Table_TextTransform_TransformsCellsHeaderAndCaption()
    {
        // Arrange
        const string markdown = "Table: Pear sizes\n\n| Fruit | Weight |\n|---|---|\n| pip | kin |\n";
        var theme = TableTestSupport.BindTheme("styles:\n  table: {text-transform: uppercase}\n  caption: {text-transform: uppercase}\n", out var diagnostics);

        // Act
        var changed = TextsOf(Rows(TableTestSupport.Parse(markdown).Document, theme)).Select(text => text.Line.Text).ToList();
        var plain = TextsOf(Rows(TableTestSupport.Parse(markdown).Document)).Select(text => text.Line.Text).ToList();

        // Assert
        Assert.Empty(diagnostics);
        Assert.Contains("TABLE 1: PEAR SIZES", changed);
        Assert.Equal(["FRUIT", "WEIGHT", "PIP", "KIN"], changed.Where(text => text.Length <= 6));
        Assert.Contains("Table 1: Pear sizes", plain);
        Assert.Equal(["Fruit", "Weight", "pip", "kin"], plain.Where(text => text.Length <= 6));
    }

    /// <summary>
    ///     Proves that the letter spacing of a style is part of every run that the style makes (paragraph text, a heading in
    ///     its own size, the marker of a list item), that the width of each line includes the spacing of every character, and
    ///     that a paragraph without spacing keeps the width the font gives.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LetterSpacing_WidensParagraphHeadingAndListMarkers()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  body: {letter-spacing: 0.5}\n  h1: {size: 20, letter-spacing: 0.1em}\n", out var diagnostics);
        var heading = theme.Headings[0].Text;
        var headingFace = FontLibrary.Default.Resolve(heading.Family, heading.Bold, heading.Italic);

        // Act
        var texts = TextsOf(Rows(Doc(Head(1, "Alpha Grove"), Para("alpha bravo"), ListOf(false, true, "first")), theme));
        var plain = TextsOf(Rows(Doc(Para("alpha bravo"))));

        // Assert
        Assert.Empty(diagnostics);
        var title = texts[0];
        Assert.Equal(headingFace.Measure("Alpha Grove", 20) + (11 * 2), title.Line.Width, 6);
        Assert.Equal(2, title.Line.Segments[0].Style.LetterSpacing, 6);
        var body = texts[1];
        Assert.Equal(Width("alpha bravo") + (11 * 0.5), body.Line.Width, 6);
        Assert.Equal(0.5, body.Line.Segments[0].Style.LetterSpacing);
        var marker = texts.Single(text => text.Node.Kind == StructureKind.Label);
        Assert.Equal(Width("\u2022") + 0.5, marker.Line.Width, 6);
        Assert.Equal(0.5, marker.Line.Segments[0].Style.LetterSpacing);
        Assert.Equal(Width("alpha bravo"), Assert.Single(plain).Line.Width, 6);
        Assert.Equal(0, plain[0].Line.Segments[0].Style.LetterSpacing);
    }

    /// <summary>
    ///     Proves that spaced text wraps by the width that includes the spacing, so that a paragraph needs more lines than
    ///     the same words without spacing and every line stays inside the content width.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LetterSpacing_Paragraph_WrapsByTheSpacedWidth()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  body: {letter-spacing: 1pt}\n", out var diagnostics);
        var document = Doc(Para(Words(120)));

        // Act
        var spaced = TextsOf(Rows(document, theme));
        var plain = TextsOf(Rows(document));

        // Assert
        Assert.Empty(diagnostics);
        Assert.True(spaced.Count > plain.Count);
        Assert.All(spaced, text => Assert.True(text.Line.Width <= theme.Page.ContentWidth + 0.001));
        Assert.Equal(string.Join(' ', plain.Select(text => text.Line.Text)), string.Join(' ', spaced.Select(text => text.Line.Text)));
    }

    /// <summary>
    ///     Proves that a heading number gap puts the number in a row item of its own at the left edge and the title in a column
    ///     that starts the gap of its level from it (the first heading is depth 1 whatever its level), that the heading is one
    ///     structure element, and that the lines of a long title hang in that column.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingNumberGap_PutsTheTitleInAColumnAndHangsItsLines()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("heading-numbers: {enabled: true, gap: [28, 40]}\n", out var diagnostics);
        var document = Doc(Head(1, "Alpha"), Head(2, "Beta"), Head(1, Words(40)));

        // Act
        var rows = Rows(document, theme);
        var texts = TextsOf(rows);

        // Assert: number then title on the first row, in one heading element, at the gap of the depth
        Assert.Empty(diagnostics);
        Assert.Equal(["1", "Alpha", "1.1", "Beta", "2"], texts.Take(5).Select(text => text.Line.Text));
        Assert.Equal([0d, 28d, 0d, 40d, 0d], texts.Take(5).Select(text => text.X));
        Assert.Same(texts[0].Node, texts[1].Node);
        Assert.Equal(StructureKind.Heading, texts[0].Node.Kind);
        Assert.Equal(2, rows[0].Items.OfType<RowText>().Count());
        Assert.Equal(texts[1].Baseline, texts[0].Baseline);
        Assert.Equal(texts[1].Height, texts[0].Height);

        // Assert: a long title hangs: every line starts in the column and fits the width that is left
        var longTitle = texts.Skip(4).Where(text => text.Line.Text != "2").ToList();
        Assert.True(longTitle.Count > 1);
        Assert.All(longTitle, text => Assert.Equal(28, text.X));
        Assert.All(longTitle, text => Assert.True(text.Line.Width <= theme.Page.ContentWidth - 28 + 0.001));
        Assert.Equal(1, rows.Count(row => row.Items.OfType<RowText>().Count() == 2 && row.Items.OfType<RowText>().First().Line.Text == "2"));
    }

    /// <summary>
    ///     Proves that a gap never brings the title closer than the number and one space need, that a heading without a title
    ///     still shows its number, that a narrow frame keeps the minimum width for the title, and that without a gap the number
    ///     is the first word of the title as before.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingNumberGap_NeverOverlapsAndKeepsEmptyTitlesAndNumbersWithoutGap()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("heading-numbers: {enabled: true, gap: 3}\n", out var diagnostics);
        var plain = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\n", out _);
        var huge = TableTestSupport.BindTheme("heading-numbers: {enabled: true, gap: 200}\n", out _);
        var face = FontLibrary.Default.Resolve(theme.Headings[0].Text.Family, theme.Headings[0].Text.Bold, theme.Headings[0].Text.Italic);
        var size = theme.Headings[0].Text.Size;

        // Act
        var texts = TextsOf(Rows(Doc(Head(1, "Alpha"), Head(1, string.Empty)), theme));
        var without = TextsOf(Rows(Doc(Head(1, "Alpha")), plain));
        var narrow = TextsOf(new BlockLayouter(huge, FontLibrary.Default).Continue(Doc(Head(1, "Hi")), 100));

        // Assert: the title starts after the number and one space, however small the gap
        Assert.Empty(diagnostics);
        Assert.Equal(face.Measure("1 ", size), texts[1].X, 6);
        Assert.True(texts[1].X > 3);

        // Assert: an empty title leaves the number alone on its row
        Assert.Equal(["1", "Alpha", "2"], texts.Select(text => text.Line.Text));

        // Assert: without a gap the number is part of the title text, as before
        Assert.Equal("1 Alpha", Assert.Single(without).Line.Text);

        // Assert: a gap that is wider than the frame leaves the minimum width to the title
        Assert.Equal("Hi", narrow[1].Line.Text);
        Assert.Equal(100 - 36, narrow[1].X, 6);
    }

    /// <summary>
    ///     Proves that inline code with an absolute size is set at that size whatever the size of the text around it, in
    ///     running text and in a heading, in its own color, and that without the key it still scales with the surrounding text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineCodeAbsoluteSize_IgnoresTheSurroundingSizeAndUsesTheColor()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  inline-code: {size: 9, color: \"#1F4D2B\"}\n  h1: {size: 30}\n", out var diagnostics);
        var plain = TableTestSupport.BindTheme("styles:\n  h1: {size: 30}\n", out _);
        var document = Doc(
            new Heading(1, [new TextRun("Use "), new CodeSpan("lane")], string.Empty, Source, 1),
            ParaOf(new TextRun("Keep "), new CodeSpan("pear"), new TextRun(" low")));

        // Act
        var texts = TextsOf(Rows(document, theme));
        var scaled = TextsOf(Rows(document, plain));

        // Assert: both code spans are 9 points and green; the text around them keeps its size and color
        Assert.Empty(diagnostics);
        foreach (var text in texts)
        {
            var code = Assert.Single(text.Line.Segments, segment => segment.Style.Face.Family == theme.InlineCode.Family);
            Assert.Equal(9, code.Style.Size);
            Assert.Equal(Rgb.FromHex("#1F4D2B"), code.Style.Color);
            Assert.All(text.Line.Segments.Where(segment => segment != code), segment => Assert.NotEqual(Rgb.FromHex("#1F4D2B"), segment.Style.Color));
        }

        Assert.Equal(30, texts[0].Line.Segments[0].Style.Size);
        Assert.Equal(11, texts[1].Line.Segments[0].Style.Size);

        // Assert: without a size the code follows the text around it
        Assert.Equal(27, scaled[0].Line.Segments[1].Style.Size, 6);
        Assert.Equal(9.9, scaled[1].Line.Segments[1].Style.Size, 6);
        Assert.Equal(plain.Body.Text.Color, scaled[1].Line.Segments[1].Style.Color);
    }

    /// <summary>
    ///     Proves that the paragraphs of list items (also in nested lists) and the row of an empty item take the line height of
    ///     the list style, that a paragraph outside a list keeps the one of the body, and that the marker follows the line.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_ListLineHeight_AppliesToItemParagraphsOnly()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  list: {line-height: 1.6}\n", out var diagnostics);
        var nested = new ListBlock(false, 1, true, [Item(Para("outer"), ListOf(false, true, "inner")), Item()], Source, 1);

        // Act
        var rows = Rows(Doc(Para("outside"), nested), theme);
        var plain = Rows(Doc(Para("outside"), nested));

        // Assert
        Assert.Empty(diagnostics);
        var size = theme.Body.Text.Size;
        Assert.Equal(size * theme.Body.Text.LineHeight, rows[0].Height, 6);
        Assert.Equal(size * 1.6, rows[1].Height, 6);
        Assert.Equal(size * 1.6, rows[2].Height, 6);
        Assert.Equal(size * 1.6, rows[3].Height, 6);
        Assert.All(rows.Skip(1).SelectMany(row => row.Items.OfType<RowText>()), text => Assert.Equal(size * 1.6, text.Height, 6));
        Assert.Equal(4, rows.Count);
        Assert.All(plain, row => Assert.Equal(size * theme.Body.Text.LineHeight, row.Height, 6));
    }

    /// <summary>
    ///     Proves that the background of the inline code style is drawn as a panel behind a code span in a paragraph, a
    ///     heading, a list item, and a table cell, and in no other text, that a code span keeps the panel of the text around it
    ///     (here a span with a panel) when the theme states none, that the panel color of the theme wins when it does, and that
    ///     a code block is not given it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineCodeBackground_IsDrawnBehindCodeSpansOnlyAndFallsBackToTheSurroundingPanel()
    {
        // Arrange
        var panel = Rgb.FromHex("#E8F0E0");
        var themed = TableTestSupport.BindTheme("styles:\n  inline-code: {background: \"#E8F0E0\"}\n  spans:\n    ph: {background: \"#EEF3FB\"}\n", out var diagnostics);
        var plain = TableTestSupport.BindTheme("styles:\n  spans:\n    ph: {background: \"#EEF3FB\"}\n", out _);
        var markdown = "# Use `lane`\n\nKeep `pear` low and [`fig` here]{.ph} now.\n\n- Item `plum`\n\n| Fruit |\n|---|\n| `kiwi` |\n\n```text\nlet code = 1\n```\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;

        // Act
        var segments = TextsOf(Rows(document, themed)).SelectMany(text => text.Line.Segments).ToList();
        var reference = TextsOf(Rows(document, plain)).SelectMany(text => text.Line.Segments).ToList();

        // Assert: every code span has the panel, and nothing else has a panel but the span with its own
        Assert.Empty(diagnostics);
        var codeSpans = new[] { "lane", "pear", "plum", "kiwi" };
        Assert.All(segments.Where(segment => codeSpans.Contains(segment.Text)), segment => Assert.Equal(panel, segment.Style.Background));
        Assert.Equal(5, segments.Count(segment => segment.Style.Background == panel));
        Assert.Equal(panel, segments.Single(segment => segment.Text == "fig").Style.Background);
        Assert.Equal(Rgb.FromHex("#EEF3FB"), segments.Single(segment => segment.Text == " here").Style.Background);
        Assert.Null(segments.Single(segment => segment.Text == "let code = 1").Style.Background);

        // Assert: without a panel in the theme a code span has none, and inside a span with a panel it keeps that one
        Assert.All(reference.Where(segment => codeSpans.Contains(segment.Text)), segment => Assert.Null(segment.Style.Background));
        Assert.Equal(Rgb.FromHex("#EEF3FB"), reference.Single(segment => segment.Text == "fig").Style.Background);
    }

    /// <summary>
    ///     Proves that an empty list item gets a row of its own whose height is the line height of the list style times the
    ///     size of the item text (the line height of the body without one), that its marker is placed on the baseline of that
    ///     row at the top of it, and that the row has no text but the marker.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_EmptyListItem_RowFollowsTheListLineHeightAndShowsItsMarker()
    {
        // Arrange
        var themed = TableTestSupport.BindTheme("styles:\n  list: {line-height: 1.8}\n", out _);
        var plain = DefaultTheme();
        var list = new ListBlock(true, 1, true, [Item(), Item(Para("filled"))], Source, 1);

        // Act
        var tall = Rows(Doc(list), themed);
        var normal = Rows(Doc(list), plain);

        // Assert: one row for the empty item, with its marker, then the row of the next item
        var size = plain.Body.Text.Size;
        foreach (var (rows, lineHeight) in new[] { (tall, 1.8), (normal, plain.Body.Text.LineHeight) })
        {
            Assert.Equal(2, rows.Count);
            Assert.Equal(size * lineHeight, rows[0].Height, 6);
            var marker = Assert.Single(rows[0].Items.OfType<RowText>());
            Assert.Equal("1.", marker.Line.Text);
            Assert.Equal(StructureKind.Label, marker.Node.Kind);
            Assert.Equal(0, marker.Top);
            Assert.Equal(size * lineHeight, marker.Height, 6);
            Assert.Equal(marker.Line.Segments[0].Style.Face.BaselineOffset(size, size * lineHeight), marker.Baseline, 6);
        }
    }

    /// <summary>
    ///     Proves that a number gap of the contents makes the column of the numbers of a level as wide as the gap (per level, the
    ///     last entry for deeper levels), so that the titles start there and their wrapped lines hang there, that a gap that is
    ///     narrower than the widest number needs gives the widest number and one space, and that without the key the column is
    ///     the widest number and 0.6 em.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_NumberGap_WidensTheNumberColumnAndNeverNarrowsIt()
    {
        // Arrange
        var plain = DefaultTheme();
        var wide = TableTestSupport.BindTheme("navigation:\n  toc:\n    number-gap: [40, 60]\n", out var diagnostics);
        var narrow = TableTestSupport.BindTheme("navigation:\n  toc:\n    number-gap: 2\n", out _);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", Words(40), 2),
            new(NavKind.Heading, "c", "1.1.1", "Gamma", 3)
        ];
        static double TitleColumn(RowText line) => line.Line.Segments[0].Width + line.Line.Segments[1].Width;

        // Act
        var normal = EntryLines(plain, PartKind.Toc, marks);
        var stated = EntryLines(wide, PartKind.Toc, marks);
        var same = EntryLines(narrow, PartKind.Toc, marks);

        // Assert: the column of each level is as wide as its gap, the last gap serves level 3
        Assert.Empty(diagnostics);
        Assert.Equal(40, TitleColumn(stated[0]), 6);
        Assert.Equal(60, TitleColumn(stated[1]), 6);
        Assert.Equal(60, TitleColumn(stated[^1]), 6);
        Assert.Equal("Alpha", stated[0].Line.Segments[2].Text);

        // Assert: the lines of a wrapped title start where the first title started
        var wrapped = stated.Where(line => line.Line.Segments[0].Text != "1" && line.Line.Segments[0].Text != "1.1" && line.Line.Segments[0].Text != "1.1.1").ToList();
        Assert.NotEmpty(wrapped);
        Assert.All(wrapped, line => Assert.Equal(14 + 60, line.X, 6));

        // Assert: a gap that is smaller than the number needs gives the column of the number and one space (the title follows
        // its number by one space), and no gap at all the column of the number and 0.6 em
        Assert.Equal(Width("1") + Width(" "), TitleColumn(same[0]), 6);
        Assert.Equal(Width("1.1") + Width(" "), TitleColumn(same[1]), 6);
        Assert.Equal(Width("1") + (11 * 0.6), TitleColumn(normal[0]), 6);
        Assert.True(TitleColumn(same[0]) < TitleColumn(normal[0]));
    }

    /// <summary>
    ///     Proves that a theme that states the values that the new keys have by default (no letter spacing, the scale and family
    ///     of inline code, the line height of the body for the lists) lays out headings, paragraphs, lists, tables, and code with
    ///     exactly the same rows as a theme that states none of them, and that a theme that does state one differs.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TextFidelityDefaultsRestated_IsIdenticalToNoKeys()
    {
        // Arrange
        var none = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\n", out _);
        var restated = TableTestSupport.BindTheme(
            "heading-numbers: {enabled: true}\nstyles:\n  body: {letter-spacing: 0}\n  h1: {letter-spacing: 0}\n  table: {letter-spacing: 0}\n  inline-code: {scale: 0.9, font: Liberation Mono}\n  list: {line-height: 1.45}\n  spans: {unused: {bold: true, color: \"#1F5FBF\", letter-spacing: 1pt}}\n",
            out var diagnostics);
        var spaced = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\nstyles:\n  list: {line-height: 1.5}\n", out _);
        const string markdown = "# Alpha `lane`\n\nOrchard rows with `pear` trees, [brackets], {braces}, and a lone ] mark.\n\n- First note.\n- Second note that is long enough to wrap over more than one line of the page when it is set.\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n\n```text\nlet x = 1;\n```\n";
        static string Describe(IEnumerable<FlowRow> rows) => string.Join(
            "|",
            rows.Select(row => $"{row.GapBefore:F3},{row.Height:F3}," + string.Join(";", row.Items.OfType<RowText>().Select(text => $"{text.X:F3},{text.Top:F3},{text.Height:F3},{text.Baseline:F3},{text.Line.Width:F3},{string.Join("+", text.Line.Segments.Select(segment => $"{segment.Text}@{segment.Style.Size:F3}/{segment.Style.LetterSpacing:F3}"))}"))));

        // Act
        var before = Rows(TableTestSupport.Parse(markdown).Document, none);
        var after = Rows(TableTestSupport.Parse(markdown).Document, restated);
        var different = Rows(TableTestSupport.Parse(markdown).Document, spaced);

        // Assert
        Assert.Empty(diagnostics);
        Assert.NotEmpty(before);
        Assert.Equal(Describe(before), Describe(after));
        Assert.NotEqual(Describe(before), Describe(different));
    }

    /// <summary>
    ///     Proves that a span changes exactly what its character style states (weight, slant, color, panel, size, transform, and
    ///     letter spacing), for the text of the span only, in a paragraph, a heading, and a table cell, and that the words and
    ///     lines of the text stay those of the document.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Span_AppliesItsStyleToItsTextOnly()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "styles:\n  spans:\n    label: {bold: true}\n    ph: {color: \"#1F5FBF\", italic: true, background: \"#EEF3FB\"}\n    caps: {text-transform: uppercase, size: 50%, letter-spacing: 0.1em}\n",
            out var diagnostics);
        const string markdown = "Fill [the field]{.ph} and [note]{.caps} then [Label]{.label} end.\n\n# Title [Tinted]{.ph}\n\n| Name |\n|---|\n| [cell]{.label} |\n";

        // Act
        var rows = Rows(TableTestSupport.Parse(markdown).Document, theme);
        var texts = TextsOf(rows);
        var paragraph = texts[0].Line.Segments;

        // Assert: the paragraph is cut into the segments of the styles, in order, and says the same words
        Assert.Empty(diagnostics);
        Assert.Equal("Fill the field and NOTE then Label end.", texts[0].Line.Text);
        Assert.Equal(["Fill ", "the field", " and ", "NOTE", " then ", "Label", " end."], paragraph.Select(segment => segment.Text));
        var body = theme.Body.Text;
        Assert.Equal((body.Size, false, false, (Rgb?)null, 0d), (paragraph[0].Style.Size, paragraph[0].Style.Face.Bold, paragraph[0].Style.Face.Italic, paragraph[0].Style.Background, paragraph[0].Style.LetterSpacing));
        Assert.Equal((true, Rgb.FromHex("#1F5FBF"), (Rgb?)Rgb.FromHex("#EEF3FB")), (paragraph[1].Style.Face.Italic, paragraph[1].Style.Color, paragraph[1].Style.Background));
        Assert.Equal((body.Size * 0.5, body.Size * 0.5 * 0.1, body.Color), (paragraph[3].Style.Size, paragraph[3].Style.LetterSpacing, paragraph[3].Style.Color));
        Assert.True(paragraph[5].Style.Face.Bold);
        Assert.Equal(body.Color, paragraph[5].Style.Color);
        Assert.Equal(paragraph[0].Style, paragraph[6].Style);

        // Assert: the width of the line is the sum of the widths of its segments, with the spacing of the small capitals
        Assert.Equal(paragraph.Sum(segment => segment.Style.Measure(segment.Text)), texts[0].Line.Width, 6);

        // Assert: the heading and the table cell take the span over their own style
        var heading = texts.Single(text => text.Line.Text == "Title Tinted").Line.Segments;
        Assert.Equal((true, Rgb.FromHex("#1F5FBF")), (heading[1].Style.Face.Italic, heading[1].Style.Color));
        Assert.Equal(heading[0].Style.Size, heading[1].Style.Size);
        var cell = texts.Single(text => text.Line.Text == "cell").Line.Segments;
        Assert.True(cell[0].Style.Face.Bold);
    }

    /// <summary>
    ///     Proves that the innermost style wins: a span can force the weight and slant that emphasis or strong text set, a link
    ///     inside a span has the color of links, a span inside a link has the color of the span, and the properties that a span
    ///     does not state come from the text around it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Span_InnerStyleWins()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "styles:\n  spans:\n    plain: {bold: false, italic: false}\n    red: {color: \"#C00000\"}\n    serif: {font: Liberation Serif}\n",
            out var diagnostics);
        var link = new Link("https://example.com/", [new TextRun("site")]);
        var document = Doc(ParaOf(
            new Strong([new Span("plain", [new TextRun("regular")]), new TextRun(" bold")]),
            new Emphasis([new Span("plain", [new TextRun("upright")]), new TextRun(" slanted")]),
            new Span("red", [link, new TextRun(" tail")]),
            new Link("https://example.com/", [new Span("red", [new TextRun("inner")])]),
            new Strong([new Span("serif", [new TextRun("serif bold")])])));

        // Act
        var segments = TextsOf(Rows(document, theme)).SelectMany(text => text.Line.Segments).ToList();
        RunStyle Of(string text) => segments.Single(segment => segment.Text == text).Style;

        // Assert
        Assert.Empty(diagnostics);
        Assert.False(Of("regular").Face.Bold);
        Assert.True(Of(" bold").Face.Bold);
        Assert.False(Of("upright").Face.Italic);
        Assert.True(Of(" slanted").Face.Italic);
        Assert.Equal(theme.Link.Color, Of("site").Color);
        Assert.NotNull(Of("site").Link);
        Assert.Equal(Rgb.FromHex("#C00000"), Of(" tail").Color);
        Assert.Equal(Rgb.FromHex("#C00000"), Of("inner").Color);
        Assert.NotNull(Of("inner").Link);
        Assert.Equal(("Liberation Serif", true), (Of("serif bold").Face.Family, Of("serif bold").Face.Bold));
    }

    /// <summary>
    ///     Proves that a span with a class that the theme does not define draws its text as it is and is reported once for each
    ///     class (PM0036, a warning) with the source and line of the block, and that a defined class is not reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Span_UnknownClass_IsReportedOncePerClass()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  spans:\n    known: {bold: true}\n", out _);
        var document = Doc(
            ParaOf(new Span("ghost", [new TextRun("one")]), new TextRun(" "), new Span("known", [new TextRun("two")])),
            new Paragraph([new Span("ghost", [new TextRun("three")]), new Span("other", [new TextRun("four")])], Source, 5));
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.Layout(document);

        // Assert
        var reports = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.SpanClassUnknown).ToList();
        Assert.Equal(["ghost", "other"], reports.Select(d => Regex.Match(d.Message, "'([^']+)'", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups[1].Value));
        Assert.All(reports, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Equal((Source, 1), (reports[0].Source, reports[0].Line));
        Assert.Equal((Source, 5), (reports[1].Source, reports[1].Line));
        var segments = TextsOf(rows).SelectMany(text => text.Line.Segments).ToList();
        Assert.False(segments[0].Style.Face.Bold);
        Assert.Equal("one ", segments[0].Text);
        Assert.True(segments.Single(segment => segment.Text == "two").Style.Face.Bold);
    }

    /// <summary>
    ///     Proves that <c>ApplySpan</c> replaces exactly the values that the character style states, resolves a size and a
    ///     letter spacing that are multiples against the surrounding size and the size of the span, holds the spacing to the
    ///     range of the theme key, and gives back the style of the text around it for a style that states nothing.
    /// </summary>
    [Fact]
    public void BlockLayouter_ApplySpan_StatedValuesReplaceAndOthersAreKept()
    {
        // Arrange
        var fonts = FontLibrary.Default;
        var surrounding = new RunStyle(fonts.Resolve("Liberation Sans", false, false), 10, new Rgb(1, 2, 3), true, false, null, null, TextTransform.Lowercase, 0.5);

        // Act
        var same = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle());
        var sized = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle(Size: new SizeSpec(1.5, true), LetterSpacing: new SizeSpec(0.2, true)));
        var absolute = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle(Size: new SizeSpec(8, false), LetterSpacing: new SizeSpec(100, true), Transform: TextTransform.Uppercase, Color: new Rgb(9, 9, 9), Background: new Rgb(8, 8, 8), Weight: 700, Italic: true));
        var tight = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle(LetterSpacing: new SizeSpec(-9, false)));

        // Assert
        Assert.Equal(surrounding, same);
        Assert.Equal((15d, 3d), (sized.Size, sized.LetterSpacing));
        Assert.Equal(surrounding.Face, sized.Face);
        Assert.Equal((8d, 50d, TextTransform.Uppercase, new Rgb(9, 9, 9), (Rgb?)new Rgb(8, 8, 8)), (absolute.Size, absolute.LetterSpacing, absolute.Transform, absolute.Color, absolute.Background));
        Assert.True(absolute.Face.Bold);
        Assert.True(absolute.Face.Italic);
        Assert.True(absolute.Underline);
        Assert.Equal(-5, tight.LetterSpacing);
        Assert.Equal(TextTransform.Lowercase, tight.Transform);
    }

    /// <summary>
    ///     Proves that a theme that defines character styles and a document that never uses one lay out exactly the same rows,
    ///     with no report, and that a document with a span differs.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnusedSpans_LayOutAsBefore()
    {
        // Arrange
        var none = TableTestSupport.BindTheme("name: Plain\n", out _);
        var defined = TableTestSupport.BindTheme("styles:\n  spans: {label: {bold: true, size: 14, letter-spacing: 1pt}}\n", out var diagnostics);
        const string plainText = "Text with [brackets] and {braces} and a link [site](https://example.com/) and ]{ odd marks.\n";
        static string Describe(IEnumerable<FlowRow> rows) => string.Join("|", rows.Select(row => $"{row.GapBefore:F3},{row.Height:F3}," + string.Join(";", row.Items.OfType<RowText>().Select(text => $"{text.X:F3},{text.Baseline:F3},{text.Line.Width:F3},{string.Join("+", text.Line.Segments.Select(segment => $"{segment.Text}@{segment.Style.Size:F3}/{segment.Style.Face.Bold}"))}"))));

        // Act
        var before = Rows(TableTestSupport.Parse(plainText).Document, none);
        var after = Rows(TableTestSupport.Parse(plainText).Document, defined);
        var used = Rows(TableTestSupport.Parse("Text with [a label]{.label} here.\n").Document, defined);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(Describe(before), Describe(after));
        Assert.NotEqual(Describe(Rows(TableTestSupport.Parse("Text with a label here.\n").Document, defined)), Describe(used));
    }

    /// <summary>
    ///     Proves that a document with a span is read, laid out, and measured in a way that does not depend on the text around
    ///     the markers: field-like braces next to a span stay text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Span_NextToFieldLikeBraces_KeepsTheBraces()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  spans: {label: {bold: true}}\n", out _);

        // Act
        var texts = TextsOf(Rows(TableTestSupport.Parse("Use {title} then [{version}]{.label} now.\n").Document, theme));

        // Assert
        Assert.Equal("Use {title} then {version} now.", texts[0].Line.Text);
        Assert.True(texts[0].Line.Segments.Single(segment => segment.Text == "{version}").Style.Face.Bold);
    }

    /// <summary>
    ///     Proves that the letter spacing of a style is part of the width of every text of a contents entry (number,
    ///     title, leader, and page label), so that the page labels still end at the right edge and the leader still ends before
    ///     the widest label.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_LetterSpacing_IsPartOfEveryWidthAndLabelsStillEndAtTheEdge()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  body: {letter-spacing: 0.5}\n", out var diagnostics);
        NavMark[] marks = [new(NavKind.Heading, "a", "1", "Alpha", 1), new(NavKind.Heading, "b", "1.1", "Beta", 2)];

        // Act
        var spaced = EntryLines(theme, PartKind.Toc, marks);
        var plain = EntryLines(DefaultTheme(), PartKind.Toc, marks);

        // Assert: the run style carries the spacing and the label is as wide as its characters with spacing
        Assert.Empty(diagnostics);
        Assert.All(spaced.SelectMany(line => line.Line.Segments), segment => Assert.Equal(0.5, segment.Style.LetterSpacing));
        var label = spaced[0].Line.Segments[^1];
        Assert.Equal("7", label.Text);
        Assert.Equal(Width("7") + 0.5, label.Width, 6);

        // Assert: every line ends exactly at the right edge, with and without spacing
        Assert.All(spaced, line => Assert.Equal(theme.Page.ContentWidth, line.X + line.Line.Width, 3));
        Assert.All(plain, line => Assert.Equal(theme.Page.ContentWidth, line.X + line.Line.Width, 3));
        Assert.All(plain.SelectMany(line => line.Line.Segments), segment => Assert.Equal(0, segment.Style.LetterSpacing));
    }

    /// <summary>
    ///     Lays out a table of contents (or a list) of given entries and returns the rows of the entries, without the title.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="kind">The kind of the generated part.</param>
    /// <param name="marks">The entries.</param>
    /// <returns>The rows of the entries in order.</returns>
    private static List<FlowRow> EntryRows(Theme theme, PartKind kind, params NavMark[] marks)
    {
        var labels = marks.ToDictionary(mark => mark.Dest, _ => "7");
        return [.. new BlockLayouter(theme, FontLibrary.Default).LayoutGenerated(kind, null, 6, marks, labels, theme.Page.ContentWidth).Skip(1)];
    }

    /// <summary>
    ///     Describes rows by everything that a row draws, so that two layouts compare as a whole.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The description.</returns>
    private static string DescribeRows(IEnumerable<FlowRow> rows) => string.Join(
        "|",
        rows.Select(row => $"{row.GapBefore:F3},{row.TopSpace:F3},{row.Height:F3},{row.KeepWithNext},{row.GroupLine}/{row.GroupLineCount}," + string.Join(
            ";",
            row.Items.Select(item => item switch
            {
                RowText text => $"T{text.X:F3},{text.Top:F3},{text.Baseline:F3},{text.Line.Width:F3},{string.Join("+", text.Line.Segments.Select(segment => $"{segment.Text}@{segment.Style.Size:F3}/{segment.Style.LetterSpacing:F3}/{segment.Style.SmallCaps}/{segment.Width:F3}"))}",
                RowBox box => $"B{box.X:F3},{box.Top:F3},{box.Width:F3},{box.Height:F3},{box.Color}",
                RowStem stem => $"S{stem.X:F3},{stem.Width:F3},{stem.Bottom:F3},{stem.Color},{stem.JoinsPrevious}",
                _ => item.GetType().Name
            }))));

    /// <summary>
    ///     Proves that a drawn connector puts a stem and a tick before the first line of the entries of its levels only, at the
    ///     hand-computed positions (the stem at the indent of the entry, from the top of its row to the bottom of the tick, or
    ///     to the bottom of the row when an entry of its level follows, the tick 0.26 em above the baseline with the width of
    ///     the line, as long as the stated length), reserves its length
    ///     instead of a glyph so that the number and the title start that far to the right, hangs the wrapped lines there, and
    ///     leaves the lines ending at the right edge.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_ConnectorLine_DrawsStemAndTickAndReservesItsLength()
    {
        // Arrange
        var green = Rgb.FromHex("#2F6B3A");
        var theme = TableTestSupport.BindTheme("navigation:\n  toc:\n    connector: {style: line, color: \"#2F6B3A\", width: 0.75, length: 8, levels: [2]}\n", out var diagnostics);
        var plain = TableTestSupport.BindTheme("name: Plain\n", out _);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", "Beta", 2),
            new(NavKind.Heading, "c", "1.2", Words(40), 2)
        ];
        var entry = theme.GetTocEntryStyle(2).Text;
        var face = FontLibrary.Default.Resolve(entry.Family, entry.Bold, entry.Italic);
        var baseline = face.BaselineOffset(entry.Size, entry.LineHeight * entry.Size);
        var tickTop = baseline - (0.26 * entry.Size) - (0.75 / 2);

        // Act
        var rows = EntryRows(theme, PartKind.Toc, marks);
        var without = EntryRows(plain, PartKind.Toc, marks);

        // Assert: the top level has no connector, the entries of level 2 have the stem and the tick under their text
        Assert.Empty(diagnostics);
        Assert.IsType<RowText>(Assert.Single(rows[0].Items));
        Assert.Equal(3, rows[1].Items.Count);
        Assert.Equal(new RowStem(14, 0.75, rows[1].Height, green, true), rows[1].Items[0]);
        Assert.Equal(new RowBox(14, tickTop, 8, 0.75, green), rows[1].Items[1]);
        Assert.Equal(new RowStem(14, 0.75, tickTop + 0.75, green, true), rows[2].Items[0]);
        Assert.Equal(baseline, Assert.IsType<RowText>(rows[1].Items[2]).Baseline, 9);

        // Assert: no glyph, a space of the length of the connector stands before the number, and the title starts that far to the right
        var segments = rows[1].Items.OfType<RowText>().Single().Line.Segments;
        Assert.Equal((" ", 8d), (segments[0].Text, segments[0].Width));
        Assert.Equal("1.1", segments[1].Text);
        Assert.DoesNotContain(segments, segment => segment.Text.Contains('\u2514', StringComparison.Ordinal));
        static double TitleColumn(IReadOnlyList<LineSegment> line, int numberIndex) => line.Take(numberIndex + 2).Sum(segment => segment.Width);
        var unconnected = without[1].Items.OfType<RowText>().Single().Line.Segments;
        Assert.Equal(TitleColumn(unconnected, 0) + 8, TitleColumn(segments, 1), 6);

        // Assert: the wrapped lines of the third entry hang that far to the right, with the text only (no stem on a later line)
        var wrapped = rows.Skip(3).ToList();
        Assert.True(wrapped.Count > 1);
        Assert.All(wrapped, row => Assert.IsType<RowText>(Assert.Single(row.Items)));
        Assert.Equal(without[3].Items.OfType<RowText>().Single().X + 8, wrapped[0].Items.OfType<RowText>().Single().X, 6);
        Assert.Equal(3, rows[2].Items.Count);

        // Assert: the last line of every entry still ends at the right edge
        Assert.All(rows.Where(row => row.GroupLine == row.GroupLineCount - 1), row => Assert.Equal(theme.Page.ContentWidth, row.Items.OfType<RowText>().Single().X + row.Items.OfType<RowText>().Single().Line.Width, 3));
    }

    /// <summary>
    ///     Proves that the stem of a drawn connector runs on to the bottom of its row, and through every row of the deeper
    ///     entries (and the wrapped lines of its own entry) down to the next entry of its level, which ends at its tick, and that
    ///     it stops at the tick when a shallower entry comes first.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_ConnectorLine_RunsOnThroughDeeperEntriesToTheNextEntryOfItsLevel()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("navigation:\n  toc:\n    connector: {style: line, width: 0.5, length: 8, levels: [2, 3]}\n", out var diagnostics);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", Words(40), 2),
            new(NavKind.Heading, "c", "1.1.1", "Gamma", 3),
            new(NavKind.Heading, "d", "1.2", "Delta", 2),
            new(NavKind.Heading, "e", "1.2.1", "Epsilon", 3),
            new(NavKind.Heading, "f", "2", "Zeta", 1)
        ];

        // Act
        var rows = EntryRows(theme, PartKind.Toc, marks);

        // Assert: the long entry of level 2 runs on over its wrapped lines, and the child of level 3 has the stem of its parent too
        Assert.Empty(diagnostics);
        int RowOf(string text) => rows.ToList().FindIndex(row => row.Items.OfType<RowText>().Single().Line.Text.Contains(text, StringComparison.Ordinal));
        List<(double X, bool Full)> Stems(int index) => rows[index].Items.OfType<RowStem>().Select(stem => (stem.X, Math.Abs(stem.Bottom - rows[index].Height) < 1e-9)).ToList();
        var parent = RowOf("1.1 ");
        var child = RowOf("1.1.1");
        Assert.True(child > parent + 1);
        Assert.Empty(Stems(RowOf("1 Alpha")));
        Assert.Equal([(14d, true)], Stems(parent));
        for (var wrapped = parent + 1; wrapped < child; wrapped++)
        {
            Assert.Equal([(14d, true)], Stems(wrapped));
        }

        Assert.Equal([(14d, true), (28d, false)], Stems(child).OrderBy(stem => stem.X).ToList());

        // Assert: the entry of level 2 that follows ends that stem, and itself ends at its tick (an entry of level 1 comes
        // next), as does its child, and the entry of level 1 has none
        Assert.Equal([(14d, false)], Stems(RowOf("1.2 ")));
        Assert.Equal([(28d, false)], Stems(RowOf("1.2.1")));
        Assert.Empty(Stems(RowOf("2 Zeta")));
    }
    /// <summary>
    ///     Proves that a drawn connector without a length reserves one em of the entry (its font size) and that without a color
    ///     it is drawn in the color of the text of the entry, and that a theme that states glyph connectors keeps them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_ConnectorLine_DefaultLengthIsOneEmInTheColorOfTheEntry()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("navigation:\n  toc:\n    connector: {style: line}\n", out var diagnostics);
        var glyph = TableTestSupport.BindTheme("navigation:\n  toc:\n    connector: {glyph: \"\\u2514\", levels: [2]}\n", out _);
        NavMark[] marks = [new(NavKind.Heading, "b", "1.1", "Beta", 2), new(NavKind.Heading, "c", "1", "Alpha", 1)];
        var entry = theme.GetTocEntryStyle(2).Text;

        // Act
        var rows = EntryRows(theme, PartKind.Toc, marks);
        var glyphRows = EntryRows(glyph, PartKind.Toc, marks);

        // Assert: the box is one em long in the text color, and so is the space before the number
        Assert.Empty(diagnostics);
        var box = rows[0].Items.OfType<RowBox>().Single();
        Assert.Equal((entry.Size, 0.5, entry.Color), (box.Width, box.Height, box.Color));
        Assert.Equal(entry.Color, rows[0].Items.OfType<RowStem>().Single().Color);
        Assert.Equal(entry.Size, rows[0].Items.OfType<RowText>().Single().Line.Segments[0].Width);

        // Assert: the default levels are 2 to 6, so the entry of level 1 has none, and the glyph connector draws no hairline
        Assert.Empty(rows[1].Items.OfType<RowStem>());
        Assert.Empty(glyphRows.SelectMany(row => row.Items).OfType<RowStem>());
        Assert.Equal("\u2514 ", glyphRows[0].Items.OfType<RowText>().Single().Line.Segments[0].Text);
    }

    /// <summary>
    ///     Gets the segment of a line that is the leader of a stated spacing: the one that is made only of dots.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The index of the segment, or -1 when the line has no leader.</returns>
    private static int LeaderIndex(RowText line) =>
        line.Line.Segments.ToList().FindIndex(segment => segment.Text.Length > 0 && segment.Text.All(c => c == '.'));

    /// <summary>
    ///     Proves that a stated leader spacing sets the distance from one leader character to the next: with a spacing that
    ///     is less than the character (or 0) the characters are set solid, one advance apart, with a spacing above it they are
    ///     that far apart through the letter spacing of the segment, the number of characters is the most that fit before the
    ///     widest label and the page gap, and the leader ends at the same x on every entry.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_LeaderPitch_SetsTheDistanceAndEndsAtTheSameXOnEveryEntry()
    {
        // Arrange
        var plain = DefaultTheme();
        Theme With(double? spacing) => plain with { Navigation = plain.Navigation with { Toc = TocStyle.Default with { LeaderSpacing = spacing } } };
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", "Beta Row", 2),
            new(NavKind.Heading, "c", "1.1.1", Words(9), 3)
        ];
        var advance = Width(".");
        var leaderEnd = plain.Page.ContentWidth - Width("7") - 6;

        // Act
        var solid = EntryLines(With(0), PartKind.Toc, marks);
        var narrow = EntryLines(With(1), PartKind.Toc, marks);
        var wide = EntryLines(With(6), PartKind.Toc, marks);
        var normal = EntryLines(With(null), PartKind.Toc, marks);

        // Assert: spacing 0 and a spacing below the advance both set the characters solid, one advance apart
        foreach (var lines in new[] { solid, narrow })
        {
            Assert.Equal(3, lines.Count(line => LeaderIndex(line) >= 0));
            foreach (var line in lines)
            {
                var index = LeaderIndex(line);
                var leader = line.Line.Segments[index];
                Assert.Equal(0, leader.Style.LetterSpacing);
                Assert.Equal(leader.Text.Length * advance, leader.Width, 6);

                // The characters are the most that fit between the title and the end of the leader
                var start = line.X + line.Line.Segments.Take(index).Sum(segment => segment.Width);
                var titleEnd = line.X + line.Line.Segments.Take(index - 1).Sum(segment => segment.Width);
                Assert.Equal(leaderEnd, start + leader.Width, 3);
                Assert.True(start >= titleEnd - 0.001);
                Assert.True(start - advance < titleEnd);
            }
        }

        // Assert: a spacing above the advance is the pitch, made up by the letter spacing, and fewer characters fit
        foreach (var line in wide)
        {
            var index = LeaderIndex(line);
            var leader = line.Line.Segments[index];
            Assert.Equal(6 - advance, leader.Style.LetterSpacing);
            Assert.Equal(leader.Text.Length * 6, leader.Width, 6);
            Assert.Equal(leader.Style.Measure(leader.Text), leader.Width, 6);
            Assert.Equal(leaderEnd, line.X + line.Line.Segments.Take(index + 1).Sum(segment => segment.Width), 3);
        }

        for (var i = 0; i < marks.Length; i++)
        {
            var solidCount = solid[i].Line.Segments[LeaderIndex(solid[i])].Text.Length;
            Assert.True(solidCount > wide[i].Line.Segments[LeaderIndex(wide[i])].Text.Length);
            Assert.True(solidCount > normal[i].Line.Segments.Sum(segment => segment.Text.Count(c => c == '.')) - marks[i].Label.Count(c => c == '.'));
        }

        // Assert: the label still ends at the right edge, and the default leader is the dot and a space as before
        Assert.All(solid.Concat(narrow).Concat(wide).Concat(normal), line => Assert.Equal(plain.Page.ContentWidth, line.X + line.Line.Width, 3));
        Assert.All(normal, line => Assert.Contains(line.Line.Segments, segment => segment.Text.StartsWith(". . ", StringComparison.Ordinal)));
        Assert.Equal(-1, LeaderIndex(normal[0]));
    }

    /// <summary>
    ///     Proves that a leader that is a space draws no leader whatever the spacing says, and that the label still ends at the
    ///     right edge.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_LeaderPitch_SpaceLeaderDrawsNoLeader()
    {
        // Arrange
        var plain = DefaultTheme();
        var theme = plain with { Navigation = plain.Navigation with { Toc = TocStyle.Default with { Leader = " ", LeaderSpacing = 2 } } };
        NavMark[] marks = [new(NavKind.Heading, "a", "1", "Alpha", 1)];

        // Act
        var line = EntryLines(theme, PartKind.Toc, marks).Single();

        // Assert: the number, a space, the title, a space that reaches the label, and the label
        Assert.Equal(-1, LeaderIndex(line));
        Assert.DoesNotContain(line.Line.Segments, segment => segment.Text.Contains('.', StringComparison.Ordinal));
        Assert.Equal("7", line.Line.Segments[^1].Text);
        Assert.Equal(plain.Page.ContentWidth, line.X + line.Line.Width, 3);
    }

    /// <summary>
    ///     Proves the floor of a stated number gap: the column of a level is as wide as the gap, but never narrower than the
    ///     widest number of the level and one space of the entry font (a gap that already passes is kept as it is), and that
    ///     an entry without a number starts its title in the column of the numbers.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_NumberGap_FloorIsTheWidestNumberAndOneSpace()
    {
        // Arrange
        var floor = Width("123") + Width(" ");
        var zero = TableTestSupport.BindTheme("navigation:\n  toc:\n    number-gap: 0\n", out _);
        var below = TableTestSupport.BindTheme($"navigation:\n  toc:\n    number-gap: {(Width("123") + 1).ToString("R", System.Globalization.CultureInfo.InvariantCulture)}\n", out _);
        var exact = TableTestSupport.BindTheme($"navigation:\n  toc:\n    number-gap: {floor.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}\n", out _);
        var above = TableTestSupport.BindTheme("navigation:\n  toc:\n    number-gap: 90\n", out _);
        var none = TableTestSupport.BindTheme("name: Plain\n", out _);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "12", "Beta", 1),
            new(NavKind.Heading, "c", "123", "Gamma", 1),
            new(NavKind.Heading, "d", string.Empty, "Delta", 1)
        ];
        static double TitleColumn(FlowRow row) => row.Items.OfType<RowText>().Single().Line.Segments.Take(2).Sum(segment => segment.Width);

        // Act / Assert: a gap below what the widest number needs gives the widest number and one space, for every entry of the
        // level, and an entry without a number starts its title in that column
        foreach (var theme in new[] { zero, below })
        {
            var rows = EntryRows(theme, PartKind.Toc, marks);
            Assert.All(rows.Take(3), row => Assert.Equal(floor, TitleColumn(row), 6));
            Assert.Equal(floor, rows[3].Items.OfType<RowText>().Single().X, 6);
        }

        // Assert: a gap that already passes is kept, not replaced by the floor
        Assert.All(EntryRows(exact, PartKind.Toc, marks).Take(3), row => Assert.Equal(floor, TitleColumn(row), 6));
        Assert.All(EntryRows(above, PartKind.Toc, marks).Take(3), row => Assert.Equal(90, TitleColumn(row), 6));

        // Assert: without a number gap the column is the widest number and 0.6 em, as before
        Assert.All(EntryRows(none, PartKind.Toc, marks).Take(3), row => Assert.Equal(Width("123") + (11 * 0.6), TitleColumn(row), 6));
    }

    /// <summary>
    ///     Proves that a level whose entries have no number still has the column that the theme states for it (the title starts
    ///     there, and a wrapped line hangs there), also when other levels have numbers, and that without a number gap such a
    ///     level has no column.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_NumberGap_LevelWithoutNumbers_KeepsItsStatedColumn()
    {
        // Arrange
        var stated = TableTestSupport.BindTheme("navigation:\n  toc:\n    number-gap: [30, 50, 70]\n", out var diagnostics);
        var none = TableTestSupport.BindTheme("name: Plain\n", out _);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", string.Empty, "Preface", 1),
            new(NavKind.Heading, "b", "1.1", "Beta", 2),
            new(NavKind.Heading, "c", string.Empty, Words(40), 3),
            new(NavKind.Heading, "d", string.Empty, "Epilogue", 1)
        ];

        // Act
        var rows = EntryRows(stated, PartKind.Toc, marks);
        var plain = EntryRows(none, PartKind.Toc, marks);

        // Assert: the titles of the level without numbers start at its column, the level with numbers keeps its own
        Assert.Empty(diagnostics);
        Assert.Equal(30, rows[0].Items.OfType<RowText>().Single().X, 6);
        Assert.Equal("Preface", rows[0].Items.OfType<RowText>().Single().Line.Segments[0].Text);
        Assert.Equal(30, rows[^1].Items.OfType<RowText>().Single().X, 6);
        var level2 = rows[1].Items.OfType<RowText>().Single();
        Assert.Equal(14 + 50, level2.X + level2.Line.Segments[0].Width + level2.Line.Segments[1].Width, 6);

        // Assert: the wrapped lines of the long entry of the third level hang at 28 + 70 on every line
        var wrapped = rows.Skip(2).Take(rows.Count - 3).Select(row => row.Items.OfType<RowText>().Single()).ToList();
        Assert.True(wrapped.Count > 1);
        Assert.All(wrapped, line => Assert.Equal(28 + 70, line.X, 6));

        // Assert: without a number gap nothing is reserved for a level without numbers
        Assert.Equal(0, plain[0].Items.OfType<RowText>().Single().X, 6);
        Assert.Equal(0, plain[^1].Items.OfType<RowText>().Single().X, 6);
        Assert.Equal(28, plain[2].Items.OfType<RowText>().Single().X, 6);
    }

    /// <summary>
    ///     Proves that the leader glyph of the contents is made showable with the face of the entry like any other text, in the
    ///     dotted and in the pitched form: a glyph that the fonts cannot show is replaced by a question mark in every segment of
    ///     the leader, measured and drawn alike, and reported once however many entries have a leader.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_Leader_GlyphTheFontsCannotShow_IsReplacedAndReportedOnce()
    {
        // Arrange
        NavMark[] marks = [new(NavKind.Heading, "a", "1", "Alpha", 1), new(NavKind.Heading, "b", "2", "Beta", 1)];
        var labels = marks.ToDictionary(mark => mark.Dest, _ => "7");
        var dotted = TableTestSupport.BindTheme("navigation:\n  toc:\n    leader: \"\\u4E2D\"\n", out var diagnostics);
        var pitched = TableTestSupport.BindTheme("navigation:\n  toc:\n    leader: {glyph: \"\\u4E2D\", spacing: 6}\n", out _);
        var reference = TableTestSupport.BindTheme("navigation:\n  toc:\n    leader: \"?\"\n", out _);
        var referencePitched = TableTestSupport.BindTheme("navigation:\n  toc:\n    leader: {glyph: \"?\", spacing: 6}\n", out _);
        List<RowText> Lines(Theme theme, out BlockLayouter layouter)
        {
            layouter = new BlockLayouter(theme, FontLibrary.Default);
            return [.. layouter.LayoutGenerated(PartKind.Toc, null, 6, marks, labels, theme.Page.ContentWidth).Skip(1).Select(row => row.Items.OfType<RowText>().Single())];
        }

        // Act
        var dottedLines = Lines(dotted, out var dottedLayouter);
        var pitchedLines = Lines(pitched, out var pitchedLayouter);
        var dottedReference = Lines(reference, out _);
        var pitchedReference = Lines(referencePitched, out _);

        // Assert: the leader is made of question marks, as wide as the leader of a theme that states them, and nothing is drawn as the glyph
        Assert.Empty(diagnostics);
        Assert.All(dottedLines.Concat(pitchedLines).SelectMany(line => line.Line.Segments), segment => Assert.DoesNotContain('\u4E2D', segment.Text));
        Assert.All(dottedLines.Concat(pitchedLines), line => Assert.Contains(line.Line.Segments, segment => segment.Text.Contains('?', StringComparison.Ordinal)));
        Assert.Equal(dottedReference.Select(line => line.Line.Text), dottedLines.Select(line => line.Line.Text));
        Assert.Equal(pitchedReference.Select(line => line.Line.Text), pitchedLines.Select(line => line.Line.Text));
        Assert.Equal(pitchedReference.Select(line => line.Line.Width), pitchedLines.Select(line => line.Line.Width));
        Assert.All(dottedLines.Concat(pitchedLines), line => Assert.Equal(dotted.Page.ContentWidth, line.X + line.Line.Width, 3));

        // Assert: one warning for the glyph in each layout, however many entries use it
        foreach (var layouter in new[] { dottedLayouter, pitchedLayouter })
        {
            var warning = Assert.Single(layouter.Diagnostics);
            Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph), (warning.Severity, warning.Code));
            Assert.Contains("U+4E2D", warning.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a theme that states every new key at its default lays out the contents with exactly the same rows as a
    ///     theme that states none: the leader as a map with a glyph only, a glyph connector with its style stated, the variant
    ///     normal at its default small capitals size, and (where the key is accepted) no kept space at the top.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_FidelityPolishDefaultsRestated_IsIdenticalToNoKeys()
    {
        // Arrange
        const string connector = "navigation:\n  toc:\n    connector: {glyph: \"\\u2514\", levels: [2]}\n";
        var none = TableTestSupport.BindTheme(connector, out _);
        var restated = TableTestSupport.BindTheme(
            "navigation:\n  toc:\n    leader: {glyph: \".\"}\n    connector: {style: glyph, glyph: \"\\u2514\", levels: [2]}\n"
            + "styles:\n  toc-title: {font-variant: normal, small-caps-size: 80%, keep-space-at-top: false}\n  toc-1: {font-variant: normal, small-caps-size: 0.8em, keep-space-at-top: false}\n  toc-2: {font-variant: normal, small-caps-size: 80%, keep-space-at-top: false}\n",
            out var diagnostics);
        var changed = TableTestSupport.BindTheme(connector + "styles:\n  toc-2: {font-variant: small-caps}\n", out _);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", "Beta Row", 2),
            new(NavKind.Heading, "c", "1.1.1", Words(30), 3)
        ];

        // Act
        var before = new BlockLayouter(none, FontLibrary.Default).LayoutGenerated(PartKind.Toc, null, 6, marks, marks.ToDictionary(mark => mark.Dest, _ => "7"), none.Page.ContentWidth);
        var after = new BlockLayouter(restated, FontLibrary.Default).LayoutGenerated(PartKind.Toc, null, 6, marks, marks.ToDictionary(mark => mark.Dest, _ => "7"), restated.Page.ContentWidth);
        var different = EntryRows(changed, PartKind.Toc, marks);

        // Assert: the rows are the same, no row has kept space or a connector line, and a changed variant differs
        Assert.Empty(diagnostics);
        Assert.Equal(DescribeRows(before), DescribeRows(after));
        Assert.All(after, row => Assert.Equal(0, row.TopSpace));
        Assert.DoesNotContain(after.SelectMany(row => row.Items), item => item is RowStem);
        Assert.NotEqual(DescribeRows(before.Skip(1)), DescribeRows(different));
    }

    /// <summary>
    ///     Proves that a theme that states the variant, the small capitals size, and the kept space of the text styles at their
    ///     defaults lays out headings, paragraphs, lists, tables with their captions, and code with exactly the same rows as a
    ///     theme that states none of them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FidelityPolishDefaultsRestated_IsIdenticalToNoKeys()
    {
        // Arrange
        var none = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\n", out _);
        const string keys = "font-variant: normal, small-caps-size: 80%";
        var restated = TableTestSupport.BindTheme(
            $"heading-numbers: {{enabled: true}}\nstyles:\n  body: {{{keys}, keep-space-at-top: false}}\n  h1: {{{keys}, keep-space-at-top: false}}\n  h2: {{{keys}}}\n  table: {{{keys}}}\n  caption: {{{keys}}}\n  spans: {{unused: {{{keys}}}}}\n",
            out var diagnostics);
        var kept = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\nstyles:\n  h1: {space-before: 20, keep-space-at-top: true}\n", out _);
        const string markdown = "# Alpha Grove\n\nOrchard rows with trees.\n\n## Beta Row\n\n- First note.\n- Second note.\n\nTable: Pear sizes\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n\n```text\nlet x = 1;\n```\n";

        // Act
        var before = Rows(TableTestSupport.Parse(markdown).Document, none);
        var after = Rows(TableTestSupport.Parse(markdown).Document, restated);
        var different = Rows(TableTestSupport.Parse(markdown).Document, kept);

        // Assert
        Assert.Empty(diagnostics);
        Assert.NotEmpty(before);
        Assert.Equal(DescribeRows(before), DescribeRows(after));
        Assert.All(after, row => Assert.Equal(0, row.TopSpace));
        Assert.NotEqual(DescribeRows(before), DescribeRows(different));
    }

    /// <summary>
    ///     Proves that a style that keeps its space at the top of a page gives the first row of its block, and only that row,
    ///     the space before of its own style (not the larger space that the block above it leaves), that a style without the
    ///     key gives no row any, that continuation lines and the rows of a caption have none, and that the title of a table of
    ///     contents takes the key from the level 1 heading while its entries do not.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_KeepSpaceAtTop_SetsTopSpaceOnTheFirstRowOfTheBlockOnly()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  body: {space-before: 9, space-after: 50, keep-space-at-top: true}\n  h1: {space-before: 36, keep-space-at-top: true}\n  h2: {space-before: 20}\n", out var diagnostics);
        var plain = TableTestSupport.BindTheme("styles:\n  body: {space-before: 9, space-after: 50}\n  h1: {space-before: 36}\n", out _);
        var document = Doc(Para(Words(60)), Head(1, Words(12)), Head(2, "Beta Row"), Para("Last line."));

        // Act
        var rows = Rows(document, theme).ToList();
        var without = Rows(document, plain).ToList();

        // Assert: a paragraph of several lines has the space of the body on its first line only
        Assert.Empty(diagnostics);
        var firstParagraph = rows.TakeWhile(row => row.GroupLineCount > 1 && row.Items.OfType<RowText>().Single().Node.Kind == StructureKind.Paragraph).ToList();
        Assert.True(firstParagraph.Count > 2);
        Assert.Equal([9d, .. Enumerable.Repeat(0d, firstParagraph.Count - 1)], firstParagraph.Select(row => row.TopSpace));

        // Assert: the heading that follows has its own 36 points as the space at the top of a page, while the space above it
        // is the 50 points that the paragraph leaves below it; a style that asks for nothing has none
        var heading = rows.Where(row => row.Items.OfType<RowText>().Single().Node.Kind == StructureKind.Heading).ToList();
        Assert.Equal([36d, 0d], [heading[0].TopSpace, heading[^1].TopSpace]);
        Assert.Equal(50, heading[0].GapBefore);
        Assert.All(heading.Skip(1), row => Assert.Equal(0, row.TopSpace));
        Assert.Equal(9, rows[^1].TopSpace);
        Assert.All(without, row => Assert.Equal(0, row.TopSpace));

        // Assert: the title of the contents has the key of the level 1 heading, its entries and the rest of the list have none
        var generated = new BlockLayouter(theme, FontLibrary.Default).LayoutGenerated(
            PartKind.Toc,
            null,
            6,
            [new NavMark(NavKind.Heading, "a", "1", "Alpha", 1), new NavMark(NavKind.Heading, "b", "1.1", "Beta", 2)],
            new Dictionary<string, string>(),
            theme.Page.ContentWidth);
        Assert.True(theme.TocTitleStyle.KeepSpaceAtTop);
        Assert.Equal(36, generated[0].TopSpace);
        Assert.All(generated.Skip(1), row => Assert.Equal(0, row.TopSpace));
        Assert.Equal(0, new BlockLayouter(plain, FontLibrary.Default).LayoutGenerated(PartKind.Toc, null, 6, [new NavMark(NavKind.Heading, "a", "1", "Alpha", 1)], new Dictionary<string, string>(), plain.Page.ContentWidth)[0].TopSpace);

        // Assert: a caption does not take the flag of the body
        var table = Rows(TableTestSupport.Parse("Table: Pear sizes\n\n| Fruit |\n|---|\n| pip |\n").Document, theme);
        Assert.All(table, row => Assert.Equal(0, row.TopSpace));
    }

    /// <summary>
    ///     Proves that a span with <c>font-variant: normal</c> draws its text as written inside text that is small capitals,
    ///     that a span can turn the capitals on with a size of its own inside text that is not, and that the pieces of the text
    ///     around the span stay what they are.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Span_FontVariantNormalResetsAndSmallCapsTurnsOn()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "styles:\n  body: {font-variant: small-caps}\n  spans:\n    plain: {font-variant: normal}\n    tiny: {font-variant: small-caps, small-caps-size: 60%}\n    bigger: {small-caps-size: 90%}\n",
            out var diagnostics);
        var off = TableTestSupport.BindTheme("styles:\n  spans:\n    tiny: {font-variant: small-caps, small-caps-size: 60%}\n", out _);

        // Act
        var inside = TextsOf(Rows(TableTestSupport.Parse("Pear [beta]{.plain} and [gamma]{.tiny} [delta]{.bigger}\n").Document, theme)).Single().Line.Segments;
        var outside = TextsOf(Rows(TableTestSupport.Parse("Alpha [gamma]{.tiny} end\n").Document, off)).Single().Line.Segments;

        // Assert: the span with the normal variant is lower case at the full size and merges with the plain spaces around it
        Assert.Empty(diagnostics);
        Assert.Equal(["P", "EAR", " beta ", "AND", " ", "GAMMA", " ", "DELTA"], inside.Select(segment => segment.Text));
        Assert.Equal([11d, 11 * 0.8, 11, 11 * 0.8, 11, 11 * 0.6, 11, 11 * 0.9], inside.Select(segment => segment.Style.Size));
        Assert.All(inside, segment => Assert.False(segment.Style.SmallCaps));

        // Assert: a span that turns the variant on makes its text capitals at its own size, and the text around it stays as written
        Assert.Equal(["Alpha ", "GAMMA", " end"], outside.Select(segment => segment.Text));
        Assert.Equal([11d, 11 * 0.6, 11], outside.Select(segment => segment.Style.Size));
    }

    /// <summary>
    ///     Proves that small capitals reach the text of headings, paragraphs, the cells and the header of a table, and its
    ///     caption: each lower case letter is a capital at the small size of its style (80% for the default, the size of the
    ///     style where it states one), everything else keeps the full size, every segment is as wide as it is measured, and a
    ///     line is as wide as its segments.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_SmallCaps_HeadingsParagraphsTableCellsAndCaptions_SplitAtTheSmallSize()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "styles:\n  h1: {font-variant: small-caps, small-caps-size: 75%}\n  body: {font-variant: small-caps}\n  table: {font-variant: small-caps}\n  caption: {font-variant: small-caps, small-caps-size: 0.5em}\n",
            out var diagnostics);
        const string markdown = "# Pear Grove\n\nTable: Pear sizes\n\n| Pear | Weight |\n|---|---|\n| pip | kin |\n\nPlain text 42.\n";

        // Act
        var texts = TextsOf(Rows(TableTestSupport.Parse(markdown).Document, theme));
        RowText Line(string text) => texts.Single(item => item.Line.Text == text);

        // Assert: the heading, the caption, the header, a cell, and a paragraph
        Assert.Empty(diagnostics);
        var cellSize = Line("PEAR").Line.Segments[0].Style.Size;
        AssertPieces(Line("PEAR GROVE"), ["P", "EAR", " G", "ROVE"], 0.75, null);
        AssertPieces(Line("TABLE 1: PEAR SIZES"), null, 0.5, null);
        AssertPieces(Line("PEAR"), ["P", "EAR"], 0.8, null);
        AssertPieces(Line("PIP"), ["PIP"], 0.8, cellSize);
        AssertPieces(Line("PLAIN TEXT 42."), ["P", "LAIN", " ", "TEXT", " 42."], 0.8, null);

        static void AssertPieces(RowText line, string[]? expected, double scale, double? fullSize)
        {
            var segments = line.Line.Segments;
            if (expected is not null)
            {
                Assert.Equal(expected, segments.Select(segment => segment.Text));
            }

            // Every piece is the full size or the scaled size, and some piece is scaled
            var full = fullSize ?? segments.Max(segment => segment.Style.Size);
            Assert.All(segments, segment => Assert.True(Math.Abs(segment.Style.Size - full) < 1e-9 || Math.Abs(segment.Style.Size - (full * scale)) < 1e-9, $"{segment.Text} {segment.Style.Size}"));
            Assert.Contains(segments, segment => Math.Abs(segment.Style.Size - (full * scale)) < 1e-9);
            Assert.All(segments, segment => Assert.Equal(segment.Style.Measure(segment.Text), segment.Width, 9));
            Assert.Equal(segments.Sum(segment => segment.Width), line.Line.Width, 9);
            Assert.All(segments, segment => Assert.False(segment.Style.SmallCaps));
        }
    }

    /// <summary>
    ///     Proves that small capitals of a contents level change the title of its entries only: the number, the leader, and
    ///     the page label are drawn as they are made, the lines of a long title wrap by the width of the pieces, and every
    ///     line still ends at the right edge.
    /// </summary>
    [Fact]
    public void BlockLayouter_Toc_SmallCaps_SplitsTitlesButNotNumbersLeadersOrLabels()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  toc-2: {font-variant: small-caps}\n", out var diagnostics);
        NavMark[] marks =
        [
            new(NavKind.Heading, "a", "1", "Alpha", 1),
            new(NavKind.Heading, "b", "1.1", "Beta Row", 2),
            new(NavKind.Heading, "c", "1.2", Words(40), 2)
        ];

        // Act
        var lines = EntryLines(theme, PartKind.Toc, marks);
        var size = theme.GetTocEntryStyle(2).Text.Size;
        var beta = lines[1].Line.Segments;

        // Assert: level 1 is as written, level 2 has its title in pieces after the number and the space that follows it
        Assert.Empty(diagnostics);
        Assert.Contains(lines[0].Line.Segments, segment => segment.Text == "Alpha");
        Assert.Equal(["1.1", " ", "B", "ETA", " R", "OW"], beta.Take(6).Select(segment => segment.Text));
        Assert.Equal([size, size, size, size * 0.8, size, size * 0.8], beta.Take(6).Select(segment => segment.Style.Size));
        Assert.Equal(Width("1.1"), beta[0].Width, 6);

        // Assert: the leader and the label are whole and unsplit, and every width is that of its text
        Assert.Equal("7", beta[^1].Text);
        Assert.Equal(Width("7"), beta[^1].Width, 6);
        Assert.StartsWith(". ", beta.Single(segment => segment.Text.StartsWith('.')).Text, StringComparison.Ordinal);
        Assert.All(lines, line => Assert.Equal(line.Line.Segments.Sum(segment => segment.Width), line.Line.Width, 6));
        Assert.All(lines.Where(line => line.Line.Segments[^1].Text == "7"), line => Assert.Equal(theme.Page.ContentWidth, line.X + line.Line.Width, 3));

        // Assert: the long title wraps over several lines that all fit
        Assert.True(lines.Count > 3);
        Assert.All(lines, line => Assert.True(line.X + line.Line.Width <= theme.Page.ContentWidth + 0.001));
    }
}
