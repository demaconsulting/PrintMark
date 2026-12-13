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
        var tempDir = Path.GetTempPath();
        var resultsFile = Path.Join(tempDir, $"cli_test_{Guid.NewGuid()}.trx");
        var args = new[] { "--validate", "--silent", "--results", resultsFile };

        try
        {
            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: results flag is parsed, validation runs, and results file is written
            Assert.Equal(resultsFile, context.ResultsFile);
            Assert.Equal(0, context.ExitCode);
            Assert.True(File.Exists(resultsFile), "Results file should be written to specified path");
        }
        finally
        {
            // Cleanup
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle log flag workflow.
    /// </summary>
    [Fact]
    public void CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile()
    {
        // Arrange: temporary log file path and version command with log output
        var tempDir = Path.GetTempPath();
        var logFile = Path.Join(tempDir, $"cli_test_{Guid.NewGuid()}.log");
        var args = new[] { "--version", "--log", logFile };

        try
        {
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
        finally
        {
            // Cleanup
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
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
        var tempDir = Path.GetTempPath();
        var resultsFile = Path.Join(tempDir, $"cli_test_{Guid.NewGuid()}.trx");
        var args = new[] { "--validate", "--silent", "--result", resultsFile };

        try
        {
            // Act: create context and run program logic
            using var context = Context.Create(args);
            Program.Run(context);

            // Assert: legacy --result alias is parsed, validation runs, and results file is written
            Assert.Equal(resultsFile, context.ResultsFile);
            Assert.Equal(0, context.ExitCode);
            Assert.True(File.Exists(resultsFile), "Results file should be written to specified path");
        }
        finally
        {
            // Cleanup
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that Context and Program work together to handle depth flag with self-validation.
    /// </summary>
    [Fact]
    public void CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth()
    {
        // Arrange: command line with --validate, --depth 2, and a log file to capture output
        var tempDir = Path.GetTempPath();
        var logFile = Path.Join(tempDir, $"cli_test_{Guid.NewGuid()}.log");
        var args = new[] { "--validate", "--silent", "--depth", "2", "--log", logFile };

        try
        {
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
        finally
        {
            // Cleanup
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.Combine("guide.pdf");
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
        using var folder = new TestFolder();
        var table = folder.Write("table.md", "| a | b |\n|---|---|\n| 1 | 2 |\n");
        var output = folder.Combine("table.pdf");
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
            using var errorContext = Context.Create([folder.Combine("missing.md"), "-o", folder.Combine("other.pdf")]);
            Program.Run(errorContext);

            // Assert: the warning is on standard error and leaves the exit code at 0; the error exits with 1
            Assert.Equal(0, warnContext.ExitCode);
            Assert.Contains("Warning: ", warnError);
            Assert.Contains("PM0001", warnError);
            Assert.DoesNotContain("Warning: ", capturedOut.ToString());
            Assert.Equal(1, errorContext.ExitCode);
            Assert.Contains("Error: Input file", capturedError.ToString());
            Assert.False(File.Exists(folder.Combine("other.pdf")));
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
        using var folder = new TestFolder();
        var words = string.Join(' ', Enumerable.Range(0, 150).Select(i => $"word{i}"));
        var input = folder.Write("guide.md", $"# Intro\n\n## Scope\n\n{words}\n");
        var plain = folder.Combine("plain.pdf");
        var output = folder.Combine("all.pdf");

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.Write("out.pdf", "previous result");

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n\nHello world.\n");
        var missingOutput = folder.Combine("missing.pdf");
        var languageOutput = folder.Combine("language.pdf");
        var dateOutput = folder.Combine("date.pdf");
        var original = Environment.GetEnvironmentVariable(CompileCommand.SourceDateEpochVariable);

        try
        {
            // Act: run the entry point on each
            var missingError = RunMainCapturingError([folder.Combine("nope.md"), "-o", missingOutput], out var missingExit);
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
}
