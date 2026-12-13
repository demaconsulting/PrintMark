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
    ///     A document with a table, which the compiler cannot render yet and reports as a warning.
    /// </summary>
    private const string TableDocument = "# Table\n\n| a | b |\n|---|---|\n| 1 | 2 |\n";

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
            return new RunResult(context.ExitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var output = folder.Combine("guide.pdf");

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
        using var folder = new TestFolder();
        var alpha = folder.Write("alpha.md", "Alpha content.\n");
        var beta = folder.Write("beta.md", "Beta content.\n");
        var output = folder.Combine("both.pdf");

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var output = folder.Combine("guide.pdf");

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
    ///     Test that the A4 page size option gives A4 pages, and that the default is Letter.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_PageSizeA4_UsesA4Pages()
    {
        // Arrange: one Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var a4 = folder.Combine("a4.pdf");
        var letter = folder.Combine("letter.pdf");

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
        using var folder = new TestFolder();
        var present = folder.Write("present.md", Guide);
        var missing = folder.Combine("missing.md");
        var output = folder.Combine("out.pdf");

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
        using var folder = new TestFolder();
        var output = folder.Combine("out.pdf");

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var output = folder.Combine("out.pdf");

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
        using var folder = new TestFolder();
        var input = folder.Write("table.md", TableDocument);
        var output = folder.Combine("table.pdf");

        // Act: compile it
        var result = Run(input, "-o", output);

        // Assert: the warning names the file, the line, and the code; the PDF file is written; the exit code is 0
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"Warning: .*table\.md:3: PM0001: ", result.Error);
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
        using var folder = new TestFolder();
        var input = folder.Write("table.md", TableDocument);
        var output = folder.Combine("table.pdf");
        var log = folder.Combine("run.log");

        // Act: compile it silently, with a log
        var result = Run("--silent", "--log", log, input, "-o", output);

        // Assert: nothing on the console, the warning and the result in the log, and a PDF file
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        Assert.Equal(string.Empty, result.Output);
        var logText = File.ReadAllText(log);
        Assert.Contains("Warning: ", logText);
        Assert.Contains("PM0001", logText);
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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var output = folder.Combine(Path.Join("build", "pdf", "guide.pdf"));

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var output = folder.Combine("guide.pdf");

        // Act: compile it
        var result = Run(input, "-o", output, "--language", "not a tag");

        // Assert: one clear error, no parameter name, and no file
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Error: 'not a tag' is not a language tag such as 'en-US'.", result.Error);
        Assert.DoesNotContain("Parameter", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that SOURCE_DATE_EPOCH sets the creation date, and that there is no date without it.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SourceDateEpoch_SetsCreationDate()
    {
        // Arrange: one Markdown file
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var dated = folder.Combine("dated.pdf");
        var undated = folder.Combine("undated.pdf");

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
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide);
        var output = folder.Combine("guide.pdf");

        foreach (var value in new[] { "abc", "-5", "1.5", "99999999999999999999", "999999999999" })
        {
            // Act: compile it with a value that is not a date
            var result = WithSourceDateEpoch(value, () => Run(input, "-o", output));

            // Assert: the error names the variable and the value, and no file is written
            Assert.Equal(1, result.ExitCode);
            Assert.Contains($"Error: SOURCE_DATE_EPOCH must be a whole number of seconds since 1970-01-01, not '{value}'", result.Error);
            Assert.False(File.Exists(output));
        }
    }

    /// <summary>
    ///     Test that running the command twice on the same input gives the same bytes.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_RepeatedRuns_ProduceIdenticalBytes()
    {
        // Arrange: a document with several kinds of content
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", Guide + "\n- one\n- two\n\n> quote\n\n[link](https://example.com/)\n");
        var first = folder.Combine("first.pdf");
        var second = folder.Combine("second.pdf");

        // Act: compile it twice, with a fixed creation date
        var firstResult = WithSourceDateEpoch("1700000000", () => Run(input, "-o", first, "--title", "T"));
        var secondResult = WithSourceDateEpoch("1700000000", () => Run(input, "-o", second, "--title", "T"));

        // Assert: both files are the same, byte for byte
        Assert.Equal(0, firstResult.ExitCode);
        Assert.Equal(0, secondResult.ExitCode);
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
    }

    /// <summary>
    ///     Test that the justify and number-headings options change the PDF file as asked.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_JustifyAndNumberHeadings_AppliedToPdf()
    {
        // Arrange: a document with headings and a paragraph that wraps over several lines
        using var folder = new TestFolder();
        var words = string.Join(' ', Enumerable.Range(0, 150).Select(i => $"word{i}"));
        var input = folder.Write("guide.md", $"# Intro\n\n## Scope\n\n{words}\n");
        var plain = folder.Combine("plain.pdf");
        var styled = folder.Combine("styled.pdf");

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
}
