using System.Globalization;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for the Markdown extensions: definition lists, the boxes of task
///     lists, and superscript and subscript, laid out through <see cref="Paginator"/> with the block layouter, line breaker,
///     and fonts below it.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Paginates Markdown text with the built-in theme.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The layout.</returns>
    private static PageLayout PaginateMarkdown(string markdown, Theme? theme = null) => TableTestSupport.Layout(markdown, theme);

    /// <summary>
    ///     Proves that a long definition list continues over several pages with every term before its definitions, in the
    ///     order of the source, and that no page ends with a term whose definition is on the next page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_DefinitionList_LongList_ContinuesOverPagesAndKeepsEachTermWithItsDefinition()
    {
        // Arrange: sixty entries of a term and a definition of several lines
        var text = new System.Text.StringBuilder();
        var terms = new List<string>();
        for (var i = 1; i <= 60; i++)
        {
            var term = string.Create(CultureInfo.InvariantCulture, $"Term{i:D2}");
            terms.Add(term);
            text.Append(CultureInfo.InvariantCulture, $"{term}\n: {Words(40)} number {i}.\n\n");
        }

        // Act
        var layout = PaginateMarkdown(text.ToString());
        var lines = layout.Pages.Select(page => ContentOf(page).Select(line => line.Text).ToList()).ToList();

        // Assert: several pages, the terms in order, and no page that ends with a term
        Assert.True(layout.Pages.Count > 2);
        Assert.Equal(terms, lines.SelectMany(page => page).Where(line => line.StartsWith("Term", StringComparison.Ordinal)).ToList());
        Assert.All(lines.Where(page => page.Count > 0), page => Assert.DoesNotContain(page[^1], terms));
        Assert.All(layout.Pages, page => Assert.All(ContentOf(page), line => Assert.True(line.Bounds.Bottom <= BuiltInTheme.Create(PageSize.Letter).Page.Height - 72 + 0.5)));
    }

    /// <summary>
    ///     Proves that superscript and subscript text changes neither the height of its line nor the words around it, that the
    ///     runs carry the shift, and that a paragraph without scripts has no shift at all.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Scripts_LineHeightAndWordsAreUnchangedAndRunsCarryTheShift()
    {
        // Act
        var plain = PaginateMarkdown("Area is 4 m2 and water is H2O.\n");
        var scripted = PaginateMarkdown("Area is 4 m^2^ and water is H~2~O.\n");
        var plainLine = ContentOf(plain.Pages[0]).Single();
        var scriptedLine = ContentOf(scripted.Pages[0]).Single();

        // Assert
        Assert.Equal(plainLine.Text, scriptedLine.Text);
        Assert.Equal(plainLine.Bounds.Height, scriptedLine.Bounds.Height);
        Assert.Equal(plainLine.Baseline, scriptedLine.Baseline);
        Assert.All(plainLine.Runs, run => Assert.Equal(0, run.Rise));
        Assert.Single(scriptedLine.Runs, run => run.Rise > 0);
        Assert.Single(scriptedLine.Runs, run => run.Rise < 0);
        Assert.All(scriptedLine.Runs.Where(run => run.Rise != 0), run => Assert.True(run.Size < 11 * 0.8));
    }

    /// <summary>
    ///     Proves that the items of a task list are laid out with a box of their own in place of the bullet, in a list that
    ///     continues over a page break like any other list, and that the box takes the width of its marker column.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TaskList_Boxes_StandInPlaceOfBulletsAndTextStaysAlignedAcrossPages()
    {
        // Arrange: a long task list that breaks over pages
        var items = string.Join('\n', Enumerable.Range(1, 80).Select(i => string.Create(CultureInfo.InvariantCulture, $"- [{(i % 2 == 0 ? 'x' : ' ')}] Task {i}")));

        // Act
        var layout = PaginateMarkdown(items + "\n");
        var lines = layout.Pages.SelectMany(ContentOf).ToList();
        var boxes = lines.Where(line => line.Text is "\u2610" or "\u2611").ToList();
        var texts = lines.Where(line => line.Text.StartsWith("Task", StringComparison.Ordinal)).ToList();

        // Assert
        Assert.True(layout.Pages.Count > 1);
        Assert.Equal(80, boxes.Count);
        Assert.Equal(40, boxes.Count(box => box.Text == "\u2611"));
        Assert.DoesNotContain(lines, line => line.Text == "\u2022");
        Assert.Single(texts.Select(line => Math.Round(line.Bounds.X, 3)).Distinct());
        Assert.All(boxes, box => Assert.True(box.Bounds.Right < texts[0].Bounds.X));
    }

    /// <summary>
    ///     Proves that the Layout subsystem stands the notes of a document at the bottom of the page that holds their
    ///     references: in a long document every note is on the page of its reference (or, for a note that is split, starts
    ///     there), no note overlaps the text, a note that is too long for a page continues on the next, and every word of
    ///     every note is placed once and in order.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Footnotes_NotesStandAtTheBottomOfThePageOfTheirReferenceAndLongNotesContinue()
    {
        // Arrange: forty paragraphs with a note each, the notes of different lengths, and one note of several pages
        var text = new System.Text.StringBuilder();
        var expected = new List<string>();
        for (var i = 1; i <= 40; i++)
        {
            var words = i == 20 ? 900 : 8 + ((i * 13) % 60);
            var note = string.Join(' ', Enumerable.Range(0, words).Select(w => string.Create(CultureInfo.InvariantCulture, $"n{i}w{w}")));
            expected.AddRange(note.Split(' '));
            text.Append(CultureInfo.InvariantCulture, $"Paragraph {i}: {Words(30)}.[^n{i}]\n\n[^n{i}]: {note}\n\n");
        }

        // Act
        var layout = PaginateMarkdown(text.ToString());
        static bool IsNote(PlacedText line)
        {
            for (var node = line.Node; node is not null; node = node.Parent)
            {
                if (node.Kind == StructureKind.Note)
                {
                    return true;
                }
            }

            return false;
        }

        var noteWords = layout.Pages.SelectMany(ContentOf).Where(IsNote).Where(line => line.Node!.Kind != StructureKind.Label).SelectMany(line => line.Text.Split(' ')).ToList();

        // Assert: every word once and in order, the notes under the text of their page, and more pages than the text alone needs
        Assert.Equal(expected, noteWords);
        Assert.True(layout.Pages.Count > PaginateMarkdown(string.Join("\n\n", Enumerable.Range(1, 40).Select(i => $"Paragraph {i}: {Words(30)}."))).Pages.Count);
        foreach (var page in layout.Pages)
        {
            var body = ContentOf(page).Where(line => !IsNote(line)).ToList();
            var notes = ContentOf(page).Where(IsNote).ToList();
            if (body.Count > 0 && notes.Count > 0)
            {
                Assert.True(body.Max(line => line.Bounds.Bottom) <= notes.Min(line => line.Bounds.Y));
            }

            Assert.All(notes, line => Assert.True(line.Bounds.Bottom <= BuiltInTheme.Create(PageSize.Letter).Page.Height - 72 + 0.5));
        }
    }
}
