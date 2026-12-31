using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of TeX math: inline and display equations drawn as vector graphics with the
///     formula structure (alternative text and replacement text of the TeX), numbered equations and their references, a valid
///     PDF/A-3 file that passes the accessibility checks, bytes that are the same every time, equations that cannot be drawn
///     (a warning, an error in a strict project, the source shown), and the switch <c>canvasnet-math: false</c> from the front
///     matter and from the project.
/// </summary>
public class PrintMarkCompilerMathTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Document =
        "# Energy\n\n"
        + "Let $E$ be the energy and $m$ the mass; with $c$ the speed of light, $E = mc^2$ and $\\frac{a}{b}$ hold.\n\n"
        + "$$\\int_0^\\infty e^{-x^2}\\,dx = \\frac{\\sqrt{\\pi}}{2}$$\n\n"
        + "$$E = mc^2$$ {#eq:energy}\n\n"
        + "As @eq:energy shows, and @eq:later says too.\n\n"
        + "$$\\sum_{i=1}^{n} i = \\frac{n(n+1)}{2}$$ {#eq:later}\n";

    private static CompileOptions Options(PdfALevel? pdfa = null) => new() { CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    private static byte[] Compile(string markdown, out CompileResult result, PdfALevel? pdfa = null) =>
        new PrintMarkCompiler(Options(pdfa)).Compile([new MarkdownSource("doc/report.md", markdown)], out result);

    /// <summary>
    ///     Proves that a document with inline, display, and numbered math compiles with nothing reported, and that the
    ///     equations are formula elements of the structure with the TeX as their alternative text, one for each equation, in
    ///     reading order, and that no equation is an image.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Math_IsFormulaStructureWithTheTexAsAlternativeText()
    {
        // Act
        var pdf = Compile(Document, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        var formulas = readback.Elements.Where(element => element.Type == "Formula").ToList();
        Assert.Equal(
            ["E", "m", "c", "E = mc^2", "\\frac{a}{b}", "\\int_0^\\infty e^{-x^2}\\,dx = \\frac{\\sqrt{\\pi}}{2}", "E = mc^2", "\\sum_{i=1}^{n} i = \\frac{n(n+1)}{2}"],
            formulas.Select(formula => formula.Alt));
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Figure");
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the text of the page is the sentence and the number of the equation (the equation itself is a drawing),
    ///     that the references to the numbered equations read "Equation 1" and "Equation 2" (also the one that looks ahead), and
    ///     that the TeX of an equation is its replacement text, so that copying the equation gives the TeX.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_NumberedMath_HasNumbersReferencesAndReplacementText()
    {
        // Act
        var pdf = Compile(Document, out _);

        // Assert
        using var readback = PdfReadback.Open(pdf);
        var text = readback.FoldedAllText;
        Assert.Contains("(1)", text, StringComparison.Ordinal);
        Assert.Contains("(2)", text, StringComparison.Ordinal);
        Assert.Contains("As Equation 1 shows, and Equation 2 says too.", text, StringComparison.Ordinal);
        Assert.Contains("E = mc^2", text, StringComparison.Ordinal);
        Assert.Contains("\\frac{a}{b}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("$", text, StringComparison.Ordinal);
        Assert.Contains("/ActualText (E = mc^2)", readback.Raw, StringComparison.Ordinal);
        Assert.Contains("/ActualText (\\\\frac{a}{b})", readback.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the equations are vector graphics: the page has path operators and text operators for them and the file
    ///     holds no image of an equation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Math_IsDrawnAsVectorsNotImages()
    {
        // Act
        var pdf = Compile("$$\\frac{a}{b} + \\sqrt{x}$$\n", out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        using var readback = PdfReadback.Open(pdf);
        var operators = readback.Operators(0);
        Assert.Contains("f", operators);
        Assert.DoesNotContain("Do", operators);
        Assert.DoesNotContain("/Subtype /Image", readback.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document with math is a valid PDF/A-3 file at every level, passes the accessibility checks, and has no
    ///     diagnostics.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_Math_IsPdfAAndAccessible(PdfALevel level)
    {
        // Act
        var pdf = Compile(Document, out var result, level);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the same input gives the same bytes every time, and that the output differs from the output of the same
    ///     document without the equations.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Math_IsDeterministic()
    {
        // Act
        var first = Compile(Document, out _);
        var second = Compile(Document, out _);
        var without = Compile(Document.Replace("$", string.Empty, StringComparison.Ordinal), out _);

        // Assert
        Assert.Equal(first, second);
        Assert.NotEqual(first, without);
    }

    /// <summary>
    ///     Proves that currency is text: no formula, no diagnostic, and the text is shown as it was written.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Currency_IsNotMath()
    {
        // Act
        var pdf = Compile("It costs $5 and $6, or $20,000 and $30,000 in total.\n\nA \\$x$ is an escaped sign, and a $ b $ is spaced.\n", out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("It costs $5 and $6, or $20,000 and $30,000 in total.", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("A $x$ is an escaped sign, and a $ b $ is spaced.", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Formula");
    }

    /// <summary>
    ///     Proves that an equation that cannot be drawn is shown as its TeX source (nothing is lost) and reported as PM0045, a
    ///     warning: an unsupported command, a syntax error, and a character that no font has.
    /// </summary>
    /// <param name="tex">The TeX of the equation.</param>
    /// <param name="expected">What the message says.</param>
    [Theory]
    [InlineData("x \\foo y", "\\foo")]
    [InlineData("\\frac{a", "syntax error")]
    [InlineData("\\text{\u6F22}", "no glyph")]
    public void PrintMarkCompiler_Compile_MathProblem_IsShownAsSourceAndReportedAsPM0045(string tex, string expected)
    {
        // Act
        var pdf = Compile($"Before ${tex}$ after.\n", out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Equal("doc/report.md", problem.Source);
        Assert.Equal(1, problem.Line);
        Assert.Contains(expected, problem.Message, StringComparison.Ordinal);
        Assert.True(result.Success, Describe(result));
        using var readback = PdfReadback.Open(pdf);
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Formula");
        Assert.Contains("Before $", readback.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a strict project makes PM0045 an error that fails the build, and the same project that is not strict
    ///     succeeds with a warning, for an inline and a display equation, and that a project with valid math is strict clean.
    /// </summary>
    /// <param name="markdown">The Markdown of the document.</param>
    [Theory]
    [InlineData("Text $x \\foo y$ here.\n")]
    [InlineData("$$x \\foo y$$ {#eq:bad}\n")]
    [InlineData("# Heading $x \\foo y$\n")]
    [InlineData("| a |\n|---|\n| $x \\foo y$ |\n")]
    [InlineData("[the $x \\foo y$ page](https://example.com)\n")]
    public void PrintMarkCompiler_Compile_StrictProject_MathProblemFailsTheBuild(string markdown)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# A\n\n" + markdown);
        using var scope = Scope.Trusted(folder.Path);
        var compiler = new PrintMarkCompiler(Options());

        // Act
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken), out var strict);
        compiler.Compile(PrintMarkProject.LoadFiles(scope, ["a.md"], new ProjectOverrides(), TestContext.Current.CancellationToken), out var lax);

        // Assert
        Assert.False(strict.Success, Describe(strict));
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem && d.Severity == DiagnosticSeverity.Error);
        Assert.True(lax.Success, Describe(lax));
        Assert.Contains(lax.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem && d.Severity == DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves that a project (a list of files) with inline, display, and numbered math compiles strictly at every PDF/A
    ///     level with no diagnostics, reading the files through a scope, and that the equation numbers and references work
    ///     across the files of the document.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_Compile_ProjectWithMath_IsStrictCleanAtEveryPdfALevel(PdfALevel level)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("one.md", "# One\n\nSee @eq:two and $a_b$.\n\n$$a = b$$ {#eq:one}\n");
        folder.WriteText("two.md", "# Two\n\nAnd @eq:one.\n\n$$c = \\frac{d}{e}$$ {#eq:two}\n");
        using var scope = Scope.Trusted(folder.Path);
        var project = PrintMarkProject.LoadFiles(scope, ["one.md", "two.md"], new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);

        // Act
        var pdf = new PrintMarkCompiler(Options(level)).Compile(project, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("See Equation 2 and", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("And Equation 1.", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Equal(3, readback.Elements.Count(element => element.Type == "Formula"));
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that math inside a heading, a table cell, and a link is drawn (this replaces the earlier behavior that showed
    ///     the TeX source of the math in these places and reported each as PM0045): nothing is reported, the equations are
    ///     formula elements, and none of the dollar signs is written as text.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MathInHeadingCellAndLink_IsDrawnAndNotReported()
    {
        // Act
        var pdf = Compile("# The $O(n)$ bound\n\n| a | b |\n|---|---|\n| $x$ | y |\n\n[the $z$ page](https://example.com) and $w$ fine.\n", out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);

        // The running header shows the title, which is taken from the heading: plain text, so its TeX source is typed
        Assert.DoesNotContain("$", readback.FoldedAllText.Replace("The $O(n)$ bound", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(["O(n)", "x", "z", "w"], readback.Elements.Where(element => element.Type == "Formula").Select(element => element.Alt));
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>canvasnet-math: false</c> in the front matter of the sources turns math off: the dollar signs stay
    ///     plain text, nothing is reported (not even for TeX that would be a problem), and there is no formula.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FrontMatterMathOff_LeavesTheDollarSignsAsText()
    {
        // Arrange
        const string markdown = "---\ncanvasnet-math: false\n---\n\n# T\n\nTeX like $x \\foo y$ and $\\frac{a$ and $$E=mc^2$$ {#eq:e} stays.\n";

        // Act
        var pdf = Compile(markdown, out var result);
        var on = Compile(markdown.Replace("canvasnet-math: false", "canvasnet-math: true", StringComparison.Ordinal), out var onResult);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("TeX like $x \\foo y$ and $\\frac{a$ and $$E=mc^2$$ {#eq:e} stays.", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain(readback.Elements, element => element.Type == "Formula");
        Assert.Contains(onResult.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem);
        Assert.NotEqual(pdf, on);
    }

    /// <summary>
    ///     Proves that <c>canvasnet-math: false</c> as project metadata (and as an override of the project) turns math off,
    ///     also in a strict project, and that without it the same document is drawn.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ProjectMathOff_LeavesTheDollarSignsAsText()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", "# A\n\nValue $x \\foo y$ and $E=mc^2$.\n");
        folder.WriteText("printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {canvasnet-math: false}\nstrict: true\n");
        folder.WriteText("plain.yaml", "printmark: 1\nfiles: [a.md]\nstrict: true\n");
        using var scope = Scope.Trusted(folder.Path);
        var compiler = new PrintMarkCompiler(Options());

        // Act
        var off = compiler.Compile(PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken), out var offResult);
        var overridden = compiler.Compile(
            PrintMarkProject.Load(scope, "plain.yaml", new ProjectOverrides { Meta = new Dictionary<string, string> { ["canvasnet-math"] = "false" } }, TestContext.Current.CancellationToken),
            out var overriddenResult);
        compiler.Compile(PrintMarkProject.Load(scope, "plain.yaml", null, TestContext.Current.CancellationToken), out var onResult);

        // Assert
        Assert.True(offResult.Success, Describe(offResult));
        Assert.Empty(offResult.Diagnostics);
        Assert.Empty(overriddenResult.Diagnostics);
        Assert.Equal(off, overridden);
        using var readback = PdfReadback.Open(off);
        Assert.Contains("Value $x \\foo y$ and $E=mc^2$.", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.False(onResult.Success);
        Assert.Contains(onResult.Diagnostics, d => d.Code == DiagnosticCodes.MathProblem && d.Severity == DiagnosticSeverity.Error);
    }
}
