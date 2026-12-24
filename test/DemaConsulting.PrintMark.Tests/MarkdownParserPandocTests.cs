namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Pandoc constructs of the MarkdownParser unit: fancy lists, heading attributes, page breaks, line
///     blocks, and bracketed spans with attributes.
/// </summary>
public class MarkdownParserPandocTests
{
    /// <summary>
    ///     Parses one Markdown text as a single source.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <returns>The parse result.</returns>
    private static ParseResult Parse(string text) =>
        MarkdownParser.Parse([new MarkdownSource("test.md", text)]);

    /// <summary>
    ///     Proves the style, the start, and the items of a list of every marker family.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <param name="numbering">The expected numbering.</param>
    /// <param name="delimiter">The expected delimiter.</param>
    /// <param name="start">The expected start.</param>
    [Theory]
    [InlineData("(a) one\n(b) two\n(c) three\n", "LowerAlpha", "TwoParens", 1)]
    [InlineData("b) one\nc) two\nd) three\n", "LowerAlpha", "OneParen", 2)]
    [InlineData("A.  one\nB.  two\nC.  three\n", "UpperAlpha", "Period", 1)]
    [InlineData("i. one\nii. two\niii. three\n", "LowerRoman", "Period", 1)]
    [InlineData("(IV) one\n(V) two\n(VI) three\n", "UpperRoman", "TwoParens", 4)]
    [InlineData("(3) one\n(4) two\n(5) three\n", "Decimal", "TwoParens", 3)]
    [InlineData("#. one\n#. two\n#. three\n", "Decimal", "Period", 1)]
    public void MarkdownParser_Parse_FancyList_HasStyleStartAndItems(string text, string numbering, string delimiter, int start)
    {
        // Act
        var result = Parse(text);

        // Assert: one numbered list with three items and the style of the source
        var list = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));
        Assert.True(list.Ordered);
        Assert.Equal(Enum.Parse<ListNumbering>(numbering), list.Numbering);
        Assert.Equal(Enum.Parse<ListDelimiter>(delimiter), list.Delimiter);
        Assert.Equal(start, list.StartNumber);
        Assert.Equal(3, list.Items.Count);
        Assert.Equal("one", InlineText.ToPlainText(Assert.IsType<Paragraph>(list.Items[0].Blocks[0]).Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an ordinary numbered list keeps the numbering and delimiter it always had.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_OrdinaryOrderedList_KeepsDecimalPeriod()
    {
        // Act
        var result = Parse("3) one\n4) two\n");

        // Assert
        var list = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal(ListNumbering.Decimal, list.Numbering);
        Assert.Equal(ListDelimiter.Period, list.Delimiter);
        Assert.Equal(3, list.StartNumber);
    }

    /// <summary>
    ///     Proves that two Pandoc lists of different styles that follow each other stay two lists.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AdjacentFancyLists_StayApart()
    {
        // Act: both use a period, which Markdig would join if the rewriting did not keep them apart
        var result = Parse("a. one\nb. two\n\n#. three\n\n(i) four\n\n(ii) five\n\nI.  six\nII.  seven\n");

        // Assert: four lists, each with its own style and items
        var lists = result.Document.Blocks.OfType<ListBlock>().ToList();
        Assert.Equal(
            ["LowerAlpha", "Decimal", "LowerRoman", "UpperRoman"],
            lists.Select(list => list.Numbering.ToString()).ToArray());
        Assert.Equal([2, 1, 2, 2], lists.Select(list => list.Items.Count).ToArray());
    }

    /// <summary>
    ///     Proves that a paragraph that starts with a marker that could start a sentence stays a paragraph with its text (the
    ///     sentence of the review: <c>(a) is a sentence.</c>), without a diagnostic, while the same marker with a second item
    ///     is a list.
    /// </summary>
    /// <param name="text">The Markdown text of one paragraph.</param>
    [Theory]
    [InlineData("(a) is a sentence.\n")]
    [InlineData("(1) is a sentence.\n")]
    [InlineData("a) is a sentence.\n")]
    [InlineData("i. is a sentence.\n")]
    [InlineData("I.  is a sentence.\n")]
    [InlineData("(i) is a sentence.\n")]
    [InlineData("J.  Smith wrote it.\n")]
    public void MarkdownParser_Parse_SolitaryFancyMarker_StaysAParagraph(string text)
    {
        // Act
        var result = Parse(text);

        // Assert: one paragraph with the text as written
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal(text.Trim(), InlineText.ToPlainText(paragraph.Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a marker straight after paragraph text stays text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FancyListAfterParagraphText_StaysParagraph()
    {
        // Act
        var result = Parse("Intro text\n(a) one\n(b) two\n");

        // Assert: one paragraph, nothing was dropped
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Contains("(a) one", InlineText.ToPlainText(paragraph.Content), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a nested Pandoc list keeps its own style inside an item.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NestedFancyList_HasItsOwnStyle()
    {
        // Act
        var result = Parse("1. top\n\n   (a) nested one\n   (b) nested two\n");

        // Assert
        var outer = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));
        var inner = Assert.IsType<ListBlock>(Assert.Single(outer.Items).Blocks[^1]);
        Assert.Equal(ListNumbering.LowerAlpha, inner.Numbering);
        Assert.Equal(ListDelimiter.TwoParens, inner.Delimiter);
        Assert.Equal(2, inner.Items.Count);
    }

    /// <summary>
    ///     Proves that the dash of a heading is not in its text, its anchor, or its identifier.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingDash_NotInTextSlugOrAnchor()
    {
        // Act
        var result = Parse("## Title {-}\n");

        // Assert
        var heading = Assert.IsType<Heading>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Title", InlineText.ToPlainText(heading.Content));
        Assert.Equal("title", heading.Id);
        Assert.Equal("title", heading.Anchor);
        Assert.False(heading.Numbered);
        Assert.True(heading.Listed);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a class and an identifier together keep both.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingUnnumberedClassWithId_KeepsIdAndFlag()
    {
        // Act
        var result = Parse("# Preface {.unnumbered #front}\n");

        // Assert
        var heading = Assert.IsType<Heading>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Preface", InlineText.ToPlainText(heading.Content));
        Assert.Equal("front", heading.Anchor);
        Assert.False(heading.Numbered);
    }

    /// <summary>
    ///     Proves that the unlisted class clears the flag for the contents.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingUnlisted_Flag()
    {
        // Act
        var result = Parse("# Hidden {.unlisted}\n\n# Both {.unnumbered .unlisted}\n\n# Plain\n");

        // Assert
        var headings = result.Document.Blocks.OfType<Heading>().ToList();
        Assert.True(headings[0].Numbered);
        Assert.False(headings[0].Listed);
        Assert.False(headings[1].Numbered);
        Assert.False(headings[1].Listed);
        Assert.True(headings[2].Numbered && headings[2].Listed);
        Assert.Equal("Hidden", InlineText.ToPlainText(headings[0].Content));
    }

    /// <summary>
    ///     Proves that braces that are not attributes stay in the text of a heading.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingBraceWordWithoutAttributes_StaysText()
    {
        // Act
        var result = Parse("## Fill in {Placeholder}\n");

        // Assert
        var heading = Assert.IsType<Heading>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Fill in {Placeholder}", InlineText.ToPlainText(heading.Content));
        Assert.True(heading.Numbered);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an unknown class and a key-value pair are reported once each as information and dropped.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingUnknownClass_InfoPM0051OncePerName()
    {
        // Act
        var result = Parse("# One {.fancy}\n\n# Two {.fancy .unnumbered key=value}\n\n# Three {key=\"other value\"}\n");

        // Assert: .fancy once, key once, both information
        var infos = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.PandocAttributeIgnored).ToList();
        Assert.Equal(2, infos.Count);
        Assert.All(infos, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.Contains(".fancy", infos[0].Message, StringComparison.Ordinal);
        Assert.Contains("key", infos[1].Message, StringComparison.Ordinal);
        Assert.Equal(1, infos[0].Line);
        Assert.Equal("Three", InlineText.ToPlainText(Assert.IsType<Heading>(result.Document.Blocks[2]).Content));
    }

    /// <summary>
    ///     Proves that every spelling of a page break becomes a page break block between the neighbors.
    /// </summary>
    /// <param name="marker">The spelling.</param>
    [Theory]
    [InlineData("\\newpage")]
    [InlineData("\\pagebreak")]
    [InlineData("\\clearpage")]
    [InlineData("<pagebreak/>")]
    [InlineData("<pagebreak />")]
    [InlineData("<PageBreak/>")]
    [InlineData("<pagebreak></pagebreak>")]
    [InlineData("<pagebreak> </pagebreak>")]
    public void MarkdownParser_Parse_PageBreakVariants_AllSpellings_BecomePageBreak(string marker)
    {
        // Act
        var result = Parse($"Before\n\n{marker}\n\nAfter\n");

        // Assert: paragraph, page break, paragraph, and nothing was reported
        Assert.Collection(
            result.Document.Blocks,
            block => Assert.IsType<Paragraph>(block),
            block => Assert.Equal(3, Assert.IsType<PageBreak>(block).Line),
            block => Assert.IsType<Paragraph>(block));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a marker among other text stays text and nothing is dropped.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PageBreakInsideText_StaysText()
    {
        // Act
        var result = Parse("Words \\newpage more words\n\nLine one\n\\newpage\n");

        // Assert: two paragraphs, no page break
        Assert.Equal(2, result.Document.Blocks.Count);
        Assert.DoesNotContain(result.Document.Blocks, block => block is PageBreak);
        Assert.Contains("\\newpage", InlineText.ToPlainText(Assert.IsType<Paragraph>(result.Document.Blocks[0]).Content), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the lines of a line block are kept apart with their indent.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LineBlock_KeepsBreaksAndLeadingSpaces()
    {
        // Act
        var result = Parse("| line one\n|   indented line\n| line three\n");

        // Assert: one paragraph, three lines joined by hard breaks, the indent as no-break spaces
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Collection(
            paragraph.Content,
            inline => Assert.Equal("line one", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.IsType<HardBreak>(inline),
            inline => Assert.Equal("\u00A0\u00A0indented line", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.IsType<HardBreak>(inline),
            inline => Assert.Equal("line three", Assert.IsType<TextRun>(inline).Text));
    }

    /// <summary>
    ///     Proves that a line without a bar continues the line before it, and an empty bar line is an empty line.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LineBlockContinuationLine_JoinsPreviousLine()
    {
        // Act
        var result = Parse("| first part\ncontinued here\n|\n| last\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Collection(
            paragraph.Content,
            inline => Assert.Equal("first part continued here", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.IsType<HardBreak>(inline),
            inline => Assert.IsType<HardBreak>(inline),
            inline => Assert.Equal("last", Assert.IsType<TextRun>(inline).Text));
    }

    /// <summary>
    ///     Proves that inline formatting inside the lines of a line block is kept.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LineBlockInlineFormatting_Kept()
    {
        // Act
        var result = Parse("| **bold** and *italic*\n| `code` end\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Contains(paragraph.Content, inline => inline is Strong);
        Assert.Contains(paragraph.Content, inline => inline is Emphasis);
        Assert.Contains(paragraph.Content, inline => inline is CodeSpan);
        Assert.Equal(1, paragraph.Content.Count(inline => inline is HardBreak));
    }

    /// <summary>
    ///     Proves that text that only looks like a line block or a table stays a paragraph or table.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PipeTableLookingLines_AreNotALineBlock()
    {
        // Act
        var table = Parse("| a | b |\n|---|---|\n| 1 | 2 |\n");
        var glued = Parse("|a is not a line block\n");

        // Assert: a real table; text kept as it was
        Assert.IsType<TableBlock>(Assert.Single(table.Document.Blocks));
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(glued.Document.Blocks));
        Assert.Equal("|a is not a line block", InlineText.ToPlainText(paragraph.Content));
    }

    /// <summary>
    ///     Proves that a style attribute is dropped with information and the text of the span is kept.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SpanStyleAttribute_TextKeptInfoPM0051()
    {
        // Act
        var result = Parse("Some [red words]{style=\"color:red\"} here.\n");

        // Assert: the brackets and the attribute are gone, the words stay, one Info
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Some red words here.", InlineText.ToPlainText(paragraph.Content));
        Assert.DoesNotContain(paragraph.Content, inline => inline is Span);
        var info = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PandocAttributeIgnored, info.Code);
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Contains("style", info.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the class of a span is applied while the other attributes are dropped.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SpanClassWithStyle_AppliesClassDropsStyle()
    {
        // Act
        var result = Parse("A [word]{.mark #anchor style=\"x\"} and [other]{.mark}.\n");

        // Assert: two spans of the class, the id and the style reported once each
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal(2, paragraph.Content.OfType<Span>().Count(span => span.ClassName == "mark"));
        var names = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.PandocAttributeIgnored).Select(d => d.Message).ToList();
        Assert.Equal(2, names.Count);
    }

    /// <summary>
    ///     Proves that braces without attributes after brackets stay text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SpanFieldBraces_StayText()
    {
        // Act
        var result = Parse("Value [x]{field} and [y]{-} and [z]{}.\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Value [x]{field} and [y]{-} and [z]{}.", InlineText.ToPlainText(paragraph.Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the heading text of a span with a style carries no brackets into the anchor.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SpanInHeading_AnchorUsesText()
    {
        // Act
        var result = Parse("## The [big]{style=\"x\"} one\n");

        // Assert
        var heading = Assert.IsType<Heading>(Assert.Single(result.Document.Blocks));
        Assert.Equal("the-big-one", heading.Anchor);
        Assert.Equal("The big one", InlineText.ToPlainText(heading.Content));
    }

    /// <summary>
    ///     Proves that the same input gives the same model.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PandocConstructs_AreDeterministic()
    {
        // Arrange
        const string text = "# T {-}\n\n(a) x\n(b) y\n\n\\newpage\n\n| l1\n| l2\n\n[s]{.c k=v}\n";

        // Act
        var first = Parse(text);
        var second = Parse(text);

        // Assert
        Assert.Equal(first.Document.Blocks.Count, second.Document.Blocks.Count);
        Assert.Equal(first.Diagnostics.Select(d => d.Message), second.Diagnostics.Select(d => d.Message));
    }
}
