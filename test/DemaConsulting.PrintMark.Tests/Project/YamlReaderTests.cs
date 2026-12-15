using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the YamlReader unit and the YamlBinder helper: the restricted YAML subset, its positions, its
///     caps, and the unknown-key warning.
/// </summary>
public class YamlReaderTests
{
    /// <summary>
    ///     Reads text and returns the node and the diagnostics.
    /// </summary>
    private static (YamlNode? Node, List<Diagnostic> Diagnostics) Read(string text, int lineOffset = 0, DiagnosticSeverity severity = DiagnosticSeverity.Error)
    {
        var diagnostics = new List<Diagnostic>();
        var node = YamlReader.Read(text, "test.yaml", diagnostics, lineOffset, severity);
        return (node, diagnostics);
    }

    /// <summary>
    ///     Proves that a map is read with its scalars, quoting, and positions.
    /// </summary>
    [Fact]
    public void YamlReader_Read_SimpleMap_GivesScalarsWithPositions()
    {
        // Arrange: a map with a plain, a quoted, and a nested value on known lines
        const string text = "a: 1\nb: \"two\"\nc:\n  d: x\n";

        // Act: read it
        var (node, diagnostics) = Read(text);

        // Assert: shape, quoting, and lines
        Assert.Empty(diagnostics);
        var map = Assert.IsType<YamlMap>(node);
        Assert.Equal(["a", "b", "c"], map.Entries.Select(e => e.Key));
        Assert.Equal([1, 2, 3], map.Entries.Select(e => e.Line));
        var a = Assert.IsType<YamlScalar>(map.Find("a")!.Value);
        Assert.True(a.IsPlain);
        Assert.Equal("1", a.Value);
        var b = Assert.IsType<YamlScalar>(map.Find("b")!.Value);
        Assert.False(b.IsPlain);
        var d = Assert.IsType<YamlMap>(map.Find("c")!.Value).Entries[0];
        Assert.Equal(4, d.Line);
        Assert.Equal("test.yaml", d.Value.Source);
    }

    /// <summary>
    ///     Proves that the plain word none is preserved while the quoted word is ordinary text.
    /// </summary>
    [Fact]
    public void YamlReader_Read_NoneKeyword_PreservedOnlyWhenPlain()
    {
        // Arrange / Act: a plain none and a quoted none
        var (node, diagnostics) = Read("a: none\nb: \"none\"\n");

        // Assert: only the plain one is the keyword
        Assert.Empty(diagnostics);
        var map = Assert.IsType<YamlMap>(node);
        Assert.True(Assert.IsType<YamlScalar>(map.Find("a")!.Value).IsNone);
        Assert.False(Assert.IsType<YamlScalar>(map.Find("b")!.Value).IsNone);
    }

