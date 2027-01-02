using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using DemaConsulting.Fonts;
using DemaConsulting.Fonts.Liberation;
using DemaConsulting.Fonts.Montserrat;
using DemaConsulting.Fonts.NotoEmoji;
using DemaConsulting.Fonts.NotoMath;
using DemaConsulting.Fonts.NotoSans;
using DemaConsulting.Fonts.NotoSymbols;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Theming;
using SourceFace = DemaConsulting.Fonts.FontFace;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     A stretch of a text that is measured and drawn with one face: the primary face where it has the glyphs, and the
///     face of the fallback chain that has the glyphs for the characters the primary face lacks.
/// </summary>
/// <param name="Face">The face of the run.</param>
/// <param name="Text">The text of the run; every character has a glyph in <paramref name="Face"/>.</param>
internal readonly record struct FaceRun(FontFace Face, string Text);

/// <summary>
///     One face of a font family (for example Liberation Sans bold italic), loaded and ready to measure text.
/// </summary>
/// <remarks>
///     <para>
///         The type exists so that layout code states what it needs (a family with a weight and slant) and measures
///         with one call, while the PDF font object that the renderer draws with stays reachable through
///         <see cref="Font"/>. Measuring and drawing both use the same font object and the same kerning setting (with
///         kerning, the pairs are PdfKit's own), so a measured width is exactly the width that is drawn.
///     </para>
///     <para>
///         A face that the library hands out for a request is a <em>primary</em> face: text in it can hold characters
///         that the face lacks. Such a character is drawn with another face of the fallback chain, so
///         <see cref="Runs"/> splits a text into the stretches of one face each (with
///         <see cref="GlyphFallback.SplitRuns"/>), and <see cref="Measure"/> and the renderer both go through those
///         stretches. Everything that measures a text with a face therefore agrees with what is drawn, and the line
///         breaker needs no knowledge of fallback: a word with a symbol in it is one word of one style whose width is
///         the sum of its stretches.
///     </para>
///     <para>
///         Instances are immutable and safe for concurrent use; <see cref="FontLibrary"/> hands out one shared
///         instance per face.
///     </para>
/// </remarks>
internal sealed class FontFace
{
    /// <summary>
    ///     The library that splits text for this face, or <see langword="null"/> for a face without fallback.
    /// </summary>
    private readonly FontLibrary? _library;

    /// <summary>
    ///     Which of the characters 0 to 255 the face has a glyph for, computed when first needed; a text of only these
    ///     characters needs no splitting.
    /// </summary>
    private readonly Lazy<bool[]> _latin;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FontFace"/> class.
    /// </summary>
    /// <param name="family">The family name. Must not be null.</param>
    /// <param name="bold">Whether this is the bold face of the family.</param>
    /// <param name="italic">Whether this is the italic face of the family.</param>
    /// <param name="font">The loaded font. Must not be null.</param>
    /// <param name="kerning">Whether the pair adjustments of the font are applied when measuring and drawing.</param>
    /// <param name="source">The face of the font package that the font was loaded from; <see langword="null"/> for a face without fallback.</param>
    /// <param name="library">
    ///     The library that finds the faces for the characters this face lacks; <see langword="null"/> for a face without
    ///     fallback (text in it is measured and drawn with this face alone).
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="family"/> or <paramref name="font"/> is null.</exception>
    public FontFace(string family, bool bold, bool italic, PdfEmbeddedFont font, bool kerning = false, SourceFace? source = null, FontLibrary? library = null)
        : this(family, FontWeight.Of(bold), italic, font, kerning, source, library)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="FontFace"/> class for a weight on the CSS scale.
    /// </summary>
    /// <param name="family">The family name, for example <c>Liberation Sans</c>. Must not be null.</param>
    /// <param name="weight">The weight that was asked for, on the scale of the CSS <c>font-weight</c> property (400 regular, 700 bold).</param>
    /// <param name="italic">Whether this is the italic face of the family.</param>
    /// <param name="font">The loaded font. Must not be null.</param>
    /// <param name="kerning">Whether the pair adjustments of the font are applied when measuring and drawing.</param>
    /// <param name="source">The face of the font package that the font was loaded from; <see langword="null"/> for a face without fallback.</param>
    /// <param name="library">
    ///     The library that finds the faces for the characters this face lacks; <see langword="null"/> for a face without
    ///     fallback (text in it is measured and drawn with this face alone).
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="family"/> or <paramref name="font"/> is null.</exception>
    public FontFace(string family, int weight, bool italic, PdfEmbeddedFont font, bool kerning = false, SourceFace? source = null, FontLibrary? library = null)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(font);

        Family = family;
        Weight = weight;
        Italic = italic;
        Font = font;
        Kerning = kerning;
        Source = source;
        _library = source is null ? null : library;
        _latin = new Lazy<bool[]>(() => CoverLatin(font), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    ///     Gets a value indicating whether the kerning pairs of the font are applied: the width of a word is then the
    ///     width that PdfKit measures with kerning, and drawing shows the word with PdfKit's kerning, so both come from
    ///     the same pairs.
    /// </summary>
    public bool Kerning { get; }

    /// <summary>
    ///     Gets the face of the font package that this face was loaded from, or <see langword="null"/> for a face that was
    ///     made without one.
    /// </summary>
    public SourceFace? Source { get; }

    /// <summary>
    ///     Splits a text into the pieces that are measured and drawn on their own: each maximal stretch of characters
    ///     other than the space, and each space.
    /// </summary>
    /// <remarks>
    ///     Kerning never reaches across a space, because layout measures words and spaces separately and justification
    ///     widens each space on its own; an adjustment across a space would make a line wider on the page than it was
    ///     measured. <see cref="Measure"/> and the renderer both go through these pieces, so they agree.
    /// </remarks>
    /// <param name="text">The text to split. Must not be null.</param>
    /// <returns>The pieces in order; a piece that is a single space is a space of the text.</returns>
    public static IReadOnlyList<string> Pieces(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var pieces = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != ' ')
            {
                continue;
            }

            // A stretch of other characters ends at the space, which is a piece of its own
            if (i > start)
            {
                pieces.Add(text[start..i]);
            }

            pieces.Add(" ");
            start = i + 1;
        }

        if (start < text.Length)
        {
            pieces.Add(text[start..]);
        }

