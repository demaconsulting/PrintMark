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

using System.Runtime.InteropServices;
using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tool.Cli;
using DemaConsulting.TestResults.IO;

namespace DemaConsulting.PrintMark.Tool.SelfTest;

/// <summary>
///     Provides self-validation functionality for the PrintMark tool.
/// </summary>
internal static class Validation
{
    /// <summary>
    ///     Runs self-validation tests and optionally writes results to a file.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <remarks>
    ///     If any self-test fails, <c>context.WriteError</c> is called for each failure, which sets
    ///     <c>context.ExitCode</c> to 1 as a side-effect. If a results file is requested and its
    ///     extension is unsupported, <c>context.WriteError</c> is also called, resulting in a
    ///     non-zero exit code.
    /// </remarks>
    public static void Run(Context context) => Run(context, ScratchPrefix);

    /// <summary>
    ///     Runs self-validation tests with scratch folders whose names start with a given prefix.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <param name="scratchPrefix">The prefix of the names of the scratch folders of the self-tests; a caller that
    /// needs to observe exactly the folders of its own run passes a prefix that no other run uses.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    internal static void Run(Context context, string scratchPrefix)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(context);

        // Print validation header
        PrintValidationHeader(context);

        // Create test results collection
        var testResults = new DemaConsulting.TestResults.TestResults
        {
            Name = "PrintMark Self-Validation"
        };

        // Run core functionality tests
        RunVersionTest(context, testResults, scratchPrefix);
        RunHelpTest(context, testResults, scratchPrefix);
        RunCompileSampleTest(context, testResults, scratchPrefix);
        RunDeterministicOutputTest(context, testResults, scratchPrefix);

