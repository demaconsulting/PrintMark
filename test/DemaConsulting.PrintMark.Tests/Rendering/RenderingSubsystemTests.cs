using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Subsystem-level tests for Rendering: documents go through layout and then through the whole rendering subsystem,
///     and the resulting PDF files are read back with the PDF library the way a consumer or an accessibility checker
///     would read them. The layout that was rendered is kept, so that the file can be compared with what layout decided.
/// </summary>
public partial class RenderingSubsystemTests
{
    /// <summary>
    ///     One run of text of the layout together with the glyphs that the file holds for it.
    /// </summary>
    /// <param name="PageIndex">The zero-based page index.</param>
    /// <param name="Line">The line of the layout the run belongs to.</param>
    /// <param name="Run">The run of the layout.</param>
    /// <param name="Expected">The text that the run is expected to draw, with the blank that ends a line of running text.</param>
    /// <param name="Letters">The glyphs of the file for the run, in drawing order.</param>
    private sealed record DrawnRun(int PageIndex, PlacedText Line, PlacedRun Run, string Expected, IReadOnlyList<PdfLetter> Letters);

    /// <summary>
    ///     Lays a document out with the given or the default theme and the title "Test".
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="theme">The theme; the default theme when omitted.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayOut(Document document, Theme? theme = null) =>
        Paginator.Paginate(document, theme ?? DefaultTheme(), FontLibrary.Default, "Test");

    /// <summary>
    ///     Renders a layout and reads the file back.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="settings">The settings; plain defaults when omitted.</param>
    /// <returns>The file read back.</returns>
    private static PdfReadback Open(PageLayout layout, RenderSettings? settings = null) =>
        PdfReadback.Open(PdfRenderer.Render(layout, settings ?? RenderingTestSupport.Settings()).Bytes);

    /// <summary>
    ///     Pairs every run of the layout with the glyphs that the file holds for it, page by page in drawing order, and
    ///     checks that the file holds no glyph beyond them.
    /// </summary>
    /// <param name="layout">The layout that was rendered.</param>
    /// <param name="pdf">The file that was read back.</param>
    /// <returns>All runs in page order and drawing order.</returns>
    private static List<DrawnRun> DrawnRuns(PageLayout layout, PdfReadback pdf)
    {
        var result = new List<DrawnRun>();
        for (var pageIndex = 0; pageIndex < layout.Pages.Count; pageIndex++)
        {
            var letters = pdf.Letters(pageIndex);
            var cursor = 0;
            foreach (var line in layout.Pages[pageIndex].Items.OfType<PlacedText>())
            {
                for (var i = 0; i < line.Runs.Count; i++)
                {
                    // A line of running text (not code) ends with a blank space glyph; header and footer lines do not
                    var endsLine = line.Role == ItemRole.Content && i == line.Runs.Count - 1 && line.Node!.Kind != StructureKind.CodeBlock;
                    var expected = line.Runs[i].Text + (endsLine ? " " : string.Empty);
                    result.Add(new DrawnRun(pageIndex, line, line.Runs[i], expected, letters.Skip(cursor).Take(expected.Length).ToList()));
                    cursor += expected.Length;
                }
            }

            Assert.Equal(letters.Count, cursor);
        }

        return result;
    }

    /// <summary>
    ///     Finds the zero-based pages on which layout placed lines of one kind of structure element.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="kind">The kind of structure element.</param>
    /// <returns>The zero-based page indexes, in page order.</returns>
    private static List<int> PagesOf(PageLayout layout, StructureKind kind) => layout.Pages
        .Where(page => page.Items.OfType<PlacedText>().Any(t => t.Node?.Kind == kind))
        .Select(page => page.Number - 1)
        .ToList();

    /// <summary>
    ///     Finds the linked text that describes a clickable area: the text of the runs of the line that the area follows.
    /// </summary>
    /// <param name="items">The items of the page, in drawing order.</param>
    /// <param name="area">The clickable area of the layout.</param>
    /// <returns>The trimmed text of the runs that belong to the link of the area.</returns>
    private static string DescriptionOf(IReadOnlyList<PlacedItem> items, PlacedLink area)
    {
        var index = 0;
        while (!ReferenceEquals(items[index], area))
        {
            index++;
        }

        var line = items.Take(index).OfType<PlacedText>().Last();
        return string.Concat(line.Runs.Where(run => ReferenceEquals(run.Link, area.Node)).Select(run => run.Text)).Trim();
    }

    /// <summary>
    ///     Joins the text of the artifact glyphs that have one subtype.
    /// </summary>
    /// <param name="artifacts">The artifact glyphs of a page.</param>
    /// <param name="subtype">The artifact subtype, <c>Header</c> or <c>Footer</c>.</param>
    /// <returns>The text of the glyphs with that subtype, in drawing order.</returns>
    private static string TextOf(IEnumerable<PdfLetter> artifacts, string subtype) =>
        string.Concat(artifacts.Where(l => RenderingReadback.ArtifactSubtype(l) == subtype).Select(l => l.Text));
    /// <summary>
    ///     Builds a document that uses every kind of block and spans several pages.
    /// </summary>
    /// <returns>The document.</returns>
    private static Document MixedDocument() => Doc(
        Head(1, "Chapter"),
        Para(Words(300)),
        Head(2, "Section"),
        ListOf(false, true, Words(20), Words(30)),
        Quote(Para(Words(40)), Para("second")),
        Code(string.Join('\n', Enumerable.Range(1, 30).Select(i => $"code line {i}"))),
        Rule(),
        ListOf(true, false, "one", "two"),
        Para(Words(500)));

    /// <summary>
    ///     Builds a document that uses every inline style, a code block with a blank line, a quotation, and a list, so
    ///     that runs differ in face, size, color, and decoration.
    /// </summary>
    /// <returns>The document.</returns>
    private static Document RichDocument() => Doc(
        Head(1, "Rich"),
        Head(3, "Deeper"),
        ParaOf(
            new TextRun("plain "),
            new Strong([new TextRun("strong ")]),
            new Emphasis([new TextRun("emphasis ")]),
            new CodeSpan("code"),
            new TextRun(" "),
            new Strikethrough([new TextRun("gone")]),
            new TextRun(" "),
            new Link("https://example.com/rich", [new TextRun("linked")])),
        Quote(Para("quoted")),
        Code("x = 1\n\ny = 2"),
        ListOf(false, true, "first item", "second item"));

    /// <summary>
    ///     Proves that a document with every kind of block is rendered as a tagged file with the matching structure types
    ///     nested the way the blocks are nested, the right text in each element, no untagged text, and no finding of the
    ///     accessibility checker, over several pages.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_MixedDocument_IsTaggedAndAccessibilityClean()
    {
        // Arrange / Act
        var layout = LayOut(MixedDocument());
        using var pdf = Open(layout);

        // Assert: one page of the file for each page of the layout, more than one
        Assert.True(layout.Pages.Count > 1);
        Assert.Equal(layout.Pages.Count, pdf.PageCount);

        // Assert: one document element holds the blocks in order (the rule is decoration and is not among them)
        var structure = RenderingReadback.Structure(pdf);
        var document = Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "Document");
        Assert.Equal(structure[0], document);
        Assert.Equal(
            ["H1", "P", "H2", "L", "BlockQuote", "Code", "L", "P"],
            document.Children.Select(RenderingReadback.TypeOf));

        // Assert: the elements hold the text of their blocks
        Assert.Equal("Chapter", RenderingReadback.FoldedText(document.Children[0]));
        Assert.Equal(Words(300), RenderingReadback.FoldedText(document.Children[1]));
        Assert.Equal("Section", RenderingReadback.FoldedText(document.Children[2]));
        Assert.Equal(string.Concat(Enumerable.Range(1, 30).Select(i => $"code line {i}")), document.Children[5].GetText().Trim());
        Assert.Equal(Words(500), RenderingReadback.FoldedText(document.Children[7]));

        // Assert: lists hold items, each with a marker and a body; the quotation holds its two paragraphs
        foreach (var list in document.Children.Where(e => RenderingReadback.TypeOf(e) == "L"))
        {
            Assert.All(list.Children, item =>
            {
                Assert.Equal("LI", RenderingReadback.TypeOf(item));
                Assert.Equal(["Lbl", "LBody"], item.Children.Select(RenderingReadback.TypeOf));
            });
        }

        var bulletList = document.Children[3];
        Assert.Equal([Words(20), Words(30)], bulletList.Children.Select(item => RenderingReadback.FoldedText(item.Children[1])));
        Assert.All(bulletList.Children, item => Assert.Equal("\u2022", RenderingReadback.FoldedText(item.Children[0])));
        var numberedList = document.Children[6];
        Assert.Equal(["1.", "2."], numberedList.Children.Select(item => RenderingReadback.FoldedText(item.Children[0])));
        Assert.Equal(["one", "two"], numberedList.Children.Select(item => RenderingReadback.FoldedText(item.Children[1])));
        var quote = document.Children[4];
        Assert.Equal(["P", "P"], quote.Children.Select(RenderingReadback.TypeOf));
        Assert.Equal([Words(40), "second"], quote.Children.Select(RenderingReadback.FoldedText));

