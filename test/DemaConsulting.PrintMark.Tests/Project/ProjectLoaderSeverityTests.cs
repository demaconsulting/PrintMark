using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the per-code severity overrides of the ProjectLoader unit through the public
///     <see cref="PrintMarkProject"/> API: the layers of the project file and <see cref="ProjectOverrides"/>, the
///     interplay with strict mode, the rule that an error of loading is never lowered, and that a warning raised to an
///     error makes the project have errors.
/// </summary>
public class ProjectLoaderSeverityTests
{
    /// <summary>
    ///     A project file with one file and an unknown key (<c>outputs</c>), which is PM0013: a warning, and an error in a
    ///     strict project.
    /// </summary>
    private const string UnknownKeyProject = "printmark: 1\nfiles: [a.md]\noutputs: x\n";

    /// <summary>
    ///     The same project in strict mode.
    /// </summary>
    private const string StrictUnknownKeyProject = "printmark: 1\nstrict: true\nfiles: [a.md]\noutputs: x\n";

    /// <summary>
    ///     Writes the files of a scratch folder and loads the project below it.
    /// </summary>
    /// <param name="yaml">The project file; <c>a.md</c> is written beside it.</param>
    /// <param name="overrides">The overrides, or <see langword="null"/> for none.</param>
    /// <returns>The loaded project.</returns>
    private static PrintMarkProject Load(string yaml, ProjectOverrides? overrides = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n\nText.\n");
        scratch.WriteText("printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, "printmark.yaml", overrides);
    }

    /// <summary>
    ///     Makes the overrides of one code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="severity">The severity.</param>
    /// <returns>The overrides.</returns>
    private static ProjectOverrides Override(string code, DiagnosticSeverity severity) =>
        new() { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [code] = severity } };

    /// <summary>
    ///     Proves the baseline: an unknown key is a warning, and an error in a strict project.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_UnknownKey_IsAWarningAndAnErrorWhenStrict()
    {
        // Act
        var lenient = Load(UnknownKeyProject);
        var strict = Load(StrictUnknownKeyProject);

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.False(lenient.HasErrors);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.True(strict.HasErrors);
    }

