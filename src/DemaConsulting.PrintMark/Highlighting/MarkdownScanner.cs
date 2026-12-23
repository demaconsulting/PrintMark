namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     Scans Markdown: headings, emphasis, code, links, lists, quotations, tables, comments, tags, front matter, and the
///     content of fenced code, which is colored by the language that the fence names.
/// </summary>
/// <remarks>
///     The scan is approximate like all the others: it looks at one line at a time (with one line of look-ahead for
///     setext headings and tables), never fails, and never changes the text.
/// </remarks>
internal static class MarkdownScanner
{
    /// <summary>
    ///     The depth of Markdown inside Markdown fences beyond which a fence is shown as one string.
    /// </summary>
    private const int MaxNesting = 4;

    /// <summary>
    ///     An opening code fence.
    /// </summary>
    /// <param name="Marker">The fence character (a backtick or a tilde).</param>
    /// <param name="Length">The number of fence characters.</param>
    /// <param name="Language">The first word of the info string, as the highlighter names the language; null when there is none or it is not known.</param>
    private sealed record Fence(char Marker, int Length, string? Language);

    /// <summary>
    ///     Scans Markdown text.
    /// </summary>
    /// <param name="text">The Markdown.</param>
    /// <param name="depth">The number of Markdown fences that this text is inside of.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> Scan(string text, int depth)
    {
        var spans = new List<TokenSpan>();
        var position = ScanFrontMatter(text, depth, spans);
        var inTable = false;
        while (position < text.Length)
        {
            var end = LineEnd(text, position);
            if (position > 0 && text[position - 1] != '\n')
            {
                position = ScanInline(text, position, end, false, spans);
                position = position <= end ? Math.Min(end + 1, text.Length) : position;
                continue;
            }

            position = ScanLine(text, position, end, depth, ref inTable, spans);
        }

        return spans;
    }

    /// <summary>
    ///     Finds the end of the line that holds an offset (its line feed, or the end of the text).
    /// </summary>
    private static int LineEnd(string text, int i)
    {
        var end = text.IndexOf('\n', i);
        return end < 0 ? text.Length : end;
    }

    /// <summary>
    ///     Scans the YAML front matter that a document may start with, as YAML between two marker lines.
    /// </summary>
    /// <returns>The offset after the front matter; 0 when the text has none.</returns>
    private static int ScanFrontMatter(string text, int depth, List<TokenSpan> spans)
    {
        var first = LineEnd(text, 0);
        if (text[..first].TrimEnd() != "---")
        {
            return 0;
        }

        var position = first + 1;
        while (position < text.Length)
        {
            var end = LineEnd(text, position);
            if (text[position..end].TrimEnd() is "---" or "...")
            {
                spans.Add(new TokenSpan(0, 3, TokenKind.Punctuation));
                AddNested(text, first + 1, position, "yaml", depth, spans);
                spans.Add(new TokenSpan(position, 3, TokenKind.Punctuation));
                return Math.Min(end + 1, text.Length);
            }

            position = end + 1;
        }

        return 0;
    }

    /// <summary>
    ///     Adds the spans of text that another language owns (the content of a fence or the front matter); text in a
    ///     language that is not known is one string.
    /// </summary>
    private static void AddNested(string text, int start, int end, string? language, int depth, List<TokenSpan> spans)
    {
        if (end <= start)
        {
            return;
        }

        var nested = depth < MaxNesting ? CodeHighlighter.Scan(language, text[start..end], depth + 1) : null;
        if (nested is null)
        {
            spans.Add(new TokenSpan(start, end - start, TokenKind.String));
            return;
        }

        spans.AddRange(nested.Select(span => span with { Start = span.Start + start }));
    }

    /// <summary>
    ///     Scans one line that starts a block (or a whole fence that starts on it).
    /// </summary>
    /// <returns>The offset where the scan continues.</returns>
    private static int ScanLine(string text, int position, int end, int depth, ref bool inTable, List<TokenSpan> spans)
    {
        var next = Math.Min(end + 1, text.Length);
        var p = Indent(text, position, end);
        if (TryFence(text, p, end) is { } fence)
        {
            return ScanFence(text, position, end, fence, depth, spans);
        }

        if (p >= end)
        {
            inTable = false;
            return next;
        }

        var top = Indent(text, position, end, 3);
        if (top < end && IsThematicBreak(text, top, end))
        {
            AddRange(spans, top, end, TokenKind.Punctuation);
            return next;
        }

        var heading = top < end && text[top] != ' ' && text[top] != '\t' && IsHeading(text, top, end);
        var setext = !heading && top < end && IsParagraphLine(text, top, end) && IsSetext(text, next);
        if (heading || setext)
        {
            AddRange(spans, top, end, TokenKind.Keyword);
            return setext ? ScanUnderline(text, next, spans) : next;
        }

        return ScanContentLine(text, p, end, ref inTable, spans);
    }