        // Assert: all text is in an element or is page decoration, and the checker finds nothing
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the file has one page of the size of the layout for each laid-out page, for both paper sizes.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PageSizes_AreThoseOfTheLayout()
    {
        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            // Arrange / Act: a document of several pages on each paper size
            var theme = BuiltInTheme.Create(size);
            var layout = LayOut(MixedDocument(), theme);
            using var pdf = Open(layout);

            // Assert: the page count, and the media box of every page is the size of the layout
            Assert.True(layout.Pages.Count > 1);
            Assert.Equal(layout.Pages.Count, pdf.PageCount);
            for (var i = 0; i < pdf.PageCount; i++)
            {
                var box = pdf.Document.Pages[i].MediaBox;
                Assert.Equal(0, box.Left, 0.001);
                Assert.Equal(0, box.Bottom, 0.001);
                Assert.Equal(theme.Page.Width, box.Width, 0.01);
                Assert.Equal(theme.Page.Height, box.Height, 0.01);
            }
        }
    }

    /// <summary>
    ///     Proves that all text is drawn the way layout placed it: every run of the layout is in the file with its text,
    ///     in its font face and size and color, starting at its position (with the vertical axis turned), and the file
    ///     has no other text.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Text_UsesFontsSizesColorsAndPositionsOfLayout()
    {
        // Arrange: a document with runs of several faces, sizes, and colors, over several pages
        var layout = LayOut(Doc([.. RichDocument().Blocks, .. MixedDocument().Blocks]));

        // Act
        using var pdf = Open(layout);

        // Assert: each run is drawn with its own text, face, size, color, and starting point
        var runs = DrawnRuns(layout, pdf);
        Assert.True(runs.Count > 50);
        Assert.Contains(runs, r => r.Run.Face.Font.BaseFontName == "LiberationSans-Bold");
        Assert.Contains(runs, r => r.Run.Face.Font.BaseFontName == "LiberationSans-Italic");
        Assert.Contains(runs, r => r.Run.Face.Font.BaseFontName == "LiberationMono");
        foreach (var drawn in runs.Where(r => r.Expected.Length > 0))
        {
            var (run, letters) = (drawn.Run, drawn.Letters);
            Assert.Equal(drawn.Expected, string.Concat(letters.Select(l => l.Text)));
            Assert.Equal(run.X, letters[0].Origin.X, 0.01);
            Assert.Equal(layout.Setup.Height - drawn.Line.Baseline, letters[0].Origin.Y, 0.01);
            Assert.All(letters, letter =>
            {
                Assert.Equal(run.Size, letter.FontSize, 0.001);
                Assert.EndsWith("+" + run.Face.Font.BaseFontName, letter.FontName, StringComparison.Ordinal);
                Assert.Equal((run.Color.Red, run.Color.Green, run.Color.Blue), RenderingReadback.Color(letter));
            });
        }
    }

    /// <summary>
    ///     Proves that the text of a paragraph that was wrapped over many lines is extracted whole, with the words at the
    ///     end of one line apart from those at the start of the next, and that lines of code are not padded.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_WrappedText_ExtractsAsWrittenWithWordsApart()
    {
        // Arrange: a long paragraph and a code block, whose lines are all of different text
        var code = string.Join('\n', Enumerable.Range(1, 5).Select(i => $"code {i}"));
        var layout = LayOut(Doc(Para(Words(200)), Code(code)));

        // Act
        using var pdf = Open(layout);

        // Assert: the lines of the paragraph run together with one blank between words, and the code lines are not padded
        var structure = RenderingReadback.Structure(pdf);
        Assert.True(layout.Pages[0].Items.OfType<PlacedText>().Count(t => t.Node?.Kind == StructureKind.Paragraph) > 5);
        Assert.Equal(Words(200), RenderingReadback.FoldedText(Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "P")));
        Assert.Equal("code 1code 2code 3code 4code 5", Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "Code").GetText().Trim());
    }

    /// <summary>
    ///     Proves that a paragraph that runs over page breaks is one paragraph element whose content is on exactly the
    ///     pages where layout put its lines, and that a code block that does so is one code element.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_ElementsOverPageBreaks_StayOneElement()
    {
        // Arrange: a paragraph and a code block that are each longer than a page
        var codeLines = Enumerable.Range(1, 120).Select(i => $"line {i}").ToList();
        var layout = LayOut(Doc(Para(Words(1500)), Code(string.Join('\n', codeLines))));

        // Act
        using var pdf = Open(layout);

        // Assert: one element of each kind, with all its text
        Assert.True(pdf.PageCount >= 3);
        var structure = RenderingReadback.Structure(pdf);
        var paragraph = Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "P");
        var code = Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "Code");
        Assert.Equal(Words(1500), RenderingReadback.FoldedText(paragraph));
        Assert.Equal(string.Concat(codeLines), code.GetText().Trim());

        // Assert: each element has content on exactly the pages where layout placed lines of it
        var paragraphPages = PagesOf(layout, StructureKind.Paragraph);
        var codePages = PagesOf(layout, StructureKind.CodeBlock);
        Assert.True(paragraphPages.Count >= 2);
        Assert.True(codePages.Count >= 2);
        Assert.Equal(paragraphPages, paragraph.PageIndexes.Distinct().Order().ToList());
        Assert.Equal(codePages, code.PageIndexes.Distinct().Order().ToList());
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that heading levels are normalized in the tags (the first heading is level 1 and none is more than one
    ///     level deeper than the one before) while the sizes follow the level as written.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_SkippedHeadingLevels_AreNormalizedInTagsButNotInSize()
    {
        // Arrange: a document that starts at level 3, skips to 5, goes back to 3, and ends at 1
        var document = Doc(Head(3, "Third"), Head(5, "Fifth"), Head(3, "Third again"), Head(1, "First"));
        var layout = LayOut(document);

        // Act
        using var pdf = Open(layout);

        // Assert: tags H1, H2, H1, H1 on the headings in order
        var headings = RenderingReadback.Structure(pdf).Where(e => RenderingReadback.TypeOf(e) is ['H', _]).ToList();
        Assert.Equal(["H1", "H2", "H1", "H1"], headings.Select(RenderingReadback.TypeOf));
        Assert.Equal(["Third", "Fifth", "Third again", "First"], headings.Select(RenderingReadback.FoldedText));

        // Assert: the sizes are those of levels 3, 5, 3, and 1
        var theme = DefaultTheme();
        double[] expected = [theme.GetHeading(3).Text.Size, theme.GetHeading(5).Text.Size, theme.GetHeading(3).Text.Size, theme.GetHeading(1).Text.Size];
        var sizes = pdf.Lines(0).Where(l => l.Top > 60 && l.Bottom < 730).Select(l => l.FontSize).ToList();
        Assert.Equal(expected, sizes);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link that wraps over several lines is a single link element with a clickable area on each of
    ///     its lines: each area is where layout put it, opens the address, and describes the text of its line, and the
    ///     paragraph around the link keeps its text.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_WrappedLink_IsOneLinkWithAnAreaPerLine()
    {
        // Arrange: a paragraph whose link text is long enough to wrap
        var linkText = string.Join(' ', Enumerable.Repeat("linked words", 25));
        var document = Doc(ParaOf(new TextRun("Before "), new Link("https://example.com/long", [new TextRun(linkText)]), new TextRun(" after.")));
        var layout = LayOut(document);

        // Act
        using var pdf = Open(layout);

        // Assert: one annotation for each area of the layout, at the place layout gave, opening the address
        var areas = layout.Pages[0].Items.OfType<PlacedLink>().ToList();
        var links = pdf.Links(0);
        Assert.True(areas.Count >= 3);
        Assert.Equal(areas.Count, links.Count);
        var height = layout.Setup.Height;
        for (var i = 0; i < areas.Count; i++)
        {
            Assert.Equal("https://example.com/long", Assert.IsType<PdfUriAction>(links[i].Action).Uri);
            Assert.Equal(areas[i].Bounds.X, links[i].Rectangle.Left, 0.01);
            Assert.Equal(areas[i].Bounds.Right, links[i].Rectangle.Right, 0.01);
            Assert.Equal(height - areas[i].Bounds.Bottom, links[i].Rectangle.Bottom, 0.01);
            Assert.Equal(height - areas[i].Bounds.Y, links[i].Rectangle.Top, 0.01);
        }

        // Assert: each area is described by the linked text of its own line (the line that the area follows in the layout)
        var items = layout.Pages[0].Items;

        var descriptions = areas.Select(area => DescriptionOf(items, area)).ToList();
        Assert.Equal(descriptions, links.Select(l => l.Contents));
        Assert.Equal(linkText, string.Join(' ', descriptions));

        // Assert: one link element inside the paragraph holds all the areas, and the text is whole
        var structure = RenderingReadback.Structure(pdf);
        var linkElement = Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "Link");
        Assert.Equal("P", RenderingReadback.TypeOf(linkElement.Parent!));
        Assert.Equal(areas.Count, linkElement.Content.Count(c => c.Kind == PdfLogicalContentKind.Annotation));
        Assert.Equal(linkText, RenderingReadback.FoldedText(linkElement));
        Assert.Equal("Before " + linkText + " after.", RenderingReadback.FoldedText(linkElement.Parent!));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the running header and footer are on every page as pagination artifacts with their own subtype,
    ///     with the text layout gave them, and that none of their text is in the structure.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PageDecoration_IsArtifactNotStructure()
    {
        // Arrange / Act
        var layout = LayOut(MixedDocument());
        using var pdf = Open(layout);

        // Assert: on every page the header is "Test" and the footer reads "Page n of m", both as artifacts
        Assert.True(pdf.PageCount > 1);
        for (var page = 0; page < pdf.PageCount; page++)
        {
            var artifacts = pdf.Letters(page).Where(RenderingReadback.IsArtifact).ToList();
            Assert.All(artifacts, l =>
            {
                Assert.Equal("Pagination", RenderingReadback.ArtifactType(l));
            });
            Assert.Equal("Test", TextOf(artifacts, "Header"));
            Assert.Equal($"Page {page + 1} of {pdf.PageCount}", TextOf(artifacts, "Footer"));
            Assert.Equal(artifacts.Count, artifacts.Count(l => RenderingReadback.ArtifactSubtype(l) is "Header" or "Footer"));
        }

        // Assert: nothing of it is in the structure, and all other text is
        Assert.DoesNotContain("Page 1 of", RenderingReadback.Structure(pdf)[0].GetText(), StringComparison.Ordinal);
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that justified lines are drawn with the widened spaces: every word of a justified line starts where layout
    ///     computed it, every line but the last of a paragraph ends at the right margin, and the words are unchanged.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_JustifiedParagraph_DrawsFullLines()
    {
        // Arrange: a theme that justifies the body text, and a paragraph of many lines
        var theme = DefaultTheme();
        theme = theme with { Body = theme.Body with { Alignment = TextAlignment.Justify } };
        var text = Words(120);
        var layout = LayOut(Doc(Para(text)), theme);

        // Act
        using var pdf = Open(layout);

        // Assert: the lines of the file are the lines of the layout, full except the last
        var lines = pdf.Lines(0).Where(l => l.Top > 71 && l.Bottom < 721).ToList();
        Assert.True(lines.Count > 4);
        Assert.All(lines.Take(lines.Count - 1), l => Assert.Equal(theme.Page.Width - theme.Page.Margins.Right, l.Right, 1.5));
        Assert.True(lines[^1].Right < theme.Page.Width - theme.Page.Margins.Right - 20);
        Assert.Equal(text, string.Join(' ', lines.Select(l => l.Text)));

        // Assert: within a justified line every word starts at the run position plus the text before it plus the extra
        // space of each earlier space
        var justified = DrawnRuns(layout, pdf).Where(r => r.Line.ExtraSpace > 0 && r.Run.Text.Contains(' ', StringComparison.Ordinal)).ToList();
        Assert.True(justified.Count > 4);
        foreach (var drawn in justified)
        {
            var spaces = 0;
            for (var j = 1; j < drawn.Run.Text.Length; j++)
            {
                if (drawn.Run.Text[j - 1] != ' ')
                {
                    continue;
                }

                spaces++;
                var expected = drawn.Run.X + drawn.Run.Face.Measure(drawn.Run.Text[..j], drawn.Run.Size) + (spaces * drawn.Line.ExtraSpace);
                Assert.Equal(expected, drawn.Letters[j].Origin.X, 0.05);
            }
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every decoration of a document is drawn as an artifact and not as structure: each rule is drawn at
    ///     the place layout gave it, each panel and bar is covered, and each underline and strike-through line is as wide
    ///     as its run and on the right side of the baseline, and none of them is in the structure.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Decorations_AreDrawnAsArtifacts()
    {
        // Arrange: one of each decorated block, a struck-through word, and an underlined link
        var document = Doc(
            Para("before"),
            Rule(),
            Quote(Para("quoted")),
            Code("a\nb"),
            ParaOf(new TextRun("kept "), new Strikethrough([new TextRun("struck")]), new TextRun(" "), new Link("https://example.com/", [new TextRun("linked")])));
        var layout = LayOut(document);

        // Act
        using var pdf = Open(layout);

        // Assert: every rectangle of every page is an artifact of the type layout
        var rectangles = Enumerable.Range(0, pdf.PageCount).SelectMany(page => RenderingReadback.Rectangles(pdf, page)).ToList();
        Assert.NotEmpty(rectangles);
        Assert.All(rectangles, r =>
        {
            Assert.Equal("Artifact", r.Tag);
            Assert.Equal("Layout", r.ArtifactType);
        });

        // Assert: the rule of the layout is drawn exactly
        var page0 = RenderingReadback.Rectangles(pdf, 0);
        var items = layout.Pages[0].Items;
        var rule = Assert.Single(items.OfType<PlacedRule>());
        Assert.Contains(page0, r => Math.Abs(r.Left - rule.Bounds.X) < 0.01 && Math.Abs(r.Top - rule.Bounds.Y) < 0.01
            && Math.Abs(r.Width - rule.Bounds.Width) < 0.01 && Math.Abs(r.Height - rule.Bounds.Height) < 0.01);

        // Assert: the quotation bar and each row of the code panel are covered by a drawn rectangle
        var fills = items.OfType<PlacedFill>().ToList();
        Assert.True(fills.Count >= 3);
        Assert.All(fills, fill => Assert.Contains(page0, r =>
            r.Left <= fill.Bounds.X + 0.01 && r.Right >= fill.Bounds.Right - 0.01
            && r.Top <= fill.Bounds.Y + 0.01 && r.Bottom >= fill.Bounds.Bottom - 0.01));

        // Assert: the strike-through line and the underline are as wide as their runs and on the right side of the baseline
        var runs = items.OfType<PlacedText>().SelectMany(line => line.Runs.Select(run => (Line: line, Run: run))).ToList();
        var struck = Assert.Single(runs, r => r.Run.Strikethrough);
        Assert.Contains(page0, r => Math.Abs(r.Left - struck.Run.X) < 0.01 && Math.Abs(r.Width - struck.Run.Width) < 0.01
            && r.Height < 2 && r.Top < struck.Line.Baseline - 1 && r.Top > struck.Line.Bounds.Y);
        var underlined = Assert.Single(runs, r => r.Run.Underline);
        Assert.Contains(page0, r => Math.Abs(r.Left - underlined.Run.X) < 0.01 && Math.Abs(r.Width - underlined.Run.Width) < 0.01
            && r.Height < 2 && r.Top > underlined.Line.Baseline - 1);

        // Assert: none of it is in the structure, and nothing is left untagged
        Assert.DoesNotContain(RenderingReadback.Structure(pdf), e => RenderingReadback.TypeOf(e) is "Figure" or "Artifact");
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the fonts of the document are embedded as subsets of the faces that layout measured with: each
    ///     face is embedded once for the whole file, every drawn character has a glyph, and a font that no text uses is
    ///     not embedded.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Fonts_AreEmbeddedAsSubsets()
    {
        // Arrange: a document that uses several faces over several pages
        var layout = LayOut(Doc([.. RichDocument().Blocks, .. MixedDocument().Blocks]));

        // Act
        using var pdf = Open(layout);

        // Assert: the embedded fonts are exactly the faces that layout used, once each, as subsets with a subset tag
        var expectedFaces = layout.Pages.SelectMany(p => p.Items.OfType<PlacedText>()).SelectMany(t => t.Runs)
            .Select(run => run.Face.Font.BaseFontName).Distinct().Order().ToList();
        var letters = Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Letters).ToList();
        var embedded = letters.GroupBy(l => l.FontName).ToList();
        Assert.True(expectedFaces.Count >= 4);
        Assert.Equal(expectedFaces.Count, embedded.Count);
        Assert.Equal(expectedFaces, embedded.Select(g => Regex.Replace(g.Key, "^[A-Z]{6}\\+", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(5))).Order().ToList());

        // Assert: each font program is embedded in the file and is a small subset, nowhere near a whole font file
        Assert.All(embedded, g =>
        {
            var program = g.First().Font.Program;
            Assert.Equal(PdfFontProgramKind.TrueType, program?.Kind);
            Assert.InRange(program!.GetData(pdf.Document).Length, 1, 100_000);
        });

        // Assert: every drawn character has a glyph that maps back to it
        Assert.All(letters, l =>
        {
            Assert.True(l.HasUnicode);
            Assert.False(l.IsPrivateUse);
            Assert.True(l.GlyphId > 0);
        });
    }

    /// <summary>
    ///     Proves that a face that no text uses is not embedded: a document of plain text embeds only the plain face.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PlainDocument_EmbedsOnlyTheFaceItUses()
    {
        // Arrange: plain text only, with header and footer in the same face
        var layout = LayOut(Doc(Para("Plain words only.")));

        // Act: not compressed, so that the font file entries can be counted in the file
        using var pdf = Open(layout, RenderingTestSupport.Settings() with { CompressStreams = false });

        // Assert: one font file is embedded, for the one face the text uses
        Assert.Single(pdf.Letters(0).Select(l => l.FontName).Distinct());
        Assert.Single(Regex.Matches(pdf.Raw, "/FontFile2", RegexOptions.None, TimeSpan.FromSeconds(5)));
    }

    /// <summary>
    ///     Proves that rendering is deterministic on one runtime: the same layout gives the same bytes, also from
    ///     separate layouts of the same document, and the stream compression setting changes the bytes but not the
    ///     content.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_SameDocumentTwice_GivesIdenticalBytes()
    {
        // Arrange
        var theme = DefaultTheme();
        var settings = RenderingTestSupport.Settings();

        // Act: lay out twice and render each, and once more without compression
        var first = PdfRenderer.Render(Paginator.Paginate(MixedDocument(), theme, FontLibrary.Default, "T"), settings);
        var second = PdfRenderer.Render(Paginator.Paginate(MixedDocument(), theme, FontLibrary.Default, "T"), settings);
        var plain = PdfRenderer.Render(Paginator.Paginate(MixedDocument(), theme, FontLibrary.Default, "T"), settings with { CompressStreams = false });

        // Assert: identical bytes for identical input; other bytes with the same content when compression is off
        Assert.Equal(first.Bytes, second.Bytes);
        Assert.NotEqual(first.Bytes, plain.Bytes);
        using var compressedPdf = PdfReadback.Open(first.Bytes);
        using var plainPdf = PdfReadback.Open(plain.Bytes);
        Assert.Equal(compressedPdf.AllText, plainPdf.AllText);
        Assert.Equal(compressedPdf.Elements, plainPdf.Elements);
    }

    /// <summary>
    ///     Proves that every metadata field that was given reaches the information dictionary and the XMP packet for a
    ///     document that went through layout, together with the language.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Metadata_ReachesInfoAndXmp()
    {
        // Arrange: a value for every field
        var layout = LayOut(Doc(Para("text")));
        var settings = new RenderSettings("Doc title", "Me", "About it", ["x", "y z"], "nl-NL", null);

        // Act
        using var pdf = Open(layout, settings);

        // Assert: information dictionary
        var info = pdf.Document.Info;
        Assert.Equal("Doc title", info.Title);
        Assert.Equal("Me", info.Author);
        Assert.Equal("About it", info.Subject);
        Assert.Equal("x, y z", info.Keywords);

        // Assert: XMP packet
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.True(xmp.IsWellFormed);
        Assert.Equal("Doc title", xmp.Title);
        Assert.Equal(["Me"], xmp.Creators);
        Assert.Equal("About it", xmp.Description);
        Assert.Equal("x, y z", xmp.Keywords);
        Assert.Equal(["nl-NL"], xmp.Languages);

        // Assert: the document language, and no accessibility finding
        Assert.Equal("nl-NL", pdf.Document.Language);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the creation date is written to both representations when it is given and that no date is
    ///     written when it is not.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_CreationDate_IsWrittenOnlyWhenGiven()
    {
        // Arrange
        var layout = LayOut(Doc(Para("text")));
        var date = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2));

        // Act
        using var dated = Open(layout, RenderingTestSupport.Settings() with { CreationDate = date });
        using var undated = Open(layout);

        // Assert: the given date, with its offset, is in the information dictionary and in the XMP packet
        Assert.Equal(date, dated.Document.Info.CreationDate);
        Assert.Equal(date, dated.Document.GetXmpInfo()?.CreationDate);

        // Assert: without a date there is none in either place
        Assert.Null(undated.Document.Info.CreationDate);
        Assert.Null(undated.Document.Info.ModificationDate);
        Assert.Null(undated.Document.GetXmpInfo()?.CreationDate);
        Assert.Null(undated.Document.GetXmpInfo()?.ModificationDate);
    }

    /// <summary>
    ///     Proves that a modification date of its own and a document identifier reach the information dictionary, the XMP
    ///     packet, and the trailer through the subsystem, and that the file is the same when rendered twice.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_ModificationDateAndDocumentId_ReachTheFile()
    {
        // Arrange
        var layout = LayOut(Doc(Para("text")));
        var created = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2));
        var modified = new DateTimeOffset(2026, 3, 9, 10, 11, 12, TimeSpan.Zero);
        var settings = RenderingTestSupport.Settings() with
        {
            CreationDate = created,
            ModificationDate = modified,
            DocumentId = "FFEEDDCCBBAA99887766554433221100"
        };

        // Act
        using var first = Open(layout, settings);
        using var second = Open(layout, settings);

        // Assert
        Assert.Equal((created, modified), (first.Document.Info.CreationDate, first.Document.Info.ModificationDate));
        Assert.Equal(modified, first.Document.GetXmpInfo()?.ModificationDate);
        var id = Assert.IsType<DemaConsulting.PdfKit.Objects.PdfArray>(first.Document.Trailer[new DemaConsulting.PdfKit.Objects.PdfName("ID")]);
        Assert.Equal("FFEEDDCCBBAA99887766554433221100", Convert.ToHexString(Assert.IsType<DemaConsulting.PdfKit.Objects.PdfString>(id[0]).Bytes.Span));
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves that text with markup characters, control characters, and unpaired surrogates in the metadata cannot make
    ///     the XMP packet invalid, while valid characters are kept.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_MetadataText_IsEscapedSoThatXmpStaysValid()
    {
        // Arrange: markup that would close the packet, a control character, an unpaired surrogate, and a valid emoji
        var layout = LayOut(Doc(Para("text")));
        var settings = new RenderSettings(
            "<?xpacket end=\"w\"?> & <x>",
            "A\u0000u\u0008th\uD800or \uD83D\uDE00",
            "]]> </rdf:RDF>",
            ["a&b", "<c>"],
            "en",
            null);

        // Act
        using var pdf = Open(layout, settings);

        // Assert: the packet is well-formed and carries the text, minus what XML cannot hold
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.True(xmp.IsWellFormed);
        Assert.Equal("<?xpacket end=\"w\"?> & <x>", xmp.Title);
        Assert.Equal(["Author \uD83D\uDE00"], xmp.Creators);
        Assert.Equal("]]> </rdf:RDF>", xmp.Description);
        Assert.Equal("a&b, <c>", xmp.Keywords);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    private static Theme TemplateTheme(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return theme;
    }

    /// <summary>
    ///     Proves that the headings of a laid-out document become the bookmarks of the file, nested by depth, each going
    ///     to the page of its heading through a named destination.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Headings_WriteNestedBookmarksToTheirPages()
    {
        // Arrange
        var layout = LayOut(Doc(Head(1, "Alpha"), Para(Words(900)), Head(2, "Beta"), Para("Short."), Head(1, "Gamma"), Para("End.")));

        // Act
        using var pdf = Open(layout);

        // Assert
        var items = pdf.Document.Outline.Descendants().ToList();
        Assert.Equal(["Alpha", "Beta", "Gamma"], items.Select(item => item.Title).ToArray());
        Assert.Equal([0, 1, 0], items.Select(item => item.Level).ToArray());
        Assert.All(items, item => Assert.True(item.Destination?.IsResolved));
        Assert.Equal(0, items[0].PageIndex);
        Assert.Contains("Gamma", pdf.Text(items[2].PageIndex!.Value), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that pages of another size and the numbering runs of a layout reach the file: each page has its size and
    ///     the page labels that a viewer shows are those of the runs.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PageRunsAndTemplates_WriteLabelsAndPageSizes()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default: {size: letter, margins: {top: 72, bottom: 72, left: 72, right: 72}}
              wide: {inherits: default, orientation: landscape}
            """);
        var runs = new Dictionary<string, RunSpec>
        {
            ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count),
            ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
        };
        PartInput[] parts =
        [
            new("front", 0, "wide", false, Doc(Para("Front."))) { Run = "front" },
            new("body", 1, null, false, Doc(Para("Body."))) { Run = "main", Start = PartStart.Next, Restart = true }
        ];
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("T")), false, new LayoutOptions(runs, PageSide.Recto, true));

        // Act
        using var pdf = Open(layout);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Equal((792.0, 612.0), (pdf.Document.Pages[0].MediaBox.Width, pdf.Document.Pages[0].MediaBox.Height));
        Assert.Equal((612.0, 792.0), (pdf.Document.Pages[1].MediaBox.Width, pdf.Document.Pages[1].MediaBox.Height));
        Assert.Equal(["i", "1"], Enumerable.Range(0, 2).Select(i => pdf.Document.GetPageLabel(i)).ToArray());
    }

    /// <summary>
    ///     Proves that a document identified as PDF/A-3 and carrying attachments passes the PDF/A and accessibility
    ///     checks, with the attachments embedded under their names.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PdfAWithAttachments_PassesTheCheckers()
    {
        // Arrange
        var layout = LayOut(MixedDocument());
        var date = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var settings = RenderingTestSupport.Settings() with
        {
            PdfA = PdfAConformance.A3b,
            CreationDate = date,
            AttachmentDate = date,
            Attachments = [new AttachmentFile("source/a.md", System.Text.Encoding.UTF8.GetBytes("# A\n"), "text/markdown", null, PdfAssociatedFileRelationship.Source)]
        };

        // Act
        using var pdf = Open(layout, settings);

        // Assert
        Assert.Equal((3, "B"), (pdf.Document.GetXmpInfo()?.PdfA?.Part ?? 0, pdf.Document.GetXmpInfo()?.PdfA?.Conformance));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(["source/a.md"], pdf.Document.EmbeddedFiles.Select(file => file.Name).ToArray());
    }

    /// <summary>
    ///     Proves that the layers of a page template reach the file as artifacts: the watermark text is marked as a
    ///     watermark and is not part of the structure, and the file stays accessible.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PageLayers_AreArtifactsOutsideTheStructure()
    {
        // Arrange
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - {id: band, kind: rect, fill: "#102030", box: {left: 0, right: 0, top: 0, height: 20}}
                  - {id: mark, kind: watermark, text: DRAFT, rotate: 45, opacity: 0.2, z: over}
            """);
        var layout = Paginator.Paginate([new PartInput("a", 0, null, false, Doc(Para("Body text.")))], theme, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("T")));

        // Act
        using var pdf = Open(layout);

        // Assert
        var watermark = pdf.Letters(0).Where(letter => RenderingReadback.ArtifactSubtype(letter) == "Watermark").ToList();
        Assert.Equal("DRAFT", string.Concat(watermark.Select(letter => letter.Text)));
        Assert.DoesNotContain(RenderingReadback.Structure(pdf), element => RenderingReadback.FoldedText(element).Contains("DRAFT", StringComparison.Ordinal));
        Assert.Contains(RenderingReadback.Rectangles(pdf, 0), rectangle => rectangle.Width > 600 && rectangle.ArtifactType == "Layout");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that text laid out with kerning is drawn with the widths that layout measured: a kerned word occupies
    ///     exactly the width of its run.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_KernedLayout_DrawsTheMeasuredWidths()
    {
        // Arrange
        var fonts = new FontLibrary(kerning: true);
        var layout = Paginator.Paginate(Doc(Para("AVATAR")), DefaultTheme(), fonts, "T");
        var run = ContentOf(layout.Pages[0])[0].Runs[0];

        // Act
        using var pdf = Open(layout);

        // Assert
        var letters = pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text) && !RenderingReadback.IsArtifact(l)).ToList();
        var drawn = letters[^1].Origin.X + run.Face.Font.MeasureWidth(letters[^1].Text!, run.Size, false) - letters[0].Origin.X;
        Assert.Equal(run.Width, drawn, 0.01);
        Assert.True(run.Width < FontLibrary.Default.Resolve("Liberation Sans", false, false).Measure("AVATAR", run.Size) - 0.05);
    }

    /// <summary>
    ///     Proves for every glyph of a kerned word that its drawn position is the one that layout measured: the start
    ///     of a glyph is the width of the text up to and including it, less its own advance.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_KernedLayout_PlacesEveryGlyphWhereLayoutMeasured()
    {
        // Arrange
        var fonts = new FontLibrary(kerning: true);
        var layout = Paginator.Paginate(Doc(Para("AVATAR")), DefaultTheme(), fonts, "T");
        var run = ContentOf(layout.Pages[0])[0].Runs[0];

        // Act
        using var pdf = Open(layout);

        // Assert: the glyphs of the word, in order, each at the measured distance from the start of the run
        var letters = pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text) && !RenderingReadback.IsArtifact(l)).Take(run.Text.Length).ToList();
        Assert.Equal(run.Text.Length, letters.Count);
        for (var i = 0; i < letters.Count; i++)
        {
            var upTo = run.Face.Measure(run.Text[..(i + 1)], run.Size);
            var own = run.Face.Measure(run.Text[i..(i + 1)], run.Size);
            Assert.Equal(run.X + upTo - own, letters[i].Origin.X, 0.01);
        }
    }

    /// <summary>
    ///     Proves that the embedded subset holds only the glyphs that the document uses: the font program of a document
    ///     of two letters is smaller than that of a document that uses the whole alphabet in the same face.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Fonts_SubsetExcludesGlyphsThatNoTextUses()
    {
        // Arrange: the same face, with two letters in one document and the whole alphabet in the other
        var small = LayOut(Doc(Para("ab")));
        var large = LayOut(Doc(Para("abcdefghijklmnopqrstuvwxyz ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789")));

        // Act
        using var smallPdf = Open(small);
        using var largePdf = Open(large);

        // Assert: both use one face, and the font program with fewer glyphs is smaller
        static int ProgramSize(PdfReadback pdf) => pdf.Letters(0)
            .Where(l => !RenderingReadback.IsArtifact(l))
            .Select(l => l.Font.Program!.GetData(pdf.Document).Length)
            .Distinct()
            .Single();
        var smallSize = ProgramSize(smallPdf);
        var largeSize = ProgramSize(largePdf);
        Assert.True(smallSize < largeSize, $"The subset for two letters ({smallSize} bytes) must be smaller than the subset for the alphabet ({largeSize} bytes).");
        Assert.Equal(["a", "b"], smallPdf.Letters(0).Where(l => !RenderingReadback.IsArtifact(l) && !string.IsNullOrEmpty(l.Text) && char.IsLetter(l.Text[0])).Select(l => l.Text!).ToArray());
    }

    /// <summary>
    ///     Proves that each PDF/A-3 level that is asked for is identified next to the PDF/UA identification, and that the
    ///     file passes both checkers.
    /// </summary>
    [Theory]
    [InlineData(PdfAConformance.A3a, "A")]
    [InlineData(PdfAConformance.A3b, "B")]
    [InlineData(PdfAConformance.A3u, "U")]
    public void RenderingSubsystem_Render_PdfALevels_AreIdentifiedWithPdfUa(PdfAConformance level, string letter)
    {
        // Arrange
        var layout = LayOut(MixedDocument());

        // Act
        using var pdf = Open(layout, RenderingTestSupport.Settings() with { PdfA = level });

        // Assert
        var info = pdf.Document.GetXmpInfo();
        Assert.Equal((3, letter), (info?.PdfA?.Part ?? 0, info?.PdfA?.Conformance));
        Assert.Equal(1, info?.PdfUaPart);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a document without a PDF/A level carries no PDF/A identification but still the PDF/UA one.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_NoPdfALevel_IdentifiesPdfUaOnly()
    {
        // Arrange / Act
        using var pdf = Open(LayOut(Doc(Para("Plain."))));

        // Assert
        Assert.Null(pdf.Document.GetXmpInfo()?.PdfA);
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
    }

    /// <summary>
    ///     Proves that asking for PDF/A together with empty signature fields is an error and that the file then makes no
    ///     PDF/A claim, because an empty field has no appearance and the file could not conform.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PdfAWithSignatureFields_IsAnErrorWithoutPdfAClaim()
    {
        // Arrange
        var cell = new StructureNode(StructureKind.TableCell, new StructureNode(StructureKind.TableRow, new StructureNode(StructureKind.Table, null)));
        var layout = RenderingTestSupport.Layout([new PlacedSignatureField(new Area(100, 200, 150, 30), "Signer-1", cell)]);

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out var rendered, RenderingTestSupport.Settings() with { PdfA = PdfAConformance.A3u });

        // Assert
        var error = Assert.Single(rendered.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.SignatoryProblem), (error.Severity, error.Code));
        Assert.Null(pdf.Document.GetXmpInfo()?.PdfA);
    }

    /// <summary>
    ///     Proves that every attachment is embedded under its name with its media type, description, relationship, a
    ///     valid checksum, and the fixed date of the settings as creation and modification date.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Attachments_WriteMetadataChecksumAndFixedDate()
    {
        // Arrange
        var date = new DateTimeOffset(2026, 11, 30, 12, 30, 15, TimeSpan.Zero);
        var content = System.Text.Encoding.UTF8.GetBytes("# A\n");
        var settings = RenderingTestSupport.Settings() with
        {
            PdfA = PdfAConformance.A3b,
            AttachmentDate = date,
            Attachments = [new AttachmentFile("source/a.md", content, "text/markdown", "The source of the document", PdfAssociatedFileRelationship.Source)]
        };

        // Act
        using var pdf = Open(LayOut(Doc(Para("Text."))), settings);

        // Assert
        var file = Assert.Single(pdf.Document.EmbeddedFiles);
        Assert.Equal(("source/a.md", "text/markdown", "The source of the document", "Source"), (file.Name, file.MediaType, file.Description, file.Relationship?.ToString()));
        Assert.Equal((date, date), (file.CreationDate, file.ModificationDate));
        Assert.True(file.VerifyCheckSum());
        Assert.Equal(content, file.GetBytes().ToArray());
    }

    /// <summary>
    ///     Builds the layout of the link tests: a link to a heading on a later page, and a link to a destination that
    ///     the document does not have.
    /// </summary>
    /// <returns>The layout.</returns>
    private static PageLayout LinkLayout()
    {
        var good = new Link(string.Empty, [new TextRun("to Beta")]) { Destination = "s1#beta" };
        var bad = new Link(string.Empty, [new TextRun("to nothing")]) { Destination = "s1#missing" };
        return LayOut(Doc(
            ParaOf(good, new TextRun(" and "), bad),
            Para(Words(900)),
            new Heading(1, [new TextRun("Beta")], "beta", Source, 1) { Anchor = "beta", Destination = "s1#beta" },
            Para("End.")));
    }

    /// <summary>
    ///     Proves that a link to a heading becomes a clickable area that goes to the named destination of the heading on
    ///     its later page.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_InternalLinks_GoToDestinationsOnTheirPages()
    {
        // Arrange / Act
        using var pdf = Open(LinkLayout());

        // Assert: one working link, to the resolved destination on a later page
        var link = Assert.Single(pdf.Links(0));
        var destination = Assert.IsType<PdfGoToAction>(link.Action).Destination;
        Assert.Equal("s1#beta", destination?.Name);
        Assert.True(destination?.IsResolved);
        Assert.True(destination?.PageIndex > 0);
        Assert.Contains("Beta", pdf.Text(destination.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link to a destination that the document does not have is reported as a warning and written as
    ///     text without a link.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_UnresolvedLinks_AreReportedAndWrittenAsText()
    {
        // Arrange / Act
        var rendered = PdfRenderer.Render(LinkLayout(), RenderingTestSupport.Settings());
        using var pdf = PdfReadback.Open(rendered.Bytes);

        // Assert: one warning that names the destination, the text is kept, and only the working link exists
        var warning = Assert.Single(rendered.Diagnostics, d => d.Code == DiagnosticCodes.LinkNotWritten);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("s1#missing", warning.Message, StringComparison.Ordinal);
        Assert.Contains("to nothing", pdf.Text(0), StringComparison.Ordinal);
        Assert.Single(pdf.Links(0));
    }
    /// <summary>
    ///     Proves that an empty signature field is added at every signature line that layout marks, and that each one is
    ///     reachable through the structure as a form element.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_SignatureFields_AreWidgetsWithFormElements()
    {
        // Arrange: two signature lines in the cells of one table row
        var table = new StructureNode(StructureKind.Table, null);
        var row = new StructureNode(StructureKind.TableRow, table);
        var first = new StructureNode(StructureKind.TableCell, row);
        var second = new StructureNode(StructureKind.TableCell, row);
        var layout = RenderingTestSupport.Layout([
            new PlacedSignatureField(new Area(100, 200, 150, 30), "Signer-1", first),
            new PlacedSignatureField(new Area(300, 200, 150, 30), "Signer-2", second)]);

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out var rendered);

        // Assert: two widgets at the rectangles of the layout, two form elements, and no finding
        var widgets = pdf.Document.Pages[0].GetAnnotations().Where(annotation => annotation.Subtype?.Value == "Widget").ToList();
        Assert.Equal([100, 300], widgets.Select(widget => Math.Round(widget.Rectangle.Left)).ToArray());
        Assert.Equal(2, RenderingReadback.Structure(pdf).Count(element => RenderingReadback.TypeOf(element) == "Form"));
        Assert.Empty(rendered.Diagnostics);
    }

    /// <summary>
    ///     Proves that a figure is drawn as a figure element with its alternative text, that a picture without an element
    ///     is an artifact, and that the file stays accessible.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Figures_HaveAlternativeTextOrAreArtifacts()
    {
        // Arrange
        var figure = new StructureNode(StructureKind.Figure, null, alt: "Build pipeline");
        var caption = new StructureNode(StructureKind.Caption, null);
        var image = PdfImage.FromPng(TestImages.Png(40, 20));
        var layout = RenderingTestSupport.Layout([
            new PlacedImage(new Area(72, 100, 200, 100), image, figure),
            RenderingTestSupport.Line(caption, 210, 0, RenderingTestSupport.Run("Figure 1: Build pipeline")),
            new PlacedImage(new Area(72, 300, 100, 50), image, null)]);

        // Act
        using var pdf = RenderingTestSupport.Render(layout, out _);

        // Assert: the figure has its description, the caption is an element beside it and after it, and one picture is an artifact
        var elements = RenderingReadback.Structure(pdf);
        var figures = elements.Where(element => RenderingReadback.TypeOf(element) == "Figure").ToList();
        Assert.Equal("Build pipeline", Assert.Single(figures).AlternateDescription);
        var captionElement = Assert.Single(elements, element => RenderingReadback.TypeOf(element) == "Caption");
        Assert.Equal("Figure 1: Build pipeline", RenderingReadback.FoldedText(captionElement));
        Assert.Equal(figures[0].Depth, captionElement.Depth);
        Assert.True(elements.ToList().IndexOf(figures[0]) < elements.ToList().IndexOf(captionElement));
        Assert.Equal(2, pdf.Operators(0).Count(op => op == "Do"));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a Markdown table is tagged as a table with head, body, rows, and cells (also an empty one), that
    ///     its header cells head their columns, that a cell that spans columns records the span, and that its fills and
    ///     borders are artifacts.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Tables_AreTaggedWithHeadsSpansAndArtifactBorders()
    {
        // Arrange
        const string markdown = "# Tables\n\nTable: Results\n\n| Name | Qty |\n|:--|--:|\n| apple | 3 |\n| pear |  |\n\n"
            + "+-----+-----+\n| a   | b   |\n+=====+=====+\n| wide      |\n+-----+-----+\n";

        // Act
        var bytes = new PrintMarkCompiler().Compile([new MarkdownSource("t.md", markdown)], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: the structure types, the empty cell, the column scope, and the span
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var types = RenderingReadback.Structure(pdf).Select(RenderingReadback.TypeOf).ToList();
        Assert.Equal(2, types.Count(type => type == "Table"));
        Assert.Contains("THead", types);
        Assert.Contains("TBody", types);
        Assert.Equal(4, types.Count(type => type == "TH"));
        Assert.True(types.Count(type => type == "TD") >= 5);
        Assert.Matches(new Regex(@"/Scope\s*/Column", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Matches(new Regex(@"/ColSpan\s+2", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);

        // Assert: fills and borders are layout artifacts, and the file is accessible
        Assert.All(RenderingReadback.Rectangles(pdf, 0), rectangle => Assert.Equal("Layout", rectangle.ArtifactType));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a table of contents and a list of tables are tagged as tables of contents whose entries are items
    ///     with links to the places they name, for a project compiled end to end.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_TableOfContents_IsTaggedWithItemsAndLinks()
    {
        // Arrange: a project with a table of contents and a list of tables
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# Intro\n\nText.\n\n## Scope\n\nTable: Results\n\n| a |\n|---|\n| 1 |\n");
        folder.WriteText("printmark.yaml", "printmark: 1\ntoc: {depth: 2}\nparts:\n  - {id: toc, kind: toc}\n  - {id: lot, kind: list-of-tables}\n  - {id: body, files: [a.md]}\n");
        var project = PrintMarkProject.Load(folder.Scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out _);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: two tables of contents, items with a link each, and no finding
        var elements = pdf.Elements;
        Assert.Equal(2, elements.Count(element => element.Type == "TOC"));
        var items = elements.Where(element => element.Type == "TOCI").ToList();
        Assert.Equal(3, items.Count);
        for (var i = 0; i < elements.Count; i++)
        {
            if (elements[i].Type == "TOCI")
            {
                Assert.Equal("Link", elements[i + 1].Type);
            }
        }

        Assert.True(Enumerable.Range(0, pdf.PageCount).Sum(page => pdf.Links(page).Count) >= 3);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the variants of page layer decoration through the subsystem: a picture and a text block are artifacts
    ///     clipped to their box, opacity and rotation are applied, and a layer behind the content is drawn before it and
    ///     one in front of it after it.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PageLayerVariants_AreArtifactsWithOpacityRotationAndOrder()
    {
        // Arrange: a rotated translucent picture behind the body, a translucent text block in front of it
        var image = PdfImage.FromPng(TestImages.Png(40, 20));
        var picture = new PlacedPicture(new Area(100, 100, 200, 100), false, 0.5, 30, image, new Area(100, 100, 200, 100));
        var frontLine = new PlacedText(new Area(100, 300, 200, 20), 315, [RenderingTestSupport.Run("Front", 100)], 0, ItemRole.Decoration, null);
        var block = new PlacedTextBlock(new Area(100, 300, 200, 20), true, 0.3, 0, [frontLine], false);
        var body = RenderingTestSupport.Line(new StructureNode(StructureKind.Paragraph, null), 400, 0, RenderingTestSupport.Run("Body"));

        // Act
        using var pdf = RenderingTestSupport.Render(RenderingTestSupport.Layout([body, picture, block]), out _);

        // Assert: clipped, translucent, and the picture's image is drawn inside an artifact sequence
        var operators = pdf.Operators(0);
        Assert.Equal(2, operators.Count(op => op == "W"));
        Assert.Equal(2, operators.Count(op => op == "gs"));
        var imageIndex = operators.ToList().IndexOf("Do");
        var beforeImage = operators.Take(imageIndex).ToList();
        Assert.True(beforeImage.LastIndexOf("BDC") > beforeImage.LastIndexOf("EMC"));

        // Assert: rotated by 30 degrees
        var matrices = pdf.Document.Pages[0].GetContentOperations().Where(operation => operation.Operator == "cm")
            .Select(operation => operation.Operands.Select(operand => ((DemaConsulting.PdfKit.Objects.PdfNumber)operand).ToDouble()).ToArray()).ToList();
        Assert.Contains(matrices, m => Math.Abs(m[0] - Math.Cos(Math.PI / 6)) < 0.001 && Math.Abs(m[1] - Math.Sin(Math.PI / 6)) < 0.001);

        // Assert: the body comes before the layer in front, and the layer text is an artifact
        var letters = pdf.Letters(0);
        var text = string.Concat(letters.Select(letter => letter.Text));
        Assert.True(text.IndexOf("Body", StringComparison.Ordinal) < text.IndexOf("Front", StringComparison.Ordinal));
        Assert.Equal("Front", string.Concat(letters.Where(RenderingReadback.IsArtifact).Select(letter => letter.Text)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Lays a heading, a paragraph with a strong run and a run that sets its spacing back to zero, a code block, and a
    ///     footer out, with letter spacing on the body text, the heading, and the footer.
    /// </summary>
    /// <param name="body">The letter spacing of the body text as the theme writes it.</param>
    /// <param name="heading">The letter spacing of the level 1 heading as the theme writes it.</param>
    /// <param name="footer">The letter spacing of the footer as the theme writes it.</param>
    /// <returns>The layout.</returns>
    private static PageLayout SpacedLayout(string body, string heading, string footer)
    {
        var theme = TemplateTheme(
            "styles:\n  body: {letter-spacing: " + body + "}\n  h1: {letter-spacing: " + heading + "}\n  furn: {letter-spacing: " + footer + "}\n"
            + "  spans:\n    tight: {letter-spacing: 0}\n"
            + "page-templates:\n  default:\n    footer: {all: {left: \"Rev {page}\", center: none, right: none}}\n");
        var document = Doc(
            Head(1, "Alpha Grove"),
            ParaOf(new TextRun("Orchard rows run "), new Strong([new TextRun("north")]), new TextRun(" and "), new Span("tight", [new TextRun("south")]), new TextRun(" fields.")),
            Code("let x = 1"));
        return LayOut(document, theme);
    }

    /// <summary>
    ///     Proves through the whole subsystem that a document with letter spacing is drawn the way layout measured it, for
    ///     a positive and a negative spacing: every glyph of a spaced run in the heading, the paragraph, and the footer
    ///     stands the measured width of the text before it plus the spacing of each glyph before it from the run start.
    /// </summary>
    /// <param name="body">The letter spacing of the body text as the theme writes it.</param>
    /// <param name="heading">The letter spacing of the level 1 heading as the theme writes it.</param>
    /// <param name="footer">The letter spacing of the footer as the theme writes it.</param>
    [Theory]
    [InlineData("0.6", "2pt", "0.3")]
    [InlineData("-0.3", "-1pt", "-0.2")]
    public void RenderingSubsystem_CharacterSpacing_PlacesEveryGlyphWhereLayoutMeasured(string body, string heading, string footer)
    {
        // Arrange
        var layout = SpacedLayout(body, heading, footer);

        // Act
        using var pdf = Open(layout);

        // Assert: glyph by glyph, the measured width of the text before it plus the spacing of every glyph before it
        var spaced = DrawnRuns(layout, pdf).Where(drawn => drawn.Run.LetterSpacing != 0 && drawn.Run.Text.Length > 3).ToList();
        Assert.True(spaced.Count >= 4);
        Assert.Contains(spaced, drawn => drawn.Line.Role == ItemRole.Footer);
        Assert.Contains(spaced, drawn => drawn.Line.Node?.Kind == StructureKind.Heading);
        Assert.All(spaced, drawn => Assert.Equal(body[0] == '-' ? -1 : 1, Math.Sign(drawn.Run.LetterSpacing)));
        foreach (var drawn in spaced)
        {
            var run = drawn.Run;
            for (var i = 0; i < run.Text.Length; i++)
            {
                Assert.Equal(run.X + run.Face.Measure(run.Text[..i], run.Size) + (i * run.LetterSpacing), drawn.Letters[i].Origin.X, 0.02);
            }
        }
    }

    /// <summary>
    ///     Proves through the whole subsystem that the letter spacing of a run does not reach other runs: every glyph of a
    ///     run without spacing (the run in the paragraph between spaced runs and the code block) stands where its text
    ///     measures, and the spacing is set and put back to zero once for each spaced run, in the order of the runs on the
    ///     page.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_CharacterSpacing_DoesNotSpacePlainRuns()
    {
        // Arrange
        var layout = SpacedLayout("0.6", "2pt", "0.3");

        // Act
        using var pdf = Open(layout);

        // Assert: runs without spacing, among them the run in the paragraph between spaced runs, are not spaced
        var runs = DrawnRuns(layout, pdf);
        var plain = runs.Where(drawn => drawn.Run.LetterSpacing == 0).ToList();
        Assert.Contains(plain, drawn => drawn.Line.Node?.Kind == StructureKind.CodeBlock);
        Assert.Contains(plain, drawn => drawn.Run.Text == "south");
        foreach (var drawn in plain)
        {
            for (var i = 0; i < drawn.Run.Text.Length; i++)
            {
                Assert.Equal(drawn.Run.X + drawn.Run.Face.Measure(drawn.Run.Text[..i], drawn.Run.Size), drawn.Letters[i].Origin.X, 0.02);
            }
        }

        // Assert: as a supplement, set to the value of the run and back to zero, per spaced run, in page order
        var expected = runs.Where(drawn => drawn.Run.LetterSpacing != 0).SelectMany(drawn => new[] { drawn.Run.LetterSpacing, 0.0 }).ToList();
        var actual = pdf.Document.Pages[0].GetContentOperations().Where(operation => operation.Operator == "Tc")
            .Select(operation => ((DemaConsulting.PdfKit.Objects.PdfNumber)Assert.Single(operation.Operands)).ToDouble()).ToList();
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i], actual[i], 0.0005);
        }
    }

    /// <summary>
    ///     Proves through the whole subsystem that the words of text with letter spacing read as written, in the
    ///     structure, for a positive and a negative spacing, and that the file passes the accessibility checker.
    /// </summary>
    /// <param name="body">The letter spacing of the body text as the theme writes it.</param>
    /// <param name="heading">The letter spacing of the level 1 heading as the theme writes it.</param>
    /// <param name="footer">The letter spacing of the footer as the theme writes it.</param>
    [Theory]
    [InlineData("0.6", "2pt", "0.3")]
    [InlineData("-0.3", "-1pt", "-0.2")]
    public void RenderingSubsystem_CharacterSpacing_KeepsTheWordsAsWritten(string body, string heading, string footer)
    {
        // Arrange
        var layout = SpacedLayout(body, heading, footer);

        // Act
        using var pdf = Open(layout);

        // Assert: the words read as written, in the structure, and the file is accessible
        var structure = RenderingReadback.Structure(pdf);
        Assert.Equal("Orchard rows run north and south fields.", RenderingReadback.FoldedText(Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "P")));
        Assert.Contains("Alpha Grove", RenderingReadback.FoldedText(Assert.Single(structure, e => RenderingReadback.TypeOf(e) == "H1")), StringComparison.Ordinal);
        Assert.Equal("Rev 1", PdfReadback.Fold(TextOf(pdf.Letters(0).Where(RenderingReadback.IsArtifact), "Footer")));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves through the whole subsystem that a justified paragraph with letter spacing still fills its lines: every
    ///     line but the last ends at the right margin, every word starts where the run position, the text before it, the
    ///     spacing of the glyphs before it, and the extra space of each earlier space put it, and the words are unchanged.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_CharacterSpacing_JustifiedParagraphStillFillsTheLines()
    {
        // Arrange: a justified body with letter spacing and a paragraph of many lines
        var theme = TemplateTheme("styles:\n  body: {letter-spacing: 0.5}\n");
        theme = theme with { Body = theme.Body with { Alignment = TextAlignment.Justify } };
        var text = Words(120);
        var layout = LayOut(Doc(Para(text)), theme);

        // Act
        using var pdf = Open(layout);

        // Assert: full lines except the last, with the words as written
        var lines = pdf.Lines(0).Where(l => l.Top > 71 && l.Bottom < 721).ToList();
        Assert.True(lines.Count > 4);
        Assert.All(lines.Take(lines.Count - 1), l => Assert.Equal(theme.Page.Width - theme.Page.Margins.Right, l.Right, 1.5));
        Assert.Equal(text, string.Join(' ', lines.Select(l => l.Text)));

        // Assert: every word of a justified spaced line starts at its measured place plus the spacing and the extra space
        var justified = DrawnRuns(layout, pdf).Where(r => r.Line.ExtraSpace > 0 && r.Run.LetterSpacing != 0 && r.Run.Text.Contains(' ', StringComparison.Ordinal)).ToList();
        Assert.True(justified.Count > 4);
        foreach (var drawn in justified)
        {
            var spaces = 0;
            for (var j = 1; j < drawn.Run.Text.Length; j++)
            {
                if (drawn.Run.Text[j - 1] == ' ')
                {
                    spaces++;
                }

                var expected = drawn.Run.X + drawn.Run.Face.Measure(drawn.Run.Text[..j], drawn.Run.Size) + (j * drawn.Run.LetterSpacing) + (spaces * drawn.Line.ExtraSpace);
                Assert.Equal(expected, drawn.Letters[j].Origin.X, 0.05);
            }
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Lays out a page with a tinted span in a paragraph, the header, the footer, and the text of a layer; the
    ///     paragraph is built directly from the document model, the other three come from the page template of the theme.
    /// </summary>
    /// <returns>The layout.</returns>
    private static PageLayout PanelLayout()
    {
        var theme = TemplateTheme("""
            styles:
              spans:
                ph: {color: "#1F5FBF", background: "#EEF3FB"}
            page-templates:
              default:
                header: {all: {left: "Head [tint]{.ph}", center: none, right: none}}
                footer: {all: {left: "Foot [tint]{.ph}", center: none, right: none}}
                layers:
                  - {kind: text, box: {left: 72, top: 600, width: 200}, text: "Layer [tint]{.ph}"}
                  - {kind: text, artifact: true, box: {left: 72, top: 650, width: 200}, text: "Mark [tint]{.ph}"}
            """);
        var document = Doc(ParaOf(new TextRun("Body "), new Span("ph", [new TextRun("tint")]), new TextRun(" text.")));
        return LayOut(document, theme);
    }

    /// <summary>
    ///     Finds the line and the run with a background in one context of the first page.
    /// </summary>
    /// <param name="layout">The layout of <see cref="PanelLayout"/>.</param>
    /// <param name="context">
    ///     <c>content</c>, <c>header</c>, <c>footer</c>, <c>layer</c> (text of a layer that is part of the document), or
    ///     <c>artifact-layer</c> (text of a layer that is decoration).
    /// </param>
    /// <returns>The only run with a background in that context and its line.</returns>
    private static (PlacedText Line, PlacedRun Run) TintedRun(PageLayout layout, string context)
    {
        var items = layout.Pages[0].Items;
        var role = context switch
        {
            "content" or "layer" => ItemRole.Content,
            "header" => ItemRole.Header,
            "footer" => ItemRole.Footer,
            _ => ItemRole.Decoration,
        };
        var lines = context is "layer" or "artifact-layer"
            ? items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines)
            : items.OfType<PlacedText>();
        return lines.Where(line => line.Role == role)
            .SelectMany(line => line.Runs.Where(run => run.Background is not null).Select(run => (Line: line, Run: run)))
            .Single();
    }

    /// <summary>
    ///     Proves through the whole subsystem that the panel of a span with a background is drawn in the paragraph, the
    ///     header, the footer, and the text of a layer (of the document and of decoration), each the left edge and width of
    ///     its run and the top and height of its line, and that it is the only panel at that place.
    /// </summary>
    /// <param name="context">The context of the span, see <see cref="TintedRun"/>.</param>
    [Theory]
    [InlineData("content")]
    [InlineData("header")]
    [InlineData("footer")]
    [InlineData("layer")]
    [InlineData("artifact-layer")]
    public void RenderingSubsystem_SpanPanels_AreDrawnWithTheSizeOfTheirRunAndLine(string context)
    {
        // Arrange
        var layout = PanelLayout();
        var (line, run) = TintedRun(layout, context);

        // Act
        using var pdf = Open(layout);

        // Assert: exactly one panel at the run, as wide as the run and as high as its line
        var panel = Assert.Single(RenderingReadback.Rectangles(pdf, 0), rectangle =>
            rectangle.ArtifactType is not null && Math.Abs(rectangle.Left - run.X) < 0.01 && Math.Abs(rectangle.Top - line.Bounds.Y) < 0.01);
        Assert.Equal(run.Width, panel.Width, 0.01);
        Assert.Equal(line.Bounds.Height, panel.Height, 0.01);
    }

    /// <summary>
    ///     Proves through the whole subsystem that the panel of a span is painted before the text of its run, in the
    ///     paragraph, the header, the footer, and the text of a layer, so that the panel never covers its text.
    /// </summary>
    /// <param name="context">The context of the span, see <see cref="TintedRun"/>.</param>
    [Theory]
    [InlineData("content")]
    [InlineData("header")]
    [InlineData("footer")]
    [InlineData("layer")]
    [InlineData("artifact-layer")]
    public void RenderingSubsystem_SpanPanels_ArePaintedBeforeTheirText(string context)
    {
        // Arrange
        var layout = PanelLayout();
        var (line, run) = TintedRun(layout, context);

        // Act
        using var pdf = Open(layout);

        // Assert: the rectangle of the panel comes before the move to the start of the text of the run
        var page = pdf.Document.Pages[0];
        var operations = page.GetContentOperations().ToList();
        static double[] Numbers(PdfContentOperation operation) => operation.Operands.Select(operand => ((DemaConsulting.PdfKit.Objects.PdfNumber)operand).ToDouble()).ToArray();
        var panelIndex = operations.FindIndex(operation => operation.Operator == "re"
            && Math.Abs(Numbers(operation)[0] - run.X) < 0.01
            && Math.Abs(page.MediaBox.Height - Numbers(operation)[1] - Numbers(operation)[3] - line.Bounds.Y) < 0.01);
        var textIndex = operations.FindIndex(operation => operation.Operator == "Td"
            && Math.Abs(Numbers(operation)[0] - run.X) < 0.01
            && Math.Abs(Numbers(operation)[1] - (page.MediaBox.Height - line.Baseline)) < 0.01);
        Assert.True(panelIndex >= 0, "panel not found");
        Assert.True(textIndex >= 0, "text not found");
        Assert.True(panelIndex < textIndex);
    }

    /// <summary>
    ///     Proves through the whole subsystem that the panels of spans are layout artifacts, one for each run with a
    ///     background and none for the other runs, and that the structure and the words that a reader extracts are those
    ///     of text without panels.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_SpanPanels_AreArtifactsAndLeaveTheStructureAndWordsUnchanged()
    {
        // Arrange
        var layout = PanelLayout();

        // Act
        using var pdf = Open(layout);

        // Assert: five panels for the five tinted runs, all layout artifacts, none for the plain runs
        var panels = RenderingReadback.Rectangles(pdf, 0).Where(rectangle => rectangle.ArtifactType is not null).ToList();
        Assert.Equal(5, panels.Count);
        Assert.All(panels, panel => Assert.Equal("Layout", panel.ArtifactType));

        // Assert: the words read as written, the document text holds its words, and the decoration text is outside the structure
        var artifacts = pdf.Letters(0).Where(RenderingReadback.IsArtifact).ToList();
        Assert.Equal("Head tint", PdfReadback.Fold(TextOf(artifacts, "Header")));
        Assert.Equal("Foot tint", PdfReadback.Fold(TextOf(artifacts, "Footer")));
        Assert.Contains("Mark tint", PdfReadback.Fold(string.Concat(artifacts.Select(l => l.Text))), StringComparison.Ordinal);
        var paragraphs = RenderingReadback.Structure(pdf).Where(e => RenderingReadback.TypeOf(e) == "P").Select(RenderingReadback.FoldedText).ToList();
        Assert.Contains("Body tint text.", paragraphs);
        Assert.Contains("Layer tint", paragraphs);
        Assert.DoesNotContain(paragraphs, text => text.Contains("Mark", StringComparison.Ordinal));
        Assert.Equal(0, RenderingReadback.UntaggedLetterCount(pdf));
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
