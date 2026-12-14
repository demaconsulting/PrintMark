using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A document project that was loaded from a <c>printmark.yaml</c> project file or a Pandoc defaults file: the
///     input files, the layered metadata, the resolved output path, and the diagnostics of loading.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Load"/> reads everything (the project file, the metadata files, and every input file) through the
///         file scope, so a project that is loaded can be compiled with
///         <see cref="PrintMarkCompiler.Compile(PrintMarkProject, System.IO.Stream)"/> without touching a file. Problems
///         with the contents of files (a bad key, a missing input) are reported in <see cref="Diagnostics"/>, never
///         thrown; check <see cref="HasErrors"/> before compiling.
///     </para>
///     <para>
///         A project file is native when it has the top-level key <c>printmark</c>; anything else is read as Pandoc
///         defaults. A project is immutable.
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
    internal PrintMarkProject(
        DocumentSpec spec,
        ProjectFile? file,
        IReadOnlyList<MarkdownSource> sources,
        PdfInfo info,
        IReadOnlyList<string> themeFiles,
        IReadOnlyList<Diagnostic> diagnostics)
    {
        Spec = spec;
        Model = file;
        Sources = sources;
        Info = info;
        ThemeFiles = themeFiles;
        _diagnostics = diagnostics.ToList().AsReadOnly();
        _inputFiles = sources.Select(source => source.Name).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Gets the diagnostics found while loading, in the order found (after the strict-mode conversion).
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>
    ///     Gets a value indicating whether loading found an error; such a project cannot be compiled.
    /// </summary>
    public bool HasErrors => _diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>
    ///     Gets the layered document metadata.
    /// </summary>
    public MetaMap Metadata => Spec.Metadata;

    /// <summary>
    ///     Gets the output path: the literal override when one was given, else the expanded <c>output</c> of the project
    ///     joined to its folder, else <see langword="null"/>.
    /// </summary>
    public string? ResolvedOutputPath => Spec.Output.Path;

    /// <summary>
    ///     Gets the input files, as paths for the file scope, in document order.
    /// </summary>
    public IReadOnlyList<string> InputFiles => _inputFiles;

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
    ///     Gets the theme files to apply in order: those of the project, then those of the command line. They are carried
    ///     for the theme layering step and have no effect yet.
    /// </summary>
    internal IReadOnlyList<string> ThemeFiles { get; }

    /// <summary>
    ///     Loads a project from a project file or a Pandoc defaults file.
    /// </summary>
    /// <param name="scope">The file scope through which every file is read. Must not be null; the caller owns it.</param>
    /// <param name="path">The path of the project file, relative to the base folder of the scope.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/> for none.</param>
    /// <returns>The project; check <see cref="HasErrors"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null, empty, or white space.</exception>
    public static PrintMarkProject Load(Scope scope, string path, ProjectOverrides? overrides = null)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return ProjectLoader.Load(scope, path, overrides ?? new ProjectOverrides());
    }
}
