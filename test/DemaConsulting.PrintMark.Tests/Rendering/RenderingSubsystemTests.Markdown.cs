using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Subsystem-level tests of Rendering for the text rise of superscripts and subscripts: documents go through layout
///     and the whole rendering subsystem, and the file is read back the way a consumer would read it.
/// </summary>
public partial class RenderingSubsystemTests
{
    /// <summary>
    ///     Proves that a document with scripts is drawn with each script raised or lowered from its line and the text of the
    ///     line extracted in order, that the structure of the page still passes the accessibility checker, and that a
    ///     document without scripts writes no rise at all.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_TextRise_ScriptsAreShiftedFromTheLineAndTheTextReadsInOrder()
    {
        // Act
        using var scripted = TableTestSupport.Pdf("Area 4 m^2^ and H~2~O, then E = mc^2^.\n");
        using var plain = TableTestSupport.Pdf("Area 4 m2 and H2O, then E = mc2.\n");
        var rises = scripted.Document.Pages[0].GetContentOperations()
            .Where(operation => operation.Operator == "Ts")
            .Select(operation => ((DemaConsulting.PdfKit.Objects.PdfNumber)Assert.Single(operation.Operands)).ToDouble())
            .ToList();

        // Assert: three shifted runs, each set and put back, and the text of the line is that of the plain document
        Assert.Equal(6, rises.Count);
        Assert.All(rises.Select((rise, index) => index % 2 == 0 ? rise != 0 : rise == 0), isPair => Assert.True(isPair));
        Assert.Contains(rises, rise => rise < 0);
        Assert.Contains(rises, rise => rise > 0);
        Assert.Equal(plain.FoldedText(0), scripted.FoldedText(0));
        Assert.DoesNotContain("Ts", plain.Operators(0));
        Assert.Empty(scripted.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a document with footnotes goes through layout and the whole rendering subsystem to a file with a Note
    ///     element for each note (a label that links back, then the text), a Reference element with a link for each number,
    ///     internal links that resolve, the notes after the body in the structure, and no accessibility finding.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Footnotes_NotesAndReferencesAreTaggedAndLinked()
    {
        // Act
        using var pdf = TableTestSupport.Pdf("Body text.[^a] More.^[Inline.]\n\n[^a]: First note.\n");
        var elements = pdf.Elements.ToList();
        var targets = pdf.Links(0).Select(link => ((DemaConsulting.PdfKit.PdfGoToAction)link.Action!).Destination!).ToList();

        // Assert: two notes and two references in the structure, the notes last, and four resolved internal links
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(["P", "Reference", "Link", "Reference", "Link", "Note", "Lbl", "Link", "P", "Note", "Lbl", "Link", "P"], elements.Skip(elements.FindIndex(e => e.Type == "P")).Select(e => e.Type));
        Assert.Equal(["1", "2"], elements.Where(e => e.Type == "Reference").Select(e => e.Text));
        Assert.Equal(4, targets.Count);
        Assert.All(targets, target => Assert.True(target.IsResolved));
        Assert.Equal(2, targets.Count(target => target.Name!.StartsWith("pm:fn-", StringComparison.Ordinal)));
        Assert.Contains("First note.", pdf.FoldedText(0), StringComparison.Ordinal);
    }
}
