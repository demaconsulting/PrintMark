// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the conditions:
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
using DemaConsulting.PrintMark.Tool.SelfTest;

namespace DemaConsulting.PrintMark.Tool.Tests.SelfTest;

/// <summary>
///     Subsystem tests for the SelfTest subsystem covering Validation workflows.
/// </summary>
[Collection("Sequential")]
public class SelfTestSubsystemTests
{
    /// <summary>
    ///     Test that self-test subsystem can run validation workflow without result files.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_NoResultFiles_CompletesSuccessfully()
    {
        // Arrange: command line arguments for validation in silent mode, with a log file that captures the report
        using var folder = ScratchDirectory.Create("printmark_test_");
        var logFile = folder.PathOf("validation.log");
        var args = new[] { "--validate", "--silent", "--log", logFile };

        // Act: create context and run validation
        int exitCode;
        using (var context = Context.Create(args))
        {
            Validation.Run(context);
            exitCode = context.ExitCode;
        }

        // Assert: the suite executed (all four tests reported as passed, with totals) and the run succeeded
        Assert.Equal(0, exitCode);
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("Total Tests: 4", logContent);
        Assert.Contains("Passed: 4", logContent);
        Assert.Contains("Failed: 0", logContent);
        Assert.Contains("✓ PrintMark_VersionDisplay - Passed", logContent);
        Assert.Contains("✓ PrintMark_HelpDisplay - Passed", logContent);
        Assert.Contains("✓ PrintMark_CompileSample - Passed", logContent);
        Assert.Contains("✓ PrintMark_DeterministicOutput - Passed", logContent);
    }

