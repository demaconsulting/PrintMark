namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     The rules of the generic scanner that no table can express: what the shell, Python, JavaScript family, Dockerfile,
///     and nginx dialects add to the words, comments, and strings of their <see cref="LanguageDefinition"/>.
/// </summary>
internal static partial class GenericScanner
{
    /// <summary>
    ///     The letters that may prefix a Python string.
    /// </summary>
    private const string PythonStringPrefixes = "rRuUbBfF";

    /// <summary>
    ///     What a scan remembers between tokens for the dialects that need it.
    /// </summary>
    private sealed class DialectState
    {
        /// <summary>Gets the here-documents that were started on the current line, in order.</summary>
        public List<(string Terminator, bool StripTabs)> HereDocs { get; } = [];

        /// <summary>Gets or sets a value indicating whether the next word starts a statement (nginx).</summary>
        public bool StatementStart { get; set; } = true;

        /// <summary>Gets or sets the instruction of the current Dockerfile line.</summary>
        public string? Instruction { get; set; }

        /// <summary>
        ///     Notes a token that was scanned.
        /// </summary>
        /// <param name="dialect">The dialect.</param>
        /// <param name="first">The first character of the token.</param>
        public void Advance(Dialect dialect, char first)
        {
            if (dialect == Dialect.Nginx)
            {
                StatementStart = first is ';' or '{' or '}' || (StatementStart && first == '#');
            }
        }
    }

    /// <summary>
    ///     Scans the token that a dialect claims at an offset.
    /// </summary>
    /// <returns>The offset after the token; 0 when the dialect has no rule for it, and the common rules apply.</returns>
    private static int ScanDialect(string text, int i, bool atLineStart, LanguageDefinition language, string? previousWord, DialectState state, List<TokenSpan> spans, out string? word)
    {
        word = null;
        return language.Dialect switch
        {
            Dialect.Python or Dialect.Decorated => ScanDecorated(text, i, language, spans),
            Dialect.Shell => ScanShell(text, i, language, previousWord, state, spans, out word),
            Dialect.Dockerfile => ScanDockerfile(text, i, atLineStart, language, previousWord, state, spans, out word),
            Dialect.Nginx => ScanNginx(text, i, language, state, spans, out word),
            Dialect.Vhdl => ScanVhdlCharacter(text, i, spans),
            _ => 0
        };
    }

    /// <summary>
    ///     Scans a VHDL character literal (<c>'0'</c>, <c>'Z'</c>). A tick that follows a name or a closing parenthesis
    ///     with no space between (<c>clk'event</c>, <c>std_logic'('1')</c>) is an attribute or a qualification and is left
    ///     to the common rules.
    /// </summary>
    /// <returns>The offset after the literal; 0 when the tick does not start one.</returns>
    private static int ScanVhdlCharacter(string text, int i, List<TokenSpan> spans)
    {
        if (text[i] != '\'' || i + 2 >= text.Length || text[i + 2] != '\'')
        {
            return 0;
        }

        var previous = i > 0 ? text[i - 1] : ' ';
        return char.IsAsciiLetterOrDigit(previous) || previous is '_' or ')' ? 0 : Add(spans, i, i + 3, TokenKind.String);
    }

    /// <summary>
    ///     Decides whether the name at an offset is a type: the name that follows a word that introduces one, on the same
    ///     line.
    /// </summary>
    private static bool FollowsTypeIntroducer(string text, int i, string? previousWord)
    {
        if (previousWord is null || !Languages.TypeIntroducers.Contains(previousWord) || !char.IsAsciiLetter(text[i]))
        {
            return false;
        }

        var j = i - 1;
        while (j >= 0 && text[j] is ' ' or '\t')
        {
            j--;
        }

        return j >= 0 && (char.IsAsciiLetterOrDigit(text[j]) || text[j] == '_');
    }

