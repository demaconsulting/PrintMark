using System.Text;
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
///         theme file, name that file in <see cref="ProjectOverrides.ThemeFiles"/> instead. A source is not embedded as an
///         attachment when a project attaches its files, because it has no path relative to the project folder.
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
    ///     Reads a theme from a stream into a source.
    /// </summary>
    /// <remarks>
    ///     The stream is read to its end as UTF-8 (a byte order mark is honored) and is left open for the caller. The whole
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

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
        return new ThemeSource(name, reader.ReadToEnd());
    }

    /// <summary>
    ///     Reads a theme file through a file scope into a source named after the path it was read from.
    /// </summary>
    /// <remarks>
    ///     The file is read as UTF-8 (a byte order mark is honored); reading is the only side effect. The scope decides
    ///     everything about the path, as for <see cref="MarkdownSource.FromFile(Scope, string)"/>. The
    ///     <see cref="BaseFolder"/> of the result is the folder of the file, so the fonts and images that the theme names
    ///     are found next to it as they are for a theme file. Because the text is read as text, an <c>extends</c> other
    ///     than <c>default</c> is reported as PM0012 when the theme is applied; name such a file in
    ///     <see cref="ProjectOverrides.ThemeFiles"/> instead.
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

        return new ThemeSource(path, scope.ReadAllText(path)) { BaseFolder = ProjectPaths.FolderOf(path) };
    }
}
