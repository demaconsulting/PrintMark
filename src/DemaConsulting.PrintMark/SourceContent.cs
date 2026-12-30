namespace DemaConsulting.PrintMark;

/// <summary>
///     What a file of a project that is not Markdown contributes to the document: the block that the parser makes without
///     reading the text of the file as Markdown.
/// </summary>
internal interface ISourceContent
{
    /// <summary>
    ///     Makes the block of the content.
    /// </summary>
    /// <param name="sourceName">The name of the source the content is of.</param>
    /// <returns>The block.</returns>
    Block ToBlock(string sourceName);
}

/// <summary>
///     A listing: the lines of a code or text file, shown like a fenced code block that has a caption.
/// </summary>
/// <param name="Text">The lines to show, joined by line feeds, without a trailing line feed.</param>
/// <param name="Language">The language that colors the lines, or <see langword="null"/> for plain text.</param>
/// <param name="FirstLine">The number, in the file, of the first line shown, which locates a diagnostic about the text.</param>
/// <param name="Options">The line numbers, highlighted lines, caption, and label of the listing, or <see langword="null"/> for none.</param>
internal sealed record ListingContent(string Text, string? Language, int FirstLine, CodeOptions? Options) : ISourceContent
{
    /// <inheritdoc />
    public Block ToBlock(string sourceName) => new CodeBlock(Text, Language, sourceName, FirstLine, Options);
}

/// <summary>
///     A figure: the picture in a file, placed with an optional caption.
/// </summary>
/// <param name="Picture">The picture, whose path is the name of the file (it is looked for next to the source).</param>
/// <param name="Alt">The alternative text, or an empty string for a decorative picture.</param>
/// <param name="Caption">The caption text, or <see langword="null"/> for a figure with no caption.</param>
/// <param name="Label">The cross-reference label such as <c>fig:flow</c>, or <see langword="null"/>.</param>
internal sealed record FigureContent(PictureRef Picture, string Alt, string? Caption, string? Label) : ISourceContent
{
    /// <inheritdoc />
    public Block ToBlock(string sourceName) =>
        new FigureBlock(Picture, Alt, Caption is { Length: > 0 } ? [new TextRun(Caption)] : [], null, sourceName, 1) { Label = Label };
}
