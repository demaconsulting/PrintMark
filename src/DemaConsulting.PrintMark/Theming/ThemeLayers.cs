using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     Reads theme files and layers them: the first half of building a theme, which works on YAML trees before any
///     value is typed.
/// </summary>
/// <remarks>
///     <para>
///         <b>Layering</b> is a deep merge of trees: maps merge by key, scalars and lists replace, and the keyword
///         <c>none</c> replaces whatever the lower layer has. Typing happens once, after all layers are merged
///         (<see cref="ThemeBinder"/>), so a layer can change one key of a deeply nested value without restating the rest.
///     </para>
///     <para>
///         <b>Precedence</b>, lowest to highest: the built-in <c>default</c> theme; the project theme files in order
///         (each with its <c>extends</c> chain first); the command-line <c>--theme</c> files in order and then the theme
///         sources that the caller supplied as text (<see cref="FromSource"/>), in order; the
///         <c>overrides</c> of the project; the command-line scalar options. Callers pass the layers in this order to
///         <see cref="Layer"/>. A plain compilation of sources has no project, so its layers are the built-in theme, the
///         theme sources, and the scalar options.
///     </para>
///     <para>
///         The <c>constants</c> of a theme are layered like every other key of the tree: constants of a higher layer
///         (including the <c>overrides</c> of the project) win by name over those of a lower layer, and no layer
///         is read from the document metadata.
///     </para>
///     <para>
///         <b>Files.</b> A theme file is read through the file scope; <c>extends</c> is the name <c>default</c> or a
///         path relative to the file that names it, and a cycle or a chain deeper than <see cref="MaxExtendsDepth"/> is
///         <see cref="DiagnosticCodes.ThemeCycle"/>. The font paths of a theme are resolved while the file is read: the
///         folder of the theme file first, then the resource path of the project, so that a merged tree holds paths the
///         scope can open whichever file named them.
///     </para>
/// </remarks>
internal static class ThemeLayers
{
    /// <summary>
    ///     The longest chain of <c>extends</c> that is followed.
    /// </summary>
    public const int MaxExtendsDepth = 8;

    /// <summary>
    ///     The name used as the source of the layer of command-line options.
    /// </summary>
    public const string CommandLineSource = "command line";

    /// <summary>
    ///     The keys of a font family that name a font file.
    /// </summary>
    private static readonly string[] FaceKeys = [.. ThemeKeys.Fonts.Keys];

    /// <summary>
    ///     Reads the built-in theme as a tree.
    /// </summary>
    /// <returns>The tree of the built-in <c>default</c> theme.</returns>
    public static YamlMap BuiltIn()
    {
        var diagnostics = new List<Diagnostic>();
        var root = YamlReader.Read(BuiltInThemeYaml.Text, "built-in theme", diagnostics) as YamlMap;
        return root ?? throw new InvalidOperationException("The built-in theme is not valid: " + string.Join("; ", diagnostics.Select(d => d.Message)));
    }

    /// <summary>
    ///     Reads a theme file and its <c>extends</c> chain into one tree.
    /// </summary>
    /// <param name="scope">The file scope through which every file is read.</param>
    /// <param name="path">The path of the theme file.</param>
    /// <param name="resourcePaths">The resource folders of the project, searched for fonts after the folder of the file.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="files">Receives the path of every theme file that was read, the files of the <c>extends</c> chain included, or <see langword="null"/> to record none.</param>
    /// <param name="reads">Receives the identity of every theme file that was read, or <see langword="null"/> to record none.</param>
    /// <returns>The tree, or <see langword="null"/> when a problem makes the file unusable.</returns>
    public static YamlMap? LoadFile(Scope scope, string path, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics, ICollection<string>? files = null, FileReadLog? reads = null) =>
        Load(scope, path, resourcePaths, diagnostics, [], null, null, files, reads);

    /// <summary>
    ///     Reads a theme from text (for tests and callers that hold the text); <c>extends</c> may name only
    ///     <c>default</c> here, because there is no file to resolve another name against.
    /// </summary>
    /// <param name="text">The theme text.</param>
    /// <param name="name">The name for diagnostics.</param>
    /// <param name="diagnostics">Receives problems; an <c>extends</c> other than <c>default</c> is a PM0012 error.</param>
    /// <returns>The tree, or <see langword="null"/> when a problem makes the text unusable.</returns>
    public static YamlMap? FromText(string text, string name, List<Diagnostic> diagnostics)
    {
        var root = YamlReader.Read(text, name, diagnostics);
        if (root is not YamlMap map || !CheckHeader(map, name, diagnostics))
        {
            return ReportNotMap(root, name, diagnostics);
        }

        if (map.Find("extends") is { } extends && extends.Value is not YamlScalar { Value: BuiltInThemeYaml.Name })
        {
            diagnostics.Add(Problem(
                DiagnosticCodes.ProjectFileProblem,
                $"A theme read from text can extend only '{BuiltInThemeYaml.Name}'; use a theme file to extend another theme.",
                name,
                extends.Line));
            return null;
        }

        return StripHeader(map);
    }

