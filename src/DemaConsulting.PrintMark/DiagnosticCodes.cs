namespace DemaConsulting.PrintMark;

/// <summary>
///     The stable <see cref="Diagnostic.Code"/> values that PrintMark reports, in one place so that the producing
///     units and the documentation of the codes cannot drift apart.
/// </summary>
/// <remarks>
///     Codes are never reused or renumbered once released. This class lists the codes of all stages (parsing, layout,
///     rendering, and the compiler itself); later features add their codes at the end of the sequence.
/// </remarks>
internal static class DiagnosticCodes
{
    /// <summary>
    ///     A table was found; tables are not rendered yet, so each row is written as one line of text.
    /// </summary>
    public const string UnsupportedTable = "PM0001";

    /// <summary>
    ///     An image was found; images are not rendered yet, so its alternative text is written instead.
    /// </summary>
    public const string UnsupportedImage = "PM0002";

    /// <summary>
    ///     An HTML block was found; HTML is not interpreted, so only its text content is written.
    /// </summary>
    public const string UnsupportedHtmlBlock = "PM0003";

    /// <summary>
    ///     An inline HTML tag was found; the tag is dropped and the text around it is kept.
    /// </summary>
    public const string UnsupportedInlineHtml = "PM0004";

    /// <summary>
    ///     A footnote reference or definition was found; footnotes are not rendered yet, so the label is written
    ///     in square brackets in place of the reference and before the definition text.
    /// </summary>
    public const string UnsupportedFootnote = "PM0005";

    /// <summary>
    ///     A link target is not an absolute <c>http</c>, <c>https</c>, or <c>mailto</c> address; the link text is
    ///     written without a link.
    /// </summary>
    public const string UnsupportedLinkTarget = "PM0006";

    /// <summary>
    ///     A construct that the parser does not know was found; its text content is written when it has any.
    /// </summary>
    public const string UnsupportedConstruct = "PM0007";

    /// <summary>
    ///     A character cannot be shown with the bundled fonts; it is replaced by a question mark.
    /// </summary>
    public const string UnencodableCharacter = "PM0008";

    /// <summary>
    ///     The sources contain no content, so the document is a single blank page.
    /// </summary>
    public const string EmptyDocument = "PM0009";

    /// <summary>
    ///     A link target could not be written as a clickable area of the PDF file; the link text is kept.
    /// </summary>
    public const string LinkNotWritten = "PM0010";

    /// <summary>
    ///     The accessibility check of the finished PDF file found a problem.
    /// </summary>
    public const string AccessibilityFinding = "PM0011";
}
