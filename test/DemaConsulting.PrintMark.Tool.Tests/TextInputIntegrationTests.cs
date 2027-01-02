using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the text inputs with the tool as a process: the Markdown file that Windows PowerShell 5.1
///     leaves when it appends UTF-16LE to a UTF-8 file is a warning with the file, the line, and the byte offset that
///     <c>--strict</c> turns into a failure of the run, and a UTF-16 file with a byte order mark is converted with a note.
/// </summary>
[Collection("Sequential")]
public class TextInputIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    private (int Exit, string Output, string Error) Run(ScratchDirectory folder, params string[] arguments)
    {
        var exit = Runner.RunSeparately(out var stdout, out var stderr, folder.Path, "dotnet", [_dllPath, .. arguments]);
        return (exit, stdout, stderr);
    }

    /// <summary>
    ///     Test that the file of the issue is a warning with the file, the line, and the byte offset, and a PDF file is
    ///     still written; that <c>--strict</c> fails the run (exit code 1, no PDF file); and that a UTF-16 file with a byte
    ///     order mark is converted with a note that does not fail a strict run.
    /// </summary>
    [Fact]
    public void PrintMarkTool_TextInputs_MixedUtf8AndUtf16_WarnsAndStrictFailsTheRun()
    {
        // Arrange: a report that PowerShell 5.1 wrote as UTF-8 with a byte order mark and then appended UTF-16LE to, a
        // UTF-16LE file with a byte order mark, and a project that lists the report
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("report.md", [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. Encoding.ASCII.GetBytes("# Report\r\n"), .. Encoding.Unicode.GetBytes("The following reports are ready\r\n")]);
        folder.Write("wide.md", [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("# Wide\n\nCaf\u00E9.\n")]);
        folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [report.md]\n");

        // Act
        var lenient = Run(folder, "report.md", "--output", "lenient.pdf");
        var strict = Run(folder, "report.md", "--strict", "--output", "strict.pdf");
        var project = Run(folder, "printmark.yaml", "--strict", "--output", "project.pdf");
        var wide = Run(folder, "wide.md", "--strict", "--output", "wide.pdf");

        // Assert: a warning and a PDF file; an error, exit code 1, and no PDF file, with a file and a project; a note
        Assert.Equal(0, lenient.Exit);
        Assert.Contains("report.md:2: PM0055: Input file 'report.md' is not valid UTF-8 text: it has a NUL byte at line 2, byte offset 14; the text looks like UTF-16LE (alternating NUL bytes). Save the file as UTF-8.", lenient.Error, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "lenient.pdf")));
        Assert.Equal(1, strict.Exit);
        Assert.Contains("Error: report.md:2: PM0055: ", strict.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
        Assert.Equal(1, project.Exit);
        Assert.Contains("PM0055: ", project.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "project.pdf")));
        Assert.Equal(0, wide.Exit);
        Assert.Contains("PM0056: Input file 'wide.md' is UTF-16LE text with a byte order mark", wide.Output, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "wide.pdf")));
    }
}
