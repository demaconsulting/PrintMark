using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the rule that the <c>severity</c> key of a project file may only raise a code, in the ProjectLoader
///     unit, through the public <see cref="PrintMarkProject"/> API: the file never lowers a code below the level that the
///     stage gives it, with or without <see cref="ProjectOverrides.Strict"/> and with the strict mode of the file itself,
///     never an error of loading, in a native project, in an inline <c>x-printmark</c> frame, and in the shared project
///     that a frame names; a refusal is the note PM0057; the overrides of the host may set any code to any level.
/// </summary>
public class ProjectLoaderSeverityFloorTests
{
    /// <summary>
    ///     A project file with one file, an unknown key (<c>outputs</c>, which is PM0013: a warning, and an error in strict
    ///     mode), and the severity of PM0013 set to the given word.
    /// </summary>
    /// <param name="level">The word for the level of PM0013.</param>
    /// <returns>The text of the project file.</returns>
    private static string UnknownKeyAs(string level) => $"printmark: 1\nseverity: {{PM0013: {level}}}\nfiles: [a.md]\noutputs: x\n";

    /// <summary>
    ///     Writes the files of a scratch folder and loads the project below it.
    /// </summary>
    /// <param name="yaml">The project file; <c>a.md</c> is written beside it.</param>
    /// <param name="overrides">The overrides of the host, or <see langword="null"/> for none.</param>
    /// <returns>The loaded project.</returns>
    private static PrintMarkProject Load(string yaml, ProjectOverrides? overrides = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n\nText.\n");
        scratch.WriteText("printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, "printmark.yaml", overrides, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Makes overrides of the host with strict mode on and the given levels.
    /// </summary>
    /// <param name="levels">The levels by code; none for strict mode alone.</param>
    /// <returns>The overrides.</returns>
    private static ProjectOverrides HostStrict(params (string Code, DiagnosticSeverity Severity)[] levels) =>
        new() { Strict = true, SeverityOverrides = levels.ToDictionary(level => level.Code, level => level.Severity) };

    /// <summary>
    ///     Proves that without any strict mode the file of the project still cannot lower a warning: the unknown key stays a
    ///     warning, one note PM0057 names the code and the level that stays, and the project has no errors.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ProjectFileLowering_WithoutStrict_IsRefusedAndReported()
    {
        // Act
        const string level = "info";
        var project = Load(UnknownKeyAs(level));

        // Assert: still a warning, with one note that names the code, the level asked for, and the level kept
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        var note = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Equal("printmark.yaml", note.Source);
        Assert.Contains($"sets PM0013 to {level}, but it stays warning", note.Message, StringComparison.Ordinal);
        Assert.False(project.HasErrors);
    }

    /// <summary>
    ///     Proves that the strict mode of the host does not change that: the file lowers the unknown key to information and
    ///     to warning, and it stays an error, the project has errors, and one note PM0057 names the code and the level that
    ///     was asked for.
    /// </summary>
    [Theory]
    [InlineData("info")]
    [InlineData("warning")]
    public void ProjectLoader_Load_ProjectFileLowering_UnderHostStrict_IsRefusedAndReported(string level)
    {
        // Act
        var project = Load(UnknownKeyAs(level), HostStrict());

        // Assert: still an error, with one note that names the code, the level asked for, the level kept, and the file
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.True(project.HasErrors);
        var note = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Equal("printmark.yaml", note.Source);
        Assert.Contains($"sets PM0013 to {level}, but it stays error", note.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => new PrintMarkCompiler().Compile(project, out _));
    }

    /// <summary>
    ///     Proves that a project that is strict by its own file is not let off either: the file cannot lower what its own
    ///     strict mode raised, the unknown key stays an error, and one note is reported.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ProjectFileLowering_UnderProjectStrict_IsRefusedAndReported()
    {
        // Act
        var project = Load("printmark: 1\nstrict: true\nseverity: {PM0013: info}\nfiles: [a.md]\noutputs: x\n");

        // Assert
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.True(project.HasErrors);
        var note = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Contains("sets PM0013 to info, but it stays error", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the file may raise a code with every kind of strict mode (nothing is refused, the code is an error as
    ///     asked): under the strict mode of the host, with <c>strict: true</c> in the file next to a map that raises another
    ///     code, and without strict mode, where a warning of the load is raised to an error.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ProjectFileRaising_IsAllowedWithAndWithoutStrict()
    {
        // Act: the unknown key raised under strict mode, a strict file with a map, and a pattern with no match (PM0012, a warning) raised
        var project = Load(UnknownKeyAs("error"), HostStrict());
        var strictFile = Load("printmark: 1\nstrict: true\nseverity: {PM0013: error, PM0051: error}\nfiles: [a.md]\noutputs: x\n");
        var raised = Load("printmark: 1\nseverity: {PM0012: error}\nfiles: [a.md, \"none/*.md\"]\n");

        // Assert
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.DoesNotContain(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictFile.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.DoesNotContain(strictFile.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.True(raised.HasErrors);
        Assert.DoesNotContain(raised.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
    }

    /// <summary>
    ///     Proves that the overrides of the host may set any code to any level, with and without its strict mode, and that
    ///     they win over the file: the host lowers the unknown key to information and to warning whatever the file says.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info, "error")]
    [InlineData(false, DiagnosticSeverity.Info, "info")]
    [InlineData(true, DiagnosticSeverity.Info, "error")]
    [InlineData(true, DiagnosticSeverity.Info, "info")]
    [InlineData(true, DiagnosticSeverity.Warning, "info")]
    public void ProjectLoader_Load_HostOverride_MayLowerAndWinsOverTheFile(bool hostStrict, DiagnosticSeverity chosen, string fileLevel)
    {
        // Act
        var overrides = new ProjectOverrides { Strict = hostStrict, SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.UnknownKey] = chosen } };
        var project = Load(UnknownKeyAs(fileLevel), overrides);

        // Assert: the host's level, nothing refused, no errors
        Assert.Equal(chosen, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.DoesNotContain(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.False(project.HasErrors);
    }

    /// <summary>
    ///     Proves that the file cannot lower an error of loading, with or without the strict mode of the host, that it is
    ///     reported, and that a warning of the same code is not lowered either.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProjectLoader_Load_ProjectFileLowering_ErrorOfTheLoad_IsRefusedAndReported(bool hostStrict)
    {
        // Arrange: a missing file (an error) and a pattern with no match (a warning), both PM0012, lowered by the file
        const string yaml = "printmark: 1\nseverity: {PM0012: info}\nfiles: [a.md, gone.md, \"none/*.md\"]\n";

        // Act
        var project = Load(yaml, hostStrict ? HostStrict() : null);

        // Assert: the error stays, and one note names the code; the warning stays what the stage gives it
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'gone.md' was not found", StringComparison.Ordinal));
        var pattern = Assert.Single(project.Diagnostics, d => d.Message.Contains("matches no file", StringComparison.Ordinal));
        Assert.Equal(hostStrict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, pattern.Severity);
        var note = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Contains("sets PM0012 to info, but it stays error", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a host override may still lower a warning of the load under its own strict mode, while an error of the
    ///     load stays an error whoever asks.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_HostOverride_ErrorOfTheLoad_IsNeverLowered()
    {
        // Act
        var project = Load("printmark: 1\nfiles: [a.md, gone.md, \"none/*.md\"]\n", HostStrict((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Info)));

        // Assert: the missing file is an error, the pattern is information as the host chose, and nothing is refused
        Assert.True(project.HasErrors);
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(project.Diagnostics, d => d.Message.Contains("matches no file", StringComparison.Ordinal)).Severity);
        Assert.DoesNotContain(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
    }

    /// <summary>
    ///     Proves that a host override of PM0057 decides the note too: a host that sets it to warning sees a warning.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_RefusalNote_FollowsAHostOverrideOfItsOwnCode()
    {
        // Act
        var project = Load(UnknownKeyAs("info"), HostStrict((DiagnosticCodes.SeverityOverrideRefused, DiagnosticSeverity.Warning)));

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused).Severity);
    }

    /// <summary>
    ///     Proves that the rule holds in an inline <c>x-printmark</c> frame and in the shared project that a frame names,
    ///     with and without the strict mode of the host, and that the host may still lower the code.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ProjectFileLowering_InPandocFrameAndSharedProject_IsRefused()
    {
        // Arrange: an inline frame and a frame that names a shared project, both lowering PM0013
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", "# A\n\nText.\n");
        scratch.WriteText("inline.yaml", "input-files: [a.md]\nx-printmark:\n  severity: {PM0013: info}\n  outputs: x\n");
        scratch.WriteText("shared.yaml", "printmark: 1\nseverity: {PM0013: info}\nfiles: ['${input-files}']\noutputs: x\n");
        scratch.WriteText("named.yaml", "input-files: [a.md]\nx-printmark:\n  project: shared.yaml\n");
        using var scope = Scope.Trusted(scratch.Path);
        var token = TestContext.Current.CancellationToken;

        // Act
        var inlineLenient = PrintMarkProject.Load(scope, "inline.yaml", null, token);
        var namedLenient = PrintMarkProject.Load(scope, "named.yaml", null, token);
        var inlineStrict = PrintMarkProject.Load(scope, "inline.yaml", HostStrict(), token);
        var namedStrict = PrintMarkProject.Load(scope, "named.yaml", HostStrict(), token);
        var namedDecided = PrintMarkProject.Load(scope, "named.yaml", HostStrict((DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info)), token);
        var namedDecidedLenient = PrintMarkProject.Load(scope, "named.yaml", new ProjectOverrides { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.UnknownKey] = DiagnosticSeverity.Info } }, token);

        // Assert: a warning that stays a warning without strict mode, an error with it, each with the note, and lowered when the host says so
        foreach (var lenient in new[] { inlineLenient, namedLenient })
        {
            Assert.False(lenient.HasErrors);
            Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
            Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        }

        Assert.True(inlineStrict.HasErrors, string.Join("; ", inlineStrict.Diagnostics.Select(d => d.Message)));
        Assert.True(namedStrict.HasErrors, string.Join("; ", namedStrict.Diagnostics.Select(d => d.Message)));
        Assert.Single(inlineStrict.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Single(namedStrict.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        foreach (var decided in new[] { namedDecided, namedDecidedLenient })
        {
            Assert.False(decided.HasErrors, string.Join("; ", decided.Diagnostics.Select(d => d.Message)));
            Assert.Equal(DiagnosticSeverity.Info, Assert.Single(decided.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
            Assert.DoesNotContain(decided.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        }
    }
}
