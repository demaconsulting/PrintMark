namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the DocumentModel unit: the immutable document, block, and inline types.
/// </summary>
public class DocumentModelTests
{
    /// <summary>
    ///     Proves that a document exposes the source names and blocks it was built from, in order.
    /// </summary>
    [Fact]
    public void DocumentModel_Document_Construction_ExposesSourceNamesAndBlocksInOrder()
    {
        // Arrange: two blocks and two source names
        var first = new ThematicBreak("a.md", 1);
        var second = new ThematicBreak("b.md", 1);

        // Act: build the document
        var document = new Document(["a.md", "b.md"], [first, second]);

        // Assert: names and blocks come back in the order supplied
        Assert.Equal(["a.md", "b.md"], document.SourceNames);
        Assert.Collection(document.Blocks, b => Assert.Same(first, b), b => Assert.Same(second, b));
    }

    /// <summary>
    ///     Proves that every block kind carries the source name and line it came from.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_AllKinds_CarrySourceNameAndLine()
    {
        // Arrange / Act: one block of each kind, each with a distinct line
        Block[] blocks =
        [
            new Heading(1, [new TextRun("h")], "h", "s.md", 1),
            new Paragraph([new TextRun("p")], "s.md", 2),
            new ListBlock(false, 1, true, [], "s.md", 3),
            new ListItem([], "s.md", 4),
            new BlockQuote([], "s.md", 5),
            new CodeBlock("code", null, "s.md", 6),
            new ThematicBreak("s.md", 7)
        ];

        // Assert: each block reports where it came from
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], blocks.Select(b => b.Line));
        Assert.All(blocks, b => Assert.Equal("s.md", b.SourceName));
    }

    /// <summary>
    ///     Proves that the content-specific properties of each block kind are readable.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_AllKinds_ExposeTheirContent()
    {
        // Arrange: a heading, a paragraph, a numbered list with one item, a quotation, and a fenced code block
        var heading = new Heading(3, [new TextRun("Title")], "title", "s.md", 1);
        var paragraph = new Paragraph([new TextRun("Some "), new Emphasis([new TextRun("text")])], "s.md", 2);
        var item = new ListItem([paragraph], "s.md", 2);
        var list = new ListBlock(true, 5, false, [item], "s.md", 2);
        var quote = new BlockQuote([list, heading], "s.md", 3);
        var code = new CodeBlock("a\nb", "csharp", "s.md", 4);

        // Act: read the content back
        var paragraphText = InlineText.ToPlainText(paragraph.Content);

        // Assert: every property carries the constructed value
        Assert.Equal(3, heading.Level);
        Assert.Equal("title", heading.Id);
        Assert.Equal("Title", InlineText.ToPlainText(heading.Content));
        Assert.Equal("Some text", paragraphText);
        Assert.IsType<Emphasis>(paragraph.Content[1]);
        Assert.True(list.Ordered);
        Assert.Equal(5, list.StartNumber);
        Assert.False(list.Tight);
        Assert.Same(item, Assert.Single(list.Items));
        Assert.Same(paragraph, Assert.Single(item.Blocks));
        Assert.Collection(quote.Blocks, b => Assert.Same(list, b), b => Assert.Same(heading, b));
        Assert.Equal("a\nb", code.Text);
        Assert.Equal("csharp", code.Language);
    }

    /// <summary>
    ///     Proves that a link exposes its normalized address and its link text.
    /// </summary>
    [Fact]
    public void DocumentModel_Inline_Link_ExposesUriAndContent()
    {
        // Arrange / Act: a link with formatted text
        var link = new Link("https://example.com/a", [new TextRun("see "), new Strong([new TextRun("this")])]);

        // Assert: the address and the text content are readable
        Assert.Equal("https://example.com/a", link.Uri);
        Assert.Equal(2, link.Content.Count);
        Assert.Equal("see this", link.PlainText);
    }

    /// <summary>
    ///     Proves that the model copies the collections it is given: changing the producer's lists afterwards does not
    ///     change the model, and a derived copy copies the list that is set.
    /// </summary>
    [Fact]
    public void DocumentModel_Collections_AreCopiedWhenCreatedOrDerived()
    {
        // Arrange: producer lists that the model is built from
        var names = new List<string> { "a.md" };
        var inlines = new List<IInline> { new TextRun("one") };
        var blocks = new List<Block> { new Paragraph(inlines, "a.md", 1) };
        var document = new Document(names, blocks);
        var emphasis = new Emphasis(inlines);

        // Act: the producer changes its lists, and a variant is derived from a new list
        names.Add("b.md");
        blocks.Add(new ThematicBreak("a.md", 2));
        inlines.Add(new TextRun("two"));
        var derivedList = new List<IInline> { new TextRun("derived") };
        var derived = (Paragraph)document.Blocks[0] with { Content = derivedList };
        derivedList.Clear();

        // Assert: the model still holds what it was given
        Assert.Equal(["a.md"], document.SourceNames);
        Assert.Single(document.Blocks);
        Assert.Equal("one", InlineText.ToPlainText(((Paragraph)document.Blocks[0]).Content));
        Assert.Equal("one", emphasis.PlainText);
        Assert.Equal("derived", InlineText.ToPlainText(derived.Content));
        Assert.Throws<ArgumentNullException>(() => new Document(null!, []));
    }

    /// <summary>
    ///     Proves that a block copies the attribute bag it is given.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_Attributes_AreCopiedWhenSet()
    {
        // Arrange: a producer dictionary
        var attributes = new Dictionary<string, string> { ["class"] = "note" };
        var block = new ThematicBreak("s.md", 1) { Attributes = attributes };

        // Act: the producer changes its dictionary afterwards
        attributes["class"] = "changed";
        attributes["id"] = "x";

        // Assert: the block keeps the original values
        var kept = Assert.Single(block.Attributes);
        Assert.Equal("class", kept.Key);
        Assert.Equal("note", kept.Value);
    }

    /// <summary>
    ///     Proves that a block starts with an empty attribute bag.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_Attributes_DefaultIsEmpty()
    {
        // Arrange / Act: a block created without attributes
        var block = new ThematicBreak("s.md", 1);

        // Assert: the bag exists and is empty, so it can be read without a null check
        Assert.NotNull(block.Attributes);
        Assert.Empty(block.Attributes);
    }

    /// <summary>
    ///     Proves that the model is immutable: deriving a changed copy leaves the original unchanged.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_WithExpression_LeavesOriginalUnchanged()
    {
        // Arrange: an original heading
        var original = new Heading(1, [new TextRun("Old")], "old", "s.md", 1);

        // Act: derive a changed copy
        var changed = original with { Level = 2, Id = "new" };

        // Assert: the copy differs and the original still holds its values
        Assert.Equal(2, changed.Level);
        Assert.Equal("new", changed.Id);
        Assert.Equal(1, original.Level);
        Assert.Equal("old", original.Id);
    }

    /// <summary>
    ///     Proves that the plain text of a text run or code span is its own text.
    /// </summary>
    [Fact]
    public void DocumentModel_Inline_TextAndCode_PlainTextIsOwnText()
    {
        // Act / Assert: both leaf kinds report their text unchanged
        Assert.Equal("hello", new TextRun("hello").PlainText);
        Assert.Equal("a < b", new CodeSpan("a < b").PlainText);
    }

    /// <summary>
    ///     Proves that formatting and links contribute only their content to the plain text.
    /// </summary>
    [Fact]
    public void DocumentModel_Inline_FormattingAndLinks_PlainTextIgnoresFormatting()
    {
        // Arrange: nested formatting around a link
        IInline[] content =
        [
            new TextRun("a "),
            new Emphasis([new TextRun("b "), new Strong([new TextRun("c")])]),
            new TextRun(" "),
            new Strikethrough([new TextRun("d")]),
            new TextRun(" "),
            new Link("https://example.com/", [new TextRun("e")])
        ];

        // Act: flatten
        var text = InlineText.ToPlainText(content);

        // Assert: only the words remain, in reading order
        Assert.Equal("a b c d e", text);
    }

    /// <summary>
    ///     Proves that both kinds of line break flatten to a single space so that neighboring words stay apart.
    /// </summary>
    [Fact]
    public void DocumentModel_Inline_Breaks_PlainTextIsSingleSpace()
    {
        // Arrange: words separated by a soft break and by a hard break
        IInline[] content = [new TextRun("one"), new SoftBreak(), new TextRun("two"), new HardBreak(), new TextRun("three")];

        // Act / Assert: each break is one space
        Assert.Equal("one two three", InlineText.ToPlainText(content));
    }

    /// <summary>
    ///     Proves that flattening null content is rejected rather than treated as empty.
    /// </summary>
    [Fact]
    public void DocumentModel_InlineText_ToPlainText_Null_ThrowsArgumentNullException()
    {
        // Act / Assert: null is a programming error
        Assert.Throws<ArgumentNullException>(() => InlineText.ToPlainText(null!));
    }
}
