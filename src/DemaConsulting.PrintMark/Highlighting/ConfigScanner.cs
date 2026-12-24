namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     Scans the line-oriented configuration formats INI and TOML: comments, sections and tables, keys, and values
///     (strings, numbers and dates, and constants).
/// </summary>
internal static class ConfigScanner
{
    /// <summary>
    ///     What the TOML scan remembers from line to line.
    /// </summary>
    private sealed class TomlState
    {
        /// <summary>Gets or sets the quote character of the multi-line string that is open, or <c>\0</c> when none is.</summary>
        public char Multiline { get; set; }

        /// <summary>Gets the brackets and braces of the arrays and inline tables that are open.</summary>
        public List<char> Open { get; } = [];

        /// <summary>Gets or sets a value indicating whether a key is expected next (in an inline table).</summary>
        public bool ExpectKey { get; set; }
    }

    /// <summary>
    ///     Scans INI text (also properties and editor configuration files).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> ScanIni(string text)
    {
        var spans = new List<TokenSpan>();
        var offset = 0;
        foreach (var raw in text.Split('\n'))
        {
            ScanIniLine(raw, offset, spans);
            offset += raw.Length + 1;
        }

        return spans;
    }

    /// <summary>
    ///     Scans TOML text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> ScanToml(string text)
    {
        var spans = new List<TokenSpan>();
        var state = new TomlState();
        var offset = 0;
        foreach (var raw in text.Split('\n'))
        {
            ScanTomlLine(raw, offset, state, spans);
            offset += raw.Length + 1;
        }

        return spans;
    }

    /// <summary>
    ///     Scans one line of INI text: a comment, a <c>[section]</c>, or <c>key = value</c> (or <c>key: value</c>).
    /// </summary>
    private static void ScanIniLine(string line, int offset, List<TokenSpan> spans)
    {
        var p = FirstNonBlank(line);
        if (p >= line.Length)
        {
            return;
        }

        if (line[p] is ';' or '#')
        {
            Add(spans, offset, p, line.Length, TokenKind.Comment);
            return;
        }

        if (line[p] == '[')
        {
            var close = line.IndexOf(']', p);
            var end = close < 0 ? line.Length : close + 1;
            Add(spans, offset, p, end, TokenKind.Preprocessor);
            ScanIniValue(line, offset, end, spans);
            return;
        }

        var delimiter = line.IndexOfAny(['=', ':'], p);
        if (delimiter <= p)
        {
            return;
        }

        Add(spans, offset, p, KeyEnd(line, p, delimiter), TokenKind.Property);
        Add(spans, offset, delimiter, delimiter + 1, TokenKind.Punctuation);
        ScanIniValue(line, offset, delimiter + 1, spans);
    }

    /// <summary>
    ///     Finds the end of a key: the text before its delimiter without the white space in front of the delimiter.
    /// </summary>
    private static int KeyEnd(string line, int start, int delimiter)
    {
        var end = delimiter;
        while (end > start && line[end - 1] is ' ' or '\t')
        {
            end--;
        }

        return end;
    }

    /// <summary>
    ///     Scans the value of an INI line: quoted strings, constants, numbers, and a trailing comment.
    /// </summary>
    private static void ScanIniValue(string line, int offset, int from, List<TokenSpan> spans)
    {
        var i = from;
        while (i < line.Length)
        {
            var c = line[i];
            if (char.IsWhiteSpace(c) || c == ',')
            {
                i++;
                continue;
            }

            if (c is ';' or '#' && (i == from || char.IsWhiteSpace(line[i - 1])))
            {
                Add(spans, offset, i, line.Length, TokenKind.Comment);
                return;
            }

            if (c is '"' or '\'')
            {
                i = Quoted(line, offset, i, spans);
                continue;
            }

            var j = i;
            while (j < line.Length && !char.IsWhiteSpace(line[j]) && line[j] != ',')
            {
                j++;
            }

            var kind = Constant(line[i..j], false);
            Add(spans, offset, i, j, kind);
            i = j;
        }
    }

    /// <summary>
    ///     Scans a quoted string on one line (a backslash protects the next character in a double-quoted one).
    /// </summary>
    /// <returns>The offset after the string, or the end of the line when it is not closed.</returns>
    private static int Quoted(string line, int offset, int i, List<TokenSpan> spans)
    {
        var quote = line[i];
        var j = i + 1;
        while (j < line.Length && line[j] != quote)
        {
            j += quote == '"' && line[j] == '\\' ? 2 : 1;
        }

        var end = Math.Min(j + 1, line.Length);
        Add(spans, offset, i, end, TokenKind.String);
        return end;
    }

