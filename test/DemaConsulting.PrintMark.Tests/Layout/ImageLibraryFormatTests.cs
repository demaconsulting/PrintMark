using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the image library with every kind of picture that CanvasNet draws (a PDF page, a PowerPoint slide, a Visio
///     page in a <c>.vsdx</c> or a <c>.vsdm</c> file, an OpenSCAD model, a MathML equation, a chart, and an SVG
///     composition with linked files): under every way of giving the library its files, with the fragment of the address
///     (<c>file.pdf#page=2</c>) and with the attributes that follow the image (<c>{page=2}</c>), at the natural size and at
///     the placed size, and with the files that a picture links outside the roots, which are never read.
/// </summary>
public class ImageLibraryFormatTests
{
    private static readonly FigureStyle Style = FigureStyle.Default;

    /// <summary>
    ///     Gets the ways of giving the library its files that provide every file.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope" };

    /// <summary>
    ///     Gets each kind of picture that is pixels by nature, as the file name, the width and the height at the natural size
    ///     (0 when only the picture itself can tell), under each way of giving the library its files.
    /// </summary>
    public static TheoryData<string, int, int, string> PixelKinds
    {
        get
        {
            var data = new TheoryData<string, int, int, string>();
            foreach (var mode in new[] { "trusted", "within", "block", "memory", "memory-over-scope" })
            {
                data.Add("spec.pdf", TestFormats.PdfWidth, TestFormats.PdfHeight, mode);
                data.Add("deck.pptx", TestFormats.SlideWidth, TestFormats.SlideHeight, mode);
                data.Add("draw.vsdx", 384, 288, mode);
                data.Add("macro.vsdm", 384, 288, mode);
                data.Add("model.scad", 0, 0, mode);
            }

            return data;
        }
    }

    /// <summary>
    ///     Gets the Visio pages that each form of the fragment and the attributes chooses, with the size of that page.
    /// </summary>
    public static TheoryData<string?, string?, int, int> VisioPages => new()
    {
        { null, null, 384, 288 },
        { "page=1", null, 384, 288 },
        { "page=2", null, 288, 384 },
        { "#page=2", null, 288, 384 },
        { null, "page=2", 288, 384 },
        { "page=1", "page=2", 384, 288 },
        { "page=2", "page=1", 288, 384 }
    };

    private static PictureRef File(string path, string? fragment = null, string? options = null) =>
        new(path, null, ExtensionOf(path), null, null, null, fragment, OptionsOf(options));

    private static PictureRef Inline(string text, string extension, string? options = null) =>
        new(null, text, extension, null, null, null, null, OptionsOf(options));

    private static string ExtensionOf(string path) =>
        path.EndsWith(".vl.json", StringComparison.Ordinal) ? ".vl.json" : System.IO.Path.GetExtension(path).ToLowerInvariant();

    private static List<KeyValuePair<string, string>>? OptionsOf(string? options) =>
        options?.Split('&').Select(pair => pair.Split('=', 2)).Select(pair => new KeyValuePair<string, string>(pair[0], pair[1])).ToList();

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static Scope ScopeOf(string kind, string folder)
    {
        if (kind == "trusted")
        {
            return Scope.Trusted(folder);
        }

        return Scope.Contained(folder, [folder], kind == "block" ? LinkMode.Block : LinkMode.Within);
    }

    private static bool Get(ImageLibrary library, PictureRef source, double? width, out Picture picture, out PictureProblem problem) =>
        library.TryGetPicture(source, "doc.md", width, Style, FontLibrary.Default, out picture, out problem);

    private static void Provide(string mode, ScratchDirectory folder, MemoryResources memory, string name, byte[] bytes)
    {
        if (mode == "memory")
        {
            memory.Add(name, bytes);
        }
        else
        {
            folder.Write(name, bytes);
        }
    }

    /// <summary>
    ///     Makes a library that holds the files in the way of the mode, and the things to dispose when the test is done.
    /// </summary>
    private static (ImageLibrary Library, IDisposable Owner) Library(string mode, params (string Name, byte[] Bytes)[] files)
    {
        var folder = ScratchDirectory.Create("printmark_test_");
        var memory = new MemoryResources();
        foreach (var (name, bytes) in files)
        {
            Provide(mode, folder, memory, name, bytes);
        }

        Scope? scope = mode switch
        {
            "trusted" => Scope.Trusted(folder.Path),
            "within" => Scope.Contained(folder.Path, [folder.Path], LinkMode.Within),
            "block" => Scope.Contained(folder.Path, [folder.Path], LinkMode.Block),
            "memory-over-scope" => Scope.Contained(folder.Path, [folder.Path], LinkMode.Within),
            _ => null
        };
        IResourceResolver resolver = mode switch
        {
            "memory" => memory,
            "memory-over-scope" => new MemoryResources().Overlay(scope!),
            _ => scope!
        };
        return (new ImageLibrary(resolver, []), new Owner(folder, scope));
    }

    private static (ImageLibrary Library, IDisposable Owner) Standard(string mode) => Library(
        mode,
        ("spec.pdf", TestFormats.Pdf()),
        ("deck.pptx", TestFormats.Pptx()),
        ("draw.vsdx", TestFormats.Vsdx()),
        ("macro.vsdm", TestFormats.Vsdx()),
        ("model.scad", Bytes(TestFormats.Scad())));

    // ----- every kind, under every way of giving the library its files -----

    /// <summary>
    ///     Proves that each kind that is pixels by nature is drawn as an image of the PDF file at its natural size, with no
    ///     reason to report (no vector drawing was lost), and no problem, under every way of giving the library its files.
    /// </summary>
    /// <param name="name">The name of the file.</param>
    /// <param name="width">The expected natural width, or 0 when it is not fixed.</param>
    /// <param name="height">The expected natural height, or 0 when it is not fixed.</param>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(PixelKinds))]
    public void ImageLibrary_TryGetPicture_PixelKind_PixelsWithoutReasonUnderEveryFileAccess(string name, int width, int height, string mode)
    {
        // Arrange
        var (library, owner) = Standard(mode);
        using (owner)
        {
            // Act
            var found = Get(library, File(name), null, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.NotNull(picture.Image);
            Assert.Null(picture.Drawing);
            Assert.Null(picture.FallbackReason);
            Assert.Empty(picture.Problems);
            Assert.True(picture.IsVector, "a page, slide, or model can be drawn again at another resolution");
            if (width > 0)
            {
                Assert.Equal((width, height), (picture.PixelWidth, picture.PixelHeight));
            }
            else
            {
                Assert.True(picture.PixelWidth > 0 && picture.PixelHeight > 0);
            }
        }
    }

    /// <summary>
    ///     Proves that a page is drawn again at the resolution that fits the size it is placed at: the pixel width is the one
    ///     that the figure style gives for the placed width, with the proportions of the page.
    /// </summary>
    /// <param name="name">The name of the file.</param>
    [Theory]
    [InlineData("spec.pdf")]
    [InlineData("deck.pptx")]
    [InlineData("draw.vsdx")]
    public void ImageLibrary_TryGetPicture_PixelKind_PlacedWidth_DrawnAtThePlacedResolution(string name)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            Assert.True(Get(library, File(name), null, out var natural, out _));
            var expected = ImageLibrary.TargetWidth(natural, 288, Style);

            // Act
            var found = Get(library, File(name), 288, out var placed, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Equal(expected, placed.PixelWidth);
            Assert.True(Math.Abs((placed.PixelWidth * (double)natural.PixelHeight / natural.PixelWidth) - placed.PixelHeight) <= 1);
            Assert.NotEqual(natural.PixelWidth, placed.PixelWidth);
            Assert.Null(placed.FallbackReason);
        }
    }

    /// <summary>
    ///     Proves that a page placed far wider than the limits allow is drawn no wider than 8192 pixels and with no more than
    ///     16 million pixels in all.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PixelKind_PlacedVeryWide_HonorsThePixelLimits()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File("spec.pdf"), 1_000_000, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.True(picture.PixelWidth <= 8192, $"{picture.PixelWidth} pixels wide");
            Assert.True((long)picture.PixelWidth * picture.PixelHeight <= ImageLibrary.MaxVectorPixels + picture.PixelWidth, $"{picture.PixelWidth}x{picture.PixelHeight}");
        }
    }

    /// <summary>
    ///     Proves that a library with no files tells that a page cannot be read, as it does for any other picture.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PdfWithoutAResolver_NotFound()
    {
        // Act
        var found = Get(ImageLibrary.None, File("spec.pdf", "page=1"), null, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
    }

    // ----- the fragment and the attributes -----

    /// <summary>
    ///     Proves that the fragment of the address and the attributes that follow the image choose the page of a Visio drawing
    ///     in the same way, that the fragment wins when both name the page, and that no fragment is the first page.
    /// </summary>
    /// <param name="fragment">The fragment, with or without the leading <c>#</c>.</param>
    /// <param name="options">The attributes as <c>name=value</c> pairs joined by <c>&amp;</c>.</param>
    /// <param name="width">The expected width of the page.</param>
    /// <param name="height">The expected height of the page.</param>
    [Theory]
    [MemberData(nameof(VisioPages))]
    public void ImageLibrary_TryGetPicture_Visio_FragmentAndAttributes_ChooseThePage(string? fragment, string? options, int width, int height)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File("draw.vsdx", fragment, options), null, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Equal((width, height), (picture.PixelWidth, picture.PixelHeight));
            Assert.Empty(picture.Problems);
        }
    }

    /// <summary>
    ///     Proves that two pages of the same file are two pictures, each remembered under its own fragment, and that asking
    ///     for either again gives the same picture.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SameFileTwoPages_TwoPictures()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            Assert.True(Get(library, File("draw.vsdx", "page=1"), null, out var one, out _));
            Assert.True(Get(library, File("draw.vsdx", "page=2"), null, out var two, out _));
            Assert.True(Get(library, File("draw.vsdx", "page=2"), null, out var twoAgain, out _));

            // Assert
            Assert.Equal(384, one.PixelWidth);
            Assert.Equal(288, two.PixelWidth);
            Assert.Same(two.Image, twoAgain.Image);
        }
    }

    /// <summary>
    ///     Proves that a slide of a presentation is chosen with <c>slide=</c>, and that a slide that the file lacks is a
    ///     problem (PM0025) that says so, as is a page that a PDF file lacks.
    /// </summary>
    /// <param name="name">The name of the file.</param>
    /// <param name="fragment">The fragment that names a page or slide that does not exist.</param>
    [Theory]
    [InlineData("deck.pptx", "slide=3")]
    [InlineData("spec.pdf", "page=9")]
    [InlineData("draw.vsdx", "page=3")]
    public void ImageLibrary_TryGetPicture_PageOrSlideOutOfRange_IsPM0025(string name, string fragment)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File(name, fragment), null, out _, out var problem);

            // Assert
            Assert.False(found);
            Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
            Assert.Contains("does not exist", problem.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the second slide of a presentation is accepted.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Pptx_SecondSlide_Accepted()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File("deck.pptx", "slide=2"), null, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Equal(TestFormats.SlideWidth, picture.PixelWidth);
            Assert.Empty(picture.Problems);
        }
    }

    /// <summary>
    ///     Proves that a value of the fragment that cannot be used (a page that is not a number, a view that does not exist)
    ///     is a problem (PM0025) with the picture that was asked for, worded for a picture and not for a diagram.
    /// </summary>
    /// <param name="name">The name of the file.</param>
    /// <param name="fragment">The fragment.</param>
    [Theory]
    [InlineData("spec.pdf", "page=abc")]
    [InlineData("spec.pdf", "page=0")]
    [InlineData("model.scad", "view=sideways")]
    public void ImageLibrary_TryGetPicture_InvalidFragment_IsPM0025(string name, string fragment)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File(name, fragment), null, out _, out var problem);

            // Assert
            Assert.False(found);
            Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
            Assert.StartsWith("The picture cannot be drawn", problem.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a parameter that the format does not use is a warning of the picture (PM0044, so an error in a strict
    ///     project) and the picture is still drawn, for a page and a model.
    /// </summary>
    /// <param name="name">The name of the file.</param>
    /// <param name="fragment">The fragment.</param>
    [Theory]
    [InlineData("spec.pdf", "page=1&bogus=2")]
    [InlineData("model.scad", "bogus=2")]
    public void ImageLibrary_TryGetPicture_UnknownParameter_WarningAndStillDrawn(string name, string fragment)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File(name, fragment), null, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            var warning = Assert.Single(picture.Problems);
            Assert.Equal(DiagnosticCodes.PictureOptionIgnored, warning.Code);
            Assert.Contains("bogus", warning.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the views of a model are chosen with the fragment and with the attribute, and are two pictures.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Scad_ViewByFragmentAndAttribute_Accepted()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var byFragment = Get(library, File("model.scad", "view=front"), null, out var front, out var problem1);
            var byAttribute = Get(library, File("model.scad", null, "view=front"), null, out var again, out var problem2);
            var other = Get(library, File("model.scad", "view=top"), null, out var top, out var problem3);

            // Assert
            Assert.True(byFragment, problem1?.Message);
            Assert.True(byAttribute, problem2?.Message);
            Assert.True(other, problem3?.Message);
            Assert.Empty(front.Problems);
            Assert.Equal(front.PixelWidth, again.PixelWidth);
            Assert.NotSame(front.Image, top.Image);
        }
    }

    /// <summary>
    ///     Proves that an equation (MathML) is a vector drawing with the fragment that chooses display or inline, and no
    ///     reason to report.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_MathMl_DisplayFragment_VectorDrawing()
    {
        // Arrange
        var (library, owner) = Library("memory", ("eq.mml", Bytes("<math><mfrac><mi>a</mi><mi>b</mi></mfrac></math>")));
        using (owner)
        {
            // Act
            var found = Get(library, File("eq.mml", "display=block"), 200, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.NotNull(picture.Drawing);
            Assert.Null(picture.FallbackReason);
            Assert.Empty(picture.Problems);
        }
    }

    /// <summary>
    ///     Proves that a chart and a diagram written inline keep the attributes of the fence that CanvasNet reads (the theme of
    ///     a Mermaid diagram), and that the attributes are part of what the picture is cached under.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_AttributesAreReadAndPartOfTheKey()
    {
        // Arrange
        var images = new ImageLibrary(null, []);
        const string flow = "flowchart LR\n  A[Start] --> B[End]\n";

        // Act
        var plain = Get(images, Inline(flow, ".mmd"), null, out var plainPicture, out var plainProblem);
        var dark = Get(images, Inline(flow, ".mmd", "theme=dark"), null, out var darkPicture, out var darkProblem);

        // Assert
        Assert.True(plain, plainProblem?.Message);
        Assert.True(dark, darkProblem?.Message);
        Assert.NotSame(plainPicture, darkPicture);
        Assert.NotEmpty(plainPicture.Drawing!.Ops);
        Assert.Empty(darkPicture.Problems);
    }

    // ----- compositions and the files that a picture links -----

    /// <summary>
    ///     Proves that an SVG composition whose links are inside the roots reads each linked page through the resolver: a page
    ///     of a PDF file is embedded as an image, so the composition is a vector drawing that holds that image, and no link is
    ///     reported as refused.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_Composition_LinkedPdfPage_ReadThroughTheResolver(string mode)
    {
        // Arrange
        const string composition = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"260\" height=\"100\" viewBox=\"0 0 260 100\"><rect width=\"260\" height=\"100\" fill=\"#eeeeee\"/><image href=\"spec.pdf#page=2\" x=\"5\" y=\"2\" width=\"144\" height=\"96\"/></svg>";
        var (library, owner) = Library(mode, ("comp.svg", Bytes(composition)), ("spec.pdf", TestFormats.Pdf()));
        using (owner)
        {
            // Act
            var found = Get(library, File("comp.svg"), 195, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Null(picture.Image);
            Assert.NotNull(picture.Drawing);
            Assert.Null(picture.FallbackReason);
            Assert.Single(picture.Drawing.Ops.OfType<VectorImage>());
            Assert.Empty(picture.Problems);
        }
    }

    /// <summary>
    ///     Proves that an SVG file that uses a style sheet, a clip path, <c>use</c>, gradients, and embedded images is one vector
    ///     drawing (no pixels, no reason, no problem) under every way of giving the library its files, with a gradient that
    ///     fills a shape, a clip, and an image for each embedded picture.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_SvgWithStyleClipUseGradientAndImages_EveryFileAccess_IsADrawing(string mode)
    {
        // Arrange
        var (library, owner) = Library(mode, ("features.svg", Bytes(PrintMarkCompilerSvgFeatureTests.Features)));
        using (owner)
        {
            // Act
            var found = Get(library, File("features.svg"), 300, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Null(picture.Image);
            Assert.Null(picture.FallbackReason);
            Assert.Empty(picture.Problems);
            Assert.NotNull(picture.Drawing);
            var ops = picture.Drawing.Ops;
            Assert.Equal(2, ops.OfType<VectorPath>().Count(path => path.FillGradient is not null));
            Assert.Contains(ops, op => op is VectorClipStart);
            Assert.Equal(3, ops.OfType<VectorImage>().Count());
            Assert.Contains(ops, op => op is VectorText { Text: "Styled gradient picture" });
        }
    }

    /// <summary>
    ///     Proves that an SVG composition that links a PNG file and a page of a PDF file reads both through the resolver, under
    ///     every way of giving the library its files, and is a vector drawing that holds two images.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_Composition_LinkedPngAndPdfPage_DrawingWithTwoImages(string mode)
    {
        // Arrange
        const string composition = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"420\" height=\"160\" viewBox=\"0 0 420 160\"><rect width=\"420\" height=\"160\" fill=\"#eeeeee\"/><image href=\"spec.pdf#page=2\" x=\"5\" y=\"2\" width=\"144\" height=\"96\"/><image href=\"photo.png\" x=\"200\" y=\"10\" width=\"200\" height=\"100\"/></svg>";
        var (library, owner) = Library(mode, ("comp.svg", Bytes(composition)), ("spec.pdf", TestFormats.Pdf()), ("photo.png", TestImages.Png(40, 20)));
        using (owner)
        {
            // Act
            var found = Get(library, File("comp.svg"), 300, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Null(picture.FallbackReason);
            Assert.Empty(picture.Problems);
            Assert.NotNull(picture.Drawing);
            Assert.Equal(2, picture.Drawing.Ops.OfType<VectorImage>().Count());
        }
    }

    /// <summary>
    ///     Proves that an SVG composition that links a page, a slide, or a Visio page outside the roots never gets the file
    ///     read, under a scope that confines file access: the link is refused (PM0024 with the reason), nothing outside the
    ///     roots is opened, and a trusted scope, which allows the file, reads it.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>within</c>, <c>block</c>, or <c>trusted</c>.</param>
    /// <param name="file">The file outside the roots.</param>
    /// <param name="way">How the file is named: <c>absolute</c>, <c>file-uri</c>, or <c>parent</c>.</param>
    [Theory]
    [InlineData("within", "sentinel.pdf", "absolute")]
    [InlineData("within", "sentinel.pdf", "parent")]
    [InlineData("within", "sentinel.pdf", "file-uri")]
    [InlineData("within", "sentinel.pptx", "parent")]
    [InlineData("within", "sentinel.vsdx", "parent")]
    [InlineData("block", "sentinel.pdf", "absolute")]
    [InlineData("block", "sentinel.pdf", "parent")]
    [InlineData("block", "sentinel.pptx", "absolute")]
    [InlineData("block", "sentinel.vsdx", "parent")]
    [InlineData("trusted", "sentinel.pdf", "parent")]
    public void ImageLibrary_TryGetPicture_Composition_LinkOutsideTheRoots_NeverReadWhenConfined(string scope, string file, string way)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var root = ScratchDirectory.Create("printmark_test_");
        var link = sentinel.Reference(way, file) + (file.EndsWith(".pptx", StringComparison.Ordinal) ? "#slide=1" : "#page=1");
        root.WriteText("comp.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#ffffff\"/><image href=\"{link}\" width=\"200\" height=\"100\"/></svg>");
        using var confined = ScopeOf(scope, root.Path);
        var recording = confined.Recording();
        var library = new ImageLibrary(recording, []);

        // Act
        var found = Get(library, File("comp.svg"), 150, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        var opened = recording.Accesses.Where(access => access.Decision.IsAllowed && access.Reference.Contains("sentinel", StringComparison.Ordinal)).ToList();
        if (scope == "trusted")
        {
            Assert.NotEmpty(opened);
            Assert.Empty(picture.Problems);
            return;
        }

        Assert.Empty(opened);
        Assert.Contains(recording.Accesses, access => !access.Decision.IsAllowed && access.Reference.Contains("sentinel", StringComparison.Ordinal));
        var refused = Assert.Single(picture.Problems);
        Assert.Equal(DiagnosticCodes.ImageNotFound, refused.Code);
        Assert.Contains("links cannot be used", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a model that includes a file outside the roots never gets it read, under a scope that confines file
    ///     access, and that the model of a trusted scope does read it (the control).
    /// </summary>
    /// <param name="scope">The kind of scope: <c>within</c>, <c>block</c>, or <c>trusted</c>.</param>
    /// <param name="way">How the file is named: <c>absolute</c> or <c>parent</c>.</param>
    [Theory]
    [InlineData("within", "absolute")]
    [InlineData("within", "parent")]
    [InlineData("block", "absolute")]
    [InlineData("block", "parent")]
    [InlineData("trusted", "parent")]
    public void ImageLibrary_TryGetPicture_ScadIncludeOutsideTheRoots_NeverReadWhenConfined(string scope, string way)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var root = ScratchDirectory.Create("printmark_test_");
        root.WriteText("model.scad", TestFormats.Scad($"include <{sentinel.Reference(way, "part.scad")}>"));
        using var confined = ScopeOf(scope, root.Path);
        var recording = confined.Recording();
        var library = new ImageLibrary(recording, []);

        // Act
        var found = Get(library, File("model.scad"), null, out var picture, out var problem);

        // Assert
        var opened = recording.Accesses.Where(access => access.Decision.IsAllowed && access.Reference.Contains("part.scad", StringComparison.Ordinal)).ToList();
        if (scope == "trusted")
        {
            Assert.True(found, problem?.Message);
            Assert.NotEmpty(opened);
            return;
        }

        Assert.Empty(opened);
        Assert.Contains(recording.Accesses, access => !access.Decision.IsAllowed && access.Reference.Contains("part.scad", StringComparison.Ordinal));
        if (found)
        {
            Assert.NotEmpty(picture.Problems);
        }
        else
        {
            Assert.Contains("confine", problem.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    ///     Owns a scratch folder and a scope until the test is done.
    /// </summary>
    private sealed class Owner(ScratchDirectory folder, Scope? scope) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose()
        {
            scope?.Dispose();
            folder.Dispose();
        }
    }
}
