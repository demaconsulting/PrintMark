using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A named theme given as text instead of as a theme file: the style of a document supplied by the caller's code.
/// </summary>
/// <remarks>
///     <para>
///         The text is the YAML of a theme file, so it starts with <c>printmark-theme: 1</c> and uses the same keys. A
///         theme source is applied as one more theme layer: with <see cref="CompileOptions.Themes"/> to a compilation of
///         Markdown sources, and with <see cref="ProjectOverrides.Themes"/> to a project. The name travels with the text so
///         that every problem found in the theme is reported with it as <see cref="Diagnostic.Source"/>, usually with the
///         line of the problem. The built-in help cards describe the theme keys; see the <c>theme</c> card.
///     </para>
///     <para>
///         <b>Resources.</b> A theme source behaves as a theme file that lies in <see cref="BaseFolder"/>: the font files
///         (<c>fonts</c>) and the images of the page template layers and backgrounds that it names are looked for in
///         that folder first and, for a project, then in the <c>resource-path</c> folders of the project. Every file is
///         read through the resolver of the compilation (<see cref="CompileOptions.Resources"/>, the file scope of the
///         overload that writes a file, or the scope of the project) or through <see cref="Resources"/> when the theme
///         has its own, so the link mode and the roots of a scope still apply, and a
///         file that cannot be read is reported as a diagnostic (PM0018 for a font, PM0019 for an image), never as an
///         exception. With no resolver, a theme can still style the document, but a font file or an image file that it
///         names cannot be read and is reported.
///     </para>
///     <para>
///         <b>Limits.</b> A theme read from text can extend only <c>default</c>, because there is no file to resolve another
///         theme name against; any other value of <c>extends</c> is reported as PM0012. To use a theme that extends another
///         theme file, name that file in <see cref="ProjectOverrides.ThemeFiles"/> instead, or make the source with
///         <see cref="FromHostFile"/>, which follows <c>extends</c>. A source that has no file is not embedded as an
///         attachment when a project attaches its files, because it has no path relative to the project folder; one made
///         with <see cref="FromHostFile"/> is.
///     </para>
///     <para>
///         <b>Host files.</b> A source made with <see cref="FromHostFile"/> refers to a theme file that the invoker of the
///         build chose. It is read through a host scope, and the fonts and images of each file of its <c>extends</c> chain
///         are read only from the folder of that file, never from the resource path or the content resolver.
///     </para>
///     <para>
///         Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
/// <example>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var brand = new ThemeSource("brand-theme", """
///     printmark-theme: 1
///     page-templates:
///       default:
///         size: a4
///     """);
///
/// var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [brand] });
/// var pdf = compiler.Compile([new MarkdownSource("guide.md", "# Guide")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, {result.PageCount} page(s)");
/// </code>
/// </example>
public sealed record ThemeSource
{
    /// <summary>
    ///     The folder that the resources of the theme are looked for in.
    /// </summary>
    private readonly string _baseFolder = string.Empty;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ThemeSource"/> record.
    /// </summary>
    /// <param name="name">
    ///     Name used in diagnostics, usually the path the text came from. Must not be null, empty, or white space.
    /// </param>
    /// <param name="text">
    ///     The YAML text of the theme, starting with <c>printmark-theme: 1</c>. Must not be null. Text that is empty or
    ///     holds only white space or comments is accepted here and reported as PM0012 when the theme is applied.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or white space.</exception>
    public ThemeSource(string name, string text)
    {
        // Reject values that would make every later diagnostic ambiguous; the name is the source of a diagnostic,
        // which is never empty or white space
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(text);

        Name = name;
        Text = text;
    }

