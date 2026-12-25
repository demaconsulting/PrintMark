using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests of Theming for the switches of the breaking of long unbroken tokens: a theme file states them
///     and layout consumes the bound values as the theme states them.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that the <c>break-tokens</c> keys bind from a theme file and decide the layout: a theme that switches the
    ///     table and the inline code off gives whole words (and the report of narrow columns), a theme that leaves them
    ///     alone breaks long tokens at natural points, and the switch of ordinary text turns the breaking on for a paragraph.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BreakTokens_BindFromAThemeFileAndDecideTheBreakingOfTheDocument()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";
        var matrix = $"| Requirement | Test | Other |\n|-----|------|------|\n| PrintMark-Lib-TaggedPdf | {Name} | `{Name}` |\n";
        var text = $"Long {Name}_{Name} word.\n";
        var off = TableTestSupport.BindTheme("styles:\n  table: {break-tokens: false}\n  inline-code: {break-tokens: false}\n", out var offDiagnostics);
        var on = TableTestSupport.BindTheme("typography: {break-tokens: true}\n", out var onDiagnostics);

        // Act
        var kept = TableTestSupport.Layout(matrix, off);
        var broken = TableTestSupport.Layout(matrix);
        var paragraphOff = TableTestSupport.Layout(text);
        var paragraphOn = TableTestSupport.Layout(text, on);
        static int Fragments(PageLayout layout) => layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(line => line.Runs).Count(run => run.Fragment is not null);

        // Assert
        Assert.Empty(offDiagnostics.Concat(onDiagnostics));
        Assert.Contains(kept.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(0, Fragments(kept));
        Assert.DoesNotContain(broken.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.True(Fragments(broken) >= 4);
        Assert.Equal(0, Fragments(paragraphOff));
        Assert.True(Fragments(paragraphOn) >= 2);
    }
}
