using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Compiler unit: the public entry point <see cref="PrintMarkCompiler"/> with its options and
///     result, and the public report and input types it owns (<see cref="Diagnostic"/>, <see cref="MarkdownSource"/>,
///     <see cref="PageSize"/>).
/// </summary>
public class PrintMarkCompilerTests
{
    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c>.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] Compile(string markdown, CompileOptions? options, out CompileResult result) =>
        new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result);

    /// <summary>
    ///     Reads the title of a compiled document.
    /// </summary>
    /// <param name="bytes">The PDF file.</param>
    /// <returns>The title from the information dictionary.</returns>
    private static string? TitleOf(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        return document.Info.Title;
    }

    /// <summary>
    ///     Proves that compiling runs all stages: the page count of the result is the page count of the file, a long
    ///     document needs several pages, and the diagnostics of the parser come first.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Sources_RunsPipelineAndReportsPageCount()
    {
        // Arrange: a table (a parser diagnostic) followed by enough text for several pages
        var markdown = "| a | b |\n| - | - |\n| 1 | 2 |\n\n" + string.Join("\n\n", Enumerable.Range(0, 60).Select(i => $"Paragraph {i} " + new string('x', 400)));

        // Act
        var bytes = Compile(markdown, null, out var result);

        // Assert
        using var document = PdfDocument.Open(bytes);
        Assert.True(result.PageCount > 1);
        Assert.Equal(document.PageCount, result.PageCount);
        Assert.Equal("PM0001", result.Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that the stream overload writes the whole file, leaves the stream open, and returns the same result
    ///     as the byte array overload.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Stream_WritesFileAndLeavesStreamOpen()
    {
        // Arrange
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("doc.md", "# Hello")];
        using var stream = new MemoryStream();

        // Act
        var result = compiler.Compile(sources, stream);
        var bytes = compiler.Compile(sources, out var bytesResult);

        // Assert
        Assert.True(stream.CanWrite);
        Assert.Equal(bytes, stream.ToArray());
        Assert.Equal(bytesResult.PageCount, result.PageCount);
        Assert.Equal(bytesResult.Diagnostics, result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a stream that fails to accept the file is reported with its own exception and is not closed.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FailingStream_ThrowsIoExceptionAndLeavesStreamOpen()
    {
        // Arrange: a writable stream that fails every write
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("doc.md", "text")];
        using var stream = new FailingStream();

        // Act
        var failure = Assert.Throws<IOException>(() => compiler.Compile(sources, stream));

        // Assert: the caller's exception reaches the caller and the stream is not closed by the compiler
        Assert.Equal("The stream failed.", failure.Message);
        Assert.True(stream.CanWrite);
    }

    /// <summary>
    ///     A writable stream that fails every write.
    /// </summary>
    private sealed class FailingStream : Stream
    {
        /// <inheritdoc />
        public override bool CanRead => false;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => true;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void Flush()
        {
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("The stream failed.");
    }

    /// <summary>
    ///     Proves that the file overload replaces an existing file with the compiled output, and that a failed compilation
    ///     leaves an existing file untouched.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FilePath_WritesOnlyAfterSuccess()
    {
        // Arrange: an existing file with known content
        var path = Path.Combine(Path.GetTempPath(), $"printmark-{Guid.NewGuid():N}.pdf");
        File.WriteAllText(path, "old");
        var compiler = new PrintMarkCompiler();

        try
        {
            // Act / Assert: a failing call (duplicate names) leaves the file alone
            Assert.Throws<ArgumentException>(() => compiler.Compile([new("a.md", "1"), new("a.md", "2")], path));
            Assert.Equal("old", File.ReadAllText(path));

            // Act / Assert: a successful call replaces it with a PDF file
            compiler.Compile([new("a.md", "text")], path);
            Assert.StartsWith("%PDF-", Encoding.Latin1.GetString(File.ReadAllBytes(path), 0, 5), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that a folder that does not exist is reported with the standard .NET exception.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FilePath_MissingFolder_ThrowsDirectoryNotFoundException()
    {
        // Arrange: a path whose folder does not exist
        var path = Path.Combine(Path.GetTempPath(), $"printmark-missing-{Guid.NewGuid():N}", "out.pdf");
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("a.md", "text")];

        // Act / Assert: the I/O problem surfaces to the caller
        Assert.Throws<DirectoryNotFoundException>(() => compiler.Compile(sources, path));
    }

    /// <summary>
    ///     Proves that a successful write leaves only the destination file in its folder: the temporary file that the
    ///     write goes through is gone, and an existing file is replaced.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FilePath_Success_LeavesOnlyTheDestinationFile()
    {
        // Arrange: a private folder with an existing destination file
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"printmark-{Guid.NewGuid():N}")).FullName;
        var path = Path.Combine(folder, "out.pdf");
        File.WriteAllText(path, "old");
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("a.md", "text")];

        try
        {
            // Act
            var result = compiler.Compile(sources, path);

            // Assert: the destination holds the PDF file that the bytes overload gives, and nothing else is in the folder
            Assert.Equal(compiler.Compile(sources, out _), File.ReadAllBytes(path));
            Assert.Equal(1, result.PageCount);
            Assert.Equal([path], Directory.GetFileSystemEntries(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that a write that fails (here: the destination is an existing folder, which cannot be replaced by a
    ///     file) reports the I/O problem, leaves the destination untouched, and removes the temporary file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FilePath_FailedWrite_LeavesDestinationUntouchedAndNoTemporaryFile()
    {
        // Arrange: a private folder whose destination path is an existing folder with a file in it
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"printmark-{Guid.NewGuid():N}")).FullName;
        var destination = Directory.CreateDirectory(Path.Combine(folder, "out.pdf")).FullName;
        var marker = Path.Combine(destination, "marker.txt");
        File.WriteAllText(marker, "keep");
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("a.md", "text")];

        try
        {
            // Act
            var failure = Record.Exception(() => compiler.Compile(sources, destination));

            // Assert: the I/O problem reached the caller, the destination and its content are intact, and no temporary
            // file was left in the folder
            Assert.True(failure is IOException or UnauthorizedAccessException, $"Unexpected: {failure}");
            Assert.True(Directory.Exists(destination));
            Assert.Equal("keep", File.ReadAllText(marker));
            Assert.Equal([destination], Directory.GetFileSystemEntries(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that a missing or unusable output argument is rejected with an argument exception that names the
    ///     argument, before anything is written.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MissingOutput_ThrowsArgumentExceptionsAndWritesNothing()
    {
        // Arrange: valid sources and a read-only stream
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("a.md", "text")];
        using var readOnly = new MemoryStream([1, 2, 3], false);

        // Act: each unusable output
        var nullStream = Assert.Throws<ArgumentNullException>(() => compiler.Compile(sources, (Stream)null!));
        var nullPath = Assert.Throws<ArgumentNullException>(() => compiler.Compile(sources, (string)null!));
        var emptyPath = Assert.Throws<ArgumentException>(() => compiler.Compile(sources, string.Empty));
        var blankPath = Assert.Throws<ArgumentException>(() => compiler.Compile(sources, "   "));
        var readOnlyStream = Assert.Throws<ArgumentException>(() => compiler.Compile(sources, readOnly));

        // Assert: the exceptions name the argument, and the stream was not written
        Assert.Equal("output", nullStream.ParamName);
        Assert.Equal("outputPath", nullPath.ParamName);
        Assert.Equal("outputPath", emptyPath.ParamName);
        Assert.Equal("outputPath", blankPath.ParamName);
        Assert.Equal("output", readOnlyStream.ParamName);
        Assert.Equal([1, 2, 3], readOnly.ToArray());
    }

    /// <summary>
    ///     Proves that lists of sources that cannot be compiled are rejected with argument exceptions: null, empty, a
    ///     null entry, and repeated names.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_InvalidSources_ThrowArgumentExceptions()
    {
        // Arrange
        var compiler = new PrintMarkCompiler();

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => compiler.Compile(null!, out _));
        Assert.Throws<ArgumentException>(() => compiler.Compile([], out _));
        Assert.Throws<ArgumentException>(() => compiler.Compile([new("a.md", "1"), null!], out _));
        var duplicate = Assert.Throws<ArgumentException>(() => compiler.Compile([new("a.md", "1"), new("b.md", "2"), new("a.md", "3")], out _));
        Assert.Contains("a.md", duplicate.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => compiler.Compile([new("a.md", "1")], (Stream)null!));
    }

    /// <summary>
    ///     Proves that a markdown source validates its arguments, compares by value, and reads files as UTF-8.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_MarkdownSource_Construction_ValidatesAndComparesByValue()
    {
        // Arrange / Act
        var a = new MarkdownSource("a.md", "text");
        var b = new MarkdownSource("a.md", "text");
        var path = Path.Combine(Path.GetTempPath(), $"printmark-{Guid.NewGuid():N}.md");
        File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, 0x23, 0x20, 0xC3, 0xA9]);

        try
        {
            // Assert: value equality, argument validation, and a byte order mark is honored (not part of the text)
            Assert.Equal(a, b);
            Assert.NotEqual(a, new MarkdownSource("a.md", "other"));
            Assert.Throws<ArgumentNullException>(() => new MarkdownSource(null!, "x"));
            Assert.Throws<ArgumentException>(() => new MarkdownSource(string.Empty, "x"));
            Assert.Throws<ArgumentNullException>(() => new MarkdownSource("x", null!));
            Assert.Equal("# \u00E9", MarkdownSource.FromFile(path).Text);
            Assert.Throws<ArgumentNullException>(() => MarkdownSource.FromFile(null!));
            Assert.Throws<ArgumentException>(() => MarkdownSource.FromFile(string.Empty));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that the options have the documented defaults.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileOptions_Defaults_AreDocumented()
    {
        // Arrange / Act
        var options = new CompileOptions();

        // Assert
        Assert.Null(options.Title);
        Assert.Null(options.Author);
        Assert.Null(options.Subject);
        Assert.Empty(options.Keywords);
        Assert.Equal("en-US", options.Language);
        Assert.Equal(PageSize.Letter, options.PageSize);
        Assert.False(options.Justify);
        Assert.False(options.NumberHeadings);
        Assert.Null(options.CreationDate);
        Assert.True(options.CompressStreams);
    }

    /// <summary>
    ///     Proves that invalid options are rejected when the compiler is created, with the argument name of the options.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Constructor_InvalidOptions_ThrowsArgumentException()
    {
        // Act / Assert: an empty title, bad language tags, a null keyword, and an undefined page size
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Title = string.Empty }));
        foreach (var tag in new[] { string.Empty, " ", "e", "english", "en_US", "en-", "en--US", "en-123456789", "1n" })
        {
            Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Language = tag }));
        }

        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Keywords = ["ok", null!] }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PrintMarkCompiler(new CompileOptions { PageSize = (PageSize)42 }));
        var error = Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Title = " " }));
        Assert.Equal("options", error.ParamName);
    }

    /// <summary>
    ///     Proves that plausible language tags are accepted and that no options at all is valid.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Constructor_ValidOptions_AreAccepted()
    {
        // Arrange: no options, and a range of plausible language tags
        string[] tags = ["en", "en-US", "de", "zh-Hans-CN", "es-419", "fil", " fr-FR "];

        // Act: create a compiler without options, and compile with each tag
        var withoutOptions = new PrintMarkCompiler();
        var compiled = tags.Select(tag => (Tag: tag, Bytes: Compile("text", new CompileOptions { Language = tag }, out var result), Result: result)).ToList();

        // Assert: all compile, and the file records each tag trimmed
        Assert.NotNull(withoutOptions);
        foreach (var (tag, bytes, result) in compiled)
        {
            Assert.True(result.Success);
            using var document = PdfDocument.Open(bytes);
            Assert.Equal(tag.Trim(), document.Language);
        }
    }

    /// <summary>
    ///     Proves that the page size, justification, and heading number options reach the layout.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_LayoutOptions_ChangeTheOutput()
    {
        // Arrange: a document that is affected by every layout option
        const string markdown = "# Heading\n\nSome words in a paragraph that is long enough to wrap onto several lines when it is laid out on the page of the document, which is what justification needs to be visible.";

        // Act
        var plain = Compile(markdown, null, out _);
        var a4 = Compile(markdown, new CompileOptions { PageSize = PageSize.A4 }, out _);
        var justified = Compile(markdown, new CompileOptions { Justify = true }, out _);
        var numbered = Compile(markdown, new CompileOptions { NumberHeadings = true }, out _);

        // Assert: each option changes the output, and the page size changes the media box
        Assert.NotEqual(plain, a4);
        Assert.NotEqual(plain, justified);
        Assert.NotEqual(plain, numbered);
        using var a4Document = PdfDocument.Open(a4);
        Assert.Equal(595.28, a4Document.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Proves that the stream compression option changes the size of the file and that the uncompressed file holds the
    ///     page content in the clear.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CompressStreamsOff_GivesLargerFileWithSameContent()
    {
        // Arrange
        var markdown = string.Join("\n\n", Enumerable.Range(0, 20).Select(i => $"Paragraph {i} of the sample text."));

        // Act
        var compressed = Compile(markdown, null, out _);
        var plain = Compile(markdown, new CompileOptions { CompressStreams = false }, out _);

        // Assert
        Assert.True(plain.Length > compressed.Length);
        using var a = PdfDocument.Open(compressed);
        using var b = PdfDocument.Open(plain);
        Assert.Equal(
            PdfTextExtractor.Extract(a.Pages[0], null, TestContext.Current.CancellationToken).Text,
            PdfTextExtractor.Extract(b.Pages[0], null, TestContext.Current.CancellationToken).Text);
    }

    /// <summary>
    ///     Proves that the keyword list is copied when the compiler is created, so changing the caller's list afterwards
    ///     does not change the output.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Constructor_Keywords_AreCopied()
    {
        // Arrange
        var keywords = new List<string> { "one" };
        var compiler = new PrintMarkCompiler(new CompileOptions { Keywords = keywords });
        MarkdownSource[] sources = [new("doc.md", "text")];
        var before = compiler.Compile(sources, out _);

        // Act
        keywords.Add("two");
        var after = compiler.Compile(sources, out _);

        // Assert
        Assert.Equal(before, after);
        using var document = PdfDocument.Open(after);
        Assert.Equal("one", document.Info.Keywords);
    }

    /// <summary>
    ///     Proves that the options object copies the keyword list when it is set, so that it stays immutable, and
    ///     rejects a missing list.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileOptions_Keywords_AreCopiedWhenSet()
    {
        // Arrange: a list that the caller owns
        var keywords = new List<string> { "one" };
        var options = new CompileOptions { Keywords = keywords };

        // Act: the caller changes the list after the options were created
        keywords.Add("two");
        keywords[0] = "changed";

        // Assert: the options keep the original list, and a null list is rejected
        Assert.Equal(["one"], options.Keywords);
        Assert.Throws<ArgumentNullException>(() => new CompileOptions { Keywords = null! });
    }

    /// <summary>
    ///     Proves the order in which the title is chosen: the option, then the first level-1 heading (with white space
    ///     folded), then the name of the first source without folder and extension, then a placeholder.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Title_IsChosenInDocumentedOrder()
    {
        // Arrange: four documents, each of which reaches a different step of the title rule
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] byNameSources = [new(Path.Combine("docs", "chapter one.md"), "## Only level two")];
        MarkdownSource[] placeholderSources = [new(".md", "text")];

        // Act
        var byOption = Compile("# Heading", new CompileOptions { Title = "  Given  " }, out _);
        var byHeading = Compile("## Lower\n\nMain\n  with *style*\n====\n", null, out _);
        var byName = compiler.Compile(byNameSources, out _);
        var byPlaceholder = compiler.Compile(placeholderSources, out _);

        // Assert
        Assert.Equal("Given", TitleOf(byOption));
        Assert.Equal("Main with style", TitleOf(byHeading));
        Assert.Equal("chapter one", TitleOf(byName));
        Assert.Equal("Untitled", TitleOf(byPlaceholder));
    }

    /// <summary>
    ///     Proves that a document without content is reported with a note and still gets one page.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_NoContent_ReportsNoteAndWritesOnePage()
    {
        // Act
        var bytes = Compile(string.Empty, null, out var result);

        // Assert
        using var document = PdfDocument.Open(bytes);
        Assert.Equal(1, document.PageCount);
        var note = Assert.Single(result.Diagnostics);
        Assert.Equal(("PM0009", DiagnosticSeverity.Info), (note.Code, note.Severity));
        Assert.Null(note.Source);
    }

    /// <summary>
    ///     Proves that the diagnostics of all stages are collected in the order of the stages: parser first, then layout.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Diagnostics_AreInStageOrder()
    {
        // Arrange: an image (parser, line 1) and an unencodable character (layout)
        const string markdown = "![alt](x.png)\n\nbad \u2713";

        // Act
        Compile(markdown, null, out var result);

        // Assert
        Assert.Equal(["PM0002", "PM0008"], result.Diagnostics.Select(d => d.Code));
        Assert.Equal(1, result.Diagnostics[0].Line);
        Assert.Equal("doc.md", result.Diagnostics[0].Source);
    }

    /// <summary>
    ///     Proves that a compilation succeeds when it has warnings and notes, and fails when it has an error.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileResult_Success_IsFalseOnlyForErrors()
    {
        // Arrange
        Diagnostic[] none = [];
        Diagnostic[] mild = [new(DiagnosticSeverity.Info, "PM0009", "note", null, null), new(DiagnosticSeverity.Warning, "PM0001", "warn", "a.md", 1)];
        Diagnostic[] bad = [.. mild, new(DiagnosticSeverity.Error, "PM9999", "error", null, null)];

        // Act
        var clean = new CompileResult(none, 3);
        var mildResult = new CompileResult(mild, 1);
        var failed = new CompileResult(bad, 1);

        // Assert
        Assert.True(clean.Success);
        Assert.True(mildResult.Success);
        Assert.False(failed.Success);
        Assert.Equal(3, clean.PageCount);
    }

    /// <summary>
    ///     Proves that a result validates its arguments and keeps its own read-only copy of the diagnostics, so that
    ///     changing the caller's list afterwards does not change the result.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileResult_Construction_ValidatesAndCopiesDiagnostics()
    {
        // Arrange: a list that the caller owns
        var list = new List<Diagnostic> { new(DiagnosticSeverity.Warning, "PM0001", "warn", "a.md", 1) };

        // Act: create the result, then change the caller's list
        var result = new CompileResult(list, 2);
        list.Add(new Diagnostic(DiagnosticSeverity.Error, "PM9999", "error", null, null));
        list.Clear();

        // Assert: the result is unaffected, and invalid arguments are rejected
        var kept = Assert.Single(result.Diagnostics);
        Assert.Equal("PM0001", kept.Code);
        Assert.True(result.Success);
        Assert.Throws<ArgumentNullException>(() => new CompileResult(null!, 1));
        Assert.Throws<ArgumentException>(() => new CompileResult([null!], 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CompileResult([], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => result with { PageCount = -1 });
    }

    /// <summary>
    ///     Proves that a diagnostic carries all of its fields and has value equality.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Diagnostic_Construction_CarriesFieldsAndHasValueEquality()
    {
        // Arrange / Act: two diagnostics with the same values and one with a different line
        var a = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "message", "s.md", 3);
        var b = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "message", "s.md", 3);
        var c = a with { Line = 4 };

        // Assert: fields are readable and equality compares values
        Assert.Equal(DiagnosticSeverity.Warning, a.Severity);
        Assert.Equal("PM0001", a.Code);
        Assert.Equal("message", a.Message);
        Assert.Equal("s.md", a.Source);
        Assert.Equal(3, a.Line);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    /// <summary>
    ///     Proves that each kind of problem that the library can report is reported with its own well-formed code (PM and
    ///     four digits), by compiling a document that causes each kind and reading the diagnostics from the result.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_DiagnosticCodes_AllCodes_AreWellFormedAndUnique()
    {
        // Arrange: one document for each kind of problem that a caller can cause, with the code it must give
        (string Markdown, string Code)[] scenarios =
        [
            ("| a |\n|---|\n| 1 |\n", "PM0001"),
            ("![alt](image.png)", "PM0002"),
            ("<div>block</div>", "PM0003"),
            ("text <b>inline</b>", "PM0004"),
            ("text[^1]\n\n[^1]: note\n", "PM0005"),
            ("[text](relative.md)", "PM0006"),
            (new string('>', 100) + " deep", "PM0007"),
            ("check \u2713", "PM0008"),
            (string.Empty, "PM0009")
        ];

        // Act: compile each and collect the distinct codes that it reported
        var reported = scenarios
            .Select(scenario =>
            {
                Compile(scenario.Markdown, null, out var result);
                return result.Diagnostics.Select(d => d.Code).Distinct().ToList();
            })
            .ToList();

        // Assert: each document reports exactly its own code, every code is well formed, and no two kinds share one
        for (var index = 0; index < scenarios.Length; index++)
        {
            Assert.Equal([scenarios[index].Code], reported[index]);
        }

        var codes = reported.SelectMany(list => list).ToList();
        Assert.All(codes, code => Assert.Matches(new Regex("^PM[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(5)), code));
        Assert.Equal(scenarios.Length, codes.Distinct().Count());
    }

    /// <summary>
    ///     Proves that the accessibility pass reports every finding of the checker as a warning with the accessibility
    ///     code, and nothing for a document that passes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CheckAccessibility_Findings_AreWarnings()
    {
        // Arrange: a compiled document (passes) and a plain PDF file with no tags, title, or language (fails)
        var good = Compile("# Fine\n\ntext", null, out _);
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        var bad = document.ToArray();

        // Act
        var none = PrintMarkCompiler.CheckAccessibility(good);
        var findings = PrintMarkCompiler.CheckAccessibility(bad);

        // Assert
        Assert.Empty(none);
        Assert.NotEmpty(findings);
        Assert.All(findings, d =>
        {
            Assert.Equal("PM0011", d.Code);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.StartsWith("Accessibility check:", d.Message, StringComparison.Ordinal);
        });
        Assert.Throws<ArgumentNullException>(() => PrintMarkCompiler.CheckAccessibility(null!));
    }

    /// <summary>
    ///     Proves that one compiler can be used from several threads at once and gives the same bytes every time.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ConcurrentCalls_GiveIdenticalOutput()
    {
        // Arrange
        var compiler = new PrintMarkCompiler(new CompileOptions { Justify = true });
        MarkdownSource[] sources = [new("doc.md", "# Title\n\n" + string.Join("\n\n", Enumerable.Range(0, 30).Select(i => $"Paragraph {i} with [a link](https://example.com/{i}) and more words to fill the line.")))];
        var expected = compiler.Compile(sources, out _);

        // Act: compile from several threads at once
        var results = new byte[8][];
        Parallel.For(0, results.Length, i => results[i] = compiler.Compile(sources, out _));

        // Assert
        Assert.All(results, bytes => Assert.Equal(expected, bytes));
    }

    /// <summary>
    ///     Proves that no date is written unless one is given, and that the given date is written to the information
    ///     dictionary.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CreationDate_IsOnlyWrittenWhenGiven()
    {
        // Arrange
        var date = new DateTimeOffset(2025, 12, 31, 23, 59, 58, TimeSpan.Zero);

        // Act
        var without = Compile("text", null, out _);
        var with = Compile("text", new CompileOptions { CreationDate = date }, out _);

        // Assert
        using var a = PdfDocument.Open(without);
        using var b = PdfDocument.Open(with);
        Assert.Null(a.Info.CreationDate);
        Assert.Null(a.Info.ModificationDate);
        Assert.Equal(date, b.Info.CreationDate);
        Assert.Equal(date, b.Info.ModificationDate);
    }
}
