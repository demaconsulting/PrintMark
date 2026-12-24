using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests of the Theming subsystem for the numbering of appendices: a theme text is bound and its keys
///     reach the layout.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that the <c>heading-numbers.appendix</c> keys of a theme text change the labels that the layout gives to the
    ///     headings of an appendix (prefix, style of the letters, and the format of the sub-levels), and that the labels of the
    ///     body stay as the format says.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Appendices_ThemeKeys_ReachTheLabelsOfTheLayout()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "heading-numbers:\n  enabled: true\n  format: \"{1}-{2}\"\n  appendix: {prefix: 'Annex ', style: lower-alpha}\n",
            out var diagnostics);
        var document = TableTestSupport.Parse("# Intro\n\n## Part\n\n# Limits {.appendix}\n\n## Channel\n").Document;

        // Act
        var layout = Paginator.Paginate(document, theme, FontLibrary.Default, "Test");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["1 Intro", "1-1 Part", "Annex a Limits", "a-1 Channel"], layout.Outline.Select(entry => entry.Title));
    }
}
