using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the ProjectFile unit: the native project schema, the parts, path resolution, and the diagnostics.
/// </summary>
public class ProjectFileTests
{
    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Parse(string yaml, string path = "proj/printmark.yaml")
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, path, diagnostics));
        Assert.Empty(diagnostics);
        return (ProjectFile.Parse(root, path, diagnostics), diagnostics);
    }

    /// <summary>
    ///     Proves that <c>link-base-url</c> is read for links to files outside the document and must be an absolute web
    ///     address.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_LinkBaseUrl_IsReadAndValidated()
    {
        // Act
        var (good, goodDiagnostics) = Parse("printmark: 1\nlink-base-url: https://example.com/repo/blob/main/\nfiles: [a.md]\n");
        var (bad, badDiagnostics) = Parse("printmark: 1\nlink-base-url: relative/path\nfiles: [a.md]\n");

        // Assert
        Assert.NotNull(good);
        Assert.Empty(goodDiagnostics);
        Assert.Equal("https://example.com/repo/blob/main/", good.LinkBaseUrl);
        Assert.Equal("proj", good.LinkRootFolder);
        Assert.Null(bad);
        Assert.Contains(badDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("link-base-url", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a complete project file is bound with paths resolved against the project folder.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_CompleteFile_BindsAllKeysAndResolvesPaths()
    {
        // Arrange: a project that uses most keys
        const string yaml = """
            printmark: 1
            output: "out/{title}.pdf"
            language: de-DE
            metadata-files: [meta/title.txt, "${.}/more.yaml"]
            metadata: {title: T, version: "1.0"}
            theme: [themes/a.yaml]
            overrides: {typography: {justify: true}}
            resource-path: [., ../images]
            heading-numbers: {enabled: true}
            strict: true
            parts:
              - {id: one, files: [a.md, "ch/*.md"]}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal("proj", model.Folder);
        Assert.Equal("out/{title}.pdf", model.Output);
        Assert.Equal("de-DE", model.Language);
        Assert.Equal(["proj/meta/title.txt", "proj/more.yaml"], model.MetadataFiles);
        Assert.Equal(["proj/themes/a.yaml"], model.ThemeFiles);
        Assert.Equal(["proj", "images"], model.ResourcePath);
        Assert.True(model.NumberHeadings);
        Assert.True(model.Strict);
        Assert.IsType<YamlMap>(model.Overrides);
        Assert.Equal("1.0", model.Metadata.Flatten()["version"]);
        var part = Assert.Single(model.Parts);
        Assert.Equal(["proj/a.md", "proj/ch/*.md"], part.Sources);
        Assert.Equal(("one", PartKind.Content), (part.Id, part.Kind));
    }

    /// <summary>
    ///     Proves that the top-level files shorthand makes one content part named body.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_FilesShorthand_MakesOneBodyPart()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [a.md, b.md]\n", "printmark.yaml");

        // Assert: folder is empty, runs hold the implicit main run
        Assert.Empty(diagnostics);
        var part = Assert.Single(model!.Parts);
        Assert.Equal("body", part.Id);
        Assert.Equal(["a.md", "b.md"], part.Sources);
        Assert.Equal(string.Empty, model.Folder);
        Assert.Equal(PageNumberStyle.Arabic, model.Runs["main"].Style);
    }

    /// <summary>
    ///     Proves that cover and toc parts are kept without any diagnostic, and the toc keys (title, depth) are read.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_CoverAndTocParts_AreKeptWithoutDiagnostics()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            page-runs:
              front: {style: lower-roman, start: 3, blanks: skip}
            layout: {first-page-side: verso}
            parts:
              - {id: cover, kind: cover, template: splash}
              - {id: toc, kind: toc, run: front, title: Chapters, depth: 2}
              - {id: ch, files: [a.md], each-file: true, start: recto, first-template: opener}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert: parsed and stored, nothing reported (the table of contents is built now)
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Cover, PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));
        Assert.Equal("Chapters", model.Parts[1].Title);
        Assert.Equal(2, model.Parts[1].Depth);
        Assert.Equal("front", model.Parts[1].Run);
        Assert.Equal(new RunSpec(PageNumberStyle.LowerRoman, 3, BlankPolicy.Skip), model.Runs["front"]);
        Assert.True(model.HasPageRuns);
        Assert.Equal("verso", model.FirstPageSide);
        Assert.Equal(PartStart.Recto, model.Parts[2].Start);
        Assert.Equal("opener", model.Parts[2].FirstTemplate);
        Assert.True(model.Parts[2].EachFile);
    }

    /// <summary>
    ///     Proves that a key that is not valid for the kind of a part is an error that names the kind.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_KeyInvalidForKind_IsErrorNamingKind()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nparts:\n  - {id: c, kind: cover, files: [a.md]}\n  - {files: [b.md]}\n");

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("'files'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'cover'", error.Message, StringComparison.Ordinal);
        Assert.Equal(("proj/printmark.yaml", 3), (error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that unknown keys warn with a suggestion and free-form keys do not.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_UnknownKey_WarnsWithSuggestion()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [a.md]\noutputs: x.pdf\nx-team: ok\n");

        // Assert
        Assert.NotNull(model);
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.UnknownKey, 3), (warning.Code, warning.Line ?? 0));
        Assert.Contains("Did you mean 'output'?", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the structural errors: wrong version, no content, both files and parts, duplicate ids, a bad value.
    /// </summary>
    [Theory]
    [InlineData("printmark: 2\nfiles: [a.md]\n", "printmark: 1")]
    [InlineData("printmark: 1\n", "no content")]
    [InlineData("printmark: 1\nfiles: [a.md]\nparts: [{files: [b.md]}]\n", "not both")]
    [InlineData("printmark: 1\nparts:\n  - {id: a, files: [a.md]}\n  - {id: a, files: [b.md]}\n", "more than once")]
    [InlineData("printmark: 1\nfiles: [a.md]\nstrict: maybe\n", "true or false")]
    [InlineData("printmark: 1\nparts:\n  - {id: a}\n", "needs 'files'")]
    [InlineData("printmark: 1\nparts:\n  - {id: a, kind: weird, files: [a.md]}\n", "content, cover, back-cover, toc, list-of-figures, list-of-tables, signatories, or revisions")]
    [InlineData("printmark: 1\nfiles: [a.md]\npage-runs: {m: {style: roman}}\n", "lower-roman")]
    public void ProjectFile_Parse_Mistakes_AreErrors(string yaml, string expected)
    {
        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.Null(model);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a part that joins a page run which the project does not define is an error that lists the runs.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_UndefinedRun_IsError()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\npage-runs: {front: {style: lower-roman}}\nparts:\n  - {id: a, files: [a.md], run: nowhere}\n");

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("page run 'nowhere'", error.Message, StringComparison.Ordinal);
        Assert.Contains("front, main", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves how path texts are resolved: relative to the folder given, with the file folder token, normalized with
    ///     forward slashes, and an empty text refused.
    /// </summary>
    [Fact]
    public void ProjectFile_Paths_Resolve_RelativeTokenAndEmpty()
    {
        // Act
        var relative = ProjectPaths.TryResolve("a/../b.md", "proj", "proj/sub", out var relativePath, out _);
        var token = ProjectPaths.TryResolve("${.}/x.md", "proj", "proj/sub", out var tokenPath, out _);
        var rootFolder = ProjectPaths.TryResolve("${.}/x.md", string.Empty, string.Empty, out var rootPath, out _);
        var empty = ProjectPaths.TryResolve(" ", "proj", "proj", out _, out var problem);

        // Assert
        Assert.True(relative);
        Assert.Equal("proj/b.md", relativePath);
        Assert.True(token);
        Assert.Equal("proj/sub/x.md", tokenPath);
        Assert.True(rootFolder);
        Assert.Equal("x.md", rootPath);
        Assert.False(empty);
        Assert.Contains("empty", problem, StringComparison.Ordinal);
        Assert.Equal("proj/sub", ProjectPaths.FolderOf("proj/sub/printmark.yaml"));
        Assert.Equal(string.Empty, ProjectPaths.FolderOf("printmark.yaml"));
        Assert.True(ProjectPaths.IsPattern("ch/*.md"));
        Assert.False(ProjectPaths.IsPattern("ch/one.md"));
    }

    /// <summary>
    ///     Proves that <c>pdfa</c> reads the four levels and rejects any other value, and that a project without it has no
    ///     level.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_PdfALevel_ReadsLevelsAndRejectsOthers()
    {
        // Act
        var levels = new[] { "none", "a3a", "a3b", "a3u" }.Select(level => Parse($"printmark: 1\nfiles: [a.md]\n" + $"pdfa: {level}\n").Model!.PdfA).ToList();
        var (absent, _) = Parse("printmark: 1\nfiles: [a.md]\n");
        var (bad, badDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\n" + "pdfa: a4\n");

        // Assert
        Assert.Equal([PdfALevel.None, PdfALevel.A3a, PdfALevel.A3b, PdfALevel.A3u], levels);
        Assert.Null(absent!.PdfA);
        Assert.Null(bad);
        Assert.Contains(badDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("none, a3a, a3b, or a3u", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that <c>attachments</c> reads the switches, the relationship, and the extra files (a path, or a map with
    ///     a name, description, media type, and relationship), and reports a missing path, a bad relationship, and an
    ///     unknown key.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_Attachments_ReadSwitchesRelationshipAndFiles()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            files: [a.md]
            attachments:
              sources: true
              project-files: true
              relationship: data
              files:
                - data/results.csv
                - {path: notes.txt, name: extra/notes.txt, description: Notes, media-type: text/plain, relationship: supplement}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);
        var (missing, missingDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\nattachments: {files: [{name: x}], relationship: owner, bogus: 1}\n");

        // Assert
        Assert.Empty(diagnostics);
        var spec = model!.Attachments!;
        Assert.True(spec.Sources);
        Assert.True(spec.ProjectFiles);
        Assert.Equal(DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Data, spec.Relationship);
        Assert.Equal(["proj/data/results.csv", "proj/notes.txt"], spec.Files.Select(file => file.Path));
        Assert.Null(spec.Files[0].Name);
        Assert.Equal(("extra/notes.txt", "Notes", "text/plain", DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Supplement), (spec.Files[1].Name, spec.Files[1].Description, spec.Files[1].MediaType, spec.Files[1].Relationship!.Value));
        Assert.Null(missing);
        Assert.Contains(missingDiagnostics, d => d.Message.Contains("needs a 'path'", StringComparison.Ordinal));
        Assert.Contains(missingDiagnostics, d => d.Message.Contains("'relationship' must be", StringComparison.Ordinal));
        Assert.Contains(missingDiagnostics, d => d is { Code: DiagnosticCodes.UnknownKey });
    }
}
