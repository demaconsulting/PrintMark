using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the layout of figures whose pictures are far wider or taller than a surface holds: the size they are placed at
///     is judged by the size they have on the page (never dropped, never refused for the natural size), as drawings and as
///     pixels at the placed width limited by the style.
/// </summary>
public class FigureWideLayoutTests
{
    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static double ContentWidth => Default.Page.ContentWidth;

    private static Theme Bind(string yaml) => TableTestSupport.BindTheme(yaml, out _);

    private static string Pattern(int width, int height) =>
        ImageLibraryWidePictureTests.WideSvg(width, height)
            .Replace("<defs>", "<defs><pattern id=\"g\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#ffc\"/></pattern>", StringComparison.Ordinal)
            .Replace("fill=\"#fff\"", "fill=\"url(#g)\"", StringComparison.Ordinal);

    private static PlacedImage OnlyImage(PageLayout layout) => Assert.Single(FigureWorkspace.Images(layout)).Image;

    // ----- the placed size of a wide drawing -----

    /// <summary>
    ///     Proves that the SVG of the issue is a drawing that is placed at the size it is asked to be, whatever its natural size:
    ///     the width of the page with no width and with <c>100%</c>, and 450 points for <c>600px</c>, the proportions kept, and
    ///     nothing reported.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureWide_Drawing_PlacedAtTheAskedSize()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("wide.svg", ImageLibraryWidePictureTests.WideSvg(12000, 600));

        // Act
        var layout = workspace.Layout("![Wide](wide.svg)\n\n![Wide](wide.svg){width=600px}\n\n![Wide](wide.svg){width=100%}\n");

