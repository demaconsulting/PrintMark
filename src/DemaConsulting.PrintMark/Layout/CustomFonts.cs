using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Theming;
using SourceFace = DemaConsulting.Fonts.FontFace;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The custom font faces that a theme defines under <c>fonts</c>, read through a resource resolver and loaded.
/// </summary>
/// <remarks>
///     <para>
///         A face file is read through the resolver (a file scope is one, so its link mode and roots apply, as does a
///         resolver of the host)
///         and loaded from the bytes into a <see cref="SourceFace"/> that carries the family name and the style slot that
///         the theme gave it (<c>regular</c>, <c>bold</c>, <c>italic</c>, <c>bold-italic</c>, or the slot of another weight
///         such as <c>light</c> or <c>extra-bold-italic</c>), whatever the font file
///         says about itself. The faces go to the font resolver as additional faces: they win over a bundled family of
///         the same name, the resolver picks the face of a weight by the nearest-weight rule of CSS, and the standard
///         fallback chain still draws the characters that a custom face lacks.
///     </para>
///     <para>
///         Loading can fail in exactly four ways that are the font's fault, and each is reported as
///         <see cref="DiagnosticCodes.FontProblem"/> (Error) with the reason: the file is a font collection, it is not a
///         usable font (<see cref="PdfFormatException"/> or an unreadable file), it uses a feature that the PDF library
///         does not support (<see cref="PdfUnsupportedFeatureException"/>), or its license forbids embedding
///         (<see cref="SourceFace.IsEmbeddable"/>, <see cref="PdfFontLicenseException"/>). Anything else is a defect and
///         propagates.
///     </para>
///     <para>
///         A face with CFF outlines (typically an OpenType file with the extension <c>.otf</c>) is accepted and subset by
///         the PDF library like a TrueType face, so it adds only the glyphs the document shows. Only a face whose license
///         forbids subsetting (<c>fsType</c> bit 8) is embedded whole; that is reported as
///         <see cref="DiagnosticCodes.FontProblem"/> (Info) with the size.
///     </para>
/// </remarks>
internal sealed class CustomFonts
{
    /// <summary>
    ///     The largest font file that is read when the compilation sets no limit: 128 MiB, more than any font a document
    ///     needs and far less than what an endless or hostile resolver could give.
    /// </summary>
    private const long MaxFontBytes = 128L * 1024 * 1024;

    /// <summary>
    ///     The usable families by name (compared ignoring case), each with the faces that loaded.
    /// </summary>
    private readonly Dictionary<string, Dictionary<(int Weight, bool Italic), SourceFace>> _families =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The PDF font of every loaded face, so that a face is embedded once however often it is used.
    /// </summary>
    private readonly Dictionary<SourceFace, PdfEmbeddedFont> _fonts = [];

    /// <summary>
    ///     The loaded faces of all usable families, in the order of the theme.
    /// </summary>
    private readonly List<SourceFace> _faces = [];

    /// <summary>
    ///     The names of the families that the theme defines but that have no usable regular face (compared ignoring case).
    /// </summary>
    private readonly HashSet<string> _unusable = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Gets a set with no custom fonts.
    /// </summary>
    public static CustomFonts None { get; } = new();

    /// <summary>
    ///     Gets the number of custom families.
    /// </summary>
    public int Count => _families.Count;

    /// <summary>
    ///     Gets the loaded faces of all usable custom families, which the font resolver finds by their family name and
    ///     style.
    /// </summary>
    public IReadOnlyList<SourceFace> Faces => _faces;

    /// <summary>
    ///     Determines whether a family is defined.
    /// </summary>
    /// <param name="family">The family name.</param>
    /// <returns><see langword="true"/> when the family is custom.</returns>
    public bool Contains(string family) => _families.ContainsKey(family);