    /// <summary>
    ///     Proves that every null spelling is rejected with the advice to use none, and a quoted null is text.
    /// </summary>
    [Theory]
    [InlineData("a:\n")]
    [InlineData("a: ~\n")]
    [InlineData("a: null\n")]
    [InlineData("a: Null\n")]
    [InlineData("a: NULL\n")]
    public void YamlReader_Read_NullValue_IsRejectedWithAdvice(string text)
    {
        // Act: read the null
        var (node, diagnostics) = Read(text);

        // Assert: PM0012 on line 1 that mentions none
        Assert.Null(node);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(1, diagnostic.Line);
        Assert.Contains("none", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every plain null spelling is rejected as a map key too, not only as a value, while the same word
    ///     quoted is an ordinary text key (finding YamlReader#2).
    /// </summary>
    [Theory]
    [InlineData("~: 1\n")]
    [InlineData("null: 1\n")]
    [InlineData("Null: 1\n")]
    [InlineData("NULL: 1\n")]
    [InlineData("x: 0\n~: 1\n")]
    public void YamlReader_Read_NullKey_IsRejected(string text)
    {
        // Act
        var (node, diagnostics) = Read(text);

        // Assert: one PM0012 error that names a null key
        Assert.Null(node);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error), (diagnostic.Code, diagnostic.Severity));
        Assert.Contains("null", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(text.Count(c => c == '\n'), diagnostic.Line);
    }

    /// <summary>
    ///     Proves that a quoted null word as a key is text.
    /// </summary>
    [Theory]
    [InlineData("\"Null\": 1\n", "Null")]
    [InlineData("'NULL': 1\n", "NULL")]
    [InlineData("\"null\": 1\n", "null")]
    public void YamlReader_Read_QuotedNullKey_IsText(string text, string key)
    {
        // Act
        var (node, diagnostics) = Read(text);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(key, Assert.IsType<YamlMap>(node).Entries[0].Key);
    }

    /// <summary>
    ///     Proves that a quoted null word is kept as text.
    /// </summary>
    [Fact]
    public void YamlReader_Read_QuotedNull_IsText()
    {
        // Act: read a quoted null
        var (node, diagnostics) = Read("a: \"null\"\n");

        // Assert: no problem
        Assert.Empty(diagnostics);
        Assert.Equal("null", Assert.IsType<YamlScalar>(Assert.IsType<YamlMap>(node).Entries[0].Value).Value);
    }

    /// <summary>
    ///     Proves that anchors, aliases, tags, and merge keys are rejected with their line.
    /// </summary>
    [Theory]
    [InlineData("a: &x 1\n", 1, "Anchors")]
    [InlineData("a: &x 1\nb: *x\n", 1, "Anchors")]
    [InlineData("a: !!str 1\n", 1, "Tags")]
    [InlineData("x:\n  y: 1\nz:\n  <<: {q: 1}\n", 4, "Merge")]
    [InlineData("a: [1]\nb: *missing\n", 2, "")]
    public void YamlReader_Read_ForbiddenConstruct_IsRejected(string text, int line, string word)
    {
        // Act: read the construct
        var (node, diagnostics) = Read(text);

        // Assert: one PM0012 error at the right line
        Assert.Null(node);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostic.Code);
        Assert.Equal(line, diagnostic.Line);
        Assert.Contains(word, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a duplicate key is rejected at the second occurrence.
    /// </summary>
    [Fact]
    public void YamlReader_Read_DuplicateKey_IsRejectedAtSecondKey()
    {
        // Act: read a map with a repeated key
        var (node, diagnostics) = Read("a: 1\nb: 2\na: 3\n");

        // Assert: the third line is blamed
        Assert.Null(node);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(3, diagnostic.Line);
        Assert.Contains("'a'", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that hostile nesting is stopped by the depth cap without exhausting the stack.
    /// </summary>
    [Theory]
    [InlineData(100_000, "[", "")]
    [InlineData(100_000, "{a: ", "")]
    public void YamlReader_Read_VeryDeepNesting_IsRejectedByDepthCap(int count, string open, string close)
    {
        // Arrange: a hundred thousand opening brackets
        var text = string.Concat(Enumerable.Repeat(open, count)) + close;

        // Act: read it
        var (node, diagnostics) = Read(text);

        // Assert: rejected (by the cap or as malformed), never a crash
        Assert.Null(node);
        Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that nesting at the limit is accepted and one more level is rejected.
    /// </summary>
    [Fact]
    public void YamlReader_Read_DepthAtLimit_AcceptedAndOneMoreRejected()
    {
        // Arrange: exactly 32 and 33 nested lists
        var atLimit = string.Concat(Enumerable.Repeat("[", YamlReader.MaxDepth)) + string.Concat(Enumerable.Repeat("]", YamlReader.MaxDepth));
        var over = "[" + atLimit + "]";

        // Act / Assert: the first reads, the second reports the cap
        Assert.NotNull(Read(atLimit).Node);
        var (node, diagnostics) = Read(over);
        Assert.Null(node);
        Assert.Contains("deeper", Assert.Single(diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the three limits are inclusive: exactly the limit is accepted (text of 1,048,576 characters, 50,000
    ///     nodes, 32 levels) and one more is rejected (finding Project#2, work item A-4).
    /// </summary>
    [Fact]
    public void YamlReader_Read_LimitsAreInclusive_ExactlyTheLimitIsAccepted()
    {
        // Arrange: a comment of exactly the size cap, a list of exactly the node cap (the list counts as one node), and the depth cap
        var sizeAtLimit = "#" + new string('x', YamlReader.MaxTextLength - 1);
        var nodesAtLimit = "[" + string.Join(',', Enumerable.Repeat("1", YamlReader.MaxNodes - 1)) + "]";
        var depthAtLimit = string.Concat(Enumerable.Repeat("[", YamlReader.MaxDepth)) + string.Concat(Enumerable.Repeat("]", YamlReader.MaxDepth));

        // Act
        var size = Read(sizeAtLimit);
        var nodes = Read(nodesAtLimit);
        var depth = Read(depthAtLimit);

        // Assert: the numbers are the documented ones, and nothing at the limit is reported
        Assert.Equal((1_048_576, 50_000, 32), (YamlReader.MaxTextLength, YamlReader.MaxNodes, YamlReader.MaxDepth));
        Assert.Empty(size.Diagnostics);
        Assert.Empty(nodes.Diagnostics);
        Assert.Equal(YamlReader.MaxNodes - 1, Assert.IsType<YamlSequence>(nodes.Node).Items.Count);
        Assert.Empty(depth.Diagnostics);
    }

    /// <summary>
    ///     Proves that a document with tags, anchors, nulls, and the limits all fails with the same code and a line, so
    ///     that every rejection class of the hostile-input requirement is visible in one place.
    /// </summary>
    [Fact]
    public void YamlReader_Read_EveryRejectionClass_ReportsPM0012WithALine()
    {
        // Arrange: one hostile text per class
        var texts = new[]
        {
            "a: !!binary x\n",
            "a: &x 1\n",
            "a: *x\n",
            "a: ~\n",
            "~: 1\n",
            "<<: {a: 1}\n",
            "a: 1\na: 2\n",
            "#" + new string('x', YamlReader.MaxTextLength),
            "[" + string.Join(',', Enumerable.Repeat("1", YamlReader.MaxNodes)) + "]",
            string.Concat(Enumerable.Repeat("[", YamlReader.MaxDepth + 1)) + string.Concat(Enumerable.Repeat("]", YamlReader.MaxDepth + 1))
        };

        // Act / Assert
        foreach (var text in texts)
        {
            var (node, diagnostics) = Read(text);
            Assert.Null(node);
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error), (diagnostic.Code, diagnostic.Severity));
            Assert.True(diagnostic.Line > 0);
        }
    }

    /// <summary>
    ///     Proves that more than the node cap is rejected.
    /// </summary>
    [Fact]
    public void YamlReader_Read_TooManyNodes_IsRejected()
    {
        // Arrange: a list with more items than the cap
        var text = "[" + string.Join(',', Enumerable.Repeat("1", YamlReader.MaxNodes + 1)) + "]";

        // Act: read it
        var (node, diagnostics) = Read(text);

        // Assert: the cap is reported
        Assert.Null(node);
        Assert.Contains("nodes", Assert.Single(diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text over the size cap is rejected before parsing.
    /// </summary>
    [Fact]
    public void YamlReader_Read_TextOverSizeCap_IsRejected()
    {
        // Arrange: a comment line longer than the cap
        var text = "#" + new string('x', YamlReader.MaxTextLength);

        // Act: read it
        var (node, diagnostics) = Read(text);

        // Assert: the size is reported
        Assert.Null(node);
        Assert.Contains("larger", Assert.Single(diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that malformed input that makes the scanner throw a plain InvalidOperationException is reported.
    /// </summary>
    [Fact]
    public void YamlReader_Read_MalformedFlowCollection_IsReportedNotThrown()
    {
        // Act: the input that the YAML scanner is known to reject unusually
        var (node, diagnostics) = Read("a: [1, 2\nb: : :\n");

        // Assert: a diagnostic, no exception
        Assert.Null(node);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that empty text gives no node and no problem.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    [InlineData("---\n---\n")]
    public void YamlReader_Read_EmptyText_GivesNoNodeAndNoProblem(string text)
    {
        // Act: read it
        var (node, diagnostics) = Read(text);

        // Assert: nothing
        Assert.Null(node);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the metadata file style (a block between two markers) reads the block, and that a second
    ///     document with content is an error.
    /// </summary>
    [Fact]
    public void YamlReader_Read_MarkerBlock_ReadsFirstDocumentOnly()
    {
        // Act: a title.txt style block, then one with a second real document
        var (block, blockDiagnostics) = Read("---\ntitle: T\n---\n");
        var (_, extraDiagnostics) = Read("---\ntitle: T\n---\nother: 1\n");

        // Assert: the block is a map; the extra document is a PM0012 error
        Assert.Empty(blockDiagnostics);
        Assert.Equal("title", Assert.IsType<YamlMap>(block).Entries[0].Key);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, Assert.Single(extraDiagnostics).Code);
    }

    /// <summary>
    ///     Proves that the line offset and severity apply to nodes and diagnostics (front matter use).
    /// </summary>
    [Fact]
    public void YamlReader_Read_WithOffsetAndWarningSeverity_ShiftsLinesAndSeverity()
    {
        // Act: a valid map and a broken one with an offset of ten lines
        var (node, _) = Read("a: 1\n", lineOffset: 10);
        var (_, diagnostics) = Read("a:\n", lineOffset: 10, severity: DiagnosticSeverity.Warning);

        // Assert: node line 11; diagnostic line 11 and Warning
        Assert.Equal(11, Assert.IsType<YamlMap>(node).Entries[0].Line);
        Assert.Equal(11, diagnostics[0].Line);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostics[0].Severity);
    }

    /// <summary>
    ///     Proves that unknown keys are warned about with a suggestion, and that x- keys are free.
    /// </summary>
    [Fact]
    public void YamlBinder_CheckKeys_UnknownKey_WarnsWithSuggestionAndSkipsFreeForm()
    {
        // Arrange: a map with a typo, a far-off key, and a free-form key
        var (node, _) = Read("outputs: a\nunrelated-setting-name: b\nx-note: c\noutput: d\n");
        var diagnostics = new List<Diagnostic>();

        // Act: check against the known keys
        new YamlBinder(diagnostics).CheckKeys((YamlMap)node!, ["output", "language"], "the project file");

        // Assert: two warnings with lines; only the typo has a suggestion
        Assert.Equal([DiagnosticCodes.UnknownKey, DiagnosticCodes.UnknownKey], diagnostics.Select(d => d.Code));
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Equal([1, 2], diagnostics.Select(d => d.Line));
        Assert.Contains("Did you mean 'output'?", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Did you mean", diagnostics[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown key is attributed to the file in which it was written, also when its map was merged from
    ///     the maps of two files (as the layers of several theme files are): the merged map carries the name of the last
    ///     file, the entries keep their own.
    /// </summary>
    [Fact]
    public void YamlBinder_CheckKeys_MergedMapOfTwoFiles_NamesTheFileOfEachKey()
    {
        // Arrange: a typo in the first file (line 2) and one in the second (line 1), in a map that carries the second name
        var diagnostics = new List<Diagnostic>();
        var first = (YamlMap)YamlReader.Read("output: a\nbogus-one: b\n", "first.yaml", diagnostics)!;
        var second = (YamlMap)YamlReader.Read("bogus-two: c\n", "second.yaml", diagnostics)!;
        var merged = new YamlMap(second.Source, 1, 1, [.. first.Entries, .. second.Entries]);

        // Act
        new YamlBinder(diagnostics).CheckKeys(merged, ["output", "language"], "the theme");

        // Assert: each warning has the file and the line of its key
        Assert.Equal(
            [("first.yaml", 2), ("second.yaml", 1)],
            diagnostics.Select(d => (d.Source ?? string.Empty, d.Line ?? 0)));
    }

    /// <summary>
    ///     Proves that the typed access of the binder gives the value in the right shape, and reports a value of a wrong
    ///     shape as an error at the place of the value, with the name of the setting.
    /// </summary>
    [Fact]
    public void YamlBinder_TypedAccess_WrongShapes_AreReportedAtThePlace()
    {
        // Arrange: a map with one value of each shape, written so that the lines are 1 to 7
        var (node, _) = Read("flag: true\ntext: hello\ncount: 3\nlist: [a, b]\nmap: {k: v}\nquoted: \"true\"\nbig: 99\n");
        var map = (YamlMap)node!;
        var diagnostics = new List<Diagnostic>();
        var binder = new YamlBinder(diagnostics);

        // Act
        var good = (binder.AsBool(map.Find("flag")!.Value, "'flag'"), binder.AsText(map.Find("text")!.Value, "'text'"), binder.AsInt(map.Find("count")!.Value, "'count'", 1, 5));
        var texts = binder.AsTextList(map.Find("list")!.Value, "'list'");
        var single = binder.AsTextList(map.Find("text")!.Value, "'text'");
        var wrong = new object?[]
        {
            binder.AsBool(map.Find("quoted")!.Value, "'quoted'"),
            binder.AsInt(map.Find("big")!.Value, "'big'", 1, 5),
            binder.AsText(map.Find("list")!.Value, "'list'"),
            binder.AsMap(map.Find("text")!.Value, "'text'"),
            binder.AsSequence(map.Find("map")!.Value, "'map'")
        };

        // Assert
        Assert.Equal((true, "hello", 3), good);
        Assert.Equal(["a", "b"], texts);
        Assert.Equal(["hello"], single);
        Assert.All(wrong, Assert.Null);
        Assert.Equal([6, 7, 4, 2, 5], diagnostics.Select(d => d.Line ?? 0));
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem), (d.Severity, d.Code)));
        Assert.Contains("'quoted' must be true or false", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("from 1 to 5", diagnostics[1].Message, StringComparison.Ordinal);
        Assert.Contains("must be text, not a list", diagnostics[2].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that only a plain number has numeric meaning: a quoted number is text and the binder refuses it where a
    ///     whole number is needed (finding YamlReader#1), while the plain number is accepted at both ends of the range.
    /// </summary>
    [Fact]
    public void YamlBinder_AsInt_QuotedNumber_IsRefusedAndPlainNumberAccepted()
    {
        // Arrange
        var (node, _) = Read("plain: 5\nquoted: \"5\"\nsingle: '5'\nlow: 1\n");
        var map = (YamlMap)node!;
        var diagnostics = new List<Diagnostic>();
        var binder = new YamlBinder(diagnostics);

        // Act
        var accepted = (binder.AsInt(map.Find("plain")!.Value, "'plain'", 1, 5), binder.AsInt(map.Find("low")!.Value, "'low'", 1, 5));
        var refused = new[] { binder.AsInt(map.Find("quoted")!.Value, "'quoted'", 1, 5), binder.AsInt(map.Find("single")!.Value, "'single'", 1, 5) };

        // Assert
        Assert.Equal((5, 1), accepted);
        Assert.All(refused, Assert.Null);
        Assert.Equal([2, 3], diagnostics.Select(d => d.Line ?? 0));
        Assert.All(diagnostics, d => Assert.Contains("whole number from 1 to 5", d.Message, StringComparison.Ordinal));
    }
}
