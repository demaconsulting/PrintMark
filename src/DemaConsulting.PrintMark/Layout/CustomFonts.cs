using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The custom font faces that a theme defines under <c>fonts</c>, read through the file scope and loaded.
/// </summary>
/// <remarks>
///     <para>
///         A face file is read with <see cref="Scope.TryReadAllBytes"/> (so the link mode and roots of the scope apply)
///         and loaded from the bytes. Loading can fail in exactly three ways that are the font's fault, and each is
///         reported as <see cref="DiagnosticCodes.FontProblem"/> (Error) with the reason: the file is not a usable font
///         (<see cref="PdfFormatException"/>), it uses a feature that the PDF library does not support
///         (<see cref="PdfUnsupportedFeatureException"/>), or its license forbids embedding
///         (<see cref="PdfFontLicenseException"/>). Anything else is a defect and propagates.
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
    ///     The usable families by name (compared ignoring case), each with the faces that loaded.
    /// </summary>
    private readonly Dictionary<string, Dictionary<(bool Bold, bool Italic), PdfEmbeddedFont>> _families =
        new(StringComparer.OrdinalIgnoreCase);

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
    ///     Gets the font of a custom face.
    /// </summary>
    /// <param name="family">The family name (case-insensitive).</param>
    /// <param name="bold">Whether the bold face is wanted.</param>
    /// <param name="italic">Whether the italic face is wanted.</param>
    /// <param name="canonical">Receives the family name as defined.</param>
    /// <param name="exact">Receives whether the face itself exists (otherwise the nearest face is returned).</param>
    /// <returns>The font, or <see langword="null"/> when the family is not custom.</returns>
    public PdfEmbeddedFont? Get(string family, bool bold, bool italic, out string canonical, out bool exact)
    {
        canonical = family;
        exact = false;
        var key = _families.Keys.FirstOrDefault(name => string.Equals(name, family, StringComparison.OrdinalIgnoreCase));
        if (key is null)
        {
            return null;
        }

        canonical = key;
        var faces = _families[key];

        // A missing face falls back in a fixed order: the other slant of the same weight, the regular weight, the regular face
        foreach (var candidate in new[] { (bold, italic), (bold, false), (false, italic), (false, false) })
        {
            if (faces.TryGetValue(candidate, out var font))
            {
                exact = candidate == (bold, italic);
                return font;
            }
        }

        return null;
    }

    /// <summary>
    ///     Reads and loads the faces of the font specifications.
    /// </summary>
    /// <param name="specs">The families.</param>
    /// <param name="scope">
    ///     The file scope; every face file is read through it. With <see langword="null"/> no face file can be read: each
    ///     face is reported as <see cref="DiagnosticCodes.FontProblem"/> (Error) with the reason that there is no file
    ///     scope, and the family is unusable, so that text in it is drawn with a bundled face.
    /// </param>
    /// <param name="diagnostics">Receives a diagnostic for every face that cannot be used and every face embedded whole.</param>
    /// <returns>The faces that loaded.</returns>
    public static CustomFonts Load(IEnumerable<FontSpec> specs, Scope? scope, List<Diagnostic> diagnostics)
    {
        var result = new CustomFonts();
        foreach (var spec in specs)
        {
            var faces = new Dictionary<(bool, bool), PdfEmbeddedFont>();
            foreach (var (path, bold, italic) in new[]
                     {
                         (spec.Regular, false, false), (spec.Bold, true, false), (spec.Italic, false, true), (spec.BoldItalic, true, true)
                     })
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
                else if (LoadFace(scope, path, spec.Family, diagnostics) is { } font)
                {
                    faces[(bold, italic)] = font;
                }
            }

            if (faces.ContainsKey((false, false)))
            {
                result._families[spec.Family] = faces;
            }
            else
            {
                // Text in this family is drawn with a bundled face, so the document is still produced
                result._unusable.Add(spec.Family);
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads and loads one face file, reporting what is wrong with it.
    /// </summary>
    /// <param name="scope">The file scope the file is read through.</param>
    /// <param name="path">The path of the face file as written in the theme.</param>
    /// <param name="family">The family the face belongs to, for the messages.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The loaded font, or <see langword="null"/> when the face cannot be used.</returns>
    private static PdfEmbeddedFont? LoadFace(Scope scope, string path, string family, List<Diagnostic> diagnostics)
    {
        var name = FsPath.ToForwardSlashes(path);
        byte[]? bytes;
        try
        {
            if (!scope.TryReadAllBytes(path, out bytes, out var decision))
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

            var font = PdfEmbeddedFont.Load(bytes);
            if (!font.IsSubsettable)
            {
                // Only a license (fsType bit 8, no subsetting) makes a font whole-embedded now; TrueType and CFF outlines are subset
                diagnostics.Add(Problem(
                    DiagnosticSeverity.Info,
                    $"The font file '{name}' ({bytes.Length / 1024} KB) has a license that forbids subsetting and is embedded whole, which makes the PDF file larger.",
                    name));
            }

            return font;
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfUnsupportedFeatureException or PdfFontLicenseException)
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
