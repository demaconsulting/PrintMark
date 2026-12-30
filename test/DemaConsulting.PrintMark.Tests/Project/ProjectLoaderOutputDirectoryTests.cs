using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the output folder of the ProjectLoader unit (<see cref="ProjectOverrides.OutputDirectory"/>) through
///     the public <see cref="PrintMarkProject"/> API: the template of the project is expanded as it is without the folder
///     and joined to the folder, a project without a template is an error because no file name is invented, the folder may
///     lie outside the roots of a contained scope, and the combinations that cannot work are refused.
/// </summary>
public class ProjectLoaderOutputDirectoryTests
{
    /// <summary>
    ///     The template of the shared project of a repository that names its documents from their metadata.
    /// </summary>
    private const string SharedTemplate = "{docnumber}-{version} {title} {subtitle} Rev {docrev}.pdf";

    /// <summary>
    ///     The title page of a document of the synthetic repository: a title, a subtitle, a document number, and a revision.
    /// </summary>
    private const string TitleText = "---\ntitle: Acme Widget Library\nsubtitle: Overview\ndocnumber: \"10020001\"\ndocrev: A\n---\n";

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

    /// <summary>
    ///     Writes the synthetic repository of the feature: a shared project that carries the naming template and a
    ///     collection with a title page and a Pandoc defaults file that imports the shared project.
    /// </summary>
    private static void WriteRepository(ScratchDirectory scratch)
    {
        Write(scratch, "docs/theme/shared.yaml", $"printmark: 1\noutput: \"{SharedTemplate}\"\nparts:\n  - {{id: cover, kind: cover}}\n  - {{id: body, files: [\"${{input-files}}\"], start: next}}\n");
        Write(scratch, "docs/overview/definition.yaml", "input-files: [title.txt, intro.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");
        Write(scratch, "docs/overview/title.txt", TitleText);
        Write(scratch, "docs/overview/intro.md", "# Introduction\n\nText.\n");
    }

    /// <summary>
    ///     Proves that the expanded template of an imported shared project is joined to a relative output folder instead of
    ///     to the folder of the shared project, with the fields from the front matter and from <c>--meta</c>.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputDirectory_JoinsExpandedTemplateToTheFolder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteRepository(scratch);
        var overrides = new ProjectOverrides
        {
            OutputDirectory = "docs/overview/generated",
            Meta = new Dictionary<string, string> { ["version"] = "1.2.3" }
        };

        // Act
        var project = Load(scratch, "docs/overview/definition.yaml", overrides);

        // Assert: the name is the one the shared project asks for, in the folder of the caller
        Assert.Empty(project.Diagnostics);
        Assert.Equal("docs/overview/generated/10020001-1.2.3 Acme Widget Library Overview Rev A.pdf", project.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that a folder outside the roots of a contained scope is accepted, because it is a path chosen by the host
    ///     and not a path of the content: no diagnostic, the absolute folder is the start of the path, and the folder need
    ///     not exist.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputDirectory_OutsideTheRootsOfAContainedScope_IsAccepted()
    {
        // Arrange: the scope reaches only docs, and the folder is a sibling temporary folder that does not exist
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var staging = ScratchDirectory.Create("printmark_staging_");
        WriteRepository(scratch);
        var folder = Path.Join(staging.Path, "not-yet-created");
        using var scope = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["docs"] });

