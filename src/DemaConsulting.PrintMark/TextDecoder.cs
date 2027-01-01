#pragma warning disable RS0030 // This is the one place that turns the bytes of an input into text, so it may use the banned decoding calls
using System.Buffers;
using System.Text;

namespace DemaConsulting.PrintMark;

/// <summary>
///     What the bytes of a text input decode to, and what was found out about them on the way.
/// </summary>
/// <param name="Text">The text, with U+FFFD in place of every byte that is not valid in the encoding (the byte order mark is not part of it).</param>
/// <param name="Encoding">The name of the encoding that the bytes were read as: <c>UTF-8</c>, <c>UTF-16LE</c>, <c>UTF-16BE</c>, <c>UTF-32LE</c>, or <c>UTF-32BE</c>.</param>
/// <param name="Fault">The first thing that is wrong with the bytes, or <see langword="null"/> when they are clean text.</param>
internal sealed record TextDecoding(string Text, string Encoding, TextFault? Fault)
{
    /// <summary>
    ///     Gets a value that tells whether the file was not UTF-8 and was converted (it started with a UTF-16 or UTF-32 byte
    ///     order mark).
    /// </summary>
    public bool Converted => !string.Equals(Encoding, TextDecoder.Utf8, StringComparison.Ordinal);

    /// <summary>
    ///     Makes the diagnostic that the decoding calls for: a warning (<see cref="DiagnosticCodes.TextNotUtf8"/>) when the bytes
    ///     are not clean text, a note (<see cref="DiagnosticCodes.TextConverted"/>) when clean text was converted from UTF-16 or
    ///     UTF-32, and nothing otherwise.
    /// </summary>
    /// <param name="subject">What was read, as the start of a sentence, for example <c>Input file 'docs/a.md'</c>.</param>
    /// <param name="source">The file that the diagnostic is reported in when <paramref name="at"/> is <see langword="null"/>.</param>
    /// <param name="at">
    ///     Where to report the diagnostic instead of in the file itself (the file and line of the fence that includes it, or of
    ///     the entry of the project file that lists it), or <see langword="null"/> to report it in <paramref name="source"/> at
    ///     the line of the problem.
    /// </param>
    /// <returns>The diagnostic, or <see langword="null"/> when there is nothing to report.</returns>
    public Diagnostic? ToDiagnostic(string subject, string source, (string Source, int? Line)? at = null)
    {
        if (Fault is { } fault)
        {
            var hint = fault.Hint is null ? string.Empty : "; " + fault.Hint;
            return new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TextNotUtf8,
                $"{subject} is not valid {Encoding} text: it has {fault.Reason} at line {fault.Line}, byte offset {fault.ByteOffset}{hint}. Save the file as UTF-8.",
                at?.Source ?? source,
                at is { } place ? place.Line : fault.Line);
        }

        return Converted
            ? new Diagnostic(
                DiagnosticSeverity.Info,
                DiagnosticCodes.TextConverted,
                $"{subject} is {Encoding} text with a byte order mark; it was converted to UTF-8 text. Save the file as UTF-8 to avoid the conversion.",
                at?.Source ?? source,
                at?.Line)
            : null;
    }
}

/// <summary>
///     The first byte of a text input that makes it something other than clean text.
/// </summary>
/// <param name="Line">The one-based line that the byte is on.</param>
/// <param name="ByteOffset">The zero-based offset of the byte from the start of the file (a byte order mark counts).</param>
/// <param name="Reason">What is wrong, for the middle of a sentence: <c>a NUL byte</c>, <c>an invalid byte 0xFF</c>, and so on.</param>
/// <param name="Hint">What the bytes look like and how to fix the producer, or <see langword="null"/> when the pattern is not recognized.</param>
internal sealed record TextFault(int Line, int ByteOffset, string Reason, string? Hint);

