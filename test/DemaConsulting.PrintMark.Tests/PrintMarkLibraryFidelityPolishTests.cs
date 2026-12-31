using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the fidelity polish features of PrintMarkLibrary: the drawn connector and the leader spacing of
///     the table of contents, the number gap of its entries, the row gap of the stacked signatories, small capitals, the
///     space kept at the top of a page, and the restated defaults of all of them. Like the tests of
///     <see cref="PrintMarkLibraryTextFidelityTests"/> they use only the public API (a project that is written to a scratch
///     folder) and read the resulting PDF file back with the PDF library, without knowing the stages.
/// </summary>
public class PrintMarkLibraryFidelityPolishTests
{
    /// <summary>
    ///     The right edge of the content of a US Letter page with the default margins.
    /// </summary>
    private const double RightEdge = 540;

    /// <summary>
    ///     The headings of the document of the contents tests: three levels, the second one twice.
    /// </summary>
    private const string Chapters = "# Alpha Grove\n\nText.\n\n## Beta Row\n\nText.\n\n## Gamma Row\n\nText.\n\n### Delta Pier\n\nText.\n";

    /// <summary>
    ///     The project of the contents tests: a contents part that lists <c>a.md</c>, which starts on the next page.
    /// </summary>
    private const string ContentsProject = "printmark: 1\ntheme: [theme.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n";

    /// <summary>
    ///     The options that keep the streams of the file readable, so that a test can look at the drawing operators.
    /// </summary>
    private static CompileOptions Uncompressed => new() { CompressStreams = false };

    /// <summary>
    ///     Writes a text file below a scratch folder, creating its folders.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path relative to the folder.</param>
    /// <param name="text">The content.</param>
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Writes a project file to a scratch folder, compiles it, and opens the result.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="yaml">The text of the project file <c>printmark.yaml</c>.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Build(ScratchDirectory scratch, string yaml, out CompileResult result)
    {
        Write(scratch, "printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler(Uncompressed).Compile(loaded, out result));
    }

    /// <summary>
    ///     Compiles a project of <c>a.md</c> with the theme <c>theme.yaml</c> of a scratch folder, and asserts that nothing above
    ///     information is reported.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="project">The text of the project file.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(ScratchDirectory scratch, string project)
    {
        var pdf = Build(scratch, project, out var result);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        return pdf;
    }

    /// <summary>
    ///     Compiles the contents project with a theme that is written to a scratch folder.
    /// </summary>
    /// <param name="document">The Markdown text of <c>a.md</c>.</param>
    /// <param name="theme">The text of the theme after its first line.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Contents(string document, string theme)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", document);
        Write(scratch, "theme.yaml", "printmark-theme: 1\n" + theme);
        return Compile(scratch, ContentsProject);
    }

    /// <summary>
    ///     Gets the glyphs of a page as one text, with the start of every glyph in it.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <returns>The text and the start index of each glyph.</returns>
    private static (string Text, List<int> Starts) GlyphText(PdfReadback pdf, int page)
    {
        var all = new System.Text.StringBuilder();
        var starts = new List<int>();
        foreach (var letter in pdf.Letters(page))
        {
            starts.Add(all.Length);
            all.Append(letter.Text ?? string.Empty);
        }

        return (all.ToString(), starts);
    }

    /// <summary>
    ///     Finds the first glyph of a text on a page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur on the page.</param>
    /// <returns>The glyph that starts the text.</returns>
    private static PdfLetter LetterOf(PdfReadback pdf, int page, string text)
    {
        var (all, starts) = GlyphText(pdf, page);
        var index = all.IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        return pdf.Letters(page)[starts.FindLastIndex(start => start <= index)];
    }

    /// <summary>
    ///     Finds the glyphs of the first occurrence of a text on a page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur on the page.</param>
    /// <returns>The glyphs that make the text.</returns>
    private static List<PdfLetter> LettersOf(PdfReadback pdf, int page, string text)
    {
        var (all, starts) = GlyphText(pdf, page);
        var index = all.IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        return [.. pdf.Letters(page).Where((_, i) => starts[i] >= index && starts[i] < index + text.Length)];
    }

