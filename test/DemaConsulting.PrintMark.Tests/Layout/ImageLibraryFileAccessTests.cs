using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests that the image library gives a picture no way to read a file that the file scope does not allow: a picture
///     (an SVG file or a diagram) that names a real, readable file outside the roots of the scope (by an absolute path, a
///     <c>file:</c> reference, or a path through <c>..</c>) never gets it read or drawn, whether the library has no scope, a
///     scope that confines file access, or a trusted scope, and the pictures that are inside the scope are still drawn.
/// </summary>
public class ImageLibraryFileAccessTests
{
    private const string Chart =
        "{{\"data\":{{{0}}},\"mark\":{{\"type\":\"bar\",\"color\":\"#01fe03\"}},\"encoding\":{{\"x\":{{\"field\":\"a\",\"type\":\"nominal\"}},\"y\":{{\"field\":\"b\",\"type\":\"quantitative\"}}}}}}";

    private static readonly FigureStyle Style = FigureStyle.Default;

    /// <summary>
    ///     Gets the ways that an SVG file can name a file outside the roots: the element, the way to write the reference, and
    ///     the file, for a scope that confines file access and for a trusted scope.
    /// </summary>
    public static TheoryData<string, string, string, string> SvgLinks
    {
        get
        {
            var data = new TheoryData<string, string, string, string>();
            foreach (var scope in new[] { "contained", "trusted" })
            {
                data.Add(scope, "image", "absolute", "sentinel.png");
                data.Add(scope, "image", "file-uri", "sentinel.png");
                data.Add(scope, "image", "parent", "sentinel.png");
                data.Add(scope, "image-xlink", "absolute", "sentinel.png");
                data.Add(scope, "image", "absolute", "sentinel.svg");
                data.Add(scope, "use", "absolute", "sentinel.svg");
            }

            return data;
        }
    }

    /// <summary>
    ///     Gets the diagrams that name a file outside the roots and must never get it read: the scope, the language, and whether
    ///     the diagram is a file of the scope (else the text of a diagram written in the Markdown). A chart may read its data
    ///     file where the scope allows it (see the tests of the chart data), so a chart appears here only for the scopes that
    ///     do not allow the file.
    /// </summary>
    public static TheoryData<string, string, bool> Diagrams
    {
        get
        {
            var data = new TheoryData<string, string, bool>();
            foreach (var language in new[] { "vega-lite", "plantuml" })
            {
                data.Add("none", language, false);
                data.Add("contained", language, false);
                data.Add("contained", language, true);
                if (language == "plantuml")
                {
                    data.Add("trusted", language, false);
                    data.Add("trusted", language, true);
                }
            }

            return data;
        }
    }

    private static WorkspaceScope ScopeOf(string kind) => Enum.Parse<WorkspaceScope>(kind, true);

    private static string SvgWith(string body) =>
        "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#ffffff\"/>" + body + "</svg>";

    private static string Link(string element, string reference) => element switch
    {
        "image" => $"<image href=\"{reference}\" width=\"200\" height=\"100\"/>",
        "image-xlink" => $"<image xlink:href=\"{reference}\" width=\"200\" height=\"100\"/>",
        "use" => $"<use href=\"{reference}#shape\"/>",
        _ => throw new ArgumentOutOfRangeException(nameof(element), element, "Unknown element.")
    };

    private static PictureRef File(string path) =>
        new(path, null, path.EndsWith(".vl.json", StringComparison.Ordinal) ? ".vl.json" : System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static PictureRef Inline(string text, string extension) => new(null, text, extension, null, null, null);

    private static (string Text, string Extension) DiagramNaming(string language, string reference) => language == "vega-lite"
        ? (string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{reference}\""), ".vl.json")
        : ($"@start{"uml"}\n!include {reference}\nAlice -> Bob: Hello\n@end{"uml"}\n", ".puml");

    private static (string Text, string Extension) DiagramWithItsOwnContent(string language) => language == "vega-lite"
        ? (string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]"), ".vl.json")
        : ($"@start{"uml"}\n" + "skinparam ParticipantBackgroundColor #01fe03\nAlice -> Bob: Hello\n" + $"@end{"uml"}\n", ".puml");

