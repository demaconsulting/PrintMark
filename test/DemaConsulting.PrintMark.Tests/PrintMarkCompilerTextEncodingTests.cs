using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the text inputs of the Compiler unit: every input that PrintMark reads as text (a Markdown file, the
///     files of a project, a theme, the file of a fenced <c>include=</c>) goes through the one decoder, so that a file that is
///     not valid UTF-8 (invalid bytes, a NUL or control character, UTF-8 mixed with UTF-16) is reported as PM0055 at its
///     file and line and a UTF-16 or UTF-32 file with a byte order mark is converted with the note PM0056, while the PDF file
///     is still made.
/// </summary>
public class PrintMarkCompilerTextEncodingTests
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    /// <summary>
    ///     The file of the issue: UTF-8 with a byte order mark, then UTF-16LE lines that PowerShell 5.1 appended.
    /// </summary>
    private static byte[] PowerShellMix() =>
        Join(Utf8Bom, Ascii("# Report\r\n"), Encoding.Unicode.GetBytes("The following reports are ready\r\n"));

    private static PrintMarkProject LoadProject(ScratchDirectory scratch, string yaml, ProjectOverrides? overrides = null)
    {
        scratch.WriteText("printmark.yaml", yaml);
        var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, "printmark.yaml", overrides, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Proves the case of the issue: a file that mixes UTF-8 and UTF-16LE is reported as a warning at its file and line
    ///     with the byte offset and the UTF-16LE hint, and the PDF file is still made.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FileThatMixesUtf8AndUtf16_WarnsWithFileLineAndOffsetAndStillWritesThePdf()
    {
        // Arrange: the file as PowerShell 5.1 leaves it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("report.md", PowerShellMix());
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var pdf = new PrintMarkCompiler().Compile([MarkdownSource.FromFile(scope, "report.md")], out var result);

        // Assert: a warning (the build succeeds) that names the file, the line, and the offset
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal((DiagnosticSeverity.Warning, "report.md", (int?)2), (warning.Severity, warning.Source, warning.Line));
        Assert.Contains("Input file 'report.md' is not valid UTF-8 text: it has a NUL byte at line 2, byte offset 14; the text looks like UTF-16LE (alternating NUL bytes). Save the file as UTF-8.", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a NUL byte and a lone invalid byte in a Markdown file are each reported at the line and the offset of
    ///     the byte, and that the bad byte is shown as U+FFFD in the text of the source.
    /// </summary>
    [Theory]
    [InlineData("nul", 3, 8, "a NUL byte")]
    [InlineData("invalid", 3, 8, "an invalid byte 0xE9")]
    public void PrintMarkCompiler_Compile_NulByteOrInvalidByte_IsReportedAtItsLine(string kind, int line, int offset, string reason)
    {
        // Arrange: the bad byte after "Caf" on the third line
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("a.md", Join(Ascii("# A\n\nCaf"), [(byte)(kind == "nul" ? 0 : 0xE9)], Ascii("\n")));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var source = MarkdownSource.FromFile(scope, "a.md");
        new PrintMarkCompiler().Compile([source], out var result);

        // Assert: one warning with the reason, and the replacement character only for the invalid byte
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal(("a.md", (int?)line), (warning.Source, warning.Line));
        Assert.Contains($"{reason} at line {line}, byte offset {offset}", warning.Message, StringComparison.Ordinal);
        Assert.Equal(kind == "invalid", source.Text.Contains((char)0xFFFD, StringComparison.Ordinal));
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that a UTF-16LE file and a UTF-16BE file with a byte order mark are read correctly, with the note PM0056 and
    ///     no warning, and that a UTF-8 file with a byte order mark is reported by nothing.
    /// </summary>
    [Theory]
    [InlineData("UTF-16LE")]
    [InlineData("UTF-16BE")]
    [InlineData("UTF-8")]
    public void PrintMarkCompiler_Compile_WideFileWithAByteOrderMark_IsConvertedWithANote(string name)
    {
        // Arrange: the same text in the encoding, after its byte order mark
        Encoding encoding = name switch
        {
            "UTF-16LE" => new UnicodeEncoding(false, true),
            "UTF-16BE" => new UnicodeEncoding(true, true),
            _ => new UTF8Encoding(true)
        };
        const string text = "# Caf\u00E9\n\nA check mark \u2713.\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("a.md", Join(encoding.GetPreamble(), encoding.GetBytes(text)));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var source = MarkdownSource.FromFile(scope, "a.md");
        new PrintMarkCompiler().Compile([source], out var result);

        // Assert: the text is right, and only a converted file has a note
        Assert.Equal(text, source.Text);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        var notes = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.TextConverted).ToList();
        if (name == "UTF-8")
        {
            Assert.Empty(notes);
        }
        else
        {
            var note = Assert.Single(notes);
            Assert.Equal((DiagnosticSeverity.Info, "a.md", (int?)null), (note.Severity, note.Source, note.Line));
            Assert.Contains($"is {name} text with a byte order mark; it was converted to UTF-8 text", note.Message, StringComparison.Ordinal);
        }

        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that a Markdown file that a resolver serves is checked like a file of a scope.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MarkdownSourceFromAResolver_IsCheckedLikeAFile()
    {
        // Arrange: a file held in memory that has a lone invalid byte
        var resources = new MemoryResources().Add("docs/a.md", Join(Ascii("# A\n\nx"), [0xFF], Ascii("y\n")));

        // Act
        var source = MarkdownSource.FromResource(resources, "docs/a.md");
        new PrintMarkCompiler(new CompileOptions { Resources = resources }).Compile([source], out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal(("docs/a.md", (int?)3), (warning.Source, warning.Line));
        Assert.Contains("x\uFFFDy", source.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file shown by a fence with <c>include=</c> that is not valid UTF-8 is reported at the file and the
    ///     line of the fence and names the included file with its own line and offset, and that the PDF file is still made.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_IncludedFileThatIsNotUtf8_IsReportedAtTheFenceAndNamesTheFile()
    {
        // Arrange: a log that a PowerShell 5.1 script wrote, included on line 3 of the Markdown file
        var resources = new MemoryResources().Add("docs/out/build.log", PowerShellMix());
        var source = new MarkdownSource("docs/guide.md", "# Guide\n\n```text {include=\"out/build.log\"}\n```\n");

        // Act
        var pdf = new PrintMarkCompiler(new CompileOptions { Resources = resources }).Compile([source], out var result);

        // Assert: reported at the fence, with the included file named
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal((DiagnosticSeverity.Warning, "docs/guide.md", (int?)3), (warning.Severity, warning.Source, warning.Line));
        Assert.Contains("The included file 'out/build.log' is not valid UTF-8 text: it has a NUL byte at line 2, byte offset 14", warning.Message, StringComparison.Ordinal);
        Assert.Contains("UTF-16LE", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an included file with a UTF-16 byte order mark is shown correctly with the note PM0056 at the fence,
    ///     and that the warning of a bad included file is an error when the links are strict (a strict project).
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFence_ConvertsUtf16AndEscalatesABadFileInStrictMode()
    {
        // Arrange: one file in UTF-16LE with a mark, one that mixes encodings
        var resources = new MemoryResources()
            .Add("docs/wide.txt", Join(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("line one\r\nCaf\u00E9\r\n")))
            .Add("docs/bad.txt", PowerShellMix());
        var source = new MarkdownSource("docs/guide.md", "```text {include=\"wide.txt\"}\n```\n\n```text {include=\"bad.txt\"}\n```\n");

        // Act: not strict, then strict
        var lenient = MarkdownParser.Parse([source], LinkTargets.ForNames([source], null, string.Empty, false), includes: new IncludeReader(resources), cancellationToken: TestContext.Current.CancellationToken);
        var strict = MarkdownParser.Parse([source], LinkTargets.ForNames([source], null, string.Empty, true), includes: new IncludeReader(resources), cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the converted file is shown with a note; the bad file is a warning, and an error when strict
        Assert.Equal("line one\nCaf\u00E9", lenient.Document.Blocks.OfType<CodeBlock>().First().Text);
        var note = Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.TextConverted);
        Assert.Equal((DiagnosticSeverity.Info, "docs/guide.md", (int?)1), (note.Severity, note.Source, note.Line));
        var bad = Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal((DiagnosticSeverity.Warning, (int?)4), (bad.Severity, bad.Line));
        Assert.Equal([DiagnosticSeverity.Info, DiagnosticSeverity.Error], strict.Diagnostics.Select(d => d.Severity));
    }

    /// <summary>
    ///     Proves that a project reports a Markdown file that is not valid UTF-8 as a warning that the PDF file survives,
    ///     and as an error when the project is strict (so that <c>--strict</c> fails the build).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkProject_Load_MarkdownFileThatIsNotUtf8_IsAWarningAndAnErrorWhenStrict(bool strict)
    {
        // Arrange: a project with the file of the issue
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("report.md", PowerShellMix());

        // Act
        var project = LoadProject(scratch, $"printmark: 1\nstrict: {(strict ? "true" : "false")}\nfiles: [report.md]\n");

        // Assert: the severity follows strict mode, and the file and line are those of the Markdown file
        var finding = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal((strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, "report.md", (int?)2), (finding.Severity, finding.Source, finding.Line));
        Assert.Equal(strict, project.HasErrors);
        if (!strict)
        {
            Assert.NotEmpty(new PrintMarkCompiler().Compile(project, out _));
        }
    }

    /// <summary>
    ///     Proves that a code or text file listed in a part is decoded like the others, and that its problem is reported at
    ///     its entry in the project file and names the file.
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_TypedFileThatIsNotUtf8_IsReportedAtItsEntry()
    {
        // Arrange: a text file with a NUL byte, listed on line 4 of the project file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n");
        scratch.Write("tool.out", Join(Ascii("one\ntwo"), [0], Ascii("\n")));

        // Act
        var project = LoadProject(scratch, "printmark: 1\nfiles:\n  - a.md\n  - {path: tool.out, as: text}\n");

        // Assert
        var finding = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal(("printmark.yaml", (int?)4), (finding.Source, finding.Line));
        Assert.Contains("Input file 'tool.out' is not valid UTF-8 text: it has a NUL byte at line 2, byte offset 7", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a metadata file, a theme file of a project, and the project file itself are decoded like the others.
    /// </summary>
    [Theory]
    [InlineData("metadata", "Metadata file 'meta.yaml'")]
    [InlineData("theme", "Theme file 't.yaml'")]
    [InlineData("project", "Project file 'printmark.yaml'")]
    public void PrintMarkProject_Load_YamlFileThatIsNotUtf8_IsReported(string kind, string subject)
    {
        // Arrange: a comment with an invalid byte in the file of the kind
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n");
        var bad = Join(Ascii("# caf"), [0xE9], Ascii("\n"));
        switch (kind)
        {
            case "metadata":
                scratch.Write("meta.yaml", Join(bad, Ascii("title: Kept\n")));
                scratch.WriteText("printmark.yaml", "printmark: 1\nmetadata-files: [meta.yaml]\nfiles: [a.md]\n");
                break;
            case "theme":
                scratch.Write("t.yaml", Join(bad, Ascii("printmark-theme: 1\n")));
                scratch.WriteText("printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nfiles: [a.md]\n");
                break;
            default:
                scratch.Write("printmark.yaml", Join(bad, Ascii("printmark: 1\nfiles: [a.md]\n")));
                break;
        }

        // Act
        var project = PrintMarkProject.Load(Scope.Trusted(scratch.Path), "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: one warning that names the kind of file and its line
        var finding = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.StartsWith($"{subject} is not valid UTF-8 text: it has an invalid byte 0xE9 at line 1, byte offset 5", finding.Message, StringComparison.Ordinal);
        Assert.Equal((DiagnosticSeverity.Warning, (int?)1), (finding.Severity, finding.Line));
        Assert.False(project.HasErrors);
    }

    /// <summary>
    ///     Proves that a theme made from a file or from a stream is decoded like the others and reported when it is applied,
    ///     and that a UTF-16 theme with a byte order mark is converted with a note.
    /// </summary>
    [Fact]
    public void ThemeSource_FromFileAndFromStream_AreDecodedWithTheSameRules()
    {
        // Arrange: a theme file with an invalid byte, and a UTF-16LE theme with a mark in a stream
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("bad.yaml", Join(Ascii("# caf"), [0xE9], Ascii("\nprintmark-theme: 1\n")));
        using var scope = Scope.Trusted(scratch.Path);
        using var stream = new MemoryStream(Join(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("printmark-theme: 1\n")));

        // Act
        var fromFile = ThemeSource.FromFile(scope, "bad.yaml");
        var fromStream = ThemeSource.FromStream("wide", stream);
        new PrintMarkCompiler(new CompileOptions { Themes = [fromFile, fromStream] }).Compile([new MarkdownSource("a.md", "# A")], out var result);

        // Assert: a warning for the file, a note for the stream, both at the name of the theme
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal(("bad.yaml", (int?)1), (warning.Source, warning.Line));
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextConverted);
        Assert.Equal("wide", note.Source);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that a theme that the invoker chose (a host file) is decoded like the others, with the warning reported
    ///     when the project is loaded, and that the theme still applies.
    /// </summary>
    [Fact]
    public void ThemeSource_FromHostFile_IsDecodedAndStillApplies()
    {
        // Arrange: a host theme with an invalid byte in a comment
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n");
        scratch.Write("host.yaml", Join(Ascii("# caf"), [0xE9], Ascii("\nprintmark-theme: 1\n")));
        scratch.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        using var host = Scope.Trusted(scratch.Path);
        var overrides = new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "host.yaml")] };

        // Act
        var project = PrintMarkProject.Load(host, "printmark.yaml", overrides, TestContext.Current.CancellationToken);

        // Assert: one warning at the theme file, and no error
        var warning = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8);
        Assert.Equal(("host.yaml", DiagnosticSeverity.Warning), (warning.Source, warning.Severity));
        Assert.False(project.HasErrors);
    }

    /// <summary>
    ///     Proves that the severity overrides apply to the new codes: the warning can be raised to an error (the file fails
    ///     the build although strict mode is off), or lowered to a note, and the note can be raised.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_SeverityOverrides_ApplyToTheTextCodes()
    {
        // Arrange: a file that is not valid UTF-8, and one that was converted
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("bad.md", PowerShellMix());
        scratch.Write("wide.md", Join(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("# Wide\n")));
        using var scope = Scope.Trusted(scratch.Path);
        var bad = MarkdownSource.FromFile(scope, "bad.md");
        var wide = MarkdownSource.FromFile(scope, "wide.md");
        var raise = new CompileOptions { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.TextNotUtf8] = DiagnosticSeverity.Error, [DiagnosticCodes.TextConverted] = DiagnosticSeverity.Warning } };
        var lower = new CompileOptions { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.TextNotUtf8] = DiagnosticSeverity.Info } };

        // Act
        new PrintMarkCompiler(raise).Compile([bad, wide], out var raised);
        new PrintMarkCompiler(lower).Compile([bad], out var lowered);

        // Assert: raised to an error and a warning, and lowered to a note that does not fail
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(raised.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8).Severity);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(raised.Diagnostics, d => d.Code == DiagnosticCodes.TextConverted).Severity);
        Assert.False(raised.Success);
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(lowered.Diagnostics, d => d.Code == DiagnosticCodes.TextNotUtf8).Severity);
        Assert.True(lowered.Success);
    }
}