    /// <summary>
    ///     Determines whether a line can be the text of a setext heading: it does not start a quotation, a table row, or a list
    ///     item, and is not indented as code.
    /// </summary>
    private static bool IsParagraphLine(string text, int p, int end) =>
        text[p] is not ('>' or '|' or ' ' or '\t') && ListMarkerLength(text, p, end) == 0;
    /// <summary>
    ///     Scans a line that is a table row, a reference definition, or a paragraph, list item, or quotation line.
    /// </summary>
    private static int ScanContentLine(string text, int p, int end, ref bool inTable, List<TokenSpan> spans)
    {
        var next = Math.Min(end + 1, text.Length);
        var isRow = text.IndexOf('|', p, end - p) >= 0 && (inTable || IsSeparator(text, p, end) || IsSeparatorLine(text, next));
        inTable = isRow;
        if (isRow && IsSeparator(text, p, end))
        {
            ScanSeparator(text, p, end, spans);
            return next;
        }

        var contentStart = ScanMarkers(text, p, end, spans);
        if (!isRow && ScanDefinition(text, contentStart, end, spans))
        {
            return next;
        }

        var resume = ScanInline(text, contentStart, end, isRow, spans);
        return resume <= end ? next : resume;
    }

    /// <summary>
    ///     Finds the first character of a line after its indentation (at most <paramref name="max"/> characters of it).
    /// </summary>
    private static int Indent(string text, int position, int end, int max = int.MaxValue)
    {
        var p = position;
        while (p < end && p - position < max && text[p] is ' ' or '\t')
        {
            p++;
        }

        return p;
    }

    /// <summary>
    ///     Adds a span of a line, without its trailing white space.
    /// </summary>
    private static void AddRange(List<TokenSpan> spans, int start, int end, TokenKind kind)
    {
        if (end > start)
        {
            spans.Add(new TokenSpan(start, end - start, kind));
        }
    }

    /// <summary>
    ///     Determines whether a line is an ATX heading (one to six hashes and a space or the end of the line).
    /// </summary>
    private static bool IsHeading(string text, int p, int end)
    {
        var j = p;
        while (j < end && text[j] == '#')
        {
            j++;
        }

        return j > p && j - p <= 6 && (j >= end || text[j] is ' ' or '\t' or '\r');
    }

    /// <summary>
    ///     Determines whether the line that starts at an offset is the underline of a setext heading.
    /// </summary>
    private static bool IsSetext(string text, int next) => next < text.Length && IsUnderline(text, next, LineEnd(text, next));

    /// <summary>
    ///     Determines whether a line consists of two or more equal signs or two or more dashes, and nothing else.
    /// </summary>
    private static bool IsUnderline(string text, int start, int end)
    {
        var p = Indent(text, start, end, 3);
        var marker = p < end ? text[p] : '\0';
        if (marker is not ('=' or '-'))
        {
            return false;
        }

        var j = p;
        while (j < end && text[j] == marker)
        {
            j++;
        }

        return j - p >= 2 && text[j..end].Trim().Length == 0;
    }

    /// <summary>
    ///     Adds the underline of a setext heading as a keyword.
    /// </summary>
    /// <returns>The offset after the underline.</returns>
    private static int ScanUnderline(string text, int start, List<TokenSpan> spans)
    {
        var end = LineEnd(text, start);
        var p = Indent(text, start, end);
        AddRange(spans, p, end, TokenKind.Keyword);
        return Math.Min(end + 1, text.Length);
    }

    /// <summary>
    ///     Determines whether a line is a thematic break: three or more of one of <c>-</c>, <c>*</c>, and <c>_</c>, with
    ///     only spaces between them.
    /// </summary>
    private static bool IsThematicBreak(string text, int p, int end)
    {
        var marker = text[p];
        if (marker is not ('-' or '*' or '_'))
        {
            return false;
        }

        var count = 0;
        for (var j = p; j < end; j++)
        {
            if (text[j] == marker)
            {
                count++;
            }
            else if (text[j] is not (' ' or '\t' or '\r'))
            {
                return false;
            }
        }

        return count >= 3;
    }

