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
}
