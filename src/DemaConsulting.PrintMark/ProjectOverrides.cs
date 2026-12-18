namespace DemaConsulting.PrintMark;

/// <summary>
///     Values that override what a project file says: the settings of the command line, each of which counts only
///     when it is given.
/// </summary>
/// <remarks>
///     <para>
///         The metadata values (<see cref="Title"/>, <see cref="Author"/>, <see cref="Meta"/>) form the highest level
///         of the metadata precedence: front matter of the input files, then the metadata files, then the inline
///         <c>metadata</c> of the project, then these. <see cref="Meta"/> keys are dotted paths into the metadata
///         tree (<c>author.0.name</c>), and a value replaces what the lower levels hold at that path.
///     </para>
///     <para>
///         <b>Defaults and precedence.</b> Every value is optional, and the default of each is "no override": the project
///         file decides. The overrides apply to a project that is loaded (<see cref="PrintMarkProject.Load"/> and
///         <see cref="PrintMarkProject.LoadFiles"/>); a compilation of Markdown sources has no project and takes its
///         settings from <see cref="CompileOptions"/> instead. Of the theme, the order is the built-in theme, the theme
///         files of the project, <see cref="ThemeFiles"/>, <see cref="Themes"/>, the heading numbering of the project, and
///         the <c>overrides</c> of the project file; the layout options of <see cref="CompileOptions"/> (page size,
///         justification, heading numbers) are above all of them. The metadata options of <see cref="CompileOptions"/>
///         (title, author, subject, keywords, language) win over the metadata that these overrides produce, for the PDF
///         information. An object is immutable once created, and the list and the dictionary are copied when they are set,
///         so an instance can be shared by any number of loads and threads.
///     </para>
/// </remarks>
/// <example>
///     Load a project with a new title, a signer, strict mode, a fixed output path, and a theme held as text.
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// var overrides = new ProjectOverrides
/// {
///     Title = "Release 2.1",
///     Meta = new Dictionary&lt;string, string&gt; { ["approver.0.name"] = "Sam Reed" },
///     Strict = true,
///     Output = "out/release.pdf",
///     Themes = [new ThemeSource("host-theme", "printmark-theme: 1\ntypography:\n  justify: true\n")]
/// };
/// using var scope = Scope.Trusted();
/// var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
/// Console.WriteLine($"errors: {project.HasErrors}, output: {project.ResolvedOutputPath}");
/// </code>
/// </example>
public sealed class ProjectOverrides
{
    private IReadOnlyDictionary<string, string> _meta = new Dictionary<string, string>();

    private IReadOnlyList<string> _themeFiles = [];

    private IReadOnlyList<ThemeSource> _themes = [];

