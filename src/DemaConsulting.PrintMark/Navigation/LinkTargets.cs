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
    ///     The name of the folder above a folder in a path.
    /// </summary>
    private const string ParentFolder = "..";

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
    /// <param name="documentWide">Whether a link to a heading that is not in its own file may resolve to the one heading of another file that has the anchor.</param>
    /// <param name="firstAnchorWins">Whether such a link resolves to the first of several files (in document order) that have the anchor, like Pandoc, instead of being reported as ambiguous.</param>
    private LinkTargets(Dictionary<string, string> sourcesByKey, Func<string, string?> keyOf, string? baseUrl, string rootFolder, bool strict, bool documentWide = true, bool firstAnchorWins = false)
    {
        _sourcesByKey = sourcesByKey;
        _keyOf = keyOf;
        BaseUrl = baseUrl;
        RootFolder = rootFolder;
        Strict = strict;
        DocumentWide = documentWide;
        FirstAnchorWins = firstAnchorWins;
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
    ///     Gets a value indicating whether a link <c>#anchor</c> that names no heading of its own file resolves to the one
    ///     heading of another file of the document that has the anchor (the Pandoc rule, where the identifiers of all the
    ///     input files form one set).
    /// </summary>
    public bool DocumentWide { get; }

    /// <summary>
    ///     Gets a value indicating whether a document-wide link to an anchor that several other files have resolves to the
    ///     first of them in document order (what Pandoc does) instead of being reported as ambiguous (PM0043). It has no
    ///     effect unless <see cref="DocumentWide"/> is on.
    /// </summary>
    public bool FirstAnchorWins { get; }

    /// <summary>
    ///     Tests whether a text is a usable base address: an absolute <c>http</c> or <c>https</c> address without a
    ///     query or a fragment, because a path is appended to it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when it is an absolute web address that a path can be appended to.</returns>
    public static bool IsValidBaseUrl(string? text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !text.Contains('?', StringComparison.Ordinal)
        && !text.Contains('#', StringComparison.Ordinal);

    /// <summary>
    ///     Makes the targets for sources that were read through a file scope.
    /// </summary>
    /// <param name="sources">The sources of the document.</param>
    /// <param name="scope">The scope; the names of the sources are its paths.</param>
    /// <param name="baseUrl">The base address for files outside the document, or null.</param>
    /// <param name="rootFolder">The folder of the project, or empty.</param>
    /// <param name="strict">Whether a missing target is an error.</param>
    /// <param name="documentWide">Whether a link to an anchor that is not in its own file may resolve to the one file that has it.</param>
    /// <param name="firstAnchorWins">Whether an anchor that several files have resolves to the first of them in document order.</param>
    /// <returns>The targets.</returns>
    public static LinkTargets ForScope(IReadOnlyList<MarkdownSource> sources, Scope scope, string? baseUrl, string rootFolder, bool strict, bool documentWide = true, bool firstAnchorWins = false)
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

        return Create(sources, KeyOf, baseUrl, rootFolder, strict, documentWide, firstAnchorWins);
    }

    /// <summary>
    ///     Makes the targets for sources without a file scope: the names are compared as normalized paths.
    /// </summary>
    /// <param name="sources">The sources of the document.</param>
    /// <param name="baseUrl">The base address for files outside the document, or null.</param>
    /// <param name="rootFolder">The folder of the project, or empty.</param>
    /// <param name="strict">Whether a missing target is an error.</param>
    /// <param name="documentWide">Whether a link to an anchor that is not in its own file may resolve to the one file that has it.</param>
    /// <param name="firstAnchorWins">Whether an anchor that several files have resolves to the first of them in document order.</param>
    /// <returns>The targets.</returns>
    public static LinkTargets ForNames(IReadOnlyList<MarkdownSource> sources, string? baseUrl, string rootFolder, bool strict, bool documentWide = true, bool firstAnchorWins = false)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return Create(sources, NormalizedName, baseUrl, rootFolder, strict, documentWide, firstAnchorWins);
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
    /// <remarks>
    ///     The path is expressed relative to the root folder (with leading <c>..</c> steps when it leaves the root folder)
    ///     and resolved as an RFC 3986 relative reference against the base address, taken as a folder, so <c>..</c> steps
    ///     up from the base address and stops at the host root. Only the address is made: no file is looked at or opened,
    ///     so the file need not exist.
    /// </remarks>
    /// <param name="path">The path, resolved against the folder of the linking file.</param>
    /// <param name="fragment">The fragment without the number sign, or empty.</param>
    /// <returns>The address, or <see langword="null"/> when there is no usable base address, the path is the root folder itself, or no relative path from the root folder to the path exists.</returns>
    public string? MakeUrl(string path, string fragment)
    {
        if (BaseUrl is null || !IsValidBaseUrl(BaseUrl))
        {
            return null;
        }

        // Both paths are normalized first, so that a project written as ./printmark.yaml (root folder ".") or a
        // link with dot segments is judged by where it points, not by how it is spelled
        var pathSegments = Segments(NormalizedName(path) ?? path);
        var rootSegments = Segments(NormalizedName(RootFolder) ?? RootFolder);

        // The root folder and the path share a leading run of folders; the root folder then has to be left by one ".."
        // for each folder that remains of it, which is only known when none of those is itself a ".." (a root folder
        // above the base folder of the scope has no name to step back from)
        var common = 0;
        while (common < rootSegments.Length && common < pathSegments.Length
            && string.Equals(rootSegments[common], pathSegments[common], Comparison))
        {
            common++;
        }

        if (rootSegments.Skip(common).Any(segment => segment == ParentFolder))
        {
            return null;
        }

        var up = rootSegments.Length - common;
        var rest = pathSegments.Skip(common).ToArray();
        if (up == 0 && rest.Length == 0)
        {
            return null;
        }

        // Each name is escaped as one URI component, so that a colon cannot make a name look like a scheme
        var relative = string.Join('/', Enumerable.Repeat(ParentFolder, up).Concat(rest.Select(segment => segment == ParentFolder ? segment : Uri.EscapeDataString(segment))));
        if (rest.Length == 0 || rest[^1] == ParentFolder)
        {
            relative += "/";
        }

        // The base address is a folder, with or without its trailing slash
        var url = new Uri(new Uri($"{BaseUrl.TrimEnd('/')}/"), relative).AbsoluteUri;

        // The fragment was decoded from the Markdown link; it is encoded again as one URI component, so that a
        // space, a number sign, a non-ASCII letter, or a reserved character cannot change the meaning of the address
        return fragment.Length == 0 ? url : url + "#" + Uri.EscapeDataString(fragment);
    }

    /// <summary>
    ///     Splits a normalized path into its segments, leaving out the empty ones and the current folder.
    /// </summary>
    /// <param name="path">The path with forward slashes.</param>
    /// <returns>The segments.</returns>
    private static string[] Segments(string path) =>
        path.Split('/', StringSplitOptions.RemoveEmptyEntries).Where(segment => segment != ".").ToArray();

    /// <summary>
    ///     Gets the comparison of paths: the identity rule of the operating system, which ignores case on Windows and
    ///     macOS and not on Linux (the same rule as the file scope).
    /// </summary>
    private static StringComparison Comparison => PathIdentity.Comparison;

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
    private static LinkTargets Create(IReadOnlyList<MarkdownSource> sources, Func<string, string?> keyOf, string? baseUrl, string rootFolder, bool strict, bool documentWide, bool firstAnchorWins)
    {
        var byKey = new Dictionary<string, string>(PathIdentity.Comparer);
        foreach (var name in sources.Select(source => source.Name))
        {
            if (keyOf(name) is { } key)
            {
                byKey.TryAdd(key, name);
            }
        }

        return new LinkTargets(byKey, keyOf, baseUrl, rootFolder, strict, documentWide, firstAnchorWins);
    }
}
