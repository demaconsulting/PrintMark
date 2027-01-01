using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the project mode of the CompileCommand class: <c>--project</c>, positional YAML files,
///     <c>--meta</c>, <c>--strict</c>, <c>--theme</c>, <c>--pdfa</c>, and <c>--attach-sources</c>.
/// </summary>
/// <remarks>
///     The tests run the command on a context built from real arguments and files in a scratch folder and read the
///     written PDF file back with the PDF library. The options themselves are verified in the context tests.
/// </remarks>
[Collection("Sequential")]
public class ProjectCommandTests
{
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
    ///     Test that a native project compiles to the output named in the project, with the metadata in the PDF.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_NativeProject_WritesPdfAtProjectOutputWithMetadata()
    {
        // Arrange: a project in a subfolder with an output template
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("p/a.md", "# Intro\n\nHello world.\n");
        var project = folder.WriteText("p/printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{title}.pdf\"\nmetadata: {title: Doc, author: Jane}\n");

        // Act: the project is the only argument; the output is in the project folder, so the base folder is the scratch folder
        var result = Run(project);

        // Assert: the output name came from the project, and the info from the metadata
        Assert.Equal(0, result.ExitCode);
        var output = Path.Join(Path.GetDirectoryName(project)!.Replace('\\', '/'), "Doc.pdf").Replace('\\', '/');
        Assert.Contains($"Wrote {output} (1 page)", result.Output.Replace('\\', '/'), StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(Path.GetDirectoryName(project)!, "Doc.pdf")));
        Assert.Equal("Doc", document.Info.Title);
        Assert.Equal("Jane", document.Info.Author);
    }

    /// <summary>
    ///     Test that --pandoc-base defaults-file reaches the project loader: bare names beside the defaults file compile, and
    ///     without the option the same file is reported as missing, with the hint.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PandocBaseOption_ResolvesInputsAgainstTheDefaultsFile()
    {
        // Arrange: the defaults file names its inputs by bare name; the working folder of the test process is elsewhere
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("d/a.md", "# Intro\n\nHello world.\n");
        var definition = folder.WriteText("d/definition.yaml", "input-files: [a.md]\n");
        var output = Path.Join(folder.Path, "out.pdf");

        // Act
        var without = Run(definition, "-o", output);
        var with = Run(definition, "--pandoc-base", "defaults-file", "-o", output);

        // Assert
        Assert.Equal(1, without.ExitCode);
        Assert.Contains("'a.md' was not found", without.Error, StringComparison.Ordinal);
        Assert.Equal(0, with.ExitCode);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Test that the language and the keywords of a project stay when the command line gives neither.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithLanguageAndKeywords_KeptWhenCommandLineGivesNone()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: P, keywords: [one, two], language: de-DE}\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(project, "-o", output);

        // Assert
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("de-DE", document.Language);
        Assert.Equal("one, two", document.Info.Keywords);
    }

    /// <summary>
    ///     Test that --output is literal, and that --meta, --title, and --author override the project.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithOverrides_CommandLineWins()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Inline, author: Inline Author, version: \"1\"}\n");
        var output = folder.PathOf("literal {title}.pdf");

        // Act
        var result = Run("--project", project, "-o", output, "--meta", "title=Meta", "--title", "Option", "--meta", "version=2", "--author", "CLI Author");

        // Assert: the file has the literal name; --title beat --meta title; author from --author
        Assert.Equal(0, result.ExitCode);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal("Option", document.Info.Title);
        Assert.Equal("CLI Author", document.Info.Author);
    }

    /// <summary>
    ///     Test that a project with a pdf-title template writes the expanded title to the information, that --title wins
    ///     over it, and that --meta can supply the template.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithPdfTitle_ExpandsTemplateAndTitleOptionWins()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Requirements, docnumber: TBD-1.0, pdf-title: \"{docnumber} {title}\"}\n");
        var templated = folder.PathOf("templated.pdf");
        var titled = folder.PathOf("titled.pdf");
        var viaMeta = folder.PathOf("meta.pdf");

        // Act
        var first = Run("--project", project, "-o", templated);
        var second = Run("--project", project, "-o", titled, "--title", "Option");
        var third = Run("--project", project, "-o", viaMeta, "--meta", "pdf-title={title} ({docnumber})");

        // Assert
        Assert.Equal((0, 0, 0), (first.ExitCode, second.ExitCode, third.ExitCode));
        using var templatedDocument = PdfDocument.Open(File.ReadAllBytes(templated));
        using var titledDocument = PdfDocument.Open(File.ReadAllBytes(titled));
        using var metaDocument = PdfDocument.Open(File.ReadAllBytes(viaMeta));
        Assert.Equal("TBD-1.0 Requirements", templatedDocument.Info.Title);
        Assert.Equal("Option", titledDocument.Info.Title);
        Assert.Equal("Requirements (TBD-1.0)", metaDocument.Info.Title);
    }

    /// <summary>
    ///     Test that the metadata key pdf-author is set with --meta (there is no option of its own) and sets the Author of
    ///     the PDF without listing a signer, that --author still sets the key author (so the named person signs, and the
    ///     Author is theirs when the project has no pdf-author), and that a pdf-author of the project wins for the Author
    ///     while --author stays a signer.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithPdfAuthor_MetaSetsItAndAuthorOptionStaysASigner()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nparts: [{id: body, files: [a.md]}, {id: sign, kind: signatories}]\nmetadata: {title: Report}\n");
        var withTemplate = folder.WriteText("template.yaml", "printmark: 1\nparts: [{id: body, files: [a.md]}, {id: sign, kind: signatories}]\nmetadata: {title: Report, pdf-author: Project Co}\n");
        var viaMeta = folder.PathOf("meta.pdf");
        var viaOption = folder.PathOf("option.pdf");
        var both = folder.PathOf("both.pdf");

        // Act
        var first = Run("--project", project, "-o", viaMeta, "--meta", "pdf-author=Example Co");
        var second = Run("--project", project, "-o", viaOption, "--author", "Ann Author");
        var third = Run("--project", withTemplate, "-o", both, "--author", "Ann Author");

        // Assert
        Assert.Equal((0, 0, 0), (first.ExitCode, second.ExitCode, third.ExitCode));
        using var metaDocument = PdfDocument.Open(File.ReadAllBytes(viaMeta));
        using var optionDocument = PdfDocument.Open(File.ReadAllBytes(viaOption));
        using var bothDocument = PdfDocument.Open(File.ReadAllBytes(both));
        Assert.Equal("Example Co", metaDocument.Info.Author);
        Assert.DoesNotContain("Example Co", PdfFile.AllText(metaDocument), StringComparison.Ordinal);
        Assert.Equal("Ann Author", optionDocument.Info.Author);
        Assert.Equal("Project Co", bothDocument.Info.Author);
        Assert.Contains("Ann Author", PdfFile.AllText(bothDocument), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --strict turns the warnings of a project into errors and writes nothing.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_StrictProjectWithWarning_ExitsOneAndWritesNothing()
    {
        // Arrange: an unknown key (a warning)
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nbogus: x\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var lax = Run(project, "-o", output);
        File.Delete(output);
        var strict = Run(project, "-o", output, "--strict");

        // Assert: the warning is only a warning without --strict
        Assert.Equal(0, lax.ExitCode);
        Assert.Contains("Warning:", lax.Error, StringComparison.Ordinal);
        Assert.Contains("PM0013", lax.Error, StringComparison.Ordinal);
        Assert.Equal(1, strict.ExitCode);
        Assert.Contains("Error:", strict.Error, StringComparison.Ordinal);
        Assert.Contains("PM0013", strict.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a field of the <c>output</c> without a value is an error with or without --strict: exit code 1, the
    ///     message names the field, no file is written, and a file that is already there (the <c>.pdf</c> that the empty name
    ///     would have replaced) is left as it was. A default (<c>{x|fallback}</c>) still works.
    /// </summary>
    /// <param name="strict">Whether --strict is given.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileCommand_Run_OutputFieldWithoutValue_ExitsOneWritesNothingAndKeepsTheExistingFile(bool strict)
    {
        // Arrange: the project folder already holds a '.pdf' (the name that '{rev}.pdf' would be without its field)
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{rev}.pdf\"\nmetadata: {title: T}\n");
        var withDefault = folder.WriteText("default.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{rev|draft}.pdf\"\nmetadata: {title: T}\n");
        var existing = folder.PathOf(".pdf");
        File.WriteAllText(existing, "precious");
        var before = Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order().ToArray();
        string[] extra = strict ? ["--strict"] : [];

        // Act
        var missing = Run([project, .. extra]);
        var afterMissing = Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order().ToArray();
        var defaulted = Run([withDefault, .. extra]);

        // Assert
        Assert.Equal(1, missing.ExitCode);
        Assert.Contains("Error:", missing.Error, StringComparison.Ordinal);
        Assert.Contains("needs the field '{rev}', which has no value", missing.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0015", missing.Error, StringComparison.Ordinal);
        Assert.Equal(before, afterMissing);
        Assert.Equal("precious", File.ReadAllText(existing));
        Assert.Equal(0, defaulted.ExitCode);
        Assert.True(File.Exists(folder.PathOf("draft.pdf")));
        Assert.Equal("precious", File.ReadAllText(existing));
    }

    /// <summary>
    ///     Test that two project files are refused with an error and exit code 1, and nothing is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_TwoProjectFiles_ReportsErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var a = folder.WriteText("a.yaml", "printmark: 1\nfiles: [x.md]\n");
        var b = folder.WriteText("b.yaml", "printmark: 1\nfiles: [x.md]\n");
        folder.WriteText("x.md", "x\n");
        var output = folder.PathOf("o.pdf");

        // Act
        var result = Run(a, b, "-o", output);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Only one project file", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that Markdown files next to a project file are refused with an error and exit code 1, and nothing is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MarkdownFilesNextToProject_ReportsErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("a.yaml", "printmark: 1\nfiles: [x.md]\n");
        var markdown = folder.WriteText("x.md", "x\n");
        var output = folder.PathOf("o.pdf");

        // Act
        var result = Run(project, markdown, "-o", output);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("cannot be listed next to a project file", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a project file that does not exist is an error naming it, with exit code 1 and nothing written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MissingProjectFile_ReportsErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var output = folder.PathOf("o.pdf");

        // Act
        var result = Run(folder.PathOf("none.yaml"), "-o", output);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("was not found", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a project that names no output, with no output option, is an error with exit code 1 and nothing written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithoutOutput_ReportsErrorAndWritesNothing()
    {
        // Arrange: a project without an output, and no --output option
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("x.md", "x\n");
        var project = folder.WriteText("a.yaml", "printmark: 1\nfiles: [x.md]\n");

        // Act
        var result = Run(project);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("No output file", result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(folder.Path, "*.pdf"));
    }

    /// <summary>
    ///     Test that an output file that is an input file of the project is refused, and the input keeps its content.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputIsInputOfProject_ReportsErrorAndKeepsInput()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("x.md", "x\n");
        var project = folder.WriteText("a.yaml", "printmark: 1\nfiles: [x.md]\n");

        // Act
        var result = Run(project, "-o", input);

        // Assert: the file is refused when the PDF file would replace it, by the read set and not by a list of inputs
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("was not written because it is a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal("x\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that a metadata value that is given both by a direct option and by --meta is decided by the option for
    ///     the subject, keywords, and language, that the last of a repeated direct option wins (the keywords of repeated
    ///     options are joined), and that the title and author options beat --meta too.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MetaCollidingWithDirectOptions_OptionsWinAndLastRepeatWins()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: P, subject: P, language: de-DE}\n");
        var output = folder.PathOf("out.pdf");

        // Act: every metadata key is given by --meta and by a direct option; some options are repeated
        var result = Run(
            project, "-o", output,
            "--meta", "subject=Meta Subject", "--meta", "keywords=meta", "--meta", "language=fr-FR",
            "--meta", "title=Meta Title", "--meta", "author=Meta Author",
            "--subject", "First Subject", "--subject", "Option Subject",
            "--keywords", "one, two", "--keywords", "three",
            "--language", "en-GB", "--title", "Option Title", "--author", "Option Author");

        // Assert
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("Option Subject", document.Info.Subject);
        Assert.Equal("one, two, three", document.Info.Keywords);
        Assert.Equal("en-GB", document.Language);
        Assert.Equal("Option Title", document.Info.Title);
        Assert.Equal("Option Author", document.Info.Author);
    }

    /// <summary>
    ///     Test that --meta alone, without a direct option, decides the subject, keywords, and language over the project.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MetaWithoutDirectOption_BeatsProject()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: P, subject: P, language: de-DE}\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(project, "-o", output, "--meta", "subject=Meta Subject", "--meta", "subject=Last Meta Subject", "--meta", "language=fr-FR");

        // Assert: the last repeated --meta key wins, and the value beats the project
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("Last Meta Subject", document.Info.Subject);
        Assert.Equal("fr-FR", document.Language);
    }
    /// <summary>
    ///     Test that a project with a missing input file reports the diagnostics and exits with 1.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithMissingInput_ReportsDiagnosticAndExitsOne()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [gone.md]\n");
        var output = folder.PathOf("o.pdf");

        // Act
        var result = Run(project, "-o", output);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("PM0012", result.Error, StringComparison.Ordinal);
        Assert.Contains("gone.md", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a Pandoc defaults file given as a positional argument is imported, and its ignored keys (the template
    ///     included) are printed as notes, not as warnings.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PandocDefaultsAsPositional_CompilesAndReportsIgnoredKeys()
    {
        // Arrange: the defaults file names its input by an absolute path, so it does not depend on the working folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var title = folder.WriteText("title.txt", "---\ntitle: From Title Txt\nauthor: Jane\n---\n");
        var body = folder.WriteText("body.md", "# Body\n\nText.\n");
        var defaults = folder.WriteText("definition.yaml", $"input-files:\n  - '{title.Replace('\\', '/')}'\n  - '{body.Replace('\\', '/')}'\ntemplate: t.html\nnumber-sections: true\n");
        var output = folder.PathOf("o.pdf");

        // Act
        var result = Run(defaults, "-o", output);

        // Assert: a note on the console, no warning
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("PM0014", result.Output + result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning:", result.Output + result.Error, StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal("From Title Txt", document.Info.Title);
        Assert.Equal("Jane", document.Info.Author);
    }

    /// <summary>
    ///     Test that a theme file given with --theme is applied to a project, and sets its page size.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ThemeOption_AppliesTheTheme()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        folder.WriteText("t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");

        // Act
        var result = Run(project, "-o", folder.PathOf("o.pdf"), "--theme", folder.PathOf("t.yaml"));

        // Assert: the theme file is applied (no later-feature warning) and sets the page size
        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain("PM0017", result.Error, StringComparison.Ordinal);
        using var pdf = PdfFile.Open(folder.PathOf("o.pdf"));
        Assert.Equal(595.28, pdf.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Proves that the page size option beats a theme only when it is given, also for plain Markdown files.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PageSizeOption_BeatsTheThemeOnlyWhenGiven()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a5\n");

        // Act
        var given = Run(folder.PathOf("a.md"), "-o", folder.PathOf("g.pdf"), "--theme", theme, "--page-size", "letter");
        var absent = Run(folder.PathOf("a.md"), "-o", folder.PathOf("n.pdf"), "--theme", theme);

        // Assert: plain Markdown files with a theme work too; the option counts only when given
        Assert.Equal(0, given.ExitCode);
        Assert.Equal(0, absent.ExitCode);
        using var withOption = PdfFile.Open(folder.PathOf("g.pdf"));
        using var withoutOption = PdfFile.Open(folder.PathOf("n.pdf"));
        Assert.Equal(612, withOption.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(419.53, withoutOption.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Proves that a theme file that is missing is an error.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ThemeOption_MissingFile_IsAnError()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");

        // Act
        var result = Run(project, "-o", folder.PathOf("o.pdf"), "--theme", "missing.yaml");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("PM0012", result.Error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --subject, --keywords, and --language replace the metadata of a project.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithDocumentOptions_AppliedToPdf()
    {
        // Arrange: a project that sets its own subject and language
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Doc, subject: Inline Subject, language: en-US}\n");
        var output = folder.PathOf("o.pdf");

        // Act
        var result = Run(project, "-o", output, "--subject", "Option Subject", "--keywords", "alpha, beta", "--language", "de-DE");

        // Assert: the command line wins over the project
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("Doc", document.Info.Title);
        Assert.Equal("Option Subject", document.Info.Subject);
        Assert.Equal("alpha, beta", document.Info.Keywords);
        Assert.Equal("de-DE", document.Language);
    }

    /// <summary>
    ///     Test that --meta values replace the metadata of a project, also in the fields of its output name.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithMetaOption_OverridesMetadataAndOutputName()
    {
        // Arrange: a project whose output name uses the version field
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("p/a.md", "Text.\n");
        var project = folder.WriteText("p/printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"Book {version}.pdf\"\nmetadata: {title: Book, version: \"1\", subject: Inline Subject}\n");

        // Act
        var result = Run(project, "--meta", "version=2", "--meta", "subject=Meta Subject");

        // Assert: the output has the version of the option, and the subject of the option is in the file
        Assert.Equal(0, result.ExitCode);
        var written = Path.Join(Path.GetDirectoryName(project)!, "Book 2.pdf");
        Assert.True(File.Exists(written));
        Assert.False(File.Exists(Path.Join(Path.GetDirectoryName(project)!, "Book 1.pdf")));
        using var document = PdfDocument.Open(File.ReadAllBytes(written));
        Assert.Equal("Meta Subject", document.Info.Subject);
    }

    /// <summary>
    ///     Test that --strict turns a link that has no target into an error, and that without it the link is a warning.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_StrictProjectWithBrokenLink_ExitsOneAndWritesNothing()
    {
        // Arrange: a link to an anchor that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# Intro\n\nSee [the gone section](#gone).\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var lax = folder.PathOf("lax.pdf");
        var strict = folder.PathOf("strict.pdf");

        // Act
        var laxResult = Run(project, "-o", lax);
        var strictResult = Run(project, "-o", strict, "--strict");

        // Assert: a warning with the file is written without --strict; with it the code is an error and nothing is written
        Assert.Equal(0, laxResult.ExitCode);
        Assert.Contains("Warning:", laxResult.Error, StringComparison.Ordinal);
        Assert.Contains("PM0028", laxResult.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(lax));
        Assert.Equal(1, strictResult.ExitCode);
        Assert.Contains("Error:", strictResult.Error, StringComparison.Ordinal);
        Assert.Contains("PM0028", strictResult.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(strict));
    }

    /// <summary>
    ///     Test that --pdfa gives a file its level, replaces the level of a project, and that none switches PDF/A off.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PdfAOption_SetsLevelAndOverridesProject()
    {
        // Arrange: a project that asks for PDF/A-3b, and a plain Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n" + "pdfa: a3b\n");

        // Act
        var inherited = Run(project, "-o", folder.PathOf("inherited.pdf"));
        var none = Run(project, "-o", folder.PathOf("none.pdf"), "--pdfa", "none");
        var plain = Run(markdown, "-o", folder.PathOf("plain.pdf"), "--pdfa", "a3u");

        // Assert: the project level applies without the option, none removes it, and a plain file gets the given level
        Assert.All(new[] { inherited, none, plain }, result => Assert.Equal(0, result.ExitCode));
        using var inheritedDocument = PdfFile.Open(folder.PathOf("inherited.pdf"));
        using var noneDocument = PdfFile.Open(folder.PathOf("none.pdf"));
        using var plainDocument = PdfFile.Open(folder.PathOf("plain.pdf"));
        Assert.Equal((3, "B"), (inheritedDocument.GetXmpInfo()?.PdfA?.Part ?? 0, inheritedDocument.GetXmpInfo()?.PdfA?.Conformance));
        Assert.Null(noneDocument.GetXmpInfo()?.PdfA);
        Assert.Equal((3, "U"), (plainDocument.GetXmpInfo()?.PdfA?.Part ?? 0, plainDocument.GetXmpInfo()?.PdfA?.Conformance));
    }

    /// <summary>
    ///     Test that --attach-sources embeds the Markdown sources of a project and of plain files.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_AttachSourcesOption_EmbedsMarkdownSources()
    {
        // Arrange: a project and a plain file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");

        // Act
        var without = Run(project, "-o", folder.PathOf("without.pdf"));
        var withProject = Run(project, "-o", folder.PathOf("project.pdf"), "--pdfa", "a3u", "--attach-sources");
        var withFiles = Run(markdown, "-o", folder.PathOf("files.pdf"), "--pdfa", "a3u", "--attach-sources");

        // Assert: nothing is embedded without the option, and the source is embedded with it
        Assert.All(new[] { without, withProject, withFiles }, result => Assert.Equal(0, result.ExitCode));
        using var withoutDocument = PdfFile.Open(folder.PathOf("without.pdf"));
        using var projectDocument = PdfFile.Open(folder.PathOf("project.pdf"));
        using var filesDocument = PdfFile.Open(folder.PathOf("files.pdf"));
        Assert.Empty(withoutDocument.EmbeddedFiles);
        Assert.EndsWith("a.md", Assert.Single(projectDocument.EmbeddedFiles).Name, StringComparison.Ordinal);
        Assert.EndsWith("a.md", Assert.Single(filesDocument.EmbeddedFiles).Name, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a contained file scope refuses a file of a project that is outside the allowed root.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectFileAccessWithin_InputOutsideRoot_IsRefused()
    {
        // Arrange: the project is inside the root, and names an input in the parent folder of the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("outside.md", "secret\n");
        var project = folder.WriteText("work/printmark.yaml", "printmark: 1\nfiles: [../outside.md]\n");
        var output = folder.PathOf("work/o.pdf");

        // Act
        var result = Run(project, "-o", output, "--allow-root", folder.PathOf("work"));

        // Assert: the input is reported, the exit code is 1, and nothing is written
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("outside.md", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that the root project file is a host input: a project outside the allowed roots is read, and compiles the
    ///     files it names inside the roots, to an output outside them.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectFileOutsideAllowedRoots_IsAHostInput()
    {
        // Arrange: the project is outside the root and names a Markdown file inside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("docs/a.md", "# One\n\nHello.\n");
        var project = folder.WriteText("build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\n");
        var output = folder.PathOf("out/o.pdf");

        // Act
        var result = Run(project, "-o", output, "--allow-root", folder.PathOf("docs"));

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that what a host project file names stays content: an input outside the roots is refused, and so is the
    ///     output that the project names itself (only <c>--output</c> is a host output).
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectFileOutsideAllowedRoots_NamedInputAndOutputStayContent()
    {
        // Arrange: a project outside the root that names an input outside the root, and one that names its own output
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("docs/a.md", "# One\n\nHello.\n");
        folder.WriteText("elsewhere/b.md", "# Two\n");
        var outsideInput = folder.WriteText("build/outside.yaml", "printmark: 1\nfiles: [../elsewhere/b.md]\n");
        var ownOutput = folder.WriteText("build/own.yaml", "printmark: 1\nfiles: [../docs/a.md]\noutput: own.pdf\n");
        var root = folder.PathOf("docs");

        // Act
        var input = Run(outsideInput, "-o", folder.PathOf("out/i.pdf"), "--allow-root", root);
        var own = Assert.Throws<PathAccessException>(() => Run(ownOutput, "--allow-root", root));

        // Assert: the input is refused and nothing is written; the output that the project names is refused by the scope
        Assert.Equal(1, input.ExitCode);
        Assert.Contains("b.md", input.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(folder.PathOf("out/i.pdf")));
        Assert.Equal(PathFault.OutsideRoots, own.Fault);
        Assert.Contains("own.pdf", own.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(folder.PathOf("build/own.pdf")));
    }

    /// <summary>
    ///     Test that a theme file with a font beside it, outside the allowed roots, is read for plain Markdown files, and
    ///     that the files of two --theme options are each read from their own folder.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ThemeOptionsOutsideAllowedRoots_EachThemeReadsItsOwnFolder()
    {
        // Arrange: two themes in different folders outside the root, each naming a font beside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("docs/a.md", "# One\n\nHello.\n");
        folder.WriteText("one/one.yaml", "printmark-theme: 1\nfonts:\n  One: {regular: one.otf}\nstyles:\n  body: {font: One}\n");
        folder.WriteText("two/two.yaml", "printmark-theme: 1\nfonts:\n  Two: {regular: two.otf}\nstyles:\n  h1: {font: Two}\n");
        var font = Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf");
        File.Copy(font, folder.PathOf("one/one.otf"));
        File.Copy(font, folder.PathOf("two/two.otf"));
        var output = folder.PathOf("out/o.pdf");

        // Act
        var result = Run(folder.PathOf("docs/a.md"), "-o", output, "--allow-root", folder.PathOf("docs"), "--theme", folder.PathOf("one/one.yaml"), "--theme", folder.PathOf("two/two.yaml"));

        // Assert: both fonts were found and embedded
        Assert.True(result.ExitCode == 0, result.Error);
        Assert.DoesNotContain("PM0018", result.Error, StringComparison.Ordinal);
        var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(output));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(text, @"/FontName\s*/[A-Z]{6}\+EmbeddedFont").Count);
    }

    /// <summary>
    ///     Test that a theme file that the project loads with <c>attachments</c> and the project file itself are embedded,
    ///     also when both are host inputs outside the allowed roots.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_AttachProjectFiles_HostProjectAndThemeOutsideRoots_AreEmbedded()
    {
        // Arrange: a project that attaches its files, with the project and the theme outside the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("docs/a.md", "# One\n\nHello.\n");
        var project = folder.WriteText("build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\nattachments: {project-files: true}\n");
        var theme = folder.WriteText("themes/t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n");
        var output = folder.PathOf("out/o.pdf");

        // Act
        var result = Run(project, "-o", output, "--allow-root", folder.PathOf("docs"), "--theme", theme, "--pdfa", "a3u");

        // Assert: both files were embedded
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        var names = document.EmbeddedFiles.Select(file => file.Name).ToArray();
        Assert.Contains(names, name => name!.EndsWith("printmark.yaml", StringComparison.Ordinal));
        Assert.Contains(names, name => name!.EndsWith("t.yaml", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that --strict applies to plain Markdown files without a project: the broken link is an error, nothing is
    ///     written, and without --strict the same files compile with a warning.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PlainFilesWithStrict_BrokenLinkIsErrorAndNothingWritten()
    {
        // Arrange: a plain file (no project, no theme) with a link to an anchor that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "# Intro\n\nSee [the gone section](#gone).\n");
        var lax = folder.PathOf("lax.pdf");
        var strict = folder.PathOf("strict.pdf");

        // Act
        var laxResult = Run(markdown, "-o", lax);
        var strictResult = Run(markdown, "-o", strict, "--strict");

        // Assert: a warning without --strict; with it an error with exit code 1 and no output file
        Assert.Equal(0, laxResult.ExitCode);
        Assert.Contains("PM0028", laxResult.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(lax));
        Assert.Equal(1, strictResult.ExitCode);
        Assert.Contains("Error:", strictResult.Error, StringComparison.Ordinal);
        Assert.Contains("PM0028", strictResult.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(strict));
    }

    /// <summary>
    ///     Test that --meta applies to plain Markdown files without a project and beats the front matter of the file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PlainFilesWithMeta_ValueIsInPdfAndBeatsFrontMatter()
    {
        // Arrange: a plain file whose front matter sets the subject
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "---\nsubject: Front Subject\n---\n\n# Intro\n\nText.\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(markdown, "-o", output, "--meta", "subject=Meta Subject");

        // Assert: the subject of the option is in the PDF information dictionary
        Assert.Equal(0, result.ExitCode);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal("Meta Subject", document.Info.Subject);
    }

    /// <summary>
    ///     Test that --meta paths with a list index reach the library in command-line order for a project given as the
    ///     argument and with --project: an item is appended, a list is created at index 0, and an index that cannot be
    ///     applied is reported as a warning (PM0037) and ignored, while the file is still written.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileCommand_Run_ProjectWithMetaIndexOverrides_AppendsAndWarnsForTheRest(bool withProjectOption)
    {
        // Arrange: a project with a list of two keywords and no author
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Doc, keywords: [one, two]}\n");
        var output = folder.PathOf("out.pdf");
        string[] meta = ["--meta", "keywords.2=three", "--meta", "keywords.5=x", "--meta", "author.0.name=Zed", "--meta", "title.0=x"];

        // Act
        var result = withProjectOption ? Run(["--project", project, "-o", output, .. meta]) : Run([project, "-o", output, .. meta]);

        // Assert: the item was appended and the author list created; the other two entries were reported and ignored
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(2, CountOf(result.Error, "Warning: "));
        Assert.Equal(2, CountOf(result.Error, "PM0037"));
        Assert.Contains("'keywords.5' was ignored: index 5 is past the end of the list 'keywords'", result.Error, StringComparison.Ordinal);
        Assert.Contains("'title.0' was ignored: 'title' holds a text, not a list, so it has no index 0", result.Error, StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal("one, two, three", document.Info.Keywords);
        Assert.Equal("Zed", document.Info.Author);
        Assert.Equal("Doc", document.Info.Title);
    }

    /// <summary>
    ///     Test that plain Markdown files, which have no project file, take the same --meta index paths: the value is set,
    ///     and an index that cannot be applied is a PM0037 warning without a file name and no crash, while the file is
    ///     still written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PlainFilesWithMetaIndexOverride_WarnsAndWritesFile()
    {
        // Arrange: a plain file whose front matter holds one keyword
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "---\nkeywords: [front]\n---\n\nText.\n");
        var output = folder.PathOf("out.pdf");

        // Act: replace item 0, append item 1, and name an index that is past the end
        var result = Run(markdown, "-o", output, "--meta", "keywords.0=a", "--meta", "keywords.1=b", "--meta", "keywords.7=x");

        // Assert: one warning that names the path and has no file; the other entries applied
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(1, CountOf(result.Error, "PM0037"));
        Assert.Contains("Warning: PM0037: The metadata override 'keywords.7' was ignored: index 7 is past the end of the list 'keywords' (it has 2 items", result.Error, StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal("a, b", document.Info.Keywords);
    }

    /// <summary>
    ///     Test that with --strict a --meta index that cannot be applied is an error for a project and for plain files:
    ///     exit code 1, the error is printed, and no file is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MetaIndexOverrideStrict_IsErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Doc, keywords: [one]}\n");
        var viaProject = folder.PathOf("project.pdf");
        var viaFiles = folder.PathOf("files.pdf");

        // Act
        var projectResult = Run(project, "-o", viaProject, "--strict", "--meta", "keywords.4=x");
        var filesResult = Run(folder.PathOf("a.md"), "-o", viaFiles, "--strict", "--meta", "keywords.4=x");

        // Assert
        Assert.Equal(1, projectResult.ExitCode);
        Assert.Contains("Error: ", projectResult.Error, StringComparison.Ordinal);
        Assert.Contains("PM0037", projectResult.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(viaProject));
        Assert.Equal(1, filesResult.ExitCode);
        Assert.Contains("Error: PM0037: The metadata override 'keywords.4' was ignored", filesResult.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(viaFiles));
    }

    /// <summary>
    ///     Test that the --meta values with a list index reach the library in the order of the command line: the index
    ///     one past the end is applied after the value that appended the item before it, and is reported (PM0037) and
    ///     ignored before it.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MetaIndexOverrides_AreAppliedInCommandLineOrder()
    {
        // Arrange: a project with two keywords
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Doc, keywords: [one, two]}\n");
        var inOrder = folder.PathOf("in-order.pdf");
        var reversed = folder.PathOf("reversed.pdf");

        // Act
        var inOrderResult = Run(project, "-o", inOrder, "--meta", "keywords.2=three", "--meta", "keywords.3=four");
        var reversedResult = Run(project, "-o", reversed, "--meta", "keywords.3=four", "--meta", "keywords.2=three");

        // Assert: in order, both are appended and nothing is reported; reversed, the first is reported and ignored
        Assert.Equal(0, inOrderResult.ExitCode);
        Assert.Equal(0, CountOf(inOrderResult.Error, "PM0037"));
        Assert.Equal(0, reversedResult.ExitCode);
        Assert.Equal(1, CountOf(reversedResult.Error, "PM0037"));
        Assert.Contains("'keywords.3' was ignored", reversedResult.Error, StringComparison.Ordinal);
        using var inOrderDocument = PdfDocument.Open(File.ReadAllBytes(inOrder));
        using var reversedDocument = PdfDocument.Open(File.ReadAllBytes(reversed));
        Assert.Equal("one, two, three, four", inOrderDocument.Info.Keywords);
        Assert.Equal("one, two, three", reversedDocument.Info.Keywords);
    }

    /// <summary>
    ///     Counts the non-overlapping occurrences of a text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="needle">The text to count.</param>
    /// <returns>The number of occurrences.</returns>
    private static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    ///     Test that plain Markdown files without any project option read their front matter as the metadata of the
    ///     document, the way a project does.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PlainFilesWithFrontMatter_MetadataIsInPdf()
    {
        // Arrange: a plain file whose front matter sets the title, the author, and the subject, and no option
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("a.md", "---\ntitle: Front Title\nauthor: Front Author\nsubject: Front Subject\n---\n\n# Heading\n\nText.\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(markdown, "-o", output);

        // Assert: the front matter is in the PDF information dictionary
        Assert.Equal(0, result.ExitCode);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal(("Front Title", "Front Author", "Front Subject"), (document.Info.Title, document.Info.Author, document.Info.Subject));
    }

    /// <summary>
    ///     Runs the compile command like <see cref="Run"/> and returns the exception of FileScope that it throws, for a
    ///     refusal that the program reports as an <c>Error:</c> line and exit code 1. The exception must be exactly of the
    ///     type that the caller names: no other exception and no other type satisfies the caller.
    /// </summary>
    /// <typeparam name="TException"><see cref="PathAccessException"/> for a refusal of the scope, <see cref="PathException"/> for an invalid path.</typeparam>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exception.</returns>
    private static TException RunRefused<TException>(params string[] args)
        where TException : Exception => Assert.Throws<TException>(() => Run(args));

    /// <summary>
    ///     Creates a project whose PDF file is named by the project (<c>output: result.pdf</c>), which is written through
    ///     the content scope, in the folder <c>p</c> with one Markdown file.
    /// </summary>
    /// <param name="folder">The scratch folder.</param>
    /// <returns>The path of the project file.</returns>
    private static string CreateProjectWithOutput(ScratchDirectory folder)
    {
        folder.WriteText("p/a.md", "# Intro\n\nHello world.\n");
        return folder.WriteText("p/printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: result.pdf\n");
    }

    /// <summary>
    ///     Test that a project's PDF file at a name that is a hard link is refused by a contained run (FileScope has no
    ///     write at a hard-linked name there), leaves the other name as it was, and is still replaced as a name by a run
    ///     that follows links.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputIsHardLinkedFile_WithinIsRefusedAndFollowReplacesTheName()
    {
        // Arrange: the project's output is a second name of another file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = CreateProjectWithOutput(folder);
        var other = folder.WriteText("p/other.pdf", "keep");
        var output = LinkGate.Create(folder, LinkKind.HardLink, "p/result.pdf", "p/other.pdf");

        // Act: a contained run, then a run that follows links
        var refused = RunRefused<PathAccessException>(project, "--file-access", "within", "--allow-root", folder.PathOf("p"));
        var refusedContent = File.ReadAllText(other);
        var followed = Run(project);

        // Assert: the contained run refuses with the hard-link fault and changes neither name; the other run replaces the name
        Assert.Equal(PathFault.HardLinkRefused, refused.Fault);
        Assert.Contains("result.pdf", refused.Message, StringComparison.Ordinal);
        Assert.Equal("keep", refusedContent);
        Assert.Equal(0, followed.ExitCode);
        Assert.Equal("keep", File.ReadAllText(other));
        Assert.StartsWith("%PDF", File.ReadAllText(output, System.Text.Encoding.Latin1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a project's PDF file at a name that is a symbolic link is refused by <c>--file-access block</c> and
    ///     leaves the file that the link names as it was.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputIsSymbolicLink_BlockIsRefusedWithLinkRefused()
    {
        // Arrange: the project's output is a link to another file in the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = CreateProjectWithOutput(folder);
        var target = folder.WriteText("p/other.pdf", "keep");
        LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "p/result.pdf", "p/other.pdf");

        // Act
        var refused = RunRefused<PathAccessException>(project, "--file-access", "block", "--allow-root", folder.PathOf("p"));

        // Assert
        Assert.Equal(PathFault.LinkRefused, refused.Fault);
        Assert.Contains("result.pdf", refused.Message, StringComparison.Ordinal);
        Assert.Equal("keep", File.ReadAllText(target));
    }

    /// <summary>
    ///     Test that <c>--file-access within</c> writes a project's PDF file through a symbolic link to a file under a
    ///     folder root: the link stays a link and the file that it names holds the PDF file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputIsSymbolicLinkInsideTheRoots_WithinWritesThroughAndKeepsTheLink()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = CreateProjectWithOutput(folder);
        var target = folder.WriteText("p/other.pdf", "old");
        var link = LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "p/result.pdf", "p/other.pdf");

        // Act
        var result = Run(project, "--file-access", "within", "--allow-root", folder.PathOf("p"));

        // Assert: the target holds the PDF file, and the name is still a link
        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("%PDF", File.ReadAllText(target, System.Text.Encoding.Latin1), StringComparison.Ordinal);
        Assert.NotNull(new FileInfo(link).LinkTarget);
    }

    /// <summary>
    ///     Test that <c>--file-access within</c> refuses a project's PDF file at a symbolic link whose target is outside
    ///     every root, and leaves that file as it was.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputIsSymbolicLinkOutsideTheRoots_WithinIsRefused()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = CreateProjectWithOutput(folder);
        var target = folder.WriteText("outside/secret.pdf", "secret");
        LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "p/result.pdf", "outside/secret.pdf");

        // Act
        var refused = RunRefused<PathAccessException>(project, "--file-access", "within", "--allow-root", folder.PathOf("p"));

        // Assert: the scope refuses the target outside the roots, and the message names the path
        Assert.Equal(PathFault.OutsideRoots, refused.Fault);
        Assert.Contains("result.pdf", refused.Message, StringComparison.Ordinal);
        Assert.Equal("secret", File.ReadAllText(target));
    }

    /// <summary>
    ///     Test that a project's PDF file at a symbolic link to a file that the run read is refused by the read set, also
    ///     where <c>--file-access within</c> would write through the link, and that the input keeps its content.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputIsSymbolicLinkToAnInput_WithinIsRefusedAndTheInputKeepsItsContent()
    {
        // Arrange: the output is a link to the Markdown input
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = CreateProjectWithOutput(folder);
        var input = folder.PathOf("p/a.md");
        LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "p/result.pdf", "p/a.md");

        // Act
        var result = Run(project, "--file-access", "within", "--allow-root", folder.PathOf("p"));

        // Assert: the file that the link names is a file that the run read, so nothing is written (the project loader
        // finds it by file identity when the project is loaded, and the read set would find it when the output is committed)
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("also an input file", result.Error, StringComparison.Ordinal);
        Assert.Equal("# Intro\n\nHello world.\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that a project's PDF file at the file of a file root is refused (a file root is read-only) and the file
    ///     keeps its content.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectOutputNamesTheFileOfAFileRoot_IsDeniedAndNothingIsChanged()
    {
        // Arrange: a folder root, and the file that the project names as its output as a file root inside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = CreateProjectWithOutput(folder);
        var output = folder.WriteText("p/result.pdf", "keep");

        // Act
        var refused = RunRefused<PathAccessException>(project, "--allow-root", folder.PathOf("p"), "--allow-root", output);

        // Assert
        Assert.Equal(PathFault.Denied, refused.Fault);
        Assert.Contains("result.pdf", refused.Message, StringComparison.Ordinal);
        Assert.Equal("keep", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that a project whose title makes a file name of more than 255 characters ends in the one message of
    ///     FileScope and writes nothing, with the links followed (the default) and with a contained run.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileCommand_Run_ProjectOutputNameOver255Characters_ReportsTooLongAndWritesNothing(bool contained)
    {
        // Arrange: the name of the PDF file comes from a title of 300 characters
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("p/a.md", "# Intro\n\nHello world.\n");
        var project = folder.WriteText("p/printmark.yaml", $"printmark: 1\nfiles: [a.md]\noutput: \"{{title}}.pdf\"\nmetadata: {{title: {new string('T', 300)}}}\n");
        string[] options = contained ? ["--file-access", "within", "--allow-root", folder.PathOf("p")] : [];

        // Act
        var refused = RunRefused<PathException>([project, .. options]);

        // Assert: the fault is TooLong, the message names the name, and no PDF file or temporary file is left
        Assert.Equal(PathFault.TooLong, refused.Fault);
        Assert.Contains(new string('T', 300), refused.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(folder.PathOf("p"), "*.pdf"));
        Assert.Empty(Directory.GetFiles(folder.PathOf("p"), ".fs-*"));
    }

    /// <summary>
    ///     Test that a log file that is the project file is refused when the context is created, and the project file is unchanged.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LogIsProjectFile_IsRefusedAndKeepsProject()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var content = "printmark: 1\nfiles: [a.md]\n";
        var project = folder.WriteText("printmark.yaml", content);

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => Run(project, "-o", folder.PathOf("out.pdf"), "--log", project));

        // Assert: the reason is named and the project file keeps its content
        Assert.Contains("input file named on the command line", exception.Message, StringComparison.Ordinal);
        Assert.Equal(content, File.ReadAllText(project));
    }

    /// <summary>
    ///     Test that a log file that is an input file that the project lists is refused when the run ends (the load has
    ///     read it), so the input file keeps its content and the run fails.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LogIsInputOfProject_IsRefusedAndKeepsInput()
    {
        // Arrange: the project lists a.md, and the log argument is a.md
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text of the input.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(project, "-o", output, "--log", input);

        // Assert: exit code 1 with the reason, the input is unchanged, and no temporary file is left
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("The log file '", result.Error, StringComparison.Ordinal);
        Assert.Contains("a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal("Text of the input.\n", File.ReadAllText(input));
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that a log file that is the output file that the project names loses to the PDF file, which is written first:
    ///     the log is refused (it would replace a file the run wrote) and the run fails.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LogIsOutputOfProject_IsRefusedAndKeepsOutput()
    {
        // Arrange: the project names its output, which already exists
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: kept.pdf\n");
        var output = folder.WriteText("kept.pdf", "existing output");

        // Act
        var result = Run(project, "--log", output);

        // Assert: the PDF file replaced the previous output, and the log was refused and did not replace the PDF file
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("log file", result.Error, StringComparison.Ordinal);
        Assert.StartsWith("%PDF", File.ReadAllText(output), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an output file that is the project file is refused and the project file keeps its content.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsProjectFile_IsRefusedAndKeepsProject()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var content = "printmark: 1\nfiles: [a.md]\n";
        var project = folder.WriteText("printmark.yaml", content);

        // Act
        var result = Run(project, "-o", project);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(content, File.ReadAllText(project));
    }

    /// <summary>
    ///     Test that a log of a project run is opened after the project is loaded and holds everything the run wrote,
    ///     including the entries that were written before it was opened.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithLog_LogHoldsEntriesFromTheStart()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var log = folder.PathOf("run.log");
        var output = folder.PathOf("out.pdf");

        // Act: the banner is written before the project is loaded
        var originalOut = Console.Out;
        try
        {
            Console.SetOut(TextWriter.Null);
            Assert.Equal(0, Program.Execute([project, "-o", output, "--log", log], Program.Run));
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        // Assert: the banner and the result line are both in the log, in order
        var text = File.ReadAllText(log);
        Assert.StartsWith("PrintMark version", text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("Wrote", StringComparison.Ordinal) > text.IndexOf("Copyright", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that a project run that fails before the project is loaded (a missing project file) reports the error on
    ///     the console and, because the log path holds no file that the project could import, still writes the log, which
    ///     holds the error.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithLog_MissingProjectFile_ErrorIsOnConsoleAndInTheNewLog()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var log = folder.PathOf("run.log");

        // Act
        var originalError = Console.Error;
        var error = new StringWriter();
        try
        {
            Console.SetError(error);
            Assert.Equal(1, Program.Execute([folder.PathOf("missing.yaml"), "-o", folder.PathOf("o.pdf"), "--log", log], Program.Run));
        }
        finally
        {
            Console.SetError(originalError);
        }

        // Assert
        Assert.Contains("was not found", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("was not found", File.ReadAllText(log), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a usage error found before the project is loaded (<c>--output</c> with <c>--output-dir</c>) never
    ///     opens a log that names a project that the defaults file imports: the imported project stays as it was.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_UsageErrorBeforeLoad_LogIsAnImportedProject_ImportedProjectIsNotTruncated()
    {
        // Arrange: a defaults file in one folder that imports a shared project from another
        using var folder = ScratchDirectory.Create("printmark_test_");
        var shared = folder.WriteText("theme/shared.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nmetadata: {title: Shared}\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        folder.WriteText("docs/a/intro.md", "# Intro\n");
        var definition = folder.WriteText("docs/a/definition.yaml", "input-files: [intro.md]\nx-printmark: {project: ../../theme/shared.yaml, base: defaults-file}\n");
        var before = File.ReadAllText(shared);

        // Act
        var originalError = Console.Error;
        try
        {
            Console.SetError(TextWriter.Null);
            var exit = Program.Execute([definition, "--log", shared, "--output", folder.PathOf("x.pdf"), "--output-dir", folder.PathOf("out")], Program.Run);
            Assert.Equal(1, exit);
        }
        finally
        {
            Console.SetError(originalError);
        }

        // Assert
        Assert.Equal(before, File.ReadAllText(shared));
    }
}
