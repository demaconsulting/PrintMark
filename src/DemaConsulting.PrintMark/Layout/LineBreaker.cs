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
///     Whether a token (a word without spaces) that is wider than a line may break inside, at its natural points (after
///     <c>_ . / \ - :</c> and at camelCase boundaries) and, when nothing else fits, between any two characters. No hyphen
///     is drawn and text extraction keeps the original word (see <see cref="TokenFragment"/>). A token that fits a line is
///     never broken at a hyphen when the flag is set (it moves whole to the next line); when it is not set, a hyphen inside
///     a token longer than <see cref="LineBreaker.ShortTokenLength"/> characters is still a place to break. A token of that
///     length or less is never broken at a hyphen under either value. Table cells and inline code switch it on.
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
    ///     token such as <c>REQ-001</c> is never broken at a hyphen, it breaks inside only when it is wider than a whole
    ///     line. The limit is a constant of the breaker, not a theme key.
    /// </summary>
    internal const int ShortTokenLength = 20;

    /// <summary>
    ///     The zero-width space (U+200B), which marks a place where a line may break and is not drawn.
    /// </summary>
    private const int ZeroWidthSpace = 0x200B;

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
    /// <param name="Fragment">The word that the piece is a piece of after a line broke it inside, or <see langword="null"/>.</param>
    /// <param name="WordContinues">
    ///     Whether the word goes on in the next piece (the piece ends at a hyphen or a zero-width space inside a word of text
    ///     that breaks tokens), so that a line ending here adds no space to the extracted text.
    /// </param>
    /// <param name="Picture">The picture of a piece that is an inline image; <see langword="null"/> for text.</param>
    /// <param name="HyphenBreak">
    ///     Whether the piece ends at a hyphen-minus or hyphen inside a token (the place where a line used to break); the
    ///     flag stays when the break is taken away from a token that is short or of a style that breaks tokens, because the
    ///     place is still a natural break point of a token that is wider than a line.
    /// </param>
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
        bool HyphenBreak = false);

    /// <summary>
    ///     Breaks text into lines no wider than a width, optionally justifying them.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         White space of any kind (except non-breaking spaces and the line feed) between words becomes one ordinary
    ///         space; a line feed inside a text item is a forced break; leading and trailing white space of a line is
    ///         dropped. A line may break at a space, after a dash inside a word (a hyphen only inside a token longer than
    ///         <see cref="ShortTokenLength"/> characters of a style that does not break tokens: a short token such as
    ///         <c>REQ-001</c> is never broken at a hyphen), and at a forced break. An inline picture is a word of its own
    ///         width. A word that is wider than a line moves to a
    ///         line of its own and is split between characters, so no line is wider than <paramref name="width"/> unless
    ///         one character alone is.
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
        var (min, max, _) = NaturalWidthsWithBreaks(items);
        return (min, max);
    }

    /// <summary>
    ///     Measures the narrowest and the widest width that text can take, and the narrowest width when long words of a
    ///     style that breaks tokens are broken at their natural points.
    /// </summary>
    /// <remarks>
    ///     The hard minimum is the width of the widest stretch that no natural break point splits: for text without such a
    ///     style it equals the narrowest width. Table layout uses it to tell a table that has to give up words from one
    ///     that only has to break long tokens at their natural points.
    /// </remarks>
    /// <param name="items">The text items and forced breaks in order. Must not be null.</param>
    /// <returns>
    ///     The narrowest width, the widest width, and the hard minimum in points (never more than the narrowest width); all 0
    ///     for input without text.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    public static (double Min, double Max, double HardMin) NaturalWidthsWithBreaks(IReadOnlyList<IInlineItem> items)
    {
        var (min, max, _, hardMin) = NaturalWidthsWithTiers(items);
        return (min, max, hardMin);
    }

    /// <summary>
    ///     Measures the narrowest and the widest width that text can take, and two narrower widths for text of a style that
    ///     breaks tokens: the soft minimum and the hard minimum.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The narrowest width is the width of the widest unbreakable chunk: a short token (see
    ///         <see cref="ShortTokenLength"/>) is one chunk however many hyphens it holds, so a column that holds
    ///         <c>REQ-001</c> is never narrower than the whole ID where the width allows it. The soft minimum is the same
    ///         except that a token longer than <see cref="ShortTokenLength"/> characters counts at its natural break points
    ///         (long test names and paths shrink first, short IDs stay whole). The hard minimum counts every token at its
    ///         natural break points.
    ///     </para>
    ///     <para>
    ///         For text of a style that does not break tokens the three minimums are equal except that a hyphenated token
    ///         longer than <see cref="ShortTokenLength"/> is counted by its parts.
    ///     </para>
    /// </remarks>
    /// <param name="items">The text items and forced breaks in order. Must not be null.</param>
    /// <returns>
    ///     The narrowest width, the widest width, the soft minimum, and the hard minimum in points, each of the three
    ///     minimums never more than the one before; all 0 for input without text.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    public static (double Min, double Max, double SoftMin, double HardMin) NaturalWidthsWithTiers(IReadOnlyList<IInlineItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var pieces = Tokenize(items);
        double min = 0;
        double max = 0;
        double softMin = 0;
        double hardMin = 0;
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
            double stretch = 0;
            double tokenMin = 0;
            double tokenHard = 0;
            for (var i = index; i < end; i++)
            {
                var word = pieces[i];
                line += word.Width;
                chunk += word.Width;
                tokenMin = Math.Max(tokenMin, chunk);
                stretch = AddStretch(word, stretch, ref tokenHard);
                if (word.BreakAfter)
                {
                    chunk = 0;
                    stretch = 0;
                }
                else if (word.HyphenBreak && word.Style!.BreakTokens)
                {
                    // The hyphen is no break of a token that fits a line, but it is a natural point of one that does not
                    stretch = 0;
                }
            }

            tokenHard = Math.Min(tokenHard, tokenMin);
            min = Math.Max(min, tokenMin);
            hardMin = Math.Max(hardMin, tokenHard);
            softMin = Math.Max(softMin, IsShortToken(pieces, index, end) ? tokenMin : tokenHard);
            index = end;
        }

        hardMin = Math.Min(hardMin, min);
        softMin = Math.Min(Math.Max(softMin, hardMin), min);
        return (min, Math.Max(max, line), softMin, hardMin);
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
    ///     Takes the break away from the hyphens of the tokens that must not break there: a short token never breaks at a
    ///     hyphen, and a token of a style that breaks tokens breaks inside only when it is wider than a line (at its natural
    ///     points, the hyphens among them, see <c>LineBuilder.NaturalUnits</c>).
    /// </summary>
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

            // The break after the last piece of the token is the end of the token, not a hyphen inside it
            for (var i = start; i < end - 1; i++)
            {
                if (pieces[i].HyphenBreak && (isShort || pieces[i].Style!.BreakTokens))
                {
                    pieces[i] = pieces[i] with { BreakAfter = false };
                }
            }

            start = end;
        }
    }

    /// <summary>
    ///     Adds a word piece to the stretch that no natural break point splits and keeps the widest stretch seen.
    /// </summary>
    /// <param name="piece">The word piece.</param>
    /// <param name="stretch">The width of the open stretch before the piece.</param>
    /// <param name="widest">The widest stretch so far; updated.</param>
    /// <returns>The width of the open stretch after the piece.</returns>
    private static double AddStretch(Piece piece, double stretch, ref double widest)
    {
        if (piece.SoftBreaks is not { } softs)
        {
            // A picture can be scaled down to fit a column, so it does not need its whole width to avoid breaking a word
            stretch += piece.Picture is null ? piece.Width : piece.Width * ShrinkablePictureShare;
            widest = Math.Max(widest, stretch);
            return stretch;
        }

        var start = 0;
        foreach (var offset in softs)
        {
            stretch += piece.Style!.Measure(piece.Text[start..offset]);
            widest = Math.Max(widest, stretch);
            stretch = 0;
            start = offset;
        }

        stretch += piece.Style!.Measure(piece.Text[start..]);
        widest = Math.Max(widest, stretch);
        return stretch;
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

        DemoteHyphenBreaks(pieces);
        return pieces;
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

            if (rune.Value == ZeroWidthSpace)
            {
                // A zero-width space only marks a place where a line may break (generated reports use it to let long
                // identifiers wrap); it is not drawn
                FlushWord(word, style, pieces, breakAfter: true);
                MarkContinuation(pieces, style);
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
                MarkContinuation(pieces, style);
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
    private static void MarkContinuation(List<Piece> pieces, RunStyle style)
    {
        if (style.BreakTokens && pieces.Count > 0 && pieces[^1].Kind == PieceKind.Word)
        {
            pieces[^1] = pieces[^1] with { WordContinues = true };
        }
    }

    /// <summary>
    ///     Takes the mark of <see cref="MarkContinuation"/> back from the last piece, because a space or a forced break
    ///     follows it and the word ends there.
    /// </summary>
    /// <param name="pieces">The pieces so far.</param>
    private static void EndContinuation(List<Piece> pieces)
    {
        if (pieces.Count > 0 && pieces[^1] is { Kind: PieceKind.Word, WordContinues: true })
        {
            pieces[^1] = pieces[^1] with { WordContinues = false };
        }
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
    ///     A run of such characters (as in <c>://</c>) breaks only after its last character, and no place is ever inside a
    ///     text element (a surrogate pair or a base letter with its combining marks).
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
            if (upperAfterLower || acronymEnd || afterPunctuation)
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
    private static void FlushWord(StringBuilder word, RunStyle style, List<Piece> pieces, bool breakAfter, bool hyphenBreak = false)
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
            pieces.Add(new Piece(PieceKind.Word, text, style, style.Measure(text), breakAfter, style.BreakTokens ? FindSoftBreaks(text) : null, HyphenBreak: hyphenBreak));
            return;
        }

        // Small capitals: the pieces of one word stay one unbreakable chunk, a line may only break after the last one
        var parts = Layout.SmallCaps.Split(text, style);
        for (var i = 0; i < parts.Count; i++)
        {
            var (partText, partStyle) = parts[i];
            var last = i == parts.Count - 1;
            pieces.Add(new Piece(PieceKind.Word, partText, partStyle, partStyle.Measure(partText), breakAfter && last, HyphenBreak: hyphenBreak && last));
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

            // The chunk fits on the line that is being built
            if (_current.Count > 0 && _currentWidth + spaceWidth + chunkWidth <= _width + Tolerance)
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
            if (chunkWidth <= _width + Tolerance)
            {
                _current.AddRange(chunk);
                _currentWidth = chunkWidth;
                return;
            }

            // The chunk is wider than a whole line: split it between characters
            SplitChunk(chunk);
        }

        /// <summary>
        ///     Ends the line under construction.
        /// </summary>
        /// <param name="forced">Whether the line ends at a forced break (such lines are never justified).</param>
        /// <param name="onlyIfNotEmpty">When <see langword="true"/>, an empty line is not emitted.</param>
        public void EndLine(bool forced, bool onlyIfNotEmpty = false)
        {
            _pendingSpace = null;
            if (onlyIfNotEmpty && _current.Count == 0)
            {
                return;
            }

            Lines.Add((CreateLine(), forced));
            _current.Clear();
            _currentWidth = 0;
        }

        /// <summary>
        ///     Splits a chunk that is wider than a line between characters, filling lines until it is placed.
        /// </summary>
        /// <param name="chunk">The pieces of the chunk.</param>
        private void SplitChunk(List<Piece> chunk)
        {
            // A word of a style that breaks tokens first breaks at its natural points; the others (and a piece of a
            // natural segment that is still wider than a line) break between characters
            var breakTokens = chunk.Any(piece => piece.Style!.BreakTokens);
            var units = breakTokens ? NaturalUnits(chunk) : CharacterUnits(chunk);
            if (chunk[^1].WordContinues && units.Count > 0)
            {
                // The word goes on after the chunk: the last piece of the last unit keeps the mark
                var lastUnit = units[^1];
                lastUnit[^1] = lastUnit[^1] with { WordContinues = true };
            }
            var whole = breakTokens ? string.Concat(chunk.Select(piece => piece.Text)) : string.Empty;
            for (var u = 0; u < units.Count; u++)
            {
                var unit = units[u];
                var unitWidth = unit.Sum(piece => piece.Width);

                // Start a new line when the unit does not fit; an empty line takes it regardless
                if (_current.Count > 0 && _currentWidth + unitWidth > _width + Tolerance)
                {
                    EndLine(forced: false);
                }

                for (var p = 0; p < unit.Count; p++)
                {
                    var piece = unit[p];
                    if (breakTokens && piece.Picture is null)
                    {
                        piece = piece with { Fragment = new TokenFragment(whole, u == 0 && p == 0, u == units.Count - 1 && p == unit.Count - 1) };
                    }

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
                    units.Add([new Piece(PieceKind.Word, element, style, style.Measure(element), true)]);
                }
            }

            return units;
        }

        /// <summary>
        ///     Cuts a chunk at the natural break points of its pieces; a piece of a natural segment that is wider than a line
        ///     is cut between characters.
        /// </summary>
        /// <param name="chunk">The pieces of the chunk.</param>
        /// <returns>The units in order, each a stretch that is placed on one line.</returns>
        private List<List<Piece>> NaturalUnits(List<Piece> chunk)
        {
            var segments = new List<List<Piece>>();
            var open = new List<Piece>();
            foreach (var piece in chunk)
            {
                var start = 0;
                if (piece.SoftBreaks is { } softs)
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
                if (piece.HyphenBreak)
                {
                    // The hyphen of a token that is wider than a line is one of its natural break points
                    segments.Add(open);
                    open = [];
                }
            }

            if (open.Count > 0)
            {
                segments.Add(open);
            }

            var units = new List<List<Piece>>();
            foreach (var segment in segments)
            {
                if (segment.Sum(piece => piece.Width) <= _width + Tolerance)
                {
                    units.Add(segment);
                }
                else
                {
                    units.AddRange(CharacterUnits(segment));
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
        /// <returns>The part as a piece of its own.</returns>
        private static Piece Slice(Piece piece, int start, int end)
        {
            var text = piece.Text[start..end];
            return new Piece(PieceKind.Word, text, piece.Style, piece.Style!.Measure(text), true);
        }

        /// <summary>
        ///     Creates a line from the pieces collected so far, merging neighbors that have the same style.
        /// </summary>
        /// <returns>The line; it has no segments when nothing was collected.</returns>
        private TextLine CreateLine()
        {
            var segments = new List<LineSegment>();
            foreach (var piece in _current)
            {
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
