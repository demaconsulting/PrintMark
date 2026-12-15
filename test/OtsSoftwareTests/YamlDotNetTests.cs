using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the YamlDotNet runtime OTS item that PrintMark relies on: the pull
///     parser that turns YAML text into events, which the project reader builds its own tree from. The tests call YamlDotNet
///     directly (not through the PrintMark library), exactly as the reader does: <c>new Parser(new StringReader(text))</c>
///     and the events of its stream.
/// </summary>
public class YamlDotNetTests
{
    /// <summary>
    ///     Parses a text into the events of its stream.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>All events, from the start of the stream to its end.</returns>
    private static List<ParsingEvent> Events(string text)
    {
        var parser = new Parser(new StringReader(text));
        var events = new List<ParsingEvent>();
        while (parser.MoveNext())
        {
            events.Add(parser.Current!);
        }

        return events;
    }

    /// <summary>
    ///     Describes the events of a text in a compact form, for comparing a whole structure at once.
    /// </summary>
    /// <param name="events">The events.</param>
    /// <returns>One word per event: <c>[</c>, <c>]</c>, <c>{</c>, <c>}</c>, or <c>=value</c> for a scalar.</returns>
    private static string Shape(IEnumerable<ParsingEvent> events) =>
        string.Join(
            ' ',
            events.Select(e => e switch
            {
                SequenceStart => "[",
                SequenceEnd => "]",
                MappingStart => "{",
                MappingEnd => "}",
                Scalar scalar => "=" + scalar.Value,
                _ => string.Empty
            }).Where(word => word.Length > 0));

    /// <summary>
    ///     Proves that block and flow collections nest into the same sequence of start, scalar, and end events, so that a
    ///     reader can build a tree from the events without interpreting the text itself.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_BlockAndFlowCollections_ProduceNestedEvents()
    {
        // Arrange: the same data written in block style and in flow style
        const string block = "name: Guide\nparts:\n  - id: cover\n  - id: body\n    files: [a.md, b.md]\n";
        const string flow = "{name: Guide, parts: [{id: cover}, {id: body, files: [a.md, b.md]}]}";

        // Act
        var blockShape = Shape(Events(block));
        var flowShape = Shape(Events(flow));

        // Assert
        const string expected = "{ =name =Guide =parts [ { =id =cover } { =id =body =files [ =a.md =b.md ] } ] }";
        Assert.Equal(expected, blockShape);
        Assert.Equal(expected, flowShape);
    }

    /// <summary>
    ///     Proves that every scalar arrives as text with the style it was written in, and that nothing is converted: a
    ///     number, a boolean, and a null-like word stay the characters that were written, and quoting changes the style
    ///     (which is how the reader tells a plain <c>null</c> from the quoted text <c>"null"</c>), while escapes in a double
    ///     quoted scalar are decoded and a literal block keeps its line breaks.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_Scalars_ArriveAsTextWithTheirStyle()
    {
        // Arrange
        const string text = "number: 12\nflag: true\nempty:\nword: null\nquoted: \"null\"\nsingle: 'it''s'\nescaped: \"caf\\u00e9\\ttab\"\nliteral: |\n  one\n  two\nfolded: >-\n  a\n  b\n";

        // Act
        var scalars = Events(text).OfType<Scalar>().ToList();
        string Value(string key) => scalars[scalars.FindIndex(s => s.Value == key) + 1].Value;
        ScalarStyle Style(string key) => scalars[scalars.FindIndex(s => s.Value == key) + 1].Style;

        // Assert: text and style
        Assert.Equal(("12", ScalarStyle.Plain), (Value("number"), Style("number")));
        Assert.Equal(("true", ScalarStyle.Plain), (Value("flag"), Style("flag")));
        Assert.Equal(("", ScalarStyle.Plain), (Value("empty"), Style("empty")));
        Assert.Equal(("null", ScalarStyle.Plain), (Value("word"), Style("word")));
        Assert.Equal(("null", ScalarStyle.DoubleQuoted), (Value("quoted"), Style("quoted")));
        Assert.Equal(("it's", ScalarStyle.SingleQuoted), (Value("single"), Style("single")));
        Assert.Equal(("caf\u00E9\ttab", ScalarStyle.DoubleQuoted), (Value("escaped"), Style("escaped")));
        Assert.Equal(("one\ntwo\n", ScalarStyle.Literal), (Value("literal"), Style("literal")));
        Assert.Equal(("a b", ScalarStyle.Folded), (Value("folded"), Style("folded")));
    }

