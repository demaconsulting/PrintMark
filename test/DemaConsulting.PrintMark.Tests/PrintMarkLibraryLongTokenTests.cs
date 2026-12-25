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
    ///     The document of the issue (pipe table, delimiter dashes 3, 3, and 66): an ID column that the delimiter row makes far
    ///     narrower than its IDs, a column of identifiers, and a column of long text.
    /// </summary>
    private const string IssueBody =
        "# Requirements\n\n"
        + "| ID | Subsystem | Requirement |\n"
        + "| :--- | :--- | :-------------------------------------------------------------- |\n"
        + "| REQ-001 | pump_driver | The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it. |\n"
        + "| REQ-002 | pump_driver | The pump driver shall limit the commanded current to 12 A at all times during operation. |\n";

    /// <summary>
    ///     Proves the exact reproduction of the issue: the IDs <c>REQ-001</c> and <c>REQ-002</c> are drawn as one text line
    ///     each, beside their row, and not as <c>REQ-</c> over <c>001</c>; both rows are complete in the extracted text; the
    ///     compile reports nothing, and every line stays inside the margins. The theme switches (the table style and the
    ///     typography either way) do not change that, because a short token never breaks at a hyphen.
    /// </summary>
    /// <param name="themeYaml">The theme YAML, or an empty string for the default theme.</param>
    [Theory]
    [InlineData("")]
    [InlineData("styles:\n  table: {break-tokens: false}\n")]
    [InlineData("styles:\n  table: {break-tokens: true}\n")]
    [InlineData("typography: {break-tokens: false}\n")]
    [InlineData("typography: {break-tokens: true}\n")]
    public void PrintMarkLibrary_LongTokens_IssueReproduction_RequirementIdsStayWhole(string themeYaml)
    {
        // Act
        using var pdf = themeYaml.Length == 0 ? Compile(IssueBody, null, out var result) : CompileThemed(IssueBody, themeYaml, out result);

        // Assert: nothing reported, nothing outside the margins
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));

        // Assert: each ID starts the line of its row, with its subsystem after it, and is never split at the hyphen (a split ID
        // would give a line that starts with "REQ-" and a line that starts with the digits)
        foreach (var id in new[] { "REQ-001", "REQ-002" })
        {
            Assert.Single(lines, line => line.Text.StartsWith(id + " pump_driver ", StringComparison.Ordinal));
        }

        Assert.DoesNotContain(lines, line => line.Text.StartsWith("REQ- ", StringComparison.Ordinal) || line.Text.StartsWith("00", StringComparison.Ordinal));

        // Assert: both rows are complete in the extracted text
        var text = pdf.FoldedAllText;
        Assert.Contains("REQ-001 pump_driver The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it.", text, StringComparison.Ordinal);
        Assert.Contains("REQ-002 pump_driver The pump driver shall limit the commanded current to 12 A at all times during operation.", text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the keeping of short IDs next to the breaking of long names in the same table: the IDs of a trace matrix
    ///     with a 20-character ID and a 21-character one stay whole in a narrow column, while a name that is far wider than
    ///     its column still breaks at its natural points, as it did before.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongTokens_ShortIdsAndLongNamesInOneTable_IdsWholeNamesBroken()
    {
        // Arrange: IDs of 7 and 20 characters in front of test names that cannot fit their columns whole
        const string Twenty = "PrintMark-Lib-Pdf-ab"; // 20 characters
        var markdown = "| ID | Verified by | Also |\n| --- | --- | --- |\n"
            + "| REQ-001 | " + LongTest + " | " + OtherTest + " |\n"
            + "| " + Twenty + " | " + OtherTest + " | " + LongTest + " |\n";
        Assert.Equal(20, Twenty.Length);

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: no report; the short IDs are whole lines; the long names are broken into several lines each
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        Assert.Contains(lines, line => line.Text.StartsWith("REQ-001 ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.StartsWith(Twenty + " ", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Text.Contains(LongTest, StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.StartsWith("PrintMarkLibrary_", StringComparison.Ordinal));
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.Contains("REQ-001 " + LongTest + " " + OtherTest, pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output of the document of the issue is the same for the same input, and that it is a valid,
    ///     accessible PDF/A file (the tagged structure of the table is intact with the whole IDs).
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    public void PrintMarkLibrary_LongTokens_IssueDocument_IsDeterministicAndPdfAAndPdfUaValid(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero) };

        // Act
        var first = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", IssueBody)], out var result);
        var second = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", IssueBody)], out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Contains(pdf.Lines(0), line => line.Text.StartsWith("REQ-001 pump_driver ", StringComparison.Ordinal));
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
    }

    /// <summary>
    ///     Builds a pipe table of identical rows.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="cell">The text of every body cell.</param>
    /// <returns>The Markdown table.</returns>
    private static string Grid(int columns, string cell) =>
        "| " + string.Join(" | ", Enumerable.Range(1, columns).Select(i => "C" + i)) + " |\n"
        + "|" + string.Concat(Enumerable.Repeat("---|", columns)) + "\n"
        + "| " + string.Join(" | ", Enumerable.Repeat(cell, columns)) + " |\n";

    /// <summary>
    ///     Six columns of short IDs: too wide whole, wide enough at their hyphens.
    /// </summary>
    private static readonly string CrowdedIds = Grid(6, "SYS-REQ-0001234");

    /// <summary>
    ///     A table with a 200-character hash that no column can hold, next to a short ID and prose.
    /// </summary>
    private static readonly string HashTable =
        "| ID | Hash | Remarks |\n|--|-----|---|\n| REQ-001 | " + string.Concat(Enumerable.Repeat("0123456789abcdef", 12)) + "01234567 | The pump shall stop quickly. |\n";

    /// <summary>
    ///     Proves rung 1 of the break ladder: when the table has room, the IDs and the names stay whole on one line each and
    ///     nothing is reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_RoomForEverything_IdsAndNamesWhole()
    {
        // Act
        using var pdf = Compile("| ID | Name |\n|---|---|\n| REQ-001 | Short_Name |\n| REQ-002 | Other_Name |\n", null, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(pdf.Lines(0), line => line.Text == "REQ-001 Short_Name");
        Assert.Contains(pdf.Lines(0), line => line.Text == "REQ-002 Other_Name");
    }

    /// <summary>
    ///     Proves rung 3: a long test name in a crowded table breaks at its natural points and never between a hyphen and a
    ///     digit, with no report, and extraction gives the name whole.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_LongTestName_BreaksAtNaturalPointsNeverBeforeADigit()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_TableLayout_LongTestNameLadder-001_StaysReadable";
        var markdown = Grid(4, Name);

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.DoesNotContain(lines, line => line.Text.Contains(Name, StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Text.Split(' ').Any(piece => piece.EndsWith('-')));
        Assert.Contains(lines, line => line.Text.Contains("Ladder-001", StringComparison.Ordinal));
        Assert.Contains(string.Join(' ', Enumerable.Repeat(Name, 4)), pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves rung 4: a crowded table of short IDs breaks them at their hyphens before any character break, without a
    ///     report, and extraction gives every ID whole.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_CrowdedTable_ShortIdsBreakAtTheirHyphenBeforeAnyCharacterBreak()
    {
        // Act
        using var pdf = Compile(CrowdedIds, null, out var result);

        // Assert: nothing reported; every drawn piece is a part of the ID that ends at a hyphen or is the digits
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        var pieces = lines.SelectMany(line => line.Text.Split(' ')).Where(piece => piece.Contains("-", StringComparison.Ordinal) || piece.StartsWith("000", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(pieces);
        Assert.All(pieces, piece => Assert.Contains(piece, new[] { "SYS-", "REQ-", "SYS-REQ-", "0001234" }));
        Assert.Contains(string.Join(' ', Enumerable.Repeat("SYS-REQ-0001234", 6)), pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves rung 5: a 200-character hash breaks between characters with exactly one warning, the short ID and the
    ///     prose of the same table stay whole, nothing leaves the margins, and extraction gives the hash whole.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_TwoHundredCharacterHash_CharacterBreaksWithPm0027()
    {
        // Arrange
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdef", 12)) + "01234567";

        // Act
        using var pdf = Compile(HashTable, null, out var result);

        // Assert
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("between characters", report.Message, StringComparison.Ordinal);
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        Assert.Contains(lines, line => line.Text.StartsWith("REQ-001 ", StringComparison.Ordinal));
        Assert.Contains("REQ-001 " + hash + " The pump shall stop quickly.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>table.break-tokens: false</c> skips the natural and hyphen rungs: the crowded table of IDs, which
    ///     breaks at its hyphens with the default, is broken between characters and reported, nothing leaves the margins, and
    ///     extraction still gives the IDs whole.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_BreakTokensFalse_SkipsNaturalAndHyphenRungs()
    {
        // Act
        using var pdf = CompileThemed(CrowdedIds, "styles:\n  table: {break-tokens: false}\n", out var result);

        // Assert
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.All(pdf.Lines(0), line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));

        // Nothing is dropped: every character of every cell is drawn
        var drawn = pdf.Letters(0).Count(letter => !string.IsNullOrWhiteSpace(letter.Text) && letter.MarkedContent?.Tag?.Value != "Artifact");
        Assert.Equal((6 * "SYS-REQ-0001234".Length) + Enumerable.Range(1, 6).Sum(i => ("C" + i).Length), drawn);
    }

    /// <summary>
    ///     Proves that a short token with an underscore, a dot, a slash, a colon, or a camelCase boundary stays whole at
    ///     every separator when the table has room (rung 3), and that a crowded table breaks such an ID at its separators
    ///     before any character break, without a report (rung 4), with the whole ID in the extracted text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_ShortIdsWithAnySeparator_WholeWithRoomAndBrokenAtSeparatorsWhenCrowded()
    {
        // Arrange
        const string Room = "SYS_REQ-001 pump.driver src/main key:value camelCaseId";
        var crowded = Grid(8, "SYS_REQ-001");

        // Act
        using var roomy = Compile("| A | B | C | D | E |\n|---|---|---|---|---|\n| " + Room.Replace(' ', '|') + " |\n", null, out var roomyResult);
        using var tight = Compile(crowded, null, out var tightResult);

        // Assert: with room every ID is one piece of text on one line
        Assert.DoesNotContain(roomyResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(roomy.Lines(0), line => line.Text == Room);

        // Assert: crowded, nothing is reported and every drawn piece ends at a natural point of the ID
        Assert.DoesNotContain(tightResult.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var lines = tight.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        var pieces = lines.SelectMany(line => line.Text.Split(' ')).Where(piece => piece.StartsWith("SYS", StringComparison.Ordinal) || piece.StartsWith("REQ", StringComparison.Ordinal) || piece.StartsWith("001", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(pieces);
        Assert.DoesNotContain("SYS_REQ-001", pieces);
        Assert.All(pieces, piece => Assert.Contains(piece, new[] { "SYS_", "REQ-", "SYS_REQ-", "001" }));
        Assert.Contains(string.Join(' ', Enumerable.Repeat("SYS_REQ-001", 8)), tight.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(tight.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>table.break-tokens: false</c> switches off the extra rules of PrintMark, not the standard Unicode
    ///     (UAX #14) wrap after a hyphen: a long hyphenated word of a crowded table wraps after its hyphens but never
    ///     between a hyphen and a digit, and nothing leaves the margins.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_BreakTokensFalse_KeepsTheStandardWrapAfterAHyphenNeverBeforeADigit()
    {
        // Arrange
        const string Word = "alpha-bravo-charlie-delta-2024-foxtrot-golf-hotel";

        // Act
        using var pdf = CompileThemed(Grid(3, Word), "styles:\n  table: {break-tokens: false}\n", out _);

        // Assert
        var lines = pdf.Lines(0);
        Assert.All(lines, line => Assert.InRange(line.Right, 0, PageWidth - 72 + 0.5));
        var pieces = lines.SelectMany(line => line.Text.Split(' ')).ToList();
        Assert.Contains(pieces, piece => piece.EndsWith('-'));
        Assert.DoesNotContain(pieces, piece => piece.EndsWith("delta-", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Text.Contains(Word, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a token that wraps at its hyphens in a style that does not break tokens is extracted whole: the crowded
    ///     table of long hyphenated words (<c>table.break-tokens: false</c>), with and without a hyphen before a digit, wraps
    ///     after hyphens, keeps every real hyphen, and gives the original token back with no space added at a break.
    /// </summary>
    /// <param name="word">The token.</param>
    [Theory]
    [InlineData("alpha-bravo-charlie-delta-echo")]
    [InlineData("alpha-bravo-charlie-delta-2024-foxtrot-golf-hotel")]
    public void PrintMarkLibrary_Ladder_BreakTokensFalse_HyphenWrappedTokenExtractsWholeInATableCell(string word)
    {
        // Act
        using var pdf = CompileThemed(Grid(8, word), "styles:\n  table: {break-tokens: false}\n", out _);

        // Assert: the token did wrap at a hyphen (it is not on one line), and never right before a digit
        var lines = pdf.Lines(0);
        Assert.DoesNotContain(lines, line => line.Text.Contains(word, StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.Contains("alpha-", StringComparison.Ordinal) || line.Text.EndsWith('-'));
        Assert.DoesNotContain(lines, line => line.Text.EndsWith("delta-", StringComparison.Ordinal) && word.Contains("delta-2024", StringComparison.Ordinal));

        // Assert: extraction gives the original token, every real hyphen kept, no space added where a line broke
        Assert.Contains(string.Join(' ', Enumerable.Repeat(word, 8)), pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the same for ordinary text, where <c>typography.break-tokens</c> is off by default: a long hyphenated token
    ///     wider than a line wraps after hyphens and is extracted whole, in the default theme and with the switch set.
    /// </summary>
    /// <param name="themeYaml">The theme, or empty for the default theme.</param>
    [Theory]
    [InlineData("")]
    [InlineData("typography: {break-tokens: false}\n")]
    public void PrintMarkLibrary_Ladder_BreakTokensFalse_HyphenWrappedTokenExtractsWholeInProse(string themeYaml)
    {
        // Arrange
        const string Token = "alpha-bravo-charlie-delta-echo-foxtrot-golf-hotel-india-kilo-lima-mike-november-oscar-papa-quebec-romeo-sierra-tango-uniform";
        var markdown = "See " + Token + " end.\n";

        // Act
        using var pdf = themeYaml.Length == 0 ? Compile(markdown, null, out var result) : CompileThemed(markdown, themeYaml, out result);

        // Assert: the token wrapped after a hyphen, and the text is the one that was written
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var lines = pdf.Lines(0);
        Assert.DoesNotContain(lines, line => line.Text.Contains(Token, StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.EndsWith('-'));
        Assert.Contains("See " + Token + " end.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a token that wraps at an en or em dash is extracted whole, with no space added at the break, in a table
    ///     cell, whether or not the style breaks tokens: the dash always is a place to break, and extraction gives the
    ///     original token back.
    /// </summary>
    /// <param name="dash">The dash character.</param>
    /// <param name="breakTokens">The value of <c>table.break-tokens</c>.</param>
    [Theory]
    [InlineData("\u2013", false)]
    [InlineData("\u2013", true)]
    [InlineData("\u2014", false)]
    [InlineData("\u2014", true)]
    public void PrintMarkLibrary_Ladder_DashWrappedTokenExtractsWholeInATableCell(string dash, bool breakTokens)
    {
        // Arrange
        var word = string.Join(dash, "alpha", "bravo", "charlie", "delta", "echo", "foxtrot");
        var theme = "styles:\n  table: {break-tokens: " + (breakTokens ? "true" : "false") + "}\n";

        // Act
        using var pdf = CompileThemed(Grid(8, word), theme, out _);

        // Assert: the token wrapped (no line holds it whole), and extraction gives it back exactly, with no added space
        Assert.DoesNotContain(pdf.Lines(0), line => line.Text.Contains(word, StringComparison.Ordinal));
        Assert.Contains(string.Join(' ', Enumerable.Repeat(word, 8)), pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain(dash + " ", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the same for ordinary text: a long token with en or em dashes wider than a line wraps at a dash and is
    ///     extracted exactly as written, for both values of <c>typography.break-tokens</c>.
    /// </summary>
    /// <param name="dash">The dash character.</param>
    /// <param name="breakTokens">The value of <c>typography.break-tokens</c>.</param>
    [Theory]
    [InlineData("\u2013", false)]
    [InlineData("\u2013", true)]
    [InlineData("\u2014", false)]
    [InlineData("\u2014", true)]
    public void PrintMarkLibrary_Ladder_DashWrappedTokenExtractsWholeInProse(string dash, bool breakTokens)
    {
        // Arrange
        var token = string.Join(dash, "alpha", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel", "india", "kilo", "lima", "mike", "november", "oscar", "papa", "quebec", "romeo", "sierra", "tango", "uniform");
        var markdown = "See " + token + " end.\n";
        var theme = "typography: {break-tokens: " + (breakTokens ? "true" : "false") + "}\n";

        // Act
        using var pdf = CompileThemed(markdown, theme, out var result);

        // Assert: the token wrapped, and the text is the one that was written
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(pdf.Lines(0), line => line.Text.Contains(token, StringComparison.Ordinal));
        Assert.Contains("See " + token + " end.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     The table of forty columns: far too many for one character per line at the table text size.
    /// </summary>
    private static readonly string FortyColumns = Grid(40, "WWWWWWWWWW");

    /// <summary>
    ///     Proves the glyph floor: forty columns are scaled down until one character per line fits, with the distinct warning,
    ///     a valid PDF/UA structure, glyphs that stay inside their cells (no two letters of one line overlap) and inside the
    ///     margins, a text size below the normal one, and every character still in the extracted text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Ladder_FortyColumns_ScalesTextAndReportsFloorMessage()
    {
        // Act
        using var pdf = Compile(FortyColumns, null, out var result);

        // Assert: the distinct warning
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("the table cannot fit one character per line in every column; text is scaled", report.Message, StringComparison.Ordinal);
        Assert.Contains("landscape", report.Message, StringComparison.Ordinal);

        // Assert: valid structure, the text is smaller than the 9.5 point table text, glyphs are inside the margins
        Assert.Empty(pdf.AccessibilityIssues);
        var letters = pdf.Letters(0).Where(letter => !string.IsNullOrWhiteSpace(letter.Text) && letter.MarkedContent?.Tag?.Value != "Artifact").ToList();
        Assert.NotEmpty(letters);
        Assert.All(letters, letter => Assert.True(letter.FontSize < 9.5, $"{letter.FontSize}"));
        Assert.All(letters, letter => Assert.InRange(letter.Bounds.Left, 72 - 0.5, PageWidth - 72 + 0.5));
        Assert.All(letters, letter => Assert.InRange(letter.Bounds.Right, 72 - 0.5, PageWidth - 72 + 0.5));

        // Assert: no glyph overflows into a neighbor: on one line the boxes of the letters never overlap
        foreach (var line in letters.GroupBy(letter => Math.Round(letter.Origin.Y, 1)))
        {
            var ordered = line.OrderBy(letter => letter.Bounds.Left).ToList();
            for (var i = 0; i + 1 < ordered.Count; i++)
            {
                Assert.True(ordered[i].Bounds.Right <= ordered[i + 1].Bounds.Left + 0.05, $"'{ordered[i].Text}' overlaps '{ordered[i + 1].Text}'");
            }
        }

        // Assert: nothing dropped
        var text = pdf.FoldedAllText;
        Assert.Contains(string.Join(' ', Enumerable.Range(1, 40).Select(i => "C" + i)), text, StringComparison.Ordinal);
        Assert.Contains(string.Join(' ', Enumerable.Repeat("WWWWWWWWWW", 40)), text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the documents of the break ladder (crowded IDs, the hash, the forty columns) are the same for the same
    ///     input and are valid, accessible PDF/A files.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    public void PrintMarkLibrary_Ladder_Output_IsDeterministicAndPdfAAndPdfUaValid(PdfALevel level)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, AttachSources = false, CreationDate = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero) };

        foreach (var markdown in new[] { CrowdedIds, HashTable, FortyColumns })
        {
            // Act
            var first = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out var result);
            var second = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _);
            using var pdf = PdfReadback.Open(first);

            // Assert
            Assert.Equal(first, second);
            Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
            Assert.Empty(pdf.AccessibilityIssues);
            Assert.Empty(PdfAChecker.Check(pdf.Document));
        }
    }
}
