using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the text fidelity features of PrintMarkLibrary: letter spacing, the gap between a number and
///     its title, inline code and list typography, the content gap of the rules, character styles, the stacked layout of the
///     signatories, and the restated defaults of all of them. Like the tests of <see cref="PrintMarkLibraryFeatureTests"/> they
///     use only the public API (a project that is written to a scratch folder) and read the resulting PDF file back with the
///     PDF library, without knowing the stages.
/// </summary>
public class PrintMarkLibraryTextFidelityTests
{
    /// <summary>
    ///     The project that compiles <c>a.md</c> with the theme <c>THEME</c> (replace it with the file name of the theme).
    /// </summary>
    private const string OneFile = "printmark: 1\nfiles: [a.md]\ntheme: [THEME]\nmetadata: {title: Guide}\n";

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
    ///     Compiles <c>a.md</c> with a theme file of the scratch folder, and asserts that nothing above information is reported.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="theme">The file name of the theme.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback WithTheme(ScratchDirectory scratch, string theme)
    {
        var pdf = Build(scratch, OneFile.Replace("THEME", theme, StringComparison.Ordinal), out var result);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        return pdf;
    }

    /// <summary>
    ///     Gets the glyphs of a page as one text, with the start of every glyph in it.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <returns>The text and the start index of each glyph.</returns>
    private static (string Text, List<int> Starts) GlyphText(PdfReadback pdf, int page)
    {
        var all = new StringBuilder();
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
    ///     Finds the horizontal extent of a text on a page by looking for it in the glyphs of the page, in content order.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find; it must occur on the page.</param>
    /// <returns>The left edge of its first glyph and the right edge of its last glyph.</returns>
    private static (double Left, double Right) Extent(PdfReadback pdf, int page, string text)
    {
        var (all, starts) = GlyphText(pdf, page);
        var index = all.IndexOf(text, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the page has the text '{text}'");
        var letters = pdf.Letters(page);
        var first = starts.FindLastIndex(start => start <= index);
        var last = starts.FindLastIndex(start => start < index + text.Length);
        return (letters[first].Bounds.Left, letters[last].Bounds.Right);
    }

    /// <summary>
    ///     Gets the width of a text on a page from its first glyph to its last.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="text">The text to find.</param>
    /// <returns>The width in points.</returns>
    private static double WidthOf(PdfReadback pdf, int page, string text)
    {
        var (left, right) = Extent(pdf, page, text);
        return right - left;
    }

    /// <summary>
    ///     Gives the fill color of a glyph as <c>#RRGGBB</c>.
    /// </summary>
    /// <param name="letter">The glyph.</param>
    /// <returns>The color.</returns>
    private static string ColorOf(PdfLetter letter)
    {
        var values = letter.FillColor.GetValues();
        return values.Length >= 3
            ? "#" + string.Concat(values.Take(3).Select(v => ((int)Math.Round(v * 255)).ToString("X2", CultureInfo.InvariantCulture)))
            : "#" + string.Concat(Enumerable.Repeat(((int)Math.Round(values[0] * 255)).ToString("X2", CultureInfo.InvariantCulture), 3));
    }

    /// <summary>
    ///     Gets the text of all pages without the leader dots of the table of contents, whose number depends on the width of
    ///     the entry.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The folded text.</returns>
    private static string WithoutLeaders(PdfReadback pdf) =>
        PdfReadback.Fold(Regex.Replace(pdf.FoldedAllText, @"(?: \.)+", " ", RegexOptions.None, TimeSpan.FromSeconds(5)));

    /// <summary>
    ///     Proves that letter spacing on the style of table cells widens the text of a cell by the spacing of every character
    ///     but the last and leaves the words of the table as they are.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_TableCells_AreWidened()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  table: {letter-spacing: 1pt}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.Equal(WidthOf(plain, 0, "Pippin") + 5, WidthOf(spaced, 0, "Pippin"), 0.3);
        Assert.Equal(WidthOf(plain, 0, "Weight") + 5, WidthOf(spaced, 0, "Weight"), 0.3);
        Assert.Equal(plain.FoldedAllText, spaced.FoldedAllText);
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that letter spacing on the style of the furniture widens the text of a header cell and of a footer cell by
    ///     the spacing of every character but the last, and leaves the body text alone.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_HeaderAndFooter_AreWidened()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body words stay as they are.\n");
        const string pages = "page-templates:\n  default:\n    header: {all: {left: \"Orchard Lane\", center: none, right: none}}\n    footer: {all: {left: \"Plot Notes\", center: none, right: none}}\n";
        Write(scratch, "plain.yaml", "printmark-theme: 1\n" + pages);
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  furn: {letter-spacing: 1pt}\n" + pages);

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.Equal(WidthOf(plain, 0, "Orchard Lane") + 11, WidthOf(spaced, 0, "Orchard Lane"), 0.3);
        Assert.Equal(WidthOf(plain, 0, "Plot Notes") + 9, WidthOf(spaced, 0, "Plot Notes"), 0.3);
        Assert.Equal(WidthOf(plain, 0, "Body words stay as they are."), WidthOf(spaced, 0, "Body words stay as they are."), 0.01);
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that letter spacing on the styles of the table of contents widens its entries, that the entry stays inside
    ///     the margins with its page label at the right edge, and that the words of the contents are unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_ContentsEntries_AreWidened()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha Grove\n\nText.\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  toc-1: {letter-spacing: 1pt}\n  toc-title: {letter-spacing: 2pt}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var spaced = Build(scratch, project.Replace("THEME", "spaced.yaml", StringComparison.Ordinal), out var spacedResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(spacedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(WidthOf(plain, 0, "Alpha Grove") + 10, WidthOf(spaced, 0, "Alpha Grove"), 0.3);
        Assert.Equal(WidthOf(plain, 0, "Contents") + 14, WidthOf(spaced, 0, "Contents"), 0.3);
        var entry = spaced.Lines(0).Single(line => line.Text.StartsWith("Alpha Grove", StringComparison.Ordinal));
        Assert.True(entry.Right <= 540.01, "the entry stays inside the margin");
        Assert.Equal(WithoutLeaders(plain), WithoutLeaders(spaced));
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that letter spacing on the caption style widens the caption of a table and of a figure by the spacing of
    ///     every character but the last.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_Captions_AreWidened()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Table: Apple sizes\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n\n![The red square](pic.png)\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "pic.png"), TestImages.Png(40, 40));
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  caption: {letter-spacing: 1pt}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.Equal(WidthOf(plain, 0, "Apple sizes") + 10, WidthOf(spaced, 0, "Apple sizes"), 0.3);
        Assert.Equal(WidthOf(plain, 0, "The red square") + 13, WidthOf(spaced, 0, "The red square"), 0.3);
        Assert.Equal(plain.FoldedAllText, spaced.FoldedAllText);
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that letter spacing on the style of a text layer of a page template widens the text of the layer by the
    ///     spacing of every character but the last.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_TextLayer_IsWidened()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body text.\n");
        const string layer = "page-templates:\n  default:\n    layers:\n      - {kind: text, box: {left: 72, top: 600, width: 300}, text: [{style: tag, text: \"Layer words here\"}]}\n";
        Write(scratch, "plain.yaml", "printmark-theme: 1\nstyles:\n  tag: {size: 12}\n" + layer);
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  tag: {size: 12, letter-spacing: 2pt}\n" + layer);

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.Equal(WidthOf(plain, 0, "Layer words here") + (15 * 2), WidthOf(spaced, 0, "Layer words here"), 0.3);
        Assert.Equal(plain.FoldedAllText, spaced.FoldedAllText);
    }

    /// <summary>
    ///     Proves that a negative letter spacing tightens the text by the spacing of every character but the last, lets more
    ///     of a long paragraph stand on each line, and leaves the extracted words unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_Negative_TightensTheText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var words = string.Join(' ', Enumerable.Range(1, 120).Select(i => $"word{i}"));
        Write(scratch, "a.md", "Pear trees bloom early.\n\n" + words + "\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "tight.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: -0.5pt}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var tight = WithTheme(scratch, "tight.yaml");

        // Assert
        Assert.Equal(WidthOf(plain, 0, "Pear trees bloom early.") - (22 * 0.5), WidthOf(tight, 0, "Pear trees bloom early."), 0.3);
        Assert.True(tight.Lines(0).Count(line => line.Text.StartsWith("word", StringComparison.Ordinal)) < plain.Lines(0).Count(line => line.Text.StartsWith("word", StringComparison.Ordinal)));
        Assert.Equal(plain.FoldedAllText, tight.FoldedAllText);
        Assert.Empty(tight.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a paragraph that wraps with letter spacing breaks into lines that all stay inside the margins, with
    ///     fewer words on a line than without spacing and the same words in the same order.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_WrappedLines_StayInsideTheMargins()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", string.Join(' ', Enumerable.Range(1, 160).Select(i => $"word{i}")) + "\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: 2pt}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        static IEnumerable<ReadLine> Body(PdfReadback pdf) => Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page)).Where(line => line.Text.StartsWith("word", StringComparison.Ordinal) || line.Text.Contains(" word", StringComparison.Ordinal));
        Assert.All(Body(spaced), line => Assert.True(line.Left >= 71.9 && line.Right <= 540.01, $"'{line.Text}' stays inside the margins"));
        Assert.True(Body(spaced).Count() > Body(plain).Count());
        Assert.Equal(plain.FoldedAllText, spaced.FoldedAllText);
    }

    /// <summary>
    ///     Proves that justified lines with letter spacing still end at the right margin (the spacing is part of the width
    ///     that is justified), with the last line of the paragraph left short.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_JustifiedLines_ReachTheRightMargin()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", string.Join(' ', Enumerable.Range(1, 80).Select(i => $"word{i}")) + "\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\ntypography: {justify: true}\nstyles:\n  body: {letter-spacing: 1.5pt}\n");

        // Act
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        var lines = spaced.Lines(0).Where(line => line.Text.StartsWith("word", StringComparison.Ordinal) || line.Text.Contains(" word", StringComparison.Ordinal)).ToList();
        Assert.True(lines.Count > 3);
        Assert.All(lines.SkipLast(1), line => Assert.Equal(540 - 1.5, line.Right, 0.6));
        Assert.All(lines, line => Assert.True(line.Right <= 540.01));
        Assert.True(lines[^1].Right < 520);
    }

