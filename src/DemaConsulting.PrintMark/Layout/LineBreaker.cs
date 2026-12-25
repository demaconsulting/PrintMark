using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     How one stretch of text looks: its font face and size, color, decorations, and the link it belongs to.
/// </summary>
/// <remarks>
///     Two runs with equal styles are drawn identically, so the line breaker merges neighbors with equal styles into
///     one segment. Equality is by value, except that faces and link elements compare by reference (one object per
///     face and per link), which is what makes two runs of the same link equal.
/// </remarks>
/// <param name="Face">The font face.</param>
/// <param name="Size">Font size in points.</param>
/// <param name="Color">Text color.</param>
/// <param name="Underline">Whether the text is underlined.</param>
/// <param name="Strikethrough">Whether the text is struck through.</param>
/// <param name="Background">Color of a panel behind the text, or <see langword="null"/> for none.</param>
/// <param name="Link">The link element the text belongs to, or <see langword="null"/>.</param>
/// <param name="Transform">
///     How the letters of the text are changed (<c>text-transform</c>); layout applies it to the text before it is made
///     showable and measured, so the style only carries the choice to the places that add text.
/// </param>
/// <param name="LetterSpacing">
///     Extra space in points added after every character of the text (<c>letter-spacing</c>); 0 for none. The widths
///     the line breaker measures include it (see <see cref="Measure"/>), and the renderer draws the run with the same
///     value, so a drawn run is as wide as it was measured.
/// </param>
/// <param name="SmallCaps">
///     Whether the lower case letters of the text are drawn as smaller capitals (<c>font-variant: small-caps</c>). The
///     line breaker splits such text with <see cref="Layout.SmallCaps.Split"/> into pieces whose styles no longer carry
///     the flag, so <see cref="Measure"/> always measures the raw text of one piece, and the segments that reach the
///     renderer never carry the flag.
/// </param>
/// <param name="SmallCapsSize">The size of the small capitals as a multiple of <see cref="Size"/>; only used when <paramref name="SmallCaps"/> is set.</param>
/// <param name="Rise">
///     How far in points the text is raised above the baseline (negative to lower it): superscripts and subscripts. The
///     rise takes part in the equality, so a raised run never merges with a plain one, and it moves the drawing only, not
///     the width, so measuring ignores it.
/// </param>
/// <param name="Note">
///     The footnote that the text is the reference of, or <see langword="null"/>; the paginator finds the notes of a line
///     through it, so the note stands at the bottom of the page that holds the line. Compared by reference.
/// </param>
/// <param name="BreakTokens">
///     Whether a token (a word without spaces) that is wider than a line may break inside. It descends a strict ladder and
///     only as far as it needs: first at the natural points of a long token (after <c>_ . / \ - :</c> and at camelCase
///     boundaries, but never between a hyphen and a digit), then, for a stretch that is still too wide, at the hyphens of
///     a long token before a digit and at every natural point of a short token (<see cref="LineBreaker.ShortTokenLength"/>
///     characters or fewer, such as <c>REQ-001</c> or <c>SYS_REQ-001</c>, which stays whole at every separator until it
///     does not fit), and last between any two characters. No hyphen is drawn and text extraction keeps the original word
///     (see <see cref="TokenFragment"/>). A token that fits a line is never broken (it moves whole to the next line). When
///     the flag is not set the two middle rungs do not exist: a token breaks between characters when it is wider than a
///     line, and a hyphen inside a token longer than <see cref="LineBreaker.ShortTokenLength"/> characters (not before a
///     digit) is still a place to break, the standard UAX #14 wrap after a hyphen that the setting does not switch off; a
///     short token is never broken at a hyphen. Table cells and inline code switch it on.
/// </param>
internal sealed record RunStyle(
    FontFace Face,
    double Size,
    Rgb Color,
    bool Underline,
    bool Strikethrough,
    Rgb? Background,
    StructureNode? Link,
    TextTransform Transform = TextTransform.None,
    double LetterSpacing = 0,
    bool SmallCaps = false,
    double SmallCapsSize = TextStyle.DefaultSmallCapsSize,
    double Rise = 0,
    FootnoteBody? Note = null,
    bool BreakTokens = false)
{
    /// <summary>
    ///     Measures a text as it is drawn in this style: the width of the text in the face plus the letter spacing of every
    ///     character.
    /// </summary>
    /// <param name="text">The text; every character must be showable by the face. Must not be null.</param>
    /// <returns>The width in points.</returns>
    public double Measure(string text) => TextMeasure.Width(Face, text, Size, LetterSpacing);
}

/// <summary>
///     Measures text with letter spacing: the one place that adds the extra space of every character to a width, so that
///     every measure site agrees with the renderer, which draws the same extra space after every character.
/// </summary>
internal static class TextMeasure
{
    /// <summary>
    ///     Measures a text drawn with a face, a size, and letter spacing.
    /// </summary>
    /// <param name="face">The face. Must not be null.</param>
    /// <param name="text">The text. Must not be null.</param>
    /// <param name="size">The font size in points.</param>
    /// <param name="letterSpacing">The extra space after every character in points; 0 for none.</param>
    /// <returns>The width of the text in the face, plus the letter spacing of each of its characters.</returns>
    public static double Width(FontFace face, string text, double size, double letterSpacing)
    {
        var width = face.Measure(text, size);
        return letterSpacing == 0 ? width : width + (letterSpacing * CountCharacters(text));
    }

    /// <summary>
    ///     Counts the characters (Unicode scalar values) of a text, which is the number of glyphs that the renderer draws
    ///     and so the number of times that the letter spacing is added.
    /// </summary>
    /// <param name="text">The text. Must not be null.</param>
    /// <returns>The number of characters.</returns>
    public static int CountCharacters(string text)
    {
        var count = 0;
        foreach (var _ in text.EnumerateRunes())
        {
            count++;
        }

        return count;
    }
}

/// <summary>
///     An element of the flat input of the line breaker: either text in a style or a forced line break.
/// </summary>
internal interface IInlineItem;

/// <summary>
///     Text in one style, as it appears in the document (including any white space).
/// </summary>
/// <param name="Text">The text; every character must be showable by the face of <paramref name="Style"/>.</param>
/// <param name="Style">How the text looks.</param>
internal sealed record TextItem(string Text, RunStyle Style) : IInlineItem;

/// <summary>
///     A line break that the author asked for; it always ends the current line.
/// </summary>
internal sealed record ForcedBreak : IInlineItem;

/// <summary>
///     A picture that stands in the text like a word: it is measured by its width, never split, and drawn on the line with
///     its bottom edge on the baseline.
/// </summary>
/// <param name="Width">The width the picture is drawn at, in points.</param>
/// <param name="Picture">The picture to draw.</param>
/// <param name="Style">The style of the text around the picture, which decides how the picture is merged with its neighbors.</param>
internal sealed record InlineImageItem(double Width, InlinePicture Picture, RunStyle Style) : IInlineItem;

/// <summary>
///     The picture of an inline image as it reaches a line.
/// </summary>
/// <param name="Height">The height the picture is drawn at above the baseline of the line, in points; for an inline image all of its height, because its bottom edge is on the baseline.</param>
/// <param name="Image">The image, or <see langword="null"/> for a picture that is a <paramref name="Drawing"/>.</param>
/// <param name="Drawing">The picture as paths and text, or <see langword="null"/> for a picture that is an <paramref name="Image"/>.</param>
/// <param name="Node">The figure element (or the formula element of an equation), or <see langword="null"/> for a decorative picture (an artifact).</param>
/// <param name="Descent">The height of the picture below the baseline of the line, in points; 0 for an inline image, more than 0 for an equation that hangs under the baseline (a fraction, a subscript).</param>
internal sealed record InlinePicture(double Height, DemaConsulting.PdfKit.PdfImage? Image, VectorDrawing? Drawing, StructureNode? Node, double Descent = 0);

/// <summary>
///     A stretch of text of one style on a line, or an inline picture.
/// </summary>
/// <param name="Text">The text of the segment; empty for a picture.</param>
/// <param name="Style">How the text looks.</param>
/// <param name="Width">The natural width of the text or picture in points, before any justification.</param>
/// <param name="Fragment">
///     The word that the text is a piece of when a line broke a long word inside, or <see langword="null"/> for text that
///     is whole.
/// </param>
/// <param name="WordContinues">
///     Whether the word that the text ends goes on in the next line (the line broke at a hyphen or a zero-width space inside
///     a word of text that breaks tokens), so that the renderer adds no line-end space.
/// </param>
/// <param name="Picture">The picture of a segment that is an inline image; <see langword="null"/> for text.</param>
internal sealed record LineSegment(string Text, RunStyle Style, double Width, TokenFragment? Fragment = null, bool WordContinues = false, InlinePicture? Picture = null);

/// <summary>
///     Says that a segment is a piece of a long word that the line breaker broke inside, so that the renderer can keep the
///     word whole for text extraction and copy-paste.
/// </summary>
/// <remarks>
///     The renderer writes the whole word as the replacement text (<c>/ActualText</c>) of the piece that starts the word
///     and an empty replacement text for the later pieces, and adds no line-end space after a piece that is not the last.
/// </remarks>
/// <param name="Whole">The whole word, as it is written in the document.</param>
/// <param name="IsFirst">Whether the segment starts the word.</param>
/// <param name="IsLast">Whether the segment ends the word.</param>
internal sealed record TokenFragment(string Whole, bool IsFirst, bool IsLast);

