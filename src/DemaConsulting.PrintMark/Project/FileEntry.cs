using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.PrintMark.Highlighting;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     The type of a file that a part lists: how its content joins the document.
/// </summary>
internal enum FileKind
{
    /// <summary>Markdown, parsed as blocks (a file with a heading starts a section).</summary>
    Markdown,

    /// <summary>Source code, shown as a highlighted listing.</summary>
    Code,

    /// <summary>Preformatted text, shown as a listing that is not highlighted.</summary>
    Text,

    /// <summary>A picture (a raster image, SVG, a PDF page, a diagram, or a model), shown as a figure.</summary>
    Figure
}

/// <summary>
///     What the file list of a part says about one entry: the type (when written), the options of the listing or the figure,
///     and where the entry stands in the project file, so that every problem found later names that line.
/// </summary>
/// <remarks>
///     A plain entry (a path as text) has no options; a map entry (<c>{path: ..., as: ..., lines: ...}</c>) has them.
///     The type is <see langword="null"/> when the extension of the file decides (see <see cref="FileKinds.Of"/>).
/// </remarks>
/// <param name="Kind">The type that <c>as</c> names, or <see langword="null"/> to take it from the extension.</param>
/// <param name="Language">The language of a code file (<c>language</c>), or <see langword="null"/> for the one of the extension.</param>
/// <param name="Lines">The ranges of <c>lines</c>, or <see langword="null"/> for the whole file.</param>
/// <param name="Caption">The caption (<c>caption</c>), or <see langword="null"/>.</param>
/// <param name="Label">The cross-reference label (<c>label</c>) such as <c>lst:parser</c>, or <see langword="null"/>.</param>
/// <param name="LineNumbers">Whether the lines of a listing are numbered (<c>line-numbers</c>).</param>
/// <param name="Start">The number of the first line of a listing (<c>start</c>), or <see langword="null"/> for 1.</param>
/// <param name="Highlight">The lines of a listing that stand out (<c>highlight</c>), as numbered on the page.</param>
/// <param name="Width">The width of a figure (<c>width</c>), or <see langword="null"/> for the natural size.</param>
/// <param name="Alt">The alternative text of a figure (<c>alt</c>), or <see langword="null"/>.</param>
/// <param name="Dpi">The resolution of a figure that is a page (<c>dpi</c>), or <see langword="null"/>.</param>
/// <param name="Source">The project file that has the entry, for diagnostics; <see langword="null"/> when the entry is not from a file.</param>
/// <param name="Line">The one-based line of the entry in <paramref name="Source"/>, or <see langword="null"/>.</param>
internal sealed record FileEntry(
    FileKind? Kind = null,
    string? Language = null,
    IReadOnlyList<LineRange>? Lines = null,
    string? Caption = null,
    string? Label = null,
    bool LineNumbers = false,
    int? Start = null,
    IReadOnlyList<LineRange>? Highlight = null,
    Length? Width = null,
    string? Alt = null,
    double? Dpi = null,
    string? Source = null,
    int? Line = null)
{
    /// <summary>
    ///     Gets the entry that stands for a file that is Markdown whatever its extension: an input of a Pandoc defaults file
    ///     or of a list of Markdown files.
    /// </summary>
    public static FileEntry Markdown { get; } = new(FileKind.Markdown);

    /// <summary>
    ///     Makes the entries of a list of files that are all Markdown.
    /// </summary>
    /// <param name="paths">The paths (or patterns) as written in the list.</param>
    /// <returns>The entries by path; a path that is listed twice has one.</returns>
    public static Dictionary<string, FileEntry> MarkdownEntries(IEnumerable<string> paths)
    {
        var entries = new Dictionary<string, FileEntry>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            entries.TryAdd(path, Markdown);
        }

        return entries;
    }
}

