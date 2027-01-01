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
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var resultsFile = scratch.PathOf("file.trx");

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

    /// <summary>
    ///     Test that validate with --result (legacy alias) flag generates a results file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultAlias_LegacyFlag_WritesResultsFile()
    {
        // Arrange: temporary TRX results file path; use legacy --result alias
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var resultsFile = scratch.PathOf("file.trx");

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

    /// <summary>
    ///     Test that validate with an unsupported results extension returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero()
    {
        // Arrange: unsupported results file extension triggers WriteError → ExitCode 1
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var resultsFile = scratch.PathOf("file.bad");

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
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var logFile = scratch.PathOf("file.log");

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

    /// <summary>
    ///     Test that validate with --results flag generates a JUnit XML file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile()
    {
        // Arrange: temporary XML results file path
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var resultsFile = scratch.PathOf("file.xml");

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
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var logFile = scratch.PathOf("logs/tool.log");
        var resultsFile = scratch.PathOf("results/validation.trx");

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

    /// <summary>
    ///     Test that a log folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the log file must be
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var blockingFile = scratch.WriteText("blocker.txt", "not a folder");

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

    /// <summary>
    ///     Test that a results folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var blockingFile = scratch.WriteText("blocker.txt", "not a folder");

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

    /// <summary>
    ///     Test that an option of the tool given as the --log value is a missing-value error, not a file name.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogFlag_FollowedByOption_ReportsMissingValue()
    {
        // Arrange: an empty working folder, so a stray file named '--silent' would be visible
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var workDir = scratch.Path;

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
    ///     Test that the topic of a library card prints the library text with the command line of the tool added.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpTopic_LibraryCard_PrintsTheCard()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for a topic that the library owns and the tool extends with an overlay
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "help", "project/schema");
        var overlayExit = Runner.Run(out var overlayOutput, "dotnet", _dllPath, "help", "files");

        // Assert: the library text is printed, and the overlay adds the command-line section, without the banner
        Assert.Equal(0, exitCode);
        Assert.Contains("Project keys", output);
        Assert.Contains("printmark: 1", output);
        Assert.DoesNotContain("Copyright", output);
        Assert.Equal(0, overlayExit);
        Assert.Contains("Scope.Create", overlayOutput);
        Assert.Contains("--file-access", overlayOutput);
    }

    /// <summary>
    ///     Test that <c>help --search</c> finds the cards of the library by the words of their text.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HelpSearch_LibraryWords_FindsTheCards()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: search for words that only library cards hold
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "help", "--search", "pandoc defaults");

        // Assert: the card is listed (the search prints a path with a space, as `project pandoc`), and there is no banner
        Assert.Equal(0, exitCode);
        Assert.Contains("Which Pandoc defaults keys", output);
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nHello world.\n");
        var output = folder.PathOf("guide.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var first = folder.WriteText("one.md", "First part.\n");
        var second = folder.WriteText("two.md", "Second part.\n");
        var output = folder.PathOf("both.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Heading\n\nText.\n");
        var titled = folder.PathOf("titled.pdf");
        var untitled = folder.PathOf("untitled.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.PathOf("a4.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.PathOf("letter.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.PathOf("meta.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var words = string.Join(' ', Enumerable.Range(0, 150).Select(i => $"word{i}"));
        var input = folder.WriteText("guide.md", $"# Intro\n\n## Scope\n\n{words}\n");
        var plain = folder.PathOf("plain.pdf");
        var justified = folder.PathOf("justified.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Intro\n\n## Scope\n\nText.\n");
        var plain = folder.PathOf("plain.pdf");
        var numbered = folder.PathOf("numbered.pdf");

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
    ///     Test that --pdfa and --attach-sources identify the file as PDF/A-3 and embed the sources, with the date taken from
    ///     SOURCE_DATE_EPOCH, and that a bad level is rejected with exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PdfAAndAttachSourcesOptions_Provided_IdentifyFileAndEmbedSources()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Intro\n\nText.\n");
        var plain = folder.PathOf("plain.pdf");
        var archived = folder.PathOf("archived.pdf");
        var bad = folder.PathOf("bad.pdf");

        // Act
        var plainExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", plain);
        var archivedExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", archived, "--pdfa", "a3u", "--attach-sources");
        var badExit = Runner.Run(out var badOutput, "dotnet", _dllPath, input, "-o", bad, "--pdfa", "x1");

        // Assert
        Assert.Equal(0, plainExit);
        Assert.Equal(0, archivedExit);
        using var plainDocument = PdfFile.Open(plain);
        using var archivedDocument = PdfFile.Open(archived);
        Assert.Null(plainDocument.GetXmpInfo()?.PdfA);
        Assert.Empty(plainDocument.EmbeddedFiles);
        Assert.Equal((3, "U"), (archivedDocument.GetXmpInfo()?.PdfA?.Part ?? 0, archivedDocument.GetXmpInfo()?.PdfA?.Conformance));
        var embedded = Assert.Single(archivedDocument.EmbeddedFiles);
        Assert.EndsWith("guide.md", embedded.Name, StringComparison.Ordinal);
        Assert.Equal("text/markdown", embedded.MediaType);
        Assert.Equal(1, badExit);
        Assert.Contains("--pdfa requires", badOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(bad));
    }

    /// <summary>
    ///     Test that --system-fonts, run as the real tool whichever fonts the machine has, gives the same file as without
    ///     it for text that the bundled fonts cover, and for a CJK character either an installed font (information that
    ///     names it, exit code 0 also with --strict) or, on a machine without such a font, the warning without the
    ///     suggestion; without the option the warning suggests it.
    /// </summary>
    [Fact]
    public void PrintMarkTool_SystemFontsOption_Provided_DrawsWithInstalledFontOrKeepsTheWarning()
    {
        // Arrange: a document with a CJK character and one that the bundled fonts cover
        using var folder = ScratchDirectory.Create("printmark_test_");
        var cjk = folder.WriteText("cjk.md", "# Intro\n\nText \u4E2D end.\n");
        var bundled = folder.WriteText("bundled.md", "# Intro\n\nPassed \u2713 and \u2192.\n");

        // Act
        var offExit = Runner.RunSeparately(out _, out var offError, null, "dotnet", _dllPath, cjk, "-o", folder.PathOf("off.pdf"));
        var onExit = Runner.RunSeparately(out var onOut, out var onError, null, "dotnet", _dllPath, cjk, "-o", folder.PathOf("on.pdf"), "--system-fonts");
        var strictExit = Runner.RunSeparately(out _, out _, null, "dotnet", _dllPath, cjk, "-o", folder.PathOf("strict.pdf"), "--system-fonts", "--strict");
        var bundledOffExit = Runner.Run(out _, "dotnet", _dllPath, bundled, "-o", folder.PathOf("bundled-off.pdf"));
        var bundledOnExit = Runner.Run(out var bundledOnOutput, "dotnet", _dllPath, bundled, "-o", folder.PathOf("bundled-on.pdf"), "--system-fonts");

        // Assert: off, a warning that suggests the option; on, a note that names a font or the warning without the suggestion
        Assert.Equal(0, offExit);
        Assert.Matches(@"Warning: .*cjk\.md:3: PM0035: .*--system-fonts", offError);
        Assert.Equal(0, onExit);
        Assert.DoesNotContain("--system-fonts", onOut + onError, StringComparison.Ordinal);
        var drawn = onOut.Contains("PM0046", StringComparison.Ordinal);
        Assert.True(drawn || onError.Contains("PM0035", StringComparison.Ordinal), onOut + onError);

        // Assert: --strict accepts the note (exit 0) and fails only where the machine has no font for the character
        Assert.Equal(drawn ? 0 : 1, strictExit);

        // Assert: text that the bundled fonts cover is the same file, and nothing is reported about an installed font
        Assert.Equal(0, bundledOffExit);
        Assert.Equal(0, bundledOnExit);
        Assert.DoesNotContain("PM0046", bundledOnOutput, StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(folder.PathOf("bundled-off.pdf")), File.ReadAllBytes(folder.PathOf("bundled-on.pdf")));
    }

    /// <summary>
    ///     Test that Markdown the compiler cannot render is reported as a warning on standard error, with exit
    ///     code 0 and a PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_UnsupportedMarkdown_Warns_ExitsZeroAndWritesPdf()
    {
        // Arrange: a document with a table
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("table.md", "# Table\n\n<div>block</div>\n");
        var output = folder.PathOf("table.pdf");

        // Act: run the tool, capturing the two streams apart
        var exitCode = Runner.RunSeparately(out var stdout, out var stderr, null, "dotnet", _dllPath, input, "-o", output);

        // Assert: the warning names file, line, and code on standard error only; the exit code is 0; the file is a PDF file
        Assert.Equal(0, exitCode);
        Assert.Matches(@"Warning: .*table\.md:3: PM0003: ", stderr);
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var table = folder.WriteText("table.md", "# Table\n\n<div>block</div>\n");
        var empty = folder.WriteText("empty.md", string.Empty);

        // Act: run the tool on each, capturing the two streams apart
        var tableExit = Runner.RunSeparately(out _, out var tableError, null, "dotnet", _dllPath, table, "-o", folder.PathOf("table.pdf"));
        var emptyExit = Runner.RunSeparately(out var emptyOutput, out _, null, "dotnet", _dllPath, empty, "-o", folder.PathOf("empty.pdf"));

        // Assert: the first has 'Severity: file:line: CODE: message'; the second has 'Severity: CODE: message'
        Assert.Equal(0, tableExit);
        Assert.Equal(0, emptyExit);
        Assert.Matches(@"(?m)^Warning: .*table\.md:3: PM0003: .+$", tableError);
        Assert.Matches(@"(?m)^Info: PM0009: .+$", emptyOutput);
    }

    /// <summary>
    ///     Test that a missing input file is an error on standard error with exit code 1 and no PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MissingInputFile_Provided_ReportsErrorAndReturnsOne()
    {
        // Arrange: the name of a file that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var missing = folder.PathOf("missing.md");
        var output = folder.PathOf("out.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.PathOf("out.pdf");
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.CreateFolder("out.pdf");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", folder.PathOf("out.pdf"), "--log", input);

        // Assert: refused with exit code 1, no PDF file, and the input still holds its Markdown
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to open log file", console);
        Assert.Contains("is also an input file", console);
        Assert.Equal("Text.\n", File.ReadAllText(input));
        Assert.False(File.Exists(folder.PathOf("out.pdf")));
    }

    /// <summary>
    ///     Test that a log file that is the output file is refused and the output file is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_LogIsOutput_Provided_ReportsErrorAndKeepsOutput()
    {
        // Arrange: an input file, and an existing output file that is also named as the log file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.WriteText("out.pdf", "previous result");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var missing = folder.PathOf("missing.md");
        var log = folder.PathOf("run.log");

        // Act: run the tool silently
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--silent", "--log", log, missing, "-o", folder.PathOf("out.pdf"));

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var dated = folder.PathOf("dated.pdf");
        var undated = folder.PathOf("undated.pdf");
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.PathOf("out.pdf");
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nText with **bold** and a [link](https://example.com/).\n\n- one\n- two\n");
        var first = folder.PathOf("first.pdf");
        var second = folder.PathOf("second.pdf");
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n\nText with **bold** and a [link](https://example.com/).\n\n- one\n- two\n");
        var first = folder.PathOf("first.pdf");
        var second = folder.PathOf("second.pdf");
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var output = folder.PathOf(Path.Join("build", "pdf", "guide.pdf"));

        // Act: run the tool
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, input, "-o", output);

        // Assert: success, and the file is in the new folder
        Assert.Equal(0, exitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that an output file that is a hard link to an input file is refused and the input is kept; a hard link
    ///     needs no privilege, so this protection is checked on every machine.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputIsHardLinkToInput_Provided_ReportsErrorAndKeepsInput()
    {
        // Arrange: a Markdown file and a hard link to it that is named as the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        var link = LinkGate.Create(folder, LinkKind.HardLink, "hard.pdf", "guide.md");

        // Act: run the tool
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", link);

        // Assert: refused with exit code 1, and the input still holds its Markdown
        Assert.Equal(1, exitCode);
        Assert.Contains("is also an input file", console);
        Assert.Equal("Text.\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that a results file that is an input file is refused and the input is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsIsInput_Provided_ReportsErrorAndKeepsInput()
    {
        // Arrange: an input file that has the name of a results file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("results.xml", "<keep/>");

        // Act: run the self-validation with the input file also named as the results file
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--validate", input, "--results", input);

        // Assert: the tests ran, the write was refused with exit code 1, and the file is unchanged
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to write results file: the file is also an input file", console);
        Assert.Equal("<keep/>", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that an output file that is a theme file, or a file that the theme extends, is refused and both are kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputIsThemeFile_Provided_ReportsErrorAndKeepsThemes()
    {
        // Arrange: a theme that extends another theme
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        const string baseTheme = "printmark-theme: 1\nextends: default\npage-templates:\n  default:\n    size: a4\n";
        const string topTheme = "printmark-theme: 1\nextends: base.yaml\n";
        var top = folder.WriteText("top.yaml", topTheme);
        var parent = folder.WriteText("base.yaml", baseTheme);

        // Act: run the tool with each of the two files as the output
        var onTop = Runner.Run(out var topConsole, "dotnet", _dllPath, input, "--theme", top, "-o", top);
        var onParent = Runner.Run(out var parentConsole, "dotnet", _dllPath, input, "--theme", top, "-o", parent);

        // Assert: both runs are refused with exit code 1, and both themes still hold their text
        Assert.Equal(1, onTop);
        Assert.Equal(1, onParent);
        Assert.Contains("is also an input file named on the command line", topConsole);
        Assert.Contains("was not written because it is a file that the run read", parentConsole);
        Assert.Equal(topTheme, File.ReadAllText(top));
        Assert.Equal(baseTheme, File.ReadAllText(parent));
    }

    /// <summary>
    ///     Test that a results file that is a theme file is refused and the theme is kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsIsThemeFile_Provided_ReportsErrorAndKeepsTheme()
    {
        // Arrange: a theme file that has the name of a results file
        using var folder = ScratchDirectory.Create("printmark_test_");
        const string theme = "printmark-theme: 1\nextends: default\n";
        var path = folder.WriteText("results.xml", theme);

        // Act: run the self-validation with the theme also named as the results file
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--validate", "--theme", path, "--results", path);

        // Assert: the write was refused with exit code 1, and the theme is unchanged
        Assert.Equal(1, exitCode);
        Assert.Contains("the file is also an input file named on the command line", console);
        Assert.Equal(theme, File.ReadAllText(path));
    }

    /// <summary>
    ///     Test that the tool follows links by default, and with --file-access follow.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessDefault_InputThroughLinkedFolder_WritesPdf()
    {
        // Arrange: a Markdown file in a real folder and a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/guide.md", "Text.\n");
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var output = folder.PathOf("out.pdf");

        // Act: compile the file through the link, with the default and with the explicit mode
        var byDefault = Runner.Run(out _, "dotnet", _dllPath, Path.Join(link, "guide.md"), "-o", output);
        File.Delete(output);
        var explicitFollow = Runner.Run(out _, "dotnet", _dllPath, Path.Join(link, "guide.md"), "-o", output, "--file-access", "follow");

        // Assert: both runs read through the link
        Assert.Equal(0, byDefault);
        Assert.Equal(0, explicitFollow);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that --file-access block refuses an input that is reached through a link, and writes nothing.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessBlock_InputThroughLinkedFolder_ReportsErrorAndWritesNothing()
    {
        // Arrange: a Markdown file in a real folder and a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/guide.md", "Text.\n");
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var output = folder.PathOf("out.pdf");

        // Act: run the tool with every link blocked
        var exitCode = Runner.Run(
            out var console,
            "dotnet",
            _dllPath,
            Path.Join(link, "guide.md"),
            "-o",
            output,
            "--file-access",
            "block",
            "--allow-root",
            folder.Path);

        // Assert: one error line and exit code 1, not a crash; nothing was written
        Assert.Equal(1, exitCode);
        Assert.Matches(@"(?m)^Error: .+$", console);
        Assert.DoesNotContain("Unexpected error", console);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that --file-access within follows a link inside a root and refuses a link that leaves every root.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_LinkInsideAndOutsideRoot_FollowsOnlyInside()
    {
        // Arrange: a root that holds a link to a folder inside it and a link to a folder outside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("root/real/guide.md", "Text.\n");
        folder.WriteText("outside/guide.md", "Text.\n");
        var inside = LinkGate.Create(folder, LinkGate.FolderKind, "root/to-inside", "root/real");
        var outside = LinkGate.Create(folder, LinkGate.FolderKind, "root/to-outside", "outside");
        var output = folder.PathOf("root/out.pdf");

        // Act: compile through each link with only the root allowed
        var insideExit = Runner.Run(out _, "dotnet", _dllPath, Path.Join(inside, "guide.md"), "-o", output, "--file-access", "within", "--allow-root", folder.PathOf("root"));
        var insideWritten = File.Exists(output);
        File.Delete(output);
        var outsideExit = Runner.Run(out var console, "dotnet", _dllPath, Path.Join(outside, "guide.md"), "-o", output, "--file-access", "within", "--allow-root", folder.PathOf("root"));

        // Assert: the link inside was followed; the link outside was refused with an error and nothing was written
        Assert.Equal(0, insideExit);
        Assert.True(insideWritten);
        Assert.Equal(1, outsideExit);
        Assert.Matches(@"(?m)^Error: .+$", console);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a mistake in --file-access or --allow-root is reported before any input is read.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessOptions_Mistakes_ReportErrorBeforeReadingInputs()
    {
        // Arrange: an input that does not exist, which would be the first error if the inputs were read
        using var folder = ScratchDirectory.Create("printmark_test_");
        var missing = folder.PathOf("missing.md");
        var output = folder.PathOf("out.pdf");

        // Act: run the tool with a bad mode, with a root with follow, and with a root that does not exist
        var badMode = Runner.Run(out var badModeOutput, "dotnet", _dllPath, missing, "-o", output, "--file-access", "everything");
        var followRoot = Runner.Run(out var followRootOutput, "dotnet", _dllPath, missing, "-o", output, "--file-access", "follow", "--allow-root", folder.Path);
        var missingRoot = Runner.Run(out var missingRootOutput, "dotnet", _dllPath, missing, "-o", output, "--allow-root", folder.PathOf("nowhere"));

        // Assert: each is one error line about the option, none mentions the missing input, and nothing was written
        Assert.Equal(1, badMode);
        Assert.Equal("Error: Option value 'everything' is not valid; --file-access takes follow, within, or block.", badModeOutput.Trim());
        Assert.Equal(1, followRoot);
        Assert.Equal("Error: Option value '--allow-root' is not valid; it cannot be used with --file-access follow.", followRootOutput.Trim());
        Assert.Equal(1, missingRoot);
        Assert.StartsWith("Error: ", missingRootOutput.Trim());
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a value of the earlier tool for --file-access, and a root that is neither a file nor a folder, are
    ///     reported as one error line with the text of FileScope and exit code 1.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessLegacyValueAndMissingRoot_ReportTheMessageOfFileScope()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "# A\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var legacy = Runner.Run(out var legacyOutput, "dotnet", _dllPath, input, "-o", output, "--file-access", "no-symlinks");
        var missingRoot = Runner.Run(out var missingRootOutput, "dotnet", _dllPath, input, "-o", output, "--allow-root", "build/out");

        // Assert
        Assert.Equal(1, legacy);
        Assert.Equal(
            "Error: Option value 'no-symlinks' is not valid; --file-access takes follow, within, or block: write block instead of no-symlinks (block also keeps files inside the allowed roots).",
            legacyOutput.Trim());
        Assert.Equal(1, missingRoot);
        Assert.Equal("Error: Path 'build/out' does not exist; pass an existing regular file or folder as a root.", missingRootOutput.Trim());
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a failure that the input did not cause is reported as an unexpected error and ends the process with
    ///     the crash code of the runtime, not with exit code 1 (D8: the one exception to the exit-code rule).
    /// </summary>
    [Fact]
    public void PrintMarkTool_UnexpectedError_Raised_ReportsUnexpectedErrorAndCrashesWithRuntimeCode()
    {
        // Arrange: the startup hook of the test assembly makes standard output fail with an exception that the tool does
        // not expect; the tool itself has no hook and no code that exists only for tests
        var hook = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.Tests.dll");
        var environment = new Dictionary<string, string> { ["DOTNET_STARTUP_HOOKS"] = hook };

        // Act: run the tool, which writes the version to standard output
        var exitCode = Runner.RunWithEnvironment(out var stdout, out var stderr, null, environment, "dotnet", _dllPath, "--version");

        // Assert: the defect is named on standard error, and the exit code is neither success nor the failure code 1
        Assert.Matches(@"(?m)^Unexpected error: Injected fault of the system test\.\r?$", stderr);
        Assert.DoesNotMatch(@"(?m)^Error: ", stderr);
        Assert.Equal(string.Empty, stdout);
        Assert.NotEqual(0, exitCode);
        Assert.NotEqual(1, exitCode);
    }

    /// <summary>
    ///     Test that plain Markdown files read their front matter as document metadata whether or not --meta, --theme, or
    ///     --strict is given: the three builds give the same title, author, and subject, and the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PlainFiles_FrontMatter_IsReadWithAndWithoutProjectOptions()
    {
        // Arrange: a Markdown file whose front matter names the title, the author, and the subject, under a different heading
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "---\ntitle: Front Title\nauthor: Front Author\nsubject: Front Subject\n---\n# The Heading\n\nText.\n");
        var plain = folder.PathOf("plain.pdf");
        var strict = folder.PathOf("strict.pdf");
        var meta = folder.PathOf("meta.pdf");

        // Act: no option, --strict, and a --meta that names another key
        var plainExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", plain);
        var strictExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", strict, "--strict");
        var metaExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", meta, "--meta", "version=1");

        // Assert: the front matter is in the file in all three builds, and the plain build equals the --strict build
        Assert.Equal(0, plainExit);
        Assert.Equal(0, strictExit);
        Assert.Equal(0, metaExit);
        foreach (var path in new[] { plain, strict, meta })
        {
            using var document = PdfFile.Open(path);
            Assert.Equal(("Front Title", "Front Author", "Front Subject"), (document.Info.Title, document.Info.Author, document.Info.Subject));
        }

        Assert.Equal(File.ReadAllBytes(strict), File.ReadAllBytes(plain));
    }

    /// <summary>
    ///     Test that --meta reaches the PDF file when plain Markdown files are compiled, wins over the front matter of the
    ///     files for the keys that it names, and leaves the other keys of the front matter in place.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MetaOption_PlainFiles_ReachesPdfAndBeatsFrontMatter()
    {
        // Arrange: a Markdown file whose front matter names an author, and no project or theme
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "---\nauthor: Front Matter\n---\n# Guide\n\nText.\n");
        var overridden = folder.PathOf("overridden.pdf");
        var merged = folder.PathOf("merged.pdf");

        // Act: name the author with --meta, and name another key with --meta
        var overriddenExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", overridden, "--meta", "author=Command Line");
        var mergedExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", merged, "--meta", "subject=Only Subject");

        // Assert: the value of the command line is in the file and replaces the front matter; another key merges with it
        Assert.Equal(0, overriddenExit);
        Assert.Equal(0, mergedExit);
        using var overriddenDocument = PdfFile.Open(overridden);
        using var mergedDocument = PdfFile.Open(merged);
        Assert.Equal("Command Line", overriddenDocument.Info.Author);
        Assert.Equal("Only Subject", mergedDocument.Info.Subject);
        Assert.Equal("Front Matter", mergedDocument.Info.Author);
    }

    /// <summary>
    ///     Test, with the tool as a process, that a --meta path with a list index works for plain Markdown files: an item is
    ///     appended, an index that cannot be applied is a PM0037 warning on standard error that names the path (the tool
    ///     does not fail, although a list of files has no project file), and with --strict it is an error that exits 1
    ///     and writes no file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MetaOption_PlainFiles_IndexPath_WarnsPM0037()
    {
        // Arrange: a Markdown file whose front matter holds one keyword
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "---\nkeywords: [front]\n---\n# Guide\n\nText.\n");
        var lax = folder.PathOf("lax.pdf");
        var strict = folder.PathOf("strict.pdf");

        // Act
        var laxExit = Runner.RunSeparately(out _, out var laxError, null, "dotnet", _dllPath, input, "-o", lax, "--meta", "keywords.1=back", "--meta", "keywords.8=x");
        var strictExit = Runner.RunSeparately(out _, out var strictError, null, "dotnet", _dllPath, input, "-o", strict, "--strict", "--meta", "keywords.8=x");

        // Assert: a warning that names the path and the file with the appended keyword; strict fails and writes nothing
        Assert.Equal(0, laxExit);
        Assert.Contains("Warning: PM0037: The metadata override 'keywords.8' was ignored: index 8 is past the end of the list 'keywords'", laxError, StringComparison.Ordinal);
        Assert.DoesNotContain("Unexpected error", laxError, StringComparison.Ordinal);
        using (var document = PdfFile.Open(lax))
        {
            Assert.Equal("front, back", document.Info.Keywords);
        }

        Assert.Equal(1, strictExit);
        Assert.Contains("Error: PM0037: The metadata override 'keywords.8' was ignored", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(strict));
    }

    /// <summary>
    ///     Test that every PDF/A-3 level that --pdfa accepts identifies the file with its part and conformance letter,
    ///     whatever the case of the value, and that the level none gives no identification.
    /// </summary>
    /// <param name="level">The value of --pdfa.</param>
    /// <param name="conformance">The conformance letter that the file must carry, or an empty text for none.</param>
    [Theory]
    [InlineData("a3a", "A")]
    [InlineData("a3b", "B")]
    [InlineData("a3u", "U")]
    [InlineData("A3B", "B")]
    [InlineData("none", "")]
    public void PrintMarkTool_PdfALevel_Provided_IdentifiesTheLevel(string level, string conformance)
    {
        // Arrange: a Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Intro\n\nText.\n");
        var output = folder.PathOf("out.pdf");

        // Act: run the tool with the level
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, input, "-o", output, "--pdfa", level);

        // Assert: the file carries part 3 and the conformance letter of the level, or no identification for none
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Error:", console);
        using var document = PdfFile.Open(output);
        var pdfA = document.GetXmpInfo()?.PdfA;
        if (conformance.Length == 0)
        {
            Assert.Null(pdfA);
        }
        else
        {
            Assert.Equal((3, conformance), (pdfA?.Part ?? 0, pdfA?.Conformance));
        }
    }

    /// <summary>
    ///     Test that a results file that is the output file is refused after the self-tests ran, and that the output file
    ///     keeps its content.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsIsOutput_Provided_ReportsErrorAndKeepsOutput()
    {
        // Arrange: an existing file that is named as the output file and as the results file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var output = folder.WriteText("out.xml", "<keep/>");

        // Act: run the self-validation with that file as the output and as the results file
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--validate", "--output", output, "--results", output);

        // Assert: the tests ran, the write was refused with exit code 1, and the file is unchanged
        Assert.Equal(1, exitCode);
        Assert.Contains("Total Tests:", console);
        Assert.Contains("Error: Failed to write results file: the file is also the output file", console);
        Assert.Equal("<keep/>", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that a results file that is the log file is refused, and that the log file is not replaced by the results.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsIsLog_Provided_ReportsErrorAndKeepsLog()
    {
        // Arrange: one path that is named as the log file and as the results file (the extension is a results extension)
        using var folder = ScratchDirectory.Create("printmark_test_");
        var both = folder.PathOf("both.xml");

        // Act: run the self-validation
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--validate", "--log", both, "--results", both);

        // Assert: the tests ran, the write was refused with exit code 1, and the file is the log, not the results
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to write results file: the file is also the log file", console);
        var log = File.ReadAllText(both);
        Assert.Contains("PrintMark version", log);
        Assert.Contains("Total Tests:", log);
        Assert.DoesNotContain("<testsuites", log);
    }

    /// <summary>
    ///     Test that a results file that is a hard link to the output file is refused: the two names reach one file, and a
    ///     hard link needs no privilege, so the check runs on every machine.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsIsHardLinkToOutput_Provided_ReportsErrorAndKeepsOutput()
    {
        // Arrange: an output file and a hard link to it that is named as the results file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var output = folder.WriteText("out.xml", "<keep/>");
        var link = LinkGate.Create(folder, LinkKind.HardLink, "results.xml", "out.xml");

        // Act: run the self-validation
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--validate", "--output", output, "--results", link);

        // Assert: refused with exit code 1, and the output file is unchanged
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to write results file: the file is also the output file", console);
        Assert.Equal("<keep/>", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that a results file that cannot be written, because a folder stands at its path, is an error with exit
    ///     code 1 after the self-tests ran, and that no partial file is left.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ResultsFlag_TargetIsFolder_ReportsErrorAndWritesNothing()
    {
        // Arrange: a folder that stands where the results file must be written
        using var folder = ScratchDirectory.Create("printmark_test_");
        var target = folder.CreateFolder("validation.trx");

        // Act: run the self-validation with that path as the results file
        var exitCode = Runner.Run(out var console, "dotnet", _dllPath, "--validate", "--results", target);

        // Assert: the tests ran, one error line names the results file, and the exit code is 1, not a crash; the folder
        // is still a folder and holds nothing, and nothing else was created
        Assert.Equal(1, exitCode);
        Assert.Contains("Total Tests:", console);
        Assert.Contains("Error: Failed to write results file:", console);
        Assert.DoesNotContain("Unexpected error", console);
        Assert.True(Directory.Exists(target));
        Assert.Empty(Directory.GetFileSystemEntries(target));
        Assert.Equal(["validation.trx"], Directory.GetFileSystemEntries(folder.Path).Select(Path.GetFileName).ToArray());
    }

    /// <summary>
    ///     Test that --file-access within does not confine a PDF file, a log file, and a results file outside every root:
    ///     they are host outputs, chosen by the person who runs the tool and not named by a document, so each is written
    ///     where it was asked for, while the input outside the roots is still refused.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_OutputLogResultsOutsideRoot_AreHostOutputsAndAreWritten()
    {
        // Arrange: a root that holds the input, and paths for the three kinds of output outside of it
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("root/guide.md", "Text.\n");
        var outsideInput = folder.WriteText("elsewhere/other.md", "Text.\n");
        var root = folder.PathOf("root");
        var pdfOutside = folder.PathOf("outside.pdf");
        var logOutside = folder.PathOf("outside.log");
        var resultsOutside = folder.PathOf("outside.trx");

        // Act: write the PDF file, then the PDF file with a log, then the results file, each outside the root
        var pdfExit = Runner.Run(out var pdfOutput, "dotnet", _dllPath, input, "-o", pdfOutside, "--file-access", "within", "--allow-root", root);
        var logExit = Runner.Run(out var logOutput, "dotnet", _dllPath, input, "-o", folder.PathOf("root/inside.pdf"), "--log", logOutside, "--file-access", "within", "--allow-root", root);
        var resultsExit = Runner.Run(out var resultsOutput, "dotnet", _dllPath, "--validate", "--results", resultsOutside, "--file-access", "within", "--allow-root", root);
        var contentExit = Runner.Run(out var contentOutput, "dotnet", _dllPath, outsideInput, "-o", folder.PathOf("root/content.pdf"), "--file-access", "within", "--allow-root", root);

        // Assert: the three host outputs are written, and an input (content) outside the roots is still refused
        Assert.Equal(0, pdfExit);
        Assert.Equal(0, logExit);
        Assert.Equal(0, resultsExit);
        Assert.DoesNotContain("Error:", pdfOutput + logOutput + resultsOutput);
        Assert.True(PdfFile.HasPdfSignature(pdfOutside));
        Assert.Contains("PrintMark version", File.ReadAllText(logOutside));
        Assert.Contains("<TestRun", File.ReadAllText(resultsOutside));
        Assert.Equal(1, contentExit);
        Assert.Contains("outside the allowed roots", contentOutput);
        Assert.False(File.Exists(folder.PathOf("root/content.pdf")));
    }

    /// <summary>
    ///     Test that the default mode, and follow, write a PDF file, a log file, and a results file through a linked folder.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessDefault_OutputLogResultsThroughLinkedFolder_WritesFiles()
    {
        // Arrange: an input, a real folder, and a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        folder.CreateFolder("real");
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");

        // Act: write each kind of output through the link, with the default mode and with follow
        var pdfExit = Runner.Run(out _, "dotnet", _dllPath, input, "-o", Path.Join(link, "out.pdf"), "--log", Path.Join(link, "run.log"));
        var resultsExit = Runner.Run(out _, "dotnet", _dllPath, "--validate", "--results", Path.Join(link, "validation.trx"), "--file-access", "follow");

        // Assert: all three files are in the real folder
        Assert.Equal(0, pdfExit);
        Assert.Equal(0, resultsExit);
        Assert.True(PdfFile.HasPdfSignature(folder.PathOf("real/out.pdf")));
        Assert.Contains("PrintMark version", File.ReadAllText(folder.PathOf("real/run.log")));
        Assert.Contains("<TestRun", File.ReadAllText(folder.PathOf("real/validation.trx")));
    }

    /// <summary>
    ///     Test that --file-access block does not apply its link policy to the host outputs: a PDF file, a log file, and a
    ///     results file that are reached through a linked folder are written, while an input reached through the link is
    ///     still refused.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessBlock_OutputLogResultsThroughLinkedFolder_AreHostOutputsAndAreWritten()
    {
        // Arrange: an input, a real folder, and a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "Text.\n");
        folder.WriteText("real/linked.md", "Text.\n");
        var link = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var scope = new[] { "--file-access", "block", "--allow-root", folder.Path };

        // Act: write the PDF file, the log file, and the results file through the link; then read an input through it
        var pdfExit = Runner.Run(out var pdfOutput, "dotnet", [_dllPath, input, "-o", Path.Join(link, "out.pdf"), .. scope]);
        var logExit = Runner.Run(out var logOutput, "dotnet", [_dllPath, input, "-o", folder.PathOf("out.pdf"), "--log", Path.Join(link, "run.log"), .. scope]);
        var resultsExit = Runner.Run(out var resultsOutput, "dotnet", [_dllPath, "--validate", "--results", Path.Join(link, "validation.trx"), .. scope]);
        var contentExit = Runner.Run(out var contentOutput, "dotnet", [_dllPath, Path.Join(link, "linked.md"), "-o", folder.PathOf("content.pdf"), .. scope]);

        // Assert: the host outputs are written in the real folder, and the content link is still blocked
        Assert.Equal(0, pdfExit);
        Assert.Equal(0, logExit);
        Assert.Equal(0, resultsExit);
        Assert.DoesNotContain("Error:", pdfOutput + logOutput + resultsOutput);
        Assert.True(PdfFile.HasPdfSignature(folder.PathOf("real/out.pdf")));
        Assert.Contains("PrintMark version", File.ReadAllText(folder.PathOf("real/run.log")));
        Assert.Contains("<TestRun", File.ReadAllText(folder.PathOf("real/validation.trx")));
        Assert.Equal(1, contentExit);
        Assert.Matches(@"(?m)^Error: .+$", contentOutput);
        Assert.False(File.Exists(folder.PathOf("content.pdf")));
    }

    /// <summary>
    ///     Test that a Mermaid fence compiled by the tool is a vector drawing (no image object, the labels are text in the
    ///     file, and no PM0038) by default and under every confinement: --file-access within, --allow-root, and --file-access
    ///     block; the exit code is 0 with --strict, and the file output is the same text.
    /// </summary>
    /// <param name="mode">The confinement arguments, or none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("--file-access within")]
    [InlineData("--allow-root .")]
    [InlineData("--file-access block")]
    public void PrintMarkTool_MermaidFence_VectorUnderEveryFileAccessMode(string mode)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("guide.md", "# Guide\n\n```mermaid {caption=\"Flow\"}\nflowchart LR\n  A[Start] --> B[Finish]\n```\n\n![File flow](flow.mmd)\n");
        folder.WriteText("flow.mmd", "flowchart LR\n  A[Alpha Start] --> B[Beta Process]\n");
        var output = folder.PathOf("out.pdf");
        var arguments = new List<string> { _dllPath, "guide.md", "-o", "out.pdf", "--strict" };
        arguments.AddRange(mode.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        // Act
        var exit = Runner.RunInDirectory(out var console, folder.Path, "dotnet", [.. arguments]);

        // Assert: a drawing with text and no note, whatever the confinement
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0038", console, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(output);
        Assert.DoesNotMatch(@"/Subtype\s*/Image", System.Text.Encoding.Latin1.GetString(bytes));
        using var vector = DemaConsulting.PdfKit.PdfDocument.Open(bytes);
        var text = DemaConsulting.PdfKit.PdfTextExtractor.Extract(vector.Pages[0], null, TestContext.Current.CancellationToken).Text;
        foreach (var label in new[] { "Start", "Finish", "Alpha Start", "Beta Process" })
        {
            Assert.Contains(label, text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that a Vega-Lite chart's data file beside the chart is loaded with the default follow and with
    ///     --allow-root (within), that a data file outside the roots is refused under --allow-root with a PM0026 warning that
    ///     names the confinement (an error with exit code 1 and no PDF with --strict), and that the same chart builds under
    ///     follow even with --strict.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ChartDataFile_LoadedInsideTheRootsRefusedOutsideAndStrictFails()
    {
        // Arrange: docs/ holds the document, a chart and its CSV; other/ holds a CSV that a second chart names through ..
        using var folder = ScratchDirectory.Create("printmark_test_");
        const string Rest = ",\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";
        folder.WriteText("docs/good.md", "# Good\n\n![Chart](chart.vl.json)\n");
        folder.WriteText("docs/chart.vl.json", "{\"data\":{\"url\":\"data.csv\"}" + Rest);
        folder.WriteText("docs/data.csv", "a,b\nAlpha,3\nBeta,5\n");
        folder.WriteText("docs/bad.md", "# Bad\n\n![Chart](bad.vl.json)\n");
        folder.WriteText("docs/bad.vl.json", "{\"data\":{\"url\":\"../other/data.csv\"}" + Rest);
        folder.WriteText("other/data.csv", "a,b\nOutsider,3\nOther,5\n");

        // Act
        var followExit = Runner.RunInDirectory(out var followConsole, folder.Path, "dotnet", _dllPath, "docs/good.md", "--strict", "-o", "good-follow.pdf");
        var withinExit = Runner.RunInDirectory(out var withinConsole, folder.Path, "dotnet", _dllPath, "docs/good.md", "--strict", "--allow-root", "docs", "-o", "docs/good-within.pdf");
        var followBadExit = Runner.RunInDirectory(out var followBadConsole, folder.Path, "dotnet", _dllPath, "docs/bad.md", "--strict", "-o", "bad-follow.pdf");
        var laxBadExit = Runner.RunInDirectory(out var laxBadConsole, folder.Path, "dotnet", _dllPath, "docs/bad.md", "--allow-root", "docs", "-o", "docs/bad-lax.pdf");
        var strictBadExit = Runner.RunInDirectory(out var strictBadConsole, folder.Path, "dotnet", _dllPath, "docs/bad.md", "--strict", "--allow-root", "docs", "-o", "docs/bad-strict.pdf");

        // Assert: the data beside the chart is drawn under follow and within
        Assert.Equal(0, followExit);
        Assert.Equal(0, withinExit);
        Assert.DoesNotContain("PM0026", followConsole + withinConsole, StringComparison.Ordinal);
        foreach (var name in new[] { "good-follow.pdf", "docs/good-within.pdf" })
        {
            using var document = DemaConsulting.PdfKit.PdfDocument.Open(File.ReadAllBytes(folder.PathOf(name)));
            Assert.Contains("Alpha", DemaConsulting.PdfKit.PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken).Text, StringComparison.Ordinal);
        }

        // Assert: under follow the data file outside docs is loaded, even with --strict
        Assert.Equal(0, followBadExit);
        Assert.DoesNotContain("PM0026", followBadConsole, StringComparison.Ordinal);
        using (var followBad = DemaConsulting.PdfKit.PdfDocument.Open(File.ReadAllBytes(folder.PathOf("bad-follow.pdf"))))
        {
            Assert.Contains("Outsider", DemaConsulting.PdfKit.PdfTextExtractor.Extract(followBad.Pages[0], null, TestContext.Current.CancellationToken).Text, StringComparison.Ordinal);
        }

        // Assert: confined, the same chart is a warning that names the confinement (not a missing base directory), and strict fails
        Assert.Equal(0, laxBadExit);
        Assert.Matches(@"(?im)^Warning: .*bad\.md:\d+: PM0026: .*confine", laxBadConsole);
        Assert.DoesNotContain("base directory", laxBadConsole, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, strictBadExit);
        Assert.Matches(@"(?im)^Error: .*bad\.md:\d+: PM0026: .*confine", strictBadConsole);
        Assert.False(File.Exists(folder.PathOf("docs/bad-strict.pdf")));
    }

    /// <summary>
    ///     Test that a Vega-Lite chart with inline data (a fence and a .vl.json file) is a vector drawing under --file-access
    ///     within, --allow-root, and --file-access block, with --strict, and that a diagram that cannot be drawn as vectors (an
    ///     SVG with a pattern) is the warning PM0038, which --strict makes an error that writes no PDF.
    /// </summary>
    [Fact]
    public void PrintMarkTool_VegaLiteInline_VectorWhenConfined_AndPatternPixelsFailStrict()
    {
        // Arrange
        const string Chart = "{\"title\":\"Quarterly\",\"data\":{\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("guide.md", "# Guide\n\n```vega-lite\n" + Chart + "\n```\n\n![Chart](chart.vl.json)\n");
        folder.WriteText("chart.vl.json", Chart);
        folder.WriteText("fade.md", "# Fade\n\n![Fade](fade.svg)\n");
        folder.WriteText("fade.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><pattern id=\"g\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#2060c0\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/></svg>");

        // Act
        var results = new[] { "--file-access within", "--allow-root .", "--file-access block" }
            .Select(mode => (Mode: mode, Exit: Runner.RunInDirectory(out var console, folder.Path, "dotnet", [_dllPath, "guide.md", "-o", "chart.pdf", "--strict", .. mode.Split(' ')]), Console: console))
            .ToList();
        var laxExit = Runner.RunInDirectory(out var laxConsole, folder.Path, "dotnet", _dllPath, "fade.md", "-o", "fade.pdf");
        var strictExit = Runner.RunInDirectory(out var strictConsole, folder.Path, "dotnet", _dllPath, "fade.md", "-o", "fade-strict.pdf", "--strict");

        // Assert: vector under every confinement (labels are text, no image object)
        Assert.All(results, r =>
        {
            Assert.Equal(0, r.Exit);
            Assert.DoesNotContain("PM0038", r.Console, StringComparison.Ordinal);
        });
        var bytes = File.ReadAllBytes(folder.PathOf("chart.pdf"));
        Assert.DoesNotMatch(@"/Subtype\s*/Image", System.Text.Encoding.Latin1.GetString(bytes));
        using (var vector = DemaConsulting.PdfKit.PdfDocument.Open(bytes))
        {
            Assert.Contains("Quarterly", DemaConsulting.PdfKit.PdfTextExtractor.Extract(vector.Pages[0], null, TestContext.Current.CancellationToken).Text, StringComparison.Ordinal);
        }

        // Assert: the lost vector drawing is a warning, and an error under --strict
        Assert.Equal(0, laxExit);
        Assert.Matches(@"(?m)^Warning: .*fade\.md:\d+: PM0038: .*pattern", laxConsole);
        Assert.Equal(1, strictExit);
        Assert.Matches(@"(?m)^Error: .*fade\.md:\d+: PM0038: .*pattern", strictConsole);
        Assert.False(File.Exists(folder.PathOf("fade-strict.pdf")));
    }
}