/// <summary>
///     One line of text produced by the line breaker.
/// </summary>
/// <param name="Segments">The segments from left to right; empty for a blank line.</param>
/// <param name="Width">The natural width of the line in points (the sum of the segment widths).</param>
/// <param name="ExtraSpace">Points that justification adds to every space character of the line; 0 when not justified.</param>
internal sealed record TextLine(IReadOnlyList<LineSegment> Segments, double Width, double ExtraSpace)
{
    /// <summary>
    ///     Gets the text of the line: the text of all segments joined.
    /// </summary>
    public string Text => string.Concat(Segments.Select(segment => segment.Text));

    /// <summary>
    ///     Gets the number of space characters in the line.
    /// </summary>
    public int SpaceCount => Segments.Sum(segment => segment.Text.Count(c => c == ' '));

    /// <summary>
    ///     Gets the width of the line after justification: the natural width plus the extra space of every space.
    /// </summary>
    public double JustifiedWidth => Width + (ExtraSpace * SpaceCount);
}

/// <summary>
///     Breaks inline content into lines that fit a given width.
/// </summary>
/// <remarks>
///     <para>
///         The breaker exists so that every kind of text block (paragraphs, headings, list items, code) wraps by the same
///         rules and so that the rules can be verified without any page or document around them. It is a greedy
///         algorithm: each line takes as many words as fit, which is predictable and easy to verify; it does not
///         hyphenate words, it only breaks at spaces and after hyphens and dashes inside words.
///     </para>
///     <para>
///         The input is flat text items in styles plus forced breaks; the output is lines of merged segments. Widths are
///         measured with the face of each item, so a line never exceeds the width by more than rounding, except that a
///         single character wider than the whole line still gets a line of its own so that layout always progresses.
///     </para>
///     <para>
///         All members are pure functions of their arguments and safe for concurrent use.
///     </para>
/// </remarks>
internal static class LineBreaker
{
    /// <summary>
    ///     Tolerance in points when comparing a measured width with the available width, so that a word that fits
    ///     exactly is not pushed to the next line by floating-point rounding.
    /// </summary>
    private const double Tolerance = 0.001;

    /// <summary>
    ///     The share of its width that an inline picture (an equation) needs at least in a column of a table: the layout scales a
    ///     picture that is wider than its cell down to the cell, so a table is only too narrow for a picture when even this
    ///     share does not fit.
    /// </summary>
    private const double ShrinkablePictureShare = 0.5;

    /// <summary>
    ///     The length in text elements up to which a token (a run of characters between spaces) counts as short: a short
    ///     token such as <c>REQ-001</c> or <c>SYS_REQ-001</c> stays whole at every separator (a hyphen, underscore, dot,
    ///     slash, backslash, colon, or camelCase boundary). For a style that breaks tokens all of those natural points are
    ///     points of the fourth rung of the break ladder (tried only when the table or line does not fit otherwise, before
    ///     any character break); for a style that does not, a short token breaks inside only between characters. The limit
    ///     is a constant of the breaker, not a theme key.
    /// </summary>
    internal const int ShortTokenLength = 20;

    /// <summary>
    ///     The longest token, in text elements, that table layout keeps whole while the table has the room (rung 1); a longer
    ///     token needs only its widest stretch between natural points at rung 1.
    /// </summary>
    internal const int WholeTokenLimit = 70;

    /// <summary>
    ///     The zero-width space (U+200B), which marks a place where a line may break and is not drawn. The parser turns the
    ///     HTML tag <c>&lt;wbr&gt;</c> into this character, so the two are one thing.
    /// </summary>
    private const int ZeroWidthSpace = 0x200B;

    /// <summary>
    ///     The soft hyphen (U+00AD, <c>&amp;shy;</c>): an optional hyphen that is not drawn unless a line breaks right after
    ///     it, in which case a hyphen is drawn there, in the style of the text before it.
    /// </summary>
    private const int SoftHyphenCharacter = 0x00AD;

    /// <summary>
    ///     The text of the hyphen that is drawn where a line breaks at a soft hyphen.
    /// </summary>
    private const string HyphenText = "-";

    /// <summary>
    ///     Removes the characters that mark break opportunities (the zero-width space and the soft hyphen) from a text, for
    ///     the places that use text as a name and not as a line: a title, an outline entry, an alternative description.
    /// </summary>
    /// <param name="text">The text. Must not be null.</param>
    /// <returns>The text without the two characters; the same string when it has none.</returns>
    internal static string RemoveBreakHints(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        const char zeroWidth = (char)ZeroWidthSpace;
        const char soft = (char)SoftHyphenCharacter;
        return text.Contains(zeroWidth, StringComparison.Ordinal) || text.Contains(soft, StringComparison.Ordinal)
            ? text.Replace(zeroWidth.ToString(), string.Empty, StringComparison.Ordinal).Replace(soft.ToString(), string.Empty, StringComparison.Ordinal)
            : text;
    }

    /// <summary>
    ///     The rung of the break ladder at which a token breaks at its natural points (after <c>_ . / \ - :</c> and at
    ///     camelCase boundaries): the third, after the spaces (first) and the author's break hints (second).
    /// </summary>
    internal const int NaturalRung = 3;

    /// <summary>
    ///     The rung of the break ladder at which the hyphens of short tokens (and a hyphen before a digit) are break points:
    ///     the fourth, tried only when the natural points do not make a token fit; the fifth is breaking between characters.
    /// </summary>
    internal const int HyphenRung = 4;

    /// <summary>
    ///     The kinds of piece that the input is tokenized into.
    /// </summary>
    private enum PieceKind
    {
        /// <summary>Part of a word: text that is not white space.</summary>
        Word,

        /// <summary>A breaking space between words.</summary>
        Space,

        /// <summary>A forced line break.</summary>
        Forced
    }

    /// <summary>
    ///     A measured piece of the input: a part of a word, one space, or a forced break.
    /// </summary>
    /// <param name="Kind">What the piece is.</param>
    /// <param name="Text">The text of the piece; empty for a forced break.</param>
    /// <param name="Style">The style of the piece; <see langword="null"/> for a forced break.</param>
    /// <param name="Width">The natural width of the piece in points.</param>
    /// <param name="BreakAfter">
    ///     Whether the line may break after this piece; the pieces up to and including one with this flag form an
    ///     unbreakable chunk.
    /// </param>
    /// <param name="SoftBreaks">
    ///     For a word of a style that breaks tokens, the offsets in <paramref name="Text"/> (UTF-16 units, each between 1
    ///     and the length minus 1) where a line may break when the word is wider than a line; <see langword="null"/> for none.
    /// </param>
    /// <param name="SoftRung">
    ///     The rung of the break ladder that the <paramref name="SoftBreaks"/> of the piece belong to: <see cref="NaturalRung"/>
    ///     for a token longer than <see cref="ShortTokenLength"/> characters, <see cref="HyphenRung"/> for a short token, which
    ///     stays whole at the third rung and breaks at every natural point only when it still does not fit.
    /// </param>
    /// <param name="Fragment">The word that the piece is a piece of after a line broke it inside, or <see langword="null"/>.</param>
    /// <param name="WordContinues">
    ///     Whether the word goes on in the next piece (the piece ends at a hyphen or a zero-width space inside a word of text
    ///     that breaks tokens), so that a line ending here adds no space to the extracted text.
    /// </param>
    /// <param name="Picture">The picture of a piece that is an inline image; <see langword="null"/> for text.</param>
    /// <param name="HyphenBreak">
    ///     Whether the piece ends at a hyphen-minus or hyphen inside a token (the place where a line used to break); the
    ///     flag stays when the break is taken away from a token that is short or of a style that breaks tokens, because the
    ///     place is still a place where a token that is wider than a line may break.
    /// </param>
    /// <param name="HyphenTier">
    ///     The rung of the break ladder that the hyphen at the end of the piece belongs to, for a token of a style that
    ///     breaks tokens: <see cref="NaturalRung"/> for a hyphen of a long token (a natural point), <see cref="HyphenRung"/>
    ///     for a hyphen of a short token and for a hyphen before a digit (tried only when the natural points are not
    ///     enough), and 0 for a piece that does not end at a hyphen or whose style does not break tokens.
    /// </param>
    /// <param name="Hint">
    ///     Whether the break after the piece is a break hint of the author (a zero-width space, the HTML tag
    ///     <c>&lt;wbr&gt;</c>, or a soft hyphen): rung 2 of the break ladder. A hint at the end of a token is no hint.
    /// </param>
    /// <param name="SoftHyphen">
    ///     Whether the break after the piece is a soft hyphen: a hyphen is drawn after the piece, in its style, when (and
    ///     only when) a line ends right there.
    /// </param>
    /// <param name="Token">
    ///     The token (the word between spaces) that the piece belongs to, for a token with a break hint or of a style that
    ///     breaks tokens; <see langword="null"/> for other tokens, for pictures, and for a piece of another kind.
    /// </param>
    /// <param name="TokenOffset">The offset in UTF-16 units of the text of the piece in <see cref="TokenInfo.Whole"/>.</param>
    /// <param name="DrawnHyphen">Whether the piece is the hyphen that a line draws at a soft hyphen (it has no place in the token text).</param>
    private sealed record Piece(
        PieceKind Kind,
        string Text,
        RunStyle? Style,
        double Width,
        bool BreakAfter,
        IReadOnlyList<int>? SoftBreaks = null,
        TokenFragment? Fragment = null,
        bool WordContinues = false,
        InlinePicture? Picture = null,
        bool HyphenBreak = false,
        int HyphenTier = 0,
        bool Hint = false,
        bool SoftHyphen = false,
        TokenInfo? Token = null,
        int TokenOffset = 0,
        bool DrawnHyphen = false,
        int SoftRung = NaturalRung)
    {
        /// <summary>
        ///     Gets the offset in the token text after the text of the piece (the hyphen that a line draws has none).
        /// </summary>
        public int TokenTextEnd => TokenOffset + (DrawnHyphen ? 0 : Text.Length);
    }

