using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DemaConsulting.CanvasNet.Files;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.CanvasNet.Viewer.Imaging;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     What an export of a diagram to SVG gave: the SVG, a source error, or the reason that nothing could be exported.
/// </summary>
/// <param name="Svg">The SVG text, or <see langword="null"/> when nothing was exported.</param>
/// <param name="Width">The natural width of the picture in pixels (the width of its pixel drawing), when exported.</param>
/// <param name="Height">The natural height of the picture in pixels, when exported.</param>
/// <param name="Notes">The notes of the renderer that do not stop the picture from being used.</param>
/// <param name="Problem">The problem with the source (a syntax error in the diagram), or <see langword="null"/>.</param>
/// <param name="Reason">Why the diagram was not exported although its source may be fine, worded to complete "is drawn as pixels, not as vectors: ...".</param>
internal sealed record SvgExportResult(
    string? Svg,
    int Width,
    int Height,
    IReadOnlyList<string> Notes,
    PictureProblem? Problem,
    string Reason)
{
    /// <summary>
    ///     Creates the result of a successful export.
    /// </summary>
    /// <param name="svg">The SVG text.</param>
    /// <param name="width">The natural width in pixels.</param>
    /// <param name="height">The natural height in pixels.</param>
    /// <param name="notes">The notes of the renderer.</param>
    /// <returns>The result.</returns>
    public static SvgExportResult Exported(string svg, int width, int height, IReadOnlyList<string> notes) =>
        new(svg, width, height, notes, null, string.Empty);

    /// <summary>
    ///     Creates the result for a diagram whose source CanvasNet refuses.
    /// </summary>
    /// <param name="problem">The problem, with the diagnostic code that reports it.</param>
    /// <returns>The result.</returns>
    public static SvgExportResult SourceError(PictureProblem problem) => new(null, 0, 0, [], problem, string.Empty);

    /// <summary>
    ///     Creates the result for a diagram that cannot be exported here, so that it is drawn as pixels.
    /// </summary>
    /// <param name="reason">Why it cannot be exported.</param>
    /// <returns>The result.</returns>
    public static SvgExportResult Unavailable(string reason) => new(null, 0, 0, [], null, reason);
}

/// <summary>
///     A data file of a chart whose bytes the library has already read through the file scope of the compile, to be given to
///     the renderer in its private scratch folder under a name that the chart now uses.
/// </summary>
/// <param name="Name">The file name in the scratch folder, without a folder (for example <c>data0.csv</c>).</param>
/// <param name="Bytes">The bytes that the file scope allowed to be read.</param>
internal sealed record ChartFile(string Name, byte[] Bytes);

/// <summary>
///     Exports a diagram (Mermaid, PlantUML, Vega-Lite) to SVG text, which is what makes a vector drawing of it possible.
/// </summary>
/// <remarks>
///     <para>
///         This is the one place that knows how to get SVG out of CanvasNet. The version of CanvasNet that PrintMark uses
///         writes SVG for a diagram only through its viewer operation that reads a file and writes a file, so the source is
///         written to a private scratch folder, exported with file access confined to that folder, read back, and the folder
///         is deleted. When CanvasNet offers the SVG in memory, this class is the only code that changes.
///     </para>
///     <para>
///         The scratch folder is part of the tool, not content of the document: PrintMark always has access to the folder it
///         creates, whatever the file scope of the compile (none, one that confines file access, or a trusted one), so a
///         diagram is a vector drawing under every scope. A scratch folder that
///         cannot be created or written, or any failure of the export that is not a mistake in the diagram, gives a result
///         with the reason instead of an error, because the pixels are a complete way to draw the same picture (the caller
///         reports it as the warning <c>PM0038</c>).
///     </para>
///     <para>
///         CanvasNet itself stays confined to the scratch folder and reads nothing else, whatever the diagram names. The one
///         file that a diagram may name, the data file of a Vega-Lite chart, is not read by CanvasNet: the caller reads it
///         through the file scope (<see cref="ChartDataPaths"/>), which decides on the file that is really opened (roots, link
///         mode, links, and races), and this class only copies the approved bytes into the scratch folder next to the chart.
///     </para>
///     <para>
///         The messages never contain the name of the scratch folder (it is random): the path of the input is replaced by the
///         logical name <c>picture.mmd</c> (or the extension of the source) that the pixel drawing uses too, so that a
///         diagram with a mistake gives the same message on both routes and on every run.
///     </para>
/// </remarks>
internal static class CanvasNetSvgExport
{
    /// <summary>
    ///     The name that the picture has in messages: the file name of the source in the scratch folder, without its folder.
    /// </summary>
    private const string LogicalName = "picture";

