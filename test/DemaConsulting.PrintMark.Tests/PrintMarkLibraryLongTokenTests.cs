using System.Text.RegularExpressions;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the breaking of long unbroken tokens (identifiers, test names, paths) in table cells and inline
///     code: they use only the public API and read the resulting PDF file back with the PDF library, checking where the
///     tokens break, that the page margins hold, that text extraction gives the original token back, the report of tables
///     that cannot fit, the theme switches, the accessibility and PDF/A checks, and the determinism of the output.
/// </summary>
public class PrintMarkLibraryLongTokenTests
{
    /// <summary>
    ///     A test name as the generated trace matrices of the DEMA repositories print it; it is far wider than a column.
    /// </summary>
    private const string LongTest = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";

    /// <summary>
    ///     A second test name of the same kind.
    /// </summary>
    private const string OtherTest = "PrintMarkCompiler_CompileProject_PdfA_FollowsProjectAndOptionsWin";

    /// <summary>
    ///     A requirement identifier that is wider than a narrow column.
    /// </summary>
    private const string LongRequirement = "PrintMark-Lib-UnsupportedConstructsStayVisible";

    /// <summary>
    ///     A trace matrix: requirement identifiers and test names side by side, too wide for the page unless the names
    ///     break.
    /// </summary>
    private const string TraceMatrix =
        "# Trace Matrix\n\n"
        + "| Requirement | Verified by | Also verified by | Result |\n"
        + "| --- | --- | --- | --- |\n"
        + "| " + LongRequirement + " | " + LongTest + " | " + OtherTest + " | Passed |\n"
        + "| PrintMark-Lib-TaggedPdf | " + OtherTest + " | " + LongTest + " | Passed |\n";

