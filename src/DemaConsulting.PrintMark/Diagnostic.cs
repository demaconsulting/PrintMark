namespace DemaConsulting.PrintMark;

/// <summary>
///     One problem or note that PrintMark reports while compiling Markdown, located at the source text that caused it.
/// </summary>
/// <remarks>
///     <para>
///         Diagnostics exist so that PrintMark never fails silently and never fails hard on unsupported Markdown:
///         the compiler degrades the construct to a sensible fallback and reports it here, leaving the decision
///         whether that matters to the caller (the command-line tool prints them as <c>file:line</c> messages).
///     </para>
///     <para>
///         The <see cref="Code"/> is a stable identifier (<c>PM</c> followed by four digits) that callers can match
///         on; the <see cref="Message"/> is human-readable text that may change between releases. Instances are
///         immutable and safe to share between threads.
///     </para>
/// </remarks>
/// <param name="Severity">How serious the diagnostic is.</param>
/// <param name="Code">Stable identifier of the kind of diagnostic, for example <c>PM0001</c>. Never empty.</param>
/// <param name="Message">Human-readable description of the problem and of the fallback that was applied.</param>
/// <param name="Source">
///     Name of the <see cref="MarkdownSource"/> the diagnostic refers to, or <see langword="null"/> when it applies to
///     the document as a whole.
/// </param>
/// <param name="Line">
///     One-based line number in <paramref name="Source"/> where the construct starts, or <see langword="null"/> when
///     there is no specific line.
/// </param>
public sealed record Diagnostic(
    DiagnosticSeverity Severity,
    string Code,
    string Message,
    string? Source,
    int? Line);
