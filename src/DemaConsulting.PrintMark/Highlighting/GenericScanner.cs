namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     Scans C-like and PowerShell-like code driven by a <see cref="LanguageDefinition"/>: comments, strings, numbers,
///     words, and punctuation, with a few rules for what a dialect adds.
/// </summary>
internal static partial class GenericScanner
{
    /// <summary>
    ///     The characters shown as punctuation.
    /// </summary>
    private const string DefaultPunctuation = "{}()[];,.:<>=+-*/%&|!?^~@\\";

    /// <summary>
    ///     Scans code.
    /// </summary>
    /// <param name="text">The code.</param>
    /// <param name="language">The definition of the language.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> Scan(string text, LanguageDefinition language)
    {
        var spans = new List<TokenSpan>();
        var lineStart = true;
        var state = new DialectState();
        string? previousWord = null;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (c == '\n')
            {
                lineStart = true;
                i++;
                i = state.HereDocs.Count > 0 ? ScanHereDocBodies(text, i, state, spans) : i;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            var first = lineStart;
            lineStart = false;
            var end = ScanToken(text, i, first, language, previousWord, state, spans, out var word);
            state.Advance(language.Dialect, text[i]);
            previousWord = word;
            i = Math.Max(end, i + 1);
        }

        return spans;
    }

    /// <summary>
    ///     Scans the token that starts at an offset and adds its span.
    /// </summary>
    /// <returns>The offset after the token.</returns>
    private static int ScanToken(string text, int i, bool atLineStart, LanguageDefinition language, string? previousWord, DialectState state, List<TokenSpan> spans, out string? word)
    {
        if (ScanDialect(text, i, atLineStart, language, previousWord, state, spans, out word) is > 0 and var dialectEnd)
        {
            return dialectEnd;
        }

        var c = text[i];

        // Directives and attributes at the start of a line, then comments, then strings
        if (language.Directive is { } directive && atLineStart && c == directive)
        {
            return Add(spans, i, LineEnd(text, i), TokenKind.Preprocessor);
        }

        if (language.Dialect == Dialect.CSharp && atLineStart && c == '[')
        {
            return Add(spans, i, ClosingBracket(text, i), TokenKind.Preprocessor);
        }

        if (ScanComment(text, i, language) is var commentEnd and > 0)
        {
            return Add(spans, i, commentEnd, TokenKind.Comment);
        }

        var rule = language.Strings.FirstOrDefault(r => string.CompareOrdinal(text, i, r.Open, 0, r.Open.Length) == 0);
        if (rule is not null)
        {
            var stringEnd = ScanString(text, i + rule.Open.Length, rule);
            var kind = language.Dialect == Dialect.Json && FollowedByColon(text, stringEnd) ? TokenKind.Property : TokenKind.String;
            return Add(spans, i, stringEnd, kind);
        }

        if (char.IsAsciiDigit(c))
        {
            return Add(spans, i, ScanNumber(text, i), TokenKind.Number);
        }

        if (language.Dialect == Dialect.PowerShell && ScanPowerShell(text, i, spans) is var psEnd and > 0)
        {
            return psEnd;
        }

        if (char.IsAsciiLetter(c) || c == '_')
        {
            return ScanWord(text, i, language, previousWord, spans, out word);
        }

        return Languages.PunctuationByDialect.GetValueOrDefault(language.Dialect, DefaultPunctuation).Contains(c) ? Add(spans, i, i + 1, TokenKind.Punctuation) : i + 1;
    }

    /// <summary>
    ///     Adds a span and returns its end.
    /// </summary>
    private static int Add(List<TokenSpan> spans, int start, int end, TokenKind kind)
    {
        spans.Add(new TokenSpan(start, end - start, kind));
        return end;
    }

    /// <summary>
    ///     Finds the end of the line that contains an offset (the offset of its line feed, or the end of the text).
    /// </summary>
    private static int LineEnd(string text, int i)
    {
        var end = text.IndexOf('\n', i);
        return end < 0 ? text.Length : end;
    }

