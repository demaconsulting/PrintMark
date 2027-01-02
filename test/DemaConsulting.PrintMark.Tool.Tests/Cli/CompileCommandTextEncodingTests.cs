using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the text inputs of the CompileCommand class: a Markdown file that is not valid UTF-8 (the file that
///     Windows PowerShell 5.1 leaves when it appends UTF-16LE to a UTF-8 file) is a warning with the file, line, and byte
///     offset that <c>--strict</c> turns into an error, a UTF-16 file with a byte order mark is converted with a note, a
///     file of a fenced <c>include=</c> is reported at the fence, and <c>--severity</c> applies to the codes.
/// </summary>
[Collection("Sequential")]
public class CompileCommandTextEncodingTests
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>
    ///     The result of running the command: exit code, standard output, and standard error.
    /// </summary>
    /// <param name="ExitCode">The exit code of the context.</param>
    /// <param name="Output">What the command wrote to standard output.</param>
    /// <param name="Error">What the command wrote to standard error.</param>
    private sealed record RunResult(int ExitCode, string Output, string Error);

    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    /// <summary>
    ///     The file of the issue: UTF-8 with a byte order mark, then UTF-16LE lines that PowerShell 5.1 appended.
    /// </summary>
    private static byte[] PowerShellMix() =>
        Join(Utf8Bom, Ascii("# Report\r\n"), Encoding.Unicode.GetBytes("The following reports are ready\r\n"));

    private static RunResult Run(params string[] args)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);

            using var context = Context.Create(args);
            CompileCommand.Run(context);
            context.Finish();
            return new RunResult(context.ExitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the file of the issue is a warning that names the file, the line, and the byte offset, with the UTF-16LE
    ///     hint, and that the run still succeeds and writes the PDF file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MarkdownThatMixesUtf8AndUtf16_WarnsAndStillWritesThePdf()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("report.md", PowerShellMix());
        var target = Path.Join(folder.Path, "out.pdf");

        // Act
        var result = Run(Path.Join(folder.Path, "report.md"), "--output", target);

        // Assert: exit code 0, the warning with file:line, the offset, and the hint; the PDF exists
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Warning: ", result.Error, StringComparison.Ordinal);
        Assert.Contains("report.md:2: PM0055: ", result.Error, StringComparison.Ordinal);
        Assert.Contains("it has a NUL byte at line 2, byte offset 14; the text looks like UTF-16LE (alternating NUL bytes). Save the file as UTF-8.", result.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(target));
    }

    /// <summary>
    ///     Test that <c>--strict</c> turns the warning into an error that fails the run and writes no file, for Markdown files
    ///     and for a project, and that <c>--severity</c> beats strict mode in both directions.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_StrictMakesTheEncodingWarningAnErrorAndSeverityOverridesIt()
    {
        // Arrange: a Markdown file, and a project that lists it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("report.md", PowerShellMix());
        var markdown = Path.Join(folder.Path, "report.md");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [report.md]\n");
        var target = Path.Join(folder.Path, "out.pdf");

        // Act
        var strict = Run(markdown, "--strict", "--output", target);
        var strictWritten = File.Exists(target);
        var viaProject = Run(project, "--strict", "--output", target);
        var lowered = Run(markdown, "--strict", "--severity", "PM0055=info", "--output", target);
        var raised = Run(markdown, "--severity", "PM0055=error", "--output", Path.Join(folder.Path, "raised.pdf"));

        // Assert: an error and exit code 1 with no file; the override makes it a note that does not fail, or an error
        Assert.Equal(1, strict.ExitCode);
        Assert.Contains("Error: ", strict.Error, StringComparison.Ordinal);
        Assert.Contains("report.md:2: PM0055: ", strict.Error, StringComparison.Ordinal);
        Assert.False(strictWritten);
        Assert.Equal(1, viaProject.ExitCode);
        Assert.Contains("PM0055: ", viaProject.Error, StringComparison.Ordinal);
        Assert.Equal(0, lowered.ExitCode);
        Assert.Contains("Info: ", lowered.Output, StringComparison.Ordinal);
        Assert.Contains("PM0055: ", lowered.Output, StringComparison.Ordinal);
        Assert.Equal(1, raised.ExitCode);
        Assert.False(File.Exists(Path.Join(folder.Path, "raised.pdf")));
    }

    /// <summary>
    ///     Test that a file with a NUL byte, and a file with a lone invalid byte, are reported at their line in strict mode.
    /// </summary>
    [Theory]
    [InlineData(0, "a NUL byte")]
    [InlineData(0xE9, "an invalid byte 0xE9")]
    public void CompileCommand_Run_NulOrInvalidByte_IsReportedAtItsLineInStrictMode(int value, string reason)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("a.md", Join(Ascii("# A\n\nCaf"), [(byte)value], Ascii("\n")));

        // Act
        var result = Run(Path.Join(folder.Path, "a.md"), "--strict", "--output", Path.Join(folder.Path, "a.pdf"));

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"a.md:3: PM0055: Input file", result.Error, StringComparison.Ordinal);
        Assert.Contains($"{reason} at line 3, byte offset 8", result.Error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a UTF-16LE file and a UTF-16BE file with a byte order mark are accepted and converted: the note PM0056 is
    ///     printed (not a warning, so strict mode does not fail) and the PDF file is written.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileCommand_Run_Utf16WithAByteOrderMark_IsConvertedWithANote(bool bigEndian)
    {
        // Arrange
        var encoding = new UnicodeEncoding(bigEndian, true);
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("wide.md", Join(encoding.GetPreamble(), encoding.GetBytes("# Wide\n\nCaf\u00E9.\n")));
        var target = Path.Join(folder.Path, "wide.pdf");

        // Act
        var result = Run(Path.Join(folder.Path, "wide.md"), "--strict", "--output", target);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Info: ", result.Output, StringComparison.Ordinal);
        Assert.Contains($"PM0056: Input file", result.Output, StringComparison.Ordinal);
        Assert.Contains(bigEndian ? "is UTF-16BE text" : "is UTF-16LE text", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0055", result.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(target));
    }

    /// <summary>
    ///     Test that a bad file that a fence with <c>include=</c> shows is reported at the Markdown file and the line of the
    ///     fence, names the included file, and fails a strict run.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_IncludedFileThatIsNotUtf8_IsReportedAtTheFenceAndFailsAStrictRun()
    {
        // Arrange: a Markdown file whose fence on line 3 includes a log that PowerShell 5.1 wrote
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("guide.md", "# Guide\n\n```text {include=\"build.log\"}\n```\n");
        folder.Write("build.log", PowerShellMix());

        // Act: the working directory is the folder of the document, as it is for a person who runs the tool there. The base
        // folder of the file scope is the working directory, and a file on another volume than the working directory cannot
        // be read through it, so the test must not depend on where the temporary folder is. The paths are relative, so the
        // messages name the files as the run was given them
        RunResult lenient;
        RunResult strict;
        var originalDirectory = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = folder.Path;
            lenient = Run("guide.md", "--output", "lenient.pdf");
            strict = Run("guide.md", "--strict", "--output", "strict.pdf");
        }
        finally
        {
            Environment.CurrentDirectory = originalDirectory;
        }

        // Assert: a warning that names both files and the line of the fence; an error when strict, with no PDF file
        Assert.Equal(0, lenient.ExitCode);
        Assert.Contains("guide.md:3: PM0055: The included file 'build.log' is not valid UTF-8 text", lenient.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "lenient.pdf")));
        Assert.Equal(1, strict.ExitCode);
        Assert.Contains("Error: ", strict.Error, StringComparison.Ordinal);
        Assert.Contains("guide.md:3: PM0055: The included file 'build.log'", strict.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }
}
