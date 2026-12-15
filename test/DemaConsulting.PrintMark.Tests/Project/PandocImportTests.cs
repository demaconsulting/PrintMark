using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the PandocImport unit, including golden tests over frozen copies of the nine <c>definition.yaml</c>
///     files that the documentation of this repository used before PrintMark built it (kept under
///     <c>Fixtures/PandocDocs</c>), and the real <c>title.txt</c> documentation sets.
/// </summary>
public class PandocImportTests
{
    private static readonly string FixtureRoot = Path.Join(AppContext.BaseDirectory, "Fixtures");

    /// <summary>
    ///     The nine documentation sets and the Pandoc keys of their definition that PrintMark reports besides the common ones.
    /// </summary>
    public static TheoryData<string, int> DocumentationSets => new()
    {
        { "build_notes", 1 },
        { "code_quality", 1 },
        { "code_review_plan", 1 },
        { "code_review_report", 1 },
        { "design", 2 },
        { "requirements_doc", 1 },
        { "requirements_report", 1 },
        { "user_guide", 2 },
        { "verification", 1 }
    };

    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Import(string yaml, string path = "defaults.yaml")
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, path, diagnostics));
        return (PandocImport.Parse(root, path, diagnostics), diagnostics);
    }

    /// <summary>
    ///     Golden test: every documentation definition imports without error, with the expected diagnostics.
    /// </summary>
    /// <param name="set">The name of the documentation set.</param>
    /// <param name="infoCount">The number of Info diagnostics expected (filters, and embed-resources where written).</param>
    [Theory]
    [MemberData(nameof(DocumentationSets))]
    public void PandocImport_Parse_DocumentationDefinition_ImportsWithExpectedDiagnostics(string set, int infoCount)
    {
        // Arrange: the real definition file, read through a scope whose base folder is the fixture root
        using var scope = Scope.Trusted(FixtureRoot);
        var path = $"docs/{set}/definition.yaml";
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(scope.ReadAllText(path), path, diagnostics));

        // Act
        var model = PandocImport.Parse(root, path, diagnostics);

        // Assert: imported; one template warning, the rest Info; nothing else (the table of contents is supported now)
        Assert.NotNull(model);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(1, diagnostics.Count(d => d is { Severity: DiagnosticSeverity.Warning, Code: DiagnosticCodes.PandocKeyIgnored }));
        Assert.Equal(0, diagnostics.Count(d => d.Code == DiagnosticCodes.LaterFeature));
        Assert.Equal(infoCount, diagnostics.Count(d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.PandocKeyIgnored }));
        Assert.Equal(1 + infoCount, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal(path, d.Source));

        // Assert: numbering, the toc part in front of the body, and the inputs relative to the working folder (the repository root)
        Assert.True(model.NumberHeadings);
        Assert.Equal([PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));
        var inputs = model.Parts[1].Sources;
        Assert.Equal($"docs/{set}/title.txt", inputs[0]);
        Assert.Equal($"docs/{set}/introduction.md", inputs[1]);
        Assert.Contains($"docs/{set}", model.ResourcePath);
        Assert.Contains("docs/template", model.ResourcePath);
    }

    /// <summary>
    ///     Golden test: the metadata of each title.txt reads through the metadata layer with the expected keys.
    /// </summary>
    /// <param name="set">The name of the documentation set.</param>
    /// <param name="infoCount">Unused; the data source is shared with the definition test.</param>
    [Theory]
    [MemberData(nameof(DocumentationSets))]
    public void PandocImport_TitleText_DocumentationSet_ProvidesFrontMatterMetadata(string set, int infoCount)
    {
        // Arrange: the title.txt of the set as an input file, as the definition lists it first
        _ = infoCount;
        using var scope = Scope.Trusted(FixtureRoot);
        var source = MarkdownSource.FromFile(scope, $"docs/{set}/title.txt");

        // Act: parse it and read its front matter like the loader does
        var parsed = MarkdownParser.Parse([source]);
        var front = Assert.Single(parsed.FrontMatter);
        var diagnostics = new List<Diagnostic>();
        var meta = DocumentMetadata.FromRoot(
            YamlReader.Read(front.Text, front.Source, diagnostics, front.LineOffset, DiagnosticSeverity.Warning),
            diagnostics,
            DiagnosticSeverity.Warning);

        // Assert: no problem; the standard keys are present, with the keyword list as a list
        Assert.Empty(diagnostics);
        Assert.Empty(parsed.Document.Blocks);
        Assert.Equal("DEMA Consulting", meta.Flatten()["author"]);
        Assert.Equal("en-US", meta.Flatten()["lang"]);
        Assert.Contains(meta.Flatten().Keys, key => key.StartsWith("keywords.", StringComparison.Ordinal));
        Assert.False(string.IsNullOrWhiteSpace(meta.Flatten()["title"]));
        Assert.Equal("PrintMark", meta.Flatten()["keywords.0"]);
    }

    /// <summary>
    ///     Proves that relative paths stay relative to the working folder and that the file folder token is the
    ///     folder of the defaults file.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_Paths_AreWorkingFolderRelativeWithFileFolderToken()
    {
        // Act
        var (model, diagnostics) = Import(
            "input-files: [a.md, \"${.}/b.md\"]\nmetadata-files: [m.yaml]\nresource-path: [., \"${.}/img\"]\n", "cfg/defaults.yaml");

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal(["a.md", "cfg/b.md"], model.Parts[0].Sources);
        Assert.Equal(["m.yaml"], model.MetadataFiles);
        Assert.Equal([".", "cfg/img"], model.ResourcePath);
        Assert.Equal("cfg", model.Folder);
    }

    /// <summary>
    ///     Proves that variables sit below metadata, and that a metadata value wins.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_VariablesAndMetadata_MetadataWins()
    {
        // Act
        var (model, _) = Import("input-files: [a.md]\nvariables: {title: V, lang: de}\nmetadata: {title: M}\n");

        // Assert
        Assert.Equal("M", model!.Metadata.Flatten()["title"]);
        Assert.Equal("de", model.Metadata.Flatten()["lang"]);
    }

    /// <summary>
    ///     Proves the reporting of ignored, unknown, and missing keys.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_IgnoredUnknownAndMissingKeys_AreReported()
    {
        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\nfrom: markdown\ntemplates: x\ntoc: false\n");

        // Assert: Info for from, a did-you-mean warning for the typo, no toc part for false
        Assert.NotNull(model);
        Assert.Contains(diagnostics, d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.PandocKeyIgnored });
        Assert.Contains(diagnostics, d => d is { Code: DiagnosticCodes.UnknownKey } && d.Message.Contains("'template'", StringComparison.Ordinal));
        Assert.Single(model.Parts);

        // Act / Assert: no input files is an error
        var (empty, emptyDiagnostics) = Import("from: markdown\n");
        Assert.Null(empty);
        Assert.Contains(emptyDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("input-files", StringComparison.Ordinal));
    }
}
