namespace DemaConsulting.PrintMark;

/// <summary>
///     PrintMark compiles Markdown files into print-ready, tagged PDF documents in pure C#. The compile pipeline is
///     under construction: this namespace currently offers the input and report types of the pipeline.
/// </summary>
/// <remarks>
///     <para>
///         Start at <c>MarkdownSource</c>, a named piece of Markdown text that can be read from a file. Problems
///         found while compiling are reported as <c>Diagnostic</c> values with a <c>DiagnosticSeverity</c>, a stable
///         code, and the source name and line; PrintMark degrades unsupported Markdown to readable text and reports
///         it instead of failing. <c>PageSize</c> names the supported paper sizes.
///     </para>
///     <para>
///         All types are immutable and safe to share between threads. This namespace documentation is read by
///         ApiMark when it generates the API reference; there is one <c>NamespaceDoc</c> class per public namespace.
///     </para>
/// </remarks>
/// <example>
///     Read a file as a source and describe a problem found in it.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var source = MarkdownSource.FromFile("chapter1.md");
/// var diagnostic = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "A table was converted to text.", source.Name, 12);
/// Console.WriteLine($"{diagnostic.Source}:{diagnostic.Line}: {diagnostic.Message}");
/// </code>
/// </example>
internal static class NamespaceDoc
{
}
