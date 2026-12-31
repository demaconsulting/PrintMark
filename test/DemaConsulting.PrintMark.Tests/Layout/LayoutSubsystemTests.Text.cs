using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for the text fidelity features: letter spacing, number gaps, inline code
///     and list typography, character styles, and the proof that the defaults of these settings change nothing. Documents go
///     through <see cref="Paginator"/> with the block layouter, line breaker, page layer painter, and fonts below it.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Gets the placed text of the content of a layout, page after page.
    /// </summary>
    private static List<PlacedText> AllContent(PageLayout layout) => [.. layout.Pages.SelectMany(ContentOf)];

    /// <summary>
    ///     Describes every placed item of a page by its kind, position, and text, so that two pages compare as a whole.
    /// </summary>
    private static string DescribePage(Page page) => string.Join(
        "|",
        page.Items.Select(item => item switch
        {
            PlacedText text => $"T{text.Bounds},{text.Role},{text.Text}",
            PlacedFill fill => $"F{fill.Bounds},{fill.Color}",
            PlacedRule rule => $"R{rule.Bounds},{rule.Color}",
            PlacedLink link => $"L{link.Bounds},{link.Node.Dest}",
            _ => item.GetType().Name
        }));

    /// <summary>
    ///     Describes every run of the content of a layout by its text, position, and width, so that two layouts compare as a whole
    ///     down to the place of each word.
    /// </summary>
    private static string DescribeRuns(PageLayout layout) => string.Join(
        "|",
        layout.Pages.SelectMany(ContentOf).SelectMany(text => text.Runs).Select(run => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{run.Text}@{run.X:F4}/{run.Width:F4}")));

    /// <summary>
    ///     Proves that letter spacing reaches the marker of a list item, the entries of the contents, the caption of a table,
    ///     and the lines of a text layer: the run of each carries the spacing of its style and is as wide as its characters
    ///     and the spacing say, so that what is measured is what is drawn.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_LetterSpacing_ListMarkersContentsCaptionsAndTextLayers_CarryTheSpacing()
    {
        // Arrange
        var theme = TemplateTheme("""
            heading-numbers: {enabled: true}
            styles:
              body: {letter-spacing: 0.5}
              furn: {letter-spacing: 0.25}
            page-templates:
              default:
                layers:
                  - {id: note, kind: text, box: {left: 72, width: 300, top: 500, height: 100}, text: "Layer words and more words"}
            """);
        const string markdown = "# Alpha Grove\n\n- First item\n- Second item\n\nTable: Stock of pears\n\n| Fruit |\n|---|\n| Pippin |\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts = [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, document) { Start = PartStart.Next }];

        // Act
        var layout = PaginateParts(parts, theme);
        var body = layout.Pages.Single(page => page.Identity!.PartId == "body");
        var contents = layout.Pages.Single(page => page.Identity!.PartId == "toc");

        // Assert: every run of the layout is as wide as it was measured
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        foreach (var run in layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).Where(run => run.Text.Trim().Length > 0))
        {
            Assert.True(Math.Abs(run.Face.Measure(run.Text, run.Size) + (run.Text.Length * run.LetterSpacing) - run.Width) < 0.001, $"'{run.Text}' is {run.Width}");
        }

        // Assert: the markers of the list, the entry of the contents, and the caption are spaced like the body
        var markers = ContentOf(body).Where(text => text.Node?.Kind == StructureKind.Label).ToList();
        Assert.Equal(2, markers.Count);
        Assert.All(markers.SelectMany(text => text.Runs), run => Assert.Equal(0.5, run.LetterSpacing));
        Assert.All(ContentOf(contents).Skip(1).SelectMany(text => text.Runs), run => Assert.Equal(0.5, run.LetterSpacing));
        var caption = ContentOf(body).Single(text => text.Text.StartsWith("Table 1", StringComparison.Ordinal));
        Assert.All(caption.Runs, run => Assert.Equal(0.5, run.LetterSpacing));

        // Assert: the layer is spaced in the style of its template
        var lines = body.Items.OfType<PlacedTextBlock>().Single().Lines;
        Assert.Equal("Layer words and more words", string.Join(' ', lines.Select(line => line.Text)));
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.Equal(0.25, run.LetterSpacing));
    }

    /// <summary>
    ///     Proves that lines are broken, justified, and aligned by the spaced width: the same paragraph needs more lines with
    ///     spacing, no line leaves the content area, a justified line fills the width exactly, a right aligned and a centered
    ///     line end and sit where their width says, and a footer text that fits only without spacing is shortened to its
    ///     cell instead of running out of it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_LetterSpacing_BreaksJustifiesAndAlignsByTheSpacedWidth()
    {
        // Arrange
        const string footer = "page-templates:\n  default:\n    footer: {all: {left: \"{note}\", center: none, right: none}}\n";
        static Theme Themed(string spacing, TextAlignment alignment, string furnSpacing)
        {
            var theme = TemplateTheme($"styles:\n  body: {{letter-spacing: {spacing}}}\n  furn: {{letter-spacing: {furnSpacing}}}\n" + footer);
            return theme with { Body = theme.Body with { Alignment = alignment } };
        }

        var note = new string('w', 60);
        PageLayout Lay(Theme theme) => Paginator.Paginate(
            [new PartInput("body", 0, null, false, Doc(Para(Words(120))))],
            theme,
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Spacing")).With("note", new MetaScalar(note)));

        // Act
        var plain = Lay(Themed("0", TextAlignment.Left, "0"));
        var spaced = Lay(Themed("0.8", TextAlignment.Left, "3"));
        var justified = Lay(Themed("0.8", TextAlignment.Justify, "0"));
        var right = Lay(Themed("0.8", TextAlignment.Right, "0"));
        var center = Lay(Themed("0.8", TextAlignment.Center, "0"));

        // Assert: more lines, every one inside the content area
        Assert.True(AllContent(spaced).Count > AllContent(plain).Count);
        Assert.All(new[] { spaced, justified, right, center }.SelectMany(AllContent), line => Assert.InRange(line.Bounds.Right, 72, 540.01));

        // Assert: a justified line (not the last) fills the width exactly; the lines of the others end or center where they should
        var full = AllContent(justified).Where(line => line.Bounds.Y < 700).ToList();
        Assert.All(full.Take(full.Count - 1), line => Assert.Equal(468, line.Runs[^1].X + line.Runs[^1].Width - line.Runs[0].X, 3));
        Assert.All(AllContent(right), line => Assert.Equal(540, line.Bounds.Right, 3));
        Assert.All(AllContent(center), line => Assert.Equal(306, line.Bounds.X + (line.Bounds.Width / 2), 3));

        // Assert: the footer text that fits without spacing is shortened to the cell when spacing makes it too wide
        static string Footer(PageLayout layout) => layout.Pages[0].Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer).Text;
        Assert.Equal(note, Footer(plain));
        Assert.NotEqual(note, Footer(spaced));
        Assert.All(spaced.Pages[0].Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Footer), text => Assert.InRange(text.Bounds.Right, 72, 540.01));
    }

    /// <summary>
    ///     Proves that the lines of a code block carry no letter spacing whatever the spacing of the body (and so are as wide
    ///     as their text), while a code span in running text and in a heading is spaced like the line that holds it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_LetterSpacing_CodeBlocksAreNeverSpacedAndCodeSpansFollowTheirLine()
    {
        // Arrange
        var theme = TemplateTheme("styles:\n  body: {letter-spacing: 0.5}\n  h1: {letter-spacing: 1pt}\n");
        const string markdown = "# Use `lane` here\n\nKeep `pear` low.\n\n```text\nlet Orchard = 1\n```\n";

        // Act
        var layout = PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document)], theme);

        // Assert: the code block has no spacing and is as wide as its characters
        var texts = AllContent(layout);
        var block = texts.Where(text => text.Node?.Kind == StructureKind.CodeBlock).SelectMany(text => text.Runs).ToList();
        Assert.NotEmpty(block);
        Assert.All(block, run => Assert.Equal((0d, run.Face.Measure(run.Text, run.Size)), (run.LetterSpacing, run.Width)));

        // Assert: the code spans use the code face and the spacing of the heading and of the paragraph
        var lane = texts.SelectMany(text => text.Runs).Single(run => run.Text == "lane");
        var pear = texts.SelectMany(text => text.Runs).Single(run => run.Text == "pear");
        Assert.Equal((theme.InlineCode.Family, 1d), (lane.Face.Family, lane.LetterSpacing));
        Assert.Equal((theme.InlineCode.Family, 0.5), (pear.Face.Family, pear.LetterSpacing));
        Assert.Equal(pear.Face.Measure("pear", pear.Size) + (4 * 0.5), pear.Width, 3);
    }

    /// <summary>
    ///     Proves that the title of a long numbered heading hangs at the column of its depth: every line of the title after the
    ///     first starts at the gap of its level (the number being a row item of its own at the left edge), for each level,
    ///     inside the content area.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_NumberGap_LongHeadings_HangEveryLineAtTheTitleColumnOfItsLevel()
    {
        // Arrange
        var theme = TemplateTheme("heading-numbers: {enabled: true, gap: [30, 44]}\n");
        var markdown = $"# {Words(14)}\n\nText.\n\n## {Words(16)}\n\nMore text.\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;

        // Act
        var layout = PaginateParts([new PartInput("body", 0, null, false, document)], theme);

        // Assert: the number, then at least two title lines, all at the column of the level
        var headings = AllContent(layout).Where(text => text.Node?.Kind == StructureKind.Heading).GroupBy(text => text.Node).ToList();
        Assert.Equal(2, headings.Count);
        foreach (var (heading, column, number) in new[] { (headings[0], 72d + 30, "1"), (headings[1], 72d + 44, "1.1") })
        {
            var lines = heading.ToList();
            Assert.Equal((number, 72d), (lines[0].Text, lines[0].Bounds.X));
            var title = lines.Skip(1).ToList();
            Assert.True(title.Count > 1, number);
            Assert.All(title, line => Assert.Equal(column, line.Runs[0].X, 3));
            Assert.All(title, line => Assert.InRange(line.Bounds.Right, column, 540.01));
        }
    }

    /// <summary>
    ///     Proves that the entry of the contents for a long title hangs at the column of its level: the first line of the
    ///     title and every line after it start at the number gap of the level (past the indent of the level), whatever the
    ///     level, and every line stays inside the content area.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_NumberGap_LongContentsEntries_HangEveryLineAtTheTitleColumnOfItsLevel()
    {
        // Arrange
        var theme = TemplateTheme("heading-numbers: {enabled: true}\nnavigation: {toc: {number-gap: [34, 50]}}\n");
        var markdown = $"# {Words(30)}\n\nText.\n\n## {Words(30)}\n\nMore text.\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts = [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, document) { Start = PartStart.Next }];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert
        var entries = ContentOf(layout.Pages.Single(page => page.Identity!.PartId == "toc")).Skip(1).GroupBy(text => text.Node).ToList();
        Assert.Equal(2, entries.Count);
        foreach (var (entry, column) in new[] { (entries[0], 72d + 34), (entries[1], 72d + 14 + 50) })
        {
            var lines = entry.ToList();
            Assert.True(lines.Count > 1);
            Assert.Equal(column, lines[0].Runs.First(run => run.Text.StartsWith("alpha", StringComparison.Ordinal)).X, 3);
            Assert.All(lines.Skip(1), line => Assert.Equal(column, line.Runs[0].X, 3));
            Assert.All(lines, line => Assert.InRange(line.Bounds.Right, 72, 540.01));
        }
    }

    /// <summary>
    ///     Proves that a code span without a size of the theme is set at the scale of the text around it (a heading, a
    ///     paragraph, a list item), in the color and on the panel of that text, and that the text around it keeps its size.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_InlineCode_WithoutSize_ScalesWithTheSurroundingText()
    {
        // Arrange
        var theme = TemplateTheme("styles:\n  h1: {size: 30}\n  inline-code: {scale: 0.8}\n");
        const string markdown = "# Use `lane`\n\nKeep `pear` low.\n\n- Item `plum`\n";

        // Act
        var layout = PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document)], theme);

        // Assert
        var runs = AllContent(layout).SelectMany(text => text.Runs).ToList();
        Assert.Equal(24, runs.Single(run => run.Text == "lane").Size, 3);
        Assert.Equal(11 * 0.8, runs.Single(run => run.Text == "pear").Size, 3);
        Assert.Equal(11 * 0.8, runs.Single(run => run.Text == "plum").Size, 3);
        Assert.Equal(30, runs.Single(run => run.Text == "Use ").Size);
        Assert.Equal(11, runs.Single(run => run.Text == "Keep ").Size);
        Assert.All(runs.Where(run => run.Face.Family == theme.InlineCode.Family), run => Assert.Equal((theme.Body.Text.Color, null), (run.Color, run.Background)));
    }

    /// <summary>
    ///     Proves that the panel that the theme states for inline code is drawn behind a code span in a paragraph, a heading, a
    ///     list item, and a table cell and behind no other text, that a code span keeps the panel of the text around it when the
    ///     theme states none, and that code blocks do not take it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_InlineCodeBackground_IsDrawnBehindCodeSpansAndFallsBackToTheSurroundingPanel()
    {
        // Arrange
        var themed = TemplateTheme("styles:\n  inline-code: {background: \"#E8F0E0\"}\n  spans:\n    ph: {background: \"#EEF3FB\"}\n");
        var plain = TemplateTheme("styles:\n  spans:\n    ph: {background: \"#EEF3FB\"}\n");
        const string markdown = "# Use `lane`\n\nKeep `pear` low and [`fig` here]{.ph} now.\n\n- Item `plum`\n\n| Fruit |\n|---|\n| `kiwi` |\n\n```text\nlet code = 1\n```\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;

        // Act
        var runs = AllContent(PaginateParts([new PartInput("body", 0, null, false, document)], themed)).SelectMany(text => text.Runs).ToList();
        var reference = AllContent(PaginateParts([new PartInput("body", 0, null, false, document)], plain)).SelectMany(text => text.Runs).ToList();

        // Assert: the panel of the theme is behind each code span, also inside a span with a panel of its own
        var panel = Rgb.FromHex("#E8F0E0");
        string[] spans = ["lane", "pear", "fig", "plum", "kiwi"];
        Assert.All(runs.Where(run => spans.Contains(run.Text)), run => Assert.Equal(panel, run.Background));
        Assert.Equal(5, runs.Count(run => run.Background == panel));
        Assert.Equal(Rgb.FromHex("#EEF3FB"), runs.Single(run => run.Text == " here").Background);
        Assert.Null(runs.Single(run => run.Text == "let code = 1").Background);

        // Assert: without a panel in the theme a code span has none, or the one of the text around it
        Assert.All(reference.Where(run => spans.Contains(run.Text) && run.Text != "fig"), run => Assert.Null(run.Background));
        Assert.Equal(Rgb.FromHex("#EEF3FB"), reference.Single(run => run.Text == "fig").Background);
    }

    /// <summary>
    ///     Proves that an empty list item takes a row of its own at the line height of the list style times the size of its text
    ///     (the line height of the body without a list style), with its marker on that row, and that the text of the other
    ///     items is not changed by it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_ListLineHeight_EmptyItemRowAndDefault_FollowTheListStyle()
    {
        // Arrange
        var themed = TemplateTheme("styles:\n  list: {line-height: 1.8}\n");
        var plain = DefaultTheme();
        var list = new ListBlock(false, 1, true, [Item(), Item(Para("filled"))], Source, 1);

        // Act
        var tall = Paginator.Paginate(Doc(list), themed, FontLibrary.Default, "Test");
        var normal = Paginator.Paginate(Doc(list), plain, FontLibrary.Default, "Test");

        // Assert: the marker of the empty item is on a row as high as the line height says, and the next item follows it
        foreach (var (layout, lineHeight) in new[] { (tall, 1.8), (normal, plain.Body.Text.LineHeight) })
        {
            var content = ContentOf(layout.Pages[0]);
            Assert.Equal(3, content.Count);
            Assert.All(content.Take(2).Where(text => text.Node?.Kind == StructureKind.Label), marker => Assert.Equal(11 * lineHeight, marker.Bounds.Height, 3));
            Assert.Equal(11 * lineHeight, content[0].Bounds.Height, 3);
            Assert.Equal(StructureKind.Label, content[0].Node!.Kind);
            Assert.True(content[1].Bounds.Y >= content[0].Bounds.Bottom - 0.001);
            Assert.Equal("filled", content[2].Text);
        }
    }

    /// <summary>
    ///     Proves that a span inside strong text or a link, and a link inside a span, take the innermost style, and that
    ///     brackets and braces that do not form a span (a class that is not written as a class, a bracket without braces, a
    ///     brace without a bracket) are text, in the words and the report of the page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CharacterStyles_NestedStylesAndLiteralSyntax_InnermostWinsAndNonSpansStayText()
    {
        // Arrange
        var theme = TemplateTheme("styles:\n  spans:\n    ph: {color: \"#1F5FBF\", italic: true}\n    big: {size: 14}\n");
        const string markdown = "**bold [nested]{.ph} end** and [[inside]{.ph}](https://example.org) and [see [site](https://example.org) now]{.big}.\n\nLiteral [bracket] and {brace} and [x]{ghost} and \\[y\\]{.ph} stay.\n";

        // Act
        var layout = PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document)], theme);

        // Assert: the span in strong text is bold and italic in its color, the span in a link has its color, the link in a span has the link color at the size of the span
        var runs = AllContent(layout).SelectMany(text => text.Runs).ToList();
        var nested = runs.Single(run => run.Text == "nested");
        Assert.Equal((true, true, Rgb.FromHex("#1F5FBF")), (nested.Face.Bold, nested.Face.Italic, nested.Color));
        var inside = runs.Single(run => run.Text == "inside");
        Assert.Equal(Rgb.FromHex("#1F5FBF"), inside.Color);
        var site = runs.Single(run => run.Text == "site");
        Assert.Equal((DefaultTheme().Link.Color, 14d), (site.Color, site.Size));

        // Assert: the second paragraph is its words, unchanged, and nothing is reported
        Assert.Equal("Literal [bracket] and {brace} and [x]{ghost} and [y]{.ph} stay.", AllContent(layout).Single(text => text.Text.StartsWith("Literal", StringComparison.Ordinal)).Text);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a class that the theme does not define is reported once for each class (PM0036, a warning) however
    ///     often and wherever it is used, with the source and line of the Markdown block that used it and without a place for
    ///     the text of the theme, and that the text of such a span is drawn as the text around it.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CharacterStyles_UnknownClass_IsReportedOncePerClassWithSourceAndLine()
    {
        // Arrange: a theme that was bound with the classes and then lost them
        var bound = TemplateTheme("""
            styles:
              spans:
                label: {bold: true}
                ph: {italic: true}
                caps: {text-transform: uppercase}
            page-templates:
              default:
                header: {all: {left: "Doc [x]{.ph}", center: "Doc [y]{.ph}"}}
            """);
        var theme = bound with { Spans = new Dictionary<string, SpanStyle>() };
        const string markdown = "First paragraph.\n\nSecond [one]{.label} here.\n\nThird [two]{.label} and [three]{.caps}.\n";
        PartInput[] parts = [new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document)];

        // Act
        var layout = PaginateParts(parts, theme);

        // Assert: one report for each class, with the line of the first use where the text is Markdown
        var reports = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.SpanClassUnknown).ToList();
        Assert.Equal(3, reports.Count);
        Assert.All(reports, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        var label = Assert.Single(reports, d => d.Message.Contains("'label'", StringComparison.Ordinal));
        Assert.Equal(("t.md", 3), (label.Source, label.Line));
        var caps = Assert.Single(reports, d => d.Message.Contains("'caps'", StringComparison.Ordinal));
        Assert.Equal(("t.md", 5), (caps.Source, caps.Line));
        var header = Assert.Single(reports, d => d.Message.Contains("'ph'", StringComparison.Ordinal));
        Assert.Equal((null, null), (header.Source, header.Line));

        // Assert: the words are drawn as the text around them
        Assert.Contains(AllContent(layout), text => text.Text == "Second one here." && text.Runs.All(run => !run.Face.Bold));
        Assert.Contains(layout.Pages[0].Items.OfType<PlacedText>(), text => text.Role == ItemRole.Header && text.Text == "Doc x");
    }

    /// <summary>
    ///     Proves that a page template with styles of its own sets the cells of its header and footer with them (the size and
    ///     spacing of the cell style and the color of a class that it changes over the class of the theme), and reserves the
    ///     room that the larger text needs, so that the body starts lower than with the style of the theme.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TemplateStyles_ReachHeaderFooterCellsAndTheSpaceTheyReserve()
    {
        // Arrange
        const string slots = "    header: {all: {left: \"Orchard [Row]{.tint}\"}}\n    footer: {all: {left: \"Rev [A]{.tint}\"}}\n";
        const string head = "styles:\n  spans: {tint: {italic: true}}\npage-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n";
        var scoped = TemplateTheme(head + "    styles:\n      furn: {size: 50, letter-spacing: 2}\n      spans: {tint: {color: \"#1F5FBF\"}}\n" + slots);
        var plain = TemplateTheme(head + slots);
        PartInput[] parts = [new PartInput("a", 0, null, false, Doc(Para("Body text.")))];

        // Act
        var layout = PaginateParts(parts, scoped);
        var reference = PaginateParts(parts, plain);

        // Assert: the cells of the template have its size, spacing, and color
        Assert.DoesNotContain(layout.Diagnostics.Concat(reference.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
        static PlacedText Cell(PageLayout result, ItemRole role) => result.Pages[0].Items.OfType<PlacedText>().Where(item => item.Role == role).OrderBy(item => item.Bounds.X).First();
        foreach (var role in new[] { ItemRole.Header, ItemRole.Footer })
        {
            var runs = Cell(layout, role).Runs;
            Assert.All(runs, run => Assert.Equal((50d, 2d), (run.Size, run.LetterSpacing)));
            Assert.Equal(Rgb.FromHex("#1F5FBF"), runs[1].Color);
            Assert.NotEqual(Rgb.FromHex("#1F5FBF"), Cell(reference, role).Runs[1].Color);
        }

        // Assert: the larger text of the template reserves more room, so that the body starts lower
        Assert.True(ContentOf(layout.Pages[0])[0].Bounds.Y > ContentOf(reference.Pages[0])[0].Bounds.Y);
    }

    /// <summary>
    ///     Proves that a heading gap that asks for no more than the number and a space need puts the title of a heading where it
    ///     is without a gap, keeps the outline, and lays out the contents exactly as without the key, that a contents number gap
    ///     of 0 starts the titles one space after the widest number (earlier than the 0.6 em of a contents without the key), and
    ///     that a document without the keys is laid out as it always was.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextFidelity_NumberGapAtItsLeast_PlacesTitlesAndContentsWhereTheyWere()
    {
        // Arrange
        var none = TemplateTheme("heading-numbers: {enabled: true}\n");
        var least = TemplateTheme("heading-numbers: {enabled: true, gap: 0}\n");
        var tight = TemplateTheme("heading-numbers: {enabled: true, gap: 0}\nnavigation: {toc: {number-gap: 0}}\n");
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha Grove\n\nText.\n\n## Beta Row\n\nMore text.\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() => [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, markdown) { Start = PartStart.Next }];

        // Act
        var before = PaginateParts(Parts(), none);
        var after = PaginateParts(Parts(), least);
        var narrowed = PaginateParts(Parts(), tight);

        // Assert: the contents are the same items, and so is every line of the body but the numbers of the headings
        Assert.DoesNotContain(after.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(DescribePage(before.Pages[0]), DescribePage(after.Pages[0]));
        Assert.Equal(before.Outline.Select(entry => (entry.Title, entry.Depth, entry.Dest)), after.Outline.Select(entry => (entry.Title, entry.Depth, entry.Dest)));

        // Assert: the title of a heading starts where it started as the rest of the line
        var oldLines = ContentOf(before.Pages[1]);
        var newLines = ContentOf(after.Pages[1]);
        Assert.Equal(["1 Alpha Grove", "Text.", "1.1 Beta Row", "More text."], oldLines.Select(text => text.Text));
        Assert.Equal(["1", "Alpha Grove", "Text.", "1.1", "Beta Row", "More text."], newLines.Select(text => text.Text));
        var heading = oldLines[0].Runs[0];
        Assert.Equal(heading.X + heading.Face.Measure("1 ", heading.Size), newLines[1].Runs[0].X, 3);
        var sub = oldLines[2].Runs[0];
        Assert.Equal(sub.X + sub.Face.Measure("1.1 ", sub.Size), newLines[4].Runs[0].X, 3);

        // Assert: a contents number gap of 0 puts the title one space after the widest number, where the default is 0.6 em
        var wide = ContentOf(before.Pages[0]).First(text => text.Text.StartsWith("1 Alpha", StringComparison.Ordinal)).Runs;
        var narrow = ContentOf(narrowed.Pages[0]).First(text => text.Text.StartsWith("1 Alpha", StringComparison.Ordinal)).Runs;
        var space = wide[0].Face.Measure(" ", wide[0].Size);
        Assert.Equal((0.6 * wide[0].Size) - space, wide[2].X - narrow[2].X, 3);
    }

    /// <summary>
    ///     Proves that a contents number gap that states, for each level, the column that the level has without one (the widest
    ///     number of the level and 0.6 em) lays out the contents exactly as without the key, and that a gap that is one point
    ///     wider moves the titles of the level.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextFidelity_ContentsNumberGapAtItsOwnColumn_LaysOutAsBefore()
    {
        // Arrange
        var none = TemplateTheme("heading-numbers: {enabled: true}\n");
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha Grove\n\nText.\n\n## Beta Row\n\nMore text.\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() => [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, markdown) { Start = PartStart.Next }];
        var before = PaginateParts(Parts(), none);
        var entries = ContentOf(before.Pages[0]).Skip(1).ToList();
        double Column(string number) => entries.SelectMany(line => line.Runs).Single(run => run.Text == number) is var run ? run.Width + (0.6 * run.Size) : 0;
        static string Gap(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        var own = TemplateTheme($"heading-numbers: {{enabled: true}}\nnavigation: {{toc: {{number-gap: [{Gap(Column("1"))}, {Gap(Column("1.1"))}]}}}}\n");
        var wider = TemplateTheme($"heading-numbers: {{enabled: true}}\nnavigation: {{toc: {{number-gap: [{Gap(Column("1") + 1)}, {Gap(Column("1.1"))}]}}}}\n");

        // Act
        var after = PaginateParts(Parts(), own);
        var moved = PaginateParts(Parts(), wider);

        // Assert
        Assert.DoesNotContain(after.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(DescribeRuns(before), DescribeRuns(after));
        Assert.Equal(before.Pages.Select(DescribePage), after.Pages.Select(DescribePage));
        Assert.NotEqual(DescribeRuns(before), DescribeRuns(moved));
    }

    /// <summary>
    ///     Proves that a theme that states the settings of the contents at their defaults (the leader character, the indent of
    ///     each level, the gap before the page label, and the connector none) lays out the contents and the body exactly as a
    ///     theme that states none of them, and that a changed value does change the contents.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextFidelity_ContentsDefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        var none = TemplateTheme("heading-numbers: {enabled: true}\n");
        var restated = TemplateTheme("heading-numbers: {enabled: true}\nnavigation: {toc: {leader: \".\", indent: 14, page-gap: 6, connector: none}}\n");
        var changed = TemplateTheme("heading-numbers: {enabled: true}\nnavigation: {toc: {leader: \".\", indent: 20, page-gap: 6, connector: none}}\n");
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha Grove\n\nText.\n\n## Beta Row\n\nMore text.\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() => [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, markdown) { Start = PartStart.Next }];

        // Act
        var before = PaginateParts(Parts(), none);
        var after = PaginateParts(Parts(), restated);
        var different = PaginateParts(Parts(), changed);

        // Assert
        Assert.DoesNotContain(after.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(DescribeRuns(before), DescribeRuns(after));
        Assert.Equal(before.Pages.Select(DescribePage), after.Pages.Select(DescribePage));
        Assert.NotEqual(DescribeRuns(before), DescribeRuns(different));
    }

    /// <summary>
    ///     Proves that a theme that states the signatory settings at their defaults (the table layout with the default rows,
    ///     row style, signer gap, line style, length, and drop, and the empty text without a place) lays out the groups of
    ///     signers exactly as a theme that states none of them, in the table layout and in the stacked layout, and that a
    ///     changed value does change the page.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TextFidelity_SignatoryDefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        const string restated = "  rows: [\"{signature-line} {date-line}\", \"{name}\", \"{role}\", \"{company}\"]\n  row-style: body\n  signer-gap: 14\n  line: {style: rule, length: 160, drop: 1.5}\n  empty-text: {inset: 0}\n";
        var tableNone = TemplateTheme("name: Plain\n");
        var tableRestated = TemplateTheme("signatories:\n  layout: table\n" + restated);
        var stackedNone = TemplateTheme("signatories:\n  layout: stacked\n");
        var stackedRestated = TemplateTheme("signatories:\n  layout: stacked\n" + restated);
        var stackedChanged = TemplateTheme("signatories:\n  layout: stacked\n  signer-gap: 20\n");
        var people = new MetaList([
            new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar("Ann Author")), new KeyValuePair<string, MetaValue>("role", new MetaScalar("Writer"))]),
            new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar("Bob Boss"))])
        ]);
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Sign")).With("author", people);
        PartInput[] parts = [new PartInput("sign", 0, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories }];
        PageLayout Lay(Theme theme) => Paginator.Paginate(parts, theme, FontLibrary.Default, metadata);

        // Act
        var table = Lay(tableNone);
        var stacked = Lay(stackedNone);

        // Assert
        Assert.DoesNotContain(table.Diagnostics.Concat(stacked.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(AllContent(table), text => text.Text == "N/A");
        Assert.Equal(DescribeItems(table), DescribeItems(Lay(tableRestated)));
        Assert.Equal(DescribeItems(stacked), DescribeItems(Lay(stackedRestated)));
        Assert.NotEqual(DescribeItems(stacked), DescribeItems(Lay(stackedChanged)));
        Assert.NotEqual(DescribeItems(table), DescribeItems(stacked));
    }

    /// <summary>
    ///     Proves that small capitals reach every kind of text through the whole layout: the lower case letters of a heading,
    ///     a paragraph, the header and a cell of a table, a caption, and the entry of the contents are drawn as capitals at the
    ///     small size of their style, everything else (and a span that resets the variant) at the full size, and that the
    ///     runs of the page are as wide as they were measured.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SmallCaps_HeadingsParagraphsTablesCaptionsSpansAndContents_DrawCapitalsAtTheSmallSize()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              h1: {font-variant: small-caps, small-caps-size: 75%}
              body: {font-variant: small-caps}
              table: {font-variant: small-caps}
              caption: {font-variant: small-caps, small-caps-size: 50%}
              toc-2: {font-variant: small-caps}
              spans: {plain: {font-variant: normal}}
            """);
        const string markdown = "# Pear Grove\n\nHarbor rows, [fine]{.plain} pears.\n\n## Beta Row\n\nTable: Pear sizes\n\n| Pear | Weight |\n|---|---|\n| pip | kin |\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts = [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, document) { Start = PartStart.Next }];

        // Act
        var layout = PaginateParts(parts, theme);
        var body = ContentOf(layout.Pages.Single(page => page.Identity!.PartId == "body"));
        var contents = ContentOf(layout.Pages.Single(page => page.Identity!.PartId == "toc"));
        PlacedText Line(string text) => body.Single(item => item.Text == text);

        // Assert: every run is as wide as its text at its size, and nothing is reported
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        foreach (var run in layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).Where(run => run.Text.Trim().Length > 0))
        {
            Assert.Equal(run.Face.Measure(run.Text, run.Size) + (run.Text.Length * run.LetterSpacing), run.Width, 6);
        }

        // Assert: the heading, at 75% of the size of the heading
        var heading = Line("PEAR GROVE").Runs;
        var h1 = theme.GetHeading(1).Text.Size;
        Assert.Equal(["P", "EAR", " G", "ROVE"], heading.Select(run => run.Text));
        Assert.Equal([h1, h1 * 0.75, h1, h1 * 0.75], heading.Select(run => run.Size));

        // Assert: the paragraph at 80%, with the span that resets the variant as it was written
        var size = theme.Body.Text.Size;
        var paragraph = Line("HARBOR ROWS, fine PEARS.").Runs;
        Assert.Equal(["H", "ARBOR", " ", "ROWS", ", fine ", "PEARS", "."], paragraph.Select(run => run.Text));
        Assert.Equal([size, size * 0.8, size, size * 0.8, size, size * 0.8, size], paragraph.Select(run => run.Size));

        // Assert: the caption at 50%, the header and a cell of the table at 80%
        var caption = body.Single(item => item.Text.StartsWith("TABLE 1", StringComparison.Ordinal)).Runs;
        Assert.Equal(caption.Max(run => run.Size) * 0.5, caption.Min(run => run.Size));
        var header = Line("PEAR").Runs;
        Assert.Equal(["P", "EAR"], header.Select(run => run.Text));
        var cell = Line("PIP").Runs;
        Assert.Equal(["PIP"], cell.Select(run => run.Text));
        Assert.Equal(header[0].Size * 0.8, cell[0].Size);

        // Assert: the title of the entry of the contents is in pieces, its leader and page label are whole at the full size
        var entry = contents.Single(item => item.Text.StartsWith("BETA ROW", StringComparison.Ordinal)).Runs;
        Assert.Equal(["B", "ETA", " R", "OW"], entry.Take(4).Select(run => run.Text));
        Assert.Equal([size, size * 0.8, size, size * 0.8], entry.Take(4).Select(run => run.Size));
        Assert.All(entry.Skip(4), run => Assert.Equal(size, run.Size));
        Assert.Equal(theme.Page.Margins.Left + theme.Page.ContentWidth, contents.Single(item => item.Text.StartsWith("BETA ROW", StringComparison.Ordinal)).Bounds.Right, 3);
    }

    /// <summary>
    ///     Proves that small capitals wrap by what is drawn: the lines of a long paragraph never leave the content area, each
    ///     line is as wide as its runs, the words are whole and in order (the text with its lower case letters as capitals),
    ///     and the text takes no more lines than the capitals at full size would.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SmallCaps_LongParagraph_WrapsByTheDrawnWidthAndKeepsWordsWhole()
    {
        // Arrange
        var caps = TemplateTheme("styles:\n  body: {font-variant: small-caps, small-caps-size: 90%}\n");
        var full = TemplateTheme("styles:\n  body: {font-variant: small-caps, small-caps-size: 100%}\n");
        var text = Words(120);

        // Act
        var layout = PaginateParts([new PartInput("body", 0, null, false, Doc(Para(text)))], caps);
        var wide = PaginateParts([new PartInput("body", 0, null, false, Doc(Para(text)))], full);
        var lines = AllContent(layout);

        // Assert
        Assert.True(lines.Count > 5);
        Assert.Equal(text.ToUpperInvariant(), string.Join(' ', lines.Select(line => line.Text)));
        Assert.All(lines, line => Assert.InRange(line.Bounds.Right, 72, 540.001));
        Assert.All(lines, line => Assert.Equal(line.Runs.Sum(run => run.Width), line.Bounds.Width, 6));
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.Contains(run.Size, new[] { caps.Body.Text.Size, caps.Body.Text.Size * 0.9 }));
        Assert.True(lines.Count <= AllContent(wide).Count);
    }

    /// <summary>
    ///     Proves that small capitals of the furniture style reach the cells of the header and the footer (several runs of two
    ///     sizes, the right cell still at the right edge) and the lines of a text layer of its own style (wrapped inside the
    ///     box by the drawn widths).
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SmallCaps_HeaderFooterCellsAndTextLayers_DrawCapitalsAtTheSmallSize()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              furn: {size: 10, font-variant: small-caps}
              note: {size: 10, font-variant: small-caps, small-caps-size: 60%}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {left: "Harbor Row", right: "p. {page}"}}
                footer: {all: {center: "Pear tree"}}
                layers:
                  - {id: note, kind: text, style: note, box: {left: 72, width: 150, top: 200, height: 300}, text: [{text: "alpha Beta gamma delta epsilon zeta eta theta iota kappa lambda", style: note}]}
            """);

        // Act
        var layout = PaginateParts([new PartInput("a", 0, null, false, Doc(Para("Body text.")))], theme);
        PlacedText Cell(ItemRole role, double minX = 0) => layout.Pages[0].Items.OfType<PlacedText>().OrderBy(item => item.Bounds.X).First(item => item.Role == role && item.Bounds.X >= minX);
        var left = Cell(ItemRole.Header);
        var right = layout.Pages[0].Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Header && item.Text.StartsWith('P'));
        var footer = Cell(ItemRole.Footer);
        var lines = layout.Pages[0].Items.OfType<PlacedTextBlock>().Single().Lines;

        // Assert: the header cells and the footer cell are made of runs at the two sizes
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(["H", "ARBOR", " R", "OW"], left.Runs.Select(run => run.Text));
        Assert.Equal([10d, 8, 10, 8], left.Runs.Select(run => run.Size));
        Assert.Equal(["P", ". 1"], right.Runs.Select(run => run.Text));
        Assert.Equal(540, right.Bounds.Right, 0.01);
        Assert.Equal(["P", "EAR", " ", "TREE"], footer.Runs.Select(run => run.Text));
        Assert.Equal(306, footer.Bounds.X + (footer.Bounds.Width / 2), 0.01);
        Assert.All(new[] { left, right, footer }, cell => Assert.Equal(cell.Runs.Sum(run => run.Width), cell.Bounds.Width, 6));

        // Assert: the layer wraps by the drawn widths inside its box, with every word whole
        Assert.Equal("ALPHA BETA GAMMA DELTA EPSILON ZETA ETA THETA IOTA KAPPA LAMBDA", string.Join(' ', lines.Select(line => line.Text)));
        Assert.All(lines, line => Assert.True(line.Bounds.Width <= 150.01, line.Text));
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.Contains(run.Size, new[] { 10d, 6d }));
        Assert.All(lines.SelectMany(line => line.Runs), run => Assert.Equal(run.Face.Measure(run.Text, run.Size), run.Width, 9));
    }

    /// <summary>
    ///     Proves that the space before a block that a style keeps at the top of a page is kept on every page that the block
    ///     begins, however the page began: when the heading style starts a page, when a part starts a new page, and when the
    ///     flow runs into a new page, and that the same document without the key starts every page at the top of the content.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_KeepSpaceAtTop_PagesThatABlockBegins_KeepTheSpaceBeforeIt()
    {
        // Arrange
        static Theme Themed(string h1, string body) => TemplateTheme($"styles:\n  h1: {{{h1}}}\n  body: {{{body}}}\n");
        var top = Themed("space-before: 36, start: next", "space-before: 12").Page.Margins.Top;
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha\n\nText.\n\n# Beta\n\nMore.\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] OnePart() => [new PartInput("body", 0, null, false, markdown)];
        static PartInput[] TwoParts() => [new PartInput("a", 0, null, false, Doc(Head(1, "Alpha"), Para("Text."))), new PartInput("b", 1, null, false, Doc(Head(1, "Beta"), Para("More."))) { Start = PartStart.Next }];
        static PartInput[] Flow() => [new PartInput("body", 0, null, false, Doc(Enumerable.Range(1, 120).Select(i => (Block)Para($"Line {i}")).ToArray()))];
        static double[] Tops(PageLayout layout) => [.. layout.Pages.Select(page => ContentOf(page)[0].Bounds.Y)];

        // Act: a heading that starts a page
        var startedKept = PaginateParts(OnePart(), Themed("space-before: 36, start: next, keep-space-at-top: true", "space-before: 12"));
        var startedDropped = PaginateParts(OnePart(), Themed("space-before: 36, start: next", "space-before: 12"));

        // Act: a part that starts a page, and a flow that runs into new pages
        var partKept = PaginateParts(TwoParts(), Themed("space-before: 36, keep-space-at-top: true", "space-before: 12"));
        var flowKept = PaginateParts(Flow(), Themed("space-before: 36", "space-before: 12, keep-space-at-top: true"));
        var flowDropped = PaginateParts(Flow(), Themed("space-before: 36", "space-before: 12"));

        // Assert: both headings are 36 points below the top of the content area, and without the key at the top
        Assert.Equal([top + 36, top + 36], Tops(startedKept));
        Assert.Equal([top, top], Tops(startedDropped));
        Assert.Equal([top + 36, top + 36], Tops(partKept));

        // Assert: the pages of a flow each begin with the 12 points of the body, which take room from the page
        Assert.True(flowKept.PageCount > 2);
        Assert.All(Tops(flowKept), y => Assert.Equal(top + 12, y, 6));
        Assert.All(Tops(flowDropped), y => Assert.Equal(top, y, 6));
        Assert.True(flowKept.PageCount >= flowDropped.PageCount);
        Assert.Equal(ContentLines(flowDropped), ContentLines(flowKept));
        Assert.DoesNotContain(flowKept.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves, through the pages of a contents, that a drawn connector is a stem and a tick in the color of the connector
    ///     at the hand-computed place (the stem at the indent of its entry from the bottom of the row above to the bottom of the
    ///     tick, or to the bottom of its row when another entry of its level follows, the tick as long as the length, 0.26 em
    ///     above the baseline), that the title of the entry begins after the
    ///     length, and that a tight leader ends at the same x on every entry with its characters one advance apart.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocConnectorLineAndLeaderSpacing_DrawHairlinesAndSetTheLeaderSolid()
    {
        // Arrange
        var theme = TemplateTheme("""
            heading-numbers: {enabled: true}
            navigation:
              toc:
                connector: {style: line, color: "#2F6B3A", width: 0.75, length: 8, levels: [2]}
                leader: {glyph: ".", spacing: 0}
            """);
        var green = Rgb.FromHex("#2F6B3A");
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha\n\nText.\n\n## Beta\n\nMore.\n\n## Gamma\n\nLast.\n")], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts = [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, markdown) { Start = PartStart.Next }];

        // Act
        var layout = PaginateParts(parts, theme);
        var page = layout.Pages.Single(item => item.Identity!.PartId == "toc");
        var lines = ContentOf(page);
        var alpha = lines.Single(line => line.Text.StartsWith("1 Alpha", StringComparison.Ordinal));
        var beta = lines.Single(line => line.Text.Contains("Beta", StringComparison.Ordinal));
        var gamma = lines.Single(line => line.Text.Contains("Gamma", StringComparison.Ordinal));
        var hairlines = page.Items.OfType<PlacedRule>().Where(rule => rule.Color == green).ToList();
        var entry = theme.GetTocEntryStyle(2).Text;
        var baseline = beta.Runs[0].Face.BaselineOffset(entry.Size, entry.LineHeight * entry.Size);
        var tickTop = baseline - (0.26 * entry.Size) - (0.75 / 2);

        // Assert: no connector for the top level; a stem and a tick for each of the other two, stems first
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(4, hairlines.Count);
        var stems = hairlines.Where(rule => Math.Abs(rule.Bounds.Width - 0.75) < 1e-9).ToList();
        var ticks = hairlines.Where(rule => Math.Abs(rule.Bounds.Width - 8) < 1e-9).ToList();
        Assert.Equal(2, stems.Count);
        Assert.Equal(2, ticks.Count);

        // Assert: the stem starts where the row above ends, runs on to the end of its row when an entry of its level follows (so
        // the hairline is continuous), and ends at the bottom of its tick for the last entry of the level
        Assert.Equal([alpha.Bounds.Bottom, beta.Bounds.Bottom], stems.Select(stem => stem.Bounds.Y).ToArray(), new DoubleComparer());
        Assert.Equal([beta.Bounds.Bottom, gamma.Bounds.Y + tickTop + 0.75], stems.Select(stem => stem.Bounds.Bottom).ToArray(), new DoubleComparer());
        Assert.All(stems.Concat(ticks), rule => Assert.Equal(72 + 14, rule.Bounds.X, 6));
        Assert.Equal([beta.Bounds.Y + tickTop, gamma.Bounds.Y + tickTop], ticks.Select(tick => tick.Bounds.Y).ToArray(), new DoubleComparer());
        Assert.All(ticks, tick => Assert.Equal(0.75, tick.Bounds.Height, 6));

        // Assert: the number of the entry starts after the length of the connector, where the title follows its number
        Assert.Equal(theme.Page.Margins.Left + 14 + 8, beta.Runs.Single(run => run.Text == "1.1").X, 6);
        Assert.Equal(beta.Runs.Single(run => run.Text == "1.1").X, gamma.Runs.Single(run => run.Text == "1.2").X, 6);

        // Assert: the leader is made of dots one advance apart that end at the same x on every entry, before the page label
        var advance = alpha.Runs[0].Face.Measure(".", alpha.Runs[0].Size);
        var ends = new List<double>();
        foreach (var line in new[] { alpha, beta, gamma })
        {
            var leader = line.Runs.Single(run => run.Text.Length > 0 && run.Text.All(c => c == '.'));
            Assert.Equal(leader.Text.Length * advance, leader.Width, 6);
            Assert.Equal(0, leader.LetterSpacing);
            ends.Add(leader.X + leader.Width);
            Assert.Equal(leader.X + leader.Width + 6, line.Runs[^1].X, 3);
        }

        Assert.All(ends, end => Assert.Equal(ends[0], end, 3));
    }

    /// <summary>
    ///     Proves, through the pages of a contents, that a stated leader spacing sets the pitch of the leader: with a positive
    ///     spacing and a glyph other than the dot the characters are that far apart (through the letter spacing of the run),
    ///     with a spacing below the advance of the glyph they are one advance apart (never overlapping), and in both the leader
    ///     of every entry ends at the same x, a page gap before the widest page label.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocLeaderSpacing_PositiveSpacingCustomGlyphAndClamp_SetThePitchAndTheCommonEnd()
    {
        // Arrange
        const string markdown = "# Alpha\n\nText.\n\n## Beta Row\n\nMore.\n\n## Gamma\n\nLast.\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() => [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, document) { Start = PartStart.Next }];
        static Theme Themed(string spacing) => TemplateTheme($"heading-numbers: {{enabled: true}}\nnavigation:\n  toc:\n    leader: {{glyph: \"-\", spacing: {spacing}}}\n");
        var spaced = Themed("5");
        var tight = Themed("0.5");

        // Act
        var wide = PaginateParts(Parts(), spaced);
        var solid = PaginateParts(Parts(), tight);

        // Assert
        Assert.DoesNotContain(wide.Diagnostics.Concat(solid.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
        var wideLines = ContentOf(wide.Pages.Single(page => page.Identity!.PartId == "toc")).Skip(1).ToList();
        var solidLines = ContentOf(solid.Pages.Single(page => page.Identity!.PartId == "toc")).Skip(1).ToList();
        Assert.Equal(3, wideLines.Count);
        var advance = wideLines[0].Runs[0].Face.Measure("-", wideLines[0].Runs[0].Size);
        Assert.InRange(advance, 0.5, 5);

        // Assert: for each theme, the characters are one pitch apart (the letter spacing makes up the difference), and the
        // leader of every entry ends a page gap before the widest label
        foreach (var (lines, theme, pitch) in new[] { (wideLines, spaced, 5d), (solidLines, tight, advance) })
        {
            var widest = lines.Max(line => line.Runs[^1].Width);
            var end = theme.Page.Margins.Left + theme.Page.ContentWidth - widest - theme.Navigation.Toc.PageGap;
            foreach (var line in lines)
            {
                var leader = line.Runs.Single(run => run.Text.Length > 1 && run.Text.All(c => c == '-'));
                Assert.Equal(leader.Text.Length * pitch, leader.Width, 6);
                Assert.Equal(pitch - advance, leader.LetterSpacing, 6);
                Assert.Equal(end, leader.X + leader.Width, 3);
                Assert.Equal(line.Bounds.Right, line.Runs[^1].X + line.Runs[^1].Width, 3);
                Assert.Equal(theme.Page.Margins.Left + theme.Page.ContentWidth, line.Bounds.Right, 3);
            }
        }

        // Assert: the wider spacing leaves fewer characters on the same line
        Assert.All(wideLines.Zip(solidLines), pair => Assert.True(pair.First.Runs.Single(run => run.Text.All(c => c == '-') && run.Text.Length > 1).Text.Length < pair.Second.Runs.Single(run => run.Text.All(c => c == '-') && run.Text.Length > 1).Text.Length));
    }

    /// <summary>
    ///     Proves, through the pages of a contents that is longer than a page, that the stem of a drawn connector bridges the
    ///     rows of the deeper entries between two entries of its level (a level 3 entry between two level 2 siblings), runs
    ///     on to the end of the page and begins again at the top of the next page without reaching above the content, and
    ///     that no stem is left after the last entry of its level (the last sibling ends at its tick).
    /// </summary>
    [Fact]
    public void LayoutSubsystem_TocConnectorLine_NestedEntriesAcrossPages_BridgeTheStemAndLeaveNoOrphan()
    {
        // Arrange
        var text = new System.Text.StringBuilder("# Alpha\n\nText.\n\n");
        foreach (var i in Enumerable.Range(1, 60))
        {
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"## Item {i:D2}\n\nText.\n\n");
            if (i % 5 == 0)
            {
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $"### Sub {i:D2}\n\nText.\n\n");
            }
        }

        var theme = TemplateTheme("navigation:\n  toc:\n    depth: 3\n    connector: {style: line, color: \"#2F6B3A\", width: 0.5, length: 8, levels: [2, 3]}\n");
        var green = Rgb.FromHex("#2F6B3A");
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", text.ToString())], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] parts = [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, document) { Start = PartStart.Next }];
        const double Tolerance = 1e-6;
        var left = theme.Page.Margins.Left;

        // Act
        var layout = PaginateParts(parts, theme);
        var pages = layout.Pages.Where(page => page.Identity!.PartId == "toc").ToList();

        // Assert: the contents run over several pages, and every entry has a tick (60 of level 2 and 12 of level 3)
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(pages.Count >= 2);
        List<PlacedRule> Hairlines(Page page) => [.. page.Items.OfType<PlacedRule>().Where(rule => rule.Color == green)];
        Assert.Equal(60 + 12, pages.Sum(page => Hairlines(page).Count(rule => Math.Abs(rule.Bounds.Width - 8) < Tolerance)));
        Assert.Equal(12, pages.Sum(page => Hairlines(page).Count(rule => Math.Abs(rule.Bounds.Width - 0.5) < Tolerance && Math.Abs(rule.Bounds.X - (left + 28)) < Tolerance)));

        // Assert: the stems of level 2 form one line on each page, with no gap between two stems (also over the rows of the
        // level 3 entries), and they stay between the first and the last row of the page
        var all = new List<PlacedRule>();
        foreach (var page in pages)
        {
            var rows = ContentOf(page);
            var stems = Hairlines(page).Where(rule => Math.Abs(rule.Bounds.Width - 0.5) < Tolerance && Math.Abs(rule.Bounds.X - (left + 14)) < Tolerance).OrderBy(rule => rule.Bounds.Y).ToList();
            Assert.NotEmpty(stems);
            all.AddRange(stems);
            for (var i = 1; i < stems.Count; i++)
            {
                Assert.True(stems[i].Bounds.Y <= stems[i - 1].Bounds.Bottom + Tolerance, $"gap in the stem before {stems[i].Bounds}");
            }

            Assert.True(stems.Min(stem => stem.Bounds.Y) >= rows.Min(row => row.Bounds.Y) - Tolerance);
            Assert.True(stems.Max(stem => stem.Bounds.Bottom) <= rows.Max(row => row.Bounds.Bottom) + Tolerance);
        }

        // Assert: a level 3 entry between two siblings is crossed by the stem of its parent, which also covers the row of the next sibling
        var between = pages.Single(page => ContentOf(page).Any(row => row.Text.Contains("Sub 05", StringComparison.Ordinal)));
        var sub = ContentOf(between).Single(row => row.Text.Contains("Sub 05", StringComparison.Ordinal));
        var covering = Hairlines(between).Where(rule => Math.Abs(rule.Bounds.X - (left + 14)) < Tolerance && Math.Abs(rule.Bounds.Width - 0.5) < Tolerance && rule.Bounds.Y <= sub.Bounds.Y + Tolerance && rule.Bounds.Bottom >= sub.Bounds.Bottom - Tolerance);
        Assert.Single(covering);
        Assert.Single(Hairlines(between), rule => Math.Abs(rule.Bounds.X - (left + 28)) < Tolerance && Math.Abs(rule.Bounds.Width - 0.5) < Tolerance && rule.Bounds.Bottom > sub.Bounds.Y && rule.Bounds.Bottom < sub.Bounds.Bottom);

        // Assert: the first page ends with the stem running on to the bottom of its last row, the next page begins with a stem at the
        // top of its first row (not above it), and the last page ends with the tick of the last entry
        var first = pages[0];
        Assert.Equal(ContentOf(first).Max(row => row.Bounds.Bottom), Hairlines(first).Where(rule => Math.Abs(rule.Bounds.X - (left + 14)) < Tolerance && Math.Abs(rule.Bounds.Width - 0.5) < Tolerance).Max(stem => stem.Bounds.Bottom), 6);
        var second = pages[1];
        var secondFirstRow = ContentOf(second).MinBy(row => row.Bounds.Y)!;
        var secondStems = Hairlines(second).Where(rule => Math.Abs(rule.Bounds.Width - 0.5) < Tolerance && rule.Bounds.Height > 1).ToList();
        Assert.Equal(secondFirstRow.Bounds.Y, secondStems.Min(stem => stem.Bounds.Y), 6);
        var last = pages[^1];
        var lastTick = Hairlines(last).Where(rule => Math.Abs(rule.Bounds.Width - 8) < Tolerance && Math.Abs(rule.Bounds.X - (left + 14)) < Tolerance).MaxBy(tick => tick.Bounds.Y)!;
        var lastStem = Hairlines(last).Where(rule => Math.Abs(rule.Bounds.X - (left + 14)) < Tolerance && Math.Abs(rule.Bounds.Width - 0.5) < Tolerance).MaxBy(stem => stem.Bounds.Bottom)!;
        Assert.Equal(lastTick.Bounds.Bottom, lastStem.Bounds.Bottom, 6);

        // Assert: the entry of level 3 that comes after the last entry of level 2 has no stem of level 2 running through its row
        var lastSub = ContentOf(last).Single(row => row.Text.Contains("Sub 60", StringComparison.Ordinal));
        Assert.True(lastStem.Bounds.Bottom <= lastSub.Bounds.Y + Tolerance);
    }

    /// <summary>
    ///     Proves, through the pages of a contents, that a stated number gap that is below what the widest number of a level
    ///     needs starts every title of the level at the widest number and one space (numbers 1.1 to 1.10 here, with shorter
    ///     peers), that a gap above it is kept as stated, and that the numbers of the level start at the same place.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_NumberGapContents_WidestNumberOfSeveralDigits_SetsTheColumnOfTheTitles()
    {
        // Arrange
        var text = new System.Text.StringBuilder("# Alpha\n\nText.\n\n");
        foreach (var i in Enumerable.Range(1, 10))
        {
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"## Pear\n\nText {i}.\n\n");
        }

        var document = MarkdownParser.Parse([new MarkdownSource("t.md", text.ToString())], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() => [new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc }, new PartInput("body", 1, null, false, document) { Start = PartStart.Next }];
        static Theme Themed(string gaps) => TemplateTheme($"heading-numbers: {{enabled: true}}\nnavigation: {{toc: {{number-gap: {gaps}}}}}\n");

        // Act
        List<PlacedText> Entries(Theme theme) => [.. ContentOf(PaginateParts(Parts(), theme).Pages.Single(page => page.Identity!.PartId == "toc")).Skip(1)];
        var below = Entries(Themed("[20, 1]"));
        var above = Entries(Themed("[20, 60]"));

        // Assert: the numbers 1.1 to 1.10 are at the indent of their level, the widest of them is 1.10
        Assert.Equal(11, below.Count);
        var numbers = below.Skip(1).Select(line => line.Runs.Single(run => run.Text.StartsWith("1.", StringComparison.Ordinal))).ToList();
        Assert.Equal(["1.1", "1.2", "1.3", "1.4", "1.5", "1.6", "1.7", "1.8", "1.9", "1.10"], numbers.Select(run => run.Text));
        Assert.All(numbers, run => Assert.Equal(72 + 14, run.X, 6));
        var widest = numbers[^1];
        Assert.True(widest.Width > numbers[0].Width);

        // Assert: every title of level 2 starts one space after the widest number, whatever the width of its own number
        var column = widest.X + widest.Width + widest.Face.Measure(" ", widest.Size);
        Assert.All(below.Skip(1), line => Assert.Equal(column, line.Runs.Single(run => run.Text == "Pear").X, 3));

        // Assert: the gap of level 1 is above its floor and kept, and a gap of 60 for level 2 is kept as stated
        Assert.Equal(72 + 20, below[0].Runs.Single(run => run.Text == "Alpha").X, 3);
        Assert.All(above.Skip(1), line => Assert.Equal(72 + 14 + 60, line.Runs.Single(run => run.Text == "Pear").X, 3));
    }

    /// <summary>
    ///     Proves that the space that a style keeps at the top of a page takes part in the alignment of the content (a page
    ///     whose content is centered moves down by half the kept space, one whose content is at the bottom still ends at the
    ///     bottom), keeps the distances between the later rows as they are, and takes part in the decision where the page
    ///     breaks (a page that has the room for one more row without the kept space breaks before it), and that the space
    ///     is not applied to the later rows or the pages that no such block begins.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_KeepSpaceAtTop_AlignmentAndTightPage_CountTheKeptSpaceOnTheFirstRowOnly()
    {
        // Arrange
        static Theme Themed(string valign, bool keep) => TemplateTheme(
            $"styles:\n  h1: {{size: 10, line-height: 1.2, space-before: 36, space-after: 0{(keep ? ", keep-space-at-top: true" : string.Empty)}}}\n  body: {{size: 10, line-height: 1.2, space-before: 0, space-after: 0}}\n"
            + $"page-templates:\n  default:\n    content: {{valign: {valign}}}\n");
        static PartInput[] Short() => [new PartInput("body", 0, null, false, Doc(Head(1, "Alpha"), Para("Short text."), Para("More text.")))];
        static PartInput[] Flow() => [new PartInput("body", 0, null, false, Doc([Head(1, "Alpha"), .. Enumerable.Range(1, 120).Select(i => (Block)Para($"Line {i}"))]))];
        static double[] Tops(PageLayout layout) => [.. ContentOf(layout.Pages[0]).Select(text => text.Bounds.Y)];

        // Act
        var middleKept = PaginateParts(Short(), Themed("middle", true));
        var middleDropped = PaginateParts(Short(), Themed("middle", false));
        var bottomKept = PaginateParts(Short(), Themed("bottom", true));
        var bottomDropped = PaginateParts(Short(), Themed("bottom", false));

        // Assert: centered, the kept 36 points count in the free room, so the first row moves down by half of them
        Assert.DoesNotContain(middleKept.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(3, Tops(middleKept).Length);
        Assert.Equal(Tops(middleDropped)[0] + 18, Tops(middleKept)[0], 6);

        // Assert: at the bottom, the last row still ends at the bottom whatever the kept space
        Assert.Equal(Tops(bottomDropped)[0], Tops(bottomKept)[0], 6);
        Assert.Equal(ContentOf(bottomDropped.Pages[0])[^1].Bounds.Bottom, ContentOf(bottomKept.Pages[0])[^1].Bounds.Bottom, 6);

        // Assert: the distances between the rows are those of the same page without the kept space (the space is not applied to later rows)
        foreach (var (kept, dropped) in new[] { (middleKept, middleDropped), (bottomKept, bottomDropped) })
        {
            var keptTops = Tops(kept);
            var droppedTops = Tops(dropped);
            Assert.Equal(droppedTops.Zip(droppedTops.Skip(1), (a, b) => b - a), keptTops.Zip(keptTops.Skip(1), (a, b) => b - a));
        }

        // Act: a flow that fills the page to the last row
        var full = PaginateParts(Flow(), Themed("top", false));
        var tight = PaginateParts(Flow(), Themed("top", true));

        // Assert: the kept 36 points take room from the first page (three rows of 12 points), the first row of it stands 36 below
        // the top, and the next page begins at the top, because no block that keeps space begins it
        var top = full.Pages[0].Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Content).Min(text => text.Bounds.Y);
        var capacity = ContentOf(full.Pages[0]).Count;
        var shortened = ContentOf(tight.Pages[0]).Count;
        Assert.Equal(capacity - 3, shortened);
        Assert.Equal(top + 36, ContentOf(tight.Pages[0])[0].Bounds.Y, 6);
        Assert.Equal(top, ContentOf(tight.Pages[1])[0].Bounds.Y, 6);
        Assert.Equal(top, ContentOf(full.Pages[1])[0].Bounds.Y, 6);

        // Assert: the text is the same, so the break is the only difference
        Assert.Equal(ContentLines(full), ContentLines(tight));
    }

    /// <summary>
    ///     Proves that a theme that states the new keys at their defaults (the variant normal at 80%, no kept space at the top,
    ///     a leader that names its glyph only, a glyph connector with its style, and a row gap of 0) lays out a contents, a
    ///     body of headings, paragraphs and tables, and the stacked signers exactly as a theme that states none of them, and
    ///     that the same document with one of the features switched on does not.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_FidelityPolish_DefaultsRestated_LaysOutAsBefore()
    {
        // Arrange
        const string connector = "navigation:\n  toc:\n    connector: {glyph: \"\\u2514\", levels: [2]}\n";
        const string keys = "font-variant: normal, small-caps-size: 80%";
        var none = TemplateTheme(connector + "signatories:\n  layout: stacked\n  groups: [{id: g, key: g, heading: Signers}]\n");
        var restated = TemplateTheme(
            "navigation:\n  toc:\n    leader: {glyph: \".\"}\n    connector: {style: glyph, glyph: \"\\u2514\", levels: [2]}\n"
            + "signatories:\n  layout: stacked\n  row-gap: 0\n  groups: [{id: g, key: g, heading: Signers}]\n"
            + $"styles:\n  body: {{{keys}, keep-space-at-top: false}}\n  h1: {{{keys}, keep-space-at-top: false}}\n  h2: {{{keys}}}\n  table: {{{keys}}}\n  caption: {{{keys}}}\n  toc-title: {{{keys}, keep-space-at-top: false}}\n  toc-2: {{{keys}}}\n  spans: {{unused: {{{keys}}}}}\n");
        var changed = TemplateTheme(connector + "signatories:\n  layout: stacked\n  row-gap: 5\n  groups: [{id: g, key: g, heading: Signers}]\n");
        var caps = TemplateTheme(connector + "styles:\n  toc-2: {font-variant: small-caps}\n  body: {keep-space-at-top: true, space-before: 8}\n");
        const string markdown = "# Alpha Grove\n\nOrchard rows with trees.\n\n## Beta Row\n\nTable: Pear sizes\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n";
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)], cancellationToken: TestContext.Current.CancellationToken).Document;
        PartInput[] Parts() =>
        [
            new PartInput("toc", 0, null, false, Doc()) { Kind = PartKind.Toc },
            new PartInput("body", 1, null, false, document) { Start = PartStart.Next },
            new PartInput("sign", 2, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories, Start = PartStart.Next }
        ];
        var metadata = SignerMetadata(["name=Ann Author", "role=Writer", "company=Signer Co"], ["name=Bob Boss"]);
        PageLayout Lay(Theme theme) => Paginator.Paginate(Parts(), theme, FontLibrary.Default, metadata);

        // Act
        var before = Lay(none);

        // Assert
        Assert.DoesNotContain(before.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(DescribeItems(before), DescribeItems(Lay(restated)));
        Assert.NotEqual(DescribeItems(before), DescribeItems(Lay(changed)));
        Assert.NotEqual(DescribeItems(before), DescribeItems(Lay(caps)));
    }
}
