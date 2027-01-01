using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A document project that was loaded from a <c>printmark.yaml</c> project file or a Pandoc defaults file: the
///     input files, the layered metadata, the resolved output path, and the diagnostics of loading.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Load(Scope, string, ProjectOverrides?)"/> reads everything (the project file, the metadata files, and every input file) through the
///         file scope, so a project that is loaded can be compiled with
///         <see cref="PrintMarkCompiler.Compile(PrintMarkProject, System.IO.Stream)"/> without writing a file; the
///         picture files of the Markdown are still read, through the same scope, while the project is compiled. Problems
///         with the contents of files (a bad key, a missing input) are reported in <see cref="Diagnostics"/>, never
///         thrown; check <see cref="HasErrors"/> before compiling.
///     </para>
///     <para>
///         A project file is native when it has the top-level key <c>printmark</c>; anything else is read as Pandoc
///         defaults (an imported <c>definition.yaml</c>, whose paths start at the base folder of the scope; the help
///         cards <c>project/schema</c> and <c>project/pandoc</c> list the keys that each form reads).
///         <see cref="LoadFiles(Scope, IReadOnlyList{string}, ProjectOverrides?)"/> builds a project from plain Markdown files, without a project file. A project is
///         immutable and safe to share between threads, and it can be compiled any number of times. A project cannot be
///         read from text: it is built around the path of its file, and the files that it names are read through the
///         scope, so a host that generates a project file writes it into the folder of its scope. Every <c>Load</c> overload has a
///         twin that takes a <see cref="CancellationToken"/> (after the overrides, which are then required: pass
///         <see langword="null"/> for none) and stops the load with an <see cref="OperationCanceledException"/>; the overloads
///         without a token are unchanged from earlier versions, so a program built against an earlier version keeps working.
///     </para>
/// </remarks>
public sealed class PrintMarkProject
{
    private readonly IReadOnlyList<Diagnostic> _diagnostics;

