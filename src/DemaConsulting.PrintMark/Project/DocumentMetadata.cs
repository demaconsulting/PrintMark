namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     The PDF document information that the metadata of a document maps to.
/// </summary>
/// <param name="Title">The title, or null when the metadata has none.</param>
/// <param name="Author">The authors joined with a comma, or null.</param>
/// <param name="Subject">The subject (from <c>subject</c>, else <c>description</c>), or null.</param>
/// <param name="Keywords">The keywords; empty when there are none.</param>
/// <param name="Language">The language tag (from <c>language</c>, else <c>lang</c>), or null.</param>
internal sealed record PdfInfo(string? Title, string? Author, string? Subject, IReadOnlyList<string> Keywords, string? Language);

/// <summary>
///     Builds, layers, and interprets the metadata tree of a document.
/// </summary>
/// <remarks>
///     <para>
///         Metadata comes from four levels, lowest to highest: the front matter of the input files in order, the
///         <c>metadata-files</c> in order, the inline <c>metadata</c> of the project, and the command line
///         (<c>--meta</c>, <c>--title</c>, <c>--author</c>). At every level a map merges by key with the lower levels,
///         and a scalar or a list replaces. This deliberately differs from Pandoc, where the metadata inside a document
///         beats <c>metadata-files</c>.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class DocumentMetadata
{
    /// <summary>
    ///     Converts a YAML tree to a metadata value; the plain word <c>none</c> becomes empty text ("deliberately empty").
    /// </summary>
    /// <param name="node">The YAML node.</param>
    /// <returns>The metadata value.</returns>
    public static MetaValue FromYaml(YamlNode node) =>
        node switch
        {
            YamlScalar scalar => new MetaScalar(scalar.IsNone ? string.Empty : scalar.Value, scalar.Source),
            YamlSequence sequence => new MetaList(sequence.Items.Select(FromYaml)),
            YamlMap map => new MetaMap(map.Entries.Select(entry => new KeyValuePair<string, MetaValue>(entry.Key, FromYaml(entry.Value)))),
            _ => throw new ArgumentException("Unknown YAML node.", nameof(node))
        };

    /// <summary>
    ///     Converts the root of a metadata file or front matter block to a map, reporting a root of another kind.
    /// </summary>
    /// <param name="root">The root node, or null for an empty file.</param>
    /// <param name="diagnostics">Receives a problem report.</param>
    /// <param name="severity">The severity of the problem report.</param>
    /// <returns>The map; empty when there is none.</returns>
    public static MetaMap FromRoot(YamlNode? root, List<Diagnostic> diagnostics, DiagnosticSeverity severity)
    {
        switch (root)
        {
            case null:
                return MetaMap.Empty;
            case YamlMap map:
                return (MetaMap)FromYaml(map);
            default:
                diagnostics.Add(new Diagnostic(
                    severity,
                    DiagnosticCodes.ProjectFileProblem,
                    $"The metadata must be a map of keys, not {root.KindName}.",
                    root.Source,
                    root.Line));
                return MetaMap.Empty;
        }
    }

    /// <summary>
    ///     Reads the front matter blocks of the input files, in order, as the lowest level of the metadata, so that a
    ///     project and a plain list of files read the front matter the same way. A broken block is a warning at its line in
    ///     its file, and the file still prints.
    /// </summary>
    /// <param name="blocks">The front matter blocks in document order, as the parser found them.</param>
    /// <param name="diagnostics">Receives the problems of the blocks.</param>
    /// <returns>One map for each block, lowest priority first (a later block wins when the maps are layered).</returns>
    public static List<MetaMap> FrontMatterLevels(IEnumerable<FrontMatter> blocks, List<Diagnostic> diagnostics)
    {
        var levels = new List<MetaMap>();
        foreach (var front in blocks)
        {
            var root = YamlReader.Read(front.Text, front.Source, diagnostics, front.LineOffset, DiagnosticSeverity.Warning);
            levels.Add(FromRoot(root, diagnostics, DiagnosticSeverity.Warning));
        }

        return levels;
    }

    /// <summary>
    ///     Layers metadata maps: later maps win over earlier ones.
    /// </summary>
    /// <param name="levels">The maps from lowest to highest priority.</param>
    /// <returns>The combined map.</returns>
    public static MetaMap Layer(IEnumerable<MetaMap> levels) =>
        levels.Aggregate(MetaMap.Empty, (lower, higher) => lower.Merge(higher));

    /// <summary>
    ///     Maps the metadata to the PDF document information.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <returns>The document information.</returns>
    public static PdfInfo ToPdfInfo(MetaMap metadata)
    {
        var title = TextOf(metadata, "title");
        var subject = TextOf(metadata, "subject") ?? TextOf(metadata, "description");
        var language = TextOf(metadata, "language") ?? TextOf(metadata, "lang");

        var authors = Names(metadata, "author");
        var author = authors.Count == 0 ? null : string.Join(", ", authors);

        return new PdfInfo(title, author, subject, Keywords(metadata), language);
    }

    /// <summary>
    ///     Reads the text at a path when it is a non-blank scalar.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="path">The dotted path.</param>
    /// <returns>The trimmed text, or null.</returns>
    internal static string? TextOf(MetaMap metadata, string path) =>
        metadata.TryGet(path, out var value) && value is MetaScalar scalar && !string.IsNullOrWhiteSpace(scalar.Text)
            ? scalar.Text.Trim()
            : null;

    /// <summary>
    ///     Reads the names of the people at a path: text, a list of text, or a list of maps with a <c>name</c> key.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="path">The dotted path.</param>
    /// <returns>The names in order.</returns>
    private static List<string> Names(MetaMap metadata, string path)
    {
        var names = new List<string>();
        if (!metadata.TryGet(path, out var value))
        {
            return names;
        }

        var items = value is MetaList list ? list.Items : [value];
        foreach (var item in items)
        {
            var name = item switch
            {
                MetaScalar scalar => scalar.Text,
                MetaMap map when map.TryGet("name", out var inner) && inner is MetaScalar text => text.Text,
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(name))
            {
                names.Add(name.Trim());
            }
        }

        return names;
    }

    /// <summary>
    ///     Reads the keywords: a list of text, or one comma-separated text.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <returns>The keywords in order.</returns>
    private static List<string> Keywords(MetaMap metadata)
    {
        var keywords = new List<string>();
        if (!metadata.TryGet("keywords", out var value))
        {
            return keywords;
        }

        IEnumerable<string> texts = value switch
        {
            MetaList list => list.Items.OfType<MetaScalar>().Select(item => item.Text),
            MetaScalar scalar => scalar.Text.Split(','),
            _ => []
        };

        keywords.AddRange(texts.Select(text => text.Trim()).Where(text => text.Length > 0));
        return keywords;
    }
}
