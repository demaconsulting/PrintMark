using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the protection of the files that configure a document in the CompileCommand class: the theme files of
///     the command line, the files that they extend, the theme files of a project, and the project file are host inputs that
///     were read, so an output file or a log file that is one of them is refused before anything is written, and the file
///     keeps its content.
/// </summary>
/// <remarks>
///     The tests run the command on a context built from real arguments and files in a scratch folder. A theme file
///     here is a small valid theme, so the run reaches the check of the output.
/// </remarks>
[Collection("Sequential")]
public class CompileCommandThemeProtectionTests
{
    /// <summary>
    ///     A valid theme that extends the built-in theme.
    /// </summary>
    private const string Theme = "printmark-theme: 1\nextends: default\npage-templates:\n  default:\n    size: a4\n";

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
    ///     Test that an output file that is the theme file of the command line is refused, with the file untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsThemeFile_IsRefusedAndKeepsTheme()
    {
        // Arrange: a Markdown file and a theme file, which is also named as the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("brand.yaml", Theme);

        // Act
        var result = Run(input, "--theme", theme, "-o", theme);

        // Assert: exit code 1 with the reason, and the theme still holds its text
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"The output file '{theme}' is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that an output file that is a theme file of a project run (the theme is an option, the project names the
    ///     inputs) is refused, with the file untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithThemeOption_OutputIsThemeFile_IsRefusedAndKeepsTheme()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var theme = folder.WriteText("brand.yaml", Theme);

        // Act
        var result = Run(project, "--theme", theme, "-o", theme);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that an output file that is a file that a theme extends is refused, however far down the chain it is, with
    ///     both files untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsThemeInTheExtendsChain_IsRefusedAndKeepsTheThemes()
    {
        // Arrange: a theme that extends a theme that extends another
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var top = folder.WriteText("themes/top.yaml", "printmark-theme: 1\nextends: middle.yaml\n");
        var middle = folder.WriteText("themes/middle.yaml", "printmark-theme: 1\nextends: base.yaml\n");
        var bottom = folder.WriteText("themes/base.yaml", Theme);

        // Act: the output is the file at the bottom of the chain, and then the one in the middle
        var atTheBottom = Run(input, "--theme", top, "-o", bottom);
        var inTheMiddle = Run(input, "--theme", top, "-o", middle);

        // Assert
        Assert.Equal(1, atTheBottom.ExitCode);
        Assert.Contains("was not written because it is a file that the run read", atTheBottom.Error, StringComparison.Ordinal);
        Assert.Equal(1, inTheMiddle.ExitCode);
        Assert.Contains("was not written because it is a file that the run read", inTheMiddle.Error, StringComparison.Ordinal);
        Assert.Equal("printmark-theme: 1\nextends: middle.yaml\n", File.ReadAllText(top));
        Assert.Equal("printmark-theme: 1\nextends: base.yaml\n", File.ReadAllText(middle));
        Assert.Equal(Theme, File.ReadAllText(bottom));
    }

    /// <summary>
    ///     Test that an output file that reaches a theme file by another spelling of its path (a <c>..</c> that goes through
    ///     another folder) is refused, with the file untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsThemeFileByAnotherSpelling_IsRefusedAndKeepsTheme()
    {
        // Arrange: the output goes down a folder and up again
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("brand.yaml", Theme);
        Directory.CreateDirectory(folder.PathOf("x"));
        var alias = Path.Join(folder.Path, "x", "..", "brand.yaml");

        // Act
        var result = Run(input, "--theme", theme, "-o", alias);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that an output file that is a hard link of a theme file is refused, with the theme untouched (a hard link
    ///     needs no privilege, so this runs everywhere).
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsHardLinkToThemeFile_IsRefusedAndKeepsTheme()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("brand.yaml", Theme);
        var link = LinkGate.Create(folder, LinkKind.HardLink, "link.pdf", "brand.yaml");

        // Act
        var result = Run(input, "--theme", theme, "-o", link);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that an output file in a linked folder that holds a theme file is refused, with the theme untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsThemeFileThroughALinkedFolder_IsRefusedAndKeepsTheme()
    {
        // Arrange: a theme in a real folder, and the output named through a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("real/brand.yaml", Theme);
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");

        // Act
        var result = Run(input, "--theme", theme, "-o", Path.Join(linkFolder, "brand.yaml"));

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that an output file that is a theme file that the project itself names is refused, with the theme untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsThemeFileOfTheProject_IsRefusedAndKeepsTheme()
    {
        // Arrange: the project names its theme
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("brand.yaml", Theme);
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [brand.yaml]\n");

        // Act
        var result = Run(project, "-o", theme);

        // Assert: the theme is named by the project, so it is a read file that the commit refuses
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("was not written because it is a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that an output file that is the project file is refused when a theme is given too, with the project untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ProjectWithThemeOption_OutputIsProjectFile_IsRefusedAndKeepsProject()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        const string content = "printmark: 1\nfiles: [a.md]\n";
        var project = folder.WriteText("printmark.yaml", content);
        var theme = folder.WriteText("brand.yaml", Theme);

        // Act
        var result = Run(project, "--theme", theme, "-o", project);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file named on the command line", result.Error, StringComparison.Ordinal);
        Assert.Equal(content, File.ReadAllText(project));
    }

    /// <summary>
    ///     Test that a log file that is a theme file of the command line is refused when the context is created, with the
    ///     theme untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LogIsThemeFile_IsRefusedAndKeepsTheme()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("brand.yaml", Theme);

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => Run(input, "--theme", theme, "-o", folder.PathOf("out.pdf"), "--log", theme));

        // Assert
        Assert.Contains("input file named on the command line", exception.Message, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(theme));
    }

    /// <summary>
    ///     Test that a log file that is a file that a theme extends is refused when the run ends (the themes have read it), with
    ///     the file untouched and no temporary file left; the PDF file is not the log's concern and is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_LogIsThemeInTheExtendsChain_IsRefusedAndKeepsTheme()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var top = folder.WriteText("themes/top.yaml", "printmark-theme: 1\nextends: base.yaml\n");
        var bottom = folder.WriteText("themes/base.yaml", Theme);
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(input, "--theme", top, "-o", output, "--log", bottom);

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("The log file '", result.Error, StringComparison.Ordinal);
        Assert.Contains("a file that the run read", result.Error, StringComparison.Ordinal);
        Assert.Equal(Theme, File.ReadAllText(bottom));
        Assert.DoesNotContain(Directory.GetFiles(Path.GetDirectoryName(bottom)!), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that an output file that is no configuration file is still written next to a theme and its chain.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ThemeChain_OtherOutput_IsWritten()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var top = folder.WriteText("themes/top.yaml", "printmark-theme: 1\nextends: base.yaml\n");
        folder.WriteText("themes/base.yaml", Theme);
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run(input, "--theme", top, "-o", output);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(output));
    }
}