    /// <summary>
    ///     Determines whether a line is the delimiter row of a table: cells of dashes with optional colons, between bars.
    /// </summary>
    private static bool IsSeparator(string text, int p, int end)
    {
        var hasBar = false;
        var hasDash = false;
        for (var j = p; j < end; j++)
        {
            switch (text[j])
            {
                case '|':
                    hasBar = true;
                    break;
                case '-':
                    hasDash = true;
                    break;
                case ':' or ' ' or '\t' or '\r':
                    break;
                default:
                    return false;
            }
        }

        return hasBar && hasDash;
    }

    /// <summary>
    ///     Determines whether the line that starts at an offset is the delimiter row of a table.
    /// </summary>
    private static bool IsSeparatorLine(string text, int next) =>
        next < text.Length && IsSeparator(text, Indent(text, next, LineEnd(text, next)), LineEnd(text, next));

    /// <summary>
    ///     Adds the bars and dashes of a table delimiter row as punctuation.
    /// </summary>
    private static void ScanSeparator(string text, int p, int end, List<TokenSpan> spans)
    {
        var j = p;
        while (j < end)
        {
            if (text[j] is '|' or '-' or ':')
            {
                var start = j;
                while (j < end && text[j] is '|' or '-' or ':')
                {
                    j++;
                }

                spans.Add(new TokenSpan(start, j - start, TokenKind.Punctuation));
            }
            else
            {
                j++;
            }
        }
    }

    /// <summary>
    ///     Adds the quotation marks, the list marker, and the task box at the start of a line as punctuation.
    /// </summary>
    /// <returns>The offset where the text of the line starts.</returns>
    private static int ScanMarkers(string text, int p, int end, List<TokenSpan> spans)
    {
        var j = p;
        while (j < end && text[j] == '>')
        {
            spans.Add(new TokenSpan(j, 1, TokenKind.Punctuation));
            j++;
            j += j < end && text[j] == ' ' ? 1 : 0;
        }

        var marker = ListMarkerLength(text, j, end);
        if (marker > 0)
        {
            spans.Add(new TokenSpan(j, marker, TokenKind.Punctuation));
            j += marker;
            while (j < end && text[j] is ' ' or '\t')
            {
                j++;
            }

            if (string.CompareOrdinal(text, j, "[ ]", 0, 3) == 0 || string.CompareOrdinal(text, j, "[x]", 0, 3) == 0 || string.CompareOrdinal(text, j, "[X]", 0, 3) == 0)
            {
                spans.Add(new TokenSpan(j, 3, TokenKind.Punctuation));
                j += 3;
            }
        }

        return j;
    }

    /// <summary>
    ///     Measures the list marker (<c>-</c>, <c>*</c>, <c>+</c>, or a number with a period or a parenthesis) that starts at
    ///     an offset and is followed by a space.
    /// </summary>
    /// <returns>The length of the marker; 0 when there is none.</returns>
    private static int ListMarkerLength(string text, int j, int end)
    {
        var start = j;
        while (j < end && j - start < 9 && char.IsAsciiDigit(text[j]))
        {
            j++;
        }

        var length = j - start;
        if (length > 0 && j < end && text[j] is '.' or ')')
        {
            length++;
            j++;
        }
        else if (length == 0 && j < end && text[j] is '-' or '*' or '+')
        {
            length = 1;
            j++;
        }
        else
        {
            return 0;
        }

        return j < end && text[j] is ' ' or '\t' ? length : 0;
    }

    /// <summary>
    ///     Scans a link reference definition (<c>[id]: address "title"</c>).
    /// </summary>
    /// <returns>Whether the line is one.</returns>
    private static bool ScanDefinition(string text, int p, int end, List<TokenSpan> spans)
    {
        if (p >= end || text[p] != '[')
        {
            return false;
        }

        var close = text.IndexOf("]:", p, end - p, StringComparison.Ordinal);
        if (close < 0)
        {
            return false;
        }

        spans.Add(new TokenSpan(p, close + 2 - p, TokenKind.Property));
        var j = close + 2;
        while (j < end && text[j] is ' ' or '\t')
        {
            j++;
        }

        if (j < end)
        {
            spans.Add(new TokenSpan(j, end - j, TokenKind.String));
        }

        return true;
    }

    /// <summary>
    ///     Reads an opening code fence: up to three spaces, three or more backticks or tildes, and an info string.
    /// </summary>
    /// <returns>The fence; null when the line does not open one.</returns>
    private static Fence? TryFence(string text, int p, int end)
    {
        if (p >= end || text[p] is not ('`' or '~'))
        {
            return null;
        }

        var marker = text[p];
        var j = p;
        while (j < end && text[j] == marker)
        {
            j++;
        }

        if (j - p < 3 || (marker == '`' && text.IndexOf('`', j, end - j) >= 0))
        {
            return null;
        }

        return new Fence(marker, j - p, CodeHighlighter.Canonical(FenceLanguage(text[j..end])));
    }

