using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the picture library: files found through the scope next to the Markdown file and in the resource path,
///     PNG and JPEG passed through, other formats and diagrams drawn by CanvasNet at the resolution of the placed size,
///     and every kind of failure reported as a problem instead of an exception.
/// </summary>
public class ImageLibraryPictureTests
{
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#2060c0\"/><circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/></svg>";

    /// <summary>
    ///     An SVG that cannot be drawn as vectors (it paints with a gradient), so that it is drawn as pixels at the resolution of its placed size.
    /// </summary>
    private const string GradientSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"#2060c0\"/><stop offset=\"1\" stop-color=\"#ffffff\"/></linearGradient></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/><circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/></svg>";

    private static readonly FigureStyle Style = FigureStyle.Default;

    private static PictureRef File(string path, string? extension = null) =>
        new(path, null, extension ?? System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static PictureRef Text(string text, string extension) => new(null, text, extension, null, null, null);

    /// <summary>
    ///     Gets a library whose reader fails with an I/O error for the files whose path ends with a given name, as the
    ///     operating system does for a file that exists but cannot be read, and reads every other file through the scope.
    ///     No file-system trick is used (a lock, a permission), because none of them behaves the same on every system.
    /// </summary>
    private static ImageLibrary LibraryWithUnreadable(ScratchDirectory scratch, string unreadableName, string[] folders) =>
        new(new FaultyResolver(scratch.Scope, unreadableName), folders);

    /// <summary>
    ///     Proves that a raster format that a PDF file cannot embed as it is (a 24-bit BMP) is decoded to pixels and is usable.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Bmp_DecodedToPixels()
    {
        // Arrange: a 2 by 2 picture, bottom row first, each row padded to a multiple of four bytes
        byte[] header = [(byte)'B', (byte)'M', 70, 0, 0, 0, 0, 0, 0, 0, 54, 0, 0, 0, 40, 0, 0, 0, 2, 0, 0, 0, 2, 0, 0, 0, 1, 0, 24, 0, 0, 0, 0, 0, 16, 0, 0, 0, 19, 11, 0, 0, 19, 11, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        byte[] pixels = [0, 0, 255, 0, 255, 0, 0, 0, 255, 0, 0, 255, 255, 255, 0, 0];
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("pic.bmp", [.. header, .. pixels]);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("pic.bmp"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((2, 2), (picture.PixelWidth, picture.PixelHeight));
        Assert.False(picture.IsVector);
    }

    /// <summary>
    ///     Proves that a PNG without an alpha channel is embedded unchanged and reports its size in pixels.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PlainPng_PassedThrough()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("pic.png", TestImages.Png(40, 20));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("pic.png"), "doc.md", null, Style, FontLibrary.Default, out var picture, out _);

        // Assert
        Assert.True(found);
        Assert.Equal((40, 20), (picture.PixelWidth, picture.PixelHeight));
        Assert.False(picture.IsVector);
        Assert.False(picture.Image!.HasAlpha);
    }

    /// <summary>
    ///     Proves that a PNG with real transparency is decoded to pixels and keeps its alpha channel (which the PDF file
    ///     stores as a soft mask).
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PngWithAlpha_KeepsAlpha()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("alpha.png", TestImages.PngTranslucent(16, 8));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("alpha.png"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((16, 8), (picture.PixelWidth, picture.PixelHeight));
        Assert.True(picture.Image!.HasAlpha);
    }

    /// <summary>
    ///     Proves that an interlaced PNG, which the PDF library cannot embed as it is, is decoded to pixels by CanvasNet and is
    ///     usable with its size.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_InterlacedPng_DecodedToPixels()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("lace.png", TestImages.PngInterlaced(37, 21));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("lace.png"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((37, 21), (picture.PixelWidth, picture.PixelHeight));
        Assert.False(picture.IsVector);
    }

    /// <summary>
    ///     Proves the documented PNG subset decides the route: a 16-bit RGB PNG and a palette PNG whose transparency is one
    ///     range of fully transparent entries are embedded as they are (no decoding, no soft mask), while a palette PNG with
    ///     a partially transparent entry is decoded by CanvasNet and keeps its alpha channel.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PngSubset_PassesThroughWhatPdfKitTakesAndDecodesTheRest()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("deep.png", TestImages.PngRgb16(10, 5));
        scratch.Write("keyed.png", TestImages.PngPalette(12, 6, [0]));
        scratch.Write("soft.png", TestImages.PngPalette(12, 6, [128]));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var deep = library.TryGetPicture(File("deep.png"), "doc.md", null, Style, FontLibrary.Default, out var deepPicture, out var deepProblem);
        var keyed = library.TryGetPicture(File("keyed.png"), "doc.md", null, Style, FontLibrary.Default, out var keyedPicture, out var keyedProblem);
        var soft = library.TryGetPicture(File("soft.png"), "doc.md", null, Style, FontLibrary.Default, out var softPicture, out var softProblem);

        // Assert: PdfKit embeds the first two as they are; the partial transparency needs decoding, which gives a soft mask
        Assert.True(deep, deepProblem?.Message);
        Assert.False(deepPicture.Image!.HasAlpha);
        Assert.Equal((10, 5), (deepPicture.PixelWidth, deepPicture.PixelHeight));
        Assert.True(keyed, keyedProblem?.Message);
        Assert.False(keyedPicture.Image!.HasAlpha);
        Assert.True(soft, softProblem?.Message);
        Assert.True(softPicture.Image!.HasAlpha);
    }

