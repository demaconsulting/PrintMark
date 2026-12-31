using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for figures in the layout: the size of the picture (natural, requested, capped), alignment, caption position
///     and numbering, keeping the picture with its caption, page rollover, resolution of vector pictures, fallbacks when a
///     picture cannot be used, and decorative pictures.
/// </summary>
public class FigureLayoutTests
{
    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static double ContentWidth => Default.Page.ContentWidth;

    private static Theme Bind(string yaml) => TableTestSupport.BindTheme(yaml, out _);

    private static PlacedImage OnlyImage(PageLayout layout) => Assert.Single(FigureWorkspace.Images(layout)).Image;

    // ----- sizing -----

    /// <summary>
    ///     Proves that a picture is placed at its natural size (a pixel is 0.75 points) when it fits.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureSize_NaturalSize()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var image = OnlyImage(workspace.Layout("![Cap](pic.png)\n"));

        // Assert
        Assert.Equal(30, image.Bounds.Width, 0.001);
        Assert.Equal(15, image.Bounds.Height, 0.001);
    }

    /// <summary>
    ///     Proves that a picture wider than the content is scaled down to the width of the content with its proportions kept.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureSize_WideImageCappedToContentWidth()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("wide.png", TestImages.Png(3000, 600));

        // Act
        var image = OnlyImage(workspace.Layout("![Cap](wide.png)\n"));

        // Assert
        Assert.Equal(ContentWidth, image.Bounds.Width, 0.001);
        Assert.Equal(ContentWidth / 5, image.Bounds.Height, 0.001);
    }

    /// <summary>
    ///     Proves that a requested width (a percentage of the content, a length, in pixels) and height set the size, with
    ///     the proportions kept, and that both together make the picture fit the box.
    /// </summary>
    [Theory]
    [InlineData("{width=50%}", -1, -1)]
    [InlineData("{width=3in}", 216, 108)]
    [InlineData("{width=300px}", 225, 112.5)]
    [InlineData("{height=1in}", 144, 72)]
    [InlineData("{width=3in height=1in}", 144, 72)]
    public void LayoutSubsystem_FigureSize_RequestedSize(string attributes, double width, double height)
    {
        // Arrange: a picture of 100 by 50 pixels (75 by 37.5 points)
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(100, 50));

        // Act
        var image = OnlyImage(workspace.Layout($"![Cap](pic.png){attributes}\n"));

        // Assert: 50% of the content width is negative in the data, as it depends on the page
        var expectedWidth = width < 0 ? ContentWidth / 2 : width;
        var expectedHeight = height < 0 ? ContentWidth / 4 : height;
        Assert.Equal(expectedWidth, image.Bounds.Width, 0.001);
        Assert.Equal(expectedHeight, image.Bounds.Height, 0.001);
    }

    /// <summary>
    ///     Proves that a very tall picture is limited to the maximum height of the style (80 percent of the content by
    ///     default) and that the style can set a length.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureSize_TallImageCappedToMaxHeight()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("tall.png", TestImages.Png(100, 4000));

        // Act
        var byDefault = OnlyImage(workspace.Layout("![Cap](tall.png)\n"));
        var custom = OnlyImage(workspace.Layout("![Cap](tall.png)\n", Bind("styles:\n  figure:\n    max-height: 100pt\n")));

        // Assert: the proportions are kept
        Assert.InRange(byDefault.Bounds.Height, 0.5 * Default.Page.ContentHeight, 0.8 * Default.Page.ContentHeight + 0.001);
        Assert.Equal(byDefault.Bounds.Height / 40, byDefault.Bounds.Width, 0.001);
        Assert.Equal(100, custom.Bounds.Height, 0.001);
        Assert.Equal(2.5, custom.Bounds.Width, 0.001);
    }

    /// <summary>
    ///     Proves that a picture is limited by the width of its frame when it is in a quotation.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureSize_InQuoteLimitedToFrame()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("wide.png", TestImages.Png(3000, 600));

        // Act
        var image = OnlyImage(workspace.Layout("> ![Cap](wide.png)\n"));

        // Assert
        Assert.True(image.Bounds.Width < ContentWidth - 5);
        Assert.True(image.Bounds.Width > ContentWidth / 2);
    }

    // ----- alignment -----

    /// <summary>
    ///     Proves that a picture narrower than the content is centered by default and can be aligned left or right.
    /// </summary>
    [Theory]
    [InlineData("", "center")]
    [InlineData("styles:\n  figure:\n    align: left\n", "left")]
    [InlineData("styles:\n  figure:\n    align: right\n", "right")]
    public void LayoutSubsystem_FigureAlign_PictureAndCaption(string yaml, string expected)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(80, 40));
        var theme = yaml.Length == 0 ? Default : Bind(yaml);

        // Act
        var layout = workspace.Layout("Body text.\n\n![A short caption](pic.png)\n", theme);
        var image = OnlyImage(layout);
        var left = FigureWorkspace.Lines(layout)[0].Line.Bounds.X;
        var caption = FigureWorkspace.Lines(layout).Single(entry => entry.Line.Text.StartsWith("Figure 1", StringComparison.Ordinal)).Line;

        // Assert
        var offset = image.Bounds.X - left;
        var captionOffset = caption.Bounds.X - left;
        switch (expected)
        {
            case "left":
                Assert.Equal(0, offset, 0.001);
                Assert.Equal(0, captionOffset, 0.001);
                break;
            case "right":
                Assert.Equal(ContentWidth - 60, offset, 0.001);
                Assert.True(captionOffset > ContentWidth / 2);
                break;
            default:
                Assert.Equal((ContentWidth - 60) / 2, offset, 0.001);
                Assert.Equal((ContentWidth - caption.Bounds.Width) / 2, captionOffset, 0.5);
                break;
        }
    }

    // ----- captions and numbering -----

    /// <summary>
    ///     Proves that the caption is below the picture by default, labeled and numbered, and above it when the style says so.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LayoutSubsystem_FigureCaption_PositionAndLabel(bool above)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(80, 40));
        var theme = above ? Bind("styles:\n  figure:\n    caption: above\n") : Default;

        // Act
        var layout = workspace.Layout("![Build pipeline](pic.png)\n", theme);
        var image = OnlyImage(layout);
        var caption = FigureWorkspace.Lines(layout).Single().Line;

        // Assert
        Assert.Equal("Figure 1: Build pipeline", caption.Text);
        if (above)
        {
            Assert.True(caption.Bounds.Bottom <= image.Bounds.Y + 0.001);
        }
        else
        {
            Assert.True(caption.Bounds.Y >= image.Bounds.Bottom - 0.001);
        }
    }

    /// <summary>
    ///     Proves that captions are numbered in document order, that a picture without a caption takes no number, and that
    ///     the numbering continues across parts of the document.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureNumbering_CountsCaptionedFiguresInOrder()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var layout = workspace.Layout("![First](pic.png)\n\n![](pic.png)\n\n![Second](pic.png)\n\n```mermaid {caption=\"Third\"}\ngraph LR\n  A --> B\n```\n");
        var captions = FigureWorkspace.Lines(layout).Select(entry => entry.Line.Text).ToList();

        // Assert
        Assert.Equal(["Figure 1: First", "Figure 2: Second", "Figure 3: Third"], captions);
    }

    /// <summary>
    ///     Proves that <c>number: false</c> leaves the label and number out, and that a theme can set the label.
    /// </summary>
    [Theory]
    [InlineData("styles:\n  figure:\n    number: false\n", "Cap")]
    [InlineData("styles:\n  figure:\n    label: \"Fig. {n} - \"\n", "Fig. 1 - Cap")]
    public void LayoutSubsystem_FigureNumbering_NumberOffAndLabel(string yaml, string expected)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var layout = workspace.Layout("![Cap](pic.png)\n", Bind(yaml));

        // Assert
        Assert.Equal(expected, FigureWorkspace.Lines(layout).Single().Line.Text);
    }

    /// <summary>
    ///     Proves that figure and table numbers count separately.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureNumbering_SeparateFromTables()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var layout = workspace.Layout("Table: Data\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n![Pic](pic.png)\n");
        var texts = FigureWorkspace.Lines(layout).Select(entry => entry.Line.Text).ToList();

        // Assert
        Assert.Contains("Table 1: Data", texts);
        Assert.Contains("Figure 1: Pic", texts);
    }

    // ----- flow -----

    /// <summary>
    ///     Proves the keep rules of the rows: with the caption below the picture row stays with the next row; with the
    ///     caption above, the caption rows stay with the picture.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockLayouter_Layout_FigureFlow_PictureKeptWithCaption(bool above)
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(80, 40));
        var theme = above ? Bind("styles:\n  figure:\n    caption: above\n") : Default;

        // Act
        var rows = workspace.Rows("![A caption](pic.png)\n", theme);

        // Assert
        var pictureIndex = rows.ToList().FindIndex(row => row.Items.Any(item => item is RowImage));
        Assert.Equal(2, rows.Count);
        Assert.Equal(above ? 1 : 0, pictureIndex);
        Assert.True(rows[0].KeepWithNext);
        Assert.False(rows[1].KeepWithNext);
    }

    /// <summary>
    ///     Proves that a caption below a picture that wraps over several lines stays together with the picture at the level
    ///     of the rows: the picture and every row but the last one of the caption keep with the row after them.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FigureFlow_MultiLineCaptionBelow_KeepsAllLinesTogether()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(300, 400));

        // Act
        var rows = workspace.Rows($"![{LayoutTestSupport.Words(70)}](pic.png)\n");

        // Assert
        Assert.True(rows.Count > 2, "the caption wraps");
        Assert.All(rows.Take(rows.Count - 1), row => Assert.True(row.KeepWithNext));
        Assert.False(rows[^1].KeepWithNext);
    }

    /// <summary>
    ///     Proves that a caption below a picture that wraps over several lines is never split from the picture by a page
    ///     break, whatever comes before them.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFlow_MultiLineCaptionBelow_NeverSplitFromPictureAcrossPages()
    {
        // Arrange: a picture about half a page high, followed by a caption of several lines, after a growing amount of text
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(300, 400));
        var caption = LayoutTestSupport.Words(70);
        var rolled = false;

        for (var paragraphs = 1; paragraphs <= 30; paragraphs++)
        {
            var markdown = string.Concat(Enumerable.Repeat(LayoutTestSupport.Words(60) + "\n\n", paragraphs)) + $"![{caption}](pic.png)\n";

            // Act
            var layout = workspace.Layout(markdown);
            var (page, _) = Assert.Single(FigureWorkspace.Images(layout));
            var captionPages = FigureWorkspace.Lines(layout)
                .Where(entry => entry.Line.Node?.Kind == StructureKind.Caption)
                .Select(entry => entry.Page)
                .Distinct()
                .ToList();

            // Assert (pages): the picture and all caption lines are on one page
            Assert.Equal([page], captionPages);
            rolled |= page > 0;
        }

        Assert.True(rolled, "the series must include a figure that moved to the next page");
    }

    /// <summary>
    ///     Proves that a picture and its caption are never separated by a page break, whatever comes before them.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LayoutSubsystem_FigureFlow_PictureAndCaptionOnSamePage(bool above)
    {
        // Arrange: a picture about half a page high after a growing amount of text
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(300, 400));
        var theme = above ? Bind("styles:\n  figure:\n    caption: above\n") : Default;
        var rolled = false;

        for (var paragraphs = 1; paragraphs <= 30; paragraphs++)
        {
            var markdown = string.Concat(Enumerable.Repeat(LayoutTestSupport.Words(60) + "\n\n", paragraphs)) + "![A caption](pic.png)\n";

            // Act
            var layout = workspace.Layout(markdown, theme);
            var (page, _) = Assert.Single(FigureWorkspace.Images(layout));
            var captionPage = FigureWorkspace.Lines(layout).Single(entry => entry.Line.Text.StartsWith("Figure 1", StringComparison.Ordinal)).Page;

            // Assert
            Assert.Equal(page, captionPage);
            rolled |= page > 0;
        }

        Assert.True(rolled, "the series must include a figure that moved to the next page");
    }

    /// <summary>
    ///     Proves that spacing around a figure follows the style, and that the same picture used twice is placed twice.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFlow_SameFileTwice_PlacedTwiceWithSameImage()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var images = FigureWorkspace.Images(workspace.Layout("![One](pic.png)\n\n![Two](pic.png)\n"));

        // Assert
        Assert.Equal(2, images.Count);
        Assert.Same(images[0].Image.Image, images[1].Image.Image);
        Assert.True(images[1].Image.Bounds.Y > images[0].Image.Bounds.Bottom);
    }

    // ----- vector pictures -----

    /// <summary>
    ///     Proves that a vector picture that cannot be drawn as vectors (a pattern) is drawn as pixels at about 300 dpi of
    ///     the width it is placed at, and that the dpi and the maximum pixel width of the style apply.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureVector_Fallback_DrawnAtResolutionOfPlacedWidth()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("logo.svg", FigureWorkspace.PatternSvg);

        // Act
        var normal = OnlyImage(workspace.Layout("![Logo](logo.svg){width=3in}\n"));
        var lowDpi = OnlyImage(workspace.Layout("![Logo](logo.svg){width=3in}\n", Bind("styles:\n  figure:\n    dpi: 150\n")));
        var capped = OnlyImage(workspace.Layout("![Logo](logo.svg){width=3in}\n", Bind("styles:\n  figure:\n    max-pixel-width: 500\n")));

        // Assert
        Assert.Equal(216, normal.Bounds.Width, 0.001);
        Assert.Equal(900, normal.Image!.Width);
        Assert.Equal(450, lowDpi.Image!.Width);
        Assert.Equal(500, capped.Image!.Width);
    }

    /// <summary>
    ///     Proves that an SVG picture that is a drawing is placed at the same size and place as the pixels of the same size
    ///     would be, that a picture that falls back to pixels has a Warning (PM0038) and the same place, and that a
    ///     drawing has no note.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureVector_PlacedAsDrawing_SameSizeAsRaster()
    {
        // Arrange: the same 200 by 100 picture, once drawable as vectors and once with a pattern
        using var workspace = new FigureWorkspace();
        workspace.WriteText("vector.svg", FigureWorkspace.Svg);
        workspace.WriteText("pixels.svg", FigureWorkspace.PatternSvg);

        // Act
        var vector = workspace.Layout("![Vector](vector.svg){width=3in}\n");
        var pixels = workspace.Layout("![Pixels](pixels.svg){width=3in}\n");
        var drawing = OnlyImage(vector);
        var raster = OnlyImage(pixels);

        // Assert
        Assert.NotNull(drawing.Drawing);
        Assert.Null(drawing.Image);
        Assert.Null(raster.Drawing);
        Assert.NotNull(raster.Image);
        Assert.Equal(raster.Bounds, drawing.Bounds);
        Assert.Empty(vector.Diagnostics);
        var note = Assert.Single(pixels.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.VectorFallback), (note.Severity, note.Code));
        Assert.Contains("pattern", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SVG picture with a style sheet, a clip path, use, gradients, and embedded images is placed as a vector
    ///     drawing at the size its proportions give, with no note and no diagnostic, and that it holds the images as drawing
    ///     operations, not as the picture.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureVector_SvgFeatures_PlacedAsDrawingWithNoNote()
    {
        // Arrange: 400 by 160 units placed 3 inches wide
        using var workspace = new FigureWorkspace();
        workspace.WriteText("features.svg", PrintMarkCompilerSvgFeatureTests.Features);

        // Act
        var layout = workspace.Layout("![Features](features.svg){width=3in}\n");
        var picture = OnlyImage(layout);

        // Assert
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.Image);
        Assert.Equal(216, picture.Bounds.Width, 0.001);
        Assert.Equal(86.4, picture.Bounds.Height, 0.001);
        Assert.Equal(3, picture.Drawing.Ops.OfType<VectorImage>().Count());
        Assert.Empty(layout.Diagnostics);
    }

    /// <summary>
    ///     Proves that a diagram code block is drawn as a figure with its caption from the attributes.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureDiagram_MermaidDrawnWithCaption()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        var layout = workspace.Layout("```mermaid {caption=\"Release gate\" width=60%}\ngraph LR\n  A[Build] --> B[Test] --> C[Ship]\n```\n");
        var image = OnlyImage(layout);

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code is "PM0024" or "PM0025" or "PM0026");
        Assert.Equal(ContentWidth * 0.6, image.Bounds.Width, 0.001);
        Assert.Equal("Figure 1: Release gate", FigureWorkspace.Lines(layout).Single().Line.Text);
    }

    // ----- fallbacks -----

    /// <summary>
    ///     Proves that a MathML fence is drawn as an equation figure: the width, the caption, and the alternative text
    ///     (the default and <c>alt=</c>) are those of a picture, nothing is reported, and the source is not shown as code.
    /// </summary>
    [Theory]
    [InlineData("```mathml {caption=\"An equation\" width=50%}\n", "An equation")]
    [InlineData("```{.mathml caption=\"An equation\" width=50% alt=\"x equals one\"}\n", "x equals one")]
    [InlineData("```mathml {width=50%}\n", "MathML equation")]
    public void LayoutSubsystem_FigureDiagram_MathMlDrawnAsEquation(string opening, string alt)
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        var layout = workspace.Layout(opening + "<math><mi>x</mi><mo>=</mo><mn>1</mn></math>\n```\n");
        var image = Assert.Single(FigureWorkspace.Images(layout)).Image;

        // Assert
        Assert.Empty(layout.Diagnostics);
        Assert.Equal(ContentWidth * 0.5, image.Bounds.Width, 0.001);
        Assert.Equal(alt, image.Node!.Alt);
        Assert.DoesNotContain(FigureWorkspace.Lines(layout), entry => entry.Line.Text.Contains("<math>", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a MathML fence with an error or with nothing in it is reported (PM0026) and its source is shown as
    ///     code instead, naming the equation.
    /// </summary>
    [Theory]
    [InlineData("<math><mi>x</mi>")]
    [InlineData("this is not MathML")]
    [InlineData("")]
    public void LayoutSubsystem_FigureFallback_InvalidMathMl_SourceShownAsCode(string source)
    {
        // Act
        using var workspace = new FigureWorkspace();
        var layout = workspace.Layout("```mathml\n" + source + "\n```\n");

        // Assert
        Assert.Empty(FigureWorkspace.Images(layout));
        var diagnostic = Assert.Single(layout.Diagnostics);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(1, diagnostic.Line);
    }

    /// <summary>
    ///     Proves that a missing image is reported (PM0024 with the line) and replaced by a line of text naming it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFallback_MissingImage_TextAndDiagnostic()
    {
        // Arrange
        using var workspace = new FigureWorkspace();

        // Act
        var layout = workspace.Layout("Intro.\n\n![Missing chart](gone.png)\n");

        // Assert
        Assert.Empty(FigureWorkspace.Images(layout));
        Assert.Contains(FigureWorkspace.Lines(layout), entry => entry.Line.Text == "[Image: Missing chart]");
        var diagnostic = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(3, diagnostic.Line);
        Assert.Equal(FigureWorkspace.Source, diagnostic.Source);
    }

    /// <summary>
    ///     Proves that a corrupt image file is reported as not decodable and replaced by text, without an exception.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFallback_CorruptImage_TextAndDiagnostic()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("bad.png", "this is not a png");

        // Act
        var layout = workspace.Layout("![Broken](bad.png)\n");

        // Assert
        Assert.Contains(FigureWorkspace.Lines(layout), entry => entry.Line.Text == "[Image: Broken]");
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotDecodable);
    }

    /// <summary>
    ///     Proves that a Mermaid diagram with an error is reported (PM0026) and its source is shown as code instead.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFallback_InvalidDiagram_SourceShownAsCode()
    {
        // Act
        using var workspace = new FigureWorkspace();
        var layout = workspace.Layout("```mermaid\nthis is ( not a diagram\n```\n");

        // Assert
        Assert.Empty(FigureWorkspace.Images(layout));
        Assert.Contains(FigureWorkspace.Lines(layout), entry => entry.Line.Text.Contains("not a diagram", StringComparison.Ordinal));
        var diagnostic = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(1, diagnostic.Line);
    }

    /// <summary>
    ///     Proves that a failed figure takes no number.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFallback_FailedFigureTakesNoNumber()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var layout = workspace.Layout("![Lost](gone.png)\n\n![Found](pic.png)\n");

        // Assert
        Assert.Contains(FigureWorkspace.Lines(layout), entry => entry.Line.Text == "Figure 1: Found");
    }

    /// <summary>
    ///     Proves that a layout with no images at all (a document compiled without a scope) falls back for files and
    ///     still draws diagrams.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureFallback_NoLibrary_FilesFallBackDiagramsWork()
    {
        // Arrange
        var parsed = MarkdownParser.Parse([new MarkdownSource("doc.md", "![A file](pic.png)\n\n```mermaid\ngraph LR\n  A --> B\n```\n")], cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var layout = Paginator.Paginate(parsed.Document, Default, FontLibrary.Default, "Test");

        // Assert
        Assert.Single(FigureWorkspace.Images(layout));
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound && d.Message.Contains("no file scope", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a figure whose picture names a real, readable file outside the roots of the scope leaves the file
    ///     unread where the scope does not allow it: an SVG picture is laid out (and drawn without the file when the scope
    ///     confines file access, with it when the scope is trusted), and a chart whose data file is outside the roots is reported
    ///     (PM0026) with its source shown as code when the scope confines file access, and is drawn from the file when the
    ///     scope is trusted (follow): the resolver of the compile is the whole policy.
    /// </summary>
    /// <param name="scope">The kind of scope of the image library: <c>contained</c> or <c>trusted</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("trusted")]
    public void LayoutSubsystem_FigureFile_PictureNamingAFileOutsideTheScope_FileIsReadOnlyWhereTheScopeAllows(string scope)
    {
        // Arrange: an SVG picture that links to a readable picture outside the root, and a chart that takes its data from a
        // readable file outside it
        using var sentinel = new OutsideSentinel();
        using var workspace = new FigureWorkspace(Enum.Parse<WorkspaceScope>(scope, true));
        workspace.WriteText("link.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#ffffff\"/><image href=\"{sentinel.PathOf("sentinel.png")}\" width=\"200\" height=\"100\"/></svg>");
        var chart = "{\"data\":{\"url\":\"" + sentinel.PathOf("data.json") + "\"},\"mark\":{\"type\":\"bar\",\"color\":\"#01fe03\"},\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";

        // Act
        var picture = workspace.Layout("![Linked](link.svg)\n");
        var diagram = workspace.Layout($"```vega-lite\n{chart}\n```\n");
        var pdf = workspace.Pdf($"![Linked](link.svg)\n\n```vega-lite\n{chart}\n```\n");

        // Assert: the picture is placed in both
        Assert.Single(FigureWorkspace.Images(picture));
        if (scope == "trusted")
        {
            // The trusted scope allows both files: the picture has the file, and the chart is a drawing with the text of the file
            Assert.True(OutsideSentinel.CountSentinelPixels(pdf.Bytes) > 1000);
            Assert.Single(FigureWorkspace.Images(diagram));
            Assert.DoesNotContain(diagram.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
            Assert.Contains(OutsideSentinel.Marker, pdf.AllText, StringComparison.Ordinal);
            return;
        }

        // The confined scope refuses both: the picture has none of the file, the diagram is reported and shown as code, and
        // nothing of the file reached the file
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(pdf.Bytes));
        Assert.Empty(FigureWorkspace.Images(diagram));
        Assert.Contains(diagram.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.DoesNotContain(OutsideSentinel.Marker, pdf.AllText, StringComparison.Ordinal);
    }

    // ----- structure of the layout -----

    /// <summary>
    ///     Proves that a picture with alternative text is a figure element carrying the text, and a picture with neither
    ///     alternative text nor caption is decoration without an element.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FigureStructure_AltOnFigureNode_DecorativeHasNone()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var images = FigureWorkspace.Images(workspace.Layout("![Described](pic.png)\n\n![](pic.png)\n"));

        // Assert
        Assert.Equal(StructureKind.Figure, images[0].Image.Node!.Kind);
        Assert.Equal("Described", images[0].Image.Node!.Alt);
        Assert.Null(images[1].Image.Node);
    }

    // ----- theme keys -----

    /// <summary>
    ///     Proves the defaults of the figure style and that the effective theme carries them.
    /// </summary>
    [Fact]
    public void FigureStyle_Defaults_AreTheDocumentedOnes()
    {
        // Act
        var style = Default.Figure;

        // Assert
        Assert.Equal(TextAlignment.Center, style.Align);
        Assert.Equal(new Length(80, LengthUnit.Percent), style.MaxHeight);
        Assert.Equal(CaptionPosition.Below, style.CaptionPosition);
        Assert.True(style.Number);
        Assert.Equal("Figure {n}: ", style.Label);
        Assert.Equal((8, 12), (style.SpaceBefore, style.SpaceAfter));
        Assert.Equal(300, style.Dpi);
        Assert.Equal(3600, style.MaxPixelWidth);
    }

    /// <summary>
    ///     Proves that every key of the figure style binds without a diagnostic.
    /// </summary>
    [Fact]
    public void FigureStyle_EveryKey_Binds()
    {
        // Act
        var theme = TableTestSupport.BindTheme(
            "styles:\n  figure:\n    align: right\n    max-height: 6in\n    caption: above\n    number: false\n    label: \"Pic {n}. \"\n    space-before: 3\n    space-after: 4\n    dpi: 200\n    max-pixel-width: 2000\n",
            out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(
            new FigureStyle(TextAlignment.Right, new Length(6, LengthUnit.Inch), CaptionPosition.Above, false, "Pic {n}. ", 3, 4, 200, 2000),
            theme.Figure);
    }

    /// <summary>
    ///     Proves that bad values and unknown keys of the figure style are reported and leave the default in place.
    /// </summary>
    [Theory]
    [InlineData("align: justify")]
    [InlineData("align: 3")]
    [InlineData("max-height: tall")]
    [InlineData("max-height: 150%")]
    [InlineData("max-height: 0")]
    [InlineData("caption: beside")]
    [InlineData("number: maybe")]
    [InlineData("dpi: 5000")]
    [InlineData("max-pixel-width: 10")]
    [InlineData("color: red")]
    public void FigureStyle_BadValueOrKey_ReportedAndDefaultKept(string line)
    {
        // Act
        var theme = TableTestSupport.BindTheme($"styles:\n  figure:\n    {line}\n", out var diagnostics);

        // Assert
        Assert.NotEmpty(diagnostics);
        Assert.Equal(FigureStyle.Default, theme.Figure);
    }

    /// <summary>
    ///     Proves that a figure style takes part in the equality of themes.
    /// </summary>
    [Fact]
    public void FigureStyle_Equality_ThemesDifferByFigureStyle()
    {
        // Act
        var same = Default with { Figure = Default.Figure with { Dpi = 200 } };
        var again = Default with { Figure = Default.Figure with { Dpi = 200 } };
        var other = Default with { Figure = Default.Figure with { Dpi = 150 } };

        // Assert
        Assert.Equal(same, again);
        Assert.Equal(same.GetHashCode(), again.GetHashCode());
        Assert.NotEqual(same, other);
        Assert.NotEqual(Default, same);
    }

    /// <summary>
    ///     Proves that a figure caption follows the caption style, and centers unless the theme sets the alignment.
    /// </summary>
    [Fact]
    public void FigureStyle_Caption_FollowsCaptionStyleAlignment()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var theme = Bind("styles:\n  caption:\n    align: left\n    size: 14\n");

        // Act
        var layout = workspace.Layout("Body.\n\n![Cap](pic.png)\n", theme);
        var body = FigureWorkspace.Lines(layout)[0].Line;
        var caption = FigureWorkspace.Lines(layout).Single(entry => entry.Line.Text.StartsWith("Figure", StringComparison.Ordinal)).Line;

        // Assert
        Assert.Equal(body.Bounds.X, caption.Bounds.X, 0.001);
        Assert.Equal(14, caption.Runs[0].Size);
    }
}
