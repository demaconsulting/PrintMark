namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     What a Pandoc defaults file says in the keys that Pandoc itself defines, as far as PrintMark maps them: the input of
///     the merge with an <c>x-printmark</c> frame.
/// </summary>
/// <param name="InputFiles">The <c>input-files</c> as paths of the scope.</param>
/// <param name="MetadataFiles">The <c>metadata-files</c> as paths of the scope.</param>
/// <param name="ResourcePath">The <c>resource-path</c> folders as paths of the scope.</param>
/// <param name="Metadata">The <c>variables</c> with the <c>metadata</c> above them.</param>
/// <param name="NumberHeadings">Whether <c>number-sections</c> is on.</param>
/// <param name="WantsToc">Whether <c>table-of-contents</c> or <c>toc</c> is on.</param>
/// <param name="TocDepth">The <c>toc-depth</c>, or <see langword="null"/> when it is not written.</param>
internal sealed record PandocInputs(
    IReadOnlyList<string> InputFiles,
    IReadOnlyList<string> MetadataFiles,
    IReadOnlyList<string> ResourcePath,
    MetaMap Metadata,
    bool NumberHeadings,
    bool WantsToc,
    int? TocDepth);

/// <summary>
///     The frame of a Pandoc defaults file: the <c>x-printmark</c> key, which turns a defaults file into a full project.
/// </summary>
/// <remarks>
///     <para>
///         <b>Keys.</b> <c>base</c> (<c>working</c> or <c>defaults-file</c>), <c>anchors</c> (<c>report</c>, the default, or
///         <c>first</c>: a link to an anchor that several files have goes to the first of them in document order, as in
///         Pandoc, instead of being reported as ambiguous) and <c>project</c> (the path of a native
///         project file, relative to the defaults file) are reserved. Every other key is a key of a native project file
///         (<c>theme</c>, <c>overrides</c>, <c>parts</c>, <c>page-runs</c>, <c>metadata</c>, <c>output</c>, ...), read by
///         <see cref="ProjectFile.Parse"/> from a synthetic root so that schema, errors, and line numbers are those of a
///         project file; its paths are relative to the folder of the defaults file. <c>project</c> and the native keys
///         cannot be combined, except <c>files</c>: the typed entries of the <c>files</c> of the frame are added, after the
///         input files, to the part of the shared project that lists <c>${input-files}</c>, and their paths are relative
///         to the folder of the defaults file (whatever <c>base</c> is).
///     </para>
///     <para>
///         <b>Where the input goes.</b> The text <c>${input-files}</c> as an entry of the <c>files</c> of one content part
///         stands for the <c>input-files</c>, which are Pandoc paths (see <c>base</c>). A frame with neither <c>files</c> nor
///         <c>parts</c> has one body part with that token. Input files that no part uses are a PM0012 warning.
///     </para>
///     <para>
///         <b>Merge rules.</b> The frame supplies everything a native project has; the Pandoc keys add to it:
///         the metadata levels are <c>variables</c>, then <c>metadata</c>, then the <c>metadata</c> of the frame (the
///         last wins); <c>metadata-files</c> and <c>resource-path</c> list the Pandoc entries first and the frame entries
///         after them; heading numbers are on when either side says so; <c>table-of-contents</c> sets the depth
///         (<c>toc-depth</c>) of a <c>toc</c> part of the frame that has none, or adds a table of contents before the
///         part that receives the input when the frame has none.
///     </para>
/// </remarks>
internal static partial class PandocImport
{
    /// <summary>
    ///     The keys of the frame that are not keys of a native project file.
    /// </summary>
    private static readonly string[] ReservedFrameKeys = ["base", "project", "anchors"];

    /// <summary>
    ///     Tests whether the <c>x-printmark</c> map holds more than the settings (<c>base</c>, <c>anchors</c>): a
    ///     <c>project</c> or native keys.
    /// </summary>
    /// <param name="frame">The map.</param>
    /// <returns><see langword="true"/> for a frame.</returns>
    private static bool IsFrame(YamlMap frame) => frame.Entries.Any(entry => entry.Key is not ("base" or "anchors"));

    /// <summary>
    ///     Reads the <c>anchors</c> key of the frame.
    /// </summary>
    /// <param name="frame">The <c>x-printmark</c> map, or <see langword="null"/> when the file has none.</param>
    /// <param name="binder">The binder that reports.</param>
    /// <returns><see langword="true"/> for <c>first</c>; <see langword="false"/> for <c>report</c>, for no key, and for a bad value.</returns>
    private static bool ReadAnchors(YamlMap? frame, YamlBinder binder)
    {
        if (frame?.Find("anchors") is not { } entry || binder.AsText(entry.Value, $"'{FrameKey}.anchors'") is not { } text)
        {
            return false;
        }

        switch (text)
        {
            case "first":
                return true;
            case "report":
                return false;
            default:
                binder.Error(entry.Value, $"'{FrameKey}.anchors' must be first or report, not '{text}'.");
                return false;
        }
    }