        // Act
        var project = PrintMarkProject.Load(scope, "docs/overview/definition.yaml", new ProjectOverrides
        {
            OutputDirectory = folder,
            Meta = new Dictionary<string, string> { ["version"] = "2.0.0" }
        });

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal(
            FsPath.ToForwardSlashes(FsPath.Normalize(FsPath.Join(folder, "10020001-2.0.0 Acme Widget Library Overview Rev A.pdf"))),
            project.ResolvedOutputPath);
        Assert.False(Directory.Exists(folder));
    }

    /// <summary>
    ///     Proves that the subfolders that the template names stay below the output folder, and that a field with a default
    ///     is expanded to its default when it has no value.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputDirectory_TemplateWithSubfolderAndDefault_StaysBelowTheFolder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\noutput: \"{docnumber}/{title} {rev|draft}.pdf\"\nfiles: [a.md]\nmetadata: {title: Guide, docnumber: D-7}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml", new ProjectOverrides { OutputDirectory = "build" });

        // Assert
        Assert.Empty(project.Diagnostics);
        Assert.Equal("build/D-7/Guide draft.pdf", project.ResolvedOutputPath);
    }

    /// <summary>
    ///     Proves that a field without a value is a PM0012 error even with an output folder, that the message names the
    ///     field, and that no output path is resolved, so nothing can be written.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputDirectory_MissingField_IsAnErrorWithNoPath()
    {
        // Arrange: the version is neither in the front matter nor in the overrides
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteRepository(scratch);

        // Act
        var project = Load(scratch, "docs/overview/definition.yaml", new ProjectOverrides { OutputDirectory = "out" });

        // Assert
        Assert.True(project.HasErrors);
        Assert.Null(project.ResolvedOutputPath);
        var error = Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains("'{version}'", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the safety rule of the template still holds with an output folder: a template with a parent folder,
    ///     a rooted path, or a drive is an error, so the file cannot leave the folder of the caller.
    /// </summary>
    /// <param name="template">The template of the project.</param>
    [Theory]
    [InlineData("../out.pdf")]
    [InlineData("sub/../../out.pdf")]
    [InlineData("/abs/out.pdf")]
    [InlineData("C:/out.pdf")]
    public void ProjectLoader_Load_OutputDirectory_UnsafeTemplate_IsAnErrorWithNoPath(string template)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", $"printmark: 1\noutput: \"{template}\"\nfiles: [a.md]\n");
        Write(scratch, "a.md", "x\n");

        // Act
        var project = Load(scratch, "printmark.yaml", new ProjectOverrides { OutputDirectory = "out" });

        // Assert
        Assert.True(project.HasErrors);
        Assert.Null(project.ResolvedOutputPath);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("output directory", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a project without an <c>output</c> (a Pandoc defaults file with a title and a native project) is a
    ///     PM0012 error with an output folder, that the message names the folder and the missing <c>output</c>, and that
    ///     no output path is resolved: no file name is invented from the title.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputDirectory_WithoutOutput_IsAnErrorWithNoPath()
    {
        // Arrange: a defaults file and a native project that have a title and no output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/meta.yaml", "input-files: [p/a.md]\nmetadata: {title: \"Widget: Guide\"}\n");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: Guide}\n");
        Write(scratch, "p/a.md", "x\n");
        var overrides = new ProjectOverrides { OutputDirectory = "build" };

        // Act
        var defaults = Load(scratch, "p/meta.yaml", overrides);
        var native = Load(scratch, "p/printmark.yaml", overrides);

        // Assert
        foreach (var project in new[] { defaults, native })
        {
            Assert.True(project.HasErrors);
            Assert.Null(project.ResolvedOutputPath);
            var error = Assert.Single(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
            Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
            Assert.Contains("'build'", error.Message, StringComparison.Ordinal);
            Assert.Contains("the project has no 'output'", error.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a list of Markdown files has no <c>output</c> either: with an output folder that is the same PM0012
    ///     error with no path (a title override does not name a file), and without a folder there is no path and no error.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_OutputDirectory_IsAnErrorWithNoPath()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Heading\n");

        // Act
        var without = LoadFiles(scratch, ["a.md"], new ProjectOverrides());
        var with = LoadFiles(scratch, ["a.md"], new ProjectOverrides { OutputDirectory = "out", Title = "Handbook" });

        // Assert
        Assert.False(without.HasErrors);
        Assert.Null(without.ResolvedOutputPath);
        Assert.True(with.HasErrors);
        Assert.Null(with.ResolvedOutputPath);
        var error = Assert.Single(with.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains("the project has no 'output'", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an expanded path that is an input file of the project is an error: the folder of the caller does not
    ///     make it safe to replace a source.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_OutputDirectory_OutputThatIsAnInput_IsAnError()
    {
        // Arrange: the template names the input file, and the folder is the folder of that file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\noutput: \"a.md\"\nfiles: [a.md]\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml", new ProjectOverrides { OutputDirectory = "p" });

        // Assert
        Assert.True(project.HasErrors);
        Assert.Null(project.ResolvedOutputPath);
        Assert.Contains(project.Diagnostics, d => d.Message.Contains("also an input file", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the exact output path still wins and that no folder is used when none is set: the path is relative to
    ///     the folder of the project file, as before.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_WithoutOutputDirectory_KeepsTheFolderOfTheProject()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\noutput: \"{title}.pdf\"\nfiles: [a.md]\nmetadata: {title: Guide}\n");
        Write(scratch, "p/a.md", "x\n");

        // Act
        var project = Load(scratch, "p/printmark.yaml");
        var exact = Load(scratch, "p/printmark.yaml", new ProjectOverrides { Output = "{title}.pdf" });

        // Assert: the literal output is used as written, with no field expanded
        Assert.Equal("p/Guide.pdf", project.ResolvedOutputPath);
        Assert.Equal("{title}.pdf", exact.ResolvedOutputPath);
    }

    private static PrintMarkProject LoadFiles(ScratchDirectory scratch, IReadOnlyList<string> files, ProjectOverrides overrides)
    {
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.LoadFiles(scope, files, overrides);
    }
}
