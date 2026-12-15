namespace DemaConsulting.PrintMark;

/// <summary>
///     The stable <see cref="Diagnostic.Code"/> values that PrintMark reports, in one place so that the producing
///     units and the documentation of the codes cannot drift apart.
/// </summary>
/// <remarks>
///     Codes are never reused or renumbered once released. This class lists the codes of all stages (parsing, layout,
///     rendering, and the compiler itself); a new code is added at the end of the sequence.
/// </remarks>
internal static class DiagnosticCodes
{
    /// <summary>
    ///     A part of a table that PrintMark cannot render (a row span, or a block such as a list inside a cell) was
    ///     written in a simpler form: a span is ignored and block content in a cell is written as plain text (Info).
    /// </summary>
    public const string UnsupportedTable = "PM0001";

    /// <summary>
    ///     An image was found; images are not rendered, so its alternative text is written instead.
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
    ///     A footnote reference or definition was found; footnotes are not rendered, so the label is written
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

    /// <summary>
    ///     A project, metadata, or theme file has a problem: bad syntax, a rejected construct (null, anchor, alias,
    ///     tag, merge key, duplicate key), a limit exceeded, a wrong value, or a file that cannot be read.
    /// </summary>
    public const string ProjectFileProblem = "PM0012";

    /// <summary>
    ///     A key is not known in the place where it is written (Warning); the message names the file, the line, and a
    ///     close known key when there is one. Keys that start with <c>x-</c> are free-form and never reported.
    /// </summary>
    public const string UnknownKey = "PM0013";

    /// <summary>
    ///     A Pandoc defaults key has no equivalent in PrintMark and is ignored.
    /// </summary>
    public const string PandocKeyIgnored = "PM0014";

    /// <summary>
    ///     A field in a template names a value that does not exist; it expands to nothing (Info; Warning in strict mode).
    /// </summary>
    public const string MissingField = "PM0015";

    /// <summary>
    ///     A field template is malformed, or names a field that is only known while pages are laid out (a late field
    ///     such as <c>{page}</c>) in a place that is resolved earlier (Error).
    /// </summary>
    public const string BadField = "PM0016";

    /// <summary>
    ///     A key or value belongs to a later release of PrintMark; it is ignored (Warning).
    /// </summary>
    public const string LaterFeature = "PM0017";

    /// <summary>
    ///     A font file of a theme cannot be used (Error: it cannot be read, is not a font, uses an unsupported feature, or
    ///     its license forbids embedding), or is embedded whole because it cannot be subset (Info).
    /// </summary>
    public const string FontProblem = "PM0018";

    /// <summary>
    ///     An image of a figure was not found, or cannot be read through the file scope; the figure is shown as a caption
    ///     with the alternative text in place of the picture (Warning).
    /// </summary>
    public const string ImageNotFound = "PM0024";

    /// <summary>
    ///     An image file of a figure is damaged, too large, or of a kind that cannot be read; the figure is shown as a
    ///     caption with the alternative text in place of the picture (Warning).
    /// </summary>
    public const string ImageNotDecodable = "PM0025";

    /// <summary>
    ///     A diagram (Mermaid, PlantUML, Vega-Lite, SVG) has an error in its source and cannot be drawn; the source is
    ///     shown as a code block instead (Warning). Notes of the renderer that do not stop the drawing are Info.
    /// </summary>
    public const string DiagramRenderFailed = "PM0026";

    /// <summary>
    ///     The columns of a table cannot all be given the width their longest word needs, so the columns were squeezed
    ///     (Warning); words that do not fit a column are broken between characters.
    /// </summary>
    public const string TableTooNarrow = "PM0027";

    /// <summary>
    ///     A link goes to a heading that does not exist: the file is part of the document but has no such heading, or
    ///     the anchor is not in the current file (Warning; an Error in strict mode). The link text is kept without a link.
    /// </summary>
    public const string LinkTargetNotFound = "PM0028";

    /// <summary>
    ///     The page numbers of a table of contents did not settle within the allowed number of layout passes (Warning);
    ///     the numbers of the last pass are printed.
    /// </summary>
    public const string TableOfContentsUnstable = "PM0029";

    /// <summary>
    ///     A table of contents or list found nothing to list (Info); only its title is printed.
    /// </summary>
    public const string NothingToList = "PM0030";

    /// <summary>
    ///     A theme extends itself or extends too many themes deep (Error).
    /// </summary>
    public const string ThemeCycle = "PM0020";

    /// <summary>
    ///     The page templates used by the parts of a document have different page sizes; until per-part page sizes are
    ///     supported every used template must have the same size (Error).
    /// </summary>
    public const string GeometryMismatch = "PM0021";

    /// <summary>
    ///     A part or a template names a page template that the theme does not define (Error); the message lists the names.
    /// </summary>
    public const string UnknownTemplate = "PM0023";

    /// <summary>
    ///     An image of a page layer cannot be used: the file is missing, unreadable, not a PNG or JPEG, or a kind of PNG
    ///     that the PDF library cannot embed (with an alpha channel, interlaced); the layer is left out (Warning).
    /// </summary>
    public const string ImageProblem = "PM0019";

    /// <summary>
    ///     The text of a layer does not fit its box; what does not fit is clipped (Warning).
    /// </summary>
    public const string TextOverflow = "PM0022";

    /// <summary>
    ///     A code block with <c>wrap=false</c> is too wide even at the smallest size it is shrunk to, so its long lines
    ///     wrap after all (Warning).
    /// </summary>
    public const string CodeTooWide = "PM0031";

    /// <summary>
    ///     The data of a signatory block or the revision history has a problem: an entry that is neither text nor a map, an
    ///     unknown style name, or a duplicate signature field name (Warning).
    /// </summary>
    public const string SignatoryProblem = "PM0032";

    /// <summary>
    ///     PDF/A or the attachments need a document date and none was given (use the <c>SOURCE_DATE_EPOCH</c> option or the
    ///     <c>date</c> metadata), so 1970-01-01 is recorded to keep the output reproducible (Info).
    /// </summary>
    public const string NoDocumentDate = "PM0033";

    /// <summary>
    ///     The PDF/A checker of the PDF library found something in the finished file (Warning; Error in a strict project).
    /// </summary>
    public const string PdfAFinding = "PM0034";

    /// <summary>
    ///     A symbol that the bundled fonts do not have was replaced by a look-alike (Info); the message names the
    ///     character and its replacement.
    /// </summary>
    public const string SymbolSubstituted = "PM0035";
}
