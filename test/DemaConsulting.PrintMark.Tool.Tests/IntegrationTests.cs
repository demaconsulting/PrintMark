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

using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PrintMark.Tool.Cli;
using DemaConsulting.PrintMark.Tool.Tests.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level integration tests that run the PrintMark tool application via dotnet.
/// </summary>
[Collection("Sequential")]
public class IntegrationTests
{
    private readonly string _dllPath;

    /// <summary>
    ///     Initialize test by locating the PrintMark tool DLL.
    /// </summary>
    public IntegrationTests()
    {
        // The DLL should be in the same directory as the test assembly
        // because the test project references the main project
        var baseDir = AppContext.BaseDirectory;
        _dllPath = Path.Join(baseDir, "DemaConsulting.PrintMark.Tool.dll");

        Assert.True(File.Exists(_dllPath), $"Could not find PrintMark tool DLL at {_dllPath}");
    }

    /// <summary>
    ///     Test that version flag outputs version information.
    /// </summary>
    [Fact]
    public void PrintMarkTool_VersionFlag_Provided_OutputsVersion()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with version flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--version");

        // Assert: version string is printed; no banner or errors
        Assert.Equal(0, exitCode);
        Assert.Matches(@"\d+\.\d+\.\d+", output);
        Assert.DoesNotContain("Error", output);
        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that help flag outputs usage information.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpFlag_Provided_OutputsUsageInformation()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with help flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--help");

