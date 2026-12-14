using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Navigation;

/// <summary>
///     Knows which files make up the document, so that a link from one of them to another can be turned into a
///     jump inside the PDF file, and what to do with a link to a file that is not part of the document.
/// </summary>
/// <remarks>
///     Files are compared by their real path when a file scope is available (so <c>sub/../b.md</c>, a different
///     case on Windows, and a symbolic link all name the same input) and by their normalized names otherwise.
/// </remarks>
internal sealed class LinkTargets
{
    /// <summary>
    ///     The names of the sources by the key of their path.
    /// </summary>
    private readonly Dictionary<string, string> _sourcesByKey;

    /// <summary>
    ///     Finds the key of a path, or <see langword="null"/> when none can be made.
    /// </summary>
    private readonly Func<string, string?> _keyOf;

    /// <summary>
    ///     Initializes a new instance of the <see cref="LinkTargets"/> class.
    /// </summary>
    /// <param name="sourcesByKey">The sources by key.</param>
    /// <param name="keyOf">Makes the key of a path.</param>
    /// <param name="baseUrl">The base address for links to files outside the document, or null.</param>
    /// <param name="rootFolder">The folder that the paths appended to the base address are relative to.</param>
    /// <param name="strict">Whether a link whose target is missing is an error.</param>
    private LinkTargets(Dictionary<string, string> sourcesByKey, Func<string, string?> keyOf, string? baseUrl, string rootFolder, bool strict)
    {
        _sourcesByKey = sourcesByKey;
        _keyOf = keyOf;
        BaseUrl = baseUrl;
        RootFolder = rootFolder;
        Strict = strict;
    }

    /// <summary>
    ///     Gets the targets of a document without any file knowledge: names are compared as normalized paths.
    /// </summary>
    public static LinkTargets None { get; } = new([], NormalizedName, null, string.Empty, false);

    /// <summary>
    ///     Gets the base address for links to files outside the document, or <see langword="null"/> for none.
    /// </summary>
    public string? BaseUrl { get; }

    /// <summary>
    ///     Gets the folder that the paths appended to <see cref="BaseUrl"/> are relative to; empty for the base folder
    ///     of the scope.
    /// </summary>
    public string RootFolder { get; }

    /// <summary>
    ///     Gets a value indicating whether a link to a missing target is an error instead of a warning.
    /// </summary>
    public bool Strict { get; }

    /// <summary>
    ///     Tests whether an absolute <c>http</c> or <c>https</c> address is a usable base address.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when it is an absolute web address.</returns>
    public static bool IsValidBaseUrl(string? text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    ///     Makes the targets for sources that were read through a file scope.
    /// </summary>
    /// <param name="sources">The sources of the document.</param>
    /// <param name="scope">The scope; the names of the sources are its paths.</param>
    /// <param name="baseUrl">The base address for files outside the document, or null.</param>
    /// <param name="rootFolder">The folder of the project, or empty.</param>
    /// <param name="strict">Whether a missing target is an error.</param>
    /// <returns>The targets.</returns>
    public static LinkTargets ForScope(IReadOnlyList<MarkdownSource> sources, Scope scope, string? baseUrl, string rootFolder, bool strict)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(scope);

        string? KeyOf(string path)
        {
            try
            {
                if (scope.TryGetRealPath(path, out var real, out _) && real is not null)
                {
                    return real;
                }

                return scope.Resolve(path);
            }
            catch (Exception ex) when (ex is PathException or UnauthorizedAccessException or IOException or ObjectDisposedException)
            {
                // A path the scope cannot make sense of cannot be an input; the lexical name is the best guess
                return NormalizedName(path);
            }
        }

        return Create(sources, KeyOf, baseUrl, rootFolder, strict);
    }

    /// <summary>
    ///     Makes the targets for sources without a file scope: the names are compared as normalized paths.
    /// </summary>
    /// <param name="sources">The sources of the document.</param>
    /// <param name="baseUrl">The base address for files outside the document, or null.</param>
    /// <param name="rootFolder">The folder of the project, or empty.</param>
    /// <param name="strict">Whether a missing target is an error.</param>
    /// <returns>The targets.</returns>
    public static LinkTargets ForNames(IReadOnlyList<MarkdownSource> sources, string? baseUrl, string rootFolder, bool strict)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return Create(sources, NormalizedName, baseUrl, rootFolder, strict);
    }

    /// <summary>
    ///     Finds the source that a path names.
    /// </summary>
    /// <param name="path">The path, already resolved against the folder of the linking file.</param>
    /// <param name="sourceName">Receives the name of the source.</param>
    /// <returns><see langword="true"/> when the path is an input of the document.</returns>
    public bool TryFindSource(string path, out string sourceName)
    {
        sourceName = string.Empty;
        return _keyOf(path) is { } key && _sourcesByKey.TryGetValue(key, out sourceName!);
    }

    /// <summary>
    ///     Makes the absolute address of a file that is not part of the document.
    /// </summary>
    /// <param name="path">The path, resolved against the folder of the linking file.</param>
    /// <param name="fragment">The fragment without the number sign, or empty.</param>
    /// <returns>The address, or <see langword="null"/> when there is no base address or the file is outside the root folder.</returns>
    public string? MakeUrl(string path, string fragment)
    {
        if (BaseUrl is null)
        {
            return null;
        }

        var relative = path;
        if (RootFolder.Length > 0)
        {
            var prefix = RootFolder.TrimEnd('/') + "/";
            if (!path.StartsWith(prefix, Comparison))
            {
                return null;
            }

            relative = path[prefix.Length..];
        }

        if (relative.Length == 0 || relative == ".." || relative.StartsWith("../", StringComparison.Ordinal))
        {
            return null;
        }

        var escaped = string.Join('/', relative.Split('/').Select(Uri.EscapeDataString));
        var url = $"{BaseUrl.TrimEnd('/')}/{escaped}";
        return fragment.Length == 0 ? url : url + "#" + fragment;
    }

    /// <summary>
    ///     Gets the comparison of paths: a Windows file system ignores case.
    /// </summary>
    private static StringComparison Comparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>
    ///     Normalizes a path to forward slashes with the dot segments removed.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The normalized path; the path with forward slashes when it cannot be normalized.</returns>
    private static string? NormalizedName(string path)
    {
        try
        {
            return FsPath.ToForwardSlashes(FsPath.Normalize(path));
        }
        catch (PathException)
        {
            return FsPath.ToForwardSlashes(path);
        }
    }

    /// <summary>
    ///     Creates the targets from the sources and a key function.
    /// </summary>
    private static LinkTargets Create(IReadOnlyList<MarkdownSource> sources, Func<string, string?> keyOf, string? baseUrl, string rootFolder, bool strict)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var byKey = new Dictionary<string, string>(comparer);
        foreach (var name in sources.Select(source => source.Name))
        {
            if (keyOf(name) is { } key)
            {
                byKey.TryAdd(key, name);
            }
        }

        return new LinkTargets(byKey, keyOf, baseUrl, rootFolder, strict);
    }
}
