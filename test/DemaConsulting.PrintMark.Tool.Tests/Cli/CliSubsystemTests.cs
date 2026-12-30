// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Subsystem tests for the CLI subsystem covering Context and Program integration.
/// </summary>
[Collection("Sequential")]
public class CliSubsystemTests
{
    /// <summary>
    ///     Test that Context and Program work together to handle version flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits()
    {
        // Arrange: command line arguments with version flag; capture console output
        var args = new[] { "--version" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: version flag is parsed, version text is displayed, and exit code is success
            Assert.True(context.Version, "Context should parse version flag");
            Assert.Equal(0, context.ExitCode);
            Assert.Contains(Program.Version, capturedOut.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the -v short version flag.
    /// </summary>
    [Fact]
    public void CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits_WithShortVFlag()
    {
        // Arrange: command line arguments with -v short version flag; capture console output
        var args = new[] { "-v" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: version flag is parsed, version text is displayed, and exit code is success
            Assert.True(context.Version, "Context should parse -v flag as version");
            Assert.Equal(0, context.ExitCode);
            Assert.Contains(Program.Version, capturedOut.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle help flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits()
    {
        // Arrange: command line arguments with help flag; capture console output
        var args = new[] { "--help" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: help flag is parsed, usage text is displayed, and exit code is success
            Assert.True(context.Help, "Context should parse help flag");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Compile options:", output);
            Assert.Contains("General options:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the -? short help flag.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortQuestionFlag()
    {
        // Arrange: command line arguments with -? short help flag; capture console output
        var args = new[] { "-?" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: help flag is parsed, usage text is displayed, and exit code is success
            Assert.True(context.Help, "Context should parse -? flag as help");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Compile options:", output);
            Assert.Contains("General options:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the -h short help flag.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortHFlag()
    {
        // Arrange: command line arguments with -h short help flag; capture console output
        var args = new[] { "-h" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: help flag is parsed, usage text is displayed, and exit code is success
            Assert.True(context.Help, "Context should parse -h flag as help");
            Assert.Equal(0, context.ExitCode);
            var output = capturedOut.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Compile options:", output);
            Assert.Contains("General options:", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle validation flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_ValidateFlow_ContextAndProgram_RunsValidationAndExits()
    {
        // Arrange: command line arguments with validate flag; capture console output
        var args = new[] { "--validate" };
        var originalOut = Console.Out;
        using var capturedOut = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: validate flag is parsed, summary is output, and exit code is success
            Assert.True(context.Validate, "Context should parse validate flag");
            Assert.Equal(0, context.ExitCode);
            Assert.Contains("Total Tests:", capturedOut.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle silent flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_SilentFlow_ContextAndProgram_SuppressesOutput()
    {
        // Arrange: command line arguments with version and silent flags; capture console streams
        var args = new[] { "--version", "--silent" };
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var capturedOut = new StringWriter();
        using var capturedError = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);
            Console.SetError(capturedError);

            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: silent flag is parsed, exit code is success, and no console output is produced
            Assert.True(context.Silent, "Context should parse silent flag");
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(string.Empty, capturedOut.ToString());
            Assert.Equal(string.Empty, capturedError.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle results flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_ResultsFlow_ContextAndProgram_WritesResultsFile()
    {
        // Arrange: temporary results file path and validation command with results output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var resultsFile = scratch.PathOf("file.trx");
        var args = new[] { "--validate", "--silent", "--results", resultsFile };

        // Act: create context and run program logic
        using var context = Context.Create(args);
        Program.Run(context);

        // Assert: results flag is parsed, validation runs, and results file is written
        Assert.Equal(resultsFile, context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
        Assert.True(File.Exists(resultsFile), "Results file should be written to specified path");
    }

    /// <summary>
    ///     Test that Context and Program work together to handle log flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile()
    {
        // Arrange: temporary log file path and version command with log output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var logFile = scratch.PathOf("file.log");
        var args = new[] { "--version", "--log", logFile };

        // Act: create context and run program logic
        using (var context = Context.Create(args))
        {
            Program.Run(context);

            // Assert: version flag is parsed and exit code is success
            Assert.True(context.Version, "Context should parse version flag");
            Assert.Equal(0, context.ExitCode);
        }

        // Assert: log file is written with version output
        Assert.True(File.Exists(logFile), "Log file should be created at specified path");
        var logContent = File.ReadAllText(logFile);
        Assert.False(string.IsNullOrWhiteSpace(logContent), "Log file should contain version output");
    }

    /// <summary>
    ///     Test that Program rejects unknown arguments, writes an error to stderr, and exits non-zero.
    /// </summary>
    [Fact]
    public void CliSubsystem_InvalidArgs_ContextAndProgram_RejectsUnknownArgumentsAndExitsNonZero()
    {
        // Arrange: unknown command-line argument
        var args = new[] { "--unknown-flag" };

        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke the actual CLI entry point with an unknown flag
            var result = Program.Main(args);

            // Assert: invalid arguments produce a non-zero exit code and an error on stderr
            Assert.Equal(1, result);
            var errorOutput = errWriter.ToString();
            Assert.False(string.IsNullOrWhiteSpace(errorOutput), "Program should write an error to stderr for unknown arguments");
            Assert.Contains("--unknown-flag", errorOutput);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context writes error messages to stderr.
    /// </summary>
    [Fact]
    public void CliSubsystem_ErrorOutput_ContextAndProgram_WritesErrorToStderr()
    {
        // Arrange: redirect stderr to capture error output
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: write an error message through the context
            context.WriteError("Test error message");

            // Assert: error is written to stderr and exit code reflects failure
            var errorOutput = errWriter.ToString();
            Assert.Contains("Test error message", errorOutput);
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle the --result legacy alias for results.
    /// </summary>
    [Fact]
    public void CliSubsystem_ResultAliasFlow_ContextAndProgram_WritesResultsFile()
    {
        // Arrange: temporary results file path and validation command with legacy --result alias
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var resultsFile = scratch.PathOf("file.trx");
        var args = new[] { "--validate", "--silent", "--result", resultsFile };

        // Act: create context and run program logic
        using var context = Context.Create(args);
        Program.Run(context);

        // Assert: legacy --result alias is parsed, validation runs, and results file is written
        Assert.Equal(resultsFile, context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
        Assert.True(File.Exists(resultsFile), "Results file should be written to specified path");
    }

    /// <summary>
    ///     Test that Context and Program work together to handle depth flag with self-validation.
    /// </summary>
    [Fact]
    public void CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth()
    {
        // Arrange: command line with --validate, --depth 2, and a log file to capture output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var logFile = scratch.PathOf("file.log");
        var args = new[] { "--validate", "--silent", "--depth", "2", "--log", logFile };

        // Act: create context and run program logic
        using (var context = Context.Create(args))
        {
            Program.Run(context);

            // Assert: depth is parsed correctly
            Assert.Equal(2, context.HeadingDepth);
            Assert.Equal(0, context.ExitCode);
        }

        // Assert: log contains level-2 heading
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("## DEMA Consulting", logContent);
    }

    /// <summary>
    ///     Test that the help command prints a requested topic from the built-in help cards.
    /// </summary>
    [Fact]
    public void CliSubsystem_HelpCommand_TopicRequested_PrintsTopic()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: ask for the command-line topic
        var answered = command.TryRun(["help", "command-line"], out var exitCode);

        // Assert: the topic card is printed and the exit code is success
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        Assert.Contains("# Command-line options", output.ToString());
    }

    /// <summary>
    ///     Test that Context and CompileCommand work together: the options of the command line reach the PDF file.
    /// </summary>
    [Fact]
    public void CliSubsystem_CompileFlow_ContextAndCompileCommand_WritesPdf()
    {
        // Arrange: a Markdown file and a command line with several options; no console output wanted
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.PathOf("guide.pdf");
        var args = new[] { "--silent", input, "-o", output, "--title", "Manual", "--page-size", "a4", "--number-headings" };

        // Act: create context and run the compile command
        using var context = Context.Create(args);
        CompileCommand.Run(context);

        // Assert: success, and the options are visible in the file a reader opens
        Assert.Equal(0, context.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("Manual", document.Info.Title);
        Assert.Equal(595.28, document.Pages[0].MediaBox.Width, 0.01);
        Assert.Contains("1 Guide", PdfFile.AllText(document));
    }

    /// <summary>
    ///     Test that Program reports compile warnings on standard error without failing and compile errors with exit code 1.
    /// </summary>
    [Fact]
    public void CliSubsystem_CompileDiagnostics_WarningsAndErrors_UseStderrAndExitCodes()
    {
        // Arrange: a document that causes a warning, a missing file, and the console channels
        using var folder = ScratchDirectory.Create("printmark_test_");
        var table = folder.WriteText("table.md", "<div>block</div>\n");
        var output = folder.PathOf("table.pdf");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var capturedOut = new StringWriter();
        using var capturedError = new StringWriter();

        try
        {
            Console.SetOut(capturedOut);
            Console.SetError(capturedError);

            // Act: run the program once on the warning document and once on a missing file
            using var warnContext = Context.Create([table, "-o", output]);
            Program.Run(warnContext);
            var warnError = capturedError.ToString();
            using var errorContext = Context.Create([folder.PathOf("missing.md"), "-o", folder.PathOf("other.pdf")]);
            Program.Run(errorContext);

            // Assert: the warning is on standard error and leaves the exit code at 0; the error exits with 1
            Assert.Equal(0, warnContext.ExitCode);
            Assert.Contains("Warning: ", warnError);
            Assert.Contains("PM0003", warnError);
            Assert.DoesNotContain("Warning: ", capturedOut.ToString());
            Assert.Equal(1, errorContext.ExitCode);
            Assert.Contains("Error: Input file", capturedError.ToString());
            Assert.False(File.Exists(folder.PathOf("other.pdf")));
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Context and CompileCommand work together: every document, page size, and layout option of the
    ///     command line reaches the PDF file.
    /// </summary>
    [Fact]
    public void CliSubsystem_CompileFlow_AllOptions_ReachPdf()
    {
        // Arrange: a Markdown file with headings and a long paragraph, and a command line with every compile option
        using var folder = ScratchDirectory.Create("printmark_test_");
        var words = string.Join(' ', Enumerable.Range(0, 150).Select(i => $"word{i}"));
        var input = folder.WriteText("guide.md", $"# Intro\n\n## Scope\n\n{words}\n");
        var plain = folder.PathOf("plain.pdf");
        var output = folder.PathOf("all.pdf");

        // Act: compile the file plainly and with every option through context creation and the compile command
        using var plainContext = Context.Create(["--silent", input, "-o", plain]);
        CompileCommand.Run(plainContext);
        using var context = Context.Create(
        [
            "--silent", input, "-o", output,
            "--title", "Manual", "--author", "Jane Doe", "--subject", "A subject", "--keywords", "one, two",
            "--language", "fr-FR", "--page-size", "a4", "--justify", "--number-headings"
        ]);
        CompileCommand.Run(context);

        // Assert: success, and every option is visible in the file a reader opens
        Assert.Equal(0, plainContext.ExitCode);
        Assert.Equal(0, context.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("Manual", document.Info.Title);
        Assert.Equal("Jane Doe", document.Info.Author);
        Assert.Equal("A subject", document.Info.Subject);
        Assert.Equal("one, two", document.Info.Keywords);
        Assert.Equal("fr-FR", document.Language);
        Assert.Equal(595.28, document.Pages[0].MediaBox.Width, 0.01);
        Assert.Contains("1.1 Scope", PdfFile.AllText(document));
        Assert.NotEqual(File.ReadAllBytes(plain), File.ReadAllBytes(output));
    }

    /// <summary>
    ///     Test that Context and CompileCommand compile a project file, and that the project options of the command line
    ///     (output, title, author, subject, keywords, language, and --meta) reach the PDF file and win over the project.
    /// </summary>
    [Fact]
    public void CliSubsystem_ProjectFlow_ContextAndCompileCommand_CompilesProjectWithOverrides()
    {
        // Arrange: a project in a subfolder with its own metadata and output, and a second run with overrides
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("book/intro.md", "# Intro\n\nHello world.\n");
        var project = folder.WriteText(
            "book/printmark.yaml",
            "printmark: 1\nfiles: [intro.md]\noutput: \"{title}.pdf\"\nmetadata: {title: Inline, author: Inline Author, version: \"1\"}\n");
        var overridden = folder.PathOf("overridden.pdf");

        // Act: compile the project as it is, and then with overrides, through context creation and the compile command
        using var plainContext = Context.Create(["--silent", project]);
        CompileCommand.Run(plainContext);
        using var context = Context.Create(
        [
            "--silent", "--project", project, "-o", overridden,
            "--title", "Manual", "--author", "Jane Doe", "--subject", "A subject", "--keywords", "one, two",
            "--language", "fr-FR", "--meta", "version=2"
        ]);
        CompileCommand.Run(context);

        // Assert: the project names its own output; the command line wins in the other file
        Assert.Equal(0, plainContext.ExitCode);
        Assert.Equal(0, context.ExitCode);
        using var plain = PdfFile.Open(folder.PathOf("book/Inline.pdf"));
        Assert.Equal("Inline Author", plain.Info.Author);
        using var document = PdfFile.Open(overridden);
        Assert.Equal("Manual", document.Info.Title);
        Assert.Equal("Jane Doe", document.Info.Author);
        Assert.Equal("A subject", document.Info.Subject);
        Assert.Equal("one, two", document.Info.Keywords);
        Assert.Equal("fr-FR", document.Language);
        Assert.Contains("Hello world.", PdfFile.AllText(document));
    }

    /// <summary>
    ///     Test that a theme file of the command line is applied to the compilation, and that the page size of the command
    ///     line beats it only when it is given.
    /// </summary>
    [Fact]
    public void CliSubsystem_ThemeFlow_ContextAndCompileCommand_AppliesThemeUnlessPageSizeGiven()
    {
        // Arrange: a Markdown file and a theme that sets A5 pages
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "Text.\n");
        var theme = folder.WriteText("t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a5\n");
        var themed = folder.PathOf("themed.pdf");
        var sized = folder.PathOf("sized.pdf");

        // Act
        using var themedContext = Context.Create(["--silent", input, "-o", themed, "--theme", theme]);
        CompileCommand.Run(themedContext);
        using var sizedContext = Context.Create(["--silent", input, "-o", sized, "--theme", theme, "--page-size", "letter"]);
        CompileCommand.Run(sizedContext);

        // Assert: A5 is 419.53 points wide; the page size option beats the theme
        Assert.Equal(0, themedContext.ExitCode);
        Assert.Equal(0, sizedContext.ExitCode);
        using var themedDocument = PdfFile.Open(themed);
        using var sizedDocument = PdfFile.Open(sized);
        Assert.Equal(419.53, themedDocument.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(612, sizedDocument.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Test that --strict makes a warning of a project an error through Program.Main, and that the PDF file is not written.
    /// </summary>
    [Fact]
    public void CliSubsystem_StrictFlow_ContextAndCompileCommand_WarningBecomesError()
    {
        // Arrange: a project with an unknown key, which is a warning
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nbogus: x\n");
        var lax = folder.PathOf("lax.pdf");
        var strict = folder.PathOf("strict.pdf");

        // Act
        var laxError = RunMainCapturingError([project, "-o", lax], out var laxExit);
        var strictError = RunMainCapturingError([project, "-o", strict, "--strict"], out var strictExit);

        // Assert: a warning with exit code 0 without the flag; an error with exit code 1 and no file with it
        Assert.Equal(0, laxExit);
        Assert.Contains("Warning: ", laxError);
        Assert.True(File.Exists(lax));
        Assert.Equal(1, strictExit);
        Assert.Contains("Error: ", strictError);
        Assert.False(File.Exists(strict));
    }

    /// <summary>
    ///     Test that --pdfa and --attach-sources reach the PDF file: its level is identified and the sources are embedded.
    /// </summary>
    [Fact]
    public void CliSubsystem_PdfAFlow_ContextAndCompileCommand_IdentifiesFileAndEmbedsSources()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Intro\n\nText.\n");
        var plain = folder.PathOf("plain.pdf");
        var archived = folder.PathOf("archived.pdf");

        // Act: compile it plainly and with the two options
        using var plainContext = Context.Create(["--silent", input, "-o", plain]);
        CompileCommand.Run(plainContext);
        using var context = Context.Create(["--silent", input, "-o", archived, "--pdfa", "a3u", "--attach-sources"]);
        CompileCommand.Run(context);

        // Assert: only the second file is PDF/A-3u and carries the source
        Assert.Equal(0, plainContext.ExitCode);
        Assert.Equal(0, context.ExitCode);
        using var plainDocument = PdfFile.Open(plain);
        using var archivedDocument = PdfFile.Open(archived);
        Assert.Null(plainDocument.GetXmpInfo()?.PdfA);
        Assert.Empty(plainDocument.EmbeddedFiles);
        Assert.Equal((3, "U"), (archivedDocument.GetXmpInfo()?.PdfA?.Part ?? 0, archivedDocument.GetXmpInfo()?.PdfA?.Conformance));
        Assert.EndsWith("guide.md", Assert.Single(archivedDocument.EmbeddedFiles).Name, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--system-fonts</c> flows from the context through the compile command to the compiler for Markdown
    ///     files and for a project: without it a CJK character is the warning that suggests the option, and with it the
    ///     warning is never worded as a suggestion (the character is drawn with an installed font, or stays missing on a
    ///     machine that has none), with the same result for both ways of compiling.
    /// </summary>
    [Fact]
    public void CliSubsystem_SystemFontsFlow_ContextAndCompileCommand_ReachesTheCompiler()
    {
        // Arrange: a CJK character in a Markdown file and in a project
        using var folder = ScratchDirectory.Create("printmark_test_");
        var markdown = folder.WriteText("cjk.md", "Text \u4E2D end.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [cjk.md]\n");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        string Run(params string[] args)
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);
            try
            {
                using var context = Context.Create(args);
                CompileCommand.Run(context);
                Assert.Equal(0, context.ExitCode);
                return output + error.ToString();
            }
            finally
            {
                Console.SetOut(originalOut);
                Console.SetError(originalError);
            }
        }

        // Act
        var offFiles = Run(markdown, "-o", folder.PathOf("off-files.pdf"));
        var onFiles = Run(markdown, "-o", folder.PathOf("on-files.pdf"), "--system-fonts");
        var offProject = Run(project, "-o", folder.PathOf("off-project.pdf"));
        var onProject = Run(project, "-o", folder.PathOf("on-project.pdf"), "--system-fonts");

        // Assert
        Assert.All(new[] { offFiles, offProject }, text => Assert.Contains("--system-fonts", text, StringComparison.Ordinal));
        Assert.All(new[] { onFiles, onProject }, text => Assert.DoesNotContain("--system-fonts", text, StringComparison.Ordinal));
        Assert.Equal(onFiles.Contains("PM0046", StringComparison.Ordinal), onProject.Contains("PM0046", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that <c>--pandoc-base</c> flows from the context through the compile command to the project loader: a
    ///     defaults file with bare names compiles with <c>defaults-file</c> and is refused with <c>working</c>.
    /// </summary>
    [Fact]
    public void CliSubsystem_PandocBaseFlow_ContextAndCompileCommand_ResolvesAgainstTheChosenFolder()
    {
        // Arrange: a defaults file with a bare input name beside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("d/a.md", "# Intro\n\nText.\n");
        var definition = folder.WriteText("d/definition.yaml", "input-files: [a.md]\n");
        var beside = folder.PathOf("beside.pdf");
        var working = folder.PathOf("working.pdf");

        // Act
        using var besideContext = Context.Create(["--silent", definition, "--pandoc-base", "defaults-file", "-o", beside]);
        CompileCommand.Run(besideContext);
        using var workingContext = Context.Create(["--silent", definition, "--pandoc-base", "working", "-o", working]);
        CompileCommand.Run(workingContext);

        // Assert
        Assert.Equal(0, besideContext.ExitCode);
        Assert.True(File.Exists(beside));
        Assert.Equal(1, workingContext.ExitCode);
        Assert.False(File.Exists(working));
    }

    /// <summary>
    ///     Test that <c>--output-dir</c> flows from the context through the compile command to the project loader and the
    ///     host scope: a Pandoc defaults file that imports a shared project names the file from its metadata, in a folder
    ///     outside the allowed roots that did not exist.
    /// </summary>
    [Fact]
    public void CliSubsystem_OutputDirectoryFlow_ContextAndCompileCommand_NamesTheFileFromTheProjectInANewFolder()
    {
        // Arrange: a shared project with a naming template, a collection with a title page, and a staging folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var staging = ScratchDirectory.Create("printmark_staging_");
        folder.WriteText("docs/theme/shared.yaml", "printmark: 1\noutput: \"{docnumber}-{title} Rev {docrev}.pdf\"\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        folder.WriteText("docs/overview/title.txt", "---\ntitle: Acme Widget Library\ndocnumber: \"10020001\"\ndocrev: A\n---\n");
        folder.WriteText("docs/overview/intro.md", "# Introduction\n\nText.\n");
        var definition = folder.WriteText("docs/overview/definition.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");
        var target = Path.Join(staging.Path, "artifacts");

        // Act
        using var context = Context.Create(["--silent", definition, "--file-access", "within", "--allow-root", Path.Join(folder.Path, "docs"), "--strict", "--output-dir", target]);
        CompileCommand.Run(context);

        // Assert
        Assert.Equal(0, context.ExitCode);
        Assert.True(File.Exists(Path.Join(target, "10020001-Acme Widget Library Rev A.pdf")));
        Assert.Single(Directory.GetFiles(target));
    }

    /// <summary>
    ///     Test that <c>--output</c> and <c>--output-dir</c> together are refused by the compile command with exit code 1,
    ///     and that nothing is written: not the file, and not the folder.
    /// </summary>
    [Fact]
    public void CliSubsystem_OutputDirectoryFlow_WithOutput_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "# Title\n");
        var exact = folder.PathOf("exact.pdf");
        var target = folder.PathOf("folder");

        // Act
        var error = RunMainCapturingError([input, "--output", exact, "--output-dir", target], out var exitCode);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("--output and --output-dir cannot be used together", error);
        Assert.False(File.Exists(exact));
        Assert.False(Directory.Exists(target));
    }

    /// <summary>
    ///     Test that a project that has no <c>output</c> and an <c>--output-dir</c> are refused through the whole flow
    ///     (context, compile command, project loader) with exit code 1, a message that names the missing <c>output</c>,
    ///     and nothing written: no file named after the title, and no folder.
    /// </summary>
    [Fact]
    public void CliSubsystem_OutputDirectoryFlow_ProjectWithoutOutput_IsAnErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Widget Handbook}\n");
        var target = folder.PathOf("folder");

        // Act
        var error = RunMainCapturingError([project, "--output-dir", target], out var exitCode);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("the project has no 'output'", error);
        Assert.False(Directory.Exists(target));
    }

    /// <summary>
    ///     Test that Markdown files on the command line and an <c>--output-dir</c> are refused with exit code 1 and a
    ///     message that points to <c>--output</c> and to a project file, and that nothing is written.
    /// </summary>
    [Fact]
    public void CliSubsystem_OutputDirectoryFlow_MarkdownFiles_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "# Title\n");
        var target = folder.PathOf("folder");

        // Act
        var error = RunMainCapturingError([input, "--output-dir", target], out var exitCode);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("--output-dir holds the file that the 'output' of a project names", error);
        Assert.False(Directory.Exists(target));
    }

    /// <summary>
    ///     Test that an empty <c>--output-dir</c> is refused with exit code 1 and that nothing is written.
    /// </summary>
    [Fact]
    public void CliSubsystem_OutputDirectoryFlow_EmptyFolder_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "# Title\n");

        // Act
        var error = RunMainCapturingError([input, "--output-dir", " "], out var exitCode);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("--output-dir requires a folder", error);
        Assert.Empty(Directory.GetFiles(folder.Path, "*.pdf"));
    }

    /// <summary>
    ///     Runs the entry point with arguments and captures what it writes to standard error.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="exitCode">Receives the exit code.</param>
    /// <returns>The text written to standard error.</returns>
    private static string RunMainCapturingError(string[] args, out int exitCode)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);
            exitCode = Program.Main(args);
            return error.ToString();
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that an output file or a log file that is an input file, and a log file that is the output file, are
    ///     refused with an error and exit code 1, and that none of the files is modified.
    /// </summary>
    [Fact]
    public void CliSubsystem_FileProtection_Main_OutputOrLogIsInput_ReportsErrorAndKeepsFiles()
    {
        // Arrange: an input file, and an existing output file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.WriteText("out.pdf", "previous result");

        // Act: run the entry point with the output named as the input, with the log named as the input, and with the
        // log named as the output
        var outputError = RunMainCapturingError([input, "-o", input], out var outputExit);
        var inputLogError = RunMainCapturingError([input, "-o", output, "--log", input], out var inputLogExit);
        var outputLogError = RunMainCapturingError([input, "-o", output, "--log", output], out var outputLogExit);

        // Assert: each is an error on standard error with exit code 1, and both files are intact
        Assert.Equal([1, 1, 1], [outputExit, inputLogExit, outputLogExit]);
        Assert.Contains("is also an input file", outputError);
        Assert.Contains("Error: Failed to open log file", inputLogError);
        Assert.Contains("is also an input file", inputLogError);
        Assert.Contains("Error: Failed to open log file", outputLogError);
        Assert.Contains("is also the output file", outputLogError);
        Assert.Equal("# Guide\n\nHello world.\n", File.ReadAllText(input));
        Assert.Equal("previous result", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that a missing input file, a rejected option value, and a bad SOURCE_DATE_EPOCH are each reported
    ///     on standard error with exit code 1, and that none of them writes a PDF file.
    /// </summary>
    [Fact]
    public void CliSubsystem_CompileErrors_Main_ReportOnStderrExitOneAndWriteNoPdf()
    {
        // Arrange: an input file, and three command lines that each fail in a different place
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nHello world.\n");
        var missingOutput = folder.PathOf("missing.pdf");
        var languageOutput = folder.PathOf("language.pdf");
        var dateOutput = folder.PathOf("date.pdf");
        var original = Environment.GetEnvironmentVariable(CompileCommand.SourceDateEpochVariable);

        try
        {
            // Act: run the entry point on each
            var missingError = RunMainCapturingError([folder.PathOf("nope.md"), "-o", missingOutput], out var missingExit);
            var languageError = RunMainCapturingError([input, "-o", languageOutput, "--language", "not a tag"], out var languageExit);
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, "yesterday");
            var dateError = RunMainCapturingError([input, "-o", dateOutput], out var dateExit);

            // Assert: each is an error on standard error with exit code 1, and no file was written
            Assert.Equal([1, 1, 1], [missingExit, languageExit, dateExit]);
            Assert.Contains("Error: Input file", missingError);
            Assert.Contains("Error: 'not a tag' is not a language tag", languageError);
            Assert.Contains("Error: SOURCE_DATE_EPOCH must be", dateError);
            Assert.False(File.Exists(missingOutput));
            Assert.False(File.Exists(languageOutput));
            Assert.False(File.Exists(dateOutput));
        }
        finally
        {
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, original);
        }
    }

    /// <summary>
    ///     Test that Context and CompileCommand work together on the file access options: the scope that the context
    ///     builds from --file-access and --allow-root governs which input the compile command may read.
    /// </summary>
    [Fact]
    public void CliSubsystem_FileAccess_ContextAndCompileCommand_BlockRefusesLinkedInput()
    {
        // Arrange: a Markdown file in a real folder, a link to that folder, and a plain output
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/guide.md", "# Guide\n\nHello world.\n");
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var linked = Path.Join(link, "guide.md");
        var followed = folder.PathOf("followed.pdf");
        var blocked = folder.PathOf("blocked.pdf");

        // Act: compile through the link with the default mode, and with every link blocked
        using (var follow = Context.Create(["--silent", linked, "-o", followed]))
        {
            CompileCommand.Run(follow);
            Assert.Equal(0, follow.ExitCode);
        }

        using var block = Context.Create(["--silent", linked, "-o", blocked, "--file-access", "block", "--allow-root", folder.Path]);
        CompileCommand.Run(block);

        // Assert: the default followed the link; the blocked run reported an error and wrote nothing
        Assert.True(PdfFile.HasPdfSignature(followed));
        Assert.Equal(LinkMode.Block, block.Files.LinkMode);
        Assert.Equal(1, block.ExitCode);
        Assert.False(File.Exists(blocked));
    }

    /// <summary>
    ///     Test the compile flow of several files: the files are joined in the order given, the folder of the output is
    ///     created, and an existing output file is replaced by the PDF file.
    /// </summary>
    [Fact]
    public void CliSubsystem_CompileFlow_TwoFilesAndNewOutputFolder_JoinsInOrderCreatesFolderAndReplacesOutput()
    {
        // Arrange: two files named in the reverse of their alphabetical order, and an output in a folder that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var first = folder.WriteText("b.md", "# Beta\n\nBeta text.\n");
        var second = folder.WriteText("a.md", "# Alpha\n\nAlpha text.\n");
        var output = folder.PathOf("out/sub/joined.pdf");

        // Act: compile twice; between the runs a different file stands in for the output
        RunMainCapturingError(["--silent", first, second, "-o", output], out var firstExit);
        var created = File.Exists(output);
        File.WriteAllText(output, "stale output");
        RunMainCapturingError(["--silent", first, second, "-o", output], out var secondExit);

        // Assert: both runs succeeded, the folder was created, the stale file was replaced, and the files are in command-line order
        Assert.Equal([0, 0], [firstExit, secondExit]);
        Assert.True(created);
        using var document = PdfFile.Open(output);
        var text = PdfFile.AllText(document);
        Assert.True(text.IndexOf("Beta text.", StringComparison.Ordinal) < text.IndexOf("Alpha text.", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that the front matter of plain Markdown files reaches the PDF metadata with no option, with --strict, and
    ///     with --meta alike, so that the plain path and the project path read the document the same way.
    /// </summary>
    [Fact]
    public void CliSubsystem_FrontMatterFlow_PlainFiles_ReachesPdfMetadataWithAndWithoutOptions()
    {
        // Arrange: a plain file whose front matter names the title and the author
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "---\ntitle: Front Title\nauthor: Front Author\n---\n# Guide\n\nHello world.\n");
        var plain = folder.PathOf("plain.pdf");
        var strict = folder.PathOf("strict.pdf");
        var meta = folder.PathOf("meta.pdf");

        // Act
        RunMainCapturingError(["--silent", input, "-o", plain], out var plainExit);
        RunMainCapturingError(["--silent", input, "-o", strict, "--strict"], out var strictExit);
        RunMainCapturingError(["--silent", input, "-o", meta, "--meta", "version=2"], out var metaExit);

        // Assert
        Assert.Equal([0, 0, 0], [plainExit, strictExit, metaExit]);
        foreach (var path in new[] { plain, strict, meta })
        {
            using var document = PdfFile.Open(path);
            Assert.Equal(("Front Title", "Front Author"), (document.Info.Title, document.Info.Author));
        }
    }

    /// <summary>
    ///     Test that --meta reaches the metadata of the PDF file for plain Markdown files without a project, and that it
    ///     changes only the metadata that it names.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_PlainFiles_ReachesPdfMetadataOnly()
    {
        // Arrange: a plain file and no project
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nHello world.\n");
        var plain = folder.PathOf("plain.pdf");
        var meta = folder.PathOf("meta.pdf");

        // Act
        RunMainCapturingError(["--silent", input, "-o", plain], out var plainExit);
        RunMainCapturingError(["--silent", input, "-o", meta, "--meta", "subject=Meta Subject"], out var metaExit);

        // Assert: the subject is in the information dictionary of the second file only, and the title is untouched
        Assert.Equal([0, 0], [plainExit, metaExit]);
        using var plainDocument = PdfFile.Open(plain);
        using var metaDocument = PdfFile.Open(meta);
        Assert.NotEqual("Meta Subject", plainDocument.Info.Subject);
        Assert.Equal("Meta Subject", metaDocument.Info.Subject);
        Assert.Equal(plainDocument.Info.Title, metaDocument.Info.Title);
    }

    /// <summary>
    ///     Test that --meta overrides a metadata value of a project, and that the value is in the PDF file.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_Project_OverriddenValueIsInPdf()
    {
        // Arrange: a project with a subject
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Book, subject: Project Subject}\n");
        var kept = folder.PathOf("kept.pdf");
        var overridden = folder.PathOf("overridden.pdf");

        // Act
        RunMainCapturingError(["--silent", project, "-o", kept], out var keptExit);
        RunMainCapturingError(["--silent", project, "-o", overridden, "--meta", "subject=Option Subject"], out var overriddenExit);

        // Assert
        Assert.Equal([0, 0], [keptExit, overriddenExit]);
        using var keptDocument = PdfFile.Open(kept);
        using var overriddenDocument = PdfFile.Open(overridden);
        Assert.Equal("Project Subject", keptDocument.Info.Subject);
        Assert.Equal("Option Subject", overriddenDocument.Info.Subject);
    }

    /// <summary>
    ///     Test, through the entry point of the tool, that --meta paths with a list index work for a project given by
    ///     --project and as the argument: an item is appended to the keywords, a list is created at index 0, and an index
    ///     that cannot be applied is reported on the error stream as a PM0037 warning while the exit code stays 0.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_Project_IndexOverrides_AppendAndRefuse()
    {
        // Arrange: a project with two keywords and no author
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Book, keywords: [one, two]}\n");
        var viaOption = folder.PathOf("via-option.pdf");
        var viaArgument = folder.PathOf("via-argument.pdf");
        string[] meta = ["--meta", "keywords.2=three", "--meta", "author.0.name=Zed", "--meta", "keywords.9=x"];

        // Act
        var optionError = RunMainCapturingError(["--project", project, "-o", viaOption, .. meta], out var optionExit);
        var argumentError = RunMainCapturingError([project, "-o", viaArgument, .. meta], out var argumentExit);

        // Assert: both forms write the file with the appended keyword and the created author, and warn once
        Assert.Equal([0, 0], [optionExit, argumentExit]);
        foreach (var error in new[] { optionError, argumentError })
        {
            Assert.Contains("Warning: ", error, StringComparison.Ordinal);
            Assert.Contains("PM0037: The metadata override 'keywords.9' was ignored", error, StringComparison.Ordinal);
            Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        }

        foreach (var written in new[] { viaOption, viaArgument })
        {
            using var document = PdfFile.Open(written);
            Assert.Equal("one, two, three", document.Info.Keywords);
            Assert.Equal("Zed", document.Info.Author);
        }
    }

    /// <summary>
    ///     Test, through the entry point of the tool, that plain Markdown files with a --meta index that cannot be applied
    ///     give a warning without a crash and a file, and that with --strict the same option is an error that exits 1 and
    ///     writes no file.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_PlainFiles_IndexOverride_WarnsAndStrictFails()
    {
        // Arrange: a plain file with one keyword in its front matter
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "---\nkeywords: [front]\n---\n\n# Guide\n\nText.\n");
        var lax = folder.PathOf("lax.pdf");
        var strict = folder.PathOf("strict.pdf");

        // Act
        var laxError = RunMainCapturingError([input, "-o", lax, "--meta", "keywords.1=back", "--meta", "keywords.6=x"], out var laxExit);
        var strictError = RunMainCapturingError([input, "-o", strict, "--strict", "--meta", "keywords.6=x"], out var strictExit);

        // Assert: the warning names the path, the appended keyword is in the file; strict is an error and writes nothing
        Assert.Equal(0, laxExit);
        Assert.Contains("Warning: PM0037: The metadata override 'keywords.6' was ignored", laxError, StringComparison.Ordinal);
        using (var document = PdfFile.Open(lax))
        {
            Assert.Equal("front, back", document.Info.Keywords);
        }

        Assert.Equal(1, strictExit);
        Assert.Contains("Error: PM0037: The metadata override 'keywords.6' was ignored", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(strict));
    }

    /// <summary>
    ///     Test, through the entry point of the tool, that a --meta value with an index within an existing list sets that
    ///     item and no other, for a project given by --project, for a project given as the argument, and for a plain
    ///     Markdown file, with nothing on the error stream and exit code 0.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_Project_IndexOverride_SetsAnItemOfAnExistingList()
    {
        // Arrange: a project with two keywords
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Book, keywords: [one, two]}\n");
        var viaOption = folder.PathOf("via-option.pdf");
        var viaArgument = folder.PathOf("via-argument.pdf");
        var plainInput = folder.WriteText("plain.md", "---\nkeywords: [front, back]\n---\n\nText.\n");
        var plainOutput = folder.PathOf("plain.pdf");

        // Act
        var optionError = RunMainCapturingError(["--project", project, "-o", viaOption, "--meta", "keywords.0=uno"], out var optionExit);
        var argumentError = RunMainCapturingError([project, "-o", viaArgument, "--meta", "keywords.0=uno"], out var argumentExit);
        var plainError = RunMainCapturingError([plainInput, "-o", plainOutput, "--meta", "keywords.0=uno"], out var plainExit);

        // Assert: every form exits with 0 and reports nothing; the file has the first keyword replaced and the second kept
        Assert.Equal([0, 0, 0], [optionExit, argumentExit, plainExit]);
        Assert.Equal(string.Empty, optionError);
        Assert.Equal(string.Empty, argumentError);
        Assert.Equal(string.Empty, plainError);
        foreach (var written in new[] { viaOption, viaArgument })
        {
            using var document = PdfFile.Open(written);
            Assert.Equal("uno, two", document.Info.Keywords);
            Assert.Equal("Book", document.Info.Title);
        }

        using var plainDocument = PdfFile.Open(plainOutput);
        Assert.Equal("uno, back", plainDocument.Info.Keywords);
    }

    /// <summary>
    ///     Test, through the entry point of the tool, that --meta values with an index apply in the order of the command
    ///     line: the index one past the end is accepted after the value that appended the item before it, and reported
    ///     and ignored before it.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_Project_IndexOverrides_AreAppliedInCommandLineOrder()
    {
        // Arrange: a project with two keywords
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Book, keywords: [one, two]}\n");
        var inOrder = folder.PathOf("in-order.pdf");
        var reversed = folder.PathOf("reversed.pdf");

        // Act
        var inOrderError = RunMainCapturingError([project, "-o", inOrder, "--meta", "keywords.2=three", "--meta", "keywords.3=four"], out var inOrderExit);
        var reversedError = RunMainCapturingError([project, "-o", reversed, "--meta", "keywords.3=four", "--meta", "keywords.2=three"], out var reversedExit);

        // Assert: in order, both are appended with no report; reversed, the first is reported and only the second applies
        Assert.Equal([0, 0], [inOrderExit, reversedExit]);
        Assert.Equal(string.Empty, inOrderError);
        Assert.Contains("PM0037: The metadata override 'keywords.3' was ignored", reversedError, StringComparison.Ordinal);
        using (var document = PdfFile.Open(inOrder))
        {
            Assert.Equal("one, two, three, four", document.Info.Keywords);
        }

        using (var document = PdfFile.Open(reversed))
        {
            Assert.Equal("one, two, three", document.Info.Keywords);
        }
    }

    /// <summary>
    ///     Test, through the entry point of the tool, that with --strict a --meta index that cannot be applied for a
    ///     project is an error that exits 1 and writes no file.
    /// </summary>
    [Fact]
    public void CliSubsystem_MetaFlow_Project_IndexOverrideStrict_FailsAndWritesNothing()
    {
        // Arrange: a project with two keywords
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Book, keywords: [one, two]}\n");
        var output = folder.PathOf("strict.pdf");

        // Act
        var error = RunMainCapturingError([project, "-o", output, "--strict", "--meta", "keywords.6=x"], out var exit);

        // Assert: an error that names the code and the path, exit code 1, and no file
        Assert.Equal(1, exit);
        Assert.Contains("Error: ", error, StringComparison.Ordinal);
        Assert.Contains("PM0037: The metadata override 'keywords.6' was ignored", error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that --justify changes the layout of the document and nothing else: the metadata is the same, and the
    ///     bytes of the file are not.
    /// </summary>
    [Fact]
    public void CliSubsystem_JustifyFlow_OnlyLayoutChanges()
    {
        // Arrange: a long paragraph, which justification spreads
        using var folder = ScratchDirectory.Create("printmark_test_");
        var words = string.Join(' ', Enumerable.Range(0, 120).Select(i => $"w{i % 7}ord{i}"));
        var input = folder.WriteText("guide.md", $"# Guide\n\n{words}\n");
        var plain = folder.PathOf("plain.pdf");
        var justified = folder.PathOf("justified.pdf");

        // Act
        RunMainCapturingError(["--silent", input, "-o", plain], out var plainExit);
        RunMainCapturingError(["--silent", input, "-o", justified, "--justify"], out var justifiedExit);

        // Assert
        Assert.Equal([0, 0], [plainExit, justifiedExit]);
        using var plainDocument = PdfFile.Open(plain);
        using var justifiedDocument = PdfFile.Open(justified);
        Assert.Equal(plainDocument.Info.Title, justifiedDocument.Info.Title);
        Assert.Equal(plainDocument.Info.Author, justifiedDocument.Info.Author);
        Assert.NotEqual(File.ReadAllBytes(plain), File.ReadAllBytes(justified));
    }

    /// <summary>
    ///     Test that --strict makes a link without a target an error for plain Markdown files without a project, through
    ///     Program.Main, and that no PDF file is written.
    /// </summary>
    [Fact]
    public void CliSubsystem_StrictFlow_PlainFiles_BrokenLinkBecomesError()
    {
        // Arrange: a plain file with a link to a heading that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "# Intro\n\nSee [the gone section](#gone).\n");
        var lax = folder.PathOf("lax.pdf");
        var strict = folder.PathOf("strict.pdf");

        // Act
        var laxError = RunMainCapturingError([input, "-o", lax], out var laxExit);
        var strictError = RunMainCapturingError([input, "-o", strict, "--strict"], out var strictExit);

        // Assert
        Assert.Equal(0, laxExit);
        Assert.Contains("Warning: ", laxError);
        Assert.Equal(1, strictExit);
        Assert.Contains("Error: ", strictError);
        Assert.Contains("PM0028", strictError);
        Assert.False(File.Exists(strict));
    }

    /// <summary>
    ///     Test that a duplicate input, and each rejected option value, are reported with exit code 1 and leave an
    ///     existing output file unchanged.
    /// </summary>
    [Fact]
    public void CliSubsystem_CompileErrors_DuplicateInputAndBadOptionValues_ExitOneAndKeepOutput()
    {
        // Arrange: an input and an existing output file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.WriteText("out.pdf", "previous result");
        string[][] commands =
        [
            [input, input, "-o", output],
            [input, "-o", output, "--page-size", "tabloid"],
            [input, "-o", output, "--pdfa", "a9z"],
            [input, "-o", output, "--depth", "9"],
            [input, "-o", output, "--meta", "plain"],
            [input, "-o", output, "--file-access", "sideways"],
            [input, "-o", output, "--keywords"]
        ];

        // Act
        var results = commands.Select(args => (Error: RunMainCapturingError(args, out var exit), Exit: exit)).ToList();

        // Assert: each failed with an error line and exit code 1, the duplicate by name, and the output is intact
        Assert.All(results, result => Assert.Equal(1, result.Exit));
        Assert.All(results, result => Assert.Contains("Error: ", result.Error));
        Assert.Contains("is listed more than once", results[0].Error);
        Assert.Equal("previous result", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that repeated --theme options layer in the order given, that the last one wins, and that they beat the
    ///     theme of a project.
    /// </summary>
    [Fact]
    public void CliSubsystem_ThemeFlow_RepeatedThemes_LastWinsAndBeatsProjectTheme()
    {
        // Arrange: a project theme with A5 pages, and two command-line themes with A4 and Letter pages
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "Text.\n");
        folder.WriteText("p.theme.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a5\n");
        var a4 = folder.WriteText("a4.theme.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n");
        var letter = folder.WriteText("letter.theme.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\ntheme: [p.theme.yaml]\nfiles: [a.md]\n");

        // Act: the project alone, one extra theme, and both extra themes in both orders
        var widths = new List<double>();
        foreach (var themes in new string[][] { [], [a4], [a4, letter], [letter, a4] })
        {
            var output = folder.PathOf($"out{widths.Count}.pdf");
            var args = new List<string> { "--silent", project, "-o", output };
            args.AddRange(themes.SelectMany(theme => new[] { "--theme", theme }));
            RunMainCapturingError([.. args], out var exit);
            Assert.Equal(0, exit);
            using var document = PdfFile.Open(output);
            widths.Add(document.Pages[0].MediaBox.Width);
        }

        // Assert: A5, A4, Letter (the later theme wins), and A4 (the later theme wins again)
        Assert.Equal([419.53, 595.28, 612, 595.28], widths.Select(width => Math.Round(width, 2)));
    }

    /// <summary>
    ///     Test the file access policy for the paths of the run: the output and the log file are host outputs, so they are
    ///     written outside the allowed root, an input outside the root is still refused (content), and an incompatible
    ///     option combination is an error.
    /// </summary>
    [Fact]
    public void CliSubsystem_FileAccess_AllowRoot_OutputAndLogAreHostOutputsOutsideTheRoot()
    {
        // Arrange: an input inside the root, an input outside it, and outputs inside and outside the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("work/guide.md", "# Guide\n\nHello world.\n");
        var outsideInput = folder.WriteText("guide-outside.md", "# Guide\n\nHello world.\n");
        var root = folder.PathOf("work");
        var inside = folder.PathOf("work/inside.pdf");
        var outside = folder.PathOf("outside.pdf");
        var outsideLog = folder.PathOf("outside.log");

        // Act
        RunMainCapturingError(["--silent", input, "-o", inside, "--allow-root", root], out var insideExit);
        RunMainCapturingError(["--silent", input, "-o", outside, "--allow-root", root], out var outsideExit);
        var conflictError = RunMainCapturingError(["--silent", input, "-o", inside, "--file-access", "follow", "--allow-root", root], out var conflictExit);
        RunMainCapturingError(["--silent", input, "-o", inside, "--allow-root", root, "--log", outsideLog], out var logExit);
        RunMainCapturingError(["--silent", outsideInput, "-o", inside, "--allow-root", root], out var contentExit);

        // Assert: both outputs were written, the conflict is reported, and the input outside the root is refused
        Assert.Equal(0, insideExit);
        Assert.True(PdfFile.HasPdfSignature(inside));
        Assert.Equal(0, outsideExit);
        Assert.True(PdfFile.HasPdfSignature(outside));
        Assert.Equal(1, conflictExit);
        Assert.Contains("--allow-root", conflictError);
        Assert.Equal(0, logExit);
        Assert.True(File.Exists(outsideLog));
        Assert.Equal(1, contentExit);
    }

    /// <summary>
    ///     Test, through Program.Main, that the host inputs and outputs (the root project file, the theme, the output, and
    ///     the log file) are used outside the allowed roots while a file that the project names stays confined.
    /// </summary>
    [Fact]
    public void CliSubsystem_HostInputs_ProjectThemeOutputAndLogOutsideRoots_ContentStaysConfined()
    {
        // Arrange: the content in docs (the only root), and the project, theme, output, and log outside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("docs/a.md", "# One\n\nHello.\n");
        folder.WriteText("elsewhere/b.md", "# Two\n");
        var project = folder.WriteText("build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\n");
        var refusing = folder.WriteText("build/refusing.yaml", "printmark: 1\nfiles: [../elsewhere/b.md]\n");
        var theme = folder.WriteText("themes/t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n");
        var output = folder.PathOf("out/o.pdf");
        var log = folder.PathOf("out/run.log");
        var root = folder.PathOf("docs");

        // Act
        RunMainCapturingError(["--silent", "--project", project, "--allow-root", root, "--theme", theme, "-o", output, "--log", log], out var hostExit);
        RunMainCapturingError(["--silent", "--project", refusing, "--allow-root", root, "--theme", theme, "-o", folder.PathOf("out/refused.pdf")], out var contentExit);

        // Assert: the host inputs and outputs worked, and the file that the project names outside the root was refused
        Assert.Equal(0, hostExit);
        Assert.True(PdfFile.HasPdfSignature(output));
        Assert.True(File.Exists(log));
        Assert.Equal(1, contentExit);
        Assert.False(File.Exists(folder.PathOf("out/refused.pdf")));
    }

    /// <summary>
    ///     Test that a log file that names the project file, an input that the project lists, or the
    ///     output file of the project is refused through Program.Main, with exit code 1 and no file that the run read changed.
    /// </summary>
    [Fact]
    public void CliSubsystem_FileProtection_Main_LogIsProjectFileInputOrOutputOrOutputIsProjectFile_ReportsErrorAndKeepsFiles()
    {
        // Arrange: a project with one input and an existing output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [guide.md]\noutput: kept.pdf\n");
        var output = folder.WriteText("kept.pdf", "previous result");

        // Act
        var logProject = RunMainCapturingError([project, "--log", project], out var logProjectExit);
        var logInput = RunMainCapturingError([project, "--log", input], out var logInputExit);
        var logOutput = RunMainCapturingError([project, "--log", output], out var logOutputExit);
        var outputProject = RunMainCapturingError([project, "-o", project], out var outputProjectExit);

        // Assert: each is an error with exit code 1; the files that the run read are intact, and the PDF file of the project
        // is the file that the log did not replace
        Assert.Equal([1, 1, 1, 1], [logProjectExit, logInputExit, logOutputExit, outputProjectExit]);
        Assert.Contains("input file named on the command line", logProject);
        Assert.Contains("log file", logInput);
        Assert.Contains("log file", logOutput);
        Assert.Contains("is also an input file named on the command line", outputProject);
        Assert.Equal("# Guide\n", File.ReadAllText(input));
        Assert.StartsWith("%PDF", File.ReadAllText(output), StringComparison.Ordinal);
        Assert.Equal("printmark: 1\nfiles: [guide.md]\noutput: kept.pdf\n", File.ReadAllText(project));
    }

    /// <summary>
    ///     Test that an output file or a log file that names a theme file, or a file that a theme extends, is refused through
    ///     Program.Main, with exit code 1 and every file unchanged.
    /// </summary>
    [Fact]
    public void CliSubsystem_FileProtection_Main_OutputIsThemeFileOrFileThatAThemeExtends_ReportsErrorAndKeepsFiles()
    {
        // Arrange: a theme that extends a theme
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        const string topText = "printmark-theme: 1\nextends: base.yaml\n";
        const string baseText = "printmark-theme: 1\nextends: default\n";
        var top = folder.WriteText("top.yaml", topText);
        var parent = folder.WriteText("base.yaml", baseText);

        // Act
        var outputTop = RunMainCapturingError(["--silent", input, "--theme", top, "-o", top], out var outputTopExit);
        var outputParent = RunMainCapturingError([input, "--theme", top, "-o", parent], out var outputParentExit);
        var logParent = RunMainCapturingError([input, "--theme", top, "-o", folder.PathOf("out.pdf"), "--log", parent], out var logParentExit);

        // Assert: each is an error with exit code 1, and both themes are intact; only the log run wrote a PDF file
        Assert.Equal([1, 1, 1], [outputTopExit, outputParentExit, logParentExit]);
        Assert.Contains("was not written because it is a file that the run read", outputParent);
        Assert.Contains("log file", logParent);
        Assert.DoesNotContain("Wrote", outputTop + outputParent);
        Assert.Equal(topText, File.ReadAllText(top));
        Assert.Equal(baseText, File.ReadAllText(parent));
    }
}
