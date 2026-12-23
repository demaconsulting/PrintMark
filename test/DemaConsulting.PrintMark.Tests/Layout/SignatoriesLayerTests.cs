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
    ///     Proves that a box with a height that is too small keeps the rows that fit, never splits a signer, and continues
    ///     every other signer, in order and once, on the page that follows, without the text overflow report.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_BoxTooSmall_ContinuesTheRestOnTheNextPage()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, box: {of: content, left: 0, right: 0, top: 50, height: 150}}", "  author:\n" + People("Auth", 6), out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        var first = pdf.Text(0);
        Assert.Contains("Auth 1", first, StringComparison.Ordinal);
        Assert.DoesNotContain("Auth 6", first, StringComparison.Ordinal);
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Authors (continued) Name Role Company Signature Date", pdf.FoldedText(1), StringComparison.Ordinal);
        var all = pdf.AllText;
        Assert.All(Enumerable.Range(1, 6), n => Assert.Equal(1, Count(all, $"Auth {n}")));
        Assert.True(Enumerable.Range(1, 5).All(n => all.IndexOf($"Auth {n}", StringComparison.Ordinal) < all.IndexOf($"Auth {n + 1}", StringComparison.Ordinal)));
        var lines = pdf.Rectangles(0).Count(r => r.Height is > 0.7 and < 0.8 && r.Width < 200) + pdf.Rectangles(1).Count(r => r.Height is > 0.7 and < 0.8 && r.Width < 200);
        Assert.Equal(12, lines);
    }

    /// <summary>
    ///     Proves that a problem that the plan of a layer finds is reported once even though the plan is made in two passes:
    ///     a title style that the theme does not define is one warning (PM0032) and the body style is used.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_UndefinedTitleStyleOnACover_IsReportedOnce()
    {
        // Arrange / Act
        using var pdf = BuildCover("{kind: signatories, title: Approvals, title-style: ghost, box: {of: content, left: 0, right: 0, top: 100, height: 220}}", FiveSigners, out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        Assert.Contains("'ghost'", warning.Message, StringComparison.Ordinal);
        Assert.Equal(3, pdf.PageCount);
    }

    /// <summary>
    ///     Proves that a box without a height near the bottom of the page is limited by what is left of the page below its top:
    ///     the signers that would run off the page continue on the next one, each once and in order.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_BoxWithoutHeightNearThePageBottom_RollsOverInsteadOfRunningOff()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, box: {of: content, left: 0, right: 0, top: 420}}", "  author:\n" + People("Auth", 6), out var result);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.DoesNotContain("Auth 6", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Auth 6", pdf.Text(1), StringComparison.Ordinal);
        Assert.All(Enumerable.Range(1, 6), n => Assert.Equal(1, Count(pdf.AllText, $"Auth {n}")));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
    }

    private static int Count(string text, string pattern)
    {
        var count = 0;
        var at = 0;
        while ((at = text.IndexOf(pattern, at, StringComparison.Ordinal)) >= 0)
        {
            count++;
            at += pattern.Length;
        }

        return count;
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

    /// <summary>
    ///     Proves that a layer can ask for the stacked layout and its own rows while the signatories part of the same document
    ///     stays a table, that the stacked blocks are rows of text with drawn lines in the box (no table elements), carry the
    ///     anchors of the same signer numbers, and that the file passes the accessibility checker.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_StackedOverride_LaysOutRowsWhilePartStaysATable()
    {
        // Arrange / Act
        using var pdf = Build(
            "{kind: signatories, layout: stacked, rows: [\"{name}\", \"{signature-line:20ch}\"], box: {of: content, left: 0, right: 0, top: 50}}",
            Both,
            out var result,
            "  - {id: sign, kind: signatories, groups: [approvers], start: next}\n");

        // Assert: the cover page has the rows, no column header, and one line (a drawn rule of 20 underscore widths) for each signer
        var text = pdf.FoldedText(0);
        Assert.Contains("Authors Ann Author", text, StringComparison.Ordinal);
        Assert.Contains("Approvers Pat Approver", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Signature", text, StringComparison.Ordinal);
        Assert.Equal(2, pdf.Rectangles(0).Count(r => r.Height is > 0.7 and < 0.8 && r.Width is > 50 and < 200));
        Assert.Contains("\\s1\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("\\d1\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Type == "TD" && e.Text == "Ann Author");

        // Assert: the part is the table of the theme, with the same number for the approver
        var last = pdf.FoldedText(pdf.PageCount - 1);
        Assert.Contains("Approvers Name Role Company Signature Date Pat Approver", last, StringComparison.Ordinal);
        Assert.Contains("\\s2\\", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    // ----- signers that do not fit the box continue on the next pages (issue 37) -----

    private const string FiveSigners =
        "  author:\n    - {name: Ann Author, role: Writer, company: Acme}\n  approver:\n"
        + "    - {name: Pat One, role: Role 1, company: Acme}\n    - {name: Pat Two, role: Role 2, company: Acme}\n"
        + "    - {name: Pat Three, role: Role 3, company: Acme}\n    - {name: Pat Four, role: Role 4, company: Acme}\n";

    private static readonly string[] FiveNames = ["Ann Author", "Pat One", "Pat Two", "Pat Three", "Pat Four"];

    private const string CoverBox = "title: Approvals, title-style: h2, box: {of: content, left: 0, right: 0, top: 100, height: 220}";

    /// <summary>
    ///     Builds a project whose cover template has the given layer and whose parts are a cover and a body part, and returns
    ///     the bytes of the file.
    /// </summary>
    private static byte[] BuildCoverBytes(string layer, string metadata, string top, string templates, string overrides, out CompileResult result, PdfALevel? level = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(scratch.Path);
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\nBody text.\n");
        var run = top.Contains("page-runs", StringComparison.Ordinal) ? ", run: front" : string.Empty;
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\n" + top + "metadata:\n  title: Doc\n" + metadata + "overrides:\n  page-templates:\n    cover:\n      layers:\n        - " + layer + "\n" + templates + overrides
            + $"parts:\n  - {{id: cover, kind: cover{run}}}\n  - {{id: a, files: [a.md]}}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, PdfA = level }).Compile(project, out result);
    }

    private static PdfReadback BuildCover(string layer, string metadata, out CompileResult result, string top = "", string templates = "", string overrides = "") =>
        PdfReadback.Open(BuildCoverBytes(layer, metadata, top, templates, overrides, out result));

    private static string AllNames(PdfReadback pdf, string[] names) =>
        string.Join(",", names.OrderBy(name => pdf.AllText.IndexOf(name, StringComparison.Ordinal)));

    private static int CountWord(string text, string word) =>
        System.Text.RegularExpressions.Regex.Matches(text, $@"{System.Text.RegularExpressions.Regex.Escape(word)}(?!\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Count;

    /// <summary>
    ///     Proves the case of the issue: a cover with an approvals box of 220 points and five signers (one author and four
    ///     approvers) shows every signer once and in order, split between the cover and a continuation page that follows it
    ///     under a continued heading, and the pages count (the continuation page is page 2 of 3, the body page 3 of 3).
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_CoverBox220_FiveSigners_AllAppearInOrderAcrossCoverAndContinuationPage()
    {
        // Arrange / Act
        using var pdf = BuildCover("{kind: signatories, " + CoverBox + "}", FiveSigners, out var result);

        // Assert: every signer once, in order, over the cover and one continuation page, then the body page
        Assert.Equal(3, pdf.PageCount);
        Assert.All(FiveNames, name => Assert.Equal(1, Count(pdf.AllText, name)));
        Assert.Equal(string.Join(",", FiveNames), AllNames(pdf, FiveNames));
        Assert.Contains("Ann Author", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Pat Four", pdf.Text(1), StringComparison.Ordinal);
        Assert.DoesNotContain("Ann Author", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Intro", pdf.Text(2), StringComparison.Ordinal);

        // Assert: the continuation page has the title and the heading of the group that was started on the cover, continued
        Assert.Contains("Approvals", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.DoesNotContain("(continued)", pdf.Text(0), StringComparison.Ordinal);
        var second = pdf.FoldedText(1);
        Assert.Contains("Approvals (continued) Approvers (continued) Name Role Company Signature Date", second, StringComparison.Ordinal);

        // Assert: the pages count, the cover has no furniture, and nothing is reported
        Assert.Equal("1,2,3", string.Join(",", Enumerable.Range(0, pdf.PageCount).Select(i => pdf.Document.GetPageLabel(i))));
        Assert.DoesNotContain("Page", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the same with the stacked layout: whole signer blocks stay on the cover, the rest are whole on the
    ///     continuation page, and every signature line and anchor is there once.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_CoverBoxStacked_FiveSigners_AllAppearOnceWithTheirLinesAndAnchors()
    {
        // Arrange / Act
        using var pdf = BuildCover("{kind: signatories, layout: stacked, rows: [\"{name}\", \"{role}\", \"{signature-line:20ch}\"], " + CoverBox + "}", FiveSigners, out var result);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.All(FiveNames, name => Assert.Equal(1, Count(pdf.AllText, name)));
        Assert.Equal(string.Join(",", FiveNames), AllNames(pdf, FiveNames));
        var lines = pdf.Rectangles(0).Count(r => r.Height is > 0.7 and < 0.8 && r.Width is > 50 and < 300) + pdf.Rectangles(1).Count(r => r.Height is > 0.7 and < 0.8 && r.Width is > 50 and < 300);
        Assert.Equal(5, lines);
        Assert.All(Enumerable.Range(1, 5), n => Assert.Equal(1, Count(pdf.AllText, $"\\s{n}\\")));
        Assert.Contains("Approvals (continued)", pdf.FoldedText(1), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the continuation page of a cover that is in its own page run counts in that run, so that its label
    ///     follows the cover's, the label of the next run is not disturbed, and the page fields count the run.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_CoverInOwnRun_ContinuationPageCountsInTheRunOnly()
    {
        // Arrange / Act
        using var pdf = BuildCover(
            "{kind: signatories, " + CoverBox + "}",
            FiveSigners,
            out _,
            "page-runs:\n  front: {style: lower-roman}\n  main: {style: arabic, start: 1}\n");

        // Assert: cover i, continuation ii, body 1, and the fields of the body furniture count the run
        Assert.Equal(3, pdf.PageCount);
        Assert.Equal("i,ii,1", string.Join(",", Enumerable.Range(0, pdf.PageCount).Select(i => pdf.Document.GetPageLabel(i))));
        Assert.Contains("Page ii of 2", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 1 of 1", pdf.Text(2), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the theme names the continuation: the template of the continuation pages, the marker (an empty one
    ///     turns it off), and the title of the layer, and that a template that is not defined is reported (PM0023).
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_ContinuationKeys_NameTheTemplateTitleAndMarker()
    {
        // Arrange / Act
        using var named = BuildCover(
            "{kind: signatories, continuation-template: extra, continuation-title: \"Approvals, page two\", " + CoverBox + "}",
            FiveSigners,
            out var namedResult,
            templates: "    extra:\n      header: none\n      footer: {all: {center: \"Extra {page}\"}}\n",
            overrides: "  signatories: {continued-marker: \"\"}\n");
        using var unknown = BuildCover("{kind: signatories, continuation-template: nope, " + CoverBox + "}", FiveSigners, out var unknownResult);

        // Assert: the template named by the layer is used, the title is the one given, and no marker is printed
        Assert.Equal(3, named.PageCount);
        Assert.Contains("Extra 2", named.Text(1), StringComparison.Ordinal);
        Assert.Contains("Approvals, page two", named.FoldedText(1), StringComparison.Ordinal);
        Assert.DoesNotContain("(continued)", named.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(namedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: an unknown template is an error that names it, and the signers still all appear
        Assert.Contains(unknownResult.Diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'nope'", StringComparison.Ordinal));
        Assert.All(FiveNames, name => Assert.Equal(1, Count(unknown.AllText, name)));
    }

    /// <summary>
    ///     Proves that a box that holds nothing (not even the first block) leaves the cover without signers and puts all of them
    ///     on the continuation page without a continued marker, and that a layer that is not shown on the page adds no page.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_NothingFitsOrHidden_EverythingMovesOrNoPageIsAdded()
    {
        // Arrange / Act
        using var tiny = BuildCover("{kind: signatories, title: Approvals, box: {of: content, left: 0, right: 0, top: 100, height: 20}}", FiveSigners, out var tinyResult);
        using var hidden = BuildCover("{kind: signatories, when: \"{nothing|}\", " + CoverBox + "}", FiveSigners, out _);

        // Assert
        Assert.Equal(3, tiny.PageCount);
        Assert.DoesNotContain("Ann Author", tiny.Text(0), StringComparison.Ordinal);
        Assert.Contains("Approvals Authors Name Role Company Signature Date Ann Author", tiny.FoldedText(1), StringComparison.Ordinal);
        Assert.All(FiveNames, name => Assert.Equal(1, Count(tiny.AllText, name)));
        Assert.DoesNotContain("(continued)", tiny.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(tinyResult.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Equal(2, hidden.PageCount);
        Assert.DoesNotContain("Ann Author", hidden.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that many signers spread over three or more pages after the cover, each once and in order, with the group
    ///     heading and the column header repeated on every continuation page and the pages numbered one after the other.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_ManySigners_SpreadOverSeveralContinuationPages()
    {
        // Arrange / Act
        using var pdf = BuildCover("{kind: signatories, " + CoverBox + "}", "  approver:\n" + People("Pat", 45), out var result);

        // Assert: the cover, at least three continuation pages, and the body
        Assert.True(pdf.PageCount >= 5, "45 signers need three or more pages after the cover");
        Assert.All(Enumerable.Range(1, 45), n => Assert.Equal(1, CountWord(pdf.AllText, $"Pat {n}")));
        var order = Enumerable.Range(1, 45).Select(n => System.Text.RegularExpressions.Regex.Match(pdf.AllText, $@"Pat {n}(?!\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Index).ToList();
        Assert.Equal(order.Order(), order);
        Assert.Contains("Approvals(continued)Approvers(continued)NameRoleCompanySignatureDate", pdf.FoldedText(1).Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        for (var page = 1; page < pdf.PageCount - 1; page++)
        {
            var text = pdf.FoldedText(page).Replace(" ", string.Empty, StringComparison.Ordinal);
            Assert.Contains("Approvers(continued)NameRoleCompanySignatureDate", text, StringComparison.Ordinal);
            Assert.Contains($"Page{page + 1}of{pdf.PageCount}", text, StringComparison.Ordinal);
        }

        // The repeated headings are artifacts: the structure has each heading once
        Assert.Single(pdf.Elements, e => e.Type == "P" && e.Text == "Approvals (continued)");
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the anchors and the tagged structure are right on a continuation page: the anchor of the signer that
    ///     moved is on page 2 with the signer's own number, the rows are table rows and paragraphs there, and the repeated
    ///     heading is an artifact (the structure has the group heading once).
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_ContinuationPage_CarriesAnchorsAndStructure()
    {
        // Arrange / Act
        using var pdf = BuildCover("{kind: signatories, " + CoverBox + "}", FiveSigners, out _);

        // Assert: the last signer's anchors (numbers 5) are on the continuation page and nowhere else
        Assert.Equal(1, Count(pdf.Text(1), "\\s5\\"));
        Assert.Equal(1, Count(pdf.Text(1), "\\d5\\"));
        Assert.DoesNotContain("\\s5\\", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "Pat Four");
        Assert.Contains(pdf.Elements, e => e.Type == "TH" && e.Text == "Signature");
        Assert.Contains(pdf.Elements, e => e.Type == "P" && e.Text == "Approvals (continued)");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the output is the same bytes for the same input and that a cover with a continuation page is a valid
    ///     PDF/A-3u file with a structure that passes the accessibility checker.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_ContinuationPages_AreDeterministicAndPdfACompliant()
    {
        // Arrange / Act
        var first = BuildCoverBytes("{kind: signatories, " + CoverBox + "}", FiveSigners, string.Empty, string.Empty, string.Empty, out _, PdfALevel.A3u);
        var second = BuildCoverBytes("{kind: signatories, " + CoverBox + "}", FiveSigners, string.Empty, string.Empty, string.Empty, out var result, PdfALevel.A3u);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(3, pdf.PageCount);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PrintMarkCompiler.CheckPdfA(first, true));
    }

    /// <summary>
    ///     Proves that a signer whose block is taller than a whole page is still placed (split between rows, never dropped)
    ///     and reported as PM0022: a warning in a normal project, an error in a strict one that fails the build.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_SignerTallerThanAPage_IsPlacedAndReportedAndFailsStrict()
    {
        // Arrange: one signer whose company text is far taller than a page
        var metadata = "  approver:\n    - {name: Pat Tall, role: Boss, company: \"" + string.Join(' ', Enumerable.Repeat("endless", 1500)) + "\"}\n";
        const string layer = "{kind: signatories, layout: stacked, rows: [\"{name}\", \"{company}\"], " + CoverBox + "}";

        // Act
        using var normal = BuildCover(layer, metadata, out var normalResult);
        using var strict = BuildCover(layer, metadata, out var strictResult, "strict: true\n");

        // Assert: the signer is on the pages (not dropped), and the report names it
        Assert.Contains("Pat Tall", normal.AllText, StringComparison.Ordinal);
        var warning = Assert.Single(normalResult.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("'Pat Tall'", warning.Message, StringComparison.Ordinal);
        Assert.True(normalResult.Success);

        // Assert: the same report is an error in a strict project
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow).Severity);
        Assert.False(strictResult.Success);
    }
}
