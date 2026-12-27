using System.Globalization;
using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the structure of tables that run over page breaks (issue 77), compiled as a project with a table theme
///     and read back from the finished PDF file: a document of well-formed tables, some of them with rows that a page break
///     has to cut, gives no accessibility warning (PM0011), and every row has one cell for each column, in column order. All
///     text is generated.
/// </summary>
public class PrintMarkLibraryTableStructureTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Writes a table of generated rows with three columns (an identifier, a short text, and a long text of tokens
    ///     <c>w{row}x{n}</c>).
    /// </summary>
    /// <param name="rows">The number of body rows.</param>
    /// <param name="words">The number of tokens in the long text of every row.</param>
    /// <param name="longInMiddle">Whether the long text is in the middle column (<c>ID</c>, <c>Long</c>, <c>Short</c>).</param>
    /// <returns>The table in Markdown.</returns>
    private static string Table(int rows, int words, bool longInMiddle = false)
    {
        var text = new StringBuilder(longInMiddle ? "| ID | Long | Short |\n|---|---|---|\n" : "| ID | Short | Long |\n|---|---|---|\n");
        for (var r = 1; r <= rows; r++)
        {
            var longText = string.Join(' ', Enumerable.Range(0, words).Select(n => $"w{r}x{n}"));
            text.Append(CultureInfo.InvariantCulture, $"| R{r} | {(longInMiddle ? longText : $"S{r}")} | {(longInMiddle ? $"S{r}" : longText)} |\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Compiles a document with the theme of the issue (a table style with the vertical alignment given, a repeated header,
    ///     stripes, padding, and a width of 99 percent) under <c>--strict</c>, the way a build that fails on any warning does.
    /// </summary>
    /// <param name="markdown">The text of the only source file.</param>
    /// <param name="valign">The vertical alignment of the table cells.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, string valign, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        File.WriteAllText(
            Path.Join(scratch.Path, "t.theme.yaml"),
            $"printmark-theme: 1\nstyles:\n  table: {{valign: {valign}, repeat-header: true, stripe-fill: \"#EEEEEE\", padding: [3, 4.5], width: 99%}}\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: Guide\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result));
    }

    /// <summary>
    ///     Reads the cells of every table row of a file from its structure tree, in order.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The text of the cells of every row.</returns>
    private static List<List<string>> Rows(PdfReadback pdf)
    {
        var elements = pdf.Elements;
        var rows = new List<List<string>>();
        for (var i = 0; i < elements.Count; i++)
        {
            if (elements[i].Type == "TR")
            {
                var depth = elements[i].Depth;
                rows.Add([.. elements.Skip(i + 1).TakeWhile(element => element.Depth > depth).Where(element => element.Depth == depth + 1).Select(element => $"{element.Type}:{element.Text}")]);
            }
        }

        return rows;
    }

    /// <summary>
    ///     Proves the issue: well-formed tables of three tall rows (which a page break must cut) compile under <c>--strict</c>
    ///     with no diagnostic at all, whatever the vertical alignment, the file has no accessibility finding, and every row
    ///     has its three cells in column order across the page break.
    /// </summary>
    /// <param name="valign">The vertical alignment of the table cells.</param>
    [Theory]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void PrintMarkLibrary_TableStructure_RowsCutByPageBreak_CompileWithoutFindings(string valign)
    {
        // Arrange: three tables of three rows, each row taller than half a page (the long text in the last column, in the middle
        // column, and in the last column again), with text before and between them
        var markdown = "# Tables\n\nIntro.\n\n" + Table(3, 360) + "\nBetween.\n\n" + Table(3, 300, longInMiddle: true) + "\nAfter.\n\n" + Table(3, 360);

        // Act
        using var pdf = Compile(markdown, valign, out var result);

        // Assert: nothing reported (not a warning, which strict would make an error), several pages, no accessibility finding
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.AccessibilityFinding);
        Assert.True(pdf.PageCount >= 4, $"{pdf.PageCount} pages");
        Assert.Empty(pdf.AccessibilityIssues);

        // Every row of every table has three cells, in column order, and the long cell is whole
        var rows = Rows(pdf);
        Assert.Equal(12, rows.Count);
        Assert.All(rows, row => Assert.Equal(3, row.Count));
        for (var i = 0; i < rows.Count; i++)
        {
            if (i % 4 == 0)
            {
                continue;
            }

            // Table two (rows 5 to 7) has its long cell in the middle column
            var number = rows[i][0]["TD:R".Length..];
            var (shortAt, longAt) = i is > 4 and < 8 ? (2, 1) : (1, 2);
            Assert.Equal($"TD:S{number}", rows[i][shortAt]);
            Assert.StartsWith($"TD:w{number}x0 ", rows[i][longAt], StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a table with one row taller than a page (the shape of a long generated table) compiles without
    ///     findings under <c>--strict</c> for every vertical alignment, and that the row stays one row of three cells over
    ///     all its pages.
    /// </summary>
    /// <param name="valign">The vertical alignment of the table cells.</param>
    [Theory]
    [InlineData("top")]
    [InlineData("middle")]
    [InlineData("bottom")]
    public void PrintMarkLibrary_TableStructure_RowTallerThanPage_CompilesWithoutFindings(string valign)
    {
        // Arrange: a row of about 2.5 pages between short rows
        var markdown = "| ID | Short | Long |\n|---|---|---|\n| R0 | S0 | w0x0 w0x1 |\n"
            + string.Join('\n', Table(1, 1500).Split('\n').Skip(2).Where(line => line.Length > 0))
            + "\n| R2 | S2 | w2x0 w2x1 |\n";

        // Act
        using var pdf = Compile(markdown, valign, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(pdf.PageCount >= 3, $"{pdf.PageCount} pages");
        Assert.Empty(pdf.AccessibilityIssues);
        var rows = Rows(pdf);
        Assert.Equal(4, rows.Count);
        Assert.All(rows, row => Assert.Equal(3, row.Count));
        Assert.Equal(["TD:R1", "TD:S1"], rows[2].Take(2));
        Assert.EndsWith("w1x1499", rows[2][2], StringComparison.Ordinal);
    }
}
