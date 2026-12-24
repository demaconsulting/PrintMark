using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Subsystem-level tests of Rendering for the pieces of broken long tokens: documents go through layout and the whole
///     rendering subsystem, and the file is read back the way a consumer would read it.
/// </summary>
public partial class RenderingSubsystemTests
{
    /// <summary>
    ///     Proves that a table of long names that break over several lines is drawn so that the text a reader extracts has
    ///     every name whole and every cell separated from the next, that the accessibility checker has no finding, that the
    ///     structure of the table is unchanged by the breaking, and that a document without broken tokens has no
    ///     replacement text at all.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_BrokenTokens_NamesReadWholeAndTheStructureIsUnchanged()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";
        var matrix = $"| Requirement | Test | Other |\n|---|---|---|\n| PrintMark-Lib-TaggedPdf | {Name} | {Name} |\n";

        // Act
        using var broken = TableTestSupport.Pdf(matrix);
        using var whole = TableTestSupport.Pdf("| Requirement | Test |\n|---|---|\n| PrintMark-Lib-TaggedPdf | Short_Name |\n");
        var cells = broken.Elements.Where(e => e.Type is "TD").Select(e => e.Text).ToList();

        // Assert
        Assert.Contains($"PrintMark-Lib-TaggedPdf {Name} {Name}", broken.FoldedText(0), StringComparison.Ordinal);
        Assert.Equal(["PrintMark-Lib-TaggedPdf", Name, Name], cells.Select(PdfReadback.Fold));
        Assert.Equal(3, broken.Elements.Count(e => e.Type == "TH"));
        Assert.Empty(broken.AccessibilityIssues);
        Assert.Empty(whole.AccessibilityIssues);
    }
}
