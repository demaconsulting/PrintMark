using DemaConsulting.Fonts;
using SourceFace = DemaConsulting.Fonts.FontFace;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The fonts installed on the machine that builds a document, as the last resort for a character that no bundled and
///     no theme font has; used only when the caller asked for it (<see cref="CompileOptions.UseSystemFonts"/>).
/// </summary>
/// <remarks>
///     <para>
///         The class exists so that nothing about the machine reaches a compilation by accident: a
///         <see cref="FontLibrary"/> without a <see cref="SystemFonts"/> never looks at an installed font, and one with it
///         asks for the faces only when a character needs one (the scan of the font folders of the operating system runs
///         once per process, on that first need, so a document that the bundled fonts cover never pays for it).
///     </para>
///     <para>
///         The faces are those that may be embedded in a PDF file (<see cref="SourceFace.IsEmbeddable"/>: a font whose
///         license flag forbids embedding is never offered, which keeps PDF/A valid) in a stable order (family, then
///         weight and slant, then file name, then the index in its file, each compared by ordinal), so that on one
///         machine the same character always gets the same face. A source that lists faces in another order, or lists
///         one face twice, gives the same snapshot.
///     </para>
///     <para>
///         <see cref="Installed"/> reads the catalog of the Fonts package; a test makes an instance over the faces of a
///         fixture folder instead (see <see cref="SystemFonts(Func{IEnumerable{SourceFace}})"/>).
///     </para>
///     <para>
///         The class also holds the table of scripts that installed fonts commonly cover (<see cref="ScriptOf"/>), which
///         the message about a missing character uses to suggest the option. Thread safety: all members are safe for
///         concurrent use.
///     </para>
/// </remarks>
internal sealed class SystemFonts
{
    /// <summary>
    ///     The scripts that installed fonts commonly cover and the bundled fonts do not, by code point range. The ranges do
    ///     not overlap. White space of a range (such as the ideographic space) is not listed, because it needs no glyph.
    /// </summary>
    private static readonly (string Script, int First, int Last)[] Scripts =
    [
        ("Armenian", 0x0530, 0x058F),
        ("Hebrew", 0x0590, 0x05FF),
        ("Arabic", 0x0600, 0x06FF),
        ("Arabic", 0x0750, 0x077F),
        ("Arabic", 0x0870, 0x08FF),
        ("Devanagari", 0x0900, 0x097F),
        ("Indic", 0x0980, 0x0DFF),
        ("Thai", 0x0E00, 0x0E7F),
        ("Lao", 0x0E80, 0x0EFF),
        ("Tibetan", 0x0F00, 0x0FFF),
        ("Myanmar", 0x1000, 0x109F),
        ("Georgian", 0x10A0, 0x10FF),
        ("Hangul", 0x1100, 0x11FF),
        ("Ethiopic", 0x1200, 0x139F),
        ("Khmer", 0x1780, 0x17FF),
        ("CJK", 0x2E80, 0x2FDF),
        ("CJK", 0x3001, 0x303F),
        ("CJK", 0x3040, 0x30FF),
        ("CJK", 0x3100, 0x312F),
        ("Hangul", 0x3130, 0x318F),
        ("CJK", 0x3190, 0x33FF),
        ("CJK", 0x3400, 0x4DBF),
        ("CJK", 0x4E00, 0x9FFF),
        ("Devanagari", 0xA8E0, 0xA8FF),
        ("Hangul", 0xA960, 0xA97F),
        ("Hangul", 0xAC00, 0xD7FF),
        ("CJK", 0xF900, 0xFAFF),
        ("Hebrew", 0xFB1D, 0xFB4F),
        ("Arabic", 0xFB50, 0xFDFF),
        ("CJK", 0xFE30, 0xFE4F),
        ("Arabic", 0xFE70, 0xFEFF),
        ("CJK", 0xFF01, 0xFFEF),
        ("CJK", 0x20000, 0x2FA1F),
        ("CJK", 0x30000, 0x323AF)
    ];

    /// <summary>
    ///     The faces, in the order described for the class, read on first use.
    /// </summary>
    private readonly Lazy<IReadOnlyList<SourceFace>> _faces;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SystemFonts"/> class over a source of faces.
    /// </summary>
    /// <param name="source">
    ///     Gives the faces; called once, when the first character needs an installed font. Faces that may not be embedded
    ///     are dropped. Must not be null.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public SystemFonts(Func<IEnumerable<SourceFace>> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _faces = new Lazy<IReadOnlyList<SourceFace>>(() => Snapshot(source()), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    ///     Gets the fonts installed on this machine (the catalog of the Fonts package, scanned once per process when first
    ///     needed).
    /// </summary>
    public static SystemFonts Installed { get; } = new(() => SystemFontCatalog.Faces);

    /// <summary>
    ///     Gets the faces that may be embedded, in a stable order; this reads the source on the first call.
    /// </summary>
    public IReadOnlyList<SourceFace> Faces => _faces.Value;

    /// <summary>
    ///     Finds the script of a character that installed fonts commonly cover, for the message about a character that no
    ///     font has.
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value of the character.</param>
    /// <returns>
    ///     The name of the script (<c>CJK</c>, <c>Hangul</c>, <c>Thai</c>, <c>Devanagari</c>, <c>Arabic</c>, <c>Hebrew</c>,
    ///     <c>Indic</c> for the other scripts of India, and a few more); <see langword="null"/> for a character of no such
    ///     script (a symbol, an emoji, a private-use character).
    /// </returns>
    public static string? ScriptOf(int codePoint)
    {
        foreach (var (script, first, last) in Scripts)
        {
            if (codePoint >= first && codePoint <= last)
            {
                return script;
            }
        }

        return null;
    }

    /// <summary>
    ///     Keeps the faces that may be embedded, drops a repeated face, and puts the rest in the stable order.
    /// </summary>
    /// <param name="faces">The faces of the source.</param>
    /// <returns>The faces to offer.</returns>
    private static IReadOnlyList<SourceFace> Snapshot(IEnumerable<SourceFace> faces)
    {
        var usable = faces.Distinct().Where(MayEmbed).ToList();

        return [.. usable
            .OrderBy(face => face.Family, StringComparer.OrdinalIgnoreCase)
            .ThenBy(face => face.Family, StringComparer.Ordinal)
            .ThenBy(face => face.IsBold)
            .ThenBy(face => face.IsItalic)
            .ThenBy(face => face.FileName, StringComparer.Ordinal)
            .ThenBy(face => face.FilePath ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(face => face.FaceIndex)];
    }

    /// <summary>
    ///     Determines whether the license flag of a face allows embedding it; a face whose header cannot be read does not.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <returns><see langword="true"/> when the face may be embedded in a PDF file.</returns>
    private static bool MayEmbed(SourceFace face)
    {
        try
        {
            return face.IsEmbeddable;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
    }
}
