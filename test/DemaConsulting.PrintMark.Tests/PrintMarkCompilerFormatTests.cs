using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of every kind of picture that CanvasNet draws: a page of a PDF file, a
///     slide, a Visio page (<c>.vsdx</c> and <c>.vsdm</c>), an OpenSCAD model (a file and a fence), the fragment of the
///     address and the attributes that choose the page, the files that a composition links, and the ways of giving the
///     compiler its files (a trusted scope, a scope that confines file access with each link mode, memory, memory over a
///     scope, and memory alone). The pixels of the PDF file tell which page was drawn; the output is the same bytes every
///     time and a valid PDF/A file with the accessibility checks passing.
/// </summary>
public class PrintMarkCompilerFormatTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Gets the ways of giving the compiler its files that provide every file.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" };

    /// <summary>
    ///     Gets every kind that has pages, each form that chooses the second page, and each way of giving the compiler its files.
    /// </summary>
    public static TheoryData<string, string, string> SecondPages
    {
        get
        {
            var data = new TheoryData<string, string, string>();
            foreach (var mode in new[] { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" })
            {
                data.Add("spec.pdf", "![Second](spec.pdf#page=2)", mode);
                data.Add("spec.pdf", "![Second](spec.pdf){page=2}", mode);
                data.Add("deck.pptx", "![Second](deck.pptx#slide=2)", mode);
                data.Add("deck.pptx", "![Second](deck.pptx){slide=2}", mode);
                data.Add("draw.vsdx", "![Second](draw.vsdx#page=2)", mode);
                data.Add("macro.vsdm", "![Second](macro.vsdm){page=2}", mode);
            }

            return data;
        }
    }

    private static (string Name, byte[] Bytes)[] Files() =>
    [
        ("spec.pdf", TestFormats.Pdf()),
        ("deck.pptx", TestFormats.Pptx()),
        ("draw.vsdx", TestFormats.Vsdx()),
        ("macro.vsdm", TestFormats.Vsdx()),
        ("model.scad", Encoding.UTF8.GetBytes(TestFormats.Scad()))
    ];

    private static CompileOptions Options(IResourceResolver? resources, PdfALevel? pdfa = null) =>
        new() { Resources = resources, CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static Scope ScopeOf(string kind, string folder)
    {
        if (kind == "trusted")
        {
            return Scope.Trusted(folder);
        }

        return Scope.Contained(folder, [folder], kind == "block" ? LinkMode.Block : LinkMode.Within);
    }

    /// <summary>
    ///     Compiles a document of the folder <c>docs</c> the way of a mode, with the files of <see cref="Files"/> and any other.
    /// </summary>
    private static (byte[] Pdf, CompileResult Result, IReadOnlyList<ResourceAccess> Accesses) CompileMode(
        string mode,
        string markdown,
        PdfALevel? pdfa = null,
        params (string Name, byte[] Bytes)[] more)
    {
        MarkdownSource[] sources = [new("docs/report.md", "# Report\n\n" + markdown)];
        var files = Files().Concat(more).ToArray();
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
                using (var output = new MemoryStream())
                {
                    var result = new PrintMarkCompiler(Options(Memory(), pdfa)).Compile(sources, output);
                    return (output.ToArray(), result, []);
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
                var bytesOut = new PrintMarkCompiler(Options(recording, pdfa)).Compile(sources, out var recorded);
                return (bytesOut, recorded, recording.Accesses);
        }
    }

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    // ----- every kind, every form, every way of providing the files -----

    /// <summary>
    ///     Proves that the second page or slide is drawn, and not the first, for every kind that has pages, in both forms
    ///     (the fragment of the address and the attributes after the image) and under every way of giving the compiler its
    ///     files, with nothing reported: no vector drawing was lost, because a page is pixels by nature.
    /// </summary>
    /// <param name="file">The file that the Markdown names.</param>
    /// <param name="markdown">The image as written.</param>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(SecondPages))]
    public void PrintMarkCompiler_Compile_PagedPicture_DrawsTheSecondPageWithNothingReported(string file, string markdown, string mode)
    {
        // Act
        var (pdf, result, _) = CompileMode(mode, markdown);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue) > 2000, $"{file} page 2 in {mode}");
        Assert.Equal(0, OutsideSentinel.CountPixels(pdf, TestFormats.First.Red, TestFormats.First.Green, TestFormats.First.Blue));
    }

    /// <summary>
    ///     Proves that without a fragment the first page or slide is drawn, and the second is not.
    /// </summary>
    /// <param name="file">The file that the Markdown names.</param>
    [Theory]
    [InlineData("spec.pdf")]
    [InlineData("deck.pptx")]
    [InlineData("draw.vsdx")]
    [InlineData("macro.vsdm")]
    public void PrintMarkCompiler_Compile_PagedPicture_NoFragment_DrawsTheFirstPage(string file)
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", $"![First]({file})");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.First.Red, TestFormats.First.Green, TestFormats.First.Blue) > 2000);
        Assert.Equal(0, OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue));
    }

    /// <summary>
    ///     Proves that when the address and the attributes both name the page, the address wins, so that the document keeps one
    ///     rule whichever way a page is written.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PagedPicture_FragmentWinsOverAttribute()
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", "![First](spec.pdf#page=1){page=2}");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.First.Red, TestFormats.First.Green, TestFormats.First.Blue) > 2000);
        Assert.Equal(0, OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue));
    }

    /// <summary>
    ///     Proves that a model is drawn from a file with a view (the fragment and the attribute) and from a fence with the class
    ///     <c>draw</c>, under every way of giving the compiler its files, with nothing reported, and that the fence without
    ///     <c>draw</c> stays code.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkCompiler_Compile_Model_FileAndFence_DrawnWithNothingReported(string mode)
    {
        // Arrange
        const string markdown = "![Part](model.scad#view=front)\n\n![Part again](model.scad){view=top}\n\n```{.openscad .draw view=iso}\ncube([20, 10, 5]);\n```\n";

        // Act
        var (pdf, result, _) = CompileMode(mode, markdown);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(3, Layout.FigureWorkspace.ImageObjectCount(readback));
    }

    /// <summary>
    ///     Proves that a fence of a model that does not ask to be drawn is shown as code, not drawn.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_OpenScadFenceWithoutDraw_IsCode()
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", "```openscad\ncube([20, 10, 5]);\n```\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(0, Layout.FigureWorkspace.ImageObjectCount(readback));
        Assert.Contains("cube", readback.AllText, StringComparison.Ordinal);
    }

    // ----- the problems -----

    /// <summary>
    ///     Proves that a page that the file lacks, a fragment that cannot be used, and a kind that CanvasNet does not draw are
    ///     each a PM0025 warning (an error in a strict build) that names the problem, with the document still produced and the
    ///     line of text that stands in place of the picture.
    /// </summary>
    /// <param name="markdown">The image as written.</param>
    /// <param name="expected">The text that the message holds.</param>
    [Theory]
    [InlineData("![Gone](spec.pdf#page=9)", "does not exist")]
    [InlineData("![Gone](spec.pdf#page=abc)", "whole number")]
    [InlineData("![Gone](deck.pptx#slide=7)", "does not exist")]
    [InlineData("![Gone](paper.tex)", "not supported")]
    [InlineData("![Gone](photo.webp)", "not supported")]
    public void PrintMarkCompiler_Compile_PictureProblem_IsPM0025AndStrictMakesItAnError(string markdown, string expected)
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", markdown);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotDecodable);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains(expected, problem.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(PrintMarkCompiler.ApplyStrictToLayout(result.Diagnostics, true), d => d.Code == DiagnosticCodes.ImageNotDecodable).Severity);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("[Image: Gone]", readback.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a parameter that the format does not use is a PM0044 warning that names it (an error in a strict build)
    ///     and the page is still drawn.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_UnknownFragmentParameter_IsPM0044AndStrictMakesItAnError()
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", "![Page](spec.pdf#page=2&bogus=1)");

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, warning.Code);
        Assert.Contains("bogus", warning.Message, StringComparison.Ordinal);
        Assert.Contains("spec.pdf#page=2&bogus=1", warning.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(PrintMarkCompiler.ApplyStrictToLayout(result.Diagnostics, true), d => d.Code == DiagnosticCodes.PictureOptionIgnored).Severity);
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue) > 2000);
    }

    /// <summary>
    ///     Proves that a page and a slide on a line of text are drawn too, with the fragment and with the attributes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PagedPictureInText_IsDrawnOnTheLine()
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", "The page ![p](spec.pdf#page=2) and the slide ![s](deck.pptx){slide=2} are inline.\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue) > 100);
    }

    // ----- compositions and the roots -----

    /// <summary>
    ///     Proves that an SVG composition reads the page that it links through the resolver of the compile, under every way of
    ///     giving the compiler its files, and draws the composition as a vector drawing that holds the page as an embedded
    ///     image, with nothing reported.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkCompiler_Compile_Composition_LinkedPage_ReadThroughTheResolver(string mode)
    {
        // Arrange
        var composition = ("comp.svg", Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"260\" height=\"100\" viewBox=\"0 0 260 100\"><rect width=\"260\" height=\"100\" fill=\"#eeeeee\"/><image href=\"spec.pdf#page=2\" x=\"5\" y=\"2\" width=\"144\" height=\"96\"/></svg>"));

        // Act
        var (pdf, result, _) = CompileMode(mode, "![Composition](comp.svg)", null, composition);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.True(OutsideSentinel.CountPixels(pdf, TestFormats.Second.Red, TestFormats.Second.Green, TestFormats.Second.Blue) > 500, mode);
    }

    /// <summary>
    ///     Proves that a composition that links a page outside the roots never gets it drawn under a scope that confines file
    ///     access (the sentinel color is nowhere in the PDF file) and the link is reported (PM0024), while a trusted scope draws
    ///     it.
    /// </summary>
    /// <param name="scope">The kind of scope: <c>within</c>, <c>block</c>, or <c>trusted</c>.</param>
    [Theory]
    [InlineData("within")]
    [InlineData("block")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_Composition_PageOutsideTheRoots_NeverDrawnWhenConfined(string scope)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("comp.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"260\" height=\"100\" viewBox=\"0 0 260 100\"><rect width=\"260\" height=\"100\" fill=\"#eeeeee\"/><image href=\"{sentinel.Reference("parent", "sentinel.pdf")}#page=1\" x=\"5\" y=\"2\" width=\"144\" height=\"96\"/></svg>");
        using var files = ScopeOf(scope, folder.Path);

        // Act
        var pdf = new PrintMarkCompiler(Options(files)).Compile([new MarkdownSource("report.md", "# Report\n\n![Composition](comp.svg)\n")], out var result);

        // Assert
        var sentinelPixels = OutsideSentinel.CountSentinelPixels(pdf);
        if (scope == "trusted")
        {
            Assert.True(sentinelPixels > 100);
            return;
        }

        Assert.Equal(0, sentinelPixels);
        var refused = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Equal(DiagnosticSeverity.Warning, refused.Severity);
        Assert.Contains("links cannot be used", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("not found", refused.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that a model, a page, and a slide that the Markdown names outside the roots of a scope that confines file
    ///     access are never read (PM0024), whichever kind they are.
    /// </summary>
    /// <param name="file">The file outside the roots.</param>
    /// <param name="fragment">The fragment to add.</param>
    [Theory]
    [InlineData("sentinel.pdf", "#page=1")]
    [InlineData("sentinel.pptx", "#slide=1")]
    [InlineData("sentinel.vsdx", "#page=1")]
    public void PrintMarkCompiler_Compile_PictureOutsideTheRoots_NeverReadWhenConfined(string file, string fragment)
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("placeholder.txt", "x");
        using var files = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);

        // Act
        var pdf = new PrintMarkCompiler(Options(files)).Compile([new MarkdownSource("report.md", $"# Report\n\n![Outside]({sentinel.Reference("parent", file)}{fragment})\n")], out var result);

        // Assert
        Assert.Equal(0, OutsideSentinel.CountSentinelPixels(pdf));
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains("roots", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ----- in memory, deterministic, valid -----

    /// <summary>
    ///     Proves that a document of every kind compiled from memory alone asks the resolver only for the files that it names,
    ///     as locations of the resolver and never as file system paths, and reads each one.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_EveryKind_InMemory_AsksOnlyForTheFilesOfTheDocument()
    {
        // Arrange
        const string markdown = "![a](spec.pdf#page=2)\n\n![b](deck.pptx){slide=2}\n\n![c](draw.vsdx#page=2)\n\n![d](macro.vsdm)\n\n![e](model.scad#view=front)\n";

        // Act
        var (_, result, accesses) = CompileMode("resources-only", markdown);

        // Assert
        Assert.True(result.Success, Describe(result));
        var allowed = accesses.Where(access => access.Decision.IsAllowed).Select(access => access.Location!.Value.Path).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["docs/deck.pptx", "docs/draw.vsdx", "docs/macro.vsdm", "docs/model.scad", "docs/spec.pdf"], allowed);
        Assert.DoesNotContain(accesses, access => access.Reference.Contains('#', StringComparison.Ordinal));
        Assert.DoesNotContain(accesses, access => access.Reference.Contains(':', StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the output of a document of every kind is the same on every run, from several threads at once, and from
    ///     memory and from files.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_EveryKind_SameBytesEveryRunAndEveryWayOfProvidingFiles()
    {
        // Arrange
        const string markdown = "![a](spec.pdf#page=2)\n\n![b](deck.pptx){slide=2}\n\n![c](draw.vsdx#page=2)\n\n![d](macro.vsdm)\n\n![e](model.scad#view=front)\n\n```{.openscad .draw}\ncube([8, 8, 2]);\n```\n";

        // Act
        var first = CompileMode("memory", markdown).Pdf;
        var second = CompileMode("memory", markdown).Pdf;
        var parallel = new byte[4][];
        Parallel.For(0, parallel.Length, i => parallel[i] = CompileMode("memory", markdown).Pdf);
        var trusted = CompileMode("trusted", markdown).Pdf;

        // Assert
        Assert.Equal(first, second);
        Assert.All(parallel, bytes => Assert.Equal(first, bytes));
        Assert.Equal(first, trusted);
    }

    /// <summary>
    ///     Proves that the PDF file of a document of every kind is a valid PDF/A-3 file for every level and that the
    ///     accessibility check of the file finds nothing, with nothing reported.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_EveryKind_PdfAAndAccessibilityPass(PdfALevel level)
    {
        // Arrange
        const string markdown = "![A page of the specification](spec.pdf#page=2)\n\n![A slide](deck.pptx#slide=2)\n\n![A Visio page](draw.vsdx#page=2)\n\n![A macro-enabled drawing](macro.vsdm)\n\n![A model](model.scad#view=front)\n\n```{.openscad .draw caption=\"A fence model\"}\ncube([8, 8, 2]);\n```\n";

        // Act
        var (_, result, _) = CompileMode("memory", markdown, level);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }
}