        return pieces;
    }

    /// <summary>
    ///     Gets the family name, for example <c>Liberation Sans</c>.
    /// </summary>
    public string Family { get; }

    /// <summary>
    ///     Gets the weight that was asked for, on the scale of the CSS <c>font-weight</c> property (400 regular, 700 bold);
    ///     the face of the family that is drawn is the one nearest to it.
    /// </summary>
    public int Weight { get; }

    /// <summary>
    ///     Gets a value indicating whether the weight that was asked for counts as bold (600 or more).
    /// </summary>
    public bool Bold => Weight >= FontWeight.BoldThreshold;

    /// <summary>
    ///     Gets a value indicating whether this is the italic face of the family.
    /// </summary>
    public bool Italic { get; }

    /// <summary>
    ///     Gets the loaded font that the renderer draws with.
    /// </summary>
    public PdfEmbeddedFont Font { get; }

    /// <summary>
    ///     Splits a text into the stretches that are each measured and drawn with one face: this face where it has the
    ///     glyphs, and the face of the fallback chain for the characters it lacks.
    /// </summary>
    /// <remarks>
    ///     White space stays with this face where it has a glyph for it, so the width of a space never depends on the
    ///     neighbor; a space that this face lacks (a theme font may) is drawn with the first face of the fallback chain
    ///     that has it, so it keeps its advance. A combining mark or joiner stays with the character before it. A
    ///     character that no stretch's face has a glyph for is left out (layout replaces such characters before it
    ///     measures, see <see cref="MakeShowable"/>), so every character of a returned stretch can be drawn.
    /// </remarks>
    /// <param name="text">The text. Must not be null.</param>
    /// <returns>The stretches in order; empty for an empty text.</returns>
    public IReadOnlyList<FaceRun> Runs(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 0)
        {
            return [];
        }

        return _library is null || IsPlain(text) ? [new FaceRun(this, text)] : _library.Split(this, text);
    }

    /// <summary>
    ///     Measures the width of a text at a font size.
    /// </summary>
    /// <remarks>
    ///     With kerning on, each piece of the text (see <see cref="Pieces"/>) is measured by PdfKit with the kerning
    ///     pairs of the font, so the adjustments between the letters of a word are included and those across spaces are
    ///     not. The width of a text is then still the sum of the widths of its words and spaces, which line breaking
    ///     relies on, and the renderer draws every piece with PdfKit's kerning too, so a measured width is the width
    ///     that is drawn. A text with characters that another face draws is the sum of the widths of its stretches
    ///     (see <see cref="Runs"/>).
    /// </remarks>
    /// <param name="text">The text to measure; layout has made it showable (see <see cref="MakeShowable"/>).</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The advance width in points; 0 for an empty text.</returns>
    public double Measure(string text, double size) => MeasureWith(text, size, Kerning);

    /// <summary>
    ///     Measures the width of a text at a font size without kerning, as the text of a picture is measured.
    /// </summary>
    /// <param name="text">The text to measure; layout has made it showable (see <see cref="MakeShowable"/>).</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The advance width in points; 0 for an empty text.</returns>
    public double MeasureUnkerned(string text, double size) => MeasureWith(text, size, kerning: false);

    /// <summary>
    ///     Measures the width of a text at a font size, with or without kerning, as the sum of its stretches.
    /// </summary>
    /// <param name="text">The text to measure.</param>
    /// <param name="size">The font size in points.</param>
    /// <param name="kerning">Whether the pair adjustments of the fonts are applied.</param>
    /// <returns>The advance width in points; 0 for an empty text.</returns>
    private double MeasureWith(string text, double size, bool kerning)
    {
        if (_library is null || IsPlain(text))
        {
            return MeasureOwn(text, size, kerning);
        }

        return Runs(text).Sum(run => run.Face.MeasureOwn(run.Text, size, kerning));
    }

    /// <summary>
    ///     Gets the height of the tallest glyphs above the baseline at a font size.
    /// </summary>
    /// <param name="size">The font size in points.</param>
    /// <returns>The ascent in points; positive.</returns>
    public double Ascent(double size) => Font.Metrics.Ascent * size / 1000.0;

    /// <summary>
    ///     Gets the depth of the lowest glyphs below the baseline at a font size.
    /// </summary>
    /// <param name="size">The font size in points.</param>
    /// <returns>The descent in points; positive (the distance below the baseline).</returns>
    public double Descent(double size) => -Font.Metrics.Descent * size / 1000.0;

    /// <summary>
    ///     Computes the distance of the baseline from the top of a line box, centering the glyphs vertically in the box.
    /// </summary>
    /// <param name="size">The font size in points.</param>
    /// <param name="lineHeight">The height of the line box in points.</param>
    /// <returns>The distance of the baseline from the top of the line box; half the leading lies above the glyphs.</returns>
    public double BaselineOffset(double size, double lineHeight) =>
        ((lineHeight - (Ascent(size) + Descent(size))) / 2) + Ascent(size);

    /// <summary>
    ///     Determines whether this face itself has a glyph for a character (without the fallback chain).
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value of the character.</param>
    /// <returns><see langword="true"/> when the face can show the character; <see langword="false"/> otherwise.</returns>
    public bool CanShow(int codePoint) => Font.TryGetGlyphId(codePoint, out var glyph) && glyph != 0;

    /// <summary>
    ///     Makes a text safe to measure and draw: a character that neither this face nor any face of the fallback chain
    ///     has a glyph for is replaced by a question mark.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A character that no face can show would be drawn as an empty box and make the PDF file inaccessible. White
    ///         space that line breaking folds into spaces is left alone, because it is never drawn. A zero-width character
    ///         or selector that has nothing to show is dropped without a report, and so is a combining mark or
    ///         selector that follows a character that was replaced (it belongs to that character). A non-breaking space
    ///         that this face lacks stays when a face of the chain has it, and becomes an ordinary space otherwise.
    ///     </para>
    ///     <para>
    ///         Text that every character of is in this face is returned unchanged (the same string instance).
    ///     </para>
    /// </remarks>
    /// <param name="text">The text. Must not be null.</param>
    /// <param name="missing">
    ///     Optional collection that receives the Unicode scalar value of every character that no face has a glyph for,
    ///     once per occurrence; pass <see langword="null"/> when the caller does not need them.
    /// </param>
    /// <returns>The text that can be drawn.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public string MakeShowable(string text, ICollection<int>? missing = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (IsPlain(text))
        {
            return text;
        }

        return _library is null ? ShowableAlone(text, missing) : _library.MakeShowable(this, text, missing);
    }

    /// <summary>
    ///     Finds the characters of a text that no face has a glyph for.
    /// </summary>
    /// <param name="text">The text. Must not be null.</param>
    /// <returns>The Unicode scalar values of the characters that no face can show, in order of appearance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public IReadOnlyList<int> FindMissing(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var missing = new List<int>();
        if (!IsPlain(text))
        {
            _ = MakeShowable(text, missing);
        }

        return missing;
    }

    /// <summary>
    ///     Measures a text with this face alone.
    /// </summary>
    /// <param name="text">The text; every character has a glyph in this face.</param>
    /// <param name="size">The font size in points.</param>
    /// <param name="kerning">Whether the pair adjustments of the font are applied.</param>
    /// <returns>The advance width in points.</returns>
    private double MeasureOwn(string text, double size, bool kerning)
    {
        // Without kerning, or without a space, the text is one piece that PdfKit measures as it is
        if (!kerning || !text.Contains(' ', StringComparison.Ordinal))
        {
            return Font.MeasureWidth(text, size, kerning);
        }

        return Pieces(text).Sum(piece => Font.MeasureWidth(piece, size, kerning: true));
    }

    /// <summary>
    ///     Determines whether every character of a text is one of the characters 0 to 255 that this face has a glyph for,
    ///     so that the text is one stretch of this face.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text needs no splitting.</returns>
    private bool IsPlain(string text)
    {
        var latin = _latin.Value;
        foreach (var character in text)
        {
            if (character >= latin.Length || !latin[character])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Replaces the characters that this face lacks by a question mark, for a face without fallback.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="missing">Receives the characters that were replaced, or is <see langword="null"/>.</param>
    /// <returns>The text with every character that the face cannot show replaced.</returns>
    private string ShowableAlone(string text, ICollection<int>? missing)
    {
        var result = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (FontLibrary.IsBreakingWhitespace(rune) || CanShow(rune.Value))
            {
                result.Append(rune);
            }
            else if (GlyphFallback.NeedsGlyph(rune.Value))
            {
                result.Append('?');
                missing?.Add(rune.Value);
            }
        }

        return result.ToString();
    }

    /// <summary>
    ///     Finds which of the characters 0 to 255 a font has a glyph for.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <returns>For each character, whether the font maps it to a glyph.</returns>
    private static bool[] CoverLatin(PdfEmbeddedFont font)
    {
        var covered = new bool[256];
        for (var i = 0; i < covered.Length; i++)
        {
            covered[i] = font.TryGetGlyphId(i, out var glyph) && glyph != 0;
        }

        return covered;
    }
}

