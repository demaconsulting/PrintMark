using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     One face of a bundled font family (for example Liberation Sans bold italic), loaded and ready to measure text.
/// </summary>
/// <remarks>
///     <para>
///         The type exists so that layout code states what it needs (a family with a weight and slant) and measures
///         with one call, while the PDF font object that the renderer draws with stays reachable through
///         <see cref="Font"/>. Measuring and drawing both use the same font object and the same kerning setting (with
///         kerning, the pairs are PdfKit's own), so a measured width is exactly the width that is drawn.
///     </para>
///     <para>
///         Instances are immutable and safe for concurrent use; <see cref="FontLibrary"/> hands out one shared
///         instance per face.
///     </para>
/// </remarks>
internal sealed class FontFace
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FontFace"/> class.
    /// </summary>
    /// <param name="family">The family name, for example <c>Liberation Sans</c>. Must not be null.</param>
    /// <param name="bold">Whether this is the bold face of the family.</param>
    /// <param name="italic">Whether this is the italic face of the family.</param>
    /// <param name="font">The loaded font. Must not be null.</param>
    /// <param name="kerning">Whether the pair adjustments of the font are applied when measuring and drawing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="family"/> or <paramref name="font"/> is null.</exception>
    public FontFace(string family, bool bold, bool italic, PdfEmbeddedFont font, bool kerning = false)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(font);

        Family = family;
        Bold = bold;
        Italic = italic;
        Font = font;
        Kerning = kerning;
    }

    /// <summary>
    ///     Gets a value indicating whether the kerning pairs of the font are applied: the width of a word is then the
    ///     width that PdfKit measures with kerning, and drawing shows the word with PdfKit's kerning, so both come from
    ///     the same pairs.
    /// </summary>
    public bool Kerning { get; }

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
    ///     Gets a value indicating whether this is the bold face of the family.
    /// </summary>
    public bool Bold { get; }

    /// <summary>
    ///     Gets a value indicating whether this is the italic face of the family.
    /// </summary>
    public bool Italic { get; }

    /// <summary>
    ///     Gets the loaded font that the renderer draws with.
    /// </summary>
    public PdfEmbeddedFont Font { get; }

    /// <summary>
    ///     Measures the width of a text at a font size.
    /// </summary>
    /// <remarks>
    ///     With kerning on, each piece of the text (see <see cref="Pieces"/>) is measured by PdfKit with the kerning
    ///     pairs of the font, so the adjustments between the letters of a word are included and those across spaces are
    ///     not. The width of a text is then still the sum of the widths of its words and spaces, which line breaking
    ///     relies on, and the renderer draws every piece with PdfKit's kerning too, so a measured width is the width
    ///     that is drawn.
    /// </remarks>
    /// <param name="text">The text to measure; every character should be showable (see <see cref="CanShow"/>).</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The advance width in points; 0 for an empty text.</returns>
    public double Measure(string text, double size)
    {
        // Without kerning, or without a space, the text is one piece that PdfKit measures as it is
        if (!Kerning || !text.Contains(' ', StringComparison.Ordinal))
        {
            return Font.MeasureWidth(text, size, Kerning);
        }

        return Pieces(text).Sum(piece => Font.MeasureWidth(piece, size, kerning: true));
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
    ///     Determines whether the face has a glyph for a character.
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value of the character.</param>
    /// <returns><see langword="true"/> when the face can show the character; <see langword="false"/> otherwise.</returns>
    public bool CanShow(int codePoint) => Font.TryGetGlyphId(codePoint, out var glyph) && glyph != 0;
}

/// <summary>
///     The fonts PrintMark bundles: loads them from the assembly, hands out the face for a family and style, and makes
///     text safe to draw with a face.
/// </summary>
/// <remarks>
///     <para>
///         The library exists so that the output never depends on fonts installed on the machine that compiles it and so
///         that nothing but this class knows where the font files live. Faces load on first use and are then shared, so
///         a document pays only for the faces it uses and repeated requests give the same instance.
///     </para>
///     <para>
///         Characters that a face cannot show would be drawn as an empty box and make the PDF file inaccessible, so
///         <see cref="Substitute"/> replaces them with a question mark before the text is measured or drawn, and reports
///         what it replaced so that the caller can warn the author.
///     </para>
///     <para>
///         Thread safety: all members are safe for concurrent use. <see cref="Default"/> is a process-wide instance;
///         fonts are immutable, so sharing it between compilations is safe.
///     </para>
/// </remarks>
internal sealed class FontLibrary
{
    /// <summary>
    ///     The bundled family names, in the order sans-serif, serif, fixed-pitch.
    /// </summary>
    private static readonly string[] Families = [BuiltInTheme.SansFamily, BuiltInTheme.SerifFamily, BuiltInTheme.MonoFamily];

    /// <summary>
    ///     The lazily loaded faces by canonical family name, bold, and italic; fixed after construction.
    /// </summary>
    private readonly Dictionary<(string Family, bool Bold, bool Italic), Lazy<FontFace>> _faces = [];

