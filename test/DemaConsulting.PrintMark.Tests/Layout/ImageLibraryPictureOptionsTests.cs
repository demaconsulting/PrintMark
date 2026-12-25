using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the options of a picture in the image library (<c>theme</c>, <c>scale</c>, <c>size</c>, <c>background</c>,
///     <c>param-NAME</c>, and the fragment forms of the same): that each is applied to every kind that uses it (a chart, a
///     Mermaid diagram, an equation, an SVG file, a PDF page, a model, and a PNG file), under every way of giving the library
///     its files; that the natural size follows <c>scale</c> and <c>size</c>; that a parameter that a kind does not use is a
///     PM0044 problem of the picture and a value that cannot be used is a PM0025 problem; and that two sets of options of one
///     file are two pictures.
/// </summary>
public class ImageLibraryPictureOptionsTests
{
    private static readonly FigureStyle Style = FigureStyle.Default;

    private static readonly Rgb Bar = Rgb.FromHex("#4c78a8");

    private const string Chart =
        "{\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]},"
        + "\"params\":[{\"name\":\"cutoff\",\"value\":2}],\"transform\":[{\"filter\":\"datum.b > cutoff\"}],"
        + "\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";

    private const string Flow = "graph LR; A-->B";

    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\"><rect width=\"100\" height=\"50\" fill=\"#0000ff\"/></svg>";

    /// <summary>
    ///     Gets the ways of giving the library its files that provide every file.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope" };

    private static PictureRef File(string path, string? fragment = null, string? options = null) =>
        new(path, null, ExtensionOf(path), null, null, null, fragment, OptionsOf(options));

    private static PictureRef Inline(string text, string extension, string? options = null) =>
        new(null, text, extension, null, null, null, null, OptionsOf(options));

    private static string ExtensionOf(string path) =>
        path.EndsWith(".vl.json", StringComparison.Ordinal) ? ".vl.json" : System.IO.Path.GetExtension(path).ToLowerInvariant();

    private static List<KeyValuePair<string, string>>? OptionsOf(string? options) =>
        options?.Split('&').Select(pair => pair.Split('=', 2)).Select(pair => new KeyValuePair<string, string>(pair[0], pair[1])).ToList();

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static bool Get(ImageLibrary library, PictureRef source, double? width, out Picture picture, out PictureProblem problem) =>
        library.TryGetPicture(source, "doc.md", width, Style, FontLibrary.Default, out picture, out problem);

    private static Picture Draw(ImageLibrary library, PictureRef source, double? width = null)
    {
        Assert.True(Get(library, source, width, out var picture, out var problem), problem?.Message);
        return picture;
    }

    private static int Bars(Picture picture) => picture.Drawing!.Ops.OfType<VectorPath>().Count(path => path.Fill == Bar);

    /// <summary>
    ///     Makes a library that holds the files in the way of the mode, and the things to dispose when the test is done.
    /// </summary>
    private static (ImageLibrary Library, IDisposable Owner) Library(string mode, params (string Name, byte[] Bytes)[] files)
    {
        var folder = ScratchDirectory.Create("printmark_test_");
        var memory = new MemoryResources();
        foreach (var (name, bytes) in files)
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
        ("f.vl.json", Bytes(Chart)),
        ("d.mmd", Bytes(Flow)),
        ("e.svg", Bytes(Svg)),
        ("eq.mml", Bytes("<math><mfrac><mi>a</mi><mi>b</mi></mfrac></math>")),
        ("spec.pdf", TestFormats.Pdf()),
        ("model.scad", Bytes(TestFormats.Scad())),
        ("photo.png", TestImages.Png(40, 20)),
        ("alpha.png", TestImages.PngWithAlpha(40, 20)));

    // ----- the chart parameter and the theme of the issue -----

    /// <summary>
    ///     Proves the repro of the issue: a chart with a parameter draws both bars, and one bar with <c>param-cutoff=4</c> (as an
    ///     attribute and as the fragment <c>#param.cutoff=4</c>), with no problem, under every way of giving the library its
    ///     files.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_ChartParameter_ChangesTheDrawingUnderEveryFileAccess(string mode)
    {
        // Arrange
        var (library, owner) = Standard(mode);
        using (owner)
        {
            // Act
            var both = Draw(library, File("f.vl.json"));
            var byAttribute = Draw(library, File("f.vl.json", null, "param-cutoff=4"));
            var byFragment = Draw(library, File("f.vl.json", "param.cutoff=4"));

            // Assert
            Assert.Equal(2, Bars(both));
            Assert.Equal(1, Bars(byAttribute));
            Assert.Equal(1, Bars(byFragment));
            Assert.All([both, byAttribute, byFragment], picture => Assert.Empty(picture.Problems));
            Assert.All([both, byAttribute, byFragment], picture => Assert.Null(picture.FallbackReason));
        }
    }

    /// <summary>
    ///     Proves that the theme of a Mermaid diagram is applied (the colors differ) as an attribute and as the fragment
    ///     <c>#theme=dark</c>, which draw the same, under every way of giving the library its files.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_MermaidTheme_ChangesTheColorsUnderEveryFileAccess(string mode)
    {
        // Arrange
        var (library, owner) = Standard(mode);
        using (owner)
        {
            // Act
            var plain = Draw(library, File("d.mmd"));
            var byAttribute = Draw(library, File("d.mmd", null, "theme=dark"));
            var byFragment = Draw(library, File("d.mmd", "theme=dark"));

            // Assert
            static HashSet<Rgb?> Colors(Picture picture) => [.. picture.Drawing!.Ops.OfType<VectorPath>().SelectMany(path => new[] { path.Fill, path.Stroke })];
            Assert.False(Colors(plain).SetEquals(Colors(byAttribute)));
            Assert.True(Colors(byFragment).SetEquals(Colors(byAttribute)));
            Assert.All([plain, byAttribute, byFragment], picture => Assert.Empty(picture.Problems));
        }
    }

    /// <summary>
    ///     Proves that a value that is not a theme of Mermaid is a problem of the picture (PM0025).
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_MermaidThemeThatDoesNotExist_IsPM0025()
    {
        // Act
        var found = Get(new ImageLibrary(null, []), Inline(Flow, ".mmd", "theme=bogus"), null, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Contains("theme", problem.Message, StringComparison.Ordinal);
    }

    // ----- scale, size, and background -----

    /// <summary>
    ///     Proves that <c>scale</c> changes the natural size (so that the layout uses it) of every kind of picture that is drawn
    ///     by CanvasNet, the same for the attribute of a chart, a diagram, an equation, an SVG file, a PDF page, and a model, a
    ///     PNG file, and under every way of giving the library its files.
    /// </summary>
    /// <param name="name">The file.</param>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [InlineData("f.vl.json", "trusted")]
    [InlineData("d.mmd", "trusted")]
    [InlineData("d.mmd", "within")]
    [InlineData("d.mmd", "block")]
    [InlineData("d.mmd", "memory")]
    [InlineData("d.mmd", "memory-over-scope")]
    [InlineData("e.svg", "trusted")]
    [InlineData("e.svg", "within")]
    [InlineData("e.svg", "block")]
    [InlineData("e.svg", "memory")]
    [InlineData("e.svg", "memory-over-scope")]
    [InlineData("spec.pdf", "trusted")]
    [InlineData("spec.pdf", "within")]
    [InlineData("spec.pdf", "block")]
    [InlineData("spec.pdf", "memory")]
    [InlineData("spec.pdf", "memory-over-scope")]
    [InlineData("model.scad", "memory")]
    [InlineData("photo.png", "trusted")]
    [InlineData("photo.png", "within")]
    [InlineData("photo.png", "block")]
    [InlineData("photo.png", "memory")]
    [InlineData("photo.png", "memory-over-scope")]
    public void ImageLibrary_TryGetPicture_Scale_ChangesTheNaturalSizeOfEveryKind(string name, string mode)
    {
        // Arrange
        var (library, owner) = Standard(mode);
        using (owner)
        {
            // Act
            var natural = Draw(library, File(name));
            var half = Draw(library, File(name, null, "scale=0.5"));
            var twice = Draw(library, File(name, "", "scale=2"));

            // Assert
            Assert.InRange(half.PixelWidth, (natural.PixelWidth / 2) - 1, (natural.PixelWidth / 2) + 1);
            Assert.InRange(half.PixelHeight, (natural.PixelHeight / 2) - 1, (natural.PixelHeight / 2) + 1);
            Assert.InRange(twice.PixelWidth, (natural.PixelWidth * 2) - 1, (natural.PixelWidth * 2) + 1);
            Assert.All([natural, half, twice], picture => Assert.Empty(picture.Problems));
            Assert.Equal(natural.Drawing is null, half.Drawing is null);
        }
    }

    /// <summary>
    ///     Proves that <c>scale</c> makes an equation smaller or larger (the drawing of an equation is made at the scaled size,
    ///     so the size does not follow the factor exactly).
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_MathMl_Scale_ChangesTheNaturalSize()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var natural = Draw(library, File("eq.mml"));
            var half = Draw(library, File("eq.mml", null, "scale=0.5"));
            var twice = Draw(library, File("eq.mml", null, "scale=2"));

            // Assert
            Assert.True(half.PixelWidth < natural.PixelWidth && natural.PixelWidth < twice.PixelWidth, $"{half.PixelWidth} {natural.PixelWidth} {twice.PixelWidth}");
            Assert.NotNull(half.Drawing);
        }
    }

    /// <summary>
    ///     Proves that <c>size</c> is the natural size, in pixels, of a diagram, a chart, an equation, an SVG file, a PDF page,
    ///     a model, and a PNG file, under every way of giving the library its files.
    /// </summary>
    /// <param name="name">The file.</param>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [InlineData("f.vl.json", "trusted")]
    [InlineData("d.mmd", "within")]
    [InlineData("d.mmd", "block")]
    [InlineData("d.mmd", "memory")]
    [InlineData("d.mmd", "memory-over-scope")]
    [InlineData("eq.mml", "memory")]
    [InlineData("e.svg", "trusted")]
    [InlineData("e.svg", "within")]
    [InlineData("e.svg", "block")]
    [InlineData("e.svg", "memory")]
    [InlineData("e.svg", "memory-over-scope")]
    [InlineData("spec.pdf", "within")]
    [InlineData("spec.pdf", "memory")]
    [InlineData("model.scad", "memory")]
    [InlineData("photo.png", "trusted")]
    [InlineData("photo.png", "memory")]
    public void ImageLibrary_TryGetPicture_Size_IsTheNaturalSizeOfEveryKind(string name, string mode)
    {
        // Arrange
        var (library, owner) = Standard(mode);
        using (owner)
        {
            // Act
            var picture = Draw(library, File(name, null, "size=200x100"));

            // Assert
            Assert.Equal((200, 100), (picture.PixelWidth, picture.PixelHeight));
            Assert.Empty(picture.Problems);
        }
    }

    /// <summary>
    ///     Proves that a picture with <c>scale</c> or <c>size</c> that is placed at another width is drawn again without a
    ///     conflict (CanvasNet refuses a width together with either), at the width that the figure style gives, and that the
    ///     box of <c>size</c> keeps its proportions.
    /// </summary>
    /// <param name="options">The options of the picture.</param>
    /// <param name="ratio">The expected width over height of the picture that is drawn again.</param>
    [Theory]
    [InlineData("scale=0.5", 0)]
    [InlineData("size=200x100", 2.0)]
    [InlineData("size=100x200", 0.5)]
    [InlineData("scale=2&background=red", 0)]
    public void ImageLibrary_TryGetPicture_PixelKindWithScaleOrSize_DrawnAgainAtThePlacedWidth(string options, double ratio)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            var natural = Draw(library, File("spec.pdf", null, options));

            // Act
            var placed = Draw(library, File("spec.pdf", null, options), 288);

            // Assert
            Assert.Equal(ImageLibrary.TargetWidth(natural, 288, Style), placed.PixelWidth);
            Assert.NotEqual(natural.PixelWidth, placed.PixelWidth);
            Assert.Empty(placed.Problems);
            var expected = ratio > 0 ? ratio : natural.PixelWidth / (double)natural.PixelHeight;
            Assert.InRange(placed.PixelWidth / (double)placed.PixelHeight, expected * 0.98, expected * 1.02);
        }
    }

    /// <summary>
    ///     Proves that <c>background</c> is painted behind a vector drawing as the first thing drawn, for an SVG file (which
    ///     CanvasNet does not paint) and for a Mermaid diagram (which it does), under every way of giving the library its
    ///     files, that a color with an alpha part keeps it, and that <c>transparent</c> paints nothing.
    /// </summary>
    /// <param name="name">The file.</param>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [InlineData("e.svg", "trusted")]
    [InlineData("e.svg", "within")]
    [InlineData("e.svg", "block")]
    [InlineData("e.svg", "memory")]
    [InlineData("e.svg", "memory-over-scope")]
    [InlineData("d.mmd", "trusted")]
    [InlineData("d.mmd", "memory")]
    [InlineData("f.vl.json", "memory")]
    [InlineData("eq.mml", "memory")]
    public void ImageLibrary_TryGetPicture_Background_IsPaintedBehindTheVectorDrawing(string name, string mode)
    {
        // Arrange
        var (library, owner) = Standard(mode);
        using (owner)
        {
            // Act
            var red = Draw(library, File(name, null, "background=red"));
            var translucent = Draw(library, File(name, null, "background=#00ff0080"));
            var transparent = Draw(library, File(name, null, "background=transparent"));
            var plain = Draw(library, File(name));

            // Assert
            var first = Assert.IsType<VectorPath>(red.Drawing!.Ops[0]);
            Assert.Equal(new Rgb(255, 0, 0), first.Fill);
            Assert.Equal(new[] { 0d, 0d, red.PixelWidth, red.PixelHeight }, new[] { first.Coordinates[0], first.Coordinates[1], first.Coordinates[4], first.Coordinates[5] });
            Assert.Equal((red.PixelWidth, red.PixelHeight), (plain.PixelWidth, plain.PixelHeight));
            Assert.Equal(new Rgb(0, 255, 0), Assert.IsType<VectorPath>(translucent.Drawing!.Ops[0]).Fill);
            Assert.InRange(Assert.IsType<VectorPath>(translucent.Drawing.Ops[0]).FillAlpha, 0.49, 0.51);
            Assert.NotEqual(new Rgb(255, 0, 0), (transparent.Drawing!.Ops[0] as VectorPath)?.Fill);
            Assert.All([red, translucent, transparent], picture => Assert.Empty(picture.Problems));
        }
    }

    /// <summary>
    ///     Proves that an SVG file with <c>scale</c> or <c>size</c> is the same drawing at that size: the rectangle is scaled,
    ///     and in a box of another proportion it is centered with the proportions kept.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_ScaleAndSize_FitTheDrawing()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var twice = Draw(library, File("e.svg", null, "scale=2"));
            var boxed = Draw(library, File("e.svg", null, "size=300x300"));

            // Assert
            var scaled = Assert.IsType<VectorPath>(Assert.Single(twice.Drawing!.Ops));
            Assert.Equal((200, 100), (twice.PixelWidth, twice.PixelHeight));
            Assert.Equal(new[] { 0d, 0d, 200d, 0d, 200d, 100d, 0d, 100d }, scaled.Coordinates);
            var centered = Assert.IsType<VectorPath>(Assert.Single(boxed.Drawing!.Ops));
            Assert.Equal((300, 300), (boxed.PixelWidth, boxed.PixelHeight));
            Assert.Equal(new[] { 0d, 75d, 300d, 75d, 300d, 225d, 0d, 225d }, centered.Coordinates);
        }
    }

    /// <summary>
    ///     Proves that <c>background</c> on a PDF page, a model, and a PNG file with an alpha channel is applied by CanvasNet
    ///     to the pixels (the picture is pixels, with no problem), and that a PNG file with a size or background is no longer
    ///     passed through unchanged.
    /// </summary>
    /// <param name="name">The file.</param>
    [Theory]
    [InlineData("spec.pdf")]
    [InlineData("model.scad")]
    [InlineData("alpha.png")]
    [InlineData("photo.png")]
    public void ImageLibrary_TryGetPicture_Background_OnPixels_IsAppliedByCanvasNet(string name)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var picture = Draw(library, File(name, null, "background=red"));
            var plain = Draw(library, File(name));

            // Assert
            Assert.Null(picture.Drawing);
            Assert.NotNull(picture.Image);
            Assert.Empty(picture.Problems);
            Assert.Equal((plain.PixelWidth, plain.PixelHeight), (picture.PixelWidth, picture.PixelHeight));
        }
    }

    /// <summary>
    ///     Proves that a PNG file with only a <c>scale</c> is still passed through to the PDF file unchanged (the image is the
    ///     file) and is placed at the scaled size, with no problem.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PngWithScale_StaysTheFileAtTheScaledSize()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var natural = Draw(library, File("photo.png"));
            var scaled = Draw(library, File("photo.png", null, "scale=3"));

            // Assert
            Assert.Equal((40, 20), (natural.PixelWidth, natural.PixelHeight));
            Assert.Equal((120, 60), (scaled.PixelWidth, scaled.PixelHeight));
            Assert.Equal((40, 20), (scaled.Image!.Width, scaled.Image.Height));
            Assert.Empty(scaled.Problems);
        }
    }

    // ----- the problems -----

    /// <summary>
    ///     Proves that <c>size</c> together with <c>scale</c> is a problem of the picture (PM0025, the usage error of CanvasNet)
    ///     for a vector kind, an SVG file, a pixel kind, and a PNG file that would otherwise be passed through, and so are the
    ///     values that cannot be read.
    /// </summary>
    /// <param name="name">The file.</param>
    /// <param name="options">The options.</param>
    [Theory]
    [InlineData("d.mmd", "size=200x100&scale=2")]
    [InlineData("e.svg", "size=200x100&scale=2")]
    [InlineData("spec.pdf", "size=200x100&scale=2")]
    [InlineData("photo.png", "size=200x100&scale=2")]
    [InlineData("photo.png", "scale=abc")]
    [InlineData("photo.png", "scale=0")]
    [InlineData("e.svg", "size=big")]
    [InlineData("d.mmd", "background=bogus")]
    [InlineData("spec.pdf", "scale=-1")]
    public void ImageLibrary_TryGetPicture_UnusableValues_ArePM0025(string name, string options)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File(name, null, options), null, out _, out var problem);

            // Assert
            Assert.False(found);
            Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
            Assert.StartsWith("The ", problem.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a parameter that the kind of picture does not use is a PM0044 problem of the picture that names it, and
    ///     the picture is still drawn: a theme on a PDF page, a PNG file, an SVG file, and a chart, a page on a diagram, a
    ///     chart parameter that the chart does not declare, and a parameter that is given twice with different values.
    /// </summary>
    /// <param name="name">The file.</param>
    /// <param name="fragment">The fragment.</param>
    /// <param name="options">The attributes.</param>
    /// <param name="named">The parameter that the message names.</param>
    [Theory]
    [InlineData("spec.pdf", null, "theme=dark", "theme")]
    [InlineData("photo.png", null, "theme=dark", "theme")]
    [InlineData("photo.png", "page=2", null, "page")]
    [InlineData("e.svg", null, "display=block", "display")]
    [InlineData("f.vl.json", null, "theme=dark", "theme")]
    [InlineData("d.mmd", null, "page=2", "page")]
    [InlineData("d.mmd", "foo=1", null, "foo")]
    [InlineData("f.vl.json", null, "param-nope=1", "nope")]
    [InlineData("d.mmd", "theme=dark&theme=forest", null, "theme")]
    [InlineData("eq.mml", null, "theme=dark", "theme")]
    public void ImageLibrary_TryGetPicture_ParameterThatTheKindDoesNotUse_IsPM0044AndStillDrawn(string name, string? fragment, string? options, string named)
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var found = Get(library, File(name, fragment, options), null, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            var warning = Assert.Single(picture.Problems);
            Assert.Equal(DiagnosticCodes.PictureOptionIgnored, warning.Code);
            Assert.Equal("PM0044", warning.Code);
            Assert.Contains(named, warning.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the picture options that the kind does use are not reported on a model (the view and a variable), a
    ///     PDF page, and a PNG file with a scale.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_ParametersThatTheKindUses_AreNotReported()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var model = Draw(library, File("model.scad", null, "view=top&define-width=3&scale=0.5"));
            var page = Draw(library, File("spec.pdf", "page=2", "scale=0.5"));
            var photo = Draw(library, File("photo.png", null, "scale=0.5"));

            // Assert
            Assert.All([model, page, photo], picture => Assert.Empty(picture.Problems));
        }
    }

    // ----- the cache -----

    /// <summary>
    ///     Proves that two sets of options of one file are two pictures, one set written in two orders (and with another case
    ///     of the fixed names) is one picture, and the pictures are different when their option values are.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_OptionsOfOneFile_AreTwoPicturesAndOneSetIsOne()
    {
        // Arrange
        var (library, owner) = Standard("memory");
        using (owner)
        {
            // Act
            var plain = Draw(library, File("d.mmd"));
            var dark = Draw(library, File("d.mmd", null, "theme=dark"));
            var darkHalf = Draw(library, File("d.mmd", null, "theme=dark&scale=0.5"));
            var halfDark = Draw(library, File("d.mmd", null, "SCALE=0.5&Theme=dark"));
            var again = Draw(library, File("d.mmd", null, "theme=dark"));

            // Assert
            Assert.NotSame(plain, dark);
            Assert.NotSame(dark, darkHalf);
            Assert.Same(dark, again);
            Assert.Same(darkHalf, halfDark);
            Assert.NotEqual(dark.PixelWidth, darkHalf.PixelWidth);
        }
    }

    /// <summary>
    ///     Proves that the key of the options does not depend on the order of the options, collapses a repeated option to its
    ///     last value, and keeps the case of the name of a variable.
    /// </summary>
    [Fact]
    public void PictureOptions_KeyOf_NormalizesOrderCaseAndRepeats()
    {
        // Arrange
        var first = OptionsOf("theme=dark&scale=2&define-Width=3");
        var second = OptionsOf("define-Width=3&Scale=2&THEME=dark");
        var repeated = OptionsOf("theme=forest&theme=dark&scale=2&define-Width=3");
        var otherCase = OptionsOf("theme=dark&scale=2&define-width=3");

        // Act
        var key = PictureOptions.KeyOf(first);

        // Assert
        Assert.Equal(key, PictureOptions.KeyOf(second));
        Assert.Equal(key, PictureOptions.KeyOf(repeated));
        Assert.NotEqual(key, PictureOptions.KeyOf(otherCase));
        Assert.Equal(string.Empty, PictureOptions.KeyOf(null));
    }

    /// <summary>
    ///     Proves that the options are read as written: the factor, the size, and the background, a repeated one wins, and a
    ///     value that cannot be read is marked invalid.
    /// </summary>
    [Fact]
    public void PictureOptions_Read_ReadsTheThreeOptionsAndMarksInvalidValues()
    {
        // Act
        var options = PictureOptions.Read(OptionsOf("scale=2&scale=0.5&size=10X20&background=red&theme=dark"));
        var invalid = PictureOptions.Read(OptionsOf("scale=0"));

        // Assert
        Assert.Equal((0.5, (10, 20), "red", false), (options.Scale, options.Size, options.Background, options.Invalid));
        Assert.True(invalid.Invalid);
        Assert.False(invalid.KeepsPixels);
        Assert.Same(PictureOptions.None, PictureOptions.Read(OptionsOf("theme=dark")));
        Assert.Equal((100, 50), PictureOptions.None.Natural(100, 50));
    }

    // ----- the resolution of a page picture -----

    /// <summary>
    ///     Proves that <c>dpi</c> sets the resolution of the pixels of a PDF page, slide, or Visio page, and not the size it is
    ///     placed at: the natural size is the one without it, the pixels across a 2 inch width are 2 times the dpi, and a
    ///     different dpi is a different picture.
    /// </summary>
    /// <param name="dpi">The dpi as written.</param>
    /// <param name="pixels">The pixels across that a page placed at 144 points (2 inches) has.</param>
    [Theory]
    [InlineData("36", 72)]
    [InlineData("96", 192)]
    [InlineData("192", 384)]
    [InlineData("150.5", 301)]
    [InlineData("1200", 2400)]
    public void ImageLibrary_TryGetPicture_PdfPageDpi_SetsThePixelsAndNotThePlacedSize(string dpi, int pixels)
    {
        // Arrange
        var (library, owner) = Standard("trusted");
        using (owner)
        {
            // Act
            var plainNatural = Draw(library, File("spec.pdf", "page=1"));
            var natural = Draw(library, File("spec.pdf", "page=1", $"dpi={dpi}"));
            var placed = Draw(library, File("spec.pdf", "page=1", $"dpi={dpi}"), 144);
            var plainPlaced = Draw(library, File("spec.pdf", "page=1"), 144);

            // Assert
            Assert.Equal((plainNatural.PixelWidth, plainNatural.PixelHeight), (natural.PixelWidth, natural.PixelHeight));
            Assert.Equal(pixels, placed.Image!.Width);
            Assert.Equal(300 * 2, plainPlaced.Image!.Width);
            Assert.All([natural, placed], picture => Assert.Empty(picture.Problems));
        }
    }

    /// <summary>
    ///     Proves that a <c>dpi</c> equal to the dpi of the figure style draws what no <c>dpi</c> draws, and that the last of
    ///     two <c>dpi</c> values wins.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PdfPageDpi_SameAsStyleChangesNothingAndLastWins()
    {
        // Arrange
        var (library, owner) = Standard("trusted");
        using (owner)
        {
            // Act
            var plain = Draw(library, File("spec.pdf"), 144);
            var same = Draw(library, File("spec.pdf", null, "dpi=300"), 144);
            var twice = Draw(library, File("spec.pdf", null, "dpi=96&dpi=192"), 144);

            // Assert
            Assert.Equal(plain.Image!.Width, same.Image!.Width);
            Assert.Equal(384, twice.Image!.Width);
        }
    }

    /// <summary>
    ///     Proves that a slide takes <c>dpi</c> too, and that the same options draw the same pixels every time.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SlideDpi_SetsThePixelsAndIsDeterministic()
    {
        // Arrange
        var (library, owner) = Library("trusted", ("deck.pptx", TestFormats.Pptx()));
        var (other, otherOwner) = Library("trusted", ("deck.pptx", TestFormats.Pptx()));
        using (owner)
        using (otherOwner)
        {
            // Act
            var low = Draw(library, File("deck.pptx", null, "slide=1&dpi=96"), 360);
            var high = Draw(library, File("deck.pptx", null, "slide=1&dpi=192"), 360);
            var again = Draw(other, File("deck.pptx", null, "slide=1&dpi=192"), 360);

            // Assert
            Assert.Equal(480, low.Image!.Width);
            Assert.Equal(960, high.Image!.Width);
            Assert.Equal(high.Image.Width, again.Image!.Width);
            Assert.Equal(low.Image.Height * 2, high.Image.Height);
        }
    }

    /// <summary>
    ///     Proves that a Visio page takes <c>dpi</c> too, in a <c>.vsdx</c> and a <c>.vsdm</c> file: the 4 by 3 inch first page
    ///     placed 4 inches wide has 4 times the dpi pixels across, its natural size does not change, one library gives two
    ///     pictures for two values (not the remembered one), nothing is reported, and the same options draw the same size
    ///     of pixels every time.
    /// </summary>
    /// <param name="name">The file name, which decides the kind.</param>
    [Theory]
    [InlineData("draw.vsdx")]
    [InlineData("macro.vsdm")]
    public void ImageLibrary_TryGetPicture_VisioDpi_SetsThePixelsAndNotTheSizeAndIsDeterministic(string name)
    {
        // Arrange
        var (library, owner) = Library("trusted", (name, TestFormats.Vsdx()));
        var (other, otherOwner) = Library("trusted", (name, TestFormats.Vsdx()));
        using (owner)
        using (otherOwner)
        {
            // Act
            var plainNatural = Draw(library, File(name, "page=1"));
            var natural = Draw(library, File(name, "page=1", "dpi=96"));
            var low = Draw(library, File(name, "page=1", "dpi=96"), 288);
            var high = Draw(library, File(name, "page=1", "dpi=192"), 288);
            var again = Draw(other, File(name, "page=1", "dpi=192"), 288);

            // Assert: the placed size is the natural size of the page, the pixels follow the dpi, and nothing is reported
            Assert.Equal((plainNatural.PixelWidth, plainNatural.PixelHeight), (natural.PixelWidth, natural.PixelHeight));
            Assert.Equal((384, 288), (low.Image!.Width, low.Image.Height));
            Assert.Equal((768, 576), (high.Image!.Width, high.Image.Height));
            Assert.Equal((high.Image.Width, high.Image.Height), (again.Image!.Width, again.Image.Height));
            Assert.All([natural, low, high, again], picture => Assert.Empty(picture.Problems));
        }
    }

    /// <summary>
    ///     Proves that the value of <c>dpi</c> is read as written, the last one wins, a value out of range or that is not a
    ///     number is left out, and that CanvasNet is not given it.
    /// </summary>
    [Fact]
    public void PictureOptions_Read_ReadsDpiWithinBoundsAndNeverGivesItToCanvasNet()
    {
        // Act
        var options = PictureOptions.Read(OptionsOf("dpi=96&dpi=144.5"));
        var tooLow = PictureOptions.Read(OptionsOf("dpi=35"));
        var tooHigh = PictureOptions.Read(OptionsOf("dpi=1201"));
        var word = PictureOptions.Read(OptionsOf("dpi=abc"));
        var kept = PictureOptions.WithoutDpi(OptionsOf("page=2&DPI=96"), ".pdf");
        var onlyDpi = PictureOptions.WithoutDpi(OptionsOf("dpi=96"), ".vsdx");
        var svg = PictureOptions.WithoutDpi(OptionsOf("dpi=96"), ".svg");

        // Assert
        Assert.Equal(144.5, options.Dpi);
        Assert.Same(PictureOptions.None, tooLow);
        Assert.Same(PictureOptions.None, tooHigh);
        Assert.Same(PictureOptions.None, word);
        Assert.Equal([new KeyValuePair<string, string>("page", "2")], kept);
        Assert.Null(onlyDpi);
        Assert.Single(svg!);
        Assert.Equal("dpi=96", PictureOptions.KeyOf(OptionsOf("dpi=96")));
        Assert.NotEqual(PictureOptions.KeyOf(OptionsOf("dpi=96")), PictureOptions.KeyOf(OptionsOf("dpi=192")));
    }

    /// <summary>
    ///     Proves the bounds of the value that <c>dpi</c> takes (36 to 1200, with a point as the decimal separator).
    /// </summary>
    /// <param name="text">The value.</param>
    /// <param name="valid">Whether it is accepted.</param>
    [Theory]
    [InlineData("36", true)]
    [InlineData("1200", true)]
    [InlineData("96.5", true)]
    [InlineData(" 96 ", true)]
    [InlineData("35", false)]
    [InlineData("35.99", false)]
    [InlineData("1201", false)]
    [InlineData("0", false)]
    [InlineData("-96", false)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    [InlineData("NaN", false)]
    [InlineData("Infinity", false)]
    [InlineData("96,5", false)]
    public void PictureRef_TryReadDpi_AcceptsOnlyNumbersFrom36To1200(string text, bool valid)
    {
        // Act
        var result = PictureRef.TryReadDpi(text, out _);

        // Assert
        Assert.Equal(valid, result);
    }

    // ----- no files -----

    /// <summary>
    ///     Proves that the options are applied to a diagram written in the Markdown, which needs no file, and that the library
    ///     without a resolver draws it.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_InlineDiagram_OptionsAppliedWithoutAnyFile()
    {
        // Arrange
        var library = new ImageLibrary(null, []);

        // Act
        var plain = Draw(library, Inline(Flow, ".mmd"));
        var half = Draw(library, Inline(Flow, ".mmd", "scale=0.5"));
        var sized = Draw(library, Inline(Flow, ".mmd", "size=200x100"));

        // Assert
        Assert.InRange(half.PixelWidth, (plain.PixelWidth / 2) - 1, (plain.PixelWidth / 2) + 1);
        Assert.Equal((200, 100), (sized.PixelWidth, sized.PixelHeight));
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
