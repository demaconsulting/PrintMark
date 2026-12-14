using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the project mode of the Context and CompileCommand classes: <c>--project</c>, positional YAML
///     files, <c>--meta</c>, <c>--strict</c>, and <c>--theme</c>.
/// </summary>
[Collection("Sequential")]
public class ProjectCommandTests
{
    private sealed record RunResult(int ExitCode, string Output, string Error);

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
            return new RunResult(context.ExitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the project options have empty defaults.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ProjectOptionsAreEmpty()
    {
        // Act
        using var context = Context.Create([]);

        // Assert
        Assert.Empty(context.ProjectFiles);
        Assert.Empty(context.Meta);
        Assert.False(context.Strict);
        Assert.Empty(context.ThemeFiles);
    }

    /// <summary>
    ///     Test that --project, positional YAML files, --meta, --strict, and --theme are read; Markdown stays an input.
    /// </summary>
    [Fact]
    public void Context_Create_ProjectOptions_AreRead()
    {
        // Act
        using var context = Context.Create(
            ["--project", "a.yaml", "b.YML", "c.md", "--meta", "version=1.2=3", "--meta", "author.0.name=Z", "--strict", "--theme", "t1.yaml", "--theme", "t2.yaml"]);

        // Assert: the value of --meta keeps everything after the first equals sign
        Assert.Equal(["a.yaml", "b.YML"], context.ProjectFiles);
        Assert.Equal(["c.md"], context.InputFiles);
        Assert.Equal([("version", "1.2=3"), ("author.0.name", "Z")], context.Meta.Select(pair => (pair.Key, pair.Value)));
        Assert.True(context.Strict);
        Assert.Equal(["t1.yaml", "t2.yaml"], context.ThemeFiles);
    }

    /// <summary>
    ///     Test that a bad --meta value and missing option values are rejected.
    /// </summary>
    [Theory]
    [InlineData("--meta", "novalue", "requires key=value")]
    [InlineData("--meta", "=x", "requires key=value")]
    [InlineData("--meta", "--strict", "--meta requires")]
    [InlineData("--project", "--strict", "--project requires")]
    [InlineData("--theme", "--strict", "--theme requires")]
    public void Context_Create_BadProjectOption_Throws(string option, string value, string message)
    {
        // Act / Assert
        var ex = Assert.Throws<ArgumentException>(() => Context.Create([option, value]));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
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
    ///     Test that --strict turns the warnings of a project into errors and writes nothing.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_StrictProjectWithWarning_ExitsOneAndWritesNothing()
    {
        // Arrange: an unknown key (a warning)
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\noutptu: x\n");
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
        Assert.Contains("Did you mean 'output'?", strict.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test the argument errors of project mode.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_BadProjectArguments_ReportEachErrorAndExitOne()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var a = folder.WriteText("a.yaml", "printmark: 1\nfiles: [x.md]\n");
        var b = folder.WriteText("b.yaml", "printmark: 1\nfiles: [x.md]\n");
        var md = folder.WriteText("x.md", "x\n");

        // Act
        var two = Run(a, b, "-o", folder.PathOf("o.pdf"));
        var mixed = Run(a, md, "-o", folder.PathOf("o.pdf"));
        var missing = Run(folder.PathOf("none.yaml"), "-o", folder.PathOf("o.pdf"));
        var noOutput = Run(a);
        var overInput = Run(a, "-o", md);

        // Assert
        Assert.Contains("Only one project file", two.Error, StringComparison.Ordinal);
        Assert.Contains("cannot be listed next to a project file", mixed.Error, StringComparison.Ordinal);
        Assert.Contains("was not found", missing.Error, StringComparison.Ordinal);
        Assert.Contains("No output file", noOutput.Error, StringComparison.Ordinal);
        Assert.Contains("is also an input file", overInput.Error, StringComparison.Ordinal);
        Assert.All(new[] { two, mixed, missing, noOutput, overInput }, r => Assert.Equal(1, r.ExitCode));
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
    ///     Test that a Pandoc defaults file given as a positional argument is imported, and its warnings are printed.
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

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("PM0014", result.Error, StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(output));
        Assert.Equal("From Title Txt", document.Info.Title);
        Assert.Equal("Jane", document.Info.Author);
    }

    /// <summary>
    ///     Test that --theme is carried and reported as not applied yet (a warning, not an error).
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
}