    /// <summary>
    ///     The custom faces already wrapped, by family, bold, and italic.
    /// </summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string Family, bool Bold, bool Italic), FontFace> _custom = new();

    /// <summary>
    ///     The custom fonts of the theme.
    /// </summary>
    private readonly CustomFonts _customFonts;

    /// <summary>
    ///     Whether the faces of this library apply kerning.
    /// </summary>
    private readonly bool _kerning;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FontLibrary"/> class with all bundled faces registered but none
    ///     loaded yet.
    /// </summary>
    /// <param name="kerning">Whether the faces apply the kerning pairs of the font when measuring and drawing.</param>
    /// <param name="custom">The custom font families of the theme, or <see langword="null"/> for none.</param>
    public FontLibrary(bool kerning = false, CustomFonts? custom = null)
    {
        _kerning = kerning;
        _customFonts = custom ?? CustomFonts.None;

        // Register one lazy loader per face so that loading is thread safe and happens at most once
        foreach (var family in Families)
        {
            foreach (var bold in new[] { false, true })
            {
                foreach (var italic in new[] { false, true })
                {
                    var key = (family, bold, italic);
                    _faces[key] = new Lazy<FontFace>(
                        () => Load(family, bold, italic, kerning),
                        LazyThreadSafetyMode.ExecutionAndPublication);
                }
            }
        }
    }

    /// <summary>
    ///     The substitutes for common symbols that the bundled fonts do not have, such as the check and cross marks that
    ///     tools write in status reports.
    /// </summary>
    /// <remarks>
    ///     A symbol is only replaced by a look-alike when the face in use can show the look-alike; otherwise it becomes a
    ///     question mark like any other character that no font has.
    /// </remarks>
    private static readonly Dictionary<int, string> SymbolSubstitutions = new()
    {
        // Check marks and ticked boxes: the square root sign
        [0x2713] = "\u221A",
        [0x2714] = "\u221A",
        [0x2705] = "\u221A",
        [0x2611] = "\u221A",

        // Crosses and crossed boxes: the multiplication sign
        [0x2717] = "\u00D7",
        [0x2718] = "\u00D7",
        [0x274C] = "\u00D7",
        [0x274E] = "\u00D7",
        [0x2612] = "\u00D7",

        // Warning and information signs
        [0x26A0] = "!",
        [0x2757] = "!",
        [0x2139] = "i",
        [0x2753] = "?",
        [0x2754] = "?"
    };

    /// <summary>
    ///     The zero-width characters that only control where a line may break: the zero-width space, the word joiner, and
    ///     the zero-width no-break space. Without a glyph in the face they are dropped without a report, because they
    ///     have nothing to show and are not unsupported characters.
    /// </summary>
    private static readonly HashSet<int> BreakOnlyCharacters = [0x200B, 0x2060, 0xFEFF];

    /// <summary>
    ///     The invisible characters that belong to the character before them: the emoji and text presentation selectors
    ///     and the zero-width joiners. They are dropped without a report when the character before them was itself
    ///     replaced (and reported), whether or not the face has a glyph of its own for them, because a selector or joiner
    ///     that stays behind a question mark or a look-alike means nothing and could draw a visible glyph of the face. They
    ///     are unsupported characters like any other when the face cannot show them and no replaced character comes before.
    /// </summary>
    private static readonly HashSet<int> SequenceCharacters = [0xFE0E, 0xFE0F, 0x200C, 0x200D];

    /// <summary>
    ///     The bundled family names as a read-only view, so that no caller can change the shared array.
    /// </summary>
    private static readonly IReadOnlyList<string> BundledFamilyView = Array.AsReadOnly(Families);

    /// <summary>
    ///     Gets the process-wide library, which keeps the loaded faces for the life of the process.
    /// </summary>
    public static FontLibrary Default { get; } = new();

    /// <summary>
    ///     Gets the names of the bundled families.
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
    ///     The family name (<c>Liberation Sans</c>, <c>Liberation Serif</c>, or <c>Liberation Mono</c>); the comparison
    ///     ignores case.
    /// </param>
    /// <param name="bold"><see langword="true"/> for the bold face.</param>
    /// <param name="italic"><see langword="true"/> for the italic face.</param>
    /// <returns>The shared face; the same instance for the same arguments. A family of the theme that could not be loaded gives the bundled sans-serif face of the same weight and slant.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="family"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="family"/> is neither a bundled family, a custom family, nor a family whose fonts failed to load.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a font file is missing from the assembly (a packaging defect).</exception>
    public FontFace Resolve(string family, bool bold, bool italic)
    {
        ArgumentNullException.ThrowIfNull(family);

        // A custom family of the theme wins over a bundled family of the same name
        if (_customFonts.Get(family, bold, italic, out var customName, out _) is { } customFont)
        {
            // The slant and weight that were asked for are kept in the key, so one font used for two requests is wrapped twice
            return _custom.GetOrAdd((customName, bold, italic), key => new FontFace(key.Family, key.Bold, key.Italic, customFont, _kerning));
        }


        // Match the family ignoring case so a theme author's capitalization cannot cause a failure
        var canonical = Array.Find(Families, name => string.Equals(name, family, StringComparison.OrdinalIgnoreCase));

        // A family of the theme whose fonts could not be used (already reported when they were loaded) is drawn with
        // the bundled sans-serif face, so that one bad font file does not stop the document
        if (canonical is null && _customFonts.IsUnusable(family))
        {
            canonical = BuiltInTheme.SansFamily;
        }

        if (canonical is null)
        {
            throw new ArgumentException($"'{family}' is not a bundled font family.", nameof(family));
        }

        return _faces[(canonical, bold, italic)].Value;
    }

