using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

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
            // Every page that continues the layer starts with its title, marked as continued, above the repeated headings
            var text = pdf.FoldedText(page).Replace(" ", string.Empty, StringComparison.Ordinal);
            Assert.Contains("Approvals(continued)Approvers(continued)NameRoleCompanySignatureDate", text, StringComparison.Ordinal);
            Assert.Equal(1, Count(pdf.Text(page), "Approvals (continued)"));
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

    // ----- a signer is never dropped: the plan of pass 1 agrees with what pass 2 paints, and titles take fields -----

    private static byte[] BuildDoc(string yaml, (string Name, string Text)[] files, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(scratch.Path);
        foreach (var (name, text) in files)
        {
            File.WriteAllText(Path.Join(scratch.Path, name), text);
        }

        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out result);
    }

    private static string Box(double height) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"box: {{of: content, left: 0, right: 0, top: 50, height: {height}}}");

    private static void AssertEachOnceInOrder(PdfReadback pdf, IReadOnlyList<string> names)
    {
        var all = pdf.AllText;
        var at = names.Select(name => System.Text.RegularExpressions.Regex.Matches(all, $@"{System.Text.RegularExpressions.Regex.Escape(name)}(?!\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Index).ToList()).ToList();
        Assert.All(at.Zip(names), pair => Assert.True(pair.First.Count == 1, $"'{pair.Second}' appears {pair.First.Count} times"));
        var order = at.Select(list => list[0]).ToList();
        Assert.Equal(order.Order(), order);
    }

    /// <summary>
    ///     Proves that a condition that reads a late field (the page, the page count, the physical page, the section) gives
    ///     the same answer when the pages are planned as when they are painted: three signers in a box of 100 points, with the
    ///     layer shown only because the late field is not empty, are all there, once and in order, on a continuation page
    ///     (the finding that one signer was shown and no page was added).
    /// </summary>
    /// <param name="when">The condition of the layer.</param>
    [Theory]
    [InlineData("{page}")]
    [InlineData("{pages}")]
    [InlineData("{physical-page}")]
    [InlineData("{section}")]
    [InlineData("{? {pages}}")]
    public void PageLayerPainter_SignatoriesLayer_LateFieldWhen_PlansWhatItPaintsAndNeverDropsASigner(string when)
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, when: \"" + when + "\", " + Box(100) + "}", "  author:\n" + People("Auth", 3), out var result);

        // Assert
        Assert.True(pdf.PageCount >= 2, "the three signers do not fit 100 points");
        AssertEachOnceInOrder(pdf, ["Auth 1", "Auth 2", "Auth 3"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains($"of {pdf.PageCount}", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a late field in the title of a layer is the value of the page of the layer when the pages are
    ///     final ("p1/2": the page count includes the continuation page that the layer itself adds), and that the signers are
    ///     all there, for a table and for the stacked layout.
    /// </summary>
    /// <param name="layout">The layout of the layer.</param>
    [Theory]
    [InlineData("table")]
    [InlineData("stacked")]
    public void PageLayerPainter_SignatoriesLayer_LateFieldInTitle_IsTheFinalValueAndNothingIsDropped(string layout)
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, layout: " + layout + ", rows: [\"{name}\", \"{role}\"], title: \"Approvals p{page}/{pages}\", " + Box(150) + "}", "  author:\n" + People("Auth", 6), out var result);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Approvals p1/2", pdf.FoldedText(0), StringComparison.Ordinal);
        AssertEachOnceInOrder(pdf, ["Auth 1", "Auth 2", "Auth 3", "Auth 4", "Auth 5", "Auth 6"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a layer whose condition is empty on every page (a group that tests a missing key) is hidden, adds no
    ///     page, and shows no signer.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_LateFieldWhenEmpty_HidesTheLayerAndAddsNoPage()
    {
        // Arrange / Act
        using var pdf = Build("{kind: signatories, when: \"{? {nothing}}\", " + Box(100) + "}", "  author:\n" + People("Auth", 3), out var result);

        // Assert
        Assert.Equal(1, pdf.PageCount);
        Assert.DoesNotContain("Auth", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a document without signers prints the empty groups of the theme ("N/A") and no signer row, that
    ///     they fit one page when the box is tall enough, and that when the box is too small the headings of the groups are
    ///     continued rather than dropped: each heading is there once.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_ZeroSigners_ShowsTheEmptyGroupsOnceAndDropsNothing()
    {
        // Arrange / Act
        using var tall = Build("{kind: signatories, " + Box(300) + "}", string.Empty, out var tallResult);
        using var small = Build("{kind: signatories, " + Box(60) + "}", string.Empty, out var smallResult);
        using var hidden = Build("{kind: signatories, groups: [reviewers], when: \"{? {nothing}}\", " + Box(60) + "}", string.Empty, out var hiddenResult);

        // Assert
        Assert.Equal(1, tall.PageCount);
        Assert.Equal(1, Count(tall.AllText, "Authors"));
        Assert.Equal(1, Count(tall.AllText, "Approvers"));
        Assert.DoesNotContain("Signature", tall.AllText, StringComparison.Ordinal);
        Assert.True(small.PageCount >= 2);
        Assert.Equal(1, Count(small.AllText, "Authors"));
        Assert.Equal(1, Count(small.AllText, "Approvers"));
        Assert.Equal(1, hidden.PageCount);
        Assert.DoesNotContain(tallResult.Diagnostics.Concat(smallResult.Diagnostics).Concat(hiddenResult.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves the boundary of an exact fit: the smallest box height at which three signers fit (found by halving) shows
    ///     them all on the one page, a box that is a fraction of a point smaller continues one signer on a second page, and
    ///     in both cases every signer is there once and in order, for a table and for the stacked layout.
    /// </summary>
    /// <param name="layout">The layout of the layer.</param>
    [Theory]
    [InlineData("table")]
    [InlineData("stacked")]
    public void PageLayerPainter_SignatoriesLayer_ExactFitAtTheBoxBoundary_NeverDropsASigner(string layout)
    {
        // Arrange
        string[] names = ["Auth 1", "Auth 2", "Auth 3"];
        string Layer(double height) => "{kind: signatories, layout: " + layout + ", rows: [\"{name}\", \"{role}\"], " + Box(height) + "}";
        PdfReadback Open(double height) => Build(Layer(height), "  author:\n" + People("Auth", 3), out _);

        // Act: the box height at which the signers just fit
        double low = 20;
        double high = 400;
        while (high - low > 0.01)
        {
            var middle = (low + high) / 2;
            using var probe = Open(middle);
            if (probe.PageCount == 1)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        using var fits = Open(high);
        using var short1 = Open(low);

        // Assert
        Assert.Equal(1, fits.PageCount);
        AssertEachOnceInOrder(fits, names);
        Assert.Equal(2, short1.PageCount);
        AssertEachOnceInOrder(short1, names);
    }

    /// <summary>
    ///     Proves that a signatories part at the very end of the document, on a page template whose layer rolls over, puts the
    ///     signers of the layer on continuation pages after the part's own page, the last page of the file, with the page count
    ///     of the footers and every signer once.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_OnTheLastPartOfTheDocument_AppendsTheContinuationPagesAtTheEnd()
    {
        // Arrange / Act
        var bytes = BuildDoc(
            "printmark: 1\nmetadata:\n  title: Doc\n" + FiveSigners + "overrides:\n  page-templates:\n    sig:\n      footer: {all: {center: \"Page {page} of {pages}\"}}\n      layers:\n        - {kind: signatories, groups: [approvers], title: Approvals, " + Box(120) + "}\n"
            + "parts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, groups: [authors], template: sig, start: next}\n",
            [("a.md", "# Intro\n\nBody text.\n")],
            out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: the body, the page of the part (the author and the first approvers), then the pages of the rest
        Assert.True(pdf.PageCount >= 3);
        Assert.Contains("Ann Author", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Pat Four", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        Assert.Equal(1, Count(pdf.AllText, "Ann Author"));
        AssertEachOnceInOrder(pdf, ["Pat One", "Pat Two", "Pat Three", "Pat Four"]);
        Assert.Contains($"Page {pdf.PageCount} of {pdf.PageCount}", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that groups of different roles (authors, reviewers, and approvers) are each shown once and in order for
    ///     every cut: the height of the box runs through values that cut between the heading, the column header, the signers
    ///     and the groups, in the table layout and the stacked layout.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_MixedRoleGroups_EverySignerOnceAtEveryCut()
    {
        // Arrange
        var metadata = "  author:\n" + People("Auth", 2) + "  reviewer:\n" + People("Rev", 2) + "  approver:\n" + People("App", 3);
        string[] names = ["Auth 1", "Auth 2", "Rev 1", "Rev 2", "App 1", "App 2", "App 3"];

        // Act / Assert
        foreach (var layout in new[] { "table", "stacked" })
        {
            for (var height = 24; height <= 360; height += 8)
            {
                using var pdf = Build("{kind: signatories, layout: " + layout + ", rows: [\"{name}\", \"{role}\"], title: Sign-off, " + Box(height) + "}", metadata, out var result);
                AssertEachOnceInOrder(pdf, names);
                Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
            }
        }
    }

    /// <summary>
    ///     Proves that the continuation pages of a cover count in the page bookkeeping of the document: the destinations of
    ///     the contents and the outline, the target of a link from one file to a heading of another file, and the page count
    ///     of the footers are those of the document with the continuation page, one page later than the same document whose
    ///     signers fit the cover.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_ContinuationPages_ShiftTocBookmarksLinksAndPageCounts()
    {
        // Arrange
        var filler = string.Join("\n\n", Enumerable.Range(0, 30).Select(_ => string.Join(' ', Enumerable.Repeat("filler", 60))));
        (string, string)[] files = [("a.md", $"# Alpha\n\nSee [the beta chapter](b.md#beta).\n\n{filler}\n"), ("b.md", "# Beta\n\ntext\n")];

        static string Project(double height) =>
            "printmark: 1\nmetadata:\n  title: Doc\n" + FiveSigners + "overrides:\n  page-templates:\n    cover:\n      layers:\n        - {kind: signatories, title: Approvals, " + Box(height) + "}\n"
            + "parts:\n  - {id: cover, kind: cover}\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md, b.md], start: next}\n";

        // Act
        using var rolled = PdfReadback.Open(BuildDoc(Project(120), files, out var rolledResult));
        using var fitted = PdfReadback.Open(BuildDoc(Project(600), files, out var fittedResult));

        // Assert: the signers continue on one more page, and everything after it is one page later
        Assert.Equal(fitted.PageCount + 1, rolled.PageCount);
        static int PageOf(PdfReadback pdf, string title) => pdf.Document.Outline.Descendants().Single(item => item.Title == title).PageIndex!.Value;
        Assert.Equal(PageOf(fitted, "Beta") + 1, PageOf(rolled, "Beta"));
        Assert.Equal(PageOf(fitted, "Alpha") + 1, PageOf(rolled, "Alpha"));
        Assert.Contains("Beta", rolled.Text(PageOf(rolled, "Beta")), StringComparison.Ordinal);

        // Assert: the contents print the number of the page of the heading, which counts the continuation page
        var contents = Enumerable.Range(0, rolled.PageCount).First(i => rolled.FoldedText(i).Contains("Contents", StringComparison.Ordinal) && rolled.FoldedText(i).Contains("Alpha", StringComparison.Ordinal));
        Assert.Matches($@"Beta\W*{PageOf(rolled, "Beta") + 1}\b", rolled.FoldedText(contents));

        // Assert: the link from the first file reaches the heading of the second one
        var alphaPage = PageOf(rolled, "Alpha");
        var link = rolled.Links(alphaPage).Select(l => l.Action).OfType<PdfGoToAction>().Single();
        Assert.Equal(PageOf(rolled, "Beta"), link.Destination?.PageIndex);

        // Assert: the page count of the footers is that of the file, and every signer is on the cover and the page after it
        Assert.Contains($"of {rolled.PageCount}", rolled.Text(rolled.PageCount - 1), StringComparison.Ordinal);
        AssertEachOnceInOrder(rolled, ["Ann Author", "Pat One", "Pat Two", "Pat Three", "Pat Four"]);
        Assert.DoesNotContain(rolledResult.Diagnostics.Concat(fittedResult.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a signatories layer on a page that pass 1 does not plan for (a blank page inserted before a part that
    ///     starts on a right-hand page) cannot silently lose signers: the plan and the paint disagree, which is reported as an
    ///     error (PM0032) and fails the result.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayer_OnAnUnplannedPage_FailsClosedWithAnError()
    {
        // Arrange / Act
        _ = BuildDoc(
            "printmark: 1\nmetadata:\n  title: Doc\n" + FiveSigners + "overrides:\n  page-templates:\n    blank:\n      layers:\n        - {kind: signatories, " + Box(60) + "}\n"
            + "parts:\n  - {id: cover, kind: cover}\n  - {id: a, files: [a.md], start: recto}\n",
            [("a.md", "# Intro\n\nBody text.\n")],
            out var result);

        // Assert
        var error = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("did not settle", error.Message, StringComparison.Ordinal);
        Assert.False(result.Success);
    }

    /// <summary>
    ///     Proves that conditional groups and character styles work in the title of a layer and in its continuation titles
    ///     (the title that is made from the layer title and the marker, and a continuation title of its own), set and unset:
    ///     a group of a key that is missing leaves nothing, and no brace, bracket, or class name is printed.
    /// </summary>
    /// <param name="withRevision">Whether the metadata has the revision.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PageLayerPainter_SignatoriesLayer_TitlesWithGroupsAndSpans_AreExpanded(bool withRevision)
    {
        // Arrange
        var metadata = (withRevision ? "  docrev: B\n" : string.Empty) + FiveSigners;
        const string spans = "  styles:\n    spans:\n      label: {bold: true}\n      ph: {italic: true}\n";
        var box = "box: {of: content, left: 0, right: 0, top: 100, height: 220}";

        // Act
        using var marker = BuildCover("{kind: signatories, title: \"[Approvals]{.label}{? Rev [{docrev}]{.ph}}\", " + box + "}", metadata, out var markerResult, overrides: spans);
        using var own = BuildCover("{kind: signatories, title: Approvals, continuation-title: \"More{? for [{docrev}]{.ph}}\", " + box + "}", metadata, out var ownResult, overrides: spans);

        // Assert: the title of the layer and the title of the continuation page that is made from it, set and unset
        var rev = withRevision ? " Rev B" : string.Empty;
        Assert.Contains($"Approvals{rev} Authors", marker.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains($"Approvals{rev} (continued) Approvers (continued)", marker.FoldedText(1), StringComparison.Ordinal);

        // Assert: the continuation title of its own
        var more = withRevision ? "More for B" : "More";
        Assert.Contains($"{more} Approvers (continued)", own.FoldedText(1), StringComparison.Ordinal);
        Assert.All(new[] { marker, own }, pdf => Assert.DoesNotMatch(@"[{}\[\]]|\.label|\.ph", pdf.AllText));
        Assert.DoesNotContain(markerResult.Diagnostics.Concat(ownResult.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
    }
}
