using System.Globalization;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Navigation;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark;

/// <summary>
///     Compiles Markdown into a print-ready, tagged PDF file: the entry point of the library.
/// </summary>
/// <remarks>
///     <para>
///         A compiler holds a set of <see cref="CompileOptions"/> and turns lists of <see cref="MarkdownSource"/> into
///         PDF files. Several sources are compiled as one document in the order supplied. Compilation runs the stages
///         in sequence: the Markdown is parsed into a document model, the document is laid out on pages with the
///         built-in theme and the bundled fonts, and the pages are rendered as a PDF file with the structure of the
///         document recorded as tags (headings, paragraphs, lists, quotations, code, links) so that assistive
///         technology can read it. The finished file is then checked with the accessibility checker of the PDF library,
///         and any finding is reported as a warning.
///     </para>
///     <para>
///         <b>Problems.</b> Markdown has no syntax errors, and constructs that PrintMark cannot render (HTML, images
///         in table cells and headings, pictures that cannot be read or drawn) are replaced by readable text and reported in <see cref="CompileResult.Diagnostics"/>; a
///         compilation never fails because of the content of the Markdown. Programming errors are reported with
///         exceptions: a null or empty list of sources, a null source, two sources with the same name, and invalid
///         options throw <see cref="ArgumentException"/> (or a subclass). Problems with files and streams surface as the
///         .NET exceptions of the operation (<see cref="IOException"/> and its subclasses).
///     </para>
///     <para>
///         <b>Sources.</b> The <c>sources</c> parameter of the overloads for Markdown is an
///         <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>: pass an array
///         (<c>new[] { source }</c>), a <see cref="List{T}"/>, or a collection expression written directly in the call
///         (<c>Compile([source], out var result)</c>). A collection expression has no type of its own, so it cannot
///         initialize a <c>var</c> variable (compiler error CS9176): declare the variable as <c>MarkdownSource[]</c> or
///         <c>IReadOnlyList&lt;MarkdownSource&gt;</c>, or use <c>new[] { ... }</c>.
///     </para>
///     <para>
///         <b>Files.</b> The library touches a file only through a <see cref="Scope"/> that the caller creates and
///         owns (<see cref="MarkdownSource.FromFile(Scope, string)"/> reads a file, and
///         <see cref="Compile(IReadOnlyList{MarkdownSource}, Scope, string)"/> writes the PDF file), so the caller
///         chooses the base folder for relative paths, the link mode (follow, within, or block), and the allowed
///         roots for every file the library reads or writes. The overloads that take a stream or return bytes write no
///         file, and a compilation can be done entirely in memory: the Markdown as <see cref="MarkdownSource"/> values, and
///         everything else that the content names (the picture files of the Markdown, the data files and includes of
///         a diagram or an SVG, the font files and images of the <see cref="CompileOptions.Themes"/>) read through the
///         <see cref="CompileOptions.Resources"/> resolver, which is a <see cref="MemoryResources"/> that holds them, a
///         <see cref="Scope"/>, or an overlay of the two (<see cref="CompileOptions.ImageScope"/> is the older way to give a
///         scope). With neither set, these overloads access no file at all: a picture or a font that is a file is then
///         reported as a diagnostic, and a diagram written in the Markdown is still drawn, as vector graphics, in memory.
///         A diagram that cannot be drawn as vectors is drawn as pixels (warning <c>PM0038</c>). A compilation of a loaded
///         project reads the picture files of the Markdown through the scope that loaded the project.
///     </para>
///     <para>
///         <b>Fonts.</b> The bundled fonts cover Latin, Greek, Cyrillic, symbols, mathematics, and emoji, not the ideographs of
///         Chinese and Japanese, Hangul, or the scripts that need shaping. A character that no font has is replaced by a
///         question mark and reported (<c>PM0035</c>). To draw such a character, name a font of the theme in
///         <c>typography.fallback-fonts</c> (read through the content scope) or give the bytes of a font in
///         <see cref="CompileOptions.FallbackFonts"/> (the host route, for a program with no theme folder; the compiler
///         loads them once and applies them to compilations of sources and of a project). The order is the bundled fonts, the
///         fonts of the theme, the fonts of the host, the installed fonts (only with
///         <see cref="CompileOptions.UseSystemFonts"/>), and then the question mark, so the output is the same on every
///         machine unless installed fonts are on.
///     </para>
///     <para>
///         <b>Reproducible output.</b> The same sources and options always give the same bytes for one PrintMark version
///         on any machine and operating system, and on the same .NET runtime: nothing depends on the clock, the machine,
///         the user, the time zone, the culture, or random values, and a creation date is recorded only
///         when the options supply one (or the <c>date</c> metadata does, for PDF/A and attachments). PDF/A and embedded
///         files need a date: without any, the fixed date 1970-01-01 is recorded and reported as PM0033; the clock is
///         never used. <see cref="CompileOptions.ModificationDate"/> and <see cref="CompileOptions.DocumentId"/> fix the
///         modification date and the first part of the file identifier. Two runtimes can compress the streams of the file
///         differently, so with compressed streams the output of
///         two runtimes is equivalent (the same decoded content) but not necessarily byte-identical, while with
///         <c>CompressStreams</c> <see langword="false"/> it is the same; see
///         <see cref="CompileOptions.CompressStreams"/>. Identical bytes are not promised across PrintMark versions, or
///         with <see cref="CompileOptions.UseSystemFonts"/>. The help card <c>project/determinism</c> has the full statement.
///     </para>
///     <para>
///         <b>Cancellation and progress.</b> Every <c>Compile</c> overload has a twin that takes an
///         <see cref="IProgress{T}"/> of <see cref="CompileProgress"/> (or <see langword="null"/>) and a
///         <see cref="CancellationToken"/> after the other parameters (and the <c>Load</c> overloads of
///         <see cref="PrintMarkProject"/> have a twin that takes a token), for a host that runs the compiler in its own
///         process. The overloads without them are unchanged from earlier versions, so a program built against an earlier
///         version keeps working without a rebuild. To pass only a token, pass <see langword="null"/> for the progress:
///         <c>Compile(sources, stream, null, token)</c>. Canceling the token throws <see cref="OperationCanceledException"/> at the next boundary (before any
///         work, at each part, page, block, file, and diagram, and before the output is written), and CanvasNet stops inside
///         a long diagram too. A cancelled compilation is never a diagnostic and writes nothing: no stream bytes, no file,
///         and no temporary file, and a file that already exists is left as it was. The output bytes are the same with and
///         without a token and a progress callback. The token belongs to one call, not to the compiler, so one compiler
///         (and one loaded project) serves compilations that are cancelled independently.
///     </para>
///     <para>
///         <b>The progress contract.</b> <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling
///         thread, at the boundary that the report describes, in the order of <see cref="CompilePhase"/>, and the library
///         starts no thread of its own. A <see cref="Progress{T}"/> captures the <see cref="SynchronizationContext"/> and
///         posts its handler, so the handler runs later, not at that boundary. A host that cancels from the callback and
///         needs the cancellation to take effect at that exact boundary must pass a synchronous
///         <see cref="IProgress{T}"/> implementation (a class that does its work in <c>Report</c>). With a
///         <see cref="Progress{T}"/> the cancellation still works, but it is cooperative: the token is seen at a later
///         boundary, and a cancellation that arrives after the <see cref="CompilePhase.Writing"/> report may be too late to
///         stop the write. In every case the cancellation is cooperative through the <see cref="CancellationToken"/>.
///     </para>
///     <para>
///         A compiler is immutable and safe to use from several threads at once; every compilation works on its own data.
///     </para>
/// </remarks>
/// <example>
///     Compile a Markdown file to a PDF file and print what the compiler reports.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// using var scope = Scope.Trusted();
/// var compiler = new PrintMarkCompiler(new CompileOptions { Title = "User Guide", PageSize = PageSize.A4 });
/// var result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], scope, "guide.pdf");
/// foreach (var diagnostic in result.Diagnostics)
/// {
///     Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
/// }
/// </code>
/// </example>
#pragma warning disable S4136 // The shared pipeline sits between the overloads for sources and the overloads for projects
public sealed class PrintMarkCompiler
{
    /// <summary>
    ///     The title used when the options give none and the document offers no better one.
    /// </summary>
    private const string UntitledDocument = "Untitled";

    /// <summary>
    ///     The metadata key that switches TeX math off (<c>canvasnet-math: false</c>), the key of the CanvasNet Pandoc filter.
    /// </summary>
    private const string MathMetadataKey = "canvasnet-math";

    /// <summary>
    ///     The longest part of a language tag between hyphens that is accepted.
    /// </summary>
    private const int MaximumSubtagLength = 8;

    /// <summary>
    ///     The options of this compiler; the options object keeps its own read-only copy of the keyword list, so the
    ///     caller cannot change them later.
    /// </summary>
    private readonly CompileOptions _options;

