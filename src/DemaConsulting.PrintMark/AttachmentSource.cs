using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A file that a host holds in memory and embeds in the PDF file as an associated file of PDF/A-3: the machine-readable
///     record that belongs to the document (a JSON or XML file, a data set, the source of a chart).
/// </summary>
/// <remarks>
///     <para>
///         <b>Why a source and not a stream.</b> The bytes are read when the source is made, as for
///         <see cref="MarkdownSource"/> and <see cref="ThemeSource"/>, so a compilation never does input or output for
///         an attachment, cannot fail half way, and gives the same bytes for the same input. The bytes are copied, so the
///         host can reuse or change its buffer afterwards, and one source can be given to any number of compilations on
///         any number of threads.
///     </para>
///     <para>
///         <b>What is checked where.</b> The constructor refuses only what is a mistake of the program (a name that is
///         null, empty, or white space; a relationship that is not a defined value). What depends on the data is reported
///         by the compilation as the diagnostic <see cref="DiagnosticCodes.AttachmentProblem"/> (PM0058): a name that is not
///         a relative path of names (rooted, a <c>.</c> or <c>..</c> part, a colon or control character), a media type that
///         is not <c>type/subtype</c>, or a name that an earlier attachment has. Such an attachment is left out and the
///         PDF file is still written. The name is checked as text inside the PDF file; it is never a path that is
///         opened, so the check is not a decision about a file.
///     </para>
///     <para>
///         <b>Limits.</b> The bytes are already in the memory of the host, so <see cref="CompileOptions.ResourceLimits"/>
///         (which governs what is read through a resolver) does not apply to them. An attached PDF file is itself checked
///         by the PDF/A checker when a PDF/A level is chosen, and a PDF file that does not conform can raise
///         <see cref="DiagnosticCodes.PdfAFinding"/> (PM0034).
///     </para>
///     <para>
///         Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
/// <example>
///     Embed a JSON record next to the document as the data that the document presents, and check that it is in the file.
///     <code language="csharp">
/// using System;
/// using System.Text;
/// using DemaConsulting.PrintMark;
///
/// var record = new AttachmentSource("record.json", Encoding.UTF8.GetBytes("{\"id\": 42}"))
/// {
///     MediaType = "application/json",
///     Description = "Machine-readable record",
///     Relationship = AttachmentRelationship.Data
/// };
///
/// var compiler = new PrintMarkCompiler(new CompileOptions
/// {
///     PdfA = PdfALevel.A3u,
///     Attachments = [record]
/// });
/// var pdf = compiler.Compile([new MarkdownSource("report.md", "# Report")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
/// </code>
/// </example>
public sealed class AttachmentSource
{
    /// <summary>
    ///     The private copy of the bytes.
    /// </summary>
    private readonly byte[] _content;

    /// <summary>
    ///     The relationship, validated when it is set.
    /// </summary>
    private AttachmentRelationship _relationship = AttachmentRelationship.Supplement;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AttachmentSource"/> class.
    /// </summary>
    /// <param name="name">
    ///     The name of the file inside the PDF file, a relative path of names such as <c>data/record.json</c> (a backslash
    ///     is written as a slash). Must not be null, empty, or white space.
    /// </param>
    /// <param name="content">The bytes of the file, which may be empty. They are copied.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or white space.</exception>
    public AttachmentSource(string name, ReadOnlyMemory<byte> content)
    {
        // A name that is empty would make every diagnostic about the attachment ambiguous, so it is a mistake of the program
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        _content = content.ToArray();
    }

    /// <summary>
    ///     Gets the name as given, the source of the diagnostics about this attachment.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the bytes of the file: the private copy that the constructor made.
    /// </summary>
    /// <remarks>
    ///     Read-only memory over the copy, so the host cannot change what a compilation embeds through it.
    /// </remarks>
    public ReadOnlyMemory<byte> Content => _content;

    /// <summary>
    ///     Gets the media (MIME) type, or <see langword="null"/> (the default) to take it from the extension of
    ///     <see cref="Name"/> as a file of a project does (<c>application/octet-stream</c> for an unknown extension).
    /// </summary>
    /// <remarks>
    ///     A value must be <c>type/subtype</c> without parameters (RFC 6838 restricted names); another value is reported as
    ///     PM0058 when the file is embedded, and the attachment is left out. The type is written in lower case, so that
    ///     the bytes do not depend on how the host spelled it. Text that is empty or white space is invalid: only
    ///     <see langword="null"/> means "derive it".
    /// </remarks>
    public string? MediaType { get; init; }

