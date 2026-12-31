using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests of TeX math through the public library: a document with inline, display, and numbered equations and
///     <c>@eq:</c> references compiled in memory, as a project with every file read through a scope, and with math switched
///     off, each as a tagged PDF/A file that the accessibility checks accept.
/// </summary>
public class PrintMarkLibraryMathTests
{
    private const string Chapter =
        "# Mass and energy\n\n"
        + "Einstein found that $E = mc^2$, where $E$ is energy, $m$ is mass and $c$ is the speed of light.\n"
        + "The price of a ticket is $5, or $6 at the door.\n\n"
        + "$$E = mc^2$$ {#eq:energy}\n\n"
        + "The kinetic energy $\\frac{1}{2} m v^2$ follows from @eq:kinetic, which comes later.\n\n"
        + "$$T = \\frac{1}{2} m v^2$$ {#eq:kinetic}\n\n"
        + "An unnumbered display equation stands alone:\n\n"
        + "$$\\int_0^1 x^2\\,dx = \\frac{1}{3}$$\n";

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    /// <summary>
    ///     Proves, in memory with no file, that inline, display, and numbered math compile with no diagnostics into a PDF/A-3
    ///     file with one formula element for each equation (the TeX is its alternative text), the numbers (1) and (2), the
    ///     references "Equation 2" (also the one that looks ahead) and "Equation 1", currency left as text, and that the
    ///     accessibility checker finds nothing.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Math_InMemory_InlineDisplayAndNumberedEquations(PdfALevel level)
    {
        // Arrange
        var compiler = new PrintMarkCompiler(new CompileOptions { PdfA = level, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), CompressStreams = false });
        MarkdownSource[] sources = [new("physics.md", Chapter + "\nThe first equation is @eq:energy.\n")];

        // Act
        var pdf = compiler.Compile(sources, out var result);
        var again = compiler.Compile(sources, out _);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(pdf, again);
        using var readback = PdfReadback.Open(pdf);
        var formulas = readback.Elements.Where(element => element.Type == "Formula").Select(element => element.Alt).ToList();
        Assert.Equal(
            ["E = mc^2", "E", "m", "c", "E = mc^2", "\\frac{1}{2} m v^2", "T = \\frac{1}{2} m v^2", "\\int_0^1 x^2\\,dx = \\frac{1}{3}"],
            formulas);
        var text = readback.FoldedAllText;
        Assert.Contains("(1)", text, StringComparison.Ordinal);
        Assert.Contains("(2)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("(3)", text, StringComparison.Ordinal);
        Assert.Contains("follows from Equation 2, which comes later.", text, StringComparison.Ordinal);
        Assert.Contains("The first equation is Equation 1.", text, StringComparison.Ordinal);
        Assert.Contains("The price of a ticket is $5, or $6 at the door.", text, StringComparison.Ordinal);
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a project that reads its files through a contained scope compiles the same document strictly, and that
    ///     with <c>canvasnet-math: false</c> in its metadata the same files compile with the dollar signs as text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Math_ProjectThroughAScope_IsStrictCleanAndCanBeSwitchedOff()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("physics.md", Chapter);

        // With math off there are no numbered equations, so a reference to one would have no target
        folder.WriteText("plain.md", Chapter.Replace("@eq:kinetic", "the kinetic law", StringComparison.Ordinal));
        folder.WriteText("on.yaml", "printmark: 1\nfiles: [physics.md]\nstrict: true\n");
        folder.WriteText("off.yaml", "printmark: 1\nfiles: [plain.md]\nstrict: true\nmetadata: {canvasnet-math: false}\n");
        using var scope = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var compiler = new PrintMarkCompiler(new CompileOptions { PdfA = PdfALevel.A3u, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero) });

        // Act
        var on = compiler.Compile(PrintMarkProject.Load(scope, "on.yaml", null, TestContext.Current.CancellationToken), out var onResult);
        var off = compiler.Compile(PrintMarkProject.Load(scope, "off.yaml", null, TestContext.Current.CancellationToken), out var offResult);

        // Assert
        Assert.True(onResult.Success, Describe(onResult));
        Assert.Empty(onResult.Diagnostics);
        Assert.True(offResult.Success, Describe(offResult));
        Assert.Empty(offResult.Diagnostics);
        using var onRead = PdfReadback.Open(on);
        using var offRead = PdfReadback.Open(off);
        Assert.Equal(8, onRead.Elements.Count(element => element.Type == "Formula"));
        Assert.Equal(0, offRead.Elements.Count(element => element.Type == "Formula"));
        Assert.Contains("Einstein found that $E = mc^2$, where $E$ is energy", offRead.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("$$E = mc^2$$ {#eq:energy}", offRead.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(onRead.AccessibilityIssues);
        Assert.Empty(offRead.AccessibilityIssues);
    }
}
