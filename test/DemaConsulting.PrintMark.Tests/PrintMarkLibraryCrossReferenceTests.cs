using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the numbered cross-references (<c>@fig:id</c>, <c>[@tbl:a; @tbl:b]</c>, the page form, and
///     the labels): they use only the public API and read the resulting PDF file back with the PDF library, checking the
///     text a reader extracts, the links and where they go, the logical structure, the numbers that agree with the captions,
///     the lists, and the sections (appendices included), references that look ahead, the report of an unknown label and
///     what strict mode makes of it, the theme keys, the accessibility and PDF/A checks, and the determinism of the output.
/// </summary>
public class PrintMarkLibraryCrossReferenceTests
{
    /// <summary>
    ///     The fixed date that makes the output reproducible.
    /// </summary>
    private static readonly DateTimeOffset Date = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     A picture for the figures.
    /// </summary>
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"60\"><rect width=\"120\" height=\"60\" fill=\"#8CC084\"/></svg>";

    /// <summary>
    ///     The body: two figures, a table, a listing, and sections with labels; references to them in every form, to a table
    ///     and to an appendix further down (which is on a later page), and text that only looks like a reference.
    /// </summary>
    private static readonly string Body =
        "# Overview {#sec:overview}\n\n"
        + "Look at @fig:map, @Tbl:yield, @lst:count and @sec:rules; both [@fig:map; @fig:chart] and [-@fig:map] and "
        + "[Panel @fig:chart] are figures, and [@fig:map, page] says where. Later come @tbl:late and @sec:annex-a "
        + "(see [@sec:annex-a, page]). Write to office@orchard.example, not @ the desk or to @smith2020.\n\n"
        + "![The orchard map](map.svg){#fig:map width=40%}\n\n"
        + "![The yield chart](map.svg){#fig:chart width=30%}\n\n"
        + "Table: Yield by year {#tbl:yield}\n\n| Year | Crates |\n|------|--------|\n| 2023 | 410 |\n\n"
        + "```python {#lst:count caption=\"Counting crates\"}\ntotal = 410 + 820\n```\n\n"
        + "## Rules {#sec:rules}\n\nFollow the rules.\n\n"
        + string.Join("\n\n", Enumerable.Range(1, 60).Select(i => $"Filler paragraph {i} that fills the page with plain text.")) + "\n\n"
        + "Table: Late table {#tbl:late}\n\n| Year | Crates |\n|------|--------|\n| 2024 | 820 |\n";

    /// <summary>
    ///     The appendix: a lettered section with a sub-section, and references back to the body.
    /// </summary>
    private const string Annex = "# Limits {#sec:annex-a}\n\nBack to @sec:overview; the table is @tbl:late.\n\n## Detail {#sec:detail}\n\nSee @sec:detail and @Sec:annex-a.\n";

    /// <summary>
    ///     Writes a project and compiles it.
    /// </summary>
    /// <param name="body">The Markdown of the body part.</param>
    /// <param name="annex">The Markdown of the appendix part.</param>
    /// <param name="extra">More top-level project keys, each ending with a line break.</param>
    /// <param name="theme">The theme file text, or <see langword="null"/> for none.</param>
    /// <param name="options">The compiler options, or <see langword="null"/> for the defaults of a reproducible build.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The bytes of the PDF file, or an empty array when the compile failed.</returns>
    private static byte[] CompileProject(string body, string annex, string extra, string? theme, CompileOptions? options, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "map.svg"), Svg);
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), body);
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), annex);
        if (theme is not null)
        {
            File.WriteAllText(Path.Join(scratch.Path, "refs.theme.yaml"), theme);
        }

        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nstrict: true\nheading-numbers: {enabled: true, depth: 3}\n" + (theme is null ? string.Empty : "theme: [refs.theme.yaml]\n") + extra
            + "parts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: figures, kind: list-of-figures, title: Figures}\n  - {id: tables, kind: list-of-tables, title: Tables}\n"
            + "  - {id: body, files: [a.md], start: next}\n  - {id: annex, files: [b.md], start: next, appendix: true}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options ?? new CompileOptions { CreationDate = Date }).Compile(project, out result);
    }

    /// <summary>
    ///     Compiles the standard document and reads it back.
    /// </summary>
    private static PdfReadback Compile(out CompileResult result) => PdfReadback.Open(CompileProject(Body, Annex, string.Empty, null, null, out result));

    /// <summary>
    ///     Finds the pages that hold a text.
    /// </summary>
    private static List<int> PagesWith(PdfReadback pdf, string text) =>
        [.. Enumerable.Range(0, pdf.PageCount).Where(page => pdf.FoldedText(page).Contains(text, StringComparison.Ordinal))];

    /// <summary>
    ///     Proves the references in the text of a strict project: the words and numbers agree with the captions and the
    ///     headings (appendices included), groups, a suppressed prefix, and a prefix of its own are written, and text that only
    ///     looks like a reference stays as it is.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_Text_NumbersAgreeWithCaptionsAndHeadings()
    {
        // Act
        using var pdf = Compile(out var result);

        // Assert: a strict project with no report beyond information
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        Assert.Contains("Look at Figure 1, Table 1, Listing 1 and Section 1.1; both Figures 1, 2 and 1 and Panel 2 are figures", text, StringComparison.Ordinal);
        Assert.Contains("Later come Table 2 and Appendix A (see Appendix A on page", text, StringComparison.Ordinal);
        Assert.Contains("Back to Section 1; the table is Table 2.", text, StringComparison.Ordinal);
        Assert.Contains("See Section A.1 and Appendix A.", text, StringComparison.Ordinal);

        // The targets print the numbers that the references wrote
        Assert.Contains("Figure 1: The orchard map", text, StringComparison.Ordinal);
        Assert.Contains("Figure 2: The yield chart", text, StringComparison.Ordinal);
        Assert.Contains("Table 1: Yield by year", text, StringComparison.Ordinal);
        Assert.Contains("Table 2: Late table", text, StringComparison.Ordinal);
        Assert.Contains("Listing 1: Counting crates", text, StringComparison.Ordinal);
        Assert.Contains("1.1 Rules", text, StringComparison.Ordinal);
        Assert.Contains("Appendix A Limits", text, StringComparison.Ordinal);
        Assert.Contains("A.1 Detail", text, StringComparison.Ordinal);

        // Nothing is left unresolved, and text that only looks like a reference is as it was typed
        Assert.DoesNotContain("??", text, StringComparison.Ordinal);
        Assert.Contains("office@orchard.example", text, StringComparison.Ordinal);
        Assert.Contains("not @ the desk or to @smith2020.", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the lists of figures and tables print the numbers that the references use.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_ListsOfFiguresAndTables_ShowTheSameNumbers()
    {
        // Act
        using var pdf = Compile(out _);

        // Assert: the lists are on the first pages, before the body
        var front = string.Join(' ', Enumerable.Range(0, 2).Select(pdf.FoldedText));
        Assert.Contains("Figure 1", front, StringComparison.Ordinal);
        Assert.Contains("The orchard map", front, StringComparison.Ordinal);
        Assert.Contains("Figure 2", front, StringComparison.Ordinal);
        Assert.Contains("Table 2", front, StringComparison.Ordinal);
        Assert.Contains("Late table", front, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a reference is a link to its target: each link goes to a destination that is found in the file, on the
    ///     page of the target, including the references to a target that comes later and to an appendix.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_Links_GoToTheTargetsOnTheirPages()
    {
        // Act
        using var pdf = Compile(out _);
        var bodyPage = PagesWith(pdf, "Look at Figure 1").Single();
        var targets = pdf.Links(bodyPage).Select(link => Assert.IsType<PdfGoToAction>(link.Action).Destination!).ToList();

        // Assert: the destinations that the references of the paragraph name are all resolved
        Assert.All(targets, target => Assert.True(target.IsResolved, target.Name));
        string[] expected = ["pm:figure-1", "pm:table-1", "pm:listing-1", "pm:figure-2", "pm:table-2"];
        Assert.All(expected, name => Assert.Contains(targets, target => target.Name == name));
        Assert.Contains(targets, target => target.Name!.EndsWith("#sec:rules", StringComparison.Ordinal));
        Assert.Contains(targets, target => target.Name!.EndsWith("#sec:annex-a", StringComparison.Ordinal));

        // The pages: the figure and the section are on the page of the reference, the table and the appendix further on
        Assert.Equal(bodyPage, targets.First(target => target.Name == "pm:figure-1").PageIndex);
        Assert.Equal(PagesWith(pdf, "Table 2: Late table")[^1], targets.First(target => target.Name == "pm:table-2").PageIndex);
        Assert.Equal(PagesWith(pdf, "Appendix A Limits")[^1], targets.First(target => target.Name!.EndsWith("#sec:annex-a", StringComparison.Ordinal)).PageIndex);
    }

    /// <summary>
    ///     Proves the page form: it writes the page that the target is on (in the labels of the pages), for a target on the
    ///     same page and for one that comes later, and the file is the result of more than one layout pass.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_PageForm_NamesThePageOfTheTarget()
    {
        // Act
        using var pdf = Compile(out _);
        var text = pdf.FoldedAllText;
        var figurePage = PagesWith(pdf, "Figure 1: The orchard map")[^1] + 1;
        var annexPage = PagesWith(pdf, "Appendix A Limits")[^1] + 1;

        // Assert
        Assert.Contains($"Figure 1 on page {figurePage}", text, StringComparison.Ordinal);
        Assert.Contains($"Appendix A on page {annexPage}", text, StringComparison.Ordinal);
        Assert.True(annexPage > figurePage);
    }

    /// <summary>
    ///     Proves that the structure that assistive technology reads has the references as elements with links in them, with
    ///     the text of the references, and that the accessibility check has no finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_Structure_HasReferencesWithLinks()
    {
        // Act
        using var pdf = Compile(out _);
        var elements = pdf.Elements.ToList();
        var references = elements.Where(element => element.Type == "Reference").ToList();

        // Assert: the references of the document are there, and each holds a link with the written text
        Assert.True(references.Count >= 15, $"{references.Count} references");
        Assert.Contains(references, element => element.Text.Contains("Figure 1", StringComparison.Ordinal));
        Assert.Contains(elements, element => element.Type == "Link" && element.Text == "Table 2");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that an unknown label is a warning that a strict project makes an error (PM0039), with the place and the
    ///     label, and that a duplicate label (PM0040) is the same.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_Unknown_IsAWarningAndAnErrorInAStrictProject()
    {
        // Arrange: a reference to nothing and a label that is used twice
        var body = "# One {#sec:one}\n\nSee @fig:nope.\n\nTable: A {#tbl:x}\n\n| a |\n|---|\n| 1 |\n\nTable: B {#tbl:x}\n\n| a |\n|---|\n| 1 |\n";

        // Act
        CompileProject(body, "# Annex\n", string.Empty, null, null, out var strictResult);

        // Assert: both are errors with the place
        Assert.False(strictResult.Success);
        var unknown = Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.UnknownReference);
        Assert.Equal(DiagnosticSeverity.Error, unknown.Severity);
        Assert.Equal("a.md", unknown.Source);
        Assert.Equal(3, unknown.Line);
        Assert.Contains("@fig:nope", unknown.Message, StringComparison.Ordinal);
        var duplicate = Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.DuplicateLabel);
        Assert.Equal(DiagnosticSeverity.Error, duplicate.Severity);
    }

    /// <summary>
    ///     Proves that without a strict project the same problems are warnings, the file is written, and the unknown
    ///     reference shows with question marks; and that a reference to a heading without a number is PM0041 and prints its
    ///     title.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_Unknown_WithoutStrict_IsAWarningAndTheFileIsWritten()
    {
        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CreationDate = Date }).Compile(
            [new MarkdownSource("doc.md", "# Intro {#sec:intro}\n\nSee @fig:nope and @sec:intro.\n")],
            out var result));

        // Assert
        Assert.True(result.Success);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownReference && d.Severity == DiagnosticSeverity.Warning);
        var unnumbered = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.LabelWithoutNumber);
        Assert.Equal(DiagnosticSeverity.Warning, unnumbered.Severity);
        Assert.Contains("See Figure ?? and Intro.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a strict project with a theme that sets every key of the section compiles without a warning and that
    ///     the words, the delimiter, and the page template show in the file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossReferences_ThemeKeys_AreHonoredInThePdf()
    {
        // Arrange: short words, a slash between groups, a page template, no links
        const string theme = "printmark-theme: 1\ncross-references:\n  prefixes:\n    fig: {singular: Fig., plural: Figs.}\n    tbl: {singular: Tab., plural: Tabs.}\n    sec: {singular: Sec., plural: Secs.}\n    eq: {singular: Eq., plural: Eqs.}\n    lst: {singular: Listing, plural: Listings}\n    app: {singular: Annex, plural: Annexes}\n  link: false\n  ranges: false\n  delimiter: \" / \"\n  range-delimiter: \"-\"\n  page: \"{reference}, p. {page}\"\n  color: \"#2F6B3A\"\n  underline: true\n";

        // Act
        using var pdf = PdfReadback.Open(CompileProject(Body, Annex, string.Empty, theme, null, out var result));

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedAllText;
        Assert.Contains("Look at Fig. 1, Tab. 1, Listing 1 and Sec. 1.1; both Figs. 1 / 2 and 1 and Panel 2", text, StringComparison.Ordinal);
        Assert.Contains("Annex A, p.", text, StringComparison.Ordinal);
        Assert.Contains("Back to Sec. 1; the table is Tab. 2.", text, StringComparison.Ordinal);

        // No link was written for the references of the body page
        var bodyPage = PagesWith(pdf, "Look at Fig. 1").Single();
        Assert.Empty(pdf.Links(bodyPage));
    }

    /// <summary>
    ///     Proves that the same input gives the same file, and that the file is PDF/A and accessible at every level.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3b, "B")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PrintMarkLibrary_CrossReferences_Output_IsDeterministicAndPdfACompliant(PdfALevel level, string conformance)
    {
        // Arrange
        var options = new CompileOptions { CreationDate = Date, PdfA = level, AttachSources = false };

        // Act
        var first = CompileProject(Body, Annex, string.Empty, null, options, out var result);
        var second = CompileProject(Body, Annex, string.Empty, null, options, out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(conformance, pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