/// <summary>
///     The fonts PrintMark draws with: the faces of the font packages (Liberation, Noto Sans, Noto Sans Math, Noto Sans
///     Symbols and Symbols 2, Noto Emoji, and Montserrat) and the custom faces of the theme, loaded for the PDF writer. It hands out
///     the face for a family and style, finds the face for each character a face lacks, and makes text safe to draw
///     with a face.
/// </summary>
/// <remarks>
///     <para>
///         The library exists so that the output never depends on fonts installed on the machine that compiles it (unless
///         the caller opts in, see below) and so
///         that nothing but this class knows where the font files live. Faces load on first use and are then shared, so
///         a document pays only for the faces it uses and repeated requests give the same instance. A family is found
///         by a <see cref="FontResolver"/> over the standard fallback chain, with the custom faces of the theme as
///         additional faces (they win over a bundled family of the same name), common names such as Arial mapped to the
///         bundled families, and no system fonts. The chain also supplies each character that the chosen face lacks, so
///         check marks, arrows, mathematical symbols, and emoji are drawn instead of left out.
///     </para>
///     <para>
///         <b>Theme fallback fonts</b> (<c>typography.fallback-fonts</c>) extend the chain of one library: the bundled
///         fonts come first, then the listed custom families of the theme (each family is one stage, in the order of the
///         theme, and the face of the weight and slant that match the text best is used), then the installed fonts when
///         they are on, and then the question mark. A theme font therefore draws only the characters that no bundled
///         font has, and the Latin text keeps the font of its style. The fonts are read through the resolver of the theme,
///         so the output is the same on every machine. The same library serves body text, tables, headers and footers,
///         mathematics, and the text of pictures, so the one chain covers them all.
///     </para>
///     <para>
///         <b>Host fallback fonts</b> (<see cref="CompileOptions.FallbackFonts"/>) come next: after the fonts of the theme
///         and before the installed fonts, one stage for each family that the font files declare, in list order. They are
///         bytes that the host gave, so the content scope never reads them, and their faces are relabeled
///         <c>host-fallback: family</c> and held apart from the families of the theme (<see cref="CustomFonts.HostFallbackFaces"/>):
///         no name selects one, and one can never join the stage of a bundled or theme family. The output is the same on
///         every machine, like that of the fonts of the theme. <b>Deferred: #82</b> (CanvasNet#331): the text of a picture
///         that is drawn as pixels does not use this chain yet; when CanvasNet accepts fonts of the caller, the chain
///         (<see cref="FallbackChain"/>) is what it is given.
///     </para>
///     <para>
///         A character that no face of the chain has would be drawn as an empty box and make the PDF file inaccessible,
///         so <see cref="FontFace.MakeShowable"/> replaces it with a question mark before the text is measured or drawn,
///         and reports what it replaced so that the caller can warn the author.
///     </para>
///     <para>
///         <b>Installed fonts are opt-in.</b> A library made with a <see cref="SystemFonts"/> (the compiler does that only
///         for <see cref="CompileOptions.UseSystemFonts"/>) uses an installed face as the last resort for a character that
///         no face of the chain has: the faces of the chain (and the custom faces of the theme, which are primary faces)
///         decide everything they cover, and an installed face is asked only for the rest, so the output for text that
///         the bundled fonts cover is the same with and without the option. Only a face that may be embedded and that
///         PdfKit can load is used; the choice (the first family in a stable order that has the character, and in it the
///         face of the weight and slant that match the text best) is the same for the same machine. Each installed face
///         that was used is reported by <see cref="SystemFontReport"/>. A library without a <see cref="SystemFonts"/>
///         never looks at an installed font.
///     </para>
///     <para>
///         <b>A face that the family lacks.</b> A request for a weight or slant that the family has no face of is answered
///         with the nearest face (see <see cref="Resolve(string, int, bool)"/>), and <see cref="FaceFallbackReport"/> reports
///         it once for each family, requested weight, and requested slant. Only a request of a theme style counts
///         (<see cref="Resolve(string, int, bool)"/>): the text of a picture (<see cref="ResolveList(string, int, bool)"/>)
///         is answered with the nearest face as CSS Fonts Level 4 defines and is never reported, and a character that a face
///         lacks and another family of the chain draws is a fallback of the chain, not a missing face.
///     </para>
///     <para>
///         Thread safety: all members are safe for concurrent use. <see cref="Default"/> is a process-wide instance;
///         fonts are immutable, so sharing it between compilations is safe.
///     </para>
/// </remarks>
internal sealed class FontLibrary
{
    /// <summary>
    ///     The standard fallback chain: Liberation, Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, and
    ///     Noto Emoji, in the fixed order that the font package defines, and Montserrat as the last stage (it is not a
    ///     standard stage, so the chain appends it after the standard ones; it has no character that an earlier stage
    ///     lacks, so it never changes which face draws a character, and it makes <c>font: Montserrat</c> a bundled
    ///     family).
    /// </summary>
    private static readonly FontFallbackChain StandardChain = FontFallbackChain.CreateStandard(
        LiberationFonts.Collection,
        NotoSansFonts.Collection,
        NotoMathFonts.Collection,
        NotoSymbolsFonts.Collection,
        NotoEmojiFonts.Collection,
        MontserratFonts.Collection);

