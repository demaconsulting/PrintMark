using System.Globalization;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests, through the public compiler of a strict project, of the SVG features that used to make a picture pixels
///     (PM0038) and are vector drawings now: <c>letter-spacing</c> and <c>word-spacing</c>, the <c>font-size</c> keywords, and
///     a non-uniform scale (<c>preserveAspectRatio="none"</c>), with the exact files of the issue that reported them. Each file
///     compiles strict-clean with no image object in the PDF, the same input gives the same bytes, and the PDF/A and PDF/UA
///     checks pass.
/// </summary>
public partial class PrintMarkLibrarySvgVectorTests
{
    private const string Letter = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"36\" font-family=\"sans-serif\" font-size=\"18\" letter-spacing=\"3\">SPACED LABEL</text></svg>";

    private const string Initial = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"36\" font-family=\"sans-serif\" style=\"font-size:initial\">INITIAL SIZE</text></svg>";

    private const string Uneven = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" fill=\"#eef\" stroke=\"#336\" stroke-width=\"4\"/><circle cx=\"50\" cy=\"50\" r=\"25\" fill=\"none\" stroke=\"#933\" stroke-width=\"3\"/></svg>";

    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Filtered = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"80\" viewBox=\"0 0 240 80\"><defs><filter id=\"s\"><feDropShadow dx=\"3\" dy=\"3\" stdDeviation=\"2\"/></filter></defs><rect x=\"20\" y=\"10\" width=\"160\" height=\"50\" rx=\"8\" fill=\"#eef\" stroke=\"#336\" filter=\"url(#s)\"/></svg>";

    /// <summary>
    ///     Gets the three files of the issue that are vector drawings now, by name.
    /// </summary>
    public static TheoryData<string> IssueFiles => new() { "ls.svg", "fi.svg", "un.svg" };

    private static string Source(string name) => name switch
    {
        "ls.svg" => Letter,
        "fi.svg" => Initial,
        _ => Uneven
    };

    private static CompileOptions Options(PdfALevel? pdfa = null) =>
        new() { CompressStreams = false, CreationDate = Date, PdfA = pdfa };

    private static string Describe(CompileResult result) => string.Join("; ", result.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}"));

    /// <summary>
    ///     Compiles Markdown that shows the files of a folder as a strict project.
    /// </summary>
    private static (byte[] Pdf, CompileResult Result) CompileStrict(IReadOnlyDictionary<string, string> files, string markdown, PdfALevel? pdfa = null)
    {
        using var folder = ScratchDirectory.Create("printmark_test_");
        foreach (var (name, text) in files)
        {
            folder.WriteText(name, text);
        }

        folder.WriteText("t.md", markdown);
        using var scope = Scope.Trusted(folder.Path);
        var pdf = new PrintMarkCompiler(Options(pdfa)).Compile(PrintMarkProject.LoadFiles(scope, ["t.md"], new ProjectOverrides { Strict = true }), out var result);
        return (pdf, result);
    }

    // ----- the files of the issue -----

