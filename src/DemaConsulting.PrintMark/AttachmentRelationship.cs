namespace DemaConsulting.PrintMark;

/// <summary>
///     How a file that is embedded in the PDF file relates to the document: the <c>AFRelationship</c> of an associated
///     file in PDF/A-3 (ISO 19005-3).
/// </summary>
/// <remarks>
///     The library has its own enumeration, so that its public API does not expose the type of the PDF library (which
///     has more values that a host has no use for here). The value is written to the file as it is; it changes nothing
///     about how the file is laid out. Use it with <see cref="AttachmentSource.Relationship"/>.
/// </remarks>
public enum AttachmentRelationship
{
    /// <summary>
    ///     The relationship is not known or not stated.
    /// </summary>
    Unspecified = 0,

    /// <summary>
    ///     The file is the source that the document was made from (for example the Markdown text).
    /// </summary>
    Source,

    /// <summary>
    ///     The file is data that the document presents or was computed from (for example a JSON or CSV record).
    /// </summary>
    Data,

    /// <summary>
    ///     The file is another representation of the content of the document (for example the same content as XML).
    /// </summary>
    Alternative,

    /// <summary>
    ///     The file adds to the document without being its source, data, or another form of it. This is the default of
    ///     <see cref="AttachmentSource.Relationship"/>.
    /// </summary>
    Supplement
}
