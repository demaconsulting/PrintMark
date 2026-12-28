using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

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
    ///     Proves that layering keeps the file and line of every key (a key of a lower level keeps its own place when a map
    ///     merges, a replaced key takes the place of the higher level), that setting a path keeps the places of the other keys
    ///     and gives a created path the place of the new value, and that a copy with line breaks keeps the places.
    /// </summary>
    [Fact]
    public void DocumentMetadata_Layer_Levels_KeepTheFileAndLineOfEveryKey()
    {
        // Arrange: two files, the second one replacing a scalar and merging into a map
        var diagnostics = new List<Diagnostic>();
        var low = DocumentMetadata.FromRoot(YamlReader.Read("title: Low\nco:\n  name: N\n  city: C\n", "low.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);
        var high = DocumentMetadata.FromRoot(YamlReader.Read("\ntitle: High\nco: {city: D}\nlist:\n  - x\n", "high.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);
        Assert.Empty(diagnostics);
        var command = new SourcePlace("--meta", null);

        // Act
        var layered = DocumentMetadata.Layer([low, high]);
        var set = layered.With("co.zip", new MetaScalar("1") { Place = command }).With("list.1", new MetaScalar("y") { Place = command });
        var broken = FieldTemplate.WithLineBreaks(set);

        // Assert
        Assert.Equal(new SourcePlace("high.yaml", 2), PlaceAt(layered, "title"));
        Assert.Equal(new SourcePlace("low.yaml", 3), PlaceAt(layered, "co.name"));
        Assert.Equal(new SourcePlace("high.yaml", 3), PlaceAt(layered, "co.city"));
        Assert.Equal(new SourcePlace("high.yaml", 5), PlaceAt(layered, "list.0"));
        Assert.Equal(new SourcePlace("high.yaml", 3), PlaceAt(layered, "co"));
        Assert.Equal(command, PlaceAt(set, "co.zip"));
        Assert.Equal(new SourcePlace("low.yaml", 3), PlaceAt(set, "co.name"));
        Assert.Equal(command, PlaceAt(set, "list.1"));
        Assert.Equal(new SourcePlace("high.yaml", 4), PlaceAt(broken, "list"));
        Assert.Equal(new SourcePlace("high.yaml", 3), PlaceAt(broken, "co.city"));
    }

    private static SourcePlace? PlaceAt(MetaMap map, string path)
    {
        Assert.True(map.TryGet(path, out var value));
        return value.Place;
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
    ///     Proves that an index within an existing list sets that item or one of its fields and leaves the original tree and
    ///     the other items as they were.
    /// </summary>
    [Fact]
    public void MetaMap_TryWith_IndexWithinList_SetsTheFieldAndKeepsTheOriginal()
    {
        // Arrange: a list of three revisions
        var meta = Meta("revisions:\n  - {version: '1', date: d1}\n  - {version: '2', date: d2}\n  - {version: '3', date: d3}\nkeywords: [a, b]\n");

        // Act
        var fieldSet = meta.TryWith("revisions.1.version", new MetaScalar("2.5"), out var changed, out var reason);
        var itemSet = changed.TryWith("keywords.0", new MetaScalar("z"), out var both, out _);

        // Assert: only the addressed field changed, and the original tree is untouched
        Assert.True(fieldSet);
        Assert.True(itemSet);
        Assert.Null(reason);
        var flat = both.Flatten();
        Assert.Equal("2.5", flat["revisions.1.version"]);
        Assert.Equal("d2", flat["revisions.1.date"]);
        Assert.Equal("1", flat["revisions.0.version"]);
        Assert.Equal("3", flat["revisions.2.version"]);
        Assert.Equal("z", flat["keywords.0"]);
        Assert.Equal("b", flat["keywords.1"]);
        Assert.Equal("2", meta.Flatten()["revisions.1.version"]);
        Assert.Equal("a", meta.Flatten()["keywords.0"]);
    }

    /// <summary>
    ///     Proves that an index equal to the length of a list appends an entry, for a list of maps, an empty list, and a
    ///     list of texts, and that the entries before it stay.
    /// </summary>
    [Fact]
    public void MetaMap_TryWith_IndexEqualToLength_AppendsAnEntry()
    {
        // Arrange
        var meta = Meta("revisions:\n  - {version: '1'}\n  - {version: '2'}\n  - {version: '3'}\nnone: []\nkeywords: [a, b]\n");

        // Act: a fourth revision (version, then date, as an override list applies in order), an entry of an empty list, a third keyword
        Assert.True(meta.TryWith("revisions.3.version", new MetaScalar("4"), out var step1, out _));
        Assert.True(step1.TryWith("revisions.3.date", new MetaScalar("d4"), out var step2, out _));
        Assert.True(step2.TryWith("none.0", new MetaScalar("first"), out var step3, out _));
        Assert.True(step3.TryWith("keywords.2", new MetaScalar("c"), out var result, out var reason));

        // Assert
        Assert.Null(reason);
        var flat = result.Flatten();
        Assert.Equal(4, Assert.IsType<MetaList>(result.Entries["revisions"]).Items.Count);
        Assert.Equal("4", flat["revisions.3.version"]);
        Assert.Equal("d4", flat["revisions.3.date"]);
        Assert.Equal("3", flat["revisions.2.version"]);
        Assert.Equal("first", flat["none.0"]);
        Assert.Equal(["a", "b", "c"], Assert.IsType<MetaList>(result.Entries["keywords"]).Items.Select(item => ((MetaScalar)item).Text));
        Assert.Equal(3, Assert.IsType<MetaList>(meta.Entries["revisions"]).Items.Count);
    }

    /// <summary>
    ///     Proves that index 0 where the key does not exist creates a list with one entry, also below keys that do not
    ///     exist and below an entry that is itself created, and that the root entries stay.
    /// </summary>
    [Fact]
    public void MetaMap_TryWith_AbsentKeyIndexZero_CreatesAListWithOneEntry()
    {
        // Arrange
        var meta = Meta("title: T\n");

        // Act
        Assert.True(meta.TryWith("revisions.0.version", new MetaScalar("1"), out var created, out var reason));
        Assert.True(meta.TryWith("a.b.0.x", new MetaScalar("deep"), out var nested, out _));
        Assert.True(meta.TryWith("grid.0.0.x", new MetaScalar("cell"), out var lists, out _));
        Assert.True(meta.TryWith("keywords.0", new MetaScalar("one"), out var leaf, out _));

        // Assert
        Assert.Null(reason);
        var list = Assert.IsType<MetaList>(created.Entries["revisions"]);
        Assert.Equal("1", ((MetaScalar)((MetaMap)Assert.Single(list.Items)).Entries["version"]).Text);
        Assert.Equal("T", created.Flatten()["title"]);
        Assert.Equal("deep", nested.Flatten()["a.b.0.x"]);
        Assert.Equal("cell", lists.Flatten()["grid.0.0.x"]);
        Assert.IsType<MetaList>(Assert.IsType<MetaList>(lists.Entries["grid"]).Items[0]);
        Assert.Equal("one", ((MetaScalar)Assert.Single(Assert.IsType<MetaList>(leaf.Entries["keywords"]).Items)).Text);
    }

    /// <summary>
    ///     Asserts that an index is refused with a reason that names the node and the cause, that the result is the
    ///     original tree, and that nothing is partly created or replaced.
    /// </summary>
    /// <param name="yaml">The metadata tree.</param>
    /// <param name="path">The dotted path that holds the index.</param>
    /// <param name="expectedReason">The text that the reason must contain.</param>
    private static void AssertIndexRefused(string yaml, string path, string expectedReason)
    {
        // Arrange
        var meta = Meta(yaml);
        var before = meta.Flatten().ToDictionary(pair => pair.Key, pair => pair.Value);

        // Act
        var applied = meta.TryWith(path, new MetaScalar("x"), out var result, out var reason);

        // Assert: refused with the reason; the same tree comes back, so nothing was partly created or replaced
        Assert.False(applied);
        Assert.Contains(expectedReason, reason, StringComparison.Ordinal);
        Assert.Same(meta, result);
        Assert.Equal(before, meta.Flatten().ToDictionary(pair => pair.Key, pair => pair.Value));
        Assert.Equal(meta.Entries.Keys, Meta(yaml).Entries.Keys);
    }

    /// <summary>
    ///     Proves that an index past the end of a list (also of an empty list, and a number too large for an integer) is
    ///     refused with a reason that names the list and the valid range, and that the tree is unchanged.
    /// </summary>
    [Theory]
    [InlineData("revisions: [{version: a}]", "revisions.2.version", "index 2 is past the end of the list 'revisions' (it has 1 items; use 0 to 1, where 1 appends an item)")]
    [InlineData("revisions: []", "revisions.1.version", "index 1 is past the end of the list 'revisions' (it has 0 items; use 0 to 0, where 0 appends an item)")]
    [InlineData("keywords: [a, b]", "keywords.99999999999999999999", "index 99999999999999999999 is past the end of the list 'keywords'")]
    public void MetaMap_TryWith_IndexPastEndOfList_IsRefusedWithReasonAndTreeIsUnchanged(string yaml, string path, string expectedReason) =>
        AssertIndexRefused(yaml, path, expectedReason);

    /// <summary>
    ///     Proves that an index into a text (also the empty text that <c>none</c> gives, and a text below a numeric key or
    ///     a list item) is refused with a reason that names the text, and that the tree is unchanged.
    /// </summary>
    [Theory]
    [InlineData("title: T", "title.0", "'title' holds a text, not a list, so it has no index 0")]
    [InlineData("subtitle: none", "subtitle.0", "'subtitle' holds a text, not a list, so it has no index 0")]
    [InlineData("m: {1: {x: 1}}", "m.1.x.0", "'m.1.x' holds a text, not a list, so it has no index 0")]
    [InlineData("a: [{b: 1}]", "a.0.b.0", "'a.0.b' holds a text, not a list, so it has no index 0")]
    public void MetaMap_TryWith_IndexIntoText_IsRefusedWithReasonAndTreeIsUnchanged(string yaml, string path, string expectedReason) =>
        AssertIndexRefused(yaml, path, expectedReason);

    /// <summary>
    ///     Proves that a numeric segment on a map that does not have that key (also below a numeric key that the map has,
    ///     and at the root) is refused, because an index never creates a map key, and that the tree is unchanged.
    /// </summary>
    [Theory]
    [InlineData("co: {name: N}", "co.0", "'co' is a map with no key '0'; an index cannot be added to a map")]
    [InlineData("co: {1: a}", "co.2", "'co' is a map with no key '2'; an index cannot be added to a map")]
    [InlineData("title: T", "0", "the metadata is a map with no key '0'; an index cannot be added to a map")]
    public void MetaMap_TryWith_NumericSegmentOnMapWithoutKey_IsRefusedWithReasonAndTreeIsUnchanged(string yaml, string path, string expectedReason) =>
        AssertIndexRefused(yaml, path, expectedReason);

    /// <summary>
    ///     Proves that an index above 0 where no key exists (also below keys that do not exist, below a list item, and
    ///     below an existing map) is refused, so that nothing is partly created, and that the tree is unchanged.
    /// </summary>
    [Theory]
    [InlineData("title: T", "revisions.1.version", "'revisions' does not exist, so only index 0 can create the list")]
    [InlineData("m: {1: {x: 1}}", "m.1.y.5.q", "'m.1.y' does not exist, so only index 0 can create the list")]
    [InlineData("a: [{b: 1}]", "a.0.c.3.d", "'a.0.c' does not exist, so only index 0 can create the list")]
    [InlineData("a: {x: 1}", "a.new.5.z", "'a.new' does not exist, so only index 0 can create the list")]
    public void MetaMap_TryWith_NonzeroIndexWhereNothingExists_IsRefusedWithReasonAndTreeIsUnchanged(string yaml, string path, string expectedReason) =>
        AssertIndexRefused(yaml, path, expectedReason);

    /// <summary>
    ///     Proves that a segment that is not a list index on a list (a word, a negative number) is refused with a reason
    ///     that names the list, and that the tree is unchanged.
    /// </summary>
    [Theory]
    [InlineData("keywords: [a, b]", "keywords.x", "'keywords' is a list and 'x' is not a list index")]
    [InlineData("keywords: [a, b]", "keywords.-1", "'keywords' is a list and '-1' is not a list index")]
    public void MetaMap_TryWith_NonNumberSegmentOnList_IsRefusedWithReasonAndTreeIsUnchanged(string yaml, string path, string expectedReason) =>
        AssertIndexRefused(yaml, path, expectedReason);

    /// <summary>
    ///     Proves that a numeric segment that names a key the map already has is just that map key, at any depth and at the
    ///     root: it is set as before, the other keys and the original stay, and no list is made from it.
    /// </summary>
    [Fact]
    public void MetaMap_TryWith_NumericKeyOfExistingMap_SetsThatKey()
    {
        // Arrange: a map with the numeric key 1 (a map of its own), a map with a text under 1, and a root with the key 0
        var meta = Meta("versions: {1: {name: One, date: d1}, 2: {name: Two}}\nco: {1: a}\n0: root\n");

        // Act
        Assert.True(meta.TryWith("versions.1.name", new MetaScalar("Uno"), out var deeper, out var reason));
        Assert.True(meta.TryWith("co.1", new MetaScalar("b"), out var leaf, out _));
        Assert.True(meta.TryWith("0", new MetaScalar("changed"), out var root, out _));

        // Assert: only the named key changed, as a map key, and the original is untouched
        Assert.Null(reason);
        var flat = deeper.Flatten();
        Assert.Equal("Uno", flat["versions.1.name"]);
        Assert.Equal("d1", flat["versions.1.date"]);
        Assert.Equal("Two", flat["versions.2.name"]);
        Assert.IsType<MetaMap>(deeper.Entries["versions"]);
        Assert.Equal("b", leaf.Flatten()["co.1"]);
        Assert.Equal("changed", root.Flatten()["0"]);
        Assert.Equal("One", meta.Flatten()["versions.1.name"]);
        Assert.Equal("a", meta.Flatten()["co.1"]);
    }

    /// <summary>
    ///     Proves that a segment that is not an index keeps its meaning: it creates keys and nested maps, replaces a text by
    ///     a map, and extends an existing map, which is how a path without an index always worked.
    /// </summary>
    [Fact]
    public void MetaMap_TryWith_NonIndexPaths_BehaveAsBefore()
    {
        // Arrange
        var meta = Meta("title: T\nco: {name: N}\n");

        // Act
        Assert.True(meta.TryWith("subject", new MetaScalar("S"), out var added, out _));
        Assert.True(meta.TryWith("a.b.c", new MetaScalar("deep"), out var nested, out _));
        Assert.True(meta.TryWith("co.city", new MetaScalar("C"), out var extended, out _));
        Assert.True(meta.TryWith("title.sub", new MetaScalar("replaced"), out var replaced, out var reason));

        // Assert
        Assert.Null(reason);
        Assert.Equal("S", added.Flatten()["subject"]);
        Assert.Equal("deep", nested.Flatten()["a.b.c"]);
        Assert.Equal(["co.city", "co.name", "title"], extended.Flatten().Keys);
        Assert.Equal(["co.name", "title.sub"], replaced.Flatten().Keys);
        Assert.Equal("T", meta.Flatten()["title"]);
    }

    /// <summary>
    ///     Proves that the public With reports an index that cannot be applied as an argument exception that carries the
    ///     reason, and that it applies an index that can.
    /// </summary>
    [Fact]
    public void MetaMap_With_IndexThatCannotApply_ThrowsArgumentException()
    {
        // Arrange
        var meta = Meta("revisions: [{version: a}]\ntitle: T\n");

        // Act
        var error = Assert.Throws<ArgumentException>(() => meta.With("revisions.3.version", new MetaScalar("x")));
        var appended = meta.With("revisions.1.version", new MetaScalar("b"));

        // Assert
        Assert.Contains("past the end of the list 'revisions'", error.Message, StringComparison.Ordinal);
        Assert.Equal("b", appended.Flatten()["revisions.1.version"]);
        Assert.Throws<ArgumentException>(() => meta.With("title.0", new MetaScalar("x")));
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

    /// <summary>
    ///     Proves that <c>pdf-title</c> is not part of the information that <c>ToPdfInfo</c> maps (it is expanded
    ///     separately), and that the expansion gives nothing without a template.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ExpandPdfTitle_NoTemplate_GivesNothing()
    {
        // Arrange
        var meta = Meta("title: Guide\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var title = DocumentMetadata.ExpandPdfTitle(meta, "Heading", null, false, diagnostics, null);

        // Assert
        Assert.Null(title);
        Assert.Empty(diagnostics);
        Assert.Equal("Guide", DocumentMetadata.ToPdfInfo(meta).Title);
        Assert.Null(DocumentMetadata.ToPdfInfo(meta).PdfTitle);
    }

    /// <summary>
    ///     Proves the expansion of the template: fields of the metadata, a group that disappears with its field, the
    ///     title falling back to the heading, theme constants, and white space collapsed.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ExpandPdfTitle_Template_ExpandsLikeAHeaderCell()
    {
        // Arrange
        var constants = new Dictionary<string, string> { ["company"] = "Example Corp" };
        var diagnostics = new List<Diagnostic>();

        // Act
        var full = DocumentMetadata.ExpandPdfTitle(Meta("docnumber: D-1\ntitle: T\nsubtitle: S\npdf-title: \"{docnumber} {title}{? - {subtitle}}\"\n"), "Heading", null, false, diagnostics, null);
        var group = DocumentMetadata.ExpandPdfTitle(Meta("docnumber: D-1\ntitle: T\npdf-title: \"{docnumber} {title}{? - {subtitle}}\"\n"), "Heading", null, false, diagnostics, null);
        var heading = DocumentMetadata.ExpandPdfTitle(Meta("pdf-title: \"{title}\"\n"), "Heading", null, false, diagnostics, null);
        var constant = DocumentMetadata.ExpandPdfTitle(Meta("title: T\npdf-title: \"{theme.company}   {title}\"\n"), "Heading", constants, false, diagnostics, null);

        // Assert
        Assert.Equal("D-1 T - S", full);
        Assert.Equal("D-1 T", group);
        Assert.Equal("Heading", heading);
        Assert.Equal("Example Corp T", constant);
        Assert.Empty(diagnostics);
    }
}
