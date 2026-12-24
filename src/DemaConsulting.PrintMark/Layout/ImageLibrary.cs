using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     A picture that is ready to be placed on a page.
/// </summary>
/// <param name="Image">The image for the PDF file, or <see langword="null"/> for a picture that is a <paramref name="Drawing"/>.</param>
/// <param name="PixelWidth">The width in pixels (for a drawing, the natural width of the picture).</param>
/// <param name="PixelHeight">The height in pixels (for a drawing, the natural height of the picture).</param>
/// <param name="IsVector">Whether the picture can be drawn again at another resolution: it comes from a source that CanvasNet draws at any size (an SVG or a diagram, a PDF page, a slide, a Visio page, a model), not from a raster file.</param>
/// <param name="Notes">Notes of the renderer that do not stop the picture from being used.</param>
/// <param name="Drawing">The picture as paths and text, or <see langword="null"/> for a picture that is an <paramref name="Image"/>; exactly one of the two is set.</param>
/// <param name="FallbackReason">Why a vector source is drawn as pixels, or <see langword="null"/> when it is a drawing or is not a vector source.</param>
internal sealed record Picture(
    PdfImage? Image,
    int PixelWidth,
    int PixelHeight,
    bool IsVector,
    IReadOnlyList<string> Notes,
    VectorDrawing? Drawing = null,
    string? FallbackReason = null)
{
    /// <summary>
    ///     Gets the problems that are reported as warnings by whoever placed the picture (an error in a strict project): the
    ///     files that the picture links and that were refused by the file access or are missing (the picture is drawn without
    ///     them), and the parameters of its fragment that were ignored or repeated.
    /// </summary>
    public IReadOnlyList<PictureProblem> Problems { get; init; } = [];
}

/// <summary>
///     Why a picture cannot be used.
/// </summary>
/// <param name="Code">The diagnostic code that reports the problem.</param>
/// <param name="Message">The reason.</param>
internal sealed record PictureProblem(string Code, string Message);

/// <summary>
///     The images that the layers of a theme and the figures of a document draw: found through a resource resolver,
///     decoded once, and shared.
/// </summary>
/// <remarks>
///     <para>
///         Every file is read through one <see cref="IResourceResolver"/> (a <see cref="Scope"/> is one, so are
///         <see cref="MemoryResources"/> and the overlay of the two), limited by <see cref="ResourceLimits"/>, so the roots,
///         link mode, and links of a scope, and whatever a host's own resolver refuses, apply to every picture, to the
///         files that a picture names itself (the image of an SVG, the data file of a chart, the include of a diagram), and
///         to the images of a theme. A library without a resolver refuses every file. The format of an image is told by the
///         first bytes (PNG or JPEG), not by the file extension.
///     </para>
///     <para>
///         The image path of a theme layer is looked for as written (the theme loader has already made a path that is
///         written in a theme file relative to that file's folder), then in the resource folders of the project in order. The
///         picture of a figure (<see cref="TryGetPicture"/>) is looked for next to the Markdown file first, then in the
///         resource folders, then as written; a miss goes on to the next place, and any other refusal (outside the roots, a
///         link that is not followed, too large) stops the search and is reported with its reason. PNG and JPEG files that the
///         PDF library can embed are passed through unchanged; every other raster format, the PNG kinds the PDF library
///         refuses by a specific error code (an alpha channel, interlacing, palette transparency, an unknown critical chunk),
///         and JPEG files it cannot embed are decoded by CanvasNet into pixels. A damaged PNG is reported without decoding.
///     </para>
///     <para>
///         The vector sources (SVG, Mermaid, PlantUML, Vega-Lite) are drawn as vectors when they can be: CanvasNet returns
///         their SVG text in memory (<see cref="PictureRenderer.Vector"/>, under every file access: no scratch folder and no
///         file is made) and <see cref="SvgTranslator"/> translates it. The drawing has the natural size that CanvasNet gives
///         the picture, so the layout is identical. A source that cannot be drawn as vectors (a gradient, a pattern, a
///         character that no bundled font has, too many operations) is drawn into pixels by CanvasNet, and the reason is
///         kept in <see cref="Picture.FallbackReason"/> for the caller to report. A mistake in the source is a problem, not a
///         fallback. A picture is never given a file path or a folder: the file that it names is read through the resolver
///         relative to the location that the picture has, and a refusal is a note that the caller reports.
///     </para>
///     <para>
///         A problem is reported once as <see cref="DiagnosticCodes.ImageProblem"/> by whoever asked; the library only
///         remembers the reason. The resolver is kept so that the path of an image that is only known when pages are laid out
///         (a field such as <c>{part.hero}</c>) can be read then: the caller must not dispose a scope before the document is
///         compiled. Paths that a theme writes literally are read when the project is loaded.
///     </para>
/// </remarks>
internal sealed class ImageLibrary
{
    /// <summary>
    ///     The most pixels (width times height) that a picture drawn from a vector source may have.
    /// </summary>
    internal const long MaxVectorPixels = 16_000_000;

