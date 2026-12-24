using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for figures in the finished PDF file: image objects and their soft mask, the Figure and Caption elements with
///     the alternative text, decorative pictures as artifacts, the accessibility check, and repeatable output.
/// </summary>
public class FigureRenderingTests
{
    private static IReadOnlyList<PdfLogicalElement> Structure(PdfReadback pdf) => RenderingReadback.Structure(pdf);

    // ----- image objects -----

    /// <summary>
    ///     Proves that an image without transparency is one image object with no soft mask, and that the same file used
    ///     twice is embedded once.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureImage_OpaquePng_OneImageObjectNoSoftMask()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        using var pdf = workspace.Pdf("![One](pic.png)\n\n![Two](pic.png)\n");

        // Assert
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
        Assert.DoesNotContain("/SMask", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a PNG with alpha is embedded with a soft mask that carries the transparency.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureImage_PngWithAlpha_HasSoftMask()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("alpha.png", TestImages.PngTranslucent(16, 8));

        // Act
        using var pdf = workspace.Pdf("![Alpha](alpha.png)\n");

        // Assert
        Assert.Contains("/SMask", pdf.Raw, StringComparison.Ordinal);
        Assert.Equal(2, FigureWorkspace.ImageObjectCount(pdf));
    }

    /// <summary>
    ///     Proves that a JPEG is an image object in the file while an SVG and (through a trusted scope) a diagram are
    ///     vector graphics with no image object of their own.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureImage_JpegSvgAndDiagram_OnlyTheJpegIsAnImage()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("photo.jpg", TestImages.Jpeg(30, 18));
        workspace.WriteText("logo.svg", FigureWorkspace.Svg);

        // Act
        using var pdf = workspace.Pdf("![Photo](photo.jpg)\n\n![Logo](logo.svg)\n\n```mermaid\ngraph LR\n  A --> B\n```\n");

        // Assert
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
        Assert.Contains("/DCTDecode", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SVG that cannot be drawn as vectors is an image object in the file next to a JPEG, as pixels were
    ///     always drawn, and reported as drawn as pixels (warning), while a diagram through a contained scope is a drawing.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureImage_JpegGradientSvgAndContainedDiagram_OnlyTheDiagramIsADrawing()
    {
        // Arrange: a contained scope over the folder (the command line with --allow-root)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("photo.jpg", TestImages.Jpeg(30, 18));
        scratch.WriteText("logo.svg", FigureWorkspace.GradientSvg);
        using var contained = Scope.Contained(scratch.Path, [scratch.Path], LinkMode.Within);
        var library = new ImageLibrary(contained, []);
        var markdown = "![Photo](photo.jpg)\n\n![Logo](logo.svg)\n\n```mermaid\ngraph LR\n  A --> B\n```\n";

        // Act
        var layout = Paginator.Paginate(
            [new PartInput("body", 0, null, false, FigureWorkspace.Parse(markdown).Document)],
            LayoutTestSupport.DefaultTheme(),
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Test")),
            false,
            LayoutOptions.Default with { Images = library });
        using var pdf = RenderingTestSupport.Render(layout, out _, new RenderSettings("Test", null, null, [], "en-US", null, false));

        // Assert
        Assert.Equal(2, FigureWorkspace.ImageObjectCount(pdf));
        Assert.Contains("/DCTDecode", pdf.Raw, StringComparison.Ordinal);
        Assert.Equal(1, layout.Diagnostics.Count(d => d.Code == DiagnosticCodes.VectorFallback && d.Severity == DiagnosticSeverity.Warning));
    }

    // ----- structure -----

    /// <summary>
    ///     Proves that a figure is a Figure element with the alternative text and a Caption element next to it, in reading order.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureStructure_FigureWithAltAndCaptionSibling()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![Build pipeline](pic.png)\n\nAfter.\n");
        var elements = Structure(pdf);
        var figure = elements.Single(element => RenderingReadback.TypeOf(element) == "Figure");
        var caption = elements.Single(element => RenderingReadback.TypeOf(element) == "Caption");

        // Assert
        Assert.Equal("Build pipeline", figure.AlternateDescription);
        Assert.Equal(figure.Depth, caption.Depth);
        Assert.Equal("Figure 1: Build pipeline", RenderingReadback.FoldedText(caption));
        var types = elements.Select(RenderingReadback.TypeOf).ToList();
        Assert.True(types.IndexOf("Figure") < types.IndexOf("Caption"));
        Assert.True(types.IndexOf("Caption") < types.LastIndexOf("P"));
    }

    /// <summary>
    ///     Proves that with the caption above, the Caption element comes before the Figure element.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureStructure_CaptionAbove_CaptionFirst()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var theme = TableTestSupport.BindTheme("styles:\n  figure:\n    caption: above\n", out _);

        // Act
        using var pdf = workspace.Pdf("![Cap](pic.png)\n", theme);
        var types = Structure(pdf).Select(RenderingReadback.TypeOf).ToList();

