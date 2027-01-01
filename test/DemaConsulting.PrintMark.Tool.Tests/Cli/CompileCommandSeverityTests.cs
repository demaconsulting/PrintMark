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
///     Unit tests for the <c>--severity</c> option of the CompileCommand class: the overrides reach the compilation of
///     plain Markdown files and of projects, they beat <c>--strict</c> for the code they name in both directions, the
///     exit code and the output file follow the final severity, and an error of loading is never lowered.
/// </summary>
/// <remarks>
///     The tests run the command on a context built from real arguments and files in a temporary folder and capture the
///     console. Raw HTML (PM0003) is a warning that strict mode leaves alone; a link to a file outside the document
///     (PM0006) is a warning that strict mode makes an error.
/// </remarks>
[Collection("Sequential")]
public class CompileCommandSeverityTests
{
    /// <summary>
    ///     A document with raw HTML, which is PM0003: a warning, also in strict mode.
    /// </summary>
    private const string HtmlDocument = "# Page\n\n<div>block</div>\n";

    /// <summary>
    ///     A document with a link to a file outside the document, which is PM0006: a warning, and an error in strict mode.
    /// </summary>
    private const string LinkDocument = "# Page\n\nSee [the other file](other/file.md).\n";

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
    ///     Test that an option that raises raw HTML to an error fails a plain run: the error is printed with its place, the
    ///     exit code is 1, and no PDF file is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SeverityError_PlainFiles_ExitsOneAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("page.md", HtmlDocument);
        var output = folder.PathOf("page.pdf");

        // Act
        var result = Run(input, "-o", output, "--severity", "PM0003=error");

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Matches(@"Error: .*page\.md:3: PM0003: ", result.Error);
        Assert.DoesNotContain("Warning", result.Error);
        Assert.Contains($"Error: '{output}' was not written because the compilation failed", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that an option that lowers a warning to information prints it as information on standard output and
    ///     still writes the file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SeverityInfo_PlainFiles_PrintsInformationAndWritesTheFile()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("page.md", HtmlDocument);
        var output = folder.PathOf("page.pdf");

        // Act: the level and the code are accepted in any letter case
        var result = Run(input, "-o", output, "--severity", "pm0003=INFO");

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"Info: .*page\.md:3: PM0003: ", result.Output);
        Assert.Equal(string.Empty, result.Error);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that an override of a code that the document does not raise changes nothing.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SeverityForAnotherCode_ChangesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("page.md", HtmlDocument);
        var output = folder.PathOf("page.pdf");

        // Act
        var result = Run(input, "-o", output, "--severity", "PM0035=error");

