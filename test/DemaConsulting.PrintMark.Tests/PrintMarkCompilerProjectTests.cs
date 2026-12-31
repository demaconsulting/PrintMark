using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Compiler unit that concern projects and the document-level options: compiling a loaded
///     project, how the options and the metadata of a project combine, strict mode, PDF/A, attachments, link and image
///     resolution, the generated signatory and revision parts, and loading a project through the public
///     <see cref="PrintMarkProject"/> and <see cref="ProjectOverrides"/> types.
/// </summary>
public class PrintMarkCompilerProjectTests
{
    private static readonly string FixtureRoot = Path.Join(AppContext.BaseDirectory, "Fixtures");

    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Writes a text file below a scratch folder.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path relative to the folder.</param>
    /// <param name="text">The content.</param>
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Loads a project below a scratch folder through a trusted scope.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="project">The path of the project file.</param>
    /// <param name="overrides">The command-line overrides, or <see langword="null"/>.</param>
    /// <returns>The loaded project.</returns>
    private static PrintMarkProject Load(ScratchDirectory scratch, string project, ProjectOverrides? overrides = null)
    {
        using var scope = Scope.Trusted(scratch.Path);
        return PrintMarkProject.Load(scope, project, overrides);
    }

    /// <summary>
    ///     Writes a project with one Markdown file and compiles it without compressing the streams.
    /// </summary>
    /// <param name="yaml">The project file; <c>a.md</c> is written next to it with <paramref name="markdown"/>.</param>
    /// <param name="markdown">The text of <c>a.md</c>.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <param name="options">The compiler options, or <see langword="null"/> for uncompressed streams.</param>
    /// <returns>The opened PDF file.</returns>
    private static PdfReadback Build(string yaml, string markdown, out CompileResult result, CompileOptions? options = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", markdown);
        Write(scratch, "printmark.yaml", yaml);
        var project = Load(scratch, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(options ?? new CompileOptions { CompressStreams = false }).Compile(project, out result);
        return PdfReadback.Open(bytes);
    }

    /// <summary>
    ///     Proves that a project compiles to a PDF file whose information comes from the metadata, that the output is
    ///     reproducible, and that the heading numbers of the project are applied.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_UsesMetadataAndIsReproducible()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", """
            printmark: 1
            language: de-DE
            heading-numbers: {enabled: true}
            files: [a.md]
            metadata:
              title: The Title
              author: [{name: A. Writer}, B. Editor]
              description: The subject
              keywords: [one, two]
            """);
        Write(scratch, "a.md", "# Intro\n\nHello world.\n");
        var project = Load(scratch, "printmark.yaml");
        var compiler = new PrintMarkCompiler(new CompileOptions { CompressStreams = false });

        // Act
        var first = compiler.Compile(project, out var result);
        var second = compiler.Compile(project, out _);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(first, second);
        using var document = PdfDocument.Open(first);
        Assert.Equal("The Title", document.Info.Title);
        Assert.Equal("A. Writer, B. Editor", document.Info.Author);
        Assert.Equal("The subject", document.Info.Subject);
        Assert.Equal("one, two", document.Info.Keywords);
        Assert.Equal("de-DE", document.Language);
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken).Text;
        Assert.Contains("1 Intro", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that compiling a project with errors throws, that the load diagnostics join the compile diagnostics, and
    ///     that a null project is rejected.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_ProjectWithErrorsOrWarnings_ThrowsOrCarriesDiagnostics()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "bad.yaml", "printmark: 1\nfiles: [missing.md]\n");
        Write(scratch, "warn.yaml", "printmark: 1\nfiles: [a.md]\noutputs: x\n");
        Write(scratch, "a.md", "x\n");
        var compiler = new PrintMarkCompiler();

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => compiler.Compile(Load(scratch, "bad.yaml"), out _));
        compiler.Compile(Load(scratch, "warn.yaml"), out var result);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Throws<ArgumentNullException>(() => compiler.Compile((PrintMarkProject)null!, out _));
    }

    /// <summary>
    ///     Proves that a project compiles through the scope to the resolved output path, that a missing path is reported,
    ///     and that the stream overload writes the same file and leaves the stream open.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_ToScopeAndStream_WritesTheFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\noutput: \"build/{title}.pdf\"\nfiles: [a.md]\nmetadata: {title: Out}\n");
        Write(scratch, "p/a.md", "Hello\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "p/printmark.yaml", null, TestContext.Current.CancellationToken);
        var compiler = new PrintMarkCompiler();
        using var stream = new MemoryStream();
        using var readOnly = new MemoryStream([], false);

        // Act
        var result = compiler.Compile(project, scope);
        var streamResult = compiler.Compile(project, stream);

        // Assert
        Assert.True(result.Success);
        var written = File.ReadAllBytes(Path.Join(scratch.Path, "p", "build", "Out.pdf"));
        Assert.Equal(written, stream.ToArray());
        Assert.Equal(result.PageCount, streamResult.PageCount);
        Assert.True(stream.CanWrite);
        Assert.Throws<ArgumentException>(() => compiler.Compile(project, readOnly));
        var withoutOutput = PrintMarkProject.LoadFiles(scope, ["p/a.md"], null, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() => compiler.Compile(withoutOutput, scope));
        Assert.Throws<ArgumentNullException>(() => compiler.Compile(project, (Scope)null!));
    }

    /// <summary>
    ///     End to end: a Pandoc definition of the documentation loads and compiles to a PDF file with its metadata.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PandocDefinition_BuildsPdfWithMetadata()
    {
        // Arrange: the fixture folder has the repository's docs layout
        using var scope = Scope.Trusted(FixtureRoot);

        // Act
        var project = PrintMarkProject.Load(scope, "docs/user_guide/definition.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: the template, toc, filters, and embed-resources keys are reported, but nothing is an error
        Assert.False(project.HasErrors);
        Assert.True(result.Success);
        Assert.Equal(["docs/user_guide/title.txt", "docs/user_guide/introduction.md"], project.InputFiles);
        using var document = PdfDocument.Open(bytes);
        Assert.Equal("PrintMark User Guide", document.Info.Title);
        Assert.Equal("DEMA Consulting", document.Info.Author);
        Assert.Equal("Print-ready PDF publishing from Markdown", document.Info.Subject);
        Assert.Equal("en-US", document.Language);
        Assert.StartsWith("PrintMark, .NET, Library", document.Info.Keywords, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the metadata of a project fills what the options leave unset and that a value in the options wins.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Options_WinOverProjectMetadata()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\nlanguage: fr-FR\nmetadata: {title: From Project, author: Project Author, subject: Project Subject, keywords: [p1, p2]}\n";

        // Act
        using var fromProject = Build(Yaml, "# Heading\n", out _);
        using var fromOptions = Build(
            Yaml,
            "# Heading\n",
            out _,
            new CompileOptions { Title = "From Options", Author = "Option Author", Language = "en-GB", Keywords = ["o1"], CompressStreams = false });

        // Assert
        Assert.Equal(("From Project", "Project Author", "Project Subject", "p1, p2", "fr-FR"), (fromProject.Document.Info.Title, fromProject.Document.Info.Author, fromProject.Document.Info.Subject, fromProject.Document.Info.Keywords, fromProject.Document.Language));
        Assert.Equal(("From Options", "Option Author", "Project Subject", "o1", "en-GB"), (fromOptions.Document.Info.Title, fromOptions.Document.Info.Author, fromOptions.Document.Info.Subject, fromOptions.Document.Info.Keywords, fromOptions.Document.Language));
    }

    /// <summary>
    ///     Proves that the revision history part prints its title and a table of the revisions of the metadata, and
    ///     that the signatories part prints its title and the signers of the metadata, both as part of the structure.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_RevisionsAndSignatoriesParts_PrintTheMetadata()
    {
        // Arrange
        const string Yaml = """
            printmark: 1
            metadata:
              title: Doc
              revisions:
                - {version: "1.0", date: 2026-01-02, description: First release., author: Ann}
                - {version: "1.1", date: 2026-02-03, description: Second release., author: Bob}
              approver:
                - {name: Carol Approver, role: Manager, company: Acme}
            parts:
              - {id: body, files: [a.md]}
              - {id: rev, kind: revisions}
              - {id: sign, kind: signatories}
            """;

        // Act
        using var pdf = Build(Yaml, "# Intro\n\nBody.\n", out var result);

        // Assert
        Assert.True(result.Success);
        var text = pdf.FoldedAllText;
        Assert.Contains("Revision History", text, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "First release.");
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "Second release.");
        Assert.True(text.IndexOf("First release.", StringComparison.Ordinal) < text.IndexOf("Second release.", StringComparison.Ordinal));
        Assert.Contains("Signatures", text, StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "Carol Approver");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves which metadata counts as a revision history for <c>show-empty: false</c>: a missing key and an empty list
    ///     have none, while one entry (a map or a plain text) and a single scalar value are one revision.
    /// </summary>
    /// <param name="metadata">The metadata as YAML.</param>
    /// <param name="expected">Whether the part has revisions to show.</param>
    [Theory]
    [InlineData("title: T", false)]
    [InlineData("revisions: []", false)]
    [InlineData("revisions: [{version: '1.0'}]", true)]
    [InlineData("revisions: [First release.]", true)]
    [InlineData("revisions: First release.", true)]
    [InlineData("revisions: [{version: '1.0'}, {version: '1.1'}]", true)]
    public void PrintMarkCompiler_GeneratedParts_HasRevisions_ZeroOneAndManyEntries(string metadata, bool expected)
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);
        var diagnostics = new List<Diagnostic>();
        var meta = DocumentMetadata.FromRoot(YamlReader.Read(metadata, "m.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);

        // Act
        var has = GeneratedParts.HasRevisions(theme, meta);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(expected, has);
    }

    /// <summary>
    ///     Proves that <c>show-empty: false</c> leaves a revisions part out when the document has no revisions (zero entries,
    ///     as a missing key and as an empty list): one page for the body, and nothing of the part in the text.
    /// </summary>
    /// <param name="metadata">The metadata of the document.</param>
    [Theory]
    [InlineData("{title: Doc}")]
    [InlineData("{title: Doc, revisions: []}")]
    public void PrintMarkCompiler_Revisions_ShowEmptyFalse_NoRevisions_OmitsThePart(string metadata)
    {
        // Arrange
        var yaml = $"printmark: 1\nmetadata: {metadata}\nparts:\n  - {{id: rev, kind: revisions, start: next, show-empty: false}}\n  - {{id: body, files: [a.md], start: next}}\n";

        // Act
        using var pdf = Build(yaml, "# Intro\n\nBody.\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(1, pdf.PageCount);
        Assert.Contains("Body.", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("No revisions recorded.", pdf.AllText, StringComparison.Ordinal);
        Assert.Equal(["Intro"], pdf.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that with exactly one revision the part stays although <c>show-empty</c> is <c>false</c>: its heading and a
    ///     one-row table on a page of its own, so the key leaves out only an empty part.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Revisions_ShowEmptyFalse_OneRevision_KeepsThePartAndItsTable()
    {
        // Arrange
        const string Yaml = "printmark: 1\nmetadata:\n  title: Doc\n  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\nparts:\n  - {id: rev, kind: revisions, start: next, show-empty: false}\n  - {id: body, files: [a.md], start: next}\n";

        // Act
        using var pdf = Build(Yaml, "# Intro\n\nBody.\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Revision History", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "First release.");
        Assert.Contains("Body.", pdf.Text(1), StringComparison.Ordinal);
        Assert.Equal(["Revision History", "Intro"], pdf.Document.Outline.Descendants().Select(item => item.Title));
    }

    /// <summary>
    ///     Proves that a revisions part with <c>show-empty: true</c>, or without the key, keeps today's page for a document
    ///     without revisions (the heading and the text for no revisions), and that both forms produce the same file, byte
    ///     for byte.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Revisions_ShowEmptyTrueOrAbsent_KeepsHeadingAndEmptyText()
    {
        // Arrange
        const string Yaml = "printmark: 1\nmetadata: {title: Doc}\nparts:\n  - {id: rev, kind: revisions, start: next KEY}\n  - {id: body, files: [a.md], start: next}\n";
        var options = new CompileOptions { CompressStreams = false, CreationDate = Date };

        // Act
        using var absent = Build(Yaml.Replace(" KEY", string.Empty, StringComparison.Ordinal), "# Intro\n\nBody.\n", out var absentResult, options);
        using var explicitTrue = Build(Yaml.Replace("KEY", ", show-empty: true", StringComparison.Ordinal), "# Intro\n\nBody.\n", out var trueResult, options);

        // Assert
        Assert.DoesNotContain(absentResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(trueResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(2, absent.PageCount);
        Assert.Contains("Revision History", absent.Text(0), StringComparison.Ordinal);
        Assert.Contains("No revisions recorded.", absent.Text(0), StringComparison.Ordinal);
        Assert.Equal(absent.Bytes, explicitTrue.Bytes);
    }

    /// <summary>
    ///     Proves that an omitted revisions part leaves nothing behind in a document of several parts with page numbering:
    ///     no entry in the generated contents and none in the outline (the destination of the part is gone with them), and
    ///     the page count that <c>{pages}</c> prints and the page labels follow the pages that
    ///     remain, while the same project with revisions has the page and the entry.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Revisions_OmittedPart_NoContentsEntryBookmarkOrAnchorAndPagesFollow()
    {
        // Arrange: contents in a front run, then the revisions part and the body in the main run, which numbers its pages
        const string Yaml = """
            printmark: 1
            page-runs:
              front: {style: lower-roman, start: 1}
              main: {style: arabic, start: 1}
            metadata: {title: Doc, METADATA}
            parts:
              - {id: contents, kind: toc, title: Contents, run: front}
              - {id: rev, kind: revisions, start: next, run: main, show-empty: false}
              - {id: body, files: [a.md], start: next, run: main}
            """;
        const string History = "revisions: [{version: '1.0', date: 2026-01-02, description: First release., author: Ann}]";

        // Act
        using var omitted = Build(Yaml.Replace("METADATA", "author: Ann", StringComparison.Ordinal), "# Intro\n\nBody.\n", out var omittedResult);
        using var present = Build(Yaml.Replace("METADATA", History, StringComparison.Ordinal), "# Intro\n\nBody.\n", out var presentResult);

        // Assert: without revisions, the contents list only the body, the outline has only the body, and the pages are 2
        Assert.Equal(2, omitted.PageCount);
        Assert.Contains("Intro", omitted.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Revision History", omitted.AllText, StringComparison.Ordinal);
        Assert.Equal(["Intro"], omitted.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal("Page 1 of 1", omitted.Lines(1).Single(l => l.Text.StartsWith("Page", StringComparison.Ordinal)).Text);
        Assert.DoesNotContain(omittedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: with a revision, the contents list the part, the outline has it, and the document has three pages
        Assert.DoesNotContain(presentResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(3, present.PageCount);
        Assert.Contains("Revision History", present.Text(0), StringComparison.Ordinal);
        Assert.Equal(["Revision History", "Intro"], present.Document.Outline.Descendants().Select(item => item.Title));
        Assert.Equal("Page 1 of 2", present.Lines(1).Single(l => l.Text.StartsWith("Page", StringComparison.Ordinal)).Text);
        Assert.Equal("Page 2 of 2", present.Lines(2).Single(l => l.Text.StartsWith("Page", StringComparison.Ordinal)).Text);
    }

    /// <summary>
    ///     Proves what the design says about an omitted revisions part and the parts after it: the part index
    ///     (<c>{part.index}</c>) of the later parts closes the gap (it counts the parts that remain), and a <c>restart</c> of the
    ///     omitted part is omitted with it, so the page numbering of its run goes on; with the part present the index counts it
    ///     and its restart applies.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Revisions_OmittedPart_PartIndexClosesTheGapAndItsRestartIsOmittedWithIt()
    {
        // Arrange: two pages in the main run, then the revisions part (which restarts the run), then the body; a header shows
        // the index of the part, its identifier, and the page label
        const string Yaml = """
            printmark: 1
            page-runs:
              main: {style: arabic, start: 1}
            metadata: {title: Doc, METADATA}
            overrides:
              page-templates: {default: {header: {all: {left: "Part {part.index} {part.id} label {page}"}}}}
            parts:
              - {id: one, files: [a.md], run: main}
              - {id: two, files: [b.md], start: next, run: main}
              - {id: rev, kind: revisions, start: next, run: main, restart: true, show-empty: false}
              - {id: body, files: [c.md], start: next, run: main}
            """;
        const string History = "revisions: [{version: '1.0', date: 2026-01-02, description: First release., author: Ann}]";

        static PdfReadback Make(string metadata, out CompileResult result)
        {
            using var scratch = ScratchDirectory.Create("printmark_test_");
            foreach (var name in new[] { "a", "b", "c" })
            {
                Write(scratch, $"{name}.md", "Text.\n");
            }

            Write(scratch, "printmark.yaml", Yaml.Replace("METADATA", metadata, StringComparison.Ordinal));
            var project = Load(scratch, "printmark.yaml");
            Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
            return PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out result));
        }

        // Act
        using var omitted = Make("author: Ann", out var omittedResult);
        using var present = Make(History, out var presentResult);

        // Assert: without revisions the body is part 3 (the index closes the gap) on page 3 (nothing restarted the run)
        Assert.DoesNotContain(omittedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(3, omitted.PageCount);
        Assert.Contains("Part 1 one label 1", omitted.Text(0), StringComparison.Ordinal);
        Assert.Contains("Part 2 two label 2", omitted.Text(1), StringComparison.Ordinal);
        Assert.Contains("Part 3 body label 3", omitted.Text(2), StringComparison.Ordinal);

        // Assert: with a revision the part is index 3 and restarts the run at 1, so the body is part 4 on page 2 of the run
        Assert.DoesNotContain(presentResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(4, present.PageCount);
        Assert.Contains("Part 3 rev label 1", present.Text(2), StringComparison.Ordinal);
        Assert.Contains("Part 4 body label 2", present.Text(3), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a revision history that overflows its page, with <c>show-empty: false</c> and many revisions, is
    ///     laid out as before: the table continues on the next page and repeats its header row there.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Revisions_ShowEmptyFalse_ManyRevisions_ContinueOverPagesWithTheHeader()
    {
        // Arrange: 80 revisions, which do not fit on one page
        var rows = string.Concat(Enumerable.Range(1, 80).Select(i => $"    - {{version: \"1.{i}\", date: 2026-01-02, description: Change number {i}., author: Ann}}\n"));
        var yaml = $"printmark: 1\nmetadata:\n  title: Doc\n  revisions:\n{rows}parts:\n  - {{id: body, files: [a.md]}}\n  - {{id: rev, kind: revisions, start: next, show-empty: false}}\n";

        // Act
        using var pdf = Build(yaml, "# Intro\n\nBody.\n", out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(pdf.PageCount >= 3);
        Assert.Contains("Change number 1.", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Change number 80.", pdf.Text(pdf.PageCount - 1), StringComparison.Ordinal);
        Assert.All(Enumerable.Range(1, pdf.PageCount - 1), page => Assert.Contains("Description", pdf.Text(page), StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the heading of a signatories part splits <c>[text]{.class}</c> in its title into span inlines (a title
    ///     without a class stays one text run), and that a class the theme does not define is one warning (PM0036) that names
    ///     the part and no line, because the generated heading has no line in a file, while a defined class is not reported.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_GeneratedParts_SignatoriesTitle_SplitsSpansAndReportsUnknownClass()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);
        static PartSpec Part(string? title) =>
            new("sign", PartKind.Signatories, null, null, PartStart.Next, "main", false, [], Title: title);
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(scratch, "theme.yaml", "printmark-theme: 1\nstyles:\n  spans:\n    label: {italic: true}\n");
        const string project = "printmark: 1\ntheme: [theme.yaml]\nmetadata:\n  title: Guide\nparts:\n  - {id: a, files: [a.md]}\n  - {id: sign, kind: signatories, start: next, title: \"TITLE\"}\n";

        // Act
        var plain = GeneratedParts.Signatories(Part("Sign off"), theme);
        var styled = GeneratedParts.Signatories(Part("[Sign]{.label} off"), theme);
        var fallback = GeneratedParts.Signatories(Part(null), theme);
        Write(scratch, "printmark.yaml", project.Replace("TITLE", "[Sign]{.label} off", StringComparison.Ordinal));
        using var defined = Compile(scratch, out var definedResult);
        Write(scratch, "printmark.yaml", project.Replace("TITLE", "[Oops]{.ghost} off", StringComparison.Ordinal));
        using var unknown = Compile(scratch, out var unknownResult);

        // Assert: the heading of the document
        var plainHeading = Assert.IsType<Heading>(Assert.Single(plain.Blocks));
        Assert.Equal("Sign off", Assert.IsType<TextRun>(Assert.Single(plainHeading.Content)).Text);
        var styledHeading = Assert.IsType<Heading>(Assert.Single(styled.Blocks));
        Assert.Collection(
            styledHeading.Content,
            first =>
            {
                var span = Assert.IsType<Span>(first);
                Assert.Equal("label", span.ClassName);
                Assert.Equal("Sign", Assert.IsType<TextRun>(Assert.Single(span.Content)).Text);
            },
            second => Assert.Equal(" off", Assert.IsType<TextRun>(second).Text));
        Assert.Equal(theme.Signatories.Title, Assert.IsType<TextRun>(Assert.Single(Assert.IsType<Heading>(Assert.Single(fallback.Blocks)).Content)).Text);

        // Assert: a defined class is not reported, an undefined class is one warning that names the part and no line
        Assert.DoesNotContain(definedResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains(defined.Elements, e => e.Type == "H1" && PdfReadback.Fold(e.Text) == "Sign off");
        var report = Assert.Single(unknownResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.SpanClassUnknown, "part:sign", null), (report.Severity, report.Code, report.Source, report.Line));
        Assert.Contains("ghost", report.Message, StringComparison.Ordinal);
        Assert.Contains(unknown.Elements, e => e.Type == "H1" && PdfReadback.Fold(e.Text) == "Oops off");
    }

    /// <summary>
    ///     Proves that the title of a revisions part names <c>revisions-title</c> and the title of a signatories part names
    ///     <c>signatories-title</c> as its style, that both stay headings of level 1 with the destination of their part, and
    ///     that a heading of the parser has none.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_GeneratedParts_Titles_NameTheirStyleAndStayLevelOne()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);
        var metadata = new MetaMap([new KeyValuePair<string, MetaValue>("revisions", new MetaList([new MetaMap([new KeyValuePair<string, MetaValue>("version", new MetaScalar("A"))])]))]);
        var revisionsPart = new PartSpec("rev", PartKind.Revisions, null, null, PartStart.Next, "main", false, []);
        var signatoriesPart = new PartSpec("sign", PartKind.Signatories, null, null, PartStart.Next, "main", false, []);

        // Act
        var revisions = Assert.IsType<Heading>(GeneratedParts.Revisions(revisionsPart, theme, metadata).Blocks[0]);
        var signatories = Assert.IsType<Heading>(Assert.Single(GeneratedParts.Signatories(signatoriesPart, theme).Blocks));
        var parsed = Assert.IsType<Heading>(Assert.Single(MarkdownParser.Parse([new MarkdownSource("t.md", "# Chapter\n")], cancellationToken: TestContext.Current.CancellationToken).Document.Blocks));

        // Assert
        Assert.Equal(("revisions-title", 1, "part:rev"), (revisions.TitleStyle, revisions.Level, revisions.SourceName));
        Assert.Equal(("signatories-title", 1, "part:sign"), (signatories.TitleStyle, signatories.Level, signatories.SourceName));
        Assert.Null(parsed.TitleStyle);
    }

    /// <summary>
    ///     Proves that the table of a revisions part gives a column the alignment that the theme states for it and the
    ///     default alignment (which the table style decides) for a column that the theme does not align, so that the
    ///     <c>align</c> of the table style can apply to it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_GeneratedParts_RevisionColumnAlign_UnsetIsDefaultAndStatedIsKept()
    {
        // Arrange
        var theme = DemaConsulting.PrintMark.Tests.Layout.TableTestSupport.BindTheme(
            "revisions:\n  columns: [{field: version, width: 1, align: right}, {field: date, width: 1, align: left}, {field: description, width: 3}]\n",
            out var diagnostics);
        Assert.Empty(diagnostics);
        var metadata = new MetaMap([new KeyValuePair<string, MetaValue>("revisions", new MetaList([new MetaMap([new KeyValuePair<string, MetaValue>("version", new MetaScalar("A"))])]))]);
        var part = new PartSpec("rev", PartKind.Revisions, null, null, PartStart.Next, "main", false, []);

        // Act
        var table = Assert.IsType<TableBlock>(GeneratedParts.Revisions(part, theme, metadata).Blocks[1]);
        var defaults = Assert.IsType<TableBlock>(GeneratedParts.Revisions(part, BuiltInTheme.Create(PageSize.Letter), metadata).Blocks[1]);

        // Assert: a stated column keeps its word (an explicit left is a statement), the other is the default
        Assert.Equal([ColumnAlign.Right, ColumnAlign.Left, ColumnAlign.Default], table.Columns.Select(column => column.Align));
        Assert.All(defaults.Columns, column => Assert.Equal(ColumnAlign.Default, column.Align));
    }

    /// <summary>
    ///     Compiles the project file of a scratch folder without compressing the streams.
    /// </summary>
    /// <param name="scratch">The scratch folder with <c>printmark.yaml</c>.</param>
    /// <param name="result">Receives the compile result.</param>
    /// <returns>The opened PDF file.</returns>
    private static PdfReadback Compile(ScratchDirectory scratch, out CompileResult result)
    {
        var project = Load(scratch, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out result));
    }

    /// <summary>
    ///     Proves that a project in strict mode reports a link to a heading that does not exist as an error, so the
    ///     result is not successful, while the same link is a warning without strict mode.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Strict_UnresolvedLinkIsAnErrorOtherwiseAWarning()
    {
        // Arrange
        const string Markdown = "# Intro\n\nSee [the missing part](#no-such-heading).\n";

        // Act
        using var strict = Build("printmark: 1\nstrict: true\nfiles: [a.md]\n", Markdown, out var strictResult);
        using var lenient = Build("printmark: 1\nfiles: [a.md]\n", Markdown, out var lenientResult);

        // Assert
        var strictProblem = Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
        Assert.Equal((DiagnosticSeverity.Error, "a.md", 3), (strictProblem.Severity, strictProblem.Source, strictProblem.Line ?? 0));
        Assert.False(strictResult.Success);
        var lenientProblem = Assert.Single(lenientResult.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
        Assert.Equal(DiagnosticSeverity.Warning, lenientProblem.Severity);
        Assert.True(lenientResult.Success);
        Assert.Contains("the missing part", lenient.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a character that no bundled font has is a PM0035 warning and the result stays successful, and an
    ///     error in a strict project (so the result is not successful), while the question mark is drawn in both.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Fonts_UncoveredCharacter_IsPM0035WarningAndErrorWhenStrict()
    {
        // Arrange: a private-use code point that no font of the chain has
        const string Markdown = "# Intro\n\nA private-use character \uE000 here.\n";

        // Act
        using var strict = Build("printmark: 1\nstrict: true\nfiles: [a.md]\n", Markdown, out var strictResult);
        using var lenient = Build("printmark: 1\nfiles: [a.md]\n", Markdown, out var lenientResult);

        // Assert: the same message and the same question mark; only the severity and the success differ
        var error = Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        var warning = Assert.Single(lenientResult.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(("PM0035", DiagnosticSeverity.Error, "a.md", 3), (error.Code, error.Severity, error.Source, error.Line ?? 0));
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("U+E000", warning.Message, StringComparison.Ordinal);
        Assert.Equal(warning.Message, error.Message);
        Assert.False(strictResult.Success);
        Assert.True(lenientResult.Success);
        Assert.Contains("A private-use character ? here.", strict.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("A private-use character ? here.", lenient.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves decision D4 at the compiler level: in a strict project a link to a file outside the document without a base
    ///     address (PM0006) is an error and the result is not successful, while the same link is a warning otherwise and the
    ///     text is written without a link in both.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Strict_UnresolvedFileLinkIsAnErrorOtherwiseAWarning()
    {
        // Arrange
        const string Markdown = "# Intro\n\nSee [the other file](other/file.md).\n";

        // Act
        using var strict = Build("printmark: 1\nstrict: true\nfiles: [a.md]\n", Markdown, out var strictResult);
        using var lenient = Build("printmark: 1\nfiles: [a.md]\n", Markdown, out var lenientResult);

        // Assert
        var strictProblem = Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget);
        Assert.Equal((DiagnosticSeverity.Error, "a.md", 3), (strictProblem.Severity, strictProblem.Source, strictProblem.Line ?? 0));
        Assert.False(strictResult.Success);
        var lenientProblem = Assert.Single(lenientResult.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget);
        Assert.Equal(DiagnosticSeverity.Warning, lenientProblem.Severity);
        Assert.True(lenientResult.Success);
        Assert.Contains("the other file", strict.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("the other file", lenient.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that in a strict project a figure whose image is missing (PM0024) or damaged (PM0025) is an error and the
    ///     result is not successful, that the line naming the image is still written, and that without strict mode the same
    ///     findings are warnings and the result is successful (issue 28).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Strict_MissingOrDamagedFigureImageIsAnErrorOtherwiseAWarning()
    {
        // Arrange: a figure whose file is not there, and a figure whose file is not an image
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\n![Missing picture](missing.png)\n\n![Damaged picture](damaged.png)\n");
        Write(scratch, "damaged.png", "this is not a PNG file");
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\nfiles: [a.md]\n");
        Write(scratch, "lenient.yaml", "printmark: 1\nfiles: [a.md]\n");

        // Act: the scope stays open while the project is compiled, because the pictures are read then
        using var scope = Scope.Trusted(scratch.Path);
        var strictBytes = new PrintMarkCompiler().Compile(PrintMarkProject.Load(scope, "strict.yaml", null, TestContext.Current.CancellationToken), out var strictResult);
        var lenientBytes = new PrintMarkCompiler().Compile(PrintMarkProject.Load(scope, "lenient.yaml", null, TestContext.Current.CancellationToken), out var lenientResult);

        // Assert: errors with the line and no success in strict mode, warnings and success otherwise, and the same text
        var strictFindings = strictResult.Diagnostics.Where(d => d.Code is DiagnosticCodes.ImageNotFound or DiagnosticCodes.ImageNotDecodable).ToList();
        Assert.Equal([(DiagnosticCodes.ImageNotFound, 3), (DiagnosticCodes.ImageNotDecodable, 5)], strictFindings.Select(d => (d.Code, d.Line!.Value)));
        Assert.All(strictFindings, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.False(strictResult.Success);
        var lenientFindings = lenientResult.Diagnostics.Where(d => d.Code is DiagnosticCodes.ImageNotFound or DiagnosticCodes.ImageNotDecodable).ToList();
        Assert.Equal(2, lenientFindings.Count);
        Assert.All(lenientFindings, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.True(lenientResult.Success);
        foreach (var bytes in new[] { strictBytes, lenientBytes })
        {
            using var pdf = PdfReadback.Open(bytes);
            Assert.Contains("[Image: Missing picture]", pdf.FoldedAllText, StringComparison.Ordinal);
            Assert.Contains("[Image: Damaged picture]", pdf.FoldedAllText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that in a strict project the missing image of a page layer, here on the template of a cover, is an error
    ///     (PM0019) and the result is not successful, while without strict mode it is a warning that leaves the layer out
    ///     (issue 28).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Strict_MissingLayerImageOnACoverIsAnErrorOtherwiseAWarning()
    {
        // Arrange: a theme with a logo on the cover template, a logo file that does not exist, and a cover part
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nText.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\npage-templates:\n  cover:\n    inherits: default\n    layers:\n      - {id: logo, kind: image, src: brand/missing-logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");
        const string Parts = "theme: [t.yaml]\nmetadata: {title: Guide}\nparts:\n  - {id: cover, kind: cover, template: cover}\n  - {id: body, files: [a.md], start: next}\n";
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\n" + Parts);
        Write(scratch, "lenient.yaml", "printmark: 1\n" + Parts);

        // Act
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler();
        var strictBytes = compiler.Compile(PrintMarkProject.Load(scope, "strict.yaml", null, TestContext.Current.CancellationToken), out var strictResult);
        var lenientBytes = compiler.Compile(PrintMarkProject.Load(scope, "lenient.yaml", null, TestContext.Current.CancellationToken), out var lenientResult);

        // Assert
        var strictFinding = Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Equal(DiagnosticSeverity.Error, strictFinding.Severity);
        Assert.False(strictResult.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lenientResult.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem).Severity);
        Assert.True(lenientResult.Success);
        Assert.NotEmpty(strictBytes);
        Assert.NotEmpty(lenientBytes);
    }

    /// <summary>
    ///     Proves that the other warnings of the layout stage stay warnings in a strict project: an unknown span class
    ///     (PM0036) does not fail it, so strict mode makes only the problems that lose content errors.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Strict_OtherLayoutWarningsStayWarnings()
    {
        // Arrange: a span class that the theme does not define
        const string Markdown = "# Intro\n\nSome [styled]{.missing} words.\n";

        // Act
        using var pdf = Build("printmark: 1\nstrict: true\nfiles: [a.md]\n", Markdown, out var result);

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SpanClassUnknown).Severity);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that in a strict project the text that does not fit the box of a layer and is clipped (PM0022) is an error
    ///     and the result is not successful, while the same text is a warning that the file still shows without strict mode.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_Strict_TextThatDoesNotFitALayerIsAnErrorOtherwiseAWarning()
    {
        // Arrange: a text layer of 12 points height holding a text of many lines
        const string Theme = "page-templates:\n  default:\n    layers:\n      - {id: note, kind: text, box: {left: 72, width: 100, top: 100, height: 12}, text: \"one two three four five six seven eight nine ten eleven twelve thirteen\"}\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nText.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\n" + Theme);
        const string Parts = "theme: [t.yaml]\nmetadata: {title: Guide}\nfiles: [a.md]\n";
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\n" + Parts);
        Write(scratch, "lenient.yaml", "printmark: 1\n" + Parts);

        // Act
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler();
        var strictBytes = compiler.Compile(PrintMarkProject.Load(scope, "strict.yaml", null, TestContext.Current.CancellationToken), out var strictResult);
        compiler.Compile(PrintMarkProject.Load(scope, "lenient.yaml", null, TestContext.Current.CancellationToken), out var lenientResult);

        // Assert
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow).Severity);
        Assert.False(strictResult.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lenientResult.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow).Severity);
        Assert.True(lenientResult.Success);
        Assert.NotEmpty(strictBytes);
    }

    /// <summary>
    ///     Proves the rule that makes layout warnings errors in a strict project: the text overflow warning (PM0022) becomes
    ///     an error, the other warnings of the layout stage and a note of the same code do not, and nothing changes without
    ///     strict mode.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ApplyStrictToLayout_TextOverflowWarning_BecomesAnErrorOnlyWhenStrict()
    {
        // Arrange
        Diagnostic[] findings =
        [
            new(DiagnosticSeverity.Warning, DiagnosticCodes.TextOverflow, "overflow", null, null),
            new(DiagnosticSeverity.Info, DiagnosticCodes.TextOverflow, "note", null, null),
            new(DiagnosticSeverity.Warning, DiagnosticCodes.SpanClassUnknown, "span", null, null),
            new(DiagnosticSeverity.Warning, DiagnosticCodes.TableTooNarrow, "narrow", null, null)
        ];

        // Act
        var strict = PrintMarkCompiler.ApplyStrictToLayout(findings, true);
        var lenient = PrintMarkCompiler.ApplyStrictToLayout(findings, false);

        // Assert
        Assert.Equal(
            [DiagnosticSeverity.Error, DiagnosticSeverity.Info, DiagnosticSeverity.Warning, DiagnosticSeverity.Warning],
            strict.Select(d => d.Severity));
        Assert.Equal(findings.Select(d => d.Severity), lenient.Select(d => d.Severity));
    }

    /// <summary>
    ///     Proves that the missing image of a figure is a warning without a project, as before, because strict mode is a
    ///     property of a project.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PlainSourcesMissingImage_IsAWarningAndSucceeds()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(scratch.Path);
        MarkdownSource[] sources = [new("a.md", "# Intro\n\n![Missing picture](missing.png)\n")];

        // Act
        new PrintMarkCompiler(new CompileOptions { ImageScope = scope }).Compile(sources, out var result);

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound).Severity);
        Assert.True(result.Success);
    }

    /// <summary>
    ///     Proves that the link base address of the options turns a link to a file outside the document into an
    ///     absolute link, while without it the link is reported and written as text.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_LinkBaseUrl_MakesLinksToOtherFilesAbsolute()
    {
        // Arrange
        MarkdownSource[] sources = [new("guide.md", "# Guide\n\nRead [the policy](policies/security.md#reporting).\n")];

        // Act
        var plain = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(sources, out var plainResult);
        var based = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, LinkBaseUrl = "https://example.com/repo/blob/main/" }).Compile(sources, out var basedResult);

        // Assert
        Assert.Contains(plainResult.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget);
        using var plainPdf = PdfReadback.Open(plain);
        Assert.Empty(plainPdf.Links(0));
        Assert.Empty(basedResult.Diagnostics);
        using var basedPdf = PdfReadback.Open(based);
        Assert.Single(basedPdf.Links(0));
        var targets = Regex.Matches(basedPdf.Raw, @"/URI \(([^)]*)\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Groups[1].Value);
        Assert.Equal(["https://example.com/repo/blob/main/policies/security.md#reporting"], targets);
    }

    /// <summary>
    ///     Proves issue 79 through a real project: with a link base address, links to files outside the project folder
    ///     (one level up, a file that does not exist, and two levels up from a subfolder) become addresses that step up
    ///     from the base address, with no diagnostic even in strict mode. It holds when the scope is the folder above the
    ///     project (trusted) and when the scope is the project folder itself under a policy that refuses everything
    ///     outside it (contained, no link followed), with the file outside present or absent: only the address is made,
    ///     the file is never opened.
    /// </summary>
    [Theory]
    [InlineData("trusted", true)]
    [InlineData("trusted", false)]
    [InlineData("contained", true)]
    [InlineData("contained", false)]
    public void PrintMarkCompiler_CompileProject_LinkBaseUrl_ResolvesLinksOutsideTheProjectFolder(string kind, bool targetExists)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "proj/printmark.yaml", "printmark: 1\nstrict: true\nlink-base-url: https://example.com/repo/docs/proj/\nfiles: [intro.md, chap/chapter.md]\n");
        Write(scratch, "proj/intro.md", "# Intro\n\n[A](../other/README.md#install) [B](../missing/NOPE.md)\n");
        Write(scratch, "proj/chap/chapter.md", "## Chapter\n\n[F](../../other/README.md)\n");
        if (targetExists)
        {
            Write(scratch, "other/README.md", "# Other\n\n## Install\n");
        }

        var folder = Path.Join(scratch.Path, "proj");
        using var scope = kind == "contained" ? Scope.Contained(folder, [folder], LinkMode.Block) : Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, kind == "contained" ? "printmark.yaml" : "proj/printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));

        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var targets = Regex.Matches(pdf.Raw, @"/URI \(([^)]*)\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Select(m => m.Groups[1].Value);
        Assert.Equal(
            [
                "https://example.com/repo/docs/other/README.md#install",
                "https://example.com/repo/docs/missing/NOPE.md",
                "https://example.com/repo/docs/other/README.md"
            ],
            targets);
    }

    /// <summary>
    ///     Proves that the image scope of the options lets the compiler read a picture next to the Markdown file, and that
    ///     without a scope the picture is reported instead of read.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ImageScope_ReadsPicturesRelativeToTheMarkdownFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/guide.md", "# Guide\n\n![Pipeline](pic.png)\n");
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "pic.png"), TestImages.Png(40, 20));
        using var scope = Scope.Trusted(scratch.Path);
        MarkdownSource[] sources = [MarkdownSource.FromFile(scope, "docs/guide.md")];

        // Act
        var withScope = new PrintMarkCompiler(new CompileOptions { ImageScope = scope, CompressStreams = false }).Compile(sources, out var withResult);
        var without = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(sources, out var withoutResult);

        // Assert
        Assert.Empty(withResult.Diagnostics);
        using var drawn = PdfReadback.Open(withScope);
        Assert.Contains("Do", drawn.Operators(0));
        Assert.Contains(withoutResult.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        using var missing = PdfReadback.Open(without);
        Assert.DoesNotContain("Do", missing.Operators(0));
    }

    /// <summary>
    ///     Proves that the byte and stream overloads write no file and read resources only through the image scope of the
    ///     options: with the scope they read the picture of the Markdown and the image that a theme names, and without it
    ///     they report both and access no file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ByteAndStreamOverloads_WriteNoFileAndReadOnlyThroughImageScope()
    {
        // Arrange: a picture beside the in-memory source, an image that a theme names, and nothing else in the folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "docs"));
        File.WriteAllBytes(Path.Join(scratch.Path, "docs", "pic.png"), TestImages.Png(40, 20));
        File.WriteAllBytes(Path.Join(scratch.Path, "logo.png"), TestImages.Png(10, 10));
        var filesBefore = Directory.GetFileSystemEntries(scratch.Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();
        MarkdownSource[] sources = [new MarkdownSource("docs/guide.md", "# Guide\n\n![Pipeline](pic.png)\n")];
        var logo = new ThemeSource("logo-theme", "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var scoped = new PrintMarkCompiler(new CompileOptions { ImageScope = scope, Themes = [logo], CompressStreams = false });
        var bytes = scoped.Compile(sources, out var bytesResult);
        using var stream = new MemoryStream();
        var streamResult = scoped.Compile(sources, stream);
        var unscoped = new PrintMarkCompiler(new CompileOptions { Themes = [logo], CompressStreams = false });
        var without = unscoped.Compile(sources, out var withoutResult);

        // Assert: both overloads read the picture and the logo through the scope and give the same bytes, and no file appeared
        Assert.Empty(bytesResult.Diagnostics);
        Assert.Empty(streamResult.Diagnostics);
        Assert.Equal(bytes, stream.ToArray());
        using var drawn = PdfReadback.Open(bytes);
        Assert.Equal(2, drawn.Operators(0).Count(op => op == "Do"));
        Assert.Equal(filesBefore, Directory.GetFileSystemEntries(scratch.Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray());

        // Assert: without the image scope no file is read, and the picture (PM0024) and the logo (PM0019) are reported
        Assert.Contains(withoutResult.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
        Assert.Contains(withoutResult.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        using var missing = PdfReadback.Open(without);
        Assert.DoesNotContain("Do", missing.Operators(0));
    }

    /// <summary>
    ///     Proves that a PDF/A level identifies the file with its part and conformance letter, that the dates come from
    ///     the options, the date of the metadata, or a fixed date that is reported, and that without a level the file has no
    ///     identification.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PdfALevel_IdentifiesTheFileAndRecordsADate()
    {
        // Arrange
        MarkdownSource[] sources = [new("doc.md", "# Doc\n\nText.\n")];

        // Act
        var dated = new PrintMarkCompiler(new CompileOptions { PdfA = PdfALevel.A3b, CreationDate = Date, CompressStreams = false }).Compile(sources, out var datedResult);
        var undated = new PrintMarkCompiler(new CompileOptions { PdfA = PdfALevel.A3u, CompressStreams = false }).Compile(sources, out var undatedResult);
        var none = new PrintMarkCompiler(new CompileOptions { PdfA = PdfALevel.None, CompressStreams = false }).Compile(sources, out _);

        // Assert
        using var datedPdf = PdfReadback.Open(dated);
        var claim = datedPdf.Document.GetXmpInfo()?.PdfA;
        Assert.Equal((3, "B"), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Equal(Date, datedPdf.Document.Info.CreationDate);
        Assert.DoesNotContain(datedResult.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        Assert.Empty(PdfAChecker.Check(datedPdf.Document));
        using var undatedPdf = PdfReadback.Open(undated);
        Assert.Equal("U", undatedPdf.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Equal(DateTimeOffset.UnixEpoch, undatedPdf.Document.Info.CreationDate);
        Assert.Contains(undatedResult.Diagnostics, d => d is { Code: DiagnosticCodes.NoDocumentDate, Severity: DiagnosticSeverity.Info });
        using var plain = PdfReadback.Open(none);
        Assert.Null(plain.Document.GetXmpInfo()?.PdfA);
    }

    /// <summary>
    ///     Proves that a project chooses the PDF/A level and takes the date from its metadata, and that the options win.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfA_FollowsProjectAndOptionsWin()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\n" + "pdfa: a3a\nmetadata: {title: P, date: 2026-11-30}\n";

        // Act
        using var fromProject = Build(Yaml, "# A\n\ntext\n", out var projectResult);
        using var overridden = Build(Yaml, "# A\n\ntext\n", out _, new CompileOptions { PdfA = PdfALevel.None, CompressStreams = false });

        // Assert
        Assert.Equal("A", fromProject.Document.GetXmpInfo()?.PdfA?.Conformance);
        Assert.Equal(Date, fromProject.Document.Info.CreationDate);
        Assert.DoesNotContain(projectResult.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        Assert.Null(overridden.Document.GetXmpInfo()?.PdfA);
    }

    /// <summary>
    ///     Proves that the <c>pdf-title</c> template of a project sets the title of the PDF information and of the XMP
    ///     metadata (the two agree, and the file stays valid PDF/A-3 and PDF/UA), that the page furniture still reads the
    ///     plain <c>title</c>, and that the output is reproducible.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfTitle_SetsInfoAndXmpTitle()
    {
        // Arrange: the example of the issue, with the en dash group that appears when a subtitle is set
        const string Yaml = "printmark: 1\nfiles: [a.md]\npdfa: a3u\nmetadata:\n  title: Product Requirements\n  subtitle: Draft\n  docnumber: TBD-1.0\n  date: 2026-11-30\n  pdf-title: \"{docnumber} {title}{? – {subtitle}}\"\n";
        var options = new CompileOptions { CompressStreams = false };

        // Act
        using var pdf = Build(Yaml, "# Intro\n\ntext\n", out var result, options);
        using var again = Build(Yaml, "# Intro\n\ntext\n", out _, options);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("TBD-1.0 Product Requirements – Draft", pdf.Document.Info.Title);
        Assert.Equal("TBD-1.0 Product Requirements – Draft", pdf.Document.GetXmpInfo()?.Title);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        Assert.Equal(pdf.Document.Info.Title, again.Document.Info.Title);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info && d.Code != DiagnosticCodes.NoDocumentDate);
    }

    /// <summary>
    ///     Proves that a <c>pdf-title</c> with the XML special characters (<c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c>, and both quotes),
    ///     accented and CJK letters, and a character outside the Basic Multilingual Plane is written unchanged to the PDF
    ///     information and to the XMP metadata of a PDF/A-3 file: the XMP packet is well-formed UTF-8 XML whose
    ///     <c>dc:title</c> is that text, the special characters are escaped in it, and the PDF/A and accessibility checks pass.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_CompileProject_PdfTitleWithXmlAndNonAsciiCharacters_InfoAndXmpAgree(PdfALevel level)
    {
        // Arrange: a title with every XML special character, accents, CJK, and an emoji (a surrogate pair in UTF-16)
        const string Expected = "R&D <Spec> \"Q1\" 'final' Caf\u00e9 \u00c5 \u65e5\u672c \U0001F680 Plan";
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: Plan\n  date: 2026-11-30\n"
            + "  pdf-title: \"R&D <Spec> \\\"Q1\\\" 'final' Caf\u00e9 \u00c5 \u65e5\u672c \U0001F680 {title}\"\n";
        var options = new CompileOptions { CompressStreams = false, PdfA = level };

        // Act
        using var pdf = Build(Yaml, "# Intro\n\ntext\n", out var result, options);

        // Assert: nothing above information is reported, and both titles are the text unchanged
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(Expected, pdf.Document.Info.Title);
        Assert.Equal(Expected, pdf.Document.GetXmpInfo()?.Title);

        // Assert: the XMP packet is well-formed UTF-8 XML whose dc:title is the text, with the special characters escaped
        var raw = pdf.Raw;
        var start = raw.IndexOf("<x:xmpmeta", StringComparison.Ordinal);
        var end = raw.IndexOf("</x:xmpmeta>", StringComparison.Ordinal) + "</x:xmpmeta>".Length;
        Assert.True(start >= 0 && end > start, "The file has no uncompressed XMP packet.");
        var packet = System.Text.Encoding.UTF8.GetString(System.Text.Encoding.Latin1.GetBytes(raw[start..end]));
        var xmp = System.Xml.Linq.XDocument.Parse(packet);
        System.Xml.Linq.XNamespace dc = "http://purl.org/dc/elements/1.1/";
        Assert.Equal(Expected, xmp.Descendants(dc + "title").Single().Value);
        Assert.Contains("R&amp;D &lt;Spec&gt;", packet, StringComparison.Ordinal);

        // Assert: the file is valid PDF/A-3 at the level and passes the accessibility check
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves the edge cases of the <c>pdf-title</c> template: a missing optional field drops its group, the title
    ///     falls back to the first heading inside the template, a template that expands to nothing leaves the title as the
    ///     PDF title (with a note), a missing field is a note that is a warning when strict, a field that exists only while
    ///     pages are laid out is an error, and white space is collapsed.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfTitle_EdgeCases_FollowHeaderCellRules()
    {
        // Act
        using var dropped = Build("printmark: 1\nfiles: [a.md]\nmetadata: {title: T, docnumber: D-1, pdf-title: \"{docnumber} {title}{? - {subtitle}}\"}\n", "# Intro\n\ntext\n", out var droppedResult);
        using var heading = Build("printmark: 1\nfiles: [a.md]\nmetadata: {pdf-title: \"X {title}\"}\n", "# Intro\n\ntext\n", out _);
        using var empty = Build("printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"{nothing}\"}\n", "# Intro\n\ntext\n", out var emptyResult);
        using var missing = Build("printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"{docnumber|} {title}\"}\n", "# Intro\n\ntext\n", out var missingResult);
        using var spaced = Build("printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"  A   {title}\\n  B  \"}\n", "# Intro\n\ntext\n", out _);

        // Assert
        Assert.Equal("D-1 T", dropped.Document.Info.Title);
        Assert.DoesNotContain(droppedResult.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal("X Intro", heading.Document.Info.Title);
        Assert.Equal("T", empty.Document.Info.Title);
        Assert.Contains(emptyResult.Diagnostics, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Info } && d.Message.Contains("expands to nothing", StringComparison.Ordinal));
        Assert.Equal("T", missing.Document.Info.Title);
        Assert.DoesNotContain(missingResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("A T B", spaced.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that a <c>pdf-title</c> with a missing field reports it like a header cell does (a note, a warning when
    ///     strict, never an error), and that a late field is a PM0016 error and leaves the title as the PDF title.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfTitle_BadFields_AreReportedAsInHeaderCells()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\ntext\n");
        Write(scratch, "lenient.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"{docnumber} {title}\"}\n");
        Write(scratch, "strict.yaml", "printmark: 1\nstrict: true\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"{docnumber} {title}\"}\n");
        Write(scratch, "late.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"{title} {page}\"}\n");

        // Act
        var lenient = Load(scratch, "lenient.yaml");
        var strict = Load(scratch, "strict.yaml");
        var late = Load(scratch, "late.yaml");

        // Assert
        Assert.Contains(lenient.Diagnostics, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Info } && d.Message.Contains("docnumber", StringComparison.Ordinal));
        Assert.False(lenient.HasErrors);
        Assert.Contains(strict.Diagnostics, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Warning });
        Assert.False(strict.HasErrors);
        Assert.Contains(late.Diagnostics, d => d is { Code: DiagnosticCodes.BadField, Severity: DiagnosticSeverity.Error });
        Assert.True(late.HasErrors);
        Assert.Null(late.Info.PdfTitle);
    }

    /// <summary>
    ///     Proves the precedence of the PDF title: the title of the compiler options and the title of the overrides (the
    ///     <c>--title</c> of the tool) win over <c>pdf-title</c>, which wins over <c>title</c>; and that a <c>pdf-title</c> in
    ///     the front matter of plain sources works.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_PdfTitle_Precedence_OptionsAndOverridesWinOverTheTemplate()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\ntext\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-title: \"P {title}\"}\n");
        var project = Load(scratch, "printmark.yaml");
        var overridden = Load(scratch, "printmark.yaml", new ProjectOverrides { Title = "Override" });
        MarkdownSource[] plainSources = [new("doc.md", "---\ntitle: T\npdf-title: \"P {title}\"\n---\n\n# Intro\n\ntext\n")];
        var plainOptions = new CompileOptions { CompressStreams = false };

        // Act
        using var fromTemplate = PdfReadback.Open(new PrintMarkCompiler(plainOptions).Compile(project, out _));
        using var fromOverrides = PdfReadback.Open(new PrintMarkCompiler(plainOptions).Compile(overridden, out _));
        using var fromOptions = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false, Title = "Option" }).Compile(project, out _));
        using var plain = PdfReadback.Open(new PrintMarkCompiler(plainOptions).Compile(plainSources, out var plainResult));
        using var plainOption = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false, Title = "Option" }).Compile(plainSources, out _));

        // Assert
        Assert.Equal("P T", fromTemplate.Document.Info.Title);
        Assert.Equal("Override", fromOverrides.Document.Info.Title);
        Assert.Equal("Option", fromOptions.Document.Info.Title);
        Assert.Equal("P T", plain.Document.Info.Title);
        Assert.Equal("P T", plain.Document.GetXmpInfo()?.Title);
        Assert.True(plainResult.Success);
        Assert.Equal("Option", plainOption.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that the option to attach the sources embeds every source once, by name relative to the folder the sources
    ///     share (never to the working folder), as UTF-8 text with the media type of Markdown, and that without it nothing is
    ///     embedded.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_AttachSources_EmbedsEachSourceOnce()
    {
        // Arrange
        MarkdownSource[] sources = [new("docs/a.md", "# Alpha\n"), new("docs/b.md", "# Beta \u00E9\n")];

        // Act
        var with = new PrintMarkCompiler(new CompileOptions { AttachSources = true, CreationDate = Date }).Compile(sources, out _);
        var without = new PrintMarkCompiler(new CompileOptions { AttachSources = false }).Compile(sources, out _);

        // Assert
        using var pdf = PdfReadback.Open(with);
        var files = pdf.Document.EmbeddedFiles.ToList();
        Assert.Equal(["a.md", "b.md"], files.Select(f => f.Name));
        Assert.All(files, f => Assert.Equal("text/markdown", f.MediaType));
        Assert.Equal(new System.Text.UTF8Encoding(false).GetBytes("# Beta \u00E9\n"), files[1].GetBytes().ToArray());
        using var plain = PdfReadback.Open(without);
        Assert.Empty(plain.Document.EmbeddedFiles);
    }

    /// <summary>
    ///     Proves the rest of bug B4 for plain sources: sources that are reached through <c>..</c> are named relative to
    ///     the common folder of the real folders of the inputs, so that two base folders give the same names and bytes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_AttachSourcesThroughParentFolders_NamesDoNotDependOnBaseFolder()
    {
        // Arrange: sources in w/doc and in a folder beside w, named from two base folders
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var outer = Scope.Trusted(scratch.Path);
        using var inner = Scope.Trusted(Path.Join(scratch.Path, "w", "doc"));
        MarkdownSource[] fromOuter = [new("w/doc/a.md", "# A\n"), new("shared/b.md", "# B\n")];
        MarkdownSource[] fromInner = [new("a.md", "# A\n"), new("../../shared/b.md", "# B\n")];

        // Act
        var first = new PrintMarkCompiler(new CompileOptions { AttachSources = true, CreationDate = Date, ImageScope = outer }).Compile(fromOuter, out _);
        var second = new PrintMarkCompiler(new CompileOptions { AttachSources = true, CreationDate = Date, ImageScope = inner }).Compile(fromInner, out _);

        // Assert
        using var firstPdf = PdfReadback.Open(first);
        using var secondPdf = PdfReadback.Open(second);
        Assert.Equal(["shared/b.md", "w/doc/a.md"], firstPdf.Document.EmbeddedFiles.Select(f => f.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["shared/b.md", "w/doc/a.md"], secondPdf.Document.EmbeddedFiles.Select(f => f.Name).Order(StringComparer.Ordinal));
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that the front matter of plain sources fills the document information and the date, the options win over
    ///     it, and a later source wins over an earlier one for the same key.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PlainSourcesFrontMatter_FillsWhatTheOptionsLeaveUnset()
    {
        // Arrange: two sources with overlapping front matter, one with a date that PDF/A needs
        MarkdownSource[] sources =
        [
            new("a.md", "---\ntitle: First\nauthor: Front Author\nsubject: Front Subject\ndate: 2026-05-06\n---\n# A\n"),
            new("b.md", "---\ntitle: Second\n---\n# B\n")
        ];

        // Act: no options except PDF/A, and an author option
        var plain = new PrintMarkCompiler(new CompileOptions { PdfA = PdfALevel.A3b }).Compile(sources, out var plainResult);
        var optioned = new PrintMarkCompiler(new CompileOptions { Author = "Option Author" }).Compile(sources, out _);

        // Assert: the later title wins, the other values come from the front matter, and the date is the one of the front
        // matter (no note that a date is missing)
        using var plainPdf = PdfReadback.Open(plain);
        Assert.Equal(("Second", "Front Author", "Front Subject"), (plainPdf.Document.Info.Title, plainPdf.Document.Info.Author, plainPdf.Document.Info.Subject));
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        using var optionedPdf = PdfReadback.Open(optioned);
        Assert.Equal(("Second", "Option Author", "Front Subject"), (optionedPdf.Document.Info.Title, optionedPdf.Document.Info.Author, optionedPdf.Document.Info.Subject));
    }

    /// <summary>
    ///     Proves that the front matter of plain sources is checked the way the one of a project is: a block that is broken
    ///     is a warning at its line in its file and the source still prints, and a language that is not a language tag is
    ///     an error that makes the result unsuccessful.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PlainSourcesFrontMatter_ProblemsAreReportedLikeInAProject()
    {
        // Arrange: a block with a list as its root (line 2), and a block with a language that is not a tag
        MarkdownSource[] broken = [new("broken.md", "---\n- not\n- a map\n---\n# Heading\n\nText.\n")];
        MarkdownSource[] language = [new("language.md", "---\nlanguage: english\n---\n# Heading\n\nText.\n")];
        var compiler = new PrintMarkCompiler(new CompileOptions { CompressStreams = false });

        // Act
        var brokenBytes = compiler.Compile(broken, out var brokenResult);
        compiler.Compile(language, out var languageResult);

        // Assert: a warning at the file and line, and the heading is still the title
        var warning = Assert.Single(brokenResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal((DiagnosticSeverity.Warning, "broken.md", 2), (warning.Severity, warning.Source, warning.Line ?? 0));
        Assert.True(brokenResult.Success);
        using var pdf = PdfReadback.Open(brokenBytes);
        Assert.Equal("Heading", pdf.Document.Info.Title);

        // Assert: the language is an error
        var error = Assert.Single(languageResult.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("'english'", error.Message, StringComparison.Ordinal);
        Assert.False(languageResult.Success);
    }

    /// <summary>
    ///     Proves that an extra file of a project whose name is already used by an attached source is left out with a
    ///     warning, and that the other extra files are embedded.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_DuplicateAttachmentName_IsLeftOutWithWarning()
    {
        // Arrange
        const string Yaml = """
            printmark: 1
            files: [a.md]
            metadata: {title: P}
            attachments:
              sources: true
              files:
                - {path: a.md, name: a.md}
                - {path: a.md, name: copy/a.md}
            """;

        // Act
        using var pdf = Build(Yaml, "# A\n", out var result);

        // Assert
        Assert.Equal(["a.md", "copy/a.md"], pdf.Document.EmbeddedFiles.Select(f => f.Name).Order(StringComparer.Ordinal));
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("'a.md'", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a PDF/A level together with empty signature fields reports the error once and no PDF/A checker
    ///     findings: the file carries no PDF/A claim, so the checker findings (no identification, no output intent, no
    ///     schema) would only repeat the same refusal.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfAWithSignatureFields_ReportsTheErrorWithoutCheckerFindings()
    {
        // Arrange
        const string Yaml = """
            printmark: 1
            metadata: {title: P, date: 2026-01-01, approver: [{name: Person 1, role: Role}]}
            pdfa: a3u
            parts:
              - {id: a, files: [a.md]}
              - {id: sign, kind: signatories, signature-fields: true}
            """;

        // Act
        using var pdf = Build(Yaml, "# A\n", out var result);

        // Assert
        Assert.False(result.Success);
        var error = Assert.Single(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.SignatoryProblem, error.Code);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.PdfAFinding);
    }

    /// <summary>
    ///     Proves that loading a project rejects a missing scope, a missing path, and an empty list of files with
    ///     argument exceptions, and reports a problem of the content as a diagnostic instead of throwing.
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_InvalidArguments_ThrowArgumentExceptions()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(scratch.Path);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PrintMarkProject.Load(null!, "printmark.yaml", null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PrintMarkProject.Load(scope, null!, null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(scope, " ", null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PrintMarkProject.LoadFiles(null!, ["a.md"], null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PrintMarkProject.LoadFiles(scope, null!, null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PrintMarkProject.LoadFiles(scope, [], null, TestContext.Current.CancellationToken));
        var missing = PrintMarkProject.Load(scope, "missing.yaml", null, TestContext.Current.CancellationToken);
        Assert.True(missing.HasErrors);
        Assert.Empty(missing.InputFiles);
    }

    /// <summary>
    ///     Proves that the exact output file and the output folder cannot be combined, for the three ways to load a project,
    ///     and that an empty or white-space folder is refused: an <see cref="ArgumentException"/> that names the overrides,
    ///     before any file is read.
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_OutputAndOutputDirectory_AreRefused()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(scratch, "p/a.md", "x\n");
        var both = new ProjectOverrides { Output = "x.pdf", OutputDirectory = "out" };
        using var scope = Scope.Trusted(scratch.Path);

        // Act / Assert: both set
        var load = Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(scope, "p/printmark.yaml", both, TestContext.Current.CancellationToken));
        var loadHost = Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(scope, scope, "p/printmark.yaml", both, TestContext.Current.CancellationToken));
        var loadFiles = Assert.Throws<ArgumentException>(() => PrintMarkProject.LoadFiles(scope, ["p/a.md"], both, TestContext.Current.CancellationToken));
        Assert.All([load, loadHost, loadFiles], ex => Assert.Equal("overrides", ex.ParamName));

        // Act / Assert: an empty or white-space folder
        Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(scope, "p/printmark.yaml", new ProjectOverrides { OutputDirectory = "" }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PrintMarkProject.LoadFiles(scope, ["p/a.md"], new ProjectOverrides { OutputDirectory = "  " }, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a list of Markdown files is a project of one content part, that the overrides supply the title and
    ///     the metadata, and that the overrides keep their own copy of the values they are given.
    /// </summary>
    [Fact]
    public void PrintMarkProject_LoadFiles_MarkdownFilesOnly_AreOneDocumentWithTheOverrides()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# First\n\nOne.\n");
        Write(scratch, "b.md", "# Second\n\nTwo.\n");
        var meta = new Dictionary<string, string> { ["subject"] = "Override Subject" };
        var overrides = new ProjectOverrides { Title = "Override Title", Meta = meta, ThemeFiles = [] };
        meta["subject"] = "changed afterwards";
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.LoadFiles(scope, ["a.md", "b.md"], overrides, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler().Compile(project, out var result);

        // Assert
        Assert.False(project.HasErrors);
        Assert.Equal(["a.md", "b.md"], project.InputFiles);
        Assert.Null(project.ResolvedOutputPath);
        Assert.Equal("Override Subject", Assert.Single(overrides.Meta).Value);
        Assert.True(result.Success);
        using var document = PdfDocument.Open(bytes);
        Assert.Equal("Override Title", document.Info.Title);
        Assert.Equal("Override Subject", document.Info.Subject);
        Assert.Throws<ArgumentNullException>(() => new ProjectOverrides { Meta = null! });
    }

    /// <summary>
    ///     Proves that one loaded project can be compiled by many threads at once, with figures (pictures, SVG as vectors and
    ///     as pixels, and a Mermaid, a Vega-Lite and a PlantUML diagram) and the images of theme layers (one written literally,
    ///     one read when the page is laid out), and that every compilation gives the bytes of a compilation that nothing ran
    ///     beside, with no exception and no diagnostic that a compilation alone does not give.
    /// </summary>
    /// <param name="kind">The kind of scope that the project is loaded through: <c>trusted</c> (diagrams are vectors) or <c>contained</c> (pixels).</param>
    [Theory]
    [InlineData("trusted")]
    [InlineData("contained")]
    public void PrintMarkCompiler_CompileProject_ConcurrentCompilesOfOneProject_GiveIdenticalBytes(string kind)
    {
        // Arrange: a folder with everything that the document draws, and two projects loaded from it (the compilations of
        // the first one start with no picture cached, which is when caches are written)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string chart = "{\"data\":{\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}";
        Write(scratch, "a.md", string.Join(
            "\n\n",
            "# Figures",
            "![A photo](photo.png)",
            "![A vector picture](shapes.svg)",
            "![A pixel picture](pattern.svg)",
            "```mermaid {caption=\"Flow\"}\nflowchart LR\n  A[Start] --> B{Check}\n  B -->|yes| C(Done)\n```",
            "```vega-lite {caption=\"Sales\"}\n" + chart + "\n```",
            "```plantuml {caption=\"Talk\"}\n@start" + "uml\nAlice -> Bob: Hello\n@end" + "uml\n```",
            "![The photo again](photo.png)\n"));
        scratch.Write("photo.png", TestImages.Png(40, 20));
        scratch.Write("logo.png", TestImages.Png(10, 10));
        scratch.Write("tall.png", TestImages.Png(20, 40));
        Write(scratch, "shapes.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#2060c0\"/><circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/></svg>");
        Write(scratch, "pattern.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><pattern id=\"g\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#2060c0\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/></svg>");
        Write(
            scratch,
            "t.yaml",
            "printmark-theme: 1\nconstants: {logo: tall}\npage-templates:\n  default:\n    layers:\n"
            + "      - {id: fixed, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n"
            + "      - {id: named, kind: image, src: \"{theme.logo}.png\", fit: contain, box: {left: 72, top: 20, width: 40, height: 40}}\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\nmetadata: {title: Guide}\n");
        using var scope = kind == "contained" ? Scope.Contained(scratch.Path, [scratch.Path], LinkMode.Within) : Scope.Trusted(scratch.Path);
        var options = new CompileOptions { CompressStreams = false, CreationDate = Date };
        var alone = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var shared = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(alone.HasErrors, string.Join("; ", alone.Diagnostics.Select(d => d.Message)));
        var expected = new PrintMarkCompiler(options).Compile(alone, out var expectedResult);

        // Act: compile the other project from many threads at once
        var compiler = new PrintMarkCompiler(options);
        var results = new byte[24][];
        var diagnostics = new IReadOnlyList<Diagnostic>[results.Length];
        Parallel.For(
            0,
            results.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 12 },
            i =>
            {
                results[i] = compiler.Compile(shared, out var result);
                diagnostics[i] = result.Diagnostics;
            });

        // Assert: the same bytes and the same diagnostics as the compilation that ran alone, and the document has what it draws
        Assert.All(results, bytes => Assert.Equal(expected, bytes));
        Assert.All(diagnostics, found => Assert.Equal(expectedResult.Diagnostics.Select(d => (d.Code, d.Message)), found.Select(d => (d.Code, d.Message))));
        Assert.DoesNotContain(expectedResult.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        using var pdf = PdfReadback.Open(expected);
        Assert.True(pdf.PageCount >= 1);
        Assert.True(pdf.Raw.Split("/Subtype /Image", StringSplitOptions.None).Length > 3, "the pictures and the layer images are images of the file");
    }
}
