using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the project mode: the tool runs as a process in a working folder, so the path rules of
///     native projects (relative to the project file) and Pandoc defaults (relative to the working folder) are the real ones.
/// </summary>
[Collection("Sequential")]
public class ProjectIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    /// <summary>
    ///     Counts how often a group label sits directly before a signing line and its "Date" label in the text that is read
    ///     back from a PDF. A signing line is a form field, and its text reads back as <c>\s1\</c>, <c>\s2\</c>, and so on:
    ///     a literal backslash, the letter s, the number of the field, and a literal backslash, with no white space before
    ///     "Date". The pattern is a verbatim string, so each literal backslash is written once as <c>\\</c> (the escaped
    ///     backslash of a regular expression), never as <c>\\\\</c>.
    /// </summary>
    /// <param name="text">The text of the PDF with the white space folded to single spaces.</param>
    /// <param name="label">The text of the group label.</param>
    /// <returns>The number of rows in which the label comes straight before its signing line.</returns>
    private static int CountLabelBeforeSigningLine(string text, string label) =>
        Regex.Matches(text, Regex.Escape(label) + @" \\s\d+\\Date", RegexOptions.None, TimeSpan.FromSeconds(5)).Count;

    private static void Write(ScratchDirectory folder, string relative, string text)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Test that a native project with a glob compiles in file order, with the metadata of --meta, reproducibly.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_GlobAndMeta_CompilesInOrderReproducibly()
    {
        // Arrange: a project in a subfolder; the working folder is the scratch folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "book/printmark.yaml", "printmark: 1\nfiles: [intro.md, \"chapters/*.md\"]\noutput: \"out/{title} {version}.pdf\"\nmetadata: {title: Book, version: \"1.0\"}\n");
        Write(folder, "book/intro.md", "# Intro\n\nIntro text.\n");
        Write(folder, "book/chapters/b.md", "# Bee\n\nSecond chapter.\n");
        Write(folder, "book/chapters/a.md", "# Ay\n\nFirst chapter.\n");

        // Act: build twice, with --meta overriding the version
        var first = Runner.RunInDirectory(out var console, folder.Path, "dotnet", _dllPath, "--project", "book/printmark.yaml", "--meta", "version=1.2.3");
        var firstBytes = File.ReadAllBytes(Path.Join(folder.Path, "book", "out", "Book 1.2.3.pdf"));
        var second = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "book/printmark.yaml", "--meta", "version=1.2.3");
        var secondBytes = File.ReadAllBytes(Path.Join(folder.Path, "book", "out", "Book 1.2.3.pdf"));

        // Assert: success, named from the fields, the chapters in glob order after the intro, identical rebuilds
        Assert.Equal(0, first);
        Assert.Equal(0, second);
        Assert.Contains("Wrote book/out/Book 1.2.3.pdf", console, StringComparison.Ordinal);
        Assert.Equal(firstBytes, secondBytes);
        using var document = PdfDocument.Open(firstBytes);
        Assert.Equal("Book", document.Info.Title);
        var text = PdfFile.AllText(document);
        Assert.True(text.IndexOf("Intro text.", StringComparison.Ordinal) < text.IndexOf("First chapter.", StringComparison.Ordinal));
        Assert.True(text.IndexOf("First chapter.", StringComparison.Ordinal) < text.IndexOf("Second chapter.", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test, with the tool as a process, that a project whose theme sets a Montserrat ExtraBold title and Light body
    ///     and subtitle (<c>weight: extra-bold</c> and <c>weight: light</c>, with no font file and no <c>fonts</c> entry)
    ///     compiles with <c>--file-access within --allow-root docs --strict</c> and PDF/A-3 with nothing reported, embeds the
    ///     Light and ExtraBold faces as subsets, and gives the same bytes on a second build.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MontserratWeights_WithinAndStrict_CompileCleanlyAndReproducibly()
    {
        // Arrange: a cover whose title is ExtraBold and whose subtitle is Light, and a Light body
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\npdfa: a3u\nmetadata: {title: Northlight, subtitle: Servicing, date: 2026-01-01}\ntheme: [w.theme.yaml]\nparts:\n  - {id: cover, kind: cover, template: splash}\n  - {id: body, files: [body.md], start: next}\n");
        Write(
            folder,
            "docs/w.theme.yaml",
            "printmark-theme: 1\nstyles:\n  body: {font: Montserrat, weight: light}\n  cover-title: {font: Montserrat, size: 34, weight: extra-bold, color: \"#FFFFFF\"}\n  cover-sub: {font: Montserrat, size: 15, weight: light, color: \"#E6E9EE\"}\n"
            + "page-templates:\n  splash:\n    size: a4\n    margins: 0\n    header: none\n    footer: none\n    layers:\n      - {id: backdrop, kind: rect, fill: \"#0B1020\", box: {inset: 0}}\n"
            + "      - id: title\n        kind: text\n        box: {left: 70, right: 70, top: 235}\n        text:\n          - {style: cover-title, text: \"{title}\", align: left}\n          - {style: cover-sub, text: \"{subtitle}\", align: left}\n");
        Write(folder, "docs/body.md", "Light body text with **strong** words.\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success without a report, the same bytes, and the faces of the weights embedded as subsets
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        var raw = System.Text.Encoding.Latin1.GetString(bytes);
        foreach (var face in new[] { "Montserrat-ExtraBold", "Montserrat-Light", "Montserrat-Bold" })
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{face}\\b", raw);
        }
    }

    /// <summary>
    ///     Test, with the tool as a process, that a theme whose body asks for a weight that its family has no face of
    ///     (Light in Liberation Sans) gives one <c>PM0052</c> warning on the error stream however many paragraphs use it,
    ///     exit code 0 and the PDF file, and that the same project with <c>--strict</c> reports it as an error, exits with 1,
    ///     and writes no file; the exact weights of the same project (bold text in the heading) report nothing.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FaceNotAvailable_IsOneWarningAndAnErrorInStrict()
    {
        // Arrange: a light body with many paragraphs, strong words, and a bold heading
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "printmark.yaml", "printmark: 1\nmetadata: {title: Light, date: 2026-01-01}\ntheme: [light.theme.yaml]\nfiles: [a.md]\n");
        Write(folder, "light.theme.yaml", "printmark-theme: 1\nstyles: {body: {weight: light}}\n");
        Write(folder, "a.md", "# Heading\n\n" + string.Concat(Enumerable.Range(1, 40).Select(n => $"Paragraph {n} with **strong** words.\n\n")));

        // Act
        var warned = Runner.RunSeparately(out _, out var warnings, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "out.pdf");
        var strict = Runner.RunSeparately(out _, out var errors, folder.Path, "dotnet", _dllPath, "printmark.yaml", "--strict", "-o", "strict.pdf");

        // Assert: one warning, the file written; with --strict one error, a failed run, and no file
        Assert.Equal(0, warned);
        Assert.Single(Regex.Matches(warnings, "PM0052", RegexOptions.None, TimeSpan.FromSeconds(5)));
        Assert.Contains("Warning: light.theme.yaml:2: PM0052: The font 'Liberation Sans' has no Light face; its Regular face is used instead (theme 'light.theme.yaml', style 'body', key 'weight').", warnings, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "out.pdf")));
        Assert.Equal(1, strict);
        Assert.Single(Regex.Matches(errors, "PM0052", RegexOptions.None, TimeSpan.FromSeconds(5)));
        Assert.Contains("Error: light.theme.yaml:2: PM0052: The font 'Liberation Sans' has no Light face; its Regular face is used instead (theme 'light.theme.yaml', style 'body', key 'weight').", errors, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process, that a picture whose text asks for the weight 600 in <c>sans-serif</c> and in
    ///     <c>monospace</c> (Liberation Sans and Liberation Mono have no Semi-Bold face) compiles with <c>--strict</c>,
    ///     exit code 0, no <c>PM0052</c> on the error stream, and the PDF file: the text of a picture is drawn with the
    ///     nearest face as CSS defines, and a theme that asks for a weight that the family lacks in the same project is
    ///     still reported once.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FaceNotAvailable_SvgSemiBoldText_IsSilentInStrictAndThemeRequestIsStillReported()
    {
        // Arrange: a picture with weight 600 sans-serif and monospace text, in a document with and without a light body
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "sw.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"260\" height=\"90\" viewBox=\"0 0 260 90\"><rect x=\"2\" y=\"2\" width=\"256\" height=\"86\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"30\" font-family=\"sans-serif\" font-size=\"16\" font-weight=\"600\">Semi bold sans 600</text><text x=\"12\" y=\"60\" font-family=\"monospace\" font-size=\"14\" font-weight=\"600\">semi bold mono 600</text></svg>\n");
        Write(folder, "sw.md", "# SVG weight 600\n\nBody text.\n\n![semi](sw.svg)\n");
        Write(folder, "printmark.yaml", "printmark: 1\nmetadata: {title: Light, date: 2026-01-01}\ntheme: [light.theme.yaml]\nfiles: [sw.md]\n");
        Write(folder, "light.theme.yaml", "printmark-theme: 1\nstyles: {body: {weight: light}}\n");

        // Act
        var plain = Runner.RunSeparately(out _, out var plainReport, folder.Path, "dotnet", _dllPath, "sw.md", "--strict", "-o", "plain.pdf");
        var themed = Runner.RunSeparately(out _, out var themedReport, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "themed.pdf");

        // Assert: the picture alone is silent in strict mode; with the light body the only report is the one of the theme
        Assert.Equal(0, plain);
        Assert.DoesNotContain("PM0052", plainReport, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "plain.pdf")));
        Assert.Equal(0, themed);
        Assert.Single(Regex.Matches(themedReport, "PM0052", RegexOptions.None, TimeSpan.FromSeconds(5)));
        Assert.Contains("(theme 'light.theme.yaml', style 'body', key 'weight')", themedReport, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process, that a font of the theme that declares only a regular face is reported when the
    ///     text is bold (the family is named as the theme names it), that declaring the bold face (the same file) removes
    ///     the report, and that neither project reports anything about the characters that the fallback chain draws.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FaceNotAvailable_CustomFamilyWithoutBold_IsReportedUntilTheFaceIsDeclared()
    {
        // Arrange: the same project twice, with the bold face missing and declared
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(folder.Path, "brand.otf"));
        Write(folder, "printmark.yaml", "printmark: 1\nmetadata: {title: Brand, date: 2026-01-01}\ntheme: [brand.theme.yaml]\nfiles: [a.md]\n");
        Write(folder, "brand.theme.yaml", "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.otf}\nstyles: {body: {font: Brand}}\n");
        Write(folder, "declared.yaml", "printmark: 1\nmetadata: {title: Brand, date: 2026-01-01}\ntheme: [declared.theme.yaml]\nfiles: [a.md]\n");
        Write(folder, "declared.theme.yaml", "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.otf, bold: brand.otf}\nstyles: {body: {font: Brand}}\n");
        Write(folder, "a.md", "Plain **strong** words and Greek \u03B1\u03B2 letters.\n");

        // Act
        var missing = Runner.RunSeparately(out _, out var missingReport, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "missing.pdf");
        var declared = Runner.RunSeparately(out _, out var declaredReport, folder.Path, "dotnet", _dllPath, "declared.yaml", "--strict", "-o", "declared.pdf");

        // Assert
        Assert.Equal(0, missing);
        Assert.Contains("Warning: brand.theme.yaml:4: PM0052: The font 'Brand' has no Bold face; its Regular face is used instead (theme 'brand.theme.yaml', style 'body', key 'font', for its strong or emphasized text).", missingReport, StringComparison.Ordinal);
        Assert.Equal(0, declared);
        Assert.DoesNotContain("PM0052", declaredReport, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0035", declaredReport, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process, that a project whose theme names the bundled family Montserrat (and defines no
    ///     font) compiles with <c>--file-access within --allow-root docs --strict</c> and PDF/A-3 with nothing reported and the
    ///     text of the four styles drawn with the four Montserrat faces, and that a second build gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_BundledMontserrat_WithinAndStrict_CompilesCleanlyAndReproducibly()
    {
        // Arrange: a theme that names Montserrat with no fonts entry, and a document with every style
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\npdfa: a3u\nmetadata: {title: Demo, date: 2026-01-01}\ntheme: [m.theme.yaml]\nfiles: [body.md]\n");
        Write(folder, "docs/m.theme.yaml", "printmark-theme: 1\nstyles: {body: {font: Montserrat}, h1: {font: Montserrat}}\n");
        Write(folder, "docs/body.md", "# Montserrat\n\nPlain *italic* **bold** ***both*** text.\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success without a report, the same bytes, and the four faces embedded as subsets
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        var raw = System.Text.Encoding.Latin1.GetString(bytes);
        foreach (var face in new[] { "Montserrat-Regular", "Montserrat-Bold", "Montserrat-Italic", "Montserrat-BoldItalic" })
        {
            Assert.Matches($"/BaseFont\\s*/[A-Z]{{6}}\\+{face}\\b", raw);
        }
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of the issue (--file-access within --allow-root docs --strict),
    ///     that the IDs of a table with a narrow ID column stay whole: the exit code is 0, nothing is reported on standard
    ///     error, the extracted text has <c>REQ-001</c> and <c>REQ-002</c> and no <c>REQ-</c> that is cut off, both rows are
    ///     complete, and a second build gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_TableWithShortIds_KeepsEveryIdWholeAndReproducibly()
    {
        // Arrange: the project and the document of the issue (delimiter dashes 3, 3, and 66)
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nmetadata: {title: Demo}\nparts:\n  - {id: body, files: [body.md]}\n");
        Write(
            folder,
            "docs/body.md",
            "# Requirements\n\n| ID | Subsystem | Requirement |\n| :--- | :--- | :-------------------------------------------------------------- |\n"
            + "| REQ-001 | pump_driver | The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it. |\n"
            + "| REQ-002 | pump_driver | The pump driver shall limit the commanded current to 12 A at all times during operation. |\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var firstBytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success without a report
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        Assert.Equal(firstBytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));

        // Assert: each ID is whole in the extracted text and drawn on one baseline (a split ID has "REQ-" and its digits on two
        // baselines); the rows are complete
        using var document = PdfDocument.Open(firstBytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains("REQ-001 pump_driver", text, StringComparison.Ordinal);
        Assert.Contains("REQ-002 pump_driver", text, StringComparison.Ordinal);
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken).Letters
            .Where(letter => !string.IsNullOrWhiteSpace(letter.Text))
            .ToList();
        var joined = string.Concat(letters.Select(letter => letter.Text));
        foreach (var id in new[] { "REQ-001", "REQ-002" })
        {
            var start = joined.IndexOf(id, StringComparison.Ordinal);
            Assert.True(start >= 0, id);
            var idLetters = letters.Skip(start).Take(id.Length).ToList();
            Assert.All(idLetters, letter => Assert.Equal(idLetters[0].Bounds.Bottom, letter.Bounds.Bottom, 0.5));
        }
        Assert.Contains("REQ-001 pump_driver The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it.", text, StringComparison.Ordinal);
        Assert.Contains("REQ-002 pump_driver The pump driver shall limit the commanded current to 12 A at all times during operation.", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and --strict, the break hints of the author: <c>&lt;wbr&gt;</c>, the zero-width space,
    ///     and <c>&amp;shy;</c> in a paragraph, a table cell, and inline code give exit code 0 and nothing on standard error (no
    ///     PM0004 for <c>&lt;wbr&gt;</c>), the extracted text has the tokens whole with no hint character and no drawn hyphen, and
    ///     a second build gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_WbrAndSoftHyphen_BreakWithoutReportAndExtractWhole()
    {
        // Arrange: eight pieces that together are wider than the page; one token per kind of hint
        string[] pieces = ["ConfigurationManager", "RepositoryFactory", "ControllerService", "ProviderBuilder", "ValidationHandler", "SerializationContext", "DispatcherRegistry", "ResolverStrategy"];
        var whole = string.Concat(pieces);
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nmetadata: {title: Demo}\nparts:\n  - {id: body, files: [body.md]}\n");
        Write(
            folder,
            "docs/body.md",
            "# Hints\n\n"
            + $"One {string.Join("<wbr>", pieces)} two.\n\n"
            + $"| ID | Name |\n| --- | --- |\n| REQ-001 | {string.Join("&shy;", pieces)} |\n\n"
            + $"Code `{string.Join("\u200B", pieces)}` and `<wbr>` as typed.\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success without a report, identical bytes
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM0004", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));

        // Assert: every token whole in the extracted text, no hint character, no drawn hyphen
        using var document = PdfDocument.Open(bytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains($"One {whole} two.", text, StringComparison.Ordinal);
        Assert.Contains($"REQ-001 {whole}", text, StringComparison.Ordinal);
        Assert.Contains($"Code {whole} and <wbr> as typed.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\u00AD", text, StringComparison.Ordinal);
        Assert.DoesNotContain(pieces[0] + "-", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and --strict, the break ladder at the extremes: a crowded table of IDs breaks at the
    ///     hyphens without any report, a table with a 200-character hash and a table of forty columns are reported with
    ///     PM0027 (the second with the message that text is scaled), PM0027 stays a warning (exit code 0), and a second build
    ///     gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_BreakLadder_ReportsCharacterBreaksAndScaleAsWarningsAndReproducibly()
    {
        // Arrange
        static string Grid(int columns, string cell) =>
            "| " + string.Join(" | ", Enumerable.Range(1, columns).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat("---|", columns)) + "\n| " + string.Join(" | ", Enumerable.Repeat(cell, columns)) + " |\n";
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdef", 12)) + "01234567";
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nmetadata: {title: Demo}\nparts:\n  - {id: crowded, files: [crowded.md]}\n  - {id: hash, files: [hash.md]}\n  - {id: wide, files: [wide.md]}\n");
        Write(folder, "docs/crowded.md", "# Crowded\n\n" + Grid(6, "SYS-REQ-0001234"));
        Write(folder, "docs/hash.md", "# Hash\n\n| ID | Hash |\n|---|---|\n| REQ-001 | " + hash + " |\n");
        Write(folder, "docs/wide.md", "# Wide\n\n" + Grid(40, "WWWWWWWWWW"));

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success, two warnings (the hash and the forty columns), none for the crowded IDs
        Assert.Equal([0, 0], [first, second]);
        Assert.Equal(2, Regex.Matches(error, "PM0027", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Contains("text is scaled", error, StringComparison.Ordinal);
        Assert.Contains("between characters", error, StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(Path.Join(folder.Path, "out.pdf")), File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));

        // Assert: the IDs of the crowded table are whole in the extracted text
        using var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out.pdf")));
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains(string.Join(' ', Enumerable.Repeat("SYS-REQ-0001234", 6)), text, StringComparison.Ordinal);
        Assert.Contains("REQ-001 " + hash, text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process, that --severity beats --strict for the code it names in both directions: a strict
    ///     project with a character that no font has (PM0035) exits 1 and writes nothing, the same project with
    ///     <c>--severity PM0035=warning</c> exits 0 and writes the file (with the warning and the question mark), and a
    ///     code that no release defines is an error before any file is read.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_StrictWithSeverity_OverrideBeatsStrictForTheNamedCode()
    {
        // Arrange: a strict project whose only problem is one character that no bundled font has
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nstrict: true\nmetadata: {title: Demo}\nfiles: [a.md]\n");
        Write(folder, "docs/a.md", "# Page\n\nA private-use character \uE000 here.\n");

        // Act
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "strict.pdf");
        var lowered = Runner.RunSeparately(out _, out var loweredError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--severity", "PM0035=warning", "-o", "lowered.pdf");
        var typo = Runner.RunSeparately(out _, out var typoError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--severity", "PM9999=warning", "-o", "typo.pdf");

        // Assert
        Assert.Equal(1, strict);
        Assert.Contains("Error: ", strictError, StringComparison.Ordinal);
        Assert.Contains("PM0035", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
        Assert.Equal(0, lowered);
        Assert.Matches(@"Warning: .*a\.md:3: PM0035: ", loweredError);
        using var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "lowered.pdf")));
        Assert.Contains("A private-use character ? here.", Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5)), StringComparison.Ordinal);
        Assert.Equal(1, typo);
        Assert.Contains("Error: Unknown diagnostic code 'PM9999'; see help errors/codes", typoError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "typo.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process, that the <c>severity</c> key of a project file can only raise: a project that sets
    ///     PM0006 to information with a broken link keeps it a warning without <c>--strict</c> (exit 0, the file is written,
    ///     with the note PM0057 that names the level that stays), keeps it an error with <c>--strict</c> (exit 1, nothing is
    ///     written, with the note), and <c>--strict --severity PM0006=info</c>, the host's own choice, exits 0 and writes
    ///     the file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_ProjectFileLowering_KeepsTheLevelUnlessTheHostChoosesIt()
    {
        // Arrange: a project whose file lowers the broken link, and a document with one
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nseverity: {PM0006: info}\nmetadata: {title: Demo}\nfiles: [a.md]\n");
        Write(folder, "docs/a.md", "# Page\n\nSee [the other file](other/file.md).\n");

        // Act
        var lenient = Runner.RunSeparately(out var lenientOutput, out var lenientError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "lenient.pdf");
        var strict = Runner.RunSeparately(out var strictOutput, out var strictError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--strict", "-o", "strict.pdf");
        var chosen = Runner.RunSeparately(out var chosenOutput, out var chosenError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--strict", "--severity", "PM0006=info", "-o", "chosen.pdf");

        // Assert
        Assert.Equal(0, lenient);
        Assert.Matches(@"Warning: .*a\.md:3: PM0006: ", lenientError);
        Assert.Contains("PM0057: The project file sets PM0006 to info, but it stays warning", lenientOutput, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "lenient.pdf")));
        Assert.Equal(1, strict);
        Assert.Matches(@"Error: .*a\.md:3: PM0006: ", strictError);
        Assert.Contains("PM0057: The project file sets PM0006 to info, but it stays error", strictOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
        Assert.Equal(0, chosen);
        Assert.DoesNotContain("PM0057", chosenOutput + chosenError, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "chosen.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process, that --meta paths with a list index work for a project given by --project and
    ///     as the argument: an item is appended to the revisions shown in the file, an index that cannot be applied is a
    ///     PM0037 warning with the project file as its source, and with --strict the same index exits 1 and writes nothing.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MetaOption_Project_IndexPath_AppendsAndWarns()
    {
        // Arrange: a project with one revision and a revisions part
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "book/printmark.yaml", "printmark: 1\nmetadata:\n  title: Book\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: rev, kind: revisions, start: next}\n");
        Write(folder, "book/a.md", "# Intro\n\nText.\n");
        string[] meta = ["--meta", "revisions.1.version=2.0", "--meta", "revisions.1.description=Added by the build.", "--meta", "revisions.5.version=9.9"];

        // Act: with --project and with the project as the argument, and strictly
        var viaOption = Runner.RunSeparately(out _, out var optionError, folder.Path, "dotnet", [_dllPath, "--project", "book/printmark.yaml", "-o", "option.pdf", .. meta]);
        var viaArgument = Runner.RunSeparately(out _, out var argumentError, folder.Path, "dotnet", [_dllPath, "book/printmark.yaml", "-o", "argument.pdf", .. meta]);
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", [_dllPath, "book/printmark.yaml", "-o", "strict.pdf", "--strict", .. meta]);

        // Assert: both forms write the file with the appended revision and warn about the index past the end only
        Assert.Equal([0, 0], [viaOption, viaArgument]);
        foreach (var error in new[] { optionError, argumentError })
        {
            Assert.Contains("Warning: book/printmark.yaml: PM0037: The metadata override 'revisions.5.version' was ignored", error, StringComparison.Ordinal);
            Assert.DoesNotContain("revisions.1.version", error, StringComparison.Ordinal);
        }

        foreach (var name in new[] { "option.pdf", "argument.pdf" })
        {
            var text = PdfFile.AllText(PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, name))));
            Assert.Contains("Added by the build.", text, StringComparison.Ordinal);
            Assert.Contains("First release.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("9.9", text, StringComparison.Ordinal);
        }

        // Assert: strict is an error, exits 1, and writes no file
        Assert.Equal(1, strict);
        Assert.Contains("Error: book/printmark.yaml: PM0037", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process, that a --meta path with an index within an existing list sets that item and no
    ///     other: the description of the first of two revisions is replaced in the file, the second revision is as written,
    ///     the tool exits with code 0, and nothing is reported on standard error.
    /// </summary>
    [Fact]
    public void PrintMarkTool_MetaOption_Project_IndexPath_SetsAnItemOfAnExistingList()
    {
        // Arrange: a project with two revisions and a revisions part
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "book/printmark.yaml", "printmark: 1\nmetadata:\n  title: Book\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n    - {version: \"1.1\", date: 2026-02-03, description: Second release., author: Bob}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: rev, kind: revisions, start: next}\n");
        Write(folder, "book/a.md", "# Intro\n\nText.\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "book/printmark.yaml", "-o", "out.pdf", "--meta", "revisions.0.description=Corrected by the build.");

        // Assert: exit code 0 and no report; the first revision has the new description and the second is as written
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0037", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        var text = PdfFile.AllText(PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"))));
        Assert.Contains("Corrected by the build.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("First release.", text, StringComparison.Ordinal);
        Assert.Contains("Second release.", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that Pandoc defaults use working-folder paths, report their ignored keys (the template and the filters) as
    ///     notes, that --strict builds the same definition, and that --strict still fails on a key that is not a Pandoc key.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PandocDefaults_WorkingFolderPathsAndStrict_NotesBuildAndUnknownKeyFails()
    {
        // Arrange: the layout of this repository's documentation sets (paths relative to the repository root)
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/guide/definition.yaml", "input-files:\n  - docs/guide/title.txt\n  - docs/guide/intro.md\ntemplate: document_template.html\ntable-of-contents: true\ntoc-depth: 3\nnumber-sections: true\nfilters:\n  - docs/filters/x.lua\n");
        Write(folder, "docs/guide/bad.yaml", "input-files:\n  - docs/guide/title.txt\n  - docs/guide/intro.md\ntemplate: document_template.html\nmystery-key: 1\n");
        Write(folder, "docs/guide/title.txt", "---\ntitle: Guide\nauthor: DEMA Consulting\nlang: en-US\n---\n");
        Write(folder, "docs/guide/intro.md", "# Intro\n\nHello.\n");

        // Act
        var lax = Runner.RunInDirectory(out var laxOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "-o", "out/guide.pdf");
        var strict = Runner.RunInDirectory(out var strictOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "-o", "out/strict.pdf", "--strict");
        var unknown = Runner.RunInDirectory(out var unknownOutput, folder.Path, "dotnet", _dllPath, "docs/guide/bad.yaml", "-o", "out/bad.pdf", "--strict");

        // Assert: the template and the filters are notes (PM0014) and never a warning, in both modes, with a PDF
        Assert.Equal(0, lax);
        Assert.Contains("Info: docs/guide/definition.yaml", laxOutput, StringComparison.Ordinal);
        Assert.Contains("PM0014", laxOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0017", laxOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning:", laxOutput, StringComparison.Ordinal);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out", "guide.pdf"))))
        {
            Assert.Equal("Guide", document.Info.Title);
            Assert.Contains("1 Intro", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        Assert.Equal(0, strict);
        Assert.DoesNotContain("Error:", strictOutput, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "out", "strict.pdf")));

        // Assert: an unknown key that no Pandoc schema has still fails a strict build and writes nothing
        Assert.Equal(1, unknown);
        Assert.Contains("Error: docs/guide/bad.yaml", unknownOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "bad.pdf")));
    }

    /// <summary>
    ///     Test that a definition written with bare names (bare names beside the defaults file) fails from the folder above with a
    ///     hint, builds with <c>--pandoc-base defaults-file</c> and with the key <c>x-printmark: {base: defaults-file}</c>,
    ///     and that one defaults file with an <c>x-printmark</c> frame builds a document with cover and signatories.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PandocBase_DefaultsFileFolderAndFrame_BuildFromParentWorkingFolder()
    {
        // Arrange: the layout of a documentation set, run from the repository root
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/guide/definition.yaml", "input-files: [title.txt, intro.md]\n");
        Write(folder, "docs/guide/keyed.yaml", "input-files: [title.txt, intro.md]\nx-printmark:\n  base: defaults-file\n  metadata: {approver: [{name: Pat Lead, role: Lead}]}\n  parts:\n    - {id: cover, kind: cover}\n    - {id: body, files: [\"${input-files}\"], start: next}\n    - {id: sign, kind: signatories, start: next}\n");
        Write(folder, "docs/guide/title.txt", "---\ntitle: Guide\n---\n");
        Write(folder, "docs/guide/intro.md", "# Intro\n\nHello.\n");

        // Act
        var plain = Runner.RunInDirectory(out var plainOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "-o", "out/plain.pdf");
        var flagged = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "--pandoc-base", "defaults-file", "-o", "out/flag.pdf", "--strict");
        var keyed = Runner.RunInDirectory(out var keyedOutput, folder.Path, "dotnet", _dllPath, "docs/guide/keyed.yaml", "-o", "out/key.pdf", "--strict");
        var keyedBack = Runner.RunInDirectory(out var backOutput, folder.Path, "dotnet", _dllPath, "docs/guide/keyed.yaml", "--pandoc-base", "working", "-o", "out/back.pdf");
        var bad = Runner.RunSeparately(out _, out var badError, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "--pandoc-base", "project");

        // Assert: Pandoc semantics are the default and the error says what to do
        Assert.Equal(1, plain);
        Assert.Contains("found beside the defaults file as 'docs/guide/title.txt'", plainOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "plain.pdf")));

        // Assert: the flag and the key give the same document, and the frame adds the cover and the signatories
        Assert.Equal(0, flagged);
        Assert.Equal(0, keyed);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out", "flag.pdf"))))
        {
            Assert.Contains("Hello.", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out", "key.pdf"))))
        {
            var text = PdfFile.AllText(document);
            Assert.Contains("Hello.", text, StringComparison.Ordinal);
            Assert.Contains("Pat Lead", text, StringComparison.Ordinal);
            Assert.True(document.PageCount >= 3);
        }

        // Assert: the flag beats the key, and a bad value is a usage error that names the choices
        Assert.Equal(1, keyedBack);
        Assert.Contains("'title.txt' was not found", backOutput, StringComparison.Ordinal);
        Assert.Equal(1, bad);
        Assert.Contains("--pandoc-base requires 'working' or 'defaults-file', not 'project'", badError, StringComparison.Ordinal);
        Assert.DoesNotContain("Error:", keyedOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a definition written with bare names, run from the folder above with <c>--file-access within</c> and
    ///     <c>--allow-root docs</c>, gets the <c>defaults-file</c> hint and not an outside-the-roots message, that
    ///     <c>--pandoc-base defaults-file</c> builds it under the same confinement, and that an input that is really outside
    ///     the roots is still reported as outside.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_PandocBareNamesBesideDefaults_GivesBaseHintAndBuildsWithBase()
    {
        // Arrange: the layout of a documentation set, run from the repository root
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/guide/definition.yaml", "input-files: [title.txt, intro.md]\n");
        Write(folder, "docs/guide/outside.yaml", "input-files: [top.md]\n");
        Write(folder, "docs/guide/title.txt", "---\ntitle: Guide\n---\n");
        Write(folder, "docs/guide/intro.md", "# Intro\n\nHello.\n");
        Write(folder, "top.md", "# Top\n");

        // Act
        var plain = Runner.RunInDirectory(out var plainOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "-o", "out/plain.pdf");
        var confined = Runner.RunInDirectory(
            out var confinedOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "--file-access", "within", "--allow-root", "docs", "-o", "out/within.pdf");
        var withBase = Runner.RunInDirectory(
            out _, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "--file-access", "within", "--allow-root", "docs", "--pandoc-base", "defaults-file", "-o", "out/base.pdf", "--strict");
        var outside = Runner.RunInDirectory(
            out var outsideOutput, folder.Path, "dotnet", _dllPath, "docs/guide/outside.yaml", "--file-access", "within", "--allow-root", "docs", "-o", "out/outside.pdf");

        // Assert: the same message with and without confinement, and no word about the roots
        Assert.Equal(1, plain);
        Assert.Equal(1, confined);
        Assert.Contains("found beside the defaults file as 'docs/guide/title.txt'", plainOutput, StringComparison.Ordinal);
        Assert.Contains("found beside the defaults file as 'docs/guide/title.txt'", confinedOutput, StringComparison.Ordinal);
        Assert.Contains("--pandoc-base defaults-file", confinedOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("outside the allowed roots", confinedOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "within.pdf")));

        // Assert: the base builds it under the confinement
        Assert.Equal(0, withBase);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out", "base.pdf"))))
        {
            Assert.Contains("Hello.", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        // Assert: a file that is really outside the roots is reported as outside
        Assert.Equal(1, outside);
        Assert.Contains("outside the allowed roots", outsideOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("beside the defaults file", outsideOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a contained file scope refuses a project input outside its root, with an error and no output.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_InputOutsideRoot_IsRefused()
    {
        // Arrange: the working folder is the project folder; the input is in its parent
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "work/printmark.yaml", "printmark: 1\nfiles: [../outside.md]\n");
        Write(folder, "outside.md", "secret\n");

        // Act
        var exit = Runner.RunInDirectory(
            out var output, Path.Join(folder.Path, "work"), "dotnet", _dllPath, "printmark.yaml", "-o", "o.pdf", "--file-access", "within");

        // Assert
        Assert.Equal(1, exit);
        Assert.Contains("outside.md", output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "work", "o.pdf")));
    }

    /// <summary>
    ///     Test that a theme file given with --theme styles a plain Markdown compilation over the built-in theme, and that
    ///     an unknown key in the theme is reported with the file of the theme without stopping the document.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ThemeOption_Provided_StylesTheDocumentAndReportsBadThemes()
    {
        // Arrange: a theme that numbers headings as 1-1 and a theme with an unknown key
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\n## Two\n\ntext\n");
        Write(folder, "good.theme.yaml", "printmark-theme: 1\nextends: default\nheading-numbers: {format: \"{1}-{2}\", depth: 2}\n");
        Write(folder, "bad.theme.yaml", "printmark-theme: 1\nextends: default\nbogus-key: 1\n");

        // Act
        var styled = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "styled.pdf", "--theme", "good.theme.yaml", "--number-headings");
        var plain = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "plain.pdf", "--number-headings");
        var bad = Runner.RunInDirectory(out var badOutput, folder.Path, "dotnet", _dllPath, "a.md", "-o", "bad.pdf", "--theme", "bad.theme.yaml");

        // Assert: the theme changes the numbers, and the bad theme is named in the report next to a finished document
        Assert.Equal(0, styled);
        Assert.Equal(0, plain);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "styled.pdf"))))
        {
            Assert.Contains("1-1 Two", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "plain.pdf"))))
        {
            Assert.DoesNotContain("1-1 Two", PdfFile.AllText(document), StringComparison.Ordinal);
            Assert.Contains("1.1 Two", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        Assert.Equal(0, bad);
        Assert.Contains("bad.theme.yaml", badOutput, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "bad.pdf")));
    }

    /// <summary>
    ///     Test that the help text lists the project options.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Help_ListsProjectOptions()
    {
        // Act
        var exit = Runner.Run(out var output, "dotnet", _dllPath, "--help");

        // Assert
        Assert.Equal(0, exit);
        foreach (var option in new[] { "--project", "--meta", "--strict", "--theme", "<project.yaml>" })
        {
            Assert.Contains(option, output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that an unresolved link and an unresolved anchor in plain Markdown files, which are no project, are
    ///     warnings that leave a PDF file without --strict, and errors that leave none with it.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_PlainFilesUnresolvedLinkAndAnchor_WarnsOrFails()
    {
        // Arrange: two files, with a link to a heading that does not exist, a link to a heading of the other file that
        // does not exist, and a link to a file outside the document that has no base address
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\nSee [here](#nowhere), [there](b.md#missing-heading), and [away](c.md).\n");
        Write(folder, "b.md", "# Bee\n\nText.\n");

        // Act: compile without and with --strict, capturing the two streams apart
        var lax = Runner.RunSeparately(out _, out var laxError, folder.Path, "dotnet", _dllPath, "a.md", "b.md", "-o", "lax.pdf");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "a.md", "b.md", "-o", "strict.pdf", "--strict");

        // Assert: the two anchor problems (PM0028) and the file link (PM0006) are warnings and a PDF file, or errors and none
        Assert.Equal(0, lax);
        Assert.Matches(@"(?m)^Warning: a\.md:3: PM0028: .*#nowhere", laxError);
        Assert.Matches(@"(?m)^Warning: a\.md:3: PM0028: .*b\.md#missing-heading", laxError);
        Assert.Matches(@"(?m)^Warning: a\.md:3: PM0006: .*c\.md", laxError);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "lax.pdf")));
        Assert.Equal(1, strict);
        Assert.Matches(@"(?m)^Error: a\.md:3: PM0028: .*#nowhere", strictError);
        Assert.Matches(@"(?m)^Error: a\.md:3: PM0028: .*b\.md#missing-heading", strictError);
        Assert.Matches(@"(?m)^Error: a\.md:3: PM0006: .*c\.md", strictError);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test that a project with <c>strict: true</c> fails on an unresolved anchor without the option, and that a project
    ///     without it only warns.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_ProjectKey_UnresolvedAnchorFailsWithoutTheOption()
    {
        // Arrange: two projects over one file that links to a heading that does not exist
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\nSee [here](#nowhere).\n");
        Write(folder, "lax.yaml", "printmark: 1\noutput: lax.pdf\nfiles: [a.md]\n");
        Write(folder, "strict.yaml", "printmark: 1\noutput: strict.pdf\nstrict: true\nfiles: [a.md]\n");

        // Act
        var lax = Runner.RunSeparately(out _, out var laxError, folder.Path, "dotnet", _dllPath, "lax.yaml");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "strict.yaml");

        // Assert
        Assert.Equal(0, lax);
        Assert.Contains("Warning: a.md:3: PM0028", laxError, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "lax.pdf")));
        Assert.Equal(1, strict);
        Assert.Contains("Error: a.md:3: PM0028", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process and the exact command line of issue 58, that a revisions part with
    ///     <c>show-empty: false</c> in a document without revisions leaves the part out (one page under --strict, with no
    ///     diagnostic), that without the key the same document has two pages, and that the key stays an error on another
    ///     kind of part.
    /// </summary>
    [Fact]
    public void PrintMarkTool_RevisionsShowEmpty_False_OmitsTheEmptyPartUnderStrict()
    {
        // Arrange: the project of the issue, with and without the key, and a project that puts the key on a content part
        using var folder = ScratchDirectory.Create("printmark_test_");
        const string Project = "printmark: 1\nmetadata: {title: Demo}\nparts:\n  - {id: revisions, kind: revisions, start: next KEY}\n  - {id: body, files: [body.md], start: next}\n";
        Write(folder, "docs/body.md", "# Introduction\n\nThis document has no revisions metadata.\n");
        Write(folder, "docs/printmark.yaml", Project.Replace(" KEY", string.Empty, StringComparison.Ordinal));
        Write(folder, "docs/omit.yaml", Project.Replace("KEY", ", show-empty: false", StringComparison.Ordinal));
        Write(folder, "docs/wrong.yaml", "printmark: 1\nparts:\n  - {id: body, files: [body.md], show-empty: false}\n");

        // Act
        var kept = Runner.RunSeparately(out _, out var keptError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "kept.pdf");
        var omitted = Runner.RunSeparately(out _, out var omittedError, folder.Path, "dotnet", _dllPath, "docs/omit.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "omitted.pdf");
        var wrong = Runner.RunSeparately(out _, out var wrongError, folder.Path, "dotnet", _dllPath, "docs/wrong.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "wrong.pdf");

        // Assert: two pages without the key, one page with it and nothing reported, and an error for the other kind of part
        Assert.Equal(0, kept);
        Assert.DoesNotContain("PM00", keptError, StringComparison.Ordinal);
        using var keptDocument = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "kept.pdf")));
        Assert.Equal(2, keptDocument.PageCount);
        Assert.Contains("No revisions recorded.", PdfFile.AllText(keptDocument), StringComparison.Ordinal);
        Assert.Equal(0, omitted);
        Assert.DoesNotContain("PM00", omittedError, StringComparison.Ordinal);
        using var omittedDocument = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "omitted.pdf")));
        Assert.Equal(1, omittedDocument.PageCount);
        var text = PdfFile.AllText(omittedDocument);
        Assert.Contains("This document has no revisions metadata.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", text, StringComparison.Ordinal);
        Assert.DoesNotContain("No revisions recorded.", text, StringComparison.Ordinal);
        Assert.Equal(1, wrong);
        Assert.Contains("PM0012", wrongError, StringComparison.Ordinal);
        Assert.Contains("'show-empty'", wrongError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "wrong.pdf")));
    }

    /// <summary>
    ///     Test that a missing picture (PM0024) is a warning that leaves a PDF file without --strict, and an error that
    ///     leaves none with it, for plain Markdown files and for a project (issue 28).
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_MissingImage_WarnsOrFails()
    {
        // Arrange: a file with a picture that does not exist, and a project over it
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\n![A picture](missing.png)\n");
        Write(folder, "printmark.yaml", "printmark: 1\noutput: project.pdf\nfiles: [a.md]\n");

        // Act: plain files without and with --strict, and the project with --strict
        var lax = Runner.RunSeparately(out _, out var laxError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "lax.pdf");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "strict.pdf", "--strict");
        var project = Runner.RunSeparately(out _, out var projectError, folder.Path, "dotnet", _dllPath, "--project", "printmark.yaml", "--strict");

        // Assert: a warning and a file, or an error and none
        Assert.Equal(0, lax);
        Assert.Contains("Warning: a.md:3: PM0024", laxError, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "lax.pdf")));
        Assert.Equal(1, strict);
        Assert.Contains("Error: a.md:3: PM0024", strictError, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning: a.md:3: PM0024", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
        Assert.Equal(1, project);
        Assert.Contains("Error: a.md:3: PM0024", projectError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "project.pdf")));
    }

    /// <summary>
    ///     Test that --strict leaves the other warnings that are found while the pages are laid out, here an unknown span
    ///     class (PM0036), and the report of raw HTML (PM0004) warnings, and still writes the PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_OtherLayoutWarningAndRawHtml_StayWarnings()
    {
        // Arrange: a file with an unknown span class and an unknown inline tag
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\nSome [styled]{.missing} words and a <file> tag.\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "o.pdf", "--strict");

        // Assert: both are warnings, the exit code is 0, and the file is written
        Assert.Equal(0, exit);
        Assert.Contains("Warning: a.md:3: PM0036", error, StringComparison.Ordinal);
        Assert.Contains("Warning: a.md:3: PM0004", error, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "o.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process and --strict, the reproduction of the HTML scripts: <c>&lt;sup&gt;</c> and
    ///     <c>&lt;sub&gt;</c> in table cells and a paragraph give exit code 0 and no PM0004, and the file is written.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_HtmlSupAndSub_AreDrawnWithoutReport()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "| Quantity | Value |\n|---|---|\n| Rate | 10<sup>7</sup> s<sup>-1</sup> |\n| Water | H<sub>2</sub>O |\n\nAcceleration in mm/s<sup>2</sup>, CO<sub>2</sub>; Pandoc forms: mm/s^2^, CO~2~.\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "o.pdf", "--strict");

        // Assert
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0004", error, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "o.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process and --strict, an imported Pandoc definition whose three files share an anchor:
    ///     without the setting the build fails with PM0043 naming the first file (the one Pandoc would pick), and with
    ///     <c>x-printmark: {anchors: first}</c> it exits 0 with no report, writing the same file twice.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_PandocDefaultsAmbiguousAnchor_NamesTheWinnerAndAnchorsFirstBuilds()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# Alpha\n\nSee [the setup](#setup-steps).\n");
        Write(folder, "z.md", "# Setup steps\n\nText.\n");
        Write(folder, "b.md", "# Setup steps\n\nMore.\n");
        Write(folder, "plain.yaml", "input-files: [a.md, z.md, b.md]\n");
        Write(folder, "first.yaml", "input-files: [a.md, z.md, b.md]\nx-printmark:\n  anchors: first\n");
        Write(folder, "bad.yaml", "input-files: [a.md, z.md, b.md]\nx-printmark:\n  anchors: all\n");

        // Act
        var plain = Runner.RunSeparately(out _, out var plainError, folder.Path, "dotnet", _dllPath, "plain.yaml", "-o", "plain.pdf", "--strict");
        var first = Runner.RunSeparately(out _, out var firstError, folder.Path, "dotnet", _dllPath, "first.yaml", "-o", "first.pdf", "--strict");
        var again = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "first.yaml", "-o", "again.pdf", "--strict");
        var bad = Runner.RunSeparately(out _, out var badError, folder.Path, "dotnet", _dllPath, "bad.yaml", "-o", "bad.pdf", "--strict");

        // Assert
        Assert.Equal(1, plain);
        Assert.Contains("PM0043", plainError, StringComparison.Ordinal);
        Assert.Contains("Pandoc would link to the one in z.md.", plainError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "plain.pdf")));
        Assert.Equal(0, first);
        Assert.DoesNotContain("PM0043", firstError, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0028", firstError, StringComparison.Ordinal);
        Assert.Equal(0, again);
        Assert.Equal(File.ReadAllBytes(Path.Join(folder.Path, "first.pdf")), File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        Assert.Equal(1, bad);
        Assert.Contains("'x-printmark.anchors' must be first or report, not 'all'.", badError, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and --strict, the reproduction of the unmatched bracket: interval notation next
    ///     to a link gives exit code 0 and no PM0007 on standard error, and the file is written.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Strict_UnmatchedBracketBeforeLink_IsTextWithoutReport()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "b.md", "The half-open interval [0, 360) and the interval (0, 1] and a closed [0, 1] are fine.\n\nAnother half-open interval: [10, 20) next to a [link](https://example.com).\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "b.md", "-o", "o.pdf", "--strict");

        // Assert
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0007", error, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "o.pdf")));
    }

    /// <summary>
    ///     Test that a theme file that is missing or is not valid YAML is an error that leaves no PDF file, and that an
    ///     unknown key in a theme is an error only with --strict (D9).
    /// </summary>
    [Fact]
    public void PrintMarkTool_ThemeOption_BadFiles_ReportErrorsAndStrictFailsOnUnknownKeys()
    {
        // Arrange: a document, a theme that is not valid YAML, and a theme with an unknown key
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\ntext\n");
        Write(folder, "invalid.theme.yaml", "printmark-theme: 1\nextends: default\nheading-numbers: [\n");
        Write(folder, "unknown.theme.yaml", "printmark-theme: 1\nextends: default\nbogus-key: 1\n");

        // Act
        var missing = Runner.RunSeparately(out _, out var missingError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "missing.pdf", "--theme", "nope.theme.yaml");
        var invalid = Runner.RunSeparately(out _, out var invalidError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "invalid.pdf", "--theme", "invalid.theme.yaml");
        var lax = Runner.RunSeparately(out _, out var laxError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "lax.pdf", "--theme", "unknown.theme.yaml");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "strict.pdf", "--theme", "unknown.theme.yaml", "--strict");

        // Assert: the unreadable and the invalid theme are errors; the unknown key is a warning, and an error with --strict
        Assert.Equal(1, missing);
        Assert.Contains("Error: nope.theme.yaml: PM0012", missingError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "missing.pdf")));
        Assert.Equal(1, invalid);
        Assert.Matches(@"Error: invalid\.theme\.yaml:\d+: PM0012", invalidError);
        Assert.False(File.Exists(Path.Join(folder.Path, "invalid.pdf")));
        Assert.Equal(0, lax);
        Assert.Contains("Warning: unknown.theme.yaml:3: PM0013", laxError, StringComparison.Ordinal);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "lax.pdf")));
        Assert.Equal(1, strict);
        Assert.Contains("Error: unknown.theme.yaml:3: PM0013", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test that with several --theme options an unknown key is reported with the file that holds it and its line, not
    ///     with the last theme file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ThemeOption_Repeated_UnknownKeyNamesTheFileThatHoldsIt()
    {
        // Arrange: an unknown key in the first theme only (line 3), and a second theme without problems
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\ntext\n");
        Write(folder, "u1.theme.yaml", "printmark-theme: 1\nheading-numbers: {depth: 2}\nbogus-key: 1\n");
        Write(folder, "u2.theme.yaml", "printmark-theme: 1\nheading-numbers: {format: \"{1}/{2}\"}\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "o.pdf", "--theme", "u1.theme.yaml", "--theme", "u2.theme.yaml");

        // Assert: one warning, at the file and line of the key
        Assert.Equal(0, exit);
        Assert.Single(Regex.Matches(error, @"(?m)^Warning: .*PM0013: "));
        Assert.Contains("Warning: u1.theme.yaml:3: PM0013", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that repeated --theme options layer in the order given, key by key (the last value wins and the other keys
    ///     of the earlier theme stay), and that they win over the theme of a project.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ThemeOption_Repeated_LayersInOrderAndLastWins()
    {
        // Arrange: a first theme with a heading number format and the A5 page size, a second theme that changes only the
        // format, and a project whose own theme has a third format; none writes 'extends: default', because that would
        // put the built-in theme above the themes before it (each theme is preceded by the chain that it extends)
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\n## Two\n\ntext\n");
        Write(folder, "first.theme.yaml", "printmark-theme: 1\nheading-numbers: {format: \"{1}-{2}\", depth: 2}\npage-templates:\n  default: {size: a5}\n");
        Write(folder, "second.theme.yaml", "printmark-theme: 1\nheading-numbers: {format: \"{1}/{2}\"}\n");
        Write(folder, "project.theme.yaml", "printmark-theme: 1\nheading-numbers: {format: \"{1}:{2}\", depth: 2}\n");
        Write(folder, "printmark.yaml", "printmark: 1\ntheme: [project.theme.yaml]\nfiles: [a.md]\n");

        // Act: both orders over plain files, and the same two themes over the project
        var forward = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "forward.pdf", "--number-headings", "--theme", "first.theme.yaml", "--theme", "second.theme.yaml");
        var reverse = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "reverse.pdf", "--number-headings", "--theme", "second.theme.yaml", "--theme", "first.theme.yaml");
        var overProject = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "project.pdf", "--number-headings", "--theme", "first.theme.yaml");
        var projectOnly = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "alone.pdf", "--number-headings");

        // Assert: the last theme gives the format, the page size of the first theme stays, and the command line beats the project
        Assert.Equal(0, forward);
        Assert.Equal(0, reverse);
        Assert.Equal(0, overProject);
        Assert.Equal(0, projectOnly);
        AssertThemeResult(Path.Join(folder.Path, "forward.pdf"), "1/1 Two", "1-1 Two", 419.53);
        AssertThemeResult(Path.Join(folder.Path, "reverse.pdf"), "1-1 Two", "1/1 Two", 419.53);
        AssertThemeResult(Path.Join(folder.Path, "project.pdf"), "1-1 Two", "1:1 Two", 419.53);
        AssertThemeResult(Path.Join(folder.Path, "alone.pdf"), "1:1 Two", "1-1 Two", 612);
    }

    /// <summary>
    ///     Asserts the heading number and the page width of a PDF file written by the theme layering test.
    /// </summary>
    /// <param name="path">The path of the PDF file.</param>
    /// <param name="present">The heading that the file must hold.</param>
    /// <param name="absent">The heading that the file must not hold.</param>
    /// <param name="width">The width of the pages, in points.</param>
    private static void AssertThemeResult(string path, string present, string absent, double width)
    {
        using var document = PdfFile.Open(path);
        var text = PdfFile.AllText(document);
        Assert.Contains(present, text, StringComparison.Ordinal);
        Assert.DoesNotContain(absent, text, StringComparison.Ordinal);
        Assert.Equal(width, document.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Test that the names of the embedded files do not depend on the folder that the tool is started in: a project
    ///     names them relative to the project folder, plain files relative to their common folder, and both builds give
    ///     the same bytes from two working folders.
    /// </summary>
    [Fact]
    public void PrintMarkTool_AttachSources_FromTwoWorkingFolders_NamesAreRelativeAndBytesIdentical()
    {
        // Arrange: a project in docs/ that embeds its sources and its own file, over files in docs/ and docs/sub/
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nfiles: [a.md, sub/b.md]\nattachments: {sources: true, project-files: true}\n");
        Write(folder, "docs/a.md", "# A\n\nText.\n");
        Write(folder, "docs/sub/b.md", "# B\n\nText.\n");
        var docs = Path.Join(folder.Path, "docs");

        // Act: build each from the scratch folder and from docs/, each time into the folder that holds the outputs
        var projectFromRoot = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "project1.pdf");
        var projectFromDocs = Runner.RunInDirectory(out _, docs, "dotnet", _dllPath, "printmark.yaml", "-o", "../project2.pdf");
        var plainFromRoot = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "docs/a.md", "docs/sub/b.md", "--attach-sources", "-o", "plain1.pdf");
        var plainFromDocs = Runner.RunInDirectory(out _, docs, "dotnet", _dllPath, "a.md", "sub/b.md", "--attach-sources", "-o", "../plain2.pdf");

        // Assert: the same names, relative to the project folder or to the common folder, and the same bytes
        Assert.Equal(0, projectFromRoot);
        Assert.Equal(0, projectFromDocs);
        Assert.Equal(0, plainFromRoot);
        Assert.Equal(0, plainFromDocs);
        Assert.Equal(["a.md", "printmark.yaml", "sub/b.md"], EmbeddedNames(Path.Join(folder.Path, "project1.pdf")));
        Assert.Equal(["a.md", "printmark.yaml", "sub/b.md"], EmbeddedNames(Path.Join(folder.Path, "project2.pdf")));
        Assert.Equal(["a.md", "sub/b.md"], EmbeddedNames(Path.Join(folder.Path, "plain1.pdf")));
        Assert.Equal(["a.md", "sub/b.md"], EmbeddedNames(Path.Join(folder.Path, "plain2.pdf")));
        Assert.Equal(File.ReadAllBytes(Path.Join(folder.Path, "project1.pdf")), File.ReadAllBytes(Path.Join(folder.Path, "project2.pdf")));
        Assert.Equal(File.ReadAllBytes(Path.Join(folder.Path, "plain1.pdf")), File.ReadAllBytes(Path.Join(folder.Path, "plain2.pdf")));
    }

    /// <summary>
    ///     Test that an extra attachment that is reached through <c>..</c> from a project in the working folder (or in a
    ///     folder below it) is named the same, and gives the same bytes, from two working folders.
    /// </summary>
    [Fact]
    public void PrintMarkTool_AttachFiles_ReachedThroughParentFolder_NamesAndBytesIdentical()
    {
        // Arrange: a project in docs/ that attaches a file beside docs/ and one that comes back into docs/
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nfiles: [a.md]\nattachments:\n  files: [../other/n.txt, ../docs/sub/back.txt]\n");
        Write(folder, "docs/a.md", "# A\n\nText.\n");
        Write(folder, "docs/sub/back.txt", "b\n");
        Write(folder, "other/n.txt", "n\n");
        var docs = Path.Join(folder.Path, "docs");

        // Act: build from the scratch folder and from docs/ (where the file beside it is reached by a path that starts with ..)
        var fromRoot = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "one.pdf");
        var fromDocs = Runner.RunInDirectory(out _, docs, "dotnet", _dllPath, "printmark.yaml", "-o", "../two.pdf");

        // Assert: the same names and the same bytes
        Assert.Equal(0, fromRoot);
        Assert.Equal(0, fromDocs);
        Assert.Equal(["n.txt", "sub/back.txt"], EmbeddedNames(Path.Join(folder.Path, "one.pdf")));
        Assert.Equal(["n.txt", "sub/back.txt"], EmbeddedNames(Path.Join(folder.Path, "two.pdf")));
        Assert.Equal(File.ReadAllBytes(Path.Join(folder.Path, "one.pdf")), File.ReadAllBytes(Path.Join(folder.Path, "two.pdf")));
    }

    /// <summary>
    ///     Gets the sorted names of the files that a PDF file embeds.
    /// </summary>
    /// <param name="path">The path of the PDF file.</param>
    /// <returns>The names of the embedded files, in ordinal order.</returns>
    private static string?[] EmbeddedNames(string path)
    {
        using var document = PdfFile.Open(path);
        return document.EmbeddedFiles.Select(file => file.Name).Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    ///     Test that a file pattern that matches no file is reported once, as a warning, and that it is an error with
    ///     --strict.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Project_PatternMatchingNothing_IsReportedOnce()
    {
        // Arrange: a project with one file and one pattern that matches nothing
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\ntext\n");
        Write(folder, "printmark.yaml", "printmark: 1\noutput: o.pdf\nfiles: [a.md, \"nothing/*.md\"]\n");

        // Act
        var lax = Runner.RunSeparately(out _, out var laxError, folder.Path, "dotnet", _dllPath, "printmark.yaml");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "strict.pdf", "--strict");

        // Assert: one warning for the pattern, a PDF file; with --strict one error and no file
        Assert.Equal(0, lax);
        Assert.Single(Regex.Matches(laxError, @"(?m)^Warning: .*PM0012: .*nothing/\*\.md"));
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "o.pdf")));
        Assert.Equal(1, strict);
        Assert.Single(Regex.Matches(strictError, @"(?m)^Error: .*PM0012: .*nothing/\*\.md"));
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test that a PDF/A level together with empty signature fields is an error that leaves no PDF file, and that the
    ///     same project without a level is written.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PdfAWithSignatureFields_Provided_ReportsErrorAndWritesNothing()
    {
        // Arrange: a project with a signature part that writes empty signature fields for one approver
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\ntext\n");
        Write(folder, "printmark.yaml", "printmark: 1\nmetadata: {approver: [A. Smith]}\nparts:\n  - {id: body, files: [a.md]}\n  - {id: sign, kind: signatories, signature-fields: true}\n");

        // Act: compile without a level and with a PDF/A level
        var plain = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "plain.pdf");
        var archived = Runner.RunSeparately(out _, out var archivedError, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "archived.pdf", "--pdfa", "a3u");

        // Assert: without a level the file is written; with one the combination is an error and no file is written
        Assert.Equal(0, plain);
        Assert.True(PdfFile.HasPdfSignature(Path.Join(folder.Path, "plain.pdf")));
        Assert.Equal(1, archived);
        Assert.Matches(@"(?m)^Error: PM0032: PDF/A cannot be combined with empty signature fields", archivedError);
        Assert.False(File.Exists(Path.Join(folder.Path, "archived.pdf")));
    }

    /// <summary>
    ///     Test that a log file or an output file that is the project file, or a file of the project, is refused before
    ///     anything is replaced, so the project and its files are kept.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ProjectFiles_LogOrOutputIsAFileOfTheProject_ReportsErrorAndKeepsFiles()
    {
        // Arrange: a project, its input, and the content that each file must keep
        using var folder = ScratchDirectory.Create("printmark_test_");
        const string ProjectText = "printmark: 1\noutput: o.pdf\nfiles: [a.md]\n";
        Write(folder, "printmark.yaml", ProjectText);
        Write(folder, "a.md", "# One\n\ntext\n");

        // Act: name the project, the input, and the output of the project as the log file, and the project as the output
        var logIsProject = Runner.RunInDirectory(out var logIsProjectOutput, folder.Path, "dotnet", _dllPath, "printmark.yaml", "--log", "printmark.yaml");
        var logIsInput = Runner.RunInDirectory(out var logIsInputOutput, folder.Path, "dotnet", _dllPath, "printmark.yaml", "--log", "a.md");
        var logIsOutput = Runner.RunInDirectory(out var logIsOutputOutput, folder.Path, "dotnet", _dllPath, "printmark.yaml", "--log", "o.pdf");
        var outputIsProject = Runner.RunInDirectory(out var outputIsProjectOutput, folder.Path, "dotnet", _dllPath, "printmark.yaml", "-o", "printmark.yaml");

        // Assert: every one is refused with exit code 1, and no file that the run read changed; the PDF file of the project
        // is the file that the log never replaces
        Assert.Equal(1, logIsProject);
        Assert.Contains("Error: Failed to open log file 'printmark.yaml': the file is also an input file named on the command line", logIsProjectOutput, StringComparison.Ordinal);
        Assert.Equal(1, logIsInput);
        Assert.Contains("Error: The PDF file 'o.pdf' was written, but the log file 'a.md' was not written because it is a file that the run read; the log entries are on the console", logIsInputOutput, StringComparison.Ordinal);
        Assert.Equal(1, logIsOutput);
        Assert.Contains("Error: The log file 'o.pdf' was not written because it is a file that the run read", logIsOutputOutput, StringComparison.Ordinal);
        Assert.Equal(1, outputIsProject);
        Assert.Contains("Error: The output file 'printmark.yaml' is also an input file named on the command line", outputIsProjectOutput, StringComparison.Ordinal);
        Assert.Equal(ProjectText, File.ReadAllText(Path.Join(folder.Path, "printmark.yaml")));
        Assert.Equal("# One\n\ntext\n", File.ReadAllText(Path.Join(folder.Path, "a.md")));
        Assert.StartsWith("%PDF", File.ReadAllText(Path.Join(folder.Path, "o.pdf")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     A one-pixel PNG picture, for the tests of what a document may reach.
    /// </summary>
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>
    ///     Copies the test font (a small OpenType font) to a path below the scratch folder, creating the folders.
    /// </summary>
    /// <param name="folder">The scratch folder.</param>
    /// <param name="relative">The path of the copy below the scratch folder.</param>
    private static void WriteFont(ScratchDirectory folder, string relative)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), path, overwrite: true);
    }

    /// <summary>
    ///     Counts the custom fonts that a PDF file embeds (the test font is embedded as <c>EmbeddedFont</c>).
    /// </summary>
    /// <param name="path">The path of the PDF file.</param>
    /// <returns>The number of embedded custom fonts.</returns>
    private static int CustomFontCount(string path) =>
        Regex.Matches(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path)), @"/FontName\s*/[A-Z]{6}\+EmbeddedFont").Count;

    /// <summary>
    ///     Test that a theme file outside the allowed roots is a host input: it is applied, with the roots still holding
    ///     for the document.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_ThemeOutsideRoot_IsAHostInputAndIsApplied()
    {
        // Arrange: the working folder is the only root; the theme, which sets A4, is in its parent
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "work/a.md", "# One\n\ntext\n");
        Write(folder, "outside.theme.yaml", "printmark-theme: 1\nextends: default\npage-templates:\n  default:\n    size: a4\n");

        // Act
        var exit = Runner.RunInDirectory(
            out var output, Path.Join(folder.Path, "work"), "dotnet", _dllPath, "a.md", "-o", "o.pdf", "--theme", "../outside.theme.yaml", "--file-access", "within");

        // Assert: the document was compiled with the theme
        Assert.Equal(0, exit);
        Assert.DoesNotContain("Error", output, StringComparison.Ordinal);
        using var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "work", "o.pdf")));
        Assert.Equal(595.28, document.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Test the command of the issue: a project in <c>docs</c> confined with <c>--allow-root docs</c>, a theme with a
    ///     font beside it, and an output, a log file, all outside the root, are compiled, and the font of the theme is
    ///     embedded.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HostInputs_ThemeFontAndOutputOutsideTheRoots_ProjectCompilesWithTheFont()
    {
        // Arrange: the project and its content in docs; the theme with its font, and the output folder, are outside docs
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/a.md", "# One\n\nabc text\n");
        Write(folder, "docs/p.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(folder, "themes/t.yaml", "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.otf}\nstyles:\n  body: {font: Brand}\npage-templates:\n  default:\n    size: a4\n");
        WriteFont(folder, "themes/brand.otf");

        // Act
        var exit = Runner.RunInDirectory(
            out var output, folder.Path, "dotnet", _dllPath, "--project", "docs/p.yaml", "--allow-root", "docs", "--theme", "themes/t.yaml", "-o", "out/x.pdf", "--log", "out/run.log");

        // Assert: written outside the roots, with the A4 size and the font of the theme
        Assert.Equal(0, exit);
        Assert.DoesNotContain("Error", output, StringComparison.Ordinal);
        var pdf = Path.Join(folder.Path, "out", "x.pdf");
        using (var document = PdfDocument.Open(File.ReadAllBytes(pdf)))
        {
            Assert.Equal(595.28, document.Pages[0].MediaBox.Width, 0.01);
        }

        Assert.Equal(1, CustomFontCount(pdf));
        Assert.Contains("Wrote out/x.pdf", File.ReadAllText(Path.Join(folder.Path, "out", "run.log")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a theme reads its fonts only from its own folder: a path that leaves the folder of the theme with
    ///     <c>..</c> is refused and reported as a font problem, also when the file is inside the allowed roots, and no file
    ///     is written.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HostInputs_ThemeAssetOutsideItsFolder_IsRefused()
    {
        // Arrange: a font inside the roots and a font beside the project; the themes name them through '..'
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/a.md", "# One\n\nabc text\n");
        Write(folder, "docs/p.yaml", "printmark: 1\nfiles: [a.md]\n");
        WriteFont(folder, "docs/inside.otf");
        WriteFont(folder, "outside.otf");
        Write(folder, "themes/up.yaml", "printmark-theme: 1\nfonts:\n  Brand: {regular: ../docs/inside.otf}\nstyles:\n  body: {font: Brand}\n");
        Write(folder, "themes/sibling.yaml", "printmark-theme: 1\nfonts:\n  Brand: {regular: ../outside.otf}\nstyles:\n  body: {font: Brand}\n");

        // Act
        var up = Runner.RunInDirectory(out var upOutput, folder.Path, "dotnet", _dllPath, "--project", "docs/p.yaml", "--allow-root", "docs", "--theme", "themes/up.yaml", "-o", "out/up.pdf");
        var sibling = Runner.RunInDirectory(out var siblingOutput, folder.Path, "dotnet", _dllPath, "--project", "docs/p.yaml", "--allow-root", "docs", "--theme", "themes/sibling.yaml", "-o", "out/sibling.pdf");

        // Assert: both are font problems that say why, and nothing was written
        Assert.Equal(1, up);
        Assert.Equal(1, sibling);
        Assert.Contains("PM0018", upOutput, StringComparison.Ordinal);
        Assert.Contains("outside the folder of the theme", upOutput, StringComparison.Ordinal);
        Assert.Contains("PM0018", siblingOutput, StringComparison.Ordinal);
        Assert.Contains("outside the folder of the theme", siblingOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "up.pdf")));
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "sibling.pdf")));
    }

    /// <summary>
    ///     Test that a theme that extends another theme reads the assets of each file from the folder of that file: the
    ///     parent and the child each name a font beside them, and both are embedded.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HostInputs_ThemeExtendsChain_EachThemeReadsItsOwnFolder()
    {
        // Arrange: a base theme and a child in different folders, each with its own font, outside the roots
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/a.md", "# One\n\nabc text\n");
        Write(folder, "docs/p.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(folder, "themes/base/base.yaml", "printmark-theme: 1\nfonts:\n  Base: {regular: base.otf}\nstyles:\n  body: {font: Base}\n");
        WriteFont(folder, "themes/base/base.otf");
        Write(folder, "themes/child/child.yaml", "printmark-theme: 1\nextends: ../base/base.yaml\nfonts:\n  Child: {regular: child.otf}\nstyles:\n  h1: {font: Child}\n");
        WriteFont(folder, "themes/child/child.otf");

        // Act
        var exit = Runner.RunInDirectory(
            out var output, folder.Path, "dotnet", _dllPath, "--project", "docs/p.yaml", "--allow-root", "docs", "--theme", "themes/child/child.yaml", "-o", "out/x.pdf");

        // Assert: both fonts were found, each beside the theme that names it
        Assert.Equal(0, exit);
        Assert.DoesNotContain("Error", output, StringComparison.Ordinal);
        Assert.Equal(2, CustomFontCount(Path.Join(folder.Path, "out", "x.pdf")));
    }

    /// <summary>
    ///     Test that the content of a document stays confined when the theme is a host input: a picture and a Markdown file
    ///     outside the roots are refused, also a picture inside the folder of the theme, and the theme itself is read.
    /// </summary>
    [Fact]
    public void PrintMarkTool_HostInputs_ContentOutsideTheRootsOrInTheThemeFolder_IsStillRefused()
    {
        // Arrange: a document that names a picture outside the roots, a picture in the folder of the theme (which the
        // theme draws as a layer), and a project that names a Markdown file outside the roots
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/a.md", "# One\n\n![outside](../secret/pic.png)\n\n![theme](../themes/logo.png)\n");
        Write(folder, "docs/p.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(folder, "docs/q.yaml", "printmark: 1\nfiles: [../secret/b.md]\n");
        Write(folder, "docs/c.yaml", "printmark: 1\nfiles: [c.md]\n");
        Write(folder, "docs/c.md", "# One\n");
        Write(folder, "secret/b.md", "# Secret\n");
        Directory.CreateDirectory(Path.Join(folder.Path, "secret"));
        File.WriteAllBytes(Path.Join(folder.Path, "secret", "pic.png"), OnePixelPng);
        Directory.CreateDirectory(Path.Join(folder.Path, "themes"));
        File.WriteAllBytes(Path.Join(folder.Path, "themes", "logo.png"), OnePixelPng);
        Write(folder, "themes/t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");

        // Act
        var pictures = Runner.RunInDirectory(
            out var picturesOutput, folder.Path, "dotnet", _dllPath, "--project", "docs/p.yaml", "--allow-root", "docs", "--theme", "themes/t.yaml", "-o", "out/pictures.pdf");
        var markdown = Runner.RunInDirectory(
            out var markdownOutput, folder.Path, "dotnet", _dllPath, "--project", "docs/q.yaml", "--allow-root", "docs", "--theme", "themes/t.yaml", "-o", "out/markdown.pdf");
        var control = Runner.RunInDirectory(
            out _, folder.Path, "dotnet", _dllPath, "--project", "docs/c.yaml", "--allow-root", "docs", "--theme", "themes/t.yaml", "-o", "out/control.pdf");

        // Assert: the layer of the theme is drawn (as many image objects as for a document without pictures), the two
        // pictures of the document are refused with a warning each, and the Markdown file outside the roots is an error
        // that writes nothing
        Assert.Equal(0, pictures);
        Assert.Equal(2, Regex.Matches(picturesOutput, "PM0024", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(0, control);
        Assert.Contains("/Subtype /Image", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Join(folder.Path, "out", "pictures.pdf"))), StringComparison.Ordinal);
        Assert.Equal(
            Regex.Matches(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Join(folder.Path, "out", "control.pdf"))), @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)).Count,
            Regex.Matches(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Join(folder.Path, "out", "pictures.pdf"))), @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(1, markdown);
        Assert.Contains("b.md", markdownOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "markdown.pdf")));
    }

    /// <summary>
    ///     Test that <c>--file-access block</c> still blocks the links of the content but not the host inputs: a theme and
    ///     an output reached through a linked folder are used, and a Markdown file reached through it is refused.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessBlock_HostThemeAndOutputThroughLink_AreUsedWhileContentLinkIsBlocked()
    {
        // Arrange: a linked folder with a theme in it, a real folder for the output, and a Markdown file behind a link
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/a.md", "# One\n\ntext\n");
        Write(folder, "real-themes/t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n");
        Write(folder, "real-out/keep.txt", "x");
        Write(folder, "real-docs/b.md", "# Two\n");
        var themes = LinkGate.Create(folder, LinkGate.FolderKind, "themes", "real-themes");
        var output = LinkGate.Create(folder, LinkGate.FolderKind, "out", "real-out");
        var linkedDocs = LinkGate.Create(folder, LinkGate.FolderKind, "docs/linked", "real-docs");
        var block = new[] { "--file-access", "block", "--allow-root", Path.Join(folder.Path, "docs") };

        // Act: the host inputs go through links, the content does not
        var host = Runner.RunInDirectory(out var hostOutput, folder.Path, "dotnet", [_dllPath, "docs/a.md", "-o", Path.Join(output, "x.pdf"), "--theme", Path.Join(themes, "t.yaml"), .. block]);
        var content = Runner.RunInDirectory(out var contentOutput, folder.Path, "dotnet", [_dllPath, Path.Join(linkedDocs, "b.md"), "-o", "content.pdf", .. block]);

        // Assert
        Assert.Equal(0, host);
        Assert.DoesNotContain("Error", hostOutput, StringComparison.Ordinal);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "real-out", "x.pdf"))))
        {
            Assert.Equal(595.28, document.Pages[0].MediaBox.Width, 0.01);
        }

        Assert.Equal(1, content);
        Assert.Contains("Error:", contentOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "content.pdf")));
    }

    /// <summary>
    ///     Test, with the tool as a process, that a document with footnotes (a definition, an inline note, and a note in a
    ///     table cell) compiles strictly at PDF/A level a3a without a report, with the notes in the file, and that a footnote
    ///     that cannot be placed (a definition that no reference uses) is the PM0005 warning, which does not fail a build.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Footnotes_Strict_PlacesNotesAndReportsUnusedDefinition()
    {
        // Arrange: a document with notes, and one with an unused definition
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "notes.md", "# Report\n\nThe claim.[^c] And an inline note.^[In the text.]\n\n| A | B |\n|---|---|\n| x | y[^t] |\n\n[^c]: The proof.\n[^t]: In a cell.\n");
        Write(folder, "unused.md", "# Report\n\nText.\n\n[^u]: Nobody refers to me.\n");

        // Act
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "notes.md", "-o", "notes.pdf", "--strict", "--pdfa", "a3a");
        var unused = Runner.RunSeparately(out _, out var unusedError, folder.Path, "dotnet", _dllPath, "unused.md", "-o", "unused.pdf");

        // Assert: the strict build succeeds with the notes under the text, and the unused definition is a warning
        Assert.Equal(0, strict);
        Assert.DoesNotContain("PM0005", strictError, StringComparison.Ordinal);
        var text = PdfFile.AllText(PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "notes.pdf"))));
        Assert.Contains("The proof.", text, StringComparison.Ordinal);
        Assert.Contains("In the text.", text, StringComparison.Ordinal);
        Assert.Contains("In a cell.", text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("The claim.", StringComparison.Ordinal) < text.IndexOf("The proof.", StringComparison.Ordinal));
        Assert.Equal(0, unused);
        Assert.Contains("Warning: unused.md:5: PM0005", unusedError, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of issue 60 (--file-access within --allow-root docs --strict), that
    ///     every signing line of a stacked signatory row starts with the group of its signer (Author, Approver), that the build
    ///     is clean and reproducible, and that a row with a field nothing defines is PM0015 information, and a warning that does not
    ///     fail the build with --strict.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_StackedSignatoryGroupField_StartsEveryLineAndReportsUnknownField()
    {
        // Arrange: the project and the theme of the issue, and a theme with the misspelled field of the issue
        const string signatories = "signatories: {layout: stacked, groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}], rows: [";
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: Ada Quill, role: Lead Engineer, company: Quill Ltd}]\n"
            + "  approver: [{name: Sam Reed, role: Program Manager, company: Quill Ltd}, {name: Pat Nair, role: Quality Manager, company: Quill Ltd}]\n"
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        Write(folder, "docs/body.md", "# Release\n\nThe signers approve this release.\n");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\n" + signatories + "\"{group}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}{?, {role}}{?, {company}}\"]}\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\n" + signatories + "\"{group.heading}  {signature-line:200pt}  Date {date-line:80pt}\"]}\n");
        var failing = Runner.RunSeparately(out _, out var failingError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "bad.pdf");
        var lenient = Runner.RunSeparately(out var lenientOutput, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "-o", "warn.pdf");

        // Assert: success without a report, identical rebuilds, and the group at the start of each of the three signing lines
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM0015", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        using var document = PdfDocument.Open(bytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Equal(3, Regex.Matches(text, "Date", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(1, CountLabelBeforeSigningLine(text, "Author"));
        Assert.Equal(2, CountLabelBeforeSigningLine(text, "Approver"));

        // Assert: the unknown field is information, and a warning with --strict that does not fail the build (never an error)
        Assert.Equal(0, failing);
        Assert.Contains("Warning:", failingError, StringComparison.Ordinal);
        Assert.Contains("PM0015", failingError, StringComparison.Ordinal);
        Assert.DoesNotContain("Error:", failingError, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "bad.pdf")));
        Assert.Equal(0, lenient);
        Assert.Contains("Info:", lenientOutput, StringComparison.Ordinal);
        Assert.Contains("PM0015", lenientOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process (issues 96, 97, and 103), that every PM0015 line has the form
    ///     <c>Severity: file:line: PM0015:</c> that a tool can parse: for a field that is set in no file the front matter of
    ///     the document (and not the shared <c>metadata</c> key of the project), with the theme file and line of the template
    ///     in the message, for a header cell and for the empty text of a
    ///     signatory group; that it is information normally and a warning with --strict, never an error; and that the strict
    ///     build exits with 0 and writes the file. For plain sources the file is the front matter of the first source.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_MissingFieldReports_AreParsableWithTheMetadataFileAndLine()
    {
        // Arrange: a header that reads {docnumber} and a group whose empty text reads {reason}, neither in the metadata
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: T\n  approver: []\nparts: [{id: body, files: [a.md]}, {id: sign, kind: signatories}]\n");
        Write(folder, "docs/a.md", "---\ntitle: Plain\n---\n\n# Hi\n\ntext\n");
        Write(
            folder,
            "docs/t.theme.yaml",
            "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      all: {left: \"Doc {docnumber}\"}\n"
            + "signatories:\n  layout: stacked\n  groups: [{id: approvers, key: approver, heading: Approver, empty: \"N/A: {reason}\"}]\n  rows: [\"{name}\"]\n");

        // Act
        var lenient = Runner.RunSeparately(out var lenientOutput, out var lenientError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "lenient.pdf");
        var strict = Runner.RunSeparately(out var strictOutput, out var strictError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--strict", "-o", "strict.pdf");
        var plain = Runner.RunSeparately(out var plainOutput, out _, folder.Path, "dotnet", _dllPath, "docs/a.md", "--theme", "docs/t.theme.yaml", "-o", "plain.pdf");

        // Assert: both builds succeed and write the file
        Assert.Equal([0, 0, 0], [lenient, strict, plain]);
        Assert.True(File.Exists(Path.Join(folder.Path, "strict.pdf")));
        Assert.DoesNotContain("Error:", lenientOutput + lenientError + strictOutput + strictError, StringComparison.Ordinal);

        // Assert: the form of each report, its place, and its level
        static List<Match> Reports(string text) =>
            Regex.Matches(text, @"^(?<severity>Info|Warning|Error): (?<file>.+?):(?<line>\d+): PM0015: (?<message>.*)$", RegexOptions.Multiline, TimeSpan.FromSeconds(5)).Cast<Match>().ToList();
        var lenientReports = Reports(lenientOutput + lenientError);
        var strictReports = Reports(strictOutput + strictError);
        Assert.Equal(2, lenientReports.Count);
        Assert.Equal(2, strictReports.Count);
        Assert.All(lenientReports, report => Assert.Equal("Info", report.Groups["severity"].Value));
        Assert.All(strictReports, report => Assert.Equal("Warning", report.Groups["severity"].Value));
        foreach (var report in lenientReports.Concat(strictReports))
        {
            // Both fields are set in no file, so they are at the metadata of the document itself (the front matter of a.md), not at the shared 'metadata' key of the project (line 3)
            Assert.EndsWith("docs/a.md", report.Groups["file"].Value, StringComparison.Ordinal);
            Assert.Equal("2", report.Groups["line"].Value);
        }

        // Assert: the message names the theme file and line of the template that reads the field
        Assert.Contains(lenientReports, report => report.Groups["message"].Value.Contains("{docnumber}", StringComparison.Ordinal) && report.Groups["message"].Value.Contains("t.theme.yaml:5", StringComparison.Ordinal));
        Assert.Contains(lenientReports, report => report.Groups["message"].Value.Contains("{reason}", StringComparison.Ordinal) && report.Groups["message"].Value.Contains("t.theme.yaml:8", StringComparison.Ordinal));

        // Assert: plain sources name the front matter of the first file, at the line of its first key
        var plainReport = Assert.Single(Reports(plainOutput), report => report.Groups["message"].Value.Contains("{docnumber}", StringComparison.Ordinal));
        Assert.Equal("Info", plainReport.Groups["severity"].Value);
        Assert.EndsWith("docs/a.md", plainReport.Groups["file"].Value, StringComparison.Ordinal);
        Assert.Equal("2", plainReport.Groups["line"].Value);
    }

    /// <summary>
    ///     Test, with the tool as a process, that a missing field of a signatory row (<c>rows</c> and <c>empty-rows</c>) is
    ///     reported as <c>Severity: file:line: PM0015:</c> at the file and line of the nearest key of the field that exists
    ///     (<c>author.0</c> for <c>{author.0.email}</c>, the empty <c>approver</c> list for <c>{approver.0.email}</c>), as
    ///     every other missing field is, and not at the <c>metadata</c> key of the project; and that a missing theme constant
    ///     is reported at the theme file and line of the template that reads it.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_SignatoryRowFieldReports_NameTheNearestKeyThatExists()
    {
        // Arrange: author.0 is written at line 6 and the empty approver list at line 7; no key has an email
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: T\n  author:\n    - name: Ann\n  approver: []\nparts: [{id: body, files: [a.md]}, {id: sign, kind: signatories}]\n");
        Write(folder, "docs/a.md", "# Hi\n\ntext\n");
        Write(
            folder,
            "docs/t.theme.yaml",
            "printmark-theme: 1\nsignatories:\n  layout: stacked\n  groups: [{id: a, key: author, heading: Author}, {id: b, key: approver, heading: Approver}]\n"
            + "  rows: [\"{name} {author.0.email} {theme.ghost}\"]\n  empty-rows: [\"{group} {approver.0.email}\"]\n");

        // Act
        var exit = Runner.RunSeparately(out var output, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "out.pdf");

        // Assert: each report has the parsable form and names the place of its nearest key (or the theme template)
        Assert.Equal(0, exit);
        var reports = Regex.Matches(output + error, @"^(?<severity>Info|Warning|Error): (?<file>.+?):(?<line>\d+): PM0015: (?<message>.*)$", RegexOptions.Multiline, TimeSpan.FromSeconds(5)).Cast<Match>().ToList();
        Assert.Equal(3, reports.Count);
        var email = Assert.Single(reports, report => report.Groups["message"].Value.Contains("{author.0.email}", StringComparison.Ordinal));
        Assert.EndsWith("docs/printmark.yaml", email.Groups["file"].Value, StringComparison.Ordinal);
        Assert.Equal("6", email.Groups["line"].Value);
        var empty = Assert.Single(reports, report => report.Groups["message"].Value.Contains("{approver.0.email}", StringComparison.Ordinal));
        Assert.EndsWith("docs/printmark.yaml", empty.Groups["file"].Value, StringComparison.Ordinal);
        Assert.Equal("7", empty.Groups["line"].Value);
        var ghost = Assert.Single(reports, report => report.Groups["message"].Value.Contains("{theme.ghost}", StringComparison.Ordinal));
        Assert.EndsWith("t.theme.yaml", ghost.Groups["file"].Value, StringComparison.Ordinal);
        Assert.Equal("5", ghost.Groups["line"].Value);
    }

    /// <summary>
    ///     Test, with the tool as a process, that a malformed template that is only a closing brace (PM0016) names the theme
    ///     file and line that wrote it, as a template with an opening brace does, and not the name of the surface.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_TemplateWithOnlyAClosingBrace_NamesTheThemeFileAndLine()
    {
        // Arrange: a header cell that is a lone closing brace, written at line 5 of the theme
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\ntheme: [t.theme.yaml]\nmetadata:\n  title: T\nfiles: [a.md]\n");
        Write(folder, "docs/a.md", "# Hi\n\ntext\n");
        Write(folder, "docs/t.theme.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      all: {left: \"}\"}\n");

        // Act
        _ = Runner.RunSeparately(out var output, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "-o", "out.pdf");

        // Assert
        var report = Regex.Match(output + error, @"^(?<severity>Info|Warning|Error): (?<file>.+?):(?<line>\d+): PM0016: ", RegexOptions.Multiline, TimeSpan.FromSeconds(5));
        Assert.True(report.Success, output + error);
        Assert.EndsWith("t.theme.yaml", report.Groups["file"].Value, StringComparison.Ordinal);
        Assert.Equal("5", report.Groups["line"].Value);
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of issue 64 (--file-access within --allow-root docs --strict), that
    ///     a theme that turns the group headings off builds strict clean with the label of each group in its rows only
    ///     (Author once, Approver for each approver), that two runs give the same bytes, and that a heading switch that is not
    ///     a boolean fails the build with PM0012.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_HiddenGroupHeadings_ExitsZeroInStrictModeAndPrintsRowLabelOnce()
    {
        // Arrange: the project and the theme of the issue, with the headings off
        const string groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}], rows: [\"{group}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}{?, {role}}{?, {company}}\"]";
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: Jane Doe, role: Lead Engineer, company: ACME}]\n"
            + "  approver: [{name: John Smith, role: Program Manager, company: ACME}, {name: Mary Major, role: Quality Manager, company: ACME}]\n"
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        Write(folder, "docs/body.md", "# Release\n\nThe signers approve this release.\n");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, group-headings: false, " + groups + "}\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, group-headings: sometimes, " + groups + "}\n");
        var failing = Runner.RunSeparately(out _, out var failingError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "bad.pdf");

        // Assert: success without a report and identical rebuilds
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM00", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));

        // Assert: the label is in the rows only
        using var document = PdfDocument.Open(bytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Single(Regex.Matches(text, "Author", RegexOptions.None, TimeSpan.FromSeconds(5)));
        Assert.Equal(2, Regex.Matches(text, "Approver", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(1, CountLabelBeforeSigningLine(text, "Author"));

        // Assert: a value that is not a boolean is an error with the code of the theme keys
        Assert.NotEqual(0, failing);
        Assert.Contains("PM0012", failingError, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of issue 65 (--file-access within --allow-root docs --strict), that
    ///     the theme of the issue with a width on the group label and a gap on the name row builds strict clean (PM0015 does
    ///     not fire for <c>{group:60pt}</c>), prints every signer once and gives the same bytes in two runs, and that a
    ///     malformed width fails a strict build with PM0016 and only warns without --strict, printing every signer.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_StackedRowWidths_AlignLinesAndFailStrictOnBadWidth()
    {
        // Arrange: the project of issue 64 and the theme of issue 65 with the name row under the signing line
        const string groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]";
        const string good = "rows: [\"{group:60pt}{signature-line:200pt}  Date {date-line:80pt}\", \"{gap:60pt}{name}{?, {role}}{?, {company}}\"]";
        const string bad = "rows: [\"{group:60xx}{signature-line:200pt}  Date {date-line:80pt}\", \"{gap:60pt}{name}{?, {role}}{?, {company}}\"]";
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: Jane Doe, role: Lead Engineer, company: ACME}]\n"
            + "  approver: [{name: John Smith, role: Program Manager, company: ACME}, {name: Mary Major, role: Quality Manager, company: ACME}]\n"
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        Write(folder, "docs/body.md", "# Release\n\nThe signers approve this release.\n");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, " + groups + ", " + good + "}\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, " + groups + ", " + bad + "}\n");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "strict.pdf");
        var lenient = Runner.RunSeparately(out _, out var lenientError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "-o", "lenient.pdf");

        // Assert: success without a report, identical rebuilds, and every signer once
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM00", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        using var document = PdfDocument.Open(bytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains("Jane Doe, Lead Engineer, ACME", text, StringComparison.Ordinal);
        Assert.Contains("John Smith, Program Manager, ACME", text, StringComparison.Ordinal);
        Assert.Contains("Mary Major, Quality Manager, ACME", text, StringComparison.Ordinal);

        // Assert: a malformed width is an error with --strict and a warning without it, and the build still prints the signers
        Assert.NotEqual(0, strict);
        Assert.Contains("PM0016", strictError, StringComparison.Ordinal);
        Assert.Equal(0, lenient);
        Assert.Contains("Warning:", lenientError, StringComparison.Ordinal);
        Assert.Contains("PM0016", lenientError, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0015", lenientError, StringComparison.Ordinal);
        using var lenientDocument = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "lenient.pdf")));
        Assert.Contains("Mary Major", PdfFile.AllText(lenientDocument), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of issue 84 (--file-access within --allow-root docs --strict), that
    ///     the theme of the issue with <c>{group:80pt:right}</c> builds strict clean and gives the same bytes in two runs, and
    ///     that an unknown alignment word fails a strict build with PM0016 and only warns without --strict, printing every
    ///     signer.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_StackedRowAlign_ExitsZeroAndFailsStrictOnBadWord()
    {
        // Arrange
        const string groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]";
        const string good = "rows: [\"{group:80pt:right}{signature-line:200pt}\"]";
        const string bad = "rows: [\"{group:80pt:middle}{signature-line:200pt}\"]";
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: A. Writer}]\n  approver: [{name: B. Boss}]\n"
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        Write(folder, "docs/body.md", "# Release\n\nThe signers approve this release.\n");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, group-headings: false, " + groups + ", " + good + "}\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");
        Write(folder, "docs/sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, group-headings: false, " + groups + ", " + bad + "}\n");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "strict.pdf");
        var lenient = Runner.RunSeparately(out _, out var lenientError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "-o", "lenient.pdf");

        // Assert: success without a report, identical rebuilds, and both labels
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM00", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        using var document = PdfDocument.Open(bytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains("Author", text, StringComparison.Ordinal);
        Assert.Contains("Approver", text, StringComparison.Ordinal);

        // Assert: an unknown word is an error with --strict and a warning without it, and the build still prints the labels
        Assert.NotEqual(0, strict);
        Assert.Contains("PM0016", strictError, StringComparison.Ordinal);
        Assert.Equal(0, lenient);
        Assert.Contains("Warning:", lenientError, StringComparison.Ordinal);
        Assert.Contains("PM0016", lenientError, StringComparison.Ordinal);
        using var lenientDocument = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "lenient.pdf")));
        Assert.Contains("Approver", PdfFile.AllText(lenientDocument), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of issue 61 (--file-access within --allow-root docs --strict), that
    ///     the approvals box of a cover with an author and twelve approvers ends at its bottom, stops below the title, and
    ///     continues on a further page with all thirteen names once and in order, that two runs give the same bytes, and that
    ///     layers that are placed against each other in a circle fail the build with PM0012 and the line of the theme.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_SignatoriesLayerBottomAnchored_FitsContinuesAndRefusesACircle()
    {
        // Arrange: the project and the theme of the issue, with the box stopped by the title and a Date line above it
        const string layers = "      - {id: title, kind: text, box: {left: 72, right: 72, top: 150, height: 60}, align: center, text: [\"{title}\"]}\n";
        const string approvals = "      - {id: approvals, kind: signatories, box: {left: 1.25in, right: 1.25in, top: {below: title, gap: 12pt}, bottom: 66, height: auto}, title: \"Approvals:\", border: {color: \"#333333\", width: 0.75}}\n";
        const string date = "      - {id: date, kind: text, box: {left: 1.25in, right: 1.25in, bottom: {above: approvals, gap: 6pt}}, text: [\"Date of approval\"]}\n";
        const string head = "printmark-theme: 1\nname: cover-test\npage-templates:\n  default: {footer: {all: {center: \"Footer: page {page} of {pages}\"}}}\n  cover:\n    inherits: default\n    footer: inherit\n    layers:\n";
        const string tail = "defaults: {parts: {cover: cover}}\nsignatories: {layout: stacked}\n";
        var names = new[] { "Ada Quill" }.Concat(Enumerable.Range(1, 12).Select(i => $"Approver {i:00}")).ToList();
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [cover.theme.yaml]\nmetadata:\n  title: Demo Cover Title\n  author: [Ada Quill]\n  approver:\n" + string.Concat(names.Skip(1).Select(name => $"    - {name}\n"))
            + "parts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [body.md], start: next}\n");
        Write(folder, "docs/body.md", "# Body\n\nText.\n");
        Write(folder, "docs/cover.theme.yaml", head + layers + approvals + date + tail);

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");
        Write(
            folder,
            "docs/cover.theme.yaml",
            head + layers + "      - {id: a, kind: text, text: [A], box: {left: 72, right: 72, bottom: {above: b}}}\n      - {id: b, kind: text, text: [B], box: {left: 72, right: 72, top: {below: a}}}\n" + tail);
        var circle = Runner.RunSeparately(out _, out var circleError, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "circle.pdf");

        // Assert: success without a report, identical rebuilds, a continuation page, and every name once in order
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM00", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));
        using var document = PdfDocument.Open(bytes);
        Assert.True(document.PageCount >= 3);
        var text = PdfFile.AllText(document);
        Assert.All(names, name => Assert.Single(Regex.Matches(text, Regex.Escape(name) + @"(?!\d)", RegexOptions.None, TimeSpan.FromSeconds(5))));
        var order = names.Select(name => text.IndexOf(name, StringComparison.Ordinal)).ToList();
        Assert.Equal(order.Order(), order);

        // Assert: the circle fails the strict build with PM0012, naming the layers and the file and line
        Assert.NotEqual(0, circle);
        Assert.Contains("PM0012", circleError, StringComparison.Ordinal);
        Assert.Contains("a -> b -> a", circleError, StringComparison.Ordinal);
        Assert.Contains("cover.theme.yaml:", circleError, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test, with the tool as a process and the command of issue 66 (--file-access within --allow-root docs --strict), that
    ///     the cover of the issue with one author and 40 approvers builds strict clean, that every page that continues the
    ///     approvals box (the second and the third page of the issue, and any further one) starts with "Approvals: (continued)"
    ///     while the body page does not, that every approver is printed once and in order, and that two runs give the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_CoverApprovalsRollover_RepeatsContinuationTitleOnEveryPage()
    {
        // Arrange: the project and the theme of the issue
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(
            folder,
            "docs/printmark.yaml",
            "printmark: 1\ntheme: [cover.theme.yaml]\nmetadata:\n  title: Demo Cover Title\n  author: [Jane Doe]\n  approver: ["
            + string.Join(", ", Enumerable.Range(1, 40).Select(i => $"Approver {i:00}"))
            + "]\nparts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [body.md], start: next}\n");
        Write(folder, "docs/body.md", "# Body\n\nText.\n");
        Write(
            folder,
            "docs/cover.theme.yaml",
            "printmark-theme: 1\nname: cover-test\npage-templates:\n  cover:\n    layers:\n"
            + "      - {id: title, kind: text, box: {left: 72, right: 72, top: 150, height: 60}, align: center, text: [\"{title}\"]}\n"
            + "      - {id: approvals, kind: signatories, box: {left: 1.25in, right: 1.25in, top: 230, bottom: 66, height: auto}, title: \"Approvals:\", border: {color: \"#333333\", width: 0.75}}\n"
            + "defaults: {parts: {cover: cover}}\nsignatories: {layout: stacked, rows: [\"{name}  {signature-line:200pt}\"]}\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success without a report and identical rebuilds
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM00", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));

        // Assert: the cover, the continuation pages that each start with the title, and the body page without it
        using var document = PdfDocument.Open(bytes);
        string PageText(int index) => Regex.Replace(PdfTextExtractor.Extract(document.Pages[index], null, TestContext.Current.CancellationToken).Text, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5)).Trim();
        Assert.True(document.PageCount >= 4, $"{document.PageCount} pages");
        for (var page = 1; page < document.PageCount - 1; page++)
        {
            Assert.StartsWith("Approvals: (continued)", PageText(page), StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Approvals", PageText(document.PageCount - 1), StringComparison.Ordinal);
        Assert.DoesNotContain("(continued)", PageText(0), StringComparison.Ordinal);

        // Assert: every approver once and in order
        var text = PdfFile.AllText(document);
        var order = Enumerable.Range(1, 40).Select(i => Regex.Match(text, $@"Approver {i:00}(?!\d)", RegexOptions.None, TimeSpan.FromSeconds(5))).ToList();
        Assert.All(order, match => Assert.True(match.Success));
        Assert.Equal(40, Regex.Matches(text, @"Approver \d\d", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.Equal(order.Select(match => match.Index).Order(), order.Select(match => match.Index));
    }

    /// <summary>
    ///     Test, with the tool as a process, that the <c>controlled-form</c> sample of the repository (the house look of a
    ///     controlled document: "1." chapter numbers, centered titles of the generated parts, centered table headers, and
    ///     right-aligned signing labels) compiles with <c>--strict</c> and exit code 0 with nothing reported, prints the
    ///     number with its suffix, and gives the same bytes on a second build.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ControlledFormSample_Strict_ExitsZeroAndIsReproducible()
    {
        // Arrange: the samples folder of the checkout, found above the test output folder
        var samples = FindSamples();
        using var folder = ScratchDirectory.Create("printmark_test_");
        var project = Path.Join(samples, "controlled-form", "printmark.yaml");

        // Act
        var first = Runner.RunSeparately(out var output, out var error, folder.Path, "dotnet", _dllPath, "--project", project, "--strict", "--output", Path.Join(folder.Path, "one.pdf"));
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "--project", project, "--strict", "--output", Path.Join(folder.Path, "two.pdf"));

        // Assert: success without a report, six pages, and identical rebuilds
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("PM00", error, StringComparison.Ordinal);
        Assert.Contains("(6 pages)", output, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "one.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "two.pdf")));

        // Assert: the numbers of the chapters have the suffix in the text and in the outline
        using var document = PdfDocument.Open(bytes);
        var text = Regex.Replace(PdfFile.AllText(document), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains("1. Purpose", text, StringComparison.Ordinal);
        Assert.Contains("1.1 Scope", text, StringComparison.Ordinal);
        Assert.Contains("1.1.1 What counts as a change", text, StringComparison.Ordinal);
        Assert.Contains("1. Purpose", document.Outline.Descendants().Select(item => item.Title));
    }

    /// <summary>
    ///     Test, with the tool as a process and the layout of issue 75, that <c>--allow-root</c> accepts one file: without
    ///     it a document set that includes the README outside its content folder is refused (PM0012), with
    ///     <c>--allow-root README.md</c> it compiles, and nothing else of the repository root is readable, so a second
    ///     input of the same folder is still refused.
    /// </summary>
    [Fact]
    public void PrintMarkTool_AllowRootFile_OneIncludedFileOutsideTheContentFolder_IsAllowedWithoutOpeningItsFolder()
    {
        // Arrange: the layout of the issue, and a second file beside the README that must stay closed
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "README.md", "# Readme\n\nRepository readme.\n");
        Write(folder, "NOTES.md", "# Notes\n\nPrivate notes.\n");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
        Write(folder, "docs/overview/intro.md", "# Intro\n\nIntroduction.\n");
        Write(folder, "docs/overview/definition.yaml", "input-files:\n  - intro.md\n  - ../../README.md\nx-printmark: {project: ../printmark.yaml, base: defaults-file}\n");
        Write(folder, "docs/overview/both.yaml", "input-files:\n  - intro.md\n  - ../../README.md\n  - ../../NOTES.md\nx-printmark: {project: ../printmark.yaml, base: defaults-file}\n");

        // Act
        var folderOnly = Runner.RunSeparately(out _, out var folderOnlyError, folder.Path, "dotnet", _dllPath, "docs/overview/definition.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "refused.pdf");
        var withFile = Runner.RunSeparately(out _, out var withFileError, folder.Path, "dotnet", _dllPath, "docs/overview/definition.yaml", "--file-access", "within", "--allow-root", "docs", "--allow-root", "README.md", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out var secondError, folder.Path, "dotnet", _dllPath, "docs/overview/both.yaml", "--allow-root", "docs", "--allow-root", "README.md", "-o", "second.pdf");

        // Assert: the folder alone refuses the README, the file root allows it, and the file beside it stays refused
        Assert.Equal(1, folderOnly);
        Assert.Contains("PM0012", folderOnlyError, StringComparison.Ordinal);
        Assert.Contains("README.md", folderOnlyError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "refused.pdf")));
        Assert.Equal(0, withFile);
        Assert.DoesNotContain("Error", withFileError, StringComparison.Ordinal);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"))))
        {
            var text = PdfFile.AllText(document);
            Assert.Contains("Repository readme.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Private notes.", text, StringComparison.Ordinal);
        }

        Assert.Contains("NOTES.md", secondError, StringComparison.Ordinal);
        Assert.Contains("outside the allowed roots", secondError, StringComparison.Ordinal);
        Assert.Equal(1, second);
    }

    /// <summary>
    ///     Test, with the tool as a process, that the folder of the project file is a default root of a contained run: a
    ///     project outside the working folder compiles with <c>--file-access within</c> and no <c>--allow-root</c>, and a file
    ///     outside both the working folder and the project folder is still refused.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_ProjectOutsideTheWorkingFolder_FolderOfTheProjectIsADefaultRoot()
    {
        // Arrange: a working folder, a project folder beside it, and a file in a third folder that the project names
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "work/placeholder.txt", "x");
        Write(folder, "book/printmark.yaml", "printmark: 1\nfiles: [intro.md]\n");
        Write(folder, "book/intro.md", "# Intro\n\nInside the project folder.\n");
        Write(folder, "book/refused.yaml", "printmark: 1\nfiles: [intro.md, ../other/x.md]\n");
        Write(folder, "other/x.md", "# X\n\nOutside every root.\n");
        var work = Path.Join(folder.Path, "work");

        // Act
        var inside = Runner.RunSeparately(out _, out var insideError, work, "dotnet", _dllPath, "../book/printmark.yaml", "--file-access", "within", "--strict", "-o", "out.pdf");
        var outside = Runner.RunSeparately(out _, out var outsideError, work, "dotnet", _dllPath, "../book/refused.yaml", "--file-access", "within", "-o", "refused.pdf");

        // Assert
        Assert.Equal(0, inside);
        Assert.DoesNotContain("Error", insideError, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(work, "out.pdf")));
        Assert.Equal(1, outside);
        Assert.Contains("x.md", outsideError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(work, "refused.pdf")));
    }

    /// <summary>
    ///     Finds the samples folder of the repository by walking up from the test output folder.
    /// </summary>
    /// <returns>The path of the samples folder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no samples folder is found above the test output folder.</exception>
    private static string FindSamples()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Join(folder.FullName, "samples");
            if (File.Exists(Path.Join(candidate, "README.md")))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"The samples folder of the repository was not found above '{AppContext.BaseDirectory}'.");
    }
}
