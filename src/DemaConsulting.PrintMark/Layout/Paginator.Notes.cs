using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Footnote handling of the paginator: reserves the room of the notes of a page while the page is filled, splits a note
///     that does not fit, carries the rest to the next page, and builds the rows of the strip that the placer draws at the
///     bottom of the page.
/// </summary>
/// <remarks>
///     <para>
///         The notes of a page are derived data of the rows on the page: the layout lays each note out once, the paginator
///         reserves their height while it fills the page, and the notes of the page are taken from the rows that the page
///         ends up with. Nothing feeds back, so layout is a single forward pass.
///     </para>
///     <para>
///         A row that is not the first of its page is placed only when its notes fit whole; a row whose notes do not fit
///         moves to the next page with its reference (the usual rules for where a page may break still apply). The first
///         row of a page cannot move, so its notes are placed as far as they fit and a note that does not fit entirely is
///         split between two lines, leaving at least the orphan lines on this page and the widow lines on the next; what
///         is left carries to the top of the notes of the next page. The notes may take at most
///         <see cref="FootnoteStyle.MaxHeight"/> of the content area, so every page keeps room for body text, and a page
///         that only holds carried notes is added when the document ends with a carry.
///     </para>
/// </remarks>
internal static partial class Paginator
{
    /// <summary>
    ///     A stretch of the rows of a footnote on a page: the whole note, its first lines, or the lines that carried over.
    /// </summary>
    /// <param name="Body">The note.</param>
    /// <param name="Start">The index of the first row of the stretch.</param>
    /// <param name="End">The index after the last row of the stretch.</param>
    private sealed record NotePiece(FootnoteBody Body, int Start, int End)
    {
        /// <summary>
        ///     Gets the height of the stretch in points.
        /// </summary>
        public double Height => FootnoteBody.HeightOf(Body.Rows, Start, End);

        /// <summary>
        ///     Gets the number of rows of the stretch.
        /// </summary>
        public int Count => End - Start;
    }

    /// <summary>
    ///     The notes of a page while it is filled: the stretches placed, whether a note had to carry over (which closes the
    ///     strip for the notes of later rows), what carries to the next page, and the height of the strip.
    /// </summary>
    /// <param name="Pieces">The stretches of notes on the page, in reading order.</param>
    /// <param name="Carry">The stretches that go to the next page.</param>
    /// <param name="Height">The height of the strip in points, including the rule; 0 when there are no notes.</param>
    private sealed record NotePlan(IReadOnlyList<NotePiece> Pieces, IReadOnlyList<NotePiece> Carry, double Height)
    {
        /// <summary>
        ///     Gets a value indicating whether the strip is closed: something carries over, so a note of a later row of the
        ///     page would stand before it, out of reading order.
        /// </summary>
        public bool Closed => Carry.Count > 0;
    }

    /// <summary>
    ///     One page as the page split decides it: its rows and its notes.
    /// </summary>
    /// <param name="Rows">The entries of the page; the entries of a page that only holds carried notes are one empty row.</param>
    /// <param name="Notes">The stretches of notes on the page.</param>
    private sealed record PageSplit(List<Entry> Rows, IReadOnlyList<NotePiece> Notes);

    /// <summary>
    ///     Gets the height of the rule with the space around it.
    /// </summary>
    private static double RuleHeight(FootnoteStyle style) => style.Rule.SpaceBefore + style.Rule.Width + style.Rule.SpaceAfter;

    /// <summary>
    ///     Computes the height of the strip of notes: the rule, the stretches, and the gap between two of them.
    /// </summary>
    /// <param name="pieces">The stretches.</param>
    /// <param name="style">The footnote style.</param>
    /// <returns>The height in points; 0 for no stretch.</returns>
    private static double NotesHeight(IReadOnlyList<NotePiece> pieces, FootnoteStyle style) =>
        pieces.Count == 0 ? 0 : RuleHeight(style) + pieces.Sum(piece => piece.Height) + (style.Gap * (pieces.Count - 1));

    /// <summary>
    ///     Computes the notes of the first row of a page together with the notes that carried over from the page before.
    /// </summary>
    /// <remarks>
    ///     The first row of a page is always placed, so its notes cannot wait: they are placed as far as they fit and the rest
    ///     carries over, in reading order after the notes that carried over to this page.
    /// </remarks>
    /// <param name="carriedIn">The stretches that carried over from the page before.</param>
    /// <param name="row">The first row of the page.</param>
    /// <param name="room">The most that the strip may take: the room under the row, held to the cap.</param>
    /// <param name="style">The footnote style.</param>
    /// <param name="typography">The orphan and widow settings.</param>
    /// <param name="forceOne">Whether one line is placed even when it does not fit (a page that holds nothing else).</param>
    /// <returns>The plan of the page.</returns>
    private static NotePlan StartNotes(
        IReadOnlyList<NotePiece> carriedIn,
        FlowRow row,
        double room,
        FootnoteStyle style,
        Typography typography,
        bool forceOne)
    {
        var queue = new List<NotePiece>(carriedIn);
        queue.AddRange(FootnoteBody.Of(row).Select(note => new NotePiece(note, 0, note.Rows.Count)));
        if (queue.Count == 0)
        {
            return new NotePlan([], [], 0);
        }

        var placed = new List<NotePiece>();
        for (var q = 0; q < queue.Count; q++)
        {
            var piece = queue[q];
            if (NotesHeight([.. placed, piece], style) <= room + Tolerance)
            {
                placed.Add(piece);
                continue;
            }

            // The note does not fit: put as many lines as fit and the rules allow, and carry the rest with every later note
            var carry = new List<NotePiece>();
            var lines = SplitPoint(placed, piece, room, style, typography, forceOne && placed.Count == 0);
            if (lines > 0)
            {
                placed.Add(piece with { End = piece.Start + lines });
            }

            if (piece.Start + lines < piece.End)
            {
                carry.Add(piece with { Start = piece.Start + lines });
            }

            carry.AddRange(queue.Skip(q + 1));
            return new NotePlan(placed, carry, NotesHeight(placed, style));
        }

        return new NotePlan(placed, [], NotesHeight(placed, style));
    }

