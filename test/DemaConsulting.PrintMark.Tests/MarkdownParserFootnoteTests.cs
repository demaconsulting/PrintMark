namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests for the footnote syntax of the Markdown parser: the inline note <c>^[text]</c> of Pandoc, two references side by
///     side, and the definitions of <c>[^label]</c> with several blocks.
/// </summary>
public class MarkdownParserFootnoteTests
{
    /// <summary>
    ///     Parses Markdown text as the source <c>t.md</c>.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The parse result.</returns>
    private static ParseResult Parse(string markdown) => MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]);

    /// <summary>
    ///     Gets the content of the single paragraph of a text.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The inline content of the paragraph.</returns>
    private static IReadOnlyList<IInline> ParagraphOf(string markdown) =>
        Parse(markdown).Document.Blocks.OfType<Paragraph>().Single().Content;

    /// <summary>
    ///     Gets the text of the single paragraph of a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <returns>The plain text.</returns>
    private static string TextOf(FootnoteRef note) => InlineText.ToPlainText(Assert.IsType<Paragraph>(Assert.Single(note.Blocks)).Content);

    /// <summary>
    ///     Proves that an inline note is a reference with a paragraph that holds the formatting of its text, and that
    ///     the text around it is unchanged.
    /// </summary>
    [Fact]
    public void MarkdownParser_InlineNote_Text_IsAReferenceWithItsFormattedParagraph()
    {
        // Act
        var result = Parse("Before^[A *noted* `code` text.] after.\n");
        var content = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content;
        var note = Assert.Single(content.OfType<FootnoteRef>());

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal("Before after.", InlineText.ToPlainText(content));
        Assert.Equal(string.Empty, note.Label);
        Assert.Equal("A noted code text.", TextOf(note));
        var inner = Assert.IsType<Paragraph>(note.Blocks[0]).Content;
        Assert.Contains(inner, inline => inline is Emphasis);
        Assert.Contains(inner, inline => inline is CodeSpan);
    }

    /// <summary>
    ///     Proves that brackets inside an inline note nest, that a backslash and a code span hide a bracket, and that the
    ///     note ends at the bracket that closes it.
    /// </summary>
    [Theory]
    [InlineData("A^[see [the list] below] end.", "see [the list] below")]
    [InlineData("A^[an escaped \\] bracket] end.", "an escaped ] bracket")]
    [InlineData("A^[code `]` inside] end.", "code ] inside")]
    [InlineData("A^[double ``a ` b]`` code] end.", "double a ` b] code")]
    public void MarkdownParser_InlineNote_Brackets_NestAndAreEscaped(string markdown, string note)
    {
        // Act
        var content = ParagraphOf(markdown);

        // Assert: one note with the whole text, and the text after it
        Assert.Equal(note, TextOf(Assert.Single(content.OfType<FootnoteRef>())));
        Assert.EndsWith(" end.", InlineText.ToPlainText(content), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a caret that does not start a note is read as before: a note that never closes is text, and a
    ///     superscript still works.
    /// </summary>
    [Fact]
    public void MarkdownParser_InlineNote_NotANote_IsTextOrSuperscript()
    {
        // Act
        var open = ParagraphOf("An open ^[note never closes.\n");
        var script = ParagraphOf("Area x^2^ and ^[a note] together.\n");

        // Assert: no note, and the words stay (how Markdig writes a bracket that closes nothing is not the concern of this test)
        Assert.Empty(open.OfType<FootnoteRef>());
        Assert.Contains("note never closes.", InlineText.ToPlainText(open), StringComparison.Ordinal);
        Assert.Single(script.OfType<Superscript>());
        Assert.Single(script.OfType<FootnoteRef>());
    }

    /// <summary>
    ///     Proves that inline notes work in a heading, a list item, a table cell, and over two lines of a paragraph, and
    ///     that a heading does not take the note into its identifier.
    /// </summary>
    [Fact]
    public void MarkdownParser_InlineNote_InBlocks_IsFoundEverywhere()
    {
        // Act
        var result = Parse("# Title^[On heading.]\n\n- item^[In list.]\n\n| a |\n|---|\n| cell^[In cell.] |\n\nline one\nline^[Across\nlines.] two\n");

        // Assert
        var heading = result.Document.Blocks.OfType<Heading>().Single();
        Assert.Equal("title", heading.Id);
        Assert.Equal("On heading.", TextOf(heading.Content.OfType<FootnoteRef>().Single()));
        var item = result.Document.Blocks.OfType<ListBlock>().Single().Items[0];
        Assert.Equal("In list.", TextOf(Assert.IsType<Paragraph>(item.Blocks[0]).Content.OfType<FootnoteRef>().Single()));
        var cell = result.Document.Blocks.OfType<TableBlock>().Single().Body[0].Cells[0];
        Assert.Equal("In cell.", TextOf(cell.Content.OfType<FootnoteRef>().Single()));
        var last = result.Document.Blocks.OfType<Paragraph>().Last();
        Assert.Equal("Across lines.", TextOf(last.Content.OfType<FootnoteRef>().Single()));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an inline note inside a note is written as text and reported on its line, and that a text that is
    ///     not one paragraph is kept as text.
    /// </summary>
    [Fact]
    public void MarkdownParser_InlineNote_NestedOrNotInline_IsReportedOrKeptAsText()
    {
        // Act
        var nested = Parse("Start ^[outer ^[inner] text] end.\n");
        var block = Parse("Start ^[- not a list] end.\n");

        // Assert
        var outer = Assert.Single(Assert.IsType<Paragraph>(Assert.Single(nested.Document.Blocks)).Content.OfType<FootnoteRef>());
        Assert.Equal("outer ^[inner] text", TextOf(outer));
        var report = Assert.Single(nested.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedFootnote, report.Code);
        Assert.Equal(1, report.Line);
        Assert.Equal("- not a list", TextOf(Assert.Single(Assert.IsType<Paragraph>(Assert.Single(block.Document.Blocks)).Content.OfType<FootnoteRef>())));
    }

    /// <summary>
    ///     Proves that references that stand side by side are separate references, which Markdig alone reads as a reference
    ///     link that drops the first one, and that a reference to a note that is not defined stays as it was.
    /// </summary>
    [Fact]
    public void MarkdownParser_Footnote_AdjacentReferences_AreTwoReferences()
    {
        // Act
        var result = Parse("Two[^a][^b] and three[^a][^b][^c].\n\n[^a]: A.\n[^b]: B.\n[^c]: C.\n");
        var notes = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content.OfType<FootnoteRef>().ToList();

        // Assert: five references in the order they were written, with the right text
        Assert.Equal(["a", "b", "a", "b", "c"], notes.Select(note => note.Label));
        Assert.Equal(["A.", "B.", "A.", "B.", "C."], notes.Select(TextOf));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that two brackets side by side that are not both references keep the meaning that Markdown gives them: a
    ///     reference link with a label, and plain text when nothing is defined.
    /// </summary>
    [Fact]
    public void MarkdownParser_Footnote_AdjacentBracketsThatAreNotReferences_KeepTheirMeaning()
    {
        // Act: text before a reference, brackets with no definitions at all, and a link reference definition
        var undefined = ParagraphOf("See [^x][^y] here.\n");
        var link = Parse("See [the docs][docs] and note[^n].\n\n[docs]: https://example.org\n[^n]: Note.\n");

        // Assert
        Assert.Empty(undefined.OfType<FootnoteRef>());
        Assert.Contains("x][^y] here.", InlineText.ToPlainText(undefined), StringComparison.Ordinal);
        var content = Assert.IsType<Paragraph>(Assert.Single(link.Document.Blocks)).Content;
        Assert.Equal("the docs", InlineText.ToPlainText(Assert.Single(content.OfType<Link>()).Content));
        Assert.Single(content.OfType<FootnoteRef>());
    }

    /// <summary>
    ///     Proves that a definition may hold a paragraph, a list, a quotation, and code, that the label is kept, and that a
    ///     definition far from its reference and one that follows it directly are found.
    /// </summary>
    [Fact]
    public void MarkdownParser_Footnote_DefinitionWithBlocks_KeepsEveryBlock()
    {
        // Act
        var result = Parse("Text[^1].\n\n[^1]: Intro.\n\n    - one\n    - two\n\n    > quoted\n\n    ```\n    code\n    ```\n\nLast.\n");

        // Assert: the note has four blocks in order, and the text after the definitions is a block of its own
        var note = Assert.Single(Assert.IsType<Paragraph>(result.Document.Blocks[0]).Content.OfType<FootnoteRef>());
        Assert.Collection(
            note.Blocks,
            block => Assert.IsType<Paragraph>(block),
            block => Assert.IsType<ListBlock>(block),
            block => Assert.IsType<BlockQuote>(block),
            block => Assert.IsType<CodeBlock>(block));
        Assert.Equal("Last.", InlineText.ToPlainText(Assert.IsType<Paragraph>(result.Document.Blocks[^1]).Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the definitions of one file are not seen from another: a reference to a label that only the other
    ///     file defines is text, and the unused definition is reported with the file and line.
    /// </summary>
    [Fact]
    public void MarkdownParser_Footnote_DefinitionsBelongToTheirFile()
    {
        // Act
        var result = MarkdownParser.Parse([new MarkdownSource("a.md", "Text[^1].\n"), new MarkdownSource("b.md", "More.\n\n[^1]: Defined in b.\n")], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Text[^1].", InlineText.ToPlainText(Assert.IsType<Paragraph>(result.Document.Blocks[0]).Content));
        var report = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedFootnote, report.Code);
        Assert.Equal("b.md", report.Source);
        Assert.Equal(3, report.Line);
    }
}