    private static int Green(ViewerImage rendered)
    {
        var count = 0;
        for (var y = 0; y < rendered.Surface.Height; y++)
        {
            var row = rendered.Surface.GetRowSpanBytes(y);
            for (var x = 0; x + 3 < rendered.Surface.Width * 4; x += 4)
            {
                if (row[x] == OutsideSentinel.Red && row[x + 1] == OutsideSentinel.Green && row[x + 2] == OutsideSentinel.Blue && row[x + 3] == 255)
                {
                    count++;
                }
            }
        }

        return count;
    }

    // ----- the policy that CanvasNet runs under -----

    /// <summary>
    ///     Proves that the options of every render of CanvasNet carry the policy that denies every file and no folder to look
    ///     in, whatever the width, so that the library never relies on the default policy of CanvasNet (which allows every
    ///     local file).
    /// </summary>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(640)]
    public void ImageLibrary_PictureOptions_DenyEveryFileAndGiveNoFolder(int width)
    {
        // Act
        var options = ImageLibrary.PictureOptions(width);

        // Assert
        Assert.Same(ImageLibrary.PictureFileAccess, options.FileAccess);
        Assert.Equal("no-linked-files", options.FileAccess.Name);
        Assert.Null(options.Folder);
        Assert.Equal(width > 0 ? width : (int?)null, options.Width);
    }

    /// <summary>
    ///     Proves that the policy denies a real, readable file that a picture names even when CanvasNet is given a folder to
    ///     look in (which the library never does): the picture of an SVG is not drawn, the data file of a chart and the included
    ///     file of a diagram are refused. The same render under the default policy of CanvasNet reads the file, which shows that
    ///     the check can tell the two apart.
    /// </summary>
    /// <param name="kind">The kind of picture: <c>svg-image</c>, <c>vega-data</c>, or <c>plantuml-include</c>.</param>
    [Theory]
    [InlineData("svg-image")]
    [InlineData("vega-data")]
    [InlineData("plantuml-include")]
    public void ImageLibrary_PictureFileAccess_DeniesAFileThatCanvasNetIsAskedToLoad(string kind)
    {
        // Arrange: a picture that names a file of the folder that CanvasNet is told to look in
        using var sentinel = new OutsideSentinel();
        var (text, name) = kind switch
        {
            "svg-image" => (SvgWith("<image href=\"sentinel.png\" width=\"200\" height=\"100\"/>"), "picture.svg"),
            "vega-data" => (string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"url\":\"data.json\""), "picture.vl.json"),
            _ => ($"@start{"uml"}\n!include skin.puml\nAlice -> Bob: Hello\n@end{"uml"}\n", "picture.puml")
        };
        var denying = ImageLibrary.PictureOptions(0);
        var allowing = new ViewerRenderOptions { Folder = sentinel.FolderPath };
        var denyingWithFolder = new ViewerRenderOptions { Folder = sentinel.FolderPath, FileAccess = denying.FileAccess };

