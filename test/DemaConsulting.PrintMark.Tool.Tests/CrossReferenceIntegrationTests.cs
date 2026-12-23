using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the numbered cross-references with the tool as a process: a document with every form compiles
///     with <c>--strict</c>, and an unknown label is a warning that <c>--strict</c> makes an error.
/// </summary>
[Collection("Sequential")]
public class CrossReferenceIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    /// <summary>
    ///     Test that a document with a table, a listing, sections, and references of every form compiles with --strict (exit
    ///     code 0), writes the numbers of the targets, and does not touch an address or a lone at sign.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CrossReferences_Strict_CompilesAndWritesTheNumbers()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(
            Path.Join(folder.Path, "a.md"),
            "# Guide {#sec:guide}\n\nSee @tbl:t, @lst:l, [@sec:guide; @sec:rules], and later @Tbl:u. Mail a@b.example or @ noon.\n\n"
            + "Table: First {#tbl:t}\n\n| a |\n|---|\n| 1 |\n\n```text {#lst:l caption=\"Code\"}\nx\n```\n\n## Rules {#sec:rules}\n\nText.\n\n"
            + "Table: Second {#tbl:u}\n\n| a |\n|---|\n| 1 |\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "o.pdf", "--strict", "--number-headings");

        // Assert
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0039", error, StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "o.pdf")));
        var text = PdfFile.AllText(document);
        Assert.Contains("See Table 1, Listing 1, Sections 1, 1.1, and later Table 2.", text.ReplaceLineEndings(" "), StringComparison.Ordinal);
        Assert.Contains("Mail a@b.example or @ noon.", text.ReplaceLineEndings(" "), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an unknown label is the warning PM0039 without --strict (the file is written with question marks) and an
    ///     error with --strict (exit code 1, no file).
    /// </summary>
    [Fact]
    public void PrintMarkTool_CrossReferences_UnknownLabel_IsAWarningAndAnErrorWithStrict()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), "# One\n\nSee @fig:missing.\n");

        // Act
        var plain = Runner.RunSeparately(out _, out var plainError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "plain.pdf");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "strict.pdf", "--strict");

        // Assert
        Assert.Equal(0, plain);
        Assert.Contains("Warning: a.md:3: PM0039", plainError, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "plain.pdf")));
        Assert.Equal(1, strict);
        Assert.Contains("Error: a.md:3: PM0039", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }
}
