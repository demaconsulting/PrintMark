namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Imports a Pandoc defaults file (such as the <c>definition.yaml</c> files of the documentation build) into the
///     project model, reporting what PrintMark cannot honor.
/// </summary>
/// <remarks>
///     <para>
///         Mapping: <c>input-files</c> become one content part; <c>metadata-files</c>, <c>metadata</c>, <c>variables</c>
///         (below <c>metadata</c>), and <c>resource-path</c> map directly; <c>number-sections</c> enables heading
///         numbers; <c>table-of-contents</c> adds a <c>toc</c> part before the body (<c>toc-depth</c> sets its depth). <c>template</c> is a Warning and the keys that only
///         steer Pandoc itself (<c>filters</c>, <c>embed-resources</c>, <c>from</c>, ...) an Info, both
///         <see cref="DiagnosticCodes.PandocKeyIgnored"/>; any other key is <see cref="DiagnosticCodes.UnknownKey"/>.
///     </para>
///     <para>
///         As in Pandoc, relative paths are relative to the working folder (the base folder of the scope), not to the
///         defaults file; <c>${.}</c> is the folder of the defaults file. The importer reads no input file.
///     </para>
/// </remarks>
internal static class PandocImport
{
    /// <summary>
    ///     The keys of the Pandoc defaults schema that steer Pandoc only (readers, writers, filters, citations, includes,
    ///     the PDF engine, and the logging of Pandoc itself); each is reported as an Info and ignored. The list follows the
    ///     defaults schema of Pandoc, so that a valid defaults file is not reported as full of unknown keys.
    /// </summary>
    private static readonly string[] IgnoredKeys =
    [
        "filters", "lua-filter", "embed-resources", "self-contained", "standalone", "pdf-engine", "pdf-engine-opt",
        "from", "to", "reader", "writer", "css", "output-file", "verbosity", "data-dir", "defaults", "shift-heading-level-by",
        "highlight-style", "top-level-division", "columns", "dpi", "eol", "wrap", "tab-stop", "preserve-tabs", "strip-comments",
        "citeproc", "bibliography", "csl", "citation-abbreviations", "cite-method", "natbib", "biblatex",
        "include-in-header", "include-before-body", "include-after-body", "syntax-definitions", "listings",
        "extract-media", "reference-doc", "request-headers", "sandbox", "fail-if-warnings", "log-file", "trace",
        "default-image-extension", "file-scope", "indented-code-classes", "abbreviations", "section-divs",
        "identifier-prefix", "title-prefix", "number-offset", "slide-level", "incremental", "reference-links",
        "reference-location", "figure-caption-position", "table-caption-position", "html-q-tags", "email-obfuscation",
        "ascii", "toc-title", "epub-metadata", "epub-cover-image", "epub-fonts", "epub-chapter-level", "epub-subdirectory"
    ];

    /// <summary>
    ///     The keys that PrintMark maps to its own project model.
    /// </summary>
    private static readonly string[] MappedKeys =
    [
        "input-files", "metadata-files", "metadata", "variables", "resource-path", "table-of-contents", "toc", "toc-depth",
        "number-sections", "template"
    ];

    /// <summary>
    ///     Imports Pandoc defaults.
    /// </summary>
    /// <param name="root">The root map of the defaults file.</param>
    /// <param name="path">The path of the defaults file.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The project, or <see langword="null"/> when a problem makes it unusable.</returns>
    public static ProjectFile? Parse(YamlMap root, string path, List<Diagnostic> diagnostics)
    {
        var binder = new YamlBinder(diagnostics);
        var fileFolder = ProjectPaths.FolderOf(path);
        var errorsBefore = diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);

        ReportOtherKeys(root, binder);

