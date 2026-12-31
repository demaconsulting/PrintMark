using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests that compile the sample projects of the repository: no diagnostic above Info, the file passes the
///     accessibility checker, and the navigation features of the samples (bookmarks, links) are present.
/// </summary>
public class SampleProjectTests
{
    /// <summary>
    ///     Finds the samples folder of the repository by walking up from the test output folder.
    /// </summary>
    /// <returns>The path of the samples folder.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no samples folder is found: the sample projects are the declared acceptance evidence of these
    ///     tests, so their absence is a setup error and must fail the test instead of passing it silently.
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
            + "The sample projects are the acceptance evidence of the navigation tests; run the tests from a checkout that contains the 'samples' folder.");
    }

    /// <summary>
    ///     Proves that the samples folder of the repository is present: the sample projects are the acceptance evidence
    ///     of these tests, so a missing folder fails the tests that need it with a message that says what is missing.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_Prerequisite_IsPresentInTheCheckout()
    {
        // Act
        var samples = RequireSamples();

        // Assert
        Assert.True(File.Exists(Path.Join(samples, "README.md")));
        Assert.True(File.Exists(Path.Join(samples, "technical-build-notes", "printmark.yaml")));
    }

    /// <summary>
    ///     Proves that every sample compiles without warnings and passes the accessibility checker, and that the samples
    ///     with a contents part have a PDF outline and internal links: the contents page holds a link for every outline
    ///     entry except the parts that the project leaves out of the contents.
    /// </summary>
    /// <param name="sample">The folder name of the sample.</param>
    /// <param name="hasContents">Whether the sample has a contents part.</param>
    /// <param name="notInContents">The number of outline entries that are not listed in the contents.</param>
    /// <param name="textLinks">The least number of internal links that the pages after the contents hold.</param>
    /// <param name="contentsInCapitals">Whether the theme of the sample sets the title of the contents in capitals.</param>
    [Theory]
    [InlineData("splash-cover", false, 0, 0, false)]
    [InlineData("divider-pages", false, 0, 0, false)]
    [InlineData("technical-build-notes", true, 0, 2, false)]
    [InlineData("manual-badge", true, 0, 2, false)]
    [InlineData("book-chapters", false, 0, 0, false)]
    [InlineData("formal-report", false, 0, 0, false)]
    [InlineData("maintenance-procedure", true, 2, 0, true)]
    [InlineData("controlled-form", true, 2, 1, false)]
    public void NavigationSubsystem_SampleProject_Compile_IsCleanAndNavigable(string sample, bool hasContents, int notInContents, int textLinks, bool contentsInCapitals)
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, sample, "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.NotEmpty(pdf.Document.Outline.Descendants());
        if (hasContents)
        {
            // Only the theme that sets the title in capitals is checked without regard to case; the others exactly. The
            // procedure has a continuation page for the approvals of its cover, so its contents are one page later.
            var contentsPage = sample == "maintenance-procedure" ? 2 : 1;
            var comparison = contentsInCapitals ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            Assert.Contains("Contents", pdf.Text(contentsPage), comparison);
            Assert.True(pdf.Links(contentsPage).Count >= pdf.Document.Outline.Descendants().Count() - notInContents);
            Assert.True(Enumerable.Range(contentsPage + 1, pdf.PageCount - contentsPage - 1).Sum(page => pdf.Links(page).Count) >= textLinks);
        }
    }

    /// <summary>
    ///     Proves that the formal report sample shows the header and footer on its cover (the cover template says
    ///     <c>header: inherit</c>), prints its contents without page numbers while every entry stays a link, keeps the
    ///     revision history and the signatures out of the contents, and draws its tables with the frame and column lines.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_FormalReport_CoverShowsHeaderAndContentsHaveNoPageLabels()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "formal-report", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: the cover has the header and the footer of the report pages
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains("Orchard Lane Cooperative", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Revision A", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Harvest Operations Report", pdf.Text(0), StringComparison.Ordinal);

        // Assert: the entries of the contents (between the header and the footer) have no page label, and are links
        var entries = pdf.Lines(1).Where(line => line.Top > 100 && line.Bottom < 740 && !line.Text.Equals("CONTENTS", StringComparison.Ordinal)).ToList();
        Assert.True(entries.Count >= 10, $"{entries.Count} entries");
        Assert.Equal(entries.Count, pdf.Links(1).Count);

        // Assert: by the structure, every entry (one TOCI element) is only its glyph and title, which is a title of the
        // outline; a run with a page label of any kind (Arabic, Roman, alphabetic, or with a prefix) would make it differ
        static string Title(string text) => text.StartsWith("└ ", StringComparison.Ordinal) ? text[2..] : text;
        var outlineTitles = pdf.Document.Outline.Descendants().Select(item => item.Title).ToList();
        var items = pdf.Elements.Where(element => element.Type == "TOCI").Select(element => Title(element.Text)).ToList();
        Assert.Equal(entries.Count, items.Count);
        Assert.All(items, item => Assert.Contains(item, outlineTitles, StringComparer.OrdinalIgnoreCase));
        Assert.Equal(items.Select(item => item.ToUpperInvariant()), entries.Select(entry => Title(entry.Text).ToUpperInvariant()));
        Assert.Contains(entries, entry => entry.Text.StartsWith("└ ", StringComparison.Ordinal));
        Assert.Contains("SUMMARY", pdf.Text(1), StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", pdf.Text(1), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Signatures", pdf.Text(1), StringComparison.OrdinalIgnoreCase);

        // Assert: the parts that are not in the contents are still in the file and its outline
        Assert.Contains("First draft for the crew leads.", pdf.AllText, StringComparison.Ordinal);
        var titles = pdf.Document.Outline.Descendants().Select(item => item.Title).ToList();
        Assert.Contains("Revision History", titles);

        // Assert: the tables have the lines between their columns (the first table has four columns and six rows)
        var columnLines = pdf.Rectangles(2).Count(r => r.Width < 2 && r.Height > 5);
        Assert.True(columnLines >= 6 * 5, $"{columnLines} vertical lines");
    }

    /// <summary>
    ///     Proves that the footer of the build notes sample shows the identity of the template from the constants of the
    ///     theme on the second line of its confidentiality cell, with "Page N of M" in the other cell on that line (aligned
    ///     to the bottom of the footer), on every page that has the footer.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_TechnicalBuildNotes_FooterShowsTemplateIdentity()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("Template: OI-TPL-2207 Rev D", pdf.AllText, StringComparison.Ordinal);

        // Assert: on every page that has the footer (the confidentiality line), the template line is the line below it, in
        // the same cell, and "Page N of M" in the other cell stands on the line of the template (the bottom of the row)
        var withFooter = Enumerable.Range(0, pdf.PageCount)
            .Where(page => pdf.Lines(page).Any(line => line.Text.Contains("Proprietary", StringComparison.Ordinal)))
            .ToList();
        Assert.Contains(pdf.PageCount - 1, withFooter);
        Assert.True(withFooter.Count >= pdf.PageCount - 2, "the footer is on the body pages of the sample");
        foreach (var page in withFooter)
        {
            var letters = pdf.Letters(page);
            var confidential = Span(letters, "Proprietary, Confidential");
            var template = Span(letters, "Template: OI-TPL-2207 Rev D");
            var number = Span(letters, $"Page {page + 1} of {pdf.PageCount}");
            Assert.True(template.Bottom < confidential.Bottom - 4, $"page {page + 1}: the template line is below the confidentiality line");
            Assert.Equal(template.Bottom, number.Bottom, 0.5);
            Assert.True(number.Right <= template.Left || number.Left >= template.Right, $"page {page + 1}: the page number is in the other cell");
            Assert.Equal(page % 2 == 0, template.Left < number.Left);
        }
    }

    /// <summary>
    ///     Proves that the appendix part of the build notes sample letters its headings (two appendices, sections A.1, A.1.1,
    ///     and B.1), lists them in the contents with the same labels, and has the same titles in the outline, below the body.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_TechnicalBuildNotes_AppendicesAreLetteredInContentsAndOutline()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        var titles = pdf.Document.Outline.Descendants().Select(item => item.Title).ToList();
        var appendices = titles.SkipWhile(title => !title.StartsWith("Appendix A", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            ["Appendix A Pinned toolchain", "A.1 Compiler and libraries", "A.1.1 Verification of the archive", "A.2 Flashing tools", "Appendix B Calibration limits", "B.1 Temperature channel", "B.2 Pressure channel"],
            appendices);
        // The contents of the sample run over two pages (the heading with math of the build chapter is one more entry)
        var contents = pdf.FoldedText(1) + " " + pdf.FoldedText(2);
        Assert.Contains("Appendix A", contents, StringComparison.Ordinal);
        Assert.Contains("Calibration limits", contents, StringComparison.Ordinal);
        Assert.Contains("B.2", contents, StringComparison.Ordinal);
        Assert.Contains("Appendix B Calibration limits", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the footnotes of the build notes sample (a note with two paragraphs under the fault codes table, and
    ///     a definition and an inline note in the units) stand at the bottom of the page that holds their reference, with
    ///     links both ways and no finding of the accessibility checker.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_TechnicalBuildNotes_FootnotesStandOnThePageOfTheirReference()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: no report, and each note on the page of its reference
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        var pageOf = (string text) => Enumerable.Range(0, pdf.PageCount).Single(page => pdf.FoldedText(page).Contains(text, StringComparison.Ordinal));
        Assert.Equal(pageOf("Supply dip shorter than one second"), pageOf("hold-up time of the supply"));
        Assert.Equal(pageOf("same dip on the extended-temperature board"), pageOf("hold-up time of the supply"));
        Assert.Equal(pageOf("256 KiB of RAM."), pageOf("One KiB is 1024 bytes."));
        Assert.Equal(pageOf("is calibrated against"), pageOf("calibration procedure of the sensor maker."));
        Assert.Equal(3, pdf.Elements.Count(element => element.Type == "Note"));
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: every note has its two links, one to it from its reference and one back
        var notePages = new[] { pageOf("hold-up time of the supply"), pageOf("One KiB is 1024 bytes.") }.Distinct().ToList();
        var targets = notePages.SelectMany(page => pdf.Links(page)).Select(link => (link.Action as DemaConsulting.PdfKit.PdfGoToAction)?.Destination?.Name).ToList();
        Assert.Equal(3, targets.Count(name => name?.StartsWith("pm:fn-", StringComparison.Ordinal) == true));
        Assert.Equal(3, targets.Count(name => name?.StartsWith("pm:fnref-", StringComparison.Ordinal) == true));
    }

    /// <summary>
    ///     Finds a text among the glyphs of a page and gives the box of the glyphs that make it.
    /// </summary>
    /// <param name="letters">The glyphs of the page, in drawing order.</param>
    /// <param name="needle">The text to find.</param>
    /// <returns>The left and right edges and the bottom (a height above the bottom of the page) of the text.</returns>
    private static (double Left, double Right, double Bottom) Span(IReadOnlyList<DemaConsulting.PdfKit.PdfLetter> letters, string needle)
    {
        var starts = new List<int>();
        var text = new System.Text.StringBuilder();
        foreach (var letter in letters)
        {
            starts.Add(text.Length);
            text.Append(letter.Text ?? string.Empty);
        }

        var at = text.ToString().IndexOf(needle, StringComparison.Ordinal);
        Assert.True(at >= 0, $"the page shows '{needle}'");
        var found = letters.Where((_, index) => starts[index] >= at && starts[index] < at + needle.Length && !string.IsNullOrWhiteSpace(letters[index].Text)).ToList();
        return (found.Min(l => l.Bounds.Left), found.Max(l => l.Bounds.Right), found.Max(l => l.Bounds.Bottom));
    }

    /// <summary>
    ///     Proves that the build notes sample shows a page of a PDF file and a Visio drawing as figures (their captions are in
    ///     the list of figures and the text of the page of the data sheet is not in the text of the file, because the page is
    ///     pixels), and that nothing but information is reported, so the sample builds in a strict project.
    /// </summary>
    [Fact]
    public void SampleProject_TechnicalBuildNotes_ShowsAPdfPageAndAVisioDrawing()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("Service connector pins, page 2 of the data sheet", pdf.AllText, StringComparison.Ordinal);
        Assert.Contains("Boot sequence of a signed image", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Serial transmit", pdf.AllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the build notes sample is identified as PDF/A-3u, passes the PDF/A checker, embeds its sources and
    ///     project files, and has the signature and revision pages with the anchors of all signers.
    /// </summary>
    [Fact]
    public void SampleProject_TechnicalBuildNotes_IsPdfAWithAttachmentsAndSignatures()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var claim = pdf.Document.GetXmpInfo()?.PdfA;
        Assert.Equal((3, "U"), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Empty(DemaConsulting.PdfKit.PdfAChecker.Check(pdf.Document));
        var names = pdf.Document.EmbeddedFiles.Select(file => file.Name).ToList();
        Assert.Contains(names, name => name is not null && name.EndsWith("build-notes.md", StringComparison.Ordinal));
        Assert.Contains(names, name => name is not null && name.EndsWith("printmark.yaml", StringComparison.Ordinal));
        Assert.Contains(names, name => name is not null && name.EndsWith("build-notes.theme.yaml", StringComparison.Ordinal));
        Assert.All(pdf.Document.EmbeddedFiles, file => Assert.True(file.VerifyCheckSum()));
        Assert.Contains("Revision History", pdf.AllText, StringComparison.Ordinal);
        for (var n = 1; n <= 13; n++)
        {
            Assert.Contains($"\\s{n}\\", pdf.AllText, StringComparison.Ordinal);
            Assert.Contains($"\\d{n}\\", pdf.AllText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the maintenance procedure sample shows the text features together, as a regression test of the
    ///     sample: the stacked approvals on the cover and in the signatories part (underscore lines kept out of the
    ///     structure, a label from the signer, a signer without a role leaving out its row, the anchors of every signer, an
    ///     empty group with its placeholder), the contents with the number gap of each level and the page labels at the
    ///     right edge, the character styles in the header, the footer, and the text (measured on the glyphs of the file),
    ///     the numbers of the headings in a column of their own, and a body that stays clear of the header rule.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_MaintenanceProcedure_ShowsStackedSignatoriesAndCharacterStyles()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "maintenance-procedure", "printmark.yaml"), null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: strict-clean and accessible
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the approvals of the cover and the part
        var cover = pdf.FoldedText(0);
        Assert.Contains("Approvals", cover, StringComparison.Ordinal);
        Assert.Contains("Approved by: ", cover, StringComparison.Ordinal);
        Assert.Contains(", Head of field service", cover, StringComparison.Ordinal);
        Assert.Contains("Approvals (continued)", pdf.FoldedText(1), StringComparison.Ordinal);
        Assert.Contains("E. Brandt", pdf.FoldedText(1), StringComparison.Ordinal);

        // Assert: the box ends 0.4 inch above the foot of the content area and the Issued line stands above its top
        var box = pdf.Rectangles(0).Where(r => r.Width > 400 && r.Height > 40).OrderByDescending(r => r.Height).First();
        Assert.Equal(792 - (0.9 * 72) - (0.4 * 72), box.Top + box.Height + 0.375, 0.5);
        var issued = pdf.Lines(0).First(l => l.Text.StartsWith("Issued:", StringComparison.Ordinal));
        Assert.InRange(box.Top - issued.Bottom, 0, 12);
        var last = pdf.PageCount - 1;
        var part = System.Text.RegularExpressions.Regex.Replace(pdf.FoldedText(last - 1) + " " + pdf.FoldedText(last), @"\\[sd]\d+\\|_+", string.Empty);
        Assert.Contains("Prepared by:", part, StringComparison.Ordinal);
        Assert.Matches(@"Prepared by:\s+Date\s+[A-Z]\. \w+\s+Harbor Light Works", part);
        Assert.Contains("N/A - No customer approval is needed for an internal procedure.", part, StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("____", StringComparison.Ordinal));
        for (var n = 1; n <= 5; n++)
        {
            Assert.Contains($"\\s{n}\\", pdf.AllText, StringComparison.Ordinal);
        }

        // Assert: the numbers of the headings stand apart from the titles, and the text of the placeholders is there (the
        // cover is followed by the page that continues its approvals, then the contents and the first page of the body)
        const int contentsPage = 2;
        const int bodyPage = 3;
        Assert.Contains("1 Overview", pdf.FoldedText(bodyPage), StringComparison.Ordinal);
        Assert.Contains("the date of the visit", pdf.AllText, StringComparison.Ordinal);

        // Assert: the contents start the title of each level the number gap of the theme (30, 40, and 50 points)
        // from its number, which is indented 0, 14, and 28 points, and print every label at the right edge of the content
        var contents = pdf.Letters(contentsPage);
        Assert.Equal(72, Find(contents, "1 Overview")[0].Origin.X, 0.05);
        foreach (var (title, left) in new[]
                 {
                     ("Overview", 72 + 30), ("Service steps", 72 + 30), ("Records", 72 + 30),
                     ("Purpose and scope", 86 + 40), ("Safety", 86 + 40), ("Close the beacon", 86 + 40), ("Filing", 86 + 40),
                     ("Before you start", 100 + 50), ("Tighten the screws", 100 + 50),
                 })
        {
            Assert.Equal(left, Find(contents, title)[0].Origin.X, 0.05);
        }

        var entries = pdf.Lines(contentsPage).Where(line => line.Top > 100 && line.Bottom < 740).ToList();
        Assert.Equal(13, entries.Count);
        Assert.All(entries, line => Assert.Equal(540, line.Right, 0.1));

        // Assert: the header text clears its rule and the body of a page starts at the top margin, below the rule
        var rule = Assert.Single(pdf.Rectangles(bodyPage), r => Math.Abs(r.Width - 468) < 0.01 && Math.Abs(r.Height - 0.75) < 0.01 && r.Top < 60);
        var pageLines = pdf.Lines(bodyPage);
        Assert.True(pageLines.Where(line => line.Bottom < rule.Top).Max(line => line.Bottom) < rule.Top);
        var bodyTop = pageLines.Where(line => line.Top > rule.Top).Min(line => line.Top);
        Assert.InRange(bodyTop, 72, 75);
        Assert.True(bodyTop >= rule.Top + rule.Height);

        // Assert: the labels of the header are bold and the values are not, in the sizes of the header
        var header = Find(pdf.Letters(bodyPage), "Document: ");
        Assert.All(header, letter => Assert.Contains("Bold", letter.FontName, StringComparison.Ordinal));
        var headerValue = Find(pdf.Letters(bodyPage), "HL-MP-014-2.1");
        Assert.All(headerValue, letter => Assert.DoesNotContain("Bold", letter.FontName, StringComparison.Ordinal));
        Assert.All(header.Concat(headerValue), letter => Assert.Equal(8.5, letter.FontSize, 0.01));

        // Assert: on every page the footer span is bold, uppercase, 85% of the footer size, and every glyph stands its own
        // width plus 0.08 em after the one before it, while the text before it is regular and not spaced
        for (var page = 0; page < pdf.PageCount; page++)
        {
            var letters = pdf.Letters(page);
            var style = Find(letters, "UNCONTROLLED WHEN PRINTED");
            Assert.All(style, letter => Assert.Contains("Bold", letter.FontName, StringComparison.Ordinal));
            Assert.All(style, letter => Assert.Equal(8.5 * 0.85, letter.FontSize, 0.01));
            for (var i = 0; i < style.Count - 1; i++)
            {
                Assert.Equal(style[i].Bounds.Right - style[i].Bounds.Left + (0.08 * style[i].FontSize), style[i + 1].Origin.X - style[i].Origin.X, 0.02);
            }

            var plain = Find(letters, "Harbor Light Works - ");
            Assert.All(plain, letter => Assert.DoesNotContain("Bold", letter.FontName, StringComparison.Ordinal));
            Assert.All(plain, letter => Assert.Equal(8.5, letter.FontSize, 0.01));
            for (var i = 0; i < plain.Count - 1; i++)
            {
                Assert.True(plain[i + 1].Origin.X - plain[i].Origin.X <= plain[i].Bounds.Right - plain[i].Bounds.Left + 0.02, $"page {page + 1}: the text before the span is not spaced");
            }
        }

        // Assert: the text spans of the body: a placeholder is italic, in the mark color, on a panel that covers the span; a
        // unit is in the mono face at 90% of the body size
        var body = pdf.Letters(bodyPage);
        var placeholder = Find(body, "the date of the visit");
        Assert.All(placeholder, letter => Assert.Contains("Italic", letter.FontName, StringComparison.Ordinal));
        Assert.All(placeholder, letter => Assert.Equal((0xB4, 0x56, 0x1B), RenderingReadback.Color(letter)));
        var pageHeight = pdf.Document.Pages[bodyPage].MediaBox.Height;
        var textTop = pageHeight - placeholder.Max(letter => letter.Bounds.Top);
        var textBottom = pageHeight - placeholder.Min(letter => letter.Bounds.Bottom);
        var panel = Assert.Single(pdf.Rectangles(bodyPage), r => Math.Abs(r.Left - placeholder[0].Origin.X) < 0.5 && r.Height < 20 && r.Top <= textTop + 1 && r.Top + r.Height >= textBottom - 1);
        Assert.Equal(placeholder[^1].Bounds.Right - placeholder[0].Origin.X, panel.Width, 1);
        var unit = Find(body, "42 V");
        Assert.All(unit, letter => Assert.Contains("Mono", letter.FontName, StringComparison.Ordinal));
        Assert.All(unit, letter => Assert.Equal(10.5 * 0.9, letter.FontSize, 0.01));
    }

    /// <summary>
    ///     Proves that the typeset handbook sample compiles strict-clean into an accessible file that shows the fidelity polish
    ///     features together: the title of the contents in small capitals with the space above it kept at the top of the page
    ///     (at the same place as the chapter titles that start their pages), the second level of the contents in small
    ///     capitals of 82% the size, a hairline connector (a stem and a tick of 8 by 0.5 points, no glyph) before the entries
    ///     of the second and third level, a solid leader of dots that touch one another and end together, the titles one space
    ///     after the widest number of their level, a character style in small capitals in the text, and the rows of the
    ///     signers 4 points apart.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_TypesetHandbook_ShowsTheFidelityPolishFeatures()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "typeset-handbook", "printmark.yaml"), new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: strict-clean and accessible, with an outline
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.NotEmpty(pdf.Document.Outline.Descendants());

        // Assert: the title of the contents is in capitals and the chapter titles start their pages at the same place
        var contents = pdf.Letters(1);
        var title = Find(contents, "CONTENTS");
        Assert.All(title.Where(letter => letter.Text != "C"), letter => Assert.Equal(20 * 0.8, letter.FontSize, 0.01));
        Assert.Equal(20, title[0].FontSize, 0.01);
        var lampPage = Enumerable.Range(2, pdf.PageCount - 2).First(page => pdf.FoldedText(page).Contains("1 The Beacon Lamp", StringComparison.Ordinal));
        var seasonsPage = Enumerable.Range(lampPage + 1, pdf.PageCount - lampPage - 1).First(page => pdf.FoldedText(page).Contains("2 The Seasons of the Pier", StringComparison.Ordinal));
        double Baseline(int page, string text) => pdf.Document.Pages[page].MediaBox.Height - Find(pdf.Letters(page), text)[0].Origin.Y;
        var kept = Baseline(1, "CONTENTS");
        Assert.Equal(kept, Baseline(lampPage, "The Beacon Lamp"), 0.05);
        Assert.Equal(kept, Baseline(seasonsPage, "The Seasons"), 0.05);
        Assert.True(kept > 72 + 36, "the space above the title is kept");

        // Assert: the second level of the contents is in capitals of 82% of the size of its text, the first and third level are not
        var level2 = Find(contents, "DAILY ROUNDS");
        Assert.Equal(10.5, level2[0].FontSize, 0.01);
        Assert.Equal(10.5 * 0.82, level2[1].FontSize, 0.01);
        Assert.All(Find(contents, "Reading the Lamp Log"), letter => Assert.Equal(10.5, letter.FontSize, 0.01));
        Assert.All(Find(contents, "The Beacon Lamp"), letter => Assert.Equal(10.5, letter.FontSize, 0.01));

        // Assert: ten entries have a connector (four of the second level at the indent of 14, six of the third at 28), drawn as an
        // 8 by 0.5 point tick and a stem of the same thickness (the stem of an entry that another entry of its level follows runs on
        // through the rows of its children), and no corner glyph is written
        var rectangles = pdf.Rectangles(1);
        var ticks = rectangles.Where(r => Math.Abs(r.Width - 8) < 0.01 && Math.Abs(r.Height - 0.5) < 0.01).ToList();
        var stems = rectangles.Where(r => Math.Abs(r.Width - 0.5) < 0.01 && r.Height > 1).ToList();
        Assert.Equal(10, ticks.Count);
        Assert.Equal(13, stems.Count);   // ten stems of the entries, and the stems of 1.1 and 2.1 run through the three rows of their children
        Assert.Equal(4, ticks.Count(r => Math.Abs(r.Left - (72 + 14)) < 0.01));
        Assert.Equal(6, ticks.Count(r => Math.Abs(r.Left - (72 + 28)) < 0.01));
        Assert.DoesNotContain('└', pdf.AllText);

        // Assert: the titles start one space after the widest number of their level (the number gap of the theme is 0), after the
        // 8 points of the connector, and the first level has no connector
        var font = DemaConsulting.PrintMark.Layout.FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var space = font.Measure(" ", 10.5);
        Assert.Equal(72 + 14 + 8 + font.Measure("1.1", 10.5) + space, Find(contents, "DAILY ROUNDS")[0].Origin.X, 0.05);
        Assert.Equal(72 + 28 + 8 + font.Measure("1.1.1", 10.5) + space, Find(contents, "Reading the Lamp Log")[0].Origin.X, 0.05);
        Assert.Equal(72 + font.Measure("1", 10.5) + space, Find(contents, "The Beacon Lamp")[0].Origin.X, 0.05);

        // Assert: the leader of an entry is a run of dots one advance apart, and every one ends before the widest page label
        var entryBaseline = Find(contents, "Reading the Lamp Log")[0].Origin.Y;
        var dots = contents.Where(letter => letter.Text == "." && Math.Abs(letter.Origin.Y - entryBaseline) < 1 && letter.Origin.X > 250).OrderBy(letter => letter.Origin.X).ToList();
        Assert.True(dots.Count > 20);
        Assert.All(dots.Zip(dots.Skip(1)), pair => Assert.Equal(font.Measure(".", 10.5), pair.Second.Origin.X - pair.First.Origin.X, 0.02));
        var lastDots = contents.Where(letter => letter.Text == ".").GroupBy(letter => Math.Round(letter.Origin.Y, 1)).Select(row => row.Max(letter => letter.Origin.X)).ToList();
        Assert.True(lastDots.Count >= 10);
        Assert.All(lastDots, x => Assert.Equal(lastDots[0], x, 0.02));

        // Assert: the term of the text is drawn in capitals of 85% of the size
        var term = Find(pdf.Letters(lampPage), "LENS RING");
        Assert.All(term.Where(letter => letter.Text != " "), letter => Assert.Equal(10.5 * 0.85, letter.FontSize, 0.01));

        // Assert: the rows of a signer are the height of a row and the row gap apart (13 and 4 points)
        var last = pdf.PageCount - 1;
        var signers = pdf.Letters(last);
        // (the first signer is the only one whose name starts with the initial M)
        var name = Find(signers, "M. ")[0].Origin.Y;
        var role = Find(signers, "Beacon keeper")[0].Origin.Y;
        var company = Find(signers, "Harbor Light Works")[0].Origin.Y;
        Assert.Equal(13 + 4, name - role, 0.05);
        Assert.Equal(13 + 4, role - company, 0.05);
    }

    /// <summary>
    ///     Proves that the controlled form sample compiles strict-clean into an accessible file that shows the house look of a
    ///     controlled document: the chapter numbers read "1." (and "1.1", "1.1.1" below) in the headings, the contents, and
    ///     the outline while a reference says "Section 4"; the chapter headings are left aligned and the titles of the
    ///     contents, the revision history, and the signatures are centered and bold; the header of a table is centered over
    ///     a column whose data are right aligned; and the labels of the signers end at one place, left of the signing lines.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_SampleProject_ControlledForm_ShowsTheHouseLook()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "controlled-form", "printmark.yaml"), new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: strict-clean and accessible, with an outline
        Assert.False(project.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the numbers read "1." for a chapter and "1.1", "1.1.1" below it, left aligned, in the heading, the contents,
        // and the outline; the reference to the last chapter says "Section 4" without a point
        var body = Enumerable.Range(2, pdf.PageCount - 2).SelectMany(page => pdf.Lines(page)).ToList();
        Assert.Equal(72, body.First(line => line.Text == "1. Purpose").Left, 1);
        Assert.Contains(body, line => line.Text == "1.1 Scope");
        Assert.Contains(body, line => line.Text == "1.1.1 What counts as a change");
        Assert.Contains(body, line => line.Text.Contains("see Section 4 for how", StringComparison.Ordinal));
        var contents = pdf.FoldedText(1);
        Assert.Contains("1.", contents, StringComparison.Ordinal);
        Assert.Contains("4.", contents, StringComparison.Ordinal);
        Assert.DoesNotContain("1..", contents, StringComparison.Ordinal);
        var titles = pdf.Document.Outline.Descendants().Select(item => item.Title).ToList();
        Assert.Contains("1. Purpose", titles);
        Assert.Contains("1.1 Scope", titles);
        Assert.Contains("1.1.1 What counts as a change", titles);
        Assert.Contains("4. Records", titles);

        // Assert: the titles of the generated parts are centered and bold, the chapter heading is left aligned
        const double pageCenter = 306;
        var chapter = body.First(line => line.Text == "1. Purpose");
        Assert.Equal(72, chapter.Left, 1);
        foreach (var (page, title) in new[] { (1, "Contents"), (Page(pdf, "Revision History"), "Revision History"), (Page(pdf, "Signatures"), "Signatures") })
        {
            var line = pdf.Lines(page).Single(candidate => candidate.Text == title);
            Assert.Equal(pageCenter, (line.Left + line.Right) / 2, 1);
            Assert.Contains("Bold", line.FontName, StringComparison.Ordinal);
        }

        // Assert: the header cells of the table are centered over their columns while the data of the last column are right
        // aligned: "Changes" ends before the end of its data, and "Role" starts after the start of its data
        var tablePage = Page(pdf, "Roles and the changes they handled last year");
        var cells = pdf.Letters(tablePage);
        Assert.True(Find(cells, "Changes")[^1].Bounds.Right < Find(cells, "14")[^1].Bounds.Right - 5, "the header is centered over the data of the column");
        Assert.True(Find(cells, "Role")[0].Bounds.Left > Find(cells, "Process engineer")[0].Bounds.Left + 10);

        // Assert: the labels of the three groups end at one place and the signing lines start after it
        var letters = pdf.Letters(Page(pdf, "Signatures"));
        var ends = new[] { "Prepared by:", "Reviewed by:", "Approved by:" }.Select(label => Find(letters, label)[^1].Bounds.Right).ToList();
        Assert.All(ends, end => Assert.Equal(ends[0], end, 1.5));
        Assert.True(ends[0] < 72 + 90 + 0.01, "the labels end inside the width of their field");
        Assert.True(ends[0] > 72 + 90 - 8, "the labels end at the right edge of their field");
    }

    /// <summary>
    ///     Finds the first page of a file that has a line of exactly the given text or a line that starts with it.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="text">The text of the line.</param>
    /// <returns>The zero-based page index.</returns>
    private static int Page(PdfReadback pdf, string text) =>
        Enumerable.Range(0, pdf.PageCount).First(page => pdf.Lines(page).Any(line => line.Text.Contains(text, StringComparison.Ordinal)) && page > 1);

    /// <summary>
    ///     Finds the glyphs of the first occurrence of a text on a page.
    /// </summary>
    /// <param name="letters">The glyphs of the page, in drawing order.</param>
    /// <param name="needle">The text to find.</param>
    /// <returns>The glyphs that make the text.</returns>
    private static List<DemaConsulting.PdfKit.PdfLetter> Find(IReadOnlyList<DemaConsulting.PdfKit.PdfLetter> letters, string needle)
    {
        var starts = new List<int>();
        var text = new System.Text.StringBuilder();
        foreach (var letter in letters)
        {
            starts.Add(text.Length);
            text.Append(letter.Text ?? string.Empty);
        }

        var at = text.ToString().IndexOf(needle, StringComparison.Ordinal);
        Assert.True(at >= 0, $"the page shows '{needle}'");
        return letters.Where((_, index) => starts[index] >= at && starts[index] < at + needle.Length).ToList();
    }
}
