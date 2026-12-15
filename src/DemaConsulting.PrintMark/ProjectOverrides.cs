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
}
