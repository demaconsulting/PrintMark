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
    ///     Proves that the events carry the position where they start (a line and a column), so that a problem can be
    ///     reported with the line of the YAML text that caused it.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_Events_CarryTheLineAndColumnWhereTheyStart()
    {
        // Arrange: the key of the second entry is on the third line, indented by two columns
        const string text = "title: One\nsection:\n  depth: 3\n";

        // Act
        var scalars = Events(text).OfType<Scalar>().ToList();
        var depth = scalars.Single(s => s.Value == "depth");
        var three = scalars.Single(s => s.Value == "3");

        // Assert: positions are one-based
        Assert.Equal((1L, 1L), (scalars[0].Start.Line, scalars[0].Start.Column));
        Assert.Equal(3L, depth.Start.Line);
        Assert.Equal(3L, depth.Start.Column);
        Assert.Equal(3L, three.Start.Line);
        Assert.True(three.Start.Column > depth.Start.Column);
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
    ///     Proves that malformed YAML is reported by an exception that carries the position of the problem, so that the
    ///     message can name the line; a tab used for indentation, an unclosed quote, and a key without a colon are examples.
    ///     Some malformed flow collections raise a plain <see cref="InvalidOperationException"/> instead, which the reader
    ///     treats the same way.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parse_MalformedText_ThrowsExceptionWithPosition()
    {
        // Arrange
        var broken = new[]
        {
            "a: 1\nb: \"unclosed\n",
            "a: 1\n\tb: 2\n",
            "a: [1, 2\nb: 3\n",
            "a:\n  - x\n y: 1\n"
        };

        // Act / Assert: each text fails while its events are read, with an exception of the YAML library
        foreach (var text in broken)
        {
            var failure = Record.Exception(() => Events(text));
            Assert.NotNull(failure);
            Assert.True(failure is YamlException or InvalidOperationException, $"{failure.GetType().Name} for {text}");
            if (failure is YamlException yaml)
            {
                Assert.True(yaml.Start.Line >= 1);
            }
        }
    }
}
