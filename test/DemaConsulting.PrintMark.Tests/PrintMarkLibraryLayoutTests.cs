using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of the layout features of themed projects: mirrored margins with a gutter, header and footer rows
///     with fields and rules, page identity and the two-pass layout, per-part templates, heading numbers, kerning,
///     justification, and custom fonts. Like the tests of <see cref="PrintMarkLibraryTests"/> they load a project from a
///     scratch folder, compile it, and read the finished PDF file back, without knowing the stages in between.
/// </summary>
public class PrintMarkLibraryLayoutTests
{
    private const string Heading = "# Alpha\n\nAlpha text.\n\n# Beta\n\nBeta text.\n\n# Gamma\n\nGamma text.\n";

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static PdfReadback Build(ScratchDirectory scratch, string project, out CompileResult result, CompileOptions? options = null)
    {
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, project);
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(options ?? new CompileOptions { CompressStreams = false }).Compile(loaded, out result);
        return PdfReadback.Open(bytes);
    }

    private static string Words(int count) => string.Join(' ', Enumerable.Range(0, count).Select(i => "word" + (i % 17)));

    /// <summary>
    ///     Proves the look of the sample theme: mirrored footer <c>Page X of Y</c>, a double rule under the header and a
    ///     single rule above the footer, header text swapped on verso pages, and a frame that moves with the gutter.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SampleTheme_DrawsFurnitureRulesAndMirroredFrame()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Samples", "themes", "build-notes.theme.yaml"), Path.Join(scratch.Path, "t.yaml"));
        Write(scratch, "a.md", Heading.Replace("text.", Words(40), StringComparison.Ordinal));
        Write(scratch, "printmark.yaml", """
            printmark: 1
            theme: [t.yaml]
            metadata: {title: Guide, docnumber: DN, version: "1", company: Acme, customer: Client, company-address: Addr, docrev: B}
            files: [a.md]
            """);

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out var result);

        // Assert: three pages (every H1 starts a page), page X of Y counts all of them
        Assert.Equal(3, pdf.PageCount);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains("Page 1 of 3", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("DN-1", pdf.Text(0), StringComparison.Ordinal);
        Assert.True(pdf.Lines(0).First(l => l.Text.Contains("DN-1", StringComparison.Ordinal)).Left < 100, "the recto header id starts at the left");
        Assert.True(pdf.Lines(1).First(l => l.Text.Contains("DN-1", StringComparison.Ordinal)).Left > 300, "the verso header id is on the right");
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);

        // The rules: two header lines and one footer line, each as wide as the frame, which moves by the gutter
        var recto = pdf.Rectangles(0);
        var verso = pdf.Rectangles(1);
        Assert.Equal(3, recto.Count);
        Assert.All(recto, r => Assert.Equal(450, r.Width, 0.5));
        Assert.All(recto, r => Assert.Equal(90, r.Left, 0.5));
        Assert.All(verso, r => Assert.Equal(72, r.Left, 0.5));
        Assert.Equal(4, (recto[1].Top + recto[1].Height) - recto[0].Top, 0.05);
        Assert.Equal(1, recto[2].Height, 0.05);
    }

    /// <summary>
    ///     Proves that <c>{section}</c> follows the headings and that a heading style with <c>start: next</c> starts pages.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SectionField_FollowsLevelOneHeadings()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", Heading);
        Write(scratch, "printmark.yaml", """
            printmark: 1
            files: [a.md]
            overrides:
              styles: {h1: {start: next}}
              page-templates: {default: {header: {all: {left: "Sec: {section}"}}}}
            """);

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out _);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("Sec: Alpha", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Sec: Beta", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Sec: Gamma", pdf.Text(2), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves per-part templates and start rules: a part with another template starts a page, <c>start: next</c> too,
    ///     and the page count of <c>Page X of Y</c> covers all parts.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Parts_UseTheirTemplatesAndCountTogether()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "c.md", "Third part.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: one, files: [a.md], template: plain}
              - {id: two, files: [b.md]}
              - {id: three, files: [c.md], start: next}
            overrides:
              page-templates:
                plain: {footer: {all: {center: "P{page}/{pages} {part}"}}}
            """);

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out var result);

        // Assert: a different template and start: next both start pages; the second and third part use the default footer
        Assert.Equal(3, pdf.PageCount);
        Assert.Contains("P1/3 one", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 3 of 3", pdf.Text(2), StringComparison.Ordinal);
        Assert.Contains("Second part.", pdf.Text(1), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that parts that continue with the same template share a page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Parts_SameTemplateAndStartAny_ShareAPage()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "First part.\n");
        Write(scratch, "b.md", "Second part.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: one, files: [a.md]}\n  - {id: two, files: [b.md]}\n");

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out _);

        // Assert
        Assert.Equal(1, pdf.PageCount);
    }

    /// <summary>
    ///     Proves PM0023 for an unknown template and PM0021 for templates of different page sizes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BadTemplates_ReportPm0023AndWidthMismatch()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "A.\n");
        Write(scratch, "b.md", "B.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            parts:
              - {id: one, files: [a.md], template: missing}
              - {id: two, files: [b.md], template: big, first-template: narrow, start: next}
            overrides:
              page-templates:
                big: {size: a4}
                narrow: {size: a4, margins: {left: 3in}}
            """);

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out var result);

        // Assert: a different page size alone is fine; a first-page template with another content width is not
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Message.Contains("missing", StringComparison.Ordinal));
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.GeometryMismatch && d.Message.Contains("narrow", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves heading numbers with the project depth and the theme format.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingNumbers_UseFormatAndDepth()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# One\n\n## Two\n\n### Three\n\nText.\n");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            files: [a.md]
            heading-numbers: {enabled: true, depth: 2}
            overrides: {heading-numbers: {format: "{1}.{2}"}}
            """);

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out _);

        // Assert
        var text = pdf.FoldedText(0);
        Assert.Contains("1 One", text, StringComparison.Ordinal);
        Assert.Contains("1.1 Two", text, StringComparison.Ordinal);
        Assert.Contains("Three", text, StringComparison.Ordinal);
        Assert.DoesNotContain("1.1.1", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves kerning on measure and draw: a kerned line is exactly as much narrower as the font library measured, and a
    ///     justified line still ends at the right edge of the frame.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Kerning_DrawnWidthEqualsMeasuredWidth()
    {
        // Arrange
        const string text = "AVATAR To Wa Typography";
        using var kerned = ScratchDirectory.Create("printmark_test_");
        Write(kerned, "a.md", text + "\n");
        Write(kerned, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        using var plain = ScratchDirectory.Create("printmark_test_");
        Write(plain, "a.md", text + "\n");
        Write(plain, "printmark.yaml", "printmark: 1\nfiles: [a.md]\noverrides: {typography: {kerning: false}}\n");

        // Act
        using var on = Build(kerned, "printmark.yaml", out _);
        using var off = Build(plain, "printmark.yaml", out _);
        var line = (on: on.Lines(0)[0], off: off.Lines(0)[0]);

        // Assert
        var expected = new FontLibrary(false).Resolve("Liberation Sans", false, false).Measure(text, 11)
            - new FontLibrary(true).Resolve("Liberation Sans", false, false).Measure(text, 11);
        Assert.True(expected > 3, "the sample text has real kerning pairs");
        Assert.Equal(expected, (line.off.Right - line.off.Left) - (line.on.Right - line.on.Left), 0.05);
    }

    /// <summary>
    ///     Proves that justified, kerned lines end at the right edge of the frame.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Justified_KernedLines_FillTheFrame()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "Typography " + Words(120) + " AVATAR Waves.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out _, new CompileOptions { Justify = true, CompressStreams = false });

        // Assert: every line but the last ends at the right margin (letter, one-inch margins)
        var lines = pdf.Lines(0).Where(l => l.Top > 72 && l.Bottom < 720).ToList();
        Assert.True(lines.Count > 3);
        Assert.All(lines.Take(lines.Count - 1), l => Assert.Equal(540, l.Right, 1.5));
    }

    /// <summary>
    ///     Proves that a custom CFF OpenType family (<c>.otf</c>) is used and subset: no diagnostic at all (the Info that
    ///     said such a face is embedded whole is gone), the font is embedded with a subset tag, and the file stays small.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomCffFont_IsSubsetWithoutDiagnostic()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes", "fonts"));
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.otf"));
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {body: {regular: fonts/Body-Regular.otf}}\nstyles: {body: {font: body}}\n");
        Write(scratch, "a.md", "Custom CFF font text AVATAR.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\n");

        // Act
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: no PM0018 of any severity, the text is drawn with the CFF font, embedded as a subset
        Assert.DoesNotContain(loaded.Diagnostics.Concat(result.Diagnostics), d => d.Code == DiagnosticCodes.FontProblem);
        var line = pdf.Lines(0).First(l => l.Text.Contains("Custom", StringComparison.Ordinal));
        Assert.Matches("^[A-Z]{6}\\+", line.FontName);

        // The font program is a CID-keyed CFF subset (CIDFontType0C), a fraction of the whole font file
        var fontSize = new FileInfo(Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.otf")).Length;
        var program = System.Text.RegularExpressions.Regex.Match(System.Text.Encoding.Latin1.GetString(bytes), "/Subtype /CIDFontType0C[^>]*?/Length (\\d+)");
        Assert.True(program.Success, "the font program is a CIDFontType0C stream");
        Assert.True(long.Parse(program.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) < fontSize / 2, $"the font program holds a subset of the {fontSize} byte font");
    }

    /// <summary>
    ///     Proves a custom TrueType family: found next to the theme file, used by a style, and embedded; and that a font that
    ///     is not a font is PM0018.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomFont_IsLoadedAndUsed_AndBadFontIsPm0018()
    {
        // Arrange: a copy of a bundled TrueType font under another name stands for a custom font
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes", "fonts"));
        File.WriteAllBytes(Path.Join(scratch.Path, "themes", "fonts", "Body-Regular.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());

        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {body: {regular: fonts/Body-Regular.ttf}}\nstyles: {body: {font: body}}\n");
        Write(scratch, "a.md", "Custom font text.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [themes/t.yaml]\n");
        Write(scratch, "themes/bad.yaml", "printmark-theme: 1\nfonts: {junk: {regular: fonts/junk.ttf}}\n");
        Write(scratch, "themes/fonts/junk.ttf", "this is not a font");
        Write(scratch, "bad.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [themes/bad.yaml]\n");

        // Act
        using var pdf = Build(scratch, "printmark.yaml", out var result);
        using var scope = Scope.Trusted(scratch.Path);
        var bad = PrintMarkProject.Load(scope, "bad.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("LiberationSerif", pdf.Lines(0).First(l => l.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.True(bad.HasErrors);
        Assert.Contains(bad.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("junk.ttf", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a custom font outside the allowed roots is refused by the file scope.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomFont_OutsideScope_IsRefused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var outside = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/t.yaml", $"printmark-theme: 1\nfonts: {{body: {{regular: \"{outside.Path.Replace('\\', '/')}/x.ttf\"}}}}\n");
        Write(outside, "x.ttf", "x");
        Write(scratch, "p/a.md", "A.\n");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
        using var scope = Scope.Create(new ScopeOptions { BaseDirectory = Path.Join(scratch.Path, "p"), LinkMode = LinkMode.Within, Roots = ["."] });

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
    }

    /// <summary>
    ///     Proves that body text in a theme font that has no space glyph keeps its word spacing in the PDF file: the
    ///     words are separated by the space of a chain face, the text of the file has the spaces, and the line is as wide
    ///     as it was measured, with no diagnostic.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Themes_FontWithoutSpace_KeepsTheWordSpacing()
    {
        // Arrange: a theme font with the ASCII letters but no space glyph, used for the body text
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "assets"));
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestNoSpace-Regular.otf"), Path.Join(scratch.Path, "assets", "NoSpace.otf"));
        var theme = new ThemeSource(
            "nospace",
            "printmark-theme: 1\nfonts: {nospace: {regular: NoSpace.otf}}\nstyles: {body: {font: nospace}}\n")
        {
            BaseFolder = "assets"
        };
        Write(scratch, "a.md", "alpha beta gamma delta\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var result = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, Themes = [theme] })
            .Compile([MarkdownSource.FromFile(scope, "a.md")], scope, "out.pdf");
        using var pdf = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "out.pdf")));
        var line = pdf.Lines(0).First(l => l.Text.Contains("alpha", StringComparison.Ordinal));

        // Assert: nothing is reported, the words are separated, and the line is wider than the words alone
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("alpha beta gamma delta", PdfReadback.Fold(line.Text));
        var assets = Scope.Trusted(Path.Join(scratch.Path, "assets"));
        using (assets)
        {
            var face = new FontLibrary(kerning: false, CustomFonts.Load([new FontSpec("nospace", "NoSpace.otf", null, null, null)], assets, [])).Resolve("nospace", false, false);
            Assert.Equal(face.Measure("alpha beta gamma delta", line.FontSize), line.Right - line.Left, 2);
        }
    }

    /// <summary>
    ///     Proves at the level of the library that one in-memory theme styles a compilation of Markdown sources and a
    ///     project alike: the paper size, a custom font from the base folder, and a header text come out the same, with no
    ///     file written for the theme and the files of the project left untouched.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Themes_InMemoryTheme_StylesPlainAndProjectCompiles()
    {
        // Arrange: a theme as text with a paper size, a custom font from the folder "assets", and a running header
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "assets"));
        File.WriteAllBytes(Path.Join(scratch.Path, "assets", "Body-Regular.ttf"), DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());

        var theme = new ThemeSource(
            "brand-theme",
            "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.ttf}}\nstyles: {body: {font: body}}\npage-templates:\n  default:\n    size: a4\n    header:\n      all: {left: Brand Header}\n")
        {
            BaseFolder = "assets"
        };
        Write(scratch, "a.md", "Themed from text.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        var before = new[] { "a.md", "printmark.yaml" }.Select(name => File.ReadAllText(Path.Join(scratch.Path, name))).ToList();
        using var scope = Scope.Trusted(scratch.Path);

        // Act: a plain compilation with the theme in the options, and a project loaded with the theme in the overrides
        var options = new CompileOptions { CompressStreams = false, Themes = [theme] };
        var plainBytes = new PrintMarkCompiler(options).Compile([MarkdownSource.FromFile(scope, "a.md")], scope, "plain.pdf");
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Themes = [theme] }, TestContext.Current.CancellationToken);
        var projectBytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var projectResult);
        using var plain = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "plain.pdf")));
        using var projectPdf = PdfReadback.Open(projectBytes);

        // Assert: no problems, and both documents have the A4 page, the header, and the font of the theme
        Assert.Empty(plainBytes.Diagnostics);
        Assert.Empty(project.Diagnostics);
        Assert.Empty(projectResult.Diagnostics);
        foreach (var pdf in new[] { plain, projectPdf })
        {
            Assert.Equal(595.28, pdf.Document.Pages[0].MediaBox.Width, 0.5);
            Assert.Contains("Brand Header", pdf.Text(0), StringComparison.Ordinal);
            Assert.Contains("LiberationSerif", pdf.Lines(0).First(line => line.Text.Contains("Themed", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        }

        // Assert: the files that the compilations read are as they were, and the theme left no file of its own
        Assert.Equal(before, new[] { "a.md", "printmark.yaml" }.Select(name => File.ReadAllText(Path.Join(scratch.Path, name))));
        Assert.Equal(
            ["a.md", "assets", "plain.pdf", "printmark.yaml"],
            Directory.GetFileSystemEntries(scratch.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }
}
