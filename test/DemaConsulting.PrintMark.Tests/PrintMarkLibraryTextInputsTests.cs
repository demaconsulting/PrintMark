using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the text inputs of the library: one project that reads every kind of text input (a Markdown
///     file, a file of a fenced <c>include=</c>, a text file of a part, a metadata file, and a theme file) with a defect of
///     encoding in each, and a UTF-16 Markdown file with a byte order mark, through the public API with real files.
/// </summary>
public class PrintMarkLibraryTextInputsTests
{
    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    private static void WriteProject(ScratchDirectory scratch, bool strict)
    {
        var bad = Ascii("Caf");
        scratch.Write("a.md", Join(Ascii("# A\n\n```text {include=\"inc.log\"}\n```\n\n"), bad, [0xE9], Ascii("\n")));
        scratch.Write("inc.log", Join(Ascii("build\r\n"), Encoding.Unicode.GetBytes("started\r\n")));
        scratch.Write("wide.md", Join(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("# Wide\n\nCaf\u00E9.\n")));
        scratch.Write("tool.out", Join(Ascii("one\ntwo"), [0], Ascii("\n")));
        scratch.Write("meta.yaml", Join(Ascii("# caf"), [0xE9], Ascii("\ntitle: Kept\n")));
        scratch.Write("t.yaml", Join(Ascii("# caf"), [0xE9], Ascii("\nprintmark-theme: 1\n")));
        scratch.WriteText("printmark.yaml", $"printmark: 1\nstrict: {(strict ? "true" : "false")}\nmetadata-files: [meta.yaml]\ntheme: [t.yaml]\nfiles:\n  - a.md\n  - wide.md\n  - {{path: tool.out, as: text}}\n");
    }

    /// <summary>
    ///     Test that every kind of text input of a project reports a defect of encoding at its own file and line, that a
    ///     UTF-16 file with a byte order mark is converted with a note, and that the document is still made.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextInputs_EveryKindOfInput_ReportsItsEncodingDefectAtItsFileAndLine()
    {
        // Arrange: a project with a defect in each kind of input
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteProject(scratch, strict: false);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var pdf = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: five warnings, each at the place where it is fixed, one note for the converted file, and a PDF file
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        var warnings = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.TextNotUtf8).ToList();
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.Equal(
            [("a.md", 3), ("a.md", 6), ("meta.yaml", 1), ("printmark.yaml", 8), ("t.yaml", 1)],
            warnings.Select(d => (d.Source!, d.Line!.Value)).Order());
        Assert.Contains(warnings, d => d.Line == 3 && d.Message.StartsWith("The included file 'inc.log' is not valid UTF-8 text: it has a NUL byte at line 2", StringComparison.Ordinal));
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextConverted);
        Assert.Equal(("wide.md", DiagnosticSeverity.Info), (note.Source, note.Severity));
    }

    /// <summary>
    ///     Test that a strict project turns each defect of a loaded file into an error, so that the project is not compiled,
    ///     while the converted file stays a note.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextInputs_StrictProject_MakesEveryLoadedDefectAnError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteProject(scratch, strict: true);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: four errors of the loaded files (the include is read by the parser when the project is compiled)
        Assert.True(project.HasErrors);
        var errors = project.Diagnostics.Where(d => d.Code == DiagnosticCodes.TextNotUtf8).ToList();
        Assert.All(errors, error => Assert.Equal(DiagnosticSeverity.Error, error.Severity));
        Assert.Equal(
            [("a.md", 6), ("meta.yaml", 1), ("printmark.yaml", 8), ("t.yaml", 1)],
            errors.Select(d => (d.Source!, d.Line!.Value)).Order());
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.TextConverted).Severity);
    }
}
