using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Tests.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Shared helpers of the table of contents tests: parts, layout, and reading the lines of the generated pages.
/// </summary>
internal static class TocTestSupport
{
    /// <summary>
    ///     The right edge of the content of a US Letter page with the default margins.
    /// </summary>
    public const double RightEdge = 540;

    /// <summary>
    ///     Makes a table of contents or list part.
    /// </summary>
    public static PartInput Generated(PartKind kind = PartKind.Toc, string? title = null, int? depth = null, string run = "main", int index = 0, bool newPage = false) =>
        new("toc" + index, index, null, newPage, new Document([], [])) { Kind = kind, Title = title, Depth = depth, Run = run };

    /// <summary>
    ///     Makes a content part from Markdown.
    /// </summary>
    public static PartInput Body(string markdown, int index = 1, string run = "main", bool restart = false) =>
        new("body", index, null, false, TableTestSupport.Parse(markdown).Document) { Run = run, Restart = restart };

    /// <summary>
    ///     Lays parts out with the default theme unless another one is given.
    /// </summary>
    public static PageLayout Lay(IReadOnlyList<PartInput> parts, Theme? theme = null, LayoutOptions? options = null) =>
        Paginator.Paginate(parts, theme ?? LayoutTestSupport.DefaultTheme(), FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Test")), false, options);

    /// <summary>
    ///     Makes a document of numbered chapters, each with one paragraph.
    /// </summary>
    public static string Chapters(int count, bool sections = false)
    {
        var text = new System.Text.StringBuilder();
        for (var i = 1; i <= count; i++)
        {
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"# Chapter {i}\n\nText of chapter {i}.\n\n");
            if (sections)
            {
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $"## Section {i}.1\n\nMore text.\n\n");
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the content lines of the pages of the generated part, in order.
    /// </summary>
    public static IReadOnlyList<(int Page, PlacedText Line)> TocLines(PageLayout layout) =>
        layout.Pages
            .Select((page, index) => (page, index))
            .Where(entry => entry.page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal))
            .SelectMany(entry => LayoutTestSupport.ContentOf(entry.page).Select(line => (entry.index, line)))
            .ToList();

    /// <summary>
    ///     Gets the page label of each destination: the label printed on the page that defines it.
    /// </summary>
    public static Dictionary<string, string> LabelsOfDestinations(PageLayout layout) =>
        layout.Pages
            .SelectMany(page => page.Items.OfType<PlacedDestination>().Select(destination => (destination.Name, page.Identity!.Label)))
            .ToDictionary(entry => entry.Name, entry => entry.Label, StringComparer.Ordinal);

    /// <summary>
    ///     Gets the text of the first run of a line (the number, or the title when there is no number).
    /// </summary>
    public static string First(PlacedText line) => line.Runs[0].Text;

    /// <summary>
    ///     Gets the page label that a line prints at its end.
    /// </summary>
    public static string Last(PlacedText line) => line.Runs[^1].Text;
}

/// <summary>
///     Tests of the layout of the table of contents and the lists: which entries, columns, leaders, and page labels.
/// </summary>
public class TocLayoutTests
{
    /// <summary>
    ///     Proves that a table of contents lists the headings up to the depth, with the default depth 3.
    /// </summary>
    [Theory]
    [InlineData(null, 3)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(6, 4)]
    public void NavigationSubsystem_TocLayout_Entries_ListHeadingsUpToDepth(int? depth, int listedLevels)
    {
        // Arrange: one heading of each of four levels
        var body = TocTestSupport.Body("# One\n\n## Two\n\n### Three\n\n#### Four\n\ntext\n");

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: depth), body]);

        // Assert: the title and one line per listed level
        var lines = TocTestSupport.TocLines(layout);
        Assert.Equal(["Contents", .. new[] { "One", "Two", "Three", "Four" }.Take(listedLevels)], lines.Select(entry => TocTestSupport.First(entry.Line)));
    }

    /// <summary>
    ///     Proves that the depth that the theme sets limits the entries when the part names none, and that the depth of
    ///     the part wins over the theme.
    /// </summary>
    [Theory]
    [InlineData(null, 1, 1)]
    [InlineData(null, 2, 2)]
    [InlineData(4, 1, 4)]
    [InlineData(1, 4, 1)]
    public void NavigationSubsystem_TocLayout_Entries_ThemeDepthLimitsEntriesAndPartDepthWins(int? partDepth, int themeDepth, int listedLevels)
    {
        // Arrange: one heading of each of four levels, and a theme with its own table of contents depth
        var body = TocTestSupport.Body("# One\n\n## Two\n\n### Three\n\n#### Four\n\ntext\n");
        var theme = LayoutTestSupport.DefaultTheme() with
        {
            Navigation = NavigationStyle.Default with { Toc = TocStyle.Default with { Depth = themeDepth } }
        };

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: partDepth), body], theme);

        // Assert: the title and one line per listed level
        var lines = TocTestSupport.TocLines(layout);
        Assert.Equal(["Contents", .. new[] { "One", "Two", "Three", "Four" }.Take(listedLevels)], lines.Select(entry => TocTestSupport.First(entry.Line)));
    }

    /// <summary>
    ///     Proves that generated parts that follow each other share a page unless one asks for a new page, and that the content starts on a page of its own.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_ConsecutiveGeneratedParts_ShareAPageUnlessNewPageRequested()
    {
        // Arrange
        var markdown = "# One\n\nTable: First table\n\n| a |\n|---|\n| 1 |\n\n![A figure](pic.png)\n";
        PartInput[] Parts(bool newPage) =>
        [
            TocTestSupport.Generated(),
            TocTestSupport.Generated(PartKind.ListOfTables, index: 1, newPage: newPage),
            TocTestSupport.Generated(PartKind.ListOfFigures, index: 2, newPage: newPage),
            TocTestSupport.Body(markdown, index: 3)
        ];

        // Act
        var shared = TocTestSupport.Lay(Parts(false));
        var separate = TocTestSupport.Lay(Parts(true));

        // Assert: one front page plus the content page, or three front pages plus the content page
        Assert.Equal(["toc0", "body"], shared.Pages.Select(page => page.Identity!.PartId).Distinct());
        Assert.Equal(2, shared.Pages.Count);
        Assert.Equal(4, separate.Pages.Count);
    }

    /// <summary>
    ///     Proves that the title of a list that follows a contents part on the same page has the space of a heading above it, so it does not touch the last entry.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_TitleAfterGeneratedPart_HasSpaceAbove()
    {
        // Arrange
        var markdown = "# One\n\nTable: First table\n\n| a |\n|---|\n| 1 |\n";

        // Act
        var layout = TocTestSupport.Lay([
            TocTestSupport.Generated(),
            TocTestSupport.Generated(PartKind.ListOfTables, index: 1),
            TocTestSupport.Body(markdown, index: 2)]);

        // Assert: the gap between the last contents line and the list title is clearly more than a line gap, and the first title sits at the top of the content
        var lines = LayoutTestSupport.ContentOf(layout.Pages[0]).ToList();
        var titleIndex = lines.FindIndex(line => TocTestSupport.First(line) == "List of Tables");
        Assert.True(titleIndex > 1);
        Assert.True(lines[titleIndex].Baseline - lines[titleIndex - 1].Baseline > 25);
        Assert.True(lines[0].Baseline < 100);
    }

    /// <summary>
    ///     Proves that the titles are Contents, List of Figures, and List of Tables, and that a part title wins.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Title_DefaultsAndOverride()
    {
        // Arrange
        var body = TocTestSupport.Body("# One\n\ntext\n");

        // Act
        var layout = TocTestSupport.Lay([
            TocTestSupport.Generated(),
            TocTestSupport.Generated(PartKind.ListOfFigures, index: 1, newPage: true),
            TocTestSupport.Generated(PartKind.ListOfTables, "Index of Tables", index: 2, newPage: true),
            TocTestSupport.Generated(title: "Overview", index: 3, newPage: true),
            body with { Index = 4 }]);

        // Assert: the first line of each generated part is its title
        var titles = layout.Pages
            .Where(page => page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal))
            .Select(page => TocTestSupport.First(LayoutTestSupport.ContentOf(page)[0]));
        Assert.Equal(["Contents", "List of Figures", "Index of Tables", "Overview"], titles);
    }

    /// <summary>
    ///     Proves that a theme title for the table of contents is used when the part names none.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Title_ComesFromTheme()
    {
        // Arrange
        var theme = LayoutTestSupport.DefaultTheme();
        theme = theme with { Navigation = theme.Navigation with { Toc = theme.Navigation.Toc with { Title = "Table of Matters" } } };

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body("# One\n\ntext\n")], theme);

        // Assert
        Assert.Equal("Table of Matters", TocTestSupport.First(TocTestSupport.TocLines(layout)[0].Line));
    }

    /// <summary>
    ///     Proves that the page label printed for an entry is the label of the page of the heading, and the table of contents
    ///     sits in front of the content on a page of its own.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_PageLabels_AreThoseOfTheHeadingPages()
    {
        // Arrange: a document that is several pages long
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body(TocTestSupport.Chapters(20))]);

        // Assert
        var tocPages = layout.Pages.Count(page => page.Identity!.PartId == "toc0");
        Assert.Equal(1, tocPages);
        var real = layout.Pages
            .Where(page => page.Identity!.PartId == "body")
            .SelectMany(page => LayoutTestSupport.ContentOf(page).Where(line => line.Text.StartsWith("Chapter ", StringComparison.Ordinal)).Select(line => (line.Text, page.Identity!.Label)))
            .ToDictionary(entry => entry.Text, entry => entry.Label);
        var entries = TocTestSupport.TocLines(layout).Skip(1).ToList();
        Assert.Equal(20, entries.Count);
        Assert.All(entries, entry => Assert.Equal(real[TocTestSupport.First(entry.Line)], TocTestSupport.Last(entry.Line)));
        Assert.Equal("2", real["Chapter 1"]);
        Assert.NotEqual(real["Chapter 1"], real["Chapter 20"]);
    }

    /// <summary>
    ///     Proves that levels are indented by the theme's indent and a level 3 entry is indented twice.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Indent_FollowsLevel()
    {
        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body("# A\n\n## B\n\n### C\n\ntext\n")]);

        // Assert: left edge 72, indent 14 per level
        var lines = TocTestSupport.TocLines(layout).Skip(1).Select(entry => entry.Line.Runs[0].X).ToList();
        Assert.Equal([72, 86, 100], lines);
    }

    /// <summary>
    ///     Proves that the numbers of one level start a column and the titles after them line up.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Numbers_FormAlignedColumn()
    {
        // Arrange: numbers of different width at one level
        var theme = LayoutTestSupport.DefaultTheme() with { NumberHeadings = true };
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body(TocTestSupport.Chapters(12))], theme);

        // Assert: a number run, a gap, and the title; every title of the level starts at the same x, after the widest number
        var entries = TocTestSupport.TocLines(layout).Skip(1).Select(entry => entry.Line).ToList();
        Assert.Equal(12, entries.Count);
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12"], entries.Select(TocTestSupport.First));
        var titleX = entries.Select(line => line.Runs[2].X).Distinct().ToList();
        Assert.Single(titleX);
        Assert.Equal("Chapter 1", entries[0].Runs[2].Text);
        Assert.True(titleX[0] > entries[^1].Runs[0].X + entries[^1].Runs[0].Width);
    }

    /// <summary>
    ///     Proves that the leader of every entry ends at the same place, and the page label ends at the right edge.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Leader_EndsAtOnePlaceAndLabelsAreRightAligned()
    {
        // Arrange: labels of one and two digits
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body(TocTestSupport.Chapters(60))]);

        // Assert
        var entries = TocTestSupport.TocLines(layout).Skip(1).Select(entry => entry.Line).ToList();
        Assert.True(entries.Select(TocTestSupport.Last).Distinct().Count() > 3);
        Assert.All(entries, line => Assert.Equal(TocTestSupport.RightEdge, line.Runs[^1].X + line.Runs[^1].Width, 0.01));
        var leaders = entries.Select(line => line.Runs.Single(run => run.Text.StartsWith('.'))).ToList();
        Assert.Single(leaders.Select(run => Math.Round(run.X + run.Width, 2)).Distinct());
        Assert.All(entries, line => Assert.True(line.Runs[^1].X > line.Runs.Single(run => run.Text.StartsWith('.')).X + 5));
    }

    /// <summary>
    ///     Proves that a theme leader character is used and a space turns the leader off.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Leader_FollowsTheme()
    {
        // Arrange
        var dashed = TableTestSupport.BindTheme("navigation:\n  toc:\n    leader: \"-\"\n    indent: 20\n", out var diagnostics);
        var none = TableTestSupport.BindTheme("navigation:\n  toc:\n    leader: \" \"\n", out _);
        var parts = new[] { TocTestSupport.Generated(), TocTestSupport.Body("# A\n\n## B\n\ntext\n") };

        // Act
        var withDashes = TocTestSupport.Lay(parts, dashed);
        var withoutLeader = TocTestSupport.Lay(parts, none);

        // Assert
        Assert.Empty(diagnostics);
        var dashLine = TocTestSupport.TocLines(withDashes)[1].Line;
        Assert.Contains(dashLine.Runs, run => run.Text.StartsWith("- -", StringComparison.Ordinal));
        Assert.Equal(92, TocTestSupport.TocLines(withDashes)[2].Line.Runs[0].X);
        Assert.DoesNotContain(TocTestSupport.TocLines(withoutLeader)[1].Line.Runs, run => run.Text.Contains('.', StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a long title wraps, only the last line carries the leader and the label, and later lines are indented
    ///     like the title.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_LongTitle_WrapsWithLabelOnLastLine()
    {
        // Arrange
        var long_ = LayoutTestSupport.Words(30);
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body($"# {long_}\n\ntext\n\n# Short\n\ntext\n")]);

        // Act
        var lines = TocTestSupport.TocLines(layout).Skip(1).Select(entry => entry.Line).ToList();

        // Assert: several lines for the long entry, then one for the short one
        Assert.True(lines.Count > 2);
        var wrapped = lines.Take(lines.Count - 1).ToList();
        Assert.All(wrapped.Take(wrapped.Count - 1), line => Assert.DoesNotContain(line.Runs, run => run.Text.StartsWith('.')));
        Assert.Contains(wrapped[^1].Runs, run => run.Text.StartsWith('.'));
        Assert.Equal("2", TocTestSupport.Last(wrapped[^1]));
        Assert.Equal("Short", TocTestSupport.First(lines[^1]));
    }

    /// <summary>
    ///     Proves that an entry never splits across pages: each page of the table of contents ends with a line that carries a label.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_Entries_NeverSplitAcrossPages()
    {
        // Arrange: many wrapped entries, so that the table of contents is several pages long
        var body = string.Concat(Enumerable.Range(1, 90).Select(i => $"# {LayoutTestSupport.Words(14 + (i % 9))} {i}\n\ntext\n\n"));

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body(body)]);

        // Assert
        var byPage = TocTestSupport.TocLines(layout).GroupBy(entry => entry.Page).ToList();
        Assert.True(byPage.Count > 1);
        foreach (var page in byPage)
        {
            var last = page.Last().Line;
            Assert.Equal(TocTestSupport.RightEdge, last.Runs[^1].X + last.Runs[^1].Width, 0.01);
            Assert.True(page.First().Line.Runs[0].X >= 72);
        }
    }

    /// <summary>
    ///     Proves that a document with no headings gets only the title and an Info diagnostic.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_NothingToList_TitleOnlyWithInfo()
    {
        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Body("Just text.\n"), TocTestSupport.Generated(PartKind.ListOfTables, index: 2)]);

        // Assert
        var info = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.NothingToList).ToList();
        Assert.Equal(2, info.Count);
        Assert.All(info, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.Single(TocTestSupport.TocLines(layout), entry => entry.Page == 0);
        Assert.Equal(3, layout.PageCount);
    }

    /// <summary>
    ///     Proves that the list of tables shows the label and caption with the page of the table, and a caption with no
    ///     number shows its text only.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_ListOfTables_ShowsCaptionsWithPages()
    {
        // Arrange
        var markdown = "# Intro\n\nTable: First caption\n\n| a |\n|---|\n| 1 |\n\n" + string.Join("\n\n", Enumerable.Range(0, 40).Select(i => LayoutTestSupport.Words(60 + i)))
            + "\n\nTable: Second caption\n\n| b |\n|---|\n| 2 |\n";

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(PartKind.ListOfTables), TocTestSupport.Body(markdown)]);

        // Assert
        var entries = TocTestSupport.TocLines(layout).Skip(1).Select(entry => entry.Line).ToList();
        Assert.Equal(["Table 1: First caption", "Table 2: Second caption"], entries.Select(TocTestSupport.First));
        var labels = TocTestSupport.LabelsOfDestinations(layout);
        Assert.Equal([labels["pm:table-1"], labels["pm:table-2"]], entries.Select(TocTestSupport.Last));
        Assert.NotEqual(labels["pm:table-1"], labels["pm:table-2"]);
    }

    /// <summary>
    ///     Proves that the list of figures lists figures and not tables, and that captions without number show text only.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_ListOfFigures_ListsFiguresWithOrWithoutNumber()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var plain = TableTestSupport.BindTheme("styles:\n  figure:\n    number: false\n", out _);
        var parts = new[] { TocTestSupport.Generated(PartKind.ListOfFigures), TocTestSupport.Body("![A figure](pic.png)\n\nTable: A table\n\n| a |\n|---|\n| 1 |\n") };

        // Act
        var numbered = Lay(workspace, parts, LayoutTestSupport.DefaultTheme());
        var unnumbered = Lay(workspace, parts, plain);

        // Assert
        Assert.Equal(["Figure 1: A figure"], TocTestSupport.TocLines(numbered).Skip(1).Select(entry => TocTestSupport.First(entry.Line)));
        Assert.Equal(["A figure"], TocTestSupport.TocLines(unnumbered).Skip(1).Select(entry => TocTestSupport.First(entry.Line)));
    }

    private static PageLayout Lay(FigureWorkspace workspace, PartInput[] parts, Theme theme) =>
        TocTestSupport.Lay(parts, theme, LayoutOptions.Default with { Images = workspace.Library });

    /// <summary>
    ///     Proves that a document with no generated part is laid out exactly as before: the same pages from the one-part
    ///     entry point and from the explicit parts.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_NoGeneratedPart_IsLaidOutOnce()
    {
        // Arrange
        var document = TableTestSupport.Parse(TocTestSupport.Chapters(40)).Document;

        // Act
        var single = Paginator.Paginate(document, LayoutTestSupport.DefaultTheme(), FontLibrary.Default, "Test");
        var parts = TocTestSupport.Lay([new PartInput("body", 0, null, false, document)]);

        // Assert
        Assert.Equal(single.PageCount, parts.PageCount);
        Assert.Equal(LayoutTestSupport.ContentLines(single), LayoutTestSupport.ContentLines(parts));
        Assert.DoesNotContain(parts.Diagnostics, d => d.Code is DiagnosticCodes.TableOfContentsUnstable or DiagnosticCodes.NothingToList);
    }

    /// <summary>
    ///     Proves that a part that stays out of the contents (<c>toc: false</c>) is not listed, yet its headings stay
    ///     destinations of their pages and entries of the outline, so links and bookmarks to them keep working.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Toc_PartTocFalse_ExcludesHeadingsButKeepsLinks()
    {
        // Arrange: a listed chapter and a chapter of a part that is left out
        var listed = TocTestSupport.Body("# Visible Chapter\n\ntext\n");
        var hidden = TocTestSupport.Body("# Hidden Chapter\n\ntext\n", index: 2) with { Id = "hidden", InToc = false, StartsNewPage = true };

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), listed, hidden]);

        // Assert: one entry for the listed chapter and none for the other
        var entries = TocTestSupport.TocLines(layout).Skip(1).Select(entry => entry.Line.Text).ToList();
        Assert.Single(entries);
        Assert.StartsWith("Visible Chapter", entries[0], StringComparison.Ordinal);

        // The other chapter is on its page, with its destination and its entry of the outline
        var outline = Assert.Single(layout.Outline, entry => entry.Title == "Hidden Chapter");
        var page = layout.Pages.Single(candidate => candidate.Identity!.PartId == "hidden");
        Assert.Contains(page.Items.OfType<PlacedDestination>(), destination => destination.Name == outline.Dest);
    }

    /// <summary>
    ///     Proves that a table of contents without page numbers still has one link per entry that goes to the destination
    ///     of its heading, and that the lists of figures and tables follow the same setting.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Toc_NoPageNumbers_EntriesStayLinks()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme("navigation:\n  toc:\n    page-numbers: false\n", out var diagnostics);
        var body = TocTestSupport.Body("# Alpha\n\n## Beta\n\ntext\n\nTable: Pear sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n");

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(), TocTestSupport.Generated(PartKind.ListOfTables, index: 1, newPage: true), body], theme);

        // Assert: the entries have no label (the last run is the title) and every run is part of a link to a destination
        Assert.Empty(diagnostics);
        var lines = TocTestSupport.TocLines(layout).Where(entry => entry.Line.Runs.Any(run => run.Link is not null)).Select(entry => entry.Line).ToList();
        Assert.Equal(["Alpha", "Beta", "Table 1: Pear sizes"], lines.Select(line => line.Text));
        Assert.All(lines, line => Assert.All(line.Runs, run => Assert.False(string.IsNullOrEmpty(run.Link!.Dest))));
        var destinations = layout.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Select(destination => destination.Name).ToHashSet();
        Assert.All(lines, line => Assert.Contains(line.Runs[0].Link!.Dest!, destinations));

        // Assert: every run of an entry goes to the destination of exactly its own heading or caption
        string[] expected = [layout.Outline.Single(entry => entry.Title == "Alpha").Dest, layout.Outline.Single(entry => entry.Title == "Beta").Dest, "pm:table-1"];
        for (var index = 0; index < lines.Count; index++)
        {
            Assert.All(lines[index].Runs, run => Assert.Equal(expected[index], run.Link!.Dest));
        }

        // Assert: in the finished file the entries are link annotations to the pages of their targets, with no label drawn
        using var pdf = RenderingTestSupport.Render(layout, out _, new RenderSettings("Test", null, null, [], "en-US", null, false));
        var contents = TocTestSupport.TocLines(layout).Where(entry => entry.Line.Runs.Any(run => run.Link is not null)).Select(entry => entry.Page).Distinct().ToList();
        var links = contents.SelectMany(page => pdf.Links(page)).ToList();
        Assert.Equal(lines.Count, links.Count);
        var targets = links.Select(link => Assert.IsType<PdfGoToAction>(link.Action).Destination).ToList();
        Assert.All(targets, target => Assert.True(target!.IsResolved));
        Assert.Contains("Alpha", pdf.FoldedText(targets[0]!.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        Assert.Contains("Pear sizes", pdf.FoldedText(targets[2]!.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Lines(contents[0]), line => line.Text.Length > 0 && char.IsDigit(line.Text[^1]) && line.Top > 80 && line.Bottom < 700);
    }

    /// <summary>
    ///     Proves, from a project file that says <c>toc: false</c> for a part, that the key is parsed into the part and
    ///     that the compiled file leaves the heading of that part out of the contents while a link from another file still
    ///     reaches the heading, the outline keeps the entry, and the figures and tables of the part stay in the lists.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Toc_ProjectTocFalse_IsParsedAndKeepsLinksDestinationsAndOutline()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Alpha\n\nSee [the note](b.md) for the sizes.\n");
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), "# Appendix Note\n\nSizes follow.\n\nTable: Hidden sizes\n\n| A | B |\n|---|---|\n| 1 | 2 |\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: lot, kind: list-of-tables, title: Tables, start: next}\n  - {id: body, files: [a.md], start: next}\n  - {id: note, files: [b.md], start: next, toc: false}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert: the key is parsed into the part (and only that part)
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal([("contents", true), ("lot", true), ("body", true), ("note", false)], project.Spec.Parts.Select(part => (part.Id, part.InToc)));

        // Assert: the contents leave the heading out, the list keeps the caption, the outline keeps the heading
        using var pdf = PdfReadback.Open(bytes);
        Assert.DoesNotContain("Appendix Note", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Alpha", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Table 1: Hidden sizes", pdf.FoldedText(1), StringComparison.Ordinal);
        Assert.Contains("Appendix Note", pdf.Document.Outline.Descendants().Select(item => item.Title));

        // Assert: the link of the other file goes to the destination of the excluded heading, on its page
        var link = Assert.IsType<PdfGoToAction>(Assert.Single(pdf.Links(2)).Action).Destination;
        Assert.NotNull(link);
        Assert.True(link.IsResolved);
        Assert.Contains("Appendix Note", pdf.FoldedText(link.PageIndex.GetValueOrDefault()), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves, through the pages of a document, that the number gap of the contents starts the titles of each level that
    ///     far from their numbers, in a column that the lines of a wrapped title share, and that the page labels still end at
    ///     the right edge of the content.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Toc_NumberGap_AlignsTitles()
    {
        // Arrange: chapters with one section each, a heading numbering, and a gap of 40 points for level 1 and 60 for level 2
        var theme = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\nnavigation:\n  toc:\n    number-gap: [40, 60]\n", out var diagnostics);
        var body = TocTestSupport.Body(TocTestSupport.Chapters(2, sections: true) + "## A section with a title that is long enough to wrap over more than one line of the contents of this document\n\ntext\n", 1);

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: 2), body], theme);

        // Assert: the title run of an entry starts the gap after the number (the left margin is 72 points)
        Assert.Empty(diagnostics);
        var lines = TocTestSupport.TocLines(layout).Select(entry => entry.Line).Skip(1).ToList();
        double TitleX(string title) => lines.SelectMany(line => line.Runs).First(run => run.Text.StartsWith(title, StringComparison.Ordinal)).X;
        Assert.Equal(72 + 40, TitleX("Chapter 1"), 3);
        Assert.Equal(72 + 14 + 60, TitleX("Section 1.1"), 3);

        // Assert: the continuation line of the long title hangs in the same column, and every label ends at the right edge
        var continuation = lines.Where(line => !char.IsDigit(line.Runs[0].Text[0])).ToList();
        Assert.NotEmpty(continuation);
        Assert.All(continuation, line => Assert.Equal(72 + 14 + 60, line.Runs[0].X, 3));
        Assert.All(lines.Where(line => line.Runs[^1].Text.All(char.IsDigit)), line => Assert.Equal(TocTestSupport.RightEdge, line.Runs[^1].X + line.Runs[^1].Width, 0.5));
        Assert.True(lines.Count >= 5);
    }

    /// <summary>
    ///     Proves, through the pages of a document, that a number gap that is smaller than the numbers need is raised to
    ///     the widest number of the level and one space, for one, two, and three digit numbers, and that a gap above that
    ///     minimum is kept: every title and every continuation line of a long title starts in that column, and every page
    ///     label ends at the right edge of the content.
    /// </summary>
    /// <param name="chapters">The number of chapters before the chapter with the long title.</param>
    /// <param name="gap">The number gap of the contents in points.</param>
    [Theory]
    [InlineData(5, 2)]
    [InlineData(12, 0)]
    [InlineData(12, 2)]
    [InlineData(12, 40)]
    [InlineData(105, 0)]
    [InlineData(105, 10)]
    [InlineData(105, 60)]
    public void NavigationSubsystem_Toc_NumberGap_BelowTheMinimum_StartsTitlesAfterTheWidestNumber(int chapters, double gap)
    {
        // Arrange: chapters with one-, two-, or three-digit numbers and a last chapter whose long title wraps
        var theme = TableTestSupport.BindTheme(
            $"heading-numbers: {{enabled: true}}\nnavigation:\n  toc:\n    number-gap: {gap.ToString(System.Globalization.CultureInfo.InvariantCulture)}\n",
            out var diagnostics);
        var body = TocTestSupport.Body(TocTestSupport.Chapters(chapters) + "# " + LayoutTestSupport.Words(30) + "\n\ntext\n");

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: 1), body], theme);

        // Assert: the title of each entry starts in the column of the widest number plus one space, or of the gap when it is wider
        Assert.Empty(diagnostics);
        var lines = TocTestSupport.TocLines(layout).Select(entry => entry.Line).Skip(1).ToList();
        var numbered = lines.Where(line => line.Runs[0].Text.All(char.IsDigit)).ToList();
        Assert.Equal(chapters + 1, numbered.Count);
        var minimum = numbered.Max(line => line.Runs[0].Width) + numbered[0].Runs[0].Face.Measure(" ", numbered[0].Runs[0].Size);
        var column = 72 + Math.Max(gap, minimum);
        Assert.All(numbered, line => Assert.Equal(column, line.Runs[2].X, 0.01));

        // Assert: the continuation lines of the long title hang in the same column
        var continuation = lines.Except(numbered).Where(line => !line.Runs[0].Text.All(char.IsDigit)).ToList();
        Assert.NotEmpty(continuation);
        Assert.All(continuation, line => Assert.Equal(column, line.Runs[0].X, 0.01));

        // Assert: every page label is right aligned at the edge of the content
        Assert.All(lines.Where(line => line.Runs[^1].Text.All(char.IsDigit)), line => Assert.Equal(TocTestSupport.RightEdge, line.Runs[^1].X + line.Runs[^1].Width, 0.01));
    }

    /// <summary>
    ///     Proves, through the pages of a contents that fills several pages, that a drawn connector gives every entry of a
    ///     connected level a horizontal tick (the length of its entry font size, 0.26 em above the baseline) and a vertical
    ///     stem of the stated width that runs from the end of the entry above it, over the space between the two, down to the
    ///     tick (or on to the end of its row when another entry of its level follows, so that the entries hang from one line);
    ///     that the stem starts at the top of the row where a page begins; that the entries of other levels have none;
    ///     and that the title hangs after the length.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocLayout_ConnectorLine_DrawsStemAndTickAcrossPages()
    {
        // Arrange: one chapter with 90 sections, a connector of 1 point, and a space before the entries of the second level
        var theme = TableTestSupport.BindTheme("navigation:\n  toc:\n    connector: {style: line, width: 1pt}\nstyles:\n  toc-2: {space-before: 4}\n", out var diagnostics);
        var sections = string.Concat(Enumerable.Range(1, 90).Select(n => $"## Section {n}\n\ntext\n\n"));
        var body = TocTestSupport.Body("# Top\n\n" + sections);

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: 2), body], theme);

        // Assert
        Assert.Empty(diagnostics);
        var tocPages = layout.Pages.Where(page => page.Identity!.PartId.StartsWith("toc", StringComparison.Ordinal)).ToList();
        Assert.True(tocPages.Count >= 2);
        var connected = 0;
        for (var p = 0; p < tocPages.Count; p++)
        {
            var content = LayoutTestSupport.ContentOf(tocPages[p]);
            var rules = tocPages[p].Items.OfType<PlacedRule>().ToList();
            for (var i = 0; i < content.Count; i++)
            {
                var line = content[i];
                var title = line.Runs.FirstOrDefault(run => run.Text.StartsWith("Section", StringComparison.Ordinal));
                if (title is null)
                {
                    // The title of the contents and the entry of the chapter have no connector of their own
                    continue;
                }

                // The tick: the length of the font size, the width of the connector, 0.26 em above the baseline of the first line
                connected++;
                var size = title.Size;
                var tick = Assert.Single(rules, rule => Math.Abs(rule.Bounds.Width - size) < 0.001 && Math.Abs(rule.Bounds.Height - 1) < 0.001 && Math.Abs(rule.Bounds.Y - (line.Baseline - (0.26 * size) - 0.5)) < 0.001);
                Assert.Equal(72 + 14, tick.Bounds.X, 0.001);

                // The title hangs after the tick
                Assert.Equal(72 + 14 + size, title.X, 0.001);

                // The stem: the same left edge and width, down to the end of the row (to the lower edge of the tick for the last
                // entry), from the end of the row above it (the space of 4 points between the rows included), or from the
                // top of the row at the top of a page
                var stem = Assert.Single(rules, rule => Math.Abs(rule.Bounds.Width - 1) < 0.001 && Math.Abs(rule.Bounds.X - (72 + 14)) < 0.001 && rule.Bounds.Y < tick.Bounds.Y && rule.Bounds.Bottom > tick.Bounds.Y);
                Assert.Equal(connected == 90 ? tick.Bounds.Bottom : line.Bounds.Bottom, stem.Bounds.Bottom, 0.001);
                if (i == 0)
                {
                    Assert.True(p > 0);
                    Assert.Equal(line.Bounds.Y, stem.Bounds.Y, 0.001);
                }
                else
                {
                    Assert.Equal(content[i - 1].Bounds.Bottom, stem.Bounds.Y, 0.001);
                    Assert.Equal(4, line.Bounds.Y - stem.Bounds.Y, 0.001);
                }
            }

            Assert.Equal(content.Count(line => line.Text.Contains("Section", StringComparison.Ordinal)) * 2, rules.Count);
        }

        Assert.Equal(90, connected);
    }

    /// <summary>
    ///     Proves, through the pages of a contents that fills several pages, that a leader with a spacing is one run of dots at
    ///     that distance apart (at least the advance of a dot) that ends one page gap before the widest page label on every
    ///     line, and that the page labels still end at the right edge of the content.
    /// </summary>
    /// <param name="spacing">The spacing of the leader in points.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void NavigationSubsystem_TocLayout_LeaderSpacing_EndsTogetherOnEveryPage(double spacing)
    {
        // Arrange: 120 entries, so that the page labels have one and two digits
        var theme = TableTestSupport.BindTheme(
            $"navigation:\n  toc:\n    leader: {{glyph: \".\", spacing: {spacing.ToString(System.Globalization.CultureInfo.InvariantCulture)}pt}}\n",
            out var diagnostics);
        var body = TocTestSupport.Body(TocTestSupport.Chapters(120));

        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: 1), body], theme);

        // Assert: one run of dots on every entry, one pitch apart, whose letter spacing makes up the difference to the advance
        Assert.Empty(diagnostics);
        var lines = TocTestSupport.TocLines(layout).Select(entry => entry.Line).Skip(1).ToList();
        Assert.Equal(120, lines.Count);
        var widest = lines.Max(line => line.Runs[^1].Width);
        var leaders = lines.Select(line => Assert.Single(line.Runs, run => run.Text.Length > 1 && run.Text.All(c => c == '.'))).ToList();
        var advance = leaders[0].Face.Measure(".", leaders[0].Size);
        var pitch = Math.Max(spacing, advance);
        Assert.All(leaders, run => Assert.Equal(pitch - advance, run.LetterSpacing, 0.001));
        Assert.All(leaders, run => Assert.Equal(run.Text.Length * pitch, run.Width, 0.001));

        // Assert: every run of dots ends a page gap (6) before the widest label
        Assert.All(leaders, run => Assert.Equal(TocTestSupport.RightEdge - widest - 6, run.X + run.Width, 0.001));

        // Assert: the labels end at the right edge of the content
        Assert.All(lines, line => Assert.Equal(TocTestSupport.RightEdge, line.Runs[^1].X + line.Runs[^1].Width, 0.001));
    }
}
