using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests for Layout: documents (built from the document model) go through the whole layout
///     subsystem, from fonts and line breaking to pages, with the built-in theme, and the tests assert on the boxes
///     that come out, the way the renderer consumes them.
/// </summary>
public class LayoutSubsystemTests
{
    /// <summary>
    ///     A block kind that layout does not know, to prove that the subsystem survives it.
    /// </summary>
    /// <param name="SourceName">Name of the source.</param>
    /// <param name="Line">Line of the block.</param>
    private sealed record UnknownBlock(string SourceName, int Line) : Block(SourceName, Line);

    /// <summary>
    ///     Builds a document that uses every kind of block, long enough to span several pages.
    /// </summary>
    /// <returns>The document.</returns>
    private static Document MixedDocument() => Doc(
        Head(1, "Chapter"),
        Para(Words(300)),
        Head(2, "Section"),
        ListOf(false, true, Words(20), Words(30)),
        Quote(Para(Words(40)), Para("second")),
        Code(string.Join('\n', Enumerable.Range(1, 30).Select(i => $"code line {i}"))),
        Rule(),
        ListOf(true, false, "one", "two"),
        Para(Words(500)));

    /// <summary>
    ///     Proves that every box of a mixed document lies inside the page and that content boxes lie inside the content
    ///     area, on every page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_MixedDocument_PlacesEveryBoxInsideContentArea()
    {
        // Arrange
        var theme = DefaultTheme();
        var margins = theme.Page.Margins;

        // Act
        var layout = Paginator.Paginate(MixedDocument(), theme, FontLibrary.Default, "Mixed");

        // Assert
        Assert.True(layout.PageCount > 1);
        var content = layout.Pages.SelectMany(page => page.Items).Where(item => item is not PlacedText { Role: not ItemRole.Content }).ToList();
        Assert.NotEmpty(content);
        Assert.All(content, item =>
        {
            Assert.True(item.Bounds.X >= margins.Left - 0.001);
            Assert.True(item.Bounds.Right <= theme.Page.Width - margins.Right + 0.001);
            Assert.True(item.Bounds.Y >= margins.Top - 0.001);
            Assert.True(item.Bounds.Bottom <= theme.Page.Height - margins.Bottom + 0.001);
        });

        // Assert: the content area also excludes the running header and footer of every page
        foreach (var page in layout.Pages)
        {
            var header = page.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header);
            var footer = page.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer);
            var pageContent = page.Items.Where(item => item is not PlacedText { Role: not ItemRole.Content }).ToList();
            Assert.All(pageContent, item => Assert.True(item.Bounds.Y >= header.Bounds.Bottom - 0.001, $"page {page.Number}"));
            Assert.All(pageContent, item => Assert.True(item.Bounds.Bottom <= footer.Bounds.Y + 0.001, $"page {page.Number}"));
        }
    }

    /// <summary>
    ///     Proves that the blocks of a document are separated by the spacing of the theme: the space between two
    ///     paragraphs is the larger of the space below the first and the space above the second.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_Blocks_AreSeparatedByThemeSpacing()
    {
        // Arrange: a theme with distinct spacing around paragraphs, so that the rule (the larger value) is visible
        var theme = DefaultTheme();
        theme = theme with { Body = theme.Body with { SpaceBefore = 3, SpaceAfter = 11 } };

        // Act
        var page = Paginator.Paginate(Doc(Para("one"), Para("two")), theme, FontLibrary.Default, "t").Pages[0];

        // Assert
        var lines = ContentOf(page);
        Assert.Equal(11, lines[1].Bounds.Y - lines[0].Bounds.Bottom, 6);
    }

    /// <summary>
    ///     Proves that the page geometry follows the theme: A4 pages are taller and narrower than Letter pages, and the
    ///     lines are laid out for the content width of the page size.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PageSizes_UseThemePageGeometry()
    {
        // Arrange
        var letter = BuiltInTheme.Create(PageSize.Letter);
        var a4 = BuiltInTheme.Create(PageSize.A4);
        var document = Doc(Para(Words(200)));

        // Act
        var letterLayout = Paginator.Paginate(document, letter, FontLibrary.Default, "t");
        var a4Layout = Paginator.Paginate(document, a4, FontLibrary.Default, "t");

        // Assert
        Assert.Equal(612, letterLayout.Setup.Width);
        Assert.Equal(595.28, a4Layout.Setup.Width);
        Assert.True(a4Layout.Setup.Height > letterLayout.Setup.Height);
        Assert.All(ContentOf(letterLayout.Pages[0]), line => Assert.True(line.Bounds.Width <= letter.Page.ContentWidth + 0.001));
        Assert.All(ContentOf(a4Layout.Pages[0]), line => Assert.True(line.Bounds.Width <= a4.Page.ContentWidth + 0.001));
        Assert.True(ContentLines(a4Layout).Count >= ContentLines(letterLayout).Count);
    }

    /// <summary>
    ///     Proves that a long paragraph is wrapped into lines that fit between the margins, that explicit line breaks
    ///     are honored, and that no word is lost or reordered.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_LongParagraph_WrapsInsideContentWidthKeepingAllWords()
    {
        // Arrange
        var theme = DefaultTheme();
        var text = Words(150);
        var paragraph = ParaOf(new TextRun(text), new HardBreak(), new TextRun("after the break"));

        // Act
        var lines = ContentOf(Paginator.Paginate(Doc(paragraph), theme, FontLibrary.Default, "t").Pages[0]);

        // Assert: several lines, all inside the margins, the explicit break starts a new line, and all words survive
        Assert.True(lines.Count > 4);
        Assert.All(lines, line => Assert.True(line.Bounds.Width <= theme.Page.ContentWidth + 0.001));
        Assert.Equal("after the break", lines[^1].Text);
        Assert.Equal(text, string.Join(' ', lines.Take(lines.Count - 1).Select(line => line.Text)));
    }

    /// <summary>
    ///     Proves that layout does not fail on content it cannot handle: a block of an unknown kind is skipped with a
    ///     warning and rows taller than the page are still all placed.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_OversizedAndUnknownContent_StillLaysOutEverything()
    {
        // Arrange: a page whose content area (10 points) is shorter than a line, and a block kind that is not known
        var theme = DefaultTheme() with { Page = new PageSetup(612, 110, new Insets(50, 72, 50, 72)) };
        var document = Doc(Para("first"), new UnknownBlock("unknown.md", 5), Head(1, "second"), Code("a\nb"));

        // Act
        var layout = Paginator.Paginate(document, theme, FontLibrary.Default, "t");

        // Assert: every known block is present, one row per page at worst, and the unknown block is reported
        Assert.Equal(["first", "second", "a", "b"], ContentLines(layout).ToArray());
        Assert.Equal(4, layout.PageCount);
        var diagnostic = Assert.Single(layout.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("unknown.md", diagnostic.Source);
        Assert.Equal(5, diagnostic.Line);
    }

    /// <summary>
    ///     Proves that a document without content still has one page, with the running header and footer.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_EmptyDocument_HasOnePage()
    {
        // Act
        var layout = Paginate(Doc());

        // Assert
        var page = Assert.Single(layout.Pages);
        Assert.Equal(1, page.Number);
        Assert.Empty(ContentOf(page));
        Assert.Equal(2, page.Items.OfType<PlacedText>().Count(text => text.Role != ItemRole.Content));
    }

    /// <summary>
    ///     Proves that very deeply nested lists and quotations stay inside the content area: whatever the nesting, no
    ///     box reaches past the margins and no text is lost.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_DeeplyNestedContent_StaysInsideContentArea()
    {
        // Arrange: thirty levels of nested lists and of nested quotations around a paragraph and some code
        Block list = Para("list core");
        Block quote = Code("quote core");
        for (var i = 0; i < 30; i++)
        {
            list = new ListBlock(false, 1, true, [Item(Para("level " + i), list)], Source, 1);
            quote = Quote(quote);
        }

        var theme = DefaultTheme();
        var margins = theme.Page.Margins;

        // Act
        var layout = Paginator.Paginate(Doc(list, quote), theme, FontLibrary.Default, "t");

        // Assert: every content box is between the margins, and the innermost text is all there
        var content = layout.Pages.SelectMany(page => page.Items).Where(item => item is not PlacedText { Role: not ItemRole.Content }).ToList();
        Assert.All(content, item =>
        {
            Assert.True(item.Bounds.X >= margins.Left - 0.001, $"{item}");
            Assert.True(item.Bounds.Right <= theme.Page.Width - margins.Right + 0.001, $"{item}");
        });
        var text = string.Concat(layout.Pages.SelectMany(ContentOf).Select(line => line.Text)).Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains("list core".Replace(" ", string.Empty, StringComparison.Ordinal), text, StringComparison.Ordinal);
        Assert.Contains("quote core".Replace(" ", string.Empty, StringComparison.Ordinal), text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that headings are drawn in sizes that fall with the level, in the document order, and that no page of
    ///     a long document ends with a heading.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_Headings_SizedByLevelAndKeptWithText()
    {
        // Arrange: many sections so that headings land at page ends in some position
        var blocks = new List<Block>();
        for (var i = 0; i < 40; i++)
        {
            blocks.Add(Head((i % 3) + 1, $"Heading {i}"));
            blocks.Add(Para(Words(35 + ((i * 11) % 60))));
        }

        // Act
        var layout = Paginator.Paginate(Doc(blocks.ToArray()), DefaultTheme(), FontLibrary.Default, "t");

        // Assert: sizes fall with the level
        var headings = layout.Pages.SelectMany(ContentOf).Where(text => text.Node!.Kind == StructureKind.Heading).ToList();
        Assert.Equal(40, headings.Count);
        var sizeByLevel = headings.GroupBy(text => text.Node!.HeadingLevel).ToDictionary(group => group.Key, group => group.First().Runs[0].Size);
        Assert.True(sizeByLevel[1] > sizeByLevel[2]);
        Assert.True(sizeByLevel[2] > sizeByLevel[3]);

        // Assert: the last line of a page is never a heading
        Assert.True(layout.PageCount > 3);
        Assert.All(layout.Pages, page => Assert.NotEqual(StructureKind.Heading, ContentOf(page)[^1].Node!.Kind));

        // Assert: the headings come in document order, and each is on the same page as the paragraph that follows it
        Assert.Equal(Enumerable.Range(0, 40).Select(i => $"Heading {i}"), headings.Select(text => text.Text));
        foreach (var page in layout.Pages)
        {
            var lines = ContentOf(page);
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Node!.Kind == StructureKind.Heading)
                {
                    Assert.Equal(StructureKind.Paragraph, lines[i + 1].Node!.Kind);
                }
            }
        }
    }

    /// <summary>
    ///     Proves that numbered headings carry their section numbers as part of the heading text.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_NumberedHeadings_PrefixSectionNumbers()
    {
        // Arrange
        var theme = DefaultTheme() with { NumberHeadings = true };

        // Act
        var layout = Paginator.Paginate(Doc(Head(1, "Intro"), Head(2, "Scope"), Head(2, "Goals"), Head(1, "Method")), theme, FontLibrary.Default, "t");

        // Assert
        Assert.Equal(["1 Intro", "1.1 Scope", "1.2 Goals", "2 Method"], ContentLines(layout).ToArray());
    }

    /// <summary>
    ///     Proves that emphasis, strong emphasis, strikethrough, and code spans are drawn with the matching faces and
    ///     decorations and that the words of the paragraph are all present.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_InlineFormatting_UsesMatchingFacesAndKeepsText()
    {
        // Arrange
        var paragraph = ParaOf(
            new TextRun("a "),
            new Emphasis([new TextRun("b")]),
            new TextRun(" "),
            new Strong([new TextRun("c")]),
            new TextRun(" "),
            new Strikethrough([new TextRun("d")]),
            new TextRun(" "),
            new CodeSpan("e"));

        // Act
        var line = Assert.Single(ContentOf(Paginate(Doc(paragraph)).Pages[0]));

        // Assert
        Assert.Equal("a b c d e", line.Text);
        Assert.True(line.Runs.Single(run => run.Text == "b").Face.Italic);
        Assert.True(line.Runs.Single(run => run.Text == "c").Face.Bold);
        Assert.True(line.Runs.Single(run => run.Text == "d").Strikethrough);
        Assert.Equal("Liberation Mono", line.Runs.Single(run => run.Text == "e").Face.Family);
    }

    /// <summary>
    ///     Proves that nested bulleted and numbered lists get a marker for every item, with the content of each level
    ///     indented further than the level above.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_NestedLists_MarkersAndIndentation()
    {
        // Arrange: a bulleted list holding a numbered list
        var inner = ListOf(true, true, "first", "second");
        var outer = new ListBlock(false, 1, true, [Item(Para("outer"), inner), Item(Para("last"))], Source, 1);

        // Act
        var lines = ContentOf(Paginate(Doc(outer)).Pages[0]);

        // Assert: markers in reading order, and each level indented more than its parent
        Assert.Equal(
            ["\u2022", "outer", "1.", "first", "2.", "second", "\u2022", "last"],
            lines.Select(text => text.Text).ToArray());
        var outerX = lines.Single(text => text.Text == "outer").Bounds.X;
        var innerX = lines.Single(text => text.Text == "first").Bounds.X;
        Assert.True(innerX > outerX);
        Assert.True(outerX > DefaultTheme().Page.Margins.Left);
        for (var i = 0; i < lines.Count; i++)
        {
            // Every marker ends before the text of its item starts
            if (lines[i].Node!.Kind == StructureKind.Label)
            {
                Assert.True(lines[i].Bounds.Right < lines[i + 1].Bounds.X);
            }
        }
    }

    /// <summary>
    ///     Proves that a quotation is indented and set apart by a bar along its left side, and that quoted blocks other
    ///     than paragraphs are included.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_BlockQuote_IndentedWithBar()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var layout = Paginator.Paginate(Doc(Para("outside"), Quote(Para("quoted"), Code("quoted code"))), theme, FontLibrary.Default, "t");

        // Assert
        var page = layout.Pages[0];
        var quoted = ContentOf(page).Single(text => text.Text == "quoted");
        var outside = ContentOf(page).Single(text => text.Text == "outside");
        Assert.Equal(outside.Bounds.X + theme.Quote.Indent, quoted.Bounds.X, 6);
        Assert.Contains(page.Items.OfType<PlacedFill>(), fill => fill.Color == theme.Quote.BarColor && Math.Abs(fill.Bounds.Width - theme.Quote.BarWidth) < 0.001);
        Assert.Contains(ContentOf(page), text => text.Text == "quoted code");
    }

    /// <summary>
    ///     Proves that a code block is reproduced exactly (indentation, blank lines) in the fixed-pitch face on a panel.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_CodeBlock_VerbatimMonospaceOnPanel()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var page = Paginator.Paginate(Doc(Code("if (x)\n    return;\n\nend")), theme, FontLibrary.Default, "t").Pages[0];

        // Assert: the blank line is kept as an empty row inside the panel, so the lines after it are one row lower
        var lines = ContentOf(page);
        var lineHeight = theme.Code.Text.Size * theme.Code.Text.LineHeight;
        Assert.Equal(["if (x)", "    return;", "end"], lines.Select(text => text.Text).ToArray());
        Assert.Equal(lineHeight, lines[1].Bounds.Y - lines[0].Bounds.Y, 6);
        Assert.Equal(2 * lineHeight, lines[2].Bounds.Y - lines[1].Bounds.Y, 6);
        Assert.All(lines, text => Assert.Equal("Liberation Mono", text.Runs[0].Face.Family));
        Assert.All(page.Items.OfType<PlacedFill>(), fill => Assert.Equal(theme.Code.Background, fill.Color));
        Assert.Equal(4, page.Items.OfType<PlacedFill>().Count());
    }

    /// <summary>
    ///     Proves that a long code block that runs over several pages keeps every character, blank line, and indent,
    ///     wraps a line that is longer than the content width at the content edge instead of cutting it off, and has a
    ///     panel that is continuous on every page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_CodeBlockAcrossPages_KeepsTextAndPanelContinuous()
    {
        // Arrange: 60 lines on short pages; line 10 is blank, line 11 is indented, line 20 is far longer than a line
        var theme = DefaultTheme() with { Page = new PageSetup(612, 300, new Insets(50, 72, 50, 72)) };
        var source = Enumerable.Range(1, 60).Select(i => i switch
        {
            10 => string.Empty,
            11 => "    indented 11",
            20 => string.Concat(Enumerable.Repeat("abcdefghij", 40)),
            _ => $"line {i}"
        }).ToArray();

        // Act
        var layout = Paginator.Paginate(Doc(Code(string.Join('\n', source))), theme, FontLibrary.Default, "t");

        // Assert: every character of every non-blank line is kept in order, and nothing is wider than the content area
        var lines = layout.Pages.SelectMany(ContentOf).ToList();
        Assert.True(layout.PageCount > 2);
        Assert.Equal(string.Concat(source), string.Concat(lines.Select(text => text.Text)));
        Assert.All(lines, text => Assert.True(text.Bounds.Right <= theme.Page.Width - theme.Page.Margins.Right + 0.001));
        Assert.True(lines.Count(text => text.Text.Length > 0) > source.Count(line => line.Length > 0));

        // Assert: the blank line is an empty row on the first page, so that the line after it is two rows lower
        var lineHeight = theme.Code.Text.Size * theme.Code.Text.LineHeight;
        var firstPage = ContentOf(layout.Pages[0]);
        var line9 = firstPage.Single(text => text.Text == "line 9");
        Assert.Equal(2 * lineHeight, firstPage.Single(text => text.Text == "    indented 11").Bounds.Y - line9.Bounds.Y, 6);

        // Assert: on every page the panel is one connected stretch from the top of the content area, wide as the content
        foreach (var page in layout.Pages)
        {
            var fills = page.Items.OfType<PlacedFill>().ToList();
            Assert.NotEmpty(fills);
            Assert.Equal(theme.Page.Margins.Top, fills[0].Bounds.Y, 6);
            for (var i = 1; i < fills.Count; i++)
            {
                Assert.Equal(fills[i - 1].Bounds.Bottom, fills[i].Bounds.Y, 6);
            }

            Assert.All(fills, fill => Assert.Equal(theme.Page.ContentWidth, fill.Bounds.Width, 6));
        }
    }

    /// <summary>
    ///     Proves that the bar of a block quotation that runs over several pages is continuous on every page: one
    ///     connected stretch from the top of the content area, along the whole quoted text.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_BlockQuoteAcrossPages_BarContinuesOnEachPage()
    {
        // Arrange
        var theme = DefaultTheme() with { Page = new PageSetup(612, 300, new Insets(50, 72, 50, 72)) };
        var quote = Quote(Para(Words(300)), Para(Words(300)));

        // Act
        var layout = Paginator.Paginate(Doc(quote), theme, FontLibrary.Default, "t");

        // Assert: every page of the quotation has bars that join from the top of the content area to the last line
        Assert.True(layout.PageCount > 2);
        foreach (var page in layout.Pages)
        {
            var bars = page.Items.OfType<PlacedFill>().ToList();
            var lines = ContentOf(page);
            Assert.NotEmpty(bars);
            Assert.Equal(lines.Count, bars.Count);
            Assert.Equal(theme.Page.Margins.Top, bars[0].Bounds.Y, 6);
            for (var i = 1; i < bars.Count; i++)
            {
                Assert.Equal(bars[i - 1].Bounds.Bottom, bars[i].Bounds.Y, 6);
            }

            Assert.Equal(lines[^1].Bounds.Bottom, bars[^1].Bounds.Bottom, 6);
        }
    }

    /// <summary>
    ///     Proves that a horizontal rule is a visible rectangle between the paragraphs it separates.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_ThematicBreak_PlacesRuleBetweenParagraphs()
    {
        // Act
        var page = Paginate(Doc(Para("above"), Rule(), Para("below"))).Pages[0];

        // Assert
        var rule = page.Items.OfType<PlacedRule>().Single();
        var content = ContentOf(page);
        Assert.True(rule.Bounds.Width > 100);
        Assert.True(rule.Bounds.Height > 0);
        Assert.True(content[0].Bounds.Bottom <= rule.Bounds.Y);
        Assert.True(rule.Bounds.Bottom <= content[1].Bounds.Y);
    }

    /// <summary>
    ///     Proves that a link that wraps over several lines gets a clickable rectangle on each line, all for the same
    ///     link, and that its text is underlined in the link color.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_WrappedLink_ProducesRectanglePerLine()
    {
        // Arrange
        var theme = DefaultTheme();
        var paragraph = ParaOf(new TextRun("start "), new Link("https://example.com/", [new TextRun(Words(50))]), new TextRun(" end"));

        // Act
        var page = Paginator.Paginate(Doc(paragraph), theme, FontLibrary.Default, "t").Pages[0];

        // Assert
        var links = page.Items.OfType<PlacedLink>().ToList();
        Assert.True(links.Count >= 3);
        Assert.Single(links.Select(link => link.Node).Distinct());
        Assert.Equal("https://example.com/", links[0].Node.Uri);
        Assert.Equal(links.Select(link => link.Bounds.Y).Distinct().Count(), links.Count);
        var linkRuns = ContentOf(page).SelectMany(text => text.Runs).Where(run => run.Link is not null).ToList();
        Assert.All(linkRuns, run => Assert.True(run.Underline));
        Assert.All(linkRuns, run => Assert.Equal(theme.Link.Color, run.Color));
    }

    /// <summary>
    ///     Proves that justified text fills the line width on every line of a paragraph except the last.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_JustifiedParagraph_FillsLineWidth()
    {
        // Arrange
        var theme = DefaultTheme() with { Body = DefaultTheme().Body with { Alignment = TextAlignment.Justify } };

        // Act
        var lines = ContentOf(Paginator.Paginate(Doc(Para(Words(120))), theme, FontLibrary.Default, "t").Pages[0]);

        // Assert
        Assert.True(lines.Count > 3);
        Assert.All(lines.Take(lines.Count - 1), line => Assert.Equal(theme.Page.ContentWidth, line.Runs[^1].X + line.Runs[^1].Width - line.Runs[0].X, 3));
        Assert.Equal(0, lines[^1].ExtraSpace);
    }

    /// <summary>
    ///     Proves that justification leaves a line alone that ends at an explicit line break, and the last line of the
    ///     paragraph, while the other lines of the paragraph are widened to the content width.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_JustifiedParagraphWithExplicitBreak_LeavesBreakLinesAlone()
    {
        // Arrange: two stretches of text separated by an explicit break; the last word of the first stretch is distinct
        var theme = DefaultTheme() with { Body = DefaultTheme().Body with { Alignment = TextAlignment.Justify } };
        var paragraph = ParaOf(new TextRun(Words(60) + " finale"), new HardBreak(), new TextRun("start of two " + Words(60)));

        // Act
        var lines = ContentOf(Paginator.Paginate(Doc(paragraph), theme, FontLibrary.Default, "t").Pages[0]);

        // Assert: the line that ends at the break and the last line have no extra space; all others fill the width
        var breakLine = lines.Single(line => line.Text.EndsWith("finale", StringComparison.Ordinal));
        var breakIndex = lines.IndexOf(breakLine);
        Assert.True(breakIndex > 2 && breakIndex < lines.Count - 3);
        Assert.Equal(0, breakLine.ExtraSpace);
        Assert.Equal(0, lines[^1].ExtraSpace);
        Assert.StartsWith("start of two", lines[breakIndex + 1].Text, StringComparison.Ordinal);
        for (var i = 0; i < lines.Count - 1; i++)
        {
            if (i != breakIndex)
            {
                Assert.True(lines[i].ExtraSpace > 0, $"line {i}");
                Assert.Equal(theme.Page.ContentWidth, lines[i].Bounds.Width, 3);
            }
        }
    }

    /// <summary>
    ///     Proves that a word and a line of code that are longer than the line are wrapped so that all text stays inside
    ///     the content area, and that no characters are lost.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_LongWordAndLongCodeLine_StayInsideContentArea()
    {
        // Arrange
        var theme = DefaultTheme();
        var word = string.Concat(Enumerable.Repeat("supercalifragilistic", 12));
        var code = string.Concat(Enumerable.Repeat("0123456789", 60));

        // Act
        var layout = Paginator.Paginate(Doc(Para("see " + word + " here"), Code(code)), theme, FontLibrary.Default, "t");

        // Assert
        var lines = layout.Pages.SelectMany(ContentOf).ToList();
        Assert.All(lines, line => Assert.True(line.Bounds.Right <= theme.Page.Width - theme.Page.Margins.Right + 0.001));
        Assert.Equal("see" + word + "here", string.Concat(lines.Where(text => text.Node!.Kind == StructureKind.Paragraph).Select(text => text.Text)).Replace(" ", string.Empty, StringComparison.Ordinal));
        Assert.Equal(code, string.Concat(lines.Where(text => text.Node!.Kind == StructureKind.CodeBlock).Select(text => text.Text)));
    }

    /// <summary>
    ///     Proves that a long document is split into pages in order without losing any line.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_LongDocument_BreaksPagesInOrderWithoutLoss()
    {
        // Arrange
        var blocks = Enumerable.Range(1, 60).Select(i => (Block)Para($"marker{i} " + Words(50))).ToArray();

        // Act
        var layout = Paginator.Paginate(Doc(blocks), DefaultTheme(), FontLibrary.Default, "t");

        // Assert: pages are numbered, and the paragraph markers appear once each, in order, across the pages
        Assert.True(layout.PageCount > 3);
        Assert.Equal(Enumerable.Range(1, layout.PageCount), layout.Pages.Select(page => page.Number));
        var markers = ContentLines(layout).Where(line => line.StartsWith("marker", StringComparison.Ordinal)).Select(line => line.Split(' ')[0]).ToArray();
        Assert.Equal(Enumerable.Range(1, 60).Select(i => $"marker{i}"), markers);

        // Assert: the complete text of every paragraph is present, in order, across the page breaks
        var paragraphs = layout.Pages.SelectMany(ContentOf).GroupBy(text => text.Node).Select(group => string.Join(' ', group.Select(text => text.Text)));
        Assert.Equal(Enumerable.Range(1, 60).Select(i => $"marker{i} " + Words(50)), paragraphs);
    }

    /// <summary>
    ///     Proves at the end of pages that a heading is kept with the text after it and that paragraphs are not split
    ///     so that a single line stays behind or moves ahead.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PageEnd_KeepsHeadingWithNextAndAvoidsWidowsAndOrphans()
    {
        // Arrange: a short page and many sections of varied length so that page ends fall in many places
        var theme = DefaultTheme() with { Page = new PageSetup(612, 300, new Insets(50, 72, 50, 72)) };
        var blocks = new List<Block>();
        for (var i = 0; i < 30; i++)
        {
            blocks.Add(Head(3, $"Heading {i}"));
            blocks.Add(Para(Words(15 + ((i * 17) % 70))));
        }

        // Act
        var layout = Paginator.Paginate(Doc(blocks.ToArray()), theme, FontLibrary.Default, "t");

        // Assert: no page ends with a heading
        Assert.True(layout.PageCount > 5);
        Assert.All(layout.Pages, page => Assert.NotEqual(StructureKind.Heading, ContentOf(page)[^1].Node!.Kind));

        // Assert: for every paragraph split over two pages at least two lines are on each side
        foreach (var paragraph in layout.Pages.SelectMany(ContentOf).Where(text => text.Node!.Kind == StructureKind.Paragraph).GroupBy(text => text.Node))
        {
            var perPage = layout.Pages.Select(page => ContentOf(page).Count(text => ReferenceEquals(text.Node, paragraph.Key))).Where(count => count > 0).ToList();
            Assert.All(perPage, count => Assert.True(count >= 2 || perPage.Count == 1, $"{paragraph.First().Text}"));
        }
    }

    /// <summary>
    ///     Proves that every page shows the title in the header and "Page N of M" in the footer, inside the margins.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_RunningText_ShowsTitleAndPageNumbersOnEveryPage()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var layout = Paginator.Paginate(Doc(Para(Words(1500))), theme, FontLibrary.Default, "Annual Report");

        // Assert
        Assert.True(layout.PageCount > 1);
        foreach (var page in layout.Pages)
        {
            var running = page.Items.OfType<PlacedText>().Where(text => text.Role != ItemRole.Content).ToList();
            Assert.Equal(["Annual Report", $"Page {page.Number} of {layout.PageCount}"], running.Select(text => text.Text).ToArray());
            Assert.All(running, text => Assert.True(text.Bounds.X >= theme.Page.Margins.Left - 0.001));
            Assert.All(running, text => Assert.True(text.Bounds.Right <= theme.Page.Width - theme.Page.Margins.Right + 0.001));

            // Assert: vertically, both lines lie on the page and outside the content, header above and footer below
            var contentLines = ContentOf(page);
            Assert.All(running, text => Assert.True(text.Bounds.Y >= 0 && text.Bounds.Bottom <= theme.Page.Height + 0.001));
            Assert.True(running[0].Bounds.Bottom <= contentLines[0].Bounds.Y + 0.001);
            Assert.True(running[1].Bounds.Y >= contentLines[^1].Bounds.Bottom - 0.001);
        }
    }

    /// <summary>
    ///     Proves that all text, content and running text, is drawn with the bundled faces.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_AllText_UsesBundledFaces()
    {
        // Act
        var layout = Paginate(MixedDocument());

        // Assert
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();
        Assert.NotEmpty(runs);
        Assert.All(runs, run => Assert.Contains(run.Face.Family, FontLibrary.BundledFamilies));
        Assert.All(runs, run => Assert.True(run.Face.Measure(run.Text, run.Size) > 0));
    }

    /// <summary>
    ///     Proves that characters the bundled fonts cannot show are replaced by a question mark in the text and
    ///     reported once per distinct character.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_UnshowableCharacters_ReplacedAndReportedOnce()
    {
        // Act
        var layout = Paginate(Doc(Para("check \u2603 and \u2603"), Code("done \u2603"), Para("\U0001F600")));

        // Assert
        Assert.Equal(["check ? and ?", "done ?", "?"], ContentLines(layout).ToArray());
        Assert.Equal(2, layout.Diagnostics.Count);
        Assert.All(layout.Diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(["PM0008", "PM0008"], layout.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray());
    }

    /// <summary>
    ///     Proves that content boxes carry the structure elements the renderer needs: headings with their written
    ///     level, paragraphs, lists with items, labels, and bodies, quotations, code, and links.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_Content_CarriesStructureNodes()
    {
        // Arrange
        var document = Doc(
            Head(3, "Heading"),
            ParaOf(new TextRun("see "), new Link("https://example.com/", [new TextRun("link")])),
            ListOf(false, true, "item"),
            Quote(Para("quoted")),
            Code("code"));

        // Act
        var page = Paginate(document).Pages[0];

        // Assert
        var kinds = ContentOf(page).Select(text => text.Node!.Kind).ToArray();
        Assert.Equal(
            [StructureKind.Heading, StructureKind.Paragraph, StructureKind.Label, StructureKind.Paragraph, StructureKind.Paragraph, StructureKind.CodeBlock],
            kinds);
        Assert.Equal(3, ContentOf(page)[0].Node!.HeadingLevel);
        Assert.Equal(StructureKind.ListItem, ContentOf(page)[2].Node!.Parent!.Kind);
        Assert.Equal(StructureKind.BlockQuote, ContentOf(page)[4].Node!.Parent!.Kind);
        Assert.Equal(StructureKind.Link, page.Items.OfType<PlacedLink>().Single().Node.Kind);
        Assert.Same(ContentOf(page)[1].Node, page.Items.OfType<PlacedLink>().Single().Node.Parent);
    }

    /// <summary>
    ///     Proves that the layout a caller receives cannot be changed through its collections: they are read-only
    ///     snapshots, so mutating them is impossible and the layout stays as produced.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_Layout_CannotBeChangedThroughItsCollections()
    {
        // Act
        var layout = Paginate(Doc(Para("text \u2713")));

        // Assert: none of the collections of the layout can be modified through its interface
        Assert.False(layout.Pages is IList<Page> { IsReadOnly: false });
        Assert.False(layout.Diagnostics is IList<Diagnostic> { IsReadOnly: false });
        Assert.False(layout.Pages[0].Items is IList<PlacedItem> { IsReadOnly: false });
        var text = Assert.IsType<PlacedText>(layout.Pages[0].Items.First(item => item is PlacedText { Role: ItemRole.Content }));
        Assert.False(text.Runs is IList<PlacedRun> { IsReadOnly: false });
    }

    /// <summary>
    ///     Proves that laying out the same document twice gives the same boxes.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_SameInputTwice_GivesSameLayout()
    {
        // Arrange
        string Describe(PageLayout layout) => string.Join(
            "|",
            layout.Pages.SelectMany(page => page.Items.Select(item => $"{page.Number}:{item.GetType().Name}:{item.Bounds}:{(item as PlacedText)?.Text}")));

        // Act
        var first = Describe(Paginate(MixedDocument()));
        var second = Describe(Paginate(MixedDocument()));

        // Assert
        Assert.Equal(first, second);
    }

    private static Theme TemplateTheme(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return theme;
    }

    private static PageLayout PaginateParts(IReadOnlyList<PartInput> parts, Theme theme, LayoutOptions? options = null, FontLibrary? fonts = null) =>
        Paginator.Paginate(parts, theme, fonts ?? FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Subsystem")), false, options);

    /// <summary>
    ///     Proves that parts with page templates, start rules, and mirrored margins give pages of the template of their
    ///     part, insert a blank page where a start rule asks for one, and keep all content inside the content area of the
    ///     page it is on, whatever the page size.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PartsWithTemplates_GivePagesOfTheirTemplateInsideTheirMargins()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72, gutter: 18, mirror: true}
              wide:
                inherits: default
                orientation: landscape
            """);
        PartInput[] parts =
        [
            new("a", 0, null, false, Doc(Head(1, "One"), Para(Words(100)))),
            new("b", 1, "wide", false, Doc(Para(Words(400)))) { Start = PartStart.Recto }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        Assert.Contains(layout.Pages, page => page.Identity!.Role == PageRole.Blank);
        Assert.Equal(["a", "b"], layout.Pages.Where(page => page.Identity!.Role != PageRole.Blank).Select(page => page.Identity!.PartId).Distinct().ToArray());
        foreach (var page in layout.Pages)
        {
            var geometry = page.Geometry ?? new PageGeometry(layout.Setup.Width, layout.Setup.Height);
            var content = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Content).ToList();
            Assert.All(content, text => Assert.True(text.Bounds.X >= 72 - 0.01 && text.Bounds.Right <= geometry.Width - 72 + 0.01 && text.Bounds.Bottom <= geometry.Height - 72 + 0.01, text.Text));
            if (page.Identity!.PartId == "b" && page.Identity.Role != PageRole.Blank)
            {
                Assert.Equal((792.0, 612.0), (geometry.Width, geometry.Height));
            }
        }

        Assert.Equal(PageSide.Recto, layout.Pages.First(page => page.Identity!.PartId == "b" && page.Identity.Role != PageRole.Blank).Identity!.Side);
    }

    /// <summary>
    ///     Proves that page runs number the pages of the front matter in Roman numerals and the body in Arabic ones, that
    ///     the running text shows the label and the number of pages of the run, and that the layout hands the label
    ///     ranges to the renderer.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PageRuns_NumberPagesAndFillTheRunningText()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                footer: {all: {left: none, center: "{page} of {pages}", right: none}}
            """);
        var runs = new Dictionary<string, RunSpec>
        {
            ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count),
            ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
        };
        PartInput[] parts =
        [
            new("preface", 0, null, false, Doc(Para("Preface."))) { Run = "front" },
            new("body", 1, null, false, Doc(Para(Words(900)))) { Run = "main", Start = PartStart.Next, Restart = true }
        ];

        // Act
        var layout = PaginateParts(parts, theme, new LayoutOptions(runs, PageSide.Recto, true));

        // Assert
        var footers = layout.Pages.Select(page => string.Concat(page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).Select(text => text.Text))).ToList();
        Assert.True(layout.PageCount >= 3);
        Assert.Equal("i of 1", footers[0]);
        Assert.Equal("1 of " + (layout.PageCount - 1), footers[1]);
        Assert.Equal((layout.PageCount - 1) + " of " + (layout.PageCount - 1), footers[^1]);
        Assert.Equal([PageNumberStyle.LowerRoman, PageNumberStyle.Arabic], layout.Labels!.Select(label => label.Style).ToArray());
    }

    /// <summary>
    ///     Proves that the layers of a page template decorate every page behind and in front of the content, that a
    ///     watermark is decoration and not content, and that the content is not moved by them.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PageLayers_DecorateBehindAndInFrontOfTheContent()
    {
        // Arrange
        var layered = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - {id: band, kind: rect, fill: "#102030", z: under, box: {left: 0, right: 0, top: 0, height: 30}}
                  - {id: mark, kind: watermark, text: DRAFT, rotate: 45, opacity: 0.2, z: over}
            """);
        var plain = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
            """);
        PartInput[] parts = [new("a", 0, null, false, Doc(Para(Words(900))))];

        // Act
        var decorated = PaginateParts(parts, layered);
        var bare = PaginateParts(parts, plain);

        // Assert
        Assert.Equal(bare.PageCount, decorated.PageCount);
        Assert.Equal(ContentLines(bare), ContentLines(decorated));
        foreach (var page in decorated.Pages)
        {
            var items = page.Items.ToList();
            var firstText = items.FindIndex(item => item is PlacedText { Role: ItemRole.Content });
            Assert.IsType<PlacedShape>(items[0]);
            Assert.True(items.FindIndex(item => item is PlacedTextBlock { Watermark: true }) > firstText);
        }
    }

    /// <summary>
    ///     Proves that a library with kerning measures every word with the pairs of the font and that the line breaking
    ///     uses those widths, so that a kerned line is narrower than the same line without kerning, and that a custom font
    ///     that a style names is used for the text.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_KerningAndCustomFonts_AreUsedForMeasuringAndDrawing()
    {
        // Arrange
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "brand.otf"));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Brand", "brand.otf", null, null, null)], scope, []);
        var theme = DefaultTheme();
        var branded = theme with { Body = theme.Body with { Text = theme.Body.Text with { Family = "Brand" } } };
        var document = Doc(Para("AVATAR WAVE AVATAR"));
        var kerning = new FontLibrary(kerning: true);

        // Act
        var plainLine = ContentOf(Paginator.Paginate(document, theme, FontLibrary.Default, "T").Pages[0])[0];
        var kernedLine = ContentOf(Paginator.Paginate(document, theme, kerning, "T").Pages[0])[0];
        var brandLine = ContentOf(Paginator.Paginate(document, branded, new FontLibrary(false, custom), "T").Pages[0])[0];

        // Assert
        Assert.True(kernedLine.Bounds.Width < plainLine.Bounds.Width - 0.5, "kerning narrows the line");
        Assert.All(kernedLine.Runs, run => Assert.Equal(run.Face.Measure(run.Text, run.Size), run.Width, 0.0001));
        Assert.All(brandLine.Runs, run => Assert.Equal("Brand", run.Face.Family));
        Assert.Equal("AVATAR WAVE AVATAR", brandLine.Text);
    }

    /// <summary>
    ///     Proves that headings get destinations and outline entries, that a generated table of contents lists them with
    ///     the labels of the pages they are really on, and that the labels hold when the table of contents shifts the
    ///     content onto later pages.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_HeadingsAndTableOfContents_GiveOutlineDestinationsAndSettledPageNumbers()
    {
        // Arrange
        var body = Doc(
            Head(1, "Alpha"),
            Para(Words(700)),
            Head(1, "Beta"),
            Para(Words(700)),
            Head(2, "Gamma"),
            Para(Words(50)));
        PartInput[] parts =
        [
            new("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new("body", 1, null, false, body)
        ];

        // Act
        var layout = PaginateParts(parts, DefaultTheme());

        // Assert
        Assert.Equal(["Alpha", "Beta", "Gamma"], layout.Outline.Select(entry => entry.Title).ToArray());
        Assert.Equal([1, 1, 2], layout.Outline.Select(entry => entry.Depth).ToArray());
        var destinations = layout.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>().Select(d => (d.Name, page.Identity!.Label))).ToDictionary(pair => pair.Name, pair => pair.Label);
        Assert.All(layout.Outline, entry => Assert.True(destinations.ContainsKey(entry.Dest), entry.Title));
        var tocLines = layout.Pages.Where(page => page.Identity!.PartId == "toc").SelectMany(ContentOf).Select(line => line.Text).ToList();
        foreach (var entry in layout.Outline)
        {
            var line = Assert.Single(tocLines, text => text.Contains(entry.Title, StringComparison.Ordinal) && text.Length > entry.Title.Length);
            Assert.EndsWith(destinations[entry.Dest], line, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
    }
}
