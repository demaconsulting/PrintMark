using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Turns the path texts of project and Pandoc files into paths that a file scope can open.
/// </summary>
/// <remarks>
///     A path written in a file is relative to a folder that depends on the kind of file (the folder of the project
///     file for a native project, the working folder for Pandoc defaults); the text <c>${.}</c> stands for the folder of
///     the file itself. A rooted path is kept as it is: whether it is allowed is decided by the scope that opens it.
///     Results use forward slashes so that names in diagnostics do not depend on the platform.
/// </remarks>
internal static class ProjectPaths
{
    /// <summary>
    ///     The text that stands for the folder of the file that contains it.
    /// </summary>
    private const string FileFolderToken = "${.}";

    /// <summary>
    ///     Gets the folder of a file path.
    /// </summary>
    /// <param name="path">The path of a file.</param>
    /// <returns>The folder, or an empty string for a path with no folder.</returns>
    public static string FolderOf(string path)
    {
        var folder = Path.GetDirectoryName(path);
        return folder is null ? string.Empty : FsPath.ToForwardSlashes(folder);
    }

    /// <summary>
    ///     Resolves a path text against a base folder.
    /// </summary>
    /// <param name="text">The path as written.</param>
    /// <param name="baseFolder">The folder that relative paths are relative to; empty for the base folder of the scope.</param>
    /// <param name="fileFolder">The folder of the file that contains the text, for <c>${.}</c>.</param>
    /// <param name="resolved">Receives the path.</param>
    /// <param name="problem">Receives the reason when the path is malformed.</param>
    /// <returns><see langword="true"/> when the text is a well-formed path.</returns>
    public static bool TryResolve(string text, string baseFolder, string fileFolder, out string resolved, out string problem)
    {
        resolved = string.Empty;
        problem = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            problem = "A path must not be empty.";
            return false;
        }

