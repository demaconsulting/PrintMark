using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The images that the layers of a theme draw: found through the file scope, decoded once, and shared.
/// </summary>
/// <remarks>
///     <para>
///         An image path is looked for as written (the theme loader has already made a path that is written in a theme
///         file relative to that file's folder), then in the resource folders of the project in order. A file is read
///         with <see cref="Scope.TryReadAllBytes"/>, so the roots and link mode of the scope apply. The format is told
///         by the first bytes (PNG or JPEG), not by the file extension.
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
    private readonly Scope? _scope;

    private readonly IReadOnlyList<string> _folders;

    private readonly Dictionary<string, (PdfImage? Image, string Problem)> _cache = new(StringComparer.Ordinal);

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageLibrary"/> class.
    /// </summary>
    /// <param name="scope">The file scope images are read through, or <see langword="null"/> for a library with no files.</param>
    /// <param name="folders">The resource folders searched after the path as written.</param>
    public ImageLibrary(Scope? scope, IReadOnlyList<string> folders)
    {
        _scope = scope;
        _folders = folders;
    }

    /// <summary>
    ///     Gets a library that finds no image.
    /// </summary>
    public static ImageLibrary None { get; } = new(null, []);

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
            if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            {
                return (PdfImage.FromPng(bytes), string.Empty);
            }

            if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8)
            {
                return (PdfImage.FromJpeg(bytes), string.Empty);
            }

            return (null, $"The image '{source}' is neither a PNG nor a JPEG file.");
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfUnsupportedFeatureException)
        {
            return (null, $"The image '{source}' cannot be used: {ex.Message}");
        }
    }

    private byte[]? Find(string source, out string problem)
    {
        problem = string.Empty;
        var candidates = new List<string> { source };
        foreach (var folder in _folders)
        {
            if (ProjectPaths.TryResolve(source, folder, folder, out var resolved, out _))
            {
                candidates.Add(resolved);
            }
        }

        foreach (var candidate in candidates)
        {
            try
            {
                if (_scope!.TryFileExists(candidate, out var exists, out _) && exists)
                {
                    if (_scope.TryReadAllBytes(candidate, out var bytes, out var decision))
                    {
                        return bytes;
                    }

                    problem = $"The image '{source}' cannot be read: {decision.Message}";
                    return null;
                }
            }
            catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
            {
                problem = $"The image '{source}' cannot be read: {ex.Message}";
                return null;
            }
        }

        problem = $"The image '{source}' was not found (looked in the folder of the theme and the resource path).";
        return null;
    }
}
