using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Shared helpers for the rendering tests: short ways to build a laid-out page by hand, so that each test shows
///     only the boxes it is about.
/// </summary>
internal static class RenderingTestSupport
{
    /// <summary>
    ///     The ink color used for text in hand-built layouts.
    /// </summary>
    public static readonly Rgb Ink = new(0x1F, 0x23, 0x28);

    /// <summary>
    ///     The page setup of hand-built layouts: US Letter with one-inch margins.
    /// </summary>
    public static readonly PageSetup Setup = new(612, 792, new Insets(72, 72, 72, 72));

    /// <summary>
    ///     Gets the regular sans face.
    /// </summary>
    public static FontFace Sans => FontLibrary.Default.Resolve("Liberation Sans", false, false);

    /// <summary>
    ///     Creates settings with a title and the defaults for everything else.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <returns>The settings.</returns>
    public static RenderSettings Settings(string title = "Test") => new(title, null, null, [], "en-US", null);

    /// <summary>
    ///     Creates a run of text in the regular sans face at 11 points, with its width measured.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="x">The distance of the run from the left edge of the page.</param>
    /// <param name="link">The link element, or <see langword="null"/>.</param>
    /// <param name="underline">Whether the run is underlined.</param>
    /// <param name="strike">Whether the run is struck through.</param>
    /// <param name="background">The panel color behind the run, or <see langword="null"/>.</param>
    /// <returns>The run.</returns>
    public static PlacedRun Run(
        string text,
        double x = 72,
        StructureNode? link = null,
        bool underline = false,
        bool strike = false,
        Rgb? background = null) =>
        new(text, Sans, 11, Ink, x, Sans.Measure(text, 11), underline, strike, background, link);

    /// <summary>
    ///     Creates a line of content text from runs.
    /// </summary>
    /// <param name="node">The structure element of the line.</param>
    /// <param name="top">The distance of the top of the line from the top of the page.</param>
    /// <param name="extraSpace">Points added to each space by justification.</param>
    /// <param name="runs">The runs of the line, left to right.</param>
    /// <returns>The line.</returns>
    public static PlacedText Line(StructureNode? node, double top, double extraSpace, params PlacedRun[] runs) =>
        Text(ItemRole.Content, node, top, extraSpace, runs);

    /// <summary>
    ///     Creates a line of text with a role.
    /// </summary>
    /// <param name="role">Content, header, or footer.</param>
    /// <param name="node">The structure element, or <see langword="null"/>.</param>
    /// <param name="top">The distance of the top of the line from the top of the page.</param>
    /// <param name="extraSpace">Points added to each space by justification.</param>
    /// <param name="runs">The runs of the line, left to right.</param>
    /// <returns>The line.</returns>
    public static PlacedText Text(ItemRole role, StructureNode? node, double top, double extraSpace, params PlacedRun[] runs)
    {
        var left = runs.Min(run => run.X);
        var right = runs.Max(run => run.X + run.Width);
        const double height = 16;
        return new PlacedText(new Area(left, top, right - left, height), top + 12, runs, extraSpace, role, node);
    }

    /// <summary>
    ///     Creates the clickable area of a link on a line.
    /// </summary>
    /// <param name="line">The line the link is on.</param>
    /// <param name="link">The link element.</param>
    /// <param name="first">The first run of the link.</param>
    /// <param name="last">The last run of the link.</param>
    /// <returns>The area.</returns>
    public static PlacedLink Area(PlacedText line, StructureNode link, PlacedRun first, PlacedRun last) =>
        new(new Area(first.X, line.Bounds.Y, last.X + last.Width - first.X, line.Bounds.Height), link);

    /// <summary>
    ///     Creates a layout from pages of items.
    /// </summary>
    /// <param name="pages">The items of each page, in drawing order.</param>
    /// <returns>The layout.</returns>
    public static PageLayout Layout(params PlacedItem[][] pages) =>
        new(Setup, pages.Select((items, i) => new Page(i + 1, items)).ToList(), []);

    /// <summary>
    ///     Creates a one-page layout of tables that are written wrongly: every table has two rows, the first with two cells
    ///     and the second with three, so that the accessibility checker finds a row that spans more columns than an earlier one.
    /// </summary>
    /// <param name="places">The source file and line that each table carries.</param>
    /// <returns>The layout.</returns>
    public static PageLayout UnequalRowTables(params (string Source, int Line)[] places)
    {
        var items = new List<PlacedItem>();
        var top = 80.0;
        foreach (var (source, line) in places)
        {
            var table = new StructureNode(StructureKind.Table, null) { SourceName = source, Line = line };
            var body = new StructureNode(StructureKind.TableBody, table);
            foreach (var cellCount in new[] { 2, 3 })
            {
                var row = new StructureNode(StructureKind.TableRow, body);
                for (var c = 0; c < cellCount; c++)
                {
                    var cell = new StructureNode(StructureKind.TableCell, row);
                    items.Add(Line(cell, top, 0, Run($"c{c}", 72 + (c * 100))));
                }

                top += 20;
            }

            top += 20;
        }

        return Layout([.. items]);
    }

    /// <summary>
    ///     Renders a layout with the default test settings and opens the result.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="rendered">Receives the rendering result.</param>
    /// <param name="settings">The settings; defaults to a plain title.</param>
    /// <returns>The file read back.</returns>
    public static PdfReadback Render(PageLayout layout, out RenderedPdf rendered, RenderSettings? settings = null)
    {
        rendered = PdfRenderer.Render(layout, settings ?? Settings());
        return PdfReadback.Open(rendered.Bytes);
    }
}