    /// <summary>
    ///     Reads a theme that the caller supplied as text and resolves the font and image files it names like a theme file
    ///     that lies in the base folder of the source: <see cref="FromText"/> first, then the resource paths through the
    ///     scope. Text that holds nothing (empty, white space, or only comments) is a PM0012 error, where a theme
    ///     file that holds nothing is silently ignored.
    /// </summary>
    /// <param name="source">The theme source. Must not be null.</param>
    /// <param name="scope">
    ///     The file scope the resources are looked for through, or <see langword="null"/> for none, in which case the
    ///     paths stay as written and the later stages report the files that cannot be read.
    /// </param>
    /// <param name="resourcePaths">The resource folders of the project, searched after the base folder of the source.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="hostAssets">
    ///     Receives the references that the files of a host theme (<see cref="ThemeSource.FromHostFile"/>) name, or
    ///     <see langword="null"/> when no source is a host theme.
    /// </param>
    /// <param name="files">Receives the path of every file of a host theme that was read, the files of the <c>extends</c> chain included, or <see langword="null"/> to record none.</param>
    /// <param name="reads">Receives the identity of every file of a host theme that was read and of the file that each source was read from (<see cref="ThemeSource.FromFile"/>), or <see langword="null"/> to record none.</param>
    /// <returns>The tree, or <see langword="null"/> when a problem makes the text unusable.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> or <paramref name="resourcePaths"/> is null.</exception>
    public static YamlMap? FromSource(ThemeSource source, IResourceResolver? scope, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics, ThemeAssets? hostAssets = null, ICollection<string>? files = null, FileReadLog? reads = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(resourcePaths);

        // The file that the factory read the text from is one that an output must not replace, whichever way the source is used
        FileReadLog.Note(reads, source.Origin);

        // What reading the bytes of the source found out about them (a source made by a factory)
        diagnostics.AddRange(source.ReadFindings);

        // A theme the invoker chose is read through the host scope with its own chain and its own assets; the resource
        // folders of the project and the content resolver are not consulted for it
        if (source.HostScope is { } host)
        {
            return FromHostSource(source, host, resourcePaths, diagnostics, hostAssets ?? new ThemeAssets(), files, reads);
        }

        var before = diagnostics.Count;
        var tree = FromText(source.Text, source.Name, diagnostics);
        if (tree is null)
        {
            if (diagnostics.Count == before)
            {
                diagnostics.Add(Problem(
                    DiagnosticCodes.ProjectFileProblem,
                    $"The theme '{source.Name}' is empty; a theme starts with 'printmark-theme: 1'.",
                    source.Name));
            }

            return null;
        }

        // A theme that carries its own resolver reads its fonts, images, and templates through it
        var resolver = source.Resources ?? scope;
        return resolver is null ? tree : ResolveResources(tree, resolver, source.BaseFolder, resourcePaths);
    }

    /// <summary>
    ///     Reads the theme sources of a list, in order, as the layers of a theme.
    /// </summary>
    /// <param name="sources">The theme sources. Must not be null.</param>
    /// <param name="scope">The file scope the resources are looked for through, or <see langword="null"/> for none.</param>
    /// <param name="resourcePaths">The resource folders of the project.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="hostAssets">
    ///     Receives the references that host theme files name (see <see cref="ThemeAssets"/>), or <see langword="null"/> when
    ///     no source made by <see cref="ThemeSource.FromHostFile"/> is among the sources.
    /// </param>
    /// <param name="files">Receives the path of every file of a host theme that was read, the files of the <c>extends</c> chain included, or <see langword="null"/> to record none.</param>
    /// <param name="reads">Receives the identity of every file of a host theme that was read and of the file that each source was read from (<see cref="ThemeSource.FromFile"/>), or <see langword="null"/> to record none.</param>
    /// <returns>One entry per source, in order; the entry of a source that is unusable is <see langword="null"/>.</returns>
    public static List<YamlMap?> FromSources(IReadOnlyList<ThemeSource> sources, IResourceResolver? scope, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics, ThemeAssets? hostAssets = null, ICollection<string>? files = null, FileReadLog? reads = null)
    {
        ArgumentNullException.ThrowIfNull(sources);

        return [.. sources.Select(source => FromSource(source, scope, resourcePaths, diagnostics, hostAssets, files, reads))];
    }

