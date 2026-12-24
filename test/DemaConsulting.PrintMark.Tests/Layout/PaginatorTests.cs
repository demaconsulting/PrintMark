using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="Paginator"/>: page breaks, keep-with-next, widow and orphan control, overflow, the
///     placement of panels, rules, text, and links on the page, and the running header and footer. The block layouter,
///     line breaker, theme, and fonts are documented dependencies and are used for real.
/// </summary>
public class PaginatorTests
{
    /// <summary>
    ///     Creates a theme whose pages are only as tall as asked, so that page breaks can be provoked with a few
    ///     paragraphs. The margins are 50 points at the top and bottom and 72 at the sides, so the content area is
    ///     <c>height - 100</c> points tall.
    /// </summary>
    /// <param name="height">The page height in points.</param>
    /// <returns>The theme.</returns>
    private static Theme ShortPageTheme(double height)
    {
        var theme = DefaultTheme();
        return theme with { Page = new PageSetup(612, height, new Insets(50, 72, 50, 72)) };
    }

    /// <summary>
    ///     Lays out a document with a theme and the title "Test".
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="theme">The theme.</param>
    /// <returns>The layout.</returns>
    private static PageLayout Layout(Document document, Theme theme) =>
        Paginator.Paginate(document, theme, FontLibrary.Default, "Test");

    /// <summary>
    ///     Creates single-line paragraphs "f1", "f2" and so on.
    /// </summary>
    /// <param name="count">The number of paragraphs.</param>
    /// <returns>The paragraphs.</returns>
    private static Block[] Fillers(int count) => Enumerable.Range(1, count).Select(i => (Block)Para($"f{i}")).ToArray();

    /// <summary>
    ///     Creates a paragraph of four lines separated by hard breaks.
    /// </summary>
    /// <param name="lines">The number of lines.</param>
    /// <returns>The paragraph, whose lines read "l1", "l2" and so on.</returns>
    private static Paragraph LinesParagraph(int lines)
    {
        var content = new List<IInline>();
        for (var i = 1; i <= lines; i++)
        {
            if (i > 1)
            {
                content.Add(new HardBreak());
            }

            content.Add(new TextRun($"l{i}"));
        }

        return ParaOf(content.ToArray());
    }

    /// <summary>
    ///     Proves that a document without content has one page that carries only the header and the footer.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_EmptyDocument_HasOnePageWithOnlyHeaderAndFooter()
    {
        // Act
        var layout = Paginate(Doc());

        // Assert
        var page = Assert.Single(layout.Pages);
        Assert.Equal(1, page.Number);
        Assert.Equal([ItemRole.Header, ItemRole.Footer], page.Items.OfType<PlacedText>().Select(text => text.Role).ToArray());
        Assert.Empty(ContentOf(page));
        Assert.Equal(1, layout.PageCount);
        Assert.Empty(layout.Diagnostics);
    }

