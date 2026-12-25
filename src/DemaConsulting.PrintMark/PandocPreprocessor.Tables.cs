using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace DemaConsulting.PrintMark;

/// <summary>
///     One row of a table that was written the Pandoc way.
/// </summary>
/// <param name="Line">The one-based line of the source where the row starts.</param>
/// <param name="Cells">The text of the cells, left to right, with the lines of a multiline cell joined by a space; empty for an empty cell.</param>
internal sealed record PandocTableRow(int Line, IReadOnlyList<string> Cells);

/// <summary>
///     A simple, headerless, or multiline table that the preprocessor cut into cells.
/// </summary>
/// <param name="Line">The one-based line of the source where the table starts.</param>
/// <param name="Alignments">The alignment of every column.</param>
/// <param name="Widths">The length of the dashes of every column as a fraction of all the dashes (0 to 1).</param>
/// <param name="Multiline">Whether the table is a multiline table, whose widths always follow the dashes.</param>
/// <param name="LongestLine">The length of the longest line of the table in characters, with its indent; a simple table takes the widths of its dashes only when a line is longer than a pipe table may be.</param>
/// <param name="Header">The header row, or <see langword="null"/> for a table without a header.</param>
/// <param name="Rows">The body rows.</param>
internal sealed record PandocTable(
    int Line,
    IReadOnlyList<ColumnAlign> Alignments,
    IReadOnlyList<double> Widths,
    bool Multiline,
    int LongestLine,
    PandocTableRow? Header,
    IReadOnlyList<PandocTableRow> Rows);

/// <summary>
///     Text that looks like a Pandoc table but fits none of its forms, so that it was left as it is.
/// </summary>
/// <param name="Line">The one-based line of the source where the text starts.</param>
/// <param name="Reason">What is wrong with the text, as a short sentence part for the message.</param>
internal sealed record PandocTableProblem(int Line, string Reason);

/// <summary>
///     The Pandoc tables of the preprocessor: the forms that Markdown does not know and the placeholder that stands for
///     a table in the text that Markdig reads.
/// </summary>
/// <remarks>
///     <para>
///         The forms are the simple table with a header (a header line, a line of dash groups, one line for every row), the
///         headerless table (a line of dash groups, the rows, a closing line of dashes), and the multiline table (a line of
///         dashes, header lines, a line of dash groups, rows that may span lines and are separated by blank lines (without a
///         blank line, a line with an empty first column continues the row above), a closing
///         line of dashes). A table starts after a blank line or at the start of the text, and its text is cut into columns at
///         the middle of the gaps between the dash groups; the last column runs to the end of the line.
///     </para>
///     <para>
///         The lines of a table are replaced by one placeholder line and as many empty lines, so that every later line stays
///         where it was. Text that looks like a table but fits no form is not touched and is returned as a
///         <see cref="PandocTableProblem"/>.
///     </para>
/// </remarks>
internal static partial class PandocPreprocessor
{
    /// <summary>
    ///     The character that starts and ends a table placeholder: a private-use code point, because Markdig keeps it as text
    ///     (it drops a control character).
    /// </summary>
    private const char PlaceholderMark = '\uE000';

    /// <summary>
    ///     The text between the marks of a placeholder, before the number of the table.
    /// </summary>
    private const string PlaceholderName = "PMTABLE:";

    /// <summary>
    ///     Makes the text of the placeholder line of a table.
    /// </summary>
    /// <param name="number">The number of the table, from 1.</param>
    /// <returns>The text that stands for the table.</returns>
    internal static string TablePlaceholder(int number) =>
        PlaceholderMark + PlaceholderName + number.ToString(CultureInfo.InvariantCulture) + PlaceholderMark;