    /// <summary>
    ///     Exports a diagram to SVG.
    /// </summary>
    /// <remarks>
    ///     Nothing is thrown for the content of the diagram or for the file system: the result tells what happened. The scratch
    ///     folder exists only for the duration of the call. The method is safe for concurrent use (every call has its own folder).
    /// </remarks>
    /// <param name="source">The bytes of the diagram text.</param>
    /// <param name="extension">The extension that names the kind of diagram (<c>.mmd</c>, <c>.puml</c>, <c>.vl.json</c>), with the dot.</param>
    /// <param name="files">The data files of a chart that the file scope allowed to be read, written next to the source, or <see langword="null"/> for none.</param>
    /// <returns>The SVG with the natural size, a problem with the source, or the reason that the diagram is not exported.</returns>
    public static SvgExportResult Export(byte[] source, string extension, IReadOnlyList<ChartFile>? files = null)
    {
        ScratchDirectory? scratch = null;
        try
        {
            scratch = ScratchDirectory.Create("pm_vec_");
            var fileName = LogicalName + extension;
            var inputPath = scratch.Write(fileName, source);
            foreach (var file in files ?? [])
            {
                scratch.Write(file.Name, file.Bytes);
            }

            var outputPath = scratch.PathOf("out.svg");

            // Everything CanvasNet may touch is the scratch folder, whatever the diagram asks for
            var policy = FileAccessPolicy.UnderRoots(scratch.Path);
            var info = SourceLoader.Probe(inputPath, policy);
            var result = ImageRenderer.Execute(info, new RenderRequest(outputPath) { Source = new SourceOptions { FileAccess = policy } });
            if (result.Pages.Count != 1)
            {
                return SvgExportResult.Unavailable("the diagram has more than one page");
            }

            var page = result.Pages[0];
            var svg = scratch.Scope.ReadAllText("out.svg");
            var width = (int)Math.Round((double)page.Result.Width);
            var height = (int)Math.Round((double)page.Result.Height);
            return SvgExportResult.Exported(svg, width, height, [.. page.Diagnostics.Select(note => note.Message)]);
        }
        catch (ViewerException ex) when (ex.Code.EndsWith("-error", StringComparison.Ordinal))
        {
            // A mistake in the diagram: reported like the pixel route reports it, with the logical name for the file
            return SvgExportResult.SourceError(new PictureProblem(
                DiagnosticCodes.DiagramRenderFailed,
                ImageLibrary.Describe(true, ex, scratch?.Path)));
        }
        catch (Exception ex) when (ex is ViewerException or IOException or UnauthorizedAccessException or NotSupportedException
            or PathException or InvalidOperationException or ArgumentException)
        {
            // The route failed, not the diagram: the pixel drawing decides whether the diagram is fine
            return SvgExportResult.Unavailable($"the scratch export of the diagram failed ({ex.GetType().Name})");
        }
        finally
        {
            scratch?.Dispose();
        }
    }
}

/// <summary>
///     What reading the data files of a Vega-Lite chart gave: the chart with its addresses pointing at the files that come
///     with it, the files, or the problem that stopped the reading.
/// </summary>
/// <param name="Json">The bytes of the chart, changed only when an address was.</param>
/// <param name="Files">The data files that the file scope allowed to be read, named as the chart now names them.</param>
/// <param name="Problem">The message of the problem (a refused, missing, or unreadable file), or <see langword="null"/>.</param>
internal sealed record ChartSource(byte[] Json, IReadOnlyList<ChartFile> Files, string? Problem);

/// <summary>
///     Finds the data files that a Vega-Lite chart names (<c>"data": {"url": "data.csv"}</c>), reads each through the file
///     scope of the compile, and makes the chart name the copies that travel with it.
/// </summary>
/// <remarks>
///     <para>
///         A chart is rendered from a copy of its text, where a relative address would be looked for in the wrong place, and
///         the renderer must read no file of the caller. Each local address (relative to the folder of the chart, the Markdown
///         file for a fenced chart, or rooted, or a <c>file:</c> address) is therefore read here, with
///         <see cref="Scope.TryReadAllBytes"/>, which opens the file and decides on what was really opened (roots, link mode,
///         links, junctions, hard links, and a link swapped in during the check), exactly as for the images of a document. The
///         approved bytes are handed on under a plain name (<c>data0.csv</c>) that the chart then uses, and a refusal is a
///         problem whose message names the confinement. The renderer itself never receives a path outside its scratch folder.
///     </para>
///     <para>
///         Remote addresses (<c>http:</c>, <c>https:</c>), <c>data:</c> addresses, and inline data (<c>values</c>) are left
///         as written, and a source that is not valid JSON is left for the renderer to report.
///     </para>
/// </remarks>
internal static class ChartDataPaths
{
    /// <summary>
    ///     Reads the data files of a chart through the file scope and rewrites the chart to name the copies.
    /// </summary>
    /// <param name="source">The bytes of the chart.</param>
    /// <param name="folder">The folder that relative addresses start from, as the scope names it (relative to its base folder or rooted).</param>
    /// <param name="scope">The file scope of the compile, or <see langword="null"/> for none (no data file may be read).</param>
    /// <returns>The chart with its files, or the problem.</returns>
    public static ChartSource Anchor(byte[] source, string folder, Scope? scope)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(source, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException)
        {
            return new ChartSource(source, [], null);
        }

