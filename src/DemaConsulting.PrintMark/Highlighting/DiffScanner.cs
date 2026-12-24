namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     Scans a unified diff (the output of <c>diff -u</c> and <c>git diff</c>) line by line: file headers, hunk headers,
///     added lines, removed lines, and the note about a missing final line feed.
/// </summary>
/// <remarks>
///     The counts of a hunk header tell how many lines belong to the hunk, so that a removed line whose text starts with
///     two dashes is not taken for a file header. Without a usable header (a snippet) a line that starts with a plus or
///     a minus is an added or a removed line.
/// </remarks>
internal static class DiffScanner
{
    /// <summary>
    ///     The starts of the lines that are headers of a file.
    /// </summary>
    private static readonly string[] FileHeaders =
    [
        "diff ", "index ", "--- ", "+++ ", "new file mode", "deleted file mode", "old mode", "new mode",
        "similarity index", "dissimilarity index", "rename from", "rename to", "copy from", "copy to", "Binary files",
        "Index: ", "====="
    ];

    /// <summary>
    ///     Scans diff text.
    /// </summary>
    /// <param name="text">The diff.</param>
    /// <returns>The spans of everything that is not plain, in order.</returns>
    public static List<TokenSpan> Scan(string text)
    {
        var spans = new List<TokenSpan>();
        var oldLeft = 0;
        var newLeft = 0;
        var position = 0;
        while (position < text.Length)
        {
            var end = text.IndexOf('\n', position);
            end = end < 0 ? text.Length : end;
            var kind = Classify(text.AsSpan(position, end - position), ref oldLeft, ref newLeft);
            if (kind != TokenKind.Plain && end > position)
            {
                spans.Add(new TokenSpan(position, end - position, kind));
            }

            position = end + 1;
        }

        return spans;
    }

    /// <summary>
    ///     Decides what a line is and keeps track of the lines that are left in the hunk.
    /// </summary>
    private static TokenKind Classify(ReadOnlySpan<char> line, ref int oldLeft, ref int newLeft)
    {
        if ((oldLeft > 0 || newLeft > 0) && ClassifyInHunk(line, ref oldLeft, ref newLeft) is { } inHunk)
        {
            return inHunk;
        }

        if (line.StartsWith("@@", StringComparison.Ordinal))
        {
            (oldLeft, newLeft) = HunkCounts(line);
            return TokenKind.Property;
        }

        if (IsFileHeader(line))
        {
            return TokenKind.Preprocessor;
        }

        return line.Length == 0 ? TokenKind.Plain : line[0] switch
        {
            '+' => TokenKind.Tag,
            '-' => TokenKind.Keyword,
            '\\' => TokenKind.Comment,
            _ => TokenKind.Plain
        };
    }

    /// <summary>
    ///     Classifies a line inside a hunk by its first character.
    /// </summary>
    /// <returns>The kind; <see langword="null"/> when the line does not belong to a hunk (the hunk ended early).</returns>
    private static TokenKind? ClassifyInHunk(ReadOnlySpan<char> line, ref int oldLeft, ref int newLeft)
    {
        var first = line.Length == 0 ? ' ' : line[0];
        switch (first)
        {
            case '+':
                newLeft = Math.Max(newLeft - 1, 0);
                return TokenKind.Tag;
            case '-':
                oldLeft = Math.Max(oldLeft - 1, 0);
                return TokenKind.Keyword;
            case ' ' or '\r':
                oldLeft = Math.Max(oldLeft - 1, 0);
                newLeft = Math.Max(newLeft - 1, 0);
                return TokenKind.Plain;
            case '\\':
                return TokenKind.Comment;
            default:
                oldLeft = 0;
                newLeft = 0;
                return null;
        }
    }

    /// <summary>
    ///     Determines whether a line is a header of a file.
    /// </summary>
    private static bool IsFileHeader(ReadOnlySpan<char> line)
    {
        foreach (var header in FileHeaders)
        {
            if (line.StartsWith(header, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Reads the number of old and new lines from a hunk header (<c>@@ -1,3 +1,4 @@</c>); a count that is left out is
    ///     one.
    /// </summary>
    /// <returns>The counts; zero for both when the header cannot be read.</returns>
    private static (int Old, int New) HunkCounts(ReadOnlySpan<char> line)
    {
        var minus = line.IndexOf(" -", StringComparison.Ordinal);
        var plus = line.IndexOf(" +", StringComparison.Ordinal);
        if (minus < 0 || plus < minus)
        {
            return (0, 0);
        }

        return (Count(line[(minus + 2)..plus]), Count(line[(plus + 2)..]));
    }

    /// <summary>
    ///     Reads the count after the comma of a range such as <c>12,3</c> (one when there is no comma).
    /// </summary>
    private static int Count(ReadOnlySpan<char> range)
    {
        var comma = range.IndexOf(',');
        if (comma < 0)
        {
            return 1;
        }

        var digits = 0;
        var value = 0;
        for (var i = comma + 1; i < range.Length && char.IsAsciiDigit(range[i]) && digits < 6; i++, digits++)
        {
            value = (value * 10) + (range[i] - '0');
        }

        return value;
    }
}
