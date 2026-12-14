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
///     How the document helps a reader to move around: the outline of the PDF file.
/// </summary>
/// <param name="Bookmarks">The outline (bookmarks) of the PDF file.</param>
internal sealed record NavigationStyle(BookmarkStyle Bookmarks)
{
    /// <summary>
    ///     Gets the style that every theme starts from.
    /// </summary>
    public static NavigationStyle Default { get; } = new(BookmarkStyle.Default);
}