    /// <summary>
    ///     Gets the description that viewers show, or <see langword="null"/> (the default) for none.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    ///     Gets how the file relates to the document: <see cref="AttachmentRelationship.Supplement"/> by default, as for the
    ///     extra files of a project.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value that is set is not a defined value.</exception>
    public AttachmentRelationship Relationship
    {
        get => _relationship;
        init => _relationship = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The relationship is not defined.");
    }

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
    ///     Reads a file from a stream into a source.
    /// </summary>
    /// <remarks>
    ///     The stream is read to its end from its current position, and is left open for the caller. The whole content is
    ///     held in memory.
    /// </remarks>
    /// <param name="name">The name of the file inside the PDF file. Must not be null, empty, or white space.</param>
    /// <param name="stream">The stream to read; must be readable. The caller owns it.</param>
    /// <returns>A source with the given name, the bytes of the stream, and the default properties.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="name"/> is empty or white space, or <paramref name="stream"/> cannot be read.
    /// </exception>
    /// <exception cref="IOException">Thrown when reading the stream fails; the exception of the stream is not changed.</exception>
    /// <example>
    ///     Attach the bytes of a stream, for example a resource of the program.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using System.Text;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var stream = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));
    /// var data = AttachmentSource.FromStream("data/table.csv", stream);
    /// var compiler = new PrintMarkCompiler(new CompileOptions { Attachments = [data] });
    /// var pdf = compiler.Compile([new MarkdownSource("a.md", "# A")], out var result);
    /// Console.WriteLine($"{data.MediaType ?? "derived"}, {pdf.Length} bytes, success: {result.Success}");
    /// </code>
    /// </example>
    public static AttachmentSource FromStream(string name, Stream stream)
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
        return new AttachmentSource(name, buffer.ToArray());
    }

    /// <summary>
    ///     Reads a file through a file scope into a source.
    /// </summary>
    /// <remarks>
    ///     Reading is the only side effect. The scope decides everything about the path, as for
    ///     <see cref="MarkdownSource.FromFile(Scope, string)"/>. The source keeps the identity of the file, so a compilation
    ///     that uses it records the file in its <see cref="FileReadLog"/> and refuses to replace it with an output.
    /// </remarks>
    /// <param name="scope">The file scope through which the file is read. Must not be null; the caller owns it.</param>
    /// <param name="path">Path of the file to read. Must not be null, empty, or white space.</param>
    /// <param name="name">
    ///     The name of the file inside the PDF file, or <see langword="null"/> (the default) for the file name of
    ///     <paramref name="path"/> without its folders.
    /// </param>
    /// <returns>A source with the bytes of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown, before anything is read, when <paramref name="path"/> or a given <paramref name="name"/> is empty or
    ///     white space, or when the path is malformed (<see cref="PathException"/>).
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Thrown when the scope refuses the path (<see cref="PathAccessException"/>) or the operating system denies access.
    /// </exception>
    /// <exception cref="IOException">
    ///     Thrown (as <see cref="FileNotFoundException"/> or another <see cref="IOException"/>) when the file cannot be
    ///     read; the caller decides how to report it.
    /// </exception>
    /// <example>
    ///     Attach a file that the host may read, under a name of its own.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var data = AttachmentSource.FromFile(scope, "data/measurements.json", "record.json");
    /// Console.WriteLine($"{data.Name}, {data.Content.Length} bytes");
    /// </code>
    /// </example>
    public static AttachmentSource FromFile(Scope scope, string path, string? name = null)
    {
        // Validate first so that a null argument is reported against the right parameter name
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (name is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
        }

        var bytes = scope.ReadAllBytes(path);
        return new AttachmentSource(name ?? FileNameOf(path), bytes) { Origin = FileReadLog.Capture(scope, path) };
    }

    /// <summary>
    ///     Makes the file that the renderer embeds, or says what is wrong with this source.
    /// </summary>
    /// <remarks>
    ///     The name is written with forward slashes and must pass <see cref="AttachmentFile.IsValidName"/>; a given media
    ///     type must pass <see cref="AttachmentFile.IsValidMediaType"/> and is written in lower case, and a missing one is
    ///     taken from the extension of the name. The bytes are copied again, so that the renderer never shares the private
    ///     copy of the source.
    /// </remarks>
    /// <param name="problem">Receives what is wrong, as a phrase that starts with the name, or an empty string.</param>
    /// <returns>The file, or <see langword="null"/> when the name or the media type is not usable.</returns>
    internal AttachmentFile? ToAttachmentFile(out string problem)
    {
        // The name is checked first: a bad name says more about the entry than a bad media type
        if (!AttachmentFile.IsValidName(Name, out var nameProblem))
        {
            problem = $"The attachment name '{Name}' {nameProblem}.";
            return null;
        }

        var name = Name.Replace('\\', '/');
        string mediaType;
        if (MediaType is null)
        {
            mediaType = AttachmentFile.MediaTypeOf(name);
        }
        else if (AttachmentFile.IsValidMediaType(MediaType, out var mediaTypeProblem))
        {
            mediaType = AttachmentFile.NormalizeMediaType(MediaType);
        }
        else
        {
            problem = $"The media type '{MediaType}' of the attachment '{Name}' {mediaTypeProblem}.";
            return null;
        }

        problem = string.Empty;
        return new AttachmentFile(name, _content.ToArray(), mediaType, Description, AttachmentFile.ToPdf(Relationship));
    }

    /// <summary>
    ///     Takes the file name from a path of the file scope, for the name of an attachment read from a file: the text after
    ///     the last slash of either kind.
    /// </summary>
    /// <remarks>
    ///     This is only a suggestion for a name inside the PDF file, made after the file was read through the scope; no
    ///     decision about which file may be read depends on it.
    /// </remarks>
    /// <param name="path">The path as given to the scope.</param>
    /// <returns>The last part of the path; empty when the path ends with a slash.</returns>
    private static string FileNameOf(string path)
    {
        var cut = path.LastIndexOfAny(['/', '\\']);
        return cut < 0 ? path : path[(cut + 1)..];
    }
}
