using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests that the page numbers of the table of contents settle: the table of contents shifts the content by its own
///     pages, and the labels it prints are the real labels of the pages.
/// </summary>
public class TocSettlingTests
{
    private static Dictionary<string, string> RealLabels(PageLayout layout) =>
        layout.Pages
            .Where(page => page.Identity!.PartId == "body")
            .SelectMany(page => LayoutTestSupport.ContentOf(page)
                .Where(line => line.Text.StartsWith("Chapter ", StringComparison.Ordinal))
                .Select(line => (line.Text, page.Identity!.Label)))
            .ToDictionary(entry => entry.Text, entry => entry.Label);

    /// <summary>
    ///     Proves that a table of contents of several pages shifts the content by its pages and prints the real labels
    ///     for the first, a middle, and the last heading.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocSettling_MultiPageToc_PrintsRealLabels()
    {
        // Act
        var layout = TocTestSupport.Lay([TocTestSupport.Generated(depth: 1), TocTestSupport.Body(TocTestSupport.Chapters(200))]);

        // Assert
        var tocPages = layout.Pages.Count(page => page.Identity!.PartId == "toc0");
        Assert.True(tocPages >= 3);
        var real = RealLabels(layout);
        Assert.Equal((tocPages + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), real["Chapter 1"]);
        var printed = TocTestSupport.TocLines(layout).Skip(1).ToDictionary(entry => TocTestSupport.First(entry.Line), entry => TocTestSupport.Last(entry.Line));
        Assert.Equal(200, printed.Count);
        foreach (var name in new[] { "Chapter 1", "Chapter 100", "Chapter 200" })
        {
            Assert.Equal(real[name], printed[name]);
        }

        Assert.All(printed, entry => Assert.Equal(real[entry.Key], entry.Value));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
    }

    /// <summary>
    ///     Proves that a table of contents in a roman front run shows the arabic labels of the content, and its own pages
    ///     are numbered in roman.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocSettling_RomanFrontRun_ShowsArabicLabelsOfContent()
    {
        // Arrange
        var runs = new Dictionary<string, RunSpec>
        {
            ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count),
            ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
        };
        var options = new LayoutOptions(runs, PageSide.Recto, true);

        // Act
        var layout = TocTestSupport.Lay(
            [TocTestSupport.Generated(depth: 1, run: "front"), TocTestSupport.Body(TocTestSupport.Chapters(50), run: "main", restart: true)],
            options: options);

        // Assert
        var tocLabels = layout.Pages.Where(page => page.Identity!.PartId == "toc0").Select(page => page.Identity!.Label).ToList();
        Assert.Equal(["i", "ii"], tocLabels);
        var real = RealLabels(layout);
        Assert.Equal("1", real["Chapter 1"]);
        var printed = TocTestSupport.TocLines(layout).Skip(1).ToDictionary(entry => TocTestSupport.First(entry.Line), entry => TocTestSupport.Last(entry.Line));
        Assert.All(printed, entry => Assert.Equal(real[entry.Key], entry.Value));
        Assert.NotNull(layout.Labels);
    }

    /// <summary>
    ///     Proves that a table of contents that cannot settle within the allowed passes is reported as PM0029 and still
    ///     gives a complete layout.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocSettling_TooFewPasses_ReportsUnstableAndStillLaysOut()
    {
        // Arrange
        PartInput[] parts = [TocTestSupport.Generated(depth: 1), TocTestSupport.Body(TocTestSupport.Chapters(60))];

        // Act
        var unstable = TocTestSupport.Lay(parts, options: LayoutOptions.Default with { MaxTocPasses = 1 });
        var normal = TocTestSupport.Lay(parts);

        // Assert
        var warning = Assert.Single(unstable.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(normal.PageCount, unstable.PageCount);
        Assert.DoesNotContain(normal.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);

        // Assert: the fallback layout is complete: every entry, every destination, and a printed label for each
        var entries = TocTestSupport.TocLines(unstable).Skip(1).ToList();
        Assert.Equal(60, entries.Count);
        Assert.Equal(
            Enumerable.Range(1, 60).Select(i => "Chapter " + i.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            entries.Select(entry => TocTestSupport.First(entry.Line)));
        Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(TocTestSupport.Last(entry.Line))));
        var destinations = TocTestSupport.LabelsOfDestinations(unstable);
        Assert.True(destinations.Count >= 60);
        Assert.Equal(
            TocTestSupport.TocLines(normal).Select(entry => TocTestSupport.First(entry.Line)),
            TocTestSupport.TocLines(unstable).Select(entry => TocTestSupport.First(entry.Line)));
    }

    /// <summary>
    ///     Proves that a document with a table of contents is laid out the same way every time.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocSettling_SameInput_SameLayout()
    {
        // Arrange
        PartInput[] parts = [TocTestSupport.Generated(), TocTestSupport.Body(TocTestSupport.Chapters(70, sections: true))];

        // Act
        var first = TocTestSupport.Lay(parts);
        var second = TocTestSupport.Lay(parts);

        // Assert
        Assert.Equal(LayoutTestSupport.ContentLines(first), LayoutTestSupport.ContentLines(second));
        Assert.Equal(first.PageCount, second.PageCount);
    }

    /// <summary>
    ///     Proves that content after a table of contents and the table of contents itself each start on a page of their own,
    ///     and a table of contents after the content (at the end) is laid out too.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_TocSettling_TocAfterContent_ListsAndLabelsAreRight()
    {
        // Arrange
        PartInput[] parts = [TocTestSupport.Body(TocTestSupport.Chapters(12), index: 0), TocTestSupport.Generated(index: 1)];

        // Act
        var layout = TocTestSupport.Lay(parts);

        // Assert
        var real = RealLabels(layout);
        var entries = TocTestSupport.TocLines(layout).Skip(1).ToList();
        Assert.Equal(12, entries.Count);
        Assert.All(entries, entry => Assert.Equal(real[TocTestSupport.First(entry.Line)], TocTestSupport.Last(entry.Line)));
        Assert.Equal("toc1", layout.Pages[^1].Identity!.PartId);
    }
}