    /// <summary>
    ///     Proves that letter spacing leaves the text that a reader extracts as written: a phrase can be found in the
    ///     extracted text of a spaced page, in the structure, and in the outline, as in the same document without spacing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_ExtractedText_IsUnchanged()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Orchard Notes\n\nPear trees bloom early.\n\n- A list item.\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: 1pt}\n  h1: {letter-spacing: 0.2em}\n  furn: {letter-spacing: 1pt}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.Contains("Pear trees bloom early.", spaced.Text(0), StringComparison.Ordinal);
        Assert.Equal(plain.AllText, spaced.AllText);
        Assert.Equal(plain.Elements.Select(e => (e.Type, e.Text)), spaced.Elements.Select(e => (e.Type, e.Text)));
        Assert.Equal(plain.Document.Outline.Descendants().Select(item => item.Title), spaced.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Empty(spaced.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a code span inside spaced text follows the spacing of the text around it (it is as much wider as its
    ///     characters need), and that without spacing it is as wide as before.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LetterSpacing_InlineCode_FollowsTheSurroundingText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Orchard rows with `pear` trees.\n");
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: 1pt}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.Equal(WidthOf(plain, 0, "pear") + 3, WidthOf(spaced, 0, "pear"), 0.3);
        Assert.Equal(plain.FoldedAllText, spaced.FoldedAllText);
    }

    /// <summary>
    ///     Compiles the document that the tests of the number gap use: chapters with ten sections (so that a number has two
    ///     digits), a long title, and a contents part, with or without gaps.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="gaps">The gap keys of the theme (the text after <c>heading-numbers: {enabled: true</c> and the navigation key).</param>
    /// <returns>The file.</returns>
    private static PdfReadback NumberedDocument(ScratchDirectory scratch, string gaps)
    {
        var sections = string.Concat(Enumerable.Range(1, 10).Select(i => $"## Sec{i} " + (i == 2 ? string.Join(' ', Enumerable.Repeat("Beta", 30)) : "title") + "\n\n"));
        Write(scratch, "a.md", "# Alpha Grove\n\nText.\n\n" + sections);
        Write(scratch, "theme.yaml", "printmark-theme: 1\n" + gaps);
        const string project = "printmark: 1\ntheme: [theme.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n";
        var pdf = Build(scratch, project, out var result);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        return pdf;
    }

    /// <summary>
    ///     The theme keys of the number gap tests: numbered headings with a gap for each of two levels, and a contents gap.
    /// </summary>
    private const string Gapped = "heading-numbers: {enabled: true, gap: [36, 52]}\nnavigation: {toc: {number-gap: [40, 60]}}\n";

    /// <summary>
    ///     The theme keys of the number gap tests for a document without gaps.
    /// </summary>
    private const string NoGaps = "heading-numbers: {enabled: true}\n";

    /// <summary>
    ///     Proves that the title of a numbered heading starts at the gap of its level from the number, that the number stands
    ///     at the left margin, and that the plain document starts the title right after the number.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_NumberGap_Headings_StartTextAtColumn()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var gapped = NumberedDocument(scratch, Gapped);

        // Assert
        Assert.Equal(72, Extent(gapped, 1, "1.1").Left, 0.6);
        Assert.Equal(72 + 36, Extent(gapped, 1, "Alpha Grove").Left, 0.6);
        Assert.Equal(72 + 52, Extent(gapped, 1, "Sec1 ").Left, 0.6);
        Assert.Equal(72 + 52, Extent(gapped, 1, "Sec3 ").Left, 0.6);
        Assert.Empty(gapped.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the lines of a long title hang in the column of the title: every line of a long second-level title
    ///     starts at the column that its gap states.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_NumberGap_LongTitle_HangsAtTheColumn()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var gapped = NumberedDocument(scratch, Gapped);

        // Assert
        var hanging = gapped.Lines(1).Where(line => line.Text.StartsWith("Beta", StringComparison.Ordinal) || line.Text.StartsWith("Sec2", StringComparison.Ordinal)).ToList();
        Assert.True(hanging.Count > 2);
        Assert.All(hanging, line => Assert.Equal(72 + 52, line.Left, 0.6));
    }

    /// <summary>
    ///     Proves that the entries of the table of contents start their titles at the gap of their level from the margin
    ///     (after the indent of the level).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_NumberGap_ContentsEntries_StartTextAtColumn()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var gapped = NumberedDocument(scratch, Gapped);

        // Assert
        Assert.Equal(72 + 40, Extent(gapped, 0, "Alpha Grove").Left, 0.6);
        Assert.Equal(72 + 14 + 60, Extent(gapped, 0, "Sec1 ").Left, 0.6);
        Assert.Equal(72 + 14 + 60, Extent(gapped, 0, "Sec10 ").Left, 0.6);
    }

    /// <summary>
    ///     Proves that a numbered heading is still read as its number and its title (in the structure and in the outline),
    ///     as for the same document without gaps.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_NumberGap_HeadingsAndOutline_AreReadAsBefore()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var gapped = NumberedDocument(scratch, Gapped);
        using var plainScratch = ScratchDirectory.Create("printmark_test_");
        using var plain = NumberedDocument(plainScratch, NoGaps);