    /// <summary>
    ///     Proves that a PNG that PdfKit finds damaged (a checksum mismatch) is reported as not decodable at once, without
    ///     handing it to CanvasNet.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_DamagedPng_ReportedAsDamaged()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("bad.png", TestImages.WithBadCrc(TestImages.Png(20, 10)));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("bad.png"), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Contains("damaged", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a palette PNG is usable (embedded as it is or decoded), with its size.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_PalettePng_Usable()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("pal.png", TestImages.PngPalette(12, 6));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("pal.png"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((12, 6), (picture.PixelWidth, picture.PixelHeight));
    }

    /// <summary>
    ///     Proves that a JPEG file is embedded unchanged.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Jpeg_PassedThrough()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("photo.jpg", TestImages.Jpeg(30, 18));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("photo.jpg"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((30, 18), (picture.PixelWidth, picture.PixelHeight));
    }

    /// <summary>
    ///     Proves that an SVG file that cannot be drawn as vectors (a gradient) is drawn as pixels once, at about 300 dpi of the width it is placed at, and never at its natural size.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", GradientSvg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act: natural size, then 3 inches wide (900 pixels at 300 dpi)
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", null, Style, FontLibrary.Default, out var natural, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 216, Style, FontLibrary.Default, out var placed, out var problem), problem?.Message);

        // Assert: the natural picture is the size alone (no pixels are drawn at the natural size), and the placed one keeps the
        // natural size for the layout and has the pixels of the placed width
        Assert.True(natural.IsVector);
        Assert.Null(natural.Drawing);
        Assert.Null(natural.Image);
        Assert.Contains("gradient", placed.FallbackReason, StringComparison.Ordinal);
        Assert.Equal((200, 100), (natural.PixelWidth, natural.PixelHeight));
        Assert.Equal((200, 100), (placed.PixelWidth, placed.PixelHeight));
        Assert.Equal(900, placed.Image!.Width);
        Assert.Equal(450, placed.Image.Height);
    }

    /// <summary>
    ///     Proves that the pixel width of a drawn picture is limited by the maximum of the style and by 16 million pixels
    ///     in all (5657 pixels across for a picture twice as wide as it is high).
    /// </summary>
    [Theory]
    [InlineData(640, 100, 640)]
    [InlineData(100000, 100, 5657)]
    public void ImageLibrary_TryGetPicture_Svg_WidthIsCapped(int maxPixelWidth, double placedInches, int expected)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", GradientSvg);
        var library = new ImageLibrary(scratch.Scope, []);
        var style = Style with { MaxPixelWidth = maxPixelWidth };

        // Act
        var found = library.TryGetPicture(File("logo.svg"), "doc.md", placedInches * 72, style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal(expected, picture.Image!.Width);
        Assert.Equal((200, 100), (picture.PixelWidth, picture.PixelHeight));
    }

    /// <summary>
    ///     Proves that a vector picture that cannot be a drawing is drawn at the resolution that the dpi of the style gives for
    ///     the width it is placed at, whether or not that is its natural size.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Svg_PixelsFollowTheDpiOfTheStyle()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", GradientSvg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act: 150 points at 96 dpi is 200 pixels (the natural width); at 192 dpi it is 400
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 150, Style with { Dpi = 96 }, FontLibrary.Default, out var close, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 150, Style with { Dpi = 192 }, FontLibrary.Default, out var sharp, out _));

        // Assert
        Assert.Equal(200, close.Image!.Width);
        Assert.Equal(400, sharp.Image!.Width);
    }

    /// <summary>
    ///     Proves that a raster picture is never drawn again for another placed width: the PDF file scales it.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Raster_NotRedrawn()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("pic.png", TestImages.Png(40, 20));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        Assert.True(library.TryGetPicture(File("pic.png"), "doc.md", null, Style, FontLibrary.Default, out var natural, out _));
        Assert.True(library.TryGetPicture(File("pic.png"), "doc.md", 500, Style, FontLibrary.Default, out var placed, out _));

        // Assert
        Assert.Same(natural, placed);
    }

    /// <summary>
    ///     Proves that each diagram language is drawn from the source text without any file or scope.
    /// </summary>
    [Theory]
    [InlineData("graph LR\n  A[Start] --> B[End]\n", ".mmd")]
    [InlineData("@startuml\nAlice -> Bob: Hello\n@enduml\n", ".puml")]
    [InlineData("{\"width\":200,\"height\":120,\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}", ".vl.json")]
    public void ImageLibrary_TryGetPicture_Diagram_DrawnWithoutScope(string source, string extension)
    {
        // Arrange
        var library = ImageLibrary.None;

        // Act
        var found = library.TryGetPicture(Text(source, extension), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.True(picture.IsVector);
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.FallbackReason);
        Assert.InRange(picture.PixelWidth, 64, 8192);
        Assert.True(picture.PixelHeight > 0);
    }

    /// <summary>
    ///     Proves that a Mermaid diagram with an error is a diagram failure that carries the message of the renderer.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_InvalidMermaid_DiagramRenderFailed()
    {
        // Act
        var found = ImageLibrary.None.TryGetPicture(Text("this is not ( a diagram\n", ".mmd"), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
        Assert.NotEmpty(problem.Message);
    }

    /// <summary>
    ///     Proves that a missing file is reported as not found, with the places that were looked in.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_MissingFile_ImageNotFound()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, ["assets"]);

        // Act
        var found = library.TryGetPicture(File("gone.png"), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("gone.png", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a library without a scope cannot read a file and says why, without throwing.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_NoScope_ImageNotFound()
    {
        // Act
        var found = ImageLibrary.None.TryGetPicture(File("pic.png"), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("no file scope", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file outside the roots of the scope is refused and reported, not read.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_OutsideRoot_Refused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.CreateFolder("root");
        scratch.Write("outside/secret.png", TestImages.Png(8, 8));
        using var contained = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Block);
        var library = new ImageLibrary(contained, []);

        // Act
        var found = library.TryGetPicture(File("../outside/secret.png"), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
    }

    /// <summary>
    ///     Proves that a file that is not an image of the kind its extension says is reported as not decodable.
    /// </summary>
    [Theory]
    [InlineData("corrupt.png", "not a png at all")]
    [InlineData("truncated.png", "\u0089PNG\r\n\u001a\n garbage")]
    [InlineData("corrupt.svg", "<svg><this is not closed")]
    public void ImageLibrary_TryGetPicture_CorruptFile_NoCrashAndProblem(string name, string content)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText(name, content);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File(name), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Contains(problem.Code, new[] { DiagnosticCodes.ImageNotDecodable, DiagnosticCodes.DiagramRenderFailed });
        Assert.NotEmpty(problem.Message);
    }

    /// <summary>
    ///     Proves that an extension that CanvasNet does not draw is reported as not decodable, and that the file is not needed
    ///     for that; the message lists what is drawn.
    /// </summary>
    [Theory]
    [InlineData("pic.webp")]
    [InlineData("doc.tex")]
    [InlineData("README")]
    public void ImageLibrary_TryGetPicture_UnsupportedExtension_NotDecodable(string name)
    {
        // Act
        var found = ImageLibrary.None.TryGetPicture(File(name), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Contains("not supported", problem.Message, StringComparison.Ordinal);
        Assert.Contains(".pdf", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file is looked for next to the Markdown file first, then in the resource folders, then as written.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Lookup_MarkdownFolderThenResourcePathThenAsWritten()
    {
        // Arrange: the same name in three places with different sizes
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("docs/pic.png", TestImages.Png(10, 10));
        scratch.Write("assets/pic.png", TestImages.Png(20, 20));
        scratch.Write("pic.png", TestImages.Png(30, 30));
        scratch.Write("assets/only-assets.png", TestImages.Png(21, 21));
        scratch.Write("only-root.png", TestImages.Png(31, 31));
        var library = new ImageLibrary(scratch.Scope, ["assets"]);

        // Act
        Assert.True(library.TryGetPicture(File("pic.png"), "docs/a.md", null, Style, FontLibrary.Default, out var nextToMarkdown, out _));
        Assert.True(library.TryGetPicture(File("pic.png"), "other/a.md", null, Style, FontLibrary.Default, out var inResourcePath, out _));
        Assert.True(library.TryGetPicture(File("only-assets.png"), "docs/a.md", null, Style, FontLibrary.Default, out var onlyAssets, out _));
        Assert.True(library.TryGetPicture(File("only-root.png"), "docs/a.md", null, Style, FontLibrary.Default, out var asWritten, out _));

        // Assert
        Assert.Equal(10, nextToMarkdown.PixelWidth);
        Assert.Equal(20, inResourcePath.PixelWidth);
        Assert.Equal(21, onlyAssets.PixelWidth);
        Assert.Equal(31, asWritten.PixelWidth);
    }

    /// <summary>
    ///     Proves that a picture is drawn once however often it is asked for, even from other figures that use the same
    ///     file or the same diagram text.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SameSourceTwice_Cached()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", Svg);
        var library = new ImageLibrary(scratch.Scope, []);
        var diagram = Text("graph LR\n  A --> B\n", ".mmd");

        // Act
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 300, Style, FontLibrary.Default, out var first, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 300, Style, FontLibrary.Default, out var second, out _));
        Assert.True(library.TryGetPicture(diagram, "doc.md", 300, Style, FontLibrary.Default, out var third, out _));
        Assert.True(library.TryGetPicture(Text("graph LR\n  A --> B\n", ".mmd"), "other.md", 300, Style, FontLibrary.Default, out var fourth, out _));

        // Assert
        Assert.Same(first, second);
        Assert.Same(third, fourth);
    }

    /// <summary>
    ///     Proves that the library without files is a new instance for every call, so that compilations never share the
    ///     caches of one library, and that many threads that each use their own no-scope library draw diagrams correctly
    ///     at the same time.
    /// </summary>
    [Fact]
    public void ImageLibrary_None_EachCall_IsAnIndependentLibraryThatConcurrentCompilationsMayUse()
    {
        // Arrange
        var diagram = Text("graph LR\n  A[Start] --> B[End]\n", ".mmd");
        var widths = new int[8];
        var failures = new System.Collections.Concurrent.ConcurrentBag<string>();

        // Act: eight "compilations" at once, each with the no-scope library it was given
        Parallel.For(0, widths.Length, i =>
        {
            var library = ImageLibrary.None;
            if (library.TryGetPicture(diagram, "doc.md", 200 + (i * 10), Style, FontLibrary.Default, out var picture, out var problem))
            {
                widths[i] = picture.PixelWidth;
            }
            else
            {
                failures.Add(problem.Message);
            }
        });

        // Assert
        Assert.NotSame(ImageLibrary.None, ImageLibrary.None);
        Assert.Empty(failures);
        Assert.All(widths, width => Assert.True(width > 0));
    }

    /// <summary>
    ///     Proves that GIF and TIFF files, which the PDF file cannot embed as they are, are decoded to pixels with their
    ///     size, like the other raster families.
    /// </summary>
    [Theory]
    [InlineData("pic.gif")]
    [InlineData("pic.tif")]
    public void ImageLibrary_TryGetPicture_GifAndTiff_DecodedToPixels(string name)
    {
        // Arrange: a 1 by 1 picture of each family
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write(name, name.EndsWith(".gif", StringComparison.Ordinal) ? TinyGif() : TinyTiff());
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File(name), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((1, 1), (picture.PixelWidth, picture.PixelHeight));
        Assert.False(picture.IsVector);
    }

    /// <summary>
    ///     Makes a GIF file of one white pixel (a 1x1 image with a two-entry color table).
    /// </summary>
    /// <returns>The bytes of the file.</returns>
    private static byte[] TinyGif() =>
    [
        0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00,
        0x21, 0xF9, 0x04, 0x01, 0x00, 0x00, 0x00, 0x00, 0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02,
        0x02, 0x44, 0x01, 0x00, 0x3B
    ];

    /// <summary>
    ///     Makes a baseline TIFF file of one red pixel (uncompressed 8-bit RGB, little endian).
    /// </summary>
    /// <returns>The bytes of the file.</returns>
    private static byte[] TinyTiff()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)'I');
        writer.Write((byte)'I');
        writer.Write((ushort)42);
        writer.Write(8u);

        // The directory: 9 entries of 12 bytes, then the values that do not fit an entry
        (ushort Tag, ushort Type, uint Count, uint Value)[] entries =
        [
            (256, 3, 1, 1), (257, 3, 1, 1), (258, 3, 3, 8 + 2 + (9 * 12) + 4), (259, 3, 1, 1), (262, 3, 1, 2),
            (273, 4, 1, 8 + 2 + (9 * 12) + 4 + 6), (277, 3, 1, 3), (278, 3, 1, 1), (279, 4, 1, 3)
        ];
        writer.Write((ushort)entries.Length);
        foreach (var (tag, type, count, value) in entries)
        {
            writer.Write(tag);
            writer.Write(type);
            writer.Write(count);
            writer.Write(value);
        }

        writer.Write(0u);
        writer.Write((ushort)8);
        writer.Write((ushort)8);
        writer.Write((ushort)8);
        writer.Write(new byte[] { 255, 0, 0 });
        return stream.ToArray();
    }

    /// <summary>
    ///     Proves that a JPEG file that is damaged (so that neither the PDF library nor the decoder can use it) is reported
    ///     as not decodable instead of throwing.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_MalformedJpeg_NotDecodable()
    {
        // Arrange: the signature of a JPEG file followed by bytes that are not
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("broken.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x03, 0x01, 0x02, 0x03, 0x04, 0x05]);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("broken.jpg"), "doc.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.NotEmpty(problem.Message);
    }

    /// <summary>
    ///     Proves that a file that exists but cannot be read is not the end of the search: the other places are still
    ///     tried, and the picture is found where it can be read.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_UnreadableCandidate_FallsBackToTheNextPlace()
    {
        // Arrange: the copy next to the Markdown file cannot be read, the one in the resource folder is fine
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("docs/pic.png", TestImages.Png(10, 10));
        scratch.Write("assets/pic.png", TestImages.Png(20, 20));
        var library = LibraryWithUnreadable(scratch, "docs/pic.png", ["assets"]);

        // Act
        var found = library.TryGetPicture(File("pic.png"), "docs/a.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal(20, picture.PixelWidth);
    }

    /// <summary>
    ///     Proves that when every place that holds the file is unreadable the problem says that the file cannot be read
    ///     (and why), not that it was not found.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_OnlyUnreadableCandidate_ReportsCannotBeRead()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("docs/pic.png", TestImages.Png(10, 10));
        var library = LibraryWithUnreadable(scratch, "docs/pic.png", ["assets"]);

        // Act
        var found = library.TryGetPicture(File("pic.png"), "docs/a.md", null, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("cannot be read", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the limits of a drawn vector picture hold for extreme proportions: a picture that is far taller than
    ///     wide is drawn narrower than the usual minimum rather than higher than 8192 pixels or larger than 16 million
    ///     pixels, and an ordinary picture is still limited by the style only.
    /// </summary>
    [Fact]
    public void ImageLibrary_TargetWidth_ExtremeProportions_KeepsTheAreaLimit()
    {
        // Arrange: a vector picture whose natural size is 10 by 2 million pixels, and a 200 by 100 one
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("any.svg", Svg);
        var library = new ImageLibrary(scratch.Scope, []);
        Assert.True(library.TryGetPicture(File("any.svg"), "doc.md", null, Style, FontLibrary.Default, out var sample, out _));
        var narrow = sample with { PixelWidth = 10, PixelHeight = 2_000_000 };
        var style = Style with { MaxPixelWidth = 640 };

        // Act: both placed 100 inches wide
        var narrowWidth = ImageLibrary.TargetWidth(narrow, 100 * 72, style);
        var ordinaryWidth = ImageLibrary.TargetWidth(sample, 100 * 72, style);

        // Assert: 1 pixel across is the widest that 8192 pixels high allows for 1 : 200000 (not the old minimum of 16), and the
        // area is far below the limit
        Assert.Equal(1, narrowWidth);
        Assert.True(narrowWidth * (long)narrowWidth * narrow.PixelHeight / narrow.PixelWidth < 16_000_000 * 1.25);
        Assert.Equal(640, ordinaryWidth);
    }

    /// <summary>
    ///     Proves that an image layer takes a PNG with an alpha channel, which the PDF library cannot embed as it is: it
    ///     is decoded to pixels like the picture of a figure and keeps its transparency.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGet_PngWithAlpha_IsDecodedAndKeepsAlpha()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("alpha.png", TestImages.PngTranslucent(16, 8));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGet("alpha.png", out var image, out var problem);

        // Assert
        Assert.True(found, problem);
        Assert.Equal((16, 8), (image.Width, image.Height));
        Assert.True(image.HasAlpha);
    }

    /// <summary>
    ///     Proves that an image layer treats the files the PDF library embeds as they are (a PNG without alpha, a JPEG)
    ///     exactly as before, and that a damaged PNG is reported with the same reason as for a figure.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGet_PlainPngJpegAndDamagedPng_PassThroughOrReportTheFigureProblem()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("plain.png", TestImages.Png(12, 6));
        scratch.Write("photo.jpg", TestImages.Jpeg(30, 20));
        scratch.Write("bad.png", TestImages.WithBadCrc(TestImages.Png(20, 10)));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var plain = library.TryGet("plain.png", out var plainImage, out var plainProblem);
        var photo = library.TryGet("photo.jpg", out var photoImage, out var photoProblem);
        var bad = library.TryGet("bad.png", out _, out var badProblem);
        var badAsFigure = library.TryGetPicture(File("bad.png"), "doc.md", null, Style, FontLibrary.Default, out _, out var figureProblem);

        // Assert
        Assert.True(plain, plainProblem);
        Assert.False(plainImage.HasAlpha);
        Assert.Equal((12, 6), (plainImage.Width, plainImage.Height));
        Assert.True(photo, photoProblem);
        Assert.Equal((30, 20), (photoImage.Width, photoImage.Height));
        Assert.False(bad);
        Assert.False(badAsFigure);
        Assert.Contains(figureProblem.Message, badProblem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a problem is remembered too: a missing file is looked for once.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_FileAddedLater_StillMissing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);
        Assert.False(library.TryGetPicture(File("late.png"), "doc.md", null, Style, FontLibrary.Default, out _, out _));

        // Act
        scratch.Write("late.png", TestImages.Png(4, 4));

        // Assert: the library is made for one compilation, so the first answer stands
        Assert.False(library.TryGetPicture(File("late.png"), "doc.md", null, Style, FontLibrary.Default, out _, out _));
    }
}
