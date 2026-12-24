using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the TeX math that <see cref="BlockLayouter"/> lays out: an inline equation standing on the baseline of
///     its line (a tall equation grows the row upward and downward without overlapping a row), a display equation centered on
///     a row of its own, the equation number against the right edge, the counter and the registered label, references that
///     look ahead, the structure elements, and the equation that is written as its TeX source and reported.
/// </summary>
public class BlockLayouterMathTests
{
    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static readonly double LineHeight = Default.Body.Text.LineHeight * Default.Body.Text.Size;

    private static readonly double TextSize = Default.Body.Text.Size;

    private static readonly double Baseline = FontLibrary.Default.Resolve(Default.Body.Text.Family, false, false).BaselineOffset(TextSize, LineHeight);

    private static (List<FlowRow> Rows, BlockLayouter Layouter) Run(string markdown)
    {
        var layouter = new BlockLayouter(Default, FontLibrary.Default);
        return ([.. layouter.Layout(MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document)], layouter);
    }

    private static RenderedMath Rendered(string tex, bool display) =>
        new MathRenderer(FontLibrary.Default).Render(tex, display, TextSize, Default.Body.Text.Color);

    private static string TextOf(FlowRow row) => string.Concat(row.Items.OfType<RowText>().Select(text => text.Line.Text));

    private static double WidthOf(RowText text) => text.Line.Segments.Sum(segment => segment.Width);

