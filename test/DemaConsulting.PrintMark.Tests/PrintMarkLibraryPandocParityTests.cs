using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the Pandoc constructs that used to print as text or merge into paragraphs: fancy ordered lists,
///     heading attributes, page breaks, line blocks, and bracketed spans with attributes. Like the other system tests they
///     use only the public API and read the PDF file back, without knowing the stages.
/// </summary>
public class PrintMarkLibraryPandocParityTests
{
    /// <summary>
    ///     A document that holds every construct once.
    /// </summary>
    private const string EveryConstruct = """
        # Preface {-}

        Intro text with [a styled word]{style="color:red"} inside.

        # Chapter One

        (a) first letter item
        (b) second letter item
        (c) third letter item

        iv. fourth roman item
        v. fifth roman item

        #. automatic one
        #. automatic two

        \newpage

        ## Section {.unnumbered}

        | Line one of the block
        |   Indented line two
        | Line three

        <pagebreak/>

        # Hidden Chapter {.unlisted}

        Last words.
        """;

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
    ///     Proves that the markers of fancy lists are printed as the Pandoc style says, in the structure of a list.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FancyLists_PrintTheirMarkersInTheListStructure()
    {
        // Act
        using var pdf = Compile(EveryConstruct, null, out var result);

        // Assert: letters in parentheses, roman numerals counted on from iv, automatic numbers; labels sit in Lbl elements
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var labels = pdf.Elements.Where(element => element.Type == "Lbl").Select(element => element.Text).ToArray();
        Assert.Equal(["(a)", "(b)", "(c)", "iv.", "v.", "1.", "2."], labels);
        Assert.Equal(3, pdf.Elements.Count(element => element.Type == "L"));
        Assert.Equal(7, pdf.Elements.Count(element => element.Type == "LI"));
        Assert.Contains("first letter item", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the attribute block of a heading is not printed, an unnumbered heading takes no number, and an unlisted
    ///     heading is not in the contents but is a bookmark.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingAttributes_AreNotPrintedAndControlNumberAndContents()
    {
        // Arrange: a contents part, numbered headings, and a document with attributes
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nheading-numbers: {enabled: true}\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), EveryConstruct);
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler().Compile(loaded, out var result));