    /// <summary>
    ///     Reads the <c>base</c> key of the frame.
    /// </summary>
    /// <param name="frame">The <c>x-printmark</c> map, or <see langword="null"/> when the file has none.</param>
    /// <param name="binder">The binder that reports.</param>
    /// <returns><see langword="true"/> for <c>defaults-file</c>; <see langword="false"/> for <c>working</c>, for no key, and for a bad value.</returns>
    private static bool ReadBase(YamlMap? frame, YamlBinder binder)
    {
        if (frame?.Find("base") is not { } entry || binder.AsText(entry.Value, $"'{FrameKey}.base'") is not { } text)
        {
            return false;
        }

        switch (text)
        {
            case "defaults-file":
                return true;
            case "working":
                return false;
            default:
                binder.Error(entry.Value, $"'{FrameKey}.base' must be working or defaults-file, not '{text}'.");
                return false;
        }
    }

    /// <summary>
    ///     Reads the frame as a native project: the one that <c>project</c> names, or the native keys written in place.
    /// </summary>
    /// <param name="frame">The <c>x-printmark</c> map.</param>
    /// <param name="path">The path of the defaults file.</param>
    /// <param name="fileFolder">The folder of the defaults file.</param>
    /// <param name="baseFolder">The folder that Pandoc paths are relative to, for the root of links.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="binder">The binder that reports.</param>
    /// <param name="loadProject">Reads the project that <c>project</c> names.</param>
    /// <returns>The project, or <see langword="null"/> after a problem.</returns>
    private static ProjectFile? ReadFrame(
        YamlMap frame,
        string path,
        string fileFolder,
        string baseFolder,
        List<Diagnostic> diagnostics,
        YamlBinder binder,
        Func<string, ProjectFile?>? loadProject)
    {
        var native = frame.Entries.Where(entry => !ReservedFrameKeys.Contains(entry.Key)).ToList();
        if (frame.Find("project") is { } projectEntry)
        {
            // Only the files of the frame can be added to a shared project: the rest of the keys belong in that file
            var foreign = native.Where(entry => entry.Key != "files").ToList();
            if (foreign.Count > 0)
            {
                binder.Error(foreign[0].Value, $"'{FrameKey}.project' names a project file and cannot be combined with the project keys of the frame ('{foreign[0].Key}'), except 'files'; write the keys in that file.");
                return null;
            }

            if (binder.AsText(projectEntry.Value, $"'{FrameKey}.project'") is not { } text)
            {
                return null;
            }

            if (!ProjectPaths.TryResolve(text, fileFolder, fileFolder, out var resolved, out var problem))
            {
                binder.Error(projectEntry.Value, $"'{FrameKey}.project': {problem}");
                return null;
            }

            if (loadProject is null)
            {
                binder.Error(projectEntry.Value, $"'{FrameKey}.project' cannot be read here: the defaults file was not loaded through a file scope.");
                return null;
            }

            var shared = loadProject(resolved);
            return shared is not null && native.Count > 0 ? WithFrameFiles(shared, native[0], fileFolder, binder) : shared;
        }

        var version = new YamlScalar(frame.Source, frame.Line, frame.Column, "1", true);
        var entries = new List<YamlEntry>(native.Count + 1) { new("printmark", frame.Line, frame.Column, version) };
        entries.AddRange(native);
        var inline = ProjectFile.Parse(new YamlMap(frame.Source, frame.Line, frame.Column, entries), path, diagnostics, frame: true);
        return inline is null ? null : inline with { LinkRootFolder = baseFolder };
    }

    /// <summary>
    ///     Adds the <c>files</c> of the frame to the part of a shared project that lists <c>${input-files}</c>, after the
    ///     input files.
    /// </summary>
    /// <param name="shared">The shared project that <c>project</c> names.</param>
    /// <param name="files">The <c>files</c> entry of the frame.</param>
    /// <param name="fileFolder">The folder of the defaults file, which the paths are relative to.</param>
    /// <param name="binder">The binder that reports.</param>
    /// <returns>The project with the files added, or <see langword="null"/> after a problem.</returns>
    /// <remarks>
    ///     The entries are typed like those of a native part (<c>as</c>, <c>lines</c>, <c>caption</c>, ...). The shared
    ///     project needs exactly one content part with the token; more than one is reported by <see cref="Merge"/>. A path
    ///     that the part lists already is reported with the other duplicates at the load of the project.
    /// </remarks>
    private static ProjectFile? WithFrameFiles(ProjectFile shared, YamlEntry files, string fileFolder, YamlBinder binder)
    {
        var token = ProjectFile.InputFilesToken;
        var (paths, entries) = ProjectFile.ReadFileEntries(files.Value, $"'{FrameKey}.files'", binder, fileFolder, frame: true);
        if (paths.Contains(token))
        {
            binder.Error(files.Value, $"'{FrameKey}.files' is added to the part of the project that lists '{token}', so it cannot list '{token}' itself.");
            return null;
        }

        var receivers = shared.Parts.Where(part => part.Kind == PartKind.Content && part.Sources.Contains(token)).ToList();
        if (receivers.Count == 0)
        {
            binder.Error(files.Value, $"The 'files' of '{FrameKey}' are added to the part of the project that lists '{token}', and the project has none.");
            return null;
        }

        if (paths.Count == 0 || receivers.Count > 1)
        {
            return shared;
        }

        var receiver = receivers[0];
        var merged = new Dictionary<string, FileEntry>(receiver.Entries ?? new Dictionary<string, FileEntry>(), StringComparer.Ordinal);
        foreach (var (path, entry) in entries)
        {
            merged.TryAdd(path, entry);
        }

        return shared with
        {
            Parts = [.. shared.Parts.Select(part => ReferenceEquals(part, receiver) ? part with { Sources = [.. part.Sources, .. paths], Entries = merged } : part)]
        };
    }