    /// <summary>
    ///     Proves that each file of the issue (<c>letter-spacing</c>, <c>font-size:initial</c>, and <c>preserveAspectRatio="none"</c>)
    ///     compiles in a strict project with no diagnostic at all (no PM0038), and that its figure is vector content: no image
    ///     object in the PDF.
    /// </summary>
    /// <param name="name">The file.</param>
    [Theory]
    [MemberData(nameof(IssueFiles))]
    public void PrintMarkLibrary_SvgVectors_IssueFile_StrictCleanAndNoImageObject(string name)
    {
        // Act
        var (pdf, result) = CompileStrict(new Dictionary<string, string> { [name] = Source(name) }, $"# Figure\n\n![A figure]({name})\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
        Assert.DoesNotContain("/Subtype /Image", readback.Raw, StringComparison.Ordinal);
        Assert.DoesNotContain("Do", readback.Operators(0));
    }

    /// <summary>
    ///     Proves that all three files of the issue in one document are strict-clean with no image object, and that the labels
    ///     are text that a reader can select and search (the letter-spaced one included).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_AllIssueFiles_TextStaysTextAndNoImageObject()
    {
        // Act
        var files = new Dictionary<string, string> { ["ls.svg"] = Letter, ["fi.svg"] = Initial, ["un.svg"] = Uneven };
        var (pdf, result) = CompileStrict(files, "# Figures\n\n![One](ls.svg)\n\n![Two](fi.svg)\n\n![Three](un.svg)\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
        Assert.Contains("SPACED LABEL", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("INITIAL SIZE", readback.FoldedAllText, StringComparison.Ordinal);

        // The third figure is drawn at its natural size, 300 by 100 pixels (225 by 75 points), as a browser draws it
        Assert.Contains(readback.Rectangles(0), r => Math.Abs(r.Width - 225) < 0.01 && Math.Abs(r.Height - 75) < 0.01);
        Assert.Contains("3 0 0 1 0 0 cm", Operations(readback, "cm"));
    }

    private static IReadOnlyList<string> Operations(PdfReadback readback, string @operator) =>
        [.. readback.Document.Pages[0].GetContentOperations().Where(operation => operation.Operator == @operator).Select(operation => operation.ToString().Trim())];

    /// <summary>
    ///     Proves that the file of the issue compiled as <c>![](un.svg)</c>, with no size or scale, is a figure of 225 by 75
    ///     points (300 by 100 pixels, the width and height of the file) in a strict project: the square of the view box is
    ///     stretched to 3 to 1 (a scale of 3 and 1, with the strokes under it), there is no image object, and no diagnostic
    ///     (not PM0038).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_UnevenFileAtItsNaturalSize_StretchedFigureOf225By75Points()
    {
        // Act
        var (pdf, result) = CompileStrict(new Dictionary<string, string> { ["un.svg"] = Uneven }, "![](un.svg)\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
        Assert.Contains(readback.Rectangles(0), r => Math.Abs(r.Width - 225) < 0.01 && Math.Abs(r.Height - 75) < 0.01);
        Assert.Equal(2, Operations(readback, "cm").Count(text => text == "3 0 0 1 0 0 cm"));
        Assert.Equal(2, readback.Operators(0).Count(@operator => @operator == "S"));
    }

    /// <summary>
    ///     Proves the figure size for the files that declare their size in other ways: a width and height of another unit
    ///     (in points: 225 by 75), a width only or a percentage (the 75 by 75 of the view box, as before), and a size or a width
    ///     that the author gives (which decide the size).
    /// </summary>
    /// <param name="attributes">The attributes of the root element.</param>
    /// <param name="markdown">The Markdown of the figure.</param>
    /// <param name="width">The width of the figure in points.</param>
    /// <param name="height">The height of the figure in points.</param>
    [Theory]
    [InlineData("width=\"225pt\" height=\"75pt\"", "![](u.svg)", 225, 75)]
    [InlineData("width=\"300\" height=\"100\"", "![](u.svg){width=3in}", 216, 72)]
    [InlineData("width=\"300\" height=\"100\"", "![](u.svg){size=100x100}", 75, 75)]
    [InlineData("width=\"300\"", "![](u.svg)", 75, 75)]
    [InlineData("width=\"50%\" height=\"100\"", "![](u.svg)", 75, 75)]
    public void PrintMarkLibrary_SvgVectors_DeclaredSizeEdgeCases_FigureSize(string attributes, string markdown, double width, double height)
    {
        // Arrange
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" {attributes} viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" fill=\"#eef\" stroke=\"#336\" stroke-width=\"4\"/></svg>";

        // Act
        var (pdf, result) = CompileStrict(new Dictionary<string, string> { ["u.svg"] = svg }, markdown + "\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(readback));
        Assert.Contains(readback.Rectangles(0), r => Math.Abs(r.Width - width) < 0.01 && Math.Abs(r.Height - height) < 0.01);
    }

    /// <summary>
    ///     Proves that the content of the letter-spaced figure has the character spacing operator, the initial-size figure has
    ///     none, and the uneven figure strokes under a transform of its own (the stroke width as written, 4 and 3), which a
    ///     pixel image has none of.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_Content_HasTheOperatorsOfTheFeature()
    {
        // Act: the picture is 300 by 100 over a square view box, which is what makes it uneven
        var (spaced, _) = CompileStrict(new Dictionary<string, string> { ["a.svg"] = Letter }, "![A](a.svg)\n");
        var (initial, _) = CompileStrict(new Dictionary<string, string> { ["a.svg"] = Initial }, "![A](a.svg)\n");
        var (uneven, result) = CompileStrict(new Dictionary<string, string> { ["a.svg"] = Uneven }, "![A](a.svg)\n");

        // Assert: the page transform and one for each stroke (the rectangle's and the circle's), each followed by its stroke
        Assert.True(result.Success, Describe(result));
        using var one = PdfReadback.Open(spaced);
        using var two = PdfReadback.Open(initial);
        using var three = PdfReadback.Open(uneven);
        Assert.Contains("Tc", one.Operators(0));
        Assert.DoesNotContain("Tc", two.Operators(0));
        Assert.Equal(3, three.Operators(0).Count(@operator => @operator == "cm"));
        Assert.Equal(2, three.Operators(0).Count(@operator => @operator == "S"));
        Assert.Equal(0, FigureWorkspace.ImageObjectCount(three));
    }

    /// <summary>
    ///     Proves that the same files give the same bytes on every run.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_IssueFiles_SameBytesEveryRun()
    {
        // Arrange
        var files = new Dictionary<string, string> { ["ls.svg"] = Letter, ["fi.svg"] = Initial, ["un.svg"] = Uneven };
        const string markdown = "# Figures\n\n![One](ls.svg)\n\n![Two](fi.svg)\n\n![Three](un.svg)\n";

        // Act
        var first = CompileStrict(files, markdown).Pdf;
        var second = CompileStrict(files, markdown).Pdf;

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a document with the three files is a valid PDF/A-3 file for every level that the library writes and passes
    ///     the accessibility check.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_SvgVectors_IssueFiles_PdfAAndPdfUaPass(PdfALevel level)
    {
        // Act
        var files = new Dictionary<string, string> { ["ls.svg"] = Letter, ["fi.svg"] = Initial, ["un.svg"] = Uneven };
        var (pdf, result) = CompileStrict(files, "# Figures\n\n![One](ls.svg)\n\n![Two](fi.svg)\n\n![Three](un.svg)\n", level);

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(PdfAChecker.Check(readback.Document));
        Assert.Empty(readback.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a figure can still be pixels where the translator really cannot draw it (a pattern) while the three
    ///     features of the issue sit next to it as vectors: only that figure is PM0038 and has an image object.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_NextToAnUnsupportedFigure_OnlyThatFigureIsPixels()
    {
        // Arrange
        const string pattern = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" viewBox=\"0 0 100 50\"><defs><pattern id=\"p\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"100\" height=\"50\" fill=\"url(#p)\"/></svg>";
        var files = new Dictionary<string, string> { ["ls.svg"] = Letter, ["p.svg"] = pattern, ["un.svg"] = Uneven };

        // Act
        var (pdf, result) = CompileStrict(files, "![One](ls.svg)\n\n![Two](p.svg)\n\n![Three](un.svg)\n");

        // Assert
        var fallback = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Contains("pattern", fallback.Message, StringComparison.Ordinal);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(readback));
    }

    // ----- a filter on a shape -----

    /// <summary>
    ///     Proves that the file of the issue with a drop shadow on a shape compiles in a strict project with no warning and no
    ///     PM0038: the rectangle with its shadow is one image (the element alone, 768 by 240 pixels, the filter region at four
    ///     times the size of the drawing) and the figure is otherwise vector; the one note says that the element is pixels.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_IssueFilterFile_StrictCleanWithOneImageForTheElementAndOneNote()
    {
        // Act
        var (pdf, result) = CompileStrict(new Dictionary<string, string> { ["flt.svg"] = Filtered }, "# Figure\n\n![A figure](flt.svg)\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        var note = Assert.Single(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Info && d.Message.Contains("for that element only", StringComparison.Ordinal));
        Assert.Contains("'rect'", note.Message, StringComparison.Ordinal);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(1, readback.Operators(0).Count(@operator => @operator == "Do"));
        Assert.Equal(2, FigureWorkspace.ImageObjectCount(readback)); // the image of the element and its soft mask
    }

    /// <summary>
    ///     Proves that the picture around a filtered element stays vector in a real document: a frame and a label are paths and
    ///     text (selectable), and the shadowed shape is the only image.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_FilterOnAShape_TextAndPathsAroundItStayVector()
    {
        // Arrange
        var svg = Filtered.Replace("<rect x=\"20\"", "<rect width=\"240\" height=\"80\" fill=\"#fff\" stroke=\"#999\"/><rect x=\"20\"", StringComparison.Ordinal)
            .Replace("</svg>", "<text x=\"20\" y=\"75\" font-size=\"10\">Label after the shadow</text></svg>", StringComparison.Ordinal);

        // Act
        var (pdf, result) = CompileStrict(new Dictionary<string, string> { ["flt.svg"] = svg }, "![A figure](flt.svg)\n");

        // Assert
        Assert.True(result.Success, Describe(result));
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(1, readback.Operators(0).Count(@operator => @operator == "Do"));
        Assert.Equal(2, FigureWorkspace.ImageObjectCount(readback)); // the image of the element and its soft mask
        Assert.Contains("Label after the shadow", readback.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("re", readback.Operators(0));
    }

    /// <summary>
    ///     Proves that the same file gives the same bytes on every run (the raster of the element is deterministic).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_IssueFilterFile_SameBytesEveryRun()
    {
        // Arrange
        var files = new Dictionary<string, string> { ["flt.svg"] = Filtered };

        // Act
        var first = CompileStrict(files, "![A figure](flt.svg)\n").Pdf;
        var second = CompileStrict(files, "![A figure](flt.svg)\n").Pdf;

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a document with the image of a filtered element (which has an alpha channel) is a valid PDF/A-3 file for
    ///     every level that the library writes and passes the accessibility check, and that the image and its soft mask
    ///     follow the PDF/A-3 rules for images and transparency (ISO 19005-3, 6.2.8 and 6.2.10): the soft mask is an 8-bit
    ///     <c>DeviceGray</c> image of the size of the image with no mask of its own, neither image interpolates or has
    ///     alternates, no graphics state carries a soft mask, every blend mode is a standard one, and the file has the PDF/A
    ///     output intent that sets the color space of the transparency; the label next to the shadow stays text.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_SvgVectors_IssueFilterFile_PdfAAndPdfUaPass(PdfALevel level)
    {
        // Arrange: the file of the issue with a label beside the shadowed shape
        var svg = Filtered.Replace("</svg>", "<text x=\"20\" y=\"75\" font-size=\"10\">Label after the shadow</text></svg>", StringComparison.Ordinal);

        // Act
        var (pdf, result) = CompileStrict(new Dictionary<string, string> { ["flt.svg"] = svg }, "# Figure\n\n![A figure](flt.svg)\n", level);

        // Assert: the compiler, the PDF/A checker, and the accessibility checker find nothing
        Assert.True(result.Success, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        using var readback = PdfReadback.Open(pdf);
        Assert.Empty(PdfAChecker.Check(readback.Document));
        Assert.Empty(readback.AccessibilityIssues);
        Assert.Contains("Label after the shadow", readback.FoldedAllText, StringComparison.Ordinal);

        // Assert: one color image refers to its soft mask, and the soft mask is an 8-bit gray image of the same size with no
        // mask of its own
        var raw = readback.Raw;
        var image = Assert.Single(ImageDictionaries(raw), dictionary => SMaskReference().IsMatch(dictionary));
        var mask = ObjectDictionary(raw, int.Parse(SMaskReference().Match(image).Groups["n"].Value, CultureInfo.InvariantCulture));
        Assert.Matches(@"/Subtype\s*/Image", mask);
        Assert.Matches(@"/ColorSpace\s*/DeviceGray", mask);
        Assert.Matches(@"/BitsPerComponent\s*8\b", mask);
        Assert.DoesNotContain("/SMask", mask, StringComparison.Ordinal);
        Assert.Equal(Number(image, "Width"), Number(mask, "Width"));
        Assert.Equal(Number(image, "Height"), Number(mask, "Height"));
        Assert.Matches(@"/BitsPerComponent\s*8\b", image);

        // Assert: no image interpolates or has alternates, OPI, or alpha in its data
        Assert.All(ImageDictionaries(raw), dictionary =>
        {
            Assert.DoesNotMatch(@"/Interpolate\s*true", dictionary);
            Assert.DoesNotContain("/Alternates", dictionary, StringComparison.Ordinal);
            Assert.DoesNotContain("/OPI", dictionary, StringComparison.Ordinal);
            Assert.DoesNotContain("/SMaskInData", dictionary, StringComparison.Ordinal);
        });

        // Assert: no graphics state carries a soft mask other than None, every blend mode is a standard one, and the PDF/A
        // output intent is present
        Assert.DoesNotMatch(@"/SMask\s*<<", raw);
        Assert.DoesNotMatch(@"/SMask\s*/(?!None\b)", raw);
        Assert.All(
            Regex.Matches(raw, @"/BM\s*/(?<mode>\w+)", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(match => match.Groups["mode"].Value),
            mode => Assert.Contains(mode, StandardBlendModes));
        Assert.Matches(@"/OutputIntents", raw);
        Assert.Matches(@"/S\s*/GTS_PDFA1", raw);
    }

    /// <summary>
    ///     The blend modes that PDF/A-3 allows (ISO 32000-1, tables 136 and 137).
    /// </summary>
    private static readonly string[] StandardBlendModes =
    [
        "Normal", "Compatible", "Multiply", "Screen", "Overlay", "Darken", "Lighten", "ColorDodge", "ColorBurn", "HardLight",
        "SoftLight", "Difference", "Exclusion", "Hue", "Saturation", "Color", "Luminosity"
    ];

    /// <summary>
    ///     Matches the reference of an image to its soft mask, with the object number as <c>n</c>.
    /// </summary>
    [GeneratedRegex(@"/SMask\s+(?<n>\d+)\s+0\s+R", RegexOptions.CultureInvariant, 5000)]
    private static partial Regex SMaskReference();

    /// <summary>
    ///     Gets the dictionaries of the image objects of an uncompressed PDF file.
    /// </summary>
    /// <param name="raw">The PDF file as Latin-1 text.</param>
    /// <returns>The text of each object dictionary that has the subtype Image.</returns>
    private static List<string> ImageDictionaries(string raw) =>
        [.. ObjectNumbers(raw)
            .Select(number => ObjectDictionary(raw, number))
            .Where(dictionary => Regex.IsMatch(dictionary, @"/Subtype\s*/Image\b", RegexOptions.None, TimeSpan.FromSeconds(5)))];

    /// <summary>
    ///     Gets the numbers of the objects of an uncompressed PDF file that start with a dictionary.
    /// </summary>
    /// <param name="raw">The PDF file as Latin-1 text.</param>
    /// <returns>The object numbers in file order.</returns>
    private static IEnumerable<int> ObjectNumbers(string raw) =>
        Regex.Matches(raw, @"(?<![\d.])(?<n>\d+)\s+0\s+obj\s*<<", RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(match => int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture));

    /// <summary>
    ///     Gets the top-level dictionary of an object of an uncompressed PDF file by its number, with its nested dictionaries.
    /// </summary>
    /// <param name="raw">The PDF file as Latin-1 text.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The text of the dictionary from its opening <c>&lt;&lt;</c> to the matching <c>&gt;&gt;</c>.</returns>
    private static string ObjectDictionary(string raw, int number)
    {
        // Find the start of the object, then read to the end of its balanced dictionary
        var match = Regex.Match(raw, $@"(?<![\d.]){number}\s+0\s+obj\s*<<", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.True(match.Success, $"Object {number} is not a dictionary in the file.");
        var start = match.Index + match.Length - 2;
        var depth = 0;
        var i = start;
        while (i < raw.Length - 1)
        {
            if (raw[i] == '<' && raw[i + 1] == '<')
            {
                depth++;
                i += 2;
            }
            else if (raw[i] == '>' && raw[i + 1] == '>')
            {
                depth--;
                i += 2;
                if (depth == 0)
                {
                    return raw[start..i];
                }
            }
            else
            {
                i++;
            }
        }

        Assert.Fail($"The dictionary of object {number} is not closed.");
        return string.Empty;
    }

    /// <summary>
    ///     Reads a whole number entry of a dictionary.
    /// </summary>
    /// <param name="dictionary">The text of the dictionary.</param>
    /// <param name="key">The key without the slash.</param>
    /// <returns>The number.</returns>
    private static int Number(string dictionary, string key) =>
        int.Parse(Regex.Match(dictionary, $@"/{key}\s+(?<n>\d+)", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups["n"].Value, CultureInfo.InvariantCulture);

    /// <summary>
    ///     Proves that a picture with more elements that have a filter than the limit of 16 is pixels as a whole with PM0038 and the
    ///     reason, and that one with 16 is a drawing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SvgVectors_SeventeenFilteredElements_WholePictureIsPixels()
    {
        // Arrange
        static string Many(int count) => Filtered.Replace(
            "<rect x=\"20\" y=\"10\" width=\"160\" height=\"50\" rx=\"8\" fill=\"#eef\" stroke=\"#336\" filter=\"url(#s)\"/>",
            string.Concat(Enumerable.Range(0, count).Select(i => $"<rect x=\"{i * 10}\" y=\"10\" width=\"8\" height=\"8\" filter=\"url(#s)\"/>")),
            StringComparison.Ordinal);

        // Act
        var (_, sixteen) = CompileStrict(new Dictionary<string, string> { ["a.svg"] = Many(16) }, "![A](a.svg)\n");
        var (pdf, seventeen) = CompileStrict(new Dictionary<string, string> { ["a.svg"] = Many(17) }, "![A](a.svg)\n");

        // Assert
        Assert.True(sixteen.Success, Describe(sixteen));
        var fallback = Assert.Single(seventeen.Diagnostics, d => d.Code == DiagnosticCodes.VectorFallback);
        Assert.Contains("more than 16", fallback.Message, StringComparison.Ordinal);
        using var readback = PdfReadback.Open(pdf);
        Assert.Equal(1, FigureWorkspace.ImageObjectCount(readback));
    }
}
