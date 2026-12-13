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
        // Arrange: a heading, a numbered list with one item, and a fenced code block
        var heading = new Heading(3, [new TextRun("Title")], "title", "s.md", 1);
        var item = new ListItem([new Paragraph([new TextRun("x")], "s.md", 2)], "s.md", 2);
        var list = new ListBlock(true, 5, false, [item], "s.md", 2);
        var code = new CodeBlock("a\nb", "csharp", "s.md", 4);

        // Assert: every property carries the constructed value
        Assert.Equal(3, heading.Level);
        Assert.Equal("title", heading.Id);
        Assert.Equal("Title", InlineText.ToPlainText(heading.Content));
        Assert.True(list.Ordered);
        Assert.Equal(5, list.StartNumber);
        Assert.False(list.Tight);
        Assert.Same(item, Assert.Single(list.Items));
        Assert.Equal("a\nb", code.Text);
        Assert.Equal("csharp", code.Language);
    }

    /// <summary>
    ///     Proves that a block starts with an empty attribute bag.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_Attributes_DefaultIsEmpty()
    {
        // Arrange / Act: a block created without attributes
        var block = new ThematicBreak("s.md", 1);

        // Assert: the bag exists and is empty, so later steps can read it without a null check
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
