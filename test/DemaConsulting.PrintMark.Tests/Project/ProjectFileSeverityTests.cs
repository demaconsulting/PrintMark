using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the <c>severity</c> key of the ProjectFile unit: a map from diagnostic codes to <c>info</c>,
///     <c>warning</c>, or <c>error</c>, in a native project file and in the frame of a Pandoc defaults file.
/// </summary>
public class ProjectFileSeverityTests
{
    /// <summary>
    ///     Reads a project file.
    /// </summary>
    /// <param name="yaml">The text of the file.</param>
    /// <returns>The model and the diagnostics.</returns>
    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Parse(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, "printmark.yaml", diagnostics));
        Assert.Empty(diagnostics);
        return (ProjectFile.Parse(root, "printmark.yaml", diagnostics), diagnostics);
    }

    /// <summary>
    ///     Proves that the key is read into a map by code, that a project without the key has an empty map, and that the
    ///     key is a known key (no unknown-key warning).
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_SeverityKey_IsReadByCode()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nseverity: {PM0027: info, PM0035: warning, PM0013: error}\nfiles: [a.md]\n");
        var (without, _) = Parse("printmark: 1\nfiles: [a.md]\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, model!.SeverityOverrides[DiagnosticCodes.TableTooNarrow]);
        Assert.Equal(DiagnosticSeverity.Warning, model.SeverityOverrides[DiagnosticCodes.MissingGlyph]);
        Assert.Equal(DiagnosticSeverity.Error, model.SeverityOverrides[DiagnosticCodes.UnknownKey]);
        Assert.Equal(3, model.SeverityOverrides.Count);
        Assert.Empty(without!.SeverityOverrides);
    }

    /// <summary>
    ///     Proves that a quoted level is text and is accepted, and that a retired code is accepted because the catalog
    ///     defines it.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_SeverityKey_QuotedLevelAndRetiredCodeAreAccepted()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nseverity:\n  PM0027: \"info\"\n  PM0008: 'error'\nfiles: [a.md]\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, model!.SeverityOverrides["PM0027"]);
        Assert.Equal(DiagnosticSeverity.Error, model.SeverityOverrides["PM0008"]);
    }

    /// <summary>
    ///     Proves that a code that is well formed but that this version does not define is only a warning (PM0012) at the
    ///     value, the entry is ignored, and the other entries are kept.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_SeverityKey_UnknownButWellFormedCode_IsAWarningAndIgnored()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nseverity:\n  PM9999: error\n  PM0027: info\nfiles: [a.md]\n");

        // Assert
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, "printmark.yaml", 3), (warning.Severity, warning.Code, warning.Source, warning.Line ?? 0));
        Assert.Contains("PM9999", warning.Message, StringComparison.Ordinal);
        Assert.NotNull(model);
        Assert.Equal(["PM0027"], model.SeverityOverrides.Keys);
    }

    /// <summary>
    ///     Proves that a key that is not written as a code, a level that is not one of the three lower-case words, a value
    ///     that is not text, and a value that is not a map are errors of the file and make the project unusable.
    /// </summary>
    /// <param name="yaml">The file text.</param>
    /// <param name="fragment">A fragment that the message must contain.</param>
    [Theory]
    [InlineData("printmark: 1\nseverity: {pm0027: info}\nfiles: [a.md]\n", "not a diagnostic code")]
    [InlineData("printmark: 1\nseverity: {PM027: info}\nfiles: [a.md]\n", "not a diagnostic code")]
    [InlineData("printmark: 1\nseverity: {PM0027: Info}\nfiles: [a.md]\n", "must be info, warning, or error")]
    [InlineData("printmark: 1\nseverity: {PM0027: none}\nfiles: [a.md]\n", "must be info, warning, or error")]
    [InlineData("printmark: 1\nseverity: {PM0027: [info]}\nfiles: [a.md]\n", "must be text")]
    [InlineData("printmark: 1\nseverity: {PM0027: {a: b}}\nfiles: [a.md]\n", "must be text")]
    [InlineData("printmark: 1\nseverity: [PM0027]\nfiles: [a.md]\n", "'severity' must be a map")]
    [InlineData("printmark: 1\nseverity: error\nfiles: [a.md]\n", "'severity' must be a map")]
    public void ProjectFile_Parse_SeverityKey_BadShape_IsAnError(string yaml, string fragment)
    {
        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains(fragment, error.Message, StringComparison.Ordinal);
    }
}
