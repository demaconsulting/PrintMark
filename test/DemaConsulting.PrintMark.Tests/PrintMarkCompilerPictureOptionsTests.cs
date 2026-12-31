using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of the options of a picture (<c>theme</c>, <c>scale</c>, <c>size</c>,
///     <c>background</c>, <c>param-NAME</c>, and the fragments of the address): the repro of the issue draws pictures that
///     differ, a parameter that does nothing is a PM0044 warning and an error in a strict build (from the parser for an
///     attribute that nothing reads and from the layout for a parameter that the kind does not use), under every way of giving
///     the compiler its files and with the compilation fully in memory; the output is the same bytes every time and a valid
///     PDF/A file with the accessibility checks passing.
/// </summary>
public class PrintMarkCompilerPictureOptionsTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Chart =
        "{\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]},"
        + "\"params\":[{\"name\":\"cutoff\",\"value\":2}],\"transform\":[{\"filter\":\"datum.b > cutoff\"}],"
        + "\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";

    /// <summary>
    ///     The five pictures of the issue: both bars, one bar, a dark diagram, a half-size diagram, and the fragment form.
    /// </summary>
    private const string Repro =
        "![Both bars](f.vl.json)\n\n![One bar expected](f.vl.json){param-cutoff=4}\n\n![Dark expected](d.mmd){theme=dark}\n\n![Half size expected](d.mmd){scale=0.5}\n\n![Fragment](d.mmd#theme=dark)\n";

    /// <summary>
    ///     Gets the ways of giving the compiler its files that provide every file.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope", "resources-only" };

    private static (string Name, byte[] Bytes)[] Files() =>
    [
        ("f.vl.json", Encoding.UTF8.GetBytes(Chart)),
        ("d.mmd", Encoding.UTF8.GetBytes("graph LR; A-->B")),
        ("e.svg", Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\"><rect width=\"100\" height=\"50\" fill=\"#0000ff\"/></svg>")),
        ("photo.png", TestImages.Png(40, 20)),
        ("spec.pdf", TestFormats.Pdf())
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
    ///     Compiles a document of the folder <c>docs</c> the way of a mode.
    /// </summary>
    private static (byte[] Pdf, CompileResult Result, IReadOnlyList<ResourceAccess> Accesses) CompileMode(string mode, string markdown, PdfALevel? pdfa = null)
    {
        MarkdownSource[] sources = [new("docs/report.md", "# Report\n\n" + markdown)];
        var files = Files();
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
            case "memory-over-scope":
                foreach (var (name, bytes) in files)
                {
                    folder.Write("docs/" + name, bytes);
                }

                using (var scope = mode == "memory-over-scope" ? Scope.Contained(folder.Path, [folder.Path], LinkMode.Within) : ScopeOf(mode, folder.Path))
                {
                    IResourceResolver resolver = mode == "memory-over-scope" ? new MemoryResources().Overlay(scope) : scope;
                    var pdf = new PrintMarkCompiler(Options(resolver, pdfa)).Compile(sources, out var result);
                    return (pdf, result, []);
                }

            case "memory":
                using (var output = new MemoryStream())
                {
                    var result = new PrintMarkCompiler(Options(Memory(), pdfa)).Compile(sources, output);
                    return (output.ToArray(), result, []);
                }

            default:
                var recording = Memory().Recording();
                var bytesOut = new PrintMarkCompiler(Options(recording, pdfa)).Compile(sources, out var recorded);
                return (bytesOut, recorded, recording.Accesses);
        }
    }

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    /// <summary>
    ///     Proves the repro of the issue: the five pictures are drawn with nothing reported, the file differs from the one that
    ///     draws the same five without their options (so the options were applied), and the same input gives the same bytes,
    ///     under every way of giving the compiler its files.
    /// </summary>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void PrintMarkCompiler_Compile_TheReproOfTheIssue_AppliesTheOptionsUnderEveryFileAccess(string mode)
    {
        // Arrange
        const string without = "![Both bars](f.vl.json)\n\n![One bar expected](f.vl.json)\n\n![Dark expected](d.mmd)\n\n![Half size expected](d.mmd)\n\n![Fragment](d.mmd)\n";

        // Act
        var (pdf, result, accesses) = CompileMode(mode, Repro);
        var (again, _, _) = CompileMode(mode, Repro);
        var (plain, _, _) = CompileMode(mode, without);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(pdf, again);
        Assert.NotEqual(pdf, plain);
        if (mode == "resources-only")
        {
            // The files were read through the resolver that the host gave, and through nothing else
            Assert.NotEmpty(accesses);
        }
    }

    /// <summary>
    ///     Proves that two options that differ only in one value draw different pictures in the file (one bar and two, a dark
    ///     and a light diagram), in memory.
    /// </summary>
    /// <param name="withOption">The Markdown with an option.</param>
    /// <param name="without">The Markdown without it.</param>
    [Theory]
    [InlineData("![x](f.vl.json){param-cutoff=4}\n", "![x](f.vl.json)\n")]
    [InlineData("![x](f.vl.json#param.cutoff=4)\n", "![x](f.vl.json)\n")]
    [InlineData("![x](d.mmd){theme=dark}\n", "![x](d.mmd)\n")]
    [InlineData("![x](d.mmd#theme=dark)\n", "![x](d.mmd)\n")]
    [InlineData("![x](d.mmd){scale=0.5}\n", "![x](d.mmd)\n")]
    [InlineData("![x](d.mmd){size=300x100}\n", "![x](d.mmd)\n")]
    [InlineData("![x](d.mmd){background=#ffeecc}\n", "![x](d.mmd)\n")]
    [InlineData("![x](e.svg){background=red}\n", "![x](e.svg)\n")]
    [InlineData("![x](e.svg){scale=2}\n", "![x](e.svg)\n")]
    [InlineData("![x](photo.png){scale=2}\n", "![x](photo.png)\n")]
    [InlineData("![x](spec.pdf){scale=0.5}\n", "![x](spec.pdf)\n")]
    [InlineData("```mermaid {theme=dark}\ngraph LR; A-->B\n```\n", "```mermaid\ngraph LR; A-->B\n```\n")]
    [InlineData("```{.mermaid scale=0.5}\ngraph LR; A-->B\n```\n", "```{.mermaid}\ngraph LR; A-->B\n```\n")]
    [InlineData("Text ![x](photo.png){scale=2} text\n", "Text ![x](photo.png) text\n")]
    public void PrintMarkCompiler_Compile_PictureOption_ChangesTheFile(string withOption, string without)
    {
        // Act
        var (changed, result, _) = CompileMode("memory", withOption);
        var (plain, _, _) = CompileMode("memory", without);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.NotEqual(plain, changed);
    }

    /// <summary>
    ///     Proves that a document with pictures that have options is a valid PDF/A-3 file at every level and passes the
    ///     accessibility checks, with nothing reported.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_PicturesWithOptions_ArePdfAAndAccessible(PdfALevel level)
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", Repro + "\n![Sheet](e.svg){background=#ffeecc scale=2}\n\n![Photo](photo.png){scale=2}\n\n![Page](spec.pdf){scale=0.5 background=white}\n", level);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a parameter that the kind of the picture does not use is a PM0044 warning that names it and the picture
    ///     (an error in a strict build), and that the picture is still drawn, for a theme on a page of a PDF file and on a PNG
    ///     file, a page on a diagram, and a parameter that a chart does not declare, under every way of giving the compiler its
    ///     files.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <param name="named">The parameter that the message names.</param>
    /// <param name="mode">The way of giving the compiler its files.</param>
    [Theory]
    [InlineData("![x](spec.pdf){theme=dark}\n", "theme", "trusted")]
    [InlineData("![x](spec.pdf){theme=dark}\n", "theme", "within")]
    [InlineData("![x](spec.pdf){theme=dark}\n", "theme", "block")]
    [InlineData("![x](spec.pdf){theme=dark}\n", "theme", "memory")]
    [InlineData("![x](spec.pdf){theme=dark}\n", "theme", "memory-over-scope")]
    [InlineData("![x](spec.pdf){theme=dark}\n", "theme", "resources-only")]
    [InlineData("![x](photo.png){theme=dark}\n", "theme", "memory")]
    [InlineData("![x](photo.png#page=2)\n", "page", "within")]
    [InlineData("![x](d.mmd){page=2}\n", "page", "block")]
    [InlineData("![x](d.mmd#theme=dark&theme=forest)\n", "theme", "memory")]
    [InlineData("![x](f.vl.json){param-nope=1}\n", "nope", "trusted")]
    [InlineData("Text ![x](spec.pdf){theme=dark} text\n", "theme", "memory")]
    public void PrintMarkCompiler_Compile_ParameterTheKindDoesNotUse_IsPM0044AndStrictMakesItAnError(string markdown, string named, string mode)
    {
        // Act
        var (pdf, result, _) = CompileMode(mode, markdown);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains(named, warning.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(PrintMarkCompiler.ApplyStrictToLayout(result.Diagnostics, true), d => d.Code == DiagnosticCodes.PictureOptionIgnored).Severity);
        Assert.True(result.Success);
        Assert.NotEmpty(pdf);
    }

    /// <summary>
    ///     Proves that an attribute that nothing reads is a PM0044 warning from the parser for a figure, a picture in a line of
    ///     text, and a diagram fence, in a compile of text in memory, and that the document is still produced.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    [Theory]
    [InlineData("![x](photo.png){foo=1}\n")]
    [InlineData("Text ![x](photo.png){foo=1} text\n")]
    [InlineData("```mermaid {foo=1}\ngraph LR; A-->B\n```\n")]
    [InlineData("```{.mermaid foo}\ngraph LR; A-->B\n```\n")]
    public void PrintMarkCompiler_Compile_UnknownAttribute_IsPM0044InMemory(string markdown)
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", markdown);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.NotEmpty(pdf);
    }

    /// <summary>
    ///     Proves that a strict project makes both kinds of PM0044 errors that fail the build: the attribute that nothing reads
    ///     (the parser) and the parameter that the kind does not use (the layout), while the same document that is not strict
    ///     succeeds with warnings.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    [Theory]
    [InlineData("![x](photo.png){foo=1}\n")]
    [InlineData("![x](spec.pdf){theme=dark}\n")]
    [InlineData("![x](d.mmd#page=2)\n")]
    public void PrintMarkCompiler_Compile_StrictProject_PM0044FailsTheBuild(string markdown)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        foreach (var (name, bytes) in Files())
        {
            folder.Write(name, bytes);
        }

        folder.WriteText("a.md", "# A\n\n" + markdown);
        using var scope = Scope.Trusted(folder.Path);
        var compiler = new PrintMarkCompiler(Options(null));

        // Act
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var strict);
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides(), TestContext.Current.CancellationToken), out var lax);

        // Assert
        Assert.False(strict.Success, Describe(strict));
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored && d.Severity == DiagnosticSeverity.Error);
        Assert.True(lax.Success, Describe(lax));
        Assert.Contains(lax.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored && d.Severity == DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves that <c>size</c> together with <c>scale</c> is a PM0025 warning (the picture is not drawn and its text stands
    ///     in its place, an error in a strict build), and that a theme that does not exist is too.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    [Theory]
    [InlineData("![Gone](d.mmd){size=200x100 scale=2}\n")]
    [InlineData("![Gone](photo.png){size=200x100 scale=2}\n")]
    [InlineData("![Gone](d.mmd){theme=bogus}\n")]
    public void PrintMarkCompiler_Compile_UnusableOptionValue_IsPM0025(string markdown)
    {
        // Act
        var (pdf, result, _) = CompileMode("memory", markdown);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("[Image: Gone]", readback.AllText, StringComparison.Ordinal);
    }
}
