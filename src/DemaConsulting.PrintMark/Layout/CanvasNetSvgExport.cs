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
///         CanvasNet itself stays confined: the policy that it renders under (see <see cref="ExportPolicy"/>) allows the
///         scratch folder, and for every other file asks the file scope of the compile (see <see cref="ContentPolicy"/>), so
///         the roots and the link mode of the compile apply to the data file of a chart exactly as they apply to an image;
///         with no file scope nothing outside the scratch folder may be read. The scope itself is never widened. The data
///         files that a chart names relative to its own folder are found through <see cref="ChartDataPaths"/>.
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
    ///     The viewer error code for a file that the policy refused.
    /// </summary>
    private const string FileAccessDenied = "file-access-denied";

    /// <summary>
    ///     Makes the policy that decides which files a diagram renderer may read for one export: the private scratch folder,
    ///     and then whatever the file scope of the compile allows.
    /// </summary>
    /// <remarks>
    ///     CanvasNet's <c>Combine</c> is an intersection and cannot add the scratch folder, so the policy is a delegate: a
    ///     request under the scratch folder is allowed, any other is put to <see cref="ContentPolicy"/>.
    /// </remarks>
    /// <param name="scratchPath">The path of the private scratch folder.</param>
    /// <param name="scope">The file scope of the compile, or <see langword="null"/> for none.</param>
    /// <returns>The policy.</returns>
    internal static FileAccessPolicy ExportPolicy(string scratchPath, Scope? scope)
    {
        var scratch = FileAccessPolicy.UnderRoots(scratchPath);
        var content = ContentPolicy(scope);
        return FileAccessPolicy.FromDelegate(
            "scratch-or-scope",
            request =>
            {
                var own = scratch.Check(request);
                return own.IsAllowed ? own : content.Check(request);
            });
    }

    /// <summary>
    ///     Makes the policy that lets a renderer read the files that the file scope of the compile allows to be read, and no
    ///     other: the question is put to the scope, so the roots and the link mode (<c>within</c>, <c>block</c>) apply exactly
    ///     as they do for the content of the document, and a refusal names the confinement.
    /// </summary>
    /// <param name="scope">The file scope of the compile, or <see langword="null"/> for none (no file may be read).</param>
    /// <returns>The policy.</returns>
    internal static FileAccessPolicy ContentPolicy(Scope? scope) =>
        FileAccessPolicy.FromDelegate(
            "file-scope",
            request =>
            {
                if (scope is null)
                {
                    return FileAccessDecision.Deny(
                        "the library has no file scope, so no file may be read (file access is confined)",
                        "compile a file or a project, or write the data of the chart inline (data.values)");
                }

                var decision = scope.Check(request.RequestedPath, ScopeAccess.Read);
                if (decision.IsAllowed)
                {
                    return FileAccessDecision.Allow;
                }

                return FileAccessDecision.Deny(
                    $"file access is confined by the file scope: {decision.Message.TrimEnd('.')}",
                    string.IsNullOrWhiteSpace(decision.Hint)
                        ? "put the file inside an allowed root (--allow-root) or write the data of the chart inline (data.values)"
                        : decision.Hint);
            });

    /// <summary>
    ///     Exports a diagram to SVG.
    /// </summary>
    /// <remarks>
    ///     Nothing is thrown for the content of the diagram or for the file system: the result tells what happened. The scratch
    ///     folder exists only for the duration of the call. The method is safe for concurrent use (every call has its own folder).
    /// </remarks>
    /// <param name="scope">The file scope of the compile, or <see langword="null"/> for none; it decides which files besides the scratch folder the renderer may read (the data file of a chart).</param>
    /// <param name="source">The bytes of the diagram text.</param>
    /// <param name="extension">The extension that names the kind of diagram (<c>.mmd</c>, <c>.puml</c>, <c>.vl.json</c>), with the dot.</param>
    /// <returns>The SVG with the natural size, a problem with the source, or the reason that the diagram is not exported.</returns>
    public static SvgExportResult Export(Scope? scope, byte[] source, string extension)
    {
        ScratchDirectory? scratch = null;
        try
        {
            scratch = ScratchDirectory.Create("pm_vec_");
            var fileName = LogicalName + extension;
            var inputPath = scratch.Write(fileName, source);
            var outputPath = scratch.PathOf("out.svg");

            // Everything CanvasNet may touch is the scratch folder; only a chart may also read what the file scope of the
            // compile permits (its data file), a Mermaid or PlantUML diagram reads nothing else (no include, no file)
            var policy = extension is ".vl" or ".vl.json" ? ExportPolicy(scratch.Path, scope) : FileAccessPolicy.UnderRoots(scratch.Path);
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
        catch (ViewerException ex) when (ex.Code.EndsWith("-error", StringComparison.Ordinal) || IsFileAccessDenied(ex))
        {
            // A mistake in the diagram, or a file that it names and the scope refuses: reported like the pixel route reports
            // it, with the logical name for the file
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

    /// <summary>
    ///     Determines whether a viewer exception is the refusal of a file by the file-access policy, at any depth.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> when the exception or one it wraps is a refusal.</returns>
    internal static bool IsFileAccessDenied(ViewerException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is ViewerException viewer && viewer.Code == FileAccessDenied)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
///     Makes the data files that a Vega-Lite chart names (<c>"data": {"url": "data.csv"}</c>) findable from the private
///     scratch folder that the chart is exported from, by giving each relative address the folder it is relative to.
/// </summary>
/// <remarks>
///     The source of a chart is exported from a copy in the scratch folder, where a relative address would be looked for
///     in the wrong place. A relative address of a data file is therefore written as the full path under the folder that
///     the author meant (the folder of the file that holds the chart, or of the Markdown file for a fenced chart). The full
///     path is then judged by the file scope of the compile when it is read, so what is loaded is exactly what the scope
///     permits. Addresses that are already rooted, remote addresses, and inline data are left as written, and a source that
///     is not valid JSON is left for the renderer to report.
/// </remarks>
internal static class ChartDataPaths
{
    /// <summary>
    ///     Gives the relative data file addresses of a chart the folder that they are relative to.
    /// </summary>
    /// <param name="source">The bytes of the chart.</param>
    /// <param name="folder">The folder as the scope names it (relative to its base folder or rooted).</param>
    /// <param name="scope">The file scope of the compile, whose base folder relative folders start from, or <see langword="null"/> for none.</param>
    /// <returns>The bytes of the chart, changed only when an address was.</returns>
    public static byte[] Anchor(byte[] source, string folder, Scope? scope)
    {
        if (scope is null)
        {
            return source;
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(source, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException)
        {
            return source;
        }

        var changed = false;
        Visit(root, folder, scope, ref changed);
        return changed ? Encoding.UTF8.GetBytes(root!.ToJsonString()) : source;
    }

    /// <summary>
    ///     Walks the chart and rewrites the relative <c>url</c> of every <c>data</c> object.
    /// </summary>
    private static void Visit(JsonNode? node, string folder, Scope scope, ref bool changed)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, child) in obj.ToList())
                {
                    if (name == "values")
                    {
                        // Inline data: a field that happens to be called url is not an address
                        continue;
                    }

                    if (name == "data" && child is JsonObject data && data["url"] is JsonValue url && url.TryGetValue<string>(out var address)
                        && TryAnchor(address, folder, scope, out var full))
                    {
                        data["url"] = full;
                        changed = true;
                    }

                    Visit(child, folder, scope, ref changed);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    Visit(child, folder, scope, ref changed);
                }

                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Makes the full path of a relative local address.
    /// </summary>
    private static bool TryAnchor(string address, string folder, Scope scope, out string full)
    {
        full = string.Empty;
        if (string.IsNullOrWhiteSpace(address) || address.Contains("://", StringComparison.Ordinal)
            || address.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || Path.IsPathRooted(address))
        {
            return false;
        }

        try
        {
            full = scope.Resolve(FsPath.Join(folder, address));
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or PathException)
        {
            return false;
        }
    }
}
