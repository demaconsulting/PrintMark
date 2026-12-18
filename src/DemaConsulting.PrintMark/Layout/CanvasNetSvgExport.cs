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
///         The export touches the file system, which a library compile with no file scope promises not to do, and a contained
///         scope promises to keep inside its roots. So it is used only for a trusted scope (<see cref="Scope.IsContained"/> is
///         false, the command-line default): with no scope or a contained scope the result says why the diagram cannot be
///         exported, and the diagram is drawn as pixels. A scratch folder that cannot be created or written, or any failure of
///         the export that is not a mistake in the diagram, also gives that result instead of an error, because the pixels
///         are a complete way to draw the same picture.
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
    /// <param name="scope">The file scope of the compile, or <see langword="null"/> for none; only a trusted (not contained) scope allows the export.</param>
    /// <param name="source">The bytes of the diagram text.</param>
    /// <param name="extension">The extension that names the kind of diagram (<c>.mmd</c>, <c>.puml</c>, <c>.vl.json</c>), with the dot.</param>
    /// <returns>The SVG with the natural size, a problem with the source, or the reason that the diagram is not exported.</returns>
    public static SvgExportResult Export(Scope? scope, byte[] source, string extension)
    {
        if (scope is null)
        {
            return SvgExportResult.Unavailable("the library has no file scope, and exporting a diagram needs a private scratch folder");
        }

        if (scope.IsContained)
        {
            return SvgExportResult.Unavailable("the file scope confines file access, and exporting a diagram needs a private scratch folder");
        }

        ScratchDirectory? scratch = null;
        try
        {
            scratch = ScratchDirectory.Create("pm_vec_");
            var fileName = LogicalName + extension;
            var inputPath = scratch.Write(fileName, source);
            var outputPath = scratch.PathOf("out.svg");

            // Everything CanvasNet may touch is confined to the scratch folder, whatever the diagram asks for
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