        var state = new State(folder, scope);
        Visit(root, state);
        if (state.Problem is not null)
        {
            return new ChartSource(source, [], state.Problem);
        }

        return state.Files.Count == 0
            ? new ChartSource(source, [], null)
            : new ChartSource(Encoding.UTF8.GetBytes(root!.ToJsonString()), state.Files, null);
    }

    /// <summary>
    ///     Walks the chart and replaces the local <c>url</c> of every <c>data</c> object by the name of a copy.
    /// </summary>
    private static void Visit(JsonNode? node, State state)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, child) in obj.ToList())
                {
                    if (state.Problem is not null)
                    {
                        return;
                    }

                    if (name == "values")
                    {
                        // Inline data: a field that happens to be called url is not an address
                        continue;
                    }

                    if (name == "data" && child is JsonObject data && data["url"] is JsonValue url && url.TryGetValue<string>(out var address)
                        && state.TryCopy(address, out var copy))
                    {
                        data["url"] = copy;
                    }

                    Visit(child, state);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    Visit(child, state);
                }

                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     The state of one chart: the files read so far and the first problem.
    /// </summary>
    private sealed class State(string folder, Scope? scope)
    {
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets the data files read so far.
        /// </summary>
        public List<ChartFile> Files { get; } = [];

        /// <summary>
        ///     Gets the message of the first problem, or <see langword="null"/>.
        /// </summary>
        public string? Problem { get; private set; }

        /// <summary>
        ///     Reads the file that an address names through the scope.
        /// </summary>
        /// <param name="address">The address as written in the chart.</param>
        /// <param name="copy">Receives the name of the copy that the chart uses instead.</param>
        /// <returns><see langword="true"/> when the address is a local file that was read; <see langword="false"/> for an address that is left as written or when a problem was found (see <see cref="Problem"/>).</returns>
        public bool TryCopy(string address, out string copy)
        {
            copy = string.Empty;
            if (!TryLocalPath(address, out var path))
            {
                return false;
            }

            if (_names.TryGetValue(path, out var known))
            {
                copy = known;
                return true;
            }

            if (scope is null)
            {
                Fail(address, "the library has no file scope, so file access is confined and no data file may be read", "compile a file or a project, or write the data of the chart inline (data.values)");
                return false;
            }

            byte[]? bytes;
            try
            {
                if (!scope.TryFileExists(path, out var exists, out var existsDecision))
                {
                    Fail(address, $"file access is confined by the file scope: {Sentence(existsDecision.Message)}", Hint(existsDecision));
                    return false;
                }

                if (!exists)
                {
                    Fail(address, $"the file was not found (looked at '{path}')", null);
                    return false;
                }

                if (!scope.TryReadAllBytes(path, out bytes, out var readDecision))
                {
                    Fail(address, $"file access is confined by the file scope: {Sentence(readDecision.Message)}", Hint(readDecision));
                    return false;
                }
            }
            catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
            {
                Fail(address, $"the file cannot be read: {Sentence(ex.Message)}", null);
                return false;
            }

            var name = "data" + Files.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + ExtensionOf(path);
            Files.Add(new ChartFile(name, bytes));
            _names[path] = name;
            copy = name;
            return true;
        }

        private static string Sentence(string text) => text.Trim().TrimEnd('.');

        private static string? Hint(PathDecision decision) =>
            string.IsNullOrWhiteSpace(decision.Hint)
                ? "put the file inside an allowed root (--allow-root) or write the data of the chart inline (data.values)"
                : decision.Hint;

        private static string ExtensionOf(string path)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            return extension.All(c => char.IsAsciiLetterOrDigit(c) || c == '.') ? extension : string.Empty;
        }

        private void Fail(string address, string reason, string? hint) =>
            Problem = $"The diagram cannot be drawn: the data file '{address}' cannot be read: {reason}." + (hint is null ? string.Empty : $" {char.ToUpperInvariant(hint[0])}{hint[1..]}.");

        /// <summary>
        ///     Makes the path of a local address, as the scope names it.
        /// </summary>
        private bool TryLocalPath(string address, out string path)
        {
            path = string.Empty;
            if (string.IsNullOrWhiteSpace(address) || address.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (address.Contains("://", StringComparison.Ordinal))
            {
                // A file: address is a local file; any other scheme (http, https) is left for the renderer, which fetches nothing
                if (address.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.IsFile)
                {
                    path = FsPath.ToForwardSlashes(uri.LocalPath);
                    return true;
                }

                return false;
            }

            try
            {
                path = Path.IsPathRooted(address) ? address : FsPath.Join(folder, address);
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException or PathException)
            {
                Fail(address, $"the address is not a valid path ({Sentence(ex.Message)})", null);
                return false;
            }
        }
    }
}
