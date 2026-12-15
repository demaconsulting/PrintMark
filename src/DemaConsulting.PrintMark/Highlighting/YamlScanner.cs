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
        var flowDepth = 0;
        var offset = 0;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var indent = line.Length - line.TrimStart(' ').Length;
            if (flowDepth > 0)
            {
                // A flow collection that started on an earlier line continues: only values, no keys or dashes
                ScanValue(line, offset, indent, indent, spans, ref flowDepth);
                offset += raw.Length + 1;
                continue;
            }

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

            blockParent = ScanLine(line, offset, indent, spans, ref flowDepth);
            offset += raw.Length + 1;
        }

        return spans;
    }

    /// <summary>
    ///     Scans one line that is not part of a block scalar.
    /// </summary>
    /// <param name="line">The line without its line ending.</param>
    /// <param name="offset">The offset of the line in the text.</param>
    /// <param name="indent">The number of leading spaces of the line.</param>
    /// <param name="spans">Receives the spans of the line.</param>
    /// <param name="flowDepth">The nesting depth of flow collections (<c>[]</c> and <c>{}</c>) that are open at the end of the line.</param>
    /// <returns>The indentation that a block scalar started by this line is nested under, or -1 when none starts.</returns>
    private static int ScanLine(string line, int offset, int indent, List<TokenSpan> spans, ref int flowDepth)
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

        return ScanValue(line, offset, p, indent, spans, ref flowDepth);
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
    ///     Scans the value part of a line: anchors, tags, quoted strings, block scalar headers, scalars, flow collections,
    ///     and comments.
    /// </summary>
    /// <param name="line">The line without its line ending.</param>
    /// <param name="offset">The offset of the line in the text.</param>
    /// <param name="p">The index in the line where the value part starts.</param>
    /// <param name="indent">The number of leading spaces of the line.</param>
    /// <param name="spans">Receives the spans of the line.</param>
    /// <param name="flowDepth">The nesting depth of open flow collections; updated for the brackets of the line.</param>
    /// <returns>The indentation of a block scalar that the value starts, or -1.</returns>
    private static int ScanValue(string line, int offset, int p, int indent, List<TokenSpan> spans, ref int flowDepth)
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
            else if (c is '[' or '{')
            {
                flowDepth++;
                spans.Add(new TokenSpan(offset + p, 1, TokenKind.Punctuation));
                p++;
            }
            else if (flowDepth > 0 && c is ']' or '}' or ',' or ':')
            {
                if (c is ']' or '}')
                {
                    flowDepth--;
                }

                spans.Add(new TokenSpan(offset + p, 1, TokenKind.Punctuation));
                p++;
            }
            else if (c is '&' or '*' or '!')
            {
                var end = FlowOrSpaceEnd(line, p, flowDepth > 0);
                spans.Add(new TokenSpan(offset + p, end - p, TokenKind.Preprocessor));
                p = end;
            }
            else if (c is '"' or '\'')
            {
                var end = QuotedEnd(line, p);
                var isKey = flowDepth > 0 && FollowedByColon(line, end);
                spans.Add(new TokenSpan(offset + p, end - p, isKey ? TokenKind.Property : TokenKind.String));
                p = end;
            }
            else if (flowDepth == 0 && c is '|' or '>')
            {
                var end = line.IndexOf(' ', p);
                end = end < 0 ? line.Length : end;
                spans.Add(new TokenSpan(offset + p, end - p, TokenKind.Punctuation));
                return indent;
            }
            else
            {
                p = flowDepth > 0 ? ScanFlowScalar(line, offset, p, spans) : ScanScalar(line, offset, p, spans);
            }
        }

        return -1;
    }

    /// <summary>
    ///     Finds the end of an anchor, alias, or tag: the next space, and inside a flow collection also a bracket or a comma.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="p">The index of the first character of the anchor, alias, or tag.</param>
    /// <param name="inFlow">Whether the text is inside a flow collection.</param>
    /// <returns>The index after the token.</returns>
    private static int FlowOrSpaceEnd(string line, int p, bool inFlow)
    {
        var end = p + 1;
        while (end < line.Length && line[end] != ' ' && !(inFlow && line[end] is ',' or ']' or '}'))
        {
            end++;
        }

        return end;
    }

    /// <summary>
    ///     Tests whether a colon follows the text at an index, with only spaces between: a flow mapping key.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The index after the key.</param>
    /// <returns><see langword="true"/> when the next character that is not a space is a colon.</returns>
    private static bool FollowedByColon(string line, int index)
    {
        while (index < line.Length && line[index] == ' ')
        {
            index++;
        }

        return index < line.Length && line[index] == ':';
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
        var kind = ClassifyScalar(scalar);

        if (kind != TokenKind.Plain)
        {
            spans.Add(new TokenSpan(offset + p, scalar.Length, kind));
        }

        return Math.Max(end, p + 1);
    }

    /// <summary>
    ///     Scans a plain scalar inside a flow collection: it ends at a comma, a bracket, a brace, a colon that separates
    ///     a key from its value, or a comment. A scalar that a colon follows is a key.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="offset">The offset of the line in the text.</param>
    /// <param name="p">The index of the first character of the scalar.</param>
    /// <param name="spans">Receives the span of the scalar when it is not plain.</param>
    /// <returns>The offset after the scalar; always past <paramref name="p"/>.</returns>
    private static int ScanFlowScalar(string line, int offset, int p, List<TokenSpan> spans)
    {
        var end = p;
        while (end < line.Length)
        {
            var ch = line[end];
            if (ch is ',' or ']' or '}' or '[' or '{'
                || (ch == ':' && (end + 1 == line.Length || line[end + 1] is ' ' or ',' or ']' or '}'))
                || (ch == '#' && end > p && line[end - 1] == ' '))
            {
                break;
            }

            end++;
        }

        var scalar = line[p..end].TrimEnd();
        var kind = scalar.Length > 0 && FollowedByColon(line, end) ? TokenKind.Property : ClassifyScalar(scalar);
        if (kind != TokenKind.Plain)
        {
            spans.Add(new TokenSpan(offset + p, scalar.Length, kind));
        }

        return Math.Max(end, p + 1);
    }

    /// <summary>
    ///     Classifies a plain scalar: a constant (<c>true</c>, <c>null</c>, and the like), a number, or plain text.
    /// </summary>
    /// <param name="scalar">The scalar text.</param>
    /// <returns><see cref="TokenKind.Keyword"/>, <see cref="TokenKind.Number"/>, or <see cref="TokenKind.Plain"/>.</returns>
    private static TokenKind ClassifyScalar(string scalar) => scalar switch
    {
        "true" or "false" or "null" or "~" or "True" or "False" or "Null" or "yes" or "no" or "on" or "off" => TokenKind.Keyword,
        _ when double.TryParse(scalar, NumberStyles.Float, CultureInfo.InvariantCulture, out _) || scalar.StartsWith("0x", StringComparison.Ordinal) => TokenKind.Number,
        _ => TokenKind.Plain
    };
}
