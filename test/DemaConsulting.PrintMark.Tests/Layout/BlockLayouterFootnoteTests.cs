using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the footnote part of <see cref="BlockLayouter"/>: the numbers, the reference in the text, the note
///     that is laid out once at the full width, and the structure elements and destinations that tie them together.
/// </summary>
public class BlockLayouterFootnoteTests
{
    /// <summary>
    ///     Lays out Markdown text with a theme.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The rows in reading order.</returns>
    private static List<FlowRow> Rows(string markdown, Theme? theme = null) =>
        [.. new BlockLayouter(theme ?? LayoutTestSupport.DefaultTheme(), FontLibrary.Default).Layout(TableTestSupport.Parse(markdown).Document)];

    /// <summary>
    ///     Gets the notes of the rows in reading order.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The notes.</returns>
    private static List<FootnoteBody> Notes(IEnumerable<FlowRow> rows) => [.. rows.SelectMany(FootnoteBody.Of)];

    /// <summary>
    ///     Gets the text items of the rows of a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <returns>The items in reading order.</returns>
    private static List<RowText> Texts(FootnoteBody note) => [.. note.Rows.SelectMany(row => row.Items).OfType<RowText>()];

    /// <summary>
    ///     Gets the kinds of the structure elements from a node up to the root, innermost first.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The kinds.</returns>
    private static List<StructureKind> Chain(StructureNode? node)
    {
        var kinds = new List<StructureKind>();
        for (; node is not null; node = node.Parent)
        {
            kinds.Add(node.Kind);
        }

        return kinds;
    }

    /// <summary>
    ///     Proves that the reference is the number in a smaller size, raised above the baseline, as a link to the note
    ///     whose structure is a Reference element with a Link inside, in the paragraph.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_Reference_IsRaisedSmallNumberThatLinksToTheNote()
    {
        // Act
        var rows = Rows("Text[^1] more.\n\n[^1]: The note.\n");
        var note = Assert.Single(Notes(rows));
        var line = Assert.Single(rows.SelectMany(row => row.Items).OfType<RowText>());
        var reference = Assert.Single(line.Line.Segments, segment => segment.Style.Note is not null);

        // Assert: the number, smaller and raised, with its note, and no extra text in the line
        Assert.Equal("1", reference.Text);
        Assert.Same(note, reference.Style.Note);
        var body = LayoutTestSupport.DefaultTheme().Body.Text.Size;
        Assert.True(reference.Style.Size < body);
        Assert.True(reference.Style.Rise > 0);
        Assert.Equal("Text1 more.", line.Line.Text);
        Assert.Equal([StructureKind.Link, StructureKind.Reference, StructureKind.Paragraph], Chain(reference.Style.Link));
        Assert.Equal(note.Destination, reference.Style.Link!.Dest);
        Assert.Equal(note.ReferenceDestination, note.Rows[0].Items.OfType<RowText>().First().Line.Segments[0].Style.Link!.Dest);
    }

    /// <summary>
    ///     Proves that a note has its label first, with a link back to the reference, in a Note element, and that the
    ///     text of the note hangs after the label.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_Note_HasLabelLinkingBackAndHangingText()
    {
        // Act
        var note = Assert.Single(Notes(Rows("Text[^1].\n\n[^1]: First paragraph.\n\n    Second paragraph.\n")));
        var texts = Texts(note);
        var label = texts[0];
        var first = texts[1];
        var second = texts[2];

        // Assert: label, then the two paragraphs in the Note
        Assert.Equal("1", label.Line.Text);
        Assert.Equal([StructureKind.Label, StructureKind.Note], Chain(label.Node));
        Assert.Equal([StructureKind.Link, StructureKind.Label, StructureKind.Note], Chain(label.Line.Segments[0].Style.Link));
        Assert.Equal(note.ReferenceDestination, label.Line.Segments[0].Style.Link!.Dest);
        Assert.Equal([StructureKind.Paragraph, StructureKind.Note], Chain(first.Node));
        Assert.Equal([StructureKind.Paragraph, StructureKind.Note], Chain(second.Node));
        Assert.Same(first.Node.Parent, second.Node.Parent);
        Assert.Equal(0, label.X);
        Assert.True(first.X > label.X + label.Line.Width);
        Assert.Equal(first.X, second.X);
        Assert.Equal("First paragraph.", first.Line.Text);
        Assert.Equal("Second paragraph.", second.Line.Text);
    }

