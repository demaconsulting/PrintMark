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
    ///     The nine documentation sets and the number of Pandoc keys of their definition that PrintMark reports as ignored (the
    ///     template, the filters, and embed-resources where written); all are information.
    /// </summary>
    public static TheoryData<string, int> DocumentationSets => new()
    {
        { "build_notes", 2 },
        { "code_quality", 2 },
        { "code_review_plan", 2 },
        { "code_review_report", 2 },
        { "design", 3 },
        { "requirements_doc", 2 },
        { "requirements_report", 2 },
        { "user_guide", 3 },
        { "verification", 2 }
    };

    /// <summary>
    ///     The keys of the defaults files that Pandoc documents (the section on defaults files of the Pandoc user's guide),
    ///     less the keys that PrintMark maps, as a source for the tests of the ignored keys.
    /// </summary>
    public static TheoryData<string> PandocOnlyKeys => new()
    {
        "abbreviations", "ascii", "bibliography", "chunk-template", "citation-abbreviations", "cite-method", "citeproc",
        "columns", "csl", "css", "data-dir", "default-image-extension", "defaults", "dpi", "dump-args",
        "email-obfuscation", "eol", "epub-cover-image", "epub-fonts", "epub-metadata", "epub-subdirectory",
        "epub-title-page", "extract-media", "fail-if-warnings", "figure-caption-position", "file-scope", "filters",
        "from", "html-q-tags", "identifier-prefix", "ignore-args", "include-after-body", "include-before-body",
        "include-in-header", "incremental", "indented-code-classes", "ipynb-output", "link-images", "list-of-figures",
        "list-of-tables", "list-tables", "listings", "lof", "log-file", "lot", "markdown-headings", "math-method",
        "no-check-certificate", "number-offset", "output-file", "pdf-engine", "pdf-engine-opt", "pdf-engine-opts",
        "preserve-tabs", "reader", "reference-doc", "reference-links", "reference-location", "request-headers",
        "sandbox", "section-divs", "self-contained", "shift-heading-level-by", "slide-level", "split-level",
        "standalone", "strip-comments", "syntax-definition", "syntax-definitions", "syntax-highlighting", "tab-stop",
        "table-caption-position", "template", "title-prefix", "to", "top-level-division", "trace", "track-changes",
        "typst-inputs", "verbosity", "wrap", "writer"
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
    /// <param name="infoCount">The number of Info diagnostics expected (the template, the filters, and embed-resources where written).</param>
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

        // Assert: imported; every ignored key (the template included) is Info, nothing else (the table of contents is supported now)
        Assert.NotNull(model);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(0, diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.Equal(0, diagnostics.Count(d => d.Code == DiagnosticCodes.LaterFeature));
        Assert.Equal(infoCount, diagnostics.Count(d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.PandocKeyIgnored }));
        Assert.Equal(infoCount, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal(path, d.Source));

        // Assert: numbering, the toc part in front of the body, and the inputs relative to the working folder (the repository root)
        Assert.True(model.NumberHeadings);
        Assert.Equal([PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));

        // Assert: every mapped path is imported, in the order written (read back from the definition itself)
        Assert.Equal(Texts(root, "input-files"), model.Parts[1].Sources);
        Assert.Equal(Texts(root, "resource-path"), model.ResourcePath);
        Assert.Empty(model.MetadataFiles);
        Assert.Equal($"docs/{set}/title.txt", model.Parts[1].Sources[0]);
        Assert.Equal($"docs/{set}/introduction.md", model.Parts[1].Sources[1]);
        Assert.Contains($"docs/{set}", model.ResourcePath);
        Assert.Contains("docs/template", model.ResourcePath);
    }

    /// <summary>
    ///     Reads the texts of a list key of a defaults file, in order.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="key">The key of a list of text.</param>
    /// <returns>The texts as written.</returns>
    private static List<string> Texts(YamlMap root, string key) =>
        [.. Assert.IsType<YamlSequence>(root.Find(key)!.Value).Items.Select(item => Assert.IsType<YamlScalar>(item).Value)];

    /// <summary>
    ///     Proves the complete mapping of a defaults file in one place: every input, metadata file, and resource path in
    ///     order, the metadata (variables below metadata), heading numbers, and the table of contents with its depth.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_AllMappedKeys_ProduceTheCompleteModel()
    {
        // Arrange: a defaults file that uses every mapped key, with more entries than any assertion could sample
        const string Yaml = """
            input-files: [a.md, b.md, "${.}/c.md", d.md]
            metadata-files: [m1.yaml, m2.yaml, "${.}/m3.yaml"]
            resource-path: [., res/one, res/two, "${.}/three"]
            variables: {title: V, lang: de}
            metadata: {title: M, author: Me}
            table-of-contents: true
            toc-depth: 3
            number-sections: true
            """;

        // Act
        var (model, diagnostics) = Import(Yaml, "cfg/defaults.yaml");

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Toc, PartKind.Content], model.Parts.Select(part => part.Kind));
        Assert.Equal(3, model.Parts[0].Depth);
        Assert.Equal(["a.md", "b.md", "cfg/c.md", "d.md"], model.Parts[1].Sources);
        Assert.Equal(["m1.yaml", "m2.yaml", "cfg/m3.yaml"], model.MetadataFiles);
        Assert.Equal([".", "res/one", "res/two", "cfg/three"], model.ResourcePath);
        Assert.Equal(("M", "de", "Me"), (model.Metadata.Flatten()["title"], model.Metadata.Flatten()["lang"], model.Metadata.Flatten()["author"]));
        Assert.True(model.NumberHeadings);
        Assert.Equal(("cfg/defaults.yaml", "cfg"), (model.Path, model.Folder));
    }

    /// <summary>
    ///     Proves that both spellings of the table of contents are validated whichever order they are written in and that
    ///     one table of contents part results when either is true (finding PandocImport#3).
    /// </summary>
    [Theory]
    [InlineData("table-of-contents: true\ntoc: maybe\n", 1, 2)]
    [InlineData("toc: maybe\ntable-of-contents: true\n", 1, 1)]
    [InlineData("toc: true\ntable-of-contents: false\n", 0, 2)]
    [InlineData("toc: true\ntable-of-contents: true\n", 0, 2)]
    [InlineData("toc: false\ntable-of-contents: false\n", 0, 1)]
    public void PandocImport_Parse_TocAliases_AreEachValidatedAndOnePartResults(string keys, int errors, int partCount)
    {
        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\n" + keys);

        // Assert: a malformed alias is an error on its own line, even when the other alias is true
        Assert.Equal(errors, diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        if (errors == 0)
        {
            Assert.NotNull(model);
            Assert.Equal(partCount, model.Parts.Count);
            Assert.Single(model.Parts, part => part.Kind == PartKind.Content);
            Assert.True(model.Parts.Count(part => part.Kind == PartKind.Toc) <= 1);
        }
        else
        {
            Assert.Null(model);
        }
    }

    /// <summary>
    ///     Proves that the Pandoc keys that only steer Pandoc (citations, includes, the PDF engine and its options) are
    ///     reported as ignored keys (PM0014) and never as unknown keys (PM0013), and that a key that is neither mapped nor on
    ///     the list is still an unknown key (finding PandocImport#4).
    /// </summary>
    [Fact]
    public void PandocImport_Parse_PandocOnlyKeys_AreIgnoredNotUnknown()
    {
        // Act
        var (model, diagnostics) = Import(
            string.Join('\n', "input-files: [a.md]", "citeproc: true", "bibliography: refs.bib", "csl: style.csl", "include-in-header: h.html", "include-before-body: b.html", "include-after-body: a.html", "pdf-engine: xelatex", "pdf-engine-opt: -x", "from: markdown", "mystery-key: 1", string.Empty));

        // Assert: nine ignored keys give nine Info diagnostics and the one real unknown key gives one warning
        Assert.NotNull(model);
        Assert.Equal(9, diagnostics.Count(d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.PandocKeyIgnored }));
        var unknown = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Contains("mystery-key", unknown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every key of the Pandoc defaults schema that only steers Pandoc or its templates (the whole documented
    ///     list, the current spellings and the older ones, <c>pdf-engine-opts</c> and <c>syntax-highlighting</c> included)
    ///     is exactly one Info <c>PM0014</c> and never an unknown key, an error, or a warning, so that the definition builds
    ///     with strict mode.
    /// </summary>
    /// <param name="key">A key that only steers Pandoc.</param>
    [Theory]
    [MemberData(nameof(PandocOnlyKeys))]
    public void PandocImport_Parse_EveryPandocOnlyKey_IsOneInfoAndNeverUnknown(string key)
    {
        // Act
        var (model, diagnostics) = Import($"input-files: [a.md]\n{key}: value\n");

        // Assert
        Assert.NotNull(model);
        var note = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.PandocKeyIgnored), (note.Severity, note.Code));
        Assert.Contains($"'{key}'", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the singular spellings of the Pandoc defaults, <c>input-file</c> and <c>metadata-file</c>, are read like
    ///     the plural ones (one entry of the same list) and are not reported.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_SingularInputAndMetadataFile_AreMapped()
    {
        // Act
        var (model, diagnostics) = Import("input-file: a.md\nmetadata-file: m.yaml\n");
        var (both, bothDiagnostics) = Import("input-files: [a.md]\ninput-file: b.md\n");

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal(["a.md"], model.Parts.Single(part => part.Kind == PartKind.Content).Sources);
        Assert.Equal(["m.yaml"], model.MetadataFiles);
        Assert.NotNull(both);
        Assert.Empty(bothDiagnostics);
        Assert.Equal(["a.md", "b.md"], both.Parts.Single(part => part.Kind == PartKind.Content).Sources);
    }

    /// <summary>
    ///     Proves that the definition of the issue (a HiArc template, a filter, a contents page, and numbered sections) imports
    ///     with Info diagnostics only, so that a strict build does not fail, and that every Pandoc-only key of the documented
    ///     defaults schema (template, filters, css, the PDF engine, the includes, and the like) is Info as well.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_TemplateFiltersAndOtherPandocOnlyKeys_AreInfoOnly()
    {
        // Act
        var (issue, issueDiagnostics) = Import(
            "input-files: [title.txt, intro.md]\ntemplate: standard_doc_template.html\ntable-of-contents: true\ntoc-depth: 3\nnumber-sections: true\nfilters:\n  - canvasnet.lua\n");
        var (others, otherDiagnostics) = Import(
            string.Join('\n', "input-files: [a.md]", "template: t.html", "filters: [f.lua]", "lua-filter: g.lua", "css: s.css", "pdf-engine: weasyprint", "pdf-engine-opt: --x", "include-in-header: h.html", "include-before-body: b.html", "include-after-body: a.html", "standalone: true", "embed-resources: true", "variables: {lang: de}", string.Empty));

        // Assert: imported, the template and the filters are notes on their own lines, nothing is a warning or an error
        Assert.NotNull(issue);
        Assert.Equal(["template", "filters"], issueDiagnostics.Select(d => d.Message.Split('\'')[1]));
        Assert.All(issueDiagnostics, d => Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.PandocKeyIgnored), (d.Severity, d.Code)));
        Assert.Equal([PartKind.Toc, PartKind.Content], issue.Parts.Select(part => part.Kind));
        Assert.Equal(3, issue.Parts[0].Depth);
        Assert.True(issue.NumberHeadings);
        Assert.NotNull(others);
        Assert.Equal(11, otherDiagnostics.Count);
        Assert.All(otherDiagnostics, d => Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.PandocKeyIgnored), (d.Severity, d.Code)));
    }

    /// <summary>
    ///     Proves that the keys that PrintMark does not know and that are not Pandoc keys keep their severity: a warning, with a
    ///     suggestion when a known key is close.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_UnknownNonPandocKey_StaysAWarning()
    {
        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\ntemplate: t.html\nmystery-key: 1\n");

        // Assert
        Assert.NotNull(model);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.PandocKeyIgnored).Severity);
    }

    /// <summary>
    ///     Proves that every diagnostic of an import names the source line of its key: the ignored and unknown keys, the
    ///     template note, and the missing input files (finding PandocImport#8).
    /// </summary>
    [Fact]
    public void PandocImport_Parse_Diagnostics_NameTheLineOfTheirKey()
    {
        // Act
        var (_, diagnostics) = Import("input-files: [a.md]\nfrom: markdown\n\ntemplate: t.html\nmystery: 1\n");
        var (missing, missingDiagnostics) = Import("# comment\n\nfrom: markdown\n");

        // Assert: from is on line 2, the template on line 4, the unknown key on line 5; both ignored keys are Info
        var ignored = diagnostics.Where(d => d.Code == DiagnosticCodes.PandocKeyIgnored).ToList();
        Assert.All(ignored, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.Equal([2, 4], ignored.Select(d => d.Line).Order());
        Assert.Equal(5, Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Line);
        Assert.Null(missing);
        Assert.Equal(3, Assert.Single(missingDiagnostics, d => d.Severity == DiagnosticSeverity.Error).Line);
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

    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) ImportWithBase(string yaml, bool? defaultsFileBase)
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, "docs/x/definition.yaml", diagnostics));
        return (PandocImport.Parse(root, "docs/x/definition.yaml", diagnostics, defaultsFileBase), diagnostics);
    }

    private const string BaseYaml = "input-files: [a.md, \"${.}/b.md\"]\nmetadata-files: [m.yaml]\nresource-path: [res, \"${.}/own\"]\nx-printmark: {base: BASE}\n";

    /// <summary>
    ///     Proves that the base <c>defaults-file</c> resolves the input files, the metadata files, and the resource path
    ///     against the folder of the defaults file.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_BaseDefaultsFile_ResolvesInputsMetadataFilesAndResourcePath()
    {
        // Act
        var (model, diagnostics) = ImportWithBase(BaseYaml.Replace("BASE", "defaults-file", StringComparison.Ordinal), null);

        // Assert: also the folder that links are made relative to
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal(["docs/x/a.md", "docs/x/b.md"], model.Parts[0].Sources);
        Assert.Equal(["docs/x/m.yaml"], model.MetadataFiles);
        Assert.Equal(["docs/x/res", "docs/x/own"], model.ResourcePath);
        Assert.Equal("docs/x", model.LinkRootFolder);
    }

    /// <summary>
    ///     Proves that the working folder is the base without the key, and with the key <c>working</c>.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_BaseWorking_IsTheDefault()
    {
        // Act
        var (none, _) = ImportWithBase(BaseYaml.Replace("x-printmark: {base: BASE}\n", string.Empty, StringComparison.Ordinal), null);
        var (working, _) = ImportWithBase(BaseYaml.Replace("BASE", "working", StringComparison.Ordinal), null);

        // Assert: the same model; Pandoc semantics keep the folder out of the paths
        Assert.NotNull(none);
        Assert.NotNull(working);
        Assert.Equal(["a.md", "docs/x/b.md"], none.Parts[0].Sources);
        Assert.Equal(none.Parts[0].Sources, working.Parts[0].Sources);
        Assert.Equal(none.ResourcePath, working.ResourcePath);
        Assert.Equal(string.Empty, working.LinkRootFolder);
        Assert.Equal("docs/x", working.PandocHintFolder);
    }

    /// <summary>
    ///     Proves that a value other than <c>working</c> and <c>defaults-file</c> is an error.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_BaseInvalidValue_Error()
    {
        // Act
        var (model, diagnostics) = ImportWithBase(BaseYaml.Replace("BASE", "project", StringComparison.Ordinal), null);

        // Assert
        Assert.Null(model);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("working or defaults-file", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the choice of the host beats the key of the file, in both directions.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_HostOverrideBeatsTheKey()
    {
        // Act
        var (forced, _) = ImportWithBase(BaseYaml.Replace("BASE", "working", StringComparison.Ordinal), true);
        var (relaxed, _) = ImportWithBase(BaseYaml.Replace("BASE", "defaults-file", StringComparison.Ordinal), false);

        // Assert
        Assert.Equal("docs/x/a.md", forced!.Parts[0].Sources[0]);
        Assert.Equal("a.md", relaxed!.Parts[0].Sources[0]);
    }

    /// <summary>
    ///     Proves that <c>${.}</c> names the folder of the defaults file whatever the base is.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_DollarDot_StillWorksWithEitherBase()
    {
        // Act
        var (working, _) = ImportWithBase(BaseYaml, false);
        var (defaults, _) = ImportWithBase(BaseYaml, true);

        // Assert
        Assert.Equal("docs/x/b.md", working!.Parts[0].Sources[1]);
        Assert.Equal("docs/x/b.md", defaults!.Parts[0].Sources[1]);
        Assert.Equal("docs/x/own", working.ResourcePath[1]);
        Assert.Equal("docs/x/own", defaults.ResourcePath[1]);
    }
}
