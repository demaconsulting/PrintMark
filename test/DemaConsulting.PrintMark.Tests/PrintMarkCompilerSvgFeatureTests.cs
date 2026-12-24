using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests, through the public compiler, of the SVG features that stay vector drawings: an SVG file with a style sheet, a
///     clip path, <c>use</c>, a linear and a radial gradient (also with stop opacity), and embedded PNG and JPEG images is drawn
///     as vectors (no PM0038, a shading, a clip, an image) under every way of giving the compiler its files and in memory; a
///     composition that links a PNG and a PDF page reads them through the resolver, and a link outside the roots is refused
///     and never read; the PDF/A and PDF/UA checks pass, and the same input gives the same bytes.
/// </summary>
public class PrintMarkCompilerSvgFeatureTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Gets an SVG picture that uses a style sheet, a clip path, <c>use</c>, a linear and a radial gradient, and embedded images.
    /// </summary>
    internal static readonly string Features = BuildFeatures();

    /// <summary>
    ///     Gets the ways of giving the compiler its files that provide every file.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" };

    private static string BuildFeatures()
    {
        var png = SvgTestKit.DataUri(TestImages.Png(40, 20, 30, 120, 200), "image/png");
        var jpeg = SvgTestKit.DataUri(TestImages.Jpeg(30, 30), "image/jpeg");
        var alpha = SvgTestKit.DataUri(TestImages.PngTranslucent(8, 8), "image/png");
        return "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"400\" height=\"160\" viewBox=\"0 0 400 160\">"
            + "<style>.frame{fill:#eef3fb;stroke:#2060c0;stroke-width:2}.label{font-family:Arial;font-size:14px;fill:#223}#fade{stroke:none}</style>"
            + "<defs>"
            + "<linearGradient id=\"sky\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"#2060c0\"/><stop offset=\"1\" stop-color=\"#ffffff\"/></linearGradient>"
            + "<radialGradient id=\"glow\" gradientUnits=\"userSpaceOnUse\" cx=\"330\" cy=\"60\" r=\"40\"><stop offset=\"0\" stop-color=\"#ffcc00\"/><stop offset=\"1\" stop-color=\"#ffcc00\" stop-opacity=\"0\"/></radialGradient>"
            + "<clipPath id=\"window\"><rect x=\"150\" y=\"20\" width=\"100\" height=\"60\" rx=\"8\"/></clipPath>"
            + "<g id=\"badge\"><circle cx=\"10\" cy=\"10\" r=\"8\"/><rect x=\"6\" y=\"6\" width=\"8\" height=\"8\" fill=\"#fff\"/></g>"
            + "</defs>"
            + "<rect class=\"frame\" x=\"1\" y=\"1\" width=\"398\" height=\"158\" rx=\"6\"/>"
            + "<rect id=\"fade\" x=\"10\" y=\"10\" width=\"120\" height=\"70\" fill=\"url(#sky)\"/>"
            + $"<image href=\"{png}\" x=\"150\" y=\"20\" width=\"100\" height=\"60\" preserveAspectRatio=\"xMidYMid slice\" clip-path=\"url(#window)\"/>"
            + "<circle cx=\"330\" cy=\"60\" r=\"40\" fill=\"url(#glow)\"/>"
            + $"<image href=\"{jpeg}\" x=\"10\" y=\"90\" width=\"40\" height=\"40\"/><image href=\"{alpha}\" x=\"60\" y=\"90\" width=\"40\" height=\"40\"/>"
            + "<use href=\"#badge\" x=\"120\" y=\"100\" fill=\"#2060c0\"/><use href=\"#badge\" x=\"150\" y=\"100\" fill=\"#cc3333\"/>"
            + "<text class=\"label\" x=\"200\" y=\"148\">Styled gradient picture</text>"
            + "</svg>";
    }

    private static CompileOptions Options(IResourceResolver? resources, PdfALevel? pdfa = null) =>
        new() { Resources = resources, CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static Scope ScopeOf(string mode, string folder) => mode switch
    {
        "trusted" => Scope.Trusted(folder),
        "block" => Scope.Contained(folder, [folder], LinkMode.Block),
        _ => Scope.Contained(folder, [folder], LinkMode.Within)
    };

    /// <summary>
    ///     Compiles a document of the folder <c>docs</c> the way of a mode, with the files given, and returns what the mode
    ///     produced.
    /// </summary>
    private static (byte[] Pdf, CompileResult Result, IReadOnlyList<ResourceAccess> Accesses) CompileMode(
        string mode,
        string markdown,
        PdfALevel? pdfa,
        params (string Name, byte[] Bytes)[] files)
    {
        MarkdownSource[] sources = [new("docs/report.md", "# Report\n\n" + markdown)];
        using var folder = ScratchDirectory.Create("printmark_test_");
        MemoryResources Memory()
        {
            var memory = new MemoryResources();
            foreach (var (name, bytes) in files)
            {
                memory.Add("docs/" + name, bytes);
            }

            return memory;
        }

        switch (mode)
        {
            case "trusted":
            case "within":
            case "block":
                foreach (var (name, bytes) in files)
                {
                    folder.Write("docs/" + name, bytes);
                }

                using (var scope = ScopeOf(mode, folder.Path))
                {
                    var pdf = new PrintMarkCompiler(Options(scope, pdfa)).Compile(sources, out var result);
                    return (pdf, result, []);
                }

            case "memory":
                {
                    var pdf = new PrintMarkCompiler(Options(Memory(), pdfa)).Compile(sources, out var result);
                    return (pdf, result, []);
                }

            case "memory-over-scope":
                foreach (var (name, bytes) in files)
                {
                    folder.Write("docs/" + name, bytes);
                }

                using (var scope = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within))
                {
                    var pdf = new PrintMarkCompiler(Options(new MemoryResources().Overlay(scope), pdfa)).Compile(sources, out var result);
                    return (pdf, result, []);
                }

            default:
                var recording = Memory().Recording();
                var inMemory = new PrintMarkCompiler(Options(recording, pdfa)).Compile(sources, out var recorded);
                return (inMemory, recorded, recording.Accesses);
        }
    }

    private static (string Name, byte[] Bytes) FeaturesFile() => ("features.svg", Encoding.UTF8.GetBytes(Features));

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    // ----- an SVG file that uses the features -----

    /// <summary>
    ///     Proves that an SVG file with a style sheet, a clip path, <c>use</c>, a linear and a radial gradient (the second with a
    ///     stop opacity), and embedded images is drawn as a vector drawing under every way of giving the compiler its files and in
    ///     memory: nothing is reported (no PM0038), the page has a shading, a clip, and images, and the label is text.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkCompiler_Compile_SvgFeatures_EveryWayOfProvidingFiles_DrawnAsVectors(string mode)
    {
        // Act
        var (pdf, result, accesses) = CompileMode(mode, "![Features](features.svg)", null, FeaturesFile());

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        using var readback = PdfReadback.Open(pdf);
        var operators = readback.Operators(0);
        Assert.Equal(2, operators.Count(@operator => @operator == "sh"));
        Assert.Contains("W", operators);
        Assert.Equal(3, operators.Count(@operator => @operator == "Do"));
        Assert.Contains("Styled gradient picture", readback.FoldedAllText, StringComparison.Ordinal);
        if (mode == "resources-only")
        {
            Assert.All(accesses, access => Assert.StartsWith("docs/", access.Reference, StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Proves that with no resolver at all the SVG file is not found and is reported, and the document is still made.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_SvgFeatures_NoResolver_FileNotFoundIsReportedAndTheDocumentIsMade()
    {
        // Act
        var pdf = new PrintMarkCompiler(Options(null)).Compile([new MarkdownSource("docs/report.md", "# Report\n\n![Features](features.svg)\n")], out var result);

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity > DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("Report", readback.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output is the same on every run and under every way of giving the files.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_SvgFeatures_SameBytesEveryRunAndEveryWayOfProvidingFiles()
    {
        // Act
        var runs = new[] { "memory", "memory", "trusted", "within", "block", "memory-over-scope", "resources-only" }
            .Select(mode => CompileMode(mode, "![Features](features.svg)", null, FeaturesFile()).Pdf)
            .ToList();

        // Assert
        Assert.All(runs.Skip(1), run => Assert.Equal(runs[0], run));
    }

    /// <summary>
    ///     Proves that a document with a gradient (with a stop opacity) and images (one with an alpha channel) is a valid PDF/A-3
    ///     file for every level that the library writes and passes the accessibility check (PDF/UA): the figure has its
    ///     alternative text, the shading's soft mask and the image's alpha are allowed, and every color is under the output
    ///     intent.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_SvgFeatures_PdfAAndPdfUaPass(PdfALevel level)
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", "![Features](features.svg)", level, FeaturesFile());

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(PdfAChecker.Check(readback.Document));
        Assert.Empty(readback.AccessibilityIssues);
        Assert.Contains("/SMask", readback.Raw, StringComparison.Ordinal);
    }

    // ----- a composition that links a PNG and a PDF page -----

    private static (string Name, byte[] Bytes) Composition() =>
        ("comp.svg", Encoding.UTF8.GetBytes(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"420\" height=\"160\" viewBox=\"0 0 420 160\">"
            + "<defs><linearGradient id=\"bg\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"1\"><stop offset=\"0\" stop-color=\"#eef3fb\"/><stop offset=\"1\" stop-color=\"#cfdcf0\"/></linearGradient></defs>"
            + "<style>.frame{fill:url(#bg);stroke:#2060c0;stroke-width:1.5}</style>"
            + "<rect class=\"frame\" x=\"1\" y=\"1\" width=\"418\" height=\"158\" rx=\"6\"/>"
            + "<image href=\"spec.pdf#page=2\" x=\"10\" y=\"10\" width=\"144\" height=\"96\"/>"
            + "<image href=\"photo.png\" x=\"200\" y=\"10\" width=\"200\" height=\"100\"/></svg>"));

    /// <summary>
    ///     Proves that a composition that links a PNG and a page of a PDF file reads both through the resolver of the compile,
    ///     under every way of giving the compiler its files, and draws it as a vector drawing (not as pixels) that holds both
    ///     pictures as images, with nothing reported.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkCompiler_Compile_SvgComposition_LinkedPngAndPdfPage_ReadThroughTheResolverAndDrawnAsVectors(string mode)
    {
        // Act
        var (pdf, result, _) = CompileMode(mode, "![Composition](comp.svg)", null, Composition(), ("spec.pdf", TestFormats.Pdf()), ("photo.png", TestImages.Png(40, 20, OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue)));

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue) > 500, mode);
        Assert.True(OutsideSentinel.CountSentinelPixels(pdf) > 500, mode);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("sh", readback.Operators(0));
        Assert.Equal(2, readback.Operators(0).Count(@operator => @operator == "Do"));
    }

    /// <summary>
    ///     Proves that a composition whose links are outside the roots of a scope that confines file access (a PNG and a page
    ///     of a PDF file) never gets them read (the sentinel color is nowhere in the file), reports each link as refused
    ///     (PM0024), and is drawn without them, while a trusted scope reads and draws them.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>within</c>, <c>block</c>, or <c>trusted</c>.</param>
    [Theory]
    [InlineData("within")]
    [InlineData("block")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_SvgComposition_LinksOutsideTheRoots_NeverReadWhenConfined(string scope)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("comp.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"420\" height=\"160\" viewBox=\"0 0 420 160\"><rect width=\"420\" height=\"160\" fill=\"#eeeeee\"/><image href=\"{sentinel.Reference("parent", "sentinel.pdf")}#page=1\" x=\"10\" y=\"10\" width=\"144\" height=\"96\"/><image href=\"{sentinel.Reference("parent", "sentinel.png")}\" x=\"200\" y=\"10\" width=\"100\" height=\"100\"/></svg>");
        using var files = ScopeOf(scope, folder.Path);
        var recording = files.Recording();

        // Act
        var pdf = new PrintMarkCompiler(Options(recording)).Compile([new MarkdownSource("report.md", "# Report\n\n![Composition](comp.svg)\n")], out var result);

        // Assert
        var sentinelPixels = OutsideSentinel.CountSentinelPixels(pdf);
        var opened = recording.Accesses.Where(access => access.Decision.IsAllowed && access.Reference.Contains("sentinel", StringComparison.Ordinal)).ToList();
        if (scope == "trusted")
        {
            Assert.True(sentinelPixels > 500);
            Assert.NotEmpty(opened);
            return;
        }

        Assert.Equal(0, sentinelPixels);
        Assert.Empty(opened);
        Assert.Contains(recording.Accesses, access => !access.Decision.IsAllowed && access.Reference.Contains("sentinel", StringComparison.Ordinal));
        var refused = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.ImageNotFound).ToList();
        Assert.NotEmpty(refused);
        Assert.All(refused, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(refused, d => Assert.Contains("links cannot be used", d.Message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an image that an SVG file names by a file address (a file that is not embedded and, here, not there) is
    ///     the one thing that still makes the picture pixels: PM0038 names the reason and the missing file is reported as well
    ///     (PM0024), and the document is still made.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_SvgFeatures_ImageByFileAddress_PixelsWithPM0038()
    {
        // Arrange: an image of a file that does not exist stays a file address in the SVG
        var svg = ("missing.svg", Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" viewBox=\"0 0 100 50\"><rect width=\"100\" height=\"50\" fill=\"#ccc\"/><image href=\"nothing.png\" width=\"10\" height=\"10\"/></svg>"));

        // Act
        var (pdf, result, _) = CompileMode("memory", "![Missing](missing.svg)", null, svg);

        Assert.True(result.Success, Describe(result));
        var fallback = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Contains("not embedded in the SVG", fallback.Message, StringComparison.Ordinal);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("Report", readback.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("sh", readback.Operators(0));
    }
}
