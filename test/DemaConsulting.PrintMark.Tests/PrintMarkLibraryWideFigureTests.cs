using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests, through the public compiler, of the figures whose pictures are far wider or taller than a surface holds (the
///     design views of SysML2Tools are tens of thousands of units wide): they are placed at the size they have on the page and
///     never dropped for being large, as drawings when the translator can draw them and as pixels at the placed width when
///     it cannot, under every way of giving the compiler its files and in memory, with the same bytes every time, a PDF/A
///     file that passes its checks, and a diagnostic for each figure that fails, not one for all of them.
/// </summary>
public class PrintMarkLibraryWideFigureTests
{
    private const string Figures = "# Wide\n\n![Wide](img/wide.svg)\n\n![Wide](img/wide.svg){width=600px}\n\n![Wide](img/wide.svg){width=100%}\n";

    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Gets the ways of giving the compiler its files that provide the picture.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" };

    /// <summary>
    ///     Makes a wide SVG that the translator cannot draw (a pattern), so that it is pixels.
    /// </summary>
    private static string Pattern(int width, int height) =>
        ImageLibraryWidePictureTests.WideSvg(width, height)
            .Replace("<defs>", "<defs><pattern id=\"g\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#ffc\"/></pattern>", StringComparison.Ordinal)
            .Replace("fill=\"#fff\"", "fill=\"url(#g)\"", StringComparison.Ordinal);

    private static CompileOptions Options(IResourceResolver? resources, PdfALevel? pdfa = null) =>
        new() { Resources = resources, CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static Scope ScopeOf(string mode, string folder) => mode switch
    {
        "trusted" => Scope.Trusted(folder),
        "block" => Scope.Contained(folder, [folder], LinkMode.Block),
        _ => Scope.Contained(folder, [folder], LinkMode.Within)
    };

    /// <summary>
    ///     Compiles a document of one Markdown file and one SVG file the way of a mode.
    /// </summary>
    private static (byte[] Pdf, CompileResult Result) CompileMode(string mode, string svg, string markdown = Figures, PdfALevel? pdfa = null)
    {
        MarkdownSource[] sources = [new("docs/a.md", markdown)];
        var bytes = Encoding.UTF8.GetBytes(svg);
        using var folder = ScratchDirectory.Create("printmark_test_");
        switch (mode)
        {
            case "trusted":
            case "within":
            case "block":
                folder.Write("docs/img/wide.svg", bytes);
                using (var scope = ScopeOf(mode, folder.Path))
                {
                    var pdf = new PrintMarkCompiler(Options(scope, pdfa)).Compile(sources, out var result);
                    return (pdf, result);
                }

            case "memory":
                using (var output = new MemoryStream())
                {
                    var result = new PrintMarkCompiler(Options(new MemoryResources().Add("docs/img/wide.svg", bytes), pdfa)).Compile(sources, output);
                    return (output.ToArray(), result);
                }

            case "memory-over-scope":
                folder.Write("docs/img/wide.svg", bytes);
                using (var scope = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within))
                {
                    var pdf = new PrintMarkCompiler(Options(new MemoryResources().Overlay(scope), pdfa)).Compile(sources, out var result);
                    return (pdf, result);
                }

            default:
                var memory = new MemoryResources().Add("docs/img/wide.svg", bytes).Recording();
                var inMemory = new PrintMarkCompiler(Options(memory, pdfa)).Compile(sources, out var recorded);
                return (inMemory, recorded);
        }
    }

    /// <summary>
    ///     Gets the width and height in pixels of every image object of a PDF file, in the order of the file.
    /// </summary>
    private static List<(int Width, int Height)> ImageSizes(PdfReadback pdf)
    {
        var sizes = new List<(int, int)>();
        foreach (Match image in Regex.Matches(pdf.Raw, @"<<(?:(?!>>).)*?/Subtype\s*/Image(?:(?!>>).)*?>>", RegexOptions.Singleline, TimeSpan.FromSeconds(5)))
        {
            var width = Regex.Match(image.Value, @"/Width\s+(\d+)", RegexOptions.None, TimeSpan.FromSeconds(5));
            var height = Regex.Match(image.Value, @"/Height\s+(\d+)", RegexOptions.None, TimeSpan.FromSeconds(5));
            if (width.Success && height.Success)
            {
                sizes.Add((int.Parse(width.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(height.Groups[1].Value, CultureInfo.InvariantCulture)));
            }
        }

        return sizes;
    }

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Source}:{d.Line} {d.Message}"));

    // ----- a drawing at any natural size -----

    /// <summary>
    ///     Proves that the figures of the issue (a 12000 by 600 SVG with a marker and a label filter, with no width, a width of
    ///     600 pixels, and the full width) are all drawn as vectors under every way of giving the compiler its files: no figure
    ///     is dropped, nothing is reported, no image object is in the file, and the label is text.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkLibrary_WideFigures_WideSvg_EveryFileAccess_IsDrawnAsVectors(string mode)
    {
        // Act
        var (pdf, result) = CompileMode(mode, ImageLibraryWidePictureTests.WideSvg(12000, 600));

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(ImageSizes(readback));
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
        Assert.Equal(3, Regex.Matches(readback.FoldedAllText, "Wide diagram", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
    }

    /// <summary>
    ///     Proves that the same bytes come out every time for a wide drawing and for wide pixels, and that the file does not
    ///     depend on the way the files were given.
    /// </summary>
    /// <param name="pattern">Whether the picture is pixels.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkLibrary_WideFigures_WideSvg_SameBytesEveryRun(bool pattern)
    {
        // Arrange
        var svg = pattern ? Pattern(46446, 3870) : ImageLibraryWidePictureTests.WideSvg(46446, 3870);

        // Act
        var first = CompileMode("memory", svg).Pdf;
        var second = CompileMode("memory", svg).Pdf;
        var trusted = CompileMode("trusted", svg).Pdf;
        var overlay = CompileMode("memory-over-scope", svg).Pdf;

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(first, trusted);
        Assert.Equal(first, overlay);
    }

    /// <summary>
    ///     Proves that a diagram written in the Markdown that is far wider than a surface holds is drawn as vectors by a compiler
    ///     with no resolver at all (it reads no file), with nothing reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WideFigures_WideDiagram_NoResolver_IsDrawnAsVectors()
    {
        // Arrange: 120 boxes in a row
        var chain = string.Join(" --> ", Enumerable.Range(1, 120).Select(i => string.Create(CultureInfo.InvariantCulture, $"N{i}[Node number {i} with its label]")));
        var markdown = "# Chain\n\n```mermaid {caption=\"A long chain\"}\nflowchart LR\n  " + chain + "\n```\n";

        // Act
        var pdf = new PrintMarkCompiler(Options(null)).Compile([new MarkdownSource("docs/a.md", markdown)], out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(ImageSizes(readback));
        Assert.Contains("Node number 120", readback.FoldedAllText, StringComparison.Ordinal);
    }

    // ----- pixels at the placed width -----

    /// <summary>
    ///     Proves that a wide picture that has to be pixels (the SVG paints with a pattern) is not dropped: it is pixels at the
    ///     width it is placed at times 300 dpi (1950 pixels for the width of the page, 1875 for 600 pixels, never the natural
    ///     12000), under every way of giving the compiler its files, and each figure has its own PM0038 warning with its line.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkLibrary_WideFigures_WideSvgWithPattern_EveryFileAccess_PixelsAtThePlacedWidth(string mode)
    {
        // Act
        var (pdf, result) = CompileMode(mode, Pattern(12000, 600));

        // Assert: three figures, three warnings at three lines, and no figure dropped
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotDecodable);
        var warnings = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.VectorFallback).ToList();
        Assert.Equal([3, 5, 7], warnings.Select(d => d.Line).Order().Select(line => line!.Value));
        Assert.All(warnings, d => Assert.Equal("docs/a.md", d.Source));
        Assert.All(warnings, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Info);
        using var readback = PdfReadback.Open(pdf);
        var sizes = ImageSizes(readback);
        Assert.Contains((1950, 98), sizes);
        Assert.Contains((1875, 94), sizes);
        Assert.All(sizes, size => Assert.True(size.Width <= 1950, $"{size}"));
    }

    /// <summary>
    ///     Proves that the pictures of the sizes of real design views (46446 by 3870) and a very tall one (3870 by 46446) are
    ///     pixels at the placed size too, within the limits, never refused for their natural size.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WideFigures_VeryWideAndVeryTallSvgWithPattern_PixelsWithinTheLimits()
    {
        // Arrange
        var markdown = "# Sizes\n\n![Wide](img/wide.svg)\n\n![Tall](img/tall.svg)\n";
        MarkdownSource[] sources = [new("docs/a.md", markdown)];
        var resources = new MemoryResources()
            .Add("docs/img/wide.svg", Encoding.UTF8.GetBytes(Pattern(46446, 3870)))
            .Add("docs/img/tall.svg", Encoding.UTF8.GetBytes(Pattern(3870, 46446)));

        // Act
        var pdf = new PrintMarkCompiler(Options(resources)).Compile(sources, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.ImageNotDecodable or DiagnosticCodes.ImageNotFound);
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.VectorFallback));
        using var readback = PdfReadback.Open(pdf);
        var sizes = ImageSizes(readback);
        Assert.Equal(2, sizes.Count);
        Assert.All(sizes, size => Assert.True(size.Width <= 8192 && size.Height <= 8192 && (long)size.Width * size.Height <= ImageLibrary.MaxVectorPixels, $"{size}"));
        Assert.Contains(sizes, size => size.Width > size.Height);
        Assert.Contains(sizes, size => size.Height > size.Width);
    }

    // ----- extreme proportions -----

    /// <summary>
    ///     Gets the ways of giving the compiler its files with the extreme shapes: one unit across and far more than 8192 high,
    ///     and the same on its side, that the translator cannot draw (a pattern fill).
    /// </summary>
    public static TheoryData<string, int, int> ExtremeShapes()
    {
        var data = new TheoryData<string, int, int>();
        foreach (var mode in new[] { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" })
        {
            foreach (var (width, height) in new[] { (1, 10000), (10000, 1), (1, 1000000), (1000000, 1) })
            {
                data.Add(mode, width, height);
            }
        }

        return data;
    }

    /// <summary>
    ///     Proves that a picture with an extreme shape that the translator refuses (the repro of the review: one unit across, 10000
    ///     high, with a pattern fill) is never dropped: it is an image within what a surface holds, with no PM0025 and no other
    ///     problem than the warning that it is pixels, under every way of giving the compiler its files.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    /// <param name="width">The natural width.</param>
    /// <param name="height">The natural height.</param>
    [Theory]
    [MemberData(nameof(ExtremeShapes))]
    public void PrintMarkLibrary_WideFigures_ExtremeShapeWithFilter_EveryFileAccess_IsNeverDropped(string mode, int width, int height)
    {
        // Act
        var (pdf, result) = CompileMode(mode, ImageLibraryWidePictureTests.ThinSvg(width, height), "# Thin\n\n![Thin](img/wide.svg)\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.ImageNotDecodable or DiagnosticCodes.ImageNotFound or DiagnosticCodes.DiagramRenderFailed);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        using var readback = PdfReadback.Open(pdf);
        var size = Assert.Single(ImageSizes(readback));
        Assert.InRange(size.Width, 1, 8192);
        Assert.InRange(size.Height, 1, 8192);
        Assert.True((long)size.Width * size.Height <= ImageLibrary.MaxVectorPixels, $"{size}");
        Assert.Equal(1, height > width ? size.Width : size.Height);
    }

    /// <summary>
    ///     Proves that a strict project fails for an extreme picture only because it is pixels (PM0038 as an error), never for a
    ///     size that CanvasNet refuses (no PM0025), and that the figure is still in the file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WideFigures_ExtremeShapeWithFilter_StrictFailsOnlyForThePixels()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("img/wide.svg", ImageLibraryWidePictureTests.ThinSvg(1, 10000));
        folder.WriteText("a.md", "# Thin\n\n![Thin](img/wide.svg)\n");
        using var scope = Scope.Trusted(folder.Path);

        // Act
        var pdf = new PrintMarkCompiler(Options(null)).Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var result);

        // Assert
        Assert.False(result.Success, Describe(result));
        Assert.All(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), d => Assert.Equal(DiagnosticCodes.VectorFallback, d.Code));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.ImageNotDecodable or DiagnosticCodes.ImageNotFound);
        using var readback = PdfReadback.Open(pdf);
        Assert.Single(ImageSizes(readback));
    }

    /// <summary>
    ///     Proves that a document with an extreme tall and an extreme wide picture is a valid PDF/A-3 file for every level and
    ///     passes the accessibility check, and that the same bytes come out every time.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_WideFigures_ExtremeShapes_PdfAAndPdfUaPassAndTheBytesAreTheSame(PdfALevel level)
    {
        // Arrange
        var markdown = "# Thin\n\n![Tall view](img/tall.svg)\n\n![Wide view](img/wide.svg)\n";
        var resources = new MemoryResources()
            .Add("docs/img/tall.svg", Encoding.UTF8.GetBytes(ImageLibraryWidePictureTests.ThinSvg(1, 10000)))
            .Add("docs/img/wide.svg", Encoding.UTF8.GetBytes(ImageLibraryWidePictureTests.ThinSvg(10000, 1)));

        // Act
        var pdf = new PrintMarkCompiler(Options(resources, level)).Compile([new MarkdownSource("docs/a.md", markdown)], out var result);
        var again = new PrintMarkCompiler(Options(resources, level)).Compile([new MarkdownSource("docs/a.md", markdown)], out _);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding or DiagnosticCodes.ImageNotDecodable);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(PdfAChecker.Check(readback.Document));
        Assert.Empty(readback.AccessibilityIssues);
        Assert.Equal(2, ImageSizes(readback).Count);
        Assert.Equal(pdf, again);
    }

    // ----- strict -----

    /// <summary>
    ///     Proves that a strict project fails for the figures that are pixels (a warning that is an error) and for nothing else,
    ///     and that the notes (Information) stay what they are, while the same figures drawn as vectors pass a strict build.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WideFigures_WideSvg_StrictFailsOnlyForWarnings()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("img/wide.svg", Pattern(12000, 600));
        folder.WriteText("img/vector.svg", ImageLibraryWidePictureTests.WideSvg(12000, 600));
        folder.WriteText("a.md", Figures);
        folder.WriteText("b.md", Figures.Replace("img/wide.svg", "img/vector.svg", StringComparison.Ordinal));
        using var scope = Scope.Trusted(folder.Path);
        var compiler = new PrintMarkCompiler(Options(null));

        // Act
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var pixels);
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["b.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var vectors);
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides(), TestContext.Current.CancellationToken), out var lax);

        // Assert
        Assert.False(pixels.Success, Describe(pixels));
        Assert.Equal(3, pixels.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.All(pixels.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), d => Assert.Equal(DiagnosticCodes.VectorFallback, d.Code));
        Assert.True(vectors.Success, Describe(vectors));
        Assert.DoesNotContain(vectors.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(lax.Success, Describe(lax));
        Assert.Equal(3, lax.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning));
    }

    // ----- one diagnostic for each place -----

    /// <summary>
    ///     Proves that figures that fail in the same way are reported one by one, each at its own file and line: three missing
    ///     pictures in two files are three diagnostics (they were one before, because their message was the same).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WideFigures_ThreeFailingFigures_InTwoFiles_AreThreeDiagnostics()
    {
        // Arrange
        MarkdownSource[] sources =
        [
            new("docs/a.md", "# A\n\n![One](img/gone.svg)\n\nText.\n\n![Two](img/gone.svg)\n"),
            new("docs/b.md", "# B\n\n![Three](img/gone.svg)\n")
        ];

        // Act
        new PrintMarkCompiler(Options(new MemoryResources())).Compile(sources, out var result);

        // Assert
        var missing = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.ImageNotFound).ToList();
        Assert.Equal(3, missing.Count);
        Assert.Equal([("docs/a.md", 3), ("docs/a.md", 7), ("docs/b.md", 3)], missing.Select(d => (d.Source!, d.Line!.Value)).Order());
    }

    // ----- conformance -----

    /// <summary>
    ///     Proves that a document with a wide drawing and wide pixels is a valid PDF/A-3 file for every level and passes the
    ///     accessibility check (PDF/UA): the figures have their alternative text and the file is tagged.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_WideFigures_PdfAAndPdfUaPass(PdfALevel level)
    {
        // Arrange
        var markdown = "# Wide\n\n![Vector view](img/vector.svg)\n\n![Pixel view](img/wide.svg)\n";
        var resources = new MemoryResources()
            .Add("docs/img/vector.svg", Encoding.UTF8.GetBytes(ImageLibraryWidePictureTests.WideSvg(46446, 3870)))
            .Add("docs/img/wide.svg", Encoding.UTF8.GetBytes(Pattern(46446, 3870)));

        // Act
        var pdf = new PrintMarkCompiler(Options(resources, level)).Compile([new MarkdownSource("docs/a.md", markdown)], out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(PdfAChecker.Check(readback.Document));
        Assert.Empty(readback.AccessibilityIssues);
        Assert.Single(ImageSizes(readback));
    }

    /// <summary>
    ///     Proves that a picture whose declared size is beyond what any drawing has (30 million units) is the one refusal for
    ///     size: reported as PM0025 for its own line, with a message that does not advise a smaller width, and the document is
    ///     still made.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WideFigures_NaturalSizeBeyondTheBound_IsRefusedWithoutUselessAdvice()
    {
        // Arrange
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"30000000\" height=\"600\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></svg>";
        var resources = new MemoryResources().Add("docs/img/huge.svg", Encoding.UTF8.GetBytes(svg));

        // Act
        var pdf = new PrintMarkCompiler(Options(resources)).Compile([new MarkdownSource("docs/a.md", "# H\n\n![Huge](img/huge.svg){width=600px}\n")], out var result);

        // Assert
        var refusal = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotDecodable);
        Assert.Equal(("docs/a.md", 3), (refusal.Source, refusal.Line!.Value));
        Assert.Contains("huge.svg", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("at most 8000000", refusal.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("smaller width", refusal.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(pdf);
    }
}
