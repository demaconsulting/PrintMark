using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the keys <c>header-align</c> and <c>align</c> of the style <c>table</c>: the reproduction of issue 86
///     compiled as a project and read back from the finished PDF file, the precedence of the Markdown alignment of a column
///     over <c>align</c> and of <c>header-align</c> over both for the header, the revision table, the file of a theme that
///     states only the default alignment (which does not change by a byte), and a word that is not an alignment.
/// </summary>
public class PrintMarkLibraryTableAlignTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string FillTheme = "styles:\n  table: {width: auto, header-fill: \"#0066C6\", header-color: \"#FFFFFF\", header-bold: true";

    private const string Repro = "| Name | Value |\n| --- | --- |\n| a | 1 |\n| a much longer name | a much longer value |\n";

    private const string Matrix =
        "| H1 | H2 | H3 | H4 |\n|:---:|---:|:---|---|\n| a1 | a2 | a3 | a4 |\n| wide cell one | wide cell two | wide cell three | wide cell four |\n";

    private const string RevisionProject =
        "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: Guide\n"
        + "  revisions:\n    - {version: A, description: First}\n    - {version: Rev 22, description: Second change of the text}\n"
        + "parts:\n  - {id: body, files: [a.md]}\n  - {id: rev, kind: revisions, start: next}\n";

    private static PrintMarkProject Load(ScratchDirectory scratch, string project, string theme, string? body, bool strict)
    {
        if (body is not null)
        {
            File.WriteAllText(Path.Join(scratch.Path, "a.md"), body);
        }

        File.WriteAllText(Path.Join(scratch.Path, "t.theme.yaml"), "printmark-theme: 1\n" + theme);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), project);
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
    }

    private static byte[] Compile(string markdown, string theme, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var project = Load(scratch, "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: Guide\nfiles: [a.md]\n", theme, markdown, true);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result);
    }

    /// <summary>
    ///     Reads the cells of the first page: the letters of one baseline, cut where two inked letters are further apart than a
    ///     word space (the padding of two cells is wider), as lines with the extent of their ink.
    /// </summary>
    private static Dictionary<string, ReadLine> Cells(PdfReadback pdf, int page = 0)
    {
        const double cellGap = 6;
        var height = pdf.Document.Pages[page].MediaBox.Height;
        var cells = new Dictionary<string, ReadLine>();
        var text = new System.Text.StringBuilder();
        double left = 0, right = 0, bottom = double.NaN, size = 0;
        var started = false;

        void Flush()
        {
            if (started)
            {
                cells[text.ToString().Trim()] = new ReadLine(text.ToString().Trim(), left, right, 0, bottom, size, string.Empty);
            }

            text.Clear();
            started = false;
        }

        foreach (var letter in pdf.Letters(page))
        {
            var letterBottom = height - letter.Bounds.Bottom;
            var inked = !string.IsNullOrWhiteSpace(letter.Text);
            if (started && (Math.Abs(letterBottom - bottom) > 3 || (inked && letter.Bounds.Left - right > cellGap)))
            {
                Flush();
            }

            if (inked)
            {
                if (!started)
                {
                    (left, bottom, size, started) = (letter.Bounds.Left, letterBottom, letter.FontSize, true);
                }

                right = letter.Bounds.Right;
            }

            if (started)
            {
                text.Append(letter.Text);
            }
        }

        Flush();
        return cells;
    }

    private static ReadLine Line(PdfReadback pdf, string text, int page = 0) => Cells(pdf, page)[text];

    private static string Where(ReadLine cell, ReadLine widest)
    {
        if (Math.Abs(cell.Left - widest.Left) < 0.5)
        {
            return "left";
        }

        if (Math.Abs(cell.Right - widest.Right) < 0.5)
        {
            return "right";
        }

        return Math.Abs(((cell.Left + cell.Right) / 2) - ((widest.Left + widest.Right) / 2)) < 0.5 ? "center" : "elsewhere";
    }

    /// <summary>
    ///     Proves the reproduction of issue 86, compiled with --strict: the table with the header fill theme and
    ///     <c>header-align: center</c> has its header cells centered over their columns and its data cells left aligned, the
    ///     file passes the accessibility check, and the same theme without the key has left aligned header cells.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableAlign_Issue86Repro_CentersTheHeaderCells()
    {
        // Arrange / Act
        var centered = Compile(Repro, FillTheme + ", header-align: center}\n", out var result);
        var plain = Compile(Repro, FillTheme + "}\n", out var plainResult);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(centered);
        using var before = PdfReadback.Open(plain);

        // Assert: before the key the header cells start where the data cells start; with it they are centered
        Assert.Equal("left", Where(Line(before, "Name"), Line(before, "a much longer name")));
        Assert.Equal("left", Where(Line(before, "Value"), Line(before, "a much longer value")));
        Assert.Equal("center", Where(Line(pdf, "Name"), Line(pdf, "a much longer name")));
        Assert.Equal("center", Where(Line(pdf, "Value"), Line(pdf, "a much longer value")));
        Assert.Equal("left", Where(Line(pdf, "a"), Line(pdf, "a much longer name")));
        Assert.Equal("left", Where(Line(pdf, "1"), Line(pdf, "a much longer value")));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the precedence in the finished file: a column that the Markdown aligns keeps its alignment for its data
    ///     cells whatever <c>align</c> says, a column without a marker takes <c>align</c>, and <c>header-align</c> moves every
    ///     header cell, including those of the aligned columns.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableAlign_Precedence_MarkdownWinsForDataAndHeaderAlignForHeaders()
    {
        // Arrange / Act
        var bytes = Compile(Matrix, "styles:\n  table: {width: auto, align: right, header-align: center}\n", out var result);
        var dataOnly = Compile(Matrix, "styles:\n  table: {width: auto, align: right}\n", out var dataOnlyResult);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.True(dataOnlyResult.Success);
        using var pdf = PdfReadback.Open(bytes);
        using var data = PdfReadback.Open(dataOnly);
        string[] wide = ["wide cell one", "wide cell two", "wide cell three", "wide cell four"];

        // Assert: data cells: centered, right, left (explicit), and right (align)
        Assert.Equal(["center", "right", "left", "right"], Enumerable.Range(1, 4).Select(c => Where(Line(pdf, $"a{c}"), Line(pdf, wide[c - 1]))));

        // Assert: every header cell is centered with header-align, and follows its data column without it
        Assert.Equal(["center", "center", "center", "center"], Enumerable.Range(1, 4).Select(c => Where(Line(pdf, $"H{c}"), Line(pdf, wide[c - 1]))));
        Assert.Equal(["center", "right", "left", "right"], Enumerable.Range(1, 4).Select(c => Where(Line(data, $"H{c}"), Line(data, wide[c - 1]))));
    }

    /// <summary>
    ///     Proves that the revision table takes the keys: the column that states <c>align: right</c> wins over <c>align</c> of
    ///     the table style for its data cells, the column that states nothing takes <c>align</c>, and <c>header-align</c>
    ///     centers the header cells of both.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableAlign_RevisionTable_ColumnAlignWinsAndUnsetFollowsTheStyle()
    {
        // Arrange
        const string theme =
            "revisions:\n  columns: [{field: version, header: Rev, width: 1, align: right}, {field: description, header: Change, width: 1}]\n"
            + "styles:\n  table: {align: center, header-align: left}\n";

        // Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var project = Load(scratch, RevisionProject, theme, "Text.\n", true);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal("right", Where(Line(pdf, "A", 1), Line(pdf, "Rev 22", 1)));
        Assert.Equal("center", Where(Line(pdf, "First", 1), Line(pdf, "Second change of the text", 1)));

        // Assert: header-align left puts both headers at the left padding of their columns
        Assert.True(Line(pdf, "Rev", 1).Left < Line(pdf, "Rev 22", 1).Left);
        Assert.True(Line(pdf, "Change", 1).Left < Line(pdf, "First", 1).Left);
    }

    /// <summary>
    ///     Proves that the file of a theme does not change by a byte when it states the alignment that every cell has by
    ///     default (<c>align: left</c> and <c>header-align: left</c>) for a table with columns that carry no marker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TableAlign_DefaultsRestated_IsByteIdenticalToNoKeys()
    {
        // Arrange
        const string markdown = "| Fruit | Weight |\n|---|---|\n| Pippin | 120 |\n| Gala | 95 |\n";

        // Act
        var none = Compile(markdown, FillTheme + "}\n", out var noneResult);
        var restated = Compile(markdown, FillTheme + ", align: left, header-align: left}\n", out var restatedResult);

        // Assert
        Assert.True(noneResult.Success);
        Assert.True(restatedResult.Success);
        Assert.Equal(none, restated);
    }

    /// <summary>
    ///     Proves that a word that is not left, center, or right is the project file problem PM0012 naming the key: a warning
    ///     that strict mode turns into an error.
    /// </summary>
    /// <param name="strict">Whether the project is loaded in strict mode.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkLibrary_TableAlign_BadWord_IsPM0012AndFailsStrict(bool strict)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");

        // Act
        var project = Load(scratch, "printmark: 1\ntheme: [t.theme.yaml]\nmetadata: {title: Guide}\nfiles: [a.md]\n", "styles:\n  table: {header-align: justify}\n", Repro, strict);

        // Assert
        var problem = Assert.Single(project.Diagnostics, d => d.Message.Contains("'header-align'", StringComparison.Ordinal));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, problem.Code);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.True(project.HasErrors);
    }
}
