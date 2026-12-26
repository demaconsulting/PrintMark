using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of Montserrat as a bundled font family: a theme names <c>Montserrat</c>
///     without a <c>fonts</c> entry and gets its regular, bold, italic, and bold italic faces, with a file scope that
///     confines file access and in strict mode with nothing reported (no font file is read and nothing is reported as
///     missing), embedded as subsets in the PDF file and in PDF/A-3 output, and the same bytes every time.
/// </summary>
public class PrintMarkLibraryMontserratTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Theme = "printmark-theme: 1\nname: Montserrat\nstyles: {body: {font: Montserrat}, h1: {font: Montserrat}}\n";

    private const string Markdown = "# Heading\n\nPlain *italic* **bold** ***both*** text.\n";

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    /// <summary>
    ///     Opens a scope of a kind over a folder: a trusted one, or one that confines file access to the folder.
    /// </summary>
    private static Scope OpenScope(string kind, string folder) => kind switch
    {
        "within" => Scope.Contained(folder, [folder], LinkMode.Within),
        "block" => Scope.Contained(folder, [folder], LinkMode.Block),
        _ => Scope.Trusted(folder)
    };

    /// <summary>
    ///     Writes a project whose theme names Montserrat for the body and the headings (and defines no font), loads it
    ///     through a scope, and compiles it.
    /// </summary>
    private static byte[] Compile(string kind, bool strict, PdfALevel? pdfa, out CompileResult result)
    {
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("theme.yaml", Theme);
        folder.WriteText("a.md", Markdown);
        folder.WriteText("printmark.yaml", "printmark: 1\nmetadata: {title: Montserrat, date: 2026-01-01}\ntheme: [theme.yaml]\nfiles: [a.md]\n");
        using var scope = OpenScope(kind, folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date, PdfA = pdfa }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves that a theme that names Montserrat and defines no font draws the heading in the bold face and the body in
    ///     the regular, italic, bold, and bold italic faces of Montserrat, each embedded as a subset, with nothing reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MontserratWithoutFontsEntry_DrawsAllFourStyles()
    {
        // Act
        var pdf = Compile("trusted", strict: false, pdfa: null, out var result);

        // Assert: success with no diagnostic, and the four faces of the family are the fonts of the body text
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        var names = readback.Letters(0).Select(letter => letter.FontName).Where(name => name.Contains("Montserrat", StringComparison.Ordinal)).Select(name => name[7..]).Distinct().Order().ToList();
        Assert.Equal(["Montserrat-Bold", "Montserrat-BoldItalic", "Montserrat-Italic", "Montserrat-Regular"], names);
        Assert.Matches("^[A-Z]{6}\\+Montserrat", readback.Lines(0).First(line => line.Text.Contains("Heading", StringComparison.Ordinal)).FontName);
        Assert.Contains("/FontFile2", readback.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that Montserrat needs no file and no <c>fonts</c> entry: with a scope that confines file access (within
    ///     and block), and in strict mode, the document compiles with no diagnostic at all (not a font problem, not a
    ///     missing glyph), and the text is drawn in Montserrat.
    /// </summary>
    /// <param name="kind">The kind of scope: <c>within</c>, <c>block</c>, or <c>trusted</c>.</param>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData("within", false)]
    [InlineData("within", true)]
    [InlineData("block", true)]
    [InlineData("trusted", true)]
    public void PrintMarkLibrary_MontserratUnderRestrictedAccessAndStrict_ReportsNothing(string kind, bool strict)
    {
        // Act
        var pdf = Compile(kind, strict, pdfa: null, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Contains(readback.Letters(0), letter => letter.FontName.Contains("+Montserrat-Regular", StringComparison.Ordinal));
        Assert.Contains(readback.Letters(0), letter => letter.FontName.Contains("+Montserrat-BoldItalic", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that Montserrat is embedded in PDF/A-3 output at every level in a strict project with nothing reported
    ///     (no font finding and no other PDF/A finding), that the file passes the accessibility checks, and that the
    ///     fonts are embedded as subsets of the faces that the text uses.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_MontserratInPdfA_EmbedsTheFacesAndPasses(PdfALevel level)
    {
        // Act
        var pdf = Compile("within", strict: true, pdfa: level, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(readback.AccessibilityIssues);
        foreach (var face in new[] { "Montserrat-Regular", "Montserrat-Bold", "Montserrat-Italic", "Montserrat-BoldItalic" })
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{face}\\b", readback.Raw);
        }

        Assert.Contains("/FontFile2", readback.Raw, StringComparison.Ordinal);
        Assert.True(pdf.Length < 400_000, "Subsetting keeps the file far smaller than the font files.");
    }

    /// <summary>
    ///     Proves that the same input gives the same bytes every time with Montserrat.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MontserratTwice_IsByteIdentical()
    {
        // Act
        var first = Compile("trusted", strict: false, pdfa: PdfALevel.A3u, out _);
        var second = Compile("trusted", strict: false, pdfa: PdfALevel.A3u, out _);

        // Assert
        Assert.Equal(first, second);
    }
}
