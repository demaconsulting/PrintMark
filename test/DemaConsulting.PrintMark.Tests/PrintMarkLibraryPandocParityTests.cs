using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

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
    ///     Proves that a paragraph that starts with a marker that could start a sentence is printed as the sentence it is, in a
    ///     paragraph and not in a list (no label, no list structure), without a diagnostic, and that the same marker with a
    ///     second item is a list.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FancyLists_SentenceThatStartsWithAMarker_IsAParagraph()
    {
        // Act: the sentence at the start of the source, after a blank line, and a list of two later
        using var prose = Compile("(a) is a sentence.\n\nThen text.\n\nJ.  Smith wrote it.\n\ni. is a sentence too.\n", null, out var proseResult);
        using var list = Compile("(a) is a sentence.\n(b) is another one.\n", null, out var listResult);

        // Assert
        Assert.True(proseResult.Success, string.Join("; ", proseResult.Diagnostics.Select(d => d.Message)));
        Assert.Empty(proseResult.Diagnostics);
        Assert.DoesNotContain(prose.Elements, element => element.Type is "L" or "LI" or "Lbl");
        Assert.Contains("(a) is a sentence.", prose.AllText, StringComparison.Ordinal);
        Assert.Contains("i. is a sentence too.", prose.AllText, StringComparison.Ordinal);
        Assert.True(listResult.Success, string.Join("; ", listResult.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["(a)", "(b)"], list.Elements.Where(element => element.Type == "Lbl").Select(element => element.Text).ToArray());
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
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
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
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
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
    ///     Proves the multiline table of the issue as a user compiles it: a cell that wraps over two source lines is one cell
    ///     of one row (the table has the header row and two body rows, not three), the text of both lines is in that cell, the
    ///     file is accessible, nothing is reported even in a strict build, and the same input gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocTables_MultilineContinuationLine_IsOneCellOfOneRow()
    {
        // Arrange
        const string markdown =
            "# Requirements\n\n"
            + "-----------------------------------\n"
            + " Id   Name      Description\n"
            + "---- --------- -------------------\n"
            + " 1    Alpha     First line of\n"
            + "                the description\n"
            + " 2    Beta      Short\n"
            + "-----------------------------------\n";
        var options = new CompileOptions { CreationDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), PdfA = PdfALevel.A3u };

        // Act
        using var pdf = Compile(markdown, options, out var result);
        using var again = Compile(markdown, options, out _);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, pdf.Elements.Count(element => element.Type == "TR"));
        Assert.Equal(3, pdf.Elements.Count(element => element.Type == "TH"));
        Assert.Equal(6, pdf.Elements.Count(element => element.Type == "TD"));
        Assert.Contains("First line of the description", PdfReadback.Fold(pdf.AllText), StringComparison.Ordinal);
        Assert.DoesNotContain("---", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(pdf.Bytes, again.Bytes);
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
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler().Compile(loaded, out var result));

        // Assert: PM0050 is reported either way; it is an error only when strict, and the text is not a heading or a table
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PandocTableNotRecognized);
        Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, report.Severity);
        Assert.Equal(success, result.Success);
        Assert.DoesNotContain(pdf.Elements, element => element.Type is "Table" or "H1" or "H2");
    }

    /// <summary>
    ///     Compiles a project from a scratch folder that holds the given files and opens the result.
    /// </summary>
    /// <param name="project">The text of <c>printmark.yaml</c>.</param>
    /// <param name="files">The files to write, by path relative to the folder; a <see cref="string"/> is text and a byte array is binary.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback CompileProject(string project, IReadOnlyDictionary<string, object> files, out CompileResult result)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), project);
        foreach (var (path, content) in files)
        {
            if (content is byte[] bytes)
            {
                File.WriteAllBytes(Path.Join(scratch.Path, path), bytes);
            }
            else
            {
                File.WriteAllText(Path.Join(scratch.Path, path), (string)content);
            }
        }

        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler().Compile(loaded, out result));
    }

    /// <summary>
    ///     The files of the inline image tests: a raster picture, a vector picture, and a document with pictures in a
    ///     sentence, in a list item, and in a quotation, and one without alternative text.
    /// </summary>
    private static Dictionary<string, object> InlineImageFiles() => new()
    {
        ["red.png"] = TestImages.Png(40, 20),
        ["logo.svg"] = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#2060c0\"/></svg>",
        ["a.md"] = "# Guide\n\nBefore ![red square](red.png) after, and ![the logo](logo.svg){width=24pt} again.\n\n- Item with ![small red](red.png){height=8pt} inside\n\n> Quote with ![](red.png) decoration\n"
    };

    /// <summary>
    ///     Proves that a picture inside a sentence is drawn on the line: it is an image of the file, it is a Figure with its
    ///     alternative text inside the paragraph, the text around it reads on as one sentence, and the build reports nothing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineImages_PictureInsideText_IsDrawnOnTheLine()
    {
        // Act
        using var pdf = CompileProject("printmark: 1\nstrict: true\nfiles: [a.md]\n", InlineImageFiles(), out var result);

        // Assert: no report; the raster pictures are embedded (three uses of one file), the vector one is paths
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(pdf.Raw, @"/Subtype\s*/Image", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)));
        var figures = pdf.Elements.Where(element => element.Type == "Figure").ToList();
        Assert.Equal(["red square", "the logo", "small red"], figures.Select(figure => figure.Alt));

        // The figure is a child of its paragraph, and the sentence reads on around it on one line
        var elements = pdf.Elements;
        var first = elements.First(element => element.Type == "P" && element.Text.StartsWith("Before", StringComparison.Ordinal));
        Assert.Equal("Before after, and again.", PdfReadback.Fold(first.Text));
        var figureIndex = elements.ToList().FindIndex(element => element.Type == "Figure");
        Assert.Equal(first.Depth + 1, elements[figureIndex].Depth);
        Assert.Contains(pdf.Lines(0), line => line.Text.StartsWith("Before", StringComparison.Ordinal) && line.Text.Contains("after, and", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the reading order of a paragraph with a picture is text, picture, text (not the picture first), for
    ///     a picture in the middle of a line and for one that starts a line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineImages_ReadingOrder_IsTextFigureText()
    {
        // Act
        using var pdf = CompileProject("printmark: 1\nfiles: [a.md]\n", InlineImageFiles(), out _);

        // Assert: the content of the first paragraph is a text, the figure, and the text after it, in that order
        var structure = PdfLogicalStructure.Read(pdf.Document, null, TestContext.Current.CancellationToken).EnumerateElements().ToList();
        var paragraph = structure.First(element => element.StandardType?.Value == "P" && element.GetText().TrimStart().StartsWith("Before", StringComparison.Ordinal));
        var kinds = paragraph.Content.Select(content => content.Kind).ToList();
        Assert.Equal(PdfLogicalContentKind.Text, kinds[0]);
        var figureAt = kinds.IndexOf(PdfLogicalContentKind.Element);
        Assert.True(figureAt > 0, "The figure follows the text before it.");
        Assert.Contains(PdfLogicalContentKind.Text, kinds.Skip(figureAt + 1));
    }

    /// <summary>
    ///     Proves that a document with pictures in sentences has no accessibility finding (the decorative picture is an
    ///     artifact) and that two compilations give the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineImages_AreAccessibleAndDeterministic()
    {
        // Act
        using var first = CompileProject("printmark: 1\nfiles: [a.md]\n", InlineImageFiles(), out _);
        using var second = CompileProject("printmark: 1\nfiles: [a.md]\n", InlineImageFiles(), out _);

        // Assert: three described figures; the picture without alternative text is not in the structure
        Assert.Empty(first.AccessibilityIssues);
        Assert.Equal(3, first.Elements.Count(element => element.Type == "Figure"));
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves that a picture that is not placed (a remote picture, and a picture in a table cell) is written as its
    ///     alternative text and reported (PM0002) as a warning, and as an error that fails a strict build.
    /// </summary>
    /// <param name="strict">Whether the project is strict.</param>
    /// <param name="success">Whether the build is expected to succeed.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void PrintMarkLibrary_InlineImagesNotPlaced_AreReportedAndFailStrict(bool strict, bool success)
    {
        // Arrange
        var files = InlineImageFiles();
        files["a.md"] = "A remote ![far away](https://example.org/x.png) picture.\n\n| Name | Picture |\n| --- | --- |\n| red | ![in a cell](red.png) |\n";

        // Act
        using var pdf = CompileProject($"printmark: 1\nstrict: {(strict ? "true" : "false")}\nfiles: [a.md]\n", files, out var result);

        // Assert: two PM0002 reports with the severity of the project, the words printed, and no picture drawn
        var reports = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.UnsupportedImage).ToList();
        Assert.Equal(2, reports.Count);
        Assert.All(reports, report => Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, report.Severity));
        Assert.Equal(success, result.Success);
        Assert.Contains("far away", PdfReadback.Fold(pdf.AllText), StringComparison.Ordinal);
        Assert.Contains("in a cell", PdfReadback.Fold(pdf.AllText), StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, element => element.Type == "Figure");
    }

    /// <summary>
    ///     Proves that a role written with a break tag, or over several lines (a quoted or a block scalar), is printed on
    ///     several lines in a signatories part, in the table layout and in the stacked layout, and that the tag is not
    ///     printed.
    /// </summary>
    /// <param name="layout">The layout of the signatories: <c>table</c> or <c>stacked</c>.</param>
    [Theory]
    [InlineData("table")]
    [InlineData("stacked")]
    public void PrintMarkLibrary_MetadataLineBreaks_SignerRoleBreaksLines(string layout)
    {
        // Arrange: roles with a tag, an escaped line feed, and a block scalar
        var files = new Dictionary<string, object>
        {
            ["a.md"] = "Body.\n",
            ["theme.yaml"] = $"printmark-theme: 1\nsignatories:\n  layout: {layout}\n  groups: [{{id: approvers, key: approver, heading: Approvers}}]\n  rows: [\"{{name}}\", \"{{role}}\"]\n"
        };
        const string project = "printmark: 1\ntheme: [theme.yaml]\nmetadata:\n  title: Guide\n  approver:\n    - {name: Pat, role: \"Lead <br> Ops\"}\n    - {name: Sam, role: \"Chair\\nBoard\"}\n    - name: Lee\n      role: |\n        Head\n        Staff\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next}\n";

        // Act
        using var pdf = CompileProject(project, files, out var result);

        // Assert: each role is on two lines, one word on each; no tag is printed
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var text = pdf.AllText;
        Assert.DoesNotContain("<br", text, StringComparison.Ordinal);
        var lines = Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Lines).ToList();
        foreach (var (first, second) in new[] { ("Lead", "Ops"), ("Chair", "Board"), ("Head", "Staff") })
        {
            var upper = lines.First(line => line.Text.Contains(first, StringComparison.Ordinal));
            var lower = lines.First(line => line.Text.Contains(second, StringComparison.Ordinal));
            Assert.DoesNotContain(second, upper.Text, StringComparison.Ordinal);
            Assert.DoesNotContain(first, lower.Text, StringComparison.Ordinal);
            Assert.True(upper.Top < lower.Top, $"'{first}' is above '{second}'.");
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Compiles the defaults file <c>docs/x/definition.yaml</c> of a scratch folder from the folder itself (the working
    ///     folder is the folder above the defaults file) twice, with the given host choice of the base.
    /// </summary>
    /// <param name="definition">The text of the defaults file.</param>
    /// <param name="defaultsFileBase">The choice of the host, or <see langword="null"/> to let the file decide.</param>
    /// <param name="files">The other files, by path relative to the folder of the defaults file.</param>
    /// <param name="project">Receives the loaded project of the first load.</param>
    /// <param name="second">Receives the bytes of a second compilation.</param>
    /// <returns>The bytes of the first compilation.</returns>
    private static byte[] CompileDefaults(
        string definition,
        bool? defaultsFileBase,
        IReadOnlyDictionary<string, string> files,
        out PrintMarkProject project,
        out byte[] second)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "docs", "x"));
        File.WriteAllText(Path.Join(scratch.Path, "docs", "x", "definition.yaml"), definition);
        foreach (var (path, text) in files)
        {
            File.WriteAllText(Path.Join(scratch.Path, "docs", "x", path), text);
        }

        using var scope = Scope.Trusted(scratch.Path);
        var overrides = new ProjectOverrides { DefaultsFileBase = defaultsFileBase };
        project = PrintMarkProject.Load(scope, "docs/x/definition.yaml", overrides);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var compiler = new PrintMarkCompiler();
        var first = compiler.Compile(project, out _);
        second = compiler.Compile(PrintMarkProject.Load(scope, "docs/x/definition.yaml", overrides), out _);
        return first;
    }

    /// <summary>
    ///     Proves that bare names beside the defaults file compiles from the folder above, when
    ///     the host chooses the folder of the defaults file, and that the PDF file is the same as when the key asks for it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocPathBase_DefaultsFileFolder_CompilesFromParentFolderDeterministically()
    {
        // Arrange
        var files = new Dictionary<string, string>
        {
            ["title.txt"] = "---\ntitle: Beside Title\n---\n",
            ["intro.md"] = "# Introduction\n\nBeside text.\n"
        };

        // Act: the host overrides; then the key alone
        var byHost = CompileDefaults("input-files: [title.txt, intro.md]\n", true, files, out _, out var again);
        var byKey = CompileDefaults("input-files: [title.txt, intro.md]\nx-printmark: {base: defaults-file}\n", null, files, out _, out _);

        // Assert: the text is there, the same input gives the same bytes, and the key and the host agree
        using var pdf = PdfReadback.Open(byHost);
        Assert.Contains("Beside text.", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(byHost, again);
        Assert.Equal(byHost, byKey);
    }

    /// <summary>
    ///     Proves that one defaults file with an <c>x-printmark</c> frame drives a full document: a cover, a table of
    ///     contents, the body from the input files, a revision history and signatories from the metadata, and a theme from
    ///     a file; the structure is accessible and the output is the same every time.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PandocFrame_FullDocumentFromOneDefaultsFile_AccessibleAndDeterministic()
    {
        // Arrange
        const string Definition = """
            input-files: [title.txt, intro.md]
            number-sections: true
            table-of-contents: true
            toc-depth: 2
            metadata:
              revisions:
                - {version: "1.0", date: 2026-01-02, description: First release., author: Ann}
              approver:
                - {name: Carol Approver, role: Manager}
            x-printmark:
              base: defaults-file
              theme: [brand.theme.yaml]
              metadata: {subtitle: Frame Subtitle}
              parts:
                - {id: cover, kind: cover}
                - {id: body, files: ["${input-files}"], start: next}
                - {id: rev, kind: revisions, start: next}
                - {id: sign, kind: signatories, start: next}
            """;
        var files = new Dictionary<string, string>
        {
            ["title.txt"] = "---\ntitle: Frame Title\n---\n",
            ["intro.md"] = "# Introduction\n\nBody text.\n",
            ["brand.theme.yaml"] = "printmark-theme: 1\ntypography:\n  justify: true\n"
        };

        // Act
        var first = CompileDefaults(Definition, null, files, out var project, out var second);

        // Assert: every part is there, in order, and the Pandoc table of contents came before the body
        Assert.Equal(["Cover", "Toc", "Content", "Revisions", "Signatories"], project.Model!.Parts.Select(p => p.Kind.ToString()));
        using var pdf = PdfReadback.Open(first);
        var text = pdf.FoldedAllText;
        Assert.Contains("Frame Title", text, StringComparison.Ordinal);
        Assert.Contains("Body text.", text, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "First release.");
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "Carol Approver");
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(first, second);
    }
}
