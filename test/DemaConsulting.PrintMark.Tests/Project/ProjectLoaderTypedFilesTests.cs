using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the typed files of the ProjectLoader unit through the public <see cref="PrintMarkProject"/> API:
///     how a code, text, or picture file of a part becomes a source with listing or figure content, which types the
///     extensions give, what stays Markdown, and the problems that a file or a range of lines can have, with the file and line of
///     the entry that is reported.
/// </summary>
public class ProjectLoaderTypedFilesTests
{
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static PrintMarkProject Load(ScratchDirectory scratch, string project, ProjectOverrides? overrides = null)
    {
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, project, overrides);
    }

    private static MarkdownSource Source(PrintMarkProject project, string name) =>
        Assert.Single(project.Sources, source => source.Name == name);

    /// <summary>
    ///     Proves that the files of a part are typed by their extension: a code file is a listing with the language of the
    ///     extension, a log is a listing with no language, a picture is a figure, and a Markdown file, <c>.txt</c>, and a
    ///     file with an unknown extension are Markdown, all in the order written.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_FilesByExtension_AreListingsFiguresAndMarkdown()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [intro.md, src/Parser.cs, build.log, diagrams/flow.mmd, notes.txt, data.odd, rules.vhd]\n");
        Write(scratch, "intro.md", "# Intro\n");
        Write(scratch, "src/Parser.cs", "class Parser\r\n{\r\n}\r\n\r\n");
        Write(scratch, "build.log", "ok\n## not a heading\n");
        Write(scratch, "diagrams/flow.mmd", "graph TD; A-->B;\n");
        Write(scratch, "notes.txt", "# Notes\n");
        Write(scratch, "data.odd", "# Data\n");
        Write(scratch, "rules.vhd", "entity e is end;\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["intro.md", "src/Parser.cs", "build.log", "diagrams/flow.mmd", "notes.txt", "data.odd", "rules.vhd"], project.InputFiles);
        Assert.Null(Source(project, "intro.md").Content);
        Assert.Null(Source(project, "notes.txt").Content);
        Assert.Null(Source(project, "data.odd").Content);

        // Assert: the code is normalized to line feeds without the trailing blank lines, and the original text is kept for attachments
        var code = Source(project, "src/Parser.cs");
        Assert.Equal(new ListingContent("class Parser\n{\n}", "csharp", 1, null), code.Content);
        Assert.Equal("class Parser\r\n{\r\n}\r\n\r\n", code.Text);
        Assert.Equal(new ListingContent("ok\n## not a heading", null, 1, null), Source(project, "build.log").Content);
        Assert.Equal("vhdl", Assert.IsType<ListingContent>(Source(project, "rules.vhd").Content).Language);

        // Assert: a figure has no text, and its picture is the file name, looked for next to the source
        var figure = Assert.IsType<FigureContent>(Source(project, "diagrams/flow.mmd").Content);
        Assert.Equal((("flow.mmd", ".mmd"), "flow", (string?)null), ((figure.Picture.Path, figure.Picture.Extension), figure.Alt, figure.Caption));
        Assert.Equal(string.Empty, Source(project, "diagrams/flow.mmd").Text);
    }

    /// <summary>
    ///     Proves that the options of an entry reach the content: the language, the lines, the caption and label, the line
    ///     numbers and where they start, the highlighted lines, and for a figure the caption, label, width, alternative text,
    ///     and the resolution of a page.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_EntryOptions_ReachTheContent()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            files:
              - {path: Rules.inc, as: code, language: vhdl, lines: "2-3,5", caption: "Rules", label: "lst:rules", line-numbers: true, highlight: "2"}
              - {path: tool.out, as: text, start: 10}
              - {path: flow.mmd, caption: Flow, label: "fig:flow", width: 50%, alt: "The flow"}
              - {path: report.pdf, dpi: 150}
              - {path: plain.log, as: code}
            """);
        Write(scratch, "Rules.inc", "l1\nl2\nl3\nl4\nl5\nl6\n");
        Write(scratch, "tool.out", "x\ny\n");
        Write(scratch, "flow.mmd", "graph TD; A-->B;\n");
        Write(scratch, "report.pdf", "%PDF-1.4\n");
        Write(scratch, "plain.log", "p\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        var rules = Assert.IsType<ListingContent>(Source(project, "Rules.inc").Content);
        Assert.Equal(("l2\nl3\nl5", "vhdl", 2), (rules.Text, rules.Language, rules.FirstLine));
        var options = rules.Options!;
        Assert.Equal(((double?)null, true, 1, "Rules", "lst:rules", (bool?)null), (options.FontSize, options.LineNumbers, options.FirstLine, options.Caption, options.Label, options.Wrap));
        Assert.Equal([new LineRange(2, 2)], options.Highlight);

        // Assert: start numbers the lines from the given number, and the text file has no language
        var tool = Assert.IsType<ListingContent>(Source(project, "tool.out").Content);
        Assert.Equal(((string?)null, true, 10), (tool.Language, tool.Options!.LineNumbers, tool.Options.FirstLine));

        // Assert: a figure with its options
        var flow = Assert.IsType<FigureContent>(Source(project, "flow.mmd").Content);
        Assert.Equal((new Length(50, LengthUnit.Percent), "The flow", "Flow", "fig:flow"), (flow.Picture.Width, flow.Alt, flow.Caption, flow.Label));
        Assert.Null(flow.Picture.Options);
        var report = Assert.IsType<FigureContent>(Source(project, "report.pdf").Content);
        Assert.Equal([new KeyValuePair<string, string>("dpi", "150")], report.Picture.Options);

        // Assert: code of an extension with no language is plain
        Assert.Null(Assert.IsType<ListingContent>(Source(project, "plain.log").Content).Language);
    }

    /// <summary>
    ///     Proves that <c>as</c> overrides the type of the extension in both directions: a code file as Markdown, and a
    ///     <c>.txt</c> file as code or text.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_AsOverridesTheTypeOfTheExtension()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles:\n  - {path: notes.cs, as: markdown}\n  - {path: a.txt, as: code}\n  - {path: b.txt, as: text}\n");
        Write(scratch, "notes.cs", "# Notes in a cs file\n");
        Write(scratch, "a.txt", "a\n");
        Write(scratch, "b.txt", "b\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Null(Source(project, "notes.cs").Content);
        Assert.IsType<ListingContent>(Source(project, "a.txt").Content);
        Assert.Equal(new ListingContent("b", null, 1, null), Source(project, "b.txt").Content);
    }

    /// <summary>
    ///     Proves that a pattern entry types each file it matches by its own extension, with the options of the entry, and that
    ///     the matches keep the order of the pattern.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_PatternEntry_TypesEachMatchAndKeepsTheOptions()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles:\n  - {path: \"src/*\", caption: Source}\n  - \"more/*.cs\"\n");
        Write(scratch, "src/a.cs", "a\n");
        Write(scratch, "src/b.md", "# B\n");
        Write(scratch, "more/c.cs", "c\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert: the Markdown match is Markdown and the options of the entry are not applied to it
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["src/a.cs", "src/b.md", "more/c.cs"], project.InputFiles);
        Assert.Equal("Source", Assert.IsType<ListingContent>(Source(project, "src/a.cs").Content).Options!.Caption);
        Assert.Null(Source(project, "src/b.md").Content);
        Assert.IsType<ListingContent>(Source(project, "more/c.cs").Content);
    }

    /// <summary>
    ///     Proves that a code, text, or picture file that is missing is an error at the entry in the project file (file and
    ///     line of the entry), where a Markdown file that is missing is still reported against the file itself.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingTypedFile_IsAnErrorAtTheEntry()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles:\n  - here.md\n  - gone.cs\n  - {path: gone.log, caption: Gone}\n  - gone.png\n  - gone.md\n");
        Write(scratch, "here.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.True(project.HasErrors);
        var errors = project.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => (d.Source, d.Line, d.Message)).ToList();
        Assert.Equal(
            [
                ("printmark.yaml", (int?)4, "Input file 'gone.cs' was not found."),
                ("printmark.yaml", 5, "Input file 'gone.log' was not found."),
                ("printmark.yaml", 6, "Input file 'gone.png' was not found."),
                ("gone.md", null, "Input file 'gone.md' was not found.")
            ],
            errors);
        Assert.Equal(["here.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves that a file that the scope refuses (outside the roots of a confined scope) is an error at the entry that
    ///     names the refusal, so that file access applies to typed files as to every other input.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_TypedFileOutsideTheRoots_IsRefusedAtTheEntry()
    {
        // Arrange: a project in a folder, and a code file beside the folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles:\n  - ok.md\n  - ../outside.cs\n");
        Write(scratch, "p/ok.md", "x\n");
        Write(scratch, "outside.cs", "secret\n");
        var folder = Path.Join(scratch.Path, "p");
        using var scope = Scope.Contained(folder, [folder], LinkMode.Within);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        var error = Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(("printmark.yaml", 4), (error.Source, error.Line ?? 0));
        Assert.Contains("'../outside.cs' cannot be read", error.Message, StringComparison.Ordinal);
        Assert.Contains("outside the allowed roots", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(project.Sources, source => source.Text.Contains("secret", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a range of <c>lines</c> that runs past the end of the file is a warning at the entry (the lines that
    ///     exist are shown), that a range that chooses no line shows the whole file with a warning, that the warnings are errors
    ///     in a strict project, and that a project with a malformed range loads the whole file.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_LinesOutOfRange_IsAWarningAtTheEntryAndAnErrorWhenStrict()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles:\n  - {path: a.cs, lines: \"2-9\"}\n  - {path: b.cs, lines: \"20-30\"}\n  - {path: c.cs, lines: \"3-1\"}\n");
        foreach (var name in new[] { "a.cs", "b.cs", "c.cs" })
        {
            Write(scratch, name, "l1\nl2\nl3\n");
        }

        // Act
        var project = Load(scratch, "printmark.yaml");
        var strict = Load(scratch, "printmark.yaml", new ProjectOverrides { Strict = true });

        // Assert
        Assert.False(project.HasErrors);
        var warnings = project.Diagnostics.OrderBy(d => d.Line).ToList();
        Assert.All(warnings, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, "printmark.yaml"), (d.Severity, d.Code, d.Source)));
        Assert.Equal([3, 4, 5], warnings.Select(d => d.Line ?? 0));
        Assert.Contains("lines 2-9 (cut at the end of the file); the file has 3 lines.", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("the file has 3 lines and no line was chosen, so the whole file is shown.", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("'3-1' is not a list of line numbers", warnings[2].Message, StringComparison.Ordinal);
        Assert.Equal("l2\nl3", Assert.IsType<ListingContent>(Source(project, "a.cs").Content).Text);
        Assert.Equal(2, Assert.IsType<ListingContent>(Source(project, "a.cs").Content).FirstLine);
        Assert.Equal("l1\nl2\nl3", Assert.IsType<ListingContent>(Source(project, "b.cs").Content).Text);
        Assert.Equal("l1\nl2\nl3", Assert.IsType<ListingContent>(Source(project, "c.cs").Content).Text);

        // Assert: strict makes the three problems errors
        Assert.True(strict.HasErrors);
        Assert.Equal(3, strict.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>
    ///     Proves that the input files of a Pandoc defaults file stay Markdown whatever their extension, with and without an
    ///     <c>x-printmark</c> frame, and that a list of files with no project file is Markdown too.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_PandocInputsAndFileLists_AreAlwaysMarkdown()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "plain.yaml", "input-files: [a.cs, b.log]\n");
        Write(scratch, "frame.yaml", "input-files: [a.cs]\nx-printmark:\n  files: [\"${input-files}\", c.cs]\n");
        Write(scratch, "a.cs", "# A\n");
        Write(scratch, "b.log", "# B\n");
        Write(scratch, "c.cs", "class C {}\n");

        // Act
        var plain = Load(scratch, "plain.yaml");
        var framed = Load(scratch, "frame.yaml");
        using var scope = Scope.Trusted(scratch.Path);
        var list = PrintMarkProject.LoadFiles(scope, ["a.cs", "b.log"], null, TestContext.Current.CancellationToken);

        // Assert: every input is Markdown
        Assert.Empty(plain.Diagnostics);
        Assert.All(plain.Sources, source => Assert.Null(source.Content));
        Assert.Empty(list.Diagnostics);
        Assert.All(list.Sources, source => Assert.Null(source.Content));

        // Assert: the frame is native, so its own entry is typed, and the input of the defaults file is Markdown
        Assert.Empty(framed.Diagnostics);
        Assert.Null(Source(framed, "a.cs").Content);
        Assert.IsType<ListingContent>(Source(framed, "c.cs").Content);
    }

    /// <summary>
    ///     Proves that the same file listed twice, as two types or under two spellings, is reported once as listed more than
    ///     once and is read once.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SameFileTwice_IsReportedOnce()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles:\n  - a.cs\n  - {path: ./a.cs, as: text}\n");
        Write(scratch, "a.cs", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        var error = Assert.Single(project.Diagnostics);
        Assert.Contains("The input file 'a.cs' is listed more than once.", error.Message, StringComparison.Ordinal);
        Assert.Equal(["a.cs"], project.InputFiles);
        Assert.IsType<ListingContent>(Assert.Single(project.Sources).Content);
    }
}
