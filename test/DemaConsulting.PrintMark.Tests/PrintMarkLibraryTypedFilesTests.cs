using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the documents that are composed from typed files: a project that lists Markdown, code, text, and
///     picture files and has a fenced code block that includes a file, compiled strictly and read back from the finished PDF
///     file (the listings with their captions and numbers, the figure, no heading from a listing, the accessibility check, the
///     PDF/A check and the embedded sources), the same file for the same input, and the confinement of every file that a
///     document reads by the file scope of the caller.
/// </summary>
public class PrintMarkLibraryTypedFilesTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Intro = "# Overview\n\nThe parser is in @lst:parse, the build log in @lst:log, and the flow in @fig:flow.\n\n```cs {include=\"src/Parser.cs\" lines=\"4\" caption=\"One line\" #lst:one}\n```\n";

    private const string Project = """
        printmark: 1
        output: out.pdf
        pdfa: a3u
        attachments: {sources: true}
        parts:
          - {id: contents, kind: toc, title: Contents}
          - id: body
            files:
              - intro.md
              - {path: src/Parser.cs, caption: "The parser", label: "lst:parse", line-numbers: true, highlight: "2"}
              - {path: build.log, caption: "Build log", label: "lst:log"}
              - {path: diagrams/flow.mmd, caption: "The flow", label: "fig:flow", width: 60%}
              - rules.vhd
        """;

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static void WriteFiles(ScratchDirectory scratch)
    {
        Write(scratch, "printmark.yaml", Project);
        Write(scratch, "intro.md", Intro);
        Write(scratch, "src/Parser.cs", "// Parser\nnamespace Demo\n{\n    public sealed class Parser { }\n}\n");
        Write(scratch, "build.log", "Build started\n# this is not a heading\nBuild finished\n");
        Write(scratch, "diagrams/flow.mmd", "graph TD; A-->B;\n");
        Write(scratch, "rules.vhd", "entity blinker is port (clk : in std_logic); end blinker;\n");
    }

    private static byte[] Compile(ScratchDirectory scratch, out CompileResult result, bool strict = true)
    {
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves that a project of Markdown, code, text, and picture files and an included file compiles with strict rules
    ///     and no diagnostic: the listings are in the PDF file as numbered captions with their lines (the included lines too),
    ///     the references to them are numbers, the figure has its caption, the log has no heading in the contents, and the
    ///     file passes the accessibility and PDF/A checks.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TypedFiles_Project_ComposesListingsAndFiguresStrictlyAndAccessibly()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFiles(scratch);

        // Act
        var bytes = Compile(scratch, out var result);

        // Assert: nothing is reported (strict), and the checkers find nothing
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(DemaConsulting.PdfKit.PdfAChecker.Check(pdf.Document));

        // Assert: the captions are numbered in document order (the included listing comes first), and the references say so
        var text = pdf.FoldedAllText;
        Assert.Contains("Listing 1: One line", text, StringComparison.Ordinal);
        Assert.Contains("Listing 2: The parser", text, StringComparison.Ordinal);
        Assert.Contains("Listing 3: Build log", text, StringComparison.Ordinal);
        Assert.Contains("Figure 1: The flow", text, StringComparison.Ordinal);
        Assert.Contains("The parser is in Listing 2, the build log in Listing 3, and the flow in Figure 1.", text, StringComparison.Ordinal);

        // Assert: the lines of the files are there, the line of the include (a single line), the whole file otherwise
        Assert.Contains("public sealed class Parser { }", text, StringComparison.Ordinal);
        Assert.Contains("namespace Demo", text, StringComparison.Ordinal);
        Assert.Contains("Build finished", text, StringComparison.Ordinal);
        Assert.Contains("entity blinker is port", text, StringComparison.Ordinal);

        // Assert: a line that looks like a heading in a log is no heading: the outline holds the one heading of the Markdown file
        Assert.Equal(["Overview"], pdf.Document.Outline.Descendants().Select(item => item.Title).Where(title => title != "Contents").ToList());
        Assert.Contains("# this is not a heading", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sources that are embedded in a PDF/A file are the files as they were written: the Markdown, the
    ///     code, and the log, each under its path, and no entry for the picture, which is not text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TypedFiles_AttachedSources_AreTheTextOfCodeAndTextFilesButNotPictures()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFiles(scratch);

        // Act
        var bytes = Compile(scratch, out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var names = pdf.Document.EmbeddedFiles.Select(file => file.Name).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["build.log", "intro.md", "rules.vhd", "src/Parser.cs"], names);
    }

    /// <summary>
    ///     Proves that the same input gives the same file, with listings, a figure, and an include.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TypedFiles_Output_IsDeterministic()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFiles(scratch);

        // Act
        var first = Compile(scratch, out _);
        var second = Compile(scratch, out _);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that an included file is read through the file scope of the caller: a file inside the roots is shown, and a
    ///     file outside them (by <c>..</c>) is refused with a warning at the fence (an error in a strict project), its text
    ///     reaches no page, and the rest of the document is unaffected.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TypedFiles_IncludeThroughAConfinedScope_RefusesFilesOutsideTheRoots()
    {
        // Arrange: a project folder with a Markdown file that includes a file inside and a file beside the folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [doc.md]\n");
        Write(scratch, "p/doc.md", "Intro.\n\n```text {include=\"inside.txt\"}\n```\n\n```text {include=\"../secret.txt\"}\n```\n");
        Write(scratch, "p/inside.txt", "visible inside\n");
        Write(scratch, "secret.txt", "TOPSECRET\n");
        var folder = Path.Join(scratch.Path, "p");
        using var scope = Scope.Contained(folder, [folder], LinkMode.Within);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var strictProject = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out var result);
        new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(strictProject, out var strictResult);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.IncludeProblem);
        Assert.Equal((DiagnosticSeverity.Warning, "doc.md", 6), (warning.Severity, warning.Source, warning.Line ?? 0));
        Assert.Contains("outside the allowed roots", warning.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.IncludeProblem).Severity);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("visible inside", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("TOPSECRET", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("TOPSECRET", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an included file is read through the resolver of the options when sources are compiled from memory (no
    ///     file system), relative to the name of the source, and that a source that is compiled with no resolver reports the
    ///     include as unreadable instead of failing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TypedFiles_IncludeFromMemoryResources_ReadsTheResolverAndReportsWhenThereIsNone()
    {
        // Arrange
        var resources = new MemoryResources().Add("docs/code/Hello.c", "int main(void) { return 0; }\n");
        MarkdownSource[] sources = [new("docs/guide.md", "# Guide\n\n```c {include=\"code/Hello.c\" caption=\"Hello\"}\n```\n")];

        // Act
        var with = new PrintMarkCompiler(new CompileOptions { Resources = resources, CompressStreams = false, CreationDate = FixedDate }).Compile(sources, out var result);
        _ = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(sources, out var without);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(with);
        Assert.Contains("Listing 1: Hello", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("int main(void)", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains(without.Diagnostics, d => d.Code == DiagnosticCodes.IncludeProblem && d.Message.Contains("there is no file scope or resource resolver", StringComparison.Ordinal));
    }
}
