using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.CanvasNet.Canvas;
using DemaConsulting.CanvasNet.Files;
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
/// <param name="PixelWidth">The width in pixels (for a drawing, the width of the pixel drawing of the same picture, which gives the natural size).</param>
/// <param name="PixelHeight">The height in pixels (for a drawing, the height of the pixel drawing of the same picture).</param>
/// <param name="IsVector">Whether the picture comes from a vector source (SVG or a diagram); one drawn as pixels can be drawn again at another resolution.</param>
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
    string? FallbackReason = null);

/// <summary>
///     Why a picture cannot be used.
/// </summary>
/// <param name="Code">The diagnostic code that reports the problem.</param>
/// <param name="Message">The reason.</param>
internal sealed record PictureProblem(string Code, string Message);

/// <summary>
///     The images that the layers of a theme and the figures of a document draw: found through the file scope,
///     decoded once, and shared.
/// </summary>
/// <remarks>
///     <para>
///         An image path of a theme layer is looked for as written (the theme loader has already made a path that is
///         written in a theme file relative to that file's folder), then in the resource folders of the project in order. A
///         file is read with <see cref="Scope.TryReadAllBytes"/>, so the roots and link mode of the scope apply. The format
///         is told by the first bytes (PNG or JPEG), not by the file extension.
///     </para>
///     <para>
///         The picture of a figure (<see cref="TryGetPicture"/>) is looked for next to the Markdown file first, then in
///         the resource folders, then as written. PNG and JPEG files that the PDF library can embed are passed through
///         unchanged; every other raster format, the PNG kinds the PDF library refuses by a specific error code (an alpha
///         channel, interlacing, palette transparency, an unknown critical chunk), and JPEG files it cannot embed are decoded
///         by CanvasNet into pixels. A damaged PNG is reported without decoding. A file is never given to CanvasNet by path:
///         the bytes come through the scope.
///     </para>
///     <para>
///         The vector sources (SVG, Mermaid, PlantUML, Vega-Lite) are drawn as vectors when they can be: an SVG is translated
///         by <see cref="SvgTranslator"/>, and the SVG of a diagram is exported by <see cref="CanvasNetSvgExport"/> (through
///         the private scratch folder of the library, under every file scope) and translated the same way. The drawing has the natural size that the pixel
///         drawing has, so the layout is identical. A source that cannot be drawn as vectors (a gradient, a pattern, a
///         character that no bundled font has, too many operations, a scratch folder that cannot be made) is drawn
///         into pixels by CanvasNet as before, and the reason is kept in <see cref="Picture.FallbackReason"/> for the
///         caller to report. A mistake in the source is a problem, not a fallback.
///     </para>
///     <para>
///         A problem is reported once as <see cref="DiagnosticCodes.ImageProblem"/> by whoever asked; the library only
///         remembers the reason. The scope is kept so that the path of an image that is only known when pages are
///         laid out (a field such as <c>{part.hero}</c>) can be read then: the caller must not dispose the scope before
///         the document is compiled. Paths that a theme writes literally are read when the project is loaded.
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
    ///     The kinds of files (by extension) that are drawn from vector sources.
    /// </summary>
    private static readonly HashSet<string> VectorExtensions = new(StringComparer.Ordinal)
    {
        ".svg", ".mmd", ".mermaid", ".puml", ".pu", ".plantuml", ".vl", ".vl.json", ".mml"
    };

    /// <summary>
    ///     The kinds of diagram sources (by extension) whose SVG is exported by CanvasNet and drawn as vectors. MathML
    ///     equations are not among them: their math layout is drawn by CanvasNet, so they are always pixels.
    /// </summary>
    private static readonly HashSet<string> DiagramExtensions = new(StringComparer.Ordinal)
    {
        ".mmd", ".mermaid", ".puml", ".pu", ".plantuml", ".vl", ".vl.json"
    };

    /// <summary>
    ///     The kinds of raster files (by extension) that CanvasNet reads when the PDF library cannot embed the file as it is.
    /// </summary>
    private static readonly HashSet<string> RasterExtensions = new(StringComparer.Ordinal)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff"
    };

    /// <summary>
    ///     The policy that every render of CanvasNet in this library runs under: it denies every file that a picture names.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The bytes of a picture come through the file scope (or from the text of a diagram), and CanvasNet is given them as
    ///         a stream with a name, never a path and never a folder to look in. CanvasNet resolves no file reference of
    ///         a stream without a folder (the image of an SVG, the data of a chart, the include of a diagram), and this policy
    ///         makes that a promise of the library instead of a behavior of one version of the package: its default policy
    ///         allows every local file, so a later version that looks somewhere by default would read what the scope may not
    ///         allow. The policy is the same for every scope (none, one that confines file access, or a trusted one), because
    ///         a file that a picture names is not read by CanvasNet but, if ever wanted, by the library through the scope.
    ///     </para>
    ///     <para>
    ///         The export of a diagram to SVG reads a file of its own private scratch folder and has its own policy, confined to
    ///         that folder (see <see cref="CanvasNetSvgExport"/>), whatever the file scope of the compile. The one file that
    ///         a picture may name is the data file of a Vega-Lite chart: the library reads it through the file scope, which
    ///         decides on the file that is really opened, and gives the renderer only the approved bytes, as a copy in the
    ///         scratch folder (see <see cref="ChartDataPaths"/>), on the export route and on the route that draws pixels alike.
    ///     </para>
    /// </remarks>
    internal static FileAccessPolicy PictureFileAccess { get; } = FileAccessPolicy.FromDelegate(
        "no-linked-files",
        static _ => FileAccessDecision.Deny(
            "PrintMark gives CanvasNet the picture itself, never a file that the picture names",
            "draw everything that the picture shows in the picture itself"));

    /// <summary>
    ///     Makes the options of a render of CanvasNet: the width (or the natural size), the limit on pixels, the policy that
    ///     denies every file that the picture names, and no folder to look in.
    /// </summary>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <returns>The options.</returns>
    internal static ViewerRenderOptions PictureOptions(int width) => new()
    {
        Width = width > 0 ? width : null,
        MaxDecodedPixels = MaxDecodedPixels,
        FileAccess = PictureFileAccess
    };

    /// <summary>
    ///     Makes the options of a render of a chart whose approved data files are in a private folder: the folder to look in,
    ///     and a policy that allows that folder alone.
    /// </summary>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <param name="folder">The private folder that holds the copies of the data files.</param>
    /// <returns>The options.</returns>
    internal static ViewerRenderOptions PictureOptions(int width, string folder) => new()
    {
        Width = width > 0 ? width : null,
        MaxDecodedPixels = MaxDecodedPixels,
        Folder = folder,
        FileAccess = FileAccessPolicy.UnderRoots(folder)
    };

    /// <summary>
    ///     The file scope images are read through, or <see langword="null"/> for a library with no files.
    /// </summary>
    private readonly Scope? _scope;

    /// <summary>
    ///     Reads the bytes of a file that exists; the scope's own reader unless a test supplies another.
    /// </summary>
    private readonly FileReader? _reader;

    /// <summary>
    ///     Exports the SVG of a diagram; CanvasNet through a scratch folder unless a test supplies another.
    /// </summary>
    private readonly SvgExporter _exporter;

    /// <summary>
    ///     The resource folders searched after the path as written.
    /// </summary>
    private readonly IReadOnlyList<string> _folders;

    /// <summary>
    ///     The images of layers by the path as written: the image, or the reason it cannot be used.
    /// </summary>
    private readonly Dictionary<string, (PdfImage? Image, string Problem)> _cache = new(StringComparer.Ordinal);

    /// <summary>
    ///     The bytes of the sources of figures by key (see <see cref="KeyOf"/>): the bytes, or the reason they cannot be had.
    /// </summary>
    private readonly Dictionary<string, (byte[]? Bytes, PictureProblem? Problem)> _sources = new(StringComparer.Ordinal);

    /// <summary>
    ///     The data files of the charts by source key, as the file scope allowed them to be read.
    /// </summary>
    private readonly Dictionary<string, IReadOnlyList<ChartFile>> _chartFiles = new(StringComparer.Ordinal);

    /// <summary>
    ///     The decoded or drawn pictures by source key and pixel width (0 for the natural size).
    /// </summary>
    private readonly Dictionary<(string Key, int Width), (Picture? Picture, PictureProblem? Problem)> _pictures = [];

    /// <summary>
    ///     The outcome of the attempt to draw a vector source as a drawing, by source key.
    /// </summary>
    private readonly Dictionary<string, VectorOutcome> _drawings = new(StringComparer.Ordinal);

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
    /// <param name="scope">The file scope images are read through, or <see langword="null"/> for a library with no files.</param>
    /// <param name="folders">The resource folders searched after the path as written.</param>
    public ImageLibrary(Scope? scope, IReadOnlyList<string> folders)
        : this(scope, folders, scope is null ? null : scope.TryReadAllBytes)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageLibrary"/> class with its own way of reading the bytes of a file.
    /// </summary>
    /// <remarks>
    ///     The scope still decides whether a file exists and may be asked about; only the reading of a file that exists
    ///     goes through <paramref name="reader"/>. This lets a test produce a read failure on every operating system,
    ///     which the file system cannot do without privileges or platform-specific tricks. The behavior of the library
    ///     is the same as with the scope's own reader.
    /// </remarks>
    /// <param name="scope">The file scope images are looked for through, or <see langword="null"/> for a library with no files.</param>
    /// <param name="folders">The resource folders searched after the path as written.</param>
    /// <param name="reader">Reads the bytes of an existing file, or <see langword="null"/> for a library with no files.</param>
    internal ImageLibrary(Scope? scope, IReadOnlyList<string> folders, FileReader? reader)
        : this(scope, folders, reader, null)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageLibrary"/> class with its own ways of reading a file and of
    ///     exporting a diagram.
    /// </summary>
    /// <remarks>
    ///     The exporter lets a test produce a failing or missing export on every operating system, which the file system and
    ///     CanvasNet cannot do on demand; the behavior of the library is the same as with CanvasNet's own export.
    /// </remarks>
    /// <param name="scope">The file scope images are looked for through, or <see langword="null"/> for a library with no files.</param>
    /// <param name="folders">The resource folders searched after the path as written.</param>
    /// <param name="reader">Reads the bytes of an existing file, or <see langword="null"/> for the way of <paramref name="scope"/> (and no files without a scope).</param>
    /// <param name="exporter">Exports the SVG of a diagram, or <see langword="null"/> for the export through a private scratch folder.</param>
    internal ImageLibrary(Scope? scope, IReadOnlyList<string> folders, FileReader? reader, SvgExporter? exporter)
    {
        _scope = scope;
        _folders = folders;
        _reader = reader ?? (scope is null ? null : scope.TryReadAllBytes);
        _exporter = exporter ?? CanvasNetSvgExport.Export;
    }

    /// <summary>
    ///     Reads the bytes of a file like <see cref="Scope.TryReadAllBytes"/>: true with the bytes when the file was read,
    ///     false with the reason when it was refused, and an exception when the operating system fails.
    /// </summary>
    /// <param name="path">The path as written.</param>
    /// <param name="content">Receives the bytes when the file was read.</param>
    /// <param name="decision">Receives the decision of the read.</param>
    /// <returns><see langword="true"/> when the file was read.</returns>
    internal delegate bool FileReader(string path, out byte[]? content, out PathDecision decision);

    /// <summary>
    ///     Exports the SVG of a diagram.
    /// </summary>
    /// <param name="source">The bytes of the diagram text.</param>
    /// <param name="extension">The extension that names the kind of diagram.</param>
    /// <param name="files">The data files of a chart that the file scope allowed to be read (none for any other diagram).</param>
    /// <returns>The SVG with its natural size, a problem with the source, or the reason that nothing was exported.</returns>
    internal delegate SvgExportResult SvgExporter(byte[] source, string extension, IReadOnlyList<ChartFile> files);

    /// <summary>
    ///     Gets a library that finds no image: a new library for every call, because a library caches the pictures that
    ///     it draws (and is not safe for concurrent use), so a shared instance would let compilations race on its
    ///     caches and keep every diagram image alive for the life of the process.
    /// </summary>
    public static ImageLibrary None => new(null, []);

    /// <summary>
    ///     Makes the library for one compilation of a loaded project: the same scope, folders, reader, and exporter, the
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
    ///         compilations is not served from an older one). The pictures that the layers share are immutable.
    ///     </para>
    ///     <para>
    ///         The library that this method is called on must not be written to after it is shared; the loader only calls
    ///         <see cref="TryGet"/> on it before the project exists.
    ///     </para>
    /// </remarks>
    /// <returns>A new library for one compilation.</returns>
    public ImageLibrary ForCompilation()
    {
        var copy = new ImageLibrary(_scope, _folders, _reader, _exporter);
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
    ///         Mermaid, PlantUML, Vega-Lite) is a drawing with the natural size of its pixel drawing whenever
    ///         <see cref="SvgTranslator"/> can draw it exactly (a diagram is exported through the private scratch folder, under every file scope), and
    ///         then both asks give the same drawing, which is sharp at any size. Otherwise the picture is drawn into pixels
    ///         and <see cref="Picture.FallbackReason"/> tells why: the pixels are drawn again when those needed at the dpi of
    ///         the style differ from the ones it has by more than ten percent; the width is limited by the style, by 8192
    ///         pixels, and by 16 million pixels in all. Pictures are cached by their source and width, so the same diagram
    ///         used twice is drawn once.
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

        // A vector source is a drawing when it can be one; otherwise the reason goes with the pixels that are drawn instead
        string? fallbackReason = null;
        if (source.Extension == ".svg" || DiagramExtensions.Contains(source.Extension))
        {
            if (!_drawings.TryGetValue(key, out var drawn))
            {
                drawn = Draw(key, data.Bytes, source.Extension, fonts);
                _drawings[key] = drawn;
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

        var natural = Decode(key, data.Bytes, source.Extension, 0);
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
                && Decode(key, data.Bytes, source.Extension, target).Picture is { } redrawn)
            {
                // A failed second drawing keeps the first one, which is only less sharp
                picture = redrawn;
            }
        }

        if (fallbackReason is not null)
        {
            picture = picture with { FallbackReason = fallbackReason };
        }

        return true;
    }

    /// <summary>
    ///     Tries to make a drawing of a vector source: an SVG is translated as it is, and a diagram is exported to SVG first.
    /// </summary>
    /// <remarks>
    ///     The natural size comes from CanvasNet (the pixel drawing at the natural size for an SVG, the size in the export for
    ///     a diagram), so that the picture takes the place that the pixels took. A source that CanvasNet refuses is a problem,
    ///     reported as before; anything else that prevents the drawing gives the reason and no drawing.
    /// </remarks>
    /// <param name="key">The key of the source.</param>
    /// <param name="bytes">The bytes of the SVG file or the text of the diagram.</param>
    /// <param name="extension">The extension of the source.</param>
    /// <param name="fonts">The fonts that the text is drawn with.</param>
    /// <returns>The drawing as a picture, a problem with the source, or the reason that the source is drawn as pixels.</returns>
    private VectorOutcome Draw(string key, byte[] bytes, string extension, FontLibrary fonts)
    {
        string svg;
        int width;
        int height;
        IReadOnlyList<string> notes;
        if (extension == ".svg")
        {
            // The pixel drawing at the natural size tells the size, the notes, and whether CanvasNet accepts the SVG at all
            var natural = Decode(key, bytes, extension, 0);
            if (natural.Picture is null)
            {
                return new VectorOutcome(null, natural.Problem, string.Empty);
            }

            if (!TryDecodeUtf8(bytes, out svg))
            {
                return new VectorOutcome(null, null, "the SVG file is not UTF-8 text");
            }

            (width, height, notes) = (natural.Picture.PixelWidth, natural.Picture.PixelHeight, natural.Picture.Notes);
        }
        else
        {
            var export = _exporter(bytes, extension, FilesOf(key));
            if (export.Problem is not null)
            {
                return new VectorOutcome(null, export.Problem, string.Empty);
            }

            if (export.Svg is null)
            {
                return new VectorOutcome(null, null, export.Reason);
            }

            (svg, width, height, notes) = (export.Svg, export.Width, export.Height, export.Notes);
        }

        // The notes of the pixel drawing of an SVG file say what the pixels leave out (text without its dominant baseline, for
        // one); the drawing is made from the SVG itself and does not leave that out, so they would be false for it. A
        // diagram's notes come from the export, which is the picture that is drawn, so they stay
        IReadOnlyList<string> kept = extension == ".svg" ? Array.Empty<string>() : notes;
        return SvgTranslator.TryTranslate(svg, width, height, fonts, MaxVectorOperations, out var drawing, out var reason)
            ? new VectorOutcome(new Picture(null, width, height, true, kept, drawing), null, string.Empty)
            : new VectorOutcome(null, null, reason);
    }

    /// <summary>
    ///     Decodes the bytes of a text file as UTF-8 (a byte order mark is dropped), without accepting bytes that are not UTF-8.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="text">Receives the text.</param>
    /// <returns><see langword="true"/> when the bytes are valid UTF-8.</returns>
    private static bool TryDecodeUtf8(byte[] bytes, out string text)
    {
        try
        {
            text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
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
    /// <param name="sourceName">The name of the Markdown source, whose folder is part of the key of a file.</param>
    /// <returns>The key: a hash of the text of an inline diagram, or the folder and path of a file.</returns>
    private static string KeyOf(PictureRef source, string sourceName)
    {
        if (source.Text is { } text)
        {
            // A fenced chart names its data files relative to the Markdown file, so the same fence in another folder is another source
            var folder = source.Extension is ".vl" or ".vl.json" ? ProjectPaths.FolderOf(sourceName) : string.Empty;
            return $"text|{folder}|{source.Extension}|{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";
        }

        return $"file|{ProjectPaths.FolderOf(sourceName)}|{source.Path}";
    }

    /// <summary>
    ///     Gets the bytes of the source of a picture: the text of an inline diagram, or a file read through the scope.
    /// </summary>
    private (byte[]? Bytes, PictureProblem? Problem) LoadSource(PictureRef source, string sourceName)
    {
        if (!VectorExtensions.Contains(source.Extension) && !RasterExtensions.Contains(source.Extension))
        {
            var kind = source.Extension.Length == 0 ? "has no file extension" : $"is a '{source.Extension}' file";
            return (null, new PictureProblem(
                DiagnosticCodes.ImageNotDecodable,
                $"The image '{source.Path ?? source.Extension}' {kind}, which is not supported; use PNG, JPEG, GIF, BMP, TIFF, SVG, Mermaid (.mmd), PlantUML (.puml), or Vega-Lite (.vl.json)."));
        }

        if (source.Text is { } text)
        {
            // A fenced chart names its data files relative to the Markdown file
            return AnchorChart(KeyOf(source, sourceName), Encoding.UTF8.GetBytes(text), source.Extension, ProjectPaths.FolderOf(sourceName));
        }

        var path = source.Path ?? string.Empty;
        if (_scope is null)
        {
            return (null, new PictureProblem(
                DiagnosticCodes.ImageNotFound,
                $"The image '{path}' cannot be read: there is no file scope (compile a file or a project, or use a diagram written in the Markdown)."));
        }

        // Next to the Markdown file first, then the resource folders, then the path as written
        var folder = ProjectPaths.FolderOf(sourceName);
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

        var bytes = ReadFirst(candidates, path, out var code, out var message, out var found);

        // A chart in a file names its data files relative to the folder that the file was found in
        return bytes is null
            ? (null, new PictureProblem(code, message))
            : AnchorChart(KeyOf(source, sourceName), bytes, source.Extension, ProjectPaths.FolderOf(found!));
    }

    /// <summary>
    ///     Reads the data files of a Vega-Lite chart through the file scope and gives the chart the names of the copies; any
    ///     other source is unchanged. A data file that the scope refuses, or that is missing, is a problem with the diagram.
    /// </summary>
    /// <param name="key">The key of the source, under which the data files are remembered.</param>
    /// <param name="bytes">The bytes of the source.</param>
    /// <param name="extension">The extension of the source.</param>
    /// <param name="folder">The folder that relative addresses of the source start from.</param>
    /// <returns>The bytes to draw from, or the problem.</returns>
    private (byte[]? Bytes, PictureProblem? Problem) AnchorChart(string key, byte[] bytes, string extension, string folder)
    {
        if (extension is not (".vl" or ".vl.json"))
        {
            return (bytes, null);
        }

        var chart = ChartDataPaths.Anchor(bytes, folder, _scope);
        if (chart.Problem is not null)
        {
            return (null, new PictureProblem(DiagnosticCodes.DiagramRenderFailed, chart.Problem));
        }

        _chartFiles[key] = chart.Files;
        return (chart.Json, null);
    }

    /// <summary>
    ///     Gets the data files of a chart that the file scope approved.
    /// </summary>
    /// <param name="key">The key of the source.</param>
    /// <returns>The files, none for a source that is not a chart or has no data file.</returns>
    private IReadOnlyList<ChartFile> FilesOf(string key) =>
        _chartFiles.TryGetValue(key, out var files) ? files : [];

    /// <summary>
    ///     Decodes or draws a picture at a width and remembers the outcome.
    /// </summary>
    private (Picture? Picture, PictureProblem? Problem) Decode(string key, byte[] bytes, string extension, int width)
    {
        if (_pictures.TryGetValue((key, width), out var known))
        {
            return known;
        }

        var outcome = DecodeUncached(bytes, extension, width, FilesOf(key));
        _pictures[(key, width)] = outcome;
        return outcome;
    }

    /// <summary>
    ///     Decodes or draws a picture at a width without remembering the outcome: a PNG or JPEG file that the PDF library embeds is passed through at the natural size, anything else is decoded or drawn by CanvasNet.
    /// </summary>
    /// <param name="bytes">The bytes of the file or the text of the diagram.</param>
    /// <param name="extension">The extension of the source, which tells a vector source and a raster format that has no signature check.</param>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <param name="files">The data files of a chart that the file scope approved, or none.</param>
    /// <returns>The picture, or the problem when it cannot be used.</returns>
    private static (Picture? Picture, PictureProblem? Problem) DecodeUncached(byte[] bytes, string extension, int width, IReadOnlyList<ChartFile> files)
    {
        var isPng = bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        var isJpeg = bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;
        var isVector = VectorExtensions.Contains(extension);

        // PNG and JPEG files that the PDF library can embed go in unchanged, which keeps them exact and small
        if (width == 0 && (isPng || isJpeg))
        {
            try
            {
                var image = isPng ? PdfImage.FromPng(bytes) : PdfImage.FromJpeg(bytes);
                return (new Picture(image, image.Width, image.Height, false, []), null);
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

        var effective = extension;
        if (isPng)
        {
            effective = ".png";
        }
        else if (isJpeg)
        {
            effective = ".jpg";
        }
        return Render(bytes, "picture" + effective, width, isVector, files);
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
    ///     Decodes or draws a picture with CanvasNet and wraps the pixels as an image of the PDF file.
    /// </summary>
    private static (Picture? Picture, PictureProblem? Problem) Render(byte[] bytes, string fileName, int width, bool isVector, IReadOnlyList<ChartFile> files)
    {
        ScratchDirectory? scratch = null;
        try
        {
            using var stream = new MemoryStream(bytes, false);

            // A chart that has data files is drawn with the copies that the file scope approved, in a private folder that is
            // the only place the renderer may look; anything else is given no folder and a policy that denies every file
            ViewerRenderOptions options;
            if (files.Count > 0)
            {
                scratch = ScratchDirectory.Create("pm_vec_");
                foreach (var file in files)
                {
                    scratch.Write(file.Name, file.Bytes);
                }

                options = PictureOptions(width, scratch.Path);
            }
            else
            {
                options = PictureOptions(width);
            }

            using var rendered = CanvasNetViewer.Render(stream, fileName, options);
            var surface = rendered.Surface;
            var pixels = new byte[checked(surface.Width * surface.Height * 4)];
            for (var y = 0; y < surface.Height; y++)
            {
                surface.GetRowSpanBytes(y).CopyTo(pixels.AsSpan(y * surface.Width * 4));
            }

            var image = PdfImage.FromPixels(pixels, surface.Width, surface.Height, PdfPixelFormat.Rgba32);
            var notes = rendered.Diagnostics.Select(note => note.Message).ToArray();
            return (new Picture(image, surface.Width, surface.Height, isVector, notes), null);
        }
        catch (ViewerException ex)
        {
            return (null, new PictureProblem(CodeOf(ex.Code, isVector), Describe(isVector, ex, scratch?.Path)));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException
            or FormatException or InvalidDataException or IOException or OverflowException or PdfFormatException
            or PdfUnsupportedFeatureException or IndexOutOfRangeException or NullReferenceException)
        {
            // A renderer that fails on hostile input in some other way must not end the document either
            return (null, new PictureProblem(
                isVector ? DiagnosticCodes.DiagramRenderFailed : DiagnosticCodes.ImageNotDecodable,
                $"The picture cannot be drawn: {ex.Message}"));
        }
        finally
        {
            scratch?.Dispose();
        }
    }

    /// <summary>
    ///     Maps the error code of the viewer to the diagnostic code that reports it.
    /// </summary>
    /// <param name="viewerCode">The code of the viewer exception.</param>
    /// <param name="isVector">Whether the picture is drawn from a vector source.</param>
    /// <returns>The diagnostic code.</returns>
    private static string CodeOf(string viewerCode, bool isVector)
    {
        if (viewerCode.EndsWith("-error", StringComparison.Ordinal))
        {
            return DiagnosticCodes.DiagramRenderFailed;
        }

        return viewerCode switch
        {
            "input-not-found" => DiagnosticCodes.ImageNotFound,
            "operation-failed" when isVector => DiagnosticCodes.DiagramRenderFailed,
            _ => DiagnosticCodes.ImageNotDecodable
        };
    }

    /// <summary>
    ///     Words the problem of the viewer for the author, with the location and hint when it gives them.
    /// </summary>
    /// <param name="isVector">Whether the picture is drawn from a vector source (a diagram) rather than a raster image.</param>
    /// <param name="exception">The exception of the viewer.</param>
    /// <param name="scratchPath">The path of the private scratch folder that the viewer read the source from, which is removed from the message because it is different on every run, or <see langword="null"/> when the viewer read from memory.</param>
    /// <returns>The message.</returns>
    internal static string Describe(bool isVector, ViewerException exception, string? scratchPath = null)
    {
        var where = string.IsNullOrWhiteSpace(exception.Location?.ToString()) ? string.Empty : $" ({exception.Location})";
        var hint = string.IsNullOrWhiteSpace(exception.Hint) ? string.Empty : $" {exception.Hint}";
        var message = $"The {(isVector ? "diagram" : "image")} cannot be drawn: {exception.Message}{where}{hint}";
        return scratchPath is null ? message : WithoutScratchFolder(message, scratchPath);
    }

    /// <summary>
    ///     Removes the scratch folder from the paths in a message, so that a file in it reads as its bare name
    ///     (<c>picture.mmd</c>), like the name that the pixel drawing of the same source uses.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="scratchPath">The path of the scratch folder as created.</param>
    /// <returns>The message without the folder of the scratch files.</returns>
    private static string WithoutScratchFolder(string message, string scratchPath)
    {
        // The folder as created, with either slash and a separator after it, then any folder that carries the random name
        var result = message;
        foreach (var form in new[] { scratchPath, scratchPath.Replace('\\', '/'), scratchPath.Replace('/', '\\') }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            result = result.Replace(form + "\\", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace(form + "/", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace(form, string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        return RemoveNamedScratchFolders(result);
    }

    /// <summary>
    ///     Removes every path that ends in a scratch folder of the export (the name starts with <c>pm_vec_</c>) and its
    ///     separator, in case the viewer wrote the path in another form than it was given (an expanded short name, another
    ///     slash).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without those paths.</returns>
    private static string RemoveNamedScratchFolders(string text)
    {
        const string marker = "pm_vec_";
        var result = text;
        var index = result.IndexOf(marker, StringComparison.Ordinal);
        while (index >= 0)
        {
            // The path starts after the last character that cannot be part of one, and ends after the separator that follows the name
            var start = index;
            while (start > 0 && !char.IsWhiteSpace(result[start - 1]) && result[start - 1] is not ('\'' or '"' or '(' or ')'))
            {
                start--;
            }

            var end = index + marker.Length;
            while (end < result.Length && (char.IsAsciiLetterOrDigit(result[end]) || result[end] is '_' or '-'))
            {
                end++;
            }

            if (end < result.Length && result[end] is '\\' or '/')
            {
                end++;
            }

            result = result.Remove(start, end - start);
            index = result.IndexOf(marker, start, StringComparison.Ordinal);
        }

        return result;
    }

    /// <summary>
    ///     Finds and decodes the image of a layer.
    /// </summary>
    /// <param name="source">The path of the image as written in the layer.</param>
    /// <returns>The image, or the reason it cannot be used.</returns>
    private (PdfImage? Image, string Problem) Load(string source)
    {
        if (_scope is null)
        {
            return (null, $"The image '{source}' cannot be read: there is no file scope.");
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            return (null, "An image layer has no path.");
        }

        var bytes = Find(source, out var problem);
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
            var (picture, picProblem) = DecodeUncached(bytes, isPng ? ".png" : ".jpg", 0, []);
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
    /// <param name="problem">Receives the reason when the file cannot be read.</param>
    /// <returns>The bytes, or <see langword="null"/> when no file was read.</returns>
    private byte[]? Find(string source, out string problem)
    {
        var candidates = new List<string> { source };
        foreach (var folder in _folders)
        {
            if (ProjectPaths.TryResolve(source, folder, folder, out var resolved, out _))
            {
                candidates.Add(resolved);
            }
        }

        var bytes = ReadFirst(candidates, source, out var code, out problem, out _);
        _ = code;
        return bytes;
    }

    /// <summary>
    ///     Reads the first of several candidate paths that is a file.
    /// </summary>
    /// <param name="candidates">The paths in the order they are tried.</param>
    /// <param name="source">The path as the author wrote it, for messages.</param>
    /// <param name="code">Receives the diagnostic code of the problem when nothing was read.</param>
    /// <param name="problem">Receives the reason when nothing was read.</param>
    /// <param name="found">Receives the candidate that was read.</param>
    /// <returns>The bytes, or <see langword="null"/> when no candidate could be read.</returns>
    private byte[]? ReadFirst(IReadOnlyList<string> candidates, string source, out string code, out string problem, out string? found)
    {
        code = DiagnosticCodes.ImageNotFound;
        problem = string.Empty;
        found = null;
        string? refusal = null;
        string? unreadable = null;
        foreach (var candidate in candidates)
        {
            try
            {
                if (!_scope!.TryFileExists(candidate, out var exists, out var existsDecision))
                {
                    // The scope refused the question (outside its roots, a link it does not follow): remember and go on
                    refusal ??= existsDecision.Message;
                    continue;
                }

                if (!exists)
                {
                    continue;
                }

                if (_reader!(candidate, out var bytes, out var decision))
                {
                    found = candidate;
                    return bytes;
                }

                // An existing file that cannot be read: remember why and try the other candidates, which may be readable
                unreadable ??= decision.Message;
            }
            catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
            {
                unreadable ??= ex.Message;
            }
        }

        // Nothing was read: a file that exists but cannot be read is the most useful reason, then a refused question
        if (unreadable is not null)
        {
            problem = $"The image '{source}' cannot be read: {unreadable}";
        }
        else if (refusal is not null)
        {
            problem = $"The image '{source}' was not found or may not be read through the file scope: {refusal}";
        }
        else
        {
            problem = $"The image '{source}' was not found (looked next to the Markdown file, in the resource path, and as written).";
        }

        return null;
    }
}