    /// <summary>
    ///     A token that text extraction must be able to give back whole after a line broke it inside.
    /// </summary>
    /// <param name="Whole">The text of the token without break hints, as the author wrote it.</param>
    private sealed record TokenInfo(string Whole);

    /// <summary>
    ///     Breaks text into lines no wider than a width, optionally justifying them.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         White space of any kind (except non-breaking spaces and the line feed) between words becomes one ordinary
    ///         space; a line feed inside a text item is a forced break; leading and trailing white space of a line is
    ///         dropped. A line may break at a space, after a dash inside a word (a hyphen only inside a token longer than
    ///         <see cref="ShortTokenLength"/> characters of a style that does not break tokens, and not before a digit: a
    ///         short token such as <c>REQ-001</c> is never broken at a hyphen at once), and at a forced break. An inline
    ///         picture is a word of its own width. A word that is wider than a line moves to a line of its own and goes
    ///         down the ladder of <see cref="RunStyle.BreakTokens"/>, so no line is wider than <paramref name="width"/>
    ///         unless one character alone is.
    ///     </para>
    ///     <para>
    ///         When <paramref name="justify"/> is <see langword="true"/>, every line except the last one and the lines
    ///         that end at a forced break gets extra space on its spaces so that it fills the width; a line without
    ///         spaces is left as it is.
    ///     </para>
    /// </remarks>
    /// <param name="items">The text items and forced breaks in order. Must not be null; may be empty.</param>
    /// <param name="width">The available width in points. Should be positive.</param>
    /// <param name="justify"><see langword="true"/> to widen the spaces of full lines so they fill the width.</param>
    /// <returns>The lines in order; empty when the input holds no text and no forced break.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    public static IReadOnlyList<TextLine> Break(IReadOnlyList<IInlineItem> items, double width, bool justify)
    {
        ArgumentNullException.ThrowIfNull(items);

        // Step 1: cut the input into measured pieces (words, spaces, forced breaks) with their break opportunities
        var pieces = Tokenize(items);

        // Step 2: fill lines greedily
        var builder = new LineBuilder(width);
        var index = 0;
        while (index < pieces.Count)
        {
            var piece = pieces[index];
            if (piece.Kind == PieceKind.Forced)
            {
                builder.EndLine(forced: true);
                index++;
            }
            else if (piece.Kind == PieceKind.Space)
            {
                builder.AddSpace(piece);
                index++;
            }
            else
            {
                // Collect the unbreakable chunk: word pieces up to and including the first one a line may break after
                var chunk = new List<Piece>();
                while (index < pieces.Count && pieces[index].Kind == PieceKind.Word)
                {
                    chunk.Add(pieces[index]);
                    index++;
                    if (chunk[^1].BreakAfter)
                    {
                        break;
                    }
                }

                builder.AddChunk(chunk);
            }
        }

        builder.EndLine(forced: false, onlyIfNotEmpty: true);

        // Step 3: a break at the end of the text starts no line after it (the builder never emits one), but the blank
        // lines between consecutive breaks stay; input without any text gives no lines at all
        var lines = builder.Lines;
        if (lines.All(entry => entry.Line.Segments.Count == 0))
        {
            lines.Clear();
        }

        // Step 4: distribute the leftover width over the spaces of the full lines when justifying
        var result = new List<TextLine>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var (line, forced) = lines[i];
            var spaces = line.SpaceCount;
            if (justify && !forced && i < lines.Count - 1 && spaces > 0 && line.Width < width)
            {
                line = line with { ExtraSpace = (width - line.Width) / spaces };
            }

            result.Add(line);
        }

