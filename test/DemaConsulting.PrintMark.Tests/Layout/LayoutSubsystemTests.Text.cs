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
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document;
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
        Theme Themed(string spacing, TextAlignment alignment, string furnSpacing)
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
        string Footer(PageLayout layout) => layout.Pages[0].Items.OfType<PlacedText>().Single(text => text.Role == ItemRole.Footer).Text;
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
        var layout = PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document)], theme);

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
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document;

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
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document;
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
        var layout = PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document)], theme);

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
        var document = MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document;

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
        var layout = PaginateParts([new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document)], theme);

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
        PartInput[] parts = [new PartInput("body", 0, null, false, MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document)];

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
        PlacedText Cell(PageLayout result, ItemRole role) => result.Pages[0].Items.OfType<PlacedText>().Where(item => item.Role == role).OrderBy(item => item.Bounds.X).First();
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
        var markdown = MarkdownParser.Parse([new MarkdownSource("t.md", "# Alpha Grove\n\nText.\n\n## Beta Row\n\nMore text.\n")]).Document;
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
}
