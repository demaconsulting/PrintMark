using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the <c>appendix</c> key of a content part of the ProjectFile unit.
/// </summary>
public class ProjectFileAppendixTests
{
    /// <summary>
    ///     Reads a project file text.
    /// </summary>
    /// <param name="yaml">The text.</param>
    /// <returns>The model and the problems found.</returns>
    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Parse(string yaml)
    {
        const string Path = "proj/printmark.yaml";
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, Path, diagnostics));
        Assert.Empty(diagnostics);
        return (ProjectFile.Parse(root, Path, diagnostics), diagnostics);
    }

    /// <summary>
    ///     Proves that <c>appendix: true</c> is read for a content part, that a part without the key is no appendix, and that
    ///     <c>appendix: false</c> says the same.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_AppendixKey_IsReadForContentParts()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nparts:\n  - {id: body, files: [a.md]}\n  - {id: annex, files: [b.md], appendix: true}\n  - {id: other, files: [c.md], appendix: false}\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal([false, true, false], model!.Parts.Select(p => p.Appendix));
    }

    /// <summary>
    ///     Proves that a value that is not true or false is reported with the key, and that the key is an error on a part of
    ///     another kind (it names the kind); in both cases the project is unusable, like any other wrong part key.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_AppendixKey_WrongValueAndWrongKind_AreReported()
    {
        // Act
        var (wrong, wrongDiagnostics) = Parse("printmark: 1\nparts:\n  - {id: annex, files: [b.md], appendix: maybe}\n");
        var (cover, coverDiagnostics) = Parse("printmark: 1\nparts:\n  - {id: c, kind: cover, appendix: true}\n  - {id: body, files: [a.md]}\n");

        // Assert
        Assert.Contains(wrongDiagnostics, d => d.Message.Contains("'appendix'", StringComparison.Ordinal));
        Assert.Null(wrong);
        Assert.Contains(coverDiagnostics, d => d.Message.Contains("'appendix' is not valid for a part of kind 'cover'", StringComparison.Ordinal));
        Assert.Null(cover);
    }
}
