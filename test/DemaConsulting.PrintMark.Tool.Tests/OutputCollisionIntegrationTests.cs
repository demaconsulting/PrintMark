using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the guarantee that a run never replaces or truncates a file that it read, with the tool as a
///     process: for each kind of file that a document reads (a Markdown file, a project, an imported defaults file, a theme,
///     a metadata file, an attachment, an include, a picture, diagram data, a font), the PDF file and the log are refused
///     when their path is that file, and the file keeps its bytes and no temporary file is left.
/// </summary>
[Collection("Sequential")]
public class OutputCollisionIntegrationTests
{
    /// <summary>
    ///     The wording of the refusal of a path that the command line names as an input (decided before anything is read).
    /// </summary>
    private const string NamedInputMessage = "is also an input file named on the command line";

    /// <summary>
    ///     The wording of the refusal of an output whose target is a file that the run read (decided when the output is written).
    /// </summary>
    private const string ReadFileMessage = "because it is a file that the run read";

    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\" viewBox=\"0 0 40 20\"><rect width=\"40\" height=\"20\" fill=\"#336699\"/></svg>";

    private const string Values = "a,b\nAlphaItem,3\nBetaItem,5\nGammaItem,2\n";

    private const string Chart = "# Chart\n\n```vega-lite\n{\"data\":{\"url\":\"values.csv\"},\"mark\":{\"type\":\"bar\",\"color\":\"#336699\"},\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    private const string FontTheme = "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.otf}}\nstyles: {body: {font: body}}\n";

    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    /// <summary>
    ///     A document that reads one kind of file, and which file that is.
    /// </summary>
    /// <param name="Arguments">The command-line arguments that compile the document (without any output option).</param>
    /// <param name="ReadFile">The path of the file that the compilation reads, relative to the scratch folder.</param>
    /// <param name="Named">Whether the command line names the file (a Markdown file, a project, a theme), so that it is refused up front.</param>
    private sealed record Document(string[] Arguments, string ReadFile, bool Named);

    /// <summary>
    ///     Gets the kinds of file that a document reads.
    /// </summary>
    public static TheoryData<string> Kinds => new()
    {
        "markdown", "project", "defaults", "theme", "metadata", "attachment", "include", "image", "diagram-data", "font", "project-font"
    };

    private static void Write(ScratchDirectory folder, string relative, string text)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static void WriteFont(ScratchDirectory folder, string relative)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), path, overwrite: true);
    }

    /// <summary>
    ///     Writes the smallest document that reads a kind of file.
    /// </summary>
    /// <param name="folder">The scratch folder.</param>
    /// <param name="kind">The kind of file.</param>
    /// <returns>How to compile the document, and which file it reads.</returns>
    private static Document Build(ScratchDirectory folder, string kind)
    {
        switch (kind)
        {
            case "markdown":
                Write(folder, "a.md", "# A\n\nText.\n");
                return new Document(["a.md"], "a.md", true);
            case "project":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                return new Document(["printmark.yaml"], "printmark.yaml", true);
            case "defaults":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "definition.yaml", "input-files: [a.md]\nx-printmark: {project: shared.yaml}\n");
                Write(folder, "shared.yaml", "printmark: 1\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
                return new Document(["definition.yaml"], "shared.yaml", false);
            case "theme":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "brand.yaml", "printmark-theme: 1\n");
                return new Document(["a.md", "--theme", "brand.yaml"], "brand.yaml", true);
            case "metadata":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "meta.yaml", "title: Kept\n");
                Write(folder, "printmark.yaml", "printmark: 1\nmetadata-files: [meta.yaml]\nfiles: [a.md]\n");
                return new Document(["printmark.yaml"], "meta.yaml", false);
            case "attachment":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "notes.txt", "notes to embed\n");
                Write(folder, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [notes.txt]}\n");
                return new Document(["printmark.yaml"], "notes.txt", false);
            case "include":
                Write(folder, "a.md", "# A\n\n```cs {include=\"inc.cs\"}\n```\n");
                Write(folder, "inc.cs", "int included = 1;\n");
                return new Document(["a.md"], "inc.cs", false);
            case "image":
                Write(folder, "a.md", "# A\n\n![A picture](pic.svg)\n");
                Write(folder, "pic.svg", Svg);
                return new Document(["a.md"], "pic.svg", false);
            case "diagram-data":
                Write(folder, "a.md", Chart);
                Write(folder, "values.csv", Values);
                return new Document(["a.md"], "values.csv", false);
            case "font":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "t.yaml", FontTheme);
                WriteFont(folder, "Body-Regular.otf");
                return new Document(["a.md", "--theme", "t.yaml"], "Body-Regular.otf", false);
            case "project-font":
                Write(folder, "a.md", "# A\n\nText.\n");
                Write(folder, "t.yaml", FontTheme);
                WriteFont(folder, "Body-Regular.otf");
                Write(folder, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                return new Document(["printmark.yaml"], "Body-Regular.otf", false);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of file.");
        }
    }

    /// <summary>
    ///     Runs the tool in the scratch folder.
    /// </summary>
    private (int Exit, string Output, string Error) Run(ScratchDirectory folder, params string[] arguments)
    {
        var exit = Runner.RunSeparately(out var stdout, out var stderr, folder.Path, "dotnet", [_dllPath, .. arguments]);
        return (exit, stdout, stderr);
    }

    /// <summary>
    ///     Finds the temporary files that an interrupted or refused write leaves below a folder.
    /// </summary>
    private static IEnumerable<string> Temporaries(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(file => Scope.IsTemporaryName(Path.GetFileName(file)));

    /// <summary>
    ///     Test that a PDF file whose path is a file that the document reads is refused and the file keeps its bytes, for
    ///     every kind of file that a document reads.
    /// </summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void PrintMarkTool_PdfTarget_IsAFileTheRunRead_IsRefusedAndKeepsTheFile(string kind)
    {
        // Arrange: a document that reads one kind of file, and the bytes of that file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var document = Build(folder, kind);
        var path = Path.Join(folder.Path, document.ReadFile);
        var before = File.ReadAllBytes(path);

        // Act: name the file as the PDF output
        var run = Run(folder, [.. document.Arguments, "--output", document.ReadFile]);

        // Assert: refused with exit code 1 and the wording for its kind, the file is intact, and nothing is left behind
        Assert.Equal(1, run.Exit);
        Assert.Contains(document.Named ? NamedInputMessage : ReadFileMessage, run.Error, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a log whose path is a file that the document reads is refused and the file keeps its bytes, for every
    ///     kind of file that a document reads.
    /// </summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void PrintMarkTool_LogTarget_IsAFileTheRunRead_IsRefusedAndKeepsTheFile(string kind)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var document = Build(folder, kind);
        var path = Path.Join(folder.Path, document.ReadFile);
        var before = File.ReadAllBytes(path);

        // Act: name the file as the log
        var run = Run(folder, [.. document.Arguments, "--output", "out.pdf", "--log", document.ReadFile]);

        // Assert: refused with exit code 1 and the wording for its kind (a named file when the log is opened, the others
        // when the run ends), the file is intact, and nothing is left behind
        Assert.Equal(1, run.Exit);
        Assert.Contains(document.Named ? "Failed to open log file" : $"The PDF file 'out.pdf' was written, but the log file '{document.ReadFile}' was not written {ReadFileMessage}", run.Error, StringComparison.Ordinal);
        Assert.Equal(!document.Named, File.Exists(Path.Join(folder.Path, "out.pdf")));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a plain run whose log is a picture of the document keeps the picture (the log used to replace it).
    /// </summary>
    [Fact]
    public void PrintMarkTool_PlainMarkdownRun_LogIsAnImage_IsRefusedAndKeepsTheImage()
    {
        // Arrange: a document with a PNG picture, and the picture named as the log
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# A\n\n![A picture](pic.png)\n");
        var picture = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        File.WriteAllBytes(Path.Join(folder.Path, "pic.png"), picture);

        // Act
        var run = Run(folder, "a.md", "-o", "out.pdf", "--log", "pic.png");

        // Assert: the picture still decodes as it did, the PDF file was written, and the run failed
        Assert.Equal(1, run.Exit);
        Assert.Equal(picture, File.ReadAllBytes(Path.Join(folder.Path, "pic.png")));
        Assert.True(File.Exists(Path.Join(folder.Path, "out.pdf")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a project whose output template names a picture that the document uses is refused and the picture is
    ///     kept (a picture was not one of the inputs of the project).
    /// </summary>
    [Fact]
    public void PrintMarkTool_ProjectNamedOutput_IsAnImageTheDocumentUses_IsRefused()
    {
        // Arrange: the output of the project is the name of its picture
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# A\n\n![A picture](pic.svg)\n");
        Write(folder, "pic.svg", Svg);
        Write(folder, "printmark.yaml", "printmark: 1\noutput: \"pic.svg\"\nfiles: [a.md]\n");

        // Act
        var run = Run(folder, "printmark.yaml");

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains(ReadFileMessage, run.Error, StringComparison.Ordinal);
        Assert.Equal(Svg, File.ReadAllText(Path.Join(folder.Path, "pic.svg")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a PDF file that is a hard link to a file that the document includes is refused, and both names keep
    ///     their content (a hard link needs no privilege, so this runs everywhere).
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputIsHardLinkToAnIncludedFile_IsRefusedAndKeepsBothNames()
    {
        // Arrange: an include, and a hard link to it that is named as the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var document = Build(folder, "include");
        var link = LinkGate.Create(folder, LinkKind.HardLink, "link.pdf", "inc.cs");

        // Act
        var run = Run(folder, [.. document.Arguments, "--output", "link.pdf"]);

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains(ReadFileMessage, run.Error, StringComparison.Ordinal);
        Assert.Equal("int included = 1;\n", File.ReadAllText(link));
        Assert.Equal("int included = 1;\n", File.ReadAllText(Path.Join(folder.Path, "inc.cs")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a log that is a hard link to a picture of the document is refused, and both names keep their content.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogIsHardLinkToAnImage_IsRefusedAndKeepsBothNames()
    {
        // Arrange: a picture, and a hard link to it that is named as the log
        using var folder = ScratchDirectory.Create("printmark_test_");
        var document = Build(folder, "image");
        var link = LinkGate.Create(folder, LinkKind.HardLink, "run.log", "pic.svg");

        // Act
        var run = Run(folder, [.. document.Arguments, "--output", "out.pdf", "--log", "run.log"]);

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains("The PDF file 'out.pdf' was written, but the log file 'run.log' was not written", run.Error, StringComparison.Ordinal);
        Assert.Equal(Svg, File.ReadAllText(link));
        Assert.Equal(Svg, File.ReadAllText(Path.Join(folder.Path, "pic.svg")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a log that collides with a file that the document reads, found only at the end of the run, is reported
    ///     as a log problem only: the message says that the PDF file was written, the PDF file is complete, the file that
    ///     the log named keeps its bytes, the entries of the run are on the console, and no temporary log is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LateLogRefusal_SaysThePdfSucceededAndKeepsNoTemporaryLog()
    {
        // Arrange: a picture of the document, named as the log (known to be read only when the document is compiled)
        using var folder = ScratchDirectory.Create("printmark_test_");
        var document = Build(folder, "image");

        // Act
        var run = Run(folder, [.. document.Arguments, "--output", "out.pdf", "--log", "pic.svg"]);

        // Assert: exit code 1, the PDF file exists and is a PDF, the message names both files, the console has the result
        // line that the log would have held, and the picture and the folder are as they were
        Assert.Equal(1, run.Exit);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "out.pdf")));
        Assert.Contains($"Error: The PDF file 'out.pdf' was written, but the log file 'pic.svg' was not written {ReadFileMessage}; the log entries are on the console, so choose another --log path", run.Error, StringComparison.Ordinal);
        Assert.Contains("Wrote out.pdf", run.Output, StringComparison.Ordinal);
        Assert.Equal(Svg, File.ReadAllText(Path.Join(folder.Path, "pic.svg")));
        Assert.Empty(Temporaries(folder.Path));
        Assert.Equal(["a.md", "out.pdf", "pic.svg"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Test that a log whose path is the PDF file that the run wrote keeps the short message of the log alone (the PDF
    ///     file is the file that the log collides with, so there is no separate success to report).
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogIsThePdfFile_KeepsTheShortMessage()
    {
        // Arrange: a project whose own output is the file that the log names (known only when the PDF file is written)
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# A\n\nText.\n");
        Write(folder, "printmark.yaml", "printmark: 1\noutput: o.pdf\nfiles: [a.md]\n");

        // Act
        var run = Run(folder, "printmark.yaml", "--log", "o.pdf");

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains($"Error: The log file 'o.pdf' was not written {ReadFileMessage}", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("was written, but", run.Error, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "o.pdf")));
    }

    /// <summary>
    ///     Test that an output folder that is a file is reported as such, before anything is read or written.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDirIsAFile_SaysItMustBeAFolderAndWritesNothing()
    {
        // Arrange: a project, and a file at the path of the output folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        Build(folder, "project");
        Write(folder, "out", "I am a file");

        // Act
        var run = Run(folder, "printmark.yaml", "--output-dir", "out");

        // Assert: exit code 1 with the clear message, and the file and the folder are as they were
        Assert.Equal(1, run.Exit);
        Assert.Contains("Error: --output-dir 'out' must be a folder, but it is a file", run.Error, StringComparison.Ordinal);
        Assert.Equal("I am a file", File.ReadAllText(Path.Join(folder.Path, "out")));
        Assert.Equal(["a.md", "out", "printmark.yaml"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Test that an output folder that is a link to the folder of a picture, with a template that names the picture, is
    ///     refused by file identity and the picture is kept (skipped where links cannot be made).
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDirIsALinkedFolder_TemplateNamesAnImageOfTheFolder_IsRefused()
    {
        // Arrange: the project and its picture in a real folder, and a link to that folder as the output folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "real/a.md", "# A\n\n![A picture](pic.svg)\n");
        Write(folder, "real/pic.svg", Svg);
        Write(folder, "real/printmark.yaml", "printmark: 1\noutput: \"pic.svg\"\nfiles: [a.md]\n");
        LinkGate.Create(folder, LinkGate.FolderKind, "link", "real");

        // Act
        var run = Run(folder, "real/printmark.yaml", "--output-dir", "link");

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains(ReadFileMessage, run.Error, StringComparison.Ordinal);
        Assert.Equal(Svg, File.ReadAllText(Path.Join(folder.Path, "real", "pic.svg")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a run that fails before anything is read (no output file) and whose log names a file of the command
    ///     line keeps that file: the log path is checked against the files that the command line names.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FailureBeforeAnyRead_LogNamesANamedInput_KeepsTheInput()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# A\n");

        // Act: no --output, so the run is a usage error
        var run = Run(folder, "a.md", "--log", "a.md");

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains(NamedInputMessage, run.Error, StringComparison.Ordinal);
        Assert.Equal("# A\n", File.ReadAllText(Path.Join(folder.Path, "a.md")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a project run that fails before the project is loaded keeps a file that the project lists when the log
    ///     names it: the files that the project lists are not known until it is loaded, so an existing file is never
    ///     replaced by the log of such a run.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FailureBeforeTheLoad_LogNamesAFileTheProjectLists_KeepsTheFile()
    {
        // Arrange: a project that lists a.md
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# A\n");
        Write(folder, "printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: o.pdf\n");

        // Act: --output and --output-dir cannot be combined, which is found before the project is loaded
        var run = Run(folder, "printmark.yaml", "--output", "x.pdf", "--output-dir", "out", "--log", "a.md");

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Equal("# A\n", File.ReadAllText(Path.Join(folder.Path, "a.md")));
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a failing run leaves a PDF file that existed before untouched, and that its log is written at the end
    ///     of the run, over the previous log, with the entries of the run.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FailingRun_PreviousPdfIsUntouchedAndLogHoldsTheRun()
    {
        // Arrange: a previous PDF file and a previous log, and a run whose input is missing
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "out.pdf", "previous pdf");
        Write(folder, "run.log", "previous log\n");

        // Act
        var run = Run(folder, "missing.md", "-o", "out.pdf", "--log", "run.log");

        // Assert: the PDF file is untouched, the log is the log of this run, and nothing is left behind
        Assert.Equal(1, run.Exit);
        Assert.Equal("previous pdf", File.ReadAllText(Path.Join(folder.Path, "out.pdf")));
        var log = File.ReadAllText(Path.Join(folder.Path, "run.log"));
        Assert.StartsWith("PrintMark version", log, StringComparison.Ordinal);
        Assert.Contains("was not found", log, StringComparison.Ordinal);
        Assert.DoesNotContain("previous log", log, StringComparison.Ordinal);
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a successful run writes the log at its path when the run ends, with the banner and the result line,
    ///     and that the PDF file and the log are written together in one folder.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogIsWrittenAtTheEndOfTheRun_HoldsTheWholeRun()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# A\n\nText.\n");

        // Act
        var run = Run(folder, "a.md", "-o", "out/doc.pdf", "--log", "out/run.log");

        // Assert: both files exist, the log has the banner and the result line, and no temporary file is left
        Assert.Equal(0, run.Exit);
        Assert.True(File.Exists(Path.Join(folder.Path, "out", "doc.pdf")));
        var log = File.ReadAllText(Path.Join(folder.Path, "out", "run.log"));
        Assert.StartsWith("PrintMark version", log, StringComparison.Ordinal);
        Assert.Contains("Wrote out/doc.pdf", log.Replace('\\', '/'), StringComparison.Ordinal);
        Assert.Empty(Temporaries(folder.Path));
    }

    /// <summary>
    ///     Test that a results file that is a file that the command line names is refused, with the wording of the
    ///     preflight, and that the file keeps its bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsFile_IsAFileTheRunRead_IsRefused()
    {
        // Arrange: an input that has the name of a results file
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "results.xml", "<keep/>");

        // Act
        var run = Run(folder, "--validate", "results.xml", "--results", "results.xml");

        // Assert
        Assert.Equal(1, run.Exit);
        Assert.Contains("Failed to write results file: the file " + NamedInputMessage, run.Output + run.Error, StringComparison.Ordinal);
        Assert.Equal("<keep/>", File.ReadAllText(Path.Join(folder.Path, "results.xml")));
        Assert.Empty(Temporaries(folder.Path));
    }
}