    /// <summary>
    ///     Reads a theme source made by <see cref="ThemeSource.FromHostFile"/>: the text that was read from the host, and
    ///     the themes it extends read through the host scope, with the assets of every file confined to its own folder.
    /// </summary>
    /// <param name="source">The theme source.</param>
    /// <param name="host">The host scope.</param>
    /// <param name="resourcePaths">The resource folders of the project; a host theme does not use them.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="assets">Receives the references that the files of the chain name.</param>
    /// <param name="files">Receives the path of every file of the chain that was read, or <see langword="null"/> to record none.</param>
    /// <param name="reads">Receives the identity of every file of the chain that was read, or <see langword="null"/> to record none.</param>
    /// <returns>The tree, or <see langword="null"/> when a problem makes the theme unusable.</returns>
    private static YamlMap? FromHostSource(ThemeSource source, Scope host, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics, ThemeAssets assets, ICollection<string>? files, FileReadLog? reads)
    {
        if (source.HostProblems.Count > 0)
        {
            files?.Add(source.Name);
            diagnostics.AddRange(source.HostProblems);
            return null;
        }

        return Load(host, source.Name, resourcePaths, diagnostics, [], assets, source.Text, files, reads);
    }

    /// <summary>
    ///     Merges layers from lowest to highest.
    /// </summary>
    /// <param name="layers">The layers; null layers are skipped.</param>
    /// <returns>The merged tree.</returns>
    public static YamlMap Layer(IEnumerable<YamlMap?> layers)
    {
        YamlNode result = new YamlMap("empty", 1, 1, []);
        foreach (var layer in layers.Where(layer => layer is not null))
        {
            result = Merge(result, layer!);
        }

        return (YamlMap)result;
    }

    /// <summary>
    ///     Deep-merges two nodes.
    /// </summary>
    /// <param name="lower">The lower layer.</param>
    /// <param name="higher">The higher layer.</param>
    /// <returns>Maps merge by key; any other higher node (a scalar, a list, or <c>none</c>) replaces the lower one.</returns>
    public static YamlNode Merge(YamlNode lower, YamlNode higher) => Merge(lower, higher, []);

    /// <summary>
    ///     Deep-merges two page templates (the maps below <c>page-templates</c>), for example a template over the template
    ///     that it inherits from, so that their <c>layers</c> lists merge by id as they do in the layers of a theme.
    /// </summary>
    /// <param name="lower">The lower template.</param>
    /// <param name="higher">The higher template.</param>
    /// <returns>The merged template.</returns>
    public static YamlNode MergeTemplate(YamlNode lower, YamlNode higher) => Merge(lower, higher, ["page-templates", string.Empty]);

    /// <summary>
    ///     Deep-merges two nodes, knowing where in the tree they are, so that only the <c>layers</c> list of a page
    ///     template merges by id and a list with that name anywhere else (for example a constant) is replaced.
    /// </summary>
    /// <param name="lower">The lower layer.</param>
    /// <param name="higher">The higher layer.</param>
    /// <param name="path">The keys from the root of the tree to the nodes.</param>
    /// <returns>The merged node.</returns>
    private static YamlNode Merge(YamlNode lower, YamlNode higher, IReadOnlyList<string> path)
    {
        if (lower is not YamlMap low || higher is not YamlMap high)
        {
            return higher;
        }

        var entries = new List<YamlEntry>(low.Entries);

        // A style states its weight as 'bold' or as 'weight': one setting in two spellings. A higher layer that states one
        // of them replaces what the lower layer said with the other, so that layering never makes a contradiction that
        // no file wrote (a file that states both is checked by the binder)
        if (StatesWeight(path))
        {
            if (high.Find("bold") is not null && high.Find("weight") is null)
            {
                entries.RemoveAll(existing => existing.Key == "weight");
            }
            else if (high.Find("weight") is not null && high.Find("bold") is null)
            {
                entries.RemoveAll(existing => existing.Key == "bold");
            }
        }

        foreach (var entry in high.Entries)
        {
            var index = entries.FindIndex(existing => string.Equals(existing.Key, entry.Key, StringComparison.Ordinal));
            if (index < 0)
            {
                entries.Add(entry);
            }
            else
            {
                var isTemplateLayers = entry.Key == "layers" && path is ["page-templates", _];
                var value = isTemplateLayers && entries[index].Value is YamlSequence lowerLayers && entry.Value is YamlSequence higherLayers
                    ? MergeLayers(lowerLayers, higherLayers)
                    : Merge(entries[index].Value, entry.Value, [.. path, entry.Key]);
                entries[index] = entry with { Value = value };
            }
        }

        return new YamlMap(high.Source, high.Line, high.Column, entries);
    }

