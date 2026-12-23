using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for numbered cross-references, laid out through <see cref="Paginator"/>
///     with the block layouter below it: references to targets in other parts and further down, the page form, and the
///     report of what cannot be resolved.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Proves that the parts of a document are referenced together: a reference in the first part names a table and an
    ///     appendix section of later parts (forward references), a reference in the appendix names a section of the body, the
    ///     numbers are the printed ones, the page form writes the page of the target, an unknown label is reported once as a
    ///     warning, and the same input gives the same layout.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CrossReferences_AcrossPartsAndForward_UseThePrintedNumbersAndPages()
    {
        // Arrange
        var theme = LayoutTestSupport.DefaultTheme() with { NumberHeadings = true };
        var filler = string.Join("\n\n", Enumerable.Range(1, 70).Select(i => $"Filler paragraph {i} of plain text."));
        static PartInput Part(string id, int index, string markdown, bool appendix = false) =>
            new(id, index, null, true, TableTestSupport.Parse(markdown).Document) { Appendix = appendix };
        var parts = new List<PartInput>
        {
            Part("body", 0, "# Intro {#sec:intro}\n\nSee @tbl:late, @sec:annex, [@sec:annex, page] and @fig:none.\n\n" + filler + "\n\nTable: Late {#tbl:late}\n\n| a |\n|---|\n| 1 |\n"),
            Part("annex", 1, "# Annex {#sec:annex}\n\nBack to @sec:intro.\n", appendix: true)
        };

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty);
        var again = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty);

        // Assert
        var text = string.Join('\n', layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(item => item.Text));
        Assert.Contains("See Table 1, Appendix A, Appendix A on page", text, StringComparison.Ordinal);
        Assert.Contains("Figure ??.", text, StringComparison.Ordinal);
        Assert.Contains("Back to Section 1.", text, StringComparison.Ordinal);
        var unknown = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.UnknownReference);
        Assert.Equal(DiagnosticSeverity.Warning, unknown.Severity);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code is DiagnosticCodes.DuplicateLabel or DiagnosticCodes.LabelWithoutNumber or DiagnosticCodes.TableOfContentsUnstable);
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(item => (item.Text, item.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(item => (item.Text, item.Bounds)));
    }
}
