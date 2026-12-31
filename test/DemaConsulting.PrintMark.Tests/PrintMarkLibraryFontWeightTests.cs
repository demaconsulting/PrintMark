using DemaConsulting.FileScope;
using DemaConsulting.Fonts.Montserrat;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of the font weights: a theme states <c>weight</c> for a style and the
///     face of that weight is the one drawn (Montserrat ExtraBold for a title, Light for a subtitle), the derived text
///     (strong, emphasis, inline code, table headers, spans) follows the weight rules, and the faces are embedded in the
///     PDF file and in PDF/A-3 output, with a scope that confines file access and in strict mode with nothing reported,
///     and the same bytes every time.
/// </summary>
public class PrintMarkLibraryFontWeightTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     A theme whose body is Montserrat Light and whose headings are Montserrat ExtraBold, with a table in Light and a
    ///     span class of the medium weight.
    /// </summary>
    private const string WeightTheme = """
        printmark-theme: 1
        name: Weights
        styles:
          body: {font: Montserrat, weight: light}
          h1: {font: Montserrat, weight: extra-bold}
          h2: {font: Montserrat, weight: 900}
          table: {font: Montserrat, weight: light}
          spans:
            soft: {weight: medium}

        """;

    /// <summary>
    ///     A theme whose span class states <c>bold: true</c> with <c>weight: thin</c>, which disagree.
    /// </summary>
    private const string ConflictTheme = """
        printmark-theme: 1
        name: Conflict
        styles:
          body: {font: Montserrat}
          spans:
            both: {bold: true, weight: thin}

        """;

    /// <summary>
    ///     Text with one marker word for each kind of text whose face the tests read.
    /// </summary>
    private const string WeightMarkdown = """
        # Titleword with **Innerstrong**

        ## Blackword

        Lightword *Slantword* **Strongword** `codeword` [Mediumword]{.soft} ***Bothword***

        | Headword | Other |
        |---|---|
        | Cellword | Plain |

        """;

    /// <summary>
    ///     A cover whose title is Montserrat ExtraBold and whose subtitle is Montserrat Light, as text layers of a page
    ///     template.
    /// </summary>
    private const string CoverTheme = """
        printmark-theme: 1
        name: Cover
        styles:
          cover-title: {font: Montserrat, size: 34, weight: extra-bold, color: "#FFFFFF", line-height: 1.15, align: left}
          cover-sub: {font: Montserrat, size: 15, weight: light, color: "#E6E9EE", line-height: 1.3, align: left}
        page-templates:
          splash:
            size: a4
            margins: 0
            header: none
            footer: none
            layers:
              - {id: backdrop, kind: rect, fill: "#0B1020", box: {inset: 0}}
              - id: title
                kind: text
                box: {left: 70, right: 70, top: 235}
                text:
                  - {style: cover-title, text: "{title}", align: left}
                  - {style: cover-sub, text: "{subtitle}", align: left}

        """;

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
    ///     Writes a project from a theme and a Markdown text, loads it through a scope, and compiles it.
    /// </summary>
    private static byte[] Compile(string theme, string markdown, string parts, string kind, bool strict, PdfALevel? pdfa, out CompileResult result)
    {
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("theme.yaml", theme);
        folder.WriteText("a.md", markdown);
        folder.WriteText(
            "printmark.yaml",
            "printmark: 1\nmetadata: {title: Northlight Gateway, subtitle: Servicing the field gateway, date: 2026-01-01}\ntheme: [theme.yaml]\nparts: " + parts + "\n");
        using var scope = OpenScope(kind, folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date, PdfA = pdfa }).Compile(project, out result);
    }

    /// <summary>
    ///     Gets the name of the font (with its subset tag) that draws the first letter of a marker word on a page.
    /// </summary>
    private static string FontOfWord(PdfReadback readback, int page, string word)
    {
        var letters = readback.Letters(page);
        var text = string.Concat(letters.Select(letter => letter.Text ?? string.Empty));
        var index = text.IndexOf(word, StringComparison.Ordinal);
        Assert.True(index >= 0, $"The word '{word}' is not on page {page + 1}: {text}");
        return letters[index].FontName;
    }

    /// <summary>
    ///     Proves that a theme's weights choose the face of Montserrat for body text, headings, and the character styles
    ///     (the nearest face where Montserrat has none), and that strong, emphasis, inline code, and table headers follow
    ///     the weight rules: strong never lightens, emphasis keeps the weight, inline code takes the weight class, and a
    ///     bold table header is bold.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WeightsInTheTheme_ChooseTheFacesAndTheDerivedTextFollowsTheRules()
    {
        // Act
        var pdf = Compile(WeightTheme, WeightMarkdown, "[{id: a, files: [a.md]}]", "trusted", strict: false, pdfa: null, out var result);

        // Assert: success, and the only findings are the three requests that Montserrat has no face for, each reported once
        // with the style that asked: light italic (emphasis in the light body), medium (the span class), and black (the 900
        // heading)
        Assert.True(result.Success, Describe(result));
        Assert.Equal(
            [
                ("PM0052", "The font 'Montserrat' has no Light Italic face; its Italic face is used instead (theme 'theme.yaml', style 'body', key 'weight', for its strong or emphasized text)."),
                ("PM0052", "The font 'Montserrat' has no Medium face; its Regular face is used instead (theme 'theme.yaml', span class 'soft', key 'weight')."),
                ("PM0052", "The font 'Montserrat' has no Black face; its Extra-Bold face is used instead (theme 'theme.yaml', style 'h2', key 'weight').")
            ],
            result.Diagnostics.Select(d => (d.Code, d.Message.Split(" Choose", StringSplitOptions.None)[0])));
        Assert.Equal([("theme.yaml", 4), ("theme.yaml", 9), ("theme.yaml", 6)], result.Diagnostics.Select(d => (d.Source!, d.Line!.Value)));
        Assert.All(result.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        using var readback = PdfReadback.Open(pdf);

        // Assert: the body is Light and the heading ExtraBold (a strong word in it stays ExtraBold); a 900 heading has only
        // ExtraBold to take
        Assert.EndsWith("+Montserrat-Light", FontOfWord(readback, 0, "Lightword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-ExtraBold", FontOfWord(readback, 0, "Titleword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-ExtraBold", FontOfWord(readback, 0, "Innerstrong"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-ExtraBold", FontOfWord(readback, 0, "Blackword"), StringComparison.Ordinal);

        // Assert: emphasis keeps the weight (Montserrat has no light italic, so the italic face is the nearest), strong in a
        // light paragraph is bold, and both is the bold italic
        Assert.EndsWith("+Montserrat-Italic", FontOfWord(readback, 0, "Slantword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-Bold", FontOfWord(readback, 0, "Strongword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-BoldItalic", FontOfWord(readback, 0, "Bothword"), StringComparison.Ordinal);

        // Assert: inline code is in the regular code face (the weight class of a light paragraph), not asked for light
        var code = FontOfWord(readback, 0, "codeword");
        Assert.Contains("LiberationMono", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Bold", code, StringComparison.Ordinal);

        // Assert: a span class of the medium weight is drawn with the nearest face, the regular one
        Assert.EndsWith("+Montserrat-Regular", FontOfWord(readback, 0, "Mediumword"), StringComparison.Ordinal);

        // Assert: the bold header of a light table is bold and its cells are light
        Assert.EndsWith("+Montserrat-Bold", FontOfWord(readback, 0, "Headword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-Light", FontOfWord(readback, 0, "Cellword"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a style that states both <c>bold</c> and <c>weight</c> in disagreement draws the weight and reports
    ///     one warning (PM0012), which strict mode turns into an error.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkLibrary_BoldAndWeightDisagree_WeightIsDrawnAndWarned(bool strict)
    {
        // Arrange: the span class 'both' states bold: true with weight: thin
        const string markdown = "Plain [Thinword]{.both} text.\n";

        // Act
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("theme.yaml", ConflictTheme);
        folder.WriteText("a.md", markdown);
        folder.WriteText("printmark.yaml", "printmark: 1\nmetadata: {title: Weights, date: 2026-01-01}\ntheme: [theme.yaml]\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict }, TestContext.Current.CancellationToken);

        // Assert: a warning (an error in strict mode) naming the conflict
        var problem = Assert.Single(project.Diagnostics, d => d.Message.Contains("disagree", StringComparison.Ordinal));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, problem.Code);
        Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, problem.Severity);
        Assert.Equal(strict, project.HasErrors);
        if (strict)
        {
            return;
        }

        var pdf = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(project, out var result);
        Assert.True(result.Success, Describe(result));
        using var readback = PdfReadback.Open(pdf);

        // Thin (100) on a family with Light as the lightest face is Light; the weight, not the bold flag, decides
        Assert.EndsWith("+Montserrat-Light", FontOfWord(readback, 0, "Thinword"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a Montserrat ExtraBold title and a Light subtitle (text layers of a cover) are drawn with those
    ///     faces, with a scope that confines file access and in strict mode, with nothing reported, and that only the
    ///     faces that the text uses are embedded as subsets.
    /// </summary>
    /// <param name="kind">The kind of scope.</param>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData("within", false)]
    [InlineData("within", true)]
    [InlineData("block", true)]
    [InlineData("trusted", true)]
    public void PrintMarkLibrary_MontserratCover_ExtraBoldTitleAndLightSubtitleUnderRestrictedAccessAndStrict(string kind, bool strict)
    {
        // Act
        var pdf = Compile(CoverTheme, "# Chapter\n\nText.\n", "[{id: cover, kind: cover, template: splash}, {id: a, files: [a.md], start: next}]", kind, strict, pdfa: null, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.EndsWith("+Montserrat-ExtraBold", FontOfWord(readback, 0, "Northlight"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-Light", FontOfWord(readback, 0, "Servicing"), StringComparison.Ordinal);
        Assert.Matches("/BaseFont\\s*/[A-Z]{6}\\+Montserrat-ExtraBold\\b", readback.Raw);
        Assert.Matches("/BaseFont\\s*/[A-Z]{6}\\+Montserrat-Light\\b", readback.Raw);
    }

    /// <summary>
    ///     Proves that the new faces are embedded in PDF/A-3 output at every level in a strict project with nothing reported
    ///     (Montserrat Light and ExtraBold as the faces of a cover and of the text, and the real bold and italic faces of
    ///     Noto Sans), and that the file passes the accessibility checks.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_NewFacesInPdfA_AreEmbeddedAndPass(PdfALevel level)
    {
        // Arrange: a cover in Montserrat ExtraBold and Light, and body text in Noto Sans with bold and italic
        var theme = CoverTheme.Replace("styles:\n", "styles:\n  body: {font: Noto Sans}\n", StringComparison.Ordinal);
        const string markdown = "Plain *slanted* **strong** ***both*** text.\n";

        // Act
        var pdf = Compile(theme, markdown, "[{id: cover, kind: cover, template: splash}, {id: a, files: [a.md], start: next}]", "within", strict: true, pdfa: level, out var result);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(readback.AccessibilityIssues);
        foreach (var face in new[] { "Montserrat-ExtraBold", "Montserrat-Light", "NotoSans-Bold", "NotoSans-Italic", "NotoSans-BoldItalic" })
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{face}\\b", readback.Raw);
        }
    }

    /// <summary>
    ///     Proves that a weight that a family has no face for is drawn with the nearest face and nothing else changes: a
    ///     light heading in Liberation Sans is drawn in the regular face and a black one in the bold face.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WeightTheFamilyLacks_DrawsTheNearestFace()
    {
        // Arrange
        const string theme = "printmark-theme: 1\nname: Lacking\nstyles: {h1: {weight: light}, h2: {weight: black}, body: {weight: 600}}\n";
        const string markdown = "# Lightheading\n\n## Blackheading\n\nSemibodyword text.\n";

        // Act
        var pdf = Compile(theme, markdown, "[{id: a, files: [a.md]}]", "within", strict: false, pdfa: null, out var result);

        // Assert: the three requests that Liberation Sans has no face for are reported (see the tests of PM0052)
        Assert.True(result.Success, Describe(result));
        Assert.Equal(["PM0052", "PM0052", "PM0052"], result.Diagnostics.Select(d => d.Code));
        using var readback = PdfReadback.Open(pdf);
        Assert.EndsWith("+LiberationSans", FontOfWord(readback, 0, "Lightheading"), StringComparison.Ordinal);
        Assert.EndsWith("+LiberationSans-Bold", FontOfWord(readback, 0, "Blackheading"), StringComparison.Ordinal);
        Assert.EndsWith("+LiberationSans-Bold", FontOfWord(readback, 0, "Semibodyword"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a theme's custom family with weight slots (a regular face, a light face, and an extra-bold face, as
    ///     font files in the project folder) draws a Light subtitle and an ExtraBold title with the files of those slots,
    ///     with a scope that confines file access, the nearest slot for a weight or slant that has none (each reported once as
    ///     a warning), and the fonts embedded in PDF/A-3.
    /// </summary>
    /// <param name="kind">The kind of scope.</param>
    /// <param name="pdfa">Whether PDF/A-3 output is requested.</param>
    [Theory]
    [InlineData("within", false)]
    [InlineData("block", false)]
    [InlineData("within", true)]
    public void PrintMarkLibrary_CustomFontWeightSlots_DrawTheFaceOfTheSlot(string kind, bool pdfa)
    {
        // Arrange: the faces of Montserrat as the files of a family named Brand, under the folder of the project
        const string theme = """
            printmark-theme: 1
            name: Custom weights
            fonts:
              Brand:
                regular: fonts/regular.ttf
                light: fonts/light.ttf
                extra-bold: fonts/extra-bold.ttf
            styles:
              body: {font: Brand, weight: light}
              h1: {font: Brand, weight: extra-bold}
              h2: {font: Brand, weight: black}
            """;
        const string markdown = "# Titleword\n\n## Blackword\n\nLightword and *Slantword*.\n";
        using var folder = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(folder.Path, "fonts"));
        File.WriteAllBytes(Path.Join(folder.Path, "fonts", "regular.ttf"), MontserratFonts.Regular.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder.Path, "fonts", "light.ttf"), MontserratFonts.Light.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder.Path, "fonts", "extra-bold.ttf"), MontserratFonts.ExtraBold.ReadAllBytes());
        folder.WriteText("theme.yaml", theme);
        folder.WriteText("a.md", markdown);
        folder.WriteText("printmark.yaml", "printmark: 1\nmetadata: {title: Custom weights, date: 2026-01-01}\ntheme: [theme.yaml]\nfiles: [a.md]\n");
        using var scope = OpenScope(kind, folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = false }, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));

        // Act
        var pdf = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date, PdfA = pdfa ? PdfALevel.A3u : null }).Compile(project, out var result);

        // Assert: the body is the light file, the title the extra-bold file, weight 900 has only extra-bold to take, and an
        // italic request is drawn with the nearest face of the family (the family has no italic: the regular file); both
        // findings are reported once as warnings: no light italic, and no black face (the extra-bold one is drawn)
        Assert.True(result.Success, Describe(result));
        Assert.Equal(
            [
                "The font 'Brand' has no Light Italic face; its Light face is used instead (theme 'theme.yaml', style 'body', key 'weight', for its strong or emphasized text).",
                "The font 'Brand' has no Black face; its Extra-Bold face is used instead (theme 'theme.yaml', style 'h2', key 'weight')."
            ],
            result.Diagnostics.Select(d => d.Message.Split(" Choose", StringSplitOptions.None)[0]));
        Assert.All(result.Diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.FaceNotAvailable), (d.Severity, d.Code)));
        using var readback = PdfReadback.Open(pdf);
        Assert.EndsWith("+Montserrat-Light", FontOfWord(readback, 0, "Lightword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-ExtraBold", FontOfWord(readback, 0, "Titleword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-ExtraBold", FontOfWord(readback, 0, "Blackword"), StringComparison.Ordinal);
        Assert.EndsWith("+Montserrat-Light", FontOfWord(readback, 0, "Slantword"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the <c>font-weight</c> of the text of an SVG picture selects the real face of the family in a
    ///     document: numbers and keywords draw Montserrat Light, ExtraBold, and Bold, with a scope that confines file access
    ///     and in strict mode with nothing reported (the picture is drawn as vector graphics).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgFontWeight_DrawsTheRealFacesInStrictConfinedMode()
    {
        // Arrange: a picture with text of the weights 300, 800, and bold, and a document that shows it
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="240" height="90" viewBox="0 0 240 90">
              <g font-family="Montserrat" font-size="16">
                <text x="5" y="20" font-weight="300">Lightlabel</text>
                <text x="5" y="45" font-weight="800">Heavylabel</text>
                <text x="5" y="70" font-weight="bold">Boldlabel</text>
              </g>
            </svg>
            """;
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("weights.svg", svg);
        folder.WriteText("a.md", "A picture.\n\n![Weights](weights.svg)\n");
        folder.WriteText("printmark.yaml", "printmark: 1\nmetadata: {title: Svg weights, date: 2026-01-01}\nfiles: [a.md]\n");
        using var scope = OpenScope("within", folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));

        // Act
        var pdf = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(project, out var result);

        // Assert: nothing reported, and the three faces are embedded
        Assert.True(result.Success, Describe(result));
        Assert.Empty(result.Diagnostics);
        using var readback = PdfReadback.Open(pdf);
        foreach (var face in new[] { "Montserrat-Light", "Montserrat-ExtraBold", "Montserrat-Bold" })
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{face}\\b", readback.Raw);
        }
    }

    /// <summary>
    ///     Proves that the same input gives the same bytes every time with weights.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_WeightsTwice_IsByteIdentical()
    {
        // Act
        var first = Compile(WeightTheme, WeightMarkdown, "[{id: a, files: [a.md]}]", "trusted", strict: false, pdfa: PdfALevel.A3u, out _);
        var second = Compile(WeightTheme, WeightMarkdown, "[{id: a, files: [a.md]}]", "trusted", strict: false, pdfa: PdfALevel.A3u, out _);

        // Assert
        Assert.Equal(first, second);
    }
}