        // Act: the control reads the file; the policy of the library does not
        using var controlStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text), false);
        using var control = CanvasNetViewer.Render(controlStream, name, allowing);
        using var deniedStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text), false);
        ViewerImage? denied = null;
        ViewerException? refused = null;
        try
        {
            denied = CanvasNetViewer.Render(deniedStream, name, denyingWithFolder);
        }
        catch (ViewerException ex)
        {
            refused = ex;
        }

        using var deniedImage = denied;

        // Assert
        Assert.True(Green(control) > 100, "the control draws the file under the default policy");
        if (kind == "svg-image")
        {
            Assert.NotNull(deniedImage);
            Assert.Equal(0, Green(deniedImage));
            Assert.Contains(deniedImage.Diagnostics, note => note.Code == "image-access-denied");
        }
        else
        {
            Assert.NotNull(refused);
            Assert.Equal("file-access-denied", refused.Code);
        }
    }

    // ----- SVG files -----

    /// <summary>
    ///     Proves that an SVG file of the scope that links to a real, readable file outside its roots (an image by absolute
    ///     path, <c>xlink:href</c>, <c>file:</c> reference, or <c>..</c>, a nested SVG, or a <c>use</c>) is drawn without the
    ///     file, in a scope that confines file access and in a trusted scope: no pixel of the file reaches the PDF file.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>contained</c> or <c>trusted</c>.</param>
    /// <param name="element">The element that names the file.</param>
    /// <param name="way">The way that the reference is written.</param>
    /// <param name="file">The file that is named.</param>
    [Theory]
    [MemberData(nameof(SvgLinks))]
    public void ImageLibrary_TryGetPicture_SvgNamingAFileOutsideTheRoots_NeverDrawsTheFile(string scope, string element, string way, string file)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        workspace.WriteText("link.svg", SvgWith(Link(element, sentinel.Reference(way, file))));

        // Act
        var found = workspace.Library.TryGetPicture(File("link.svg"), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);
        var pdf = workspace.Pdf("![Linked](link.svg)\n");

        // Assert: the picture is there (pixels, because it uses an element that is not drawn as vectors) and has none of the file
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Image);
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(pdf.Bytes));
    }

    /// <summary>
    ///     Proves that the check of the PDF file can see the file when it is drawn (so that the tests above prove something),
    ///     that a picture file inside the roots is drawn in every kind of scope that has files, and that a file that an SVG file
    ///     names is not loaded even when it is inside the roots: CanvasNet is given the bytes of the picture only.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>contained</c> or <c>trusted</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("trusted")]
    public void ImageLibrary_TryGetPicture_PicturesInsideTheRoots_AreDrawnAndTheirLinksAreNot(string scope)
    {
        // Arrange: a green picture inside the roots, an SVG that draws green itself (and is drawn as pixels because of an
        // image that is missing), and an SVG that names the green picture inside the roots
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        workspace.Write("inside.png", TestImages.Png(40, 40, OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue));
        workspace.WriteText("green.svg", SvgWith("<rect width=\"200\" height=\"100\" fill=\"#01fe03\"/><image href=\"missing.png\" width=\"10\" height=\"10\"/>"));
        workspace.WriteText("links.svg", SvgWith("<image href=\"inside.png\" width=\"200\" height=\"100\"/>"));

        // Act
        var file = workspace.Pdf("![Inside](inside.png)\n");
        var drawn = workspace.Pdf("![Green](green.svg)\n");
        var linked = workspace.Pdf("![Links](links.svg)\n");

        // Assert
        Assert.True(OutsideSentinel.CountSentinelPixels(file.Bytes) > 100);
        Assert.True(OutsideSentinel.CountSentinelPixels(drawn.Bytes) > 1000);
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(linked.Bytes));
    }

    // ----- diagrams -----

    /// <summary>
    ///     Proves that a diagram that names a real, readable file outside the roots (the data file of a Vega-Lite chart, the
    ///     included file of a PlantUML diagram, by absolute path, <c>file:</c> reference (Vega-Lite), or <c>..</c>) is a problem that is
    ///     reported and never draws the file, whether the library has no scope, a scope that confines file access, or a trusted
    ///     scope (where the diagram is exported by CanvasNet in a private folder that it is confined to), for the text of a
    ///     diagram in the Markdown and for a file of the scope.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>none</c>, <c>contained</c>, or <c>trusted</c>.</param>
    /// <param name="language">The language of the diagram: <c>vega-lite</c> or <c>plantuml</c>.</param>
    /// <param name="asFile">Whether the diagram is a file of the scope.</param>
    [Theory]
    [MemberData(nameof(Diagrams))]
    public void ImageLibrary_TryGetPicture_DiagramNamingAFileOutsideTheRoots_IsRefusedAndNeverRead(string scope, string language, bool asFile)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        var file = language == "vega-lite" ? "data.json" : "skin.puml";
        foreach (var way in language == "vega-lite" ? new[] { "absolute", "file-uri", "parent" } : new[] { "absolute", "parent" })
        {
            var reference = sentinel.Reference(way, file);
            Assert.DoesNotContain("////", reference, StringComparison.Ordinal);
            var (text, extension) = DiagramNaming(language, reference);
            if (asFile)
            {
                workspace.WriteText("named" + extension, text);
            }

            var source = asFile ? File("named" + extension) : Inline(text, extension);

            // Act
            var found = workspace.Library.TryGetPicture(source, FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);

            // Assert: the diagram cannot be drawn, so there is no picture, and nothing of the file is in the message
            Assert.False(found, $"{way}: the diagram was drawn");
            Assert.NotNull(problem);
            Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
            Assert.DoesNotContain(OutsideSentinel.Marker, problem.Message, StringComparison.Ordinal);
            Assert.Null(picture);
        }
    }

    /// <summary>
    ///     Proves that a PlantUML include that is written as a <c>file:</c> reference, which PlantUML does not take as the path
    ///     of a file, never gets the file read: whether the diagram is drawn or refused, nothing of the file is in it.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>none</c>, <c>contained</c>, or <c>trusted</c>.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("contained")]
    [InlineData("trusted")]
    public void ImageLibrary_TryGetPicture_PlantUmlIncludeAsFileUri_NeverReadsTheFile(string scope)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        var (text, extension) = DiagramNaming("plantuml", sentinel.Reference("file-uri", "skin.puml"));

        // Act
        var found = workspace.Library.TryGetPicture(Inline(text, extension), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out _);
        var pdf = workspace.Pdf($"```plantuml\n{text}```\n");

        // Assert: the included file would have made the participants green
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(pdf.Bytes));
        if (found && picture.Drawing is { } drawing)
        {
            var green = new Rgb(OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue);
            Assert.DoesNotContain(drawing.Ops.OfType<VectorPath>(), path => path.Fill == green || path.Stroke == green);
        }
    }

    /// <summary>
    ///     Proves that the same diagrams are drawn when they name no file (so that the refusal above is the file access and
    ///     not the diagram), in every kind of scope.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>none</c>, <c>contained</c>, or <c>trusted</c>.</param>
    /// <param name="language">The language of the diagram: <c>vega-lite</c> or <c>plantuml</c>.</param>
    [Theory]
    [InlineData("none", "vega-lite")]
    [InlineData("contained", "vega-lite")]
    [InlineData("trusted", "vega-lite")]
    [InlineData("none", "plantuml")]
    [InlineData("contained", "plantuml")]
    [InlineData("trusted", "plantuml")]
    public void ImageLibrary_TryGetPicture_DiagramWithItsOwnContent_IsDrawn(string scope, string language)
    {
        // Arrange
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        var (text, extension) = DiagramWithItsOwnContent(language);

        // Act
        var found = workspace.Library.TryGetPicture(Inline(text, extension), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert: a drawing through every scope (the private scratch folder is open whatever the scope), with no reason
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.FallbackReason);
    }

    // ----- the data file of a chart -----

    private static string DrawnText(Picture picture) =>
        string.Join('|', picture.Drawing!.Ops.OfType<VectorText>().Select(run => run.Text));

    private static LinkMode ModeOf(string scope) => scope == "block" ? LinkMode.Block : LinkMode.Within;

    private static string ChartAt(string address) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{address}\"");

    /// <summary>
    ///     Proves that the data file of a chart that lies next to it is loaded and drawn where the file scope allows it:
    ///     anywhere under a trusted scope (follow) and inside the roots under a scope that confines file access (within), for
    ///     a chart written in the Markdown (the file is next to the Markdown file) and for a chart that is a file (the data
    ///     file is next to the chart, in a subfolder).
    /// </summary>
    /// <param name="scope">The kind of scope: <c>trusted</c> or <c>contained</c>.</param>
    /// <param name="asFile">Whether the chart is a file of the scope (else a fence in the Markdown).</param>
    [Theory]
    [InlineData("trusted", false)]
    [InlineData("trusted", true)]
    [InlineData("contained", false)]
    [InlineData("contained", true)]
    [InlineData("block", false)]
    [InlineData("block", true)]
    public void ImageLibrary_TryGetPicture_ChartDataNextToTheChart_IsLoadedAndDrawn(string scope, bool asFile)
    {
        // Arrange: the data is in a CSV file, with labels that only the file has
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        var folder = asFile ? "charts/" : string.Empty;
        workspace.WriteText(folder + "data.csv", "a,b\nAlpha,3\nBeta,5\nGamma,2\n");
        var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"url\":\"data.csv\"");
        if (asFile)
        {
            workspace.WriteText("charts/chart.vl.json", text);
        }

        var source = asFile ? File("charts/chart.vl.json") : Inline(text, ".vl.json");

        // Act
        var found = workspace.Library.TryGetPicture(source, FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert: a drawing with the labels of the file
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.FallbackReason);
        Assert.Contains("Alpha", DrawnText(picture), StringComparison.Ordinal);
        Assert.Contains("Gamma", DrawnText(picture), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that two identical fenced charts in Markdown files of different folders, each naming <c>data.csv</c>
    ///     relative to its own file, each draw the CSV of their own folder (the remembered source, data files, and picture
    ///     are not shared across folders), and that a folder without the file does not inherit the picture of the other.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>trusted</c> or <c>contained</c>.</param>
    [Theory]
    [InlineData("trusted")]
    [InlineData("contained")]
    public void ImageLibrary_TryGetPicture_IdenticalChartFencesInTwoFolders_EachReadItsOwnData(string scope)
    {
        // Arrange: the same fence text, a CSV of its own in two folders, and none in a third
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        workspace.WriteText("one/data.csv", "a,b\nAlpha,3\nBeta,5\n");
        workspace.WriteText("two/data.csv", "a,b\nZulu,3\nYankee,5\n");
        workspace.WriteText("three/placeholder.txt", "no data here");
        var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"url\":\"data.csv\"");

        // Act
        var first = workspace.Library.TryGetPicture(Inline(text, ".vl.json"), "one/doc.md", 200, Style, FontLibrary.Default, out var onePicture, out var oneProblem);
        var second = workspace.Library.TryGetPicture(Inline(text, ".vl.json"), "two/doc.md", 200, Style, FontLibrary.Default, out var twoPicture, out var twoProblem);
        var third = workspace.Library.TryGetPicture(Inline(text, ".vl.json"), "three/doc.md", 200, Style, FontLibrary.Default, out _, out var threeProblem);
        var firstAgain = workspace.Library.TryGetPicture(Inline(text, ".vl.json"), "one/doc.md", 200, Style, FontLibrary.Default, out var againPicture, out _);

        // Assert: each folder draws its own labels; the folder without data is a problem; the first folder still draws its own
        Assert.True(first, oneProblem?.Message);
        Assert.True(second, twoProblem?.Message);
        Assert.Contains("Alpha", DrawnText(onePicture), StringComparison.Ordinal);
        Assert.DoesNotContain("Zulu", DrawnText(onePicture), StringComparison.Ordinal);
        Assert.Contains("Zulu", DrawnText(twoPicture), StringComparison.Ordinal);
        Assert.DoesNotContain("Alpha", DrawnText(twoPicture), StringComparison.Ordinal);
        Assert.False(third);
        Assert.NotNull(threeProblem);
        Assert.True(firstAgain);
        Assert.Contains("Alpha", DrawnText(againPicture), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the data file of a chart outside the roots is refused with a message that names the confinement (not
    ///     "no base directory") under a scope that confines file access and with no scope, and is loaded and drawn under a
    ///     trusted scope (follow), for an absolute path and for a path through <c>..</c>.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>none</c>, <c>contained</c>, or <c>trusted</c>.</param>
    /// <param name="way">The way that the file is named: <c>absolute</c> or <c>parent</c>.</param>
    [Theory]
    [InlineData("none", "absolute")]
    [InlineData("contained", "absolute")]
    [InlineData("contained", "parent")]
    [InlineData("block", "absolute")]
    [InlineData("block", "parent")]
    [InlineData("trusted", "absolute")]
    [InlineData("trusted", "parent")]
    public void ImageLibrary_TryGetPicture_ChartDataOutsideTheRoots_RefusedWhenConfinedAndLoadedWhenTrusted(string scope, string way)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var workspace = new FigureWorkspace(ScopeOf(scope));
        var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{sentinel.Reference(way, "data.json")}\"");

        // Act
        var found = workspace.Library.TryGetPicture(Inline(text, ".vl.json"), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        if (scope == "trusted")
        {
            Assert.True(found, problem?.Message);
            Assert.NotNull(picture.Drawing);
            Assert.Contains(OutsideSentinel.Marker, DrawnText(picture), StringComparison.Ordinal);
            return;
        }

        Assert.False(found);
        Assert.NotNull(problem);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
        Assert.Contains("confine", problem.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("base directory", problem.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(OutsideSentinel.Marker, problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the pixel route (a library whose export is unavailable, so the chart is drawn into pixels) loads the
    ///     data file that the scope approved beside the chart and draws it, under every scope that allows the file.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>trusted</c>, <c>contained</c>, or <c>block</c>.</param>
    [Theory]
    [InlineData("trusted")]
    [InlineData("contained")]
    [InlineData("block")]
    public void ImageLibrary_TryGetPicture_ChartDataOnThePixelRoute_ApprovedFileIsLoaded(string scope)
    {
        // Arrange: a library whose export is unavailable, over a scope with the data file beside the chart
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("data.csv", "a,b\nAlpha,3\nBeta,5\nGamma,2\n");
        using var contained = scope == "trusted" ? null : Scope.Contained(scratch.Path, [scratch.Path], ModeOf(scope));
        var library = new ImageLibrary(contained ?? scratch.Scope, [], null, (_, _, _) => SvgExportResult.Unavailable("test: pixels"));
        var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"url\":\"data.csv\"");

        // Act
        var found = library.TryGetPicture(Inline(text, ".vl.json"), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert: pixels (no drawing), and the chart was drawn, which it cannot be without its data file
        Assert.True(found, problem?.Message);
        Assert.Null(picture.Drawing);
        Assert.NotNull(picture.Image);
        Assert.Equal("test: pixels", picture.FallbackReason);
    }

    /// <summary>
    ///     Proves that the data file of a chart that is reached through a link out of the roots, or is a hard link to a file
    ///     outside them, is refused by a scope that confines file access (within and block) with a message that names the
    ///     confinement and has none of the file, and is loaded by a trusted scope (follow): the file scope decides on the file
    ///     that is really opened, not on the path that is written.
    /// </summary>
    /// <param name="mode">The way that the file is reached: <c>folder-link</c> (a junction, or a symbolic link off Windows, to a folder outside the root), <c>file-link</c> (a symbolic link to a file outside), or <c>hard-link</c> (a hard link to a file outside).</param>
    /// <param name="scope">The kind of scope: <c>contained</c>, <c>block</c>, or <c>trusted</c>.</param>
    [Theory]
    [InlineData("folder-link", "contained")]
    [InlineData("folder-link", "block")]
    [InlineData("folder-link", "trusted")]
    [InlineData("file-link", "contained")]
    [InlineData("file-link", "block")]
    [InlineData("file-link", "trusted")]
    [InlineData("hard-link", "contained")]
    [InlineData("hard-link", "block")]
    [InlineData("hard-link", "trusted")]
    public void ImageLibrary_TryGetPicture_ChartDataThroughALinkOutOfTheRoots_RefusedWhenConfinedAndLoadedWhenFollowing(string mode, string scope)
    {
        // Arrange: a root folder with links to a data file (or a folder) that lies outside it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("outside/data.csv", $"a,b\n{OutsideSentinel.Marker},3\nOther,5\n");
        scratch.CreateFolder("root");
        var (kind, link, address) = mode switch
        {
            "folder-link" => (OperatingSystem.IsWindows() ? LinkKind.Junction : LinkKind.SymbolicLinkFolder, "root/linked", "linked/data.csv"),
            "file-link" => (LinkKind.SymbolicLinkFile, "root/data.csv", "data.csv"),
            _ => (LinkKind.HardLink, "root/data.csv", "data.csv")
        };
        GateLink(scratch, kind, link, mode == "folder-link" ? "outside" : "outside/data.csv");
        var root = scratch.PathOf("root");
        using var confined = scope == "trusted" ? Scope.Trusted(root) : Scope.Contained(root, ["."], ModeOf(scope));
        var library = new ImageLibrary(confined, []);
        var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{address}\"");

        // Act
        var found = library.TryGetPicture(Inline(text, ".vl.json"), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        if (scope == "trusted")
        {
            Assert.True(found, problem?.Message);
            Assert.Contains(OutsideSentinel.Marker, DrawnText(picture), StringComparison.Ordinal);
            return;
        }

        Assert.False(found, "the file outside the roots was read through a link");
        Assert.NotNull(problem);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
        Assert.Contains("confine", problem.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(OutsideSentinel.Marker, problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link inside the roots that stays inside is followed by the within scope and refused by the block
    ///     scope (the link modes apply to the data file as they do to an image), and that the data file reached without a link is
    ///     loaded by both.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>contained</c> (within) or <c>block</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("block")]
    public void ImageLibrary_TryGetPicture_ChartDataThroughALinkInsideTheRoots_FollowedByWithinRefusedByBlock(string scope)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("root/real/data.csv", "a,b\nAlpha,3\nBeta,5\n");
        GateLink(scratch, OperatingSystem.IsWindows() ? LinkKind.Junction : LinkKind.SymbolicLinkFolder, "root/to-real", "root/real");
        using var confined = Scope.Contained(scratch.PathOf("root"), ["."], ModeOf(scope));
        var library = new ImageLibrary(confined, []);

        // Act
        var direct = library.TryGetPicture(Inline(ChartAt("real/data.csv"), ".vl.json"), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var directPicture, out var directProblem);
        var linked = library.TryGetPicture(Inline(ChartAt("to-real/data.csv"), ".vl.json"), FigureWorkspace.Source, 200, Style, FontLibrary.Default, out var linkedPicture, out _);

        // Assert
        Assert.True(direct, directProblem?.Message);
        Assert.Contains("Alpha", DrawnText(directPicture), StringComparison.Ordinal);
        Assert.Equal(scope == "contained", linked);
        if (linked)
        {
            Assert.Contains("Alpha", DrawnText(linkedPicture), StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Creates a link in a scratch folder, skipping the test when the machine cannot create the kind and failing it
    ///     when the run requires the kind (<c>FILESCOPE_REQUIRE_LINKS=1</c>, as in CI).
    /// </summary>
    private static void GateLink(ScratchDirectory scratch, LinkKind kind, string link, string target)
    {
        if (!scratch.CanCreateLink(kind, out var reason))
        {
            if (ScratchDirectory.IsLinkRequired(kind))
            {
                Assert.Fail(reason);
            }

            Assert.Skip(reason);
        }

        Assert.True(scratch.TryCreateLink(kind, link, target, out _, out reason), reason);
    }

    /// <summary>
    ///     Proves that a chart whose data file is refused is no picture but a Warning PM0026 that names the confinement, and
    ///     that the strict layout stage makes it an error (so a strict build fails on a chart that cannot be drawn), while a
    ///     chart with its data file inside the roots is drawn with no diagnostic.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_ChartDataRefused_IsPM0026AndStrictMakesItAnError()
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var workspace = new FigureWorkspace(WorkspaceScope.Contained);
        var markdown = "# Title\n\n```vega-lite\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{sentinel.Reference("absolute", "data.json")}\"") + "\n```\n";

        // Act
        var layout = workspace.Layout(markdown);
        var strict = PrintMarkCompiler.ApplyStrictToLayout(layout.Diagnostics, true);

        // Assert
        var warning = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("confine", warning.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict, d => d.Code == DiagnosticCodes.DiagramRenderFailed).Severity);
    }
}
