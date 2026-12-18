using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the page flow of <see cref="Paginator"/> with parts and page templates: start rules and blank
///     pages, templates with their own geometry, page runs with labels, mirrored margins, header and footer slots with
///     fields, vertical alignment of content, and the report of template problems. Themes come from YAML, the parts are
///     built directly, and everything else is used for real.
/// </summary>
public class PaginatorFlowTests
{
    private const string BaseTemplate = """
        page-templates:
          default:
            size: letter
            margins: {top: 72, bottom: 72, left: 72, right: 72}
            header: {all: {left: none, center: "H{page}", right: none}}
        """;

    private static Theme ThemeOf(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return theme;
    }

    private static PartInput Part(string id, int index, string text, Action<PartInputBuilder>? configure = null)
    {
        var builder = new PartInputBuilder();
        configure?.Invoke(builder);
        return new PartInput(id, index, builder.Template, false, Doc(Para(text)))
        {
            Start = builder.Start,
            Run = builder.Run,
            Restart = builder.Restart,
            FirstTemplate = builder.FirstTemplate
        };
    }

    private static PageLayout Lay(IReadOnlyList<PartInput> parts, Theme theme, LayoutOptions? options = null) =>
        Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Flow")), false, options);

    private static string Header(Page page) =>
        string.Concat(page.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Header).Select(text => text.Text));

    private sealed class PartInputBuilder
    {
        public string? Template { get; set; }

        public string? FirstTemplate { get; set; }

        public PartStart Start { get; set; } = PartStart.Any;

        public string Run { get; set; } = "main";

        public bool Restart { get; set; }
    }

    /// <summary>
    ///     Proves that a part that asks for the next page starts a new page, that a part with no start rule continues on
    ///     the page of the part before it when it uses the same template, and that a part that asks for a left-hand page
    ///     gets a blank page in front of it exactly when the flow would otherwise put it on a right-hand page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PartStartRules_NextAnyAndVerso()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        static PartInput[] Parts(PartStart start, int firstPartPages = 1) =>
        [
            new PartInput("one", 0, null, false, Doc(Para(firstPartPages == 1 ? "First part." : Words(900)))),
            Part("two", 1, "Second part.", b => b.Start = start)
        ];

        // Act
        var any = Lay(Parts(PartStart.Any), theme);
        var next = Lay(Parts(PartStart.Next), theme);
        var versoAfterRecto = Lay(Parts(PartStart.Verso), theme);
        var versoAfterVerso = Lay(Parts(PartStart.Verso, firstPartPages: 2), theme);

        // Assert: any continues on the same page, next starts a page, verso needs no blank page after a recto page but one after a verso page
        Assert.Equal(1, any.PageCount);
        Assert.Equal(2, next.PageCount);
        Assert.Equal(2, versoAfterRecto.PageCount);
        Assert.Equal(PageSide.Verso, versoAfterRecto.Pages[1].Identity!.Side);
        Assert.Equal(PageRole.Blank, Assert.Single(versoAfterVerso.Pages, page => page.Identity!.Role == PageRole.Blank).Identity!.Role);
        Assert.Equal(PageSide.Verso, versoAfterVerso.Pages[^1].Identity!.Side);
    }

    /// <summary>
    ///     Proves that a part that uses another page template than the part before it starts on a new page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PartWithOtherTemplate_StartsANewPage()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate + "\n" + """
              wide:
                inherits: default
                orientation: landscape
            """);
        PartInput[] same = [Part("one", 0, "First part."), Part("two", 1, "Second part.")];
        PartInput[] other = [Part("one", 0, "First part."), Part("two", 1, "Second part.", b => b.Template = "wide")];

        // Act
        var together = Lay(same, theme);
        var apart = Lay(other, theme);

        // Assert
        Assert.Equal(1, together.PageCount);
        Assert.Equal(2, apart.PageCount);
        Assert.Equal(["First part."], ContentLines(apart).Take(1));
        Assert.Equal(792, apart.Pages[1].Geometry!.Width);
    }

    /// <summary>
    ///     Proves that a cover stands alone on its page: the part after it starts a new page although it asks for nothing.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_CoverPart_StandsAloneOnItsPage()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        PartInput[] parts =
        [
            new PartInput("cover", 0, null, false, Doc()) { Kind = PartKind.Cover },
            Part("body", 1, "Body text.")
        ];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Equal(2, layout.PageCount);
        Assert.Empty(ContentOf(layout.Pages[0]));
        Assert.Equal(["Body text."], ContentLines(layout));
    }

    /// <summary>
    ///     Proves that the start rule of the style of a heading starts a new page (the second chapter here) and that a part
    ///     and its first heading that both ask for a right-hand page cause one blank page and not two.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_HeadingStyleStart_StartsPageAndSharesTheBlankPageWithThePartStart()
    {
        // Arrange
        var theme = ThemeOf("styles: {h1: {start: recto}}\n" + BaseTemplate);
        PartInput[] parts =
        [
            Part("one", 0, "First part."),
            new PartInput("two", 1, null, false, Doc(Head(1, "Chapter A"), Para("Text A."), Head(1, "Chapter B"), Para("Text B."))) { Start = PartStart.Recto }
        ];

        // Act
        var layout = Lay(parts, theme);

        // Assert: page 1 is part one, page 2 is the one blank page, chapter A on page 3 (recto), chapter B on page 5 (recto, after a blank page)
        Assert.Equal([PageRole.First, PageRole.Blank, PageRole.First, PageRole.Blank, PageRole.Body], layout.Pages.Select(page => page.Identity!.Role));
        Assert.Contains("Chapter A", ContentLines(layout).Skip(1).First(), StringComparison.Ordinal);
        Assert.Equal(PageSide.Recto, layout.Pages[2].Identity!.Side);
        Assert.Equal(PageSide.Recto, layout.Pages[4].Identity!.Side);
        Assert.Equal(["Chapter B", "Text B."], ContentLines(layout).TakeLast(2));
    }

    /// <summary>
    ///     Proves that a part that must start on a right-hand page gets a blank left-hand page in front of it when the
    ///     part before it ends on a right-hand page, and that the blank page has no header and takes a number.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PartStartRecto_InsertsBlankPageWithoutFurniture()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        PartInput[] parts = [Part("one", 0, "First part."), Part("two", 1, "Second part.", b => b.Start = PartStart.Recto)];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Equal(3, layout.PageCount);
        Assert.Equal(PageRole.Blank, layout.Pages[1].Identity!.Role);
        Assert.Equal(PageSide.Verso, layout.Pages[1].Identity!.Side);
        Assert.Empty(layout.Pages[1].Items);
        Assert.Equal(["H1", string.Empty, "H3"], layout.Pages.Select(Header).ToArray());
        Assert.Equal(PageSide.Recto, layout.Pages[2].Identity!.Side);
        Assert.Contains("Second part.", ContentLines(layout));
    }

    /// <summary>
    ///     Proves that no blank page is inserted when the part already begins on the required side, and that a first
    ///     page that is declared to be a left-hand page moves a part that must start on a right-hand page by one page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PartStartAndFirstPageSide_DecideBlankPages()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        PartInput[] parts = [Part("one", 0, "Only part.", b => b.Start = PartStart.Recto)];

        // Act
        var recto = Lay(parts, theme);
        var verso = Lay(parts, theme, LayoutOptions.Default with { FirstPageSide = PageSide.Verso });

        // Assert
        Assert.Equal(1, recto.PageCount);
        Assert.Equal(2, verso.PageCount);
        Assert.Equal(PageRole.Blank, verso.Pages[0].Identity!.Role);
        Assert.Equal(PageSide.Recto, verso.Pages[1].Identity!.Side);
    }

    /// <summary>
    ///     Proves that a run that skips blank pages gives an inserted blank page no number, while the default run counts it.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_BlankPolicy_DecidesWhetherBlankPagesAreNumbered()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        PartInput[] parts = [Part("one", 0, "First part."), Part("two", 1, "Second part.", b => b.Start = PartStart.Recto)];
        var skipping = new LayoutOptions(
            new Dictionary<string, RunSpec> { ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Skip) },
            PageSide.Recto,
            false);

        // Act
        var counted = Lay(parts, theme);
        var skipped = Lay(parts, theme, skipping);

        // Assert
        Assert.Equal(["1", "2", "3"], counted.Pages.Select(page => page.Identity!.Label).ToArray());
        Assert.Equal(["1", string.Empty, "2"], skipped.Pages.Select(page => page.Identity!.Label).ToArray());
        Assert.Equal(["H1", string.Empty, "H2"], skipped.Pages.Select(Header).ToArray());
    }

    /// <summary>
    ///     Proves that page runs number the pages of each run on their own in their own style, that a restart begins
    ///     again, that a prefix is part of the label, and that the layout gives the label ranges of the PDF page labels
    ///     only when asked to.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PageRuns_NumberPagesAndGiveLabelRanges()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        var runs = new Dictionary<string, RunSpec>
        {
            ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count),
            ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count),
            ["app"] = new(PageNumberStyle.UpperAlpha, 1, BlankPolicy.Count, "A-")
        };
        PartInput[] parts =
        [
            Part("front", 0, "Front matter.", b => b.Run = "front"),
            Part("body", 1, "Body.", b => { b.Run = "main"; b.Start = PartStart.Next; b.Restart = true; }),
            Part("app", 2, "Appendix.", b => { b.Run = "app"; b.Start = PartStart.Next; })
        ];

        // Act
        var layout = Lay(parts, theme, new LayoutOptions(runs, PageSide.Recto, true));
        var unlabeled = Lay(parts, theme, new LayoutOptions(runs, PageSide.Recto, false));

        // Assert
        Assert.Equal(["i", "1", "A-A"], layout.Pages.Select(page => page.Identity!.Label).ToArray());
        Assert.Equal(["Hi", "H1", "HA-A"], layout.Pages.Select(Header).ToArray());
        var labels = Assert.IsAssignableFrom<IReadOnlyList<PageLabelRange>>(layout.Labels);
        Assert.Equal([0, 1, 2], labels.Select(label => label.StartPageIndex).ToArray());
        Assert.Equal([PageNumberStyle.LowerRoman, PageNumberStyle.Arabic, PageNumberStyle.UpperAlpha], labels.Select(label => label.Style).ToArray());
        Assert.Equal("A-", labels[2].Prefix);
        Assert.Null(unlabeled.Labels);
    }

    /// <summary>
    ///     Proves that a part with another page template starts a page of its own with the geometry of that template, and
    ///     that the first page of a part can use another template than its later pages.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_PartTemplates_GiveTheirGeometryAndFirstPageTemplate()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate + "\n" + """
              wide:
                inherits: default
                orientation: landscape
              opener:
                inherits: default
                margins: {top: 200}
            """);
        PartInput[] parts =
        [
            Part("a", 0, "Portrait text."),
            Part("b", 1, "Landscape text.", b => b.Template = "wide"),
            new PartInput("c", 2, null, false, Doc(Head(1, "Chapter"), Para("Text."))) { FirstTemplate = "opener", Start = PartStart.Next }
        ];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Equal(3, layout.PageCount);
        Assert.Equal((612.0, 792.0), (layout.Pages[0].Geometry!.Width, layout.Pages[0].Geometry!.Height));
        Assert.Equal((792.0, 612.0), (layout.Pages[1].Geometry!.Width, layout.Pages[1].Geometry!.Height));
        var chapterTop = ContentOf(layout.Pages[2])[0].Bounds.Y;
        var bodyTop = ContentOf(layout.Pages[0])[0].Bounds.Y;
        Assert.True(chapterTop > bodyTop + 100, "the first page of the part has the larger top margin of the opener template");
    }

    /// <summary>
    ///     Proves that a template that is not defined and a first-page template with another content width are errors that
    ///     do not stop the layout.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_TemplateProblems_AreReportedAndLayoutContinues()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate + "\n" + """
              narrow:
                inherits: default
                margins: {left: 200}
            """);
        PartInput[] parts =
        [
            Part("a", 0, "Unknown template.", b => b.Template = "missing"),
            Part("b", 1, "Mismatched widths.", b => { b.FirstTemplate = "narrow"; b.Start = PartStart.Next; })
        ];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.GeometryMismatch && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("Unknown template.", ContentLines(layout));
        Assert.Contains("Mismatched widths.", ContentLines(layout));
    }

    /// <summary>
    ///     Proves that mirrored margins with a gutter move the content frame by the side of the page: the inside margin is
    ///     on the left of a right-hand page and on the right of a left-hand page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_MirroredGutter_MovesContentFrameBySide()
    {
        // Arrange
        var theme = ThemeOf("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72, gutter: 18, mirror: true}
            """);
        PartInput[] parts = [Part("a", 0, "Recto page."), Part("b", 1, "Verso page.", b => b.Start = PartStart.Next)];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Equal(PageSide.Recto, layout.Pages[0].Identity!.Side);
        Assert.Equal(PageSide.Verso, layout.Pages[1].Identity!.Side);
        Assert.Equal(90, ContentOf(layout.Pages[0])[0].Bounds.X, 0.01);
        Assert.Equal(72, ContentOf(layout.Pages[1])[0].Bounds.X, 0.01);
    }

    /// <summary>
    ///     Proves that the cells of a header and footer take their text by side of the page (first, odd, and even rows)
    ///     with the fields filled in from the page, its part, and the section.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SlotsAndFields_FillPerSideAndPage()
    {
        // Arrange
        var theme = ThemeOf("""
            styles: {h1: {start: next}}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header:
                  first: {left: "First {part}"}
                  odd: {left: "Odd {section}", right: "{page}/{pages}"}
                  even: {left: "Even {title}"}
            """);
        PartInput[] parts =
        [
            new PartInput("main", 0, null, false, Doc(Head(1, "Alpha"), Para("One."), Head(1, "Beta"), Para("Two."), Head(1, "Gamma"), Para("Three.")))
        ];

        // Act
        var layout = Lay(parts, theme);

        // Assert: the first page of the part, then a left-hand page, then a right-hand page with the section of the page
        Assert.Equal(3, layout.PageCount);
        Assert.Equal("First main", Header(layout.Pages[0]));
        Assert.Equal("Even Flow", Header(layout.Pages[1]));
        Assert.Equal("Odd Gamma3/3", Header(layout.Pages[2]));
    }

    /// <summary>
    ///     Proves that a template that centers its content moves the rows of a page down by the free room.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContentValign_MovesContentToTheMiddle()
    {
        // Arrange
        var top = ThemeOf(BaseTemplate);
        var middle = ThemeOf(BaseTemplate.Replace("header:", "content: {valign: middle}\n    header:", StringComparison.Ordinal));
        PartInput[] parts = [Part("a", 0, "One line.")];

        // Act
        var fromTop = ContentOf(Lay(parts, top).Pages[0])[0].Bounds.Y;
        var centered = ContentOf(Lay(parts, middle).Pages[0])[0].Bounds.Y;

        // Assert
        Assert.True(centered > fromTop + 200, "the line lies in the middle of the page instead of at the top");
    }

    /// <summary>
    ///     Proves that the space that a style keeps at the top of a page is part of the content that <c>valign</c> moves: the
    ///     line sits 40 points lower at the top (the kept space), 20 points lower in the middle (half of the room it takes),
    ///     and where it was at the bottom (the space is above the line, the bottom edge is the same).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContentValign_CountsTheKeptSpaceAtTop()
    {
        // Arrange
        const string body = "\nstyles:\n  body: {space-before: 40, KEEP}\n";
        PartInput[] parts = [Part("a", 0, "One line.")];
        double Top(string valign, bool keep)
        {
            var template = BaseTemplate.Replace("header:", $"content: {{valign: {valign}}}\n    header:", StringComparison.Ordinal);
            var theme = ThemeOf(template + body.Replace("KEEP", keep ? "keep-space-at-top: true" : "keep-space-at-top: false", StringComparison.Ordinal));
            return ContentOf(Lay(parts, theme).Pages[0])[0].Bounds.Y;
        }

        // Act / Assert
        Assert.Equal(40, Top("top", true) - Top("top", false), 6);
        Assert.Equal(20, Top("middle", true) - Top("middle", false), 6);
        Assert.Equal(0, Top("bottom", true) - Top("bottom", false), 6);
    }

    /// <summary>
    ///     Proves that an empty document whose part names a first-page template gets the one page it needs with that
    ///     template (here with a header of its own), not with the template of the rest of the part.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_EmptyPartWithFirstTemplate_PageUsesTheFirstPageTemplate()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate + "\n" + """
              opener:
                inherits: default
                header: {all: {center: "Opener"}}
            """);
        PartInput[] parts = [new PartInput("a", 0, null, false, Doc()) { FirstTemplate = "opener" }];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Equal(1, layout.PageCount);
        Assert.Equal("Opener", Header(layout.Pages[0]));
        Assert.Equal(PageRole.First, layout.Pages[0].Identity!.Role);
    }

    /// <summary>
    ///     Proves that a page that continues a table of signers (the repeated heading first, then the row with its own
    ///     space above) never places a line below the content area, for every page height in a range that makes the
    ///     heading and the first row fall on different pages.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContinuedSignerRowAfterRepeatedHeading_FitsTheContentArea()
    {
        // Arrange: signers without a column header, so that the first signer row has space above it
        var theme = DefaultTheme();
        theme = theme with { Signatories = theme.Signatories with { ColumnHeaders = false } };
        var names = new MetaList(Enumerable.Range(1, 12).Select(i => (MetaValue)new MetaScalar($"Signer {i}")));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Flow")).With("approver", names);
        var part = new PartInput("sig", 0, null, false, Doc()) { Kind = PartKind.Signatories };

        for (var height = 200; height <= 330; height += 3)
        {
            var paged = theme with { Page = new PageSetup(612, height, new Insets(50, 72, 50, 72)) };

            // Act
            var layout = Paginator.Paginate([part], paged, FontLibrary.Default, metadata);

            // Assert: no content line ends below the bottom margin
            var bottom = height - 50;
            foreach (var page in layout.Pages)
            {
                var lines = ContentOf(page);
                Assert.True(lines.Count == 0 || lines.Max(line => line.Bounds.Bottom) <= bottom + 0.5, $"content below the bottom margin on a page of height {height}");
            }
        }
    }

    /// <summary>
    ///     Proves that an inserted blank page uses the blank template that the theme configures, together with whatever
    ///     header, footer, and layers that template defines itself (here a footer), and that the blank page has no
    ///     content of the document.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ConfiguredBlankTemplate_CarriesItsOwnFooterOnly()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate + "\n" + """
              note:
                inherits: default
                header: none
                footer: {all: {center: "Intentionally blank"}}
            defaults: {blank-template: note}
            """);
        PartInput[] parts = [Part("one", 0, "First part."), Part("two", 1, "Second part.", b => b.Start = PartStart.Recto)];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        Assert.Equal(3, layout.PageCount);
        var blank = layout.Pages[1];
        Assert.Equal(PageRole.Blank, blank.Identity!.Role);
        Assert.Empty(ContentOf(blank));
        Assert.Equal(string.Empty, Header(blank));
        Assert.Equal("Intentionally blank", string.Concat(blank.Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer).Select(text => text.Text)));
    }

    /// <summary>
    ///     Proves that without a blank template the inserted page has no header, footer, or content.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_NoBlankTemplate_InsertedPageIsEmpty()
    {
        // Arrange
        var theme = ThemeOf(BaseTemplate);
        PartInput[] parts = [Part("one", 0, "First part."), Part("two", 1, "Second part.", b => b.Start = PartStart.Recto)];

        // Act
        var layout = Lay(parts, theme);

        // Assert
        var blank = layout.Pages[1];
        Assert.Equal(PageRole.Blank, blank.Identity!.Role);
        Assert.Empty(blank.Items.OfType<PlacedText>());
    }
}
