using DemaConsulting.CanvasNet.ImageSources;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Draws the pictures of a document with CanvasNet, entirely in memory, through a resource resolver: the one place that
///     knows how CanvasNet is called.
/// </summary>
/// <remarks>
///     <para>
///         CanvasNet is given the bytes of a picture as a stream and the logical location that the picture has (the name of
///         the file in the resolver, whose folder is where the links of the picture start) and never a file path, a folder to
///         look in, or a file access policy. Every file that the picture names itself (the image of an SVG, the data of a
///         chart, the include of a diagram or a model) is read by CanvasNet through the one resolver that the library gives it,
///         so the resolver is the whole policy: it is the file scope of the compile (its roots, link mode, and links decide
///         exactly as for the pictures of the Markdown) or a resolver that the host supplies, and a resolver that holds nothing
///         refuses everything. No file, no folder, and no temporary file is made for a picture.
///     </para>
///     <para>
///         A vector source (an SVG file, a Mermaid or PlantUML diagram, a Vega-Lite chart) comes back as SVG text with its
///         natural size (<see cref="Vector"/>), which <see cref="SvgTranslator"/> turns into a drawing; a source that cannot
///         be a drawing, and every other kind of picture, is drawn into pixels (<see cref="Rasterize"/>). A mistake in a
///         picture is a <see cref="ViewerException"/>, which the caller turns into a problem with <see cref="CodeOf"/> and
///         <see cref="Describe"/>; the notes of CanvasNet are split by <see cref="Split"/> into the notes that do not stop the
///         picture and the refusals of a linked file, which are reported as problems of the file access.
///     </para>
/// </remarks>
internal static class PictureRenderer
{
    /// <summary>
    ///     The codes of the notes of CanvasNet that say a file that the picture links was refused or is not there; they are
    ///     reported as <see cref="DiagnosticCodes.ImageNotFound"/> because they are problems of the file access, with the words
    ///     of CanvasNet.
    /// </summary>
    private static readonly HashSet<string> LinkCodes = new(StringComparer.Ordinal)
    {
        "image-access-denied", "svg-image-unresolved", "file-access-denied"
    };

    /// <summary>
    ///     Draws a vector source into SVG text: the text of the SVG with its natural size, or a <see cref="ViewerException"/>.
    /// </summary>
    /// <param name="content">The bytes of the source as a stream.</param>
    /// <param name="location">The logical location of the source, whose extension chooses the format and whose folder is where its links start.</param>
    /// <param name="options">The options of the render, which carry the resolver.</param>
    /// <returns>The SVG with its natural size and the notes of CanvasNet.</returns>
    internal delegate ViewerSvg VectorRenderer(Stream content, ContentLocation location, ViewerRenderOptions options);

    /// <summary>
    ///     Gets the renderer of CanvasNet; a test supplies another to give the library an SVG, or a failure, on demand.
    /// </summary>
    internal static VectorRenderer Vector { get; } = static (content, location, options) => CanvasNetViewer.RenderSvg(content, location, options);

    /// <summary>
    ///     Makes the options of a render of CanvasNet: the resolver that is the whole file policy, the limit on pixels, and the
    ///     width (or the natural size). No folder and no file access policy is set, because CanvasNet refuses to combine them
    ///     with a resolver.
    /// </summary>
    /// <param name="resources">The resolver every file that the picture names is read through. Must not be null.</param>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <returns>The options.</returns>
    internal static ViewerRenderOptions Options(IResourceResolver resources, int width) => new()
    {
        Resources = resources,
        Width = width > 0 ? width : null,
        MaxDecodedPixels = ImageLibrary.MaxDecodedPixels
    };

