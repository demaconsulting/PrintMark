using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Unit tests for the StructureTagger unit: how structure nodes become open elements of a tagged PDF file, in the
///     order the content is drawn.
/// </summary>
public class StructureTaggerTests
{
    /// <summary>
    ///     Proves that every kind of structure node maps to the matching standard structure type.
    /// </summary>
    [Fact]
    public void StructureTagger_TypeOf_EveryKind_MapsToStandardType()
    {
        // Arrange: one node of each kind
        var expected = new (StructureKind Kind, PdfStandardStructureType Type)[]
        {
            (StructureKind.Paragraph, PdfStandardStructureType.P),
            (StructureKind.List, PdfStandardStructureType.L),
            (StructureKind.ListItem, PdfStandardStructureType.LI),
            (StructureKind.Label, PdfStandardStructureType.Lbl),
            (StructureKind.ListBody, PdfStandardStructureType.LBody),
            (StructureKind.BlockQuote, PdfStandardStructureType.BlockQuote),
            (StructureKind.CodeBlock, PdfStandardStructureType.Code),
            (StructureKind.Division, PdfStandardStructureType.Div),
            (StructureKind.Link, PdfStandardStructureType.Link),
            (StructureKind.Table, PdfStandardStructureType.Table),
            (StructureKind.TableHead, PdfStandardStructureType.THead),
            (StructureKind.TableBody, PdfStandardStructureType.TBody),
            (StructureKind.TableRow, PdfStandardStructureType.TR),
            (StructureKind.TableHeaderCell, PdfStandardStructureType.TH),
            (StructureKind.TableCell, PdfStandardStructureType.TD),
            (StructureKind.Caption, PdfStandardStructureType.Caption),
            (StructureKind.Figure, PdfStandardStructureType.Figure),
            (StructureKind.Toc, PdfStandardStructureType.TOC),
            (StructureKind.TocItem, PdfStandardStructureType.TOCI),
            (StructureKind.Note, PdfStandardStructureType.Note),
            (StructureKind.Reference, PdfStandardStructureType.Reference),
            (StructureKind.Formula, PdfStandardStructureType.Formula)
        };

        // Act / Assert
        Assert.All(expected, pair => Assert.Equal(pair.Type, StructureTagger.TypeOf(new StructureNode(pair.Kind, null))));
        Assert.Equal(PdfStandardStructureType.H1, StructureTagger.TypeOf(new StructureNode(StructureKind.Heading, null, 1, outlineLevel: 1)));
    }

    /// <summary>
    ///     Proves that a heading is tagged by its outline depth and not by the level as written, so that skipped levels
    ///     do not reach the file, and that a node without a depth falls back to the written level and every level is
    ///     limited to 6.
    /// </summary>
    [Fact]
    public void StructureTagger_TypeOf_Heading_UsesOutlineDepthNotWrittenLevel()
    {
        // Arrange: a level 4 heading that is the second level of the outline, one without a depth, and an excessive depth
        var skipped = new StructureNode(StructureKind.Heading, null, headingLevel: 4, outlineLevel: 2);
        var noDepth = new StructureNode(StructureKind.Heading, null, headingLevel: 3);
        var tooDeep = new StructureNode(StructureKind.Heading, null, headingLevel: 6, outlineLevel: 9);

        // Act / Assert
        Assert.Equal(PdfStandardStructureType.H2, StructureTagger.TypeOf(skipped));
        Assert.Equal(PdfStandardStructureType.H3, StructureTagger.TypeOf(noDepth));
        Assert.Equal(PdfStandardStructureType.H6, StructureTagger.TypeOf(tooDeep));
        foreach (var (depth, type) in new[]
        {
            (1, PdfStandardStructureType.H1), (3, PdfStandardStructureType.H3), (4, PdfStandardStructureType.H4), (5, PdfStandardStructureType.H5)
        })
        {
            Assert.Equal(type, StructureTagger.TypeOf(new StructureNode(StructureKind.Heading, null, 1, outlineLevel: depth)));
        }
    }

    /// <summary>
    ///     Proves that a kind that the tagger does not know and null arguments are rejected.
    /// </summary>
    [Fact]
    public void StructureTagger_Arguments_UnknownKindAndNull_AreRejected()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var tagger = new StructureTagger(document.StructureBuilder);

        // Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => StructureTagger.TypeOf(new StructureNode((StructureKind)99, null)));
        Assert.Throws<ArgumentNullException>(() => StructureTagger.TypeOf(null!));
        Assert.Throws<ArgumentNullException>(() => new StructureTagger(null!));
        Assert.Throws<ArgumentNullException>(() => tagger.Enter(null!));
        tagger.Finish();
    }

    /// <summary>
    ///     Proves that entering a nested node opens the whole path from the outermost element, each as a child of the
    ///     one before, and that the document element is the root of them all.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_NestedNode_OpensPathOutermostFirst()
    {
        // Arrange: a list item body paragraph, three levels deep
        using var document = PdfDocument.Create();
        var tagger = new StructureTagger(document.StructureBuilder);
        var list = new StructureNode(StructureKind.List, null);
        var item = new StructureNode(StructureKind.ListItem, list);
        var body = new StructureNode(StructureKind.ListBody, item);

        // Act
        var element = tagger.Enter(body);

        // Assert: three open elements of the right types, linked as parents, below the document element
        Assert.Equal(3, tagger.OpenCount);
        Assert.Equal(PdfStandardStructureType.LBody, element.StandardType);
        Assert.Equal(PdfStandardStructureType.LI, element.Parent?.StandardType);
        Assert.Equal(PdfStandardStructureType.L, element.Parent?.Parent?.StandardType);
        Assert.Equal(PdfStandardStructureType.Document, element.Parent?.Parent?.Parent?.StandardType);
        Assert.True(element.IsOpen);
        tagger.Finish();
    }

    /// <summary>
    ///     Proves that the formula of an equation in link text is a child of the element of the link: the link stays one element
    ///     and stays open while the equation is entered, so that its clickable areas can be added after it; and that the link text
    ///     after the equation continues the same element. The formula carries the TeX as its alternative text and replacement text.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_FormulaInsideALink_IsAChildOfTheLinkElement()
    {
        // Arrange: a paragraph with link text, an equation in the link, and link text again
        using var document = PdfDocument.Create();
        var tagger = new StructureTagger(document.StructureBuilder);
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, 0, "https://example.com/");
        var formula = new StructureNode(StructureKind.Formula, link, alt: "x^2");

        // Act
        var first = tagger.Enter(link);
        var math = tagger.Enter(formula);
        var addedWhileInside = tagger.AddLinkArea(document.AddPage(new PdfRectangle(0, 0, 100, 100)), link, new PdfRectangle(1, 1, 20, 20), "https://example.com/", "x^2");
        var second = tagger.Enter(link);

        // Assert
        Assert.Equal(PdfStandardStructureType.Formula, math.StandardType);
        Assert.Same(first, math.Parent);
        Assert.Equal("x^2", math.AlternateDescription);
        Assert.Equal("x^2", math.ActualText);
        Assert.True(addedWhileInside);
        Assert.Same(first, second);
        Assert.Equal(2, tagger.OpenCount);
        tagger.Finish();
    }

    /// <summary>
    ///     Proves that entering the same node again keeps its element open and creates no new one, so that content on
    ///     several lines (and pages) belongs to one element.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_SameNodeAgain_ReusesOpenElement()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var tagger = new StructureTagger(document.StructureBuilder);
        var paragraph = new StructureNode(StructureKind.Paragraph, null);

        // Act
        var first = tagger.Enter(paragraph);
        var second = tagger.Enter(paragraph);

        // Assert
        Assert.Same(first, second);
        Assert.Equal(1, tagger.OpenCount);
        tagger.Finish();
    }

    /// <summary>
    ///     Proves that a note gets an identifier of its own (PDF/UA requires one for every note), that the element begun again
    ///     for the same node after another element took its place (a note that continues on the next page) gets the
    ///     identifier with a counter, and that an element without an identifier gets none.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_NoteNode_GetsAUniqueIdentifierEachTimeItIsBegun()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var tagger = new StructureTagger(document.StructureBuilder);
        var note = new StructureNode(StructureKind.Note, null, id: "pm-fn-1");
        var other = new StructureNode(StructureKind.Note, null, id: "pm-fn-2");
        var paragraph = new StructureNode(StructureKind.Paragraph, null);

        // Act: the note, a paragraph, the note again, another note, and the first note once more in a row
        var first = tagger.Enter(note);
        var again = tagger.Enter(note);
        tagger.Enter(paragraph);
        var second = tagger.Enter(note);
        var third = tagger.Enter(other);
        var fourth = tagger.Enter(note);

        // Assert
        Assert.Same(first, again);
        Assert.Equal("pm-fn-1", first.Id);
        Assert.Equal("pm-fn-1-2", second.Id);
        Assert.Equal("pm-fn-2", third.Id);
        Assert.Equal("pm-fn-1-3", fourth.Id);
        Assert.Null(tagger.Enter(paragraph).Id);
        tagger.Finish();
    }

    /// <summary>
    ///     Proves that moving to a sibling ends the elements that the new content is no longer inside of, keeps the
    ///     shared ancestors open, and that a child entered while its parent is open does not end the parent.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_SiblingAndChild_EndsOnlyWhatIsLeft()
    {
        // Arrange: one list with two items, and a paragraph with a link
        using var document = PdfDocument.Create();
        var tagger = new StructureTagger(document.StructureBuilder);
        var list = new StructureNode(StructureKind.List, null);
        var item1 = new StructureNode(StructureKind.ListItem, list);
        var item2 = new StructureNode(StructureKind.ListItem, list);
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, uri: "https://example.com/");

        // Act: first item, second item, then a paragraph with a link inside it
        var firstItem = tagger.Enter(item1);
        var list1 = firstItem.Parent!;
        var secondItem = tagger.Enter(item2);
        var para = tagger.Enter(paragraph);
        var linkElement = tagger.Enter(link);

        // Assert: the first item ended, the list stayed open for the second item and ended with the paragraph
        Assert.False(firstItem.IsOpen);
        Assert.False(secondItem.IsOpen);
        Assert.False(list1.IsOpen);
        Assert.True(para.IsOpen);
        Assert.True(linkElement.IsOpen);
        Assert.Same(para, linkElement.Parent);
        Assert.Equal(2, tagger.OpenCount);

        // Act: back to the paragraph text ends the link only
        Assert.Same(para, tagger.Enter(paragraph));
        Assert.False(linkElement.IsOpen);
        Assert.True(para.IsOpen);
        tagger.Finish();
        Assert.False(para.IsOpen);
        Assert.Equal(0, tagger.OpenCount);
    }

    /// <summary>
    ///     Proves that a link area can only be added while the element of the link is open, and that it is then part of
    ///     the structure.
    /// </summary>
    [Fact]
    public void StructureTagger_AddLinkArea_OpenAndClosedElement_AddsOnlyWhenOpen()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var tagger = new StructureTagger(document.StructureBuilder);
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, uri: "https://example.com/");
        var area = new PdfRectangle(72, 700, 150, 712);

        // Act / Assert: not open yet
        Assert.False(tagger.AddLinkArea(page, link, area, "https://example.com/", "example"));

        // Act / Assert: open, then closed again by entering the paragraph
        tagger.Enter(link);
        Assert.True(tagger.AddLinkArea(page, link, area, "https://example.com/", "example"));
        Assert.Single(page.GetAnnotations());
        tagger.Enter(paragraph);
        Assert.False(tagger.AddLinkArea(page, link, area, "https://example.com/", "example"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddLinkArea(null!, link, area, "u", "d"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddLinkArea(page, null!, area, "u", "d"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddLinkArea(page, link, area, null!, "d"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddLinkArea(page, link, area, "u", null!));
        tagger.Finish();
    }

    /// <summary>
    ///     Proves that finishing ends every open element so that the document can be saved.
    /// </summary>
    [Fact]
    public void StructureTagger_Finish_OpenElements_AreEndedAndDocumentCanBeSaved()
    {
        // Arrange: a document with one page, some tagged content, and elements left open
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Title");
        var tagger = new StructureTagger(document.StructureBuilder);
        var element = tagger.Enter(new StructureNode(StructureKind.Paragraph, new StructureNode(StructureKind.BlockQuote, null)));
        var content = page.BeginContent();
        using (content.Tag(element))
        {
            content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 700).ShowText("Quoted").EndText();
        }

        content.Finish();

        // Act
        Assert.Equal(3, document.StructureBuilder.OpenElementCount);
        tagger.Finish();

        // Assert: nothing is open, and saving works
        Assert.Equal(0, document.StructureBuilder.OpenElementCount);
        Assert.NotEmpty(document.ToArray());
    }

    /// <summary>
    ///     Proves that a header cell is marked as the head of its column, that a cell over several columns says how many,
    ///     and that a figure carries its alternative text, in the file that is written.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_TableAndFigureNodes_CarryScopeSpanAndAlternativeText()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Title");
        var tagger = new StructureTagger(document.StructureBuilder);
        var table = new StructureNode(StructureKind.Table, null);
        var head = new StructureNode(StructureKind.TableHead, table);
        var headRow = new StructureNode(StructureKind.TableRow, head);
        var headerCell = new StructureNode(StructureKind.TableHeaderCell, headRow);
        var body = new StructureNode(StructureKind.TableBody, table);
        var bodyRow = new StructureNode(StructureKind.TableRow, body);
        var wideCell = new StructureNode(StructureKind.TableCell, bodyRow, columnSpan: 2);
        var figure = new StructureNode(StructureKind.Figure, null, alt: "Sales by quarter");

        // Act
        tagger.Enter(headerCell);
        tagger.Enter(wideCell);
        tagger.Enter(figure);
        tagger.Finish();
        using var pdf = PdfReadback.Open(document.ToArray());

        // Assert
        Assert.Matches(new System.Text.RegularExpressions.Regex(@"/Scope\s*/Column", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Matches(new System.Text.RegularExpressions.Regex(@"/ColSpan\s+2", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Contains("Sales by quarter", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a formula node becomes a Formula element with the TeX as its alternate description and its replacement
    ///     text, inside the paragraph that holds it.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_FormulaNode_CarriesTheTexAsAlternativeAndReplacementText()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Title");
        var tagger = new StructureTagger(document.StructureBuilder);
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var formula = new StructureNode(StructureKind.Formula, paragraph, alt: "E = mc^2");

        // Act
        var element = tagger.Enter(formula);
        tagger.Finish();
        using var pdf = PdfReadback.Open(document.ToArray());

        // Assert
        Assert.Equal("E = mc^2", element.AlternateDescription);
        Assert.Equal("E = mc^2", element.ActualText);
        Assert.Contains("/S /Formula", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, read => read is { Type: "Formula", Alt: "E = mc^2" });
        Assert.Contains("/ActualText (E = mc^2)", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the clickable area of a link inside the document can only be added while the element of the link is
    ///     open, like the area of a link to an address.
    /// </summary>
    [Fact]
    public void StructureTagger_AddDestinationArea_OpenAndClosedElement_AddsOnlyWhenOpen()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var tagger = new StructureTagger(document.StructureBuilder);
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, dest: "intro");
        var area = new PdfRectangle(72, 700, 150, 712);

        // Act / Assert
        Assert.False(tagger.AddDestinationArea(page, link, area, "intro", "Introduction"));
        tagger.Enter(link);
        Assert.True(tagger.AddDestinationArea(page, link, area, "intro", "Introduction"));
        Assert.Single(page.GetAnnotations());
        Assert.Throws<ArgumentNullException>(() => tagger.AddDestinationArea(null!, link, area, "intro", "d"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddDestinationArea(page, null!, area, "intro", "d"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddDestinationArea(page, link, area, null!, "d"));
        Assert.Throws<ArgumentNullException>(() => tagger.AddDestinationArea(page, link, area, "intro", null!));
        tagger.Finish();
    }

    /// <summary>
    ///     Creates a tagged document with one page and a tagger for it.
    /// </summary>
    /// <param name="document">Receives the document.</param>
    /// <param name="tagger">Receives the tagger.</param>
    private static void StartTagged(out PdfDocument document, out StructureTagger tagger)
    {
        document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Title");
        tagger = new StructureTagger(document.StructureBuilder);
    }

    /// <summary>
    ///     Proves the cause of issue 77: a cell that is entered again after the cells after it (the continuing text of a row
    ///     that is split across pages) is the same element, not a second cell of the row, so the row keeps one cell per column.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_CellEnteredAgainInOpenRow_IsTheSameCell()
    {
        // Arrange: a row of three cells, the text of the second continuing after the third was drawn
        StartTagged(out var document, out var tagger);
        using var _ = document;
        var table = new StructureNode(StructureKind.Table, null);
        var body = new StructureNode(StructureKind.TableBody, table);
        var row = new StructureNode(StructureKind.TableRow, body);
        var cells = Enumerable.Range(1, 3).Select(_ => new StructureNode(StructureKind.TableCell, row)).ToList();
        var content = document.Pages[0].BeginContent();

        // Act
        var first = tagger.Enter(cells[0]);
        using (content.Tag(first)) { content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 700).ShowText("one").EndText(); }

        var second = tagger.Enter(cells[1]);
        using (content.Tag(second)) { content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(172, 700).ShowText("two").EndText(); }

        var third = tagger.Enter(cells[2]);
        using (content.Tag(third)) { content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(272, 700).ShowText("three").EndText(); }

        var again = tagger.Enter(cells[1]);
        using (content.Tag(again)) { content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(172, 680).ShowText("more").EndText(); }

        content.Finish();
        tagger.Finish();
        using var pdf = PdfReadback.Open(document.ToArray());

        // Assert: the same element, and a row of exactly three cells in column order
        Assert.Same(second, again);
        var elements = pdf.Elements;
        var rowAt = elements.ToList().FindIndex(element => element.Type == "TR");
        var cellElements = elements.Skip(rowAt + 1).Where(element => element.Depth == elements[rowAt].Depth + 1).ToList();
        Assert.Equal(["TD", "TD", "TD"], cellElements.Select(element => element.Type));
        Assert.Equal("one", cellElements[0].Text);
        Assert.StartsWith("two", cellElements[1].Text, StringComparison.Ordinal);
        Assert.EndsWith("more", cellElements[1].Text, StringComparison.Ordinal);
        Assert.Equal("three", cellElements[2].Text);
        Assert.DoesNotContain(pdf.AccessibilityIssues, issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.Empty(tagger.InconsistentTables());
    }

    /// <summary>
    ///     Proves that the cells that were left stay open while their row is open and end when the row is left, and that
    ///     finishing ends the cells of a row that is still open.
    /// </summary>
    [Fact]
    public void StructureTagger_Enter_LeftCells_EndWithTheirRowAndInFinish()
    {
        // Arrange: two rows of two cells
        StartTagged(out var document, out var tagger);
        using var _ = document;
        var table = new StructureNode(StructureKind.Table, null);
        var body = new StructureNode(StructureKind.TableBody, table);
        var firstRow = new StructureNode(StructureKind.TableRow, body);
        var secondRow = new StructureNode(StructureKind.TableRow, body);
        var cells = new[] { firstRow, firstRow, secondRow, secondRow }.Select(row => new StructureNode(StructureKind.TableCell, row)).ToList();

        // Act / Assert: in the first row the left cell stays open (document, table, body, row, two cells)
        tagger.Enter(cells[0]);
        tagger.Enter(cells[1]);
        Assert.Equal(6, document.StructureBuilder.OpenElementCount);

        // The second row ends the first row and its cells (document, table, body, row, one cell)
        tagger.Enter(cells[2]);
        Assert.Equal(5, document.StructureBuilder.OpenElementCount);

        // Finish ends the cell that was left in the open second row too
        tagger.Enter(cells[3]);
        Assert.Equal(6, document.StructureBuilder.OpenElementCount);
        tagger.Finish();
        Assert.Equal(0, document.StructureBuilder.OpenElementCount);
        Assert.NotEmpty(document.ToArray());
    }

    /// <summary>
    ///     Proves that the audit lists the tables whose rows span different numbers of columns, in file order, with their
    ///     place in the source, counting a spanning cell as the columns it spans, and lists nothing for tables whose rows agree.
    /// </summary>
    [Fact]
    public void StructureTagger_InconsistentTables_RowsThatDiffer_AreListedWithTheirSource()
    {
        // Arrange: a good table (a row with a spanning cell and a row with three cells), then a bad one (two cells, then three)
        StartTagged(out var document, out var tagger);
        using var _ = document;
        void Row(StructureNode section, params int[] spans)
        {
            var row = new StructureNode(StructureKind.TableRow, section);
            foreach (var span in spans)
            {
                tagger.Enter(new StructureNode(StructureKind.TableCell, row, columnSpan: span));
            }
        }

        var good = new StructureNode(StructureKind.Table, null) { SourceName = "good.md", Line = 3 };
        var bad = new StructureNode(StructureKind.Table, null) { SourceName = "bad.md", Line = 9 };

        // Act
        Row(new StructureNode(StructureKind.TableBody, good), 2, 1);
        Row(new StructureNode(StructureKind.TableBody, good), 1, 1, 1);
        var consistent = tagger.InconsistentTables();
        Row(new StructureNode(StructureKind.TableBody, bad), 1, 1);
        Row(new StructureNode(StructureKind.TableBody, bad), 1, 1, 1);
        var flagged = tagger.InconsistentTables();
        tagger.Finish();

        // Assert
        Assert.Empty(consistent);
        Assert.Equal([new TableLocation("bad.md", 9)], flagged);
    }
}
