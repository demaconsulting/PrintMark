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
    ///     Proves that characters the fonts cannot show are replaced by a question mark and reported as a warning once
    ///     per distinct character, with the source and line of the first place they appear.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnshowableCharacters_AreReplacedAndReportedOncePerCharacter()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var document = Doc(Para("ok \u2603 and \u2603 and \U0001F600", 4), Para("again \u2603 and \U0001F600", 9));

        // Act
        var texts = TextsOf(layouter.Layout(document));

        // Assert: the text is made showable, and each distinct character is reported once at its first place
        Assert.Equal(["ok ? and ? and ?", "again ? and ?"], texts.Select(text => text.Line.Text).ToArray());
        Assert.Equal(2, layouter.Diagnostics.Count);
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticCodes.UnencodableCharacter, d.Code));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(Source, d.Source));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(4, d.Line));
        Assert.Contains("U+2603", layouter.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("U+1F600", layouter.Diagnostics[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a symbol replaced by a look-alike is reported as a warning (PM0035) once per distinct symbol, like a
    ///     character replaced by a question mark, with the source and line of the first place, and that the text shows
    ///     the look-alike and the selector of the symbol is dropped without a report of its own.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_SubstitutedSymbols_AreReportedAsWarningOncePerSymbol()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var document = Doc(Para("ok \u2713 and \u2713 and \u274C", 4), Para("again \u2713 \u26A0\uFE0F", 9));

        // Act
        var texts = TextsOf(layouter.Layout(document));

        // Assert: substitutes are drawn, the selector is dropped, and each distinct symbol is reported once at its first place
        Assert.Equal(["ok \u221A and \u221A and \u00D7", "again \u221A !"], texts.Select(text => text.Line.Text).ToArray());
        Assert.Equal(3, layouter.Diagnostics.Count);
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticCodes.SymbolSubstituted, d.Code));
        Assert.Equal([4, 4, 9], layouter.Diagnostics.Select(d => d.Line));
        Assert.Contains("U+2713", layouter.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("U+274C", layouter.Diagnostics[1].Message, StringComparison.Ordinal);
        Assert.Contains("U+26A0", layouter.Diagnostics[2].Message, StringComparison.Ordinal);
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
    ///     Proves that the characters that a face cannot show are replaced and reported once per distinct character
    ///     counted over the unshowable and the substituted ones together: a question mark and a look-alike each produce
    ///     one warning, the invisible selector of a replaced symbol none.
    /// </summary>
    [Fact]
    public void BlockLayouter_MakeShowable_MixedUnsupportedCharacters_WarnsOncePerDistinctCharacter()
    {
        // Arrange
        var layouter = new BlockLayouter(DefaultTheme(), FontLibrary.Default);
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);

        // Act
        var first = layouter.MakeShowable(face, "\u2713 \u2603 \u26A0\uFE0F zero" + "\u200B" + "width", "a.md", 3);
        var second = layouter.MakeShowable(face, "\u2713 \u2603 again", "a.md", 8);

        // Assert
        Assert.Equal("\u221A ? ! zero" + "\u200B" + "width", first);
        Assert.Equal("\u221A ? again", second);
        Assert.Equal(3, layouter.Diagnostics.Count);
        Assert.All(layouter.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(layouter.Diagnostics, d => Assert.Equal(3, d.Line));
    }

    /// <summary>
    ///     Proves that characters that cannot be shown in code and in list markers are handled too.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_UnshowableCharactersInCodeAndBullets_AreReplaced()
    {
        // Arrange: a theme whose bullet cannot be shown
        var theme = DefaultTheme();
        theme = theme with { List = theme.List with { Bullets = ["\u2603"] } };

        // Act
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var texts = TextsOf(layouter.Layout(Doc(Code("ok \u2603"), ListOf(false, true, "item"))));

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
        var document = Doc(Head(1, "Title"), Para("text \u2713"));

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
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document;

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
        var absolute = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle(Size: new SizeSpec(8, false), LetterSpacing: new SizeSpec(100, true), Transform: TextTransform.Uppercase, Color: new Rgb(9, 9, 9), Background: new Rgb(8, 8, 8), Bold: true, Italic: true));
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
}