    /// <summary>
    ///     Splits the notes of CanvasNet into the notes that do not stop the picture from being used and the refusals of the
    ///     files that the picture links.
    /// </summary>
    /// <param name="diagnostics">The notes of CanvasNet.</param>
    /// <returns>The messages of the notes, and the problems of the linked files that were refused or are missing.</returns>
    internal static (IReadOnlyList<string> Notes, IReadOnlyList<PictureProblem> Refusals) Split(IReadOnlyList<ImageSourceDiagnostic> diagnostics)
    {
        var notes = new List<string>();
        var refusals = new List<PictureProblem>();
        foreach (var note in diagnostics)
        {
            if (note.Severity != ImageDiagnosticSeverity.Info && LinkCodes.Contains(note.Code))
            {
                refusals.Add(new PictureProblem(DiagnosticCodes.ImageNotFound, $"A file that the picture links cannot be used: {note.Message}"));
            }
            else
            {
                notes.Add(note.Message);
            }
        }

        return (notes, refusals);
    }

    /// <summary>
    ///     Draws a picture with CanvasNet into pixels and wraps the pixels as an image of the PDF file.
    /// </summary>
    /// <param name="bytes">The bytes of the file or the text of the diagram.</param>
    /// <param name="location">The logical location of the picture.</param>
    /// <param name="resources">The resolver the picture's own files are read through.</param>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <param name="isVector">Whether the picture comes from a vector source (a diagram or an SVG) rather than a raster image.</param>
    /// <returns>The picture, or the problem when it cannot be drawn.</returns>
    internal static (Picture? Picture, PictureProblem? Problem) Rasterize(byte[] bytes, ContentLocation location, IResourceResolver resources, int width, bool isVector)
    {
        try
        {
            using var stream = new MemoryStream(bytes, false);
            using var rendered = CanvasNetViewer.Render(stream, location, Options(resources, width));
            var surface = rendered.Surface;
            var pixels = new byte[checked(surface.Width * surface.Height * 4)];
            for (var y = 0; y < surface.Height; y++)
            {
                surface.GetRowSpanBytes(y).CopyTo(pixels.AsSpan(y * surface.Width * 4));
            }

            var image = PdfImage.FromPixels(pixels, surface.Width, surface.Height, PdfPixelFormat.Rgba32);
            var (notes, refusals) = Split(rendered.Diagnostics);
            return (new Picture(image, surface.Width, surface.Height, isVector, notes) { LinkProblems = refusals }, null);
        }
        catch (ViewerException ex)
        {
            return (null, ProblemOf(ex, isVector));
        }
        catch (Exception ex) when (IsRendererFailure(ex))
        {
            return (null, FailureOf(ex, isVector));
        }
    }

    /// <summary>
    ///     Tells whether an exception is a failure of the renderer on a hostile or damaged picture, which is a problem with the
    ///     picture and never ends the document.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for the failures that are reported as a problem.</returns>
    internal static bool IsRendererFailure(Exception exception) =>
        exception is ArgumentException or InvalidOperationException or NotSupportedException
            or FormatException or InvalidDataException or IOException or OverflowException or PdfFormatException
            or PdfUnsupportedFeatureException or IndexOutOfRangeException or NullReferenceException;

    /// <summary>
    ///     Makes the problem that a <see cref="ViewerException"/> reports.
    /// </summary>
    /// <param name="exception">The exception of the viewer.</param>
    /// <param name="isVector">Whether the picture is drawn from a vector source.</param>
    /// <returns>The problem, with the diagnostic code and the words for the author.</returns>
    internal static PictureProblem ProblemOf(ViewerException exception, bool isVector) =>
        new(CodeOf(exception.Code, isVector), Describe(isVector, exception));

    /// <summary>
    ///     Makes the problem for a renderer that failed in some way other than a mistake in the picture.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="isVector">Whether the picture is drawn from a vector source.</param>
    /// <returns>The problem.</returns>
    internal static PictureProblem FailureOf(Exception exception, bool isVector) =>
        new(
            isVector ? DiagnosticCodes.DiagramRenderFailed : DiagnosticCodes.ImageNotDecodable,
            $"The picture cannot be drawn: {exception.Message}");

