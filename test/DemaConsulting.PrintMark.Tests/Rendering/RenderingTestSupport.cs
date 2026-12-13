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
    public static readonly PageSetup Setup = new(612, 792, new Margins(72, 72, 72, 72));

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
        return new PlacedText(new Box(left, top, right - left, height), top + 12, runs, extraSpace, role, node);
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
        new(new Box(first.X, line.Bounds.Y, last.X + last.Width - first.X, line.Bounds.Height), link);

    /// <summary>
    ///     Creates a layout from pages of items.
    /// </summary>
    /// <param name="pages">The items of each page, in drawing order.</param>
    /// <returns>The layout.</returns>
    public static PageLayout Layout(params PlacedItem[][] pages) =>
        new(Setup, pages.Select((items, i) => new Page(i + 1, items)).ToList(), []);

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
