using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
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
///         <b>Problems.</b> Markdown has no syntax errors, and constructs that PrintMark cannot render (tables, images,
///         HTML, footnotes) are replaced by readable text and reported in <see cref="CompileResult.Diagnostics"/>; a
///         compilation never fails because of the content of the Markdown. Programming errors are reported with
///         exceptions: a null or empty list of sources, a null source, two sources with the same name, and invalid
///         options throw <see cref="ArgumentException"/> (or a subclass). Problems with files and streams surface as the
///         .NET exceptions of the operation (<see cref="IOException"/> and its subclasses).
///     </para>
///     <para>
///         <b>Reproducible output.</b> The same sources and options always give the same bytes on the same .NET runtime:
///         nothing depends on the clock, the machine, the user, or random values, and a creation date is recorded only
///         when the options supply one. Two runtimes can compress the streams of the file differently, so the output of
///         two runtimes is equivalent (the same decoded content) but not necessarily byte-identical; see
///         <see cref="CompileOptions.CompressStreams"/>.
///     </para>
///     <para>
///         A compiler is immutable and safe to use from several threads at once; every compilation works on its own data.
///     </para>
/// </remarks>
/// <example>
///     <code language="csharp">
/// using DemaConsulting.PrintMark;
///
/// var compiler = new PrintMarkCompiler(new CompileOptions { Title = "User Guide", PageSize = PageSize.A4 });
/// var result = compiler.Compile([MarkdownSource.FromFile("guide.md")], "guide.pdf");
/// foreach (var diagnostic in result.Diagnostics)
/// {
///     Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
/// }
/// </code>
/// </example>
public sealed class PrintMarkCompiler
{
    /// <summary>
    ///     The title used when the options give none and the document offers no better one.
    /// </summary>
    private const string UntitledDocument = "Untitled";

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
    ///     Initializes a new instance of the <see cref="PrintMarkCompiler"/> class.
    /// </summary>
    /// <param name="options">
    ///     The options of every compilation of this compiler, or <see langword="null"/> for the defaults.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     Thrown when the title is empty or white space, the language is not a valid language tag, or a keyword is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page size is not a defined value.</exception>
    public PrintMarkCompiler(CompileOptions? options = null)
    {
        _options = options ?? new CompileOptions();

        // Reject invalid options now, where the mistake is, rather than in the middle of a compilation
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

        if (!Enum.IsDefined(_options.PageSize))
        {
            throw new ArgumentOutOfRangeException(nameof(options), _options.PageSize, "Unknown page size.");
        }

        if (_options.Keywords.Any(keyword => keyword is null))
        {
            throw new ArgumentException("The keywords must be a list without null entries.", nameof(options));
        }
    }

    /// <summary>
    ///     Compiles Markdown sources into a PDF file and writes it to a stream.
    /// </summary>
    /// <param name="sources">The Markdown sources, in document order. Must not be null or empty or contain null.</param>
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
    public CompileResult Compile(IReadOnlyList<MarkdownSource> sources, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The output stream cannot be written to.", nameof(output));
        }