        // Assert: no attribute text anywhere, numbers only on the numbered heading, the unlisted one only in the outline
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain("{-}", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("{.", pdf.AllText, StringComparison.Ordinal);
        var contents = pdf.Text(0);
        Assert.Contains("Preface", contents, StringComparison.Ordinal);
        Assert.Contains("1 Chapter One", contents.Replace('\u00A0', ' '), StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Chapter", contents, StringComparison.Ordinal);
        var outline = pdf.Document.Outline.Descendants().Select(item => item.Title).ToArray();
        Assert.Contains("Preface", outline);
        Assert.Contains("1 Chapter One", outline);
        Assert.Contains("2 Hidden Chapter", outline);
        Assert.Contains("Section", outline);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that page breaks start new pages and that the marker text is not printed.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageBreaks_StartNewPages()
    {
        // Arrange: the same text with and without the breaks
        var without = EveryConstruct.Replace("\\newpage", string.Empty, StringComparison.Ordinal).Replace("<pagebreak/>", string.Empty, StringComparison.Ordinal);

        // Act
        using var broken = Compile(EveryConstruct, null, out var result);
        using var plain = Compile(without, null, out _);

        // Assert: two breaks make three pages out of one; the page starts with the text that follows each break
        Assert.True(result.Success);
        Assert.Equal(1, plain.PageCount);
        Assert.Equal(3, broken.PageCount);
        Assert.DoesNotContain("newpage", broken.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("pagebreak", broken.AllText, StringComparison.Ordinal);
        Assert.StartsWith("Section", broken.Text(1).TrimStart(), StringComparison.Ordinal);
        Assert.StartsWith("Hidden Chapter", broken.Text(2).TrimStart(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a line block keeps its lines and the indent, without the bars.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LineBlocks_KeepTheirLines()
    {
        // Act
        using var pdf = Compile("| Line one\n|   Indented two\n| Line three\n", null, out var result);

        // Assert: three lines under each other, no bar, the second one moved right
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain("|", pdf.AllText, StringComparison.Ordinal);
        var lines = pdf.Lines(0).Where(line => line.Text.Contains("Line", StringComparison.Ordinal) || line.Text.Contains("Indented", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, lines.Count);
        Assert.True(lines[0].Top < lines[1].Top && lines[1].Top < lines[2].Top);
        Assert.True(lines[1].Left > lines[0].Left + 1);
        Assert.Equal(lines[0].Left, lines[2].Left, 3);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a span with a style attribute prints its words only and reports an information, not a failure.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SpanAttributes_PrintTheTextAndReportInformation()
    {
        // Arrange: a strict project
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\nfiles: [a.md]\n");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "Some [red words]{style=\"color:red\"} here.\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler().Compile(loaded, out var result));

        // Assert: the words only; PM0051 is information and does not fail a strict build
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Contains("Some red words here.", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("style", pdf.AllText, StringComparison.Ordinal);
        var info = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PandocAttributeIgnored);
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
    }

    /// <summary>
    ///     Proves that a document with every construct is accessible and that two compilations give the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocConstructs_AreAccessibleAndDeterministic()
    {
        // Arrange
        var options = new CompileOptions { CreationDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), NumberHeadings = true };

        // Act
        using var first = Compile(EveryConstruct, options, out _);
        using var second = Compile(EveryConstruct, options, out _);

        // Assert
        Assert.Empty(first.AccessibilityIssues);
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     A document that holds a simple table with a caption, a multiline table, and a headerless table.
    /// </summary>
    private const string EveryTable = """
        # Tables

          Name   Qty   Note
        -------- ---- ------
        Apples    12   red
        Pears      3   green

        Table: Fruit in stock

        -----------------------
         Id   Description
        ---- ------------------
         1    First line of
              the description

         2    Short
        -----------------------

        ------- -------
        first    second
        third    fourth
        ------- -------
        """;

    /// <summary>
    ///     Proves that simple, multiline, and headerless tables are real tables in the structure, with header cells as
    ///     <c>TH</c> and the other cells as <c>TD</c>, and that the table-like lines are not printed as text or headings.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocTables_RenderAsRealTables()
    {
        // Act
        using var pdf = Compile(EveryTable, null, out var result);

        // Assert: three tables; five header cells (3 and 2); fourteen body cells (6, 4, and 4); eight rows
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, pdf.Elements.Count(element => element.Type == "Table"));
        Assert.Equal(8, pdf.Elements.Count(element => element.Type == "TR"));
        Assert.Equal(5, pdf.Elements.Count(element => element.Type == "TH"));
        Assert.Equal(14, pdf.Elements.Count(element => element.Type == "TD"));
        Assert.Equal(["Name", "Qty", "Note", "Id", "Description"], pdf.Elements.Where(element => element.Type == "TH").Select(element => element.Text));
        Assert.Single(pdf.Elements, element => element.Type == "H1");
        Assert.Contains("the description", PdfReadback.Fold(pdf.AllText), StringComparison.Ordinal);
        Assert.DoesNotContain("---", pdf.AllText, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, element => element.Type == "Caption" && element.Text.Contains("Fruit in stock", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the alignment that the header text states and the widths that the dashes of a multiline table give can
    ///     be seen in the positions of the text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocTables_AlignmentAndWidthsAreVisible()
    {
        // Arrange: a table whose second column is right aligned, and a multiline table whose first column is a fifth of the width
        var aligned = "Item".PadRight(7) + "Qty".PadLeft(5) + "\n------ -----\n" + "apple".PadRight(7) + "12".PadLeft(5) + "\n" + "fig".PadRight(7) + "3".PadLeft(5) + "\n";
        const string wide = "-----------------------\n Id   Description\n---- ------------------\n 1    First\n\n 2    Second\n-----------------------\n";

        // Act
        using var alignedPdf = Compile(aligned, null, out _);
        using var widePdf = Compile(wide, null, out _);

        // Assert: the numbers end at the same place; the second column starts far to the right of the first
        var letters = alignedPdf.Letters(0);
        var twelve = letters.Single(letter => letter.Text == "2");
        var three = letters.Single(letter => letter.Text == "3");
        Assert.Equal(twelve.Bounds.Right, three.Bounds.Right, 0.5);
        var wideLetters = widePdf.Letters(0);
        var gap = wideLetters.First(letter => letter.Text == "D").Bounds.Left - wideLetters.First(letter => letter.Text == "I").Bounds.Left;
        Assert.True(gap > 60, $"The second column starts {gap} points after the first.");
    }

    /// <summary>
    ///     Proves that a document with every table form is accessible and that two compilations give the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocTables_AreAccessibleAndDeterministic()
    {
        // Arrange
        var options = new CompileOptions { CreationDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero) };

        // Act
        using var first = Compile(EveryTable, options, out _);
        using var second = Compile(EveryTable, options, out _);

        // Assert
        Assert.Empty(first.AccessibilityIssues);
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves that table-like text that fits no form is reported, as a warning, and as an error that fails a strict build.
    /// </summary>
    /// <param name="strict">Whether the project is strict.</param>
    /// <param name="success">Whether the build is expected to succeed.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void PrintMarkLibrary_PandocTablesNotRecognized_AreReportedAndFailStrict(bool strict, bool success)
    {
        // Arrange: a header and dashes without a row, in a project
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), $"printmark: 1\nstrict: {(strict ? "true" : "false")}\nfiles: [a.md]\n");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "Intro\n\n  A    B\n----- ----\n\nAfter\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler().Compile(loaded, out var result));

        // Assert: PM0050 is reported either way; it is an error only when strict, and the text is not a heading or a table
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PandocTableNotRecognized);
        Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, report.Severity);
        Assert.Equal(success, result.Success);
        Assert.DoesNotContain(pdf.Elements, element => element.Type is "Table" or "H1" or "H2");
    }
}
