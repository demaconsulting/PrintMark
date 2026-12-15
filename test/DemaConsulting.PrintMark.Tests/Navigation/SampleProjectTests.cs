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
    ///     with a contents part have a PDF outline and internal links.
    /// </summary>
    [Theory]
    [InlineData("splash-cover", false)]
    [InlineData("divider-pages", false)]
    [InlineData("technical-build-notes", true)]
    [InlineData("manual-badge", true)]
    [InlineData("book-chapters", false)]
    public void NavigationSubsystem_SampleProject_Compile_IsCleanAndNavigable(string sample, bool hasContents)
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
            Assert.Contains("Contents", pdf.Text(1), StringComparison.Ordinal);
            Assert.True(pdf.Links(1).Count >= pdf.Document.Outline.Descendants().Count());
            Assert.True(Enumerable.Range(2, pdf.PageCount - 2).Sum(page => pdf.Links(page).Count) >= 2);
        }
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
}
