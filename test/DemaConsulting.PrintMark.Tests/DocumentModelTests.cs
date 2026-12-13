using System.Reflection;
using System.Text.RegularExpressions;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the DocumentModel unit: the immutable document, block, and inline types, plus the diagnostic
///     codes the stages share.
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

    /// <summary>
    ///     Proves that a diagnostic carries all of its fields and has value equality.
    /// </summary>
    [Fact]
    public void DocumentModel_Diagnostic_Construction_CarriesFieldsAndHasValueEquality()
    {
        // Arrange / Act: two diagnostics with the same values and one with a different line
        var a = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "message", "s.md", 3);
        var b = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "message", "s.md", 3);
        var c = a with { Line = 4 };

        // Assert: fields are readable and equality compares values
        Assert.Equal(DiagnosticSeverity.Warning, a.Severity);
        Assert.Equal("PM0001", a.Code);
        Assert.Equal("message", a.Message);
        Assert.Equal("s.md", a.Source);
        Assert.Equal(3, a.Line);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    /// <summary>
    ///     Proves that the diagnostic codes are well formed (PM and four digits) and that no two kinds share a code.
    /// </summary>
    [Fact]
    public void DocumentModel_DiagnosticCodes_AllCodes_AreWellFormedAndUnique()
    {
        // Arrange: collect every constant code by reflection so a newly added code is checked automatically
        var codes = typeof(DiagnosticCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        // Assert: there are codes, each has the PM0000 form, and all differ
        Assert.NotEmpty(codes);
        Assert.All(codes, code => Assert.Matches(new Regex("^PM[0-9]{4}$"), code));
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }
}
