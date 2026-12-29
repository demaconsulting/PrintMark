using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The resolver through which the fonts and images that host theme files name are read: each file of a theme reads
///     only what lies in its own folder, whichever scope the content of the document is confined to.
/// </summary>
/// <remarks>
///     <para>
///         A theme that the invoker chooses (<see cref="ThemeSource.FromHostFile"/>) is a host input, so the files next to
///         it are not subject to the roots of the content scope. They are not open to everything, either: while a theme
///         is read, every font, template image and background image it names is registered here with the folder of the
///         theme file that names it (<see cref="Add"/>), and this resolver opens exactly those references, and only if the
///         file that was opened lies in that folder (the real path of the opened handle decides, so a link or a
///         <c>..</c> that leaves the folder is refused). A file that a theme names and that is not in its folder is a
///         refusal, not a miss: it is reported with the folder, and no file of the same name from the document may stand in
///         for it. A reference that no theme named is not this resolver's to judge:
///         it answers "not found", so that a layered resolver (<see cref="In"/>) hands it to the content resolver and the
///         document's own files keep exactly their confinement.
///     </para>
///     <para>
///         Registration happens while the themes are layered, which is before any file is read; a resolver is made for
///         one load or compilation and is safe for concurrent reads. Only the fonts and the images of the layers of the
///         theme are read through it, never the pictures of the document.
///     </para>
/// </remarks>
internal sealed class ThemeAssets : IResourceResolver
{
    /// <summary>
    ///     Guards <see cref="_entries"/>.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    ///     The references that theme files named, with the folder of each file.
    /// </summary>
    private readonly List<Entry> _entries = [];

