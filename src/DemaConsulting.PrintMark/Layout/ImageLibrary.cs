using System.Security.Cryptography;
using System.Text;
using DemaConsulting.CanvasNet.Canvas;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     A picture that is ready to be placed on a page.
/// </summary>
/// <param name="Image">The image for the PDF file.</param>
/// <param name="PixelWidth">The width in pixels.</param>
/// <param name="PixelHeight">The height in pixels.</param>
/// <param name="IsVector">Whether the picture was drawn from a vector source (SVG or a diagram) and can be drawn again at another resolution.</param>
/// <param name="Notes">Notes of the renderer that do not stop the picture from being used.</param>
internal sealed record Picture(PdfImage Image, int PixelWidth, int PixelHeight, bool IsVector, IReadOnlyList<string> Notes);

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
///         channel, interlacing, palette transparency, an unknown critical chunk), JPEG files it cannot embed, and the
///         vector sources (SVG, Mermaid, PlantUML, Vega-Lite) are decoded or drawn by CanvasNet into pixels. A damaged
///         PNG is reported without decoding. A
///         file is never given to CanvasNet by path: the bytes come through the scope.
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
    ///     The kinds of raster files (by extension) that CanvasNet reads when the PDF library cannot embed the file as it is.
    /// </summary>
    private static readonly HashSet<string> RasterExtensions = new(StringComparer.Ordinal)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff"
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
    ///     The decoded or drawn pictures by source key and pixel width (0 for the natural size).
    /// </summary>
    private readonly Dictionary<(string Key, int Width), (Picture? Picture, PictureProblem? Problem)> _pictures = [];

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
    {
        _scope = scope;
        _folders = folders;
        _reader = reader;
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
    ///     Gets a library that finds no image: a new library for every call, because a library caches the pictures that
    ///     it draws (and is not safe for concurrent use), so a shared instance would let compilations race on its
    ///     caches and keep every diagram image alive for the life of the process.
    /// </summary>
    public static ImageLibrary None => new(null, []);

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
    ///     Gets the picture of a figure, drawn at a resolution that fits the size it is placed at.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Ask once without a width to learn the natural size of the picture, then again with the width in points that it
    ///         will be placed at. A raster picture is the same for both asks (the PDF file scales it). A vector picture
    ///         (SVG, Mermaid, PlantUML, Vega-Lite) is drawn again when the pixels it needs at the dpi of the style differ
    ///         from the ones it has by more than ten percent; the width is limited by the style, by 8192 pixels, and by 16
    ///         million pixels in all. Pictures are cached by their source and width, so the same diagram used twice is
    ///         drawn once.
    ///     </para>
    ///     <para>
    ///         Nothing is thrown for a bad picture: the problem is returned, with the diagnostic code that reports it.
    ///     </para>
    /// </remarks>
    /// <param name="source">The picture and where it is.</param>
    /// <param name="sourceName">The name of the Markdown source, whose folder is searched first.</param>
    /// <param name="placedWidthPoints">The width in points the picture will be placed at, or <see langword="null"/> to get the natural size.</param>
    /// <param name="style">The figure style that gives the resolution.</param>
    /// <param name="picture">Receives the picture.</param>
    /// <param name="problem">Receives the problem when the picture cannot be used.</param>
    /// <returns><see langword="true"/> when the picture is available.</returns>
    public bool TryGetPicture(
        PictureRef source,
        string sourceName,
        double? placedWidthPoints,
        FigureStyle style,
        out Picture picture,
        out PictureProblem problem)
    {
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

        return true;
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
            return $"text|{source.Extension}|{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";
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
            return (Encoding.UTF8.GetBytes(text), null);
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

        var bytes = ReadFirst(candidates, path, out var code, out var message);
        return bytes is null ? (null, new PictureProblem(code, message)) : (bytes, null);
    }

    /// <summary>
    ///     Decodes or draws a picture at a width and remembers the outcome.
    /// </summary>
    private (Picture? Picture, PictureProblem? Problem) Decode(string key, byte[] bytes, string extension, int width)
    {
        if (_pictures.TryGetValue((key, width), out var known))
        {
            return known;
        }

        var outcome = DecodeUncached(bytes, extension, width);
        _pictures[(key, width)] = outcome;
        return outcome;
    }

    /// <summary>
    ///     Decodes or draws a picture at a width without remembering the outcome: a PNG or JPEG file that the PDF library embeds is passed through at the natural size, anything else is decoded or drawn by CanvasNet.
    /// </summary>
    /// <param name="bytes">The bytes of the file or the text of the diagram.</param>
    /// <param name="extension">The extension of the source, which tells a vector source and a raster format that has no signature check.</param>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    /// <returns>The picture, or the problem when it cannot be used.</returns>
    private static (Picture? Picture, PictureProblem? Problem) DecodeUncached(byte[] bytes, string extension, int width)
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
        return Render(bytes, "picture" + effective, width, isVector);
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
    private static (Picture? Picture, PictureProblem? Problem) Render(byte[] bytes, string fileName, int width, bool isVector)
    {
        try
        {
            using var stream = new MemoryStream(bytes, false);
            var options = new ViewerRenderOptions { Width = width > 0 ? width : null, MaxDecodedPixels = MaxDecodedPixels };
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
            return (null, new PictureProblem(CodeOf(ex.Code, isVector), Describe(isVector, ex)));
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
    /// <returns>The message.</returns>
    private static string Describe(bool isVector, ViewerException exception)
    {
        var where = string.IsNullOrWhiteSpace(exception.Location?.ToString()) ? string.Empty : $" ({exception.Location})";
        var hint = string.IsNullOrWhiteSpace(exception.Hint) ? string.Empty : $" {exception.Hint}";
        return $"The {(isVector ? "diagram" : "image")} cannot be drawn: {exception.Message}{where}{hint}";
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
            var (picture, picProblem) = DecodeUncached(bytes, isPng ? ".png" : ".jpg", 0);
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

        var bytes = ReadFirst(candidates, source, out var code, out problem);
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
    /// <returns>The bytes, or <see langword="null"/> when no candidate could be read.</returns>
    private byte[]? ReadFirst(IReadOnlyList<string> candidates, string source, out string code, out string problem)
    {
        code = DiagnosticCodes.ImageNotFound;
        problem = string.Empty;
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

