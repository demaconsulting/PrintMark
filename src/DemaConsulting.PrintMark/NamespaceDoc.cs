namespace DemaConsulting.PrintMark;

/// <summary>
///     PrintMark compiles Markdown files into print-ready, tagged PDF documents in pure C#, without Pandoc, a headless
///     browser, or any other external program.
/// </summary>
/// <remarks>
///     <para>
///         Start at <c>PrintMarkCompiler</c>: create one with <c>CompileOptions</c> (title, author, subject, keywords,
///         language, paper size, justification, heading numbers, and optionally a creation date), then call
///         <c>Compile</c> with a list of <c>MarkdownSource</c> values (named Markdown text, optionally read from a file)
///         and a stream, a file path, or nothing to get the bytes of the PDF file. The <c>CompileResult</c> reports the
///         page count and the <c>Diagnostic</c> values found. PrintMark degrades Markdown it cannot render yet (tables,
///         images, HTML, footnotes) to readable text and reports it with a stable code instead of failing.
///     </para>
///     <para>
///         The PDF file is tagged for accessibility (headings, paragraphs, lists, quotations, code, and links), embeds
///         the bundled Liberation fonts as subsets, and is identical for identical input and options (on the same .NET
///         runtime). All types are immutable and safe to share between threads. This namespace documentation is read by
///         ApiMark when it generates the API reference; there is one <c>NamespaceDoc</c> class per public namespace.
///     </para>
/// </remarks>
/// <example>
///     Compile a Markdown file to a PDF file and print what the compiler reports.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var compiler = new PrintMarkCompiler(new CompileOptions { Title = "User Guide", PageSize = PageSize.A4 });
/// var result = compiler.Compile([MarkdownSource.FromFile("guide.md")], "guide.pdf");
/// Console.WriteLine($"{result.PageCount} pages");
/// foreach (var diagnostic in result.Diagnostics)
/// {
///     Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code} {diagnostic.Source}:{diagnostic.Line}: {diagnostic.Message}");
/// }
/// </code>
/// </example>
internal static class NamespaceDoc
{
}
