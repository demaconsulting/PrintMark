using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Tests.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     The kind of file scope that the image library of a <see cref="FigureWorkspace"/> has.
/// </summary>
internal enum WorkspaceScope
{
    /// <summary>
    ///     A trusted scope over the scratch folder: nothing is confined, and diagrams are exported as vectors.
    /// </summary>
    Trusted,

    /// <summary>
    ///     A scope that confines file access to the scratch folder (link mode within).
    /// </summary>
    Contained,

    /// <summary>
    ///     A scope that confines file access to the scratch folder and allows no link at all (link mode block).
    /// </summary>
    Block,
    /// <summary>
    ///     No scope: the library reads no file.
    /// </summary>
    None
}

/// <summary>
///     Reads the glyphs that an embedded TrueType font subset really holds, so that a test can compare them with the glyphs
///     that the pages draw.
/// </summary>
internal static class EmbeddedFontReadback
{
    /// <summary>
    ///     Gets the glyph numbers that an embedded font program has an outline for (the glyph <c>.notdef</c> and the glyphs
    ///     without outline, such as the space, are not in the set).
    /// </summary>
    /// <param name="program">The font program, as the bytes of a TrueType file.</param>
    /// <returns>The numbers of the glyphs that have an outline.</returns>
    public static IReadOnlySet<int> GlyphsWithOutline(byte[] program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var tables = new Dictionary<string, (int Offset, int Length)>(StringComparer.Ordinal);
        var tableCount = U16(program, 4);
        for (var i = 0; i < tableCount; i++)
        {
            var entry = 12 + (16 * i);
            tables[System.Text.Encoding.ASCII.GetString(program, entry, 4)] = ((int)U32(program, entry + 8), (int)U32(program, entry + 12));
        }

        var glyphCount = U16(program, tables["maxp"].Offset + 4);
        var longOffsets = U16(program, tables["head"].Offset + 50) == 1;
        var loca = tables["loca"].Offset;
        long Location(int glyph) => longOffsets ? U32(program, loca + (4 * glyph)) : 2L * U16(program, loca + (2 * glyph));

        var glyphs = new HashSet<int>();
        for (var glyph = 1; glyph < glyphCount; glyph++)
        {
            // A glyph that the subset dropped has an empty range in the location table
            if (Location(glyph + 1) > Location(glyph))
            {
                glyphs.Add(glyph);
            }
        }

        return glyphs;
    }

    /// <summary>
    ///     Reads the glyphs that the pages of a file draw and the glyphs that each embedded font holds, by font.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>For each font (by its name with the subset tag) the glyph numbers drawn with a visible character and the glyph numbers with an outline in the embedded program.</returns>
    public static IReadOnlyDictionary<string, (IReadOnlySet<int> Drawn, IReadOnlySet<int> Embedded)> ByFont(PdfReadback pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        var result = new Dictionary<string, (IReadOnlySet<int>, IReadOnlySet<int>)>(StringComparer.Ordinal);
        foreach (var group in Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Letters).GroupBy(letter => letter.FontName, StringComparer.Ordinal))
        {
            var drawn = group.Where(letter => !string.IsNullOrWhiteSpace(letter.Text)).Select(letter => letter.GlyphId ?? -1).ToHashSet();
            var program = group.First().Font.Program!.GetData(pdf.Document);
            result[group.Key] = (drawn, GlyphsWithOutline(program));
        }

        return result;
    }

    private static int U16(byte[] data, int offset) => (data[offset] << 8) | data[offset + 1];

    private static long U32(byte[] data, int offset) => ((long)U16(data, offset) << 16) | (uint)U16(data, offset + 2);
}

/// <summary>
///     A scratch folder with image files, and the ways to lay out and render Markdown that refers to them: shared by the
///     figure tests so that each test shows only the Markdown and what it expects.
/// </summary>
internal sealed class FigureWorkspace : IDisposable
{
    /// <summary>
    ///     The name of the Markdown source of the test documents.
    /// </summary>
    public const string Source = "doc.md";

    /// <summary>
    ///     A small SVG picture, 200 by 100 pixels.
    /// </summary>
    public const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#2060c0\"/><circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/></svg>";

    /// <summary>
    ///     An SVG picture that has a pattern, which cannot be drawn as vectors, so that it is drawn as pixels.
    /// </summary>
    public const string PatternSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><pattern id=\"g\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#2060c0\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/><circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/></svg>";

