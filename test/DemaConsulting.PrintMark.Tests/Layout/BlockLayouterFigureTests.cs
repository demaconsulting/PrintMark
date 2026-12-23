using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the figures that <see cref="BlockLayouter"/> lays out into rows: the size of the picture, its caption
///     with the number it takes, the structure element of a described or decorative picture, and the text and report that
///     take the place of a picture that cannot be used.
/// </summary>
public class BlockLayouterFigureTests
{
    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static (List<FlowRow> Rows, BlockLayouter Layouter) Run(FigureWorkspace workspace, string markdown)
    {
        var layouter = new BlockLayouter(Default, FontLibrary.Default, workspace.Library);
        return ([.. layouter.Layout(FigureWorkspace.Parse(markdown).Document)], layouter);
    }

    private static List<RowImage> ImagesOf(IEnumerable<FlowRow> rows) => rows.SelectMany(row => row.Items).OfType<RowImage>().ToList();

    private static List<string> TextOf(IEnumerable<FlowRow> rows) =>
        rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text).ToList();

    /// <summary>
    ///     Proves that a picture is placed at its natural size, a pixel being 0.75 points, in a row as high as the picture.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_NaturalSizeInRowOfItsHeight()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, _) = Run(workspace, "![Cap](pic.png)\n");

        // Assert
        var image = Assert.Single(ImagesOf(rows));
        Assert.Equal((30, 15), (image.Width, image.Height));
        Assert.Equal(15, rows.First(row => row.Items.Contains(image)).Height);
    }

    /// <summary>
    ///     Proves that a picture wider than the frame is scaled down to the width of the frame with its proportions kept, and
    ///     that a requested width sets the size.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_WideCappedToFrameRequestedWidthHonored()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("wide.png", TestImages.Png(3000, 600));
        workspace.Write("pic.png", TestImages.Png(100, 50));

        // Act
        var (wide, _) = Run(workspace, "![Cap](wide.png)\n");
        var (requested, _) = Run(workspace, "![Cap](pic.png){width=3in}\n");

        // Assert
        var capped = Assert.Single(ImagesOf(wide));
        Assert.Equal(Default.Page.ContentWidth, capped.Width, 0.001);
        Assert.Equal(Default.Page.ContentWidth / 5, capped.Height, 0.001);
        var sized = Assert.Single(ImagesOf(requested));
        Assert.Equal((216, 108), (sized.Width, sized.Height));
    }

    /// <summary>
    ///     Proves that the caption follows the picture with the label and the number of the figure, that a picture without a
    ///     caption takes no number, and that the picture row stays with the caption below it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_CaptionBelowNumberedInOrder()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, _) = Run(workspace, "![First](pic.png)\n\n![](pic.png)\n\n![Second](pic.png)\n");

        // Assert
        Assert.Equal(["Figure 1: First", "Figure 2: Second"], TextOf(rows));
        var firstPicture = rows.First(row => row.Items.OfType<RowImage>().Any());
        Assert.True(firstPicture.KeepWithNext);
    }

    /// <summary>
    ///     Proves that a picture with alternative text is a figure element carrying the text and that a picture with neither
    ///     alternative text nor caption has no element, so that it is decoration.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_DescribedHasFigureNodeDecorativeHasNone()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, _) = Run(workspace, "![Described](pic.png)\n\n![](pic.png)\n");

        // Assert
        var images = ImagesOf(rows);
        Assert.Equal(StructureKind.Figure, images[0].Node!.Kind);
        Assert.Equal("Described", images[0].Node!.Alt);
        Assert.Null(images[1].Node);
    }

    /// <summary>
    ///     Proves that an image that is not found is reported with its source and line and replaced by a line of text that
    ///     names it, and that the failed figure takes no number.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_MissingImageReportedAndReplacedByText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var (rows, layouter) = Run(workspace, "Intro.\n\n![Missing chart](gone.png)\n\n![Found](pic.png)\n");

        // Assert
        Assert.Contains("[Image: Missing chart]", TextOf(rows));
        Assert.Contains("Figure 1: Found", TextOf(rows));
        var report = Assert.Single(layouter.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.ImageNotFound);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Equal((FigureWorkspace.Source, 3), (report.Source, report.Line));
    }

    /// <summary>
    ///     Proves that a file that is not an image is reported as not decodable and replaced by text, without an exception.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_CorruptImageReportedAndReplacedByText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("bad.png", "this is not a png");

        // Act
        var (rows, layouter) = Run(workspace, "![Broken](bad.png)\n");

        // Assert
        Assert.Empty(ImagesOf(rows));
        Assert.Contains("[Image: Broken]", TextOf(rows));
        Assert.Contains(layouter.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.ImageNotDecodable);
    }

    /// <summary>
    ///     Proves that a diagram that cannot be drawn is reported and that its source is shown as code in its place.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_InvalidDiagramReportedAndSourceShown()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        var (rows, layouter) = Run(workspace, "```mermaid\nthis is ( not a diagram\n```\n");

        // Assert
        Assert.Empty(ImagesOf(rows));
        Assert.Contains(TextOf(rows), text => text.Contains("not a diagram", StringComparison.Ordinal));
        var report = Assert.Single(layouter.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(1, report.Line);
    }

    /// <summary>
    ///     Proves that a picture that cannot be a vector drawing (an SVG with a gradient) is placed as pixels at the size it
    ///     has, and reported once as a warning with the code PM0038, the reason, the source, and the line, and never as an
    ///     error (strict mode makes it one later), and that the figure still gets its number.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_PixelFallbackReportedAsWarningOnce()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("fade.svg", FigureWorkspace.GradientSvg);

        // Act
        var (rows, layouter) = Run(workspace, "Intro.\n\n![Fade](fade.svg)\n");

        // Assert
        var image = Assert.Single(ImagesOf(rows));
        Assert.NotNull(image.Image);
        Assert.Null(image.Drawing);
        Assert.Contains("Figure 1: Fade", TextOf(rows));
        var note = Assert.Single(layouter.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.VectorFallback);
        Assert.Equal(DiagnosticSeverity.Warning, note.Severity);
        Assert.Equal((FigureWorkspace.Source, 3), (note.Source, note.Line));
        Assert.Contains("is drawn as pixels, not as vectors", note.Message, StringComparison.Ordinal);
        Assert.Contains("gradient", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a picture that is a vector drawing is placed as a drawing of the same size and gives no PM0038 note.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Figure_VectorDrawingPlacedWithoutNote()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("pic.svg", FigureWorkspace.Svg);

        // Act
        var (rows, layouter) = Run(workspace, "![Vector](pic.svg)\n");

        // Assert: 200 by 100 pixels at 0.75 points per pixel
        var image = Assert.Single(ImagesOf(rows));
        Assert.NotNull(image.Drawing);
        Assert.Null(image.Image);
        Assert.Equal((150, 75), (image.Width, image.Height));
        Assert.DoesNotContain(layouter.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.VectorFallback);
    }
}
