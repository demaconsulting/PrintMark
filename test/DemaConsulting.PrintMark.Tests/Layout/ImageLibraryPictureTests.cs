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

    private static readonly FigureStyle Style = FigureStyle.Default;

    private static PictureRef File(string path, string? extension = null) =>
        new(path, null, extension ?? System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static PictureRef Text(string text, string extension) => new(null, text, extension, null, null, null);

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
        var found = library.TryGetPicture(File("pic.bmp"), "doc.md", null, Style, out var picture, out var problem);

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
        var found = library.TryGetPicture(File("pic.png"), "doc.md", null, Style, out var picture, out _);

        // Assert
        Assert.True(found);
        Assert.Equal((40, 20), (picture.PixelWidth, picture.PixelHeight));
        Assert.False(picture.IsVector);
        Assert.False(picture.Image.HasAlpha);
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
        var found = library.TryGetPicture(File("alpha.png"), "doc.md", null, Style, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((16, 8), (picture.PixelWidth, picture.PixelHeight));
        Assert.True(picture.Image.HasAlpha);
    }

    /// <summary>
    ///     Proves that an interlaced PNG, which neither the PDF library nor CanvasNet can read (known gap of both), is reported
    ///     as not decodable with the reason, and does not throw.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_InterlacedPng_NotDecodable()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("lace.png", TestImages.PngInterlaced(37, 21));
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("lace.png"), "doc.md", null, Style, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Matches("(?i)interlace", problem.Message);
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
        var deep = library.TryGetPicture(File("deep.png"), "doc.md", null, Style, out var deepPicture, out var deepProblem);
        var keyed = library.TryGetPicture(File("keyed.png"), "doc.md", null, Style, out var keyedPicture, out var keyedProblem);
        var soft = library.TryGetPicture(File("soft.png"), "doc.md", null, Style, out var softPicture, out var softProblem);

        // Assert: PdfKit embeds the first two as they are; the partial transparency needs decoding, which gives a soft mask
        Assert.True(deep, deepProblem?.Message);
        Assert.False(deepPicture.Image.HasAlpha);
        Assert.Equal((10, 5), (deepPicture.PixelWidth, deepPicture.PixelHeight));
        Assert.True(keyed, keyedProblem?.Message);
        Assert.False(keyedPicture.Image.HasAlpha);
        Assert.True(soft, softProblem?.Message);
        Assert.True(softPicture.Image.HasAlpha);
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
        var found = library.TryGetPicture(File("bad.png"), "doc.md", null, Style, out _, out var problem);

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
        var found = library.TryGetPicture(File("pal.png"), "doc.md", null, Style, out var picture, out var problem);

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
        var found = library.TryGetPicture(File("photo.jpg"), "doc.md", null, Style, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal((30, 18), (picture.PixelWidth, picture.PixelHeight));
    }

    /// <summary>
    ///     Proves that an SVG file is drawn at its natural size first and again at about 300 dpi of the width it is placed at.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", Svg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act: natural size, then 3 inches wide (900 pixels at 300 dpi)
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", null, Style, out var natural, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 216, Style, out var placed, out var problem), problem?.Message);

        // Assert
        Assert.True(natural.IsVector);
        Assert.Equal((200, 100), (natural.PixelWidth, natural.PixelHeight));
        Assert.Equal(900, placed.PixelWidth);
        Assert.Equal(450, placed.PixelHeight);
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
        scratch.WriteText("logo.svg", Svg);
        var library = new ImageLibrary(scratch.Scope, []);
        var style = Style with { MaxPixelWidth = maxPixelWidth };

        // Act
        var found = library.TryGetPicture(File("logo.svg"), "doc.md", placedInches * 72, style, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal(expected, picture.PixelWidth);
    }

    /// <summary>
    ///     Proves that a vector picture is not drawn again when the wanted resolution is within ten percent of the one it
    ///     has, and that the dpi of the style is used.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Svg_CloseResolutionKept_DpiFromStyle()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", Svg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act: 150 points at 96 dpi is 200 pixels, which is the natural width; at 192 dpi it is 400
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 150, Style with { Dpi = 96 }, out var close, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 150, Style with { Dpi = 192 }, out var sharp, out _));

        // Assert
        Assert.Equal(200, close.PixelWidth);
        Assert.Equal(400, sharp.PixelWidth);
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
        Assert.True(library.TryGetPicture(File("pic.png"), "doc.md", null, Style, out var natural, out _));
        Assert.True(library.TryGetPicture(File("pic.png"), "doc.md", 500, Style, out var placed, out _));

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
        var found = library.TryGetPicture(Text(source, extension), "doc.md", 300, Style, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.True(picture.IsVector);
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
        var found = ImageLibrary.None.TryGetPicture(Text("this is not ( a diagram\n", ".mmd"), "doc.md", null, Style, out _, out var problem);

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
        var found = library.TryGetPicture(File("gone.png"), "doc.md", null, Style, out _, out var problem);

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
        var found = ImageLibrary.None.TryGetPicture(File("pic.png"), "doc.md", null, Style, out _, out var problem);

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
        var found = library.TryGetPicture(File("../outside/secret.png"), "doc.md", null, Style, out _, out var problem);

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
        var found = library.TryGetPicture(File(name), "doc.md", null, Style, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Contains(problem.Code, new[] { DiagnosticCodes.ImageNotDecodable, DiagnosticCodes.DiagramRenderFailed });
        Assert.NotEmpty(problem.Message);
    }

    /// <summary>
    ///     Proves that an extension that is not supported is reported as not decodable, and that the file is not needed
    ///     for that.
    /// </summary>
    [Theory]
    [InlineData("pic.webp")]
    [InlineData("doc.pdf")]
    [InlineData("README")]
    public void ImageLibrary_TryGetPicture_UnsupportedExtension_NotDecodable(string name)
    {
        // Act
        var found = ImageLibrary.None.TryGetPicture(File(name), "doc.md", null, Style, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Contains("not supported", problem.Message, StringComparison.Ordinal);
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
        Assert.True(library.TryGetPicture(File("pic.png"), "docs/a.md", null, Style, out var nextToMarkdown, out _));
        Assert.True(library.TryGetPicture(File("pic.png"), "other/a.md", null, Style, out var inResourcePath, out _));
        Assert.True(library.TryGetPicture(File("only-assets.png"), "docs/a.md", null, Style, out var onlyAssets, out _));
        Assert.True(library.TryGetPicture(File("only-root.png"), "docs/a.md", null, Style, out var asWritten, out _));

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
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 300, Style, out var first, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 300, Style, out var second, out _));
        Assert.True(library.TryGetPicture(diagram, "doc.md", 300, Style, out var third, out _));
        Assert.True(library.TryGetPicture(Text("graph LR\n  A --> B\n", ".mmd"), "other.md", 300, Style, out var fourth, out _));

        // Assert
        Assert.Same(first, second);
        Assert.Same(third, fourth);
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
        Assert.False(library.TryGetPicture(File("late.png"), "doc.md", null, Style, out _, out _));

        // Act
        scratch.Write("late.png", TestImages.Png(4, 4));

        // Assert: the library is made for one compilation, so the first answer stands
        Assert.False(library.TryGetPicture(File("late.png"), "doc.md", null, Style, out _, out _));
    }
}