    /// <summary>
    ///     Gets the distance of the baseline of a glyph from the top of its page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="letter">The glyph.</param>
    /// <returns>The distance in points.</returns>
    private static double BaselineOf(PdfReadback pdf, int page, PdfLetter letter) => pdf.Document.Pages[page].MediaBox.Height - letter.Origin.Y;

    /// <summary>
    ///     Measures a text of spaces, periods, and digits in the regular face of the default font family from fixed
    ///     advance widths, so that the expectation does not use the measurement of the library.
    /// </summary>
    /// <remarks>
    ///     The advance widths are those of Liberation Sans in thousandths of an em, as a PDF file records them for the
    ///     font: the space and the period 278 and every digit 556. They are the same as the widths of Helvetica and Arial,
    ///     with which Liberation Sans is metric-compatible, and the tests that use them put only these characters in the
    ///     texts that they measure.
    /// </remarks>
    /// <param name="text">The text of spaces, periods, and digits.</param>
    /// <param name="size">The font size.</param>
    /// <returns>The width in points.</returns>
    private static double Measure(string text, double size) => text.Sum(Advance) * size / 1000;

    /// <summary>
    ///     Gets the advance width of a space, period, or digit in the regular face of the default font family.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>The advance width in thousandths of an em.</returns>
    private static int Advance(char character) =>
        character switch
        {
            ' ' or '.' => 278,
            >= '0' and <= '9' => 556,
            _ => throw new ArgumentOutOfRangeException(nameof(character), character, "Only spaces, periods, and digits have a fixed width here.")
        };

    /// <summary>
    ///     Asserts the sizes of the glyphs of a text that is drawn in small capitals: a lower case letter of the original text
    ///     is drawn as a capital of the small size, everything else at the full size.
    /// </summary>
    /// <param name="letters">The glyphs of the text, one for each character of the original text.</param>
    /// <param name="original">The text as written.</param>
    /// <param name="full">The full size.</param>
    /// <param name="small">The size of the capitals that stand for lower case letters.</param>
    private static void AssertSmallCapsSizes(List<PdfLetter> letters, string original, double full, double small)
    {
        Assert.Equal(original.Length, letters.Count);
        for (var i = 0; i < original.Length; i++)
        {
            Assert.Equal(char.IsLower(original[i]) ? small : full, letters[i].FontSize, 0.001);
            Assert.Equal(original[i].ToString().ToUpperInvariant(), letters[i].Text);
        }
    }

