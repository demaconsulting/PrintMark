namespace DemaConsulting.PrintMark;

/// <summary>
///     What a compilation reports besides the PDF file: the problems it found and the size of the document.
/// </summary>
/// <remarks>
///     Compilation does not fail on Markdown it cannot render: it replaces the construct and reports a
///     <see cref="Diagnostic"/>. The caller decides whether a diagnostic matters, usually by looking at the
///     <see cref="Diagnostic.Severity"/>. The result is immutable and safe to share between threads: it keeps its own
///     read-only copy of the diagnostics, so the list that was passed in can be changed afterwards without effect.
/// </remarks>
/// <example>
///     Print the page count and stop on an error.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var pdf = new PrintMarkCompiler().Compile([new MarkdownSource("a.md", "# A")], out CompileResult result);
/// Console.WriteLine($"{result.PageCount} page(s), success: {result.Success}, {result.Diagnostics.Count} diagnostics");
/// if (!result.Success)
/// {
///     throw new InvalidOperationException("The document has errors.");
/// }
/// </code>
/// </example>
/// <param name="Diagnostics">
///     The problems and notes found, in the order of the stages that found them (parsing, layout, rendering). Must not
///     be null or contain null; empty when the document compiled without anything to report.
/// </param>
/// <param name="PageCount">The number of pages of the PDF file; at least 1.</param>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="Diagnostics"/> is null.</exception>
/// <exception cref="ArgumentException">Thrown when <paramref name="Diagnostics"/> contains null.</exception>
/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="PageCount"/> is less than 1.</exception>
public sealed record CompileResult(IReadOnlyList<Diagnostic> Diagnostics, int PageCount)
{
    /// <summary>
    ///     The copied diagnostics.
    /// </summary>
    private readonly IReadOnlyList<Diagnostic> _diagnostics = CopyDiagnostics(Diagnostics);

    /// <summary>
    ///     The validated page count.
    /// </summary>
    private readonly int _pageCount = CheckPageCount(PageCount);

    /// <summary>
    ///     Gets the problems and notes found, in the order of the stages that found them.
    /// </summary>
    /// <remarks>A read-only copy of the list given when the result was created; never null, empty when there is nothing to report.</remarks>
    public IReadOnlyList<Diagnostic> Diagnostics
    {
        get => _diagnostics;
        init => _diagnostics = CopyDiagnostics(value);
    }

    /// <summary>
    ///     Gets the number of pages of the PDF file.
    /// </summary>
    /// <remarks>The number of pages; at least 1.</remarks>
    public int PageCount
    {
        get => _pageCount;
        init => _pageCount = CheckPageCount(value);
    }

    /// <summary>
    ///     Gets a value indicating whether the compilation produced no diagnostic of severity
    ///     <see cref="DiagnosticSeverity.Error"/>.
    /// </summary>
    /// <remarks><see langword="true"/> when there is no error; warnings and notes do not make a compilation fail.</remarks>
    public bool Success => Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);

    /// <summary>
    ///     Validates and copies a list of diagnostics.
    /// </summary>
    /// <param name="diagnostics">The list to copy.</param>
    /// <returns>A read-only copy.</returns>
    private static IReadOnlyList<Diagnostic> CopyDiagnostics(IReadOnlyList<Diagnostic> diagnostics)
    {
        var copy = ReadOnlyCopy.Of(diagnostics);
        if (copy.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("The diagnostics must not contain null.", nameof(diagnostics));
        }

        return copy;
    }

    /// <summary>
    ///     Validates a page count.
    /// </summary>
    /// <param name="pageCount">The page count to check.</param>
    /// <returns>The page count.</returns>
    private static int CheckPageCount(int pageCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageCount, 1);
        return pageCount;
    }
}
