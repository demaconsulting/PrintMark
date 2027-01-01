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
using DemaConsulting.PrintMark.Tool.Tests.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     Unit tests for the Program class.
/// </summary>
[Collection("Sequential")]
public class ProgramTests
{
    /// <summary>
    ///     Test that Run with version flag displays version only.
    /// </summary>
    [Fact]
    public void Program_Run_WithVersionFlag_DisplaysVersionOnly()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--version"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.DoesNotContain("Copyright", output);
            Assert.DoesNotContain("PrintMark version", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with help flag displays usage information.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_DisplaysUsageInformation()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Compile options:", output);
            Assert.Contains("General options:", output);
            Assert.Contains("--version", output);
            Assert.Contains("--help", output);
            Assert.Contains($"{HelpCommand.ToolName} help [topic]", output);
            Assert.EndsWith(HelpCommand.Default.Footer, output.TrimEnd());
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with validate flag runs validation.
    /// </summary>
    [Fact]
    public void Program_Run_WithValidateFlag_RunsValidation()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Total Tests:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with no arguments prints the banner and reports the missing input files as an error.
    /// </summary>
    [Fact]
    public void Program_Run_NoArguments_ReportsMissingInput()
    {
        // Arrange: capture stdout and stderr
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: the banner is printed, the missing input is an error, and the exit code is 1
            var output = outWriter.ToString();
            Assert.Contains("PrintMark version", output);
            Assert.Contains("Copyright (c) DEMA Consulting", output);
            Assert.Equal(
                "Error: No input files. Usage: printmark <input.md>... --output <file.pdf>",
                errWriter.ToString().Trim());
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that version property returns non-empty version string.
    /// </summary>
    [Fact]
    public void Program_Version_ReturnsNonEmptyString()
    {
        // Act: execute the operation being tested
        var version = Program.Version;

        // Assert: verify expected behavior
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Test that Main with invalid arguments returns exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidArgs_ReturnsOne()
    {
        // Arrange: redirect stderr to suppress error output during test
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an invalid argument
            var result = Program.Main(["--invalid-argument"]);

            // Assert: invalid arguments produce exit code 1, the one failure code of the tool
            Assert.Equal(1, result);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main prints an argument error as exactly 'Error: ' and the intended message.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName()
    {
        // Arrange: capture stderr
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an invalid argument
            var result = Program.Main(["--invalid-argument"]);

            // Assert: exit code 1 and the message carries no "(Parameter 'args')" suffix
            Assert.Equal(1, result);
            Assert.Equal("Error: Unsupported argument '--invalid-argument'", errWriter.ToString().Trim());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main reports a file failure (a log file that cannot be opened) as one 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne()
    {
        // Arrange: a file that stands where the folder of the log file must be; capture stderr
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var blockingFile = scratch.WriteText("blocker.txt", "not a folder");
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with a log file that cannot be created
            var result = Program.Main(["--log", Path.Join(blockingFile, "tool.log")]);

            // Assert: Main's expected-error catch printed one 'Error:' line and returned 1
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: Failed to open log file", error);
            Assert.Single(error.Split('\n'));
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that a run that ends in an unexpected exception writes no PDF file and leaves the one that existed before
    ///     untouched, while the log of the run is still written at its path (it holds the entries up to the crash), and the
    ///     exception reaches the caller.
    /// </summary>
    [Fact]
    public void Program_Execute_RunThrowsUnexpected_PdfUntouchedAndLogCommitted()
    {
        // Arrange: a previous PDF file and a previous log, and a run that writes an entry and then crashes
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var pdf = scratch.WriteText("out.pdf", "previous pdf");
        var log = scratch.WriteText("run.log", "previous log\n");
        var originalError = Console.Error;
        try
        {
            Console.SetError(TextWriter.Null);

            // Act & Assert: the exception is not swallowed
            Assert.Throws<NullReferenceException>(() => Program.Execute(
                ["--silent", "--log", log, "-o", pdf],
                context =>
                {
                    context.WriteLine("entry before the crash");
                    throw new NullReferenceException("defect");
                }));
        }
        finally
        {
            Console.SetError(originalError);
        }

        // Assert: the PDF file is untouched, the log is the one of the run, and no temporary file is left
        Assert.Equal("previous pdf", File.ReadAllText(pdf));
        Assert.Equal("entry before the crash", File.ReadAllText(log).Trim());
        Assert.DoesNotContain(Directory.GetFiles(scratch.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that a run that ends in an expected file-system failure returns exit code 1, writes no PDF file, and still
    ///     writes its log, which holds the entries up to the failure.
    /// </summary>
    [Fact]
    public void Program_Execute_RunThrowsIOException_PdfUntouchedAndLogCommitted()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var pdf = scratch.WriteText("out.pdf", "previous pdf");
        var log = scratch.PathOf("run.log");
        var originalError = Console.Error;
        try
        {
            Console.SetError(TextWriter.Null);

            // Act
            var exit = Program.Execute(
                ["--silent", "--log", log, "-o", pdf],
                context =>
                {
                    context.WriteLine("entry before the failure");
                    throw new IOException("disk failure");
                });

            // Assert
            Assert.Equal(1, exit);
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.Equal("previous pdf", File.ReadAllText(pdf));
        Assert.Equal("entry before the failure", File.ReadAllText(log).Trim());
    }

    /// <summary>
    ///     Test that Main reports a malformed log path (a NUL character) as one 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne()
    {
        // Arrange: a log path that is not a valid path on any platform; capture stderr
        var logFile = Path.Join(Path.GetTempPath(), "bad\0name.log");
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with the malformed log path
            var result = Program.Main(["--log", logFile]);

            // Assert: the ArgumentException of the malformed path is an expected error, not a crash
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: Failed to open log file", error, StringComparison.Ordinal);
            Assert.Single(error.Split('\n'));
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main reports a malformed results path (a NUL character) as an 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne()
    {
        // Arrange: a results path that is not a valid path on any platform; capture stdout and stderr
        var resultsFile = Path.Join(Path.GetTempPath(), "bad\0name.trx");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: invoke Main to run self-validation and write its results to the malformed path
            var result = Program.Main(["--validate", "--results", resultsFile]);

            // Assert: the self-validation ran, and the failed write is reported as an error with exit code 1
            Assert.Equal(1, result);
            Assert.Contains("Total Tests:", outWriter.ToString(), StringComparison.Ordinal);
            Assert.StartsWith("Error: Failed to write results file:", errWriter.ToString().Trim(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that every kind of expected failure that reaches the entry point is reported as one 'Error:' line
    ///     with exit code 1.
    /// </summary>
    /// <remarks>
    ///     The failures are raised through the action seam of <c>Program.Execute</c>, because most kinds need
    ///     inputs that are hard to produce on every platform; the stderr format and the exit code are the
    ///     observable behavior that is verified.
    /// </remarks>
    [Fact]
    public void Program_Execute_ExpectedFailure_ReportsErrorAndReturnsOne()
    {
        // Arrange: one failure of every expected kind, including IOException subclasses
        Exception[] failures =
        [
            new ArgumentException("message"),
            new InvalidOperationException("message"),
            new IOException("message"),
            new FileNotFoundException("message"),
            new DirectoryNotFoundException("message"),
            new UnauthorizedAccessException("message"),
            new NotSupportedException("message"),
            new FormatException("message"),
            new InvalidDataException("message")
        ];
        var originalError = Console.Error;
        try
        {
            foreach (var failure in failures)
            {
                using var errWriter = new StringWriter();
                Console.SetError(errWriter);

                // Act: run the entry point with an action that raises the failure
                var result = Program.Execute(["--silent"], _ => throw failure);

                // Assert: one 'Error:' line with the message, and exit code 1
                Assert.True(result == 1, failure.GetType().Name);
                Assert.Equal("Error: message", errWriter.ToString().Trim());
            }
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that a programming fault is reported as an unexpected error and re-thrown.
    /// </summary>
    [Fact]
    public void Program_Execute_UnexpectedFailure_ReportsUnexpectedErrorAndRethrows()
    {
        // Arrange: a failure that indicates a defect, not bad input
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: run the entry point with an action that raises the failure
            var exception = Assert.Throws<NullReferenceException>(
                () => Program.Execute(["--silent"], _ => throw new NullReferenceException("defect")));

            // Assert: the original exception is re-thrown for the runtime, after one 'Unexpected error:' line
            Assert.Equal("defect", exception.Message);
            Assert.Equal("Unexpected error: defect", errWriter.ToString().Trim());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the usage text lists the legacy --result alias and the range of --depth.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_ListsResultAliasAndDepthRange()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: print the usage
            Program.Run(context);

            // Assert: the alias and the depth range are documented
            var output = outWriter.ToString();
            Assert.Contains("--result <file>", output);
            Assert.Contains("Legacy alias for --results", output);
            Assert.Contains("1 to 6", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Main returns exit code 1, not the usage-error code of HelpCards, for an unknown help topic.
    /// </summary>
    [Fact]
    public void Program_Main_WithUnknownHelpTopic_ReturnsOne()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: ask for a topic that does not exist
            var result = Program.Main(["help", "no-such-topic"]);

            // Assert: exit code 1, the single failure code of the tool, and a message that names the topic
            Assert.Equal(1, result);
            Assert.Contains("no-such-topic", errWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main answers the help verb from the help cards before the options are parsed.
    /// </summary>
    [Fact]
    public void Program_Main_WithHelpVerb_PrintsHelpIndex()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);

            // Act: invoke Main with the help verb, which is not an option
            var result = Program.Main(["help"]);

            // Assert: the topic index is printed without the banner, and the exit code is success
            var output = outWriter.ToString();
            Assert.Equal(0, result);
            HelpCommandTests.AssertIndexListsRootTopics(output);
            Assert.DoesNotContain("Copyright", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short version flag -v displays version.
    /// </summary>
    [Fact]
    public void Program_Run_WithShortVersionFlag_DisplaysVersion()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-v"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short help flag -h displays usage.
    /// </summary>
    [Fact]
    public void Program_Run_WithShortHelpFlag_DisplaysUsage()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-h"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Compile options:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short help flag -? displays usage.
    /// </summary>
    [Fact]
    public void Program_Run_WithQuestionMarkFlag_DisplaysUsage()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-?"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("General options:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the usage lists every option of the tool, including the project, theme, PDF/A, and file access options.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_ListsEveryCompileOption()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: print the usage
            Program.Run(context);

            // Assert: the project file forms and every option that the command line accepts are documented
            var output = outWriter.ToString();
            Assert.Contains("<project.yaml>", output);
            foreach (var option in new[]
                     {
                         "--project", "--output", "--title", "--author", "--subject", "--keywords", "--language", "--meta",
                         "--strict", "--theme", "--page-size", "--justify", "--number-headings", "--pdfa", "--attach-sources",
                         "--system-fonts", "--file-access", "--allow-root"
                     })
            {
                Assert.Contains(option, output);
            }
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the usage text states what <c>--strict</c> covers instead of "Treat warnings as errors", and that it
    ///     names the legacy <c>--result</c> alias of <c>--results</c>.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_DescribesStrictScopeAndResultAlias()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act
            Program.Run(context);

            // Assert: the strict line lists the findings it covers, the vague wording is gone, and the alias is listed
            var output = outWriter.ToString();
            var strictLine = output.Split('\n').Single(line => line.TrimStart().StartsWith("--strict", StringComparison.Ordinal));
            Assert.Contains("links", strictLine);
            Assert.Contains("errors", strictLine);
            Assert.DoesNotContain("Treat warnings as errors", output);
            Assert.Contains("--result <file>", output);
            Assert.Contains("Legacy alias for --results", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the usage prints the two lines that FileScope gives for <c>--file-access</c> and <c>--allow-root</c>
    ///     word for word, in the column of the option table, and that the usage never runs past 120 columns.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_PrintsTheFileAccessHelpLinesVerbatim()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act
            Program.Run(context);

            // Assert: every line of FileScope is printed as the helper says, and the table stays within 120 columns
            var lines = outWriter.ToString().Split('\n').Select(line => line.TrimEnd('\r')).ToList();
            Assert.Equal(2, FileAccessCommandLine.HelpLines.Count);
            foreach (var (usage, description) in FileAccessCommandLine.HelpLines)
            {
                Assert.Contains($"  {usage,-30} {description}", lines);
            }

            Assert.All(lines, line => Assert.True(line.Length <= 120, line));
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run hands a project file to the compile command, which writes the PDF file that the project names.
    /// </summary>
    [Fact]
    public void Program_Run_ProjectFile_CompilesProject()
    {
        // Arrange: a project with one Markdown file, and an output path given on the command line
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# Intro\n\nHello world.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Routed}\n");
        var output = folder.PathOf("routed.pdf");
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--project", project, "-o", output]);

            // Act: run the program logic
            Program.Run(context);

            // Assert: the banner and the compile report are written, and the project compiled
            var text = outWriter.ToString();
            Assert.Contains("PrintMark version", text);
            Assert.Contains($"Wrote {output} (1 page)", text);
            Assert.Equal(0, context.ExitCode);
            using var document = PdfFile.Open(output);
            Assert.Equal("Routed", document.Info.Title);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}

