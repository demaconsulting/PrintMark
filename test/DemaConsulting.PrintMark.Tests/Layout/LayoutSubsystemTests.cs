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
public partial class LayoutSubsystemTests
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
    ///     Proves that headings of all six levels are drawn in sizes that never grow with the level, in the document order,
    ///     that no page of a long document ends with a heading, and that each heading is on the same page as the first
    ///     line of whatever block follows it (a paragraph, a list, a code block, or a quotation).
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_Headings_SizedByLevelAndKeptWithText()
    {
        // Arrange: many sections of all six levels, each followed by another kind of block, so that headings land at page ends in some position
        var blocks = new List<Block>();
        for (var i = 0; i < 60; i++)
        {
            blocks.Add(Head((i % 6) + 1, $"Heading {i}"));
            blocks.Add((i % 4) switch
            {
                0 => Para($"Body {i} " + Words(35 + ((i * 11) % 60))),
                1 => ListOf(false, true, $"Item {i} " + Words(20), Words(10)),
                2 => Code($"code {i}\n" + string.Join('\n', Enumerable.Range(1, 3 + (i % 5)).Select(n => $"line {n}"))),
                _ => Quote(Para($"Quote {i} " + Words(30 + ((i * 7) % 40))))
            });
        }

        // Act
        var layout = Paginator.Paginate(Doc(blocks.ToArray()), DefaultTheme(), FontLibrary.Default, "t");

        // Assert: sizes never grow with the level and the first level is larger than the last
        var headings = layout.Pages.SelectMany(ContentOf).Where(text => text.Node!.Kind == StructureKind.Heading).ToList();
        Assert.Equal(60, headings.Count);
        var sizeByLevel = headings.GroupBy(text => text.Node!.HeadingLevel).ToDictionary(group => group.Key, group => group.First().Runs[0].Size);
        Assert.Equal([1, 2, 3, 4, 5, 6], sizeByLevel.Keys.Order());
        for (var level = 1; level < 6; level++)
        {
            Assert.True(sizeByLevel[level] >= sizeByLevel[level + 1], $"level {level} is not smaller than level {level + 1}");
        }

        Assert.True(sizeByLevel[1] > sizeByLevel[6]);

        // Assert: the last line of a page is never a heading
        Assert.True(layout.PageCount > 3);
        Assert.All(layout.Pages, page => Assert.NotEqual(StructureKind.Heading, ContentOf(page)[^1].Node!.Kind));

        // Assert: the headings come in document order, and each is on the page of the first line that follows it
        Assert.Equal(Enumerable.Range(0, 60).Select(i => $"Heading {i}"), headings.Select(text => text.Text));
        var pageOfLine = layout.Pages
            .SelectMany((page, index) => ContentOf(page).Select(line => (line.Text, Page: index)))
            .ToList();
        foreach (var heading in pageOfLine.Where(line => line.Text.StartsWith("Heading ", StringComparison.Ordinal)))
        {
            var number = heading.Text["Heading ".Length..];
            var marker = (int.Parse(number, System.Globalization.CultureInfo.InvariantCulture) % 4) switch
            {
                0 => $"Body {number} ",
                1 => $"Item {number} ",
                2 => $"code {number}",
                _ => $"Quote {number} "
            };
            var first = pageOfLine.First(line => line.Text.StartsWith(marker, StringComparison.Ordinal));
            Assert.Equal(heading.Page, first.Page);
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
    ///     Proves that characters that none of the bundled fonts has are replaced by a question mark in the text and
    ///     reported once per distinct character, while symbols that a fallback face has stay.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_UnshowableCharacters_ReplacedAndReportedOnce()
    {
        // Act: a private-use character (twice, plus one in code), a status symbol that the chain draws, and a zero-width space that only controls breaking
        var layout = Paginate(Doc(Para("check \uE000 and \uE000 \u2713"), Code("done \uE000"), Para("\U000F0000 break" + "\u200B" + "here")));

        // Assert: replaced in place, each distinct character reported once as a warning, the break character (consumed by the line breaker) not reported
        Assert.Equal(["check ? and ? \u2713", "done ?", "? break" + "here"], ContentLines(layout).ToArray());
        Assert.Equal(2, layout.Diagnostics.Count);
        Assert.All(layout.Diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(["PM0035", "PM0035"], layout.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray());
        Assert.DoesNotContain(layout.Diagnostics, diagnostic => diagnostic.Message.Contains("U+200B", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a library with installed fonts draws a character that no bundled font has with the installed face
    ///     in the laid-out line, keeps the bundled face for the other characters (also a symbol of the fallback chain),
    ///     reports nothing as missing, and that the same document laid out without installed fonts shows the question
    ///     mark and reports it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_SystemFonts_InstalledFaceDrawsOnlyTheUncoveredCharacter()
    {
        // Arrange: text with an ideograph that only an installed font has, a symbol of the chain, and Latin text
        var fonts = new FontLibrary(kerning: false, custom: null, FontLibrarySystemFontTests.Machine());
        var document = Doc(Para("check \u4E2D and \u2713 end"));

        // Act
        var on = Paginator.Paginate(document, DefaultTheme(), fonts, "T");
        var off = Paginator.Paginate(document, DefaultTheme(), new FontLibrary(), "T");

        // Assert: on, the line is as written, the ideograph is in the installed face, the others in bundled faces
        Assert.Equal(["check \u4E2D and \u2713 end"], ContentLines(on).ToArray());
        Assert.Empty(on.Diagnostics);
        var placed = ContentOf(on.Pages[0]).Single().Runs.Single();
        var runs = placed.Face.Runs(placed.Text);
        Assert.Contains(runs, run => run.Text.Contains('\u4E2D', StringComparison.Ordinal) && run.Face.Family == "PrintMark Test Scripts");
        Assert.All(runs.Where(run => !run.Text.Contains('\u4E2D', StringComparison.Ordinal)), run => Assert.Contains(run.Face.Family, FontLibrary.BundledFamilies.Concat(["Noto Sans Math", "Noto Sans Symbols 2"])));
        Assert.Single(fonts.SystemFontReport());

        // Assert: off, the same document has a question mark and a report
        Assert.Equal(["check ? and \u2713 end"], ContentLines(off).ToArray());
        Assert.Equal(DiagnosticCodes.MissingGlyph, Assert.Single(off.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that characters that no font has are reported in the running header and footer and in the text
    ///     layers of the page templates, which are filled from fields, in the same way as in the text of the document,
    ///     and that the symbols of the fallback chain there are kept.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_UnshowableCharactersInFurniture_AreReported()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {center: "Snow \uE000"}}
                footer: {all: {center: "Passed \u2713"}}
                layers:
                  - {id: note, kind: text, text: "Cloud \uE001", box: {left: 72, width: 200, top: 20, height: 20}}
            """);

        // Act
        var layout = PaginateParts([new PartInput("a", 0, null, false, Doc(Para("Body.")))], theme);

        // Assert
        var codes = layout.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity)).ToList();
        Assert.Equal(2, codes.Count(code => code.Code == DiagnosticCodes.MissingGlyph && code.Severity == DiagnosticSeverity.Warning));
        Assert.Equal(2, layout.Diagnostics.Count);
        var texts = layout.Pages[0].Items.OfType<PlacedText>().Select(text => text.Text).ToList();
        Assert.Contains("Snow ?", texts);
        Assert.Contains("Passed \u2713", texts);
        Assert.Contains("Cloud ?", layout.Pages[0].Items.OfType<PlacedTextBlock>().Select(block => block.Lines[0].Text));
    }

    /// <summary>
    ///     Proves that mirrored margins with a gutter put the inside margin on the binding edge of both pages of an open
    ///     book: on the left of a right-hand page and on the right of a left-hand page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_MirroredGutter_PutsTheInsideMarginOnTheBindingEdge()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72, gutter: 30, mirror: true}
            """);

        // Act: two pages, the first on the right-hand side of an open book
        var layout = PaginateParts([new PartInput("a", 0, null, false, Doc(Para(Words(700))))], theme);

        // Assert
        Assert.True(layout.PageCount >= 2);
        var recto = ContentOf(layout.Pages[0]);
        var verso = ContentOf(layout.Pages[1]);
        Assert.Equal(PageSide.Recto, layout.Pages[0].Identity!.Side);
        Assert.Equal(72 + 30, recto.Min(text => text.Bounds.X), 0.01);
        Assert.True(recto.Max(text => text.Bounds.Right) <= 612 - 72 + 0.01);
        Assert.Equal(72, verso.Min(text => text.Bounds.X), 0.01);
        Assert.True(verso.Max(text => text.Bounds.Right) <= 612 - 72 - 30 + 0.01);
    }

    /// <summary>
    ///     Proves that a part that names a template the theme does not define, and a first-page template of another content
    ///     width, are reported as errors and that the parts are still laid out.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_TemplateProblems_AreReportedAndLayoutContinues()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
              narrow:
                inherits: default
                margins: {left: 200}
            """);
        PartInput[] parts =
        [
            new("a", 0, "missing", false, Doc(Para("Unknown template."))),
            new("b", 1, null, false, Doc(Para("Mismatched widths."))) { FirstTemplate = "narrow", Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("missing", StringComparison.Ordinal));
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.GeometryMismatch && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("Unknown template.", ContentLines(layout));
        Assert.Contains("Mismatched widths.", ContentLines(layout));
    }

    /// <summary>
    ///     Proves that text set in a family whose font files could not be used is still drawn, with the bundled sans-serif
    ///     face, and that the reports of the failed load stay available.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_FailedCustomFont_FallsBackToBundledFaceAndKeepsTheReport()
    {
        // Arrange: a theme font file that is not a font, and a body style set in that family
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "junk.ttf"), "this is not a font");
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var loadDiagnostics = new List<Diagnostic>();
        var custom = CustomFonts.Load([new FontSpec("Brand", "junk.ttf", null, null, null)], scope, loadDiagnostics);
        var theme = DefaultTheme();
        var branded = theme with { Body = theme.Body with { Text = theme.Body.Text with { Family = "Brand" } } };

        // Act
        var layout = Paginator.Paginate(Doc(Para("Set in a family that failed to load.")), branded, new FontLibrary(false, custom), "T");

        // Assert: the document is laid out in the bundled sans-serif face, and the failed load was reported
        var line = ContentOf(layout.Pages[0]).Single();
        Assert.Equal("Set in a family that failed to load.", line.Text);
        Assert.All(line.Runs, run => Assert.Equal("Liberation Sans", run.Face.Family));
        Assert.Contains(loadDiagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("junk.ttf", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a header and a footer whose first page is switched off (<c>first: none</c>) have neither their row
    ///     nor their rule on the first page of the part, while the following pages keep both.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_HeaderAndFooterFirstNone_FirstPageHasNoRowAndNoRule()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header:
                  rule: {style: single, color: "#444444", thickness: 1pt}
                  all: {left: "Running head"}
                  first: none
                footer:
                  rule: {style: single, color: "#444444", thickness: 1pt}
                  all: {center: "Foot"}
                  first: none
            """);

        // Act
        var layout = PaginateParts([new PartInput("a", 0, null, false, Doc(Para(Words(1500))))], theme);

        // Assert
        Assert.True(layout.PageCount >= 2);
        Assert.DoesNotContain(layout.Pages[0].Items, item => item is PlacedText { Role: ItemRole.Header or ItemRole.Footer });
        Assert.Empty(layout.Pages[0].Items.OfType<PlacedRule>());
        Assert.Equal(2, layout.Pages[1].Items.OfType<PlacedRule>().Count());
        Assert.Contains(layout.Pages[1].Items, item => item is PlacedText { Role: ItemRole.Header });
        Assert.Contains(layout.Pages[1].Items, item => item is PlacedText { Role: ItemRole.Footer });
    }

    /// <summary>
    ///     Proves that when the cells of a header row are together wider than the content frame they stay inside the
    ///     frame and do not run into each other.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_OverfullHeaderRow_CellsStayInsideTheFrame()
    {
        // Arrange
        var wide = new string('x', 80);
        var theme = TemplateTheme($$$"""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {left: "{{{wide}}}", center: "Middle", right: "{{{wide}}}"}}
            """);

        // Act
        var layout = PaginateParts([new PartInput("a", 0, null, false, Doc(Para("Body.")))], theme);

        // Assert
        var cells = layout.Pages[0].Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Header).OrderBy(text => text.Bounds.X).ToList();
        Assert.Equal(3, cells.Count);
        Assert.All(cells, cell => Assert.InRange(cell.Bounds.X, 72 - 0.01, 540 + 0.01));
        Assert.All(cells, cell => Assert.InRange(cell.Bounds.Right, 72 - 0.01, 540 + 0.01));
        Assert.True(cells[1].Bounds.X >= cells[0].Bounds.Right + 11.99);
        Assert.True(cells[2].Bounds.X >= cells[1].Bounds.Right + 11.99);
    }

    /// <summary>
    ///     Proves that a footer with a two-line cell, a theme constant on its second line, and a bottom-aligned page number
    ///     puts the page number on the second line, on the bottom line of the footer, on odd and on even pages, and that
    ///     the footer stays inside the page and outside the content.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_FooterWithValign_PlacesPageNumberOnSecondLine()
    {
        // Arrange
        var theme = TemplateTheme("""
            constants: {pn: OI-TPL-2207, rev: D}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                footer-distance: 36
                footer:
                  all: none
                  odd:
                    valign: bottom
                    left: ["Confidential", "Template: {theme.pn} Rev {theme.rev}"]
                    right: "Page {page} of {pages}"
                  even:
                    valign: bottom
                    left: "Page {page} of {pages}"
                    right: ["Confidential", "Template: {theme.pn} Rev {theme.rev}"]
            """);
        PartInput[] parts =
        [
            new PartInput("a", 0, null, false, Doc(Para("First page."))),
            new PartInput("b", 1, null, false, Doc(Para("Second page."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        Assert.Equal(2, layout.PageCount);
        foreach (var (page, pageText) in new[] { (layout.Pages[0], "Page 1 of 2"), (layout.Pages[1], "Page 2 of 2") })
        {
            var footer = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).ToList();
            var number = footer.Single(text => text.Text == pageText);
            var first = footer.Single(text => text.Text == "Confidential");
            var second = footer.Single(text => text.Text == "Template: OI-TPL-2207 Rev D");
            Assert.Equal(3, footer.Count);
            Assert.Equal(second.Bounds.Y, number.Bounds.Y, 0.001);
            Assert.Equal(792 - 36, number.Bounds.Bottom, 0.001);
            Assert.True(first.Bounds.Bottom <= second.Bounds.Y + 0.001, "the first line stands above the second");
        }

        // Assert: the page number is at the right edge on odd pages and at the left edge on even pages
        Assert.Equal(540, layout.Pages[0].Items.OfType<PlacedText>().Single(text => text.Text == "Page 1 of 2").Bounds.Right, 0.05);
        Assert.Equal(72, layout.Pages[1].Items.OfType<PlacedText>().Single(text => text.Text == "Page 2 of 2").Bounds.X, 0.05);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Builds a theme with a footer whose left cell has three lines and whose right cell is the page number, with the
    ///     vertical alignment of the row written as given.
    /// </summary>
    /// <param name="valign">The line that sets the alignment of the row (indented to the row), or empty for none.</param>
    /// <returns>The bound theme.</returns>
    private static Theme ThreeLineFooterTheme(string valign) =>
        TemplateTheme(
            "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    footer-distance: 36\n"
            + "    footer:\n      rule: {style: single, thickness: 1pt, color: \"#444444\"}\n      all:\n"
            + valign
            + "        left: [one, two, three]\n        right: \"Page {page}\"\n");

    /// <summary>
    ///     Proves that a cell of a footer is placed at the top, in the middle, or at the bottom of the height of its row,
    ///     as the alignment says, and that without any alignment it is placed at the top, exactly as with top, while the
    ///     tallest cell stays where it is.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_FooterValign_TopMiddleBottomAndNone_PlaceTheCellInTheRow()
    {
        // Arrange
        PartInput[] parts = [new PartInput("a", 0, null, false, Doc(Para("Body.")))];

        // Act
        var none = PaginateParts(parts, ThreeLineFooterTheme(string.Empty));
        var top = PaginateParts(parts, ThreeLineFooterTheme("        valign: top\n"));
        var middle = PaginateParts(parts, ThreeLineFooterTheme("        valign: middle\n"));
        var bottom = PaginateParts(parts, ThreeLineFooterTheme("        valign: bottom\n"));

        // Assert
        static PlacedText Footer(PageLayout layout, string text) =>
            layout.Pages[0].Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Footer && item.Text == text);
        foreach (var layout in new[] { none, top, middle, bottom })
        {
            // The tallest cell does not move, whatever the alignment of the others
            Assert.Equal(Footer(none, "one").Bounds, Footer(layout, "one").Bounds);
            Assert.Equal(Footer(none, "three").Bounds, Footer(layout, "three").Bounds);
            Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        }

        var one = Footer(none, "one").Bounds;
        var three = Footer(none, "three").Bounds;
        Assert.Equal(one.Y, Footer(none, "Page 1").Bounds.Y, 0.001);
        Assert.Equal(one.Y, Footer(top, "Page 1").Bounds.Y, 0.001);
        var number = Footer(middle, "Page 1").Bounds;
        Assert.Equal((one.Y + three.Bottom) / 2, number.Y + (number.Height / 2), 0.5);
        Assert.Equal(three.Bottom, Footer(bottom, "Page 1").Bounds.Bottom, 0.001);
    }

    /// <summary>
    ///     Proves that aligning a cell moves only its position: the items keep their roles (the footer text stays running
    ///     text, outside the content), the rule and the number of items stay, the space that the footer reserves does not
    ///     change, so the content of the page stays where it is, and a row without alignment is the same as one at the top.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_FooterValign_KeepsRolesRuleAndTheContentInPlace()
    {
        // Arrange
        PartInput[] parts = [new PartInput("a", 0, null, false, Doc(Para(Words(900))))];

        // Act
        var none = PaginateParts(parts, ThreeLineFooterTheme(string.Empty));
        var top = PaginateParts(parts, ThreeLineFooterTheme("        valign: top\n"));
        var bottom = PaginateParts(parts, ThreeLineFooterTheme("        valign: bottom\n"));

        // Assert
        Assert.True(none.PageCount >= 2);
        Assert.Equal(none.PageCount, bottom.PageCount);
        for (var index = 0; index < none.PageCount; index++)
        {
            var plain = none.Pages[index];
            var aligned = bottom.Pages[index];
            Assert.Equal(ContentOf(plain).Select(line => (line.Text, line.Bounds)), ContentOf(aligned).Select(line => (line.Text, line.Bounds)));
            Assert.Equal(
                plain.Items.OfType<PlacedText>().Select(item => (item.Role, item.Text)).Order().ToList(),
                aligned.Items.OfType<PlacedText>().Select(item => (item.Role, item.Text)).Order().ToList());
            Assert.Equal(plain.Items.OfType<PlacedRule>().Select(rule => rule.Bounds), aligned.Items.OfType<PlacedRule>().Select(rule => rule.Bounds));
            Assert.Equal(plain.Items.Count, aligned.Items.Count);
            Assert.Contains(aligned.Items.OfType<PlacedText>(), item => item.Role == ItemRole.Footer && item.Text == "three");
            Assert.Equal(plain.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Footer).Min(item => item.Bounds.Y), aligned.Items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Footer).Min(item => item.Bounds.Y), 0.001);
            Assert.Equal(top.Pages[index].Items.OfType<PlacedText>().Select(item => item.Bounds), plain.Items.OfType<PlacedText>().Select(item => item.Bounds));
        }
    }

    /// <summary>
    ///     Proves that the layout of a header and footer follows the geometry of the template on every page: the rule stands
    ///     the offset from the row, the row and its rule are set in or out of the frame by the inset of the header or of the
    ///     footer, a cell is aligned inside its width, and the content of the page starts below the space that the offset
    ///     makes the header reserve.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_HeaderFooterGeometry_RulePositionRowWidthAndAlign()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header-distance: 60
                footer-distance: 36
                header:
                  rule: {style: single, thickness: 1pt, color: "#444444", offset: 10pt}
                  inset: {left: -8pt, right: 16pt}
                  all: {left: ["Long header line", "Hi"], right: "Page {page}"}
                footer:
                  rule: {style: single, thickness: 1pt, color: "#444444", offset: 6pt}
                  inset: 24pt
                  all: {left: {text: ["Orchard", "Lane Fruit"], align: right}}
            """);
        PartInput[] parts =
        [
            new PartInput("a", 0, null, false, Doc(Para("First page."))),
            new PartInput("b", 1, null, false, Doc(Para("Second page."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        Assert.Equal(2, layout.PageCount);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        foreach (var page in layout.Pages)
        {
            var header = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Header).ToList();
            var footer = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).ToList();
            var rules = page.Items.OfType<PlacedRule>().ToList();
            var headerRule = rules.Single(rule => rule.Bounds.Y < 200);
            var footerRule = rules.Single(rule => rule.Bounds.Y > 600);

            // The header row is widened on the left and narrowed on the right, with its rule; the offset is 10 points
            Assert.Equal(64, header.Min(text => text.Bounds.X), 0.01);
            Assert.Equal(524, header.Max(text => text.Bounds.Right), 0.01);
            Assert.Equal(new Area(64, header.Max(text => text.Bounds.Bottom) + 10, 460, 1), headerRule.Bounds);

            // The footer is narrowed on both sides by 24 points; its first line is right-aligned with the second
            Assert.Equal(96, footerRule.Bounds.X, 0.01);
            Assert.Equal(420, footerRule.Bounds.Width, 0.01);
            Assert.Equal(footerRule.Bounds.X, footer.Single(text => text.Text == "Lane Fruit").Bounds.X, 0.01);
            Assert.Equal(footer.Single(text => text.Text == "Lane Fruit").Bounds.Right, footer.Single(text => text.Text == "Orchard").Bounds.Right, 0.01);
            Assert.Equal(footer.Min(text => text.Bounds.Y) - 6, footerRule.Bounds.Bottom, 0.01);

            // The content starts below the rule of the header: 60 + row + 10 + 1 + 3
            var content = page.Items.OfType<PlacedText>().First(text => text.Role == ItemRole.Content);
            Assert.Equal(headerRule.Bounds.Bottom + 3, content.Bounds.Y, 0.01);
        }
    }

    /// <summary>
    ///     Proves that the constants of the theme are in the fields of every text that layout makes from a theme: a header
    ///     cell, a footer cell, a text layer, a watermark, and the text of an empty signatory group.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_ThemeConstants_ReachFurnitureTextLayersWatermarkAndEmptySignatories()
    {
        // Arrange
        var theme = TemplateTheme("""
            constants: {pn: OI-7, mark: DRAFT-X, layer: LAYER-T, reason: signed elsewhere}
            signatories:
              groups:
                - {id: approvers, key: approver, heading: Approvers, empty: "N/A - {theme.reason}"}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {left: "Head {theme.pn}"}}
                footer: {all: {center: "Foot {theme.pn}"}}
                layers:
                  - {id: stamp, kind: text, box: {left: 72, width: 300, top: 300, height: 40}, text: "Layer {theme.layer}"}
                  - {id: mark, kind: watermark, text: "{theme.mark}"}
            """);
        PartInput[] parts =
        [
            new PartInput("body", 0, null, false, Doc(Para("Body text."))),
            new PartInput("sign", 1, null, false, Doc()) { Kind = PartKind.Signatories, Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var first = layout.Pages[0];
        Assert.Equal("Head OI-7", first.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header).Text);
        Assert.Equal("Foot OI-7", first.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer).Text);
        var blocks = first.Items.OfType<PlacedTextBlock>().ToList();
        Assert.Contains(blocks, block => !block.Watermark && block.Lines.Any(line => line.Text == "Layer LAYER-T"));
        Assert.Contains(blocks, block => block.Watermark && block.Lines.Any(line => line.Text == "DRAFT-X"));
        Assert.Contains("N/A - signed elsewhere", string.Join(" ", layout.Pages[1].Items.OfType<PlacedText>().Select(text => text.Text)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the constants of the theme choose the picture of an image layer (through its source) and decide
    ///     whether a layer is on the page (through its condition): a constant that is set shows the layer, a constant that
    ///     is not defined and has an empty default hides it, with no diagnostic above information.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_ThemeConstants_SelectImageSourceAndLayerCondition()
    {
        // Arrange: two pictures of different proportions; the constant names the tall one
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "wide.png"), TestImages.Png(40, 20));
        File.WriteAllBytes(Path.Join(scratch.Path, "tall.png"), TestImages.Png(20, 40));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        var options = LayoutOptions.Default with { Images = new ImageLibrary(scope, ["."]) };
        var theme = TemplateTheme("""
            constants: {logo: tall, show: yes}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - {id: logo, kind: image, src: "{theme.logo}.png", fit: contain, box: {left: 72, top: 100, width: 100, height: 100}}
                  - {id: shown, kind: text, when: "{theme.show}", box: {left: 72, width: 300, top: 300, height: 40}, text: SHOWN-LAYER}
                  - {id: hidden, kind: text, when: "{theme.off|}", box: {left: 72, width: 300, top: 400, height: 40}, text: HIDDEN-LAYER}
            """);

        // Act
        var layout = PaginateParts([new PartInput("a", 0, null, false, Doc(Para("Body.")))], theme, options);

        // Assert: the tall picture (50 x 100 in a square box), the layer with the constant, and not the other one
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var picture = Assert.Single(layout.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Equal((50.0, 100.0), (picture.Draw.Width, picture.Draw.Height));
        var lines = layout.Pages[0].Items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines).Select(line => line.Text).ToList();
        Assert.Contains("SHOWN-LAYER", lines);
        Assert.DoesNotContain("HIDDEN-LAYER", lines);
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
    ///     Builds a document, parts, and theme that make a layout with every collection a caller can reach: several pages,
    ///     diagnostics, page labels, an outline, decoration text blocks, and lines with runs.
    /// </summary>
    /// <returns>The layout.</returns>
    private static PageLayout LayoutWithEveryCollection()
    {
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - {id: mark, kind: watermark, text: DRAFT, rotate: 45, opacity: 0.2, z: over}
            """);
        var runs = new Dictionary<string, RunSpec> { ["main"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count) };
        var document = Doc(Head(1, "Intro"), Para("text \uE000 " + Words(500)), Head(2, "More"), Para(Words(300)));
        return PaginateParts([new PartInput("a", 0, null, false, document)], theme, new LayoutOptions(runs, PageSide.Recto, true));
    }

    /// <summary>
    ///     Asserts that a collection of a layout cannot be modified through the interfaces it exposes.
    /// </summary>
    /// <typeparam name="T">The type of the elements.</typeparam>
    /// <param name="collection">The collection.</param>
    /// <param name="sample">An element to try to add.</param>
    private static void AssertCannotBeChanged<T>(IReadOnlyList<T> collection, T sample)
    {
        var list = Assert.IsAssignableFrom<IList<T>>(collection);
        Assert.True(list.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => list.Add(sample));
        Assert.Throws<NotSupportedException>(() => list.Clear());
        if (list.Count > 0)
        {
            Assert.Throws<NotSupportedException>(() => list[0] = sample);
            Assert.Throws<NotSupportedException>(() => list.RemoveAt(0));
        }
    }

    /// <summary>
    ///     Proves that the layout a caller receives cannot be changed through any of its collections: the pages, their
    ///     items, the diagnostics, the page labels, the outline, the lines of text blocks, and the runs of lines are all
    ///     read-only, so that a try to add, set, or remove fails and the layout stays as produced.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_Layout_CannotBeChangedThroughItsCollections()
    {
        // Act
        var layout = LayoutWithEveryCollection();
        var before = Describe(layout);

        // Assert: every collection path is read-only, with elements to try on
        var text = layout.Pages[0].Items.OfType<PlacedText>().First(item => item.Role == ItemRole.Content);
        var block = layout.Pages[0].Items.OfType<PlacedTextBlock>().First();
        AssertCannotBeChanged(layout.Pages, layout.Pages[0]);
        AssertCannotBeChanged(layout.Diagnostics, new Diagnostic(DiagnosticSeverity.Info, "PM0000", "x", null, null));
        AssertCannotBeChanged(layout.Labels!, layout.Labels![0]);
        AssertCannotBeChanged(layout.Outline, layout.Outline[0]);
        AssertCannotBeChanged(layout.Pages[0].Items, text);
        AssertCannotBeChanged(text.Runs, text.Runs[0]);
        AssertCannotBeChanged(block.Lines, text);
        Assert.NotEmpty(layout.Diagnostics);
        Assert.Equal(before, Describe(layout));
    }

    /// <summary>
    ///     Describes a whole layout as text: every page with its identity and geometry, every item with its bounds and its
    ///     own values (text, runs with face, size, color, and position, shapes, destinations, links, structure kinds),
    ///     the page labels, the outline, and the diagnostics.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The description; equal layouts give equal text.</returns>
    private static string Describe(PageLayout layout)
    {
        static string Run(PlacedRun run) => $"{run.Text}@{run.X:0.###}+{run.Width:0.###}/{run.Face.Family}{(run.Face.Bold ? "B" : string.Empty)}{(run.Face.Italic ? "I" : string.Empty)}{run.Size:0.###}#{run.Color}";
        static string Chain(StructureNode? node) => node is null ? "-" : string.Join('>', node.PathFromRoot().Select(n => n.Kind));
        static string Line(PlacedText line) => $"T[{line.Bounds}|{line.Baseline:0.###}|{line.Role}|{Chain(line.Node)}|{string.Join(',', line.Runs.Select(Run))}]";

        static string Item(PlacedItem item) => item switch
        {
            PlacedText text => Line(text),
            PlacedTextBlock block => $"B[{block.Bounds}|{block.Over}|{block.Opacity}|{block.Rotate}|{block.Watermark}|{string.Join(';', block.Lines.Select(Line))}]",
            PlacedShape shape => $"S[{shape.Bounds}|{shape.Fill}|{shape.Stroke}|{shape.Opacity}|{shape.Over}]",
            PlacedDestination destination => $"D[{destination.Bounds}|{destination.Name}]",
            PlacedLink link => $"L[{link.Bounds}|{link.Node.Uri}|{link.Node.Dest}]",
            PlacedFill fill => $"F[{fill.Bounds}|{fill.Color}]",
            PlacedRule rule => $"R[{rule.Bounds}|{rule.Color}]",
            _ => $"{item.GetType().Name}[{item.Bounds}]"
        };

        var pages = layout.Pages.Select(page => $"P{page.Number}:{page.Identity}:{page.Geometry}\n  " + string.Join("\n  ", page.Items.Select(Item)));
        var labels = (layout.Labels ?? []).Select(label => $"{label.StartPageIndex}/{label.Style}/{label.Prefix}/{label.FirstNumber}");
        var outline = layout.Outline.Select(entry => $"{entry.Title}/{entry.Depth}/{entry.Dest}/{entry.IsOpen}");
        var diagnostics = layout.Diagnostics.Select(d => $"{d.Severity}/{d.Code}/{d.Message}/{d.Source}/{d.Line}");
        return string.Join("\n", pages) + "\nLabels: " + string.Join(';', labels) + "\nOutline: " + string.Join(';', outline) + "\nDiagnostics: " + string.Join(';', diagnostics);
    }

    /// <summary>
    ///     Proves that laying out the same input twice gives the same layout in every part of it: the pages and their
    ///     identities, all items with their values, runs, and structure, the page labels, the outline, and the diagnostics,
    ///     and that the same holds when a table of contents has to settle.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_SameInputTwice_GivesSameLayout()
    {
        // Arrange
        PartInput[] withToc = [new("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new("body", 1, null, false, MixedDocument())];

        // Act
        var first = Describe(LayoutWithEveryCollection());
        var second = Describe(LayoutWithEveryCollection());
        var settledFirst = Describe(PaginateParts(withToc, DefaultTheme()));
        var settledSecond = Describe(PaginateParts(withToc, DefaultTheme()));

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(settledFirst, settledSecond);
        Assert.Contains("Labels: 0/LowerRoman", first, StringComparison.Ordinal);
        Assert.Contains("Outline: Intro/1/", first, StringComparison.Ordinal);
        Assert.Contains("PM0035", first, StringComparison.Ordinal);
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
    ///     part with the content frame of the side of each page (the gutter on the inside edge), keep all content inside
    ///     that frame, align content as the template asks, insert a blank page where a start rule asks for one, and give
    ///     that blank page the furniture of the blank template.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PartsWithTemplates_GivePagesOfTheirTemplateInsideTheirMargins()
    {
        // Arrange
        var theme = TemplateTheme("""
            defaults: {blank-template: blank}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72, gutter: 18, mirror: true}
              wide:
                inherits: default
                orientation: landscape
              centered:
                inherits: default
                content: {valign: middle}
              blank:
                inherits: default
                footer: {all: {center: "Intentionally blank"}}
            """);
        PartInput[] parts =
        [
            new("a", 0, null, false, Doc(Head(1, "One"), Para(Words(100)))),
            new("b", 1, "wide", false, Doc(Para(Words(400)))) { Start = PartStart.Recto },
            new("c", 2, "centered", false, Doc(Para("Short divider text."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert: the blank page is inserted, the parts keep their order, and the blank page carries the furniture of the blank template
        Assert.Equal(["a", "b", "c"], layout.Pages.Where(page => page.Identity!.Role != PageRole.Blank).Select(page => page.Identity!.PartId).Distinct().ToArray());
        var blank = Assert.Single(layout.Pages, page => page.Identity!.Role == PageRole.Blank);
        Assert.Empty(ContentOf(blank));
        Assert.Equal("Intentionally blank", string.Concat(blank.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).Select(text => text.Text)));

        // Assert: on every page the content lies in the frame of its side; the gutter is on the inside edge (left of a recto page)
        foreach (var page in layout.Pages.Where(page => page.Identity!.Role != PageRole.Blank))
        {
            var geometry = page.Geometry ?? new PageGeometry(layout.Setup.Width, layout.Setup.Height);
            var recto = page.Identity!.Side == PageSide.Recto;
            var left = recto ? 72 + 18 : 72;
            var right = geometry.Width - (recto ? 72 : 72 + 18);
            var content = ContentOf(page);
            Assert.All(content, text => Assert.True(text.Bounds.X >= left - 0.01 && text.Bounds.Right <= right + 0.01 && text.Bounds.Bottom <= geometry.Height - 72 + 0.01, $"{text.Text} on page {page.Number}"));
            Assert.Equal(left, content.Min(text => text.Bounds.X), 0.01);
            if (page.Identity.PartId == "b")
            {
                Assert.Equal((792.0, 612.0), (geometry.Width, geometry.Height));
            }
        }

        // Assert: part b starts on a recto page, and the centered template moves the short text of part c into the middle
        Assert.Equal(PageSide.Recto, layout.Pages.First(page => page.Identity!.PartId == "b" && page.Identity.Role != PageRole.Blank).Identity!.Side);
        var divider = ContentOf(layout.Pages.First(page => page.Identity!.PartId == "c"))[0];
        Assert.True(divider.Bounds.Y > 250, $"the divider text is in the middle of the page, not at {divider.Bounds.Y}");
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
    ///     Proves that the layers of a page template decorate every page behind and in front of the content, with the
    ///     colors, opacity, and kinds they ask for, that layers are chosen by side, that a watermark is decoration and not
    ///     content, that the content is not moved by any of them (the positions of all content lines equal those of an
    ///     undecorated layout), and that a picture that is missing and text that does not fit are reported.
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
                  - {id: band, kind: rect, fill: "#102030", opacity: 0.5, z: under, box: {left: 0, right: 0, top: 0, height: 30}}
                  - {id: verso-bar, kind: rect, fill: "#FF0000", on: verso, z: under, box: {left: 0, width: 10, top: 0, height: 10}}
                  - {id: rule, kind: rule, color: "#333333", thickness: 2pt, z: under, box: {left: 72, right: 72, top: 60}}
                  - {id: tag, kind: text, text: "TAG", z: over, box: {left: 400, width: 100, top: 10, height: 20}}
                  - {id: crowded, kind: text, text: "alpha beta gamma delta epsilon zeta eta theta iota kappa", z: over, box: {left: 400, width: 60, top: 40, height: 14}}
                  - {id: logo, kind: image, src: missing.png, z: under, box: {left: 10, width: 40, top: 10, height: 40}}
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

        // Assert: the same pages with the content at the same places
        Assert.Equal(bare.PageCount, decorated.PageCount);
        Assert.Equal(ContentLines(bare), ContentLines(decorated));
        for (var i = 0; i < bare.PageCount; i++)
        {
            Assert.Equal(ContentOf(bare.Pages[i]).Select(line => line.Bounds), ContentOf(decorated.Pages[i]).Select(line => line.Bounds));
        }

        foreach (var page in decorated.Pages)
        {
            var items = page.Items.ToList();
            var firstText = items.FindIndex(item => item is PlacedText { Role: ItemRole.Content });

            // Assert: layers under the content come first with their colors and opacity, layers over it come after it
            var band = Assert.IsType<PlacedShape>(items[0]);
            Assert.Equal((new Rgb(0x10, 0x20, 0x30), 0.5), (band.Fill!.Value, band.Opacity));
            Assert.Equal(new Rgb(0x33, 0x33, 0x33), Assert.Single(items.OfType<PlacedShape>(), shape => shape.Bounds.Height < 3 && !shape.Over).Fill);
            Assert.True(items.FindIndex(item => item is PlacedTextBlock { Watermark: true }) > firstText);
            Assert.All(items.OfType<PlacedTextBlock>().Where(block => !block.Watermark), block => Assert.True(block.Over && items.IndexOf(block) > firstText));

            // Assert: the layer for verso pages is only on verso pages
            var versoBars = items.OfType<PlacedShape>().Count(shape => shape.Fill == new Rgb(0xFF, 0, 0));
            Assert.Equal(page.Identity!.Side == PageSide.Verso ? 1 : 0, versoBars);
        }

        // Assert: the missing picture is reported (once for the document) and its layer is left out; the cramped text is reported and clipped
        Assert.Single(decorated.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem && d.Message.Contains("'logo'", StringComparison.Ordinal));
        Assert.Empty(decorated.Pages.SelectMany(page => page.Items.OfType<PlacedPicture>()));
        Assert.Single(decorated.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow && d.Message.Contains("'crowded'", StringComparison.Ordinal));
        Assert.DoesNotContain(bare.Diagnostics, d => d.Code is DiagnosticCodes.ImageProblem or DiagnosticCodes.TextOverflow);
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
    ///     Proves the rest of the numbering of page runs: a letter style with a prefix and a start value other than one, a run
    ///     that starts counting at another number, and the policy for blank pages (counted in the run or left without a
    ///     number), both in the text that the pages print and in the ranges of page labels handed to the renderer.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_PageRuns_PrefixLetterStyleStartAndBlankPolicy()
    {
        // Arrange: a one-page preface, then a body that must start on a right-hand page, which needs a blank page between
        var theme = TemplateTheme("""
            defaults: {blank-template: blank}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                footer: {all: {center: "[{page}]"}}
              blank:
                inherits: default
            """);
        PartInput[] parts =
        [
            new("preface", 0, null, false, Doc(Para("Preface."))) { Run = "front" },
            new("body", 1, null, false, Doc(Para("Body."))) { Run = "main", Restart = true, Start = PartStart.Recto }
        ];
        static LayoutOptions Options(BlankPolicy blanks) => new(
            new Dictionary<string, RunSpec>
            {
                ["front"] = new(PageNumberStyle.UpperAlpha, 3, blanks, "F-"),
                ["main"] = new(PageNumberStyle.Arabic, 10, BlankPolicy.Count)
            },
            PageSide.Recto,
            true);
        static string Footer(Page page) => string.Concat(page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).Select(text => text.Text));

        // Act
        var skipped = PaginateParts(parts, theme, Options(BlankPolicy.Skip));
        var counted = PaginateParts(parts, theme, Options(BlankPolicy.Count));

        // Assert: letters with the prefix from the start value, the blank page with no number or the next one, the body from 10
        Assert.Equal(["[F-C]", "[]", "[10]"], skipped.Pages.Select(Footer));
        Assert.Equal(["[F-C]", "[F-D]", "[10]"], counted.Pages.Select(Footer));
        Assert.Equal([PageRole.First, PageRole.Blank, PageRole.First], skipped.Pages.Select(page => page.Identity!.Role));

        // Assert: the ranges of labels follow the same rules (a page without a number starts a range of its own)
        (int Start, PageNumberStyle? Style, string? Prefix, int First)[] skippedRanges = [(0, PageNumberStyle.UpperAlpha, "F-", 3), (1, null, "F-", 1), (2, PageNumberStyle.Arabic, null, 10)];
        (int Start, PageNumberStyle? Style, string? Prefix, int First)[] countedRanges = [(0, PageNumberStyle.UpperAlpha, "F-", 3), (2, PageNumberStyle.Arabic, null, 10)];
        Assert.Equal(skippedRanges, skipped.Labels!.Select(label => (label.StartPageIndex, label.Style, label.Prefix, label.FirstNumber)));
        Assert.Equal(countedRanges, counted.Labels!.Select(label => (label.StartPageIndex, label.Style, label.Prefix, label.FirstNumber)));
    }

    /// <summary>
    ///     Proves that a generated table of contents and the lists of tables and figures link to the places they list and
    ///     print the labels of the pages those places are really on: every entry is a link rectangle to the destination of
    ///     its heading, table, or figure, and the label at the end of its line is the label of the page of that destination.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_TocAndLists_LinkToTheirTargetsAndPrintRealLabels()
    {
        // Arrange: chapters with a table and a diagram each, behind a table of contents and both lists
        var markdown = new System.Text.StringBuilder();
        for (var i = 1; i <= 6; i++)
        {
            markdown.Append(System.Globalization.CultureInfo.InvariantCulture, $"# Chapter {i}\n\n{Words(260)}\n\nTable: Data {i}\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n```mermaid {{caption=\"Flow {i}\"}}\ngraph LR\n  A --> B\n```\n\n");
        }

        var body = MarkdownParser.Parse([new MarkdownSource("t.md", markdown.ToString())], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts =
        [
            new("toc", 0, null, false, Doc()) { Kind = PartKind.Toc, Depth = 1 },
            new("lot", 1, null, false, Doc()) { Kind = PartKind.ListOfTables },
            new("lof", 2, null, false, Doc()) { Kind = PartKind.ListOfFigures },
            new("body", 3, null, false, body) { Start = PartStart.Next }
        ];

        // Act
        var layout = Paginator.Paginate(parts, DefaultTheme(), FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Lists")), false, LayoutOptions.Default with { Images = ImageLibrary.None });

        // Assert: every destination is known and the generated pages link to each of them
        var labelOf = layout.Pages
            .SelectMany(page => page.Items.OfType<PlacedDestination>().Select(destination => (destination.Name, page.Identity!.Label)))
            .ToDictionary(entry => entry.Name, entry => entry.Label, StringComparer.Ordinal);
        var generated = layout.Pages.Where(page => page.Identity!.PartId is "toc" or "lot" or "lof").ToList();
        var links = generated.SelectMany(page => page.Items.OfType<PlacedLink>()).Select(link => link.Node.Dest).ToList();
        Assert.Equal(layout.Outline.Select(entry => entry.Dest).Concat(Enumerable.Range(1, 6).Select(i => $"pm:table-{i}")).Concat(Enumerable.Range(1, 6).Select(i => $"pm:figure-{i}")).Order(StringComparer.Ordinal), links.Order(StringComparer.Ordinal));
        Assert.All(links, dest => Assert.True(labelOf.ContainsKey(dest!), dest));

        // Assert: the labels printed at the ends of the lines are the real labels of the pages of the targets: first the
        // chapters of the table of contents, then the tables, then the figures
        var generatedLines = generated.SelectMany(ContentOf).Where(line => line.Runs.Count > 1).Select(line => line.Runs[^1].Text).ToList();
        var targets = layout.Outline.Select(entry => entry.Dest).Concat(Enumerable.Range(1, 6).Select(i => $"pm:table-{i}")).Concat(Enumerable.Range(1, 6).Select(i => $"pm:figure-{i}"));
        Assert.Equal(targets.Select(dest => labelOf[dest]), generatedLines);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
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

    /// <summary>
    ///     Proves that the layout of the table of contents leaves out the headings of a part that is not in the contents,
    ///     while the part is laid out in full, its captions are listed, and its outline entry and destination stay.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocExclusion_PartNotInToc_DropsHeadingsKeepsOutlineAndCaptions()
    {
        // Arrange
        PartInput[] parts =
        [
            new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc, Depth = 6 },
            new PartInput("lot", 1, null, false, Doc()) { Kind = PartKind.ListOfTables, Start = PartStart.Next },
            new PartInput("shown", 2, null, false, Doc(Head(1, "Visible Chapter"), Para("Text."))) { Start = PartStart.Next },
            new PartInput("hidden", 3, null, false, Doc(Head(1, "Hidden Chapter"), Para("Text."))) { Start = PartStart.Next, InToc = false }
        ];

        // Act
        var layout = PaginateParts(parts, TemplateTheme("name: Plain\n"));

        // Assert
        var contents = layout.Pages.Where(page => page.Identity!.PartId == "toc").SelectMany(ContentOf).Select(line => line.Text).ToList();
        Assert.Contains(contents, line => line.StartsWith("Visible Chapter", StringComparison.Ordinal));
        Assert.DoesNotContain(contents, line => line.Contains("Hidden Chapter", StringComparison.Ordinal));
        var hidden = layout.Pages.Single(page => page.Identity!.PartId == "hidden");
        Assert.Contains("Hidden Chapter", ContentOf(hidden).Select(line => line.Text));
        var entry = Assert.Single(layout.Outline, candidate => candidate.Title == "Hidden Chapter");
        Assert.Contains(hidden.Items.OfType<PlacedDestination>(), destination => destination.Name == entry.Dest);
    }

    /// <summary>
    ///     Proves that the layout of the table of contents follows its presentation keys: no page label and no leader
    ///     when page numbers are off, the connector glyph in its color before the entries of its levels, the entries
    ///     offset by their own indent, and every entry still a link.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocPresentation_NoPageNumbersConnectorAndIndent()
    {
        // Arrange
        var theme = TemplateTheme("""
            navigation:
              toc:
                page-numbers: false
                connector: {glyph: "└", color: "#2F6B3A", levels: [2]}
            styles:
              toc-2: {indent: 30}
              toc-3: {indent: 50}
            """);
        PartInput[] parts =
        [
            new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new PartInput("body", 1, null, false, Doc(Head(1, "Alpha"), Para("Text."), Head(2, "Beta"), Para("Text."), Head(3, "Gamma"), Para("Text."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert: the title and three entries, none with a label or a leader
        var lines = layout.Pages.Where(page => page.Identity!.PartId == "toc").SelectMany(ContentOf).ToList();
        Assert.Equal(["Contents", "Alpha", "└ Beta", "Gamma"], lines.Select(line => line.Text));
        Assert.All(lines.Skip(1), line => Assert.False(line.Text.Any(c => char.IsDigit(c) || c == '.'), line.Text));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: the glyph is colored and the title is not, the offsets are the indents of the levels, entries are links
        var beta = lines[2];
        Assert.Equal(Rgb.FromHex("#2F6B3A"), beta.Runs[0].Color);
        Assert.Equal(72 + 30, beta.Runs[0].X, 0.01);
        Assert.Equal(72 + 50, lines[3].Runs[0].X, 0.01);
        Assert.Equal(72, lines[1].Runs[0].X, 0.01);
        Assert.All(lines.Skip(1), line => Assert.All(line.Runs, run => Assert.NotNull(run.Link)));
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> reaches the lines that layout places: the heading and its entry in the
    ///     contents (not the page label), the running header text after its fields are expanded, and a text layer,
    ///     while a paragraph of another style keeps what was written.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextTransform_TransformsContentsAndFurniture()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              h1: {text-transform: uppercase}
              toc-1: {text-transform: uppercase}
              furn: {text-transform: uppercase}
            page-templates:
              default:
                header: {all: {left: "Orchard {title}"}}
                layers:
                  - {id: quiet, kind: text, box: {left: 72, width: 200, top: 600, height: 20}, text: "Quiet Lane"}
            """);
        PartInput[] parts =
        [
            new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new PartInput("body", 1, null, false, Doc(Head(1, "Alpha Grove"), Para("Mixed Case."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert: the heading and the entry are in capitals, with the page label as it is
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var entry = layout.Pages.Where(page => page.Identity!.PartId == "toc").SelectMany(ContentOf).Single(line => line.Text.StartsWith("ALPHA", StringComparison.Ordinal));
        Assert.EndsWith("2", entry.Text, StringComparison.Ordinal);
        var page = layout.Pages.Single(candidate => candidate.Identity!.PartId == "body");
        Assert.Equal(["ALPHA GROVE", "Mixed Case."], ContentOf(page).Select(line => line.Text));

        // Assert: the header text is in capitals after the field was expanded, and so is the text layer
        var header = page.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header);
        Assert.Equal("ORCHARD SUBSYSTEM", header.Text);
        Assert.Contains(page.Items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines), line => line.Text == "QUIET LANE");
    }

    /// <summary>
    ///     Proves that the table options reach the pages: a table that takes part of the width, the frame and column lines
    ///     of the vertical mode with their own frame color, the text of every cell in the middle of its row, and that a
    ///     table of many rows still breaks between rows with every line inside the page margins.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Table_VerticalBordersValignPaddingStripeWidth()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              table:
                borders: vertical
                outer-border-color: "#B3261E"
                valign: middle
                stripe-start: odd
                padding: [4, 6, 4, 10]
                width: 50%
            """);

        // Act
        var layout = TableTestSupport.Layout(TableTestSupport.Rows(60), theme);

        // Assert: the table fills half of the content width (468 points), and the pages have more than one page of rows
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(layout.Pages.Count > 1);
        var first = layout.Pages[0];
        Assert.Equal(234, first.Items.OfType<PlacedFill>().Max(fill => fill.Bounds.Width), 0.01);

        // Assert: frame lines in the color of the frame on every page, from the left edge to the half of the width
        var red = Rgb.FromHex("#B3261E");
        Assert.All(layout.Pages, page => Assert.Contains(page.Items.OfType<PlacedRule>(), rule => rule.Color == red && rule.Bounds.Width < 2 && rule.Bounds.X < 73));
        Assert.All(layout.Pages, page => Assert.Contains(page.Items.OfType<PlacedRule>(), rule => rule.Color == red && rule.Bounds.Width < 2 && rule.Bounds.X > 72 + 234 - 2));

        // Assert: the lines inside the table (between columns, under the header) keep their own colors
        Assert.All(layout.Pages, page => Assert.Contains(page.Items.OfType<PlacedRule>(), rule => rule.Color != red && rule.Bounds.Width < 2 && rule.Bounds.X > 73 && rule.Bounds.X < 72 + 234 - 2));
        Assert.All(layout.Pages, page => Assert.DoesNotContain(page.Items.OfType<PlacedRule>(), rule => rule.Color == red && rule.Bounds.Width < 2 && rule.Bounds.X > 73 && rule.Bounds.X < 72 + 234 - 2));

        // Assert: the text starts at the left padding, and no line leaves the margins of the page
        Assert.Contains(first.Items.OfType<PlacedText>(), text => text.Text == "ID" && Math.Abs(text.Bounds.X - 82) < 0.01);
        Assert.All(layout.Pages, page => Assert.All(page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Content), text => Assert.True(text.Bounds.Y + text.Bounds.Height <= 792 - 72 + 0.01, $"{text.Text} ends at {text.Bounds.Y + text.Bounds.Height}")));
    }

    /// <summary>
    ///     Proves that a theme that states every table option at its default value (the padding on four sides, a width of
    ///     100%, text at the top, stripes from the second row, the frame in the color of the lines) lays a table that
    ///     continues over several pages out exactly as a theme that states none of them: every placed item is the same.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Table_DefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        var restated = TemplateTheme("""
            styles:
              table: {borders: horizontal, padding: [3, 5, 3, 5], valign: top, stripe-start: even, width: 100%, outer-border-color: "#C9CED6"}
            """);
        var markdown = "Intro.\n\n" + TableTestSupport.Rows(90);
        static string Describe(PageLayout layout) => string.Join(
            "|",
            layout.Pages.SelectMany(page => page.Items.Select(item => item switch
            {
                PlacedText text => $"T{text.Bounds},{text.Text}",
                PlacedFill fill => $"F{fill.Bounds},{fill.Color}",
                PlacedRule rule => $"R{rule.Bounds},{rule.Color}",
                _ => item.GetType().Name
            })));

        // Act
        var plain = TableTestSupport.Layout(markdown);
        var same = TableTestSupport.Layout(markdown, restated);

        // Assert
        Assert.True(plain.Pages.Count > 1);
        Assert.Equal(Describe(plain), Describe(same));
    }

    /// <summary>
    ///     Describes every placed item of a layout by its kind, position, and text, so that two layouts compare as a whole.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>One line of text per layout.</returns>
    private static string DescribeItems(PageLayout layout) => string.Join(
        "|",
        layout.Pages.SelectMany(page => page.Items.Select(item => item switch
        {
            PlacedText text => $"T{text.Bounds},{text.Role},{text.Text}",
            PlacedFill fill => $"F{fill.Bounds},{fill.Color}",
            PlacedRule rule => $"R{rule.Bounds},{rule.Color}",
            PlacedLink link => $"L{link.Bounds},{link.Node.Dest}",
            _ => item.GetType().Name
        })));

    /// <summary>
    ///     Proves that a template that states the geometry of its header and footer at the defaults (the rule three
    ///     points from its row, no inset, the cells aligned as their place says) lays out every page exactly as a template
    ///     that states none of it, and that the same template with the geometry of the feature does not.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_HeaderFooterGeometry_DefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        static Theme Themed(string rule, string inset, string leftAlign, string centerAlign, string rightAlign) => TemplateTheme(
            "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    header-distance: 60\n    footer-distance: 36\n"
            + $"    header:\n      rule: {{style: single, thickness: 1pt, color: \"#444444\"{rule}}}\n{inset}      all: {{left: {{text: [\"Long header line\", \"Hi\"]{leftAlign}}}, right: {{text: \"Page {{page}}\"{rightAlign}}}}}\n"
            + $"    footer:\n      rule: {{style: single, thickness: 1pt, color: \"#444444\"{rule}}}\n{inset}      all: {{center: {{text: \"Page {{page}} of {{pages}}\"{centerAlign}}}}}\n");
        PartInput[] parts =
        [
            new PartInput("a", 0, null, false, Doc(Para("First page."))),
            new PartInput("b", 1, null, false, Doc(Para("Second page."))) { Start = PartStart.Next }
        ];

        // Act
        var none = PaginateParts(parts, Themed(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));
        var restated = PaginateParts(parts, Themed(", offset: 3pt", "      inset: {left: 0, right: 0pt}\n", ", align: left", ", align: center", ", align: right"));
        var geometry = PaginateParts(parts, Themed(", offset: 10pt", "      inset: {left: -8pt, right: 16pt}\n", ", align: right", ", align: left", ", align: left"));

        // Assert
        Assert.Equal(2, none.PageCount);
        Assert.DoesNotContain(none.Diagnostics.Concat(restated.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(DescribeItems(none), DescribeItems(restated));
        Assert.NotEqual(DescribeItems(none), DescribeItems(geometry));
    }

    /// <summary>
    ///     Proves that the cells of a header are aligned left, center, or right inside their own width: the short second
    ///     line of each cell lines up with the long first line at the edge or the middle that the alignment names, on
    ///     every page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_HeaderFooterGeometry_CellAlign_LeftCenterAndRight_AlignTheLinesOfTheCell()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header:
                  all:
                    left: {text: ["Alpha Nursery Lane", "Aa"], align: right}
                    center: {text: ["Beta Orchard Grove", "Bb"], align: left}
                    right: {text: ["Gamma Pear Walk", "Cc"], align: center}
            """);
        PartInput[] parts =
        [
            new PartInput("a", 0, null, false, Doc(Para("First page."))),
            new PartInput("b", 1, null, false, Doc(Para("Second page."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        Assert.Equal(2, layout.PageCount);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        foreach (var page in layout.Pages)
        {
            var header = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Header).ToList();
            Area Of(string text) => header.Single(line => line.Text == text).Bounds;
            Assert.Equal(Of("Alpha Nursery Lane").Right, Of("Aa").Right, 0.01);
            Assert.True(Of("Aa").X > Of("Alpha Nursery Lane").X + 5);
            Assert.Equal(Of("Beta Orchard Grove").X, Of("Bb").X, 0.01);
            Assert.Equal(Of("Gamma Pear Walk").X + (Of("Gamma Pear Walk").Width / 2), Of("Cc").X + (Of("Cc").Width / 2), 0.01);
        }
    }

    /// <summary>
    ///     Proves that the contents and both lists print no page label and no leader when page numbers are switched off,
    ///     that a long entry wraps over lines that carry neither (the title may use the width of the label column), that
    ///     every run of every entry is still a link to the caption it lists, and that the built-in look prints both.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocPresentation_NoPageNumbers_ListsAndWrappedEntriesStayLinks()
    {
        // Arrange
        const string caption = "The flow of fruit through the packing house and onward to the cold store for the winter months and the long road back to the orchard";
        var body = MarkdownParser.Parse([new MarkdownSource("t.md", $"# Alpha\n\nText.\n\nTable: {caption}\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n```mermaid {{caption=\"{caption}\"}}\ngraph LR\n  A --> B\n```\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() =>
        [
            new("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new("lot", 1, null, false, Doc()) { Kind = PartKind.ListOfTables, Start = PartStart.Next },
            new("lof", 2, null, false, Doc()) { Kind = PartKind.ListOfFigures, Start = PartStart.Next },
            new("body", 3, null, false, body) { Start = PartStart.Next }
        ];
        var options = LayoutOptions.Default with { Images = ImageLibrary.None };
        var off = TemplateTheme("navigation: {toc: {page-numbers: false}}\n");

        // Act
        var plain = Paginator.Paginate(Parts(), TemplateTheme("name: Plain\n"), FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Lists")), false, options);
        var listed = Paginator.Paginate(Parts(), off, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Lists")), false, options);

        // Assert
        static List<PlacedText> Entries(PageLayout layout, string part) => [.. layout.Pages.Where(page => page.Identity!.PartId == part).SelectMany(ContentOf).Skip(1)];
        foreach (var part in new[] { "toc", "lot", "lof" })
        {
            var lines = Entries(listed, part);
            Assert.NotEmpty(lines);
            Assert.All(lines, line => Assert.All(line.Runs, run => Assert.NotNull(run.Link)));
            Assert.All(lines, line => Assert.DoesNotContain(line.Runs, run => run.Text.Contains('.') && run.Text.Trim('.', ' ').Length == 0));
            Assert.All(lines, line => Assert.False(char.IsDigit(line.Text[^1]), line.Text));

            // The built-in look ends the last line of every entry with the label of the page of its target
            Assert.True(char.IsDigit(Entries(plain, part)[^1].Text[^1]));
        }

        // Assert: the long entry of each list wraps, and its lines are all links to the same destination
        foreach (var part in new[] { "lot", "lof" })
        {
            var lines = Entries(listed, part);
            Assert.True(lines.Count >= 2, $"{part} wraps");
            Assert.Single(lines.SelectMany(line => line.Runs).Select(run => run.Link!.Dest).Distinct());
            Assert.EndsWith("orchard", lines[^1].Text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the connector glyph stands in its own color before the entries of its levels only, that the lines
    ///     of a title that wraps start after the glyph and not under it, and that an entry of another level, a list, and
    ///     the title of the contents get no glyph.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocPresentation_Connector_WrapsTheTitleAfterTheGlyph()
    {
        // Arrange
        const string title = "A subsection title that is long enough to wrap onto a second line of the entry in the contents of the document";
        var theme = TemplateTheme("""
            navigation:
              toc:
                connector: {glyph: "└", color: "#2F6B3A", levels: [2]}
                page-numbers: false
            """);
        PartInput[] parts =
        [
            new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new PartInput("body", 1, null, false, Doc(Head(1, "Alpha"), Para("Text."), Head(2, title), Para("Text."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        var lines = layout.Pages.Where(page => page.Identity!.PartId == "toc").SelectMany(ContentOf).ToList();
        Assert.Equal("Contents", lines[0].Text);
        Assert.DoesNotContain("└", lines[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("└", lines[1].Text, StringComparison.Ordinal);
        Assert.True(lines.Count >= 4, "the title of the second entry wraps");
        Assert.StartsWith("└ ", lines[2].Text, StringComparison.Ordinal);
        Assert.Equal(Rgb.FromHex("#2F6B3A"), lines[2].Runs[0].Color);
        var titleX = lines[2].Runs[1].X;
        Assert.True(titleX > lines[2].Runs[0].X + 4, "the title starts after the glyph");
        Assert.All(lines.Skip(3), line => Assert.Equal(titleX, line.Runs[0].X, 0.01));
        Assert.DoesNotContain("└", string.Concat(lines.Skip(3).Select(line => line.Text)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a theme that states the contents keys at their defaults (page numbers on, no connector, the indent
    ///     that the step gives for each level) lays out the contents and both lists exactly as a theme that states none.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocPresentation_DefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        var body = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha\n\nText.\n\n## Beta\n\nText.\n\n### Gamma\n\nText.\n\nTable: Sizes\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n```mermaid {caption=\"Flow\"}\ngraph LR\n  A --> B\n```\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts =
        [
            new("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new("lot", 1, null, false, Doc()) { Kind = PartKind.ListOfTables, Start = PartStart.Next },
            new("lof", 2, null, false, Doc()) { Kind = PartKind.ListOfFigures, Start = PartStart.Next },
            new("body", 3, null, false, body) { Start = PartStart.Next }
        ];
        var options = LayoutOptions.Default with { Images = ImageLibrary.None };
        var restated = TemplateTheme("navigation: {toc: {page-numbers: true, connector: none}}\nstyles:\n  toc-1: {indent: 0, text-transform: none}\n  toc-2: {indent: 14}\n  toc-3: {indent: 28}\n");
        var themed = TemplateTheme("navigation: {toc: {page-numbers: false}}\nstyles:\n  toc-2: {indent: 30}\n");

        // Act
        var none = Paginator.Paginate(parts, TemplateTheme("name: Plain\n"), FontLibrary.Default, MetaMap.Empty, false, options);
        var same = Paginator.Paginate(parts, restated, FontLibrary.Default, MetaMap.Empty, false, options);
        var other = Paginator.Paginate(parts, themed, FontLibrary.Default, MetaMap.Empty, false, options);

        // Assert
        Assert.Equal(4, none.PageCount);
        Assert.Equal(DescribeItems(none), DescribeItems(same));
        Assert.NotEqual(DescribeItems(none), DescribeItems(other));
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> reaches the lines of paragraphs with their inline and code span text, the
    ///     cells and caption of a table, the text of a footer, a text layer, and the title of the contents, and that a code
    ///     block, the markers and numbers of a list, the heading of a style without the key, the page labels of the
    ///     contents entries, and the titles of the outline are not changed.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextTransform_ParagraphsTablesFurnitureAndLayers_AreChangedOthersAreNot()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              body: {text-transform: uppercase}
              toc-title: {text-transform: lowercase}
              toc-1: {text-transform: lowercase}
              furn: {text-transform: uppercase}
            page-templates:
              default:
                footer: {all: {left: "Rev {title} {page}", center: none, right: none}}
                layers:
                  - {id: quiet, kind: text, box: {left: 72, width: 200, top: 600, height: 20}, text: "Quiet Lane {title}"}
            """);
        var body = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha Grove\n\nMixed *Case* body with `code Span` text.\n\n1. First Item\n\n```text\nlet Orchard = 1\n```\n\nTable: Apple sizes\n\n| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts =
        [
            new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc, Run = "front" },
            new PartInput("body", 1, null, false, body) { Start = PartStart.Next, Run = "main" }
        ];
        var options = new LayoutOptions(
            new Dictionary<string, RunSpec> { ["front"] = new(PageNumberStyle.UpperRoman, 1, BlankPolicy.Count), ["main"] = new(PageNumberStyle.UpperAlpha, 1, BlankPolicy.Count, "App-") },
            PageSide.Recto,
            true)
        {
            Images = ImageLibrary.None
        };

        // Act
        var layout = PaginateParts(parts, theme, options);

        // Assert: the title and the entry of the contents follow their styles, and the label of the page is as it is
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var contents = layout.Pages.Single(page => page.Identity!.PartId == "toc");
        Assert.Equal("contents", ContentOf(contents)[0].Text);
        Assert.EndsWith("App-A", ContentOf(contents)[1].Text, StringComparison.Ordinal);
        Assert.StartsWith("alpha grove", ContentOf(contents)[1].Text, StringComparison.Ordinal);

        // Assert: the paragraph (with its inline and code span text), the list item, and the table (cells and caption) are in capitals
        var text = ContentOf(layout.Pages.Single(page => page.Identity!.PartId == "body")).Select(line => line.Text).ToList();
        Assert.Contains("MIXED CASE BODY WITH CODE SPAN TEXT.", text);
        Assert.Contains("FIRST ITEM", text);
        Assert.Contains("PIPPIN", text);
        Assert.Contains("TABLE 1: APPLE SIZES", text);

        // Assert: the code block, the marker and the digits, and the heading (a style without the key) are as written
        Assert.Contains("let Orchard = 1", text);
        Assert.Contains("1.", text);
        Assert.Contains("120", text);
        Assert.Contains("Alpha Grove", text);
        Assert.Equal("Alpha Grove", Assert.Single(layout.Outline).Title);

        // Assert: the footer and the text layer are in capitals after their fields are expanded
        var page = layout.Pages.Single(candidate => candidate.Identity!.PartId == "body");
        Assert.Equal("REV SUBSYSTEM APP-A", page.Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Footer).Text);
        Assert.Contains(page.Items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines), line => line.Text == "QUIET LANE SUBSYSTEM");
    }

    /// <summary>
    ///     Proves that the contents and the lists keep the entries of a part that is not in the contents: with captioned
    ///     tables and figures in the excluded part, the list of tables and the list of figures list them as they do when the
    ///     part is listed, while its headings are only in the part itself and in the outline.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocExclusion_PartNotInToc_KeepsTheEntriesOfItsTablesAndFigures()
    {
        // Arrange
        var hidden = MarkdownParser.Parse([new MarkdownSource("t.md", "# Hidden Chapter\n\nText.\n\nTable: Hidden sizes\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n```mermaid {caption=\"Hidden flow\"}\ngraph LR\n  A --> B\n```\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts(bool inToc) =>
        [
            new("toc", 0, null, false, Doc()) { Kind = PartKind.Toc, Depth = 6 },
            new("lot", 1, null, false, Doc()) { Kind = PartKind.ListOfTables, Start = PartStart.Next },
            new("lof", 2, null, false, Doc()) { Kind = PartKind.ListOfFigures, Start = PartStart.Next },
            new("shown", 3, null, false, Doc(Head(1, "Visible Chapter"), Para("Text."))) { Start = PartStart.Next },
            new("hidden", 4, null, false, hidden) { Start = PartStart.Next, InToc = inToc }
        ];
        var options = LayoutOptions.Default with { Images = ImageLibrary.None };
        var theme = TemplateTheme("name: Plain\n");

        // Act
        var listed = Paginator.Paginate(Parts(true), theme, FontLibrary.Default, MetaMap.Empty, false, options);
        var excluded = Paginator.Paginate(Parts(false), theme, FontLibrary.Default, MetaMap.Empty, false, options);

        // Assert: the headings are out of the contents only, the outline keeps them
        static List<string> Part(PageLayout layout, string id) => [.. layout.Pages.Where(page => page.Identity!.PartId == id).SelectMany(ContentOf).Select(line => line.Text)];
        Assert.Contains(Part(listed, "toc"), line => line.StartsWith("Hidden Chapter", StringComparison.Ordinal));
        Assert.DoesNotContain(Part(excluded, "toc"), line => line.Contains("Hidden Chapter", StringComparison.Ordinal));
        Assert.Contains("Hidden Chapter", excluded.Outline.Select(entry => entry.Title));

        // Assert: both lists keep their entries, with the same lines and the same links
        Assert.Contains(Part(excluded, "lot"), line => line.StartsWith("Table 1: Hidden sizes", StringComparison.Ordinal));
        Assert.Contains(Part(excluded, "lof"), line => line.StartsWith("Figure 1: Hidden flow", StringComparison.Ordinal));
        Assert.Equal(Part(listed, "lot"), Part(excluded, "lot"));
        Assert.Equal(Part(listed, "lof"), Part(excluded, "lof"));
        var links = excluded.Pages.Where(page => page.Identity!.PartId is "lot" or "lof").SelectMany(page => page.Items.OfType<PlacedLink>()).Select(link => link.Node.Dest).ToList();
        Assert.Equal(["pm:table-1", "pm:figure-1"], links.Order(StringComparer.Ordinal).Reverse());
    }

    /// <summary>
    ///     Proves the whole pattern of the vertical border mode on the pages of a table: the lines along the top, under
    ///     the header, and along the bottom (and none between body rows), the frame on both sides of every row, the lines
    ///     between columns on every page, and no line between two columns across a cell that spans them.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Table_VerticalBorders_DrawTheWholePatternOnEveryPageAndNotAcrossSpans()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  table: {borders: vertical}\n", out _);
        const string spanning = "+-----+-----+-----+\n| a   | b   | c   |\n+=====+=====+=====+\n| wide      | x   |\n+-----+-----+-----+\n| p   | q   | r   |\n+-----+-----+-----+\n";

        // Act
        var spanned = TableTestSupport.Layout(spanning, theme);
        var many = TableTestSupport.Layout(TableTestSupport.Rows(60), theme);

        // Assert: along the columns, the three rows have four, three (no line across "wide"), and four lines
        static bool Vertical(PlacedRule rule) => rule.Bounds.Width < 2 && rule.Bounds.Height > 5;
        static bool Horizontal(PlacedRule rule) => rule.Bounds.Height < 2 && rule.Bounds.Width > 100;
        var rows = spanned.Pages[0].Items.OfType<PlacedRule>().Where(Vertical).GroupBy(rule => Math.Round(rule.Bounds.Y, 1)).OrderBy(group => group.Key).Select(group => group.Count()).ToList();
        Assert.Equal([4, 3, 4], rows);
        Assert.Equal(3, spanned.Pages[0].Items.OfType<PlacedRule>().Count(Horizontal));

        // Assert: on every page of the long table the frame stands, the lines between columns stand, and the lines along the
        // rows are the top and the header rule (the header repeats), and the bottom on the last page
        Assert.True(many.Pages.Count > 1);
        for (var index = 0; index < many.Pages.Count; index++)
        {
            var rules = many.Pages[index].Items.OfType<PlacedRule>().ToList();
            var verticals = rules.Where(Vertical).ToList();
            Assert.Contains(verticals, rule => Math.Abs(rule.Bounds.X - 72) < 1);
            Assert.Contains(verticals, rule => Math.Abs(rule.Bounds.Right - 540) < 1);
            Assert.Equal(verticals.GroupBy(rule => Math.Round(rule.Bounds.Y, 1)).Count() * 4, verticals.Count);
            Assert.Equal(index == many.Pages.Count - 1 ? 3 : 2, rules.Count(Horizontal));
        }
    }

    /// <summary>
    ///     Proves that the padding of the table style reaches the table of the signatories: the header text stands the
    ///     padding of the left side from the edge of the table, and a table style that states the default padding lays the
    ///     part out exactly as one that states none.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Table_CellPadding_ReachesTheSignatoryTables()
    {
        // Arrange
        var metadata = new MetaMap([new KeyValuePair<string, MetaValue>("approver", new MetaList([new MetaScalar("Ann Author")]))]);
        PartInput[] parts = [new PartInput("sign", 0, null, false, Doc()) { Kind = PartKind.Signatories }];
        PageLayout Lay(string options) => Paginator.Paginate(parts, TableTestSupport.BindTheme($"styles:\n  table: {{{options}}}\n", out _), FontLibrary.Default, metadata, false, null);

        // Act
        var plain = Lay("size: 9.5");
        var restated = Lay("padding: [3, 5, 3, 5]");
        var wide = Lay("padding: [2, 6, 2, 12]");

        // Assert
        static double HeaderX(PageLayout layout) => layout.Pages[0].Items.OfType<PlacedText>().First(text => text.Text == "Name").Bounds.X;
        Assert.Equal(72 + 5, HeaderX(plain), 0.01);
        Assert.Equal(72 + 12, HeaderX(wide), 0.01);
        Assert.Equal(DescribeItems(plain), DescribeItems(restated));
    }

    /// <summary>
    ///     Proves that a table of many rows keeps its width share and its stripes on every page that holds a part of it:
    ///     every page fills half of the content width, and the shaded rows alternate by the number of the row in the table
    ///     (the odd rows when the stripes start odd), also at the start of a continuation page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Table_StripeStartAndWidth_ContinueOnEveryPageOfALongTable()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("styles:\n  table: {stripe-start: odd, width: 50%}\n", out _);

        // Act
        var layout = TableTestSupport.Layout(TableTestSupport.Rows(60), theme);

        // Assert
        Assert.True(layout.Pages.Count > 1);
        var seen = 0;
        foreach (var page in layout.Pages)
        {
            var fills = page.Items.OfType<PlacedFill>().Where(fill => fill.Bounds.Width > 100 && fill.Bounds.Height > 8).ToList();
            Assert.All(fills, fill => Assert.Equal(234, fill.Bounds.Width, 0.01));
            foreach (var line in ContentOf(page).Where(text => text.Text.StartsWith('R') && text.Text.Length <= 3))
            {
                var number = int.Parse(line.Text[1..], System.Globalization.CultureInfo.InvariantCulture);
                var shaded = fills.Any(fill => fill.Color != Rgb.FromHex("#E8ECF1") && fill.Bounds.Y < line.Bounds.Y && line.Bounds.Y < fill.Bounds.Bottom);
                Assert.Equal(number % 2 == 1, shaded);
                seen++;
            }
        }

        Assert.Equal(60, seen);
    }

    /// <summary>
    ///     Proves that the alignment, padding, stripes, and width of a table follow its style: a cell of one line stands at
    ///     the top, in the middle, or at the bottom of the lines of the taller cell next to it, the padding is read as one,
    ///     two, or four values, the stripes start at the first or second body row, the table has the share of the content
    ///     width, and the signatory table has the same padding.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Table_CellLayout_AlignPaddingStripesAndWidthFollowTheStyle()
    {
        // Arrange
        const string markdown = "| Item | Notes |\n|---|---:|\n| Cedar | Prune lightly each winter, mulch the base well in spring, and water deeply through the dry weeks of late summer so the roots stay strong. |\n| Maple | Short. |\n";
        static Theme Themed(string options) => TableTestSupport.BindTheme($"styles:\n  table: {{{options}}}\n", out _);
        static PlacedText Line(PageLayout layout, string text) => layout.Pages[0].Items.OfType<PlacedText>().First(item => item.Text.StartsWith(text, StringComparison.Ordinal));

        // Act
        var plain = TableTestSupport.Layout(markdown);
        var top = TableTestSupport.Layout(markdown, Themed("valign: top, width: 50%, stripe-start: odd"));
        var middle = TableTestSupport.Layout(markdown, Themed("valign: middle, width: 50%"));
        var bottom = TableTestSupport.Layout(markdown, Themed("valign: bottom, width: 50%"));
        var single = TableTestSupport.Layout(markdown, Themed("padding: 6"));
        var pair = TableTestSupport.Layout(markdown, Themed("padding: [2, 10]"));
        var four = TableTestSupport.Layout(markdown, Themed("padding: [1, 2, 3, 4]"));

        // Assert: the short cell is at the top, in the middle, or at the bottom of the lines of the tall one
        var notes = top.Pages[0].Items.OfType<PlacedText>().Where(item => item.Bounds.X > 100 && item.Bounds.Y < Line(top, "Maple").Bounds.Y - 1 && item.Bounds.Y > Line(top, "Notes").Bounds.Bottom).ToList();
        Assert.True(notes.Count >= 3, $"{notes.Count} lines of notes");
        Assert.Equal(notes[0].Bounds.Y, Line(top, "Cedar").Bounds.Y, 0.5);
        Assert.Equal((notes[0].Bounds.Y + notes[^1].Bounds.Y) / 2, Line(middle, "Cedar").Bounds.Y, 6.2);
        Assert.True(Line(middle, "Cedar").Bounds.Y > Line(top, "Cedar").Bounds.Y + 5, "the middle is lower than the top");
        Assert.Equal(notes[^1].Bounds.Y, Line(bottom, "Cedar").Bounds.Y, 0.5);

        // Assert: the padding of the left side moves the text, the right side the end of the right-aligned column, the other two the rows
        Assert.Equal(72 + 5, Line(plain, "Cedar").Bounds.X, 0.01);
        Assert.Equal(72 + 6, Line(single, "Cedar").Bounds.X, 0.01);
        Assert.Equal(72 + 10, Line(pair, "Cedar").Bounds.X, 0.01);
        Assert.Equal(72 + 4, Line(four, "Cedar").Bounds.X, 0.01);
        Assert.Equal(540 - 6, Line(single, "Short.").Bounds.Right, 0.01);
        Assert.Equal(540 - 10, Line(pair, "Short.").Bounds.Right, 0.01);
        Assert.Equal(540 - 2, Line(four, "Short.").Bounds.Right, 0.01);
        const string simple = "| A | B |\n|---|---|\n| Cedar | x |\n| Maple | y |\n";
        static double Pitch(Theme? theme) => Line(TableTestSupport.Layout(simple, theme), "Maple").Bounds.Y - Line(TableTestSupport.Layout(simple, theme), "Cedar").Bounds.Y;
        Assert.Equal(Pitch(null) + 6, Pitch(Themed("padding: 6")), 0.01);
        Assert.Equal(Pitch(null) - 2, Pitch(Themed("padding: [2, 10]")), 0.01);
        Assert.Equal(Pitch(null) - 2, Pitch(Themed("padding: [1, 2, 3, 4]")), 0.01);

        // Assert: half of the content width, and the first body row shaded when the stripes start at the odd row
        Assert.Equal(234, top.Pages[0].Items.OfType<PlacedFill>().Max(fill => fill.Bounds.Width), 0.01);
        static bool Shaded(PageLayout layout, string text) => layout.Pages[0].Items.OfType<PlacedFill>().Any(fill => fill.Bounds.Width > 100 && fill.Bounds.Height > 8 && fill.Bounds.Y < Line(layout, text).Bounds.Y && Line(layout, text).Bounds.Y < fill.Bounds.Bottom && fill.Color != Rgb.FromHex("#E8ECF1"));
        Assert.True(Shaded(top, "Cedar") && !Shaded(top, "Maple"));
        Assert.True(Shaded(plain, "Maple") && !Shaded(plain, "Cedar"));
    }

    /// <summary>
    ///     The Markdown of the text fidelity scenarios: a numbered heading with a code span, a paragraph, a list with a long item,
    ///     a table, and a code block.
    /// </summary>
    private const string FidelityMarkdown =
        "# Alpha Grove `lane`\n\nOrchard rows run north and south with `pear` trees in the middle.\n\n"
        + "- First item with enough words to wrap over more than one line of the page so that the line pitch of the list shows up clearly.\n- Second item.\n\n"
        + "| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n\n```text\nlet Orchard = 1\n```\n";

    /// <summary>
    ///     Lays out the text fidelity Markdown with a theme as one part.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayFidelity(Theme theme) =>
        PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", FidelityMarkdown)]).Document)], theme);

    /// <summary>
    ///     Proves that letter spacing reaches the lines of every kind of text of a page: paragraphs, headings, the table that
    ///     follows the body, and the footer (in its own spacing), that each run is as wide as its text plus the spacing of
    ///     every character, that the code block carries no spacing, and that the text itself is unchanged.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_LetterSpacing_WidensLinesTablesAndFurniture()
    {
        // Arrange
        var spaced = TemplateTheme("""
            styles:
              body: {letter-spacing: 0.5}
              h1: {letter-spacing: 1pt}
              furn: {letter-spacing: 0.25}
            page-templates:
              default:
                footer: {all: {left: "Rev {page}", center: none, right: none}}
            """);
        var plain = TemplateTheme("page-templates:\n  default:\n    footer: {all: {left: \"Rev {page}\", center: none, right: none}}\n");

        // Act
        var wide = LayFidelity(spaced);
        var narrow = LayFidelity(plain);

        // Assert: every run is as wide as its face and its spacing say, and the spacing is that of its place
        Assert.DoesNotContain(wide.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var texts = wide.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).ToList();
        foreach (var run in texts.SelectMany(text => text.Runs))
        {
            Assert.Equal(run.Face.Measure(run.Text, run.Size) + (run.Text.Length * run.LetterSpacing), run.Width, 3);
        }

        Assert.All(texts.Where(text => text.Role == ItemRole.Footer).SelectMany(text => text.Runs), run => Assert.Equal(0.25, run.LetterSpacing));
        Assert.All(texts.Where(text => text.Node?.Kind == StructureKind.Heading).SelectMany(text => text.Runs), run => Assert.Equal(1, run.LetterSpacing));
        Assert.All(texts.Where(text => text.Node?.Kind == StructureKind.Paragraph).SelectMany(text => text.Runs), run => Assert.Equal(0.5, run.LetterSpacing));
        Assert.Contains(texts, text => text.Text == "Pippin" && Math.Abs(text.Runs[0].LetterSpacing - 0.5) < 0.0001);
        Assert.All(texts.Where(text => text.Node?.Kind == StructureKind.CodeBlock).SelectMany(text => text.Runs), run => Assert.Equal(0, run.LetterSpacing));

        // Assert: the text a reader gets is the same as without spacing
        static string TextOf(PageLayout layout) => string.Join(" ", layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => text.Text));
        Assert.Contains("let Orchard = 1", TextOf(wide), StringComparison.Ordinal);
        Assert.Contains("Pippin", TextOf(wide), StringComparison.Ordinal);
        Assert.Equal(TextOf(narrow).Replace("\n", " ", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(), TextOf(wide).Replace("\n", " ", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries).Order());
    }

    /// <summary>
    ///     Proves that a number gap hangs the headings of a document in their column and keeps the outline and the destinations
    ///     of the headings as they are, and that the contents start their titles at the gap of their level.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_NumberGap_HangsHeadingsAndContents()
    {
        // Arrange
        var gapped = TemplateTheme("heading-numbers: {enabled: true, gap: [30, 44]}\nnavigation: {toc: {number-gap: [34, 50]}}\n");
        var plain = TemplateTheme("heading-numbers: {enabled: true}\n");
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha Grove\n\nText.\n\n## Beta Row\n\nMore text.\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() => [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, markdown) { Start = PartStart.Next }];

        // Act
        var layout = PaginateParts(Parts(), gapped);
        var reference = PaginateParts(Parts(), plain);

        // Assert: the headings: number at the left edge, title at the gap of its depth
        var body = ContentOf(layout.Pages.Single(page => page.Identity!.PartId == "body"));
        Assert.Equal(["1", "Alpha Grove", "Text.", "1.1", "Beta Row", "More text."], body.Select(line => line.Text));
        Assert.Equal([72d, 72d + 30], [body[0].Runs[0].X, body[1].Runs[0].X]);
        Assert.Equal([72d, 72d + 44], [body[3].Runs[0].X, body[4].Runs[0].X]);
        Assert.Same(body[0].Node, body[1].Node);

        // Assert: the contents' titles are at the gap of the level, past the indent
        var entries = ContentOf(layout.Pages.Single(page => page.Identity!.PartId == "toc")).Skip(1).ToList();
        Assert.Equal(72 + 34, entries[0].Runs.Single(run => run.Text == "Alpha Grove").X, 3);
        Assert.Equal(72 + 14 + 50, entries[1].Runs.Single(run => run.Text == "Beta Row").X, 3);

        // Assert: outline and destinations are those of the headings without a gap
        Assert.Equal(reference.Outline.Select(entry => (entry.Title, entry.Depth)), layout.Outline.Select(entry => (entry.Title, entry.Depth)));
        Assert.Equal(reference.Outline.Select(entry => entry.Dest), layout.Outline.Select(entry => entry.Dest));
    }

    /// <summary>
    ///     Proves that the inline code size and color of a theme set the code spans of a heading and a paragraph apart from the
    ///     text around them, and that the line height of a list sets the pitch of the lines of its items and no other line.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_InlineCodeAndLists_SizeColorAndLinePitch()
    {
        // Arrange
        var themed = TemplateTheme("styles:\n  inline-code: {size: 8, color: \"#1F4D2B\"}\n  list: {line-height: 1.8}\n");
        var plain = TemplateTheme("name: Plain\n");

        // Act
        var layout = LayFidelity(themed);
        var reference = LayFidelity(plain);

        // Assert: the code spans are 8 points and green, the text around them is not
        var runs = ContentOf(layout.Pages[0]).SelectMany(text => text.Runs).ToList();
        var codeRuns = runs.Where(run => run.Text is "lane" or "pear").ToList();
        Assert.Equal(2, codeRuns.Count);
        Assert.All(codeRuns, run => Assert.Equal((8d, new Rgb(0x1F, 0x4D, 0x2B)), (run.Size, run.Color)));
        Assert.DoesNotContain(runs.Where(run => run.Text is not ("lane" or "pear")), run => Math.Abs(run.Size - 8) < 0.0001);

        // Assert: the lines of the long list item are 1.8 times the size apart, the lines of the paragraph before it are not
        static List<double> Pitch(PageLayout page, Func<PlacedText, bool> select) =>
            [.. ContentOf(page.Pages[0]).Where(select).Select(text => text.Bounds.Y).Zip(ContentOf(page.Pages[0]).Where(select).Select(text => text.Bounds.Y).Skip(1), (a, b) => b - a)];
        var items = Pitch(layout, text => text.Node?.Parent?.Kind == StructureKind.ListBody);
        Assert.NotEmpty(items);
        Assert.Equal(11 * 1.8, items[0], 3);
        var before = ContentOf(reference.Pages[0]).Where(text => text.Node?.Parent?.Kind == StructureKind.ListBody).ToList();
        Assert.Equal(11 * 1.45, before[1].Bounds.Y - before[0].Bounds.Y, 3);
    }

    /// <summary>
    ///     Proves that the content gap of a header rule moves the first line of the body away from the rule by the difference of
    ///     the gaps, that the rule stays, and that a footer body stops above the rule by the stated gap.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_ContentGap_MovesTheBodyAwayFromTheRule()
    {
        // Arrange
        static Theme Themed(string gap) => TemplateTheme(
            "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    header-distance: 60\n    footer-distance: 60\n"
            + $"    header:\n      rule: {{style: single, thickness: 1pt, color: \"#444444\"{gap}}}\n      all: {{left: Orchard}}\n"
            + $"    footer:\n      rule: {{style: single, thickness: 1pt, color: \"#444444\"{gap}}}\n      all: {{left: Rows}}\n");
        static PageLayout Lay(Theme theme) => PaginateParts([new PartInput("a", 0, null, false, Doc(Para(Words(900))))], theme);

        // Act
        var plain = Lay(Themed(string.Empty));
        var tight = Lay(Themed(", content-gap: 0"));
        var roomy = Lay(Themed(", content-gap: 15pt"));

        // Assert: the rule does not move; the body starts that much nearer to or further from it
        static double RuleBottom(PageLayout layout) => layout.Pages[0].Items.OfType<PlacedRule>().Min(rule => rule.Bounds.Bottom);
        static double FirstTop(PageLayout layout) => ContentOf(layout.Pages[0])[0].Bounds.Y;
        Assert.Equal(RuleBottom(plain), RuleBottom(roomy), 0.001);
        Assert.Equal(FirstTop(plain) - 3, FirstTop(tight), 0.001);
        Assert.Equal(FirstTop(plain) + 12, FirstTop(roomy), 0.001);
        Assert.Equal(3, FirstTop(plain) - RuleBottom(plain), 0.001);

        // Assert: the footer rule keeps its place and every body line stops above it by at least the gap
        Assert.All(roomy.Pages, page =>
        {
            var rule = page.Items.OfType<PlacedRule>().Max(item => item.Bounds.Y);
            Assert.All(ContentOf(page), line => Assert.True(line.Bounds.Bottom <= rule - 15 + 0.01));
        });
        Assert.True(roomy.Pages.Count >= plain.Pages.Count);
    }

    /// <summary>
    ///     Proves that a theme that states the values that the new keys have by default (no letter spacing, the scale and family
    ///     of inline code, the line height of the body for the lists, the three-point gap of the rule) lays out every item
    ///     exactly as a theme that states none of them, also when it defines character styles that the document never uses.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextFidelity_DefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        const string header = "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n    header-distance: 60\n    header:\n      rule: {style: single, thickness: 1pt, color: \"#444444\"GAP}\n      all: {left: Orchard}\n";
        var none = TemplateTheme("heading-numbers: {enabled: true}\n" + header.Replace("GAP", string.Empty, StringComparison.Ordinal));
        var restated = TemplateTheme(
            "heading-numbers: {enabled: true}\nstyles:\n  body: {letter-spacing: 0}\n  h1: {letter-spacing: 0}\n  table: {letter-spacing: 0}\n  inline-code: {scale: 0.9, font: Liberation Mono}\n  list: {line-height: 1.45}\n  spans: {unused: {bold: true, letter-spacing: 1pt}}\n"
            + header.Replace("GAP", ", content-gap: 3pt", StringComparison.Ordinal));
        var spaced = TemplateTheme("heading-numbers: {enabled: true}\nstyles:\n  body: {letter-spacing: 0.3}\n" + header.Replace("GAP", string.Empty, StringComparison.Ordinal));

        // Act
        var before = LayFidelity(none);
        var after = LayFidelity(restated);

        // Assert
        Assert.DoesNotContain(before.Diagnostics.Concat(after.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(DescribeItems(before), DescribeItems(after));
        Assert.NotEqual(DescribeItems(before), DescribeItems(LayFidelity(spaced)));
    }

    /// <summary>
    ///     Proves that character styles reach all text of a page together: a span in a paragraph, a heading (whose outline
    ///     entry is plain text), and a table cell, the cells of the header and footer, and a text layer, each as runs of their
    ///     own style inside one line, with the structure element of a paragraph shared by its runs, with no report, and with
    ///     a class that the theme does not define reported once.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CharacterStyles_MixInCellsLayersAndText()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              spans:
                label: {bold: true}
                ph: {color: "#1F5FBF", italic: true, background: "#EEF3FB"}
                caps: {text-transform: uppercase, letter-spacing: 0.1em}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {left: "[Doc: ]{.label}Orchard", right: "[Page ]{.label}[{page}]{.ph}"}}
                footer: {all: {center: "Rev [A]{.caps}", left: none, right: none}}
                layers:
                  - {kind: text, box: {left: 72, width: 200, top: 300}, text: "Layer [text]{.ph} here"}
            """);
        const string markdown = "# Notes [on]{.caps} spans\n\nFill [the field]{.ph} in **bold [nested]{.ph}** now.\n\n| Fruit | Weight |\n|---|---|\n| [Pippin]{.label} | 120 |\n\nThen [a ghost]{.ghost} and [another ghost]{.ghost}.\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;

        // Act
        var layout = PaginateParts([new PartInput("body", 0, null, false, document)], theme);
        var items = layout.Pages[0].Items;
        var content = items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Content).ToList();
        var header = items.OfType<PlacedText>().Where(item => item.Role == ItemRole.Header).OrderBy(item => item.Bounds.X).ToList();

        // Assert: the text line of the paragraph is one line of runs of three styles that share one structure element
        var paragraph = content.Single(item => item.Text.StartsWith("Fill", StringComparison.Ordinal));
        Assert.Equal("Fill the field in bold nested now.", paragraph.Text);
        Assert.Equal(["Fill ", "the field", " in ", "bold ", "nested", " now."], paragraph.Runs.Select(run => run.Text));
        Assert.Equal((true, (Rgb?)Rgb.FromHex("#EEF3FB")), (paragraph.Runs[1].Face.Italic, paragraph.Runs[1].Background));
        Assert.Equal((true, true), (paragraph.Runs[4].Face.Bold, paragraph.Runs[4].Face.Italic));
        Assert.Equal((true, false), (paragraph.Runs[3].Face.Bold, paragraph.Runs[3].Face.Italic));
        Assert.Equal(paragraph.Runs.Sum(run => run.Width), paragraph.Bounds.Width, 0.001);
        Assert.NotNull(paragraph.Node);

        // Assert: the heading shows capitals for its span and the outline entry is plain text
        var heading = content.Single(item => item.Text.StartsWith("Notes", StringComparison.Ordinal));
        Assert.Equal("Notes ON spans", heading.Text);
        Assert.Equal("Notes on spans", Assert.Single(layout.Outline).Title);

        // Assert: the table cell
        Assert.True(content.Single(item => item.Text == "Pippin").Runs[0].Face.Bold);

        // Assert: the header and footer cells
        Assert.Equal(["Doc: Orchard", "Page 1"], header.Select(item => item.Text));
        Assert.Equal([true, false], header[0].Runs.Select(run => run.Face.Bold));
        Assert.Equal(Rgb.FromHex("#1F5FBF"), header[1].Runs[1].Color);
        var footer = items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Footer);
        Assert.Equal("Rev A", footer.Text);
        Assert.Equal((0d, 0.1 * footer.Runs[1].Size), (footer.Runs[0].LetterSpacing, footer.Runs[1].LetterSpacing));

        // Assert: the layer
        var layer = items.OfType<PlacedTextBlock>().Single().Lines.Single();
        Assert.Equal("Layer text here", layer.Text);
        Assert.Equal(Rgb.FromHex("#1F5FBF"), layer.Runs[1].Color);

        // Assert: the class that is not defined is reported once and the text is plain
        var reports = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.SpanClassUnknown).ToList();
        Assert.Single(reports);
        Assert.Equal(DiagnosticSeverity.Warning, reports[0].Severity);
        Assert.Contains("ghost", reports[0].Message, StringComparison.Ordinal);
        Assert.Equal(["t.md"], reports.Select(d => d.Source));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info && d.Code != DiagnosticCodes.SpanClassUnknown);
    }

    /// <summary>
    ///     Proves that a signatories part in the stacked layout puts every signer's block of rows on one page, in reading order
    ///     with the text as content and the lines (underscores and anchors) as decoration, rolls over to further pages without a
    ///     repeated header, and lays the part out as before when the theme says it is a table.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_ManySigners_KeepEachBlockOnOnePage()
    {
        // Arrange
        var people = Enumerable.Range(1, 16).Select(n => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Person {n}")), new KeyValuePair<string, MetaValue>("role", new MetaScalar($"Role {n}"))]));
        var metadata = new MetaMap([new KeyValuePair<string, MetaValue>("approver", new MetaList(people))]);
        var theme = TableTestSupport.BindTheme("signatories:\n  layout: stacked\n  signer-gap: 20\n  line: {style: underscore}\n  rows: [\"{signature-line:40ch}\", \"{name}\", \"{role}\"]\n", out var diagnostics);
        Assert.Empty(diagnostics);
        PartInput[] parts = [new PartInput("sign", 0, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories }];

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, metadata, false, null);

        // Assert: the part needs more than one page, and every name stands with its role on the same page
        Assert.True(layout.Pages.Count > 1);
        var content = layout.Pages.Select(page => page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Content).Select(text => text.Text).ToList()).ToList();
        Assert.Equal(Enumerable.Range(1, 16).SelectMany(n => new[] { $"Person {n}", $"Role {n}" }), content.SelectMany(page => page.Where(text => text.StartsWith("Person", StringComparison.Ordinal) || text.StartsWith("Role", StringComparison.Ordinal))));
        Assert.All(content, page => Assert.Equal(page.Count(text => text.StartsWith("Person", StringComparison.Ordinal)), page.Count(text => text.StartsWith("Role", StringComparison.Ordinal))));

        // Assert: the underscores and the anchors are not content, so a reader of the structure never hears them
        var decoration = layout.Pages.SelectMany(page => page.Items).OfType<PlacedText>().Where(text => text.Role != ItemRole.Content && text.Text.Contains('_', StringComparison.Ordinal)).ToList();
        Assert.Equal(16, decoration.Count);
        Assert.All(decoration, text => Assert.Equal(new string('_', 40), text.Text));
        Assert.DoesNotContain(layout.Pages.SelectMany(page => page.Items).OfType<PlacedText>().Where(text => text.Role == ItemRole.Content), text => text.Text.Contains('_', StringComparison.Ordinal) || text.Text.Contains('\\', StringComparison.Ordinal));

        // Assert: the heading of the part stays with the first block, and no table is part of the layout
        Assert.Equal("Signatures", content[0][0]);
        Assert.DoesNotContain(layout.Pages.SelectMany(page => page.Items).OfType<PlacedText>(), text => text.Text is "Name" or "Signature");
        Assert.Empty(layout.Pages.SelectMany(page => page.Items).OfType<PlacedCellAnchor>());
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the placement of the empty text of a group reaches the page: left as before without a setting, and
    ///     right, centered, narrowed by the inset, or between two columns when the theme says so.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoryEmptyText_Area_PlacesTheTextOnThePage()
    {
        // Arrange
        const string group = "signatories:\n  groups: [{id: g, key: nobody, heading: Reviewers, show-empty: true, empty: Nobody}]\n";
        PartInput[] parts = [new PartInput("sign", 0, null, false, Doc()) { Kind = PartKind.Signatories }];
        PlacedText Empty(string placement) =>
            Paginator.Paginate(parts, TableTestSupport.BindTheme(group + placement, out _), FontLibrary.Default, MetaMap.Empty, false, null)
                .Pages[0].Items.OfType<PlacedText>().Single(text => text.Text == "Nobody");

        // Act
        var plain = Empty(string.Empty);
        var restated = Empty("  empty-text: {inset: 0}\n");
        var right = Empty("  empty-text: {align: right, inset: {right: 12}}\n");
        var center = Empty("  empty-text: {align: center}\n");
        var narrowed = Empty("  empty-text: {inset: {left: 30}}\n");
        var columns = Empty("  empty-text: {columns: [company, date]}\n");

        // Assert: the content area is 72 to 540
        Assert.Equal(72, plain.Bounds.X, 0.01);
        Assert.Equal(plain.Bounds, restated.Bounds);
        Assert.Equal(540 - 12, right.Bounds.Right, 0.01);
        Assert.Equal(306, center.Bounds.X + (center.Bounds.Width / 2), 0.01);
        Assert.Equal(72 + 30, narrowed.Bounds.X, 0.01);
        Assert.True(columns.Bounds.X > 72 + 150, $"{columns.Bounds.X}");
    }
}
