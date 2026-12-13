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

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("Sequential")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.Null(context.ResultsFile);
        Assert.Equal(1, context.HeadingDepth);
        Assert.Empty(context.InputFiles);
        Assert.Null(context.OutputFile);
        Assert.Null(context.Title);
        Assert.Null(context.Author);
        Assert.Null(context.Subject);
        Assert.Empty(context.Keywords);
        Assert.Null(context.Language);
        Assert.Equal(PageSize.Letter, context.PageSize);
        Assert.False(context.Justify);
        Assert.False(context.NumberHeadings);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--version"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short version flag.
    /// </summary>
    [Fact]
    public void Context_Create_ShortVersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-v"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--help"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -h.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_H_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-h"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -?.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_Question_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-?"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--silent"]);

        // Assert: verify expected behavior
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--validate"]);

        // Assert: verify expected behavior
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert: verify expected behavior
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act: execute the operation being tested
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: verify expected behavior
            // Verify log file was written
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test message", logContent);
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
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unsupported argument", exception.Message);
    }

    /// <summary>
    ///     Test that an argument error message is exactly the intended text, with no parameter-name suffix.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_MessageHasNoParameterName()
    {
        // Act: parse an unknown argument
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));

        // Assert: the message is the intended text only, as Program prints it to the user
        Assert.Equal("Unsupported argument '--unknown'", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --log value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the log file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--silent"]));

        // Assert: the usual missing-value error is reported instead of taking '--silent' as the file name
        Assert.Equal("--log requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --results value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the results file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results", "--validate"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--results requires a results filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that a value starting with '-' that is not an option of the tool is still accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile()
    {
        // Act: give a file name that starts with '-' but is not an option name
        using var context = Context.Create(["--results", "-results.trx"]);

        // Assert: the value is taken as the file name
        Assert.Equal("-results.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the --result alias flag (legacy alias for --results).
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_SetsResultsFile()
    {
        // Act: execute the operation using the legacy --result alias
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert: verify --result sets ResultsFile identically to --results
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --result flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--result"]));
        Assert.Contains("--result", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the depth flag.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--depth", "3"]);

        // Assert: verify expected behavior
        Assert.Equal(3, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with no depth flag returns default heading depth of 1.
    /// </summary>
    [Fact]
    public void Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify default depth is 1
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --depth flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and non-integer value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "abc"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and zero value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "0"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and value exceeding maximum throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "7"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test that --depth accepts the two ends of its range, 1 and 6.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_RangeBoundaries_AreAccepted()
    {
        // Act: create contexts with the lowest and the highest depth
        using var lowest = Context.Create(["--depth", "1"]);
        using var highest = Context.Create(["--depth", "6"]);

        // Assert: both values are taken as given
        Assert.Equal(1, lowest.HeadingDepth);
        Assert.Equal(6, highest.HeadingDepth);
    }

    /// <summary>
    ///     Test that the argument list of a null array is rejected with an ArgumentNullException.
    /// </summary>
    [Fact]
    public void Context_Create_NullArguments_ThrowsArgumentNullException()
    {
        // Act & Assert: a null argument array is a programming error
        Assert.Throws<ArgumentNullException>(() => Context.Create(null!));
    }

    /// <summary>
    ///     Test that Dispose never throws and can be called more than once, with and without a log file.
    /// </summary>
    [Fact]
    public void Context_Dispose_CalledTwice_DoesNotThrow()
    {
        // Arrange: one context without a log file and one with
        using var folder = new TestFolder();
        var withoutLog = Context.Create([]);
        var withLog = Context.Create(["--log", folder.Combine("run.log")]);
        withLog.WriteLine("entry");

        // Act: dispose each twice
        var exception = Record.Exception(() =>
        {
            withoutLog.Dispose();
            withoutLog.Dispose();
            withLog.Dispose();
            withLog.Dispose();
        });

        // Assert: nothing was thrown, and the entry was kept in the log file
        Assert.Null(exception);
        Assert.Contains("entry", File.ReadAllText(folder.Combine("run.log")));
    }

    /// <summary>
    ///     Test that a write after Dispose is harmless and adds nothing to the closed log file.
    /// </summary>
    [Fact]
    public void Context_WriteLine_AfterDispose_DoesNotThrowAndKeepsNoLateEntry()
    {
        // Arrange: a context whose log file is closed by disposing it
        using var folder = new TestFolder();
        var context = Context.Create(["--silent", "--log", folder.Combine("run.log")]);
        context.Dispose();

        // Act: write after the dispose
        var exception = Record.Exception(() => context.WriteLine("late entry"));

        // Assert: nothing is thrown, and the closed log keeps no late entry
        Assert.Null(exception);
        Assert.DoesNotContain("late entry", File.ReadAllText(folder.Combine("run.log")));
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteLine does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.DoesNotContain("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert - error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the error still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteError("Test error in log");
                Assert.Equal(1, context.ExitCode);
            }

            // Assert - log file should contain the error message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test error in log", logContent);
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
    ///     Test creating a context with --log flag pointing to an invalid path throws InvalidOperationException.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange: a path that cannot be opened as a file (directory or invalid characters)
        // Use a directory path so it cannot be opened as a file
        var invalidLogPath = Path.GetTempPath(); // temp directory itself, not a file

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
    }

    /// <summary>
    ///     Test that --log creates the folder of the log file when it does not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange: a log file path below a folder that does not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}");
        var logFile = Path.Join(rootDir, "missing", "output.log");
        try
        {
            // Act: open the log and write to it
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
            }

            // Assert: the folder and the log file were created
            Assert.Contains("Test message", File.ReadAllText(logFile));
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
    ///     Test that --log reports an InvalidOperationException when the folder of the log file cannot be created.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException()
    {
        // Arrange: a file that stands where the folder of the log file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            // Act & Assert: the usual log-open error is reported
            var exception = Assert.Throws<InvalidOperationException>(() =>
                Context.Create(["--log", Path.Join(blockingFile, "output.log")]));
            Assert.StartsWith("Failed to open log file", exception.Message);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that --log reports an error and leaves the file alone when the log file is an input file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_IsInputFile_ThrowsAndKeepsInput()
    {
        // Arrange: a Markdown file that is also named as the log file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n");

        // Act & Assert: the log file is refused, and opening it did not truncate the input
        var exception = Assert.Throws<InvalidOperationException>(() => Context.Create([input, "--log", input]));
        Assert.StartsWith("Failed to open log file", exception.Message);
        Assert.Contains("is also an input file", exception.Message);
        Assert.Equal("# Guide\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that --log reports an error and leaves the file alone when the log file is the output file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_IsOutputFile_ThrowsAndKeepsOutput()
    {
        // Arrange: an existing PDF file that is also named as the log file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n");
        var output = folder.Write("out.pdf", "previous result");

        // Act & Assert: the log file is refused, and opening it did not truncate the output
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Context.Create([input, "-o", output, "--log", output]));
        Assert.StartsWith("Failed to open log file", exception.Message);
        Assert.Contains("is also the output file", exception.Message);
        Assert.Equal("previous result", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that --log refuses a log file that is an input file reached through a link to its folder.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_IsInputFileThroughLinkedFolder_ThrowsAndKeepsInput()
    {
        // Arrange: a Markdown file in a real folder, and a symbolic link to the folder that names it as the log file
        using var folder = new TestFolder();
        var realFolder = folder.Combine("real");
        Directory.CreateDirectory(realFolder);
        var input = Path.Join(realFolder, "guide.md");
        File.WriteAllText(input, "# Guide\n");
        var linkFolder = folder.CreateFolderLink("link-to-real", realFolder);

        // Act & Assert: the log file is refused, and the input is intact
        Assert.Throws<InvalidOperationException>(() =>
            Context.Create([input, "--log", Path.Join(linkFolder, "guide.md")]));
        Assert.Equal("# Guide\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that --log still opens a log file that is neither an input file nor the output file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OtherFileThanInputAndOutput_OpensLogFile()
    {
        // Arrange: an input file, an output name, and a different log file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "# Guide\n");
        var log = folder.Combine("run.log");

        // Act: open the log and write to it
        using (var context = Context.Create([input, "-o", folder.Combine("out.pdf"), "--log", log]))
        {
            context.WriteLine("Test message");
        }

        // Assert: the log holds the message and the input is intact
        Assert.Contains("Test message", File.ReadAllText(log));
        Assert.Equal("# Guide\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that arguments that are not options are the input files, in command-line order.
    /// </summary>
    [Fact]
    public void Context_Create_PositionalArguments_AreInputFilesInOrder()
    {
        // Act: options and files in any order
        using var context = Context.Create(["b.md", "--silent", "a.md", "docs/c.md"]);

        // Assert: the files are in the order given, and the option was still recognized
        Assert.Equal(["b.md", "a.md", "docs/c.md"], context.InputFiles);
        Assert.True(context.Silent);
    }

    /// <summary>
    ///     Test that --output sets the output file.
    /// </summary>
    [Fact]
    public void Context_Create_OutputFlag_SetsOutputFile()
    {
        // Act
        using var context = Context.Create(["in.md", "--output", "out.pdf"]);

        // Assert
        Assert.Equal("out.pdf", context.OutputFile);
        Assert.Equal(["in.md"], context.InputFiles);
    }

    /// <summary>
    ///     Test that -o sets the output file.
    /// </summary>
    [Fact]
    public void Context_Create_ShortOutputFlag_SetsOutputFile()
    {
        // Act
        using var context = Context.Create(["-o", "out.pdf", "in.md"]);

        // Assert
        Assert.Equal("out.pdf", context.OutputFile);
        Assert.Equal(["in.md"], context.InputFiles);
    }

    /// <summary>
    ///     Test that --output without a value, or followed by another option, is rejected.
    /// </summary>
    [Fact]
    public void Context_Create_OutputFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert: the option is last, or another option stands in place of its value
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["in.md", "--output"]));
        var option = Assert.Throws<ArgumentException>(() => Context.Create(["in.md", "-o", "--silent"]));
        Assert.Contains("--output requires a filename argument", missing.Message);
        Assert.Contains("-o requires a filename argument", option.Message);
    }

    /// <summary>
    ///     Test that --title, --author, --subject, and --language set their values.
    /// </summary>
    [Fact]
    public void Context_Create_TitleAuthorSubjectLanguageFlags_SetValues()
    {
        // Act
        using var context = Context.Create(
            ["--title", "User Manual", "--author", "Jane Doe", "--subject", "Usage", "--language", "de-DE"]);

        // Assert
        Assert.Equal("User Manual", context.Title);
        Assert.Equal("Jane Doe", context.Author);
        Assert.Equal("Usage", context.Subject);
        Assert.Equal("de-DE", context.Language);
    }

    /// <summary>
    ///     Test that --keywords splits the list at commas, trims the entries, and drops empty ones.
    /// </summary>
    [Fact]
    public void Context_Create_KeywordsFlag_SplitsAndTrimsEntries()
    {
        // Act
        using var context = Context.Create(["--keywords", " alpha, beta ,,gamma "]);

        // Assert
        Assert.Equal(["alpha", "beta", "gamma"], context.Keywords);
    }

    /// <summary>
    ///     Test that repeating --keywords adds the entries.
    /// </summary>
    [Fact]
    public void Context_Create_KeywordsFlag_Repeated_AddsEntries()
    {
        // Act
        using var context = Context.Create(["--keywords", "alpha", "--keywords", "beta,gamma"]);

        // Assert
        Assert.Equal(["alpha", "beta", "gamma"], context.Keywords);
    }

    /// <summary>
    ///     Test that --page-size letter selects Letter, in any case.
    /// </summary>
    [Fact]
    public void Context_Create_PageSizeFlag_Letter_SetsLetter()
    {
        // Act
        using var context = Context.Create(["--page-size", "LETTER"]);

        // Assert
        Assert.Equal(PageSize.Letter, context.PageSize);
    }

    /// <summary>
    ///     Test that --page-size a4 selects A4, in any case.
    /// </summary>
    [Fact]
    public void Context_Create_PageSizeFlag_A4_SetsA4()
    {
        // Act
        using var lower = Context.Create(["--page-size", "a4"]);
        using var upper = Context.Create(["--page-size", "A4"]);

        // Assert
        Assert.Equal(PageSize.A4, lower.PageSize);
        Assert.Equal(PageSize.A4, upper.PageSize);
    }

    /// <summary>
    ///     Test that an unknown page size, or a missing one, is rejected with a message that names the choices.
    /// </summary>
    [Fact]
    public void Context_Create_PageSizeFlag_UnknownValue_ThrowsArgumentException()
    {
        // Act & Assert
        var unknown = Assert.Throws<ArgumentException>(() => Context.Create(["--page-size", "legal"]));
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["--page-size"]));
        Assert.Equal("--page-size requires 'letter' or 'a4', not 'legal'", unknown.Message);
        Assert.Contains("--page-size requires a page size argument", missing.Message);
    }

    /// <summary>
    ///     Test that --justify and --number-headings set their flags.
    /// </summary>
    [Fact]
    public void Context_Create_JustifyAndNumberHeadingsFlags_SetTrue()
    {
        // Act
        using var context = Context.Create(["--justify", "--number-headings"]);

        // Assert
        Assert.True(context.Justify);
        Assert.True(context.NumberHeadings);
    }

    /// <summary>
    ///     Test WriteWarning writes the message to standard error when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_NotSilent_WritesToStandardError()
    {
        // Arrange: capture both console channels
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteWarning("Test warning message");

            // Assert: on standard error only
            Assert.Contains("Test warning message", errWriter.ToString());
            Assert.Equal(string.Empty, outWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteWarning writes nothing to the console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_Silent_DoesNotWriteToConsole()
    {
        // Arrange: capture both console channels
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteWarning("Test warning message");

            // Assert
            Assert.Equal(string.Empty, errWriter.ToString());
            Assert.Equal(string.Empty, outWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that a warning does not set the error exit code.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_DoesNotSetErrorExitCode()
    {
        // Arrange: a silent context, so the test prints nothing
        using var context = Context.Create(["--silent"]);

        // Act
        context.WriteWarning("Test warning message");

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test WriteWarning writes the message to the log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_WritesToLogFile()
    {
        // Arrange: a log file
        var logFile = Path.GetTempFileName();
        try
        {
            // Act: write a warning to a silent context with a log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteWarning("Test warning in log");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: the log has the warning
            Assert.Contains("Test warning in log", File.ReadAllText(logFile));
        }
        finally
        {
            File.Delete(logFile);
        }
    }
}


