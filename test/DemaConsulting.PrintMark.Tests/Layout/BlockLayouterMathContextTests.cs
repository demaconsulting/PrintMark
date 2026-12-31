using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Navigation;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the places where <see cref="BlockLayouter"/> draws TeX math besides the text of a paragraph: a heading, the
///     cells of a table (pipe, grid, and multi-line), the captions of a table and a figure, list items, admonitions, block
///     quotes, definition terms and definitions, link text, emphasis, and the entries of the table of contents and the lists.
///     Each place draws the equation as a picture on the baseline at the size of its own text, with a formula element in the
///     element of the place, and nothing is reported; an equation with a problem is its source and PM0045 in every place; the
///     plain texts (the heading mark, the destination, the title of a label) keep the TeX source without a report.
/// </summary>
public class BlockLayouterMathContextTests
{
    private const string Tall = "\\frac{\\frac{a}{b}}{\\frac{c}{d}}";

    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static (List<FlowRow> Rows, BlockLayouter Layouter) Run(string markdown)
    {
        var layouter = new BlockLayouter(Default, FontLibrary.Default);
        return ([.. layouter.Layout(MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document)], layouter);
    }

    private static RenderedMath Rendered(string tex, double size, Rgb color, bool display = false) =>
        new MathRenderer(FontLibrary.Default).Render(tex, display, size, color);

    private static List<RowImage> Images(IEnumerable<FlowRow> rows) => [.. rows.SelectMany(row => row.Items).OfType<RowImage>()];