    /// <summary>
    ///     A small picture in the style of the design views that sysml2tools renders: two nodes (a plain and a rounded
    ///     rectangle with centered, middle-aligned text), a dependency line between them with a filled arrowhead marker and a
    ///     label with a flat white background filter on top of the line, and a line with a hollow diamond marker. It is drawn
    ///     as vectors with markers and the label filter.
    /// </summary>
    public const string DesignViewSvg =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300.00\" height=\"160.00\" viewBox=\"0 0 300.00 160.00\">"
        + "<defs>"
        + "<marker id=\"line-end-filled-arrow\" markerWidth=\"10.165175\" markerHeight=\"7\" refX=\"10.165175\" refY=\"3.5\" orient=\"auto\"><polygon points=\"0 0, 10 3.5, 0 7\" fill=\"#000000\" stroke=\"#000000\" stroke-width=\"1.00\" stroke-linejoin=\"bevel\"/></marker>"
        + "<marker id=\"line-end-hollow-diamond\" markerWidth=\"14\" markerHeight=\"8\" refX=\"13.27735\" refY=\"4\" orient=\"auto\"><polygon points=\"1 4, 7 0, 13 4, 7 8\" fill=\"#FFFFFF\" stroke=\"#000000\" stroke-width=\"1.00\" stroke-linejoin=\"bevel\"/></marker>"
        + "<filter id=\"label-bg\" x=\"-0.05\" y=\"-0.05\" width=\"1.1\" height=\"1.1\"><feFlood flood-color=\"#FFFFFF\"/><feComposite in=\"SourceGraphic\" operator=\"over\"/></filter>"
        + "</defs>"
        + "<rect x=\"20.00\" y=\"20.00\" width=\"120.00\" height=\"40.00\" fill=\"#FFFFFF\" stroke=\"#000000\" stroke-width=\"1.00\"/>"
        + "<text x=\"80.00\" y=\"40.00\" font-family=\"Noto Sans, sans-serif\" font-size=\"14.00\" fill=\"#000000\" text-anchor=\"middle\" dominant-baseline=\"middle\">Left node</text>"
        + "<rect x=\"160.00\" y=\"100.00\" width=\"120.00\" height=\"40.00\" fill=\"#FFFFFF\" stroke=\"#000000\" stroke-width=\"1.00\" rx=\"8.00\" ry=\"8.00\"/>"
        + "<text x=\"220.00\" y=\"120.00\" font-family=\"Noto Sans, sans-serif\" font-size=\"14.00\" fill=\"#000000\" text-anchor=\"middle\" dominant-baseline=\"middle\">Right node</text>"
        + "<path d=\"M 80.00 60.00 L 80.00 120.00 L 160.00 120.00\" fill=\"none\" stroke=\"#000000\" stroke-width=\"1.00\" stroke-dasharray=\"4 3\" marker-end=\"url(#line-end-filled-arrow)\"/>"
        + "<text x=\"80.00\" y=\"90.00\" font-family=\"Noto Sans, sans-serif\" font-size=\"12.00\" fill=\"#000000\" text-anchor=\"middle\" dominant-baseline=\"middle\" filter=\"url(#label-bg)\">\u00AB" + "depend\u00BB</text>"
        + "<path d=\"M 140.00 40.00 L 220.00 40.00 L 220.00 100.00\" fill=\"none\" stroke=\"#000000\" stroke-width=\"1.00\" marker-end=\"url(#line-end-hollow-diamond)\"/>"
        + "</svg>";

    private readonly ScratchDirectory _scratch = ScratchDirectory.Create("printmark_test_");

    private readonly Scope? _contained;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FigureWorkspace"/> class with a trusted scope over the scratch folder.
    /// </summary>
    /// <param name="resourceFolders">The resource folders of the project, relative to the scratch folder.</param>
    public FigureWorkspace(params string[] resourceFolders)
        : this(WorkspaceScope.Trusted, resourceFolders)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="FigureWorkspace"/> class with the kind of file scope that the image
    ///     library has.
    /// </summary>
    /// <param name="kind">The kind of scope of the image library.</param>
    /// <param name="resourceFolders">The resource folders of the project, relative to the scratch folder.</param>
    public FigureWorkspace(WorkspaceScope kind, params string[] resourceFolders)
    {
        if (kind is WorkspaceScope.Contained or WorkspaceScope.Block)
        {
            _contained = Scope.Contained(_scratch.Path, [_scratch.Path], kind == WorkspaceScope.Block ? LinkMode.Block : LinkMode.Within);
        }

        Library = kind == WorkspaceScope.None
            ? ImageLibrary.None
            : new ImageLibrary(_contained ?? _scratch.Scope, resourceFolders);
    }