        // Assert
        var images = FigureWorkspace.Images(layout).Select(placed => placed.Image).ToList();
        Assert.Equal(3, images.Count);
        Assert.All(images, image => Assert.NotNull(image.Drawing));
        Assert.Equal(ContentWidth, images[0].Bounds.Width, 0.001);
        Assert.Equal(450, images[1].Bounds.Width, 0.001);
        Assert.Equal(ContentWidth, images[2].Bounds.Width, 0.001);
        Assert.All(images, image => Assert.Equal(image.Bounds.Width / 20, image.Bounds.Height, 0.01));
        Assert.Empty(layout.Diagnostics);
    }

    /// <summary>
    ///     Proves that a very wide and a very tall drawing are placed within the page: the wide one at the width of the page,
    ///     the tall one at the largest height that the style allows.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureWide_VeryWideAndVeryTallDrawings_FitThePage()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("wide.svg", ImageLibraryWidePictureTests.WideSvg(46446, 3870));
        workspace.WriteText("tall.svg", ImageLibraryWidePictureTests.WideSvg(3870, 46446));

        // Act
        var layout = workspace.Layout("![Wide](wide.svg)\n\n![Tall](tall.svg)\n");

        // Assert
        var images = FigureWorkspace.Images(layout).Select(placed => placed.Image).ToList();
        Assert.Equal(2, images.Count);
        Assert.All(images, image => Assert.NotNull(image.Drawing));
        Assert.Equal(ContentWidth, images[0].Bounds.Width, 0.001);
        Assert.Equal(ContentWidth * 3870 / 46446, images[0].Bounds.Height, 0.5);
        Assert.True(images[1].Bounds.Height <= Default.Page.ContentHeight + 0.001);
        Assert.Equal(images[1].Bounds.Height * 3870 / 46446, images[1].Bounds.Width, 0.5);
        Assert.Empty(layout.Diagnostics);
    }

    // ----- the placed size of wide pixels -----

    /// <summary>
    ///     Proves that wide pixels (a pattern) are drawn at the placed width times the dpi of the figure style, limited by
    ///     <c>max-pixel-width</c>, and that a limit that lowers the resolution is an Information note (not a warning, so it
    ///     does not fail a strict build) together with the one warning that the picture is pixels.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureWide_Pixels_DpiAndMaxPixelWidthApply()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("wide.svg", Pattern(12000, 600));
        const string Markdown = "![Wide](wide.svg){width=3in}\n";

        // Act
        var normal = workspace.Layout(Markdown);
        var lowDpi = workspace.Layout(Markdown, Bind("styles:\n  figure:\n    dpi: 150\n"));
        var capped = workspace.Layout(Markdown, Bind("styles:\n  figure:\n    max-pixel-width: 500\n"));

        // Assert
        Assert.Equal([900, 450, 500], new[] { normal, lowDpi, capped }.Select(layout => OnlyImage(layout).Image!.Width).ToArray());
        Assert.Equal([DiagnosticSeverity.Warning], normal.Diagnostics.Select(d => d.Severity).ToArray());
        Assert.Equal([DiagnosticSeverity.Warning], lowDpi.Diagnostics.Select(d => d.Severity).ToArray());
        Assert.Equal(DiagnosticCodes.VectorFallback, Assert.Single(capped.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning).Code);
        var note = Assert.Single(capped.Diagnostics, d => d.Severity == DiagnosticSeverity.Info);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, note.Code);
        Assert.Contains("'max-pixel-width' of the figure style", note.Message, StringComparison.Ordinal);
        Assert.Contains("500 pixels across", note.Message, StringComparison.Ordinal);
        Assert.Contains("900 pixels that 300 dpi asks for", note.Message, StringComparison.Ordinal);
        Assert.Equal((FigureWorkspace.Source, 1), (note.Source, note.Line!.Value));
    }

    /// <summary>
    ///     Proves that the figures of the issue as pixels have their natural size judged by the placed size: no figure is
    ///     dropped and no PM0025 is reported, whatever the width of the picture, for each of the three widths.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureWide_Pixels_NeverDroppedForTheNaturalSize()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("wide.svg", Pattern(12000, 600));
        workspace.WriteText("huge.svg", Pattern(46446, 3870));
        workspace.WriteText("tall.svg", Pattern(3870, 46446));

        // Act
        var layout = workspace.Layout("![Wide](wide.svg)\n\n![Wide](wide.svg){width=600px}\n\n![Wide](wide.svg){width=100%}\n\n![Huge](huge.svg)\n\n![Tall](tall.svg)\n");

        // Assert
        var images = FigureWorkspace.Images(layout).Select(placed => placed.Image).ToList();
        Assert.Equal(5, images.Count);
        Assert.All(images, image => Assert.NotNull(image.Image));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code is DiagnosticCodes.ImageNotDecodable or DiagnosticCodes.ImageNotFound);
        Assert.Equal(5, layout.Diagnostics.Count(d => d.Code == DiagnosticCodes.VectorFallback));
        Assert.Equal([1, 3, 5, 7, 9], layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.VectorFallback).Select(d => d.Line!.Value).Order().ToArray());
        Assert.Equal(1950, images[0].Image!.Width);
        Assert.Equal(1875, images[1].Image!.Width);
        Assert.Equal(1950, images[2].Image!.Width);
        Assert.Equal(1950, images[3].Image!.Width);
        Assert.All(images, image => Assert.True(image.Image!.Width <= 8192 && image.Image.Height <= 8192));
    }

    /// <summary>
    ///     Proves that a figure with an extreme shape (one unit across and 10000 high, and the same on its side, with a pattern
    ///     that the translator refuses) is placed as pixels within what a surface holds and is never dropped: no PM0025, an
    ///     image for each figure, and a PM0038 warning for each at its own line.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureWide_ExtremeShapes_PixelsWithinASurfaceAndNeverDropped()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("tall.svg", ImageLibraryWidePictureTests.ThinSvg(1, 10000));
        workspace.WriteText("flat.svg", ImageLibraryWidePictureTests.ThinSvg(10000, 1));

        // Act
        var layout = workspace.Layout("![Tall](tall.svg)\n\n![Flat](flat.svg)\n");

        // Assert
        var images = FigureWorkspace.Images(layout).Select(placed => placed.Image).ToList();
        Assert.Equal(2, images.Count);
        Assert.All(images, image => Assert.NotNull(image.Image));
        Assert.All(images, image => Assert.True(image.Image!.Width is >= 1 and <= 8192 && image.Image.Height is >= 1 and <= 8192));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code is DiagnosticCodes.ImageNotDecodable or DiagnosticCodes.ImageNotFound);
        Assert.Equal([1, 3], layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.VectorFallback).Select(d => d.Line!.Value).Order().ToArray());
    }

    // ----- one diagnostic for each place -----

    /// <summary>
    ///     Proves that three figures of two files that are all pixels for the same reason are three diagnostics, each at its
    ///     own file and line, with the same message (the layout used to report one for all three).
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureWide_ThreeFiguresInTwoFiles_AreThreeDiagnostics()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("wide.svg", Pattern(12000, 600));
        var parsed = MarkdownParser.Parse(
        [
            new MarkdownSource("a.md", "![One](wide.svg)\n\nText.\n\n![Two](wide.svg){width=600px}\n"),
            new MarkdownSource("b.md", "![Three](wide.svg)\n")
        ], cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var layout = Paginator.Paginate(
            [new PartInput("body", 0, null, false, parsed.Document)],
            Default,
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Test")),
            false,
            LayoutOptions.Default with { Images = workspace.Library });

        // Assert
        var fallbacks = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.VectorFallback).ToList();
        Assert.Equal([("a.md", 1), ("a.md", 5), ("b.md", 1)], fallbacks.Select(d => (d.Source!, d.Line!.Value)).ToArray());
        Assert.All(fallbacks, d => Assert.Contains("pattern", d.Message, StringComparison.Ordinal));
        Assert.Equal(3, FigureWorkspace.Images(layout).Count);
    }
}