    /// <summary>
    ///     Determines whether the theme defines a family none of whose fonts could be used, so that the family is not
    ///     defined (the problem was reported when it was loaded) and text in it is drawn with a bundled face.
    /// </summary>
    /// <param name="family">The family name (case-insensitive).</param>
    /// <returns><see langword="true"/> when the family was defined but has no usable regular face.</returns>
    public bool IsUnusable(string family) => _unusable.Contains(family);

    /// <summary>
    ///     Gets the canonical family names.
    /// </summary>
    public IEnumerable<string> Families => _families.Keys;

    /// <summary>
    ///     Gets the PDF font of a custom face.
    /// </summary>
    /// <param name="face">The face, as one of <see cref="Faces"/>.</param>
    /// <param name="font">Receives the font.</param>
    /// <returns><see langword="true"/> when the face is a custom face of the theme.</returns>
    public bool TryGetFont(SourceFace face, out PdfEmbeddedFont font) => _fonts.TryGetValue(face, out font!);

    /// <summary>
    ///     Gets the loaded faces of the named families, for the fallback chain: the families in the order given, and in a
    ///     family the upright faces by weight, then the italic faces by weight (so the regular, bold, italic, and bold
    ///     italic faces of a family that has only those come in that order).
    /// </summary>
    /// <param name="families">The family names (compared ignoring case); a repeated name counts once.</param>
    /// <returns>
    ///     The faces. A family that is not defined or whose fonts could not be used (the problem was reported when the
    ///     fonts were loaded) contributes nothing.
    /// </returns>
    public IReadOnlyList<SourceFace> FacesOf(IEnumerable<string> families)
    {
        ArgumentNullException.ThrowIfNull(families);

        var result = new List<SourceFace>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in families)
        {
            if (!taken.Add(family) || !_families.TryGetValue(family, out var faces))
            {
                continue;
            }

            result.AddRange(faces.OrderBy(face => face.Key.Italic).ThenBy(face => face.Key.Weight).Select(face => face.Value));
        }