/// <summary>
///     The one decoder of every text input of PrintMark: Markdown files, front matter, metadata files, project files, theme
///     files, the files that fenced <c>include=</c> blocks show, and the code and text files that a project lists.
/// </summary>
/// <remarks>
///     <para>
///         The rules are the same for every input. An optional UTF-8 byte order mark is fine. A file that starts with a UTF-16
///         or UTF-32 byte order mark and is clean text in that encoding is converted, and the conversion is reported as a note.
///         A file that is not valid UTF-8, that has a NUL byte or another C0 control character (anything below U+0020 except
///         tab, line feed, carriage return, and form feed), or that mixes encodings (UTF-8 text followed by UTF-16 text, with
///         alternating NUL bytes) is reported as a warning that names the line and the byte offset of the first offending
///         byte, and a hint when the pattern is recognizable. The text is still produced, with U+FFFD in place of each invalid
///         byte, so that a document is built as it always was unless strict mode turns the warning into an error.
///     </para>
///     <para>
///         Only the bytes are judged: text that is valid UTF-8 but was decoded with the wrong code page earlier (for example
///         <c>âœ“</c> for a check mark) cannot be told from correct text and is not reported. The decision never looks at a
///         path.
///     </para>
/// </remarks>
internal static class TextDecoder
{
    /// <summary>
    ///     The name of the encoding of the input that needs no conversion.
    /// </summary>
    public const string Utf8 = "UTF-8";

    /// <summary>
    ///     The UTF-8 decoder that replaces each invalid sequence with U+FFFD, as the readers that PrintMark used did.
    /// </summary>
    private static readonly UTF8Encoding LenientUtf8 = new(false, false);

    /// <summary>
    ///     Decodes the bytes of a text input.
    /// </summary>
    /// <param name="bytes">The whole content of the file.</param>
    /// <returns>The text and what was found out about the bytes.</returns>
    public static TextDecoding Decode(ReadOnlySpan<byte> bytes)
    {
        // A UTF-32LE byte order mark starts like a UTF-16LE one, so it is tried first. The four bytes are unambiguous: a
        // file that starts with them is UTF-32, also when its last unit is cut off (the fault names the incomplete unit)
        if (bytes.StartsWith<byte>([0xFF, 0xFE, 0x00, 0x00]))
        {
            return DecodeWide(bytes, 4, false, "UTF-32LE");
        }

        if (bytes.StartsWith<byte>([0x00, 0x00, 0xFE, 0xFF]))
        {
            return DecodeWide(bytes, 4, true, "UTF-32BE");
        }

        if (bytes.StartsWith<byte>([0xFF, 0xFE]))
        {
            return DecodeWide(bytes, 2, false, "UTF-16LE");
        }

        if (bytes.StartsWith<byte>([0xFE, 0xFF]))
        {
            return DecodeWide(bytes, 2, true, "UTF-16BE");
        }

        var start = bytes.StartsWith<byte>([0xEF, 0xBB, 0xBF]) ? 3 : 0;
        var body = bytes[start..];
        return new TextDecoding(LenientUtf8.GetString(body), Utf8, FindUtf8Fault(body, start));
    }

