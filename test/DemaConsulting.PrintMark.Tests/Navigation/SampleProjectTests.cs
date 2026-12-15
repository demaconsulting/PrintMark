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
    ///     theme on the second line of its left cell, and that "Page N of M" stands on that line (aligned to the bottom of
    ///     the footer), on body pages.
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
        var page = pdf.PageCount - 1;
        var lines = pdf.Lines(page);
        var template = lines.Last(line => line.Text.Contains("Template: OI-TPL-2207 Rev D", StringComparison.Ordinal));
        var number = lines.Last(line => line.Text.Contains(" of ", StringComparison.Ordinal) && line.Text.Contains("Page", StringComparison.Ordinal));
        Assert.Equal(template.Top, number.Top, 0.5);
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