        return result;
    }

    /// <summary>
    ///     Measures the narrowest and the widest width that text can take: the narrowest is the width of the widest
    ///     unbreakable chunk (a word), the widest is the width of the longest line that only the forced breaks end.
    /// </summary>
    /// <remarks>
    ///     Table layout uses the pair to size columns: below the narrowest width a word would have to be broken, above
    ///     the widest width extra space is wasted.
    /// </remarks>
    /// <param name="items">The text items and forced breaks in order. Must not be null.</param>
    /// <returns>The narrowest and the widest width in points; both 0 for input without text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    public static (double Min, double Max) NaturalWidths(IReadOnlyList<IInlineItem> items)
    {
        var ladder = NaturalWidthsLadder(items, capWholeTokens: false);
        return (ladder.Hint, ladder.Max);
    }

    /// <summary>
    ///     The widths that one text can take: the widest width and five narrower widths, one for each rung of the break
    ///     ladder that the text may need, in points.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The ladder is strict: a line breaks at its spaces (rung 1), then at the break hints that the author wrote
    ///         (rung 2), then at the natural points of a long token (rung 3: after <c>_ . / \ - :</c> and at camelCase
    ///         boundaries, never between a hyphen and a digit), then at the hyphens before digits of long tokens and at all
    ///         natural points of short tokens (rung 4), and last between characters (rung 5). A word descends only as far
    ///         as it needs, so the minimum of a column at a rung is the widest stretch that the column's words cannot avoid
    ///         at that rung.
    ///     </para>
    ///     <para>
    ///         Each minimum is never above the one before it. For text of a style that does not break tokens, rungs 3 and 4
    ///         do not exist, so <see cref="Natural"/> and <see cref="Hyphen"/> equal <see cref="Hint"/>, except that a
    ///         picture counts at half its width from rung 3 on (the layout scales a picture down to its column).
    ///     </para>
    /// </remarks>
    /// <param name="Max">The width of the longest line that only forced breaks end.</param>
    /// <param name="Whole">The width of the widest word at rung 1: nothing but a space may break it (a break opportunity that the author or the text gives, such as a dash, still counts as a break).</param>
    /// <param name="Hint">The width of the widest piece between the break opportunities that rungs 1 and 2 give; the break hints of the author are the opportunities of rung 2.</param>
    /// <param name="Natural">The width of the widest stretch that no natural point (rung 3) splits.</param>
    /// <param name="Hyphen">The width of the widest stretch that no natural point and no hyphen of rung 4 splits.</param>
    /// <param name="Glyph">The width of the widest single text element, the floor of rung 5 (a picture counts at the share that it can be scaled down to).</param>
    internal readonly record struct WidthLadder(double Max, double Whole, double Hint, double Natural, double Hyphen, double Glyph);

    /// <summary>
    ///     Measures the widest width that text can take and, for each rung of the break ladder, the narrowest width that the
    ///     text needs at that rung.
    /// </summary>
    /// <remarks>
    ///     Table layout uses the widths to size columns: a column is never narrower than the lowest rung that its words need,
    ///     so the words of a column that holds short IDs stay whole until the table is crowded and the words of a column of
    ///     long test names break at their natural points before anything else breaks.
    /// </remarks>
    /// <param name="items">The text items and forced breaks in order. Must not be null.</param>
    /// <param name="capWholeTokens">Whether a token longer than <see cref="WholeTokenLimit"/> characters counts at its widest stretch between natural points, not at its whole width, for <see cref="WidthLadder.Whole"/>; <see langword="false"/> measures every token whole.</param>
    /// <returns>The widths; all 0 for input without text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    public static WidthLadder NaturalWidthsLadder(IReadOnlyList<IInlineItem> items, bool capWholeTokens = true)
    {
        ArgumentNullException.ThrowIfNull(items);

        var pieces = Tokenize(items);
        double max = 0;
        double whole = 0;
        double hint = 0;
        double natural = 0;
        double hyphen = 0;
        double glyph = 0;
        double line = 0;
        double pendingSpace = 0;
        var lineHasWord = false;
        var index = 0;
        while (index < pieces.Count)
        {
            var piece = pieces[index];
            if (piece.Kind == PieceKind.Forced)
            {
                max = Math.Max(max, line);
                line = 0;
                pendingSpace = 0;
                lineHasWord = false;
                index++;
                continue;
            }

            if (piece.Kind == PieceKind.Space)
            {
                // A space only counts when a word follows on the same line
                pendingSpace = lineHasWord ? piece.Width : 0;
                index++;
                continue;
            }

            // One token: the word pieces up to the next space or forced break
            var end = TokenEnd(pieces, index);
            line += pendingSpace;
            pendingSpace = 0;
            lineHasWord = true;
            double chunk = 0;
            double wholeChunk = 0;
            double naturalStretch = 0;
            double hyphenStretch = 0;
            double tokenWhole = 0;
            double tokenNatural = 0;
            double tokenHyphen = 0;
            for (var i = index; i < end; i++)
            {
                var word = pieces[i];

                // A piece that ends at a soft hyphen needs the width of the hyphen that is drawn when a line ends there
                var tail = HyphenWidth(word);
                line += word.Width;
                chunk += word.Width;
                wholeChunk += word.Width;
                hint = Math.Max(hint, chunk + tail);
                tokenWhole = Math.Max(tokenWhole, wholeChunk);
                glyph = Math.Max(glyph, WidestElement(word, tail));
                AddStretches(word, tail, ref naturalStretch, ref hyphenStretch, ref tokenNatural, ref tokenHyphen);
                if (word.BreakAfter)
                {
                    chunk = 0;
                    naturalStretch = 0;
                    hyphenStretch = 0;

                    // The author's break hints are not breaks at rung 1: only the spaces and the breaks of the text itself are
                    if (!word.Hint)
                    {
                        wholeChunk = 0;
                    }
                }
                else if (word.HyphenTier == NaturalRung)
                {
                    naturalStretch = 0;
                    hyphenStretch = 0;
                }
                else if (word.HyphenTier == HyphenRung)
                {
                    hyphenStretch = 0;
                }
            }

            // A token longer than the limit does not ask the table for its whole width: its widest stretch between natural points
            // is what it needs, so one very long name does not push every other column down the ladder
            var overLimit = capWholeTokens && TokenLength(pieces, index, end) > WholeTokenLimit;
            whole = Math.Max(whole, overLimit ? Math.Min(tokenWhole, tokenNatural) : tokenWhole);
            natural = Math.Max(natural, tokenNatural);
            hyphen = Math.Max(hyphen, tokenHyphen);
            index = end;
        }

        // Each minimum is never above the one before it (a hyphen that a soft hyphen adds can make a piece wider than the
        // whole word, which then is the narrower choice)
        hint = Math.Min(hint, whole);
        natural = Math.Min(natural, hint);
        hyphen = Math.Min(hyphen, natural);
        glyph = Math.Min(glyph, hyphen);
        return new WidthLadder(Math.Max(max, line), whole, hint, natural, hyphen, glyph);
    }

    /// <summary>
    ///     Measures the hyphen that a line draws after a piece that ends at a soft hyphen.
    /// </summary>
    /// <param name="piece">The word piece.</param>
    /// <returns>The width of the hyphen in the style of the piece; 0 for a piece that does not end at a soft hyphen.</returns>
    private static double HyphenWidth(Piece piece) =>
        piece.SoftHyphen && piece.Picture is null ? piece.Style!.Measure(HyphenText) : 0;

    /// <summary>
    ///     Measures the widest single text element of a word piece: the least width that the piece can be cut to.
    /// </summary>
    /// <param name="piece">The word piece.</param>
    /// <param name="tail">The width of the hyphen that is drawn after the last element of the piece, or 0.</param>
    /// <returns>The width in points; a picture counts at the share that it can be scaled down to.</returns>
    private static double WidestElement(Piece piece, double tail)
    {
        if (piece.Picture is not null)
        {
            return piece.Width * ShrinkablePictureShare;
        }

        double widest = 0;
        var elements = StringInfo.GetTextElementEnumerator(piece.Text);
        var width = 0.0;
        while (elements.MoveNext())
        {
            width = piece.Style!.Measure((string)elements.Current);
            widest = Math.Max(widest, width);
        }

        // The last element carries the hyphen of a soft hyphen
        return Math.Max(widest, width + tail);
    }

    /// <summary>
    ///     Finds the end of the token that starts at a word piece: the index after its last word piece.
    /// </summary>
    /// <param name="pieces">The pieces.</param>
    /// <param name="start">The index of the first word piece of the token.</param>
    /// <returns>The index of the first piece after the token (a space, a forced break, or the end).</returns>
    private static int TokenEnd(List<Piece> pieces, int start)
    {
        var end = start;
        while (end < pieces.Count && pieces[end].Kind == PieceKind.Word)
        {
            end++;
        }

        return end;
    }

    /// <summary>
    ///     Counts the text elements of a token (a picture counts as one more than the limit allows for a short token).
    /// </summary>
    /// <param name="pieces">The pieces.</param>
    /// <param name="start">The index of the first word piece of the token.</param>
    /// <param name="end">The index after the last word piece of the token.</param>
    /// <returns>The number of text elements; a token with a picture is never over the whole-token limit.</returns>
    private static int TokenLength(List<Piece> pieces, int start, int end)
    {
        var length = 0;
        for (var i = start; i < end; i++)
        {
            if (pieces[i].Picture is not null)
            {
                return 0;
            }

            length += StringInfo.ParseCombiningCharacters(pieces[i].Text).Length;
        }

        return length;
    }

    /// <summary>
    ///     Determines whether a token is short: at most <see cref="ShortTokenLength"/> text elements, and no picture.
    /// </summary>
    /// <param name="pieces">The pieces.</param>
    /// <param name="start">The index of the first word piece of the token.</param>
    /// <param name="end">The index after the last word piece of the token.</param>
    /// <returns><see langword="true"/> when the token is short.</returns>
    private static bool IsShortToken(List<Piece> pieces, int start, int end)
    {
        var length = 0;
        for (var i = start; i < end; i++)
        {
            if (pieces[i].Picture is not null)
            {
                // A picture counts as a long token: it is not something an ID is made of
                return false;
            }

            length += StringInfo.ParseCombiningCharacters(pieces[i].Text).Length;
            if (length > ShortTokenLength)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Decides, for every hyphen inside a token, which rung of the break ladder it belongs to, and takes the opportunistic
    ///     break away from the hyphens that must not break a line before the ladder says so.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A hyphen of a short token (see <see cref="ShortTokenLength"/>) and a hyphen before a digit (UAX #14: a hyphen
    ///         does not break before a number, so <c>-001</c> is not split) are never a place to break a line at once. For
    ///         a style that breaks tokens, a hyphen of a short token or before a digit is a point of rung 4 (tried only for
    ///         a token that the natural points of rung 3 do not make fit), and the hyphen of a long token is a point of rung
    ///         3. The other natural points of a short token (<c>_ . / \ :</c> and camelCase boundaries, see
    ///         <see cref="Piece.SoftRung"/>) are points of rung 4 too, so a short token stays whole at every separator
    ///         until the table or line does not fit. A style that does not break tokens has no rungs 3 and 4: the hyphen of
    ///         a long token not before a digit stays a place to break (as it always was, the standard UAX #14 wrap after a
    ///         hyphen), every other hyphen does not break.
    ///     </para>
    /// </remarks>
    /// <param name="pieces">The pieces; changed in place.</param>
    private static void DemoteHyphenBreaks(List<Piece> pieces)
    {
        var start = 0;
        while (start < pieces.Count)
        {
            if (pieces[start].Kind != PieceKind.Word)
            {
                start++;
                continue;
            }

            var end = TokenEnd(pieces, start);
            var isShort = IsShortToken(pieces, start, end);

            // A short token stays whole at rung 3 at every separator: its natural points (inside the pieces) are rung 4 too
            if (isShort)
            {
                for (var i = start; i < end; i++)
                {
                    if (pieces[i].SoftBreaks is not null)
                    {
                        pieces[i] = pieces[i] with { SoftRung = HyphenRung };
                    }
                }
            }

            // The break after the last piece of the token is the end of the token, not a hyphen inside it
            for (var i = start; i < end - 1; i++)
            {
                if (!pieces[i].HyphenBreak)
                {
                    continue;
                }

                var breakTokens = pieces[i].Style!.BreakTokens;
                var rung = isShort || StartsWithDigit(pieces[i + 1]) ? HyphenRung : NaturalRung;

                // Only a long token of a style that does not break tokens keeps the old break at a hyphen, and not before a
                // digit; a break that the author asked for as well (a hint after the hyphen) always stays
                var keepsBreak = (!breakTokens && rung == NaturalRung) || pieces[i].Hint;

                // A hyphen that a line may end at in a style that does not break tokens is a break inside a token like the
                // others: the word goes on in the next piece, so that extraction gives the token back with no space there
                pieces[i] = pieces[i] with { BreakAfter = keepsBreak, HyphenTier = breakTokens ? rung : 0, WordContinues = pieces[i].WordContinues || keepsBreak };
            }

            start = end;
        }
    }

    /// <summary>
    ///     Determines whether a word piece starts with a decimal digit.
    /// </summary>
    /// <param name="piece">The piece.</param>
    /// <returns><see langword="true"/> for a piece of text whose first character is a decimal digit (a picture is not).</returns>
    private static bool StartsWithDigit(Piece piece) =>
        piece.Picture is null && piece.Text.Length > 0 && Rune.IsDigit(Rune.GetRuneAt(piece.Text, 0));

    /// <summary>
    ///     Adds a word piece to the two stretches that the natural points and the hyphens of rung 4 split, and keeps the
    ///     widest stretch of each seen.
    /// </summary>
    /// <param name="piece">The word piece.</param>
    /// <param name="tail">The width of the hyphen that is drawn after the piece at a soft hyphen, or 0; it is part of the last stretch of the piece.</param>
    /// <param name="naturalStretch">The width of the open stretch that no natural point splits; updated.</param>
    /// <param name="hyphenStretch">The width of the open stretch that no natural point and no rung 4 hyphen splits; updated.</param>
    /// <param name="widestNatural">The widest natural stretch so far; updated.</param>
    /// <param name="widestHyphen">The widest stretch of the second kind so far; updated.</param>
    private static void AddStretches(Piece piece, double tail, ref double naturalStretch, ref double hyphenStretch, ref double widestNatural, ref double widestHyphen)
    {
        if (piece.SoftBreaks is not { } softs)
        {
            // A picture can be scaled down to fit a column, so it does not need its whole width to avoid breaking a word
            var width = (piece.Picture is null ? piece.Width : piece.Width * ShrinkablePictureShare) + tail;
            naturalStretch += width;
            hyphenStretch += width;
            widestNatural = Math.Max(widestNatural, naturalStretch);
            widestHyphen = Math.Max(widestHyphen, hyphenStretch);
            return;
        }

        var start = 0;
        foreach (var offset in softs)
        {
            var part = piece.Style!.Measure(piece.Text[start..offset]);
            naturalStretch += part;
            hyphenStretch += part;
            widestNatural = Math.Max(widestNatural, naturalStretch);
            widestHyphen = Math.Max(widestHyphen, hyphenStretch);

            // The natural points of a short token are points of rung 4: they split only the stretch of that rung
            if (piece.SoftRung == NaturalRung)
            {
                naturalStretch = 0;
            }

            hyphenStretch = 0;
            start = offset;
        }

        var rest = piece.Style!.Measure(piece.Text[start..]) + tail;
        naturalStretch += rest;
        hyphenStretch += rest;
        widestNatural = Math.Max(widestNatural, naturalStretch);
        widestHyphen = Math.Max(widestHyphen, hyphenStretch);
    }

    /// <summary>
    ///     Wraps one line of preformatted text (code) at a width, keeping every character, including spaces.
    /// </summary>
    /// <remarks>
    ///     Code must reproduce exactly what was written, so the text is neither trimmed nor reflowed and spaces are
    ///     kept. A line that is too long is cut between characters, as many as fit per line, because code has no words
    ///     to break at.
    /// </remarks>
    /// <param name="text">One line of text without line feeds; every character must be showable. Must not be null.</param>
    /// <param name="style">How the text looks. Must not be null.</param>
    /// <param name="width">The available width in points. Should be positive.</param>
    /// <returns>At least one line; a single empty line when <paramref name="text"/> is empty.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> or <paramref name="style"/> is null.</exception>
    public static IReadOnlyList<TextLine> WrapPreformatted(string text, RunStyle style, double width)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(style);

        var lines = new List<TextLine>();
        var current = new StringBuilder();
        var currentWidth = 0.0;

        // Add text elements until the next one would overflow; always take at least one element per line
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = (string)elements.Current;
            var elementWidth = style.Measure(element);
            if (current.Length > 0 && currentWidth + elementWidth > width + Tolerance)
            {
                lines.Add(CreateCodeLine(current.ToString(), style, currentWidth));
                current.Clear();
                currentWidth = 0;
            }

            current.Append(element);
            currentWidth += elementWidth;
        }

        // The last (or only) line is emitted even when empty so that blank lines of code are kept
        lines.Add(CreateCodeLine(current.ToString(), style, currentWidth));
        return lines;
    }

    /// <summary>
    ///     Creates a line of preformatted text from its text and measured width.
    /// </summary>
    /// <param name="text">The text of the line; may be empty.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="width">The measured width of the text.</param>
    /// <returns>The line; it has no segments when the text is empty.</returns>
    private static TextLine CreateCodeLine(string text, RunStyle style, double width) =>
        text.Length == 0
            ? new TextLine([], 0, 0)
            : new TextLine([new LineSegment(text, style, width)], width, 0);

    /// <summary>
    ///     Wraps one line of preformatted text that is made of pieces in different styles (highlighted code), keeping
    ///     every character, including spaces.
    /// </summary>
    /// <remarks>
    ///     A line that is too long breaks after the last space that follows some text, so that words stay whole where the
    ///     line has one; a line without such a space is cut between characters. Continuation lines are narrower by an
    ///     indent that the caller shows as a hanging indent.
    /// </remarks>
    /// <param name="pieces">The pieces of the line in order; no piece contains a line feed. Must not be null.</param>
    /// <param name="width">The available width in points.</param>
    /// <param name="wrap">Whether a line that is too long is broken; when false the line is kept whole.</param>
    /// <param name="continuationIndent">Width in points that continuation lines lose to their hanging indent.</param>
    /// <returns>At least one line; a single empty line when there is no text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pieces"/> is null.</exception>
    public static IReadOnlyList<TextLine> WrapStyled(IReadOnlyList<(string Text, RunStyle Style)> pieces, double width, bool wrap, double continuationIndent = 0)
    {
        ArgumentNullException.ThrowIfNull(pieces);

        var lines = new List<TextLine>();
        var entries = new List<(string Element, RunStyle Style, double Width)>();
        var lineWidth = 0.0;
        foreach (var (text, style) in pieces)
        {
            var elements = StringInfo.GetTextElementEnumerator(text);
            while (elements.MoveNext())
            {
                var element = (string)elements.Current;
                var elementWidth = style.Measure(element);
                var available = lines.Count == 0 ? width : width - continuationIndent;
                if (wrap && entries.Count > 0 && lineWidth + elementWidth > available + Tolerance)
                {
                    var breakAt = BreakAfterSpace(entries);
                    lines.Add(CreateStyledLine(entries.GetRange(0, breakAt)));
                    entries.RemoveRange(0, breakAt);
                    lineWidth = entries.Sum(entry => entry.Width);
                }

                entries.Add((element, style, elementWidth));
                lineWidth += elementWidth;
            }
        }

        lines.Add(CreateStyledLine(entries));
        return lines;
    }

    /// <summary>
    ///     Finds where a line that is too long breaks: after its last space that follows other text, or at its end.
    /// </summary>
    private static int BreakAfterSpace(List<(string Element, RunStyle Style, double Width)> entries)
    {
        var firstText = entries.FindIndex(entry => entry.Element != " ");
        var lastSpace = entries.FindLastIndex(entry => entry.Element == " ");
        return firstText >= 0 && lastSpace > firstText ? lastSpace + 1 : entries.Count;
    }

    /// <summary>
    ///     Creates a line from measured characters, merging neighbors of the same style into segments.
    /// </summary>
    private static TextLine CreateStyledLine(List<(string Element, RunStyle Style, double Width)> entries)
    {
        var segments = new List<LineSegment>();
        foreach (var (element, style, width) in entries)
        {
            if (segments.Count > 0 && segments[^1].Style == style)
            {
                var last = segments[^1];
                segments[^1] = last with { Text = last.Text + element, Width = last.Width + width };
            }
            else
            {
                segments.Add(new LineSegment(element, style, width));
            }
        }

        return segments.Count == 0 ? new TextLine([], 0, 0) : new TextLine(segments, segments.Sum(segment => segment.Width), 0);
    }
    /// <summary>
    ///     Cuts the input into measured pieces.
    /// </summary>
    /// <param name="items">The input items.</param>
    /// <returns>The pieces in order.</returns>
    private static List<Piece> Tokenize(IReadOnlyList<IInlineItem> items)
    {
        var pieces = new List<Piece>();

        // A space is only emitted after a word; starting in the "after space" state drops leading white space
        var afterSpace = true;

        // The last character of the current word, carried across items so that a dash at the start of a styled item
        // still follows the letter or digit that ended the previous item
        Rune? previous = null;
        foreach (var item in items)
        {
            if (item is ForcedBreak)
            {
                EndContinuation(pieces);
                pieces.Add(new Piece(PieceKind.Forced, string.Empty, null, 0, true));
                afterSpace = true;
                previous = null;
            }
            else if (item is InlineImageItem image)
            {
                // A picture is a word that is never split: it sticks to the text next to it until a space or a dash allows a break
                pieces.Add(new Piece(PieceKind.Word, string.Empty, image.Style, image.Width, false, Picture: image.Picture));
                afterSpace = false;
                previous = null;
            }
            else if (item is TextItem text)
            {
                TokenizeText(text, pieces, ref afterSpace, ref previous);
            }
        }

        EndContinuation(pieces);
        DemoteHyphenBreaks(pieces);
        AssignTokens(pieces);
        return pieces;
    }

    /// <summary>
    ///     Gives every piece of a token that text extraction must be able to give back whole a reference to the token: a
    ///     token with a break hint of the author, a token with a hyphen that a line may end at (a style that does not break
    ///     tokens still wraps after the hyphen of a long token), and a token of a style that breaks tokens.
    /// </summary>
    /// <remarks>
    ///     The line that a piece ends up on decides whether the token is broken (see <see cref="LineBuilder"/>); the
    ///     reference holds the whole text without the hint characters and the offset of each piece in it.
    /// </remarks>
    /// <param name="pieces">The pieces; changed in place.</param>
    private static void AssignTokens(List<Piece> pieces)
    {
        var start = 0;
        while (start < pieces.Count)
        {
            if (pieces[start].Kind != PieceKind.Word)
            {
                start++;
                continue;
            }

            var end = TokenEnd(pieces, start);
            var needed = false;
            for (var i = start; i < end; i++)
            {
                needed |= pieces[i].Hint || pieces[i].WordContinues || pieces[i].Style!.BreakTokens;
            }

            if (needed)
            {
                var token = new TokenInfo(string.Concat(pieces.Skip(start).Take(end - start).Select(piece => piece.Text)));
                var offset = 0;
                for (var i = start; i < end; i++)
                {
                    if (pieces[i].Picture is null)
                    {
                        pieces[i] = pieces[i] with { Token = token, TokenOffset = offset };
                        offset += pieces[i].Text.Length;
                    }
                }
            }

            start = end;
        }
    }

    /// <summary>
    ///     Cuts one text item into word and space pieces.
    /// </summary>
    /// <param name="item">The text item.</param>
    /// <param name="pieces">The list that receives the pieces.</param>
    /// <param name="afterSpace">
    ///     Whether the previous character (possibly of an earlier item) was a space, so that runs of white space across
    ///     item boundaries collapse into one space.
    /// </param>
    /// <param name="previous">
    ///     The previous character of the current word (possibly of an earlier item), or <see langword="null"/> at the
    ///     start of a word and after a break opportunity, so that a dash after a letter or digit is recognized across
    ///     item boundaries.
    /// </param>
    private static void TokenizeText(TextItem item, List<Piece> pieces, ref bool afterSpace, ref Rune? previous)
    {
        var style = item.Style;
        var word = new StringBuilder();

        foreach (var rune in item.Text.EnumerateRunes())
        {
            if (rune.Value == '\n')
            {
                // A line feed inside a text (a field value that holds a line break) ends the line like a forced break;
                // white space around it is dropped, and a break at the end makes no empty line
                FlushWord(word, style, pieces, breakAfter: true);
                EndContinuation(pieces);
                pieces.Add(new Piece(PieceKind.Forced, string.Empty, null, 0, true));
                afterSpace = true;
                previous = null;
                continue;
            }

            if (FontLibrary.IsBreakingWhitespace(rune))
            {
                // End the word and emit one space unless the previous character already was one
                FlushWord(word, style, pieces, breakAfter: true);
                EndContinuation(pieces);
                if (!afterSpace)
                {
                    var spaceStyle = style.SmallCaps ? Layout.SmallCaps.Plain(style) : style;
                    pieces.Add(new Piece(PieceKind.Space, " ", spaceStyle, spaceStyle.Measure(" "), true));
                    afterSpace = true;
                }

                previous = null;
                continue;
            }

            if (rune.Value is ZeroWidthSpace or SoftHyphenCharacter)
            {
                // A zero-width space (generated reports use it to let long identifiers wrap) or the HTML tag <wbr>, which
                // the parser turns into one, only marks a place where a line may break and is not drawn; a soft hyphen is the
                // same, except that a hyphen is drawn when a line breaks there. Both are break hints of the author.
                AddHint(word, style, pieces, rune.Value == SoftHyphenCharacter);
                previous = null;
                continue;
            }

            word.Append(rune);
            afterSpace = false;

            // A hyphen or dash inside a word, after a letter or digit, is a place where a line may break (a hyphen only
            // in a token that is long enough, see DemoteHyphenBreaks)
            if (previous is { } before && IsBreakableDash(rune) && Rune.IsLetterOrDigit(before))
            {
                FlushWord(word, style, pieces, breakAfter: true, hyphenBreak: rune.Value is 0x2D or 0x2010);

                // An en or em dash always is a place to break, in every style: the word goes on in the next piece, so that
                // extraction gives the token back with no space there. A hyphen is marked where its break is decided
                // (a style that breaks tokens here, DemoteHyphenBreaks for the others).
                MarkContinuation(pieces, style, always: rune.Value is 0x2013 or 0x2014);
                previous = null;
                continue;
            }

            previous = rune;
        }

        FlushWord(word, style, pieces, breakAfter: false);
    }

    /// <summary>
    ///     Marks the last piece as one whose word goes on in the next piece (a break inside a word, at a hyphen or a
    ///     zero-width space), for text that breaks tokens: a line that ends there adds no space to the extracted text.
    /// </summary>
    /// <param name="pieces">The pieces so far.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="always">Whether to mark the piece for every style (a break hint of the author).</param>
    private static void MarkContinuation(List<Piece> pieces, RunStyle style, bool always = false)
    {
        if ((always || style.BreakTokens) && pieces.Count > 0 && pieces[^1].Kind == PieceKind.Word)
        {
            pieces[^1] = pieces[^1] with { WordContinues = true };
        }
    }

    /// <summary>
    ///     Takes the marks of <see cref="MarkContinuation"/> and of a break hint back from the last piece, because a space,
    ///     a forced break, or the end of the text follows it and the word ends there (a hint at the end of a token is no
    ///     hint, and a soft hyphen there draws nothing).
    /// </summary>
    /// <param name="pieces">The pieces so far.</param>
    private static void EndContinuation(List<Piece> pieces)
    {
        if (pieces.Count > 0 && pieces[^1] is { Kind: PieceKind.Word } last && (last.WordContinues || last.Hint || last.SoftHyphen))
        {
            pieces[^1] = last with { WordContinues = false, Hint = false, SoftHyphen = false };
        }
    }

    /// <summary>
    ///     Adds a break hint of the author (a zero-width space, <c>&lt;wbr&gt;</c>, or a soft hyphen) at the end of the
    ///     characters collected so far.
    /// </summary>
    /// <remarks>
    ///     A hint at the start of a token, and a hint after another hint, make no further opportunity; a zero-width space
    ///     next to a soft hyphen replaces it (the hint only, no hyphen); a hint after a dash adds nothing but keeps the break.
    /// </remarks>
    /// <param name="word">The collected characters; emptied when they become a piece.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="pieces">The pieces so far.</param>
    /// <param name="soft">Whether the hint is a soft hyphen.</param>
    private static void AddHint(StringBuilder word, RunStyle style, List<Piece> pieces, bool soft)
    {
        if (word.Length > 0)
        {
            FlushWord(word, style, pieces, breakAfter: true, hint: true, softHyphen: soft);
        }
        else if (pieces.Count > 0 && pieces[^1] is { Kind: PieceKind.Word } last)
        {
            if (!last.BreakAfter)
            {
                // The text before the hint ended at the end of an item of another style: the hint ends that piece
                pieces[^1] = last with { BreakAfter = true, Hint = true, SoftHyphen = soft && last.Picture is null };
            }
            else if (!last.Hint)
            {
                // A dash already is a break; the hint must keep it when the hyphen of a short token loses its break
                pieces[^1] = last with { Hint = true };
            }
            else if (!soft && last.SoftHyphen)
            {
                // A zero-width space next to a soft hyphen: the hint only, no hyphen
                pieces[^1] = last with { SoftHyphen = false };
            }
        }

        MarkContinuation(pieces, style, always: true);
    }

    /// <summary>
    ///     Determines whether a line may break after a character, as a hyphen or dash inside a word.
    /// </summary>
    /// <param name="rune">The character.</param>
    /// <returns><see langword="true"/> for the hyphen-minus, the hyphen, and the en and em dashes.</returns>
    private static bool IsBreakableDash(Rune rune) => rune.Value is 0x2D or 0x2010 or 0x2013 or 0x2014;

    /// <summary>
    ///     Determines whether a character is one that a long word may break after: an underscore, a dot, a slash, a
    ///     backslash, a colon, or a hyphen or dash.
    /// </summary>
    /// <param name="rune">The character.</param>
    /// <returns><see langword="true"/> for <c>_ . / \ :</c> and the hyphens and dashes.</returns>
    private static bool IsNaturalBreakCharacter(Rune rune) => rune.Value is 0x5F or 0x2E or 0x2F or 0x5C or 0x3A || IsBreakableDash(rune);

    /// <summary>
    ///     Finds the natural places inside a word where a line may break when the word is wider than a line: after an
    ///     underscore, dot, slash, backslash, colon, hyphen or dash that is followed by another character, and at camelCase
    ///     boundaries (<c>aB</c> breaks between the two, <c>ABc</c> breaks before <c>Bc</c>).
    /// </summary>
    /// <remarks>
    ///     A run of such characters (as in <c>://</c>) breaks only after its last character, no place is ever inside a
    ///     text element (a surrogate pair or a base letter with its combining marks), and no place is between a hyphen and a
    ///     digit (UAX #14, HY x NU), so a code such as <c>-001</c> is never split there at the natural points.
    /// </remarks>
    /// <param name="text">The word. Must not be null.</param>
    /// <returns>The offsets in UTF-16 units, ascending, each between 1 and the length minus 1; <see langword="null"/> for none.</returns>
    internal static IReadOnlyList<int>? FindSoftBreaks(string text)
    {
        if (text.Length < 2)
        {
            return null;
        }

        var starts = StringInfo.ParseCombiningCharacters(text);
        List<int>? result = null;
        for (var e = 1; e < starts.Length; e++)
        {
            var previous = Rune.GetRuneAt(text, starts[e - 1]);
            var current = Rune.GetRuneAt(text, starts[e]);
            var upperAfterLower = Rune.IsLower(previous) && Rune.IsUpper(current);
            var acronymEnd = Rune.IsUpper(previous)
                && Rune.IsUpper(current)
                && e + 1 < starts.Length
                && Rune.IsLower(Rune.GetRuneAt(text, starts[e + 1]));
            var afterPunctuation = IsNaturalBreakCharacter(previous) && !IsNaturalBreakCharacter(current);

            // UAX #14, HY x NU: a hyphen does not break before a digit, so a negative number or a code such as -001 stays whole
            var hyphenBeforeDigit = previous.Value is 0x2D or 0x2010 && Rune.IsDigit(current);
            if (upperAfterLower || acronymEnd || (afterPunctuation && !hyphenBeforeDigit))
            {
                (result ??= []).Add(starts[e]);
            }
        }

        return result;
    }

    /// <summary>
    ///     Emits the collected word characters as one piece and clears the buffer.
    /// </summary>
    /// <param name="word">The collected characters.</param>
    /// <param name="style">The style of the characters.</param>
    /// <param name="pieces">The list that receives the piece.</param>
    /// <param name="breakAfter">Whether a line may break after the piece.</param>
    /// <param name="hyphenBreak">Whether the word ends at a hyphen inside a token (see <see cref="Piece.HyphenBreak"/>).</param>
    /// <param name="hint">Whether the word ends at a break hint of the author (see <see cref="Piece.Hint"/>).</param>
    /// <param name="softHyphen">Whether the word ends at a soft hyphen (see <see cref="Piece.SoftHyphen"/>).</param>
    private static void FlushWord(StringBuilder word, RunStyle style, List<Piece> pieces, bool breakAfter, bool hyphenBreak = false, bool hint = false, bool softHyphen = false)
    {
        if (word.Length == 0)
        {
            // An empty flush before a space still has to mark the previous piece as a break opportunity
            if (breakAfter && pieces.Count > 0 && pieces[^1].Kind == PieceKind.Word && !pieces[^1].BreakAfter)
            {
                pieces[^1] = pieces[^1] with { BreakAfter = true };
            }

            return;
        }

        var text = word.ToString();
        word.Clear();
        if (!style.SmallCaps)
        {
            pieces.Add(new Piece(PieceKind.Word, text, style, style.Measure(text), breakAfter, style.BreakTokens ? FindSoftBreaks(text) : null, HyphenBreak: hyphenBreak, Hint: hint, SoftHyphen: softHyphen));
            return;
        }

        // Small capitals: the pieces of one word stay one unbreakable chunk, a line may only break after the last one
        var parts = Layout.SmallCaps.Split(text, style);
        for (var i = 0; i < parts.Count; i++)
        {
            var (partText, partStyle) = parts[i];
            var last = i == parts.Count - 1;
            pieces.Add(new Piece(PieceKind.Word, partText, partStyle, partStyle.Measure(partText), breakAfter && last, HyphenBreak: hyphenBreak && last, Hint: hint && last, SoftHyphen: softHyphen && last));
        }
    }

    /// <summary>
    ///     Accumulates pieces into lines of a given width.
    /// </summary>
    private sealed class LineBuilder
    {
        /// <summary>
        ///     The available width of a line in points.
        /// </summary>
        private readonly double _width;

        /// <summary>
        ///     The pieces of the line under construction, never ending in a space.
        /// </summary>
        private readonly List<Piece> _current = [];

        /// <summary>
        ///     The natural width of the line under construction in points.
        /// </summary>
        private double _currentWidth;

        /// <summary>
        ///     The space that was seen after the last word and is added only if another chunk follows on the same line.
        /// </summary>
        private Piece? _pendingSpace;

        /// <summary>
        ///     Initializes a new instance of the <see cref="LineBuilder"/> class.
        /// </summary>
        /// <param name="width">The available width of a line in points.</param>
        public LineBuilder(double width)
        {
            _width = width;
        }

        /// <summary>
        ///     Gets the finished lines, each with whether it ended at a forced break.
        /// </summary>
        public List<(TextLine Line, bool Forced)> Lines { get; } = [];

        /// <summary>
        ///     Remembers a space that will be kept only if another word follows on the same line.
        /// </summary>
        /// <param name="space">The space piece.</param>
        public void AddSpace(Piece space)
        {
            // A space at the start of a line is dropped; it is also dropped at its end because it is only added when a
            // chunk follows on the same line
            if (_current.Count > 0)
            {
                _pendingSpace = space;
            }
        }

        /// <summary>
        ///     Places an unbreakable chunk on the current line, or on a new line when it does not fit.
        /// </summary>
        /// <param name="chunk">The pieces of the chunk.</param>
        public void AddChunk(List<Piece> chunk)
        {
            var chunkWidth = chunk.Sum(piece => piece.Width);
            var space = _pendingSpace;
            _pendingSpace = null;
            var spaceWidth = space?.Width ?? 0;

            // A chunk that ends at a soft hyphen needs room for the hyphen, which is drawn when the line ends right after it
            var hyphen = HyphenWidth(chunk[^1]);

            // The chunk fits on the line that is being built
            if (_current.Count > 0 && _currentWidth + spaceWidth + chunkWidth + hyphen <= _width + Tolerance)
            {
                if (space is not null)
                {
                    _current.Add(space);
                    _currentWidth += spaceWidth;
                }

                _current.AddRange(chunk);
                _currentWidth += chunkWidth;
                return;
            }

            // Otherwise it starts a new line (the pending space is dropped with the line break)
            EndLine(forced: false, onlyIfNotEmpty: true);
            if (chunkWidth + hyphen <= _width + Tolerance)
            {
                _current.AddRange(chunk);
                _currentWidth = chunkWidth;
                return;
            }

            // The chunk is wider than a whole line: split it down the break ladder
            SplitChunk(chunk, hyphen);
        }

        /// <summary>
        ///     Ends the line under construction.
        /// </summary>
        /// <remarks>
        ///     A line that ends right after a soft hyphen gets the hyphen here, drawn in the style of the text before it; a
        ///     soft hyphen inside a line, or at the end of a token, draws nothing.
        /// </remarks>
        /// <param name="forced">Whether the line ends at a forced break (such lines are never justified).</param>
        /// <param name="onlyIfNotEmpty">When <see langword="true"/>, an empty line is not emitted.</param>
        public void EndLine(bool forced, bool onlyIfNotEmpty = false)
        {
            _pendingSpace = null;
            if (onlyIfNotEmpty && _current.Count == 0)
            {
                return;
            }

            if (_current.Count > 0 && _current[^1] is { SoftHyphen: true, Picture: null } last)
            {
                // The room for the hyphen was kept when the piece was placed; a line that is narrower than one letter with
                // its hyphen (nothing in table layout is) draws none rather than draw outside the line
                var width = last.Style!.Measure(HyphenText);
                if (_currentWidth + width <= _width + Tolerance)
                {
                    _current.Add(new Piece(PieceKind.Word, HyphenText, last.Style, width, true, Token: last.Token, TokenOffset: last.TokenTextEnd, DrawnHyphen: true));
                    _currentWidth += width;
                }
            }

            Lines.Add((CreateLine(), forced));
            _current.Clear();
            _currentWidth = 0;
        }

        /// <summary>
        ///     Splits a chunk that is wider than a line down the break ladder, filling lines until it is placed.
        /// </summary>
        /// <param name="chunk">The pieces of the chunk.</param>
        /// <param name="hyphen">The width of the hyphen that the last unit needs room for at a soft hyphen, or 0.</param>
        private void SplitChunk(List<Piece> chunk, double hyphen)
        {
            // A word of a style that breaks tokens descends the ladder (natural points, then hyphens, then characters, each
            // only as far as a stretch needs); the others break between characters
            var breakTokens = chunk.Any(piece => piece.Style!.BreakTokens);
            var units = breakTokens ? LadderUnits(chunk, hyphen) : CharacterUnits(chunk);
            for (var u = 0; u < units.Count; u++)
            {
                var unit = units[u];
                var unitWidth = unit.Sum(piece => piece.Width);

                // The last unit of a chunk that ends at a soft hyphen needs room for the hyphen, because the line ends after
                // it unless the next chunk still fits
                var reserve = u == units.Count - 1 ? hyphen : 0;

                // Start a new line when the unit does not fit; an empty line takes it regardless
                if (_current.Count > 0 && _currentWidth + unitWidth + reserve > _width + Tolerance)
                {
                    EndLine(forced: false);
                }

                foreach (var piece in unit)
                {
                    _current.Add(piece);
                    _currentWidth += piece.Width;
                }
            }
        }

        /// <summary>
        ///     Cuts a chunk into one unit for every text element, the places a word that does not break at natural points
        ///     may break.
        /// </summary>
        /// <param name="chunk">The pieces of the chunk.</param>
        /// <returns>The units in order; each holds one piece.</returns>
        private static List<List<Piece>> CharacterUnits(List<Piece> chunk)
        {
            var units = new List<List<Piece>>();
            foreach (var piece in chunk)
            {
                var style = piece.Style!;
                if (piece.Picture is not null)
                {
                    // A picture is never split; it is a unit of its own that starts a new line when it does not fit
                    units.Add([piece]);
                    continue;
                }

                var elements = StringInfo.GetTextElementEnumerator(piece.Text);
                while (elements.MoveNext())
                {
                    var element = (string)elements.Current;
                    var offset = elements.ElementIndex;

                    // The last element keeps what ends the piece: the hint and the continuation of the word
                    var last = offset + element.Length == piece.Text.Length;
                    units.Add([new Piece(PieceKind.Word, element, style, style.Measure(element), true, WordContinues: last && piece.WordContinues, Hint: last && piece.Hint, SoftHyphen: last && piece.SoftHyphen, Token: piece.Token, TokenOffset: piece.TokenOffset + offset)]);
                }
            }

            return units;
        }

        /// <summary>
        ///     Cuts a chunk that is wider than a line down the break ladder: first at its natural points (rung 3), then, for
        ///     a stretch that is still wider than a line, at its hyphens of rung 4, and last, for what is still too wide,
        ///     between characters (rung 5).
        /// </summary>
        /// <remarks>
        ///     A stretch that fits a line is a unit and never descends further, so each part of a word goes down the ladder
        ///     only as far as it needs.
        /// </remarks>
        /// <param name="chunk">The pieces of the chunk.</param>
        /// <param name="hyphen">The width of the hyphen that the last stretch needs room for at a soft hyphen, or 0.</param>
        /// <returns>The units in order, each a stretch that is placed on one line.</returns>
        private List<List<Piece>> LadderUnits(List<Piece> chunk, double hyphen)
        {
            // Rung 3: cut after the soft breaks of the pieces and after the hyphens of long tokens
            var segments = new List<List<Piece>>();
            var open = new List<Piece>();
            foreach (var piece in chunk)
            {
                var start = 0;
                if (piece.SoftBreaks is { } softs && piece.SoftRung == NaturalRung)
                {
                    foreach (var offset in softs)
                    {
                        open.Add(Slice(piece, start, offset));
                        segments.Add(open);
                        open = [];
                        start = offset;
                    }
                }

                open.Add(start == 0 ? piece : Slice(piece, start, piece.Text.Length));
                if (piece.HyphenTier == NaturalRung)
                {
                    segments.Add(open);
                    open = [];
                }
            }

            if (open.Count > 0)
            {
                segments.Add(open);
            }

            var units = new List<List<Piece>>();
            for (var s = 0; s < segments.Count; s++)
            {
                // The last stretch of the chunk needs room for the hyphen of a soft hyphen
                var segment = segments[s];
                var lastSegment = s == segments.Count - 1;
                if (segment.Sum(piece => piece.Width) + (lastSegment ? hyphen : 0) <= _width + Tolerance)
                {
                    units.Add(segment);
                    continue;
                }

                // Rung 4: the hyphens of short tokens and before digits, and every other natural point of a short token, only
                // for a stretch that is still too wide
                var part = new List<Piece>();
                var parts = new List<List<Piece>>();
                foreach (var piece in segment)
                {
                    var from = 0;
                    if (piece.SoftBreaks is { } softs && piece.SoftRung == HyphenRung)
                    {
                        foreach (var offset in softs)
                        {
                            part.Add(Slice(piece, from, offset));
                            parts.Add(part);
                            part = [];
                            from = offset;
                        }
                    }

                    part.Add(from == 0 ? piece : Slice(piece, from, piece.Text.Length));
                    if (piece.HyphenTier == HyphenRung)
                    {
                        parts.Add(part);
                        part = [];
                    }
                }

                if (part.Count > 0)
                {
                    parts.Add(part);
                }

                for (var p = 0; p < parts.Count; p++)
                {
                    // Rung 5: between characters, only for what is still too wide
                    var candidate = parts[p];
                    var reserve = lastSegment && p == parts.Count - 1 ? hyphen : 0;
                    if (candidate.Sum(piece => piece.Width) + reserve <= _width + Tolerance)
                    {
                        units.Add(candidate);
                    }
                    else
                    {
                        units.AddRange(CharacterUnits(candidate));
                    }
                }
            }

            return units;
        }

        /// <summary>
        ///     Cuts a part out of the text of a piece and measures it.
        /// </summary>
        /// <param name="piece">The piece.</param>
        /// <param name="start">The offset of the first character.</param>
        /// <param name="end">The offset after the last character.</param>
        /// <returns>The part as a piece of its own; the part that ends the piece keeps what ends it (the hyphen rung, the hint, the continuation of the word).</returns>
        private static Piece Slice(Piece piece, int start, int end)
        {
            var text = piece.Text[start..end];
            var last = end == piece.Text.Length;
            return new Piece(
                PieceKind.Word,
                text,
                piece.Style,
                piece.Style!.Measure(text),
                true,
                HyphenTier: last ? piece.HyphenTier : 0,
                WordContinues: last && piece.WordContinues,
                Hint: last && piece.Hint,
                SoftHyphen: last && piece.SoftHyphen,
                Token: piece.Token,
                TokenOffset: piece.TokenOffset + start);
        }

        /// <summary>
        ///     Creates a line from the pieces collected so far, merging neighbors that have the same style.
        /// </summary>
        /// <remarks>
        ///     A token with a break hint, or of a style that breaks tokens, that the line holds only a part of is a broken
        ///     token: its segments carry a <see cref="TokenFragment"/>, so that text extraction gives the whole token back
        ///     and the hyphen that was drawn at a soft hyphen is not part of it. A token that the line holds whole is plain
        ///     text.
        /// </remarks>
        /// <returns>The line; it has no segments when nothing was collected.</returns>
        private TextLine CreateLine()
        {
            // The part of every token that the line holds: from the smallest offset to the largest end
            var held = new Dictionary<TokenInfo, (int Start, int End)>(ReferenceEqualityComparer.Instance);
            foreach (var piece in _current)
            {
                if (piece.Token is { } token)
                {
                    held[token] = held.TryGetValue(token, out var range)
                        ? (Math.Min(range.Start, piece.TokenOffset), Math.Max(range.End, piece.TokenTextEnd))
                        : (piece.TokenOffset, piece.TokenTextEnd);
                }
            }

            var segments = new List<LineSegment>();
            foreach (var placed in _current)
            {
                var piece = placed;
                if (piece.Token is { } token && piece.Picture is null)
                {
                    var (start, end) = held[token];
                    var whole = start == 0 && end == token.Whole.Length;
                    piece = piece with { Fragment = whole ? null : new TokenFragment(token.Whole, piece.TokenOffset == 0 && !piece.DrawnHyphen, piece.TokenTextEnd == token.Whole.Length) };
                }

                var style = piece.Style!;

                // Pieces of one broken word on the same line merge like any neighbors of equal style; a piece of a broken
                // word never merges with text that is not part of the same word
                if (segments.Count > 0 && segments[^1].Style == style && piece.Picture is null && segments[^1].Picture is null && CanMerge(segments[^1].Fragment, piece.Fragment))
                {
                    var last = segments[^1];
                    segments[^1] = last with
                    {
                        Text = last.Text + piece.Text,
                        Width = last.Width + piece.Width,
                        Fragment = last.Fragment is null ? null : last.Fragment with { IsLast = piece.Fragment!.IsLast },
                        WordContinues = piece.WordContinues
                    };
                }
                else
                {
                    segments.Add(new LineSegment(piece.Text, style, piece.Width, piece.Fragment, piece.WordContinues, piece.Picture));
                }
            }

            return new TextLine(segments, segments.Sum(segment => segment.Width), 0);
        }

        /// <summary>
        ///     Determines whether a piece may merge into the segment before it: both are whole text, or the piece continues
        ///     the broken word that the segment is a piece of.
        /// </summary>
        /// <param name="last">The fragment of the segment, or <see langword="null"/>.</param>
        /// <param name="next">The fragment of the piece, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the two may be one segment.</returns>
        private static bool CanMerge(TokenFragment? last, TokenFragment? next) =>
            last is null ? next is null : next is { IsFirst: false } && !last.IsLast;
    }
}