    /// <summary>
    ///     Classifies a bare value: a constant, a number or date, or plain text.
    /// </summary>
    /// <param name="word">The text of the value.</param>
    /// <param name="toml">Whether the rules are those of TOML (only lower-case <c>true</c> and <c>false</c>).</param>
    private static TokenKind Constant(string word, bool toml)
    {
        if (toml ? word is "true" or "false" : word.ToLowerInvariant() is "true" or "false" or "yes" or "no" or "on" or "off")
        {
            return TokenKind.Keyword;
        }

        return IsNumber(word) ? TokenKind.Number : TokenKind.Plain;
    }

    /// <summary>
    ///     Determines whether a bare value is a number or a date or time: it starts with a digit (after a sign), or it is
    ///     <c>inf</c> or <c>nan</c>, and has nothing but the characters that numbers, dates, and times are written with.
    /// </summary>
    private static bool IsNumber(string word)
    {
        var s = word.TrimStart('+', '-');
        if (s is "inf" or "nan")
        {
            return true;
        }

        return s.Length > 0 && char.IsAsciiDigit(s[0]) && s.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '.' or ':' or '-' or '+');
    }

    /// <summary>
    ///     Finds the first character of a line that is not white space.
    /// </summary>
    private static int FirstNonBlank(string line)
    {
        var p = 0;
        while (p < line.Length && line[p] is ' ' or '\t')
        {
            p++;
        }

        return p;
    }

    /// <summary>
    ///     Adds a span for a stretch of a line when it is not empty.
    /// </summary>
    private static void Add(List<TokenSpan> spans, int offset, int start, int end, TokenKind kind)
    {
        if (kind != TokenKind.Plain && end > start)
        {
            spans.Add(new TokenSpan(offset + start, end - start, kind));
        }
    }

    /// <summary>
    ///     Scans one line of TOML.
    /// </summary>
    private static void ScanTomlLine(string line, int offset, TomlState state, List<TokenSpan> spans)
    {
        var p = 0;
        if (state.Multiline != '\0')
        {
            p = ContinueMultiline(line, offset, state, spans);
        }
        else if (state.Open.Count == 0)
        {
            p = ScanTomlStatement(line, offset, spans);
        }

        ScanTomlValues(line, offset, p, state, spans);
    }

    /// <summary>
    ///     Scans the start of a TOML line that is not inside an array, an inline table, or a string: a table header or a
    ///     key with its equal sign.
    /// </summary>
    /// <returns>The offset where the scan of values continues; the end of the line when the line is a comment or a header.</returns>
    private static int ScanTomlStatement(string line, int offset, List<TokenSpan> spans)
    {
        var p = FirstNonBlank(line);
        if (p >= line.Length)
        {
            return p;
        }

        if (line[p] == '[')
        {
            var isArray = line.AsSpan(p).StartsWith("[[", StringComparison.Ordinal);
            var close = line.IndexOf(isArray ? "]]" : "]", p, StringComparison.Ordinal);
            var end = close + (isArray ? 2 : 1);
            end = close < 0 ? line.Length : end;
            Add(spans, offset, p, end, TokenKind.Preprocessor);
            return end;
        }

        var keyEnd = KeyScan(line, p);
        if (keyEnd == p)
        {
            return p;
        }

        Add(spans, offset, p, keyEnd, TokenKind.Property);
        return keyEnd;
    }

    /// <summary>
    ///     Finds the end of a bare, quoted, or dotted key that starts at an offset.
    /// </summary>
    /// <returns>The offset after the key; the start when no key starts there.</returns>
    private static int KeyScan(string line, int start)
    {
        var p = start;
        while (p < line.Length)
        {
            if (line[p] is '"' or '\'')
            {
                var close = line.IndexOf(line[p], p + 1);
                p = close < 0 ? line.Length : close + 1;
            }
            else
            {
                var bare = p;
                while (p < line.Length && (char.IsAsciiLetterOrDigit(line[p]) || line[p] is '_' or '-'))
                {
                    p++;
                }

                if (p == bare)
                {
                    break;
                }
            }

            if (p >= line.Length || line[p] != '.')
            {
                break;
            }

            p++;
        }

        return p;
    }

    /// <summary>
    ///     Continues a multi-line string that an earlier line opened.
    /// </summary>
    /// <returns>The offset after the closing quotes when the string ends on this line; the end of the line otherwise.</returns>
    private static int ContinueMultiline(string line, int offset, TomlState state, List<TokenSpan> spans)
    {
        var close = FindClosing(line, 0, state.Multiline);
        if (close < 0)
        {
            Add(spans, offset, 0, line.Length, TokenKind.String);
            return line.Length;
        }

        Add(spans, offset, 0, close, TokenKind.String);
        state.Multiline = '\0';
        return close;
    }

    /// <summary>
    ///     Finds the end of the three closing quotes of a multi-line string (up to two more quotes may follow them).
    /// </summary>
    /// <returns>The offset after the closing quotes; -1 when the line does not close the string.</returns>
    private static int FindClosing(string line, int from, char quote)
    {
        var j = from;
        while (j < line.Length)
        {
            if (quote == '"' && line[j] == '\\')
            {
                j += 2;
                continue;
            }

            if (line[j] == quote && j + 2 < line.Length && line[j + 1] == quote && line[j + 2] == quote)
            {
                j += 3;
                var extra = 0;
                while (j < line.Length && line[j] == quote && extra < 2)
                {
                    j++;
                    extra++;
                }

                return j;
            }

            j++;
        }

        return -1;
    }

    /// <summary>
    ///     Scans the values of a TOML line from an offset: strings, arrays, inline tables, constants, numbers and dates,
    ///     and a comment.
    /// </summary>
    private static void ScanTomlValues(string line, int offset, int from, TomlState state, List<TokenSpan> spans)
    {
        var p = from;
        while (p < line.Length)
        {
            var c = line[p];
            if (char.IsWhiteSpace(c))
            {
                p++;
                continue;
            }

            if (c == '#')
            {
                Add(spans, offset, p, line.Length, TokenKind.Comment);
                return;
            }

            p = ScanTomlItem(line, offset, p, state, spans);
        }
    }

    /// <summary>
    ///     Scans one item of a TOML value: a key inside an inline table, a string, punctuation, or a bare value.
    /// </summary>
    /// <returns>The offset after the item.</returns>
    private static int ScanTomlItem(string line, int offset, int p, TomlState state, List<TokenSpan> spans)
    {
        var c = line[p];
        if (state.ExpectKey && c is not ('{' or '}' or ',' or '='))
        {
            var keyEnd = KeyScan(line, p);
            state.ExpectKey = false;
            if (keyEnd > p)
            {
                Add(spans, offset, p, keyEnd, TokenKind.Property);
                return keyEnd;
            }
        }

        if (c is '"' or '\'')
        {
            return ScanTomlString(line, offset, p, state, spans);
        }

        if (c is '[' or '{' or ']' or '}' or ',' or '=')
        {
            ScanTomlPunctuation(c, state);
            Add(spans, offset, p, p + 1, TokenKind.Punctuation);
            return p + 1;
        }

        var j = p;
        while (j < line.Length && !char.IsWhiteSpace(line[j]) && line[j] is not (',' or ']' or '}' or '=' or '#'))
        {
            j++;
        }

        j = Math.Max(j, p + 1);
        Add(spans, offset, p, j, Constant(line[p..j], true));
        return j;
    }

    /// <summary>
    ///     Updates the nesting of arrays and inline tables for a bracket, a brace, or a comma.
    /// </summary>
    private static void ScanTomlPunctuation(char c, TomlState state)
    {
        switch (c)
        {
            case '[' or '{':
                state.Open.Add(c);
                state.ExpectKey = c == '{';
                break;
            case ']' or '}':
                if (state.Open.Count > 0)
                {
                    state.Open.RemoveAt(state.Open.Count - 1);
                }

                state.ExpectKey = false;
                break;
            case ',':
                state.ExpectKey = state.Open.Count > 0 && state.Open[^1] == '{';
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Scans a TOML string: basic or literal, on one line or opening a multi-line string.
    /// </summary>
    /// <returns>The offset after the string, or the end of the line when it is not closed or continues on the next line.</returns>
    private static int ScanTomlString(string line, int offset, int p, TomlState state, List<TokenSpan> spans)
    {
        var quote = line[p];
        if (p + 2 < line.Length && line[p + 1] == quote && line[p + 2] == quote)
        {
            var close = FindClosing(line, p + 3, quote);
            if (close < 0)
            {
                state.Multiline = quote;
                close = line.Length;
            }

            Add(spans, offset, p, close, TokenKind.String);
            return close;
        }

        return Quoted(line, offset, p, spans);
    }
}
