namespace DemaConsulting.PrintMark;

/// <summary>
///     The phase of a compilation that a <see cref="CompileProgress"/> report is about.
/// </summary>
/// <remarks>
///     The phases are reported in the order of this enumeration for one compilation. <see cref="Layout"/> and
///     <see cref="Pagination"/> repeat in full when the layout needs another run (a contents page or a cross-reference to a
///     later page whose number moved); <see cref="Parsing"/>, <see cref="Rendering"/>, <see cref="Checking"/>, and
///     <see cref="Writing"/> are reported once, and <see cref="Writing"/> only by the overloads that write the file or the
///     stream. Each report is made synchronously on the compiling thread at the start of the phase that it describes. A
///     <see cref="Progress{T}"/> posts its handler to the <see cref="SynchronizationContext"/> that it captured, so its
///     handler runs later; a host that cancels from the callback at a phase and needs that exact boundary to stop must
///     pass a synchronous <see cref="IProgress{T}"/> implementation (see <see cref="CompileProgress"/>).
/// </remarks>
/// <example>
///     Tell the phases apart in a progress callback.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var progress = new Progress&lt;CompileProgress&gt;(report =>
/// {
///     var what = report.Phase switch
///     {
///         CompilePhase.Parsing => "reading the Markdown",
///         CompilePhase.Layout => $"laying out part {report.Part} of {report.PartCount}",
///         CompilePhase.Pagination => $"placing page {report.Page}",
///         CompilePhase.Rendering => $"drawing page {report.Page} of {report.PageCount}",
///         CompilePhase.Checking => "checking the PDF file",
///         _ => "writing the PDF file"
///     };
///     Console.WriteLine(what);
/// });
/// new PrintMarkCompiler().Compile([new MarkdownSource("a.md", "# A")], out _, progress);
/// </code>
/// </example>
public enum CompilePhase
{
    /// <summary>
    ///     The Markdown of the sources is parsed into the document model; reported once, before the first source is parsed.
    /// </summary>
    Parsing,

    /// <summary>
    ///     The blocks of a part are laid out (this is where pictures and diagrams are drawn); reported once for each part, at
    ///     its start, and again for every part when the layout runs again.
    /// </summary>
    Layout,

    /// <summary>
    ///     A page is placed (its furniture, numbers, and links are settled); reported once for each page, and again for every
    ///     page when the layout runs again.
    /// </summary>
    Pagination,

    /// <summary>
    ///     A page is written to the PDF file; reported once for each page.
    /// </summary>
    Rendering,

    /// <summary>
    ///     The finished file is checked for accessibility (and, for PDF/A, conformance); reported once.
    /// </summary>
    Checking,

    /// <summary>
    ///     The finished file is about to be written to the stream or the file; reported once, just before the write, and
    ///     only by the overloads that write. The token is checked before and after the report, so a synchronous callback can
    ///     still cancel from this report and nothing is written then; a <see cref="Progress{T}"/> handler runs later and may
    ///     be too late to stop the write.
    /// </summary>
    Writing
}
