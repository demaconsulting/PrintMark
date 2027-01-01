using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the frame of a Pandoc defaults file (the <c>x-printmark</c> key of the PandocImport unit): the inline
///     native keys, the <c>project</c> pointer, the <c>${input-files}</c> token, the merge rules, and the base folder.
/// </summary>
public class PandocFrameTests
{
    private const string Path = "docs/x/definition.yaml";

    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Import(
        string yaml,
        bool? defaultsFileBase = null,
        Func<string, ProjectFile?>? loadProject = null)
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, Path, diagnostics));
        return (PandocImport.Parse(root, Path, diagnostics, defaultsFileBase, loadProject), diagnostics);
    }

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = System.IO.Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static PrintMarkProject Load(ScratchDirectory scratch, string project, ProjectOverrides? overrides = null)
    {
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, project, overrides);
    }

    /// <summary>
    ///     Proves that native keys written in the frame form the project: theme files, a cover, signatories, revisions, and
    ///     the output, with their paths relative to the folder of the defaults file and the input at the token.
    /// </summary>
    [Fact]
    public void PandocFrame_InlineFrame_ThemeCoverSignatoriesRevisions()
    {
        // Arrange
        const string Yaml = """
            input-files: [docs/x/intro.md]
            x-printmark:
              theme: [brand.theme.yaml]
              output: out/{title}.pdf
              parts:
                - {id: cover, kind: cover}
                - {id: body, files: ["${input-files}"]}
                - {id: rev, kind: revisions}
                - {id: sign, kind: signatories}
            """;

        // Act
        var (model, diagnostics) = Import(Yaml);

        // Assert
        Assert.NotNull(model);
        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(["docs/x/brand.theme.yaml"], model.ThemeFiles);
        Assert.Equal("out/{title}.pdf", model.Output);
        Assert.Equal([PartKind.Cover, PartKind.Content, PartKind.Revisions, PartKind.Signatories], model.Parts.Select(p => p.Kind));
        Assert.Equal(["docs/x/intro.md"], model.Parts[1].Sources);
        Assert.Equal("docs/x", model.Folder);
    }

    /// <summary>
    ///     Proves that the token is replaced by the input files, in place and in order, between other entries.
    /// </summary>
    [Fact]
    public void PandocFrame_InputFilesToken_ReplacedByInputFiles()
    {
        // Arrange
        const string Yaml = """
            input-files: [a.md, b.md]
            x-printmark:
              base: defaults-file
              files: [first.md, "${input-files}", last.md]
            """;

        // Act
        var (model, diagnostics) = Import(Yaml);

        // Assert: the frame paths and the Pandoc paths are both relative to the defaults file here
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal(["docs/x/first.md", "docs/x/a.md", "docs/x/b.md", "docs/x/last.md"], Assert.Single(model.Parts).Sources);
    }

    /// <summary>
    ///     Proves that a frame without <c>parts</c> and <c>files</c> gets one implicit body part with the input files.
    /// </summary>
    [Fact]
    public void PandocFrame_NoPartsInFrame_ImplicitBody()
    {
        // Arrange
        const string Yaml = """
            input-files: [a.md]
            x-printmark:
              theme: [t.yaml]
            """;

        // Act
        var (model, diagnostics) = Import(Yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        var body = Assert.Single(model.Parts);
        Assert.Equal((ProjectFile.ShorthandPartId, PartKind.Content), (body.Id, body.Kind));
        Assert.Equal(["a.md"], body.Sources);
    }

    /// <summary>
    ///     Proves that input files that no part uses are a PM0012 warning, which a strict project turns into an error.
    /// </summary>
    [Fact]
    public void PandocFrame_FrameWithoutToken_InputFilesUnused_WarningErrorInStrict()
    {
        // Arrange: the frame lists its own files and never mentions the token
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d/definition.yaml", "input-files: [d/a.md]\nx-printmark:\n  files: [own.md]\n");
        Write(scratch, "d/own.md", "Own\n");
        Write(scratch, "d/a.md", "A\n");

        // Act
        var lenient = Load(scratch, "d/definition.yaml");
        var strict = Load(scratch, "d/definition.yaml", new ProjectOverrides { Strict = true });

        // Assert
        var warning = Assert.Single(lenient.Diagnostics, d => d.Message.Contains("not used", StringComparison.Ordinal));
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem), (warning.Severity, warning.Code));
        Assert.False(lenient.HasErrors);
        Assert.Equal(["d/own.md"], lenient.InputFiles);
        Assert.True(strict.HasErrors);
        Assert.Contains(strict.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.ProjectFileProblem } && d.Message.Contains("not used", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a frame whose parts use the token but a defaults file without input files is an error, and that a
    ///     token used twice is an error.
    /// </summary>
    [Fact]
    public void PandocFrame_TokenWithoutInputFilesOrUsedTwice_Error()
    {
        // Act
        var (_, noInputs) = Import("x-printmark:\n  files: [\"${input-files}\"]\n");
        var (_, twice) = Import("input-files: [a.md]\nx-printmark:\n  parts:\n    - {id: one, files: [\"${input-files}\"]}\n    - {id: two, files: [\"${input-files}\"]}\n");

        // Assert
        Assert.Contains(noInputs, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("no 'input-files'", StringComparison.Ordinal));
        Assert.Contains(twice, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("may be used once", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the token is an error with guidance in a native project file.
    /// </summary>
    [Fact]
    public void PandocFrame_TokenInNativeProject_Error()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [\"${input-files}\"]\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.True(project.HasErrors);
        var error = project.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains("x-printmark", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>project</c> loads a native project through the scope, relative to the defaults file, and that the
    ///     Pandoc input goes where the project puts the token.
    /// </summary>
    [Fact]
    public void PandocFrame_ProjectPointer_LoadsNativeProject()
    {
        // Arrange: the project is in another folder than the defaults file; its paths are relative to itself
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d/definition.yaml", "input-files: [d/a.md]\nmetadata: {subtitle: From Pandoc}\nx-printmark:\n  project: ../shared/printmark.yaml\n");
        Write(scratch, "shared/printmark.yaml", "printmark: 1\nmetadata: {title: Shared}\nparts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [\"${input-files}\", tail.md]}\n");
        Write(scratch, "shared/tail.md", "Tail\n");
        Write(scratch, "d/a.md", "A\n");

        // Act
        var project = Load(scratch, "d/definition.yaml");

        // Assert: the Pandoc input is relative to the working folder; the project's own file to the project
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["d/a.md", "shared/tail.md"], project.InputFiles);
        Assert.Equal(PartKind.Cover, project.Model!.Parts[0].Kind);
        Assert.Equal("Shared", Assert.IsType<MetaScalar>(project.Metadata.TryGet("title", out var title) ? title : null).Text);
        Assert.Equal("From Pandoc", Assert.IsType<MetaScalar>(project.Metadata.TryGet("subtitle", out var subtitle) ? subtitle : null).Text);
    }

    /// <summary>
    ///     Proves that <c>project</c> cannot be combined with native keys, and that a missing or foreign file is reported.
    /// </summary>
    [Fact]
    public void PandocFrame_ProjectAndInlineKeys_Error()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d/definition.yaml", "input-files: [d/a.md]\nx-printmark:\n  project: p.yaml\n  theme: [t.yaml]\n");
        Write(scratch, "d/other.yaml", "input-files: [d/a.md]\nx-printmark:\n  project: not-native.yaml\n");
        Write(scratch, "d/not-native.yaml", "input-files: [a.md]\n");
        Write(scratch, "d/missing.yaml", "input-files: [d/a.md]\nx-printmark:\n  project: gone.yaml\n");
        Write(scratch, "d/a.md", "A\n");

        // Act
        var combined = Load(scratch, "d/definition.yaml");
        var foreign = Load(scratch, "d/other.yaml");
        var missing = Load(scratch, "d/missing.yaml");

        // Assert
        Assert.Contains(combined.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("cannot be combined", StringComparison.Ordinal));
        Assert.Contains(foreign.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("native project file", StringComparison.Ordinal));
        Assert.Contains(missing.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("was not found", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the <c>files</c> of the frame next to <c>project</c> are added after the input files to the part of
    ///     the shared project that lists the token, as typed entries, relative to the defaults file.
    /// </summary>
    [Fact]
    public void PandocFrame_ProjectWithFiles_AddsTypedEntriesAfterTheInputFiles()
    {
        // Arrange: a collection with a typed file of its own, and a shared project whose body lists the token and a tail
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d/definition.yaml", "input-files: [d/a.md]\nx-printmark:\n  project: ../shared/printmark.yaml\n  files:\n    - {path: rules.inc, as: code, caption: The rules, lines: \"1-2\"}\n    - notes.md\n");
        Write(scratch, "shared/printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [\"${input-files}\", tail.md]}\n");
        Write(scratch, "shared/tail.md", "Tail\n");
        Write(scratch, "d/a.md", "A\n");
        Write(scratch, "d/rules.inc", "one\ntwo\nthree\n");
        Write(scratch, "d/notes.md", "Notes\n");

        // Act
        var project = Load(scratch, "d/definition.yaml");

        // Assert: the entries follow the input files and the files of the project, in order, with the options of the entry
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["d/a.md", "shared/tail.md", "d/rules.inc", "d/notes.md"], project.InputFiles);
        var entries = Assert.Single(project.Model!.Parts, part => part.Id == "body").Entries!;
        Assert.Equal(FileKind.Code, entries["d/rules.inc"].Kind);
        Assert.Equal("The rules", entries["d/rules.inc"].Caption);
        Assert.Equal(FileKind.Markdown, entries["d/a.md"].Kind);
    }

    /// <summary>
    ///     Proves the errors of <c>files</c> next to <c>project</c>: the shared project has no part with the token, the
    ///     token is listed in the frame, and another native key is still refused.
    /// </summary>
    [Fact]
    public void PandocFrame_ProjectWithFiles_ReportsWhatCannotBeAdded()
    {
        // Arrange: a project with no token, a project with one, and a frame with the token or a theme
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "none.yaml", "input-files: [a.md]\nx-printmark: {project: no-token.yaml, files: [b.md]}\n");
        Write(scratch, "no-token.yaml", "printmark: 1\nfiles: [c.md]\n");
        Write(scratch, "token.yaml", "input-files: [a.md]\nx-printmark: {project: with-token.yaml, files: [\"${input-files}\"]}\n");
        Write(scratch, "with-token.yaml", "printmark: 1\nfiles: [\"${input-files}\"]\n");
        Write(scratch, "twice.yaml", "input-files: [a.md]\nx-printmark: {project: with-token.yaml, files: [a.md]}\n");
        Write(scratch, "theme.yaml", "input-files: [a.md]\nx-printmark: {project: with-token.yaml, files: [b.md], theme: [t.yaml]}\n");
        foreach (var name in new[] { "a.md", "b.md", "c.md" })
        {
            Write(scratch, name, "Text\n");
        }

        // Act
        var none = Load(scratch, "none.yaml");
        var token = Load(scratch, "token.yaml");
        var twice = Load(scratch, "twice.yaml");
        var theme = Load(scratch, "theme.yaml");

        // Assert: each is an error of the project file, and the message says what to do
        Assert.Contains(none.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("and the project has none", StringComparison.Ordinal));
        Assert.Contains(token.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("cannot list '${input-files}' itself", StringComparison.Ordinal));
        Assert.Contains(twice.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("more than once", StringComparison.Ordinal));
        Assert.Contains(theme.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("except 'files'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that <c>files</c> next to <c>project</c> reads through the import when a loader is given, and that an
    ///     empty list leaves the shared project as it is.
    /// </summary>
    [Fact]
    public void PandocFrame_ProjectWithEmptyFiles_LeavesTheSharedProjectAsItIs()
    {
        // Arrange: a shared project and a frame with an empty list
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d.yaml", "input-files: [a.md]\nx-printmark: {project: shared.yaml, files: []}\n");
        Write(scratch, "shared.yaml", "printmark: 1\nfiles: [\"${input-files}\"]\n");
        Write(scratch, "a.md", "A\n");

        // Act
        var project = Load(scratch, "d.yaml");

        // Assert
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["a.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves that the <c>files</c> of a frame that has no <c>project</c> still read as before (the inline
    ///     frame), with the token and a typed entry.
    /// </summary>
    [Fact]
    public void PandocFrame_InlineFilesWithToken_StillReadAsBefore()
    {
        // Arrange: an inline frame that lists the token and a typed file
        const string Yaml = """
            input-files: [a.md]
            x-printmark:
              files: ["${input-files}", {path: rules.inc, as: code}]
            """;

        // Act
        var (model, diagnostics) = Import(Yaml);

        // Assert: the input and the typed entry, in order, with no problem
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal(["a.md", "docs/x/rules.inc"], model.Parts[0].Sources);
        Assert.Equal(FileKind.Code, model.Parts[0].Entries!["docs/x/rules.inc"].Kind);
    }

    /// <summary>
    ///     Proves the metadata precedence: <c>variables</c>, then <c>metadata</c>, then the metadata of the frame; the lists
    ///     of the metadata files and the resource path put the Pandoc entries first.
    /// </summary>
    [Fact]
    public void PandocFrame_MetadataPrecedence_VariablesMetadataFrame()
    {
        // Arrange
        const string Yaml = """
            input-files: [a.md]
            metadata-files: [m-pandoc.yaml]
            resource-path: [res-pandoc]
            variables: {title: V, one: V, two: V}
            metadata: {one: M, two: M}
            number-sections: true
            x-printmark:
              metadata: {two: F}
              metadata-files: [m-frame.yaml]
              resource-path: [res-frame]
            """;

        // Act
        var (model, diagnostics) = Import(Yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        string Text(string key) => Assert.IsType<MetaScalar>(model.Metadata.TryGet(key, out var value) ? value : null).Text;
        Assert.Equal(("V", "M", "F"), (Text("title"), Text("one"), Text("two")));
        Assert.Equal(["m-pandoc.yaml", "docs/x/m-frame.yaml"], model.MetadataFiles);
        Assert.Equal(["res-pandoc", "docs/x/res-frame"], model.ResourcePath);
        Assert.True(model.NumberHeadings);
    }

    /// <summary>
    ///     Proves that the Pandoc table of contents sets the depth of a table-of-contents part of the frame that has none.
    /// </summary>
    [Fact]
    public void PandocFrame_TocFlagWithFrameTocPart_SetsDepth()
    {
        // Arrange: one part has a depth of its own, the other has none
        const string Yaml = """
            input-files: [a.md]
            table-of-contents: true
            toc-depth: 2
            x-printmark:
              parts:
                - {id: toc-a, kind: toc, depth: 4}
                - {id: toc-b, kind: toc}
                - {id: body, files: ["${input-files}"]}
            """;

        // Act
        var (model, _) = Import(Yaml);

        // Assert: no part is added, and only the part without a depth takes the Pandoc depth
        Assert.NotNull(model);
        Assert.Equal(["toc-a", "toc-b", "body"], model.Parts.Select(p => p.Id));
        Assert.Equal([4, 2], model.Parts.Where(p => p.Kind == PartKind.Toc).Select(p => p.Depth ?? 0));
    }

    /// <summary>
    ///     Proves that the Pandoc table of contents adds a part before the part that receives the input when the frame has none.
    /// </summary>
    [Fact]
    public void PandocFrame_TocFlagWithoutFramePart_AddsBefore()
    {
        // Arrange
        const string Yaml = """
            input-files: [a.md]
            table-of-contents: true
            toc-depth: 3
            x-printmark:
              toc: {title: Contents}
              parts:
                - {id: cover, kind: cover}
                - {id: body, files: ["${input-files}"]}
            """;

        // Act
        var (model, _) = Import(Yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Equal([PartKind.Cover, PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));
        Assert.Equal((3, "Contents"), (model.Parts[1].Depth, model.Parts[1].Title));
    }

    /// <summary>
    ///     Proves that an unknown key in the frame is reported like in a project file, with the hint and the line of the
    ///     defaults file.
    /// </summary>
    [Fact]
    public void PandocFrame_UnknownFrameKey_PM0013()
    {
        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\nx-printmark:\n  themes: [t.yaml]\n");

        // Assert: the usual warning with its hint; the project is still usable
        Assert.NotNull(model);
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, Path, 3), (warning.Severity, warning.Code, warning.Source, warning.Line ?? 0));
        Assert.Contains("Did you mean 'theme'?", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an <c>x-printmark</c> with a <c>base</c> only is not a frame: the import is the plain one.
    /// </summary>
    [Fact]
    public void PandocFrame_BaseOnly_IsNotAFrame()
    {
        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\ntable-of-contents: true\nx-printmark: {base: defaults-file}\n");

        // Assert: a table of contents, then the body, as without any frame
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));
        Assert.Equal(["docs/x/a.md"], model.Parts[1].Sources);
    }

    /// <summary>
    ///     Proves that <c>anchors: first</c> is read from the frame, alone (which is not a frame, so the import stays the plain
    ///     one) and with native keys, with <c>base</c>, and with a <c>project</c> pointer; that <c>report</c> and no key
    ///     leave it off; and that it is not reported as an unknown key.
    /// </summary>
    [Fact]
    public void PandocFrame_AnchorsKey_IsReadAlone_WithNativeKeysAndWithProjectPointer()
    {
        // Act
        var (alone, aloneDiagnostics) = Import("input-files: [a.md]\ntable-of-contents: true\nx-printmark: {anchors: first}\n");
        var (withKeys, keysDiagnostics) = Import("input-files: [a.md]\nx-printmark:\n  anchors: first\n  base: defaults-file\n  theme: [t.yaml]\n");
        var (report, reportDiagnostics) = Import("input-files: [a.md]\nx-printmark: {anchors: report}\n");
        var (none, noneDiagnostics) = Import("input-files: [a.md]\nx-printmark: {base: defaults-file}\n");
        var (pointer, pointerDiagnostics) = Import(
            "input-files: [a.md]\nx-printmark:\n  anchors: first\n  project: p.yaml\n",
            loadProject: _ => new ProjectFile("p.yaml", string.Empty, null, null, [], MetaMap.Empty, [], null, [], false,
                new Dictionary<string, RunSpec> { [ProjectFile.DefaultRun] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count) }, null, false,
                [new PartSpec("body", PartKind.Content, null, null, PartStart.Any, ProjectFile.DefaultRun, false, [ProjectFile.InputFilesToken])]));

        // Assert
        Assert.True(alone!.AnchorsFirst);
        Assert.Equal([PartKind.Toc, PartKind.Content], alone.Parts.Select(p => p.Kind));
        Assert.True(withKeys!.AnchorsFirst);
        Assert.Equal(["docs/x/t.yaml"], withKeys.ThemeFiles);
        Assert.False(report!.AnchorsFirst);
        Assert.False(none!.AnchorsFirst);
        Assert.True(pointer!.AnchorsFirst);
        Assert.Equal(["a.md"], Assert.Single(pointer.Parts).Sources);
        Assert.Empty(aloneDiagnostics);
        Assert.Empty(keysDiagnostics);
        Assert.Empty(reportDiagnostics);
        Assert.Empty(noneDiagnostics);
        Assert.Empty(pointerDiagnostics);
    }

    /// <summary>
    ///     Proves that a value of <c>anchors</c> other than <c>first</c> and <c>report</c> is a PM0012 error at the value,
    ///     like a bad <c>base</c>, and that a native project file does not have the key (an unknown key, PM0013).
    /// </summary>
    [Fact]
    public void PandocFrame_AnchorsKey_BadValueIsPM0012_AndNativeProjectsHaveNoSuchKey()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "native.yaml", "printmark: 1\nanchors: first\nfiles: [a.md]\n");
        Write(scratch, "a.md", "A\n");

        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\nx-printmark:\n  anchors: always\n");
        var native = Load(scratch, "native.yaml");

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Path, 3), (error.Severity, error.Code, error.Source, error.Line ?? 0));
        Assert.Contains("'x-printmark.anchors' must be first or report, not 'always'.", error.Message, StringComparison.Ordinal);
        Assert.Contains(native.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("anchors", StringComparison.Ordinal));
        Assert.False(native.Model!.AnchorsFirst);
    }
}