    /// <summary>
    ///     Maps the error code of the viewer to the diagnostic code that reports it.
    /// </summary>
    /// <param name="viewerCode">The code of the viewer exception.</param>
    /// <param name="isVector">Whether the picture is drawn from a vector source.</param>
    /// <returns>The diagnostic code.</returns>
    internal static string CodeOf(string viewerCode, bool isVector)
    {
        if (viewerCode.EndsWith("-error", StringComparison.Ordinal))
        {
            return DiagnosticCodes.DiagramRenderFailed;
        }

        return viewerCode switch
        {
            "input-not-found" => DiagnosticCodes.ImageNotFound,
            "operation-failed" when isVector => DiagnosticCodes.DiagramRenderFailed,

            // A data file or an include that the resolver refuses: a problem of the diagram (PM0026), or of the picture file
            "file-access-denied" => isVector ? DiagnosticCodes.DiagramRenderFailed : DiagnosticCodes.ImageNotFound,
            _ => DiagnosticCodes.ImageNotDecodable
        };
    }

    /// <summary>
    ///     Words the problem of the viewer for the author, with the location and hint when it gives them.
    /// </summary>
    /// <param name="isVector">Whether the picture is drawn from a vector source (a diagram) rather than a raster image.</param>
    /// <param name="exception">The exception of the viewer.</param>
    /// <returns>The message.</returns>
    internal static string Describe(bool isVector, ViewerException exception)
    {
        var where = string.IsNullOrWhiteSpace(exception.Location?.ToString()) ? string.Empty : $" ({exception.Location})";
        var kind = isVector ? "diagram" : "image";
        if (exception.Code == "file-access-denied")
        {
            // The resolver of the compile refused a file that the picture names: say so in the words of this library, because
            // the hint of CanvasNet speaks of a policy that the author of a document does not have
            return $"The {kind} cannot be drawn: file access is confined (the file scope or resolver of the compile refused a file that the {kind} names): {exception.Message}{where} "
                + "Put the file inside an allowed root (--allow-root), use a link mode that follows it, or write the data of the diagram inline.";
        }

        var hint = string.IsNullOrWhiteSpace(exception.Hint) ? string.Empty : $" {exception.Hint}";
        return $"The {kind} cannot be drawn: {exception.Message}{where}{hint}";
    }
}

/// <summary>
///     A resolver that holds nothing and refuses every reference with the reason: what a library without a file scope and
///     without a resolver reads through, so a picture that names a file is told why it cannot be read.
/// </summary>
internal sealed class NoResources : IResourceResolver
{
    /// <summary>
    ///     Gets the one instance; the resolver has no state.
    /// </summary>
    public static NoResources Instance { get; } = new();

    /// <inheritdoc/>
    public bool TryOpen(string reference, ContentLocation referrer, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Resource? resource, out PathDecision decision)
    {
        ArgumentNullException.ThrowIfNull(reference);
        const string hint = "compile a file or a project, set CompileOptions.Resources, or put what the picture needs inside the picture";
        resource = null;
        decision = new PathDecision(
            false,
            PathFault.Denied,
            reference,
            "file access is confined: the library has no file scope and no resource resolver, so no file may be read",
            hint);
        return false;
    }
}

/// <summary>
///     Makes the references of one picture that start from its own location start from a rooted folder instead: the resolver
///     of an inline diagram in a Markdown file whose name is a rooted path, which no logical location can express.
/// </summary>
/// <param name="inner">The resolver that decides.</param>
/// <param name="picture">The location that the picture has, which is the referrer of the references that the picture itself makes.</param>
/// <param name="folder">The rooted folder that a relative reference of the picture starts from, as the scope names it.</param>
internal sealed class AnchoredResources(IResourceResolver inner, ContentLocation picture, string folder) : IResourceResolver
{
    /// <inheritdoc/>
    public bool TryOpen(string reference, ContentLocation referrer, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Resource? resource, out PathDecision decision)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var anchored = reference;
        if (referrer == picture && reference.Length > 0 && !Path.IsPathRooted(reference) && !reference.Contains(':', StringComparison.Ordinal))
        {
            try
            {
                anchored = FsPath.Join(folder, reference);
            }
            catch (PathException)
            {
                // The resolver below refuses the reference as written, with its own reason
                anchored = reference;
            }
        }

        return inner.TryOpen(anchored, anchored == reference ? referrer : ContentLocation.Root, out resource, out decision);
    }
}