    /// <summary>
    ///     Determines whether the maps at a place of the tree can be styles, whose <c>bold</c> and <c>weight</c> keys are one
    ///     setting. The names under <c>constants</c> and <c>palette</c> are the author's, and the <c>fonts</c> maps use
    ///     <c>bold</c> for a face file.
    /// </summary>
    /// <param name="path">The keys from the root of the tree to the maps.</param>
    /// <returns><see langword="false"/> below <c>constants</c>, <c>palette</c>, and <c>fonts</c>.</returns>
    private static bool StatesWeight(IReadOnlyList<string> path) =>
        path.Count == 0 || path[0] is not ("constants" or "palette" or "fonts");

    /// <summary>
    ///     Merges two lists of layers by <c>id</c>: a layer of the higher list with the id of a lower layer is merged
    ///     over it (so <c>{id: x, enabled: false}</c> switches it off); every other layer is appended.
    /// </summary>
    /// <param name="lower">The layers of the lower theme.</param>
    /// <param name="higher">The layers of the higher theme.</param>
    /// <returns>The merged list, in the order of the lower list followed by the new layers.</returns>
    private static YamlSequence MergeLayers(YamlSequence lower, YamlSequence higher)
    {
        var items = new List<YamlNode>(lower.Items);
        foreach (var item in higher.Items)
        {
            var id = IdOf(item);
            var index = id is null ? -1 : items.FindIndex(existing => string.Equals(IdOf(existing), id, StringComparison.Ordinal));
            if (index < 0)
            {
                items.Add(item);
            }
            else
            {
                items[index] = Merge(items[index], item);
            }
        }

        return new YamlSequence(higher.Source, higher.Line, higher.Column, items);
    }

    /// <summary>
    ///     Reads the <c>id</c> of a layer of a page template.
    /// </summary>
    /// <param name="node">The layer node.</param>
    /// <returns>The id, or <see langword="null"/> when the node is not a map or has no text id.</returns>
    private static string? IdOf(YamlNode node) =>
        node is YamlMap map && map.Find("id")?.Value is YamlScalar scalar ? scalar.Value : null;

    /// <summary>
    ///     Builds the layer for the command-line scalar options, which count only when given.
    /// </summary>
    /// <param name="pageSize">The paper size, or null.</param>
    /// <param name="justify">Whether to justify, or null.</param>
    /// <param name="numberHeadings">Whether to number headings, or null.</param>
    /// <returns>The layer, or <see langword="null"/> when no option was given.</returns>
    public static YamlMap? CommandLine(PageSize? pageSize, bool? justify, bool? numberHeadings)
    {
        var entries = new List<YamlEntry>();
        if (pageSize is { } size)
        {
            var name = size == PageSize.A4 ? "a4" : "letter";
            entries.Add(Entry("page-templates", Map(Entry("default", Map(Entry("size", Scalar(name)))))));
        }

        if (justify is { } justified)
        {
            entries.Add(Entry("typography", Map(Entry("justify", Scalar(justified ? "true" : "false")))));
        }

        if (numberHeadings is { } numbered)
        {
            entries.Add(Entry("heading-numbers", Map(Entry("enabled", Scalar(numbered ? "true" : "false")))));
        }

        return entries.Count == 0 ? null : new YamlMap(CommandLineSource, 1, 1, entries);
    }

    /// <summary>
    ///     Builds a layer that switches heading numbering on (the project key <c>heading-numbers</c>).
    /// </summary>
    /// <param name="source">The file the setting came from.</param>
    /// <param name="depth">The depth limit, or null.</param>
    /// <returns>The layer.</returns>
    public static YamlMap HeadingNumbers(string source, int? depth)
    {
        var entries = new List<YamlEntry> { Entry("enabled", Scalar("true", source)) };
        if (depth is { } limit)
        {
            entries.Add(Entry("depth", Scalar(limit.ToString(System.Globalization.CultureInfo.InvariantCulture), source)));
        }

        return new YamlMap(source, 1, 1, [Entry("heading-numbers", new YamlMap(source, 1, 1, entries))]);
    }

