using System.Text;
using DemaConsulting.CanvasNet.Files;
using DemaConsulting.CanvasNet.ImageSources;
using DemaConsulting.CanvasNet.MathMl;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.CanvasNet.Viewer.Imaging;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tests;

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
    ///     A drawn surface: its size and its pixels as straight (not premultiplied) RGBA bytes, row by row.
    /// </summary>
    /// <param name="Width">The width in pixels.</param>
    /// <param name="Height">The height in pixels.</param>
    /// <param name="Pixels">The pixels, four bytes (red, green, blue, alpha) each.</param>
    private sealed record Drawing(int Width, int Height, byte[] Pixels)
    {
        /// <summary>
        ///     Gets the red, green, blue, and alpha of the pixel at the top left.
        /// </summary>
        public byte[] TopLeft => Pixels[..4];

        /// <summary>
        ///     Counts the pixels that have exactly the given color and are fully opaque.
        /// </summary>
        /// <param name="red">The red level.</param>
        /// <param name="green">The green level.</param>
        /// <param name="blue">The blue level.</param>
        /// <returns>The number of pixels of that color.</returns>
        public int CountOpaque(byte red, byte green, byte blue)
        {
            var count = 0;
            for (var i = 0; i < Pixels.Length; i += 4)
            {
                if (Pixels[i] == red && Pixels[i + 1] == green && Pixels[i + 2] == blue && Pixels[i + 3] == 255)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        ///     Counts the distinct RGBA colors of the drawing.
        /// </summary>
        /// <returns>The number of distinct colors.</returns>
        public int DistinctColors()
        {
            var colors = new HashSet<uint>();
            for (var i = 0; i < Pixels.Length; i += 4)
            {
                colors.Add(BitConverter.ToUInt32(Pixels, i));
            }

            return colors.Count;
        }
    }

    /// <summary>
    ///     Draws a source and returns the pixel size and all pixels of the result.
    /// </summary>
    /// <param name="source">The bytes of the source file.</param>
    /// <param name="fileName">The name of the file, whose extension names the kind of source.</param>
    /// <param name="width">The wanted width in pixels, or null for the natural width of the source.</param>
    /// <returns>The drawing.</returns>
    private static Drawing Draw(byte[] source, string fileName, int? width = null)
    {
        using var stream = new MemoryStream(source, false);
        using var rendered = CanvasNetViewer.Render(stream, fileName, new ViewerRenderOptions { Width = width });
        var surface = rendered.Surface;
        var pixels = new byte[surface.Width * surface.Height * 4];
        for (var y = 0; y < surface.Height; y++)
        {
            surface.GetRowSpanBytes(y)[..(surface.Width * 4)].CopyTo(pixels.AsSpan(y * surface.Width * 4));
        }

        return new Drawing(surface.Width, surface.Height, pixels);
    }

    /// <summary>
    ///     Asserts that every pixel of a drawing is the given red, green, blue, and alpha.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="expected">The expected red, green, blue, and alpha of every pixel.</param>
    private static void AssertSolid(Drawing drawing, byte[] expected)
    {
        Assert.Equal(drawing.Width * drawing.Height * 4, drawing.Pixels.Length);
        for (var i = 0; i < drawing.Pixels.Length; i += 4)
        {
            Assert.Equal(expected, drawing.Pixels[i..(i + 4)]);
        }
    }

    /// <summary>
    ///     Proves that a vector picture is drawn to pixels at the width asked for with its proportions kept, and that the
    ///     color of the drawing arrives in the pixels.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_Svg_DrawsPixelsAtRequestedWidthKeepingProportions()
    {
        // Arrange: the bytes of a picture of 200 by 100 units
        var source = Encoding.UTF8.GetBytes(Svg);

        // Act
        var natural = Draw(source, "picture.svg");
        var wide = Draw(source, "picture.svg", 800);

        // Assert: the drawing has the size of the picture, or the width asked for with the same proportions
        Assert.Equal((200, 100), (natural.Width, natural.Height));
        Assert.Equal((800, 400), (wide.Width, wide.Height));

        // The corner is the fill of the rectangle (red 0xCC, green 0x28, blue 0x40) and fully opaque
        Assert.Equal([0xCC, 0x28, 0x40, 0xFF], wide.TopLeft);
    }

    /// <summary>
    ///     Proves that the sources of diagrams (Mermaid, PlantUML, and Vega-Lite) are drawn to pixels from their text, so
    ///     that a Markdown fence of such a diagram can become a picture: each drawing is not blank, has the distinctive
    ///     fill color of its renderer, and differs from the drawings of the other two.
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
        var flow = Draw(Encoding.UTF8.GetBytes(mermaid), "flow.mmd");
        var sequence = Draw(Encoding.UTF8.GetBytes(plantUml), "sequence.puml");
        var chart = Draw(Encoding.UTF8.GetBytes(vegaLite), "chart.vl.json");

        // Assert: each source gives a drawing of a useful size with many colors (shapes, lines, and anti-aliased text),
        // so it is not blank
        Assert.All(new[] { flow, sequence, chart }, diagram =>
        {
            Assert.True(diagram.Width > 20 && diagram.Height > 20);
            Assert.True(diagram.DistinctColors() > 50);
        });

        // The distinctive fill of each renderer: the node fill of Mermaid, the participant fill of PlantUML, and the bar
        // fill of Vega-Lite
        Assert.True(flow.CountOpaque(0xEC, 0xEC, 0xFF) > 1000);
        Assert.True(sequence.CountOpaque(0xE2, 0xE2, 0xF0) > 1000);
        Assert.True(chart.CountOpaque(0x4C, 0x78, 0xA8) > 1000);

        // The three drawings differ from each other in size
        Assert.Equal(3, new[] { flow, sequence, chart }.Select(diagram => (diagram.Width, diagram.Height)).Distinct().Count());
    }

    /// <summary>
    ///     Renders a source held in memory to SVG text through the public viewer operation for a stream and a logical location,
    ///     with no file and no resolver that holds anything, as PrintMark does for the diagram text that it draws as vector
    ///     graphics.
    /// </summary>
    /// <param name="fileName">The name of the source file, whose extension names the kind of source.</param>
    /// <param name="text">The text of the source.</param>
    /// <returns>The SVG text, and the width and height of the picture in pixels.</returns>
    private static (string Svg, int Width, int Height) ExportSvg(string fileName, string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), false);
        var svg = CanvasNetViewer.RenderSvg(stream, ContentLocation.Parse(fileName), new ViewerRenderOptions { Resources = new MemoryResources() });
        return (svg.Text, svg.Width, svg.Height);
    }

    /// <summary>
    ///     Renders a source that names files of a scratch folder to SVG, with every file that it names read through a
    ///     resolver: a scope that confines file access to the folder, or a trusted scope (the control of a test).
    /// </summary>
    /// <param name="scratch">The scratch folder: the only root of the confined scope, and the base folder of both.</param>
    /// <param name="fileName">The name of the source file, whose extension names the kind of source; it lies in the folder.</param>
    /// <param name="text">The text of the source.</param>
    /// <param name="allowAll">Whether the resolver is a trusted scope that follows every file (the control of a test), instead of a scope that confines file access to the folder.</param>
    /// <returns>The SVG text, and the width and height of the picture in pixels.</returns>
    private static (string Svg, int Width, int Height) ExportSvg(ScratchDirectory scratch, string fileName, string text, bool allowAll = false)
    {
        using var confined = allowAll ? null : Scope.Contained(scratch.Path, [scratch.Path], LinkMode.Within);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), false);
        var svg = CanvasNetViewer.RenderSvg(stream, ContentLocation.Parse(fileName), new ViewerRenderOptions { Resources = confined ?? scratch.Scope });
        return (svg.Text, svg.Width, svg.Height);
    }

    /// <summary>
    ///     Proves that the SVG text that CanvasNet returns for a stream and a logical location (<c>RenderSvg</c>) draws a
    ///     Mermaid, a PlantUML, and a Vega-Lite diagram and an SVG picture as vector graphics with the labels as text (and no
    ///     embedded picture), in memory with no file, at the size of their pixel drawing, with the same text on every run.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_VectorSources_SvgTextWithPathsAndLabelsAtTheNaturalSize()
    {
        // Arrange: a diagram of each kind and an SVG picture that links to a file
        const string mermaid = "flowchart LR\n  Commit --> Build --> Test\n";
        const string plantUml = "@start" + "uml\nAlice -> Bob: hello\n@end" + "uml\n";
        const string vegaLite =
            "{\"$schema\":\"https://vega.github.io/schema/vega-lite/v5.json\",\"title\":\"Totals\",\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]}," +
            "\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";
        var linking = Svg.Replace("</svg>", "<image href=\"missing.png\" width=\"10\" height=\"10\"/><text x=\"5\" y=\"20\">Label</text></svg>", StringComparison.Ordinal);
        var sources = new[]
        {
            ("flow.mmd", mermaid, "Commit"),
            ("sequence.puml", plantUml, "Alice"),
            ("chart.vl.json", vegaLite, "Totals"),
            ("picture.svg", linking, "Label")
        };

        foreach (var (fileName, text, label) in sources)
        {
            // Act
            var (svg, width, height) = ExportSvg(fileName, text);
            var (again, _, _) = ExportSvg(fileName, text);
            var pixels = Draw(Encoding.UTF8.GetBytes(text), fileName);

            // Assert: vector elements and the label as text, no raster picture, the pixel size, and the same text twice
            Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
            Assert.True(svg.Contains("<path", StringComparison.Ordinal) || svg.Contains("<rect", StringComparison.Ordinal));
            Assert.Contains($">{label}</text>", svg, StringComparison.Ordinal);
            Assert.DoesNotContain("data:image", svg, StringComparison.Ordinal);
            Assert.Equal((pixels.Width, pixels.Height), (width, height));
            Assert.Equal(svg, again);
        }

        // The diagram is drawn with paths
        Assert.Contains("<path", ExportSvg("flow.mmd", mermaid).Svg, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a picture reads the files that it names only through the resolver that it is given, and only the
    ///     files that the resolver allows: a Vega-Lite chart whose data file, and a PlantUML diagram whose included file, lies
    ///     inside the folder of a scope that confines file access is drawn with the content of the file, and the same sources that
    ///     name a real, readable file outside the folder (as an absolute path, a <c>file:</c> reference, or a path through
    ///     <c>..</c>) are refused with the error code <c>file-access-denied</c> and show nothing of the file.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_FileAccessThroughTheResolver_ReadsInsideAndDeniesOutsideFiles()
    {
        // Arrange: a folder that the policy allows with a data file and an included file that have unique content, and a
        // second folder, outside it, with the same kinds of files and other unique content
        using var outside = ScratchDirectory.Create("ots_outside_");
        using var scratch = ScratchDirectory.Create("ots_svg_");
        outside.WriteText("data.json", "[{\"a\":\"OUTSIDE-SENTINEL-7F3A91\",\"b\":28},{\"a\":\"OUTSIDE-SENTINEL-2\",\"b\":55}]");
        outside.WriteText("participants.puml", "participant OUTSIDE_SENTINEL_7F3A91\n");
        scratch.WriteText("data.json", "[{\"a\":\"INSIDE-5B2C\",\"b\":28},{\"a\":\"INSIDE-5B2D\",\"b\":55}]");
        scratch.WriteText("participants.puml", "participant INSIDE_5B2C\n");
        var outsideFolder = System.IO.Path.GetFileName(outside.Path);
        var outsideData = outside.PathOf("data.json").Replace('\\', '/');
        var outsideInclude = outside.PathOf("participants.puml").Replace('\\', '/');

        // Act and assert, inside: the files that the policy allows are read
        var chart = ExportSvg(scratch, "inside.vl.json", Chart("data.json")).Svg;
        var diagram = ExportSvg(scratch, "inside.puml", Diagram("participants.puml")).Svg;
        Assert.Contains("INSIDE-5B2C", chart, StringComparison.Ordinal);
        Assert.Contains("INSIDE_5B2C", diagram, StringComparison.Ordinal);

        // Act and assert, outside: every way to name the readable file outside the folder is refused, and nothing of it is in the output
        var references = new[] { ("absolute", outsideData, outsideInclude), ("file URI", FileUriOf(outsideData), FileUriOf(outsideInclude)), ("parent folder", $"../{outsideFolder}/data.json", $"../{outsideFolder}/participants.puml") };

        // Control: every reference is one that the renderer resolves (the chart shows the file when the policy allows all
        // files), so that a denial above is the policy and not a reference that names nothing
        using var control = ScratchDirectory.Create("ots_control_");
        foreach (var (kind, dataReference, _) in references)
        {
            var allowed = ExportSvg(control, "control.vl.json", Chart(dataReference), allowAll: true).Svg;
            Assert.True(allowed.Contains("OUTSIDE-SENTINEL", StringComparison.Ordinal), $"{kind}: the reference names no file");
        }

        foreach (var (kind, dataReference, includeReference) in references)
        {
            var chartError = Assert.Throws<ViewerException>(() => ExportSvg(scratch, "outside.vl.json", Chart(dataReference)));
            Assert.Equal("file-access-denied", chartError.Code);
            Assert.DoesNotContain("OUTSIDE-SENTINEL", chartError.Message + chartError.Hint, StringComparison.Ordinal);

            var (includeSvg, includeError) = TryExportSvg(scratch, "outside.puml", Diagram(includeReference));
            Assert.DoesNotContain("OUTSIDE_SENTINEL", (includeSvg ?? string.Empty) + includeError?.Message + includeError?.Hint, StringComparison.Ordinal);
            Assert.True(includeError is null || includeError.Code == "file-access-denied", $"{kind}: {includeError?.Code} {includeError?.Message}");
        }
    }

    /// <summary>
    ///     Exports a source like <see cref="ExportSvg(ScratchDirectory, string, string, bool)"/> and returns the viewer exception
    ///     instead of throwing it.
    /// </summary>
    /// <param name="scratch">The scratch folder: the only root of the file access policy.</param>
    /// <param name="fileName">The name of the source file, whose extension names the kind of source.</param>
    /// <param name="text">The text of the source.</param>
    /// <returns>The SVG text, or the exception when the viewer refused the source.</returns>
    private static (string? Svg, ViewerException? Error) TryExportSvg(ScratchDirectory scratch, string fileName, string text)
    {
        try
        {
            return (ExportSvg(scratch, fileName, text).Svg, null);
        }
        catch (ViewerException ex)
        {
            return (null, ex);
        }
    }

    /// <summary>
    ///     Makes the text of a Vega-Lite bar chart whose data is the file at a URL.
    /// </summary>
    /// <param name="url">The URL of the data file.</param>
    /// <returns>The text of the chart.</returns>
    private static string Chart(string url) =>
        "{\"data\":{\"url\":\"" + url + "\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";

    /// <summary>
    ///     Makes the <c>file:</c> reference of an absolute path with forward slashes, with exactly three slashes before the
    ///     path on every system (<c>file:///C:/dir/file</c>, <c>file:///dir/file</c>): a reference with four slashes names
    ///     no file that a renderer resolves.
    /// </summary>
    /// <param name="path">The absolute path with forward slashes.</param>
    /// <returns>The <c>file:</c> reference.</returns>
    private static string FileUriOf(string path) => "file:///" + path.TrimStart('/');

    /// <summary>
    ///     Makes the text of a PlantUML sequence diagram that includes a file.
    /// </summary>
    /// <param name="include">The path of the included file.</param>
    /// <returns>The text of the diagram.</returns>
    private static string Diagram(string include) => "@start" + "uml\n!include " + include + "\nAlice -> Bob: hello\n@end" + "uml\n";

    /// <summary>
    ///     Proves that a render of a stream with a resolver loads no file that the picture names when the resolver refuses it: a
    ///     picture of an SVG is left out with the note <c>image-access-denied</c>, and the data file of a chart and the file that a
    ///     diagram includes are refused with the error code <c>file-access-denied</c>, while the same render through a resolver
    ///     that allows them loads the same real files (so that the denial is the resolver), and that a render with no resolver
    ///     loads none at all. No folder and no file access policy is set: CanvasNet refuses to combine them with a resolver.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_NoFolderNoPolicy_LoadsOnlyWhatTheResolverAllows()
    {
        // Arrange: real files of unique content in a folder, and pictures that name them
        using var folder = ScratchDirectory.Create("ots_render_");
        folder.Write("sentinel.png", TestPictures.Png(8, 4, TestPictures.PngColor.Rgb));
        folder.WriteText("data.json", "[{\"a\":\"X\",\"b\":3}]");
        folder.WriteText("skin.puml", "skinparam ParticipantBackgroundColor #01fe03\n");
        var denying = folder.Scope.Filter(static _ => "the test allows no file");
        var picture = Encoding.UTF8.GetBytes(Svg.Replace("</svg>", "<image href=\"sentinel.png\" width=\"200\" height=\"100\"/></svg>", StringComparison.Ordinal));
        var chart = Encoding.UTF8.GetBytes("{\"data\":{\"url\":\"data.json\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}");
        var diagram = Encoding.UTF8.GetBytes("@start" + "uml\n!include skin.puml\nAlice -> Bob: hello\n@end" + "uml\n");

        // Act and assert, the picture: drawn with the image when the resolver allows it, left out with a note when it does not
        using var allowedPicture = RenderThrough(picture, "picture.svg", folder.Scope);
        using var deniedPicture = RenderThrough(picture, "picture.svg", denying);
        using var noResolverPicture = RenderThrough(picture, "picture.svg", null);
        Assert.DoesNotContain(allowedPicture.Diagnostics, note => note.Code == "image-access-denied");
        Assert.Contains(deniedPicture.Diagnostics, note => note.Code == "image-access-denied");
        Assert.NotEqual(PixelsOf(allowedPicture), PixelsOf(deniedPicture));
        Assert.Equal(PixelsOf(deniedPicture), PixelsOf(noResolverPicture));

        // Act and assert, the chart and the diagram: read when the resolver allows it, refused when it does not
        using var allowedChart = RenderThrough(chart, "chart.vl.json", folder.Scope);
        using var allowedDiagram = RenderThrough(diagram, "diagram.puml", folder.Scope);
        Assert.True(allowedChart.Surface.Width > 0 && allowedDiagram.Surface.Width > 0);
        var chartError = Assert.Throws<ViewerException>(() => RenderThrough(chart, "chart.vl.json", denying));
        var diagramError = Assert.Throws<ViewerException>(() => RenderThrough(diagram, "diagram.puml", denying));
        Assert.Equal("file-access-denied", chartError.Code);
        Assert.Equal("file-access-denied", diagramError.Code);
    }

    /// <summary>
    ///     Renders a stream at a logical location, with every file that the picture names read through a resolver.
    /// </summary>
    /// <param name="source">The bytes of the picture.</param>
    /// <param name="fileName">The name of the picture, whose extension names the kind of source.</param>
    /// <param name="resources">The resolver, or <see langword="null"/> for none (every reference is then a miss).</param>
    /// <returns>The rendered picture; the caller disposes it.</returns>
    private static ViewerImage RenderThrough(byte[] source, string fileName, IResourceResolver? resources)
    {
        using var stream = new MemoryStream(source, false);
        return CanvasNetViewer.Render(stream, ContentLocation.Parse(fileName), new ViewerRenderOptions { Resources = resources });
    }

    /// <summary>
    ///     Gets the pixels of a rendered picture.
    /// </summary>
    /// <param name="image">The rendered picture.</param>
    /// <returns>The straight RGBA bytes of every pixel, row by row.</returns>
    private static byte[] PixelsOf(ViewerImage image)
    {
        var surface = image.Surface;
        var pixels = new byte[surface.Width * surface.Height * 4];
        for (var y = 0; y < surface.Height; y++)
        {
            surface.GetRowSpanBytes(y)[..(surface.Width * 4)].CopyTo(pixels.AsSpan(y * surface.Width * 4));
        }

        return pixels;
    }

    /// <summary>
    ///     Proves that a diagram with a mistake exported as SVG is refused with a viewer exception that has an error code that
    ///     ends in <c>-error</c> and the line and column of the mistake.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_SyntaxError_CarriesLocation()
    {
        // Act
        var error = Assert.Throws<ViewerException>(() => ExportSvg("bad.mmd", "this is not ( a diagram\n"));

        // Assert
        Assert.EndsWith("-error", error.Code, StringComparison.Ordinal);
        Assert.Equal((1, 1), (error.Location?.Line, error.Location?.Column));
    }

    /// <summary>
    ///     Proves that <c>RenderPicture</c> returns SVG text for a vector source (an SVG picture, a Mermaid diagram) and pixels
    ///     for a raster picture, whatever the options, with the size that a pixel render gives, and that the picture owns the
    ///     pixels it returns.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_VectorAndRasterSources_SvgTextOrPixelsWithTheNaturalSize()
    {
        // Arrange
        var png = TestPictures.Png(8, 4, TestPictures.PngColor.Rgb);
        var vector = new[] { ("picture.svg", Encoding.UTF8.GetBytes(Svg)), ("flow.mmd", Encoding.UTF8.GetBytes("flowchart LR\n  A --> B\n")) };

        // Act and assert: vector sources give SVG text and no surface
        foreach (var (fileName, bytes) in vector)
        {
            using var stream = new MemoryStream(bytes, false);
            using var picture = CanvasNetViewer.RenderPicture(stream, ContentLocation.Parse(fileName), new ViewerRenderOptions { Resources = new MemoryResources() });
            var pixels = Draw(bytes, fileName);
            Assert.Equal(ViewerPictureKind.Vector, picture.Kind);
            Assert.StartsWith("<svg", picture.Svg, StringComparison.Ordinal);
            Assert.Null(picture.Surface);
            Assert.Equal((pixels.Width, pixels.Height), (picture.Width, picture.Height));
        }

        // Act and assert: a raster picture gives pixels of its own size and no SVG text
        using var pngStream = new MemoryStream(png, false);
        using var raster = CanvasNetViewer.RenderPicture(pngStream, ContentLocation.Parse("photo.png"), new ViewerRenderOptions { Resources = new MemoryResources() });
        Assert.Equal(ViewerPictureKind.Pixels, raster.Kind);
        Assert.Null(raster.Svg);
        Assert.Equal((8, 4), (raster.Surface!.Width, raster.Surface.Height));
    }

    /// <summary>
    ///     Proves that an SVG picture that links to files has them read through the resolver relative to the location of the
    ///     picture, in memory: a linked picture is embedded in the SVG text, a linked file that the resolver refuses (a path that
    ///     leaves the folder of a confined scope) stays as written and is reported with the note <c>image-access-denied</c>,
    ///     and a picture that links nothing is returned as it is.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_SvgLinks_ReadThroughTheResolverRelativeToThePicture()
    {
        // Arrange: a picture in memory under a folder, its linked picture beside it, and a file outside a confined scope
        using var outside = ScratchDirectory.Create("ots_outside_");
        outside.Write("secret.png", TestPictures.Png(8, 4, TestPictures.PngColor.Rgb));
        using var folder = ScratchDirectory.Create("ots_links_");
        using var confined = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var memory = new MemoryResources().Add("figs/photo.png", TestPictures.Png(8, 4, TestPictures.PngColor.Rgb));
        var resources = memory.Overlay(confined);
        var linking = Svg.Replace("</svg>", "<image href=\"photo.png\" width=\"10\" height=\"10\"/></svg>", StringComparison.Ordinal);
        var escaping = Svg.Replace("</svg>", $"<image href=\"{outside.PathOf("secret.png").Replace('\\', '/')}\" width=\"10\" height=\"10\"/></svg>", StringComparison.Ordinal);

        // Act
        using var linkedStream = new MemoryStream(Encoding.UTF8.GetBytes(linking), false);
        using var linked = CanvasNetViewer.RenderPicture(linkedStream, ContentLocation.Parse("figs/link.svg"), new ViewerRenderOptions { Resources = resources });
        using var escapingStream = new MemoryStream(Encoding.UTF8.GetBytes(escaping), false);
        using var escaped = CanvasNetViewer.RenderPicture(escapingStream, ContentLocation.Parse("figs/escape.svg"), new ViewerRenderOptions { Resources = resources });
        using var plainStream = new MemoryStream(Encoding.UTF8.GetBytes(Svg), false);
        using var plain = CanvasNetViewer.RenderPicture(plainStream, ContentLocation.Parse("figs/plain.svg"), new ViewerRenderOptions { Resources = resources });

        // Assert
        Assert.Contains("data:image/png", linked.Svg, StringComparison.Ordinal);
        Assert.DoesNotContain(linked.Diagnostics, note => note.Code is "image-access-denied" or "svg-image-unresolved");
        Assert.DoesNotContain("data:image", escaped.Svg, StringComparison.Ordinal);
        Assert.Contains(escaped.Diagnostics, note => note.Code == "image-access-denied");
        Assert.DoesNotContain("<image", plain.Svg, StringComparison.Ordinal);
        Assert.Empty(plain.Diagnostics);
    }

    /// <summary>
    ///     Proves that raster pictures that the PDF library cannot embed as they are (a PNG with an alpha channel) and
    ///     formats that it does not read at all (a BMP) are decoded to pixels of the size of the picture, with the color
    ///     of every pixel and the alpha channel that the picture had.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_RasterPictures_DecodesPngWithAlphaAndBmpToPixels()
    {
        // Arrange: a half transparent PNG, an opaque PNG, and a BMP, all of the solid color (200, 40, 60)
        var translucentSource = TestPictures.Png(8, 4, TestPictures.PngColor.Rgba, 128);
        var opaqueSource = TestPictures.Png(8, 4, TestPictures.PngColor.Rgb);
        var bitmapSource = TestPictures.Bmp(6, 3);

        // Act
        var translucent = Draw(translucentSource, "picture.png");
        var opaque = Draw(opaqueSource, "picture.png");
        var bitmap = Draw(bitmapSource, "picture.bmp");

        // Assert: the size of the picture, and in every pixel the complete color and the alpha that the picture had
        Assert.Equal((8, 4), (translucent.Width, translucent.Height));
        Assert.Equal((8, 4), (opaque.Width, opaque.Height));
        Assert.Equal((6, 3), (bitmap.Width, bitmap.Height));
        AssertSolid(translucent, [200, 40, 60, 128]);
        AssertSolid(opaque, [200, 40, 60, 255]);
        AssertSolid(bitmap, [200, 40, 60, 255]);
    }

    /// <summary>
    ///     Proves that a PNG file with Adam7 interlacing, which the PDF library cannot embed as it is, is decoded to pixels of
    ///     the size of the picture with the exact color of every pixel at its own position, fully opaque.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_InterlacedPng_DecodesEveryPixelToItsPosition()
    {
        // Arrange: a valid Adam7 file of 11 by 9 pixels, so that all seven passes hold pixels, each pixel of its own color
        var source = TestPictures.PngInterlaced(11, 9);

        // Act
        var drawing = Draw(source, "picture.png");

        // Assert: the size of the picture, and in every pixel the color written at that position and full opacity
        Assert.Equal((11, 9), (drawing.Width, drawing.Height));
        for (var y = 0; y < drawing.Height; y++)
        {
            for (var x = 0; x < drawing.Width; x++)
            {
                var offset = ((y * drawing.Width) + x) * 4;
                byte[] expected = [.. TestPictures.InterlacedPixel(x, y), 255];
                Assert.Equal(expected, drawing.Pixels[offset..(offset + 4)]);
            }
        }
    }

    /// <summary>
    ///     Proves that each raster format that PrintMark accepts (PNG, JPEG, GIF, BMP, and TIFF) is decoded to pixels of
    ///     the width and height of the picture.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_RasterFormats_DecodeToPixelsOfThePictureSize()
    {
        // Arrange: one picture of each format, every one of another size
        var pictures = new (byte[] Source, string Name, int Width, int Height)[]
        {
            (TestPictures.Png(8, 4, TestPictures.PngColor.Rgb), "picture.png", 8, 4),
            (TestPictures.Jpeg8By4(), "picture.jpg", 8, 4),
            (TestPictures.Gif(7, 5), "picture.gif", 7, 5),
            (TestPictures.Bmp(6, 3), "picture.bmp", 6, 3),
            (TestPictures.Tiff(5, 3), "picture.tif", 5, 3)
        };

        // Act
        var drawings = pictures.Select(picture => Draw(picture.Source, picture.Name)).ToList();

        // Assert: each drawing has the size of its picture
        Assert.Equal(pictures.Select(p => (p.Width, p.Height)), drawings.Select(d => (d.Width, d.Height)));
    }

    /// <summary>
    ///     Proves that each raster format that PrintMark accepts keeps the red, green, and blue of every pixel, and that a
    ///     picture without an alpha channel is fully opaque. The JPEG format is lossy, so its levels may differ by a few.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_RasterFormats_KeepTheColorOfEveryPixel()
    {
        // Arrange: one picture of each format in the solid color (200, 40, 60)
        var lossless = new (byte[] Source, string Name)[]
        {
            (TestPictures.Png(8, 4, TestPictures.PngColor.Rgb), "picture.png"),
            (TestPictures.Png(8, 4, TestPictures.PngColor.Rgba), "picture.png"),
            (TestPictures.Gif(7, 5), "picture.gif"),
            (TestPictures.Bmp(6, 3), "picture.bmp"),
            (TestPictures.Tiff(5, 3), "picture.tif")
        };

        // Act
        var drawings = lossless.Select(picture => Draw(picture.Source, picture.Name)).ToList();
        var jpeg = Draw(TestPictures.Jpeg8By4(), "picture.jpg");

        // Assert: the exact color and full opacity in every pixel of the lossless formats
        Assert.All(drawings, drawing => AssertSolid(drawing, [200, 40, 60, 255]));

        // The JPEG pixels are within three levels of the color and fully opaque
        for (var i = 0; i < jpeg.Pixels.Length; i += 4)
        {
            Assert.InRange(jpeg.Pixels[i], 197, 203);
            Assert.InRange(jpeg.Pixels[i + 1], 37, 43);
            Assert.InRange(jpeg.Pixels[i + 2], 57, 63);
            Assert.Equal(255, jpeg.Pixels[i + 3]);
        }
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
    ///     Proves the boundary of the pixel limit: a picture that has exactly as many pixels as the limit is drawn, and
    ///     the same picture is refused, with no drawing returned, when the limit is one pixel lower.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_PixelLimit_AtTheLimitDrawsAndOneBelowRefuses()
    {
        // Arrange: a picture of 8 by 4 pixels, 32 in all
        var picture = TestPictures.Png(8, 4, TestPictures.PngColor.Rgba);

        // Act: the limit equals the number of pixels
        using var atLimit = new MemoryStream(picture, false);
        using var drawn = CanvasNetViewer.Render(atLimit, "picture.png", new ViewerRenderOptions { MaxDecodedPixels = 32 });

        // Assert: the picture is drawn in full
        Assert.Equal((8, 4), (drawn.Surface.Width, drawn.Surface.Height));

        // Act / Assert: with the limit one pixel lower the call throws, so no drawing is returned
        using var belowLimit = new MemoryStream(picture, false);
        var failure = Assert.Throws<ViewerException>(() =>
            CanvasNetViewer.Render(belowLimit, "picture.png", new ViewerRenderOptions { MaxDecodedPixels = 31 }));
        Assert.False(string.IsNullOrWhiteSpace(failure.Code));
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

    /// <summary>
    ///     Proves that a source error carries the location of the problem in the source (the file, the line, and the
    ///     column) and, where the package has advice, a hint, which PrintMark puts into its diagnostic so that the author
    ///     can find and fix the problem.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_SourceErrors_CarryLocationAndHint()
    {
        // Arrange: a damaged vector picture, a text that is not a Mermaid diagram, and a Vega-Lite chart that is cut off
        var sources = new (string Text, string Name, string Code, int Line, int Column)[]
        {
            ("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect", "bad.svg", "corrupt-input", 1, 46),
            ("this is ->>> not a (diagram", "bad.mmd", "mermaid-error", 1, 1),
            ("{\"mark\": 5", "bad.vl.json", "vega-lite-error", 1, 11)
        };

        // Act / Assert: the code and the exact position of each error
        foreach (var (text, name, code, line, column) in sources)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), false);
            var failure = Assert.Throws<ViewerException>(() => CanvasNetViewer.Render(stream, name, new ViewerRenderOptions()));
            Assert.Equal(code, failure.Code);
            Assert.NotNull(failure.Location);
            Assert.Equal((name, line, column), (failure.Location.File, failure.Location.Line, failure.Location.Column));
        }

        // Act / Assert: an error with advice carries the hint
        using var diagram = new MemoryStream(Encoding.UTF8.GetBytes(sources[1].Text), false);
        var advised = Assert.Throws<ViewerException>(() => CanvasNetViewer.Render(diagram, "bad.mmd", new ViewerRenderOptions()));
        Assert.Contains("type keyword", advised.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Regression check (it verifies no requirement, because PrintMark does not draw PDF files itself): guards the CFF
    ///     output that external PDF consumers such as DocDown render. A PDF page whose text uses a subset of an OpenType
    ///     font with CFF outlines (embedded by PdfKit as a bare CID-keyed CFF program, <c>CIDFontType0C</c>, as PrintMark
    ///     writes it for the fonts of a theme) is drawn to pixels with the text visible and the rest of the page left as
    ///     the white background.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_PdfPageWithCffFontSubset_DrawsTheTextOnTheBackground()
    {
        // Arrange: a one-page document set in the CFF test font, subset when it is saved
        using var fontStream = typeof(CanvasNetTests).Assembly.GetManifestResourceStream("Fonts.PrintMarkTestCff-Regular.otf")
            ?? throw new InvalidOperationException("The embedded font 'PrintMarkTestCff-Regular.otf' is missing.");
        using var fontBuffer = new MemoryStream();
        fontStream.CopyTo(fontBuffer);
        var font = PdfEmbeddedFont.Load(fontBuffer.ToArray());
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        content.BeginText().SetFont(font, 72).MoveText(72, 600).ShowText("AVATAR", true).EndText();
        content.Finish();
        var pdf = document.ToArray();
        Assert.Contains("/CIDFontType0C", Encoding.Latin1.GetString(document.ToArray(new PdfSaveOptions { CompressStreams = false })), StringComparison.Ordinal);

        // Act
        var drawing = Draw(pdf, "page.pdf");

        // Assert: the page has the proportions of a US Letter page, its corner is the white background, and the glyphs
        // are drawn as dark pixels (neither a blank page nor a page that is all dark)
        Assert.Equal(612 * drawing.Height, 792 * drawing.Width);
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], drawing.TopLeft);
        var dark = 0;
        for (var i = 0; i < drawing.Pixels.Length; i += 4)
        {
            if (drawing.Pixels[i] < 0x60 && drawing.Pixels[i + 1] < 0x60 && drawing.Pixels[i + 2] < 0x60)
            {
                dark++;
            }
        }

        Assert.InRange(dark, 500, drawing.Width * drawing.Height / 4);
    }

    /// <summary>
    ///     Proves that a successful drawing lists the notes of the renderer about what it did not draw, so that PrintMark
    ///     can report them: a picture that an SVG embeds and that cannot be loaded is a warning and the rest is drawn.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_UnresolvedPicture_ListsDiagnosticAndDrawsTheRest()
    {
        // Arrange: an SVG with a red background and an embedded picture that cannot be found
        const string source =
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20\" height=\"20\">" +
            "<rect width=\"20\" height=\"20\" fill=\"#ff0000\"/><image href=\"missing.png\" width=\"10\" height=\"10\"/></svg>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source), false);

        // Act
        using var rendered = CanvasNetViewer.Render(stream, "picture.svg", new ViewerRenderOptions());

        // Assert: the drawing exists, and one note names the picture that was not drawn
        Assert.Equal((20, 20), (rendered.Surface.Width, rendered.Surface.Height));
        var note = Assert.Single(rendered.Diagnostics);
        Assert.Equal("svg-image-unresolved", note.Code);
        Assert.Contains("missing.png", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Draws a picture from memory with the options and returns the picture; the caller disposes it.
    /// </summary>
    private static ViewerPicture Picture(string name, byte[] bytes, ViewerRenderOptions? options = null)
    {
        using var stream = new MemoryStream(bytes, false);
        return CanvasNetViewer.RenderPicture(stream, ContentLocation.Parse(name), options);
    }

    /// <summary>
    ///     Reads the red, green, and blue of the pixel in the middle of a picture that is pixels.
    /// </summary>
    private static (byte Red, byte Green, byte Blue) Middle(ViewerPicture picture)
    {
        var surface = picture.Surface!;
        var row = surface.GetRowSpanBytes(surface.Height / 2);
        var x = surface.Width / 2 * 4;
        return (row[x], row[x + 1], row[x + 2]);
    }

    /// <summary>
    ///     Proves that a page of a PDF file, a slide of a PowerPoint presentation, a page of a Visio drawing (in a vsdx and
    ///     in a vsdm file), and an OpenSCAD model are drawn as pixels at the natural size of the page with the color of what
    ///     is on it, and that a MathML equation is SVG text, so that PrintMark can accept every kind that CanvasNet draws.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_PagedAndModelFormats_DrawPdfPptxVisioAndOpenScadAsPixels()
    {
        // Arrange: documents of two pages or slides each, the first one solid red-pink
        (string Name, byte[] Bytes, int Width, int Height)[] documents =
        [
            ("spec.pdf", TestFormats.Pdf(), TestFormats.PdfWidth, TestFormats.PdfHeight),
            ("deck.pptx", TestFormats.Pptx(), TestFormats.SlideWidth, TestFormats.SlideHeight),
            ("draw.vsdx", TestFormats.Vsdx(), 384, 288),
            ("macro.vsdm", TestFormats.Vsdx(), 384, 288)
        ];

        foreach (var (name, bytes, width, height) in documents)
        {
            // Act
            using var picture = Picture(name, bytes);

            // Assert
            Assert.Equal(ViewerPictureKind.Pixels, picture.Kind);
            Assert.Equal((width, height), (picture.Width, picture.Height));
            Assert.Equal(TestFormats.First, Middle(picture));
        }

        // A model is a shaded view, and an equation is SVG text
        using var model = Picture("model.scad", Encoding.UTF8.GetBytes(TestFormats.Scad()));
        Assert.Equal(ViewerPictureKind.Pixels, model.Kind);
        Assert.True(model.Width > 0 && model.Height > 0);
        using var equation = Picture("eq.mml", Encoding.UTF8.GetBytes("<math><mfrac><mi>a</mi><mi>b</mi></mfrac></math>"));
        Assert.Equal(ViewerPictureKind.Vector, equation.Kind);
        Assert.Contains("<svg", equation.Svg, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that CanvasNet names the file extensions that it draws, which PrintMark uses as the list of the kinds that it
    ///     accepts, and that the list has every kind that a document can show and not the extension of a file that it cannot
    ///     draw.
    /// </summary>
    [Fact]
    public void CanvasNet_Extensions_NameEveryKindThatPrintMarkAccepts()
    {
        // Act
        var extensions = CanvasNetViewer.Extensions;

        // Assert
        string[] accepted = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".svg", ".mmd", ".puml", ".vl.json", ".mml", ".pdf", ".pptx", ".vsdx", ".vsdm", ".scad"];
        Assert.All(accepted, extension => Assert.Contains(extension, extensions));
        Assert.DoesNotContain(".tex", extensions);
        Assert.DoesNotContain(".webp", extensions);
    }

    /// <summary>
    ///     Proves that the fragment of the link and the attributes choose the page, that the fragment wins over an attribute,
    ///     that a page that the file does not have and a value that cannot be used are refused with their error codes, and
    ///     that a parameter that the kind does not use is a warning note while the picture is drawn.
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_Fragments_ChoosePagesAndReportWhatIsNotUsed()
    {
        // Arrange
        var pdf = TestFormats.Pdf();

        // Act
        using var byFragment = Picture("spec.pdf", pdf, new ViewerRenderOptions { Fragment = "page=2" });
        using var byAttribute = Picture("spec.pdf", pdf, new ViewerRenderOptions { Attributes = [new("page", "2")] });
        using var fragmentWins = Picture("spec.pdf", pdf, new ViewerRenderOptions { Fragment = "page=1", Attributes = [new("page", "2")] });
        using var unused = Picture("spec.pdf", pdf, new ViewerRenderOptions { Fragment = "page=2&bogus=1" });
        var outOfRange = Assert.Throws<ViewerException>(() => Picture("spec.pdf", pdf, new ViewerRenderOptions { Fragment = "page=9" }));
        var invalid = Assert.Throws<ViewerException>(() => Picture("spec.pdf", pdf, new ViewerRenderOptions { Fragment = "page=abc" }));

        // Assert
        Assert.Equal(TestFormats.Second, Middle(byFragment));
        Assert.Equal(TestFormats.Second, Middle(byAttribute));
        Assert.Equal(TestFormats.First, Middle(fragmentWins));
        Assert.Equal(2, byFragment.Page);
        Assert.Equal(2, byFragment.PageCount);
        Assert.Empty(byFragment.Diagnostics);
        var note = Assert.Single(unused.Diagnostics);
        Assert.Equal("image-fragment-unknown-parameter", note.Code);
        Assert.Equal(ImageDiagnosticSeverity.Warning, note.Severity);
        Assert.Contains("bogus", note.Message, StringComparison.Ordinal);
        Assert.Equal("page-out-of-range", outOfRange.Code);
        Assert.Equal("image-fragment-invalid", invalid.Code);
    }

    /// <summary>
    ///     Proves that the options of a picture (the parameter of a chart, the theme, the scale, the size, and the background)
    ///     given as attributes change the drawing of a chart, a Mermaid diagram, and an equation, that the fragment form
    ///     of the same is the same drawing, that a size together with a scale and a value that is not a theme are refused,
    ///     that a parameter that the kind does not use is a warning note, and that an SVG file takes the scale but not the
    ///     background (which is left to the caller).
    /// </summary>
    [Fact]
    public void CanvasNet_RenderPicture_PictureOptions_ChangeTheDrawingOfDiagramsAndCharts()
    {
        // Arrange
        var chart = Encoding.UTF8.GetBytes(
            "{\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]},\"params\":[{\"name\":\"cutoff\",\"value\":2}],"
            + "\"transform\":[{\"filter\":\"datum.b > cutoff\"}],\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}");
        var flow = Encoding.UTF8.GetBytes("graph LR; A-->B");
        var svg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\"><rect width=\"100\" height=\"50\" fill=\"#0000ff\"/></svg>");

        // Act
        using var both = Picture("f.vl.json", chart);
        using var one = Picture("f.vl.json", chart, new ViewerRenderOptions { Attributes = [new("param-cutoff", "4")] });
        using var oneByFragment = Picture("f.vl.json", chart, new ViewerRenderOptions { Fragment = "param.cutoff=4" });
        using var plain = Picture("d.mmd", flow);
        using var dark = Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("theme", "dark")] });
        using var darkByFragment = Picture("d.mmd", flow, new ViewerRenderOptions { Fragment = "theme=dark" });
        using var half = Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("scale", "0.5")] });
        using var sized = Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("size", "200x100")] });
        using var tinted = Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("background", "red")] });
        using var fileScaled = Picture("e.svg", svg, new ViewerRenderOptions { Attributes = [new("scale", "2"), new("background", "red")] });
        using var unused = Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("page", "2")] });
        var conflict = Assert.Throws<ViewerException>(() => Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("size", "200x100"), new("scale", "2")] }));
        var badTheme = Assert.Throws<ViewerException>(() => Picture("d.mmd", flow, new ViewerRenderOptions { Attributes = [new("theme", "bogus")] }));

        // Assert
        Assert.NotEqual(both.Svg, one.Svg);
        Assert.Equal(one.Svg, oneByFragment.Svg);
        Assert.NotEqual(plain.Svg, dark.Svg);
        Assert.Equal(dark.Svg, darkByFragment.Svg);
        Assert.Equal((plain.Width / 2, plain.Height / 2), (half.Width, half.Height));
        Assert.Equal((200, 100), (sized.Width, sized.Height));
        Assert.Contains("#ff0000", tinted.Svg, StringComparison.Ordinal);
        Assert.Equal((200, 100), (fileScaled.Width, fileScaled.Height));
        Assert.DoesNotContain("#ff0000", fileScaled.Svg, StringComparison.Ordinal);
        Assert.Equal("image-fragment-unknown-parameter", Assert.Single(unused.Diagnostics).Code);
        Assert.Equal("usage-error", conflict.Code);
        Assert.Equal("image-fragment-invalid", badTheme.Code);
    }

    /// <summary>
    ///     Proves that CanvasNet reads TeX math and draws it as SVG with the row of the baseline: a fraction is text and paths
    ///     of the math font with a baseline inside the picture, display style is larger than inline style, the same input gives the
    ///     same SVG, an unsupported command is reported by name (and not dropped), a syntax error throws with a code and a
    ///     location, and a text above the limit is refused.
    /// </summary>
    [Fact]
    public void CanvasNet_ParseTex_RenderSvg_DrawsMathWithBaselineAndReportsProblems()
    {
        // Arrange
        var reports = new List<MathMlUnsupportedFeature>();

        // Act
        var inline = MathMlDocument.ParseTex("\\frac{a}{b} + x_1", MathMlDisplay.Inline).RenderSvg(null, TestContext.Current.CancellationToken);
        var block = MathMlDocument.ParseTex("\\frac{a}{b} + x_1", MathMlDisplay.Block).RenderSvg(null, TestContext.Current.CancellationToken);
        var again = MathMlDocument.ParseTex("\\frac{a}{b} + x_1", MathMlDisplay.Inline).RenderSvg(null, TestContext.Current.CancellationToken);
        MathMlDocument.ParseTex("x \\foo y").RenderSvg(new MathMlRenderOptions { UnsupportedFeatureHandler = reports.Add }, TestContext.Current.CancellationToken);
        var syntax = Assert.Throws<MathMlSyntaxException>(() => MathMlDocument.ParseTex("\\frac{a"));
        var tooLong = Assert.Throws<InvalidDataException>(() => MathMlDocument.ParseTex(new string('x', 100), MathMlDisplay.Inline, new MathMlOpenOptions { Limits = new MathMlLimits { MaxTextSize = 10 } }));

        // Assert
        Assert.InRange(inline.Baseline, 1, inline.Height - 1);
        Assert.Equal(inline.Height - inline.Baseline, inline.Descent);
        Assert.True(inline.Width > 10);
        Assert.Contains("<text", inline.ToSvgText(), StringComparison.Ordinal);
        Assert.Contains("<rect", inline.ToSvgText(), StringComparison.Ordinal);
        Assert.True(block.Height > inline.Height);
        Assert.Equal(inline.ToSvgText(), again.ToSvgText());
        Assert.Contains("\\foo", Assert.Single(reports).Message, StringComparison.Ordinal);
        Assert.Equal(MathMlDiagnosticCodes.TexSyntaxError, syntax.Code);
        Assert.True(syntax.Location.IsKnown);
        Assert.NotNull(tooLong);
    }

    /// <summary>
    ///     Proves that CanvasNet honors the cancellation token of <c>ViewerRenderOptions</c> and lets the cancellation through as
    ///     an <see cref="OperationCanceledException"/> (never as a <see cref="ViewerException"/>), for the SVG text of a diagram
    ///     and for its pixels, and that the same render with a live token works: PrintMark hands its token to CanvasNet and
    ///     relies on this to stop inside a long diagram.
    /// </summary>
    [Fact]
    public void CanvasNet_Render_CancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange: a Mermaid diagram, and a token that is cancelled
        var diagram = Encoding.UTF8.GetBytes("flowchart LR\n  A[Start] --> B{Check}\n");
        using var source = new CancellationTokenSource();
        source.Cancel();
        var cancelled = new ViewerRenderOptions { Resources = new MemoryResources(), CancellationToken = source.Token };
        var live = new ViewerRenderOptions { Resources = new MemoryResources(), CancellationToken = TestContext.Current.CancellationToken };

        // Act
        using var liveStream = new MemoryStream(diagram, false);
        var svg = CanvasNetViewer.RenderSvg(liveStream, ContentLocation.Parse("diagram.mmd"), live);

        // Assert: the live render draws, and the cancelled one throws the cancellation as it is, for both operations
        Assert.Contains("<svg", svg.Text, StringComparison.Ordinal);
        Assert.ThrowsAny<OperationCanceledException>(() =>
        {
            using var stream = new MemoryStream(diagram, false);
            CanvasNetViewer.RenderSvg(stream, ContentLocation.Parse("diagram.mmd"), cancelled);
        });
        Assert.ThrowsAny<OperationCanceledException>(() =>
        {
            using var stream = new MemoryStream(diagram, false);
            using var pixels = CanvasNetViewer.Render(stream, ContentLocation.Parse("diagram.mmd"), cancelled);
        });
    }
}