    /// <summary>
    ///     Decodes the content of a stream from its current position to its end.
    /// </summary>
    /// <param name="stream">The readable stream; the caller keeps ownership.</param>
    /// <returns>The text and what was found out about the bytes.</returns>
    public static TextDecoding Decode(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Decode(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    /// <summary>
    ///     Decodes a file that starts with a UTF-16 or UTF-32 byte order mark.
    /// </summary>
    /// <param name="bytes">The whole content, byte order mark included.</param>
    /// <param name="bom">The length of the byte order mark, which is also the size of one code unit.</param>
    /// <param name="bigEndian">Whether the units are big-endian.</param>
    /// <param name="name">The name of the encoding.</param>
    /// <returns>The text and what was found out about the bytes.</returns>
    private static TextDecoding DecodeWide(ReadOnlySpan<byte> bytes, int bom, bool bigEndian, string name)
    {
        var body = bytes[bom..];
        Encoding encoding = bom == 2 ? new UnicodeEncoding(bigEndian, false, false) : new UTF32Encoding(bigEndian, false, false);
        return new TextDecoding(encoding.GetString(body), name, FindWideFault(body, bom, bigEndian));
    }

    /// <summary>
    ///     Tells whether a character is a C0 control character that text does not have: anything below U+0020 except tab, line
    ///     feed, carriage return, and form feed.
    /// </summary>
    /// <param name="value">The character.</param>
    /// <returns><see langword="true"/> when the character does not belong in text.</returns>
    private static bool IsForbiddenControl(uint value) => value < 0x20 && value is not (0x09 or 0x0A or 0x0C or 0x0D);

    /// <summary>
    ///     Names a control character for a message.
    /// </summary>
    /// <param name="value">The character.</param>
    /// <returns>A NUL byte, or the control character with its code point.</returns>
    private static string ControlName(uint value) => value == 0 ? "a NUL byte" : $"the control character U+{value:X4}";

    /// <summary>
    ///     Finds the first byte of UTF-8 text that is invalid or is a control character that text does not have.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="start">The length of the byte order mark, added to the offset that is reported.</param>
    /// <returns>The fault, or <see langword="null"/> when the text is clean.</returns>
    private static TextFault? FindUtf8Fault(ReadOnlySpan<byte> body, int start)
    {
        var index = 0;
        while (index < body.Length)
        {
            // Bytes below 0x80 are whole characters, so the common case of ASCII needs no decoder
            if (body[index] < 0x80)
            {
                if (IsForbiddenControl(body[index]))
                {
                    return Utf8Fault(body, start, index, ControlName(body[index]), controlOrNul: true);
                }

                index++;
                continue;
            }

            var status = Rune.DecodeFromUtf8(body[index..], out _, out var consumed);
            if (status != OperationStatus.Done)
            {
                var reason = status == OperationStatus.NeedMoreData
                    ? "a character cut off at the end of the file"
                    : $"an invalid byte 0x{body[index]:X2}";
                return Utf8Fault(body, start, index, reason, controlOrNul: false);
            }

            index += consumed;
        }

        return null;
    }

    /// <summary>
    ///     Makes the fault of UTF-8 text at an index, with the line and the hint.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="start">The length of the byte order mark.</param>
    /// <param name="index">The index of the offending byte in <paramref name="body"/>.</param>
    /// <param name="reason">What is wrong.</param>
    /// <param name="controlOrNul">Whether the byte is a control character (so that the hint does not blame a code page).</param>
    /// <returns>The fault.</returns>
    private static TextFault Utf8Fault(ReadOnlySpan<byte> body, int start, int index, string reason, bool controlOrNul)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (body[i] == 0x0A || (body[i] == 0x0D && (i + 1 >= body.Length || body[i + 1] != 0x0A)))
            {
                line++;
            }
        }

        return new TextFault(line, start + index, reason, HintFor(body, controlOrNul));
    }

    /// <summary>
    ///     Recognizes what the bytes look like, to tell the reader what to fix.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="controlOrNul">Whether the first offending byte is a control character and not an invalid byte.</param>
    /// <returns>A short description of the pattern, or <see langword="null"/>.</returns>
    private static string? HintFor(ReadOnlySpan<byte> body, bool controlOrNul)
    {
        var first = body.IndexOf((byte)0);
        if (first < 0)
        {
            return controlOrNul ? null : "it may be text in a code page such as Windows-1252";
        }

        // UTF-16 text of mostly ASCII characters has a NUL at every second byte, whatever came before it in the file
        var region = body[first..];
        var nulCount = region.Count((byte)0);
        var aligned = 0;
        for (var i = 0; i < region.Length; i += 2)
        {
            if (region[i] == 0)
            {
                aligned++;
            }
        }

        if (nulCount >= 2 && nulCount * 5 >= region.Length && aligned * 10 >= nulCount * 9)
        {
            return $"the text looks like {Utf16OrderOf(body, first)} (alternating NUL bytes)";
        }

        return "the file may be binary, or UTF-16 or UTF-32 text without a byte order mark";
    }

    /// <summary>
    ///     Tells the byte order of UTF-16 text that has a NUL at every second byte from a known position, from its last
    ///     character: the high byte (NUL) comes last in little-endian text and first in big-endian text.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="first">The index of the first NUL byte, which has the parity of the others.</param>
    /// <returns>The name of the encoding, without the order when the last character does not tell it.</returns>
    private static string Utf16OrderOf(ReadOnlySpan<byte> body, int first)
    {
        var last = body.Length - 1;
        if ((last - first) % 2 == 0 && body[last] == 0)
        {
            return "UTF-16LE";
        }

        if (last >= 1 && (last - 1 - first) % 2 == 0 && body[last - 1] == 0 && body[last] != 0)
        {
            return "UTF-16BE";
        }

        return "UTF-16";
    }

