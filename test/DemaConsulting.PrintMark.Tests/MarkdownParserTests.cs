namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the MarkdownParser unit: Markdown text in, document model and diagnostics out.
/// </summary>
public class MarkdownParserTests
{
    /// <summary>
    ///     Parses one Markdown text as a single source.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <param name="name">The source name.</param>
    /// <returns>The parse result.</returns>
    private static ParseResult Parse(string text, string name = "test.md") =>
        MarkdownParser.Parse([new MarkdownSource(name, text)]);

    /// <summary>
    ///     Gets the inline content of the only paragraph of a parse result.
    /// </summary>
    /// <param name="result">The parse result; must hold exactly one paragraph.</param>
    /// <returns>The inline content of the paragraph.</returns>
    private static IReadOnlyList<IInline> ParagraphContent(ParseResult result) =>
        Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content;

    /// <summary>
    ///     Proves that a null source list is rejected.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NullSources_ThrowsArgumentNullException()
    {
        // Act / Assert: null is a programming error
        Assert.Throws<ArgumentNullException>(() => MarkdownParser.Parse(null!, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a null element in the source list is rejected.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NullElement_ThrowsArgumentException()
    {
        // Arrange: a list holding a null source
        MarkdownSource[] sources = [null!];

        // Act / Assert: the null element is rejected
        Assert.Throws<ArgumentException>(() => MarkdownParser.Parse(sources, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that no sources parse to an empty document without diagnostics.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NoSources_ReturnsEmptyDocument()
    {
        // Act: parse an empty list
        var result = MarkdownParser.Parse([], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: nothing in, nothing out
        Assert.Empty(result.Document.SourceNames);
        Assert.Empty(result.Document.Blocks);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that empty or blank text yields no blocks and no diagnostics.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_BlankText_ReturnsNoBlocks()
    {
        foreach (var text in new[] { string.Empty, "\n\n   \n" })
        {
            // Act: parse blank text
            var result = Parse(text);

            // Assert: the source is recorded but contributes nothing
            Assert.Equal(["test.md"], result.Document.SourceNames);
            Assert.Empty(result.Document.Blocks);
            Assert.Empty(result.Diagnostics);
        }
    }

    /// <summary>
    ///     Proves that all six levels of ATX heading are recognized with their text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AtxHeadings_ReturnsLevelsOneToSix()
    {
        // Arrange: one heading per level
        const string text = "# One\n\n## Two\n\n### Three\n\n#### Four\n\n##### Five\n\n###### Six\n";

        // Act
        var result = Parse(text);

        // Assert: six headings with ascending levels and their text
        var headings = result.Document.Blocks.Cast<Heading>().ToList();
        Assert.Equal([1, 2, 3, 4, 5, 6], headings.Select(h => h.Level));
        Assert.Equal(["One", "Two", "Three", "Four", "Five", "Six"], headings.Select(h => InlineText.ToPlainText(h.Content)));
    }

    /// <summary>
    ///     Proves that underlined (setext) headings are recognized as levels one and two.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SetextHeadings_ReturnsLevelsOneAndTwo()
    {
        // Arrange: an equals-underlined and a dash-underlined heading
        const string text = "Title\n=====\n\nSubtitle\n--------\n";

        // Act
        var result = Parse(text);

        // Assert: level 1 then level 2
        var headings = result.Document.Blocks.Cast<Heading>().ToList();
        Assert.Equal([1, 2], headings.Select(h => h.Level));
        Assert.Equal(["Title", "Subtitle"], headings.Select(h => InlineText.ToPlainText(h.Content)));
    }

    /// <summary>
    ///     Proves that two paragraphs separated by a blank line become two blocks with their one-based start lines.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Paragraphs_ReturnsBlocksWithOneBasedLines()
    {
        // Act: a paragraph, a blank line, and a heading
        var result = Parse("first\n\nsecond\nstill second\n\n# Heading\n");

        // Assert: blocks start at lines 1, 3, and 6
        Assert.Equal([1, 3, 6], result.Document.Blocks.Select(b => b.Line));
        Assert.All(result.Document.Blocks, b => Assert.Equal("test.md", b.SourceName));
    }

    /// <summary>
    ///     Proves that a wrapped line becomes a soft break and a backslash or two-space break becomes a hard break.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LineBreaks_DistinguishSoftAndHard()
    {
        // Act: soft wrap, two-space hard break, backslash hard break
        var content = ParagraphContent(Parse("one\ntwo  \nthree\\\nfour"));

        // Assert: text, soft, text, hard, text, hard, text
        Assert.Collection(
            content,
            i => Assert.Equal("one", Assert.IsType<TextRun>(i).Text),
            i => Assert.IsType<SoftBreak>(i),
            i => Assert.Equal("two", Assert.IsType<TextRun>(i).Text),
            i => Assert.IsType<HardBreak>(i),
            i => Assert.Equal("three", Assert.IsType<TextRun>(i).Text),
            i => Assert.IsType<HardBreak>(i),
            i => Assert.Equal("four", Assert.IsType<TextRun>(i).Text));
    }

    /// <summary>
    ///     Proves that emphasis, strong emphasis, strikethrough, and code spans are mapped to their model kinds.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineFormatting_MapsToModelKinds()
    {
        // Act: star and underscore emphasis, strong, strikethrough, and a code span
        var content = ParagraphContent(Parse("*a* _b_ **c** __d__ ~~e~~ `f`"));

        // Assert: the formatted runs appear in order with their text
        var formatted = content.Where(i => i is not TextRun).ToList();
        Assert.Collection(
            formatted,
            i => Assert.Equal("a", InlineText.ToPlainText(Assert.IsType<Emphasis>(i).Content)),
            i => Assert.Equal("b", InlineText.ToPlainText(Assert.IsType<Emphasis>(i).Content)),
            i => Assert.Equal("c", InlineText.ToPlainText(Assert.IsType<Strong>(i).Content)),
            i => Assert.Equal("d", InlineText.ToPlainText(Assert.IsType<Strong>(i).Content)),
            i => Assert.Equal("e", InlineText.ToPlainText(Assert.IsType<Strikethrough>(i).Content)),
            i => Assert.Equal("f", Assert.IsType<CodeSpan>(i).Text));
    }

    /// <summary>
    ///     Proves that emphasis nested inside strong emphasis keeps its nesting.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NestedEmphasis_KeepsNesting()
    {
        // Act: italic text inside bold text
        var content = ParagraphContent(Parse("**bold *both* bold**"));

        // Assert: one strong run containing an emphasis run
        var strong = Assert.IsType<Strong>(Assert.Single(content));
        Assert.Contains(strong.Content, i => i is Emphasis);
        Assert.Equal("bold both bold", InlineText.ToPlainText(strong.Content));
    }

    /// <summary>
    ///     Proves that a span <c>[text]{.class}</c> becomes a span inline with its class in a paragraph, a heading, and a
    ///     list item, with the text around it kept in order and no diagnostic.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_InParagraphHeadingAndList()
    {
        // Act
        var result = Parse("Fill [the field]{.placeholder} now.\n\n# Notes [on]{.caps} spans\n\n- an item with [a span]{.label}\n");

        // Assert: the paragraph
        Assert.Empty(result.Diagnostics);
        var paragraph = Assert.IsType<Paragraph>(result.Document.Blocks[0]);
        Assert.Collection(
            paragraph.Content,
            inline => Assert.Equal("Fill ", Assert.IsType<TextRun>(inline).Text),
            inline =>
            {
                var span = Assert.IsType<Span>(inline);
                Assert.Equal("placeholder", span.ClassName);
                Assert.Equal("the field", Assert.IsType<TextRun>(Assert.Single(span.Content)).Text);
            },
            inline => Assert.Equal(" now.", Assert.IsType<TextRun>(inline).Text));

        // Assert: the heading keeps the span and the text around it
        var heading = Assert.IsType<Heading>(result.Document.Blocks[1]);
        Assert.Collection(
            heading.Content,
            inline => Assert.Equal("Notes ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("caps", Assert.IsType<Span>(inline).ClassName),
            inline => Assert.Equal(" spans", Assert.IsType<TextRun>(inline).Text));

        // Assert: the list item
        var item = Assert.IsType<ListBlock>(result.Document.Blocks[2]).Items[0];
        var itemParagraph = Assert.IsType<Paragraph>(Assert.Single(item.Blocks));
        Assert.Collection(
            itemParagraph.Content,
            inline => Assert.Equal("an item with ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("label", Assert.IsType<Span>(inline).ClassName));
    }

    /// <summary>
    ///     Proves that the identifier and the anchor of a heading with a span are made from the words without the markers, so
    ///     that a link written with that anchor finds the heading.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_InHeading_IdentifierAndAnchorFollowTheWords()
    {
        // Act
        var result = Parse("# Notes [on]{.caps} spans\n\nSee [the notes](#notes-on-spans).\n");

        // Assert: the heading reads as the words and has the anchor of the words
        Assert.Empty(result.Diagnostics);
        var heading = Assert.IsType<Heading>(result.Document.Blocks[0]);
        Assert.Equal("Notes on spans", InlineText.ToPlainText(heading.Content));
        Assert.Equal("notes-on-spans", heading.Anchor);

        // Assert: a link to the heading by the words that a reader sees finds it
        var link = Assert.Single(Assert.IsType<Paragraph>(result.Document.Blocks[1]).Content.OfType<Link>());
        Assert.Equal(heading.Destination, link.Destination);
    }

    /// <summary>
    ///     Proves that a span may hold emphasis, a code span, and a link, and that the formatting inside it is kept.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_WithEmphasisCodeAndLink()
    {
        // Act
        var content = ParagraphContent(Parse("[a *b* `c` [d](https://example.com/)]{.x} and **[e]{.y}**"));

        // Assert: the first span holds all the inline kinds in order
        var span = Assert.IsType<Span>(content[0]);
        Assert.Equal("x", span.ClassName);
        Assert.Collection(
            span.Content,
            inline => Assert.Equal("a ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.IsType<Emphasis>(inline),
            inline => Assert.Equal(" ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("c", Assert.IsType<CodeSpan>(inline).Text),
            inline => Assert.Equal(" ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("https://example.com/", Assert.IsType<Link>(inline).Uri));

        // Assert: a span inside strong text stays inside it
        var strong = Assert.IsType<Strong>(content[^1]);
        Assert.Equal("y", Assert.IsType<Span>(Assert.Single(strong.Content)).ClassName);
    }

    /// <summary>
    ///     Proves that spans may nest and follow each other directly, each with its own class.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_NestedAndAdjacent()
    {
        // Act
        var content = ParagraphContent(Parse("[a [b]{.y} c]{.x}[d]{.z}"));

        // Assert
        Assert.Equal(2, content.Count);
        var outer = Assert.IsType<Span>(content[0]);
        Assert.Equal("x", outer.ClassName);
        Assert.Collection(
            outer.Content,
            inline => Assert.Equal("a ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("y", Assert.IsType<Span>(inline).ClassName),
            inline => Assert.Equal(" c", Assert.IsType<TextRun>(inline).Text));
        Assert.Equal("z", Assert.IsType<Span>(content[1]).ClassName);
        Assert.Equal("a b cd", InlineText.ToPlainText(content));
    }

    /// <summary>
    ///     Proves that escaped brackets, a marker without an opener, a gap before the marker, an invalid class, an empty
    ///     span, and a marker with an escaped brace, dot, or name character all stay text (with the escaped characters as the
    ///     reader sees them), and that nothing is reported for them.
    /// </summary>
    [Theory]
    [InlineData("\\[a\\]{.x} stays", "[a]{.x} stays")]
    [InlineData("a] {.x} and [b] {.x}", "a] {.x} and [b] {.x}")]
    [InlineData("see x]{.c} here", "see x]{.c} here")]
    [InlineData("[a]{.1x} and [b]{.} and [c]{.x y}", "[a]{.1x} and [b]{.} and [c]{.x y}")]
    [InlineData("an empty []{.x} span", "an empty []{.x} span")]
    [InlineData("[x]\\{.c}", "[x]{.c}")]
    [InlineData("[x]{\\.c}", "[x]{.c}")]
    [InlineData("[x]{.c\\}", "[x]{.c}")]
    [InlineData("[x]{.\\c}", "[x]{.\\c}")]
    [InlineData("[x]{.a\\-b}", "[x]{.a-b}")]
    public void MarkdownParser_Parse_Span_UnmatchedOrEscaped_StaysText(string markdown, string expected)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected, Assert.IsType<TextRun>(Assert.Single(ParagraphContent(result))).Text);
    }

    /// <summary>
    ///     Proves that escaped brackets in the same paragraph as a span stay text while the span still forms, with the
    ///     escaped characters as the reader sees them.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_EscapedBracketsNextToASpan_StayTextAndTheSpanForms()
    {
        // Act
        var result = Parse("\\[a\\]{.c} and [b]{.c} and [x]\\{.c}.");

        // Assert: the escaped markers are text, the unescaped one is a span
        Assert.Empty(result.Diagnostics);
        Assert.Collection(
            ParagraphContent(result),
            inline => Assert.Equal("[a]{.c} and ", Assert.IsType<TextRun>(inline).Text),
            inline =>
            {
                var span = Assert.IsType<Span>(inline);
                Assert.Equal("c", span.ClassName);
                Assert.Equal("b", Assert.IsType<TextRun>(Assert.Single(span.Content)).Text);
            },
            inline => Assert.Equal(" and [x]{.c}.", Assert.IsType<TextRun>(inline).Text));
    }

    /// <summary>
    ///     Proves that text without a span marker is converted as it always was: brackets and braces that are only
    ///     characters, a link, and a code span that holds a marker all stay what they are, and no span is made.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NoSpanMarker_ConvertsAsBefore()
    {
        // Act
        var result = Parse("Plain [bracket] text with {braces} and {.dot}, a [link](https://example.com/) and `code [x]{.c}`.");

        // Assert: text, one link, and one code span with its text as written
        Assert.Empty(result.Diagnostics);
        var content = ParagraphContent(result);
        Assert.DoesNotContain(content, inline => inline is Span);
        Assert.Collection(
            content,
            inline => Assert.Equal("Plain [bracket] text with {braces} and {.dot}, a ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("https://example.com/", Assert.IsType<Link>(inline).Uri),
            inline => Assert.Equal(" and ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("code [x]{.c}", Assert.IsType<CodeSpan>(inline).Text),
            inline => Assert.Equal(".", Assert.IsType<TextRun>(inline).Text));
    }

    /// <summary>
    ///     Proves that the field-like text of a document is not swallowed as attributes: braces around a name stay text, also
    ///     next to a span.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_FieldBracesInText_AreUntouched()
    {
        // Act
        var content = ParagraphContent(Parse("Use {title} and {version} in [text]{.c} {x}."));

        // Assert
        Assert.Collection(
            content,
            inline => Assert.Equal("Use {title} and {version} in ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("text", InlineText.ToPlainText(Assert.IsType<Span>(inline).Content)),
            inline => Assert.Equal(" {x}.", Assert.IsType<TextRun>(inline).Text));
    }

    /// <summary>
    ///     Proves that a span after a bracket that was never closed is still found, and that the open bracket is kept as text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_AfterAnUnclosedBracket_IsFoundAndKeepsTheBracket()
    {
        // Act
        var result = Parse("Text [lone bracket and [x]{.p} here.");

        // Assert
        Assert.Empty(result.Diagnostics);
        var content = ParagraphContent(result);
        Assert.Collection(
            content,
            inline => Assert.Equal("Text [lone bracket and ", Assert.IsType<TextRun>(inline).Text),
            inline => Assert.Equal("p", Assert.IsType<Span>(inline).ClassName),
            inline => Assert.Equal(" here.", Assert.IsType<TextRun>(inline).Text));
    }

    /// <summary>
    ///     Proves that the attributes written after an image are still dropped (not written as text) in a paragraph that also
    ///     holds a span, and that the image is an inline image.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Span_NextToAnInlineImage_StillDropsTheImageAttributes()
    {
        // Act
        var result = Parse("A ![alt](pic.png){width=50%} and [span]{.c}.");

        // Assert: the image is placed on the line (no report) and the attributes are gone from the text
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedImage);
        var content = ParagraphContent(result);
        Assert.Equal("A alt and span.", InlineText.ToPlainText(content));
        Assert.Contains(content, inline => inline is InlineImage { Alt: "alt" });
        Assert.Contains(content, inline => inline is Span { ClassName: "c" });
    }

    /// <summary>
    ///     Proves that escapes and entities are resolved and merged into a single text run.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_EscapesAndEntities_AreResolvedIntoOneTextRun()
    {
        // Act: an escaped asterisk, a named entity, and a numeric entity
        var content = ParagraphContent(Parse("\\*not emphasis\\* &amp; &copy; &#169;"));

        // Assert: one run with the decoded characters
        var run = Assert.IsType<TextRun>(Assert.Single(content));
        Assert.Equal("*not emphasis* & \u00A9 \u00A9", run.Text);
    }

    /// <summary>
    ///     Proves that a tight bulleted list yields a bulleted, tight list with one item per line.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_BulletList_ReturnsTightBulletedList()
    {
        // Act: three bullets without blank lines
        var result = Parse("- one\n- two\n- three\n");

        // Assert: an unordered, tight list of three items
        var list = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));
        Assert.False(list.Ordered);
        Assert.True(list.Tight);
        Assert.Equal(3, list.Items.Count);
        Assert.Equal([1, 2, 3], list.Items.Select(i => i.Line));
    }

    /// <summary>
    ///     Proves that a numbered list keeps its start number and that blank lines between items make it loose.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_OrderedList_KeepsStartNumberAndLooseness()
    {
        // Act: a list that starts at 3 with blank lines between the items
        var result = Parse("3. three\n\n4. four\n");

        // Assert: ordered, starting at 3, and loose
        var list = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));
        Assert.True(list.Ordered);
        Assert.Equal(3, list.StartNumber);
        Assert.False(list.Tight);
        Assert.Equal(2, list.Items.Count);
    }

    /// <summary>
    ///     Proves that a list nested inside an item is parsed into the item's blocks.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_NestedList_IsContainedInItem()
    {
        // Act: a numbered item holding a bulleted sub-list
        var result = Parse("1. outer\n   - inner a\n   - inner b\n2. next\n");

        // Assert: the first item holds a paragraph and a two-item bulleted list
        var list = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));
        var first = list.Items[0];
        Assert.IsType<Paragraph>(first.Blocks[0]);
        var inner = Assert.IsType<ListBlock>(first.Blocks[1]);
        Assert.False(inner.Ordered);
        Assert.Equal(2, inner.Items.Count);
    }

    /// <summary>
    ///     Proves that a block quote contains its paragraphs and nested blocks.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_BlockQuote_ContainsNestedBlocks()
    {
        // Act: a quote with a paragraph and a list
        var result = Parse("> quoted text\n>\n> - item\n");

        // Assert: one quote holding a paragraph and a list
        var quote = Assert.IsType<BlockQuote>(Assert.Single(result.Document.Blocks));
        Assert.IsType<Paragraph>(quote.Blocks[0]);
        Assert.IsType<ListBlock>(quote.Blocks[1]);
    }

    /// <summary>
    ///     Proves that a fenced code block keeps its text and language.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FencedCode_KeepsTextAndLanguage()
    {
        // Act: a fenced block with an info string
        var result = Parse("```csharp\nvar x = 1;\n  indented();\n```\n");

        // Assert: the code is verbatim and the language is named
        var code = Assert.IsType<CodeBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal("var x = 1;\n  indented();", code.Text);
        Assert.Equal("csharp", code.Language);
    }

    /// <summary>
    ///     Proves that only the first word of the info string of a fence is the language: attributes after it are not.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FencedCodeWithAttributes_KeepsOnlyFirstWordAsLanguage()
    {
        // Act: fences with attributes after the language, and with spaces before it
        var attributes = Parse("```csharp title=\"Program.cs\" {1,3}\nx\n```\n");
        var spaced = Parse("```   python   extra words\ny\n```\n");

        // Assert: the language is a single word and the code is untouched
        var first = Assert.IsType<CodeBlock>(Assert.Single(attributes.Document.Blocks));
        Assert.Equal("csharp", first.Language);
        Assert.Equal("x", first.Text);
        Assert.Equal("python", Assert.IsType<CodeBlock>(Assert.Single(spaced.Document.Blocks)).Language);
    }

    /// <summary>
    ///     Proves that an indented code block has no language and that a fence without a language has none either.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IndentedAndPlainFencedCode_HaveNoLanguage()
    {
        // Act: an indented block and a plain fenced block
        var indented = Parse("para\n\n    code line\n");
        var fenced = Parse("```\nplain\n```\n");

        // Assert: both are code blocks without a language
        var first = Assert.IsType<CodeBlock>(indented.Document.Blocks[1]);
        Assert.Equal("code line", first.Text);
        Assert.Null(first.Language);
        Assert.Null(Assert.IsType<CodeBlock>(Assert.Single(fenced.Document.Blocks)).Language);
    }

    /// <summary>
    ///     Proves that Windows line endings in code are normalized and trailing blank lines are dropped.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CodeWithWindowsLineEndings_NormalizesToLineFeeds()
    {
        // Act: a fenced block written with carriage return and line feed and a trailing blank line
        var result = Parse("```\r\nline1\r\nline2\r\n\r\n```\r\n");

        // Assert: lines are joined by line feeds only, with no trailing blank line
        var code = Assert.IsType<CodeBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal("line1\nline2", code.Text);
    }

    /// <summary>
    ///     Proves that a lone carriage return (old Mac line ends) in fenced and indented code is normalized to a line feed
    ///     too, so no code text keeps a carriage return (finding MarkdownParser#4).
    /// </summary>
    [Theory]
    [InlineData("```\rline1\rline2\r\r```\r")]
    [InlineData("```\nline1\rline2\n```\n")]
    public void MarkdownParser_Parse_CodeWithLoneCarriageReturns_NormalizesToLineFeeds(string markdown)
    {
        // Act
        var result = Parse(markdown);

        // Assert: no carriage return survives in any code block
        var code = Assert.IsType<CodeBlock>(Assert.Single(result.Document.Blocks));
        Assert.DoesNotContain('\r', code.Text);
        Assert.StartsWith("line1\nline2", code.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a horizontal rule becomes a thematic break between paragraphs.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ThematicBreak_ReturnsBreakBetweenParagraphs()
    {
        // Act: a paragraph, a rule, and a paragraph
        var result = Parse("before\n\n***\n\nafter\n");

        // Assert: paragraph, break, paragraph, with the break on line 3
        Assert.Collection(
            result.Document.Blocks,
            b => Assert.IsType<Paragraph>(b),
            b => Assert.Equal(3, Assert.IsType<ThematicBreak>(b).Line),
            b => Assert.IsType<Paragraph>(b));
    }

    /// <summary>
    ///     Proves that inline links, autolinks, bare web addresses, and mail addresses become links with normalized
    ///     absolute addresses.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AbsoluteLinks_BecomeLinksWithNormalizedAddresses()
    {
        // Act: an inline link, an angle-bracket autolink, a bare www address, and a mail autolink
        var result = Parse("[text](https://example.com/a) <https://example.org> www.example.net <me@example.com>");

        // Assert: four links with their normalized addresses and no diagnostics
        var links = ParagraphContent(result).OfType<Link>().ToList();
        Assert.Equal(
            ["https://example.com/a", "https://example.org/", "http://www.example.net/", "mailto:me@example.com"],
            links.Select(l => l.Uri));
        Assert.Equal("text", InlineText.ToPlainText(links[0].Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a link with no text shows its address as the link text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LinkWithoutText_ShowsAddress()
    {
        // Act: a link whose text is empty
        var content = ParagraphContent(Parse("[](https://example.com/x)"));

        // Assert: the link text is the address
        var link = Assert.IsType<Link>(Assert.Single(content));
        Assert.Equal("https://example.com/x", InlineText.ToPlainText(link.Content));
    }

    /// <summary>
    ///     Proves that a link without text whose target is not an absolute web or mail address keeps the target as
    ///     visible text and is reported, so that nothing is lost.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnsupportedLinkWithoutText_ShowsTargetAsText()
    {
        // Act: a relative link and an anchor link, both with empty text
        var result = Parse("see [](other.md) and [](#top)");

        // Assert: the targets are written as text, no link remains, and each link is reported
        var content = ParagraphContent(result);
        Assert.DoesNotContain(content, i => i is Link);
        Assert.Equal("see other.md and #top", InlineText.ToPlainText(content));
        Assert.Equal(1, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedLinkTarget));
        Assert.Equal(1, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.LinkTargetNotFound));
    }

    /// <summary>
    ///     Proves that a reference-style link is resolved through its definition and the definition itself is not
    ///     printed.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ReferenceLink_ResolvesDefinitionAndHidesIt()
    {
        // Act: a reference link and its definition
        var result = Parse("[docs][ref]\n\n[ref]: https://example.com/docs\n");

        // Assert: one paragraph with a link, and the definition produced no block
        var link = Assert.IsType<Link>(Assert.Single(ParagraphContent(result)));
        Assert.Equal("https://example.com/docs", link.Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a relative link to a file outside the document and an anchor that does not exist are written as
    ///     plain text and reported with their line.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_RelativeAndAnchorLinks_BecomeTextWithWarnings()
    {
        // Act: a relative file link and an anchor link on line 3
        var result = Parse("intro\n\nsee [guide](other.md) and [part](#section)");

        // Assert: no links, the text remains, and a PM0006 and a PM0028 warning point at line 3
        var content = Assert.IsType<Paragraph>(result.Document.Blocks[1]).Content;
        Assert.DoesNotContain(content, i => i is Link);
        Assert.Equal("see guide and part", InlineText.ToPlainText(content));
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal([DiagnosticCodes.UnsupportedLinkTarget, DiagnosticCodes.LinkTargetNotFound], result.Diagnostics.Select(d => d.Code));
        Assert.All(result.Diagnostics, d =>
        {
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.Equal("test.md", d.Source);
            Assert.Equal(3, d.Line);
        });
    }

    /// <summary>
    ///     Proves that a link with an unsafe scheme is never kept as a link.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnsafeScheme_BecomesTextWithWarning()
    {
        // Act: a script link and a file link
        var result = Parse("[a](javascript:alert(1)) [b](file:///etc/passwd)");

        // Assert: no links and one warning each
        Assert.DoesNotContain(ParagraphContent(result), i => i is Link);
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedLinkTarget));
    }

    /// <summary>
    ///     Proves that an image in a paragraph is an inline image with its alternative text (empty when it has none), and
    ///     that a remote image is replaced by its alternative text or a placeholder and reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Image_BecomesInlineImageOrAltTextWithWarning()
    {
        // Act: a local image with alternative text and one without, then remote ones
        var local = Parse("![A cat](cat.png) and ![](dog.png)");
        var remote = Parse("![A cat](https://example.org/cat.png) and ![](https://example.org/dog.png)");

        // Assert: the local images are placed on the line; the remote ones leave the alt text or a placeholder with a PM0002 each
        Assert.Equal(["A cat", string.Empty], ParagraphContent(local).OfType<InlineImage>().Select(image => image.Alt));
        Assert.Empty(local.Diagnostics);
        Assert.Equal("A cat and [image]", InlineText.ToPlainText(ParagraphContent(remote)));
        Assert.Equal(2, remote.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedImage));
    }

    /// <summary>
    ///     Proves that a table is read into the table model without a diagnostic.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Table_BecomesTableBlockWithoutDiagnostics()
    {
        // Act: a table with a header and one body row
        var result = Parse("| a | b |\n|---|---|\n| 1 | 2 |\n");

        // Assert: one table block with the header and the body row, and nothing reported
        var table = Assert.IsType<TableBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal("a | b", string.Join(" | ", table.Header[0].Cells.Select(cell => InlineText.ToPlainText(cell.Content))));
        Assert.Equal("1 | 2", string.Join(" | ", table.Body[0].Cells.Select(cell => InlineText.ToPlainText(cell.Content))));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(1, table.Line);
    }

    /// <summary>
    ///     Proves that an HTML block keeps only its text and is reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HtmlBlock_KeepsTextWithWarning()
    {
        // Act: a block-level element with nested tags and an entity
        var result = Parse("<div class=\"x\">\n<p>Hello &amp; <b>world</b></p>\n</div>\n");

        // Assert: the text remains as a paragraph and one PM0003 warning is reported
        Assert.Equal("Hello & world", InlineText.ToPlainText(ParagraphContent(result)));
        Assert.Equal(DiagnosticCodes.UnsupportedHtmlBlock, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a greater-than sign inside a quoted attribute value does not end the tag of an HTML block, so the
    ///     text after the tag is the visible text and nothing of the attribute leaks into it (finding MarkdownParser#2).
    /// </summary>
    [Theory]
    [InlineData("<div title=\"a > b\">Visible text</div>\n", "Visible text")]
    [InlineData("<div title='x > y' data-k=\"1 > 0\">One <b title=\"a>b\">two</b></div>\n", "One two")]
    [InlineData("<p>Plain > text</p>\n", "Plain > text")]
    public void MarkdownParser_Parse_HtmlBlockWithQuotedGreaterThan_KeepsOnlyVisibleText(string html, string expected)
    {
        // Act
        var result = Parse(html);

        // Assert
        Assert.Equal(expected, InlineText.ToPlainText(ParagraphContent(result)));
        Assert.Equal(DiagnosticCodes.UnsupportedHtmlBlock, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the parser surfaces front matter with the line offset and still skips it as content.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FrontMatter_SurfacedWithOffsetAndNotPrinted()
    {
        // Arrange: a source with front matter on lines 1-4 and a heading on line 5
        var source = new MarkdownSource("a.md", "---\ntitle: T\nsubtitle: S\n---\n# Head\n");

        // Act
        var result = MarkdownParser.Parse([source, new MarkdownSource("b.md", "No front matter.\n")], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one block, offset 1 (line 1 of the text is line 2 of the file), document has only the heading and text
        var front = Assert.Single(result.FrontMatter);
        Assert.Equal("a.md", front.Source);
        Assert.Equal(1, front.LineOffset);
        Assert.Contains("title: T", front.Text, StringComparison.Ordinal);
        Assert.Equal(2, result.Document.Blocks.Count);
    }

    /// <summary>
    ///     Proves that an HTML comment is dropped silently.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HtmlComment_IsDroppedWithoutWarning()
    {
        // Act: a comment between two paragraphs
        var result = Parse("one\n\n<!-- hidden note -->\n\ntwo\n");

        // Assert: two paragraphs and no diagnostics
        Assert.Equal(2, result.Document.Blocks.Count);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the tags of known HTML elements without a PrintMark style are dropped, the text between them is
    ///     kept, and each tag is reported (PM0004).
    /// </summary>
    [Theory]
    [InlineData("x <span>y</span> z", "x y z", 2)]
    [InlineData("a <u>b</u> <font>c</font> <SMALL>d</SMALL>", "a b c d", 6)]
    [InlineData("a <mark>b</mark> <a href=\"x\">c</a> <img src=\"p.png\">", "a b c ", 5)]
    public void MarkdownParser_Parse_InlineHtml_KnownElementsWithoutStyle_DropTagsKeepTextWithWarnings(string markdown, string expected, int tags)
    {
        // Act
        var result = Parse(markdown);

        // Assert: only the words remain as one run, and every tag is reported as a warning
        Assert.Equal(expected, InlineText.ToPlainText(ParagraphContent(result)));
        Assert.IsType<TextRun>(Assert.Single(ParagraphContent(result)));
        Assert.Equal(tags, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedInlineHtml));
        Assert.All(result.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
    }

    /// <summary>
    ///     Proves that the tag pairs of bold, italic, strikethrough, and code elements become the styles of PrintMark, also
    ///     nested, in any letter case, and that each tag is still reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtml_StyleElements_BecomeStyles()
    {
        // Act
        var result = Parse("<b>bold</b> <EM>it</EM> <del>gone</del> <code>a &lt; b</code> <strong>x <i>y</i></strong>");

        // Assert: the styles of the pairs, with their content
        var content = ParagraphContent(result);
        Assert.Equal("bold", InlineText.ToPlainText(Assert.IsType<Strong>(content[0]).Content));
        Assert.Equal("it", InlineText.ToPlainText(Assert.IsType<Emphasis>(content[2]).Content));
        Assert.Equal("gone", InlineText.ToPlainText(Assert.IsType<Strikethrough>(content[4]).Content));
        Assert.Equal("a < b", Assert.IsType<CodeSpan>(content[6]).Text);
        var nested = Assert.IsType<Strong>(content[8]);
        Assert.Equal("x y", InlineText.ToPlainText(nested.Content));
        Assert.IsType<Emphasis>(nested.Content[1]);

        // Every paired tag is reported as before, except the two of <del>, which is drawn as strikethrough (#67)
        Assert.Equal(10, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedInlineHtml));
    }

    /// <summary>
    ///     Proves the reproduction of #67: <c>&lt;sup&gt;</c> and <c>&lt;sub&gt;</c> in a paragraph and in table cells become
    ///     superscript and subscript inlines, the text keeps its characters, and nothing is reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtml_SupAndSub_AreDrawnLikeTheMarkdownForms()
    {
        // Act: the table of the issue, and the paragraph with both HTML and Pandoc forms
        var result = Parse("| Quantity | Value |\n|---|---|\n| Rate | 10<sup>7</sup> s<sup>-1</sup> |\n| Water | H<sub>2</sub>O |\n\nAcceleration in mm/s<sup>2</sup>, CO<sub>2</sub>; Pandoc forms: mm/s^2^, CO~2~.\n");

        // Assert: the cells hold the script inlines between the unchanged text, with no diagnostics
        var table = Assert.IsType<TableBlock>(result.Document.Blocks[0]);
        var rate = table.Body[0].Cells[1].Content;
        Assert.Equal("10", Assert.IsType<TextRun>(rate[0]).Text);
        Assert.Equal("7", InlineText.ToPlainText(Assert.IsType<Superscript>(rate[1]).Content));
        Assert.Equal(" s", Assert.IsType<TextRun>(rate[2]).Text);
        Assert.Equal("-1", InlineText.ToPlainText(Assert.IsType<Superscript>(rate[3]).Content));
        var water = table.Body[1].Cells[1].Content;
        Assert.Equal("H", Assert.IsType<TextRun>(water[0]).Text);
        Assert.Equal("2", InlineText.ToPlainText(Assert.IsType<Subscript>(water[1]).Content));
        Assert.Equal("O", Assert.IsType<TextRun>(water[2]).Text);

        // The paragraph draws the HTML and the Pandoc forms the same way
        var paragraph = Assert.IsType<Paragraph>(result.Document.Blocks[1]).Content;
        Assert.Equal(4, paragraph.Count(inline => inline is Superscript or Subscript));
        Assert.Equal("Acceleration in mm/s2, CO2; Pandoc forms: mm/s2, CO2.", InlineText.ToPlainText(paragraph));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that <c>&lt;sup&gt;</c> and <c>&lt;sub&gt;</c> hold nested inline content, which is kept, and that white
    ///     space inside them is not a reason to drop the tags (unlike the caret and tilde forms).
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtml_SupAndSub_KeepNestedContent()
    {
        // Act
        var result = Parse("a<sup>**x** y</sup> b<sub>c<sup>d</sup></sub> e<SUP>z</SUP>");

        // Assert
        var content = ParagraphContent(result);
        var first = Assert.IsType<Superscript>(content[1]);
        Assert.IsType<Strong>(first.Content[0]);
        Assert.Equal("x y", InlineText.ToPlainText(first.Content));
        var second = Assert.IsType<Subscript>(content[3]);
        Assert.Equal("c", Assert.IsType<TextRun>(second.Content[0]).Text);
        Assert.Equal("d", InlineText.ToPlainText(Assert.IsType<Superscript>(second.Content[1]).Content));
        Assert.Equal("z", InlineText.ToPlainText(Assert.IsType<Superscript>(content[5]).Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the HTML scripts work in a heading, in link text, in emphasis, and in a Pandoc pipe table cell.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtml_SupAndSub_WorkInHeadingLinkEmphasisAndCells()
    {
        // Act
        var result = Parse("# Area in m<sup>2</sup>\n\nSee [CO<sub>2</sub> data](https://example.org) and *x<sup>2</sup>* and **H<sub>2</sub>O**.\n\n| a<sup>1</sup> |\n|---|\n| b<sub>2</sub> |\n");

        // Assert
        var heading = Assert.IsType<Heading>(result.Document.Blocks[0]);
        Assert.IsType<Superscript>(heading.Content[1]);
        var paragraph = Assert.IsType<Paragraph>(result.Document.Blocks[1]).Content;
        var link = paragraph.OfType<Link>().Single();
        Assert.Contains(link.Content, inline => inline is Subscript);
        Assert.Contains(Assert.IsType<Emphasis>(paragraph[3]).Content, inline => inline is Superscript);
        Assert.Contains(Assert.IsType<Strong>(paragraph[5]).Content, inline => inline is Subscript);
        var table = Assert.IsType<TableBlock>(result.Document.Blocks[2]);
        Assert.IsType<Superscript>(table.Header[0].Cells[0].Content[1]);
        Assert.IsType<Subscript>(table.Body[0].Cells[0].Content[1]);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that <c>&lt;del&gt;</c>, <c>&lt;s&gt;</c>, and <c>&lt;strike&gt;</c> are drawn as strikethrough and not
    ///     reported, while a tag of the same elements that is really dropped (no partner) is reported once and keeps the text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtml_DrawnElements_AreSilentUnlessUnpaired()
    {
        // Act
        var drawn = Parse("<del>a</del> <s>b</s> <strike>c</strike>");
        var unpaired = Parse("x <sup>y and z</sub> w</s>");

        // Assert: three strikethrough runs and no diagnostics
        Assert.Equal(3, ParagraphContent(drawn).Count(inline => inline is Strikethrough));
        Assert.Empty(drawn.Diagnostics);

        // The tags that nothing pairs are dropped, the text is kept, and each is reported with its own tag in the message
        Assert.Equal("x y and z w", InlineText.ToPlainText(ParagraphContent(unpaired)));
        Assert.Equal(3, unpaired.Diagnostics.Count);
        Assert.All(unpaired.Diagnostics, d => Assert.Equal(DiagnosticCodes.UnsupportedInlineHtml, d.Code));
        Assert.Contains(unpaired.Diagnostics, d => d.Message.Contains("'<sup>'", StringComparison.Ordinal) && d.Message.Contains("closing", StringComparison.Ordinal));
        Assert.Contains(unpaired.Diagnostics, d => d.Message.Contains("'</sub>'", StringComparison.Ordinal) && d.Message.Contains("opening", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an opening tag without its closing tag, and a closing tag without its opening tag, only lose the
    ///     tag and keep the text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtml_UnpairedStyleTags_AreDropped()
    {
        // Act
        var result = Parse("one <b>two and </i>three");

        // Assert
        Assert.Equal("one two and three", InlineText.ToPlainText(ParagraphContent(result)));
        Assert.IsType<TextRun>(Assert.Single(ParagraphContent(result)));
        Assert.Equal(2, result.Diagnostics.Count);
    }

    /// <summary>
    ///     Proves that <c>&lt;br&gt;</c> in any spelling is a hard line break, in a paragraph and in a table cell, and that
    ///     it is reported but not written as text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtmlBreak_IsAHardBreakInParagraphAndTableCell()
    {
        // Act
        var result = Parse("A<br>B<BR/>C<br />D\n\n| Name | Value |\n| --- | --- |\n| a | first<br>second |\n");

        // Assert: three hard breaks in the paragraph and one in the cell, and one warning for each tag
        var paragraph = Assert.IsType<Paragraph>(result.Document.Blocks[0]);
        Assert.Equal(3, paragraph.Content.Count(inline => inline is HardBreak));
        Assert.DoesNotContain("<", InlineText.ToPlainText(paragraph.Content), StringComparison.Ordinal);
        var table = Assert.IsType<TableBlock>(result.Document.Blocks[1]);
        var cell = table.Body[0].Cells[1].Content;
        Assert.Equal(3, cell.Count);
        Assert.Equal("first", Assert.IsType<TextRun>(cell[0]).Text);
        Assert.IsType<HardBreak>(cell[1]);
        Assert.Equal("second", Assert.IsType<TextRun>(cell[2]).Text);
        Assert.Equal(4, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedInlineHtml));
    }

    /// <summary>
    ///     Proves that an unknown inline tag such as <c>&lt;file&gt;</c>, written as a placeholder in running text, is not
    ///     lost: it stays in the text as typed, with its attributes, and is reported once. The names include the elements of
    ///     HTML that are everyday placeholder words (<c>input</c>, <c>output</c>), which the list of known elements leaves out.
    /// </summary>
    [Theory]
    [InlineData("Save it to <file> and close.", "Save it to <file> and close.")]
    [InlineData("Run `a` then <file name=\"x\"> now.", "Run a then <file name=\"x\"> now.")]
    [InlineData("Use <name> or <path> here", "Use <name> or <path> here")]
    [InlineData("Copy <input> to </output>", "Copy <input> to </output>")]
    [InlineData("A <my-element/> B", "A <my-element/> B")]
    public void MarkdownParser_Parse_UnknownInlineTag_StaysVisibleAndIsReported(string markdown, string expected)
    {
        // Act
        var result = Parse(markdown);

        // Assert: the tag is part of the text, and each tag has one PM0004 warning at the line of the paragraph
        Assert.Equal(expected, InlineText.ToPlainText(ParagraphContent(result)));
        Assert.All(result.Diagnostics, d =>
        {
            Assert.Equal(DiagnosticCodes.UnsupportedInlineHtml, d.Code);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.Equal(1, d.Line);
        });
        Assert.Equal(expected.Count(c => c == '<'), result.Diagnostics.Count);
    }

    /// <summary>
    ///     Proves that a tag in a table cell and in a heading is kept as text too, so no place of the Markdown drops it.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnknownInlineTag_InHeadingAndTableCell_StaysVisible()
    {
        // Act
        var result = Parse("# Path <file>\n\n| Name | Value |\n| --- | --- |\n| a | <file> |\n");

        // Assert: the heading text and the cell text have the tag, and each is reported
        var heading = Assert.IsType<Heading>(result.Document.Blocks[0]);
        Assert.Equal("Path <file>", InlineText.ToPlainText(heading.Content));
        var table = Assert.IsType<TableBlock>(result.Document.Blocks[1]);
        Assert.Equal("<file>", InlineText.ToPlainText(table.Body[0].Cells[1].Content));
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedInlineHtml));
    }

    /// <summary>
    ///     Proves that an inline HTML comment is dropped silently, like a comment block, while other inline tags next to
    ///     it are still reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineHtmlComment_IsDroppedWithoutWarning()
    {
        // Act: a comment between words, and a comment next to a real tag
        var comment = Parse("before <!-- hidden --> after");
        var mixed = Parse("a <!-- note --> <b>b</b>");

        // Assert: the words remain and only the real tags are reported
        Assert.Empty(comment.Diagnostics);
        Assert.Equal("before  after", InlineText.ToPlainText(ParagraphContent(comment)));
        Assert.Equal(2, mixed.Diagnostics.Count);
        Assert.All(mixed.Diagnostics, d => Assert.Equal(DiagnosticCodes.UnsupportedInlineHtml, d.Code));
    }

    /// <summary>
    ///     Proves that diagnostics found inside inline content name the line of the construct, not the line where its
    ///     paragraph starts, also inside quotations and list items.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlineDiagnostics_NameTheLineOfTheConstruct()
    {
        // Arrange: constructs on the second and third lines of one paragraph, then in a quotation and in a list item (the
        // images are remote, which is reported; a local picture in a paragraph is drawn)
        const string text = "first line\nsecond ![alt](https://example.org/a.png)\nthird <b>x</b> and [rel](x.md)\n\n> quoted\n> more[^n]\n\n- item\n  continued ![b](https://example.org/b.png)\n\n[^n]: Note.\n";

        // Act
        var result = Parse(text);

        // Assert: each diagnostic points at its own line
        var found = result.Diagnostics.Select(d => (d.Code, d.Line)).ToList();
        Assert.Contains((DiagnosticCodes.UnsupportedImage, (int?)2), found);
        Assert.Contains((DiagnosticCodes.UnsupportedInlineHtml, (int?)3), found);
        Assert.Contains((DiagnosticCodes.UnsupportedLinkTarget, (int?)3), found);
        Assert.DoesNotContain(found, d => d.Code == DiagnosticCodes.UnsupportedFootnote);
        Assert.Contains((DiagnosticCodes.UnsupportedImage, (int?)9), found);
        Assert.DoesNotContain(found, d => d.Code == DiagnosticCodes.UnsupportedImage && d.Line == 1);
    }

    /// <summary>
    ///     Proves that a footnote reference becomes a reference inline that carries the note, and that the definition is
    ///     not written as a block of its own.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_Footnote_BecomesReferenceWithNote()
    {
        // Act: a paragraph with a footnote reference and the definition, which has two paragraphs
        var result = Parse("Claim[^1] stands.\n\n[^1]: The proof.\n\n    More proof.\n");

        // Assert: one paragraph whose reference holds the two paragraphs of the note, and nothing is reported
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Claim stands.", InlineText.ToPlainText(paragraph.Content));
        var note = Assert.Single(paragraph.Content.OfType<FootnoteRef>());
        Assert.Equal("1", note.Label);
        Assert.Equal(2, note.Blocks.Count);
        Assert.Equal("The proof.", InlineText.ToPlainText(Assert.IsType<Paragraph>(note.Blocks[0]).Content));
        Assert.Equal("More proof.", InlineText.ToPlainText(Assert.IsType<Paragraph>(note.Blocks[1]).Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a definition that two references use is a note for each of them.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FootnoteUsedTwice_GivesEachReferenceItsOwnNote()
    {
        // Act
        var result = Parse("One[^a] and two[^a].\n\n[^a]: Shared.\n");

        // Assert: two references with equal content, and no report
        var notes = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content.OfType<FootnoteRef>().ToList();
        Assert.Equal(2, notes.Count);
        Assert.All(notes, note => Assert.Equal("Shared.", InlineText.ToPlainText(Assert.IsType<Paragraph>(Assert.Single(note.Blocks)).Content)));
        Assert.NotSame(notes[0].Blocks, notes[1].Blocks);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a definition that no reference uses is left out and reported on its own line, and that a reference
    ///     inside a note is written as text and reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnsupportedFootnoteForms_AreReported()
    {
        // Act: an unused definition on line 3, and a note whose text refers to another note
        var unused = Parse("Text.\n\n[^x]: Nobody refers to me.\n");
        var nested = Parse("See[^a].\n\n[^a]: Outer[^b].\n\n[^b]: Inner.\n");

        // Assert
        var orphan = Assert.Single(unused.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedFootnote, orphan.Code);
        Assert.Equal(3, orphan.Line);
        Assert.Equal("Text.", InlineText.ToPlainText(Assert.IsType<Paragraph>(Assert.Single(unused.Document.Blocks)).Content));
        var note = Assert.Single(Assert.IsType<Paragraph>(Assert.Single(nested.Document.Blocks)).Content.OfType<FootnoteRef>());
        Assert.Equal("Outer[b].", InlineText.ToPlainText(Assert.IsType<Paragraph>(Assert.Single(note.Blocks)).Content));
        Assert.Contains(nested.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedFootnote);
    }

    /// <summary>
    ///     Proves that a block a note cannot hold (a table, a heading) is written as a paragraph of its text and reported,
    ///     while a list and code stay.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FootnoteWithUnsupportedBlock_KeepsTheTextAndReports()
    {
        // Act: a note with a list, a code block, and a heading
        var result = Parse("Text[^1].\n\n[^1]: Intro.\n\n    - item\n\n    ```\n    code\n    ```\n\n    # Head\n");

        // Assert
        var note = Assert.Single(Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content.OfType<FootnoteRef>());
        Assert.Collection(
            note.Blocks,
            block => Assert.IsType<Paragraph>(block),
            block => Assert.IsType<ListBlock>(block),
            block => Assert.IsType<CodeBlock>(block),
            block => Assert.Equal("Head", InlineText.ToPlainText(Assert.IsType<Paragraph>(block).Content)));
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedFootnote);
    }

    /// <summary>
    ///     Proves that YAML front matter is skipped but still counts for line numbers.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FrontMatter_IsSkippedAndLinesStayCorrect()
    {
        // Act: front matter followed by a heading on line 4
        var result = Parse("---\ntitle: Ignored\n---\n# Real\n");

        // Assert: only the heading remains, and it keeps its source line
        var heading = Assert.IsType<Heading>(Assert.Single(result.Document.Blocks));
        Assert.Equal("Real", InlineText.ToPlainText(heading.Content));
        Assert.Equal(4, heading.Line);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that heading identifiers are lower-case slugs and that repeated headings get numeric suffixes.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingIds_AreSlugsMadeUnique()
    {
        // Act: punctuation, repeats, a heading without letters or digits, and a run of spaces and hyphens
        var result = Parse("# Hello, World! 2\n\n# Intro\n\n# Intro\n\n# Intro\n\n# !!!\n\n# A  --  B\n");

        // Assert: slugs follow the GitHub rules of AnchorSlug (a hyphen run is kept, as in a link anchor), duplicates are
        // numbered, and the punctuation-only heading still has an identifier
        Assert.Equal(
            ["hello-world-2", "intro", "intro-1", "intro-2", "heading", "a------b"],
            result.Document.Blocks.Cast<Heading>().Select(h => h.Id));
    }

    /// <summary>
    ///     Proves that headings without letters or digits (and headings whose text is a real "Heading") all get
    ///     distinct, non-empty identifiers, across sources too.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingIds_PunctuationOnlyHeadingsAreUnique()
    {
        // Arrange: several headings made only of punctuation, one named Heading, and one empty heading in a second source
        MarkdownSource[] sources =
        [
            new("a.md", "# !!!\n\n# ???\n\n# Heading\n\n# ***\n"),
            new("b.md", "#\n\n# ...\n")
        ];

        // Act
        var result = MarkdownParser.Parse(sources, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: every identifier is non-empty and no two are equal
        var ids = result.Document.Blocks.Cast<Heading>().Select(h => h.Id).ToList();
        Assert.Equal(["heading", "heading-1", "heading-2", "heading-3", "heading-4", "heading-5"], ids);
    }

    /// <summary>
    ///     Proves that several sources are concatenated in order, each block keeps its own source and line, and heading
    ///     identifiers stay unique across sources.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MultipleSources_ConcatenatesInOrder()
    {
        // Arrange: two sources that both start with an "Intro" heading
        MarkdownSource[] sources =
        [
            new("a.md", "# Intro\n\nfrom a\n"),
            new("b.md", "\n# Intro\n\nfrom b\n")
        ];

        // Act
        var result = MarkdownParser.Parse(sources, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: blocks follow source order with their own names and lines, and the ids differ
        Assert.Equal(["a.md", "b.md"], result.Document.SourceNames);
        Assert.Equal(["a.md", "a.md", "b.md", "b.md"], result.Document.Blocks.Select(b => b.SourceName));
        Assert.Equal([1, 3, 2, 4], result.Document.Blocks.Select(b => b.Line));
        Assert.Equal(["intro", "intro-1"], result.Document.Blocks.OfType<Heading>().Select(h => h.Id));
    }

    /// <summary>
    ///     Proves that diagnostics name the source that caused them when several sources are parsed.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MultipleSources_DiagnosticsNameTheirSource()
    {
        // Arrange: only the second source has an HTML block
        MarkdownSource[] sources = [new("a.md", "plain\n"), new("b.md", "x\n\n<div>h</div>\n")];

        // Act
        var result = MarkdownParser.Parse(sources, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the warning names b.md and the line of the table
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("b.md", diagnostic.Source);
        Assert.Equal(3, diagnostic.Line);
    }

    /// <summary>
    ///     Proves that deep block nesting is cut off with a diagnostic instead of failing, both below and beyond the
    ///     depth that the Markdown library itself accepts.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ExcessiveNesting_IsCutOffWithWarning()
    {
        foreach (var levels in new[] { 100, 5000 })
        {
            // Arrange: nested quote levels
            var text = new string('>', levels) + " deep";

            // Act: parse must not throw
            var result = Parse(text);

            // Assert: the cut-off is reported and the document is still returned
            Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedConstruct);
            Assert.Equal(["test.md"], result.Document.SourceNames);
        }
    }

    /// <summary>
    ///     Proves that odd or malformed input never makes the parser throw.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_OddInput_NeverThrows()
    {
        // Arrange: control characters, unbalanced markup, unterminated fences, and invalid entities and surrogates
        string[] inputs =
        [
            "\0",
            "\r",
            "\u2028 text \u2029",
            "<<<<>>>>",
            "[[[[]]]]( ( ) )",
            "`",
            "``` unterminated\ncode",
            "*",
            "**",
            "\\",
            "&#xFFFFFFFF; &bogus;",
            "| a | b |\n| --- |\n",
            "[^missing] and ![](",
            "- \n-\n- ",
            "\uD800 lone surrogate"
        ];

        foreach (var text in inputs)
        {
            // Act: parse the odd text
            var exception = Record.Exception(() => Parse(text));

            // Assert: CommonMark has no syntax errors, so nothing is thrown
            Assert.Null(exception);
        }
    }
}
