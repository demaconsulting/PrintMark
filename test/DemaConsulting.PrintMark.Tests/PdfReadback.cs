using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     One line of text as read back from a PDF page: its text and the extent of its glyphs, so that tests can check
///     wrapping, margins, and justification without knowing how the file was written.
/// </summary>
/// <param name="Text">The text of the line, spaces included.</param>
/// <param name="Left">Distance of the leftmost glyph from the left edge of the page, in points.</param>
/// <param name="Right">Distance of the rightmost glyph from the left edge of the page, in points.</param>
/// <param name="Top">Distance of the top of the line from the top edge of the page, in points.</param>
/// <param name="Bottom">Distance of the bottom of the line from the top edge of the page, in points.</param>
/// <param name="FontSize">The font size of the first glyph of the line.</param>
/// <param name="FontName">The font name (with subset tag) of the first glyph of the line.</param>
internal sealed record ReadLine(string Text, double Left, double Right, double Top, double Bottom, double FontSize, string FontName);

/// <summary>
///     One element of the logical structure as read back from a PDF file.
/// </summary>
/// <param name="Type">The standard structure type, for example <c>H1</c>, <c>P</c>, or <c>Lbl</c>.</param>
/// <param name="Text">The text of the element and its descendants.</param>
/// <param name="Depth">The nesting depth; 1 for a child of the structure tree root.</param>
/// <param name="PageCount">The number of pages that the element's own content is on.</param>
/// <param name="Alt">The alternative description of the element, or <see langword="null"/> when it has none.</param>
internal sealed record ReadElement(string Type, string Text, int Depth, int PageCount = 0, string? Alt = null);

/// <summary>
///     Opens a PDF file the way a consumer would, with the PDF library, and offers what the system tests assert on:
///     the page count, the text and its lines, the structure tags, the link annotations, the page boxes, the embedded
///     fonts, and the findings of the accessibility checker.
/// </summary>
/// <remarks>
///     Everything here reads the finished bytes only; nothing of the library under test is used, so a test that passes
///     proves what a reader of the file would see.
/// </remarks>
internal sealed class PdfReadback : IDisposable
{
    /// <summary>
    ///     Letters whose bottom edges differ by less than this many points are on the same line.
    /// </summary>
    private const double SameLineTolerance = 3.0;

    /// <summary>
    ///     The text extraction results by page index, so that a page is extracted once.
    /// </summary>
    private readonly Dictionary<int, PdfPageText> _pageText = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfReadback"/> class.
    /// </summary>
    /// <param name="bytes">The bytes of the PDF file.</param>
    private PdfReadback(byte[] bytes)
    {
        Bytes = bytes;
        Document = PdfDocument.Open(bytes);
    }

    /// <summary>
    ///     Gets the bytes of the PDF file.
    /// </summary>
    public byte[] Bytes { get; }

    /// <summary>
    ///     Gets the opened document.
    /// </summary>
    public PdfDocument Document { get; }

    /// <summary>
    ///     Gets the number of pages.
    /// </summary>
    public int PageCount => Document.PageCount;

    /// <summary>
    ///     Gets the file as text, one character per byte, for checks on the file syntax.
    /// </summary>
    public string Raw => Encoding.Latin1.GetString(Bytes);

    /// <summary>
    ///     Gets the findings of the accessibility checker; empty for a document that passes.
    /// </summary>
    public IReadOnlyList<PdfUaIssue> AccessibilityIssues => PdfUaChecker.Check(Document);

    /// <summary>
    ///     Gets the elements of the logical structure, depth first, in reading order.
    /// </summary>
    public IReadOnlyList<ReadElement> Elements =>
        PdfLogicalStructure.Read(Document, null, TestContext.Current.CancellationToken)
            .EnumerateElements()
            .Select(element => new ReadElement(
                element.StandardType?.Value ?? string.Empty,
                element.GetText().Trim(),
                element.Depth,
                element.PageIndexes.Count,
                element.AlternateDescription))
            .ToList();

    /// <summary>
    ///     Gets the text of all pages, in page order and reading order, separated by line feeds.
    /// </summary>
    public string AllText => string.Join('\n', Enumerable.Range(0, PageCount).Select(Text));

    /// <summary>
    ///     Reads a PDF file from bytes.
    /// </summary>
    /// <param name="bytes">The bytes of the file.</param>
    /// <returns>The readback; dispose it when done.</returns>
    public static PdfReadback Open(byte[] bytes) => new(bytes);

    /// <summary>
    ///     Gets the text of one page.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The plain text of the page.</returns>
    public string Text(int pageIndex) => Extract(pageIndex).Text;

    /// <summary>
    ///     Gets the lines of text of one page in drawing order, by grouping glyphs that share a baseline.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The lines, including the running header and footer.</returns>
    public IReadOnlyList<ReadLine> Lines(int pageIndex)
    {
        var height = Document.Pages[pageIndex].MediaBox.Height;
        var lines = new List<ReadLine>();
        var text = new StringBuilder();
        PdfLetter? first = null;
        var hasExtent = false;
        double left = 0, right = 0, top = 0, bottom = 0;

        void Flush()
        {
            if (first is not null)
            {
                // A line of running text ends with a blank space glyph, which is not part of the line as a reader sees it
                lines.Add(new ReadLine(text.ToString().TrimEnd(), left, right, top, bottom, first.FontSize, first.FontName));
                text.Clear();
                first = null;
                hasExtent = false;
            }
        }

        foreach (var letter in Extract(pageIndex).Letters)
        {
            // Convert to distances from the top of the page, the way layout thinks
            var letterBottom = height - letter.Bounds.Bottom;
            var letterTop = height - letter.Bounds.Top;
            if (first is not null && Math.Abs(letterBottom - bottom) > SameLineTolerance)
            {
                Flush();
            }

            if (first is null)
            {
                first = letter;
                top = letterTop;
                bottom = letterBottom;
            }

            // Blank glyphs have no ink: they do not widen the line
            if (!string.IsNullOrWhiteSpace(letter.Text))
            {
                left = hasExtent ? Math.Min(left, letter.Bounds.Left) : letter.Bounds.Left;
                right = hasExtent ? Math.Max(right, letter.Bounds.Right) : letter.Bounds.Right;
                hasExtent = true;
            }

            top = Math.Min(top, letterTop);
            text.Append(letter.Text ?? string.Empty);
        }

        Flush();
        return lines;
    }

