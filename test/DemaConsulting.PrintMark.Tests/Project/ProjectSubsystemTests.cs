using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Subsystem tests for the Project subsystem: the units that read YAML, bind the native project file or the Pandoc
///     defaults, layer the metadata, and load everything through a file scope, exercised together through the public
///     <see cref="PrintMarkProject"/> API with real files in a scratch folder.
/// </summary>
public class ProjectSubsystemTests
{
    /// <summary>
    ///     Writes a text file below a scratch folder.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path relative to the folder.</param>
    /// <param name="text">The content.</param>
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Loads a project below a scratch folder through a trusted scope.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="path">The path of the project file.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/>.</param>
    /// <returns>The project.</returns>
    private static PrintMarkProject Load(ScratchDirectory scratch, string path, ProjectOverrides? overrides = null)
    {
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, path, overrides);
    }

    /// <summary>
    ///     Tells whether a diagnostic reports one of the limits of the YAML reader: the size of the text, the number of
    ///     nodes, or the nesting depth.
    /// </summary>
    private static bool IsLimitProblem(Diagnostic diagnostic) =>
        diagnostic.Message.Contains("limit of", StringComparison.Ordinal) ||
        diagnostic.Message.Contains("nesting depth", StringComparison.Ordinal);

    /// <summary>
    ///     Reads a scalar of the metadata of a project.
    /// </summary>
    private static string Scalar(PrintMarkProject project, string path) =>
        Assert.IsType<MetaScalar>(project.Metadata.TryGet(path, out var value) ? value : null).Text;

    /// <summary>
    ///     Proves that a native project file is read into a project with its input files in order, its parts and page runs,
    ///     its metadata, its theme files applied to the theme, and its output path.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_NativeProject_ReadsFilesPartsMetadataThemeAndOutput()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", """
            printmark: 1
            output: "out/{title}.pdf"
            language: en-GB
            metadata: {title: Handbook, version: "2"}
            theme: [t.yaml]
            heading-numbers: {enabled: true}
            page-runs: {front: {style: lower-roman}}
            parts:
              - {id: contents, kind: toc, run: front}
              - {id: body, files: [a.md]}
            """);
        Write(scratch, "p/a.md", "# Intro\n\nText\n");
        Write(scratch, "p/t.yaml", "printmark-theme: 1\ntypography: {widows: 3}\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["p/a.md"], project.InputFiles);
        Assert.Equal(["contents", "body"], project.Spec.Parts.Select(part => part.Id));
        Assert.Equal([PartKind.Toc, PartKind.Content], project.Spec.Parts.Select(part => part.Kind));
        Assert.Equal(PageNumberStyle.LowerRoman, project.Spec.Runs["front"].Style);
        Assert.Equal("Handbook", Scalar(project, "title"));
        Assert.Equal("en-GB", Scalar(project, "language"));
        Assert.Equal(["p/t.yaml"], project.ThemeFiles);
        Assert.Equal(3, project.Spec.Theme.Typography.Widows);
        Assert.Equal("p/out/Handbook.pdf", project.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that a Pandoc defaults file is imported into the same project: input files as the body, the table of
    ///     contents before it, paths relative to the working folder, and what PrintMark cannot honor reported.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PandocDefaults_ImportsIntoTheSameProject()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "cfg/defaults.yaml", "input-files: [docs/title.txt, docs/a.md]\nmetadata: {subject: S}\nnumber-sections: true\ntable-of-contents: true\ntoc-depth: 2\ntemplate: t.html\nfilters: [x.lua]\n");
        Write(scratch, "docs/title.txt", "---\ntitle: Pandoc Title\n---\n");
        Write(scratch, "docs/a.md", "# Chapter\n\nText\n");

        // Act
        var project = Load(scratch, "cfg/defaults.yaml");

        // Assert
        Assert.False(project.HasErrors);
        Assert.Equal(["docs/title.txt", "docs/a.md"], project.InputFiles);
        Assert.Equal([PartKind.Toc, PartKind.Content], project.Spec.Parts.Select(part => part.Kind));
        Assert.Equal(2, project.Spec.Parts[0].Depth);
        Assert.Equal("Pandoc Title", Scalar(project, "title"));
        Assert.Equal("S", Scalar(project, "subject"));
        Assert.True(project.Model!.NumberHeadings);
        Assert.Contains(project.Diagnostics, d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.PandocKeyIgnored });
        Assert.DoesNotContain(project.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves the base folder of a Pandoc defaults file through the subsystem: the key and the host choice resolve paths
    ///     against the defaults file, the working folder stays the default, and a missing file beside the defaults file is
    ///     reported with a hint.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PandocDefaults_BaseChoiceAndHint()
    {
        // Arrange: bare names beside the defaults file, loaded from the folder above
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/x/definition.yaml", "input-files: [title.txt, a.md]\n");
        Write(scratch, "docs/x/keyed.yaml", "input-files: [title.txt, a.md]\nx-printmark: {base: defaults-file}\n");
        Write(scratch, "docs/x/title.txt", "---\ntitle: Beside\n---\n");
        Write(scratch, "docs/x/a.md", "# Chapter\n\nText\n");

        // Act
        var plain = Load(scratch, "docs/x/definition.yaml");
        var byHost = Load(scratch, "docs/x/definition.yaml", new ProjectOverrides { DefaultsFileBase = true });
        var byKey = Load(scratch, "docs/x/keyed.yaml");

        // Assert
        Assert.True(plain.HasErrors);
        Assert.Contains(plain.Diagnostics, d => d.Message.Contains("found beside the defaults file as 'docs/x/title.txt'", StringComparison.Ordinal));
        Assert.Equal(["docs/x/title.txt", "docs/x/a.md"], byHost.InputFiles);
        Assert.Equal(byHost.InputFiles, byKey.InputFiles);
        Assert.Equal("Beside", Scalar(byKey, "title"));
    }

    /// <summary>
    ///     Proves through the subsystem that a confined file scope keeps the base hint for a Pandoc input file beside the
    ///     defaults file, that the base loads the project under the same scope, and that a file that is really outside the
    ///     roots is still reported as outside.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PandocDefaultsUnderConfinedScope_KeepsBaseHintAndOutsideMessage()
    {
        // Arrange: bare names beside the defaults file, loaded from the folder above with the roots set to docs
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/x/definition.yaml", "input-files: [title.txt, a.md]\n");
        Write(scratch, "docs/x/outside.yaml", "input-files: [top.md]\n");
        Write(scratch, "docs/x/title.txt", "---\ntitle: Beside\n---\n");
        Write(scratch, "docs/x/a.md", "# Chapter\n\nText\n");
        Write(scratch, "top.md", "Outside the roots\n");
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = scratch.Path,
            LinkMode = LinkMode.Within,
            Roots = ["docs"]
        });

        // Act
        var plain = PrintMarkProject.Load(scope, "docs/x/definition.yaml", null, TestContext.Current.CancellationToken);
        var byHost = PrintMarkProject.Load(scope, "docs/x/definition.yaml", new ProjectOverrides { DefaultsFileBase = true }, TestContext.Current.CancellationToken);
        var outside = PrintMarkProject.Load(scope, "docs/x/outside.yaml", null, TestContext.Current.CancellationToken);

        // Assert: the working folder is the base, so the names are not found there, and the hint says so
        Assert.True(plain.HasErrors);
        Assert.Contains(plain.Diagnostics, d => d.Message.Contains("found beside the defaults file as 'docs/x/title.txt'", StringComparison.Ordinal));
        Assert.DoesNotContain(plain.Diagnostics, d => d.Message.Contains("outside the allowed roots", StringComparison.Ordinal));

        // Assert: the base loads the same project under the same scope
        Assert.False(byHost.HasErrors, string.Join("; ", byHost.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["docs/x/title.txt", "docs/x/a.md"], byHost.InputFiles);

        // Assert: a file that is really outside the roots keeps the outside message and no hint
        var refused = Assert.Single(outside.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("outside the allowed roots", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("beside the defaults file", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the frame of a Pandoc defaults file through the subsystem: inline native keys give the theme, the parts and
    ///     the output of a project, the input goes where the token is, the metadata levels merge, and a project file named
    ///     by the frame is loaded through the scope.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PandocDefaults_FrameDrivesTheProject()
    {
        // Arrange: one defaults file with a frame, one that points to a project file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/x/definition.yaml", """
            input-files: [title.txt, a.md]
            metadata: {title: From Pandoc, subtitle: Pandoc Subtitle}
            table-of-contents: true
            x-printmark:
              base: defaults-file
              theme: [t.yaml]
              output: "out/{title}.pdf"
              metadata: {title: From Frame}
              parts:
                - {id: cover, kind: cover}
                - {id: body, files: ["${input-files}"]}
                - {id: sign, kind: signatories}
            """);
        Write(scratch, "docs/x/pointer.yaml", "input-files: [a.md]\nx-printmark: {project: ../../shared/printmark.yaml, base: defaults-file}\n");
        Write(scratch, "shared/printmark.yaml", "printmark: 1\nmetadata: {title: Shared}\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        Write(scratch, "docs/x/title.txt", "---\ntitle: From Title File\n---\n");
        Write(scratch, "docs/x/a.md", "# Chapter\n\nText\n");
        Write(scratch, "docs/x/t.yaml", "printmark-theme: 1\ntypography: {widows: 3}\n");

        // Act
        var framed = Load(scratch, "docs/x/definition.yaml");
        var pointed = Load(scratch, "docs/x/pointer.yaml");

        // Assert: the frame gives the structure and the theme; the frame metadata beats the metadata of the defaults
        Assert.False(framed.HasErrors, string.Join("; ", framed.Diagnostics.Select(d => d.Message)));
        Assert.Equal([PartKind.Cover, PartKind.Toc, PartKind.Content, PartKind.Signatories], framed.Spec.Parts.Select(part => part.Kind));
        Assert.Equal(["docs/x/title.txt", "docs/x/a.md"], framed.InputFiles);
        Assert.Equal(3, framed.Spec.Theme.Typography.Widows);
        Assert.Equal("From Frame", Scalar(framed, "title"));
        Assert.Equal("Pandoc Subtitle", Scalar(framed, "subtitle"));
        Assert.Equal("docs/x/out/From Frame.pdf", framed.ResolvedOutputPath);

        // Assert: the project of the pointer supplies the structure; the input is the Pandoc input
        Assert.False(pointed.HasErrors, string.Join("; ", pointed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["docs/x/a.md"], pointed.InputFiles);
        Assert.Equal("Shared", Scalar(pointed, "title"));
    }

    /// <summary>
    ///     Proves the order of the metadata levels, lowest to highest (front matter, metadata files, project, command
    ///     line), key by key, and that the metadata becomes the PDF information.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetadataLevels_HigherLevelsWinKeyByKey()
    {
        // Arrange: key k1 is set at one level, k2 at two, k3 at three, k4 at all four
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata-files: [m.yaml]\nmetadata: {k3: project, k4: project, author: Project Author, keywords: [x, y]}\n");
        Write(scratch, "a.md", "---\nk1: front\nk2: front\nk3: front\nk4: front\ntitle: Front Title\n---\nText\n");
        Write(scratch, "m.yaml", "k2: file\nk3: file\nk4: file\n");

        // Act
        var project = Load(scratch, "printmark.yaml", new ProjectOverrides { Meta = new Dictionary<string, string> { ["k4"] = "command line" } });

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["front", "file", "project", "command line"], new[] { "k1", "k2", "k3", "k4" }.Select(key => Scalar(project, key)));
        Assert.Equal(("Front Title", "Project Author", "x, y"), (project.Info.Title, project.Info.Author, string.Join(", ", project.Info.Keywords)));
    }

    /// <summary>
    ///     The project of the metadata index subsystem tests: a title, two keywords, a map with the numeric key 1, and two
    ///     revisions, with one Markdown file.
    /// </summary>
    private const string IndexProject = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: Handbook\n  keywords: [alpha, beta]\n  versions: {1: {name: One}}\n  revisions:\n    - {version: \"1\", date: d1}\n    - {version: \"2\", date: d2}\n";

    /// <summary>
    ///     Loads <see cref="IndexProject"/> with command-line metadata values given in order.
    /// </summary>
    /// <param name="strict">Whether strict mode is set by the overrides.</param>
    /// <param name="meta">The key and value of each override, applied in the order given.</param>
    /// <returns>The loaded project.</returns>
    private static PrintMarkProject LoadIndexProject(bool strict, params (string Key, string Value)[] meta)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject);
        Write(scratch, "a.md", "---\nkeywords: [front]\n---\nText\n");
        var overrides = new ProjectOverrides { Strict = strict, Meta = meta.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal) };
        return Load(scratch, "printmark.yaml", overrides);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a command-line value with an index within an
    ///     existing list sets that item, whether a field of an item of maps or an item of a list of texts, and no other.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_SetsAnItemOfAnExistingList()
    {
        // Act
        var project = LoadIndexProject(false, ("revisions.0.version", "1.1"), ("keywords.1", "gamma"));

        // Assert: only the addressed items changed, without a report
        Assert.Empty(project.Diagnostics);
        Assert.Equal(("1.1", "d1", "2"), (Scalar(project, "revisions.0.version"), Scalar(project, "revisions.0.date"), Scalar(project, "revisions.1.version")));
        Assert.Equal(("alpha", "gamma"), (Scalar(project, "keywords.0"), Scalar(project, "keywords.1")));
        Assert.Equal(2, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a command-line value whose index equals the
    ///     length of a list appends an item and keeps the items before it.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_AppendsAnItemAtTheLengthOfTheList()
    {
        // Act
        var project = LoadIndexProject(false, ("revisions.2.version", "3"), ("keywords.2", "gamma"));

        // Assert: appended without a report, and the earlier items stay
        Assert.Empty(project.Diagnostics);
        Assert.Equal(("1", "2", "3"), (Scalar(project, "revisions.0.version"), Scalar(project, "revisions.1.version"), Scalar(project, "revisions.2.version")));
        Assert.Equal("gamma", Scalar(project, "keywords.2"));
        Assert.Equal(3, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a command-line value with index 0 for a key
    ///     that the metadata does not have creates a list with one item.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_IndexZeroOfAbsentKey_CreatesAList()
    {
        // Act
        var project = LoadIndexProject(false, ("approver.0.name", "Sam Reed"));

        // Assert: a list of one item, without a report
        Assert.Empty(project.Diagnostics);
        Assert.Equal("Sam Reed", Scalar(project, "approver.0.name"));
        Assert.Single(Assert.IsType<MetaList>(project.Metadata.Entries["approver"]).Items);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a number that names a key which a map of the
    ///     project already has is set as that map key, at any depth, and that no list is made from it.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_NumericKeyOfExistingMap_IsSetAsThatKey()
    {
        // Act
        var project = LoadIndexProject(false, ("versions.1.name", "Uno"), ("versions.1.date", "d9"));

        // Assert: the numeric key was set as a map key at depth, without a report, and no list was made
        Assert.Empty(project.Diagnostics);
        Assert.Equal(("Uno", "d9"), (Scalar(project, "versions.1.name"), Scalar(project, "versions.1.date")));
        Assert.Equal(["1"], Assert.IsType<MetaMap>(project.Metadata.Entries["versions"]).Entries.Keys);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a command-line value whose index cannot be
    ///     applied (past the end of a list, into a text, a number on a map without that key, above 0 where no key exists)
    ///     is one PM0037 warning each with the project file as source, and is ignored: the metadata is as written.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_IndexThatCannotApply_IsWarnedAndIgnored()
    {
        // Act
        var project = LoadIndexProject(false, ("revisions.9.version", "x"), ("title.1", "x"), ("versions.2.name", "x"), ("approver.3.name", "x"));

        // Assert: one warning for each refused entry, which names its path
        Assert.Equal(4, project.Diagnostics.Count(d => d is { Code: DiagnosticCodes.MetaOverrideIgnored, Severity: DiagnosticSeverity.Warning, Source: "printmark.yaml" }));
        Assert.Equal(4, project.Diagnostics.Count);
        Assert.False(project.HasErrors);
        Assert.Equal(["'revisions.9.version'", "'title.1'", "'versions.2.name'", "'approver.3.name'"], project.Diagnostics.Select(d => d.Message.Split(' ')[3]));

        // Assert: the metadata is as the project wrote it
        Assert.Equal(2, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
        Assert.Equal("Handbook", Scalar(project, "title"));
        Assert.Equal(["1"], Assert.IsType<MetaMap>(project.Metadata.Entries["versions"]).Entries.Keys);
        Assert.False(project.Metadata.Entries.ContainsKey("approver"));
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a list of Markdown files, which has no
    ///     project file, reports an index that cannot be applied as a PM0037 warning that has no source, and applies the
    ///     valid values.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_LoadFiles_MetaIndexOverrides_IndexThatCannotApply_WarnsWithoutSource()
    {
        // Arrange: a front matter file with one keyword
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\nkeywords: [alpha]\n---\nText\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var plain = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Meta = new Dictionary<string, string> { ["keywords.1"] = "beta", ["keywords.5"] = "x" } }, TestContext.Current.CancellationToken);

        // Assert: one warning without a source, the valid entry applied, and the list not longer than it should be
        var report = Assert.Single(plain.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MetaOverrideIgnored, (string?)null), (report.Severity, report.Code, report.Source));
        Assert.Equal("beta", Scalar(plain, "keywords.1"));
        Assert.Equal(2, Assert.IsType<MetaList>(plain.Metadata.Entries["keywords"]).Items.Count);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that in strict mode a command-line value whose
    ///     index cannot be applied is a PM0037 error, for a project file and for a list of Markdown files, and that it is
    ///     still ignored.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_Strict_IsAnError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\nkeywords: [alpha]\n---\nText\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = LoadIndexProject(true, ("revisions.9.version", "x"), ("title.1", "x"));
        var plain = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true, Meta = new Dictionary<string, string> { ["keywords.5"] = "x" } }, TestContext.Current.CancellationToken);

        // Assert: each refused value is an error, and the metadata is as written
        Assert.True(project.HasErrors);
        Assert.Equal(2, project.Diagnostics.Count(d => d is { Code: DiagnosticCodes.MetaOverrideIgnored, Severity: DiagnosticSeverity.Error }));
        Assert.Equal(2, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
        Assert.True(plain.HasErrors);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.MetaOverrideIgnored), (Assert.Single(plain.Diagnostics).Severity, plain.Diagnostics[0].Code));
        Assert.Single(Assert.IsType<MetaList>(plain.Metadata.Entries["keywords"]).Items);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that the command-line values apply in the order
    ///     given: the index one past the end is accepted when an earlier value appended the item before it, and refused
    ///     when it comes first.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaIndexOverrides_AreAppliedInTheOrderGiven()
    {
        // Act
        var inOrder = LoadIndexProject(false, ("revisions.2.version", "3"), ("revisions.3.version", "4"));
        var reversed = LoadIndexProject(false, ("revisions.3.version", "4"), ("revisions.2.version", "3"));

        // Assert
        Assert.Empty(inOrder.Diagnostics);
        Assert.Equal("4", Scalar(inOrder, "revisions.3.version"));
        var refused = Assert.Single(reversed.Diagnostics);
        Assert.Equal(DiagnosticCodes.MetaOverrideIgnored, refused.Code);
        Assert.Contains("'revisions.3.version'", refused.Message, StringComparison.Ordinal);
        Assert.Equal(3, Assert.IsType<MetaList>(reversed.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves, with real files and the Project subsystem as a whole, that a command-line value without a list index
    ///     keeps its meaning: it creates a key and nested maps, and replaces a text by a map, with no report.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_MetaOverridesWithoutIndex_BehaveAsBefore()
    {
        // Act
        var project = LoadIndexProject(false, ("subject", "S"), ("extra.deep.key", "v"), ("title.sub", "T"));

        // Assert: a key and nested maps were created, and a key segment replaced the text of the title by a map
        Assert.Equal("S", Scalar(project, "subject"));
        Assert.Equal("v", Scalar(project, "extra.deep.key"));
        Assert.Equal("T", Scalar(project, "title.sub"));
        Assert.Empty(project.Diagnostics);
    }

    /// <summary>
    ///     Proves, with the metadata of a loaded project, that the public method that sets a metadata value by a path
    ///     throws an argument exception for an index that cannot be applied, and applies one that can.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_MetadataWith_IndexThatCannotApply_ThrowsArgumentException()
    {
        // Arrange
        var project = LoadIndexProject(false);

        // Act
        var appended = project.Metadata.With("revisions.2.version", new MetaScalar("3"));

        // Assert: an index that can be applied is set; one that cannot is an exception; the project metadata is unchanged
        Assert.Equal("3", Assert.IsType<MetaScalar>(appended.TryGet("revisions.2.version", out var value) ? value : null).Text);
        Assert.Throws<ArgumentException>(() => project.Metadata.With("revisions.9.version", new MetaScalar("x")));
        Assert.Throws<ArgumentException>(() => project.Metadata.With("title.0", new MetaScalar("x")));
        Assert.Equal(2, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves that a project holds its parts of every kind in the order written, that a pattern is expanded in place, and
    ///     that each-file makes one part per matched file.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PartsOfEveryKind_KeepOrderAndExpandPatterns()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: cover, kind: cover, template: splash}
              - {id: contents, kind: toc}
              - {id: figures, kind: list-of-figures}
              - {id: tables, kind: list-of-tables}
              - {id: first, files: [intro.md]}
              - {id: chapter, files: ["ch/*.md"], each-file: true, start: next}
              - {id: revisions, kind: revisions}
              - {id: signatures, kind: signatories}
              - {id: back, kind: back-cover}
            """);
        Write(scratch, "intro.md", "# Intro\n");
        Write(scratch, "ch/b.md", "# B\n");
        Write(scratch, "ch/a.md", "# A\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(
            ["cover", "contents", "figures", "tables", "first", "chapter-1", "chapter-2", "revisions", "signatures", "back"],
            project.Spec.Parts.Select(part => part.Id));
        Assert.Equal(
            [PartKind.Cover, PartKind.Toc, PartKind.ListOfFigures, PartKind.ListOfTables, PartKind.Content, PartKind.Content, PartKind.Content, PartKind.Revisions, PartKind.Signatories, PartKind.BackCover],
            project.Spec.Parts.Select(part => part.Kind));
        Assert.Equal(["intro.md", "ch/a.md", "ch/b.md"], project.InputFiles);
        Assert.Equal(["ch/a.md"], project.Spec.Parts[5].Sources);
        Assert.All(project.Spec.Parts.Skip(5).Take(2), part => Assert.Equal(PartStart.Next, part.Start));
    }

    /// <summary>
    ///     Proves that the output name is made from the metadata with unsafe characters replaced, relative to the project
    ///     folder, and that a path that leaves the folder or names an input file is refused.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_OutputTemplate_ExpandsSafelyAndRefusesUnsafePaths()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/ok.yaml", "printmark: 1\noutput: \"out/{title} {version}.pdf\"\nfiles: [a.md]\nmetadata: {title: \"A/B\", version: \"1\"}\n");
        Write(scratch, "p/up.yaml", "printmark: 1\noutput: \"../out.pdf\"\nfiles: [a.md]\n");
        Write(scratch, "p/same.yaml", "printmark: 1\noutput: a.md\nfiles: [a.md]\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var ok = Load(scratch, "p/ok.yaml");
        var up = Load(scratch, "p/up.yaml");
        var same = Load(scratch, "p/same.yaml");
        var literal = Load(scratch, "p/ok.yaml", new ProjectOverrides { Output = "elsewhere/x.pdf" });

        // Assert
        Assert.Equal("p/out/A-B 1.pdf", ok.ResolvedOutputPath);
        Assert.True(up.HasErrors);
        Assert.Null(up.ResolvedOutputPath);
        Assert.True(same.HasErrors);
        Assert.Contains(same.Diagnostics, d => d.Message.Contains("also an input file", StringComparison.Ordinal));
        Assert.Equal("elsewhere/x.pdf", literal.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that the output folder of the overrides takes the place of the project folder for the name that a shared
    ///     project gives to a Pandoc defaults file that imports it from another folder: the name is made from the front
    ///     matter and <c>--meta</c>, a missing field is an error with no path, and an unsafe template stays refused.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_OutputDirectory_SharedProjectOfADefaultsFile_NamesTheFileInTheFolder()
    {
        // Arrange: a shared project in docs/theme, and two collections that import it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/theme/shared.yaml", "printmark: 1\noutput: \"{docnumber}-{version} {title} Rev {docrev}.pdf\"\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        Write(scratch, "docs/theme/unsafe.yaml", "printmark: 1\noutput: \"../{title}.pdf\"\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        Write(scratch, "docs/overview/title.txt", "---\ntitle: Acme Widget Library\ndocnumber: \"10020001\"\ndocrev: A\n---\n");
        Write(scratch, "docs/overview/intro.md", "# Introduction\n\nText.\n");
        Write(scratch, "docs/overview/definition.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");
        Write(scratch, "docs/overview/unsafe.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {project: ../theme/unsafe.yaml, base: defaults-file}\n");
        var overrides = new ProjectOverrides { OutputDirectory = "docs/overview/generated", Meta = new Dictionary<string, string> { ["version"] = "1.2.3" } };

        // Act
        var named = Load(scratch, "docs/overview/definition.yaml", overrides);
        var withoutVersion = Load(scratch, "docs/overview/definition.yaml", new ProjectOverrides { OutputDirectory = "docs/overview/generated" });
        var unsafeTemplate = Load(scratch, "docs/overview/unsafe.yaml", overrides);
        var withoutFolder = Load(scratch, "docs/overview/definition.yaml", new ProjectOverrides { Meta = overrides.Meta });

        // Assert: the name is in the folder of the caller, and without a folder it is where it always was
        Assert.Empty(named.Diagnostics);
        Assert.Equal("docs/overview/generated/10020001-1.2.3 Acme Widget Library Rev A.pdf", named.ResolvedOutputPath);
        Assert.True(withoutVersion.HasErrors);
        Assert.Null(withoutVersion.ResolvedOutputPath);
        Assert.True(unsafeTemplate.HasErrors);
        Assert.Null(unsafeTemplate.ResolvedOutputPath);
        Assert.Equal("docs/theme/10020001-1.2.3 Acme Widget Library Rev A.pdf", withoutFolder.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that a project that names no output file (a Pandoc defaults file with a title, whose shared project has no
    ///     <c>output</c> either) is an error when the caller gives an output folder, with no path and a message that names
    ///     the folder and the missing <c>output</c>, and that the same project without a folder loads without an error.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_OutputDirectory_ProjectWithoutOutput_IsAnErrorWithNoPath()
    {
        // Arrange: a shared project and a defaults file that name no output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/theme/shared.yaml", "printmark: 1\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        Write(scratch, "docs/overview/title.txt", "---\ntitle: Acme Widget Library\n---\n");
        Write(scratch, "docs/overview/intro.md", "# Introduction\n\nText.\n");
        Write(scratch, "docs/overview/definition.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");

        // Act
        var withFolder = Load(scratch, "docs/overview/definition.yaml", new ProjectOverrides { OutputDirectory = "docs/overview/generated" });
        var withoutFolder = Load(scratch, "docs/overview/definition.yaml");

        // Assert
        Assert.True(withFolder.HasErrors);
        Assert.Null(withFolder.ResolvedOutputPath);
        var error = Assert.Single(withFolder.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains("'docs/overview/generated'", error.Message, StringComparison.Ordinal);
        Assert.Contains("the project has no 'output'", error.Message, StringComparison.Ordinal);
        Assert.False(withoutFolder.HasErrors);
        Assert.Null(withoutFolder.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that the output template of a project reads the constants of the theme, layered from the theme file and
    ///     the overrides of the project, that characters which a file name cannot hold are replaced in the value of a
    ///     constant, and that a missing constant is a note, not an error.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_OutputTemplate_ExpandsThemeConstants()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/t.yaml", "printmark-theme: 1\nconstants: {site: Plant-A, rev: B, unsafe: \"a/b:c..d\"}\n");
        Write(scratch, "p/ok.yaml", "printmark: 1\noutput: \"{title}-{theme.site}-{theme.rev}.pdf\"\nfiles: [a.md]\ntheme: [t.yaml]\noverrides: {constants: {rev: C}}\nmetadata: {title: Doc}\n");
        Write(scratch, "p/unsafe.yaml", "printmark: 1\noutput: \"{title}-{theme.unsafe}.pdf\"\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Doc}\n");
        Write(scratch, "p/missing.yaml", "printmark: 1\noutput: \"{title}{theme.nothing|-x}.pdf\"\nfiles: [a.md]\nmetadata: {title: Doc}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var ok = Load(scratch, "p/ok.yaml");
        var unsafeName = Load(scratch, "p/unsafe.yaml");
        var missing = Load(scratch, "p/missing.yaml");

        // Assert
        Assert.Empty(ok.Diagnostics);
        Assert.Equal("p/Doc-Plant-A-C.pdf", ok.ResolvedOutputPath);
        Assert.Empty(unsafeName.Diagnostics);
        Assert.Equal("p/Doc-a-b-c-d.pdf", unsafeName.ResolvedOutputPath);
        Assert.Empty(missing.Diagnostics);
        Assert.Equal("p/Doc-x.pdf", missing.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that mistakes in the files are diagnostics with the file and line, never exceptions: an unknown key with
    ///     a suggestion, a missing input file, and a value that YAML rules out.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_Mistakes_AreDiagnosticsWithFileAndLine()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "typo.yaml", "printmark: 1\nfiles: [a.md]\noutputs: x.pdf\n");
        Write(scratch, "gone.yaml", "printmark: 1\nfiles: [gone.md]\n");
        Write(scratch, "null.yaml", "printmark: 1\nfiles: [a.md]\nlanguage:\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var typo = Load(scratch, "typo.yaml");
        var gone = Load(scratch, "gone.yaml");
        var empty = Load(scratch, "null.yaml");
        var absent = Load(scratch, "absent.yaml");

        // Assert
        var warning = Assert.Single(typo.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, "typo.yaml", 3), (warning.Severity, warning.Code, warning.Source, warning.Line ?? 0));
        Assert.Contains("Did you mean 'output'?", warning.Message, StringComparison.Ordinal);
        Assert.Contains(gone.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'gone.md' was not found", StringComparison.Ordinal));
        var rejected = Assert.Single(empty.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, "null.yaml", 3), (rejected.Severity, rejected.Code, rejected.Source, rejected.Line ?? 0));
        Assert.Contains("none", rejected.Message, StringComparison.Ordinal);
        Assert.True(absent.HasErrors);
        Assert.Contains("not found", Assert.Single(absent.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that strict mode, from the file or from the command line, makes every warning an error except a missing
    ///     field (a note, and a warning in strict mode, never an error), and that without it the same project loads.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_Strict_WarningsBecomeErrorsExceptMissingField()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "lax.yaml", "printmark: 1\nfiles: [a.md]\noutputs: x\nmetadata: {pdf-title: \"{missing}\"}\n");
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\nfiles: [a.md]\noutputs: x\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var lax = Load(scratch, "lax.yaml");
        var viaFile = Load(scratch, "strict.yaml");
        var viaOption = Load(scratch, "lax.yaml", new ProjectOverrides { Strict = true });

        // Assert
        Assert.False(lax.HasErrors);
        Assert.Contains(lax.Diagnostics, d => d is { Severity: DiagnosticSeverity.Warning, Code: DiagnosticCodes.UnknownKey });
        Assert.Contains(lax.Diagnostics, d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.MissingField });
        Assert.True(viaFile.HasErrors);
        Assert.Contains(viaFile.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.UnknownKey });
        Assert.True(viaOption.HasErrors);
        Assert.DoesNotContain(viaOption.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning && d.Code != DiagnosticCodes.MissingField);
        Assert.Contains(viaOption.Diagnostics, d => d is { Severity: DiagnosticSeverity.Warning, Code: DiagnosticCodes.MissingField });
    }

    /// <summary>
    ///     Proves that every file is read through the scope of the caller: a path outside the roots of the scope is
    ///     reported as an error, the permitted files still load, and nothing outside the scope is read.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_ScopeRefusal_IsADiagnosticAndPermittedFilesStillLoad()
    {
        // Arrange: a project that names a file next to its folder, loaded with a scope contained in the project folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [../outside.md, a.md]\nmetadata-files: [../outside.yaml]\n");
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "outside.md", "secret\n");
        Write(scratch, "outside.yaml", "title: Secret\n");
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = Path.Join(scratch.Path, "p"),
            LinkMode = LinkMode.Within,
            Roots = ["."]
        });

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("outside.md", StringComparison.Ordinal));
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("outside.yaml", StringComparison.Ordinal));
        Assert.Equal(["a.md"], project.InputFiles);
        Assert.False(project.Metadata.TryGet("title", out _));
    }

    /// <summary>
    ///     Proves that the attachments of a project are read through the scope: the project file and its theme files, and
    ///     the extra files, each with a unique name, and that a missing extra file is an error.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_Attachments_ReadTheProjectFilesAndExtraFiles()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nattachments:\n  project-files: true\n  files:\n    - data/results.csv\n    - {path: a.md, name: extra/readme.md, relationship: supplement}\n");
        Write(scratch, "missing.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [nothing.bin]}\n");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\n");
        Write(scratch, "data/results.csv", "a,b\n1,2\n");

        // Act
        var project = Load(scratch, "printmark.yaml");
        var missing = Load(scratch, "missing.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["printmark.yaml", "t.yaml", "data/results.csv", "extra/readme.md"], project.Attachments.Select(file => file.Name));
        Assert.Equal(["application/yaml", "application/yaml", "text/csv", "text/markdown"], project.Attachments.Select(file => file.MediaType));
        Assert.True(missing.HasErrors);
        Assert.Contains(missing.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("nothing.bin", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that hostile or malformed YAML in any file of a project is rejected with a diagnostic and does not
    ///     throw: an alias of an unknown anchor, a merge key, a duplicate key, nesting beyond the limit, invalid syntax, a tag, a null, and a second document.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_HostileYaml_IsRejectedWithDiagnostics()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        var cases = new Dictionary<string, string>
        {
            ["alias.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: {x: *missing}\n",
            ["merge.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: {<<: {a: b}}\n",
            ["duplicate.yaml"] = "printmark: 1\nfiles: [a.md]\nfiles: [a.md]\n",
            ["deep.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: " + new string('[', 40) + new string(']', 40) + "\n",
            ["syntax.yaml"] = "printmark: 1\nfiles: [a.md\nmetadata: {\n",
            ["tag.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: {title: !!str Tagged}\n",
            ["second-document.yaml"] = "printmark: 1\nfiles: [a.md]\n---\nprintmark: 1\n",
            ["null-value.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: {title: ~}\n",
            ["null-key.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: {null: x}\n",
            ["nodes.yaml"] = "printmark: 1\nfiles: [a.md]\nmetadata: {list: [" + string.Join(',', Enumerable.Repeat("1", YamlReader.MaxNodes)) + "]}\n",
            ["size.yaml"] = "printmark: 1\nfiles: [a.md]\n#" + new string('x', YamlReader.MaxTextLength) + "\n"
        };
        foreach (var (name, text) in cases)
        {
            Write(scratch, name, text);
        }

        // Act / Assert: each is an error from the project file with a line number, and nothing is thrown
        foreach (var name in cases.Keys)
        {
            var project = Load(scratch, name);
            Assert.True(project.HasErrors, name);
            Assert.All(project.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), d => Assert.Equal(name, d.Source));
            Assert.Contains(project.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Line: > 0 });
        }
    }

    /// <summary>
    ///     Proves that the typed values of a project, a theme, and front matter follow the YAML 1.2 Core schema: a project
    ///     that writes <c>strict: TRUE</c> is strict, a theme that writes <c>justify: True</c> and a signed number
    ///     <c>widows: +3</c> is bound, and the booleans of YAML 1.1 (<c>yes</c>) are errors, never booleans.
    /// </summary>
    [Fact]
    public void YamlScalar_TypedValues_FollowTheCoreSchemaInProjectThemeAndFrontMatter()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntitle: Core\ntoggle: yes\n---\n\nx\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\ntypography: {justify: True, widows: +3}\n");
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: TRUE\nfiles: [a.md]\ntheme: [t.yaml]\noutputs: x\n");
        Write(scratch, "old.yaml", "printmark: 1\nstrict: yes\nfiles: [a.md]\ntheme: [t.yaml]\n");
        Write(scratch, "bad-theme.yaml", "printmark-theme: 1\ntypography: {justify: yes}\n");
        Write(scratch, "bad.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [bad-theme.yaml]\n");

        // Act
        var strict = Load(scratch, "strict.yaml");
        var old = Load(scratch, "old.yaml");
        var bad = Load(scratch, "bad.yaml");

        // Assert: TRUE makes the project strict (its unknown key is an error), the theme values are bound, and yes is an error
        Assert.True(strict.Spec.Theme.Typography.Justify);
        Assert.Equal(3, strict.Spec.Theme.Typography.Widows);
        Assert.Contains(strict.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.UnknownKey });
        Assert.Contains(old.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.ProjectFileProblem });
        Assert.Contains(bad.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.ProjectFileProblem } && d.Message.Contains("true or false", StringComparison.Ordinal));
        Assert.Equal("Core", Scalar(strict, "title"));
    }
    /// <summary>
    ///     Proves that the three limits of the YAML reader are inclusive through the loader: a project file of exactly
    ///     1,048,576 characters, with nodes at exactly 50,000, and nested to exactly 32 levels is read without a limit
    ///     problem, and one more of each is a PM0012 error that names the limit and carries a line.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_YamlLimits_AreInclusiveAndNameTheLimit()
    {
        // Arrange: the nodes are the root map (1), the value of printmark (1), the files list and its entry (2), the
        // metadata map (1), the list (1), and its items; the depth is 1 for the root and 1 more for each bracket
        const string Head = "printmark: 1\nfiles: [a.md]\n";
        static string Nodes(int items) => Head + "metadata: {list: [" + string.Join(',', Enumerable.Repeat("1", items)) + "]}\n";
        static string Depth(int brackets) => Head + "metadata: " + new string('[', brackets) + new string(']', brackets) + "\n";
        static string Size(int length) => Head + "#" + new string('x', length - Head.Length - 1);
        var cases = new Dictionary<string, (string Text, string Limit)>
        {
            ["nodes-at.yaml"] = (Nodes(YamlReader.MaxNodes - 6), string.Empty),
            ["nodes-over.yaml"] = (Nodes(YamlReader.MaxNodes - 5), "limit of 50000 nodes"),
            ["depth-at.yaml"] = (Depth(YamlReader.MaxDepth - 1), string.Empty),
            ["depth-over.yaml"] = (Depth(YamlReader.MaxDepth), "nesting depth of 32"),
            ["size-at.yaml"] = (Size(YamlReader.MaxTextLength), string.Empty),
            ["size-over.yaml"] = (Size(YamlReader.MaxTextLength + 1), "limit of 1048576 characters")
        };
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        foreach (var (name, (text, _)) in cases)
        {
            Write(scratch, name, text);
        }

        // Act / Assert
        foreach (var (name, (_, limit)) in cases)
        {
            var project = Load(scratch, name);
            if (limit.Length == 0)
            {
                Assert.DoesNotContain(project.Diagnostics, d => IsLimitProblem(d));
                continue;
            }

            var problem = Assert.Single(project.Diagnostics, IsLimitProblem);
            Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, name), (problem.Severity, problem.Code, problem.Source));
            Assert.Contains(limit, problem.Message, StringComparison.Ordinal);
            Assert.True(problem.Line > 0);
        }
    }

    /// <summary>
    ///     Proves decision D4 for the project as a whole: strict mode does not fail on the ignored Pandoc template and keys
    ///     (they stay Info), a project file that cannot be used reports its warnings as errors, and without strict the same
    ///     files only warn.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_Strict_FailedProjectAndPandocTemplate_TemplateStaysInfo()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "defaults.yaml", "input-files: [a.md]\ntemplate: t.html\nfrom: markdown\n");
        Write(scratch, "failed-strict.yaml", "printmark: 1\nstrict: true\noutputs: x.pdf\n");
        Write(scratch, "failed-lax.yaml", "printmark: 1\noutputs: x.pdf\n");

        // Act
        var lax = Load(scratch, "defaults.yaml");
        var strict = Load(scratch, "defaults.yaml", new ProjectOverrides { Strict = true });
        var failedStrict = Load(scratch, "failed-strict.yaml");
        var failedLax = Load(scratch, "failed-lax.yaml");

        // Assert: the template and the other ignored key are both Info, in both modes
        Assert.False(lax.HasErrors);
        Assert.False(strict.HasErrors);
        Assert.Equal(2, lax.Diagnostics.Count(d => d is { Code: DiagnosticCodes.PandocKeyIgnored, Severity: DiagnosticSeverity.Info }));
        Assert.Equal(2, strict.Diagnostics.Count(d => d is { Code: DiagnosticCodes.PandocKeyIgnored, Severity: DiagnosticSeverity.Info }));
        Assert.DoesNotContain(strict.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);

        // Assert: a failed project file keeps its unknown-key warning under lax and has none under strict
        Assert.Contains(failedLax.Diagnostics, d => d is { Code: DiagnosticCodes.UnknownKey, Severity: DiagnosticSeverity.Warning });
        Assert.Contains(failedStrict.Diagnostics, d => d is { Code: DiagnosticCodes.UnknownKey, Severity: DiagnosticSeverity.Error });
        Assert.DoesNotContain(failedStrict.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves bug B4 for the subsystem: the names of the attachments of a project do not depend on the base folder of
    ///     the scope that the project is loaded through (the same project loaded below two base folders gives the same names).
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_AttachmentNames_DoNotDependOnWorkingFolder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "w/p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\nattachments:\n  project-files: true\n  files: [data/r.csv, {path: a.md, name: copy/a.md}]\n");
        Write(scratch, "w/p/a.md", "x\n");
        Write(scratch, "w/p/themes/t.yaml", "printmark-theme: 1\n");
        Write(scratch, "w/p/data/r.csv", "a\n");

        // Act
        using var wide = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Trusted(Path.Join(scratch.Path, "w", "p"));
        var fromWide = PrintMarkProject.Load(wide, "w/p/printmark.yaml", null, TestContext.Current.CancellationToken);
        var fromNarrow = PrintMarkProject.Load(narrow, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        var expected = new[] { "printmark.yaml", "themes/t.yaml", "data/r.csv", "copy/a.md" };
        Assert.Equal(expected, fromWide.Attachments.Select(file => file.Name));
        Assert.Equal(expected, fromNarrow.Attachments.Select(file => file.Name));
    }

    /// <summary>
    ///     Proves that an output name that uses a field that is known only after layout (<c>{page}</c>, <c>{pages}</c>) is
    ///     refused with PM0016 and no resolved path, while a static field is accepted.
    /// </summary>
    [Theory]
    [InlineData("{page}.pdf")]
    [InlineData("out/{pages}-{title}.pdf")]
    public void ProjectSubsystem_Load_OutputWithPageTimeField_IsRefusedWithoutAPath(string output)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", $"printmark: 1\noutput: \"{output}\"\nfiles: [a.md]\nmetadata: {{title: T}}\n");
        Write(scratch, "static.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nfiles: [a.md]\nmetadata: {title: T}\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var refused = Load(scratch, "printmark.yaml");
        var accepted = Load(scratch, "static.yaml");

        // Assert: a PM0016 error that names the late field, no path, and the static template still works
        Assert.True(refused.HasErrors);
        Assert.Null(refused.ResolvedOutputPath);
        var error = Assert.Single(refused.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.BadField, error.Code);
        Assert.Contains("page", error.Message, StringComparison.Ordinal);
        Assert.False(accepted.HasErrors);
        Assert.Equal("T.pdf", accepted.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that the settings of a part reach every expanded part and the part model: the page template, the first
    ///     template, the page run and its numbering, the title and depth of a generated part, and heading numbering with
    ///     its depth for the project.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PartSettings_ReachEveryExpandedPart()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            heading-numbers: {enabled: true, depth: 2}
            page-runs:
              front: {style: lower-roman, start: 3, blanks: skip, prefix: "F-"}
            layout: {first-page-side: verso}
            parts:
              - {id: contents, kind: toc, run: front, template: toc-page, first-template: toc-first, title: Chapters, depth: 4, restart: true}
              - {id: chapter, files: ["ch/*.md"], each-file: true, template: body-page, first-template: opener, start: recto, restart: true, numbered: false}
            """);
        Write(scratch, "ch/a.md", "# A\n");
        Write(scratch, "ch/b.md", "# B\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert: the generated part
        Assert.Empty(project.Diagnostics);
        var toc = project.Spec.Parts[0];
        Assert.Equal(("toc-page", "toc-first", "front", "Chapters", 4, true), (toc.Template, toc.FirstTemplate, toc.Run, toc.Title, toc.Depth, toc.Restart));

        // Assert: both expanded parts carry the settings; the restart applies to the first file only
        var chapters = project.Spec.Parts.Skip(1).ToList();
        Assert.Equal(["chapter-1", "chapter-2"], chapters.Select(part => part.Id));
        Assert.All(chapters, part => Assert.Equal(("body-page", "opener", PartStart.Recto, "main", false), (part.Template, part.FirstTemplate, part.Start, part.Run, part.Numbered)));
        Assert.Equal([true, false], chapters.Select(part => part.Restart));
        Assert.Equal([["ch/a.md"], ["ch/b.md"]], chapters.Select(part => part.Sources.ToArray()));

        // Assert: the project settings
        Assert.Equal(new RunSpec(PageNumberStyle.LowerRoman, 3, BlankPolicy.Skip, "F-"), project.Spec.Runs["front"]);
        Assert.Equal("verso", project.Model!.FirstPageSide);
        Assert.True(project.Model.NumberHeadings);
        Assert.Equal(2, project.Model.HeadingDepth);
    }

    /// <summary>
    ///     Proves that the attachments carry every setting (description, relationship, media type, explicit name), that the
    ///     defaults differ between the project files (the relationship of the project) and the extra files (supplement), and
    ///     that two attachments with one name are refused.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_AttachmentSettings_AreCarriedAndNamesAreUnique()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nattachments:\n  project-files: true\n  relationship: alternative\n  files:\n    - {path: data/r.csv, name: d/r.csv, description: Results, media-type: text/x-results, relationship: data}\n    - data/plain.bin\n");
        Write(scratch, "dup.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [{path: a.md, name: one}, {path: data/r.csv, name: one}]}\n");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\n");
        Write(scratch, "data/r.csv", "a\n");
        Write(scratch, "data/plain.bin", "b\n");

        // Act
        var project = Load(scratch, "printmark.yaml");
        var duplicate = Load(scratch, "dup.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        var files = project.Attachments;
        Assert.Equal(["printmark.yaml", "t.yaml", "d/r.csv", "data/plain.bin"], files.Select(file => file.Name));
        Assert.Equal(
            [DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Alternative, DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Alternative, DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Data, DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Supplement],
            files.Select(file => file.Relationship));
        Assert.Equal(["The project file", "A theme file", "Results", null], files.Select(file => file.Description));
        Assert.Equal("text/x-results", files[2].MediaType);
        Assert.Equal("application/octet-stream", files[3].MediaType);
        Assert.Contains(duplicate.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'one' is used more than once", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a scope that refuses a file refuses it for the theme files and the attachments too: each is an
    ///     error that names the file, and no bytes of the refused file are embedded.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_ScopeRefusal_AppliesToThemeFilesAndAttachments()
    {
        // Arrange: a theme file and an attachment outside the roots of the scope
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [../outside-theme.yaml]\nattachments:\n  files: [../outside.bin, own.bin]\n");
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "p/own.bin", "own\n");
        Write(scratch, "outside-theme.yaml", "printmark-theme: 1\n");
        Write(scratch, "outside.bin", "secret\n");
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = Path.Join(scratch.Path, "p"),
            LinkMode = LinkMode.Within,
            Roots = ["."]
        });

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("outside-theme.yaml", StringComparison.Ordinal));
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("outside.bin", StringComparison.Ordinal));
        Assert.Equal(["own.bin"], project.Attachments.Select(file => file.Name));
    }

    /// <summary>
    ///     Proves that the project file itself is read through the scope and a refused project file gives a project with
    ///     an error and no parts, not an exception.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_RefusedProjectFile_IsAnErrorWithoutParts()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "outside.yaml", "printmark: 1\nfiles: [p/a.md]\n");
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = Path.Join(scratch.Path, "p"),
            LinkMode = LinkMode.Within,
            Roots = ["."]
        });

        // Act
        var project = PrintMarkProject.Load(scope, "../outside.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Empty(project.Spec.Parts);
        Assert.Empty(project.InputFiles);
    }

    /// <summary>
    ///     Proves, through the public API, that a project outside the roots of the content scope is read through the host
    ///     scope and loads and compiles the content inside them, while a project that names a Markdown file, a metadata
    ///     file, or a theme file outside the roots has each refused as an error and never read.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_HostAndContentScopes_RootProjectIsHostAndNamedFilesAreContent()
    {
        // Arrange: the root project files in "build", the content root "docs", and files outside it that the projects name
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n\nHello.\n");
        Write(scratch, "secret/b.md", "SENTINEL\n");
        Write(scratch, "secret/meta.yaml", "title: SENTINEL\n");
        Write(scratch, "secret/t.yaml", "printmark-theme: 1\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\nmetadata: {title: Handbook}\n");
        Write(scratch, "build/markdown.yaml", "printmark: 1\nfiles: [../secret/b.md]\n");
        Write(scratch, "build/metadata.yaml", "printmark: 1\nfiles: [../docs/a.md]\nmetadata-files: [../secret/meta.yaml]\n");
        Write(scratch, "build/theme.yaml", "printmark: 1\nfiles: [../docs/a.md]\ntheme: [../secret/t.yaml]\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", null, TestContext.Current.CancellationToken);
        var markdown = PrintMarkProject.Load(host, content, "build/markdown.yaml", null, TestContext.Current.CancellationToken);
        var metadata = PrintMarkProject.Load(host, content, "build/metadata.yaml", null, TestContext.Current.CancellationToken);
        var theme = PrintMarkProject.Load(host, content, "build/theme.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: the host project loads and compiles
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["docs/a.md"], project.InputFiles);
        Assert.Equal("Handbook", Scalar(project, "title"));
        Assert.True(result.Success);
        Assert.NotEmpty(bytes);

        // Assert: each file that a project names outside the roots is an error that names it, and nothing was read
        Assert.True(markdown.HasErrors);
        Assert.Contains(markdown.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("b.md", StringComparison.Ordinal));
        Assert.Empty(markdown.Sources);
        Assert.Contains(metadata.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("meta.yaml", StringComparison.Ordinal));
        Assert.False(metadata.Metadata.TryGet("title", out _));
        Assert.Contains(theme.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("t.yaml", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves, through the public API, that a load with a host scope and a content scope is refused with an exception
    ///     when a scope is missing, when the path is blank, and when the two scopes have different base folders.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_HostAndContentScopes_InvalidScopesAndPath_AreRejectedWithExceptions()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "other"));
        using var host = Scope.Trusted(scratch.Path);
        using var elsewhere = Scope.Trusted(Path.Join(scratch.Path, "other"));

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => PrintMarkProject.Load(null!, host, "p.yaml", null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PrintMarkProject.Load(host, null!, "p.yaml", null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(host, host, " ", null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(host, elsewhere, "p.yaml", null, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves, through the public API, that the font and the layer image of a host theme given by the caller are read
    ///     from the folder of the theme file while the content scope is confined to another folder, and that a font path
    ///     that leaves the folder of the theme is an error of the load.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_HostThemeSource_FontAndImageComeFromTheThemeFolder()
    {
        // Arrange: a theme with a font and a layer image beside it outside the content root, and a theme that leaves its folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\n");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {Brand: {regular: brand.ttf}}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 1, top: 1, width: 5, height: 5}}\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "brand.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "logo.png"), TestImages.Png(8, 8));
        Write(scratch, "themes/up.yaml", "printmark-theme: 1\nfonts: {Brand: {regular: ../docs/a.md}}\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")] }, TestContext.Current.CancellationToken);
        var leaving = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/up.yaml")] }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.True(project.CustomFonts.Contains("Brand"));
        Assert.True(project.Images.TryGet("themes/logo.png", out _, out var problem), problem);
        Assert.Contains(leaving.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves, through the public API, that a loaded project lists the files that configure it (the project file, the
    ///     theme files of the project and of a host theme, and the files they extend) in <c>ConfigurationFiles</c>, each once.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_ConfigurationFiles_ListsProjectAndThemeFilesWithTheirChains()
    {
        // Arrange: a project with a theme that extends a theme, and a host theme that extends another
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n\nHello.\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\ntheme: [../themes/own.yaml]\n");
        Write(scratch, "themes/own.yaml", "printmark-theme: 1\nextends: parent.yaml\n");
        Write(scratch, "themes/parent.yaml", "printmark-theme: 1\nextends: default\n");
        Write(scratch, "themes/host.yaml", "printmark-theme: 1\nextends: ../themes/host-parent.yaml\n");
        Write(scratch, "themes/host-parent.yaml", "printmark-theme: 1\nextends: default\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs", "themes"]);

        // Act
        var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/host.yaml")] }, TestContext.Current.CancellationToken);

        // Assert: every file once, the chain files as the path that follows from the extends of the file that names them
        Assert.Empty(project.Diagnostics);
        var files = project.ConfigurationFiles.Select(file => file.Replace('\\', '/')).ToList();
        Assert.Contains("build/printmark.yaml", files);
        Assert.Contains("themes/own.yaml", files);
        Assert.Contains("themes/parent.yaml", files);
        Assert.Contains("themes/host.yaml", files);
        Assert.Contains("themes/host-parent.yaml", files);
        Assert.Equal(files.Count, files.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that the log of the overrides gets every file that the load of a project with a theme chain, a metadata
    ///     file, an attachment, and a host theme read, with the host and the content scope apart, and nothing else.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_ReadLog_ProjectWithThemeChainMetadataAndAttachment_RecordsEveryFileTheLoadRead()
    {
        // Arrange: a project with a theme that extends a theme, a metadata file, an attachment, a host theme that extends
        // another, and a file that nothing reads
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n\nHello.\n");
        Write(scratch, "docs/meta.yaml", "title: Kept\n");
        Write(scratch, "docs/notes.txt", "notes\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\nmetadata-files: [../docs/meta.yaml]\nattachments: {files: [../docs/notes.txt]}\ntheme: [../themes/own.yaml]\n");
        Write(scratch, "themes/own.yaml", "printmark-theme: 1\nextends: parent.yaml\n");
        Write(scratch, "themes/parent.yaml", "printmark-theme: 1\nextends: default\n");
        Write(scratch, "themes/host.yaml", "printmark-theme: 1\nextends: host-parent.yaml\n");
        Write(scratch, "themes/host-parent.yaml", "printmark-theme: 1\nextends: default\n");
        Write(scratch, "themes/unrelated.yaml", "printmark-theme: 1\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs", "themes"]);
        var log = new FileReadLog();

        // Act
        var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { ReadLog = log, Themes = [ThemeSource.FromHostFile(host, "themes/host.yaml")] }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(project.Diagnostics);
        foreach (var file in new[] { "build/printmark.yaml", "docs/a.md", "docs/meta.yaml", "docs/notes.txt", "themes/own.yaml", "themes/parent.yaml", "themes/host.yaml", "themes/host-parent.yaml" })
        {
            Assert.True(log.Contains(host, file), $"{file} should be a read file");
        }

        Assert.False(log.Contains(host, "themes/unrelated.yaml"));
    }

    /// <summary>
    ///     Proves that the <c>toc</c> key of a part is read for content, signatories, and revisions parts (also through
    ///     <c>each-file</c> expansion), defaults to listed, and is refused with the file and line on a part kind that has
    ///     no headings to leave out and on a value that is not true or false.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Load_PartToc_ContentRevisionsSignatories_AreReadAndOthersRejected()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/a.md", "# A\n");
        Write(scratch, "p/b.md", "# B\n");
        Write(scratch, "p/x/c.md", "# C\n");
        foreach (var name in new[] { "k/k1", "k/k2", "q/q1", "q/q2" })
        {
            Write(scratch, $"p/{name}.md", "# K\n");
        }

        Write(scratch, "p/printmark.yaml", """
            printmark: 1
            parts:
              - {id: contents, kind: toc}
              - {id: notes, files: ["*.md"], each-file: true, toc: false}
              - {id: kept, files: ["k/*.md"], each-file: true, toc: true}
              - {id: plain, files: ["q/*.md"], each-file: true}
              - {id: sign, kind: signatories, toc: false}
              - {id: rev, kind: revisions, toc: false}
              - {id: other, files: [x/c.md]}
            """);
        Write(scratch, "bad/a.md", "# A\n");
        Write(scratch, "bad/printmark.yaml", "printmark: 1\nparts:\n  - {id: cover, kind: cover, toc: false}\n  - {id: body, files: [a.md], toc: sometimes}\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml");
        var bad = Load(scratch, "bad/printmark.yaml");

        // Assert: every part that can hold headings reads the key, a part that does not say it stays listed
        Assert.Empty(project.Diagnostics);
        Assert.Equal(
            [("contents", true), ("notes-1", false), ("notes-2", false), ("kept-1", true), ("kept-2", true), ("plain-1", true), ("plain-2", true), ("sign", false), ("rev", false), ("other", true)],
            project.Spec.Parts.Select(part => (part.Id, part.InToc)));

        // Assert: both mistakes are errors with the file and the line, and the unusable part is not hidden
        var errors = bad.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, error => error.Line == 3 && error.Message.Contains("'toc'", StringComparison.Ordinal) && error.Message.Contains("cover", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Line == 4 && error.Message.Contains("'toc'", StringComparison.Ordinal) && error.Message.Contains("true or false", StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.EndsWith("bad/printmark.yaml", error.Source?.Replace('\\', '/'), StringComparison.Ordinal));
    }
}
