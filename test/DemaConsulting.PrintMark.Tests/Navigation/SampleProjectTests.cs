using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests.Rendering;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests that compile the sample projects of the repository: no diagnostic above Info, the file passes the
///     accessibility checker, and the navigation features of the samples (bookmarks, links) are present.
/// </summary>
public class SampleProjectTests
{
    private static string? FindSamples()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Join(folder.FullName, "samples");
            if (File.Exists(Path.Join(candidate, "README.md")))
            {
                return candidate;
            }
        }

        return null;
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
    public void SampleProject_Compile_IsCleanAndNavigable(string sample, bool hasContents)
    {
        // Arrange
        var samples = FindSamples();
        if (samples is null)
        {
            return;
        }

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
}
