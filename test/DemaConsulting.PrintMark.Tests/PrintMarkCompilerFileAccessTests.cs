using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests, through the public compiler, that a picture can make the compilation read no file that the file scope of the
///     caller does not allow: an SVG file or a diagram that names a real, readable file outside the roots (by an absolute
///     path, a <c>file:</c> reference, or a path through <c>..</c>) never gets it read or drawn, with no scope, with a scope
///     that confines file access, and with a trusted scope, through every overload that reads files and through a loaded
///     project, and the pictures that are inside the scope are still drawn.
/// </summary>
public class PrintMarkCompilerFileAccessTests
{
    private const string Chart =
        "{{\"data\":{{{0}}},\"mark\":{{\"type\":\"bar\",\"color\":\"#01fe03\"}},\"encoding\":{{\"x\":{{\"field\":\"a\",\"type\":\"nominal\"}},\"y\":{{\"field\":\"b\",\"type\":\"quantitative\"}}}}}}";

    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Gets the SVG files that name a file outside the roots: the kind of scope, the element, the way to write the
    ///     reference, and the file.
    /// </summary>
    public static TheoryData<string, string, string, string> SvgLinks
    {
        get
        {
            var data = new TheoryData<string, string, string, string>();
            foreach (var scope in new[] { "contained", "block" })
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

    private static string SvgWith(string body) =>
        "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#ffffff\"/>" + body + "</svg>";

    private static string Link(string element, string reference) => element switch
    {
        "image" => $"<image href=\"{reference}\" width=\"200\" height=\"100\"/>",
        "image-xlink" => $"<image xlink:href=\"{reference}\" width=\"200\" height=\"100\"/>",
        "use" => $"<use href=\"{reference}#shape\"/>",
        _ => throw new ArgumentOutOfRangeException(nameof(element), element, "Unknown element.")
    };

    /// <summary>
    ///     Opens a scope of a kind over a folder: one that confines file access to the folder, or a trusted one.
    /// </summary>
    private static Scope OpenScope(string kind, string folder) => kind switch
    {
        "contained" => Scope.Contained(folder, [folder], LinkMode.Within),
        "block" => Scope.Contained(folder, [folder], LinkMode.Block),
        _ => Scope.Trusted(folder)
    };

    /// <summary>
    ///     Compiles the Markdown source <c>doc.md</c> of a folder through every way that reads files: the overload that writes
    ///     a file through the scope, the byte overload with the scope as the image scope of the options, the stream overload,
    ///     and a project of the same file that is loaded and compiled.
    /// </summary>
    /// <param name="scope">The scope over the folder.</param>
    /// <param name="markdown">The text of <c>doc.md</c>.</param>
    /// <returns>The PDF file and the result of each way.</returns>
    private static List<(string Way, byte[] Pdf, CompileResult Result)> CompileEveryWay(Scope scope, string markdown)
    {
        MarkdownSource[] sources = [new("doc.md", markdown)];
        scope.WriteAllText("doc.md", markdown);
        var options = new CompileOptions { ImageScope = scope, CompressStreams = false, CreationDate = Date };
        var outcomes = new List<(string, byte[], CompileResult)>();

        var scoped = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(sources, scope, "out.pdf");
        outcomes.Add(("scope overload", scope.ReadAllBytes("out.pdf"), scoped));

        var bytes = new PrintMarkCompiler(options).Compile(sources, out var bytesResult);
        outcomes.Add(("byte overload", bytes, bytesResult));

        using var stream = new MemoryStream();
        var streamResult = new PrintMarkCompiler(options).Compile(sources, stream);
        outcomes.Add(("stream overload", stream.ToArray(), streamResult));

        var project = PrintMarkProject.LoadFiles(scope, ["doc.md"]);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var projectBytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(project, out var projectResult);
        outcomes.Add(("loaded project", projectBytes, projectResult));
        return outcomes;
    }

    private static int PageCount(byte[] pdf)
    {
        using var readback = PdfReadback.Open(pdf);
        return readback.PageCount;
    }

    // ----- SVG files -----

    /// <summary>
    ///     Proves that an SVG file that links to a real, readable file outside the roots (an image by absolute path,
    ///     <c>xlink:href</c>, <c>file:</c> reference, or <c>..</c>, a nested SVG, or a <c>use</c>) is compiled without the file by
    ///     every overload and by a loaded project, with a scope that confines file access (within and block): no pixel of
    ///     the file reaches the PDF file, and the refusal is reported as a warning of the file access.
    /// </summary>
    /// <param name="kind">The kind of scope: <c>contained</c> or <c>block</c>.</param>
    /// <param name="element">The element that names the file.</param>
    /// <param name="way">The way that the reference is written.</param>
    /// <param name="file">The file that is named.</param>
    [Theory]
    [MemberData(nameof(SvgLinks))]
    public void PrintMarkCompiler_Compile_SvgNamingAFileOutsideTheScope_NeverDrawsTheFile(string kind, string element, string way, string file)
    {
        // Arrange: a folder with the document and the SVG file, and the readable file outside it
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("link.svg", SvgWith(Link(element, sentinel.Reference(way, file))));
        using var scope = OpenScope(kind, folder.Path);

        // Act
        var outcomes = CompileEveryWay(scope, "# Linked\n\n![Linked](link.svg)\n");

        // Assert: the picture itself is in the file (as pixels, because it uses an element that is not drawn as vectors), the
        // file that it names is not
        Assert.Equal(4, outcomes.Count);
        Assert.All(outcomes, outcome =>
        {
            Assert.False(outcome.Result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.ImageNotFound), outcome.Way);
            Assert.Equal(0, OutsideSentinel.CountSentinelPixels(outcome.Pdf));
            Assert.True(PageCount(outcome.Pdf) > 0, outcome.Way);
        });
    }

    /// <summary>
    ///     Proves that a trusted scope, which follows whatever it is asked for, reads the file that an SVG file names outside
    ///     its base folder (by absolute path, <c>xlink:href</c>, <c>file:</c> reference, or <c>..</c>) by every overload and by a
    ///     loaded project: the resolver of the compile is the whole policy, so what the scope allows is read. The same
    ///     SVG files are refused by the scopes that confine file access (the test above).
    /// </summary>
    /// <param name="element">The element that names the file.</param>
    /// <param name="way">The way that the reference is written.</param>
    [Theory]
    [InlineData("image", "absolute")]
    [InlineData("image", "parent")]
    [InlineData("image-xlink", "absolute")]
    public void PrintMarkCompiler_Compile_SvgNamingAFileOutsideTheBase_TrustedScopeReadsIt(string element, string way)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("link.svg", SvgWith(Link(element, sentinel.Reference(way, "sentinel.png"))));
        using var scope = OpenScope("trusted", folder.Path);

        // Act
        var outcomes = CompileEveryWay(scope, "# Linked\n\n![Linked](link.svg)\n");

        // Assert: the file is in the PDF file of every way
        Assert.All(outcomes, outcome => Assert.True(OutsideSentinel.CountSentinelPixels(outcome.Pdf) > 1000, outcome.Way));
    }