    /// <summary>
    ///     Proves that the first row of a note carries the destination that the reference goes to and no space above it, and
    ///     that the paragraphs of a note are separated by the gap of the style.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_Rows_FirstRowHasDestinationAndNoSpaceAbove()
    {
        // Act
        var note = Assert.Single(Notes(Rows("Text[^1].\n\n[^1]: One.\n\n    Two.\n")));

        // Assert
        Assert.Equal([note.Destination], note.Rows[0].Anchors);
        Assert.Equal(0, note.Rows[0].GapBefore);
        Assert.Equal(0, note.Rows[0].TopSpace);
        Assert.Null(note.Rows[1].Anchors);
        Assert.Equal(FootnoteStyle.Default.Gap, note.Rows[1].GapBefore);
        Assert.Equal(note.Rows.Sum(row => row.Height) + note.Rows[1].GapBefore, note.Height, 6);
    }

    /// <summary>
    ///     Proves that the note is laid out at the full width of the content even when the reference is deep in a list, and
    ///     that its text is the smaller note text of the theme.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_InList_NoteUsesFullWidthAndNoteTextSize()
    {
        // Act: a note with a long text, referenced from a nested list item
        var markdown = "- one\n  - two[^a]\n\n[^a]: " + LayoutTestSupport.Words(200) + "\n";
        var theme = LayoutTestSupport.DefaultTheme();
        var rows = Rows(markdown, theme);
        var note = Assert.Single(Notes(rows));

        // Assert: several lines, each within the width, at the size of the note text, from the left edge
        var lines = Texts(note).Skip(1).ToList();
        Assert.True(lines.Count > 2);
        Assert.All(lines, line => Assert.Equal(theme.GetFootnoteText().Size, line.Line.Segments[0].Style.Size));
        Assert.All(lines, line => Assert.True(line.X + line.Line.Width <= theme.Page.ContentWidth + 0.01));
        Assert.True(Texts(note)[0].X == 0);
        Assert.True(theme.GetFootnoteText().Size < theme.Body.Text.Size);
    }

    /// <summary>
    ///     Proves that a theme changes the size, color, and label of the notes and the style of the reference.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_ThemeStyle_ChangesReferenceLabelAndText()
    {
        // Arrange: a theme with its own note text, a bold reference without a link, and a label with a dot
        var baseline = LayoutTestSupport.DefaultTheme();
        var style = FootnoteStyle.Default with
        {
            Text = baseline.Body.Text with { Size = 7, Color = new Rgb(1, 2, 3) },
            Reference = new FootnoteReferenceStyle(0.5, 0.2, new Rgb(9, 8, 7), true, false),
            Label = new FootnoteLabelStyle("{n}.", 1, 0, 5)
        };
        var theme = baseline with { Markdown = baseline.Markdown with { Footnotes = style } };

        // Act
        var rows = Rows("Text[^1].\n\n[^1]: Note.\n", theme);
        var note = Assert.Single(Notes(rows));
        var reference = rows.SelectMany(row => row.Items).OfType<RowText>().Single().Line.Segments.Single(segment => segment.Style.Note is not null);
        var texts = Texts(note);

        // Assert
        Assert.Equal(baseline.Body.Text.Size * 0.5, reference.Style.Size, 6);
        Assert.Equal(new Rgb(9, 8, 7), reference.Style.Color);
        Assert.True(reference.Style.Face.Bold);
        Assert.Null(reference.Style.Link);
        Assert.Equal("1.", texts[0].Line.Text);
        Assert.Equal(0, texts[0].Line.Segments[0].Style.Rise);
        Assert.Equal(7, texts[1].Line.Segments[0].Style.Size);
        Assert.Equal(new Rgb(1, 2, 3), texts[1].Line.Segments[0].Style.Color);
        Assert.Equal(texts[0].Line.Width + 5, texts[1].X, 6);
    }

