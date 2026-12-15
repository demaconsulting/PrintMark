namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     A stretch of code text and what it is, as an offset into the whole text.
/// </summary>
/// <param name="Start">Offset of the first character.</param>
/// <param name="Length">Number of characters.</param>
/// <param name="Kind">What the stretch is.</param>
internal readonly record struct TokenSpan(int Start, int Length, TokenKind Kind);

/// <summary>
///     Colors code by cutting it into tokens: a small, dependency-free tokenizer for a few languages (C#, PowerShell,
///     JSON, YAML, and XML) that is deliberately approximate; it never fails and never changes the text.
/// </summary>
/// <remarks>
///     <para>
///         The tokenizer recognizes the lexical classes that matter for reading code (keywords, types, strings,
///         comments, numbers, directives and attributes, property names, and punctuation) and nothing about grammar,
///         so unusual code may be colored imperfectly but is always shown exactly as written. Scanners produce spans
///         over the whole text (so that block comments and verbatim strings may span lines); the result is then cut
///         into tokens line by line.
///     </para>
///     <para>
///         All members are pure functions of their arguments and safe for concurrent use.
///     </para>
/// </remarks>
internal static class CodeHighlighter
{
    /// <summary>
    ///     Finds the name that the highlighter knows a language by.
    /// </summary>
    /// <param name="language">The language as written after the fence (any case; may have a leading dot); may be null.</param>
    /// <returns>One of <c>csharp</c>, <c>powershell</c>, <c>json</c>, <c>yaml</c>, <c>xml</c>; or <see langword="null"/> when the language is not known (plain code).</returns>
    public static string? Canonical(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return null;
        }

        return language.Trim().TrimStart('.').ToLowerInvariant() switch
        {
            "csharp" or "cs" or "c#" => "csharp",
            "powershell" or "ps1" or "pwsh" or "ps" => "powershell",
            "json" or "jsonc" => "json",
            "yaml" or "yml" => "yaml",
            "xml" or "csproj" or "props" or "targets" or "xaml" or "html" or "xhtml" or "svg" or "slnx" => "xml",
            _ => null
        };
    }

    /// <summary>
    ///     Cuts code into tokens, line by line.
    /// </summary>
    /// <param name="language">The language as written after the fence; may be null or unknown.</param>
    /// <param name="text">The code; lines are separated by line feeds.</param>
    /// <returns>
    ///     One list of tokens per line of <paramref name="text"/> (an empty list for an empty line), or <see langword="null"/>
    ///     when the language is not known and the code stays plain.
    /// </returns>
    public static IReadOnlyList<IReadOnlyList<CodeToken>>? Tokenize(string? language, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var spans = Canonical(language) switch
        {
            "csharp" => GenericScanner.Scan(text, Languages.CSharp),
            "powershell" => GenericScanner.Scan(text, Languages.PowerShell),
            "json" => GenericScanner.Scan(text, Languages.Json),
            "yaml" => YamlScanner.Scan(text),
            "xml" => XmlScanner.Scan(text),
            _ => null
        };

        return spans is null ? null : Split(text, spans);
    }

    /// <summary>
    ///     Cuts the text into tokens line by line, filling the gaps between spans with plain tokens.
    /// </summary>
    /// <param name="text">The whole text.</param>
    /// <param name="spans">The spans in order of position, not overlapping.</param>
    /// <returns>The tokens of every line.</returns>
    private static List<IReadOnlyList<CodeToken>> Split(string text, List<TokenSpan> spans)
    {
        var lines = new List<List<CodeToken>> { new() };
        var position = 0;
        foreach (var span in spans)
        {
            if (span.Start < position || span.Length <= 0)
            {
                continue;
            }

            Emit(lines, text, position, span.Start, TokenKind.Plain);
            Emit(lines, text, span.Start, span.Start + span.Length, span.Kind);
            position = span.Start + span.Length;
        }

        Emit(lines, text, position, text.Length, TokenKind.Plain);
        return [.. lines];
    }

    /// <summary>
    ///     Adds the text between two offsets to the lines, starting a new line at every line feed and merging a token
    ///     into the previous one of the same kind.
    /// </summary>
    private static void Emit(List<List<CodeToken>> lines, string text, int start, int end, TokenKind kind)
    {
        var piece = start;
        for (var i = start; i <= end; i++)
        {
            var atBreak = i == end || text[i] == '\n';
            if (!atBreak)
            {
                continue;
            }

            if (i > piece)
            {
                Append(lines[^1], text[piece..i], kind);
            }

            if (i < end)
            {
                lines.Add([]);
            }

            piece = i + 1;
        }
    }

    /// <summary>
    ///     Adds a token to a line, merging it with the last token when both have the same kind.
    /// </summary>
    private static void Append(List<CodeToken> line, string text, TokenKind kind)
    {
        if (line.Count > 0 && line[^1].Kind == kind)
        {
            line[^1] = new CodeToken(line[^1].Text + text, kind);
        }
        else
        {
            line.Add(new CodeToken(text, kind));
        }
    }
}