/// <summary>
///     The types of file that a part can list and what decides the type: the <c>as</c> key of an entry, else the
///     extension of the file.
/// </summary>
/// <remarks>
///     <para>
///         <b>Extension map.</b> Code: <c>.cs .c .cpp .h .hpp .py .ps1 .sh .vhd .vhdl .js .ts .sql</c>, with the language of
///         the extension; data shown as code: <c>.json .yaml .xml</c>; preformatted text: <c>.log .out</c>; figures: every
///         extension that CanvasNet draws (<c>.png .jpg .jpeg .gif .bmp .tif .tiff .jp2 .svg .pdf .pptx .vsdx .vsdm .scad
///         .mmd .puml .vl.json .mml</c>). Everything else, including <c>.md</c>, <c>.markdown</c>, <c>.txt</c>, and an
///         unknown extension, is Markdown, as it was before types existed.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class FileKinds
{
    /// <summary>
    ///     The language of each extension that is shown as code.
    /// </summary>
    private static readonly Dictionary<string, string> CodeLanguages = new(StringComparer.Ordinal)
    {
        [".cs"] = "csharp",
        [".c"] = "c",
        [".cpp"] = "cpp",
        [".h"] = "c",
        [".hpp"] = "cpp",
        [".py"] = "python",
        [".ps1"] = "powershell",
        [".sh"] = "shell",
        [".vhd"] = "vhdl",
        [".vhdl"] = "vhdl",
        [".js"] = "javascript",
        [".ts"] = "typescript",
        [".sql"] = "sql",
        [".json"] = "json",
        [".yaml"] = "yaml",
        [".xml"] = "xml"
    };

    /// <summary>
    ///     The extensions that are shown as preformatted text.
    /// </summary>
    private static readonly HashSet<string> TextExtensions = new(StringComparer.Ordinal) { ".log", ".out" };

    /// <summary>
    ///     The extensions that CanvasNet draws.
    /// </summary>
    private static readonly HashSet<string> FigureExtensions = new(CanvasNetViewer.Extensions, StringComparer.Ordinal);

    /// <summary>
    ///     Gets the extension of a path in lower case, with <c>.vl.json</c> counting as one.
    /// </summary>
    /// <param name="path">The path or file name.</param>
    /// <returns>The extension with the dot; empty when the path has none.</returns>
    public static string ExtensionOf(string path)
    {
        var lower = path.ToLowerInvariant();
        return lower.EndsWith(".vl.json", StringComparison.Ordinal) ? ".vl.json" : Path.GetExtension(lower);
    }

    /// <summary>
    ///     Gets the type that the extension of a path gives.
    /// </summary>
    /// <param name="path">The path or file name (or a pattern, whose extension counts).</param>
    /// <returns>The type; <see cref="FileKind.Markdown"/> for an extension with no other meaning.</returns>
    public static FileKind Of(string path)
    {
        var extension = ExtensionOf(path);
        if (FigureExtensions.Contains(extension))
        {
            return FileKind.Figure;
        }

        if (CodeLanguages.ContainsKey(extension))
        {
            return FileKind.Code;
        }

        return TextExtensions.Contains(extension) ? FileKind.Text : FileKind.Markdown;
    }

    /// <summary>
    ///     Gets the language that the extension of a path gives to a code file.
    /// </summary>
    /// <param name="path">The path or file name.</param>
    /// <returns>The language, or <see langword="null"/> when the extension has none (the listing is plain).</returns>
    public static string? LanguageOf(string path) =>
        CodeLanguages.GetValueOrDefault(ExtensionOf(path));

    /// <summary>
    ///     Reads the name of a type as written after <c>as</c>.
    /// </summary>
    /// <param name="text">The text, in lower case or not.</param>
    /// <param name="kind">Receives the type.</param>
    /// <returns><see langword="true"/> for <c>markdown</c>, <c>code</c>, <c>text</c>, and <c>figure</c>.</returns>
    public static bool TryParse(string text, out FileKind kind)
    {
        switch (text)
        {
            case "markdown":
                kind = FileKind.Markdown;
                return true;
            case "code":
                kind = FileKind.Code;
                return true;
            case "text":
                kind = FileKind.Text;
                return true;
            case "figure":
                kind = FileKind.Figure;
                return true;
            default:
                kind = FileKind.Markdown;
                return false;
        }
    }

    /// <summary>
    ///     Gets the name of a type as written after <c>as</c>.
    /// </summary>
    /// <param name="kind">The type.</param>
    /// <returns>The name in lower case.</returns>
    public static string NameOf(FileKind kind) => kind switch
    {
        FileKind.Code => "code",
        FileKind.Text => "text",
        FileKind.Figure => "figure",
        _ => "markdown"
    };

    /// <summary>
    ///     Tells whether a language name is one that the highlighter knows or a name for plain text.
    /// </summary>
    /// <param name="language">The language as written.</param>
    /// <returns><see langword="true"/> when the language is known.</returns>
    public static bool IsKnownLanguage(string language) => CodeHighlighter.IsKnown(language);
}
