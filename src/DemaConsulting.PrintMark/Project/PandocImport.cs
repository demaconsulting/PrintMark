namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Imports a Pandoc defaults file (such as the <c>definition.yaml</c> files of the documentation build) into the
///     project model, reporting what PrintMark cannot honor.
/// </summary>
/// <remarks>
///     <para>
///         Mapping: <c>input-files</c> become one content part; <c>metadata-files</c>, <c>metadata</c>, <c>variables</c>
///         (below <c>metadata</c>), and <c>resource-path</c> map directly; <c>number-sections</c> enables heading
///         numbers; <c>table-of-contents</c> adds a <c>toc</c> part before the body (<c>toc-depth</c> sets its depth). Every
///         other key of the Pandoc defaults schema (<c>template</c>, <c>filters</c>, <c>css</c>, <c>pdf-engine</c>,
///         <c>include-in-header</c>, <c>embed-resources</c>, <c>from</c>, ...) only steers Pandoc or its templates, which the
///         theme replaces: each is an Info, <see cref="DiagnosticCodes.PandocKeyIgnored"/>, and never fails a strict build; any
///         other key is <see cref="DiagnosticCodes.UnknownKey"/>.
///     </para>
///     <para>
///         As in Pandoc, relative paths are relative to the working folder (the base folder of the scope), not to the
///         defaults file; <c>${.}</c> is the folder of the defaults file. The importer reads no input file. The host, or the
///         <c>base</c> key of the <c>x-printmark</c> key, can choose the folder of the defaults file instead (see
///         <see cref="ProjectOverrides.DefaultsFileBase"/>). The <c>anchors</c> key of <c>x-printmark</c> (<c>first</c>) makes
///         a link to an anchor that several files have go to the first of them, as in Pandoc. The remaining keys of
///         <c>x-printmark</c> are a frame, a native
///         project that the Pandoc content is merged into (see <c>PandocImport.Frame.cs</c>).
///     </para>
/// </remarks>
internal static partial class PandocImport
{
    /// <summary>
    ///     The key of the defaults file that carries the settings of PrintMark.
    /// </summary>
    private const string FrameKey = "x-printmark";

    /// <summary>
    ///     The keys of the Pandoc defaults schema that steer Pandoc only (readers, writers, filters, citations, includes,
    ///     the PDF engine, and the logging of Pandoc itself); each is reported as an Info and ignored. The list follows the
    ///     defaults file keys of the Pandoc user's guide (the section on defaults files, with the keys that it documents for
    ///     the current release, <c>pdf-engine-opts</c> and <c>syntax-highlighting</c> among them, and the older names that
    ///     earlier releases accept), so that a valid defaults file is not reported as full of unknown keys.
    /// </summary>
    private static readonly string[] IgnoredKeys =
    [
        "template", "filters", "filter", "lua-filter", "lua-filters", "embed-resources", "self-contained", "standalone",
        "pdf-engine", "pdf-engine-opt", "pdf-engine-opts", "latex-engine", "latex-engine-opt",
        "from", "to", "reader", "writer", "css", "output-file", "verbosity", "data-dir", "user-data-dir", "defaults", "shift-heading-level-by",
        "base-header-level", "track-changes", "html-math-method", "math-method", "link-images",
        "highlight-style", "no-highlight", "syntax-highlighting", "top-level-division", "columns", "dpi", "eol", "wrap", "tab-stop", "preserve-tabs", "strip-comments",
        "citeproc", "bibliography", "csl", "citation-abbreviations", "cite-method", "natbib", "biblatex",
        "include-in-header", "include-before-body", "include-after-body", "syntax-definition", "syntax-definitions", "listings",
        "extract-media", "reference-doc", "request-headers", "sandbox", "fail-if-warnings", "log-file", "trace",
        "default-image-extension", "file-scope", "indented-code-classes", "abbreviations", "section-divs",
        "identifier-prefix", "title-prefix", "number-offset", "slide-level", "incremental", "reference-links",
        "reference-location", "figure-caption-position", "table-caption-position", "html-q-tags", "email-obfuscation",
        "ascii", "toc-title", "markdown-headings", "list-tables", "list-of-figures", "list-of-tables", "lof", "lot",
        "split-level", "chunk-template", "ipynb-output", "typst-inputs", "no-check-certificate", "dump-args", "ignore-args",
        "epub-metadata", "epub-cover-image", "epub-fonts", "epub-chapter-level", "epub-subdirectory", "epub-title-page"
    ];

    /// <summary>
    ///     The keys that PrintMark maps to its own project model.
    /// </summary>
    private static readonly string[] MappedKeys =
    [
        "input-files", "input-file", "metadata-files", "metadata-file", "metadata", "variables", "resource-path",
        "table-of-contents", "toc", "toc-depth", "number-sections"
    ];