        // Assert: usage text contains required sections and key flags
        Assert.Equal(0, exitCode);
        Assert.Contains("Usage: printmark <input.md>... --output <file.pdf> [options]", output);
        Assert.Contains("Compile options:", output);
        Assert.Contains("General options:", output);
        Assert.Contains("--output", output);
        Assert.Contains("--version", output);
        Assert.Contains("--help", output);
    }

    /// <summary>
    ///     Test that no arguments displays the tool banner and reports the missing input files as an error.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NoArguments_Invoked_ReportsMissingInputAndReturnsOne()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with no arguments
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath);

        // Assert: banner is displayed, the missing input is reported, and the exit code is 1
        Assert.Equal(1, exitCode);
        Assert.Contains("PrintMark version", output);
        Assert.Contains("Copyright (c) DEMA Consulting", output);
        Assert.Contains("Error: No input files. Usage: printmark <input.md>... --output <file.pdf>", output);
    }

    /// <summary>
    ///     Test that validate flag runs self-validation and outputs summary.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateFlag_Provided_RunsValidation()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with validate flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate");

        // Assert: validation summary is present; exit code is success
        Assert.Equal(0, exitCode);
        Assert.Contains("Total Tests:", output);
        Assert.Contains("Passed:", output);
    }

    /// <summary>
    ///     Test that validate with --results flag generates a TRX file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile()
    {
        // Arrange: temporary TRX results file path
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: run validation with TRX results output
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: results file is created with valid TRX structure
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var trxContent = File.ReadAllText(resultsFile);
            Assert.Contains("<TestRun", trxContent);
            Assert.Contains("</TestRun>", trxContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with --result (legacy alias) flag generates a results file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultAlias_LegacyFlag_WritesResultsFile()
    {
        // Arrange: temporary TRX results file path; use legacy --result alias
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: run validation with legacy --result alias
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--result",
                resultsFile);

            // Assert: results file is created; exit code is success
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created for legacy --result alias");
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with an unsupported results extension returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero()
    {
        // Arrange: unsupported results file extension triggers WriteError → ExitCode 1
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.bad");

        try
        {
            // Act: run validation with unsupported extension
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: exit code 1 indicates the error path was triggered
            Assert.Equal(1, exitCode);
            Assert.False(File.Exists(resultsFile), "No file should be created for unsupported extension");
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that silent flag suppresses output.
    /// </summary>
    [Fact]
    public void PrintMarkTool_SilentFlag_Provided_SuppressesOutput()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with --version and --silent to produce deterministic silent output
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--version",
            "--silent");

        // Assert: no console output in silent mode
        Assert.Equal(0, exitCode);
        Assert.True(string.IsNullOrWhiteSpace(output), $"Expected no output in silent mode but got: {output}");
    }

    /// <summary>
    ///     Test that log flag writes output to a file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogFlag_Provided_WritesOutputToFile()
    {
        // Arrange: temporary log file path
        var logFile = Path.GetTempFileName();

        try
        {
            // Act: run the tool with the help flag (which prints the banner) and the log flag
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--help",
                "--log",
                logFile);

            // Assert: log file is created and contains tool output; console output matches
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(logFile), "Log file was not created");

            var logContent = File.ReadAllText(logFile);
            Assert.Contains("PrintMark version", logContent);
            Assert.Contains("PrintMark version", output);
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
    ///     Test that validate with --results flag generates a JUnit XML file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile()
    {
        // Arrange: temporary XML results file path
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.xml");

        try
        {
            // Act: run validation with JUnit XML results output
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: results file is created with valid JUnit structure
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var xmlContent = File.ReadAllText(resultsFile);
            Assert.Contains("<testsuites", xmlContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that an unknown argument causes an error message and non-zero exit code.
    /// </summary>
    [Fact]
    public void PrintMarkTool_UnknownArgument_Provided_ReturnsError()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with an unknown argument
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--unknown");

        // Assert: exit code 1 and error message naming the unrecognized flag
        Assert.Equal(1, exitCode);
        Assert.Contains("Error", output);
        Assert.Contains("--unknown", output);
    }

    /// <summary>
    ///     Test that --log and --results write into folders that do not exist yet, creating them.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputFiles_MissingFolder_CreatesFolders()
    {
        // Arrange: log and results paths below folders that do not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        var logFile = Path.Join(rootDir, "logs", "tool.log");
        var resultsFile = Path.Join(rootDir, "results", "validation.trx");

        try
        {
            // Act: run validation with both output files in missing folders
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--log",
                logFile,
                "--results",
                resultsFile);

            // Assert: success, and both files were written into the new folders
            Assert.Equal(0, exitCode);
            Assert.Contains("Total Tests:", File.ReadAllText(logFile));
            Assert.Contains("<TestRun", File.ReadAllText(resultsFile));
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
    ///     Test that a log folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the log file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");

        try
        {
            // Act: run the tool with a log file inside the blocking file
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--log",
                Path.Join(blockingFile, "tool.log"));

            // Assert: a single error line and exit code 1, not a crash
            Assert.Equal(1, exitCode);
            Assert.StartsWith("Error: Failed to open log file", output.Trim());
            Assert.DoesNotContain("Unexpected error", output);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that a results folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");

        try
        {
            // Act: run validation with the results file inside the blocking file
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                Path.Join(blockingFile, "validation.trx"));

            // Assert: the tests ran, the write failure is an error line, and the exit code is 1, not a crash
            Assert.Equal(1, exitCode);
            Assert.Contains("Total Tests:", output);
            Assert.Contains("Error: Failed to write results file:", output);
            Assert.DoesNotContain("Unexpected error", output);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that an option of the tool given as the --log value is a missing-value error, not a file name.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogFlag_FollowedByOption_ReportsMissingValue()
    {
        // Arrange: an empty working folder, so a stray file named '--silent' would be visible
        var workDir = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(workDir);

        try
        {
            // Act: run the tool with another option where the log file name belongs
            var exitCode = Runner.RunInDirectory(
                out var output,
                workDir,
                "dotnet",
                _dllPath,
                "--log",
                "--silent");

            // Assert: exit code 1, the plain missing-value message, and no file created
            Assert.Equal(1, exitCode);
            Assert.Equal("Error: --log requires a filename argument", output.Trim());
            Assert.Empty(Directory.GetFileSystemEntries(workDir));
        }
        finally
        {
            Directory.Delete(workDir, true);
        }
    }

    /// <summary>
    ///     Test that validate with depth flag outputs headings at the specified depth.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run validation with heading depth 3
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate",
            "--depth",
            "3");

        // Assert: output contains level-3 markdown headings
        Assert.Equal(0, exitCode);
        Assert.Contains("###", output);
    }

    /// <summary>
    ///     Test that a --depth outside 1 to 6 is an error with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_DepthOption_OutOfRange_ReportsErrorAndReturnsOne()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run validation with a depth of 7, and with a depth of 0
        var highExit = Runner.Run(out var highOutput, "dotnet", _dllPath, "--validate", "--depth", "7");
        var lowExit = Runner.Run(out var lowOutput, "dotnet", _dllPath, "--validate", "--depth", "0");

        // Assert: both are errors that name the option and the range, before any test runs
        Assert.Equal(1, highExit);
        Assert.Equal(1, lowExit);
        Assert.Contains("Error: --depth requires an integer between 1 and 6", highOutput);
        Assert.Contains("Error: --depth requires an integer between 1 and 6", lowOutput);
        Assert.DoesNotContain("Total Tests:", highOutput + lowOutput);
    }

    /// <summary>
    ///     Test that the help verb lists the help topics.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpTopics_HelpVerb_ListsTopics()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with the help verb
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help");

        // Assert: every topic is listed under the index header, without the banner
        Assert.Equal(0, exitCode);
        HelpCommandTests.AssertIndexListsRootTopics(output);

        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that an unknown help topic returns the failure exit code of the tool.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpTopics_UnknownTopic_ReturnsOne()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for a topic that does not exist
        var exitCode = Runner.RunSeparately(
            out var stdout,
            out var stderr,
            null,
            "dotnet",
            _dllPath,
            "help",
            "no-such-topic");

        // Assert: exit code 1, like every other failure, and a message on standard error that names the topic
        Assert.Equal(1, exitCode);
        Assert.Contains("no-such-topic", stderr);
        Assert.DoesNotContain("no-such-topic", stdout);
    }

    /// <summary>
    ///     Test that <c>help --search</c> finds the cards that match the words.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpSearch_Words_ListsMatchingTopics()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: search for a word that only the command-line card holds
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "help", "--search", "silent");

        // Assert: the card is listed, and there is no banner
        Assert.Equal(0, exitCode);
        Assert.Contains("command-line", output);
        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that <c>help &lt;topic&gt; --example</c> prints one worked example of the topic.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpExample_NamedExample_PrintsTheExample()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for the 'compile' example of the command-line card
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "help", "command-line", "--example", "compile");

        // Assert: the command of the example is printed
        Assert.Equal(0, exitCode);
        Assert.Contains("printmark guide.md --output guide.pdf", output);
    }

    /// <summary>
    ///     Test that <c>help --json</c> prints the topic index as one JSON document.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpJson_Index_PrintsJsonDocument()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for the index as JSON
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "help", "--json");

        // Assert: one JSON document that names the tool and lists the topics
        Assert.Equal(0, exitCode);
        using var document = System.Text.Json.JsonDocument.Parse(output);
        Assert.Equal("printmark", document.RootElement.GetProperty("tool").GetString());
        var ids = document.RootElement.GetProperty("cards").EnumerateArray().Select(card => card.GetProperty("id").GetString());
        Assert.Equal(HelpCommand.RootCardIds, ids);
    }

    /// <summary>
    ///     Test that every command example in the help cards gives the result that its card states.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults()
    {
        // Arrange: the catalog the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: run every command example against the built tool in the runner's scratch folder; the runner
        // compares the exit codes and the 'expect' fragments. The cards name Markdown input files that they do
        // not show, so each Markdown file that an example names and that does not exist yet is created with a
        // small sample document in invocation.WorkingDirectory first.
        var report = HelpExampleRunner.Run(catalog, invocation =>
        {
            foreach (var argument in invocation.Arguments.Where(a => a.EndsWith(".md", StringComparison.Ordinal)))
            {
                var path = Path.Join(invocation.WorkingDirectory, argument);
                if (!File.Exists(path))
                {
                    File.WriteAllText(path, $"# {argument}{Environment.NewLine}{Environment.NewLine}Sample text.{Environment.NewLine}");
                }
            }

            var exitCode = Runner.RunInDirectory(
                out var output,
                invocation.WorkingDirectory,
                "dotnet",
                [_dllPath, .. invocation.Arguments]);
            return new HelpExampleOutcome(exitCode, output);
        });

        // Assert: the cards hold command examples, and every one gave the result its card states
        Assert.True(report.CommandsRun > 0, "The help cards contain no command examples.");
        report.AssertSucceeded();
    }

    /// <summary>
    ///     Runs a function with the <c>SOURCE_DATE_EPOCH</c> environment variable set, restoring it afterwards;
    ///     processes that the function starts inherit the value.
    /// </summary>
    /// <param name="value">The value of the variable, or <see langword="null"/> to remove it.</param>
    /// <param name="action">The function to run.</param>
    private static void WithSourceDateEpoch(string? value, Action action)
    {
        var original = Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH");
        try
        {
            Environment.SetEnvironmentVariable("SOURCE_DATE_EPOCH", value);
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SOURCE_DATE_EPOCH", original);
        }
    }

    /// <summary>
    ///     Test that a Markdown file given on the command line becomes a PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CompileFile_Provided_WritesPdf()
    {
        // Arrange: a Markdown file and an output path
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.Combine("guide.pdf");

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "--output", output);

        // Assert: success, the file is reported, and a reader finds a one-page PDF file with the text
        Assert.Equal(0, exitCode);
        Assert.Contains($"Wrote {output} (1 page)", console);
        Assert.True(PdfFile.HasPdfSignature(output));
        using var document = PdfFile.Open(output);
        Assert.Equal(1, document.PageCount);
        Assert.Contains("Hello world.", PdfFile.AllText(document));
    }

    /// <summary>
    ///     Test that several Markdown files become one PDF file, in the order of the command line.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CompileSeveralFiles_Provided_JoinsInOrder()
    {
        // Arrange: two Markdown files
        using var folder = new TestFolder();
        var first = folder.Write("one.md", "First part.\n");
        var second = folder.Write("two.md", "Second part.\n");
        var output = folder.Combine("both.pdf");

        // Act: run the tool with the files in reverse order of their names
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, second, first, "-o", output);

        // Assert: both texts are in the file, the second file first
        Assert.Equal(0, exitCode);
        using var document = PdfFile.Open(output);
        var text = PdfFile.AllText(document);
        var secondIndex = text.IndexOf("Second part.", StringComparison.Ordinal);
        var firstIndex = text.IndexOf("First part.", StringComparison.Ordinal);
        Assert.True(secondIndex >= 0 && firstIndex > secondIndex, "The text of the second file must come first.");
    }

    /// <summary>
    ///     Test that --title sets the title of the PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_TitleOption_Provided_SetsPdfTitle()
    {
        // Arrange: a Markdown file whose first heading differs from the title option
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Heading\n\nText.\n");
        var titled = folder.Combine("titled.pdf");
        var untitled = folder.Combine("untitled.pdf");

        // Act: run the tool with and without --title
        var titledExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", titled, "--title", "The Title");
        var untitledExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", untitled);

        // Assert: the option wins; without it the title is the first heading
        Assert.Equal(0, titledExit);
        Assert.Equal(0, untitledExit);
        using var titledDocument = PdfFile.Open(titled);
        using var untitledDocument = PdfFile.Open(untitled);
        Assert.Equal("The Title", titledDocument.Info.Title);
        Assert.Equal("Heading", untitledDocument.Info.Title);
    }

    /// <summary>
    ///     Test that --page-size a4 gives A4 pages.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PageSizeOption_A4_WritesA4Pages()
    {
        // Arrange: a Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine("a4.pdf");

        // Act: run the tool with A4 pages
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, input, "-o", output, "--page-size", "a4");

        // Assert: the page is A4, 595 x 842 points
        Assert.Equal(0, exitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal(595.28, document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(841.89, document.Pages[0].MediaBox.Height, 0.01);
    }

    /// <summary>
    ///     Test that the default page size is US Letter.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PageSizeOption_Default_WritesLetterPages()
    {
        // Arrange: a Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine("letter.pdf");

        // Act: run the tool without a page size
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, input, "-o", output);

        // Assert: the page is US Letter, 612 x 792 points
        Assert.Equal(0, exitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal(612, document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(792, document.Pages[0].MediaBox.Height, 0.01);
    }

    /// <summary>
    ///     Test that --author, --subject, --keywords, and --language are written to the PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MetadataOptions_Provided_WrittenToPdf()
    {
        // Arrange: a Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine("meta.pdf");

        // Act: run the tool with every metadata option
        var exitCode = Runner.Run(
            out _,
            "dotnet",
            _dllPath,
            input,
            "-o", output,
            "--author", "Jane Doe",
            "--subject", "A subject",
            "--keywords", "one,two",
            "--language", "fr-FR");

        // Assert: a reader finds the metadata
        Assert.Equal(0, exitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("Jane Doe", document.Info.Author);
        Assert.Equal("A subject", document.Info.Subject);
        Assert.Equal("one, two", document.Info.Keywords);
        Assert.Equal("fr-FR", document.Language);
    }

    /// <summary>
    ///     Test that --justify changes the lines of the PDF file and does not number the headings.
    /// </summary>
    [Fact]
    public void PrintMarkTool_JustifyOption_Provided_ChangesLinesOnly()
    {
        // Arrange: a document with headings and a paragraph that wraps over several lines
        using var folder = new TestFolder();
        var words = string.Join(' ', Enumerable.Range(0, 150).Select(i => $"word{i}"));
        var input = folder.Write("guide.md", $"# Intro\n\n## Scope\n\n{words}\n");
        var plain = folder.Combine("plain.pdf");
        var justified = folder.Combine("justified.pdf");

        // Act: run the tool without and with --justify only
        var plainExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", plain);
        var justifiedExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", justified, "--justify");

        // Assert: the justification changed the file, and the headings are still not numbered
        Assert.Equal(0, plainExit);
        Assert.Equal(0, justifiedExit);
        Assert.NotEqual(File.ReadAllBytes(plain), File.ReadAllBytes(justified));
        using var justifiedDocument = PdfFile.Open(justified);
        Assert.DoesNotContain("1.1 Scope", PdfFile.AllText(justifiedDocument));
    }

    /// <summary>
    ///     Test that --number-headings numbers the headings.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NumberHeadingsOption_Provided_NumbersHeadings()
    {
        // Arrange: a document with headings of two levels
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Intro\n\n## Scope\n\nText.\n");
        var plain = folder.Combine("plain.pdf");
        var numbered = folder.Combine("numbered.pdf");

        // Act: run the tool without and with --number-headings only
        var plainExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", plain);
        var numberedExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", numbered, "--number-headings");

        // Assert: the headings are numbered only in the second file
        Assert.Equal(0, plainExit);
        Assert.Equal(0, numberedExit);
        using var plainDocument = PdfFile.Open(plain);
        using var numberedDocument = PdfFile.Open(numbered);
        Assert.DoesNotContain("1.1 Scope", PdfFile.AllText(plainDocument));
        Assert.Contains("1 Intro", PdfFile.AllText(numberedDocument));
        Assert.Contains("1.1 Scope", PdfFile.AllText(numberedDocument));
    }

    /// <summary>
    ///     Test that Markdown the compiler cannot render is reported as a warning on standard error, with exit
    ///     code 0 and a PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_UnsupportedMarkdown_Warns_ExitsZeroAndWritesPdf()
    {
        // Arrange: a document with a table
        using var folder = new TestFolder();
        var input = folder.Write("table.md", "# Table\n\n| a | b |\n|---|---|\n| 1 | 2 |\n");
        var output = folder.Combine("table.pdf");

        // Act: run the tool, capturing the two streams apart
        var exitCode = Runner.RunSeparately(out var stdout, out var stderr, null, "dotnet", _dllPath, input, "-o", output);

        // Assert: the warning names file, line, and code on standard error only; the exit code is 0; the file is a PDF file
        Assert.Equal(0, exitCode);
        Assert.Matches(@"Warning: .*table\.md:3: PM0001: ", stderr);
        Assert.DoesNotContain("Warning", stdout);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that a diagnostic prints its severity, file, line, code, and message, and leaves out the file and
    ///     line when it has none.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Diagnostics_WithAndWithoutLocation_PrintsLocationWhenKnown()
    {
        // Arrange: a document with a table (a diagnostic with file and line) and an empty file (one with neither)
        using var folder = new TestFolder();
        var table = folder.Write("table.md", "# Table\n\n| a | b |\n|---|---|\n| 1 | 2 |\n");
        var empty = folder.Write("empty.md", string.Empty);

        // Act: run the tool on each, capturing the two streams apart
        var tableExit = Runner.RunSeparately(out _, out var tableError, null, "dotnet", _dllPath, table, "-o", folder.Combine("table.pdf"));
        var emptyExit = Runner.RunSeparately(out var emptyOutput, out _, null, "dotnet", _dllPath, empty, "-o", folder.Combine("empty.pdf"));

        // Assert: the first has 'Severity: file:line: CODE: message'; the second has 'Severity: CODE: message'
        Assert.Equal(0, tableExit);
        Assert.Equal(0, emptyExit);
        Assert.Matches(@"(?m)^Warning: .*table\.md:3: PM0001: .+$", tableError);
        Assert.Matches(@"(?m)^Info: PM0009: .+$", emptyOutput);
    }

    /// <summary>
    ///     Test that a missing input file is an error on standard error with exit code 1 and no PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MissingInputFile_Provided_ReportsErrorAndReturnsOne()
    {
        // Arrange: the name of a file that does not exist
        using var folder = new TestFolder();
        var missing = folder.Combine("missing.md");
        var output = folder.Combine("out.pdf");

        // Act: run the tool, capturing the two streams apart
        var exitCode = Runner.RunSeparately(out var stdout, out var stderr, null, "dotnet", _dllPath, missing, "-o", output);

        // Assert: the error names the file on standard error only; no PDF file was written
        Assert.Equal(1, exitCode);
        Assert.Contains($"Error: Input file '{missing}' was not found", stderr);
        Assert.DoesNotContain("Error:", stdout);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a compilation that fails after the inputs were read keeps an output file that already exists.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FailedCompile_ExistingOutput_LeavesOutputUntouched()
    {
        // Arrange: an existing output file and an option value that the compiler rejects after reading the input
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine("out.pdf");
        File.WriteAllText(output, "previous content");

        // Act: run the tool with a language that is not a language tag
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", output, "--language", "not a tag");

        // Assert: exit code 1, the previous file is exactly as it was, and no temporary file is left behind
        Assert.Equal(1, exitCode);
        Assert.Contains("Error:", console);
        Assert.Equal("previous content", File.ReadAllText(output));
        Assert.Equal(["guide.md", "out.pdf"], Directory.GetFileSystemEntries(folder.Path).Select(Path.GetFileName).Order().ToArray());
    }

    /// <summary>
    ///     Test that a failure while writing the output reports an error and leaves no temporary file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputCannotBeReplaced_Failure_ReportsErrorAndLeavesNoTemporaryFile()
    {
        // Arrange: an output path that is an existing folder, which no file can replace
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine("out.pdf");
        Directory.CreateDirectory(output);

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", output);

        // Assert: one error line and exit code 1, not a crash; the folder is untouched and no temporary file remains
        Assert.Equal(1, exitCode);
        Assert.Matches(@"(?m)^Error: .+$", console);
        Assert.DoesNotContain("Unexpected error", console);
        Assert.Equal(["guide.md", "out.pdf"], Directory.GetFileSystemEntries(folder.Path).Select(Path.GetFileName).Order().ToArray());
        Assert.Empty(Directory.GetFileSystemEntries(output));
    }

    /// <summary>
    ///     Test that an output file that is also an input file is refused and the input is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputIsInput_Provided_ReportsErrorAndKeepsInput()
    {
        // Arrange: a Markdown file that is also named as the output
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", input);

        // Assert: refused with exit code 1, and the input still holds its Markdown
        Assert.Equal(1, exitCode);
        Assert.Contains("is also an input file", console);
        Assert.Equal("Text.\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that a log file that is an input file is refused and the input is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogIsInput_Provided_ReportsErrorAndKeepsInput()
    {
        // Arrange: a Markdown file that is also named as the log file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", folder.Combine("out.pdf"), "--log", input);

        // Assert: refused with exit code 1, no PDF file, and the input still holds its Markdown
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to open log file", console);
        Assert.Contains("is also an input file", console);
        Assert.Equal("Text.\n", File.ReadAllText(input));
        Assert.False(File.Exists(folder.Combine("out.pdf")));
    }

    /// <summary>
    ///     Test that a log file that is the output file is refused and the output file is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogIsOutput_Provided_ReportsErrorAndKeepsOutput()
    {
        // Arrange: an input file, and an existing output file that is also named as the log file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Write("out.pdf", "previous result");

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", output, "--log", output);

        // Assert: refused with exit code 1, and the output file is as it was
        Assert.Equal(1, exitCode);
        Assert.Contains("is also the output file", console);
        Assert.Equal("previous result", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that --silent hides the error but the exit code is still 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ErrorDiagnostics_Silent_StillReturnsOne()
    {
        // Arrange: the name of a file that does not exist, and a log file
        using var folder = new TestFolder();
        var missing = folder.Combine("missing.md");
        var log = folder.Combine("run.log");

        // Act: run the tool silently
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--silent", "--log", log, missing, "-o", folder.Combine("out.pdf"));

        // Assert: nothing on the console, the error in the log, and exit code 1
        Assert.Equal(1, exitCode);
        Assert.Equal(string.Empty, console);
        Assert.Contains("Error: Input file", File.ReadAllText(log));
    }

    /// <summary>
    ///     Test that SOURCE_DATE_EPOCH sets the creation date of the PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_SourceDateEpoch_Set_WritesCreationDate()
    {
        // Arrange: a Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var dated = folder.Combine("dated.pdf");
        var undated = folder.Combine("undated.pdf");
        int datedExit = -1;
        int undatedExit = -1;

        // Act: run the tool with and without the variable
        WithSourceDateEpoch("1700000000", () => datedExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", dated));
        WithSourceDateEpoch(null, () => undatedExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", undated));

        // Assert: the file has that creation date; without the variable it has none
        Assert.Equal(0, datedExit);
        Assert.Equal(0, undatedExit);
        using var datedDocument = PdfFile.Open(dated);
        using var undatedDocument = PdfFile.Open(undated);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), datedDocument.Info.CreationDate);
        Assert.Null(undatedDocument.Info.CreationDate);
    }

    /// <summary>
    ///     Test that an invalid SOURCE_DATE_EPOCH is an error with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_SourceDateEpoch_Invalid_ReportsErrorAndReturnsOne()
    {
        // Arrange: a Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine("out.pdf");
        var exitCode = -1;
        var console = string.Empty;

        // Act: run the tool with a value that is not a number of seconds
        WithSourceDateEpoch("yesterday", () => exitCode = Runner.Run(out console, "dotnet", _dllPath, input, "-o", output));

        // Assert: the error names the variable and the value; no file was written
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: SOURCE_DATE_EPOCH must be a whole number of seconds since 1970-01-01, from 0 to 253402300799, not 'yesterday'", console);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that compiling the same input twice gives two identical files.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CompileTwice_SameInputs_ProducesIdenticalFiles()
    {
        // Arrange: a document with several kinds of content, and no creation date
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n\nText with **bold** and a [link](https://example.com/).\n\n- one\n- two\n");
        var first = folder.Combine("first.pdf");
        var second = folder.Combine("second.pdf");
        int firstExit = -1;
        int secondExit = -1;

        // Act: run the tool twice, in two processes of the same runtime, without SOURCE_DATE_EPOCH
        WithSourceDateEpoch(null, () => firstExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", first));
        WithSourceDateEpoch(null, () => secondExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", second));

        // Assert: the files are the same, byte for byte
        Assert.Equal(0, firstExit);
        Assert.Equal(0, secondExit);
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
    }

    /// <summary>
    ///     Test that compiling the same input twice with SOURCE_DATE_EPOCH set gives two identical files.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CompileTwice_SourceDateEpochSet_ProducesIdenticalFiles()
    {
        // Arrange: a document with several kinds of content
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n\nText with **bold** and a [link](https://example.com/).\n\n- one\n- two\n");
        var first = folder.Combine("first.pdf");
        var second = folder.Combine("second.pdf");
        int firstExit = -1;
        int secondExit = -1;

        // Act: run the tool twice, in two processes of the same runtime, with the same creation date
        WithSourceDateEpoch("1700000000", () => firstExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", first));
        WithSourceDateEpoch("1700000000", () => secondExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", second));

        // Assert: the files are the same, byte for byte, and carry the date
        Assert.Equal(0, firstExit);
        Assert.Equal(0, secondExit);
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
        using var document = PdfFile.Open(first);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), document.Info.CreationDate);
    }

    /// <summary>
    ///     Test that the folder of the output file is created when it does not exist.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputFolder_Missing_CreatesFolder()
    {
        // Arrange: an output path below folders that do not exist
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "Text.\n");
        var output = folder.Combine(Path.Join("build", "pdf", "guide.pdf"));

        // Act: run the tool
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, input, "-o", output);

        // Assert: success, and the file is in the new folder
        Assert.Equal(0, exitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }
}
