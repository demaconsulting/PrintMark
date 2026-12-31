using System.Security.Cryptography;
using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Compiler unit's theme input: the <see cref="ThemeSource"/> record, and the
///     <see cref="CompileOptions.Themes"/> and <see cref="ProjectOverrides.Themes"/> lists that carry it into a
///     compilation of Markdown sources.
/// </summary>
public class PrintMarkCompilerThemeTests
{
    /// <summary>
    ///     A theme that sets the paper size of the default page template to A4.
    /// </summary>
    private const string A4Theme = "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n";

    /// <summary>
    ///     The width of an A4 page in points.
    /// </summary>
    private const double A4Width = 595.28;

    /// <summary>
    ///     The width of a US Letter page in points.
    /// </summary>
    private const double LetterWidth = 612;

    /// <summary>
    ///     A theme that draws the image <c>logo.png</c> on every page.
    /// </summary>
    private const string LogoTheme = "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n";

    /// <summary>
    ///     A theme that defines the custom family <c>body</c> from <c>Body-Regular.ttf</c> and uses it for body text.
    /// </summary>
    private const string FontTheme = "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.ttf}}\nstyles: {body: {font: body}}\n";

    /// <summary>
    ///     A stream whose capabilities and failures are chosen by the test.
    /// </summary>
    private sealed class TestStream(bool canRead, bool failOnRead) : Stream
    {
        public override bool CanRead => canRead;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
            // Nothing is buffered
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            failOnRead ? throw new IOException("The test stream failed.") : 0;

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            // The bytes are not needed
        }
    }

    /// <summary>
    ///     Writes a text file below a scratch folder, creating the folders.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path below it.</param>
    /// <param name="text">The text.</param>
    private static void WriteText(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Writes the bundled Liberation Serif font as a custom font file, so that text drawn with it is recognizable.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path below it.</param>
    private static void WriteSerifFont(ScratchDirectory scratch, string relative)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes());
    }

    /// <summary>
    ///     Writes a small PNG picture.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path below it.</param>
    private static void WritePng(ScratchDirectory scratch, string relative)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, TestImages.Png(8, 8));
    }

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> to bytes.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The readback of the PDF file.</returns>
    private static PdfReadback Compile(string markdown, CompileOptions options, out CompileResult result) =>
        PdfReadback.Open(new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result));

    /// <summary>
    ///     Gets the width of the first page.
    /// </summary>
    /// <param name="pdf">The readback.</param>
    /// <returns>The width in points.</returns>
    private static double WidthOf(PdfReadback pdf) => pdf.Document.Pages[0].MediaBox.Width;

    /// <summary>
    ///     Proves that a theme source whose name is white space is rejected, because the name is the source of every
    ///     diagnostic about the theme and a diagnostic never has a source that is empty or white space.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeSource_WhiteSpaceName_IsRejected()
    {
        // Arrange
        using var stream = new MemoryStream("printmark-theme: 1\n"u8.ToArray());

        // Act / Assert
        Assert.Throws<ArgumentException>(() => new ThemeSource(" ", A4Theme));
        Assert.Throws<ArgumentException>(() => ThemeSource.FromStream("\t", stream));
    }

    /// <summary>
    ///     Proves that a theme source validates its arguments and compares by value, including the base folder.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeSource_Construction_ValidatesAndComparesByValue()
    {
        // Arrange / Act
        var a = new ThemeSource("brand", A4Theme);
        var b = new ThemeSource("brand", A4Theme);
        var empty = new ThemeSource("empty", string.Empty);

        // Assert: value equality, with the base folder part of it, and a default base folder of the scope itself
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, new ThemeSource("other", A4Theme));
        Assert.NotEqual(a, new ThemeSource("brand", "printmark-theme: 1\n"));
        Assert.Equal(string.Empty, a.BaseFolder);
        Assert.Equal("assets", (a with { BaseFolder = "assets" }).BaseFolder);
        Assert.NotEqual(a, a with { BaseFolder = "assets" });
        Assert.Equal(a, a with { BaseFolder = string.Empty });

        // Assert: empty text is allowed (it is reported when applied); the other arguments are validated
        Assert.Equal(string.Empty, empty.Text);
        Assert.Throws<ArgumentNullException>(() => new ThemeSource(null!, "x"));
        Assert.Throws<ArgumentException>(() => new ThemeSource(string.Empty, "x"));
        Assert.Throws<ArgumentNullException>(() => new ThemeSource("x", null!));
        Assert.Throws<ArgumentNullException>(() => a with { BaseFolder = null! });
    }

    /// <summary>
    ///     Proves that a theme is read from a stream as UTF-8, honoring a byte order mark, and that the stream is left
    ///     open and unreadable arguments are rejected.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeSource_FromStream_ReadsUtf8AndLeavesStreamOpen()
    {
        // Arrange: a UTF-8 text with a byte order mark and a non-ASCII character
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("printmark-theme: 1\n# caf\u00E9\n")).ToArray();
        using var stream = new MemoryStream(bytes);

        // Act
        var source = ThemeSource.FromStream("brand", stream);

        // Assert: the mark is not part of the text, the name is kept, the stream is open and at its end
        Assert.Equal("brand", source.Name);
        Assert.Equal("printmark-theme: 1\n# caf\u00E9\n", source.Text);
        Assert.Equal(string.Empty, source.BaseFolder);
        Assert.True(stream.CanRead);
        Assert.Equal(bytes.Length, stream.Position);

        // Assert: bad arguments, and the exception of a failing stream is not changed
        Assert.Throws<ArgumentNullException>(() => ThemeSource.FromStream(null!, stream));
        Assert.Throws<ArgumentException>(() => ThemeSource.FromStream(string.Empty, stream));
        Assert.Throws<ArgumentNullException>(() => ThemeSource.FromStream("x", null!));
        var writeOnly = Assert.Throws<ArgumentException>(() => ThemeSource.FromStream("x", new TestStream(false, false)));
        Assert.Equal("stream", writeOnly.ParamName);
        var failure = Assert.Throws<IOException>(() => ThemeSource.FromStream("x", new TestStream(true, true)));
        Assert.Equal("The test stream failed.", failure.Message);
    }

    /// <summary>
    ///     Proves that a theme is read from a file through the scope, with the folder of the file as the base folder, and
    ///     that the scope's refusals, a missing file, and a malformed path reach the caller as the documented exceptions.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeSource_FromFile_ReadsThroughScopeAndSetsBaseFolder()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/brand/brand.yaml", A4Theme);
        WriteText(scratch, "top.yaml", A4Theme);
        using var scope = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["themes"] });

        // Act
        var nested = ThemeSource.FromFile(scope, "themes/brand/brand.yaml");
        var top = ThemeSource.FromFile(scope, "top.yaml");

        // Assert: the name is the path as given, the text is the file, the base folder is the folder of the file
        Assert.Equal("themes/brand/brand.yaml", nested.Name);
        Assert.Equal(A4Theme, nested.Text);
        Assert.Equal("themes/brand", nested.BaseFolder);
        Assert.Equal(string.Empty, top.BaseFolder);

        // Assert: refusal, a missing file, a malformed path, and bad arguments
        Assert.ThrowsAny<UnauthorizedAccessException>(() => ThemeSource.FromFile(narrow, "top.yaml"));
        Assert.ThrowsAny<FileNotFoundException>(() => ThemeSource.FromFile(scope, "missing.yaml"));
        var malformed = Assert.ThrowsAny<ArgumentException>(() => ThemeSource.FromFile(scope, "bad\0name.yaml"));
        Assert.IsAssignableFrom<PathException>(malformed);
        Assert.False(string.IsNullOrWhiteSpace(malformed.Message));
        Assert.Throws<ArgumentNullException>(() => ThemeSource.FromFile(null!, "top.yaml"));
        Assert.Throws<ArgumentNullException>(() => ThemeSource.FromFile(scope, null!));
        Assert.Throws<ArgumentException>(() => ThemeSource.FromFile(scope, string.Empty));
    }

    /// <summary>
    ///     Proves that a theme file path that is empty or white space is rejected before the scope is asked to read
    ///     anything, with an <see cref="ArgumentException"/> that names the path (not a path error of the scope), as the
    ///     constructor does for a name.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeSource_FromFile_WhiteSpacePath_IsRejectedBeforeReading()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");

        // Act
        var blank = Assert.Throws<ArgumentException>(() => ThemeSource.FromFile(scratch.Scope, "  "));
        var tab = Assert.Throws<ArgumentException>(() => ThemeSource.FromFile(scratch.Scope, "\t\n"));

        // Assert: the exact type, so a PathException from the scope does not count, and the parameter is named
        Assert.Equal("path", blank.ParamName);
        Assert.Equal("path", tab.ParamName);
    }

    /// <summary>
    ///     Proves that an in-memory theme changes the output of a compilation through every overload, with no file scope
    ///     needed for the byte and stream overloads.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSource_ChangesTheOutput()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [new ThemeSource("brand", A4Theme)] });
        MarkdownSource[] sources = [new("doc.md", "# Hello")];
        using var stream = new MemoryStream();

        // Act
        var bytes = compiler.Compile(sources, out var bytesResult);
        compiler.Compile(sources, stream);
        var fileResult = compiler.Compile(sources, scope, "out.pdf");
        using var plain = Compile("# Hello", new CompileOptions(), out _);

        // Assert: the three overloads agree and are A4 where the built-in theme is US Letter
        using var fromBytes = PdfReadback.Open(bytes);
        using var fromStream = PdfReadback.Open(stream.ToArray());
        using var fromFile = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "out.pdf")));
        Assert.Equal(LetterWidth, WidthOf(plain), 0.5);
        Assert.All(new[] { fromBytes, fromStream, fromFile }, pdf => Assert.Equal(A4Width, WidthOf(pdf), 0.5));
        Assert.Empty(bytesResult.Diagnostics);
        Assert.Empty(fileResult.Diagnostics);
        Assert.True(bytesResult.Success);
    }

    /// <summary>
    ///     Proves the order of the layers of a plain compilation: a later theme wins over an earlier one, the keys that a
    ///     later theme does not mention survive, and the page size, justification, and heading numbers of the options win
    ///     over every theme.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSources_LayerInOrderBelowTheScalarOptions()
    {
        // Arrange: the first theme sets A4 and justification, the second sets Letter only
        var first = new ThemeSource("first", "printmark-theme: 1\ntypography: {justify: true}\npage-templates:\n  default:\n    size: a4\n");
        var second = new ThemeSource("second", "printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n");
        var text = "# Title\n\n" + string.Join(' ', Enumerable.Range(0, 120).Select(i => "word" + (i % 17))) + "\n";

        // Act
        using var both = Compile(text, new CompileOptions { Themes = [first, second] }, out var bothResult);
        using var reversed = Compile(text, new CompileOptions { Themes = [second, first] }, out _);
        using var options = Compile(text, new CompileOptions { Themes = [first, second], PageSize = PageSize.A4, Justify = false, NumberHeadings = true }, out _);

        // Assert: the later page size wins, and the justification of the earlier theme survives (Letter: right margin at 540)
        Assert.Equal(LetterWidth, WidthOf(both), 0.5);
        var body = both.Lines(0).Where(line => line.Top > 72 && line.Bottom < 720 && line.Text.StartsWith("word", StringComparison.Ordinal)).ToList();
        Assert.True(body.Count > 2);
        Assert.All(body.Take(body.Count - 1), line => Assert.Equal(540, line.Right, 1.5));
        Assert.Empty(bothResult.Diagnostics);

        // Assert: reversing the list reverses the winner
        Assert.Equal(A4Width, WidthOf(reversed), 0.5);

        // Assert: the options win over both themes (A4 page, ragged lines, numbered heading)
        Assert.Equal(A4Width, WidthOf(options), 0.5);
        var ragged = options.Lines(0).Where(line => line.Text.StartsWith("word", StringComparison.Ordinal)).ToList();
        Assert.Contains(ragged.Take(ragged.Count - 1), line => line.Right < A4Width - 72 - 3);
        Assert.Contains("1 Title", options.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a theme that cannot be used is reported as PM0012 with the name of the theme, that the layer is
    ///     skipped while the other themes still apply, and that the file is still produced.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSource_InvalidText_ReportsPm0012AndSkipsTheLayer()
    {
        // Arrange: the ways a theme text can be unusable
        (string Name, string Text)[] bad =
        [
            ("invalid-yaml", "printmark-theme: 1\npage-templates: [unclosed\n"),
            ("no-header", "page-templates:\n  default:\n    size: a4\n"),
            ("wrong-version", "printmark-theme: 2\n"),
            ("list-root", "- one\n- two\n"),
            ("extends-other", "printmark-theme: 1\nextends: other.yaml\n"),
            ("empty", string.Empty),
            ("white-space", "  \n\t\n"),
            ("comment-only", "# nothing but a comment\n")
        ];

        foreach (var (name, text) in bad)
        {
            // Act: the bad theme between two good ones, the second of which wins
            var good = new ThemeSource("good", A4Theme);
            using var pdf = Compile("# Hello", new CompileOptions { Themes = [good, new ThemeSource(name, text), new ThemeSource("last", "printmark-theme: 1\ntypography: {kerning: true}\n")] }, out var result);

            // Assert: exactly one PM0012 error that names the theme, no exception, the good theme applied, the file produced
            var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem);
            Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
            Assert.Equal(name, problem.Source);
            Assert.False(result.Success, name);
            Assert.Equal(A4Width, WidthOf(pdf), 0.5);
            Assert.Equal(1, pdf.PageCount);
        }

        // Assert: the empty theme is described as empty, and the header problem knows its line
        using var empty = Compile("x", new CompileOptions { Themes = [new ThemeSource("empty", " ")] }, out var emptyResult);
        Assert.Contains("is empty", emptyResult.Diagnostics.Single(d => d.Code == DiagnosticCodes.ProjectFileProblem).Message, StringComparison.Ordinal);
        using var header = Compile("x", new CompileOptions { Themes = [new ThemeSource("h", "# comment\nprintmark-theme: 3\n")] }, out var headerResult);
        Assert.Equal(2, headerResult.Diagnostics.Single(d => d.Code == DiagnosticCodes.ProjectFileProblem).Line);
    }

    /// <summary>
    ///     Proves that a key the theme reader does not know is reported as a warning that names the theme and the line.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSource_UnknownKey_ReportsWarningNamingTheSource()
    {
        // Arrange
        var theme = new ThemeSource("brand-theme", "printmark-theme: 1\nno-such-key: 1\n");

        // Act
        using var pdf = Compile("# Hello", new CompileOptions { Themes = [theme] }, out var result);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("brand-theme", warning.Source);
        Assert.Equal(2, warning.Line);
        Assert.True(result.Success);
        Assert.Equal(1, pdf.PageCount);
    }

    /// <summary>
    ///     Proves that the font and the image of a theme are looked for in its base folder through the scope, both with
    ///     the scope of the compile call and with the image scope of the options, and only there.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSource_Resources_ResolveAgainstBaseFolderThroughTheScope()
    {
        // Arrange: the font and the image are in the folder "assets"
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteSerifFont(scratch, "assets/Body-Regular.ttf");
        WritePng(scratch, "assets/logo.png");
        using var scope = Scope.Trusted(scratch.Path);
        MarkdownSource[] sources = [new("doc.md", "Custom font text.")];
        static ThemeSource Font(string folder) => new("fonts", FontTheme) { BaseFolder = folder };
        static ThemeSource Logo(string folder) => new("logo", LogoTheme) { BaseFolder = folder };

        // Act: through the scope of the call, through the image scope of the options, and with the wrong base folder
        var viaCall = new PrintMarkCompiler(new CompileOptions { Themes = [Font("assets"), Logo("assets")] }).Compile(sources, scope, "call.pdf");
        var viaOptions = new PrintMarkCompiler(new CompileOptions { Themes = [Font("assets"), Logo("assets")], ImageScope = scope }).Compile(sources, out var optionsResult2);
        var wrong = new PrintMarkCompiler(new CompileOptions { Themes = [Font(string.Empty), Logo(string.Empty)] }).Compile(sources, scope, "wrong.pdf");

        // Assert: the custom font and the image are used with the right base folder, with no diagnostic
        using var call = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "call.pdf")));
        using var options = PdfReadback.Open(viaOptions);
        Assert.Empty(viaCall.Diagnostics);
        Assert.Empty(optionsResult2.Diagnostics);
        foreach (var pdf in new[] { call, options })
        {
            Assert.Contains("LiberationSerif", pdf.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
            Assert.Contains("/Subtype /Image", pdf.Raw, StringComparison.Ordinal);
        }

        // Assert: from the base folder of the scope the files are not found, which is reported, and the text falls back
        Assert.Contains(wrong.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("Body-Regular.ttf", StringComparison.Ordinal));
        Assert.Contains(wrong.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem && d.Message.Contains("logo.png", StringComparison.Ordinal));
        using var fallback = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "wrong.pdf")));
        Assert.DoesNotContain("LiberationSerif", fallback.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a scope that refuses the files of a theme turns them into font and image problems, with no
    ///     exception and with the document still produced, also when the base folder does not exist.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSource_ScopeRefuses_ReportsFontAndImageProblems()
    {
        // Arrange: the files exist, but only the folder "allowed" may be read
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteSerifFont(scratch, "denied/Body-Regular.ttf");
        WritePng(scratch, "denied/logo.png");
        Directory.CreateDirectory(Path.Join(scratch.Path, "allowed"));
        using var narrow = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["allowed"] });
        MarkdownSource[] sources = [new("doc.md", "Custom font text.")];

        // Act: the base folder is refused, and the base folder does not exist
        var compiler = new PrintMarkCompiler(new CompileOptions
        {
            Themes = [new ThemeSource("denied", FontTheme + "page-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n") { BaseFolder = "denied" }]
        });
        var refused = compiler.Compile(sources, narrow, "allowed/out.pdf");
        var absent = new PrintMarkCompiler(new CompileOptions { Themes = [new ThemeSource("absent", FontTheme + "page-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n") { BaseFolder = "no-such-folder" }] })
            .Compile(sources, narrow, "allowed/absent.pdf");

        // Assert: PM0018 for the font and PM0019 for the image, no exception, the files were written
        foreach (var result in new[] { refused, absent })
        {
            Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error);
            Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
            Assert.False(result.Success);
        }

        Assert.True(File.Exists(Path.Join(scratch.Path, "allowed", "out.pdf")));
        Assert.True(File.Exists(Path.Join(scratch.Path, "allowed", "absent.pdf")));
    }

    /// <summary>
    ///     Proves that a compilation with no file scope at all reports the font and the image that a theme names as
    ///     problems instead of failing.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSource_WithoutScope_ReportsFontAndImageProblems()
    {
        // Arrange: a theme that names a font file and a layer image, and no scope anywhere
        var theme = new ThemeSource("assets-theme", FontTheme + "page-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");

        // Act
        using var pdf = Compile("Custom font text.", new CompileOptions { Themes = [theme] }, out var result);

        // Assert: PM0018 (error, no file scope) and PM0019, the bundled font is used, and a file is produced
        var font = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Equal(DiagnosticSeverity.Error, font.Severity);
        Assert.Contains("no file scope", font.Message, StringComparison.Ordinal);
        Assert.Contains("Body-Regular.ttf", font.Message, StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.False(result.Success);
        Assert.Equal(1, pdf.PageCount);
        Assert.Contains("LiberationSans", pdf.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The Markdown of the document whose bytes are pinned by
    ///     <see cref="PrintMarkCompiler_Compile_NoThemes_OutputIsByteIdenticalToBaseline"/>: front
    ///     matter, headings, a paragraph with inline formatting and an external link, a bulleted and a numbered list, a
    ///     table, and a code block. The lines are joined with <c>\n</c> so that the text does not depend on the line
    ///     endings of this file.
    /// </summary>
    private static readonly string BaselineMarkdown = string.Join(
        "\n",
        "---",
        "title: Golden Document",
        "author: Golden Author",
        "---",
        "",
        "# Heading One",
        "",
        "A paragraph with *emphasis*, **strong text**, `inline code`, and a [link](https://example.com/page).",
        "",
        "## Heading Two",
        "",
        "- first item",
        "- second item",
        "",
        "1. one",
        "2. two",
        "",
        "| Name | Value |",
        "|------|-------|",
        "| a | 1 |",
        "| b | 2 |",
        "",
        "```csharp",
        "var x = 1;",
        "```",
        "");

    /// <summary>
    ///     The SHA-256 of the PDF file that <see cref="BaselineMarkdown"/> gave before theme sources existed.
    /// </summary>
    /// <remarks>
    ///     This constant was NOT computed by the code under test. It was produced from the base commit <c>8e314d2</c> of
    ///     the repository, the last commit before <see cref="ThemeSource"/> and <see cref="CompileOptions.Themes"/> were
    ///     added: a detached git worktree of that commit was built outside the repository, a small console program
    ///     compiled <see cref="BaselineMarkdown"/> there as the single source <c>doc.md</c> with the options
    ///     <c>CreationDate = 2024-03-04T05:06:07Z</c> and <c>CompressStreams = false</c> (so that no runtime-dependent
    ///     compressor output is involved), and the SHA-256 of the bytes was recorded (48,707 bytes, one page, no
    ///     diagnostics). The same program on the feature code gave the same hash. The producer text is pinned to the
    ///     historical name <c>DemaConsulting.PrintMark</c> through <c>CompileOptions.ProducerOverride</c> in the test
    ///     below, because the real producer carries the version of the build (which differs per release and CI run), so
    ///     the pinned bytes and hash stay those of the base commit. The value may only be changed
    ///     deliberately, in the same change that intentionally changes the output of existing documents, and with a
    ///     justification.
    /// </remarks>
    private const string BaselineSha256 = "BAE6B36EB28790959314B1D12C4B5BF4803E7A2DDBE2E541976A837608AE0452";

    /// <summary>
    ///     Proves that a document without theme sources gives the same bytes as before theme sources existed, so that the
    ///     existing PDF files of callers who never set the option are unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_NoThemes_OutputIsByteIdenticalToBaseline()
    {
        // Arrange: the representative document, a fixed creation date, no compression (runtime independent bytes), and the
        // historical producer text, because the real one carries the version of the build and would change the hash
        var date = new DateTimeOffset(2024, 3, 4, 5, 6, 7, TimeSpan.Zero);
        var compiler = new PrintMarkCompiler(new CompileOptions
        {
            CreationDate = date,
            CompressStreams = false,
            ProducerOverride = "DemaConsulting.PrintMark"
        });

        // Act
        var bytes = compiler.Compile([new MarkdownSource("doc.md", BaselineMarkdown)], out var result);

        // Assert: the bytes are those of the base commit, and nothing was reported
        Assert.Equal(BaselineSha256, Convert.ToHexString(SHA256.HashData(bytes)));
        Assert.Equal(48707, bytes.Length);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(1, result.PageCount);
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(1, pdf.PageCount);
        Assert.Contains(pdf.Lines(0), line => line.Text.Contains("Heading One", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an empty list of theme sources and the default options give the same bytes and the same
    ///     diagnostics, so that the option has no effect until a theme is added.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_EmptyThemes_GiveTheSameOutputAsOmittedThemes()
    {
        // Arrange: front matter, a table, and an HTML block so that several stages report something
        var markdown = "---\ntitle: Same\n---\n\n# Heading\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n<div>block</div>\n";
        var date = new DateTimeOffset(2024, 3, 4, 5, 6, 7, TimeSpan.Zero);

        // Act
        var defaults = new PrintMarkCompiler(new CompileOptions { CreationDate = date, CompressStreams = false })
            .Compile([new MarkdownSource("doc.md", markdown)], out var defaultResult);
        var empty = new PrintMarkCompiler(new CompileOptions { CreationDate = date, CompressStreams = false, Themes = [] })
            .Compile([new MarkdownSource("doc.md", markdown)], out var emptyResult);

        // Assert
        Assert.Equal(defaults, empty);
        Assert.Equal(defaultResult.Diagnostics, emptyResult.Diagnostics);
        Assert.Equal(defaultResult.PageCount, emptyResult.PageCount);
    }

    /// <summary>
    ///     Proves that the themes of the compile options are not used when a project is compiled, so that one options
    ///     object can serve both kinds of compilation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Project_IgnoresTheThemesOfTheOptions()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "a.md", "# Hello\n");
        WriteText(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { Themes = [new ThemeSource("brand", A4Theme)] }).Compile(project, out var result);

        // Assert: the page is US Letter, as the project says nothing else, and there is no diagnostic
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(LetterWidth, WidthOf(pdf), 0.5);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves the rules of the theme lists of the options and the overrides: empty by default, copied when set, null
    ///     refused, and kept when the compiler derives the options of a compilation (front matter present).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileOptions_Themes_CopiesTheListAndRejectsNull()
    {
        // Arrange
        var theme = new ThemeSource("brand", A4Theme);
        var list = new List<ThemeSource> { theme };

        // Act
        var options = new CompileOptions { Themes = list };
        var overrides = new ProjectOverrides { Themes = list };
        list.Add(new ThemeSource("later", A4Theme));

        // Assert: defaults, copies
        Assert.Empty(new CompileOptions().Themes);
        Assert.Empty(new ProjectOverrides().Themes);
        Assert.Equal([theme], options.Themes);
        Assert.Equal([theme], overrides.Themes);

        // Assert: null list and null entry are rejected by both
        Assert.Throws<ArgumentNullException>(() => new CompileOptions { Themes = null! });
        Assert.Throws<ArgumentNullException>(() => new ProjectOverrides { Themes = null! });
        Assert.Throws<ArgumentException>(() => new CompileOptions { Themes = [theme, null!] });
        Assert.Throws<ArgumentException>(() => new ProjectOverrides { Themes = [null!] });

        // Assert: the themes survive the merge of the front matter into the options
        using var pdf = Compile("---\ntitle: Front\nauthor: Someone\n---\n\n# Hello\n", new CompileOptions { Themes = [theme] }, out _);
        Assert.Equal(A4Width, WidthOf(pdf), 0.5);
    }

    /// <summary>
    ///     A theme that uses the font <c>Body-Regular.ttf</c> and draws the image <c>logo.png</c>, both beside the file.
    /// </summary>
    private const string FontAndLogoTheme = FontTheme + "page-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n";

    /// <summary>
    ///     Counts the image objects of a PDF file.
    /// </summary>
    /// <param name="pdf">The readback.</param>
    /// <returns>The number of image objects.</returns>
    private static int ImageCount(PdfReadback pdf) => System.Text.RegularExpressions.Regex.Matches(pdf.Raw, "/Subtype /Image").Count;

    /// <summary>
    ///     Proves that a host theme is read through the host scope with the folder of the file as the base folder, that a
    ///     file that is missing or that the scope refuses does not throw but is reported as PM0012 when the theme is
    ///     applied (while the document is still produced), and that bad arguments are rejected.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ThemeSource_FromHostFile_ReadsThroughTheHostScopeAndReportsFileProblemsWhenApplied()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/brand/brand.yaml", A4Theme);
        WriteText(scratch, "top.yaml", A4Theme);
        using var host = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["themes"] });

        // Act
        var nested = ThemeSource.FromHostFile(host, "themes/brand/brand.yaml");
        var top = ThemeSource.FromHostFile(host, "top.yaml");
        var refused = ThemeSource.FromHostFile(narrow, "top.yaml");
        var missing = ThemeSource.FromHostFile(host, "missing.yaml");

        // Assert: the name is the path as given, the text is the file, the base folder is the folder of the file
        Assert.Equal("themes/brand/brand.yaml", nested.Name);
        Assert.Equal(A4Theme, nested.Text);
        Assert.Equal("themes/brand", nested.BaseFolder);
        Assert.Equal(string.Empty, top.BaseFolder);
        Assert.Null(nested.Resources);

        // Assert: a theme that cannot be read is a PM0012 error that names it, and the document is still produced
        foreach (var source in new[] { refused, missing })
        {
            var bytes = new PrintMarkCompiler(new CompileOptions { Themes = [source] }).Compile([new MarkdownSource("doc.md", "Text.")], out var result);
            Assert.NotEmpty(bytes);
            Assert.False(result.Success);
            Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Severity == DiagnosticSeverity.Error && d.Source == source.Name);
        }

        // Assert: bad arguments
        Assert.Throws<ArgumentNullException>(() => ThemeSource.FromHostFile(null!, "top.yaml"));
        Assert.Throws<ArgumentNullException>(() => ThemeSource.FromHostFile(host, null!));
        Assert.Throws<ArgumentException>(() => ThemeSource.FromHostFile(host, " "));
    }

    /// <summary>
    ///     Proves that the font and the image that a host theme names beside it are read while the content scope is
    ///     confined to another folder, where the same theme read as a content theme (<see cref="ThemeSource.FromFile"/>)
    ///     has its font and image refused by that scope.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_FontAndImageBesideTheTheme_AreReadWhileTheContentScopeIsConfined()
    {
        // Arrange: the theme and its assets in "themes", the content scope confined to "docs"
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/t.yaml", FontAndLogoTheme);
        WriteSerifFont(scratch, "themes/Body-Regular.ttf");
        WritePng(scratch, "themes/logo.png");
        Directory.CreateDirectory(Path.Join(scratch.Path, "docs"));
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);
        MarkdownSource[] sources = [new("docs/doc.md", "Custom font text.")];

        // Act
        var viaHost = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")] }).Compile(sources, content, "docs/host.pdf");
        var asContent = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromFile(host, "themes/t.yaml")] }).Compile(sources, content, "docs/content.pdf");

        // Assert: the host theme finds both and draws them
        Assert.Empty(viaHost.Diagnostics);
        using var hosted = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "docs", "host.pdf")));
        Assert.Contains("LiberationSerif", hosted.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.Equal(1, ImageCount(hosted));

        // Assert: the same theme as content is confined like the content, as it always was
        Assert.Contains(asContent.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem && d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(asContent.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
    }

    /// <summary>
    ///     Proves that a theme reads its assets only from its own folder: a path that leaves it with <c>..</c> is refused
    ///     (also when the file lies inside the content roots or inside the base folder, and also when the content scope
    ///     is trusted) and reported as a font problem and an image problem that say why.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_AssetOutsideItsFolder_IsRefusedWhateverTheContentScope()
    {
        // Arrange: fonts and an image that the theme names through '..'
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteSerifFont(scratch, "docs/inside.ttf");
        WriteSerifFont(scratch, "outside.ttf");
        WritePng(scratch, "outside.png");
        WriteText(scratch, "themes/up.yaml", "printmark-theme: 1\nfonts: {body: {regular: ../docs/inside.ttf}}\nstyles: {body: {font: body}}\n");
        WriteText(scratch, "themes/sibling.yaml", "printmark-theme: 1\nfonts: {body: {regular: ../outside.ttf}}\nstyles: {body: {font: body}}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: ../outside.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");
        using var host = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Contained(scratch.Path, ["docs"]);
        MarkdownSource[] sources = [new("docs/doc.md", "Custom font text.")];

        foreach (var content in new[] { narrow, host })
        {
            // Act
            var up = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/up.yaml")] }).Compile(sources, content, "docs/up.pdf");
            var sibling = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/sibling.yaml")] }).Compile(sources, content, "docs/sibling.pdf");

            // Assert: the files exist and are readable by the content scope, and are refused all the same
            foreach (var result in new[] { up, sibling })
            {
                var font = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
                Assert.Equal(DiagnosticSeverity.Error, font.Severity);
                Assert.Contains("outside the folder of the theme", font.Message, StringComparison.Ordinal);
                Assert.False(result.Success);
            }

            var image = Assert.Single(sibling.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
            Assert.Contains("outside the folder of the theme", image.Message, StringComparison.Ordinal);
            using var pdf = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "docs", "up.pdf")));
            Assert.DoesNotContain("LiberationSerif", pdf.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a host theme that extends another host theme reads the assets of each file from the folder of that
    ///     file: the base names the font beside it, the child names the image beside it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_ExtendsChain_EachThemeReadsItsOwnFolder()
    {
        // Arrange: two folders outside the content root
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/base/base.yaml", FontTheme);
        WriteSerifFont(scratch, "themes/base/Body-Regular.ttf");
        WriteText(scratch, "themes/child/child.yaml", "printmark-theme: 1\nextends: ../base/base.yaml\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");
        WritePng(scratch, "themes/child/logo.png");
        Directory.CreateDirectory(Path.Join(scratch.Path, "docs"));
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);

        // Act
        var result = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/child/child.yaml")] })
            .Compile([new MarkdownSource("docs/doc.md", "Custom font text.")], content, "docs/out.pdf");

        // Assert
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "docs", "out.pdf")));
        Assert.Contains("LiberationSerif", pdf.Lines(0).First(line => line.Text.Contains("Custom", StringComparison.Ordinal)).FontName, StringComparison.Ordinal);
        Assert.Equal(1, ImageCount(pdf));
    }

    /// <summary>
    ///     Proves that a font and a layer image that a host theme names, and that are not in the folder of the theme, are
    ///     reported as missing (PM0018 and PM0019 naming the file and the folder of the theme) and are never taken from a
    ///     file of the same name in the content, here resources held in memory under the very reference the theme makes, while
    ///     a file that the theme names and has is read from its folder, and the picture of the document is still the content's.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_AssetMissingFromTheThemeFolder_IsNotTakenFromTheContent()
    {
        // Arrange: the theme folder holds only the font "present" and the image, and the content holds a font and an image
        // under the references of the two files that the theme names and lacks, and a picture of the document
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts: {body: {regular: fonts/Body-Regular.ttf}, other: {regular: Other-Regular.ttf}}\nstyles: {body: {font: body}}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: img/logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n      - {id: seal, kind: image, src: seal.png, box: {left: 50, top: 10, width: 30, height: 30}}\n");
        WriteSerifFont(scratch, "themes/Other-Regular.ttf");
        WritePng(scratch, "themes/seal.png");
        using var host = Scope.Trusted(scratch.Path);
        var recording = new MemoryResources()
            .Add("themes/fonts/Body-Regular.ttf", DemaConsulting.Fonts.Liberation.LiberationFonts.SerifRegular.ReadAllBytes())
            .Add("themes/img/logo.png", TestImages.Png(8, 8))
            .Add("docs/pic.png", TestImages.Png(8, 8))
            .Recording();
        MarkdownSource[] sources = [new("docs/doc.md", "Custom font text.\n\n![picture](pic.png)\n")];

        // Act
        new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")], Resources = recording }).Compile(sources, out var result);

        // Assert: the two missing files are reported with their names and the folder of the theme
        var font = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Equal(DiagnosticSeverity.Error, font.Severity);
        Assert.Contains("themes/fonts/Body-Regular.ttf", font.Message, StringComparison.Ordinal);
        Assert.Contains("is not in the folder of the theme ('themes')", font.Message, StringComparison.Ordinal);
        var image = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Contains("themes/img/logo.png", image.Message, StringComparison.Ordinal);
        Assert.Contains("is not in the folder of the theme ('themes')", image.Message, StringComparison.Ordinal);
        Assert.False(result.Success);

        // Assert: the content copies of the two files were never opened, the files of the theme folder were read, and the
        // picture of the document was the content's
        Assert.DoesNotContain(recording.Accesses, access => access.Location is not null && access.Reference.Contains("themes/fonts/Body-Regular.ttf", StringComparison.Ordinal));
        Assert.DoesNotContain(recording.Accesses, access => access.Location is not null && access.Reference.Contains("themes/img/logo.png", StringComparison.Ordinal));
        Assert.Contains(recording.Accesses, access => access.Location is not null && access.Reference.Contains("pic.png", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a project that loads with a host theme names the missing asset (and does not read a file of the same
    ///     name in the content that lies where the theme would look) when the theme folder lacks it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_AssetMissingFromTheThemeFolder_ContentScopeFileIsNotUsed()
    {
        // Arrange: the theme names a font in its own folder that is not there, while the content folder "docs" holds a font
        // by that name (the content scope has the theme folder as its base, so a fall-through would have found nothing but the
        // refusal of the scope; the message must be the theme's)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/t.yaml", FontTheme);
        WriteSerifFont(scratch, "docs/Body-Regular.ttf");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes"));
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs", "themes"]);
        MarkdownSource[] sources = [new("docs/doc.md", "Custom font text.")];

        // Act
        var result = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")] }).Compile(sources, content, "docs/out.pdf");

        // Assert: the diagnostic names the missing theme asset and the folder, not a file of the content
        var font = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Contains("themes/Body-Regular.ttf", font.Message, StringComparison.Ordinal);
        Assert.Contains("is not in the folder of the theme ('themes')", font.Message, StringComparison.Ordinal);
        Assert.False(result.Success);
    }

    /// <summary>
    ///     Proves that the content of a document stays confined when a host theme is used: a picture outside the roots and
    ///     a picture that lies in the folder of the theme (which the theme itself draws as a layer) are refused for the
    ///     document, while the layer of the theme is drawn.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_PicturesOfTheDocument_StayConfined()
    {
        // Arrange: the picture of the theme, and a picture outside the roots that no theme names
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/t.yaml", LogoTheme);
        WritePng(scratch, "themes/logo.png");
        WritePng(scratch, "secret/pic.png");
        Directory.CreateDirectory(Path.Join(scratch.Path, "docs"));
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);
        MarkdownSource[] sources = [new("docs/doc.md", "![theme](../themes/logo.png)\n\n![secret](../secret/pic.png)\n")];

        // Act
        var result = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromHostFile(host, "themes/t.yaml")] }).Compile(sources, content, "docs/out.pdf");

        // Assert: both pictures of the document are refused, and the layer of the theme is the only image
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.ImageNotFound));
        using var pdf = PdfReadback.Open(File.ReadAllBytes(Path.Join(scratch.Path, "docs", "out.pdf")));
        Assert.Equal(1, ImageCount(pdf));
    }

    /// <summary>
    ///     Proves that a host theme leaves the output as it was: the same bytes for the same input, the same bytes as the
    ///     theme read as a content theme from a trusted scope, a PDF/A-3 file that passes the checks of the compilation,
    ///     and an accessible file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostThemeSource_IsDeterministicAndKeepsPdfAAndAccessibilityChecks()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteText(scratch, "themes/t.yaml", FontAndLogoTheme);
        WriteSerifFont(scratch, "themes/Body-Regular.ttf");
        WritePng(scratch, "themes/logo.png");
        using var host = Scope.Trusted(scratch.Path);
        var date = new DateTimeOffset(2024, 3, 4, 5, 6, 7, TimeSpan.Zero);
        MarkdownSource[] sources = [new("doc.md", "# Title\n\nCustom font text.\n")];
        CompileOptions Options(ThemeSource theme) => new() { Themes = [theme], Resources = host, PdfA = PdfALevel.A3u, CreationDate = date, CompressStreams = false, Title = "Doc" };

        // Act
        var first = new PrintMarkCompiler(Options(ThemeSource.FromHostFile(host, "themes/t.yaml"))).Compile(sources, out var firstResult);
        var second = new PrintMarkCompiler(Options(ThemeSource.FromHostFile(host, "themes/t.yaml"))).Compile(sources, out _);
        var asContent = new PrintMarkCompiler(Options(ThemeSource.FromFile(host, "themes/t.yaml"))).Compile(sources, out _);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(first, asContent);
        Assert.True(firstResult.Success);
        Assert.DoesNotContain(firstResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(first);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains("pdfaid", pdf.Raw, StringComparison.Ordinal);
    }
}