        // Calculate totals
        var totalTests = testResults.Results.Count;
        var passedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Passed);
        var failedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Failed);

        // Print summary
        context.WriteLine("");
        context.WriteLine($"Total Tests: {totalTests}");
        context.WriteLine($"Passed: {passedTests}");
        if (failedTests > 0)
        {
            context.WriteError($"Failed: {failedTests}");
        }
        else
        {
            context.WriteLine($"Failed: {failedTests}");
        }

        // Write results file if requested
        if (context.ResultsFile != null)
        {
            WriteResultsFile(context, testResults);
        }
    }

    /// <summary>
    ///     Minimum width of the name column of the validation information table.
    /// </summary>
    private const int MinimumNameWidth = 19;

    /// <summary>
    ///     Minimum width of the value column of the validation information table.
    /// </summary>
    /// <remarks>
    ///     Typical values fit in 50 characters; a longer value widens the whole column so every line
    ///     of the table keeps the same width.
    /// </remarks>
    private const int MinimumValueWidth = 50;

    /// <summary>
    ///     The prefix of the names of the scratch folders of the self-tests.
    /// </summary>
    private const string ScratchPrefix = "printmark_validation_";

    /// <summary>
    ///     Prints the validation header with system information.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintValidationHeader(Context context)
    {
        var heading = new string('#', context.HeadingDepth);
        context.WriteLine($"{heading} DEMA Consulting PrintMark");
        context.WriteLine("");

        // Collect the rows first so each column can be as wide as its longest entry
        (string Name, string Value)[] rows =
        [
            ("Tool Version", Program.Version),
            ("Machine Name", Environment.MachineName),
            ("OS Version", RuntimeInformation.OSDescription),
            ("DotNet Runtime", RuntimeInformation.FrameworkDescription),
            ("Time Stamp", $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC")
        ];
        foreach (var line in FormatInformationTable(rows))
        {
            context.WriteLine(line);
        }

        context.WriteLine("");
    }

    /// <summary>
    ///     Formats the validation information table as Markdown lines of one width.
    /// </summary>
    /// <remarks>
    ///     The header, the separator, and every row are padded from the same two column widths: each
    ///     column is as wide as its minimum or its longest entry (including the header text), whichever
    ///     is larger.
    /// </remarks>
    /// <param name="rows">The name and value of each row of the table.</param>
    /// <returns>The header line, the separator line, and one line per row.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="rows"/> is null.</exception>
    internal static IReadOnlyList<string> FormatInformationTable(IReadOnlyList<(string Name, string Value)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        // Compute each column width once, from the header text and every row
        const string nameHeader = "Information";
        const string valueHeader = "Value";
        var nameWidth = Math.Max(
            MinimumNameWidth,
            Math.Max(nameHeader.Length, rows.Select(row => row.Name.Length).DefaultIfEmpty(0).Max()));
        var valueWidth = Math.Max(
            MinimumValueWidth,
            Math.Max(valueHeader.Length, rows.Select(row => row.Value.Length).DefaultIfEmpty(0).Max()));

        // Build the header, separator, and rows from the same widths
        var lines = new List<string>(rows.Count + 2)
        {
            $"| {nameHeader.PadRight(nameWidth)} | {valueHeader.PadRight(valueWidth)} |",
            $"| :{new string('-', nameWidth - 1)} | :{new string('-', valueWidth - 1)} |"
        };
        lines.AddRange(rows.Select(row => $"| {row.Name.PadRight(nameWidth)} | {row.Value.PadRight(valueWidth)} |"));
        return lines;
    }

    /// <summary>
    ///     Runs a test for version display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="scratchPrefix">The prefix of the names of the scratch folders.</param>
    private static void RunVersionTest(Context context, DemaConsulting.TestResults.TestResults testResults, string scratchPrefix)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("PrintMark_VersionDisplay");

        try
        {
            using var scratch = ScratchDirectory.Create(scratchPrefix);
            var logFile = scratch.PathOf("version-test.log");

            // Build command line arguments
            var args = new List<string>
            {
                "--silent",
                "--log", logFile,
                "--version"
            };

            // Run the program
            int exitCode;
            using (var testContext = Context.Create([.. args]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // Check if execution succeeded
            if (exitCode == 0)
            {
                // Read log content
                var logContent = ReadOwnLog(scratch.Scope, logFile);

                // Verify version string is in log (version contains dots like 0.0.0)
                var versionPattern = new System.Text.RegularExpressions.Regex(
                    @"\b\d+\.\d+\.\d+",
                    System.Text.RegularExpressions.RegexOptions.None,
                    TimeSpan.FromSeconds(1));
                if (!string.IsNullOrWhiteSpace(logContent) &&
                    versionPattern.IsMatch(logContent))
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                    context.WriteLine($"✓ PrintMark_VersionDisplay - Passed");
                }
                else
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                    test.ErrorMessage = "Version string not found in log";
                    context.WriteError($"✗ PrintMark_VersionDisplay - Failed: Version string not found in log");
                }
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = $"Program exited with code {exitCode}";
                context.WriteError($"✗ PrintMark_VersionDisplay - Failed: Exit code {exitCode}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, "PrintMark_VersionDisplay", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Runs a test for help display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="scratchPrefix">The prefix of the names of the scratch folders.</param>
    private static void RunHelpTest(Context context, DemaConsulting.TestResults.TestResults testResults, string scratchPrefix)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("PrintMark_HelpDisplay");

        try
        {
            using var scratch = ScratchDirectory.Create(scratchPrefix);
            var logFile = scratch.PathOf("help-test.log");

            // Build command line arguments
            var args = new List<string>
            {
                "--silent",
                "--log", logFile,
                "--help"
            };

            // Run the program
            int exitCode;
            using (var testContext = Context.Create([.. args]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // Check if execution succeeded
            if (exitCode == 0)
            {
                // Read log content
                var logContent = ReadOwnLog(scratch.Scope, logFile);

                // Verify help text is in log: the usage line and the compile option that distinguishes this tool
                if (logContent.Contains("Usage:") && logContent.Contains("--output"))
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                    context.WriteLine($"✓ PrintMark_HelpDisplay - Passed");
                }
                else
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                    test.ErrorMessage = "Help text not found in log";
                    context.WriteError($"✗ PrintMark_HelpDisplay - Failed: Help text not found in log");
                }
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = $"Program exited with code {exitCode}";
                context.WriteError($"✗ PrintMark_HelpDisplay - Failed: Exit code {exitCode}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, "PrintMark_HelpDisplay", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     The Markdown that the compile tests turn into a PDF file; it uses every kind of content that the
    ///     compiler renders, so a broken stage of the pipeline shows up as a failure.
    /// </summary>
    private const string SampleMarkdown = """
        # PrintMark self-validation

        This sample has **bold**, *italic*, and `code` text, and a [link](https://example.com/).

        ## Lists

        - First item
        - Second item

        1. One
        2. Two

        > A quotation.

        ```text
        fenced code
        ```

        ---

        The end.
        """;

    /// <summary>
    ///     Runs a test that compiles a built-in Markdown sample into a PDF file.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="scratchPrefix">The prefix of the names of the scratch folders.</param>
    /// <remarks>
    ///     The test passes when the tool exits with 0, writes a file that starts with the PDF signature, reports
    ///     at least one page, and reports no warning (so the accessibility check of the library found nothing).
    /// </remarks>
    private static void RunCompileSampleTest(Context context, DemaConsulting.TestResults.TestResults testResults, string scratchPrefix)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("PrintMark_CompileSample");

        try
        {
            using var scratch = ScratchDirectory.Create(scratchPrefix);

            // Compile the sample through the tool itself and keep what it said in a log file
            var (exitCode, pdfPath, log) = CompileSample(scratch, "sample");

            // Check the exit code, then the file, then the report of the run
            string? failure = null;
            if (exitCode != 0)
            {
                failure = $"Exit code {exitCode}";
            }
            else if (!StartsWithPdfSignature(scratch.Scope, pdfPath))
            {
                failure = "The output file is not a PDF file";
            }
            else if (!System.Text.RegularExpressions.Regex.IsMatch(
                         log,
                         @"\(([1-9]\d*) pages?\)",
                         System.Text.RegularExpressions.RegexOptions.None,
                         TimeSpan.FromSeconds(1)))
            {
                failure = "The PDF file has no pages";
            }
            else if (log.Contains("Warning:", StringComparison.Ordinal))
            {
                failure = "The compilation reported a warning";
            }

            RecordOutcome(context, test, "PrintMark_CompileSample", failure);
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, "PrintMark_CompileSample", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Runs a test that compiles the built-in Markdown sample twice and compares the two PDF files.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="scratchPrefix">The prefix of the names of the scratch folders.</param>
    /// <remarks>
    ///     The two files must be identical byte for byte: the output of the tool depends on its input and options
    ///     only, never on the clock or the machine. Both runs happen in one process on one runtime; the compressed
    ///     bytes of equivalent output can differ between runtimes, so no comparison across runtimes is made.
    /// </remarks>
    private static void RunDeterministicOutputTest(Context context, DemaConsulting.TestResults.TestResults testResults, string scratchPrefix)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("PrintMark_DeterministicOutput");

        try
        {
            using var scratch = ScratchDirectory.Create(scratchPrefix);

            // Compile the same sample twice, into two files
            var (firstExit, firstPdf, _) = CompileSample(scratch, "first");
            var (secondExit, secondPdf, _) = CompileSample(scratch, "second");

            string? failure = null;
            if (firstExit != 0 || secondExit != 0)
            {
                failure = $"Exit codes {firstExit} and {secondExit}";
            }
            else if (!scratch.Scope.ReadAllBytes(firstPdf).AsSpan().SequenceEqual(scratch.Scope.ReadAllBytes(secondPdf)))
            {
                failure = "The two PDF files differ";
            }

            RecordOutcome(context, test, "PrintMark_DeterministicOutput", failure);
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, "PrintMark_DeterministicOutput", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Compiles the built-in sample through the tool, in the scratch folder.
    /// </summary>
    /// <param name="scratch">The scratch folder that receives the Markdown file, the PDF file, and the log.</param>
    /// <param name="name">The base name of the three files.</param>
    /// <returns>The exit code of the run, the path of the PDF file, and the log text of the run.</returns>
    private static (int ExitCode, string PdfPath, string Log) CompileSample(ScratchDirectory scratch, string name)
    {
        var markdownPath = scratch.WriteText($"{name}.md", SampleMarkdown);
        var pdfPath = scratch.PathOf($"{name}.pdf");
        var logPath = scratch.PathOf($"{name}.log");

        int exitCode;
        using (var testContext = Context.Create(["--silent", "--log", logPath, markdownPath, "--output", pdfPath]))
        {
            CompileCommand.Run(testContext);
            testContext.Finish();
            exitCode = testContext.ExitCode;
        }

        return (exitCode, pdfPath, scratch.Scope.FileExists(logPath) ? ReadOwnLog(scratch.Scope, logPath) : string.Empty);
    }

    /// <summary>
    ///     Reads the log file that this run of the tool wrote itself. It is not an input of a document: the tool wrote it as
    ///     UTF-8, so it is read without the decoder that reports input files that are not clean text.
    /// </summary>
    /// <param name="scope">The scope through which the file is read.</param>
    /// <param name="path">The path of the log file.</param>
    /// <returns>The text of the log.</returns>
#pragma warning disable RS0030 // The banned text read is meant: the log is the tool's own output, not an input
    private static string ReadOwnLog(Scope scope, string path) => scope.ReadAllText(path);
#pragma warning restore RS0030

    /// <summary>
    ///     Tests whether a file exists and starts with the PDF signature.
    /// </summary>
    /// <param name="scope">The scope through which the file is read.</param>
    /// <param name="path">The path of the file.</param>
    /// <returns><see langword="true"/> when the file starts with <c>%PDF-</c>.</returns>
    private static bool StartsWithPdfSignature(Scope scope, string path)
    {
        if (!scope.FileExists(path))
        {
            return false;
        }

        using var file = scope.OpenRead(path);
        Span<byte> header = stackalloc byte[5];
        return file.Stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length
               && header.SequenceEqual("%PDF-"u8);
    }

    /// <summary>
    ///     Records the outcome of a test from its failure text.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="test">The test result to update.</param>
    /// <param name="testName">The name of the test for output.</param>
    /// <param name="failure">The reason for the failure, or <see langword="null"/> when the test passed.</param>
    private static void RecordOutcome(Context context, DemaConsulting.TestResults.TestResult test, string testName, string? failure)
    {
        if (failure is null)
        {
            test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
            context.WriteLine($"✓ {testName} - Passed");
        }
        else
        {
            test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
            test.ErrorMessage = failure;
            context.WriteError($"✗ {testName} - Failed: {failure}");
        }
    }

    /// <summary>
    ///     Writes test results to a file in TRX or JUnit format.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results to write.</param>
    private static void WriteResultsFile(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        if (context.ResultsFile == null)
        {
            return;
        }

        try
        {
            var extension = Path.GetExtension(context.ResultsFile).ToLowerInvariant();
            string content;

            if (extension == ".trx")
            {
                content = TrxSerializer.Serialize(testResults);
            }
            else if (extension == ".xml")
            {
                // Assume JUnit format for .xml extension
                content = JUnitSerializer.Serialize(testResults);
            }
            else
            {
                context.WriteError($"Error: Unsupported results file format '{extension}'. Use .trx or .xml extension.");
                return;
            }

            // The results file is staged beside its path and replaces whatever is there only when the path is not a file that
            // the command line names, the output, the log, or a file that the run read; the folder is created when missing
            var collision = context.FindPreflightConflict(context.ResultsFile, Context.OutputTarget.Results);
            if (collision is not null)
            {
                context.WriteError($"Error: Failed to write results file: the file {collision}");
                return;
            }

            if (context.WriteOutputFile(context.Host, context.ResultsFile, new UTF8Encoding(false).GetBytes(content)))
            {
                context.WriteLine($"Results written to {context.ResultsFile}");
            }
        }
        // Only the exceptions that the scope and the write document are reported as an 'Error:' line with exit code 1:
        // IOException, UnauthorizedAccessException (including a path that the scope refuses), NotSupportedException,
        // and ArgumentException (a malformed path, such as one with a NUL character). Anything else is a defect of the
        // tool and must reach Program.Main, which reports it as an unexpected error and re-throws it.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException)
        {
            context.WriteError($"Error: Failed to write results file: {ex.Message}");
        }
    }

    /// <summary>
    ///     Creates a new test result object with common properties.
    /// </summary>
    /// <param name="testName">The name of the test.</param>
    /// <returns>A new test result object.</returns>
    private static DemaConsulting.TestResults.TestResult CreateTestResult(string testName)
    {
        return new DemaConsulting.TestResults.TestResult
        {
            Name = testName,
            ClassName = "Validation",
            CodeBase = "PrintMark"
        };
    }

    /// <summary>
    ///     Finalizes a test result by setting its duration and adding it to the collection.
    /// </summary>
    /// <param name="test">The test result to finalize.</param>
    /// <param name="startTime">The start time of the test.</param>
    /// <param name="testResults">The test results collection to add to.</param>
    private static void FinalizeTestResult(
        DemaConsulting.TestResults.TestResult test,
        DateTime startTime,
        DemaConsulting.TestResults.TestResults testResults)
    {
        test.Duration = DateTime.UtcNow - startTime;
        testResults.Results.Add(test);
    }

    /// <summary>
    ///     Handles test exceptions by setting failure information and logging the error.
    /// </summary>
    /// <param name="test">The test result to update.</param>
    /// <param name="context">The context for output.</param>
    /// <param name="testName">The name of the test for error messages.</param>
    /// <param name="ex">The exception that occurred.</param>
    private static void HandleTestException(
        DemaConsulting.TestResults.TestResult test,
        Context context,
        string testName,
        Exception ex)
    {
        test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
        test.ErrorMessage = $"Exception: {ex.Message}";
        context.WriteError($"✗ {testName} - FAILED: {ex.Message}");
    }
}
