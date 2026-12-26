namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the DocumentModel unit: the immutable document, block, and inline types.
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
        // Arrange / Act: one block of each kind (including the table, the figure, and the admonition), each with a distinct line
        Block[] blocks =
        [
            new Heading(1, [new TextRun("h")], "h", "s.md", 1),
            new Paragraph([new TextRun("p")], "s.md", 2),
            new ListBlock(false, 1, true, [], "s.md", 3),
            new ListItem([], "s.md", 4),
            new BlockQuote([], "s.md", 5),
            new CodeBlock("code", null, "s.md", 6),
            new ThematicBreak("s.md", 7),
            new TableBlock([new TableColumnInfo(ColumnAlign.Default, null)], [], [], null, "s.md", 8),
            new FigureBlock(new PictureRef("a.png", null, ".png", null, null, null), "Alt", [], null, "s.md", 9),
            new Admonition("note", null, [], "s.md", 10)
        ];

        // Assert: each block reports where it came from
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], blocks.Select(b => b.Line));
        Assert.All(blocks, b => Assert.Equal("s.md", b.SourceName));
    }

    /// <summary>
    ///     Proves that the content-specific properties of each block kind are readable.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_AllKinds_ExposeTheirContent()
    {
        // Arrange: a heading, a paragraph, a numbered list with one item, a quotation, and a fenced code block
        var heading = new Heading(3, [new TextRun("Title")], "title", "s.md", 1);
        var paragraph = new Paragraph([new TextRun("Some "), new Emphasis([new TextRun("text")])], "s.md", 2);
        var item = new ListItem([paragraph], "s.md", 2);
        var list = new ListBlock(true, 5, false, [item], "s.md", 2);
        var quote = new BlockQuote([list, heading], "s.md", 3);
        var code = new CodeBlock("a\nb", "csharp", "s.md", 4);

        // Act: read the content back
        var paragraphText = InlineText.ToPlainText(paragraph.Content);

        // Assert: every property carries the constructed value
        Assert.Equal(3, heading.Level);
        Assert.Equal("title", heading.Id);
        Assert.Equal("Title", InlineText.ToPlainText(heading.Content));
        Assert.Equal("Some text", paragraphText);
        Assert.IsType<Emphasis>(paragraph.Content[1]);
        Assert.True(list.Ordered);
        Assert.Equal(5, list.StartNumber);
        Assert.False(list.Tight);
        Assert.Same(item, Assert.Single(list.Items));
        Assert.Same(paragraph, Assert.Single(item.Blocks));
        Assert.Collection(quote.Blocks, b => Assert.Same(list, b), b => Assert.Same(heading, b));
        Assert.Equal("a\nb", code.Text);
        Assert.Equal("csharp", code.Language);
    }

    /// <summary>
    ///     Proves that a link exposes its normalized address and its link text.
    /// </summary>
    [Fact]
    public void DocumentModel_Inline_Link_ExposesUriAndContent()
    {
        // Arrange / Act: a link with formatted text
        var link = new Link("https://example.com/a", [new TextRun("see "), new Strong([new TextRun("this")])]);

        // Assert: the address and the text content are readable
        Assert.Equal("https://example.com/a", link.Uri);
        Assert.Equal(2, link.Content.Count);
        Assert.Equal("see this", link.PlainText);
    }

    /// <summary>
    ///     Proves that the model copies the collections it is given: changing the producer's lists afterwards does not
    ///     change the model, and a derived copy copies the list that is set.
    /// </summary>
    [Fact]
    public void DocumentModel_Collections_AreCopiedWhenCreatedOrDerived()
    {
        // Arrange: producer lists that the model is built from
        var names = new List<string> { "a.md" };
        var inlines = new List<IInline> { new TextRun("one") };
        var blocks = new List<Block> { new Paragraph(inlines, "a.md", 1) };
        var document = new Document(names, blocks);
        var emphasis = new Emphasis(inlines);

        // Act: the producer changes its lists, and a variant is derived from a new list
        names.Add("b.md");
        blocks.Add(new ThematicBreak("a.md", 2));
        inlines.Add(new TextRun("two"));
        var derivedList = new List<IInline> { new TextRun("derived") };
        var derived = (Paragraph)document.Blocks[0] with { Content = derivedList };
        derivedList.Clear();

        // Assert: the model still holds what it was given
        Assert.Equal(["a.md"], document.SourceNames);
        Assert.Single(document.Blocks);
        Assert.Equal("one", InlineText.ToPlainText(((Paragraph)document.Blocks[0]).Content));
        Assert.Equal("one", emphasis.PlainText);
        Assert.Equal("derived", InlineText.ToPlainText(derived.Content));
        Assert.Throws<ArgumentNullException>(() => new Document(null!, []));
    }

    /// <summary>
    ///     Proves that a block copies the attribute bag it is given.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_Attributes_AreCopiedWhenSet()
    {
        // Arrange: a producer dictionary
        var attributes = new Dictionary<string, string> { ["class"] = "note" };
        var block = new ThematicBreak("s.md", 1) { Attributes = attributes };

        // Act: the producer changes its dictionary afterwards
        attributes["class"] = "changed";
        attributes["id"] = "x";

        // Assert: the block keeps the original values
        var kept = Assert.Single(block.Attributes);
        Assert.Equal("class", kept.Key);
        Assert.Equal("note", kept.Value);
    }

    /// <summary>
    ///     Proves that a block starts with an empty attribute bag.
    /// </summary>
    [Fact]
    public void DocumentModel_Block_Attributes_DefaultIsEmpty()
    {
        // Arrange / Act: a block created without attributes
        var block = new ThematicBreak("s.md", 1);

        // Assert: the bag exists and is empty, so it can be read without a null check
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
    ///     Proves that a span exposes its class and content, contributes only its content to the plain text (also when nested
    ///     in other formatting), and holds its own copy of the content list.
    /// </summary>
    [Fact]
    public void DocumentModel_Span_ExposesClassAndContentAndPlainTextIsContent()
    {
        // Arrange: a span with emphasis inside it, inside strong text
        var content = new List<IInline> { new TextRun("fill "), new Emphasis([new TextRun("this")]) };
        var span = new Span("placeholder", content);

        // Act
        content.Add(new TextRun(" later"));
        var wrapped = new Strong([new TextRun("a "), span, new TextRun(" b")]);

        // Assert
        Assert.Equal("placeholder", span.ClassName);
        Assert.Equal(2, span.Content.Count);
        Assert.Equal("fill this", span.PlainText);
        Assert.Equal("a fill this b", wrapped.PlainText);
        Assert.Equal("one", InlineText.ToPlainText([new Span("x", [new TextRun("one")])]));
        Assert.Single((span with { Content = [new TextRun("z")] }).Content);
    }

    /// <summary>
    ///     Proves that an inline image exposes its picture and alternative text, and that its plain text is the alternative
    ///     text (nothing for a decorative picture), so that headings, identifiers, and fallbacks read the words.
    /// </summary>
    [Fact]
    public void DocumentModel_InlineImage_ExposesPictureAndAltAndPlainTextIsAlt()
    {
        // Arrange
        var picture = new PictureRef("img/cat.png", null, ".png", "Title", null, null);
        var described = new InlineImage(picture, "A cat");
        var decorative = new InlineImage(picture, string.Empty);

        // Act
        var text = InlineText.ToPlainText([new TextRun("See "), described, new TextRun(" and "), decorative, new TextRun(".")]);

        // Assert
        Assert.Same(picture, described.Picture);
        Assert.Equal("A cat", described.Alt);
        Assert.Equal("A cat", described.PlainText);
        Assert.Equal(string.Empty, decorative.PlainText);
        Assert.Equal("See A cat and .", text);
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
    ///     Proves that a table exposes its columns, header and body rows with spans, and caption, and that it copies the
    ///     lists it is given.
    /// </summary>
    [Fact]
    public void DocumentModel_Table_ExposesColumnsRowsSpansAndCaptionAndCopiesLists()
    {
        // Arrange: a two-column table with a spanning cell and a caption, built from producer lists
        var columns = new List<TableColumnInfo> { new(ColumnAlign.Left, 0.4), new(ColumnAlign.Right, 0.6) };
        var headerCells = new List<TableCellData> { new([new TextRun("Name")], 1), new([new TextRun("Value")], 1) };
        var bodyRows = new List<TableRowData> { new([new TableCellData([new TextRun("wide")], 2)]) };
        var caption = new List<IInline> { new TextRun("Results") };
        var table = new TableBlock(columns, [new TableRowData(headerCells)], bodyRows, caption, "s.md", 7);

        // Act: the producer changes its lists afterwards
        columns.Clear();
        headerCells.Clear();
        bodyRows.Clear();
        caption.Clear();

        // Assert: the table still holds what it was given
        Assert.Equal([ColumnAlign.Left, ColumnAlign.Right], table.Columns.Select(column => column.Align));
        Assert.Equal([0.4, 0.6], table.Columns.Select(column => column.RelativeWidth));
        Assert.Equal(["Name", "Value"], Assert.Single(table.Header).Cells.Select(cell => InlineText.ToPlainText(cell.Content)));
        var wide = Assert.Single(Assert.Single(table.Body).Cells);
        Assert.Equal(("wide", 2), (InlineText.ToPlainText(wide.Content), wide.ColumnSpan));
        Assert.Equal("Results", InlineText.ToPlainText(table.Caption!));
        Assert.Equal(("s.md", 7), (table.SourceName, table.Line));
    }

    /// <summary>
    ///     Proves that a figure describes a picture that is a file or a diagram written inline, with its alternative text,
    ///     caption, requested size, and the code block that is the fallback of a diagram.
    /// </summary>
    [Fact]
    public void DocumentModel_Figure_FileAndInlineDiagram_ExposePictureAltCaptionAndFallback()
    {
        // Arrange: a figure of a file and a figure of a diagram with its code block as the fallback
        var width = DemaConsulting.PrintMark.Theming.Length.Points(120);
        var file = new FigureBlock(new PictureRef("img/a.png", null, ".png", "Title", width, null), "Alt", [new TextRun("Caption")], null, "s.md", 3);
        var fallback = new CodeBlock("graph TD", "mermaid", "s.md", 9);
        var caption = new List<IInline> { new TextRun("Flow") };
        var diagram = new FigureBlock(new PictureRef(null, "graph TD", ".mmd", null, null, null), "Flow chart", caption, fallback, "s.md", 9);

        // Act: the producer changes its caption list afterwards
        caption.Clear();

        // Assert
        Assert.Equal(("img/a.png", ".png", "Title"), (file.Picture.Path, file.Picture.Extension, file.Picture.Title));
        Assert.Null(file.Picture.Text);
        Assert.Equal(width, file.Picture.Width);
        Assert.Equal(("Alt", "Caption"), (file.Alt, InlineText.ToPlainText(file.Caption)));
        Assert.Null(file.Fallback);
        Assert.Equal(("graph TD", ".mmd"), (diagram.Picture.Text, diagram.Picture.Extension));
        Assert.Null(diagram.Picture.Path);
        Assert.Same(fallback, diagram.Fallback);
        Assert.Equal("Flow", InlineText.ToPlainText(diagram.Caption));
    }

    /// <summary>
    ///     Proves that a code block carries the options of its fence and an admonition carries its kind, title, and the
    ///     blocks inside it.
    /// </summary>
    [Fact]
    public void DocumentModel_CodeOptionsAndAdmonition_ExposeTheirValues()
    {
        // Arrange
        var options = new CodeOptions(8.5, true, 10, [new LineRange(1, 1), new LineRange(3, 5)], false, "Listing");
        var code = new CodeBlock("a\nb", "cs", "s.md", 4, options);
        var inner = new Paragraph([new TextRun("careful")], "s.md", 6);
        var note = new Admonition("warning", "Heads up", [inner], "s.md", 5);

        // Assert
        Assert.Equal((8.5, true, 10, false, "Listing"), (code.Options!.FontSize, code.Options.LineNumbers, code.Options.FirstLine, code.Options.Wrap, code.Options.Caption));
        Assert.Equal([new LineRange(1, 1), new LineRange(3, 5)], code.Options.Highlight);
        Assert.Null(new CodeBlock("x", null, "s.md", 1).Options);
        Assert.Equal(("warning", "Heads up"), (note.Kind, note.Title));
        Assert.Same(inner, Assert.Single(note.Blocks));
    }

    /// <summary>
    ///     Proves that a heading and a link carry the anchor and destination that cross-references use, and that both are
    ///     absent on a heading and a link that were not made by the parser.
    /// </summary>
    [Fact]
    public void DocumentModel_HeadingAndLink_AnchorAndDestination_AreExposedAndOptional()
    {
        // Arrange
        var plain = new Heading(1, [new TextRun("Intro")], "intro", "s.md", 1);
        var named = plain with { Anchor = "intro", Destination = "s1#intro" };
        var internalLink = new Link(string.Empty, [new TextRun("see")]) { Destination = "s1#intro" };
        var webLink = new Link("https://example.com/", [new TextRun("web")]);

        // Assert
        Assert.Null(plain.Anchor);
        Assert.Null(plain.Destination);
        Assert.Equal(("intro", "s1#intro"), (named.Anchor, named.Destination));
        Assert.Equal((string.Empty, "s1#intro"), (internalLink.Uri, internalLink.Destination));
        Assert.Null(webLink.Destination);
    }

    /// <summary>
    ///     Proves that a heading has no title style unless one is set, that the name of a title style is kept when the heading is
    ///     copied with other changes, and that it does not change the level of the heading or compare equal to one without it.
    /// </summary>
    [Fact]
    public void DocumentModel_Heading_TitleStyle_IsAbsentByDefaultAndKeptWhenSet()
    {
        // Arrange
        var plain = new Heading(1, [new TextRun("Revision History")], string.Empty, "part:rev", 0);
        var titled = plain with { TitleStyle = "revisions-title" };
        var renamed = titled with { Anchor = "rev" };

        // Assert
        Assert.Null(plain.TitleStyle);
        Assert.Equal(("revisions-title", 1), (titled.TitleStyle, titled.Level));
        Assert.Equal("revisions-title", renamed.TitleStyle);
        Assert.NotEqual(plain, titled);
    }

    /// <summary>
    ///     Proves that the code options and the admonition copy the lists they are given and the lists that are set later,
    ///     so changing the caller's list afterwards does not change the model (findings DocumentModel#1 and #2).
    /// </summary>
    [Fact]
    public void DocumentModel_CodeOptionsAndAdmonition_Collections_AreCopiedWhenCreatedOrDerived()
    {
        // Arrange: producer lists that the model is built from
        var highlight = new List<LineRange> { new(1, 2) };
        var blocks = new List<Block> { new ThematicBreak("s.md", 1) };
        var options = new CodeOptions(null, false, 1, highlight, null, null);
        var note = new Admonition("note", null, blocks, "s.md", 1);

        // Act: the producer changes its lists, and variants are derived from new lists that are changed as well
        highlight.Add(new LineRange(5, 6));
        blocks.Add(new ThematicBreak("s.md", 2));
        var derivedHighlight = new List<LineRange> { new(7, 8) };
        var derivedBlocks = new List<Block> { new ThematicBreak("s.md", 3) };
        var derivedOptions = options with { Highlight = derivedHighlight };
        var derivedNote = note with { Blocks = derivedBlocks };
        derivedHighlight.Clear();
        derivedBlocks.Clear();

        // Assert: the model still holds what it was given
        Assert.Equal([new LineRange(1, 2)], options.Highlight);
        Assert.Single(note.Blocks);
        Assert.Equal([new LineRange(7, 8)], derivedOptions.Highlight);
        Assert.Single(derivedNote.Blocks);
        Assert.Throws<ArgumentNullException>(() => new CodeOptions(null, false, 1, null!, null, null));
        Assert.Throws<ArgumentNullException>(() => new Admonition("note", null, null!, "s.md", 1));
    }

    /// <summary>
    ///     Proves that the definition list types copy the lists they are given, so that a producer that changes its own
    ///     lists afterwards cannot change the model, and that the new inlines read as the text of their content.
    /// </summary>
    [Fact]
    public void DocumentModel_DefinitionList_CopiesItsListsAndScriptsReadAsText()
    {
        // Arrange
        var content = new List<IInline> { new TextRun("term") };
        var blocks = new List<Block> { new ThematicBreak("s.md", 2) };
        var terms = new List<DefinitionTerm> { new(content) };
        var bodies = new List<DefinitionBody> { new(blocks) };
        var item = new DefinitionItem(terms, bodies);
        var items = new List<DefinitionItem> { item };
        var list = new DefinitionList(items, "s.md", 1);

        // Act: the producer changes its lists afterwards
        content.Add(new TextRun("more"));
        blocks.Clear();
        terms.Clear();
        bodies.Clear();
        items.Clear();

        // Assert: the model still holds what it was given
        Assert.Single(list.Items);
        Assert.Single(item.Terms);
        Assert.Single(item.Terms[0].Content);
        Assert.Single(item.Definitions);
        Assert.Single(item.Definitions[0].Blocks);
        Assert.Equal("s.md", list.SourceName);
        Assert.Throws<ArgumentNullException>(() => new DefinitionItem(null!, bodies));
        Assert.Throws<ArgumentNullException>(() => new DefinitionBody(null!));
        Assert.Equal("x2", InlineText.ToPlainText([new TextRun("x"), new Superscript([new TextRun("2")])]));
        Assert.Equal("H2", InlineText.ToPlainText([new TextRun("H"), new Subscript([new TextRun("2")])]));
        Assert.Equal(TaskState.None, new ListItem([], "s.md", 1).Task);
        Assert.Equal(TaskState.Checked, (new ListItem([], "s.md", 1) with { Task = TaskState.Checked }).Task);
    }

    /// <summary>
    ///     Proves that a footnote reference keeps the label and a copy of the blocks of its note, that it reads as no text
    ///     inside a sentence, and that a null list of blocks is refused.
    /// </summary>
    [Fact]
    public void DocumentModel_FootnoteRef_CopiesItsBlocksAndReadsAsNoText()
    {
        // Arrange
        var blocks = new List<Block> { new Paragraph([new TextRun("note")], "s.md", 3) };
        var reference = new FootnoteRef("a", blocks);

        // Act: the producer changes its list afterwards
        blocks.Clear();

        // Assert
        Assert.Equal("a", reference.Label);
        Assert.Single(reference.Blocks);
        Assert.Equal(string.Empty, reference.PlainText);
        Assert.Equal("Text more", InlineText.ToPlainText([new TextRun("Text "), reference, new TextRun("more")]));
        Assert.Single((reference with { Blocks = [new ThematicBreak("s.md", 1)] }).Blocks);
        Assert.Throws<ArgumentNullException>(() => new FootnoteRef("a", null!));
    }

    /// <summary>
    ///     Proves that a list is an ordinary decimal list with a period unless it says otherwise, and that a heading is numbered
    ///     and listed unless it says otherwise.
    /// </summary>
    [Fact]
    public void DocumentModel_ListAndHeading_PandocStyleDefaultsAndVariants()
    {
        // Arrange / Act
        var list = new ListBlock(true, 1, true, [], "s.md", 1);
        var fancy = list with { Numbering = ListNumbering.LowerRoman, Delimiter = ListDelimiter.TwoParens, StartNumber = 4 };
        var heading = new Heading(1, [new TextRun("h")], "h", "s.md", 1);
        var plain = heading with { Numbered = false, Listed = false };

        // Assert
        Assert.Equal((ListNumbering.Decimal, ListDelimiter.Period), (list.Numbering, list.Delimiter));
        Assert.Equal((ListNumbering.LowerRoman, ListDelimiter.TwoParens, 4), (fancy.Numbering, fancy.Delimiter, fancy.StartNumber));
        Assert.True(heading.Numbered && heading.Listed);
        Assert.False(plain.Numbered);
        Assert.False(plain.Listed);
    }

    /// <summary>
    ///     Proves that a page break is a block that carries its source and line.
    /// </summary>
    [Fact]
    public void DocumentModel_PageBreak_IsABlockWithSourceAndLine()
    {
        // Act
        Block block = new PageBreak("s.md", 12);

        // Assert
        Assert.Equal(("s.md", 12), (block.SourceName, block.Line));
        Assert.Equal(new PageBreak("s.md", 12), block);
    }

    /// <summary>
    ///     Proves that inline math keeps the TeX, the display flag, the math as typed (which is its plain text), the label, and
    ///     the line, and that two equal equations are equal.
    /// </summary>
    [Fact]
    public void DocumentModel_InlineMath_CarriesTexSourceLabelAndLine()
    {
        // Act
        IInline math = new InlineMath("E = mc^2", true, "$$E = mc^2$$ {#eq:e}") { Label = "eq:e", Line = 7 };

        // Assert
        var typed = Assert.IsType<InlineMath>(math);
        Assert.Equal(("E = mc^2", true, "eq:e", 7), (typed.Tex, typed.Display, typed.Label, typed.Line));
        Assert.Equal("$$E = mc^2$$ {#eq:e}", math.PlainText);
        Assert.Equal(new InlineMath("x", false, "$x$"), new InlineMath("x", false, "$x$"));
        Assert.Null(new InlineMath("x", false, "$x$").Label);
        Assert.Equal("a $x$ b", InlineText.ToPlainText([new TextRun("a "), new InlineMath("x", false, "$x$"), new TextRun(" b")]));
    }

    /// <summary>
    ///     Proves that a display equation is a block that carries its TeX, the math as typed, the source and line, and the label
    ///     of a numbered equation, and none for an equation without a number.
    /// </summary>
    [Fact]
    public void DocumentModel_MathBlock_IsABlockWithTexSourceLineAndLabel()
    {
        // Act
        Block block = new MathBlock("a=b", "$$a=b$$", "s.md", 4) { Label = "eq:ab" };
        var unnumbered = new MathBlock("a=b", "$$a=b$$", "s.md", 4);

        // Assert
        var math = Assert.IsType<MathBlock>(block);
        Assert.Equal(("a=b", "$$a=b$$", "s.md", 4, "eq:ab"), (math.Tex, math.Source, math.SourceName, math.Line, math.Label));
        Assert.Null(unnumbered.Label);
        Assert.NotEqual(math, unnumbered);
        Assert.Empty(unnumbered.Attributes);
    }

    /// <summary>
    ///     Proves that inline content is asked whether it holds math at any depth (inside emphasis, strong, strike-through,
    ///     superscript, subscript, a span, and a link), that text, code, and a typed note do not count, and that the plain text of
    ///     the content keeps the math as typed.
    /// </summary>
    [Fact]
    public void DocumentModel_InlineText_ContainsMath_FindsMathAtAnyDepthAndKeepsThePlainText()
    {
        // Arrange
        var math = new InlineMath("x", false, "$x$");
        IInline[] wrappers =
        [
            new Emphasis([math]),
            new Strong([new TextRun("a"), math]),
            new Strikethrough([math]),
            new Superscript([math]),
            new Subscript([math]),
            new Span("c", [math]),
            new Link("https://example.com/", [new Emphasis([math])])
        ];

        // Act / Assert
        Assert.All(wrappers, wrapper => Assert.True(InlineText.ContainsMath([new TextRun("t"), wrapper])));
        Assert.True(InlineText.ContainsMath([math]));
        Assert.False(InlineText.ContainsMath([]));
        Assert.False(InlineText.ContainsMath([new TextRun("$x$"), new CodeSpan("$x$"), new Emphasis([new TextRun("e")]), new Link("https://example.com/", [new TextRun("l")])]));
        Assert.Equal("a $x$", InlineText.ToPlainText([new TextRun("a "), new Link("https://example.com/", [math])]));
        Assert.Throws<ArgumentNullException>(() => InlineText.ContainsMath(null!));
    }
}
