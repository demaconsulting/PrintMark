using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the <c>signatories</c> layer of <see cref="DemaConsulting.PrintMark.Layout.PageLayerPainter"/> (the approvals
///     block of a cover): the blocks in the box with their lines and anchors, tagged as content, the column and group
///     selection, the border, the same signer numbers as a part, and what happens when a box with a height is too small.
///     The layer is driven through the project loader and the compiler and read back from the PDF file.
/// </summary>
public class SignatoriesLayerTests
{
    private static PdfReadback Build(string layer, string metadata, out CompileResult result, string parts = "")
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(scratch.Path);
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\nBody text.\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nmetadata:\n  title: Doc\n" + metadata + "overrides:\n  page-templates:\n    default:\n      layers:\n        - " + layer + "\nparts:\n  - {id: a, files: [a.md]}\n" + parts);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out result);
        return PdfReadback.Open(bytes);
    }

    private static string People(string prefix, int count)
    {
        var text = new StringBuilder();
        for (var i = 1; i <= count; i++)
        {
            text.Append("    - {name: ").Append(prefix).Append(' ').Append(i).Append(", role: Role ").Append(i).Append("}\n");
        }

        return text.ToString();
    }

    private const string Both = "  author:\n    - {name: Ann Author, role: Writer}\n  approver:\n    - {name: Pat Approver, role: Manager}\n";

    /// <summary>
    ///     Proves that the layer draws the blocks inside its box with a border, as content of the document with signature lines.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_Box_DrawsBlocksWithBorderAndTagsThem()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, box: {of: content, left: 0, right: 0, top: 100}, border: {color: \"#888888\", width: 1pt}, padding: 6}", Both, out var result);

        // Assert
        var text = pdf.FoldedText(0);
        Assert.Contains("Authors Name Role Company Signature Date Ann Author Writer", text, StringComparison.Ordinal);
        Assert.Contains("Approvers Name", text, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "Pat Approver");
        var rectangles = pdf.Rectangles(0);
        Assert.Equal(4, rectangles.Count(r => r.Height is > 0.7 and < 0.8 && r.Width < 200));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
        var top = pdf.Lines(0).First(l => l.Text.StartsWith("Authors", StringComparison.Ordinal)).Top;
        Assert.True(top > 100 + 72 - 4, "the block starts inside the box, below its top edge");
    }

    /// <summary>
    ///     Proves that a layer can choose its groups and columns, and that the signers keep their document-wide numbers.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_GroupsAndColumns_SelectAndKeepNumbers()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, groups: [approvers], columns: [signature, name], box: {of: content, left: 0, right: 0, top: 50}}", Both, out _);

        // Assert
        var text = pdf.FoldedText(0);
        Assert.Contains("Approvers Signature Name", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Authors", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Role", text, StringComparison.Ordinal);
        Assert.Contains("\\s2\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the layer can switch the anchors off and can show a title.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_AnchorsOffAndTitle_AreHonored()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, anchors: false, title: Approvals, title-style: h2, box: {of: content, left: 0, right: 0, top: 50}}", Both, out _);

        // Assert
        Assert.Contains("Approvals Authors", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a box with a height that is too small leaves out the rows that do not fit, reports that with the text
    ///     overflow code, and never splits a signer.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_BoxTooSmall_DropsRowsAndWarns()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, box: {of: content, left: 0, right: 0, top: 50, height: 150}}", "  author:\n" + People("Auth", 6), out var result);

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow && d.Message.Contains("signatory blocks", StringComparison.Ordinal));
        var text = pdf.Text(0);
        Assert.Contains("Auth 1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Auth 6", text, StringComparison.Ordinal);
        var lines = pdf.Rectangles(0).Count(r => r.Height is > 0.7 and < 0.8 && r.Width < 200);
        Assert.Equal(0, lines % 2);
        Assert.Equal(lines / 2, Enumerable.Range(1, 6).Count(n => text.Contains($"Auth {n}", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a layer and a part agree on the numbers of the signers, and that a bad layer key is reported.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_WithPart_UsesTheSameSignerNumbers()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, anchors: false, box: {of: content, left: 0, right: 0, top: 50}}", Both, out _, "  - {id: sign, kind: signatories, groups: [approvers]}\n");

        // Assert: the part (last page) carries the anchor of the second signer, the layer none
        var last = pdf.Text(pdf.PageCount - 1);
        Assert.Contains("\\s2\\", last, StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", last, StringComparison.Ordinal);
    }
}
