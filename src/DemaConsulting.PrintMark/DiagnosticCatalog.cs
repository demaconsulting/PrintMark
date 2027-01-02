using System.Collections.ObjectModel;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The list of every diagnostic code that PrintMark defines, with the severity it usually has and a one-line meaning,
///     for tools that show, filter, or document diagnostics without a copy of the table.
/// </summary>
/// <remarks>
///     <para>
///         The catalog has one <see cref="DiagnosticInfo"/> for each constant of <see cref="DiagnosticCodes"/>, retired
///         codes included, in ordinal order of the code. It follows the promise of <see cref="DiagnosticCodes"/>: a code is
///         never renumbered, reused, or removed, so a release adds entries at the end and never changes an entry's code,
///         name, or default severity. The full text on what raises a code and how to fix it is the help card
///         <c>errors/codes</c> (<c>PrintMarkHelp.Catalog.Find("errors/codes")</c>).
///     </para>
///     <para>
///         The catalog only describes; it changes no behavior and is immutable, so it is safe to use from any thread.
///     </para>
/// </remarks>
/// <example>
///     Look up a code that a compilation reported.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var sources = new[] { new MarkdownSource("a.md", "See [x](missing.md).\n") };
/// new PrintMarkCompiler().Compile(sources, out var result);
/// foreach (var diagnostic in result.Diagnostics)
/// {
///     var info = DiagnosticCatalog.Find(diagnostic.Code);
///     Console.WriteLine($"{diagnostic.Code} ({info?.Name}): {info?.Summary}");
/// }
/// </code>
/// </example>
public static class DiagnosticCatalog
{
    /// <summary>
    ///     The entries, in ordinal order of the code.
    /// </summary>
    private static readonly ReadOnlyCollection<DiagnosticInfo> Entries = Array.AsReadOnly(BuildEntries());

    /// <summary>
    ///     The entries by code, for <see cref="Find"/>.
    /// </summary>
    private static readonly Dictionary<string, DiagnosticInfo> ByCode =
        Entries.ToDictionary(info => info.Code, StringComparer.Ordinal);

    /// <summary>
    ///     Gets every diagnostic code that PrintMark defines, retired codes included, in ordinal order of the code.
    /// </summary>
    /// <value>An immutable list with one entry for each constant of <see cref="DiagnosticCodes"/>.</value>
    public static IReadOnlyList<DiagnosticInfo> All => Entries;

    /// <summary>
    ///     Finds the entry of a code.
    /// </summary>
    /// <param name="code">The code to look up, such as <c>PM0006</c>; it is compared as written (ordinal).</param>
    /// <returns>The entry, or <see langword="null"/> when PrintMark defines no such code (or <paramref name="code"/> is null).</returns>
    public static DiagnosticInfo? Find(string? code) =>
        code is not null && ByCode.TryGetValue(code, out var info) ? info : null;

    /// <summary>
    ///     Tells whether PrintMark defines a code.
    /// </summary>
    /// <param name="code">The code to look up, such as <c>PM0006</c>; it is compared as written (ordinal).</param>
    /// <returns><see langword="true"/> when the catalog has an entry for the code.</returns>
    public static bool Contains(string? code) => Find(code) is not null;

    /// <summary>
    ///     Builds the table. Each row names the constant of <see cref="DiagnosticCodes"/>, so that the text of a code is
    ///     written once, in that class.
    /// </summary>
    /// <returns>The entries, in ordinal order of the code.</returns>
    private static DiagnosticInfo[] BuildEntries() =>
        [.. Rows().OrderBy(info => info.Code, StringComparer.Ordinal)];