    /// <summary>
    ///     Proves that a drawn connector shows as two hairline rectangles for every entry of a connected level (a vertical stem
    ///     of the stated width that runs from the entry above to a horizontal tick of the stated length (or on to the next entry of
    ///     its level), at the left edge of the
    ///     entry and 0.26 em above its baseline), starts the title after the stated length, draws none for the other levels,
    ///     and writes no glyph.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TocConnectorLine_Contents_DrawHairlinesAndNoGlyph()
    {
        // Arrange / Act
        using var pdf = Contents(Chapters, "navigation: {toc: {connector: {style: line, width: 1pt, length: 10pt, levels: [2]}}}\n");

        // Assert: one tick (length 10, width 1) at the left edge of the second level (the margin and the indent 14) for each of its entries
        var rectangles = pdf.Rectangles(0);
        var ticks = rectangles.Where(r => Math.Abs(r.Width - 10) < 0.01 && Math.Abs(r.Height - 1) < 0.01).OrderBy(r => r.Top).ToList();
        var stems = rectangles.Where(r => Math.Abs(r.Width - 1) < 0.01 && r.Height > 1.5).OrderBy(r => r.Top).ToList();
        Assert.Equal(2, ticks.Count);
        Assert.Equal(2, stems.Count);
        Assert.All(ticks, tick => Assert.Equal(72 + 14, tick.Left, 0.01));
        Assert.All(stems, stem => Assert.Equal(72 + 14, stem.Left, 0.01));

        // Assert: the tick is 0.26 em above the baseline of its entry, the stem of the last entry of the level ends at the lower edge of
        // the tick, and the stem of the first runs on to the stem of the second, so that the line is continuous
        var beta = LetterOf(pdf, 0, "Beta Row");
        var gamma = LetterOf(pdf, 0, "Gamma Row");
        Assert.Equal(BaselineOf(pdf, 0, beta) - (0.26 * beta.FontSize), ticks[0].Top + 0.5, 0.05);
        Assert.Equal(BaselineOf(pdf, 0, gamma) - (0.26 * gamma.FontSize), ticks[1].Top + 0.5, 0.05);
        Assert.True(stems[0].Top + stems[0].Height > ticks[0].Top + ticks[0].Height + 1);
        Assert.Equal(stems[1].Top, stems[0].Top + stems[0].Height, 0.01);
        Assert.Equal(ticks[1].Top + ticks[1].Height, stems[1].Top + stems[1].Height, 0.01);

        // Assert: the stem starts above its entry, at the end of the entry above it (it bridges the space between them)
        var lines = pdf.Lines(0);
        var alpha = lines.First(line => line.Text.StartsWith("Alpha Grove", StringComparison.Ordinal));
        var betaLine = lines.First(line => line.Text.Contains("Beta Row", StringComparison.Ordinal));
        var gammaLine = lines.First(line => line.Text.Contains("Gamma Row", StringComparison.Ordinal));
        Assert.InRange(stems[0].Top, alpha.Bottom - 0.01, betaLine.Top);
        Assert.InRange(stems[1].Top, betaLine.Bottom - 0.01, gammaLine.Top);

        // Assert: the title of a connected entry starts after the length (the other levels have no corner and keep their indent)
        Assert.Equal(72 + 14 + 10, beta.Origin.X, 0.05);
        Assert.Equal(72 + 14 + 10, gamma.Origin.X, 0.05);
        Assert.Equal(72 + 28, LetterOf(pdf, 0, "Delta Pier").Origin.X, 0.05);
        Assert.Equal(72, LetterOf(pdf, 0, "Alpha Grove").Origin.X, 0.05);

        // Assert: no glyph stands for the corner, and the entries read as before
        Assert.DoesNotContain('└', pdf.AllText);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a leader with a spacing of 0 draws its dots against one another (one dot advance apart) and a leader with
    ///     a spacing of 6 points draws them 6 points apart, that the last dot of every entry ends one page gap before the
    ///     widest page label, and that the page labels still end at the right edge.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TocLeaderSpacing_Contents_DrawsTheDotsAtTheStatedPitchEndingTogether()
    {
        // Arrange / Act
        using var tight = Contents(Chapters, "navigation: {toc: {leader: {glyph: \".\", spacing: 0}}}\n");
        using var wide = Contents(Chapters, "navigation: {toc: {leader: {glyph: \".\", spacing: 6pt}}}\n");
        using var plain = Contents(Chapters, string.Empty);

        // Assert: the dots of every entry are one advance apart and end a page gap (6) before the widest label (one digit), in every file
        var size = LetterOf(tight, 0, "Beta Row").FontSize;
        var advance = Measure(".", size);
        var labelWidth = Measure("2", size);
        foreach (var (pdf, pitch) in new[] { (tight, advance), (wide, 6.0) })
        {
            var rows = pdf.Letters(0).Where(letter => letter.Text == ".").GroupBy(letter => Math.Round(letter.Origin.Y, 1)).ToList();
            Assert.Equal(4, rows.Count);
            foreach (var row in rows)
            {
                var dots = row.OrderBy(letter => letter.Origin.X).ToList();
                Assert.True(dots.Count > 20);
                for (var i = 1; i < dots.Count; i++)
                {
                    Assert.Equal(pitch, dots[i].Origin.X - dots[i - 1].Origin.X, 0.02);
                }

                Assert.Equal(RightEdge - labelWidth - 6, dots[^1].Origin.X + pitch, 0.02);
            }
        }

        // Assert: the tight leader holds more dots than the "dot and space" leader of a theme without the key, and the labels are at the edge
        Assert.True(tight.Letters(0).Count(letter => letter.Text == ".") > 1.5 * plain.Letters(0).Count(letter => letter.Text == "."));
        Assert.All(new[] { tight, wide }, pdf => Assert.All(pdf.Lines(0).Where(line => line.Text.Contains("Row", StringComparison.Ordinal)), line => Assert.Equal(RightEdge, line.Right, 0.8)));
    }

    /// <summary>
    ///     Proves that a number gap below the old floor of the contents (the widest number and 0.6 em) starts the title of every
    ///     entry of a level one space after the widest number of the level, closer than a contents without a gap does.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TocNumberGap_BelowTheOldFloor_StartsTheTitleOneSpaceAfterTheWidestNumber()
    {
        // Arrange
        var sections = string.Concat(Enumerable.Range(1, 10).Select(i => $"## Sec{i} title\n\nText.\n\n"));
        var document = "# Alpha Grove\n\nText.\n\n" + sections;
        const string numbered = "heading-numbers: {enabled: true}\n";

        // Act
        using var gapped = Contents(document, numbered + "navigation: {toc: {number-gap: 0}}\n");
        using var plain = Contents(document, numbered);

        // Assert: the titles of the second level (numbers 1.1 to 1.10) start one space after the widest number, in one column
        var size = LetterOf(gapped, 0, "Sec1 title").FontSize;
        var widest = LetterOf(gapped, 0, "1.10").Origin.X + Measure("1.10", size);
        var space = Measure(" ", size);
        foreach (var title in new[] { "Sec1 title", "Sec2 title", "Sec10 title" })
        {
            Assert.Equal(widest + space, LetterOf(gapped, 0, title).Origin.X, 0.02);
        }

        // Assert: the first level (the number 1) starts its title one space after its own widest number
        Assert.Equal(72 + Measure("1", size) + space, LetterOf(gapped, 0, "Alpha Grove").Origin.X, 0.02);

        // Assert: without the key the column keeps 0.6 em after the widest number, which is wider than a space
        Assert.Equal(widest + (0.6 * size), LetterOf(plain, 0, "Sec1 title").Origin.X, 0.02);
        Assert.Empty(gapped.AccessibilityIssues);
    }

    /// <summary>
    ///     Compiles a signatories part with two signers, the second without a role, with a theme of the stacked layout.
    /// </summary>
    /// <param name="rowGap">The text of the row gap key, or an empty text for none.</param>
    /// <returns>The file, whose last page is the signatories page.</returns>
    private static PdfReadback Signers(string rowGap)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(
            scratch,
            "theme.yaml",
            "printmark-theme: 1\nsignatories:\n  layout: stacked\n  groups: [{id: approvers, key: approver, heading: Approvers}]\n  rows: [\"{name}\", \"{role}\", \"{company}\"]\n  signer-gap: 20\n" + rowGap);
        const string project = "printmark: 1\ntheme: [theme.yaml]\nmetadata:\n  title: Guide\n  approver:\n    - {name: Pat Approver, role: Chair, company: Acme}\n    - {name: Sam Second, company: Beta}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n";
        return Compile(scratch, project);
    }