        // Assert: the warning is still a warning
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"Warning: .*page\.md:3: PM0003: ", result.Error);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test the interplay with --strict downwards: --strict alone makes the link an error, and --severity PM0006=warning
    ///     keeps it a warning, so the run succeeds and writes the file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_StrictWithSeverityWarning_LowersTheNamedCodeOnly()
    {
        // Arrange: a link that strict mode makes an error, and raw HTML that it leaves a warning
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("page.md", LinkDocument);
        var strictOutput = folder.PathOf("strict.pdf");
        var loweredOutput = folder.PathOf("lowered.pdf");

        // Act
        var strict = Run(input, "-o", strictOutput, "--strict");
        var lowered = Run(input, "-o", loweredOutput, "--strict", "--severity", "PM0006=warning");

        // Assert
        Assert.Equal(1, strict.ExitCode);
        Assert.Matches(@"Error: .*page\.md:3: PM0006: ", strict.Error);
        Assert.False(File.Exists(strictOutput));
        Assert.Equal(0, lowered.ExitCode);
        Assert.Matches(@"Warning: .*page\.md:3: PM0006: ", lowered.Error);
        Assert.True(PdfFile.HasPdfSignature(loweredOutput));
    }

    /// <summary>
    ///     Test the interplay with --strict upwards: strict mode leaves raw HTML a warning, and --severity PM0003=error makes
    ///     it an error, while the other codes still follow strict mode.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_StrictWithSeverityError_RaisesWhatStrictLeavesAWarning()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("page.md", HtmlDocument);
        var strictOutput = folder.PathOf("strict.pdf");
        var raisedOutput = folder.PathOf("raised.pdf");

        // Act
        var strict = Run(input, "-o", strictOutput, "--strict");
        var raised = Run(input, "-o", raisedOutput, "--strict", "--severity", "PM0003=error");

        // Assert
        Assert.Equal(0, strict.ExitCode);
        Assert.Matches(@"Warning: .*PM0003: ", strict.Error);
        Assert.Equal(1, raised.ExitCode);
        Assert.Matches(@"Error: .*page\.md:3: PM0003: ", raised.Error);
        Assert.False(File.Exists(raisedOutput));
    }

    /// <summary>
    ///     Test that a later --severity for the same code wins over an earlier one.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_SeverityRepeated_LastEntryForTheCodeWins()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        var input = folder.WriteText("page.md", HtmlDocument);
        var output = folder.PathOf("page.pdf");

        // Act
        var result = Run(input, "-o", output, "--severity", "PM0003=error", "--severity", "PM0003=info");

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"Info: .*PM0003: ", result.Output);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that the override reaches a project: the strict project of a file fails on its link, and the option lowers
    ///     it, and the option wins over the <c>severity</c> key of the project file.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Project_SeverityOptionWinsOverTheProjectFileKey()
    {
        // Arrange: a strict project whose file raises raw HTML to an error and lowers the link to a warning
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", LinkDocument + "\n<div>block</div>\n");
        folder.WriteText("printmark.yaml", "printmark: 1\nstrict: true\nseverity: {PM0003: error, PM0006: warning}\nfiles: [a.md]\n");
        var fileOnly = folder.PathOf("file.pdf");
        var optionWins = folder.PathOf("option.pdf");

        // Act
        var byFile = Run("--project", folder.PathOf("printmark.yaml"), "-o", fileOnly);
        var byOption = Run("--project", folder.PathOf("printmark.yaml"), "-o", optionWins, "--severity", "PM0003=warning", "--severity", "PM0006=error");

        // Assert: the file decides alone (raw HTML is an error); the option reverses both codes
        Assert.Equal(1, byFile.ExitCode);
        Assert.Matches(@"Error: .*PM0003: ", byFile.Error);
        Assert.Matches(@"Warning: .*PM0006: ", byFile.Error);
        Assert.False(File.Exists(fileOnly));
        Assert.Equal(1, byOption.ExitCode);
        Assert.Matches(@"Warning: .*PM0003: ", byOption.Error);
        Assert.Matches(@"Error: .*PM0006: ", byOption.Error);
        Assert.False(File.Exists(optionWins));
    }

    /// <summary>
    ///     Test that an override that lowers both codes of a strict project lets it build, with the file written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Project_StrictWithSeverityWarning_BuildsAndWritesTheFile()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", LinkDocument);
        folder.WriteText("printmark.yaml", "printmark: 1\nstrict: true\nfiles: [a.md]\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run("--project", folder.PathOf("printmark.yaml"), "-o", output, "--severity", "PM0006=warning");

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"Warning: .*PM0006: ", result.Error);
        Assert.True(PdfFile.HasPdfSignature(output));
    }

    /// <summary>
    ///     Test that an override that raises a warning of loading (an unknown key) to an error makes the project have errors:
    ///     it is not compiled, the exit code is 1, and nothing is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Project_SeverityErrorOnALoadWarning_ProjectIsNotCompiled()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# A\n\nText.\n");
        folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\noutputs: x\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var plain = Run("--project", folder.PathOf("printmark.yaml"), "-o", output);
        var raised = Run("--project", folder.PathOf("printmark.yaml"), "-o", folder.PathOf("raised.pdf"), "--severity", "PM0013=error");

        // Assert
        Assert.Equal(0, plain.ExitCode);
        Assert.Equal(1, raised.ExitCode);
        Assert.Matches(@"Error: .*PM0013: ", raised.Error);
        Assert.Contains("has errors and was not compiled", raised.Error);
        Assert.False(File.Exists(folder.PathOf("raised.pdf")));
    }

    /// <summary>
    ///     Test that an error of loading is never lowered: a missing input file is still an error with
    ///     <c>--severity PM0012=info</c>, and nothing is written.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Project_ErrorOfLoading_IsNeverLowered()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [gone.md]\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run("--project", folder.PathOf("printmark.yaml"), "-o", output, "--severity", "PM0012=info");

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Matches(@"Error: .*PM0012: ", result.Error);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test the reproduction of the review: a project file whose <c>severity</c> key lowers PM0006 to information does not
    ///     lower it under <c>--strict</c>. The broken link stays an error, the exit code is 1, no PDF file is written, and the
    ///     note PM0057 (information, on standard output) names the code.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Project_StrictFlag_ProjectFileLoweringTheLinkCode_StillFailsAndWritesNoPdf()
    {
        // Arrange: a project that lowers the broken link, as a document author could write it
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", LinkDocument);
        folder.WriteText("printmark.yaml", "printmark: 1\nstrict: true\nseverity: {PM0006: info}\nfiles: [a.md]\n");
        var output = folder.PathOf("out.pdf");

        // Act
        var result = Run("--project", folder.PathOf("printmark.yaml"), "-o", output, "--strict");

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Matches(@"Error: .*PM0006: ", result.Error);
        Assert.Matches(@"Info: .*printmark\.yaml: PM0057: The project file sets PM0006 to info, but it stays error", result.Output);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that the same project file lowers the link code without <c>--strict</c> (exit code 0, the file is written,
    ///     no PM0057), and that the host's own <c>--strict --severity PM0006=info</c> works: exit code 0, the file is
    ///     written, and nothing is refused.
    /// </summary>
    [Fact]
    public void CompileCommand_Run_Project_ProjectFileLowering_IsAllowedWithoutStrictAndHostSeverityWorksWithIt()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", LinkDocument);
        folder.WriteText("printmark.yaml", "printmark: 1\nseverity: {PM0006: info}\nfiles: [a.md]\n");
        var lenient = folder.PathOf("lenient.pdf");
        var chosen = folder.PathOf("chosen.pdf");

        // Act
        var withoutStrict = Run("--project", folder.PathOf("printmark.yaml"), "-o", lenient);
        var hostChoice = Run("--project", folder.PathOf("printmark.yaml"), "-o", chosen, "--strict", "--severity", "PM0006=info");

        // Assert
        Assert.Equal(0, withoutStrict.ExitCode);
        Assert.Matches(@"Info: .*PM0006: ", withoutStrict.Output);
        Assert.DoesNotContain("PM0057", withoutStrict.Output + withoutStrict.Error);
        Assert.True(PdfFile.HasPdfSignature(lenient));
        Assert.Equal(0, hostChoice.ExitCode);
        Assert.Matches(@"Info: .*PM0006: ", hostChoice.Output);
        Assert.DoesNotContain("PM0057", hostChoice.Output + hostChoice.Error);
        Assert.True(PdfFile.HasPdfSignature(chosen));
    }
}
