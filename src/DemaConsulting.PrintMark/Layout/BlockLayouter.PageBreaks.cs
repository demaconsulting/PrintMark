namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Page breaks of the block layouter: a break written in the text marks the row that must start a page.
/// </summary>
/// <remarks>
///     A page break takes no room and has no element of its own: it is the flag <see cref="FlowRow.StartsPage"/> on the row
///     that follows it, which the paginator already honors. A break is therefore never a blank page, two breaks in a row are
///     one, and a break with nothing after it in the part ends the part as it was ending.
/// </remarks>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The indexes in the rows of the part of the rows that must start a page, in order, without repeats.
    /// </summary>
    private readonly List<int> _pageBreaks = [];

    /// <summary>
    ///     Records a page break: the next row that is laid out starts a page.
    /// </summary>
    private void LayoutPageBreak()
    {
        if (_pageBreaks.Count == 0 || _pageBreaks[^1] != _rows.Count)
        {
            _pageBreaks.Add(_rows.Count);
        }
    }

    /// <summary>
    ///     Marks the rows after the recorded page breaks as the start of a page, and forgets the breaks.
    /// </summary>
    /// <remarks>
    ///     A break at the end of the part has no row after it and is dropped, so that it makes no blank page.
    /// </remarks>
    private void ApplyPageBreaks()
    {
        foreach (var index in _pageBreaks.Where(index => index < _rows.Count))
        {
            _rows[index] = _rows[index] with { StartsPage = true };
        }

        _pageBreaks.Clear();
    }
}