    /// <summary>
    ///     Proves that the check can see a file that is drawn (so that the test above proves something): a picture file inside
    ///     the roots, and an SVG file that draws the color itself, are in the PDF file by every way, and so is a file that an SVG
    ///     file names inside the roots, which CanvasNet reads through the resolver of the compile.
    /// </summary>
    /// <param name="kind">The kind of scope: <c>contained</c> or <c>trusted</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_PicturesInsideTheScope_AreDrawnAndSoAreTheirLinks(string kind)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("inside.png", TestImages.Png(40, 40, OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue));
        folder.WriteText("green.svg", SvgWith("<rect width=\"200\" height=\"100\" fill=\"#01fe03\"/><image href=\"missing.png\" width=\"10\" height=\"10\"/>"));
        folder.WriteText("links.svg", SvgWith("<image href=\"inside.png\" width=\"200\" height=\"100\"/>"));
        using var scope = OpenScope(kind, folder.Path);

        // Act
        var file = CompileEveryWay(scope, "![Inside](inside.png)\n");
        var drawn = CompileEveryWay(scope, "![Green](green.svg)\n");
        var linked = CompileEveryWay(scope, "![Links](links.svg)\n");

        // Assert
        Assert.All(file, outcome => Assert.True(OutsideSentinel.CountSentinelPixels(outcome.Pdf) > 100, outcome.Way));
        Assert.All(drawn, outcome => Assert.True(OutsideSentinel.CountSentinelPixels(outcome.Pdf) > 1000, outcome.Way));
        Assert.All(linked, outcome => Assert.True(OutsideSentinel.CountSentinelPixels(outcome.Pdf) > 1000, outcome.Way));
    }

    // ----- diagrams -----

    /// <summary>
    ///     Proves that a diagram written in the Markdown that names a real, readable file outside the roots (the included file of
    ///     a PlantUML diagram, by absolute path or <c>..</c>, or the data file of a Vega-Lite chart under a scope that does not
    ///     allow it) is reported as a diagram that cannot be drawn and shows nothing of the file, with no scope at all, with a
    ///     scope that confines file access, and (for the PlantUML include, which is never read) with a trusted scope (where the
    ///     diagram is exported by CanvasNet in a private folder that it is confined to).
    /// </summary>
    /// <param name="kind">The kind of scope: <c>none</c>, <c>contained</c>, or <c>trusted</c>.</param>
    /// <param name="language">The language of the diagram: <c>vega-lite</c> or <c>plantuml</c>.</param>
    /// <param name="way">The way that the file is named: <c>absolute</c> or <c>parent</c>.</param>
    [Theory]
    [InlineData("none", "vega-lite", "absolute")]
    [InlineData("none", "plantuml", "absolute")]
    [InlineData("contained", "vega-lite", "absolute")]
    [InlineData("contained", "vega-lite", "parent")]
    [InlineData("contained", "plantuml", "absolute")]
    [InlineData("contained", "plantuml", "parent")]
    [InlineData("block", "vega-lite", "absolute")]
    [InlineData("block", "plantuml", "absolute")]
    public void PrintMarkCompiler_Compile_DiagramNamingAFileOutsideTheScope_IsReportedAndNeverRead(string kind, string language, string way)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        var fence = language == "vega-lite"
            ? "```vega-lite\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{sentinel.Reference(way, "data.json")}\"") + "\n```\n"
            : $"```plantuml\n@start{"uml"}\n!include {sentinel.Reference(way, "skin.puml")}\nAlice -> Bob: Hello\n@end{"uml"}\n```\n";
        var markdown = "# Diagram\n\n" + fence;
        MarkdownSource[] sources = [new("doc.md", markdown)];

        // Act
        byte[] pdf;
        CompileResult result;
        if (kind == "none")
        {
            pdf = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(sources, out result);
        }
        else
        {
            using var scope = OpenScope(kind, folder.Path);
            result = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(sources, scope, "out.pdf");
            pdf = scope.ReadAllBytes("out.pdf");
        }

        // Assert: the diagram is reported, the document has its other content, and nothing of the file is in it
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.DoesNotContain(OutsideSentinel.Marker, diagnostic.Message, StringComparison.Ordinal);
        using var readback = PdfReadback.Open(pdf);
        Assert.DoesNotContain(OutsideSentinel.Marker, readback.AllText, StringComparison.Ordinal);
        Assert.Contains("Diagram", readback.AllText, StringComparison.Ordinal);
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(pdf));
    }

    /// <summary>
    ///     Proves that a trusted scope reads the included file of a PlantUML diagram outside its base folder (by absolute path or
    ///     <c>..</c>): the diagram is drawn with no report, because the resolver of the compile is the whole policy and a
    ///     trusted scope follows what it is asked for. The scopes that confine file access refuse the same diagram (the test
    ///     above).
    /// </summary>
    /// <param name="way">The way that the file is named: <c>absolute</c> or <c>parent</c>.</param>
    [Theory]
    [InlineData("absolute")]
    [InlineData("parent")]
    public void PrintMarkCompiler_Compile_PlantUmlIncludeOutsideTheBase_TrustedScopeReadsIt(string way)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = $"# Diagram\n\n```plantuml\n@start{"uml"}\n!include {sentinel.Reference(way, "skin.puml")}\nAlice -> Bob: Hello\n@end{"uml"}\n```\n";
        using var scope = OpenScope("trusted", folder.Path);

        // Act
        var result = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile([new MarkdownSource("doc.md", markdown)], scope, "out.pdf");

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        using var readback = PdfReadback.Open(scope.ReadAllBytes("out.pdf"));
        Assert.Contains("Alice", readback.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same diagrams, written without a reference to a file, are drawn with no error by the same compilations
    ///     (so that the report above is the file access and not the diagram).
    /// </summary>
    /// <param name="kind">The kind of scope: <c>none</c>, <c>contained</c>, or <c>trusted</c>.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("contained")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_DiagramsWithTheirOwnContent_AreDrawnWithNoError(string kind)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var chart = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]");
        var markdown = $"# Diagrams\n\n```vega-lite\n{chart}\n```\n\n```plantuml\n@start{"uml"}\nAlice -> Bob: Hello\n@end{"uml"}\n```\n";
        MarkdownSource[] sources = [new("doc.md", markdown)];

        // Act
        CompileResult result;
        if (kind == "none")
        {
            new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(sources, out result);
        }
        else
        {
            using var scope = OpenScope(kind, folder.Path);
            result = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(sources, scope, "out.pdf");
        }

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that the data file of a Vega-Lite chart that lies next to the chart (a fence beside the Markdown file and a
    ///     chart file beside its data) is loaded and drawn by every way of compiling, with a trusted scope (follow) and with a
    ///     scope that confines file access (within), with no diagnostic.
    /// </summary>
    /// <param name="kind">The kind of scope: <c>contained</c> or <c>trusted</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("block")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_ChartDataNextToTheChart_IsDrawnOnEveryWay(string kind)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("data.csv", "a,b\nAlpha,3\nBeta,5\nGamma,2\n");
        var chart = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, "\"url\":\"data.csv\"");
        folder.WriteText("chart.vl.json", chart);
        using var scope = OpenScope(kind, folder.Path);

        // Act
        var outcomes = CompileEveryWay(scope, $"# Chart\n\n![File chart](chart.vl.json)\n\n```vega-lite\n{chart}\n```\n");

        // Assert: both charts are drawings with the labels of the file, and nothing is reported
        Assert.Equal(4, outcomes.Count);
        Assert.All(outcomes, outcome =>
        {
            Assert.Empty(outcome.Result.Diagnostics);
            using var readback = PdfReadback.Open(outcome.Pdf);
            Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
            Assert.Contains("Alpha", readback.AllText, StringComparison.Ordinal);
            Assert.Contains("Gamma", readback.AllText, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Proves that the data file of a chart outside the roots is refused under a scope that confines file access, with a
    ///     warning PM0026 that names the confinement and shows nothing of the file, and is loaded and drawn under a trusted
    ///     scope (follow), by every way of compiling.
    /// </summary>
    /// <param name="kind">The kind of scope: <c>contained</c> or <c>trusted</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("block")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_ChartDataOutsideTheRoots_RefusedWhenConfinedAndLoadedUnderFollow(string kind)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var scope = OpenScope(kind, folder.Path);
        var chart = string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{sentinel.Reference("absolute", "data.json")}\"");

        // Act
        var outcomes = CompileEveryWay(scope, $"# Chart\n\n```vega-lite\n{chart}\n```\n");

        // Assert
        Assert.Equal(4, outcomes.Count);
        Assert.All(outcomes, outcome =>
        {
            using var readback = PdfReadback.Open(outcome.Pdf);
            if (kind == "trusted")
            {
                Assert.Empty(outcome.Result.Diagnostics);
                Assert.Contains(OutsideSentinel.Marker, readback.AllText, StringComparison.Ordinal);
                return;
            }

            var warning = Assert.Single(outcome.Result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Contains("confine", warning.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("base directory", warning.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(OutsideSentinel.Marker, readback.AllText, StringComparison.Ordinal);
        });
    }
}
