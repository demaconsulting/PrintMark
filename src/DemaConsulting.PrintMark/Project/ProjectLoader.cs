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
///         any other file is read as Pandoc defaults (<see cref="PandocImport"/>).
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
///         project file and may not be one of the inputs.
///     </para>
///     <para>
///         <b>Strict.</b> When the project or the overrides ask for it, every Warning becomes an Error; Info stays Info.
///     </para>
///     <para>
///         <b>Theme.</b> The theme is layered here (see <see cref="ThemeLayers"/>): the built-in theme, the theme files
///         of the project, the command-line theme files, the heading numbering of the project, and the <c>overrides</c>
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
    /// <returns>The project; check <see cref="PrintMarkProject.HasErrors"/>.</returns>
    public static PrintMarkProject Load(Scope scope, string path, ProjectOverrides overrides)
    {
        var diagnostics = new List<Diagnostic>();
        var model = ReadModel(scope, path, diagnostics);
        return model is null ? Failed(overrides, diagnostics) : Build(scope, model, overrides, diagnostics);
    }

    /// <summary>
    ///     Loads a project that is a list of Markdown files with no project file.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="files">The Markdown files in document order.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <returns>The project; check <see cref="PrintMarkProject.HasErrors"/>.</returns>
    public static PrintMarkProject LoadFiles(Scope scope, IReadOnlyList<string> files, ProjectOverrides overrides)
    {
        var part = new PartSpec(ProjectFile.ShorthandPartId, PartKind.Content, null, null, PartStart.Any, ProjectFile.DefaultRun, false, files.Select(FsPathText).ToList());
        var runs = new Dictionary<string, RunSpec> { [ProjectFile.DefaultRun] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count) };
        var model = new ProjectFile(
            string.Empty, string.Empty, null, null, [], MetaMap.Empty, [], null, [], false, runs, null, false, [part]);
        return Build(scope, model, overrides, []);
    }

    private static PrintMarkProject Build(Scope scope, ProjectFile model, ProjectOverrides overrides, List<Diagnostic> diagnostics)
    {
        var strict = model.Strict || overrides.Strict == true;

        // Expand the parts to files and read them all, in document order
        var parts = new List<PartSpec>();
        var sources = new List<MarkdownSource>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in model.Parts)
        {
            if (part.Kind != PartKind.Content)
            {
                // Reported when the project was read; not laid out yet
                parts.Add(part);
                continue;
            }

            var files = ExpandFiles(scope, part, model.Path, diagnostics);
            var accepted = new List<string>();
            foreach (var file in files)
            {
                if (!seen.Add(scope.Resolve(file)))
                {
                    diagnostics.Add(Problem($"The input file '{file}' is listed more than once.", model.Path));
                }
                else if (ReadText(scope, file, diagnostics, "Input file") is { } text)
                {
                    accepted.Add(file);
                    sources.Add(new MarkdownSource(file, text));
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
            diagnostics.Add(Problem("The project has no input files.", model.Path));
        }

        var metadata = LayerMetadata(scope, model, sources, overrides, diagnostics, out var fallbackTitle);
        var info = DocumentMetadata.ToPdfInfo(metadata);
        if (info.Language is not null && !PrintMarkCompiler.IsLanguageTag(info.Language))
        {
            diagnostics.Add(Problem($"'{info.Language}' is not a language tag such as 'en-US'.", model.Path));
        }

        var theme = BuildTheme(scope, model, overrides, diagnostics, out var themeTree);
        var customFonts = CustomFonts.Load(theme.Fonts.Values, scope, diagnostics);
        var images = new ImageLibrary(scope, model.ResourcePath);
        foreach (var source in theme.Templates.Values
                     .SelectMany(template => template.Layers.OfType<ImageLayer>())
                     .Select(layer => layer.Src)
                     .Where(source => !source.Contains('{', StringComparison.Ordinal))
                     .Distinct(StringComparer.Ordinal))
        {
            // Read now, while the scope is certainly open; a problem is reported when a page uses the layer
            images.TryGet(source, out _, out _);
        }

        var outputPath = ResolveOutput(scope, model, overrides, metadata, fallbackTitle, sources, strict, diagnostics);

        var themeFiles = model.ThemeFiles.Concat(overrides.ThemeFiles).ToList();
        var spec = new DocumentSpec(
            metadata,
            parts,
            model.Runs,
            theme,
            new OutputSpec(model.Output, outputPath),
            strict);

        var attachments = LoadAttachments(scope, model, themeFiles, diagnostics);
        return new PrintMarkProject(spec, model, sources, info, themeFiles, ApplyStrict(diagnostics, strict), themeTree, customFonts, images, scope)
        {
            Attachments = attachments
        };
    }

    /// <summary>
    ///     Reads the files that the <c>attachments</c> of the project embed besides the Markdown sources: the project file and
    ///     the theme files, and the extra files. A file that cannot be read is an error.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="themeFiles">The theme files that were applied.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The files to embed, with unique names.</returns>
    private static List<AttachmentFile> LoadAttachments(Scope scope, ProjectFile model, IReadOnlyList<string> themeFiles, List<Diagnostic> diagnostics)
    {
        var result = new List<AttachmentFile>();
        if (model.Attachments is not { } spec)
        {
            return result;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        void Add(string path, string? name, string? description, string? mediaType, PdfAssociatedFileRelationship relationship)
        {
            if (ReadBytes(scope, path, diagnostics) is not { } bytes)
            {
                return;
            }

            var attachmentName = AttachmentName(scope, name ?? path);
            if (!names.Add(attachmentName))
            {
                diagnostics.Add(Problem($"The attachment name '{attachmentName}' is used more than once.", model.Path));
                return;
            }

            result.Add(new AttachmentFile(attachmentName, bytes, mediaType ?? AttachmentFile.MediaTypeOf(attachmentName), description, relationship));
        }

        if (spec.ProjectFiles)
        {
            if (model.Path.Length > 0)
            {
                Add(model.Path, null, "The project file", null, spec.Relationship);
            }

            foreach (var file in themeFiles)
            {
                Add(file, null, "A theme file", null, spec.Relationship);
            }
        }

        foreach (var file in spec.Files)
        {
            Add(file.Path, file.Name, file.Description, file.MediaType, file.Relationship ?? PdfAssociatedFileRelationship.Supplement);
        }

        return result;
    }

    /// <summary>
    ///     Makes the name of an attachment from a path: relative to the base folder of the scope with forward slashes, or just
    ///     the file name for a path outside it.
    /// </summary>
    private static string AttachmentName(Scope scope, string path)
    {
        var relative = Path.GetRelativePath(scope.BaseDirectory, scope.Resolve(path));
        var name = relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? Path.GetFileName(path) : relative;
        return FsPath.ToForwardSlashes(name);
    }

    /// <summary>
    ///     Reads a binary file through the scope, reporting a file that cannot be read.
    /// </summary>
    private static byte[]? ReadBytes(Scope scope, string path, List<Diagnostic> diagnostics)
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
    ///     Layers the theme of the project: the built-in theme, the theme files of the project, the theme files of the
    ///     command line, the heading numbering of the project, and the <c>overrides</c> of the project (levels 1 to 4 of
    ///     the precedence; the compiler adds the command-line options as level 5).
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="tree">Receives the merged tree.</param>
    /// <returns>The theme typed from the merged tree.</returns>
    private static Theme BuildTheme(Scope scope, ProjectFile model, ProjectOverrides overrides, List<Diagnostic> diagnostics, out YamlMap tree)
    {
        var layers = new List<YamlMap?> { ThemeLayers.BuiltIn() };
        foreach (var file in model.ThemeFiles.Concat(overrides.ThemeFiles))
        {
            layers.Add(ThemeLayers.LoadFile(scope, file, model.ResourcePath, diagnostics));
        }

        if (model.NumberHeadings)
        {
            layers.Add(ThemeLayers.HeadingNumbers(model.Path, model.HeadingDepth));
        }

        layers.Add(model.Overrides as YamlMap);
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
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path of the project file.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The model, or null when the file is unusable.</returns>
    private static ProjectFile? ReadModel(Scope scope, string path, List<Diagnostic> diagnostics)
    {
        var name = FsPathText(path);
        if (ReadText(scope, path, diagnostics, "Project file") is not { } text)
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

        return map.Find("printmark") is not null
            ? ProjectFile.Parse(map, name, diagnostics)
            : PandocImport.Parse(map, name, diagnostics);
    }

    /// <summary>
    ///     Creates the project that results when the project file itself cannot be used.
    /// </summary>
    /// <param name="overrides">The overrides.</param>
    /// <param name="diagnostics">The diagnostics found.</param>
    /// <returns>A project with errors.</returns>
    private static PrintMarkProject Failed(ProjectOverrides overrides, List<Diagnostic> diagnostics)
    {
        var spec = new DocumentSpec(
            MetaMap.Empty,
            [],
            new Dictionary<string, RunSpec>(),
            Theming.BuiltInTheme.Create(PageSize.Letter),
            new OutputSpec(null, overrides.Output),
            overrides.Strict == true);
        return new PrintMarkProject(spec, null, [], DocumentMetadata.ToPdfInfo(MetaMap.Empty), overrides.ThemeFiles, diagnostics);
    }

    /// <summary>
    ///     Reads a text file through the scope, reporting a file that cannot be read.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="path">The path.</param>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <param name="what">Names the kind of file in the message.</param>
    /// <returns>The text, or null.</returns>
    private static string? ReadText(Scope scope, string path, List<Diagnostic> diagnostics, string what)
    {
        try
        {
            if (!scope.TryFileExists(path, out var exists, out var decision))
            {
                diagnostics.Add(Problem($"{what} '{path}' cannot be read: {decision.Message}", FsPathText(path)));
                return null;
            }

            if (!exists)
            {
                diagnostics.Add(Problem($"{what} '{path}' was not found.", FsPathText(path)));
                return null;
            }

            if (scope.TryReadAllText(path, out var text, out decision))
            {
                return text;
            }

            diagnostics.Add(Problem($"{what} '{path}' cannot be read: {decision.Message}", FsPathText(path)));
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(Problem($"{what} '{path}' cannot be read: {ex.Message}", FsPathText(path)));
        }

        return null;
    }

    /// <summary>
    ///     Expands the file entries of a content part, one entry at a time, to keep the order written.
    /// </summary>
    /// <param name="scope">The file scope.</param>
    /// <param name="part">The part.</param>
    /// <param name="projectPath">The project file, for diagnostics.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The files in document order.</returns>
    private static List<string> ExpandFiles(Scope scope, PartSpec part, string projectPath, List<Diagnostic> diagnostics)
    {
        var files = new List<string>();
        foreach (var entry in part.Sources)
        {
            if (!ProjectPaths.IsPattern(entry))
            {
                files.Add(entry);
                continue;
            }

            try
            {
                var result = scope.Glob(PatternList.Of(entry), GlobOptions.Default);
                foreach (var problem in result.Diagnostics)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, problem.Message, projectPath, null));
                }

                if (result.Matches.Count == 0)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning,
                        DiagnosticCodes.ProjectFileProblem,
                        $"The pattern '{entry}' of part '{part.Id}' matches no file.",
                        projectPath,
                        null));
                }

                files.AddRange(result.Matches.Select(match => ScopePath(scope, match.FullPath)));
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
        return FsPath.ToForwardSlashes(relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? fullPath : relative);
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
    /// <returns>The metadata.</returns>
    private static MetaMap LayerMetadata(
        Scope scope,
        ProjectFile model,
        IReadOnlyList<MarkdownSource> sources,
        ProjectOverrides overrides,
        List<Diagnostic> diagnostics,
        out string fallbackTitle)
    {
        var levels = new List<MetaMap>();

        // Level 1: the front matter of the input files, in order; a broken block is a warning, the file still prints
        var parsed = MarkdownParser.Parse(sources);
        foreach (var front in parsed.FrontMatter)
        {
            var root = YamlReader.Read(front.Text, front.Source, diagnostics, front.LineOffset, DiagnosticSeverity.Warning);
            levels.Add(DocumentMetadata.FromRoot(root, diagnostics, DiagnosticSeverity.Warning));
        }

        // Level 2: the metadata files, in order
        foreach (var file in model.MetadataFiles)
        {
            if (ReadText(scope, file, diagnostics, "Metadata file") is { } text)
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

        // Level 4: the command line, set path by path so that author.0.name reaches into a list of the lower levels
        foreach (var (key, value) in overrides.Meta)
        {
            metadata = SetFromCommandLine(metadata, key, value, diagnostics, model.Path);
        }

        if (overrides.Title is not null)
        {
            metadata = metadata.With("title", new MetaScalar(overrides.Title));
        }

        if (overrides.Author is not null)
        {
            metadata = metadata.With("author", new MetaScalar(overrides.Author));
        }

        fallbackTitle = FallbackTitle(parsed.Document, sources);
        return metadata;
    }

    /// <summary>
    ///     Sets one command-line metadata value.
    /// </summary>
    /// <param name="metadata">The metadata so far.</param>
    /// <param name="key">The dotted path.</param>
    /// <param name="value">The value.</param>
    /// <param name="diagnostics">Receives a problem when the path is malformed.</param>
    /// <param name="source">The project file, for diagnostics.</param>
    /// <returns>The changed metadata.</returns>
    private static MetaMap SetFromCommandLine(MetaMap metadata, string key, string value, List<Diagnostic> diagnostics, string source)
    {
        try
        {
            return metadata.With(key, new MetaScalar(value));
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
            var text = string.Join(' ', InlineText.ToPlainText(heading.Content).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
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
    /// <param name="scope">The file scope.</param>
    /// <param name="model">The project.</param>
    /// <param name="overrides">The command-line overrides.</param>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="fallbackTitle">The title to use for fields when the metadata has none.</param>
    /// <param name="sources">The input files.</param>
    /// <param name="strict">Whether a missing field is a warning.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <returns>The path, or null when there is none or it is unusable.</returns>
    private static string? ResolveOutput(
        Scope scope,
        ProjectFile model,
        ProjectOverrides overrides,
        MetaMap metadata,
        string fallbackTitle,
        IReadOnlyList<MarkdownSource> sources,
        bool strict,
        List<Diagnostic> diagnostics)
    {
        // The command line is taken literally: the user wrote the path, and the scope decides whether it is allowed
        if (overrides.Output is not null)
        {
            return overrides.Output;
        }

        if (model.Output is null)
        {
            return null;
        }

        if (!IsSafeTemplate(model.Output))
        {
            diagnostics.Add(Problem(
                $"The output '{model.Output}' must be a relative path without '..'; it is written relative to the project folder.",
                model.Path));
            return null;
        }

        // 'title' falls back to the first heading, then the first file name
        var fieldValues = DocumentMetadata.TextOf(metadata, "title") is null && fallbackTitle.Length > 0
            ? metadata.With("title", new MetaScalar(fallbackTitle))
            : metadata;
        var errorsBefore = diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);
        var expanded = FieldTemplate.Expand(
            model.Output, new FieldContext(fieldValues, null, strict), diagnostics, model.Path, null, SanitizeFileNamePart);
        if (diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) > errorsBefore)
        {
            return null;
        }

        string path;
        try
        {
            path = FsPath.ToForwardSlashes(FsPath.Normalize(FsPath.Join(model.Folder, expanded)));
        }
        catch (PathException ex)
        {
            diagnostics.Add(Problem($"The output '{model.Output}' expands to an invalid path: {ex.Message}", model.Path));
            return null;
        }

        var resolved = scope.Resolve(path);
        if (sources.Any(source => string.Equals(scope.Resolve(source.Name), resolved, StringComparison.OrdinalIgnoreCase)))
        {
            diagnostics.Add(Problem($"The output file '{path}' is also an input file.", model.Path));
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
    ///     Turns warnings into errors in strict mode.
    /// </summary>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="strict">Whether strict mode applies.</param>
    /// <returns>The diagnostics; Info is never changed.</returns>
    private static List<Diagnostic> ApplyStrict(List<Diagnostic> diagnostics, bool strict) =>
        strict
            ? diagnostics.Select(d => d.Severity == DiagnosticSeverity.Warning ? d with { Severity = DiagnosticSeverity.Error } : d).ToList()
            : diagnostics;

    /// <summary>
    ///     Creates a PM0012 error.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="source">The file.</param>
    /// <param name="line">The line, or null.</param>
    /// <returns>The diagnostic.</returns>
    private static Diagnostic Problem(string message, string source, int? line = null) =>
        new(DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, message, source, line);

    /// <summary>
    ///     Writes a path with forward slashes, for names in diagnostics.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The path with forward slashes.</returns>
    private static string FsPathText(string path) => FsPath.ToForwardSlashes(path);
}
