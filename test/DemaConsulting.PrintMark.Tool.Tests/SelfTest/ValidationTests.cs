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
using DemaConsulting.PrintMark.Tool.SelfTest;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     Unit tests for the Validation class.
/// </summary>
[Collection("Sequential")]
public class ValidationTests
{
    /// <summary>
    ///     Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange: setup test conditions
        // No setup required — null is the input under test.

        // Act & Assert: invoke Run with null context and verify ArgumentNullException is thrown
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    ///     Test that Run prints a summary containing total, passed, and failed counts.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PrintsSummary()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation with silent context and log file
                Validation.Run(context);
            }

            // Assert: verify summary lines are written to log file
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Total Tests: 4", logContent);
            Assert.Contains("Passed: 4", logContent);
            Assert.Contains("Failed: 0", logContent);
            Assert.Contains("✓ PrintMark_VersionDisplay - Passed", logContent);
            Assert.Contains("✓ PrintMark_HelpDisplay - Passed", logContent);
            Assert.Contains("✓ PrintMark_CompileSample - Passed", logContent);
            Assert.Contains("✓ PrintMark_DeterministicOutput - Passed", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the compile-sample self-test passes and is reported by name.
    /// </summary>
    [Fact]
    public void Validation_Run_CompileSampleTest_PassesAndIsReported()
    {
        // Arrange: a silent context with a log file that captures the report
        var logFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation
                Validation.Run(context);
            }

            // Assert: the compile test is reported as passed, on a line of its own
            var logLines = File.ReadAllLines(logFile);
            Assert.Contains("✓ PrintMark_CompileSample - Passed", logLines);
            Assert.DoesNotContain(logLines, line => line.StartsWith("✗", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the deterministic-output self-test passes and is reported by name.
    /// </summary>
    [Fact]
    public void Validation_Run_DeterministicOutputTest_PassesAndIsReported()
    {
        // Arrange: a silent context with a log file that captures the report
        var logFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation
                Validation.Run(context);
            }

            // Assert: the determinism test is reported as passed, on a line of its own
            var logLines = File.ReadAllLines(logFile);
            Assert.Contains("✓ PrintMark_DeterministicOutput - Passed", logLines);
            Assert.DoesNotContain(logLines, line => line.StartsWith("✗", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that every row of the validation information table has the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllRowsHaveSameWidth()
    {
        // Arrange: setup unique log file path to capture silent context output
        var logFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation, which writes the information table
                Validation.Run(context);
            }

            // Assert: the header, separator, and all five value rows have one width
            var rows = File.ReadAllLines(logFile).Where(line => line.StartsWith('|')).ToList();
            Assert.Equal(7, rows.Count);
            Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
            Assert.Contains(rows, row => row.StartsWith("| Time Stamp", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the information table keeps one width when a name or value is longer than its
    ///     column minimum.
    /// </summary>
    [Fact]
    public void Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth()
    {
        // Arrange: one name longer than the 19-character minimum and one value longer than 50
        (string Name, string Value)[] rows =
        [
            ("Short", "value"),
            ("A Name Longer Than The Column", new string('x', 80))
        ];

        // Act: format the table
        var lines = Validation.FormatInformationTable(rows);

        // Assert: header, separator, and both rows share one width, wide enough for the long entries
        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Equal(lines[0].Length, line.Length));
        Assert.StartsWith("| Information ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("| :", lines[1], StringComparison.Ordinal);
        Assert.Contains("| A Name Longer Than The Column |", lines[3], StringComparison.Ordinal);
        Assert.Contains(new string('x', 80), lines[3], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that Run exits with code zero when all self-validation tests pass.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_ExitCodeIsZero()
    {
        // Arrange: create silent context for validation run
        using var context = Context.Create(["--silent"]);

        // Act: run validation with silent context
        Validation.Run(context);

        // Assert: verify exit code is zero indicating successful validation
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run writes a valid TRX file when the results path ends with .trx.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesTrxFile()
    {
        // Arrange: setup TRX file path for test results output
        var trxFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act: run validation with TRX results output
            Validation.Run(context);

            // Assert: verify TRX file is created and its XML root element is TestRun
            Assert.True(File.Exists(trxFile));
            var document = System.Xml.Linq.XDocument.Load(trxFile);
            Assert.Equal("TestRun", document.Root?.Name.LocalName);
        }
        finally
        {
            if (File.Exists(trxFile))
            {
                File.Delete(trxFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes the results file into a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileInMissingFolder_WritesFile()
    {
        // Arrange: a TRX path below a folder that does not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}");
        var trxFile = Path.Join(rootDir, "results", "validation.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act: run validation with the results file in the missing folder
            Validation.Run(context);

            // Assert: the folder and the TRX file were created with a TestRun root, and no error was reported
            Assert.Equal("TestRun", System.Xml.Linq.XDocument.Load(trxFile).Root?.Name.LocalName);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that Run reports an error and sets exit code 1 when the results folder cannot be created.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be, and a log to capture errors
        var blockingFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.txt");
        var logFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            var trxFile = Path.Join(blockingFile, "validation.trx");
            using (var context = Context.Create(["--silent", "--log", logFile, "--results", trxFile]))
            {
                // Act: run validation with the results file below the blocking file
                Validation.Run(context);

                // Assert: the error sets exit code 1
                Assert.Equal(1, context.ExitCode);
            }

            // Assert: the error is reported in the usual form
            Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
        }
        finally
        {
            File.Delete(blockingFile);
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes a valid JUnit XML file when the results path ends with .xml.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesXmlFile()
    {
        // Arrange: setup XML file path for JUnit results output
        var xmlFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.xml");
        try
        {
            using var context = Context.Create(["--silent", "--results", xmlFile]);

            // Act: run validation with XML results output  
            Validation.Run(context);

            // Assert: verify XML file is created and its XML root element is testsuites (JUnit format)
            Assert.True(File.Exists(xmlFile));
            var document = System.Xml.Linq.XDocument.Load(xmlFile);
            Assert.Equal("testsuites", document.Root?.Name.LocalName);
        }
        finally
        {
            if (File.Exists(xmlFile))
            {
                File.Delete(xmlFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run does not write a results file when the extension is unsupported.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile()
    {
        // Arrange: setup unsupported file extension and log file to capture error output
        var jsonFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.json");
        var logFile = Path.Join(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--results", jsonFile, "--log", logFile]))
            {
                // Act: run validation with unsupported results file extension
                Validation.Run(context);

                // Assert context state while still valid: no results file and non-zero exit code
                Assert.False(File.Exists(jsonFile));
                Assert.Equal(1, context.ExitCode);
            }

            // Assert log content after disposal to ensure the log writer has been closed and flushed
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Unsupported results file format", logContent);
        }
        finally
        {
            if (File.Exists(jsonFile))
            {
                File.Delete(jsonFile);
            }

            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }
}

