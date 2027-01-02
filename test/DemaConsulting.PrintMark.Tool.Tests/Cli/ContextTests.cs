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
        Assert.Null(context.PageSize);
        Assert.Null(context.Justify);
        Assert.Null(context.NumberHeadings);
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var logFile = folder.PathOf("run.log");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var withoutLog = Context.Create([]);
        var withLog = Context.Create(["--log", folder.PathOf("run.log")]);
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
        Assert.Contains("entry", File.ReadAllText(folder.PathOf("run.log")));
    }

    /// <summary>
    ///     Test that a write after Dispose is harmless and adds nothing to the closed log file.
    /// </summary>
    [Fact]
    public void Context_WriteLine_AfterDispose_DoesNotThrowAndKeepsNoLateEntry()
    {
        // Arrange: a context whose log file is closed by disposing it
        using var folder = ScratchDirectory.Create("printmark_test_");
        var context = Context.Create(["--silent", "--log", folder.PathOf("run.log")]);
        context.Dispose();

        // Act: write after the dispose
        var exception = Record.Exception(() => context.WriteLine("late entry"));

        // Assert: nothing is thrown, and the closed log keeps no late entry
        Assert.Null(exception);
        Assert.DoesNotContain("late entry", File.ReadAllText(folder.PathOf("run.log")));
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var logFile = folder.PathOf("run.log");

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

    /// <summary>
    ///     Test creating a context with --log flag pointing to an invalid path throws InvalidOperationException.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange: a path that cannot be opened as a file: a folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var invalidLogPath = folder.CreateFolder("a-folder");

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
    }

    /// <summary>
    ///     Test that a malformed log path (one with a NUL character) is reported as an InvalidOperationException that
    ///     wraps the argument exception of the scope, which is the one contract for every log file that cannot be opened.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_PathWithNulCharacter_ThrowsInvalidOperationExceptionWrappingArgumentException()
    {
        // Arrange: a path that no file system accepts
        var malformed = "run\0.log";

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", malformed]));

        // Assert: the original exception is kept as the cause
        Assert.IsAssignableFrom<ArgumentException>(exception.InnerException);
        Assert.Contains("Failed to open log file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --log creates the folder of the log file when it does not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange: a log file path below a folder that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var logFile = folder.PathOf("missing/deeper/output.log");

        // Act: open the log and write to it
        using (var context = Context.Create(["--log", logFile]))
        {
            context.WriteLine("Test message");
        }

        // Assert: the folders and the log file were created
        Assert.Contains("Test message", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that --log reports an InvalidOperationException when the folder of the log file cannot be created.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException()
    {
        // Arrange: a file that stands where the folder of the log file must be
        using var folder = ScratchDirectory.Create("printmark_test_");
        var blockingFile = folder.WriteText("blocker.txt", "not a folder");

        // Act & Assert: the usual log-open error is reported
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Context.Create(["--log", Path.Join(blockingFile, "output.log")]));
        Assert.StartsWith("Failed to open log file", exception.Message);
    }

    /// <summary>
    ///     Test that --log reports an error and leaves the file alone when the log file is an input file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_IsInputFile_ThrowsAndKeepsInput()
    {
        // Arrange: a Markdown file that is also named as the log file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var output = folder.WriteText("out.pdf", "previous result");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("real/guide.md", "# Guide\n");
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");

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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var log = folder.PathOf("run.log");

        // Act: open the log and write to it
        using (var context = Context.Create([input, "-o", folder.PathOf("out.pdf"), "--log", log]))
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
    ///     Test that --output-dir sets the output folder, that it is not the output file, and that it is null by default.
    /// </summary>
    [Fact]
    public void Context_Create_OutputDirFlag_SetsOutputDirectory()
    {
        // Act
        using var context = Context.Create(["in.md", "--output-dir", "build/out"]);
        using var none = Context.Create(["in.md"]);

        // Assert
        Assert.Equal("build/out", context.OutputDirectory);
        Assert.Null(context.OutputFile);
        Assert.Equal(["in.md"], context.InputFiles);
        Assert.Null(none.OutputDirectory);
    }

    /// <summary>
    ///     Test that --output-dir without a value, or followed by another option, is rejected.
    /// </summary>
    [Fact]
    public void Context_Create_OutputDirFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert: the option is last, or another option stands in place of its value
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["in.md", "--output-dir"]));
        var option = Assert.Throws<ArgumentException>(() => Context.Create(["in.md", "--output-dir", "--silent"]));
        Assert.Contains("--output-dir requires a folder argument", missing.Message);
        Assert.Contains("--output-dir requires a folder argument", option.Message);
    }

    /// <summary>
    ///     Test that --output does not take --output-dir as its value, and the other way round.
    /// </summary>
    [Fact]
    public void Context_Create_OutputAndOutputDirFlags_DoNotSwallowEachOther()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() => Context.Create(["in.md", "--output", "--output-dir", "out"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["in.md", "--output-dir", "--output", "out.pdf"]));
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
        using var folder = ScratchDirectory.Create("printmark_test_");
        var logFile = folder.PathOf("run.log");

        // Act: write a warning to a silent context with a log
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            context.WriteWarning("Test warning in log");
            Assert.Equal(0, context.ExitCode);
        }

        // Assert: the log has the warning
        Assert.Contains("Test warning in log", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that --log replaces an existing log file when it is opened.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent()
    {
        // Arrange: a log file from an earlier run
        using var folder = ScratchDirectory.Create("printmark_test_");
        var log = folder.WriteText("run.log", "old entry\n");

        // Act: open the log and write to it
        using (var context = Context.Create(["--silent", "--log", log]))
        {
            context.WriteLine("new entry");
        }

        // Assert: only the new run is in the log
        var text = File.ReadAllText(log);
        Assert.Contains("new entry", text);
        Assert.DoesNotContain("old entry", text);
    }

    /// <summary>
    ///     Test that --log replaces a hard link at the log path as a name and never writes through it, so the file that
    ///     it shares content with is not truncated.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile()
    {
        // Arrange: a file that matters, and a hard link to it that is named as the log file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var other = folder.WriteText("other.txt", "precious");
        var log = LinkGate.Create(folder, LinkKind.HardLink, "run.log", "other.txt");

        // Act: open the log and write to it
        using (var context = Context.Create(["--silent", "--log", log]))
        {
            context.WriteLine("log entry");
        }

        // Assert: the log holds the entry, and the other file is unchanged
        Assert.Contains("log entry", File.ReadAllText(log));
        Assert.Equal("precious", File.ReadAllText(other));
    }

    /// <summary>
    ///     Test that --log refuses a hard link to an input file, which needs no privilege to create.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_LogIsHardLinkToInput_ThrowsAndKeepsInput()
    {
        // Arrange: a Markdown file and a hard link to it that is named as the log file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var log = LinkGate.Create(folder, LinkKind.HardLink, "run.log", "guide.md");

        // Act & Assert: the log file is refused, and the input is intact
        var exception = Assert.Throws<InvalidOperationException>(() => Context.Create([input, "--log", log]));
        Assert.Contains("is also an input file", exception.Message);
        Assert.Equal("# Guide\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that --log refuses an input file that it names through a linked folder, decided by file identity and never
    ///     by the text of the path (skipped where links cannot be made).
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_LogIsInputThroughALinkedFolder_ThrowsAndKeepsInput()
    {
        // Arrange: a Markdown file in a real folder, and the log named through a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("real/guide.md", "# Guide\n");
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");

        // Act & Assert: the log file is refused, and the input is intact
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Context.Create([input, "--log", Path.Join(linkFolder, "guide.md")]));
        Assert.Contains("is also an input file", exception.Message);
        Assert.Equal("# Guide\n", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that --log refuses a symbolic link to the output file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_LogIsSymbolicLinkToOutput_ThrowsAndKeepsOutput()
    {
        // Arrange: an existing output file and a symbolic link to it that is named as the log file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var output = folder.WriteText("out.pdf", "previous result");
        var log = LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "run.log", "out.pdf");

        // Act & Assert: the log file is refused, and the output is intact
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Context.Create([input, "-o", output, "--log", log]));
        Assert.Contains("is also the output file", exception.Message);
        Assert.Equal("previous result", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that --log refuses an output file that does not exist yet and has the same path as the log file.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_SamePathAsMissingOutput_Throws()
    {
        // Arrange: one path for the log file and for an output file that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var path = folder.PathOf("out.pdf");

        // Act & Assert: the same real path is refused although no file exists yet
        var exception = Assert.Throws<InvalidOperationException>(() => Context.Create(["-o", path, "--log", path]));
        Assert.Contains("is also the output file", exception.Message);
        Assert.False(File.Exists(path));
    }

    /// <summary>
    ///     Test that IsSameFile recognizes one file named in different ways: with dot segments, through a hard link,
    ///     through a link to its folder, and (where the volume ignores case) in another letter case.
    /// </summary>
    [Fact]
    public void Context_IsSameFile_DifferentNamesOfOneFile_ReturnsTrue()
    {
        // Arrange: a file, a hard link to it, and a link to its folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var file = folder.WriteText("real/input.md", "text");
        var hardLink = LinkGate.Create(folder, LinkKind.HardLink, "hard.md", "real/input.md");
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        using var context = Context.Create([]);

        // Act & Assert: every spelling names the same file
        Assert.True(context.IsSameFile(file, file));
        Assert.True(context.IsSameFile(file, Path.Join(folder.Path, "real", "..", "real", "input.md")));
        Assert.True(context.IsSameFile(file, hardLink));
        Assert.True(context.IsSameFile(file, Path.Join(linkFolder, "input.md")));
    }

    /// <summary>
    ///     Test that IsSameFile tells two different files apart, also when one of them does not exist yet.
    /// </summary>
    [Fact]
    public void Context_IsSameFile_DifferentFiles_ReturnsFalse()
    {
        // Arrange: two files with the same content, and a name that is not a file yet
        using var folder = ScratchDirectory.Create("printmark_test_");
        var first = folder.WriteText("first.md", "text");
        var second = folder.WriteText("second.md", "text");
        using var context = Context.Create([]);

        // Act & Assert: content does not matter, only the file
        Assert.False(context.IsSameFile(first, second));
        Assert.False(context.IsSameFile(first, folder.PathOf("missing.md")));
        Assert.True(context.IsSameFile(folder.PathOf("missing.md"), folder.PathOf("missing.md")));
    }

    /// <summary>
    ///     Test that IsSameFile reports a malformed path as an argument error.
    /// </summary>
    [Fact]
    public void Context_IsSameFile_MalformedPath_ThrowsArgumentException()
    {
        // Arrange
        using var context = Context.Create([]);

        // Act & Assert: a NUL character is not valid in a path
        Assert.ThrowsAny<ArgumentException>(() => context.IsSameFile("bad\0name", "other.md"));
    }

    /// <summary>
    ///     Test that FindPreflightConflict names the output or the input that a path would replace, finds nothing for
    ///     another file, and never compares an output with itself.
    /// </summary>
    [Fact]
    public void Context_FindPreflightConflict_InputProjectThemeOutputLogAndOther_NamesTheConflict()
    {
        // Arrange: an input, a project, a theme, an output, a log, and a results file, all different files
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var theme = folder.WriteText("brand.theme.yaml", "printmark-theme: 1\n");
        var output = folder.PathOf("out.pdf");
        var log = folder.PathOf("run.log");
        var results = folder.PathOf("results.trx");
        using var context = Context.Create(["--silent", input, project, "--theme", theme, "-o", output, "--log", log, "--results", results]);

        // Act & Assert: the files that the command line reads are one answer, each output is found by the others, and an
        // output is not in conflict with itself
        const string named = "is also an input file named on the command line";
        Assert.Equal(named, context.FindPreflightConflict(input, Context.OutputTarget.Output));
        Assert.Equal(named, context.FindPreflightConflict(project, Context.OutputTarget.Results));
        Assert.Equal(named, context.FindPreflightConflict(theme, Context.OutputTarget.Log));
        Assert.Equal("is also the log file", context.FindPreflightConflict(log, Context.OutputTarget.Results));
        Assert.Equal("is also the output file", context.FindPreflightConflict(output, Context.OutputTarget.Results));
        Assert.Equal("is also the output file", context.FindPreflightConflict(output, Context.OutputTarget.Log));
        Assert.Null(context.FindPreflightConflict(output, Context.OutputTarget.Output));
        Assert.Null(context.FindPreflightConflict(folder.PathOf("elsewhere.txt"), Context.OutputTarget.Results));
    }

    /// <summary>
    ///     Test that the Markdown files, the project files, and the theme files of the command line are in the read set
    ///     from the start (the preflight set), also through a hard link.
    /// </summary>
    [Fact]
    public void Context_Create_NamedInputs_ProjectThemeAndMarkdown_AreInTheReadSet()
    {
        // Arrange: a Markdown file, a project file, a theme file, a hard link to the Markdown file, and an unrelated file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var theme = folder.WriteText("brand.theme.yaml", "printmark-theme: 1\n");
        var hardLink = LinkGate.Create(folder, LinkKind.HardLink, "same.md", "guide.md");
        var other = folder.WriteText("other.txt", "text");

        // Act
        using var markdownRun = Context.Create(["--silent", input]);
        using var projectRun = Context.Create(["--silent", project, "--theme", theme]);

        // Assert: each named file and the hard link of one are read files; an unrelated file and a missing file are not
        Assert.True(markdownRun.Reads.Contains(markdownRun.Host, input));
        Assert.True(markdownRun.Reads.Contains(markdownRun.Host, hardLink));
        Assert.True(projectRun.Reads.Contains(projectRun.Host, project));
        Assert.True(projectRun.Reads.Contains(projectRun.Host, theme));
        Assert.False(markdownRun.Reads.Contains(markdownRun.Host, other));
        Assert.False(markdownRun.Reads.Contains(markdownRun.Host, folder.PathOf("missing.md")));
    }

    /// <summary>
    ///     Test that opening a log never touches what is at its path: the previous log stays whole until Finish, and the
    ///     entries are in a temporary file beside it that a killed run would leave (the crash is simulated by never calling
    ///     Finish or Dispose before looking).
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_ExistingLog_StaysUntouchedUntilFinish()
    {
        // Arrange: a previous log
        using var folder = ScratchDirectory.Create("printmark_test_");
        var log = folder.WriteText("run.log", "previous log\n");
        var context = Context.Create(["--silent", "--log", log]);
        try
        {
            // Act: write an entry; the run has not ended
            context.WriteLine("new entry");

            // Assert: the previous log is whole, and a temporary file named by FileScope holds the flushed entry
            Assert.Equal("previous log\n", File.ReadAllText(log));
            var temporaries = Directory.GetFiles(folder.Path).Where(file => Scope.IsTemporaryName(Path.GetFileName(file))).ToList();
            var temporary = Assert.Single(temporaries);
            Assert.Contains("new entry", ReadSharedText(temporary), StringComparison.Ordinal);
        }
        finally
        {
            context.Dispose();
        }

        // Assert: the end of the run replaced the log in one step, and no temporary file is left
        Assert.Equal("new entry", File.ReadAllText(log).Trim());
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that Finish refuses a log path that is a file the run read (here one that the library read, registered in
    ///     the read set): the file stays whole, no temporary file is left, and the run fails with exit code 1.
    /// </summary>
    [Fact]
    public void Context_Finish_LogIsAFileTheRunRead_RefusesKeepsTheFileAndLeavesNoTemp()
    {
        // Arrange: a picture that the run read, named as the log
        using var folder = ScratchDirectory.Create("printmark_test_");
        var picture = folder.WriteText("figure.png", "picture bytes");
        using var context = Context.Create(["--silent", "--log", picture]);
        context.WriteLine("entry");
        context.Reads.Add(context.Host, picture);

        // Act
        context.Finish();

        // Assert: refused, untouched, nothing left behind
        Assert.Equal(1, context.ExitCode);
        Assert.Equal("picture bytes", File.ReadAllText(picture));
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that Finish, when the log is refused after the PDF file was written (<see cref="Context.MarkPdfWritten"/>),
    ///     says that the PDF file was written and only the log was not; that a log that is the PDF file keeps the short
    ///     message; and that without a written PDF the short message is used.
    /// </summary>
    [Fact]
    public void Context_Finish_LogIsAFileTheRunRead_AfterThePdfWasWritten_SaysOnlyTheLogWasRefused()
    {
        // Arrange: a picture that the run read, and a PDF file that it wrote
        using var folder = ScratchDirectory.Create("printmark_test_");
        var picture = folder.WriteText("figure.png", "picture bytes");
        var pdf = folder.WriteText("out.pdf", "%PDF");
        var originalError = Console.Error;
        try
        {
            string Finish(string log, string? written)
            {
                using var error = new StringWriter();
                Console.SetError(error);
                using var context = Context.Create(["--log", log]);
                context.Reads.Add(context.Host, picture);
                context.Reads.Add(context.Host, pdf);
                if (written is not null)
                {
                    context.MarkPdfWritten(written);
                }

                context.Finish();
                Assert.Equal(1, context.ExitCode);
                return error.ToString();
            }

            // Act: the three cases
            var otherFile = Finish(picture, pdf);
            var thePdfItself = Finish(pdf, pdf);
            var noPdf = Finish(picture, null);

            // Assert: the long message names both files and the console; the other two are the short one
            Assert.Contains($"Error: The PDF file '{pdf}' was written, but the log file '{picture}' was not written because it is a file that the run read; the log entries are on the console", otherFile, StringComparison.Ordinal);
            Assert.Contains($"Error: The log file '{pdf}' was not written because it is a file that the run read", thePdfItself, StringComparison.Ordinal);
            Assert.DoesNotContain("was written, but", thePdfItself, StringComparison.Ordinal);
            Assert.Contains($"Error: The log file '{picture}' was not written because it is a file that the run read", noPdf, StringComparison.Ordinal);
            Assert.Equal("picture bytes", File.ReadAllText(picture));
            Assert.Equal("%PDF", File.ReadAllText(pdf));
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that a project run that ends before the load is over does not replace an existing file with the log (the
    ///     project might list it), keeps the file whole, and reports exit code 1; and that it still creates a new log.
    /// </summary>
    [Fact]
    public void Context_Finish_ProjectRunEndedBeforeTheLoad_ExistingFileIsKeptAndNewLogIsCreated()
    {
        // Arrange: a project run whose log is a file that the project would list, and one whose log is new
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var chapter = folder.WriteText("chapter.md", "# Chapter\n");
        var fresh = folder.PathOf("fresh.log");
        var kept = Context.Create(["--silent", project, "--log", chapter]);
        var created = Context.Create(["--silent", project, "--log", fresh]);
        kept.WriteLine("entry");
        created.WriteLine("entry");

        // Act: both runs end without having loaded the project
        kept.Finish();
        created.Finish();
        kept.Dispose();
        created.Dispose();

        // Assert: the existing file is whole and the run failed; the new log exists
        Assert.Equal(1, kept.ExitCode);
        Assert.Equal("# Chapter\n", File.ReadAllText(chapter));
        Assert.Equal(0, created.ExitCode);
        Assert.Equal("entry", File.ReadAllText(fresh).Trim());
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that once the load is over (every file the project reads is in the read set) the log replaces an existing
    ///     file that the run did not read.
    /// </summary>
    [Fact]
    public void Context_Finish_ProjectRunAfterTheLoad_LogReplacesAFileThatWasNotRead()
    {
        // Arrange: a project run with a previous log, whose load is over
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var log = folder.WriteText("run.log", "previous log\n");
        using var context = Context.Create(["--silent", project, "--log", log]);
        context.WriteLine("entry");
        context.MarkReadsComplete();

        // Act
        context.Finish();

        // Assert
        Assert.Equal(0, context.ExitCode);
        Assert.Equal("entry", File.ReadAllText(log).Trim());
    }

    /// <summary>
    ///     Test that Dispose without Finish ends the log like Finish: it replaces a log path that was not read and keeps a
    ///     file that was read, and neither throws.
    /// </summary>
    [Fact]
    public void Context_Dispose_WithoutFinish_CommitsTheLogUnlessTheTargetWasRead()
    {
        // Arrange: one run whose log path is free, and one whose log path is a file that the run read
        using var folder = ScratchDirectory.Create("printmark_test_");
        var free = folder.PathOf("free.log");
        var read = folder.WriteText("read.txt", "input text");
        var committed = Context.Create(["--silent", "--log", free]);
        var refused = Context.Create(["--silent", "--log", read]);
        committed.WriteLine("entry");
        refused.WriteLine("entry");
        refused.Reads.Add(refused.Host, read);

        // Act
        committed.Dispose();
        refused.Dispose();

        // Assert
        Assert.Equal("entry", File.ReadAllText(free).Trim());
        Assert.Equal("input text", File.ReadAllText(read));
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that WriteOutputFile refuses a target that is a file the run read, keeps the target, and leaves no temporary
    ///     file, and that it replaces a target that was not read and adds it to the read set.
    /// </summary>
    [Fact]
    public void Context_WriteOutputFile_TargetWasReadOrNot_RefusesOrReplaces()
    {
        // Arrange: a file that the run read, and a previous output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var read = folder.WriteText("included.md", "included text");
        var previous = folder.WriteText("out.pdf", "previous pdf");
        using var context = Context.Create(["--silent"]);
        context.Reads.Add(context.Host, read);

        // Act
        var refused = context.WriteOutputFile(context.Host, read, "new pdf"u8);
        var exitAfterRefusal = context.ExitCode;
        var written = context.WriteOutputFile(context.Host, previous, "new pdf"u8);

        // Assert: the read file is whole and the run failed; the other target is replaced and is a read file from now on
        Assert.False(refused);
        Assert.Equal(1, exitAfterRefusal);
        Assert.Equal("included text", File.ReadAllText(read));
        Assert.True(written);
        Assert.Equal("new pdf", File.ReadAllText(previous));
        Assert.True(context.Reads.Contains(context.Host, previous));
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
    }

    /// <summary>
    ///     Test that a log that names the path of an output that was written earlier in the run is refused at the end,
    ///     so one output never replaces another.
    /// </summary>
    [Fact]
    public void Context_Finish_LogIsTheOutputWrittenEarlier_IsRefusedAndKeepsTheOutput()
    {
        // Arrange: a project-style output written during the run, and a log that names the same path
        using var folder = ScratchDirectory.Create("printmark_test_");
        var path = folder.PathOf("out.pdf");
        using var context = Context.Create(["--silent", "--log", path]);
        context.WriteLine("entry");
        Assert.True(context.WriteOutputFile(context.Host, path, "pdf bytes"u8));

        // Act
        context.Finish();

        // Assert: the PDF file is whole, the log was refused, and the run failed
        Assert.Equal("pdf bytes", File.ReadAllText(path));
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Reads a file that another handle has open for writing.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The text of the file.</returns>
    private static string ReadSharedText(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    ///     Test that Dispose releases the file scope, so that a later use of the scope is refused.
    /// </summary>
    [Fact]
    public void Context_Dispose_ReleasesFileScope()
    {
        // Arrange
        var context = Context.Create([]);

        // Act
        context.Dispose();

        // Assert: the scope refuses every operation after the disposal
        Assert.Throws<ObjectDisposedException>(() => context.Files.Resolve("a.md"));
    }

    /// <summary>
    ///     Test that the file scope follows links and enforces no root by default, and resolves relative paths against
    ///     the working directory.
    /// </summary>
    [Fact]
    public void Context_Create_NoFileAccessOptions_ScopeIsTrustedOverWorkingDirectory()
    {
        // Act
        using var context = Context.Create([]);

        // Assert: follow mode, no roots, base folder is the working directory
        Assert.Equal(LinkMode.Follow, context.Files.LinkMode);
        Assert.Empty(context.Files.Roots);
        Assert.Equal(Path.GetFullPath(Environment.CurrentDirectory), context.Files.BaseDirectory);
    }

    /// <summary>
    ///     Test that --file-access selects the link mode, in any case, and that the last value wins.
    /// </summary>
    [Theory]
    [InlineData("follow", LinkMode.Follow)]
    [InlineData("WITHIN", LinkMode.Within)]
    [InlineData("Block", LinkMode.Block)]
    public void Context_Create_FileAccessFlag_SelectsLinkMode(string value, LinkMode expected)
    {
        // Act
        using var context = Context.Create(["--file-access", "follow", "--file-access", value]);

        // Assert
        Assert.Equal(expected, context.Files.LinkMode);
    }

    /// <summary>
    ///     Test that within and block default to one root, the working directory.
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessWithin_WithoutRoot_RootIsWorkingDirectory()
    {
        // Act
        using var within = Context.Create(["--file-access", "within"]);
        using var block = Context.Create(["--file-access", "block"]);

        // Assert: one root, the real path of the working directory
        Assert.Single(within.Files.Roots);
        Assert.Single(block.Files.Roots);
        Assert.Equal(within.Files.BaseDirectory, within.Files.Roots[0], PathIdentity.Comparer);
    }

    /// <summary>
    ///     Test that --allow-root alone implies the within mode, repeats, and resolves a relative root against the
    ///     working directory.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_ImpliesWithinWithEveryRoot()
    {
        // Arrange: two folders
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.CreateFolder("one");
        folder.CreateFolder("two");

        // Act
        using var context = Context.Create(["--allow-root", folder.PathOf("one"), "--allow-root", folder.PathOf("two")]);

        // Assert
        Assert.Equal(LinkMode.Within, context.Files.LinkMode);
        Assert.Equal(2, context.Files.Roots.Count);
    }

    /// <summary>
    ///     Test that an unknown --file-access value, or a missing one, is reported with the message of FileScope.
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessFlag_BadValue_ThrowsPathException()
    {
        // Act & Assert
        var unknown = Assert.Throws<PathException>(() => Context.Create(["--file-access", "everything"]));
        var missing = Assert.Throws<PathException>(() => Context.Create(["--file-access"]));
        Assert.Equal(
            "Option value 'everything' is not valid; --file-access takes follow, within, or block.",
            unknown.Message);
        Assert.Equal(
            "Option value '--file-access' is not valid; it needs a mode: follow, within, or block.",
            missing.Message);
    }

    /// <summary>
    ///     Test that the values of the earlier tool are refused with the value to write instead, in any case, and never
    ///     mapped to a mode.
    /// </summary>
    [Theory]
    [InlineData("any", "write follow instead of any.")]
    [InlineData("ROOTS", "write within instead of ROOTS.")]
    [InlineData("no-symlinks", "write block instead of no-symlinks (block also keeps files inside the allowed roots).")]
    [InlineData("roots,no-symlinks", "write block instead of roots,no-symlinks.")]
    [InlineData("no-symlinks,roots", "write block instead of no-symlinks,roots.")]
    public void Context_Create_FileAccessFlag_LegacyValue_IsRefusedWithTheReplacement(string value, string replacement)
    {
        // Act
        var exception = Assert.Throws<PathException>(() => Context.Create(["--file-access", value]));

        // Assert
        Assert.Equal(
            $"Option value '{value}' is not valid; --file-access takes follow, within, or block: {replacement}",
            exception.Message);
    }

    /// <summary>
    ///     Test that the next argument is the value of an option, whatever it looks like: an option of the tool in its
    ///     place is a bad mode or a missing root of FileScope, never a silent skip, while the other options of the tool
    ///     still see <c>--file-access</c> and <c>--allow-root</c> as options (a value they miss).
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessFlag_OptionAfterOption_TakesTheNextArgumentAsItsValue()
    {
        // Act
        var mode = Assert.Throws<PathException>(() => Context.Create(["--file-access", "--silent"]));
        var root = Assert.Throws<PathException>(() => Context.Create(["--allow-root", "--silent"]));
        var log = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--file-access", "within"]));

        // Assert
        Assert.Equal("Option value '--silent' is not valid; --file-access takes follow, within, or block.", mode.Message);
        Assert.Equal(
            "Path '--silent' does not exist; pass an existing regular file or folder as a root.",
            root.Message);
        Assert.Equal("--log requires a filename argument", log.Message);
    }

    /// <summary>
    ///     Test that --allow-root cannot be combined with --file-access follow, in either order, and needs a folder or
    ///     file.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_WithFollowOrWithoutValue_ThrowsPathException()
    {
        // Act & Assert
        var follow = Assert.Throws<PathException>(() =>
            Context.Create(["--file-access", "follow", "--allow-root", "."]));
        var followLast = Assert.Throws<PathException>(() =>
            Context.Create(["--allow-root", ".", "--file-access", "follow"]));
        var missing = Assert.Throws<PathException>(() => Context.Create(["--allow-root"]));
        const string Conflict = "Option value '--allow-root' is not valid; it cannot be used with --file-access follow.";
        Assert.Equal(Conflict, follow.Message);
        Assert.Equal(Conflict, followLast.Message);
        Assert.Equal("Option value '--allow-root' is not valid; it needs a folder or file.", missing.Message);
    }

    /// <summary>
    ///     Test that a root that does not exist is refused before any input is read.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_MissingFolder_ThrowsArgumentException()
    {
        // Arrange: a folder name that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");

        // Act & Assert: the scope refuses the root with a path error that the program reports as an error
        var exception = Assert.Throws<PathException>(() => Context.Create(["--allow-root", folder.PathOf("missing")]));
        Assert.Equal(PathFault.NotFound, exception.Fault);
        Assert.Contains("pass an existing regular file or folder as a root", exception.Message);
    }

    /// <summary>
    ///     Test that --allow-root accepts one file (#75): exactly that file is allowed, read-only, and neither its folder,
    ///     a sibling, nor a path below it is.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_File_AllowsExactlyThatFile()
    {
        // Arrange: a file that is a root, and its sibling
        using var folder = ScratchDirectory.Create("printmark_test_");
        var readme = folder.WriteText("repo/README.md", "readme");
        var sibling = folder.WriteText("repo/NOTES.md", "notes");

        // Act
        using var context = Context.Create(["--allow-root", readme]);

        // Assert: the file is read, and the contained scope refuses everything else
        Assert.Equal(LinkMode.Within, context.Files.LinkMode);
        Assert.Equal("readme", context.Files.ReadAllText(readme));
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => context.Files.ReadAllText(sibling)).Fault);
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => context.Files.ReadAllText(Path.Join(readme, "child"))).Fault);
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => context.Files.ReadAllText(folder.PathOf("repo"))).Fault);

        // Assert: the file of a file root is never written through the scope
        Assert.Equal(PathFault.Denied, Assert.Throws<PathAccessException>(() => context.Files.WriteAllText(readme, "changed")).Fault);
        Assert.Equal("readme", File.ReadAllText(readme));
    }

    /// <summary>
    ///     Test that a folder root and a file root together allow the folder and that one file, and that a root that is
    ///     neither a file nor a folder is refused.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_FolderAndFile_AllowsBoth()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var included = folder.WriteText("docs/a.md", "a");
        var readme = folder.WriteText("README.md", "readme");
        var other = folder.WriteText("NOTES.md", "notes");

        // Act
        using var context = Context.Create(["--allow-root", folder.PathOf("docs"), "--allow-root", readme]);

        // Assert
        Assert.Equal("a", context.Files.ReadAllText(included));
        Assert.Equal("readme", context.Files.ReadAllText(readme));
        var refusedOther = Assert.Throws<PathAccessException>(() => context.Files.ReadAllText(other));
        Assert.Equal(PathFault.OutsideRoots, refusedOther.Fault);
        Assert.Contains(other, refusedOther.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Test that within and block default to the working directory and the folder of each Markdown input, and that
    ///     a file in no such folder is refused.
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessWithin_MarkdownInput_FolderIsADefaultRoot()
    {
        // Arrange: an input in a folder other than the working directory, a file beside it, and a file elsewhere
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("book/chapter.md", "# C");
        var beside = folder.WriteText("book/beside.md", "b");
        var elsewhere = folder.WriteText("elsewhere/x.md", "x");

        // Act
        using var within = Context.Create(["--file-access", "within", input]);
        using var block = Context.Create(["--file-access", "block", input]);

        // Assert: the input's folder is readable, a third folder is not (no path text is compared)
        foreach (var context in new[] { within, block })
        {
            Assert.Equal("b", context.Files.ReadAllText(beside));
            Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => context.Files.ReadAllText(elsewhere)).Fault);
            Assert.Equal(2, context.Files.Roots.Count);
        }
    }

    /// <summary>
    ///     Test that the folder of the project file (whether given with --project or as an argument) is a default root
    ///     too, and that a theme file is not a document whose folder is opened.
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessWithin_ProjectFile_FolderIsADefaultRoot()
    {
        // Arrange: a project in another folder, a file beside it, a theme elsewhere, and a file beside the theme
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("docs/printmark.yaml", "files: []");
        var beside = folder.WriteText("docs/a.md", "a");
        var theme = folder.WriteText("themes/t.yaml", "name: t");
        var besideTheme = folder.WriteText("themes/asset.md", "t");

        // Act
        using var positional = Context.Create(["--file-access", "within", project, "--theme", theme]);
        using var named = Context.Create(["--file-access", "within", "--project", project]);

        // Assert
        foreach (var context in new[] { positional, named })
        {
            Assert.Equal("a", context.Files.ReadAllText(beside));
        }

        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => positional.Files.ReadAllText(besideTheme)).Fault);
    }

    /// <summary>
    ///     Test that an explicit --allow-root replaces the default roots: the folder of an input is not opened by it.
    /// </summary>
    [Fact]
    public void Context_Create_ExplicitAllowRoot_ReplacesTheDefaultRoots()
    {
        // Arrange: an input in one folder and a root in another
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("book/chapter.md", "# C");
        var beside = folder.WriteText("book/beside.md", "b");
        var allowed = folder.WriteText("allowed/a.md", "a");

        // Act
        using var context = Context.Create([input, "--allow-root", folder.PathOf("allowed")]);

        // Assert
        Assert.Equal("a", context.Files.ReadAllText(allowed));
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => context.Files.ReadAllText(beside)).Fault);
        Assert.Single(context.Files.Roots);
    }

    /// <summary>
    ///     Test that an input in a folder that does not exist is refused up front in a contained run, with the message of
    ///     FileScope that names the input, and that an empty argument never reaches FileScope.
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessWithin_MissingInputFolder_NamesTheSourceFile()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.PathOf("missing/chapter.md");

        // Act
        var exception = Assert.Throws<PathException>(() => Context.Create(["--file-access", "within", input]));
        using var empty = Context.Create(["--file-access", "within", string.Empty]);

        // Assert: the fault is NotFound, the message names the file that the command line gave, and an empty input is
        // still an input that the compile command reports later
        Assert.Equal(PathFault.NotFound, exception.Fault);
        Assert.Contains(input, exception.Message);
        Assert.Equal([string.Empty], empty.InputFiles);
    }

    /// <summary>
    ///     Test that a nested root that is reached through a link is refused when the run starts, naming the link, while a
    ///     nested root that is a real folder is accepted in either order.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_NestedRootThroughALink_IsRefusedWhenTheRunStarts()
    {
        // Arrange: a root with a real nested folder, and a link inside it that leaves it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.CreateFolder("docs/shared");
        folder.CreateFolder("outside/styles");
        LinkGate.Create(folder, LinkGate.FolderKind, "docs/vendor", "outside");
        var docs = folder.PathOf("docs");

        // Act: a real nested folder is accepted, in either order
        using var outerFirst = Context.Create(["--allow-root", docs, "--allow-root", folder.PathOf("docs/shared")]);
        using var nestedFirst = Context.Create(["--allow-root", folder.PathOf("docs/shared"), "--allow-root", docs]);

        // Act: the nested root through the link is refused, by either mode
        var nested = folder.PathOf("docs/vendor/styles");
        var within = Assert.Throws<PathAccessException>(() => Context.Create(["--allow-root", docs, "--allow-root", nested]));
        var block = Assert.Throws<PathAccessException>(() => Context.Create(["--file-access", "block", "--allow-root", docs, "--allow-root", nested]));

        // Assert: both are FileScope's own refusals of the nested root at scope creation, each with its fault and a message
        // that names the root and the link that it is reached through (the tool reports them as expected errors)
        Assert.Equal(PathFault.OutsideRoots, within.Fault);
        Assert.Equal(PathFault.LinkRefused, block.Fault);
        foreach (var refused in new[] { within, block })
        {
            Assert.Contains(nested, refused.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("vendor", refused.Message, StringComparison.Ordinal);
            Assert.Contains("name the root by its real path", refused.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the host scope is a trusted scope over the same base folder as the content scope, by default and
    ///     whatever the file access options make of the content scope.
    /// </summary>
    [Fact]
    public void Context_Create_HostScope_IsTrustedOverTheBaseFolderOfTheContentScope()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.CreateFolder("root");

        // Act
        using var byDefault = Context.Create([]);
        using var confined = Context.Create(["--file-access", "block", "--allow-root", folder.PathOf("root")]);

        // Assert: the host scope follows links and enforces no root, with the base folder of the content scope
        foreach (var context in new[] { byDefault, confined })
        {
            Assert.NotSame(context.Files, context.Host);
            Assert.Equal(LinkMode.Follow, context.Host.LinkMode);
            Assert.Empty(context.Host.Roots);
            Assert.Equal(context.Files.BaseDirectory, context.Host.BaseDirectory, PathIdentity.Comparer);
        }

        Assert.Equal(LinkMode.Block, confined.Files.LinkMode);
        Assert.Single(confined.Files.Roots);
    }

    /// <summary>
    ///     Test that Dispose releases both scopes, so that a later use of either is refused.
    /// </summary>
    [Fact]
    public void Context_Dispose_ReleasesTheContentScopeAndTheHostScope()
    {
        // Arrange
        var context = Context.Create([]);

        // Act
        context.Dispose();
        context.Dispose();

        // Assert: both scopes refuse every operation after the disposal
        Assert.Throws<ObjectDisposedException>(() => context.Files.Resolve("a.md"));
        Assert.Throws<ObjectDisposedException>(() => context.Host.Resolve("a.md"));
    }

    /// <summary>
    ///     Test that the log file is a host output: it is opened outside the allowed roots, which confine the content only.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OutsideAllowedRoots_IsOpenedThroughTheHostScope()
    {
        // Arrange: a root, and a log file outside it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.CreateFolder("root");
        var log = folder.PathOf("outside/run.log");

        // Act
        using (var context = Context.Create(["--silent", "--allow-root", folder.PathOf("root"), "--log", log]))
        {
            context.WriteLine("kept");
        }

        // Assert
        Assert.Equal("kept", File.ReadAllText(log).Trim());
    }

    /// <summary>
    ///     Test that two paths are compared through the host scope, so that the same file is recognized also outside the
    ///     allowed roots, where the content scope would refuse the question.
    /// </summary>
    [Fact]
    public void Context_IsSameFile_OutsideAllowedRoots_IsAnsweredByTheHostScope()
    {
        // Arrange: a file outside the only root, spelled in two ways
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.CreateFolder("root");
        var file = folder.WriteText("outside/a.pdf", "x");
        using var context = Context.Create(["--allow-root", folder.PathOf("root")]);

        // Act & Assert
        Assert.True(context.IsSameFile(file, folder.PathOf("outside/../outside/a.pdf")));
        Assert.False(context.IsSameFile(file, folder.PathOf("outside/b.pdf")));
    }

    /// <summary>
    ///     Test that the project, strict, theme, PDF/A, and attachment settings are unset or empty by default.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ProjectOptionsAreUnset()
    {
        // Act
        using var context = Context.Create([]);

        // Assert
        Assert.Empty(context.ProjectFiles);
        Assert.Empty(context.Meta);
        Assert.False(context.Strict);
        Assert.Empty(context.ThemeFiles);
        Assert.Null(context.PdfA);
        Assert.Null(context.AttachSources);
        Assert.Null(context.PandocBaseDefaultsFile);
    }

    /// <summary>
    ///     Test that --project values and positional YAML files are project files, and Markdown files stay inputs.
    /// </summary>
    [Fact]
    public void Context_Create_ProjectFlagAndYamlArguments_AreProjectFilesInOrder()
    {
        // Act
        using var context = Context.Create(["--project", "a.yaml", "b.YML", "c.md", "d.yml"]);

        // Assert: the extension decides in any letter case, and the order of the command line is kept
        Assert.Equal(["a.yaml", "b.YML", "d.yml"], context.ProjectFiles);
        Assert.Equal(["c.md"], context.InputFiles);
    }

    /// <summary>
    ///     Test that --project and --theme need a value and do not take another option in its place.
    /// </summary>
    [Theory]
    [InlineData("--project", "a project file argument")]
    [InlineData("--theme", "a theme file argument")]
    public void Context_Create_ProjectOrThemeFlag_WithoutValue_ThrowsArgumentException(string option, string description)
    {
        // Act & Assert: the option at the end, and an option of the tool in place of the value
        var missing = Assert.Throws<ArgumentException>(() => Context.Create([option]));
        var swallowed = Assert.Throws<ArgumentException>(() => Context.Create([option, "--strict"]));
        Assert.Equal($"{option} requires {description}", missing.Message);
        Assert.Equal($"{option} requires {description}", swallowed.Message);
    }

    /// <summary>
    ///     Test that --meta splits at the first equals sign and keeps the options in command-line order.
    /// </summary>
    [Fact]
    public void Context_Create_MetaFlag_SplitsAtFirstEqualsAndKeepsOrder()
    {
        // Act
        using var context = Context.Create(["--meta", "version=1.2=3", "--meta", " author.0.name =Z", "--meta", "empty="]);

        // Assert: the key is trimmed and the value is everything after the first equals sign
        Assert.Equal(
            [("version", "1.2=3"), ("author.0.name", "Z"), ("empty", string.Empty)],
            context.Meta.Select(pair => (pair.Key, pair.Value)));
    }

    /// <summary>
    ///     Test that a --meta value without a key, without an equals sign, or without a value is rejected.
    /// </summary>
    [Theory]
    [InlineData("--meta", "plain", "--meta requires key=value, not 'plain'")]
    [InlineData("--meta", "=x", "--meta requires key=value, not '=x'")]
    [InlineData("--meta", "  =x", "--meta requires key=value, not '  =x'")]
    [InlineData("--meta", "--strict", "--meta requires a key=value argument")]
    public void Context_Create_MetaFlag_BadValue_ThrowsArgumentException(string option, string value, string message)
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([option, value]));
        Assert.Equal(message, exception.Message);
    }

    /// <summary>
    ///     Test that --strict sets the strict flag.
    /// </summary>
    [Fact]
    public void Context_Create_StrictFlag_SetsStrict()
    {
        // Act
        using var context = Context.Create(["--strict"]);

        // Assert
        Assert.True(context.Strict);
    }

    /// <summary>
    ///     Test that every --theme option adds a theme file, in command-line order.
    /// </summary>
    [Fact]
    public void Context_Create_ThemeFlag_Repeated_KeepsThemeFilesInOrder()
    {
        // Act
        using var context = Context.Create(["--theme", "t1.yaml", "a.md", "--theme", "t2.yaml"]);

        // Assert: a theme file is not an input file, even though it ends with .yaml
        Assert.Equal(["t1.yaml", "t2.yaml"], context.ThemeFiles);
        Assert.Equal(["a.md"], context.InputFiles);
        Assert.Empty(context.ProjectFiles);
    }

    /// <summary>
    ///     Test that --pdfa takes none, a3a, a3b, and a3u in any letter case.
    /// </summary>
    [Theory]
    [InlineData("none", PdfALevel.None)]
    [InlineData("a3a", PdfALevel.A3a)]
    [InlineData("A3B", PdfALevel.A3b)]
    [InlineData("a3U", PdfALevel.A3u)]
    public void Context_Create_PdfAFlag_KnownLevel_SetsLevel(string value, PdfALevel expected)
    {
        // Act
        using var context = Context.Create(["--pdfa", value]);

        // Assert
        Assert.Equal(expected, context.PdfA);
    }

    /// <summary>
    ///     Test that an unknown PDF/A level, or a missing one, is rejected with a message that names the choices.
    /// </summary>
    [Fact]
    public void Context_Create_PdfAFlag_UnknownOrMissingValue_ThrowsArgumentException()
    {
        // Act & Assert
        var unknown = Assert.Throws<ArgumentException>(() => Context.Create(["--pdfa", "x1"]));
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["--pdfa"]));
        Assert.Equal("--pdfa requires 'none', 'a3a', 'a3b', or 'a3u', not 'x1'", unknown.Message);
        Assert.Equal("--pdfa requires a level argument", missing.Message);
    }

    /// <summary>
    ///     Test that --attach-sources sets the flag and that it is unset otherwise.
    /// </summary>
    [Fact]
    public void Context_Create_AttachSourcesFlag_SetsTrue()
    {
        // Act
        using var given = Context.Create(["--attach-sources"]);
        using var absent = Context.Create([]);

        // Assert
        Assert.True(given.AttachSources);
        Assert.Null(absent.AttachSources);
    }

    /// <summary>
    ///     Test that --system-fonts sets the flag and that it is off otherwise.
    /// </summary>
    [Fact]
    public void Context_Create_SystemFontsFlag_SetsTrue()
    {
        // Act
        using var given = Context.Create(["--system-fonts"]);
        using var absent = Context.Create([]);

        // Assert
        Assert.True(given.SystemFonts);
        Assert.False(absent.SystemFonts);
    }

    /// <summary>
    ///     Test that --pandoc-base takes working and defaults-file in any letter case and is unset otherwise.
    /// </summary>
    [Theory]
    [InlineData("working", false)]
    [InlineData("Defaults-File", true)]
    public void Context_Create_PandocBaseFlag_KnownBase_SetsChoice(string value, bool expected)
    {
        // Act
        using var given = Context.Create(["--pandoc-base", value]);
        using var absent = Context.Create([]);

        // Assert
        Assert.Equal(expected, given.PandocBaseDefaultsFile);
        Assert.Null(absent.PandocBaseDefaultsFile);
    }

    /// <summary>
    ///     Test that an unknown base, a missing one, and another option in its place are rejected with a message that
    ///     names the choices; the last value wins when the option is repeated.
    /// </summary>
    [Fact]
    public void Context_Create_PandocBaseFlag_UnknownOrMissingValue_ThrowsArgumentException()
    {
        // Act & Assert
        var unknown = Assert.Throws<ArgumentException>(() => Context.Create(["--pandoc-base", "project"]));
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["--pandoc-base"]));
        var swallowed = Assert.Throws<ArgumentException>(() => Context.Create(["--pandoc-base", "--strict"]));
        Assert.Equal("--pandoc-base requires 'working' or 'defaults-file', not 'project'", unknown.Message);
        Assert.Equal("--pandoc-base requires a base argument", missing.Message);
        Assert.Equal("--pandoc-base requires a base argument", swallowed.Message);
        using var repeated = Context.Create(["--pandoc-base", "working", "--pandoc-base", "defaults-file"]);
        Assert.True(repeated.PandocBaseDefaultsFile);
    }
}


