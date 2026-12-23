using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for the breaking of long unbroken tokens, laid out through
///     <see cref="Paginator"/> with the block layouter, table layouter, and line breaker below it.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Proves that a trace matrix whose long test names cannot fit with whole words is laid out inside the margins with
    ///     the names broken at their natural points and no report of narrow columns, that the pieces of every name are
    ///     fragments of that name, that a table with room is laid out as before (no fragment), and that the layout is the
    ///     same for the same input.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_LongTokens_TraceMatrixFitsWithBrokenNamesAndRoomyTablesAreUnchanged()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";
        var matrix = $"| Requirement | Test | Other |\n|---|---|---|\n| PrintMark-Lib-TaggedPdf | {Name} | {Name} |\n";
        const string Roomy = "| Requirement | Test |\n|---|---|\n| PrintMark-Lib-TaggedPdf | PrintMarkLibrary_Tagged |\n";

        // Act
        var layout = PaginateMarkdown(matrix);
        var again = PaginateMarkdown(matrix);
        var roomy = PaginateMarkdown(Roomy);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        Assert.Equal(2, runs.Count(run => run.Fragment is { IsFirst: true }));
        Assert.All(runs.Where(run => run.Fragment is not null), run => Assert.Equal(Name, run.Fragment!.Whole));
        Assert.All(roomy.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs), run => Assert.Null(run.Fragment));
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }
}