    /// <summary>
    ///     Replaces the characters that a face cannot show by a question mark.
    /// </summary>
    /// <remarks>
    ///     White space that line breaking folds into spaces is left alone, because it is never drawn. Text that the face
    ///     can show completely is returned unchanged (the same string instance).
    /// </remarks>
    /// <param name="face">The face the text will be measured and drawn with. Must not be null.</param>
    /// <param name="text">The text to make showable. Must not be null.</param>
    /// <param name="replaced">
    ///     Optional collection that receives the Unicode scalar value of every character that was replaced by a question
    ///     mark, once per occurrence; pass <see langword="null"/> when the caller does not need them.
    /// </param>
    /// <param name="substituted">
    ///     Optional collection that receives every symbol that was replaced by a look-alike from the substitution table
    ///     (see <see cref="SymbolSubstitutions"/>), once per occurrence, with the text that replaced it; pass
    ///     <see langword="null"/> when the caller does not need them. Characters that only control breaking, and the
    ///     selectors and joiners of a symbol that was replaced, are dropped and not reported.
    /// </param>
    /// <returns>
    ///     The text with every character that the face cannot show replaced by its look-alike from the table when the
    ///     face can show that, and by <c>?</c> otherwise.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="face"/> or <paramref name="text"/> is null.</exception>
    public static string Substitute(
        FontFace face,
        string text,
        ICollection<int>? replaced = null,
        ICollection<(int CodePoint, string Replacement)>? substituted = null)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(text);

        // Copy-on-write: build a new string only when the first unshowable character is found
        StringBuilder? result = null;
        var index = 0;
        var afterReplaced = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (SequenceCharacters.Contains(rune.Value) && afterReplaced)
            {
                // A selector or joiner of a symbol that was replaced (and reported) goes with that symbol, even when the
                // face has a glyph of its own for the selector (a custom font may)
                result ??= new StringBuilder(text, 0, index, text.Length);
            }
            else if (IsBreakingWhitespace(rune) || face.CanShow(rune.Value))
            {
                result?.Append(rune);
                afterReplaced = false;
            }
            else if (BreakOnlyCharacters.Contains(rune.Value))
            {
                // A character that only controls breaking has nothing to show and is not an unsupported character
                result ??= new StringBuilder(text, 0, index, text.Length);
            }
            else
            {
                result ??= new StringBuilder(text, 0, index, text.Length);
                if (SymbolSubstitutions.TryGetValue(rune.Value, out var alternative) && alternative.Length > 0 && CanShowAll(face, alternative))
                {
                    // A known symbol with a look-alike the face has: use it and report it
                    result.Append(alternative);
                    substituted?.Add((rune.Value, alternative));
                }
                else
                {
                    result.Append('?');
                    replaced?.Add(rune.Value);
                }

                afterReplaced = true;
            }

            index += rune.Utf16SequenceLength;
        }

        return result?.ToString() ?? text;
    }

    /// <summary>
    ///     Determines whether a face can show every character of a text.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="text">The text; may be empty.</param>
    /// <returns><see langword="true"/> when every character of the text has a glyph in the face.</returns>
    private static bool CanShowAll(FontFace face, string text) => text.EnumerateRunes().All(rune => face.CanShow(rune.Value));

    /// <summary>
    ///     Loads one bundled face from the assembly.
    /// </summary>
    /// <param name="family">The canonical family name.</param>
    /// <param name="bold">Whether to load the bold face.</param>
    /// <param name="italic">Whether to load the italic face.</param>
    /// <param name="kerning">Whether the face applies kerning.</param>
    /// <returns>The loaded face.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the font file is not embedded in the assembly.</exception>
    private static FontFace Load(string family, bool bold, bool italic, bool kerning)
    {
        // The resource names follow the file names of the bundled fonts: LiberationSans-BoldItalic.ttf and so on
        var style = (bold, italic) switch
        {
            (false, false) => "Regular",
            (true, false) => "Bold",
            (false, true) => "Italic",
            _ => "BoldItalic"
        };
        var name = $"DemaConsulting.PrintMark.Fonts.{family.Replace(" ", string.Empty, StringComparison.Ordinal)}-{style}.ttf";

        using var stream = typeof(FontLibrary).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The bundled font '{name}' is missing from the assembly.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        return new FontFace(family, bold, italic, PdfEmbeddedFont.Load(buffer.ToArray()), kerning);
    }
}
