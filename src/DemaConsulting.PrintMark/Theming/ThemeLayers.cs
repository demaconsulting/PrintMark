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
///         (each with its <c>extends</c> chain first); the command-line <c>--theme</c> files in order; the
///         <c>overrides</c> of the project; the command-line scalar options. Callers pass the layers in this order to
///         <see cref="Layer"/>.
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

    private static readonly string[] FaceKeys = ["regular", "bold", "italic", "bold-italic"];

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
    /// <returns>The tree, or <see langword="null"/> when a problem makes the file unusable.</returns>
    public static YamlMap? LoadFile(Scope scope, string path, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics) =>
        Load(scope, path, resourcePaths, diagnostics, []);

    /// <summary>
    ///     Reads a theme from text (for tests and callers that hold the text); <c>extends</c> may name only
    ///     <c>default</c> here.
    /// </summary>
    /// <param name="text">The theme text.</param>
    /// <param name="name">The name for diagnostics.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The tree, or <see langword="null"/> when a problem makes the text unusable.</returns>
    public static YamlMap? FromText(string text, string name, List<Diagnostic> diagnostics)
    {
        var root = YamlReader.Read(text, name, diagnostics);
        return root is YamlMap map && CheckHeader(map, name, diagnostics) ? StripHeader(map) : ReportNotMap(root, name, diagnostics);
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
    public static YamlNode Merge(YamlNode lower, YamlNode higher)
    {
        if (lower is not YamlMap low || higher is not YamlMap high)
        {
            return higher;
        }

        var entries = new List<YamlEntry>(low.Entries);
        foreach (var entry in high.Entries)
        {
            var index = entries.FindIndex(existing => string.Equals(existing.Key, entry.Key, StringComparison.Ordinal));
            if (index < 0)
            {
                entries.Add(entry);
            }
            else
            {
                var value = entry.Key == "layers" && entries[index].Value is YamlSequence lowerLayers && entry.Value is YamlSequence higherLayers
                    ? MergeLayers(lowerLayers, higherLayers)
                    : Merge(entries[index].Value, entry.Value);
                entries[index] = entry with { Value = value };
            }
        }

        return new YamlMap(high.Source, high.Line, high.Column, entries);
    }

    /// <summary>
    ///     Merges two lists of layers by <c>id</c>: a layer of the higher list with the id of a lower layer is merged
    ///     over it (so <c>{id: x, enabled: false}</c> switches it off); every other layer is appended.
    /// </summary>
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

    private static YamlMap? Load(Scope scope, string path, IReadOnlyList<string> resourcePaths, List<Diagnostic> diagnostics, List<string> chain)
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

        if (!TryRead(scope, path, name, diagnostics, out var text))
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
                parent = Load(scope, resolved, resourcePaths, diagnostics, [.. chain, full]);
                if (parent is null)
                {
                    return null;
                }
            }
        }

        var own = ResolveImages(ResolveFonts(StripHeader(map), scope, folder, resourcePaths), scope, folder, resourcePaths);
        return parent is null ? own : (YamlMap)Merge(parent, own);
    }

    /// <summary>
    ///     Rewrites the literal image paths of the layers and backgrounds of the page templates to paths that exist
    ///     (the folder of the theme file first, then the resource path), so that the origin of an image survives merging.
    ///     A path with a field (<c>{part.hero}</c>) is left as it is and is searched when pages are laid out.
    /// </summary>
    private static YamlMap ResolveImages(YamlMap map, Scope scope, string folder, IReadOnlyList<string> resourcePaths)
    {
        if (map.Find("page-templates") is not { Value: YamlMap templates } entry)
        {
            return map;
        }

        YamlNode Source(YamlNode node) =>
            node is YamlScalar scalar && !scalar.Value.Contains('{', StringComparison.Ordinal)
                ? new YamlScalar(scalar.Source, scalar.Line, scalar.Column, FindFont(scope, folder, resourcePaths, scalar.Value), scalar.IsPlain)
                : node;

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

    private static YamlMap? ReportNotMap(YamlNode? root, string name, List<Diagnostic> diagnostics)
    {
        if (root is not null && root is not YamlMap)
        {
            diagnostics.Add(Problem(DiagnosticCodes.ProjectFileProblem, $"A theme file must be a map of keys, not {root.KindName}.", name, root.Line));
        }

        return null;
    }

    private static YamlMap StripHeader(YamlMap map) =>
        new(map.Source, map.Line, map.Column, [.. map.Entries.Where(entry => entry.Key is not ("printmark-theme" or "extends" or "name"))]);

    /// <summary>
    ///     Rewrites the face paths of <c>fonts</c> to paths that exist, so that the origin of a font survives merging.
    /// </summary>
    private static YamlMap ResolveFonts(YamlMap map, Scope scope, string folder, IReadOnlyList<string> resourcePaths)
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
                    ? face with { Value = new YamlScalar(scalar.Source, scalar.Line, scalar.Column, FindFont(scope, folder, resourcePaths, scalar.Value), scalar.IsPlain) }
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

    private static string FindFont(Scope scope, string folder, IReadOnlyList<string> resourcePaths, string text)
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

    private static bool Exists(Scope scope, string path)
    {
        try
        {
            return scope.TryFileExists(path, out var exists, out _) && exists;
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool TryRead(Scope scope, string path, string name, List<Diagnostic> diagnostics, out string text)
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

            if (scope.TryReadAllText(path, out var read, out decision))
            {
                text = read;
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

    private static Diagnostic Problem(string code, string message, string source, int? line = null) =>
        new(DiagnosticSeverity.Error, code, message, source, line);

    private static YamlEntry Entry(string key, YamlNode value) => new(key, 1, 1, value);

    private static YamlMap Map(params YamlEntry[] entries) => new(CommandLineSource, 1, 1, entries);

    private static YamlScalar Scalar(string value, string source = CommandLineSource) => new(source, 1, 1, value, true);
}
