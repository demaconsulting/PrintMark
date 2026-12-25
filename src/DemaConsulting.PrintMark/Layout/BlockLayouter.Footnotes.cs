using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Footnote layout of the block layouter: numbers the references, lays each note out once at the full width of the
///     content, and puts the note on the style of its reference, so that the paginator can place it at the bottom of the
///     page that holds the reference.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The number of the last footnote; the next reference takes this plus one. It restarts with every part when the
    ///     theme numbers the notes by part.
    /// </summary>
    private int _noteNumber;

    /// <summary>
    ///     The number of destination pairs (<c>pm:fn-n</c> and <c>pm:fnref-n</c>) named so far, which keeps the names unique
    ///     in the document whatever the numbering restarts do.
    /// </summary>
    private int _noteDestinations;

    /// <summary>
    ///     The width of the content frame of the part being laid out, which every note of the part is laid out at.
    /// </summary>
    private double _noteWidth;

    /// <summary>
    ///     Whether the content of a note is being laid out (a note inside a note is not laid out).
    /// </summary>
    private bool _inNote;

    /// <summary>
    ///     The theme that the cached theme of the notes was made from.
    /// </summary>
    private Theme? _noteThemeSource;

    /// <summary>
    ///     The theme that note content is laid out with: the theme with the text of the notes as its body.
    /// </summary>
    private Theme? _noteTheme;

    /// <summary>
    ///     Forgets the numbers and destinations of the notes.
    /// </summary>
    private void ResetNotes()
    {
        _noteNumber = 0;
        _noteDestinations = 0;
        _noteWidth = 0;
        _inNote = false;
        _noteThemeSource = null;
        _noteTheme = null;
    }

    /// <summary>
    ///     Prepares for the notes of a part: the width they are laid out at, and the numbers when the theme restarts them.
    /// </summary>
    /// <param name="contentWidth">The width of the content frame of the part in points.</param>
    private void BeginNotes(double contentWidth)
    {
        _noteWidth = contentWidth;
        if (_theme.Markdown.Footnotes.Numbering == FootnoteNumbering.Part)
        {
            _noteNumber = 0;
        }
    }

    /// <summary>
    ///     Adds the reference to a footnote to the items of a line and lays the note out.
    /// </summary>
    /// <remarks>
    ///     The reference is a number in a smaller size, raised above the baseline, that links to the note. In the structure
    ///     it is a <c>Reference</c> element with a <c>Link</c> inside, in the element of the block that holds the text.
    /// </remarks>
    /// <param name="note">The footnote.</param>
    /// <param name="style">The style of the text around the reference.</param>
    /// <param name="parent">The structure element of the block that holds the reference.</param>
    /// <param name="block">The block that holds the reference, for diagnostics.</param>
    /// <param name="items">The list that receives the item of the number.</param>
    private void AddFootnoteReference(FootnoteRef note, RunStyle style, StructureNode parent, Block block, List<IInlineItem> items)
    {
        // A note inside a note has no place: the parser reports it and does not produce one, so a model that has one anyway
        // loses the reference and keeps the text of the outer note intact
        if (_inNote)
        {
            return;
        }

        var look = _theme.Markdown.Footnotes;
        var number = ++_noteNumber;
        var id = ++_noteDestinations;
        var destination = "pm:fn-" + id.ToString(CultureInfo.InvariantCulture);
        var referenceDestination = "pm:fnref-" + id.ToString(CultureInfo.InvariantCulture);
        var body = LayoutNote(note, number, destination, referenceDestination);

        var reference = look.Reference;
        StructureNode? link = null;
        if (reference.Link)
        {
            var holder = new StructureNode(StructureKind.Reference, parent);
            link = new StructureNode(StructureKind.Link, holder, dest: destination);
        }

        var face = reference.Bold ? _fonts.Resolve(style.Face.Family, FontWeight.Strong(style.Face.Weight), style.Face.Italic) : style.Face;
        var run = style with
        {
            Face = face,
            Size = style.Size * reference.Scale,
            Rise = style.Rise + (style.Size * reference.Rise),
            Color = reference.Color ?? (reference.Link ? _theme.Link.Color : style.Color),
            Underline = false,
            Strikethrough = false,
            Link = link,
            Note = body
        };
        items.Add(new TextItem(MakeShowable(face, number.ToString(CultureInfo.InvariantCulture), block.SourceName, block.Line), run));
    }

    /// <summary>
    ///     Lays a note out at the full width of the content, with its label in front of the first row.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The note is laid out where its reference is, so that the numbers and the structure follow the reading order,
    ///         but its rows are not part of the flow of the part: they are taken out of the rows produced so far and
    ///         handed to the paginator on the reference.
    ///     </para>
    ///     <para>
    ///         The structure of a note is <c>Note</c> with a <c>Lbl</c> that holds a link back to the reference, followed
    ///         by the paragraphs, lists, and code of the note. The first row carries the destination that the reference
    ///         goes to, and no space above it (the paginator adds the space between notes).
    ///     </para>
    /// </remarks>
    /// <param name="note">The footnote.</param>
    /// <param name="number">The number of the note.</param>
    /// <param name="destination">The name of the destination at the note.</param>
    /// <param name="referenceDestination">The name of the destination at the reference, which the label links to.</param>
    /// <returns>The note laid out.</returns>
    private FootnoteBody LayoutNote(FootnoteRef note, int number, string destination, string referenceDestination)
    {
        var look = _theme.Markdown.Footnotes;
        var outer = _theme;
        var pending = _pending;
        var start = _rows.Count;
        var noteNode = new StructureNode(StructureKind.Note, null, id: destination.Replace(':', '-'));
        var labelNode = new StructureNode(StructureKind.Label, noteNode);
        var backLink = new StructureNode(StructureKind.Link, labelNode, dest: referenceDestination);

        _theme = NoteTheme();
        _inNote = true;
        RunStyle labelRun;
        string labelText;
        double labelWidth;
        try
        {
            var text = _theme.Body.Text;
            var plain = CreateRunStyle(text, null);
            var color = look.Reference.Color ?? (look.Reference.Link ? _theme.Link.Color : text.Color);
            labelRun = plain with
            {
                Size = text.Size * look.Label.Scale,
                Rise = text.Size * look.Label.Rise,
                Color = color,
                Link = backLink
            };
            labelText = MakeShowable(
                labelRun.Face,
                look.Label.Format.Replace("{n}", number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal),
                null,
                null);
            labelWidth = labelRun.Measure(labelText);

            // The label hangs at the left edge of the notes and the content of the note stands after it
            var frame = new Frame(look.Indent, Math.Max(_noteWidth - look.Indent, MinimumWidth), false, null, 0);
            var inner = Indent(frame, labelWidth + look.Label.Gap, false, null, 0, out _);
            _pending = 0;
            LayoutBlocks(note.Blocks, inner, noteNode);
        }
        finally
        {
            _inNote = false;
            _theme = outer;
            _pending = pending;
        }

        // The rows of the note leave the flow of the part
        var rows = _rows.GetRange(start, _rows.Count - start);
        _rows.RemoveRange(start, _rows.Count - start);
        if (rows.Count == 0)
        {
            var empty = (look.Text ?? outer.GetFootnoteText()).LineHeight * labelRun.Size;
            rows.Add(new FlowRow(0, empty, [], false, 0, 1));
        }

        // Put the label before the first line of the note, on its baseline
        var first = rows[0];
        var firstText = first.Items.OfType<RowText>().FirstOrDefault();
        var top = firstText?.Top ?? 0;
        var height = firstText?.Height ?? first.Height;
        var baseline = firstText?.Baseline ?? labelRun.Face.BaselineOffset(labelRun.Size, height);
        var line = new TextLine([new LineSegment(labelText, labelRun, labelWidth)], labelWidth, 0);
        var labelItem = new RowText(look.Indent, top, height, baseline, line, labelNode);
        rows[0] = first with
        {
            GapBefore = 0,
            TopSpace = 0,
            Mark = null,
            Nav = null,
            StartsPage = false,
            StartSide = null,
            Anchors = [destination],
            Items = [labelItem, .. first.Items]
        };

        return new FootnoteBody(number, destination, referenceDestination, rows);
    }

    /// <summary>
    ///     Gets the theme that the content of a note is laid out with: the theme of the part with the text of the notes as
    ///     its body style, so that paragraphs, lists, and code in a note follow the size of the notes.
    /// </summary>
    /// <returns>The theme; the same object while the theme of the part stays the same.</returns>
    private Theme NoteTheme()
    {
        if (_noteTheme is not null && ReferenceEquals(_noteThemeSource, _theme))
        {
            return _noteTheme;
        }

        var look = _theme.Markdown.Footnotes;
        _noteThemeSource = _theme;
        _noteTheme = _theme with { Body = new BlockStyle(_theme.GetFootnoteText(), 0, look.Gap, TextAlignment.Left, KeepWithNext: false) };
        return _noteTheme;
    }
}