    /// <summary>
    ///     Proves that the numbers run through the whole document by default and start again in every part when the theme
    ///     says so.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_Numbering_DocumentRunsOnAndPartRestarts()
    {
        // Arrange: two parts, each with one note, laid out one after the other with the same layouter
        var document = TableTestSupport.Parse("Text[^1].\n\n[^1]: Note.\n").Document;
        var baseline = LayoutTestSupport.DefaultTheme();
        var byPart = baseline with { Markdown = baseline.Markdown with { Footnotes = FootnoteStyle.Default with { Numbering = FootnoteNumbering.Part } } };

        // Act
        var continuous = new BlockLayouter(baseline, FontLibrary.Default);
        var firstOfDocument = Notes(continuous.Continue(document, 400));
        var secondOfDocument = Notes(continuous.Continue(document, 400));
        var restarting = new BlockLayouter(byPart, FontLibrary.Default);
        var firstOfPart = Notes(restarting.Continue(document, 400));
        var secondOfPart = Notes(restarting.Continue(document, 400));

        // Assert: the numbers differ only with the theme, and the destinations stay unique in both
        Assert.Equal([1, 2], [firstOfDocument[0].Number, secondOfDocument[0].Number]);
        Assert.Equal([1, 1], [firstOfPart[0].Number, secondOfPart[0].Number]);
        Assert.NotEqual(firstOfPart[0].Destination, secondOfPart[0].Destination);
        Assert.NotEqual(firstOfPart[0].ReferenceDestination, secondOfPart[0].ReferenceDestination);
    }

    /// <summary>
    ///     Proves that every reference is a note of its own with destinations that no other note has.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_UsedTwice_GivesTwoNotesWithOwnDestinations()
    {
        // Act
        var notes = Notes(Rows("One[^a] two[^a].\n\n[^a]: Shared.\n"));

        // Assert
        Assert.Equal([1, 2], notes.Select(note => note.Number));
        Assert.Equal(2, notes.Select(note => note.Destination).Distinct().Count());
        Assert.Equal(2, notes.Select(note => note.ReferenceDestination).Distinct().Count());
        Assert.NotSame(notes[0], notes[1]);
    }

    /// <summary>
    ///     Proves that the notes are found on the rows of table cells, list items, admonitions, headings, and block quotations,
    ///     each on the row of the line that holds the reference.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_InBlocks_NotesBelongToTheRowOfTheReference()
    {
        // Act
        var rows = Rows(
            "# Head[^h]\n\n| A | B |\n|---|---|\n| cell[^c] | x |\n\n- item[^i]\n\n::: note\nbox[^b]\n:::\n\n> quote[^q]\n\n"
            + "[^h]: H.\n[^c]: C.\n[^i]: I.\n[^b]: B.\n[^q]: Q.\n");

        // Assert: five notes in reading order, each on a row that shows its own reference
        var noted = rows.Where(row => FootnoteBody.Of(row).Count > 0).ToList();
        Assert.Equal(5, noted.Count);
        Assert.Equal([1, 2, 3, 4, 5], noted.Select(row => FootnoteBody.Of(row).Single().Number));
        Assert.Equal(
            ["Head1", "cell2", "item3", "box4", "quote5"],
            noted.Select(row => row.Items.OfType<RowText>().First(item => item.Line.Segments.Any(segment => segment.Style.Note is not null)).Line.Text));
    }

    /// <summary>
    ///     Proves that the reference in a table cell is a Reference element in the cell.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_InTableCell_ReferenceIsInsideTheCell()
    {
        // Act
        var rows = Rows("| A |\n|---|\n| cell[^c] |\n\n[^c]: C.\n");
        var reference = rows.SelectMany(row => row.Items).OfType<RowText>().SelectMany(item => item.Line.Segments).Single(segment => segment.Style.Note is not null);

        // Assert
        Assert.Equal([StructureKind.Link, StructureKind.Reference, StructureKind.TableCell, StructureKind.TableRow, StructureKind.TableBody, StructureKind.Table], Chain(reference.Style.Link));
    }

    /// <summary>
    ///     Proves that a repeated table header, which is only decoration, has no notes even when its original does.
    /// </summary>
    [Fact]
    public void FootnoteBody_Of_ArtifactRow_HasNoNotes()
    {
        // Arrange: a table whose header holds a reference, with the repeated copy of its header row
        var rows = Rows("| A[^a] |\n|---|\n| x |\n\n[^a]: A.\n");
        var header = rows.First(row => FootnoteBody.Of(row).Count > 0);

        // Act and assert: the copy that the paginator repeats is an artifact
        Assert.Single(FootnoteBody.Of(header));
        Assert.Empty(FootnoteBody.Of(header with { Artifact = true }));
    }

