namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the break hints of the MarkdownParser unit: <c>&lt;wbr&gt;</c> is an invisible break opportunity (the
///     zero-width space) in every inline context and is not reported, <c>&amp;shy;</c> is the soft hyphen, and the
///     markup stays literal in a code span, as CommonMark says.
/// </summary>
public class MarkdownParserHintTests
{
    /// <summary>
    ///     The zero-width space that <c>&lt;wbr&gt;</c> becomes.
    /// </summary>
    private const string Hint = "\u200B";

    /// <summary>
    ///     Parses one Markdown text as a single source.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <returns>The parse result.</returns>
    private static ParseResult Parse(string text) =>
        MarkdownParser.Parse([new MarkdownSource("test.md", text)]);

    /// <summary>
    ///     Gets the inline content of the only paragraph of a parse result.
    /// </summary>
    /// <param name="result">The parse result; must hold exactly one paragraph.</param>
    /// <returns>The inline content of the paragraph.</returns>
    private static IReadOnlyList<IInline> ParagraphContent(ParseResult result) =>
        Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content;

    /// <summary>
    ///     Proves that <c>&lt;wbr&gt;</c> in every spelling is the break hint, in running text: no tag is left, the text is one
    ///     run, and nothing is reported (it is legitimate markup, not an unsupported construct).
    /// </summary>
    /// <param name="tag">The tag as written.</param>
    [Theory]
    [InlineData("<wbr>")]
    [InlineData("<wbr/>")]
    [InlineData("<wbr />")]
    [InlineData("<WBR>")]
    [InlineData("<Wbr/>")]
    public void MarkdownParser_Parse_Wbr_IsABreakHintAndNotReported(string tag)
    {
        // Act
        var result = Parse($"Block{tag}Layouter{tag}Tables are long");

        // Assert: one text run with the two hints, and no diagnostic
        var run = Assert.IsType<TextRun>(Assert.Single(ParagraphContent(result)));
        Assert.Equal($"Block{Hint}Layouter{Hint}Tables are long", run.Text);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the hint works in every inline context: a heading, a pipe-table cell, a grid-table cell, emphasis, link
    ///     text, and the cells of a Pandoc table (which are Markdown fragments); none of them reports anything.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Wbr_WorksInEveryInlineContext()
    {
        // Arrange
        const string markdown =
            "# Head<wbr>ing\n\n"
            + "| A | B |\n| --- | --- |\n| pipe<wbr>cell | **bold<wbr>text** |\n\n"
            + "+--------------+-------+\n| A            | B     |\n+==============+=======+\n| grid<wbr>x   | y     |\n+--------------+-------+\n\n"
            + "*em<wbr>phasis* and [link<wbr>text](https://example.org/)\n\n"
            + "Name          Qty\n------------- ----\nPandoc<wbr>x  12\n";

        // Act
        var result = Parse(markdown);

        // Assert: the hint is in the heading, both tables, the emphasis, the link, and the Pandoc cell
        Assert.Empty(result.Diagnostics);
        var blocks = result.Document.Blocks;
        Assert.Equal($"Head{Hint}ing", InlineText.ToPlainText(Assert.IsType<Heading>(blocks[0]).Content));
        var pipe = Assert.IsType<TableBlock>(blocks[1]);
        Assert.Equal($"pipe{Hint}cell", InlineText.ToPlainText(pipe.Body[0].Cells[0].Content));
        Assert.Equal($"bold{Hint}text", InlineText.ToPlainText(Assert.IsType<Strong>(Assert.Single(pipe.Body[0].Cells[1].Content)).Content));
        var grid = Assert.IsType<TableBlock>(blocks[2]);
        Assert.Equal($"grid{Hint}x", InlineText.ToPlainText(grid.Body[0].Cells[0].Content));
        var paragraph = Assert.IsType<Paragraph>(blocks[3]);
        Assert.Equal($"em{Hint}phasis", InlineText.ToPlainText(Assert.IsType<Emphasis>(paragraph.Content[0]).Content));
        Assert.Equal($"link{Hint}text", InlineText.ToPlainText(Assert.IsType<Link>(paragraph.Content[2]).Content));
        var pandoc = Assert.IsType<TableBlock>(blocks[4]);
        Assert.Equal($"Pandoc{Hint}x", InlineText.ToPlainText(pandoc.Body[0].Cells[0].Content));
    }

    /// <summary>
    ///     Proves that <c>&lt;wbr&gt;</c> inside the HTML element form of inline code (<c>&lt;code&gt;</c>, and the elements that
    ///     map to code) is a hint in the code text and is not reported, while a backtick code span keeps it literal (CommonMark,
    ///     decision D4) so that the tag can be documented.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Wbr_InCodeElementIsAHintAndInBackticksStaysLiteral()
    {
        // Act
        var element = Parse("<code>src/Block<wbr>Layouter</code> and <kbd>a<wbr>b</kbd>");
        var literal = Parse("The tag `<wbr>` and `a&shy;b` stay as typed");

        // Assert: the element form has the hint and nothing is reported (the code tags are reported as before: PM0004 twice each)
        var content = ParagraphContent(element);
        Assert.Equal($"src/Block{Hint}Layouter", Assert.IsType<CodeSpan>(content[0]).Text);
        Assert.Equal($"a{Hint}b", Assert.IsType<CodeSpan>(content[2]).Text);
        Assert.DoesNotContain(element.Diagnostics, d => d.Message.Contains("<wbr>", StringComparison.Ordinal));

        // Assert: the backtick spans have the characters as typed
        var spans = ParagraphContent(literal).OfType<CodeSpan>().ToList();
        Assert.Equal("<wbr>", spans[0].Text);
        Assert.Equal("a&shy;b", spans[1].Text);
        Assert.Empty(literal.Diagnostics);

        // Assert: typed characters work in a backtick span
        var typed = Parse($"`a{Hint}b\u00ADc`");
        Assert.Equal($"a{Hint}b\u00ADc", Assert.IsType<CodeSpan>(Assert.Single(ParagraphContent(typed))).Text);
    }

    /// <summary>
    ///     Proves that a closing tag <c>&lt;/wbr&gt;</c> is not a hint: it is reported like any other tag that is not
    ///     interpreted and dropped, and it adds no hint.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ClosingWbr_IsReportedAndDropped()
    {
        // Act
        var result = Parse("one</wbr>two");

        // Assert
        Assert.Equal("one" + "two", InlineText.ToPlainText(ParagraphContent(result)));
        var report = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedInlineHtml, report.Code);
        Assert.Contains("</wbr>", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the named and numeric character references of the soft hyphen become U+00AD, and that a heading keeps
    ///     its anchor and its title text free of the hints.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SoftHyphenEntity_BecomesTheCharacterAndAnchorIgnoresHints()
    {
        // Act
        var result = Parse("a&shy;b&#173;c&#xAD;d\n\n# Head<wbr>ing&shy;x\n");

        // Assert: the characters are in the text; the heading anchor is the slug of the visible letters
        Assert.Equal("a\u00ADb\u00ADc\u00ADd", InlineText.ToPlainText(Assert.IsType<Paragraph>(result.Document.Blocks[0]).Content));
        var heading = Assert.IsType<Heading>(result.Document.Blocks[1]);
        Assert.Equal("heading" + "x", heading.Id);
        Assert.Equal("Heading" + "x", InlineText.ToTitleText(heading.Content));
        Assert.Empty(result.Diagnostics);
    }
}
