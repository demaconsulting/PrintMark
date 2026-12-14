namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     Scans XML (and HTML-like markup): comments, CDATA, processing instructions, element names, attribute names, and
///     attribute values.
/// </summary>
internal static class XmlScanner
{
    /// <summary>
    ///     Scans XML text.
    /// </summary>
    /// <param name="text">The XML text.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> Scan(string text)
    {
        var spans = new List<TokenSpan>();
        var i = 0;
        while (i < text.Length)
        {
            var open = text.IndexOf('<', i);
            if (open < 0)
            {
                break;
            }

            i = ScanMarkup(text, open, spans);
        }

        return spans;
    }

    /// <summary>
    ///     Scans the markup that starts with a less-than sign.
    /// </summary>
    /// <returns>The offset after the markup.</returns>
    private static int ScanMarkup(string text, int open, List<TokenSpan> spans)
    {
        if (string.CompareOrdinal(text, open, "<!--", 0, 4) == 0)
        {
            return Until(text, open, "-->", TokenKind.Comment, spans);
        }

        if (string.CompareOrdinal(text, open, "<![CDATA[", 0, 9) == 0)
        {
            return Until(text, open, "]]>", TokenKind.String, spans);
        }

        if (string.CompareOrdinal(text, open, "<?", 0, 2) == 0)
        {
            return Until(text, open, "?>", TokenKind.Preprocessor, spans);
        }

        if (string.CompareOrdinal(text, open, "<!", 0, 2) == 0)
        {
            return Until(text, open, ">", TokenKind.Preprocessor, spans);
        }

        var next = open + 1 < text.Length ? text[open + 1] : ' ';
        if (!(char.IsLetter(next) || next is '/' or '_'))
        {
            return open + 1;
        }

        return ScanTag(text, open, spans);
    }

    /// <summary>
    ///     Adds a span from an offset to the end of a closing text (or the end of the text).
    /// </summary>
    private static int Until(string text, int start, string close, TokenKind kind, List<TokenSpan> spans)
    {
        var found = text.IndexOf(close, start + 1, StringComparison.Ordinal);
        var end = found < 0 ? text.Length : found + close.Length;
        spans.Add(new TokenSpan(start, end - start, kind));
        return end;
    }

    /// <summary>
    ///     Scans an element tag: the name, the attributes, and the closing bracket.
    /// </summary>
    private static int ScanTag(string text, int open, List<TokenSpan> spans)
    {
        var i = open + 1;
        if (text[i] == '/')
        {
            i++;
        }

        spans.Add(new TokenSpan(open, i - open, TokenKind.Punctuation));
        i = Name(text, i, TokenKind.Tag, spans);
        while (i < text.Length)
        {
            var c = text[i];
            if (c == '>')
            {
                spans.Add(new TokenSpan(i, 1, TokenKind.Punctuation));
                return i + 1;
            }

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '>')
            {
                spans.Add(new TokenSpan(i, 2, TokenKind.Punctuation));
                return i + 2;
            }

            if (c is '"' or '\'')
            {
                var close = text.IndexOf(c, i + 1);
                var end = close < 0 ? text.Length : close + 1;
                spans.Add(new TokenSpan(i, end - i, TokenKind.String));
                i = end;
            }
            else if (c == '=')
            {
                spans.Add(new TokenSpan(i, 1, TokenKind.Punctuation));
                i++;
            }
            else if (char.IsLetter(c) || c is '_' or ':')
            {
                i = Name(text, i, TokenKind.Property, spans);
            }
            else
            {
                i++;
            }
        }

        return i;
    }

    /// <summary>
    ///     Adds the name that starts at an offset.
    /// </summary>
    private static int Name(string text, int i, TokenKind kind, List<TokenSpan> spans)
    {
        var j = i;
        while (j < text.Length && (char.IsLetterOrDigit(text[j]) || text[j] is '_' or ':' or '.' or '-'))
        {
            j++;
        }

        if (j > i)
        {
            spans.Add(new TokenSpan(i, j - i, kind));
        }

        return j;
    }
}
