using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the ProjectLoader unit through the public <see cref="PrintMarkProject"/> API: format detection,
///     the path table, the metadata precedence, output names, strict mode, scope refusal, and the theme layers.
/// </summary>
public class ProjectLoaderTests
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

    private static string Scalar(PrintMarkProject project, string path) =>
        Assert.IsType<MetaScalar>(project.Metadata.TryGet(path, out var value) ? value : null).Text;

    /// <summary>
    ///     Proves that a native project loads its files in the order written, with each glob entry expanded in place.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_NativeProject_ExpandsEachEntryInPlaceKeepingOrder()
    {
        // Arrange: files named so that a global sort would put a.md first
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [z.md, \"ch/*.md\", a.md]\n");
        foreach (var name in new[] { "z.md", "a.md", "ch/b.md", "ch/a.md" })
        {
            Write(scratch, $"p/{name}", $"Text of {name}\n");
        }

        // Act
        var project = Load(scratch, "p/printmark.yaml");

        // Assert: z first, then the glob in ordinal order, then a
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["p/z.md", "p/ch/a.md", "p/ch/b.md", "p/a.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves that a pattern with no match is a warning and a missing literal file is an error.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFiles_ReportsWarningForPatternAndErrorForLiteral()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [\"none/*.md\", gone.md, here.md]\nmetadata-files: [no-such-meta.yaml]\n");
        Write(scratch, "here.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning && d.Message.Contains("matches no file", StringComparison.Ordinal));
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'gone.md' was not found", StringComparison.Ordinal));
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("no-such-meta.yaml", StringComparison.Ordinal));
        Assert.Equal(["here.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves the four metadata levels, lowest to highest: front matter, metadata files, inline metadata, command line.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetadataLevels_HigherLevelWinsAndMapsMerge()
    {
        // Arrange: each level sets title and one of its own keys; the maps and lists exercise merging
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            files: [a.md, b.md]
            metadata-files: [m1.yaml, m2.yaml]
            metadata:
              title: Inline
              inl: yes
              co: {city: Inline City}
              author: [{name: Inline Author}]
            """);
        Write(scratch, "a.md", "---\ntitle: FrontA\nfa: 1\nsub: A\nco: {name: Front Co, city: Front City}\n---\nText\n");
        Write(scratch, "b.md", "---\ntitle: FrontB\nsub: B\n---\nText\n");
        Write(scratch, "m1.yaml", "title: M1\nm1: 1\nsub: M1\n");
        Write(scratch, "m2.yaml", "---\ntitle: M2\n---\n");

        // Act
        var plain = Load(scratch, "printmark.yaml");
        var cli = Load(
            scratch,
            "printmark.yaml",
            new ProjectOverrides { Meta = new Dictionary<string, string> { ["title"] = "Meta", ["co.city"] = "Cli City", ["author.0.name"] = "Cli Author" } });
        var titled = Load(scratch, "printmark.yaml", new ProjectOverrides { Title = "Option Title", Meta = new Dictionary<string, string> { ["title"] = "Meta" } });

        // Assert: inline beats metadata files beats the later front matter beats the earlier
        Assert.Empty(plain.Diagnostics);
        Assert.Equal("Inline", Scalar(plain, "title"));
        Assert.Equal("M1", Scalar(plain, "sub"));
        Assert.Equal("1", Scalar(plain, "fa"));
        Assert.Equal("1", Scalar(plain, "m1"));

        // Assert: maps merge by key across levels, lists replace
        Assert.Equal("Front Co", Scalar(plain, "co.name"));
        Assert.Equal("Inline City", Scalar(plain, "co.city"));
        Assert.Equal("Inline Author", Scalar(plain, "author.0.name"));

        // Assert: the command line wins, by dotted path, and --title wins over --meta title
        Assert.Equal("Meta", Scalar(cli, "title"));
        Assert.Equal("Cli City", Scalar(cli, "co.city"));
        Assert.Equal("Front Co", Scalar(cli, "co.name"));
        Assert.Equal("Cli Author", Scalar(cli, "author.0.name"));
        Assert.Equal("Option Title", Scalar(titled, "title"));
    }

    /// <summary>
    ///     Proves that a later front matter block wins over an earlier one and that origins are kept.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_FrontMatterOnly_LaterFileWinsAndOriginIsKept()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md, b.md]\n");
        Write(scratch, "a.md", "---\ntitle: A\nhero: a.png\n---\nText\n");
        Write(scratch, "b.md", "---\ntitle: B\n---\nText\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Equal("B", Scalar(project, "title"));
        Assert.True(project.Metadata.TryGet("hero", out var hero));
        Assert.Equal("a.md", Assert.IsType<MetaScalar>(hero).Origin);
    }

    /// <summary>
    ///     Proves that a broken front matter block is a warning with the right file line and does not stop the load.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_BrokenFrontMatter_IsWarningWithFileLine()
    {
        // Arrange: the null value is on line 3 of the file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(scratch, "a.md", "---\ntitle: A\nsubtitle:\n---\nText\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.False(project.HasErrors);
        var warning = Assert.Single(project.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, "a.md", 3), (warning.Severity, warning.Code, warning.Source, warning.Line ?? 0));
    }

    /// <summary>
    ///     Proves that a Pandoc defaults file is detected, that its paths are relative to the working folder, and that
    ///     its metadata files and front matter are used.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_PandocDefaults_PathsAreWorkingFolderRelative()
    {
        // Arrange: the defaults file is in a subfolder but names files from the working folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "cfg/defaults.yaml", "input-files: [docs/title.txt, docs/a.md]\nnumber-sections: true\ntemplate: t.html\n");
        Write(scratch, "docs/title.txt", "---\ntitle: Pandoc Title\n---\n");
        Write(scratch, "docs/a.md", "# Chapter\n\nText\n");

        // Act
        var project = Load(scratch, "cfg/defaults.yaml");

        // Assert: loaded, with the template warning; numbering is on in the model
        Assert.False(project.HasErrors);
        Assert.Equal(["docs/title.txt", "docs/a.md"], project.InputFiles);
        Assert.Equal("Pandoc Title", Scalar(project, "title"));
        Assert.True(project.Model!.NumberHeadings);
        Assert.Contains(project.Diagnostics, d => d is { Severity: DiagnosticSeverity.Warning, Code: DiagnosticCodes.PandocKeyIgnored });
    }

    /// <summary>
    ///     Proves the output name: static fields, sanitized values, relative to the project folder.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputTemplate_ExpandsAndSanitizesFieldValues()
    {
        // Arrange: hostile values for title and version
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\noutput: \"out/{title} {version}.pdf\"\nfiles: [a.md]\nmetadata: {title: \"A/../B:C?\", version: \"CON\"}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml");

        // Assert: separators and '..' are gone from the values; the path is under the project folder
        Assert.Empty(project.Diagnostics);
        Assert.Equal("p/out/A---B-C- _CON.pdf", project.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves the sanitizer rules for field values.
    /// </summary>
    [Theory]
    [InlineData("Plain Name", "Plain Name")]
    [InlineData("a<b>c:d\"e/f\\g|h?i*j", "a-b-c-d-e-f-g-h-i-j")]
    [InlineData("up..down", "up-down")]
    [InlineData("trailing. . ", "trailing")]
    [InlineData("con", "_con")]
    [InlineData("LPT1.txt", "_LPT1.txt")]
    [InlineData("tab\there", "tab-here")]
    public void ProjectLoader_SanitizeFileNamePart_Value_IsHarmless(string value, string expected) =>
        Assert.Equal(expected, ProjectLoader.SanitizeFileNamePart(value));

    /// <summary>
    ///     Proves that an unsafe output template, a late field, and an output that is also an input are errors.
    /// </summary>
    [Theory]
    [InlineData("../out.pdf", "relative")]
    [InlineData("/abs/out.pdf", "relative")]
    [InlineData("C:/out.pdf", "relative")]
    [InlineData("sub/../../x.pdf", "relative")]
    [InlineData("{page}.pdf", "laid out")]
    [InlineData("a.md", "also an input")]
    public void ProjectLoader_Load_BadOutput_IsError(string output, string expected)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", $"printmark: 1\noutput: \"{output}\"\nfiles: [a.md]\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.True(project.HasErrors);
        Assert.Null(project.ResolvedOutputPath);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the title falls back to the first heading for fields, and that a missing field is an Info.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputWithoutTitle_FallsBackToFirstHeadingAndReportsMissingField()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\noutput: \"{title}-{rev}.pdf\"\nfiles: [a.md]\n");
        Write(scratch, "a.md", "# First Heading\n\ntext\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Equal("First Heading-.pdf", project.ResolvedOutputPath);
        var info = Assert.Single(project.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.MissingField), (info.Severity, info.Code));
    }

    /// <summary>
    ///     Proves that a literal command-line output is used as it is.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputOverride_IsUsedLiterally()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nfiles: [a.md]\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml", new ProjectOverrides { Output = "../elsewhere/{x}.pdf" });

        // Assert
        Assert.Equal("../elsewhere/{x}.pdf", project.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves strict mode: warnings become errors from the file or the overrides, Info does not.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_Strict_WarningsBecomeErrorsButInfoStays()
    {
        // Arrange: one unknown key (warning) and one missing field (info)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "lax.yaml", "printmark: 1\nfiles: [a.md]\noutputs: x\noutput: \"{missing}.pdf\"\n");
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\nfiles: [a.md]\noutputs: x\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var lax = Load(scratch, "lax.yaml");
        var viaFile = Load(scratch, "strict.yaml");
        var viaOption = Load(scratch, "lax.yaml", new ProjectOverrides { Strict = true });

        // Assert
        Assert.False(lax.HasErrors);
        Assert.Contains(lax.Diagnostics, d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.MissingField });
        Assert.True(viaFile.HasErrors);
        Assert.Contains(viaFile.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.UnknownKey });
        Assert.True(viaOption.HasErrors);
        Assert.DoesNotContain(viaOption.Diagnostics, d => d.Severity == DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a file scope that refuses a path gives an error diagnostic and not an exception.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_WithinScope_RefusesFilesOutsideRoots()
    {
        // Arrange: a project that names a file next to its folder, loaded with a scope contained in the project folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [../outside.md, a.md]\n");
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "outside.md", "secret\n");
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = Path.Join(scratch.Path, "p"),
            LinkMode = LinkMode.Within,
            Roots = ["."]
        });

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml");

        // Assert: refused with a diagnostic; the permitted file is still loaded
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("outside.md", StringComparison.Ordinal));
        Assert.Equal(["a.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves that unusable project files give diagnostics, not exceptions.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_UnusableProjectFiles_ReportErrors()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "empty.yaml", "");
        Write(scratch, "list.yaml", "- a\n");
        Write(scratch, "bad.yaml", "printmark: 1\nfiles: [a.md]\nlanguage: x\n");
        Write(scratch, "a.md", "x\n");

        // Act / Assert
        Assert.Contains("not found", Assert.Single(Load(scratch, "missing.yaml").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("empty", Assert.Single(Load(scratch, "empty.yaml").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("map", Assert.Single(Load(scratch, "list.yaml").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains(Load(scratch, "bad.yaml").Diagnostics, d => d.Message.Contains("language tag", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that theme files and overrides are carried and reported as not applied yet.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ThemeInputs_AreLayeredAndApplied()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\noverrides: {typography: {justify: true}}\n");
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "p/t.yaml", "printmark-theme: 1\ntypography: {widows: 3}\n");
        Write(scratch, "cli.yaml", "printmark-theme: 1\ntypography: {orphans: 4}\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml", new ProjectOverrides { ThemeFiles = ["cli.yaml"] });

        // Assert: project themes first, then the command line, then the overrides; nothing is reported or ignored
        Assert.Equal(["p/t.yaml", "cli.yaml"], project.ThemeFiles);
        Assert.Empty(project.Diagnostics);
        Assert.NotNull(project.Model!.Overrides);
        var typography = project.Spec.Theme.Typography;
        Assert.Equal(3, typography.Widows);
        Assert.Equal(4, typography.Orphans);
        Assert.True(typography.Justify);
    }

    /// <summary>
    ///     Proves that a file that is listed twice is read once and reported, and that a part with each-file makes one part
    ///     for every matched file, keeping the settings of the part.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_RepeatedAndEachFile_ReportRepeatAndMakeOnePartPerFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: one, files: [a.md, a.md]}\n  - {id: chapter, files: [\"ch/*.md\"], each-file: true, start: next, restart: true}\n");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "ch/a.md", "x\n");
        Write(scratch, "ch/b.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        var repeat = Assert.Single(project.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem), (repeat.Severity, repeat.Code));
        Assert.Contains("'a.md' is listed more than once", repeat.Message, StringComparison.Ordinal);
        Assert.Equal(["a.md", "ch/a.md", "ch/b.md"], project.InputFiles);
        Assert.Equal(["one", "chapter-1", "chapter-2"], project.Spec.Parts.Select(part => part.Id));
        Assert.Equal([true, false], project.Spec.Parts.Skip(1).Select(part => part.Restart));
        Assert.All(project.Spec.Parts.Skip(1), part => Assert.Equal(PartStart.Next, part.Start));
    }

    /// <summary>
    ///     Proves that the attachments of a project are read through the scope with unique names (the project file, the
    ///     theme files, the extra files with their own name, media type, and relationship), that a name used twice is an
    ///     error, and that a missing file is an error.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_Attachments_ReadFilesWithUniqueNames()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nattachments:\n  project-files: true\n  files:\n    - data/r.csv\n    - {path: a.md, name: extra/a.md, description: Copy, relationship: source}\n");
        Write(scratch, "p/dup.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [{path: a.md, name: same}, {path: t.yaml, name: same}]}\n");
        Write(scratch, "p/gone.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [nothing.bin]}\n");
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "p/t.yaml", "printmark-theme: 1\n");
        Write(scratch, "p/data/r.csv", "a,b\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml");
        var duplicate = Load(scratch, "p/dup.yaml");
        var missing = Load(scratch, "p/gone.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["p/printmark.yaml", "p/t.yaml", "p/data/r.csv", "extra/a.md"], project.Attachments.Select(file => file.Name));
        Assert.Equal("Copy", project.Attachments[3].Description);
        Assert.Equal("text/csv", project.Attachments[2].MediaType);
        Assert.Equal(DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Supplement, project.Attachments[2].Relationship);
        Assert.Equal(DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Source, project.Attachments[3].Relationship);
        Assert.Contains(duplicate.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'same' is used more than once", StringComparison.Ordinal));
        Assert.Contains(missing.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("nothing.bin", StringComparison.Ordinal));
    }
}
