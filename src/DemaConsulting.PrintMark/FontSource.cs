using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A font that a host holds in memory and offers as a fallback font: it draws the characters that no bundled font and
///     no fallback font of the theme has (the ideographs of Chinese and Japanese, Hangul, and so on).
/// </summary>
/// <remarks>
///     <para>
///         <b>Why a source and not a stream.</b> The bytes are read when the source is made, as for
///         <see cref="MarkdownSource"/>, <see cref="ThemeSource"/>, and <see cref="AttachmentSource"/>, so a compilation
///         never does input or output for a font, cannot fail half way, and gives the same bytes for the same input. The
///         bytes are copied, so the host can reuse its buffer afterwards, and one source can be given to any number of
///         compilations on any number of threads.
///     </para>
///     <para>
///         <b>Host fonts are not content fonts.</b> The font files that a theme names (<c>fonts</c>, and
///         <c>typography.fallback-fonts</c> to make one of them a fallback) are part of the content of the document and are
///         read through the content resolver, so the scope of the content decides which files they may be. A
///         <see cref="FontSource"/> is the choice of the program that runs the compilation: the content scope never sees
///         it, and the content cannot name it. A host font is not a family that a theme can select: no <c>font</c> or
///         <c>font-family</c> of a theme or of an SVG finds it, and it cannot hide or replace a bundled family or a font
///         of the theme. It only draws a character that nothing before it in the chain has.
///     </para>
///     <para>
///         <b>What is checked where.</b> The constructor refuses only what is a mistake of the program (a name that is null,
///         empty, or white space). What depends on the data is reported by the compilation as
///         <see cref="DiagnosticCodes.FontProblem"/> (PM0018, an error) with the name as the source of the diagnostic: empty
///         content, a font collection, a file that is not a usable font, a feature that the PDF library does not support,
///         a license that forbids embedding in a PDF file, or a font over the size limit of
///         <see cref="CompileOptions.ResourceLimits"/>. The font is then left out and the PDF file is still produced; the
///         characters that only that font had are reported as <see cref="DiagnosticCodes.MissingGlyph"/> (PM0035).
///     </para>
///     <para>
///         Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
/// <example>
///     Draw Japanese and Chinese words with a CJK font that the program holds, in a strict compilation that reads no file
///     and uses no installed font.
///     <code language="csharp">
/// using System;
/// using System.IO;
/// using DemaConsulting.PrintMark;
///
/// using var stream = File.OpenRead("NotoSansJP-Regular.ttf");
/// var cjk = FontSource.FromStream("NotoSansJP-Regular.ttf", stream);
///
/// var compiler = new PrintMarkCompiler(new CompileOptions { FallbackFonts = [cjk] });
/// var pdf = compiler.Compile([new MarkdownSource("doc.md", "Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
/// </code>
/// </example>
public sealed class FontSource
{
    /// <summary>
    ///     The private copy of the bytes.
    /// </summary>
    private readonly byte[] _content;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FontSource"/> class.
    /// </summary>
    /// <param name="name">
    ///     The name of the font for diagnostics, usually the file name it came from, such as <c>NotoSansJP-Regular.ttf</c>.
    ///     Must not be null, empty, or white space.
    /// </param>
    /// <param name="content">The bytes of the font file (TrueType or OpenType, not a collection). They are copied.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or white space.</exception>
    public FontSource(string name, ReadOnlyMemory<byte> content)
    {
        // A name that is empty would make every diagnostic about the font ambiguous, so it is a mistake of the program
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        _content = content.ToArray();
    }

    /// <summary>
    ///     Gets the name, the source of the diagnostics about this font.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the bytes of the font file: the private copy that the constructor made.
    /// </summary>
    /// <remarks>
    ///     Read-only memory over the copy, so the host cannot change what a compilation loads through it.
    /// </remarks>
    public ReadOnlyMemory<byte> Content => _content;

    /// <summary>
    ///     Gets the identity of the file that <see cref="FromFile"/> read the bytes from, or <see langword="null"/> for a
    ///     source that was not read from a file on disk.
    /// </summary>
    /// <remarks>
    ///     Taken when the file is read, from the scope that read it, and recorded in the <see cref="FileReadLog"/> of every
    ///     compilation that uses the source, so a host cannot replace the file with an output (the source holds only the
    ///     bytes).
    /// </remarks>
    internal FileReadLog.Origin? Origin { get; init; }

    /// <summary>
    ///     Reads a font from a stream into a source.
    /// </summary>
    /// <remarks>
    ///     The stream is read to its end from its current position, and is left open for the caller. The whole content is
    ///     held in memory.
    /// </remarks>
    /// <param name="name">The name of the font for diagnostics. Must not be null, empty, or white space.</param>
    /// <param name="stream">The stream to read; must be readable. The caller owns it.</param>
    /// <returns>A source with the given name and the bytes of the stream.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="name"/> is empty or white space, or <paramref name="stream"/> cannot be read.
    /// </exception>
    /// <exception cref="IOException">Thrown when reading the stream fails; the exception of the stream is not changed.</exception>
    /// <example>
    ///     Read a font that is a resource of the program.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var stream = new MemoryStream(new byte[] { 0, 1, 0, 0 });
    /// var font = FontSource.FromStream("Cjk.ttf", stream);
    /// Console.WriteLine($"{font.Name}, {font.Content.Length} bytes");
    /// </code>
    /// </example>
    public static FontSource FromStream(string name, Stream stream)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream cannot be read.", nameof(stream));
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return new FontSource(name, buffer.ToArray());
    }

    /// <summary>
    ///     Reads a font file through a file scope into a source named after the path it was read from.
    /// </summary>
    /// <remarks>
    ///     Reading is the only side effect. The scope is the scope of the host (it is never the scope of the content), and it
    ///     decides everything about the path, as for <see cref="MarkdownSource.FromFile(Scope, string)"/>. The source
    ///     keeps the identity of the file, so a compilation that uses it records the file in its <see cref="FileReadLog"/>
    ///     and refuses to replace it with an output.
    /// </remarks>
    /// <param name="scope">The file scope through which the file is read. Must not be null; the caller owns it.</param>
    /// <param name="path">Path of the file to read. Must not be null, empty, or white space.</param>
    /// <returns>A source whose name is <paramref name="path"/> and whose bytes are the content of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown, before anything is read, when <paramref name="path"/> is empty or white space, or when it is malformed
    ///     (<see cref="PathException"/>).
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Thrown when the scope refuses the path (<see cref="PathAccessException"/>) or the operating system denies access.
    /// </exception>
    /// <exception cref="IOException">
    ///     Thrown (as <see cref="FileNotFoundException"/> or another <see cref="IOException"/>) when the file cannot be
    ///     read; the caller decides how to report it.
    /// </exception>
    /// <example>
    ///     Read a font file that the host may read and offer it as a fallback font.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var cjk = FontSource.FromFile(scope, "fonts/NotoSansJP-Regular.ttf");
    /// var options = new CompileOptions { FallbackFonts = [cjk] };
    /// Console.WriteLine($"{cjk.Name}, {cjk.Content.Length} bytes, {options.FallbackFonts.Count} fallback font(s)");
    /// </code>
    /// </example>
    public static FontSource FromFile(Scope scope, string path)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var bytes = scope.ReadAllBytes(path);
        return new FontSource(path, bytes) { Origin = FileReadLog.Capture(scope, path) };
    }
}
