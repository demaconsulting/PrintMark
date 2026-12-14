using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     System tests for the page flow of projects: start rules with inserted blank pages, one part per file, chapter
///     opener templates, parts of another page size, page runs with PDF page labels, and the heading rules at the start
///     of a part, all read back from the finished PDF file.
/// </summary>
public class PageFlowTests
{
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static PdfReadback Build(ScratchDirectory scratch, out CompileResult result)
    {
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out result);
        return PdfReadback.Open(bytes);
    }

    private static string Labels(PdfReadback pdf) =>
        string.Join(",", Enumerable.Range(0, pdf.PageCount).Select(i => pdf.Document.GetPageLabel(i)));

    /// <summary>
    ///     Proves that a part with <c>start: recto</c> after a part that ends on a right-hand page gets a blank left-hand
    ///     page in front of it, that the blank page has no furniture, and that it takes a page number.
    /// </summary>
    [Fact]
    public void PageFlow_StartRecto_InsertsCountedBlankVerso()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: one, files: [a.md]}\n  - {id: two, files: [b.md], start: recto}\n");

        // Act
        using var pdf = Build(scratch, out var result);

        // Assert: page 2 is blank and counts, so the next page is page 3 of 3
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("First part.", pdf.Text(0), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(1).Trim());
        Assert.Contains("Second part.", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Page 1 of 3", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that no blank page is inserted when the part already starts on the required side.
    /// </summary>
    [Fact]
    public void PageFlow_StartRecto_NoBlankWhenPreviousPartEndsOnVerso()
    {
        // Arrange: part one fills two pages (the H2 starts a new page), so part two starts on page 3, a right-hand page
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "One.\n\n## More\n\nTwo.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], start: recto}
            overrides: {styles: {h2: {start: next}}}
            """);

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("Second part.", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Two.", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves <c>start: verso</c>: a part that would begin on page 1 starts on page 2, behind a blank page.
    /// </summary>
    [Fact]
    public void PageFlow_StartVerso_FirstPart_GetsBlankPageInFront()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Only part.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: one, files: [a.md], start: verso}\n");

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Equal(string.Empty, pdf.Text(0).Trim());
        Assert.Contains("Only part.", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>layout.first-page-side: verso</c> flips which physical pages are right-hand pages.
    /// </summary>
    [Fact]
    public void PageFlow_FirstPageSideVerso_FlipsSides()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Only part.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nlayout: {first-page-side: verso}\nparts:\n  - {id: one, files: [a.md], start: recto}\n");

        // Act
        using var pdf = Build(scratch, out _);

        // Assert: physical page 1 is a left-hand page, so the part starts on page 2
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Only part.", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a style start rule of a heading inserts blank pages too, and that the first heading of a document
    ///     does not push its content to a second page.
    /// </summary>
    [Fact]
    public void PageFlow_HeadingStartRecto_InsertsBlankBetweenChaptersOfOneFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nOne.\n\n# Beta\n\nTwo.\n\n# Gamma\n\nThree.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\noverrides: {styles: {h1: {start: recto}}}\n");

        // Act
        using var pdf = Build(scratch, out _);

        // Assert: Alpha on page 1 (no blank in front), blank 2, Beta 3, blank 4, Gamma 5
        Assert.Equal(5, pdf.PageCount);
        Assert.Contains("Alpha", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Beta", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Gamma", pdf.Text(4), StringComparison.Ordinal);
        Assert.Contains("Page 5 of 5", pdf.Text(4), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the start rule of a part and the start rule of the heading that opens it are one rule: one page
    ///     break and one blank page, not two.
    /// </summary>
    [Fact]
    public void PageFlow_PartStartAndFirstHeadingStart_AreOneBreak()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "# Second\n\nText.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], start: recto}
            overrides: {styles: {h1: {start: recto}}}
            """);

        // Act
        using var pdf = Build(scratch, out _);

        // Assert: one blank page and the heading is the first thing on page 3
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("Second", pdf.Text(2), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(1).Trim());
    }

    /// <summary>
    ///     Proves that a heading with a start rule at the very start of the document does not leave an empty first page.
    /// </summary>
    [Fact]
    public void PageFlow_HeadingStartNext_AtDocumentStart_LeavesNoEmptyPage()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Alpha\n\nOne.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\noverrides: {styles: {h1: {start: next}}}\n");

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(1, pdf.PageCount);
        Assert.Contains("Alpha", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves <c>blanks: skip</c>: an inserted blank page takes no number and has an empty page label, and the pages
    ///     of the run are counted without it.
    /// </summary>
    [Fact]
    public void PageFlow_BlanksSkip_BlankPageTakesNoNumber()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            page-runs: {main: {style: arabic, start: 1, blanks: skip}}
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], start: recto}
            """);

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Equal("1,,2", Labels(pdf));
        Assert.Contains("Page 1 of 2", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", pdf.Text(2), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a template named by <c>defaults.blank-template</c> is used for the inserted pages.
    /// </summary>
    [Fact]
    public void PageFlow_BlankTemplate_IsUsedForInsertedPages()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], start: recto}
            overrides:
              defaults: {blank-template: note}
              page-templates:
                note: {header: none, footer: {all: {center: "Intentionally blank ({page})"}}}
            """);

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("Intentionally blank (2)", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves <c>each-file: true</c> with <c>start: recto</c>: every file is a part of its own that starts on a
    ///     right-hand page, with per-part fields and ids.
    /// </summary>
    [Fact]
    public void PageFlow_EachFile_MakesOnePartPerFileWithBlankVersos()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "chapters/one.md", "# Alpha\n\nText one.\n");
        Write(scratch, "chapters/two.md", "# Beta\n\nText two.\n");
        Write(scratch, "chapters/three.md", "---\ntitle: Gamma Title\n---\n\n# Gamma\n\nText three.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: ch, files: ["chapters/*.md"], each-file: true, start: recto}
            overrides:
              page-templates: {default: {header: {all: {left: "Ch {part.chapter}: {part.title} [{part.id}] {part.file}"}}}}
            """);

        // Act
        using var pdf = Build(scratch, out var result);

        // Assert: files in ordinal order (one, three, two), chapters on pages 1, 3, 5
        Assert.Equal(5, pdf.PageCount);
        Assert.Contains("Ch 1: Alpha [ch-1] one", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Ch 2: Gamma Title [ch-2] three", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Ch 3: Beta [ch-3] two", pdf.Text(4), StringComparison.Ordinal);
        Assert.Equal(string.Empty, pdf.Text(1).Trim());
        Assert.Equal(string.Empty, pdf.Text(3).Trim());
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves <c>first-template</c>: the first page of each part uses the opener template, later pages of the part use
    ///     the part template.
    /// </summary>
    [Fact]
    public void PageFlow_FirstTemplate_AppliesToFirstPageOfEachFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "chapters/a.md", "# Alpha\n\nText.\n\n## More\n\nSecond page.\n");
        Write(scratch, "chapters/b.md", "# Beta\n\nText.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: ch, files: ["chapters/*.md"], each-file: true, first-template: opener}
            overrides:
              styles: {h2: {start: next}}
              page-templates:
                opener: {inherits: body, margins: {top: 200}, header: {all: {left: "OPENER {part.title}"}}}
            """);

        // Act
        using var pdf = Build(scratch, out var result);

        // Assert: a's first page and b's page are openers; a's second page is a normal page
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("OPENER Alpha", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("OPENER", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("OPENER Beta", pdf.Text(2), StringComparison.Ordinal);

        // The opener starts its content lower (top margin 200 against 72)
        var alphaTop = pdf.Lines(0).First(l => l.Text.Contains("Alpha", StringComparison.Ordinal) && !l.Text.Contains("OPENER", StringComparison.Ordinal)).Top;
        var moreTop = pdf.Lines(1).First(l => l.Text.Contains("More", StringComparison.Ordinal)).Top;
        Assert.True(alphaTop > moreTop + 100, $"opener content at {alphaTop}, body content at {moreTop}");
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a part with a landscape template gets pages of that size in the same file, with text drawn inside
    ///     the page.
    /// </summary>
    [Fact]
    public void PageFlow_LandscapePart_HasItsOwnMediaBox()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Portrait part.\n");
        Write(scratch, "b.md", "Landscape part.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: one, files: [a.md]}
              - {id: two, files: [b.md], template: wide}
              - {id: three, files: [c.md], template: body, start: next}
            overrides: {page-templates: {wide: {orientation: landscape}}}
            """);
        Write(scratch, "c.md", "Back to portrait.\n");

        // Act
        using var pdf = Build(scratch, out var result);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Equal(612, pdf.Document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(792, pdf.Document.Pages[0].MediaBox.Height, 0.01);
        Assert.Equal(792, pdf.Document.Pages[1].MediaBox.Width, 0.01);
        Assert.Equal(612, pdf.Document.Pages[1].MediaBox.Height, 0.01);
        Assert.Equal(612, pdf.Document.Pages[2].MediaBox.Width, 0.01);
        Assert.Contains("Landscape part.", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);

        // The footer of the landscape page is centered on the wide page and inside it
        var footer = pdf.Lines(1).First(l => l.Text.Contains("Page 2 of 3", StringComparison.Ordinal));
        Assert.Equal(396, (footer.Left + footer.Right) / 2, 2);
        Assert.True(footer.Top > 500 && footer.Top < 612);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.GeometryMismatch);
    }

    /// <summary>
    ///     Proves page runs: a cover and a preface in lower Roman numerals, the body in arabic from 1, with the PDF page
    ///     labels, <c>{page}</c> and <c>{pages}</c> per run.
    /// </summary>
    [Fact]
    public void PageFlow_PageRuns_WriteLabelsAndCountPerRun()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "pref.md", "Preface.\n");
        Write(scratch, "a.md", "Body one.\n\n## More\n\nBody two.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            page-runs:
              front: {style: lower-roman}
              main: {style: arabic, start: 1}
            parts:
              - {id: cover, kind: cover, run: front}
              - {id: preface, files: [pref.md], run: front, template: body, start: next}
              - {id: body, files: [a.md], start: next}
            overrides: {styles: {h2: {start: next}}}
            """);

        // Act
        using var pdf = Build(scratch, out var result);

        // Assert: cover i, preface ii, body 1 and 2
        Assert.Equal(4, pdf.PageCount);
        Assert.Equal("i,ii,1,2", Labels(pdf));
        Assert.Contains("Page ii of 2", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 1 of 2", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", pdf.Text(3), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the other label settings: upper-case alpha, a prefix, a start number, and a run that restarts.
    /// </summary>
    [Fact]
    public void PageFlow_PageRuns_PrefixStartAlphaAndRestart()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "A.\n");
        Write(scratch, "b.md", "B.\n");
        Write(scratch, "c.md", "C.\n");
        Write(scratch, "d.md", "D.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            page-runs:
              main: {style: arabic, start: 5}
              app: {style: upper-alpha, prefix: "App-", start: 1}
            parts:
              - {id: a, files: [a.md]}
              - {id: b, files: [b.md], start: next}
              - {id: c, files: [c.md], start: next, run: app}
              - {id: d, files: [d.md], start: next, run: app}
              - {id: e, files: [e.md], start: next, run: app, restart: true}
            """);
        Write(scratch, "e.md", "E.\n");

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal("5,6,App-A,App-B,App-A", Labels(pdf));
        Assert.Contains("Page App-B of 2", pdf.Text(3), StringComparison.Ordinal);
        Assert.Contains("Page 6 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that without <c>page-runs</c> no page labels are written, and that the cover counts as page 1 of one run.
    /// </summary>
    [Fact]
    public void PageFlow_NoPageRuns_NoLabels_CoverCountsAsPageOne()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: cover, kind: cover}
              - {id: body, files: [a.md]}
            """);

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Null(pdf.Document.PageLabels);
        Assert.Equal(string.Empty, pdf.Text(0).Trim());
        Assert.Contains("Page 2 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a part that names a run which does not exist is an error of the project.
    /// </summary>
    [Fact]
    public void PageFlow_UnknownRun_IsProjectError()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Body.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md], run: nowhere}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");

        // Assert
        Assert.True(loaded.HasErrors);
        Assert.Contains(loaded.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("nowhere", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a part with <c>numbered: false</c> does not take section numbers and does not use up a number, so
    ///     the numbering of the body starts at 1.
    /// </summary>
    [Fact]
    public void PageFlow_NumberedFalse_TitlePartHasNoHeadingNumber()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "title.md", "# Guide Title\n\nSubtitle text.\n");
        Write(scratch, "a.md", "# Intro\n\n## Detail\n\nText.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            heading-numbers: {enabled: true}
            parts:
              - {id: title, files: [title.md], numbered: false}
              - {id: body, files: [a.md], start: next}
            """);

        // Act
        using var pdf = Build(scratch, out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Guide Title", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("1 Guide Title", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("1 Intro", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("1.1 Detail", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the number formats of a page run, including the repeated letters of the PDF alpha style.
    /// </summary>
    [Theory]
    [InlineData("Arabic", 12, "12")]
    [InlineData("LowerRoman", 4, "iv")]
    [InlineData("LowerRoman", 1994, "mcmxciv")]
    [InlineData("UpperRoman", 9, "IX")]
    [InlineData("LowerAlpha", 1, "a")]
    [InlineData("LowerAlpha", 26, "z")]
    [InlineData("UpperAlpha", 27, "AA")]
    [InlineData("UpperAlpha", 28, "BB")]
    [InlineData("UpperAlpha", 54, "BBB")]
    public void PageNumbering_Format_UsesTheStyle(string style, int number, string expected)
    {
        // Act
        var text = PageNumbering.Format(Enum.Parse<PageNumberStyle>(style), number);

        // Assert
        Assert.Equal(expected, text);
    }
}
