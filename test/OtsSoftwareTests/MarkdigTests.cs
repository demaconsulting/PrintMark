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
    ///     The Markdig configuration PrintMark uses: CommonMark plus strikethrough, superscript and subscript, bare-URL
    ///     links, pipe tables (with the column widths inferred from the separator), grid tables, footnotes, definition
    ///     lists, task lists, custom containers, and YAML front matter. (PrintMark adds a parser of its own that keeps the
    ///     colon caption of a table from becoming a definition; it is PrintMark code and is tested with the library.)
    /// </summary>
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough | EmphasisExtraOptions.Superscript | EmphasisExtraOptions.Subscript)
        .UseAutoLinks()
        .UsePipeTables(new PipeTableOptions { InferColumnWidthsFromSeparator = true })
        .UseGridTables()
        .UseFootnotes()
        .UseDefinitionLists()
        .UseTaskLists()
        .UseCustomContainers()
        .UseYamlFrontMatter()
        .Build();

    /// <summary>
    ///     The deepest nesting of block quotes that Markdig 1.8.0 accepts; one level more is refused. The boundary is
    ///     version-specific vendor behavior, so a Markdig update that moves it fails the boundary test.
    /// </summary>
    private const int MaxAcceptedQuoteDepth = 127;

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
        // Arrange: a tight bullet list and a loose ordered list starting at 7
        const string tightText = "- a\n- b\n";
        const string looseText = "7. a\n\n8. b\n";

        // Act
        var tight = Assert.IsType<ListBlock>(Markdown.Parse(tightText, Pipeline)[0]);
        var loose = Assert.IsType<ListBlock>(Markdown.Parse(looseText, Pipeline)[0]);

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
        // Arrange: two lines of one paragraph
        const string text = "one\ntwo\n";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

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
        // Arrange: a hard break written with two spaces and one written with a backslash
        const string text = "a  \nb\\\nc";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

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
        // Arrange: a named and a numeric entity
        const string text = "a &amp; b &#169;";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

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
        // Arrange: text with an opening and a closing inline tag
        const string text = "a <b>x</b> c";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

        // Assert: the opening and the closing tag
        Assert.Contains(inlines, i => i is HtmlInline { Tag: "<b>" });
        Assert.Contains(inlines, i => i is HtmlInline { Tag: "</b>" });
    }

    /// <summary>
    ///     Proves that the emphasis extras option turns double tildes into a strikethrough run, and that a single
    ///     tilde is not one (it is a subscript).
    /// </summary>
    [Fact]
    public void Markdig_Parse_Strikethrough_ProducesTildeEmphasis()
    {
        // Arrange: a run in double tildes and a run in single tildes
        const string doubleText = "~~gone~~";
        const string singleText = "~kept~";

        // Act
        var doubleTilde = AllInlines(Markdown.Parse(doubleText, Pipeline));
        var singleTilde = AllInlines(Markdown.Parse(singleText, Pipeline));

        // Assert: an emphasis run delimited by two tildes; one tilde is a run of its own (the subscript)
        Assert.Contains(doubleTilde, i => i is EmphasisInline { DelimiterChar: '~', DelimiterCount: 2 });
        Assert.DoesNotContain(singleTilde, i => i is EmphasisInline { DelimiterCount: 2 });
        Assert.Contains(singleTilde, i => i is EmphasisInline { DelimiterChar: '~', DelimiterCount: 1 });
    }

    /// <summary>
    ///     Proves that the emphasis extras options give a caret run as a superscript and a single tilde run as a
    ///     subscript (an emphasis run of one delimiter that Markdig reports with the delimiter character), and that a run
    ///     with a blank in it is also reported as a run, which is why PrintMark checks for white space itself.
    /// </summary>
    [Fact]
    public void Markdig_Parse_SuperscriptAndSubscript_ProduceSingleDelimiterEmphasis()
    {
        // Act
        var inlines = AllInlines(Markdown.Parse("m^2^ H~2~O a^b c^", Pipeline));

        // Assert
        Assert.Equal(2, inlines.Count(i => i is EmphasisInline { DelimiterChar: '^', DelimiterCount: 1 }));
        Assert.Single(inlines, i => i is EmphasisInline { DelimiterChar: '~', DelimiterCount: 1 });
        Assert.Single(inlines, i => i is EmphasisInline { DelimiterChar: '^' } e && e.FirstChild is LiteralInline { Content: var c } && c.ToString() == "b c");
    }

    /// <summary>
    ///     Proves that the definition list extension groups a term with its definitions, one item for each colon line, with
    ///     the terms as leading children of the first item and the definitions as paragraphs.
    /// </summary>
    [Fact]
    public void Markdig_Parse_DefinitionLists_ProducesItemsWithTermsAndDefinitions()
    {
        // Act
        var document = Markdown.Parse("Term\n: First\n: Second\n\nOther\n\n: Third\n", Pipeline);

        // Assert: one list of three items; the first holds the term, the second only a definition
        var list = Assert.IsType<Markdig.Extensions.DefinitionLists.DefinitionList>(Assert.Single(document));
        var items = list.OfType<Markdig.Extensions.DefinitionLists.DefinitionItem>().ToList();
        Assert.Equal(3, items.Count);
        Assert.IsType<Markdig.Extensions.DefinitionLists.DefinitionTerm>(items[0][0]);
        Assert.IsType<ParagraphBlock>(items[0][1]);
        Assert.IsType<ParagraphBlock>(Assert.Single(items[1]));
        Assert.IsType<Markdig.Extensions.DefinitionLists.DefinitionTerm>(items[2][0]);
    }

    /// <summary>
    ///     Proves the vendor behavior that makes PrintMark parse colon captions itself: with the definition list extension
    ///     alone, a colon line after a pipe table is a definition and the lines of the table are its term, so no table is
    ///     made.
    /// </summary>
    [Fact]
    public void Markdig_Parse_DefinitionLists_ColonLineAfterPipeTable_SwallowsTheTable()
    {
        // Act
        var document = Markdown.Parse("| a | b |\n|---|---|\n| 1 | 2 |\n\n: Caption\n", Pipeline);

        // Assert
        Assert.IsType<Markdig.Extensions.DefinitionLists.DefinitionList>(Assert.Single(document));
        Assert.Empty(document.Descendants<Table>());
    }

    /// <summary>
    ///     Proves that the task list extension gives the box of a task item as an inline with its state, in front of the
    ///     text of the item, and that an item without a box has none.
    /// </summary>
    [Fact]
    public void Markdig_Parse_TaskLists_ProducesBoxInlineWithState()
    {
        // Act
        var document = Markdown.Parse("- [ ] open\n- [x] done\n- plain\n", Pipeline);
        var items = Assert.IsType<ListBlock>(Assert.Single(document)).OfType<ListItemBlock>().ToList();
        static Markdig.Extensions.TaskLists.TaskList? Box(ListItemBlock item) =>
            (item[0] as ParagraphBlock)?.Inline?.FirstChild as Markdig.Extensions.TaskLists.TaskList;

        // Assert
        Assert.False(Box(items[0])!.Checked);
        Assert.True(Box(items[1])!.Checked);
        Assert.Null(Box(items[2]));
    }

    /// <summary>
    ///     Proves that the auto-link extension recognizes bare web addresses.
    /// </summary>
    [Fact]
    public void Markdig_Parse_AutoLinks_RecognizesBareWebAddresses()
    {
        // Arrange: a scheme address and a www address without a scheme
        const string text = "https://example.com/a www.example.org";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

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
        // Arrange: a web autolink and an e-mail autolink in angle brackets
        const string text = "<https://angle.example> <me@example.com>";

        // Act
        var inlines = AllInlines(Markdown.Parse(text, Pipeline));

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
        // Arrange: a table with a header and one body row
        const string text = "| a | b |\n|---|---|\n| 1 | 2 |\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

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
    ///     relative width for each column that is proportional to the number of dashes in its separator.
    /// </summary>
    [Fact]
    public void Markdig_Parse_PipeTableSeparator_GivesAlignmentAndRelativeWidths()
    {
        // Arrange: a left, a centered, and a right aligned column whose separators have 2, 1, and 13 dashes
        const string text = "| a | b | c |\n|:--|:-:|-------------:|\n| 1 | 2 | 3 |\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: the alignments, and widths that are percentages in the ratio 2:1:13 of the dash counts
        var table = Assert.IsType<Table>(Assert.Single(document));
        Assert.Equal(
            [TableColumnAlign.Left, TableColumnAlign.Center, TableColumnAlign.Right],
            table.ColumnDefinitions.Select(column => column.Alignment));
        var widths = table.ColumnDefinitions.Select(column => (double)column.Width).ToList();
        Assert.Equal(3, widths.Count);
        Assert.Equal(100.0, widths.Sum(), 3);
        Assert.Equal(100.0 * 2 / 16, widths[0], 3);
        Assert.Equal(100.0 * 1 / 16, widths[1], 3);
        Assert.Equal(100.0 * 13 / 16, widths[2], 3);
    }

    /// <summary>
    ///     Proves that separators of the same length give every column the same width, so the widths follow the separator
    ///     lengths and are not merely increasing.
    /// </summary>
    [Fact]
    public void Markdig_Parse_PipeTableEqualSeparators_GivesEqualWidths()
    {
        // Arrange: three columns whose separators all have three dashes
        const string text = "| a | b | c |\n|---|---|---|\n| 1 | 2 | 3 |\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: each of the three columns takes a third of the width
        var table = Assert.IsType<Table>(Assert.Single(document));
        Assert.All(table.ColumnDefinitions, column => Assert.Equal(100.0 / 3, (double)column.Width, 3));
    }

    /// <summary>
    ///     Proves that the grid-table extension produces a table of rows and cells with a header row that the double line
    ///     marks.
    /// </summary>
    [Fact]
    public void Markdig_Parse_GridTables_ProducesRowsAndCells()
    {
        // Arrange: a grid table with a header row and one body row
        const string text = "+---+---+\n| a | b |\n+===+===+\n| 1 | 2 |\n+---+---+\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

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
        // Arrange: a container with the info "warning" that holds one paragraph
        const string text = "::: warning\nTake care.\n:::\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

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
        // Arrange: a footnote reference in a paragraph and its definition
        const string text = "Text[^note].\n\n[^note]: Definition.\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: one reference in the text and one definition in the group, both carrying the label
        var link = Assert.Single(AllInlines(document).OfType<FootnoteLink>(), l => !l.IsBackLink);
        var group = Assert.Single(document.OfType<FootnoteGroup>());
        var definition = Assert.Single(group.OfType<Footnote>());
        Assert.Equal("^note", definition.Label); // Markdig keeps the caret that opens the label
        Assert.Same(definition, link.Footnote);
    }

    /// <summary>
    ///     Proves that a footnote definition is a container of blocks (several paragraphs and a list stay together), and that
    ///     Markdig adds an arrow back to the reference at the end of the definition.
    /// </summary>
    [Fact]
    public void Markdig_Parse_FootnoteDefinition_HoldsSeveralBlocksAndABackLink()
    {
        // Arrange: a definition of two paragraphs and a list
        const string text = "Text[^n].\n\n[^n]: First.\n\n    Second.\n\n    - item\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: the three blocks are children of the definition, and a back link follows them
        var definition = Assert.Single(Assert.Single(document.OfType<FootnoteGroup>()).OfType<Footnote>());
        Assert.True(definition.Count >= 3);
        Assert.IsType<ParagraphBlock>(definition[0]);
        Assert.IsType<ParagraphBlock>(definition[1]);
        Assert.IsType<ListBlock>(definition[2]);
        Assert.Contains(AllInlines(document).OfType<FootnoteLink>(), link => link.IsBackLink);
    }

    /// <summary>
    ///     Proves that a footnote definition that no reference uses is left out of the syntax tree, and is found only among
    ///     the link reference definitions of the document, with no link to it.
    /// </summary>
    [Fact]
    public void Markdig_Parse_FootnoteWithoutReference_IsOnlyAmongTheLinkReferenceDefinitions()
    {
        // Arrange: one definition that is used and one that is not
        const string text = "Text[^used].\n\n[^used]: Used.\n[^unused]: Not used.\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: the group holds the used one only, and the definitions of the document know both
        var group = Assert.Single(document.OfType<FootnoteGroup>());
        Assert.Equal("^used", Assert.Single(group.OfType<Footnote>()).Label);
        var definitions = LinkReferenceDefinitionExtensions.GetLinkReferenceDefinitions(document, false).Links.Values.OfType<FootnoteLinkReferenceDefinition>().ToList();
        Assert.Equal(["^unused", "^used"], definitions.Select(definition => definition.Footnote.Label).Order(StringComparer.Ordinal));
        Assert.Empty(definitions.Single(definition => definition.Footnote.Label == "^unused").Footnote.Links);
        Assert.Equal(1, definitions.Single(definition => definition.Footnote.Label == "^used").Footnote.Links.Count(link => !link.IsBackLink));
    }

    /// <summary>
    ///     Proves the gap that PrintMark closes itself: two footnote references side by side are read as a reference link
    ///     whose label is the second one, so the first reference is lost.
    /// </summary>
    [Fact]
    public void Markdig_Parse_AdjacentFootnoteReferences_AreReadAsOneReferenceLink()
    {
        // Arrange
        const string text = "Text[^a][^b].\n\n[^a]: A.\n[^b]: B.\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: one reference, to the second note, and the first note is left unused
        var link = Assert.Single(AllInlines(document).OfType<FootnoteLink>(), l => !l.IsBackLink);
        Assert.Equal("^b", link.Footnote.Label);
    }

    /// <summary>
    ///     Proves the gap that PrintMark closes itself: Markdig has no inline notes, so <c>^[text]</c> is plain text and no
    ///     footnote reference.
    /// </summary>
    [Fact]
    public void Markdig_Parse_InlineNote_IsNotRecognized()
    {
        // Arrange
        const string text = "Text^[an inline note] after.\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: no footnote link and no group
        Assert.DoesNotContain(AllInlines(document), inline => inline is FootnoteLink);
        Assert.Empty(document.OfType<FootnoteGroup>());
    }

    /// <summary>
    ///     Proves that YAML front matter at the start of the text is recognized as its own block, so it can be skipped.
    /// </summary>
    [Fact]
    public void Markdig_Parse_YamlFrontMatter_ProducesFrontMatterBlock()
    {
        // Arrange: a front matter block followed by a heading
        const string text = "---\ntitle: T\n---\n# Heading\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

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
        // Arrange: a paragraph on line 1 and a heading on line 3 (one-based)
        const string text = "para\n\n# Heading\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert
        Assert.Equal(0, document[0].Line);
        Assert.Equal(2, document[1].Line);
    }

    /// <summary>
    ///     Proves that nested blocks and the blocks of the extensions report their zero-based source line as well: a list
    ///     and a list item, a block quote inside the list item, a fenced code block, a table with its rows, a custom
    ///     container, an HTML block, a thematic break, and the front matter block.
    /// </summary>
    [Fact]
    public void Markdig_Parse_SourcePositionsOfNestedAndExtensionBlocks_ReportZeroBasedLines()
    {
        // Arrange: the zero-based line of each block is given in the comment at its line
        const string text =
            "---\n" + // 0: front matter
            "t: v\n" + // 1
            "---\n" + // 2
            "- item\n" + // 3: list and list item
            "\n" + // 4
            "  > quote\n" + // 5: block quote nested in the list item
            "\n" + // 6
            "```cs\n" + // 7: fenced code
            "x\n" + // 8
            "```\n" + // 9
            "\n" + // 10
            "| a |\n" + // 11: table and header row
            "|---|\n" + // 12
            "| 1 |\n" + // 13: body row
            "\n" + // 14
            "::: w\n" + // 15: custom container
            "t\n" + // 16: paragraph in the container
            ":::\n" + // 17
            "\n" + // 18
            "<div>x</div>\n" + // 19: HTML block
            "\n" + // 20
            "***\n"; // 21: thematic break

        // Act
        var document = Markdown.Parse(text, Pipeline);

        // Assert: every block of a representative kind starts on the line where it is written
        Assert.Equal(0, Assert.Single(document.Descendants<YamlFrontMatterBlock>()).Line);
        Assert.Equal(3, Assert.Single(document.OfType<ListBlock>()).Line);
        Assert.Equal(3, Assert.Single(document.Descendants<ListItemBlock>()).Line);
        Assert.Equal(5, Assert.Single(document.Descendants<QuoteBlock>()).Line);
        Assert.Equal(7, Assert.Single(document.Descendants<FencedCodeBlock>()).Line);
        Assert.Equal(11, Assert.Single(document.Descendants<Table>()).Line);
        Assert.Equal([11, 13], document.Descendants<TableRow>().Select(row => row.Line));
        Assert.Equal(15, Assert.Single(document.Descendants<CustomContainer>()).Line);
        Assert.Equal(16, Assert.Single(Assert.Single(document.Descendants<CustomContainer>()).Descendants<ParagraphBlock>()).Line);
        Assert.Equal(19, Assert.Single(document.Descendants<HtmlBlock>()).Line);
        Assert.Equal(21, Assert.Single(document.Descendants<ThematicBreakBlock>()).Line);
    }

    /// <summary>
    ///     Proves that raw HTML is reported as HTML blocks and comments are distinguishable from other HTML.
    /// </summary>
    [Fact]
    public void Markdig_Parse_HtmlBlocks_ReportKindIncludingComments()
    {
        // Arrange: an HTML comment and a div, each a block of its own
        const string text = "<!-- note -->\n\n<div>x</div>\n";

        // Act
        var document = Markdown.Parse(text, Pipeline);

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

    /// <summary>
    ///     Proves that the nesting boundary of Markdig 1.8.0 is 127 levels of block quotes: input nested to the last
    ///     accepted depth is parsed in full, and the next level is refused with an argument exception.
    /// </summary>
    [Fact]
    public void Markdig_Parse_NestingAtTheBoundary_ParsesJustBelowAndRefusesAtTheLimit()
    {
        // Arrange: 127 nested quote levels (just below the limit) and 128 (the first refused depth)
        var justBelow = new string('>', MaxAcceptedQuoteDepth) + " deep";
        var atLimit = new string('>', MaxAcceptedQuoteDepth + 1) + " deep";

        // Act
        var document = Markdown.Parse(justBelow, Pipeline);

        // Assert: the deepest accepted input keeps every level, and one more level throws
        Assert.Equal(MaxAcceptedQuoteDepth, document.Descendants<QuoteBlock>().Count());
        Assert.Throws<ArgumentException>(() => Markdown.Parse(atLimit, Pipeline));
    }
}
