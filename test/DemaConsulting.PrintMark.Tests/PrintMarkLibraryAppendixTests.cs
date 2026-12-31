using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of lettered appendices: they use only the public API and read the resulting PDF file back with the
///     PDF library, checking the text of the headings, the table of contents, the outline of the bookmarks, the structure, the
///     links to appendix headings, the numbering of tables in an appendix, the theme keys, the report of a marker that has no
///     effect, the accessibility and PDF/A checks, and the determinism of the output.
/// </summary>
public class PrintMarkLibraryAppendixTests
{
    /// <summary>
    ///     A body file with a table, to count the tables of the body before the appendices.
    /// </summary>
    private const string Body = "# Purpose\n\nThe body, see [the limits](b.md#calibration-limits).\n\nTable: Body table\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n## Scope\n\nText.\n";

    /// <summary>
    ///     An appendix file with two appendices, a sub-level, and a table.
    /// </summary>
    private const string Annex = "# Pinned toolchain\n\nUse the pinned versions.\n\n## Compiler\n\n### Archive\n\nCheck it.\n\n# Calibration limits\n\nTable: Limits table\n\n| C | D |\n|---|---|\n| 3 | 4 |\n\n## Channel\n\nLimits apply.\n";

    /// <summary>
    ///     The fixed date that makes the output reproducible.
    /// </summary>
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Writes a document of a body part, a table of contents, and an appendix part, and compiles it.
    /// </summary>
    /// <param name="annexPart">The YAML of the appendix part.</param>
    /// <param name="extra">More top-level project keys, each ending with a line break.</param>
    /// <param name="options">The compiler options, or <see langword="null"/> for the defaults of a reproducible build.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] CompileProject(string annexPart, string extra, CompileOptions? options, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), Body);
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), Annex);
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nheading-numbers: {enabled: true, depth: 3}\n" + extra + "parts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n" + annexPart + "\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options ?? new CompileOptions { CreationDate = Date }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves the core of the feature in a project: the headings of a part with <c>appendix: true</c> are lettered in the
    ///     text, the table of contents lists them with the letters, the outline of the bookmarks has the same titles, the
    ///     structure has the headings, and the body keeps its numbers.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Appendices_PartKey_LettersHeadingsContentsAndBookmarks()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileProject("  - {id: annex, files: [b.md], start: next, appendix: true}", string.Empty, null, out var result));

        // Assert: no report
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // The headings of the pages: the body is numbered as always, the appendices are lettered
        var text = pdf.FoldedAllText;
        Assert.Contains("1 Purpose", text, StringComparison.Ordinal);
        Assert.Contains("1.1 Scope", text, StringComparison.Ordinal);
        Assert.Contains("Appendix A Pinned toolchain", text, StringComparison.Ordinal);
        Assert.Contains("A.1 Compiler", text, StringComparison.Ordinal);
        Assert.Contains("A.1.1 Archive", text, StringComparison.Ordinal);
        Assert.Contains("Appendix B Calibration limits", text, StringComparison.Ordinal);
        Assert.Contains("B.1 Channel", text, StringComparison.Ordinal);

        // The table of contents (page 1) lists them with the letters
        var contents = pdf.FoldedText(0);
        Assert.Contains("Appendix A", contents, StringComparison.Ordinal);
        Assert.Contains("Pinned toolchain", contents, StringComparison.Ordinal);
        Assert.Contains("A.1", contents, StringComparison.Ordinal);
        Assert.Contains("Appendix B", contents, StringComparison.Ordinal);
        Assert.Contains("B.1", contents, StringComparison.Ordinal);

        // The outline has the same titles in the same order, below the body
        var titles = pdf.Document.Outline.Descendants().Select(item => item.Title).ToList();
        Assert.Equal(
            ["1 Purpose", "1.1 Scope", "Appendix A Pinned toolchain", "A.1 Compiler", "A.1.1 Archive", "Appendix B Calibration limits", "B.1 Channel"],
            titles.Where(title => !title.Equals("Contents", StringComparison.Ordinal)));

        // The structure has the heading elements with the lettered text, and the file is accessible
        var headings = pdf.Elements.Where(element => element.Type.Length == 2 && element.Type[0] == 'H').Select(element => element.Text).ToList();
        Assert.Contains("Appendix A Pinned toolchain", headings);
        Assert.Contains("A.1.1 Archive", headings);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link to the title of an appendix keeps working: the anchor of the heading is the slug of its title,
    ///     without the letter and without the mark, so the link of the body goes to the appendix page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Appendices_Links_StillReachTheHeadingByItsTitle()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileProject("  - {id: annex, files: [b.md], start: next, appendix: true}", string.Empty, null, out var result));

        // Assert: the link in the body paragraph is written and resolved, with no report
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.LinkTargetNotFound or DiagnosticCodes.LinkNotWritten);
        var bodyPage = Enumerable.Range(0, pdf.PageCount).First(page => pdf.FoldedText(page).Contains("the limits", StringComparison.Ordinal) && !pdf.FoldedText(page).Contains("Contents", StringComparison.Ordinal));
        Assert.NotEmpty(pdf.Links(bodyPage));
    }

    /// <summary>
    ///     Proves that the figure and table numbers do not change in an appendix: the counters of the document go on, so the
    ///     first table of the appendix is the second table of the document, and the list of tables says so.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Appendices_TableNumbers_GoOnAcrossTheBodyAndTheAppendix()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileProject("  - {id: annex, files: [b.md], start: next, appendix: true}\n  - {id: tables, kind: list-of-tables, start: next}", string.Empty, null, out _));

        // Assert
        var text = pdf.FoldedAllText;
        Assert.Contains("Table 1", text, StringComparison.Ordinal);
        Assert.Contains("Body table", text, StringComparison.Ordinal);
        Assert.Contains("Table 2", text, StringComparison.Ordinal);
        Assert.Contains("Limits table", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Table A", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the heading class in a plain compile of Markdown files: a level-1 heading with <c>{.appendix}</c> starts the
    ///     appendices for the rest of the file, the mark is not printed, and the anchor is that of the title.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Appendices_HeadingClass_StartsTheAppendicesInTheFile()
    {
        // Arrange
        const string Markdown = "# Intro\n\nSee [limits](#limits).\n\n## Detail\n\n# Limits {.appendix}\n\nText.\n\n## Channel\n\n# Closing {#sec:closing}\n";

        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { NumberHeadings = true, CreationDate = Date }).Compile([new MarkdownSource("doc.md", Markdown)], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        Assert.Contains("1 Intro", text, StringComparison.Ordinal);
        Assert.Contains("1.1 Detail", text, StringComparison.Ordinal);
        Assert.Contains("Appendix A Limits", text, StringComparison.Ordinal);
        Assert.Contains("A.1 Channel", text, StringComparison.Ordinal);
        Assert.Contains("Appendix B Closing", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{.appendix}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{#sec:closing}", text, StringComparison.Ordinal);
        Assert.NotEmpty(pdf.Links(0));
        Assert.Equal(
            ["1 Intro", "1.1 Detail", "Appendix A Limits", "A.1 Channel", "Appendix B Closing"],
            pdf.Document.Outline.Descendants().Select(item => item.Title));
    }

    /// <summary>
    ///     Proves that the theme sets the prefix, the style of the letters, and the format of the sub-levels, and that the
    ///     table of contents and the outline follow.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Appendices_ThemeKeys_AreHonoredInTextContentsAndOutline()
    {
        // Arrange
        const string Theme = "printmark-theme: 1\nheading-numbers:\n  enabled: true\n  format: \"{1}-{2}-{3}\"\n  appendix: {prefix: 'Annex ', style: lower-alpha}\n";
        const string Markdown = "# Intro\n\n# Limits {.appendix}\n\n## Channel\n";
        var options = new CompileOptions { Themes = [new ThemeSource("theme.yaml", Theme)], CreationDate = Date };

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", Markdown)], out var result));

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        Assert.Contains("1 Intro", text, StringComparison.Ordinal);
        Assert.Contains("Annex a Limits", text, StringComparison.Ordinal);
        Assert.Contains("a-1 Channel", text, StringComparison.Ordinal);
        Assert.Equal(["1 Intro", "Annex a Limits", "a-1 Channel"], pdf.Document.Outline.Descendants().Select(item => item.Title));
    }

    /// <summary>
    ///     Proves that an appendix marker with heading numbers off is reported once (PM0042) as a warning that does not fail a
    ///     strict project, and that the headings are printed without numbers.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Appendices_NumbersOff_ReportsWarningAndPrintsPlainHeadings()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), Annex);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\nparts:\n  - {id: annex, files: [b.md], appendix: true}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CreationDate = Date }).Compile(project, out var result));

        // Assert
        var finding = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AppendixMarkerIgnored);
        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.True(result.Success);
        var text = pdf.FoldedAllText;
        Assert.Contains("Pinned toolchain", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Appendix A", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output with appendices is the same for the same input and passes the PDF/A and accessibility checks.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    public void PrintMarkLibrary_Appendices_Output_IsDeterministicAndPdfACompliant(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = Date };
        const string Part = "  - {id: annex, files: [b.md], start: next, appendix: true}";

        // Act
        var first = CompileProject(Part, string.Empty, options, out var result);
        var second = CompileProject(Part, string.Empty, options, out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
    }
}
