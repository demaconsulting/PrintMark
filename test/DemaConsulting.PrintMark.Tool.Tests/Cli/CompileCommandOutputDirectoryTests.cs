using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the output folder of the CompileCommand class (<c>--output-dir</c>): the name of the file comes from
///     the <c>output</c> template of the project (a project without one, and Markdown files on the command line, are
///     errors because no name is invented), the folder is created and may lie outside the allowed roots, and
///     <c>--output</c> cannot be combined with the folder.
/// </summary>
/// <remarks>
///     The tests run the command on a context built from real arguments and files in scratch folders and check the files
///     that it wrote. The content is a small synthetic documentation repository: one shared project and a collection that
///     imports it through a Pandoc defaults file.
/// </remarks>
[Collection("Sequential")]
public class CompileCommandOutputDirectoryTests
{
    /// <summary>
    ///     The name that the shared project of the synthetic repository gives to the document of the collection, when the
    ///     version is 1.2.3.
    /// </summary>
    private const string ExpectedName = "10020001-1.2.3 Acme Widget Library Overview Rev A.pdf";

    /// <summary>
    ///     The result of running the command: exit code, standard output, and standard error.
    /// </summary>
    /// <param name="ExitCode">The exit code of the context.</param>
    /// <param name="Output">What the command wrote to standard output.</param>
    /// <param name="Error">What the command wrote to standard error.</param>
    private sealed record RunResult(int ExitCode, string Output, string Error);