    /// <summary>
    ///     The most pixels that CanvasNet may decode for one raster file.
    /// </summary>
    internal const long MaxDecodedPixels = 40_000_000;

    /// <summary>
    ///     The most operations (shapes, path segments, and text runs) that a vector drawing may have; a more complex
    ///     picture is drawn as pixels.
    /// </summary>
    internal const int MaxVectorOperations = SvgTranslator.DefaultMaxOperations;

    /// <summary>
    ///     The fraction by which the wanted resolution of a vector picture may differ from the one it was drawn at before
    ///     it is drawn again.
    /// </summary>
    private const double RedrawTolerance = 0.1;

    /// <summary>
    ///     The kinds of raster files (by extension): their pixels are the picture, so drawing them again at another width gains
    ///     nothing. This is not the list of what is accepted (that is <see cref="CanvasNetViewer.Extensions"/>); it only tells a
    ///     picture that is made of pixels by nature from a source that CanvasNet draws at any size.
    /// </summary>
    private static readonly HashSet<string> RasterExtensions = new(StringComparer.Ordinal)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".jp2", ".j2k", ".j2c"
    };

    /// <summary>
    ///     The resolver that the content is read through, as given (before the limits), or <see langword="null"/> for a
    ///     library with no files.
    /// </summary>
    private readonly IResourceResolver? _content;

    /// <summary>
    ///     The limits that apply to every resource that is read.
    /// </summary>
    private readonly ResourceLimits _limits;

    /// <summary>
    ///     The resolver that every file is read through: the content resolver with the limits, or a resolver that refuses
    ///     everything.
    /// </summary>
    private readonly IResourceResolver _resources;

    /// <summary>
    ///     The resolver that the images of the layers of the theme are read through as given (before the limits): the
    ///     assets that host themes name layered over the content resolver; or <see langword="null"/> to read them through
    ///     the content resolver. The pictures of the document are never read through it.
    /// </summary>
    private readonly IResourceResolver? _layerSource;

    /// <summary>
    ///     The resolver of the images of layers with the limits, or <see langword="null"/> when they use <see cref="_resources"/>.
    /// </summary>
    private readonly IResourceResolver? _layers;
    /// <summary>
    ///     Draws a vector source into SVG text; CanvasNet unless a test supplies another.
    /// </summary>
    private readonly PictureRenderer.VectorRenderer _renderer;

    /// <summary>
    ///     The resource folders searched after the path as written.
    /// </summary>
    private readonly IReadOnlyList<string> _folders;

    /// <summary>
    ///     The images of layers by the path as written: the image, or the reason it cannot be used.
    /// </summary>
    private readonly Dictionary<string, (PdfImage? Image, string Problem)> _cache = new(StringComparer.Ordinal);

    /// <summary>
    ///     The sources of figures by key (see <see cref="KeyOf"/>): the bytes with where they are, or the reason they cannot be had.
    /// </summary>
    private readonly Dictionary<string, Source> _sources = new(StringComparer.Ordinal);

    /// <summary>
    ///     The decoded or drawn pictures by source key and pixel width (0 for the natural size).
    /// </summary>
    private readonly Dictionary<(string Key, int Width), (Picture? Picture, PictureProblem? Problem)> _pictures = [];

    /// <summary>
    ///     The outcome of the attempt to draw a vector source as a drawing, by source key.
    /// </summary>
    private readonly Dictionary<string, VectorOutcome> _drawings = new(StringComparer.Ordinal);

    /// <summary>
    ///     The source of a picture: its bytes, the logical location it has (the referrer for the files it names), and the
    ///     resolver those files are read through; or the reason that it cannot be had.
    /// </summary>
    /// <param name="Bytes">The bytes, or <see langword="null"/> when the source cannot be had.</param>
    /// <param name="Location">Where the source is: the folder of this location is where its links start.</param>
    /// <param name="Resources">The resolver that the files of the picture are read through.</param>
    /// <param name="Problem">The problem when the source cannot be had, or <see langword="null"/>.</param>
    /// <param name="Fragment">The fragment of the address (<c>page=2</c>), or <see langword="null"/>.</param>
    /// <param name="Options">The parameters written as attributes, or <see langword="null"/>.</param>
    private sealed record Source(
        byte[]? Bytes,
        ContentLocation Location,
        IResourceResolver Resources,
        PictureProblem? Problem,
        string? Fragment = null,
        IReadOnlyList<KeyValuePair<string, string>>? Options = null)
    {
        /// <summary>
        ///     Makes what CanvasNet is asked to draw: the resolver, the fragment, the attributes, and the scale of the
        ///     pictures that an SVG composition embeds.
        /// </summary>
        /// <param name="rasterScale">The scale of the embedded pixels (1 is 96 dpi).</param>
        /// <returns>The request.</returns>
        public PictureRequest Request(double rasterScale = 1) => new(Resources, Fragment, Options, rasterScale);
    }

    /// <summary>
    ///     The outcome of the attempt to draw a vector source as a drawing: the drawing as a picture, a problem with the
    ///     source, or the reason that the source is drawn as pixels.
    /// </summary>
    /// <param name="Picture">The picture that is a drawing, or <see langword="null"/>.</param>
    /// <param name="Problem">The problem with the source, or <see langword="null"/>.</param>
    /// <param name="Reason">Why the source is drawn as pixels (when neither of the others is set).</param>
    private sealed record VectorOutcome(Picture? Picture, PictureProblem? Problem, string Reason);

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageLibrary"/> class.
    /// </summary>
    /// <param name="resources">The resolver every file is read through (a <see cref="Scope"/> is one), or <see langword="null"/> for a library with no files.</param>
    /// <param name="folders">The resource folders searched after the path as written.</param>
    public ImageLibrary(IResourceResolver? resources, IReadOnlyList<string> folders)
        : this(resources, folders, null, null)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageLibrary"/> class with its own limits and its own way of drawing a
    ///     vector source.
    /// </summary>
    /// <remarks>
    ///     The renderer lets a test give the library an SVG, or a failure, on demand, which CanvasNet cannot do for a
    ///     source that is fine; the behavior of the library is the same as with CanvasNet's own renderer.
    /// </remarks>
    /// <param name="resources">The resolver every file is read through, or <see langword="null"/> for a library with no files.</param>
    /// <param name="folders">The resource folders searched after the path as written.</param>
    /// <param name="limits">The limits on what is read, or <see langword="null"/> for the defaults (16 MiB for each resource, no limit on the number).</param>
    /// <param name="renderer">Draws a vector source into SVG text, or <see langword="null"/> for CanvasNet.</param>
    /// <param name="layers">
    ///     The resolver the images of the layers of the theme are read through (the assets of host themes over the content
    ///     resolver), or <see langword="null"/> to read them through <paramref name="resources"/>.
    /// </param>
    internal ImageLibrary(IResourceResolver? resources, IReadOnlyList<string> folders, ResourceLimits? limits, PictureRenderer.VectorRenderer? renderer, IResourceResolver? layers = null)
    {
        _content = resources;
        _folders = folders;
        _limits = limits ?? new ResourceLimits();
        _resources = (resources ?? NoResources.Instance).WithLimits(_limits);
        _layerSource = layers;
        _layers = layers?.WithLimits(_limits);
        _renderer = renderer ?? PictureRenderer.Vector;
    }

    /// <summary>
    ///     Gets a library that finds no image: a new library for every call, because a library caches the pictures that
    ///     it draws (and is not safe for concurrent use), so a shared instance would let compilations race on its
    ///     caches and keep every diagram image alive for the life of the process.
    /// </summary>
    public static ImageLibrary None => new(null, []);

    /// <summary>
    ///     Makes the library for one compilation of a loaded project: the same resolver, limits, folders, and renderer, the
    ///     images of the layers that were read when the project was loaded, and empty caches for everything else.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A library is not safe for concurrent use (its caches are plain dictionaries), but a loaded project is, and it
    ///         can be compiled by several threads at once. The project therefore keeps one library that is only ever written
    ///         while it is loaded (the images of the layers whose path is written literally), and every compilation lays out
    ///         with its own copy made by this method, as a compilation of plain sources does with a library of its own. The
    ///         copy is confined to the compilation, so nothing is locked, compilations do not wait for each other, and the
    ///         figures are read again for each compilation, as they are for sources (a figure that changed between two
    ///         compilations is not served from an older one). The pictures that the layers share are immutable. The copy has its
    ///         own limited resolver, so a limit on the number of resources counts for the compilation.
    ///     </para>
    ///     <para>
    ///         The library that this method is called on must not be written to after it is shared; the loader only calls
    ///         <see cref="TryGet"/> on it before the project exists.
    ///     </para>
    /// </remarks>
    /// <returns>A new library for one compilation.</returns>
    public ImageLibrary ForCompilation()
    {
        var copy = new ImageLibrary(_content, _folders, _limits, _renderer, _layerSource);
        foreach (var (source, entry) in _cache)
        {
            copy._cache[source] = entry;
        }

        return copy;
    }

    /// <summary>
    ///     Gets an image.
    /// </summary>
    /// <param name="source">The path of the image as written in the layer.</param>
    /// <param name="image">Receives the image.</param>
    /// <param name="problem">Receives the reason when the image cannot be used.</param>
    /// <returns><see langword="true"/> when the image is available.</returns>
    public bool TryGet(string source, out PdfImage image, out string problem)
    {
        if (!_cache.TryGetValue(source, out var entry))
        {
            entry = Load(source);
            _cache[source] = entry;
        }

        image = entry.Image!;
        problem = entry.Problem;
        return entry.Image is not null;
    }

    /// <summary>
    ///     Gets the picture of a figure: a drawing of paths and text when the source can be drawn as vectors, else pixels at a
    ///     resolution that fits the size it is placed at.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Ask once without a width to learn the natural size of the picture, then again with the width in points that it
    ///         will be placed at. A raster picture is the same for both asks (the PDF file scales it). A vector source (SVG,
    ///         Mermaid, PlantUML, Vega-Lite) is a drawing with the natural size that CanvasNet gives it whenever
    ///         <see cref="SvgTranslator"/> can draw it exactly (under every file access), and then both asks give the same
    ///         drawing, which is sharp at any size. Otherwise the picture is drawn into pixels and
    ///         <see cref="Picture.FallbackReason"/> tells why: the pixels are drawn again when those needed at the dpi of the
    ///         style differ from the ones it has by more than ten percent; the width is limited by the style, by 8192 pixels,
    ///         and by 16 million pixels in all. Pictures are cached by their source and width, so the same diagram used twice
    ///         is drawn once.
    ///     </para>
    ///     <para>
    ///         Nothing is thrown for a bad picture: the problem is returned, with the diagnostic code that reports it. A
    ///         mistake in a diagram or in an SVG is a problem; a picture that merely cannot be a drawing is not.
    ///     </para>
    /// </remarks>
    /// <param name="source">The picture and where it is.</param>
    /// <param name="sourceName">The name of the Markdown source, whose folder is searched first.</param>
    /// <param name="placedWidthPoints">The width in points the picture will be placed at, or <see langword="null"/> to get the natural size.</param>
    /// <param name="style">The figure style that gives the resolution of pictures drawn as pixels.</param>
    /// <param name="fonts">The fonts that the text of a drawing is drawn with.</param>
    /// <param name="picture">Receives the picture.</param>
    /// <param name="problem">Receives the problem when the picture cannot be used.</param>
    /// <returns><see langword="true"/> when the picture is available.</returns>
    public bool TryGetPicture(
        PictureRef source,
        string sourceName,
        double? placedWidthPoints,
        FigureStyle style,
        FontLibrary fonts,
        out Picture picture,
        out PictureProblem problem)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        picture = null!;
        problem = null!;

        var key = KeyOf(source, sourceName);
        if (!_sources.TryGetValue(key, out var data))
        {
            data = LoadSource(source, sourceName);
            _sources[key] = data;
        }

        if (data.Bytes is null)
        {
            problem = data.Problem!;
            return false;
        }

        // What is drawn depends on the resolution of the figure style (the pictures that a composition embeds, and the width
        // of the pixels), so the drawings are remembered per resolution
        var extension = source.Extension.ToLowerInvariant();
        var renderKey = string.Create(CultureInfo.InvariantCulture, $"{key}|{style.Dpi}");
        var rasterScale = style.Dpi / 96.0;

        // A source that CanvasNet draws as SVG is a drawing when it can be one; otherwise the reason goes with the pixels
        // that are drawn instead. A source that is pixels by nature (a PDF page, a slide, a Visio page, a model, a raster
        // file) is not a vector that was lost, so it has no reason
        string? fallbackReason = null;
        if (!RasterExtensions.Contains(extension))
        {
            if (!_drawings.TryGetValue(renderKey, out var drawn))
            {
                drawn = Draw(data, fonts, rasterScale);
                _drawings[renderKey] = drawn;
            }

            if (drawn.Problem is not null)
            {
                problem = drawn.Problem;
                return false;
            }

            if (drawn.Picture is not null)
            {
                picture = drawn.Picture;
                return true;
            }

            fallbackReason = drawn.Reason;
        }

        var isDiagram = !string.IsNullOrEmpty(fallbackReason);
        var natural = Decode(renderKey, data, extension, 0, rasterScale, isDiagram);
        if (natural.Picture is null)
        {
            problem = natural.Problem!;
            return false;
        }

        picture = natural.Picture;
        if (picture.IsVector && placedWidthPoints is > 0)
        {
            var target = TargetWidth(picture, placedWidthPoints.Value, style);
            if (Math.Abs(target - picture.PixelWidth) > RedrawTolerance * picture.PixelWidth
                && Decode(renderKey, data, extension, target, rasterScale, isDiagram).Picture is { } redrawn)
            {
                // A failed second drawing keeps the first one, which is only less sharp
                picture = redrawn;
            }
        }

        if (isDiagram)
        {
            picture = picture with { FallbackReason = fallbackReason };
        }

        return true;
    }

    /// <summary>
    ///     Tries to make a drawing of a source that CanvasNet draws as SVG: CanvasNet gives the SVG of the source in memory
    ///     (an SVG file is flattened, so the files it links are read through the resolver), and the SVG is translated.
    /// </summary>
    /// <remarks>
    ///     The natural size comes from CanvasNet, so that the picture takes the place that the pixels take. A source that
    ///     CanvasNet refuses is a problem; a source that CanvasNet can only draw as pixels (a PDF page, a slide, a Visio page,
    ///     a model, a raster file) has neither a drawing nor a reason, because no vector drawing was lost; anything else that
    ///     prevents the drawing gives the reason and no drawing.
    /// </remarks>
    /// <param name="data">The source: its bytes, where it is, and the resolver its files are read through.</param>
    /// <param name="fonts">The fonts that the text is drawn with.</param>
    /// <param name="rasterScale">The scale of the pictures that a composition embeds as pixels (1 is 96 dpi).</param>
    /// <returns>The drawing as a picture, a problem with the source, or the reason that the source is drawn as pixels.</returns>
    private VectorOutcome Draw(Source data, FontLibrary fonts, double rasterScale)
    {
        ViewerSvg rendered;
        try
        {
            using var stream = new MemoryStream(data.Bytes!, false);
            rendered = _renderer(stream, data.Location, PictureRenderer.Options(data.Request(rasterScale), 0));
        }
        catch (ViewerException ex) when (ex.Code == "unsupported-format")
        {
            // The documented answer of CanvasNet for a source that is pixels by nature: it is drawn as pixels, and nothing
            // that could have been vector was lost
            return new VectorOutcome(null, null, string.Empty);
        }
        catch (ViewerException ex)
        {
            return new VectorOutcome(null, PictureRenderer.ProblemOf(ex, true), string.Empty);
        }
        catch (Exception ex) when (PictureRenderer.IsRendererFailure(ex))
        {
            return new VectorOutcome(null, PictureRenderer.FailureOf(ex, true), string.Empty);
        }

        var (notes, refusals) = PictureRenderer.Split(rendered.Diagnostics);

        // CanvasNet applies the scale and the size to the SVG that it gives (so its natural size is the size the options
        // give), and the background to everything it draws but an SVG file: the drawing of an SVG file is painted over the
        // background here
        var background = string.Equals(rendered.Format, "svg", StringComparison.OrdinalIgnoreCase) ? PictureOptions.Read(data.Options).Background : null;
        var placement = background is null ? null : new SvgPlacement(rendered.Width, rendered.Height, background);
        return SvgTranslator.TryTranslate(rendered.Text, rendered.Width, rendered.Height, fonts, MaxVectorOperations, out var drawing, out var reason, placement)
            ? new VectorOutcome(new Picture(null, (int)Math.Round(drawing.Width), (int)Math.Round(drawing.Height), true, notes, drawing) { Problems = refusals }, null, string.Empty)
            : new VectorOutcome(null, null, reason);
    }

    /// <summary>
    ///     Chooses the pixel width to draw a vector picture at.
    /// </summary>
    /// <remarks>
    ///     The width follows the size the picture is placed at and the dpi of the style, between 64 pixels and the upper
    ///     limit. The upper limit is the smallest of the style, 8192 pixels, and the width at which the picture (with its
    ///     proportions) has 16 million pixels in all; the limit on the pixels is never raised for a minimum width, so a very
    ///     tall or very wide picture is drawn narrower rather than larger than the limit (the width is rounded to whole
    ///     pixels, so the area can exceed the limit by less than one pixel row or column).
    /// </remarks>
    /// <param name="natural">The picture at its natural size, which gives the proportions.</param>
    /// <param name="placedWidthPoints">The width in points the picture is placed at.</param>
    /// <param name="style">The figure style that gives the resolution and the largest width.</param>
    /// <returns>The width in pixels, at least 1 and at most the upper limit.</returns>
    internal static int TargetWidth(Picture natural, double placedWidthPoints, FigureStyle style)
    {
        var wanted = placedWidthPoints / 72 * style.Dpi;
        var byPixels = Math.Sqrt(MaxVectorPixels * (double)natural.PixelWidth / Math.Max(natural.PixelHeight, 1));

        // The area limit is applied last and the minimum of one pixel never raises it
        var upper = Math.Max(Math.Min(Math.Min(style.MaxPixelWidth, 8192), byPixels), 1);
        return (int)Math.Round(Math.Clamp(wanted, Math.Min(64, upper), upper));
    }

    /// <summary>
    ///     Makes the key under which the source of a picture is remembered.
    /// </summary>
    /// <param name="source">The picture and where it is.</param>
    /// <param name="sourceName">The name of the Markdown source, whose folder is part of the key (a file is looked for next to it, and the data of an inline diagram is relative to it).</param>
    /// <returns>The key: the folder and a hash of the text of an inline diagram, or the folder and path of a file.</returns>
    private static string KeyOf(PictureRef source, string sourceName)
    {
        // The fragment and the attributes choose what is drawn from the same file (a page, a view, a theme, a scale), so they
        // are part of the key: two sets of options of one file are two pictures
        var options = PictureOptions.KeyOf(source.Options);
        if (source.Text is { } text)
        {
            return $"text|{ProjectPaths.FolderOf(sourceName)}|{source.Extension}|{options}|{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";
        }

        return $"file|{ProjectPaths.FolderOf(sourceName)}|{source.Path}|{source.Fragment}|{options}";
    }

    /// <summary>
    ///     Gets the source of a picture: the text of an inline diagram, or a file read through the resolver.
    /// </summary>
    private Source LoadSource(PictureRef source, string sourceName)
    {
        // Every kind that CanvasNet draws is accepted; the extension chooses the kind, so no other file is read
        var extension = source.Extension.ToLowerInvariant();
        if (!CanvasNetViewer.Extensions.Contains(extension, StringComparer.Ordinal))
        {
            var kind = extension.Length == 0 ? "has no file extension" : $"is a '{extension}' file";
            return Refused(new PictureProblem(
                DiagnosticCodes.ImageNotDecodable,
                $"The image '{source.Path ?? source.Extension}' {kind}, which is not supported; CanvasNet draws the file extensions {string.Join(' ', CanvasNetViewer.Extensions)} (PNG, JPEG, GIF, BMP, TIFF and JPEG 2000 pictures, SVG, PDF pages, PowerPoint slides, Visio pages, OpenSCAD models, Mermaid, PlantUML, Vega-Lite, and MathML)."));
        }

        var folder = ProjectPaths.FolderOf(sourceName);
        if (source.Text is { } text)
        {
            // An inline diagram names its files relative to the Markdown file, so it has a location in that folder
            var (location, resources) = InlineLocation(folder, extension);
            return new Source(Encoding.UTF8.GetBytes(text), location, resources, null, null, source.Options);
        }

        var path = source.Path ?? string.Empty;
        if (_content is null)
        {
            return Refused(new PictureProblem(
                DiagnosticCodes.ImageNotFound,
                $"The image '{path}' cannot be read: there is no file scope or resource resolver (compile a file or a project, set CompileOptions.Resources, or use a diagram written in the Markdown)."));
        }

        // Next to the Markdown file first, then the resource folders, then the path as written
        var candidates = new List<string>();
        foreach (var baseFolder in _folders.Prepend(folder))
        {
            if (ProjectPaths.TryResolve(path, baseFolder, baseFolder, out var resolved, out _) && !candidates.Contains(resolved))
            {
                candidates.Add(resolved);
            }
        }

        if (!candidates.Contains(path))
        {
            candidates.Add(path);
        }

        var (bytes, found) = ReadFirst(candidates, path, out var problem);
        return bytes is null
            ? Refused(new PictureProblem(DiagnosticCodes.ImageNotFound, problem))
            : new Source(bytes, found, _resources, null, source.Fragment, source.Options);
    }

    /// <summary>
    ///     Makes the source that stands for a problem.
    /// </summary>
    /// <param name="problem">The problem.</param>
    /// <returns>A source without bytes.</returns>
    private Source Refused(PictureProblem problem) => new(null, ContentLocation.Root, _resources, problem);

    /// <summary>
    ///     Makes the location of an inline diagram and the resolver its files are read through: the diagram lies in the folder
    ///     of the Markdown file, so a relative file it names starts there.
    /// </summary>
    /// <param name="folder">The folder of the Markdown source as text; empty for the base folder.</param>
    /// <param name="extension">The extension that names the kind of diagram.</param>
    /// <returns>The location, and the resolver.</returns>
    private (ContentLocation Location, IResourceResolver Resources) InlineLocation(string folder, string extension)
    {
        var name = "picture" + extension;
        if (folder.Length == 0)
        {
            return (ContentLocation.Parse(name), _resources);
        }

        // A folder that is a logical location holds the diagram; a rooted folder has no location, so the references that
        // start from the root of the resolver are made to start from the folder
        if (ContentLocation.TryParse(folder, out var location, out _) && location.TryResolveInFolder(name, out var diagram, out _))
        {
            return (diagram, _resources);
        }

        return (ContentLocation.Parse(name), new AnchoredResources(_resources, ContentLocation.Parse(name), folder));
    }

    /// <summary>
    ///     Decodes or draws a picture at a width and remembers the outcome.
    /// </summary>
    private (Picture? Picture, PictureProblem? Problem) Decode(string key, Source data, string extension, int width, double rasterScale, bool isDiagram)
    {
        if (_pictures.TryGetValue((key, width), out var known))
        {
            return known;
        }

        var outcome = DecodeUncached(data, extension, width, rasterScale, isDiagram);
        _pictures[(key, width)] = outcome;
        return outcome;
    }

    /// <summary>
    ///     Decodes or draws a picture at a width without remembering the outcome: a PNG or JPEG file that the PDF library embeds is passed through at the natural size, anything else is decoded or drawn by CanvasNet.
    /// </summary>
    /// <param name="data">The bytes of the file or the text of the diagram, where it is, the resolver that the files the picture names are read through, and the fragment and attributes that choose what to draw.</param>
    /// <param name="extension">The extension of the source, which tells a raster file (whose pixels are the picture) from a source that is drawn at any size.</param>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <param name="rasterScale">The scale of the pictures that a composition embeds as pixels (1 is 96 dpi).</param>
    /// <param name="isDiagram">Whether the source is a vector source that could not be a drawing, which words a problem as a diagram.</param>
    /// <returns>The picture, or the problem when it cannot be used.</returns>
    private static (Picture? Picture, PictureProblem? Problem) DecodeUncached(Source data, string extension, int width, double rasterScale, bool isDiagram)
    {
        var bytes = data.Bytes!;
        var isRaster = RasterExtensions.Contains(extension);
        var isPng = isRaster && bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        var isJpeg = isRaster && bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;

        // PNG and JPEG files that the PDF library can embed go in unchanged, which keeps them exact and small; a size or a
        // background needs the pixels drawn again by CanvasNet, a scale only changes the size that the picture is placed at
        var options = PictureOptions.Read(data.Options);
        if (width == 0 && (isPng || isJpeg) && options.KeepsPixels)
        {
            try
            {
                var image = isPng ? PdfImage.FromPng(bytes) : PdfImage.FromJpeg(bytes);
                var (scaledWidth, scaledHeight) = options.Natural(image.Width, image.Height);
                return (new Picture(image, scaledWidth, scaledHeight, false, []) { Problems = UnusedParameters(data, extension) }, null);
            }
            catch (PdfFormatException ex) when (isPng)
            {
                // The documented PNG subset check found the file malformed (signature, chunk, CRC, header): decoding cannot help
                return (null, new PictureProblem(DiagnosticCodes.ImageNotDecodable, $"The PNG file is damaged: {ex.Message}"));
            }
            catch (PdfUnsupportedFeatureException ex) when (isPng && !NeedsPixelDecoding(ex))
            {
                // A reason that the documented PNG subset does not list: report it rather than guess
                return (null, new PictureProblem(DiagnosticCodes.ImageNotDecodable, $"The PNG file cannot be used: {ex.Message}"));
            }
            catch (Exception ex) when (ex is PdfFormatException or PdfUnsupportedFeatureException)
            {
                // A PNG with alpha, interlacing, or palette transparency (the codes of the documented subset) or a JPEG the
                // PDF library cannot embed (CMYK and the like): CanvasNet decodes them to pixels below
            }
        }

        // The pixels of a raster file are the picture; every other source can be drawn again at another resolution
        return PictureRenderer.Rasterize(bytes, NamedFor(data.Location, extension, isPng, isJpeg), data.Request(rasterScale), width, !isRaster, isDiagram);
    }

    /// <summary>
    ///     Makes the problems for the parameters of a PNG or JPEG file that is passed to the PDF file unchanged: CanvasNet is not
    ///     asked to draw it, so it cannot say which parameters the file does not use, and a raster file uses none but the scale.
    /// </summary>
    /// <param name="data">The picture with its fragment and attributes.</param>
    /// <param name="extension">The extension of the source, in lower case.</param>
    /// <returns>One problem for each attribute (other than <c>scale</c>) and each parameter of the fragment; none when there are none.</returns>
    private static List<PictureProblem> UnusedParameters(Source data, string extension)
    {
        var unused = new List<string>();
        foreach (var (name, _) in data.Options ?? [])
        {
            if (!name.Equals("scale", StringComparison.OrdinalIgnoreCase))
            {
                unused.Add($"the attribute '{name}'");
            }
        }

        foreach (var part in (data.Fragment ?? string.Empty).Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            unused.Add($"the fragment parameter '{part.Split('=', 2)[0]}'");
        }

        return [.. unused.Select(what => new PictureProblem(
            DiagnosticCodes.PictureOptionIgnored,
            $"A picture option is not used as written: {what} is not used by a '{extension.TrimStart('.')}' picture and is ignored."))];
    }

    /// <summary>
    ///     Gives a picture the location that CanvasNet is told: the location it was found at, except that a raster file is
    ///     named for the kind that its first bytes tell (as before), and an extension written in capitals is written as the
    ///     kind it is, because the extension chooses the format.
    /// </summary>
    /// <param name="location">The location the picture was found at.</param>
    /// <param name="extension">The extension of the source, in lower case.</param>
    /// <param name="isPng">Whether the first bytes are those of a PNG file.</param>
    /// <param name="isJpeg">Whether the first bytes are those of a JPEG file.</param>
    /// <returns>The location to give to CanvasNet.</returns>
    private static ContentLocation NamedFor(ContentLocation location, string extension, bool isPng, bool isJpeg)
    {
        ContentLocation named;
        if (isPng || isJpeg)
        {
            var content = isPng ? "picture.png" : "picture.jpg";
            return location.Folder.TryResolveInFolder(content, out named, out _) ? named : location;
        }

        var written = location.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            && !location.Name.EndsWith(extension, StringComparison.Ordinal);
        return written && location.Folder.TryResolveInFolder(location.Name[..^extension.Length] + extension, out named, out _)
            ? named
            : location;
    }

    /// <summary>
    ///     Determines whether the PDF library refused a PNG because its pixels would have to be decoded, which CanvasNet can do.
    /// </summary>
    /// <remarks>
    ///     These are the rejections that the documented PNG subset of <see cref="PdfImage.FromPng(ReadOnlySpan{byte})"/> lists by code:
    ///     an alpha channel, Adam7 interlacing, palette transparency that is not one range of fully transparent entries,
    ///     and an unknown critical chunk. Nothing else is guessed at.
    /// </remarks>
    /// <param name="exception">The exception of <see cref="PdfImage.FromPng(ReadOnlySpan{byte})"/>.</param>
    /// <returns><see langword="true"/> when decoding the pixels may give an embeddable image.</returns>
    private static bool NeedsPixelDecoding(PdfUnsupportedFeatureException exception) =>
        exception.Code is PdfErrorCodes.ImagePngAlpha
            or PdfErrorCodes.ImagePngInterlaced
            or PdfErrorCodes.ImagePngPaletteTransparency
            or PdfErrorCodes.ImageUnsupported;

    /// <summary>
    ///     Finds and decodes the image of a layer.
    /// </summary>
    /// <param name="source">The path of the image as written in the layer.</param>
    /// <returns>The image, or the reason it cannot be used.</returns>
    private (PdfImage? Image, string Problem) Load(string source)
    {
        if (_content is null && _layers is null)
        {
            return (null, $"The image '{source}' cannot be read: there is no file scope or resource resolver.");
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            return (null, "An image layer has no path.");
        }

        var (bytes, problem) = Find(source);
        if (bytes is null)
        {
            return (null, problem);
        }

        try
        {
            var isPng = bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
            var isJpeg = bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;
            if (!isPng && !isJpeg)
            {
                return (null, $"The image '{source}' is neither a PNG nor a JPEG file.");
            }

            // The same decoding as the pictures of figures: a file that the PDF library embeds as it is stays exact,
            // and a PNG with an alpha channel or interlacing is decoded to pixels instead of being refused
            var extension = isPng ? ".png" : ".jpg";
            var (picture, picProblem) = DecodeUncached(new Source(bytes, ContentLocation.Parse("image" + extension), NoResources.Instance, null), extension, 0, 1, false);
            return picture is null
                ? (null, $"The image '{source}' cannot be used: {picProblem!.Message}")
                : (picture.Image, string.Empty);
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfUnsupportedFeatureException)
        {
            return (null, $"The image '{source}' cannot be used: {ex.Message}");
        }
    }

    /// <summary>
    ///     Finds the file of the image of a layer: as written first, then in the resource folders.
    /// </summary>
    /// <param name="source">The path as written.</param>
    /// <returns>The bytes, or <see langword="null"/> with the reason when no file was read.</returns>
    private (byte[]? Bytes, string Problem) Find(string source)
    {
        var candidates = new List<string> { source };
        foreach (var folder in _folders)
        {
            if (ProjectPaths.TryResolve(source, folder, folder, out var resolved, out _))
            {
                candidates.Add(resolved);
            }
        }

        var (bytes, _) = ReadFirst(candidates, source, _layers ?? _resources, out var problem);
        return (bytes, problem);
    }

    /// <summary>
    ///     Reads the first of several candidate paths that is a file: a miss goes on to the next candidate, and any other
    ///     refusal stops the search and is the reason.
    /// </summary>
    /// <param name="candidates">The paths in the order they are tried.</param>
    /// <param name="source">The path as the author wrote it, for messages.</param>
    /// <param name="problem">Receives the reason when nothing was read.</param>
    /// <returns>The bytes with the location they were found at, or <see langword="null"/> bytes when no candidate could be read.</returns>
    private (byte[]? Bytes, ContentLocation Location) ReadFirst(IReadOnlyList<string> candidates, string source, out string problem) =>
        ReadFirst(candidates, source, _resources, out problem);

    /// <summary>
    ///     Reads the first of several candidate paths that is a file through a resolver: a miss goes on to the next
    ///     candidate, and any other refusal stops the search and is the reason.
    /// </summary>
    /// <param name="candidates">The paths in the order they are tried.</param>
    /// <param name="source">The path as the author wrote it, for messages.</param>
    /// <param name="resolver">The resolver the files are read through.</param>
    /// <param name="problem">Receives the reason when nothing was read.</param>
    /// <returns>The bytes with the location they were found at, or <see langword="null"/> bytes when no candidate could be read.</returns>
    private static (byte[]? Bytes, ContentLocation Location) ReadFirst(IReadOnlyList<string> candidates, string source, IResourceResolver resolver, out string problem)
    {
        problem = string.Empty;
        string? unreadable = null;
        foreach (var candidate in candidates)
        {
            try
            {
                if (resolver.TryOpen(candidate, ContentLocation.Root, out var resource, out var decision))
                {
                    using (resource)
                    {
                        using var copy = new MemoryStream();
                        resource.Stream.CopyTo(copy);
                        return (copy.ToArray(), resource.Location);
                    }
                }

                if (decision.IsMissing())
                {
                    continue;
                }

                // A refusal is final: the roots, the link mode, the limits, or the resolver said no, and why
                var hint = string.IsNullOrWhiteSpace(decision.Hint) ? string.Empty : $" {decision.Hint}";
                problem = $"The image '{source}' was not found or may not be read through the file scope: {decision.Message}{hint}";
                return (null, ContentLocation.Root);
            }
            catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
            {
                // An existing file that cannot be read: remember why and try the other candidates, which may be readable
                unreadable ??= ex.Message;
            }
        }

        // Nothing was read: a file that exists but cannot be read is the most useful reason
        problem = unreadable is not null
            ? $"The image '{source}' cannot be read: {unreadable}"
            : $"The image '{source}' was not found (looked next to the Markdown file, in the resource path, and as written).";
        return (null, ContentLocation.Root);
    }
}