    /// <summary>
    ///     The resolver of a library without custom faces; it is shared because its requests are cached and it is
    ///     thread safe.
    /// </summary>
    private static readonly FontResolver BundledResolver = CreateResolver([]);

    /// <summary>
    ///     The PDF fonts of the faces of the font packages, shared by every library so that a face is parsed once per
    ///     process.
    /// </summary>
    private static readonly ConcurrentDictionary<SourceFace, Lazy<PdfEmbeddedFont>> SharedFonts = new();

    /// <summary>
    ///     The names of the bundled families as a read-only view, so that no caller can change the shared array.
    /// </summary>
    private static readonly IReadOnlyList<string> BundledFamilyView = Array.AsReadOnly(
        StandardChain.Faces.Select(face => face.Family).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

    /// <summary>
    ///     The primary faces already wrapped, by font face, requested family, bold, and italic.
    /// </summary>
    private readonly ConcurrentDictionary<(SourceFace Face, string Family, int Weight, bool Italic), FontFace> _primary = new();

    /// <summary>
    ///     The faces that draw the characters another face lacks, already wrapped, by font face.
    /// </summary>
    private readonly ConcurrentDictionary<SourceFace, FontFace> _fallback = new();

    /// <summary>
    ///     The custom fonts of the theme.
    /// </summary>
    private readonly CustomFonts _customFonts;

    /// <summary>
    ///     The resolver of the families.
    /// </summary>
    private readonly FontResolver _resolver;

    /// <summary>
    ///     The fallback chain of this library: the standard chain, then the theme's fallback fonts (one stage for each
    ///     family, in the order of the theme), then the host's fallback fonts (one stage for each declared family), and no
    ///     installed font (those come last, after the chain, see
    ///     <see cref="ChooseSystemFace"/>).
    /// </summary>
    private readonly FontFallbackChain _chain;

    /// <summary>
    ///     Whether the faces of this library apply kerning.
    /// </summary>
    private readonly bool _kerning;

    /// <summary>
    ///     The installed fonts that draw a character that no other face has, or <see langword="null"/> when the library
    ///     never uses an installed font.
    /// </summary>
    private readonly SystemFonts? _systemFonts;

    /// <summary>
    ///     The installed face chosen for a character, by the weight and slant of the text and the character; the value is
    ///     <see langword="null"/> when no usable installed face has the character.
    /// </summary>
    private readonly ConcurrentDictionary<(int Weight, bool Italic, int CodePoint), SourceFace?> _systemChoices = new();

    /// <summary>
    ///     The installed faces that PdfKit could not load (a format or a license that it refuses); they are skipped.
    /// </summary>
    private readonly ConcurrentDictionary<SourceFace, byte> _unusableSystemFaces = new();

    /// <summary>
    ///     The installed faces that were used, each with the characters it was used for.
    /// </summary>
    private readonly ConcurrentDictionary<SourceFace, ConcurrentDictionary<int, byte>> _usedSystemFaces = new();

    /// <summary>
    ///     The requests for a face that the family does not have, by the resolved family and the weight and slant that were
    ///     asked for; the value is the weight and slant of the face that is drawn instead.
    /// </summary>
    private readonly ConcurrentDictionary<(string Family, int Weight, bool Italic), (int UsedWeight, bool UsedItalic)> _unavailable = new();

    /// <summary>
    ///     The faces that the styles of the theme ask for, with the place of each in the theme file, or
    ///     <see langword="null"/> when the library does not know the theme (the report then names no place).
    /// </summary>
    private readonly FaceOrigins? _origins;

    /// <summary>
    ///     The styles of the theme by the family, weight, and slant that the library resolved, built when a report first
    ///     needs it (every request has been made by then), or <see langword="null"/> without <see cref="_origins"/>.
    /// </summary>
    private readonly Lazy<FaceOriginIndex?> _originIndex;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FontLibrary"/> class with all faces registered but none loaded
    ///     yet.
    /// </summary>
    /// <param name="kerning">Whether the faces apply the kerning pairs of the font when measuring and drawing.</param>
    /// <param name="custom">The custom font families of the theme, or <see langword="null"/> for none.</param>
    /// <param name="systemFonts">
    ///     The installed fonts to use as the last resort for a character that no other face has, or <see langword="null"/>
    ///     (the default) to never use an installed font.
    /// </param>
    /// <param name="fallbackFamilies">
    ///     The names of the custom families of the theme that draw the characters that no bundled face has, in order, or
    ///     <see langword="null"/> for none. They come after the bundled fonts and before the installed fonts, so only
    ///     the characters that nothing before them has are drawn with them. A name that is not a usable custom family
    ///     contributes nothing.
    /// </param>
    /// <param name="faceOrigins">
    ///     The faces that the styles of the theme ask for and where, so that the report of a face that a family lacks names
    ///     the style, or <see langword="null"/> (the default) for a report without a place.
    /// </param>
    public FontLibrary(bool kerning = false, CustomFonts? custom = null, SystemFonts? systemFonts = null, IReadOnlyList<string>? fallbackFamilies = null, FaceOrigins? faceOrigins = null)
    {
        _kerning = kerning;
        _customFonts = custom ?? CustomFonts.None;
        _systemFonts = systemFonts;
        _origins = faceOrigins;
        _resolver = _customFonts.Faces.Count == 0 ? BundledResolver : CreateResolver(_customFonts.Faces);
        var fallbackFaces = fallbackFamilies is { Count: > 0 } ? _customFonts.FacesOf(fallbackFamilies) : [];
        HasThemeFallbackFonts = fallbackFaces.Count > 0;
        HasHostFallbackFonts = _customFonts.HostFallbackFaces.Count > 0;

        // The order of the chain: the bundled fonts, the fallback fonts of the theme, then the fonts of the host (each family
        // of the host is a stage of its own), so the content chooses before the host and both before the machine
        var chain = HasThemeFallbackFonts ? StandardChain.Append(fallbackFaces) : StandardChain;
        _chain = HasHostFallbackFonts ? chain.Append(_customFonts.HostFallbackFaces) : chain;
        _originIndex = new Lazy<FaceOriginIndex?>(CreateOriginIndex, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    ///     Gets the fallback chain of this library: the standard chain, then the fallback fonts of the theme, then the
    ///     fallback fonts of the host, and no installed font.
    /// </summary>
    /// <remarks>
    ///     The one chain that draws the text of the document, so that whoever else has to draw text the same way (the text
    ///     of a picture drawn as pixels) can ask it for the faces to try (<see cref="FontFallbackChain.GetCandidates(bool, bool, int, bool)"/>).
    /// </remarks>
    internal FontFallbackChain FallbackChain => _chain;

    /// <summary>
    ///     Gets a value indicating whether the host gave fallback fonts that are usable, so that they come after the
    ///     fallback fonts of the theme in the fallback chain of this library.
    /// </summary>
    public bool HasHostFallbackFonts { get; }

    /// <summary>
    ///     Gets a value indicating whether the theme names fallback fonts that are usable, so that they come after the
    ///     bundled fonts in the fallback chain of this library.
    /// </summary>
    public bool HasThemeFallbackFonts { get; }

    /// <summary>
    ///     Gets a value indicating whether this library uses installed fonts as the last resort.
    /// </summary>
    public bool UsesSystemFonts => _systemFonts is not null;

    /// <summary>
    ///     Gets the process-wide library, which keeps the loaded faces for the life of the process.
    /// </summary>
    public static FontLibrary Default { get; } = new();

    /// <summary>
    ///     Gets the names of the bundled families (the families of the standard fallback chain).
    /// </summary>
    public static IReadOnlyList<string> BundledFamilies => BundledFamilyView;

    /// <summary>
    ///     Determines whether a character is white space that layout turns into an ordinary space, so that it needs no
    ///     glyph of its own.
    /// </summary>
    /// <remarks>
    ///     Non-breaking spaces are not included: they keep words together and are drawn with their own glyph.
    /// </remarks>
    /// <param name="rune">The character to test.</param>
    /// <returns><see langword="true"/> for white space that line breaking folds into a space.</returns>
    public static bool IsBreakingWhitespace(Rune rune) =>
        Rune.IsWhiteSpace(rune) && rune.Value is not (0xA0 or 0x2007 or 0x202F);

    /// <summary>
    ///     Gets the face of a family in a weight and slant.
    /// </summary>
    /// <param name="family">
    ///     The family name: a bundled family (Liberation Sans, Serif, or Mono, Noto Sans, Montserrat, and so on), a custom family of
    ///     the theme, or a common name for a bundled family such as <c>Arial</c>; the comparison ignores case.
    /// </param>
    /// <param name="bold"><see langword="true"/> for the bold face.</param>
    /// <param name="italic"><see langword="true"/> for the italic face.</param>
    /// <returns>The shared face; the same instance for the same arguments. A family of the theme that could not be loaded gives the bundled sans-serif face of the same weight and slant.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="family"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="family"/> is neither a bundled family, a custom family, nor a family whose fonts failed to load.</exception>
    public FontFace Resolve(string family, bool bold, bool italic) => Resolve(family, FontWeight.Of(bold), italic);

    /// <summary>
    ///     Gets the face of a family in a weight and slant.
    /// </summary>
    /// <param name="family">
    ///     The family name: a bundled family, a custom family of the theme, or a common name for a bundled family such as
    ///     <c>Arial</c>; the comparison ignores case.
    /// </param>
    /// <param name="weight">The weight on the scale of the CSS <c>font-weight</c> property, 1 to 1000 (400 regular, 700 bold).</param>
    /// <param name="italic"><see langword="true"/> for the italic face.</param>
    /// <returns>
    ///     The shared face; the same instance for the same arguments, and for the bool overload with 700 or 400. The face
    ///     of the family is the one nearest to the weight by the matching of CSS Fonts Level 4 (the slant first, then the
    ///     weight), so a family that has no face of the weight gives the nearest one. A family of the theme that could not
    ///     be loaded gives the bundled sans-serif face.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="family"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="weight"/> is less than 1 or more than 1000.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="family"/> is neither a bundled family, a custom family, nor a family whose fonts failed to load.</exception>
    public FontFace Resolve(string family, int weight, bool italic)
    {
        ArgumentNullException.ThrowIfNull(family);

        // A family of the theme whose fonts could not be used (already reported when they were loaded) is drawn with
        // the bundled sans-serif face, so that one bad font file does not stop the document
        var unusable = _customFonts.IsUnusable(family);
        var request = unusable ? BuiltInTheme.SansFamily : family;
        var resolved = _resolver.Resolve(Quote(request), weight, italic, out var failure);
        if (failure is not null)
        {
            throw new ArgumentException($"'{family}' is not a bundled font family.", nameof(family));
        }

        // The bundled face of an unusable family is no answer to what the author asked for, and the unusable family was
        // reported when its fonts were loaded, so it is not reported again as a missing face
        return Wrap(resolved, weight, italic, report: !unusable);
    }

    /// <summary>
    ///     Gets the face for a CSS <c>font-family</c> list in a weight and slant, as the text of a picture asks for it.
    /// </summary>
    /// <param name="familyList">The list as written, for example <c>"Segoe UI", Arial, sans-serif</c>; may be empty.</param>
    /// <param name="bold"><see langword="true"/> for the bold face.</param>
    /// <param name="italic"><see langword="true"/> for the italic face.</param>
    /// <returns>
    ///     The face of the first family of the list that is found (a custom family of the theme, a bundled family, or a
    ///     common name mapped to one), or the bundled sans-serif face when none is.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="familyList"/> is null.</exception>
    public FontFace ResolveList(string familyList, bool bold, bool italic) => ResolveList(familyList, FontWeight.Of(bold), italic);

    /// <summary>
    ///     Gets the face for a CSS <c>font-family</c> list in a weight and slant, as the text of a picture asks for it.
    /// </summary>
    /// <param name="familyList">The list as written, for example <c>"Segoe UI", Arial, sans-serif</c>; may be empty.</param>
    /// <param name="weight">The weight on the scale of the CSS <c>font-weight</c> property, 1 to 1000 (400 regular, 700 bold).</param>
    /// <param name="italic"><see langword="true"/> for the italic face.</param>
    /// <returns>
    ///     The face of the first family of the list that is found (a custom family of the theme, a bundled family, or a
    ///     common name mapped to one), or the bundled sans-serif face when none is; within the family the face nearest to
    ///     the weight. The request is never reported as a face that the family lacks (<see cref="FaceFallbackReport"/>): the
    ///     text of a picture asks as CSS does, and CSS Fonts Level 4 defines the nearest face as the answer.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="familyList"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="weight"/> is less than 1 or more than 1000.</exception>
    public FontFace ResolveList(string familyList, int weight, bool italic)
    {
        ArgumentNullException.ThrowIfNull(familyList);

        return Wrap(_resolver.Resolve(familyList, weight, italic, out _), weight, italic, report: false);
    }

    /// <summary>
    ///     Splits a text into the stretches that a primary face and the fallback chain draw: used by
    ///     <see cref="FontFace.Runs"/>.
    /// </summary>
    /// <param name="primary">The primary face. Must have a source face.</param>
    /// <param name="text">The text.</param>
    /// <returns>The stretches in order; every character of a stretch has a glyph in its face.</returns>
    internal IReadOnlyList<FaceRun> Split(FontFace primary, string text)
    {
        var stretches = new List<(FontFace Face, StringBuilder Text)>();
        foreach (var run in GlyphFallback.SplitRuns(primary.Source!, text, _chain))
        {
            var face = run.Face.Equals(primary.Source) ? primary : FallbackFace(run.Face);
            foreach (var rune in text.Substring(run.Start, run.Length).EnumerateRunes())
            {
                // A character that the face has no glyph for is left out (nothing is drawn as an empty box), except white
                // space: its advance is part of the text, so a space that the face lacks (a theme font may) is drawn with the
                // first face of the chain that has it, in the same stretch structure that measured it. When installed fonts
                // are on, a character that nothing else has is drawn with the installed face chosen for it (the last resort)
                var drawn = face.CanShow(rune.Value) ? face : SpaceFace(primary, rune) ?? SystemFace(primary, rune);
                if (drawn is null)
                {
                    continue;
                }

                // Neighbors of one face are one stretch, so that the face is set once and kerning reaches across the join
                if (stretches.Count == 0 || !ReferenceEquals(stretches[^1].Face, drawn))
                {
                    stretches.Add((drawn, new StringBuilder()));
                }

                stretches[^1].Text.Append(rune);
            }
        }

        return [.. stretches.Select(stretch => new FaceRun(stretch.Face, stretch.Text.ToString()))];
    }

    /// <summary>
    ///     Gets the face that draws a character that neither the face of its stretch nor the chain has, when installed fonts
    ///     are on, and records that the installed face was used.
    /// </summary>
    /// <param name="primary">The primary face of the text.</param>
    /// <param name="rune">The character.</param>
    /// <returns>
    ///     The face of an installed font that has the character; <see langword="null"/> when installed fonts are off, the
    ///     character needs no glyph (white space, an invisible character), or no usable installed font has it.
    /// </returns>
    private FontFace? SystemFace(FontFace primary, Rune rune)
    {
        if (ChooseSystemFace(primary, rune.Value) is not { } source)
        {
            return null;
        }

        _usedSystemFaces.GetOrAdd(source, _ => new ConcurrentDictionary<int, byte>())[rune.Value] = 0;
        return FallbackFace(source);
    }

    /// <summary>
    ///     Chooses the installed face that draws a character that nothing else has.
    /// </summary>
    /// <remarks>
    ///     The families are tried in the stable order of <see cref="SystemFonts.Faces"/>; the first family with a usable face
    ///     that has the character wins, and in it the face whose weight and slant differ least from those of the text (a
    ///     bold request prefers a bold face, an upright request an upright face; the first of equals wins). A face that
    ///     PdfKit cannot load (an outline format or an embedding license that it refuses) is skipped, so a character that
    ///     only such a face has stays missing instead of failing the compilation.
    /// </remarks>
    /// <param name="primary">The primary face of the text, whose weight and slant the installed face should match.</param>
    /// <param name="codePoint">The Unicode scalar value of the character.</param>
    /// <returns>The face; <see langword="null"/> when installed fonts are off, the character needs no glyph, or no usable face has it.</returns>
    private SourceFace? ChooseSystemFace(FontFace primary, int codePoint)
    {
        if (_systemFonts is null || !GlyphFallback.NeedsGlyph(codePoint))
        {
            return null;
        }

        return _systemChoices.GetOrAdd((primary.Weight, primary.Italic, codePoint), key =>
            _systemFonts.Faces

                // GroupBy keeps the families in the order of their first face, and the faces of a family in order; the
                // character is looked up lazily, so the faces of the families after the winning one are never read
                .GroupBy(face => face.Family, StringComparer.OrdinalIgnoreCase)

                // OrderBy is stable, so of two faces that match equally well the earlier one in the stable order wins
                .SelectMany(family => family
                    .Where(face => !_unusableSystemFaces.ContainsKey(face) && face.Covers(key.CodePoint))
                    .OrderBy(face => (face.IsBold == key.Weight >= FontWeight.BoldThreshold ? 0 : 2) + (face.IsItalic == key.Italic ? 0 : 1)))
                .FirstOrDefault(face => CanLoadSystemFace(face, key.CodePoint)));
    }

    /// <summary>
    ///     Determines whether an installed face loads in PdfKit and has a glyph for a character.
    /// </summary>
    /// <param name="face">The installed face.</param>
    /// <param name="codePoint">The character.</param>
    /// <returns>
    ///     <see langword="true"/> when the face is usable for the character; a face that fails to load is remembered as
    ///     unusable and gives <see langword="false"/> for every character.
    /// </returns>
    private bool CanLoadSystemFace(SourceFace face, int codePoint)
    {
        try
        {
            return PdfFontOf(face).TryGetGlyphId(codePoint, out var glyph) && glyph != 0;
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfUnsupportedFeatureException or PdfFontLicenseException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _unusableSystemFaces[face] = 0;
            return false;
        }
    }

    /// <summary>
    ///     Reports the installed fonts that were used, one note for each, so that a document whose output depends on the
    ///     machine says so.
    /// </summary>
    /// <remarks>
    ///     Call it after the layout and the rendering, when every face that is used has been asked for. The notes are in
    ///     the order of the family, the file name, and the index in the file, and the characters of a note are in order of
    ///     their code points, so the same input on the same machine gives the same notes.
    /// </remarks>
    /// <returns>One <see cref="DiagnosticCodes.SystemFontUsed"/> (Info) for each used installed face; empty when none was used.</returns>
    public IReadOnlyList<Diagnostic> SystemFontReport()
    {
        const int Shown = 8;
        var notes = new List<Diagnostic>();
        foreach (var used in _usedSystemFaces
            .OrderBy(entry => entry.Key.Family, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Key.Family, StringComparer.Ordinal)
            .ThenBy(entry => entry.Key.FileName, StringComparer.Ordinal)
            .ThenBy(entry => entry.Key.FaceIndex))
        {
            var characters = used.Value.Keys.Order().ToList();
            var named = string.Join(", ", characters.Take(Shown).Select(codePoint => $"U+{codePoint.ToString("X4", CultureInfo.InvariantCulture)}"));
            var more = characters.Count > Shown ? $" and {characters.Count - Shown} more" : string.Empty;
            var file = used.Key.FaceIndex > 0 ? $"{used.Key.FileName}, face {used.Key.FaceIndex}" : used.Key.FileName;
            notes.Add(new Diagnostic(
                DiagnosticSeverity.Info,
                DiagnosticCodes.SystemFontUsed,
                $"The installed font '{used.Key.Family}' (file '{file}') draws {characters.Count} character(s) that no bundled or theme font has: {named}{more}. "
                    + "The document now depends on the fonts installed on this machine; a machine without this font shows these characters as '?' (PM0035).",
                null,
                null));
        }

        return notes;
    }

    /// <summary>
    ///     Finds the face that draws a white space character that the face of its stretch has no glyph for.
    /// </summary>
    /// <param name="primary">The primary face of the text.</param>
    /// <param name="rune">The character.</param>
    /// <returns>
    ///     The first face of the fallback chain, in the order for the primary face, that has a glyph for the white space
    ///     character; <see langword="null"/> when the character is not white space or no face has it.
    /// </returns>
    private FontFace? SpaceFace(FontFace primary, Rune rune)
    {
        if (!Rune.IsWhiteSpace(rune))
        {
            return null;
        }

        var source = _chain.GetCandidates(primary.Source!).FirstOrDefault(candidate => candidate.Covers(rune.Value));
        return source is null ? null : FallbackFace(source);
    }

    /// <summary>
    ///     Replaces the characters that no face of the chain has a glyph for by a question mark; see
    ///     <see cref="FontFace.MakeShowable"/>.
    /// </summary>
    /// <param name="primary">The primary face. Must have a source face.</param>
    /// <param name="text">The text.</param>
    /// <param name="missing">Receives the characters that were replaced, or is <see langword="null"/>.</param>
    /// <returns>The text that can be drawn.</returns>
    internal string MakeShowable(FontFace primary, string text, ICollection<int>? missing)
    {
        var result = new StringBuilder(text.Length);

        // Whether the character before is drawn text that a mark can belong to (not white space, not the start of the text)
        var afterBase = false;
        foreach (var run in GlyphFallback.SplitRuns(primary.Source!, text, _chain))
        {
            var face = run.Face;
            var afterMissing = false;
            foreach (var rune in text.Substring(run.Start, run.Length).EnumerateRunes())
            {
                var codePoint = rune.Value;

                // A mark, joiner, or selector of a character that was replaced goes with that character, even when the
                // face has a glyph of its own for it
                if (afterMissing && IsJoined(codePoint))
                {
                    continue;
                }

                if (IsBreakingWhitespace(rune) || face.Covers(codePoint))
                {
                    // White space that layout folds into spaces is never drawn, so it needs no glyph of its own
                    result.Append(rune);
                    afterMissing = false;
                    afterBase = !Rune.IsWhiteSpace(rune);
                }
                else if (ChooseSystemFace(primary, codePoint) is not null)
                {
                    // The last resort: an installed font has the character (only when installed fonts are on)
                    result.Append(rune);
                    afterMissing = false;
                    afterBase = true;
                }
                else if (!GlyphFallback.NeedsGlyph(codePoint))
                {
                    // Nothing to show: an invisible character is dropped. White space that this face lacks (a non-breaking
                    // space) is kept when a face of the chain has it (it is drawn with that face), and becomes an ordinary
                    // space when no face does
                    if (Rune.IsWhiteSpace(rune))
                    {
                        result.Append(_chain.GetCandidates(primary.Source!).Any(candidate => candidate.Covers(codePoint)) ? rune : new Rune(' '));
                        afterBase = false;
                    }
                }
                else if (IsJoined(codePoint) && afterBase)
                {
                    // A visible mark that the face of its character lacks cannot be drawn on that character
                    missing?.Add(codePoint);
                }
                else
                {
                    // A character that no face has, or a mark with no character to belong to (at the start of the text or
                    // after white space): shown as a question mark, like any other missing glyph
                    result.Append('?');
                    missing?.Add(codePoint);
                    afterMissing = true;
                    afterBase = true;
                }
            }
        }

        var shown = result.ToString();
        return string.Equals(shown, text, StringComparison.Ordinal) ? text : shown;
    }

    /// <summary>
    ///     Determines whether a character is visually part of the character before it: a combining mark, an emoji
    ///     modifier, a joiner, or a selector.
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value.</param>
    /// <returns><see langword="true"/> for a character that stays with the one before it.</returns>
    private static bool IsJoined(int codePoint)
    {
        if (GlyphFallback.IsIgnorable(codePoint) || codePoint is >= 0x1F3FB and <= 0x1F3FF)
        {
            return true;
        }

        return CharUnicodeInfo.GetUnicodeCategory(codePoint) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpacingCombiningMark;
    }

    /// <summary>
    ///     Creates the resolver of a library.
    /// </summary>
    /// <param name="additional">The custom faces of the theme, which win over a bundled family of the same name.</param>
    /// <returns>The resolver, over the standard chain, with common names mapped to the bundled families and no system fonts.</returns>
    private static FontResolver CreateResolver(IReadOnlyList<SourceFace> additional) =>
        new(StandardChain, new FontResolverOptions
        {
            AdditionalFaces = additional,
            MapCommonAliasesToBundled = true,
            UseSystemFonts = false
        });

    /// <summary>
    ///     Writes a family name as a one-family CSS list, quoted when it holds a character that the list syntax uses.
    /// </summary>
    /// <param name="family">The family name.</param>
    /// <returns>The list text.</returns>
    private static string Quote(string family) =>
        family.AsSpan().IndexOfAny(",\"'\\") < 0 ? family : $"\"{family.Replace("\\", string.Empty, StringComparison.Ordinal).Replace("\"", string.Empty, StringComparison.Ordinal)}\"";

    /// <summary>
    ///     Wraps the face that a request resolved to, once for each request of the same family, weight, and slant, and notes
    ///     a request that the family could only answer with another face.
    /// </summary>
    /// <remarks>
    ///     Every request for a face of a family that a theme style makes (text of any kind, a layer, a table) passes through
    ///     here with <paramref name="report"/> on, so this is the one place that sees a substitution of a theme. A request
    ///     is substituted when the face that was found has another weight or slant than the request: the requested weight
    ///     is compared with the real weight of the face, so a request that a face satisfies exactly is never noted,
    ///     whichever way it was written. The text of a picture asks with <paramref name="report"/> off: CSS Fonts Level 4
    ///     defines the nearest face as the answer for such text, so it is no finding. A character that the face lacks and
    ///     that another family of the chain draws is not a request for a face and never reaches this method.
    /// </remarks>
    /// <param name="resolved">The resolved font.</param>
    /// <param name="weight">The weight that was asked for.</param>
    /// <param name="italic">The slant that was asked for.</param>
    /// <param name="report">
    ///     Whether a substitution is noted; <see langword="false"/> for the text of a picture and for the stand-in of a
    ///     family that could not be loaded.
    /// </param>
    /// <returns>The shared primary face.</returns>
    private FontFace Wrap(ResolvedFont resolved, int weight, bool italic, bool report = true)
    {
        // Noted on every request (a dictionary lookup only for a substitution), not in the factory below: one wrapped face
        // serves the request of an unusable family too, and the first request must not decide whether the others are noted
        if (report && (resolved.Weight != weight || resolved.Italic != italic))
        {
            _unavailable.TryAdd((resolved.Family, weight, italic), (resolved.Weight, resolved.Italic));
        }

        // The weight and slant that were asked for are kept in the key, so one font used for two requests is wrapped twice
        return _primary.GetOrAdd(
            (resolved.Face, resolved.Family, weight, italic),
            key => new FontFace(key.Family, key.Weight, key.Italic, PdfFontOf(key.Face), _kerning, key.Face, this));
    }

    /// <summary>
    ///     Reports the requests for a face that the family does not have, one warning for each family, requested weight,
    ///     and requested slant, so that a document that is not drawn as designed says so.
    /// </summary>
    /// <remarks>
    ///     Call it after the layout and the rendering, when every face has been asked for. The warnings are in the order of
    ///     the family, the weight, and the slant (upright first), so the same input gives the same warnings. A library that
    ///     knows the styles of its theme (<c>faceOrigins</c> of the constructor) names the style that asked in the message
    ///     (theme file, style, and key) and gives the theme file and the line of the key as the source and line of the
    ///     diagnostic; the style is found from the family, weight, and slant alone (see <see cref="FaceOriginIndex"/>), so
    ///     the place does not depend on which request came first. A request that no style of the theme states (for example
    ///     inline code, or a style that a theme file does not set) is reported without a place.
    /// </remarks>
    /// <returns>One <see cref="DiagnosticCodes.FaceNotAvailable"/> (Warning) for each request that was substituted; empty when none was.</returns>
    public IReadOnlyList<Diagnostic> FaceFallbackReport()
    {
        var index = _originIndex.Value;
        return
        [.. _unavailable
            .OrderBy(entry => entry.Key.Family, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Key.Family, StringComparer.Ordinal)
            .ThenBy(entry => entry.Key.Weight)
            .ThenBy(entry => entry.Key.Italic)
            .Select(entry =>
            {
                var found = index?.Find(entry.Key.Family, entry.Key.Weight, entry.Key.Italic);
                var place = found is { } known ? $" ({known.Origin.Describe(known.Derived)})" : string.Empty;
                return new Diagnostic(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.FaceNotAvailable,
                    $"The font '{entry.Key.Family}' has no {FontWeight.FaceName(entry.Key.Weight, entry.Key.Italic)} face; its {FontWeight.FaceName(entry.Value.UsedWeight, entry.Value.UsedItalic)} face is used instead{place}. "
                        + "Choose a weight and style that the family has, or declare the face under 'fonts'.",
                    found?.Origin.Source,
                    found?.Origin.Line);
            })];
    }

    /// <summary>
    ///     Builds the index of the styles of the theme by the family that the library resolves each name to.
    /// </summary>
    /// <returns>The index, or <see langword="null"/> when the library does not know the styles of its theme.</returns>
    private FaceOriginIndex? CreateOriginIndex() =>
        _origins is null
            ? null
            : new FaceOriginIndex(
                _origins.Asks,
                name =>
                {
                    // A family that could not be loaded was reported when it was loaded and is never reported as a missing face
                    if (_customFonts.IsUnusable(name))
                    {
                        return null;
                    }

                    var resolved = _resolver.Resolve(Quote(name), FontWeight.Regular, false, out var failure);
                    return failure is null ? resolved.Family : null;
                });

    /// <summary>
    ///     Gets the face that draws the characters of a primary face that it lacks.
    /// </summary>
    /// <param name="source">The face of the chain that has the glyphs.</param>
    /// <returns>The shared face; it has no fallback of its own.</returns>
    private FontFace FallbackFace(SourceFace source) =>
        _fallback.GetOrAdd(source, face => new FontFace(face.Family, face.Weight, face.IsItalic, PdfFontOf(face), _kerning));

    /// <summary>
    ///     Gets the PDF font of a face, loading it on first use: one font for each distinct face, so that a face is
    ///     embedded once in a document however many styles and sizes use it.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <returns>The PDF font.</returns>
    private PdfEmbeddedFont PdfFontOf(SourceFace face)
    {
        if (_customFonts.TryGetFont(face, out var custom))
        {
            return custom;
        }

        return SharedFonts.GetOrAdd(face, source => new Lazy<PdfEmbeddedFont>(
            () =>
            {
                using var stream = source.Open();
                return PdfEmbeddedFont.Load(stream, source.FaceIndex);
            },
            LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }
}