    /// <summary>
    ///     Gets the glyphs of one page.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The letters in content order.</returns>
    public IReadOnlyList<PdfLetter> Letters(int pageIndex) => Extract(pageIndex).Letters;

    /// <summary>
    ///     Gets the link annotations of one page.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The link annotations in the order of the page.</returns>
    public IReadOnlyList<PdfLinkAnnotation> Links(int pageIndex) =>
        Document.Pages[pageIndex].GetAnnotations().OfType<PdfLinkAnnotation>().ToList();

    /// <summary>
    ///     Gets the operators of the content stream of one page.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The operators in the order they are drawn.</returns>
    public IReadOnlyList<string> Operators(int pageIndex) =>
        Document.Pages[pageIndex].GetContentOperations().Select(operation => operation.Operator).ToList();

    /// <summary>
    ///     Gets the rectangles that the content stream of a page paints (the rules, panels, bars, underlines, and
    ///     strike-through lines), as distances from the top-left corner of the page.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The rectangles as left, top, width, and height in points.</returns>
    public IReadOnlyList<(double Left, double Top, double Width, double Height)> Rectangles(int pageIndex)
    {
        var page = Document.Pages[pageIndex];
        var height = page.MediaBox.Height;
        var rectangles = new List<(double, double, double, double)>();
        foreach (var operation in page.GetContentOperations().Where(operation => operation.Operator == "re"))
        {
            // The operation prints in content-stream syntax: four numbers and the operator
            var numbers = Regex
                .Matches(operation.ToString(), @"-?\d+(\.\d+)?", RegexOptions.None, TimeSpan.FromSeconds(5))
                .Select(match => double.Parse(match.Value, System.Globalization.CultureInfo.InvariantCulture))
                .ToArray();
            rectangles.Add((numbers[0], height - numbers[1] - numbers[3], numbers[2], numbers[3]));
        }

        return rectangles;
    }

    /// <summary>
    ///     Gets the rectangles that the content stream of a page paints together with the fill color that was set when each
    ///     was added (the lines of a table, the panels, and the bars are filled rectangles), following the colors through
    ///     saved and restored graphics states.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The rectangles as left, top, width, height in points from the top-left corner, and the fill color as the hexadecimal text <c>#RRGGBB</c>.</returns>
    public IReadOnlyList<(double Left, double Top, double Width, double Height, string Color)> ColoredRectangles(int pageIndex)
    {
        var page = Document.Pages[pageIndex];
        var height = page.MediaBox.Height;
        var result = new List<(double, double, double, double, string)>();
        var color = "#000000";
        var saved = new Stack<string>();
        foreach (var operation in page.GetContentOperations())
        {
            switch (operation.Operator)
            {
                case "q":
                    saved.Push(color);
                    break;
                case "Q" when saved.Count > 0:
                    color = saved.Pop();
                    break;
                case "rg":
                case "g":
                    var components = Numbers(operation.ToString());
                    color = components.Length >= 3
                        ? $"#{Channel(components[0])}{Channel(components[1])}{Channel(components[2])}"
                        : $"#{Channel(components[0])}{Channel(components[0])}{Channel(components[0])}";
                    break;
                case "re":
                    var numbers = Numbers(operation.ToString());
                    result.Add((numbers[0], height - numbers[1] - numbers[3], numbers[2], numbers[3], color));
                    break;
            }
        }

        return result;

        static double[] Numbers(string text) =>
            [.. Regex.Matches(text, @"-?\d+(\.\d+)?", RegexOptions.None, TimeSpan.FromSeconds(5))
                .Select(match => double.Parse(match.Value, System.Globalization.CultureInfo.InvariantCulture))];

        static string Channel(double value) => ((int)Math.Round(value * 255)).ToString("X2", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Gets the text of a page with all white space folded to single spaces, for checks that must not depend on where
    ///     lines were wrapped.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The folded text.</returns>
    public string FoldedText(int pageIndex) => Fold(Text(pageIndex));

    /// <summary>
    ///     Gets the text of all pages with all white space folded to single spaces.
    /// </summary>
    public string FoldedAllText => Fold(AllText);

    /// <summary>
    ///     Folds every run of white space into one space and trims the ends.
    /// </summary>
    /// <param name="text">The text to fold.</param>
    /// <returns>The folded text.</returns>
    public static string Fold(string text) => Regex.Replace(text, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5)).Trim();

    /// <inheritdoc />
    public void Dispose() => Document.Dispose();

    /// <summary>
    ///     Extracts the text of a page once.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The extracted text with its glyphs.</returns>
    private PdfPageText Extract(int pageIndex)
    {
        if (!_pageText.TryGetValue(pageIndex, out var text))
        {
            text = PdfTextExtractor.Extract(Document.Pages[pageIndex], null, TestContext.Current.CancellationToken);
            _pageText[pageIndex] = text;
        }

        return text;
    }
}