    /// <summary>
    ///     Finds the end of the bracket that opens at an offset, on the same line.
    /// </summary>
    private static int ClosingBracket(string text, int i)
    {
        var end = LineEnd(text, i);
        var depth = 0;
        for (var j = i; j < end; j++)
        {
            if (text[j] == '[')
            {
                depth++;
            }
            else if (text[j] == ']')
            {
                depth--;
            }

            if (depth == 0)
            {
                return j + 1;
            }
        }

        return end;
    }

    /// <summary>
    ///     Finds the end of a comment that starts at an offset.
    /// </summary>
    /// <returns>The offset after the comment; 0 when no comment starts there.</returns>
    private static int ScanComment(string text, int i, LanguageDefinition language)
    {
        foreach (var (open, close) in language.BlockComments)
        {
            if (string.CompareOrdinal(text, i, open, 0, open.Length) == 0)
            {
                var close2 = text.IndexOf(close, i + open.Length, StringComparison.Ordinal);
                return close2 < 0 ? text.Length : close2 + close.Length;
            }
        }

        return language.LineComments.Any(prefix => string.CompareOrdinal(text, i, prefix, 0, prefix.Length) == 0) ? LineEnd(text, i) : 0;
    }

    /// <summary>
    ///     Finds the end of a string literal whose body starts at an offset.
    /// </summary>
    private static int ScanString(string text, int j, StringRule rule)
    {
        while (j < text.Length)
        {
            if (rule.Escape != '\0' && text[j] == rule.Escape && j + 1 < text.Length)
            {
                j += 2;
                continue;
            }

            if (string.CompareOrdinal(text, j, rule.Close, 0, rule.Close.Length) == 0)
            {
                var after = j + rule.Close.Length;
                if (rule.Doubled && string.CompareOrdinal(text, after, rule.Close, 0, rule.Close.Length) == 0)
                {
                    j = after + rule.Close.Length;
                    continue;
                }

                return after;
            }

            if (text[j] == '\n' && !rule.Multiline)
            {
                return j;
            }

            j++;
        }

        return text.Length;
    }

    /// <summary>
    ///     Determines whether the next character after white space is a colon (a JSON property name).
    /// </summary>
    private static bool FollowedByColon(string text, int i)
    {
        while (i < text.Length && text[i] is ' ' or '\t' or '\r')
        {
            i++;
        }

        return i < text.Length && text[i] == ':';
    }