/// <summary>
///     A rectangle that a page paints, with the marked content that surrounds it, as read back from the content stream.
/// </summary>
/// <param name="Left">Distance from the left edge of the page.</param>
/// <param name="Top">Distance from the top edge of the page.</param>
/// <param name="Width">Width in points.</param>
/// <param name="Height">Height in points.</param>
/// <param name="Tag">The tag of the innermost marked-content sequence, or <see langword="null"/> when there is none.</param>
/// <param name="ArtifactType">The artifact type (for example <c>Layout</c>), or <see langword="null"/> outside an artifact.</param>
internal sealed record MarkedRectangle(double Left, double Top, double Width, double Height, string? Tag, string? ArtifactType)
{
    /// <summary>
    ///     Gets the distance of the rectangle's right edge from the left edge of the page.
    /// </summary>
    public double Right => Left + Width;

    /// <summary>
    ///     Gets the distance of the rectangle's bottom edge from the top edge of the page.
    /// </summary>
    public double Bottom => Top + Height;
}

/// <summary>
///     Reads back the parts of a rendered PDF file that the rendering tests check beyond what <see cref="PdfReadback"/>
///     offers: the marked content around rectangles and text, the colors and fonts of glyphs, and the logical structure
///     as a tree. Everything is read from the finished bytes, never from the renderer.
/// </summary>
internal static class RenderingReadback
{
    /// <summary>
    ///     Reads the rectangles painted on a page together with the marked content they are drawn in.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The rectangles in drawing order, as distances from the top-left corner of the page.</returns>
    public static IReadOnlyList<MarkedRectangle> Rectangles(PdfReadback pdf, int pageIndex)
    {
        var page = pdf.Document.Pages[pageIndex];
        var height = page.MediaBox.Height;
        var open = new Stack<(string Tag, PdfDictionary? Properties)>();
        var rectangles = new List<MarkedRectangle>();
        foreach (var operation in page.GetContentOperations())
        {
            switch (operation.Operator)
            {
                case "BMC":
                    open.Push((((PdfName)operation.Operands[0]).Value, null));
                    break;
                case "BDC":
                    open.Push((((PdfName)operation.Operands[0]).Value, operation.Operands[1] as PdfDictionary));
                    break;
                case "EMC":
                    open.Pop();
                    break;
                case "re":
                    var n = operation.Operands.Select(operand => ((PdfNumber)operand).ToDouble()).ToArray();
                    var (tag, properties) = open.Count > 0 ? open.Peek() : (null, null);
                    var artifactType = tag == "Artifact" ? (properties?.Get("Type") as PdfName)?.Value : null;
                    rectangles.Add(new MarkedRectangle(n[0], height - n[1] - n[3], n[2], n[3], tag, artifactType));
                    break;
            }
        }

        return rectangles;
    }

    /// <summary>
    ///     Determines whether a glyph is drawn as an artifact (decoration that is not part of the structure).
    /// </summary>
    /// <param name="letter">The glyph.</param>
    /// <returns><see langword="true"/> when the glyph is in an artifact sequence.</returns>
    public static bool IsArtifact(PdfLetter letter) => letter.MarkedContent?.Tag?.Value == "Artifact";

    /// <summary>
    ///     Gets the artifact type of a glyph, for example <c>Pagination</c>.
    /// </summary>
    /// <param name="letter">The glyph.</param>
    /// <returns>The type, or <see langword="null"/> when the glyph is not an artifact.</returns>
    public static string? ArtifactType(PdfLetter letter) =>
        IsArtifact(letter) ? (letter.MarkedContent!.Properties?.Get("Type") as PdfName)?.Value : null;

    /// <summary>
    ///     Gets the artifact subtype of a glyph, for example <c>Header</c> or <c>Footer</c>.
    /// </summary>
    /// <param name="letter">The glyph.</param>
    /// <returns>The subtype, or <see langword="null"/> when there is none.</returns>
    public static string? ArtifactSubtype(PdfLetter letter) =>
        IsArtifact(letter) ? (letter.MarkedContent!.Properties?.Get("Subtype") as PdfName)?.Value : null;

    /// <summary>
    ///     Gets the fill color of a glyph as components from 0 through 255.
    /// </summary>
    /// <param name="letter">The glyph.</param>
    /// <returns>The red, green, and blue components rounded to whole numbers.</returns>
    public static (int Red, int Green, int Blue) Color(PdfLetter letter)
    {
        var values = letter.FillColor.GetValues();
        return ((int)Math.Round(values[0] * 255), (int)Math.Round(values[1] * 255), (int)Math.Round(values[2] * 255));
    }

    /// <summary>
    ///     Reads the logical structure of the file.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>All elements of the structure, depth first, in reading order.</returns>
    public static IReadOnlyList<PdfLogicalElement> Structure(PdfReadback pdf) =>
        PdfLogicalStructure.Read(pdf.Document, null, TestContext.Current.CancellationToken)
            .EnumerateElements()
            .ToList();

    /// <summary>
    ///     Reads the pages that the structure says have letters in no element and in no artifact.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The number of letters that are neither tagged nor artifacts, summed over all pages.</returns>
    public static int UntaggedLetterCount(PdfReadback pdf) =>
        PdfLogicalStructure.Read(pdf.Document, null, TestContext.Current.CancellationToken)
            .Pages.Sum(page => page.UnreferencedLetters.Count);

    /// <summary>
    ///     Gets the text of a structure element with the white space folded to single spaces.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The folded text of the element and its descendants.</returns>
    public static string FoldedText(PdfLogicalElement element) => PdfReadback.Fold(element.GetText());

    /// <summary>
    ///     Gets the standard type of an element, such as <c>P</c> or <c>LI</c>.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The type, or an empty string when there is none.</returns>
    public static string TypeOf(PdfLogicalElement element) => element.StandardType?.Value ?? string.Empty;
}
