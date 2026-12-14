namespace DemaConsulting.PrintMark;

/// <summary>
///     Classifies how serious a <see cref="Diagnostic"/> is, so that callers can decide whether a compile
///     result is usable without parsing message text.
/// </summary>
/// <remarks>
///     The values are ordered from least to most serious, so a caller can compare severities directly.
///     Only <see cref="Error"/> means that no usable output was produced.
/// </remarks>
public enum DiagnosticSeverity
{
    /// <summary>
    ///     A note about a choice the compiler made that does not change the meaning of the document.
    /// </summary>
    Info = 0,

    /// <summary>
    ///     A construct was not rendered as written (for example a table converted to text); the output is complete
    ///     but differs from what the author may have expected.
    /// </summary>
    Warning = 1,

    /// <summary>
    ///     The compiler could not produce the output; no document was written.
    /// </summary>
    Error = 2
}