    /// <summary>
    ///     The width of the page in points (US Letter), for the checks of the margins.
    /// </summary>
    private const double PageWidth = 612;

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, CompileOptions? options, out CompileResult result) =>
        PdfReadback.Open(new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result));

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> with a theme given as YAML and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="themeYaml">The YAML of the theme without the version line.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback CompileThemed(string markdown, string themeYaml, out CompileResult result) =>
        PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { Themes = [new ThemeSource("theme.yaml", "printmark-theme: 1\n" + themeYaml)] })
            .Compile([new MarkdownSource("doc.md", markdown)], out result));

    /// <summary>
    ///     Proves the case that motivated the feature: a trace matrix with long test names, which gave the warning that the
    ///     columns are too narrow, now has no warning, keeps every line of the table inside the margins, breaks the names
    ///     at their natural points without a hyphen, and gives the names back unbroken when the text is extracted.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_TraceMatrix_FitsWithoutWarningAndExtractsUnbroken()
    {
        // Act
        using var pdf = Compile(TraceMatrix, null, out var result);

        // Assert: no report, nothing outside the margins, and the names are broken over several lines
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.DoesNotContain(lines, line => line.Text.Contains(LongTest, StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.StartsWith("PrintMarkLibrary_", StringComparison.Ordinal));

        // A broken name is drawn without a hyphen: the pieces of the lines join to the name
        var pieces = string.Concat(lines.Where(line => line.Text.Contains('_', StringComparison.Ordinal) || line.Text.Contains("Pdf", StringComparison.Ordinal)).Select(line => line.Text));
        Assert.DoesNotContain("-_", pieces, StringComparison.Ordinal);

        // Extraction gives every name whole, in reading order
        var text = pdf.FoldedAllText;
        Assert.Contains(LongRequirement + " " + LongTest + " " + OtherTest + " Passed", text, StringComparison.Ordinal);
        Assert.Contains("PrintMark-Lib-TaggedPdf " + OtherTest + " " + LongTest + " Passed", text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the breaks are at the natural points: a piece of a broken name ends after an underscore or before a
    ///     capital letter, never in the middle of a word, while a table that has room keeps its names whole.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_TableCell_BreaksAfterUnderscoresAndAtCamelCase()
    {
        // Act
        using var narrow = Compile(TraceMatrix, null, out _);
        using var roomy = Compile("| Test |\n| --- |\n| " + LongTest + " |\n", null, out var roomyResult);

        // Assert: in every column, a piece is followed by a piece that starts a new word (a capital letter) unless the
        // piece itself ends at an underscore or hyphen, so no word is ever cut in the middle
        var pieces = narrow.Lines(0)
            .Where(line => Regex.IsMatch(line.Text, "^[A-Za-z_-]+$", RegexOptions.None, TimeSpan.FromSeconds(5)))
            .GroupBy(line => Math.Round(line.Left))
            .ToList();
        Assert.NotEmpty(pieces);
        var checkedBreaks = 0;
        foreach (var column in pieces)
        {
            var ordered = column.OrderBy(line => line.Top).ToList();
            for (var i = 0; i + 1 < ordered.Count; i++)
            {
                checkedBreaks++;
                Assert.True(
                    ordered[i].Text.EndsWith('_') || ordered[i].Text.EndsWith('-') || char.IsUpper(ordered[i + 1].Text[0]),
                    $"'{ordered[i].Text}' breaks inside a word before '{ordered[i + 1].Text}'.");
            }
        }

        Assert.True(checkedBreaks >= 6);

        // A name that fits the column stays on one line
        Assert.DoesNotContain(roomyResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(roomy.Lines(0), line => line.Text == LongTest);
    }

    /// <summary>
    ///     Proves that a long identifier or path in inline code breaks at its natural points inside the margins, that the
    ///     text is extracted as written, and that the text around it is unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_InlineCode_BreaksInsideTheMarginsAndExtractsUnbroken()
    {
        // Arrange
        const string Path = "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Tables.cs";
        var markdown = $"The table layout lives in `{Path}` and in `{Path}` again, so a line must break inside the code text, as it is longer than the rest of the line allows for one entry.\n";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.All(pdf.Lines(0), line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.Contains($"The table layout lives in {Path} and in {Path} again, so a line must break", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a token that is wider than a whole line breaks at its natural points, never leaving a line that is
    ///     wider than the text area, and falls back to breaking anywhere when a piece between the natural points is still
    ///     wider than a line; extraction still gives the original.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_WiderThanALine_BreaksAnywhereAsLastResort()
    {
        // Arrange: a token without any natural point, far wider than the line
        var token = new string('W', 140);
        var markdown = $"Start `{token}` end\n";

        // Act
        using var pdf = Compile(markdown, null, out _);

        // Assert
        Assert.All(pdf.Lines(0), line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.True(pdf.Lines(0).Count > 2);
        Assert.Contains("Start " + token + " end", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the warning stays where the content truly cannot fit: too many columns that each need more than the
    ///     page even when the names break at their natural points.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_TruncatedByColumns_StillReportsWhenNothingCanFit()
    {
        // Arrange: ten columns of a word with no natural point
        var wide = new string('M', 30);
        var header = "| " + string.Join(" | ", Enumerable.Range(1, 10).Select(i => "C" + i)) + " |\n";
        var rule = "|" + string.Concat(Enumerable.Repeat(" --- |", 10)) + "\n";
        var row = "| " + string.Join(" | ", Enumerable.Repeat(wide, 10)) + " |\n";

        // Act
        using var pdf = Compile(header + rule + row, null, out var result);

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Contains("natural points", result.Diagnostics.Single(d => d.Code == DiagnosticCodes.TableTooNarrow).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the theme switches the breaking off for table cells, and that ordinary text breaks at natural points
    ///     once the typography switch is on.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_ThemeSwitches_ControlTableCellsInlineCodeAndText()
    {
        // Act: the table without breaking is squeezed as before; the typography switch gives ordinary text the same breaks
        using var off = CompileThemed(TraceMatrix, "styles:\n  table: {break-tokens: false}\n", out var offResult);
        using var on = Compile(TraceMatrix, null, out var onResult);
        var plain = $"Plain text with {LongTest}_{LongTest} in it.\n";
        using var textOn = CompileThemed(plain, "typography: {break-tokens: true}\n", out var textOnResult);

        // Assert
        Assert.Contains(offResult.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.DoesNotContain(onResult.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.DoesNotContain(textOnResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(textOn.Lines(0), line => line.Text.StartsWith("Library_", StringComparison.Ordinal));
        Assert.Contains("Plain text with " + LongTest + "_" + LongTest + " in it.", textOn.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output with broken tokens is the same for the same input, and that it stays a valid, accessible
    ///     PDF/A file.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    public void PrintMarkLibrary_LongTokens_Output_IsDeterministicAndPdfACompliant(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero) };

        // Act
        var first = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", TraceMatrix)], out var result);
        var second = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", TraceMatrix)], out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
    }
}