    /// <summary>
    ///     Adds the input files of a defaults file to the entries of the part that receives them, each as Markdown whatever its
    ///     extension: an imported Pandoc project keeps Pandoc behavior, where every input is Markdown.
    /// </summary>
    /// <param name="entries">The entries of the part, or <see langword="null"/> for none.</param>
    /// <param name="inputs">The input files as paths of the scope.</param>
    /// <returns>The entries of the part with the inputs added (an input replaces an entry of the same path).</returns>
    private static Dictionary<string, FileEntry> WithMarkdownInputs(IReadOnlyDictionary<string, FileEntry>? entries, IEnumerable<string> inputs)
    {
        var merged = new Dictionary<string, FileEntry>(entries ?? new Dictionary<string, FileEntry>(), StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            merged[input] = FileEntry.Markdown;
        }

        return merged;
    }

    /// <summary>
    ///     Merges the Pandoc content into the frame, by the rules in the remarks of the class. A pure function of its inputs.
    /// </summary>
    /// <param name="frame">The frame as a native project.</param>
    /// <param name="pandoc">What the defaults file says in the keys of Pandoc.</param>
    /// <param name="hintFolder">The folder of the defaults file for the hint of a missing input file, or <see langword="null"/>.</param>
    /// <param name="binder">The binder that reports.</param>
    /// <param name="node">The node that problems are reported at.</param>
    /// <param name="anchorsFirst">Whether the <c>anchors</c> key of the frame asked for the first file that has an ambiguous anchor.</param>
    /// <returns>The project, or <see langword="null"/> after an error.</returns>
    private static ProjectFile? Merge(ProjectFile frame, PandocInputs pandoc, string? hintFolder, YamlBinder binder, YamlNode node, bool anchorsFirst = false)
    {
        var token = ProjectFile.InputFilesToken;
        var receivers = frame.Parts.Where(part => part.Kind == PartKind.Content && part.Sources.Contains(token)).ToList();
        if (receivers.Count > 1 || receivers.Count == 1 && receivers[0].Sources.Count(source => source == token) > 1)
        {
            binder.Error(node, $"'{token}' stands for all of the 'input-files' and may be used once in the frame.");
            return null;
        }

        if (receivers.Count == 1 && pandoc.InputFiles.Count == 0)
        {
            binder.Error(node, "The defaults file has no 'input-files'.");
            return null;
        }

        if (receivers.Count == 0 && pandoc.InputFiles.Count > 0)
        {
            binder.Report(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ProjectFileProblem,
                node,
                $"The 'input-files' of the defaults file are not used: no content part of the frame lists '{token}' in its 'files'.");
        }

        var parts = frame.Parts
            .Select(part => part.Kind == PartKind.Content && part.Sources.Contains(token)
                ? part with
                {
                    Sources = [.. part.Sources.SelectMany(source => source == token ? pandoc.InputFiles : [source])],
                    Entries = WithMarkdownInputs(part.Entries, pandoc.InputFiles)
                }
                : part)
            .ToList();

        if (pandoc.WantsToc)
        {
            if (parts.Any(part => part.Kind == PartKind.Toc))
            {
                parts = [.. parts.Select(part => part.Kind == PartKind.Toc ? part with { Depth = part.Depth ?? pandoc.TocDepth } : part)];
            }
            else
            {
                // Before the part that receives the input (the first content part when none does), as without a frame
                var at = parts.FindIndex(part => part.Kind == PartKind.Content && (receivers.Count == 0 || part.Id == receivers[0].Id));
                var id = parts.Any(part => part.Id == "toc") ? "pandoc-toc" : "toc";
                parts.Insert(Math.Max(at, 0), new PartSpec(
                    id, PartKind.Toc, null, null, PartStart.Any, ProjectFile.DefaultRun, false, [], Title: frame.TocTitle, Depth: pandoc.TocDepth ?? frame.TocDepth));
            }
        }

        return frame with
        {
            Metadata = DocumentMetadata.Layer([pandoc.Metadata, frame.Metadata]),
            MetadataFiles = [.. pandoc.MetadataFiles, .. frame.MetadataFiles],
            ResourcePath = [.. pandoc.ResourcePath, .. frame.ResourcePath],
            NumberHeadings = frame.NumberHeadings || pandoc.NumberHeadings,
            Parts = parts,
            PandocInputFiles = pandoc.InputFiles,
            PandocHintFolder = hintFolder,
            AnchorsFirst = anchorsFirst
        };
    }
}
