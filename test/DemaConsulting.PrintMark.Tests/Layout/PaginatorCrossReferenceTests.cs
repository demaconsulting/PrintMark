using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the repeated runs of <see cref="Paginator"/> that numbered cross-references need: a reference to a
///     target further down resolves, a page reference writes the page of its target and settles, and a document without such
///     references is laid out once.
/// </summary>
public class PaginatorCrossReferenceTests
{
    /// <summary>
    ///     Gets the text of a layout, one line to a text item, pages in order.
    /// </summary>
    private static string TextOf(PageLayout layout) =>
        string.Join('\n', layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(item => item.Text));

    /// <summary>
    ///     Proves that a reference to a target further down is written with its number in the result, with no report, and that
    ///     the result is the same as for a document in which the target comes first (the same numbers).
    /// </summary>
    [Fact]
    public void Paginator_CrossReferences_ForwardReference_ResolvesWithoutReport()
    {
        // Arrange
        var table = "Table: T {#tbl:t}\n\n| a |\n|---|\n| 1 |\n";

        // Act
        var forward = TableTestSupport.Layout("See @tbl:t.\n\n" + table);
        var backward = TableTestSupport.Layout(table + "\nSee @tbl:t.\n");

        // Assert
        Assert.Contains("See Table 1.", TextOf(forward).ReplaceLineEndings(" "), StringComparison.Ordinal);
        Assert.Contains("See Table 1.", TextOf(backward).ReplaceLineEndings(" "), StringComparison.Ordinal);
        Assert.Empty(forward.Diagnostics);
        Assert.Empty(backward.Diagnostics);
    }

    /// <summary>
    ///     Proves that a page reference writes the page that the target is really on: a table that is pushed to the second page
    ///     by the text before it, referenced from the first page, and a reference on the second page to a heading on the first.
    /// </summary>
    [Fact]
    public void Paginator_CrossReferences_PageForm_WritesThePageOfTheTarget()
    {
        // Arrange
        var filler = string.Join("\n\n", Enumerable.Range(1, 70).Select(i => $"Filler paragraph {i} of plain text."));
        var markdown = "# Start {#sec:start}\n\nSee [@tbl:t, page].\n\n" + filler + "\n\nTable: T {#tbl:t}\n\n| a |\n|---|\n| 1 |\n\nBack to [@sec:start, page].\n";

        // Act
        var layout = TableTestSupport.Layout(markdown, LayoutTestSupport.DefaultTheme() with { NumberHeadings = true });
        var text = TextOf(layout).ReplaceLineEndings(" ");

        // Assert: the table is on a later page than the first
        var tablePage = layout.Pages.Select((page, index) => (page, index)).First(entry => entry.page.Items.OfType<PlacedText>().Any(item => item.Text.StartsWith("Table 1:", StringComparison.Ordinal))).index + 1;
        Assert.True(tablePage > 1);
        Assert.Contains($"See Table 1 on page {tablePage}.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("on page ?", text, StringComparison.Ordinal);
        Assert.Contains("Back to Section 1 on page 1.", text, StringComparison.Ordinal);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableOfContentsUnstable);
    }

    /// <summary>
    ///     Proves that the page form follows the page labels of the page runs: a part numbered in lower-case Roman numerals
    ///     names its pages in them.
    /// </summary>
    [Fact]
    public void Paginator_CrossReferences_PageForm_UsesTheLabelOfThePageRun()
    {
        // Arrange: a front part in its own run and a body part that refers to a table of the front part
        var front = new PartInput("front", 0, null, true, TableTestSupport.Parse("Table: T {#tbl:t}\n\n| a |\n|---|\n| 1 |\n").Document) { Run = "front" };
        var body = new PartInput("body", 1, null, true, TableTestSupport.Parse("See [@tbl:t, page].\n").Document);
        var options = LayoutOptions.Default with { Runs = new Dictionary<string, RunSpec> { ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count), ["front"] = new(PageNumberStyle.LowerRoman, 1, BlankPolicy.Count) } };

        // Act
        var layout = Paginator.Paginate([front, body], LayoutTestSupport.DefaultTheme(), FontLibrary.Default, MetaMap.Empty, false, options);

        // Assert
        Assert.Contains("See Table 1 on page i.", TextOf(layout).ReplaceLineEndings(" "), StringComparison.Ordinal);
    }
}