    private static string TextOf(IEnumerable<FlowRow> rows) => string.Concat(rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text));

    private static StructureKind ParentKind(RowImage image) => image.Node!.Parent!.Kind;

    private static double Baseline(TextStyle text) =>
        FontLibrary.Default.Resolve(text.Family, text.Bold, text.Italic).BaselineOffset(text.Size, text.LineHeight * text.Size);

    /// <summary>
    ///     Proves that math in a heading is drawn at the size of the heading (bigger than the same math in the body), on the baseline
    ///     of the heading text, as a formula element inside the heading element with the TeX as its alternative text, and that
    ///     nothing is reported and no dollar sign is written.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingMath_IsDrawnAtHeadingSizeOnTheBaseline()
    {
        // Act
        var (rows, layouter) = Run("# Head $x$ end\n");

        // Assert
        var row = Assert.Single(rows);
        var image = Assert.Single(Images(rows));
        var heading = Default.GetHeading(1).Text;
        var expected = Rendered("x", heading.Size, heading.Color);
        var body = Rendered("x", Default.Body.Text.Size, Default.Body.Text.Color);
        Assert.Equal(StructureKind.Formula, image.Node!.Kind);
        Assert.Equal(StructureKind.Heading, ParentKind(image));
        Assert.Equal("x", image.Node.Alt);
        Assert.Equal(expected.Width, image.Width, 6);
        Assert.Equal(expected.Height, image.Height, 6);
        Assert.True(image.Width > body.Width);
        var text = row.Items.OfType<RowText>().First();
        Assert.Equal(text.Top + text.Baseline, image.Top + expected.Ascent, 6);
        Assert.Equal("Head  end", TextOf(rows));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a heading with math that wraps over lines keeps with the next block on every row (as a heading without
    ///     math does), that a tall equation grows its row for the part above and below the text, and that the equation stays in
    ///     its row.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingWithTallMath_WrapsKeepsWithNextAndGrowsItsRow()
    {
        // Act
        var (rows, layouter) = Run("# " + LayoutTestSupport.Words(14) + " $" + Tall + "$ " + LayoutTestSupport.Words(6) + "\n\nBody\n");

        // Assert
        var heading = rows.Where(row => row.Items.OfType<RowText>().Any(text => text.Node.Kind == StructureKind.Heading)).ToList();
        Assert.True(heading.Count > 1);
        Assert.All(heading, row => Assert.True(row.KeepWithNext));
        var style = Default.GetHeading(1).Text;
        var lineHeight = style.LineHeight * style.Size;
        var tall = Assert.Single(heading, row => row.Items.OfType<RowImage>().Any());
        var image = tall.Items.OfType<RowImage>().Single();
        Assert.True(tall.Height > lineHeight);
        Assert.InRange(image.Top, -0.000001, tall.Height - image.Height + 0.000001);
        Assert.All(heading.Where(row => !ReferenceEquals(row, tall)), row => Assert.Equal(lineHeight, row.Height, 6));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the number column of a numbered heading follows the text of a heading with a tall equation: the number is
    ///     on the baseline of the text that the equation moved down.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NumberedHeadingWithTallMath_KeepsTheNumberOnTheBaseline()
    {
        // Arrange: the number stands in a column of its own, in front of a title with an equation that is taller than the line
        const string deep = "\\frac{\\frac{\\frac{a}{b}}{c}}{\\frac{\\frac{d}{e}}{f}}";
        var theme = TableTestSupport.BindTheme("heading-numbers: {enabled: true, gap: [36, 52]}\n", out _);
        var style = theme.GetHeading(1).Text;
        Assert.True(Rendered(deep, style.Size, style.Color).Ascent > Baseline(style), "The equation must be taller than the line for this test.");
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = layouter.Layout(MarkdownParser.Parse([new MarkdownSource("t.md", "# Head $" + deep + "$\n")], cancellationToken: TestContext.Current.CancellationToken).Document);

        // Assert
        var row = Assert.Single(rows);
        var texts = row.Items.OfType<RowText>().ToList();
        Assert.Equal(2, texts.Count);
        Assert.Equal(texts[0].Top + texts[0].Baseline, texts[1].Top + texts[1].Baseline, 6);
        Assert.True(texts[0].Top > 0);
    }

    /// <summary>
    ///     Proves that a display equation written where it cannot be a block of its own (a heading, a table cell) is set as inline
    ///     math, in inline style, on the baseline.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <param name="place">0 for a heading, 1 for a table cell.</param>
    [Theory]
    [InlineData("# Head $$\\frac{a}{b}$$ tail\n", 0)]
    [InlineData("| a |\n|---|\n| $$\\frac{a}{b}$$ |\n", 1)]
    public void BlockLayouter_Layout_DisplayMathInAHeadingOrCell_IsSetAsInlineMath(string markdown, int place)
    {
        // Arrange
        var text = place == 0 ? Default.GetHeading(1).Text : Default.EffectiveTable.Text;

        // Act
        var (rows, layouter) = Run(markdown);

        // Assert
        var image = Assert.Single(Images(rows));
        var inline = Rendered("\\frac{a}{b}", text.Size, text.Color);
        var display = Rendered("\\frac{a}{b}", text.Size, text.Color, display: true);
        Assert.Equal(inline.Width, image.Width, 6);
        Assert.Equal(inline.Height, image.Height, 6);
        Assert.NotEqual(display.Height, inline.Height);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math in the header cells and the body cells of a pipe table is drawn at the size of the table text, as a
    ///     formula inside the cell element (<c>TH</c> and <c>TD</c>), on the baseline of the text of the row, and that nothing is
    ///     reported and no dollar sign is written.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_PipeTableMath_IsDrawnInHeaderAndBodyCells()
    {
        // Act
        var (rows, layouter) = Run("| Name | Value $v$ |\n|------|-----------|\n| a $a$ | b |\n| c | $d_1$ |\n");

        // Assert
        var images = Images(rows);
        Assert.Equal(3, images.Count);
        Assert.Equal([StructureKind.TableHeaderCell, StructureKind.TableCell, StructureKind.TableCell], images.Select(ParentKind));
        Assert.Equal(["v", "a", "d_1"], images.Select(image => image.Node!.Alt));
        Assert.DoesNotContain("$", TextOf(rows), StringComparison.Ordinal);
        var size = Default.EffectiveTable.Text.Size;
        Assert.Equal(Rendered("a", size, Default.EffectiveTable.Text.Color).Width, images[1].Width, 6);
        foreach (var row in rows)
        {
            var baselines = row.Items.OfType<RowText>().Select(text => Math.Round(text.Top + text.Baseline, 6)).Distinct().ToList();
            Assert.True(baselines.Count <= 1);
            Assert.All(row.Items.OfType<RowImage>(), image => Assert.Equal(baselines[0], Math.Round(image.Top + Rendered(image.Node!.Alt!, size, Default.EffectiveTable.Text.Color).Ascent, 6)));
        }

        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a tall equation in one cell of a table row makes the row grow for the part above and below the text, that
    ///     the text of the other cells of the row stays on the same baseline, that the equation stays inside its row, and that the
    ///     other rows keep the height of a line of the table.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TallMathInATableCell_GrowsTheRowWithoutOverlap()
    {
        // Arrange
        var style = Default.EffectiveTable;
        var lineHeight = style.Text.LineHeight * style.Text.Size;
        var math = Rendered(Tall, style.Text.Size, style.Text.Color);
        var baseline = Baseline(style.Text);
        var growUp = Math.Max(0, math.Ascent - baseline);
        var growDown = Math.Max(0, math.Descent - (lineHeight - baseline));
        Assert.True(growUp > 0 && growDown > 0, "The equation must be taller than the line for this test.");

        // Act
        var (rows, layouter) = Run("| a | b |\n|---|---|\n| plain | before $" + Tall + "$ after |\n| next | row |\n");

        // Assert
        var tall = Assert.Single(rows, row => row.Items.OfType<RowImage>().Any());
        var image = tall.Items.OfType<RowImage>().Single();
        var texts = tall.Items.OfType<RowText>().ToList();
        Assert.Equal(["plain", "before ", " after"], texts.Select(text => text.Line.Text));
        Assert.Single(texts.Select(text => Math.Round(text.Top + text.Baseline, 6)).Distinct());
        Assert.Equal(texts[0].Top + texts[0].Baseline, image.Top + math.Ascent, 6);
        Assert.True(texts[0].Top >= growUp - 0.000001);
        Assert.InRange(image.Top, -0.000001, tall.Height - image.Height + 0.000001);
        Assert.True(tall.Height >= lineHeight + growUp + growDown - 0.000001);
        var others = rows.Where(row => !ReferenceEquals(row, tall)).ToList();
        Assert.All(others, row => Assert.True(row.Height < tall.Height));
        Assert.Equal(others.Select(row => row.Height).Min(), others.Select(row => row.Height).Max(), 6);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the width of an equation counts for the column of its cell: a column that holds only a wide equation is
    ///     given the room for it (the equation is not scaled down while the table has room), and an equation that cannot fit even
    ///     the whole table is scaled to its cell.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathInATableCell_CountsForTheColumnWidth()
    {
        // Arrange
        var wide = string.Join(" + ", Enumerable.Range(1, 12).Select(i => $"x_{{{i}}}"));
        var size = Default.EffectiveTable.Text.Size;
        var natural = Rendered(wide, size, Default.EffectiveTable.Text.Color);
        Assert.True(natural.Width < Default.Page.ContentWidth / 2);

        // Act
        var (rows, _) = Run($"| first | second |\n|-------|--------|\n| some words that could wrap | ${wide}$ |\n");
        var huge = string.Join(" + ", Enumerable.Range(1, 36).Select(i => $"x_{{{i}}}"));
        var hugeWidth = Rendered(huge, size, Default.EffectiveTable.Text.Color).Width;
        Assert.InRange(hugeWidth, Default.Page.ContentWidth * 1.05, Default.Page.ContentWidth * 1.9);
        var (hugeRows, hugeLayouter) = Run($"| a | b |\n|---|---|\n| w | ${huge}$ |\n");

        // Assert
        var image = Assert.Single(Images(rows));
        Assert.Equal(natural.Width, image.Width, 6);
        var hugeImage = Assert.Single(Images(hugeRows));
        Assert.True(hugeImage.Width <= Default.Page.ContentWidth + 0.001);
        Assert.True(hugeImage.X >= 0);
        Assert.Empty(hugeLayouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math is drawn in the cells of a grid table and a multi-line table too, as a formula of the cell.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_GridAndMultilineTableMath_IsDrawnInTheCells()
    {
        // Arrange
        const string grid = "+------+------+\n| Name | Val  |\n+======+======+\n| $a$  | b    |\n+------+------+\n| c    | $d$  |\n+------+------+\n";
        const string multiline = "-------------------\nName     Value\n-------- ----------\n$e$      plain\n\nf        $g$\n-------------------\n";

        // Act
        var (gridRows, gridLayouter) = Run(grid);
        var (multiRows, multiLayouter) = Run(multiline);

        // Assert
        Assert.Equal(["a", "d"], Images(gridRows).Select(image => image.Node!.Alt));
        Assert.All(Images(gridRows), image => Assert.Equal(StructureKind.TableCell, ParentKind(image)));
        Assert.Equal(["e", "g"], Images(multiRows).Select(image => image.Node!.Alt));
        Assert.All(Images(multiRows), image => Assert.Equal(StructureKind.TableCell, ParentKind(image)));
        Assert.DoesNotContain("$", TextOf(gridRows) + TextOf(multiRows), StringComparison.Ordinal);
        Assert.Empty(gridLayouter.Diagnostics);
        Assert.Empty(multiLayouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a row with an equation in a middle aligned table is shifted by whole lines, so that its lines stay inside
    ///     the slices of the row and nothing is drawn over the line above or below.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathInAMiddleAlignedTable_StaysInsideItsSlices()
    {
        // Arrange
        var theme = Default with { Table = Default.EffectiveTable with { CellValign = ContentValign.Middle } };
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var markdown = "| a | b |\n|---|---|\n| " + LayoutTestSupport.Words(30) + " | $" + Tall + "$ |\n";

        // Act
        var rows = layouter.Layout(MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document);

        // Assert
        Assert.NotEmpty(Images(rows));
        foreach (var row in rows)
        {
            Assert.All(row.Items.OfType<RowImage>(), image => Assert.InRange(image.Top, -0.000001, row.Height - image.Height + 0.000001));
            Assert.All(row.Items.OfType<RowText>(), text => Assert.InRange(text.Top + text.Height, 0, row.Height + 0.000001));
        }

        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math in the caption of a table is a formula inside the caption element, at the size of the caption, that the
    ///     caption text keeps its label, and that the plain title of the label (a cross-reference without a number) is the TeX source.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableCaptionMath_IsDrawnAndItsLabelTitleIsPlain()
    {
        // Act
        var (rows, layouter) = Run("| a |\n|---|\n| b |\n\nTable: A caption with $\\alpha$ math {#tbl:cap}\n");

        // Assert
        var image = Assert.Single(Images(rows));
        var caption = Default.EffectiveCaption.Block.Text;
        Assert.Equal(StructureKind.Formula, image.Node!.Kind);
        Assert.Equal(StructureKind.Caption, ParentKind(image));
        Assert.Equal(Rendered("\\alpha", caption.Size, caption.Color).Width, image.Width, 6);
        Assert.Contains("Table 1:", TextOf(rows), StringComparison.Ordinal);
        Assert.DoesNotContain("$", TextOf(rows), StringComparison.Ordinal);
        Assert.True(layouter.Labels.TryResolve(LabelKind.Table, "cap", out var entry));
        Assert.Equal("A caption with $\\alpha$ math", entry.Title);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math in list items (ordered, unordered, task, nested), a block quote, an admonition, and emphasis, strong
    ///     and struck text is drawn as a formula inside the paragraph of the item.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_ListQuoteAdmonitionAndSpans_DrawTheirMath()
    {
        // Act
        var (rows, layouter) = Run(
            "1. one $a$\n2. two $b$\n\n- [ ] task $c$\n- outer $d$\n  - nested $e$\n\n> quote $f$\n\n::: warning\nBox $g$\n:::\n\nSome *em $h$*, **strong $i$** and ~~struck $j$~~.\n");

        // Assert
        var images = Images(rows);
        Assert.Equal(["a", "b", "c", "d", "e", "f", "g", "h", "i", "j"], images.Select(image => image.Node!.Alt));
        Assert.All(images, image => Assert.Equal(StructureKind.Paragraph, ParentKind(image)));
        Assert.DoesNotContain("$", TextOf(rows), StringComparison.Ordinal);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a footnote reference in a paragraph does not take the equations after it away from the paragraph: the
    ///     paragraph of the note is laid out in the middle of the paragraph that holds the reference.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathAfterAFootnoteReference_IsStillDrawn()
    {
        // Act
        var (rows, layouter) = Run("Before $a$ note.[^1] After $b$ here.\n\n[^1]: The note has $n$.\n");

        // Assert
        Assert.Equal(["a", "b"], Images(rows).Select(image => image.Node!.Alt));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math in a definition term is a formula inside the label element of the term, and in a definition inside
    ///     its paragraph, at the size of the term style.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_DefinitionListMath_IsDrawnInTermAndDefinition()
    {
        // Act
        var (rows, layouter) = Run("Term $t$\n:   Definition $d$\n");

        // Assert
        var images = Images(rows);
        Assert.Equal(["t", "d"], images.Select(image => image.Node!.Alt));
        Assert.Equal([StructureKind.Label, StructureKind.Paragraph], images.Select(ParentKind));
        var term = Default.GetDefinitionTerm();
        Assert.Equal(Rendered("t", term.Size, term.Color).Width, images[0].Width, 6);
        Assert.DoesNotContain("$", TextOf(rows), StringComparison.Ordinal);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math in link text is drawn inside the link: the formula element is a child of the link element, the
    ///     picture knows its link (so that the clickable area covers it), and the text around it has the same link.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LinkMath_IsInsideTheLinkElement()
    {
        // Act
        var (rows, layouter) = Run("See [the $z$ page](https://example.com) now.\n\n# [Head $h$](https://example.org)\n");

        // Assert
        var images = Images(rows);
        Assert.Equal(2, images.Count);
        foreach (var image in images)
        {
            Assert.Equal(StructureKind.Link, ParentKind(image));
            Assert.Same(image.Node!.Parent, image.Link);
        }

        var segments = rows.SelectMany(row => row.Items).OfType<RowText>().SelectMany(text => text.Line.Segments).ToList();
        Assert.Same(images[0].Link, segments.First(segment => segment.Text == "the ").Style.Link);
        Assert.Same(images[0].Link, segments.First(segment => segment.Text == " page").Style.Link);
        Assert.Null(segments.First(segment => segment.Text == "See ").Style.Link);
        Assert.Equal("https://example.com/", images[0].Link!.Uri);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that an equation with a problem is written as its source with the dollar signs and reported as PM0045 in every
    ///     place: a heading, a pipe table cell, a caption, a term, a definition, and link text; nothing is drawn.
    /// </summary>
    /// <param name="markdown">The Markdown with one equation that has a problem.</param>
    [Theory]
    [InlineData("# Head $x \\foo y$ end\n")]
    [InlineData("| a |\n|---|\n| $x \\foo y$ |\n")]
    [InlineData("| a |\n|---|\n| b |\n\nTable: Caption $x \\foo y$\n")]
    [InlineData("Term $x \\foo y$\n:   Definition\n")]
    [InlineData("Term\n:   Definition $x \\foo y$\n")]
    [InlineData("[Link $x \\foo y$](https://example.com)\n")]
    public void BlockLayouter_Layout_MathProblemInAnyPlace_IsItsSourceAndPM0045(string markdown)
    {
        // Act
        var (rows, layouter) = Run(markdown);

        // Assert
        Assert.Empty(Images(rows));
        Assert.Contains("$x \\foo y$", TextOf(rows), StringComparison.Ordinal);
        var problem = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains("\\foo", problem.Message, StringComparison.Ordinal);
        Assert.Equal("t.md", problem.Source);
    }

    /// <summary>
    ///     Proves that the plain texts of a heading with math keep the TeX source as typed and report nothing: the mark that the
    ///     page furniture reads, the destination mark of the heading, and the title of the label of the heading, and that a
    ///     heading without math has no content for the table of contents.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingMathPlainTexts_AreTheTexSourceWithoutADiagnostic()
    {
        // Act
        var (rows, layouter) = Run("# Head $x^2$ end {#sec:head}\n\n# Plain\n");

        // Assert
        var first = rows[0];
        Assert.Equal("Head $x^2$ end", first.Mark!.Text);
        Assert.Equal("Head $x^2$ end", first.Nav!.Text);
        Assert.NotNull(first.Nav.Content);
        Assert.Null(rows[^1].Nav!.Content);
        Assert.True(layouter.Labels.TryResolve(LabelKind.Section, "head", out var entry));
        Assert.Equal("Head $x^2$ end", entry.Title);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the table of contents lays its entries out as lines of text and so draws the math of a heading (a formula
    ///     element inside the link of the entry, on the baseline of the entry, at the size of the entry style), that the outline
    ///     (the bookmarks) is the plain text with the TeX source, that the entry of a heading without math is unchanged, and that
    ///     nothing is reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_Paginate_TocEntryMath_IsDrawnAndTheOutlineIsPlain()
    {
        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body("# Plain\n\n# Energy $E=mc^2$ law\n\n## Tall $" + Tall + "$ here\n\ntext\n")]);

        // Assert
        var tocPage = layout.Pages.First(page => page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal));
        var images = tocPage.Items.OfType<PlacedImage>().ToList();
        Assert.Equal(["E=mc^2", Tall], images.Select(image => image.Node!.Alt));
        Assert.All(images, image =>
        {
            Assert.Equal(StructureKind.Link, image.Node!.Parent!.Kind);
            Assert.Equal(StructureKind.TocItem, image.Node.Parent.Parent!.Kind);
            Assert.Same(image.Node.Parent, image.Link);
        });
        Assert.DoesNotContain(TocTestSupport.TocLines(layout), entry => entry.Line.Runs.Any(run => run.Text.Contains('$', StringComparison.Ordinal)));
        Assert.Equal(["Plain", "Energy $E=mc^2$ law", "Tall $" + Tall + "$ here"], layout.Outline.Select(entry => entry.Title));
        Assert.Empty(layout.Diagnostics);
    }

    /// <summary>
    ///     Proves that the lists of tables and figures draw the math of the captions, and that a caption with an equation that
    ///     has a problem is its source in the list, reported once where the caption is.
    /// </summary>
    [Fact]
    public void BlockLayouter_Paginate_ListOfTablesMath_IsDrawnAndAProblemIsReportedOnce()
    {
        // Act
        var good = TocTestSupport.Lay([TocTestSupport.Generated(PartKind.ListOfTables), TocTestSupport.Body("| a |\n|---|\n| b |\n\nTable: Caption $\\alpha$ here\n")]);
        var bad = TocTestSupport.Lay([TocTestSupport.Generated(PartKind.ListOfTables), TocTestSupport.Body("| a |\n|---|\n| b |\n\nTable: Caption $x \\foo y$ here\n")]);

        // Assert
        var listPage = good.Pages.First(page => page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal));
        Assert.Equal(["\\alpha"], listPage.Items.OfType<PlacedImage>().Select(image => image.Node!.Alt));
        Assert.Empty(good.Diagnostics);
        var badList = bad.Pages.First(page => page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal));
        Assert.Empty(badList.Items.OfType<PlacedImage>());
        Assert.Contains(TocTestSupport.TocLines(bad), entry => string.Concat(entry.Line.Runs.Select(run => run.Text)).Contains("$x \\foo y$", StringComparison.Ordinal));
        Assert.Single(bad.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem);
    }

    /// <summary>
    ///     Proves that a table that repeats its header on the next page draws the equations of the header as decoration (no
    ///     structure element, no link) in the copy.
    /// </summary>
    [Fact]
    public void BlockLayouter_Paginate_RepeatedTableHeaderMath_IsDecorationInTheCopy()
    {
        // Arrange
        var rows = string.Concat(Enumerable.Range(1, 120).Select(i => $"| row {i} | cell |\n"));

        // Act
        var layout = LayoutTestSupport.Paginate(MarkdownParser.Parse([new MarkdownSource("t.md", "| Head $h$ | b |\n|---|---|\n" + rows)], cancellationToken: TestContext.Current.CancellationToken).Document);

        // Assert
        Assert.True(layout.Pages.Count > 1);
        var perPage = layout.Pages.Select(page => page.Items.OfType<PlacedImage>().ToList()).ToList();
        Assert.All(perPage, images => Assert.Single(images));
        Assert.NotNull(perPage[0][0].Node);
        Assert.All(perPage.Skip(1), images => Assert.Null(images[0].Node));
        Assert.Empty(layout.Diagnostics);
    }

    /// <summary>
    ///     Proves that the cells of a table row are placed cell by cell, with the equations of a cell in the order of its text
    ///     (text, equation, text of the first cell, then the second), so that the structure reads each cell as one element.
    /// </summary>
    [Fact]
    public void BlockLayouter_Paginate_MathInATableRow_IsPlacedCellByCellInReadingOrder()
    {
        // Act
        var layout = LayoutTestSupport.Paginate(MarkdownParser.Parse([new MarkdownSource("t.md", "| a | b |\n|---|---|\n| one $x$ two | three $y$ four |\n")], cancellationToken: TestContext.Current.CancellationToken).Document);

        // Assert
        var cells = layout.Pages[0].Items
            .Select(item => item switch
            {
                PlacedText { Role: ItemRole.Content } text => text.Node,
                PlacedImage { Node: not null } image => image.Node,
                _ => null
            })
            .OfType<StructureNode>()
            .Select(node => node.PathFromRoot().First(candidate => candidate.Kind is StructureKind.TableCell or StructureKind.TableHeaderCell))
            .ToList();
        var order = cells.Where((cell, index) => index == 0 || !ReferenceEquals(cell, cells[index - 1])).ToList();
        Assert.Equal(4, order.Count);
        Assert.Equal(4, order.Distinct().Count());
        Assert.Equal(["x", "y"], layout.Pages[0].Items.OfType<PlacedImage>().Select(image => image.Node!.Alt));
    }

    /// <summary>
    ///     Proves that the same document laid out twice gives the same rows, so that the math of every place is deterministic, and
    ///     that lines without math next to a line with math are the height of a line.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathInEveryPlace_IsDeterministic()
    {
        // Arrange
        const string markdown = "# Head $\\frac{a}{b}$\n\n| a | $x$ |\n|---|---|\n| $\\sum_i i$ | b |\n\nTerm $t$\n:   Def\n\n[Link $l$](https://example.com)\n";

        // Act
        var (first, _) = Run(markdown);
        var (second, _) = Run(markdown);

        // Assert
        Assert.Equal(first.Count, second.Count);
        for (var i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Height, second[i].Height);
            Assert.Equal(
                first[i].Items.OfType<RowImage>().Select(image => (image.X, image.Top, image.Width, image.Height)),
                second[i].Items.OfType<RowImage>().Select(image => (image.X, image.Top, image.Width, image.Height)));
        }
    }
}
