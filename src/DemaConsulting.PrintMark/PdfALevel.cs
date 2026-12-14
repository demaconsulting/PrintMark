namespace DemaConsulting.PrintMark;

/// <summary>
///     The PDF/A-3 conformance level (ISO 19005-3) that a compilation identifies the PDF file with.
/// </summary>
/// <remarks>
///     PrintMark writes the identification and the document-level entries that PDF/A requires, embeds every font, tags
///     the structure, and checks the finished file with the PDF/A checker of the PDF library; the checker finds common
///     problems but is not a full validator. PDF/A combines with the PDF/UA identification that every file has.
/// </remarks>
public enum PdfALevel
{
    /// <summary>
    ///     No PDF/A identification (the default).
    /// </summary>
    None,

    /// <summary>
    ///     PDF/A-3a: level B plus a tagged structure and Unicode text.
    /// </summary>
    A3a,

    /// <summary>
    ///     PDF/A-3b: the visual appearance is reproducible.
    /// </summary>
    A3b,

    /// <summary>
    ///     PDF/A-3u: level B plus Unicode mapping of all text.
    /// </summary>
    A3u
}
