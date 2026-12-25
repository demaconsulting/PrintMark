using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the box of a <c>signatories</c> layer that takes the height of its signers (issue 61): it ends at its
///     <c>bottom</c>, stays in the content area or stops at its <c>max-height</c> or its <c>top</c>, continues the signers
///     that do not fit on the pages that follow (never dropping one), and other layers can follow its edges
///     (<c>bottom: {above: id}</c>, <c>top: {below: id}</c>). The theme of the issue (a title, an approvals box at the foot
///     of a cover, a Date line above it) is driven through the project loader and the compiler and read back from the PDF.
/// </summary>
public class SignatoriesLayerBoxTests
{
    private const double PageHeight = 792;

    private const string Date = "Date of approval";

    private const string Box = "left: 1.25in, right: 1.25in, bottom: 66";

    private const string DateLayer = "      - {id: date, kind: text, box: {left: 1.25in, right: 1.25in, bottom: {above: approvals, gap: 6pt}}, text: [\"" + Date + "\"]}\n";

    /// <summary>
    ///     Makes the theme of the issue: a title text layer, an approvals layer with the given box and layout, and further layers.
    /// </summary>
    private static string ThemeText(string box, string layout = "stacked", string extraLayers = "", string approvalsKeys = "") =>
        "printmark-theme: 1\nname: cover-test\npage-templates:\n"
        + "  default: {footer: {all: {center: \"Footer: page {page} of {pages}\"}}}\n"
        + "  cover:\n    inherits: default\n    footer: inherit\n    layers:\n"
        + "      - {id: title, kind: text, box: {left: 72, right: 72, top: 150, height: 60}, align: center, text: [\"{title}\"]}\n"
        + "      - {id: approvals, kind: signatories, box: {" + box + "}, title: \"Approvals:\", border: {color: \"#333333\", width: 0.75}" + approvalsKeys + "}\n"
        + extraLayers
        + "defaults: {parts: {cover: cover}}\nsignatories: {layout: " + layout + "}\n";

    /// <summary>
    ///     Makes the metadata of a document with one author and the given number of approvers.
    /// </summary>
    private static string Metadata(int approvers, bool author = true)
    {
        var text = new StringBuilder();
        if (author)
        {
            text.Append("  author: [Ada Quill]\n");
        }

        if (approvers > 0)
        {
            text.Append("  approver:\n");
            for (var i = 1; i <= approvers; i++)
            {
                text.Append(CultureInfo.InvariantCulture, $"    - Approver {i:00}\n");
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Lists the names that <see cref="Metadata"/> makes, in the order of the groups.
    /// </summary>
    private static List<string> NamesOf(int approvers, bool author = true) =>
        [.. (author ? new[] { "Ada Quill" } : []), .. Enumerable.Range(1, approvers).Select(i => $"Approver {i:00}")];

    /// <summary>
    ///     Writes the project (a cover and a body part) to a scratch folder, loads it, and compiles it.
    /// </summary>
    private static byte[] Compile(string theme, string metadata, out CompileResult result, bool strict = true, PdfALevel? level = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(scratch.Path);
        File.WriteAllText(Path.Join(scratch.Path, "body.md"), "# Body\n\nText.\n");
        File.WriteAllText(Path.Join(scratch.Path, "cover.theme.yaml"), theme);
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\n" + (strict ? "strict: true\n" : string.Empty) + "theme: [cover.theme.yaml]\nmetadata:\n  title: Demo Cover Title\n" + metadata
            + "parts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [body.md], start: next}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, PdfA = level }).Compile(project, out result);
    }

    /// <summary>
    ///     Loads (and when it loads, compiles) a project and returns every problem found, for themes that must be refused.
    /// </summary>
    private static List<Diagnostic> Problems(string theme, string metadata)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(scratch.Path);
        File.WriteAllText(Path.Join(scratch.Path, "body.md"), "# Body\n\nText.\n");
        File.WriteAllText(Path.Join(scratch.Path, "cover.theme.yaml"), theme);
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nstrict: true\ntheme: [cover.theme.yaml]\nmetadata:\n  title: Demo Cover Title\n" + metadata + "parts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [body.md], start: next}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        var all = new List<Diagnostic>(project.Diagnostics);
        if (!project.HasErrors)
        {
            new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);
            all.AddRange(result.Diagnostics);
        }

        return all;
    }