    /// <summary>
    ///     Gets the name of the theme, used as the source of its diagnostics.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the YAML text of the theme.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the folder that the font files and images named by the theme are looked for in, as a path of the file
    ///     scope.
    /// </summary>
    /// <remarks>
    ///     The empty string by default, which is the base folder of the file scope. A relative folder is resolved against
    ///     the base folder of the scope (never the working directory of the process); a rooted folder is passed to the
    ///     scope unchanged, and the roots of the scope decide whether it may be read. A folder that does not exist is not
    ///     an error by itself: the files named by the theme are then simply not found and are reported.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public string BaseFolder
    {
        get => _baseFolder;
        init => _baseFolder = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    ///     Gets the resolver through which the font files and images that this theme names are read, or <see langword="null"/>
    ///     (the default) to read them through the resolver of the compilation (<see cref="CompileOptions.Resources"/>, the
    ///     scope that writes the file, or the scope of the project).
    /// </summary>
    /// <remarks>
    ///     A theme that ships its own assets (for example in a <see cref="MemoryResources"/> that holds them) gives them
    ///     here, so a compilation does not have to hold them with its content. <see cref="BaseFolder"/> is then a location in
    ///     this resolver. The caller owns the resolver and must not dispose it before the compilation ends. A resolver that is
    ///     not a <see cref="Scope"/> has no folders to ask about, so a template image with a field in its path (such as
    ///     <c>{part.hero}</c>) is looked for in <see cref="BaseFolder"/> only, not in the resource folders of a project.
    /// </remarks>
    public IResourceResolver? Resources { get; init; }

    /// <summary>
    ///     Gets the host scope that a theme made by <see cref="FromHostFile"/> reads its <c>extends</c> chain and its assets
    ///     through, or <see langword="null"/> for every other theme source.
    /// </summary>
    internal Scope? HostScope { get; init; }

    /// <summary>
    ///     Gets the problems that reading the file of a theme made by <see cref="FromHostFile"/> met, reported when the
    ///     theme is applied.
    /// </summary>
    internal IReadOnlyList<Diagnostic> HostProblems { get; init; } = [];

    /// <summary>
    ///     Gets the identity of the file that the factory read the text from, or <see langword="null"/> for a source that was
    ///     not read from a file on disk.
    /// </summary>
    /// <remarks>
    ///     Taken when the file is read, from the scope that read it, and recorded in the <see cref="FileReadLog"/> of every
    ///     run that uses the source, so a host cannot replace the theme file with an output (the source holds only the text).
    /// </remarks>
    internal FileReadLog.Origin? Origin { get; init; }

    /// <summary>
    ///     Gets what reading the bytes of the theme found out about them (PM0055 when they are not clean UTF-8 text, PM0056
    ///     when they were converted from UTF-16 or UTF-32), reported when the theme is applied, or an empty list for a
    ///     source that was not read from bytes.
    /// </summary>
    internal IReadOnlyList<Diagnostic> ReadFindings { get; init; } = [];

    /// <summary>
    ///     Reads a theme from a stream into a source.
    /// </summary>
    /// <remarks>
    ///     The stream is read to its end as UTF-8 text by the decoder of every text input (a byte order mark is honored, a
    ///     UTF-16 or UTF-32 one is converted, and bytes that are not clean text are reported as PM0055 when the theme is
    ///     applied) and is left open for the caller. The whole
    ///     text is held in memory; the size limit of the YAML reader applies when the theme is compiled and is reported as
    ///     PM0012 when exceeded.
    /// </remarks>
    /// <param name="name">Name used in diagnostics. Must not be null, empty, or white space.</param>
    /// <param name="stream">The stream to read, from its current position; must be readable. The caller owns it.</param>
    /// <returns>A source with the given name, the text of the stream, and the default <see cref="BaseFolder"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="name"/> is empty or white space or <paramref name="stream"/> cannot be read.
    /// </exception>
    /// <exception cref="IOException">Thrown when reading the stream fails; the exception of the stream is not changed.</exception>
    /// <example>
    ///     Read a theme from a stream, for example a resource of the program, and style a compilation with it.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using System.Text;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var stream = new MemoryStream(Encoding.UTF8.GetBytes("printmark-theme: 1\ntypography:\n  justify: true\n"));
    /// var theme = ThemeSource.FromStream("brand-theme", stream);
    /// var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [theme] });
    /// var pdf = compiler.Compile([new MarkdownSource("a.md", "# A")], out var result);
    /// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
    /// </code>
    /// </example>
    public static ThemeSource FromStream(string name, Stream stream)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream cannot be read.", nameof(stream));
        }

