using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the DocumentMetadata unit and the public MetaValue tree: lookup, flattening, layering, command-line
///     paths, the PDF information mapping, and the front matter that the parser surfaces.
/// </summary>
public class DocumentMetadataTests
{
    /// <summary>
    ///     Reads YAML into a metadata map.
    /// </summary>
    private static MetaMap Meta(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var root = YamlReader.Read(yaml, "m.yaml", diagnostics);
        Assert.Empty(diagnostics);
        return DocumentMetadata.FromRoot(root, diagnostics, DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that dotted paths reach map keys and list indexes, and that missing paths are reported.
    /// </summary>
    [Fact]
    public void DocumentMetadata_TryGet_DottedPath_FindsNestedValues()
    {
        // Arrange: a tree with a list of maps
        var meta = Meta("title: T\nauthor:\n  - {name: A. Writer, role: Author}\n  - {name: B. Editor}\n");

        // Act / Assert: nested lookups succeed and carry the origin; missing ones fail
        Assert.True(meta.TryGet("author.1.name", out var value));
        var scalar = Assert.IsType<MetaScalar>(value);
        Assert.Equal("B. Editor", scalar.Text);
        Assert.Equal("m.yaml", scalar.Origin);
        Assert.False(meta.TryGet("author.2.name", out _));
        Assert.False(meta.TryGet("title.x", out _));
        Assert.True(meta.TryGet(string.Empty, out var self));
        Assert.Same(meta, self);
    }

    /// <summary>
    ///     Proves that Flatten gives every scalar by sorted dotted path.
    /// </summary>
    [Fact]
    public void DocumentMetadata_Flatten_Tree_GivesSortedDottedPaths()
    {
        // Arrange / Act
        var flat = Meta("b: 2\na:\n  - x\n  - {k: v}\n").Flatten();

        // Assert
        Assert.Equal(["a.0", "a.1.k", "b"], flat.Keys);
        Assert.Equal("v", flat["a.1.k"]);
    }

    /// <summary>
    ///     Proves that layering merges maps by key and replaces scalars and lists, with the later level winning.
    /// </summary>
    [Fact]
    public void DocumentMetadata_Layer_Levels_MergeMapsAndReplaceScalarsAndLists()
    {
        // Arrange: three levels
        var low = Meta("title: Low\nkeywords: [a, b]\nco: {name: N, city: C}\n");
        var mid = Meta("title: Mid\nco: {city: D}\n");
        var high = Meta("keywords: [z]\n");

        // Act
        var result = DocumentMetadata.Layer([low, mid, high]).Flatten();

        // Assert: title from mid, keywords list replaced, map merged by key
        Assert.Equal("Mid", result["title"]);
        Assert.Equal("z", result["keywords.0"]);
        Assert.False(result.ContainsKey("keywords.1"));
        Assert.Equal("N", result["co.name"]);
        Assert.Equal("D", result["co.city"]);
    }

    /// <summary>
    ///     Proves that With sets nested paths, creating maps and addressing list items.
    /// </summary>
    [Fact]
    public void MetaMap_With_DottedPath_SetsNestedValueWithoutChangingOriginal()
    {
        // Arrange
        var meta = Meta("author: [{name: A}]\n");

        // Act
        var changed = meta.With("author.0.name", new MetaScalar("Z")).With("a.b.c", new MetaScalar("deep"));

        // Assert: new tree changed, original untouched
        Assert.Equal("Z", changed.Flatten()["author.0.name"]);
        Assert.Equal("deep", changed.Flatten()["a.b.c"]);
        Assert.Equal("A", meta.Flatten()["author.0.name"]);
        Assert.Throws<ArgumentException>(() => meta.With("a..b", new MetaScalar("x")));
    }

    /// <summary>
    ///     Proves that the plain word none becomes empty text and the empty-file root is an empty map.
    /// </summary>
    [Fact]
    public void DocumentMetadata_FromYaml_NoneKeyword_BecomesEmptyText()
    {
        // Act
        var meta = Meta("subtitle: none\n");

        // Assert
        Assert.Equal(string.Empty, Assert.IsType<MetaScalar>(meta.Entries["subtitle"]).Text);
        Assert.Empty(DocumentMetadata.FromRoot(null, [], DiagnosticSeverity.Error).Entries);
    }

    /// <summary>
    ///     Proves that a metadata root that is not a map is reported.
    /// </summary>
    [Fact]
    public void DocumentMetadata_FromRoot_ListRoot_ReportsProblem()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var root = YamlReader.Read("- a\n", "m.yaml", diagnostics);

        // Act
        var meta = DocumentMetadata.FromRoot(root, diagnostics, DiagnosticSeverity.Warning);

        // Assert
        Assert.Empty(meta.Entries);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
    }

    /// <summary>
    ///     Proves the mapping of metadata to PDF information for lists, maps, and fallbacks.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ToPdfInfo_StructuredMetadata_MapsToInfo()
    {
        // Arrange
        var meta = Meta("title: Guide\nauthor: [{name: A. Writer}, B. Editor]\ndescription: About it\nkeywords: [x, y]\nlang: de-DE\n");

        // Act
        var info = DocumentMetadata.ToPdfInfo(meta);

        // Assert
        Assert.Equal("Guide", info.Title);
        Assert.Equal("A. Writer, B. Editor", info.Author);
        Assert.Equal("About it", info.Subject);
        Assert.Equal(["x", "y"], info.Keywords);
        Assert.Equal("de-DE", info.Language);
    }

    /// <summary>
    ///     Proves that comma-separated keywords and absent fields are handled.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ToPdfInfo_ScalarKeywordsAndNothingElse_MapsKeywordsOnly()
    {
        // Act
        var info = DocumentMetadata.ToPdfInfo(Meta("keywords: \"a, b ,c\"\n"));

        // Assert
        Assert.Equal(["a", "b", "c"], info.Keywords);
        Assert.Null(info.Title);
        Assert.Null(info.Author);
        Assert.Null(info.Language);
    }

    /// <summary>
    ///     Proves that the parser surfaces front matter with the line offset and still skips it as content.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FrontMatter_SurfacedWithOffsetAndNotPrinted()
    {
        // Arrange: a source with front matter on lines 1-4 and a heading on line 5
        var source = new MarkdownSource("a.md", "---\ntitle: T\nsubtitle: S\n---\n# Head\n");

        // Act
        var result = MarkdownParser.Parse([source, new MarkdownSource("b.md", "No front matter.\n")]);

        // Assert: one block, offset 1 (line 1 of the text is line 2 of the file), document has only the heading and text
        var front = Assert.Single(result.FrontMatter);
        Assert.Equal("a.md", front.Source);
        Assert.Equal(1, front.LineOffset);
        Assert.Contains("title: T", front.Text, StringComparison.Ordinal);
        Assert.Equal(2, result.Document.Blocks.Count);
    }
}