    /// <summary>
    ///     Finds the language word of an info string: the first word, also in the Pandoc form <c>{.cs ...}</c>.
    /// </summary>
    private static string FenceLanguage(string info)
    {
        var word = info.Trim().TrimStart('{').TrimStart('.');
        var stop = word.IndexOfAny([' ', '\t', '}', ',', '{', '\r']);
        return stop < 0 ? word : word[..stop];
    }

    /// <summary>
    ///     Scans a fenced code block from its opening line to its closing line (or the end of the text).
    /// </summary>
    /// <returns>The offset after the closing line.</returns>
    private static int ScanFence(string text, int position, int end, Fence fence, int depth, List<TokenSpan> spans)
    {
        AddRange(spans, Indent(text, position, end), end, TokenKind.Preprocessor);
        var contentStart = Math.Min(end + 1, text.Length);
        var p = contentStart;
        while (p < text.Length)
        {
            var lineEnd = LineEnd(text, p);
            if (IsClosingFence(text, p, lineEnd, fence))
            {
                AddNested(text, contentStart, p, fence.Language, depth, spans);
                AddRange(spans, Indent(text, p, lineEnd), lineEnd, TokenKind.Preprocessor);
                return Math.Min(lineEnd + 1, text.Length);
            }

            p = lineEnd + 1;
        }

        AddNested(text, contentStart, text.Length, fence.Language, depth, spans);
        return text.Length;
    }

    /// <summary>
    ///     Determines whether a line closes a fence: the same character, at least as many times, and nothing else.
    /// </summary>
    private static bool IsClosingFence(string text, int start, int end, Fence fence)
    {
        var p = Indent(text, start, end);
        var j = p;
        while (j < end && text[j] == fence.Marker)
        {
            j++;
        }

        return j - p >= fence.Length && text[j..end].Trim().Length == 0;
    }

    /// <summary>
    ///     Scans the inline elements of a stretch of a line: code spans, emphasis, links, tags, and comments.
    /// </summary>
    /// <returns>
    ///     The end of the stretch, or a later offset when a comment that started in it ends on a later line.
    /// </returns>
    private static int ScanInline(string text, int from, int to, bool tableRow, List<TokenSpan> spans)
    {
        var i = from;
        while (i < to)
        {
            var next = ScanInlineElement(text, i, to, tableRow, spans);
            if (next > to)
            {
                return next;
            }

            i = next;
        }

        return to;
    }

    /// <summary>
    ///     Scans the inline element that starts at an offset.
    /// </summary>
    /// <returns>The offset after the element (one character after the offset when no element starts there).</returns>
    private static int ScanInlineElement(string text, int i, int to, bool tableRow, List<TokenSpan> spans)
    {
        switch (text[i])
        {
            case '\\':
                return Math.Min(i + 2, to);
            case '`':
                return ScanCodeSpan(text, i, to, spans);
            case '*' or '_' or '~':
                return ScanEmphasis(text, i, to, spans);
            case '[':
                return ScanLink(text, i, i, to, spans);
            case '!' when i + 1 < to && text[i + 1] == '[':
                return ScanLink(text, i, i + 1, to, spans);
            case '<':
                return ScanAngle(text, i, to, spans);
            case '|' when tableRow:
                spans.Add(new TokenSpan(i, 1, TokenKind.Punctuation));
                return i + 1;
            default:
                return i + 1;
        }
    }

    /// <summary>
    ///     Scans a code span: a run of backticks, text, and a run of as many.
    /// </summary>
    private static int ScanCodeSpan(string text, int i, int to, List<TokenSpan> spans)
    {
        var run = RunLength(text, i, to);
        var j = i + run;
        while (j < to)
        {
            if (text[j] != '`')
            {
                j++;
                continue;
            }

            var closing = RunLength(text, j, to);
            if (closing == run)
            {
                spans.Add(new TokenSpan(i, j + closing - i, TokenKind.String));
                return j + closing;
            }

            j += closing;
        }

        return i + run;
    }

    /// <summary>
    ///     Counts the equal characters that start at an offset, up to a limit.
    /// </summary>
    private static int RunLength(string text, int i, int to)
    {
        var j = i;
        while (j < to && text[j] == text[i])
        {
            j++;
        }

        return j - i;
    }