        try
        {
            // The folder of the file is already a path for the scope, so a text that starts from it is not joined again
            var anchored = text.Contains(FileFolderToken, StringComparison.Ordinal);
            var expanded = text.Replace(FileFolderToken, fileFolder.Length == 0 ? "." : fileFolder, StringComparison.Ordinal);
            var joined = anchored || Path.IsPathRooted(expanded) ? expanded : FsPath.Join(baseFolder, expanded);
            resolved = FsPath.ToForwardSlashes(FsPath.Normalize(joined));
            return true;
        }
        catch (PathException ex)
        {
            problem = $"'{text}' is not a valid path: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    ///     Resolves a list of path texts, reporting the malformed ones.
    /// </summary>
    /// <param name="node">The node holding a text or a list of texts.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <param name="baseFolder">The folder that relative paths are relative to.</param>
    /// <param name="fileFolder">The folder of the file, for <c>${.}</c>.</param>
    /// <returns>The resolved paths in order.</returns>
    public static List<string> ResolveList(YamlNode node, string what, YamlBinder binder, string baseFolder, string fileFolder)
    {
        var result = new List<string>();
        foreach (var text in binder.AsTextList(node, what))
        {
            if (TryResolve(text, baseFolder, fileFolder, out var resolved, out var problem))
            {
                result.Add(resolved);
            }
            else
            {
                binder.Error(node, $"{what}: {problem}");
            }
        }

        return result;
    }

    /// <summary>
    ///     Tests whether a path text contains a glob wildcard.
    /// </summary>
    /// <param name="text">The path text.</param>
    /// <returns><see langword="true"/> when the text has <c>*</c>, <c>?</c>, or <c>[</c>.</returns>
    public static bool IsPattern(string text) => text.AsSpan().IndexOfAny('*', '?', '[') >= 0;
}

/// <summary>
///     The contents of a project as read from a native <c>printmark.yaml</c> or imported from Pandoc defaults: the
///     one model that <see cref="ProjectLoader"/> works from.
/// </summary>
/// <remarks>
///     All paths are already resolved (see <see cref="ProjectPaths"/>). The theme files, the overrides node tree, and
///     the resource path are carried through unchanged for the theme layering step; the page runs and the layout are
///     parsed and used by the compiler (page labels and the side of the first page).
/// </remarks>
/// <param name="Path">The path of the file the project was read from.</param>
/// <param name="Folder">The folder of that file.</param>
/// <param name="Output">The output name template, or null.</param>
/// <param name="Language">The language tag, or null.</param>
/// <param name="MetadataFiles">The metadata files in order, as paths.</param>
/// <param name="Metadata">The inline metadata.</param>
/// <param name="ThemeFiles">The theme files in order, as paths.</param>
/// <param name="Overrides">The <c>overrides</c> node tree (a partial theme) for the theme binder, or null.</param>
/// <param name="ResourcePath">The resource search folders in order.</param>
/// <param name="NumberHeadings">Whether headings are numbered.</param>
/// <param name="Runs">The page runs by name.</param>
/// <param name="FirstPageSide">The side of the first physical page (<c>recto</c> or <c>verso</c>), or null.</param>
/// <param name="Strict">Whether warnings are errors.</param>
/// <param name="Parts">All parts in order, of every kind (content, cover, back cover, and the generated kinds).</param>
internal sealed record ProjectFile(
    string Path,
    string Folder,
    string? Output,
    string? Language,
    IReadOnlyList<string> MetadataFiles,
    MetaMap Metadata,
    IReadOnlyList<string> ThemeFiles,
    YamlNode? Overrides,
    IReadOnlyList<string> ResourcePath,
    bool NumberHeadings,
    IReadOnlyDictionary<string, RunSpec> Runs,
    string? FirstPageSide,
    bool Strict,
    IReadOnlyList<PartSpec> Parts)
{
    /// <summary>
    ///     Gets the one-based line of the <c>output</c> key in the file, or <see langword="null"/> when the file has none: the
    ///     place of the template that a report of a field with no value names.
    /// </summary>
    public int? OutputLine { get; init; }

    /// <summary>
    ///     Gets the depth limit of heading numbers from <c>heading-numbers.depth</c>, or <see langword="null"/> when the
    ///     project does not set one.
    /// </summary>
    public int? HeadingDepth { get; init; }

    /// <summary>
    ///     Gets the default depth of the tables of contents from <c>toc.depth</c>, or <see langword="null"/> when the
    ///     project does not set one.
    /// </summary>
    public int? TocDepth { get; init; }

    /// <summary>
    ///     Gets the default title of the tables of contents from <c>toc.title</c>, or <see langword="null"/>.
    /// </summary>
    public string? TocTitle { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the project writes <c>page-runs</c>, which is when the PDF page labels are
    ///     written.
    /// </summary>
    public bool HasPageRuns { get; init; }

    /// <summary>
    ///     Gets the base address from <c>link-base-url</c> that links to files outside the document are made absolute
    ///     with, or <see langword="null"/> when the project sets none.
    /// </summary>
    public string? LinkBaseUrl { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a link <c>#anchor</c> that names no heading of its own file resolves to the one
    ///     heading of another file of the document that has the anchor, from <c>document-wide-links</c>; <see langword="true"/>
    ///     when the project does not set it, and for Pandoc defaults (Pandoc identifiers are document-wide).
    /// </summary>
    public bool DocumentWideLinks { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether a document-wide link to an anchor that several other files have resolves to the
    ///     first of them in document order, as Pandoc does, instead of being reported as ambiguous (<c>PM0043</c>). It is
    ///     read from <c>anchors: first</c> in the <c>x-printmark</c> key of a Pandoc defaults file; a native project file
    ///     has no such key, so it is <see langword="false"/>.
    /// </summary>
    public bool AnchorsFirst { get; init; }

    /// <summary>
    ///     Gets the PDF/A level from <c>pdfa</c>, or <see langword="null"/> when the project does not set one.
    /// </summary>
    public PdfALevel? PdfA { get; init; }

    /// <summary>
    ///     Gets the <c>attachments</c> of the project, or <see langword="null"/> when it sets none.
    /// </summary>
    public AttachmentSpec? Attachments { get; init; }

    /// <summary>
    ///     Gets the severities from the <c>severity</c> key, by code: the layer of the project file in the severity layers
    ///     (above nothing: the file may only raise what the stage reports, and ranks below the overrides of the host). Empty
    ///     when the file has no such key; a code that is well formed but not defined was reported and left out.
    /// </summary>
    public IReadOnlyDictionary<string, DiagnosticSeverity> SeverityOverrides { get; init; } = SeverityPolicy.None;

    /// <summary>
    ///     Gets the folder that the paths appended to the link base address are relative to: the project folder for a
    ///     native project, empty (the base folder of the scope) for Pandoc defaults, whose paths are relative to the
    ///     working folder.
    /// </summary>
    public string LinkRootFolder { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the resolved <c>input-files</c> of a Pandoc defaults file, for the hint that names a file found beside the
    ///     defaults file; empty for a native project.
    /// </summary>
    public IReadOnlyList<string> PandocInputFiles { get; init; } = [];

    /// <summary>
    ///     Gets the folder of the defaults file when the paths of its <c>input-files</c> are relative to the working folder
    ///     and the defaults file lies in another folder (a file that is missing may be found there), else
    ///     <see langword="null"/>.
    /// </summary>
    public string? PandocHintFolder { get; init; }

    /// <summary>
    ///     The text in the <c>files</c> of a frame part that stands for the <c>input-files</c> of the Pandoc defaults file.
    /// </summary>
    public const string InputFilesToken = "${input-files}";

    /// <summary>
    ///     The name of the page run that parts join when they name none.
    /// </summary>
    public const string DefaultRun = "main";

    /// <summary>
    ///     The identifier of the part that the top-level <c>files</c> shorthand creates.
    /// </summary>
    public const string ShorthandPartId = "body";

    private static readonly string[] TopLevelKeys =
    [
        "printmark", "output", "language", "metadata-files", "metadata", "theme", "overrides", "resource-path",
        "heading-numbers", "page-runs", "layout", "strict", "severity", "parts", "files", "link-base-url", "toc", "pdfa", "attachments", "document-wide-links"
    ];

    private static readonly string[] ContentKeys = ["id", "kind", "files", "each-file", "template", "first-template", "start", "run", "restart", "numbered", "toc", "appendix"];

    private static readonly string[] FrameKeys = ["id", "kind", "template", "run"];

    private static readonly string[] TocKeys = ["id", "kind", "template", "first-template", "start", "run", "restart", "title", "depth"];

    private static readonly string[] ListKeys = ["id", "kind", "template", "first-template", "start", "run", "restart", "title"];

    private static readonly string[] SignatoryKeys = ["id", "kind", "template", "first-template", "start", "run", "restart", "title", "groups", "anchors", "signature-fields", "toc"];

    private static readonly string[] RevisionKeys = ["id", "kind", "template", "first-template", "start", "run", "restart", "title", "toc", "show-empty"];

    private static readonly string[] AllPartKeys = [.. ContentKeys.Union(FrameKeys).Union(TocKeys).Union(SignatoryKeys).Union(RevisionKeys)];

    /// <summary>
    ///     Reads a native project file.
    /// </summary>
    /// <param name="root">The root map of the file; must contain <c>printmark</c>.</param>
    /// <param name="path">The path of the file.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <param name="frame">
    ///     <see langword="true"/> to read the <c>x-printmark</c> frame of a Pandoc defaults file: the text
    ///     <c>${input-files}</c> is accepted as a file entry, and a frame without <c>files</c> and <c>parts</c> has one body
    ///     part for the input files.
    /// </param>
    /// <returns>The project, or <see langword="null"/> when a problem makes it unusable.</returns>
    public static ProjectFile? Parse(YamlMap root, string path, List<Diagnostic> diagnostics, bool frame = false)
    {
        var binder = new YamlBinder(diagnostics);
        var folder = ProjectPaths.FolderOf(path);
        var errorsBefore = diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);

        binder.CheckKeys(root, TopLevelKeys, "the project file");
        CheckVersion(root, binder);

        var output = Optional(root, "output", binder, node => binder.AsText(node, "'output'"));
        var language = Optional(root, "language", binder, node => binder.AsText(node, "'language'"));
        var strict = Optional(root, "strict", binder, node => binder.AsBool(node, "'strict'")) ?? false;
        var severities = ReadSeverity(root, binder);
        var documentWideLinks = Optional(root, "document-wide-links", binder, node => binder.AsBool(node, "'document-wide-links'")) ?? true;
        var linkBaseUrl = root.Find("link-base-url") is { } baseEntry ? binder.AsText(baseEntry.Value, "'link-base-url'") : null;
        if (linkBaseUrl is not null && !Navigation.LinkTargets.IsValidBaseUrl(linkBaseUrl))
        {
            binder.Error(root.Find("link-base-url")!.Value, $"'link-base-url' must be an absolute http or https address such as 'https://example.com/repo/blob/main/', not '{linkBaseUrl}'.");
            linkBaseUrl = null;
        }
        var metadataFiles = ReadPaths(root, "metadata-files", binder, folder);
        var themeFiles = ReadPaths(root, "theme", binder, folder);
        var resourcePath = ReadPaths(root, "resource-path", binder, folder);
        var metadata = root.Find("metadata") is { } metadataEntry
            ? DocumentMetadata.FromEntry(metadataEntry, diagnostics)
            : MetaMap.Empty;
        var (numberHeadings, headingDepth) = ReadHeadingNumbers(root, binder);
        var runs = ReadPageRuns(root, binder);
        var side = ReadLayout(root, binder);
        var parts = ReadParts(root, binder, folder, frame);
        var (tocDepth, tocTitle) = ReadToc(root, binder);
        var pdfa = ReadPdfA(root, binder);
        var attachments = ReadAttachments(root, binder, folder);
        if (tocDepth is not null || tocTitle is not null)
        {
            parts = [.. parts.Select(part => part.Kind == PartKind.Toc
                ? part with { Depth = part.Depth ?? tocDepth, Title = part.Title ?? tocTitle }
                : part)];
        }
        foreach (var part in parts.Where(part => !runs.ContainsKey(part.Run)))
        {
            binder.Error(root, $"The part '{part.Id}' joins the page run '{part.Run}', which 'page-runs' does not define; the runs are {string.Join(", ", runs.Keys.OrderBy(key => key, StringComparer.Ordinal))}.");
        }

        var overrides = root.Find("overrides")?.Value;
        if (overrides is not null && binder.AsMap(overrides, "'overrides'") is null)
        {
            overrides = null;
        }

        if (diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) > errorsBefore)
        {
            return null;
        }

        return new ProjectFile(
            path, folder, output, language, metadataFiles, metadata, themeFiles, overrides, resourcePath,
            numberHeadings, runs, side, strict, parts)
        {
            OutputLine = root.Find("output")?.Line,
            HeadingDepth = headingDepth,
            TocDepth = tocDepth,
            TocTitle = tocTitle,
            LinkBaseUrl = linkBaseUrl,
            DocumentWideLinks = documentWideLinks,
            LinkRootFolder = folder,
            HasPageRuns = root.Find("page-runs") is not null,
            PdfA = pdfa,
            Attachments = attachments,
            SeverityOverrides = severities
        };
    }

    /// <summary>
    ///     Reads <c>severity</c>: a map from diagnostic codes to <c>info</c>, <c>warning</c>, or <c>error</c>.
    /// </summary>
    /// <remarks>
    ///     A key that is not written as a code (<c>PM</c> and four digits) or a level that is not one of the three words is
    ///     an error of the file. A key that is written as a code but that this version of PrintMark does not define is only a
    ///     warning (and an error in strict mode, like an unknown key), because a file is written against other versions of
    ///     the library; the entry is ignored. Retired codes are defined and accepted.
    /// </remarks>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The severities by code; empty when the key is absent or not a map.</returns>
    private static Dictionary<string, DiagnosticSeverity> ReadSeverity(YamlMap root, YamlBinder binder)
    {
        var result = new Dictionary<string, DiagnosticSeverity>(StringComparer.Ordinal);
        if (root.Find("severity") is not { } entry || binder.AsMap(entry.Value, "'severity'") is not { } map)
        {
            return result;
        }

        foreach (var item in map.Entries)
        {
            // The key must at least look like a code; a key that is another text is a mistake of the file
            if (!SeverityPolicy.IsWellFormedCode(item.Key))
            {
                binder.Error(item.Value, $"'severity' names '{item.Key}', which is not a diagnostic code such as PM0027.");
                continue;
            }

            // The level is one of three lower-case words; a quoted word is text and is fine, a number or a flag is not
            if (binder.AsText(item.Value, $"'severity.{item.Key}'") is not { } text)
            {
                continue;
            }

            if (!SeverityPolicy.TryParseLevel(text, out var severity))
            {
                binder.Error(item.Value, $"'severity.{item.Key}' must be info, warning, or error, not '{text}'.");
                continue;
            }

            // A code that this version does not define may be defined by the version the file was written for
            if (!DiagnosticCatalog.Contains(item.Key))
            {
                binder.Report(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.ProjectFileProblem,
                    item.Value,
                    $"'severity' names the code '{item.Key}', which this version of PrintMark does not define; the entry is ignored.");
                continue;
            }

            result[item.Key] = severity;
        }

        return result;
    }

    /// <summary>
    ///     Reads <c>pdfa</c>.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The level, or <see langword="null"/> when the key is absent or wrong.</returns>
    private static PdfALevel? ReadPdfA(YamlMap root, YamlBinder binder)
    {
        if (root.Find("pdfa") is not { } entry)
        {
            return null;
        }

        switch (binder.AsText(entry.Value, "'pdfa'"))
        {
            case "none":
                return PdfALevel.None;
            case "a3a":
                return PdfALevel.A3a;
            case "a3b":
                return PdfALevel.A3b;
            case "a3u":
                return PdfALevel.A3u;
            case null:
                return null;
            default:
                binder.Error(entry.Value, "'pdfa' must be none, a3a, a3b, or a3u.");
                return null;
        }
    }

    /// <summary>
    ///     Reads <c>attachments</c>.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <param name="folder">The project folder.</param>
    /// <returns>The attachments, or <see langword="null"/> when the key is absent or not a map.</returns>
    private static AttachmentSpec? ReadAttachments(YamlMap root, YamlBinder binder, string folder)
    {
        if (root.Find("attachments") is not { } entry || binder.AsMap(entry.Value, "'attachments'") is not { } map)
        {
            return null;
        }

        binder.CheckKeys(map, ["sources", "project-files", "files", "relationship"], "'attachments'");
        var sources = map.Find("sources") is { } sourcesEntry && binder.AsBool(sourcesEntry.Value, "'attachments.sources'") == true;
        var projectFiles = map.Find("project-files") is { } projectEntry && binder.AsBool(projectEntry.Value, "'attachments.project-files'") == true;
        var relationship = PdfAssociatedFileRelationship.Source;
        if (map.Find("relationship") is { } relationshipEntry && binder.AsText(relationshipEntry.Value, "'relationship'") is { } relationshipText
            && !AttachmentFile.TryParseRelationship(relationshipText, out relationship))
        {
            binder.Error(relationshipEntry.Value, "'relationship' must be source, data, supplement, alternative, or unspecified.");
            relationship = PdfAssociatedFileRelationship.Source;
        }

        var files = new List<AttachmentEntry>();
        if (map.Find("files") is { } filesEntry && binder.AsSequence(filesEntry.Value, "'attachments.files'") is { } sequence)
        {
            foreach (var item in sequence.Items)
            {
                if (ReadAttachmentEntry(item, binder, folder) is { } file)
                {
                    files.Add(file);
                }
            }
        }

        return new AttachmentSpec(sources, projectFiles, files, relationship);
    }

    /// <summary>
    ///     Reads one entry of <c>attachments.files</c>: a path, or a map with <c>path</c> and optional settings.
    /// </summary>
    private static AttachmentEntry? ReadAttachmentEntry(YamlNode item, YamlBinder binder, string folder)
    {
        string? path;
        string? name = null;
        string? description = null;
        string? mediaType = null;
        PdfAssociatedFileRelationship? relationship = null;
        if (item is YamlScalar scalar)
        {
            path = scalar.Value;
        }
        else if (binder.AsMap(item, "An attachment") is { } map)
        {
            binder.CheckKeys(map, ["path", "name", "description", "media-type", "relationship"], "an attachment");
            path = map.Find("path") is { } pathEntry ? binder.AsText(pathEntry.Value, "'path'") : null;
            name = TextOf(map, "name", binder);
            if (name is not null && !AttachmentFile.IsValidName(name, out var nameProblem))
            {
                // A name that is rooted, has '..', or is empty must never reach the file scope or the PDF file
                binder.Error(map.Find("name")!.Value, $"The attachment name '{name}' {nameProblem}.");
                name = null;
            }

            description = TextOf(map, "description", binder);
            mediaType = TextOf(map, "media-type", binder);
            if (TextOf(map, "relationship", binder) is { } text)
            {
                if (AttachmentFile.TryParseRelationship(text, out var parsed))
                {
                    relationship = parsed;
                }
                else
                {
                    binder.Error(map.Find("relationship")!.Value, "'relationship' must be source, data, supplement, alternative, or unspecified.");
                }
            }
        }
        else
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            binder.Error(item, "An attachment needs a 'path'.");
            return null;
        }

        if (!ProjectPaths.TryResolve(path, folder, folder, out var resolved, out var problem))
        {
            binder.Error(item, $"An attachment: {problem}");
            return null;
        }

        return new AttachmentEntry(resolved, name, description, mediaType, relationship);
    }

    /// <summary>
    ///     Checks the format version.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder that reports problems.</param>
    private static void CheckVersion(YamlMap root, YamlBinder binder)
    {
        var version = root.Find("printmark")!.Value;
        if (version is not YamlScalar { Value: "1" })
        {
            binder.Error(version, "This version of PrintMark reads 'printmark: 1' project files.");
        }
    }

    /// <summary>
    ///     Reads an optional key through a reader function.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="map">The map.</param>
    /// <param name="key">The key.</param>
    /// <param name="binder">The binder.</param>
    /// <param name="read">The function that reads the node.</param>
    /// <returns>The value, or default when the key is absent or wrong.</returns>
    private static T? Optional<T>(YamlMap map, string key, YamlBinder binder, Func<YamlNode, T?> read)
    {
        _ = binder;
        return map.Find(key) is { } entry ? read(entry.Value) : default;
    }

    /// <summary>
    ///     Reads a key that holds paths relative to the project folder.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="key">The key.</param>
    /// <param name="binder">The binder.</param>
    /// <param name="folder">The project folder.</param>
    /// <returns>The paths.</returns>
    private static List<string> ReadPaths(YamlMap map, string key, YamlBinder binder, string folder) =>
        map.Find(key) is { } entry ? ProjectPaths.ResolveList(entry.Value, $"'{key}'", binder, folder, folder) : [];

    /// <summary>
    ///     Reads <c>heading-numbers</c>.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>Whether numbering is enabled.</returns>
    private static (bool Enabled, int? Depth) ReadHeadingNumbers(YamlMap root, YamlBinder binder)
    {
        if (root.Find("heading-numbers") is not { } entry || binder.AsMap(entry.Value, "'heading-numbers'") is not { } map)
        {
            return (false, null);
        }

        binder.CheckKeys(map, ["enabled", "depth"], "'heading-numbers'");
        int? depth = map.Find("depth") is { } depthEntry ? binder.AsInt(depthEntry.Value, "'heading-numbers.depth'", 1, 6) : null;
        var enabled = map.Find("enabled") is { } enabledEntry && binder.AsBool(enabledEntry.Value, "'heading-numbers.enabled'") == true;
        return (enabled, depth);
    }

    /// <summary>
    ///     Reads <c>toc</c>: the defaults of the tables of contents.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The default depth and title; null for what is not written.</returns>
    private static (int? Depth, string? Title) ReadToc(YamlMap root, YamlBinder binder)
    {
        if (root.Find("toc") is not { } entry || binder.AsMap(entry.Value, "'toc'") is not { } map)
        {
            return (null, null);
        }

        binder.CheckKeys(map, ["depth", "title"], "'toc'");
        int? depth = map.Find("depth") is { } depthEntry ? binder.AsInt(depthEntry.Value, "'toc.depth'", 1, 6) : null;
        var title = map.Find("title") is { } titleEntry ? binder.AsText(titleEntry.Value, "'toc.title'") : null;
        return (depth, title);
    }

    /// <summary>
    ///     Reads <c>page-runs</c>: validated, and used for the page numbering and the page labels.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The runs by name; the implicit <c>main</c> run when none is written.</returns>
    private static Dictionary<string, RunSpec> ReadPageRuns(YamlMap root, YamlBinder binder)
    {
        var runs = new Dictionary<string, RunSpec>(StringComparer.Ordinal)
        {
            [DefaultRun] = new RunSpec(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
        };

        if (root.Find("page-runs") is not { } entry || binder.AsMap(entry.Value, "'page-runs'") is not { } map)
        {
            return runs;
        }

        foreach (var run in map.Entries)
        {
            if (binder.AsMap(run.Value, $"Page run '{run.Key}'") is not { } runMap)
            {
                continue;
            }

            binder.CheckKeys(runMap, ["style", "start", "blanks", "prefix"], $"page run '{run.Key}'");
            var style = PageNumberStyle.Arabic;
            if (runMap.Find("style") is { } styleEntry)
            {
                style = ParseStyle(styleEntry.Value, binder);
            }

            var start = runMap.Find("start") is { } startEntry ? binder.AsInt(startEntry.Value, "'start'", 1, 100000) ?? 1 : 1;
            var blanks = BlankPolicy.Count;
            if (runMap.Find("blanks") is { } blanksEntry)
            {
                blanks = binder.AsText(blanksEntry.Value, "'blanks'") switch
                {
                    "count" => BlankPolicy.Count,
                    "skip" => BlankPolicy.Skip,
                    _ => ReportBlanks(blanksEntry.Value, binder)
                };
            }

            var prefix = runMap.Find("prefix") is { } prefixEntry ? binder.AsText(prefixEntry.Value, "'prefix'") : null;
            runs[run.Key] = new RunSpec(style, start, blanks, string.IsNullOrEmpty(prefix) ? null : prefix);
        }

        return runs;
    }

    /// <summary>
    ///     Parses a page number style name.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The style; arabic after an error.</returns>
    private static PageNumberStyle ParseStyle(YamlNode node, YamlBinder binder)
    {
        switch (binder.AsText(node, "'style'"))
        {
            case "arabic":
                return PageNumberStyle.Arabic;
            case "lower-roman":
                return PageNumberStyle.LowerRoman;
            case "upper-roman":
                return PageNumberStyle.UpperRoman;
            case "lower-alpha":
                return PageNumberStyle.LowerAlpha;
            case "upper-alpha":
                return PageNumberStyle.UpperAlpha;
            default:
                binder.Error(node, "'style' must be arabic, lower-roman, upper-roman, lower-alpha, or upper-alpha.");
                return PageNumberStyle.Arabic;
        }
    }

    /// <summary>
    ///     Reports a bad <c>blanks</c> value.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The default policy.</returns>
    private static BlankPolicy ReportBlanks(YamlNode node, YamlBinder binder)
    {
        binder.Error(node, "'blanks' must be count or skip.");
        return BlankPolicy.Count;
    }

    /// <summary>
    ///     Reads <c>layout</c>: validated, and used for the side of the first page.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The side of the first page, or null.</returns>
    private static string? ReadLayout(YamlMap root, YamlBinder binder)
    {
        if (root.Find("layout") is not { } entry || binder.AsMap(entry.Value, "'layout'") is not { } map)
        {
            return null;
        }

        binder.CheckKeys(map, ["first-page-side"], "'layout'");
        if (map.Find("first-page-side") is not { } side)
        {
            return null;
        }

        var text = binder.AsText(side.Value, "'first-page-side'");
        if (text is "recto" or "verso")
        {
            return text;
        }

        binder.Error(side.Value, "'first-page-side' must be recto or verso.");
        return null;
    }

    /// <summary>
    ///     Reads <c>parts</c> or the <c>files</c> shorthand.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder.</param>
    /// <param name="folder">The project folder.</param>
    /// <param name="frame">Whether the map is the frame of a Pandoc defaults file.</param>
    /// <returns>The parts in order.</returns>
    private static List<PartSpec> ReadParts(YamlMap root, YamlBinder binder, string folder, bool frame)
    {
        var parts = new List<PartSpec>();
        var files = root.Find("files");
        var list = root.Find("parts");

        if (files is not null && list is not null)
        {
            binder.Error(list.Value, "Use either the top-level 'files' or 'parts', not both.");
            return parts;
        }

        if (files is null && list is null && frame)
        {
            // A frame that only sets the theme, the metadata, and the like: the input files are the body
            parts.Add(NewContent(ShorthandPartId, [InputFilesToken]));
            return parts;
        }

        if (files is not null)
        {
            var (paths, entries) = ReadFileEntries(files.Value, "'files'", binder, folder, frame);
            if (paths.Count == 0)
            {
                binder.Error(files.Value, "The project has no content: 'files' lists no file.");
            }

            parts.Add(NewContent(ShorthandPartId, paths, entries));
            return parts;
        }

        if (list is null)
        {
            binder.Error(root, "The project has no content: add 'files' or 'parts'.");
            return parts;
        }

        if (binder.AsSequence(list.Value, "'parts'") is not { } sequence)
        {
            return parts;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var item in sequence.Items)
        {
            index++;
            if (binder.AsMap(item, "A part") is { } map && ReadPart(map, index, binder, folder, frame) is { } part)
            {
                if (ids.Add(part.Id))
                {
                    parts.Add(part);
                }
                else
                {
                    binder.Error(item, $"The part id '{part.Id}' is used more than once.");
                }
            }
        }

        // Generated and template-only parts need something to generate from or to frame: at least one content part is required
        // (a content part without files was reported on its own)
        if (!parts.Any(part => part.Kind == PartKind.Content))
        {
            binder.Error(list.Value, "The project has no content: 'parts' needs at least one content part with files.");
        }

        return parts;
    }

    /// <summary>
    ///     Creates a content part with the defaults.
    /// </summary>
    /// <param name="id">The part id.</param>
    /// <param name="paths">The file entries as paths or patterns.</param>
    /// <param name="entries">What the list says about each entry, by entry text.</param>
    /// <returns>The part.</returns>
    private static PartSpec NewContent(string id, IReadOnlyList<string> paths, IReadOnlyDictionary<string, FileEntry>? entries = null) =>
        new(id, PartKind.Content, null, null, PartStart.Any, DefaultRun, false, paths, Entries: entries);

    /// <summary>
    ///     Reads one part.
    /// </summary>
    /// <param name="map">The part map.</param>
    /// <param name="index">The one-based index of the part, for a default id.</param>
    /// <param name="binder">The binder.</param>
    /// <param name="folder">The project folder.</param>
    /// <param name="frame">Whether the part belongs to the frame of a Pandoc defaults file.</param>
    /// <returns>The part, or null after an error.</returns>
    private static PartSpec? ReadPart(YamlMap map, int index, YamlBinder binder, string folder, bool frame)
    {
        var kind = PartKind.Content;
        if (map.Find("kind") is { } kindEntry)
        {
            switch (binder.AsText(kindEntry.Value, "'kind'"))
            {
                case "content":
                    break;
                case "cover":
                    kind = PartKind.Cover;
                    break;
                case "back-cover":
                    kind = PartKind.BackCover;
                    break;
                case "toc":
                    kind = PartKind.Toc;
                    break;
                case "list-of-figures":
                    kind = PartKind.ListOfFigures;
                    break;
                case "list-of-tables":
                    kind = PartKind.ListOfTables;
                    break;
                case "signatories":
                    kind = PartKind.Signatories;
                    break;
                case "revisions":
                    kind = PartKind.Revisions;
                    break;
                default:
                    binder.Error(kindEntry.Value, "'kind' must be content, cover, back-cover, toc, list-of-figures, list-of-tables, signatories, or revisions.");
                    return null;
            }
        }

        var kindName = kind switch
        {
            PartKind.BackCover => "back-cover",
            PartKind.ListOfFigures => "list-of-figures",
            PartKind.ListOfTables => "list-of-tables",
            _ => kind.ToString().ToLowerInvariant()
        };
        var valid = kind switch
        {
            PartKind.Content => ContentKeys,
            PartKind.Toc => TocKeys,
            PartKind.ListOfFigures or PartKind.ListOfTables => ListKeys,
            PartKind.Signatories => SignatoryKeys,
            PartKind.Revisions => RevisionKeys,
            _ => FrameKeys
        };
        foreach (var entry in map.Entries.Where(e => !valid.Contains(e.Key) && AllPartKeys.Contains(e.Key)))
        {
            binder.Error(entry.Value, $"The key '{entry.Key}' is not valid for a part of kind '{kindName}'.");
        }

        binder.CheckKeys(map, AllPartKeys, "a part");

        var id = map.Find("id") is { } idEntry ? binder.AsText(idEntry.Value, "'id'") : null;
        if (id is not null && string.IsNullOrWhiteSpace(id))
        {
            // An empty identifier cannot name the part in diagnostics or fields
            binder.Error(map.Find("id")!.Value, "'id' must not be empty or white space.");
            id = null;
        }

        id ??= $"part-{index}";
        var template = TextOf(map, "template", binder);
        var run = TextOf(map, "run", binder) ?? DefaultRun;

        if (kind.IsGenerated())
        {
            var generatedStart = ReadStart(map, binder);
            var generatedRestart = map.Find("restart") is { } generatedRestartEntry && binder.AsBool(generatedRestartEntry.Value, "'restart'") == true;
            var title = TextOf(map, "title", binder);
            int? depth = map.Find("depth") is { } depthEntry && kind == PartKind.Toc ? binder.AsInt(depthEntry.Value, "'depth'", 1, 6) : null;
            return new PartSpec(id, kind, template, TextOf(map, "first-template", binder), generatedStart, run, generatedRestart, [], Title: title, Depth: depth);
        }

        if (kind is PartKind.Signatories or PartKind.Revisions)
        {
            var groups = kind == PartKind.Signatories && map.Find("groups") is { } groupsEntry ? binder.AsTextList(groupsEntry.Value, "'groups'") : null;
            bool? anchors = kind == PartKind.Signatories && map.Find("anchors") is { } anchorsEntry ? binder.AsBool(anchorsEntry.Value, "'anchors'") : null;
            bool? fields = kind == PartKind.Signatories && map.Find("signature-fields") is { } fieldsEntry ? binder.AsBool(fieldsEntry.Value, "'signature-fields'") : null;
            var restartPart = map.Find("restart") is { } restartPartEntry && binder.AsBool(restartPartEntry.Value, "'restart'") == true;
            var showEmpty = kind != PartKind.Revisions || map.Find("show-empty") is not { } showEmptyEntry || binder.AsBool(showEmptyEntry.Value, "'show-empty'") != false;
            return new PartSpec(id, kind, template, TextOf(map, "first-template", binder), ReadStart(map, binder), run, restartPart, [], Title: TextOf(map, "title", binder), Groups: groups, Anchors: anchors, SignatureFields: fields, InToc: ReadInToc(map, binder), ShowEmpty: showEmpty);
        }

        if (kind != PartKind.Content)
        {
            return new PartSpec(id, kind, template, null, PartStart.Any, run, false, []);
        }

        var (entries, fileOptions) = map.Find("files") is { } filesEntry
            ? ReadFileEntries(filesEntry.Value, "'files'", binder, folder, frame)
            : (new List<string>(), new Dictionary<string, FileEntry>(StringComparer.Ordinal));
        if (entries.Count == 0)
        {
            binder.Error(map, $"The content part '{id}' needs 'files'.");
        }

        var start = ReadStart(map, binder);
        var restart = map.Find("restart") is { } restartEntry && binder.AsBool(restartEntry.Value, "'restart'") == true;
        var firstTemplate = TextOf(map, "first-template", binder);
        var eachFile = map.Find("each-file") is { } eachFileEntry && binder.AsBool(eachFileEntry.Value, "'each-file'") == true;
        var numbered = map.Find("numbered") is not { } numberedEntry || binder.AsBool(numberedEntry.Value, "'numbered'") != false;
        var appendix = map.Find("appendix") is { } appendixEntry && binder.AsBool(appendixEntry.Value, "'appendix'") == true;

        return new PartSpec(id, kind, template, firstTemplate, start, run, restart, entries, eachFile, numbered, InToc: ReadInToc(map, binder), Appendix: appendix, Entries: fileOptions);
    }

    /// <summary>
    ///     Reads the <c>toc</c> key of a content, signatories, or revisions part: whether its headings are listed in the
    ///     generated table of contents.
    /// </summary>
    /// <remarks>
    ///     A value that is not <c>true</c> or <c>false</c> is reported (with file and line) and the part stays listed, so
    ///     that a mistake never hides a part silently.
    /// </remarks>
    /// <param name="map">The map of the part.</param>
    /// <param name="binder">Reads the value and reports a wrong one.</param>
    /// <returns><see langword="false"/> only when the key says <c>false</c>.</returns>
    private static bool ReadInToc(YamlMap map, YamlBinder binder) =>
        map.Find("toc") is not { } entry || binder.AsBool(entry.Value, "'toc'") != false;

    /// <summary>
    ///     Reads the <c>start</c> key of a content part.
    /// </summary>
    /// <param name="map">The part map.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The start rule.</returns>
    private static PartStart ReadStart(YamlMap map, YamlBinder binder)
    {
        if (map.Find("start") is not { } entry)
        {
            return PartStart.Any;
        }

        switch (binder.AsText(entry.Value, "'start'"))
        {
            case "any":
                return PartStart.Any;
            case "next":
                return PartStart.Next;
            case "recto":
                return PartStart.Recto;
            case "verso":
                return PartStart.Verso;
            default:
                binder.Error(entry.Value, "'start' must be any, next, recto, or verso.");
                return PartStart.Any;
        }
    }

    /// <summary>
    ///     Reads an optional text key of a part.
    /// </summary>
    /// <param name="map">The part map.</param>
    /// <param name="key">The key.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The text, or null.</returns>
    private static string? TextOf(YamlMap map, string key, YamlBinder binder) =>
        map.Find(key) is { } entry ? binder.AsText(entry.Value, $"'{key}'") : null;

    /// <summary>
    ///     Reads the <c>files</c> entries: paths or patterns relative to the project folder, each as text or as a map
    ///     (<c>{path: Rules.inc, as: code, lines: "10-40"}</c>, see <see cref="FileEntryReader"/>).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="binder">The binder.</param>
    /// <param name="folder">The project folder.</param>
    /// <param name="frame">
    ///     Whether the entries belong to the frame of a Pandoc defaults file, where <see cref="InputFilesToken"/> is kept as
    ///     it is; anywhere else the token is an error.
    /// </param>
    /// <returns>The entries in the order written as paths or patterns, and what each says (the type, the options, and its line) by entry text.</returns>
    internal static (List<string> Paths, Dictionary<string, FileEntry> Entries) ReadFileEntries(YamlNode node, string what, YamlBinder binder, string folder, bool frame)
    {
        var result = new List<string>();
        var entries = new Dictionary<string, FileEntry>(StringComparer.Ordinal);
        IReadOnlyList<YamlNode> items;
        if (node is YamlScalar)
        {
            items = [node];
        }
        else if (binder.AsSequence(node, what) is { } sequence)
        {
            items = sequence.Items;
        }
        else
        {
            return (result, entries);
        }

        foreach (var item in items)
        {
            var (text, entry) = ReadFileEntry(item, what, binder);
            if (text is null)
            {
                continue;
            }

            if (text.Contains(InputFilesToken, StringComparison.Ordinal))
            {
                if (frame && text == InputFilesToken)
                {
                    result.Add(text);
                }
                else
                {
                    binder.Error(item, $"{what}: '{InputFilesToken}' stands for the 'input-files' of a Pandoc defaults file and is valid only as an entry of its 'x-printmark' frame; a native project lists its files.");
                }
            }
            else if (ProjectPaths.TryResolve(text, folder, folder, out var resolved, out var problem))
            {
                result.Add(resolved);
                entries.TryAdd(resolved, entry);
            }
            else
            {
                binder.Error(item, $"{what}: {problem}");
            }
        }

        return (result, entries);
    }

    /// <summary>
    ///     Reads one entry of a file list: a path as text or a map with a <c>path</c>.
    /// </summary>
    /// <param name="item">The node of the entry.</param>
    /// <param name="what">Names the list in messages.</param>
    /// <param name="binder">The binder.</param>
    /// <returns>The path as written (<see langword="null"/> after an error) and the entry.</returns>
    private static (string? Path, FileEntry Entry) ReadFileEntry(YamlNode item, string what, YamlBinder binder)
    {
        switch (item)
        {
            case YamlScalar scalar:
                return (scalar.Value, new FileEntry(Source: scalar.Source, Line: scalar.Line));
            case YamlMap map:
                return FileEntryReader.Read(map, binder);
            default:
                binder.Error(item, $"An entry of {what} must be text or a map with a 'path', not {item.KindName}.");
                return (null, new FileEntry());
        }
    }
}
