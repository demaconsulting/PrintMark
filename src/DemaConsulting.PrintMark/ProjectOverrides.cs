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
/// </remarks>
public sealed class ProjectOverrides
{
    private IReadOnlyDictionary<string, string> _meta = new Dictionary<string, string>();

    private IReadOnlyList<string> _themeFiles = [];

    private IReadOnlyList<ThemeSource> _themes = [];

    /// <summary>
    ///     Gets the title that replaces the metadata value <c>title</c>, or <see langword="null"/> for none.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets the author that replaces the metadata value <c>author</c>, or <see langword="null"/> for none.
    /// </summary>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the metadata values to set, by dotted path.
    /// </summary>
    public IReadOnlyDictionary<string, string> Meta
    {
        get => _meta;
        init => _meta = new Dictionary<string, string>(value ?? throw new ArgumentNullException(nameof(value)), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets a value indicating whether warnings are errors regardless of the project file; <see langword="null"/>
    ///     leaves the decision to the project file.
    /// </summary>
    public bool? Strict { get; init; }

    /// <summary>
    ///     Gets the output file path, used literally (no fields are expanded), or <see langword="null"/> to use the
    ///     <c>output</c> of the project.
    /// </summary>
    public string? Output { get; init; }

    /// <summary>
    ///     Gets the theme files that apply after the theme files of the project, in order.
    /// </summary>
    public IReadOnlyList<string> ThemeFiles
    {
        get => _themeFiles;
        init => _themeFiles = (value ?? throw new ArgumentNullException(nameof(value))).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Gets the themes, given as text, that apply after the theme files of the project and the theme files of
    ///     <see cref="ThemeFiles"/>, in list order.
    /// </summary>
    /// <value>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///     The list must not be null and must not contain null entries. The themes rank above every theme file and the
    ///     heading numbering of the project, and below the <c>overrides</c> of the project file and the layout options of
    ///     the compiler; a later theme wins over an earlier one. The fonts and images that a theme names are read through
    ///     the scope that the project is loaded with, from <see cref="ThemeSource.BaseFolder"/> and then the
    ///     <c>resource-path</c> of the project. A theme that has an error makes <see cref="PrintMarkProject.HasErrors"/>
    ///     true, as a bad theme file does. The themes are not embedded when the project attaches its files.
    /// </value>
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
