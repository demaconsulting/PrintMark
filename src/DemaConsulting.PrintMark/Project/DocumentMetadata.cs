using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     The PDF document information that the metadata of a document maps to.
/// </summary>
/// <param name="Title">The title, or null when the metadata has none.</param>
/// <param name="Author">The authors joined with a comma, or null.</param>
/// <param name="Subject">The subject (from <c>subject</c>, else <c>description</c>), or null.</param>
/// <param name="Keywords">The keywords; empty when there are none.</param>
/// <param name="Language">The language tag (from <c>language</c>, else <c>lang</c>), or null.</param>
/// <param name="PdfTitle">
///     The title of the PDF information that the <c>pdf-title</c> template expanded to, or null when there is no
///     <c>pdf-title</c> (or it was not expanded yet) and <paramref name="Title"/> is the PDF title.
/// </param>
/// <param name="PdfAuthor">
///     The author of the PDF information that the <c>pdf-author</c> template expanded to, or null when there is none (or it
///     was not expanded yet, or it expanded to nothing) and <paramref name="Author"/> is the PDF author.
/// </param>
/// <param name="PdfSubject">
///     The subject that the <c>pdf-subject</c> template expanded to, or null when <paramref name="Subject"/> is the PDF
///     subject.
/// </param>
/// <param name="PdfKeywords">
///     The keywords that the <c>pdf-keywords</c> template expanded to (split at the commas), or null when
///     <paramref name="Keywords"/> are the PDF keywords.
/// </param>
internal sealed record PdfInfo(
    string? Title,
    string? Author,
    string? Subject,
    IReadOnlyList<string> Keywords,
    string? Language,
    string? PdfTitle = null,
    string? PdfAuthor = null,
    string? PdfSubject = null,
    IReadOnlyList<string>? PdfKeywords = null);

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
    ///     The metadata key of the template for the title of the PDF information.
    /// </summary>
    internal const string PdfTitleKey = "pdf-title";

    /// <summary>
    ///     The metadata key of the template for the author of the PDF information.
    /// </summary>
    internal const string PdfAuthorKey = "pdf-author";

    /// <summary>
    ///     The metadata key of the template for the subject of the PDF information.
    /// </summary>
    internal const string PdfSubjectKey = "pdf-subject";

    /// <summary>
    ///     The metadata key of the template for the keywords of the PDF information.
    /// </summary>
    internal const string PdfKeywordsKey = "pdf-keywords";

    /// <summary>
    ///     The name that stands for the place of a value that <c>--meta</c> set (it has no file and no line).
    /// </summary>
    internal const string MetaOption = "--meta";

    /// <summary>
    ///     The name that stands for the place of the title that <c>--title</c> set.
    /// </summary>
    internal const string TitleOption = "--title";

    /// <summary>
    ///     The name that stands for the place of the author that <c>--author</c> set.
    /// </summary>
    internal const string AuthorOption = "--author";

    /// <summary>
    ///     Converts a YAML tree to a metadata value; the plain word <c>none</c> becomes empty text ("deliberately empty").
    /// </summary>
    /// <param name="node">The YAML node.</param>
    /// <returns>The metadata value.</returns>
    public static MetaValue FromYaml(YamlNode node) => FromYaml(node, null);

    /// <summary>
    ///     Converts a YAML tree to a metadata value that remembers where each value was written: the file and the line of
    ///     its key (the line of the node for the root and for the item of a list), so that layering the levels of the
    ///     metadata keeps the place of every key.
    /// </summary>
    /// <param name="node">The YAML node.</param>
    /// <param name="keyLine">The line of the key that holds the node, or null for a node that is not the value of a key.</param>
    /// <returns>The metadata value.</returns>
    private static MetaValue FromYaml(YamlNode node, int? keyLine)
    {
        var place = new SourcePlace(node.Source, keyLine ?? node.Line);
        return node switch
        {
            YamlScalar scalar => new MetaScalar(scalar.IsNone ? string.Empty : scalar.Value, scalar.Source) { Place = place, IsPlain = scalar.IsPlain },
            YamlSequence sequence => new MetaList(sequence.Items.Select(item => FromYaml(item, null))) { Place = place },
            YamlMap map => new MetaMap(map.Entries.Select(entry => new KeyValuePair<string, MetaValue>(entry.Key, FromYaml(entry.Value, entry.Line)))) { Place = place },
            _ => throw new ArgumentException("Unknown YAML node.", nameof(node))
        };
    }

    /// <summary>
    ///     Reads the value of a <c>metadata</c> key of a project or defaults file as a map whose place is the key (a report of
    ///     a missing key does not name it: a key that is set in no file is reported at the metadata source of the document
    ///     itself, see <see cref="PlaceOfMetadata"/>).
    /// </summary>
    /// <param name="entry">The entry of the <c>metadata</c> (or <c>variables</c>) key.</param>
    /// <param name="diagnostics">Receives a problem report.</param>
    /// <returns>The map; empty when the value is not a map (reported).</returns>
    public static MetaMap FromEntry(YamlEntry entry, List<Diagnostic> diagnostics) =>
        new(FromRoot(entry.Value, diagnostics, DiagnosticSeverity.Error).Entries) { Place = new SourcePlace(entry.Value.Source, entry.Line) };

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
    ///     Chooses the place that a report of a missing field names as its file and line when no existing key is above the
    ///     field, that is, for a key that is set in no file: the metadata source of the document itself, never the
    ///     <c>metadata</c> key of a project that other documents may share (a value set there would be the value of every
    ///     document, and would hide the failure for all of them), so the place does not depend on whether the project has
    ///     such a key. In the order of priority it is the first block of front matter of the first input (at the line of its
    ///     first key; the front matter of a later input is not used), else
    ///     the command-line option that gave the metadata (<see cref="MetaOption"/>, <see cref="TitleOption"/>, or
    ///     <see cref="AuthorOption"/>, which have no line), else the project or defaults file (the definition of the
    ///     document) at line 1, else the first source at line 1.
    /// </summary>
    /// <param name="projectPath">The path of the project file, or empty for a plain list of sources.</param>
    /// <param name="frontMatter">The front matter blocks in document order.</param>
    /// <param name="sources">The sources in document order.</param>
    /// <param name="commandLine">The name of the command-line option that gave metadata, or null when none did.</param>
    /// <returns>The place, or null when there is no source at all.</returns>
    internal static SourcePlace? PlaceOfMetadata(
        string projectPath,
        IReadOnlyList<FrontMatter> frontMatter,
        IReadOnlyList<MarkdownSource> sources,
        string? commandLine = null)
    {
        // Only the front matter of the FIRST input counts: a later input is not where the document's own metadata is
        var first = sources.Count > 0
            ? frontMatter.FirstOrDefault(block => string.Equals(block.Source, sources[0].Name, StringComparison.Ordinal))
            : null;
        if (first is not null)
        {
            return new SourcePlace(first.Source, first.LineOffset + 1);
        }

        if (commandLine is not null)
        {
            return new SourcePlace(commandLine, null);
        }

        if (projectPath.Length > 0)
        {
            return new SourcePlace(projectPath, 1);
        }

        return sources.Count > 0 ? new SourcePlace(sources[0].Name, 1) : null;
    }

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
    ///     Expands the <c>pdf-title</c> template of the metadata, the title of the PDF information (and of the XMP
    ///     metadata) when the document wants one that differs from <c>title</c>, such as a document number and a title.
    /// </summary>
    /// <remarks>
    ///     The template is a field template like the cells of a page header, against the metadata: <c>title</c> falls back
    ///     to <paramref name="fallbackTitle"/> (the first heading, else the first file name) when the metadata has none, a
    ///     missing field is reported like in a header cell (PM0015, a warning in strict mode), and a late field such as
    ///     <c>{page}</c> is a PM0016 error. White space of the result is collapsed to single spaces. The result is
    ///     <see langword="null"/>, and <c>title</c> is the PDF title, when there is no template, when the expansion
    ///     reported an error, or when it came out empty (which is reported).
    /// </remarks>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title that fields use when the metadata has none.</param>
    /// <param name="constants">The theme constants, or null for none.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives the problems of the expansion.</param>
    /// <param name="source">The file that holds the project, for diagnostics; may be null.</param>
    /// <param name="place">
    ///     The place of the metadata (file and line), which a report of a missing field names as its location; or null, when
    ///     the report names <paramref name="source"/> as before.
    /// </param>
    /// <returns>The title, or null when <c>title</c> is the PDF title.</returns>
    public static string? ExpandPdfTitle(
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyDictionary<string, string>? constants,
        bool strict,
        List<Diagnostic> diagnostics,
        string? source,
        SourcePlace? place = null) =>
        ExpandPdfProperty(PdfTitleKey, "the title is", metadata, fallbackTitle, constants, strict, diagnostics, source, place);

    /// <summary>
    ///     Expands the <c>pdf-author</c> template of the metadata, the author of the PDF information (and of the XMP
    ///     metadata) for a document whose author is not the signers (a tool-made report for an organization, a document that
    ///     only approvers sign), by the rules of <see cref="ExpandPdfTitle"/>.
    /// </summary>
    /// <remarks>
    ///     A list of authors is written <c>{author.*.name}</c> (a bare <c>{author}</c> of a list of maps expands to every
    ///     text value, the roles too). The result is <see langword="null"/>, and the author of the metadata (the names at
    ///     <c>author</c>) is the PDF author, when there is no template, when the expansion reported an error, or when it came
    ///     out empty (which is reported).
    /// </remarks>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title that fields use when the metadata has none.</param>
    /// <param name="constants">The theme constants, or null for none.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives the problems of the expansion.</param>
    /// <param name="source">The file that holds the project, for diagnostics; may be null.</param>
    /// <param name="place">The place of the metadata, which a report of a missing field names; or null.</param>
    /// <returns>The author, or null when the author of the metadata is the PDF author.</returns>
    public static string? ExpandPdfAuthor(
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyDictionary<string, string>? constants,
        bool strict,
        List<Diagnostic> diagnostics,
        string? source,
        SourcePlace? place = null) =>
        ExpandPdfProperty(PdfAuthorKey, "the author is", metadata, fallbackTitle, constants, strict, diagnostics, source, place);

    /// <summary>
    ///     Expands the <c>pdf-subject</c> template of the metadata, the subject of the PDF information (and of the XMP
    ///     metadata), by the rules of <see cref="ExpandPdfTitle"/>.
    /// </summary>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title that fields use when the metadata has none.</param>
    /// <param name="constants">The theme constants, or null for none.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives the problems of the expansion.</param>
    /// <param name="source">The file that holds the project, for diagnostics; may be null.</param>
    /// <param name="place">The place of the metadata, which a report of a missing field names; or null.</param>
    /// <returns>The subject, or null when the <c>subject</c> (else <c>description</c>) of the metadata is the PDF subject.</returns>
    public static string? ExpandPdfSubject(
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyDictionary<string, string>? constants,
        bool strict,
        List<Diagnostic> diagnostics,
        string? source,
        SourcePlace? place = null) =>
        ExpandPdfProperty(PdfSubjectKey, "the subject is", metadata, fallbackTitle, constants, strict, diagnostics, source, place);

    /// <summary>
    ///     Expands the <c>pdf-keywords</c> template of the metadata, the keywords of the PDF information (and of the XMP
    ///     metadata), by the rules of <see cref="ExpandPdfTitle"/>; the text is split at the commas, each keyword is trimmed,
    ///     and empty ones are dropped, as a <c>keywords</c> text of the metadata is read.
    /// </summary>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title that fields use when the metadata has none.</param>
    /// <param name="constants">The theme constants, or null for none.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives the problems of the expansion.</param>
    /// <param name="source">The file that holds the project, for diagnostics; may be null.</param>
    /// <param name="place">The place of the metadata, which a report of a missing field names; or null.</param>
    /// <returns>The keywords, or null when the <c>keywords</c> of the metadata are the PDF keywords.</returns>
    public static IReadOnlyList<string>? ExpandPdfKeywords(
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyDictionary<string, string>? constants,
        bool strict,
        List<Diagnostic> diagnostics,
        string? source,
        SourcePlace? place = null)
    {
        var text = ExpandPdfProperty(PdfKeywordsKey, "the keywords are", metadata, fallbackTitle, constants, strict, diagnostics, source, place);
        if (text is null)
        {
            return null;
        }

        var keywords = text.Split(',').Select(keyword => keyword.Trim()).Where(keyword => keyword.Length > 0).ToList();
        if (keywords.Count > 0)
        {
            return keywords;
        }

        ReportEmptyProperty(PdfKeywordsKey, TextOf(metadata, PdfKeywordsKey) ?? string.Empty, "the keywords are", strict, diagnostics, source, PlaceOfKey(metadata, PdfKeywordsKey, place));
        return null;
    }

    /// <summary>
    ///     Expands the four templates of the PDF information (<c>pdf-title</c>, <c>pdf-author</c>, <c>pdf-subject</c>, and
    ///     <c>pdf-keywords</c>) into the information that the metadata gave, each by the rules of
    ///     <see cref="ExpandPdfTitle"/>; a property whose template is not asked for, is absent, or gives nothing is left as
    ///     it was.
    /// </summary>
    /// <param name="info">The information that the metadata gave.</param>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title that fields use when the metadata has none.</param>
    /// <param name="constants">The theme constants, or null for none.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives the problems of the expansions.</param>
    /// <param name="source">The file that holds the project, for diagnostics; may be null.</param>
    /// <param name="place">The place of the metadata, which a report of a missing field names; or null.</param>
    /// <param name="skipTitle">Whether the title is not expanded (a title was given by the caller).</param>
    /// <param name="skipAuthor">Whether the author is not expanded (an author was given by the caller).</param>
    /// <param name="skipSubject">Whether the subject is not expanded (a subject was given by the caller).</param>
    /// <param name="skipKeywords">Whether the keywords are not expanded (keywords were given by the caller).</param>
    /// <returns>The information with the expanded properties.</returns>
    public static PdfInfo ExpandPdfInformation(
        PdfInfo info,
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyDictionary<string, string>? constants,
        bool strict,
        List<Diagnostic> diagnostics,
        string? source,
        SourcePlace? place,
        bool skipTitle = false,
        bool skipAuthor = false,
        bool skipSubject = false,
        bool skipKeywords = false) =>
        info with
        {
            PdfTitle = skipTitle ? info.PdfTitle : ExpandPdfTitle(metadata, fallbackTitle, constants, strict, diagnostics, source, place),
            PdfAuthor = skipAuthor ? info.PdfAuthor : ExpandPdfAuthor(metadata, fallbackTitle, constants, strict, diagnostics, source, place),
            PdfSubject = skipSubject ? info.PdfSubject : ExpandPdfSubject(metadata, fallbackTitle, constants, strict, diagnostics, source, place),
            PdfKeywords = skipKeywords ? info.PdfKeywords : ExpandPdfKeywords(metadata, fallbackTitle, constants, strict, diagnostics, source, place)
        };

    /// <summary>
    ///     Expands the template of one property of the PDF information: a field template like the cells of a page header,
    ///     against the metadata, with the theme constants.
    /// </summary>
    /// <param name="key">The metadata key of the template.</param>
    /// <param name="what">The words that say which property is used when the template gives nothing (<c>the title is</c>, <c>the keywords are</c>).</param>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title that fields use when the metadata has none.</param>
    /// <param name="constants">The theme constants, or null for none.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives the problems of the expansion.</param>
    /// <param name="source">The file that holds the project, for diagnostics; may be null.</param>
    /// <param name="place">The place of the metadata, or null.</param>
    /// <returns>The text with its white space collapsed, or null when there is no template, the expansion reported an error, or it came out empty.</returns>
    private static string? ExpandPdfProperty(
        string key,
        string what,
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyDictionary<string, string>? constants,
        bool strict,
        List<Diagnostic> diagnostics,
        string? source,
        SourcePlace? place)
    {
        var template = TextOf(metadata, key);
        if (template is null)
        {
            return null;
        }

        var values = TextOf(metadata, "title") is null && fallbackTitle.Length > 0
            ? metadata.With("title", new MetaScalar(fallbackTitle))
            : metadata;
        var errorsBefore = diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);
        var expanded = FieldTemplate.Expand(template, new FieldContext(values, null, strict, constants) { MetadataPlace = place }, diagnostics, source);
        if (diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) > errorsBefore)
        {
            return null;
        }

        var text = string.Join(' ', expanded.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > 0)
        {
            return text;
        }

        ReportEmptyProperty(key, template, what, strict, diagnostics, source, PlaceOfKey(metadata, key, place));
        return null;
    }

    /// <summary>
    ///     Gives the place where a key of the metadata was written, so that a report about the template it holds names that
    ///     file and line.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="key">The key.</param>
    /// <param name="fallback">The place to give when the key has none (the place of the metadata), or null.</param>
    /// <returns>The place of the key, else the fallback.</returns>
    private static SourcePlace? PlaceOfKey(MetaMap metadata, string key, SourcePlace? fallback) =>
        metadata.TryGet(key, out var value) && value.Place is { } place ? place : fallback;

    /// <summary>
    ///     Reports a template of the PDF information that expands to nothing (PM0015, information; a warning in strict
    ///     mode), so that the property of the metadata is used instead.
    /// </summary>
    /// <param name="key">The metadata key of the template.</param>
    /// <param name="template">The template text.</param>
    /// <param name="what">The words that say which property is used instead (<c>the title is</c>).</param>
    /// <param name="strict">Whether the report is a warning.</param>
    /// <param name="diagnostics">Receives the report.</param>
    /// <param name="source">The file that holds the project, or null.</param>
    /// <param name="place">The place of the key that holds the template (its file and line), which the report names, or null.</param>
    private static void ReportEmptyProperty(string key, string template, string what, bool strict, List<Diagnostic> diagnostics, string? source, SourcePlace? place) =>
        diagnostics.Add(new Diagnostic(
            strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info,
            DiagnosticCodes.MissingField,
            $"The '{key}' template '{template}' expands to nothing; {what} used for the PDF information instead.",
            place?.File ?? source,
            place?.Line));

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
