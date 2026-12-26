using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the styles of the titles of the generated parts (<c>revisions-title</c>, <c>signatories-title</c>,
///     <c>list-title</c>, <c>list-of-figures-title</c>, and <c>list-of-tables-title</c>): the reproduction of issue 85
///     compiled as a project and read back from the finished PDF file, the three new names on their own pages, the titles
///     that stay level-1 headings in the tag tree, the outline, and the contents, and the files of existing themes, which
///     do not change by a byte.
/// </summary>
public class PrintMarkLibraryTitleStyleTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     The center of the content of a US Letter page with the default margins.
    /// </summary>
    private const double PageCenter = 306;

    private const string Repro = "styles:\n  h1: {size: 20, color: \"#0858A8\", align: left}\n  toc-title: {size: 14, bold: true, align: center}\n";

    private const string Project =
        "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: Guide\n  revisions: [{version: A, date: 2026-01-01, description: First}]\n"
        + "  approver: [{name: Person One, role: Lead}]\n"
        + "parts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: lof, kind: list-of-figures, start: next}\n"
        + "  - {id: lot, kind: list-of-tables, start: next}\n  - {id: body, files: [a.md], start: next}\n"
        + "  - {id: sign, kind: signatories, title: Sign-off, start: next}\n  - {id: rev, kind: revisions, start: next}\n";

    private const string Body = "# Chapter\n\nText.\n\nTable: Sizes\n\n| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n";

    private static byte[] Compile(string theme, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), Body);
        File.WriteAllText(Path.Join(scratch.Path, "t.theme.yaml"), "printmark-theme: 1\n" + theme);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), Project);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result);
    }

    private static ReadLine Line(PdfReadback pdf, int page, string text) =>
        pdf.Lines(page).Single(line => line.Text == text);

    private static double Center(ReadLine line) => (line.Left + line.Right) / 2;

    /// <summary>
    ///     Proves the reproduction of issue 85, compiled with --strict: the title of the revision history is centered, bold,
    ///     and black through <c>revisions-title</c> while the chapter stays left, blue, and 20 points and the contents title
    ///     follows <c>toc-title</c>; the revision title is still an H1 element of the tag tree, a bookmark, and an entry of
    ///     the contents, and the file passes the accessibility check. Without the new key the revision title is left and blue.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TitleStyles_Issue85Repro_CentersTheRevisionTitleAndKeepsItAHeading()
    {
        // Arrange / Act
        var styled = Compile(Repro + "  revisions-title: {align: center, bold: true, color: \"#000000\"}\n", out var result);
        var plain = Compile(Repro, out var plainResult);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(styled);
        using var before = PdfReadback.Open(plain);

        // Assert: pages are contents, figures, tables, chapter, signatures, revisions
        Assert.Equal(6, pdf.PageCount);
        var chapter = pdf.Lines(3).First(line => line.Text == "Chapter");
        Assert.Equal(72, chapter.Left, 1);
        Assert.Equal(20, chapter.FontSize, 1);

        // Assert: the revision title is centered, 20 points from h1, and left in the theme without the key
        var title = Line(pdf, 5, "Revision History");
        Assert.Equal(PageCenter, Center(title), 1);
        Assert.Equal(20, title.FontSize, 1);
        Assert.Equal(72, Line(before, 5, "Revision History").Left, 1);

        // Assert: the contents title is the toc-title
        var contents = Line(pdf, 0, "Contents");
        Assert.Equal(PageCenter, Center(contents), 1);
        Assert.Equal(14, contents.FontSize, 1);

        // Assert: the title is a level-1 heading, a bookmark, and an entry of the contents
        Assert.Contains(pdf.Elements, element => element.Type == "H1" && element.Text == "Revision History");
        Assert.Contains("Revision History", pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Contains("Revision History", pdf.Text(0), StringComparison.Ordinal);
        Assert.Equal(
            before.Elements.Where(element => element.Type.StartsWith('H')).Select(element => (element.Type, element.Text, element.Depth)),
            pdf.Elements.Where(element => element.Type.StartsWith('H')).Select(element => (element.Type, element.Text, element.Depth)));
        Assert.Equal(before.Document.Outline.Descendants().Select(item => item.Title), pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal(before.Text(0), pdf.Text(0));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the three new names on their own pages, with <c>list-title</c> for the lists, the title of one list winning
    ///     for that list, and <c>signatories-title</c> for the signatures; the titles stay H1 elements and the contents keeps
    ///     its title.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TitleStyles_NewNames_StyleTheirOwnPart()
    {
        // Arrange / Act
        var bytes = Compile(
            Repro
            + "  list-title: {size: 12, align: right}\n  list-of-tables-title: {size: 9, align: left}\n  signatories-title: {size: 11, align: right}\n",
            out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        var figures = Line(pdf, 1, "List of Figures");
        var tables = Line(pdf, 2, "List of Tables");
        var signatories = Line(pdf, 4, "Sign-off");
        var revisions = Line(pdf, 5, "Revision History");
        Assert.Equal((12.0, 540.0), (figures.FontSize, Math.Round(figures.Right)));
        Assert.Equal((9.0, 72.0), (tables.FontSize, Math.Round(tables.Left)));
        Assert.Equal((11.0, 540.0), (signatories.FontSize, Math.Round(signatories.Right)));
        Assert.Equal((20.0, 72.0), (revisions.FontSize, Math.Round(revisions.Left)));
        Assert.Equal(14, Line(pdf, 0, "Contents").FontSize, 1);
        Assert.Contains(pdf.Elements, element => element.Type == "H1" && element.Text == "Sign-off");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the file of a theme that does not use the new names does not change by a byte when the names are
    ///     stated at the style that they fall back to (<c>h1</c> for the revisions and the signatories, <c>toc-title</c> for
    ///     the lists), and that a theme that states only <c>toc-title</c> draws the titles of its lists with it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TitleStyles_FallbackRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        const string restated =
            "  revisions-title: {size: 20, color: \"#0858A8\", align: left}\n  signatories-title: {align: left}\n"
            + "  list-title: {size: 14, bold: true, align: center}\n  list-of-figures-title: {align: center}\n  list-of-tables-title: {size: 14}\n";

        // Act
        var none = Compile(Repro, out var noneResult);
        var stated = Compile(Repro + restated, out var statedResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(statedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(none, stated);
        using var pdf = PdfReadback.Open(none);
        foreach (var (page, title) in new[] { (1, "List of Figures"), (2, "List of Tables") })
        {
            var line = Line(pdf, page, title);
            Assert.Equal(14, line.FontSize, 1);
            Assert.Equal(PageCenter, Center(line), 1);
        }

        Assert.Equal(20, Line(pdf, 5, "Revision History").FontSize, 1);
        Assert.Equal(20, Line(pdf, 4, "Sign-off").FontSize, 1);
    }
}
