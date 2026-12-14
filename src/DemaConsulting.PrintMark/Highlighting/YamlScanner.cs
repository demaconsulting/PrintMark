using System.Globalization;

namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     Scans YAML line by line: comments, keys, quoted strings, numbers and constants, anchors and tags, and block scalars.
/// </summary>
internal static class YamlScanner
{
    /// <summary>
    ///     Scans YAML text.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> Scan(string text)
    {
        var spans = new List<TokenSpan>();
        var blockParent = -1;
        var offset = 0;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var indent = line.Length - line.TrimStart(' ').Length;
            if (blockParent >= 0)
            {
                if (line.Trim().Length == 0)
                {
                    offset += raw.Length + 1;
                    continue;
                }

                if (indent > blockParent)
                {
                    spans.Add(new TokenSpan(offset + indent, line.Length - indent, TokenKind.String));
                    offset += raw.Length + 1;
                    continue;
                }

            }

            blockParent = ScanLine(line, offset, indent, spans);
            offset += raw.Length + 1;
        }

        return spans;
    }

    /// <summary>
    ///     Scans one line that is not part of a block scalar.
    /// </summary>
    /// <returns>The indentation that a block scalar started by this line is nested under, or -1 when none starts.</returns>
    private static int ScanLine(string line, int offset, int indent, List<TokenSpan> spans)
    {
        var p = indent;
        if (p >= line.Length)
        {
            return -1;
        }

        if (line[p] == '#')
        {
            spans.Add(new TokenSpan(offset + p, line.Length - p, TokenKind.Comment));
            return -1;
        }

        if ((string.CompareOrdinal(line, p, "---", 0, 3) == 0 || string.CompareOrdinal(line, p, "...", 0, 3) == 0) && (line.Length == p + 3 || line[p + 3] == ' '))
        {
            spans.Add(new TokenSpan(offset + p, 3, TokenKind.Punctuation));
            p += 3;
        }

        // Sequence dashes
        while (p < line.Length && line[p] == '-' && (p + 1 == line.Length || line[p + 1] == ' '))
        {
            spans.Add(new TokenSpan(offset + p, 1, TokenKind.Punctuation));
            p++;
            while (p < line.Length && line[p] == ' ')
            {
                p++;
            }
        }

        var colon = FindKeyColon(line, p);
        if (colon >= 0)
        {
            spans.Add(new TokenSpan(offset + p, colon - p, TokenKind.Property));
            spans.Add(new TokenSpan(offset + colon, 1, TokenKind.Punctuation));
            p = colon + 1;
        }

        return ScanValue(line, offset, p, indent, spans);
    }

    /// <summary>
    ///     Finds the colon that ends a key.
    /// </summary>
    /// <returns>The offset of the colon, or -1 when the text from the offset is not a key.</returns>
    private static int FindKeyColon(string line, int p)
    {
        if (p >= line.Length || line[p] is '{' or '[' or '#' or '|' or '>' or '&' or '*' or '!')
        {
            return -1;
        }

        var j = p;
        if (line[p] is '"' or '\'')
        {
            var quote = line[p];
            j = p + 1;
            while (j < line.Length && line[j] != quote)
            {
                j += quote == '"' && line[j] == '\\' ? 2 : 1;
            }

            j++;
        }

        for (; j < line.Length; j++)
        {
            if (line[j] == ':' && (j + 1 == line.Length || line[j + 1] == ' '))
            {
                return j;
            }

            if (line[j] == '#' && j > p && line[j - 1] == ' ')
            {
                return -1;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Scans the value part of a line: anchors, tags, quoted strings, block scalar headers, scalars, and comments.
    /// </summary>
    /// <returns>The indentation of a block scalar that the value starts, or -1.</returns>
    private static int ScanValue(string line, int offset, int p, int indent, List<TokenSpan> spans)
    {
        while (p < line.Length)
        {
            var c = line[p];
            if (c == ' ')
            {
                p++;
            }
            else if (c == '#')
            {
                spans.Add(new TokenSpan(offset + p, line.Length - p, TokenKind.Comment));
                return -1;
            }
            else if (c is '&' or '*' or '!')
            {
                var end = line.IndexOf(' ', p);
                end = end < 0 ? line.Length : end;
                spans.Add(new TokenSpan(offset + p, end - p, TokenKind.Preprocessor));
                p = end;
            }
            else if (c is '"' or '\'')
            {
                var end = QuotedEnd(line, p);
                spans.Add(new TokenSpan(offset + p, end - p, TokenKind.String));
                p = end;
            }
            else if (c is '|' or '>')
            {
                var end = line.IndexOf(' ', p);
                end = end < 0 ? line.Length : end;
                spans.Add(new TokenSpan(offset + p, end - p, TokenKind.Punctuation));
                return indent;
            }
            else
            {
                p = ScanScalar(line, offset, p, spans);
            }
        }

        return -1;
    }

    /// <summary>
    ///     Finds the end of a quoted scalar on the line.
    /// </summary>
    private static int QuotedEnd(string line, int p)
    {
        var quote = line[p];
        var j = p + 1;
        while (j < line.Length)
        {
            if (quote == '"' && line[j] == '\\')
            {
                j += 2;
                continue;
            }

            if (line[j] == quote)
            {
                if (quote == '\'' && j + 1 < line.Length && line[j + 1] == '\'')
                {
                    j += 2;
                    continue;
                }

                return j + 1;
            }

            j++;
        }

        return line.Length;
    }

    /// <summary>
    ///     Scans a plain scalar up to a comment or the end of the line, coloring constants and numbers.
    /// </summary>
    /// <returns>The offset after the scalar.</returns>
    private static int ScanScalar(string line, int offset, int p, List<TokenSpan> spans)
    {
        var end = line.IndexOf(" #", p, StringComparison.Ordinal);
        end = end < 0 ? line.Length : end;
        var scalar = line[p..end].TrimEnd();
        var kind = scalar switch
        {
            "true" or "false" or "null" or "~" or "True" or "False" or "Null" or "yes" or "no" or "on" or "off" => TokenKind.Keyword,
            _ when double.TryParse(scalar, NumberStyles.Float, CultureInfo.InvariantCulture, out _) || scalar.StartsWith("0x", StringComparison.Ordinal) => TokenKind.Number,
            _ => TokenKind.Plain
        };

        if (kind != TokenKind.Plain)
        {
            spans.Add(new TokenSpan(offset + p, scalar.Length, kind));
        }

        return Math.Max(end, p + 1);
    }
}
