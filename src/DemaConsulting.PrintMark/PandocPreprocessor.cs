using System.Collections.Frozen;
using System.Globalization;

namespace DemaConsulting.PrintMark;

/// <summary>
///     What the Pandoc preprocessor found in one source: the text Markdig parses, and the list styles that the rewriting hid
///     from it.
/// </summary>
/// <param name="Text">
///     The source text with every Pandoc list marker rewritten to an ordinary one of the same width, so that every line and
///     column of the text is where it was in the source.
/// </param>
/// <param name="Lists">The style of every rewritten list by the one-based line of its first item.</param>
internal sealed record PandocPreprocessed(string Text, IReadOnlyDictionary<int, PandocListStyle> Lists)
{
    /// <summary>
    ///     Gets the tables that were written the Pandoc way (simple, headerless, multiline), by the number in their placeholder
    ///     line.
    /// </summary>
    public IReadOnlyDictionary<int, PandocTable> Tables { get; init; } = FrozenDictionary<int, PandocTable>.Empty;

    /// <summary>
    ///     Gets the table-like text that fits no Pandoc table form and was left as it is, in source order.
    /// </summary>
    public IReadOnlyList<PandocTableProblem> Problems { get; init; } = [];
}

/// <summary>
///     How the markers of a list that was written the Pandoc way are counted and formatted.
/// </summary>
/// <param name="Numbering">The kind of the numbers.</param>
/// <param name="Delimiter">What surrounds a number.</param>
/// <param name="Start">The value of the first number, from 1.</param>
internal sealed record PandocListStyle(ListNumbering Numbering, ListDelimiter Delimiter, int Start);

/// <summary>
///     Rewrites the Pandoc list markers that Markdown does not know into ordinary ones that Markdig turns into lists, and
///     keeps what the rewriting hid in a side table.
/// </summary>
/// <remarks>
///     <para>
///         Pandoc writes ordered lists as <c>(a) one</c>, <c>a) one</c>, <c>iv. four</c>, <c>(1) one</c> and <c>#. one</c>.
///         Markdig reads such a line as text, so the items of the list merge into one paragraph. The preprocessor finds
///         the lists by the Pandoc rules and replaces each marker by <c>1.</c> or <c>1)</c>, padded with spaces to the
///         width of the marker it replaces. Every line, every column, and so every nested block and every diagnostic
///         keeps its place. The style, the start, and the delimiter of each list are recorded under the line of its first
///         item, and the converter reads them when it builds the list.
///     </para>
///     <para>
///         Ordinary prose is never turned into a list. Pandoc itself reads a paragraph that starts with <c>(a) is a
///         sentence.</c> as a list, and PrintMark is stricter: a marker that Markdown does not know and that can just as well
///         start a sentence (<c>(a)</c>, <c>a)</c>, <c>A.</c>, <c>i.</c>, <c>(1)</c>, <c>(iv)</c>) starts a list only when a
///         second item follows it at the same indent with the same delimiter style and the next value (<c>(a)</c> then
///         <c>(b)</c>, <c>i.</c> then <c>ii.</c>). A solitary marker stays text, and so does an initial such as <c>J. Smith</c>
///         (an uppercase letter and a period need two spaces after them, as in Pandoc). The automatic marker <c>#.</c> is
///         never the start of a sentence and is a list on its own; a list of the ordinary kind (<c>1.</c>, <c>1)</c>) is
///         Markdown and is not this unit's to rewrite. The work of a list that is not yet certain is kept back and dropped
///         with the list when it ends without a second item.
///     </para>
///     <para>
///         The preprocessor leaves alone the YAML front matter, fenced code, indented code, HTML comments, and block
///         quotations (a list inside a quotation is a documented limit). A list of the ordinary kind (<c>1.</c>,
///         <c>1)</c>, bullets) is never rewritten, so a document without Pandoc lists comes out unchanged.
///     </para>
///     <para>
///         The class is stateless and a pure function of its input, and therefore thread-safe and deterministic.
///     </para>
/// </remarks>
internal static partial class PandocPreprocessor
{
    /// <summary>
    ///     The width of a tab stop in columns, which is how Markdown counts the indent of a line.
    /// </summary>
    private const int TabWidth = 4;

    /// <summary>
    ///     The most digits of a decimal marker, which is the limit CommonMark sets for an ordered list.
    /// </summary>
    private const int MaxDigits = 9;

    /// <summary>
    ///     The most characters of the letters or digits of a marker such as <c>(xxxviii)</c>.
    /// </summary>
    private const int MaxTokenLength = 15;

