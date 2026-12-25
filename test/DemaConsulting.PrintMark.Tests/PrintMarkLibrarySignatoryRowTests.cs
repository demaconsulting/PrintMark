using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the stacked signatory rows that the reproductions of the issues of PrintMark 0.1.5 describe, compiled
///     as a project (a body and a signatories part, with a theme of its own) and read back from the finished PDF file.
/// </summary>
public class PrintMarkLibrarySignatoryRowTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]";

    private const string LabelRows = "rows: [\"{group}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}{?, {role}}{?, {company}}\"]";

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string People(string prefix, int count)
    {
        var text = new StringBuilder();
        for (var i = 1; i <= count; i++)
        {
            text.Append("    - {name: ").Append(prefix).Append(' ').Append(i.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(", role: Role ").Append(i).Append(", company: ACME}\n");
        }

        return text.ToString();
    }

    private static int Count(string text, string find) =>
        (text.Length - text.Replace(find, string.Empty, StringComparison.Ordinal).Length) / find.Length;

    /// <summary>
    ///     Writes the project of issue 64 (a body and a signatories part, a stacked theme whose rows start with the group
    ///     label) and compiles it as the command of the issue does, with --strict.
    /// </summary>
    /// <param name="signatories">The body of the <c>signatories</c> section of the theme, without the layout.</param>
    /// <param name="approvers">The number of approvers besides the one author.</param>
    /// <param name="result">Receives the result of the compilation.</param>
    /// <param name="pdfa">The PDF/A level, or null for none.</param>
    private static byte[] BuildIssue64(string signatories, int approvers, out CompileResult result, PdfALevel? pdfa = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Release\n\nThe signers approve this release.\n");
        Write(scratch, "sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories:\n  layout: stacked\n  " + signatories.Replace("\n", "\n  ", StringComparison.Ordinal) + "\n");
        Write(
            scratch,
            "printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: Jane Doe, role: Lead Engineer, company: ACME}]\n  approver:\n"
            + People("Approver Person", approvers)
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate, PdfA = pdfa }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves the reproduction of issue 64 with the headings off (two approvers and one author, strict): the build is
    ///     clean, the label of each group is in its rows only (Author once, Approver twice), no heading element is in the
    ///     tag tree above the groups, no text of a small size stands in for a hidden heading, and with the headings on the
    ///     labels appear twice for the first signer of each group, as the issue reports.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue64Repro_HidesGroupHeadingsAndKeepsRowLabels()
    {
        // Arrange / Act
        var hidden = BuildIssue64("group-headings: false\n" + Groups + "\n" + LabelRows, 2, out var result);
        var shown = BuildIssue64(Groups + "\n" + LabelRows, 2, out var shownResult);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Empty(shownResult.Diagnostics);

        // Assert: the labels are in the rows only
        using var pdf = PdfReadback.Open(hidden);
        var text = pdf.AllText;
        Assert.Equal(1, Count(text, "Author"));
        Assert.Equal(2, Count(text, "Approver Person"));
        Assert.Equal(2, Count(text.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));

        // Assert: nothing is a heading element, and every line that holds a label is drawn at a readable size
        Assert.DoesNotContain(pdf.Elements, element => element.Text is "Author" or "Approver");
        var lines = Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page)).Where(line => line.Text.StartsWith("Author", StringComparison.Ordinal) || line.Text.StartsWith("Approver", StringComparison.Ordinal)).ToList();
        Assert.Equal(3 + 2, lines.Count);
        Assert.All(lines, line => Assert.True(line.FontSize >= 8, $"{line.Text} at {line.FontSize}"));
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: with the headings on the first signer of each group shows its label twice
        using var withHeadings = PdfReadback.Open(shown);
        Assert.Equal(2, Count(withHeadings.AllText, "Author"));
        Assert.Equal(3, Count(withHeadings.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
        Assert.Contains(withHeadings.Elements, element => element.Text == "Author");
    }

    /// <summary>
    ///     Proves that a group can choose its heading against the theme: with the headings off the approvers print theirs
    ///     (<c>show-heading: true</c>) and the authors do not, and with them on the authors hide theirs; the label of each
    ///     row is printed in both cases.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_GroupShowHeading_OverridesTheThemeForOneGroup()
    {
        // Arrange
        const string approversShown = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver, show-heading: true}]";
        const string authorsHidden = "groups: [{id: authors, key: author, heading: Author, show-heading: false}, {id: approvers, key: approver, heading: Approver}]";

        // Act
        var off = BuildIssue64("group-headings: false\n" + approversShown + "\n" + LabelRows, 1, out var offResult);
        var on = BuildIssue64(authorsHidden + "\n" + LabelRows, 1, out var onResult);

        // Assert
        Assert.Empty(offResult.Diagnostics);
        Assert.Empty(onResult.Diagnostics);
        using var offPdf = PdfReadback.Open(off);
        using var onPdf = PdfReadback.Open(on);
        Assert.Equal(1, Count(offPdf.AllText, "Author"));
        Assert.Equal(2, Count(offPdf.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
        Assert.Equal(1, Count(onPdf.AllText, "Author"));
        Assert.Equal(2, Count(onPdf.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
    }

    /// <summary>
    ///     Proves that a hidden heading is not drawn on the pages that continue a group: with 60 approvers and the headings
    ///     repeated (<c>repeat-headings: true</c>) no page has a "(continued)" heading, every approver is printed once and in
    ///     order, the label of every row is there, and with the headings on the same document does print the marker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_HiddenHeadings_NoContinuedHeadingOnContinuationPages()
    {
        // Arrange
        const int approvers = 60;

        // Act
        var hidden = BuildIssue64("group-headings: false\nrepeat-headings: true\n" + Groups + "\n" + LabelRows, approvers, out var result);
        var shown = BuildIssue64("repeat-headings: true\n" + Groups + "\n" + LabelRows, approvers, out _);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(hidden);
        Assert.True(pdf.PageCount >= 3, "the approvers continue on further pages");
        Assert.DoesNotContain("continued", pdf.AllText, StringComparison.Ordinal);
        var names = System.Text.RegularExpressions.Regex.Matches(pdf.AllText, @"Approver Person (\d\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.Equal(Enumerable.Range(1, approvers), names);
        Assert.Equal(approvers, Count(pdf.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
        Assert.Equal(1, Count(pdf.AllText, "Author"));
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the control, with the headings on the marker is printed
        using var withHeadings = PdfReadback.Open(shown);
        Assert.Contains("Approver (continued)", withHeadings.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the hidden headings give valid PDF/A-3 files at every level, an empty report of accessibility findings,
    ///     and the same bytes for the same input.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Signatories_HiddenHeadings_IsDeterministicPdfAAndPdfUA(PdfALevel level)
    {
        // Arrange
        const string signatories = "group-headings: false\n" + Groups + "\n" + LabelRows;

        // Act
        var first = BuildIssue64(signatories, 3, out var result, level);
        var second = BuildIssue64(signatories, 3, out _, level);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding || d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(1, Count(pdf.AllText, "Author"));
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