    /// <summary>
    ///     Gets a value indicating whether no theme registered a reference, so that the content resolver alone is enough.
    /// </summary>
    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count == 0;
            }
        }
    }

    /// <summary>
    ///     Registers a font or an image that a host theme file names, and gives the reference that reads it.
    /// </summary>
    /// <param name="host">The host scope that reads the file.</param>
    /// <param name="folder">The folder of the theme file, as a path of the host scope (empty for the base folder).</param>
    /// <param name="text">The path as written in the theme; it may hold <c>${.}</c> for the folder of the theme file.</param>
    /// <param name="templated">Whether the path holds a field (<c>{part.hero}</c>), which chooses a file name later.</param>
    /// <returns>
    ///     The reference to put in the theme tree: the folder and the text joined as written (a <c>..</c> is kept, so the
    ///     real path of the opened file can refuse it), relative to the base folder of the host or fully qualified when
    ///     the folder lies outside it.
    /// </returns>
    public string Add(Scope host, string folder, string text, bool templated)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(text);

        var home = HomeOf(host, folder);
        var reference = Reference(home, text);
        lock (_gate)
        {
            if (!_entries.Any(entry => entry.Matches(host, home, reference)))
            {
                _entries.Add(new Entry(host, home, reference, templated ? PatternOf(reference) : null));
            }
        }

        return reference;
    }

    /// <summary>
    ///     Layers this resolver over a content resolver: a reference that a host theme named is read from the folder of
    ///     the theme, and every other reference is the content resolver's.
    /// </summary>
    /// <param name="content">The content resolver, or <see langword="null"/> for none.</param>
    /// <returns>The resolver to read fonts and layer images through; the content resolver itself when no theme registered anything.</returns>
    public IResourceResolver? In(IResourceResolver? content)
    {
        if (IsEmpty)
        {
            return content;
        }

        return content is null ? this : this.Overlay(content);
    }

    /// <inheritdoc/>
    public bool TryOpen(string reference, ContentLocation referrer, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Resource? resource, out PathDecision decision)
    {
        ArgumentNullException.ThrowIfNull(reference);

        resource = null;
        decision = Missing(reference);
        Entry[] entries;
        lock (_gate)
        {
            entries = [.. _entries];
        }

        var key = FsPath.ToForwardSlashes(reference);
        PathDecision? outside = null;
        List<string>? missingIn = null;
        foreach (var entry in entries.Where(entry => entry.Names(key)))
        {
            if (!TryOpenFrom(entry.Host, reference, referrer, out var opened, out var refusal))
            {
                if (refusal.IsMissing())
                {
                    // A theme named the file and it is not there: remember where, and keep looking in the folder of any other
                    // theme file that names the same reference
                    (missingIn ??= []).Add(entry.Home);
                    continue;
                }

                // A refusal of the host scope (a malformed path, a link it does not follow) is final
                decision = refusal;
                return false;
            }

            if (entry.Contains(opened.Identity))
            {
                resource = opened;
                return true;
            }

            opened.Dispose();
            outside = new PathDecision(
                false,
                PathFault.Denied,
                reference,
                $"'{reference}' lies outside the folder of the theme that names it; a theme reads its fonts and images from its own folder and the folders below it, so keep the file there.",
                "keep the file in the folder of the theme or below it");
        }

        if (outside is { } denied)
        {
            decision = denied;
        }
        else if (missingIn is not null)
        {
            // A file that a theme names and that is not in the folder of the theme is not found, and no other file may stand
            // in for it: the answer is a refusal and not a miss, because a miss is passed on to the content resolver, which
            // would read a file of the same name from the document
            decision = new PathDecision(
                false,
                PathFault.Denied,
                reference,
                $"'{reference}', which a theme names, is not in the folder of the theme ({string.Join(", ", missingIn.Distinct(StringComparer.Ordinal).Select(Describe))}); put the file in the folder of the theme file that names it, or correct the path in the theme, because a theme reads its fonts and images only from there.",
                "put the file in the folder of the theme file that names it, or correct the path in the theme");
        }

        return false;
    }

    /// <summary>
    ///     Names the folder of a theme file for a message.
    /// </summary>
    /// <param name="home">The folder as <see cref="HomeOf"/> gives it; empty for the base folder.</param>
    /// <returns>The folder in quotes, or the words for the base folder.</returns>
    private static string Describe(string home) => home.Length == 0 ? "the base folder" : $"'{home}'";

    /// <summary>
    ///     Opens a reference through the host scope. A fully qualified reference is opened by its path: the resolver of a
    ///     scope states every location relative to its base folder, which a theme on another volume than the base folder
    ///     cannot have, while the scope itself opens such a file (the real path of the handle still decides).
    /// </summary>
    /// <param name="host">The host scope.</param>
    /// <param name="reference">The reference.</param>
    /// <param name="referrer">The referrer for the resolver form.</param>
    /// <param name="resource">Receives the opened file.</param>
    /// <param name="decision">Receives the decision when the file is not opened.</param>
    /// <returns><see langword="true"/> when the file was opened.</returns>
    private static bool TryOpenFrom(Scope host, string reference, ContentLocation referrer, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Resource? resource, out PathDecision decision)
    {
        if (!Path.IsPathRooted(reference))
        {
            return host.TryOpen(reference, referrer, out resource, out decision);
        }

        resource = null;
        if (!host.TryOpenRead(reference, out var file, out decision))
        {
            return false;
        }

        _ = ContentLocation.TryParse(Path.GetFileName(reference), out var location, out _);
        resource = new Resource(file.Stream, location, file.FinalPath, file.Length, file.ReducedGuarantees, file);
        return true;
    }

    /// <summary>
    ///     Makes the decision for a reference that no registered theme names.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>A "not found" decision, which a layered resolver passes on.</returns>
    private static PathDecision Missing(string reference) =>
        new(false, PathFault.NotFound, reference, $"'{reference}' is not a file of a host theme", null);

    /// <summary>
    ///     Finds the text that names the folder of a theme file in references: relative to the base folder of the host
    ///     when the folder lies in it, else fully qualified.
    /// </summary>
    /// <param name="host">The host scope.</param>
    /// <param name="folder">The folder of the theme file as a path of the host scope.</param>
    /// <returns>The folder with forward slashes; empty for the base folder.</returns>
    private static string HomeOf(Scope host, string folder)
    {
        var text = folder.Length == 0 ? string.Empty : FsPath.ToForwardSlashes(FsPath.Normalize(folder));
        if (text is "." or "")
        {
            return string.Empty;
        }

        var outside = Path.IsPathRooted(text) || text == ".." || text.StartsWith("../", StringComparison.Ordinal);
        return outside ? FsPath.ToForwardSlashes(host.Resolve(text)) : text;
    }

    /// <summary>
    ///     Joins the folder of a theme file and a path written in it, without resolving a <c>..</c>.
    /// </summary>
    /// <param name="home">The folder, as <see cref="HomeOf"/> gives it.</param>
    /// <param name="text">The path as written.</param>
    /// <returns>The reference.</returns>
    private static string Reference(string home, string text)
    {
        const string fileFolder = "${.}";
        var anchored = text.Contains(fileFolder, StringComparison.Ordinal);
        var expanded = text.Replace(fileFolder, home.Length == 0 ? "." : home, StringComparison.Ordinal);
        return FsPath.ToForwardSlashes(anchored || home.Length == 0 ? expanded : FsPath.Join(home, expanded));
    }

    /// <summary>
    ///     Makes the expression that matches every reference that a path with fields can become: the fields stand for a
    ///     name part, never for a folder separator.
    /// </summary>
    /// <param name="reference">The reference with its fields.</param>
    /// <returns>The expression.</returns>
    private static Regex PatternOf(string reference)
    {
        var field = "[^" + Regex.Escape(new string(['/', '\\'])) + "]*";
        var builder = new StringBuilder("^");
        var index = 0;
        while (index < reference.Length)
        {
            var open = reference.IndexOf('{', index);
            var close = open < 0 ? -1 : reference.IndexOf('}', open);
            if (open < 0 || close < 0)
            {
                builder.Append(Regex.Escape(reference[index..]));
                break;
            }

            builder.Append(Regex.Escape(reference[index..open])).Append(field);
            index = close + 1;
        }

        builder.Append('$');
        return new Regex(builder.ToString(), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    /// <summary>
    ///     A reference that a theme file named, with the folder it may be read from.
    /// </summary>
    private sealed class Entry
    {
        /// <summary>
        ///     The reference as it stands in the theme tree.
        /// </summary>
        private readonly string _reference;

        /// <summary>
        ///     The pattern of a reference with fields, or <see langword="null"/> for an exact one.
        /// </summary>
        private readonly Regex? _pattern;

        /// <summary>
        ///     The real path of the folder, found when first needed.
        /// </summary>
        private string? _realFolder;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Entry"/> class.
        /// </summary>
        /// <param name="host">The host scope that reads the file.</param>
        /// <param name="home">The folder of the theme file as <see cref="HomeOf"/> gives it.</param>
        /// <param name="reference">The reference.</param>
        /// <param name="pattern">The pattern for a reference with fields, or <see langword="null"/>.</param>
        public Entry(Scope host, string home, string reference, Regex? pattern)
        {
            Host = host;
            Home = home;
            _reference = reference;
            _pattern = pattern;
        }

        /// <summary>
        ///     Gets the host scope that reads the file.
        /// </summary>
        public Scope Host { get; }

        /// <summary>
        ///     Gets the folder of the theme file.
        /// </summary>
        public string Home { get; }

        /// <summary>
        ///     Tells whether this entry is the one for a host, a folder, and a reference.
        /// </summary>
        /// <param name="host">The host scope.</param>
        /// <param name="home">The folder.</param>
        /// <param name="reference">The reference.</param>
        /// <returns><see langword="true"/> when it is the same entry.</returns>
        public bool Matches(Scope host, string home, string reference) =>
            ReferenceEquals(Host, host) && Home == home && _reference == reference;

        /// <summary>
        ///     Tells whether a reference is one that the theme file names.
        /// </summary>
        /// <param name="key">The reference with forward slashes.</param>
        /// <returns><see langword="true"/> when the reference is this entry's.</returns>
        public bool Names(string key)
        {
            if (_pattern is null)
            {
                return string.Equals(key, _reference, StringComparison.Ordinal);
            }

            try
            {
                return _pattern.IsMatch(key);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        /// <summary>
        ///     Tells whether an opened file lies in the folder of the theme file.
        /// </summary>
        /// <param name="identity">The real path of the opened file.</param>
        /// <returns><see langword="true"/> when the file is in the folder or below it.</returns>
        public bool Contains(string identity)
        {
            var folder = _realFolder ??= FindRealFolder();
            if (folder is null)
            {
                return false;
            }

            var trimmed = folder.TrimEnd('/', '\\');
            return identity.Length > trimmed.Length
                && identity.StartsWith(trimmed, PathIdentity.Comparison)
                && identity[trimmed.Length] is '/' or '\\';
        }

        /// <summary>
        ///     Finds the real path of the folder of the theme file.
        /// </summary>
        /// <returns>The real path, or <see langword="null"/> when the host cannot tell.</returns>
        private string? FindRealFolder()
        {
            var path = Home.Length == 0 ? Host.BaseDirectory : Home;
            return Host.TryGetRealPath(path, out var real, out _) ? real : null;
        }
    }
}