    /// <summary>
    ///     Reads the text of a paragraph as a table placeholder.
    /// </summary>
    /// <param name="text">The text of the paragraph.</param>
    /// <param name="number">Receives the number of the table.</param>
    /// <returns><see langword="true"/> when the text is a placeholder and nothing else.</returns>
    internal static bool TryReadTablePlaceholder(string text, out int number)
    {
        number = 0;
        return text.Length > PlaceholderName.Length + 2
            && text[0] == PlaceholderMark
            && text[^1] == PlaceholderMark
            && text.AsSpan(1).StartsWith(PlaceholderName, StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(1 + PlaceholderName.Length, text.Length - PlaceholderName.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    /// <summary>
    ///     The table finder of the scanner.
    /// </summary>
    private sealed partial class Scanner
    {
        /// <summary>The tables found, in source order; the number in the placeholder is the index plus one.</summary>
        private readonly List<PandocTable> _tables = [];

        /// <summary>The table-like text that is no table.</summary>
        private readonly List<PandocTableProblem> _problems = [];

        /// <summary>The text that replaces the lines of each table, in source order.</summary>
        private readonly List<(int Start, int End, string Text)> _edits = [];

        /// <summary>The start, end (before the line break) and next start of every line, built when first needed.</summary>
        private (int Start, int End, int Next)[]? _lines;

        /// <summary>The index of the first character after a table, or 0 when the scan goes on with the next line.</summary>
        private int _resumeIndex;

        /// <summary>The one-based number of the last line of a table, or 0 when the scan goes on with the next line.</summary>
        private int _resumeLine;

        /// <summary>
        ///     What the analysis found out about the lines of a table.
        /// </summary>
        private sealed class Shape
        {
            /// <summary>Gets or sets the zero-based index of the last line of the table.</summary>
            public int Last { get; set; }

            /// <summary>Gets the indexes of the header lines.</summary>
            public List<int> HeaderLines { get; } = [];

            /// <summary>Gets the rows, each as the indexes of its lines.</summary>
            public List<List<int>> Rows { get; } = [];

            /// <summary>Gets or sets the dash groups that give the columns.</summary>
            public (int Start, int End)[] Groups { get; set; } = [];

            /// <summary>Gets or sets a value indicating whether the table is a multiline table.</summary>
            public bool Multiline { get; set; }

            /// <summary>Gets or sets what is wrong with the text, or <see langword="null"/> when it is a table.</summary>
            public string? Problem { get; set; }
        }

        /// <summary>
        ///     Replaces the lines of the tables in a text by their placeholders.
        /// </summary>
        /// <param name="text">The text, in which the list markers are already rewritten.</param>
        /// <returns>The text with the tables replaced; the text itself when there is none.</returns>
        private string ApplyTableEdits(string text)
        {
            if (_edits.Count == 0)
            {
                return text;
            }

            var builder = new StringBuilder(text.Length);
            var position = 0;
            foreach (var (start, end, replacement) in _edits)
            {
                builder.Append(text, position, start - position).Append(replacement);
                position = end;
            }

            return builder.Append(text, position, text.Length - position).ToString();
        }

        /// <summary>
        ///     Gets the tables by the number in their placeholder.
        /// </summary>
        /// <returns>The tables.</returns>
        private FrozenDictionary<int, PandocTable> TableResult() =>
            _tables.Select((table, index) => KeyValuePair.Create(index + 1, table)).ToFrozenDictionary();

        /// <summary>
        ///     Reads a table that starts at a line, replaces it by its placeholder, and tells the scan where to go on.
        /// </summary>
        /// <param name="first">The zero-based index of the line.</param>
        /// <param name="position">The index in the line of its first character after the indent.</param>
        /// <returns><see langword="true"/> when the line starts a table.</returns>
        private bool TryReadTable(int first, int position)
        {
            // A table starts with a line of dashes or with a line above one, so most paragraphs end here without a look
            var firstChar = _chars[Lines()[first].Start + position];
            if (firstChar is '>' or '#' || !(IsDashLine(first) || IsDashLine(first + 1)))
            {
                return false;
            }

            var shape = Analyze(first);
            if (shape is null)
            {
                return false;
            }

            shape.Problem ??= FindCrossing(shape);
            if (shape.Problem is not null)
            {
                _problems.Add(new PandocTableProblem(first + 1, shape.Problem));
                return false;
            }

            var lines = Lines();
            _tables.Add(Build(shape, first));

            // The lines become the placeholder at the indent of the first line and empty lines, keeping every line break
            var replacement = new StringBuilder();
            replacement.Append(_chars, lines[first].Start, position).Append(TablePlaceholder(_tables.Count));
            for (var k = first; k < shape.Last; k++)
            {
                replacement.Append(_chars, lines[k].End, lines[k].Next - lines[k].End);
            }

            _edits.Add((lines[first].Start, lines[shape.Last].End, replacement.ToString()));
            _resumeIndex = lines[shape.Last].Next;
            _resumeLine = shape.Last + 1;
            return true;
        }

        /// <summary>
        ///     Finds the lines of the source.
        /// </summary>
        /// <returns>The start, end before the break, and start of the next line of every line.</returns>
        private (int Start, int End, int Next)[] Lines()
        {
            if (_lines is not null)
            {
                return _lines;
            }

            var lines = new List<(int, int, int)>();
            var index = 0;
            while (index < _chars.Length)
            {
                var end = EndOfLine(index);
                var next = AfterBreak(end);
                lines.Add((index, end, next));
                index = next;
            }

            _lines = [.. lines];
            return _lines;
        }

        /// <summary>
        ///     Gets the text of a line with its tabs expanded to tab stops and without white space at its end.
        /// </summary>
        /// <param name="index">The zero-based index of the line.</param>
        /// <returns>The text of the line; empty when the line is blank.</returns>
        private string LineText(int index)
        {
            var (start, end, _) = Lines()[index];
            var span = new ReadOnlySpan<char>(_chars, start, end - start);
            if (!span.Contains('\t'))
            {
                return span.TrimEnd(" \t").ToString();
            }

            var builder = new StringBuilder(span.Length + TabWidth);
            foreach (var character in span)
            {
                if (character == '\t')
                {
                    builder.Append(' ', TabWidth - (builder.Length % TabWidth));
                }
                else
                {
                    builder.Append(character);
                }
            }

            return builder.ToString().TrimEnd(' ');
        }

        /// <summary>
        ///     Tells whether a line holds nothing but dashes and spaces, and at least one dash.
        /// </summary>
        /// <param name="index">The zero-based index of the line; a line after the end is not one.</param>
        /// <returns><see langword="true"/> when the line is made of dashes.</returns>
        private bool IsDashLine(int index)
        {
            var lines = Lines();
            if (index < 0 || index >= lines.Length)
            {
                return false;
            }

            var span = new ReadOnlySpan<char>(_chars, lines[index].Start, lines[index].End - lines[index].Start).TrimEnd(" \t");
            return !span.IsEmpty && !span.ContainsAnyExcept('-', ' ');
        }

        /// <summary>
        ///     Finds the groups of dashes of a line.
        /// </summary>
        /// <param name="line">The text of the line.</param>
        /// <returns>The start and end of every group, or <see langword="null"/> when the line holds anything else than dashes and spaces or no dash.</returns>
        private static (int Start, int End)[]? DashGroups(string line)
        {
            var groups = new List<(int, int)>();
            var i = 0;
            while (i < line.Length)
            {
                if (line[i] == '-')
                {
                    var start = i;
                    while (i < line.Length && line[i] == '-')
                    {
                        i++;
                    }

                    groups.Add((start, i));
                }
                else if (line[i] == ' ')
                {
                    i++;
                }
                else
                {
                    return null;
                }
            }

            return groups.Count == 0 ? null : [.. groups];
        }

        /// <summary>
        ///     Tells whether the groups of a line of dashes can be the columns of a table: at least two groups, and not only
        ///     single dashes (which is a horizontal rule such as <c>- - -</c>).
        /// </summary>
        /// <param name="groups">The groups.</param>
        /// <returns><see langword="true"/> when the groups are columns.</returns>
        private static bool IsColumns((int Start, int End)[] groups) =>
            groups.Length >= 2 && groups.Any(group => group.End - group.Start >= 2);

        /// <summary>
        ///     Makes the shape of a table that cannot be one.
        /// </summary>
        /// <param name="reason">What is wrong, as the end of a sentence about the text.</param>
        /// <returns>A shape that carries the reason.</returns>
        private static Shape Failure(string reason) => new() { Problem = reason };

        /// <summary>
        ///     Finds out whether the text from a line is a table, and of which form.
        /// </summary>
        /// <param name="first">The zero-based index of the first line.</param>
        /// <returns>The shape; <see langword="null"/> when the text is not table-like; a shape with a problem when it looks like a table and fits no form.</returns>
        private Shape? Analyze(int first)
        {
            var top = DashGroups(LineText(first));
            return top is null ? AnalyzeSimple(first) : AnalyzeTop(first, top);
        }

        /// <summary>
        ///     Reads a simple table with a header: the line is the header, the line after it holds the dash groups.
        /// </summary>
        /// <param name="first">The index of the header line.</param>
        /// <returns>The shape, or <see langword="null"/> when no line of dash groups follows.</returns>
        private Shape? AnalyzeSimple(int first)
        {
            if (!IsDashLine(first + 1) || DashGroups(LineText(first + 1)) is not { } groups || !IsColumns(groups))
            {
                return null;
            }

            var count = Lines().Length;
            var shape = new Shape { Groups = groups };
            shape.HeaderLines.Add(first);
            var k = first + 2;
            while (k < count && LineText(k).Length > 0 && !IsDashLine(k))
            {
                shape.Rows.Add([k]);
                k++;
            }

            // A line of dashes after the rows closes the table; a blank line ends it as well
            shape.Last = IsDashLine(k) ? k : k - 1;
            return shape.Rows.Count == 0 ? Failure("a header and a line of dashes are not followed by a row") : shape;
        }

        /// <summary>
        ///     Reads a table that starts with a line of dashes: a headerless table or a multiline table.
        /// </summary>
        /// <param name="first">The index of the line of dashes.</param>
        /// <param name="top">The groups of dashes of the line.</param>
        /// <returns>The shape, or <see langword="null"/> when the text is a horizontal rule or a heading.</returns>
        private Shape? AnalyzeTop(int first, (int Start, int End)[] top)
        {
            // A single run of dashes is a rule: it only starts a multiline table when the lines below prove it; dashes that
            // are all single (- - -) are a rule and nothing else
            var single = top.Length == 1;
            if (!single && !IsColumns(top))
            {
                return null;
            }

            var count = Lines().Length;
            var second = first + 1;
            var blank = false;
            while (second < count && !IsDashLine(second))
            {
                blank |= LineText(second).Length == 0;
                second++;
            }

            if (second >= count || second == first + 1)
            {
                return single ? null : Failure("the line of dashes is not followed by rows and a closing line of dashes");
            }

            var afterBlank = second + 1 >= count || LineText(second + 1).Length == 0;
            var shape = new Shape { Groups = top, Last = second };
            if (blank || afterBlank)
            {
                // Rows and a closing line: the line of dash groups on top is the only one that gives the columns
                if (single)
                {
                    return null;
                }

                AddRows(shape, first + 1, second);
                shape.Multiline = blank;
                return shape.Rows.Count == 0 ? Failure("the line of dashes is not followed by a row") : shape;
            }

            // A header, then the line of dash groups under it, then the rows
            var columns = DashGroups(LineText(second))!;
            if (!IsColumns(columns))
            {
                return single ? null : Failure("the lines above the line of dashes are not followed by dash groups for the columns");
            }

            shape.Groups = columns;
            shape.Multiline = true;
            for (var k = first + 1; k < second; k++)
            {
                shape.HeaderLines.Add(k);
            }

            var closing = second + 1;
            while (closing < count && !IsDashLine(closing))
            {
                closing++;
            }

            if (closing >= count)
            {
                return Failure("the table is not closed by a line of dashes");
            }

            AddRows(shape, second + 1, closing, continuation: true);
            shape.Last = closing;
            return shape.Rows.Count == 0 ? Failure("the header is not followed by a row") : shape;
        }

        /// <summary>
        ///     Collects the rows between two lines: the blank lines separate them, and without a blank line every line is a row,
        ///     except that in a multiline table with a header a line whose first column is empty (and that has text in another
        ///     column) continues the row above, so that the lines of one wrapped cell are one cell.
        /// </summary>
        /// <remarks>
        ///     Pandoc itself reads every line between two blank lines as one row, so a body without blank lines is one row
        ///     there; the continuation rule is a deliberate superset that matches how such a table is written, and it never
        ///     applies when the body has a blank line (the blank lines decide) or when the table has no header.
        /// </remarks>
        /// <param name="shape">Receives the rows.</param>
        /// <param name="from">The first line of the rows.</param>
        /// <param name="to">The index after the last line of the rows.</param>
        /// <param name="continuation">Whether a line with an empty first column continues the row above (a multiline table with a header).</param>
        private void AddRows(Shape shape, int from, int to, bool continuation = false)
        {
            var current = new List<int>();
            var separated = Enumerable.Range(from, to - from).Any(k => LineText(k).Length == 0);
            var cuts = continuation ? Cuts(shape.Groups) : [];
            for (var k = from; k < to; k++)
            {
                if (LineText(k).Length == 0)
                {
                    FlushRow(shape, current);
                    continue;
                }

                if (!separated && continuation && shape.Rows.Count > 0 && ContinuesRow(LineText(k), cuts))
                {
                    shape.Rows[^1].Add(k);
                    continue;
                }

                current.Add(k);
                if (!separated)
                {
                    FlushRow(shape, current);
                }
            }

            FlushRow(shape, current);
        }

        /// <summary>
        ///     Tells whether a line of a multiline table continues the row above: the first column is empty and another
        ///     column has text.
        /// </summary>
        /// <param name="line">The text of the line.</param>
        /// <param name="cuts">The cut positions.</param>
        /// <returns><see langword="true"/> for a continuation line.</returns>
        private static bool ContinuesRow(string line, int[] cuts)
        {
            var cells = Cells(line, cuts);
            return cells[0].Length == 0 && cells.Skip(1).Any(cell => cell.Length > 0);
        }

        /// <summary>
        ///     Adds the collected lines to a shape as a row and starts the next one.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <param name="current">The lines of the row; emptied.</param>
        private static void FlushRow(Shape shape, List<int> current)
        {
            if (current.Count > 0)
            {
                shape.Rows.Add([.. current]);
                current.Clear();
            }
        }

        /// <summary>
        ///     Finds the cut positions of the columns: the middle of the gap between two groups of dashes.
        /// </summary>
        /// <param name="groups">The groups.</param>
        /// <returns>The index of the first character of every column but the first.</returns>
        private static int[] Cuts((int Start, int End)[] groups)
        {
            var cuts = new int[groups.Length - 1];
            for (var k = 0; k < cuts.Length; k++)
            {
                cuts[k] = groups[k].End + ((groups[k + 1].Start - groups[k].End) / 2);
            }

            return cuts;
        }

        /// <summary>
        ///     Looks for a word that a column boundary cuts in two, which means that the text is not aligned with the columns.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <returns>What is wrong, or <see langword="null"/> when every line fits its columns.</returns>
        private string? FindCrossing(Shape shape)
        {
            var cuts = Cuts(shape.Groups);
            foreach (var index in shape.HeaderLines.Concat(shape.Rows.SelectMany(row => row)))
            {
                var line = LineText(index);
                if (cuts.Any(cut => cut > 0 && cut < line.Length && line[cut - 1] != ' ' && line[cut] != ' '))
                {
                    return string.Create(CultureInfo.InvariantCulture, $"line {index + 1} has a word across the boundary of two columns, so the text is not aligned with the dashes");
                }
            }

            return null;
        }

        /// <summary>
        ///     Cuts one line into the text of its columns.
        /// </summary>
        /// <param name="line">The text of the line.</param>
        /// <param name="cuts">The cut positions.</param>
        /// <returns>The trimmed text of every column.</returns>
        private static string[] Cells(string line, int[] cuts)
        {
            var cells = new string[cuts.Length + 1];
            for (var k = 0; k < cells.Length; k++)
            {
                var from = Math.Min(k == 0 ? 0 : cuts[k - 1], line.Length);
                var to = Math.Min(k == cuts.Length ? line.Length : cuts[k], line.Length);
                cells[k] = line[from..to].Trim(' ');
            }

            return cells;
        }

        /// <summary>
        ///     Cuts the lines of one row and joins the lines of every cell with a space.
        /// </summary>
        /// <param name="indexes">The lines of the row.</param>
        /// <param name="cuts">The cut positions.</param>
        /// <returns>The text of every cell.</returns>
        private string[] RowCells(IReadOnlyList<int> indexes, int[] cuts)
        {
            var parts = indexes.Select(index => Cells(LineText(index), cuts)).ToList();
            return [.. Enumerable.Range(0, cuts.Length + 1).Select(k => string.Join(' ', parts.Select(part => part[k]).Where(text => text.Length > 0)))];
        }

        /// <summary>
        ///     Works out the alignment of the columns from the position of the text of the lines in them (Pandoc's rule).
        /// </summary>
        /// <param name="lines">The lines that decide: the header lines, or the first row when there is no header.</param>
        /// <param name="groups">The groups of dashes.</param>
        /// <param name="cuts">The cut positions.</param>
        /// <returns>The alignment of every column.</returns>
        private static ColumnAlign[] Alignments(IReadOnlyList<string> lines, (int Start, int End)[] groups, int[] cuts)
        {
            var result = new ColumnAlign[groups.Length];
            for (var k = 0; k < result.Length; k++)
            {
                var first = int.MaxValue;
                var last = -1;
                foreach (var line in lines)
                {
                    var from = Math.Min(k == 0 ? 0 : cuts[k - 1], line.Length);
                    var to = Math.Min(k == cuts.Length ? line.Length : cuts[k], line.Length);
                    var segment = line.AsSpan(from, to - from);
                    var lead = segment.Length - segment.TrimStart(' ').Length;
                    if (lead == segment.Length)
                    {
                        continue;
                    }

                    first = Math.Min(first, from + lead);
                    last = Math.Max(last, from + segment.TrimEnd(' ').Length);
                }

                // Text flush with both ends of the dashes leaves the alignment to the table; flush with one end aligns to it;
                // flush with neither is centered
                var flushLeft = first <= groups[k].Start;
                var flushRight = last >= groups[k].End;
                if (last < 0)
                {
                    result[k] = ColumnAlign.Default;
                }
                else if (flushLeft == flushRight)
                {
                    result[k] = flushLeft ? ColumnAlign.Default : ColumnAlign.Center;
                }
                else
                {
                    result[k] = flushLeft ? ColumnAlign.Left : ColumnAlign.Right;
                }
            }

            return result;
        }

        /// <summary>
        ///     Builds the table of a shape.
        /// </summary>
        /// <param name="shape">The shape of the table.</param>
        /// <param name="first">The index of the first line of the table.</param>
        /// <returns>The table with its cells cut out.</returns>
        private PandocTable Build(Shape shape, int first)
        {
            var cuts = Cuts(shape.Groups);
            var deciding = shape.HeaderLines.Count > 0 ? shape.HeaderLines : shape.Rows[0];
            var alignments = Alignments([.. deciding.Select(LineText)], shape.Groups, cuts);

            var total = shape.Groups.Sum(group => group.End - group.Start);
            var widths = shape.Groups.Select(group => (double)(group.End - group.Start) / total).ToArray();

            var longest = 0;
            for (var k = first; k <= shape.Last; k++)
            {
                longest = Math.Max(longest, LineText(k).Length);
            }

            var header = shape.HeaderLines.Count == 0
                ? null
                : new PandocTableRow(shape.HeaderLines[0] + 1, RowCells(shape.HeaderLines, cuts));
            var rows = shape.Rows.Select(row => new PandocTableRow(row[0] + 1, RowCells(row, cuts))).ToList();
            return new PandocTable(first + 1, alignments, widths, shape.Multiline, longest, header, rows);
        }
    }
}