        // Assert
        static IEnumerable<string> Headings(PdfReadback pdf) => pdf.Elements.Where(e => e.Type is "H1" or "H2").Select(e => PdfReadback.Fold(e.Text));
        Assert.Equal(Headings(plain), Headings(gapped));
        Assert.Contains("1 Alpha Grove", Headings(gapped));
        Assert.Equal(plain.Document.Outline.Descendants().Select(item => item.Title), gapped.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal(WithoutLeaders(plain), WithoutLeaders(gapped));
        Assert.Empty(gapped.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a heading gap below what the number needs never brings the title closer than the number and one space:
    ///     for the numbers of one and two digits the title starts where it does without a gap, clear of the number.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_NumberGap_HeadingGapBelowMinimum_KeepsTheTitleClearOfTheNumber()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var tiny = NumberedDocument(scratch, "heading-numbers: {enabled: true, gap: [1, 1]}\n");
        using var plainScratch = ScratchDirectory.Create("printmark_test_");
        using var plain = NumberedDocument(plainScratch, NoGaps);

        // Assert
        foreach (var number in new[] { "1.1 ", "1.2 ", "1.10 " })
        {
            var title = "Sec" + number[2..^1] + " ";
            var numberExtent = Extent(tiny, 1, number.TrimEnd());
            var titleLeft = Extent(tiny, 1, title).Left;
            Assert.True(titleLeft > numberExtent.Right + 1, $"{number}: the title starts clear of the number");
            Assert.Equal(Extent(plain, 1, title).Left, titleLeft, 0.6);
        }

        Assert.Equal(plain.FoldedAllText, tiny.FoldedAllText);
    }

    /// <summary>
    ///     Proves that a contents gap below what the widest number of a level needs starts every title of the level at the
    ///     column of the widest number plus one space (the numbers 1.1 to 1.10 here), which is closer than the 0.6 em of a
    ///     contents without a gap.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_NumberGap_ContentsGapBelowMinimum_KeepsTheTitlesClearOfTheWidestNumber()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var tiny = NumberedDocument(scratch, "heading-numbers: {enabled: true}\nnavigation: {toc: {number-gap: [1, 1]}}\n");
        using var plainScratch = ScratchDirectory.Create("printmark_test_");
        using var plain = NumberedDocument(plainScratch, NoGaps);

        // Assert: all titles of the level start in one column, right of the widest number by one space of the entry
        var widest = Extent(tiny, 0, "1.10");
        var size = tiny.Letters(0).First(letter => letter.Text == "1").FontSize;
        var columns = new[] { "Sec1 ", "Sec2 ", "Sec10 " }.Select(title => Extent(tiny, 0, title).Left).ToList();
        Assert.All(columns, left => Assert.Equal(columns[0], left, 0.6));
        var space = DemaConsulting.PrintMark.Layout.FontLibrary.Default.Resolve("Liberation Sans", false, false).Measure(" ", size);
        Assert.Equal(widest.Right + space, columns[0], 0.8);
        Assert.Equal(Extent(plain, 0, "Sec1 ").Left - ((0.6 * size) - space), columns[0], 0.6);
        Assert.Equal(WithoutLeaders(plain), WithoutLeaders(tiny));
    }

    /// <summary>
    ///     The document of the inline code tests: a heading and a paragraph with a code span each.
    /// </summary>
    private const string CodeDocument = "# Alpha `lane`\n\nOrchard rows with `pear` trees.\n";

    /// <summary>
    ///     Proves that an absolute size of inline code is kept in a heading and in a paragraph whatever the size of the text
    ///     around it, and that the text around the code keeps its size.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineCode_AbsoluteSize_IsKeptWhateverTheSurroundingSize()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", CodeDocument);
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "sized.yaml", "printmark-theme: 1\nstyles:\n  inline-code: {size: 8}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var sized = WithTheme(scratch, "sized.yaml");