/// <summary>
///     Splits text into the pieces that small capitals are drawn with.
/// </summary>
/// <remarks>
///     <para>
///         This is the one place that decides which character is drawn as a small capital, so the width that a layout site
///         measures is the width that is drawn: every site that turns styled text into segments (the line breaker, the
///         stacked signatory rows, and the cells of headers and footers) goes through <see cref="Split"/>.
///     </para>
///     <para>
///         A lower case letter (a letter of the Unicode category Ll) becomes a small capital when its invariant upper case is
///         one character that differs from it and that the face can show; every other character (capitals, title case letters,
///         digits, punctuation, <c>ß</c>, characters without a showable capital) keeps the full size. Kerning pairs across a
///         boundary between two pieces are not applied.
///     </para>
/// </remarks>
internal static class SmallCaps
{
    /// <summary>
    ///     Gets the style of the pieces that are not small capitals: the same style with the variant switched off.
    /// </summary>
    /// <param name="style">The style of the text. Must not be null.</param>
    /// <returns>The style without the flag and with the default size of small capitals, so equal pieces compare equal.</returns>
    public static RunStyle Plain(RunStyle style) =>
        style with { SmallCaps = false, SmallCapsSize = TextStyle.DefaultSmallCapsSize };

    /// <summary>
    ///     Splits a text into pieces of full-size characters and of small capitals.
    /// </summary>
    /// <param name="text">The text, already transformed and showable by the face of <paramref name="style"/>. Must not be null.</param>
    /// <param name="style">The style of the text. Must not be null.</param>
    /// <returns>
    ///     The pieces in order. A style without small capitals gives the text and style as they are (one piece, none for an
    ///     empty text). Otherwise the small pieces are upper case and carry the size times the small capitals size, and
    ///     no piece carries the flag; neighbors are merged, so two pieces in a row differ in their size.
    /// </returns>
    public static IReadOnlyList<(string Text, RunStyle Style)> Split(string text, RunStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(style);

        if (text.Length == 0)
        {
            return [];
        }

        if (!style.SmallCaps)
        {
            return [(text, style)];
        }

        var plain = Plain(style);
        var small = plain with { Size = style.Size * style.SmallCapsSize };
        var parts = new List<(string Text, RunStyle Style)>();
        var buffer = new StringBuilder();
        var bufferSmall = false;
        foreach (var rune in text.EnumerateRunes())
        {
            var upper = Rune.ToUpperInvariant(rune);
            var isSmall = Rune.IsLower(rune) && upper != rune && style.Face.CanShow(upper.Value);
            if (buffer.Length > 0 && isSmall != bufferSmall)
            {
                parts.Add((buffer.ToString(), bufferSmall ? small : plain));
                buffer.Clear();
            }

            bufferSmall = isSmall;
            buffer.Append(isSmall ? upper : rune);
        }

        parts.Add((buffer.ToString(), bufferSmall ? small : plain));
        return parts;
    }
}
