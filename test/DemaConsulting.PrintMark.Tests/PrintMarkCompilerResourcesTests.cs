using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests, through the public compiler, of the resource resolver of <see cref="CompileOptions.Resources"/>: a document
///     (its pictures, a chart with its data file, an SVG with a link, and the fonts and images of a theme) compiles under
///     every way of giving the compiler its files (none, a trusted scope, a scope that confines file access with each link
///     mode, memory, memory over a scope, and memory alone through the overload that returns bytes), entirely in memory
///     when the files are in memory, with the same bytes every time and a PDF/A file that passes its checks.
/// </summary>
public class PrintMarkCompilerResourcesTests
{
    private const string Markdown =
        "# Report\n\n![Green picture](img/green.png)\n\n```vega-lite\n"
        + "{\"data\":{\"url\":\"data/values.csv\"},\"mark\":{\"type\":\"bar\",\"color\":\"#336699\"},\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n"
        + "```\n\n![Linked drawing](img/link.svg)\n";

    private const string LinkSvg =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#ffffff\"/><image href=\"inner.png\" width=\"200\" height=\"100\"/></svg>";

    private const string Values = "a,b\nAlphaItem,3\nBetaItem,5\nGammaItem,2\n";

    private const string FontTheme = "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.ttf}}\nstyles: {body: {font: body}}\n";

    private const string LogoTheme = "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n";

    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static byte[] Green => TestImages.Png(40, 40, OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue);

