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
    ///     Test that FindCollision names the file that a report file would destroy, and finds nothing for another file.
    /// </summary>
    [Fact]
    public void Context_FindCollision_InputOutputLogAndOther_NamesTheCollision()
    {
        // Arrange: an input, an output, and a log, all different files
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", "# Guide\n");
        var output = folder.PathOf("out.pdf");
        var log = folder.PathOf("run.log");
        using var context = Context.Create([input, "-o", output, "--log", log]);

        // Act & Assert: each role is found by its own file, and an unrelated file collides with nothing
        Assert.Equal("the file is also an input file", context.FindCollision(input));
        Assert.Equal("the file is also the output file", context.FindCollision(output));
        Assert.Equal("the file is also the log file", context.FindCollision(log));
        Assert.Null(context.FindCollision(folder.PathOf("results.trx")));
    }

    /// <summary>
    ///     Test that FindCollision also names a project file and a theme file of the command line, because a report
    ///     file would replace them.
    /// </summary>
    [Fact]
    public void Context_FindCollision_ProjectFileAndThemeFile_NamesTheCollision()
    {
        // Arrange: a project file and a theme file as arguments
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var theme = folder.WriteText("brand.theme.yaml", "page: {}\n");
        using var context = Context.Create([project, "--theme", theme]);

        // Act & Assert
        Assert.Equal("the file is also a project file", context.FindCollision(project));
        Assert.Equal("the file is also a theme file", context.FindCollision(theme));
    }

    /// <summary>
    ///     Test that after a log replaced a symbolic link, the former target is not taken for the log, while the log
    ///     path itself still is.
    /// </summary>
    [Fact]
    public void Context_FindCollision_LogReplacedSymbolicLink_TargetIsNotTheLog()
    {
        // Arrange: a file and a symbolic link to it that is named as the log file; opening the log replaces the link
        using var folder = ScratchDirectory.Create("printmark_test_");
        var target = folder.WriteText("other.txt", "precious");
        var log = LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "run.log", "other.txt");
        using var context = Context.Create(["--silent", "--log", log]);

        // Act & Assert: the target is only a safe file now, the log is the new file at the link path, and the target is intact
        Assert.Null(context.FindCollision(target));
        Assert.Equal("the file is also the log file", context.FindCollision(log));
        Assert.Equal("precious", File.ReadAllText(target));
    }

    /// <summary>
    ///     Test that a log file whose opening is deferred (a run with a project file) is refused when it names a file
    ///     of the loaded project, is opened with the entries written so far otherwise, and that nothing is created before.
    /// </summary>
    [Fact]
    public void Context_OpenPendingLog_ProjectRun_ComparesThenOpensWithEarlierEntries()
    {
        // Arrange: a project run with a log; the log is not created yet, and an early entry is written
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var input = folder.WriteText("a.md", "text\n");
        var log = folder.PathOf("run.log");
        using var context = Context.Create(["--silent", project, "--log", log]);
        context.WriteLine("early entry");
        var createdBefore = File.Exists(log);

        // Act: a project input that is the log is a collision; another input is not
        using var other = Context.Create(["--silent", project, "--log", input]);
        var collision = other.OpenPendingLog([input]);
        var opened = context.OpenPendingLog([input]);
        context.WriteLine("late entry");

        // Assert: the log was created only by the opening, holds both entries in order, and the colliding file is unchanged
        Assert.False(createdBefore);
        Assert.Equal("the file is also a file of the project", collision);
        Assert.Equal("text\n", File.ReadAllText(input));
        Assert.Null(opened);
        context.Dispose();
        Assert.Equal("early entry\nlate entry\n", File.ReadAllText(log).Replace("\r\n", "\n"));
    }

    /// <summary>
    ///     Test that the log of a run with a theme file is deferred like the log of a run with a project file (the files that
    ///     a theme extends are known only when it is loaded): nothing is created before the opening, a file that the load
    ///     found is refused, and otherwise the log is opened with the entries written so far.
    /// </summary>
    [Fact]
    public void Context_OpenPendingLog_ThemeRun_DefersAndComparesWithTheFilesThatThemesExtend()
    {
        // Arrange: a run with a theme file and a log; an early entry is written
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("a.md", "text\n");
        var theme = folder.WriteText("top.yaml", "printmark-theme: 1\nextends: base.yaml\n");
        var parent = folder.WriteText("base.yaml", "printmark-theme: 1\n");
        var log = folder.PathOf("run.log");
        using var context = Context.Create(["--silent", input, "--theme", theme, "--log", log]);
        context.WriteLine("early entry");
        var createdBefore = File.Exists(log);

        // Act: a log that is the parent of the theme is a collision once the load found it; the first log is not
        using var other = Context.Create(["--silent", input, "--theme", theme, "--log", parent]);
        var collision = other.OpenPendingLog([parent]);
        var opened = context.OpenPendingLog([parent]);
        context.Dispose();

        // Assert
        Assert.False(createdBefore);
        Assert.Equal("the file is also a file of the project", collision);
        Assert.Equal("printmark-theme: 1\n", File.ReadAllText(parent));
        Assert.Null(opened);
        Assert.Equal("early entry", File.ReadAllText(log).Trim());
    }

    /// <summary>
    ///     Test that a deferred log that was never opened by the command is not opened by Dispose, because its path was
    ///     never compared with the files of the project: the entries stay unwritten and nothing is created.
    /// </summary>
    [Fact]
    public void Context_Dispose_PendingLog_DoesNotOpenTheLog()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\n");
        var log = folder.PathOf("run.log");
        var context = Context.Create(["--silent", project, "--log", log]);
        context.WriteLine("only entry");

        // Act
        context.Dispose();

        // Assert
        Assert.False(File.Exists(log));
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
    ///     Test that an unknown --file-access value, or a missing one, is reported with the three choices.
    /// </summary>
    [Fact]
    public void Context_Create_FileAccessFlag_BadValue_ThrowsArgumentException()
    {
        // Act & Assert
        var unknown = Assert.Throws<ArgumentException>(() => Context.Create(["--file-access", "everything"]));
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["--file-access"]));
        Assert.Equal(
            "Option value 'everything' is not valid; --file-access takes follow, within, or block.",
            unknown.Message);
        Assert.Contains("--file-access requires a mode argument", missing.Message);
    }

    /// <summary>
    ///     Test that --allow-root cannot be combined with --file-access follow, and needs a folder.
    /// </summary>
    [Fact]
    public void Context_Create_AllowRootFlag_WithFollowOrWithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var follow = Assert.Throws<ArgumentException>(() =>
            Context.Create(["--file-access", "follow", "--allow-root", "."]));
        var missing = Assert.Throws<ArgumentException>(() => Context.Create(["--allow-root"]));
        Assert.Equal(
            "Option value '--allow-root' is not valid; it cannot be used with --file-access follow.",
            follow.Message);
        Assert.Contains("--allow-root requires a folder argument", missing.Message);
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


