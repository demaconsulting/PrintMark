namespace DemaConsulting.PrintMark;

/// <summary>
///     What a compilation reports besides the PDF file: the problems it found and the size of the document.
/// </summary>
/// <remarks>
///     Compilation does not fail on Markdown it cannot render: it replaces the construct and reports a
///     <see cref="Diagnostic"/>. The caller decides whether a diagnostic matters, usually by looking at the
///     <see cref="Diagnostic.Severity"/>. The result is immutable and safe to share between threads.
/// </remarks>
/// <param name="Diagnostics">
///     The problems and notes found, in the order of the stages that found them (parsing, layout, rendering). Never null;
///     empty when the document compiled without anything to report.
/// </param>
/// <param name="PageCount">The number of pages of the PDF file; at least 1.</param>
public sealed record CompileResult(IReadOnlyList<Diagnostic> Diagnostics, int PageCount)
{
    /// <summary>
    ///     Gets a value indicating whether the compilation produced no diagnostic of severity
    ///     <see cref="DiagnosticSeverity.Error"/>.
    /// </summary>
    /// <value><see langword="true"/> when there is no error; warnings and notes do not make a compilation fail.</value>
    public bool Success => Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);
}
