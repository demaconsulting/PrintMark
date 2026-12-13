using DemaConsulting.PrintMark;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests for the PrintMarkLibrary system, exercising only its public API the way a consumer would.
/// </summary>
public class PrintMarkLibraryTests
{
    /// <summary>
    ///     Proves that a consumer can read a Markdown file as a named source: the text is read as UTF-8 and the name
    ///     is the path as supplied.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_FromFile_ReadsUtf8TextAndKeepsPath()
    {
        // Arrange: write a UTF-8 file containing non-ASCII text to a unique temporary path
        var path = Path.Combine(Path.GetTempPath(), $"printmark-{Guid.NewGuid():N}.md");
        const string text = "# Caf\u00E9 \u2014 Example\n";
        File.WriteAllText(path, text, new System.Text.UTF8Encoding(false));

        try
        {
            // Act: read the file through the public API
            var source = MarkdownSource.FromFile(path);

            // Assert: the text round-trips and the name is the path the caller supplied
            Assert.Equal(text, source.Text);
            Assert.Equal(path, source.Name);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that a missing file is reported with the standard .NET exception rather than hidden.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_FromFile_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange: a path in a unique temporary name that does not exist
        var path = Path.Combine(Path.GetTempPath(), $"printmark-missing-{Guid.NewGuid():N}.md");

        // Act / Assert: the I/O problem surfaces to the caller
        Assert.Throws<FileNotFoundException>(() => MarkdownSource.FromFile(path));
    }

    /// <summary>
    ///     Proves that invalid arguments to the source constructor are rejected with the documented exceptions.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_InvalidArguments_ThrowArgumentExceptions()
    {
        // Act / Assert: a null name, an empty name, and a null text are all rejected
        Assert.Throws<ArgumentNullException>(() => new MarkdownSource(null!, "text"));
        Assert.Throws<ArgumentException>(() => new MarkdownSource(string.Empty, "text"));
        Assert.Throws<ArgumentNullException>(() => new MarkdownSource("name.md", null!));
    }

    /// <summary>
    ///     Proves that a diagnostic exposes the severity, code, message, source name, and line it was created with, and
    ///     that location is optional.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Diagnostics_Construction_ExposesAllFields()
    {
        // Arrange / Act: create one located diagnostic and one that applies to the whole document
        var located = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "A table was converted to text.", "a.md", 12);
        var global = new Diagnostic(DiagnosticSeverity.Error, "PM9999", "Something failed.", null, null);

        // Assert: every field is observable, and the location can be absent
        Assert.Equal(DiagnosticSeverity.Warning, located.Severity);
        Assert.Equal("PM0001", located.Code);
        Assert.Equal("A table was converted to text.", located.Message);
        Assert.Equal("a.md", located.Source);
        Assert.Equal(12, located.Line);
        Assert.Null(global.Source);
        Assert.Null(global.Line);
        Assert.True(DiagnosticSeverity.Info < DiagnosticSeverity.Warning);
        Assert.True(DiagnosticSeverity.Warning < DiagnosticSeverity.Error);
    }
}