        // Build the whole file in memory first, so a failure never leaves a partial file in the stream
        var bytes = Compile(sources, out var result);
        output.Write(bytes, 0, bytes.Length);
        return result;
    }

    /// <summary>
    ///     Compiles Markdown sources into a PDF file and writes it to a file path.
    /// </summary>
    /// <remarks>
    ///     The file is written to a temporary file in the folder of <paramref name="outputPath"/> and then moved over
    ///     the destination, so the destination is only ever replaced by a complete file: a failed compilation, a failed
    ///     write, or a failed move leaves an existing file untouched and removes the temporary file.
    /// </remarks>
    /// <param name="sources">The Markdown sources, in document order. Must not be null or empty or contain null.</param>
    /// <param name="outputPath">
    ///     The path of the PDF file to write; an existing file is replaced. The folder must exist.
    /// </param>
    /// <returns>The diagnostics and the page count.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> or <paramref name="outputPath"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name, or
    ///     when <paramref name="outputPath"/> is empty or white space.
    /// </exception>
    /// <exception cref="IOException">Thrown when the file cannot be written (including <see cref="DirectoryNotFoundException"/>).</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the caller may not write the file.</exception>
    public CompileResult Compile(IReadOnlyList<MarkdownSource> sources, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var bytes = Compile(sources, out var result);
        WriteReplacing(outputPath, bytes);
        return result;
    }

    /// <summary>
    ///     Compiles Markdown sources into a PDF file and returns its bytes.
    /// </summary>
    /// <param name="sources">The Markdown sources, in document order. Must not be null or empty or contain null.</param>
    /// <param name="result">Receives the diagnostics and the page count.</param>
    /// <returns>The bytes of the PDF file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="sources"/> is empty, contains null, or contains two sources with the same name.
    /// </exception>
    public byte[] Compile(IReadOnlyList<MarkdownSource> sources, out CompileResult result)
    {
        ValidateSources(sources);

        // Stage 1: Markdown to the document model
        var parsed = MarkdownParser.Parse(sources);
        var diagnostics = new List<Diagnostic>(parsed.Diagnostics);
        if (parsed.Document.Blocks.Count == 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Info,
                DiagnosticCodes.EmptyDocument,
                "The sources contain no content; the document is a single blank page.",
                null,
                null));
        }

        // Stage 2: the document model to pages, with the built-in theme changed by the options
        var title = ResolveTitle(parsed.Document, sources);
        var layout = Paginator.Paginate(parsed.Document, CreateTheme(), FontLibrary.Default, title);
        diagnostics.AddRange(layout.Diagnostics);

        // Stage 3: pages to the PDF file
        var settings = new RenderSettings(
            title,
            _options.Author,
            _options.Subject,
            _options.Keywords,
            _options.Language,
            _options.CreationDate,
            _options.CompressStreams);
        var rendered = PdfRenderer.Render(layout, settings);
        diagnostics.AddRange(rendered.Diagnostics);

        // Stage 4: ask the accessibility checker about the finished file and pass its findings on
        diagnostics.AddRange(CheckAccessibility(rendered.Bytes));

        result = new CompileResult(diagnostics, layout.PageCount);
        return rendered.Bytes;
    }

    /// <summary>
    ///     Writes bytes to a file by writing a temporary file next to it and moving that over the destination.
    /// </summary>
    /// <param name="outputPath">The destination path; an existing file is replaced.</param>
    /// <param name="bytes">The content to write.</param>
    /// <exception cref="IOException">Thrown when the temporary file cannot be written or moved.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the caller may not write the file.</exception>
    private static void WriteReplacing(string outputPath, byte[] bytes)
    {
        // The temporary file lives in the folder of the destination so that the move stays on one volume and is atomic
        var fullPath = Path.GetFullPath(outputPath);
        var folder = Path.GetDirectoryName(fullPath) ?? throw new ArgumentException("The output path has no folder.", nameof(outputPath));
        var temporaryPath = Path.Combine(folder, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        var committed = false;
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            File.Move(temporaryPath, fullPath, overwrite: true);
            committed = true;
        }
        finally
        {
            // A failure must not leave the temporary file behind; the destination was not touched before the move
            if (!committed)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Best effort: the original failure is the one the caller needs to see
                }
            }
        }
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
    private static bool IsLanguageTag(string? tag)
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
    ///     Derives the theme of this compilation from the built-in theme and the options.
    /// </summary>
    /// <returns>The theme.</returns>
    private Theme CreateTheme()
    {
        var theme = BuiltInTheme.Create(_options.PageSize);
        var body = _options.Justify ? theme.Body with { Alignment = TextAlignment.Justify } : theme.Body;
        return theme with { Body = body, NumberHeadings = _options.NumberHeadings };
    }

    /// <summary>
    ///     Chooses the title: the option, else the first level-1 heading, else the name of the first source, else a
    ///     placeholder, because a document needs a title to be accessible.
    /// </summary>
    /// <param name="document">The parsed document.</param>
    /// <param name="sources">The sources.</param>
    /// <returns>A title that is not empty.</returns>
    private string ResolveTitle(Document document, IReadOnlyList<MarkdownSource> sources)
    {
        if (!string.IsNullOrWhiteSpace(_options.Title))
        {
            return _options.Title.Trim();
        }

        var heading = document.Blocks.OfType<Heading>().FirstOrDefault(block => block.Level == 1);
        if (heading is not null)
        {
            var text = string.Join(' ', InlineText.ToPlainText(heading.Content).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (text.Length > 0)
            {
                return text;
            }
        }

        var name = Path.GetFileNameWithoutExtension(sources[0].Name);
        return string.IsNullOrWhiteSpace(name) ? UntitledDocument : name;
    }

    /// <summary>
    ///     Reads a finished file with the accessibility checker of the PDF library.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF file. Must not be null.</param>
    /// <returns>One warning for each finding; none when the checker finds nothing.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pdf"/> is null.</exception>
    internal static IReadOnlyList<Diagnostic> CheckAccessibility(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);

        using var document = PdfDocument.Open(pdf);
        return PdfUaChecker.Check(document)
            .Select(issue => new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.AccessibilityFinding,
                $"Accessibility check: {issue.Message}",
                null,
                null))
            .ToList();
    }
}
