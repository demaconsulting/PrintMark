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
    public void NavigationSubsystem_SampleProject_Compile_IsCleanAndNavigable(string sample, bool hasContents, int notInContents, int textLinks, bool contentsInCapitals)
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, sample, "printmark.yaml"));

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
            // Only the theme that sets the title in capitals is checked without regard to case; the others exactly
            var comparison = contentsInCapitals ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            Assert.Contains("Contents", pdf.Text(1), comparison);
            Assert.True(pdf.Links(1).Count >= pdf.Document.Outline.Descendants().Count() - notInContents);
            Assert.True(Enumerable.Range(2, pdf.PageCount - 2).Sum(page => pdf.Links(page).Count) >= textLinks);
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
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "formal-report", "printmark.yaml"));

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
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"));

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
    ///     Proves that the build notes sample is identified as PDF/A-3u, passes the PDF/A checker, embeds its sources and
    ///     project files, and has the signature and revision pages with the anchors of all signers.
    /// </summary>
    [Fact]
    public void SampleProject_TechnicalBuildNotes_IsPdfAWithAttachmentsAndSignatures()
    {
        // Arrange
        var samples = RequireSamples();
        using var scope = Scope.Trusted();
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "technical-build-notes", "printmark.yaml"));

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
        var project = PrintMarkProject.Load(scope, Path.Join(samples, "maintenance-procedure", "printmark.yaml"));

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
        var last = pdf.PageCount - 1;
        var part = System.Text.RegularExpressions.Regex.Replace(pdf.FoldedText(last), @"\\[sd]\d+\\|_+", string.Empty);
        Assert.Contains("Prepared by:", part, StringComparison.Ordinal);
        Assert.Matches(@"Prepared by:\s+Date\s+[A-Z]\. \w+\s+Harbor Light Works", part);
        Assert.Contains("N/A - No customer approval is needed for an internal procedure.", part, StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("____", StringComparison.Ordinal));
        for (var n = 1; n <= 5; n++)
        {
            Assert.Contains($"\\s{n}\\", pdf.AllText, StringComparison.Ordinal);
        }

        // Assert: the numbers of the headings stand apart from the titles, and the text of the placeholders is there
        Assert.Contains("1 Overview", pdf.FoldedText(2), StringComparison.Ordinal);
        Assert.Contains("the date of the visit", pdf.AllText, StringComparison.Ordinal);

        // Assert: the contents (page 2) start the title of each level the number gap of the theme (30, 40, and 50 points)
        // from its number, which is indented 0, 14, and 28 points, and print every label at the right edge of the content
        var contents = pdf.Letters(1);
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

        var entries = pdf.Lines(1).Where(line => line.Top > 100 && line.Bottom < 740).ToList();
        Assert.Equal(13, entries.Count);
        Assert.All(entries, line => Assert.Equal(540, line.Right, 0.1));

        // Assert: the header text clears its rule and the body of a page starts at the top margin, below the rule
        var rule = Assert.Single(pdf.Rectangles(2), r => Math.Abs(r.Width - 468) < 0.01 && Math.Abs(r.Height - 0.75) < 0.01 && r.Top < 60);
        var pageLines = pdf.Lines(2);
        Assert.True(pageLines.Where(line => line.Bottom < rule.Top).Max(line => line.Bottom) < rule.Top);
        var bodyTop = pageLines.Where(line => line.Top > rule.Top).Min(line => line.Top);
        Assert.InRange(bodyTop, 72, 75);
        Assert.True(bodyTop >= rule.Top + rule.Height);

        // Assert: the labels of the header are bold and the values are not, in the sizes of the header
        var header = Find(pdf.Letters(2), "Document: ");
        Assert.All(header, letter => Assert.Contains("Bold", letter.FontName, StringComparison.Ordinal));
        var headerValue = Find(pdf.Letters(2), "HL-MP-014-2.1");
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
        var body = pdf.Letters(2);
        var placeholder = Find(body, "the date of the visit");
        Assert.All(placeholder, letter => Assert.Contains("Italic", letter.FontName, StringComparison.Ordinal));
        Assert.All(placeholder, letter => Assert.Equal((0xB4, 0x56, 0x1B), RenderingReadback.Color(letter)));
        var pageHeight = pdf.Document.Pages[2].MediaBox.Height;
        var textTop = pageHeight - placeholder.Max(letter => letter.Bounds.Top);
        var textBottom = pageHeight - placeholder.Min(letter => letter.Bounds.Bottom);
        var panel = Assert.Single(pdf.Rectangles(2), r => Math.Abs(r.Left - placeholder[0].Origin.X) < 0.5 && r.Height < 20 && r.Top <= textTop + 1 && r.Top + r.Height >= textBottom - 1);
        Assert.Equal(placeholder[^1].Bounds.Right - placeholder[0].Origin.X, panel.Width, 1);
        var unit = Find(body, "42 V");
        Assert.All(unit, letter => Assert.Contains("Mono", letter.FontName, StringComparison.Ordinal));
        Assert.All(unit, letter => Assert.Equal(10.5 * 0.9, letter.FontSize, 0.01));
    }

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