    /// <summary>
    ///     Proves that every event, the collection, document, and stream events included, carries the one-based line and
    ///     column where it starts, so that a problem can be reported with the line of the YAML text that caused it.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_Events_CarryTheLineAndColumnWhereTheyStart()
    {
        // Arrange: a block mapping with a block sequence that holds a flow mapping, and a flow sequence
        const string text = "title: One\nitems:\n  - a\n  - {k: v}\nflow: [1, 2]\n";

        // Act
        var positions = Events(text)
            .Select(e => (Kind: e.GetType().Name, e.Start.Line, e.Start.Column))
            .ToList();

        // Assert: the exact position of every event, in order
        (string, long, long)[] expected =
        [
            ("StreamStart", 1, 1),
            ("DocumentStart", 1, 1),
            ("MappingStart", 1, 1),
            ("Scalar", 1, 1), // title
            ("Scalar", 1, 8), // One
            ("Scalar", 2, 1), // items
            ("SequenceStart", 3, 3),
            ("Scalar", 3, 5), // a
            ("MappingStart", 4, 5),
            ("Scalar", 4, 6), // k
            ("Scalar", 4, 9), // v
            ("MappingEnd", 4, 10),
            ("SequenceEnd", 5, 1),
            ("Scalar", 5, 1), // flow
            ("SequenceStart", 5, 7),
            ("Scalar", 5, 8), // 1
            ("Scalar", 5, 11), // 2
            ("SequenceEnd", 5, 12),
            ("MappingEnd", 6, 1),
            ("DocumentEnd", 6, 1),
            ("StreamEnd", 6, 1)
        ];
        Assert.Equal(expected, positions);
    }

    /// <summary>
    ///     Proves that the constructs that make YAML more than plain data are visible in the events, so that a reader can
    ///     refuse them: an anchor and an alias, a tag, and the merge key.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_AnchorsAliasesTagsAndMergeKeys_AreVisibleInTheEvents()
    {
        // Arrange
        const string text = "base: &shared {a: 1}\ncopy: *shared\ntyped: !!str 12\nmerged:\n  <<: *shared\n";

        // Act
        var events = Events(text);

        // Assert
        var anchored = events.OfType<MappingStart>().First(m => !m.Anchor.IsEmpty);
        Assert.Equal("shared", anchored.Anchor.Value);
        Assert.Contains(events, e => e is AnchorAlias alias && alias.Value.Value == "shared");
        var tagged = events.OfType<Scalar>().Single(s => s.Value == "12");
        Assert.False(tagged.Tag.IsEmpty);
        Assert.Contains(events.OfType<Scalar>(), s => s.Value == "<<" && s.Style == ScalarStyle.Plain);
    }

    /// <summary>
    ///     Proves that a stream of several documents gives one document start and end per document, so that a front matter
    ///     style file (<c>---</c> and a closing <c>---</c>) and a second document can be told apart.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_SeveralDocuments_ProduceOneDocumentStartEach()
    {
        // Arrange: a document that starts and ends with markers, followed by a second one
        const string text = "---\ntitle: One\n---\ntitle: Two\n";

        // Act
        var events = Events(text);

        // Assert
        Assert.Equal(2, events.OfType<DocumentStart>().Count());
        Assert.Equal(2, events.OfType<DocumentEnd>().Count());
        Assert.IsType<StreamStart>(events[0]);
        Assert.IsType<StreamEnd>(events[^1]);
    }

    /// <summary>
    ///     Proves that malformed YAML is refused with an exception. A syntax error that the scanner or the parser detects
    ///     is a <see cref="YamlException"/> (or a subclass of it) that carries the exact line and column where the problem
    ///     starts, so that the message can name them: an unclosed quote, a tab used for indentation, and an inconsistent
    ///     indentation are
    ///     examples. An unclosed flow sequence raises a plain <see cref="InvalidOperationException"/> that carries no
    ///     position, which the reader reports without a line.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_MalformedText_ThrowsExceptionWithPosition()
    {
        // Arrange: the texts with a positioned syntax error and the one-based line and column where it starts
        (string Text, long Line, long Column)[] positioned =
        [
            ("a: 1\nb: \"unclosed\n", 2, 4),
            ("a: 1\n\tb: 2\n", 1, 4),
            ("a:\n  - x\n y: 1\n", 3, 2)
        ];
        const string unclosedFlow = "a: [1, 2\nb: 3\n";

        // Act / Assert: each positioned error is a YamlException with its exact position
        foreach (var (text, line, column) in positioned)
        {
            var yaml = Assert.IsAssignableFrom<YamlException>(Record.Exception(() => Events(text)));
            Assert.Equal((line, column), (yaml.Start.Line, yaml.Start.Column));
        }

        // Act / Assert: the unclosed flow sequence is an InvalidOperationException without a position
        Assert.IsType<InvalidOperationException>(Record.Exception(() => Events(unclosedFlow)));
    }
}
