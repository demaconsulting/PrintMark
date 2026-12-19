using DemaConsulting.FileScope;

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
    ///     Name used in diagnostics, usually the path the text came from. Must not be null, empty, or white space.
    /// </param>
    /// <param name="text">The Markdown text. Must not be null; may be empty.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or white space.</exception>
    public MarkdownSource(string name, string text)
    {
        // Reject values that would make every later diagnostic or title ambiguous; the name is the source of a
        // diagnostic, which is never empty or white space
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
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
    ///     Reads a Markdown file through a file scope into a source named after the path it was read from.
    /// </summary>
    /// <remarks>
    ///     The file is read as UTF-8 (a byte order mark is honored), which is what Markdown files use in practice;
    ///     reading is the only side effect. The scope decides everything about the path: a relative path is resolved
    ///     against the base folder of the scope (never the working directory of the process), and the link mode and
    ///     roots of the scope govern whether the file may be read at all. The path is kept exactly as supplied so that
    ///     diagnostics show the path the caller knows.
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
    ///     Thrown when the scope refuses the path, for example a link that the link mode does not allow or a path
    ///     outside the roots (<see cref="PathAccessException"/>), or when the operating system denies access.
    /// </exception>
    /// <exception cref="IOException">
    ///     Thrown (as <see cref="FileNotFoundException"/> or another <see cref="IOException"/>) when the file cannot be
    ///     read; the caller decides how to report it.
    /// </exception>
    /// <example>
    ///     Read a Markdown file and compile it to bytes; a missing file or a path that the scope refuses throws.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var source = MarkdownSource.FromFile(scope, "guide.md");
    /// var pdf = new PrintMarkCompiler().Compile([source], out var result);
    /// Console.WriteLine($"{source.Name}: {pdf.Length} bytes, {result.PageCount} page(s)");
    /// </code>
    /// </example>
    public static MarkdownSource FromFile(Scope scope, string path)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return new MarkdownSource(path, scope.ReadAllText(path));
    }
}