    /// <summary>
    ///     Finds the end of a number that starts at an offset.
    /// </summary>
    private static int ScanNumber(string text, int i)
    {
        var j = i;
        while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] == '_' || (text[j] == '.' && j + 1 < text.Length && char.IsAsciiDigit(text[j + 1]))))
        {
            j++;
        }

        // An exponent sign belongs to the number
        if (j < text.Length && text[j] is '-' or '+' && j > i && text[j - 1] is 'e' or 'E' && char.IsAsciiDigit(text[i]) && j + 1 < text.Length && char.IsAsciiDigit(text[j + 1]))
        {
            return ScanNumber(text, j + 1) is var more && more > j ? more : j;
        }

        return j;
    }

    /// <summary>
    ///     Scans a word and classifies it as a keyword, a type, or plain text.
    /// </summary>
    private static int ScanWord(string text, int i, LanguageDefinition language, string? previousWord, List<TokenSpan> spans, out string? word)
    {
        var j = i;
        while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] == '_'))
        {
            j++;
        }

        // A PowerShell command is Verb-Noun
        if (language.Dialect == Dialect.PowerShell && j + 1 < text.Length && text[j] == '-' && char.IsAsciiLetter(text[j + 1])
            && Languages.PowerShellVerbs.Contains(text[i..j]))
        {
            var k = j + 1;
            while (k < text.Length && (char.IsAsciiLetterOrDigit(text[k]) || text[k] == '_'))
            {
                k++;
            }

            word = text[i..k];
            return Add(spans, i, k, TokenKind.Type);
        }

        word = text[i..j];
        if (language.Keywords.Contains(word))
        {
            return Add(spans, i, j, TokenKind.Keyword);
        }

        if (language.Types.Contains(word) || (language.Dialect == Dialect.CSharp && LooksLikeType(text, i, j, previousWord, language))
            || (language.Dialect is Dialect.Python or Dialect.Decorated && FollowsTypeIntroducer(text, i, previousWord)))
        {
            return Add(spans, i, j, TokenKind.Type);
        }

        return j;
    }

    /// <summary>
    ///     Decides whether a capitalized C# name is a type: the name after a keyword that introduces one, or the name of a
    ///     declaration (followed by the name that it declares).
    /// </summary>
    private static bool LooksLikeType(string text, int start, int end, string? previousWord, LanguageDefinition language)
    {
        if (!char.IsAsciiLetterUpper(text[start]))
        {
            return false;
        }

        if (previousWord is "new" or "class" or "struct" or "interface" or "record" or "enum" or "typeof" or "is" or "as" or "where")
        {
            return true;
        }

        var j = end;
        if (j < text.Length && text[j] == '<')
        {
            var close = text.IndexOf('>', j);
            var lineEnd = LineEnd(text, j);
            if (close < 0 || close > lineEnd || text[j..close].Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch is '<' or '_' or '.' or ',' or '?' or ' ' or '[' or ']')))
            {
                return false;
            }

            j = close + 1;
        }

        while (j < text.Length && text[j] is '?' or '[' or ']')
        {
            j++;
        }

        if (j >= text.Length || text[j] != ' ')
        {
            return false;
        }

        while (j < text.Length && text[j] == ' ')
        {
            j++;
        }

        if (j >= text.Length || !(char.IsAsciiLetter(text[j]) || text[j] == '_'))
        {
            return false;
        }

        var next = j;
        while (next < text.Length && (char.IsAsciiLetterOrDigit(text[next]) || text[next] == '_'))
        {
            next++;
        }

        return !language.Keywords.Contains(text[j..next]) || text[j..next] is "var";
    }

    /// <summary>
    ///     Scans the PowerShell-only tokens: variables, dashed operators and parameters, and type brackets.
    /// </summary>
    /// <returns>The offset after the token; 0 when none starts at the offset.</returns>
    private static int ScanPowerShell(string text, int i, List<TokenSpan> spans)
    {
        var c = text[i];
        if (c == '$' && i + 1 < text.Length)
        {
            var j = i + 1;
            if (text[j] == '{')
            {
                var close = text.IndexOf('}', j);
                return Add(spans, i, close < 0 ? LineEnd(text, i) : close + 1, TokenKind.Variable);
            }

            while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] is '_' or ':' or '?' or '$' or '^'))
            {
                j++;
                if (j == i + 2 && text[i + 1] is '?' or '$' or '^')
                {
                    break;
                }
            }

            return j > i + 1 ? Add(spans, i, j, TokenKind.Variable) : 0;
        }

        if (c == '-' && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]) && (i == 0 || text[i - 1] is ' ' or '\t' or '\n' or '(' or '{'))
        {
            var j = i + 1;
            while (j < text.Length && char.IsAsciiLetterOrDigit(text[j]))
            {
                j++;
            }

            return Add(spans, i, j, Languages.PowerShellOperators.Contains(text[(i + 1)..j]) ? TokenKind.Keyword : TokenKind.Property);
        }

        if (c == '[' && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]))
        {
            var j = i + 1;
            while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] is '.' or '_'))
            {
                j++;
            }

            if (j < text.Length && text[j] is ']' or '(')
            {
                spans.Add(new TokenSpan(i, 1, TokenKind.Punctuation));
                return Add(spans, i + 1, j, TokenKind.Type);
            }
        }

        return 0;
    }
}
