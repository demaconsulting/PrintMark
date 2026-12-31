namespace DemaConsulting.PrintMark;

/// <summary>
///     One report of the progress of a compilation: the phase, and the part and the page that it is about.
/// </summary>
/// <remarks>
///     <para>
///         A field that does not apply to a report is 0 (or <see langword="null"/> for <paramref name="PartId"/>), and a
///         count that is not known yet is 0: <paramref name="PartCount"/> is 0 until the parts are known (during
///         <see cref="CompilePhase.Parsing"/>), and <paramref name="PageCount"/> is 0 while the layout is still deciding the
///         pages, so the first runs of the layout report the page count of the run that is in progress.
///     </para>
///     <para>
///         The report is a small value, so reporting allocates nothing. The compiler calls
///         <see cref="IProgress{T}.Report(T)"/> synchronously on the thread that compiles, at the boundary that the report
///         describes, and starts no thread of its own; an exception that the callback throws ends the compilation and
///         nothing is written. A callback that cancels the <see cref="CancellationToken"/> of the compilation stops it at the
///         next check, but only a synchronous <see cref="IProgress{T}"/> implementation (a class that does its work in
///         <c>Report</c>) makes that the boundary of the report itself: a <see cref="Progress{T}"/> captures the
///         <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later, and the cancellation is
///         cooperative: it is seen at a later boundary, and one that arrives after the <see cref="CompilePhase.Writing"/>
///         report may be too late to stop the write. The cancellation is cooperative through the token in every case.
///     </para>
/// </remarks>
/// <example>
///     Print a line for every page that is drawn.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var progress = new Progress&lt;CompileProgress&gt;(report =>
/// {
///     if (report.Phase == CompilePhase.Rendering)
///     {
///         Console.WriteLine($"page {report.Page} of {report.PageCount} (part {report.PartId})");
///     }
/// });
/// var result = new PrintMarkCompiler().Compile([new MarkdownSource("a.md", "# A")], out _, progress);
/// Console.WriteLine(result.Length);
/// </code>
/// </example>
/// <param name="Phase">The phase that is starting.</param>
/// <param name="PartId">
///     The identifier of the part (the <c>id</c> of the part of a project, <c>body</c> for plain sources) for the phases
///     <see cref="CompilePhase.Layout"/>, <see cref="CompilePhase.Pagination"/>, and <see cref="CompilePhase.Rendering"/>;
///     <see langword="null"/> when there is none (a page without a part, and the other phases).
/// </param>
/// <param name="Part">The 1-based number of the part in the document; 0 when it does not apply.</param>
/// <param name="PartCount">The number of parts of the document; 0 when it is not known yet.</param>
/// <param name="Page">The 1-based number of the page, counted from the first page of the file; 0 when it does not apply.</param>
/// <param name="PageCount">The number of pages; 0 while it is not known.</param>
public readonly record struct CompileProgress(
    CompilePhase Phase,
    string? PartId,
    int Part,
    int PartCount,
    int Page,
    int PageCount);