    /// <summary>
    ///     Test that a failing self-test is reported by name with its reason, counted in the summary, recorded as failed in
    ///     the results file, and leads to exit code 1, through the whole subsystem path (context, validation, results).
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_SelfTestFails_ReportedRecordedAndExitOne()
    {
        // Arrange: an invalid SOURCE_DATE_EPOCH makes the compilations of the sample fail
        using var folder = ScratchDirectory.Create("printmark_test_");
        var logFile = folder.PathOf("validation.log");
        var junitFile = folder.PathOf("validation.xml");
        var original = Environment.GetEnvironmentVariable(CompileCommand.SourceDateEpochVariable);
        int exitCode;
        try
        {
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, "not a date");

            // Act
            using var context = Context.Create(["--validate", "--silent", "--log", logFile, "--results", junitFile]);
            Validation.Run(context);
            exitCode = context.ExitCode;
        }
        finally
        {
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, original);
        }

        // Assert: exit code 1, the failures by name with the reason, the other tests still ran, and the results record them
        Assert.Equal(1, exitCode);
        var log = File.ReadAllText(logFile);
        Assert.Contains("✗ PrintMark_CompileSample - Failed: Exit code 1", log);
        Assert.Contains("✓ PrintMark_VersionDisplay - Passed", log);
        Assert.Contains("Failed: 2", log);
        Assert.Contains("<failure", File.ReadAllText(junitFile));
    }

    /// <summary>
    ///     Test that self-test subsystem can run validation workflow with TRX result file.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_WithTrxFile_GeneratesResults()
    {
        // Arrange: temporary TRX file path and validation command with results output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var trxFile = scratch.PathOf("file.trx");
        var args = new[] { "--validate", "--silent", "--results", trxFile };

        // Act: create context and run validation with TRX output
        using var context = Context.Create(args);
        Validation.Run(context);

        // Assert: validation completes and generates TRX file with standard format
        Assert.True(context.Validate, "Context should have validate flag set");
        Assert.Equal(0, context.ExitCode);
        Assert.True(File.Exists(trxFile), "TRX file should be generated");
        var trxContent = File.ReadAllText(trxFile);
        Assert.Contains("<TestRun", trxContent);
    }

    /// <summary>
    ///     Test that self-test subsystem can run validation workflow with JUnit result file.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_WithJUnitFile_GeneratesResults()
    {
        // Arrange: temporary JUnit XML file path and validation command with results output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var junitFile = scratch.PathOf("file.xml");
        var args = new[] { "--validate", "--silent", "--results", junitFile };

        // Act: create context and run validation with JUnit XML output
        using var context = Context.Create(args);
        Validation.Run(context);

        // Assert: validation completes and generates JUnit XML file with standard format
        Assert.True(context.Validate, "Context should have validate flag set");
        Assert.Equal(0, context.ExitCode);
        Assert.True(File.Exists(junitFile), "JUnit file should be generated");
        var junitContent = File.ReadAllText(junitFile);
        Assert.Contains("<testsuites", junitContent);
    }

    /// <summary>
    ///     Test that self-test subsystem can run validation workflow with both result file formats.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_WithBothResultFiles_GeneratesBothResults()
    {
        // Arrange: setup validation arguments for both TRX and JUnit result file outputs
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var trxFile = scratch.PathOf("file.trx");
        var junitFile = scratch.PathOf("file.xml");
        var trxArgs = new[] { "--validate", "--silent", "--results", trxFile };
        var junitArgs = new[] { "--validate", "--silent", "--results", junitFile };

        // Act: run validation with TRX output
        using (var trxContext = Context.Create(trxArgs))
        {
            Validation.Run(trxContext);

            // Assert: verify validation completed and TRX result file was generated with standard format
            Assert.True(trxContext.Validate, "Context should have validate flag set for TRX run");
            Assert.Equal(0, trxContext.ExitCode);
            Assert.True(File.Exists(trxFile), "TRX file should be generated");
            var trxContent = File.ReadAllText(trxFile);
            Assert.Contains("<TestRun", trxContent);
        }

        // Act: run validation with JUnit XML output
        using (var junitContext = Context.Create(junitArgs))
        {
            Validation.Run(junitContext);

            // Assert: verify validation completed and JUnit XML result file was generated with standard format
            Assert.True(junitContext.Validate, "Context should have validate flag set for JUnit run");
            Assert.Equal(0, junitContext.ExitCode);
            Assert.True(File.Exists(junitFile), "JUnit file should be generated");
            var junitContent = File.ReadAllText(junitFile);
            Assert.Contains("<testsuites", junitContent);
        }
    }

    /// <summary>
    ///     Test that self-test subsystem with unsupported results extension emits an error and does not create the file.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_WithUnsupportedExtension_EmitsErrorAndNoFile()
    {
        // Arrange: unsupported results file extension; capture stderr for error message assertion
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var badFile = scratch.PathOf("file.bad");
        var args = new[] { "--validate", "--results", badFile };
        var originalError = Console.Error;

        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: create context and run validation with unsupported extension
            using var context = Context.Create(args);
            Validation.Run(context);

            // Assert: error is reported, message identifies the format, and no file is created
            Assert.Equal(1, context.ExitCode);
            Assert.False(File.Exists(badFile), "No file should be created for unsupported extension");
            Assert.Contains(".bad", errWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);

            // Cleanup
            if (File.Exists(badFile))
            {
                File.Delete(badFile);
            }
        }
    }

    /// <summary>
    ///     Test that the validation workflow runs the compile-sample test and writes it to the results file.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_CompileSampleTest_ReportedInResults()
    {
        // Arrange: a results file in a folder of its own
        using var folder = ScratchDirectory.Create("printmark_test_");
        var trxFile = folder.PathOf("results.trx");
        var args = new[] { "--validate", "--silent", "--results", trxFile };

        // Act: create context and run validation with TRX output
        using var context = Context.Create(args);
        Validation.Run(context);

        // Assert: the compile-sample test ran, passed, and is in the results file under its name
        Assert.Equal(0, context.ExitCode);
        var trxContent = File.ReadAllText(trxFile);
        Assert.Contains("PrintMark_CompileSample", trxContent);
        Assert.DoesNotContain("outcome=\"Failed\"", trxContent);
    }

    /// <summary>
    ///     Test that the validation workflow runs the deterministic-output test and writes it to the results file.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_DeterministicOutputTest_ReportedInResults()
    {
        // Arrange: a results file in a folder of its own
        using var folder = ScratchDirectory.Create("printmark_test_");
        var trxFile = folder.PathOf("results.trx");
        var args = new[] { "--validate", "--silent", "--results", trxFile };

        // Act: create context and run validation with TRX output
        using var context = Context.Create(args);
        Validation.Run(context);

        // Assert: the determinism test ran, passed, and is in the results file under its name
        Assert.Equal(0, context.ExitCode);
        var trxContent = File.ReadAllText(trxFile);
        Assert.Contains("PrintMark_DeterministicOutput", trxContent);
        Assert.DoesNotContain("outcome=\"Failed\"", trxContent);
    }

    /// <summary>
    ///     Test that the validation workflow reports an error and exit code 1 when the results folder cannot be
    ///     created, and writes no results file.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_ResultsFolderBlockedByFile_EmitsErrorAndNoFile()
    {
        // Arrange: a file that stands where the folder of the results file must be, and a log to capture errors
        using var folder = ScratchDirectory.Create("printmark_test_");
        var blockingFile = folder.WriteText("blocker.txt", "not a folder");
        var trxFile = Path.Join(blockingFile, "results.trx");
        var logFile = folder.PathOf("validation.log");
        var args = new[] { "--validate", "--silent", "--log", logFile, "--results", trxFile };

        // Act: create context and run validation with the results file below the blocking file
        int exitCode;
        using (var context = Context.Create(args))
        {
            Validation.Run(context);
            exitCode = context.ExitCode;
        }

        // Assert: exit code 1, the error is reported, no results file exists, and the blocking file is untouched
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
        Assert.False(File.Exists(trxFile), "No results file should be written");
        Assert.Equal("not a folder", File.ReadAllText(blockingFile));
    }

    /// <summary>
    ///     Test that the validation workflow refuses a results file that is an input file of the run, writes no
    ///     results, and leaves that file unchanged.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_ResultsIsInputFile_EmitsErrorAndKeepsInput()
    {
        // Arrange: an input file that has the name of a results file, and a log to capture errors
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("results.trx", "<keep/>");
        var logFile = folder.PathOf("validation.log");
        var args = new[] { "--validate", "--silent", "--log", logFile, input, "--results", input };

        // Act: create context and run validation
        int exitCode;
        using (var context = Context.Create(args))
        {
            Validation.Run(context);
            exitCode = context.ExitCode;
        }

        // Assert: exit code 1, the error is reported, and the input is untouched
        Assert.Equal(1, exitCode);
        Assert.Contains("the file is also an input file", File.ReadAllText(logFile));
        Assert.Equal("<keep/>", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that the validation workflow refuses a results file that is a theme file of the run, writes no
    ///     results, and leaves that file unchanged.
    /// </summary>
    [Fact]
    public void SelfTestSubsystem_ValidationWorkflow_ResultsIsThemeFile_EmitsErrorAndKeepsTheme()
    {
        // Arrange: a theme file that has the name of a results file, and a log to capture errors
        using var folder = ScratchDirectory.Create("printmark_test_");
        var theme = folder.WriteText("results.trx", "printmark-theme: 1\n");
        var logFile = folder.PathOf("validation.log");
        var args = new[] { "--validate", "--silent", "--log", logFile, "--theme", theme, "--results", theme };

        // Act: create context and run validation
        int exitCode;
        using (var context = Context.Create(args))
        {
            Validation.Run(context);
            exitCode = context.ExitCode;
        }

        // Assert: exit code 1, the error is reported, and the theme is untouched
        Assert.Equal(1, exitCode);
        Assert.Contains("the file is also an input file named on the command line", File.ReadAllText(logFile));
        Assert.Equal("printmark-theme: 1\n", File.ReadAllText(theme));
    }
}