    /// <summary>
    ///     The most columns of white space after a marker that still count as the gap before the text of the item (more is
    ///     the start of an indented code block).
    /// </summary>
    private const int MaxMarkerGap = 4;

    /// <summary>
    ///     The values and symbols of a roman numeral from the greatest down, with how often one may repeat.
    /// </summary>
    private static readonly (int Value, string Symbol, int Repeat)[] RomanParts =
    [
        (1000, "M", 3), (900, "CM", 1), (500, "D", 1), (400, "CD", 1), (100, "C", 3), (90, "XC", 1),
        (50, "L", 1), (40, "XL", 1), (10, "X", 3), (9, "IX", 1), (5, "V", 1), (4, "IV", 1), (1, "I", 3)
    ];

    /// <summary>
    ///     Rewrites the Pandoc list markers of a source.
    /// </summary>
    /// <param name="text">The source text. Must not be null.</param>
    /// <returns>The rewritten text (the text itself when nothing was rewritten) and the list styles; never null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static PandocPreprocessed Run(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // A marker has a closing parenthesis or a period after its number or letters, and a table has a line of dashes with a
        // group of two or more, so a text without any of them holds neither
        if (text.AsSpan().IndexOfAny(").") < 0 && !text.Contains("--", StringComparison.Ordinal))
        {
            return new PandocPreprocessed(text, FrozenDictionary<int, PandocListStyle>.Empty);
        }

