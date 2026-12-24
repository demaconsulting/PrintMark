namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for TeX math in the <see cref="MarkdownParser"/>: the rules of the Pandoc extension <c>tex_math_dollars</c>
///     (what opens and closes math, so that currency stays text), display math and its label, the splitting of a paragraph
///     around a display equation, the places where a dollar sign is never math (code, an escape), and the switch that turns
///     math off.
/// </summary>
public class MarkdownParserMathTests
{
    private static ParseResult Parse(string markdown, bool math = true) => MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], null, math);

    private static IReadOnlyList<IInline> Inlines(string markdown) => Parse(markdown).Document.Blocks.OfType<Paragraph>().First().Content;

    /// <summary>
    ///     Proves that inline and display math that follows the rules is read, with its TeX text trimmed, and that the
    ///     underscores and stars of an equation are not emphasis.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <param name="tex">The TeX text that is read.</param>
    /// <param name="display">Whether it is display math.</param>
    [Theory]
    [InlineData("$x$", "x", false)]
    [InlineData("$a_b*c$", "a_b*c", false)]
    [InlineData("$x^2+y_1$", "x^2+y_1", false)]
    [InlineData("$\\frac{a}{b}$", "\\frac{a}{b}", false)]
    [InlineData("$a\\$b$", "a\\$b", false)]
    [InlineData("$a\nb$", "a\nb", false)]
    [InlineData("$$x$$", "x", true)]
    [InlineData("$$ x + 1 $$", "x + 1", true)]
    [InlineData("$$\na = b\n$$", "a = b", true)]
    [InlineData("$$a$b$$", "a$b", true)]
    public void MarkdownParser_Math_AcceptedForms_AreReadWithTheirTex(string markdown, string tex, bool display)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        Assert.True(result.HasMath);
        if (display)
        {
            var block = Assert.IsType<MathBlock>(Assert.Single(result.Document.Blocks));
            Assert.Equal(tex, block.Tex);
            Assert.Null(block.Label);
        }
        else
        {
            var math = Assert.IsType<InlineMath>(Assert.Single(Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks)).Content));
            Assert.Equal(tex, math.Tex);
            Assert.False(math.Display);
            Assert.Equal(markdown, math.Source);
        }
    }

    /// <summary>
    ///     Proves that a dollar sign that does not follow the rules is text, so that currency is never read as math: a space
    ///     inside either sign, a digit after the closing sign, a missing partner, a code span, and an escape.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <param name="text">The text that is shown.</param>
    [Theory]
    [InlineData("$ x$", "$ x$")]
    [InlineData("$x $", "$x $")]
    [InlineData("costs $5 and $6", "costs $5 and $6")]
    [InlineData("$20,000 and $30,000", "$20,000 and $30,000")]
    [InlineData("costs $5", "costs $5")]
    [InlineData("a$b", "a$b")]
    [InlineData("$x$5", "$x$5")]
    [InlineData("$$x", "$$x")]
    [InlineData("$$$$", "$$$$")]
    [InlineData("a $ b $ c", "a $ b $ c")]
    [InlineData("\\$x$", "$x$")]
    [InlineData("\\$5 and \\$6", "$5 and $6")]
    [InlineData("`$x$`", "$x$")]
    [InlineData("$", "$")]
    public void MarkdownParser_Math_RejectedForms_AreText(string markdown, string text)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        Assert.False(result.HasMath);
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal(text, InlineText.ToPlainText(paragraph.Content));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a dollar sign inside a fenced or indented code block is never math, and that math inside a code span
    ///     stays code.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_InCode_IsNeverMath()
    {
        // Act
        var result = Parse("```text\n$x$ and $$y$$\n```\n\n    $z$\n\nUse `$a$` here.\n");

        // Assert
        Assert.False(result.HasMath);
        Assert.Equal(["$x$ and $$y$$", "$z$"], result.Document.Blocks.OfType<CodeBlock>().Select(code => code.Text.TrimEnd()));
        Assert.Contains(Assert.IsType<Paragraph>(result.Document.Blocks[^1]).Content, inline => inline is CodeSpan { Text: "$a$" });
    }

    /// <summary>
    ///     Proves that math is read among text, emphasis, and links, with the text around it kept, and that a sentence may end
    ///     with it.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_AmongText_KeepsTheTextAroundIt()
    {
        // Act
        var inlines = Inlines("Let $x$ be *any $y$* value, and **$z$**.");

        // Assert
        Assert.Equal("Let ", Assert.IsType<TextRun>(inlines[0]).Text);
        Assert.Equal("x", Assert.IsType<InlineMath>(inlines[1]).Tex);
        Assert.Equal(" be ", Assert.IsType<TextRun>(inlines[2]).Text);
        Assert.Equal("y", Assert.IsType<InlineMath>(Assert.Single(Assert.IsType<Emphasis>(inlines[3]).Content.OfType<InlineMath>())).Tex);
        Assert.Equal("z", Assert.IsType<InlineMath>(Assert.Single(Assert.IsType<Strong>(inlines[5]).Content)).Tex);
        Assert.Equal(".", Assert.IsType<TextRun>(inlines[^1]).Text);
    }

    /// <summary>
    ///     Proves that a labeled display equation carries its label (<c>{#eq:energy}</c> after blanks), that the block is not
    ///     numbered without one, and that a block with another or malformed attribute is not a label.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <param name="label">The label that is read, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("$$E=mc^2$$ {#eq:energy}", "eq:energy")]
    [InlineData("$$E=mc^2$$   {#eq:a-b.c_1}", "eq:a-b.c_1")]
    [InlineData("$$E=mc^2$${#eq:tight}", "eq:tight")]
    [InlineData("$$E=mc^2$$", null)]
    public void MarkdownParser_Math_DisplayLabel_IsReadFromTheAttributeBlock(string markdown, string? label)
    {
        // Act
        var block = Assert.IsType<MathBlock>(Assert.Single(Parse(markdown).Document.Blocks));

        // Assert
        Assert.Equal("E=mc^2", block.Tex);
        Assert.Equal(label, block.Label);
    }

    /// <summary>
    ///     Proves that an attribute block that is not exactly an equation label is text after the equation, not a label.
    /// </summary>
    /// <param name="attribute">The attribute block.</param>
    [Theory]
    [InlineData("{#fig:a}")]
    [InlineData("{#eq:}")]
    [InlineData("{#eq:a .big}")]
    [InlineData("{.big}")]
    [InlineData("{#eq:a")]
    public void MarkdownParser_Math_DisplayWithOtherAttributes_HasNoLabel(string attribute)
    {
        // Act
        var blocks = Parse("$$x$$ " + attribute).Document.Blocks;

        // Assert
        var math = Assert.IsType<MathBlock>(blocks[0]);
        Assert.Null(math.Label);
        Assert.Equal(attribute, InlineText.ToPlainText(Assert.IsType<Paragraph>(blocks[1]).Content).Trim());
    }

    /// <summary>
    ///     Proves that a paragraph that holds a display equation is split into the text before it, the equation, and the text
    ///     after it, and that blanks and breaks around the equation are not left as paragraphs.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_DisplayInParagraph_SplitsTheParagraph()
    {
        // Act
        var blocks = Parse("Before the sum\n$$a+b$$\nafter it, and $c$ too.\n").Document.Blocks;

        // Assert
        Assert.Equal(3, blocks.Count);
        Assert.Equal("Before the sum", InlineText.ToPlainText(Assert.IsType<Paragraph>(blocks[0]).Content).Trim());
        Assert.Equal("a+b", Assert.IsType<MathBlock>(blocks[1]).Tex);
        var after = Assert.IsType<Paragraph>(blocks[2]);
        Assert.Equal("after it, and $c$ too.", InlineText.ToPlainText(after.Content).Trim());
        Assert.Contains(after.Content, inline => inline is InlineMath { Tex: "c" });
    }

    /// <summary>
    ///     Proves that two display equations in one paragraph are two blocks, and that the blocks know their line.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_TwoDisplays_AreTwoBlocksWithTheirLines()
    {
        // Act
        var blocks = Parse("intro\n\n$$a$$ {#eq:one}\n$$b$$ {#eq:two}\n").Document.Blocks;

        // Assert
        var math = blocks.OfType<MathBlock>().ToList();
        Assert.Equal(["eq:one", "eq:two"], math.Select(block => block.Label));
        Assert.Equal(3, math[0].Line);
        Assert.Equal(4, math[1].Line);
    }

    /// <summary>
    ///     Proves that math is read in list items, block quotes, headings, table cells, footnotes, and link text, so that the
    ///     layout can draw it wherever it lays text out.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_InContainers_IsReadWhereverTextIs()
    {
        // Act
        var result = Parse("- item $a$\n\n> quote $b$\n\n# Head $c$\n\n| h |\n|---|\n| $d$ |\n\nNote[^1] and [link $e$](https://example.com)\n\n[^1]: footnote $f$\n");

        // Assert
        var all = new List<string>();
        void Collect(IEnumerable<IInline> inlines)
        {
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case InlineMath math:
                        all.Add(math.Tex);
                        break;
                    case Link link:
                        Collect(link.Content);
                        break;
                    case FootnoteRef note:
                        foreach (var paragraph in note.Blocks.OfType<Paragraph>())
                        {
                            Collect(paragraph.Content);
                        }

                        break;
                }
            }
        }

        void CollectBlocks(IEnumerable<Block> blocks)
        {
            foreach (var block in blocks)
            {
                switch (block)
                {
                    case Paragraph paragraph:
                        Collect(paragraph.Content);
                        break;
                    case Heading heading:
                        Collect(heading.Content);
                        break;
                    case ListBlock list:
                        foreach (var item in list.Items)
                        {
                            CollectBlocks(item.Blocks);
                        }

                        break;
                    case BlockQuote quote:
                        CollectBlocks(quote.Blocks);
                        break;
                    case TableBlock table:
                        foreach (var cell in table.Header.Concat(table.Body).SelectMany(row => row.Cells))
                        {
                            Collect(cell.Content);
                        }

                        break;
                }
            }
        }

        CollectBlocks(result.Document.Blocks);
        Assert.Equal(["a", "b", "c", "d", "e", "f"], all.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that math is read in the caption of a table and of a figure, in a definition term and in a definition, and
    ///     that a display equation written in a table cell or a heading stays an inline equation (it has no block to be in).
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_InCaptionsTermsAndDefinitions_IsRead()
    {
        // Act
        var result = Parse("| h |\n|---|\n| $$d$$ |\n\nTable: Caption $t$\n\n![Figure $f$](fig.svg)\n\nTerm $e$\n:   Definition $g$\n\n# Head $$h$$ tail\n");

        // Assert
        var table = Assert.IsType<TableBlock>(result.Document.Blocks[0]);
        var cell = Assert.IsType<InlineMath>(Assert.Single(table.Body[0].Cells[0].Content));
        Assert.True(cell.Display);
        Assert.Equal("d", cell.Tex);
        Assert.Equal(["t"], table.Caption!.OfType<InlineMath>().Select(math => math.Tex));
        var figure = result.Document.Blocks.OfType<FigureBlock>().Single();
        Assert.Equal(["f"], figure.Caption.OfType<InlineMath>().Select(math => math.Tex));
        var definitions = result.Document.Blocks.OfType<DefinitionList>().Single().Items[0];
        Assert.Equal(["e"], definitions.Terms[0].Content.OfType<InlineMath>().Select(math => math.Tex));
        Assert.Equal(["g"], Assert.IsType<Paragraph>(definitions.Definitions[0].Blocks[0]).Content.OfType<InlineMath>().Select(math => math.Tex));
        var heading = result.Document.Blocks.OfType<Heading>().Single();
        Assert.True(Assert.Single(heading.Content.OfType<InlineMath>()).Display);
    }

    /// <summary>
    ///     Proves that the heading anchor is made of the source of the math as typed, so that an anchor and the text agree.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_InHeading_AnchorFollowsTheTypedText()
    {
        // Act
        var heading = Assert.IsType<Heading>(Assert.Single(Parse("# The $O(n)$ bound\n").Document.Blocks));

        // Assert
        Assert.Equal("The $O(n)$ bound", InlineText.ToPlainText(heading.Content));
        Assert.Equal("the-on-bound", heading.Id);
    }

    /// <summary>
    ///     Proves that with math switched off the dollar signs are plain text, also inside a footnote, that the emphasis
    ///     inside them is read as emphasis again, and that nothing is reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_Off_LeavesDollarSignsAsText()
    {
        // Act
        var result = Parse("Plain $x$ and $$y$$ and $a_b*c$ here^[note $z$]\n", math: false);

        // Assert
        Assert.False(result.HasMath);
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.DoesNotContain(paragraph.Content, inline => inline is InlineMath);
        Assert.Contains("Plain $x$ and $$y$$ and $a_b", InlineText.ToPlainText(paragraph.Content), StringComparison.Ordinal);
        Assert.Empty(result.Diagnostics);
        var note = Assert.Single(paragraph.Content.OfType<FootnoteRef>());
        Assert.Equal("note $z$", InlineText.ToPlainText(Assert.IsType<Paragraph>(Assert.Single(note.Blocks)).Content));
    }

    /// <summary>
    ///     Proves that a hostile text of many dollar signs, escapes, and nested braces is read in a time that does not grow
    ///     with the square of its length, and never throws.
    /// </summary>
    [Fact]
    public void MarkdownParser_Math_HostileText_IsLinear()
    {
        // Arrange
        var many = string.Concat(Enumerable.Repeat("$a ", 20_000));
        var escapes = "$" + string.Concat(Enumerable.Repeat("\\$a", 20_000));
        var braces = "$" + new string('{', 20_000) + "$";

        // Act
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var first = Parse(many);
        var second = Parse(escapes);
        var third = Parse(braces);
        watch.Stop();

        // Assert
        Assert.False(first.HasMath);
        Assert.False(second.HasMath);
        Assert.True(third.HasMath);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"Took {watch.Elapsed}.");
    }

    /// <summary>
    ///     Proves the syntax function directly for the edge cases of the rules: the closing sign decides, an escape skips the
    ///     next character, and the end of the text ends the search.
    /// </summary>
    [Fact]
    public void TexMathSyntax_TryRead_EdgeCases_FollowTheRules()
    {
        // Act and assert
        Assert.True(TexMathSyntax.TryRead("a $x$ b", 2, 6, out var tex, out var display, out _, out var end));
        Assert.Equal(("x", false, 5), (tex, display, end));
        Assert.False(TexMathSyntax.TryRead("a $x$ b", 0, 6, out _, out _, out _, out _));
        Assert.False(TexMathSyntax.TryRead("$x$", 0, -1, out _, out _, out _, out _));
        Assert.False(TexMathSyntax.TryRead("$x\\", 0, 2, out _, out _, out _, out _));
        Assert.True(TexMathSyntax.TryRead("$$x$$ {#eq:a} more", 0, 17, out tex, out display, out var label, out end));
        Assert.Equal(("x", true, "eq:a", 13), (tex, display, label, end));
    }
}
