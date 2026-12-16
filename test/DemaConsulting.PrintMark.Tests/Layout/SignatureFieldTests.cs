using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     System tests for the optional empty PDF signature fields on the signature lines: off by default, one field per
///     signer at the position of its line, in the structure so that the file stays accessible, and the reports for a
///     name that repeats and for PDF/A, whose rules an empty field without appearance does not meet.
/// </summary>
public class SignatureFieldTests
{
    private static PdfReadback Build(string part, string overrides, string options, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(scratch.Path);
        var people = new StringBuilder();
        for (var i = 1; i <= 3; i++)
        {
            people.Append("    - {name: Person ").Append(i).Append(", role: Role}\n");
        }

        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\nBody.\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nmetadata:\n  title: Doc\n  date: 2026-01-01\n  approver:\n" + people + overrides + options + "parts:\n  - {id: a, files: [a.md]}\n  - " + part + "\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out result);
        return PdfReadback.Open(bytes);
    }

    private static List<PdfAnnotation> Widgets(PdfReadback pdf) =>
        Enumerable.Range(0, pdf.PageCount)
            .SelectMany(page => pdf.Document.Pages[page].GetAnnotations())
            .Where(annotation => annotation.Subtype?.Value == "Widget")
            .ToList();

    /// <summary>
    ///     Proves that no signature field is written unless asked for.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatureFields_Default_AreNotWritten()
    {
        // Arrange / Act
        using var pdf = Build("{id: sign, kind: signatories}", string.Empty, string.Empty, out _);

        // Assert
        Assert.Empty(Widgets(pdf));
        Assert.DoesNotContain("/FT /Sig", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a part can switch the fields on: one field per signer, named from the pattern, on its signature line
    ///     and tagged as a form element, so that the accessibility checker still finds nothing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatureFields_Enabled_AreOnTheSignatureLinesAndTagged()
    {
        // Arrange / Act
        using var pdf = Build("{id: sign, kind: signatories, signature-fields: true}", "overrides:\n  signatories:\n    signature-fields: {name: \"Sig-{group}-{index}\", height: 20}\n", string.Empty, out var result);

        // Assert
        var widgets = Widgets(pdf);
        Assert.Equal(3, widgets.Count);
        var raw = pdf.Raw;
        Assert.Contains("(Sig-approvers-1)", raw, StringComparison.Ordinal);
        Assert.Contains("(Sig-approvers-3)", raw, StringComparison.Ordinal);
        var page = Enumerable.Range(0, pdf.PageCount).First(p => Widgets(pdf).Count > 0 && pdf.Document.Pages[p].GetAnnotations().Any(a => a.Subtype?.Value == "Widget"));
        var height = pdf.Document.Pages[page].MediaBox.Height;
        var lines = pdf.Rectangles(page).Where(r => r.Height is > 0.7 and < 0.8 && r.Width > 80 && r.Width < 200).OrderBy(r => r.Top).ToList();
        Assert.Equal(3, lines.Count);
        var fields = widgets.OrderByDescending(w => w.Rectangle.Top).ToList();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(lines[i].Left, fields[i].Rectangle.Left, 0.05);
            Assert.Equal(lines[i].Width, fields[i].Rectangle.Right - fields[i].Rectangle.Left, 0.05);
            Assert.Equal(height - lines[i].Top, fields[i].Rectangle.Bottom, 0.05);
            Assert.Equal(20, fields[i].Rectangle.Top - fields[i].Rectangle.Bottom, 0.05);
        }

        Assert.Empty(pdf.AccessibilityIssues);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(pdf.Elements, e => e.Type == "Form");
    }

    /// <summary>
    ///     Proves that the theme can switch the fields on for every signatories part.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatureFields_ThemeSwitch_AppliesToThePart()
    {
        // Arrange / Act
        using var pdf = Build("{id: sign, kind: signatories}", "overrides:\n  signatories:\n    signature-fields: {enabled: true}\n", string.Empty, out _);

        // Assert
        Assert.Equal(3, Widgets(pdf).Count);
        Assert.Contains("(Signature1)", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the fields work in the stacked layout too: one field per signer, above the rule of the first signature
    ///     line and as wide as it, tagged as a form element, the file passing the accessibility checker, with the lines (rules
    ///     or underscores) and the anchors artifacts and the texts of the rows content.
    /// </summary>
    [Theory]
    [InlineData("rule")]
    [InlineData("underscore")]
    public void PrintMarkLibrary_SignatureFields_StackedLayout_AreAboveTheLinesAndAccessible(string style)
    {
        // Arrange / Act
        using var pdf = Build(
            "{id: sign, kind: signatories, signature-fields: true}",
            "overrides:\n  signatories:\n    layout: stacked\n    rows: [\"{signature-line:30ch} {date-line:10ch}\", \"{name}\", \"{role}\"]\n    line: {style: " + style + "}\n    signature-fields: {height: 24}\n",
            string.Empty,
            out var result);

        // Assert: three fields, one for each signer, each with the height of the theme
        var widgets = Widgets(pdf);
        Assert.Equal(3, widgets.Count);
        Assert.All(widgets, widget => Assert.Equal(24, widget.Rectangle.Top - widget.Rectangle.Bottom, 0.05));
        Assert.Contains("(Signature1)", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains("(Signature3)", pdf.Raw, StringComparison.Ordinal);

        // Assert: the text is in the structure in reading order, the lines are not
        Assert.Contains(pdf.Elements, e => e.Type == "Form");
        var last = pdf.PageCount - 1;
        Assert.Contains("Person 1 Role Person 2 Role Person 3 Role", System.Text.RegularExpressions.Regex.Replace(pdf.FoldedText(last), @"\\[sd]\d+\\|_+", string.Empty).Replace("  ", " ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("____", StringComparison.Ordinal));
        if (style == "rule")
        {
            Assert.Equal(6, pdf.Rectangles(last).Count(r => r.Height is > 0.7 and < 0.8 && r.Width > 30));
        }
        else
        {
            Assert.Contains("____", pdf.Text(last), StringComparison.Ordinal);
        }

        Assert.Contains("\\s3\\", pdf.Text(last), StringComparison.Ordinal);
        Assert.Contains("\\d3\\", pdf.Text(last), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a name pattern that gives two signers the same name leaves the second field out with a warning, and that
    ///     fields in a PDF/A document are refused: an error and no PDF/A claim, because an empty field has no appearance.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatureFields_ProblemsAreReported()
    {
        // Arrange / Act
        using var duplicate = Build("{id: sign, kind: signatories, signature-fields: true}", "overrides:\n  signatories:\n    signature-fields: {name: Same}\n", string.Empty, out var duplicateResult);
        using var archived = Build("{id: sign, kind: signatories, signature-fields: true}", string.Empty, "pdfa: a3u\n", out var archivedResult);

        // Assert
        Assert.Single(Widgets(duplicate));
        Assert.Equal(2, duplicateResult.Diagnostics.Count(d => d.Code == DiagnosticCodes.SignatoryProblem && d.Message.Contains("'Same' was left out", StringComparison.Ordinal)));
        Assert.Equal(3, Widgets(archived).Count);
        var refused = Assert.Single(archivedResult.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem && d.Message.Contains("6.3.3", StringComparison.Ordinal));
        Assert.Equal(DiagnosticSeverity.Error, refused.Severity);
        Assert.Null(archived.Document.GetXmpInfo()?.PdfA);
        Assert.DoesNotContain(archivedResult.Diagnostics, d => d.Code == DiagnosticCodes.PdfAFinding);
    }
}
