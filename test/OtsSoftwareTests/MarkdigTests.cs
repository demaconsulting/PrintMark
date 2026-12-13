using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of Markdig that PrintMark relies on, using Markdig directly (not
///     through the PrintMark library) with the same pipeline configuration the library uses.
/// </summary>
public class MarkdigTests
{
    /// <summary>
    ///     The Markdig configuration PrintMark uses: CommonMark plus strikethrough, bare-URL links, pipe tables,
    ///     footnotes, and YAML front matter.
    /// </summary>
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseAutoLinks()
        .UsePipeTables()
        .UseFootnotes()
        .UseYamlFrontMatter()
        .Build();

    /// <summary>
    ///     Collects every inline of a syntax tree in document order.
    /// </summary>
    /// <param name="document">The parsed document.</param>
    /// <returns>All inlines, including nested ones.</returns>
    private static List<Inline> AllInlines(MarkdownDocument document) =>
        document.Descendants<Inline>().ToList();

    /// <summary>
    ///     Proves that Markdig parses the CommonMark block structure PrintMark needs into typed blocks.
    /// </summary>
    [Fact]
    public void Markdig_Parse_CommonMarkBlocks_ProducesTypedSyntaxTree()
    {
        // Arrange: one of each block kind, written in the main CommonMark syntaxes
        const string text = "# ATX\n\nSetext\n======\n\nparagraph\n\n- bullet\n  1. nested\n\n> quote\n\n```cs\ncode\n```\n\n    indented\n\n***\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: headings with levels, a paragraph, a bullet list holding an ordered list, a quote, both code kinds, a break
        var headings = document.Descendants<HeadingBlock>().ToList();
        Assert.Equal([1, 1], headings.Select(h => h.Level));
        Assert.Single(document.Descendants<ParagraphBlock>(), p => p.Inline?.FirstChild is LiteralInline { Content: var c } && c.ToString() == "paragraph");
        var bullets = Assert.Single(document.OfType<ListBlock>(), l => !l.IsOrdered);
        Assert.Single(bullets.Descendants<ListBlock>(), l => l.IsOrdered);
        Assert.Single(document.Descendants<QuoteBlock>());
        Assert.Single(document.Descendants<FencedCodeBlock>(), f => f.Info == "cs");
        Assert.Single(document.Descendants<CodeBlock>(), c => c is not FencedCodeBlock);
        Assert.Single(document.Descendants<ThematicBreakBlock>());
    }

    /// <summary>
    ///     Proves that Markdig distinguishes loose from tight lists and reports the start number of ordered lists.
    /// </summary>
    [Fact]
    public void Markdig_Parse_Lists_ReportLooseAndStartNumber()
    {
        // Act: a tight bullet list and a loose ordered list starting at 7
        var tight = Assert.IsType<ListBlock>(Markdown.Parse("- a\n- b\n", Pipeline)[0]);
        var loose = Assert.IsType<ListBlock>(Markdown.Parse("7. a\n\n8. b\n", Pipeline)[0]);

        // Assert
        Assert.False(tight.IsLoose);
        Assert.True(loose.IsLoose);
        Assert.True(loose.IsOrdered);
        Assert.Equal("7", loose.OrderedStart);
    }

    /// <summary>
    ///     Proves that Markdig parses the inline constructs PrintMark needs into typed inlines.
    /// </summary>
    [Fact]
    public void Markdig_Parse_CommonMarkInlines_ProducesTypedInlines()
    {
        // Arrange: emphasis, strong, code, a link, an image, a hard break, an entity, and inline HTML
        const string text = "*em* **strong** `code` [t](https://example.com \"title\") ![alt](pic.png) a  \nb &amp; <b>x</b>";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

        // Assert
        Assert.Contains(inlines, i => i is EmphasisInline { DelimiterCount: 1 });
        Assert.Contains(inlines, i => i is EmphasisInline { DelimiterCount: 2 });
        Assert.Contains(inlines, i => i is CodeInline { Content: "code" });
        Assert.Contains(inlines, i => i is LinkInline { IsImage: false, Url: "https://example.com" });
        Assert.Contains(inlines, i => i is LinkInline { IsImage: true, Url: "pic.png" });
        Assert.Contains(inlines, i => i is LineBreakInline { IsHard: true });
        Assert.Contains(inlines, i => i is HtmlEntityInline);
        Assert.Contains(inlines, i => i is HtmlInline);
    }

    /// <summary>
    ///     Proves that a line wrapped inside a paragraph is reported as a soft break.
    /// </summary>
    [Fact]
    public void Markdig_Parse_WrappedLine_ProducesSoftBreak()
    {
        // Act: two lines of one paragraph
        var inlines = AllInlines(Markdown.Parse("one\ntwo\n", Pipeline));

        // Assert: a soft line break separates them
        Assert.Contains(inlines, i => i is LineBreakInline { IsHard: false });
    }

    /// <summary>
    ///     Proves that the emphasis extras option turns double tildes into a strikethrough run.
    /// </summary>
    [Fact]
    public void Markdig_Parse_Strikethrough_ProducesTildeEmphasis()
    {
        // Act
        var inlines = AllInlines(Markdown.Parse("~~gone~~", Pipeline));

        // Assert: an emphasis run delimited by tildes
        Assert.Contains(inlines, i => i is EmphasisInline { DelimiterChar: '~' });
    }

    /// <summary>
    ///     Proves that the auto-link extension recognizes bare web addresses, and that angle-bracket autolinks and mail
    ///     addresses are recognized by the core parser.
    /// </summary>
    [Fact]
    public void Markdig_Parse_AutoLinks_RecognizesBareAngleAndMailAddresses()
    {
        // Act
        var inlines = AllInlines(Markdown.Parse("https://example.com/a www.example.org <https://angle.example> <me@example.com>", Pipeline));

        // Assert: four links; the mail address is flagged as e-mail
        var links = inlines.OfType<LinkInline>().Select(l => l.Url).Concat(inlines.OfType<AutolinkInline>().Select(a => a.Url)).ToList();
        Assert.Contains("https://example.com/a", links);
        Assert.Contains(links, url => url!.Contains("www.example.org", StringComparison.Ordinal));
        Assert.Contains("https://angle.example", links);
        Assert.Contains(inlines, i => i is AutolinkInline { IsEmail: true, Url: "me@example.com" });
    }

    /// <summary>
    ///     Proves that the pipe-table extension produces a table of rows and cells with a header row.
    /// </summary>
    [Fact]
    public void Markdig_Parse_PipeTables_ProducesRowsAndCells()
    {
        // Act: a table with a header and one body row
        var document = Markdown.Parse("| a | b |\n|---|---|\n| 1 | 2 |\n", Pipeline);

        // Assert: one table with a header row and a body row of two cells each
        var table = Assert.IsType<Table>(Assert.Single(document));
        var rows = table.OfType<TableRow>().ToList();
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].IsHeader);
        Assert.False(rows[1].IsHeader);
        Assert.All(rows, row => Assert.Equal(2, row.OfType<TableCell>().Count()));
    }

    /// <summary>
    ///     Proves that the footnote extension produces footnote references and a footnote group with labeled
    ///     definitions.
    /// </summary>
    [Fact]
    public void Markdig_Parse_Footnotes_ProducesReferenceAndDefinition()
    {
        // Act
        var document = Markdown.Parse("Text[^note].\n\n[^note]: Definition.\n", Pipeline);

        // Assert: one reference in the text and one definition in the group
        Assert.Contains(AllInlines(document), i => i is FootnoteLink { IsBackLink: false });
        var group = Assert.Single(document.OfType<FootnoteGroup>());
        Assert.Single(group.OfType<Footnote>());
    }

    /// <summary>
    ///     Proves that YAML front matter at the start of the text is recognized as its own block, so it can be skipped.
    /// </summary>
    [Fact]
    public void Markdig_Parse_YamlFrontMatter_ProducesFrontMatterBlock()
    {
        // Act
        var document = Markdown.Parse("---\ntitle: T\n---\n# Heading\n", Pipeline);

        // Assert: the front matter is the first block and the heading follows it
        Assert.IsType<YamlFrontMatterBlock>(document[0]);
        Assert.IsType<HeadingBlock>(document[1]);
    }

    /// <summary>
    ///     Proves that blocks report their zero-based source line, which PrintMark turns into one-based diagnostics.
    /// </summary>
    [Fact]
    public void Markdig_Parse_SourcePositions_ReportZeroBasedLines()
    {
        // Act: a paragraph on line 1 and a heading on line 3 (one-based)
        var document = Markdown.Parse("para\n\n# Heading\n", Pipeline);

        // Assert
        Assert.Equal(0, document[0].Line);
        Assert.Equal(2, document[1].Line);
    }

    /// <summary>
    ///     Proves that raw HTML is reported as HTML blocks and comments are distinguishable from other HTML.
    /// </summary>
    [Fact]
    public void Markdig_Parse_HtmlBlocks_ReportKindIncludingComments()
    {
        // Act
        var document = Markdown.Parse("<!-- note -->\n\n<div>x</div>\n", Pipeline);

        // Assert: a comment block and a non-comment block
        var blocks = document.OfType<HtmlBlock>().ToList();
        Assert.Equal(2, blocks.Count);
        Assert.Equal(HtmlBlockType.Comment, blocks[0].Type);
        Assert.NotEqual(HtmlBlockType.Comment, blocks[1].Type);
    }

    /// <summary>
    ///     Proves that Markdig refuses input nested beyond its limit with a catchable argument exception rather than
    ///     exhausting the stack, which is the failure mode PrintMark guards against.
    /// </summary>
    [Fact]
    public void Markdig_Parse_ExcessiveNesting_ThrowsArgumentException()
    {
        // Arrange: thousands of nested quote levels
        var text = new string('>', 5000) + " deep";

        // Act / Assert: the limit is reported as an exception that can be caught
        Assert.Throws<ArgumentException>(() => Markdown.Parse(text, Pipeline));
    }
}