    private static PdfReadback Open(string theme, string metadata, out CompileResult result, bool strict = true) =>
        PdfReadback.Open(Compile(theme, metadata, out result, strict));

    /// <summary>
    ///     Gets the border of the approvals box on a page: the stroked rectangle as wide as the box less its line width of 0.75
    ///     (the stroke is drawn inside the box, so the rectangle is inset by half the line width on each side).
    /// </summary>
    private static (double Left, double Top, double Width, double Height) BorderOf(PdfReadback pdf, int page = 0) =>
        pdf.Rectangles(page).Single(r => Math.Abs(r.Width - 431.25) < 0.01 && r.Height > 3);

    private static double BottomOf((double Left, double Top, double Width, double Height) rectangle) => rectangle.Top + rectangle.Height;

    private static ReadLine LineStarting(PdfReadback pdf, int page, string text) =>
        pdf.Lines(page).First(l => l.Text.StartsWith(text, StringComparison.Ordinal));

    private static int Count(string text, string name) =>
        Regex.Matches(text, $@"{Regex.Escape(name)}(?!\d)", RegexOptions.None, TimeSpan.FromSeconds(5)).Count;

    private static void AssertEachOnceInOrder(PdfReadback pdf, IReadOnlyList<string> names)
    {
        var all = pdf.AllText;
        Assert.All(names, name => Assert.True(Count(all, name) == 1, $"'{name}' appears {Count(all, name)} times"));
        var order = names.Select(name => all.IndexOf(name, StringComparison.Ordinal)).ToList();
        Assert.Equal(order.Order(), order);
    }

    private static void AssertNoProblems(CompileResult result) =>
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

    // ----- the issue: 12 approvers and an author, a box at the foot of the cover, a Date line above it -----

    /// <summary>
    ///     Proves the case of the issue: the approvals box of a cover ends at its <c>bottom: 66</c> (y 726), stops below the
    ///     title, continues the signers that do not fit on a continuation page, shows all 13 names once and in order, and
    ///     the Date line sits above the box.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoriesLayerBox_IssueCover_EndsAtBottomStopsBelowTitleAndContinues()
    {
        // Arrange / Act: the top is the limit (below the title), the bottom is the anchor
        using var pdf = Open(ThemeText(Box.Replace("bottom: 66", "top: {below: title, gap: 12pt}, bottom: 66, height: auto"), extraLayers: DateLayer), Metadata(12), out var result);

        // Assert: nothing is reported (the build is strict), and the file is accessible
        AssertNoProblems(result);
        Assert.True(result.Success);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the box ends at y 726, starts below the title (150 + 60 + 12), and does not run to the content top
        var border = BorderOf(pdf);
        Assert.Equal(PageHeight - 66, BottomOf(border), 0.5);
        Assert.True(border.Top >= 222 - 0.1, $"the box starts at {border.Top}");
        Assert.True(LineStarting(pdf, 0, "Demo Cover Title").Bottom <= border.Top, "the title is above the box");

        // Assert: cover, at least one continuation page, then the body; every name once and in order
        Assert.True(pdf.PageCount >= 3);
        Assert.Contains("Approvals: (continued)", pdf.FoldedText(1), StringComparison.Ordinal);
        Assert.Contains("Body", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        AssertEachOnceInOrder(pdf, NamesOf(12));

        // Assert: the Date line is above the box, within the gap of 6 points, and the signers are inside the box
        var date = LineStarting(pdf, 0, Date);
        Assert.InRange(border.Top - date.Bottom, 0, 10);
        Assert.All(pdf.Lines(0).Where(l => l.Text.StartsWith("Approver ", StringComparison.Ordinal) || l.Text.StartsWith("Ada", StringComparison.Ordinal)), l => Assert.True(l.Top >= border.Top && l.Bottom <= BottomOf(border) + 0.1));
    }

    /// <summary>
    ///     Proves the same cover with a <c>max-height</c> instead of the top as the limit: the box ends at its bottom, is
    ///     no taller than <c>max-height</c>, and every signer is there once.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoriesLayerBox_MaxHeight_LimitsTheBoxAndContinues()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(Box + ", max-height: 300", extraLayers: DateLayer), Metadata(12), out var result);

        // Assert
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        Assert.Equal(PageHeight - 66, BottomOf(border), 0.5);
        Assert.InRange(border.Height, 100, 300.01);
        Assert.True(pdf.PageCount >= 3);
        AssertEachOnceInOrder(pdf, NamesOf(12));
    }

