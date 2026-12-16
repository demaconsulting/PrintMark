namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     How the PDF outline (the bookmarks of a viewer) is made from the headings.
/// </summary>
/// <param name="Enabled">Whether the document has an outline.</param>
/// <param name="Depth">The deepest heading level that gets a bookmark, 1 through 6.</param>
/// <param name="OpenDepth">The deepest level whose bookmarks are shown expanded when the document opens; 0 for all collapsed.</param>
internal sealed record BookmarkStyle(bool Enabled = true, int Depth = 6, int OpenDepth = 1)
{
    /// <summary>
    ///     Gets the style that every theme starts from: all levels, the top level expanded.
    /// </summary>
    public static BookmarkStyle Default { get; } = new();
}

/// <summary>
///     How the generated table of contents and the lists of figures and tables look besides their text styles
///     (<c>toc-title</c> and <c>toc-1</c> to <c>toc-6</c> of the styles).
/// </summary>
/// <param name="Depth">The deepest heading level a table of contents lists when the part names none, 1 through 6.</param>
/// <param name="Leader">The character that fills the space between an entry and its page label (one character; a space for none).</param>
/// <param name="Indent">How far each level of heading is indented more than the one above, in points.</param>
/// <param name="PageGap">The least space between the end of an entry and the page label, in points.</param>
/// <param name="Title">The title of a table of contents when the part and the project name none, or <see langword="null"/> for the default.</param>
/// <param name="PageNumbers">
///     Whether the entries end with the page label and the leader before it; <see langword="false"/> prints neither for
///     the table of contents and the lists of figures and tables alike (the entries stay links).
/// </param>
/// <param name="Connector">The glyph or hairline drawn before the entries of chosen levels, or <see langword="null"/> for none.</param>
/// <param name="NumberGap">
///     The width of the column that holds the number of the entries per level (the title starts at its end), or
///     <see langword="null"/> for the widest number of the level plus 0.6 em; when stated, the column is never narrower than
///     the widest number of the level plus one space.
/// </param>
/// <param name="LeaderSpacing">
///     The distance from the start of one leader character to the start of the next, in points, or <see langword="null"/>
///     for the leader character plus one space (the default); a stated value is never less than the width of the
///     character.
/// </param>
internal sealed record TocStyle(
    int Depth = 3,
    string Leader = ".",
    double Indent = 14,
    double PageGap = 6,
    string? Title = null,
    bool PageNumbers = true,
    TocConnector? Connector = null,
    LevelGaps? NumberGap = null,
    double? LeaderSpacing = null)
{
    /// <summary>
    ///     Gets the style that every theme starts from.
    /// </summary>
    public static TocStyle Default { get; } = new();
}

/// <summary>
///     How a table of contents connector is made: a glyph of the font or hairlines that the layout draws.
/// </summary>
internal enum TocConnectorStyle
{
    /// <summary>A glyph (for example a box-drawing corner) is printed before the number.</summary>
    Glyph,

    /// <summary>A vertical hairline and a horizontal tick are drawn before the number.</summary>
    Line
}

/// <summary>
///     A glyph (for example a box-drawing corner) or a drawn hairline that a table of contents puts before the number of
///     its entries on chosen levels, to show how the entries hang below their parent.
/// </summary>
/// <param name="Glyph">The glyph: one printable character; empty for the <see cref="TocConnectorStyle.Line"/> style.</param>
/// <param name="Color">The color of the glyph or hairline, or <see langword="null"/> for the text color of the entry.</param>
/// <param name="Levels">The heading levels, 1 through 6, whose entries get the connector.</param>
/// <param name="Style">Whether the connector is a glyph or a drawn hairline.</param>
/// <param name="Width">The thickness of the drawn hairline in points; only for the <see cref="TocConnectorStyle.Line"/> style.</param>
/// <param name="Length">
///     The width reserved before the number for the drawn corner in points, or <see langword="null"/> for one em of the
///     entry; only for the <see cref="TocConnectorStyle.Line"/> style.
/// </param>
internal sealed record TocConnector(
    string Glyph,
    Rgb? Color,
    IReadOnlyList<int> Levels,
    TocConnectorStyle Style = TocConnectorStyle.Glyph,
    double Width = TocConnector.DefaultWidth,
    double? Length = null)
{
    /// <summary>
    ///     The thickness of a drawn hairline when the theme gives none, in points.
    /// </summary>
    public const double DefaultWidth = 0.5;

    /// <summary>
    ///     Gets the levels that get the glyph when the theme names none: every level below the top level.
    /// </summary>
    public static IReadOnlyList<int> DefaultLevels { get; } = Array.AsReadOnly([2, 3, 4, 5, 6]);

    /// <summary>
    ///     Gets the heading levels, 1 through 6, whose entries get the glyph: a read-only copy of the levels the connector
    ///     was made with, so that neither the list the caller passed nor the list read back can change the connector.
    /// </summary>
    public IReadOnlyList<int> Levels { get; } = Array.AsReadOnly(Levels.ToArray());

    /// <summary>
    ///     Compares two connectors by value, including the levels in order, so that two themes read from the same text are
    ///     equal (a list compares by reference otherwise).
    /// </summary>
    /// <param name="other">The other connector.</param>
    /// <returns><see langword="true"/> when glyph, color, levels, style, width, and length are equal.</returns>
    public bool Equals(TocConnector? other) =>
        other is not null && Glyph == other.Glyph && Color == other.Color && Style == other.Style
        && ThemeCollections.Normalize(Width) == ThemeCollections.Normalize(other.Width)
        && NormalizedLength == other.NormalizedLength && Levels.SequenceEqual(other.Levels);

    /// <summary>
    ///     Gets the length in a form that compares by value, or <see langword="null"/> for the default length.
    /// </summary>
    private long? NormalizedLength => Length is { } length ? ThemeCollections.Normalize(length) : null;

    /// <summary>
    ///     Gets a hash code that agrees with <see cref="Equals(TocConnector?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() =>
        Levels.Aggregate(HashCode.Combine(Glyph, Color, Style, ThemeCollections.Normalize(Width), NormalizedLength), HashCode.Combine);
}

/// <summary>
///     How the document helps a reader to move around: the outline of the PDF file and the table of contents.
/// </summary>
/// <param name="Bookmarks">The outline (bookmarks) of the PDF file.</param>
internal sealed record NavigationStyle(BookmarkStyle Bookmarks)
{
    /// <summary>
    ///     Gets the style that every theme starts from.
    /// </summary>
    public static NavigationStyle Default { get; } = new(BookmarkStyle.Default);

    /// <summary>
    ///     Gets the table of contents style.
    /// </summary>
    public TocStyle Toc { get; init; } = TocStyle.Default;
}
