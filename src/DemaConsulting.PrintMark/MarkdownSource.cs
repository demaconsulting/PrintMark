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
    ///     Gets what a typed file of a project contributes instead of Markdown (a listing of a code or text file, or a
    ///     figure of a picture file), or <see langword="null"/> for a source that is Markdown.
    /// </summary>
    /// <remarks>
    ///     A source with content is not parsed as Markdown: its blocks are made from the content (so a file of code that
    ///     starts with <c>---</c> has no front matter and a line of it that looks like a heading is not one). <see cref="Text"/>
    ///     is the text of the file as it was read, which <c>attachments: sources</c> embeds; for a picture it is empty.
    /// </remarks>
    internal ISourceContent? Content { get; init; }

    /// <summary>
    ///     Gets the identity of the file that a factory (<see cref="FromFile(Scope, string)"/>,
    ///     <see cref="FromResource"/>) read the text from, or <see langword="null"/> for a source that was not read from a
    ///     file on disk.
    /// </summary>
    /// <remarks>
    ///     Taken when the file is read, from the scope or resolver that read it, and recorded in the
    ///     <see cref="FileReadLog"/> of every compilation that uses the source, so an output cannot replace the file whichever
    ///     scope writes it (the source holds only the text and a name).
    /// </remarks>
    internal FileReadLog.Origin? Origin { get; init; }

    /// <summary>
    ///     Gets what reading the bytes of the file found out about them (PM0055 when they are not clean UTF-8 text, PM0056
    ///     when they were converted from UTF-16 or UTF-32), which the compilation reports with its own diagnostics, or an
    ///     empty list for a source that was not read from bytes.
    /// </summary>
    internal IReadOnlyList<Diagnostic> ReadFindings { get; init; } = [];

    /// <summary>
    ///     Gets the logical location of the source, from which every file that the source names (a picture, the data file
    ///     of a chart, a linked file) starts.
    /// </summary>
    /// <remarks>
    ///     The <see cref="Name"/> read as a logical location (forward slashes, a folder path such as <c>docs/guide.md</c>
    ///     that may start with <c>..</c>). A name that is not one (a rooted path such as <c>C:\docs\guide.md</c>) has the
    ///     root as its folder and only its file name, so a file that it names is looked for from the root of the resolver.
    /// </remarks>
    public ContentLocation Location
    {
        get
        {
            if (ContentLocation.TryParse(Name, out var location, out _))
            {
                return location;
            }

            return ContentLocation.TryParse(Path.GetFileName(Name), out var file, out _) ? file : ContentLocation.Root;
        }
    }

    /// <summary>
    ///     Reads a Markdown file through a resource resolver into a source named after the logical location it was found at.
    /// </summary>
    /// <remarks>
    ///     The resource is read as UTF-8 text by the decoder that every text input of PrintMark uses (a byte order mark is
    ///     honored, a UTF-16 or UTF-32 one is converted, and bytes that are not clean text are reported by the compilation
    ///     that uses the source, as PM0055), at most 16 MiB of it. The resolver decides
    ///     everything about the reference: a <see cref="MemoryResources"/> serves text that the host holds, a
    ///     <see cref="Scope"/> (which is a resolver) reads a file under its roots and link mode, and a refusal throws as
    ///     <see cref="ResourceResolverExtensions.Open"/> does. The name of the source is the location where the resource
    ///     was found, so a picture that the Markdown names is looked for next to it by a compilation that uses the same
    ///     resolver as <see cref="CompileOptions.Resources"/>. When the resource is a file on disk the source keeps its
    ///     identity (<see cref="Resource.Identity"/>) for the <see cref="FileReadLog"/> of the compilations that use it.
    /// </remarks>
    /// <param name="resources">The resolver the resource is read through. Must not be null; the caller owns it.</param>
    /// <param name="reference">The reference to the Markdown, as written. Must not be null, empty, or white space.</param>
    /// <param name="referrer">The location of the file that contains the reference; the root by default.</param>
    /// <returns>A source whose name is the location of the resource and whose text is its content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resources"/> or <paramref name="reference"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="reference"/> is empty or white space, or is refused as an input fault (<see cref="PathException"/>).</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the resolver refuses the reference (<see cref="PathAccessException"/>).</exception>
    /// <exception cref="IOException">Thrown (as <see cref="FileNotFoundException"/> or another <see cref="IOException"/>) when the resource is missing, too large, or cannot be read.</exception>
    /// <example>
    ///     Compile Markdown that the host holds in memory, found by reference.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// var resources = new MemoryResources().Add("docs/guide.md", "# Guide\n\nHeld in memory.\n");
    /// var source = MarkdownSource.FromResource(resources, "docs/guide.md");
    /// var pdf = new PrintMarkCompiler(new CompileOptions { Resources = resources }).Compile([source], out var result);
    /// Console.WriteLine($"{source.Name}: {pdf.Length} bytes, {result.PageCount} page(s)");
    /// </code>
    /// </example>
    public static MarkdownSource FromResource(IResourceResolver resources, string reference, ContentLocation referrer = default)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        using var resource = resources.WithLimits(new ResourceLimits()).Open(reference, referrer);
        var decoded = TextDecoder.Decode(resource.Stream);
        var name = resource.Location.IsRoot ? reference : resource.Location.Path;
        return new MarkdownSource(name, decoded.Text)
        {
            Origin = FileReadLog.Capture(resource.Identity),
            ReadFindings = FindingsOf(decoded, name)
        };
    }

    /// <summary>
    ///     Reads a Markdown file through a file scope into a source named after the path it was read from.
    /// </summary>
    /// <remarks>
    ///     The file is read as UTF-8 text by the decoder that every text input of PrintMark uses (a byte order mark is
    ///     honored, a UTF-16 or UTF-32 one is converted, and bytes that are not clean text are reported by the compilation
    ///     that uses the source, as PM0055), which is what Markdown files use in practice;
    ///     reading is the only side effect. The scope decides everything about the path: a relative path is resolved
    ///     against the base folder of the scope (never the working directory of the process), and the link mode and
    ///     roots of the scope govern whether the file may be read at all. The path is kept exactly as supplied so that
    ///     diagnostics show the path the caller knows. The source keeps the identity of the file, so a compilation that
    ///     uses it records the file in its <see cref="FileReadLog"/>, also when another scope writes the output.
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

        var decoded = TextDecoder.Decode(scope.ReadAllBytes(path));
        return new MarkdownSource(path, decoded.Text) { Origin = FileReadLog.Capture(scope, path), ReadFindings = FindingsOf(decoded, path) };
    }

    /// <summary>
    ///     Makes the findings of a decoding: the diagnostic that says the file is not clean UTF-8 text or was converted, or none.
    /// </summary>
    /// <param name="decoded">The decoding of the bytes.</param>
    /// <param name="name">The name of the source.</param>
    /// <returns>Zero or one diagnostic, reported against the source.</returns>
    private static Diagnostic[] FindingsOf(TextDecoding decoded, string name) =>
        decoded.ToDiagnostic($"Input file '{name}'", name) is { } finding ? [finding] : [];
}