        return result;
    }

    /// <summary>
    ///     Reads and loads the faces of the font specifications.
    /// </summary>
    /// <param name="specs">The families.</param>
    /// <param name="scope">
    ///     The resolver (a file scope is one); every face file is read through it, so the link mode and roots of a scope
    ///     apply. With <see langword="null"/> no face file can be read: each
    ///     face is reported as <see cref="DiagnosticCodes.FontProblem"/> (Error) with the reason that there is no file
    ///     scope, and the family is unusable, so that text in it is drawn with a bundled face.
    /// </param>
    /// <param name="diagnostics">Receives a diagnostic for every face that cannot be used and every face embedded whole.</param>
    /// <param name="limits">The limits of the compilation, whose size limit applies to a font file; or <see langword="null"/> for the default of 128 MiB.</param>
    /// <returns>The faces that loaded.</returns>
    public static CustomFonts Load(IEnumerable<FontSpec> specs, IResourceResolver? scope, List<Diagnostic> diagnostics, ResourceLimits? limits = null)
    {
        var result = new CustomFonts();
        foreach (var spec in specs)
        {
            var faces = new Dictionary<(int, bool), SourceFace>();
            var fonts = new Dictionary<SourceFace, PdfEmbeddedFont>();

            // The four basic slots first, then the other weights in the order of the slots
            var slots = new List<(string? Path, int Weight, bool Italic)>
            {
                (spec.Regular, FontWeight.Regular, false), (spec.Bold, FontWeight.Bold, false), (spec.Italic, FontWeight.Regular, true), (spec.BoldItalic, FontWeight.Bold, true)
            };
            slots.AddRange(spec.OtherFaces.Select(other => ((string?)other.Path, other.Weight, other.Italic)));
            foreach (var (path, weight, italic) in slots)
            {
                if (path is null)
                {
                    continue;
                }

                if (scope is null)
                {
                    var name = FsPath.ToForwardSlashes(path);
                    diagnostics.Add(Problem(DiagnosticSeverity.Error, $"The font file '{name}' of the family '{spec.Family}' cannot be read: there is no file scope.", name));
                }
                else if (LoadFace(scope, path, spec.Family, weight, italic, limits?.MaxBytes ?? MaxFontBytes, diagnostics) is var (face, font))
                {
                    faces[(weight, italic)] = face;
                    fonts[face] = font;
                }
            }

            if (faces.ContainsKey((FontWeight.Regular, false)))
            {
                result._families[spec.Family] = faces;
                result._faces.AddRange(faces.Values);
                foreach (var (face, font) in fonts)
                {
                    result._fonts[face] = font;
                }
            }
            else
            {
                // Text in this family is drawn with a bundled face, so the document is still produced; a family without
                // a regular face is not defined, so its other faces are not offered either
                result._unusable.Add(spec.Family);
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads and loads one face file, reporting what is wrong with it.
    /// </summary>
    /// <param name="scope">The resolver the file is read through.</param>
    /// <param name="path">The path of the face file as written in the theme.</param>
    /// <param name="family">The family the face belongs to.</param>
    /// <param name="weight">The weight that the slot of the theme stands for.</param>
    /// <param name="italic">Whether the slot of the theme is an italic slot.</param>
    /// <param name="maxBytes">The largest font file that is read.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The face and its PDF font, or <see langword="null"/> when the face cannot be used.</returns>
    private static (SourceFace Face, PdfEmbeddedFont Font)? LoadFace(IResourceResolver scope, string path, string family, int weight, bool italic, long maxBytes, List<Diagnostic> diagnostics)
    {
        var name = FsPath.ToForwardSlashes(path);
        byte[]? bytes;
        try
        {
            if (!scope.TryReadAllBytes(path, ContentLocation.Root, maxBytes, out bytes, out var decision))
            {
                diagnostics.Add(Problem(DiagnosticSeverity.Error, $"The font file '{name}' of the family '{family}' cannot be read: {decision.Message}", name));
                return null;
            }
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(Problem(DiagnosticSeverity.Error, $"The font file '{name}' of the family '{family}' cannot be read: {ex.Message}", name));
            return null;
        }

        try
        {
            if (PdfEmbeddedFont.GetFaceCount(bytes) > 1)
            {
                diagnostics.Add(Problem(DiagnosticSeverity.Error, $"The font file '{name}' is a font collection; font collections are not supported, use a single font file.", name));
                return null;
            }

            // The theme names the family and the slot of the face, whatever the font file says about itself
            var face = SourceFace.FromBytes(bytes, name).WithFamily(family).WithStyle(weight, italic);
            if (!face.IsEmbeddable)
            {
                diagnostics.Add(Problem(DiagnosticSeverity.Error, $"The font file '{name}' of the family '{family}' cannot be used: its license forbids embedding it in a PDF file.", name));
                return null;
            }

            var font = PdfEmbeddedFont.Load(bytes);
            if (!font.IsSubsettable)
            {
                // Only a license (fsType bit 8, no subsetting) makes a font whole-embedded now; TrueType and CFF outlines are subset
                diagnostics.Add(Problem(
                    DiagnosticSeverity.Info,
                    $"The font file '{name}' ({bytes.Length / 1024} KB) has a license that forbids subsetting and is embedded whole, which makes the PDF file larger.",
                    name));
            }

            return (face, font);
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfUnsupportedFeatureException or PdfFontLicenseException or InvalidDataException)
        {
            diagnostics.Add(Problem(DiagnosticSeverity.Error, $"The font file '{name}' of the family '{family}' cannot be used: {ex.Message}", name));
            return null;
        }
    }

    /// <summary>
    ///     Creates the diagnostic for a font problem.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <param name="message">The message.</param>
    /// <param name="source">The font file the problem belongs to.</param>
    /// <returns>The diagnostic.</returns>
    private static Diagnostic Problem(DiagnosticSeverity severity, string message, string source) =>
        new(severity, DiagnosticCodes.FontProblem, message, source, null);
}
