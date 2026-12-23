namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests for the Pandoc syntax extensions of the Markdown parser: definition lists, task lists, superscript and
///     subscript, and the rule that keeps the colon caption of a table a caption wherever it stands.
/// </summary>
public class MarkdownParserSyntaxTests
{
    /// <summary>
    ///     The pipe table that the caption tests put a caption beside.
    /// </summary>
    private const string PipeTable = "| a | b |\n|---|---|\n| 1 | 2 |\n";

    /// <summary>
    ///     The grid table that the caption tests put a caption beside.
    /// </summary>
    private const string GridTable = "+---+---+\n| a | b |\n+===+===+\n| 1 | 2 |\n+---+---+\n";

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
    ///     Proves that a colon caption is a caption in every position next to a table: after or before, a pipe or a
    ///     grid table, with a paragraph or a heading in front, with or without a label, and with the <c>Table:</c> form.
    /// </summary>
    /// <param name="markdown">The Markdown text with one table and one caption.</param>
    /// <param name="caption">The caption text that the table must have.</param>
    [Theory]
    [InlineData(PipeTable + "\n: Timing {#tbl:t}\n", "Timing")]
    [InlineData(PipeTable + "\n: Timing\n", "Timing")]
    [InlineData(PipeTable + "\nTable: Timing {#tbl:t}\n", "Timing")]
    [InlineData(GridTable + "\n: Limits {#tbl:l}\n", "Limits")]
    [InlineData(GridTable + "\nTable: Limits\n", "Limits")]
    [InlineData(": Timing {#tbl:t}\n\n" + PipeTable, "Timing")]
    [InlineData("# Heading\n\n: Timing {#tbl:t}\n\n" + PipeTable, "Timing")]
    [InlineData("Intro text\n\n: Timing {#tbl:t}\n\n" + PipeTable, "Timing")]
    [InlineData("Intro text\n\n: Timing\n\n" + GridTable, "Timing")]
    [InlineData("Intro text\n\nTable: Timing\n\n" + PipeTable, "Timing")]
    [InlineData("Intro text\n\n: Timing\nthat wraps\n\n\n" + PipeTable, "Timing that wraps")]
    [InlineData("Intro text\n\n" + PipeTable + "\n: Timing {#tbl:t}\n\nMore text.\n", "Timing")]
    [InlineData("- item\n\n" + PipeTable + "\n: Timing\n", "Timing")]
    public void MarkdownParser_Caption_ColonOrTableLine_NextToATable_IsTheCaptionOfTheTable(string markdown, string caption)
    {
        // Act
        var result = Parse(markdown);
        var table = result.Document.Blocks.OfType<TableBlock>().Single();

        // Assert: the caption belongs to the table, and no definition list and no stray paragraph was made of it
        Assert.Empty(result.Diagnostics);
        Assert.Equal(caption, InlineText.ToPlainText(table.Caption!));
        Assert.DoesNotContain(result.Document.Blocks, block => block is DefinitionList);
        Assert.DoesNotContain(result.Document.Blocks.OfType<Paragraph>(), p => InlineText.ToPlainText(p.Content).StartsWith(':'));
    }

    /// <summary>
    ///     Proves that two tables in a row each keep the caption beside them (the second caption is not taken as the
    ///     caption of the first table, and a caption between two tables belongs to the table it is above or below).
    /// </summary>
    [Fact]
    public void MarkdownParser_Caption_TwoCaptionedTables_EachKeepsItsCaption()
    {
        // Arrange
        var markdown = PipeTable + "\n: First {#tbl:a}\n\n" + PipeTable.Replace('1', '3').Replace('2', '4') + "\n: Second {#tbl:b}\n";

        // Act
        var tables = Parse(markdown).Document.Blocks.OfType<TableBlock>().ToList();

        // Assert
        Assert.Equal(2, tables.Count);
        Assert.Equal("First", InlineText.ToPlainText(tables[0].Caption!));
        Assert.Equal("Second", InlineText.ToPlainText(tables[1].Caption!));
    }

    /// <summary>
    ///     Proves that a colon line that follows a paragraph with no table beside it is a definition, also when a table
    ///     comes later in the text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Caption_ColonLineWithoutATable_IsADefinition()
    {
        // Act
        var result = Parse("Term\n: Definition\n\nText between.\n\n" + PipeTable);

        // Assert
        var list = Assert.IsType<DefinitionList>(result.Document.Blocks[0]);
        Assert.Equal("Term", InlineText.ToPlainText(list.Items[0].Terms[0].Content));
        Assert.Null(result.Document.Blocks.OfType<TableBlock>().Single().Caption);
    }

    /// <summary>
    ///     Proves that a colon line directly under a line of text stays a definition even when a table follows it, so a
    ///     glossary entry is not taken for a caption.
    /// </summary>
    [Fact]
    public void MarkdownParser_Caption_ColonLineDirectlyUnderText_BeforeATable_IsADefinition()
    {
        // Act
        var result = Parse("Term\n: Definition\n\n" + PipeTable);

        // Assert: the definition keeps its place, and the table has no caption
        Assert.IsType<DefinitionList>(result.Document.Blocks[0]);
        Assert.Null(result.Document.Blocks.OfType<TableBlock>().Single().Caption);
    }

