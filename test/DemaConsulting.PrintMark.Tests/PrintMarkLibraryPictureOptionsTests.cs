using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests of the options of a picture through the public library as a user calls it: a project of Markdown files
///     beside the pictures, compiled to a PDF/A file. The pictures of the repro of the issue (a chart with a parameter, a
///     diagram with a theme, a scale, and a fragment) are drawn with the options applied, the same bytes every time, and an
///     option that does nothing fails a strict build and only warns otherwise.
/// </summary>
public class PrintMarkLibraryPictureOptionsTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Chart =
        "{\"data\":{\"values\":[{\"a\":\"A\",\"b\":3},{\"a\":\"B\",\"b\":5}]},"
        + "\"params\":[{\"name\":\"cutoff\",\"value\":2}],\"transform\":[{\"filter\":\"datum.b > cutoff\"}],"
        + "\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";

    private static (byte[] Pdf, CompileResult Result) Build(string markdown, bool strict, PdfALevel? pdfa = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("f.vl.json", Chart);
        scratch.WriteText("d.mmd", "graph LR; A-->B");
        scratch.Write("photo.png", TestImages.Png(40, 20));
        scratch.Write("spec.pdf", TestFormats.Pdf());
        scratch.Write("draw.vsdx", TestFormats.Vsdx());
        scratch.Write("macro.vsdm", TestFormats.Vsdx());
        scratch.WriteText("guide.md", "# Guide\n\n" + markdown);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.LoadFiles(scope, ["guide.md"], new ProjectOverrides { Strict = strict });
        var pdf = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date, PdfA = pdfa }).Compile(project, out var result);
        return (pdf, result);
    }

    /// <summary>
    ///     Proves the repro of the issue as a user runs it: the five pictures are drawn with their options applied (the file
    ///     differs from the same pictures without options), nothing is reported even in a strict project, the file is a valid
    ///     PDF/A-3 file with an accessible structure of five figures, and the same input gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PictureOptions_ReproOfTheIssue_AppliedAndDeterministicInAStrictPdfAProject()
    {
        // Arrange
        const string repro = "![Both bars](f.vl.json)\n\n![One bar expected](f.vl.json){param-cutoff=4}\n\n![Dark expected](d.mmd){theme=dark}\n\n![Half size expected](d.mmd){scale=0.5}\n\n![Fragment](d.mmd#theme=dark)\n";
        const string without = "![Both bars](f.vl.json)\n\n![One bar expected](f.vl.json)\n\n![Dark expected](d.mmd)\n\n![Half size expected](d.mmd)\n\n![Fragment](d.mmd)\n";

        // Act
        var (pdf, result) = Build(repro, true, PdfALevel.A3u);
        var (again, _) = Build(repro, true, PdfALevel.A3u);
        var (plain, _) = Build(without, true, PdfALevel.A3u);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}")));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(pdf, again);
        Assert.NotEqual(pdf, plain);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(5, readback.Elements.Count(element => element.Type == "Figure"));
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that an option that does nothing (an attribute that nothing reads, a theme on a page of a PDF file, a page on
    ///     a diagram) is a PM0044 warning in a project that is not strict, with the document written, and an error in a strict
    ///     project, so that the build fails and no picture differs silently from what was asked for.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    [Theory]
    [InlineData("![x](photo.png){foo=1}\n")]
    [InlineData("![x](spec.pdf){theme=dark}\n")]
    [InlineData("![x](d.mmd#page=2)\n")]
    [InlineData("```mermaid {foo=1}\ngraph LR; A-->B\n```\n")]
    [InlineData("A ![x](photo.png){param-cutoff=4} word.\n")]
    public void PrintMarkLibrary_PictureOptions_OptionThatDoesNothing_WarnsAndFailsAStrictProject(string markdown)
    {
        // Act
        var (pdf, lax) = Build(markdown, false);
        var (_, strict) = Build(markdown, true);

        // Assert
        Assert.True(lax.Success);
        Assert.NotEmpty(pdf);
        var warning = Assert.Single(lax.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("guide.md", warning.Source?.Replace('\\', '/'));
        Assert.Equal(3, warning.Line);
        Assert.False(strict.Success);
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves the issue's <c>{page=1 dpi=96}</c> as a user runs it: no PM0044 even in a strict project, a valid PDF/A-3
    ///     file with an accessible structure, the same bytes every time; <c>dpi</c> sets the pixels of the page (the image
    ///     is twice as wide at 192 as at 96) and not its placed size, the default is unchanged by a <c>dpi</c> equal to the
    ///     one of the figure style, and a different <c>dpi</c> gives a different file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PictureOptions_DpiOnAPdfPage_SetsThePixelsNotTheSizeAndIsDeterministic()
    {
        // Act
        var (low, result) = Build("![Page](spec.pdf){page=1 dpi=96 width=2in}\n", true, PdfALevel.A3u);
        var (again, _) = Build("![Page](spec.pdf){page=1 dpi=96 width=2in}\n", true, PdfALevel.A3u);
        var (high, _) = Build("![Page](spec.pdf){page=1 dpi=192 width=2in}\n", true, PdfALevel.A3u);
        var (plain, _) = Build("![Page](spec.pdf){page=1 width=2in}\n", true, PdfALevel.A3u);
        var (styleDpi, _) = Build("![Page](spec.pdf){page=1 dpi=300 width=2in}\n", true, PdfALevel.A3u);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}")));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(low, again);
        Assert.NotEqual(low, high);
        Assert.NotEqual(low, plain);
        Assert.Equal(plain, styleDpi);
        using var readback = PdfReadback.Open(low);
        Assert.Equal(1, readback.Elements.Count(element => element.Type == "Figure"));
        Assert.Empty(readback.AccessibilityIssues);
        Assert.Equal(192, ImageWidth(low));
        Assert.Equal(384, ImageWidth(high));
        Assert.Equal(600, ImageWidth(plain));
        Assert.Equal(PlacedSize(low), PlacedSize(high));
        Assert.Equal(PlacedSize(low), PlacedSize(plain));
        Assert.Equal(144, PlacedSize(low).Width, 0.5);
    }

    /// <summary>
    ///     Proves <c>dpi</c> with a Markdown <c>width</c> on a Visio page (<c>.vsdx</c> and <c>.vsdm</c>) as a user runs it: no
    ///     PM0044 or PM0025 even in a strict project, a valid PDF/A-3 file, the same bytes every time; the 4 by 3 inch page
    ///     placed 2 inches wide has 2 times the dpi pixels across (192 at 96, 384 at 192), the placed size is the same for
    ///     both values and without the option, and a different <c>dpi</c> gives a different file.
    /// </summary>
    /// <param name="name">The Visio file.</param>
    [Theory]
    [InlineData("draw.vsdx")]
    [InlineData("macro.vsdm")]
    public void PrintMarkLibrary_PictureOptions_DpiWithWidthOnAVisioPage_SetsThePixelsNotTheSizeAndIsDeterministic(string name)
    {
        // Act
        var (low, result) = Build($"![Drawing]({name}){{page=1 dpi=96 width=2in}}\n", true, PdfALevel.A3u);
        var (again, _) = Build($"![Drawing]({name}){{page=1 dpi=96 width=2in}}\n", true, PdfALevel.A3u);
        var (high, highResult) = Build($"![Drawing]({name}){{page=1 dpi=192 width=2in}}\n", true, PdfALevel.A3u);
        var (plain, _) = Build($"![Drawing]({name}){{page=1 width=2in}}\n", true, PdfALevel.A3u);

        // Assert: nothing is reported, the file is valid and deterministic, and only the pixels follow the dpi
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}")));
        Assert.All([result, highResult], r => Assert.DoesNotContain(r.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PictureOptionIgnored or DiagnosticCodes.ImageNotDecodable);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Equal(low, again);
        Assert.NotEqual(low, high);
        Assert.Equal(192, ImageWidth(low));
        Assert.Equal(384, ImageWidth(high));
        Assert.Equal(PlacedSize(low), PlacedSize(high));
        Assert.Equal(PlacedSize(low), PlacedSize(plain));
        Assert.Equal(144, PlacedSize(low).Width, 0.5);
    }

    /// <summary>
    ///     Proves that a <c>dpi</c> that cannot be used (out of range, not a number, or on a picture that has no resolution)
    ///     is a PM0044 warning with the document written at the dpi of the figure style, and an error in a strict project.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    [Theory]
    [InlineData("![x](spec.pdf){page=1 dpi=35}\n")]
    [InlineData("![x](spec.pdf){page=1 dpi=1201}\n")]
    [InlineData("![x](spec.pdf){page=1 dpi=abc}\n")]
    [InlineData("![x](photo.png){dpi=96}\n")]
    [InlineData("![x](d.mmd){dpi=96}\n")]
    public void PrintMarkLibrary_PictureOptions_DpiThatCannotBeUsed_WarnsAndFailsAStrictProject(string markdown)
    {
        // Act
        var (pdf, lax) = Build(markdown, false);
        var (_, strict) = Build(markdown, true);

        // Assert
        Assert.True(lax.Success);
        Assert.NotEmpty(pdf);
        var warning = Assert.Single(lax.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("'dpi=", warning.Message, StringComparison.Ordinal);
        Assert.False(strict.Success);
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored && d.Severity == DiagnosticSeverity.Error);
    }

    private static int ImageWidth(byte[] pdf)
    {
        var raw = System.Text.Encoding.Latin1.GetString(pdf);
        var match = System.Text.RegularExpressions.Regex.Match(raw, @"/Subtype\s*/Image\b[^>]*?/Width\s+(\d+)|/Width\s+(\d+)[^>]*?/Subtype\s*/Image", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.True(match.Success, "no image object");
        return int.Parse(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static (double Width, double Height) PlacedSize(byte[] pdf)
    {
        var raw = System.Text.Encoding.Latin1.GetString(pdf);
        var match = System.Text.RegularExpressions.Regex.Match(raw, @"q\s+([\d.]+)\s+0\s+0\s+([\d.]+)\s+[\d.-]+\s+[\d.-]+\s+cm\s*/\w+\s+Do", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.True(match.Success, "no placed image");
        return (double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), double.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    ///     Proves that a value that cannot be used (a size together with a scale) is a picture that cannot be drawn, reported
    ///     as PM0025, and not as an option that does nothing, and that the line of text that names the image is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PictureOptions_SizeWithScale_IsAPictureThatCannotBeDrawn()
    {
        // Act
        var (pdf, result) = Build("![Conflict](d.mmd){size=200x100 scale=2}\n", false);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains("[Image: Conflict]", readback.AllText, StringComparison.Ordinal);
        Assert.Equal(0, Layout.FigureWorkspace.ImageObjectCount(readback));
    }
}