    /// <summary>
    ///     Proves that an inline note and a note with a list and code are laid out as notes.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_InlineNoteAndBlocks_AreLaidOut()
    {
        // Act
        var notes = Notes(Rows("Text^[Inline *note*.] and[^l].\n\n[^l]: Intro.\n\n    - one\n    - two\n\n    ```\n    code\n    ```\n"));

        // Assert
        Assert.Equal("1", Texts(notes[0])[0].Line.Text);
        Assert.Equal("Inline note.", Texts(notes[0])[1].Line.Text);
        var lines = Texts(notes[1]).Select(item => item.Line.Text).ToList();
        Assert.Contains("one", lines);
        Assert.Contains("two", lines);
        Assert.Contains("code", lines);
        Assert.Contains(Texts(notes[1]), item => item.Node.Kind == StructureKind.CodeBlock && Chain(item.Node)[1] == StructureKind.Note);
    }

    /// <summary>
    ///     Proves that a note inside a note, which the parser never produces, is left out by the layout, and that a note
    ///     without content still has a row for its label.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_NestedAndEmptyNotes_AreHandled()
    {
        // Arrange: a model with a note inside a note, and a note without blocks
        var inner = new FootnoteRef("b", [LayoutTestSupport.Para("inner")]);
        var outer = new FootnoteRef("a", [LayoutTestSupport.ParaOf(new TextRun("outer"), inner)]);
        var empty = new FootnoteRef("c", []);
        var document = LayoutTestSupport.Doc(LayoutTestSupport.ParaOf(new TextRun("x"), outer, empty));

        // Act
        var rows = new BlockLayouter(LayoutTestSupport.DefaultTheme(), FontLibrary.Default).Layout(document);
        var notes = Notes(rows);

        // Assert: two notes (the nested one is gone), the outer with its text only, the empty one with its label
        Assert.Equal(2, notes.Count);
        Assert.Equal(["1", "outer"], Texts(notes[0]).Select(item => item.Line.Text));
        Assert.Equal(["2"], Texts(notes[1]).Select(item => item.Line.Text));
        Assert.True(notes[1].Height > 0);
    }

    /// <summary>
    ///     Proves that the note leaves the flow: the rows of the part hold only the line with the reference.
    /// </summary>
    [Fact]
    public void BlockLayouter_Footnote_Note_IsNotPartOfTheRowsOfThePart()
    {
        // Act
        var rows = Rows("Text[^1].\n\nNext paragraph.\n\n[^1]: A note that is not in the flow.\n");

        // Assert
        Assert.Equal(2, rows.Count);
        Assert.DoesNotContain(rows, row => row.Items.OfType<RowText>().Any(item => item.Line.Text.Contains("not in the flow", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that the height of a stretch of rows of a note leaves out the space above its first row and that a null
    ///     argument is rejected.
    /// </summary>
    [Fact]
    public void FootnoteBody_HeightOf_Stretch_LeavesOutTheSpaceAboveTheFirstRow()
    {
        // Arrange
        var rows = new[]
        {
            new FlowRow(5, 10, [], false, 0, 1),
            new FlowRow(3, 20, [], false, 0, 1),
            new FlowRow(2, 30, [], false, 0, 1)
        };

        // Act and assert
        Assert.Equal(65, FootnoteBody.HeightOf(rows, 0, 3));
        Assert.Equal(50 + 2, FootnoteBody.HeightOf(rows, 1, 3));
        Assert.Equal(0, FootnoteBody.HeightOf(rows, 2, 2));
        Assert.Throws<ArgumentNullException>(() => FootnoteBody.HeightOf(null!, 0, 0));
        Assert.Throws<ArgumentNullException>(() => FootnoteBody.Of(null!));
        Assert.Throws<ArgumentException>(() => new FootnoteBody(1, "a", "b", []));
        Assert.Throws<ArgumentNullException>(() => new FootnoteBody(1, null!, "b", rows));
    }
}