    private readonly IReadOnlyList<string> _inputFiles;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PrintMarkProject"/> class.
    /// </summary>
    /// <param name="spec">The document specification.</param>
    /// <param name="file">The project model, or null when the file could not be read.</param>
    /// <param name="sources">The input files read, in order.</param>
    /// <param name="info">The PDF information from the metadata.</param>
    /// <param name="themeFiles">The theme files: those of the project, then those of the overrides.</param>
    /// <param name="diagnostics">The diagnostics of loading.</param>
    /// <param name="themeTree">The merged theme tree, or null.</param>
    /// <param name="customFonts">The loaded custom fonts, or null for none.</param>
    /// <param name="images">The images that the layers draw, or null for none.</param>
    /// <param name="linkScope">The scope that links between the input files are resolved through, or null.</param>
    internal PrintMarkProject(
        DocumentSpec spec,
        ProjectFile? file,
        IReadOnlyList<MarkdownSource> sources,
        PdfInfo info,
        IReadOnlyList<string> themeFiles,
        IReadOnlyList<Diagnostic> diagnostics,
        YamlMap? themeTree = null,
        CustomFonts? customFonts = null,
        ImageLibrary? images = null,
        Scope? linkScope = null)
    {
        Spec = spec;
        Model = file;
        Sources = sources;
        Info = info;
        ThemeFiles = themeFiles;
        ThemeTree = themeTree;
        LinkScope = linkScope;
        CustomFonts = customFonts ?? Layout.CustomFonts.None;
        Images = images ?? ImageLibrary.None;
        _diagnostics = diagnostics.ToList().AsReadOnly();
        _inputFiles = sources.Select(source => source.Name).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Gets the merged theme tree of the project (the built-in theme, the theme files, the command-line theme files,
    ///     and the overrides), or <see langword="null"/> when the project could not be loaded. The compiler adds the
    ///     command-line scalar options on top and types the result.
    /// </summary>
    internal YamlMap? ThemeTree { get; }

    /// <summary>
    ///     Gets the project file, theme files, and extra files that the project embeds besides the Markdown sources.
    /// </summary>
    internal IReadOnlyList<AttachmentFile> Attachments { get; init; } = [];

    /// <summary>
    ///     Gets the place of the metadata of the document (the project file at its <c>metadata</c> key, or the front matter
    ///     of the first source), which a report of a field with no value names as its file and line; or <see langword="null"/>.
    /// </summary>
    internal SourcePlace? MetadataPlace { get; init; }

    /// <summary>
    ///     Gets the custom fonts that the theme defines, loaded when the project was loaded.
    /// </summary>
    internal CustomFonts CustomFonts { get; }

    /// <summary>
    ///     Gets the images that the layers of the theme draw.
    /// </summary>
    internal ImageLibrary Images { get; }

    /// <summary>
    ///     Gets the file scope that links between the input files are resolved through, or <see langword="null"/> when
    ///     the project was not loaded from files.
    /// </summary>
    internal Scope? LinkScope { get; }

    /// <summary>
    ///     Gets the diagnostics found while loading, in the order found (after the strict-mode conversion).
    /// </summary>
    /// <remarks>
    ///     The problems and notes of loading; empty when there are none. Strict mode has already turned warnings into
    ///     errors here, and the per-code severity overrides (the <c>severity</c> key of the project file, which cannot lower a
    ///     code below what the strict mode of the host makes it, and <see cref="ProjectOverrides.SeverityOverrides"/>, which
    ///     can) have already replaced the severity of the codes they name, so
    ///     <see cref="HasErrors"/> follows the final severity.
    /// </remarks>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>
    ///     Gets a value indicating whether loading found an error; such a project cannot be compiled.
    /// </summary>
    public bool HasErrors => _diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>
    ///     Gets the layered document metadata.
    /// </summary>
    /// <remarks>
    ///     The metadata after every level was applied (front matter of the input files, metadata files, the inline
    ///     <c>metadata</c> of the project, and the <see cref="ProjectOverrides"/>), so a host can read what a document will
    ///     say before it compiles. Read a value with <see cref="MetaValue.TryGet"/>, for example <c>title</c> or
    ///     <c>approver.0.name</c>.
    /// </remarks>
    public MetaMap Metadata => Spec.Metadata;

    /// <summary>
    ///     Gets the output path: the literal override when one was given, else the expanded <c>output</c> of the project
    ///     joined to its folder (or to <see cref="ProjectOverrides.OutputDirectory"/> when that is set), else
    ///     <see langword="null"/>.
    /// </summary>
    /// <remarks>
    ///     The path as a path of the file scope, or <see langword="null"/> when neither <see cref="ProjectOverrides.Output"/>,
    ///     <see cref="ProjectOverrides.OutputDirectory"/>, nor the project names one (then <see cref="PrintMarkCompiler"/>
    ///     needs an explicit path or a stream). With an output directory the path starts with that folder as it was written.
    /// </remarks>
    public string? ResolvedOutputPath => Spec.Output.Path;

    /// <summary>
    ///     Gets the input files, as paths for the file scope, in document order.
    /// </summary>
    /// <remarks>
    ///     The Markdown files of the content parts after patterns were expanded, in the order in which they are compiled.
    /// </remarks>
    public IReadOnlyList<string> InputFiles => _inputFiles;

    /// <summary>
    ///     Gets the files that configure the document and that loading read besides the Markdown files: informational.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The paths as the load used them (paths of the file scope, relative to its base folder unless they are rooted):
    ///         the project file (the root file that was loaded, and the native project file that a Pandoc defaults file
    ///         names), every theme file of the project and of <see cref="ProjectOverrides.ThemeFiles"/>, every theme made
    ///         with <see cref="ThemeSource.FromHostFile"/>, and each file that those themes extend (<c>extends</c>, however
    ///         deep). A path is listed once under the spelling that was used first, and also when its file could not be read.
    ///         A theme that was given as text, a font, an image, and a metadata file are not listed.
    ///     </para>
    ///     <para>
    ///         The list is informational. It is not the way to protect files from an output: pass a
    ///         <see cref="FileReadLog"/> in <see cref="ProjectOverrides.ReadLog"/>, which records every file that the run
    ///         reads, by file identity. Two spellings of one file (a link, a hard link, a letter-case variant) are not merged
    ///         here.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<string> ConfigurationFiles { get; init; } = [];

    /// <summary>
    ///     Gets the log of the files that loading the project read, which the compilation of the project goes on filling.
    /// </summary>
    internal FileReadLog? ReadLog { get; init; }

    /// <summary>
    ///     Gets the document specification.
    /// </summary>
    internal DocumentSpec Spec { get; }

    /// <summary>
    ///     Gets the project model (the theme files, the overrides node tree, the resource path, ...), or null when the
    ///     file could not be read.
    /// </summary>
    internal ProjectFile? Model { get; }

    /// <summary>
    ///     Gets the input files that were read.
    /// </summary>
    internal IReadOnlyList<MarkdownSource> Sources { get; }

    /// <summary>
    ///     Gets the PDF information derived from the metadata.
    /// </summary>
    internal PdfInfo Info { get; }

    /// <summary>
    ///     Gets the theme files that were applied in order: those of the project, then those of the command line.
    /// </summary>
    internal IReadOnlyList<string> ThemeFiles { get; }

    /// <summary>
    ///     Gets the severity overrides that the file of the project asks for (its <c>severity</c> key): content, which ranks
    ///     below the host and cannot lower a code below the floor of the host's strict mode. The compilation applies them to
    ///     its own diagnostics, as the load applied them to the diagnostics of loading.
    /// </summary>
    internal IReadOnlyDictionary<string, DiagnosticSeverity> ContentSeverityOverrides { get; init; } = SeverityPolicy.None;

    /// <summary>
    ///     Gets the severity overrides that the host gave when it loaded the project
    ///     (<see cref="ProjectOverrides.SeverityOverrides"/>): they beat the file of the project, and the compilation applies
    ///     them too, so a host does not repeat them.
    /// </summary>
    internal IReadOnlyDictionary<string, DiagnosticSeverity> HostSeverityOverrides { get; init; } = SeverityPolicy.None;

    /// <summary>
    ///     Gets a value indicating whether the host asked for strict mode when it loaded the project
    ///     (<see cref="ProjectOverrides.Strict"/>), as opposed to the project asking for it in its own file. The strict mode
    ///     of the host is the floor that the content of the project cannot lower, in the load and in the compilation.
    /// </summary>
    internal bool HostStrict { get; init; }

    /// <summary>
    ///     Loads a project that consists of Markdown files only (no project file): the files are one content part, and
    ///     the overrides (theme files, metadata, strict mode) apply as for a project file.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="LoadFiles(Scope, IReadOnlyList{string}, ProjectOverrides?, CancellationToken)"/> with no
    ///     cancellation, which is the signature that a program built against an earlier version of the library calls (it
    ///     is kept, so such a program keeps working without a rebuild). The paths are paths of the scope, relative to its
    ///     base folder. The title of the document is the metadata
    ///     <c>title</c> (front matter of the files or <see cref="ProjectOverrides.Title"/>), else the first level-1
    ///     heading. There is no <c>output</c> unless <see cref="ProjectOverrides.Output"/> gives one, so compile with an
    ///     explicit path or to a stream (<see cref="ProjectOverrides.OutputDirectory"/> needs a project <c>output</c>, which
    ///     a list of files does not have, and is reported as an error). A file that cannot be read is a diagnostic of the
    ///     project, not an exception.
    /// </remarks>
    /// <example>
    ///     Load two Markdown files as one document with a title, and compile it to a file.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.LoadFiles(scope, ["intro.md", "usage.md"], new ProjectOverrides { Title = "Handbook" });
    /// if (!project.HasErrors)
    /// {
    ///     var result = new PrintMarkCompiler().Compile(project, scope, "handbook.pdf");
    ///     Console.WriteLine($"{result.PageCount} pages");
    /// }
    /// </code>
    /// </example>
    /// <param name="scope">The file scope through which every file is read. Must not be null; the caller owns it.</param>
    /// <param name="markdownFiles">The paths of the Markdown files in document order. Must not be null or empty.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="markdownFiles"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="markdownFiles"/> is empty, or when <paramref name="overrides"/> sets both
    ///     <see cref="ProjectOverrides.Output"/> and <see cref="ProjectOverrides.OutputDirectory"/> or an empty
    ///     <see cref="ProjectOverrides.OutputDirectory"/>.
    /// </exception>
    public static PrintMarkProject LoadFiles(Scope scope, IReadOnlyList<string> markdownFiles, ProjectOverrides? overrides = null) =>
        LoadFiles(scope, markdownFiles, overrides, CancellationToken.None);

    /// <summary>
    ///     Loads a project that consists of Markdown files only (no project file), with cancellation: the files are one
    ///     content part, and the overrides (theme files, metadata, strict mode) apply as for a project file.
    /// </summary>
    /// <remarks>
    ///     The paths are paths of the scope, relative to its base folder. The title of the document is the metadata
    ///     <c>title</c> (front matter of the files or <see cref="ProjectOverrides.Title"/>), else the first level-1
    ///     heading. There is no <c>output</c> unless <see cref="ProjectOverrides.Output"/> gives one, so compile with an
    ///     explicit path or to a stream (<see cref="ProjectOverrides.OutputDirectory"/> needs a project <c>output</c>, which
    ///     a list of files does not have, and is reported as an error). A file that cannot be read is a diagnostic of the
    ///     project, not an exception.
    /// </remarks>
    /// <example>
    ///     Load two Markdown files as one document with a time limit; the load throws
    ///     <see cref="OperationCanceledException"/> when the limit passes first.
    ///     <code language="csharp">
    /// using System;
    /// using System.Threading;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    /// var project = PrintMarkProject.LoadFiles(scope, ["intro.md", "usage.md"], null, limit.Token);
    /// Console.WriteLine($"{project.InputFiles.Count} input files, errors: {project.HasErrors}");
    /// </code>
    /// </example>
    /// <param name="scope">The file scope through which every file is read. Must not be null; the caller owns it.</param>
    /// <param name="markdownFiles">The paths of the Markdown files in document order. Must not be null or empty.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none. Required here (pass <see langword="null"/> for none), so that a call without a token keeps binding to the overload without one.</param>
    /// <param name="cancellationToken">Cancels the load: an <see cref="OperationCanceledException"/> is thrown at the next part, file, or stage.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="markdownFiles"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="markdownFiles"/> is empty, or when <paramref name="overrides"/> sets both
    ///     <see cref="ProjectOverrides.Output"/> and <see cref="ProjectOverrides.OutputDirectory"/> or an empty
    ///     <see cref="ProjectOverrides.OutputDirectory"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled; the load stops and no project is returned.</exception>
    public static PrintMarkProject LoadFiles(Scope scope, IReadOnlyList<string> markdownFiles, ProjectOverrides? overrides, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(markdownFiles);
        if (markdownFiles.Count == 0)
        {
            throw new ArgumentException("At least one Markdown file is needed.", nameof(markdownFiles));
        }

        overrides = ProjectOverrides.Validated(overrides);

        return ProjectLoader.LoadFiles(scope, markdownFiles, overrides, cancellationToken);
    }

    /// <summary>
    ///     Loads a project from a project file or a Pandoc defaults file.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Load(Scope, string, ProjectOverrides?, CancellationToken)"/> with no cancellation, which
    ///     is the signature that a program built against an earlier version of the library calls (it is kept, so such a
    ///     program keeps working without a rebuild). The project file, the metadata files, the themes, the fonts, the
    ///     images of the theme layers, and every input file are read now, through <paramref name="scope"/>. No file
    ///     problem throws: it is a diagnostic in <see cref="Diagnostics"/>, so check <see cref="HasErrors"/>. Only a null
    ///     scope or a blank path throws.
    /// </remarks>
    /// <example>
    ///     Load a project, print what loading found, and compile it when it has no error.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
    /// foreach (var diagnostic in project.Diagnostics)
    /// {
    ///     Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code} {diagnostic.Source}:{diagnostic.Line}: {diagnostic.Message}");
    /// }
    ///
    /// if (!project.HasErrors)
    /// {
    ///     Console.WriteLine($"{project.InputFiles.Count} input files, output: {project.ResolvedOutputPath}");
    ///     new PrintMarkCompiler().Compile(project, scope);
    /// }
    /// </code>
    /// </example>
    /// <param name="scope">The file scope through which every file is read. Must not be null; the caller owns it.</param>
    /// <param name="path">The path of the project file, relative to the base folder of the scope.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="path"/> is null, empty, or white space, or when <paramref name="overrides"/> sets both
    ///     <see cref="ProjectOverrides.Output"/> and <see cref="ProjectOverrides.OutputDirectory"/> or an empty
    ///     <see cref="ProjectOverrides.OutputDirectory"/>.
    /// </exception>
    public static PrintMarkProject Load(Scope scope, string path, ProjectOverrides? overrides = null) =>
        Load(scope, path, overrides, CancellationToken.None);

    /// <summary>
    ///     Loads a project from a project file or a Pandoc defaults file, with cancellation.
    /// </summary>
    /// <remarks>
    ///     The project file, the metadata files, the themes, the fonts, the images of the theme layers, and every input
    ///     file are read now, through <paramref name="scope"/>; the scope is not needed to compile the project afterwards
    ///     except to write the file. A project file with the top-level key <c>printmark</c> is native, and any other is
    ///     read as Pandoc defaults. No file problem throws: a missing or refused file, a bad key, a missing input file, or
    ///     a bad theme is a diagnostic in <see cref="Diagnostics"/> (usually <c>PM0012</c>), so check
    ///     <see cref="HasErrors"/>. Only a null scope or a blank path throws.
    /// </remarks>
    /// <example>
    ///     Load a project with a time limit, and compile it when it has no error; the load throws
    ///     <see cref="OperationCanceledException"/> when the limit passes first.
    ///     <code language="csharp">
    /// using System;
    /// using System.Threading;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    /// var project = PrintMarkProject.Load(scope, "printmark.yaml", null, limit.Token);
    /// if (!project.HasErrors)
    /// {
    ///     new PrintMarkCompiler().Compile(project, scope, null, null, limit.Token);
    /// }
    /// </code>
    /// </example>
    /// <param name="scope">The file scope through which every file is read. Must not be null; the caller owns it.</param>
    /// <param name="path">The path of the project file, relative to the base folder of the scope.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none. Required here (pass <see langword="null"/> for none), so that a call without a token keeps binding to the overload without one.</param>
    /// <param name="cancellationToken">Cancels the load: an <see cref="OperationCanceledException"/> is thrown at the next part, file, or stage.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="path"/> is null, empty, or white space, or when <paramref name="overrides"/> sets both
    ///     <see cref="ProjectOverrides.Output"/> and <see cref="ProjectOverrides.OutputDirectory"/> or an empty
    ///     <see cref="ProjectOverrides.OutputDirectory"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled; the load stops and no project is returned.</exception>
    public static PrintMarkProject Load(Scope scope, string path, ProjectOverrides? overrides, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        overrides = ProjectOverrides.Validated(overrides);

        return ProjectLoader.Load(scope, path, overrides, cancellationToken);
    }

    /// <summary>
    ///     Loads a project from a project file or a Pandoc defaults file that the invoker chose (a host input), through a
    ///     host scope, while everything the project names is read through a content scope.
    /// </summary>
    /// <remarks>
    ///     The same as
    ///     <see cref="Load(Scope, Scope, string, ProjectOverrides?, CancellationToken)"/> with no cancellation, which is the
    ///     signature that a program built against an earlier version of the library calls (it is kept, so such a program
    ///     keeps working without a rebuild). The project file, and the theme files given as
    ///     <see cref="ThemeSource.FromHostFile"/> in <see cref="ProjectOverrides.Themes"/>, are read through
    ///     <paramref name="hostScope"/>; every file that the project names is read through
    ///     <paramref name="contentScope"/> with exactly its confinement. Both scopes must have the same base folder.
    ///     No file problem throws: it is a diagnostic in <see cref="Diagnostics"/>.
    /// </remarks>
    /// <example>
    ///     Read the project file and the theme from outside the folder the content is confined to.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var host = Scope.Trusted();
    /// using var content = Scope.Contained(host.BaseDirectory, ["docs"]);
    /// var overrides = new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/company.yaml")] };
    /// var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", overrides);
    /// Console.WriteLine($"{project.InputFiles.Count} input files, errors: {project.HasErrors}");
    /// </code>
    /// </example>
    /// <param name="hostScope">The scope through which the project file is read. Must not be null; the caller owns it.</param>
    /// <param name="contentScope">The scope through which every file that the project names is read. Must not be null; the caller owns it.</param>
    /// <param name="path">The path of the project file, relative to the base folder of the host scope.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="hostScope"/> or <paramref name="contentScope"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="path"/> is null, empty, or white space, or when the two scopes do not have the same base folder.
    /// </exception>
    public static PrintMarkProject Load(Scope hostScope, Scope contentScope, string path, ProjectOverrides? overrides = null) =>
        Load(hostScope, contentScope, path, overrides, CancellationToken.None);

    /// <summary>
    ///     Loads a project from a project file or a Pandoc defaults file that the invoker chose (a host input), through a
    ///     host scope, while everything the project names is read through a content scope, with cancellation.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>Host and content.</b> The project file itself, and the theme files given as
    ///         <see cref="ThemeSource.FromHostFile"/> in <see cref="ProjectOverrides.Themes"/>, are chosen by whoever runs the
    ///         build, so they are read through <paramref name="hostScope"/> (usually <see cref="Scope.Trusted()"/>). Every
    ///         file that the project names (the Markdown files of the parts, metadata files, attachments, theme files of the
    ///         project, pictures, and diagram data) is content, which stays read through <paramref name="contentScope"/>
    ///         with exactly its confinement. This is the one deliberate relaxation of confinement: the project file may lie
    ///         outside the roots of the content scope because the invoker chose it and a document cannot reach it, and a
    ///         project cannot widen what it may read, whatever it names.
    ///     </para>
    ///     <para>
    ///         Both scopes must have the same base folder, because the paths of the project are relative to it. Pass one
    ///         scope for both with <see cref="Load(Scope, string, ProjectOverrides?)"/> when there is no difference. The
    ///         diagnostics are the same as for that overload: no file problem throws. The caller owns both scopes and keeps
    ///         the host scope open for as long as the project is compiled when it holds host theme files, because their
    ///         fonts and images are read from the folder of the theme file while the document is laid out.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Read the project file and the theme from outside the folder the content is confined to.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var host = Scope.Trusted();
    /// using var content = Scope.Contained(host.BaseDirectory, ["docs"]);
    /// var overrides = new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/company.yaml")] };
    /// var project = PrintMarkProject.Load(host, content, "build/printmark.yaml", overrides);
    /// Console.WriteLine($"{project.InputFiles.Count} input files, errors: {project.HasErrors}");
    /// </code>
    /// </example>
    /// <param name="hostScope">The scope through which the project file is read. Must not be null; the caller owns it.</param>
    /// <param name="contentScope">The scope through which every file that the project names is read. Must not be null; the caller owns it.</param>
    /// <param name="path">The path of the project file, relative to the base folder of the host scope.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none. Required here (pass <see langword="null"/> for none), so that a call without a token keeps binding to the overload without one.</param>
    /// <param name="cancellationToken">Cancels the load: an <see cref="OperationCanceledException"/> is thrown at the next part, file, or stage.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="hostScope"/> or <paramref name="contentScope"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="path"/> is null, empty, or white space, or when the two scopes do not have the same base folder, or
    ///     when <paramref name="overrides"/> sets both <see cref="ProjectOverrides.Output"/> and <see cref="ProjectOverrides.OutputDirectory"/>
    ///     or an empty <see cref="ProjectOverrides.OutputDirectory"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled; the load stops and no project is returned.</exception>
    public static PrintMarkProject Load(Scope hostScope, Scope contentScope, string path, ProjectOverrides? overrides, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hostScope);
        ArgumentNullException.ThrowIfNull(contentScope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!PathIdentity.Comparer.Equals(hostScope.BaseDirectory, contentScope.BaseDirectory))
        {
            throw new ArgumentException(
                $"The host scope and the content scope must have the same base folder, but they have '{hostScope.BaseDirectory}' and '{contentScope.BaseDirectory}'.",
                nameof(contentScope));
        }

        overrides = ProjectOverrides.Validated(overrides);

        return ProjectLoader.Load(hostScope, contentScope, path, overrides, cancellationToken);
    }
}
