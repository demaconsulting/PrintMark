namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     How the Markdown constructs that go beyond the basic blocks look: grouped so that a theme gains one property for
///     them instead of one for each construct.
/// </summary>
/// <remarks>
///     The value is immutable and compares by value, so two themes with the same Markdown styles are equal.
/// </remarks>
/// <param name="Definitions">How definition lists look.</param>
internal sealed record MarkdownStyle(DefinitionStyle Definitions)
{
    /// <summary>
    ///     Gets the defaults: the default look of every construct.
    /// </summary>
    public static MarkdownStyle Default { get; } = new(DefinitionStyle.Default);
}

/// <summary>
///     How a definition list looks (<c>styles.definitions</c>): the term set above its definitions, which are indented.
/// </summary>
/// <param name="Term">
///     The text style of the terms, or <see langword="null"/> for the body text in bold (see
///     <see cref="Theme.GetDefinitionTerm"/>).
/// </param>
/// <param name="Indent">How far the definitions are indented from the left edge of the list, in points.</param>
/// <param name="TermGap">The space in points between a term and its definition, and between two definitions of one term.</param>
/// <param name="ItemSpacing">The space in points between one term with its definitions and the next term.</param>
/// <param name="SpaceBefore">The space in points above an outermost definition list.</param>
/// <param name="SpaceAfter">The space in points below an outermost definition list.</param>
internal sealed record DefinitionStyle(
    TextStyle? Term,
    double Indent,
    double TermGap,
    double ItemSpacing,
    double SpaceBefore,
    double SpaceAfter)
{
    /// <summary>
    ///     Gets the defaults: bold terms, definitions indented 24 points, and the spacing of a paragraph around the list.
    /// </summary>
    public static DefinitionStyle Default { get; } = new(null, 24, 2, 8, 0, 8);
}
