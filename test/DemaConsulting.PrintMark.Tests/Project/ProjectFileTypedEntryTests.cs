using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the typed entries of the <c>files</c> of a part in the ProjectFile unit: the type map of the
///     extensions, the <c>as</c> override, the options of a listing and of a figure, and the diagnostics with file and line.
/// </summary>
public class ProjectFileTypedEntryTests
{
    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Parse(string files, string path = "proj/printmark.yaml")
    {
        var diagnostics = new List<Diagnostic>();
        var yaml = "printmark: 1\nfiles:\n" + files;
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, path, diagnostics));
        Assert.Empty(diagnostics);
        return (ProjectFile.Parse(root, path, diagnostics), diagnostics);
    }

    /// <summary>
    ///     Proves the extension map: the code, text, and data extensions of the issue, the pictures that CanvasNet draws, and
    ///     Markdown for <c>.md</c>, <c>.markdown</c>, <c>.txt</c>, and everything else, in any case.
    /// </summary>
    [Theory]
    [InlineData("a.cs", "code")]
    [InlineData("a.c", "code")]
    [InlineData("a.cpp", "code")]
    [InlineData("a.h", "code")]
    [InlineData("a.hpp", "code")]
    [InlineData("a.py", "code")]
    [InlineData("a.ps1", "code")]
    [InlineData("a.sh", "code")]
    [InlineData("a.vhd", "code")]
    [InlineData("a.vhdl", "code")]
    [InlineData("a.js", "code")]
    [InlineData("a.ts", "code")]
    [InlineData("a.sql", "code")]
    [InlineData("a.json", "code")]
    [InlineData("a.yaml", "code")]
    [InlineData("a.xml", "code")]
    [InlineData("DIR/A.CS", "code")]
    [InlineData("a.log", "text")]
    [InlineData("a.out", "text")]
    [InlineData("a.png", "figure")]
    [InlineData("a.jpg", "figure")]
    [InlineData("a.svg", "figure")]
    [InlineData("a.pdf", "figure")]
    [InlineData("a.mmd", "figure")]
    [InlineData("a.puml", "figure")]
    [InlineData("a.vl.json", "figure")]
    [InlineData("a.scad", "figure")]
    [InlineData("a.md", "markdown")]
    [InlineData("a.markdown", "markdown")]
    [InlineData("a.txt", "markdown")]
    [InlineData("title.txt", "markdown")]
    [InlineData("a.unknown", "markdown")]
    [InlineData("README", "markdown")]
    [InlineData("a.yml", "markdown")]
    public void FileKinds_Of_Extension_GivesTheTypeOfTheMap(string path, string expected)
    {
        // Act
        var kind = FileKinds.Of(path);

        // Assert
        Assert.Equal(expected, FileKinds.NameOf(kind));
    }

    /// <summary>
    ///     Proves that the language of a code file comes from its extension: C and C++ headers, VHDL, and the data files.
    /// </summary>
    [Theory]
    [InlineData("a.cs", "csharp")]
    [InlineData("a.h", "c")]
    [InlineData("a.hpp", "cpp")]
    [InlineData("a.vhd", "vhdl")]
    [InlineData("a.sh", "shell")]
    [InlineData("a.json", "json")]
    [InlineData("a.log", null)]
    [InlineData("a.md", null)]
    public void FileKinds_LanguageOf_Extension_GivesTheLanguage(string path, string? expected)
    {
        // Act
        var language = FileKinds.LanguageOf(path);

        // Assert
        Assert.Equal(expected, language);
    }

    /// <summary>
    ///     Proves that a plain entry is kept as the text that it is, with the file and line of the entry, and that a map
    ///     entry gives its path, its type, and its options, in the order written.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_TypedEntries_AreReadWithTheirOptionsAndLines()
    {
        // Arrange
        const string files = """
              - intro.md
              - src/Parser.cs
              - {path: tool.out, as: text, caption: "Tool output", label: "lst:tool"}
              - {path: Rules.inc, as: code, language: vhdl, lines: "10-40,55", line-numbers: true, highlight: "12-13", start: 10}
              - {path: diagrams/flow.mmd, caption: Flow, label: "fig:flow", width: 50%, alt: "The flow"}
              - {path: report.pdf, dpi: 150}
              - {path: notes.txt, as: markdown}
            """;

        // Act
        var (model, diagnostics) = Parse(files);

        // Assert
        Assert.Empty(diagnostics);
        var part = Assert.Single(model!.Parts);
        Assert.Equal(
            ["proj/intro.md", "proj/src/Parser.cs", "proj/tool.out", "proj/Rules.inc", "proj/diagrams/flow.mmd", "proj/report.pdf", "proj/notes.txt"],
            part.Sources);
        var entries = part.Entries!;
        Assert.Equal(new FileEntry(Source: "proj/printmark.yaml", Line: 3), entries["proj/intro.md"]);
        Assert.Equal(new FileEntry(Source: "proj/printmark.yaml", Line: 4), entries["proj/src/Parser.cs"]);

        var tool = entries["proj/tool.out"];
        Assert.Equal((FileKind.Text, "Tool output", "lst:tool", 5), (tool.Kind, tool.Caption, tool.Label, tool.Line));

        var rules = entries["proj/Rules.inc"];
        Assert.Equal(FileKind.Code, rules.Kind);
        Assert.Equal("vhdl", rules.Language);
        Assert.Equal([new LineRange(10, 40), new LineRange(55, 55)], rules.Lines);
        Assert.True(rules.LineNumbers);
        Assert.Equal([new LineRange(12, 13)], rules.Highlight);
        Assert.Equal(10, rules.Start);

        var flow = entries["proj/diagrams/flow.mmd"];
        Assert.Equal(("Flow", "fig:flow", "The flow", new Length(50, LengthUnit.Percent)), (flow.Caption, flow.Label, flow.Alt, flow.Width));
        Assert.Equal(150, entries["proj/report.pdf"].Dpi);
        Assert.Equal(FileKind.Markdown, entries["proj/notes.txt"].Kind);
    }

    /// <summary>
    ///     Proves that typed entries work in a part of the <c>parts</c> list as well as in the top-level <c>files</c>, and
    ///     that an entry that is a glob pattern keeps its options for every file it matches.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_TypedEntriesInParts_AreReadAndPatternsKeepTheirOptions()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var yaml = "printmark: 1\nparts:\n  - id: code\n    files:\n      - {path: \"src/*.cs\", caption: Source}\n";
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, "printmark.yaml", diagnostics));

        // Act
        var model = ProjectFile.Parse(root, "printmark.yaml", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var part = Assert.Single(model!.Parts);
        Assert.Equal(["src/*.cs"], part.Sources);
        Assert.Equal("Source", part.Entries!["src/*.cs"].Caption);
        Assert.Equal(5, part.Entries["src/*.cs"].Line);
    }

    /// <summary>
    ///     Proves that an unknown <c>as</c>, a map with no <c>path</c>, an entry that is neither text nor a map, and a value of
    ///     the wrong kind are errors that name the file and the line of the value.
    /// </summary>
    [Theory]
    [InlineData("  - {path: a.cs, as: pdf}\n", 3, "'as' must be markdown, code, text, or figure, not 'pdf'.")]
    [InlineData("  - {path: a.cs, as: [code]}\n", 3, "'as' must be text, not a list.")]
    [InlineData("  - {as: code}\n", 3, "A file entry needs a 'path'.")]
    [InlineData("  - [a.cs]\n", 3, "must be text or a map with a 'path', not a list")]
    [InlineData("  - a.md\n  - {path: a.cs, line-numbers: 3}\n", 4, "'line-numbers' must be true or false.")]
    [InlineData("  - a.md\n  - {path: a.cs, start: x}\n", 4, "'start' must be a whole number")]
    [InlineData("  - {path: [a.cs]}\n", 3, "'path' must be text, not a list.")]
    public void ProjectFile_Parse_MistakesInATypedEntry_AreErrorsAtTheLine(string files, int line, string message)
    {
        // Act
        var (model, diagnostics) = Parse(files);

        // Assert: the entry that is not usable also leaves a list without a file, which is reported too
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(message, StringComparison.Ordinal));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Equal(("proj/printmark.yaml", line), (error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that a value that cannot be used (a bad <c>lines</c> or <c>highlight</c>, an unknown <c>language</c>, a
    ///     <c>label</c> without the prefix of its target, a <c>width</c> that is no length, a <c>dpi</c> out of range or on a
    ///     picture that has none) is a warning at the line of the value, with the model still given and the option ignored.
    /// </summary>
    [Theory]
    [InlineData("  - {path: a.cs, lines: \"40-10\"}\n", "'lines': '40-10' is not a list of line numbers", "The whole file is shown.")]
    [InlineData("  - {path: a.cs, highlight: \"x\"}\n", "'highlight': 'x' is not a list of line numbers", "No line stands out.")]
    [InlineData("  - {path: a.cs, language: klingon}\n", "The language 'klingon' is not one that PrintMark highlights", "plain text")]
    [InlineData("  - {path: a.cs, label: \"fig:a\"}\n", "'label' of a code file must start with 'lst:'", "ignored")]
    [InlineData("  - {path: a.png, label: \"lst:a\"}\n", "'label' of a figure file must start with 'fig:'", "ignored")]
    [InlineData("  - {path: a.png, width: wide}\n", "'width' must be a length such as 50%, 8cm, or 400px, not 'wide'", "natural size")]
    [InlineData("  - {path: a.pdf, dpi: 5}\n", "'dpi' must be a number from 36 to 1200, not '5'", "figure style")]
    [InlineData("  - {path: a.png, dpi: 150}\n", "'dpi' is not used by a 'png' picture", "ignored")]
    public void ProjectFile_Parse_UnusableValue_IsAWarningAtTheLineAndIsIgnored(string files, string message, string effect)
    {
        // Act
        var (model, diagnostics) = Parse(files);

        // Assert
        Assert.NotNull(model);
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem), (warning.Severity, warning.Code));
        Assert.Contains(message, warning.Message, StringComparison.Ordinal);
        Assert.Contains(effect, warning.Message, StringComparison.Ordinal);
        Assert.Equal(("proj/printmark.yaml", 3), (warning.Source, warning.Line ?? 0));
        var entry = Assert.Single(model.Parts[0].Entries!.Values);
        Assert.Null(entry.Lines);
        Assert.Null(entry.Dpi);
        Assert.Null(entry.Label);
    }

    /// <summary>
    ///     Proves that an option that does not apply to the type of the entry is a warning that names the options of the
    ///     type, that a Markdown file takes none, and that an entry that is a pattern with no <c>as</c> is not checked
    ///     because it may match files of several types.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_OptionOfAnotherType_IsAWarningNamingWhatTheTypeTakes()
    {
        // Arrange
        const string files = """
              - {path: a.cs, width: 50%}
              - {path: b.log, language: c}
              - {path: c.png, lines: "1-3"}
              - {path: d.md, caption: Notes}
              - {path: "e/*", caption: Whatever, width: 50%}
              - {path: f.cs, caption: Fine, label: "lst:f"}
            """;

        // Act
        var (model, diagnostics) = Parse(files);

        // Assert
        Assert.NotNull(model);
        Assert.Equal(
            [
                ("'width' does not apply to a code file", 3),
                ("'language' does not apply to a text file", 4),
                ("'lines' does not apply to a figure file", 5),
                ("'caption' does not apply to a markdown file", 6)
            ],
            diagnostics.Select(d => (d.Message[..d.Message.IndexOf(" and is ignored", StringComparison.Ordinal)], d.Line ?? 0)));
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Contains("a Markdown file takes no option", diagnostics[3].Message, StringComparison.Ordinal);
        Assert.Contains("a figure file takes caption, label, width, alt, dpi.", diagnostics[2].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown key of an entry is reported as PM0013 with a suggestion at the line of the key, like an
    ///     unknown key anywhere else in the file, and that a free-form <c>x-</c> key is not.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_UnknownKeyOfAnEntry_IsPM0013WithASuggestion()
    {
        // Act
        var (model, diagnostics) = Parse("  - {path: a.cs, captions: Typo, x-note: free}\n");

        // Assert
        Assert.NotNull(model);
        var warning = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.UnknownKey, warning.Code);
        Assert.Contains("Unknown key 'captions' in a file entry; it is ignored. Did you mean 'caption'?", warning.Message, StringComparison.Ordinal);
        Assert.Equal(3, warning.Line);
    }

    /// <summary>
    ///     Proves that a Markdown entry that is a map without options is not warned about, and that the token of the input
    ///     files is refused in a native project even as the path of a map entry.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_MarkdownMapEntryAndInputFilesToken_AreHandled()
    {
        // Act
        var (plain, plainDiagnostics) = Parse("  - {path: a.md, as: markdown}\n");
        var (token, tokenDiagnostics) = Parse("  - {path: \"${input-files}\"}\n");

        // Assert
        Assert.Empty(plainDiagnostics);
        Assert.Equal(FileKind.Markdown, plain!.Parts[0].Entries!["proj/a.md"].Kind);
        Assert.Null(token);
        Assert.Contains(tokenDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("${input-files}", StringComparison.Ordinal) && d.Line == 3);
    }
}
