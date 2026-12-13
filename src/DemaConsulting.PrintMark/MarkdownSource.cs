namespace DemaConsulting.PrintMark;

/// <summary>
///     A named piece of Markdown text that forms all or part of one document.
/// </summary>
/// <remarks>
///     <para>
///         The name travels with the text so that diagnostics can say which file a problem is in, and so that a
///         document without an explicit title can be named after its first source. Several sources are compiled as
///         one document in the order supplied; each is parsed on its own, so a link reference definition or a front
///         matter block belongs to the source that contains it.
///     </para>
///     <para>
///         Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
public sealed record MarkdownSource
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MarkdownSource"/> record.
    /// </summary>
    /// <param name="name">
    ///     Name used in diagnostics, usually the path the text came from. Must not be null or empty.
    /// </param>
    /// <param name="text">The Markdown text. Must not be null; may be empty.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty.</exception>
    public MarkdownSource(string name, string text)
    {
        // Reject values that would make every later diagnostic or title ambiguous
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(text);

        Name = name;
        Text = text;
    }

    /// <summary>
    ///     Gets the name of the source, used in diagnostics.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the Markdown text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Reads a Markdown file into a source named after the path it was read from.
    /// </summary>
    /// <remarks>
    ///     The file is read as UTF-8 (a byte order mark is honored), which is what Markdown files use in practice;
    ///     reading is the only side effect. The path is kept exactly as supplied so that diagnostics show the path
    ///     the caller knows.
    /// </remarks>
    /// <param name="path">Path of the file to read. Must not be null or empty.</param>
    /// <returns>A source whose name is <paramref name="path"/> and whose text is the content of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty.</exception>
    /// <exception cref="IOException">
    ///     Thrown (as <see cref="FileNotFoundException"/>, <see cref="DirectoryNotFoundException"/>, or another
    ///     <see cref="IOException"/>) when the file cannot be read; the caller decides how to report it.
    /// </exception>
    public static MarkdownSource FromFile(string path)
    {
        // Validate first so that a null path is reported against the right parameter name
        ArgumentException.ThrowIfNullOrEmpty(path);

        return new MarkdownSource(path, File.ReadAllText(path, System.Text.Encoding.UTF8));
    }
}