        var decoded = TextDecoder.Decode(stream);
        return new ThemeSource(name, decoded.Text) { ReadFindings = FindingsOf(decoded, name, $"Theme '{name}'") };
    }

    /// <summary>
    ///     Makes the findings of a decoding: the diagnostic that says the theme is not clean UTF-8 text or was converted, or none.
    /// </summary>
    /// <param name="decoded">The decoding of the bytes.</param>
    /// <param name="name">The name of the theme.</param>
    /// <param name="subject">What was read, as the start of a sentence.</param>
    /// <returns>Zero or one diagnostic, reported against the theme.</returns>
    private static Diagnostic[] FindingsOf(TextDecoding decoded, string name, string subject) =>
        decoded.ToDiagnostic(subject, name) is { } finding ? [finding] : [];

    /// <summary>
    ///     Reads a theme file through a file scope into a source named after the path it was read from.
    /// </summary>
    /// <remarks>
    ///     The file is read as UTF-8 text by the decoder of every text input (a byte order mark is honored, and bytes that
    ///     are not clean text are reported as PM0055 when the theme is applied); reading is the only side effect. The scope decides
    ///     everything about the path, as for <see cref="MarkdownSource.FromFile(Scope, string)"/>. The
    ///     <see cref="BaseFolder"/> of the result is the folder of the file, so the fonts and images that the theme names
    ///     are found next to it as they are for a theme file. Because the text is read as text, an <c>extends</c> other
    ///     than <c>default</c> is reported as PM0012 when the theme is applied; name such a file in
    ///     <see cref="ProjectOverrides.ThemeFiles"/> instead. The source keeps the identity of the file, so a compilation
    ///     that uses it records the file in its <see cref="FileReadLog"/> and refuses to replace it with an output.
    /// </remarks>
    /// <param name="scope">The file scope through which the file is read. Must not be null; the caller owns it.</param>
    /// <param name="path">Path of the file to read. Must not be null, empty, or white space.</param>
    /// <returns>A source whose name is <paramref name="path"/> and whose text is the content of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown, before anything is read, when <paramref name="path"/> is empty or white space, or when it is malformed
    ///     (<see cref="PathException"/>).
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Thrown when the scope refuses the path (<see cref="PathAccessException"/>) or the operating system denies access.
    /// </exception>
    /// <exception cref="IOException">
    ///     Thrown (as <see cref="FileNotFoundException"/> or another <see cref="IOException"/>) when the file cannot be
    ///     read; the caller decides how to report it.
    /// </exception>
    /// <example>
    ///     Read a theme file through a scope and use it with a base folder of its own for its fonts and images.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var theme = ThemeSource.FromFile(scope, "themes/company.yaml");
    /// Console.WriteLine($"{theme.Name}, resources in '{theme.BaseFolder}'");
    ///
    /// var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [theme], Resources = scope });
    /// var result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], scope, "guide.pdf");
    /// Console.WriteLine($"{result.PageCount} pages");
    /// </code>
    /// </example>
    public static ThemeSource FromFile(Scope scope, string path)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var decoded = TextDecoder.Decode(scope.ReadAllBytes(path));
        return new ThemeSource(path, decoded.Text) { BaseFolder = ProjectPaths.FolderOf(path), Origin = FileReadLog.Capture(scope, path), ReadFindings = FindingsOf(decoded, path, $"Theme file '{path}'") };
    }

    /// <summary>
    ///     Refers to a theme file that the person or the program that runs the compilation chose (a host input), read
    ///     through a host scope instead of the scope that confines the content of the document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>The one deliberate relaxation of confinement.</b> A theme named by the invoker (the <c>--theme</c> option
    ///         of the tool) is not content: the invoker, not the document, chose it, so it is read through
    ///         <paramref name="hostScope"/> (usually <see cref="Scope.Trusted()"/>) and may lie outside the roots of the
    ///         scope that confines the files the document names. This is safe because only the invoker can name the theme
    ///         and a document still cannot reach it or anything next to it: the fonts, template images, and background
    ///         images that the theme names are read through a resolver confined to the folder of the theme file (a
    ///         <c>..</c>, an absolute path, or a link that leaves that folder is refused and reported as PM0018 or
    ///         PM0019), and only the fonts and layer images, never a picture or a file of the document. A theme file that
    ///         <c>extends</c> another theme file is read the same way, each file with its own folder.
    ///     </para>
    ///     <para>
    ///         <b>Reading.</b> The file is read now as UTF-8 text by the decoder of every text input (a byte order mark is
    ///         honored; bytes that are not clean text are reported as PM0055 when the theme is applied). Unlike
    ///         <see cref="FromFile(Scope, string)"/>, a file that is missing or that the scope refuses does not throw: the
    ///         problem is reported as PM0012 when the theme is applied, as it is for a theme file of a project. The
    ///         <see cref="Name"/> is <paramref name="path"/> and <see cref="BaseFolder"/> is its folder. Because the
    ///         resources are read through the host scope, a project with an <c>attachments</c> block that embeds its files
    ///         embeds this file too. The source keeps the identity of the file, as for <see cref="FromFile(Scope, string)"/>.
    ///     </para>
    ///     <para>
    ///         The host scope must share its base folder with the scope the content is read through (the paths of a theme
    ///         that extends other themes are relative to the theme file) and stays owned by the caller, who must not
    ///         dispose it before the project or compilation that uses this source is finished.
    ///     </para>
    /// </remarks>
    /// <param name="hostScope">The scope through which the theme file and its assets are read. Must not be null; the caller owns it.</param>
    /// <param name="path">Path of the theme file. Must not be null, empty, or white space.</param>
    /// <returns>A source named <paramref name="path"/> with the text of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="hostScope"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty or white space.</exception>
    /// <example>
    ///     Style a project with a theme that lies outside the folders the content is confined to.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var host = Scope.Trusted();
    /// using var content = Scope.Contained(host.BaseDirectory, ["docs"]);
    /// var overrides = new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/company.yaml")] };
    /// var project = PrintMarkProject.Load(host, content, "docs/printmark.yaml", overrides);
    /// Console.WriteLine($"{project.InputFiles.Count} input files, errors: {project.HasErrors}");
    /// </code>
    /// </example>
    public static ThemeSource FromHostFile(Scope hostScope, string path)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentNullException.ThrowIfNull(hostScope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var problems = new List<Diagnostic>();
        var findings = new List<Diagnostic>();
        var read = Theming.ThemeLayers.TryRead(hostScope, path, FsPath.ToForwardSlashes(path), problems, out var text, findings: findings);
        return new ThemeSource(path, read ? text : string.Empty)
        {
            BaseFolder = ProjectPaths.FolderOf(path),
            HostScope = hostScope,
            HostProblems = problems,
            ReadFindings = findings,
            Origin = read ? FileReadLog.Capture(hostScope, path) : null
        };
    }
}
