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

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the CompileCommand class.
/// </summary>
/// <remarks>
///     The tests run the command on a context built from real arguments and files in a temporary folder, capture
///     the console, and read the written PDF file back with the PDF library.
/// </remarks>
[Collection("Sequential")]
public class CompileCommandTests
{
    /// <summary>
    ///     A small document with one heading and one sentence.
    /// </summary>
    private const string Guide = "# Guide\n\nHello world.\n";

    /// <summary>
    ///     A document with a table, which the compiler cannot render and reports as a warning.
    /// </summary>
    private const string TableDocument = "# Table\n\n<div>block</div>\n";

    /// <summary>
    ///     The result of running the command: exit code, standard output, and standard error.
    /// </summary>
    /// <param name="ExitCode">The exit code of the context.</param>
    /// <param name="Output">What the command wrote to standard output.</param>
    /// <param name="Error">What the command wrote to standard error.</param>
    private sealed record RunResult(int ExitCode, string Output, string Error);

    /// <summary>
    ///     Runs the command on a context created from arguments, capturing the console.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and the captured output.</returns>
    private static RunResult Run(params string[] args) => RunWith(null, args);

    /// <summary>
    ///     Runs the command with a given compile function on a context created from arguments, capturing the console.
    /// </summary>
    /// <param name="compile">The compile function, or <see langword="null"/> for the library.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and the captured output.</returns>
    private static RunResult RunWith(CompileCommand.CompileFunction? compile, params string[] args)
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
            if (compile is null)
            {
                CompileCommand.Run(context);
            }
            else
            {
                CompileCommand.Run(context, compile);
            }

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
    ///     A compile function that reports an error, a warning, and a note, as the library does for no Markdown today.
    /// </summary>
    /// <param name="sources">The Markdown sources.</param>
    /// <param name="options">The compile options.</param>
    /// <param name="result">Receives the three diagnostics.</param>
    /// <returns>Some bytes that must never be written.</returns>
    private static byte[] CompileWithError(
        IReadOnlyList<MarkdownSource> sources,
        CompileOptions options,
        out CompileResult result)
    {
        result = new CompileResult(
            [
                new Diagnostic(DiagnosticSeverity.Error, "PM9999", "Something failed", sources[0].Name, 3),
                new Diagnostic(DiagnosticSeverity.Warning, "PM9998", "Something is doubtful", null, null),
                new Diagnostic(DiagnosticSeverity.Info, "PM9997", "Something is noted", sources[0].Name, null)
            ],
            1);
        return [1, 2, 3];
    }

    /// <summary>
    ///     Test that a compilation with an error diagnostic reports every diagnostic on its channel, exits with 1,
    ///     and writes no output file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ErrorDiagnostic_ReportsOnStderrExitsOneAndWritesNothing()
    {
        // Arrange: an input file and a compile function that reports an error, a warning, and a note
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        // Act: compile it
        var result = RunWith(CompileWithError, input, "-o", output);

        // Assert: the error and the warning are on standard error, the note is on standard output, the exit code
        // is 1, and no file was written
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"Error: {input}:3: PM9999: Something failed", result.Error);
        Assert.Contains("Warning: PM9998: Something is doubtful", result.Error);
        Assert.Contains($"Error: '{output}' was not written because the compilation failed", result.Error);
        Assert.Contains($"Info: {input}: PM9997: Something is noted", result.Output);
        Assert.DoesNotContain("Wrote", result.Output);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a compilation with an error diagnostic leaves an output file that already exists untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ErrorDiagnostic_ExistingOutputUntouched()
    {
        // Arrange: an input file, an output file with other content, and a compile function that reports an error
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.WriteText("guide.pdf", "previous content");

        // Act: compile it
        var result = RunWith(CompileWithError, input, "-o", output);

        // Assert: exit code 1, the output is exactly as it was, and no temporary file remains
        Assert.Equal(1, result.ExitCode);
        Assert.Equal("previous content", File.ReadAllText(output));
        Assert.Equal(["guide.md", "guide.pdf"], EntryNames(folder));
    }

