using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the pictures inside a sentence that <see cref="BlockLayouter"/> lays out: the size of the picture (the
///     line height, or the width and height the author gave), its place on the line (after the text before it, with its
///     bottom on the baseline), the growth of a row for a tall picture, the structure element, and the problems that are
///     reported.
/// </summary>
public class BlockLayouterInlineImageTests
{
    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static readonly double LineHeight = Default.Body.Text.LineHeight * Default.Body.Text.Size;

    private static (List<FlowRow> Rows, BlockLayouter Layouter) Run(FigureWorkspace workspace, string markdown, Theme? theme = null)
    {
        var layouter = new BlockLayouter(theme ?? Default, FontLibrary.Default, workspace.Library);
        return ([.. layouter.Layout(FigureWorkspace.Parse(markdown).Document)], layouter);
    }

    private static List<RowImage> ImagesOf(IEnumerable<FlowRow> rows) => rows.SelectMany(row => row.Items).OfType<RowImage>().ToList();

    private static FlowRow RowWithImage(IEnumerable<FlowRow> rows) => rows.First(row => row.Items.OfType<RowImage>().Any());

    /// <summary>
    ///     Proves that a picture without a size is as high as a line of text, with its proportions kept, and that it is
    ///     drawn in the row of the line between the text before and after it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_ScaledToLine()
    {
        // Arrange: a picture twice as wide as high
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, layouter) = Run(workspace, "Before ![Logo](pic.png) after.\n");

        // Assert
        var row = RowWithImage(rows);
        var image = Assert.Single(row.Items.OfType<RowImage>());
        Assert.True(image.Inline);
        Assert.Equal(LineHeight, image.Height, 6);
        Assert.Equal(2 * LineHeight, image.Width, 6);
        Assert.Equal(["Before ", " after."], row.Items.OfType<RowText>().Select(text => text.Line.Text));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the attributes after the picture set its size: a width alone keeps the proportions, a width and a
    ///     height fit the picture into the box, and a picture wider than the frame is scaled down to the frame.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_WidthAttribute()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        workspace.Write("wide.png", TestImages.Png(4000, 1000));

        // Act
        var (width, _) = Run(workspace, "A ![x](pic.png){width=1in} b\n");
        var (box, _) = Run(workspace, "A ![x](pic.png){width=1in height=10pt} b\n");
        var (wide, _) = Run(workspace, "A ![x](wide.png) b\n");

        // Assert
        var sized = Assert.Single(ImagesOf(width));
        Assert.Equal((72, 36), (sized.Width, sized.Height));
        var fitted = Assert.Single(ImagesOf(box));
        Assert.Equal((20, 10), (fitted.Width, fitted.Height));
        Assert.True(Assert.Single(ImagesOf(wide)).Width <= Default.Page.ContentWidth + 0.001);
    }

    /// <summary>
    ///     Proves that the x positions follow the text: the picture starts where the text before it ends, and the text after
    ///     it starts where the picture ends, for text that is aligned to the left.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_MidSentence_XPositionsFollowText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, _) = Run(workspace, "Before ![Logo](pic.png) after.\n");

        // Assert
        var items = RowWithImage(rows).Items;
        var before = Assert.IsType<RowText>(items[0]);
        var image = Assert.IsType<RowImage>(items[1]);
        var after = Assert.IsType<RowText>(items[2]);
        Assert.Equal(0, before.X, 6);
        Assert.Equal(before.Line.Width, image.X, 6);
        Assert.Equal(image.X + image.Width, after.X, 6);
    }

    /// <summary>
    ///     Proves that on a justified line the extra space of the spaces moves the picture and the text after it by exactly
    ///     the space that the text before the picture holds, and that the line still ends at the right margin.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_Justified_XIncludesExtraSpace()
    {
        // Arrange: a long paragraph so that the first line is full and justified, with the picture on it
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var theme = Default with { Body = Default.Body with { Alignment = TextAlignment.Justify } };

        // Act
        var (rows, _) = Run(workspace, $"{LayoutTestSupport.Words(4)} ![Logo](pic.png) {LayoutTestSupport.Words(60)}\n", theme);

        // Assert
        var items = RowWithImage(rows).Items;
        var before = items.OfType<RowText>().First();
        var image = items.OfType<RowImage>().Single();
        var spaces = before.Line.Text.Count(c => c == ' ');
        Assert.True(before.Line.ExtraSpace > 0);
        Assert.Equal(before.X + before.Line.Width + (before.Line.ExtraSpace * spaces), image.X, 6);
        var last = items[^1];
        var right = last switch
        {
            RowText text => text.X + text.Line.Width + (text.Line.ExtraSpace * text.Line.SpaceCount),
            RowImage picture => picture.X + picture.Width,
            _ => 0
        };
        Assert.Equal(Default.Page.ContentWidth, right, 3);
    }

    /// <summary>
    ///     Proves that a picture taller than the room above the baseline makes the row grow upward by the difference and
    ///     moves the text down by the same amount, so that the bottom of the picture stays on the baseline.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_TallerThanLine_RowGrows()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (plain, _) = Run(workspace, "Before after.\n");
        var (tall, _) = Run(workspace, "Before ![Logo](pic.png){height=40pt} after.\n");

        // Assert
        var text = plain[0].Items.OfType<RowText>().Single();
        var row = tall[0];
        var image = row.Items.OfType<RowImage>().Single();
        var grow = 40 - text.Baseline;
        Assert.Equal(LineHeight + grow, row.Height, 6);
        Assert.All(row.Items.OfType<RowText>(), piece => Assert.Equal(grow, piece.Top, 6));
        Assert.Equal(0, image.Top, 6);
        Assert.Equal(grow + text.Baseline, image.Top + image.Height, 6);
    }

    /// <summary>
    ///     Proves that a picture that fits the room above the baseline does not grow the row, and that a line without a
    ///     picture is as it was.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_SmallPicture_RowKeepsLineHeight()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, _) = Run(workspace, "Before ![Logo](pic.png){height=6pt} after.\n");

        // Assert
        var row = rows[0];
        var image = row.Items.OfType<RowImage>().Single();
        var text = row.Items.OfType<RowText>().First();
        Assert.Equal(LineHeight, row.Height, 6);
        Assert.Equal(0, text.Top, 6);
        Assert.Equal(text.Baseline, image.Top + image.Height, 6);
    }

    /// <summary>
    ///     Proves that a picture is a figure element in the paragraph with its alternative text, that a picture without
    ///     alternative text has no element (decoration), and that a vector picture stays a drawing.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_VectorSvg_StaysVectorWithFigureNode()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("pic.svg", FigureWorkspace.Svg);

        // Act
        var (rows, layouter) = Run(workspace, "A ![Vector logo](pic.svg) b and ![](pic.svg) c\n");

        // Assert
        var images = ImagesOf(rows);
        Assert.Equal(2, images.Count);
        Assert.All(images, image => Assert.NotNull(image.Drawing));
        Assert.All(images, image => Assert.Null(image.Image));
        Assert.Equal(StructureKind.Figure, images[0].Node!.Kind);
        Assert.Equal("Vector logo", images[0].Node!.Alt);
        Assert.Equal(StructureKind.Paragraph, images[0].Node!.Parent!.Kind);
        Assert.Null(images[1].Node);
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
    }

    /// <summary>
    ///     Proves that a picture that cannot be found is reported with the code of a missing picture, the source and the
    ///     line (an error in a strict build, as for a figure), and that its alternative text stands in the sentence.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_Missing_PM0024AndAltText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        var (rows, layouter) = Run(workspace, "Intro.\n\nSee ![Gone logo](gone.png) here.\n");

        // Assert
        Assert.Empty(ImagesOf(rows));
        var report = Assert.Single(layouter.Diagnostics);
        Assert.Equal((DiagnosticCodes.ImageNotFound, DiagnosticSeverity.Warning, FigureWorkspace.Source, 3), (report.Code, report.Severity, report.Source, report.Line));
        Assert.Contains(rows.SelectMany(row => row.Items).OfType<RowText>(), text => text.Line.Text.Contains("[Image: Gone logo]", StringComparison.Ordinal));
        var strict = PrintMarkCompiler.ApplyStrictToLayout(layouter.Diagnostics, true);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict).Severity);
    }

    /// <summary>
    ///     Proves that a picture that is drawn as pixels because its vector drawing was lost is reported as PM0038 once.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_PixelFallback_ReportedOnce()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("fade.svg", FigureWorkspace.GradientSvg);

        // Act
        var (rows, layouter) = Run(workspace, "A ![Fade](fade.svg) b\n");

        // Assert
        var image = Assert.Single(ImagesOf(rows));
        Assert.NotNull(image.Image);
        var note = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(DiagnosticSeverity.Warning, note.Severity);
    }

    /// <summary>
    ///     Proves that a picture inside a table cell is never drawn (the parser writes its alternative text and reports it),
    ///     so that the rows of the table hold no picture.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImageInTableCell_StaysAltText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, _) = Run(workspace, "| a |\n| --- |\n| x ![cat](pic.png) y |\n");

        // Assert
        Assert.Empty(ImagesOf(rows));
    }

    /// <summary>
    ///     Proves that a picture wraps with the words: it moves to the next line when it does not fit, and every line holds
    ///     the pieces of text and pictures of its own.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImage_WrapsLikeAWord()
    {
        // Arrange: pictures in a long paragraph
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var markdown = string.Join(' ', Enumerable.Range(0, 12).Select(i => $"{LayoutTestSupport.Words(6)} ![P{i}](pic.png)"));

        // Act
        var (rows, _) = Run(workspace, markdown + "\n");

        // Assert: twelve pictures on several lines, none beyond the right margin, and the rows of text do not overlap
        Assert.True(rows.Count > 2);
        Assert.Equal(12, ImagesOf(rows).Count);
        Assert.All(ImagesOf(rows), image => Assert.True(image.X + image.Width <= Default.Page.ContentWidth + 0.001));
        Assert.All(rows.Where(row => row.Items.OfType<RowImage>().Any()), row => Assert.True(row.Height >= LineHeight));
    }
}
