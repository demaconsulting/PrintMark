using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the typed sources in the Compiler unit: the content resolver and the resource limits of the options
///     read the files of fenced <c>include=</c> blocks, a source that holds a listing or a figure is compiled as that block,
///     and the sources that are embedded as attachments are the text of the code and text files, never a picture.
/// </summary>
public class PrintMarkCompilerTypedSourcesTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Proves that an included file is read through the resolver of the options and that the limits of the options apply
    ///     to it: a file over the limit is refused with the reason, the block is left out, and the text of the file reaches
    ///     no page, while a file under the limit is shown.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_IncludeFence_IsReadThroughTheResolverAndItsLimits()
    {
        // Arrange
        var resources = new MemoryResources().Add("small.txt", "tiny text").Add("big.txt", new string('x', 400) + " BIGTEXT");
        MarkdownSource[] sources = [new("guide.md", "```text {include=\"small.txt\"}\n```\n\n```text {include=\"big.txt\"}\n```\n")];
        var options = new CompileOptions { Resources = resources, ResourceLimits = new ResourceLimits(100), CompressStreams = false, CreationDate = Date };

        // Act
        var pdf = new PrintMarkCompiler(options).Compile(sources, out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.IncludeProblem);
        Assert.Equal(("guide.md", 4), (warning.Source, warning.Line ?? 0));
        Assert.Contains("'big.txt'", warning.Message, StringComparison.Ordinal);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("tiny text", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("BIGTEXT", readback.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that sources with listing and figure content are compiled as one code block and one figure each, in the
    ///     order given, that a strict-free compilation of them reports nothing, and that the front matter of a listing is
    ///     text and not metadata.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_TypedSources_AreListingAndFigureBlocks()
    {
        // Arrange
        var picture = new PictureRef("flow.mmd", null, ".mmd", null, null, null);
        var resources = new MemoryResources().Add("diagrams/flow.mmd", "graph TD; A-->B;");
        MarkdownSource[] sources =
        [
            new("intro.md", "# Intro\n\nText.\n"),
            new("conf.yaml", "---\ntitle: Not metadata\n---\n") { Content = new ListingContent("---\ntitle: Not metadata\n---", "yaml", 1, new CodeOptions(null, false, 1, [], null, "Config", null)) },
            new("diagrams/flow.mmd", string.Empty) { Content = new FigureContent(picture, "The flow", "Flow", null) }
        ];

        // Act
        var pdf = new PrintMarkCompiler(new CompileOptions { Resources = resources, CompressStreams = false, CreationDate = Date }).Compile(sources, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var readback = PdfReadback.Open(pdf);
        var text = readback.FoldedAllText;
        Assert.Contains("Listing 1: Config", text, StringComparison.Ordinal);
        Assert.Contains("title: Not metadata", text, StringComparison.Ordinal);
        Assert.Contains("Figure 1: Flow", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sources that are embedded with <c>AttachSources</c> are the files as they were read for a code or
    ///     text file (with the description of a listing source), the Markdown as before, and nothing for a picture.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_AttachSources_EmbedsListingTextAndNoPicture()
    {
        // Arrange
        var picture = new PictureRef("flow.mmd", null, ".mmd", null, null, null);
        var resources = new MemoryResources().Add("docs/flow.mmd", "graph TD; A-->B;");
        MarkdownSource[] sources =
        [
            new("docs/a.md", "# A\n"),
            new("docs/Hello.c", "int main(void)\r\n{\r\n  return 0;\r\n}\r\n") { Content = new ListingContent("int main(void)\n{\n  return 0;\n}", "c", 1, null) },
            new("docs/flow.mmd", string.Empty) { Content = new FigureContent(picture, "flow", null, null) }
        ];
        var options = new CompileOptions { Resources = resources, PdfA = PdfALevel.A3u, AttachSources = true, CompressStreams = false, CreationDate = Date };

        // Act
        var pdf = new PrintMarkCompiler(options).Compile(sources, out _);

        // Assert
        using var readback = PdfReadback.Open(pdf);
        var files = readback.Document.EmbeddedFiles.ToDictionary(file => file.Name!);
        Assert.Equal(["Hello.c", "a.md"], files.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("int main(void)\r\n{\r\n  return 0;\r\n}\r\n", System.Text.Encoding.UTF8.GetString(files["Hello.c"].GetBytes().ToArray()));
        Assert.Equal("Listing source", files["Hello.c"].Description);
        Assert.Equal("Markdown source", files["a.md"].Description);
    }
}
