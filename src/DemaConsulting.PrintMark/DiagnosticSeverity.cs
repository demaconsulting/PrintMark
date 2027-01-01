namespace DemaConsulting.PrintMark;

/// <summary>
///     Classifies how serious a <see cref="Diagnostic"/> is, so that callers can decide whether a compile
///     result is usable without parsing message text.
/// </summary>
/// <remarks>
///     The values are ordered from least to most serious, so a caller can compare severities directly. Only
///     <see cref="Error"/> makes <see cref="CompileResult.Success"/> false and stops a project from being compiled. A host can
///     change the severity of a named code (<see cref="CompileOptions.SeverityOverrides"/>), so the value of a diagnostic is
///     the one after the overrides, not the natural one of <see cref="DiagnosticInfo.DefaultSeverity"/>.
/// </remarks>
/// <example>
///     Keep the warnings and errors of a result, and refuse a result that has an error.
///     <code language="csharp">
/// using System;
/// using System.Linq;
/// using DemaConsulting.PrintMark;
///
/// var pdf = new PrintMarkCompiler().Compile([new MarkdownSource("a.md", "# A\n\n&lt;div&gt;raw&lt;/div&gt;\n")], out var result);
/// var notable = result.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).ToList();
/// Console.WriteLine($"{notable.Count} notable of {result.Diagnostics.Count}, success: {result.Success}");
/// </code>
/// </example>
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
    ///     Something that was asked for could not be done. A project that has an error is not compiled (compiling it
    ///     throws <see cref="InvalidOperationException"/>); a compilation of Markdown sources still returns the file,
    ///     without the part that failed, and <see cref="CompileResult.Success"/> is false.
    /// </summary>
    Error = 2
}