    /// <summary>
    ///     Proves that an override of the host beats strict mode downwards for the named code: the unknown key stays a
    ///     warning in a strict project, the project has no errors, and it can be compiled; and that the key of the project
    ///     file cannot do the same: there the unknown key stays an error and the refusal is reported.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityOverride_LowersWhatStrictRaised()
    {
        // Act: by the overrides of the host, and by the key of the project file
        var byHost = Load(StrictUnknownKeyProject, Override(DiagnosticCodes.UnknownKey, DiagnosticSeverity.Warning));
        var byFile = Load("printmark: 1\nstrict: true\nseverity: {PM0013: warning}\nfiles: [a.md]\noutputs: x\n");

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(byHost.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.False(byHost.HasErrors);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(byFile.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.True(byFile.HasErrors);
        Assert.Single(byFile.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        new PrintMarkCompiler().Compile(byHost, out var result);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that a strict project with an override that lowers the code to information leaves information, and that
    ///     the codes without an override still follow strict mode.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityOverride_InfoInAStrictProject_OtherCodesFollowStrict()
    {
        // Arrange: two warnings of the load, an unknown key and a pattern that matches no file
        const string yaml = "printmark: 1\nstrict: true\nfiles: [a.md, \"none/*.md\"]\noutputs: x\n";

        // Act
        var project = Load(yaml, Override(DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info));

        // Assert: PM0013 is information; the PM0012 warning for the pattern is an error as strict mode makes it
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem).Severity);
        Assert.True(project.HasErrors);
    }

    /// <summary>
    ///     Proves that an override raises a warning of the load to an error without strict mode, that the project then has
    ///     errors, and that compiling it throws.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityOverride_RaisesAWarningToAnError_ProjectIsNotCompiled()
    {
        // Act
        var byHost = Load(UnknownKeyProject, Override(DiagnosticCodes.UnknownKey, DiagnosticSeverity.Error));
        var byFile = Load("printmark: 1\nseverity: {PM0013: error}\nfiles: [a.md]\noutputs: x\n");

        // Assert
        Assert.True(byHost.HasErrors);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(byHost.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.True(byFile.HasErrors);
        Assert.Throws<InvalidOperationException>(() => new PrintMarkCompiler().Compile(byHost, out _));
    }

    /// <summary>
    ///     Proves the layers of loading: the overrides of the host win over the key of the project file, for the code that
    ///     both name, the codes that only one names are kept, and the file cannot lower the code that only it names.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityOverride_HostOverridesWinOverTheProjectFile()
    {
        // Arrange: the file raises PM0013 to an error and tries to lower PM0012 to info; the host lowers PM0013 to info
        const string yaml = "printmark: 1\nseverity: {PM0013: error, PM0012: info}\nfiles: [a.md, \"none/*.md\"]\noutputs: x\n";

        // Act
        var project = Load(yaml, Override(DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info));

        // Assert: the host wins for PM0013, the PM0012 warning stays a warning (the file cannot lower it), and the project has no errors
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem).Severity);
        Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.False(project.HasErrors);
    }

    /// <summary>
    ///     Proves that an error of the load is never lowered, whatever the override says: a missing input file stays an
    ///     error and the project has errors, while a warning of the same code (PM0012) is lowered.
    /// </summary>
    [Theory]
    [InlineData(DiagnosticSeverity.Warning)]
    [InlineData(DiagnosticSeverity.Info)]
    public void ProjectLoader_Load_SeverityOverride_ErrorOfTheLoadIsNeverLowered(DiagnosticSeverity asked)
    {
        // Arrange: a missing file (an error) and a pattern with no match (a warning), both PM0012
        const string yaml = "printmark: 1\nfiles: [a.md, gone.md, \"none/*.md\"]\n";

        // Act
        var project = Load(yaml, Override(DiagnosticCodes.ProjectFileProblem, asked));

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'gone.md' was not found", StringComparison.Ordinal));
        Assert.Contains(project.Diagnostics, d => d.Severity == asked && d.Message.Contains("matches no file", StringComparison.Ordinal));
        Assert.Throws<InvalidOperationException>(() => new PrintMarkCompiler().Compile(project, out _));
    }

    /// <summary>
    ///     Proves that a project file that cannot be read keeps its errors whatever the override says.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityOverride_UnusableFile_KeepsItsErrors()
    {
        // Act: a file that is not a map of keys
        var project = Load("- just\n- a list\n", Override(DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Info));

        // Assert
        Assert.True(project.HasErrors);
        Assert.All(project.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
    }

    /// <summary>
    ///     Proves that the key of the project file that names a code this version does not define is a warning in a project
    ///     that is not strict, an error in a strict one, and that the host can decide it like any PM0012 warning.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityKey_UnknownCode_IsAWarningAndAnErrorWhenStrict()
    {
        // Act
        var lenient = Load("printmark: 1\nseverity: {PM9999: error}\nfiles: [a.md]\n");
        var strict = Load("printmark: 1\nstrict: true\nseverity: {PM9999: error}\nfiles: [a.md]\n");
        var decided = Load("printmark: 1\nstrict: true\nseverity: {PM9999: error}\nfiles: [a.md]\n", Override(DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Warning));

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lenient.Diagnostics).Severity);
        Assert.False(lenient.HasErrors);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict.Diagnostics).Severity);
        Assert.True(strict.HasErrors);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(decided.Diagnostics).Severity);
        Assert.False(decided.HasErrors);
    }

    /// <summary>
    ///     Proves that a bad <c>severity</c> key is an error of the load and the project is not compiled.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityKey_BadLevel_IsAnError()
    {
        // Act
        var project = Load("printmark: 1\nseverity: {PM0013: loud}\nfiles: [a.md]\n");

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("must be info, warning, or error", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the key is read in the frame of a Pandoc defaults file, and in the native project that the frame
    ///     names, and that the overrides of the host win over both.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_SeverityKey_InPandocFrameAndSharedProject_IsApplied()
    {
        // Arrange: an inline frame, a frame that names a shared project, and the inputs of both
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n\nText.\n");
        scratch.WriteText("inline.yaml", "input-files: [a.md]\nx-printmark:\n  severity: {PM0013: error}\n  outputs: x\n");
        scratch.WriteText("shared.yaml", "printmark: 1\nseverity: {PM0013: error}\nfiles: ['${input-files}']\noutputs: x\n");
        scratch.WriteText("named.yaml", "input-files: [a.md]\nx-printmark:\n  project: shared.yaml\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var inline = PrintMarkProject.Load(scope, "inline.yaml", null, TestContext.Current.CancellationToken);
        var named = PrintMarkProject.Load(scope, "named.yaml", null, TestContext.Current.CancellationToken);
        var namedLowered = PrintMarkProject.Load(scope, "named.yaml", Override(DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info), TestContext.Current.CancellationToken);

        // Assert: the key of the frame and of the shared project raise the unknown key; the host lowers it again
        Assert.True(inline.HasErrors, string.Join("; ", inline.Diagnostics.Select(d => d.Message)));
        Assert.True(named.HasErrors, string.Join("; ", named.Diagnostics.Select(d => d.Message)));
        Assert.False(namedLowered.HasErrors, string.Join("; ", namedLowered.Diagnostics.Select(d => d.Message)));
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(namedLowered.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
    }

    /// <summary>
    ///     Proves that a project made of plain Markdown files takes the overrides of the host too.
    /// </summary>
    [Fact]
    public void ProjectLoader_LoadFiles_SeverityOverride_IsApplied()
    {
        // Arrange: a list of files with one that is missing (an error that stays) and the overrides of an unrelated code
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n\nText.\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.LoadFiles(scope, ["a.md", "gone.md"], Override(DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Info), TestContext.Current.CancellationToken);

        // Assert: the missing file is an error of the load and is not lowered
        Assert.True(project.HasErrors);
    }
}