    /// <summary>
    ///     Runs the compile command on a context created from arguments, capturing the console.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and the captured output.</returns>
    private static RunResult Run(params string[] args)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);

            using var context = Context.Create(args);
            CompileCommand.Run(context);
            context.Finish();
            return new RunResult(context.ExitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Writes the synthetic repository: a shared project that carries the naming template, and a collection with a title
    ///     page and a Pandoc defaults file that imports the shared project.
    /// </summary>
    /// <param name="folder">The folder that holds the repository.</param>
    /// <returns>The path of the defaults file of the collection.</returns>
    private static string WriteRepository(ScratchDirectory folder)
    {
        folder.WriteText("docs/theme/shared.yaml", "printmark: 1\noutput: \"{docnumber}-{version} {title} {subtitle} Rev {docrev}.pdf\"\nparts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [\"${input-files}\"], start: next}\n");
        folder.WriteText("docs/overview/title.txt", "---\ntitle: Acme Widget Library\nsubtitle: Overview\ndocnumber: \"10020001\"\ndocrev: A\n---\n");
        folder.WriteText("docs/overview/intro.md", "# Introduction\n\nThe library builds widgets.\n");
        return folder.WriteText("docs/overview/definition.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");
    }

    /// <summary>
    ///     Test that the folder gets the file that the shared project names from the metadata, that the missing folder is
    ///     created with the subfolder the template names, and that the content scope is not widened: the folder is outside
    ///     the allowed root.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_OutsideTheAllowedRoots_WritesTheNamedFileAndCreatesTheFolder()
    {
        // Arrange: a repository confined to docs, and a staging folder beside it that does not exist yet
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var staging = ScratchDirectory.Create("printmark_staging_");
        var definition = WriteRepository(folder);
        var target = Path.Join(staging.Path, "artifacts", "documents");

        // Act
        var result = Run(definition, "--meta", "version=1.2.3", "--file-access", "within", "--allow-root", Path.Join(folder.Path, "docs"), "--strict", "--output-dir", target);

        // Assert: success, the exact name in the new folder, and a readable PDF with the title of the document
        Assert.Equal(0, result.ExitCode);
        var written = Path.Join(target, ExpectedName);
        Assert.True(File.Exists(written), result.Error);
        using var document = PdfDocument.Open(File.ReadAllBytes(written));
        Assert.Equal("Acme Widget Library", document.Info.Title);
        Assert.Contains("Wrote ", result.Output, StringComparison.Ordinal);
        Assert.Contains(ExpectedName, result.Output, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Path.Join(folder.Path, "docs", "theme"), "*.pdf"));
    }

    /// <summary>
    ///     Test that a folder inside the repository works with a log file in the same folder, so the local build of the issue
    ///     (folder and log beside each other) writes the PDF file and the log.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_InsideTheRepositoryWithLogInTheFolder_WritesBoth()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var definition = WriteRepository(folder);
        var target = Path.Join(folder.Path, "docs", "overview", "generated");
        var log = Path.Join(target, "printmark.log");

        // Act
        var result = Run(definition, "--meta", "version=1.2.3", "--meta", "date=2026-12-29", "--file-access", "within", "--allow-root", Path.Join(folder.Path, "docs"), "--strict", "--output-dir", target, "--log", log);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(Path.Join(target, ExpectedName)));
        Assert.Contains(ExpectedName, File.ReadAllText(log), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a template field without a value is an error with the folder, nothing is written, and the folder is
    ///     not created.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_MissingField_ReportsAndWritesNothing()
    {
        // Arrange: no version is given
        using var folder = ScratchDirectory.Create("printmark_test_");
        var definition = WriteRepository(folder);
        var target = Path.Join(folder.Path, "out");

        // Act
        var result = Run(definition, "--output-dir", target);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("PM0012", result.Error, StringComparison.Ordinal);
        Assert.Contains("'{version}'", result.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(target));
    }

    /// <summary>
    ///     Test that <c>--output</c> together with <c>--output-dir</c> is a usage error, for a project and for Markdown files:
    ///     exit code 1, a message that names both options, and nothing written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputAndOutputDirectory_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var definition = WriteRepository(folder);
        var markdown = Path.Join(folder.Path, "docs", "overview", "intro.md");
        var target = Path.Join(folder.Path, "out");
        var exact = Path.Join(folder.Path, "exact.pdf");

        // Act
        var project = Run(definition, "--meta", "version=1.2.3", "--output", exact, "--output-dir", target);
        var files = Run(markdown, "--output-dir", target, "-o", exact);

        // Assert
        Assert.Equal([1, 1], [project.ExitCode, files.ExitCode]);
        Assert.Contains("--output and --output-dir cannot be used together", project.Error, StringComparison.Ordinal);
        Assert.Contains("--output and --output-dir cannot be used together", files.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(target));
        Assert.False(File.Exists(exact));
    }

    /// <summary>
    ///     Test that a folder that is only white space is a usage error and writes nothing.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_WhiteSpace_IsAUsageError()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "# Title\n");

        // Act
        var result = Run(markdown, "--output-dir", " ");

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("--output-dir requires a folder", result.Error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that Markdown files on the command line with a folder are a usage error, with and without <c>--strict</c>,
    ///     <c>--meta</c>, and <c>--theme</c> (the options that load the files as a project): exit code 1, a message that says
    ///     that the folder holds the file that the <c>output</c> of a project names and points to <c>--output</c>, and
    ///     nothing written, not even the folder. No name is made from the title.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_MarkdownFiles_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("guide.md", "# User Guide\n\nText.\n");
        var theme = folder.WriteText("theme.yaml", "printmark: 1\n");
        var target = Path.Join(folder.Path, "build", "pdf");

        // Act
        var plain = Run(markdown, "--output-dir", target);
        var strict = Run(markdown, "--strict", "--output-dir", target);
        var meta = Run(markdown, "--meta", "version=1", "--output-dir", target);
        var themed = Run(markdown, "--theme", theme, "--output-dir", target);

        // Assert
        foreach (var result in new[] { plain, strict, meta, themed })
        {
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("--output-dir holds the file that the 'output' of a project names", result.Error, StringComparison.Ordinal);
            Assert.Contains("use --output <file.pdf>", result.Error, StringComparison.Ordinal);
        }

        Assert.False(Directory.Exists(Path.Join(folder.Path, "build")));
    }

    /// <summary>
    ///     Test that a project without an <c>output</c> (a Pandoc defaults file with a title) and a folder is an error that
    ///     names the missing <c>output</c> and the way out, with exit code 1, and that nothing is written: the file is not
    ///     named after the title, and the folder is not created.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_ProjectWithoutOutput_ReportsAndWritesNothing()
    {
        // Arrange: a defaults file with a title and no output
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("d/a.md", "Text.\n");
        var definition = folder.WriteText("d/definition.yaml", "input-files: [a.md]\nmetadata: {title: Widget Handbook}\nx-printmark: {base: defaults-file}\n");
        var target = Path.Join(folder.Path, "out");

        // Act
        var result = Run(definition, "--output-dir", target);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("PM0012", result.Error, StringComparison.Ordinal);
        Assert.Contains("the project has no 'output'", result.Error, StringComparison.Ordinal);
        Assert.Contains("set 'output' in the project", result.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(target));
        Assert.Empty(Directory.GetFiles(Path.Join(folder.Path, "d"), "*.pdf"));
    }

    /// <summary>
    ///     Test that a log file that is the file that the folder and the template name is refused (the PDF file is written
    ///     first and the log never replaces it), like a log that is the output file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_LogIsTheOutputFile_IsRefused()
    {
        // Arrange: a defaults file whose output names the file that the log is given
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("d/a.md", "# User Guide\n");
        var definition = folder.WriteText("d/definition.yaml", "input-files: [a.md]\nx-printmark: {base: defaults-file, output: \"User Guide.pdf\"}\n");
        var target = Path.Join(folder.Path, "out");
        var log = Path.Join(target, "User Guide.pdf");

        // Act
        var result = Run(definition, "--output-dir", target, "--log", log);

        // Assert: the PDF file is written first and keeps its path; the log is refused, and the run fails
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("The log file '", result.Error, StringComparison.Ordinal);
        Assert.StartsWith("%PDF", File.ReadAllText(log), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a file that the folder and the template name that is an input file is refused and left unchanged.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_OutputIsAnInputFile_IsRefused()
    {
        // Arrange: the title of the document is the name of its own source file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var source = folder.WriteText("d/a.md", "x\n");
        var definition = folder.WriteText("d/definition.yaml", "input-files: [a.md]\nx-printmark: {base: defaults-file, output: \"a.md\"}\n");

        // Act
        var result = Run(definition, "--output-dir", Path.Join(folder.Path, "d"));

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("also an input file", result.Error, StringComparison.Ordinal);
        Assert.Equal("x\n", File.ReadAllText(source));
    }

    /// <summary>
    ///     Test that a template that leaves the folder is an error and nothing is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_TemplateWithParentFolder_IsRefused()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("d/a.md", "x\n");
        var definition = folder.WriteText("d/definition.yaml", "input-files: [a.md]\nx-printmark: {base: defaults-file, output: \"../escape.pdf\"}\n");
        var target = Path.Join(folder.Path, "out");

        // Act
        var result = Run(definition, "--output-dir", target);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("must be a relative path without '..'", result.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(target));
        Assert.False(File.Exists(Path.Join(folder.Path, "escape.pdf")));
    }

    /// <summary>
    ///     Test that an output folder that is a link to the folder of an input names the input through the link, which is
    ///     refused by file identity: the input and the project keep their content (skipped where links cannot be made).
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_LinkToTheFolderOfAnInput_IsRefusedAndKeepsTheFiles()
    {
        // Arrange: the template names the input file, and the folder is a link to the folder of that file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("real/intro.md", "# Intro\n");
        var project = folder.WriteText("real/printmark.yaml", "printmark: 1\noutput: \"intro.md\"\nfiles: [intro.md]\n");
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link", "real");

        // Act
        var result = Run(project, "--output-dir", link);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file", result.Error, StringComparison.Ordinal);
        Assert.Equal("# Intro\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that an output folder that is a link to the folder of the project file, with a template that names the
    ///     project file or a metadata file of the project, is refused by file identity and the files keep their content
    ///     (skipped where links cannot be made).
    /// </summary>
    [Theory]
    [InlineData("printmark.yaml")]
    [InlineData("meta.yaml")]
    public void CompileCommand_Run_OutputDirectory_LinkToTheFolderOfAConfigurationFile_IsRefusedAndKeepsTheFiles(string name)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/intro.md", "# Intro\n");
        var meta = folder.WriteText("real/meta.yaml", "title: Kept\n");
        var project = folder.WriteText("real/printmark.yaml", $"printmark: 1\noutput: \"{name}\"\nmetadata-files: [meta.yaml]\nfiles: [intro.md]\n");
        var projectText = File.ReadAllText(project);
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link", "real");

        // Act
        var result = Run(project, "--output-dir", link);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal("title: Kept\n", File.ReadAllText(meta));
        Assert.Equal(projectText, File.ReadAllText(project));
    }

    /// <summary>
    ///     Test that a log that names, through a link to its folder, the shared project that a defaults file imports is
    ///     refused after the load and the shared project keeps its content (skipped where links cannot be made).
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_LogIsTheImportedProjectThroughALink_IsRefusedAndKeepsTheProject()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var definition = WriteRepository(folder);
        var shared = Path.Join(folder.Path, "docs", "theme", "shared.yaml");
        var before = File.ReadAllText(shared);
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "theme-link", "docs/theme");
        var target = Path.Join(folder.Path, "out");

        // Act
        var result = Run(definition, "--meta", "version=1.2.3", "--output-dir", target, "--log", Path.Join(link, "shared.yaml"));

        // Assert: the log is refused when the run ends, the PDF file is written, and the shared project is as it was
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("log file '", result.Error, StringComparison.Ordinal);
        Assert.Contains("a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllText(shared));
        Assert.True(Directory.Exists(target));
    }

    /// <summary>
    ///     Test that a log that is a metadata file of the project is refused after the load and the file keeps its content.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_LogIsAMetadataFileOfTheProject_IsRefusedAndKeepsTheFile()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("p/intro.md", "# Intro\n");
        var meta = folder.WriteText("p/meta.yaml", "title: Kept\n");
        var project = folder.WriteText("p/printmark.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nmetadata-files: [meta.yaml]\nfiles: [intro.md]\n");

        // Act
        var result = Run(project, "--output-dir", Path.Join(folder.Path, "out"), "--log", meta);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("log file '", result.Error, StringComparison.Ordinal);
        Assert.Contains("a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal("title: Kept\n", File.ReadAllText(meta));
    }

    /// <summary>
    ///     Test that a folder that is a file is an error that says so, for a project and for a project with the other
    ///     options, with nothing written and the file kept.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_IsAFile_SaysItMustBeAFolderAndWritesNothing()
    {
        // Arrange: the repository, and a file where the folder should be
        using var folder = ScratchDirectory.Create("printmark_test_");
        var definition = WriteRepository(folder);
        var target = folder.WriteText("out", "a file");

        // Act
        var result = Run(definition, "--meta", "version=1.2.3", "--output-dir", target);

        // Assert: exit code 1 with the message, and the file is as it was
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"Error: --output-dir '{target}' must be a folder, but it is a file", result.Error, StringComparison.Ordinal);
        Assert.Equal("a file", File.ReadAllText(target));
        Assert.Empty(Directory.GetFiles(Path.Join(folder.Path, "docs", "theme"), "*.pdf"));
    }

    /// <summary>
    ///     Test that an existing folder and a folder that does not exist yet are not mistaken for a file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDirectory_ExistingAndMissingFolder_AreNotFiles()
    {
        // Arrange: the repository, a folder that exists, and one that does not
        using var folder = ScratchDirectory.Create("printmark_test_");
        var definition = WriteRepository(folder);
        var existing = Path.Join(folder.Path, "existing");
        Directory.CreateDirectory(existing);
        var missing = Path.Join(folder.Path, "missing");

        // Act
        var inExisting = Run(definition, "--meta", "version=1.2.3", "--output-dir", existing);
        var inMissing = Run(definition, "--meta", "version=1.2.3", "--output-dir", missing);

        // Assert
        Assert.Equal([0, 0], [inExisting.ExitCode, inMissing.ExitCode]);
        Assert.True(File.Exists(Path.Join(existing, ExpectedName)));
        Assert.True(File.Exists(Path.Join(missing, ExpectedName)));
    }

    /// <summary>
    ///     Test that a literal <c>--output</c> with field syntax is written as given, with the hint <c>PM0054</c> as a
    ///     warning that suggests the <c>output</c> of the project and <c>--output-dir</c>, for Markdown files and for a
    ///     project, and that the run still succeeds.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LiteralOutputWithFieldSyntax_WarnsAndWritesTheLiteralName()
    {
        // Arrange: a Markdown file, and a project, each with an output path that looks like a template
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "# Title\n");
        var project = folder.WriteText("p/printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        folder.WriteText("p/a.md", "# Title\n");
        var plainTarget = Path.Join(folder.Path, "{docnumber}.pdf");
        var projectTarget = Path.Join(folder.Path, "{title}-out.pdf");

        // Act
        var plain = Run(markdown, "--output", plainTarget);
        var viaProject = Run(project, "--output", projectTarget);

        // Assert: exit code 0, the warning with the code and both suggestions, and the file with the braces in its name
        Assert.Equal([0, 0], [plain.ExitCode, viaProject.ExitCode]);
        Assert.Contains("Warning: PM0054: --output is used as written", plain.Error, StringComparison.Ordinal);
        Assert.Contains("looks like a field template; name the file with 'output' in the project and choose the folder with --output-dir", plain.Error, StringComparison.Ordinal);
        Assert.Contains("Warning: PM0054: ", viaProject.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(plainTarget));
        Assert.True(File.Exists(projectTarget));
    }

    /// <summary>
    ///     Test that no hint is given for an output path without field syntax, including braces that are not a field.
    /// </summary>
    [Theory]
    [InlineData("plain.pdf")]
    [InlineData("brace{.pdf")]
    [InlineData("empty{}.pdf")]
    [InlineData("space{a b}.pdf")]
    public void CompileCommand_Run_LiteralOutputWithoutFieldSyntax_GivesNoHint(string name)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "# Title\n");

        // Act
        var result = Run(markdown, "--output", Path.Join(folder.Path, name));

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain("PM0054", result.Error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--strict</c> does not escalate the hint, and that <c>--severity</c> changes it: to an error that
    ///     stops the run before anything is written, and to a note.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LiteralOutputHint_StrictKeepsItAWarningAndSeverityChangesIt()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "# Title\n");
        var target = Path.Join(folder.Path, "{docnumber}.pdf");

        // Act
        var strict = Run(markdown, "--output", target, "--strict");
        File.Delete(target);
        var asError = Run(markdown, "--output", target, "--severity", "PM0054=error");
        var errorWritten = File.Exists(target);
        var asNote = Run(markdown, "--output", target, "--severity", "PM0054=info");

        // Assert: a warning in strict mode with exit code 0; an error with exit code 1 and no file; a note with exit code 0
        Assert.Equal(0, strict.ExitCode);
        Assert.Contains("Warning: PM0054: ", strict.Error, StringComparison.Ordinal);
        Assert.Equal(1, asError.ExitCode);
        Assert.Contains("Error: PM0054: ", asError.Error, StringComparison.Ordinal);
        Assert.False(errorWritten);
        Assert.Equal(0, asNote.ExitCode);
        Assert.Contains("Info: PM0054: ", asNote.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning: PM0054", asNote.Error, StringComparison.Ordinal);
    }
}