    /// <summary>
    ///     Reads one theme file and, first, the theme that it extends.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path of the file.</param>
    /// <param name="resourcePaths">The resource folders of the project.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="chain">The full paths of the files that extend this one, to find a cycle.</param>
    /// <param name="hostAssets">
    ///     Registers the references that the files name when the file is a host theme (read through the host scope, with its
    ///     assets confined to its own folder), or <see langword="null"/> for a theme file of the content.
    /// </param>
    /// <param name="knownText">The text of the file when it was read already, or <see langword="null"/> to read it.</param>
    /// <param name="files">Receives the path of every file of the chain, this one first, or <see langword="null"/> to record none; a file is recorded when its path is known to be valid, whether or not it can be read, because a path that cannot be read now is still a file that the output must not replace.</param>
    /// <param name="reads">Receives the identity of every file of the chain that was read, or <see langword="null"/> to record none.</param>
    /// <returns>The tree with the extended theme merged below it, or <see langword="null"/> after a problem.</returns>
    private static YamlMap? Load(Scope scope, string path, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics, List<string> chain, ThemeAssets? hostAssets = null, string? knownText = null, ICollection<string>? files = null, FileReadLog? reads = null)
    {
        var name = FsPath.ToForwardSlashes(path);
        string full;
        try
        {
            full = scope.Resolve(path);
        }
        catch (PathException ex)
        {
            diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"The theme file '{path}' is not a valid path: {ex.Message}", name));
            return null;
        }

        files?.Add(path);
        if (chain.Contains(full, StringComparer.OrdinalIgnoreCase) || chain.Count >= MaxExtendsDepth)
        {
            diagnostics.Add(Problem(
                DiagnosticCodes.ThemeCycle,
                chain.Count >= MaxExtendsDepth
                    ? $"The theme '{name}' extends more than {MaxExtendsDepth} themes deep."
                    : $"The theme '{name}' extends itself: {string.Join(" -> ", chain.Select(FsPath.ToForwardSlashes))} -> {name}.",
                name));
            return null;
        }

        string text;
        if (knownText is not null)
        {
            // The text was read when the theme source was made (from the host), so the read is recorded here
            FileReadLog.Note(reads, scope, path);
            text = knownText;
        }
        else if (!TryRead(scope, path, name, diagnostics, out text, reads))
        {
            return null;
        }

        var root = YamlReader.Read(text, name, diagnostics);
        if (root is not YamlMap map || !CheckHeader(map, name, diagnostics))
        {
            return ReportNotMap(root, name, diagnostics);
        }

        var folder = ProjectPaths.FolderOf(path);
        YamlMap? parent = null;
        if (map.Find("extends") is { } extends)
        {
            if (extends.Value is not YamlScalar { Value: var target })
            {
                diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, "'extends' must be 'default' or the path of a theme file.", name, extends.Line));
                return null;
            }

            if (string.Equals(target, BuiltInThemeYaml.Name, StringComparison.Ordinal))
            {
                parent = BuiltIn();
            }
            else if (!ProjectPaths.TryResolve(target, folder, folder, out var resolved, out var problem))
            {
                diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, problem, name, extends.Line));
                return null;
            }
            else
            {
                parent = Load(scope, resolved, resourcePaths, diagnostics, [.. chain, full], hostAssets, null, files, reads);
                if (parent is null)
                {
                    return null;
                }
            }
        }

        // A host theme names its assets relative to its own folder and reads them only from there
        var own = hostAssets is null
            ? ResolveResources(StripHeader(map), scope, folder, resourcePaths)
            : ResolveHostResources(StripHeader(map), scope, folder, hostAssets);
        return parent is null ? own : (YamlMap)Merge(parent, own);
    }

    /// <summary>
    ///     Rewrites the font and image paths of a host theme file to references that the host assets read from the folder of
    ///     the file (see <see cref="ThemeAssets"/>): the folder and the text joined as written, never searched along the
    ///     resource path of the project.
    /// </summary>
    /// <param name="tree">The theme tree. Must not be null.</param>
    /// <param name="host">The host scope.</param>
    /// <param name="folder">The folder of the theme file, as a path of the host scope.</param>
    /// <param name="assets">Registers every reference.</param>
    /// <returns>A new tree; the one that was passed in is not changed.</returns>
    private static YamlMap ResolveHostResources(YamlMap tree, Scope host, string folder, ThemeAssets assets)
    {
        string Reference(string text) => assets.Add(host, folder, text, HasField(text));
        return ResolveImages(ResolveFonts(tree, Reference), Reference, Reference);
    }

    /// <summary>
    ///     Rewrites the font and image paths of a theme tree to paths the scope can open, so that a merged tree holds the
    ///     right file whichever file named it: the folder of the file that holds the tree first, then the resource path of
    ///     the project. Theme files get this when they are read, and the <c>overrides</c> of a project get it from the
    ///     project loader with the folder of the project file, so one rule covers every tree that names a resource.
    /// </summary>
    /// <param name="tree">The theme tree. Must not be null.</param>
    /// <param name="scope">The file scope through which files are tested. Must not be null.</param>
    /// <param name="folder">The folder of the file that holds the tree, as a path of the scope (empty for the base folder).</param>
    /// <param name="resourcePaths">The resource folders searched after <paramref name="folder"/>. Must not be null.</param>
    /// <returns>A new tree; the one that was passed in is not changed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument other than <paramref name="folder"/> is null.</exception>
    public static YamlMap ResolveResources(YamlMap tree, IResourceResolver scope, string folder, IReadOnlyList<string> resourcePaths)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(resourcePaths);

        return ResolveImages(
            ResolveFonts(tree, text => FindFont(scope, folder, resourcePaths, text)),
            text => FindFont(scope, folder, resourcePaths, text),
            text => FindTemplate(scope, folder, resourcePaths, text));
    }

    /// <summary>
    ///     Rewrites the literal image paths of the layers and backgrounds of the page templates to paths that exist
    ///     (the folder of the theme file first, then the resource path), so that the origin of an image survives merging.
    ///     A path with a field (<c>{part.hero}</c>) cannot be tested before the pages are laid out, so it is anchored to
    ///     the folder that holds its static folder part (the folder of the theme file first, then the resource path); see
    ///     <see cref="FindTemplate"/>.
    /// </summary>
    /// <param name="map">The theme tree.</param>
    /// <param name="literal">Finds the path of an image that has no field.</param>
    /// <param name="template">Anchors the path of an image that has a field.</param>
    /// <returns>The tree with the image paths rewritten.</returns>
    private static YamlMap ResolveImages(YamlMap map, Func<string, string> literal, Func<string, string> template)
    {
        if (map.Find("page-templates") is not { Value: YamlMap templates } entry)
        {
            return map;
        }

        YamlNode Source(YamlNode node)
        {
            if (node is not YamlScalar scalar)
            {
                return node;
            }

            var resolved = HasField(scalar.Value) ? template(scalar.Value) : literal(scalar.Value);
            return new YamlScalar(scalar.Source, scalar.Line, scalar.Column, resolved, scalar.IsPlain);
        }

        YamlMap Layer(YamlMap layer) =>
            new(layer.Source, layer.Line, layer.Column, [.. layer.Entries.Select(e => e.Key == "src" ? e with { Value = Source(e.Value) } : e)]);

        YamlMap Background(YamlMap background) =>
            new(background.Source, background.Line, background.Column, [.. background.Entries.Select(e => e.Key == "image" ? e with { Value = Source(e.Value) } : e)]);

        var rewritten = templates.Entries.Select(template =>
        {
            if (template.Value is not YamlMap templateMap)
            {
                return template;
            }

            var entries = templateMap.Entries.Select(e => e.Key switch
            {
                "layers" when e.Value is YamlSequence sequence =>
                    e with { Value = new YamlSequence(sequence.Source, sequence.Line, sequence.Column, [.. sequence.Items.Select(item => item is YamlMap layer ? Layer(layer) : item)]) },
                "background" when e.Value is YamlMap background => e with { Value = Background(background) },
                _ => e
            }).ToList();
            return template with { Value = new YamlMap(templateMap.Source, templateMap.Line, templateMap.Column, entries) };
        }).ToList();
        return new YamlMap(
            map.Source,
            map.Line,
            map.Column,
            [.. map.Entries.Select(e => e.Key == "page-templates" ? entry with { Value = new YamlMap(templates.Source, templates.Line, templates.Column, rewritten) } : e)]);
    }

    /// <summary>
    ///     Checks the <c>printmark-theme: 1</c> header of a theme file.
    /// </summary>
    /// <param name="map">The root map.</param>
    /// <param name="name">The name for diagnostics.</param>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <returns><see langword="true"/> when the header is right.</returns>
    private static bool CheckHeader(YamlMap map, string name, List<Diagnostic> diagnostics)
    {
        var version = map.Find("printmark-theme");
        if (version?.Value is YamlScalar { Value: "1" })
        {
            return true;
        }

        diagnostics.Add(Problem(
            DiagnosticCodes.ProjectFileProblem,
            "A theme file starts with 'printmark-theme: 1'; this version of PrintMark reads that format only.",
            name,
            version?.Line ?? map.Line));
        return false;
    }

    /// <summary>
    ///     Reports a theme file whose root is not a map; nothing is reported when the root is missing (the reader already did).
    /// </summary>
    /// <param name="root">The root node, or <see langword="null"/>.</param>
    /// <param name="name">The name for diagnostics.</param>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <returns>Always <see langword="null"/>, so that a caller can return it.</returns>
    private static YamlMap? ReportNotMap(YamlNode? root, string name, List<Diagnostic> diagnostics)
    {
        if (root is not null && root is not YamlMap)
        {
            diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"A theme file must be a map of keys, not {root.KindName}.", name, root.Line));
        }

        return null;
    }

    /// <summary>
    ///     Removes the keys that describe a theme file and are not theme settings (the header, <c>extends</c>, and <c>name</c>).
    /// </summary>
    /// <param name="map">The root map.</param>
    /// <returns>The map without those keys.</returns>
    private static YamlMap StripHeader(YamlMap map) =>
        new(map.Source, map.Line, map.Column, [.. map.Entries.Where(entry => entry.Key is not ("printmark-theme" or "extends" or "name"))]);

    /// <summary>
    ///     Rewrites the face paths of <c>fonts</c> to paths that exist, so that the origin of a font survives merging.
    /// </summary>
    /// <param name="map">The theme tree.</param>
    /// <param name="font">Finds the path of a face file.</param>
    /// <returns>The tree with the font paths rewritten.</returns>
    private static YamlMap ResolveFonts(YamlMap map, Func<string, string> font)
    {
        if (map.Find("fonts") is not { Value: YamlMap fonts } fontsEntry)
        {
            return map;
        }

        var families = new List<YamlEntry>();
        foreach (var family in fonts.Entries)
        {
            if (family.Value is not YamlMap faces)
            {
                families.Add(family);
                continue;
            }

            var resolved = faces.Entries
                .Select(face => face.Value is YamlScalar scalar && FaceKeys.Contains(face.Key)
                    ? face with { Value = new YamlScalar(scalar.Source, scalar.Line, scalar.Column, font(scalar.Value), scalar.IsPlain) }
                    : face)
                .ToList();
            families.Add(family with { Value = new YamlMap(faces.Source, faces.Line, faces.Column, resolved) });
        }

        var rewritten = new YamlMap(fonts.Source, fonts.Line, fonts.Column, families);
        return new YamlMap(
            map.Source,
            map.Line,
            map.Column,
            [.. map.Entries.Select(entry => entry.Key == "fonts" ? fontsEntry with { Value = rewritten } : entry)]);
    }

    /// <summary>
    ///     Finds the path of a font or an image that has no field: the first folder (the folder of the file, then the
    ///     resource folders) in which the file exists.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="folder">The folder of the file that names the resource.</param>
    /// <param name="resourcePaths">The resource folders.</param>
    /// <param name="text">The path as written.</param>
    /// <returns>
    ///     The path of the file where it exists; else the path against the first folder where the text is a valid path, so
    ///     that a later problem names a path that includes the origin; else the text.
    /// </returns>
    private static string FindFont(IResourceResolver scope, string folder, IReadOnlyList<string> resourcePaths, string text)
    {
        var first = string.Empty;
        foreach (var baseFolder in new[] { folder }.Concat(resourcePaths))
        {
            if (!ProjectPaths.TryResolve(text, baseFolder, folder, out var candidate, out _))
            {
                continue;
            }

            first = first.Length == 0 ? candidate : first;
            if (Exists(scope, candidate))
            {
                return candidate;
            }
        }

        return first.Length == 0 ? text : first;
    }

    /// <summary>
    ///     Tests whether an image path has a field (such as <c>{part.hero}</c>), which is known only when pages are laid
    ///     out. The text <c>${.}</c> (the folder of the file) is not a field.
    /// </summary>
    /// <param name="text">The path as written.</param>
    /// <returns><see langword="true"/> when the path has a field.</returns>
    private static bool HasField(string text) =>
        text.Replace("${.}", string.Empty, StringComparison.Ordinal).Contains('{', StringComparison.Ordinal);

    /// <summary>
    ///     Anchors an image path with a field to the folder that its static folder part names: the file that the field
    ///     chooses is only known when pages are laid out, but the folder of a theme-local image is known now. The first
    ///     folder (the folder of the theme file, then the resource folders) that holds the static folder part wins, so a
    ///     nested theme finds its own images and not those of another theme with the same relative path; a path with no
    ///     static folder part, or that no folder holds, is anchored to the folder of the theme file.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="folder">The folder of the theme file that names the image.</param>
    /// <param name="resourcePaths">The resource folders.</param>
    /// <param name="text">The path as written, with a field.</param>
    /// <returns>The path with the folder in front, still holding the field; the text when it is not a valid path.</returns>
    private static string FindTemplate(IResourceResolver scope, string folder, IReadOnlyList<string> resourcePaths, string text)
    {
        var open = text.IndexOf('{', StringComparison.Ordinal);
        var slash = text[..open].LastIndexOfAny(['/', '\\']);
        var directory = slash > 0 ? text[..slash] : string.Empty;
        var first = string.Empty;
        foreach (var baseFolder in new[] { folder }.Concat(resourcePaths))
        {
            if (!ProjectPaths.TryResolve(text, baseFolder, folder, out var candidate, out _))
            {
                continue;
            }

            first = first.Length == 0 ? candidate : first;
            if (directory.Length > 0
                && ProjectPaths.TryResolve(directory, baseFolder, folder, out var staticFolder, out _)
                && FolderExists(scope, staticFolder))
            {
                return candidate;
            }
        }

        return first.Length == 0 ? text : first;
    }

    /// <summary>
    ///     Tests whether a file exists, treating a refusal or a malformed path as "no".
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> when the scope allows the question and the file exists.</returns>
    private static bool Exists(IResourceResolver scope, string path)
    {
        try
        {
            if (scope is Scope fileScope)
            {
                return fileScope.TryFileExists(path, out var exists, out _) && exists;
            }

            // Any other resolver is asked to open the file: a miss and a refusal are both "no"
            if (!scope.TryOpen(path, ContentLocation.Root, out var resource, out _))
            {
                return false;
            }

            resource.Dispose();
            return true;
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Tests whether a folder exists, treating a refusal or a malformed path as "no". A resolver that is not a scope has
    ///     no folders to ask about, so the answer is "no" and the caller keeps the folder of the theme file.
    /// </summary>
    /// <param name="scope">The resolver.</param>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> when the scope allows the question and the folder exists.</returns>
    private static bool FolderExists(IResourceResolver scope, string path)
    {
        try
        {
            return scope is Scope fileScope && fileScope.TryFolderExists(path, out var exists, out _) && exists;
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Reads a theme file through the scope, reporting a file that cannot be read.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path as written.</param>
    /// <param name="name">The name for diagnostics.</param>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <param name="text">Receives the text.</param>
    /// <param name="reads">Receives the identity of the file when it is read, or <see langword="null"/> to record none.</param>
    /// <param name="findings">Receives what the bytes of the file turned out to be (not clean UTF-8 text, or converted), or <see langword="null"/> to put it in <paramref name="diagnostics"/>.</param>
    /// <returns><see langword="true"/> when the file was read.</returns>
    internal static bool TryRead(Scope scope, string path, string name, List<Diagnostic> diagnostics, out string text, FileReadLog? reads = null, List<Diagnostic>? findings = null)
    {
        text = string.Empty;
        try
        {
            if (!scope.TryFileExists(path, out var exists, out var decision))
            {
                diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"Theme file '{path}' cannot be read: {decision.Message}", name));
                return false;
            }

            if (!exists)
            {
                diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"Theme file '{path}' was not found.", name));
                return false;
            }

            // The file is about to be read, so it is one that an output must not replace
            FileReadLog.Note(reads, scope, path);
            if (scope.TryReadAllBytes(path, out var bytes, out decision))
            {
                var decoded = TextDecoder.Decode(bytes);
                if (decoded.ToDiagnostic($"Theme file '{path}'", name) is { } finding)
                {
                    (findings ?? diagnostics).Add(finding);
                }

                text = decoded.Text;
                return true;
            }

            diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"Theme file '{path}' cannot be read: {decision.Message}", name));
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"Theme file '{path}' cannot be read: {ex.Message}", name));
        }

        return false;
    }

    /// <summary>
    ///     Creates an error diagnostic.
    /// </summary>
    /// <param name="code">The diagnostic code.</param>
    /// <param name="message">The message.</param>
    /// <param name="source">The file the problem is in.</param>
    /// <param name="line">The line, or null.</param>
    /// <returns>The diagnostic.</returns>
    private static Diagnostic Problem(string code, string message, string source, int? line = null) =>
        new(DiagnosticSeverity.Error, code, message, source, line);

    /// <summary>
    ///     Creates a map entry for a layer that the code builds (not read from a file).
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>The entry.</returns>
    private static YamlEntry Entry(string key, YamlNode value) => new(key, 1, 1, value);

    /// <summary>
    ///     Creates a map for a layer that the code builds from the command line.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The map.</returns>
    private static YamlMap Map(params YamlEntry[] entries) => new(CommandLineSource, 1, 1, entries);

    /// <summary>
    ///     Creates a plain scalar for a layer that the code builds.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="source">The source named in diagnostics; the command line by default.</param>
    /// <returns>The scalar.</returns>
    private static YamlScalar Scalar(string value, string source = CommandLineSource) => new(source, 1, 1, value, true);
}
