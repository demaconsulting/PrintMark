using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the host fallback fonts of the library (<see cref="CompileOptions.FallbackFonts"/>): a host that
///     holds a CJK font in memory draws Japanese and Chinese words in a title and in the body of a strict document with no
///     theme folder and no installed font, the file passes the checks for PDF/A-3 (levels a, b, and u) and PDF/UA that the
///     library runs, the characters are in the text of the file, and the output is identical for identical input.
/// </summary>
public class PrintMarkLibraryHostFallbackFontsTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     A report with a CJK title (in the front matter and as the heading) and CJK words in the body.
    /// </summary>
    private static readonly MarkdownSource[] Report =
        [new("report.md", "---\ntitle: \"Report \u65E5\u672C\u8A9E\"\nlang: en-US\n---\n\n# Report \u65E5\u672C\u8A9E\n\nJapanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587 in the body.\n")];

    /// <summary>
    ///     Makes the options of a strict-clean compilation: the host CJK font and a face source that fails when asked, so that
    ///     no installed font can be used.
    /// </summary>
    /// <param name="level">The PDF/A level, or <see langword="null"/> for none.</param>
    /// <returns>The options.</returns>
    private static CompileOptions Options(PdfALevel? level) => new()
    {
        FallbackFonts = [CustomFontsHostFallbackTests.Host("PrintMarkTestCjk-Regular.ttf")],
        PdfA = level,
        CreationDate = Date,
        CompressStreams = false,
        SystemFaceSource = () => throw new InvalidOperationException("The installed fonts must not be consulted.")
    };

    /// <summary>
    ///     Proves the acceptance case of the issue: the CJK title and body draw with the host font, nothing is reported
    ///     (nothing is replaced, nothing needs an installed font, a strict build would pass), and the characters are in the
    ///     text of the file, at every PDF/A-3 level and without PDF/A, where neither the PDF/A check nor the accessibility
    ///     check finds anything.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_HostFallbackFonts_CjkTitleAndBody_IsCleanPdfA3AndPdfUaValid(PdfALevel? level)
    {
        // Act
        var bytes = new PrintMarkCompiler(Options(level)).Compile(Report, out var result);

        // Assert: what the compiler and its checks report
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.MissingGlyph or DiagnosticCodes.FontProblem or DiagnosticCodes.SystemFontUsed or DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);

        // Assert: what a reader of the file sees: the words as text (the ToUnicode map is right), the title in the information
        using var pdf = PdfReadback.Open(bytes);
        Assert.Contains("Report \u65E5\u672C\u8A9E", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587 in the body.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("?", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
        if (level is not null)
        {
            Assert.Empty(PdfAChecker.Check(pdf.Document));
        }

        // Assert: the host font is embedded as a subset of what is drawn
        var fonts = EmbeddedFontReadback.ByFont(pdf);
        Assert.Contains(fonts, font => font.Key.Contains("PrintMarkTestCJK", StringComparison.Ordinal));
        Assert.All(fonts.Values, font => Assert.Equal(font.Drawn.Order(), font.Embedded.Order()));
    }

    /// <summary>
    ///     Proves that the output is identical across runs and across compilers: the same document and fonts give the same
    ///     bytes when the font bytes are made apart, with the streams not compressed so that the runtime does not matter.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostFallbackFonts_OutputIsByteIdenticalAcrossRuns()
    {
        // Act
        var first = new PrintMarkCompiler(Options(PdfALevel.A3u)).Compile(Report, out _);
        var second = new PrintMarkCompiler(Options(PdfALevel.A3u)).Compile(Report, out _);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a document that the bundled fonts cover is not changed by the option: the same bytes with the host
    ///     font and without it, so a host that always passes its font changes nothing for the documents that do not need it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HostFallbackFonts_DocumentWithoutTheCharacters_OutputIsUnchanged()
    {
        // Arrange
        MarkdownSource[] latin = [new("a.md", "# Title\n\nSome text with a check \u2713 and caf\u00E9.\n")];
        var without = new CompileOptions { PdfA = PdfALevel.A3u, CreationDate = Date, CompressStreams = false };

        // Act
        var with = new PrintMarkCompiler(Options(PdfALevel.A3u)).Compile(latin, out _);
        var plain = new PrintMarkCompiler(without).Compile(latin, out _);

        // Assert
        Assert.Equal(plain, with);
    }
}