    /// <summary>
    ///     Proves the default limit of a box that is fixed at its bottom: with no <c>max-height</c> it grows up only to the
    ///     top of the content area (y 72) and not over the layers above it, and the rest of 40 signers continues.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_BottomAnchoredWithoutMax_GrowsOnlyToTheContentTop()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(Box), Metadata(40), out var result);

        // Assert: the bottom stays at 726, the top is at or below 72 and less than one signer from it
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        Assert.Equal(PageHeight - 66, BottomOf(border), 0.5);
        Assert.InRange(border.Top, 72 - 0.1, 72 + 80);
        Assert.True(pdf.PageCount >= 3);
        AssertEachOnceInOrder(pdf, NamesOf(40));
    }

    /// <summary>
    ///     Proves that a box that is fixed at its top and has no height stops at the bottom of the content area (y 720) and
    ///     not at the edge of the page (the signers continue on the next page), and does not run over the footer.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_TopAnchoredWithoutHeight_StopsAtTheContentBottom()
    {
        // Arrange / Act: the reference is the page, so the old limit was the page edge
        using var pdf = Open(ThemeText("left: 1.25in, right: 1.25in, top: 400"), Metadata(30), out var result);

        // Assert
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        Assert.Equal(400, border.Top, 0.5);
        Assert.True(BottomOf(border) <= PageHeight - 72 + 0.1, $"the box ends at {BottomOf(border)}");
        Assert.True(pdf.PageCount >= 3);
        AssertEachOnceInOrder(pdf, NamesOf(30));
    }

    // ----- boundaries: no signer, one signer, an exact fit, overflow onto several pages -----

    /// <summary>
    ///     Proves the boundaries of the number of signers: the box ends at its bottom for none (the empty groups), for one,
    ///     and for many, and the Date line follows the top of the box by the same distance every time.
    /// </summary>
    /// <param name="approvers">The number of approvers; there is no author when it is 0 so that no signer exists.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(13)]
    public void LayoutSubsystem_SignatoriesLayerBox_DateLayer_FollowsTheTopOfTheBox(int approvers)
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(Box, extraLayers: DateLayer), Metadata(approvers, approvers > 0), out var result);

        // Assert
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        Assert.Equal(PageHeight - 66, BottomOf(border), 0.5);
        var distance = border.Top - LineStarting(pdf, 0, Date).Bottom;
        Assert.InRange(distance, 0, 10);
        if (approvers > 0)
        {
            AssertEachOnceInOrder(pdf, NamesOf(approvers));
        }
    }

    /// <summary>
    ///     Proves that the distance between the Date line and the box is the same for every number of signers: the line
    ///     moves with the top of the box rather than staying in one place.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_DateLayer_KeepsItsDistanceWhileTheBoxGrows()
    {
        // Arrange / Act
        var distances = new List<double>();
        var tops = new List<double>();
        foreach (var approvers in new[] { 1, 3, 6 })
        {
            using var pdf = Open(ThemeText(Box, extraLayers: DateLayer), Metadata(approvers), out _);
            var border = BorderOf(pdf);
            tops.Add(border.Top);
            distances.Add(border.Top - LineStarting(pdf, 0, Date).Bottom);
        }

        // Assert: the box grows upward and the line follows
        Assert.True(tops[0] > tops[1] && tops[1] > tops[2], string.Join(", ", tops));
        Assert.All(distances, d => Assert.Equal(distances[0], d, 0.01));
    }

    /// <summary>
    ///     Proves the exact fit: the smallest <c>max-height</c> at which three signers are all on the cover (found by halving)
    ///     keeps them there and ends at the bottom, a fraction of a point less continues one on a second page, and in both
    ///     cases every signer is there once and in order, for a table and for the stacked layout.
    /// </summary>
    /// <param name="layout">The layout.</param>
    [Theory]
    [InlineData("stacked")]
    [InlineData("table")]
    public void LayoutSubsystem_SignatoriesLayerBox_ExactFit_NeverDropsASigner(string layout)
    {
        // Arrange
        var names = NamesOf(3, false);
        PdfReadback Probe(double maxHeight) => Open(ThemeText(Box + ", max-height: " + maxHeight.ToString(CultureInfo.InvariantCulture), layout), Metadata(3, false), out _);

        // Act: the smallest height at which the cover holds everything (the pages are cover and body when it does)
        double low = 20;
        double high = 600;
        while (high - low > 0.01)
        {
            var middle = (low + high) / 2;
            using var probe = Probe(middle);
            if (probe.PageCount == 2)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        using var fits = Probe(high);
        using var short1 = Probe(low);

        // Assert
        Assert.Equal(2, fits.PageCount);
        AssertEachOnceInOrder(fits, names);
        Assert.Equal(PageHeight - 66, BottomOf(BorderOf(fits)), 0.5);
        Assert.Equal(high, BorderOf(fits).Height + 0.75, 0.05);
        Assert.Equal(3, short1.PageCount);
        AssertEachOnceInOrder(short1, names);
        Assert.Equal(PageHeight - 66, BottomOf(BorderOf(short1)), 0.5);
    }

    /// <summary>
    ///     Proves that signers that fill several continuation pages are all there once and in order (60 signers in a box of
    ///     200 points), and that the box on the cover still ends at its bottom.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_ManySigners_SpreadOverSeveralContinuationPages()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(Box + ", max-height: 200"), Metadata(60), out var result);

        // Assert
        AssertNoProblems(result);
        Assert.Equal(PageHeight - 66, BottomOf(BorderOf(pdf)), 0.5);
        var continued = Enumerable.Range(1, pdf.PageCount - 2).Count(i => pdf.FoldedText(i).Contains("(continued)", StringComparison.Ordinal));
        Assert.True(continued >= 2, $"{continued} continuation pages");
        AssertEachOnceInOrder(pdf, NamesOf(60));
    }

    /// <summary>
    ///     Proves that the box can be a table as well as stacked rows: it ends at its bottom and continues in order.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_TableLayout_EndsAtBottomAndContinues()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(Box + ", max-height: 250", "table", DateLayer), Metadata(14), out var result);

        // Assert
        AssertNoProblems(result);
        Assert.Equal(PageHeight - 66, BottomOf(BorderOf(pdf)), 0.5);
        Assert.True(pdf.PageCount >= 3);
        AssertEachOnceInOrder(pdf, NamesOf(14));
    }

    // ----- min-height, height: auto, hidden targets -----

    /// <summary>
    ///     Proves that <c>min-height</c> raises a box with little in it (empty space inside the border) and ends at its bottom,
    ///     and that a <c>min-height</c> that is larger than the content area stops at the limit instead.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayerBox_MinHeight_RaisesTheBoxButNotBeyondTheLimit()
    {
        // Arrange / Act
        using var raised = Open(ThemeText(Box + ", min-height: 200"), Metadata(1, false), out var raisedResult);
        using var beyond = Open(ThemeText(Box + ", min-height: 900"), Metadata(1, false), out var beyondResult);

        // Assert
        AssertNoProblems(raisedResult);
        AssertNoProblems(beyondResult);
        Assert.Equal(200, BorderOf(raised).Height + 0.75, 0.05);
        Assert.Equal(PageHeight - 66, BottomOf(BorderOf(raised)), 0.5);
        Assert.Equal(PageHeight - 66 - 72, BorderOf(beyond).Height + 0.75, 0.05);
        Assert.Equal(PageHeight - 66, BottomOf(BorderOf(beyond)), 0.5);
    }

    /// <summary>
    ///     Proves that <c>height: auto</c> with both edges is anchored at the bottom edge, fits its signers, and does not
    ///     reach the top edge for few signers.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayerBox_HeightAutoWithBothEdges_FitsAtTheBottomEdge()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText("left: 1.25in, right: 1.25in, top: 200, bottom: 66, height: auto"), Metadata(1, false), out var result);

        // Assert
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        Assert.Equal(PageHeight - 66, BottomOf(border), 0.5);
        Assert.True(border.Top > 300, $"the box is as tall as its signer, not as tall as the space: top {border.Top}");
    }

    /// <summary>
    ///     Proves that a box with both edges and no <c>height: auto</c> stays a fixed box (the space between the edges, with
    ///     the empty space inside), as it was.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayerBox_BothEdgesWithoutAuto_IsAFixedBox()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText("left: 1.25in, right: 1.25in, top: 200, bottom: 66"), Metadata(1, false), out var result);

        // Assert
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        Assert.Equal(200, border.Top, 0.5);
        Assert.Equal(PageHeight - 66, BottomOf(border), 0.5);
    }

    /// <summary>
    ///     Proves that a layer that is hidden on the page (its <c>when</c> field is empty) is a box without height at its own
    ///     anchor edge, so a layer that is placed above it sits at that edge, and no signer is shown or added.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayerBox_HiddenTarget_IsAZeroHeightBoxAtItsAnchor()
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(Box, extraLayers: DateLayer, approvalsKeys: ", when: \"{? {nothing}}\""), Metadata(3), out var result);

        // Assert: cover and body only, no signer, and the Date line stands 6 points above y 726
        AssertNoProblems(result);
        Assert.Equal(2, pdf.PageCount);
        Assert.DoesNotContain("Approver", pdf.AllText, StringComparison.Ordinal);
        Assert.InRange(PageHeight - 66 - LineStarting(pdf, 0, Date).Bottom, 0, 10);
    }

    /// <summary>
    ///     Proves that a layer can be placed below a text layer whose text is a late field (a page count that includes the
    ///     continuation pages): the pages that the layer plans are the pages that are painted, and no signer is lost.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_BelowALateFieldText_SettlesWithoutDroppingASigner()
    {
        // Arrange: a note with the page count, and the approvals box between the note and the foot
        const string note = "      - {id: note, kind: text, box: {left: 72, right: 72, top: 230, height: 30}, text: [\"Pages {pages}\"]}\n";

        // Act
        using var pdf = Open(ThemeText("left: 1.25in, right: 1.25in, top: {below: note, gap: 4pt}, bottom: 66, height: auto", extraLayers: note), Metadata(12), out var result);

        // Assert
        AssertNoProblems(result);
        AssertEachOnceInOrder(pdf, NamesOf(12));
        Assert.Contains($"Pages {pdf.PageCount}", pdf.Text(0), StringComparison.Ordinal);
        Assert.True(BorderOf(pdf).Top >= 234 - 0.1);
    }

    // ----- a text layer that is placed below the signers, and layers placed against layers that are placed -----

    /// <summary>
    ///     Proves that a layer that is placed against a layer that is itself placed (a chain) follows both edges: a note
    ///     above the Date line, which is above the approvals box.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoriesLayerBox_ChainOfLayers_FollowsEveryEdge()
    {
        // Arrange
        const string note = "      - {id: note, kind: text, box: {left: 1.25in, right: 1.25in, bottom: {above: date, gap: 10pt}}, text: [\"Please sign\"]}\n";

        // Act
        using var pdf = Open(ThemeText(Box, extraLayers: DateLayer + note), Metadata(3), out var result);

        // Assert: approvals, then the Date line, then the note, each above the other
        AssertNoProblems(result);
        var border = BorderOf(pdf);
        var date = LineStarting(pdf, 0, Date);
        var sign = LineStarting(pdf, 0, "Please sign");
        Assert.True(date.Bottom <= border.Top + 0.1);
        Assert.True(sign.Bottom <= date.Top + 0.1);
        Assert.InRange(date.Top - sign.Bottom, 8, 16);
    }

    // ----- errors: cycles, unknown ids, self reference -----

    /// <summary>
    ///     Proves that layers that are placed against each other in a circle, a layer that is placed against itself, and
    ///     a layer that does not exist are refused with PM0012 and the line of the theme, and that the message names the layers.
    /// </summary>
    /// <param name="layers">The extra layers.</param>
    /// <param name="expected">What the message says.</param>
    [Theory]
    [InlineData("      - {id: a, kind: text, text: [A], box: {left: 72, right: 72, bottom: {above: b}}}\n      - {id: b, kind: text, text: [B], box: {left: 72, right: 72, bottom: {above: a}}}\n", "a -> b -> a")]
    [InlineData("      - {id: a, kind: text, text: [A], box: {left: 72, right: 72, bottom: {above: b}}}\n      - {id: b, kind: text, text: [B], box: {left: 72, right: 72, top: {below: c}}}\n      - {id: c, kind: text, text: [C], box: {left: 72, right: 72, top: {below: a}}}\n", "a -> b -> c -> a")]
    [InlineData("      - {id: a, kind: text, text: [A], box: {left: 72, right: 72, bottom: {above: a}}}\n", "against itself")]
    [InlineData("      - {id: a, kind: text, text: [A], box: {left: 72, right: 72, bottom: {above: ghost}}}\n", "'ghost'")]
    public void PrintMarkLibrary_SignatoriesLayerBox_BadLayerReferences_AreRefusedWithPM0012(string layers, string expected)
    {
        // Arrange / Act
        var problems = Problems(ThemeText(Box, extraLayers: layers), Metadata(2));

        // Assert
        var error = Assert.Single(problems, d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.Line);
    }

    /// <summary>
    ///     Proves that a layer that is disabled cannot be the target of an edge (it is not a layer), and that the message
    ///     says so.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoriesLayerBox_DisabledTarget_IsRefused()
    {
        // Arrange
        var layers = "      - {id: off, kind: text, enabled: false, text: [Off], box: {left: 72, right: 72, top: 100}}\n"
            + "      - {id: a, kind: text, text: [A], box: {left: 72, right: 72, bottom: {above: off}}}\n";

        // Act
        var problems = Problems(ThemeText(Box, extraLayers: layers), Metadata(2));

        // Assert
        var error = Assert.Single(problems, d => d.Code == DiagnosticCodes.ProjectFileProblem);
        Assert.Contains("'off'", error.Message, StringComparison.Ordinal);
        Assert.Contains("disabled", error.Message, StringComparison.Ordinal);
    }

    // ----- a box that cannot hold a signer never drops one silently (COV-001) -----

    /// <summary>
    ///     Proves that a box with no room for even one signer column (no width, padding as wide as the box) is an error
    ///     (PM0032) in every mode, strict or not, that names the layer and the page template, fails the result, and prints no
    ///     signer, so that no signer is left out without a report; and that the same box with no signers reports nothing.
    /// </summary>
    /// <param name="box">The box of the layer.</param>
    /// <param name="keys">More keys of the layer.</param>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData("left: 100%, right: 0, bottom: 66", "", true)]
    [InlineData("left: 100%, right: 0, bottom: 66", "", false)]
    [InlineData("left: 1.25in, right: 1.25in, bottom: 66", ", padding: 400", false)]
    [InlineData("left: 1.25in, right: 1.25in, bottom: 66", ", padding: 216", true)]
    [InlineData("left: 1.25in, width: 0, bottom: 66", "", false)]
    public void PageLayerPainter_SignatoriesLayerBox_NoRoomForASigner_IsAnErrorInEveryMode(string box, string keys, bool strict)
    {
        // Arrange / Act
        var bytes = Compile(ThemeText(box, approvalsKeys: keys), Metadata(2), out var result, strict);
        var empty = Compile(ThemeText(box, approvalsKeys: keys), string.Empty, out var emptyResult, strict);

        // Assert: one error, with the layer and the template, that fails the result; nothing is printed
        var error = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("'approvals'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'cover'", error.Message, StringComparison.Ordinal);
        Assert.Contains("no room for a signer", error.Message, StringComparison.Ordinal);
        Assert.False(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        Assert.DoesNotContain("Approver 01", pdf.AllText, StringComparison.Ordinal);

        // Assert: nothing is left out when there is nothing to show
        Assert.DoesNotContain(emptyResult.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        Assert.NotEmpty(empty);
    }

    /// <summary>
    ///     Proves that a box that is lower than one signer (a <c>max-height</c> or a height below the height of a row) keeps
    ///     none of them on its page and still shows every signer exactly once and in order, on the continuation pages that
    ///     follow, with no report: each continuation page places at least one signer, so the pages do not repeat forever.
    /// </summary>
    /// <param name="layout">The layout of the signers.</param>
    /// <param name="box">The box.</param>
    [Theory]
    [InlineData("stacked", "left: 1.25in, right: 1.25in, bottom: 66, max-height: 20")]
    [InlineData("table", "left: 1.25in, right: 1.25in, bottom: 66, max-height: 20")]
    [InlineData("stacked", "left: 1.25in, right: 1.25in, top: 300, height: 10")]
    [InlineData("table", "left: 1.25in, right: 1.25in, top: 300, height: 10")]
    public void PageLayerPainter_SignatoriesLayerBox_LowerThanOneSigner_ContinuesEverySignerOnce(string layout, string box)
    {
        // Arrange / Act
        using var pdf = Open(ThemeText(box, layout), Metadata(8), out var result);

        // Assert: strict, so nothing at all is reported; the cover keeps no signer and the continuation pages hold them all
        AssertNoProblems(result);
        Assert.True(result.Success);
        Assert.DoesNotContain("Approver", pdf.Text(0), StringComparison.Ordinal);
        Assert.True(pdf.PageCount >= 3, $"{pdf.PageCount} pages");
        AssertEachOnceInOrder(pdf, NamesOf(8));
        Assert.Contains("Body", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    // ----- layers placed against a signatories layer that a continuation page does not have (COV-002) -----

    /// <summary>
    ///     Proves that a continuation page made from the cover template (whose signatories layer is left out) places a layer
    ///     whose edge was placed against that layer as if the edge was not written, with no report: the strict compilation
    ///     succeeds, every signer is there once and in order, and the Date layer is on the cover above the box and on the
    ///     continuation pages at its own box.
    /// </summary>
    /// <param name="edge">The edge of the Date layer: it is placed above, or below, the approvals layer.</param>
    [Theory]
    [InlineData("bottom: {above: approvals, gap: 6pt}")]
    [InlineData("top: {below: approvals, gap: 6pt}")]
    public void PageLayerPainter_SignatoriesLayerBox_RelativeLayerOnAContinuationPage_FallsBackAndReportsNothing(string edge)
    {
        // Arrange: the Date layer follows the approvals layer, and the continuation pages use the cover template
        var date = "      - {id: date, kind: text, box: {left: 1.25in, right: 1.25in, " + edge + "}, text: [\"" + Date + "\"]}\n";
        var theme = ThemeText(Box + ", max-height: 100", extraLayers: date, approvalsKeys: ", continuation-template: cover");

        // Act
        using var pdf = Open(theme, Metadata(12), out var result);

        // Assert: no PM0012 and nothing else is reported, in the strict project
        AssertNoProblems(result);
        Assert.True(result.Success);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the signers rolled over, each once and in order, and the layer is on every page of the cover template
        Assert.True(pdf.PageCount >= 3);
        AssertEachOnceInOrder(pdf, NamesOf(12));
        Assert.Contains(Date, pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains(Date, pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an id that no layer of the template has is still an error when the theme is read, also for a template
    ///     that continues the signers of a layer: the fallback is only for a layer that was left out of a continuation page.
    /// </summary>
    [Fact]
    public void PageLayerPainter_SignatoriesLayerBox_UnknownIdOnACoverWithContinuation_IsStillRefused()
    {
        // Arrange
        var date = "      - {id: date, kind: text, box: {left: 1.25in, right: 1.25in, bottom: {above: ghost}}, text: [\"" + Date + "\"]}\n";

        // Act
        var problems = Problems(ThemeText(Box + ", max-height: 100", extraLayers: date, approvalsKeys: ", continuation-template: cover"), Metadata(12));

        // Assert
        var error = Assert.Single(problems, d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("'ghost'", error.Message, StringComparison.Ordinal);
    }

    // ----- output: deterministic, PDF/A, accessible -----

    /// <summary>
    ///     Proves that the cover of the issue is the same bytes in two runs, is PDF/A-3u compliant, and passes the
    ///     accessibility checker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoriesLayerBox_IssueCover_IsDeterministicPdfAAndAccessible()
    {
        // Arrange
        var theme = ThemeText(Box.Replace("bottom: 66", "top: {below: title, gap: 12pt}, bottom: 66, height: auto"), extraLayers: DateLayer);

        // Act
        var first = Compile(theme, Metadata(12), out _, level: PdfALevel.A3u);
        var second = Compile(theme, Metadata(12), out var result, level: PdfALevel.A3u);

        // Assert
        Assert.Equal(first, second);
        AssertNoProblems(result);
        using var pdf = PdfReadback.Open(first);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PrintMarkCompiler.CheckPdfA(first, true));
        AssertEachOnceInOrder(pdf, NamesOf(12));
    }
}