    /// <summary>
    ///     Gets the image library over the scratch folder.
    /// </summary>
    public ImageLibrary Library { get; }

    /// <summary>
    ///     Gets the scope over the scratch folder: a trusted scope (<c>IsContained</c> is false), the kind the command-line tool
    ///     uses by default, so diagrams are drawn as vectors through it.
    /// </summary>
    public Scope Scope => _scratch.Scope;

    /// <summary>
    ///     Writes a file into the scratch folder.
    /// </summary>
    /// <param name="path">The path relative to the folder.</param>
    /// <param name="bytes">The content.</param>
    public void Write(string path, byte[] bytes) => _scratch.Write(path, bytes);

    /// <summary>
    ///     Writes a text file into the scratch folder.
    /// </summary>
    /// <param name="path">The path relative to the folder.</param>
    /// <param name="text">The content.</param>
    public void WriteText(string path, string text) => _scratch.WriteText(path, text);

    /// <summary>
    ///     Gets the path of a file in the scratch folder.
    /// </summary>
    /// <param name="path">The path relative to the folder.</param>
    /// <returns>The path.</returns>
    public string PathOf(string path) => _scratch.PathOf(path);

    /// <inheritdoc/>
    public void Dispose()
    {
        _contained?.Dispose();
        _scratch.Dispose();
    }

    /// <summary>
    ///     Parses Markdown text as the source <see cref="Source"/>.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The parse result.</returns>
    public static ParseResult Parse(string markdown) => MarkdownParser.Parse([new MarkdownSource(Source, markdown)]);

    /// <summary>
    ///     Lays out Markdown text into rows, without pages.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The rows.</returns>
    public IReadOnlyList<FlowRow> Rows(string markdown, Theme? theme = null)
    {
        theme ??= LayoutTestSupport.DefaultTheme();
        return new BlockLayouter(theme, FontLibrary.Default, Library).Layout(Parse(markdown).Document);
    }

    /// <summary>
    ///     Lays out Markdown text on pages with the images of the workspace.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The layout; its diagnostics include the ones of the parser.</returns>
    public PageLayout Layout(string markdown, Theme? theme = null)
    {
        var parsed = Parse(markdown);
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test"));
        var layout = Paginator.Paginate(
            [new PartInput("body", 0, null, false, parsed.Document)],
            theme ?? LayoutTestSupport.DefaultTheme(),
            FontLibrary.Default,
            metadata,
            false,
            LayoutOptions.Default with { Images = Library });
        return layout;
    }

    /// <summary>
    ///     Renders Markdown text to a PDF file and reads it back.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="theme">The theme, or <see langword="null"/> for the built-in one.</param>
    /// <returns>The file read back.</returns>
    public PdfReadback Pdf(string markdown, Theme? theme = null) =>
        RenderingTestSupport.Render(Layout(markdown, theme), out _, new RenderSettings("Test", null, null, [], "en-US", null, false));

    /// <summary>
    ///     Compiles Markdown text through the public compiler with the scope of the workspace.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="result">Receives the diagnostics.</param>
    /// <returns>The bytes of the PDF file.</returns>
    public byte[] Compile(string markdown, out CompileResult result)
    {
        var options = new CompileOptions { CompressStreams = false, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), Title = "Test" };
        result = new PrintMarkCompiler(options).Compile([new MarkdownSource(Source, markdown)], _scratch.Scope, "out.pdf");
        return File.ReadAllBytes(_scratch.PathOf("out.pdf"));
    }

    /// <summary>
    ///     Gets the pictures that a layout places, in order.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The placed images with the number of the page they are on (zero-based).</returns>
    public static IReadOnlyList<(int Page, PlacedImage Image)> Images(PageLayout layout) =>
        layout.Pages
            .SelectMany((page, index) => page.Items.OfType<PlacedImage>().Select(image => (index, image)))
            .ToList();

    /// <summary>
    ///     Gets the content lines of a layout with the number of the page they are on and their top.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>The lines in reading order.</returns>
    public static IReadOnlyList<(int Page, PlacedText Line)> Lines(PageLayout layout) =>
        layout.Pages
            .SelectMany((page, index) => LayoutTestSupport.ContentOf(page).Select(line => (index, line)))
            .ToList();

    /// <summary>
    ///     Gets the number of embedded images (image objects) in a PDF file.
    /// </summary>
    /// <param name="pdf">The file read back.</param>
    /// <returns>The count.</returns>
    public static int ImageObjectCount(PdfReadback pdf) =>
        System.Text.RegularExpressions.Regex.Matches(pdf.Raw, @"/Subtype\s*/Image", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Count;
}