    /// <summary>
    ///     Finds how many lines of a note go on the page: as many as fit, as long as the page keeps the orphan lines and the
    ///     next page gets the widow lines.
    /// </summary>
    /// <param name="placed">The stretches that already stand on the page.</param>
    /// <param name="piece">The stretch that does not fit whole.</param>
    /// <param name="room">The most that the strip may take.</param>
    /// <param name="style">The footnote style.</param>
    /// <param name="typography">The orphan and widow settings.</param>
    /// <param name="forceOne">Whether one line goes on the page even when the rules or the room say no.</param>
    /// <returns>The number of rows of the stretch that stay on this page; 0 for none.</returns>
    private static int SplitPoint(
        IReadOnlyList<NotePiece> placed,
        NotePiece piece,
        double room,
        FootnoteStyle style,
        Typography typography,
        bool forceOne)
    {
        // The label and the first lines of a note stay together; the lines that carried over need not
        var keep = piece.Start == 0 ? typography.Orphans : 1;
        for (var lines = piece.Count - 1; lines >= keep; lines--)
        {
            if (piece.Count - lines >= typography.Widows
                && NotesHeight([.. placed, piece with { End = piece.Start + lines }], style) <= room + Tolerance)
            {
                return lines;
            }
        }

        // A page that holds nothing but this note must make progress: it takes the first line, or the whole note when it
        // is a single line
        return forceOne ? Math.Min(1, piece.Count) : 0;
    }

    /// <summary>
    ///     Adds the notes of a row to the plan of the page, when the row fits with them.
    /// </summary>
    /// <param name="plan">The plan so far.</param>
    /// <param name="row">The row that is about to be placed (not the first of the page).</param>
    /// <param name="usedAfter">The height of the rows of the page with this row.</param>
    /// <param name="available">The height of the content area.</param>
    /// <param name="cap">The most that the strip may take.</param>
    /// <param name="style">The footnote style.</param>
    /// <returns>The plan with the notes of the row, or <see langword="null"/> when the row does not fit with them.</returns>
    private static NotePlan? AddNotes(NotePlan plan, FlowRow row, double usedAfter, double available, double cap, FootnoteStyle style)
    {
        var notes = FootnoteBody.Of(row);
        if (notes.Count == 0)
        {
            return usedAfter + plan.Height <= available + Tolerance ? plan : null;
        }

        // A note that carries over closes the strip: a later note would stand before it, out of reading order
        if (plan.Closed)
        {
            return null;
        }

        var pieces = new List<NotePiece>(plan.Pieces);
        pieces.AddRange(notes.Select(note => new NotePiece(note, 0, note.Rows.Count)));
        var height = NotesHeight(pieces, style);
        return height <= cap + Tolerance && usedAfter + height <= available + Tolerance
            ? plan with { Pieces = pieces, Height = height }
            : null;
    }

    /// <summary>
    ///     Builds the rows of the strip of notes of a page: the rule, then the stretches one after the other.
    /// </summary>
    /// <param name="pieces">The stretches of the page.</param>
    /// <param name="width">The width of the content frame.</param>
    /// <param name="style">The footnote style.</param>
    /// <returns>The rows to place; empty when the page has no notes. Their height is <see cref="NotesHeight"/>.</returns>
    private static List<FlowRow> NoteRows(IReadOnlyList<NotePiece> pieces, double width, FootnoteStyle style)
    {
        var rows = new List<FlowRow>();
        if (pieces.Count == 0)
        {
            return rows;
        }

        var rule = style.Rule;
        List<IRowItem> items = [];
        if (rule.Width > 0)
        {
            items.Add(new RowBox(0, rule.SpaceBefore, Math.Min(rule.Length.ToPoints(width), width), rule.Width, rule.Color));
        }

        rows.Add(new FlowRow(0, RuleHeight(style), items, false, 0, 1));
        for (var p = 0; p < pieces.Count; p++)
        {
            var piece = pieces[p];
            for (var i = piece.Start; i < piece.End; i++)
            {
                // The space between two notes is the gap of the theme; the first row of a stretch takes no other space above
                var row = piece.Body.Rows[i];
                var gap = p == 0 ? 0 : style.Gap;
                rows.Add(i == piece.Start ? row with { GapBefore = gap, TopSpace = 0 } : row);
            }
        }

        return rows;
    }
}
