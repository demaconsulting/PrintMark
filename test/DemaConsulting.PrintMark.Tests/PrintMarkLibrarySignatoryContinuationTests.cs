using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the signers that continue on the pages after a signatories layer (issue 90), compiled as a project
///     (a cover whose theme has a bordered, padded, bottom-anchored signatories layer, and a body) and read back from the
///     finished PDF file: the continued rows stand where the rows of the layer's own page stand, the border surrounds them,
///     the repeated title stands where the theme puts it, and a strict build is clean.
/// </summary>
public class PrintMarkLibrarySignatoryContinuationTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Compiles the project of the issue (a theme with the layer of the issue, 20 signers, a cover and a body) strictly.
    /// </summary>
    /// <param name="layerKeys">More keys of the layer, written with a leading comma, or empty.</param>
    /// <param name="signers">The number of signers.</param>
    /// <param name="result">Receives the result of the compilation.</param>
    private static byte[] Build(string layerKeys, int signers, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Release\n\nThe signers approve this release.\n");
        Write(
            scratch,
            "sign.theme.yaml",
            "printmark-theme: 1\nname: sign\nsignatories:\n  groups: [{id: people, key: people, heading: Signers}]\n  layout: stacked\n  rows: [\"{name}\", \"{signature-line:20ch}\"]\n"
            + "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: Approvals, layout: stacked, padding: [16, 16], border: {color: \"#cc0000\", width: 2}, box: {of: content, left: 30, right: 50, bottom: 0, height: auto}, continuation-title: Approvals (more)"
            + layerKeys + "}\n");
        var people = new StringBuilder();
        for (var i = 1; i <= signers; i++)
        {
            people.Append("    - {name: Person ").Append(i.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append("}\n");
        }

        Write(
            scratch,
            "printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  people:\n" + people
            + "parts: [{id: cover, kind: cover}, {id: body, files: [body.md], start: next}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves the issue as a user meets it: with 20 signers the layer continues on the pages after the cover, a strict build
    ///     is clean and the file passes the accessibility check, every signer is in the file once and in order, and the
    ///     name of every signer stands at the same left edge (the box plus its padding, 72 + 30 + 16 points) on the cover and
    ///     on every continuation page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryContinuation_BoxedLayer_SignersStandAtTheSameXOnEveryPage()
    {
        // Arrange / Act
        var bytes = Build(string.Empty, 20, out var result);

        // Assert: clean strict build
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.True(pdf.PageCount >= 3, $"{pdf.PageCount} pages");

        // Assert: every signer once, in order, at the same x on every page that has signers
        var people = Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page)).Where(line => line.Text.StartsWith("Person ", StringComparison.Ordinal)).ToList();
        Assert.Equal(Enumerable.Range(1, 20).Select(n => $"Person {n:00}"), people.Select(line => line.Text));
        Assert.All(people, line => Assert.Equal(72 + 30 + 16, line.Left, 0.5));
        Assert.Contains(Enumerable.Range(1, pdf.PageCount - 2), page => pdf.Lines(page).Any(line => line.Text.StartsWith("Person ", StringComparison.Ordinal)));

        // Assert: the title is repeated on the continuation pages
        Assert.All(Enumerable.Range(1, pdf.PageCount - 2), page => Assert.Contains(pdf.Lines(page), line => line.Text == "Approvals (more)"));
    }

    /// <summary>
    ///     Proves that the border of the layer is in the file on the cover and on every continuation page (one stroked
    ///     rectangle each, at the left edge of the box), that <c>continuation-border: none</c> leaves it on the cover only, and
    ///     that the title above the box stands at the left edge of the box.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryContinuation_BorderAndTitlePosition_AreInTheFile()
    {
        // Arrange / Act
        var bordered = Build(string.Empty, 20, out var borderedResult);
        var none = Build(", continuation-border: none", 20, out var noneResult);
        var above = Build(", continuation-title-position: above", 20, out var aboveResult);

        // Assert: no diagnostics in any of the builds
        Assert.Empty(borderedResult.Diagnostics);
        Assert.Empty(noneResult.Diagnostics);
        Assert.Empty(aboveResult.Diagnostics);

        // Assert: a box at the box's left edge (72 + 30) on every page of the layer
        using var withBorder = PdfReadback.Open(bordered);
        using var withoutBorder = PdfReadback.Open(none);
        using var titleAbove = PdfReadback.Open(above);
        static int Boxes(PdfReadback pdf, int page) => pdf.Rectangles(page).Count(r => Math.Abs(r.Left - (72 + 30)) < 1.5 && r.Width > 300);
        Assert.All(Enumerable.Range(0, withBorder.PageCount - 1), page => Assert.Equal(1, Boxes(withBorder, page)));
        Assert.Equal(1, Boxes(withoutBorder, 0));
        Assert.All(Enumerable.Range(1, withoutBorder.PageCount - 2), page => Assert.Equal(0, Boxes(withoutBorder, page)));
        Assert.Equal(0, Boxes(withBorder, withBorder.PageCount - 1));

        // Assert: the title above the box is at the left edge of the box; inside it is at the padded edge
        Assert.All(Enumerable.Range(1, titleAbove.PageCount - 2), page => Assert.Equal(72 + 30, titleAbove.Lines(page).First(line => line.Text == "Approvals (more)").Left, 0.5));
        Assert.All(Enumerable.Range(1, withBorder.PageCount - 2), page => Assert.Equal(72 + 30 + 16, withBorder.Lines(page).First(line => line.Text == "Approvals (more)").Left, 0.5));
    }

    /// <summary>
    ///     Proves the gap under the repeated title (issue 92) in a compiled file: with the title above the box the box stands
    ///     the same distance below the title on every continuation page (before the fix the second and later pages stood the
    ///     larger of the title's space after and the signer gap below it).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryContinuation_TitleAboveTheBox_StandsTheSameDistanceAboveItOnEveryPage()
    {
        // Arrange / Act
        var bytes = Build(", continuation-title-position: above", 60, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var pages = Enumerable.Range(1, pdf.PageCount - 2).ToList();
        Assert.True(pages.Count >= 3, $"{pages.Count} continuation pages");
        var gaps = pages.Select(page =>
        {
            var title = pdf.Lines(page).First(line => line.Text == "Approvals (more)");
            var box = pdf.Rectangles(page).Single(r => Math.Abs(r.Left - (72 + 30)) < 1.5 && r.Width > 300);
            return box.Top - title.Bottom;
        }).ToList();
        Assert.All(gaps, gap => Assert.Equal(gaps[0], gap, 0.05));
    }

    /// <summary>
    ///     Proves the empty rows of the signatories (issue 94) in a compiled file: in a strict build, the label of a group
    ///     without signers ends at the right edge of the label column and its text starts where the signing line of the signer
    ///     begins, one anchor is written (for the one signer, none for the empty group), and two builds give the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryEmptyRows_EmptyGroup_LinesUpWithTheSignerWithoutAnAnchor()
    {
        // Arrange / Act
        var first = BuildEmptyRows(out var result);
        var second = BuildEmptyRows(out _);

        // Assert: strict and clean, and deterministic
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the label ends in the label column, the text starts at the signing line of the signer (the label and the
        // text are one line of the file, so the glyphs are read)
        var page = Enumerable.Range(0, pdf.PageCount).Single(p => pdf.Lines(p).Any(line => line.Text.Contains("N/A: not needed", StringComparison.Ordinal)));
        var letters = pdf.Letters(page);
        var all = string.Concat(letters.Select(letter => letter.Text ?? string.Empty));
        var labelEnd = letters[all.IndexOf("Approver:", StringComparison.Ordinal) + "Approver:".Length - 1];
        var textStart = letters[all.IndexOf("N/A: not needed", StringComparison.Ordinal)];
        var rule = pdf.Rectangles(page).Single(r => r.Height < 2 && r.Width > 100);
        Assert.Equal(72 + 99, labelEnd.Bounds.Right, 0.5);
        Assert.Equal(rule.Left, textStart.Bounds.Left, 0.5);

        // Assert: one signature anchor and one date anchor, for the one signer; none for the group without signers
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(all, @"\\s\d+\\", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(all, @"\\d\d+\\", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)));
    }

    /// <summary>
    ///     Compiles a signatories part with one signer and a group without signers whose text is laid out by <c>empty-rows</c>.
    /// </summary>
    private static byte[] BuildEmptyRows(out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Release\n\nBody.\n");
        Write(
            scratch,
            "rows.theme.yaml",
            "printmark-theme: 1\nname: rows\nsignatories:\n  groups: [{id: people, key: people, heading: \"Author:\"}, {id: approvers, key: approvers, heading: \"Approver:\", empty: \"N/A: not needed\"}]\n"
            + "  layout: stacked\n  group-headings: false\n  rows: [\"{group:99pt:right}{gap:20pt}{signature-line:160pt} {date-line:60pt}\", \"{gap:119pt}{name}\"]\n"
            + "  empty-rows: [\"{group:99pt:right}{gap:20pt}{empty}\"]\n");
        Write(
            scratch,
            "printmark.yaml",
            "printmark: 1\ntheme: [rows.theme.yaml]\nmetadata:\n  title: Release Approval\n  people:\n    - {name: Person 01}\n"
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves that a wrong value of <c>continuation-title-position</c> is reported as a theme problem with the file and line
    ///     and stops a strict build.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryContinuation_InvalidTitlePosition_IsReported()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Release\n");
        Write(scratch, "bad.theme.yaml", "printmark-theme: 1\nname: bad\npage-templates:\n  cover:\n    layers:\n      - {id: sign, kind: signatories, continuation-title-position: sideways}\n");
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [bad.theme.yaml]\nparts: [{id: cover, kind: cover}, {id: body, files: [body.md]}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);

        // Assert: the theme problem has the file and line of the key and stops the project, so that it cannot be compiled
        Assert.True(project.HasErrors);
        var problem = Assert.Single(project.Diagnostics, d => d.Message.Contains("continuation-title-position", StringComparison.Ordinal));
        Assert.Equal(6, problem.Line);
        Assert.EndsWith("bad.theme.yaml", problem.Source, StringComparison.Ordinal);
        Assert.Contains("inside or above", problem.Message, StringComparison.Ordinal);
    }
}