    /// <summary>
    ///     Imports Pandoc defaults.
    /// </summary>
    /// <param name="root">The root map of the defaults file.</param>
    /// <param name="path">The path of the defaults file.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <param name="defaultsFileBase">
    ///     <see langword="true"/> to resolve relative paths against the folder of the defaults file, <see langword="false"/>
    ///     for the working folder, or <see langword="null"/> to follow the <c>base</c> key of <c>x-printmark</c>.
    /// </param>
    /// <param name="loadProject">
    ///     Reads the native project file that <c>x-printmark.project</c> names (given as a path of the scope); it reports its
    ///     own problems and returns <see langword="null"/> when the file is unusable. <see langword="null"/> when the caller
    ///     cannot read files, which makes a <c>project</c> key an error.
    /// </param>
    /// <returns>The project, or <see langword="null"/> when a problem makes it unusable.</returns>
    public static ProjectFile? Parse(
        YamlMap root,
        string path,
        List<Diagnostic> diagnostics,
        bool? defaultsFileBase = null,
        Func<string, ProjectFile?>? loadProject = null)
    {
        var binder = new YamlBinder(diagnostics);
        var fileFolder = ProjectPaths.FolderOf(path);
        var errorsBefore = diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);

        ReportOtherKeys(root, binder);

        // Pandoc resolves relative paths against the working folder, which is the base folder of the scope (empty here); the
        // host or the 'base' key of the frame may choose the folder of the defaults file instead
        var frameMap = root.Find(FrameKey) is { } frameEntry ? binder.AsMap(frameEntry.Value, $"'{FrameKey}'") : null;
        var useDefaultsFolder = defaultsFileBase ?? ReadBase(frameMap, binder);
        var anchorsFirst = ReadAnchors(frameMap, binder);
        var baseFolder = useDefaultsFolder ? fileFolder : string.Empty;

        // The singular spellings (input-file, metadata-file) are one entry of the same list
        List<string> ResolveKeys(params string[] keys)
        {
            var resolved = new List<string>();
            foreach (var key in keys)
            {
                if (root.Find(key) is { } entry)
                {
                    resolved.AddRange(ProjectPaths.ResolveList(entry.Value, $"'{key}'", binder, baseFolder, fileFolder));
                }
            }

            return resolved;
        }

        var inputs = ResolveKeys("input-files", "input-file");
        var metadataFiles = ResolveKeys("metadata-files", "metadata-file");
        var resourcePath = ResolveKeys("resource-path");

        var variables = ReadMap(root, "variables", diagnostics);
        var metadata = DocumentMetadata.Layer([variables, ReadMap(root, "metadata", diagnostics)]);
        var numberHeadings = root.Find("number-sections") is { } numbers && binder.AsBool(numbers.Value, "'number-sections'") == true;

        // A table of contents is a part of its own that comes before the body; both spellings are validated, then one part is added
        var wantsToc = false;
        foreach (var key in new[] { "table-of-contents", "toc" })
        {
            if (root.Find(key) is { } toc && binder.AsBool(toc.Value, $"'{key}'") == true)
            {
                wantsToc = true;
            }
        }

        int? tocDepth = wantsToc && root.Find("toc-depth") is { } depthEntry ? binder.AsInt(depthEntry.Value, "'toc-depth'", 1, 6) : null;
        var hintFolder = !useDefaultsFolder && fileFolder.Length > 0 ? fileFolder : null;

        if (frameMap is not null && IsFrame(frameMap))
        {
            var pandoc = new PandocInputs(inputs, metadataFiles, resourcePath, metadata, numberHeadings, wantsToc, tocDepth);
            var frame = ReadFrame(frameMap, path, fileFolder, baseFolder, diagnostics, binder, loadProject);
            return frame is null || diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) > errorsBefore
                ? null
                : Merge(frame, pandoc, hintFolder, binder, frameMap, anchorsFirst);
        }

        var parts = new List<PartSpec>();
        if (wantsToc)
        {
            parts.Add(new PartSpec("toc", PartKind.Toc, null, null, PartStart.Any, ProjectFile.DefaultRun, false, [], Depth: tocDepth));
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
            path, fileFolder, null, null, metadataFiles, metadata, [], null, resourcePath, numberHeadings, runs, null, false, parts)
        {
            MetadataLine = (root.Find("metadata") ?? root.Find("variables"))?.Line,
            LinkRootFolder = baseFolder,
            PandocInputFiles = inputs,
            PandocHintFolder = hintFolder,
            AnchorsFirst = anchorsFirst
        };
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
        foreach (var entry in root.Entries.Where(entry => Array.IndexOf(IgnoredKeys, entry.Key) >= 0))
        {
            // Always an Info, also for 'template': what only means something to Pandoc or its templates is replaced by the
            // theme, so a definition written for Pandoc builds strictly without being edited
            binder.Report(
                DiagnosticSeverity.Info,
                DiagnosticCodes.PandocKeyIgnored,
                entry.Value,
                entry.Key == "template"
                    ? "The Pandoc key 'template' has no effect in PrintMark and is ignored: the theme lays pages out."
                    : $"The Pandoc key '{entry.Key}' has no effect in PrintMark and is ignored.");
        }

        // Everything that is neither mapped nor deliberately ignored is reported like any unknown key
        binder.CheckKeys(root, [.. MappedKeys, .. IgnoredKeys], "the Pandoc defaults file");
    }
}
