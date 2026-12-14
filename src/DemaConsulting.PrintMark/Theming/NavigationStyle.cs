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
internal sealed record TocStyle(int Depth = 3, string Leader = ".", double Indent = 14, double PageGap = 6, string? Title = null)
{
    /// <summary>
    ///     Gets the style that every theme starts from.
    /// </summary>
    public static TocStyle Default { get; } = new();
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
