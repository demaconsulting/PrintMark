using Markdig;
using Markdig.Extensions.CustomContainers;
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
    ///     The Markdig configuration PrintMark uses: CommonMark plus strikethrough, bare-URL links, pipe tables (with the
    ///     column widths inferred from the separator), grid tables, footnotes, custom containers, and YAML front matter.
    /// </summary>
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseAutoLinks()
        .UsePipeTables(new PipeTableOptions { InferColumnWidthsFromSeparator = true })
        .UseGridTables()
        .UseFootnotes()
        .UseCustomContainers()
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
    ///     Proves that Markdig parses emphasis, strong emphasis, code spans, links with their address, and images into
    ///     typed inlines.
    /// </summary>
    [Fact]
    public void Markdig_Parse_CommonMarkInlines_ProducesTypedInlines()
    {
        // Arrange: emphasis, strong, code, a link, and an image
        const string text = "*em* **strong** `code` [t](https://example.com \"title\") ![alt](pic.png)";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

        // Assert
        Assert.Contains(inlines, i => i is EmphasisInline { DelimiterChar: '*', DelimiterCount: 1 });
        Assert.Contains(inlines, i => i is EmphasisInline { DelimiterChar: '*', DelimiterCount: 2 });
        Assert.Contains(inlines, i => i is CodeInline { Content: "code" });
        Assert.Contains(inlines, i => i is LinkInline { IsImage: false, Url: "https://example.com" });
        Assert.Contains(inlines, i => i is LinkInline { IsImage: true, Url: "pic.png" });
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
        Assert.DoesNotContain(inlines, i => i is LineBreakInline { IsHard: true });
    }

    /// <summary>
    ///     Proves that two trailing spaces and a backslash at the end of a line are reported as hard breaks.
    /// </summary>
    [Fact]
    public void Markdig_Parse_TrailingSpacesAndBackslash_ProduceHardBreaks()
    {
        // Act: a hard break written with two spaces and one written with a backslash
        var inlines = AllInlines(Markdown.Parse("a  \nb\\\nc", Pipeline));

        // Assert: two hard breaks and no soft break
        Assert.Equal(2, inlines.OfType<LineBreakInline>().Count(b => b.IsHard));
        Assert.DoesNotContain(inlines, i => i is LineBreakInline { IsHard: false });
    }

    /// <summary>
    ///     Proves that a character entity is reported with the character it stands for.
    /// </summary>
    [Fact]
    public void Markdig_Parse_CharacterEntities_ProduceEntityInlineWithCharacter()
    {
        // Act: a named and a numeric entity
        var inlines = AllInlines(Markdown.Parse("a &amp; b &#169;", Pipeline));

        // Assert: both are entities that carry the text they stand for
        Assert.Contains(inlines, i => i is HtmlEntityInline e && e.Original.ToString() == "&amp;" && e.Transcoded.ToString() == "&");
        Assert.Contains(inlines, i => i is HtmlEntityInline e && e.Original.ToString() == "&#169;" && e.Transcoded.ToString() == "\u00A9");
    }

    /// <summary>
    ///     Proves that inline HTML tags are reported as HTML inlines that name the tag.
    /// </summary>
    [Fact]
    public void Markdig_Parse_InlineHtml_ProducesHtmlInlinesWithTag()
    {
        // Act
        var inlines = AllInlines(Markdown.Parse("a <b>x</b> c", Pipeline));

        // Assert: the opening and the closing tag
        Assert.Contains(inlines, i => i is HtmlInline { Tag: "<b>" });
        Assert.Contains(inlines, i => i is HtmlInline { Tag: "</b>" });
    }

    /// <summary>
    ///     Proves that the emphasis extras option turns double tildes into a strikethrough run, and that a single
    ///     tilde is not one.
    /// </summary>
    [Fact]
    public void Markdig_Parse_Strikethrough_ProducesTildeEmphasis()
    {
        // Act
        var doubleTilde = AllInlines(Markdown.Parse("~~gone~~", Pipeline));
        var singleTilde = AllInlines(Markdown.Parse("~kept~", Pipeline));

        // Assert: an emphasis run delimited by two tildes; one tilde is plain text
        Assert.Contains(doubleTilde, i => i is EmphasisInline { DelimiterChar: '~', DelimiterCount: 2 });
        Assert.DoesNotContain(singleTilde, i => i is EmphasisInline { DelimiterCount: 2 });
        Assert.Contains(singleTilde, i => i is LiteralInline);
    }

    /// <summary>
    ///     Proves that the auto-link extension recognizes bare web addresses.
    /// </summary>
    [Fact]
    public void Markdig_Parse_AutoLinks_RecognizesBareWebAddresses()
    {
        // Act
        var inlines = AllInlines(Markdown.Parse("https://example.com/a www.example.org", Pipeline));

        // Assert: both addresses are links
        var links = inlines.OfType<LinkInline>().Select(l => l.Url).ToList();
        Assert.Contains("https://example.com/a", links);
        Assert.Contains(links, url => url!.Contains("www.example.org", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that angle-bracket autolinks and mail addresses are recognized by the core parser, with the mail
    ///     address flagged as such.
    /// </summary>
    [Fact]
    public void Markdig_Parse_AngleAutolinks_RecognizesWebAndMailAddresses()
    {
        // Act
        var inlines = AllInlines(Markdown.Parse("<https://angle.example> <me@example.com>", Pipeline));

        // Assert: a web autolink and an e-mail autolink
        Assert.Contains(inlines, i => i is AutolinkInline { IsEmail: false, Url: "https://angle.example" });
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
    ///     Proves that the pipe-table extension reports the alignment that the separator row gives each column and a
    ///     relative width for each column that follows from the length of its separator.
    /// </summary>
    [Fact]
    public void Markdig_Parse_PipeTableSeparator_GivesAlignmentAndRelativeWidths()
    {
        // Act: a left, a centered, and a right aligned column, the last with a much longer separator
        var document = Markdown.Parse("| a | b | c |\n|:--|:-:|-------------:|\n| 1 | 2 | 3 |\n", Pipeline);

        // Assert
        var table = Assert.IsType<Table>(Assert.Single(document));
        Assert.Equal(
            [TableColumnAlign.Left, TableColumnAlign.Center, TableColumnAlign.Right],
            table.ColumnDefinitions.Select(column => column.Alignment));
        Assert.True(table.ColumnDefinitions[2].Width > table.ColumnDefinitions[0].Width);
        Assert.True(table.ColumnDefinitions[0].Width > 0);
    }

    /// <summary>
    ///     Proves that the grid-table extension produces a table of rows and cells with a header row that the double line
    ///     marks.
    /// </summary>
    [Fact]
    public void Markdig_Parse_GridTables_ProducesRowsAndCells()
    {
        // Act: a grid table with a header row and one body row
        var document = Markdown.Parse("+---+---+\n| a | b |\n+===+===+\n| 1 | 2 |\n+---+---+\n", Pipeline);

        // Assert: one table, the row above the double line is the header, and every row has two cells
        var table = Assert.IsType<Table>(Assert.Single(document));
        var rows = table.OfType<TableRow>().ToList();
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].IsHeader);
        Assert.False(rows[1].IsHeader);
        Assert.All(rows, row => Assert.Equal(2, row.OfType<TableCell>().Count()));
    }

    /// <summary>
    ///     Proves that the custom-container extension produces a container block with the text after the opening fence as
    ///     its info and the blocks between the fences as its children.
    /// </summary>
    [Fact]
    public void Markdig_Parse_CustomContainers_ProducesContainerWithInfoAndChildren()
    {
        // Act
        var document = Markdown.Parse("::: warning\nTake care.\n:::\n", Pipeline);

        // Assert
        var container = Assert.IsType<CustomContainer>(Assert.Single(document));
        Assert.Equal("warning", container.Info);
        var paragraph = Assert.IsType<ParagraphBlock>(Assert.Single(container));
        Assert.Contains("Take care.", paragraph.Inline?.FirstChild?.ToString() ?? string.Empty, StringComparison.Ordinal);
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

        // Assert: one reference in the text and one definition in the group, both carrying the label
        var link = Assert.Single(AllInlines(document).OfType<FootnoteLink>(), l => !l.IsBackLink);
        var group = Assert.Single(document.OfType<FootnoteGroup>());
        var definition = Assert.Single(group.OfType<Footnote>());
        Assert.Equal("^note", definition.Label); // Markdig keeps the caret that opens the label
        Assert.Same(definition, link.Footnote);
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
