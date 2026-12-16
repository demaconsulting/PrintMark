using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Tests of the generated parts (table of contents, list of figures, list of tables) in project files and Pandoc
///     defaults.
/// </summary>
public class TocPartTests
{
    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Parse(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, "p/printmark.yaml", diagnostics));
        return (ProjectFile.Parse(root, "p/printmark.yaml", diagnostics), diagnostics);
    }

    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Import(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, "defaults.yaml", diagnostics));
        return (PandocImport.Parse(root, "defaults.yaml", diagnostics), diagnostics);
    }

    /// <summary>
    ///     Proves that the three generated kinds parse with their keys and no diagnostic.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_GeneratedParts_ReadKindsAndKeys()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            page-runs:
              front: {style: lower-roman}
            parts:
              - {id: toc, kind: toc, run: front, title: Contents, depth: 2, template: toc, start: next, restart: true}
              - {id: lof, kind: list-of-figures, run: front, title: Figures}
              - {id: lot, kind: list-of-tables}
              - {id: body, files: [a.md]}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Toc, PartKind.ListOfFigures, PartKind.ListOfTables, PartKind.Content], model.Parts.Select(p => p.Kind));
        Assert.All(model.Parts.Take(3), part => Assert.True(part.Kind.IsGenerated()));
        Assert.False(model.Parts[3].Kind.IsGenerated());
        var toc = model.Parts[0];
        Assert.Equal(("Contents", 2, "toc", PartStart.Next, true, "front"), (toc.Title, toc.Depth, toc.Template, toc.Start, toc.Restart, toc.Run));
        Assert.Equal("Figures", model.Parts[1].Title);
        Assert.Null(model.Parts[2].Title);
        Assert.Null(model.Parts[2].Depth);
    }

    /// <summary>
    ///     Proves that a depth outside 1 to 6 is an error.
    /// </summary>
    [Theory]
    [InlineData(9)]
    [InlineData(0)]
    public void ProjectFile_Parse_TocDepthOutOfRange_IsError(int depth)
    {
        // Act
        var (model, diagnostics) = Parse($"printmark: 1\nparts:\n  - {{id: t, kind: toc, depth: {depth}}}\n  - {{id: b, files: [a.md]}}\n");

        // Assert
        Assert.Null(model);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that keys that belong to other kinds are errors that name the kind.
    /// </summary>
    [Theory]
    [InlineData("kind: toc, files: [a.md]", "The key 'files' is not valid for a part of kind 'toc'")]
    [InlineData("kind: list-of-tables, depth: 2", "The key 'depth' is not valid for a part of kind 'list-of-tables'")]
    public void ProjectFile_Parse_KeyNotValidForKind_IsError(string part, string expected)
    {
        // Act
        var (model, diagnostics) = Parse($"printmark: 1\nparts:\n  - {{id: t, {part}}}\n  - {{id: b, files: [a.md]}}\n");

        // Assert
        Assert.Null(model);
        Assert.Contains(diagnostics, d => d.Message.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the top-level <c>toc</c> supplies the depth and title that a toc part leaves out, and that a part wins.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_TopLevelToc_SuppliesDefaults()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            toc: {depth: 2, title: Chapters}
            parts:
              - {id: a, kind: toc}
              - {id: b, kind: toc, depth: 4, title: Other}
              - {id: lot, kind: list-of-tables}
              - {id: body, files: [a.md]}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert: the list keeps its own (default) title
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal((2, "Chapters"), (model.TocDepth, model.TocTitle));
        Assert.Equal((2, "Chapters"), (model.Parts[0].Depth, model.Parts[0].Title));
        Assert.Equal((4, "Other"), (model.Parts[1].Depth, model.Parts[1].Title));
        Assert.Null(model.Parts[2].Title);
    }

    /// <summary>
    ///     Proves that an unknown key below <c>toc</c> and a bad depth are reported.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_TopLevelTocBadKeys_AreReported()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\ntoc: {depth: 7, color: red}\nfiles: [a.md]\n");

        // Assert
        Assert.Null(model);
        Assert.True(diagnostics.Count >= 2);
    }

    /// <summary>
    ///     Proves that Pandoc <c>table-of-contents</c> and <c>toc-depth</c> make a toc part in front of the body, with no
    ///     diagnostic.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_TableOfContentsAndDepth_MakeTocPartBeforeBody()
    {
        // Act
        var (model, diagnostics) = Import("input-files: [a.md]\ntable-of-contents: true\ntoc-depth: 2\n");

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));
        Assert.Equal(2, model.Parts[0].Depth);
    }

    /// <summary>
    ///     Proves that <c>toc: true</c> works like <c>table-of-contents</c>, <c>false</c> adds no part, and a bad depth is an error.
    /// </summary>
    [Fact]
    public void PandocImport_Parse_TocForms_AreHandled()
    {
        // Act
        var (viaToc, _) = Import("input-files: [a.md]\ntoc: true\n");
        var (off, offDiagnostics) = Import("input-files: [a.md]\ntable-of-contents: false\ntoc-depth: 3\n");
        var (bad, badDiagnostics) = Import("input-files: [a.md]\ntable-of-contents: true\ntoc-depth: 12\n");

        // Assert
        Assert.NotNull(viaToc);
        Assert.Equal(PartKind.Toc, viaToc.Parts[0].Kind);
        Assert.Null(viaToc.Parts[0].Depth);
        Assert.NotNull(off);
        Assert.Empty(offDiagnostics);
        Assert.Equal([PartKind.Content], off.Parts.Select(p => p.Kind));
        Assert.Null(bad);
        Assert.Contains(badDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that the <c>toc</c> key of a part is read for the three kinds that hold headings, that a part without it
    ///     is listed, and that the value false is what hides it.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_PartTocKey_ReadsContentSignatoriesAndRevisions()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            parts:
              - {id: a, files: [a.md], toc: false}
              - {id: b, files: [b.md], toc: true}
              - {id: c, files: [c.md]}
              - {id: s, kind: signatories, toc: false}
              - {id: r, kind: revisions, toc: false}
              - {id: r2, kind: revisions}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([false, true, true, false, false, true], model.Parts.Select(p => p.InToc));
    }

    /// <summary>
    ///     Proves that the <c>toc</c> key on a table of contents, a list, a cover, or a back cover is an error that names
    ///     the kind and the line, and that a value that is not true or false is an error at its line.
    /// </summary>
    [Theory]
    [InlineData("toc")]
    [InlineData("list-of-figures")]
    [InlineData("list-of-tables")]
    [InlineData("cover")]
    [InlineData("back-cover")]
    public void ProjectFile_Parse_PartTocKey_OnOtherKinds_IsError(string kind)
    {
        // Act
        var (_, diagnostics) = Parse($"printmark: 1\nparts:\n  - {{id: p, kind: {kind}, toc: false}}\n  - {{id: b, files: [a.md]}}\n");
        var (_, wrong) = Parse("printmark: 1\nparts:\n  - {id: p, files: [a.md], toc: 0}\n");

        // Assert
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(3, error.Line);
        Assert.Contains($"'toc' is not valid for a part of kind '{kind}'", error.Message.Replace("The key ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        var wrongValue = Assert.Single(wrong, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(3, wrongValue.Line);
        Assert.Contains("'toc' must be true or false", wrongValue.Message, StringComparison.Ordinal);
    }
}