    /// <summary>
    ///     Proves that the row gap of the stacked signatories opens the rows of a signer by the stated distance (the rows
    ///     after the first one only, and a row that is left out adds none), and leaves the distance between two signers alone.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedRowGap_Signers_OpenTheRowsByTheGap()
    {
        // Arrange / Act
        using var plain = Signers(string.Empty);
        using var gapped = Signers("  row-gap: 12\n");

        // Assert: within the first signer the rows are the gap further apart than without it
        var page = plain.PageCount - 1;
        double Pitch(PdfReadback pdf, string from, string to) => BaselineOf(pdf, page, LetterOf(pdf, page, to)) - BaselineOf(pdf, page, LetterOf(pdf, page, from));
        Assert.Equal(Pitch(plain, "Pat Approver", "Chair") + 12, Pitch(gapped, "Pat Approver", "Chair"), 0.02);
        Assert.Equal(Pitch(plain, "Chair", "Acme") + 12, Pitch(gapped, "Chair", "Acme"), 0.02);

        // Assert: the second signer has no role, so its company follows its name by one gap and not two
        Assert.Equal(Pitch(plain, "Sam Second", "Beta") + 12, Pitch(gapped, "Sam Second", "Beta"), 0.02);

        // Assert: the distance from the last row of a signer to the first row of the next one is the same
        Assert.Equal(Pitch(plain, "Acme", "Sam Second"), Pitch(gapped, "Acme", "Sam Second"), 0.02);
        Assert.Equal(plain.FoldedText(page), gapped.FoldedText(page));
        Assert.Empty(gapped.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that small capitals draw the lower case letters of a style as capitals at 80% of the size (and at the stated
    ///     size of a style that states one, and of a character style), leave capitals, digits, and punctuation at full size, and
    ///     keep the words of the text (as capitals) in the extracted text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SmallCaps_Styles_DrawCapitalsAtTheStatedSize()
    {
        // Arrange
        const string document = "## Harbor Lights\n\nBeacon keepers log 12 lamps. The [lens ring]{.term} stays clean.\n";
        const string theme = "styles:\n  body: {size: 10, font-variant: small-caps, small-caps-size: 70%}\n  h2: {size: 14, font-variant: small-caps}\n  spans:\n    term: {font-variant: small-caps, small-caps-size: 0.6em}\n";

        // Act
        using var pdf = Contents(document, theme);

        // Assert: the heading draws its capitals at 14 and the letters that were lower case at 80% of it
        var contents = pdf.PageCount - 1;
        AssertSmallCapsSizes(LettersOf(pdf, contents, "HARBOR LIGHTS"), "Harbor Lights", 14, 14 * 0.8);

        // Assert: the body draws the capitals, the digits, and the punctuation at 10 and the letters that were lower case at 70%
        AssertSmallCapsSizes(LettersOf(pdf, contents, "BEACON KEEPERS LOG 12 LAMPS."), "Beacon keepers log 12 lamps.", 10, 7);

        // Assert: the character style draws its letters at 60% of the size around it, and the text after it at the size of the body
        AssertSmallCapsSizes(LettersOf(pdf, contents, "LENS RING"), "lens ring", 10, 6);
        AssertSmallCapsSizes(LettersOf(pdf, contents, "STAYS CLEAN."), "stays clean.", 10, 7);

        // Assert: the extracted text has the capitals, and the file passes the accessibility check
        Assert.Contains("HARBOR LIGHTS", pdf.FoldedText(contents), StringComparison.Ordinal);
        Assert.Contains("BEACON KEEPERS LOG 12 LAMPS. THE LENS RING STAYS CLEAN.", pdf.FoldedText(contents), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a long paragraph in small capitals wraps at the margin whether it is justified or not: no line ends right
    ///     of the content edge, and the lines of the justified paragraph (all but the last) end at it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkLibrary_SmallCapsWrapping_Paragraph_NeverExceedsTheMargin(bool justify)
    {
        // Arrange
        var words = string.Join(' ', Enumerable.Range(0, 70).Select(i => new[] { "lantern", "Quay", "tides", "warden", "signal", "mooring" }[i % 6]));
        var theme = $"typography: {{justify: {(justify ? "true" : "false")}}}\nstyles:\n  body: {{size: 10.5, font-variant: small-caps}}\n";

        // Act
        using var pdf = Contents(words + ".\n", theme);

        // Assert: several lines, none of them over the right margin, and the justified ones flush with it
        var lines = pdf.Lines(pdf.PageCount - 1).Where(line => line.Top > 60 && line.Bottom < 700).ToList();
        Assert.True(lines.Count >= 4);
        Assert.All(lines, line => Assert.True(line.Right <= RightEdge + 0.05, $"'{line.Text}' ends at {line.Right}"));
        Assert.All(lines, line => Assert.True(line.Left >= 72 - 0.05));
        if (justify)
        {
            Assert.All(lines.SkipLast(1), line => Assert.Equal(RightEdge, line.Right, 0.6));
        }
        else
        {
            Assert.All(lines.SkipLast(1), line => Assert.InRange(line.Right, RightEdge - 80, RightEdge));
        }

        // Assert: all the words are there, as capitals
        Assert.Contains("LANTERN QUAY TIDES WARDEN SIGNAL MOORING", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Compiles a document of two parts, the second of which starts on the next page, with the space before the headings
    ///     kept at the top of a page or not.
    /// </summary>
    /// <param name="keep">The text of the key of the style of the headings, or an empty text for none.</param>
    /// <returns>The file.</returns>
    private static PdfReadback Parts(string keep)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha Grove\n\nText of the first chapter.\n\n# Second Chapter\n\nMore text.\n");
        Write(scratch, "b.md", "# Beta Row\n\nText of the next part.\n");
        Write(scratch, "theme.yaml", "printmark-theme: 1\nstyles:\n  h1: {space-before: 50, space-after: 8" + keep + "}\n");
        return Compile(scratch, "printmark: 1\ntheme: [theme.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: b, files: [b.md], start: next}\n");
    }

    /// <summary>
    ///     Proves that the space before a heading stays above it at the top of a page when its style asks for it (the first
    ///     heading of a part, and a part that starts on the next page), that a heading in the middle of a page is placed as
    ///     before, and that without the key the space is dropped at the top of a page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_KeepSpaceAtTop_Headings_KeepTheirSpaceAtTheTopOfAPage()
    {
        // Arrange / Act
        using var plain = Parts(string.Empty);
        using var kept = Parts(", keep-space-at-top: true");

        // Assert: both parts start a page, and the kept space is the whole of the space before (50) on each of them
        Assert.Equal(2, plain.PageCount);
        Assert.Equal(2, kept.PageCount);
        foreach (var page in new[] { 0, 1 })
        {
            var title = page == 0 ? "Alpha Grove" : "Beta Row";
            Assert.Equal(50, BaselineOf(kept, page, LetterOf(kept, page, title)) - BaselineOf(plain, page, LetterOf(plain, page, title)), 0.02);
        }

        // Assert: the text below the heading moves with it, and the distance between a paragraph and the next heading does not change
        static double Distance(PdfReadback pdf) => BaselineOf(pdf, 0, LetterOf(pdf, 0, "Second Chapter")) - BaselineOf(pdf, 0, LetterOf(pdf, 0, "Text of the first"));
        Assert.Equal(50, BaselineOf(kept, 0, LetterOf(kept, 0, "Text of the first")) - BaselineOf(plain, 0, LetterOf(plain, 0, "Text of the first")), 0.02);
        Assert.Equal(Distance(plain), Distance(kept), 0.02);
        Assert.Equal(plain.FoldedAllText, kept.FoldedAllText);
        Assert.Empty(kept.AccessibilityIssues);
    }

    /// <summary>
    ///     A document with every element that the fidelity polish keys act on: a cover-less contents of three levels, headings,
    ///     a paragraph with a character style, a table, and the stacked signers.
    /// </summary>
    private const string FullDocument = "# Alpha Grove\n\nOrchard rows with a [pear tree]{.term} here.\n\n## Beta Row\n\nMore text.\n\n### Gamma Pier\n\nDeep text.\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\nTable: Sizes\n";

    /// <summary>
    ///     The project of the tests of the restated defaults: contents, body, and stacked signatories.
    /// </summary>
    private const string FullProject = "printmark: 1\ntheme: [base.yaml, theme.yaml]\nmetadata:\n  title: Guide\n  approver:\n    - {name: Pat Approver, role: Chair, company: Acme}\n    - {name: Sam Second, company: Beta}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n  - {id: sign, kind: signatories, start: next}\n";

    /// <summary>
    ///     The theme keys that every test of the restated defaults has in common.
    /// </summary>
    private const string FullBase = "heading-numbers: {enabled: true}\n";

    /// <summary>
    ///     The keys of the stacked signatories that every test of the restated defaults has in common.
    /// </summary>
    private const string StackedKeys = "layout: stacked, groups: [{id: approvers, key: approver, heading: Approvers}], rows: [\"{name}\", \"{role}\", \"{company}\"]";

    /// <summary>
    ///     Compiles the full document with a theme, and returns the file.
    /// </summary>
    /// <param name="theme">The theme after its first line.</param>
    /// <param name="signatories">The keys of the signatories after the common ones (the text starts with a comma), or none.</param>
    /// <returns>The file.</returns>
    private static PdfReadback Full(string theme, string signatories = "")
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", FullDocument);
        Write(scratch, "base.yaml", "printmark-theme: 1\nstyles:\n  spans:\n    term: {bold: true}\n");
        Write(scratch, "theme.yaml", "printmark-theme: 1\n" + FullBase + "signatories: {" + StackedKeys + signatories + "}\n" + theme);
        return Compile(scratch, FullProject);
    }

    /// <summary>
    ///     Proves that a theme that states the connector of the contents with the style glyph (and the glyph that it always had)
    ///     produces the same file, byte for byte, as a theme that states the glyph only.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TocConnectorLine_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange / Act
        using var none = Full("navigation: {toc: {connector: {glyph: \"└\", color: $rule, levels: [2, 3]}}}\npalette: {rule: \"#336699\"}\n");
        using var restated = Full("navigation: {toc: {connector: {style: glyph, glyph: \"└\", color: $rule, levels: [2, 3]}}}\npalette: {rule: \"#336699\"}\n");

        // Assert
        Assert.Contains('└', none.Text(0));
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states the leader of the contents as the character it always had (as a scalar and as a map
    ///     without a spacing) produces the same file, byte for byte, as a theme that states none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TocLeaderSpacing_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange / Act
        using var none = Full(string.Empty);
        using var scalar = Full("navigation: {toc: {leader: \".\"}}\n");
        using var map = Full("navigation: {toc: {leader: {glyph: \".\"}}}\n");

        // Assert
        Assert.Equal(none.Bytes, scalar.Bytes);
        Assert.Equal(none.Bytes, map.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states a row gap of 0 for the stacked signatories produces the same file, byte for byte, as a
    ///     theme that states none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedRowGap_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange / Act
        using var none = Full(string.Empty);
        using var restated = Full(string.Empty, ", row-gap: 0");

        // Assert
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states the normal variant and the default size of small capitals (on the styles that take
    ///     them, and on a character style) produces the same file, byte for byte, as a theme that states none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SmallCaps_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        const string spans = "styles:\n  spans:\n    term: {bold: true}\n";
        const string restated = "styles:\n  body: {font-variant: normal, small-caps-size: 80%}\n  h1: {font-variant: normal}\n  h2: {small-caps-size: 0.8em}\n  toc-title: {font-variant: normal}\n  toc-2: {font-variant: normal, small-caps-size: 80%}\n  table: {font-variant: normal}\n  caption: {font-variant: normal}\n  furn: {font-variant: normal, small-caps-size: 80%}\n  spans:\n    term: {bold: true, font-variant: normal, small-caps-size: 80%}\n";

        // Act
        using var none = Full(spans);
        using var stated = Full(restated);

        // Assert
        Assert.Equal(none.Bytes, stated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states <c>keep-space-at-top: false</c> on the styles that take it produces the same file,
    ///     byte for byte, as a theme that states none, also when the styles have a space before.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_KeepSpaceAtTop_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        const string none = "styles:\n  h1: {space-before: 30}\n  toc-title: {space-before: 30}\n";
        const string restated = "styles:\n  body: {keep-space-at-top: false}\n  h1: {space-before: 30, keep-space-at-top: false}\n  h2: {keep-space-at-top: false}\n  toc-title: {space-before: 30, keep-space-at-top: false}\n";

        // Act
        using var plain = Full(none);
        using var stated = Full(restated);

        // Assert
        Assert.Equal(plain.Bytes, stated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states all the defaults of the fidelity polish keys at once (the connector style, the
    ///     leader, the row gap, the small capitals, and the kept space) produces the same file, byte for byte, as a theme that
    ///     states none of them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FidelityPolish_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        const string none = "navigation: {toc: {connector: {glyph: \"└\", levels: [2, 3]}}}\nstyles:\n  h1: {space-before: 24}\n  spans:\n    term: {bold: true}\n";
        const string restated =
            "navigation: {toc: {leader: {glyph: \".\"}, connector: {style: glyph, glyph: \"└\", levels: [2, 3]}}}\n"
            + "styles:\n  body: {font-variant: normal, small-caps-size: 80%, keep-space-at-top: false}\n  h1: {space-before: 24, font-variant: normal, keep-space-at-top: false}\n"
            + "  toc-title: {font-variant: normal, keep-space-at-top: false}\n  spans:\n    term: {bold: true, font-variant: normal}\n";

        // Act
        using var plain = Full(none);
        using var stated = Full(restated, ", row-gap: 0");

        // Assert
        Assert.Equal(plain.Bytes, stated.Bytes);
    }

    /// <summary>
    ///     Proves that a wrong value of a new key is an error of the project with the code PM0012 and the file and line of the
    ///     value (so that the project cannot be compiled), that a key that a style does not take is a warning with PM0013, and
    ///     that the theme with the values corrected compiles.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FidelityPolish_WrongValues_AreReportedWithFileAndLine()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(
            scratch,
            "bad.yaml",
            """
            printmark-theme: 1
            navigation:
              toc:
                connector: {style: curve, glyph: "└"}
                leader: {glyph: ".", spacing: 3em}
            signatories:
              row-gap: 300
            styles:
              body: {font-variant: tiny-caps}
              h1: {small-caps-size: 40%}
              h2: {keep-space-at-top: maybe}
              code: {font-variant: small-caps}
              caption: {keep-space-at-top: true}
            """);
        Write(scratch, "good.yaml", "printmark-theme: 1\nnavigation: {toc: {connector: {style: line}, leader: {spacing: 3pt}}}\nsignatories: {row-gap: 8}\nstyles:\n  body: {font-variant: small-caps}\n  h1: {small-caps-size: 90%, keep-space-at-top: true}\n");
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";
        Write(scratch, "printmark.yaml", project.Replace("THEME", "bad.yaml", StringComparison.Ordinal));
        Write(scratch, "good-project.yaml", project.Replace("THEME", "good.yaml", StringComparison.Ordinal));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var bad = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert: six wrong values, each an error PM0012 of the theme file at the line of the value
        Assert.True(bad.HasErrors);
        var errors = bad.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).OrderBy(d => d.Line).ToList();
        Assert.Equal([4, 5, 7, 9, 10, 11], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.EndsWith("bad.yaml", error.Source, StringComparison.Ordinal));
        Assert.Contains("style", errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("spacing", errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("row-gap", errors[2].Message, StringComparison.Ordinal);
        Assert.Contains("font-variant", errors[3].Message, StringComparison.Ordinal);
        Assert.Contains("small-caps-size", errors[4].Message, StringComparison.Ordinal);
        Assert.Contains("keep-space-at-top", errors[5].Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => new PrintMarkCompiler().Compile(bad, out _));

        // Assert: a key that a style does not take is a warning PM0013 with its line
        var unknown = bad.Diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).OrderBy(d => d.Line).ToList();
        Assert.Equal([12, 13], unknown.Select(warning => warning.Line ?? 0));
        Assert.All(unknown, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));

        // Assert: the same keys with valid values compile without a finding
        var good = PrintMarkProject.Load(scope, "good-project.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(good.HasErrors, string.Join("; ", good.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler().Compile(good, out var result);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("BODY.", pdf.Text(0), StringComparison.Ordinal);
    }
}