    /// <summary>
    ///     Scans the rules of Python, JavaScript, TypeScript, and Groovy: decorators and annotations, and in Python the
    ///     prefixed strings.
    /// </summary>
    private static int ScanDecorated(string text, int i, LanguageDefinition language, List<TokenSpan> spans)
    {
        var c = text[i];
        if (c == '@' && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]) && (i == 0 || text[i - 1] is ' ' or '\t' or '\r' or '\n' or '(' or ',' or '{'))
        {
            var j = i + 1;
            while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] is '_' or '.'))
            {
                j++;
            }

            return Add(spans, i, j, TokenKind.Preprocessor);
        }

        return language.Dialect == Dialect.Python && PythonStringPrefixes.Contains(c) ? ScanPrefixedString(text, i, language, spans) : 0;
    }

    /// <summary>
    ///     Scans a Python string with a prefix of one or two letters (<c>r</c>, <c>f</c>, <c>b</c>, <c>u</c>, and their
    ///     pairs).
    /// </summary>
    /// <returns>The offset after the string; 0 when the letters are not a prefix.</returns>
    private static int ScanPrefixedString(string text, int i, LanguageDefinition language, List<TokenSpan> spans)
    {
        var j = i;
        while (j < text.Length && j - i < 2 && PythonStringPrefixes.Contains(text[j]))
        {
            j++;
        }

        var body = j;
        var rule = language.Strings.FirstOrDefault(r => string.CompareOrdinal(text, body, r.Open, 0, r.Open.Length) == 0);
        return rule is null ? 0 : Add(spans, i, ScanString(text, body + rule.Open.Length, rule), TokenKind.String);
    }

    /// <summary>
    ///     Determines whether a character can start a word of a shell, Dockerfile, or nginx text.
    /// </summary>
    private static bool IsWordStart(char c) => char.IsAsciiLetter(c) || c == '_';

    /// <summary>
    ///     Finds the end of a word that may contain hyphens between its parts (<c>apt-get</c>, <c>X-Forwarded-For</c>).
    /// </summary>
    private static int WordEnd(string text, int i)
    {
        var j = i;
        while (true)
        {
            while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] == '_'))
            {
                j++;
            }

            if (j + 1 < text.Length && text[j] == '-' && (char.IsAsciiLetterOrDigit(text[j + 1]) || text[j + 1] == '_'))
            {
                j++;
                continue;
            }

            return j;
        }
    }

    /// <summary>
    ///     Determines whether the word between two offsets is the name of an assignment (<c>NAME=value</c>).
    /// </summary>
    private static bool IsAssignment(string text, int start, int end) =>
        end < text.Length && text[end] == '=' && (end + 1 >= text.Length || text[end + 1] != '=')
        && (start == 0 || text[start - 1] is ' ' or '\t' or '\n' or '\r' or ';' or '(');

    /// <summary>
    ///     Scans a variable that starts with a dollar sign: <c>$name</c>, <c>${name}</c>, and the special parameters; the
    ///     dollar sign of <c>$(</c> is a variable of its own.
    /// </summary>
    /// <returns>The offset after the variable; 0 when the dollar sign is not one.</returns>
    private static int ScanDollar(string text, int i, List<TokenSpan> spans)
    {
        if (i + 1 >= text.Length)
        {
            return 0;
        }

        var next = text[i + 1];
        if (next == '{')
        {
            var lineEnd = LineEnd(text, i);
            var close = text.IndexOf('}', i + 2, lineEnd - i - 2);
            return Add(spans, i, close < 0 ? lineEnd : close + 1, TokenKind.Variable);
        }

        if (next == '(')
        {
            return Add(spans, i, i + 1, TokenKind.Variable);
        }

        if (IsWordStart(next))
        {
            var j = i + 2;
            while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] == '_'))
            {
                j++;
            }

            return Add(spans, i, j, TokenKind.Variable);
        }

        return char.IsAsciiDigit(next) || next is '@' or '*' or '#' or '?' or '$' or '!' ? Add(spans, i, i + 2, TokenKind.Variable) : 0;
    }

    /// <summary>
    ///     Scans an option such as <c>-f</c> or <c>--long-name</c> that starts a word.
    /// </summary>
    /// <returns>The offset after the option; 0 when the dash does not start one.</returns>
    private static int ScanOption(string text, int i, List<TokenSpan> spans)
    {
        if (i > 0 && text[i - 1] is not (' ' or '\t' or '\n' or '\r' or '('))
        {
            return 0;
        }

        var j = i + 1;
        if (j < text.Length && text[j] == '-')
        {
            j++;
        }

        if (j >= text.Length || !char.IsAsciiLetter(text[j]))
        {
            return 0;
        }

        while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] is '-' or '_'))
        {
            j++;
        }

        return Add(spans, i, j, TokenKind.Property);
    }

    /// <summary>
    ///     Scans the rules of shell scripts.
    /// </summary>
    private static int ScanShell(string text, int i, LanguageDefinition language, string? previousWord, DialectState state, List<TokenSpan> spans, out string? word)
    {
        word = null;
        var c = text[i];
        if (IsWordStart(c))
        {
            return ScanShellWord(text, i, language, previousWord, spans, out word);
        }

        return c switch
        {
            '#' => ScanShellComment(text, i, spans),
            '$' => ScanDollar(text, i, spans),
            '-' => ScanOption(text, i, spans),
            '<' => ScanHereDocStart(text, i, state, spans),
            _ => 0
        };
    }

    /// <summary>
    ///     Scans a shell comment, or the shebang on the first line; a hash inside a word is not a comment.
    /// </summary>
    private static int ScanShellComment(string text, int i, List<TokenSpan> spans)
    {
        if (i == 0 && text.StartsWith("#!", StringComparison.Ordinal))
        {
            return Add(spans, i, LineEnd(text, i), TokenKind.Preprocessor);
        }

        return i == 0 || text[i - 1] is ' ' or '\t' or '\n' or '\r' or ';' or '|' or '&' or '('
            ? Add(spans, i, LineEnd(text, i), TokenKind.Comment)
            : i + 1;
    }

    /// <summary>
    ///     Scans a shell word: a variable that is assigned, a keyword or a command where a command starts, or plain text.
    /// </summary>
    private static int ScanShellWord(string text, int i, LanguageDefinition language, string? previousWord, List<TokenSpan> spans, out string word)
    {
        var j = WordEnd(text, i);
        word = text[i..j];
        if (IsAssignment(text, i, j))
        {
            return Add(spans, i, j, TokenKind.Variable);
        }

        var atCommand = AtCommandPosition(text, i, previousWord);
        if ((atCommand || word == "in") && language.Keywords.Contains(word))
        {
            return Add(spans, i, j, TokenKind.Keyword);
        }

        return atCommand && language.Types.Contains(word) ? Add(spans, i, j, TokenKind.Type) : j;
    }

    /// <summary>
    ///     Determines whether a word starts a command: it is first on its line (and the line before does not continue),
    ///     follows an operator that ends one command, or follows a word that takes a command as its argument.
    /// </summary>
    private static bool AtCommandPosition(string text, int i, string? previousWord)
    {
        var j = i - 1;
        while (j >= 0 && text[j] is ' ' or '\t')
        {
            j--;
        }

        if (j < 0)
        {
            return true;
        }

        if (text[j] == '\n')
        {
            return !PreviousLineContinues(text, j);
        }

        return text[j] is ';' or '|' or '&' or '(' or '{' or '`' or '!'
            || previousWord is "then" or "do" or "else" or "elif" or "if" or "while" or "until" or "sudo" or "time" or "exec" or "nohup" or "env" or "xargs" or "command" or "builtin";
    }

    /// <summary>
    ///     Determines whether the line that ends at a line feed ends with a backslash, so that the next line continues it.
    /// </summary>
    private static bool PreviousLineContinues(string text, int lineFeed)
    {
        var k = lineFeed - 1;
        while (k >= 0 && text[k] is '\r' or ' ' or '\t')
        {
            k--;
        }

        return k >= 0 && text[k] == '\\';
    }

    /// <summary>
    ///     Determines whether the line that holds an offset continues the line before it (that ends with a backslash).
    /// </summary>
    private static bool ContinuesPreviousLine(string text, int i)
    {
        var lineFeed = i > 0 ? text.LastIndexOf('\n', i - 1) : -1;
        return lineFeed >= 0 && PreviousLineContinues(text, lineFeed);
    }

    /// <summary>
    ///     Scans the start of a here-document (<c>&lt;&lt;EOF</c>, <c>&lt;&lt;-'EOF'</c>) and remembers its terminator;
    ///     the body is scanned when the line ends.
    /// </summary>
    /// <returns>The offset after the marker; 0 when the text is not a here-document.</returns>
    private static int ScanHereDocStart(string text, int i, DialectState state, List<TokenSpan> spans)
    {
        if (string.CompareOrdinal(text, i, "<<", 0, 2) != 0 || (i + 2 < text.Length && text[i + 2] == '<'))
        {
            return 0;
        }

        var j = i + 2;
        var strip = j < text.Length && text[j] == '-';
        j += strip ? 1 : 0;
        var quote = j < text.Length && text[j] is '\'' or '"' ? text[j] : '\0';
        j += quote == '\0' ? 0 : 1;
        if (j >= text.Length || !IsWordStart(text[j]))
        {
            return 0;
        }

        var start = j;
        while (j < text.Length && (char.IsAsciiLetterOrDigit(text[j]) || text[j] == '_'))
        {
            j++;
        }

        var end = j;
        if (quote != '\0')
        {
            if (j >= text.Length || text[j] != quote)
            {
                return 0;
            }

            end = j + 1;
        }

        state.HereDocs.Add((text[start..j], strip));
        return Add(spans, i, end, TokenKind.Preprocessor);
    }

    /// <summary>
    ///     Scans the bodies of the here-documents that were started on the line that just ended.
    /// </summary>
    /// <returns>The offset after the last terminator line.</returns>
    private static int ScanHereDocBodies(string text, int position, DialectState state, List<TokenSpan> spans)
    {
        foreach (var (terminator, strip) in state.HereDocs)
        {
            position = ScanHereDocBody(text, position, terminator, strip, spans);
        }

        state.HereDocs.Clear();
        return position;
    }

    /// <summary>
    ///     Scans the body of one here-document, up to and including its terminator line.
    /// </summary>
    private static int ScanHereDocBody(string text, int position, string terminator, bool stripTabs, List<TokenSpan> spans)
    {
        var bodyStart = position;
        while (position < text.Length)
        {
            var lineEnd = LineEnd(text, position);
            var line = text[position..lineEnd].TrimEnd('\r');
            if ((stripTabs ? line.TrimStart('\t') : line) == terminator)
            {
                AddIfNotEmpty(spans, bodyStart, position, TokenKind.String);
                Add(spans, position, lineEnd, TokenKind.Preprocessor);
                return Math.Min(lineEnd + 1, text.Length);
            }

            position = lineEnd + 1;
        }

        AddIfNotEmpty(spans, bodyStart, text.Length, TokenKind.String);
        return text.Length;
    }

    /// <summary>
    ///     Adds a span when it covers at least one character.
    /// </summary>
    private static void AddIfNotEmpty(List<TokenSpan> spans, int start, int end, TokenKind kind)
    {
        if (end > start)
        {
            spans.Add(new TokenSpan(start, end - start, kind));
        }
    }

    /// <summary>
    ///     Scans the rules of a Dockerfile.
    /// </summary>
    private static int ScanDockerfile(string text, int i, bool atLineStart, LanguageDefinition language, string? previousWord, DialectState state, List<TokenSpan> spans, out string? word)
    {
        word = null;
        var c = text[i];
        if (IsWordStart(c))
        {
            return ScanDockerWord(text, i, atLineStart, language, previousWord, state, spans, out word);
        }

        return c switch
        {
            '#' => ScanDockerComment(text, i, atLineStart, spans),
            '$' => ScanDollar(text, i, spans),
            '-' => ScanOption(text, i, spans),
            _ => 0
        };
    }

    /// <summary>
    ///     Scans a Dockerfile comment (only a hash that starts a line is one) and the parser directives that look like one.
    /// </summary>
    private static int ScanDockerComment(string text, int i, bool atLineStart, List<TokenSpan> spans)
    {
        if (!atLineStart)
        {
            return i + 1;
        }

        var end = LineEnd(text, i);
        var body = text[(i + 1)..end].TrimStart();
        var isDirective = body.StartsWith("syntax", StringComparison.Ordinal) || body.StartsWith("escape", StringComparison.Ordinal) || body.StartsWith("check", StringComparison.Ordinal);
        return Add(spans, i, end, isDirective && body.Contains('=', StringComparison.Ordinal) ? TokenKind.Preprocessor : TokenKind.Comment);
    }

    /// <summary>
    ///     Scans a Dockerfile word: an instruction as the first word of a line (or after <c>ONBUILD</c>), <c>AS</c> in a
    ///     <c>FROM</c> line, a variable that is assigned, or plain text.
    /// </summary>
    private static int ScanDockerWord(string text, int i, bool atLineStart, LanguageDefinition language, string? previousWord, DialectState state, List<TokenSpan> spans, out string word)
    {
        var j = WordEnd(text, i);
        word = text[i..j];
        var startsInstruction = (atLineStart && !ContinuesPreviousLine(text, i)) || string.Equals(previousWord, "ONBUILD", StringComparison.OrdinalIgnoreCase);
        if (startsInstruction && language.Keywords.Contains(word))
        {
            state.Instruction = word.ToUpperInvariant();
            return Add(spans, i, j, TokenKind.Keyword);
        }

        if (state.Instruction == "FROM" && word.Equals("as", StringComparison.OrdinalIgnoreCase))
        {
            return Add(spans, i, j, TokenKind.Keyword);
        }

        return IsAssignment(text, i, j) ? Add(spans, i, j, TokenKind.Variable) : j;
    }

    /// <summary>
    ///     Scans the rules of an nginx configuration.
    /// </summary>
    private static int ScanNginx(string text, int i, LanguageDefinition language, DialectState state, List<TokenSpan> spans, out string? word)
    {
        word = null;
        var c = text[i];
        if (IsWordStart(c))
        {
            var j = WordEnd(text, i);
            word = text[i..j];
            if (state.StatementStart)
            {
                return Add(spans, i, j, language.Types.Contains(word) ? TokenKind.Type : TokenKind.Keyword);
            }

            return language.Keywords.Contains(word) ? Add(spans, i, j, TokenKind.Keyword) : j;
        }

        return c switch
        {
            '#' => Add(spans, i, LineEnd(text, i), TokenKind.Comment),
            '$' => ScanDollar(text, i, spans),
            _ => 0
        };
    }
}
