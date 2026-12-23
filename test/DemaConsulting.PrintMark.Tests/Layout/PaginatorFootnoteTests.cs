using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the footnote pagination of <see cref="Paginator"/>: the room that the notes of a page take, a row that
///     moves to the next page with its reference, the split of a note of the first row of a page, the carry to the next
///     page, the cap on the share of a page, the notes in tables, lists, and admonitions, and the determinism of the result.
/// </summary>
public class PaginatorFootnoteTests
{
    /// <summary>
    ///     The distance in points that positions are compared with.
    /// </summary>
    private const double Epsilon = 0.01;

    /// <summary>
    ///     Lays out a Markdown text with a theme.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The layout.</returns>
    private static PageLayout Lay(string markdown, Theme? theme = null) =>
        Paginator.Paginate(TableTestSupport.Parse(markdown).Document, theme ?? DefaultTheme(), FontLibrary.Default, "Test");

    /// <summary>
    ///     Makes a theme with other settings for the footnotes.
    /// </summary>
    /// <param name="style">The footnote style.</param>
    /// <returns>The theme.</returns>
    private static Theme WithNotes(FootnoteStyle style)
    {
        var baseline = DefaultTheme();
        return baseline with { Markdown = baseline.Markdown with { Footnotes = style } };
    }

    /// <summary>
    ///     Tells whether a line of text belongs to a note: its structure element has a Note among its ancestors.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <returns><see langword="true"/> for a line of a note, its label included.</returns>
    private static bool IsNote(PlacedText text)
    {
        for (var node = text.Node; node is not null; node = node.Parent)
        {
            if (node.Kind == StructureKind.Note)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Gets the lines of the body of a page (content that is not a note).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The lines.</returns>
    private static List<PlacedText> Body(Page page) => [.. ContentOf(page).Where(text => !IsNote(text))];

    /// <summary>
    ///     Gets the lines of the notes of a page, labels included.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The lines.</returns>
    private static List<PlacedText> NoteLines(Page page) => [.. ContentOf(page).Where(IsNote)];

    /// <summary>
    ///     Gets the lines of the text of the notes of a page, labels left out.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The lines.</returns>
    private static List<PlacedText> NoteText(Page page) => [.. NoteLines(page).Where(text => text.Node!.Kind != StructureKind.Label)];

    /// <summary>
    ///     Gets the top of the footer of a page, or the bottom of the page when it has none.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The top edge in points.</returns>
    private static double FooterTop(Page page)
    {
        var footers = page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).ToList();
        return footers.Count == 0 ? page.Geometry!.Height : footers.Min(text => text.Bounds.Y);
    }

    /// <summary>
    ///     Finds the rule that separates the notes from the text: the rule in the color of the default footnote rule.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The rule, or <see langword="null"/> when the page has none.</returns>
    private static PlacedRule? Separator(Page page) =>
        page.Items.OfType<PlacedRule>().FirstOrDefault(rule => rule.Color == FootnoteRuleStyle.Default.Color && rule.Bounds.Height < 1);

    /// <summary>
    ///     Gets the names of the destinations that the references of a page link to and that the labels of its notes link back to.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The names of the notes whose reference is on the page, and the names of the references whose note label is on the page.</returns>
    private static (List<string> References, List<string> Labels) Links(Page page)
    {
        var references = new List<string>();
        var labels = new List<string>();
        foreach (var text in ContentOf(page))
        {
            foreach (var run in text.Runs.Where(run => run.Link?.Dest is not null))
            {
                (text.Node!.Kind == StructureKind.Label ? labels : references).Add(run.Link!.Dest!);
            }
        }

        return (references, labels);
    }

    /// <summary>
    ///     Writes a note of a number of words that are all different, so that a test can follow where each one went.
    /// </summary>
    /// <param name="note">The number of the note.</param>
    /// <param name="words">The number of words.</param>
    /// <returns>The words.</returns>
    private static string NoteWords(int note, int words) =>
        string.Join(' ', Enumerable.Range(0, words).Select(i => string.Create(CultureInfo.InvariantCulture, $"n{note}w{i}")));

    /// <summary>
    ///     Proves that the notes of a page stand at the bottom of the content area under a rule, below the text of the page
    ///     and above the footer, in the order of their references.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_NotesStandAtTheBottomUnderARule()
    {
        // Act: a short text with two notes
        var layout = Lay("First line.[^a]\n\nSecond line.[^b]\n\n[^a]: Note one.\n[^b]: Note two.\n");

        // Assert: one page, the notes below the text and above the footer, the rule between, labels before their text
        var page = Assert.Single(layout.Pages);
        var body = Body(page);
        var notes = NoteLines(page);
        Assert.Equal(2, body.Count);
        Assert.Equal(["1", "Note one.", "2", "Note two."], notes.Select(text => text.Text));
        var rule = Separator(page) ?? throw new InvalidOperationException("No rule above the notes.");
        Assert.True(body.Max(text => text.Bounds.Bottom) < rule.Bounds.Y);
        Assert.True(rule.Bounds.Bottom < notes.Min(text => text.Bounds.Y));
        Assert.True(notes.Max(text => text.Bounds.Bottom) <= FooterTop(page) + Epsilon);
        Assert.True(notes.Min(text => text.Bounds.Y) > body.Max(text => text.Bounds.Bottom) + 100);
        Assert.Equal(DefaultTheme().Page.ContentWidth * 0.33, rule.Bounds.Width, 0.5);
    }

    /// <summary>
    ///     Proves that a page without a note has no rule, and that the text of a document without notes is placed as before.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_NoNotes_NoRuleAndSamePlacement()
    {
        // Act
        var plain = Lay("Just text.\n");
        var noted = Lay("Just text.[^a]\n\n[^a]: Note.\n");

        // Assert: the line of text is at the same place with and without a note, and only the noted page has a rule
        Assert.Null(Separator(Assert.Single(plain.Pages)));
        Assert.NotNull(Separator(Assert.Single(noted.Pages)));
        Assert.Equal(Body(plain.Pages[0])[0].Bounds.Y, Body(noted.Pages[0])[0].Bounds.Y, 6);
    }

    /// <summary>
    ///     Proves that a line near the bottom of a page whose note does not fit moves to the next page together with its
    ///     reference, so that the note stands on the page of its reference.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_NoteThatDoesNotFit_MovesTheRowWithItsReference()
    {
        // Arrange: how many one-line paragraphs fit on the first page without notes
        const string filler = "Paragraph {0}.";
        static string Paragraphs(int count) => string.Join("\n\n", Enumerable.Range(1, count).Select(i => string.Format(CultureInfo.InvariantCulture, filler, i)));
        var count = 1;
        while (Lay(Paragraphs(count)).PageCount == 1)
        {
            count++;
        }

        var lastOnFirstPage = count - 1;

        // Act: the same paragraphs, the last that fits on the page now has a note of six lines
        var markdown = Paragraphs(lastOnFirstPage - 1) + $"\n\nParagraph {lastOnFirstPage}.[^n]\n\n[^n]: {NoteWords(1, 60)}\n";
        var layout = Lay(markdown);

        // Assert: the paragraph with the reference is on the second page with its note, and the first page has no note
        Assert.Equal(2, layout.PageCount);
        Assert.Equal(lastOnFirstPage - 1, Body(layout.Pages[0]).Count);
        Assert.Empty(NoteLines(layout.Pages[0]));
        Assert.Contains($"Paragraph {lastOnFirstPage}.", Body(layout.Pages[1])[0].Text, StringComparison.Ordinal);
        Assert.Equal(NoteWords(1, 60), string.Join(' ', NoteText(layout.Pages[1]).Select(text => text.Text)));
        var (references, labels) = Links(layout.Pages[1]);
        Assert.Single(references);
        Assert.Single(labels);
    }

    /// <summary>
    ///     Proves that the note of the first row of a page that is too long is split between lines, that the rest carries to
    ///     the top of the notes of the next page without its label, and that every word is on exactly one page.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_NoteTooLongForThePage_SplitsAndCarriesTheRest()
    {
        // Act: one reference whose note takes more than the share of a page that notes may have
        var words = NoteWords(1, 330);
        var layout = Lay($"Start.[^n]\n\n[^n]: {words}\n");

        // Assert: two pages, the first with the label and the first lines, the second with the rest and no label
        Assert.Equal(2, layout.PageCount);
        var first = NoteLines(layout.Pages[0]);
        var second = NoteLines(layout.Pages[1]);
        Assert.Equal("1", first[0].Text);
        Assert.DoesNotContain(second, text => text.Node!.Kind == StructureKind.Label);
        Assert.True(NoteText(layout.Pages[0]).Count >= 2);
        Assert.True(NoteText(layout.Pages[1]).Count >= 2);
        Assert.Equal(words, string.Join(' ', layout.Pages.SelectMany(NoteText).Select(text => text.Text)));
        Assert.Empty(Body(layout.Pages[1]));

        // The carried lines start at the top of the notes of the page: the rule, then the text, in the width of the notes
        var rule = Separator(layout.Pages[1]) ?? throw new InvalidOperationException("No rule above the carried lines.");
        Assert.True(rule.Bounds.Bottom <= second.Min(text => text.Bounds.Y));
        Assert.True(second.Max(text => text.Bounds.Bottom) <= FooterTop(layout.Pages[1]) + Epsilon);
    }

    /// <summary>
    ///     Proves that the notes of a page never take more than the share of the content area that the theme allows, and
    ///     that a note longer than the page ends up on as many pages as it needs, pages that hold only notes included.
    /// </summary>
    [Theory]
    [InlineData(0.4)]
    [InlineData(0.25)]
    [InlineData(0.1)]
    public void Paginator_Footnotes_MaxHeight_CapsTheNotesOfEveryPage(double share)
    {
        // Arrange: a short text and a note of several pages
        var theme = WithNotes(FootnoteStyle.Default with { MaxHeight = share });
        var words = NoteWords(1, 1800);

        // Act
        var layout = Lay($"Start.[^n]\n\n[^n]: {words}\n", theme);

        // Assert: every page has the rule and its notes within the share, and all the words are there once, in order
        var template = theme.Templates.Count == 0 ? null : theme.Templates[theme.Defaults.ContentTemplate];
        var content = template is null ? theme.Page.ContentHeight : template.Margins.Frame(template.Geometry, PageSide.Recto).Height;
        Assert.True(layout.PageCount > 2);
        foreach (var page in layout.Pages)
        {
            var rule = Separator(page) ?? throw new InvalidOperationException("No rule.");
            var lines = NoteLines(page);
            Assert.True(lines.Max(text => text.Bounds.Bottom) - rule.Bounds.Y <= (share * content) + 8);
            Assert.True(lines.Max(text => text.Bounds.Bottom) <= FooterTop(page) + Epsilon);
        }

        Assert.Equal(words, string.Join(' ', layout.Pages.SelectMany(NoteText).Select(text => text.Text)));
        Assert.Equal(1, layout.Pages.Count(page => NoteLines(page).Any(text => text.Node!.Kind == StructureKind.Label)));
        Assert.Contains(layout.Pages, page => Body(page).Count == 0);
    }

    /// <summary>
    ///     Proves that the split of a note leaves at least the orphan lines on the page and at least the widow lines on the next.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_Split_KeepsOrphanAndWidowLines()
    {
        // Arrange: three lines of orphans and widows, and a note that has to be split
        var baseline = DefaultTheme();
        var theme = baseline with { Typography = baseline.Typography with { Orphans = 3, Widows = 3 } };

        // Act: sweep the length of the note so that the split falls on every line of the note
        var checkedSplits = 0;
        for (var words = 250; words < 330; words += 3)
        {
            var layout = Lay($"Start.[^n]\n\n[^n]: {NoteWords(1, words)}\n", theme);
            if (layout.PageCount < 2)
            {
                continue;
            }

            var first = NoteText(layout.Pages[0]).Count;
            var second = NoteText(layout.Pages[1]).Count;
            Assert.True(first >= 3, $"{words} words: only {first} lines on the first page.");
            Assert.True(second >= 3, $"{words} words: only {second} lines on the second page.");
            checkedSplits++;
        }

        // Assert
        Assert.True(checkedSplits > 5);
    }

    /// <summary>
    ///     Proves that a note that carried over goes before the notes of the lines of the next page, so that the notes stay in
    ///     the order of their references.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_CarriedNote_StandsBeforeTheNotesOfTheNextPage()
    {
        // Act: the first note is too long for the first page, and the second is short, with its reference on the first row of the next page
        var layout = Lay($"Start.[^a]\n\n[^a]: {NoteWords(1, 330)}\n\n[^b]: {NoteWords(2, 5)}\n\nMore.[^b]\n");

        // Assert: all words of both notes are there once in the order of the notes
        Assert.Equal(
            NoteWords(1, 330) + " " + NoteWords(2, 5),
            string.Join(' ', layout.Pages.SelectMany(NoteText).Select(text => text.Text)));
        var labels = layout.Pages.SelectMany(page => NoteLines(page).Where(text => text.Node!.Kind == StructureKind.Label)).Select(text => text.Text);
        Assert.Equal(["1", "2"], labels);
    }

    /// <summary>
    ///     Proves that the notes of references in a table, a list, and an admonition stand on the page of their reference, and
    ///     that a repeated table header does not repeat the notes of the header.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_InTableListAndAdmonition_NotesStandOnThePageOfTheReference()
    {
        // Arrange: a table with a note in the header and one in each ten rows, a list item, and an admonition, with filler between
        var rows = string.Join("\n", Enumerable.Range(1, 70).Select(i => i % 10 == 0 ? $"| row {i} | cell[^r{i}] |" : $"| row {i} | cell |"));
        var definitions = string.Join("\n", new[] { 10, 20, 30, 40, 50, 60, 70 }.Select(i => $"[^r{i}]: {NoteWords(i, 12)}"));
        var markdown = $"| Name[^h] | Value |\n|---|---|\n{rows}\n\n- Item[^li]\n\n::: note\nBox[^ad]\n:::\n\n[^h]: Header note.\n[^li]: List note.\n[^ad]: Box note.\n{definitions}\n";

        // Act
        var layout = Lay(markdown);

        // Assert: every note is on exactly one page, on the page of its reference, and the header is repeated without notes
        Assert.True(layout.PageCount > 1);
        var references = new List<(int Page, string Name)>();
        var labels = new List<(int Page, string Name)>();
        for (var p = 0; p < layout.PageCount; p++)
        {
            var (pageReferences, pageLabels) = Links(layout.Pages[p]);
            references.AddRange(pageReferences.Select(name => (p, name)));
            labels.AddRange(pageLabels.Select(name => (p, name)));
        }

        Assert.Equal(10, references.Count);
        Assert.Equal(10, labels.Count);
        foreach (var (page, name) in references)
        {
            var id = name["pm:fn-".Length..];
            Assert.Equal(page, labels.Single(label => label.Name == "pm:fnref-" + id).Page);
        }

        Assert.Equal(1, layout.Pages.SelectMany(NoteText).Count(text => text.Text.Contains("Header note.", StringComparison.Ordinal)));
        Assert.True(layout.Pages.Count(page => page.Items.OfType<PlacedText>().Any(text => text.Text.Contains("Name", StringComparison.Ordinal))) > 1);
    }

    /// <summary>
    ///     Proves for many generated documents that every note is placed once, whole and in order, that the notes never
    ///     overlap the text or the footer, that the note of a line stands on the page of its line unless the line is the
    ///     first of its page, and that laying the same document out twice gives the same result.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_GeneratedDocuments_PlaceEveryNoteOnceAndInOrder()
    {
        for (var seed = 1; seed <= 24; seed++)
        {
            var random = new Random(seed);
            var (markdown, expected) = Generate(random);

            var layout = Lay(markdown);
            var again = Lay(markdown);

            // Every word of every note once, in order
            Assert.Equal(string.Join(' ', expected), string.Join(' ', layout.Pages.SelectMany(NoteText).Select(text => text.Text)));

            // Labels once and in order
            var labels = layout.Pages.SelectMany(page => NoteLines(page).Where(text => text.Node!.Kind == StructureKind.Label)).Select(text => text.Text).ToList();
            Assert.Equal(Enumerable.Range(1, expected.Count == 0 ? 0 : labels.Count).Select(n => n.ToString(CultureInfo.InvariantCulture)), labels);

            for (var p = 0; p < layout.PageCount; p++)
            {
                var page = layout.Pages[p];
                var notes = NoteLines(page);
                if (notes.Count == 0)
                {
                    continue;
                }

                // No overlap with the text above, the footer below, or the next note
                var rule = Separator(page) ?? throw new InvalidOperationException($"Seed {seed}, page {p + 1}: no rule.");
                var body = Body(page);
                Assert.True(body.Count == 0 || body.Max(text => text.Bounds.Bottom) <= rule.Bounds.Y + Epsilon, $"Seed {seed}, page {p + 1}: text under the rule.");
                Assert.True(notes.Max(text => text.Bounds.Bottom) <= FooterTop(page) + Epsilon, $"Seed {seed}, page {p + 1}: notes below the footer.");

                // The reference and its note are on one page unless the reference is on the first line of the page
                var (references, _) = Links(page);
                var firstTop = body.Count == 0 ? double.MaxValue : body.Min(text => text.Bounds.Y);
                foreach (var name in references)
                {
                    var id = name["pm:fn-".Length..];
                    var labelPage = Enumerable.Range(0, layout.PageCount).First(q => Links(layout.Pages[q]).Labels.Contains("pm:fnref-" + id));
                    var line = body.First(text => text.Runs.Any(run => run.Link?.Dest == name));
                    var onFirstLine = Math.Abs(line.Bounds.Y - firstTop) < Epsilon;
                    Assert.True(labelPage == p || (onFirstLine && labelPage > p), $"Seed {seed}: note {id} on page {labelPage + 1}, reference on page {p + 1}.");
                }
            }

            // The result is the same when the document is laid out again
            Assert.Equal(layout.PageCount, again.PageCount);
            Assert.Equal(Describe(layout), Describe(again));
        }
    }

    /// <summary>
    ///     Proves that the note of a part that is laid out after another one is numbered again when the theme says so, and
    ///     that the notes of both parts are placed.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_PartNumbering_RestartsInEveryPart()
    {
        // Arrange: two parts, a note in each
        var theme = WithNotes(FootnoteStyle.Default with { Numbering = FootnoteNumbering.Part });
        var documents = new[] { "One.[^a]\n\n[^a]: First.\n", "Two.[^a]\n\n[^a]: Second.\n" };
        var parts = documents
            .Select((text, index) => new PartInput("p" + (index + 1), index, null, index > 0, TableTestSupport.Parse(text).Document))
            .ToList();

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Parts")));

        // Assert: both labels are 1, on their own pages
        Assert.Equal(2, layout.PageCount);
        Assert.Equal(["1", "First.", "1", "Second."], layout.Pages.SelectMany(NoteLines).Select(text => text.Text));
    }

    /// <summary>
    ///     Proves that a theme with a thicker rule, another length and a gap between notes changes the strip of notes.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_RuleStyle_ChangesTheRuleAndTheGap()
    {
        // Arrange
        var rule = new FootnoteRuleStyle(new Rgb(10, 20, 30), 2, Length.Points(100), 10, 6);
        var theme = WithNotes(FootnoteStyle.Default with { Rule = rule, Gap = 9 });

        // Act
        var layout = Lay("A[^a] B[^b]\n\n[^a]: One.\n[^b]: Two.\n", theme);
        var page = Assert.Single(layout.Pages);
        var line = page.Items.OfType<PlacedRule>().Single(item => item.Color == rule.Color);
        var notes = NoteLines(page);
        var one = notes.Single(text => text.Text == "One.");
        var two = notes.Single(text => text.Text == "Two.");

        // Assert
        Assert.Equal(100, line.Bounds.Width, 6);
        Assert.Equal(2, line.Bounds.Height, 6);
        Assert.Equal(line.Bounds.Bottom + 6, one.Bounds.Y, 3);
        Assert.Equal(one.Bounds.Bottom + 9, two.Bounds.Y, 3);
    }

    /// <summary>
    ///     Proves that a rule of width 0 is not drawn and that the notes are still placed.
    /// </summary>
    [Fact]
    public void Paginator_Footnotes_ZeroWidthRule_DrawsNoRule()
    {
        // Arrange
        var theme = WithNotes(FootnoteStyle.Default with { Rule = FootnoteRuleStyle.Default with { Width = 0 } });

        // Act
        var page = Assert.Single(Lay("A[^a]\n\n[^a]: One.\n", theme).Pages);

        // Assert
        Assert.Null(Separator(page));
        Assert.Equal(2, NoteLines(page).Count);
    }

    /// <summary>
    ///     Generates a document with paragraphs, lists, tables, and admonitions with notes of different lengths.
    /// </summary>
    /// <param name="random">The random numbers.</param>
    /// <returns>The Markdown text and the words of all notes in the order of their references.</returns>
    private static (string Markdown, List<string> Words) Generate(Random random)
    {
        var text = new StringBuilder();
        var definitions = new StringBuilder();
        var words = new List<string>();
        var count = 0;

        string Reference()
        {
            count++;
            var length = random.Next(0, 4) switch { 0 => 4, 1 => 25, 2 => 70, _ => 160 };
            var note = NoteWords(count, length);
            words.AddRange(note.Split(' '));
            definitions.Append(CultureInfo.InvariantCulture, $"[^k{count}]: {note}\n");
            return $"[^k{count}]";
        }

        var blocks = random.Next(10, 40);
        for (var i = 0; i < blocks; i++)
        {
            var references = random.Next(0, 3) == 0 ? string.Concat(Enumerable.Range(0, random.Next(1, 3)).Select(_ => Reference())) : string.Empty;
            switch (random.Next(0, 6))
            {
                case 0:
                    text.Append(CultureInfo.InvariantCulture, $"- {Words(random.Next(3, 20))}{references}\n- {Words(4)}\n\n");
                    break;
                case 1:
                    text.Append(CultureInfo.InvariantCulture, $"| a | b |\n|---|---|\n| {Words(random.Next(2, 9))}{references} | x |\n| y | z |\n\n");
                    break;
                case 2:
                    text.Append(CultureInfo.InvariantCulture, $"::: note\n{Words(random.Next(5, 30))}{references}\n:::\n\n");
                    break;
                default:
                    text.Append(CultureInfo.InvariantCulture, $"{Words(random.Next(5, 90))}{references} {Words(random.Next(1, 30))}\n\n");
                    break;
            }
        }

        return (text + definitions.ToString(), words);
    }

    /// <summary>
    ///     Describes where everything is on the pages, to compare two layouts.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The description.</returns>
    private static string Describe(PageLayout layout) =>
        string.Join(
            '\n',
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>().Select(text => string.Create(CultureInfo.InvariantCulture, $"{page.Number}:{text.Bounds.X:F3},{text.Bounds.Y:F3}:{text.Text}"))));
}
