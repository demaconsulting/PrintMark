namespace DemaConsulting.PrintMark;

/// <summary>
///     What PrintMark promises about one diagnostic code: its name, the severity it usually has, whether strict mode makes
///     its warnings errors, and a one-line meaning. The entries are listed by <see cref="DiagnosticCatalog"/>.
/// </summary>
/// <remarks>
///     <para>
///         The values describe the code and not one diagnostic: a single <see cref="Diagnostic"/> of the code can have
///         another severity (for example a code whose usual severity is <see cref="DiagnosticSeverity.Warning"/> is an
///         <see cref="DiagnosticSeverity.Error"/> in a strict project). Instances are immutable and safe to share between
///         threads.
///     </para>
///     <para>
///         The <see cref="Code"/>, the <see cref="Name"/>, and the <see cref="DefaultSeverity"/> of a released entry never
///         change (see <see cref="DiagnosticCodes"/>); the <see cref="Summary"/> may be reworded.
///     </para>
/// </remarks>
/// <example>
///     Print the table of the codes that a strict build turns into errors.
///     <code language="csharp">
/// using System;
/// using System.Linq;
/// using DemaConsulting.PrintMark;
///
/// foreach (var info in DiagnosticCatalog.All.Where(i => i.EscalatesInStrict))
/// {
///     Console.WriteLine($"{info.Code} {info.Name}: {info.Summary}");
/// }
/// </code>
/// </example>
/// <param name="Code">The code, <c>PM</c> followed by four digits, for example <c>PM0006</c>.</param>
/// <param name="Name">
///     The name of the constant of <see cref="DiagnosticCodes"/> that holds the code, for example
///     <c>UnsupportedLinkTarget</c>.
/// </param>
/// <param name="DefaultSeverity">
///     The severity that a diagnostic of the code usually has. A code that is reported in more than one severity lists the
///     most usual one; a retired code lists the severity that it had.
/// </param>
/// <param name="EscalatesInStrict">
///     <see langword="true"/> when a diagnostic of the code whose severity is <see cref="DiagnosticSeverity.Warning"/> is
///     an <see cref="DiagnosticSeverity.Error"/> in strict mode, and <see langword="false"/> when strict mode leaves the
///     severity as it is (notes, and warnings such as an HTML tag, whose text is not lost).
/// </param>
/// <param name="Summary">One line, at most 100 characters, that says what the code reports.</param>
/// <param name="IsRetired">
///     <see langword="true"/> when the code is no longer reported; its constant stays defined and is marked
///     <see cref="ObsoleteAttribute"/>.
/// </param>
public sealed record DiagnosticInfo(
    string Code,
    string Name,
    DiagnosticSeverity DefaultSeverity,
    bool EscalatesInStrict,
    string Summary,
    bool IsRetired);
