using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the Pandoc brace form of diagram fences (<c>```{.mermaid caption="x"}</c>) and of the links
///     to a heading of another input file (<c>[x](#heading)</c>, a Pandoc identifier being document-wide): they use only the
///     public API and read the resulting PDF file back, checking the text a reader extracts, the link annotations and where
///     their destinations are, the logical structure, the reports (and what strict mode makes of them), the project key that
///     turns the document-wide links off, the Pandoc defaults import, the accessibility and PDF/A checks, and determinism.
/// </summary>
public class PrintMarkLibraryFenceAndLinkParityTests
{
    private static readonly DateTimeOffset Date = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Every diagram language in the brace form and in the plain form, with a label, in the order of the figures.
    /// </summary>
    private const string Diagrams =
        "# Diagrams\n\nSee @fig:brace and @fig:vega.\n\n"
        + "```{.mermaid #fig:brace caption=\"Brace form\" imageClass=\"mermaid\" format=svg background=transparent}\ngraph LR\n  A[Brace start] --> B[Brace end]\n```\n\n"
        + "```mermaid caption=\"Plain form\"\ngraph LR\n  A[Plain start] --> B[Plain end]\n```\n\n"
        + "```{.plantuml caption=\"Brace plantuml\"}\n@startuml\nAlice -> Bob: hello\n@enduml\n```\n\n"
        + "```{.puml caption=\"Brace puml\"}\n@startuml\nCarol -> Dave: hi\n@enduml\n```\n\n"
        + "```{.vega-lite #fig:vega caption=\"Brace vega\"}\n{\"data\": {\"values\": [{\"a\": \"x\", \"b\": 3}, {\"a\": \"y\", \"b\": 5}]}, \"mark\": \"bar\", \"encoding\": {\"x\": {\"field\": \"a\", \"type\": \"nominal\"}, \"y\": {\"field\": \"b\", \"type\": \"quantitative\"}}}\n```\n";

    private static byte[] CompileDiagrams(string markdown, CompileOptions? options, out CompileResult result) =>
        new PrintMarkCompiler(options ?? new CompileOptions { CreationDate = Date }).Compile([new MarkdownSource("diagrams.md", markdown)], out result);

    /// <summary>
    ///     Proves that the brace form is drawn like the plain form: every diagram is a numbered figure with its caption, the
    ///     source is not printed as a listing, and a project that is strict builds it with the attributes of Pandoc as notes.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_BraceDiagrams_AreFiguresNotListings()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileDiagrams(Diagrams, null, out var result));

        // Assert: figures with captions, no listing, no diagram source
        var text = pdf.FoldedAllText;
        Assert.Contains("Figure 1: Brace form", text, StringComparison.Ordinal);
        Assert.Contains("Figure 2: Plain form", text, StringComparison.Ordinal);
        Assert.Contains("Figure 3: Brace plantuml", text, StringComparison.Ordinal);
        Assert.Contains("Figure 4: Brace puml", text, StringComparison.Ordinal);
        Assert.Contains("Figure 5: Brace vega", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Listing", text, StringComparison.Ordinal);
        Assert.DoesNotContain("graph LR", text, StringComparison.Ordinal);
        Assert.DoesNotContain("@startuml", text, StringComparison.Ordinal);

        // The label of a brace fence works with the cross-references
        Assert.Contains("See Figure 1 and Figure 5.", text, StringComparison.Ordinal);

        // The attributes of Pandoc are one note, and nothing else is reported
        Assert.True(result.Success);
        var note = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Equal(DiagnosticCodes.PandocKeyIgnored, note.Code);
        Assert.Equal("diagrams.md", note.Source);
        Assert.Equal(5, note.Line);
    }

    /// <summary>
    ///     Proves that the brace form and the plain form give the same file, to the byte, and that the Pandoc-only attributes
    ///     do not change it.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_BraceDiagram_IsTheSameFileAsThePlainForm()
    {
        // Arrange
        const string body = "graph LR\n  A[Start] --> B[End]\n";

        // Act
        var brace = CompileDiagrams("```{.mermaid caption=\"Flow\" imageClass=mermaid format=svg}\n" + body + "```\n", null, out _);
        var plain = CompileDiagrams("```mermaid caption=\"Flow\"\n" + body + "```\n", null, out _);

        // Assert
        Assert.Equal(plain, brace);
    }

    /// <summary>
    ///     Proves the structure and the links of the figures: each diagram is a figure element with a caption, the reference
    ///     is a link to the figure, and the accessibility check has no finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_BraceDiagrams_StructureAndLinks()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileDiagrams(Diagrams, null, out _));
        var elements = pdf.Elements.ToList();
        var targets = Enumerable.Range(0, pdf.PageCount)
            .SelectMany(pdf.Links)
            .Select(link => Assert.IsType<PdfGoToAction>(link.Action).Destination!)
            .ToList();

        // Assert
        Assert.Equal(5, elements.Count(element => element.Type == "Figure"));
        Assert.Equal(5, elements.Count(element => element.Type == "Caption"));
        Assert.Contains(elements, element => element.Type == "Reference" && element.Text.Contains("Figure 1", StringComparison.Ordinal));
        Assert.All(targets, target => Assert.True(target.IsResolved, target.Name));
        Assert.Contains(targets, target => target.Name == "pm:figure-1");
        Assert.Contains(targets, target => target.Name == "pm:figure-5");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the brace form is not a reason for a failure in a strict build, and that a diagram that is wrong is
    ///     reported as before (PM0026, an error when strict) in the brace form too.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_BraceDiagram_BadSourceIsPM0026()
    {
        // Act
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# A\n\n```{.mermaid caption=\"Bad\"}\nthis is ( not a diagram\n```\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        new PrintMarkCompiler(new CompileOptions { CreationDate = Date }).Compile(project, out var result);

        // Assert
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that the output with brace diagrams is identical for identical input and is PDF/A and accessible at every level.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3b, "B")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PrintMarkLibraryFenceAndLinkParity_BraceDiagrams_AreDeterministicAndPdfACompliant(PdfALevel level, string conformance)
    {
        // Arrange
        var options = new CompileOptions { CreationDate = Date, PdfA = level, AttachSources = false };

        // Act
        var first = CompileDiagrams(Diagrams, options, out var result);
        var second = CompileDiagrams(Diagrams, options, out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding or DiagnosticCodes.VectorFallback);
        Assert.Equal(conformance, pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     The MathML fences of the issue: one plain, one in the brace form with a caption.
    /// </summary>
    private const string Equations =
        "# Equations\n\n"
        + "```mathml\n<math><mi>x</mi><mo>=</mo><mn>1</mn></math>\n```\n\n"
        + "```{.mathml caption=\"An equation\"}\n<math><mi>y</mi><mo>=</mo><mn>2</mn></math>\n```\n";

    /// <summary>
    ///     Compiles one Markdown file (and the files next to it) as a strict project.
    /// </summary>
    private static byte[] CompileStrictProject(string markdown, out CompileResult result, params (string Name, string Text)[] files)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), markdown);
        foreach (var (name, text) in files)
        {
            File.WriteAllText(Path.Join(scratch.Path, name), text);
        }

        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nstrict: true\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        return new PrintMarkCompiler(new CompileOptions { CreationDate = Date, AttachSources = false }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves that the fences of the issue draw two equations as figures, the second with its numbered caption, with the
    ///     MathML source not printed as a listing, and that a strict project builds them with nothing reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_MathMlFences_AreEquationFiguresNotListings()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileStrictProject(Equations, out var result));

        // Assert
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        var text = pdf.FoldedAllText;
        Assert.Contains("Figure 1: An equation", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Listing", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<math>", text, StringComparison.Ordinal);
        var figures = pdf.Elements.Where(element => element.Type == "Figure").ToList();
        Assert.Equal(2, figures.Count);
        Assert.Equal("MathML equation", figures[0].Alt);
        Assert.Equal("An equation", figures[1].Alt);
        Assert.Single(pdf.Elements, element => element.Type == "Caption");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a MathML fence is the same file, to the byte, as the picture of an <c>.mml</c> file with the same
    ///     caption, and that <c>alt=</c> is the alternative text of the figure.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_MathMlFence_IsTheSameFileAsThePicture()
    {
        // Arrange
        const string mathMl = "<math><mi>y</mi><mo>=</mo><mn>2</mn></math>";

        // Act
        var fence = CompileStrictProject("# E\n\n```{.mathml caption=\"An equation\" width=40%}\n" + mathMl + "\n```\n", out var fenceResult);
        var picture = CompileStrictProject("# E\n\n![An equation](x.mml){width=40%}\n", out var pictureResult, ("x.mml", mathMl));
        var withAlt = CompileStrictProject("# E\n\n```mathml {alt=\"y equals two\"}\n" + mathMl + "\n```\n", out _);
        using var altPdf = PdfReadback.Open(withAlt);

        // Assert
        Assert.Empty(fenceResult.Diagnostics);
        Assert.Empty(pictureResult.Diagnostics);
        Assert.Equal(picture, fence);
        Assert.Equal("y equals two", Assert.Single(altPdf.Elements, element => element.Type == "Figure").Alt);
    }

    /// <summary>
    ///     Proves that MathML that cannot be drawn (not MathML, unfinished, or empty) is PM0026, an error in a strict
    ///     project, and that the source is then shown as code.
    /// </summary>
    [Theory]
    [InlineData("this is not MathML")]
    [InlineData("<math><mi>x</mi>")]
    [InlineData("")]
    public void PrintMarkLibraryFenceAndLinkParity_MathMlFence_CannotBeDrawn_IsPM0026(string source)
    {
        // Act
        var bytes = CompileStrictProject("# E\n\n```{.mathml caption=\"Bad\"}\n" + source + "\n```\n", out var result);

        // Assert
        Assert.False(result.Success);
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Equal(3, problem.Line);
        Assert.Contains("MathML", problem.Message, StringComparison.Ordinal);
        using var pdf = PdfReadback.Open(bytes);
        Assert.DoesNotContain(pdf.Elements, element => element.Type == "Figure");
        Assert.Contains(source, pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output with MathML fences is identical for identical input and is PDF/A and accessible at every level.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3b, "B")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PrintMarkLibraryFenceAndLinkParity_MathMlFences_AreDeterministicAndPdfACompliant(PdfALevel level, string conformance)
    {
        // Arrange
        var options = new CompileOptions { CreationDate = Date, PdfA = level, AttachSources = false };

        // Act
        var first = CompileDiagrams(Equations, options, out var result);
        var second = CompileDiagrams(Equations, options, out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding or DiagnosticCodes.VectorFallback or DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(conformance, pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Equal(2, pdf.Elements.Count(element => element.Type == "Figure" && !string.IsNullOrEmpty(element.Alt)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Writes two chapters and a project that names them, and compiles it.
    /// </summary>
    private static byte[] CompileChapters(string first, string second, string extra, CompileOptions? options, out CompileResult result, string? third = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), first);
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), second);
        var parts = "  - {id: first, files: [a.md]}\n  - {id: second, files: [b.md], start: next}\n";
        if (third is not null)
        {
            File.WriteAllText(Path.Join(scratch.Path, "c.md"), third);
            parts += "  - {id: third, files: [c.md], start: next}\n";
        }

        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), $"printmark: 1\nstrict: true\n{extra}parts:\n{parts}");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options ?? new CompileOptions { CreationDate = Date }).Compile(project, out result);
    }

    private const string Alpha = "# Alpha\n\nSee [the setup chapter](#setup-steps) and [the second one](#second-part).\n";

    private const string Setup = "# Setup steps\n\nInstall it.\n\n## Second part\n\nMore.\n";

    /// <summary>
    ///     Proves that a link to a heading of another file is a link in the PDF file with a destination that is found, on
    ///     the page of that heading, with the link text printed, in a project that is strict.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_LinkToHeadingOfOtherFile_GoesToThatHeading()
    {
        // Act
        using var pdf = PdfReadback.Open(CompileChapters(Alpha, Setup, string.Empty, null, out var result));

        // Assert: strict and clean
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var linkPage = Enumerable.Range(0, pdf.PageCount).First(page => pdf.FoldedText(page).Contains("See the setup chapter", StringComparison.Ordinal));
        var setupPage = Enumerable.Range(0, pdf.PageCount).First(page => pdf.FoldedText(page).Contains("Install it.", StringComparison.Ordinal));
        Assert.NotEqual(linkPage, setupPage);
        Assert.Contains("See the setup chapter and the second one.", pdf.FoldedText(linkPage), StringComparison.Ordinal);

        // Two links, resolved to the headings of the other file, on its page
        var links = pdf.Links(linkPage);
        Assert.Equal(2, links.Count);
        var targets = links.Select(link => Assert.IsType<PdfGoToAction>(link.Action).Destination!).ToList();
        Assert.All(targets, target =>
        {
            Assert.True(target.IsResolved, target.Name);
            Assert.Equal(setupPage, target.PageIndex);
        });
        Assert.Equal(["s2#setup-steps", "s2#second-part"], targets.Select(target => target.Name));

        // The structure has the links, and the file is accessible
        Assert.Contains(pdf.Elements, element => element.Type == "Link" && element.Text == "the setup chapter");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the key <c>document-wide-links: false</c> turns the rule off: the same link is PM0028, an error in a
    ///     strict project, and the key is read without a report.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_DocumentWideLinksOff_LinkToOtherFileIsPM0028()
    {
        // Act
        CompileChapters(Alpha, Setup, "document-wide-links: false\n", null, out var result);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.LinkTargetNotFound && d.Severity == DiagnosticSeverity.Error));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
    }

    /// <summary>
    ///     Proves that an anchor that two other files have is reported with the files (PM0043 and PM0028, errors in a strict
    ///     project), and that the link text stays without a link.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_AnchorOfTwoOtherFiles_IsReportedWithTheFiles()
    {
        // Act
        CompileChapters("# Alpha\n\nSee [setup](#setup).\n", "# Setup\n", string.Empty, null, out var result, "# Setup\n");

        // Assert
        Assert.False(result.Success);
        var ambiguous = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AmbiguousLinkTarget);
        Assert.Equal(DiagnosticSeverity.Error, ambiguous.Severity);
        Assert.Contains("b.md, c.md", ambiguous.Message, StringComparison.Ordinal);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
    }

    /// <summary>
    ///     Proves that a Pandoc defaults file (which has no key for the rule, because Pandoc always works this way) gets the
    ///     document-wide links: the files of <c>input-files</c> link to each other by the identifier of a heading.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_PandocDefaults_LinkToHeadingOfOtherFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Alpha\n\nSee [the setup chapter](#setup-steps).\n");
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), "# Setup steps\n\nText.\n");
        File.WriteAllText(Path.Join(scratch.Path, "definition.yaml"), "input-files:\n  - a.md\n  - b.md\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "definition.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CreationDate = Date }).Compile(project, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.LinkTargetNotFound or DiagnosticCodes.AmbiguousLinkTarget);
        var target = Assert.IsType<PdfGoToAction>(Assert.Single(pdf.Links(0)).Action).Destination!;
        Assert.True(target.IsResolved);
        Assert.Equal("s2#setup-steps", target.Name);
    }

    /// <summary>
    ///     Proves that a Pandoc defaults file with three files that share an anchor reports it as PM0043 with the file that
    ///     Pandoc would link to (the first in document order), and that <c>x-printmark: {anchors: first}</c> makes the link go
    ///     to that file with no report at all, also in a strict build, and the same on every run.
    /// </summary>
    [Fact]
    public void PrintMarkLibraryFenceAndLinkParity_PandocDefaults_AnchorsFirst_LinksToTheFirstFileWithTheAnchor()
    {
        // Arrange: the link is in a.md; z.md comes before b.md in the document, and both have the anchor
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Alpha\n\nSee [the setup chapter](#setup-steps).\n");
        File.WriteAllText(Path.Join(scratch.Path, "z.md"), "# Setup steps\n\nText.\n");
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), "# Setup steps\n\nMore text.\n");
        File.WriteAllText(Path.Join(scratch.Path, "plain.yaml"), "input-files:\n  - a.md\n  - z.md\n  - b.md\n");
        File.WriteAllText(Path.Join(scratch.Path, "first.yaml"), "input-files:\n  - a.md\n  - z.md\n  - b.md\nx-printmark:\n  anchors: first\n");
        using var scope = Scope.Trusted(scratch.Path);
        var strict = new ProjectOverrides { Strict = true };
        var options = new CompileOptions { CreationDate = Date };

        // Act
        var plain = PrintMarkProject.Load(scope, "plain.yaml", strict, TestContext.Current.CancellationToken);
        var plainBytes = new PrintMarkCompiler(options).Compile(plain, out var plainResult);
        var first = PrintMarkProject.Load(scope, "first.yaml", strict, TestContext.Current.CancellationToken);
        var firstBytes = new PrintMarkCompiler(options).Compile(first, out var firstResult);
        var again = new PrintMarkCompiler(options).Compile(first, out _);
        using var plainPdf = PdfReadback.Open(plainBytes);
        using var pdf = PdfReadback.Open(firstBytes);

        // Assert: the default names the winner; the setting resolves with no report
        Assert.False(plainResult.Success);
        var ambiguous = Assert.Single(plainResult.Diagnostics, d => d.Code == DiagnosticCodes.AmbiguousLinkTarget);
        Assert.Contains("Pandoc would link to the one in z.md.", ambiguous.Message, StringComparison.Ordinal);
        Assert.Empty(plainPdf.Links(0));
        Assert.True(firstResult.Success, string.Join("; ", firstResult.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(firstResult.Diagnostics, d => d.Code is DiagnosticCodes.LinkTargetNotFound or DiagnosticCodes.AmbiguousLinkTarget);
        var target = Assert.IsType<PdfGoToAction>(Assert.Single(pdf.Links(0)).Action).Destination!;
        Assert.True(target.IsResolved);
        Assert.Equal("s2#setup-steps", target.Name);
        Assert.Equal(firstBytes, again);
    }

    /// <summary>
    ///     Proves that the output with the links between files is identical for identical input and is PDF/A and accessible at every level.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3b, "B")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PrintMarkLibraryFenceAndLinkParity_LinksToOtherFiles_AreDeterministicAndPdfACompliant(PdfALevel level, string conformance)
    {
        // Arrange
        var options = new CompileOptions { CreationDate = Date, PdfA = level, AttachSources = false };

        // Act
        var first = CompileChapters(Alpha, Setup, string.Empty, options, out var result);
        var second = CompileChapters(Alpha, Setup, string.Empty, options, out _);
        using var pdf = PdfReadback.Open(first);

        // Assert
        Assert.Equal(first, second);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(conformance, pdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
