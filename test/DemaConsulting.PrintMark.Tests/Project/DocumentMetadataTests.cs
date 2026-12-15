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
    ///     Proves that the front matter blocks of several files are read as the lowest level of the metadata, in order, a
    ///     broken block being a warning at its line in its file, so that a project and plain files read them the same way.
    /// </summary>
    [Fact]
    public void DocumentMetadata_FrontMatterLevels_Blocks_AreReadInOrderWithWarnings()
    {
        // Arrange: two good blocks that share a key, and a broken one (a list root)
        FrontMatter[] blocks =
        [
            new("one.md", "title: One\nauthor: A\n", 1),
            new("two.md", "title: Two\n", 1),
            new("three.md", "- not a map\n", 1)
        ];
        var diagnostics = new List<Diagnostic>();

        // Act
        var levels = DocumentMetadata.FrontMatterLevels(blocks, diagnostics);
        var layered = DocumentMetadata.Layer(levels);

        // Assert: one level per block, the later block wins, and the broken block is one warning that names its file
        Assert.Equal(3, levels.Count);
        Assert.Equal("Two", DocumentMetadata.TextOf(layered, "title"));
        Assert.Equal("A", DocumentMetadata.TextOf(layered, "author"));
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, "three.md"), (warning.Severity, warning.Source));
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
    ///     Proves that a null path is rejected and that list-index boundaries are respected: an index past the end, a negative
    ///     index, and a non-numeric segment on a list find nothing, and the last index is found.
    /// </summary>
    [Fact]
    public void DocumentMetadata_TryGet_PathBoundaries_NullThrowsAndOutOfRangeFindsNothing()
    {
        // Arrange
        var meta = Meta("author: [A, B]\n");

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => meta.TryGet(null!, out _));
        Assert.True(meta.TryGet("author.1", out var last));
        Assert.Equal("B", Assert.IsType<MetaScalar>(last).Text);
        Assert.False(meta.TryGet("author.2", out _));
        Assert.False(meta.TryGet("author.-1", out _));
        Assert.False(meta.TryGet("author.first", out _));
        Assert.False(meta.TryGet("author.", out _));
    }

    /// <summary>
    ///     Proves that the entries of a map are kept in the order they were first added, through creation, merging, and
    ///     setting a path, and that a key that is set again keeps its place (finding DocumentMetadata#3).
    /// </summary>
    [Fact]
    public void MetaMap_Entries_KeepFirstAddedOrderThroughMergeAndWith()
    {
        // Arrange: keys that no sort order or hash order would give in this sequence
        var meta = new MetaMap(
        [
            new KeyValuePair<string, MetaValue>("zeta", new MetaScalar("1")),
            new KeyValuePair<string, MetaValue>("alpha", new MetaScalar("2")),
            new KeyValuePair<string, MetaValue>("mid", new MetaScalar("3")),
            new KeyValuePair<string, MetaValue>("zeta", new MetaScalar("4"))
        ]);

        // Act
        var merged = meta.Merge(new MetaMap([new KeyValuePair<string, MetaValue>("beta", new MetaScalar("5")), new KeyValuePair<string, MetaValue>("alpha", new MetaScalar("6"))]));
        var changed = merged.With("zeta", new MetaScalar("7")).With("omega", new MetaScalar("8"));

        // Assert
        Assert.Equal(["zeta", "alpha", "mid"], meta.Entries.Keys);
        Assert.Equal("4", Assert.IsType<MetaScalar>(meta.Entries["zeta"]).Text);
        Assert.Equal(["zeta", "alpha", "mid", "beta"], merged.Entries.Keys);
        Assert.Equal(["zeta", "alpha", "mid", "beta", "omega"], changed.Entries.Keys);
    }

    /// <summary>
    ///     Proves the blank and precedence fallbacks of the PDF information: the subject falls back to the description and the
    ///     language to <c>lang</c> when the first is missing or blank, a blank title and author give nothing, and the
    ///     preferred key wins when both are set.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ToPdfInfo_BlankAndPrecedence_FallBackInOrder()
    {
        // Arrange
        var blank = Meta("title: \"  \"\nsubject: \"\"\ndescription: Fallback\nlanguage: \" \"\nlang: fr-FR\nauthor: [\"\", \"  \"]\n");
        var both = Meta("subject: Preferred\ndescription: Other\nlanguage: de-DE\nlang: fr-FR\n");

        // Act
        var blankInfo = DocumentMetadata.ToPdfInfo(blank);
        var bothInfo = DocumentMetadata.ToPdfInfo(both);

        // Assert
        Assert.Null(blankInfo.Title);
        Assert.Null(blankInfo.Author);
        Assert.Equal("Fallback", blankInfo.Subject);
        Assert.Equal("fr-FR", blankInfo.Language);
        Assert.Equal("Preferred", bothInfo.Subject);
        Assert.Equal("de-DE", bothInfo.Language);
    }

    /// <summary>
    ///     Proves that every supported shape of the author maps to the names: one text, a list of texts, a list of maps with a
    ///     name, one map with a name, and a mixed list in which blank and nameless entries are skipped.
    /// </summary>
    [Theory]
    [InlineData("author: A. Writer\n", "A. Writer")]
    [InlineData("author: [A. Writer, B. Editor]\n", "A. Writer, B. Editor")]
    [InlineData("author: [{name: A. Writer}, {name: B. Editor, role: Editor}]\n", "A. Writer, B. Editor")]
    [InlineData("author: {name: A. Writer}\n", "A. Writer")]
    [InlineData("author: [A. Writer, {role: Nameless}, \"\", {name: B. Editor}]\n", "A. Writer, B. Editor")]
    public void DocumentMetadata_ToPdfInfo_AuthorShapes_MapToNames(string yaml, string expected)
    {
        // Act
        var info = DocumentMetadata.ToPdfInfo(Meta(yaml));

        // Assert
        Assert.Equal(expected, info.Author);
    }
}
