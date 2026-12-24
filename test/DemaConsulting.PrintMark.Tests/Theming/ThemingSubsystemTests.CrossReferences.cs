using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests of the Theming subsystem for the style of numbered cross-references: a theme text is bound and
///     its keys reach the text that the layout writes.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that the <c>cross-references</c> keys of a theme text change the words, the delimiter, and the page template
    ///     of the references that the layout writes, and that the figures and tables keep the numbers of their captions.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CrossReferences_ThemeKeys_ReachTheTextOfTheLayout()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "cross-references:\n  prefixes:\n    tbl: {singular: Tab., plural: Tabs.}\n  delimiter: \" & \"\n  ranges: false\n  page: \"{reference}, p. {page}\"\n",
            out var diagnostics);
        var document = TableTestSupport.Parse("Table: A {#tbl:a}\n\n| a |\n|---|\n| 1 |\n\nTable: B {#tbl:b}\n\n| a |\n|---|\n| 1 |\n\nSee [@tbl:a; @tbl:b] and [@tbl:b, page].\n").Document;

        // Act
        var layout = Paginator.Paginate(document, theme, FontLibrary.Default, "Test");

        // Assert
        Assert.Empty(diagnostics);
        var text = string.Join('\n', layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(item => item.Text));
        Assert.Contains("See Tabs. 1 & 2 and Tab. 2, p. 1.", text.ReplaceLineEndings(" "), StringComparison.Ordinal);
        Assert.Contains("Table 1: A", text, StringComparison.Ordinal);
    }
}