    /// <summary>
    ///     Finds the first fault of text in UTF-16 or UTF-32: a unit that is not a character, a NUL or another control
    ///     character that text does not have, or bytes that end in the middle of a unit.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="start">The length of the byte order mark, added to the offset that is reported.</param>
    /// <param name="bigEndian">Whether the units are big-endian.</param>
    /// <returns>The fault, or <see langword="null"/> when the text is clean.</returns>
    private static TextFault? FindWideFault(ReadOnlySpan<byte> body, int start, bool bigEndian)
    {
        // The byte order mark is as long as a code unit (two bytes for UTF-16, four for UTF-32)
        var size = start;
        var units = body.Length / size;
        var unit = 0;
        while (unit < units)
        {
            var value = UnitAt(body, unit, size, bigEndian);

            // A high surrogate followed by a low one is one character (two units)
            if (size == 2 && value is >= 0xD800 and <= 0xDBFF && unit + 1 < units && UnitAt(body, unit + 1, size, bigEndian) is >= 0xDC00 and <= 0xDFFF)
            {
                unit += 2;
                continue;
            }

            if (WideReason(value, size) is { } reason)
            {
                return new TextFault(WideLine(body, unit, size, bigEndian), start + (unit * size), reason, null);
            }

            unit++;
        }

        return body.Length % size == 0
            ? null
            : new TextFault(WideLine(body, units, size, bigEndian), start + (units * size), "a character cut off at the end of the file", null);
    }

    /// <summary>
    ///     Says what is wrong with a code unit of UTF-16 or UTF-32 text that is not the start of a surrogate pair.
    /// </summary>
    /// <param name="value">The value of the unit.</param>
    /// <param name="size">The size of a unit in bytes.</param>
    /// <returns>What is wrong, or <see langword="null"/> when the unit is a character that text may have.</returns>
    private static string? WideReason(uint value, int size)
    {
        if (IsForbiddenControl(value))
        {
            return ControlName(value);
        }

        if (value is >= 0xD800 and <= 0xDFFF)
        {
            return size == 2 ? "an unpaired surrogate" : "a value that is not a Unicode character";
        }

        return size == 4 && value > 0x10FFFF ? "a value that is not a Unicode character" : null;
    }

    /// <summary>
    ///     Reads one code unit of UTF-16 or UTF-32 text.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="unit">The index of the unit.</param>
    /// <param name="size">The size of a unit in bytes.</param>
    /// <param name="bigEndian">Whether the units are big-endian.</param>
    /// <returns>The value of the unit.</returns>
    private static uint UnitAt(ReadOnlySpan<byte> body, int unit, int size, bool bigEndian)
    {
        uint value = 0;
        for (var i = 0; i < size; i++)
        {
            value = (value << 8) | body[(unit * size) + (bigEndian ? i : size - 1 - i)];
        }

        return value;
    }

    /// <summary>
    ///     Counts the line that a unit is on in UTF-16 or UTF-32 text.
    /// </summary>
    /// <param name="body">The bytes after the byte order mark.</param>
    /// <param name="unit">The index of the unit.</param>
    /// <param name="size">The size of a unit in bytes.</param>
    /// <param name="bigEndian">Whether the units are big-endian.</param>
    /// <returns>The one-based line.</returns>
    private static int WideLine(ReadOnlySpan<byte> body, int unit, int size, bool bigEndian)
    {
        var line = 1;
        var units = body.Length / size;
        for (var i = 0; i < unit; i++)
        {
            var value = UnitAt(body, i, size, bigEndian);
            if (value == 0x0A || (value == 0x0D && (i + 1 >= units || UnitAt(body, i + 1, size, bigEndian) != 0x0A)))
            {
                line++;
            }
        }

        return line;
    }
}
