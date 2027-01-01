using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Loads a project: detects the kind of project file, reads it and everything it names through the file scope,
///     layers the metadata, expands the output name, and applies strict mode.
/// </summary>
/// <remarks>
///     <para>
///         <b>Format.</b> A file with the top-level key <c>printmark</c> is a native project (<see cref="ProjectFile"/>);
///         any other file is read as Pandoc defaults (<see cref="PandocImport"/>), whose <c>x-printmark</c> frame may name a
///         native project file; that file is read through the scope as well.
///     </para>
///     <para>
///         <b>Files.</b> Every read goes through the <see cref="Scope"/>, so its link mode and roots govern each file.
///         A file that cannot be read is a diagnostic, not an exception. The <c>files</c> entries of a part are
///         expanded one entry at a time (a pattern is globbed once per entry), so the order written is the order of the
///         document; the matches of one pattern are in ordinal order.
///     </para>
///     <para>
///         <b>Metadata</b> (lowest to highest): front matter of the input files in order, the metadata files in order,
///         the inline project <c>metadata</c>, then the command-line overrides.
///     </para>
///     <para>
///         <b>Output name.</b> The <c>output</c> template may use static fields only; each field value is sanitized as a
///         file name; the template text must be relative and free of <c>..</c>; the result is joined to the folder of the
///         project file, or to <see cref="ProjectOverrides.OutputDirectory"/> when that is set (the project must then have
///         an <c>output</c>: no file name is invented), and may not be one of the inputs.
///     </para>
///     <para>
///         <b>Strict.</b> When the project or the overrides ask for it, every Warning becomes an Error; Info stays Info.
///         <b>Severity overrides.</b> <see cref="ProjectOverrides.SeverityOverrides"/> (the host) replaces the severity of
///         the codes it names, beating strict mode in both directions for those codes; the <c>severity</c> key of the
///         project file (content) ranks below it and may raise a code, but may lower one only as far as the host allows:
///         never below what <see cref="ProjectOverrides.Strict"/> makes it, and never an Error of loading (the lowering is
///         refused and reported as <see cref="DiagnosticCodes.SeverityOverrideRefused"/>). An Error of loading is never
///         lowered by either. The project keeps both maps and the strict mode of the host for the compilation (see
///         <see cref="SeverityPolicy"/>).
///     </para>
///     <para>
///         <b>Theme.</b> The theme is layered here (see <see cref="ThemeLayers"/>): the built-in theme, the theme files
///         of the project, the command-line theme files, the theme sources supplied as text, the heading numbering of the
///         project, and the <c>overrides</c>
///         of the project; the compiler adds the command-line options and types the result. The theme is typed once
///         here as well, so a bad theme is reported when the project is loaded, and the fonts it defines are read and
///         loaded through the scope.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class ProjectLoader
{
    /// <summary>
    ///     The device names that Windows reserves; a file name part equal to one is prefixed with an underscore.
    /// </summary>
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    /// <summary>
    ///     Loads a project.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path of the project file.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="cancellationToken">Cancels the load; it is checked before each part, each file read, and each stage.</param>
    /// <param name="checkpoint">The test seam of the named checkpoints (see <see cref="CompileControl.Checkpoint"/>), or <see langword="null"/>.</param>
    /// <returns>The project; check <see cref="PrintMarkProject.HasErrors"/>.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PrintMarkProject Load(Scope scope, string path, ProjectOverrides overrides, CancellationToken cancellationToken = default, Action<string>? checkpoint = null) =>
        Load(scope, scope, path, overrides, cancellationToken, checkpoint);

    /// <summary>
    ///     Loads a project whose project file is a host input: the root file is read through the host scope, and everything
    ///     the project names through the content scope.
    /// </summary>
    /// <param name="hostScope">The scope through which the project file itself is read.</param>
    /// <param name="contentScope">The scope through which every file that the project names is read.</param>
    /// <param name="path">The path of the project file, as a path of the host scope.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="cancellationToken">Cancels the load; it is checked before each part, each file read, and each stage.</param>
    /// <param name="checkpoint">The test seam of the named checkpoints (see <see cref="CompileControl.Checkpoint"/>), or <see langword="null"/>.</param>
    /// <returns>The project; check <see cref="PrintMarkProject.HasErrors"/>.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PrintMarkProject Load(Scope hostScope, Scope contentScope, string path, ProjectOverrides overrides, CancellationToken cancellationToken = default, Action<string>? checkpoint = null)
    {
        // Check before the first read, so a token that is cancelled already reads nothing
        cancellationToken.ThrowIfCancellationRequested();
        var diagnostics = new List<Diagnostic>();

        // Everything that the load reads is recorded in one log, which the project keeps for the compilation
        var reads = overrides.ReadLog ?? new FileReadLog();
        var model = ReadModel(hostScope, contentScope, path, overrides, diagnostics, out var rootStrict, reads);
        cancellationToken.ThrowIfCancellationRequested();
        return model is null ? Failed(overrides, diagnostics, rootStrict, reads) : Build(contentScope, model, overrides, diagnostics, cancellationToken, checkpoint, hostScope, FsPathText(path), reads);
    }

    /// <summary>
    ///     Loads a project that is a list of Markdown files with no project file.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="files">The Markdown files in document order.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="cancellationToken">Cancels the load; it is checked before each part, each file read, and each stage.</param>
    /// <param name="checkpoint">The test seam of the named checkpoints (see <see cref="CompileControl.Checkpoint"/>), or <see langword="null"/>.</param>
    /// <returns>The project; check <see cref="PrintMarkProject.HasErrors"/>.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PrintMarkProject LoadFiles(Scope scope, IReadOnlyList<string> files, ProjectOverrides overrides, CancellationToken cancellationToken = default, Action<string>? checkpoint = null)
    {
        // Check before the first read, so a token that is cancelled already reads nothing
        cancellationToken.ThrowIfCancellationRequested();
        var part = new PartSpec(ProjectFile.ShorthandPartId, PartKind.Content, null, null, PartStart.Any, ProjectFile.DefaultRun, false, files.Select(FsPathText).ToList(), Entries: FileEntry.MarkdownEntries(files.Select(FsPathText)));
        var runs = new Dictionary<string, RunSpec> { [ProjectFile.DefaultRun] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count) };
        var model = new ProjectFile(
            string.Empty, string.Empty, null, null, [], MetaMap.Empty, [], null, [], false, runs, null, false, [part]);
        return Build(scope, model, overrides, [], cancellationToken, checkpoint);
    }

    /// <summary>
    ///     Builds a project from the model of a project file: the one staged pipeline behind both kinds of load, kept in one
    ///     place so that every project is read, checked, and reported the same way.
    /// </summary>
    /// <remarks>
    ///     The stages run in this order, because each needs the result of the one before: (1) the content parts are expanded
    ///     to files (a pattern once per entry, in the order written) and every file is read through the scope, a file listed
    ///     twice under any spelling being reported once; (2) the four levels of metadata are layered; (3) the theme is
    ///     layered from the built-in theme, the theme files, the heading numbering, and the overrides, and typed once so that
    ///     a bad theme is reported at load time; (4) the fonts and the images of the layers are read while the scope is
    ///     certainly open; (5) the output path is expanded; (6) the attachments are read. Every problem is a diagnostic and
    ///     none is an exception; strict mode (the project or the overrides ask for it) turns the warnings of all stages into
    ///     errors at the end, and Info stays Info.
    /// </remarks>
    /// <param name="scope">The file scope through which every file is read. The caller owns it.</param>
    /// <param name="model">The model of the project file, or the synthetic model of a plain list of files.</param>
    /// <param name="overrides">The command-line overrides, which rank above the project.</param>
    /// <param name="diagnostics">The problems found while the model was read; more are added here.</param>
    /// <param name="cancellationToken">
    ///     Cancels the build: it is checked before each part, before each file is read, and between the stages.
    /// </param>
    /// <param name="checkpoint">The test seam of the named checkpoints (see <see cref="CompileControl.Checkpoint"/>), or <see langword="null"/>.</param>
    /// <param name="hostScope">
    ///     The scope through which the root project file is read when it is a host input (and is embedded as an attachment),
    ///     or <see langword="null"/> when it is read through <paramref name="scope"/> like everything else.
    /// </param>
    /// <param name="rootPath">The path of the root project file as written, or <see langword="null"/> when there is none.</param>
    /// <param name="reads">The log that receives every file that is read, or <see langword="null"/> to use the log of the overrides (or a new one).</param>
    /// <returns>The project; check <see cref="PrintMarkProject.HasErrors"/>.</returns>
    private static PrintMarkProject Build(Scope scope, ProjectFile model, ProjectOverrides overrides, List<Diagnostic> diagnostics, CancellationToken cancellationToken, Action<string>? checkpoint, Scope? hostScope = null, string? rootPath = null, FileReadLog? reads = null)
    {
        var strict = model.Strict || overrides.Strict == true;
        reads ??= overrides.ReadLog ?? new FileReadLog();

        // Expand the parts to files and read them all, in document order
        var parts = new List<PartSpec>();
        var sources = new List<MarkdownSource>();
        var seen = new HashSet<string>(PathIdentity.Comparer);
        foreach (var part in model.Parts)
        {
            // A part boundary: no further part is expanded or read once the load is cancelled
            CompileControl.CheckAt(cancellationToken, checkpoint, CompileControl.Checkpoints.LoadPart);
            if (part.Kind != PartKind.Content)
            {
                // Not content: it holds no file to read, and the problems of its keys were reported when the project was read
                parts.Add(part);
                continue;
            }

            var files = ExpandFiles(scope, part, SourceOf(model.Path), diagnostics);
            var accepted = new List<string>();
            foreach (var (file, entry) in files)
            {
                // A file boundary: the next file is not read once the load is cancelled
                CompileControl.CheckAt(cancellationToken, checkpoint, CompileControl.Checkpoints.LoadFile);

                // The same file under another spelling (case on a case-insensitive platform, a link, a hard link) counts as listed twice
                if (!seen.Add(IdentityKey(scope, file)))
                {
                    diagnostics.Add(Problem($"The input file '{file}' is listed more than once.", SourceOf(model.Path)));
                }
                else if (ReadSource(scope, model, file, entry, diagnostics, reads) is { } source)
                {
                    accepted.Add(file);
                    sources.Add(source);
                }
            }

            if (part.EachFile)
            {
                // One part per file, with the settings of the part; a restart of the run applies to the first file only
                var number = 0;
                foreach (var file in accepted)
                {
                    number++;
                    parts.Add(part with { Id = $"{part.Id}-{number}", Sources = [file], EachFile = false, Restart = part.Restart && number == 1 });
                }
            }
            else
            {
                parts.Add(part with { Sources = accepted });
            }
        }

        if (sources.Count == 0 && !diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            diagnostics.Add(Problem("The project has no input files.", SourceOf(model.Path)));
        }

        var metadata = LayerMetadata(scope, model, sources, overrides, diagnostics, out var fallbackTitle, out var metadataPlace, reads, cancellationToken, checkpoint);
        cancellationToken.ThrowIfCancellationRequested();
        var info = DocumentMetadata.ToPdfInfo(metadata);
        if (info.Language is not null && !PrintMarkCompiler.IsLanguageTag(info.Language))
        {
            diagnostics.Add(Problem($"'{info.Language}' is not a language tag such as 'en-US'.", SourceOf(model.Path)));
        }

        // The theme layers register the references that host theme files name, so the fonts and the layer images are read
        // from the folders of those files and everything else through the content scope; the files they read are kept
        var themeAssets = new ThemeAssets();
        var configurationFiles = new[] { rootPath, model.Path }.Where(file => !string.IsNullOrEmpty(file)).Select(file => file!).Distinct(StringComparer.Ordinal).ToList();
        var theme = BuildTheme(scope, model, overrides, diagnostics, themeAssets, configurationFiles, out var themeTree, reads);
        cancellationToken.ThrowIfCancellationRequested();

        // The templates for the PDF information (pdf-title, pdf-author, pdf-subject, pdf-keywords) need the theme constants; a
        // title given on the command line (or in the overrides) is the title as is. --author is the metadata key author, so it
        // does not stop pdf-author: the template wins, and the author of the command line stays a signer
        info = DocumentMetadata.ExpandPdfInformation(
            info,
            metadata,
            fallbackTitle,
            theme.Constants,
            strict,
            diagnostics,
            SourceOf(model.Path),
            metadataPlace,
            skipTitle: overrides.Title is not null);

        var themeResolver = themeAssets.In(scope);
        var watchedTheme = FileReadLog.Watch(reads, themeResolver);
        var customFonts = CustomFonts.Load(theme.Fonts.Values, watchedTheme, diagnostics);
        cancellationToken.ThrowIfCancellationRequested();
        var images = new ImageLibrary(FileReadLog.Watch(reads, scope), model.ResourcePath, null, null, themeAssets.IsEmpty ? null : watchedTheme) { Cancellation = cancellationToken };
        foreach (var source in theme.Templates.Values
                     .SelectMany(template => template.Layers.OfType<ImageLayer>())
                     .Select(layer => layer.Src)
                     .Where(source => !source.Contains('{', StringComparison.Ordinal))
                     .Distinct(StringComparer.Ordinal))
        {
            // Read now, while the scope is certainly open; a problem is reported when a page uses the layer
            images.TryGet(source, out _, out _);
        }

        var outputPath = ResolveOutput(hostScope ?? scope, model, overrides, theme, metadata, fallbackTitle, sources, strict, diagnostics, metadataPlace);
        cancellationToken.ThrowIfCancellationRequested();

        var themeFiles = model.ThemeFiles.Concat(overrides.ThemeFiles).ToList();
        var spec = new DocumentSpec(
            metadata,
            parts,
            model.Runs,
            theme,
            new OutputSpec(model.Output, outputPath),
            strict);

        var attachments = LoadAttachments(scope, hostScope, rootPath, model, themeFiles, overrides.Themes, diagnostics, reads);
        cancellationToken.ThrowIfCancellationRequested();
        // The file of the project is content and the overrides are the host: the host wins, and its strict mode is the floor
        return new PrintMarkProject(spec, model, sources, info, themeFiles, Settle(diagnostics, strict, overrides.Strict == true, model.SeverityOverrides, overrides.SeverityOverrides, SourceOf(model.Path)), themeTree, customFonts, images, scope)
        {
            Attachments = attachments,
            MetadataPlace = metadataPlace,
            ConfigurationFiles = configurationFiles.Distinct(StringComparer.Ordinal).ToList().AsReadOnly(),
            ReadLog = reads,
            ContentSeverityOverrides = model.SeverityOverrides,
            HostSeverityOverrides = overrides.SeverityOverrides,
            HostStrict = overrides.Strict == true
        };
    }

    /// <summary>
    ///     Makes the hint for an input file of a Pandoc defaults file that was not found against the working folder (or that
    ///     a confined scope refuses there as outside the roots) but exists beside the defaults file, where bare names put it.
    ///     The file beside the defaults file must itself be readable through the scope, so one outside the roots gives no hint.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="missing">The path that was not found.</param>
    /// <returns>The text to add to the message, or null when there is no hint (the file is not one of the <c>input-files</c> or is not beside the defaults file).</returns>
    private static string? PandocHint(Scope scope, ProjectFile model, string missing)
    {
        if (model.PandocHintFolder is not { } folder || !model.PandocInputFiles.Contains(missing, StringComparer.Ordinal))
        {
            return null;
        }

        try
        {
            var beside = FsPath.ToForwardSlashes(FsPath.Normalize(FsPath.Join(folder, missing)));
            return beside != missing && scope.TryFileExists(beside, out var exists, out _) && exists
                ? $" It was found beside the defaults file as '{beside}': set 'x-printmark: {{base: defaults-file}}' in the defaults file or pass '--pandoc-base defaults-file' to resolve the paths against the defaults file."
                : null;
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Reads the files that the <c>attachments</c> of the project embed besides the Markdown sources: the project file and
    ///     the theme files, and the extra files. A file that cannot be read is an error.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="hostScope">The scope through which the root project file and host theme files are read, or <see langword="null"/> to use <paramref name="scope"/>.</param>
    /// <param name="rootPath">The path of the root project file as written, or <see langword="null"/>.</param>
    /// <param name="model">The project.</param>
    /// <param name="themeFiles">The theme files that were applied.</param>
    /// <param name="themeSources">The theme sources of the overrides; those made by <see cref="ThemeSource.FromHostFile"/> are embedded like theme files.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="reads">The log that receives every file that is read, or <see langword="null"/> to record none.</param>
    /// <returns>The files to embed, with unique names.</returns>
    private static List<AttachmentFile> LoadAttachments(
        Scope scope,
        Scope? hostScope,
        string? rootPath,
        ProjectFile model,
        IReadOnlyList<string> themeFiles,
        IReadOnlyList<ThemeSource> themeSources,
        List<Diagnostic> diagnostics,
        FileReadLog? reads = null)
    {
        var result = new List<AttachmentFile>();
        if (model.Attachments is not { } spec)
        {
            return result;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        void Add(Scope reader, string path, string? name, string? description, string? mediaType, PdfAssociatedFileRelationship relationship)
        {
            if (ReadBytes(reader, path, diagnostics, reads) is not { } bytes)
            {
                return;
            }

            var attachmentName = name is null ? AttachmentName(scope, model.Folder, path) : AttachmentFile.NameOf(name);
            if (!names.Add(attachmentName))
            {
                diagnostics.Add(Problem($"The attachment name '{attachmentName}' is used more than once.", SourceOf(model.Path)));
                return;
            }

            result.Add(new AttachmentFile(attachmentName, bytes, mediaType ?? AttachmentFile.MediaTypeOf(attachmentName), description, relationship));
        }

        if (spec.ProjectFiles)
        {
            if (model.Path.Length > 0)
            {
                // The root project file is a host input; a file that the root file names (the frame project of a Pandoc
                // defaults file) is content. Which one this is is decided by the identity of the file, never by its path text
                var isRoot = hostScope is not null && IsRootFile(hostScope, rootPath, model.Path);
                Add(isRoot ? hostScope! : scope, model.Path, null, "The project file", null, spec.Relationship);
            }

            foreach (var file in themeFiles)
            {
                Add(scope, file, null, "A theme file", null, spec.Relationship);
            }

            foreach (var theme in themeSources.Where(source => source.HostScope is not null && source.HostProblems.Count == 0))
            {
                Add(theme.HostScope!, theme.Name, null, "A theme file", null, spec.Relationship);
            }
        }

        foreach (var file in spec.Files)
        {
            Add(scope, file.Path, file.Name, file.Description, file.MediaType, file.Relationship ?? PdfAssociatedFileRelationship.Supplement);
        }

        return result;
    }

    /// <summary>
    ///     Tells whether a project file is the root project file, the one file that the invoker chose and that the host scope
    ///     read, so that it may be read again through the host scope and not through the scope that confines the content.
    /// </summary>
    /// <param name="hostScope">The scope through which the root project file was read.</param>
    /// <param name="rootPath">The path of the root project file as written, or <see langword="null"/> when there is none.</param>
    /// <param name="path">The path of the project file that is about to be read, as the model records it.</param>
    /// <returns>
    ///     <see langword="true"/> only when both paths name the same file by file identity (<see cref="Scope.TryIsSameFile"/>,
    ///     which sees through links, hard links, letter-case variants, and <c>.</c> and <c>..</c> segments). It fails closed: when the
    ///     host scope cannot tell (a path that is malformed or not found, a refusal, a file system without identities) the answer
    ///     is <see langword="false"/>, and the file is read through the content scope with its confinement.
    /// </returns>
    /// <remarks>
    ///     The decision is never made from the text of the paths. Reading the root file through the host scope is the one
    ///     relaxation of confinement here; it is safe because the file is, by identity, the file that the host scope has read
    ///     already. A file that only another spelling or link of it names gets the confined reader unless it is that very file.
    /// </remarks>
    internal static bool IsRootFile(Scope hostScope, string? rootPath, string path)
    {
        if (rootPath is null)
        {
            return false;
        }

        try
        {
            return hostScope.TryIsSameFile(path, rootPath, out var same, out _) && same;
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Makes the key that tells whether two spellings name one file: the file identity (volume and file index, the same
    ///     for every link and hard link of a file) when the scope can read it, else the real path of the scope. Keys are
    ///     compared with <see cref="PathIdentity.Comparer"/>, which follows the case rules of the platform.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path as written.</param>
    /// <returns>The key; two paths that name one file give keys that the comparer calls equal.</returns>
    private static string IdentityKey(Scope scope, string path)
    {
        try
        {
            if (scope.TryGetInfo(path, out var info, out _) && !info.FileId.Equals(default(FileId)))
            {
                return "id:" + info.FileId;
            }

            return "path:" + (scope.TryGetRealPath(path, out var real, out _) ? real : scope.Resolve(path));
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            // A path that cannot be examined is reported when the file is read; it is only itself here
            return "path:" + path;
        }
    }

    /// <summary>
    ///     Makes the name of an attachment from a path: relative to the folder of the project file with forward slashes, or
    ///     just the file name for a path outside that folder, so that the name never depends on the working folder. The
    ///     comparison uses the full paths, so a path that leaves the folder with <c>..</c> and comes back into it is below
    ///     the folder from every working folder.
    /// </summary>
    /// <param name="scope">The file scope that the paths are relative to.</param>
    /// <param name="folder">The folder of the project file, as a path of the scope (empty for the base folder).</param>
    /// <param name="path">The path of the file, as a path of the scope.</param>
    /// <returns>The name.</returns>
    private static string AttachmentName(Scope scope, string folder, string path) => AttachmentFile.NameIn(scope, folder, path);

    /// <summary>
    ///     Reads a binary file through the scope, reporting a file that cannot be read.
    /// </summary>
    private static byte[]? ReadBytes(Scope scope, string path, List<Diagnostic> diagnostics, FileReadLog? reads = null)
    {
        try
        {
            if (!scope.TryFileExists(path, out var exists, out var decision))
            {
                diagnostics.Add(Problem($"Attachment '{path}' cannot be read: {decision.Message}", FsPathText(path)));
                return null;
            }

            if (!exists)
            {
                diagnostics.Add(Problem($"Attachment '{path}' was not found.", FsPathText(path)));
                return null;
            }

            // The file is about to be read, so it is one that an output must not replace
            FileReadLog.Note(reads, scope, path);
            if (scope.TryReadAllBytes(path, out var bytes, out decision))
            {
                return bytes;
            }

            diagnostics.Add(Problem($"Attachment '{path}' cannot be read: {decision.Message}", FsPathText(path)));
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(Problem($"Attachment '{path}' cannot be read: {ex.Message}", FsPathText(path)));
        }

        return null;
    }

    /// <summary>
    ///     Layers the theme of the project: the built-in theme, the theme files of the project, the theme files and then
    ///     the theme sources of the command line, the heading numbering of the project, and the <c>overrides</c> of the
    ///     project (levels 1 to 4 of
    ///     the precedence; the compiler adds the command-line options as level 5).
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="assets">Receives the references that host theme files name.</param>
    /// <param name="files">Receives the path of every theme file that was read, the files that they extend included.</param>
    /// <param name="tree">Receives the merged tree.</param>
    /// <param name="reads">The log that receives every theme file that is read, or <see langword="null"/> to record none.</param>
    /// <returns>The theme typed from the merged tree.</returns>
    private static Theme BuildTheme(Scope scope, ProjectFile model, ProjectOverrides overrides, List<Diagnostic> diagnostics, ThemeAssets assets, List<string> files, out YamlMap tree, FileReadLog? reads = null)
    {
        var layers = new List<YamlMap?> { ThemeLayers.BuiltIn() };
        foreach (var file in model.ThemeFiles.Concat(overrides.ThemeFiles))
        {
            layers.Add(ThemeLayers.LoadFile(scope, file, model.ResourcePath, diagnostics, files, reads));
        }

        // The themes that the caller supplied as text rank directly after the theme files, below the heading numbering and the overrides
        layers.AddRange(ThemeLayers.FromSources(overrides.Themes, scope, model.ResourcePath, diagnostics, assets, files, reads));
        if (model.NumberHeadings)
        {
            layers.Add(ThemeLayers.HeadingNumbers(model.Path, model.HeadingDepth));
        }

        // The overrides name resources relative to the project folder, like a theme file does relative to its own folder
        layers.Add(model.Overrides is YamlMap overridesMap
            ? ThemeLayers.ResolveResources(overridesMap, scope, model.Folder, model.ResourcePath)
            : null);
        tree = ThemeLayers.Layer(layers);
        return ThemeBinder.Bind(tree, diagnostics);
    }

    /// <summary>
    ///     Expands a file name template or any text of the output with the file name sanitizer; exposed for tests.
    /// </summary>
    /// <param name="value">A field value.</param>
    /// <returns>The value as a harmless file name part.</returns>
    internal static string SanitizeFileNamePart(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var c in value)
        {
            builder.Append(char.IsControl(c) || "<>:\"/\\|?*".Contains(c, StringComparison.Ordinal) ? '-' : c);
        }

        var text = builder.ToString().Replace("..", "-", StringComparison.Ordinal).TrimEnd('.', ' ');
        var stem = text.Contains('.', StringComparison.Ordinal) ? text[..text.IndexOf('.', StringComparison.Ordinal)] : text;
        return ReservedNames.Contains(stem.TrimEnd(' ')) ? "_" + text : text;
    }

    /// <summary>
    ///     Reads the project file and detects its kind.
    /// </summary>
    /// <param name="hostScope">The scope through which the project file itself is read.</param>
    /// <param name="contentScope">The scope through which a file that the project file names is read.</param>
    /// <param name="path">The path of the project file.</param>
    /// <param name="overrides">The command-line overrides; the base folder of a Pandoc defaults file is read from them.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="rootStrict">
    ///     Receives whether the root of the file asks for strict mode (<c>strict: true</c>), also when the rest of the file is
    ///     unusable, so that the failure is reported with the strictness that the project asked for.
    /// </param>
    /// <param name="reads">The log that receives the project file and the project file that a defaults file names, or <see langword="null"/> to record none.</param>
    /// <returns>The model, or null when the file is unusable.</returns>
    private static ProjectFile? ReadModel(Scope hostScope, Scope contentScope, string path, ProjectOverrides overrides, List<Diagnostic> diagnostics, out bool rootStrict, FileReadLog? reads = null)
    {
        rootStrict = false;
        var name = FsPathText(path);
        if (ReadText(hostScope, path, diagnostics, "Project file", reads: reads) is not { } text)
        {
            return null;
        }

        var root = YamlReader.Read(text, name, diagnostics);
        if (root is null)
        {
            if (!diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                diagnostics.Add(Problem("The project file is empty.", name));
            }

            return null;
        }

        if (root is not YamlMap map)
        {
            diagnostics.Add(Problem($"The project file must be a map of keys, not {root.KindName}.", name, root.Line));
            return null;
        }

        rootStrict = map.Find("strict")?.Value is YamlScalar strictScalar && strictScalar.TryGetBool(out var strictValue) && strictValue;
        if (map.Find("printmark") is not null)
        {
            return ProjectFile.Parse(map, name, diagnostics);
        }

        // The frame of a Pandoc defaults file may ask for strict mode as well
        rootStrict |= (map.Find("x-printmark")?.Value as YamlMap)?.Find("strict")?.Value is YamlScalar frameScalar && frameScalar.TryGetBool(out var frameValue) && frameValue;
        return PandocImport.Parse(map, name, diagnostics, overrides.DefaultsFileBase, frameProject => ReadFrameProject(contentScope, frameProject, diagnostics, reads));
    }

    /// <summary>
    ///     Reads the native project file that the <c>x-printmark</c> frame of a Pandoc defaults file names.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path of the native project file, as a path of the scope.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="reads">The log that receives the file when it is read, or <see langword="null"/> to record none.</param>
    /// <returns>The project (which may list <c>${input-files}</c>), or null when the file is unusable.</returns>
    private static ProjectFile? ReadFrameProject(Scope scope, string path, List<Diagnostic> diagnostics, FileReadLog? reads = null)
    {
        var name = FsPathText(path);
        if (ReadText(scope, path, diagnostics, "Project file", reads: reads) is not { } text)
        {
            return null;
        }

        var root = YamlReader.Read(text, name, diagnostics);
        if (root is not YamlMap map || map.Find("printmark") is null)
        {
            if (root is not null || !diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                diagnostics.Add(Problem("The project file that 'x-printmark.project' names must be a native project file with the top-level key 'printmark'.", name));
            }

            return null;
        }

        return ProjectFile.Parse(map, name, diagnostics, frame: true);
    }

    /// <summary>
    ///     Creates the project that results when the project file itself cannot be used.
    /// </summary>
    /// <param name="overrides">The overrides.</param>
    /// <param name="diagnostics">The diagnostics found.</param>
    /// <param name="rootStrict">Whether the project file asked for strict mode.</param>
    /// <param name="reads">The log of the files that were read before the project file failed, which the project keeps.</param>
    /// <returns>A project with errors; strict mode applies to its diagnostics as it does to a usable project.</returns>
    private static PrintMarkProject Failed(ProjectOverrides overrides, List<Diagnostic> diagnostics, bool rootStrict, FileReadLog? reads = null)
    {
        var strict = rootStrict || overrides.Strict == true;
        var spec = new DocumentSpec(
            MetaMap.Empty,
            [],
            new Dictionary<string, RunSpec>(),
            Theming.BuiltInTheme.Create(PageSize.Letter),
            new OutputSpec(null, overrides.Output),
            strict);

        // The file could not be read, so only the overrides of the host apply (the severity key of the file is not read)
        return new PrintMarkProject(spec, null, [], DocumentMetadata.ToPdfInfo(MetaMap.Empty), overrides.ThemeFiles, Settle(diagnostics, strict, overrides.Strict == true, SeverityPolicy.None, overrides.SeverityOverrides, null))
        {
            ReadLog = reads,
            HostSeverityOverrides = overrides.SeverityOverrides,
            HostStrict = overrides.Strict == true
        };
    }

    /// <summary>
    ///     Reads a text file through the scope, reporting a file that cannot be read.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path.</param>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <param name="what">Names the kind of file in the message.</param>
    /// <param name="notFoundHint">Gives text that is added to the message when the file is not found, or when a confined scope refuses it as outside the roots, or null for none.</param>
    /// <param name="place">
    ///     The file and line to report a problem at (the entry of a typed file in the project file), or <see langword="null"/> to
    ///     report it against the file itself.
    /// </param>
    /// <param name="readContent"><see langword="false"/> to only check that the file may be read, which returns an empty text.</param>
    /// <param name="reads">The log that receives the file when it exists (also when only checked), or <see langword="null"/> to record none.</param>
    /// <returns>The text, or null.</returns>
    private static string? ReadText(Scope scope, string path, List<Diagnostic> diagnostics, string what, Func<string, string?>? notFoundHint = null, (string Source, int? Line)? place = null, bool readContent = true, FileReadLog? reads = null)
    {
        var source = place?.Source ?? FsPathText(path);
        var line = place?.Line;
        try
        {
            if (!scope.TryFileExists(path, out var exists, out var decision))
            {
                // A confined scope refuses a name that the working folder resolves outside the roots; when the name is
                // really the base's doing (the file is beside the defaults file, inside the roots), say that instead.
                if (decision.Fault == PathFault.OutsideRoots && notFoundHint?.Invoke(path) is { } hint)
                {
                    diagnostics.Add(Problem($"{what} '{path}' was not found.{hint}", source, line));
                    return null;
                }

                diagnostics.Add(Problem($"{what} '{path}' cannot be read: {decision.Message}", source, line));
                return null;
            }

            if (!exists)
            {
                diagnostics.Add(Problem($"{what} '{path}' was not found.{notFoundHint?.Invoke(path)}", source, line));
                return null;
            }

            // The file exists and is about to be used, so it is one that an output must not replace (a picture file listed by
            // a part is only checked here and read when the figure is laid out, and is kept just the same)
            FileReadLog.Note(reads, scope, path);
            if (!readContent)
            {
                return string.Empty;
            }

            if (scope.TryReadAllBytes(path, out var bytes, out decision))
            {
                var decoded = TextDecoder.Decode(bytes);
                if (decoded.ToDiagnostic($"{what} '{path}'", source, place) is { } finding)
                {
                    diagnostics.Add(finding);
                }

                return decoded.Text;
            }

            diagnostics.Add(Problem($"{what} '{path}' cannot be read: {decision.Message}", source, line));
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(Problem($"{what} '{path}' cannot be read: {ex.Message}", source, line));
        }

        return null;
    }

    /// <summary>
    ///     Reads one file of a content part into a source: Markdown as text to parse, a code or text file as the content of a
    ///     listing, and a picture file as the content of a figure (checked here, read when the figure is laid out).
    /// </summary>
    /// <remarks>
    ///     The type is the one the entry writes (<c>as</c>), else the one of the extension of the file
    ///     (<see cref="FileKinds.Of"/>). A problem with a Markdown file is reported against the file, as it always was; a
    ///     problem with another file (it is missing or may not be read, <c>lines</c> is out of range) is reported at the
    ///     entry in the project file that lists it, which is where it is fixed.
    /// </remarks>
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="file">The path of the file.</param>
    /// <param name="entry">What the file list says about the file, or <see langword="null"/> for nothing.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="reads">The log that receives the file, or <see langword="null"/> to record none.</param>
    /// <returns>The source, or <see langword="null"/> when the file cannot be used (a problem was reported).</returns>
    private static MarkdownSource? ReadSource(Scope scope, ProjectFile model, string file, FileEntry? entry, List<Diagnostic> diagnostics, FileReadLog? reads = null)
    {
        var kind = entry?.Kind ?? FileKinds.Of(file);
        if (kind == FileKind.Markdown)
        {
            return ReadText(scope, file, diagnostics, "Input file", missing => PandocHint(scope, model, missing), reads: reads) is { } text
                ? new MarkdownSource(file, text)
                : null;
        }

        (string Source, int? Line)? place = entry is { Source: { } at } ? (at, entry.Line) : null;
        if (kind == FileKind.Figure)
        {
            return ReadText(scope, file, diagnostics, "Input file", null, place, readContent: false, reads: reads) is null ? null : FigureSource(file, entry);
        }

        if (ReadText(scope, file, diagnostics, "Input file", null, place, reads: reads) is not { } raw)
        {
            return null;
        }

        var normalized = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');
        var selection = LineSpec.Select(normalized, entry?.Lines);
        if (selection.Problem is { } problem)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ProjectFileProblem,
                $"The 'lines' of '{file}': {problem}",
                place?.Source ?? FsPathText(file),
                place?.Line));
        }

        var language = kind == FileKind.Code ? entry?.Language ?? FileKinds.LanguageOf(file) : null;
        var numbered = entry?.LineNumbers == true || entry?.Start is not null;
        var highlight = entry?.Highlight ?? [];
        CodeOptions? options = numbered || highlight.Count > 0 || entry?.Caption is not null || entry?.Label is not null
            ? new CodeOptions(null, numbered, entry?.Start ?? 1, highlight, null, entry?.Caption, entry?.Label)
            : null;
        return new MarkdownSource(file, raw) { Content = new ListingContent(selection.Text, language, selection.FirstLine, options) };
    }

    /// <summary>
    ///     Makes the source of a picture file: a figure whose picture is the file, looked for next to the source.
    /// </summary>
    /// <param name="file">The path of the file.</param>
    /// <param name="entry">What the file list says about the file, or <see langword="null"/> for nothing.</param>
    /// <returns>The source, with no text.</returns>
    private static MarkdownSource FigureSource(string file, FileEntry? entry)
    {
        var name = Path.GetFileName(file);
        var extension = FileKinds.ExtensionOf(name);
        List<KeyValuePair<string, string>>? options = entry?.Dpi is { } dpi && PictureRef.TakesDpi(extension)
            ? [new("dpi", dpi.ToString("R", System.Globalization.CultureInfo.InvariantCulture))]
            : null;
        var picture = new PictureRef(name, null, extension, null, entry?.Width, null, null, options);
        var alt = entry?.Alt ?? entry?.Caption ?? (extension.Length > 0 ? name[..^extension.Length] : name);
        return new MarkdownSource(file, string.Empty) { Content = new FigureContent(picture, alt, entry?.Caption, entry?.Label) };
    }

    /// <summary>
    ///     Expands the file entries of a content part, one entry at a time, to keep the order written.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="part">The part.</param>
    /// <param name="projectPath">The project file, for diagnostics; <see langword="null"/> for a list of Markdown files.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The files in document order, each with what the list says about the entry that gave it (<see langword="null"/> for nothing).</returns>
    private static List<(string File, FileEntry? Entry)> ExpandFiles(Scope scope, PartSpec part, string? projectPath, List<Diagnostic> diagnostics)
    {
        var files = new List<(string File, FileEntry? Entry)>();
        foreach (var entry in part.Sources)
        {
            var described = part.Entries?.GetValueOrDefault(entry);
            if (!ProjectPaths.IsPattern(entry))
            {
                files.Add((entry, described));
                continue;
            }

            try
            {
                var result = scope.Glob(PatternList.Of(entry), GlobOptions.Default);
                foreach (var problem in result.Diagnostics.Where(problem => problem.Kind != PathDiagnosticKind.NoMatch))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, problem.Message, projectPath, null));
                }

                // The file scope also reports an empty match (NoMatch); the one report with the part is the only one
                if (result.Matches.Count == 0)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning,
                        DiagnosticCodes.ProjectFileProblem,
                        $"The pattern '{entry}' of part '{part.Id}' matches no file.",
                        projectPath,
                        null));
                }

                files.AddRange(result.Matches.Select(match => (ScopePath(scope, match.FullPath), described)));
            }
            catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
            {
                diagnostics.Add(Problem($"The pattern '{entry}' cannot be expanded: {ex.Message}", projectPath));
            }
        }

        return files;
    }

    /// <summary>
    ///     Writes the full path of a glob match as a path relative to the base folder of the scope when it lies below it.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="fullPath">The full path of the match.</param>
    /// <returns>The scope-relative path with forward slashes, or the full path when it is outside the base folder.</returns>
    private static string ScopePath(Scope scope, string fullPath)
    {
        var relative = Path.GetRelativePath(scope.BaseDirectory, fullPath);

        // Outside means that the first segment is exactly '..' (a file name such as '..notes.md' is inside)
        var outside = relative == ".."
            || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relative);
        return FsPath.ToForwardSlashes(outside ? fullPath : relative);
    }

    /// <summary>
    ///     Layers the four levels of metadata.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="sources">The input files read.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="fallbackTitle">Receives the title to use for fields when the metadata has none.</param>
    /// <param name="place">Receives the place of the metadata (file and line) that a report of a missing field names.</param>
    /// <param name="reads">The log that receives every metadata file that is read, or <see langword="null"/> to record none.</param>
    /// <param name="cancellationToken">Cancels the layering: it is handed to the parser of the front matter, which checks it before each input file.</param>
    /// <param name="checkpoint">The test seam of the named checkpoints (see <see cref="CompileControl.Checkpoint"/>), or <see langword="null"/>.</param>
    /// <returns>The metadata.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    private static MetaMap LayerMetadata(
        Scope scope,
        ProjectFile model,
        IReadOnlyList<MarkdownSource> sources,
        ProjectOverrides overrides,
        List<Diagnostic> diagnostics,
        out string fallbackTitle,
        out SourcePlace? place,
        FileReadLog? reads,
        CancellationToken cancellationToken,
        Action<string>? checkpoint)
    {
        // Level 1: the front matter of the input files, in order; a broken block is a warning, the file still prints
        var parsed = MarkdownParser.Parse(sources, cancellationToken: cancellationToken, checkpoint: checkpoint);
        var levels = DocumentMetadata.FrontMatterLevels(parsed.FrontMatter, diagnostics);

        // Level 2: the metadata files, in order; each key keeps the file and the line it was written at
        foreach (var file in model.MetadataFiles)
        {
            if (ReadText(scope, file, diagnostics, "Metadata file", reads: reads) is { } text)
            {
                var root = YamlReader.Read(text, file, diagnostics);
                levels.Add(DocumentMetadata.FromRoot(root, diagnostics, DiagnosticSeverity.Error));
            }
        }

        // Level 3: the project itself; its language is metadata too, below anything written under 'metadata'
        if (model.Language is not null)
        {
            levels.Add(new MetaMap([new KeyValuePair<string, MetaValue>("language", new MetaScalar(model.Language, model.Path))]));
        }

        levels.Add(model.Metadata);
        var metadata = DocumentMetadata.Layer(levels);

        // Level 4: the command line, set path by path so that author.0.name reaches into a list of the lower levels;
        // an index that cannot be applied is a PM0037 warning and the override is ignored
        foreach (var (key, value) in overrides.Meta)
        {
            metadata = SetFromCommandLine(metadata, key, value, diagnostics, SourceOf(model.Path));
        }

        if (overrides.Title is not null)
        {
            metadata = metadata.With("title", new MetaScalar(overrides.Title) { Place = new SourcePlace(DocumentMetadata.TitleOption, null) });
        }

        if (overrides.Author is not null)
        {
            metadata = metadata.With("author", new MetaScalar(overrides.Author) { Place = new SourcePlace(DocumentMetadata.AuthorOption, null) });
        }

        fallbackTitle = FallbackTitle(parsed.Document, sources);
        string? option = null;
        if (overrides.Meta.Count > 0)
        {
            option = DocumentMetadata.MetaOption;
        }
        else if (overrides.Title is not null)
        {
            option = DocumentMetadata.TitleOption;
        }
        else if (overrides.Author is not null)
        {
            option = DocumentMetadata.AuthorOption;
        }
        place = DocumentMetadata.PlaceOfMetadata(model.Path, parsed.FrontMatter, sources, option);
        return metadata;
    }

    /// <summary>
    ///     Sets one command-line metadata value: an item of a list by index, an appended item, or a map key.
    /// </summary>
    /// <param name="metadata">The metadata so far.</param>
    /// <param name="key">The dotted path.</param>
    /// <param name="value">The value.</param>
    /// <param name="diagnostics">Receives an error when the path is malformed and a PM0037 warning when an index cannot be applied.</param>
    /// <param name="source">The project file, for diagnostics; <see langword="null"/> for a list of Markdown files, which has no project file.</param>
    /// <returns>The changed metadata, or the metadata unchanged when the override is refused.</returns>
    private static MetaMap SetFromCommandLine(MetaMap metadata, string key, string value, List<Diagnostic> diagnostics, string? source)
    {
        try
        {
            if (metadata.TryWith(key, new MetaScalar(value) { Place = new SourcePlace(DocumentMetadata.MetaOption, null) }, out var changed, out var reason))
            {
                return changed;
            }

            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.MetaOverrideIgnored,
                $"The metadata override '{key}' was ignored: {reason}. The metadata is unchanged.",
                source,
                null));
            return metadata;
        }
        catch (ArgumentException ex)
        {
            diagnostics.Add(Problem($"The metadata key '{key}' is not valid: {ex.Message}", source));
            return metadata;
        }
    }

    /// <summary>
    ///     Chooses the title that fields use when the metadata has none: the first level-1 heading, else the first file name.
    /// </summary>
    /// <param name="document">The parsed document.</param>
    /// <param name="sources">The input files.</param>
    /// <returns>The title, possibly empty.</returns>
    private static string FallbackTitle(Document document, IReadOnlyList<MarkdownSource> sources)
    {
        var heading = document.Blocks.OfType<Heading>().FirstOrDefault(block => block.Level == 1);
        if (heading is not null)
        {
            var text = string.Join(' ', InlineText.ToTitleText(heading.Content).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (text.Length > 0)
            {
                return text;
            }
        }

        return sources.Count == 0 ? string.Empty : Path.GetFileNameWithoutExtension(sources[0].Name);
    }

    /// <summary>
    ///     Works out the output path.
    /// </summary>
    /// <remarks>
    ///     The path is the literal <see cref="ProjectOverrides.Output"/>, else the template of the project expanded from the
    ///     layered metadata and joined to the output directory when there is one, else to the folder of the project file. A
    ///     project without a template has no file name: with an output directory that is an error (no name is invented), and
    ///     without one there is no path. The folder is chosen by the host and is not checked here: the scope that writes
    ///     the file decides whether it may be written.
    /// </remarks>
    /// <param name="examiner">
    ///     The scope that examines the output path for a collision with a file that the document reads: the host scope when
    ///     there is one (the output of the host is a host path), else the scope of the project.
    /// </param>
    /// <param name="model">The project.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="theme">The theme, for its constants.</param>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title to use for fields when the metadata has none.</param>
    /// <param name="sources">The input files.</param>
    /// <param name="strict">Whether strict mode applies (a field of the output without a value is an error either way).</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="metadataPlace">The place of the metadata of the document, for the reports of the other templates.</param>
    /// <returns>The path, or null when there is none or it is unusable.</returns>
    private static string? ResolveOutput(
        Scope examiner,
        ProjectFile model,
        ProjectOverrides overrides,
        Theme theme,
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyList<MarkdownSource> sources,
        bool strict,
        List<Diagnostic> diagnostics,
        SourcePlace? metadataPlace)
    {
        // The command line is taken literally: the user wrote the path, and the scope decides whether it is allowed (the
        // compiler and the host compare it with the files that the document reads before they write it)
        if (overrides.Output is not null)
        {
            return overrides.Output;
        }

        // A project without 'output' has no file name and none is invented; a folder needs a name to put in it
        var directory = overrides.OutputDirectory;
        var template = model.Output;
        if (template is null)
        {
            if (directory is not null)
            {
                diagnostics.Add(Problem(
                    $"The output folder '{directory}' needs a file name, and the project has no 'output': set 'output' in the project, or use an exact output file (--output) instead of an output folder (--output-dir).",
                    SourceOf(model.Path)));
            }

            return null;
        }

        if (!IsSafeTemplate(template))
        {
            diagnostics.Add(Problem(
                $"The output '{template}' must be a relative path without '..'; it is written relative to the {(directory is null ? "project folder" : "output directory")}.",
                SourceOf(model.Path)));
            return null;
        }

        // 'title' falls back to the first heading, then the first file name
        var fieldValues = DocumentMetadata.TextOf(metadata, "title") is null && fallbackTitle.Length > 0
            ? metadata.With("title", new MetaScalar(fallbackTitle))
            : metadata;
        var errorsBefore = diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);

        // The output path decides where the file is written, so a field of it without a value is an error (strict or not),
        // never PM0015: it would leave a name such as '.pdf' that hides a file or replaces one that is there
        var missing = new List<(string Name, bool IsConstant)>();
        var expansion = new List<Diagnostic>();
        var expanded = FieldTemplate.Expand(
            template,
            new FieldContext(fieldValues, null, strict, theme.Constants) { MetadataPlace = metadataPlace, MissingFields = missing },
            expansion,
            SourceOf(model.Path),
            model.OutputLine,
            SanitizeFileNamePart);
        diagnostics.AddRange(expansion.Where(d => d.Code != DiagnosticCodes.MissingField));
        foreach (var (name, isConstant) in missing.Distinct())
        {
            var what = isConstant ? $"the theme constant '{{{name}}}', which is not defined" : $"the field '{{{name}}}', which has no value";
            diagnostics.Add(Problem(
                $"The output file name '{template}' needs {what}, so no file name can be made and nothing is written; give it a value in the metadata or write '{{{name}|default}}' in the output. This is an error also without strict mode: the output decides where the file is written.",
                SourceOf(model.Path),
                model.OutputLine));
        }

        if (diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) > errorsBefore)
        {
            return null;
        }

        if (expanded.Length == 0 || expanded.EndsWith('/') || expanded.EndsWith('\\'))
        {
            diagnostics.Add(Problem(
                $"The output file name '{template}' expands to '{expanded}', which names no file; nothing is written.",
                SourceOf(model.Path),
                model.OutputLine));
            return null;
        }

        string path;
        try
        {
            path = FsPath.ToForwardSlashes(FsPath.Normalize(FsPath.Join(directory ?? model.Folder, expanded)));
        }
        catch (PathException ex)
        {
            diagnostics.Add(Problem(
                directory is null
                    ? $"The output '{template}' expands to an invalid path: {ex.Message}"
                    : $"The output '{template}' in the output directory '{directory}' is an invalid path: {ex.Message}",
                SourceOf(model.Path)));
            return null;
        }

        // The early diagnostic: an output that is also an input file is reported when the project is loaded. The decision that
        // protects every file that the run reads (and not only the inputs) is made when the output is replaced
        var resolved = IdentityKey(examiner, path);
        if (sources.Any(source => PathIdentity.Comparer.Equals(IdentityKey(examiner, source.Name), resolved)))
        {
            diagnostics.Add(Problem($"The output file '{path}' is also an input file.", SourceOf(model.Path)));
            return null;
        }

        return path;
    }

    /// <summary>
    ///     Tests whether an output template text is relative and free of parent-folder segments.
    /// </summary>
    /// <param name="template">The template text.</param>
    /// <returns><see langword="true"/> when the text is safe to join to the project folder.</returns>
    private static bool IsSafeTemplate(string template)
    {
        if (Path.IsPathRooted(template) || template.StartsWith('/') || template.StartsWith('\\') || template.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        return !template.Replace('\\', '/').Split('/').Contains("..");
    }

    /// <summary>
    ///     Settles the severities of the diagnostics of loading: strict mode, then the per-code overrides of the content and
    ///     of the host, with the strict mode of the host as the floor of the content.
    /// </summary>
    /// <remarks>
    ///     Strict mode and the overrides are decided together, per diagnostic, from the severity that the stage reported (see
    ///     <see cref="SeverityPolicy.Settle"/>): a code that the host names gets the host's level, except an error of loading,
    ///     which is never lowered (the project is not compiled, and the error may stand for a model that is missing); a code
    ///     that only the project file names gets that level, but not below what the strict mode of the host makes it, and
    ///     not below an error of loading. A load warning or note that is raised to an error makes the project have errors.
    /// </remarks>
    /// <param name="diagnostics">The diagnostics of loading, as the stages reported them.</param>
    /// <param name="strict">Whether strict mode applies (the project asks for it, or the host does).</param>
    /// <param name="hostStrict">Whether the host asks for strict mode, which is the floor of the project file.</param>
    /// <param name="content">The severity overrides of the project file.</param>
    /// <param name="host">The severity overrides of the host.</param>
    /// <param name="source">The project file that the overrides of the content come from, for the report of a refusal.</param>
    /// <returns>The diagnostics with the final severities, in the same order, and the reports of refused lowering.</returns>
    private static List<Diagnostic> Settle(List<Diagnostic> diagnostics, bool strict, bool hostStrict, IReadOnlyDictionary<string, DiagnosticSeverity> content, IReadOnlyDictionary<string, DiagnosticSeverity> host, string? source) =>
        SeverityPolicy.Settle(diagnostics, StrictLevel, strict, hostStrict, content, host, loadStage: true, source);

    /// <summary>
    ///     Gives the severity that strict mode makes of a diagnostic of loading: a warning is an error.
    /// </summary>
    /// <param name="diagnostic">The diagnostic, as the stage reported it.</param>
    /// <returns>Error for a warning; the severity as it is for Info and Error, and for PM0015 (a missing field is information,
    /// and a warning in strict mode, never an error; the one field without a value that is an error is a field of the output
    /// path, which is reported as PM0012 and not as PM0015).</returns>
    private static DiagnosticSeverity StrictLevel(Diagnostic diagnostic) =>
        diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Code != DiagnosticCodes.MissingField
            ? DiagnosticSeverity.Error
            : diagnostic.Severity;

    /// <summary>
    ///     Creates a PM0012 error.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="source">The file, or null when there is none.</param>
    /// <param name="line">The line, or null.</param>
    /// <returns>The diagnostic.</returns>
    private static Diagnostic Problem(string message, string? source, int? line = null) =>
        new(DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, message, source, line);

    /// <summary>
    ///     Gives the source for the diagnostics about the project as a whole: the project file, or
    ///     <see langword="null"/> for a list of Markdown files, whose model has an empty path (a diagnostic never has an
    ///     empty source).
    /// </summary>
    /// <param name="projectPath">The path of the project file, empty for a list of Markdown files.</param>
    /// <returns>The path, or <see langword="null"/> when it is empty.</returns>
    private static string? SourceOf(string projectPath) => projectPath.Length == 0 ? null : projectPath;

    /// <summary>
    ///     Writes a path with forward slashes, for names in diagnostics.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The path with forward slashes.</returns>
    private static string FsPathText(string path) => FsPath.ToForwardSlashes(path);
}