    /// <summary>
    ///     Runs a function with the <c>SOURCE_DATE_EPOCH</c> environment variable set, restoring it afterwards.
    /// </summary>
    /// <typeparam name="T">The result type of the function.</typeparam>
    /// <param name="value">The value of the variable, or <see langword="null"/> to remove it.</param>
    /// <param name="action">The function to run.</param>
    /// <returns>The result of the function.</returns>
    private static T WithSourceDateEpoch<T>(string? value, Func<T> action)
    {
        var original = Environment.GetEnvironmentVariable(CompileCommand.SourceDateEpochVariable);
        try
        {
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, value);
            return action();
        }
        finally
        {
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, original);
        }
    }

    /// <summary>
    ///     Test that a null context is rejected.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_NullContext_ThrowsArgumentNullException()
    {
        // Act & Assert: a null context is a programming error
        Assert.Throws<ArgumentNullException>(() => CompileCommand.Run(null!));
    }

    /// <summary>
    ///     Test that one Markdown file becomes a PDF file and the page count is reported.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OneFile_WritesPdfAndReportsPageCount()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        // Act: compile it
        var result = Run(input, "--output", output);

        // Assert: success, a PDF file with the text, and the page count on the console
        Assert.Equal(0, result.ExitCode);
        Assert.Contains($"Wrote {output} (1 page)", result.Output);
        Assert.True(PdfFile.HasPdfSignature(output));
        using var document = PdfFile.Open(output);
        Assert.Equal(1, document.PageCount);
        Assert.Contains("Hello world.", PdfFile.AllText(document));
    }

    /// <summary>
    ///     Test that several Markdown files are joined in the order of the command line.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SeveralFiles_JoinsInCommandLineOrder()
    {
        // Arrange: two files, named on the command line in the opposite order of their names
        using var folder = ScratchDirectory.Create("printmark_test_");
        var alpha = folder.WriteText("alpha.md", "Alpha content.\n");
        var beta = folder.WriteText("beta.md", "Beta content.\n");
        var output = folder.PathOf("both.pdf");

        // Act: compile beta first
        var result = Run(beta, alpha, "-o", output);

        // Assert: both texts are in the file, beta before alpha
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        var text = PdfFile.AllText(document);
        Assert.Contains("Alpha content.", text);
        Assert.Contains("Beta content.", text);
        Assert.True(text.IndexOf("Beta content.", StringComparison.Ordinal) < text.IndexOf("Alpha content.", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that the title, author, subject, keywords, and language options reach the PDF file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_DocumentOptions_AppliedToPdf()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        // Act: compile it with every document option
        var result = Run(
            input,
            "-o", output,
            "--title", "User Manual",
            "--author", "Jane Doe",
            "--subject", "How to use it",
            "--keywords", "alpha, beta",
            "--language", "de-DE");

        // Assert: the options are in the information dictionary and the language entry
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal("User Manual", document.Info.Title);
        Assert.Equal("Jane Doe", document.Info.Author);
        Assert.Equal("How to use it", document.Info.Subject);
        Assert.Equal("alpha, beta", document.Info.Keywords);
        Assert.Equal("de-DE", document.Language);
    }

    /// <summary>
    ///     Test that --system-fonts reaches the compile options as <see cref="CompileOptions.UseSystemFonts"/>, and that
    ///     the option is off without it.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SystemFontsOption_SetsUseSystemFontsOfTheCompileOptions()
    {
        // Arrange: a compile function that records the options it is given
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var seen = new List<bool>();
        byte[] Record(IReadOnlyList<MarkdownSource> sources, CompileOptions options, out CompileResult result)
        {
            seen.Add(options.UseSystemFonts);
            result = new CompileResult([], 1);
            return [1, 2, 3];
        }

        // Act: compile without and with the option
        var without = RunWith(Record, input, "-o", folder.PathOf("without.pdf"));
        var with = RunWith(Record, input, "-o", folder.PathOf("with.pdf"), "--system-fonts");

        // Assert
        Assert.Equal(0, without.ExitCode);
        Assert.Equal(0, with.ExitCode);
        Assert.Equal([false, true], seen);
    }

    /// <summary>
    ///     Test that --system-fonts reaches the compiler for plain files, for a project, and for plain files that go through
    ///     a project (<c>--strict</c>), whichever fonts the machine has: without it a CJK character is a PM0035 warning
    ///     that suggests the option; with it the character is drawn with an installed font (PM0046 information) or, when
    ///     the machine has no such font, stays PM0035 without the suggestion. Text that the bundled fonts cover gives the
    ///     same file with and without the option.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SystemFontsOption_ReachesTheCompilerForFilesAndProjects()
    {
        // Arrange: a CJK character in a plain file and in a project, and a text that the bundled fonts cover
        using var folder = ScratchDirectory.Create("printmark_test_");
        var cjk = folder.WriteText("cjk.md", "Text \u4E2D end.\n");
        var bundled = folder.WriteText("bundled.md", "Passed \u2713 and \u2192 text.\n");
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [cjk.md]\n");

        // Act
        var offFiles = Run(cjk, "-o", folder.PathOf("off-files.pdf"));
        var onFiles = Run(cjk, "-o", folder.PathOf("on-files.pdf"), "--system-fonts");
        var offProject = Run(project, "-o", folder.PathOf("off-project.pdf"));
        var onProject = Run(project, "-o", folder.PathOf("on-project.pdf"), "--system-fonts");
        var onThemed = Run(cjk, "-o", folder.PathOf("on-themed.pdf"), "--system-fonts", "--meta", "title=T");
        var bundledOff = Run(bundled, "-o", folder.PathOf("bundled-off.pdf"));
        var bundledOn = Run(bundled, "-o", folder.PathOf("bundled-on.pdf"), "--system-fonts");

        // Assert: the option is suggested without the option, and never with it; with it, the character is drawn
        // (note) or still missing (warning), depending on the machine
        foreach (var off in new[] { offFiles, offProject })
        {
            Assert.Equal(0, off.ExitCode);
            Assert.Contains("--system-fonts", off.Error, StringComparison.Ordinal);
            Assert.Contains("PM0035", off.Error, StringComparison.Ordinal);
        }

        foreach (var on in new[] { onFiles, onProject, onThemed })
        {
            var text = on.Output + on.Error;
            Assert.DoesNotContain("--system-fonts", text, StringComparison.Ordinal);
            Assert.True(text.Contains("PM0046", StringComparison.Ordinal) || text.Contains("PM0035", StringComparison.Ordinal), text);
        }

        Assert.Equal(0, bundledOff.ExitCode);
        Assert.Equal(0, bundledOn.ExitCode);
        Assert.DoesNotContain("PM0046", bundledOn.Output + bundledOn.Error, StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(folder.PathOf("bundled-off.pdf")), File.ReadAllBytes(folder.PathOf("bundled-on.pdf")));
    }

    /// <summary>
    ///     Test that the A4 page size option gives A4 pages, and that the default is Letter.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PageSizeA4_UsesA4Pages()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var a4 = folder.PathOf("a4.pdf");
        var letter = folder.PathOf("letter.pdf");

        // Act: compile it twice, with and without the option
        var a4Result = Run(input, "-o", a4, "--page-size", "a4");
        var letterResult = Run(input, "-o", letter);

        // Assert: A4 is 595 x 842 points; the default is Letter, 612 x 792 points
        Assert.Equal(0, a4Result.ExitCode);
        Assert.Equal(0, letterResult.ExitCode);
        using var a4Document = PdfFile.Open(a4);
        using var letterDocument = PdfFile.Open(letter);
        Assert.Equal(595.28, a4Document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(841.89, a4Document.Pages[0].MediaBox.Height, 0.01);
        Assert.Equal(612, letterDocument.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(792, letterDocument.Pages[0].MediaBox.Height, 0.01);
    }

    /// <summary>
    ///     Test that a missing input file is reported as an error and no output file is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_MissingInputFile_ReportsErrorAndWritesNothing()
    {
        // Arrange: one file that exists and one that does not
        using var folder = ScratchDirectory.Create("printmark_test_");
        var present = folder.WriteText("present.md", Guide);
        var missing = folder.PathOf("missing.md");
        var output = folder.PathOf("out.pdf");

        // Act: compile both
        var result = Run(present, missing, "-o", output);

        // Assert: the missing file is named, the exit code is 1, and nothing was written
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"Error: Input file '{missing}' was not found", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that no input files is reported as an error.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_NoInputFiles_ReportsError()
    {
        // Arrange: an output file but no input
        using var folder = ScratchDirectory.Create("printmark_test_");
        var output = folder.PathOf("out.pdf");

        // Act: run without inputs
        var result = Run("-o", output);

        // Assert: the error names the missing input and shows the usage
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: No input files. Usage: printmark <input.md>... --output <file.pdf>", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a missing output option is reported as an error.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_NoOutputFile_ReportsError()
    {
        // Arrange: an input file but no output option
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);

        // Act: run without --output
        var result = Run(input);

        // Assert: the error names the option
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: No output file. Use --output <file.pdf>", result.Error);
    }

    /// <summary>
    ///     Test that an output file that is also an input file is refused and the input is kept.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsAlsoInput_ReportsError()
    {
        // Arrange: a Markdown file that is also named as the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);

        // Act: compile it onto itself
        var result = Run(input, "-o", input);

        // Assert: refused, and the input still holds its Markdown
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file", result.Error);
        Assert.Equal(Guide, File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that naming one input file twice is reported as an error.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_InputListedTwice_ReportsError()
    {
        // Arrange: one file, listed twice
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("out.pdf");

        // Act: compile it
        var result = Run(input, input, "-o", output);

        // Assert: refused with a message that names the file
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"Error: Input file '{input}' is listed more than once", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a warning of the compiler goes to standard error with its place, and does not change the exit code.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Warnings_WrittenToStderrAndExitCodeIsZero()
    {
        // Arrange: a document with a table, which is reported as a warning
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("table.md", TableDocument);
        var output = folder.PathOf("table.pdf");

        // Act: compile it
        var result = Run(input, "-o", output);

        // Assert: the warning names the file, the line, and the code; the PDF file is written; the exit code is 0
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"Warning: .*table\.md:3: PM0003: ", result.Error);
        Assert.DoesNotContain("Warning", result.Output);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that --silent hides the warnings from the console but not from the log file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_WarningsWhenSilent_NotPrintedButLogged()
    {
        // Arrange: a document with a table and a log file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("table.md", TableDocument);
        var output = folder.PathOf("table.pdf");
        var log = folder.PathOf("run.log");

        // Act: compile it silently, with a log
        var result = Run("--silent", "--log", log, input, "-o", output);

        // Assert: nothing on the console, the warning and the result in the log, and a PDF file
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        Assert.Equal(string.Empty, result.Output);
        var logText = File.ReadAllText(log);
        Assert.Contains("Warning: ", logText);
        Assert.Contains("PM0003", logText);
        Assert.Contains("Wrote ", logText);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that the folder of the output file is created when it does not exist.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputFolderMissing_CreatesFolder()
    {
        // Arrange: an output path below folders that do not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf(Path.Join("build", "pdf", "guide.pdf"));

        // Act: compile it
        var result = Run(input, "-o", output);

        // Assert: success and the file is in the new folder
        Assert.Equal(0, result.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that an option value that the library rejects is reported without the parameter name of the exception.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_InvalidLanguage_ReportsErrorWithoutParameterName()
    {
        // Arrange: an input file and a language that is not a language tag
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        // Act: compile it
        var result = Run(input, "-o", output, "--language", "not a tag");

        // Assert: one clear error, no parameter name, and no file
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: 'not a tag' is not a language tag such as 'en-US'.", result.Error);
        Assert.DoesNotContain("Parameter", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a language that is not a language tag is reported as an error without a file name when Markdown
    ///     files that have no project file are loaded as a project (because of <c>--strict</c> or <c>--meta</c>), and that
    ///     the run neither fails with an exception nor writes a file.
    /// </summary>
    /// <param name="option">The option that makes the plain files load as a project.</param>
    /// <param name="value">The value of the option, or <see langword="null"/> for a switch.</param>
    [Theory]
    [InlineData("--strict", null)]
    [InlineData("--meta", "title=Doc")]
    public void CompileCommand_Run_PlainFilesInvalidLanguage_ReportsErrorWithoutSource(string option, string? value)
    {
        // Arrange: an input file and a language that is not a language tag
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");
        string[] extra = value is null ? [option] : [option, value];

        // Act: compile it
        var result = Run([input, "-o", output, "--language", "not a tag", .. extra]);

        // Assert: one clear error that has no file name (a list of files has no project file), and no file
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: PM0012: 'not a tag' is not a language tag such as 'en-US'.", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Parameter", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("never empty", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that SOURCE_DATE_EPOCH sets the creation date, and that there is no date without it.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SourceDateEpoch_SetsCreationDate()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var dated = folder.PathOf("dated.pdf");
        var undated = folder.PathOf("undated.pdf");

        // Act: compile it with and without the variable
        var datedResult = WithSourceDateEpoch("1700000000", () => Run(input, "-o", dated));
        var undatedResult = WithSourceDateEpoch(null, () => Run(input, "-o", undated));

        // Assert: the creation date is that instant; without the variable the file carries no date
        Assert.Equal(0, datedResult.ExitCode);
        Assert.Equal(0, undatedResult.ExitCode);
        using var datedDocument = PdfFile.Open(dated);
        using var undatedDocument = PdfFile.Open(undated);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), datedDocument.Info.CreationDate);
        Assert.Null(undatedDocument.Info.CreationDate);
    }

    /// <summary>
    ///     Test that a SOURCE_DATE_EPOCH that is not a whole number of seconds is reported as an error.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_InvalidSourceDateEpoch_ReportsError()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        foreach (var value in new[] { "abc", "-5", "+5", "1.5", "1e3", "0x10", "99999999999999999999", "253402300800", "999999999999" })
        {
            // Act: compile it with a value that is not a date
            var result = WithSourceDateEpoch(value, () => Run(input, "-o", output));

            // Assert: the error names the variable, the range, and the value, and no file is written
            Assert.Equal(1, result.ExitCode);
            Assert.Contains(
                $"Error: SOURCE_DATE_EPOCH must be a whole number of seconds since 1970-01-01, from 0 to 253402300799, not '{value}'",
                result.Error);
            Assert.False(File.Exists(output));
        }
    }

    /// <summary>
    ///     Test that the two ends of the accepted SOURCE_DATE_EPOCH range, and a value with surrounding blanks,
    ///     are dates.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SourceDateEpochBoundaries_AreAccepted()
    {
        // Arrange: one Markdown file, and the values at the ends of the range
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var cases = new (string Value, long Seconds)[]
        {
            ("0", 0),
            ("253402300799", 253402300799),
            ("  1700000000  ", 1700000000),
            ("0001700000000", 1700000000)
        };

        foreach (var (value, seconds) in cases)
        {
            var output = folder.PathOf($"out-{seconds}.pdf");

            // Act: compile it with the value
            var result = WithSourceDateEpoch(value, () => Run(input, "-o", output));

            // Assert: success, and the creation date is that instant
            Assert.True(result.ExitCode == 0, $"'{value}': {result.Error}");
            using var document = PdfFile.Open(output);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(seconds), document.Info.CreationDate);
        }
    }

    /// <summary>
    ///     Test that an empty or blank SOURCE_DATE_EPOCH asks for nothing: the file carries no date.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_EmptySourceDateEpoch_WritesNoCreationDate()
    {
        // Arrange: one Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);

        foreach (var value in new[] { string.Empty, "   " })
        {
            var output = folder.PathOf($"out-{value.Length}.pdf");

            // Act: compile it with the empty variable
            var result = WithSourceDateEpoch(value, () => Run(input, "-o", output));

            // Assert: success and no creation date
            Assert.Equal(0, result.ExitCode);
            using var document = PdfFile.Open(output);
            Assert.Null(document.Info.CreationDate);
        }
    }

    /// <summary>
    ///     Test that running the command twice on the same input gives the same bytes.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_RepeatedRuns_ProduceIdenticalBytes()
    {
        // Arrange: a document with several kinds of content
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide + "\n- one\n- two\n\n> quote\n\n[link](https://example.com/)\n");
        var first = folder.PathOf("first.pdf");
        var second = folder.PathOf("second.pdf");

        // Act: compile it twice, with a fixed creation date
        var firstResult = WithSourceDateEpoch("1700000000", () => Run(input, "-o", first, "--title", "T"));
        var secondResult = WithSourceDateEpoch("1700000000", () => Run(input, "-o", second, "--title", "T"));

        // Assert: both files are the same, byte for byte
        Assert.Equal(0, firstResult.ExitCode);
        Assert.Equal(0, secondResult.ExitCode);
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
    }

    /// <summary>
    ///     Counts the entries of a folder, which shows that no temporary file is left behind.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The sorted names of the entries.</returns>
    private static string[] EntryNames(ScratchDirectory folder) =>
        Directory.GetFileSystemEntries(folder.Path).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToArray();

    /// <summary>
    ///     Test that an output file that exists is replaced by the new PDF file, and that no temporary file remains.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ExistingOutput_ReplacedOnSuccess()
    {
        // Arrange: an input file and an output file that already holds other content
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.WriteText("guide.pdf", "previous content");

        // Act: compile it
        var result = Run(input, "-o", output);

        // Assert: the file is now a PDF file, and the folder holds only the two files
        Assert.Equal(0, result.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
        Assert.Equal(["guide.md", "guide.pdf"], EntryNames(folder));
    }

    /// <summary>
    ///     Test that a compilation that fails after the files were read leaves an existing output file untouched.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_CompileFails_ExistingOutputUntouched()
    {
        // Arrange: an input file, an output file with other content, and a language that the compiler rejects
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.WriteText("guide.pdf", "previous content");

        // Act: compile it
        var result = Run(input, "-o", output, "--language", "not a tag");

        // Assert: the error is reported, the output is exactly as it was, and no temporary file remains
        Assert.Equal(1, result.ExitCode);
        Assert.Equal("previous content", File.ReadAllText(output));
        Assert.Equal(["guide.md", "guide.pdf"], EntryNames(folder));
    }

    /// <summary>
    ///     Test that a failure while replacing the output file propagates and leaves no temporary file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile()
    {
        // Arrange: an input file and an output path that is a folder, which no file can replace
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.CreateFolder("guide.pdf");

        // Act: compile it
        var exception = Record.Exception(() => Run(input, "-o", output));

        // Assert: a file-system exception reaches the caller, the folder is untouched, and no temporary file remains
        Assert.True(exception is IOException or UnauthorizedAccessException, exception?.GetType().Name ?? "no exception");
        Assert.Equal(["guide.md", "guide.pdf"], EntryNames(folder));
        Assert.Empty(Directory.GetFileSystemEntries(output));
    }

    /// <summary>
    ///     Test that an output file whose name differs from an input file only in letter case is refused exactly
    ///     when the file system treats the two names as one file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputDiffersInCaseFromInput_RefusedOnlyOnCaseInsensitiveVolume()
    {
        // Arrange: a Markdown file, and the same name in upper case as the output; the volume decides whether
        // that is the same file, which the existence of the upper-case name shows
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var alias = folder.PathOf("GUIDE.MD");
        var sameFile = File.Exists(alias);

        // Act: compile it
        var result = Run(input, "-o", alias);

        // Assert: when the names reach one file, the run is refused and the input is intact; otherwise it is a
        // different file that may be written
        if (sameFile)
        {
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("is also an input file", result.Error);
            Assert.Equal(Guide, File.ReadAllText(input));
        }
        else
        {
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(Guide, File.ReadAllText(input));
            Assert.True(PdfFile.HasPdfSignature(alias));
        }
    }

    /// <summary>
    ///     Test that two input names that differ only in letter case are one repeated input exactly when the file
    ///     system treats them as one file, and two inputs otherwise.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_InputsDifferInCase_RepeatedOnlyOnCaseInsensitiveVolume()
    {
        // Arrange: a Markdown file, and the same name in upper case; the volume decides whether that is the same
        // file, which the existence of the upper-case name shows
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var alias = folder.PathOf("GUIDE.MD");
        var sameFile = File.Exists(alias);
        if (!sameFile)
        {
            File.WriteAllText(alias, "Second file.\n");
        }

        var output = folder.PathOf("out.pdf");

        // Act: compile both names
        var result = Run(input, alias, "-o", output);

        // Assert: one file named twice is refused and nothing is written; two files are both compiled
        if (sameFile)
        {
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("is listed more than once", result.Error);
            Assert.False(File.Exists(output));
        }
        else
        {
            Assert.Equal(0, result.ExitCode);
            using var document = PdfFile.Open(output);
            Assert.Contains("Second file.", PdfFile.AllText(document));
        }
    }

    /// <summary>
    ///     Test that an output path that is a symbolic link to an input file is refused and the input is kept.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsLinkToInput_ReportsError()
    {
        // Arrange: a Markdown file and a symbolic link to it, named as the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var link = LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "link.pdf", "guide.md");

        // Act: compile it onto the link
        var result = Run(input, "-o", link);

        // Assert: refused, and the input still holds its Markdown
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file", result.Error);
        Assert.Equal(Guide, File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that an output in a folder that is a link to the folder of an input is refused and the input is kept.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputInLinkedFolderOfInput_ReportsError()
    {
        // Arrange: a Markdown file in a real folder, and a symbolic link to that folder; the output names the same
        // file through the link
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("real/guide.md", Guide);
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");

        // Act: compile the input onto its own name through the link
        var result = Run(input, "-o", Path.Join(linkFolder, "guide.md"));

        // Assert: refused, and the input still holds its Markdown
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file", result.Error);
        Assert.Equal(Guide, File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that an input that is a link to the output file is refused and the output file is kept.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_InputIsLinkToOutput_ReportsError()
    {
        // Arrange: a file, and a symbolic link to it that is named as the input; the file itself is the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var target = folder.WriteText("guide.md", Guide);
        var link = LinkGate.Create(folder, LinkKind.SymbolicLinkFile, "link.md", "guide.md");

        // Act: compile the link onto the file
        var result = Run(link, "-o", target);

        // Assert: refused, and the file still holds its Markdown
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file", result.Error);
        Assert.Equal(Guide, File.ReadAllText(target));
    }

    /// <summary>
    ///     Test that two input names that reach one file through a linked folder are reported as a repeated input.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_InputsThroughLinkedFolder_ReportsError()
    {
        // Arrange: a Markdown file in a real folder, named once directly and once through a link to the folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("real/guide.md", Guide);
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var output = folder.PathOf("out.pdf");

        // Act: compile both names
        var result = Run(input, Path.Join(linkFolder, "guide.md"), "-o", output);

        // Assert: refused, and nothing is written
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is listed more than once", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that the justify and number-headings options change the PDF file as asked.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_JustifyAndNumberHeadings_AppliedToPdf()
    {
        // Arrange: a document with headings and a paragraph that wraps over several lines
        using var folder = ScratchDirectory.Create("printmark_test_");
        var words = string.Join(' ', Enumerable.Range(0, 150).Select(i => $"word{i}"));
        var input = folder.WriteText("guide.md", $"# Intro\n\n## Scope\n\n{words}\n");
        var plain = folder.PathOf("plain.pdf");
        var styled = folder.PathOf("styled.pdf");

        // Act: compile it plainly and with both options
        var plainResult = Run(input, "-o", plain);
        var styledResult = Run(input, "-o", styled, "--justify", "--number-headings");

        // Assert: only the styled file has numbered headings, and the justified lines make the files differ
        Assert.Equal(0, plainResult.ExitCode);
        Assert.Equal(0, styledResult.ExitCode);
        using var plainDocument = PdfFile.Open(plain);
        using var styledDocument = PdfFile.Open(styled);
        var plainText = PdfFile.AllText(plainDocument);
        var styledText = PdfFile.AllText(styledDocument);
        Assert.DoesNotContain("1.1 Scope", plainText);
        Assert.Contains("1 Intro", styledText);
        Assert.Contains("1.1 Scope", styledText);
        Assert.NotEqual(File.ReadAllBytes(plain), File.ReadAllBytes(styled));
    }

    /// <summary>
    ///     Test that an output path that is a hard link to an input file is refused and the input is kept; a hard
    ///     link needs no privilege, so this protection is checked on every machine.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsHardLinkToInput_ReportsError()
    {
        // Arrange: a Markdown file and a hard link to it, named as the output
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var link = LinkGate.Create(folder, LinkKind.HardLink, "hard.pdf", "guide.md");

        // Act: compile it onto the hard link
        var result = Run(input, "-o", link);

        // Assert: refused, and the input still holds its Markdown
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is also an input file", result.Error);
        Assert.Equal(Guide, File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that the output file replaces a link at its path instead of writing through it, so the file that the
    ///     link points to keeps its content.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile()
    {
        // Arrange: an input file, and a hard link named as the output to a file that is not an input
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var other = folder.WriteText("other.txt", "precious");
        var link = LinkGate.Create(folder, LinkKind.HardLink, "out.pdf", "other.txt");

        // Act: compile onto the link
        var result = Run(input, "-o", link);

        // Assert: the output is a PDF file now, and the other file is unchanged
        Assert.Equal(0, result.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(link));
        Assert.Equal("precious", File.ReadAllText(other));
    }

    /// <summary>
    ///     Test that the default file access follows links, as the tool always did.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_FileAccessDefault_FollowsLinkedFolder()
    {
        // Arrange: a Markdown file in a real folder and a link to that folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/guide.md", Guide);
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var output = folder.PathOf("out.pdf");

        // Act: compile the file through the link, with the default and with --file-access follow
        var byDefault = Run(Path.Join(linkFolder, "guide.md"), "-o", output);
        var explicitFollow = Run(Path.Join(linkFolder, "guide.md"), "-o", output, "--file-access", "follow");

        // Assert: both runs read the file through the link
        Assert.Equal(0, byDefault.ExitCode);
        Assert.Equal(0, explicitFollow.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that --file-access block refuses an input that is reached through a link, and writes nothing.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_FileAccessBlock_InputThroughLinkedFolder_IsRefused()
    {
        // Arrange: a Markdown file in a real folder and a link to that folder, both below the allowed root
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/guide.md", Guide);
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var output = folder.PathOf("out.pdf");

        // Act: compile the file through the link with every link blocked
        var result = Run(Path.Join(linkFolder, "guide.md"), "-o", output, "--file-access", "block", "--allow-root", folder.Path);

        // Assert: the scope refuses the link, the run fails, and nothing is written
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error:", result.Error);
        Assert.Contains("link", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that --file-access block still reads and writes ordinary files below the root.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_FileAccessBlock_PlainFilesBelowRoot_Compile()
    {
        // Arrange: a Markdown file and an output below the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("out/guide.pdf");

        // Act: compile with every link blocked
        var result = Run(input, "-o", output, "--file-access", "block", "--allow-root", folder.Path);

        // Assert: the file was written, and the missing folder was created
        Assert.Equal(0, result.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that --file-access within follows a link whose target is inside a root.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_FileAccessWithin_LinkInsideRoot_IsFollowed()
    {
        // Arrange: a Markdown file in a real folder and a link to that folder, both below the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("real/guide.md", Guide);
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "link-to-real", "real");
        var output = folder.PathOf("out.pdf");

        // Act: compile the file through the link
        var result = Run(Path.Join(linkFolder, "guide.md"), "-o", output, "--file-access", "within", "--allow-root", folder.Path);

        // Assert: the link led to a file inside the root, so it was read
        Assert.Equal(0, result.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that --file-access within refuses a link whose target is outside every root, and writes nothing.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_FileAccessWithin_LinkLeadsOutsideRoot_IsRefused()
    {
        // Arrange: a root folder that holds a link to a sibling folder with a Markdown file
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("outside/guide.md", Guide);
        folder.CreateFolder("inside");
        var linkFolder = LinkGate.Create(folder, LinkGate.FolderKind, "inside/escape", "outside");
        var output = folder.PathOf("inside/out.pdf");

        // Act: compile the file through the link with only the inside folder allowed
        var result = Run(
            Path.Join(linkFolder, "guide.md"),
            "-o",
            output,
            "--file-access",
            "within",
            "--allow-root",
            folder.PathOf("inside"));

        // Assert: refused, and nothing is written
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error:", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that --allow-root alone implies the within mode for the content, but not for the output: the output file is
    ///     a host output and is written outside every root, while an input outside the root is refused.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_AllowRootOnly_OutputOutsideRoot_IsAHostOutputAndIsWritten()
    {
        // Arrange: a Markdown file inside the root, an output outside it, and a Markdown file outside the root
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("inside/guide.md", Guide);
        var outsideInput = folder.WriteText("elsewhere/guide.md", Guide);
        var output = folder.PathOf("outside/out.pdf");

        // Act: compile with only the inside folder allowed
        var written = Run(input, "-o", output, "--allow-root", folder.PathOf("inside"));
        var refused = Run(outsideInput, "-o", folder.PathOf("inside/refused.pdf"), "--allow-root", folder.PathOf("inside"));

        // Assert: the output outside the roots was written, and the input outside the roots was refused
        Assert.Equal(0, written.ExitCode);
        Assert.True(PdfFile.HasPdfSignature(output));
        Assert.Equal(1, refused.ExitCode);
        Assert.Contains("outside the allowed roots", refused.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(folder.PathOf("inside/refused.pdf")));
    }
}