    /// <summary>
    ///     Gets the title that replaces the metadata value <c>title</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default, which leaves the <c>title</c> of the project metadata. A title that is set
    ///     replaces the <c>title</c> of every lower level, and it is applied after <see cref="Meta"/>, so it also wins over
    ///     a <c>Meta</c> entry for <c>title</c>. The title of <see cref="CompileOptions.Title"/> still wins over it for the
    ///     PDF information.
    /// </remarks>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets the author that replaces the metadata value <c>author</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default, which leaves the <c>author</c> of the project metadata. An author that is
    ///     set replaces the <c>author</c> of every lower level with one text, and so replaces a whole list of authors
    ///     (the signers of the authors group of a signatories part); it is applied after <see cref="Meta"/>, so it also
    ///     wins over a <c>Meta</c> entry such as <c>author.0.name</c>. To change one signer, use <see cref="Meta"/>.
    /// </remarks>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the metadata values to set, by dotted path.
    /// </summary>
    /// <remarks>
    ///     Empty by default (no override). A read-only copy of the dictionary that was set (compared by ordinal keys), so
    ///     changing that dictionary afterwards has no effect; it must not be null (<see cref="ArgumentNullException"/>).
    ///     The values are text. The entries are applied one by one in the order of the dictionary, above the inline
    ///     metadata of the project. A key is a path into the metadata tree: <c>subject</c>, <c>approver.0.name</c>. A
    ///     path with an index addresses an item of a list that the lower levels already hold, and the index one past the end
    ///     appends an item; a path cannot create a list that is not there. When there is no list at the key, an index is
    ///     taken as a map key and no diagnostic is reported: <c>approver.0.name</c> on a project without <c>approver</c>
    ///     creates a map keyed <c>0</c>, not a list (an index beyond the end of an existing list replaces that list with
    ///     such a map), so the project file must name a placeholder entry. A revision entry has the fields
    ///     <c>version</c>, <c>date</c>, <c>description</c>, and <c>author</c>: <c>revisions.1.version</c> is the version of
    ///     the second entry, and <c>revisions.1.description</c> its description. The help cards <c>revisions</c> and
    ///     <c>signatures</c> list every key (the other fields of an entry, the signer fields, groups, and columns). A key
    ///     that is not a valid path is reported as a
    ///     <c>PM0012</c> error of the project and the entry is skipped.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the dictionary that is set is null.</exception>
    public IReadOnlyDictionary<string, string> Meta
    {
        get => _meta;
        init => _meta = new Dictionary<string, string>(value ?? throw new ArgumentNullException(nameof(value)), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets a value indicating whether warnings are errors regardless of the project file; <see langword="null"/>
    ///     leaves the decision to the project file.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default: the project decides (<c>strict</c> in the project file, off when it says
    ///     nothing). <see langword="true"/> makes the project strict, whatever the file says. <see langword="false"/> does
    ///     not switch a strict project off: a project is strict when its file or the overrides ask for it. Strict mode
    ///     turns the warnings of loading, the unresolved links, and the findings of the PDF/A check into errors; the card
    ///     <c>errors/strict</c> lists what it changes.
    /// </remarks>
    public bool? Strict { get; init; }

    /// <summary>
    ///     Gets the output file path, used literally (no fields are expanded), or <see langword="null"/> to use the
    ///     <c>output</c> of the project.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default, which uses the <c>output</c> of the project file (expanded, and relative to the
    ///     folder of the project). A path that is set wins over it and is used as written: no fields are expanded, and a
    ///     relative path is resolved by the file scope against its base folder (not the folder of the project file). It is
    ///     <see cref="PrintMarkProject.ResolvedOutputPath"/>, and the file scope still decides whether it may be written.
    ///     The host must choose a path that is not an input file of the project.
    /// </remarks>
    public string? Output { get; init; }

    /// <summary>
    ///     Gets the theme files that apply after the theme files of the project, in order.
    /// </summary>
    /// <remarks>
    ///     Empty by default. A read-only copy of the list that was set; it must not be null
    ///     (<see cref="ArgumentNullException"/>). The files are read through the scope that loads the project, in list
    ///     order, after the theme files of the project and before <see cref="Themes"/>; they rank below the heading
    ///     numbering and the <c>overrides</c> of the project file. Unlike a <see cref="ThemeSource"/>, a file may extend
    ///     another theme file.
    /// </remarks>
    public IReadOnlyList<string> ThemeFiles
    {
        get => _themeFiles;
        init => _themeFiles = (value ?? throw new ArgumentNullException(nameof(value))).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Gets the themes, given as text, that apply after the theme files of the project and the theme files of
    ///     <see cref="ThemeFiles"/>, in list order.
    /// </summary>
    /// <remarks>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///     The list must not be null and must not contain null entries. The themes rank above every theme file (those of
    ///     the project and <see cref="ThemeFiles"/>), and below the heading numbering of the project, the <c>overrides</c>
    ///     of the project file, and the layout options of the compiler; a later theme wins over an earlier one. The fonts
    ///     and images that a theme names are read through
    ///     the scope that the project is loaded with, from <see cref="ThemeSource.BaseFolder"/> and then the
    ///     <c>resource-path</c> of the project. A theme that has an error makes <see cref="PrintMarkProject.HasErrors"/>
    ///     true, as a bad theme file does. The themes are not embedded when the project attaches its files.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the list that is set is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the list that is set contains a null entry.</exception>
    public IReadOnlyList<ThemeSource> Themes
    {
        get => _themes;
        init
        {
            var copy = ReadOnlyCopy.Of(value);
            if (copy.Any(theme => theme is null))
            {
                throw new ArgumentException("The themes must be a list without null entries.", nameof(value));
            }

            _themes = copy;
        }
    }
}
