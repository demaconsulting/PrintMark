using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the text after the number of a heading (<c>heading-numbers.suffix</c>): the reproduction of issue
///     87 compiled as a project with <c>--strict</c> rules and read back from the finished PDF file (the heading, the
///     contents entry, and the bookmark show "1." and the lower levels show "1.1" and "1.1.1"), the cross-reference that
///     shows the bare number, a shorter list and a suffix on a deeper level, appendices, the output of a theme without the
///     key, which does not change by a byte, and a key of the wrong shape, which is a problem of the project file.
/// </summary>
public class PrintMarkLibraryHeadingSuffixTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Repro = "heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\".\", \"\", \"\"]}\n";

    private const string Body = "# One {#sec:one}\n\nSee @sec:one and @sec:two.\n\n## Two {#sec:two}\n\nText.\n\n### Three\n\nMore text.\n";

    private const string Annex = "# Limits\n\nText.\n\n## Channel\n\nMore text.\n";

    private static string Project(bool annex) =>
        "printmark: 1\ntheme: [t.theme.yaml]\nparts:\n  - {id: contents, kind: toc, title: Contents}\n  - {id: body, files: [a.md], start: next}\n"
        + (annex ? "  - {id: annex, files: [b.md], start: next, appendix: true}\n" : string.Empty);

    private static byte[] Compile(string theme, out CompileResult result, bool annex = false)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), Body);
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), Annex);
        File.WriteAllText(Path.Join(scratch.Path, "t.theme.yaml"), "printmark-theme: 1\n" + theme);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), Project(annex));
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves the reproduction of issue 87, compiled with strict rules: the heading, the contents entry, and the bookmark
    ///     of the chapter read "1." and the lower levels "1.1" and "1.1.1", the heading in the tag tree has the suffix, the
    ///     references in running text show the bare number ("Section 1", "Section 1.1"), and the file passes the
    ///     accessibility check.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingSuffix_Issue87Repro_ShowsTheSuffixInHeadingContentsAndBookmark()
    {
        // Arrange / Act
        var bytes = Compile(Repro, out var result);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: the headings of the body page, and the cross references without the suffix
        var body = pdf.Lines(1).Select(line => line.Text).ToList();
        Assert.Contains("1. One", body);
        Assert.Contains("1.1 Two", body);
        Assert.Contains("1.1.1 Three", body);
        Assert.Contains("See Section 1 and Section 1.1.", body);

        // Assert: the contents entries, page 1: number with suffix, then title
        var contents = pdf.FoldedText(0);
        Assert.Contains("1.", contents, StringComparison.Ordinal);
        Assert.Contains("One", contents, StringComparison.Ordinal);
        Assert.Contains("1.1", contents, StringComparison.Ordinal);
        Assert.Contains("1.1.1", contents, StringComparison.Ordinal);
        Assert.DoesNotContain("1..", contents, StringComparison.Ordinal);
        Assert.DoesNotContain("1.1.", contents.Replace("1.1.1", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);

        // Assert: the outline mirrors the headings as printed
        var titles = pdf.Document.Outline.Descendants().Select(item => item.Title).Where(title => title != "Contents").ToList();
        Assert.Equal(["1. One", "1.1 Two", "1.1.1 Three"], titles);

        // Assert: the heading elements hold the number with the suffix, and the file is accessible
        var headings = pdf.Elements.Where(element => element.Type.Length == 2 && element.Type[0] == 'H').Select(element => element.Text).ToList();
        Assert.Contains("1. One", headings);
        Assert.Contains("1.1 Two", headings);
        Assert.Contains("1.1.1 Three", headings);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a shorter list gives no suffix to the missing levels and that a suffix on a deeper level stands after
    ///     the number of that level only, not before the next level's number, in the heading, the contents, and the outline.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingSuffix_ShorterListAndDeeperLevel_StandAfterTheirOwnNumber()
    {
        // Arrange / Act
        var shorter = Compile("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\".\"]}\n", out var shorterResult);
        var deeper = Compile("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\"\", \"\", \")\"]}\n", out var deeperResult);

        // Assert
        Assert.DoesNotContain(shorterResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(deeperResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var first = PdfReadback.Open(shorter);
        using var second = PdfReadback.Open(deeper);
        Assert.Equal(
            ["1. One", "1.1 Two", "1.1.1 Three"],
            first.Document.Outline.Descendants().Select(item => item.Title).Where(title => title != "Contents"));
        Assert.Equal(
            ["1 One", "1.1 Two", "1.1.1) Three"],
            second.Document.Outline.Descendants().Select(item => item.Title).Where(title => title != "Contents"));
        Assert.Contains("1.1.1) Three", second.Lines(1).Select(line => line.Text));
        Assert.Contains("1.1.1)", second.FoldedText(0), StringComparison.Ordinal);
        Assert.Contains("See Section 1 and Section 1.1.", second.Lines(1).Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that the appendix numbers take the suffix of their level, in the heading and the outline, while the
    ///     reference to the appendix shows the bare letter.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingSuffix_Appendices_TakeTheSuffixOfTheirLevel()
    {
        // Arrange / Act
        var bytes = Compile(Repro, out var result, annex: true);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        var text = pdf.FoldedAllText;
        Assert.Contains("Appendix A. Limits", text, StringComparison.Ordinal);
        Assert.Contains("A.1 Channel", text, StringComparison.Ordinal);
        var titles = pdf.Document.Outline.Descendants().Select(item => item.Title).Where(title => title != "Contents").ToList();
        Assert.Equal(["1. One", "1.1 Two", "1.1.1 Three", "Appendix A. Limits", "A.1 Channel"], titles);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a theme without the key, with an empty list, and with a list of empty texts all give the same file,
    ///     byte for byte, and that the headings are the numbers without a suffix.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingSuffix_NoSuffix_IsByteIdenticalToNoKey()
    {
        // Arrange
        const string Plain = "heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\"}\n";

        // Act
        var none = Compile(Plain, out var noneResult);
        var empty = Compile("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: []}\n", out _);
        var blanks = Compile("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\"\", \"\", \"\"]}\n", out _);

        // Assert
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(none, empty);
        Assert.Equal(none, blanks);
        using var pdf = PdfReadback.Open(none);
        Assert.Contains("1 One", pdf.Lines(1).Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that the file of the same document is the same on every run.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingSuffix_Output_IsDeterministic()
    {
        // Act
        var first = Compile(Repro, out _);
        var second = Compile(Repro, out _);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a value that is not a list of text is the project file problem PM0012 when the project loads, and that
    ///     the problem is an error.
    /// </summary>
    /// <param name="value">The wrong value in YAML.</param>
    [Theory]
    [InlineData("\".\"")]
    [InlineData("{level-1: \".\"}")]
    [InlineData("[\".\", [\"x\"]]")]
    [InlineData("[\".\", \"\", \"\", \"\", \"\", \"\", \"\"]")]
    public void PrintMarkLibrary_HeadingSuffix_WrongShape_IsAProjectFileProblem(string value)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), Body);
        File.WriteAllText(Path.Join(scratch.Path, "t.theme.yaml"), $"printmark-theme: 1\nheading-numbers: {{enabled: true, suffix: {value}}}\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), Project(false));
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        var diagnostic = Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("'suffix'", diagnostic.Message, StringComparison.Ordinal);
    }
}
