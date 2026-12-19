using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests, through the public compiler, of when a diagram is drawn as a vector drawing and when as pixels: a diagram is
///     a vector drawing only when the file scope of the caller does not confine file access, and is pixels with an
///     informational diagnostic that says why when no scope is given or the scope confines file access; an SVG file, which
///     the compiler reads through the scope, is a vector drawing whichever scope it is read through. Every way that the
///     public API compiles (the overload that writes a file, the byte overload, the stream overload, and a loaded project)
///     gives the same answer, and no way leaves a file in the folder of the scope.
/// </summary>
public class PrintMarkCompilerVectorScopeTests
{
    private const string Diagram = "```mermaid {caption=\"Flow\"}\nflowchart LR\n  A[Start] --> B{Check}\n```\n";

    private const string Picture = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"80\" height=\"40\" fill=\"#2060c0\"/><text x=\"100\" y=\"20\" font-family=\"Arial\" font-size=\"14\">Vector label</text></svg>";

    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static CompileOptions Options(Scope? scope = null) => new() { ImageScope = scope, CompressStreams = false, CreationDate = Date, Title = "Test" };

    private static IEnumerable<Diagnostic> Notes(CompileResult result) => result.Diagnostics.Where(d => d.Code == DiagnosticCodes.VectorFallback);

    private static string[] Entries(string folder) =>
        [.. Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Compiles a document through every way that the public API offers with a scope over a folder as the image scope (the
    ///     file overload takes the scope itself), and returns what each way gave.
    /// </summary>
    private static List<(string Way, byte[] Pdf, CompileResult Result)> CompileEveryWay(Scope scope, string markdown)
    {
        MarkdownSource[] sources = [new("doc.md", markdown)];
        scope.WriteAllText("doc.md", markdown);
        var outcomes = new List<(string, byte[], CompileResult)>();

        var written = new PrintMarkCompiler(Options()).Compile(sources, scope, "out.pdf");
        outcomes.Add(("scope overload", scope.ReadAllBytes("out.pdf"), written));
        scope.Delete("out.pdf");

        var bytes = new PrintMarkCompiler(Options(scope)).Compile(sources, out var bytesResult);
        outcomes.Add(("byte overload", bytes, bytesResult));

        using var stream = new MemoryStream();
        var streamResult = new PrintMarkCompiler(Options(scope)).Compile(sources, stream);
        outcomes.Add(("stream overload", stream.ToArray(), streamResult));

        var project = PrintMarkProject.LoadFiles(scope, ["doc.md"]);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var projectBytes = new PrintMarkCompiler(Options()).Compile(project, out var projectResult);
        outcomes.Add(("loaded project", projectBytes, projectResult));
        return outcomes;
    }

    /// <summary>
    ///     Proves that a diagram that is compiled with no file scope (the byte and the stream overload without an image
    ///     scope) is drawn as pixels, with one informational diagnostic that says that there is no file scope, with the same
    ///     bytes by both overloads, and that nothing but the picture was needed.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_DiagramWithNoScope_IsPixelsWithAnInfoNoteOnEveryOverload()
    {
        // Arrange
        MarkdownSource[] sources = [new("doc.md", "# Title\n\n" + Diagram)];
        var compiler = new PrintMarkCompiler(Options());

        // Act
        var bytes = compiler.Compile(sources, out var bytesResult);
        using var stream = new MemoryStream();
        var streamResult = compiler.Compile(sources, stream);

        // Assert
        Assert.Equal(bytes, stream.ToArray());
        foreach (var result in new[] { bytesResult, streamResult })
        {
            var note = Assert.Single(Notes(result));
            Assert.Equal(DiagnosticSeverity.Info, note.Severity);
            Assert.Contains("no file scope", note.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
            Assert.True(result.Success);
        }

        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(pdf));
    }

    /// <summary>
    ///     Proves that with a scope that confines file access every way of compiling draws the diagram as pixels with the
    ///     informational diagnostic that says that the scope confines file access, draws an SVG file that the scope can read
    ///     as a vector drawing, and leaves no file in the folder of the scope.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_DiagramWithContainedScope_IsPixelsAndSvgFileStaysVectorOnEveryWay()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("picture.svg", Picture);
        using var scope = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);

        // Act
        var outcomes = CompileEveryWay(scope, "# Title\n\n![Picture](picture.svg)\n\n" + Diagram);

        // Assert
        Assert.Equal(4, outcomes.Count);
        foreach (var (way, pdf, result) in outcomes)
        {
            var note = Assert.Single(Notes(result));
            Assert.Equal(DiagnosticSeverity.Info, note.Severity);
            Assert.Contains("confines file access", note.Message, StringComparison.Ordinal);
            Assert.True(result.Success, way);
            using var readback = PdfReadback.Open(pdf);

            // The diagram is the one image; the SVG file is text and paths
            Assert.Equal(1, FigureWorkspace.ImageObjectCount(readback));
            Assert.Contains("Vector label", readback.FoldedAllText, StringComparison.Ordinal);
        }

        Assert.Equal(["doc.md", "picture.svg"], Entries(folder.Path).Select(Path.GetFileName));
    }

    /// <summary>
    ///     Proves that with a trusted scope every way of compiling draws the diagram as a vector drawing with no
    ///     diagnostic, with the same bytes by every way, and leaves no file in the folder of the scope.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_DiagramWithTrustedScope_IsVectorWithNoNoteOnEveryWay()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(folder.Path);

        // Act
        var outcomes = CompileEveryWay(scope, "# Title\n\n" + Diagram);

        // Assert
        Assert.Equal(4, outcomes.Count);
        foreach (var (way, pdf, result) in outcomes)
        {
            Assert.Empty(result.Diagnostics);
            using var readback = PdfReadback.Open(pdf);
            Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
            Assert.Contains("Start", readback.FoldedAllText, StringComparison.Ordinal);
            Assert.True(result.Success, way);
        }

        Assert.Equal(outcomes[1].Pdf, outcomes[2].Pdf);
        Assert.Equal(["doc.md"], Entries(folder.Path).Select(Path.GetFileName));
    }

    /// <summary>
    ///     Proves that an SVG file that the compiler reads through the scope is a vector drawing whichever scope it is read
    ///     through, with no diagnostic.
    /// </summary>
    /// <param name="kind">The kind of scope: <c>contained</c> or <c>trusted</c>.</param>
    [Theory]
    [InlineData("contained")]
    [InlineData("trusted")]
    public void PrintMarkCompiler_Compile_SvgFile_IsVectorWhicheverScopeItIsReadThrough(string kind)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("picture.svg", Picture);
        using var scope = kind == "contained" ? Scope.Contained(folder.Path, [folder.Path], LinkMode.Within) : Scope.Trusted(folder.Path);

        // Act
        var outcomes = CompileEveryWay(scope, "# Title\n\n![Picture](picture.svg)\n");

        // Assert
        Assert.Equal(4, outcomes.Count);
        foreach (var (way, pdf, result) in outcomes)
        {
            Assert.Empty(result.Diagnostics);
            using var readback = PdfReadback.Open(pdf);
            Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
            Assert.Contains("Vector label", readback.FoldedAllText, StringComparison.Ordinal);
            Assert.True(result.Success, way);
        }
    }
}
