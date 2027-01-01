using System.Text;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the TextDecoder class of the Compiler unit: the one decoder of every text input, which decodes UTF-8
///     (with or without a byte order mark), converts UTF-16 and UTF-32 text that has a byte order mark, and reports the line
///     and the byte offset of the first byte of a file that is not clean text (invalid UTF-8, a NUL or other control
///     character, mixed encodings), with a hint when the pattern is recognizable.
/// </summary>
public class TextDecoderTests
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>
    ///     The replacement character that stands for each byte that is not valid UTF-8.
    /// </summary>
    private const char Replacement = (char)0xFFFD;

    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    /// <summary>
    ///     Proves that plain text and text after a UTF-8 byte order mark decode to the text without the mark and are clean.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextDecoder_Decode_Utf8_IsCleanWithAndWithoutAByteOrderMark(bool withBom)
    {
        // Arrange: text with a non-ASCII character, and the same after a byte order mark
        var body = Encoding.UTF8.GetBytes("# Title\r\n\r\nCaf\u00E9 \u2713 \U0001F600\r\n");
        var bytes = withBom ? Join(Utf8Bom, body) : body;

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert: no mark in the text, no fault, and no conversion
        Assert.Equal("# Title\r\n\r\nCaf\u00E9 \u2713 \U0001F600\r\n", decoded.Text);
        Assert.Null(decoded.Fault);
        Assert.False(decoded.Converted);
        Assert.Equal("UTF-8", decoded.Encoding);
        Assert.Null(decoded.ToDiagnostic("Input file 'a.md'", "a.md"));
    }

    /// <summary>
    ///     Proves that an empty file is clean text.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_EmptyFile_IsCleanEmptyText()
    {
        // Act
        var decoded = TextDecoder.Decode([]);

        // Assert
        Assert.Equal(string.Empty, decoded.Text);
        Assert.Null(decoded.Fault);
        Assert.False(decoded.Converted);
    }

    /// <summary>
    ///     Proves that text that is valid UTF-8 but was decoded with the wrong code page earlier (a check mark that became
    ///     three other characters) is not reported: the bytes are clean, and only the characters are wrong.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_ValidUtf8FromAWrongCodePage_IsNotReported()
    {
        // Arrange: the check mark as UTF-8, read as Windows-1252 and written as UTF-8 again
        var text = "\u00E2\u0153\u201C done";

        // Act
        var decoded = TextDecoder.Decode(Encoding.UTF8.GetBytes(text));

        // Assert
        Assert.Equal(text, decoded.Text);
        Assert.Null(decoded.Fault);
    }

    /// <summary>
    ///     Proves that tab, line feed, carriage return, and form feed are text, and that the other control characters below
    ///     U+0020 are not.
    /// </summary>
    [Theory]
    [InlineData(0x09, false)]
    [InlineData(0x0A, false)]
    [InlineData(0x0C, false)]
    [InlineData(0x0D, false)]
    [InlineData(0x7F, false)]
    [InlineData(0x00, true)]
    [InlineData(0x01, true)]
    [InlineData(0x08, true)]
    [InlineData(0x0B, true)]
    [InlineData(0x0E, true)]
    [InlineData(0x1B, true)]
    [InlineData(0x1F, true)]
    public void TextDecoder_Decode_ControlCharacters_OnlyTheWhitespaceOnesAreText(int value, bool reported)
    {
        // Arrange: a character between two letters
        var bytes = Join(Ascii("a"), [(byte)value], Ascii("b"));

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert: reported at offset 1 of line 1, or clean
        Assert.Equal(reported, decoded.Fault is not null);
        if (reported)
        {
            Assert.Equal((1, 1), (decoded.Fault!.Line, decoded.Fault.ByteOffset));
            Assert.Contains(value == 0 ? "NUL byte" : $"U+{value:X4}", decoded.Fault.Reason, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the text is still produced for a file that has a NUL byte: the character is kept as it was read.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_NulByte_KeepsTheCharacterInTheText()
    {
        // Act
        var decoded = TextDecoder.Decode(Join(Ascii("a"), [0], Ascii("b")));

        // Assert
        Assert.Equal("a\0b", decoded.Text);
        Assert.Equal("a NUL byte", decoded.Fault!.Reason);
    }

    /// <summary>
    ///     Proves that a lone invalid byte is reported with its line and its offset (a byte order mark counts), is replaced by
    ///     U+FFFD in the text, and comes with the hint about a code page.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_LoneInvalidByte_IsReportedAtItsLineAndOffsetAndReplaced()
    {
        // Arrange: a Windows-1252 e acute on the third line of a file that has a byte order mark
        var bytes = Join(Utf8Bom, Ascii("one\ntwo\r\nCaf"), [0xE9], Ascii(" ok\n"));

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert
        Assert.Equal("one\ntwo\r\nCaf" + Replacement + " ok\n", decoded.Text);
        var fault = decoded.Fault!;
        Assert.Equal((3, 3 + 12), (fault.Line, fault.ByteOffset));
        Assert.Equal("an invalid byte 0xE9", fault.Reason);
        Assert.Contains("Windows-1252", fault.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a character that is cut off at the end of the file is reported.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_CharacterCutOffAtTheEnd_IsReported()
    {
        // Act: the first two bytes of the three of a check mark
        var decoded = TextDecoder.Decode(Join(Ascii("ok "), [0xE2, 0x9C]));

        // Assert
        Assert.Equal("a character cut off at the end of the file", decoded.Fault!.Reason);
        Assert.Equal(3, decoded.Fault.ByteOffset);
    }

    /// <summary>
    ///     Proves that a carriage return, a line feed, and a carriage return with a line feed each end one line when the line
    ///     of a fault is counted.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_LineOfAFault_CountsEachKindOfLineBreakOnce()
    {
        // Act: a lone carriage return, a line feed, a pair, and then a NUL byte
        var decoded = TextDecoder.Decode(Join(Ascii("a\rb\nc\r\n"), [0]));

        // Assert: the NUL is on line 4
        Assert.Equal(4, decoded.Fault!.Line);
    }

    /// <summary>
    ///     Proves the case of the issue: a file that a shell wrote as UTF-8 with a byte order mark and then appended to as
    ///     UTF-16LE is reported at the first NUL byte, on the line after the UTF-8 text, and the hint says UTF-16LE.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_Utf8ThenUtf16Le_IsReportedWithAUtf16LeHint()
    {
        // Arrange: PowerShell 5.1: Out-File -Encoding UTF8, then >> appends UTF-16LE (no byte order mark)
        var bytes = Join(Utf8Bom, Ascii("# Report\r\n"), Encoding.Unicode.GetBytes("The following reports are ready\r\n"));

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert: the first NUL is the second byte of the first UTF-16 character (after 3 + 10 + 1 bytes)
        var fault = decoded.Fault!;
        Assert.Equal((2, 14), (fault.Line, fault.ByteOffset));
        Assert.Equal("a NUL byte", fault.Reason);
        Assert.Contains("UTF-16LE", fault.Hint, StringComparison.Ordinal);
        Assert.Contains("alternating NUL bytes", fault.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same mix with a UTF-16LE byte order mark in the middle is reported at the first byte that is not
    ///     UTF-8 (the byte 0xFF of the mark), still with the UTF-16LE hint.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_Utf8ThenUtf16LeWithAMark_IsReportedAtTheMark()
    {
        // Arrange
        var bytes = Join(Ascii("# Report\r\n"), Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("Text\r\n"));

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert
        Assert.Equal((2, 10), (decoded.Fault!.Line, decoded.Fault.ByteOffset));
        Assert.Equal("an invalid byte 0xFF", decoded.Fault.Reason);
        Assert.Contains("UTF-16LE", decoded.Fault.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that UTF-16 text without a byte order mark (every other byte NUL) is recognized as little-endian or
    ///     big-endian text from where its last character ends.
    /// </summary>
    [Theory]
    [InlineData(false, "UTF-16LE")]
    [InlineData(true, "UTF-16BE")]
    public void TextDecoder_Decode_Utf16WithoutAMark_IsReportedWithTheByteOrder(bool bigEndian, string expected)
    {
        // Arrange
        var bytes = new UnicodeEncoding(bigEndian, false).GetBytes("Plain text of a report\r\nSecond line\r\n");

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert
        Assert.Equal("UTF-8", decoded.Encoding);
        Assert.Contains(expected, decoded.Fault!.Hint, StringComparison.Ordinal);
        Assert.Equal(bigEndian ? 0 : 1, decoded.Fault.ByteOffset);
    }

    /// <summary>
    ///     Proves that a file with NUL bytes that are not alternating gets the hint about a binary file.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_ScatteredNulBytes_GetTheBinaryHint()
    {
        // Act
        var decoded = TextDecoder.Decode(Join(Ascii("text with a few bytes"), [0], Ascii(" of binary data and more text of many "), [0, 0, 0]));

        // Assert
        Assert.Contains("binary", decoded.Fault!.Hint, StringComparison.Ordinal);
        Assert.DoesNotContain("looks like", decoded.Fault.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a control character other than NUL has no hint, because no code page is to blame.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_EscapeCharacter_HasNoHint()
    {
        // Act
        var decoded = TextDecoder.Decode(Join(Ascii("red "), [0x1B], Ascii("[31mtext")));

        // Assert
        Assert.Null(decoded.Fault!.Hint);
    }

    /// <summary>
    ///     Proves that UTF-16 and UTF-32 text with a byte order mark is converted, in both byte orders, and that each
    ///     conversion is clean text in the named encoding.
    /// </summary>
    [Theory]
    [InlineData("UTF-16LE")]
    [InlineData("UTF-16BE")]
    [InlineData("UTF-32LE")]
    [InlineData("UTF-32BE")]
    public void TextDecoder_Decode_WideTextWithAByteOrderMark_IsConverted(string name)
    {
        // Arrange: text with a non-ASCII character and a character outside the basic plane
        const string text = "# Title\r\nCaf\u00E9 \u2713 \U0001F600\r\n\tend\f";
        Encoding encoding = name switch
        {
            "UTF-16LE" => new UnicodeEncoding(false, true),
            "UTF-16BE" => new UnicodeEncoding(true, true),
            "UTF-32LE" => new UTF32Encoding(false, true),
            _ => new UTF32Encoding(true, true)
        };
        var bytes = Join(encoding.GetPreamble(), encoding.GetBytes(text));

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert: the text without the mark, no fault, a conversion, and the note that says so
        Assert.Equal(text, decoded.Text);
        Assert.Null(decoded.Fault);
        Assert.True(decoded.Converted);
        Assert.Equal(name, decoded.Encoding);
        var note = decoded.ToDiagnostic("Input file 'a.md'", "a.md")!;
        Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.TextConverted, "a.md", (int?)null), (note.Severity, note.Code, note.Source, note.Line));
        Assert.Equal($"Input file 'a.md' is {name} text with a byte order mark; it was converted to UTF-8 text. Save the file as UTF-8 to avoid the conversion.", note.Message);
    }

    /// <summary>
    ///     Proves that text with a UTF-16 byte order mark that is not clean text in that encoding is reported, with the
    ///     encoding in the message: a NUL character, an unpaired surrogate, and a byte that is left over.
    /// </summary>
    [Theory]
    [InlineData("nul", 2 + 2, "a NUL byte")]
    [InlineData("surrogate", 2 + 4, "an unpaired surrogate")]
    [InlineData("low-surrogate", 2 + 2, "an unpaired surrogate")]
    [InlineData("odd", 2 + 4, "a character cut off at the end of the file")]
    public void TextDecoder_Decode_Utf16TextThatIsNotClean_IsReportedWithItsOffset(string kind, int offset, string reason)
    {
        // Arrange: "a" then the problem, then "b" (each character is two bytes after the mark)
        var unit = (ushort value) => new[] { (byte)(value & 0xFF), (byte)(value >> 8) };
        var body = kind switch
        {
            "nul" => Join(unit('a'), unit(0), unit('b')),
            "surrogate" => Join(unit('a'), unit('x'), unit(0xD800), unit('b')),
            "low-surrogate" => Join(unit('a'), unit(0xDC00), unit('b')),
            _ => Join(unit('a'), unit('b'), [0x41])
        };
        var bytes = Join(Encoding.Unicode.GetPreamble(), body);

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert
        var fault = decoded.Fault!;
        Assert.Equal(("UTF-16LE", reason, offset), (decoded.Encoding, fault.Reason, fault.ByteOffset));
        var diagnostic = decoded.ToDiagnostic("Input file 'a.md'", "a.md")!;
        Assert.StartsWith("Input file 'a.md' is not valid UTF-16LE text: it has ", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that UTF-32 text that has a value that is not a Unicode character is reported, and that a UTF-16 byte order
    ///     mark is not taken for a UTF-32 one when the next two bytes are not NUL.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_Utf32_ReportsAValueThatIsNotACharacter()
    {
        // Arrange: a mark, "a", and a value past U+10FFFF
        var bytes = Join(new UTF32Encoding(false, true).GetPreamble(), [0x61, 0, 0, 0], [0x00, 0x00, 0x11, 0x00]);

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert
        Assert.Equal(("UTF-32LE", "a value that is not a Unicode character", 8), (decoded.Encoding, decoded.Fault!.Reason, decoded.Fault.ByteOffset));
        Assert.Equal("UTF-16LE", TextDecoder.Decode([0xFF, 0xFE, 0x61, 0x00, 0x00]).Encoding);
    }

    /// <summary>
    ///     Proves that a file that starts with the byte order mark of UTF-16 or UTF-32 is read in that encoding even when it
    ///     ends in the middle of a unit: the fault names that encoding, the incomplete unit, and its offset (a UTF-32LE mark
    ///     is four bytes that cannot be mistaken for UTF-16LE, so it counts whatever follows it).
    /// </summary>
    [Theory]
    [InlineData("UTF-32LE", new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x61, 0x00, 0x00, 0x00, 0x62, 0x00 }, 8)]
    [InlineData("UTF-32LE", new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x61 }, 4)]
    [InlineData("UTF-32BE", new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x00, 0x00, 0x00, 0x61, 0x00, 0x00 }, 8)]
    [InlineData("UTF-32BE", new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x00 }, 4)]
    [InlineData("UTF-16LE", new byte[] { 0xFF, 0xFE, 0x61, 0x00, 0x62 }, 4)]
    [InlineData("UTF-16BE", new byte[] { 0xFE, 0xFF, 0x00, 0x61, 0x00 }, 4)]
    public void TextDecoder_Decode_WideTextCutOffInAUnit_IsReadInItsEncodingAndReportsTheUnit(string name, byte[] bytes, int offset)
    {
        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert: the encoding of the mark, and the fault at the incomplete unit in the first line
        var fault = decoded.Fault!;
        Assert.Equal(name, decoded.Encoding);
        Assert.Equal(("a character cut off at the end of the file", offset, 1), (fault.Reason, fault.ByteOffset, fault.Line));
        Assert.Equal(DiagnosticCodes.TextNotUtf8, decoded.ToDiagnostic("Input file 'a.md'", "a.md")!.Code);
        Assert.StartsWith($"Input file 'a.md' is not valid {name} text: ", decoded.ToDiagnostic("Input file 'a.md'", "a.md")!.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the four bytes of the UTF-32LE byte order mark with nothing after them are an empty UTF-32LE file,
    ///     clean, and not a UTF-16LE file with a NUL character.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_Utf32LittleEndianMarkAlone_IsAnEmptyCleanFile()
    {
        // Act
        var decoded = TextDecoder.Decode([0xFF, 0xFE, 0x00, 0x00]);

        // Assert
        Assert.Equal(("UTF-32LE", string.Empty), (decoded.Encoding, decoded.Text));
        Assert.Null(decoded.Fault);
    }

    /// <summary>
    ///     Proves that a line and an offset in converted text count the byte order mark and the units that came before.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_Utf16Fault_CountsTheLineOfTheUnits()
    {
        // Arrange: two lines, then a control character
        var bytes = Join(Encoding.BigEndianUnicode.GetPreamble(), Encoding.BigEndianUnicode.GetBytes("a\nb\r\n\u0001"));

        // Act
        var decoded = TextDecoder.Decode(bytes);

        // Assert: after the mark, five units of two bytes
        Assert.Equal((3, 2 + (5 * 2)), (decoded.Fault!.Line, decoded.Fault.ByteOffset));
    }

    /// <summary>
    ///     Proves that the diagnostic of a fault in a file is a warning at the line of the fault that names the subject, the
    ///     line, the byte offset, and the hint, and that it is reported at another place when one is given (the fence that
    ///     includes the file).
    /// </summary>
    [Fact]
    public void TextDecoder_ToDiagnostic_Fault_IsAWarningAtTheFileOrAtTheGivenPlace()
    {
        // Arrange
        var decoded = TextDecoder.Decode(Join(Ascii("a\n"), Encoding.Unicode.GetBytes("bc\n")));

        // Act
        var inFile = decoded.ToDiagnostic("Input file 'docs/a.md'", "docs/a.md")!;
        var included = decoded.ToDiagnostic("The included file 'log.txt'", "docs/a.md", ("docs/a.md", 7))!;

        // Assert: the direct one is at the line of the fault, the included one at the fence
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.TextNotUtf8, "docs/a.md", (int?)2), (inFile.Severity, inFile.Code, inFile.Source, inFile.Line));
        Assert.Equal("Input file 'docs/a.md' is not valid UTF-8 text: it has a NUL byte at line 2, byte offset 3; the text looks like UTF-16LE (alternating NUL bytes). Save the file as UTF-8.", inFile.Message);
        Assert.Equal((DiagnosticCodes.TextNotUtf8, "docs/a.md", (int?)7), (included.Code, included.Source, included.Line));
        Assert.StartsWith("The included file 'log.txt' is not valid UTF-8 text: it has a NUL byte at line 2, byte offset 3", included.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that decoding a stream gives the same result as decoding its bytes, from the current position.
    /// </summary>
    [Fact]
    public void TextDecoder_Decode_Stream_MatchesTheBytes()
    {
        // Arrange: a stream that has been read into already
        var bytes = Join(Ascii("skip"), Utf8Bom, Ascii("text\n"), [0xFF]);
        using var stream = new MemoryStream(bytes);
        stream.Position = 4;

        // Act
        var decoded = TextDecoder.Decode(stream);

        // Assert
        Assert.Equal("text\n" + Replacement, decoded.Text);
        Assert.Equal((2, 8), (decoded.Fault!.Line, decoded.Fault.ByteOffset));
        Assert.Equal(decoded.Text, TextDecoder.Decode(bytes.AsSpan(4)).Text);
    }
}