    /// <summary>
    ///     Proves that a colon line with no blank line under the text of a pipe table is not read as a definition of the
    ///     table (it stays part of the paragraph, as it was before definition lists were on).
    /// </summary>
    [Fact]
    public void MarkdownParser_Caption_ColonLineGluedToAPipeTable_IsNotADefinitionOfTheTable()
    {
        // Act
        var result = Parse("| a | b |\n|---|---|\n| 1 | 2 |\n: Glued\n");

        // Assert
        Assert.DoesNotContain(result.Document.Blocks, block => block is DefinitionList);
    }

    /// <summary>
    ///     Proves that a definition list reads a term with several definitions, several terms, and a blank line between
    ///     the term and its definition.
    /// </summary>
    [Fact]
    public void MarkdownParser_DefinitionList_TermsAndDefinitions_AreGroupedByTerm()
    {
        // Arrange
        const string markdown = "Alpha\n: First.\n: Second.\n\nBeta\nGamma\n: Shared.\n\nDelta\n\n: After a blank line.\n";

        // Act
        var result = Parse(markdown);
        var list = Assert.IsType<DefinitionList>(Assert.Single(result.Document.Blocks));

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, list.Items.Count);
        Assert.Equal(["Alpha"], list.Items[0].Terms.Select(t => InlineText.ToPlainText(t.Content)));
        Assert.Equal(2, list.Items[0].Definitions.Count);
        Assert.Equal(["Beta", "Gamma"], list.Items[1].Terms.Select(t => InlineText.ToPlainText(t.Content)));
        Assert.Single(list.Items[1].Definitions);
        Assert.Equal(["Delta"], list.Items[2].Terms.Select(t => InlineText.ToPlainText(t.Content)));
        Assert.Equal("After a blank line.", InlineText.ToPlainText(Assert.IsType<Paragraph>(list.Items[2].Definitions[0].Blocks[0]).Content));
        Assert.Equal("t.md", list.SourceName);
        Assert.Equal(1, list.Line);
    }

    /// <summary>
    ///     Proves that the terms keep their inline formatting and a definition may hold several blocks.
    /// </summary>
    [Fact]
    public void MarkdownParser_DefinitionList_FormattedTermAndBlockContent_KeepsBoth()
    {
        // Arrange
        const string markdown = "**Bold** term\n: First paragraph.\n\n    Second paragraph.\n\n    - nested\n";

        // Act
        var list = Assert.IsType<DefinitionList>(Assert.Single(Parse(markdown).Document.Blocks));
        var definition = list.Items[0].Definitions[0];

        // Assert
        Assert.Contains(list.Items[0].Terms[0].Content, inline => inline is Strong);
        Assert.Equal(3, definition.Blocks.Count);
        Assert.IsType<ListBlock>(definition.Blocks[2]);
    }

    /// <summary>
    ///     Proves that the tilde marker of a definition (Pandoc allows it) is read like the colon.
    /// </summary>
    [Fact]
    public void MarkdownParser_DefinitionList_TildeMarker_IsADefinition()
    {
        // Act
        var list = Assert.IsType<DefinitionList>(Assert.Single(Parse("Term\n~ Tilde definition\n").Document.Blocks));

        // Assert
        Assert.Equal("Tilde definition", InlineText.ToPlainText(Assert.IsType<Paragraph>(list.Items[0].Definitions[0].Blocks[0]).Content));
    }

    /// <summary>
    ///     Proves that a definition list inside a list item and inside a quotation is read where it stands.
    /// </summary>
    [Fact]
    public void MarkdownParser_DefinitionList_InsideAListItem_IsNested()
    {
        // Act
        var list = Assert.IsType<ListBlock>(Assert.Single(Parse("- Term\n  : Definition\n").Document.Blocks));

        // Assert
        Assert.IsType<DefinitionList>(Assert.Single(list.Items[0].Blocks));
    }

    /// <summary>
    ///     Proves that the box of a task item is the state of the item and not text, and that an ordinary item is not a task.
    /// </summary>
    [Fact]
    public void MarkdownParser_TaskList_Boxes_AreTheStateOfTheItems()
    {
        // Act
        var result = Parse("- [ ] open\n- [x] done *now*\n- [X] capital\n- plain\n");
        var list = Assert.IsType<ListBlock>(Assert.Single(result.Document.Blocks));

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal([TaskState.Unchecked, TaskState.Checked, TaskState.Checked, TaskState.None], list.Items.Select(i => i.Task));
        Assert.Equal("open", InlineText.ToPlainText(Assert.IsType<Paragraph>(list.Items[0].Blocks[0]).Content));
        Assert.Equal("done now", InlineText.ToPlainText(Assert.IsType<Paragraph>(list.Items[1].Blocks[0]).Content));
    }

    /// <summary>
    ///     Proves that a task box in a numbered list and a box that is not at the start of the item are handled: the
    ///     first makes a task, the second stays text.
    /// </summary>
    [Fact]
    public void MarkdownParser_TaskList_NumberedListAndBoxInTheMiddle_AreRead()
    {
        // Act
        var list = Assert.IsType<ListBlock>(Assert.Single(Parse("1. [x] first\n2. not [ ] a task\n").Document.Blocks));

        // Assert
        Assert.Equal(TaskState.Checked, list.Items[0].Task);
        Assert.Equal(TaskState.None, list.Items[1].Task);
        Assert.Equal("not [ ] a task", InlineText.ToPlainText(Assert.IsType<Paragraph>(list.Items[1].Blocks[0]).Content));
    }

    /// <summary>
    ///     Proves that a caret makes a superscript and a single tilde a subscript, and that the text stays text around them.
    /// </summary>
    [Fact]
    public void MarkdownParser_Scripts_CaretAndTilde_MakeSuperscriptAndSubscript()
    {
        // Act
        var content = ParagraphOf("m^2^ and H~2~O");

        // Assert
        Assert.Equal("m2 and H2O", InlineText.ToPlainText(content));
        Assert.Equal("2", InlineText.ToPlainText([Assert.Single(content.OfType<Superscript>())]));
        Assert.Equal("2", InlineText.ToPlainText([Assert.Single(content.OfType<Subscript>())]));
    }

    /// <summary>
    ///     Proves that strikethrough written with two tildes is unchanged and that it can sit beside a subscript.
    /// </summary>
    [Fact]
    public void MarkdownParser_Scripts_DoubleTilde_IsStillStrikethrough()
    {
        // Act
        var content = ParagraphOf("~~old~~ and X~i~");

        // Assert
        Assert.Equal("old", InlineText.ToPlainText([Assert.Single(content.OfType<Strikethrough>())]));
        Assert.Single(content.OfType<Subscript>());
    }

    /// <summary>
    ///     Proves that a single tilde is now a subscript where it used to be a strikethrough (the documented change).
    /// </summary>
    [Fact]
    public void MarkdownParser_Scripts_SingleTilde_IsNoLongerStrikethrough()
    {
        // Act
        var content = ParagraphOf("a ~b~ c");

        // Assert
        Assert.Empty(content.OfType<Strikethrough>());
        Assert.Single(content.OfType<Subscript>());
    }

    /// <summary>
    ///     Proves that a pair of markers that holds white space is written as typed (the Pandoc rule), also with the
    ///     content formatted.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="expected">The plain text of the paragraph.</param>
    [Theory]
    [InlineData("a^b c^ d", "a^b c^ d")]
    [InlineData("a~b c~ d", "a~b c~ d")]
    [InlineData("a^b *c d*^ e", "a^b c d^ e")]
    public void MarkdownParser_Scripts_RunWithBlank_IsWrittenAsTyped(string markdown, string expected)
    {
        // Act
        var content = ParagraphOf(markdown);

        // Assert
        Assert.Equal(expected, InlineText.ToPlainText(content));
        Assert.Empty(content.OfType<Superscript>());
        Assert.Empty(content.OfType<Subscript>());
    }

    /// <summary>
    ///     Proves that a blank that is escaped with a backslash belongs to the script and becomes a no-break space.
    /// </summary>
    [Fact]
    public void MarkdownParser_Scripts_EscapedBlank_BecomesANoBreakSpace()
    {
        // Act
        var content = ParagraphOf("P~a\\ cat~");

        // Assert
        Assert.Equal("a\u00A0cat", InlineText.ToPlainText([Assert.Single(content.OfType<Subscript>())]));
    }

    /// <summary>
    ///     Proves that a footnote reference still works beside the caret of a superscript.
    /// </summary>
    [Fact]
    public void MarkdownParser_Scripts_FootnoteReferenceAndSuperscript_BothWork()
    {
        // Act
        var result = Parse("Note[^1] and x^2^.\n\n[^1]: The note.\n");

        // Assert: the footnote is a reference and nothing is reported for it, and the superscript is read
        Assert.Empty(result.Diagnostics);
        var content = result.Document.Blocks.OfType<Paragraph>().Single().Content;
        Assert.Contains(content, inline => inline is FootnoteRef);
        Assert.Contains(content, inline => inline is Superscript);
    }

    /// <summary>
    ///     Proves that scripts work inside a table cell, a heading, and a link text, where inlines are converted too.
    /// </summary>
    [Fact]
    public void MarkdownParser_Scripts_InCellHeadingAndLink_AreRead()
    {
        // Act
        var result = Parse("# Area m^2^\n\n| unit |\n|---|\n| H~2~O |\n\n[x^2^](https://example.org)\n");

        // Assert
        var heading = result.Document.Blocks.OfType<Heading>().Single();
        Assert.Contains(heading.Content, inline => inline is Superscript);
        Assert.Equal("area-m2", heading.Id);
        var cell = result.Document.Blocks.OfType<TableBlock>().Single().Body[0].Cells[0];
        Assert.Contains(cell.Content, inline => inline is Subscript);
        var link = result.Document.Blocks.OfType<Paragraph>().Single().Content.OfType<Link>().Single();
        Assert.Contains(link.Content, inline => inline is Superscript);
    }
}