    /// <summary>
    ///     Proves that the layout carries the page geometry of the theme, for both paper sizes, and that content
    ///     stays between the margins.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PageSizes_UseThemeGeometryAndKeepContentInsideMargins()
    {
        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            // Arrange
            var theme = BuiltInTheme.Create(size);

            // Act
            var layout = Layout(Doc(Head(1, "Title"), Para(Words(400)), Code(new string('x', 400))), theme);

            // Assert: the setup is the theme's, and every content item lies inside the content area
            Assert.Equal(theme.Page, layout.Setup);
            var margins = theme.Page.Margins;
            foreach (var item in layout.Pages.SelectMany(page => page.Items).Where(item => item is not PlacedText { Role: not ItemRole.Content }))
            {
                Assert.True(item.Bounds.X >= margins.Left - 0.001, $"{item}");
                Assert.True(item.Bounds.Right <= theme.Page.Width - margins.Right + 0.001, $"{item}");
                Assert.True(item.Bounds.Y >= margins.Top - 0.001, $"{item}");
                Assert.True(item.Bounds.Bottom <= theme.Page.Height - margins.Bottom + 0.001, $"{item}");
            }
        }
    }

    /// <summary>
    ///     Proves that a long document continues on further pages, numbered from 1 in order, that no line is lost or
    ///     reordered, that the first line of every page is at the top of the content area, and that lines on a page do
    ///     not overlap.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LongText_ContinuesOnNumberedPagesWithoutLosingLines()
    {
        // Arrange
        var theme = DefaultTheme();
        var text = Words(3000);

        // Act
        var layout = Layout(Doc(Para(text)), theme);

        // Assert
        Assert.True(layout.PageCount > 2);
        Assert.Equal(Enumerable.Range(1, layout.PageCount), layout.Pages.Select(page => page.Number));
        Assert.Equal(text, string.Join(' ', ContentLines(layout)));
        foreach (var page in layout.Pages)
        {
            var lines = ContentOf(page);
            Assert.Equal(theme.Page.Margins.Top, lines[0].Bounds.Y, 6);
            for (var i = 1; i < lines.Count; i++)
            {
                Assert.True(lines[i].Bounds.Y >= lines[i - 1].Bounds.Bottom - 0.001);
            }
        }
    }

    /// <summary>
    ///     Proves that a page is filled until the next row would not fit: the space left at the bottom of a page is
    ///     smaller than the next row together with its spacing.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_Rows_FillPageBeforeBreaking()
    {
        // Arrange: single-line paragraphs have no widow or orphan constraint; the content area is 100 points tall
        var theme = ShortPageTheme(200);
        var rowHeight = theme.Body.Text.Size * theme.Body.Text.LineHeight;

        // Act
        var layout = Layout(Doc(Fillers(30)), theme);

        // Assert
        var contentBottom = theme.Page.Height - theme.Page.Margins.Bottom;
        foreach (var page in layout.Pages.Take(layout.PageCount - 1))
        {
            var last = ContentOf(page)[^1];
            Assert.True(contentBottom - last.Bounds.Bottom < theme.Body.SpaceAfter + rowHeight, $"page {page.Number}");
        }

        Assert.Equal(4, ContentOf(layout.Pages[0]).Count);
    }

    /// <summary>
    ///     Proves that a heading that would be the last line of a page moves to the next page together with the text
    ///     that follows it.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_HeadingAtPageEnd_MovesToNextPageWithFollowingText()
    {
        // Arrange: three paragraphs fill the page so that the heading fits but the paragraph after it does not
        var theme = ShortPageTheme(200);

        // Act
        var layout = Layout(Doc(Fillers(3).Append(Head(4, "Heading")).Append(Para("after")).ToArray()), theme);

        // Assert
        Assert.Equal(2, layout.PageCount);
        Assert.Equal(["f1", "f2", "f3"], ContentOf(layout.Pages[0]).Select(text => text.Text).ToArray());
        Assert.Equal(["Heading", "after"], ContentOf(layout.Pages[1]).Select(text => text.Text).ToArray());
    }

    /// <summary>
    ///     Proves that a paragraph is split between pages only so that at least two lines stay on each side: with room
    ///     for three of four lines, two lines stay.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ParagraphSplit_LeavesAtLeastTwoLinesOnEachPage()
    {
        // Arrange: room for three of the four lines would leave a single line (a widow) on the next page
        var theme = ShortPageTheme(200);

        // Act
        var layout = Layout(Doc(Fillers(2).Append(LinesParagraph(4)).ToArray()), theme);

        // Assert
        Assert.Equal(2, layout.PageCount);
        Assert.Equal(["f1", "f2", "l1", "l2"], ContentOf(layout.Pages[0]).Select(text => text.Text).ToArray());
        Assert.Equal(["l3", "l4"], ContentOf(layout.Pages[1]).Select(text => text.Text).ToArray());
    }

    /// <summary>
    ///     Proves that a paragraph of which only one line fits at the bottom of a page moves to the next page as a
    ///     whole instead of leaving an orphan.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_RoomForOneLine_MovesWholeParagraphToNextPage()
    {
        // Arrange
        var theme = ShortPageTheme(200);

        // Act
        var layout = Layout(Doc(Fillers(3).Append(LinesParagraph(4)).ToArray()), theme);

        // Assert
        Assert.Equal(["f1", "f2", "f3"], ContentOf(layout.Pages[0]).Select(text => text.Text).ToArray());
        Assert.Equal(["l1", "l2", "l3", "l4"], ContentOf(layout.Pages[1]).Select(text => text.Text).ToArray());
    }

    /// <summary>
    ///     Proves that a paragraph of three lines (which cannot leave two on each side) is never split.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ThreeLineParagraph_IsNeverSplit()
    {
        // Arrange: the content area is 90 points tall; two paragraphs and two lines of the third would fit
        var theme = ShortPageTheme(190);

        // Act
        var layout = Layout(Doc(Fillers(2).Append(LinesParagraph(3)).ToArray()), theme);

        // Assert
        Assert.Equal(["f1", "f2"], ContentOf(layout.Pages[0]).Select(text => text.Text).ToArray());
        Assert.Equal(["l1", "l2", "l3"], ContentOf(layout.Pages[1]).Select(text => text.Text).ToArray());
    }

    /// <summary>
    ///     Proves that when a row is taller than the content area, or no allowed break exists, every row is still
    ///     placed (one per page at worst) and layout ends.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_RowsTallerThanPage_AreAllPlacedOnePerPage()
    {
        // Arrange: a content area of 10 points is shorter than any line
        var theme = ShortPageTheme(110);

        // Act
        var layout = Layout(Doc(LinesParagraph(3)), theme);

        // Assert: each row stands alone at the top of its own page, extending beyond the content area
        Assert.Equal(3, layout.PageCount);
        Assert.Equal(["l1", "l2", "l3"], ContentLines(layout).ToArray());
        Assert.All(layout.Pages, page => Assert.Equal(theme.Page.Margins.Top, ContentOf(page).Single().Bounds.Y, 6));
        Assert.All(layout.Pages, page => Assert.True(ContentOf(page).Single().Bounds.Bottom > theme.Page.Height - theme.Page.Margins.Bottom));
    }

    /// <summary>
    ///     Proves that a heading followed by something that cannot be moved is placed where the content stops
    ///     fitting, rather than looping or dropping content, when no allowed break exists on the page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_NoAllowedBreakOnPage_BreaksWhereContentStopsFitting()
    {
        // Arrange: a single page-high chain of headings that all want to stay with the next block
        var theme = ShortPageTheme(150);
        var headings = Enumerable.Range(1, 12).Select(i => (Block)Head(2, $"h{i}")).ToArray();

        // Act
        var layout = Layout(Doc(headings), theme);

        // Assert: all headings are present, in order, on more than one page
        Assert.True(layout.PageCount > 1);
        Assert.Equal(headings.Length, ContentLines(layout).Count);
        Assert.Equal(Enumerable.Range(1, 12).Select(i => $"h{i}"), ContentLines(layout));
    }

    /// <summary>
    ///     Lays out a signatories part in the stacked layout (a name, a role, and a signature line for each signer) on pages
    ///     whose content area is short.
    /// </summary>
    /// <param name="signers">The number of signers.</param>
    /// <param name="margin">The top and bottom margin in points; the content area of a letter page is 792 less twice this.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayStackedSigners(int signers, double margin)
    {
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  layout: stacked\n  signer-gap: 10\n  groups: [{id: g, key: g, heading: Signers}]\n  rows: [\"{name}\", \"{role}\", \"{signature-line:20ch}\"]\n"
            + $"page-templates:\n  default:\n    size: letter\n    margins: {{top: {margin}, bottom: {margin}, left: 72, right: 72}}\n",
            out var diagnostics);
        Assert.Empty(diagnostics);
        var people = Enumerable.Range(1, signers).Select(n => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Name {n}")), new KeyValuePair<string, MetaValue>("role", new MetaScalar($"Role {n}"))]));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test")).With("g", new MetaList(people));
        return Paginator.Paginate([new PartInput("sign", 0, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories }], theme, FontLibrary.Default, metadata);
    }

    /// <summary>
    ///     Counts the signature lines (the rules that are not the running rules) of a page.
    /// </summary>
    private static int SignatureLines(Page page) =>
        page.Items.OfType<PlacedRule>().Count(rule => rule.Bounds.Width is > 20 and < 200 && rule.Bounds.Height < 2);

    /// <summary>
    ///     Lays out a cover whose signatories layer has a box of 120 points for five signers, followed by a content part.
    /// </summary>
    /// <param name="layerKeys">More keys of the layer, written with a leading comma, or empty.</param>
    /// <param name="signatoryKeys">More keys of the <c>signatories</c> of the theme, as indented lines of the YAML.</param>
    /// <param name="templates">More page templates, as lines of the YAML indented by two spaces.</param>
    /// <param name="options">The page runs and labels, or <see langword="null"/> for the defaults.</param>
    /// <param name="coverRun">The page run of the cover.</param>
    private static PageLayout LayCoverWithSigners(string layerKeys, string signatoryKeys, string templates, LayoutOptions? options = null, string coverRun = "main")
    {
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n  layout: stacked\n  rows: [\"{name}\", \"{signature-line:20ch}\"]\n" + signatoryKeys
            + "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: Approvals, box: {of: content, left: 0, right: 0, top: 0, height: 120}" + layerKeys + "}\n"
            + templates,
            out var diagnostics);
        Assert.Empty(diagnostics);
        var people = Enumerable.Range(1, 5).Select(n => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Name {n}"))]));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test")).With("g", new MetaList(people));
        PartInput[] parts =
        [
            new("cover", 0, "cover", false, new Document([], [])) { Kind = PartKind.Cover, Run = coverRun },
            new("body", 1, null, false, Doc(Para("Body text."))) { Start = PartStart.Next, Restart = true }
        ];
        return Paginator.Paginate(parts, theme, FontLibrary.Default, metadata, false, options);
    }

    /// <summary>
    ///     Proves that the signers that do not fit the box of a layer on a cover are put on pages that follow the cover:
    ///     the continuation pages are body pages of the part of the cover, counted in the run of the cover (so the labels and
    ///     the page runs after them are not disturbed), and every signer is on exactly one page, in order.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerWithRest_InsertsContinuationPagesInTheRunOfThePage()
    {
        // Arrange: the cover is in a run of its own that counts in lower Roman numerals; the body restarts at 1
        var options = new LayoutOptions(
            new Dictionary<string, RunSpec>
            {
                ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count),
                ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
            },
            PageSide.Recto,
            true);

        // Act
        var layout = LayCoverWithSigners(string.Empty, string.Empty, string.Empty, options, "front");

        // Assert: the cover, at least one continuation page, then the body part
        Assert.True(layout.PageCount >= 3);
        var last = layout.PageCount - 1;
        Assert.Equal(["Name 1", "Name 2", "Name 3", "Name 4", "Name 5"], layout.Pages.SelectMany(ContentOf).Select(text => text.Text).Where(text => text.StartsWith("Name", StringComparison.Ordinal)));
        Assert.Equal(PageRole.First, layout.Pages[0].Identity!.Role);
        Assert.All(layout.Pages.Skip(1).Take(last - 1), page => Assert.Equal((PageRole.Body, "cover", "front"), (page.Identity!.Role, page.Identity.PartId, page.Identity.Run)));
        Assert.Equal(["Approvals (continued)"], ContentOf(layout.Pages[1]).Select(text => text.Text).Take(1));
        Assert.Equal("body", layout.Pages[last].Identity!.PartId);
        Assert.Equal("1", layout.Pages[last].Identity!.Label);

        // Assert: the cover and its continuation pages are one range of lower Roman labels, and the body starts at 1 again
        Assert.Equal(
            [(0, PageNumberStyle.LowerRoman, 1), (last, PageNumberStyle.Arabic, 1)],
            layout.Labels!.Select(label => (label.StartPageIndex, label.Style!.Value, label.FirstNumber)));
        Assert.Equal(layout.PageCount, layout.Pages.Count);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves which page template the continuation pages use: the template that the layer names wins over the one the
    ///     theme names, the template of the theme wins over the content template, and a name that the theme does not define
    ///     is an error (PM0023) after which the content template is used.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerContinuationTemplate_LayerThemeDefaultAndUnknown()
    {
        // Arrange: a template whose content starts 300 points down, and one whose content starts 200 points down
        const string templates = "  wide:\n    inherits: default\n    margins: {top: 300, bottom: 72, left: 72, right: 72}\n  narrow:\n    inherits: default\n    margins: {top: 200, bottom: 72, left: 72, right: 72}\n";
        const string theme = "  continuation-template: wide\n";

        // Act
        var byTheme = LayCoverWithSigners(string.Empty, theme, templates);
        var byLayer = LayCoverWithSigners(", continuation-template: narrow", theme, templates);
        var byDefault = LayCoverWithSigners(string.Empty, string.Empty, string.Empty);
        var unknown = LayCoverWithSigners(", continuation-template: nope", string.Empty, string.Empty);

        // Assert
        static double Top(PageLayout layout) => ContentOf(layout.Pages[1])[0].Bounds.Y;
        Assert.InRange(Top(byTheme), 300, 305);
        Assert.InRange(Top(byLayer), 200, 205);
        Assert.InRange(Top(byDefault), 72, 77);
        Assert.Contains(unknown.Diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'nope'", StringComparison.Ordinal));
        Assert.InRange(Top(unknown), 72, 77);
    }

    /// <summary>
    ///     Proves that the rows of one stacked signer are kept on one page: when the next block does not fit the rest of a
    ///     page the whole block (its name, role, and line) moves to the next page, the heading of the part and the heading of
    ///     the group stay with the first block, no signer is lost, and every page holds as many lines as it holds names.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_StackedSignerBlock_MovesWholeToTheNextPageWhenItDoesNotFit()
    {
        // Arrange: a content area of 192 points holds the headings and two or three blocks
        const int signers = 8;

        // Act
        var layout = LayStackedSigners(signers, 300);

        // Assert
        Assert.True(layout.PageCount > 2);
        var names = layout.Pages.Select(page => ContentOf(page).Select(text => text.Text).Where(text => text.StartsWith("Name", StringComparison.Ordinal)).ToList()).ToList();
        var roles = layout.Pages.Select(page => ContentOf(page).Select(text => text.Text).Where(text => text.StartsWith("Role", StringComparison.Ordinal)).ToList()).ToList();
        Assert.Equal(Enumerable.Range(1, signers).Select(n => $"Name {n}"), names.SelectMany(page => page));
        Assert.Equal(names.Select(page => page.Select(name => "Role" + name[4..]).ToList()), roles);
        Assert.Equal(names.Select(page => page.Count), layout.Pages.Select(SignatureLines));
        Assert.All(layout.Pages, page => Assert.NotEmpty(ContentOf(page)));
        Assert.Equal(["Signatures", "Signers", "Name 1"], ContentOf(layout.Pages[0]).Take(3).Select(text => text.Text));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a signer block (or the headings with the first block) that is taller than the whole content area cannot
    ///     be kept whole: the paginator breaks where the content stops fitting, never drops a row, keeps the order of the rows,
    ///     and reports each such block once (PM0022, a warning) with the name of its signer.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_StackedSignerBlockTallerThanThePage_SplitsAtTheFitPointWithoutLosingRows()
    {
        // Arrange: a content area of 40 points is shorter than the headings with the first block (and than a block)
        const int signers = 2;

        // Act
        var layout = LayStackedSigners(signers, 376);

        // Assert
        Assert.True(layout.PageCount > 2);
        Assert.Equal(["Signatures", "Signers", "Name 1", "Role 1", "Name 2", "Role 2"], ContentLines(layout));
        Assert.Equal(signers, layout.Pages.Sum(SignatureLines));
        Assert.All(layout.Pages, page => Assert.True(ContentOf(page).Count > 0 || SignatureLines(page) > 0));
        var reports = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.TextOverflow && d.Severity == DiagnosticSeverity.Warning).Select(d => d.Message).ToList();
        Assert.Equal(2, reports.Count);
        Assert.Contains("'Name 1'", reports[0], StringComparison.Ordinal);
        Assert.Contains("'Name 2'", reports[1], StringComparison.Ordinal);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info && d.Code != DiagnosticCodes.TextOverflow);
    }

    /// <summary>
    ///     Proves that the panel of a code block continues on every page the block spans: the panels of the rows of a
    ///     page form one connected stretch that starts at the top of the content area on every page after the first.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_CodeBlockAcrossPages_PanelContinuesOnEachPage()
    {
        // Arrange
        var theme = ShortPageTheme(200);
        var code = string.Join('\n', Enumerable.Range(1, 40).Select(i => $"line {i}"));

        // Act
        var layout = Layout(Doc(Code(code)), theme);

        // Assert
        Assert.True(layout.PageCount > 2);
        foreach (var page in layout.Pages)
        {
            var fills = page.Items.OfType<PlacedFill>().ToList();
            Assert.NotEmpty(fills);
            for (var i = 1; i < fills.Count; i++)
            {
                Assert.Equal(fills[i - 1].Bounds.Bottom, fills[i].Bounds.Y, 6);
            }

            Assert.All(fills, fill => Assert.Equal(theme.Page.Margins.Left, fill.Bounds.X));
            Assert.All(fills, fill => Assert.Equal(theme.Page.ContentWidth, fill.Bounds.Width, 6));
        }

        Assert.All(layout.Pages.Skip(1), page => Assert.Equal(theme.Page.Margins.Top, page.Items.OfType<PlacedFill>().First().Bounds.Y, 6));
        Assert.Equal(40, ContentLines(layout).Count);
    }

    /// <summary>
    ///     Proves that the bar of a quotation is one connected stretch on a page, covering the space between its
    ///     paragraphs, and that a panel is drawn before the text on it.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_BlockQuote_BarCoversSpaceBetweenParagraphsAndIsDrawnBeforeText()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var layout = Layout(Doc(Quote(Para("first paragraph"), Para("second paragraph"))), theme);

        // Assert: two bars (one per row) with no gap between them
        var items = layout.Pages[0].Items.ToList();
        var bars = items.OfType<PlacedFill>().ToList();
        Assert.Equal(2, bars.Count);
        Assert.Equal(bars[0].Bounds.Bottom, bars[1].Bounds.Y, 6);
        Assert.Equal(theme.Quote.BarWidth, bars[0].Bounds.Width);
        Assert.Equal(theme.Page.Margins.Left, bars[0].Bounds.X);

        // Assert: the first row's bar precedes its text in the drawing order
        Assert.True(items.IndexOf(bars[0]) < items.IndexOf(items.OfType<PlacedText>().First(text => text.Role == ItemRole.Content)));
    }

    /// <summary>
    ///     Proves that a horizontal rule is placed as a thin rectangle of the content width with the theme color.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ThematicBreak_PlacesRuleOfContentWidth()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var layout = Layout(Doc(Para("above"), Rule(), Para("below")), theme);

        // Assert
        var rule = layout.Pages[0].Items.OfType<PlacedRule>().Single();
        var content = ContentOf(layout.Pages[0]);
        Assert.Equal(theme.Page.Margins.Left, rule.Bounds.X);
        Assert.Equal(theme.Page.ContentWidth, rule.Bounds.Width, 6);
        Assert.Equal(theme.Rule.Thickness, rule.Bounds.Height, 6);
        Assert.Equal(theme.Rule.Color, rule.Color);
        Assert.True(rule.Bounds.Y > content[0].Bounds.Bottom);
        Assert.True(content[1].Bounds.Y > rule.Bounds.Bottom);
    }

    /// <summary>
    ///     Proves that a justified paragraph is placed so that every line but the last spans the whole content width
    ///     with its runs placed contiguously, and that the extra space is recorded.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_JustifiedParagraph_RunsSpanContentWidthWithRecordedExtraSpace()
    {
        // Arrange
        var theme = DefaultTheme() with { Body = DefaultTheme().Body with { Alignment = TextAlignment.Justify } };
        var left = theme.Page.Margins.Left;

        // Act
        var layout = Layout(Doc(ParaOf(new TextRun(Words(30) + " "), new Strong([new TextRun(Words(20))]), new TextRun(" " + Words(30)))), theme);

        // Assert
        var lines = ContentOf(layout.Pages[0]);
        Assert.True(lines.Count > 3);
        foreach (var line in lines.Take(lines.Count - 1))
        {
            Assert.True(line.ExtraSpace > 0);
            Assert.Equal(left, line.Runs[0].X, 6);
            Assert.Equal(left + theme.Page.ContentWidth, line.Runs[^1].X + line.Runs[^1].Width, 3);
            for (var i = 1; i < line.Runs.Count; i++)
            {
                Assert.Equal(line.Runs[i - 1].X + line.Runs[i - 1].Width, line.Runs[i].X, 6);
            }

            Assert.Equal(theme.Page.ContentWidth, line.Bounds.Width, 3);
        }

        Assert.Equal(0, lines[^1].ExtraSpace);
    }

    /// <summary>
    ///     Proves that the letter spacing of a style reaches every placed run, so that a run is as wide as its text in the face
    ///     plus the spacing of each character, that the runs of a line follow each other without a gap, and that a justified
    ///     line of spaced text still spans the content width with the extra space on its spaces; text without spacing places
    ///     runs without it.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LetterSpacing_CarriesTheSpacingIntoRunsAndTheirWidths()
    {
        // Arrange: justified body text with spacing, a strong run inside, and the same text without any spacing
        var spaced = TableTestSupport.BindTheme("styles:\n  body: {letter-spacing: 0.5, align: justify}\n", out var diagnostics);
        var plain = DefaultTheme();
        var document = Doc(ParaOf(new TextRun(Words(30) + " "), new Strong([new TextRun(Words(20))]), new TextRun(" " + Words(30))));

        // Act
        var lines = ContentOf(Layout(document, spaced).Pages[0]);
        var plainRuns = ContentOf(Layout(document, plain).Pages[0]);

        // Assert
        Assert.Empty(diagnostics);
        Assert.True(lines.Count > 3);
        foreach (var line in lines)
        {
            Assert.All(line.Runs, run => Assert.Equal(0.5, run.LetterSpacing));
            for (var i = 0; i < line.Runs.Count; i++)
            {
                var run = line.Runs[i];
                var natural = run.Face.Measure(run.Text, run.Size) + (run.Text.Length * 0.5);
                Assert.Equal(natural + (line.ExtraSpace * run.Text.Count(c => c == ' ')), run.Width, 3);
                if (i > 0)
                {
                    Assert.Equal(line.Runs[i - 1].X + line.Runs[i - 1].Width, run.X, 6);
                }
            }
        }

        // Assert: every line but the last spans the content width with the extra space recorded
        var left = spaced.Page.Margins.Left;
        foreach (var line in lines.Take(lines.Count - 1))
        {
            Assert.True(line.ExtraSpace > 0);
            Assert.Equal(left + spaced.Page.ContentWidth, line.Runs[^1].X + line.Runs[^1].Width, 3);
        }

        Assert.All(plainRuns.SelectMany(line => line.Runs), run => Assert.Equal(0, run.LetterSpacing));
    }

    /// <summary>
    ///     Proves that each line of a link that wraps gets its own rectangle, all of the same link element with the
    ///     address, and that a link inside a line covers exactly its text.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_Links_GetOneRectanglePerLineWithSameElement()
    {
        // Arrange
        var wrapped = ParaOf(new Link("https://example.com/a", [new TextRun(Words(60))]));
        var inline = ParaOf(new TextRun("see "), new Link("https://example.com/b", [new TextRun("here")]), new TextRun(" now"));

        // Act
        var layout = Layout(Doc(wrapped, inline), DefaultTheme());

        // Assert: the wrapped link has a rectangle on each of its lines
        var items = layout.Pages[0].Items;
        var links = items.OfType<PlacedLink>().ToList();
        var wrappedLines = ContentOf(layout.Pages[0]).Where(text => text.Node!.Kind == StructureKind.Paragraph && text.Runs.Any(run => run.Link is { Uri: "https://example.com/a" })).ToList();
        var wrappedLinks = links.Where(link => link.Node.Uri == "https://example.com/a").ToList();
        Assert.True(wrappedLinks.Count > 1);
        Assert.Equal(wrappedLines.Count, wrappedLinks.Count);
        Assert.Single(wrappedLinks.Select(link => link.Node).Distinct());
        for (var i = 0; i < wrappedLinks.Count; i++)
        {
            Assert.Equal(wrappedLines[i].Bounds.X, wrappedLinks[i].Bounds.X, 6);
            Assert.Equal(wrappedLines[i].Bounds.Width, wrappedLinks[i].Bounds.Width, 6);
            Assert.Equal(wrappedLines[i].Bounds.Y, wrappedLinks[i].Bounds.Y, 6);
            Assert.Equal(wrappedLines[i].Bounds.Height, wrappedLinks[i].Bounds.Height, 6);
        }

        // Assert: the inline link covers only the word "here"
        var here = links.Single(link => link.Node.Uri == "https://example.com/b");
        var line = ContentOf(layout.Pages[0]).Single(text => text.Text == "see here now");
        var hereRun = line.Runs.Single(run => run.Text == "here");
        Assert.Equal(hereRun.X, here.Bounds.X, 6);
        Assert.Equal(hereRun.Width, here.Bounds.Width, 6);
    }

    /// <summary>
    ///     Proves that the title, page number, and page count are filled into the running text on every page, with the
    ///     header at the left and the footer centered inside the margins.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_RunningText_FillsFieldsOnEveryPageAndPlacesThem()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var layout = Paginator.Paginate(Doc(Para(Words(2000))), theme, FontLibrary.Default, "My Title");

        // Assert
        Assert.True(layout.PageCount > 1);
        foreach (var page in layout.Pages)
        {
            var header = page.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header);
            var footer = page.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer);
            Assert.Equal("My Title", header.Text);
            Assert.Equal($"Page {page.Number} of {layout.PageCount}", footer.Text);
            Assert.Null(header.Node);
            Assert.Null(footer.Node);
            Assert.Equal(theme.Page.Margins.Left, header.Bounds.X, 6);
            Assert.Equal(theme.Furniture.HeaderDistance, header.Bounds.Y, 6);
            Assert.Equal(theme.Page.Margins.Left + ((theme.Page.ContentWidth - footer.Bounds.Width) / 2), footer.Bounds.X, 6);
            Assert.Equal(theme.Page.Height - theme.Furniture.FooterDistance, footer.Bounds.Bottom, 6);
            Assert.InRange(header.Baseline, header.Bounds.Y, header.Bounds.Bottom);
        }
    }

    /// <summary>
    ///     Proves that right-aligned running text ends at the right margin, and that a theme without header and
    ///     footer places none.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_RunningTextAlignmentAndAbsence_FollowsTheme()
    {
        // Arrange
        var theme = DefaultTheme();
        var right = theme with { Furniture = theme.Furniture with { Footer = new RunningText("p. {page}", TextAlignment.Right), Header = null } };
        var none = theme with { Furniture = theme.Furniture with { Footer = null, Header = null } };

        // Act
        var rightLayout = Layout(Doc(Para("x")), right);
        var noneLayout = Layout(Doc(Para("x")), none);

        // Assert
        var footer = rightLayout.Pages[0].Items.OfType<PlacedText>().Single(text => text.Role != ItemRole.Content);
        Assert.Equal(ItemRole.Footer, footer.Role);
        Assert.Equal("p. 1", footer.Text);
        Assert.Equal(theme.Page.Width - theme.Page.Margins.Right, footer.Bounds.Right, 6);
        Assert.DoesNotContain(noneLayout.Pages[0].Items, item => item is PlacedText { Role: not ItemRole.Content });
    }

    /// <summary>
    ///     Proves that a title too wide for the line is shortened with an ellipsis so that it fits, and that an empty
    ///     title leaves no header.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_TitleTooWideOrEmpty_IsShortenedOrOmitted()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act
        var longTitle = Paginator.Paginate(Doc(Para("x")), theme, FontLibrary.Default, Words(80));
        var emptyTitle = Paginator.Paginate(Doc(Para("x")), theme, FontLibrary.Default, string.Empty);

        // Assert
        var header = longTitle.Pages[0].Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header);
        Assert.EndsWith("\u2026", header.Text, StringComparison.Ordinal);
        Assert.StartsWith("alpha", header.Text, StringComparison.Ordinal);
        Assert.True(header.Bounds.Width <= theme.Page.ContentWidth + 0.001);
        Assert.DoesNotContain(emptyTitle.Pages[0].Items, item => item is PlacedText { Role: ItemRole.Header });
    }

    /// <summary>
    ///     Proves that the space above the first row of a page is dropped, so that a page starts at the top of the
    ///     content area however large the spacing of the row is.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_FirstRowOfPage_DropsSpaceAbove()
    {
        // Arrange: generous spacing around paragraphs on a short page, so that several pages result
        var theme = ShortPageTheme(200);
        theme = theme with { Body = theme.Body with { SpaceBefore = 20, SpaceAfter = 20 } };

        // Act
        var layout = Layout(Doc(Fillers(10)), theme);

        // Assert
        Assert.True(layout.PageCount > 2);
        Assert.All(layout.Pages, page => Assert.Equal(theme.Page.Margins.Top, ContentOf(page)[0].Bounds.Y, 6));
    }

    /// <summary>
    ///     Proves that rows are placed one below the other with the spacing between them: the gap between two
    ///     paragraphs is the larger of the space below the first and above the second.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_Rows_AreStackedWithSpacing()
    {
        // Arrange
        var theme = DefaultTheme();
        theme = theme with { Body = theme.Body with { SpaceBefore = 3, SpaceAfter = 11 } };

        // Act
        var lines = ContentOf(Layout(Doc(Para("one"), Para("two"), Para("three")), theme).Pages[0]);

        // Assert
        Assert.Equal(theme.Page.Margins.Top, lines[0].Bounds.Y, 6);
        Assert.Equal(11, lines[1].Bounds.Y - lines[0].Bounds.Bottom, 6);
        Assert.Equal(11, lines[2].Bounds.Y - lines[1].Bounds.Bottom, 6);
    }

    /// <summary>
    ///     Proves that the panel of a code block comes before the text on it in the drawing order of the page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_CodeBlock_PanelIsDrawnBeforeItsText()
    {
        // Act
        var page = Layout(Doc(Code("one\ntwo")), DefaultTheme()).Pages[0];

        // Assert: each panel row comes before the text line on it, which comes before the next panel row's text
        var items = page.Items.ToList();
        var fills = items.OfType<PlacedFill>().ToList();
        Assert.Equal(2, fills.Count);
        Assert.Equal(2, ContentOf(page).Count);
        Assert.True(items.IndexOf(fills[0]) < items.FindIndex(item => item is PlacedText { Role: ItemRole.Content }));
        Assert.True(items.IndexOf(fills[1]) < items.FindLastIndex(item => item is PlacedText { Role: ItemRole.Content }));
    }

    /// <summary>
    ///     Proves that a header or footer placed so near the content that the margin would not keep them apart reduces
    ///     the content area instead of overlapping it.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_FurnitureReachingIntoMargin_ReservesItsSpace()
    {
        // Arrange: a header that ends below the top margin
        var theme = DefaultTheme();
        var low = theme with { Furniture = theme.Furniture with { HeaderDistance = 100 } };
        var lineHeight = theme.Furniture.Text.Size * theme.Furniture.Text.LineHeight;

        // Act
        var layout = Layout(Doc(Para("x")), low);

        // Assert: the first content line starts below the header
        var first = ContentOf(layout.Pages[0])[0];
        Assert.Equal(100 + lineHeight, first.Bounds.Y, 6);
    }

    /// <summary>
    ///     Proves that a footer placed so near the content that the margin would not keep them apart reduces the
    ///     content area at the bottom: no content line reaches into the footer, and the page breaks earlier.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_FooterReachingIntoMargin_ReservesItsSpace()
    {
        // Arrange: the footer line box starts 100 points above the page bottom, higher than the 50-point margin
        var theme = ShortPageTheme(400);
        var raised = theme with { Furniture = theme.Furniture with { FooterDistance = 100 - (theme.Furniture.Text.Size * theme.Furniture.Text.LineHeight) } };
        var footerTop = 400 - 100 + 0.001;

        // Act
        var normal = Layout(Doc(Fillers(30)), theme);
        var reserved = Layout(Doc(Fillers(30)), raised);

        // Assert: nothing but the footer lies below the footer top, and fewer lines fit on each page
        foreach (var page in reserved.Pages)
        {
            var footer = page.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer);
            Assert.Equal(400 - 100, footer.Bounds.Y, 6);
            Assert.All(ContentOf(page), text => Assert.True(text.Bounds.Bottom <= footerTop, text.Text));
        }

        Assert.True(ContentOf(reserved.Pages[0]).Count < ContentOf(normal.Pages[0]).Count);
        Assert.Equal(ContentLines(normal), ContentLines(reserved));
    }

    /// <summary>
    ///     Proves that a character that cannot be shown in the title is replaced and reported, and is reported once
    ///     when the document text contains the same character.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_UnshowableCharacterInTitleAndText_IsReplacedAndReportedOnce()
    {
        // Act
        var layout = Paginator.Paginate(Doc(Para("text \uE000")), DefaultTheme(), FontLibrary.Default, "Report \uE000");

        // Assert
        Assert.Equal("Report ?", layout.Pages[0].Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header).Text);
        var diagnostic = Assert.Single(layout.Diagnostics);
        Assert.Equal(DiagnosticCodes.MissingGlyph, diagnostic.Code);
    }

    /// <summary>
    ///     Proves that the same input gives the same layout: the same pages, items, positions, and text.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SameInputTwice_GivesSameLayout()
    {
        // Arrange
        var document = Doc(Head(1, "Title"), Para(Words(500)), ListOf(true, false, "a", "b"), Quote(Para("q")), Code("x\ny"), Rule());

        // Act
        static string Describe(PageLayout layout) => string.Join(
            "|",
            layout.Pages.SelectMany(page => page.Items.Select(item => $"{page.Number}:{item.GetType().Name}:{item.Bounds}:{(item as PlacedText)?.Text}")));
        var first = Describe(Paginate(document));
        var second = Describe(Paginate(document));

        // Assert
        Assert.Equal(first, second);
        Assert.NotEmpty(first);
    }

    /// <summary>
    ///     Proves that the constants of the theme reach every place that lays out field text: header and footer cells, a
    ///     text layer, a watermark, and the empty text of a signatory group, and that a metadata value of the same name
    ///     is not used.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ThemeConstants_ReachFurnitureLayersWatermarkAndSignatoryEmpty()
    {
        // Arrange
        const string yaml = """
            printmark-theme: 1
            constants: {pn: OI-7, mark: DRAFT-X, layer: LAYER-T, reason: signed elsewhere}
            signatories:
              groups:
                - {id: approvers, key: approver, heading: Approvers, empty: "N/A - {theme.reason}"}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {left: "Head {theme.pn}"}}
                footer: {all: {center: "Foot {theme.pn}"}}
                layers:
                  - {id: stamp, kind: text, box: {left: 72, width: 300, top: 300, height: 40}, text: "Layer {theme.layer}"}
                  - {id: mark, kind: watermark, text: "{theme.mark}"}

            """;
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText(yaml, "t.yaml", diagnostics)!;
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Const")).With("theme", MetaMap.Empty.With("unrelated", new MetaScalar("x")));
        PartInput[] parts =
        [
            new PartInput("body", 0, null, false, Doc(Para("Body text."))),
            new PartInput("sign", 1, null, false, Doc()) { Kind = PartKind.Signatories, Start = PartStart.Next }
        ];

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, metadata);

        // Assert: nothing went wrong, and the constants are in the text of the pages
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var first = layout.Pages[0];
        Assert.Equal("Head OI-7", first.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Header).Text);
        Assert.Equal("Foot OI-7", first.Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer).Text);
        var blocks = first.Items.OfType<PlacedTextBlock>().ToList();
        Assert.Contains(blocks, block => !block.Watermark && block.Lines.Any(line => line.Text == "Layer LAYER-T"));
        Assert.Contains(blocks, block => block.Watermark && block.Lines.Any(line => line.Text == "DRAFT-X"));
        var signatures = string.Join(" ", layout.Pages[1].Items.OfType<PlacedText>().Select(text => text.Text));
        Assert.Contains("N/A - signed elsewhere", signatures, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the paginator gives the constants of the theme to the field context of the source of an image layer
    ///     and of the condition of a layer: the constant names the picture, and a layer whose condition reads a constant
    ///     that is set is drawn while one whose condition reads a constant that is not defined (with an empty default)
    ///     is not.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ThemeConstants_ReachImageSourceAndLayerCondition()
    {
        // Arrange
        using var scratch = DemaConsulting.FileScope.ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "wide.png"), TestImages.Png(40, 20));
        File.WriteAllBytes(Path.Join(scratch.Path, "tall.png"), TestImages.Png(20, 40));
        using var scope = DemaConsulting.FileScope.Scope.Trusted(scratch.Path);
        const string yaml = """
            printmark-theme: 1
            constants: {logo: wide, show: yes}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                layers:
                  - {id: logo, kind: image, src: "{theme.logo}.png", fit: contain, box: {left: 72, top: 100, width: 100, height: 100}}
                  - {id: shown, kind: text, when: "{theme.show}", box: {left: 72, width: 300, top: 300, height: 40}, text: SHOWN}
                  - {id: hidden, kind: text, when: "{theme.off|}", box: {left: 72, width: 300, top: 400, height: 40}, text: HIDDEN}

            """;
        var diagnostics = new List<Diagnostic>();
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), ThemeLayers.FromText(yaml, "t.yaml", diagnostics)!]), diagnostics);
        var options = LayoutOptions.Default with { Images = new ImageLibrary(scope, ["."]) };

        // Act
        var layout = Paginator.Paginate([new PartInput("a", 0, null, false, Doc(Para("Body.")))], theme, FontLibrary.Default, MetaMap.Empty, false, options);

        // Assert
        Assert.Empty(diagnostics);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var picture = Assert.Single(layout.Pages[0].Items.OfType<PlacedPicture>());
        Assert.Equal((100.0, 50.0), (picture.Draw.Width, picture.Draw.Height));
        var lines = layout.Pages[0].Items.OfType<PlacedTextBlock>().SelectMany(block => block.Lines).Select(line => line.Text).ToList();
        Assert.Contains("SHOWN", lines);
        Assert.DoesNotContain("HIDDEN", lines);
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_NullArguments_ThrowArgumentNullException()
    {
        // Act / Assert
        var theme = DefaultTheme();
        Assert.Throws<ArgumentNullException>(() => Paginator.Paginate(null!, theme, FontLibrary.Default, "t"));
        Assert.Throws<ArgumentNullException>(() => Paginator.Paginate(Doc(), null!, FontLibrary.Default, "t"));
        Assert.Throws<ArgumentNullException>(() => Paginator.Paginate(Doc(), theme, null!, "t"));
        Assert.Throws<ArgumentNullException>(() => Paginator.Paginate(Doc(), theme, FontLibrary.Default, null!));
    }

    // ----- destinations, link targets, and the settling of generated pages -----

    /// <summary>
    ///     Makes a heading that carries the anchor and destination that the parser gives it.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="text">The text.</param>
    /// <param name="anchor">The anchor of the heading.</param>
    /// <returns>The heading.</returns>
    private static Heading Anchored(int level, string text, string anchor) =>
        new(level, [new TextRun(text)], anchor, Source, 1) { Anchor = anchor, Destination = "s1#" + anchor };

    /// <summary>
    ///     Lays out blocks with a theme.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="blocks">The blocks of the document.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayOut(Theme theme, params Block[] blocks) => Layout(Doc(blocks), theme);

    /// <summary>
    ///     Makes the default theme with numbered headings and, optionally, changed navigation settings.
    /// </summary>
    /// <param name="navigation">A change of the navigation settings, or <see langword="null"/> for the defaults.</param>
    /// <returns>The theme.</returns>
    private static Theme NumberedTheme(Func<NavigationStyle, NavigationStyle>? navigation = null)
    {
        var theme = DefaultTheme() with { NumberHeadings = true };
        return navigation is null ? theme : theme with { Navigation = navigation(theme.Navigation) };
    }

    /// <summary>
    ///     Proves that every heading defines one destination at the top of its row, on the page the heading is on, and
    ///     at the height of its text.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_Headings_DefineOneDestinationEach()
    {
        // Arrange: a heading near the end of a long first section, so that the second heading is on a later page
        var blocks = new List<Block> { Anchored(1, "Intro", "intro"), Para(Words(40)) };
        blocks.AddRange(Enumerable.Range(0, 60).Select(i => (Block)Para(Words(60), i + 2)));
        blocks.Add(Anchored(1, "Later", "later"));

        // Act
        var layout = LayOut(DefaultTheme(), [.. blocks]);

        // Assert
        var destinations = layout.Pages
            .SelectMany((page, index) => page.Items.OfType<PlacedDestination>().Select(destination => (Page: index, Destination: destination)))
            .ToList();
        Assert.Equal(["s1#intro", "s1#later"], destinations.Select(entry => entry.Destination.Name));
        Assert.Equal(0, destinations[0].Page);
        Assert.True(destinations[1].Page > 0);
        var heading = ContentOf(layout.Pages[destinations[1].Page]).First(text => text.Text.Contains("Later", StringComparison.Ordinal));
        Assert.Equal(heading.Bounds.Y, destinations[1].Destination.Bounds.Y, 0.01);
    }

    /// <summary>
    ///     Proves that a heading the parser did not give an anchor still gets a destination of its own.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_HeadingWithoutAnchor_GetsGeneratedDestination()
    {
        // Act
        var layout = LayOut(DefaultTheme(), Head(1, "One"), Head(2, "Two"));

        // Assert
        var names = layout.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Select(destination => destination.Name).ToList();
        Assert.Equal(["heading-1", "heading-2"], names);
    }

    /// <summary>
    ///     Proves that the outline lists the headings in order with their numbers, a gap-free depth, and only the top
    ///     level open.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_NumberedHeadings_OutlineHasNumberAndText()
    {
        // Act
        var layout = LayOut(NumberedTheme(), Anchored(1, "Intro", "intro"), Anchored(2, "Part", "part"), Anchored(3, "Deep", "deep"), Anchored(1, "Next", "next"));

        // Assert
        Assert.Equal(["1 Intro", "1.1 Part", "1.1.1 Deep", "2 Next"], layout.Outline.Select(entry => entry.Title));
        Assert.Equal([1, 2, 3, 1], layout.Outline.Select(entry => entry.Depth));
        Assert.Equal([true, false, false, true], layout.Outline.Select(entry => entry.IsOpen));
        Assert.Equal(["s1#intro", "s1#part", "s1#deep", "s1#next"], layout.Outline.Select(entry => entry.Dest));
    }

    /// <summary>
    ///     Proves that the outline shows the plain text when headings are not numbered.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_UnnumberedHeadings_OutlineHasTextOnly()
    {
        // Act
        var layout = LayOut(DefaultTheme(), Anchored(1, "Intro", "intro"), Anchored(2, "Part", "part"));

        // Assert
        Assert.Equal(["Intro", "Part"], layout.Outline.Select(entry => entry.Title));
    }

    /// <summary>
    ///     Proves that the depth limit of the theme drops deeper headings from the outline but not their destinations,
    ///     and that the outline can be turned off.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_BookmarkDepthAndSwitch_LimitTheOutline()
    {
        // Arrange
        Block[] blocks = [Anchored(1, "A", "a"), Anchored(2, "B", "b"), Anchored(3, "C", "c")];

        // Act
        var limited = LayOut(NumberedTheme(n => n with { Bookmarks = n.Bookmarks with { Depth = 2, OpenDepth = 2 } }), blocks);
        var off = LayOut(NumberedTheme(n => n with { Bookmarks = n.Bookmarks with { Enabled = false } }), blocks);

        // Assert
        Assert.Equal(["1 A", "1.1 B"], limited.Outline.Select(entry => entry.Title));
        Assert.Equal([true, true], limited.Outline.Select(entry => entry.IsOpen));
        Assert.Equal(3, limited.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Count());
        Assert.Empty(off.Outline);
        Assert.Equal(3, off.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Count());
    }

    /// <summary>
    ///     Proves that a link to a place inside the document becomes a link rectangle whose element names the
    ///     destination instead of an address.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LinkToDestination_HasNodeWithDestination()
    {
        // Arrange
        var link = new Link(string.Empty, [new TextRun("the intro")]) { Destination = "s1#intro" };

        // Act
        var layout = LayOut(DefaultTheme(), Anchored(1, "Intro", "intro"), ParaOf(new TextRun("See "), link, new TextRun(".")));

        // Assert
        var area = Assert.Single(layout.Pages.SelectMany(page => page.Items.OfType<PlacedLink>()));
        Assert.Equal("s1#intro", area.Node.Dest);
        Assert.Null(area.Node.Uri);
        Assert.Equal(StructureKind.Link, area.Node.Kind);
    }

    /// <summary>
    ///     Makes a generated part (a table of contents or a list) of a document.
    /// </summary>
    /// <param name="kind">The kind of the part.</param>
    /// <param name="run">The page run of the part.</param>
    /// <param name="index">The index of the part.</param>
    /// <returns>The part.</returns>
    private static PartInput GeneratedPart(PartKind kind = PartKind.Toc, string run = "main", int index = 0) =>
        new("toc" + index, index, null, false, new Document([], [])) { Kind = kind, Depth = 1, Run = run };

    /// <summary>
    ///     Makes a content part of numbered chapters, each with one paragraph.
    /// </summary>
    /// <param name="chapters">The number of chapters.</param>
    /// <param name="index">The index of the part.</param>
    /// <param name="run">The page run of the part.</param>
    /// <param name="restart">Whether the numbering of the run restarts at the part.</param>
    /// <returns>The part.</returns>
    private static PartInput ChaptersPart(int chapters, int index = 1, string run = "main", bool restart = false)
    {
        var blocks = new List<Block>();
        for (var i = 1; i <= chapters; i++)
        {
            blocks.Add(new Heading(1, [new TextRun($"Chapter {i}")], $"c{i}", Source, i) { Anchor = $"c{i}", Destination = $"s1#c{i}" });
            blocks.Add(Para($"Text of chapter {i}."));
        }

        return new PartInput("body", index, null, false, Doc([.. blocks])) { Run = run, Restart = restart };
    }

    /// <summary>
    ///     Lays out parts with the default theme.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <param name="options">The layout options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The layout.</returns>
    private static PageLayout LayParts(IReadOnlyList<PartInput> parts, LayoutOptions? options = null) =>
        Paginator.Paginate(parts, DefaultTheme(), FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Test")), false, options);

    /// <summary>
    ///     Gets the labels that the chapters of the body really have, by the text of the chapter heading.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The page label by chapter text.</returns>
    private static Dictionary<string, string> RealChapterLabels(PageLayout layout) =>
        layout.Pages
            .Where(page => page.Identity!.PartId == "body")
            .SelectMany(page => ContentOf(page).Where(line => line.Text.StartsWith("Chapter ", StringComparison.Ordinal)).Select(line => (line.Text, page.Identity!.Label)))
            .ToDictionary(entry => entry.Text, entry => entry.Label);

    /// <summary>
    ///     Gets the chapter and the page label that the lines of the generated pages print.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The printed label by chapter text, without the title line.</returns>
    private static Dictionary<string, string> PrintedChapterLabels(PageLayout layout) =>
        layout.Pages
            .Where(page => page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal))
            .SelectMany(page => ContentOf(page))
            .Where(line => line.Runs.Count > 1)
            .ToDictionary(line => line.Runs[0].Text, line => line.Runs[^1].Text);

    /// <summary>
    ///     Proves that a table of contents of several pages shifts the content by its pages and prints the real labels
    ///     of the chapters, the first, a middle one, and the last.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_MultiPageToc_PrintsRealLabels()
    {
        // Act
        var layout = LayParts([GeneratedPart(), ChaptersPart(200)]);

        // Assert
        var tocPages = layout.Pages.Count(page => page.Identity!.PartId == "toc0");
        Assert.True(tocPages >= 3);
        var real = RealChapterLabels(layout);
        Assert.Equal((tocPages + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), real["Chapter 1"]);
        var printed = PrintedChapterLabels(layout);
        Assert.Equal(200, printed.Count);
        Assert.All(printed, entry => Assert.Equal(real[entry.Key], entry.Value));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
    }

    /// <summary>
    ///     Proves that a table of contents in a roman front run shows the arabic labels of the content while its own
    ///     pages are numbered in roman.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_RomanFrontRun_TocShowsArabicLabelsOfContent()
    {
        // Arrange
        var runs = new Dictionary<string, RunSpec>
        {
            ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count),
            ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
        };

        // Act
        var layout = LayParts([GeneratedPart(run: "front"), ChaptersPart(50, run: "main", restart: true)], new LayoutOptions(runs, PageSide.Recto, true));

        // Assert
        Assert.Equal(["i", "ii"], layout.Pages.Where(page => page.Identity!.PartId == "toc0").Select(page => page.Identity!.Label));
        var real = RealChapterLabels(layout);
        Assert.Equal("1", real["Chapter 1"]);
        Assert.All(PrintedChapterLabels(layout), entry => Assert.Equal(real[entry.Key], entry.Value));
        Assert.NotNull(layout.Labels);
    }

    /// <summary>
    ///     Proves that a table of contents that cannot settle within the allowed passes is reported as a warning and still
    ///     gives a complete layout, while the same document settles with the default number of passes.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_TooFewTocPasses_ReportsUnstableAndStillLaysOut()
    {
        // Arrange
        PartInput[] parts = [GeneratedPart(), ChaptersPart(60)];

        // Act
        var unstable = LayParts(parts, LayoutOptions.Default with { MaxTocPasses = 1 });
        var normal = LayParts(parts);

        // Assert
        var warning = Assert.Single(unstable.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(normal.PageCount, unstable.PageCount);
        Assert.DoesNotContain(normal.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
    }

    /// <summary>
    ///     Proves that a document with a generated part is laid out the same way every time, and that a document
    ///     without one is laid out once (no pass reports instability).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_GeneratedPartsOrNone_SameInputSameLayout()
    {
        // Arrange
        PartInput[] withToc = [GeneratedPart(), ChaptersPart(70)];
        PartInput[] without = [ChaptersPart(70, index: 0)];

        // Act
        var first = LayParts(withToc);
        var second = LayParts(withToc);
        var plain = LayParts(without, LayoutOptions.Default with { MaxTocPasses = 1 });

        // Assert
        Assert.Equal(ContentLines(first), ContentLines(second));
        Assert.Equal(first.PageCount, second.PageCount);
        Assert.DoesNotContain(plain.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
    }

    /// <summary>
    ///     Proves that the headings of a part that is not in the contents are left out of the table of contents, while the
    ///     part is still laid out in full and its captions are still listed in the list of tables.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PartNotInToc_DropsHeadingMarksOnly()
    {
        // Arrange: a contents, a list of tables, a listed part, and a part that asks to stay out of the contents
        static PartInput Body(string id, int index, string markdown, bool inToc) =>
            new(id, index, null, true, TableTestSupport.Parse(markdown).Document) { InToc = inToc };
        PartInput[] parts =
        [
            GeneratedPart(index: 0) with { Depth = 6 },
            GeneratedPart(PartKind.ListOfTables, index: 1) with { Start = PartStart.Next },
            Body("shown", 2, "# Visible Chapter\n\nText.\n", true),
            Body("hidden", 3, "# Hidden Chapter\n\nTable: Pear sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n", false)
        ];

        // Act
        var layout = LayParts(parts);

        // Assert: the contents list the visible chapter only, and the list of tables still has the caption of the hidden part
        List<string> Lines(string id) => layout.Pages.Where(page => page.Identity!.PartId == id).SelectMany(ContentOf).Select(line => line.Text).ToList();
        var contents = Lines("toc0");
        Assert.Contains(contents, line => line.StartsWith("Visible Chapter", StringComparison.Ordinal));
        Assert.DoesNotContain(contents, line => line.Contains("Hidden Chapter", StringComparison.Ordinal));
        Assert.Contains(Lines("toc1"), line => line.Contains("Pear sizes", StringComparison.Ordinal));
        Assert.Contains("Hidden Chapter", Lines("hidden"));
        Assert.Contains(layout.Outline, entry => entry.Title == "Hidden Chapter");
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Makes a row that draws a rule of its own height, to read where <see cref="Paginator.PlaceRows"/> puts the row.
    /// </summary>
    private static FlowRow RuleRow(double gap, double height) => new(gap, height, [new RowRule(0, 100, new Rgb(1, 2, 3))], false, 0, 1);

    /// <summary>
    ///     Proves that a row that carries top space is placed that far below the top of the page when it is the first row, and
    ///     not at the top as without it, that the space replaces the gap above and is not added to it, that the rows below
    ///     follow it by their own gaps, and that a later row never takes the top space of its own.
    /// </summary>
    [Fact]
    public void Paginator_PlaceRows_TopSpace_IsTheSpaceAboveTheFirstRowOnly()
    {
        // Arrange
        List<FlowRow> kept = [RuleRow(5, 10) with { TopSpace = 20 }, RuleRow(7, 12) with { TopSpace = 50 }];
        List<FlowRow> dropped = [RuleRow(5, 10), RuleRow(7, 12)];

        // Act
        var withSpace = Paginator.PlaceRows(kept, 72, 100).OfType<PlacedRule>().ToList();
        var without = Paginator.PlaceRows(dropped, 72, 100).OfType<PlacedRule>().ToList();

        // Assert: 100 + 20 for the first row, then its height and the gap 7 of the second; the second row's own 50 is ignored
        Assert.Equal([120d, 137d], withSpace.Select(rule => rule.Bounds.Y));
        Assert.Equal([10d, 12d], withSpace.Select(rule => rule.Bounds.Height));
        Assert.Equal([100d, 117d], without.Select(rule => rule.Bounds.Y));
    }

    /// <summary>
    ///     Proves that the stem of a drawn connector starts at the top of its row at the top of a page (also when the row
    ///     keeps space above it), but bridges the space above the row everywhere else, from the bottom of the row above, so that
    ///     the hairline is continuous, that it is placed at its own x from the left edge of the content, and that a stem that does
    ///     not join its predecessor starts at the top of its row.
    /// </summary>
    [Fact]
    public void Paginator_PlaceRows_RowStem_BridgesTheGapAboveExceptAtTheTopOfAPage()
    {
        // Arrange
        var color = new Rgb(9, 8, 7);
        FlowRow StemRow(double gap, double height, double bottom, bool joins) =>
            new(gap, height, [new RowStem(3, 0.5, bottom, color, joins)], false, 0, 1);
        List<FlowRow> rows = [StemRow(4, 10, 6, true), StemRow(8, 12, 7, true), StemRow(5, 12, 9, false)];
        List<FlowRow> kept = [StemRow(4, 10, 6, true) with { TopSpace = 20 }];

        // Act
        var stems = Paginator.PlaceRows(rows, 72, 100).OfType<PlacedRule>().ToList();
        var atTop = Paginator.PlaceRows(kept, 72, 100).OfType<PlacedRule>().Single();

        // Assert: the first row starts at 100 and ends at 106; the second row is at 118 and the stem begins at the end of the first
        // row (110) and ends at 118 + 7; the third does not join and begins at its row (135)
        Assert.Equal([100d, 110d, 135d], stems.Select(stem => stem.Bounds.Y));
        Assert.Equal([6d, 15d, 9d], stems.Select(stem => stem.Bounds.Height));
        Assert.All(stems, stem => Assert.Equal((75d, 0.5, color), (stem.Bounds.X, stem.Bounds.Width, stem.Color)));
        Assert.Equal(125d, stems[1].Bounds.Y + stems[1].Bounds.Height);

        // Assert: at the top of a page the space that is kept is not bridged
        Assert.Equal((120d, 6d), (atTop.Bounds.Y, atTop.Bounds.Height));
    }

    /// <summary>
    ///     Proves that the rows that fill a page count the space that a style keeps at the top of it: with the key the page
    ///     holds the row that the space still leaves room for and no more, every page starts the kept space below the top of its
    ///     content area, and without the key the same rows fit on fewer pages.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_KeepSpaceAtTop_CountsTheKeptSpaceWhenFillingAPage()
    {
        // Arrange: room for three single-line paragraphs if the first one needs no space above it, and for two if it does
        var plain = DefaultTheme();
        var line = plain.Body.Text.Size * plain.Body.Text.LineHeight;
        var available = line + (2 * (30 + line)) + 1;
        Theme Themed(bool keep) => plain with
        {
            Page = new PageSetup(612, 100 + available, new Insets(50, 72, 50, 72)),
            Body = plain.Body with { SpaceBefore = 30, SpaceAfter = 0, KeepSpaceAtTop = keep }
        };

        // Act
        var kept = Layout(Doc(Fillers(6)), Themed(true));
        var dropped = Layout(Doc(Fillers(6)), Themed(false));

        // Assert: two lines on each of three pages, each starting 30 points below the margin
        Assert.Equal([2, 2, 2], kept.Pages.Select(page => ContentOf(page).Count));
        Assert.All(kept.Pages, page => Assert.Equal(80, ContentOf(page)[0].Bounds.Y, 6));

        // Assert: three lines on each of two pages, starting at the margin
        Assert.Equal([3, 3], dropped.Pages.Select(page => ContentOf(page).Count));
        Assert.All(dropped.Pages, page => Assert.Equal(50, ContentOf(page)[0].Bounds.Y, 6));
    }

    /// <summary>
    ///     Proves that the kept space belongs to the first row of a block and not to the page: when a paragraph continues on
    ///     the next page its continuation starts at the top of the content area, without the space.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_KeepSpaceAtTop_ContinuationOfAParagraphStartsAtTheTop()
    {
        // Arrange: a page that holds the kept space and three lines of a six-line paragraph
        var plain = DefaultTheme();
        var line = plain.Body.Text.Size * plain.Body.Text.LineHeight;
        var theme = plain with
        {
            Page = new PageSetup(612, 100 + 30 + (3 * line) + 1, new Insets(50, 72, 50, 72)),
            Body = plain.Body with { SpaceBefore = 30, SpaceAfter = 0, KeepSpaceAtTop = true }
        };

        // Act
        var layout = Layout(Doc(LinesParagraph(6)), theme);

        // Assert
        Assert.Equal([3, 3], layout.Pages.Select(page => ContentOf(page).Count));
        Assert.Equal(80, ContentOf(layout.Pages[0])[0].Bounds.Y, 6);
        Assert.Equal(50, ContentOf(layout.Pages[1])[0].Bounds.Y, 6);
    }
}