    /// <summary>
    ///     Proves that an inline equation stands on the baseline of the text: the part of the equation above its baseline ends
    ///     where the text baseline is, the equation has the size that the renderer gives it, it comes between the text before
    ///     and after it in the row, and a line that is small leaves the row as high as a line of text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineMath_StandsOnTheBaselineOfTheText()
    {
        // Act
        var (rows, layouter) = Run("Let $x$ be any value.\n");

        // Assert
        var row = Assert.Single(rows);
        var image = Assert.Single(row.Items.OfType<RowImage>());
        var texts = row.Items.OfType<RowText>().ToList();
        var math = Rendered("x", false);
        Assert.True(image.Inline);
        Assert.NotNull(image.Drawing);
        Assert.Null(image.Image);
        Assert.Equal(["Let ", " be any value."], texts.Select(text => text.Line.Text));
        Assert.Equal(texts[0].Top + texts[0].Baseline, image.Top + math.Ascent, 6);
        Assert.Equal(math.Width, image.Width, 6);
        Assert.Equal(math.Height, image.Height, 6);
        Assert.Equal(texts[0].X + WidthOf(texts[0]), image.X, 6);
        Assert.Equal(image.X + image.Width, texts[1].X, 6);
        Assert.Equal(LineHeight, row.Height, 6);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a line without math is exactly what it was: the same rows, the same heights, and no picture, and that a
    ///     paragraph of many lines with one small equation has the height of its lines everywhere else.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LinesWithoutMath_AreUnchanged()
    {
        // Arrange
        var text = LayoutTestSupport.Words(120);

        // Act
        var (plain, _) = Run(text + "\n");
        var (withMath, layouter) = Run(text + " and $x$ end.\n");

        // Assert
        Assert.All(plain, row => Assert.Equal(LineHeight, row.Height, 6));
        Assert.DoesNotContain(plain, row => row.Items.OfType<RowImage>().Any());
        Assert.True(withMath.Count >= plain.Count);
        Assert.All(withMath, row => Assert.Equal(LineHeight, row.Height, 6));
        Assert.Single(withMath.SelectMany(row => row.Items).OfType<RowImage>());
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a tall equation (a fraction of fractions) makes its row grow above the text, with the text moved down by
    ///     the growth, and below the text, so that the whole equation is inside its row and no row is drawn over another, and
    ///     that the baselines still agree.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TallInlineMath_GrowsTheRowUpAndDownWithoutOverlap()
    {
        // Arrange
        const string tex = "\\frac{\\frac{a}{b}}{\\frac{c}{d}}";
        var math = Rendered(tex, false);
        var growUp = Math.Max(0, math.Ascent - Baseline);
        var growDown = Math.Max(0, math.Descent - (LineHeight - Baseline));
        Assert.True(growUp > 0 && growDown > 0, "The equation must be taller than the line for this test.");

        // Act
        var (rows, layouter) = Run("Above\n\nA $" + tex + "$ B and more text on the line.\n\nBelow\n");

        // Assert
        var row = rows.First(candidate => candidate.Items.OfType<RowImage>().Any());
        var image = Assert.Single(row.Items.OfType<RowImage>());
        var text = row.Items.OfType<RowText>().First();
        Assert.Equal(LineHeight + growUp + growDown, row.Height, 6);
        Assert.Equal(growUp, text.Top, 6);
        Assert.Equal(0, image.Top, 6);
        Assert.Equal(row.Height, image.Top + image.Height, 6);
        Assert.Equal(text.Top + text.Baseline, image.Top + math.Ascent, 6);
        Assert.All(rows.Where(other => !ReferenceEquals(other, row)), other => Assert.Equal(LineHeight, other.Height, 6));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a line of a paragraph that holds a tall equation does not touch the rows next to it: the equation lies
    ///     inside its own row in a paragraph of several lines, and the next line starts below the row.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TallInlineMath_StaysInsideItsRowInAParagraphOfSeveralLines()
    {
        // Act
        var (rows, _) = Run(LayoutTestSupport.Words(40) + " $\\sum_{i=1}^{n}\\frac{1}{i^2}$ " + LayoutTestSupport.Words(80) + "\n");

        // Assert
        Assert.True(rows.Count > 2);
        foreach (var row in rows)
        {
            Assert.All(row.Items.OfType<RowImage>(), image => Assert.InRange(image.Top, -0.000001, row.Height - image.Height + 0.000001));
            Assert.All(row.Items.OfType<RowText>(), text => Assert.InRange(text.Top + text.Height, 0, row.Height + 0.000001));
        }
    }

    /// <summary>
    ///     Proves that an equation that is wider than the line is made to fit it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineMathWiderThanTheLine_IsScaledToTheLine()
    {
        // Arrange
        var tex = string.Join(" + ", Enumerable.Range(1, 60).Select(i => $"x_{{{i}}}"));

        // Act
        var (rows, layouter) = Run($"${tex}$\n");

        // Assert
        var image = Assert.Single(rows.SelectMany(row => row.Items).OfType<RowImage>());
        Assert.True(image.Width <= Default.Page.ContentWidth + 0.001);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a display equation has a row of its own, is centered in the content width, is not numbered without a
    ///     label, and is a formula in a paragraph of the structure with the TeX as its alternative text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_DisplayMath_IsCenteredOnItsOwnRow()
    {
        // Act
        var (rows, layouter) = Run("Before.\n\n$$a^2 + b^2 = c^2$$\n\nAfter.\n");

        // Assert
        var row = Assert.Single(rows, candidate => candidate.Items.OfType<RowImage>().Any());
        var image = Assert.Single(row.Items.OfType<RowImage>());
        var math = Rendered("a^2 + b^2 = c^2", true);
        Assert.Empty(row.Items.OfType<RowText>());
        Assert.Equal(Default.Page.ContentWidth / 2, image.X + (image.Width / 2), 6);
        Assert.Equal(math.Width, image.Width, 6);
        Assert.True(row.Height >= LineHeight);
        Assert.Equal(3, rows.Count);
        Assert.Equal("a^2 + b^2 = c^2", image.Node!.Alt);
        Assert.Equal(StructureKind.Formula, image.Node.Kind);
        Assert.Equal(StructureKind.Paragraph, image.Node.Parent!.Kind);
        Assert.Empty(layouter.Diagnostics);
        Assert.Empty(layouter.Labels.Entries);
    }

    /// <summary>
    ///     Proves that a labeled display equation gets its number printed against the right edge, on the baseline of the
    ///     equation in the style of the text, and that the equation is still centered when it is narrow.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NumberedDisplayMath_PrintsTheNumberOnTheRight()
    {
        // Act
        var (rows, layouter) = Run("$$E = mc^2$$ {#eq:energy}\n");

        // Assert
        var row = Assert.Single(rows);
        var image = Assert.Single(row.Items.OfType<RowImage>());
        var number = Assert.Single(row.Items.OfType<RowText>());
        var math = Rendered("E = mc^2", true);
        Assert.Equal("(1)", number.Line.Text);
        Assert.Equal(Default.Page.ContentWidth, number.X + WidthOf(number), 6);
        Assert.Equal(number.Top + number.Baseline, image.Top + math.Ascent, 6);
        Assert.Equal(Default.Page.ContentWidth / 2, image.X + (image.Width / 2), 6);
        Assert.Equal(Default.Body.Text.Size, number.Line.Segments[0].Style.Size);
        Assert.Equal([StructureKind.Paragraph], [number.Node.Kind]);
        Assert.Same(number.Node, image.Node!.Parent);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that an equation that is as wide as the line is moved left only as far as its number needs, and shrunk when
    ///     there is no room beside the number.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_WideNumberedMath_MakesRoomForTheNumber()
    {
        // Arrange
        var tex = string.Join(" + ", Enumerable.Range(1, 40).Select(i => $"y_{{{i}}}"));

        // Act
        var (rows, layouter) = Run($"$${tex}$$ {{#eq:wide}}\n");

        // Assert
        var row = Assert.Single(rows);
        var image = Assert.Single(row.Items.OfType<RowImage>());
        var number = Assert.Single(row.Items.OfType<RowText>());
        Assert.True(image.X >= 0);
        Assert.True(image.X + image.Width < number.X, $"The equation ends at {image.X + image.Width} and the number starts at {number.X}.");
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the labeled equations are counted in the order of the document (an unlabeled one has no number), that
    ///     each label is registered with the registry of the references as an equation with its number and the destination of
    ///     its row, and that the title of a label is its TeX.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NumberedMath_CountsAndRegistersTheLabels()
    {
        // Act
        var (rows, layouter) = Run("$$a$$ {#eq:first}\n\n$$b$$\n\n$$c$$ {#eq:second}\n");

        // Assert
        var numbers = rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text).ToList();
        Assert.Equal(["(1)", "(2)"], numbers);
        Assert.True(layouter.Labels.TryResolve(LabelKind.Equation, "first", out var first));
        Assert.True(layouter.Labels.TryResolve(LabelKind.Equation, "second", out var second));
        Assert.Equal(("1", "pm:equation-1", "a"), (first.Number, first.Destination, first.Title));
        Assert.Equal(("2", "pm:equation-2", "c"), (second.Number, second.Destination, second.Title));
        Assert.Equal(["pm:equation-1"], rows[0].Anchors);
        Assert.Null(rows[1].Anchors);
        Assert.Equal(["pm:equation-2"], rows[2].Anchors);
        Assert.Equal(2, layouter.Labels.Entries.Count(entry => entry.Kind == LabelKind.Equation));
    }

    /// <summary>
    ///     Proves that a second equation with the same label is reported as a duplicate label (the references go to the first)
    ///     and still gets its own number.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_DuplicateEquationLabel_IsReported()
    {
        // Act
        var (rows, layouter) = Run("$$a$$ {#eq:same}\n\n$$b$$ {#eq:same}\n");

        // Assert
        var duplicate = Assert.Single(layouter.Diagnostics);
        Assert.Equal(DiagnosticCodes.DuplicateLabel, duplicate.Code);
        Assert.Equal(["(1)", "(2)"], rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text));
    }

    /// <summary>
    ///     Proves that a reference to an equation that comes later resolves: the first run knows nothing and asks for another
    ///     run, the second run writes "Equation 1" and the first reference found its label, and a reference to an equation
    ///     that does not exist is reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_ReferenceToLaterEquation_ResolvesInTheSecondRun()
    {
        // Arrange
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", "See @eq:later and @eq:never.\n\n$$x$$ {#eq:later}\n")]).Document;
        var layouter = new BlockLayouter(Default, FontLibrary.Default);

        // Act
        var first = layouter.Layout(document);
        layouter.FinishReferences();
        var needed = layouter.NeedsAnotherRun;
        layouter.Reset(keepLabels: true);
        var second = layouter.Continue(document, Default.Page.ContentWidth);
        layouter.FinishReferences();

        // Assert
        Assert.True(needed);
        Assert.Contains("Equation ??", TextOf(first[0]), StringComparison.Ordinal);
        Assert.Contains("Equation 1", TextOf(second[0]), StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.UnknownReference, Assert.Single(layouter.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the layout of the whole page resolves a forward reference to the number of an equation, links it to the
    ///     row of the equation, and reports nothing.
    /// </summary>
    [Fact]
    public void BlockLayouter_Paginate_ForwardReferenceToEquation_IsALinkedNumber()
    {
        // Arrange
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", "Energy is in @eq:energy.\n\n$$E=mc^2$$ {#eq:energy}\n\nSee [@eq:energy].\n")]).Document;

        // Act
        var layout = LayoutTestSupport.Paginate(document);

        // Assert
        Assert.Contains("Energy is in Equation 1.", LayoutTestSupport.ContentLines(layout));
        Assert.Contains("See Equation 1.", LayoutTestSupport.ContentLines(layout));
        Assert.Empty(layout.Diagnostics);
        Assert.Equal(2, layout.Pages.SelectMany(page => page.Items).OfType<PlacedLink>().Count(link => link.Node.Dest == "pm:equation-1"));
    }

    /// <summary>
    ///     Proves that math in a list item, a block quote, and an emphasis is drawn like math in a paragraph.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathInListQuoteAndEmphasis_IsDrawn()
    {
        // Act
        var (rows, layouter) = Run("- item $a$\n\n> quote $b$\n\nSome *emphasis $c$* and **strong $d$**.\n");

        // Assert
        Assert.Equal(4, rows.SelectMany(row => row.Items).OfType<RowImage>().Count());
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that math in a heading, a table cell, a caption, a term, and link text is written as its TeX source with the
    ///     dollar signs and reported once for each place (PM0045 warning), that the document is still laid out, and that the
    ///     message says where math is drawn.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathWhereItIsNotDrawn_IsItsSourceAndReported()
    {
        // Act
        var (rows, layouter) = Run("# Head $h$\n\n| col |\n|-----|\n| $c$ |\n\nTerm $t$\n:   Definition\n\n[Link $l$](https://example.com)\n");

        // Assert
        var text = string.Concat(rows.Select(TextOf));
        Assert.Contains("Head $h$", text, StringComparison.Ordinal);
        Assert.Contains("$c$", text, StringComparison.Ordinal);
        Assert.Contains("Term $t$", text, StringComparison.Ordinal);
        Assert.Contains("Link $l$", text, StringComparison.Ordinal);
        Assert.Empty(rows.SelectMany(row => row.Items).OfType<RowImage>());
        Assert.Equal(4, layouter.Diagnostics.Count(d => d.Code == DiagnosticCodes.MathProblem));
        Assert.All(layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MathProblem), d =>
        {
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.Contains("in the text of a paragraph", d.Message, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Proves that an equation with an unsupported command, a syntax error, or a character that no font has is written as its
    ///     source (inline and display) and reported as PM0045 with the reason, and that a labeled display equation that cannot
    ///     be drawn still has its number and its label.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_MathWithProblems_IsItsSourceAndReported()
    {
        // Act
        var (rows, layouter) = Run("Inline $x \\foo y$ and $\\frac{a$ and $\\text{\u6F22}$.\n\n$$\\bar2 \\foo$$ {#eq:broken}\n");

        // Assert
        var text = string.Concat(rows.Select(TextOf));
        Assert.Contains("$x \\foo y$", text, StringComparison.Ordinal);
        Assert.Contains("$\\frac{a$", text, StringComparison.Ordinal);
        Assert.Contains("$$\\bar2 \\foo$$ (1)", text, StringComparison.Ordinal);
        Assert.Empty(rows.SelectMany(row => row.Items).OfType<RowImage>());
        var problems = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MathProblem).ToList();
        Assert.Equal(4, problems.Count);
        Assert.Contains(problems, d => d.Message.Contains("\\foo is not supported", StringComparison.Ordinal) || d.Message.Contains("command \\foo", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Message.Contains("syntax error", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Message.Contains("no glyph", StringComparison.Ordinal));
        Assert.All(problems, d => Assert.Equal("t.md", d.Source));
        Assert.True(layouter.Labels.TryResolve(LabelKind.Equation, "broken", out var entry));
        Assert.Equal("1", entry.Number);
    }

    /// <summary>
    ///     Proves that the same document laid out twice gives the same rows, so that the layout does not depend on anything but
    ///     the text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Math_IsDeterministic()
    {
        // Arrange
        const string markdown = "Let $\\frac{a}{b}$ and $x_i$ be.\n\n$$\\sum_{i=1}^n i$$ {#eq:sum}\n";

        // Act
        var (first, _) = Run(markdown);
        var (second, _) = Run(markdown);

        // Assert
        Assert.Equal(first.Count, second.Count);
        for (var i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Height, second[i].Height);
            Assert.Equal(first[i].Items.OfType<RowImage>().Select(image => (image.X, image.Top, image.Width, image.Height)), second[i].Items.OfType<RowImage>().Select(image => (image.X, image.Top, image.Width, image.Height)));
        }
    }
}
