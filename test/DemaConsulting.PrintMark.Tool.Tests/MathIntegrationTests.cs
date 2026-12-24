using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of TeX math with the tool as a process: a document with inline, display, and numbered equations
///     and references to them compiles with <c>--strict</c> at PDF/A, an equation that cannot be drawn is the warning PM0045
///     that <c>--strict</c> makes an error, and <c>canvasnet-math: false</c> turns math off.
/// </summary>
[Collection("Sequential")]
public class MathIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    private const string Document =
        "# Energy\n\nLet $E$ be the energy; then $E = mc^2$ holds, see @eq:energy and @eq:sum.\n\n"
        + "$$E = mc^2$$ {#eq:energy}\n\n$$\\sum_{i=1}^{n} i = \\frac{n(n+1)}{2}$$ {#eq:sum}\n\nIt costs $5 and $6.\n";

    /// <summary>
    ///     Test that a document with math compiles with --strict at every PDF/A level (exit code 0, nothing on standard error),
    ///     writes the numbers of the equations, shows currency as text, and gives the same bytes on a second run.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData("a3a")]
    [InlineData("a3b")]
    [InlineData("a3u")]
    public void PrintMarkTool_Math_StrictPdfA_CompilesWithTheEquationNumbers(string level)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), Document);

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "one.pdf", "--strict", "--pdfa", level);
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "two.pdf", "--strict", "--pdfa", level);

        // Assert
        Assert.Equal(0, first);
        Assert.Equal(0, second);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "one.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "two.pdf")));
        using var document = PdfDocument.Open(bytes);
        var text = PdfFile.AllText(document).ReplaceLineEndings(" ");
        Assert.Contains("see Equation 1 and Equation 2.", text, StringComparison.Ordinal);
        Assert.Contains("(1)", text, StringComparison.Ordinal);
        Assert.Contains("(2)", text, StringComparison.Ordinal);
        Assert.Contains("It costs $5 and $6.", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document with math in a heading, a table cell, a caption, a definition term, and link text (places that
    ///     the tool used to write as TeX source with PM0045) compiles with --strict at every PDF/A level with exit code 0 and
    ///     nothing on standard error, and that the text of the file has the dollar signs only where the title is plain text.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData("a3a")]
    [InlineData("a3b")]
    [InlineData("a3u")]
    public void PrintMarkTool_Math_InHeadingTableCaptionTermAndLink_StrictPdfA_CompilesCleanly(string level)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(
            Path.Join(folder.Path, "a.md"),
            "# The $x^2$ law\n\n| Name | Value $v$ |\n|------|-----------|\n| a | $\\frac{1}{2}$ |\n\nTable: Caption $\\alpha$ here\n\n"
            + "Term $t$\n:   Definition\n\nSee [the $z$ page](https://example.com/).\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "one.pdf", "--strict", "--pdfa", level);

        // Assert
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0045", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        var text = PdfFile.AllText(PdfFile.Open(Path.Join(folder.Path, "one.pdf"))).ReplaceLineEndings(" ");
        Assert.DoesNotContain("$", text.Replace("The $x^2$ law", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an unsupported command is the warning PM0045 without --strict (the file is written with the TeX source
    ///     in place of the equation) and an error with --strict (exit code 1, no file).
    /// </summary>
    [Fact]
    public void PrintMarkTool_Math_UnsupportedCommand_IsAWarningAndAnErrorWithStrict()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), "# One\n\nSee $x \\foo y$ here.\n");

        // Act
        var plain = Runner.RunSeparately(out _, out var plainError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "plain.pdf");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "strict.pdf", "--strict");

        // Assert
        Assert.Equal(0, plain);
        Assert.Contains("Warning: a.md:3: PM0045", plainError, StringComparison.Ordinal);
        Assert.Contains("\\foo", plainError, StringComparison.Ordinal);
        Assert.Contains("See $x \\foo y$ here.", PdfFile.AllText(PdfFile.Open(Path.Join(folder.Path, "plain.pdf"))).ReplaceLineEndings(" "), StringComparison.Ordinal);
        Assert.Equal(1, strict);
        Assert.Contains("Error: a.md:3: PM0045", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test that <c>canvasnet-math: false</c> in the metadata of a project (and as a --meta override) turns math off, so
    ///     that the dollar signs stay text and nothing is reported even with --strict.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Math_MetadataOff_LeavesTheDollarSignsAsText()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), "# One\n\nSee $x \\foo y$ and $E=mc^2$ here.\n");
        File.WriteAllText(Path.Join(folder.Path, "printmark.yaml"), "printmark: 1\nfiles: [a.md]\nmetadata: {canvasnet-math: false}\n");
        File.WriteAllText(Path.Join(folder.Path, "on.yaml"), "printmark: 1\nfiles: [a.md]\n");

        // Act
        var off = Runner.RunSeparately(out _, out var offError, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "off.pdf", "--strict");
        var meta = Runner.RunSeparately(out _, out var metaError, folder.Path, "dotnet", _dllPath, "on.yaml", "-o", "meta.pdf", "--strict", "--meta", "canvasnet-math=false");

        // Assert
        Assert.Equal([0, 0], [off, meta]);
        Assert.DoesNotContain("PM0045", offError + metaError, StringComparison.Ordinal);
        foreach (var name in new[] { "off.pdf", "meta.pdf" })
        {
            Assert.Contains("See $x \\foo y$ and $E=mc^2$ here.", PdfFile.AllText(PdfFile.Open(Path.Join(folder.Path, name))).ReplaceLineEndings(" "), StringComparison.Ordinal);
        }
    }
}
