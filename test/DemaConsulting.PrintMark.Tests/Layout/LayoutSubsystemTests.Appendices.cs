using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for lettered appendices, laid out through <see cref="Paginator"/> with
///     the block layouter and the generated contents below it.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Proves that the parts of a document are numbered together: the body keeps its numbers, an appendix part is lettered
    ///     (letters go on from one appendix part to the next), a heading class starts the appendices in an ordinary part, the
    ///     contents and the outline carry the same labels, and the same input gives the same layout.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Appendices_PartsAndHeadingClass_AreLetteredInTheContentsAndOutline()
    {
        // Arrange
        var theme = LayoutTestSupport.DefaultTheme() with { NumberHeadings = true };
        static PartInput Part(string id, int index, string markdown, bool appendix = false) =>
            new(id, index, null, true, TableTestSupport.Parse(markdown).Document) { Appendix = appendix };
        var parts = new List<PartInput>
        {
            new("contents", 0, null, false, new Document([], [])) { Kind = PartKind.Toc },
            Part("body", 1, "# Purpose\n\nText.\n\n## Scope\n"),
            Part("annex", 2, "# Tools\n\n## Compiler\n", appendix: true),
            Part("more", 3, "# Limits {.appendix}\n\n## Channel\n")
        };

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty);
        var again = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty);

        // Assert: the outline and the contents have the same labels in the same order
        string[] expected = ["1 Purpose", "1.1 Scope", "Appendix A Tools", "A.1 Compiler", "Appendix B Limits", "B.1 Channel"];
        Assert.Equal(expected, layout.Outline.Select(entry => entry.Title));
        var contents = string.Join('\n', layout.Pages[0].Items.OfType<PlacedText>().Select(text => text.Text));
        Assert.Contains("Appendix A", contents, StringComparison.Ordinal);
        Assert.Contains("Appendix B", contents, StringComparison.Ordinal);
        Assert.Contains("B.1", contents, StringComparison.Ordinal);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.AppendixMarkerIgnored);
        Assert.Equal(expected, again.Outline.Select(entry => entry.Title));
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }
}
