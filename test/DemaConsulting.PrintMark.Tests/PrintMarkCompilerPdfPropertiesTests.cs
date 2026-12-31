using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Compiler unit that concern the templates of the PDF information beyond the title
///     (<c>pdf-author</c>, <c>pdf-subject</c>, and <c>pdf-keywords</c>): an author that is not a signer, the expansion like
///     <c>pdf-title</c>, the information dictionary and the XMP metadata that agree, the fallback to the metadata keys
///     (byte for byte the same file), and the options that win over a template.
/// </summary>
public class PrintMarkCompilerPdfPropertiesTests
{
    /// <summary>
    ///     A project with a body and a signatories part, so that the signers of the document are printed.
    /// </summary>
    private const string SignedProject = "printmark: 1\nparts: [{id: body, files: [a.md]}, {id: sign, kind: signatories}]\n";

    private static PdfReadback Build(string project, string theme, out CompileResult result, CompileOptions? options = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\ntext\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), project);
        if (theme.Length > 0)
        {
            File.WriteAllText(Path.Join(scratch.Path, "t.theme.yaml"), "printmark-theme: 1\n" + theme);
        }

        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        var bytes = new PrintMarkCompiler(options ?? new CompileOptions { CompressStreams = false }).Compile(loaded, out result);
        return PdfReadback.Open(bytes);
    }

    private static PdfReadback Build(string project, out CompileResult result, CompileOptions? options = null) =>
        Build(project, string.Empty, out result, options);

    /// <summary>
    ///     Proves the first case of the issue: a document with no <c>author</c> and a <c>pdf-author</c> has that author in
    ///     the information dictionary and in the XMP metadata, and the template does not make a signer of it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfAuthorWithoutAuthor_IsInfoAndXmpAndNotASigner()
    {
        // Arrange
        const string Yaml = SignedProject + "metadata:\n  title: Report\n  pdf-author: \"Example Co\"\n  approver: [{name: Bob Boss}]\n";

        // Act
        using var pdf = Build(Yaml, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("Example Co", pdf.Document.Info.Author);
        Assert.Equal(["Example Co"], pdf.Document.GetXmpInfo()?.Creators);
        Assert.Contains("Bob Boss", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Example Co", pdf.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info && d.Code != DiagnosticCodes.NoDocumentDate);
    }

    /// <summary>
    ///     Proves the second case of the issue: with an <c>author</c> list, <c>pdf-author</c> wins for the PDF and the
    ///     signers are unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfAuthorWithAuthorList_WinsForThePdfAndLeavesTheSigners()
    {
        // Arrange
        const string Yaml = SignedProject + "metadata:\n  title: Report\n  pdf-author: \"Example Co\"\n  author: [{name: Ann Author}]\n  approver: [{name: Bob Boss}]\n";
        const string Plain = SignedProject + "metadata:\n  title: Report\n  author: [{name: Ann Author}]\n  approver: [{name: Bob Boss}]\n";

        // Act
        using var pdf = Build(Yaml, out _);
        using var plain = Build(Plain, out _);

        // Assert: the information and the XMP metadata are the template, the pages are those of the same document without it
        Assert.Equal("Example Co", pdf.Document.Info.Author);
        Assert.Equal(["Example Co"], pdf.Document.GetXmpInfo()?.Creators);
        Assert.Equal("Ann Author", plain.Document.Info.Author);
        Assert.Equal(plain.AllText, pdf.AllText);
        Assert.Contains("Ann Author", pdf.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>pdf-subject</c> and <c>pdf-keywords</c> are expanded like <c>pdf-title</c> and replace the
    ///     <c>subject</c> (and <c>description</c>) and the <c>keywords</c> of the metadata in the information dictionary and in
    ///     the XMP metadata: the keywords are split at the commas and trimmed, and a list expands to its values.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfSubjectAndKeywords_AreInfoAndXmp()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: Plan\n  docnumber: D-1\n  subject: Old subject\n  keywords: [old]\n  tags: [x, y]\n"
            + "  pdf-subject: \"{docnumber}: {title}\"\n  pdf-keywords: \"{docnumber},  alpha ,, {tags}\"\n";

        // Act
        using var pdf = Build(Yaml, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("D-1: Plan", pdf.Document.Info.Subject);
        Assert.Equal("D-1: Plan", pdf.Document.GetXmpInfo()?.Description);
        Assert.Equal("D-1, alpha, x, y", pdf.Document.Info.Keywords);
        Assert.Equal("D-1, alpha, x, y", pdf.Document.GetXmpInfo()?.Keywords);
    }

    /// <summary>
    ///     Proves that a template that is absent, deliberately empty (<c>none</c>), or expands to nothing leaves the
    ///     information as the metadata gives it: the file is byte for byte the file of the same document without the keys, and
    ///     a template that expands to nothing is a PM0015 note (a warning when strict) that says so.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_EmptyOrAbsentTemplates_FallBackToTheMetadataByteForByte()
    {
        // Arrange
        const string Base = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: Plan\n  author: [{name: Ann Author}]\n  subject: The subject\n  keywords: [one, two]\n";
        const string None = Base + "  pdf-author: none\n  pdf-subject: none\n  pdf-keywords: none\n";
        const string Nothing = Base + "  pdf-author: \"{nothing}\"\n  pdf-subject: \"{nothing}\"\n  pdf-keywords: \"{nothing}, ,\"\n";

        // Act
        using var absent = Build(Base, out _);
        using var deliberate = Build(None, out var noneResult);
        using var empty = Build(Nothing, out var emptyResult);

        // Assert: the same bytes, and the information of the metadata
        Assert.Equal(absent.Raw, deliberate.Raw);
        Assert.Equal(absent.Raw, empty.Raw);
        Assert.Equal(("Ann Author", "The subject", "one, two"), (absent.Document.Info.Author, absent.Document.Info.Subject, absent.Document.Info.Keywords));
        Assert.DoesNotContain(noneResult.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);

        // Assert: the template that expands to nothing is a note for each property, and the build succeeds
        Assert.True(emptyResult.Success);
        var notes = emptyResult.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("template", StringComparison.Ordinal) && d.Message.Contains("expands to nothing", StringComparison.Ordinal)).ToList();
        Assert.Equal(["author", "subject", "keywords"], notes.Select(d => d.Message.Split('\'')[1].Replace("pdf-", string.Empty, StringComparison.Ordinal)));
        Assert.All(notes, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
    }

    /// <summary>
    ///     Proves that the templates follow the rules of <c>pdf-title</c>: a missing field is PM0015 (information; a warning
    ///     when the project is strict, which still builds) at the metadata source of the document itself (here the project
    ///     file at line 1, since no front matter exists; never the shared <c>metadata</c> key), and a late field such as
    ///     <c>{page}</c> is a PM0016 error of the project, which leaves the property as the metadata gives it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfAuthorBadFields_AreReportedAsInPdfTitle()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\ntext\n");
        File.WriteAllText(Path.Join(scratch.Path, "lenient.yaml"), "printmark: 1\nfiles: [a.md]\nmetadata: {title: T, pdf-author: \"{who} Co\"}\n");
        File.WriteAllText(Path.Join(scratch.Path, "strict.yaml"), "printmark: 1\nstrict: true\nfiles: [a.md]\nmetadata: {title: T, pdf-author: \"{who} Co\"}\n");
        File.WriteAllText(Path.Join(scratch.Path, "late.yaml"), "printmark: 1\nfiles: [a.md]\nmetadata: {title: T, author: A, pdf-keywords: \"{title} {page}\"}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var lenient = PrintMarkProject.Load(scope, "lenient.yaml", null, TestContext.Current.CancellationToken);
        var strict = PrintMarkProject.Load(scope, "strict.yaml", null, TestContext.Current.CancellationToken);
        var late = PrintMarkProject.Load(scope, "late.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        var note = Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("{who}", StringComparison.Ordinal));
        Assert.Equal((DiagnosticSeverity.Info, 1), (note.Severity, note.Line));
        Assert.EndsWith("lenient.yaml", note.Source, StringComparison.Ordinal);
        Assert.False(lenient.HasErrors);
        Assert.Equal("Co", lenient.Info.PdfAuthor);
        Assert.Contains(strict.Diagnostics, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Warning });
        Assert.False(strict.HasErrors);
        Assert.Contains(late.Diagnostics, d => d is { Code: DiagnosticCodes.BadField, Severity: DiagnosticSeverity.Error });
        Assert.True(late.HasErrors);
        Assert.Null(late.Info.PdfKeywords);
        Assert.Equal("A", late.Info.Author);
    }

    /// <summary>
    ///     Proves that the options of the compiler win over the templates (and the metadata): the author, the subject, and
    ///     the keywords of <see cref="CompileOptions"/> are the PDF information of a project, and of plain sources, whose
    ///     templates are then not expanded (so they report nothing).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_OptionsWinOverThePdfTemplates()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: Plan\n  pdf-author: \"Template Co\"\n  pdf-subject: \"Template subject\"\n  pdf-keywords: \"t1, t2\"\n";
        var options = new CompileOptions { CompressStreams = false, Author = "Option Author", Subject = "Option subject", Keywords = ["o1"] };
        MarkdownSource[] sources = [new MarkdownSource("a.md", "---\ntitle: Plan\npdf-author: \"{missing} Co\"\npdf-subject: \"Template subject\"\npdf-keywords: \"t1, t2\"\n---\n\n# Intro\n\ntext\n")];

        // Act
        using var project = Build(Yaml, out _, options);
        var plainBytes = new PrintMarkCompiler(options).Compile(sources, out var plainResult);
        using var plain = PdfReadback.Open(plainBytes);
        var templateBytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(sources, out var templateResult);
        using var template = PdfReadback.Open(templateBytes);

        // Assert: a project and plain sources
        Assert.Equal(("Option Author", "Option subject", "o1"), (project.Document.Info.Author, project.Document.Info.Subject, project.Document.Info.Keywords));
        Assert.Equal(("Option Author", "Option subject", "o1"), (plain.Document.Info.Author, plain.Document.Info.Subject, plain.Document.Info.Keywords));
        Assert.Equal(["Option Author"], plain.Document.GetXmpInfo()?.Creators);
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);

        // Assert: without options, plain sources use the templates (and report the missing field)
        Assert.Equal(("Co", "Template subject", "t1, t2"), (template.Document.Info.Author, template.Document.Info.Subject, template.Document.Info.Keywords));
        Assert.Contains(templateResult.Diagnostics, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Info } && d.Message.Contains("{missing}", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a template reads the constants of the theme and the names of a list of authors
    ///     (<c>{author.*.name}</c>), and that a project and plain sources agree on the front matter of a document.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_PdfAuthorReadsConstantsAndAuthorNames()
    {
        // Arrange
        const string Yaml = "printmark: 1\ntheme: [t.theme.yaml]\nfiles: [a.md]\nmetadata:\n  title: Plan\n  author: [{name: Ann Author, role: Lead}, {name: Bob Boss, role: Reviewer}]\n"
            + "  pdf-author: \"{author.*.name} for {theme.company}\"\n";

        // Act
        using var pdf = Build(Yaml, "constants: {company: Acme}\n", out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("Ann Author, Bob Boss for Acme", pdf.Document.Info.Author);
        Assert.Equal(["Ann Author, Bob Boss for Acme"], pdf.Document.GetXmpInfo()?.Creators);
    }

    /// <summary>
    ///     Proves that the information dictionary and the XMP metadata agree for a PDF/A-3 file when the author, the subject,
    ///     and the keywords are templates with XML special characters, accents, and CJK letters, and that the PDF/A and
    ///     accessibility checks pass.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkCompiler_CompileProject_PdfPropertiesWithXmlAndNonAsciiCharacters_InfoAndXmpAgree(PdfALevel level)
    {
        // Arrange
        const string Author = "R&D <Team> Caf\u00e9 \u65e5\u672c";
        const string Subject = "\"Q1\" & 'final' <plan>";
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: Plan\n  date: 2026-11-30\n"
            + "  pdf-author: \"R&D <Team> Caf\u00e9 \u65e5\u672c\"\n  pdf-subject: \"\\\"Q1\\\" & 'final' <plan>\"\n  pdf-keywords: \"a&b, <c>\"\n";

        // Act
        using var pdf = Build(Yaml, out var result, new CompileOptions { CompressStreams = false, PdfA = level });

        // Assert
        Assert.True(result.Success);
        var xmp = pdf.Document.GetXmpInfo();
        Assert.Equal((Author, Subject, "a&b, <c>"), (pdf.Document.Info.Author, pdf.Document.Info.Subject, pdf.Document.Info.Keywords));
        Assert.Equal([Author], xmp?.Creators);
        Assert.Equal((Subject, "a&b, <c>"), (xmp?.Description, xmp?.Keywords));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that plain sources read the templates from their front matter, so that a Markdown file compiled alone has
    ///     the same author as in a project.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PlainSourcesFrontMatterPdfAuthor_IsTheAuthor()
    {
        // Arrange
        MarkdownSource[] sources = [new MarkdownSource("a.md", "---\ntitle: Plan\nauthor: Ann Author\npdf-author: Example Co\n---\n\n# Intro\n\ntext\n")];

        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(sources, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("Example Co", pdf.Document.Info.Author);
        Assert.Equal(["Example Co"], pdf.Document.GetXmpInfo()?.Creators);
    }
}