    /// <summary>
    ///     The fallback fonts of the host, loaded on the first compilation that has the option (once for the compiler) with
    ///     the diagnostics of loading, which every compilation reports so that each result is self-contained. The loaded fonts are
    ///     immutable, so concurrent compilations share them as they share the fonts of a loaded project.
    /// </summary>
    private readonly Lazy<(CustomFonts Fonts, IReadOnlyList<Diagnostic> Diagnostics)> _hostFonts;
    /// <summary>
    ///     Initializes a new instance of the <see cref="PrintMarkCompiler"/> class.
    /// </summary>
    /// <param name="options">
    ///     The options of every compilation of this compiler, or <see langword="null"/> for the defaults.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     Thrown when the title is empty or white space, the language is not a valid language tag, a keyword is null, the
    ///     link base address is not an absolute http or https address, the document identifier is not 32 hexadecimal digits,
    ///     or <see cref="CompileOptions.SeverityOverrides"/>
    ///     names a code that <see cref="DiagnosticCatalog"/> does not define or a severity that is not defined.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page size or the PDF/A level is not a defined value, or a resource limit is negative.</exception>
    public PrintMarkCompiler(CompileOptions? options = null)
    {
        _options = options ?? new CompileOptions();
        _hostFonts = new Lazy<(CustomFonts, IReadOnlyList<Diagnostic>)>(
            () =>
            {
                var problems = new List<Diagnostic>();
                var fonts = CustomFonts.LoadHost(_options.FallbackFonts, problems, _options.ResourceLimits);
                return (fonts, problems);
            },
            LazyThreadSafetyMode.ExecutionAndPublication);
        // Reject invalid options now, where the mistake is, rather than in the middle of a compilation
        _ = SeverityPolicy.Validated(_options.SeverityOverrides, nameof(options));
        if (_options.ResourceLimits is { } limits)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(limits.MaxBytes);
            if (limits.MaxCount is < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), limits.MaxCount, "The limit on the number of resources must not be negative.");
            }
        }

        if (_options.Title is not null && string.IsNullOrWhiteSpace(_options.Title))
        {
            throw new ArgumentException("The title must not be empty or white space.", nameof(options));
        }

        if (!IsLanguageTag(_options.Language))
        {
            throw new ArgumentException(
                $"'{_options.Language}' is not a language tag such as 'en-US'.",
                nameof(options));
        }

        if (_options.PageSize is { } pageSize && !Enum.IsDefined(pageSize))
        {
            throw new ArgumentOutOfRangeException(nameof(options), pageSize, "Unknown page size.");
        }

        if (_options.PdfA is { } pdfA && !Enum.IsDefined(pdfA))
        {
            throw new ArgumentOutOfRangeException(nameof(options), pdfA, "Unknown PDF/A level.");
        }

        if (_options.LinkBaseUrl is not null && !LinkTargets.IsValidBaseUrl(_options.LinkBaseUrl))
        {
            throw new ArgumentException(
                $"The link base address must be an absolute http or https address such as 'https://example.com/repo/blob/main/', not '{_options.LinkBaseUrl}'.",
                nameof(options));
        }
        if (_options.Keywords.Any(keyword => keyword is null))
        {
            throw new ArgumentException("The keywords must be a list without null entries.", nameof(options));
        }

        if (_options.DocumentId is not null && !IsDocumentId(_options.DocumentId))
        {
            throw new ArgumentException(
                $"The document identifier must be exactly 32 hexadecimal digits, not '{_options.DocumentId}'.",
                nameof(options));
        }
    }

    /// <summary>
    ///     Tests whether a text is a document identifier: exactly 32 hexadecimal digits (16 bytes), in either case.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns><see langword="true"/> for 32 ASCII hexadecimal digits.</returns>
    internal static bool IsDocumentId(string value) => value.Length == 32 && value.All(char.IsAsciiHexDigit);

    /// <summary>
    ///     Compiles Markdown sources into a PDF file and writes it to a stream.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Compile(IReadOnlyList{MarkdownSource}, Stream, IProgress{CompileProgress}, CancellationToken)"/>
    ///     with no progress callback and no cancellation, which is the signature that a program built against an earlier
    ///     version of the library calls (it is kept, so such a program keeps working without a rebuild). Use the other
    ///     overload to observe the progress or to cancel; it holds the full description and the examples of the options,
    ///     the resolver, and the files.
    /// </remarks>
    /// <example>
    ///     Compile in-memory Markdown to a stream.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var output = new MemoryStream();
    /// var result = new PrintMarkCompiler().Compile([new MarkdownSource("note.md", "# Note\n\nHello.\n")], output);
    /// Console.WriteLine($"{output.Length} bytes, {result.PageCount} page(s)");
    /// </code>
    /// </example>
    /// <param name="sources">
    ///     The Markdown sources, in document order, as an <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>
    ///     (an array, a list, or a collection expression in the call). Must not be null or empty or contain null.
    /// </param>
    /// <param name="output">
    ///     The stream that receives the PDF file; must be writable. The stream is not closed. Nothing is written when
    ///     the compilation throws.
    /// </param>
    /// <returns>The diagnostics and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name, or
    ///     when <paramref name="output"/> cannot be written to.
    /// </exception>
    /// <exception cref="IOException">Thrown when writing to <paramref name="output"/> fails.</exception>
    public CompileResult Compile(IReadOnlyList<MarkdownSource> sources, Stream output) =>
        Compile(sources, output, null, CancellationToken.None);

    /// <summary>
    ///     Compiles Markdown sources into a PDF file with progress reports and cancellation, and writes it to a stream.
    /// </summary>
    /// <remarks>
    ///     No file is written. The whole PDF file is built in memory first and then written to the stream in one piece, so
    ///     a compilation that throws leaves the stream as it was. Use it for a response body, a network stream, or a file
    ///     that the caller opens itself. The themes of <see cref="CompileOptions.Themes"/> apply, and so does the resolver
    ///     of <see cref="CompileOptions.Resources"/> (or the older <see cref="CompileOptions.ImageScope"/>): the picture
    ///     files of the Markdown, the data files of its diagrams, and a font file or an image that a theme names are read
    ///     only through it, so this overload reads files when it is set and accesses no file when it is
    ///     <see langword="null"/>. With a <see cref="MemoryResources"/> the whole compilation is in memory (the third
    ///     example). The second example reads a picture beside the Markdown file through a scope.
    /// </remarks>
    /// <example>
    ///     Compile in-memory Markdown to a stream.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var output = new MemoryStream();
    /// var result = new PrintMarkCompiler().Compile([new MarkdownSource("note.md", "# Note\n\nHello.\n")], output);
    /// Console.WriteLine($"{output.Length} bytes, {result.PageCount} page(s)");
    /// </code>
    /// </example>
    /// <example>
    ///     Compile to a stream and let the compilation read the pictures beside the Markdown file: the stream overload
    ///     writes no file, and the resolver in <see cref="CompileOptions.Resources"/> (here a confined scope) is the only way
    ///     it reads one.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// var folder = Path.GetFullPath("docs"); // the root must already exist, or Scope.Contained throws PathException
    /// using var scope = Scope.Contained(folder, [folder], LinkMode.Within);
    /// var compiler = new PrintMarkCompiler(new CompileOptions { Resources = scope });
    ///
    /// using var output = new MemoryStream();
    /// var result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], output);
    /// foreach (var diagnostic in result.Diagnostics)
    /// {
    ///     Console.WriteLine($"{diagnostic.Code}: {diagnostic.Message}"); // PM0024 for a picture that cannot be read
    /// }
    /// </code>
    /// </example>
    /// <example>
    ///     Compile with no file at all: the Markdown, a picture, and a chart data file are all held in memory, and the
    ///     references of a Markdown source start from its name (here the folder <c>docs</c>).
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// var resources = new MemoryResources().Add("docs/data.csv", "a,b\nA,3\nB,5\n");
    /// var markdown = "# Report\n\n```vega-lite\n{\"data\":{\"url\":\"data.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";
    /// var compiler = new PrintMarkCompiler(new CompileOptions { Resources = resources });
    ///
    /// using var output = new MemoryStream();
    /// var result = compiler.Compile([new MarkdownSource("docs/report.md", markdown)], output);
    /// Console.WriteLine($"{output.Length} bytes, {result.PageCount} page(s), success: {result.Success}");
    /// </code>
    /// </example>
    /// <example>
    ///     Compile with a progress callback and a time limit: the compilation reports each page that it draws, and throws
    ///     <see cref="OperationCanceledException"/> (writing nothing to the stream) when the token is cancelled first.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using System.Threading;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    /// var progress = new Progress&lt;CompileProgress&gt;(report =>
    /// {
    ///     if (report.Phase == CompilePhase.Rendering)
    ///     {
    ///         Console.WriteLine($"page {report.Page} of {report.PageCount}");
    ///     }
    /// });
    ///
    /// using var output = new MemoryStream();
    /// try
    /// {
    ///     new PrintMarkCompiler().Compile([new MarkdownSource("note.md", "# Note\n\nHello.\n")], output, progress, limit.Token);
    /// }
    /// catch (OperationCanceledException)
    /// {
    ///     Console.WriteLine($"cancelled, {output.Length} bytes written"); // 0
    /// }
    /// </code>
    /// </example>
    /// <param name="sources">
    ///     The Markdown sources, in document order, as an <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>
    ///     (an array, a list, or a collection expression in the call). Must not be null or empty or contain null.
    /// </param>
    /// <param name="output">
    ///     The stream that receives the PDF file; must be writable. The stream is not closed. Nothing is written when
    ///     the compilation throws, and so nothing is written when it is cancelled.
    /// </param>
    /// <param name="progress">
    ///     Receives a <see cref="CompileProgress"/> report at the start of each phase, part, and page (see
    ///     <see cref="CompilePhase"/> for the order), or <see langword="null"/> for none.
    ///     <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling thread, at the boundary that the report
    ///     describes; an exception that it throws ends the compilation and nothing is written. A <see cref="Progress{T}"/> captures the
    ///     <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a host that cancels from the
    ///     callback and needs the cancellation to take effect at that exact boundary passes its own synchronous
    ///     <see cref="IProgress{T}"/> implementation (with <see cref="Progress{T}"/> the cancellation still works, but it is
    ///     cooperative and is seen at a later boundary, and one that arrives after the <see cref="CompilePhase.Writing"/> report may be too late to stop the write).
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancels the compilation; it is checked before any work, at every part, page, block, file, and diagram, and
    ///     before the stream is written.
    /// </param>
    /// <returns>The diagnostics and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name, or
    ///     when <paramref name="output"/> cannot be written to.
    /// </exception>
    /// <exception cref="IOException">Thrown when writing to <paramref name="output"/> fails.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is cancelled; it is never turned into a diagnostic, and nothing
    ///     is written to <paramref name="output"/>. Once the write to the stream has started it runs to the end.
    /// </exception>
    public CompileResult Compile(IReadOnlyList<MarkdownSource> sources, Stream output, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The output stream cannot be written to.", nameof(output));
        }

        // Build the whole file in memory first, so a failure never leaves a partial file in the stream
        var control = new CompileControl(cancellationToken, progress);
        var bytes = CompileCore(sources, null, null, control, out var result);

        // The last check, which is also the report: after it, nothing stops the write
        control.Advance(new CompileProgress(CompilePhase.Writing, null, 0, 0, 0, result.PageCount));
        output.Write(bytes, 0, bytes.Length);
        return result;
    }

    /// <summary>
    ///     Compiles Markdown sources into a PDF file and writes it to a file path through a file scope.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Compile(IReadOnlyList{MarkdownSource}, Scope, string, IProgress{CompileProgress}, CancellationToken)"/>
    ///     with no progress callback and no cancellation, which is the signature that a program built against an earlier
    ///     version of the library calls (it is kept, so such a program keeps working without a rebuild). Use the other
    ///     overload to observe the progress or to cancel; it holds the full description of the scope and the file.
    /// </remarks>
    /// <example>
    ///     Compile two Markdown files to one PDF file inside a contained folder.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// var folder = Path.GetFullPath("docs"); // the root must already exist, or Scope.Contained throws PathException
    /// using var scope = Scope.Contained(folder, [folder], LinkMode.Within);
    /// var sources = new[] { MarkdownSource.FromFile(scope, "intro.md"), MarkdownSource.FromFile(scope, "usage.md") };
    /// var result = new PrintMarkCompiler().Compile(sources, scope, "out/manual.pdf");
    /// Console.WriteLine($"{result.PageCount} pages, success: {result.Success}");
    /// </code>
    /// </example>
    /// <param name="sources">
    ///     The Markdown sources, in document order, as an <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>
    ///     (an array, a list, or a collection expression in the call). Must not be null or empty or contain null.
    /// </param>
    /// <param name="scope">The file scope through which the file is written. Must not be null; the caller owns it.</param>
    /// <param name="outputPath">The path of the PDF file to write; an existing file is replaced.</param>
    /// <returns>The diagnostics and the page count.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="sources"/>, <paramref name="scope"/>, or <paramref name="outputPath"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name, or
    ///     when <paramref name="outputPath"/> is empty, white space, or malformed (<see cref="PathException"/>), or when it is
    ///     a file that the compilation read (a source, an include, a picture, diagram data, a font, by file identity, also
    ///     through links and hard links); nothing is written.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Thrown when the scope refuses the path (<see cref="PathAccessException"/>) or the caller may not write the
    ///     file.
    /// </exception>
    /// <exception cref="IOException">Thrown when the file cannot be written, or when a file exists at <paramref name="outputPath"/> and its identity cannot be found.</exception>
    public CompileResult Compile(IReadOnlyList<MarkdownSource> sources, Scope scope, string outputPath) =>
        Compile(sources, scope, outputPath, null, CancellationToken.None);

    /// <summary>
    ///     Compiles Markdown sources into a PDF file with progress reports and cancellation, and writes it to a file path through a file scope.
    /// </summary>
    /// <remarks>
    ///     The scope decides everything about the path: a relative path is resolved against the base folder of the
    ///     scope, and the link mode and roots of the scope govern where the file may be written. The file is written
    ///     atomically by the scope: to a temporary file in the folder of <paramref name="outputPath"/>, which then
    ///     replaces the destination in one step. A missing folder is created, a symbolic link or hard link at the
    ///     destination is replaced and never written through, and a failed compilation or write leaves an existing
    ///     file untouched and leaves no temporary file. The scope is also the scope through which the image files of the
    ///     Markdown, and the font files and images of <see cref="CompileOptions.Themes"/>, are read, unless
    ///     <see cref="CompileOptions.Resources"/> is set: that resolver then reads the content and the scope only writes the
    ///     PDF file (set it to <c>memory.Overlay(scope)</c> to serve some files from memory and the rest from the scope).
    /// </remarks>
    /// <example>
    ///     Compile two Markdown files to one PDF file inside a contained folder.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// var folder = Path.GetFullPath("docs"); // the root must already exist, or Scope.Contained throws PathException
    /// using var scope = Scope.Contained(folder, [folder], LinkMode.Within);
    /// var sources = new[] { MarkdownSource.FromFile(scope, "intro.md"), MarkdownSource.FromFile(scope, "usage.md") };
    /// var result = new PrintMarkCompiler().Compile(sources, scope, "out/manual.pdf");
    /// Console.WriteLine($"{result.PageCount} pages, success: {result.Success}");
    /// </code>
    /// </example>
    /// <param name="sources">
    ///     The Markdown sources, in document order, as an <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>
    ///     (an array, a list, or a collection expression in the call). Must not be null or empty or contain null.
    /// </param>
    /// <param name="scope">The file scope through which the file is written. Must not be null; the caller owns it.</param>
    /// <param name="outputPath">The path of the PDF file to write; an existing file is replaced.</param>
    /// <param name="progress">
    ///     Receives a <see cref="CompileProgress"/> report at the start of each phase, part, and page, ending with
    ///     <see cref="CompilePhase.Writing"/>, or <see langword="null"/> for none.
    ///     <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling thread, at the boundary that the report
    ///     describes; an exception that it throws ends the compilation and nothing is written. A <see cref="Progress{T}"/> captures the
    ///     <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a host that cancels from the
    ///     callback and needs the cancellation to take effect at that exact boundary passes its own synchronous
    ///     <see cref="IProgress{T}"/> implementation (with <see cref="Progress{T}"/> the cancellation still works, but it is
    ///     cooperative and is seen at a later boundary, and one that arrives after the <see cref="CompilePhase.Writing"/> report may be too late to stop the write).
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancels the compilation; it is checked before any work, at every part, page, block, file, and diagram, and
    ///     before the file is written.
    /// </param>
    /// <returns>The diagnostics and the page count.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="sources"/>, <paramref name="scope"/>, or <paramref name="outputPath"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name, or
    ///     when <paramref name="outputPath"/> is empty, white space, or malformed (<see cref="PathException"/>), or when it is
    ///     a file that the compilation read (a source, an include, a picture, diagram data, a font, by file identity, also
    ///     through links and hard links); nothing is written.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Thrown when the scope refuses the path (<see cref="PathAccessException"/>) or the caller may not write the
    ///     file.
    /// </exception>
    /// <exception cref="IOException">Thrown when the file cannot be written, or when a file exists at <paramref name="outputPath"/> and its identity cannot be found.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is cancelled; it is never turned into a diagnostic, and no file
    ///     and no temporary file is created, and an existing file at <paramref name="outputPath"/> is left as it was. Once the
    ///     scope has started to write the file it runs to the end, and the file is then complete.
    /// </exception>
    public CompileResult Compile(IReadOnlyList<MarkdownSource> sources, Scope scope, string outputPath, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        // The output replaces whatever is at its path, so it must not be a file that the compilation read (a source, an
        // include, a picture, diagram data, a font, a theme file): the files are recorded by file identity while the
        // compilation reads them, and the output is compared with them just before it is written
        ArgumentNullException.ThrowIfNull(sources);
        var reads = _options.ReadLog ?? new FileReadLog();
        foreach (var source in sources.Where(source => source is not null))
        {
            reads.Add(scope, source.Name);
        }

        // The scope that writes the PDF file also reads the images of the Markdown (next to the Markdown file)
        var control = new CompileControl(cancellationToken, progress);
        var bytes = CompileCore(sources, null, scope, control, out var result, reads);
        if (reads.Contains(scope, outputPath))
        {
            throw new ArgumentException($"The output path '{outputPath}' is a file that the compilation read; nothing was written.", nameof(outputPath));
        }

        // The last check, which is also the report: after it, nothing stops the write
        control.Advance(new CompileProgress(CompilePhase.Writing, null, 0, 0, 0, result.PageCount));
        scope.WriteFile(outputPath, bytes);
        return result;
    }

    /// <summary>
    ///     Compiles Markdown sources into a PDF file and returns its bytes.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Compile(IReadOnlyList{MarkdownSource}, out CompileResult, IProgress{CompileProgress}, CancellationToken)"/>
    ///     with no progress callback and no cancellation, which is the signature that a program built against an earlier
    ///     version of the library calls (it is kept, so such a program keeps working without a rebuild). It is the simplest
    ///     overload: it writes no file and takes no scope, and it can still read files when
    ///     <see cref="CompileOptions.Resources"/> (or <see cref="CompileOptions.ImageScope"/>) is set. The result reports the
    ///     problems found; a compilation of sources returns the file also when it reports an error, so check
    ///     <see cref="CompileResult.Success"/> before publishing it.
    /// </remarks>
    /// <example>
    ///     Compile Markdown text to bytes and stop when the compilation reports an error.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.PrintMark;
    ///
    /// byte[] pdf = new PrintMarkCompiler().Compile([new MarkdownSource("a.md", "# A")], out var result);
    /// if (!result.Success)
    /// {
    ///     throw new InvalidOperationException($"The document has errors: {result.Diagnostics.Count} diagnostics.");
    /// }
    ///
    /// Console.WriteLine($"{pdf.Length} bytes");
    /// </code>
    /// </example>
    /// <param name="sources">
    ///     The Markdown sources, in document order, as an <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>
    ///     (an array, a list, or a collection expression in the call). Must not be null or empty or contain null.
    /// </param>
    /// <param name="result">Receives the diagnostics and the page count.</param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name.
    /// </exception>
    public byte[] Compile(IReadOnlyList<MarkdownSource> sources, out CompileResult result) =>
        Compile(sources, out result, null, CancellationToken.None);

    /// <summary>
    ///     Compiles Markdown sources into a PDF file with progress reports and cancellation, and returns its bytes.
    /// </summary>
    /// <remarks>
    ///     The simplest overload: it writes no file and takes no scope. It can still read files when
    ///     <see cref="CompileOptions.Resources"/> (or <see cref="CompileOptions.ImageScope"/>) is set (the image files of
    ///     the Markdown, the data files of its diagrams, and the font files and images of
    ///     <see cref="CompileOptions.Themes"/>), from the disk through a scope or from memory through a
    ///     <see cref="MemoryResources"/>, and it accesses no file when that option is <see langword="null"/>;
    ///     a picture that is a file is then reported instead of read. The result reports the problems found; a compilation
    ///     of sources returns the file also when it reports an error, so check <see cref="CompileResult.Success"/> before
    ///     publishing it.
    /// </remarks>
    /// <example>
    ///     Compile Markdown text to bytes and stop when the compilation reports an error.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.PrintMark;
    ///
    /// byte[] pdf = new PrintMarkCompiler().Compile([new MarkdownSource("a.md", "# A")], out var result);
    /// if (!result.Success)
    /// {
    ///     throw new InvalidOperationException($"The document has errors: {result.Diagnostics.Count} diagnostics.");
    /// }
    ///
    /// Console.WriteLine($"{pdf.Length} bytes");
    /// </code>
    /// </example>
    /// <param name="sources">
    ///     The Markdown sources, in document order, as an <see cref="IReadOnlyList{T}"/> of <see cref="MarkdownSource"/>
    ///     (an array, a list, or a collection expression in the call). Must not be null or empty or contain null.
    /// </param>
    /// <param name="result">Receives the diagnostics and the page count.</param>
    /// <param name="progress">
    ///     Receives a <see cref="CompileProgress"/> report at the start of each phase, part, and page, ending with
    ///     <see cref="CompilePhase.Checking"/> (this overload writes nothing, so there is no
    ///     <see cref="CompilePhase.Writing"/> report), or <see langword="null"/> for none.
    ///     <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling thread, at the boundary that the report
    ///     describes; an exception that it throws ends the compilation. A <see cref="Progress{T}"/> captures the
    ///     <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a host that cancels from the
    ///     callback and needs the cancellation to take effect at that exact boundary passes its own synchronous
    ///     <see cref="IProgress{T}"/> implementation (with <see cref="Progress{T}"/> the cancellation still works, but it is
    ///     cooperative and is seen at a later boundary).
    /// </param>
    /// <param name="cancellationToken">Cancels the compilation; it is checked before any work and at every part, page, block, file, and diagram.</param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is cancelled; it is never turned into a diagnostic, and no bytes
    ///     are returned.
    /// </exception>
    public byte[] Compile(IReadOnlyList<MarkdownSource> sources, out CompileResult result, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default) =>
        CompileCore(sources, null, null, new CompileControl(cancellationToken, progress), out result);

    /// <summary>
    ///     Runs the pipeline for sources, optionally with the settings of a loaded project.
    /// </summary>
    /// <param name="sources">The sources in document order.</param>
    /// <param name="project">The project whose theme, fonts, metadata, and parts apply, or <see langword="null"/>.</param>
    /// <param name="scope">The scope that the PDF file is written through (and that image files of the Markdown are read through when <see cref="CompileOptions.Resources"/> is not set) when there is no project, or <see langword="null"/> for none.</param>
    /// <param name="control">The token and the progress sink of this compilation: checked at every boundary of every stage.</param>
    /// <param name="result">Receives the diagnostics and the page count.</param>
    /// <param name="reads">The log that receives every file read, or <see langword="null"/> for the log of the project, else that of the options.</param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token of <paramref name="control"/> is cancelled; nothing is returned or written.</exception>
    /// <remarks>
    ///     Internal (not private) so that a test can pass a control with the checkpoint seam; the public overloads never do.
    /// </remarks>
    internal byte[] CompileCore(IReadOnlyList<MarkdownSource> sources, PrintMarkProject? project, Scope? scope, CompileControl control, out CompileResult result, FileReadLog? reads = null)
    {
        ValidateSources(sources);
        reads ??= project?.ReadLog ?? _options.ReadLog;

        // The files that the Markdown sources were read from (by the factories, which kept their identity) are read files too
        if (reads is not null)
        {
            foreach (var source in sources)
            {
                FileReadLog.Note(reads, source.Origin);
            }

            // So are the files that the attachments of the host were read from, so an output cannot overwrite one of them
            foreach (var attachment in _options.Attachments)
            {
                FileReadLog.Note(reads, attachment.Origin);
            }

            // And the font files that the fallback fonts of the host were read from, for the same reason
            foreach (var font in _options.FallbackFonts)
            {
                FileReadLog.Note(reads, font.Origin);
            }
        }

        // Programming errors keep their own exception type, so a token that is cancelled already is only noticed after the
        // arguments are known to be good, and before any file is read
        control.Check(CompileControl.Checkpoints.Entry);

        // The content resolver reads every file that the content names (pictures, diagram data, includes, theme assets): the
        // scope of a project; else the resolver of the options (which wins over the scope that writes the file); else that
        // scope; else the image scope of the options. A scope is a resolver, and decides as it always did
        IResourceResolver? content = project?.LinkScope ?? _options.Resources ?? scope ?? (IResourceResolver?)_options.ImageScope;

        // Stage 1: Markdown to the document model
        var options = project is null ? _options : MergeProject(project);
        var linkScope = content as Scope;
        var baseUrl = options.LinkBaseUrl ?? project?.Model?.LinkBaseUrl;
        var rootFolder = project?.Model?.LinkRootFolder ?? string.Empty;
        var strictLinks = project?.Spec.Strict ?? false;
        var documentWide = project?.Model?.DocumentWideLinks ?? true;
        var firstAnchor = project?.Model?.AnchorsFirst ?? false;
        var links = linkScope is null
            ? LinkTargets.ForNames(sources, baseUrl, rootFolder, strictLinks, documentWide, firstAnchor)
            : LinkTargets.ForScope(sources, linkScope, baseUrl, rootFolder, strictLinks, documentWide, firstAnchor);
        var includes = new IncludeReader(FileReadLog.Watch(reads, content), _options.ResourceLimits);
        control.Advance(new CompileProgress(CompilePhase.Parsing, null, 0, 0, 0, 0));
        var parsed = MarkdownParser.Parse(sources, links, includes: includes, cancellationToken: control.Token, checkpoint: control.Checkpoint);

        // The metadata key canvasnet-math: false turns TeX math off, which is only known once the front matter is read: a
        // document that has math and switched it off is parsed again with the dollar signs as plain text
        if (parsed.HasMath && !IsMathEnabled(project, parsed))
        {
            parsed = MarkdownParser.Parse(sources, links, math: false, includes: includes, cancellationToken: control.Token, checkpoint: control.Checkpoint);
        }

        control.Check();
        var diagnostics = new List<Diagnostic>(sources.SelectMany(source => source.ReadFindings));
        diagnostics.AddRange(parsed.Diagnostics);

        // Plain sources have no project to layer the metadata, so the front matter of the sources is the whole metadata (the
        // lowest level of a project, read the same way); the options still win over it, as they win over a project
        var plainMetadata = MetaMap.Empty;
        var plainPlace = project is null ? DocumentMetadata.PlaceOfMetadata(string.Empty, parsed.FrontMatter, sources) : null;
        if (project is null)
        {
            plainMetadata = DocumentMetadata.Layer(DocumentMetadata.FrontMatterLevels(parsed.FrontMatter, diagnostics));
            options = MergeMetadata(DocumentMetadata.ToPdfInfo(plainMetadata), diagnostics);
        }

        if (parsed.Document.Blocks.Count == 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Info,
                DiagnosticCodes.EmptyDocument,
                "The sources contain no content; the document is a single blank page.",
                null,
                null));
        }

        // Stage 2: the theme (built-in, project layers or the theme sources of the options, then the options that were given), then the document model to pages
        var title = ResolveTitle(parsed.Document, sources, options.Title);
        var themeDiagnostics = new List<Diagnostic>();
        var resourceScope = content;
        var themeAssets = new ThemeAssets();
        var themeTree = project is null
            ? ThemeLayers.Layer(
                [
                    ThemeLayers.BuiltIn(),
                    .. ThemeLayers.FromSources(_options.Themes, resourceScope, [], themeDiagnostics, themeAssets, null, reads),
                    ThemeLayers.CommandLine(options.PageSize, options.Justify, options.NumberHeadings)
                ])
            : ThemeLayers.Layer([project.ThemeTree ?? ThemeLayers.BuiltIn(), ThemeLayers.CommandLine(options.PageSize, options.Justify, options.NumberHeadings)]);
        var faceOrigins = new FaceOrigins();
        var theme = ThemeBinder.Bind(themeTree, themeDiagnostics, faceOrigins);
        if (project is null)
        {
            // A project reported the problems of its theme when it was loaded
            diagnostics.AddRange(themeDiagnostics);
        }

        // The title of the PDF information: the title of the options, else the pdf-title template of the metadata (a project
        // expanded it when it was loaded), else the title that the metadata and the fields use
        // The author, the subject, and the keywords of the PDF information likewise: the option, else the pdf-author,
        // pdf-subject, or pdf-keywords template, else the metadata (a project expanded the templates when it was loaded)
        var pdfInfo = project is null
            ? DocumentMetadata.ExpandPdfInformation(
                new PdfInfo(null, null, null, [], null),
                plainMetadata,
                title,
                theme.Constants,
                false,
                diagnostics,
                null,
                plainPlace,
                skipTitle: _options.Title is not null,
                skipAuthor: _options.Author is not null,
                skipSubject: _options.Subject is not null,
                skipKeywords: _options.KeywordsSet)
            : project.Info;
        var pdfTitle = _options.Title is null ? pdfInfo.PdfTitle ?? title : title;
        var pdfAuthor = _options.Author ?? pdfInfo.PdfAuthor ?? options.Author;
        var pdfSubject = _options.Subject ?? pdfInfo.PdfSubject ?? options.Subject;
        var pdfKeywords = _options.KeywordsSet ? options.Keywords : pdfInfo.PdfKeywords ?? options.Keywords;

        // A plain compilation reads the fonts of its theme sources here (a project loaded its fonts), and the images of the
        // layers through the library below. A theme source with a resolver of its own has its assets read through it when
        // the content resolver does not have them; the assets that host theme files name are read from the folder of the
        // theme file first, and only the fonts and the layer images ever are
        var assets = project is null ? WithThemeResources(content, _options.Themes) : content;
        var themeResolver = FileReadLog.Watch(reads, themeAssets.In(assets));
        var customFonts = project?.CustomFonts
            ?? (theme.Fonts.Count > 0 ? CustomFonts.Load(theme.Fonts.Values, themeResolver, diagnostics, _options.ResourceLimits) : null);

        // The fallback fonts of the host (loaded once by the compiler, their problems reported in every compilation) come after
        // the fonts of the theme; they are bytes, so the content scope is not involved
        if (_options.FallbackFonts.Count > 0)
        {
            var host = _hostFonts.Value;
            diagnostics.AddRange(host.Diagnostics);
            customFonts = (customFonts ?? CustomFonts.None).WithHostFallback(host.Fonts);
        }

        // A boundary after the font files are read (reading them cannot be interrupted): the layout does not start once cancelled
        control.Check();
        var fonts = new FontLibrary(theme.Typography.Kerning, customFonts, CreateSystemFonts(), theme.Typography.FallbackFonts, faceOrigins);
        var metadata = (project?.Metadata ?? plainMetadata).With("title", new MetaScalar(title));
        var layerResolver = themeAssets.IsEmpty ? null : themeResolver;

        // The library of this compilation carries its token, so a diagram stops inside CanvasNet and no picture is read once cancelled
        var images = themeResolver is null
            ? new ImageLibrary(null, []) { Cancellation = control.Token }
            : new ImageLibrary(FileReadLog.Watch(reads, assets), [], _options.ResourceLimits, null, layerResolver) { Cancellation = control.Token };
        var layoutOptions = project is null
            ? LayoutOptions.Default with { Images = images, MetadataPlace = plainPlace, Control = control }
            : CreateLayoutOptions(project, control);
        var layout = Paginator.Paginate(CreateParts(parsed, project, theme, metadata), theme, fonts, metadata, project?.Spec.Strict ?? false, layoutOptions);
        diagnostics.AddRange(ApplyStrictToLayout(layout.Diagnostics, project?.Spec.Strict ?? false));

        // Stage 3: pages to the PDF file
        var pdfa = options.PdfA ?? project?.Model?.PdfA ?? PdfALevel.None;
        var attachments = CollectAttachments(sources, project, options, linkScope, diagnostics);
        control.Check();
        var documentDate = options.CreationDate;
        if (documentDate is null && (pdfa != PdfALevel.None || attachments.Count > 0))
        {
            documentDate = DocumentDate(metadata, diagnostics);
        }

        var properties = DocumentProperties.Resolve(
            metadata,
            theme.Constants,
            _options.CustomProperties,
            _options.CustomPropertyNamespace,
            _options.CustomPropertyPrefix,
            _options.CustomPropertiesInInfo,
            PdfRenderer.AllowsCustomInfo(ToConformance(pdfa)),
            project?.Spec.Strict ?? false,
            project?.MetadataPlace ?? plainPlace,
            diagnostics);

        var settings = new RenderSettings(
            pdfTitle,
            pdfAuthor,
            pdfSubject,
            pdfKeywords,
            options.Language,
            pdfa == PdfALevel.None ? options.CreationDate : documentDate,
            options.CompressStreams,
            ToConformance(pdfa),
            attachments,
            attachments.Count > 0 ? documentDate : null,
            options.ProducerOverride,
            options.ModificationDate,
            options.DocumentId,
            properties);
        var rendered = PdfRenderer.Render(layout, settings, control);
        diagnostics.AddRange(rendered.Diagnostics);

        // The installed fonts that were used (only with UseSystemFonts), reported once each now that every face has been asked for
        diagnostics.AddRange(fonts.SystemFontReport());

        // The faces that a family lacks (a weight or slant it has no face of) for the styles of the theme, reported once for each
        // family, weight, and slant with the style that asked; the text of pictures asks as CSS does and is never reported
        diagnostics.AddRange(ApplyStrictToLayout(fonts.FaceFallbackReport(), project?.Spec.Strict ?? false));

        // Stage 4: ask the accessibility checker (and, for PDF/A, the PDF/A checker) about the finished file and pass its findings on.
        // A file that the renderer refused to identify as PDF/A (empty signature fields) makes no claim, so the PDF/A checker
        // would only repeat the error that was reported with its own findings
        control.Advance(new CompileProgress(CompilePhase.Checking, null, 0, layout.PartCount, 0, layout.PageCount));
        diagnostics.AddRange(CheckAccessibility(rendered.Bytes, rendered.InconsistentTables));
        if (pdfa != PdfALevel.None && !PdfRenderer.RefusesPdfA(layout))
        {
            diagnostics.AddRange(CheckPdfA(rendered.Bytes, project?.Spec.Strict ?? false));
        }

        // The last boundary of the pipeline: a compilation that was cancelled while the checkers ran returns nothing
        control.Check();

        // Every stage has reported, strict mode included, so the severity overrides are applied once to the finished list: those
        // of the host (the project loaded with, then the options, which win) beat strict mode for the codes they name, in both
        // directions; those of the project file only raise a code, never lower it below the level the stages gave it
        var hostSeverities = SeverityPolicy.Layered(project?.HostSeverityOverrides ?? SeverityPolicy.None, _options.SeverityOverrides);
        var settled = SeverityPolicy.Settle(
            diagnostics,
            static d => d.Severity,
            strict: false,
            project?.ContentSeverityOverrides ?? SeverityPolicy.None,
            hostSeverities,
            loadStage: false,
            string.IsNullOrEmpty(project?.Model?.Path) ? null : project.Model.Path);
        result = new CompileResult(settled, layout.PageCount);
        return rendered.Bytes;
    }

    /// <summary>
    ///     Tells whether TeX math is on for the document: it is, unless the metadata (a project, its overrides, or the front
    ///     matter of the sources) has <c>canvasnet-math</c> set to <c>false</c>.
    /// </summary>
    /// <param name="project">The project whose metadata is the final metadata, or <see langword="null"/> for plain sources.</param>
    /// <param name="parsed">The parsed sources, whose front matter is the metadata of plain sources.</param>
    /// <returns><see langword="false"/> when the metadata switches math off.</returns>
    private static bool IsMathEnabled(PrintMarkProject? project, ParseResult parsed)
    {
        // A problem in the front matter is reported once, by the compilation itself; here it only has to be read
        var metadata = project?.Metadata ?? DocumentMetadata.Layer(DocumentMetadata.FrontMatterLevels(parsed.FrontMatter, []));
        return DocumentMetadata.TextOf(metadata, MathMetadataKey) is not { } value
            || !(value.Equals("false", StringComparison.OrdinalIgnoreCase)
                || value.Equals("no", StringComparison.OrdinalIgnoreCase)
                || value.Equals("off", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Makes the installed fonts of a compilation: none unless <see cref="CompileOptions.UseSystemFonts"/> is on, so that
    ///     nothing about the machine is consulted by default.
    /// </summary>
    /// <returns>The installed fonts (the catalog of the machine, or the test source of the options), or <see langword="null"/> for none.</returns>
    private SystemFonts? CreateSystemFonts()
    {
        if (!_options.UseSystemFonts)
        {
            return null;
        }

        return _options.SystemFaceSource is { } source ? new SystemFonts(source) : SystemFonts.Installed;
    }

    /// <summary>
    ///     Puts the resolvers of the theme sources below the content resolver, so that a font or an image that a theme names
    ///     and that its own resolver holds is read when the content resolver does not have it.
    /// </summary>
    /// <param name="content">The content resolver, or <see langword="null"/> for none.</param>
    /// <param name="themes">The theme sources of the compilation.</param>
    /// <returns>The resolver the assets of the themes are read through.</returns>
    private static IResourceResolver? WithThemeResources(IResourceResolver? content, IReadOnlyList<ThemeSource> themes)
    {
        var layered = content;
        foreach (var resources in themes.Select(theme => theme.Resources).OfType<IResourceResolver>().Distinct())
        {
            layered = layered is null ? resources : layered.Overlay(resources);
        }

        return layered;
    }

    /// <summary>
    ///     Derives the page runs, the side of the first page, and the page label switch from a project.
    /// </summary>
    /// <param name="project">The project.</param>
    /// <param name="control">The token and the progress sink of the compilation, which the layout checks and reports to.</param>
    /// <returns>The layout options.</returns>
    private static LayoutOptions CreateLayoutOptions(PrintMarkProject project, CompileControl control)
    {
        var side = project.Model?.FirstPageSide == "verso" ? PageSide.Verso : PageSide.Recto;

        // A library caches what it draws and is not safe for concurrent use, but a loaded project may be compiled by several
        // threads at once, so every compilation lays out with a library of its own (the layer images read at load are shared)
        return new LayoutOptions(project.Spec.Runs, side, project.Model?.HasPageRuns == true)
        {
            Images = project.Images.ForCompilation(control.Token),
            MetadataPlace = project.MetadataPlace,
            Control = control
        };
    }

    /// <summary>
    ///     Splits the document into the parts that the paginator lays out.
    /// </summary>
    /// <param name="parsed">The parsed document and its front matter.</param>
    /// <param name="project">The project, or <see langword="null"/> for one part with everything.</param>
    /// <param name="theme">The theme, which gives the titles and columns of the signatories and revision parts.</param>
    /// <param name="metadata">The metadata, which lists the signers and the revisions.</param>
    /// <returns>The parts in order.</returns>
    private static List<PartInput> CreateParts(ParseResult parsed, PrintMarkProject? project, Theme theme, MetaMap metadata)
    {
        var document = parsed.Document;
        if (project is null)
        {
            return [new PartInput("body", 0, null, false, document)];
        }

        var parts = new List<PartInput>();
        var chapter = 0;
        foreach (var part in project.Spec.Parts)
        {
            // A revisions part with show-empty: false is left out when there are no revisions: it never reaches the paginator, so
            // there is no page, heading, contents entry, bookmark, or anchor, the page count and {pages} follow, and its
            // restart and run go with it (the part index of later parts closes the gap)
            if (part.Kind == PartKind.Revisions && !part.ShowEmpty && !GeneratedParts.HasRevisions(theme, metadata))
            {
                continue;
            }

            // A generated part has no files; its rows come from the headings and captions of the document
            var names = new HashSet<string>(part.Sources, StringComparer.Ordinal);
            var blocks = part.Kind.IsGenerated() || part.Kind is PartKind.Signatories or PartKind.Revisions
                ? []
                : document.Blocks.Where(block => names.Contains(block.SourceName)).ToList();
            var fields = part.Kind == PartKind.Content ? PartFields(part, blocks, parsed.FrontMatter, ++chapter) : new Dictionary<string, string>();
            var partDocument = part.Kind switch
            {
                PartKind.Signatories => GeneratedParts.Signatories(part, theme),
                PartKind.Revisions => GeneratedParts.Revisions(part, theme, metadata),
                _ => new Document(part.Sources, blocks)
            };
            var defined = part.Kind is PartKind.Signatories or PartKind.Revisions;
            parts.Add(new PartInput(part.Id, parts.Count, part.Template, part.Start == PartStart.Next, partDocument)
            {
                Kind = part.Kind,
                FirstTemplate = part.FirstTemplate,
                Start = part.Start,
                Run = part.Run,
                Restart = part.Restart,
                Numbered = part.Numbered && !defined,
                InToc = part.InToc,
                Appendix = part.Appendix,
                Title = part.Title,
                Depth = part.Depth,
                Fields = fields,
                Groups = part.Groups,
                Anchors = part.Anchors,
                SignatureFields = part.SignatureFields
            });
        }

        return parts;
    }

    /// <summary>
    ///     Works out the static fields of a content part: its front matter (later files win), plus <c>chapter</c> (the
    ///     number among the content parts), <c>file</c> (the name of its first file without folder and extension), and
    ///     <c>title</c> (the front matter title, else the first level-1 heading, else the file name).
    /// </summary>
    private static Dictionary<string, string> PartFields(PartSpec part, List<Block> blocks, IReadOnlyList<FrontMatter> frontMatter, int chapter)
    {
        var merged = MetaMap.Empty;
        var ignored = new List<Diagnostic>();
        foreach (var front in frontMatter.Where(front => part.Sources.Contains(front.Source, StringComparer.Ordinal)))
        {
            var root = YamlReader.Read(front.Text, front.Source, ignored, front.LineOffset, DiagnosticSeverity.Warning);
            merged = merged.Merge(DocumentMetadata.FromRoot(root, ignored, DiagnosticSeverity.Warning));
        }

        var fields = new Dictionary<string, string>(merged.Flatten(), StringComparer.Ordinal);
        var file = part.Sources.Count > 0 ? Path.GetFileNameWithoutExtension(part.Sources[0]) : string.Empty;
        fields["chapter"] = chapter.ToString(CultureInfo.InvariantCulture);
        fields["file"] = file;
        if (!fields.TryGetValue("title", out var title) || string.IsNullOrWhiteSpace(title))
        {
            var heading = blocks.OfType<Heading>().FirstOrDefault(block => block.Level == 1);
            var text = heading is null
                ? string.Empty
                : string.Join(' ', InlineText.ToTitleText(heading.Content).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            fields["title"] = text.Length > 0 ? text : file;
        }

        return fields;
    }

    /// <summary>
    ///     Compiles a loaded project into a PDF file and writes it to a stream.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Compile(PrintMarkProject, Stream, IProgress{CompileProgress}, CancellationToken)"/>
    ///     with no progress callback and no cancellation, which is the signature that a program built against an earlier
    ///     version of the library calls (it is kept, so such a program keeps working without a rebuild). The project has
    ///     read its project file, metadata files, fonts, and Markdown files already, so no file is written and the only
    ///     files that the compilation can still read are the pictures that the Markdown names, through the scope that
    ///     loaded the project. The result lists the diagnostics of loading the project first and then those of the
    ///     compilation. The <see cref="CompileOptions.Themes"/> of this compiler are not used: give the themes of a
    ///     project to <see cref="ProjectOverrides.Themes"/> when it is loaded.
    /// </remarks>
    /// <example>
    ///     Load a project, and compile it to a stream.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.Load(scope, "printmark.yaml");
    /// if (!project.HasErrors)
    /// {
    ///     using var output = new MemoryStream();
    ///     var result = new PrintMarkCompiler().Compile(project, output);
    ///     Console.WriteLine($"{output.Length} bytes, {result.PageCount} page(s)");
    /// }
    /// </code>
    /// </example>
    /// <param name="project">The project; must have no errors. See <see cref="PrintMarkProject.HasErrors"/>.</param>
    /// <param name="output">The stream that receives the PDF file; must be writable. The stream is not closed. Nothing is written when the compilation throws.</param>
    /// <returns>The diagnostics of loading and compiling, and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="output"/> cannot be written to.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    /// <exception cref="IOException">Thrown when writing to <paramref name="output"/> fails.</exception>
    public CompileResult Compile(PrintMarkProject project, Stream output) =>
        Compile(project, output, null, CancellationToken.None);

    /// <summary>
    ///     Compiles a loaded project into a PDF file with progress reports and cancellation, and writes it to a stream.
    /// </summary>
    /// <remarks>
    ///     The project has read its project file, metadata files, fonts, and Markdown files already, so no file is written
    ///     and the only files that the compilation can still read are the pictures that the Markdown names, through the
    ///     scope that loaded the project. The result lists the diagnostics of loading the
    ///     project first and then those of the compilation. The <see cref="CompileOptions.Themes"/> of this compiler are not
    ///     used: give the themes of a project to <see cref="ProjectOverrides.Themes"/> when it is loaded.
    /// </remarks>
    /// <example>
    ///     Load a project, and compile it to a stream.
    ///     <code language="csharp">
    /// using System;
    /// using System.IO;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.Load(scope, "printmark.yaml");
    /// if (!project.HasErrors)
    /// {
    ///     using var output = new MemoryStream();
    ///     var result = new PrintMarkCompiler().Compile(project, output);
    ///     Console.WriteLine($"{output.Length} bytes, {result.PageCount} page(s)");
    /// }
    /// </code>
    /// </example>
    /// <param name="project">The project; must have no errors. See <see cref="PrintMarkProject.HasErrors"/>.</param>
    /// <param name="output">The stream that receives the PDF file; must be writable. The stream is not closed. Nothing is written when the compilation throws or is cancelled.</param>
    /// <param name="progress">
    ///     Receives a <see cref="CompileProgress"/> report at the start of each phase, part, and page, ending with
    ///     <see cref="CompilePhase.Writing"/>, or <see langword="null"/> for none.
    ///     <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling thread, at the boundary that the report
    ///     describes; an exception that it throws ends the compilation and nothing is written. A <see cref="Progress{T}"/> captures the
    ///     <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a host that cancels from the
    ///     callback and needs the cancellation to take effect at that exact boundary passes its own synchronous
    ///     <see cref="IProgress{T}"/> implementation (with <see cref="Progress{T}"/> the cancellation still works, but it is
    ///     cooperative and is seen at a later boundary, and one that arrives after the <see cref="CompilePhase.Writing"/> report may be too late to stop the write).
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancels the compilation; it is checked before any work, at every part, page, block, file, and diagram, and
    ///     before the stream is written. Canceling it stops only this compilation: the project and other compilations of it
    ///     are not affected.
    /// </param>
    /// <returns>The diagnostics of loading and compiling, and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="output"/> cannot be written to.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    /// <exception cref="IOException">Thrown when writing to <paramref name="output"/> fails.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is cancelled; it is never turned into a diagnostic, and nothing
    ///     is written to <paramref name="output"/>. Once the write to the stream has started it runs to the end.
    /// </exception>
    public CompileResult Compile(PrintMarkProject project, Stream output, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The output stream cannot be written to.", nameof(output));
        }

        var control = new CompileControl(cancellationToken, progress);
        var bytes = CompileProject(project, control, out var result);

        // The last check, which is also the report: after it, nothing stops the write
        control.Advance(new CompileProgress(CompilePhase.Writing, null, 0, 0, 0, result.PageCount));
        output.Write(bytes, 0, bytes.Length);
        return result;
    }

    /// <summary>
    ///     Compiles a loaded project into a PDF file and writes it through a file scope.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Compile(PrintMarkProject, Scope, string, IProgress{CompileProgress}, CancellationToken)"/>
    ///     with no progress callback and no cancellation, which is the signature that a program built against an earlier
    ///     version of the library calls (it is kept, so such a program keeps working without a rebuild). With no
    ///     <paramref name="outputPath"/> the file is written to <see cref="PrintMarkProject.ResolvedOutputPath"/>, the
    ///     <c>output</c> of the project file or <see cref="ProjectOverrides.Output"/>. The file is written atomically, as by
    ///     the overload for sources. The scope should be the one that loaded the project, so that the output lies where the
    ///     project expects it.
    /// </remarks>
    /// <example>
    ///     Compile a project to the output path that it names.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.Load(scope, "printmark.yaml");
    /// if (!project.HasErrors)
    /// {
    ///     var result = new PrintMarkCompiler().Compile(project, scope);
    ///     Console.WriteLine($"{project.ResolvedOutputPath}: {result.PageCount} pages");
    /// }
    /// </code>
    /// </example>
    /// <param name="project">The project; must have no errors. See <see cref="PrintMarkProject.HasErrors"/>.</param>
    /// <param name="scope">The file scope through which the file is written. The caller owns it.</param>
    /// <param name="outputPath">
    ///     The path of the PDF file, or <see langword="null"/> to use <see cref="PrintMarkProject.ResolvedOutputPath"/>.
    /// </param>
    /// <returns>The diagnostics of loading and compiling, and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> or <paramref name="scope"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there is no output path or it is malformed, or when it is a file that the project read (an input
    ///     file, a theme, a metadata file, an attachment, a picture, an include, diagram data, a font, by file identity, also
    ///     through links and hard links); nothing is written.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the scope refuses the path.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written, or when a file exists at the path and its identity cannot be found.</exception>
    public CompileResult Compile(PrintMarkProject project, Scope scope, string? outputPath = null) =>
        Compile(project, scope, outputPath, null, CancellationToken.None);

    /// <summary>
    ///     Compiles a loaded project into a PDF file with progress reports and cancellation, and writes it through a file scope.
    /// </summary>
    /// <remarks>
    ///     With no <paramref name="outputPath"/> the file is written to <see cref="PrintMarkProject.ResolvedOutputPath"/>,
    ///     the <c>output</c> of the project file or <see cref="ProjectOverrides.Output"/>. The file is written atomically,
    ///     as by the overload for sources. The scope should be the one that loaded the project, so that the output lies
    ///     where the project expects it.
    /// </remarks>
    /// <example>
    ///     Compile a project to the output path that it names.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.Load(scope, "printmark.yaml");
    /// if (!project.HasErrors)
    /// {
    ///     var result = new PrintMarkCompiler().Compile(project, scope);
    ///     Console.WriteLine($"{project.ResolvedOutputPath}: {result.PageCount} pages");
    /// }
    /// </code>
    /// </example>
    /// <param name="project">The project; must have no errors. See <see cref="PrintMarkProject.HasErrors"/>.</param>
    /// <param name="scope">The file scope through which the file is written. The caller owns it.</param>
    /// <param name="outputPath">
    ///     The path of the PDF file, or <see langword="null"/> to use <see cref="PrintMarkProject.ResolvedOutputPath"/>.
    /// </param>
    /// <param name="progress">
    ///     Receives a <see cref="CompileProgress"/> report at the start of each phase, part, and page, ending with
    ///     <see cref="CompilePhase.Writing"/>, or <see langword="null"/> for none.
    ///     <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling thread, at the boundary that the report
    ///     describes; an exception that it throws ends the compilation and nothing is written. A <see cref="Progress{T}"/> captures the
    ///     <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a host that cancels from the
    ///     callback and needs the cancellation to take effect at that exact boundary passes its own synchronous
    ///     <see cref="IProgress{T}"/> implementation (with <see cref="Progress{T}"/> the cancellation still works, but it is
    ///     cooperative and is seen at a later boundary, and one that arrives after the <see cref="CompilePhase.Writing"/> report may be too late to stop the write).
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancels the compilation; it is checked before any work, at every part, page, block, file, and diagram, and
    ///     before the file is written. Canceling it stops only this compilation: the project and other compilations of it
    ///     are not affected.
    /// </param>
    /// <returns>The diagnostics of loading and compiling, and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> or <paramref name="scope"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there is no output path or it is malformed, or when it is a file that the project read (an input
    ///     file, a theme, a metadata file, an attachment, a picture, an include, diagram data, a font, by file identity, also
    ///     through links and hard links); nothing is written.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the scope refuses the path.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written, or when a file exists at the path and its identity cannot be found.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is cancelled; it is never turned into a diagnostic, and no file
    ///     and no temporary file is created, and an existing file at the output path is left as it was. Once the scope has
    ///     started to write the file it runs to the end, and the file is then complete.
    /// </exception>
    public CompileResult Compile(PrintMarkProject project, Scope scope, string? outputPath, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(scope);

        var path = outputPath ?? project.ResolvedOutputPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("The project has no output path; name one in the project or pass it.", nameof(outputPath));
        }

        // The output replaces whatever is at its path, so it must not be a file that the run read: the load and the
        // compilation recorded every file by identity, and the output is compared with them just before it is written
        var control = new CompileControl(cancellationToken, progress);
        var bytes = CompileProject(project, control, out var result);
        if ((project.ReadLog?.Contains(scope, path) ?? false) || (_options.ReadLog?.Contains(scope, path) ?? false))
        {
            throw new ArgumentException($"The output path '{path}' is a file that the project read; nothing was written.", nameof(outputPath));
        }

        // The last check, which is also the report: after it, nothing stops the write
        control.Advance(new CompileProgress(CompilePhase.Writing, null, 0, 0, 0, result.PageCount));
        scope.WriteFile(path, bytes);
        return result;
    }

    /// <summary>
    ///     Compiles a loaded project into a PDF file and returns its bytes.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Compile(PrintMarkProject, out CompileResult, IProgress{CompileProgress}, CancellationToken)"/>
    ///     with no progress callback and no cancellation, which is the signature that a program built against an earlier
    ///     version of the library calls (it is kept, so such a program keeps working without a rebuild). The metadata of the
    ///     project supplies the title, author, subject, keywords, and language wherever this compiler's options leave them
    ///     unset, and heading numbers are on when either the options or the project ask for them. The
    ///     <see cref="CompileOptions.Themes"/> of the options are not used: the themes of a project are layered when it is
    ///     loaded (see <see cref="ProjectOverrides.Themes"/>).
    /// </remarks>
    /// <example>
    ///     Compile a project of plain Markdown files to bytes, with options of the compiler on top of the project.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.LoadFiles(scope, ["intro.md", "usage.md"]);
    /// var compiler = new PrintMarkCompiler(new CompileOptions { PageSize = PageSize.A4, NumberHeadings = true });
    /// if (!project.HasErrors)
    /// {
    ///     byte[] pdf = compiler.Compile(project, out var result);
    ///     Console.WriteLine($"{pdf.Length} bytes, {result.PageCount} pages");
    /// }
    /// </code>
    /// </example>
    /// <param name="project">The project; must have no errors. See <see cref="PrintMarkProject.HasErrors"/>.</param>
    /// <param name="result">Receives the diagnostics of loading and compiling, and the page count.</param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    public byte[] Compile(PrintMarkProject project, out CompileResult result) =>
        Compile(project, out result, null, CancellationToken.None);

    /// <summary>
    ///     Compiles a loaded project into a PDF file with progress reports and cancellation, and returns its bytes.
    /// </summary>
    /// <remarks>
    ///     The metadata of the project supplies the title, author, subject, keywords, and language wherever this
    ///     compiler's options leave them unset, and heading numbers are on when either the options or the project ask for them.
    ///     The <see cref="CompileOptions.Themes"/> of the options are not used: the themes of a project are layered when it
    ///     is loaded (see <see cref="ProjectOverrides.Themes"/>).
    /// </remarks>
    /// <example>
    ///     Compile a project of plain Markdown files to bytes, with options of the compiler on top of the project.
    ///     <code language="csharp">
    /// using System;
    /// using DemaConsulting.FileScope;
    /// using DemaConsulting.PrintMark;
    ///
    /// using var scope = Scope.Trusted();
    /// var project = PrintMarkProject.LoadFiles(scope, ["intro.md", "usage.md"]);
    /// var compiler = new PrintMarkCompiler(new CompileOptions { PageSize = PageSize.A4, NumberHeadings = true });
    /// if (!project.HasErrors)
    /// {
    ///     byte[] pdf = compiler.Compile(project, out var result);
    ///     Console.WriteLine($"{pdf.Length} bytes, {result.PageCount} pages");
    /// }
    /// </code>
    /// </example>
    /// <param name="project">The project; must have no errors. See <see cref="PrintMarkProject.HasErrors"/>.</param>
    /// <param name="result">Receives the diagnostics of loading and compiling, and the page count.</param>
    /// <param name="progress">
    ///     Receives a <see cref="CompileProgress"/> report at the start of each phase, part, and page, ending with
    ///     <see cref="CompilePhase.Checking"/> (this overload writes nothing, so there is no
    ///     <see cref="CompilePhase.Writing"/> report), or <see langword="null"/> for none.
    ///     <see cref="IProgress{T}.Report(T)"/> is called synchronously on the compiling thread, at the boundary that the report
    ///     describes; an exception that it throws ends the compilation. A <see cref="Progress{T}"/> captures the
    ///     <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a host that cancels from the
    ///     callback and needs the cancellation to take effect at that exact boundary passes its own synchronous
    ///     <see cref="IProgress{T}"/> implementation (with <see cref="Progress{T}"/> the cancellation still works, but it is
    ///     cooperative and is seen at a later boundary).
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancels the compilation; it is checked before any work and at every part, page, block, file, and diagram.
    ///     Canceling it stops only this compilation: the project and other compilations of it are not affected.
    /// </param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is cancelled; it is never turned into a diagnostic, and no bytes
    ///     are returned.
    /// </exception>
    public byte[] Compile(PrintMarkProject project, out CompileResult result, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default) =>
        CompileProject(project, new CompileControl(cancellationToken, progress), out result);

    /// <summary>
    ///     Runs the pipeline for a loaded project and puts the diagnostics of loading in front of those of the compilation.
    /// </summary>
    /// <param name="project">The project; must have no errors.</param>
    /// <param name="control">The token and the progress sink of this compilation.</param>
    /// <param name="result">Receives the diagnostics of loading and compiling, and the page count.</param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="project"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the project has errors.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token of <paramref name="control"/> is cancelled.</exception>
    private byte[] CompileProject(PrintMarkProject project, CompileControl control, out CompileResult result)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (project.HasErrors)
        {
            throw new InvalidOperationException("The project has errors and cannot be compiled; see PrintMarkProject.Diagnostics.");
        }

        var bytes = CompileCore(project.Sources, project, null, control, out var compiled);

        // The diagnostics of loading were settled with the overrides of the project; the options of this compiler are the top level.
        // A refusal of the project file that the load already reported is not reported again by the compilation
        var loaded = SeverityPolicy.Apply(project.Diagnostics, _options.SeverityOverrides, loadStage: true);
        var compilation = compiled.Diagnostics
            .Where(d => d.Code != DiagnosticCodes.SeverityOverrideRefused || !loaded.Any(known => known.Code == d.Code && known.Message == d.Message))
            .ToList();
        result = new CompileResult([.. loaded, .. compilation], compiled.PageCount);
        return bytes;
    }

    /// <summary>
    ///     Derives the options of a project compilation: the options of this compiler, with the metadata of the project
    ///     filling what the options leave unset. The page size, justification, and heading numbers stay as given (or not
    ///     given), because they are the highest level of the theme precedence and count only when given.
    /// </summary>
    /// <param name="project">The project.</param>
    /// <returns>The options.</returns>
    private CompileOptions MergeProject(PrintMarkProject project) => MergeInfo(project.Info);

    /// <summary>
    ///     Derives the options of a compilation from the document information of the metadata: the options of this
    ///     compiler, with the information filling what the options leave unset.
    /// </summary>
    /// <param name="info">The document information of the metadata (of a project, or of the front matter of plain sources).</param>
    /// <returns>The options.</returns>
    private CompileOptions MergeInfo(PdfInfo info) =>
        new()
        {
            Title = _options.Title ?? info.Title,
            Author = _options.Author ?? info.Author,
            Subject = _options.Subject ?? info.Subject,
            Keywords = _options.KeywordsSet ? _options.Keywords : info.Keywords,
            Language = _options.LanguageSet || info.Language is null
                ? _options.Language
                : info.Language,
            PageSize = _options.PageSize,
            Justify = _options.Justify,
            NumberHeadings = _options.NumberHeadings,
            CreationDate = _options.CreationDate,
            ModificationDate = _options.ModificationDate,
            DocumentId = _options.DocumentId,
            PdfA = _options.PdfA,
            AttachSources = _options.AttachSources,
            Attachments = _options.Attachments,
            FallbackFonts = _options.FallbackFonts,
            CompressStreams = _options.CompressStreams,
            ImageScope = _options.ImageScope,
            Resources = _options.Resources,
            ResourceLimits = _options.ResourceLimits,
            LinkBaseUrl = _options.LinkBaseUrl,
            SeverityOverrides = _options.SeverityOverrides,
            ProducerOverride = _options.ProducerOverride
        };

    /// <summary>
    ///     Derives the options of a compilation of plain sources from the metadata of their front matter, and reports a
    ///     language that is not a language tag the way a project does (the language of the options was checked when the
    ///     compiler was created).
    /// </summary>
    /// <param name="info">The document information of the front matter.</param>
    /// <param name="diagnostics">Receives the problem with the language, when there is one.</param>
    /// <returns>The options.</returns>
    private CompileOptions MergeMetadata(PdfInfo info, List<Diagnostic> diagnostics)
    {
        if (info.Language is not null && !IsLanguageTag(info.Language))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Error,
                DiagnosticCodes.ProjectFileProblem,
                $"'{info.Language}' is not a language tag such as 'en-US'.",
                null,
                null));
            info = info with { Language = null };
        }

        return MergeInfo(info);
    }

    /// <summary>
    ///     Checks the list of sources for misuse.
    /// </summary>
    /// <param name="sources">The sources to check.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the list is empty, contains null, or repeats a name.</exception>
    private static void ValidateSources(IReadOnlyList<MarkdownSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            throw new ArgumentException("At least one source is needed.", nameof(sources));
        }

        // Names identify sources in diagnostics, so two sources must not share one
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            if (source is null)
            {
                throw new ArgumentException("The list of sources contains a null entry.", nameof(sources));
            }

            if (!names.Add(source.Name))
            {
                throw new ArgumentException($"Two sources are named '{source.Name}'; names must be unique.", nameof(sources));
            }
        }
    }

    /// <summary>
    ///     Tests whether text is a language tag: a language of two or three letters followed by parts of letters and
    ///     digits, separated by hyphens.
    /// </summary>
    /// <param name="tag">The text to test.</param>
    /// <returns><see langword="true"/> for a plausible tag such as <c>en</c>, <c>en-US</c>, or <c>zh-Hans-CN</c>.</returns>
    internal static bool IsLanguageTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        var parts = tag.Trim().Split('-');
        if (parts[0].Length is < 2 or > 3 || !parts[0].All(char.IsAsciiLetter))
        {
            return false;
        }

        return parts.Skip(1).All(part => part.Length is >= 1 and <= MaximumSubtagLength && part.All(char.IsAsciiLetterOrDigit));
    }

    /// <summary>
    ///     Chooses the title: the option, else the first level-1 heading, else the name of the first source, else a
    ///     placeholder, because a document needs a title to be accessible.
    /// </summary>
    /// <param name="document">The parsed document.</param>
    /// <param name="sources">The sources.</param>
    /// <param name="requested">The title that the options or the project asks for, or <see langword="null"/>.</param>
    /// <returns>A title that is not empty.</returns>
    private static string ResolveTitle(Document document, IReadOnlyList<MarkdownSource> sources, string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            return requested.Trim();
        }

        var heading = document.Blocks.OfType<Heading>().FirstOrDefault(block => block.Level == 1);
        if (heading is not null)
        {
            var text = string.Join(' ', InlineText.ToTitleText(heading.Content).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (text.Length > 0)
            {
                return text;
            }
        }

        var name = Path.GetFileNameWithoutExtension(sources[0].Name);
        return string.IsNullOrWhiteSpace(name) ? UntitledDocument : name;
    }

    /// <summary>
    ///     Maps the public PDF/A level to the one of the PDF library.
    /// </summary>
    private static PdfAConformance? ToConformance(PdfALevel level) =>
        level switch
        {
            PdfALevel.A3a => PdfAConformance.A3a,
            PdfALevel.A3b => PdfAConformance.A3b,
            PdfALevel.A3u => PdfAConformance.A3u,
            _ => null
        };

    /// <summary>
    ///     Collects the files to embed, in the order that is the contract of <see cref="CompileOptions.Attachments"/>: the
    ///     Markdown sources when asked for, then the files of the project, then the attachments of the host.
    /// </summary>
    /// <remarks>
    ///     The first file that has a name keeps it (names compare as ordinal text). A later file of the project with a used
    ///     name is left out as <see cref="DiagnosticCodes.SignatoryProblem"/> (PM0032, a warning) as it always was; an entry
    ///     of the host that is not usable (a bad name, a bad media type, or a used name) is left out as
    ///     <see cref="DiagnosticCodes.AttachmentProblem"/> (PM0058, an error) with the name as given as its source. A
    ///     non-empty list of the host is embedded whatever <see cref="CompileOptions.AttachSources"/> says, because the
    ///     list is itself the request. The order is the order of the list, with no sorting, so the bytes of the PDF file
    ///     depend on nothing but the input.
    /// </remarks>
    /// <param name="sources">The sources.</param>
    /// <param name="project">The project, or <see langword="null"/> for plain sources.</param>
    /// <param name="options">The options that apply.</param>
    /// <param name="scope">
    ///     The scope that the names of the sources are paths of, or <see langword="null"/> when the sources are in memory.
    ///     With a scope the names are made from full paths, so they do not depend on the base folder of the scope.
    /// </param>
    /// <param name="diagnostics">Receives problems.</param>
    private static List<AttachmentFile> CollectAttachments(
        IReadOnlyList<MarkdownSource> sources,
        PrintMarkProject? project,
        CompileOptions options,
        Scope? scope,
        List<Diagnostic> diagnostics)
    {
        var attachments = new List<AttachmentFile>();

        // What holds each name, so that a duplicate can say what it collides with
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (options.AttachSources ?? project?.Model?.Attachments?.Sources ?? false)
        {
            // Names are relative to the folder of the project file, or to the common folder of the inputs when there is no
            // project file, so that the bytes of the PDF file never depend on the folder the build runs in
            var folder = project?.Model is { Path.Length: > 0 } model
                ? AttachmentFile.FullPath(scope, model.Folder)
                : AttachmentFile.CommonFolder(sources.Select(source => AttachmentFile.FullPath(scope, source.Name)));
            var relationship = project?.Model?.Attachments?.Relationship ?? PdfAssociatedFileRelationship.Source;
            foreach (var source in sources.Where(source => source.Content is not FigureContent))
            {
                var name = AttachmentFile.NameIn(folder, AttachmentFile.FullPath(scope, source.Name));
                if (names.TryAdd(name, "a Markdown source"))
                {
                    var description = source.Content is null ? "Markdown source" : "Listing source";
                    attachments.Add(new AttachmentFile(name, new System.Text.UTF8Encoding(false).GetBytes(source.Text), AttachmentFile.MediaTypeOf(name), description, relationship));
                }
            }
        }

        foreach (var file in project?.Attachments ?? [])
        {
            if (names.TryAdd(file.Name, "a file of the project"))
            {
                attachments.Add(file);
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.SignatoryProblem,
                    $"The attachment '{file.Name}' has the name of another attachment and was left out.",
                    null,
                    null));
            }
        }

        // The attachments of the host come last, in list order; a problem leaves the entry out and the rest is still embedded
        foreach (var entry in options.Attachments)
        {
            var file = entry.ToAttachmentFile(out var problem);
            if (file is null)
            {
                diagnostics.Add(AttachmentProblem(entry, $"{problem} The attachment was left out."));
            }
            else if (names.TryGetValue(file.Name, out var holder))
            {
                diagnostics.Add(AttachmentProblem(entry, $"The attachment '{entry.Name}' has the name of {holder} and was left out."));
            }
            else
            {
                names.Add(file.Name, "an earlier entry of CompileOptions.Attachments");
                attachments.Add(file);
            }
        }

        return attachments;
    }

    /// <summary>
    ///     Makes the diagnostic for an entry of <see cref="CompileOptions.Attachments"/> that cannot be embedded.
    /// </summary>
    /// <param name="entry">The entry; its name as given is the source of the diagnostic.</param>
    /// <param name="message">What is wrong and that the entry was left out.</param>
    /// <returns>The diagnostic, an error by default (<see cref="DiagnosticCodes.AttachmentProblem"/>).</returns>
    private static Diagnostic AttachmentProblem(AttachmentSource entry, string message) =>
        new(DiagnosticSeverity.Error, DiagnosticCodes.AttachmentProblem, message, entry.Name, null);

    /// <summary>
    ///     Gets the date that PDF/A and the attachments record when the options give none: the <c>date</c> metadata, else
    ///     1970-01-01 (so that the output stays reproducible), which is reported.
    /// </summary>
    private static DateTimeOffset DocumentDate(MetaMap metadata, List<Diagnostic> diagnostics)
    {
        if (metadata.TryGet("date", out var value)
            && value is MetaScalar scalar
            && DateTimeOffset.TryParse(scalar.Text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
        {
            return parsed;
        }

        diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Info,
            DiagnosticCodes.NoDocumentDate,
            "PDF/A and attachments need a document date and none was given (use SOURCE_DATE_EPOCH or a 'date' in the metadata); 1970-01-01 is recorded to keep the output reproducible.",
            null,
            null));
        return DateTimeOffset.UnixEpoch;
    }

    /// <summary>
    ///     Makes the problems of the layout stage that lose content errors in strict mode, so that a document with a missing
    ///     picture, a diagram or chart that cannot be drawn, a picture that lost its vector drawing, a character that no
    ///     font has, a face that the family lacks, or text and signers that cannot be placed cannot pass a strict build. The placeholder text, the source
    ///     shown as code, the pixels, the question mark, the nearest face, or the clipped text is still laid out, and without strict mode
    ///     nothing changes.
    /// </summary>
    /// <remarks>
    ///     The codes are <see cref="DiagnosticCodes.ImageProblem"/> (an image of a page layer, which covers a cover or a
    ///     background), <see cref="DiagnosticCodes.ImageNotFound"/>, and <see cref="DiagnosticCodes.ImageNotDecodable"/>
    ///     (the picture of a figure), <see cref="DiagnosticCodes.DiagramRenderFailed"/> (a diagram or chart that cannot be
    ///     drawn, such as a chart whose data file the scope refuses), <see cref="DiagnosticCodes.VectorFallback"/> (a vector
    ///     drawing lost to pixels), <see cref="DiagnosticCodes.MissingGlyph"/> (a character that no bundled font has,
    ///     replaced by a question mark), <see cref="DiagnosticCodes.FaceNotAvailable"/> (a weight or slant that the family has
    ///     no face of, so that the nearest face is drawn), <see cref="DiagnosticCodes.UnknownReference"/>,
    ///     <see cref="DiagnosticCodes.DuplicateLabel"/>, and <see cref="DiagnosticCodes.LabelWithoutNumber"/> (a numbered cross-reference to a label that does not exist, a label that two targets have, and a target without a number), <see cref="DiagnosticCodes.PictureOptionIgnored"/> (a parameter of a picture that its kind does not use, which the author asked for and did not get), <see cref="DiagnosticCodes.MathProblem"/> (TeX math that is shown as its source because it cannot be drawn), and <see cref="DiagnosticCodes.TextOverflow"/> (text of a layer that does not fit
    ///     its box and is clipped, and a signatory block that is taller than a page and cannot be placed whole). The other
    ///     warnings of the layout stage stay warnings. Only warnings are changed, so a note of the same code (the notes of a
    ///     diagram renderer are information) is not touched.
    /// </remarks>
    /// <param name="diagnostics">The diagnostics of the layout stage.</param>
    /// <param name="strict">Whether the project is strict.</param>
    /// <returns>The diagnostics, with those warnings as errors when <paramref name="strict"/> is set.</returns>
    internal static IReadOnlyList<Diagnostic> ApplyStrictToLayout(IReadOnlyList<Diagnostic> diagnostics, bool strict) =>
        strict
            ? diagnostics
                .Select(d => d.Severity == DiagnosticSeverity.Warning
                    && d.Code is DiagnosticCodes.ImageProblem or DiagnosticCodes.ImageNotFound or DiagnosticCodes.ImageNotDecodable or DiagnosticCodes.DiagramRenderFailed or DiagnosticCodes.VectorFallback or DiagnosticCodes.MissingGlyph or DiagnosticCodes.TextOverflow
                        or DiagnosticCodes.UnknownReference or DiagnosticCodes.DuplicateLabel or DiagnosticCodes.LabelWithoutNumber
                        or DiagnosticCodes.PictureOptionIgnored or DiagnosticCodes.MathProblem or DiagnosticCodes.FaceNotAvailable
                        ? d with { Severity = DiagnosticSeverity.Error }
                        : d)
                .ToList()
            : diagnostics;

    /// <summary>
    ///     Reads a finished file with the PDF/A checker of the PDF library.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF file. Must not be null.</param>
    /// <param name="strict">Whether a finding is an error instead of a warning.</param>
    /// <returns>One diagnostic for each finding; none when the checker finds nothing.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pdf"/> is null.</exception>
    internal static IReadOnlyList<Diagnostic> CheckPdfA(byte[] pdf, bool strict)
    {
        ArgumentNullException.ThrowIfNull(pdf);

        using var document = PdfDocument.Open(pdf);
        return PdfAChecker.Check(document)
            .Select(issue => new Diagnostic(
                strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
                DiagnosticCodes.PdfAFinding,
                $"PDF/A check: {issue.Message}",
                null,
                null))
            .ToList();
    }

    /// <summary>
    ///     Reads a finished file with the accessibility checker of the PDF library.
    /// </summary>
    /// <remarks>
    ///     The checker gives no page and no object for a finding about a table, so the table is found by order: the renderer
    ///     counts the columns of every row of every table it wrote and lists the tables whose rows differ, in the order of
    ///     the file, and the findings about tables take the source file and line of those tables one for one. When the
    ///     numbers do not match, a single flagged table is the one every table finding is about; otherwise the findings
    ///     stay without a location rather than name the wrong table. Findings about the document as a whole never get one.
    /// </remarks>
    /// <param name="pdf">The bytes of the PDF file. Must not be null.</param>
    /// <param name="tables">
    ///     The tables whose rows differ in the file, in file order, with their place in the source; <see langword="null"/>
    ///     or empty when none is known.
    /// </param>
    /// <returns>One warning for each finding; none when the checker finds nothing.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pdf"/> is null.</exception>
    internal static IReadOnlyList<Diagnostic> CheckAccessibility(byte[] pdf, IReadOnlyList<TableLocation>? tables = null)
    {
        ArgumentNullException.ThrowIfNull(pdf);

        using var document = PdfDocument.Open(pdf);
        var issues = PdfUaChecker.Check(document);

        // Locate the findings about tables: one for one when the counts agree, all of them when one table is flagged
        var flagged = tables ?? [];
        var tableFindings = issues.Count(issue => issue.Kind == PdfUaIssueKind.TableStructure);
        var diagnostics = new List<Diagnostic>(issues.Count);
        var seen = 0;
        foreach (var issue in issues)
        {
            TableLocation? place = null;
            if (issue.Kind == PdfUaIssueKind.TableStructure)
            {
                if (flagged.Count == tableFindings)
                {
                    place = flagged[seen];
                }
                else if (flagged.Count == 1)
                {
                    place = flagged[0];
                }

                seen++;
            }

            // A table that came from no source file (or whose line is not known) cannot be named
            var known = place is { SourceName.Length: > 0, Line: >= 1 } && !string.IsNullOrWhiteSpace(place.SourceName);
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.AccessibilityFinding,
                $"Accessibility check: {issue.Message}",
                known ? place!.SourceName : null,
                known ? place!.Line : null));
        }
        return diagnostics;
    }
}