    /// <summary>
    ///     Gets the rows of the table, in the order of their meaning.
    /// </summary>
    /// <returns>The rows.</returns>
    private static DiagnosticInfo[] Rows() =>
    [
        Row(DiagnosticCodes.UnsupportedTable, nameof(DiagnosticCodes.UnsupportedTable), DiagnosticSeverity.Info, false, "A table row span, or a list or code in a cell, was written in a simpler form."),
        Row(DiagnosticCodes.UnsupportedImage, nameof(DiagnosticCodes.UnsupportedImage), DiagnosticSeverity.Warning, true, "An image that cannot be drawn (in a cell, heading, or link, or remote) became its alternative text."),
        Row(DiagnosticCodes.UnsupportedHtmlBlock, nameof(DiagnosticCodes.UnsupportedHtmlBlock), DiagnosticSeverity.Warning, false, "An HTML block was found; only its text was written."),
        Row(DiagnosticCodes.UnsupportedInlineHtml, nameof(DiagnosticCodes.UnsupportedInlineHtml), DiagnosticSeverity.Warning, false, "An inline HTML tag was found; a known tag was dropped, any other was written as text."),
        Row(DiagnosticCodes.UnsupportedFootnote, nameof(DiagnosticCodes.UnsupportedFootnote), DiagnosticSeverity.Warning, false, "A footnote cannot be placed as written (a note in a note, or an unused definition)."),
        Row(DiagnosticCodes.UnsupportedLinkTarget, nameof(DiagnosticCodes.UnsupportedLinkTarget), DiagnosticSeverity.Warning, true, "A link target cannot be linked; the link text was written without a link."),
        Row(DiagnosticCodes.UnsupportedConstruct, nameof(DiagnosticCodes.UnsupportedConstruct), DiagnosticSeverity.Warning, false, "A construct that the parser does not know, or nesting that is too deep; its text was kept."),
#pragma warning disable CS0618 // The retired code is listed on purpose: the catalog has an entry for every constant
        Row(DiagnosticCodes.UnencodableCharacter, nameof(DiagnosticCodes.UnencodableCharacter), DiagnosticSeverity.Warning, false, "Retired in 0.1.1 and no longer reported; a character that no font has is PM0035.", retired: true),
#pragma warning restore CS0618
        Row(DiagnosticCodes.EmptyDocument, nameof(DiagnosticCodes.EmptyDocument), DiagnosticSeverity.Info, false, "The sources have no content; the document is one blank page."),
        Row(DiagnosticCodes.LinkNotWritten, nameof(DiagnosticCodes.LinkNotWritten), DiagnosticSeverity.Warning, false, "A link could not be written into the PDF file as a clickable area; its text was kept."),
        Row(DiagnosticCodes.AccessibilityFinding, nameof(DiagnosticCodes.AccessibilityFinding), DiagnosticSeverity.Warning, false, "The accessibility check of the finished file found a problem."),
        Row(DiagnosticCodes.ProjectFileProblem, nameof(DiagnosticCodes.ProjectFileProblem), DiagnosticSeverity.Error, true, "A project, metadata, or theme file has a problem (some are warnings, errors in strict mode)."),
        Row(DiagnosticCodes.UnknownKey, nameof(DiagnosticCodes.UnknownKey), DiagnosticSeverity.Warning, true, "A key is not known where it is written; it was ignored."),
        Row(DiagnosticCodes.PandocKeyIgnored, nameof(DiagnosticCodes.PandocKeyIgnored), DiagnosticSeverity.Info, false, "A Pandoc key or diagram fence attribute has no equivalent and was ignored."),
        Row(DiagnosticCodes.MissingField, nameof(DiagnosticCodes.MissingField), DiagnosticSeverity.Info, false, "A field has no value or is unknown in a signatory row; a warning in strict mode, an error in output."),
        Row(DiagnosticCodes.BadField, nameof(DiagnosticCodes.BadField), DiagnosticSeverity.Error, true, "A field, group, or page field is not valid (a hidden key or a bad row width is a warning)."),
        Row(DiagnosticCodes.LaterFeature, nameof(DiagnosticCodes.LaterFeature), DiagnosticSeverity.Warning, true, "A theme key of a later release was found; it was ignored."),
        Row(DiagnosticCodes.FontProblem, nameof(DiagnosticCodes.FontProblem), DiagnosticSeverity.Error, false, "A font file cannot be used (error), or it is embedded whole instead of as a subset (note)."),
        Row(DiagnosticCodes.ImageProblem, nameof(DiagnosticCodes.ImageProblem), DiagnosticSeverity.Warning, true, "The image of a page layer is unusable, so the layer was left out."),
        Row(DiagnosticCodes.ThemeCycle, nameof(DiagnosticCodes.ThemeCycle), DiagnosticSeverity.Error, false, "A theme or page template extends itself, or its chain of extensions is too deep."),
        Row(DiagnosticCodes.GeometryMismatch, nameof(DiagnosticCodes.GeometryMismatch), DiagnosticSeverity.Error, false, "The first-page template of a part has another content width than the template of the part."),
        Row(DiagnosticCodes.TextOverflow, nameof(DiagnosticCodes.TextOverflow), DiagnosticSeverity.Warning, true, "Layer text is clipped, or a signer block is taller than a page."),
        Row(DiagnosticCodes.UnknownTemplate, nameof(DiagnosticCodes.UnknownTemplate), DiagnosticSeverity.Error, false, "A part, template, or signatories layer names a page template that is not defined."),
        Row(DiagnosticCodes.ImageNotFound, nameof(DiagnosticCodes.ImageNotFound), DiagnosticSeverity.Warning, true, "The image of a figure is missing or was refused; the message says why."),
        Row(DiagnosticCodes.ImageNotDecodable, nameof(DiagnosticCodes.ImageNotDecodable), DiagnosticSeverity.Warning, true, "An image is damaged, unsupported, or too large, or a page of a PDF file is missing."),
        Row(DiagnosticCodes.DiagramRenderFailed, nameof(DiagnosticCodes.DiagramRenderFailed), DiagnosticSeverity.Warning, true, "A diagram or chart cannot be drawn (warning), or a note such as a low resolution (note)."),
        Row(DiagnosticCodes.TableTooNarrow, nameof(DiagnosticCodes.TableTooNarrow), DiagnosticSeverity.Warning, false, "A table breaks words between characters, or scales its text, to fit the page."),
        Row(DiagnosticCodes.LinkTargetNotFound, nameof(DiagnosticCodes.LinkTargetNotFound), DiagnosticSeverity.Warning, true, "A link names a heading that does not exist."),
        Row(DiagnosticCodes.TableOfContentsUnstable, nameof(DiagnosticCodes.TableOfContentsUnstable), DiagnosticSeverity.Warning, false, "The contents or the page references did not settle within the layout passes."),
        Row(DiagnosticCodes.NothingToList, nameof(DiagnosticCodes.NothingToList), DiagnosticSeverity.Info, false, "A contents page or list of figures or tables is empty: nothing matches."),
        Row(DiagnosticCodes.CodeTooWide, nameof(DiagnosticCodes.CodeTooWide), DiagnosticSeverity.Warning, false, "A code block that must not wrap is too wide even at the smallest size, so it wraps."),
        Row(DiagnosticCodes.SignatoryProblem, nameof(DiagnosticCodes.SignatoryProblem), DiagnosticSeverity.Warning, false, "A signer, field, style, or attachment problem (an error for PDF/A empty fields or no box room)."),
        Row(DiagnosticCodes.NoDocumentDate, nameof(DiagnosticCodes.NoDocumentDate), DiagnosticSeverity.Info, false, "PDF/A or attachments need a date; none is set, so 1970-01-01 was used."),
        Row(DiagnosticCodes.PdfAFinding, nameof(DiagnosticCodes.PdfAFinding), DiagnosticSeverity.Warning, true, "The PDF/A check of the finished file found a problem."),
        Row(DiagnosticCodes.MissingGlyph, nameof(DiagnosticCodes.MissingGlyph), DiagnosticSeverity.Warning, true, "No font has a character, so a question mark was drawn in its place."),
        Row(DiagnosticCodes.SpanClassUnknown, nameof(DiagnosticCodes.SpanClassUnknown), DiagnosticSeverity.Warning, false, "A span class is not defined in the styles of the theme; the text was drawn without it."),
        Row(DiagnosticCodes.MetaOverrideIgnored, nameof(DiagnosticCodes.MetaOverrideIgnored), DiagnosticSeverity.Warning, true, "A metadata override has a list index that cannot be applied; it was ignored."),
        Row(DiagnosticCodes.VectorFallback, nameof(DiagnosticCodes.VectorFallback), DiagnosticSeverity.Warning, true, "A diagram or SVG picture is drawn as pixels instead of vectors."),
        Row(DiagnosticCodes.UnknownReference, nameof(DiagnosticCodes.UnknownReference), DiagnosticSeverity.Warning, true, "A cross-reference names no label; it was written as two question marks."),
        Row(DiagnosticCodes.DuplicateLabel, nameof(DiagnosticCodes.DuplicateLabel), DiagnosticSeverity.Warning, true, "Two targets have the same label; references go to the first."),
        Row(DiagnosticCodes.LabelWithoutNumber, nameof(DiagnosticCodes.LabelWithoutNumber), DiagnosticSeverity.Warning, true, "A cross-reference names a target that has no number; its title was written."),
        Row(DiagnosticCodes.AppendixMarkerIgnored, nameof(DiagnosticCodes.AppendixMarkerIgnored), DiagnosticSeverity.Warning, false, "An appendix marker has no effect (below level 1, or with heading numbers off)."),
        Row(DiagnosticCodes.AmbiguousLinkTarget, nameof(DiagnosticCodes.AmbiguousLinkTarget), DiagnosticSeverity.Warning, true, "Several files have the anchor of a link; the link was dropped."),
        Row(DiagnosticCodes.PictureOptionIgnored, nameof(DiagnosticCodes.PictureOptionIgnored), DiagnosticSeverity.Warning, true, "An option of a picture does nothing: it is unknown, or that picture does not use it."),
        Row(DiagnosticCodes.MathProblem, nameof(DiagnosticCodes.MathProblem), DiagnosticSeverity.Warning, true, "An equation cannot be drawn and is shown as its TeX source."),
        Row(DiagnosticCodes.SystemFontUsed, nameof(DiagnosticCodes.SystemFontUsed), DiagnosticSeverity.Info, false, "An installed font drew characters (UseSystemFonts); the output depends on this machine."),
        Row(DiagnosticCodes.PandocTableNotRecognized, nameof(DiagnosticCodes.PandocTableNotRecognized), DiagnosticSeverity.Warning, true, "Text with dash groups is not a Pandoc table and was written as text."),
        Row(DiagnosticCodes.PandocAttributeIgnored, nameof(DiagnosticCodes.PandocAttributeIgnored), DiagnosticSeverity.Info, false, "A heading or span attribute is not supported and was dropped; the text stays."),
        Row(DiagnosticCodes.FaceNotAvailable, nameof(DiagnosticCodes.FaceNotAvailable), DiagnosticSeverity.Warning, true, "A weight or slant has no face in the font family; the nearest face was drawn."),
        Row(DiagnosticCodes.IncludeProblem, nameof(DiagnosticCodes.IncludeProblem), DiagnosticSeverity.Warning, true, "A fenced code block with include= cannot be shown as asked (file, body, lines, or language)."),
        Row(DiagnosticCodes.OutputLooksLikeTemplate, nameof(DiagnosticCodes.OutputLooksLikeTemplate), DiagnosticSeverity.Warning, false, "The tool's literal output path holds {field} syntax; a project's output expands fields (0.3.0)."),
        Row(DiagnosticCodes.TextNotUtf8, nameof(DiagnosticCodes.TextNotUtf8), DiagnosticSeverity.Warning, true, "A text input is not valid UTF-8, has a NUL or control character, or mixes encodings (0.3.0)."),
        Row(DiagnosticCodes.TextConverted, nameof(DiagnosticCodes.TextConverted), DiagnosticSeverity.Info, false, "A text input with a UTF-16 or UTF-32 byte order mark was converted to UTF-8 text (0.3.0)."),
        Row(DiagnosticCodes.SeverityOverrideRefused, nameof(DiagnosticCodes.SeverityOverrideRefused), DiagnosticSeverity.Info, false, "A project file's severity tried to lower a code below the level it has (0.3.0)."),
        Row(DiagnosticCodes.AttachmentProblem, nameof(DiagnosticCodes.AttachmentProblem), DiagnosticSeverity.Error, false, "An attachment of the host has a bad name or type, or a used name; left out (0.3.0)."),
        Row(DiagnosticCodes.PropertyProblem, nameof(DiagnosticCodes.PropertyProblem), DiagnosticSeverity.Error, false, "A custom property or the custom-properties block is not valid; left out (0.3.0)."),
        Row(DiagnosticCodes.PropertyNotInInfo, nameof(DiagnosticCodes.PropertyNotInInfo), DiagnosticSeverity.Warning, true, "A custom property was not copied to Info (standard key or PDF/A-4); XMP keeps it (0.3.0)."),
    ];

    /// <summary>
    ///     Makes one row of the table.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="name">The name of the constant that holds the code.</param>
    /// <param name="severity">The usual severity.</param>
    /// <param name="escalates">Whether a warning of the code is an error in strict mode.</param>
    /// <param name="summary">The one-line meaning.</param>
    /// <param name="retired">Whether the code is retired.</param>
    /// <returns>The entry.</returns>
    private static DiagnosticInfo Row(string code, string name, DiagnosticSeverity severity, bool escalates, string summary, bool retired = false) =>
        new(code, name, severity, escalates, summary, retired);
}
