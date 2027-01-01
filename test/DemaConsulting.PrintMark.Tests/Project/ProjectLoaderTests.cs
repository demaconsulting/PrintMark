using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the ProjectLoader unit through the public <see cref="PrintMarkProject"/> API: format detection,
///     the path table, the metadata precedence, output names, strict mode, scope refusal, and the theme layers.
/// </summary>
public class ProjectLoaderTests
{
    /// <summary>
    ///     A theme that draws the image <c>logo.png</c> on every page of the default template.
    /// </summary>
    private const string LogoTheme = "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n";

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

        // Assert: loaded, with the template as a note (never a warning); numbering is on in the model
        Assert.False(project.HasErrors);
        Assert.Equal(["docs/title.txt", "docs/a.md"], project.InputFiles);
        Assert.Equal("Pandoc Title", Scalar(project, "title"));
        Assert.True(project.Model!.NumberHeadings);
        Assert.Contains(project.Diagnostics, d => d is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCodes.PandocKeyIgnored });
        Assert.DoesNotContain(project.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves that a missing Pandoc input file that exists beside the defaults file gets a hint that names the file and
    ///     the two ways to resolve against the defaults file, that no hint is given when the file is nowhere, and that the
    ///     base makes the same project load.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingInputBesideDefaults_MessageHasHint()
    {
        // Arrange: bare names beside the defaults file, run from the working folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/x/definition.yaml", "input-files: [title.txt, nowhere.md]\n");
        Write(scratch, "docs/x/title.txt", "---\ntitle: Beside\n---\n\nText\n");

        // Act
        var plain = Load(scratch, "docs/x/definition.yaml");
        Write(scratch, "docs/x/definition.yaml", "input-files: [title.txt]\n");
        var withKey = Load(scratch, "docs/x/definition.yaml", new ProjectOverrides { DefaultsFileBase = true });

        // Assert: Pandoc semantics are kept, so the file is missing, with the hint for the file that is beside the defaults file
        var hinted = Assert.Single(plain.Diagnostics, d => d.Message.Contains("'title.txt' was not found", StringComparison.Ordinal));
        Assert.Contains("found beside the defaults file as 'docs/x/title.txt'", hinted.Message, StringComparison.Ordinal);
        Assert.Contains("x-printmark: {base: defaults-file}", hinted.Message, StringComparison.Ordinal);
        Assert.Contains("--pandoc-base defaults-file", hinted.Message, StringComparison.Ordinal);
        var plain2 = Assert.Single(plain.Diagnostics, d => d.Message.Contains("'nowhere.md'", StringComparison.Ordinal));
        Assert.DoesNotContain("beside", plain2.Message, StringComparison.Ordinal);

        // Assert: the base found it
        Assert.False(withKey.HasErrors, string.Join("; ", withKey.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["docs/x/title.txt"], withKey.InputFiles);
    }

    private static PrintMarkProject LoadConfined(ScratchDirectory scratch, string project, string root, ProjectOverrides? overrides = null)
    {
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = scratch.Path,
            LinkMode = LinkMode.Within,
            Roots = [root]
        });
        return PrintMarkProject.Load(scope, project, overrides);
    }

    /// <summary>
    ///     Proves that under a confined file scope a Pandoc input file that is not under the working folder's roots but is
    ///     beside the defaults file, inside the roots, gets the same hint as without confinement, not the outside-the-roots
    ///     message, and that the base makes the same project load.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ConfinedScopeInputBesideDefaults_MessageHasHint()
    {
        // Arrange: bare names beside the defaults file, run from the working folder with the roots set to docs
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a/definition.yaml", "input-files: [title.txt]\n");
        Write(scratch, "docs/a/title.txt", "---\ntitle: Beside\n---\n\nText\n");

        // Act
        var plain = LoadConfined(scratch, "docs/a/definition.yaml", "docs");
        var withBase = LoadConfined(scratch, "docs/a/definition.yaml", "docs", new ProjectOverrides { DefaultsFileBase = true });

        // Assert: the hint of the unconfined case, exactly, and nothing about the roots
        var hinted = Assert.Single(plain.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.StartsWith("Input file 'title.txt' was not found. It was found beside the defaults file as 'docs/a/title.txt'", hinted.Message, StringComparison.Ordinal);
        Assert.Contains("--pandoc-base defaults-file", hinted.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("outside the allowed roots", hinted.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, hinted.Code);

        // Assert: the base loads it under the same scope
        Assert.False(withBase.HasErrors, string.Join("; ", withBase.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["docs/a/title.txt"], withBase.InputFiles);
    }

    /// <summary>
    ///     Proves that under a confined file scope a Pandoc input file that is really outside the roots (it exists in the
    ///     working folder, and there is no twin beside the defaults file) keeps the outside-the-roots message and gets
    ///     no hint, and so does a file that is no input file of the defaults file.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ConfinedScopeInputReallyOutside_KeepsOutsideRootsMessage()
    {
        // Arrange: the defaults file is in the roots (docs/a); the input file and the metadata file are outside them
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a/definition.yaml", "input-files: [top.md]\nmetadata-files: [meta.yaml]\n");
        Write(scratch, "top.md", "Outside the roots\n");
        Write(scratch, "meta.yaml", "title: Meta\n");
        Write(scratch, "docs/a/meta.yaml", "title: Beside\n");

        // Act
        var project = LoadConfined(scratch, "docs/a/definition.yaml", "docs");

        // Assert: refused as outside the roots, with no hint
        var top = Assert.Single(project.Diagnostics, d => d.Message.Contains("'top.md'", StringComparison.Ordinal));
        Assert.Contains("cannot be read", top.Message, StringComparison.Ordinal);
        Assert.Contains("outside the allowed roots", top.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("beside the defaults file", top.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(project.Diagnostics, d => d.Message.Contains("beside the defaults file", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that under a confined file scope a Pandoc input file whose twin beside the defaults file is outside the
    ///     roots too keeps the outside-the-roots message and gets no hint, since the base would not help.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ConfinedScopeBesideAlsoOutside_KeepsOutsideRootsMessage()
    {
        // Arrange: the defaults file is read as a host input; the content roots hold docs/b only
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a/definition.yaml", "input-files: [twin.md]\n");
        Write(scratch, "docs/a/twin.md", "Beside, outside the roots\n");
        Write(scratch, "docs/b/other.md", "Inside\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Create(new ScopeOptions
        {
            BaseDirectory = scratch.Path,
            LinkMode = LinkMode.Within,
            Roots = ["docs/b"]
        });

        // Act
        var project = PrintMarkProject.Load(host, content, "docs/a/definition.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        var twin = Assert.Single(project.Diagnostics, d => d.Message.Contains("'twin.md'", StringComparison.Ordinal));
        Assert.Contains("outside the allowed roots", twin.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("beside the defaults file", twin.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the key <c>base: defaults-file</c> makes a defaults file load from a parent working folder, and that
    ///     the host can switch it back to the working folder.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_PandocBaseKey_LoadsFromParentWorkingFolder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/x/definition.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {base: defaults-file}\n");
        Write(scratch, "docs/x/title.txt", "---\ntitle: Beside\n---\n");
        Write(scratch, "docs/x/intro.md", "# Intro\n");

        // Act
        var byKey = Load(scratch, "docs/x/definition.yaml");
        var forcedBack = Load(scratch, "docs/x/definition.yaml", new ProjectOverrides { DefaultsFileBase = false });

        // Assert
        Assert.False(byKey.HasErrors);
        Assert.Equal(["docs/x/title.txt", "docs/x/intro.md"], byKey.InputFiles);
        Assert.Equal("Beside", Scalar(byKey, "title"));
        Assert.True(forcedBack.HasErrors);
        Assert.Contains(forcedBack.Diagnostics, d => d.Message.Contains("'title.txt' was not found", StringComparison.Ordinal));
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
    ///     Proves that the output name can use the constants of the theme: the value is sanitized like any field value,
    ///     the overrides of the project win over the theme file, and a metadata value of the same name is not used.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputNameWithThemeConstant_ExpandsSanitizedAndOverridesWin()
    {
        // Arrange: the theme file gives a hostile constant; one project overrides it; the metadata has a theme map
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/t.yaml", "printmark-theme: 1\nconstants: {rev: \"A/B\", kind: Spec}\n");
        Write(scratch, "p/file.yaml", "printmark: 1\noutput: \"{theme.kind}-{theme.rev}-{title}.pdf\"\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: T}\n");
        Write(scratch, "p/over.yaml", "printmark: 1\noutput: \"{theme.kind}-{theme.rev}-{title}.pdf\"\nfiles: [a.md]\ntheme: [t.yaml]\noverrides: {constants: {rev: Z}}\nmetadata: {title: T, theme: {rev: FROM-META}}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var file = Load(scratch, "p/file.yaml");
        var over = Load(scratch, "p/over.yaml");

        // Assert
        Assert.Empty(file.Diagnostics);
        Assert.Equal("p/Spec-A-B-T.pdf", file.ResolvedOutputPath);
        Assert.Equal("p/Spec-Z-T.pdf", over.ResolvedOutputPath);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(over.Diagnostics).Severity);
    }

    /// <summary>
    ///     Proves that a conditional group in the output name (issue 38) is written with its field value, sanitized, when the
    ///     field is set, and is left out with its literal text (and without a note) when the field is not.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputNameWithConditionalGroup_WritesOrOmitsTheGroup()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/set.yaml", "printmark: 1\noutput: \"{title}{?-r{docrev}}.pdf\"\nfiles: [a.md]\nmetadata: {title: T, docrev: \"B/1\"}\n");
        Write(scratch, "p/unset.yaml", "printmark: 1\noutput: \"{title}{?-r{docrev}}.pdf\"\nfiles: [a.md]\nmetadata: {title: T}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var set = Load(scratch, "p/set.yaml");
        var unset = Load(scratch, "p/unset.yaml");

        // Assert: the literal hyphen is not sanitized away, and the value is
        Assert.Empty(set.Diagnostics);
        Assert.Equal("p/T-rB-1.pdf", set.ResolvedOutputPath);
        Assert.Empty(unset.Diagnostics);
        Assert.Equal("p/T.pdf", unset.ResolvedOutputPath);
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
    ///     Proves that the title falls back to the first heading for the fields of the output.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputWithoutTitle_FallsBackToFirstHeading()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\noutput: \"{title}-{rev|draft}.pdf\"\nfiles: [a.md]\n");
        Write(scratch, "a.md", "# First Heading\n\ntext\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Equal("First Heading-draft.pdf", project.ResolvedOutputPath);
        Assert.Empty(project.Diagnostics);
    }

    /// <summary>
    ///     Proves that a field of the output without a value is an error with or without strict mode (never PM0015, which is
    ///     information or a warning), that the message names the field, the output, and the line of the output in the project
    ///     file, and that no output path is resolved, so nothing can be written (not even a name such as <c>.pdf</c>).
    /// </summary>
    /// <param name="strict">Whether strict mode is on.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProjectLoader_Load_OutputFieldWithoutValue_IsAnErrorAndResolvesNoPath(bool strict)
    {
        // Arrange: the first heading gives the title; 'rev' and 'only' have no value
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{title}-{rev}.pdf\"\n");
        Write(scratch, "only.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{only}.pdf\"\n");
        Write(scratch, "a.md", "# First Heading\n\ntext\n");
        var overrides = new ProjectOverrides { Strict = strict };

        // Act
        var project = Load(scratch, "printmark.yaml", overrides);
        var only = Load(scratch, "only.yaml", overrides);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Null(project.ResolvedOutputPath);
        var error = Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 3), (error.Code, error.Line ?? 0));
        Assert.EndsWith("printmark.yaml", error.Source, StringComparison.Ordinal);
        Assert.Contains("output file name '{title}-{rev}.pdf' needs the field '{rev}', which has no value", error.Message, StringComparison.Ordinal);
        Assert.Contains("also without strict mode", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(project.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.True(only.HasErrors);
        Assert.Null(only.ResolvedOutputPath);
        Assert.Contains("needs the field '{only}'", Assert.Single(only.Diagnostics, d => d.Severity == DiagnosticSeverity.Error).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an undefined theme constant in the output is an error too, and that a default (<c>{x|fallback}</c> or
    ///     <c>{x|}</c>) is a value, so the output resolves with no report.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputWithDefaultsOrUndefinedConstant_DefaultsResolveAndTheConstantIsAnError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "default.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{missing|fallback}.pdf\"\n");
        Write(scratch, "empty.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"doc{missing|}.pdf\"\n");
        Write(scratch, "constant.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"{theme.nothing}.pdf\"\n");
        Write(scratch, "blank.yaml", "printmark: 1\nfiles: [a.md]\noutput: \"out/{missing|}\"\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var withDefault = Load(scratch, "default.yaml", new ProjectOverrides { Strict = true });
        var withEmpty = Load(scratch, "empty.yaml", new ProjectOverrides { Strict = true });
        var constant = Load(scratch, "constant.yaml");
        var blank = Load(scratch, "blank.yaml");

        // Assert
        Assert.False(withDefault.HasErrors);
        Assert.EndsWith("fallback.pdf", withDefault.ResolvedOutputPath, StringComparison.Ordinal);
        Assert.Empty(withDefault.Diagnostics);
        Assert.False(withEmpty.HasErrors);
        Assert.EndsWith("doc.pdf", withEmpty.ResolvedOutputPath, StringComparison.Ordinal);
        Assert.True(constant.HasErrors);
        Assert.Null(constant.ResolvedOutputPath);
        Assert.Contains("needs the theme constant '{theme.nothing}'", Assert.Single(constant.Diagnostics, d => d.Severity == DiagnosticSeverity.Error).Message, StringComparison.Ordinal);
        Assert.True(blank.HasErrors);
        Assert.Null(blank.ResolvedOutputPath);
        Assert.Contains("names no file", Assert.Single(blank.Diagnostics, d => d.Severity == DiagnosticSeverity.Error).Message, StringComparison.Ordinal);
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
        Write(scratch, "lax.yaml", "printmark: 1\nfiles: [a.md]\noutputs: x\nmetadata: {pdf-title: \"{missing}\"}\n");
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
        Assert.Contains(viaOption.Diagnostics, d => d is { Severity: DiagnosticSeverity.Warning, Code: DiagnosticCodes.MissingField });
        Assert.DoesNotContain(viaOption.Diagnostics, d => d is { Severity: DiagnosticSeverity.Error, Code: DiagnosticCodes.MissingField });
    }

    private static (string? Source, int? Line) MissingEdition(PrintMarkProject project)
    {
        var report = project.Diagnostics.First(d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("{edition}", StringComparison.Ordinal));
        return (report.Source, report.Line);
    }

    /// <summary>
    ///     Proves that a key that is set in no file is reported at the project file (the definition of the document, at line
    ///     1) when there is no front matter, whatever the project holds: not at a metadata file, and not at the shared
    ///     <c>metadata</c> key of the project, so that the place does not depend on whether the project has such a key.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldWithMetadataFiles_IsReportedAtTheProjectFileNotTheSharedMetadata()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\ntext\n");
        Write(scratch, "one.yaml", "version: \"1\"\n");
        Write(scratch, "two.yaml", "\n\ntitle: T\npdf-title: \"{edition}\"\n");
        Write(scratch, "files.yaml", "printmark: 1\nfiles: [a.md]\nmetadata-files: [one.yaml, two.yaml]\n");
        Write(scratch, "both.yaml", "printmark: 1\nfiles: [a.md]\nmetadata-files: [one.yaml, two.yaml]\nmetadata:\n  version: \"2\"\n");

        // Act
        var viaFiles = Load(scratch, "files.yaml");
        var viaBoth = Load(scratch, "both.yaml");

        // Assert: the same place with and without a metadata key of the project
        var (fileSource, fileLine) = MissingEdition(viaFiles);
        Assert.EndsWith("files.yaml", fileSource, StringComparison.Ordinal);
        Assert.Equal(1, fileLine);
        var (bothSource, bothLine) = MissingEdition(viaBoth);
        Assert.EndsWith("both.yaml", bothSource, StringComparison.Ordinal);
        Assert.Equal(1, bothLine);
    }

    /// <summary>
    ///     Proves that a missing field names the front matter of the source that holds the metadata when neither the project
    ///     nor a metadata file has any (the project file at line 1 is not the metadata).
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldWithFrontMatter_IsReportedAtTheFrontMatter()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntitle: T\npdf-title: \"{edition}\"\n---\n\n# Intro\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        var (source, line) = MissingEdition(project);
        Assert.EndsWith("a.md", source, StringComparison.Ordinal);
        Assert.Equal(2, line);
    }

    /// <summary>
    ///     Proves that only the front matter of the first input is the place of the metadata of the document: when the
    ///     first of two inputs has none and the second has some, a key that is set in no file is reported at the project
    ///     file (line 1), and not at the later input, with and without a <c>metadata</c> key of the project.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldWithFrontMatterOnlyInALaterInput_IsReportedAtTheProjectFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n");
        Write(scratch, "b.md", "---\ntitle: T\npdf-title: \"{edition}\"\n---\n\n# More\n");
        Write(scratch, "plain.yaml", "printmark: 1\nfiles: [a.md, b.md]\n");
        Write(scratch, "block.yaml", "printmark: 1\nfiles: [a.md, b.md]\nmetadata:\n  version: \"1\"\n");

        // Act
        var plain = Load(scratch, "plain.yaml");
        var block = Load(scratch, "block.yaml");

        // Assert
        Assert.Equal(1, MissingEdition(plain).Line);
        Assert.EndsWith("plain.yaml", MissingEdition(plain).Source, StringComparison.Ordinal);
        Assert.Equal(1, MissingEdition(block).Line);
        Assert.EndsWith("block.yaml", MissingEdition(block).Source, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a key that exists keeps its own file and line when the levels are layered, so that a field below it
    ///     names the level that really holds the key, not the project: a list of authors of a front matter, with a project
    ///     that has its own metadata, and a key that <c>--meta</c> set.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldBelowAnExistingKey_IsReportedAtTheLevelThatHoldsTheKey()
    {
        // Arrange: the list of authors is in the front matter (line 4); the project has metadata of its own (line 3)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntitle: T\nauthor:\n  - name: Ann\n---\n\n# Intro\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata:\n  pdf-title: \"{edition} {author.0.email}\"\n  keywords: [a]\n");
        Write(scratch, "meta.yaml", "printmark: 1\nfiles: [a.md]\nmetadata:\n  pdf-title: \"{approver.0.email}\"\n");
        var overrides = new ProjectOverrides { Meta = new Dictionary<string, string> { ["approver.0.name"] = "Bob" } };

        // Act
        var project = Load(scratch, "printmark.yaml");
        var viaOption = Load(scratch, "meta.yaml", overrides);

        // Assert: 'edition' is set in no file, so it is at the document's own metadata source (the front matter, a.md line 2),
        // not at the shared project metadata (line 3); 'author.0.email' sits below the author of the front matter
        var edition = project.Diagnostics.First(d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("{edition}", StringComparison.Ordinal));
        Assert.EndsWith("a.md", edition.Source, StringComparison.Ordinal);
        Assert.Equal(2, edition.Line);
        var email = project.Diagnostics.First(d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("{author.0.email}", StringComparison.Ordinal));
        Assert.EndsWith("a.md", email.Source, StringComparison.Ordinal);
        Assert.Equal(4, email.Line);
        var approver = viaOption.Diagnostics.First(d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("{approver.0.email}", StringComparison.Ordinal));
        Assert.Equal(("--meta", (int?)null), (approver.Source, approver.Line));
    }

    /// <summary>
    ///     Proves that metadata that only the command line gave (<c>--meta</c>, and <c>--author</c> with it) is named by the
    ///     option, with no line.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldWithOnlyCommandLineMetadata_IsReportedAtTheOption()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\ntext\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var meta = new ProjectOverrides { Meta = new Dictionary<string, string> { ["pdf-title"] = "{edition}" } };
        var author = new ProjectOverrides { Author = "Ann", Meta = new Dictionary<string, string> { ["pdf-title"] = "{edition}" } };

        // Act
        var viaMeta = Load(scratch, "printmark.yaml", meta);
        var viaAuthor = Load(scratch, "printmark.yaml", author);

        // Assert
        Assert.Equal(("--meta", (int?)null), MissingEdition(viaMeta));
        Assert.Equal(("--meta", (int?)null), MissingEdition(viaAuthor));
    }

    /// <summary>
    ///     Proves that a key that is set in no file is reported at the defaults file (the definition of the document, at line
    ///     1) for a plain Pandoc defaults file, for a frame that has no metadata, and for a frame that has its own
    ///     <c>metadata</c> key: never at the <c>metadata</c> key, so the place does not depend on whether the file has one.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldInFramedPandocDefaults_IsReportedAtTheDefinitionFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\ntext\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\n");
        Write(scratch, "plain.yaml", "input-files: [a.md]\n\nmetadata:\n  pdf-title: \"{edition}\"\n");
        Write(scratch, "frame.yaml", "input-files: [a.md]\nmetadata:\n  pdf-title: \"{edition}\"\nx-printmark:\n  theme: [t.yaml]\n");
        Write(scratch, "both.yaml", "input-files: [a.md]\nmetadata:\n  pdf-title: \"{edition}\"\nx-printmark:\n  theme: [t.yaml]\n  metadata:\n    version: \"1\"\n");

        // Act
        var plain = Load(scratch, "plain.yaml");
        var frame = Load(scratch, "frame.yaml");
        var both = Load(scratch, "both.yaml");

        // Assert
        Assert.Equal(("plain.yaml", 1), (Path.GetFileName(MissingEdition(plain).Source), MissingEdition(plain).Line));
        Assert.Equal(("frame.yaml", 1), (Path.GetFileName(MissingEdition(frame).Source), MissingEdition(frame).Line));
        Assert.Equal(("both.yaml", 1), (Path.GetFileName(MissingEdition(both).Source), MissingEdition(both).Line));
    }

    /// <summary>
    ///     Proves that a frame that points at a native project (<c>x-printmark: {project: ...}</c>) is reported, for a key
    ///     that is set in no file, at that project file (the model's definition of the document, at line 1), and not at the
    ///     <c>metadata</c> key of the defaults file.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MissingFieldInFrameThatNamesAProject_IsReportedAtTheDefinitionFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\ntext\n");
        Write(scratch, "native.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(scratch, "d.yaml", "input-files: [a.md]\nmetadata:\n  pdf-title: \"{edition}\"\nx-printmark:\n  project: native.yaml\n");

        // Act
        var project = Load(scratch, "d.yaml");

        // Assert
        var (source, line) = MissingEdition(project);
        Assert.EndsWith("native.yaml", source, StringComparison.Ordinal);
        Assert.Equal(1, line);
    }

    /// <summary>
    ///     The project of the metadata index tests: three revisions, a list of keywords, a map, and a text.
    /// </summary>
    private const string IndexProject = """
        printmark: 1
        files: [a.md]
        metadata:
          title: Report
          co: {name: Acme}
          keywords: [alpha, beta]
          revisions:
            - {version: "1", date: d1}
            - {version: "2", date: d2}
            - {version: "3", date: d3}
        """;

    private static ProjectOverrides MetaOf(params (string Key, string Value)[] entries) =>
        new() { Meta = entries.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal) };

    /// <summary>
    ///     Proves that a metadata override with an index within an existing list sets that item (a field of an item of
    ///     maps, and an item of a list of texts) and no other, without a diagnostic.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_SetsAnItemOfAnExistingList()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject);
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml", MetaOf(("revisions.1.version", "2.5"), ("keywords.0", "first")));

        // Assert: only the addressed items changed, with nothing reported
        Assert.Empty(project.Diagnostics);
        Assert.Equal("2.5", Scalar(project, "revisions.1.version"));
        Assert.Equal("d2", Scalar(project, "revisions.1.date"));
        Assert.Equal("1", Scalar(project, "revisions.0.version"));
        Assert.Equal("3", Scalar(project, "revisions.2.version"));
        Assert.Equal("first", Scalar(project, "keywords.0"));
        Assert.Equal("beta", Scalar(project, "keywords.1"));
        Assert.Equal(3, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves that a metadata override whose index equals the length of a list appends an item whose fields later
    ///     entries fill, and that the items before it stay, without a diagnostic.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_AppendsAnItemAtTheLengthOfTheList()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject);
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml", MetaOf(("revisions.3.version", "4"), ("revisions.3.date", "d4"), ("keywords.2", "gamma")));

        // Assert: appended with nothing reported, and the earlier items stay
        Assert.Empty(project.Diagnostics);
        Assert.Equal("4", Scalar(project, "revisions.3.version"));
        Assert.Equal("d4", Scalar(project, "revisions.3.date"));
        Assert.Equal("gamma", Scalar(project, "keywords.2"));
        Assert.Equal("3", Scalar(project, "revisions.2.version"));
        Assert.Equal(4, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves that a metadata override with index 0 for a key that the metadata does not have creates a list with one
    ///     item, without a diagnostic.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_IndexZeroOfAbsentKey_CreatesAList()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject);
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml", MetaOf(("approver.0.name", "Sam Reed")));

        // Assert: a list of one item, with nothing reported
        Assert.Empty(project.Diagnostics);
        Assert.Equal("Sam Reed", Scalar(project, "approver.0.name"));
        Assert.Single(Assert.IsType<MetaList>(project.Metadata.Entries["approver"]).Items);
    }

    /// <summary>
    ///     Proves that an index that cannot be applied is a PM0037 warning that names the path and the reason and carries
    ///     the project file as its source, that the override is ignored and the list, map and text it addressed are exactly
    ///     as they were, and that the entries around it still apply.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_IndexThatCannotApply_WarnsAndIgnores()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject);
        Write(scratch, "a.md", "x\n");

        // Act: past the end, into a text, a number on a map without that key, a nonzero index with no key, a word on a list, and valid entries
        var project = Load(scratch, "printmark.yaml", MetaOf(
            ("subject", "Before"),
            ("revisions.5.version", "x"),
            ("title.0", "x"),
            ("co.0", "x"),
            ("approver.2.name", "x"),
            ("keywords.first", "x"),
            ("revisions.0.version", "1.1")));

        // Assert: one warning for each refused entry, with its path, its reason, and the project as source
        var warnings = project.Diagnostics.Where(d => d.Code == DiagnosticCodes.MetaOverrideIgnored).ToList();
        Assert.Equal(5, warnings.Count);
        Assert.All(warnings, w => Assert.Equal((DiagnosticSeverity.Warning, "printmark.yaml"), (w.Severity, w.Source)));
        Assert.Equal(5, project.Diagnostics.Count);
        Assert.False(project.HasErrors);
        Assert.Contains("'revisions.5.version' was ignored: index 5 is past the end of the list 'revisions' (it has 3 items; use 0 to 3, where 3 appends an item)", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("'title.0' was ignored: 'title' holds a text, not a list, so it has no index 0", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("'co.0' was ignored: 'co' is a map with no key '0'", warnings[2].Message, StringComparison.Ordinal);
        Assert.Contains("'approver.2.name' was ignored: 'approver' does not exist, so only index 0 can create the list", warnings[3].Message, StringComparison.Ordinal);
        Assert.Contains("'keywords.first' was ignored: 'keywords' is a list and 'first' is not a list index", warnings[4].Message, StringComparison.Ordinal);
        Assert.All(warnings, w => Assert.EndsWith("The metadata is unchanged.", w.Message, StringComparison.Ordinal));

        // Assert: nothing was replaced or created, and the valid entries around the refused ones applied
        Assert.Equal(["alpha", "beta"], Assert.IsType<MetaList>(project.Metadata.Entries["keywords"]).Items.Select(item => ((MetaScalar)item).Text));
        Assert.Equal(3, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
        Assert.Equal("Report", Scalar(project, "title"));
        Assert.Equal(["name"], Assert.IsType<MetaMap>(project.Metadata.Entries["co"]).Entries.Keys);
        Assert.False(project.Metadata.Entries.ContainsKey("approver"));
        Assert.Equal("Before", Scalar(project, "subject"));
        Assert.Equal("1.1", Scalar(project, "revisions.0.version"));
    }

    /// <summary>
    ///     Proves that a numeric segment that names a key of a map that the project holds is just that map key (it is set
    ///     without a diagnostic), while a numeric segment for a key the map lacks is a PM0037 warning and creates nothing.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_NumericKeyOfExistingMap_IsSetAndMissingOneIsRefused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject.Replace("co: {name: Acme}", "versions: {1: {name: One}, 2: Two}", StringComparison.Ordinal));
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml", MetaOf(
            ("versions.1.name", "Uno"),
            ("versions.2", "Dos"),
            ("versions.3.name", "Tres")));

        // Assert: the existing numeric keys are set as map keys, and the missing one is refused and not created
        var warning = Assert.Single(project.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MetaOverrideIgnored), (warning.Severity, warning.Code));
        Assert.Contains("'versions.3.name' was ignored: 'versions' is a map with no key '3'", warning.Message, StringComparison.Ordinal);
        Assert.Equal("Uno", Scalar(project, "versions.1.name"));
        Assert.Equal("Dos", Scalar(project, "versions.2"));
        var versions = Assert.IsType<MetaMap>(project.Metadata.Entries["versions"]);
        Assert.Equal(["1", "2"], versions.Entries.Keys);
    }

    /// <summary>
    ///     Proves that the overrides apply in the order of the dictionary: an index that is one past the end only because
    ///     an earlier entry appended an item is accepted, and the same entries in the other order refuse the first.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_OrderOfTheEntries_DecidesWhetherAnIndexIsReached()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", IndexProject);
        Write(scratch, "a.md", "x\n");

        // Act: item 3 before item 4, and item 4 before item 3
        var inOrder = Load(scratch, "printmark.yaml", MetaOf(("revisions.3.version", "4"), ("revisions.4.version", "5")));
        var reversed = Load(scratch, "printmark.yaml", MetaOf(("revisions.4.version", "5"), ("revisions.3.version", "4")));

        // Assert
        Assert.Empty(inOrder.Diagnostics);
        Assert.Equal("5", Scalar(inOrder, "revisions.4.version"));
        var refused = Assert.Single(reversed.Diagnostics);
        Assert.Equal(DiagnosticCodes.MetaOverrideIgnored, refused.Code);
        Assert.Contains("'revisions.4.version'", refused.Message, StringComparison.Ordinal);
        Assert.Equal(4, Assert.IsType<MetaList>(reversed.Metadata.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves that in strict mode (from the overrides or from the project file) the PM0037 warning is an error, and
    ///     that the override is still ignored.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MetaIndexOverrides_Strict_IsAnError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "lax.yaml", IndexProject);
        Write(scratch, "strict.yaml", IndexProject.Replace("files: [a.md]", "files: [a.md]\nstrict: true", StringComparison.Ordinal));
        Write(scratch, "a.md", "x\n");
        var override5 = MetaOf(("revisions.5.version", "x"));

        // Act
        var lax = Load(scratch, "lax.yaml", override5);
        var viaOption = Load(scratch, "lax.yaml", new ProjectOverrides { Strict = true, Meta = override5.Meta });
        var viaFile = Load(scratch, "strict.yaml", override5);

        // Assert
        Assert.False(lax.HasErrors);
        foreach (var project in new[] { viaOption, viaFile })
        {
            Assert.True(project.HasErrors);
            var error = Assert.Single(project.Diagnostics);
            Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.MetaOverrideIgnored), (error.Severity, error.Code));
            Assert.Equal(3, Assert.IsType<MetaList>(project.Metadata.Entries["revisions"]).Items.Count);
        }
    }

    /// <summary>
    ///     Proves that a list of Markdown files, which has no project file, reports the same warning without a source (a
    ///     diagnostic never has an empty source), makes it an error in strict mode, applies the index rules, and reports a
    ///     malformed key as an error without a source instead of failing.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_MetaIndexOverrides_WarnsWithoutSource()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "---\ntitle: Front\nkeywords: [alpha]\n---\nx\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var lax = PrintMarkProject.LoadFiles(scope, ["a.md"], MetaOf(("keywords.1", "beta"), ("keywords.4", "x"), ("approver.0.name", "Sam Reed")), TestContext.Current.CancellationToken);
        var strict = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true, Meta = MetaOf(("title.0", "x")).Meta }, TestContext.Current.CancellationToken);
        var malformed = PrintMarkProject.LoadFiles(scope, ["a.md"], MetaOf(("a..b", "x")), TestContext.Current.CancellationToken);

        // Assert: the warning has no source, the valid entries applied, and the refused one changed nothing
        var warning = Assert.Single(lax.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.MetaOverrideIgnored, (string?)null), (warning.Severity, warning.Code, warning.Source));
        Assert.Contains("'keywords.4' was ignored: index 4 is past the end of the list 'keywords' (it has 2 items", warning.Message, StringComparison.Ordinal);
        Assert.False(lax.HasErrors);
        Assert.Equal("beta", Scalar(lax, "keywords.1"));
        Assert.Equal("Sam Reed", Scalar(lax, "approver.0.name"));
        Assert.Equal(2, Assert.IsType<MetaList>(lax.Metadata.Entries["keywords"]).Items.Count);

        // Assert: strict makes it an error, and a malformed key is a PM0012 error without a source, not an exception
        Assert.True(strict.HasErrors);
        var strictError = Assert.Single(strict.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.MetaOverrideIgnored, (string?)null), (strictError.Severity, strictError.Code, strictError.Source));
        var bad = Assert.Single(malformed.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, (string?)null), (bad.Severity, bad.Code, bad.Source));
        Assert.Contains("'a..b'", bad.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a list of Markdown files, which has no project file, reports the problems of the list as a whole
    ///     (a file listed twice, a pattern that matches nothing, a language that is not a language tag)
    ///     with no source, as a diagnostic never has an empty source, instead of failing, and that strict mode makes the
    ///     warning an error.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_ProblemsOfTheList_AreReportedWithoutSource()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var repeated = PrintMarkProject.LoadFiles(scope, ["a.md", "./a.md"], null, TestContext.Current.CancellationToken);
        var emptyPattern = PrintMarkProject.LoadFiles(scope, ["a.md", "none/*.md"], null, TestContext.Current.CancellationToken);
        var emptyPatternStrict = PrintMarkProject.LoadFiles(scope, ["a.md", "none/*.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);
        var badLanguage = PrintMarkProject.LoadFiles(scope, ["a.md"], MetaOf(("language", "not a tag")), TestContext.Current.CancellationToken);

        // Assert: a file listed twice is a PM0012 error with no source
        var repeat = Assert.Single(repeated.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, (string?)null), (repeat.Severity, repeat.Code, repeat.Source));
        Assert.Contains("is listed more than once", repeat.Message, StringComparison.Ordinal);
        Assert.True(repeated.HasErrors);

        // Assert: a pattern that matches nothing is one PM0012 warning with no source, and an error in strict mode
        var warning = Assert.Single(emptyPattern.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, (string?)null), (warning.Severity, warning.Code, warning.Source));
        Assert.Contains("'none/*.md'", warning.Message, StringComparison.Ordinal);
        Assert.False(emptyPattern.HasErrors);
        var strictError = Assert.Single(emptyPatternStrict.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, (string?)null), (strictError.Severity, strictError.Code, strictError.Source));

        // Assert: a language that is not a language tag is an error with no source
        var language = Assert.Single(badLanguage.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, (string?)null), (language.Severity, language.Code, language.Source));
        Assert.Contains("'not a tag' is not a language tag", language.Message, StringComparison.Ordinal);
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
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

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
        Assert.Equal(["printmark.yaml", "t.yaml", "data/r.csv", "extra/a.md"], project.Attachments.Select(file => file.Name));
        Assert.Equal("Copy", project.Attachments[3].Description);
        Assert.Equal("text/csv", project.Attachments[2].MediaType);
        Assert.Equal(DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Supplement, project.Attachments[2].Relationship);
        Assert.Equal(DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Source, project.Attachments[3].Relationship);
        Assert.Contains(duplicate.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'same' is used more than once", StringComparison.Ordinal));
        Assert.Contains(missing.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("nothing.bin", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves bug B3: a pattern that matches no file is reported once, as a single warning that names the pattern and
    ///     the part, not once by the file scope and once more by the loader.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_PatternMatchingNothing_ReportsExactlyOneWarning()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [\"none/*.md\", here.md]\n");
        Write(scratch, "here.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert: one PM0012 in total, a warning that names the pattern and the part
        var problem = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains("'none/*.md'", problem.Message, StringComparison.Ordinal);
        Assert.Contains("'body'", problem.Message, StringComparison.Ordinal);
        Assert.False(project.HasErrors);
    }

    /// <summary>
    ///     Proves bug B3 for a project whose only pattern matches nothing: the pattern is reported once, plus the one error
    ///     that the project has no input files.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OnlyPatternMatchesNothing_ReportsPatternOnceAndNoInputs()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [\"none/*.md\"]\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        Assert.Single(project.Diagnostics, d => d.Message.Contains("'none/*.md'", StringComparison.Ordinal));
        Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("no input files", StringComparison.Ordinal));
        Assert.True(project.HasErrors);
    }

    /// <summary>
    ///     Proves bug B4: the names of the embedded files are relative to the folder of the project file, so the same project
    ///     compiled from two working folders gives the same names and bytes.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_AttachmentNames_DoNotDependOnWorkingFolder()
    {
        // Arrange: the same project loaded through scopes with two different base folders
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "w/p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nattachments:\n  project-files: true\n  files: [data/r.csv, ../outside.txt]\n");
        Write(scratch, "w/p/a.md", "x\n");
        Write(scratch, "w/p/t.yaml", "printmark-theme: 1\n");
        Write(scratch, "w/p/data/r.csv", "a,b\n");
        Write(scratch, "w/outside.txt", "o\n");

        // Act
        using var wide = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Trusted(Path.Join(scratch.Path, "w"));
        var fromWide = PrintMarkProject.Load(wide, "w/p/printmark.yaml", null, TestContext.Current.CancellationToken);
        var fromNarrow = PrintMarkProject.Load(narrow, "p/printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: names relative to the project folder; a file outside it keeps only its file name
        var expected = new[] { "printmark.yaml", "t.yaml", "data/r.csv", "outside.txt" };
        Assert.Equal(expected, fromWide.Attachments.Select(file => file.Name));
        Assert.Equal(expected, fromNarrow.Attachments.Select(file => file.Name));
    }

    /// <summary>
    ///     Proves the rest of bug B4: an extra file that is reached through <c>..</c> gets the same name whatever the base
    ///     folder of the build is, also when the path leaves the project folder and comes back into it, and when the base
    ///     folder is the project folder itself (where the path begins with <c>..</c>).
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_AttachmentReachedThroughParentFolder_NameDoesNotDependOnWorkingFolder()
    {
        // Arrange: a project in w/p that attaches a file beside it, and one that leaves the folder and comes back below it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "w/p/printmark.yaml", "printmark: 1\nfiles: [a.md]\nattachments:\n  files: [../other/n.txt, ../p/sub/back.txt, sub/../deep.txt]\n");
        Write(scratch, "w/p/a.md", "x\n");
        Write(scratch, "w/other/n.txt", "n\n");
        Write(scratch, "w/p/sub/back.txt", "b\n");
        Write(scratch, "w/p/deep.txt", "d\n");

        // Act: the same project from the scratch folder, from w, and from the project folder itself
        using var wide = Scope.Trusted(scratch.Path);
        using var middle = Scope.Trusted(Path.Join(scratch.Path, "w"));
        using var inside = Scope.Trusted(Path.Join(scratch.Path, "w", "p"));
        var fromWide = PrintMarkProject.Load(wide, "w/p/printmark.yaml", null, TestContext.Current.CancellationToken);
        var fromMiddle = PrintMarkProject.Load(middle, "p/printmark.yaml", null, TestContext.Current.CancellationToken);
        var fromInside = PrintMarkProject.Load(inside, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: below the project folder by the path below it, anything else by its file name
        var expected = new[] { "n.txt", "sub/back.txt", "deep.txt" };
        Assert.Equal(expected, fromWide.Attachments.Select(file => file.Name));
        Assert.Equal(expected, fromMiddle.Attachments.Select(file => file.Name));
        Assert.Equal(expected, fromInside.Attachments.Select(file => file.Name));
    }

    /// <summary>
    ///     Proves that an attachment name written in the project is used as written, with forward slashes.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ExplicitAttachmentName_IsUsedAsWritten()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [{path: a.md, name: 'docs\\a copy.md'}]}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml");

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal("docs/a copy.md", Assert.Single(project.Attachments).Name);
    }

    /// <summary>
    ///     Proves that strict mode (from the command line) does not fail on the Pandoc-only keys of a definition written for
    ///     Pandoc (the template and the filters stay Info, so the definition of the issue builds strictly), while it still
    ///     makes the warning for a key that no Pandoc schema has an error.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_Strict_PandocOnlyTemplateAndFilters_StayInfoAndUnknownKeyBecomesError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "defaults.yaml", "input-files: [a.md]\ntemplate: document_template.html\ntable-of-contents: true\ntoc-depth: 3\nnumber-sections: true\nfilters: [x.lua]\npdf-engine-opts: [--shell-escape]\nlist-of-figures: true\nsyntax-highlighting: kate\n");
        Write(scratch, "unknown.yaml", "input-files: [a.md]\ntemplate: t.html\nmystery: 1\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var lax = Load(scratch, "defaults.yaml");
        var strict = Load(scratch, "defaults.yaml", new ProjectOverrides { Strict = true });
        var unknownStrict = Load(scratch, "unknown.yaml", new ProjectOverrides { Strict = true });

        // Assert: nothing but notes, in both modes, so a strict load has no error
        Assert.False(lax.HasErrors);
        Assert.False(strict.HasErrors);
        Assert.Equal(5, strict.Diagnostics.Count(d => d is { Code: DiagnosticCodes.PandocKeyIgnored, Severity: DiagnosticSeverity.Info }));
        Assert.DoesNotContain(strict.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.True(unknownStrict.HasErrors);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(unknownStrict.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
    }

    /// <summary>
    ///     Proves bug B4 for plain files: the names of the embedded sources are relative to the common folder of the inputs,
    ///     so the same sources compiled through scopes with different base folders embed the same names and the PDF files
    ///     have the same bytes.
    /// </summary>
    [Fact]
    public void ProjectLoader_CompilePlainFiles_AttachedSourceNames_DoNotDependOnWorkingFolder()
    {
        // Arrange: the same two sources below two different base folders
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "w/docs/a.md", "# Alpha\n");
        Write(scratch, "w/docs/sub/b.md", "# Beta\n");
        var compiler = new PrintMarkCompiler(new CompileOptions { AttachSources = true, CreationDate = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero), CompressStreams = false });

        // Act
        using var wide = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Trusted(Path.Join(scratch.Path, "w"));
        var fromWide = compiler.Compile(PrintMarkProject.LoadFiles(wide, ["w/docs/a.md", "w/docs/sub/b.md"], null, TestContext.Current.CancellationToken), out _);
        var fromNarrow = compiler.Compile(PrintMarkProject.LoadFiles(narrow, ["docs/a.md", "docs/sub/b.md"], null, TestContext.Current.CancellationToken), out _);

        // Assert: identical bytes, and the names are relative to the folder the inputs share
        Assert.Equal(fromWide, fromNarrow);
        using var pdf = PdfReadback.Open(fromWide);
        Assert.Equal(["a.md", "sub/b.md"], pdf.Document.EmbeddedFiles.Select(file => file.Name));
    }

    /// <summary>
    ///     Proves bug B4 for a project file: compiling the same project from two base folders gives identical bytes and the
    ///     same attachment names (the sources are relative to the project folder).
    /// </summary>
    [Fact]
    public void ProjectLoader_CompileProject_AttachmentsAndSources_GiveIdenticalBytesFromTwoWorkingFolders()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "w/p/printmark.yaml", "printmark: 1\nfiles: [a.md, ch/b.md]\nmetadata: {title: P, date: 2026-11-30}\nattachments:\n  sources: true\n  project-files: true\n  files: [data/r.csv]\n");
        Write(scratch, "w/p/a.md", "# Alpha\n");
        Write(scratch, "w/p/ch/b.md", "# Beta\n");
        Write(scratch, "w/p/data/r.csv", "a,b\n");
        var compiler = new PrintMarkCompiler(new CompileOptions { CompressStreams = false });

        // Act
        using var wide = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Trusted(Path.Join(scratch.Path, "w", "p"));
        var fromWide = compiler.Compile(PrintMarkProject.Load(wide, "w/p/printmark.yaml", null, TestContext.Current.CancellationToken), out _);
        var fromNarrow = compiler.Compile(PrintMarkProject.Load(narrow, "printmark.yaml", null, TestContext.Current.CancellationToken), out _);

        // Assert
        Assert.Equal(fromWide, fromNarrow);
        using var pdf = PdfReadback.Open(fromWide);
        Assert.Equal(["a.md", "ch/b.md", "data/r.csv", "printmark.yaml"], pdf.Document.EmbeddedFiles.Select(file => file.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves finding ProjectLoader#1: a file that is listed twice under different spellings (a dot segment, a parent
    ///     segment) is the same file and is reported once, in every platform.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SameFileUnderOtherSpellings_IsReportedAsRepeated()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md, ./a.md, sub/../a.md, b.md]\n");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "b.md", "y\n");
        Directory.CreateDirectory(Path.Join(scratch.Path, "sub"));

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert: two repeats are reported and each file is read once
        Assert.Equal(2, project.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("listed more than once", StringComparison.Ordinal)));
        Assert.Equal(["a.md", "b.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves finding ProjectLoader#1 for the case rules of the platform: two spellings that differ only in case are
    ///     one file on a case-insensitive file system (reported) and two names on a case-sensitive one (the second is a
    ///     missing file, not a repeat).
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SpellingsDifferingInCase_FollowTheCaseRulesOfThePlatform()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md, A.MD]\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert
        var caseInsensitive = PathIdentity.Comparer.Equals("a", "A");
        Assert.Equal(caseInsensitive, project.Diagnostics.Any(d => d.Message.Contains("listed more than once", StringComparison.Ordinal)));
        Assert.Equal(!caseInsensitive, project.Diagnostics.Any(d => d.Message.Contains("not found", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves finding ProjectLoader#1 for aliases: a hard link to an input file is the same file and is reported as
    ///     repeated, and an output that is a hard link to an input is refused (skipped where the machine cannot create
    ///     hard links).
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_HardLinkToAnInput_IsTheSameFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        if (!scratch.CanCreateLink(LinkKind.HardLink, out var reason))
        {
            Assert.Skip(reason);
        }

        Assert.True(scratch.TryCreateLink(LinkKind.HardLink, "alias.md", "a.md", out _, out reason), reason);
        Assert.True(scratch.TryCreateLink(LinkKind.HardLink, "out.pdf", "a.md", out _, out reason), reason);
        Write(scratch, "twice.yaml", "printmark: 1\nfiles: [a.md, alias.md]\n");
        Write(scratch, "out.yaml", "printmark: 1\noutput: out.pdf\nfiles: [a.md]\n");
        using var scope = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Follow, AllowHardLinks = true });

        // Act
        var twice = PrintMarkProject.Load(scope, "twice.yaml", null, TestContext.Current.CancellationToken);
        var output = PrintMarkProject.Load(scope, "out.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(twice.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("listed more than once", StringComparison.Ordinal));
        Assert.Equal(["a.md"], twice.InputFiles);
        Assert.Contains(output.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("also an input file", StringComparison.Ordinal));
        Assert.Null(output.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves finding ProjectLoader#2: a project file that cannot be used still reports its diagnostics with the strict
    ///     mode that it asked for (in the file or on the command line): the warnings are errors, as for a usable project.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_MalformedStrictProject_AppliesStrictToItsDiagnostics()
    {
        // Arrange: an unknown key (a warning) and a missing content (an error), with strict in the file and without it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\noutputs: x.pdf\n");
        Write(scratch, "lax.yaml", "printmark: 1\noutputs: x.pdf\n");

        // Act
        var strict = Load(scratch, "strict.yaml");
        var lax = Load(scratch, "lax.yaml");
        var viaOption = Load(scratch, "lax.yaml", new ProjectOverrides { Strict = true });

        // Assert
        Assert.True(strict.HasErrors);
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.DoesNotContain(strict.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains(lax.Diagnostics, d => d is { Code: DiagnosticCodes.UnknownKey, Severity: DiagnosticSeverity.Warning });
        Assert.DoesNotContain(viaOption.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning);
        Assert.True(strict.Spec.Strict);
        Assert.True(viaOption.Spec.Strict);
        Assert.False(lax.Spec.Strict);
    }

    /// <summary>
    ///     Proves bug B8: the font and image paths of the <c>overrides</c> of a project are resolved like those of a theme
    ///     file: against the project folder first, then the resource path, and a field path keeps the project folder.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OverridesFontAndImagePaths_AreResolvedAgainstProjectFolderAndResourcePath()
    {
        // Arrange: the project is in p; the font and the first image are in p, the second image only in the resource folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string Yaml = """
            printmark: 1
            files: [a.md]
            resource-path: [res]
            overrides:
              fonts:
                Mine: {regular: fonts/mine.ttf}
              page-templates:
                cover:
                  layers:
                    - {id: logo, kind: image, src: brand/logo.png}
                    - {id: shared, kind: image, src: only-in-res.png}
                    - {id: hero, kind: image, src: "pics/{part.hero}.png"}
            """;
        Write(scratch, "p/printmark.yaml", Yaml);
        Write(scratch, "p/a.md", "x\n");
        Write(scratch, "p/fonts/mine.ttf", "font");
        Write(scratch, "p/brand/logo.png", "png");
        Write(scratch, "p/res/only-in-res.png", "png");
        Write(scratch, "p/pics/keep.txt", "x");

        // Act
        var project = Load(scratch, "p/printmark.yaml");

        // Assert: read from the merged tree of the project
        var tree = project.ThemeTree!;
        Assert.Equal("p/fonts/mine.ttf", NodeText(tree, "fonts", "Mine", "regular"));
        var layers = Assert.IsType<YamlSequence>(NodeOf(tree, "page-templates", "cover", "layers")).Items;
        Assert.Equal("p/brand/logo.png", NodeText(layers[0], "src"));
        Assert.Equal("p/res/only-in-res.png", NodeText(layers[1], "src"));
        Assert.Equal("p/pics/{part.hero}.png", NodeText(layers[2], "src"));
    }

    /// <summary>
    ///     Proves the place of the theme sources of the overrides in the theme precedence: above the theme files of the
    ///     project and of the overrides (in list order), and below the <c>overrides</c> of the project file.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ThemeSources_LayerAfterThemeFilesAndBelowTheProjectOverrides()
    {
        // Arrange: widows is set by the project theme, the theme file of the overrides, two sources, and the overrides key
        // of the project; orphans by the files and the sources only; kerning by a source and the overrides key
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t1.yaml]\noverrides:\n  typography: {kerning: false}\n");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "t1.yaml", "printmark-theme: 1\ntypography: {widows: 1, orphans: 1, justify: true}\n");
        Write(scratch, "t2.yaml", "printmark-theme: 1\ntypography: {widows: 2, orphans: 2}\n");
        var overrides = new ProjectOverrides
        {
            ThemeFiles = ["t2.yaml"],
            Themes =
            [
                new ThemeSource("first", "printmark-theme: 1\ntypography: {widows: 3, orphans: 3, kerning: true}\n"),
                new ThemeSource("second", "printmark-theme: 1\ntypography: {widows: 4}\n")
            ]
        };

        // Act
        var project = Load(scratch, "printmark.yaml", overrides);

        // Assert: the later source wins, the key that only a file and an earlier source set is the earlier source's, a key
        // that no source touches comes from the files, and the overrides key of the project file beats a source
        Assert.Empty(project.Diagnostics);
        Assert.Equal("4", NodeText(project.ThemeTree, "typography", "widows"));
        Assert.Equal("3", NodeText(project.ThemeTree, "typography", "orphans"));
        Assert.Equal("true", NodeText(project.ThemeTree, "typography", "justify"));
        Assert.Equal("false", NodeText(project.ThemeTree, "typography", "kerning"));
        Assert.Equal(4, project.Spec.Theme.Typography.Widows);
        Assert.False(project.Spec.Theme.Typography.Kerning);
    }

    /// <summary>
    ///     Proves that a theme source that cannot be used is an error of the load (so the project cannot be compiled), that it
    ///     names the source, and that the other sources still apply.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ThemeSources_InvalidTheme_IsALoadError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(scratch, "a.md", "x\n");
        var overrides = new ProjectOverrides
        {
            Themes =
            [
                new ThemeSource("bad-theme", "no header: 1\n"),
                new ThemeSource("empty-theme", string.Empty),
                new ThemeSource("good-theme", "printmark-theme: 1\ntypography: {widows: 3, nonsense: 1}\n")
            ]
        };

        // Act
        var project = Load(scratch, "printmark.yaml", overrides);

        // Assert: two PM0012 errors, a warning for the key, and the good theme still applied
        Assert.True(project.HasErrors);
        Assert.Equal(["bad-theme", "empty-theme"], project.Diagnostics.Where(d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Severity == DiagnosticSeverity.Error).Select(d => d.Source));
        Assert.Contains(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Source == "good-theme");
        Assert.Equal("3", NodeText(project.ThemeTree, "typography", "widows"));
        Assert.Throws<InvalidOperationException>(() => new PrintMarkCompiler().Compile(project, out _));

        // Assert: strict mode turns the warning of the source into an error as well
        var strict = Load(scratch, "printmark.yaml", new ProjectOverrides { Strict = true, Themes = [overrides.Themes[2]] });
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a plain list of files takes the theme sources of the overrides too, and that their fonts are read
    ///     from the base folder through the scope while the project is loaded.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_ThemeSources_AreApplied()
    {
        // Arrange: a font in the folder "assets"
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        Directory.CreateDirectory(Path.Join(scratch.Path, "assets"));
        File.WriteAllBytes(Path.Join(scratch.Path, "assets", "Body-Regular.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());

        var theme = new ThemeSource("brand", "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.ttf}}\nstyles: {body: {font: body}}\n") { BaseFolder = "assets" };
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Themes = [theme] }, TestContext.Current.CancellationToken);

        // Assert: loaded without a problem, the font path names the base folder, and the font is loaded
        Assert.Empty(project.Diagnostics);
        Assert.Equal("assets/Body-Regular.ttf", NodeText(project.ThemeTree, "fonts", "body", "regular"));
        Assert.True(project.CustomFonts.Contains("body"));
    }

    /// <summary>
    ///     Proves that the image of a layer that an in-memory theme names is looked for in the base folder of the theme
    ///     source through the file scope while the project is loaded, and that the picture is then drawn when the project is
    ///     compiled.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_ThemeSourceImage_IsResolvedAgainstTheBaseFolder()
    {
        // Arrange: an image in the folder "assets" and a second one with the same name in the base folder of the scope
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "x\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "logo.png"), TestImages.Png(10, 10));
        Directory.CreateDirectory(Path.Join(scratch.Path, "assets"));
        File.WriteAllBytes(Path.Join(scratch.Path, "assets", "logo.png"), TestImages.Png(40, 20));
        var theme = new ThemeSource("brand", LogoTheme) { BaseFolder = "assets" };
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Themes = [theme] }, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert: the path names the base folder of the theme (not the file beside the Markdown), and the image is drawn
        Assert.Empty(project.Diagnostics);
        var layers = Assert.IsType<YamlSequence>(NodeOf(project.ThemeTree, "page-templates", "default", "layers")).Items;
        Assert.Equal("assets/logo.png", NodeText(layers[0], "src"));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("Do", pdf.Operators(0));
    }

    /// <summary>
    ///     Proves that the image of a theme source that the base folder does not hold is looked for on the resource path of
    ///     the project, through the file scope.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ThemeSourceImage_IsResolvedOnTheResourcePathOfTheProject()
    {
        // Arrange: the project names the resource folder "res", which is the only place that holds the image
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\nresource-path: [res]\n");
        Write(scratch, "p/a.md", "x\n");
        Directory.CreateDirectory(Path.Join(scratch.Path, "p", "res"));
        File.WriteAllBytes(Path.Join(scratch.Path, "p", "res", "logo.png"), TestImages.Png(40, 20));
        var theme = new ThemeSource("brand", LogoTheme);

        // Act
        var project = Load(scratch, "p/printmark.yaml", new ProjectOverrides { Themes = [theme] });
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert
        Assert.Empty(project.Diagnostics);
        var layers = Assert.IsType<YamlSequence>(NodeOf(project.ThemeTree, "page-templates", "default", "layers")).Items;
        Assert.Equal("p/res/logo.png", NodeText(layers[0], "src"));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("Do", pdf.Operators(0));
    }

    /// <summary>
    ///     Proves that an image of a theme source that the file scope refuses is not read: the document is still produced,
    ///     and the image is reported as a problem (PM0019) instead of an exception.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_ThemeSourceImage_RefusedByScope_IsReportedAndNotRead()
    {
        // Arrange: a scope contained in the folder "p", and an image in the folder next to it that the theme names
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/a.md", "x\n");
        Directory.CreateDirectory(Path.Join(scratch.Path, "outside"));
        File.WriteAllBytes(Path.Join(scratch.Path, "outside", "logo.png"), TestImages.Png(40, 20));
        var theme = new ThemeSource("brand", LogoTheme) { BaseFolder = "../outside" };
        using var scope = Scope.Create(new ScopeOptions
        {
            BaseDirectory = Path.Join(scratch.Path, "p"),
            LinkMode = LinkMode.Within,
            Roots = ["."]
        });

        // Act
        var project = PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Themes = [theme] }, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert: no exception, the problem is the image problem that names the refused file, and nothing is drawn
        Assert.False(project.HasErrors);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem && d.Message.Contains("logo.png", StringComparison.Ordinal));
        using var pdf = PdfReadback.Open(bytes);
        Assert.DoesNotContain("Do", pdf.Operators(0));
    }

    /// <summary>
    ///     Proves that a file name that begins with two dots, which is a name inside the folder and not the parent folder,
    ///     is a match of a pattern like any other and keeps the form of a path relative to the base folder.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_PatternMatchingNameWithLeadingDots_StaysRelativeToTheBaseFolder()
    {
        // Arrange: a file whose name starts with two dots, and one with an ordinary name
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [\"..n*.md\", \"b?.md\"]\n");
        Write(scratch, "..notes.md", "Dots\n");
        Write(scratch, "b1.md", "Plain\n");

        // Act
        var project = Load(scratch, "printmark.yaml");

        // Assert: both are inside the base folder, so neither is an absolute path
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["..notes.md", "b1.md"], project.InputFiles);
    }

    /// <summary>
    ///     Proves that the theme sources are not embedded when the project attaches its files: the attachments are the
    ///     same with and without them.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ThemeSources_AreNotAttached()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t1.yaml]\nattachments: {project-files: true}\n");
        Write(scratch, "a.md", "x\n");
        Write(scratch, "t1.yaml", "printmark-theme: 1\ntypography: {widows: 1}\n");

        // Act
        var without = Load(scratch, "printmark.yaml");
        var with = Load(scratch, "printmark.yaml", new ProjectOverrides { Themes = [new ThemeSource("memory", "printmark-theme: 1\ntypography: {widows: 3}\n")] });

        // Assert: the project file and the theme file are attached, and nothing for the theme source
        Assert.Equal(["printmark.yaml", "t1.yaml"], without.Attachments.Select(a => a.Name).Order(StringComparer.Ordinal));
        Assert.Equal(without.Attachments.Select(a => a.Name), with.Attachments.Select(a => a.Name));
        Assert.Equal("3", NodeText(with.ThemeTree, "typography", "widows"));
    }

    /// <summary>
    ///     Reads a node of a tree by path.
    /// </summary>
    /// <param name="node">The start node.</param>
    /// <param name="path">The keys.</param>
    /// <returns>The node, or <see langword="null"/>.</returns>
    private static YamlNode? NodeOf(YamlNode? node, params string[] path)
    {
        foreach (var key in path)
        {
            node = (node as YamlMap)?.Find(key)?.Value;
        }

        return node;
    }

    /// <summary>
    ///     Reads the text of a scalar of a tree by path.
    /// </summary>
    /// <param name="node">The start node.</param>
    /// <param name="path">The keys.</param>
    /// <returns>The text, or <see langword="null"/>.</returns>
    private static string? NodeText(YamlNode? node, params string[] path) => (NodeOf(node, path) as YamlScalar)?.Value;

    /// <summary>
    ///     Proves that the title.txt of each documentation set of the repository reads through the metadata layer of the
    ///     loader as front matter: the standard keys are present and the keyword list is a list (moved here from the Pandoc
    ///     import tests, because it never calls the importer).
    /// </summary>
    /// <param name="set">The name of the documentation set.</param>
    /// <param name="infoCount">Unused; the data source is shared with the Pandoc import tests.</param>
    [Theory]
    [MemberData(nameof(PandocImportTests.DocumentationSets), MemberType = typeof(PandocImportTests))]
    public void ProjectLoader_Load_DocumentationTitleText_ProvidesFrontMatterMetadata(string set, int infoCount)
    {
        // Arrange: the title.txt of the set as an input file, as the definition lists it first
        _ = infoCount;
        using var scope = Scope.Trusted(Path.Join(AppContext.BaseDirectory, "Fixtures"));
        var source = MarkdownSource.FromFile(scope, $"docs/{set}/title.txt");

        // Act: parse it and read its front matter like the loader does
        var parsed = MarkdownParser.Parse([source], cancellationToken: TestContext.Current.CancellationToken);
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
    ///     Proves that the root project file is read through the host scope while every file it names is read through the
    ///     content scope: a project outside the content roots loads the files inside them, and what it names outside the
    ///     roots (a Markdown file, a theme file of the project) is refused and never read, also for Pandoc defaults.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_HostAndContentScopes_RootFileIsHostAndEverythingItNamesIsContent()
    {
        // Arrange: the project files are in "build", outside the only content root "docs"
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n");
        Write(scratch, "secret/b.md", "SENTINEL\n");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\ntypography: {widows: 3}\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\n");
        Write(scratch, "build/outside.yaml", "printmark: 1\nfiles: [../secret/b.md]\n");
        Write(scratch, "build/theme.yaml", "printmark: 1\nfiles: [../docs/a.md]\ntheme: [../themes/t.yaml]\n");
        Write(scratch, "build/defaults.yaml", "input-files:\n  - docs/a.md\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var ok = PrintMarkProject.Load(host, content, "build/printmark.yaml", null, TestContext.Current.CancellationToken);
        var outside = PrintMarkProject.Load(host, content, "build/outside.yaml", null, TestContext.Current.CancellationToken);
        var theme = PrintMarkProject.Load(host, content, "build/theme.yaml", null, TestContext.Current.CancellationToken);
        var pandoc = PrintMarkProject.Load(host, content, "build/defaults.yaml", null, TestContext.Current.CancellationToken);
        var sameScope = PrintMarkProject.Load(host, "build/printmark.yaml", null, TestContext.Current.CancellationToken);
        var confined = PrintMarkProject.Load(content, "build/printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: the host project loads its content
        Assert.Empty(ok.Diagnostics);
        Assert.Equal(["docs/a.md"], ok.InputFiles);
        Assert.Empty(pandoc.Diagnostics);
        Assert.Equal(["docs/a.md"], pandoc.InputFiles);

        // Assert: what the project names outside the content roots is refused, and the sentinel was not read
        Assert.True(outside.HasErrors);
        Assert.Empty(outside.InputFiles);
        Assert.DoesNotContain(outside.Sources, source => source.Text.Contains("SENTINEL", StringComparison.Ordinal));
        Assert.Contains(outside.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("secret/b.md", StringComparison.Ordinal));
        Assert.Contains(theme.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("t.yaml", StringComparison.Ordinal));

        // Assert: one scope for both is the old overload, and a confined scope still refuses a project outside its roots
        Assert.Equal(ok.InputFiles, sameScope.InputFiles);
        Assert.Equal(ok.Diagnostics.Count, sameScope.Diagnostics.Count);
        Assert.True(confined.HasErrors);
    }

    /// <summary>
    ///     Proves that the arguments of the load with a host scope and a content scope are checked: neither scope is null,
    ///     the path is not blank, and the two scopes share their base folder.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_HostAndContentScopes_ValidatesArgumentsAndSharedBaseFolder()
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
        var mismatch = Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(host, elsewhere, "p.yaml", null, TestContext.Current.CancellationToken));
        Assert.Equal("contentScope", mismatch.ParamName);
        Assert.Contains("same base folder", mismatch.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a host theme source of the overrides has its fonts and layer images read from the folder of the
    ///     theme file while the content scope is confined, that an asset path that leaves that folder is a load error,
    ///     and that the theme file and a host root project file are embedded when the project attaches its files.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_HostThemeSource_AssetsComeFromTheThemeFolderAndTheFilesAreAttached()
    {
        // Arrange: a theme with a font and a layer image beside it, outside the content root; and a theme that leaves its folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\nattachments: {project-files: true}\n");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {Brand: {regular: brand.ttf}}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 1, top: 1, width: 5, height: 5}}\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "brand.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "logo.png"), TestImages.Png(8, 8));
        Write(scratch, "themes/up.yaml", "printmark-theme: 1\nfonts: {Brand: {regular: ../docs/a.md}}\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")] }, TestContext.Current.CancellationToken);
        var leaving = PrintMarkProject.Load(host, content, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/up.yaml")] }, TestContext.Current.CancellationToken);

        // Assert: the font and the image were read at load; both files are embedded, named relative to the project
        Assert.Empty(project.Diagnostics);
        Assert.True(project.CustomFonts.Contains("Brand"));
        Assert.True(project.Images.TryGet("themes/logo.png", out _, out var problem), problem);
        Assert.Equal(["printmark.yaml", "t.yaml"], project.Attachments.Select(a => a.Name).Order(StringComparer.Ordinal));

        // Assert: a path that leaves the folder of the theme is a font error of the load
        Assert.Contains(leaving.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("outside the folder of the theme", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a project lists the files that configure it besides the Markdown files: the root project file, the
    ///     theme files of the project and their <c>extends</c> chain, and a host theme source of the overrides and its chain,
    ///     each once; and that a project without any of them lists none.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ConfigurationFiles_ListProjectAndThemeFilesWithTheirChains()
    {
        // Arrange: a project whose theme extends a theme, and a host theme that extends a theme that extends the same one
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\ntheme: [../themes/own.yaml]\n");
        Write(scratch, "themes/own.yaml", "printmark-theme: 1\nextends: shared.yaml\n");
        Write(scratch, "themes/shared.yaml", "printmark-theme: 1\nextends: default\n");
        Write(scratch, "themes/host.yaml", "printmark-theme: 1\nextends: host-base.yaml\n");
        Write(scratch, "themes/host-base.yaml", "printmark-theme: 1\nextends: shared.yaml\n");
        Write(scratch, "plain/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, scope, "build/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(scope, "themes/host.yaml")] }, TestContext.Current.CancellationToken);
        var plain = PrintMarkProject.Load(scope, scope, "plain/printmark.yaml", null, TestContext.Current.CancellationToken);
        var unreadable = PrintMarkProject.Load(scope, scope, "plain/printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromHostFile(scope, "themes/missing.yaml"), new ThemeSource("themes/text.yaml", "printmark-theme: 1\n")] }, TestContext.Current.CancellationToken);

        // Assert: every file once, in the order they were read (the file that both chains extend is listed where it was first read)
        Assert.Empty(project.Diagnostics);
        Assert.Equal(
            ["build/printmark.yaml", "themes/own.yaml", "themes/shared.yaml", "themes/host.yaml", "themes/host-base.yaml"],
            project.ConfigurationFiles.Select(file => file.Replace('\\', '/')));
        Assert.Equal(["plain/printmark.yaml"], plain.ConfigurationFiles);

        // Assert: a host theme that cannot be read is listed too, and a theme that was given as text is not
        Assert.True(unreadable.HasErrors);
        Assert.Equal(["plain/printmark.yaml", "themes/missing.yaml"], unreadable.ConfigurationFiles);
    }

    /// <summary>
    ///     Proves that the decision to read a project file through the host scope (it is the root project file) is made by
    ///     file identity and not by path text: spellings that a text comparison would call different (<c>.</c> and <c>..</c>
    ///     segments, a doubled or a trailing separator, and, where the file system ignores case, another letter case) name the
    ///     root file, and a different file of the same name, a missing file, and a path with no root are not the root file.
    /// </summary>
    [Fact]
    public void ProjectLoader_IsRootFile_OtherSpellingsOfTheRootFile_AreDecidedByIdentity()
    {
        // Arrange: the root project file, a file of the same name in another folder, and a scope that sees all of them
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "build/printmark.yaml", "printmark: 1\n");
        Write(scratch, "other/printmark.yaml", "printmark: 1\n");
        using var host = Scope.Trusted(scratch.Path);
        const string root = "build/printmark.yaml";

        // Act & Assert: the same spelling, and spellings that differ in text
        Assert.True(ProjectLoader.IsRootFile(host, root, root));
        Assert.True(ProjectLoader.IsRootFile(host, root, "./build/printmark.yaml"));
        Assert.True(ProjectLoader.IsRootFile(host, root, "other/../build/printmark.yaml"));
        Assert.True(ProjectLoader.IsRootFile(host, root, "build//printmark.yaml"));
        Assert.True(ProjectLoader.IsRootFile(host, root, "build/printmark.yaml/"));
        Assert.True(ProjectLoader.IsRootFile(host, root, Path.Join(scratch.Path, "build", ".", "printmark.yaml")));
        Assert.True(ProjectLoader.IsRootFile(host, "build/../build/printmark.yaml", root));

        // Act & Assert: another letter case is the root file exactly where the file system ignores case
        var ignoresCase = PathIdentity.Comparer.Equals("a", "A");
        Assert.Equal(ignoresCase, ProjectLoader.IsRootFile(host, root, "BUILD/PrintMark.YAML"));

        // Act & Assert: a different file, even of the same name, is not the root file
        Assert.False(ProjectLoader.IsRootFile(host, root, "other/printmark.yaml"));
        Assert.False(ProjectLoader.IsRootFile(host, root, "build/missing.yaml"));

        // Act & Assert: a file that cannot be examined fails closed, also when both paths are the same text
        Assert.False(ProjectLoader.IsRootFile(host, "missing.yaml", "missing.yaml"));
        Assert.False(ProjectLoader.IsRootFile(host, root, "build/print\0mark.yaml"));
        Assert.False(ProjectLoader.IsRootFile(host, null, root));
    }

    /// <summary>
    ///     Proves that the decision is made by identity for a symbolic link to the root project file, a hard link to it,
    ///     and a path through a linked folder (each skipped where the machine cannot create the kind), and that a link to
    ///     another file is not the root file.
    /// </summary>
    /// <param name="kind">The kind of link.</param>
    [Theory]
    [InlineData(LinkKind.SymbolicLinkFile)]
    [InlineData(LinkKind.HardLink)]
    [InlineData(LinkKind.SymbolicLinkFolder)]
    public void ProjectLoader_IsRootFile_LinkToTheRootFile_IsTheRootFile(LinkKind kind)
    {
        // Arrange: a link of the kind to the root project file (a junction instead of a folder link on Windows)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "build/printmark.yaml", "printmark: 1\n");
        Write(scratch, "other/printmark.yaml", "printmark: 1\n");
        var folder = kind == LinkKind.SymbolicLinkFolder;
        var actual = folder && OperatingSystem.IsWindows() ? LinkKind.Junction : kind;
        if (!scratch.CanCreateLink(actual, out var reason))
        {
            if (ScratchDirectory.IsLinkRequired(actual))
            {
                Assert.Fail(reason);
            }

            Assert.Skip(reason);
        }

        Assert.True(scratch.TryCreateLink(actual, folder ? "linked" : "alias.yaml", folder ? "build" : "build/printmark.yaml", out _, out reason), reason);
        Assert.True(scratch.TryCreateLink(actual, folder ? "linked-other" : "alias-other.yaml", folder ? "other" : "other/printmark.yaml", out _, out reason), reason);
        using var host = Scope.Trusted(scratch.Path);
        const string root = "build/printmark.yaml";

        // Act & Assert: the link names the root file; the link to the other file does not
        Assert.True(ProjectLoader.IsRootFile(host, root, folder ? "linked/printmark.yaml" : "alias.yaml"));
        Assert.True(ProjectLoader.IsRootFile(host, folder ? "linked/printmark.yaml" : "alias.yaml", root));
        Assert.False(ProjectLoader.IsRootFile(host, root, folder ? "linked-other/printmark.yaml" : "alias-other.yaml"));
    }

    /// <summary>
    ///     Proves that the 8.3 short name of the root project file (Windows, where the volume makes short names) names the
    ///     root file, as a comparison of the text of the two spellings would not.
    /// </summary>
    [Fact]
    public void ProjectLoader_IsRootFile_ShortNameOfTheRootFile_IsTheRootFile()
    {
        // Arrange: a file whose long name has a short name on the volume (skipped where there is none)
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("8.3 short names exist on Windows only.");
        }

        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "build/a-long-project-file-name.yaml", "printmark: 1\n");
        var longName = Path.Join(scratch.Path, "build", "a-long-project-file-name.yaml");
        var shortName = ShortPath(longName);
        if (shortName is null || string.Equals(shortName, longName, StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("The volume of the scratch folder makes no 8.3 short names.");
        }

        using var host = Scope.Trusted(scratch.Path);

        // Act & Assert
        Assert.True(ProjectLoader.IsRootFile(host, "build/a-long-project-file-name.yaml", shortName));
        Assert.True(ProjectLoader.IsRootFile(host, shortName, "build/a-long-project-file-name.yaml"));
    }

    /// <summary>
    ///     Proves that a native project that attaches its project files embeds the root project file, when it is spelled
    ///     with <c>.</c> and <c>..</c> segments and lies outside the folders of a confined content scope.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_RootProjectFileWithDotSegments_IsEmbeddedThroughTheHostScope()
    {
        // Arrange: the root project file is outside the content root, so only the host scope can read it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# One\n");
        Write(scratch, "build/printmark.yaml", "printmark: 1\nfiles: [../docs/a.md]\nattachments: {project-files: true}\n");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var project = PrintMarkProject.Load(host, content, "docs/../build/./printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(["printmark.yaml"], project.Attachments.Select(a => a.Name));
    }

    /// <summary>
    ///     Finds the 8.3 short path of a file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The short path, or <see langword="null"/> when there is none.</returns>
    private static string? ShortPath(string path)
    {
        var buffer = new System.Text.StringBuilder(1024);
        var length = NativeMethods.GetShortPathName(path, buffer, buffer.Capacity);
        return length > 0 && length < buffer.Capacity ? buffer.ToString() : null;
    }

    /// <summary>
    ///     The one Windows function that the short name test needs.
    /// </summary>
    private static class NativeMethods
    {
#pragma warning disable SYSLIB1054 // A test helper: a generated marshaller would need unsafe code for one call
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetShortPathNameW")]
        internal static extern int GetShortPathName(string longPath, System.Text.StringBuilder shortPath, int bufferLength);
#pragma warning restore SYSLIB1054
    }
}
