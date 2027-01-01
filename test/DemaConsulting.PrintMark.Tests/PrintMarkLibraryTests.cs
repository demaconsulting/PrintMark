using System.Globalization;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests for the PrintMarkLibrary system, exercising only its public API the way a consumer would and
///     reading the resulting PDF files back with the PDF library: page counts, text, structure tags, link annotations,
///     page boxes, embedded fonts, and the accessibility checker.
/// </summary>
public class PrintMarkLibraryTests
{
    /// <summary>
    ///     The margin of the built-in theme in points; text must stay at least this far from every page edge.
    /// </summary>
    private const double Margin = 72;

    /// <summary>
    ///     Allowed difference in points when comparing glyph extents with the margins (glyph boxes include side bearings).
    /// </summary>
    private const double Slack = 1.5;

    /// <summary>
    ///     The height of a US Letter page in points.
    /// </summary>
    private const double LetterHeight = 792;

    /// <summary>
    ///     The width of a US Letter page in points.
    /// </summary>
    private const double LetterWidth = 612;

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, CompileOptions? options = null) =>
        Compile(markdown, options, out _);

    /// <summary>
    ///     Compiles one Markdown text named <c>doc.md</c> and opens the result.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The PDF file read back.</returns>
    private static PdfReadback Compile(string markdown, CompileOptions? options, out CompileResult result)
    {
        var bytes = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out result);
        return PdfReadback.Open(bytes);
    }

    /// <summary>
    ///     Creates text of a given number of words, deterministic and with words of varying length.
    /// </summary>
    /// <param name="count">The number of words.</param>
    /// <param name="prefix">A word that starts the text, to recognize a paragraph in the output.</param>
    /// <returns>The words separated by single spaces.</returns>
    private static string Words(int count, string prefix)
    {
        string[] vocabulary = ["alpha", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel", "india", "kilo"];
        return prefix + " " + string.Join(' ', Enumerable.Range(0, count).Select(i => vocabulary[(i * 7) % vocabulary.Length]));
    }

    /// <summary>
    ///     Selects the lines of a page that lie inside the margins, which excludes the running header and footer.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="page">The zero-based page index.</param>
    /// <returns>The content lines in drawing order.</returns>
    private static List<ReadLine> ContentLines(PdfReadback pdf, int page) =>
        pdf.Lines(page).Where(l => l.Top > Margin - 1 && l.Bottom < LetterHeight - Margin + 1).ToList();

    /// <summary>
    ///     Tests whether an element is a heading (<c>H1</c> through <c>H6</c>).
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for a heading.</returns>
    private static bool IsHeadingElement(ReadElement element) => element.Type.Length == 2 && element.Type[0] == 'H' && char.IsDigit(element.Type[1]);

    /// <summary>
    ///     A writable stream that fails every write, to prove that the compiler reports a failing output.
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
    ///     Proves that a consumer can read a Markdown file as a named source: the text is read as UTF-8 and the name
    ///     is the path as supplied.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_FromFile_ReadsUtf8TextAndKeepsPath()
    {
        // Arrange: write a UTF-8 file containing non-ASCII text to a scratch folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string text = "# Caf\u00E9 \u2014 Example\n";
        var path = scratch.WriteText("source.md", text);

        // Act: read the file through the public API
        var source = MarkdownSource.FromFile(scratch.Scope, path);

        // Assert: the text round-trips and the name is the path the caller supplied
        Assert.Equal(text, source.Text);
        Assert.Equal(path, source.Name);
    }

    /// <summary>
    ///     Proves that a relative path is resolved against the base folder of the scope the caller supplies, never
    ///     against the working directory of the process, and that the name stays the path as supplied.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_FromFile_RelativePath_IsResolvedAgainstTheScopeBase()
    {
        // Arrange: a file below the base folder of the scope
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("docs/chapter.md", "# Chapter\n");

        // Act: read it by a path that is relative to the base of the scope
        var source = MarkdownSource.FromFile(scratch.Scope, "docs/chapter.md");

        // Assert: the content was found there, and the name is the relative path
        Assert.Equal("# Chapter\n", source.Text);
        Assert.Equal("docs/chapter.md", source.Name);
    }

    /// <summary>
    ///     Proves that the link mode and the roots of the scope the caller supplies govern which Markdown file may be
    ///     read: a link inside the root is followed in the within mode, a link that leads out is refused, and every link
    ///     is refused in the block mode, while the follow mode reads through any link.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_FromFile_LinkPolicyOfScope_GovernsWhichFilesAreRead()
    {
        // Arrange: a root folder holding a link to a folder inside it and a link to a folder outside it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("root/real/inside.md", "# Inside\n");
        scratch.WriteText("outside/secret.md", "# Secret\n");
        var kind = OperatingSystem.IsWindows() ? LinkKind.Junction : LinkKind.SymbolicLinkFolder;
        GateLink(scratch, kind, "root/to-inside", "root/real");
        GateLink(scratch, kind, "root/to-outside", "outside");
        var root = scratch.PathOf("root");

        // Act
        using var within = Scope.Contained(root, ["."], LinkMode.Within);
        using var block = Scope.Contained(root, ["."], LinkMode.Block);
        using var follow = Scope.Trusted(root);

        // Assert: within follows the link that stays inside and refuses the one that leaves
        Assert.Equal("# Inside\n", MarkdownSource.FromFile(within, "to-inside/inside.md").Text);
        Assert.ThrowsAny<UnauthorizedAccessException>(() => MarkdownSource.FromFile(within, "to-outside/secret.md"));

        // Assert: block refuses both links, and reads the file that is reached without a link
        Assert.ThrowsAny<UnauthorizedAccessException>(() => MarkdownSource.FromFile(block, "to-inside/inside.md"));
        Assert.Equal("# Inside\n", MarkdownSource.FromFile(block, "real/inside.md").Text);

        // Assert: follow reads through both
        Assert.Equal("# Secret\n", MarkdownSource.FromFile(follow, "to-outside/secret.md").Text);
    }

    /// <summary>
    ///     Proves that a scope with roots refuses to write the PDF file outside them and writes nothing, and that the
    ///     PDF file replaces a hard link at its path instead of writing through it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Compile_FilePath_ScopeGovernsOutput_RefusesOutsideRootAndNeverWritesThroughLinks()
    {
        // Arrange: a root folder, a sibling outside it, and a hard link inside the root to a file outside it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.CreateFolder("root");
        var other = scratch.WriteText("outside/other.txt", "precious");
        GateLink(scratch, LinkKind.HardLink, "root/out.pdf", "outside/other.txt");
        using var contained = Scope.Create(new ScopeOptions
        {
            BaseDirectory = scratch.PathOf("root"),
            Roots = ["."],
            LinkMode = LinkMode.Within,
            AllowHardLinks = true
        });
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("doc.md", "# Title\n\nSome text.\n")];

        // Act / Assert: an output outside the root is refused, and nothing is created there
        Assert.ThrowsAny<UnauthorizedAccessException>(() => compiler.Compile(sources, contained, scratch.PathOf("outside/new.pdf")));
        Assert.False(File.Exists(scratch.PathOf("outside/new.pdf")));

        // Act: write onto the hard link inside the root
        compiler.Compile(sources, contained, "out.pdf");

        // Assert: the name was replaced by the PDF file and the file it shared content with is unchanged
        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(scratch.PathOf("root/out.pdf")), 0, 5), StringComparison.Ordinal);
        Assert.Equal("precious", File.ReadAllText(other));
    }

    /// <summary>
    ///     Proves that a compilation that writes its PDF file through a contained scope follows the rules of the scope for
    ///     a link at the destination: a hard-linked name is refused unless the caller allows hard links, a symbolic link is
    ///     refused by <c>Block</c>, and <c>Within</c> writes through it to a file under the roots and keeps the link.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Compile_FilePath_ContainedScope_DecidesLinksAtTheDestinationByTheMode()
    {
        // Arrange: a hard-linked name in a root, and a symbolic link to a file in the same root
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("root/kept.txt", "precious");
        GateLink(scratch, LinkKind.HardLink, "root/hard.pdf", "root/kept.txt");
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("doc.md", "# Title\n\nSome text.\n")];

        // Act / Assert: both contained modes refuse the hard-linked name and change neither name
        foreach (var mode in new[] { LinkMode.Within, LinkMode.Block })
        {
            using var contained = Scope.Contained(scratch.PathOf("root"), ["."], mode);
            var refused = Assert.Throws<PathAccessException>(() => compiler.Compile(sources, contained, "hard.pdf"));
            Assert.Equal(PathFault.HardLinkRefused, refused.Fault);
            Assert.Equal("precious", File.ReadAllText(scratch.PathOf("root/kept.txt")));
        }

        // Arrange: a symbolic link to a file in the root (skipped where links cannot be created)
        scratch.WriteText("root/real.pdf", "old");
        GateLink(scratch, LinkKind.SymbolicLinkFile, "root/link.pdf", "root/real.pdf");

        // Act / Assert: block refuses the link, and within writes through it and keeps the link
        using (var block = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Block))
        {
            Assert.Equal(PathFault.LinkRefused, Assert.Throws<PathAccessException>(() => compiler.Compile(sources, block, "link.pdf")).Fault);
            Assert.Equal("old", File.ReadAllText(scratch.PathOf("root/real.pdf")));
        }

        using var within = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Within);
        compiler.Compile(sources, within, "link.pdf");
        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(scratch.PathOf("root/real.pdf")), 0, 5), StringComparison.Ordinal);
        Assert.NotNull(new FileInfo(scratch.PathOf("root/link.pdf")).LinkTarget);
    }

    /// <summary>
    ///     Creates a link in a scratch folder, skipping the test when the machine cannot create the kind and failing it
    ///     when the run requires the kind (<c>FILESCOPE_REQUIRE_LINKS=1</c>, as in CI).
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="kind">The kind of link.</param>
    /// <param name="link">The link, relative to the scratch folder.</param>
    /// <param name="target">The target, relative to the scratch folder.</param>
    private static void GateLink(ScratchDirectory scratch, LinkKind kind, string link, string target)
    {
        if (!scratch.CanCreateLink(kind, out var reason))
        {
            if (ScratchDirectory.IsLinkRequired(kind))
            {
                Assert.Fail(reason);
            }

            Assert.Skip(reason);
        }

        Assert.True(scratch.TryCreateLink(kind, link, target, out _, out reason), reason);
    }

    /// <summary>
    ///     Proves that a missing file is reported with the standard .NET exception rather than hidden.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_FromFile_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange: a path in a scratch folder that does not exist
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var path = scratch.PathOf("missing.md");

        // Act / Assert: the I/O problem surfaces to the caller
        Assert.Throws<FileNotFoundException>(() => MarkdownSource.FromFile(scratch.Scope, path));
    }

    /// <summary>
    ///     Proves that invalid arguments to the source constructor are rejected with the documented exceptions.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MarkdownSource_InvalidArguments_ThrowArgumentExceptions()
    {
        // Act / Assert: a null name, an empty name, and a null text are all rejected
        Assert.Throws<ArgumentNullException>(() => new MarkdownSource(null!, "text"));
        Assert.Throws<ArgumentException>(() => new MarkdownSource(string.Empty, "text"));
        Assert.Throws<ArgumentNullException>(() => new MarkdownSource("name.md", null!));
    }

    /// <summary>
    ///     Proves that a diagnostic exposes the severity, code, message, source name, and line it was created with, and
    ///     that location is optional.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Diagnostics_Construction_ExposesAllFields()
    {
        // Arrange / Act: create one located diagnostic and one that applies to the whole document
        var located = new Diagnostic(DiagnosticSeverity.Warning, "PM0001", "A table was converted to text.", "a.md", 12);
        var global = new Diagnostic(DiagnosticSeverity.Error, "PM9999", "Something failed.", null, null);

        // Assert: every field is observable, and the location can be absent
        Assert.Equal(DiagnosticSeverity.Warning, located.Severity);
        Assert.Equal("PM0001", located.Code);
        Assert.Equal("A table was converted to text.", located.Message);
        Assert.Equal("a.md", located.Source);
        Assert.Equal(12, located.Line);
        Assert.Null(global.Source);
        Assert.Null(global.Line);
        Assert.True(DiagnosticSeverity.Info < DiagnosticSeverity.Warning);
        Assert.True(DiagnosticSeverity.Warning < DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a host can act on a diagnostic by its public constant and look the code up in the catalog: a document
    ///     with a link that cannot be followed gives a diagnostic whose code is <see cref="DiagnosticCodes.UnsupportedLinkTarget"/>,
    ///     and the catalog describes that code with the severity that the diagnostic has and says that strict mode escalates it.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_DiagnosticCatalog_ReportedDiagnostic_IsFoundByItsConstantAndDescribed()
    {
        // Arrange: a document with a relative link to a file that is not part of the document
        var compiler = new PrintMarkCompiler();

        // Act: compile it, pick the diagnostic by the constant, and look the code up
        compiler.Compile([new MarkdownSource("doc.md", "See [other](other.md).\n")], out var result);
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget);
        var info = DiagnosticCatalog.Find(diagnostic.Code);

        // Assert: the catalog knows the code, agrees with the severity, names the constant, and knows it is strict
        Assert.NotNull(info);
        Assert.Equal(diagnostic.Severity, info.DefaultSeverity);
        Assert.Equal(nameof(DiagnosticCodes.UnsupportedLinkTarget), info.Name);
        Assert.True(info.EscalatesInStrict);
        Assert.Contains(DiagnosticCatalog.All, entry => entry.Code == diagnostic.Code);
    }

    /// <summary>
    ///     Proves, through the public API alone, that a host decides the level of single codes: a strict project fails on a
    ///     link that cannot be followed, the same project with that code set to a warning by the overrides of the project
    ///     builds, the same document compiled as plain sources follows the options of the compiler, and a code that the
    ///     catalog does not define is refused.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SeverityOverrides_StrictProjectAndPlainSources_OverrideBeatsStrictForTheNamedCode()
    {
        // Arrange: a strict project with a link that cannot be followed, and the same text as plain sources
        const string Markdown = "# Title\n\nSee [other](other/file.md).\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", Markdown);
        scratch.WriteText("printmark.yaml", "printmark: 1\nstrict: true\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var lowered = new ProjectOverrides { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.UnsupportedLinkTarget] = DiagnosticSeverity.Warning } };

        // Act
        var strict = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        new PrintMarkCompiler().Compile(strict, out var strictResult);
        var byOverride = PrintMarkProject.Load(scope, "printmark.yaml", lowered, TestContext.Current.CancellationToken);
        new PrintMarkCompiler().Compile(byOverride, out var overriddenResult);
        var raisedOptions = new CompileOptions { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.UnsupportedLinkTarget] = DiagnosticSeverity.Error } };
        new PrintMarkCompiler(raisedOptions).Compile([new MarkdownSource("a.md", Markdown)], out var plainResult);

        // Assert: strict alone fails; the override keeps a warning and the build succeeds; plain sources follow the options
        Assert.False(strictResult.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(overriddenResult.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.True(overriddenResult.Success);
        Assert.False(plainResult.Success);
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { ["PM9999"] = DiagnosticSeverity.Info } }));
    }

    /// <summary>
    ///     Proves the main use of the library: Markdown goes in and a PDF file comes out, through the stream, file, and
    ///     byte array forms of the compile method, with the same page count and the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Compile_Markdown_WritesPdfToStreamFileAndBytes()
    {
        // Arrange: a compiler with defaults, one source, and an output path in a scratch folder
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("doc.md", "# Title\n\nSome text.\n")];
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var path = scratch.PathOf("out.pdf");
        using var stream = new MemoryStream();

        // Act: compile to a stream, to a file, and to bytes
        var streamResult = compiler.Compile(sources, stream);
        var fileResult = compiler.Compile(sources, scratch.Scope, path);
        var bytes = compiler.Compile(sources, out var bytesResult);

        // Assert: all three give a PDF file with the page count from the result, and identical content
        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(bytes, 0, 5), StringComparison.Ordinal);
        Assert.Equal(bytes, stream.ToArray());
        Assert.True(stream.CanWrite, "The stream must be left open");
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(1, streamResult.PageCount);
        Assert.Equal(1, fileResult.PageCount);
        Assert.Equal(1, bytesResult.PageCount);
        Assert.True(bytesResult.Success);
        Assert.Empty(bytesResult.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(1, pdf.PageCount);
        Assert.Contains("Some text.", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a failing output is reported with the standard .NET exceptions and does not damage what is
    ///     already there: a stream that fails to accept the bytes surfaces its <see cref="IOException"/> and is left
    ///     open, and a file that cannot be written leaves an existing destination untouched and no temporary file
    ///     behind.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Compile_FailingOutput_ReportsIoErrorAndKeepsExistingOutput()
    {
        // Arrange: a stream that fails on write, and a destination that is an existing folder
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] sources = [new("doc.md", "# Title\n\nSome text.\n")];
        using var failing = new FailingStream();
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var keep = scratch.WriteText("out.pdf/keep.txt", "keep");
        var destination = scratch.PathOf("out.pdf");

        // Act
        var streamFailure = Assert.Throws<IOException>(() => compiler.Compile(sources, failing));
        var destinationFailure = Record.Exception(() => compiler.Compile(sources, scratch.Scope, destination));

        // Assert: the stream stays open, the I/O problems reach the caller, and nothing was damaged or left behind
        Assert.Equal("The stream failed.", streamFailure.Message);
        Assert.True(failing.CanWrite);
        Assert.True(destinationFailure is IOException or UnauthorizedAccessException, $"Unexpected: {destinationFailure}");
        Assert.Equal("keep", File.ReadAllText(keep));
        Assert.Equal([destination], Directory.GetFileSystemEntries(scratch.Path));
    }

    /// <summary>
    ///     Proves that several sources are compiled as one document in the order supplied.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_MultipleSources_TwoSources_ContentAppearsInSuppliedOrder()
    {
        // Arrange: two chapters, supplied second chapter last
        MarkdownSource[] sources =
        [
            new("one.md", "# Chapter One\n\nFirst chapter text."),
            new("two.md", "# Chapter Two\n\nSecond chapter text.")
        ];

        // Act
        var bytes = new PrintMarkCompiler().Compile(sources, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: one document with both chapters, in the order supplied, each heading tagged
        var text = pdf.FoldedAllText;
        Assert.True(text.IndexOf("Chapter One", StringComparison.Ordinal) < text.IndexOf("First chapter text.", StringComparison.Ordinal));
        Assert.True(text.IndexOf("First chapter text.", StringComparison.Ordinal) < text.IndexOf("Chapter Two", StringComparison.Ordinal));
        Assert.True(text.IndexOf("Chapter Two", StringComparison.Ordinal) < text.IndexOf("Second chapter text.", StringComparison.Ordinal));
        Assert.Equal(["Chapter One", "Chapter Two"], pdf.Elements.Where(element => element.Type == "H1").Select(element => element.Text));
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that all six heading levels, written both ways, appear in document order, tagged as headings.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Headings_AllSixLevels_AppearInDocumentOrder()
    {
        // Arrange: six levels with number signs, and an underlined heading of level one and two after them
        const string markdown = "# One\n\n## Two\n\n### Three\n\n#### Four\n\n##### Five\n\n###### Six\n\nSetext One\n==========\n\nSetext Two\n----------\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: the headings are tagged with their types in order, and printed in the same order
        var headings = pdf.Elements.Where(IsHeadingElement).ToList();
        Assert.Equal(["One", "Two", "Three", "Four", "Five", "Six", "Setext One", "Setext Two"], headings.Select(h => h.Text));
        Assert.Equal(["H1", "H2", "H3", "H4", "H5", "H6", "H1", "H2"], headings.Select(h => h.Type));
        var printed = ContentLines(pdf, 0).Select(l => l.Text).ToList();
        Assert.Equal(headings.Select(h => h.Text), printed.Where(t => headings.Any(h => h.Text == t)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that emphasis, strong emphasis, strikethrough, and code spans keep the words of the paragraph and are
    ///     drawn in the matching faces.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InlineFormatting_EmphasisStrongStrikeCode_TextPreserved()
    {
        // Arrange
        const string markdown = "Plain *slanted* **heavy** ~~gone~~ `mono` end.";

        // Act
        using var pdf = Compile(markdown);

        // Assert: the line has exactly the words of the source
        Assert.Contains("Plain slanted heavy gone mono end.", ContentLines(pdf, 0).Select(l => l.Text));

        // Assert: each styled word is drawn in its own face (the letters are in drawing order, so find the word in them)
        var letters = pdf.Letters(0);
        var text = string.Concat(letters.Select(l => l.Text));
        string FaceOf(string word) => letters[text.IndexOf(word, StringComparison.Ordinal)].FontName;
        Assert.Contains("Italic", FaceOf("slanted"), StringComparison.Ordinal);
        Assert.Contains("Bold", FaceOf("heavy"), StringComparison.Ordinal);
        Assert.Contains("Mono", FaceOf("mono"), StringComparison.Ordinal);
        Assert.EndsWith("LiberationSans", FaceOf("Plain"), StringComparison.Ordinal);

        // Assert: the struck word has a line through it
        Assert.Contains(pdf.Rectangles(0), r => r.Height < 2 && r.Width > 10 && r.Width < 60);
    }

    /// <summary>
    ///     Proves that nested bulleted and numbered lists show a marker for every item, tagged as lists with labels and
    ///     bodies, with the nested list inside the body of its item.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Lists_NestedBulletAndNumbered_MarkersAndTextPresent()
    {
        // Arrange: a bulleted list with a nested numbered list, and a numbered list starting at 3
        const string markdown = "* first\n* second\n  1. inner one\n  2. inner two\n* third\n\n3. three\n4. four\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: markers and text are all there
        var text = pdf.FoldedAllText;
        foreach (var expected in new[] { "\u2022 first", "\u2022 second", "1. inner one", "2. inner two", "\u2022 third", "3. three", "4. four" })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        // Assert: the structure is list > item > label and body, and the inner list is inside the body of its item
        var elements = pdf.Elements;
        Assert.Equal(3, elements.Count(e => e.Type == "L"));
        Assert.Equal(7, elements.Count(e => e.Type == "LI"));
        Assert.Equal(7, elements.Count(e => e.Type == "Lbl"));
        Assert.Equal(7, elements.Count(e => e.Type == "LBody"));
        var inner = elements.First(e => e.Type == "L" && e.Depth > 1);
        Assert.Contains("inner one", inner.Text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that quoted text is printed, tagged as a quotation, and set apart by a bar.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BlockQuotes_QuotedText_PresentInOutput()
    {
        // Arrange: a quotation with two paragraphs between normal text
        const string markdown = "Before.\n\n> Quoted first paragraph.\n>\n> Quoted second paragraph.\n\nAfter.\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: text present in order, tagged as one quotation holding both paragraphs
        var text = pdf.FoldedAllText;
        Assert.True(text.IndexOf("Before.", StringComparison.Ordinal) < text.IndexOf("Quoted first paragraph.", StringComparison.Ordinal));
        Assert.True(text.IndexOf("Quoted second paragraph.", StringComparison.Ordinal) < text.IndexOf("After.", StringComparison.Ordinal));
        var quote = Assert.Single(pdf.Elements, e => e.Type == "BlockQuote");
        Assert.Contains("Quoted first paragraph.", quote.Text, StringComparison.Ordinal);
        Assert.Contains("Quoted second paragraph.", quote.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("After.", quote.Text, StringComparison.Ordinal);

        // Assert: the quoted lines are indented and a bar is drawn to their left beside each of them
        var first = pdf.Lines(0).First(l => l.Text.StartsWith("Quoted first", StringComparison.Ordinal));
        var second = pdf.Lines(0).First(l => l.Text.StartsWith("Quoted second", StringComparison.Ordinal));
        var before = pdf.Lines(0).First(l => l.Text == "Before.");
        Assert.True(first.Left > before.Left + 10);
        var bars = pdf.Rectangles(0).Where(r => r.Width < 5 && r.Left < first.Left).ToList();
        Assert.Contains(bars, bar => bar.Top <= first.Top && bar.Top + bar.Height >= first.Bottom);
        Assert.Contains(bars, bar => bar.Top <= second.Top && bar.Top + bar.Height >= second.Bottom);
    }

    /// <summary>
    ///     Proves that a fenced code block is printed verbatim: indentation, blank lines, and special characters stay,
    ///     in the fixed-pitch face.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_FencedCode_PreservedVerbatim()
    {
        // Arrange: code with indentation, a blank line, and characters that Markdown would treat as formatting
        const string markdown = "```csharp\nif (a < b)\n{\n    var s = \"*not emphasis*\";\n\n    return s;\n}\n```\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: each line is printed as written
        var lines = ContentLines(pdf, 0);
        var texts = lines.Select(l => l.Text).ToList();
        Assert.Equal(["if (a < b)", "{", "    var s = \"*not emphasis*\";", "    return s;", "}"], texts);

        // Assert: the blank line is kept as space between its neighbors (two line pitches instead of one)
        var pitch = lines[1].Top - lines[0].Top;
        Assert.Equal(2 * pitch, lines[3].Top - lines[2].Top, 0.5);

        // Assert: fixed-pitch face, tagged as code, on a shaded panel behind the code
        Assert.All(lines, l => Assert.Contains("Mono", l.FontName, StringComparison.Ordinal));
        Assert.Contains(pdf.Elements, e => e.Type == "Code" && e.Text.Contains("return s;", StringComparison.Ordinal));
        Assert.Contains(pdf.Rectangles(0), r => r.Left < lines[0].Left && r.Top <= lines[0].Top && r.Top + r.Height >= lines[0].Bottom);
        Assert.Contains(pdf.Rectangles(0), r => r.Left < lines[^1].Left && r.Top <= lines[^1].Top && r.Top + r.Height >= lines[^1].Bottom);
    }

    /// <summary>
    ///     Proves that an indented code block is printed in the fixed-pitch face with every character kept: leading
    ///     indentation beyond the code marker, runs of spaces inside a line (no reflow), and the blank line between two
    ///     parts of the block.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_IndentedCode_PreservedVerbatimInFixedPitch()
    {
        // Arrange: a paragraph, then an indented block with a deeper line, spaced words, and a blank line
        const string markdown = "Intro text.\n\n    first   line  with    gaps\n      deeper line\n\n    after blank\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: the code lines keep their spaces, and the blank line stays as vertical space
        var code = ContentLines(pdf, 0).Where(l => l.FontName.Contains("Mono", StringComparison.Ordinal)).ToList();
        Assert.Equal(["first   line  with    gaps", "  deeper line", "after blank"], code.Select(l => l.Text));
        var pitch = code[1].Top - code[0].Top;
        Assert.Equal(2 * pitch, code[2].Top - code[1].Top, 0.5);
        Assert.Contains(pdf.Elements, e => e.Type == "Code" && e.Text.Contains("after blank", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that lines of code longer than the content width are wrapped at the content edge instead of being
    ///     clipped, with no character lost, and that blank lines (single and repeated) stay as vertical space between
    ///     the lines around them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_LongLinesAndBlankLines_WrapAtContentEdgeAndKeepEveryLine()
    {
        // Arrange: a short line, a blank line, a line much wider than the page, two blank lines, and a last line
        var longLine = "long = " + string.Concat(Enumerable.Range(0, 40).Select(i => $"item{i:00}, "));
        var markdown = $"```\nshort\n\n{longLine}\n\n\nlast\n```\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: every row lies inside the margins, and the rows hold the characters of each source line in order
        var rows = ContentLines(pdf, 0);
        Assert.All(rows, row =>
        {
            Assert.True(row.Left >= Margin - Slack, $"left {row.Left}");
            Assert.True(row.Right <= LetterWidth - Margin + Slack, $"right {row.Right}");
        });
        Assert.Equal("short", rows[0].Text);
        Assert.Equal("last", rows[^1].Text);
        var wrapped = rows.Skip(1).Take(rows.Count - 2).ToList();
        Assert.True(wrapped.Count > 1, "The long line must wrap onto several rows");
        // Code wraps after a space where it can, and the space at the end of a row is not extracted
        Assert.Equal(longLine.TrimEnd().Replace(" ", string.Empty, StringComparison.Ordinal), string.Concat(wrapped.Select(row => row.Text)).Replace(" ", string.Empty, StringComparison.Ordinal));

        // Assert: one row pitch everywhere, one blank row before and two blank rows after the long line
        var pitch = wrapped[1].Top - wrapped[0].Top;
        Assert.Equal(2 * pitch, wrapped[0].Top - rows[0].Top, 0.5);
        Assert.All(wrapped.Zip(wrapped.Skip(1)), pair => Assert.Equal(pitch, pair.Second.Top - pair.First.Top, 0.5));
        Assert.Equal(3 * pitch, rows[^1].Top - wrapped[^1].Top, 0.5);
    }

    /// <summary>
    ///     Proves that a code block that does not fit on one page continues on the next page without losing, repeating,
    ///     or reordering a line, and keeps its blank lines wherever the page break does not fall.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CodeBlocks_LongBlockOverSeveralPages_ContinuesWithoutLossAndKeepsBlankLines()
    {
        // Arrange: 150 numbered lines with a blank line after every tenth, in one fenced block
        var lines = new List<string>();
        for (var number = 1; number <= 150; number++)
        {
            lines.Add($"row {number:000}");
            if (number % 10 == 0)
            {
                lines.Add(string.Empty);
            }
        }

        var markdown = "```\n" + string.Join('\n', lines) + "\n```\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: several pages, and the rows of all pages in order are exactly the numbered lines
        Assert.True(pdf.PageCount > 1);
        var pages = Enumerable.Range(0, pdf.PageCount).Select(page => ContentLines(pdf, page)).ToList();
        Assert.All(pages, page => Assert.NotEmpty(page));
        Assert.Equal(
            Enumerable.Range(1, 150).Select(number => $"row {number:000}"),
            pages.SelectMany(page => page).Select(row => row.Text));

        // Assert: on each page, a blank line after a tenth row is one extra row pitch and no other gap is
        var pitch = pages[0][1].Top - pages[0][0].Top;
        foreach (var page in pages)
        {
            foreach (var (current, next) in page.Zip(page.Skip(1)))
            {
                var currentNumber = int.Parse(current.Text.AsSpan(4), CultureInfo.InvariantCulture);
                var expected = currentNumber % 10 == 0 ? 2 * pitch : pitch;
                Assert.Equal(expected, next.Top - current.Top, 0.5);
            }
        }

        Assert.Contains(pdf.Elements, e => e.Type == "Code");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a horizontal rule is drawn across the text width between the paragraphs it separates.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_ThematicBreaks_Rule_SeparatesParagraphs()
    {
        // Arrange
        const string markdown = "Above the rule.\n\n---\n\nBelow the rule.\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: a thin rectangle as wide as the text lies between the two paragraphs
        var above = pdf.Lines(0).First(l => l.Text == "Above the rule.");
        var below = pdf.Lines(0).First(l => l.Text == "Below the rule.");
        var rule = Assert.Single(pdf.Rectangles(0), r => r.Height < 2);
        Assert.Equal(LetterWidth - (2 * Margin), rule.Width, 0.5);
        Assert.Equal(Margin, rule.Left, 0.5);
        Assert.True(rule.Top > above.Bottom);
        Assert.True(rule.Top + rule.Height < below.Top);
    }

    /// <summary>
    ///     Proves that links to absolute addresses become clickable annotations that belong to link elements of the
    ///     structure, while a relative link is printed as plain text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Hyperlinks_AbsoluteLink_ProducesLinkAnnotation()
    {
        // Arrange: an inline link, a bare address, a mail link, and a relative link
        const string markdown = "See [the site](https://example.com/page?q=1), https://example.org/bare, [mail](mailto:a@example.com), and [local](other.md).";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: three annotations, each a link to a URI, with the target addresses in the file
        var links = pdf.Links(0);
        Assert.Equal(3, links.Count);
        Assert.All(links, link => Assert.Equal("URI", link.Action?.Type?.Value));
        var targets = Regex.Matches(pdf.Raw, @"/URI \(([^)]*)\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Groups[1].Value);
        Assert.Equal(["https://example.com/page?q=1", "https://example.org/bare", "mailto:a@example.com"], targets);

        // Assert: each has a link element in the structure, and the relative link is only text with a warning
        Assert.Equal(["the site", "https://example.org/bare", "mail"], pdf.Elements.Where(e => e.Type == "Link").Select(e => e.Text));
        Assert.Contains("local", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics, d => d.Code == "PM0006");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that http links, angle-bracket autolinks (web and mail), and bare web addresses are all clickable, with
    ///     the address as the text where the author gave none, and that unsafe schemes are printed as text only.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Hyperlinks_HttpAutolinksAndBareAddresses_AreClickableAndUnsafeSchemesAreText()
    {
        // Arrange: an http link, a web autolink, a mail autolink, a bare www address, and two unsafe schemes
        const string markdown = "[plain](http://example.com/a) <https://example.org/auto> <me@example.com> www.example.net and [x](javascript:alert(1)) [y](file:///etc/hosts)";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: four annotations with normalized targets, in order; the unsafe schemes are text and are reported
        var targets = Regex.Matches(pdf.Raw, @"/URI \(([^)]*)\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Groups[1].Value);
        Assert.Equal(["http://example.com/a", "https://example.org/auto", "mailto:me@example.com", "http://www.example.net/"], targets);
        Assert.Equal(4, pdf.Links(0).Count);
        Assert.Equal(["plain", "https://example.org/auto", "me@example.com", "www.example.net"], pdf.Elements.Where(e => e.Type == "Link").Select(e => e.Text));
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == "PM0006"));
        Assert.Contains("x y", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a front matter block is consumed and not printed: its text is not in the body of the document (the
    ///     title that it gives is the document title, so the running header may show it, but the block is never content).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_FrontMatter_Block_NotPrinted()
    {
        // Arrange: a block with the title, which becomes the title of the document, and a key that nothing prints
        const string markdown = "---\ntitle: Secret Metadata\nkeywords: hidden\nnote: Not Shown\n---\n\nVisible text.\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: the body has only the visible text, and no key or value of the block is printed anywhere else
        var text = pdf.FoldedAllText;
        Assert.Contains("Visible text.", text, StringComparison.Ordinal);
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("Secret Metadata", StringComparison.Ordinal) || e.Text.Contains("hidden", StringComparison.Ordinal));
        Assert.DoesNotContain("hidden", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Not Shown", text, StringComparison.Ordinal);
        Assert.DoesNotContain("title:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("---", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document with an image, an HTML block, inline HTML, and a footnote still compiles to a PDF file, with
    ///     a warning for each construct that falls back (not the footnote, which is placed as a note) and its text kept (the
    ///     tag of a known HTML element is dropped), and that a table next to them compiles without a warning.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_UnsupportedConstructs_TableImageHtml_WarnAndStillProducePdf()
    {
        // Arrange
        const string markdown = "| Name | Value |\n| --- | --- |\n| a | 1 |\n\nA picture ![Alternative text](https://example.org/pic.png) in text.\n\n<div>Raw html</div>\n\nInline <span>spanned</span> text and <!-- hidden --> comment.\n\nNote[^1].\n\n[^1]: Footnote text.\n";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: the compilation succeeded with warnings and the readable fallbacks are in the file
        Assert.True(result.Success);
        Assert.All(result.Diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        var codes = result.Diagnostics.Select(d => d.Code).ToList();
        Assert.DoesNotContain("PM0001", codes);
        Assert.Contains("PM0002", codes);
        Assert.Contains("PM0003", codes);
        Assert.Equal(2, codes.Count(code => code == "PM0004"));
        Assert.DoesNotContain("PM0005", codes);
        var text = pdf.FoldedAllText;
        foreach (var expected in new[] { "Name Value", "a 1", "Alternative text", "Raw html", "Inline spanned text and comment.", "Note1.", "1 Footnote text." })
        {
            Assert.Contains(expected, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("hidden", text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the tags of known HTML elements do not show in the PDF file: a <c>&lt;br&gt;</c> in a table cell
    ///     breaks the line, bold and code tags keep their text, and each tag is a warning (PM0004) that does not fail a
    ///     compilation.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_UnsupportedConstructs_KnownInlineTags_DoNotShowAndBreakInTableCell()
    {
        // Arrange: a table cell with a line break, and a sentence with bold, code, and span tags
        const string markdown = "| Name | Value |\n| --- | --- |\n| a | first<br>second |\n\nIt is <b>bold</b>, <code>code</code>, and <span>plain</span>.\n";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: no tag text, the words of the cell on two lines, and only PM0004 warnings
        Assert.True(result.Success);
        var text = pdf.FoldedAllText;
        Assert.DoesNotContain("<", text, StringComparison.Ordinal);
        Assert.Contains("It is bold, code, and plain.", text, StringComparison.Ordinal);
        var lines = pdf.Lines(0);
        Assert.Contains(lines, l => l.Text.Contains("first", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Text.Contains("first", StringComparison.Ordinal) && l.Text.Contains("second", StringComparison.Ordinal));
        Assert.Equal(7, result.Diagnostics.Count(d => d.Code == "PM0004" && d.Severity == DiagnosticSeverity.Warning));
        Assert.All(result.Diagnostics, d => Assert.Equal("PM0004", d.Code));
    }

    /// <summary>
    ///     Proves that an unknown inline tag such as <c>&lt;file&gt;</c> is written into the PDF file as typed, is reported
    ///     once as a warning that does not fail a strict project, and that the compilation still succeeds.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf()
    {
        // Arrange: a sentence with a placeholder tag
        const string markdown = "Copy the result to <file> and then close it.\n";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: the tag is in the text, and exactly one warning (PM0004) names it
        Assert.True(result.Success);
        Assert.Contains("Copy the result to <file> and then close it.", pdf.FoldedAllText, StringComparison.Ordinal);
        var report = Assert.Single(result.Diagnostics);
        Assert.Equal("PM0004", report.Code);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("<file>", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that diagnostics found in a document made of several sources name the source and the line of the text
    ///     that caused them, through the whole pipeline.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Diagnostics_SeveralSources_NameSourceAndLineOfEachConstruct()
    {
        // Arrange: a clean first source, and a second source with an HTML block, an image, and an inline tag on known lines
        MarkdownSource[] sources =
        [
            new("one.md", "# One\n\nClean text.\n"),
            new("two.md", "# Two\n\n<div>block</div>\n\nsee ![alt](https://example.org/x.png)\nand <b>bold</b>\n")
        ];

        // Act
        new PrintMarkCompiler().Compile(sources, out var result);

        // Assert: every diagnostic names two.md and the line of its construct
        var found = result.Diagnostics.Select(d => (d.Code, d.Source, d.Line)).ToList();
        Assert.Equal(
            [
                ("PM0003", "two.md", (int?)3),
                ("PM0002", "two.md", 5),
                ("PM0004", "two.md", 6),
                ("PM0004", "two.md", 6)
            ],
            found);
    }

    /// <summary>
    ///     Proves that the page size option gives pages with the media box of US Letter or ISO A4.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_PageSize_A4AndLetter_ProduceMatchingMediaBoxes()
    {
        // Act: compile the same text for each size, and with the default
        using var letter = Compile("Text", new CompileOptions { PageSize = PageSize.Letter });
        using var a4 = Compile("Text", new CompileOptions { PageSize = PageSize.A4 });
        using var byDefault = Compile("Text");

        // Assert
        Assert.Equal(LetterWidth, letter.Document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(LetterHeight, letter.Document.Pages[0].MediaBox.Height, 0.01);
        Assert.Equal(595.28, a4.Document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal(841.89, a4.Document.Pages[0].MediaBox.Height, 0.01);
        Assert.Equal(LetterWidth, byDefault.Document.Pages[0].MediaBox.Width, 0.01);
    }

    /// <summary>
    ///     Proves that a document gets a finished appearance without any option: bold sans headings that fall in size by
    ///     level, body text in a readable size, code in a fixed-pitch face on a panel, and a footer.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_DefaultAppearance_NoConfiguration_ProducesStyledDocument()
    {
        // Arrange
        const string markdown = "# Big\n\n## Medium\n\nBody text here.\n\n```\ncode\n```\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert
        var lines = pdf.Lines(0);
        var h1 = lines.First(l => l.Text == "Big");
        var h2 = lines.First(l => l.Text == "Medium");
        var body = lines.First(l => l.Text == "Body text here.");
        var code = lines.First(l => l.Text == "code");
        Assert.Contains("LiberationSans-Bold", h1.FontName, StringComparison.Ordinal);
        Assert.True(h1.FontSize > h2.FontSize);
        Assert.True(h2.FontSize > body.FontSize);
        Assert.InRange(body.FontSize, 10, 12);
        Assert.EndsWith("LiberationSans", body.FontName, StringComparison.Ordinal);
        Assert.Contains("LiberationMono", code.FontName, StringComparison.Ordinal);
        Assert.Contains(lines, l => l.Text == "Page 1 of 1");
        Assert.Contains(pdf.Rectangles(0), r => r.Width > 100 && r.Height > 10);
    }

    /// <summary>
    ///     Proves that every font used is embedded as a subset of a bundled Liberation face and that no standard font
    ///     that depends on the reader is used.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_EmbeddedFonts_CompiledDocument_EmbedsLiberationSubsets()
    {
        // Arrange: a document that uses regular, bold, italic, and fixed-pitch faces
        const string markdown = "# Heading\n\nPlain *italic* **bold** `mono`.\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: every glyph comes from an embedded subset font with a subset tag
        var letters = pdf.Letters(0);
        Assert.NotEmpty(letters);
        Assert.All(letters, letter =>
        {
            Assert.NotNull(letter.Font.Program);
            Assert.Matches("^[A-Z]{6}\\+Liberation(Sans|Mono|Serif)(-|$)", letter.FontName);
        });
        var names = letters.Select(l => l.FontName[7..]).Distinct().Order().ToList();
        Assert.Equal(["LiberationMono", "LiberationSans", "LiberationSans-Bold", "LiberationSans-Italic"], names);
        var raw = pdf.Raw;
        Assert.Contains("/FontFile2", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("/Helvetica", raw, StringComparison.Ordinal);
        Assert.True(pdf.Bytes.Length < 200_000, "Subsetting keeps the file far smaller than the font files.");
    }

    /// <summary>
    ///     Proves that a long paragraph is wrapped into several lines that all stay between the margins and keep every
    ///     word, with an explicit line break honored.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextWrapping_LongParagraph_WrapsInsideMargins()
    {
        // Arrange
        var text = Words(160, "start");
        var markdown = text + "  \nafter the break";

        // Act
        using var pdf = Compile(markdown);

        // Assert
        var content = ContentLines(pdf, 0);
        Assert.True(content.Count > 5);
        Assert.All(content, l =>
        {
            Assert.True(l.Left >= Margin - Slack, $"left {l.Left}");
            Assert.True(l.Right <= LetterWidth - Margin + Slack, $"right {l.Right}");
        });
        Assert.Equal("after the break", content[^1].Text);
        Assert.Equal(text, string.Join(' ', content.Take(content.Count - 1).Select(l => l.Text)));
    }

    /// <summary>
    ///     Proves that a line may break after a hyphen inside a word, that no character is lost or added at such a
    ///     break, and that an explicit backslash break starts a new line.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TextWrapping_HyphenatedWords_BreakAfterHyphenWithoutLosingCharacters()
    {
        // Arrange: long hyphenated compounds separated by spaces, and a backslash line break after them
        const string compound = "alpha-bravo-charlie-delta-echo-foxtrot-golf-hotel-india-kilo-lima-mike-november";
        var paragraph = string.Join(' ', Enumerable.Repeat(compound, 8));
        var markdown = paragraph + "\\\nnext line";

        // Act
        using var pdf = Compile(markdown);

        // Assert: at least one line ends with a hyphen, every line is inside the margins, and joining the lines (without a
        // space after a hyphen at the end of a line, with a space elsewhere) gives the paragraph back
        var content = ContentLines(pdf, 0);
        Assert.Contains(content, line => line.Text.EndsWith('-'));
        Assert.All(content, line =>
        {
            Assert.True(line.Left >= Margin - Slack, $"left {line.Left}");
            Assert.True(line.Right <= LetterWidth - Margin + Slack, $"right {line.Right}");
        });
        var broken = content.Take(content.Count - 1).ToList();
        var rebuilt = string.Concat(broken.Select((line, index) => line.Text + (index < broken.Count - 1 && !line.Text.EndsWith('-') ? " " : string.Empty)));
        Assert.Equal(paragraph, rebuilt);
        Assert.Equal("next line", content[^1].Text);
    }

    /// <summary>
    ///     Proves that numbered headings print their section numbers by outline position.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeadingNumbers_NumberedHeadings_PrefixSectionNumbers()
    {
        // Arrange
        const string markdown = "# Intro\n\n## Scope\n\n## Goals\n\n# Method\n\n### Deep\n";

        // Act
        using var numbered = Compile(markdown, new CompileOptions { NumberHeadings = true });
        using var plain = Compile(markdown);

        // Assert: numbers by place in the outline, and none by default
        Assert.Equal(["1 Intro", "1.1 Scope", "1.2 Goals", "2 Method", "2.1 Deep"], numbered.Elements.Where(IsHeadingElement).Select(e => e.Text));
        Assert.Equal(["Intro", "Scope", "Goals", "Method", "Deep"], plain.Elements.Where(IsHeadingElement).Select(e => e.Text));
    }

    /// <summary>
    ///     Proves that justified paragraphs fill the text width on every line but the last, while the same text is ragged
    ///     when not justified, and that the words are unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Justification_JustifiedText_FillsLines()
    {
        // Arrange
        var text = Words(120, "begin");

        // Act
        using var justified = Compile(text, new CompileOptions { Justify = true });
        using var ragged = Compile(text);

        // Assert: all but the last line end at the right margin; the last is shorter; the words are the same
        var jLines = ContentLines(justified, 0);
        Assert.True(jLines.Count > 4);
        Assert.All(jLines.Take(jLines.Count - 1), l => Assert.Equal(LetterWidth - Margin, l.Right, 1.5));
        Assert.True(jLines[^1].Right < LetterWidth - Margin - 20);
        Assert.Equal(text, string.Join(' ', jLines.Select(l => l.Text)));
        var rLines = ContentLines(ragged, 0);
        Assert.Contains(rLines.Take(rLines.Count - 1), l => l.Right < LetterWidth - Margin - 3);
    }

    /// <summary>
    ///     Proves that a word and a line of code that are longer than the text width are wrapped inside the margins
    ///     without losing any character.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_LongContent_LongWordAndCodeLine_StayInsideMargins()
    {
        // Arrange: one long unbreakable word and one long code line
        var word = string.Concat(Enumerable.Repeat("abcdefghij", 30));
        var code = "x = " + string.Concat(Enumerable.Repeat("0123456789", 25));
        var markdown = $"{word}\n\n```\n{code}\n```\n";

        // Act
        using var pdf = Compile(markdown);

        // Assert: every line is inside the margins and no character is lost
        var content = ContentLines(pdf, 0);
        Assert.All(content, l =>
        {
            Assert.True(l.Left >= Margin - Slack, $"left {l.Left}");
            Assert.True(l.Right <= LetterWidth - Margin + Slack, $"right {l.Right}");
        });
        // Code wraps after a space where it can, and the space at the end of a row is not extracted
        Assert.Equal((word + code).Replace(" ", string.Empty, StringComparison.Ordinal), string.Concat(content.Select(l => l.Text)).Replace(" ", string.Empty, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a long document continues over many pages in order without loss, never leaves a heading as the
    ///     last line of a page, and never splits a paragraph so that one line stays alone on a page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Pagination_LongDocument_KeepsHeadingsWithTextAndAvoidsWidowsAndOrphans()
    {
        // Arrange: sections of paragraphs of varying length, each paragraph starting with a unique marker word
        var markdown = new System.Text.StringBuilder();
        var counter = 0;
        for (var section = 1; section <= 14; section++)
        {
            markdown.Append(CultureInfo.InvariantCulture, $"## Section{section}\n\n");
            for (var paragraph = 0; paragraph < 3; paragraph++)
            {
                markdown.Append(CultureInfo.InvariantCulture, $"{Words(25 + ((counter * 37) % 70), $"Para{counter:D3}")}\n\n");
                counter++;
            }
        }

        // Act
        using var pdf = Compile(markdown.ToString(), null, out var result);

        // Assert: several pages; collect the content lines of each page in reading order
        Assert.True(pdf.PageCount >= 4);
        var pages = Enumerable.Range(0, pdf.PageCount).Select(i => ContentLines(pdf, i)).ToList();
        static bool IsHeading(ReadLine line) => line.FontName.Contains("Bold", StringComparison.Ordinal);

        // No page ends with a heading
        Assert.All(pages, lines => Assert.False(IsHeading(lines[^1]), $"page ends with heading '{lines[^1].Text}'"));

        // Walk the lines in reading order and count the lines of each paragraph on each page
        var perParagraph = new Dictionary<string, Dictionary<int, int>>();
        string? current = null;
        for (var page = 0; page < pages.Count; page++)
        {
            foreach (var line in pages[page])
            {
                if (IsHeading(line))
                {
                    current = null;
                    continue;
                }

                var match = Regex.Match(line.Text, @"^Para\d{3}", RegexOptions.None, TimeSpan.FromSeconds(5));
                if (match.Success)
                {
                    current = match.Value;
                    perParagraph[current] = [];
                }

                Assert.NotNull(current);
                perParagraph[current].TryGetValue(page, out var count);
                perParagraph[current][page] = count + 1;
            }
        }

        // Nothing was lost, some paragraph really was split over pages, and no part of a split paragraph is a single line
        Assert.Equal(counter, perParagraph.Count);
        var split = perParagraph.Values.Where(pagesOfParagraph => pagesOfParagraph.Count > 1).ToList();
        Assert.NotEmpty(split);
        Assert.All(split, pagesOfParagraph => Assert.All(pagesOfParagraph.Values, lines => Assert.True(lines >= 2)));
        Assert.Equal(pdf.PageCount, result.PageCount);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that every page shows the document title as running header and "Page N of M" as footer, inside the
    ///     margins, as page decoration that is not part of the structure.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_HeaderFooter_EveryPage_ShowsTitleAndPageNumbers()
    {
        // Arrange: enough text for three pages, and an explicit title
        var markdown = string.Join("\n\n", Enumerable.Range(0, 40).Select(i => Words(60, $"Para{i}")));

        // Act
        using var pdf = Compile(markdown, new CompileOptions { Title = "Quarterly Report" });

        // Assert: header and footer on every page, in the margins; and not in the structure
        Assert.True(pdf.PageCount >= 3);
        for (var page = 0; page < pdf.PageCount; page++)
        {
            var lines = pdf.Lines(page);
            var header = lines.First(l => l.Text == "Quarterly Report");
            var footer = lines.First(l => l.Text == $"Page {page + 1} of {pdf.PageCount}");
            Assert.True(header.Bottom < Margin);
            Assert.True(footer.Top > LetterHeight - Margin);
        }

        var structureText = string.Concat(pdf.Elements.Where(e => e.Depth == 1).Select(e => e.Text));
        Assert.DoesNotContain("Quarterly Report", structureText, StringComparison.Ordinal);
        Assert.DoesNotContain("Page 1 of", structureText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that characters that no bundled font has are printed as question marks and reported once per
    ///     distinct character as PM0035 warnings.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_UnencodableCharacters_Text_ReplacedByQuestionMarkAndReported()
    {
        // Arrange: a private-use character without a glyph used twice, and a second one used once
        const string markdown = "Done \uE000 and again \uE000 plus \uE001 end.";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: question marks in the text, one warning per distinct character, and no empty glyph for the checker
        Assert.Contains("Done ? and again ? plus ? end.", pdf.FoldedAllText, StringComparison.Ordinal);
        var warnings = result.Diagnostics.Where(d => d.Code == "PM0035").ToList();
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, w => Assert.Equal(DiagnosticSeverity.Warning, w.Severity));
        Assert.Contains(warnings, w => w.Message.Contains("E000", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(warnings, w => w.Message.Contains("E001", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a paragraph that mixes Latin text with the symbols of generated reports (check mark, cross, warning
    ///     sign, arrow, and an emoji) is rendered with the faces that have the symbols, without PM0035 (or any diagnostic
    ///     about the characters), with the symbols in the text of the PDF file, and embeds the expected faces once each.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Fonts_MixedSymbolsParagraph_RendersWithoutPM0035AndEmbedsExpectedFaces()
    {
        // Arrange: the symbols of issue 27, an arrow, and a monochrome emoji, twice, so that each face is used repeatedly
        const string markdown = "Passed \u2713, failed \u274C, careful \u26A0, next \u2192, party \U0001F389. Again \u2713 \u274C \u26A0 \u2192 \U0001F389.";

        // Act
        using var pdf = Compile(markdown, null, out var result);

        // Assert: nothing is replaced or reported, and the symbols are in the text of the PDF file
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "PM0035" or "PM0008");
        Assert.True(result.Success);
        Assert.Contains("Passed \u2713, failed \u274C, careful \u26A0, next \u2192, party \U0001F389.", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.DoesNotContain("?", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the text face and each fallback face that the symbols need are embedded once (one subset per face)
        var names = pdf.Letters(0).Where(l => !string.IsNullOrWhiteSpace(l.Text)).Select(l => l.FontName[7..]).Distinct().Order().ToList();
        Assert.Contains("LiberationSans", names);
        Assert.Contains(names, name => name.StartsWith("NotoEmoji", StringComparison.Ordinal));
        Assert.Contains(names, name => name.StartsWith("NotoSansSymbols2", StringComparison.Ordinal));
        Assert.Contains(names, name => name.StartsWith("NotoSansMath", StringComparison.Ordinal));
        var embedded = EmbeddedFontReadback.ByFont(pdf);
        Assert.Equal(names, embedded.Keys.Select(name => name[7..]).Order().ToList());
        Assert.Equal(names.Count, Regex.Matches(pdf.Raw, "/FontFile2", RegexOptions.None, TimeSpan.FromSeconds(5)).Count);
        Assert.All(embedded.Values, font => Assert.Equal(font.Drawn.Order(), font.Embedded.Order()));
    }

    /// <summary>
    ///     Proves that a document with symbols from the fallback faces is a valid PDF/A-3 file at every level (the PDF/A
    ///     checker of the PDF library finds nothing, so the fallback fonts are embedded and have text mappings), and that
    ///     the accessibility checker finds nothing.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Fonts_FallbackFaces_PdfAAndAccessibilityPass(PdfALevel level)
    {
        // Arrange: symbols from the math, symbols 2, and emoji faces in body text, a heading, a list, and a table
        const string markdown = "# Status \u2713\n\nPassed \u2713, failed \u274C, careful \u26A0, party \U0001F389, and \u221E.\n\n- \u2705 item\n\n| A | B |\n| - | - |\n| \u2713 | \u274C |\n";
        var options = new CompileOptions { PdfA = level, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero) };

        // Act
        using var pdf = Compile(markdown, options, out var result);

        // Assert: no finding of any kind, the symbols are text, and the checker is satisfied
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("\u2713", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("\U0001F389", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Makes one word of the paragraph of the justification test: every fifth word has a check mark glued to it, every
    ///     seventh other word is a warning sign, and the rest are plain.
    /// </summary>
    /// <param name="index">The position of the word.</param>
    /// <returns>The word.</returns>
    private static string WordOf(int index)
    {
        if (index % 5 == 0)
        {
            return $"word{index}\u2713";
        }

        return index % 7 == 0 ? "\u26A0" : $"alpha{index}";
    }

    /// <summary>
    ///     Proves that justified text with kerning and symbols from other faces fills each full line to the right margin:
    ///     the stretches of the faces are measured and drawn alike, so the extra space of justification lands on the
    ///     spaces and the lines end where the layout put them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Fonts_JustifiedKernedParagraphWithSymbols_FillsTheLines()
    {
        // Arrange: a paragraph of words (some with symbols glued to them) long enough for several lines
        var words = string.Join(' ', Enumerable.Range(0, 40).Select(WordOf));
        var theme = new ThemeSource("kerned", "printmark-theme: 1\ntypography:\n  kerning: true\n");
        var options = new CompileOptions { Justify = true, Themes = [theme] };

        // Act
        using var pdf = Compile(words + "\n", options, out var result);
        var lines = ContentLines(pdf, 0);

        // Assert: nothing reported, no line runs past the right margin, and at least three full lines end at it (a line
        // may be read as several pieces where the face changes, so the count is of the pieces that reach the margin)
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.All(lines, line => Assert.True(line.Right <= LetterWidth - Margin + Slack, line.Text));
        Assert.True(lines.Count(line => line.Right >= LetterWidth - Margin - 2) >= 3);
        Assert.Contains("\u2713", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("\u26A0", pdf.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a paragraph that starts with a combining mark that no font has shows a question mark in its place and
    ///     reports PM0035 once, instead of dropping the mark silently.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Fonts_StandaloneUncoveredCombiningMark_IsQuestionMarkAndPM0035()
    {
        // Act: the mark is at the start of a paragraph, and again after a space
        using var pdf = Compile("\u1AB0 start and \u1AB0 again\n", null, out var result);

        // Assert
        Assert.Contains("? start and ? again", pdf.FoldedAllText, StringComparison.Ordinal);
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "PM0035");
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("U+1AB0", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves through the public API that installed fonts are off by default: a CJK character is replaced by a question
    ///     mark and reported as PM0035 (a warning) with the suggestion of the option, a character of no script of installed
    ///     fonts without it, and the result stays successful.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SystemFonts_Default_ScriptCharacterIsPM0035WithSuggestion()
    {
        // Act: the options are the defaults
        using var pdf = Compile("Text \u4E2D and \uE000 end.\n", new CompileOptions(), out var result);

        // Assert
        Assert.False(new CompileOptions().UseSystemFonts);
        Assert.Contains("Text ? and ? end.", pdf.FoldedAllText, StringComparison.Ordinal);
        var warnings = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingGlyph).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, w => Assert.Equal(DiagnosticSeverity.Warning, w.Severity));
        Assert.Contains("--system-fonts", warnings.Single(w => w.Message.Contains("U+4E2D", StringComparison.Ordinal)).Message, StringComparison.Ordinal);
        Assert.DoesNotContain("--system-fonts", warnings.Single(w => w.Message.Contains("U+E000", StringComparison.Ordinal)).Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves through the public API, whatever fonts the machine has, what the option guarantees: text that the bundled
    ///     fonts cover is the same file with and without it, an installed font that draws a CJK character is reported once
    ///     as information (and never fails the result), a machine without such a font keeps PM0035 without the suggestion,
    ///     and a PDF/A-3 file that uses an installed font has no PDF/A and no accessibility finding.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_SystemFonts_On_BundledTextUnchangedAndInstalledFontReportedOrStillMissing()
    {
        // Arrange
        var date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var off = new CompileOptions { CreationDate = date };
        var on = new CompileOptions { CreationDate = date, UseSystemFonts = true };
        var offPdfA = new CompileOptions { CreationDate = date, PdfA = PdfALevel.A3u };
        var onPdfA = new CompileOptions { CreationDate = date, PdfA = PdfALevel.A3u, UseSystemFonts = true };
        const string bundled = "# Status \u2713\n\nPassed \u2713, **failed \u274C**, `code \u2192`, and \u221E.\n";
        const string cjk = "# Status\n\nText \u4E2D end.\n";

        // Act
        var bundledOff = new PrintMarkCompiler(off).Compile([new MarkdownSource("doc.md", bundled)], out _);
        var bundledOn = new PrintMarkCompiler(on).Compile([new MarkdownSource("doc.md", bundled)], out var bundledResult);
        using var cjkOn = Compile(cjk, on, out var cjkResult);
        using var cjkPdfA = Compile(cjk, onPdfA, out var pdfAResult);
        _ = new PrintMarkCompiler(offPdfA).Compile([new MarkdownSource("doc.md", cjk)], out var pdfAOffResult);

        // Assert: the bundled text is the same bytes and reports no installed font
        Assert.Equal(bundledOff, bundledOn);
        Assert.DoesNotContain(bundledResult.Diagnostics, d => d.Code == DiagnosticCodes.SystemFontUsed);

        // Assert: the CJK character is drawn with an installed font (one information note) or is still missing (no suggestion)
        Assert.True(cjkResult.Success);
        var notes = cjkResult.Diagnostics.Where(d => d.Code == DiagnosticCodes.SystemFontUsed).ToList();
        var missing = cjkResult.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingGlyph).ToList();
        if (notes.Count > 0)
        {
            Assert.Empty(missing);
            Assert.All(notes, n => Assert.Equal(DiagnosticSeverity.Info, n.Severity));
            Assert.Contains("\u4E2D", cjkOn.FoldedAllText, StringComparison.Ordinal);
        }
        else
        {
            Assert.Single(missing);
            Assert.DoesNotContain("--system-fonts", missing[0].Message, StringComparison.Ordinal);
        }

        // Assert: PDF/A and the accessibility checker find nothing either way, as without the option
        Assert.DoesNotContain(pdfAResult.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.DoesNotContain(pdfAOffResult.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        Assert.Empty(cjkPdfA.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the same input gives byte-identical output twice, also for text that needs the fallback faces.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Fonts_SameInputTwice_IsByteIdentical()
    {
        // Arrange: Latin text, bold and code, and symbols from four fallback faces
        const string markdown = "# Status \u2713\n\nPassed \u2713, **failed \u274C**, `code \u2192`, careful \u26A0, party \U0001F389, and \u221E.\n";
        var options = new CompileOptions { Title = "Status", CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero) };

        // Act
        var first = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", markdown)], out _);
        var second = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", markdown)], out _);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that the structure of a document with every kind of block is tagged, that page decoration is not part
    ///     of it, that the title and language are recorded, that skipped heading levels are repaired in the tags, and
    ///     that the accessibility checker finds nothing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker()
    {
        // Arrange: a document that starts below level one, skips a level, and uses every block kind
        const string markdown = "## Starts at two\n\nA paragraph with a [link](https://example.com/).\n\n#### Skips levels\n\n* item\n\n> quote\n\n```\ncode\n```\n\n---\n\nEnd.\n";

        // Act
        using var pdf = Compile(markdown, new CompileOptions { Title = "Accessible", Language = "de-DE" }, out var result);

        // Assert: nothing for the checker to find, no warning from the library's own check, and the document facts
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "PM0011");
        Assert.Equal("Accessible", pdf.Document.Info.Title);
        Assert.Equal("de-DE", pdf.Document.Language);
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        var elements = pdf.Elements;
        Assert.Equal("Document", elements[0].Type);
        var types = elements.Select(e => e.Type).ToList();
        foreach (var expected in new[] { "H1", "H2", "P", "Link", "L", "LI", "Lbl", "LBody", "BlockQuote", "Code" })
        {
            Assert.Contains(expected, types);
        }

        // Assert: the skipped levels are repaired in the tags (the first heading is H1, the next one level deeper)
        Assert.Equal(["H1", "H2"], elements.Where(IsHeadingElement).Select(e => e.Type));

        // Assert: page decoration is not part of the structure
        Assert.DoesNotContain("Page 1 of 1", elements[0].Text, StringComparison.Ordinal);
        Assert.Contains(pdf.Lines(0), l => l.Text == "Page 1 of 1");
    }

    /// <summary>
    ///     Proves that compiling the same input twice gives byte-identical files, that the file holds no date unless one
    ///     is given, and that a given date is the only thing that changes the bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Deterministic_SameInputTwice_GivesIdenticalBytes()
    {
        // Arrange: a document with every kind of content, and options with all metadata but no date
        var markdown = "# Title\n\nText with [a link](https://example.com/) and `code`.\n\n* item\n\n> quote\n\n```\ncode\n```\n\n" + Words(300, "Long");
        var options = new CompileOptions { Author = "A. Author", Subject = "Subject", Keywords = ["one", "two"], Justify = true };
        var dated = new CompileOptions
        {
            Author = "A. Author",
            Subject = "Subject",
            Keywords = ["one", "two"],
            Justify = true,
            CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)
        };
        MarkdownSource[] sources = [new("doc.md", markdown)];

        // Act: compile twice with separate compilers, and twice with a date
        var first = new PrintMarkCompiler(options).Compile(sources, out _);
        var second = new PrintMarkCompiler(options).Compile(sources, out _);
        var withDate = new PrintMarkCompiler(dated).Compile(sources, out _);
        var withDateAgain = new PrintMarkCompiler(dated).Compile(sources, out _);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(withDate, withDateAgain);
        Assert.NotEqual(first, withDate);
        var raw = System.Text.Encoding.Latin1.GetString(first);
        Assert.DoesNotContain("/CreationDate", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("/ModDate", raw, StringComparison.Ordinal);
        Assert.Contains("/CreationDate", System.Text.Encoding.Latin1.GetString(withDate), StringComparison.Ordinal);

        // Assert: the uncompressed form is also identical run to run, and decodes to the same text as the compressed
        // form, which is what equivalence across runtimes means
        var plainOptions = new CompileOptions { Author = "A. Author", Subject = "Subject", Keywords = ["one", "two"], Justify = true, CompressStreams = false };
        var plain = new PrintMarkCompiler(plainOptions).Compile(sources, out _);
        Assert.Equal(plain, new PrintMarkCompiler(plainOptions).Compile(sources, out _));
        using var compressedReadback = PdfReadback.Open(first);
        using var plainReadback = PdfReadback.Open(plain);
        Assert.Equal(compressedReadback.AllText, plainReadback.AllText);
        Assert.Equal(compressedReadback.PageCount, plainReadback.PageCount);
    }

    /// <summary>
    ///     Proves that the metadata options are written to the information dictionary, the XMP metadata, and the
    ///     language entry of the file, and that the title falls back to the first heading.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Metadata_Options_AreWrittenToInfoAndXmp()
    {
        // Arrange: metadata with characters that need escaping in XML
        var options = new CompileOptions
        {
            Title = "Guide <1> & more",
            Author = "Jane \"JD\" Doe",
            Subject = "Subject & scope",
            Keywords = ["alpha", "beta"],
            Language = "fr-FR",
            CreationDate = new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero)
        };

        // Act
        using var pdf = Compile("# Heading\n\nText", options);
        using var untitled = Compile("# First Heading\n\nText");
        using var byName = Compile("Text only");

        // Assert: info dictionary, XMP, language, and the date
        var info = pdf.Document.Info;
        Assert.Equal("Guide <1> & more", info.Title);
        Assert.Equal("Jane \"JD\" Doe", info.Author);
        Assert.Equal("Subject & scope", info.Subject);
        Assert.Equal("alpha, beta", info.Keywords);
        Assert.StartsWith("DemaConsulting.PrintMark", info.Producer, StringComparison.Ordinal);
        Assert.Equal(new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero), info.CreationDate);
        Assert.Equal("fr-FR", pdf.Document.Language);
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.True(xmp.IsWellFormed);
        Assert.Equal("Guide <1> & more", xmp.Title);
        Assert.Equal(["Jane \"JD\" Doe"], xmp.Creators);
        Assert.Equal("Subject & scope", xmp.Description);
        Assert.Equal("alpha, beta", xmp.Keywords);
        Assert.Equal(["fr-FR"], xmp.Languages);
        Assert.Equal(1, xmp.PdfUaPart);

        // Assert: without a title option the title is the first level-1 heading, or else the name of the source
        Assert.Equal("First Heading", untitled.Document.Info.Title);
        Assert.Equal("doc", byName.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that a <c>pdf-title</c> template in the front matter becomes the title of the information dictionary and
    ///     of the XMP metadata alike, that the page furniture and the outline keep the plain title, that the file is valid
    ///     PDF/A-3 and PDF/UA, and that a title option wins.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Metadata_PdfTitle_FrontMatterTemplateSetsInfoAndXmpTitle()
    {
        // Arrange
        const string Markdown = "---\ntitle: Product Requirements\ndocnumber: TBD-1.0\npdf-title: \"{docnumber} {title}{? - {subtitle}}\"\ndate: 2026-11-30\n---\n\n# Product Requirements\n\nText\n";
        var options = new CompileOptions { PdfA = PdfALevel.A3u, CompressStreams = false };

        // Act
        using var pdf = Compile(Markdown, options, out var result);
        using var overridden = Compile(Markdown, new CompileOptions { Title = "Option", CompressStreams = false });

        // Assert
        Assert.True(result.Success);
        Assert.Equal("TBD-1.0 Product Requirements", pdf.Document.Info.Title);
        Assert.Equal("TBD-1.0 Product Requirements", pdf.Document.GetXmpInfo()?.Title);
        Assert.Equal(["Product Requirements"], pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        Assert.Equal("Option", overridden.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that the <c>pdf-author</c>, <c>pdf-subject</c>, and <c>pdf-keywords</c> templates in the front matter become
    ///     the author, the subject, and the keywords of the information dictionary and of the XMP metadata alike (the author
    ///     does not need to be a signer), that the file is valid PDF/A-3 and PDF/UA, and that the options win.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Metadata_PdfAuthorSubjectKeywords_FrontMatterTemplatesSetInfoAndXmp()
    {
        // Arrange
        const string Markdown = "---\ntitle: Report\ncompany: Example Co\npdf-author: \"{company}\"\npdf-subject: \"{title} of {company}\"\npdf-keywords: \"report, {company}\"\ndate: 2026-11-30\n---\n\n# Report\n\nText\n";
        var options = new CompileOptions { PdfA = PdfALevel.A3u, CompressStreams = false };

        // Act
        using var pdf = Compile(Markdown, options, out var result);
        using var overridden = Compile(Markdown, new CompileOptions { Author = "Option", Subject = "Option subject", Keywords = ["option"], CompressStreams = false });

        // Assert
        Assert.True(result.Success);
        var xmp = pdf.Document.GetXmpInfo();
        Assert.Equal(("Example Co", "Report of Example Co", "report, Example Co"), (pdf.Document.Info.Author, pdf.Document.Info.Subject, pdf.Document.Info.Keywords));
        Assert.Equal(["Example Co"], xmp?.Creators);
        Assert.Equal(("Report of Example Co", "report, Example Co"), (xmp?.Description, xmp?.Keywords));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Equal(1, xmp?.PdfUaPart);
        Assert.Equal(("Option", "Option subject", "option"), (overridden.Document.Info.Author, overridden.Document.Info.Subject, overridden.Document.Info.Keywords));
    }

    /// <summary>
    ///     Proves that a file made with the default options names the library and the release that made it, in the
    ///     information dictionary and in the XMP metadata alike, without the build metadata of the version.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Metadata_Producer_NamesTheLibraryVersionWithoutBuildMetadata()
    {
        // Arrange: the release version that the library assembly was built with, without its commit suffix
        var informational = typeof(PrintMarkCompiler).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>()
            .Single()
            .InformationalVersion;
        var release = informational.Split('+')[0];

        // Act: default options, so that nothing pins the producer
        using var pdf = Compile("# Heading\n\nText");

        // Assert: the name, a space, and the release, with no commit suffix, the same in both places
        var xmp = pdf.Document.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.Equal($"DemaConsulting.PrintMark {release}", pdf.Document.Info.Producer);
        Assert.DoesNotContain("+", pdf.Document.Info.Producer, StringComparison.Ordinal);
        Assert.Equal(pdf.Document.Info.Producer, xmp.Producer);
        Assert.Equal(pdf.Document.Info.Producer, xmp.CreatorTool);
    }

    /// <summary>
    ///     Proves that empty input still gives a valid single blank page, reported as a note.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_EmptyInput_BlankSource_GivesOneBlankPageAndNote()
    {
        // Act
        using var pdf = Compile("   \n\n", null, out var result);

        // Assert
        Assert.Equal(1, pdf.PageCount);
        Assert.True(result.Success);
        var note = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Equal("PM0009", note.Code);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that misuse of the compiler is rejected with argument exceptions and that nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InvalidArguments_NullEmptyDuplicateAndBadOptions_ThrowArgumentExceptions()
    {
        // Arrange
        var compiler = new PrintMarkCompiler();
        MarkdownSource[] valid = [new("a.md", "text")];
        using var stream = new MemoryStream();

        // Act / Assert: sources
        Assert.Throws<ArgumentNullException>(() => compiler.Compile((IReadOnlyList<MarkdownSource>)null!, stream));
        Assert.Throws<ArgumentException>(() => compiler.Compile([], stream));
        Assert.Throws<ArgumentException>(() => compiler.Compile([null!], stream));
        Assert.Throws<ArgumentException>(() => compiler.Compile([new("a.md", "1"), new("a.md", "2")], stream));

        // Act / Assert: outputs
        Assert.Throws<ArgumentNullException>(() => compiler.Compile(valid, (Stream)null!));
        using var scope = Scope.Trusted();
        Assert.Throws<ArgumentNullException>(() => compiler.Compile(valid, null!, "out.pdf"));
        Assert.Throws<ArgumentNullException>(() => compiler.Compile(valid, scope, null!));
        Assert.Throws<ArgumentException>(() => compiler.Compile(valid, scope, string.Empty));
        using var readOnly = new MemoryStream([1, 2, 3], false);
        Assert.Throws<ArgumentException>(() => compiler.Compile(valid, readOnly));

        // Act / Assert: options
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Title = "  " }));
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Language = "not a tag" }));
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { Keywords = [null!] }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PrintMarkCompiler(new CompileOptions { PageSize = (PageSize)99 }));

        // Assert: a failed call wrote nothing
        Assert.Equal(0, stream.Length);
    }

    /// <summary>
    ///     Proves the table of issue 69 end to end: a table whose separator row has equal dashes is laid out by its content, so
    ///     the numeric columns are narrow and the title column keeps the free width, a long identifier that costs the title
    ///     column lines breaks after its hyphens (the fewest lines win) while the short ones stay whole, no warning is
    ///     reported, the output is identical on a second run, and the file passes the PDF/A and accessibility checks.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Tables_EqualDashSeparator_UsesContentWidths()
    {
        // Arrange: the two tables of the issue, with equal dashes
        const string markdown = "| Review ID | Title | Files | Fingerprint |\n| --- | --- | ---: | --- |\n| Example-App-Host-Conversation-Lifecycle-Restore | Review that Example Host Conversation Lifecycle Restore Implementation is Correct | 14 | `0488559c1234abcd` |\n| Example-App-Host-ChangesPublish-Screen | Review that Example Host ChangesPublish Screen Implementation is Correct | 19 | `0ed76fa3abcdef12` |\n\n"
            + "| Test | Requirement | Passed | Failed |\n| --- | --- | ---: | ---: |\n| ApiMark_NuGetPackageContainsDocs | Example-Lib-ApiMark | 3 | 0 |\n| GlyphTable_Covers_SymbolRangeAndEmptyTable_FollowGlyphLookup | Example-GlyphTable-Coverage | 6 | 0 |\n";
        var options = new CompileOptions { PdfA = PdfALevel.A3u, CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero) };

        // Act
        using var pdf = Compile(markdown, options, out var result);
        var first = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _);
        var second = new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _);
        var lines = ContentLines(pdf, 0);
        var texts = lines.Select(line => line.Text).ToList();

        // Assert: nothing to report (no PM0027), a valid file, and the same bytes again
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal(first, second);

        // Assert: the second table's identifiers are on one line each (a line of the readback is a whole table row); the long review
        // ID of the first table costs the title column lines, so it breaks, but only after its hyphens and in order
        Assert.Contains(texts, text => text.StartsWith("ApiMark_NuGetPackageContainsDocs ", StringComparison.Ordinal));
        var pieces = texts.Where(text => text is "Example-App-Host-" or "Conversation-Lifecycle-" or "Restore").ToList();
        Assert.Equal("Example-App-Host-Conversation-Lifecycle-Restore", string.Concat(pieces));

        // Assert: the numeric columns of the second table are narrow: "Failed" starts less than 15 % of the text width after "Passed"
        var letters = pdf.Letters(0);
        var joined = string.Concat(letters.Select(letter => letter.Text));
        var passedAt = letters[joined.IndexOf("Passed", StringComparison.Ordinal)].Bounds.Left;
        var failedAt = letters[joined.IndexOf("Failed", StringComparison.Ordinal)].Bounds.Left;
        Assert.True(failedAt - passedAt < 0.15 * (LetterWidth - (2 * Margin)), $"Passed at {passedAt}, Failed at {failedAt}");
    }
}
