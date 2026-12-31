using System.Text.RegularExpressions;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests, through the public compiler, of the report of a face that a family does not have
///     (<c>PM0052</c>): a style of a theme asks for a weight or a slant that no face of the family has, the nearest face
///     is drawn, and one warning for each family, weight, and slant is reported however many runs of text ask for it, with
///     the theme file, style, and key (and the line) that asked; in a strict project it is an error. Requests that a face
///     satisfies exactly, derived text such as inline code, the characters that the fallback chain draws, and the text of
///     pictures (SVG, diagrams, math: CSS Fonts Level 4 defines the nearest face for it) are never reported.
/// </summary>
public class PrintMarkLibraryFaceFallbackTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Writes a project from a theme and a Markdown text and compiles it.
    /// </summary>
    /// <param name="theme">The text of the theme, or <see langword="null"/> for the built-in theme.</param>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="strict">Whether the project is strict.</param>
    /// <param name="extra">Further files of the project folder, by name.</param>
    /// <returns>The result of the compilation.</returns>
    private static CompileResult Compile(string? theme, string markdown, bool strict, params (string Name, string Text)[] extra)
    {
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("a.md", markdown);
        foreach (var (name, text) in extra)
        {
            folder.WriteText(name, text);
        }

        if (theme is not null)
        {
            folder.WriteText("theme.yaml", theme);
        }

        folder.WriteText(
            "printmark.yaml",
            "printmark: 1\nmetadata: {title: Faces, date: 2026-01-01}\n" + (theme is null ? string.Empty : "theme: [theme.yaml]\n") + "files: [a.md]\n");
        using var scope = Scope.Trusted(folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        _ = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(project, out var result);
        return result;
    }

    /// <summary>
    ///     Gets the messages of the findings of the code, without the place of the style that asked and without the advice at
    ///     the end.
    /// </summary>
    private static IEnumerable<string> Faces(CompileResult result) =>
        Placed(result).Select(message => Regex.Replace(message, @" \((?:theme|the built-in)[^)]*\)\.$", ".", RegexOptions.None, TimeSpan.FromSeconds(5)));

    /// <summary>
    ///     Gets the messages of the findings of the code with the place of the style that asked, without the advice at the end.
    /// </summary>
    private static IEnumerable<string> Placed(CompileResult result) =>
        result.Diagnostics.Where(d => d.Code == DiagnosticCodes.FaceNotAvailable).Select(d => d.Message.Split(" Choose", StringSplitOptions.None)[0]);

    /// <summary>
    ///     Proves that a body that asks for a weight that its family lacks is reported once, however many paragraphs, list
    ///     items, table cells, and strong words use it, and that the project still compiles: the request is a warning, the
    ///     table header and the strong words (700) are exact requests, and nothing else is reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BodyWeightTheFamilyLacks_IsOneWarningForManyRunsOfText()
    {
        // Arrange: a light body and table in Liberation Sans, in many paragraphs, items, and cells
        const string theme = "printmark-theme: 1\nstyles: {body: {weight: light}, table: {weight: light}}\n";
        var markdown = "# Heading\n\n"
            + string.Concat(Enumerable.Range(1, 60).Select(n => $"Paragraph {n} with **strong** words and `code`.\n\n"))
            + string.Concat(Enumerable.Range(1, 20).Select(n => $"- Item {n}\n"))
            + "\n| Head | Other |\n|---|---|\n"
            + string.Concat(Enumerable.Range(1, 20).Select(n => $"| Cell {n} | Plain |\n"));

        // Act
        var result = Compile(theme, markdown, strict: false);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var finding = Assert.Single(result.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.FaceNotAvailable), (finding.Severity, finding.Code));
        Assert.StartsWith("The font 'Liberation Sans' has no Light face; its Regular face is used instead (theme 'theme.yaml', style 'body', key 'weight').", finding.Message, StringComparison.Ordinal);
        Assert.Equal(("theme.yaml", 2), (finding.Source, finding.Line));
    }

    /// <summary>
    ///     Proves that the same project in strict mode reports the finding as an error and fails, and that the finding is
    ///     the same one (the strict flag changes the severity and nothing else).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BodyWeightTheFamilyLacks_IsAnErrorInStrictMode()
    {
        // Arrange
        const string theme = "printmark-theme: 1\nstyles: {body: {weight: light}}\n";

        // Act
        var warned = Compile(theme, "Text.\n", strict: false);
        var strict = Compile(theme, "Text.\n", strict: true);

        // Assert
        Assert.True(warned.Success);
        Assert.False(strict.Success);
        var error = Assert.Single(strict.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.FaceNotAvailable), (error.Severity, error.Code));
        Assert.Equal(Assert.Single(warned.Diagnostics).Message, error.Message);
    }

    /// <summary>
    ///     Proves that each distinct family, weight, and slant is one warning in a stable order: a thin heading, a light
    ///     body, and an italic word in it are three findings, in the order of weight and then slant, and a second
    ///     compilation gives the same messages in the same order.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_DistinctRequests_AreReportedOnceEachInAStableOrder()
    {
        // Arrange: Liberation Sans has no Thin and no Light; emphasis in the light body asks for Light Italic
        const string theme = "printmark-theme: 1\nstyles: {h1: {weight: thin}, body: {weight: light}}\n";
        const string markdown = "# Heading\n\nOne *two* three *four* five.\n\n# Another\n\nSix *seven*.\n";

        // Act
        var first = Compile(theme, markdown, strict: false);
        var second = Compile(theme, markdown, strict: false);

        // Assert
        Assert.Equal(
            [
                "The font 'Liberation Sans' has no Thin face; its Regular face is used instead.",
                "The font 'Liberation Sans' has no Light face; its Regular face is used instead.",
                "The font 'Liberation Sans' has no Light Italic face; its Italic face is used instead."
            ],
            Faces(first));
        Assert.Equal(Faces(first), Faces(second));
    }

    /// <summary>
    ///     Proves that nothing is reported for the standard cases, in strict mode: bold, italic, and bold italic text in the
    ///     built-in theme, a bundled family chosen by the theme (Liberation Serif, Noto Sans, Montserrat) with its real
    ///     faces, and characters that another family of the fallback chain draws (Greek, an arrow, an emoji).
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("printmark-theme: 1\nstyles: {body: {font: Liberation Serif}, h1: {font: Liberation Serif}}\n")]
    [InlineData("printmark-theme: 1\nstyles: {body: {font: Noto Sans}, h1: {font: Noto Sans}}\n")]
    [InlineData("printmark-theme: 1\nstyles: {body: {font: Montserrat}, h1: {font: Montserrat, weight: extra-bold}}\n")]
    [InlineData("printmark-theme: 1\nstyles: {body: {font: Montserrat, weight: light}, h1: {font: Montserrat, weight: extra-bold}}\n")]
    [InlineData("printmark-theme: 1\nstyles: {body: {font: Liberation Mono, bold: true}}\n")]
    public void PrintMarkLibrary_StandardCasesAndExactWeights_ReportNothingInStrictMode(string? theme)
    {
        // Arrange: strong, inline code, a table, a heading with strong and code, and characters from other families. The
        // light Montserrat body has no emphasis, because Montserrat has no Light Italic face
        var emphasis = theme is not null && theme.Contains("weight: light", StringComparison.Ordinal) ? string.Empty : " *italic* ***both***";
        var markdown = $"# Heading with **strong** and `code`\n\nBody{emphasis} **strong** `code` and Greek \u03B1\u03B2, an arrow \u2192, an emoji \U0001F600.\n\n| Head | Other |\n|---|---|\n| Cell | Plain |\n";

        // Act
        var result = Compile(theme, markdown, strict: true);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a <c>bold: true</c> theme on a bundled family that has the bold face reports nothing, and that a
    ///     weight that the family lacks is reported under the name of that family (Liberation Mono has no Light face).
    /// </summary>
    [Theory]
    [InlineData("bold: true", false)]
    [InlineData("weight: bold", false)]
    [InlineData("weight: light", true)]
    public void PrintMarkLibrary_BundledFamilyWithTwoWeights_ReportsOnlyTheWeightsItLacks(string style, bool reported)
    {
        // Arrange
        var theme = $"printmark-theme: 1\nstyles: {{body: {{font: Liberation Mono, {style}}}}}\n";

        // Act
        var result = Compile(theme, "Plain **strong** text.\n", strict: false);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(reported ? ["The font 'Liberation Mono' has no Light face; its Regular face is used instead."] : [], Faces(result));
        Assert.Equal(reported ? 1 : 0, result.Diagnostics.Count);
    }

    /// <summary>
    ///     Proves that inline code and the other derived text never ask for a weight that their family cannot have: an
    ///     ExtraBold Montserrat heading and a Light Montserrat body with inline code (Liberation Mono has no 800 and no 300)
    ///     report nothing in strict mode.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineCodeInExtraBoldAndLightText_ReportsNothing()
    {
        // Arrange
        const string theme = "printmark-theme: 1\nstyles: {body: {font: Montserrat, weight: light}, h1: {font: Montserrat, weight: extra-bold}, h2: {font: Montserrat, weight: black}}\n";
        const string markdown = "# Heading with `code` and **strong**\n\nLight text with `code`.\n\n| A | B |\n|---|---|\n| `x` | Plain |\n";

        // Act
        var result = Compile(theme, markdown, strict: false);

        // Assert: the heading of the weight 800 is exact, and the unused h2 asks for nothing
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a custom family with a regular face only is reported under its own name when text is bold or italic,
    ///     in the order of weight and slant, and that naming the regular file for the bold and italic faces satisfies the
    ///     requests so that a strict project passes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomFamilyWithoutBoldAndItalic_IsReportedUntilTheFacesAreDeclared()
    {
        // Arrange: Brand has only a regular face, and Declared names the same file for every face
        var bytes = DemaConsulting.Fonts.Montserrat.MontserratFonts.Regular.ReadAllBytes();
        const string markdown = "Plain *slanted* **strong** ***both*** text.\n";
        var plain = "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.ttf}\nstyles: {body: {font: Brand}}\n";
        var declared = "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.ttf, bold: brand.ttf, italic: brand.ttf, bold-italic: brand.ttf}\nstyles: {body: {font: Brand}}\n";

        // Act
        var missing = CompileWithFont(plain, markdown, strict: false, bytes);
        var strictDeclared = CompileWithFont(declared, markdown, strict: true, bytes);

        // Assert
        Assert.Equal(
            [
                "The font 'Brand' has no Italic face; its Regular face is used instead.",
                "The font 'Brand' has no Bold face; its Regular face is used instead.",
                "The font 'Brand' has no Bold Italic face; its Regular face is used instead."
            ],
            Faces(missing));
        Assert.True(strictDeclared.Success, string.Join("; ", strictDeclared.Diagnostics.Select(d => d.Message)));
        Assert.Empty(strictDeclared.Diagnostics);
    }

    /// <summary>
    ///     Compiles a project whose theme defines the custom family Brand from the font bytes.
    /// </summary>
    private static CompileResult CompileWithFont(string theme, string markdown, bool strict, byte[] font, params (string Name, string Text)[] extra)
    {
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllBytes(Path.Join(folder.Path, "brand.ttf"), font);
        foreach (var (name, text) in extra)
        {
            folder.WriteText(name, text);
        }

        folder.WriteText("theme.yaml", theme);
        folder.WriteText("a.md", markdown);
        folder.WriteText("printmark.yaml", "printmark: 1\nmetadata: {title: Faces, date: 2026-01-01}\ntheme: [theme.yaml]\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        _ = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(project, out var result);
        return result;
    }

    /// <summary>
    ///     Proves that the text of an SVG picture is never reported: weights that the family has no face of (300 in Liberation
    ///     Sans) are answered with the nearest face as CSS Fonts Level 4 defines, with no warning and no error in strict
    ///     mode, whatever the weight and however many labels ask.
    /// </summary>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkLibrary_SvgTextWeightTheFamilyLacks_IsSilent(bool strict)
    {
        // Arrange: Liberation Sans has no weight 100, 300, 500, 600, or 900
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="240" height="140" viewBox="0 0 240 140">
              <g font-family="Liberation Sans" font-size="16">
                <text x="5" y="20" font-weight="300">First</text>
                <text x="5" y="45" font-weight="300">Second</text>
                <text x="5" y="70" font-weight="bold">Third</text>
                <text x="5" y="95" font-weight="100">Fourth</text>
                <text x="5" y="120" font-weight="900">Fifth</text>
              </g>
            </svg>
            """;

        // Act
        var result = Compile(null, "A picture.\n\n![Weights](weights.svg)\n", strict, ("weights.svg", svg));

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves the reported defect is gone: a picture with <c>font-weight="600"</c> on text in <c>sans-serif</c> and in
    ///     <c>monospace</c> (the families that Liberation Sans and Liberation Mono answer, which have no Semi-Bold face)
    ///     compiles in a strict project with no <c>PM0052</c> and success, as it did before the report was added.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgSemiBoldSansAndMono_CompilesStrictWithoutFaceFindings()
    {
        // Arrange
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="260" height="90" viewBox="0 0 260 90"><rect x="2" y="2" width="256" height="86" fill="#eef" stroke="#336"/><text x="12" y="30" font-family="sans-serif" font-size="16" font-weight="600">Semi bold sans 600</text><text x="12" y="60" font-family="monospace" font-size="14" font-weight="600">semi bold mono 600</text></svg>
            """;

        // Act
        var result = Compile(null, "# SVG weight 600\n\n![semi](sw.svg)\n", strict: true, ("sw.svg", svg));

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.FaceNotAvailable);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that picture text asking for a slant or weight that no face has is silent in every family: Montserrat has
    ///     no Light Italic, Liberation Mono has no Light or Semi-Bold, and a custom family with a regular face only has no
    ///     bold and no italic; <c>oblique</c>, <c>lighter</c>, and <c>bolder</c> are silent too, in strict mode.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgTextItalicAndWeightWithNoMatchingFace_IsSilent()
    {
        // Arrange: the theme defines a family Brand with a regular face only that no style uses, and the picture uses it
        var bytes = DemaConsulting.Fonts.Montserrat.MontserratFonts.Regular.ReadAllBytes();
        const string theme = "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.ttf}\n";
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="300" height="200" viewBox="0 0 300 200">
              <text x="5" y="20" font-family="Montserrat" font-weight="300" font-style="italic" font-size="14">Montserrat light italic</text>
              <text x="5" y="45" font-family="Liberation Mono" font-weight="300" font-size="14">Mono light</text>
              <text x="5" y="70" font-family="monospace" font-weight="600" font-style="oblique" font-size="14">Mono semi-bold oblique</text>
              <text x="5" y="95" font-family="Brand" font-weight="bold" font-size="14">Brand bold</text>
              <text x="5" y="120" font-family="Brand" font-style="italic" font-size="14">Brand italic</text>
              <text x="5" y="145" font-family="Brand, sans-serif" font-weight="bolder" font-style="italic" font-size="14">Brand bolder italic</text>
              <text x="5" y="170" font-family="Noto Sans" font-weight="lighter" font-size="14">Noto lighter</text>
            </svg>
            """;

        // Act
        var result = CompileWithFont(theme, "Plain text.\n\n![Faces](faces.svg)\n", strict: true, bytes, ("faces.svg", svg));

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the pictures that the compiler draws itself (a Mermaid diagram, a Vega-Lite chart, and TeX math) are
    ///     as silent as an SVG file: their text asks for weights such as 600 that Liberation Sans lacks, and nothing is
    ///     reported, in strict mode.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_DiagramsAndMath_ReportNoFaceFindingsInStrictMode()
    {
        // Arrange
        const string markdown = "# Diagrams\n\n```mermaid {caption=\"Flow\"}\nflowchart LR\n  A[Start] --> B{Check}\n  B -->|yes| C(Done)\n```\n\n"
            + "```vega-lite {caption=\"Sales\"}\n{\"title\":\"Quarterly\",\"data\":{\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n\n"
            + "Math $E = mc^2$ in a line.\n";

        // Act
        var result = Compile(null, markdown, strict: true);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.FaceNotAvailable);
    }

    /// <summary>
    ///     Proves that a theme style that asks for a weight that the family lacks is still reported, with the place of the
    ///     style (the theme file, the style, and the key, and the line of the key as the line of the diagnostic): Light in
    ///     Liberation Mono is a warning, and an error in a strict project.
    /// </summary>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkLibrary_ThemeWeightLightOnLiberationMono_IsReportedWithItsPlace(bool strict)
    {
        // Arrange: the key is on line 4 of the theme file
        const string theme = "printmark-theme: 1\nname: Mono\nstyles:\n  body: {font: Liberation Mono, weight: light}\n";

        // Act
        var result = Compile(theme, "Plain text.\n", strict);

        // Assert
        var finding = Assert.Single(result.Diagnostics);
        Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, finding.Severity);
        Assert.Equal(DiagnosticCodes.FaceNotAvailable, finding.Code);
        Assert.Equal(
            "The font 'Liberation Mono' has no Light face; its Regular face is used instead (theme 'theme.yaml', style 'body', key 'weight'). Choose a weight and style that the family has, or declare the face under 'fonts'.",
            finding.Message);
        Assert.Equal(("theme.yaml", 4), (finding.Source, finding.Line));
        Assert.Equal(!strict, result.Success);
    }

    /// <summary>
    ///     Proves that picture text next to a theme request does not change the report: a theme body in Liberation Mono Light
    ///     with an SVG that asks Liberation Mono for 300, 600, and Light Italic gives the one finding for the style, the same
    ///     message and place as the document without the picture.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgTextNextToThemeRequest_DoesNotChangeTheOncePerKeyReport()
    {
        // Arrange
        const string theme = "printmark-theme: 1\nstyles:\n  body: {font: Liberation Mono, weight: light}\n";
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="240" height="90" viewBox="0 0 240 90">
              <g font-family="Liberation Mono" font-size="14">
                <text x="5" y="20" font-weight="300">Light</text>
                <text x="5" y="45" font-weight="600">Semi-bold</text>
                <text x="5" y="70" font-weight="300" font-style="italic">Light italic</text>
              </g>
            </svg>
            """;

        // Act
        var without = Compile(theme, "Plain text.\n", strict: false);
        var with = Compile(theme, "Plain text.\n\n![Mono](mono.svg)\n\nMore text.\n", strict: false, ("mono.svg", svg));

        // Assert
        var expected = Assert.Single(without.Diagnostics);
        var finding = Assert.Single(with.Diagnostics);
        Assert.Equal(expected, finding);
        Assert.Contains("(theme 'theme.yaml', style 'body', key 'weight')", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a request through a page layer (a cover text layer) goes through the same report, so that a layer
    ///     style with a weight that its family lacks is one finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LayerTextWeightTheFamilyLacks_IsReported()
    {
        // Arrange: a cover whose title is thin Liberation Sans
        const string theme = """
            printmark-theme: 1
            styles:
              cover-title: {size: 30, weight: thin}
            page-templates:
              splash:
                size: a4
                margins: 0
                header: none
                footer: none
                layers:
                  - id: title
                    kind: text
                    box: {left: 70, right: 70, top: 235}
                    text:
                      - {style: cover-title, text: "{title}", align: left}
            """;

        // Act
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("theme.yaml", theme);
        folder.WriteText("a.md", "Text.\n");
        folder.WriteText(
            "printmark.yaml",
            "printmark: 1\nmetadata: {title: Faces, date: 2026-01-01}\ntheme: [theme.yaml]\nparts: [{id: cover, kind: cover, template: splash}, {id: a, files: [a.md], start: next}]\n");
        using var scope = Scope.Trusted(folder.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides(), TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        _ = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = Date }).Compile(project, out var result);

        // Assert
        Assert.Equal(["The font 'Liberation Sans' has no Thin face; its Regular face is used instead."], Faces(result));
    }
}