    /// <summary>
    ///     Gets the ways of giving the compiler its files that provide every file of the document.
    /// </summary>
    public static TheoryData<string> ProvidingModes => new() { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" };

    private static CompileOptions Options(IResourceResolver? resources, PdfALevel? pdfa = null) =>
        new() { Resources = resources, CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static MemoryResources Held(bool everything)
    {
        var memory = new MemoryResources().Add("docs/img/green.png", Green).Add("docs/img/link.svg", LinkSvg);
        return everything
            ? memory.Add("docs/data/values.csv", Values).Add("docs/img/inner.png", Green)
            : memory;
    }

    private static void WriteDocument(ScratchDirectory folder, bool everything)
    {
        folder.WriteText("docs/data/values.csv", Values);
        folder.Write("docs/img/inner.png", Green);
        if (everything)
        {
            folder.Write("docs/img/green.png", Green);
            folder.WriteText("docs/img/link.svg", LinkSvg);
        }
    }

    private static Scope ScopeOf(string mode, string folder) => mode switch
    {
        "trusted" => Scope.Trusted(folder),
        "block" => Scope.Contained(folder, [folder], LinkMode.Block),
        _ => Scope.Contained(folder, [folder], LinkMode.Within)
    };

    /// <summary>
    ///     Compiles the document the way of a mode, and returns what the mode produced.
    /// </summary>
    private static (byte[] Pdf, CompileResult Result, IReadOnlyList<ResourceAccess> Accesses) CompileMode(string mode, PdfALevel? pdfa = null)
    {
        MarkdownSource[] sources = [new("docs/report.md", Markdown)];
        using var folder = ScratchDirectory.Create("printmark_test_");
        switch (mode)
        {
            case "trusted":
            case "within":
            case "block":
                WriteDocument(folder, true);
                using (var scope = ScopeOf(mode, folder.Path))
                {
                    var bytes = new PrintMarkCompiler(Options(scope, pdfa)).Compile(sources, out var result);
                    return (bytes, result, []);
                }

            case "memory":
                using (var output = new MemoryStream())
                {
                    var result = new PrintMarkCompiler(Options(Held(true), pdfa)).Compile(sources, output);
                    return (output.ToArray(), result, []);
                }

            case "memory-over-scope":
                WriteDocument(folder, false);
                using (var scope = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within))
                {
                    var bytes = new PrintMarkCompiler(Options(Held(false).Overlay(scope), pdfa)).Compile(sources, out var result);
                    return (bytes, result, []);
                }

            default:
                var recording = Held(true).Recording();
                var pdf = new PrintMarkCompiler(Options(recording, pdfa)).Compile(sources, out var recorded);
                return (pdf, recorded, recording.Accesses);
        }
    }

    // ----- every way of providing the files -----

    /// <summary>
    ///     Proves that the document is compiled with every file found, under every way of giving the compiler its files: the
    ///     picture and the file that the SVG links to are in the PDF file, the chart is a vector drawing with the labels of its
    ///     data file, and nothing is reported.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(ProvidingModes))]
    public void PrintMarkCompiler_Compile_Resources_EveryWayOfProvidingFiles_DrawsTheWholeDocument(string mode)
    {
        // Act
        var (pdf, result, _) = CompileMode(mode);

        // Assert: the only thing reported is that the SVG with a linked picture is drawn as pixels (until the translator draws a
        // picture that an SVG embeds)
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} {d.Message}")));
        var warning = Assert.Single(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCodes.VectorFallback, warning.Code);
        Assert.Contains("img/link.svg", warning.Message, StringComparison.Ordinal);
        Assert.True(OutsideSentinel.CountSentinelPixels(pdf) > 2000, mode);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("AlphaItem", readback.AllText, StringComparison.Ordinal);
        Assert.Contains("GammaItem", readback.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a compilation with no resolver at all reports every file that the document names (the picture and the
    ///     SVG file are not found, the data file of the chart is refused) and still produces the document.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_None_ReportsEveryFileThatTheDocumentNames()
    {
        // Act
        var pdf = new PrintMarkCompiler(Options(null)).Compile([new MarkdownSource("docs/report.md", Markdown)], out var result);

        // Assert
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.ImageNotFound));
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity > DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("Report", readback.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output of every way is the same on every run, and from several threads at once.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [InlineData("memory")]
    [InlineData("trusted")]
    [InlineData("memory-over-scope")]
    public void PrintMarkCompiler_Compile_Resources_SameBytesEveryRun(string mode)
    {
        // Act
        var first = CompileMode(mode).Pdf;
        var second = CompileMode(mode).Pdf;
        var parallel = new byte[4][];
        Parallel.For(0, parallel.Length, i => parallel[i] = CompileMode(mode).Pdf);

        // Assert
        Assert.Equal(first, second);
        Assert.All(parallel, bytes => Assert.Equal(first, bytes));
    }

    /// <summary>
    ///     Proves that the same document compiled from memory and from files gives the same bytes: the resolver is where
    ///     the files come from, never a part of the output.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_MemoryAndFiles_SameBytes()
    {
        // Act
        var memory = CompileMode("memory").Pdf;
        var trusted = CompileMode("trusted").Pdf;
        var overlay = CompileMode("memory-over-scope").Pdf;

        // Assert
        Assert.Equal(memory, trusted);
        Assert.Equal(memory, overlay);
    }

    /// <summary>
    ///     Proves that the PDF file of a compilation from memory is a valid PDF/A-3 file for every level, that the
    ///     accessibility check of the file finds nothing, and that nothing is reported.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_Resources_InMemory_PdfAAndAccessibilityPass(PdfALevel level)
    {
        // Act
        var (_, result, _) = CompileMode("memory", level);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning && d.Code != DiagnosticCodes.VectorFallback);
    }

    /// <summary>
    ///     Proves that a compilation entirely in memory asks only for the files of the document, as locations in the resolver
    ///     (relative to the Markdown source, which is the folder <c>docs</c>), never for a file system path, and reads each
    ///     of them.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_InMemory_AsksOnlyForTheFilesOfTheDocument()
    {
        // Act
        var (_, _, accesses) = CompileMode("resources-only");

        // Assert
        Assert.NotEmpty(accesses);
        var allowed = accesses.Where(access => access.Decision.IsAllowed).Select(access => access.Location!.Value.Path).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["docs/data/values.csv", "docs/img/green.png", "docs/img/inner.png", "docs/img/link.svg"], allowed);
        Assert.DoesNotContain(accesses, access => !access.Decision.IsAllowed && !access.Decision.IsMissing());
        Assert.DoesNotContain(accesses, access => access.Reference.Contains(':', StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a compilation from memory fails the test when it asks for a file system path it should not have: a
    ///     resolver that throws for everything is never asked when the document names no file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_DocumentWithoutFiles_NeverAsksTheResolver()
    {
        // Arrange: a diagram and text only
        MarkdownSource[] sources = [new("docs/note.md", "# Note\n\n```mermaid\nflowchart LR\n  A[Start] --> B[End]\n```\n")];

        // Act
        var pdf = new PrintMarkCompiler(Options(new ThrowingResolver())).Compile(sources, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("Start", readback.AllText, StringComparison.Ordinal);
    }

    // ----- the resolver and the scope that writes -----

    /// <summary>
    ///     Proves that when the overload that writes a file is given both a resolver and a scope, the resolver reads the content
    ///     and the scope only writes the PDF file: the picture is in memory, the folder of the scope holds nothing but the
    ///     output.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_WithAScopeThatWrites_ResolverReadsAndScopeWrites()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var memory = new MemoryResources().Add("pic.png", Green);

        // Act
        var result = new PrintMarkCompiler(Options(memory)).Compile([new MarkdownSource("doc.md", "![Green](pic.png)\n")], scope, "out/doc.pdf");

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(OutsideSentinel.CountSentinelPixels(scope.ReadAllBytes("out/doc.pdf")) > 100);
        Assert.False(scope.TryFileExists("pic.png", out var onDisk, out _) && onDisk);
    }

    /// <summary>
    ///     Proves that the older image scope still reads the content when no resolver is set, and that the resolver wins when
    ///     both are set.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_ImageScopeStillWorksAndTheResolverWinsOverIt()
    {
        // Arrange: a picture on disk in the image scope, and another in memory under the same name
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("pic.png", TestImages.Png(40, 40, 10, 20, 30));
        var memory = new MemoryResources().Add("pic.png", Green);
        MarkdownSource[] sources = [new("doc.md", "![Picture](pic.png)\n")];

        // Act
        var viaScope = new PrintMarkCompiler(new CompileOptions { ImageScope = folder.Scope, CompressStreams = false, CreationDate = Date }).Compile(sources, out var scopeResult);
        var viaBoth = new PrintMarkCompiler(new CompileOptions { ImageScope = folder.Scope, Resources = memory, CompressStreams = false, CreationDate = Date }).Compile(sources, out var bothResult);

        // Assert
        Assert.DoesNotContain(scopeResult.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(bothResult.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(viaScope));
        Assert.True(OutsideSentinel.CountSentinelPixels(viaBoth) > 100);
    }

    // ----- limits -----

    /// <summary>
    ///     Proves that the limits of the options apply to every file of the content: a picture over the size limit is reported
    ///     with its reason, and the document is still produced.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ResourceLimits_PictureOverTheLimit_IsReported()
    {
        // Arrange
        var small = TestImages.Png(4, 4);
        var memory = new MemoryResources().Add("small.png", small).Add("large.png", TestImages.Png(300, 300));
        var options = new CompileOptions { Resources = memory, ResourceLimits = new ResourceLimits(small.Length + 10), CompressStreams = false, CreationDate = Date };

        // Act
        var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", "![Small](small.png)\n\n![Large](large.png)\n")], out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Contains("large.png", warning.Message, StringComparison.Ordinal);
        Assert.Contains("large", warning.Message, StringComparison.OrdinalIgnoreCase);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(readback));
    }

    /// <summary>
    ///     Proves that a negative limit is a mistake of the caller that is reported when the compiler is created.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Constructor_NegativeResourceLimit_Throws()
    {
        // Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new PrintMarkCompiler(new CompileOptions { ResourceLimits = new ResourceLimits(-1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PrintMarkCompiler(new CompileOptions { ResourceLimits = new ResourceLimits(10, -1) }));
    }

    // ----- the overlay of memory over a scope -----

    /// <summary>
    ///     Proves, through the compiler, that memory over a scope lets an absolute path reach the scope: a picture named by its
    ///     absolute path outside the folder of a trusted scope is read, and one outside the roots of a contained scope is
    ///     reported with the reason of the roots. With the scope on top the same absolute path is refused by a contained
    ///     scope and memory is never asked.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_Overlay_AbsolutePathReachesTheLowerScopeOnlyFromMemoryOnTop()
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var contained = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var markdown = $"![Outside]({sentinel.PathOf("sentinel.png")})\n";
        MarkdownSource[] sources = [new("doc.md", markdown)];
        var onTop = new MemoryResources().Overlay(contained);
        var recording = new MemoryResources().Recording();
        var below = contained.Overlay(recording);

        // Act
        var trusted = new PrintMarkCompiler(Options(new MemoryResources().Overlay(folder.Scope))).Compile(sources, out var trustedResult);
        var confined = new PrintMarkCompiler(Options(onTop)).Compile(sources, out var confinedResult);
        var reversed = new PrintMarkCompiler(Options(below)).Compile(sources, out var reversedResult);

        // Assert
        Assert.DoesNotContain(trustedResult.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(OutsideSentinel.CountSentinelPixels(trusted) > 100);
        foreach (var result in new[] { confinedResult, reversedResult })
        {
            var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
            Assert.Contains("roots", warning.Message, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(confined));
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(reversed));
        Assert.Empty(recording.Accesses);
    }

    // ----- the assets of a theme -----

    /// <summary>
    ///     Proves that the font and the image of a theme are read from the resolver of the content, from memory: the custom font
    ///     is used for the text, the image is drawn, and nothing is reported, with no file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_ThemeAssetsInMemory_FontAndImageAreUsed()
    {
        // Arrange
        var memory = new MemoryResources()
            .Add("Body-Regular.ttf", DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes())
            .Add("logo.png", TestImages.Png(20, 20));
        var options = new CompileOptions { Resources = memory, Themes = [new ThemeSource("fonts", FontTheme), new ThemeSource("logo", LogoTheme)], CompressStreams = false, CreationDate = Date };

        // Act
        var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", "Custom font text.")], out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("LiberationSerif", readback.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.Contains("/Subtype /Image", readback.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a theme with a resolver of its own has its font and image read through it when the content resolver does
    ///     not have them, so a theme can ship its assets apart from the content.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_ThemeWithItsOwnResolver_FontAndImageAreUsed()
    {
        // Arrange: the content is in one memory and the assets of the theme in another, under the folder of the theme
        var themeAssets = new MemoryResources()
            .Add("brand/Body-Regular.ttf", DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes())
            .Add("brand/logo.png", TestImages.Png(20, 20));
        var brand = new ThemeSource("brand", FontTheme + "page-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n")
        {
            BaseFolder = "brand",
            Resources = themeAssets
        };
        var options = new CompileOptions { Resources = new MemoryResources(), Themes = [brand], CompressStreams = false, CreationDate = Date };

        // Act
        var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", "Custom font text.")], out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("LiberationSerif", readback.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.Contains("/Subtype /Image", readback.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the Markdown itself can be found through the resolver: a source read with
    ///     <see cref="MarkdownSource.FromResource"/> is named by its location, so the pictures that it names are looked for
    ///     next to it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Resources_MarkdownSourceFromResource_PicturesAreNextToIt()
    {
        // Arrange
        var memory = new MemoryResources().Add("docs/guide.md", "# Guide\n\n![Green](img/green.png)\n").Add("docs/img/green.png", Green);
        var source = MarkdownSource.FromResource(memory, "docs/guide.md");

        // Act
        var pdf = new PrintMarkCompiler(Options(memory)).Compile([source], out var result);

        // Assert
        Assert.Equal("docs/guide.md", source.Name);
        Assert.Equal(ContentLocation.Parse("docs/guide.md"), source.Location);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(OutsideSentinel.CountSentinelPixels(pdf) > 100);
    }
}