        // Pandoc resolves relative paths against the working folder, which is the base folder of the scope (empty here)
        var inputs = root.Find("input-files") is { } inputEntry
            ? ProjectPaths.ResolveList(inputEntry.Value, "'input-files'", binder, string.Empty, fileFolder)
            : [];
        var metadataFiles = root.Find("metadata-files") is { } metadataFilesEntry
            ? ProjectPaths.ResolveList(metadataFilesEntry.Value, "'metadata-files'", binder, string.Empty, fileFolder)
            : [];
        var resourcePath = root.Find("resource-path") is { } resourceEntry
            ? ProjectPaths.ResolveList(resourceEntry.Value, "'resource-path'", binder, string.Empty, fileFolder)
            : [];

        var variables = ReadMap(root, "variables", diagnostics);
        var metadata = DocumentMetadata.Layer([variables, ReadMap(root, "metadata", diagnostics)]);
        var numberHeadings = root.Find("number-sections") is { } numbers && binder.AsBool(numbers.Value, "'number-sections'") == true;

        var parts = new List<PartSpec>();

        // A table of contents is a part of its own that comes before the body; both spellings are validated, then one part is added
        var wantsToc = false;
        foreach (var key in new[] { "table-of-contents", "toc" })
        {
            if (root.Find(key) is { } toc && binder.AsBool(toc.Value, $"'{key}'") == true)
            {
                wantsToc = true;
            }
        }

        if (wantsToc)
        {
            int? depth = root.Find("toc-depth") is { } depthEntry ? binder.AsInt(depthEntry.Value, "'toc-depth'", 1, 6) : null;
            parts.Add(new PartSpec("toc", PartKind.Toc, null, null, PartStart.Any, ProjectFile.DefaultRun, false, [], Depth: depth));
        }

        if (inputs.Count == 0)
        {
            binder.Error(root, "The defaults file has no 'input-files'.");
        }
        else
        {
            parts.Add(new PartSpec(ProjectFile.ShorthandPartId, PartKind.Content, null, null, PartStart.Any, ProjectFile.DefaultRun, false, inputs));
        }

        if (diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) > errorsBefore)
        {
            return null;
        }

        var runs = new Dictionary<string, RunSpec>(StringComparer.Ordinal)
        {
            [ProjectFile.DefaultRun] = new RunSpec(PageNumberStyle.Arabic, 1, BlankPolicy.Count)
        };

        return new ProjectFile(
            path, fileFolder, null, null, metadataFiles, metadata, [], null, resourcePath, numberHeadings, runs, null, false, parts);
    }

    /// <summary>
    ///     Reads a key that holds a metadata map.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="key">The key.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The metadata; empty when the key is absent.</returns>
    private static MetaMap ReadMap(YamlMap root, string key, List<Diagnostic> diagnostics) =>
        root.Find(key) is { } entry
            ? DocumentMetadata.FromRoot(entry.Value, diagnostics, DiagnosticSeverity.Error)
            : MetaMap.Empty;

    /// <summary>
    ///     Reports the keys that PrintMark ignores or does not know.
    /// </summary>
    /// <param name="root">The root map.</param>
    /// <param name="binder">The binder that reports.</param>
    private static void ReportOtherKeys(YamlMap root, YamlBinder binder)
    {
        foreach (var entry in root.Entries)
        {
            if (entry.Key == "template")
            {
                binder.Report(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.PandocKeyIgnored,
                    entry.Value,
                    "The Pandoc 'template' is ignored: PrintMark lays pages out with its theme.");
            }
            else if (Array.IndexOf(IgnoredKeys, entry.Key) >= 0)
            {
                binder.Report(
                    DiagnosticSeverity.Info,
                    DiagnosticCodes.PandocKeyIgnored,
                    entry.Value,
                    $"The Pandoc key '{entry.Key}' has no effect in PrintMark and is ignored.");
            }
        }

        // Everything that is neither mapped nor deliberately ignored is reported like any unknown key
        binder.CheckKeys(root, [.. MappedKeys, .. IgnoredKeys], "the Pandoc defaults file");
    }
}
