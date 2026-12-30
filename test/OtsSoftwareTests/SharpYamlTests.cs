using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the SharpYaml runtime OTS item that PrintMark relies on: the
///     serializer that turns YAML text into a model of nodes with their positions (strict YAML 1.2, Core schema, with
///     limits on the nesting and on the expansion of aliases), and the event parser that finds what the model does not
///     check. The tests call SharpYaml directly (not through the PrintMark library), exactly as the project reader does:
///     <c>YamlSerializer.Deserialize&lt;YamlElement&gt;</c> with explicit options, and <c>Parser.CreateParser</c>.
/// </summary>
public class SharpYamlTests
{
    /// <summary>
    ///     The options that the project reader uses: the Core schema and explicit limits.
    /// </summary>
    private static YamlSerializerOptions Options() =>
        new()
        {
            Schema = YamlSchemaKind.Core,
            MaxDepth = 32,
            MaxAliasExpansion = 1_000,
            SourceName = "test.yaml",
        };

    /// <summary>
    ///     Reads a text into the model with the options of the project reader.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The root element, or null for an empty text.</returns>
    private static YamlElement? Load(string text) => YamlSerializer.Deserialize<YamlElement>(text, Options());

    /// <summary>
    ///     Parses a text into the events of its stream.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>All events, from the start of the stream to its end.</returns>
    private static List<ParsingEvent> Events(string text)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, 32);
        var events = new List<ParsingEvent>();
        while (parser.MoveNext())
        {
            events.Add(parser.Current!);
        }

        return events;
    }

    /// <summary>
    ///     Describes a node of the model in a compact form, for comparing a whole structure at once.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <returns><c>[...]</c> for a sequence, <c>{...}</c> for a mapping, and the text for a scalar.</returns>
    private static string Shape(YamlElement? element) =>
        element switch
        {
            YamlSequence sequence => "[" + string.Join(' ', sequence.Select(Shape)) + "]",
            YamlMapping mapping => "{" + string.Join(' ', mapping.Select(pair => Shape(pair.Key) + ":" + Shape(pair.Value))) + "}",
            YamlValue value => value.Scalar.Value ?? string.Empty,
            _ => "?"
        };

    /// <summary>
    ///     Proves that the library is the SharpYaml assembly and that its serializer, model, and event parser are the
    ///     types that PrintMark uses, so that a different library cannot be mistaken for it.
    /// </summary>
    [Fact]
    public void SharpYaml_Identity_IsTheSharpYamlAssemblyWithTheSerializerModelAndParser()
    {
        // Act: the assembly that holds the serializer, and where the other types that the reader uses live
        var assembly = typeof(YamlSerializer).Assembly;

        // Assert
        Assert.Equal("SharpYaml", assembly.GetName().Name);
        Assert.Same(assembly, typeof(YamlElement).Assembly);
        Assert.Same(assembly, typeof(Parser).Assembly);
        Assert.Same(assembly, typeof(YamlException).Assembly);
        Assert.Equal("SharpYaml.Model", typeof(YamlElement).Namespace);
        Assert.Equal("SharpYaml.Events", typeof(Scalar).Namespace);
    }

    /// <summary>
    ///     Proves that block and flow collections give the same model, so that a reader can bind the data without
    ///     interpreting the text itself.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_BlockAndFlowCollections_ProduceTheSameModel()
    {
        // Arrange: the same data written in block style and in flow style
        const string block = "name: Guide\nparts:\n  - id: cover\n  - id: body\n    files: [a.md, b.md]\n";
        const string flow = "{name: Guide, parts: [{id: cover}, {id: body, files: [a.md, b.md]}]}";

        // Act
        var blockShape = Shape(Load(block));
        var flowShape = Shape(Load(flow));

        // Assert
        const string expected = "{name:Guide parts:[{id:cover} {id:body files:[a.md b.md]}]}";
        Assert.Equal(expected, blockShape);
        Assert.Equal(expected, flowShape);
    }

    /// <summary>
    ///     Proves that, with the Core schema, every scalar keeps the text that was written and the style it was written
    ///     in, and nothing is converted: the booleans, octal numbers, and null words of YAML 1.1 are plain text, a null
    ///     word is told from its quoted text by the style, escapes of a double quoted scalar are decoded, and a literal
    ///     block keeps its line breaks.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_CoreSchemaScalars_KeepTheWrittenTextAndStyle()
    {
        // Arrange
        const string text = "number: 12\nflag: true\nyes: yes\noctal: 0777\nempty:\nword: null\nquoted: \"null\"\nsingle: 'it''s'\nescaped: \"caf\\u00e9\\ttab\"\nliteral: |\n  one\n  two\nfolded: >-\n  a\n  b\n";

        // Act
        var map = Assert.IsType<YamlMapping>(Load(text));
        YamlValue Value(string key) => Assert.IsType<YamlValue>(map.Single(pair => Assert.IsType<YamlValue>(pair.Key).Scalar.Value == key).Value);

        // Assert: text and style
        Assert.Equal(("12", ScalarStyle.Plain), (Value("number").Scalar.Value, Value("number").Scalar.Style));
        Assert.Equal(("true", ScalarStyle.Plain), (Value("flag").Scalar.Value, Value("flag").Scalar.Style));
        Assert.Equal("yes", Value("yes").Scalar.Value);
        Assert.Equal("0777", Value("octal").Scalar.Value);
        Assert.Equal(("", ScalarStyle.Plain), (Value("empty").Scalar.Value, Value("empty").Scalar.Style));
        Assert.Equal(("null", ScalarStyle.Plain), (Value("word").Scalar.Value, Value("word").Scalar.Style));
        Assert.Equal(("null", ScalarStyle.DoubleQuoted), (Value("quoted").Scalar.Value, Value("quoted").Scalar.Style));
        Assert.Equal(("it's", ScalarStyle.SingleQuoted), (Value("single").Scalar.Value, Value("single").Scalar.Style));
        Assert.Equal(("caf\u00E9\ttab", ScalarStyle.DoubleQuoted), (Value("escaped").Scalar.Value, Value("escaped").Scalar.Style));
        Assert.Equal(("one\ntwo\n", ScalarStyle.Literal), (Value("literal").Scalar.Value, Value("literal").Scalar.Style));
        Assert.Equal(("a b", ScalarStyle.Folded), (Value("folded").Scalar.Value, Value("folded").Scalar.Style));
    }

    /// <summary>
    ///     Proves that every node of the model carries the zero-based line and column where it starts, so that a problem
    ///     can be reported with the line of the YAML text that caused it.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_Nodes_CarryTheLineAndColumnWhereTheyStart()
    {
        // Arrange: a block mapping with a block sequence that holds a flow mapping, and a flow sequence
        const string text = "title: One\nitems:\n  - a\n  - {k: v}\nflow: [1, 2]\n";

        // Act
        var root = Assert.IsType<YamlMapping>(Load(text));
        var items = Assert.IsType<YamlSequence>(root["items"]);
        var inner = Assert.IsType<YamlMapping>(items[1]);
        var flow = Assert.IsType<YamlSequence>(root["flow"]);

        // Assert: (line, column), counted from zero
        static (int, int) At(Mark mark) => (mark.Line, mark.Column);
        Assert.Equal((0, 0), At(root.MappingStart.Start));
        Assert.Equal((0, 7), At(Assert.IsType<YamlValue>(root["title"]).Scalar.Start));
        Assert.Equal((2, 2), At(items.SequenceStart.Start));
        Assert.Equal((3, 4), At(inner.MappingStart.Start));
        Assert.Equal((4, 6), At(flow.SequenceStart.Start));
        Assert.Equal((4, 10), At(Assert.IsType<YamlValue>(flow[1]).Scalar.Start));
        Assert.Equal((1, 0), At(Assert.IsType<YamlValue>(root.Keys.ElementAt(1)).Scalar.Start));
    }

    /// <summary>
    ///     Proves that anchors and aliases are resolved, that a tag and the merge key are visible so that a reader can
    ///     refuse them, and that the merge key is an ordinary key (YAML 1.2 does not define a merge).
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_AnchorsAliasesTagsAndMergeKeys_AreVisibleInTheModel()
    {
        // Arrange
        const string text = "base: &shared {a: 1}\ncopy: *shared\ntyped: !!str 12\nmerged:\n  <<: *shared\n";

        // Act
        var root = Assert.IsType<YamlMapping>(Load(text));
        var merged = Assert.IsType<YamlMapping>(root["merged"]);

        // Assert: the alias stands for the anchored node, the tag is the full Core tag, and the merge key is a key
        Assert.Equal("{a:1}", Shape(root["copy"]));
        Assert.Equal("tag:yaml.org,2002:str", Assert.IsType<YamlValue>(root["typed"]).Tag);
        Assert.Equal("shared", Assert.IsType<YamlMapping>(root["base"]).Anchor);
        Assert.Equal("{<<:{a:1}}", Shape(merged));
    }

    /// <summary>
    ///     Proves that the limits hold: a document nested beyond the limit and an alias bomb are refused with a
    ///     <see cref="YamlException"/> that names the limit, also for a very deep text, and the process survives.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingAndAliasExpansionBeyondTheLimits_AreRefused()
    {
        // Arrange: 33 nested lists, 100,000 nested lists, and nine levels of nine aliases each (more than 1,000 nodes)
        var tooDeep = string.Concat(Enumerable.Repeat("[", 33));
        var veryDeep = string.Concat(Enumerable.Repeat("[", 100_000));
        const string bomb = "a: &a [x, x, x, x, x, x, x, x, x]\nb: &b [*a, *a, *a, *a, *a, *a, *a, *a, *a]\nc: &c [*b, *b, *b, *b, *b, *b, *b, *b, *b]\nd: &d [*c, *c, *c, *c, *c, *c, *c, *c, *c]\n";

        // Act
        var deep = Assert.Throws<YamlException>(() => Load(tooDeep));
        var veryDeepError = Assert.Throws<YamlException>(() => Load(veryDeep));
        var expansion = Assert.Throws<YamlException>(() => Load(bomb));

        // Assert: the reasons name the limit; 32 nested lists are accepted
        Assert.Contains("32", deep.Reason, StringComparison.Ordinal);
        Assert.Contains("32", veryDeepError.Reason, StringComparison.Ordinal);
        Assert.Contains("MaxAliasExpansion", expansion.Reason, StringComparison.Ordinal);
        Assert.NotNull(Load(string.Concat(Enumerable.Repeat("[", 32)) + string.Concat(Enumerable.Repeat("]", 32))));
    }

    /// <summary>
    ///     Proves that an alias of an unknown anchor and an alias that contains itself are refused with a reason and the
    ///     position of the alias.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_UnknownAndRecursiveAliases_AreRefusedWithAPosition()
    {
        // Act
        var unknown = Assert.Throws<YamlException>(() => Load("a: 1\nb: *nope\n"));
        var recursive = Assert.Throws<YamlException>(() => Load("a: &a [*a]\n"));

        // Assert: the reasons and the zero-based positions
        Assert.Contains("unknown anchor", unknown.Reason, StringComparison.Ordinal);
        Assert.Equal((1, 3), (unknown.Start.Line, unknown.Start.Column));
        Assert.Contains("contains it", recursive.Reason, StringComparison.Ordinal);
        Assert.Equal(0, recursive.Start.Line);
    }

    /// <summary>
    ///     Proves what the serializer does not check, which the reader of PrintMark therefore checks itself: a repeated key
    ///     is accepted, and only the first document is read, while the event parser shows every document.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_RepeatedKeyAndSecondDocument_AreNotRefusedButTheEventsShowThem()
    {
        // Act
        var repeated = Assert.IsType<YamlMapping>(Load("a: 1\nb: 2\na: 3\n"));
        var firstOnly = Assert.IsType<YamlMapping>(Load("a: 1\n---\nb: 2\n"));
        var events = Events("---\ntitle: One\n---\ntitle: Two\n");

        // Assert: the model has the key twice and the first document; the events have two documents
        Assert.Equal(3, repeated.Count);
        Assert.Equal("{a:1}", Shape(firstOnly));
        Assert.Equal(2, events.OfType<DocumentStart>().Count());
        Assert.Equal(2, events.OfType<DocumentEnd>().Count());
        Assert.IsType<StreamStart>(events[0]);
        Assert.IsType<StreamEnd>(events[^1]);
    }

    /// <summary>
    ///     Proves that an empty text and a document of only a marker are told apart from a null value: an empty text is no
    ///     node, and a marker alone is an empty plain scalar.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_EmptyTextAndMarker_GiveNoNodeAndAnEmptyScalar()
    {
        // Act
        var empty = Load(string.Empty);
        var comment = Load("# only a comment\n");
        var marker = Load("---\n");

        // Assert
        Assert.Null(empty);
        Assert.Null(comment);
        var scalar = Assert.IsType<YamlValue>(marker).Scalar;
        Assert.Equal((string.Empty, ScalarStyle.Plain), (scalar.Value ?? string.Empty, scalar.Style));
    }

    /// <summary>
    ///     Proves that an item of a sequence and the value of a key with no content are empty plain scalars that carry their
    ///     own position, and never a missing node, so that the reader reports them at their own line.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_EmptyItemAndValue_AreEmptyPlainScalarsAtTheirOwnPlace()
    {
        // Act: an empty item on the third line, and an empty value on the second line of a map
        var items = Assert.IsType<YamlSequence>(Assert.IsType<YamlMapping>(Load("items:\n  - a\n  -\n"))["items"]);
        var map = Assert.IsType<YamlMapping>(Load("a: 1\nb:\nc: 2\n"));

        // Assert: scalars, empty and plain, at line 2 (from zero) and line 1
        var item = Assert.IsType<YamlValue>(items[1]).Scalar;
        Assert.Equal((string.Empty, ScalarStyle.Plain, 2), (item.Value ?? string.Empty, item.Style, item.Start.Line));
        var value = Assert.IsType<YamlValue>(map["b"]).Scalar;
        Assert.Equal((string.Empty, ScalarStyle.Plain, 1), (value.Value ?? string.Empty, value.Style, value.Start.Line));
    }

    /// <summary>
    ///     Proves that malformed YAML is refused with a <see cref="YamlException"/> that carries the zero-based position
    ///     where the problem starts and a reason without a position of its own, so that the message can name the line: an
    ///     unclosed quote, a tab used for indentation, an inconsistent indentation, and an unclosed flow sequence are
    ///     examples.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MalformedText_ThrowsExceptionWithPositionAndReason()
    {
        // Arrange: the texts with a syntax error and the zero-based line where it starts
        (string Text, int Line)[] malformed =
        [
            ("a: 1\nb: \"unclosed\n", 1),
            ("a: 1\n\tb: 2\n", 1),
            ("a:\n  - x\n y: 1\n", 2),
            ("a: [1, 2\nb: 3\n", 1)
        ];

        // Act / Assert: each is a YamlException with a reason and the line, and the event parser refuses it too
        foreach (var (text, line) in malformed)
        {
            var yaml = Assert.ThrowsAny<YamlException>(() => Load(text));
            Assert.False(string.IsNullOrEmpty(yaml.Reason));
            Assert.DoesNotContain("Lin:", yaml.Reason, StringComparison.Ordinal);
            Assert.Equal(line, yaml.Start.Line);
            Assert.IsAssignableFrom<YamlException>(Record.Exception(() => Events(text)));
        }
    }
}
