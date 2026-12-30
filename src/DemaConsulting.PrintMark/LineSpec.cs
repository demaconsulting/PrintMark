namespace DemaConsulting.PrintMark;

/// <summary>
///     The lines of a listing that were chosen from a file, and what was wrong with the choice.
/// </summary>
/// <param name="Text">The chosen lines joined by line feeds, without a trailing line feed.</param>
/// <param name="FirstLine">The one-based number, in the file, of the first line that was chosen.</param>
/// <param name="Problem">What was wrong with the ranges (past the end of the file, or no line at all), or <see langword="null"/> when nothing was.</param>
internal sealed record LineSelection(string Text, int FirstLine, string? Problem);

/// <summary>
///     Reads and applies the <c>lines</c> of a listing: one-based ranges such as <c>10-40,55</c>.
/// </summary>
/// <remarks>
///     <para>
///         <b>Syntax.</b> A list of items separated by commas; an item is a line number (<c>55</c>) or a range of two line
///         numbers with a hyphen (<c>10-40</c>), written in decimal with no sign, 1 or more, the second not less than the
///         first; white space around an item is ignored. Anything else (an empty item, <c>0</c>, <c>40-10</c>, <c>10-</c>,
///         a word) makes the whole text bad.
///     </para>
///     <para>
///         <b>Choosing.</b> The chosen lines are shown in the order of the file, once each, however the ranges overlap. A range
///         that runs past the end of the file is cut there and a range that starts past it adds nothing; both are reported. When
///         no line is chosen the whole file is shown (and that is reported too), so a mistake never leaves an empty listing.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class LineSpec
{
    /// <summary>
    ///     Reads the text of <c>lines</c> or of <c>highlight</c>.
    /// </summary>
    /// <param name="text">The text as written.</param>
    /// <param name="ranges">Receives the ranges in the order written; empty when the text is bad.</param>
    /// <param name="problem">Receives what is wrong with the text, or an empty string.</param>
    /// <returns><see langword="true"/> when the text is a well-formed list of ranges.</returns>
    public static bool TryParse(string text, out IReadOnlyList<LineRange> ranges, out string problem)
    {
        var result = new List<LineRange>();
        ranges = result;
        problem = string.Empty;
        foreach (var item in text.Split(','))
        {
            var trimmed = item.Trim();
            var ends = trimmed.Split('-');
            var first = 0;
            var last = 0;
            var valid = ends.Length <= 2 && TryNumber(ends[0], out first) && (ends.Length == 1 || TryNumber(ends[1], out last));
            if (valid && ends.Length == 1)
            {
                last = first;
            }

            if (!valid || last < first)
            {
                problem = $"'{text}' is not a list of line numbers and ranges such as 10-40,55 (one-based, the second number of a range not below the first).";
                result.Clear();
                return false;
            }

            result.Add(new LineRange(first, last));
        }

        return true;
    }

    /// <summary>
    ///     Chooses lines from the text of a file.
    /// </summary>
    /// <param name="text">The text of the file with line feeds as line breaks and no trailing line feed.</param>
    /// <param name="ranges">The ranges to show, or <see langword="null"/> or empty for the whole file.</param>
    /// <returns>The chosen lines; the whole file when no range is given or none chose a line.</returns>
    public static LineSelection Select(string text, IReadOnlyList<LineRange>? ranges)
    {
        if (ranges is not { Count: > 0 })
        {
            return new LineSelection(text, 1, null);
        }

        var lines = text.Split('\n');
        var count = text.Length == 0 ? 0 : lines.Length;
        var chosen = new bool[count];
        var notes = new List<string>();
        foreach (var range in ranges)
        {
            var (begin, end) = (range.From, range.To);
            if (begin > count)
            {
                notes.Add($"{Describe(begin, end)} (past the end of the file)");
                continue;
            }

            if (end > count)
            {
                notes.Add($"{Describe(begin, end)} (cut at the end of the file)");
            }

            for (var number = begin; number <= Math.Min(end, count); number++)
            {
                chosen[number - 1] = true;
            }
        }

        var first = Array.IndexOf(chosen, true);
        var plural = count == 1 ? string.Empty : "s";
        if (first < 0)
        {
            return new LineSelection(text, 1, $"{string.Join("; ", notes)}; the file has {count} line{plural} and no line was chosen, so the whole file is shown.");
        }

        var shown = Enumerable.Range(0, count).Where(index => chosen[index]).Select(index => lines[index]);
        return new LineSelection(string.Join('\n', shown), first + 1, notes.Count > 0 ? $"{string.Join("; ", notes)}; the file has {count} line{plural}." : null);
    }

    /// <summary>
    ///     Names a range for a message: <c>line 7</c> or <c>lines 2-9</c>.
    /// </summary>
    private static string Describe(int begin, int end) => begin == end ? $"line {begin}" : $"lines {begin}-{end}";

    /// <summary>
    ///     Reads one line number: decimal digits only, 1 or more.
    /// </summary>
    private static bool TryNumber(string text, out int number)
    {
        var trimmed = text.Trim();
        number = 0;
        return trimmed.Length > 0
            && trimmed.All(char.IsAsciiDigit)
            && int.TryParse(trimmed, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out number)
            && number >= 1;
    }
}
