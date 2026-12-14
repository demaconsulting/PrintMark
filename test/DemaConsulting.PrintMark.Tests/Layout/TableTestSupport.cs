using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Shared helpers for the table tests: Markdown in, model, layout, or finished PDF file out, with a theme from YAML.
/// </summary>
internal static class TableTestSupport
{
    /// <summary>
    ///     Parses Markdown text as the source <c>t.md</c>.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The parse result.</returns>
    public static ParseResult Parse(string markdown) => MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]);

    /// <summary>
    ///     Parses Markdown text that holds exactly one table and returns it.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The table.</returns>
    public static TableBlock Table(string markdown) => Parse(markdown).Document.Blocks.OfType<TableBlock>().Single();

    /// <summary>
    ///     Binds a theme from YAML text on top of the built-in theme.
    /// </summary>
    /// <param name="yaml">The YAML of the theme without the version line.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The theme.</returns>
    public static Theme BindTheme(string yaml, out List<Diagnostic> diagnostics)
    {
        diagnostics = [];
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
    }

    /// <summary>
    ///     Lays out Markdown text.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The layout.</returns>
    public static PageLayout Layout(string markdown, Theme? theme = null) =>
        Paginator.Paginate(Parse(markdown).Document, theme ?? LayoutTestSupport.DefaultTheme(), FontLibrary.Default, "Test");

    /// <summary>
    ///     Renders Markdown text to a PDF file and reads it back.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The file read back.</returns>
    public static PdfReadback Pdf(string markdown, Theme? theme = null)
    {
        var layout = Layout(markdown, theme);
        return RenderingTestSupport.Render(layout, out _, new RenderSettings("Test", null, null, [], "en-US", null, false));
    }

    /// <summary>
    ///     Writes a pipe table of a number of rows with three columns, the middle one with text that wraps.
    /// </summary>
    /// <param name="rows">The number of body rows.</param>
    /// <returns>The table in Markdown.</returns>
    public static string Rows(int rows)
    {
        var text = new System.Text.StringBuilder("| ID | Description | Result |\n|---|---|---|\n");
        for (var i = 1; i <= rows; i++)
        {
            var description = $"Row {i} " + LayoutTestSupport.Words(4);
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"| R{i} | {description} | ok{i} |\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the content lines of a page that lie inside a vertical band, in drawing order.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The lines of content text.</returns>
    public static IReadOnlyList<PlacedText> Lines(Page page) => LayoutTestSupport.ContentOf(page);
}
