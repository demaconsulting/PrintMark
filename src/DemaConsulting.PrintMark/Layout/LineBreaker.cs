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
    double SmallCapsSize = TextStyle.DefaultSmallCapsSize)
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
/// <param name="Height">The height the picture is drawn at, in points.</param>
/// <param name="Image">The image, or <see langword="null"/> for a picture that is a <paramref name="Drawing"/>.</param>
/// <param name="Drawing">The picture as paths and text, or <see langword="null"/> for a picture that is an <paramref name="Image"/>.</param>
/// <param name="Node">The figure element, or <see langword="null"/> for a decorative picture (an artifact).</param>
internal sealed record InlinePicture(double Height, DemaConsulting.PdfKit.PdfImage? Image, VectorDrawing? Drawing, StructureNode? Node);

/// <summary>
///     A stretch of text of one style on a line, or an inline picture.
/// </summary>
/// <param name="Text">The text of the segment; empty for a picture.</param>
/// <param name="Style">How the text looks.</param>
/// <param name="Width">The natural width of the text or picture in points, before any justification.</param>
/// <param name="Picture">The picture of a segment that is an inline image; <see langword="null"/> for text.</param>
internal sealed record LineSegment(string Text, RunStyle Style, double Width, InlinePicture? Picture = null);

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
    /// <param name="Picture">The picture of a piece that is an inline image; <see langword="null"/> for text.</param>
    private sealed record Piece(PieceKind Kind, string Text, RunStyle? Style, double Width, bool BreakAfter, InlinePicture? Picture = null);

    /// <summary>
    ///     Breaks text into lines no wider than a width, optionally justifying them.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         White space of any kind (except non-breaking spaces and the line feed) between words becomes one ordinary
    ///         space; a line feed inside a text item is a forced break; leading and trailing white space of a line is
    ///         dropped. A line may break at a space, after a hyphen or dash that follows a letter or digit, and at a
    ///         forced break. An inline picture is a word of its own width. A word that is wider than a line moves to a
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
        ArgumentNullException.ThrowIfNull(items);

        var pieces = Tokenize(items);
        double min = 0;
        double max = 0;
        double chunk = 0;
        double line = 0;
        double pendingSpace = 0;
        var lineHasWord = false;
        foreach (var piece in pieces)
        {
            switch (piece.Kind)
            {
                case PieceKind.Forced:
                    max = Math.Max(max, line);
                    line = 0;
                    pendingSpace = 0;
                    lineHasWord = false;
                    chunk = 0;
                    break;
                case PieceKind.Space:
                    // A space only counts when a word follows on the same line
                    pendingSpace = lineHasWord ? piece.Width : 0;
                    chunk = 0;
                    break;
                default:
                    line += pendingSpace + piece.Width;
                    pendingSpace = 0;
                    lineHasWord = true;
                    chunk += piece.Width;
                    min = Math.Max(min, chunk);
                    if (piece.BreakAfter)
                    {
                        chunk = 0;
                    }

                    break;
            }
        }

        return (min, Math.Max(max, line));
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
                pieces.Add(new Piece(PieceKind.Forced, string.Empty, null, 0, true));
                afterSpace = true;
                previous = null;
            }
            else if (item is InlineImageItem image)
            {
                // A picture is a word that is never split: it sticks to the text next to it until a space or a dash allows a break
                pieces.Add(new Piece(PieceKind.Word, string.Empty, image.Style, image.Width, false, image.Picture));
                afterSpace = false;
                previous = null;
            }
            else if (item is TextItem text)
            {
                TokenizeText(text, pieces, ref afterSpace, ref previous);
            }
        }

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
                previous = null;
                continue;
            }

            word.Append(rune);
            afterSpace = false;

            // A hyphen or dash inside a word, after a letter or digit, is a place where a line may break
            if (previous is { } before && IsBreakableDash(rune) && Rune.IsLetterOrDigit(before))
            {
                FlushWord(word, style, pieces, breakAfter: true);
                previous = null;
                continue;
            }

            previous = rune;
        }

        FlushWord(word, style, pieces, breakAfter: false);
    }

    /// <summary>
    ///     Determines whether a line may break after a character, as a hyphen or dash inside a word.
    /// </summary>
    /// <param name="rune">The character.</param>
    /// <returns><see langword="true"/> for the hyphen-minus, the hyphen, and the en and em dashes.</returns>
    private static bool IsBreakableDash(Rune rune) => rune.Value is 0x2D or 0x2010 or 0x2013 or 0x2014;

    /// <summary>
    ///     Emits the collected word characters as one piece and clears the buffer.
    /// </summary>
    /// <param name="word">The collected characters.</param>
    /// <param name="style">The style of the characters.</param>
    /// <param name="pieces">The list that receives the piece.</param>
    /// <param name="breakAfter">Whether a line may break after the piece.</param>
    private static void FlushWord(StringBuilder word, RunStyle style, List<Piece> pieces, bool breakAfter)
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
            pieces.Add(new Piece(PieceKind.Word, text, style, style.Measure(text), breakAfter));
            return;
        }

        // Small capitals: the pieces of one word stay one unbreakable chunk, a line may only break after the last one
        var parts = Layout.SmallCaps.Split(text, style);
        for (var i = 0; i < parts.Count; i++)
        {
            var (partText, partStyle) = parts[i];
            pieces.Add(new Piece(PieceKind.Word, partText, partStyle, partStyle.Measure(partText), breakAfter && i == parts.Count - 1));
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
            foreach (var piece in chunk)
            {
                var style = piece.Style!;
                if (piece.Picture is not null)
                {
                    // A picture is never split; it starts a new line when it does not fit the one it is on
                    if (_current.Count > 0 && _currentWidth + piece.Width > _width + Tolerance)
                    {
                        EndLine(forced: false);
                    }

                    _current.Add(piece);
                    _currentWidth += piece.Width;
                    continue;
                }

                var elements = StringInfo.GetTextElementEnumerator(piece.Text);
                while (elements.MoveNext())
                {
                    var element = (string)elements.Current;
                    var elementWidth = style.Measure(element);

                    // Start a new line when the element does not fit; an empty line takes it regardless
                    if (_current.Count > 0 && _currentWidth + elementWidth > _width + Tolerance)
                    {
                        EndLine(forced: false);
                    }

                    _current.Add(new Piece(PieceKind.Word, element, style, elementWidth, true));
                    _currentWidth += elementWidth;
                }
            }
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
                if (segments.Count > 0 && segments[^1].Style == style && piece.Picture is null && segments[^1].Picture is null)
                {
                    var last = segments[^1];
                    segments[^1] = last with { Text = last.Text + piece.Text, Width = last.Width + piece.Width };
                }
                else
                {
                    segments.Add(new LineSegment(piece.Text, style, piece.Width, piece.Picture));
                }
            }

            return new TextLine(segments, segments.Sum(segment => segment.Width), 0);
        }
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