        var scanner = new Scanner(text);
        scanner.Scan();
        return scanner.Result();
    }

    /// <summary>
    ///     Reads a roman numeral in either case.
    /// </summary>
    /// <param name="token">The letters.</param>
    /// <param name="value">Receives the value, from 1 to 3999.</param>
    /// <returns><see langword="true"/> when the letters are a numeral in the usual form (IV, not IIII).</returns>
    internal static bool TryReadRoman(ReadOnlySpan<char> token, out int value)
    {
        value = 0;
        if (token.IsEmpty)
        {
            return false;
        }

        var upper = token.ToString().ToUpperInvariant();
        var position = 0;
        foreach (var (partValue, symbol, repeat) in RomanParts)
        {
            var count = 0;
            while (upper.AsSpan(position).StartsWith(symbol, StringComparison.Ordinal))
            {
                position += symbol.Length;
                value += partValue;
                count++;
                if (count > repeat)
                {
                    return false;
                }
            }
        }

        return position == upper.Length;
    }

    /// <summary>
    ///     Which kind of list a marker belongs to.
    /// </summary>
    private enum Flavor
    {
        /// <summary>A bullet list.</summary>
        Bullet,

        /// <summary>A list numbered the Markdown way (<c>1.</c> or <c>1)</c>).</summary>
        Plain,

        /// <summary>A list numbered the Pandoc way.</summary>
        Fancy
    }

    /// <summary>
    ///     A list marker that was read from the start of a line.
    /// </summary>
    /// <param name="Flavor">The kind of list.</param>
    /// <param name="Start">The index in the line of the first character of the marker.</param>
    /// <param name="Length">The number of characters of the marker, including its parentheses and delimiter.</param>
    /// <param name="Numbering">The kind of the numbers of a numbered marker.</param>
    /// <param name="Delimiter">What surrounds the number of a numbered marker.</param>
    /// <param name="Value">The value of the number of a numbered marker; 1 for <c>#</c>.</param>
    /// <param name="Hash">Whether the marker is the automatic <c>#</c>.</param>
    /// <param name="Token">The letters or digits of a numbered marker, without parentheses and delimiter.</param>
    /// <param name="Content">The column at which the text of the item starts.</param>
    private sealed record Marker(
        Flavor Flavor,
        int Start,
        int Length,
        ListNumbering Numbering,
        ListDelimiter Delimiter,
        int Value,
        bool Hash,
        string Token,
        int Content);

    /// <summary>
    ///     A list that is open while the lines are read.
    /// </summary>
    private sealed class OpenList
    {
        /// <summary>Gets the column of the marker of the items.</summary>
        public required int MarkerColumn { get; init; }

        /// <summary>Gets or sets the column where the text of the items starts.</summary>
        public required int ContentColumn { get; set; }

        /// <summary>Gets the marker of the first item, which decides what the other items may be.</summary>
        public required Marker First { get; init; }

        /// <summary>Gets the delimiter of the markers that Markdig sees, which is a period or a parenthesis (0 for a bullet list).</summary>
        public char Delimiter { get; init; }

        /// <summary>
        ///     Gets or sets what the scan would do for the list (rewrite its markers, record its style), kept back until the list
        ///     is confirmed, or <see langword="null"/> when the list is certain. A list whose first marker could just as well
        ///     start a sentence (<c>(a) is a sentence.</c>) is tentative: it is a list only when a second item of the same kind
        ///     with the next value follows, and the kept back work is dropped with the list when it ends without one.
        /// </summary>
        public List<Action>? Deferred { get; set; }

        /// <summary>Gets or sets the value, in the numbering of the list, of the last item that was read (what a tentative list counts from).</summary>
        public int LastValue { get; set; }
    }

    /// <summary>
    ///     Reads the lines of one text and rewrites its markers; one instance per call.
    /// </summary>
    private sealed partial class Scanner
    {
        /// <summary>The text that is read.</summary>
        private readonly string _text;

        /// <summary>The characters of the text, rewritten in place (a marker is replaced by one of the same width).</summary>
        private readonly char[] _chars;

        /// <summary>The styles found, by the line of the first item.</summary>
        private readonly Dictionary<int, PandocListStyle> _lists = [];

        /// <summary>The open lists, outermost first.</summary>
        private readonly List<OpenList> _open = [];

        /// <summary>Whether a character was rewritten.</summary>
        private bool _changed;

        /// <summary>Whether the previous line was blank (or there was none).</summary>
        private bool _previousBlank = true;

        /// <summary>Whether the previous line was a heading with number signs.</summary>
        private bool _previousHeading;

        /// <summary>The list that the previous line was an item of, or <see langword="null"/>.</summary>
        private OpenList? _previousItem;

        /// <summary>The character of the open code fence, or 0 outside a fence.</summary>
        private char _fenceChar;

        /// <summary>The length of the opening code fence.</summary>
        private int _fenceLength;

        /// <summary>Whether the line being read is inside an HTML comment.</summary>
        private bool _inComment;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Scanner"/> class.
        /// </summary>
        /// <param name="text">The text to read.</param>
        public Scanner(string text)
        {
            _text = text;
            _chars = text.ToCharArray();
        }

        /// <summary>
        ///     Gets the outcome of the scan.
        /// </summary>
        /// <returns>The rewritten text and the list styles.</returns>
        public PandocPreprocessed Result() =>
            new(ApplyTableEdits(_changed ? new string(_chars) : _text), _lists.Count == 0 ? FrozenDictionary<int, PandocListStyle>.Empty : _lists.ToFrozenDictionary())
            {
                Tables = TableResult(),
                Problems = [.. _problems]
            };

        /// <summary>
        ///     Reads every line of the text.
        /// </summary>
        public void Scan()
        {
            var lineNumber = 0;
            var index = 0;
            var inFrontMatter = false;
            while (index < _chars.Length)
            {
                lineNumber++;
                var start = index;
                var end = EndOfLine(index);
                index = AfterBreak(end);

                // YAML front matter starts on the first line and ends at a line of three dashes or dots
                var line = new ReadOnlySpan<char>(_chars, start, end - start).TrimEnd();
                if (lineNumber == 1 && line.SequenceEqual("---") && FrontMatterEnds(index))
                {
                    inFrontMatter = true;
                    continue;
                }

                if (inFrontMatter)
                {
                    inFrontMatter = !(line.SequenceEqual("---") || line.SequenceEqual("..."));
                    Remember(blank: false, heading: false);
                    continue;
                }

                ReadLine(start, end, lineNumber);

                // A table that was found took the lines up to its end with it
                if (_resumeLine > 0)
                {
                    index = _resumeIndex;
                    lineNumber = _resumeLine;
                    _resumeLine = 0;
                }
            }
        }

        /// <summary>
        ///     Finds the end of the line that starts at an index.
        /// </summary>
        /// <param name="from">The index of the first character of the line.</param>
        /// <returns>The index of the line break, or the length of the text.</returns>
        private int EndOfLine(int from)
        {
            var index = from;
            while (index < _chars.Length && _chars[index] is not ('\n' or '\r'))
            {
                index++;
            }

            return index;
        }

        /// <summary>
        ///     Skips the line break at an index.
        /// </summary>
        /// <param name="index">The index of the line break, or the length of the text.</param>
        /// <returns>The index of the first character of the next line.</returns>
        private int AfterBreak(int index)
        {
            if (index >= _chars.Length)
            {
                return index;
            }

            return _chars[index] == '\r' && index + 1 < _chars.Length && _chars[index + 1] == '\n' ? index + 2 : index + 1;
        }

        /// <summary>
        ///     Tells whether a closing line of a front matter block follows.
        /// </summary>
        /// <param name="from">The index of the first character after the opening line.</param>
        /// <returns><see langword="true"/> when a line of <c>---</c> or <c>...</c> follows.</returns>
        private bool FrontMatterEnds(int from)
        {
            var index = from;
            while (index < _chars.Length)
            {
                var end = EndOfLine(index);
                var line = new ReadOnlySpan<char>(_chars, index, end - index).TrimEnd();
                if (line.SequenceEqual("---") || line.SequenceEqual("..."))
                {
                    return true;
                }

                index = AfterBreak(end);
            }

            return false;
        }

        /// <summary>
        ///     Reads one line: tracks the blocks that hide markers and the open lists, and rewrites a Pandoc marker.
        /// </summary>
        /// <param name="start">The index of the first character of the line.</param>
        /// <param name="end">The index after the last character of the line (before its line break).</param>
        /// <param name="lineNumber">The one-based number of the line.</param>
        private void ReadLine(int start, int end, int lineNumber)
        {
            var line = new ReadOnlySpan<char>(_chars, start, end - start);

            // An HTML comment and a code fence hide their lines; only their end matters
            if (_inComment || _fenceChar != '\0')
            {
                if (_inComment && line.Contains("-->", StringComparison.Ordinal))
                {
                    _inComment = false;
                }
                else if (_fenceChar != '\0' && IsClosingFence(line))
                {
                    _fenceChar = '\0';
                }

                Remember(blank: false, heading: false);
                return;
            }

            var column = 0;
            var position = 0;
            while (position < line.Length && line[position] is ' ' or '\t')
            {
                column = line[position] == '\t' ? column + TabWidth - (column % TabWidth) : column + 1;
                position++;
            }

            if (position == line.Length)
            {
                Remember(blank: true, heading: false);
                return;
            }

            var rest = line[position..];
            var marker = ReadMarker(rest, position, column);

            // The lists that this line is not part of are closed, and the indent is measured from the content around it
            CloseLists(column, marker is not null);
            if (column - ContainerColumn(column, marker is not null) >= TabWidth)
            {
                // Code (or the continuation of a paragraph): nothing to read
                Remember(blank: false, heading: false);
                return;
            }

            if (marker is not null)
            {
                ReadItem(marker, column, lineNumber, start);
                Remember(blank: false, heading: false, keepItem: true);
                return;
            }

            if (TryOpenFence(rest))
            {
                Remember(blank: false, heading: false);
                return;
            }

            if (rest.StartsWith("<!--", StringComparison.Ordinal))
            {
                _inComment = !rest.Contains("-->", StringComparison.Ordinal);
            }
            else if (_previousBlank && TryReadTable(lineNumber - 1, position))
            {
                Remember(blank: false, heading: false);
                return;
            }

            Remember(blank: false, heading: IsHeading(rest));
        }

        /// <summary>
        ///     Remembers what the line that was read was, for the line after it.
        /// </summary>
        /// <param name="blank">Whether the line was blank.</param>
        /// <param name="heading">Whether the line was a heading.</param>
        /// <param name="keepItem">Whether the line was a list item, so that a list may start directly under it.</param>
        private void Remember(bool blank, bool heading, bool keepItem = false)
        {
            _previousBlank = blank;
            _previousHeading = heading;
            if (!keepItem)
            {
                _previousItem = null;
            }
        }

        /// <summary>
        ///     Finds the column that the content around a line starts at: the text of the enclosing item, or 0.
        /// </summary>
        /// <param name="column">The column of the first character of the line.</param>
        /// <param name="isMarker">Whether the line starts with a list marker.</param>
        /// <returns>The column to measure the indent of the line from.</returns>
        private int ContainerColumn(int column, bool isMarker)
        {
            if (_open.Count == 0)
            {
                return 0;
            }

            // A marker in the range of an open item is another item of that list, so it is measured from the item before
            var top = _open[^1];
            if (isMarker && column < top.ContentColumn)
            {
                return _open.Count > 1 ? _open[^2].ContentColumn : 0;
            }

            return top.ContentColumn;
        }

        /// <summary>
        ///     Closes the lists that a line is not part of.
        /// </summary>
        /// <param name="column">The column of the first character of the line.</param>
        /// <param name="isMarker">Whether the line starts with a list marker.</param>
        private void CloseLists(int column, bool isMarker)
        {
            while (_open.Count > 0)
            {
                var top = _open[^1];

                // A line in the text column belongs to the item; a marker between the marker column and the text column is
                // another item; a line of text that is not far enough in continues the item as a paragraph only when the
                // line before was not blank
                var inside = column >= top.ContentColumn
                    || (isMarker ? column >= top.MarkerColumn : !_previousBlank);
                if (inside)
                {
                    return;
                }

                _open.RemoveAt(_open.Count - 1);
            }
        }

        /// <summary>
        ///     Handles a line that starts with a list marker: continues or starts a list, and rewrites a Pandoc marker.
        /// </summary>
        /// <param name="marker">The marker.</param>
        /// <param name="column">The column of the marker.</param>
        /// <param name="lineNumber">The one-based line number.</param>
        /// <param name="lineStart">The index of the first character of the line.</param>
        private void ReadItem(Marker marker, int column, int lineNumber, int lineStart)
        {
            var top = _open.Count > 0 ? _open[^1] : null;
            var parentItem = _previousItem;
            _previousItem = null;

            // The marker may be another item of the list that is open at this column
            var sibling = top is not null && column >= top.MarkerColumn && column < top.ContentColumn;
            if (top is not null && sibling && Continues(top.First, marker))
            {
                // A tentative list becomes a list when this item is the next one of it, at the same indent
                var value = ValueIn(marker, top.First.Numbering);
                if (top.Deferred is not null && column == top.MarkerColumn && value == top.LastValue + 1)
                {
                    Confirm(top);
                }

                top.LastValue = value;
                if (marker.Flavor == Flavor.Fancy)
                {
                    var delimiterOfList = top.Delimiter;
                    Apply(() => Rewrite(marker, lineStart, delimiterOfList));
                }

                top.ContentColumn = marker.Content;
                _previousItem = top;
                return;
            }

            // A Pandoc list needs a blank line before it (or a heading, or the item that holds it); without one the line is
            // the text of the item it follows, as in Pandoc
            if (marker.Flavor == Flavor.Fancy && !(_previousBlank || _previousHeading || (parentItem is not null && parentItem.MarkerColumn < column)))
            {
                return;
            }

            // A marker of another kind at the place of an item ends that list and starts another
            OpenList? replaced = null;
            if (top is not null && sibling && column == top.MarkerColumn)
            {
                replaced = top;
                _open.RemoveAt(_open.Count - 1);
            }

            // Markdig joins two lists that follow each other and use the same delimiter, so a Pandoc list that takes the place
            // of a numbered list gets the other delimiter (a tentative list that was never rewritten needs no such care)
            var delimiter = marker.Delimiter == ListDelimiter.Period ? '.' : ')';
            if (marker.Flavor == Flavor.Bullet)
            {
                delimiter = '\0';
            }
            else if (marker.Flavor == Flavor.Fancy && replaced is not null && replaced.Deferred is null && replaced.Delimiter == delimiter)
            {
                delimiter = delimiter == '.' ? ')' : '.';
            }

            // A marker that can start a sentence (a letter, a roman numeral, or a number in parentheses) is a list only with a
            // second item, so that a paragraph that happens to start with one is never turned into a list; the automatic
            // marker (#.) is never the start of a sentence and is a list at once
            var list = new OpenList
            {
                MarkerColumn = column,
                ContentColumn = marker.Content,
                First = marker,
                Delimiter = delimiter,
                LastValue = marker.Value,
                Deferred = marker.Flavor == Flavor.Fancy && !marker.Hash ? [] : null
            };
            _open.Add(list);
            _previousItem = list;
            if (marker.Flavor == Flavor.Fancy)
            {
                var style = new PandocListStyle(marker.Numbering, marker.Delimiter, marker.Value);
                Apply(() => _lists[lineNumber] = style);
                Apply(() => Rewrite(marker, lineStart, delimiter));
            }
        }

        /// <summary>
        ///     Does a piece of the work of a list: at once, or kept with the innermost tentative list that is open, which is done
        ///     (or dropped) with that list.
        /// </summary>
        /// <param name="work">What to do: a rewrite of a marker or the record of a style.</param>
        private void Apply(Action work)
        {
            for (var i = _open.Count - 1; i >= 0; i--)
            {
                if (_open[i].Deferred is { } kept)
                {
                    kept.Add(work);
                    return;
                }
            }

            work();
        }

        /// <summary>
        ///     Makes a tentative list a list: its kept back work is done, or passed to the tentative list around it.
        /// </summary>
        /// <param name="list">The list that a second item has confirmed.</param>
        private void Confirm(OpenList list)
        {
            var kept = list.Deferred!;
            list.Deferred = null;
            foreach (var work in kept)
            {
                Apply(work);
            }
        }

        /// <summary>
        ///     Gets the value of a marker in the numbering of a list: a lone letter is its place in the alphabet in an alphabetic
        ///     list, and the numeral of the letters in a roman one (v is 5 there and 22 in an alphabetic list).
        /// </summary>
        /// <param name="marker">The marker.</param>
        /// <param name="numbering">The numbering of the list the marker is an item of.</param>
        /// <returns>The value, or 0 when the marker has none in that numbering.</returns>
        private static int ValueIn(Marker marker, ListNumbering numbering)
        {
            var token = marker.Token.AsSpan();
            switch (numbering)
            {
                case ListNumbering.LowerAlpha:
                case ListNumbering.UpperAlpha:
                    return token.Length == 1 ? char.ToLowerInvariant(token[0]) - 'a' + 1 : 0;
                case ListNumbering.LowerRoman:
                case ListNumbering.UpperRoman:
                    return TryReadRoman(token, out var roman) ? roman : 0;
                default:
                    return marker.Value;
            }
        }

        /// <summary>
        ///     Replaces a Pandoc marker by an ordinary one of the same width.
        /// </summary>
        /// <param name="marker">The marker.</param>
        /// <param name="lineStart">The index of the first character of the line.</param>
        /// <param name="delimiter">The delimiter of the ordinary marker, a period or a closing parenthesis.</param>
        private void Rewrite(Marker marker, int lineStart, char delimiter)
        {
            var at = lineStart + marker.Start;
            _chars[at] = '1';
            _chars[at + 1] = delimiter;
            for (var i = 2; i < marker.Length; i++)
            {
                _chars[at + i] = ' ';
            }

            _changed = true;
        }

        /// <summary>
        ///     Opens a code fence when the text starts with one.
        /// </summary>
        /// <param name="rest">The line without its indent.</param>
        /// <returns><see langword="true"/> when the line opens a fence.</returns>
        private bool TryOpenFence(ReadOnlySpan<char> rest)
        {
            var fence = rest[0];
            if (fence is not ('`' or '~'))
            {
                return false;
            }

            var length = 0;
            while (length < rest.Length && rest[length] == fence)
            {
                length++;
            }

            // The information after a backtick fence may not hold a backtick; otherwise the line is a code span
            if (length < 3 || (fence == '`' && rest[length..].Contains('`')))
            {
                return false;
            }

            _fenceChar = fence;
            _fenceLength = length;
            return true;
        }

        /// <summary>
        ///     Tells whether a line closes the open code fence, whatever its indent.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <returns><see langword="true"/> when the line is a fence of the same character, at least as long, and nothing else.</returns>
        private bool IsClosingFence(ReadOnlySpan<char> line)
        {
            var trimmed = line.Trim();
            return trimmed.Length >= _fenceLength && !trimmed.ContainsAnyExcept(_fenceChar);
        }

        /// <summary>
        ///     Tells whether another item of a list may follow the first marker of the list.
        /// </summary>
        /// <param name="first">The marker of the first item of the list.</param>
        /// <param name="marker">The marker.</param>
        /// <returns><see langword="true"/> when the marker has the kind of the list.</returns>
        private static bool Continues(Marker first, Marker marker)
        {
            switch (first.Flavor)
            {
                case Flavor.Bullet:
                    return marker.Flavor == Flavor.Bullet;

                case Flavor.Plain:
                    // The automatic number of Pandoc may follow numbers written out, with the same delimiter
                    return marker.Flavor == Flavor.Plain || (marker.Hash && marker.Delimiter == first.Delimiter);

                default:
                    if (marker.Flavor != Flavor.Fancy || marker.Delimiter != first.Delimiter || marker.Hash != first.Hash)
                    {
                        return false;
                    }

                    return marker.Hash || FitsFamily(marker, first.Numbering);
            }
        }

        /// <summary>
        ///     Tells whether a later marker belongs to the family of its list: a letter that is also a roman numeral (v, x) is a
        ///     numeral in a roman list and a letter in an alphabetic one.
        /// </summary>
        /// <param name="marker">The marker.</param>
        /// <param name="numbering">The numbering of the list.</param>
        /// <returns><see langword="true"/> when the marker can be an item of such a list.</returns>
        private static bool FitsFamily(Marker marker, ListNumbering numbering)
        {
            if (marker.Numbering == numbering)
            {
                return true;
            }

            var token = marker.Token.AsSpan();
            return numbering switch
            {
                ListNumbering.LowerAlpha => token.Length == 1 && char.IsAsciiLetterLower(token[0]),
                ListNumbering.UpperAlpha => token.Length == 1 && char.IsAsciiLetterUpper(token[0]),
                ListNumbering.LowerRoman => IsLower(token) && TryReadRoman(token, out _),
                ListNumbering.UpperRoman => IsUpper(token) && TryReadRoman(token, out _),
                _ => false
            };
        }

        /// <summary>
        ///     Tells whether a text consists of lower-case ASCII letters.
        /// </summary>
        /// <param name="token">The text.</param>
        /// <returns><see langword="true"/> when the text is not empty and holds nothing but a to z.</returns>
        private static bool IsLower(ReadOnlySpan<char> token) => !token.IsEmpty && token.IndexOfAnyExceptInRange('a', 'z') < 0;

        /// <summary>
        ///     Tells whether a text consists of upper-case ASCII letters.
        /// </summary>
        /// <param name="token">The text.</param>
        /// <returns><see langword="true"/> when the text is not empty and holds nothing but A to Z.</returns>
        private static bool IsUpper(ReadOnlySpan<char> token) => !token.IsEmpty && token.IndexOfAnyExceptInRange('A', 'Z') < 0;

        /// <summary>
        ///     Tells whether a line is a heading marked with number signs.
        /// </summary>
        /// <param name="rest">The line without its indent.</param>
        /// <returns><see langword="true"/> when one to six number signs are followed by white space or the end of the line.</returns>
        private static bool IsHeading(ReadOnlySpan<char> rest)
        {
            var count = 0;
            while (count < rest.Length && rest[count] == '#')
            {
                count++;
            }

            return count is >= 1 and <= 6 && (count == rest.Length || rest[count] is ' ' or '\t');
        }

        /// <summary>
        ///     Reads a list marker at the start of a line.
        /// </summary>
        /// <param name="rest">The line without its indent.</param>
        /// <param name="position">The index of the first character after the indent.</param>
        /// <param name="column">The column of that character.</param>
        /// <returns>The marker, or <see langword="null"/> when the line does not start with one.</returns>
        private static Marker? ReadMarker(ReadOnlySpan<char> rest, int position, int column)
        {
            var first = rest[0];
            if (first is '-' or '+' or '*')
            {
                return IsThematicBreak(rest)
                    ? null
                    : Build(Flavor.Bullet, rest, position, column, 1, ListNumbering.Decimal, ListDelimiter.Period, 1, false, string.Empty);
            }

            if (!char.IsAsciiDigit(first))
            {
                return ReadFancyMarker(rest, position, column);
            }

            var digits = 0;
            while (digits < rest.Length && char.IsAsciiDigit(rest[digits]))
            {
                digits++;
            }

            if (digits > MaxDigits || digits >= rest.Length || rest[digits] is not ('.' or ')'))
            {
                return null;
            }

            var delimiter = rest[digits] == '.' ? ListDelimiter.Period : ListDelimiter.OneParen;
            _ = int.TryParse(rest[..digits], NumberStyles.None, CultureInfo.InvariantCulture, out var number);
            return Build(Flavor.Plain, rest, position, column, digits + 1, ListNumbering.Decimal, delimiter, number, false, string.Empty);
        }

        /// <summary>
        ///     Reads a marker in the Pandoc style: <c>(a)</c>, <c>a)</c>, <c>a.</c>, <c>(1)</c>, <c>#.</c>.
        /// </summary>
        /// <param name="rest">The line from the marker.</param>
        /// <param name="position">The index of the marker in the line.</param>
        /// <param name="column">The column of the marker.</param>
        /// <returns>The marker, or <see langword="null"/> when the text is not one.</returns>
        private static Marker? ReadFancyMarker(ReadOnlySpan<char> rest, int position, int column)
        {
            if (rest[0] == '#')
            {
                if (rest.Length < 2 || rest[1] is not ('.' or ')'))
                {
                    return null;
                }

                var hashDelimiter = rest[1] == '.' ? ListDelimiter.Period : ListDelimiter.OneParen;
                return Build(Flavor.Fancy, rest, position, column, 2, ListNumbering.Decimal, hashDelimiter, 1, true, "#");
            }

            var twoParens = rest[0] == '(';
            var from = twoParens ? 1 : 0;
            var end = from;
            while (end < rest.Length && end - from <= MaxTokenLength && char.IsAsciiLetterOrDigit(rest[end]))
            {
                end++;
            }

            // The token ends at the delimiter: a closing parenthesis when it opened with one, a period or a parenthesis if not
            var token = rest[from..end];
            if (token.IsEmpty || token.Length > MaxTokenLength || end >= rest.Length)
            {
                return null;
            }

            var delimiter = ListDelimiter.TwoParens;
            if (twoParens ? rest[end] != ')' : rest[end] is not ('.' or ')'))
            {
                return null;
            }

            if (!twoParens)
            {
                delimiter = rest[end] == '.' ? ListDelimiter.Period : ListDelimiter.OneParen;
            }

            // A number written out without parentheses is an ordinary list, which is left as it is
            if (!TryClassify(token, out var numbering, out var value) || (!twoParens && numbering == ListNumbering.Decimal))
            {
                return null;
            }

            var marker = Build(Flavor.Fancy, rest, position, column, end + 1, numbering, delimiter, value, false, token.ToString());

            // An uppercase letter and a period need two spaces after them, so that the initial of a name ("B. Russell") is not a list
            var initial = token.Length == 1 && char.IsAsciiLetterUpper(token[0]);
            return marker is not null && delimiter == ListDelimiter.Period && initial && SpacesAfter(rest, marker.Length, column + marker.Length) < 2
                ? null
                : marker;
        }

        /// <summary>
        ///     Tells what the letters or digits of a marker count: the kind of number and its value.
        /// </summary>
        /// <param name="token">The letters or digits.</param>
        /// <param name="numbering">Receives the kind of number.</param>
        /// <param name="value">Receives the value, from 1.</param>
        /// <returns><see langword="true"/> when the token is a number, a letter, or a roman numeral.</returns>
        private static bool TryClassify(ReadOnlySpan<char> token, out ListNumbering numbering, out int value)
        {
            numbering = ListNumbering.Decimal;
            value = 0;
            if (char.IsAsciiDigit(token[0]))
            {
                return token.Length <= MaxDigits && token.IndexOfAnyExceptInRange('0', '9') < 0
                    && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;
            }

            var lower = IsLower(token);
            if (!lower && !IsUpper(token))
            {
                return false;
            }

            // A lone letter is a letter, except for i, which starts a list of roman numerals
            if (token.Length == 1 && token[0] is not ('i' or 'I'))
            {
                numbering = lower ? ListNumbering.LowerAlpha : ListNumbering.UpperAlpha;
                value = char.ToLowerInvariant(token[0]) - 'a' + 1;
                return true;
            }

            numbering = lower ? ListNumbering.LowerRoman : ListNumbering.UpperRoman;
            return TryReadRoman(token, out value);
        }

        /// <summary>
        ///     Builds a marker once its extent is known: checks that white space follows it and finds the text column.
        /// </summary>
        /// <param name="flavor">The kind of list.</param>
        /// <param name="rest">The line from the marker.</param>
        /// <param name="position">The index of the marker in the line.</param>
        /// <param name="column">The column of the marker.</param>
        /// <param name="length">The number of characters of the marker.</param>
        /// <param name="numbering">The kind of number.</param>
        /// <param name="delimiter">The delimiter.</param>
        /// <param name="value">The value of the number.</param>
        /// <param name="hash">Whether the marker is the automatic number.</param>
        /// <param name="token">The letters or digits of the marker.</param>
        /// <returns>The marker, or <see langword="null"/> when no white space follows it.</returns>
        private static Marker? Build(
            Flavor flavor,
            ReadOnlySpan<char> rest,
            int position,
            int column,
            int length,
            ListNumbering numbering,
            ListDelimiter delimiter,
            int value,
            bool hash,
            string token)
        {
            if (length < rest.Length && rest[length] is not (' ' or '\t'))
            {
                return null;
            }

            var end = column + length;
            var gap = SpacesAfter(rest, length, end);

            // No text, or text five or more columns away (indented code), puts the text one column after the marker
            var content = rest[length..].IsWhiteSpace() || gap > MaxMarkerGap ? end + 1 : end + gap;
            return new Marker(flavor, position, length, numbering, delimiter, value, hash, token, content);
        }

        /// <summary>
        ///     Counts the columns of white space after a marker.
        /// </summary>
        /// <param name="rest">The line from the marker.</param>
        /// <param name="from">The index in <paramref name="rest"/> after the marker.</param>
        /// <param name="column">The column after the marker.</param>
        /// <returns>The number of columns of spaces and tabs before the text, or before the end of the line.</returns>
        private static int SpacesAfter(ReadOnlySpan<char> rest, int from, int column)
        {
            var width = 0;
            for (var i = from; i < rest.Length && rest[i] is ' ' or '\t'; i++)
            {
                var current = column + width;
                width += rest[i] == '\t' ? TabWidth - (current % TabWidth) : 1;
            }

            return width;
        }

        /// <summary>
        ///     Tells whether a line is a horizontal rule made of three or more dashes, stars, or underscores and spaces.
        /// </summary>
        /// <param name="rest">The line without its indent.</param>
        /// <returns><see langword="true"/> when the line is a rule.</returns>
        private static bool IsThematicBreak(ReadOnlySpan<char> rest)
        {
            var mark = rest[0];
            var count = 0;
            foreach (var c in rest)
            {
                if (c == mark)
                {
                    count++;
                }
                else if (c is not (' ' or '\t'))
                {
                    return false;
                }
            }

            return count >= 3;
        }
    }
}