        // Assert
        Assert.Equal(8, LetterOf(sized, 0, "lane").FontSize, 0.001);
        Assert.Equal(8, LetterOf(sized, 0, "pear").FontSize, 0.001);
        Assert.Equal(LetterOf(plain, 0, "Alpha").FontSize, LetterOf(sized, 0, "Alpha").FontSize, 0.001);
        Assert.Equal(LetterOf(plain, 0, "Orchard").FontSize, LetterOf(sized, 0, "Orchard").FontSize, 0.001);
        Assert.True(LetterOf(sized, 0, "Alpha").FontSize > 8);
        Assert.Equal(plain.FoldedAllText, sized.FoldedAllText);
    }

    /// <summary>
    ///     Proves that a scale of inline code is that many times the size around it (a different size in the heading and in
    ///     the paragraph), and that a document without the key keeps 0.9 times.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineCode_Scale_FollowsTheSurroundingSize()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", CodeDocument);
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "scaled.yaml", "printmark-theme: 1\nstyles:\n  inline-code: {scale: 0.7}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var scaled = WithTheme(scratch, "scaled.yaml");

        // Assert
        foreach (var (around, code) in new[] { ("Alpha", "lane"), ("Orchard", "pear") })
        {
            var size = LetterOf(plain, 0, around).FontSize;
            Assert.Equal(size * 0.9, LetterOf(plain, 0, code).FontSize, 0.001);
            Assert.Equal(size * 0.7, LetterOf(scaled, 0, code).FontSize, 0.001);
            Assert.Equal(size, LetterOf(scaled, 0, around).FontSize, 0.001);
        }

        Assert.NotEqual(LetterOf(scaled, 0, "lane").FontSize, LetterOf(scaled, 0, "pear").FontSize);
    }

    /// <summary>
    ///     Proves that the color that a theme states for inline code is the color of the glyphs of a code span (and only of
    ///     them), and that without the key a code span has the color of the text around it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineCode_Color_IsTheColorOfTheCodeSpans()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", CodeDocument);
        Write(scratch, "plain.yaml", "printmark-theme: 1\n");
        Write(scratch, "colored.yaml", "printmark-theme: 1\nstyles:\n  inline-code: {color: \"#1F4D2B\"}\n");

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var colored = WithTheme(scratch, "colored.yaml");

        // Assert
        Assert.Equal("#1F4D2B", ColorOf(LetterOf(colored, 0, "lane")));
        Assert.Equal("#1F4D2B", ColorOf(LetterOf(colored, 0, "pear")));
        Assert.NotEqual("#1F4D2B", ColorOf(LetterOf(colored, 0, "Orchard")));
        Assert.NotEqual("#1F4D2B", ColorOf(LetterOf(colored, 0, "trees")));
        Assert.Equal(ColorOf(LetterOf(plain, 0, "Orchard")), ColorOf(LetterOf(plain, 0, "pear")));
    }

    /// <summary>
    ///     Proves that the background that a theme states for inline code is a panel behind the code span in Markdown content,
    ///     and that without the key a code span keeps the panel of the character style around it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineCode_Background_IsAPanelBehindTheCodeSpan()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Orchard rows with `pear` trees.\n\nA [panel with `code` inside]{.ph} stays.\n");
        const string spans = "styles:\n  spans:\n    ph: {background: \"#EEF3FB\"}\n";
        Write(scratch, "plain.yaml", "printmark-theme: 1\n" + spans);
        Write(scratch, "panel.yaml", "printmark-theme: 1\nstyles:\n  inline-code: {background: \"#E8EEF4\"}\n" + spans.Replace("styles:\n", string.Empty, StringComparison.Ordinal));

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var panel = WithTheme(scratch, "panel.yaml");

        // Assert: the panel of the theme is behind both code spans; without it no panel of that color exists
        var pear = Extent(panel, 0, "pear");
        Assert.Contains(panel.ColoredRectangles(0), r => r.Color == "#E8EEF4" && r.Left <= pear.Left + 0.6 && r.Left + r.Width >= pear.Right - 0.6);
        var code = Extent(panel, 0, "code inside").Left;
        Assert.Contains(panel.ColoredRectangles(0), r => r.Color == "#E8EEF4" && r.Left <= code + 12 && r.Left + r.Width >= code);
        Assert.DoesNotContain(plain.ColoredRectangles(0), r => r.Color == "#E8EEF4");

        // Assert: without the key the code span in a character style stays on the panel of that style
        var inside = Extent(plain, 0, "code");
        Assert.Contains(plain.ColoredRectangles(0), r => r.Color == "#EEF3FB" && r.Left <= inside.Left + 0.6 && r.Left + r.Width >= inside.Right - 0.6);
    }

    /// <summary>
    ///     Proves that the header and the footer rule each keep the body at the distance of their own content gap: a footer
    ///     gap of 14 points keeps every line of the body above the footer rule by at least that much, and leaves the start of
    ///     the body under the header where it was.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ContentGap_FooterRule_KeepsTheBodyAbove()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", string.Join(' ', Enumerable.Repeat("filler", 2600)) + "\n");
        const string theme = "printmark-theme: 1\npage-templates:\n  default:\n    header-distance: 60\n    footer-distance: 60\n    header:\n      rule: {color: \"#2F6B3A\", thickness: 1pt}\n      all:\n        left: Orchard Lane\n    footer:\n      rule: {color: \"#2F6B3A\", thickness: 1pt GAP}\n      all:\n        left: Plot {page}\n";
        Write(scratch, "plain.yaml", theme.Replace("GAP", string.Empty, StringComparison.Ordinal));
        Write(scratch, "roomy.yaml", theme.Replace("GAP", ", content-gap: 14pt", StringComparison.Ordinal));

        // Act
        using var plain = WithTheme(scratch, "plain.yaml");
        using var roomy = WithTheme(scratch, "roomy.yaml");

        // Assert
        Assert.True(plain.PageCount >= 3);
        for (var page = 0; page < 3; page++)
        {
            var footerRule = roomy.Rectangles(page).Where(r => r.Height is > 0.9 and < 1.1).MaxBy(r => r.Top);
            var body = roomy.Lines(page).Where(line => line.Text.StartsWith("filler", StringComparison.Ordinal)).ToList();
            Assert.True(body.Max(line => line.Bottom) <= footerRule.Top - 14 + 0.6, "the body stops above the footer rule by the gap");
            Assert.Equal(
                plain.Lines(page).First(line => line.Text.StartsWith("filler", StringComparison.Ordinal)).Top,
                body[0].Top,
                0.6);
            Assert.Equal(plain.Rectangles(page).Where(r => r.Height is > 0.9 and < 1.1).MaxBy(r => r.Top), footerRule);
        }

        Assert.Empty(roomy.AccessibilityIssues);
    }

    /// <summary>
    ///     The theme of the character style tests: a bold label, a tinted italic placeholder on a panel, a capitals class at
    ///     85 percent of the size, and one that clears the panel.
    /// </summary>
    private const string SpanTheme = "printmark-theme: 1\nstyles:\n  furn: {size: 9}\n  spans:\n    label: {bold: true}\n    ph: {color: \"#1F5FBF\", italic: true, background: \"#EEF3FB\"}\n    caps: {text-transform: uppercase, size: 85%}\n    clear: {background: none}\n";

    /// <summary>
    ///     Compiles Markdown text with the span theme.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="extra">More lines of the theme.</param>
    /// <returns>The file.</returns>
    private static PdfReadback WithSpans(ScratchDirectory scratch, string markdown, out CompileResult result, string extra = "")
    {
        Write(scratch, "a.md", markdown);
        Write(scratch, "spans.yaml", SpanTheme + extra);
        return Build(scratch, OneFile.Replace("THEME", "spans.yaml", StringComparison.Ordinal), out result);
    }

    /// <summary>
    ///     Proves that a character style applies to a span in a heading, in a paragraph (also inside strong text), and in a
    ///     list item, with the markers gone from the text and the structure, and the text around the span unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_HeadingsParagraphsAndListItems_ApplyTheirClass()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = WithSpans(scratch, "# Notes [on]{.caps} spans\n\nFill [the field]{.ph} in **bold [nested]{.ph}** now.\n\n- A list [item]{.label} here\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedText(0);
        Assert.Contains("Notes ON spans", text, StringComparison.Ordinal);
        Assert.Contains("Fill the field in bold nested now.", text, StringComparison.Ordinal);
        Assert.Contains("A list item here", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", text, StringComparison.Ordinal);
        Assert.Equal(LetterOf(pdf, 0, "Notes").FontSize * 0.85, LetterOf(pdf, 0, "ON").FontSize, 0.001);
        Assert.Contains("Italic", LetterOf(pdf, 0, "the field").FontName, StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(LetterOf(pdf, 0, "the field")));
        Assert.DoesNotContain("Italic", LetterOf(pdf, 0, "Fill").FontName, StringComparison.Ordinal);
        Assert.Contains("BoldItalic", LetterOf(pdf, 0, "nested").FontName, StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, 0, "item").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "here").FontName, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "H1" && PdfReadback.Fold(e.Text) == "Notes ON spans");
        Assert.Contains(pdf.Elements, e => e.Type == "P" && PdfReadback.Fold(e.Text) == "Fill the field in bold nested now.");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a character style applies to a span in a table cell, in the style of its class and not in the other
    ///     cells, with the cell read as its text without the markers.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_TableCells_ApplyTheirClass()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = WithSpans(scratch, "| Fruit | Weight |\n|---|---|\n| [Pippin]{.label} | [120]{.ph} g |\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Bold", LetterOf(pdf, 0, "Pippin").FontName, StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(LetterOf(pdf, 0, "120")));
        Assert.DoesNotContain("#1F5FBF", ColorOf(LetterOf(pdf, 0, "g")), StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && PdfReadback.Fold(e.Text) == "Pippin");
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && PdfReadback.Fold(e.Text) == "120 g");
        Assert.DoesNotContain("{.", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a character style applies to a span in the caption of a table and of a figure, with the caption read as
    ///     its text without the markers.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_Captions_ApplyTheirClass()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(scratch.Path, "pic.png"), TestImages.Png(40, 40));

        // Act
        using var pdf = WithSpans(scratch, "Table: Apple [sizes]{.label}\n\n| Plant | Height |\n|---|---:|\n| Apple | 4 m |\n\n![Red [square]{.label} here](pic.png)\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Table 1: Apple sizes", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains("Figure 1: Red square here", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, 0, "sizes").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "Apple sizes").FontName, StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, 0, "square here").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "here").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "Red").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that spans in the cells of a header and a footer are styled in the class, with the markers gone from the
    ///     text, the size and color of the furniture style kept by the text of the span, and the file accessible.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_HeaderAndFooterCells_ApplyTheirClass()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string pages = "page-templates:\n  default:\n    header: {all: {left: \"[Document: ]{.label}{docnumber}\", center: none, right: none}}\n    footer: {all: {left: \"{company} - [draft]{.caps}\", center: none, right: none}}\n";
        Write(scratch, "a.md", "Body text.\n");
        Write(scratch, "spans.yaml", SpanTheme + pages);
        const string project = "printmark: 1\nfiles: [a.md]\ntheme: [spans.yaml]\nmetadata: {title: Guide, docnumber: HL-100, company: Acme}\n";

        // Act
        using var pdf = Build(scratch, project, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedText(0);
        Assert.Contains("Document: HL-100", text, StringComparison.Ordinal);
        Assert.Contains("Acme - DRAFT", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", text, StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, 0, "Document:").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "HL-100").FontName, StringComparison.Ordinal);
        Assert.Equal(9, LetterOf(pdf, 0, "Document:").FontSize, 0.001);
        Assert.Equal(9, LetterOf(pdf, 0, "HL-100").FontSize, 0.001);
        Assert.Equal(9 * 0.85, LetterOf(pdf, 0, "DRAFT").FontSize, 0.001);
        Assert.Equal(9, LetterOf(pdf, 0, "Acme").FontSize, 0.001);
        Assert.Equal(ColorOf(LetterOf(pdf, 0, "Acme")), ColorOf(LetterOf(pdf, 0, "DRAFT")));
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("HL-100", StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that spans in the text of a text layer are styled in their class, with the markers gone from the text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_TextLayers_ApplyTheirClass()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string layer = "page-templates:\n  default:\n    layers:\n      - {kind: text, box: {left: 72, top: 600, width: 300}, text: \"Layer [text]{.ph} and [more]{.label}\"}\n";
        using var pdf = WithSpans(scratch, "Body text.\n", out var result, layer);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Layer text and more", pdf.FoldedText(0), StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(LetterOf(pdf, 0, "text and")));
        Assert.Contains("Bold", LetterOf(pdf, 0, "more").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, 0, "Layer").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that spans in the title of a signatories part (from the theme or from the part), in the heading of a group,
    ///     and in the empty text of a group are styled in their class: the heading reads as plain text without the markers,
    ///     and a class that the theme does not define in a part title is one warning (PM0036) and the text is drawn plain.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_SignatoryTexts_ApplyTheirClass()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(
            scratch,
            "theme.yaml",
            """
            printmark-theme: 1
            styles:
              spans:
                label: {italic: true, color: "#1F5FBF"}
                dim: {italic: true}
            signatories:
              title: "[Approval]{.label} sheet"
              groups:
                - {id: authors, key: author, heading: "[Authors]{.label} here"}
                - {id: reviewers, key: reviewer, heading: Reviewers, show-empty: true, empty: "[None]{.dim} yet"}
            """);
        const string project = "printmark: 1\ntheme: [theme.yaml]\nmetadata:\n  title: Guide\n  author: [{name: Ann Author}]\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next, TITLE}\n";

        // Act
        using var themed = Build(scratch, project.Replace(", TITLE", string.Empty, StringComparison.Ordinal), out var themedResult);
        using var titled = Build(scratch, project.Replace("TITLE", "title: \"[Sign]{.label} off\"", StringComparison.Ordinal), out var titledResult);
        using var ghost = Build(scratch, project.Replace("TITLE", "title: \"[Oops]{.ghost} off\"", StringComparison.Ordinal), out var ghostResult);

        // Assert: the title of the theme and the heading and empty text of the groups
        Assert.DoesNotContain(themedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var page = themed.PageCount - 1;
        Assert.Contains(themed.Elements, e => e.Type == "H1" && PdfReadback.Fold(e.Text) == "Approval sheet");
        Assert.Contains("Italic", LetterOf(themed, page, "Approval").FontName, StringComparison.Ordinal);
        Assert.Equal("#1F5FBF", ColorOf(LetterOf(themed, page, "Approval")));
        Assert.DoesNotContain("Italic", LetterOf(themed, page, "sheet").FontName, StringComparison.Ordinal);
        Assert.Contains("Authors here", themed.FoldedText(page), StringComparison.Ordinal);
        Assert.Contains("Italic", LetterOf(themed, page, "Authors").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Italic", LetterOf(themed, page, "here").FontName, StringComparison.Ordinal);
        Assert.Contains("None yet", themed.FoldedText(page), StringComparison.Ordinal);
        Assert.Contains("Italic", LetterOf(themed, page, "None").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", themed.AllText, StringComparison.Ordinal);
        Assert.Empty(themed.AccessibilityIssues);

        // Assert: the title that the part states
        Assert.DoesNotContain(titledResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(titled.Elements, e => e.Type == "H1" && PdfReadback.Fold(e.Text) == "Sign off");
        Assert.Contains("Italic", LetterOf(titled, page, "Sign").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Italic", LetterOf(titled, page, "off").FontName, StringComparison.Ordinal);

        // Assert: a class that the theme does not define is one warning and the text is plain
        var report = Assert.Single(ghostResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.SpanClassUnknown), (report.Severity, report.Code));
        Assert.Contains("ghost", report.Message, StringComparison.Ordinal);
        Assert.Contains(ghost.Elements, e => e.Type == "H1" && PdfReadback.Fold(e.Text) == "Oops off");
        Assert.DoesNotContain("Italic", LetterOf(ghost, page, "Oops").FontName, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the panel of a character style is drawn behind the text of the span (in a paragraph), that a class with
    ///     <c>background: none</c> clears the panel of the span around it, and that text without a panel has none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_Panels_AreDrawnBehindTheText()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = WithSpans(scratch, "Fill [the field and [clear]{.clear} then more]{.ph} in. Plain words.\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var panels = pdf.ColoredRectangles(0).Where(rectangle => rectangle.Color == "#EEF3FB").OrderBy(rectangle => rectangle.Left).ToList();
        var field = Extent(pdf, 0, "the field and");
        var clear = Extent(pdf, 0, "clear");
        var more = Extent(pdf, 0, "then more");
        var plain = Extent(pdf, 0, "Plain words.");
        Assert.Contains(panels, panel => Math.Abs(panel.Left - field.Left) < 1 && panel.Left + panel.Width >= field.Right - 0.5);
        Assert.Contains(panels, panel => panel.Left <= more.Left + 1 && panel.Left + panel.Width >= more.Right - 0.5);
        Assert.DoesNotContain(panels, panel => panel.Left < clear.Left + 1 && panel.Left + panel.Width > clear.Right - 1 && panel.Left > field.Right);
        Assert.DoesNotContain(panels, panel => panel.Left <= plain.Left && panel.Left + panel.Width >= plain.Right);
    }

    /// <summary>
    ///     Proves that text that only looks like a span is kept as written: brackets without braces, braces without brackets,
    ///     an empty pair of brackets, a space before the braces, a class that is not valid, escaped brackets, and the braces
    ///     around a field name, without a style and without a finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_LookAlikes_StayText()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = WithSpans(
            scratch,
            "Plain [bracket] and {braces} and {title} stay.\n\nAn empty []{.label} pair, a spaced [word] {.label} pair, a bad [word]{.1x} class, and an escaped \\[word\\]{.label} stay.\n",
            out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = pdf.FoldedText(0);
        Assert.Contains("Plain [bracket] and {braces} and {title} stay.", text, StringComparison.Ordinal);
        Assert.Contains("An empty []{.label} pair, a spaced [word] {.label} pair, a bad [word]{.1x} class, and an escaped [word]{.label} stay.", text, StringComparison.Ordinal);
        Assert.All(pdf.Letters(0).Where(letter => !string.IsNullOrWhiteSpace(letter.Text)), letter => Assert.DoesNotContain("Bold", letter.FontName, StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that an undefined class in the text of a theme is an error with the file and line of the text: in the cell of
    ///     a header, in the cell of a footer, and in the text of a signatories group.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CharacterStyles_UnknownClassInTheme_IsAnErrorWithFileAndLine()
    {
        // Arrange: each undefined class is on a line of its own
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(
            scratch,
            "bad.yaml",
            "printmark-theme: 1\nstyles:\n  spans:\n    label: {bold: true}\nsignatories:\n  groups:\n    - {id: g, key: g, heading: \"[Group]{.ghost}\"}\npage-templates:\n  default:\n    header:\n      all: {left: \"[Doc]{.ghost}\"}\n    footer:\n      all: {left: \"[Foot]{.ghost}\"}\n");
        Write(scratch, "a.md", "Body.\n");
        Write(scratch, "printmark.yaml", OneFile.Replace("THEME", "bad.yaml", StringComparison.Ordinal));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(loaded.HasErrors);
        var errors = loaded.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).OrderBy(d => d.Line).ToList();
        Assert.Equal([7, 11, 13], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.EndsWith("bad.yaml", error.Source, StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Contains("ghost", error.Message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Compiles a project with a signatories part in the stacked layout.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="signatories">The keys of the <c>signatories</c> section after its groups (each line with two spaces of indent).</param>
    /// <param name="metadata">The metadata of the document after its title (each line with two spaces of indent).</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="styles">More top-level keys of the theme.</param>
    /// <returns>The file.</returns>
    private static PdfReadback Stacked(ScratchDirectory scratch, string signatories, string metadata, out CompileResult result, string styles = "")
    {
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(scratch, "theme.yaml", "printmark-theme: 1\n" + styles + "signatories:\n  layout: stacked\n  groups:\n    - {id: approvers, key: approver, heading: Approvers}\n" + signatories);
        return Build(scratch, "printmark: 1\ntheme: [theme.yaml]\nmetadata:\n  title: Guide\n" + metadata + "parts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n", out result);
    }

    /// <summary>
    ///     Removes the lines (underscores) and anchors from the folded text of a page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <returns>The text of the rows.</returns>
    private static string RowText(PdfReadback pdf, int page) =>
        PdfReadback.Fold(Regex.Replace(pdf.FoldedText(page), @"\\[sd]\d+\\|_+", " ", RegexOptions.None, TimeSpan.FromSeconds(5)));

    /// <summary>
    ///     Gets the widths of the rules of a page that are as thin as the signature lines of the tests.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <returns>The widths in points, in drawing order.</returns>
    private static List<double> RuleWidths(PdfReadback pdf, int page) =>
        [.. pdf.Rectangles(page).Where(r => r.Height is > 0.7 and < 0.8 && r.Width > 20).Select(r => r.Width)];

    /// <summary>
    ///     Proves that the rows of a signer block are written from the row templates with the fields of the signer first and
    ///     the fields of the document where the signer has none, that the comma of a template stays, and that the character
    ///     styles of a row are applied.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_RowTemplates_ExpandFieldsOfSignerAndDocument()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = Stacked(
            scratch,
            "  rows: [\"[Name:]{.label} {name}, {role}\", \"{company}\"]\n",
            "  company: Document Co\n  approver:\n    - {name: Ann, role: Writer, company: Signer Co}\n    - {name: Bob}\n",
            out var result,
            "styles:\n  spans:\n    label: {bold: true}\n");

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var text = RowText(pdf, pdf.PageCount - 1).Replace(" ,", ",", StringComparison.Ordinal);
        Assert.Contains("Approvers Name: Ann, Writer Signer Co Name: Bob, Document Co", text, StringComparison.Ordinal);
        Assert.Contains("Bold", LetterOf(pdf, pdf.PageCount - 1, "Name:").FontName, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", LetterOf(pdf, pdf.PageCount - 1, "Ann").FontName, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a line of a row is a drawn rule of the stated length (points, centimeters, or the length of the theme
    ///     when the token states none), or underscores of the stated number of characters, as the style of the line says.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_Lines_AreRulesOrUnderscoresOfTheStatedLength()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string rows = "  rows: [\"{signature-line:120pt} {date-line:5cm}\", \"{signature-line}\", \"{signature-line:20ch}\", \"{name}\"]\n";
        const string metadata = "  approver:\n    - {name: Ann}\n";

        // Act
        const string noAnchors = "  anchors: {enabled: false}\n";
        using var rule = Stacked(scratch, rows + noAnchors, metadata, out var ruleResult);
        using var underscore = Stacked(scratch, rows + noAnchors + "  line: {style: underscore}\n", metadata, out var underscoreResult);

        // Assert: the rules are 120 points, 5 centimeters, the default 160 points, and 20 underscores wide
        Assert.DoesNotContain(ruleResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(underscoreResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var last = rule.PageCount - 1;
        var widths = RuleWidths(rule, last);
        Assert.Equal(4, widths.Count);
        Assert.Equal(120, widths[0], 0.1);
        Assert.Equal(5 * 72 / 2.54, widths[1], 0.1);
        Assert.Equal(160, widths[2], 0.1);

        // Assert: the same rows with underscores draw no rule; each row has the underscores of its lines, to the nearest character
        Assert.Empty(RuleWidths(underscore, last));
        var rowsOfMarks = underscore.Letters(last).Where(letter => letter.Text == "_").GroupBy(letter => Math.Round(letter.Bounds.Bottom)).OrderByDescending(group => group.Key).Select(group => group.OrderBy(letter => letter.Bounds.Left).ToList()).ToList();
        Assert.Equal(3, rowsOfMarks.Count);
        var one = rowsOfMarks[2][1].Bounds.Left - rowsOfMarks[2][0].Bounds.Left;
        Assert.Equal(20, rowsOfMarks[2].Count);
        Assert.Equal(Math.Round(160 / one), rowsOfMarks[1].Count, 1);
        Assert.Equal(Math.Round(120 / one) + Math.Round(5 * 72 / 2.54 / one), rowsOfMarks[0].Count, 1);
        Assert.Equal(widths[3], rowsOfMarks[2].Count * one, 1);
    }

    /// <summary>
    ///     Proves that a row whose fields all have no value is left out of the block of a signer, with no gap in its place,
    ///     while the other rows and the next signer stay where the rows put them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_RowsWithoutValues_AreLeftOut()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = Stacked(
            scratch,
            "  rows: [\"{name}\", \"{role}\", \"{company}\"]\n  signer-gap: 20\n",
            "  approver:\n    - {name: Ann, role: Writer, company: Acme}\n    - {name: Bob}\n    - {name: Cy, role: Chair}\n",
            out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var page = pdf.PageCount - 1;
        var lines = pdf.Lines(page).Where(line => line.Top > 60 && line.Bottom < 700).Select(line => line.Text).ToList();
        Assert.Equal(["Signatures", "Approvers", "Ann", "Writer", "Acme", "Bob", "Cy", "Chair"], lines);
        double Top(string text) => pdf.Lines(page).Single(line => line.Text == text).Top;
        var pitch = Top("Writer") - Top("Ann");
        Assert.Equal(pitch, Top("Acme") - Top("Writer"), 0.3);
        Assert.Equal(pitch + 20, Top("Bob") - Top("Acme"), 0.3);
        Assert.Equal(pitch + 20, Top("Cy") - Top("Bob"), 0.3);
        Assert.Equal(pitch, Top("Chair") - Top("Cy"), 0.3);
    }

    /// <summary>
    ///     Creates the metadata lines of signers.
    /// </summary>
    /// <param name="count">The number of signers.</param>
    /// <returns>The lines of <c>approver</c>, with two spaces of indent.</returns>
    private static string Approvers(int count) =>
        "  approver:\n" + string.Concat(Enumerable.Range(1, count).Select(i => $"    - {{name: Pat{i:00}, role: Role{i:00}, company: Corp{i:00}}}\n"));

    /// <summary>
    ///     Proves that every block of a signer is on one page: when a block does not fit under the previous one, the whole
    ///     block (its signature row, name, role, company, and anchors) moves to the next page, whose group heading is repeated.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_BlockThatDoesNotFit_MovesWholeToTheNextPage()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = Stacked(scratch, "  rows: [\"{signature-line:30ch} {date-line:12ch}\", \"{name}\", \"{role}\", \"{company}\"]\n", Approvers(30), out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var first = Enumerable.Range(0, pdf.PageCount).First(page => pdf.Text(page).Contains("Pat01", StringComparison.Ordinal));
        Assert.True(pdf.PageCount >= first + 3, "30 blocks need three or more pages");
        for (var n = 1; n <= 30; n++)
        {
            var pages = new[] { $"Pat{n:00}", $"Role{n:00}", $"Corp{n:00}", $"\\s{n}\\", $"\\d{n}\\" }
                .Select(find => Enumerable.Range(first, pdf.PageCount - first).Single(page => pdf.Text(page).Contains(find, StringComparison.Ordinal)))
                .Distinct()
                .ToList();
            Assert.Single(pages);
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a block that is taller than a page is split where it stops fitting and continues on the next page
    ///     without losing a row or a word, and that it is reported once as a block that cannot be placed whole (PM0022).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_BlockTallerThanAPage_SplitsWithoutLosingText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var words = string.Join(' ', Enumerable.Range(1, 1500).Select(i => $"w{i}"));

        // Act
        using var pdf = Stacked(scratch, "  rows: [\"{name}\", \"{note}\", \"{role}\"]\n", $"  approver:\n    - name: Ann\n      role: Writer\n      note: {words}\n", out var result);

        // Assert
        var report = Assert.Single(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal((DiagnosticCodes.TextOverflow, DiagnosticSeverity.Warning), (report.Code, report.Severity));
        Assert.Contains("'Ann'", report.Message, StringComparison.Ordinal);
        var first = Enumerable.Range(0, pdf.PageCount).First(page => pdf.Text(page).Contains("Ann", StringComparison.Ordinal));
        Assert.True(pdf.PageCount >= first + 3, "the note needs more than two pages");
        var text = PdfReadback.Fold(string.Join(' ', Enumerable.Range(first, pdf.PageCount - first).Select(pdf.FoldedText)));
        Assert.Contains(words, PdfReadback.Fold(Regex.Replace(text, @"Guide ?Page \d+ of \d+|Approvers \(continued\)", " ", RegexOptions.None, TimeSpan.FromSeconds(5))), StringComparison.Ordinal);
        Assert.Contains("Writer", pdf.FoldedText(pdf.PageCount - 1), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the anchors of the signature and the date line of every signer are written as the theme states them
    ///     (once for each signer, in signer order, at the start of the line), stay out of the structure, and are not written
    ///     when the theme switches them off.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_Anchors_AreOnTheLinesOfEachSigner()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string rows = "  rows: [\"{signature-line:120pt} {date-line:60pt}\", \"{name}\"]\n";
        const string anchors = "  anchors: {signature: '\\sig{n}\\', date: '\\dat{n}\\'}\n";

        // Act
        using var on = Stacked(scratch, rows + anchors, Approvers(3), out var onResult);
        using var off = Stacked(scratch, rows + "  anchors: {enabled: false}\n", Approvers(3), out var offResult);

        // Assert
        Assert.DoesNotContain(onResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(offResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var page = on.PageCount - 1;
        var text = on.Text(page);
        foreach (var n in new[] { 1, 2, 3 })
        {
            Assert.Single(Regex.Matches(text, Regex.Escape($"\\sig{n}\\")));
            Assert.Single(Regex.Matches(text, Regex.Escape($"\\dat{n}\\")));
        }

        Assert.True(text.IndexOf("\\sig1\\", StringComparison.Ordinal) < text.IndexOf("\\sig2\\", StringComparison.Ordinal));
        var rules = on.Rectangles(page).Where(r => r.Height is > 0.7 and < 0.8 && r.Width > 100).OrderBy(r => r.Top).ToList();
        var anchor = LetterOf(on, page, "\\sig1\\");
        Assert.Equal(rules[0].Left, anchor.Bounds.Left, 0.6);
        Assert.DoesNotContain(on.Elements, e => e.Text.Contains("\\sig", StringComparison.Ordinal));
        Assert.DoesNotContain("\\sig", off.Text(page), StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", off.Text(page), StringComparison.Ordinal);
        Assert.Empty(on.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the lines of a row that is wider than the block are shortened in proportion so that the row ends at the
    ///     edge of the block, without a report.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_WideRow_ShortensItsLines()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = Stacked(scratch, "  rows: [\"Sign {signature-line:400pt} {date-line:200pt}\"]\n", "  approver:\n    - {name: Ann}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var rules = pdf.Rectangles(pdf.PageCount - 1).Where(r => r.Height is > 0.7 and < 0.8 && r.Width > 20).OrderBy(r => r.Left).ToList();
        Assert.Equal(2, rules.Count);
        Assert.Equal(2, rules[0].Width / rules[1].Width, 0.01);
        Assert.True(rules[0].Width < 400 && rules[1].Width < 200);
        Assert.Equal(540, rules[1].Left + rules[1].Width, 0.6);
    }

    /// <summary>
    ///     Proves that a row that is wider than the block even without its lines is reported as a warning (PM0032) that names
    ///     the row, while the text of the row stays in the document.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_RowWiderThanTheBlock_IsReported()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string label = "Please read the whole procedure carefully before you sign and date this approval sheet of the work";
        using var pdf = Stacked(scratch, $"  rows: [\"{label} {{signature-line:100pt}}\"]\n", "  approver:\n    - {name: Ann}\n", out var result);

        // Assert
        var report = Assert.Single(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.SignatoryProblem), (report.Severity, report.Code));
        Assert.Contains("wider than the block", report.Message, StringComparison.Ordinal);
        Assert.Contains("Please read the whole procedure", report.Message, StringComparison.Ordinal);
        Assert.Contains(label, pdf.FoldedText(pdf.PageCount - 1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the texts of the rows are in the structure in reading order, one paragraph for each row in a division
    ///     for each signer, and that the lines and the anchors are not in the structure and the file has no finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_Structure_HasTheRowsInReadingOrderAndNoLines()
    {
        // Arrange / Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var pdf = Stacked(scratch, "  rows: [\"{signature-line:20ch}\", \"{name}\", \"{role}\"]\n  line: {style: underscore}\n", "  approver:\n    - {name: Ann, role: Writer}\n    - {name: Bob}\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, pdf.Elements.Count(e => e.Type == "Div"));
        var rows = pdf.Elements.SkipWhile(e => e.Type != "H1" || e.Text != "Signatures").Where(e => e.Type == "P" && e.Text.Length > 0 && e.Depth > 1).Select(e => e.Text).ToList();
        Assert.Equal(["Ann", "Writer", "Bob"], rows.Where(row => row != "Approvers"));
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains('_', StringComparison.Ordinal) || e.Text.Contains("\\s", StringComparison.Ordinal));
        Assert.DoesNotContain(pdf.Elements, e => e.Type is "Table" or "TD");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every wrong value of the stacked keys of a theme is an error (PM0012) with the file and the line of the
    ///     value: the layout, the rows (an empty list, a bad line length, an empty row, an undefined class), the signer gap,
    ///     the line style, length, and drop, and the alignment, inset, and columns of the empty text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_WrongValues_AreReportedWithFileAndLine()
    {
        // Arrange: every wrong value on a line of its own
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(
            scratch,
            "bad.yaml",
            """
            printmark-theme: 1
            signatories:
              layout: wide
              rows:
                - "{signature-line:0ch}"
                - ""
                - "[x]{.ghost}"
              signer-gap: -3
              line:
                style: dotted
                length: 0
                drop: 99
              empty-text:
                align: sideways
                inset: -2
                columns: [role]
            """);
        Write(scratch, "a.md", "Body.\n");
        Write(scratch, "empty.yaml", "printmark-theme: 1\nsignatories:\n  rows: []\n");
        using var scope = Scope.Trusted(scratch.Path);
        Write(scratch, "printmark.yaml", OneFile.Replace("THEME", "bad.yaml", StringComparison.Ordinal));
        Write(scratch, "printmark2.yaml", OneFile.Replace("THEME", "empty.yaml", StringComparison.Ordinal));

        // Act
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var emptyList = PrintMarkProject.Load(scope, "printmark2.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(loaded.HasErrors);
        var errors = loaded.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).OrderBy(d => d.Line).ToList();
        Assert.Equal([3, 5, 6, 7, 8, 10, 11, 12, 14, 15, 16], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.EndsWith("bad.yaml", error.Source, StringComparison.Ordinal));
        Assert.Contains("table or stacked", errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("signature-line", errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("ghost", errors[3].Message, StringComparison.Ordinal);
        Assert.Contains("rule or underscore", errors[5].Message, StringComparison.Ordinal);
        var emptyError = Assert.Single(emptyList.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(("empty.yaml", 3), (Path.GetFileName(emptyError.Source), emptyError.Line ?? 0));
    }

    /// <summary>
    ///     Proves that a theme that states the stacked keys but keeps the table layout lays out the signers as the table that
    ///     it always had: the file is byte for byte that of a theme without the keys.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_StackedSignatories_TableLayout_IsUnchangedByTheStackedKeys()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(scratch, "none.yaml", "printmark-theme: 1\n");
        Write(scratch, "keys.yaml", "printmark-theme: 1\nsignatories:\n  layout: table\n  rows: [\"{name}\", \"{signature-line:40ch}\"]\n  row-style: h3\n  signer-gap: 40\n  line: {style: underscore, length: 99, drop: 5}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata:\n  title: Guide\n  approver:\n    - {name: Pat Approver, role: Chair}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n";

        // Act
        using var none = Build(scratch, project.Replace("THEME", "none.yaml", StringComparison.Ordinal), out var noneResult);
        using var keys = Build(scratch, project.Replace("THEME", "keys.yaml", StringComparison.Ordinal), out var keysResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(keysResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(none.Elements, e => e.Type == "Table");
        Assert.Equal(none.Bytes, keys.Bytes);
    }

    /// <summary>
    ///     Proves that the empty text of a group is centered in the area of the table layout (the width of the block narrowed by
    ///     the insets), inside its bounds.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SignatoryEmptyText_TableLayoutCenter_IsCenteredInsideTheInsets()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        const string theme = "printmark-theme: 1\nsignatories:\n  groups: [{id: g, key: nobody, heading: Reviewers, show-empty: true, empty: \"None needed\"}]\n";
        Write(scratch, "plain.yaml", theme);
        Write(scratch, "center.yaml", theme + "  empty-text: {align: center, inset: {left: 20, right: 60}}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata: {title: Guide}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n";

        // Act
        using var plain = Build(scratch, project.Replace("THEME", "plain.yaml", StringComparison.Ordinal), out var plainResult);
        using var center = Build(scratch, project.Replace("THEME", "center.yaml", StringComparison.Ordinal), out var centerResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(centerResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var page = plain.PageCount - 1;
        var left = Extent(plain, page, "Reviewers").Left;
        var right = left + 468;
        var text = Extent(center, page, "None needed");
        Assert.Equal(left, Extent(plain, page, "None needed").Left, 0.6);
        Assert.Equal((left + 20 + right - 60) / 2, (text.Left + text.Right) / 2, 0.6);
        Assert.True(text.Left >= left + 20 && text.Right <= right - 60);
        Assert.Empty(center.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a theme that states the number gap of every level of the contents at the column that the level has without
    ///     one (the widest number of the level and 0.6 em, the numbers 1 and 1.1 to 1.10 here) produces the same file, byte for
    ///     byte, as a theme that states none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextFidelity_ContentsNumberGapAtItsOwnColumn_IsByteIdenticalToNoKeys()
    {
        // Arrange: the column of a level without a gap is its widest number and 0.6 em of the entry font
        var theme = DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport.DefaultTheme();
        double Column(int level, string widest)
        {
            var text = theme.GetTocEntryStyle(level).Text;
            return DemaConsulting.PrintMark.Layout.FontLibrary.Default.Resolve(text.Family, text.Bold, text.Italic).Measure(widest, text.Size) + (0.6 * text.Size);
        }

        var gaps = string.Join(", ", new[] { Column(1, "1"), Column(2, "1.10") }.Select(gap => gap.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));

        // Act
        using var noneScratch = ScratchDirectory.Create("printmark_test_");
        using var none = NumberedDocument(noneScratch, NoGaps);
        using var restatedScratch = ScratchDirectory.Create("printmark_test_");
        using var restated = NumberedDocument(restatedScratch, $"heading-numbers: {{enabled: true}}\nnavigation: {{toc: {{number-gap: [{gaps}]}}}}\n");

        // Assert
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states the settings of the contents at their defaults (the leader character, the indent of
    ///     each level, the gap before the page label, and the connector none) produces the same file, byte for byte, as a theme
    ///     that states none.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextFidelity_ContentsDefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange / Act
        using var noneScratch = ScratchDirectory.Create("printmark_test_");
        using var none = NumberedDocument(noneScratch, NoGaps);
        using var restatedScratch = ScratchDirectory.Create("printmark_test_");
        using var restated = NumberedDocument(restatedScratch, "heading-numbers: {enabled: true}\nnavigation: {toc: {leader: \".\", indent: 14, page-gap: 6, connector: none}}\n");

        // Assert
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a theme that states every stacked key of the signatories at its default (the layout, the four row
    ///     templates, the row style, the signer gap, the line style, length, drop, color, and width, and the placement of the
    ///     empty text) produces the same file, byte for byte, as a theme that states the layout only.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextFidelity_StackedDefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        const string groups = "  groups:\n    - {id: approvers, key: approver, heading: Approvers}\n    - {id: reviewers, key: reviewer, heading: Reviewers, show-empty: true}\n";
        Write(scratch, "none.yaml", "printmark-theme: 1\nsignatories:\n  layout: stacked\n" + groups);
        Write(
            scratch,
            "restated.yaml",
            "printmark-theme: 1\nsignatories:\n  layout: stacked\n" + groups
            + "  rows: [\"{signature-line} {date-line}\", \"{name}\", \"{role}\", \"{company}\"]\n  row-style: body\n  signer-gap: 14\n  line: {style: rule, length: 160, drop: 1.5, color: \"#333333\", width: 0.75}\n  empty-text: {inset: 0}\n");
        const string project = "printmark: 1\ntheme: [THEME]\nmetadata:\n  title: Guide\n  approver:\n    - {name: Pat Approver, role: Chair, company: Acme}\n    - {name: Sam Second}\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n";

        // Act
        using var none = Build(scratch, project.Replace("THEME", "none.yaml", StringComparison.Ordinal), out var noneResult);
        using var restated = Build(scratch, project.Replace("THEME", "restated.yaml", StringComparison.Ordinal), out var restatedResult);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(restatedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("N/A", none.AllText, StringComparison.Ordinal);
        Assert.Equal(none.Bytes, restated.Bytes);
    }

    /// <summary>
    ///     Proves that a document whose styles state no letter spacing has no character spacing at all in its pages, also when
    ///     the theme defines character styles that the document uses, and that a document with spacing has it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextFidelity_WithoutLetterSpacing_WritesNoCharacterSpacing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nFill [the field]{.label} in. A `code` span.\n\n```text\nlet x = 1;\n```\n");
        Write(scratch, "none.yaml", "printmark-theme: 1\nstyles:\n  spans:\n    label: {bold: true}\n");
        Write(scratch, "zero.yaml", "printmark-theme: 1\nstyles:\n  body: {letter-spacing: 0}\n  spans:\n    label: {bold: true, letter-spacing: 0pt}\n");
        Write(scratch, "spaced.yaml", "printmark-theme: 1\nstyles:\n  spans:\n    label: {bold: true, letter-spacing: 1pt}\n");

        // Act
        using var none = WithTheme(scratch, "none.yaml");
        using var zero = WithTheme(scratch, "zero.yaml");
        using var spaced = WithTheme(scratch, "spaced.yaml");

        // Assert
        Assert.DoesNotContain("Tc", none.Operators(0));
        Assert.DoesNotContain("Tc", zero.Operators(0));
        Assert.Contains("Tc", spaced.Operators(0));
        Assert.Equal(none.Bytes, zero.Bytes);
    }

    /// <summary>
    ///     Finds the samples folder of the repository by walking up from the test output folder.
    /// </summary>
    /// <returns>The path of the samples folder.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no samples folder is found: the sample project is the declared acceptance evidence of the test that
    ///     needs it, so its absence is a setup error and must fail the test instead of passing it silently.
    /// </exception>
    private static string RequireSamples()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Join(folder.FullName, "samples");
            if (File.Exists(Path.Join(candidate, "README.md")))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"The samples folder of the repository was not found above '{AppContext.BaseDirectory}'. "
            + "The sample project is the acceptance evidence of this test; run the tests from a checkout that contains the 'samples' folder.");
    }

    /// <summary>
    ///     Proves that the maintenance procedure sample compiles without any diagnostic above information into a file that
    ///     passes the accessibility checker and shows the features of the text fidelity work together: the approvals as
    ///     stacked signer blocks with underscore lines and anchors (on the cover and its continuation page, and on the
    ///     signatories page, eight signers in the part and the five approvers on the cover and the page after it), the
    ///     character styles in the header (a bold label) and in the footer (a span
    ///     in capitals), the first heading right under the rule of the header, and the titles of the contents entries at
    ///     the number gap of their level.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MaintenanceProcedureSample_Compile_ShowsTheTextFidelityFeatures()
    {
        // Arrange
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(RequireSamples(), "maintenance-procedure", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: no diagnostic above information and no finding of the accessibility checker
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: thirteen signer blocks (five approvers on the cover and the page after it, eight in the signatories part,
        // which takes the last two pages and repeats the heading of the group that it continues), their anchors, and no line
        // in the structure
        Assert.Equal(13, pdf.Elements.Count(e => e.Type == "Div"));
        Assert.Contains("Approvals (continued)", pdf.Text(1), StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("____", StringComparison.Ordinal));
        for (var n = 1; n <= 8; n++)
        {
            Assert.Contains($"\\s{n}\\", pdf.Text(pdf.PageCount - 2) + pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        }

        // Assert: the label of the header is bold, and the span of the footer is in capitals on every page
        Assert.Contains("Bold", LetterOf(pdf, 3, "Document:").FontName, StringComparison.Ordinal);
        Assert.All(Enumerable.Range(0, pdf.PageCount), page => Assert.Contains("UNCONTROLLED WHEN PRINTED", pdf.Text(page), StringComparison.Ordinal));

        // Assert: the first heading of the body starts at most the space before it (20 points) under the rule of the header
        var rule = pdf.Rectangles(3).Single(r => r.Height is > 0.7 and < 0.8 && r.Top < 100);
        Assert.InRange(pdf.Lines(3).First(line => line.Text.StartsWith("1 Overview", StringComparison.Ordinal)).Top - (rule.Top + rule.Height), 18, 21);

        // Assert: the contents titles start 30, 40, and 50 points after the number columns of their levels (14 points apart)
        Assert.Equal(72 + 30, Extent(pdf, 2, "Overview").Left, 0.6);
        Assert.Equal(72 + 14 + 40, Extent(pdf, 2, "Purpose and scope").Left, 0.6);
        Assert.Equal(72 + 28 + 50, Extent(pdf, 2, "Before you start").Left, 0.6);
    }
}
