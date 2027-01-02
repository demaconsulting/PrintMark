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
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the CompileCommand class that concern the fixed dates and identifier: <c>--creation-date</c>,
///     <c>--modification-date</c>, and <c>--document-id</c> reach the file through every way of compiling (Markdown files,
///     a project, and Markdown files with theme options), and <c>--creation-date</c> wins over <c>SOURCE_DATE_EPOCH</c>.
/// </summary>
[Collection("Sequential")]
public class CompileCommandDeterminismTests
{
    /// <summary>
    ///     A small document with one heading and one sentence.
    /// </summary>
    private const string Guide = "# Guide\n\nHello world.\n";

    /// <summary>
    ///     An identifier of 32 hexadecimal digits.
    /// </summary>
    private const string Id = "0123456789ABCDEF0123456789ABCDEF";

    /// <summary>
    ///     The result of running the command: exit code, standard output, and standard error.
    /// </summary>
    /// <param name="ExitCode">The exit code of the context.</param>
    /// <param name="Output">What the command wrote to standard output.</param>
    /// <param name="Error">What the command wrote to standard error.</param>
    private sealed record RunResult(int ExitCode, string Output, string Error);

    /// <summary>
    ///     Runs the command on a context created from arguments, with the <c>SOURCE_DATE_EPOCH</c> variable set (or removed
    ///     when <see langword="null"/>) for the run, capturing the console.
    /// </summary>
    /// <param name="epoch">The value of the variable, or <see langword="null"/> to remove it.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code and the captured output.</returns>
    private static RunResult Run(string? epoch, params string[] args)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var originalEpoch = Environment.GetEnvironmentVariable(CompileCommand.SourceDateEpochVariable);
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, epoch);

            using var context = Context.Create(args);
            CompileCommand.Run(context);
            context.Finish();
            return new RunResult(context.ExitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            Environment.SetEnvironmentVariable(CompileCommand.SourceDateEpochVariable, originalEpoch);
        }
    }

    /// <summary>
    ///     Reads the permanent part of the file identifier of a PDF file as upper-case hexadecimal text.
    /// </summary>
    private static string PermanentId(PdfDocument document)
    {
        var id = Assert.IsType<PdfArray>(document.Trailer[new PdfName("ID")]);
        return Convert.ToHexString(Assert.IsType<PdfString>(id[0]).Bytes.Span);
    }

    /// <summary>
    ///     Test that the three options reach the PDF file of Markdown files: the two dates with their offsets and the
    ///     permanent part of the identifier.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_DeterminismOptions_AreWrittenToTheFile()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        // Act
        var result = Run(
            null, input, "-o", output,
            "--creation-date", "2026-03-01T12:00:00+01:00", "--modification-date", "2026-03-02T08:30:00Z", "--document-id", Id);

        // Assert
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Equal(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.FromHours(1)), document.Info.CreationDate);
        Assert.Equal(new DateTimeOffset(2026, 3, 2, 8, 30, 0, TimeSpan.Zero), document.Info.ModificationDate);
        Assert.Equal(Id, PermanentId(document));
    }

    /// <summary>
    ///     Test that the options reach the PDF file of a project, and of Markdown files that need the project machinery
    ///     (here a strict compilation), and that the modification date defaults to the creation date.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_DeterminismOptionsWithProjectAndStrict_AreWrittenToTheFile()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", Guide);
        var project = folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var fromProject = folder.PathOf("project.pdf");
        var fromFiles = folder.PathOf("files.pdf");

        // Act
        var projectResult = Run(null, project, "-o", fromProject, "--creation-date", "2026-03-01", "--document-id", Id);
        var filesResult = Run(null, folder.PathOf("a.md"), "-o", fromFiles, "--strict", "--creation-date", "2026-03-01", "--document-id", Id);

        // Assert
        Assert.Equal(0, projectResult.ExitCode);
        Assert.Equal(0, filesResult.ExitCode);
        var midnight = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
        using var projectDocument = PdfFile.Open(fromProject);
        using var filesDocument = PdfFile.Open(fromFiles);
        Assert.Equal((midnight, midnight, Id), (projectDocument.Info.CreationDate, projectDocument.Info.ModificationDate, PermanentId(projectDocument)));
        Assert.Equal((midnight, midnight, Id), (filesDocument.Info.CreationDate, filesDocument.Info.ModificationDate, PermanentId(filesDocument)));
    }

    /// <summary>
    ///     Test that a modification date needs no creation date: the file then has only the modification date.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_ModificationDateAlone_IsTheOnlyDate()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var output = folder.PathOf("guide.pdf");

        // Act
        var result = Run(null, input, "-o", output, "--modification-date", "2026-03-02T08:30:00Z");

        // Assert
        Assert.Equal(0, result.ExitCode);
        using var document = PdfFile.Open(output);
        Assert.Null(document.Info.CreationDate);
        Assert.Equal(new DateTimeOffset(2026, 3, 2, 8, 30, 0, TimeSpan.Zero), document.Info.ModificationDate);
    }

    /// <summary>
    ///     Test that --creation-date wins over SOURCE_DATE_EPOCH, that the variable still applies without the option, and
    ///     that an invalid variable is an error even when the option would override it.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_CreationDateOption_WinsOverSourceDateEpochButAnInvalidVariableStillFails()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide);
        var byOption = folder.PathOf("option.pdf");
        var byVariable = folder.PathOf("variable.pdf");
        var invalid = folder.PathOf("invalid.pdf");

        // Act
        var optionResult = Run("1700000000", input, "-o", byOption, "--creation-date", "2026-03-01T00:00:00Z");
        var variableResult = Run("1700000000", input, "-o", byVariable);
        var invalidResult = Run("soon", input, "-o", invalid, "--creation-date", "2026-03-01T00:00:00Z");

        // Assert
        Assert.Equal(0, optionResult.ExitCode);
        using (var document = PdfFile.Open(byOption))
        {
            Assert.Equal(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), document.Info.CreationDate);
        }

        Assert.Equal(0, variableResult.ExitCode);
        using (var document = PdfFile.Open(byVariable))
        {
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), document.Info.CreationDate);
        }

        Assert.Equal(1, invalidResult.ExitCode);
        Assert.Contains("Error: SOURCE_DATE_EPOCH must be a whole number of seconds since 1970-01-01", invalidResult.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(invalid));
    }

    /// <summary>
    ///     Test that compiling with the three options twice gives the same bytes, with compressed streams.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_DeterminismOptions_GiveIdenticalBytesOnRepeat()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("guide.md", Guide + "\n- one\n- two\n\n> quote\n");
        var first = folder.PathOf("first.pdf");
        var second = folder.PathOf("second.pdf");
        string[] options = ["--creation-date", "2026-03-01T12:00:00Z", "--modification-date", "2026-03-02T12:00:00Z", "--document-id", Id];

        // Act
        var firstResult = Run(null, [input, "-o", first, .. options]);
        var secondResult = Run(null, [input, "-o", second, .. options]);

        // Assert
        Assert.Equal(0, firstResult.ExitCode);
        Assert.Equal(0, secondResult.ExitCode);
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
    }
}
