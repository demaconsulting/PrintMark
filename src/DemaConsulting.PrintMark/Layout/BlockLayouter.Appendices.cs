using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The section number of a heading as the layout wrote it: what a reference to the heading shows and what the heading
///     itself prints.
/// </summary>
/// <remarks>
///     This is the one place that numbers of headings, appendices included, are read from: the table of contents, the
///     bookmarks and the lists take the <see cref="Text"/> through the navigation mark of the heading, and a registry of
///     cross-reference labels takes <see cref="Plain"/> and <see cref="IsAppendix"/> from <see cref="BlockLayouter.NumberedHeadings"/>.
/// </remarks>
/// <param name="Text">The number as the heading prints it, with the suffix of its level (<c>heading-numbers.suffix</c>): <c>2.1</c>, <c>1.</c>, or <c>Appendix A</c> on a level-1 appendix heading and <c>A.1</c> below it.</param>
/// <param name="Plain">The number without the appendix prefix and the suffix: <c>2.1</c>, <c>A</c>, <c>A.1</c>. A reference such as "Appendix A" puts its own prefix before this.</param>
/// <param name="IsAppendix">Whether the heading is an appendix or part of one.</param>
internal sealed record HeadingNumber(string Text, string Plain, bool IsAppendix);

/// <summary>
///     A numbered heading in the order of the document.
/// </summary>
/// <param name="Anchor">The anchor of the heading (its custom identifier such as <c>sec:limits</c>, else its slug), or <see langword="null"/> for a heading that has none.</param>
/// <param name="Destination">The name of the destination of the heading in the PDF file.</param>
/// <param name="Number">The number of the heading.</param>
/// <param name="Depth">The depth of the heading in the outline, 1 for the outermost.</param>
/// <param name="SourceName">The name of the source the heading came from.</param>
/// <param name="Line">The line of the heading in its source.</param>
internal sealed record NumberedHeading(string? Anchor, string Destination, HeadingNumber Number, int Depth, string SourceName, int Line);

/// <summary>
///     The part of the block layouter that numbers appendices: the headings of an appendix part, or of the part that follows
///     a heading with the class <c>appendix</c>, are lettered A, B, C with sub-levels A.1 and A.1.1.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The counters of the appendices by heading depth: the first counts the appendices, so the letters continue from
    ///     part to part.
    /// </summary>
    private readonly int[] _appendixCounters = new int[6];

    /// <summary>
    ///     Whether the headings that are laid out now are appendices.
    /// </summary>
    private bool _appendixMode;

    /// <summary>
    ///     Whether the ignored appendix marker of the part being laid out was reported.
    /// </summary>
    private bool _appendixIgnoredReported;

    /// <summary>
    ///     The numbered headings so far, in document order.
    /// </summary>
    private readonly List<NumberedHeading> _numberedHeadings = [];

    /// <summary>
    ///     Gets the headings that have a number so far, in document order, with the number each one printed. A heading that
    ///     has no number (numbering off, or a part that is not numbered) is not listed.
    /// </summary>
    public IReadOnlyList<NumberedHeading> NumberedHeadings => _numberedHeadings;

    /// <summary>
    ///     Forgets the appendix numbering and the headings listed so far.
    /// </summary>
    private void ResetAppendices()
    {
        Array.Clear(_appendixCounters);
        _appendixMode = false;
        _appendixIgnoredReported = false;
        _numberedHeadings.Clear();
    }

    /// <summary>
    ///     Begins a part: whether it is an appendix part.
    /// </summary>
    /// <param name="appendix">Whether the whole part is appendices (<c>appendix: true</c>).</param>
    /// <param name="source">The name of the first source of the part, which a diagnostic names.</param>
    private void BeginAppendices(bool appendix, string? source)
    {
        _appendixMode = appendix;
        _appendixIgnoredReported = false;
        if (appendix)
        {
            ReportAppendixIgnored(source, null);
        }
    }

    /// <summary>
    ///     Reports once for the part that an appendix marker has no effect, when headings are not numbered.
    /// </summary>
    /// <param name="source">The source, or <see langword="null"/>.</param>
    /// <param name="line">The line, or <see langword="null"/>.</param>
    private void ReportAppendixIgnored(string? source, int? line)
    {
        if (_appendixIgnoredReported || (_theme.NumberHeadings && _numbered))
        {
            return;
        }

        _appendixIgnoredReported = true;
        _diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.AppendixMarkerIgnored,
            "The appendix marker has no effect because the headings of the part are not numbered (heading numbers are off or the part has 'numbered: false').",
            source,
            line));
    }

    /// <summary>
    ///     Computes the number of a heading of an appendix and advances the appendix counters.
    /// </summary>
    /// <remarks>
    ///     The first counter is the letter: a level-1 heading starts the next appendix and shows the prefix of the theme
    ///     before it ("Appendix A"); the sub-levels follow the format of the heading numbers with the letter in place of the
    ///     first counter ("A.1", "A.1.1"). The letters continue across the parts of the document (A, B, C, ..., Z, AA).
    /// </remarks>
    /// <param name="depth">The depth of the heading in the outline.</param>
    /// <returns>The number, or <see langword="null"/> when the depth is not numbered.</returns>
    private HeadingNumber? NextAppendixNumber(int depth)
    {
        _appendixCounters[depth - 1]++;
        for (var deeper = depth; deeper < _appendixCounters.Length; deeper++)
        {
            _appendixCounters[deeper] = 0;
        }

        // An appendix part may begin below the top of the outline: its sub-levels belong to the appendix that is open
        if (_appendixCounters[0] == 0)
        {
            _appendixCounters[0] = 1;
        }

        var numbering = _theme.HeadingNumbers with { Enabled = true };
        var appendix = numbering.Appendix;
        var plain = numbering.FormatNumber(_appendixCounters, depth, appendix.Letter(_appendixCounters[0]));
        if (plain is null)
        {
            return null;
        }

        var suffix = numbering.SuffixFor(depth);
        return new HeadingNumber((depth == 1 ? appendix.Prefix + plain : plain) + suffix, plain, true);
    }

    /// <summary>
    ///     Computes the number of a heading of the body and advances the counters.
    /// </summary>
    /// <param name="depth">The depth of the heading in the outline.</param>
    /// <returns>The number, or <see langword="null"/> when the depth is not numbered.</returns>
    private HeadingNumber? NextBodyNumber(int depth)
    {
        // Count at this depth and restart the counters of all deeper levels
        _counters[depth - 1]++;
        for (var deeper = depth; deeper < _counters.Length; deeper++)
        {
            _counters[deeper] = 0;
        }

        // The theme says how the number looks and how deep numbering goes; counting continues past that depth so the
        // numbers of the deeper headings that are numbered stay right
        var numbering = _theme.HeadingNumbers with { Enabled = true };
        return numbering.FormatNumber(_counters, depth) is { } text ? new HeadingNumber(text + numbering.SuffixFor(depth), text, false) : null;
    }

    /// <summary>
    ///     Records a heading that was numbered, so that references can find its number.
    /// </summary>
    /// <param name="heading">The heading.</param>
    /// <param name="destination">The destination of the heading.</param>
    /// <param name="number">The number of the heading.</param>
    /// <param name="depth">The depth of the heading in the outline.</param>
    private void RecordNumberedHeading(Heading heading, string destination, HeadingNumber number, int depth) =>
        _numberedHeadings.Add(new NumberedHeading(heading.Anchor, destination, number, depth, heading.SourceName, heading.Line));
}