    /// <summary>
    ///     Scans emphasis (<c>*a*</c>, <c>**a**</c>, <c>_a_</c>, <c>__a__</c>) and strikethrough (<c>~~a~~</c>).
    /// </summary>
    private static int ScanEmphasis(string text, int i, int to, List<TokenSpan> spans)
    {
        var marker = text[i];
        var run = RunLength(text, i, to);
        var afterRun = i + run;
        var opens = run <= 3 && (marker != '~' || run == 2) && afterRun < to && !char.IsWhiteSpace(text[afterRun])
            && !(marker == '_' && i > 0 && char.IsAsciiLetterOrDigit(text[i - 1]));
        if (!opens)
        {
            return afterRun;
        }

        var close = FindEmphasisEnd(text, afterRun, to, marker, run);
        if (close < 0)
        {
            return afterRun;
        }

        spans.Add(new TokenSpan(i, close - i, TokenKind.Type));
        return close;
    }

    /// <summary>
    ///     Finds the end of the closing run of an emphasis: a run of the same length that follows text, and for an
    ///     underscore is not followed by a letter or a digit.
    /// </summary>
    /// <returns>The offset after the closing run; -1 when there is none.</returns>
    private static int FindEmphasisEnd(string text, int from, int to, char marker, int run)
    {
        var j = from;
        while (j < to)
        {
            if (text[j] == '\\')
            {
                j += 2;
                continue;
            }

            if (text[j] != marker)
            {
                j++;
                continue;
            }

            var length = RunLength(text, j, to);
            var after = j + length;
            if (length == run && !char.IsWhiteSpace(text[j - 1]) && (marker != '_' || after >= to || !char.IsAsciiLetterOrDigit(text[after])))
            {
                return after;
            }

            j = after;
        }

        return -1;
    }

    /// <summary>
    ///     Scans a link or an image: the text in brackets is a property name, the address in parentheses or the reference
    ///     in brackets is a string; a footnote reference is a property name.
    /// </summary>
    private static int ScanLink(string text, int start, int open, int to, List<TokenSpan> spans)
    {
        var close = FindClosing(text, open + 1, to, '[', ']');
        if (close < 0)
        {
            return start + 1;
        }

        var afterText = close + 1;
        if (afterText < to && text[afterText] is '(' or '[')
        {
            var closer = text[afterText] == '(' ? ')' : ']';
            var end = FindClosing(text, afterText + 1, to, text[afterText], closer);
            if (end >= 0)
            {
                spans.Add(new TokenSpan(start, afterText - start, TokenKind.Property));
                spans.Add(new TokenSpan(afterText, end + 1 - afterText, TokenKind.String));
                return end + 1;
            }
        }

        if (open + 1 < to && text[open + 1] == '^')
        {
            spans.Add(new TokenSpan(start, afterText - start, TokenKind.Property));
            return afterText;
        }

        return start + 1;
    }

    /// <summary>
    ///     Finds the bracket or parenthesis that closes a group, counting nested ones.
    /// </summary>
    /// <returns>The offset of the closing character; -1 when the group is not closed before the end of the stretch.</returns>
    private static int FindClosing(string text, int from, int to, char open, char close)
    {
        var depth = 1;
        var j = from;
        while (j < to)
        {
            if (text[j] == '\\')
            {
                j++;
            }
            else if (text[j] == open)
            {
                depth++;
            }
            else if (text[j] == close && --depth == 0)
            {
                return j;
            }

            j++;
        }

        return -1;
    }

    /// <summary>
    ///     Scans a comment (<c>&lt;!-- --&gt;</c>, possibly over several lines), an autolink, or an HTML tag.
    /// </summary>
    private static int ScanAngle(string text, int i, int to, List<TokenSpan> spans)
    {
        if (string.CompareOrdinal(text, i, "<!--", 0, 4) == 0)
        {
            var close = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
            var end = close < 0 ? text.Length : close + 3;
            spans.Add(new TokenSpan(i, end - i, TokenKind.Comment));
            return end;
        }

        if (i + 1 >= to || !(char.IsAsciiLetter(text[i + 1]) || text[i + 1] == '/'))
        {
            return i + 1;
        }

        var tagEnd = text.IndexOf('>', i + 1, to - i - 1);
        if (tagEnd < 0)
        {
            return i + 1;
        }

        var inner = text[(i + 1)..tagEnd];
        var isAddress = !inner.Contains(' ', StringComparison.Ordinal) && (inner.Contains(':', StringComparison.Ordinal) || inner.Contains('@', StringComparison.Ordinal));
        spans.Add(new TokenSpan(i, tagEnd + 1 - i, isAddress ? TokenKind.String : TokenKind.Tag));
        return tagEnd + 1;
    }
}
