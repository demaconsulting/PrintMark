using System.Text;
using DemaConsulting.CanvasNet.Viewer;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the CanvasNet Shared Package (the runtime library
///     <c>DemaConsulting.CanvasNet.Viewer</c>) that PrintMark relies on to draw pictures and diagrams into pixels. The tests
///     use CanvasNet directly (not through the PrintMark library), with sources written inline or built from scratch.
/// </summary>
public class CanvasNetTests
{
    /// <summary>
    ///     A small vector picture twice as wide as it is high.
    /// </summary>
    private const string Svg =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">" +
        "<rect x=\"0\" y=\"0\" width=\"200\" height=\"100\" fill=\"#cc2840\"/>" +
        "<circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/></svg>";

    /// <summary>
    ///     Draws a source and returns the pixel size and the first pixel of the result.
    /// </summary>
    /// <param name="source">The bytes of the source file.</param>
    /// <param name="fileName">The name of the file, whose extension names the kind of source.</param>
    /// <param name="width">The wanted width in pixels, or null for the natural width of the source.</param>
    /// <returns>The width and height, and the red, green, blue, and alpha of the pixel at the top left.</returns>
    private static (int Width, int Height, byte[] TopLeft) Draw(byte[] source, string fileName, int? width = null)
    {
        using var stream = new MemoryStream(source, false);
        using var rendered = CanvasNetViewer.Render(stream, fileName, new ViewerRenderOptions { Width = width });
        var surface = rendered.Surface;
        return (surface.Width, surface.Height, surface.GetRowSpanBytes(0)[..4].ToArray());
    }

    /// <summary>
    ///     Proves that a vector picture is drawn to pixels at the width asked for with its proportions kept, and that the
    ///     color of the drawing arrives in the pixels.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_Svg_DrawsPixelsAtRequestedWidthKeepingProportions()
    {
        // Act
        var natural = Draw(Encoding.UTF8.GetBytes(Svg), "picture.svg");
        var wide = Draw(Encoding.UTF8.GetBytes(Svg), "picture.svg", 800);

        // Assert: the drawing has the size of the picture, or the width asked for with the same proportions
        Assert.Equal((200, 100), (natural.Width, natural.Height));
        Assert.Equal((800, 400), (wide.Width, wide.Height));

        // The corner is the fill of the rectangle (red 0xCC, green 0x28, blue 0x40) and fully opaque
        Assert.Equal([0xCC, 0x28, 0x40, 0xFF], wide.TopLeft);
    }

    /// <summary>
    ///     Proves that the sources of diagrams (Mermaid, PlantUML, and Vega-Lite) are drawn to pixels from their text, so
    ///     that a Markdown fence of such a diagram can become a picture.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_DiagramSources_DrawMermaidPlantUmlAndVegaLite()
    {
        // Arrange
        const string mermaid = "graph LR\n  Commit --> Build --> Test\n";
        const string plantUml = "@start" + "uml\nAlice -> Bob: hello\n@end" + "uml\n";
        const string vegaLite =
            "{\"$schema\":\"https://vega.github.io/schema/vega-lite/v5.json\",\"width\":160,\"height\":80," +
            "\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]}," +
            "\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";

        // Act
        var diagrams = new[]
        {
            Draw(Encoding.UTF8.GetBytes(mermaid), "flow.mmd"),
            Draw(Encoding.UTF8.GetBytes(plantUml), "sequence.puml"),
            Draw(Encoding.UTF8.GetBytes(vegaLite), "chart.vl.json")
        };

        // Assert: each source gives a drawing with pixels
        Assert.All(diagrams, diagram => Assert.True(diagram.Width > 20 && diagram.Height > 20));
    }

    /// <summary>
    ///     Proves that raster pictures that the PDF library cannot embed as they are (a PNG with an alpha channel) and
    ///     formats that it does not read at all (a BMP) are decoded to pixels of the size of the picture, with the color of
    ///     the picture and the alpha channel that it had.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_RasterPictures_DecodesPngWithAlphaAndBmpToPixels()
    {
        // Act
        var translucent = Draw(TestPictures.Png(8, 4, TestPictures.PngColor.Rgba, 128), "picture.png");
        var opaque = Draw(TestPictures.Png(8, 4, TestPictures.PngColor.Rgb), "picture.png");
        var bitmap = Draw(TestPictures.Bmp(6, 3), "picture.bmp");

        // Assert: the size of the picture, the color of its pixels, and the alpha that the picture had
        Assert.Equal((8, 4), (translucent.Width, translucent.Height));
        Assert.Equal((8, 4), (opaque.Width, opaque.Height));
        Assert.Equal((6, 3), (bitmap.Width, bitmap.Height));
        Assert.InRange(opaque.TopLeft[0], 198, 202);
        Assert.InRange(translucent.TopLeft[3], 126, 130);
        Assert.Equal(255, opaque.TopLeft[3]);
        Assert.InRange(bitmap.TopLeft[0], 198, 202);
    }

    /// <summary>
    ///     Proves that a limit on the number of pixels that may be decoded is honored by a refusal that is reported as a
    ///     <see cref="ViewerException"/>, so that an enormous picture cannot exhaust memory.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_PixelLimit_RefusesLargerPictureWithViewerException()
    {
        // Arrange
        var picture = TestPictures.Png(64, 64, TestPictures.PngColor.Rgba);
        using var stream = new MemoryStream(picture, false);

        // Act / Assert: a picture of 4096 pixels is refused when at most 100 may be decoded
        var failure = Assert.Throws<ViewerException>(() =>
            CanvasNetViewer.Render(stream, "picture.png", new ViewerRenderOptions { MaxDecodedPixels = 100 }));
        Assert.False(string.IsNullOrWhiteSpace(failure.Code));
        Assert.False(string.IsNullOrWhiteSpace(failure.Message));
    }

    /// <summary>
    ///     Proves that a source that cannot be drawn (a diagram with a syntax error and a file that is not a picture) is
    ///     reported as a <see cref="ViewerException"/> with a code and a message, and not as another kind of exception.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_InvalidSources_AreReportedAsViewerExceptionWithCode()
    {
        // Arrange: a damaged vector picture, a diagram that is not Mermaid, and bytes that are no PNG
        var badSvg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect");
        var badDiagram = Encoding.UTF8.GetBytes("this is ->>> not a (diagram");
        var notPng = Encoding.UTF8.GetBytes("not a png file at all");

        // Act / Assert
        foreach (var (bytes, name) in new[] { (badSvg, "bad.svg"), (badDiagram, "bad.mmd"), (notPng, "bad.png") })
        {
            using var stream = new MemoryStream(bytes, false);
            var failure = Assert.Throws<ViewerException>(() => CanvasNetViewer.Render(stream, name, new ViewerRenderOptions()));
            Assert.False(string.IsNullOrWhiteSpace(failure.Code), name);
            Assert.False(string.IsNullOrWhiteSpace(failure.Message), name);
        }
    }
}