        // Assert
        Assert.True(types.IndexOf("Caption") < types.IndexOf("Figure"));
    }

    /// <summary>
    ///     Proves that a picture with neither alternative text nor caption is decoration: drawn as an artifact, no Figure
    ///     element.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureStructure_DecorativeImage_ArtifactNoFigure()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        using var pdf = workspace.Pdf("# Title\n\n![](pic.png)\n\nText.\n");

        // Assert
        Assert.DoesNotContain(Structure(pdf), element => RenderingReadback.TypeOf(element) is "Figure" or "Caption");
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
        Assert.Contains("/Artifact", pdf.Raw, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the accessibility checker finds nothing in a document with an image, a diagram, a picture with
    ///     transparency, and a caption above, and that all text is tagged.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureAccessibility_CheckerFindsNothing()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        workspace.Write("alpha.png", TestImages.PngTranslucent(16, 8));

        // Act
        using var pdf = workspace.Pdf(
            "# Title\n\nIntro text.\n\n![Pipeline](pic.png)\n\n![Alpha](alpha.png)\n\n```mermaid {caption=\"Gate\"}\ngraph LR\n  A --> B\n```\n\nClosing.\n");

        // Assert
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Equal(3, Structure(pdf).Count(element => RenderingReadback.TypeOf(element) == "Figure"));
    }

    // ----- through the compiler -----

    /// <summary>
    ///     Proves that compiling through a scope reads the image next to the Markdown file, gives no figure diagnostics,
    ///     and has no accessibility findings.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureCompile_WithScope_ImageFoundNoDiagnostics()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var bytes = workspace.Compile("# Title\n\n![Pipeline](pic.png)\n", out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
    }

    /// <summary>
    ///     Proves that a missing image, a corrupt image, and a bad diagram are reported by the compiler with their codes
    ///     and positions, and that the document is still produced.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureCompile_BadPictures_DiagnosticsAndStillAPdf()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("bad.png", "not a png");

        // Act
        var bytes = workspace.Compile("# Title\n\n![Gone](gone.png)\n\n![Bad](bad.png)\n\n```mermaid\nthis is ( not valid\n```\n", out var result);

        // Assert
        Assert.Equal(
            [DiagnosticCodes.ImageNotFound, DiagnosticCodes.ImageNotDecodable, DiagnosticCodes.DiagramRenderFailed],
            result.Diagnostics.Where(d => d.Code is "PM0024" or "PM0025" or "PM0026").Select(d => d.Code));
        Assert.Equal([3, 5, 7], result.Diagnostics.Where(d => d.Code is "PM0024" or "PM0025" or "PM0026").Select(d => d.Line!.Value));
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("[Image: Gone]", pdf.AllText, StringComparison.Ordinal);
        Assert.Contains("is ( not valid", pdf.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that compiling without a scope draws diagrams, and reports a file image as unavailable instead of throwing.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureCompile_WithoutScope_DiagramWorksFileImageReported()
    {
        // Act
        var bytes = new PrintMarkCompiler().Compile(
            [new MarkdownSource("doc.md", "![A file](pic.png)\n\n```mermaid\ngraph LR\n  A --> B\n```\n")],
            out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Contains("no file scope", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        using var pdf = PdfReadback.Open(bytes);

        // The diagram is a drawing, so there is no image object
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(pdf));
    }

    /// <summary>
    ///     Proves that the image scope option lets the byte-returning compile read image files next to the Markdown file
    ///     (the way the command-line tool compiles Markdown files), including from a subfolder.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureCompile_ImageScopeOption_ReadsFilesNextToMarkdown()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("docs/pic.png", TestImages.Png(40, 20));
        var compiler = new PrintMarkCompiler(new CompileOptions { ImageScope = workspace.Scope, CompressStreams = false });

        // Act
        var bytes = compiler.Compile([new MarkdownSource("docs/guide.md", "# Title\n\n![Pipeline](pic.png)\n")], out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
    }

    /// <summary>
    ///     Proves that the same input gives the same bytes, with diagrams and pictures with transparency in it.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureCompile_SameInput_SameBytes()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("alpha.png", TestImages.PngTranslucent(16, 8));
        const string markdown = "# Title\n\n![Alpha](alpha.png)\n\n```mermaid {caption=\"Flow\"}\ngraph LR\n  A[Start] --> B[End]\n```\n";

        // Act
        var first = workspace.Compile(markdown, out _);
        var second = workspace.Compile(markdown, out _);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that the figure style of a theme reaches the rendered file: the label of the caption.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_FigureTheme_LabelReachesPdf()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var theme = TableTestSupport.BindTheme("styles:\n  figure:\n    label: \"Fig. {n} \"\n", out _);

        // Act
        using var pdf = workspace.Pdf("![Pipeline](pic.png)\n", theme);

        // Assert
        Assert.Contains("Fig. 1 Pipeline", pdf.AllText, StringComparison.Ordinal);
    }
}
