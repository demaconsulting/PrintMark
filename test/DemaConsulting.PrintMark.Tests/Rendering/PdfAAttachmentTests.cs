using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Rendering;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     System tests for PDF/A-3 identification and for embedded files (attachments): the identification and the checker
///     results, the fixed dates that keep the output reproducible, the embedded Markdown sources and project files with
///     their media type, relationship, and checksum, and the settings of a project and of the options.
/// </summary>
public class PdfAAttachmentTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    private static MarkdownSource[] Sources() =>
        [new("docs/a.md", "# Alpha\n\nAlpha text with a [link](https://example.com).\n"), new("docs/b.md", "# Beta\n\nBeta \u00E9\u00E8 text.\n")];

    private static byte[] Compile(CompileOptions options, out CompileResult result) =>
        new PrintMarkCompiler(options).Compile(Sources(), out result);

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static byte[] BuildProject(ScratchDirectory scratch, string yaml, out CompileResult result, CompileOptions? options = null)
    {
        Write(scratch, "printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options ?? new CompileOptions { CompressStreams = false }).Compile(loaded, out result);
    }

    /// <summary>
    ///     Proves that each level identifies the file as PDF/A-3 with its conformance letter, keeps the PDF/UA identification,
    ///     passes both checkers, and keeps the producer and the dates that were given.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, "A")]
    [InlineData(PdfALevel.A3b, "B")]
    [InlineData(PdfALevel.A3u, "U")]
    public void PdfRenderer_Render_PdfALevel_IdentifiesTheFileAndPassesTheCheckers(PdfALevel level, string letter)
    {
        // Act
        var bytes = Compile(new CompileOptions { PdfA = level, CreationDate = Date, CompressStreams = false, Title = "Doc" }, out var result);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var claim = pdf.Document.GetXmpInfo()?.PdfA;
        Assert.Equal((3, letter), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        Assert.Matches(new Regex("pdfaid:part[^0-9]{1,4}3", RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Matches(new Regex("pdfaid:conformance[^A-Z]{1,4}" + letter, RegexOptions.None, TimeSpan.FromSeconds(5)), pdf.Raw);
        Assert.Contains("pdfuaid", pdf.Raw, StringComparison.Ordinal);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(PdfRenderer.Producer, pdf.Document.Info.Producer);
        Assert.Equal(PdfRenderer.Producer, pdf.Document.GetXmpInfo()?.Producer);
        Assert.Equal(Date, pdf.Document.Info.CreationDate);
        Assert.Equal(Date, pdf.Document.Info.ModificationDate);
    }

    /// <summary>
    ///     Proves that without the option the file carries no PDF/A identification, no attachment, and no change of output.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_PdfADefault_LeavesTheOutputAsItWas()
    {
        // Act
        var plain = Compile(new CompileOptions { CompressStreams = false }, out _);
        var none = Compile(new CompileOptions { CompressStreams = false, PdfA = PdfALevel.None, AttachSources = false }, out _);

        // Assert
        Assert.Equal(plain, none);
        using var pdf = PdfReadback.Open(plain);
        Assert.Null(pdf.Document.GetXmpInfo()?.PdfA);
        Assert.Empty(pdf.Document.EmbeddedFiles);
        Assert.DoesNotContain("pdfaid", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output with PDF/A and attachments is reproducible, compressed or not, with no date given (the
    ///     epoch fallback with an Info) and with one.
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PdfRenderer_Render_PdfAWithAttachments_IsByteIdenticalOnTwoCompiles(bool compress, bool withDate)
    {
        // Arrange
        var options = new CompileOptions
        {
            PdfA = PdfALevel.A3u,
            AttachSources = true,
            CompressStreams = compress,
            CreationDate = withDate ? Date : null
        };

        // Act
        var first = Compile(options, out var result);
        var second = Compile(options, out _);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(!withDate, result.Diagnostics.Any(d => d.Code == DiagnosticCodes.NoDocumentDate && d.Severity == DiagnosticSeverity.Info));
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(withDate ? Date : DateTimeOffset.UnixEpoch, pdf.Document.Info.CreationDate);
    }

    /// <summary>
    ///     Proves that the sources are embedded with their path as name, the Markdown media type, the relationship Source, the
    ///     fixed date, a valid checksum, and the exact text as UTF-8 without a byte-order mark.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_AttachmentsSources_AreEmbeddedAsAssociatedFiles()
    {
        // Arrange
        var sources = Sources();

        // Act
        var bytes = Compile(new CompileOptions { AttachSources = true, CreationDate = Date }, out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var files = pdf.Document.EmbeddedFiles.ToList();
        Assert.Equal(["a.md", "b.md"], files.Select(f => f.Name));
        for (var i = 0; i < files.Count; i++)
        {
            Assert.Equal("text/markdown", files[i].MediaType);
            Assert.Equal("Source", files[i].Relationship?.ToString());
            Assert.Equal(Date, files[i].CreationDate);
            Assert.Equal(Date, files[i].ModificationDate);
            Assert.True(files[i].VerifyCheckSum());
            Assert.Equal(new UTF8Encoding(false).GetBytes(sources[i].Text), files[i].GetBytes().ToArray());
        }

        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a project switches the features on with <c>pdfa</c> and <c>attachments</c>, takes the date from its
    ///     metadata, embeds the project and theme files and extra files with their overrides, and that the options win over the project.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_AttachmentsProject_EmbedsSourcesProjectFilesAndExtraFiles()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\ntext\n");
        Write(scratch, "t.theme.yaml", "printmark-theme: 1\nname: T\n");
        Write(scratch, "data/results.csv", "a,b\n1,2\n");
        const string Yaml = """
            printmark: 1
            metadata: {title: P, date: 2026-11-30}
            theme: [t.theme.yaml]
            pdfa: a3b
            attachments:
              sources: true
              project-files: true
              files:
                - data/results.csv
                - {path: a.md, name: extra/readme.md, description: A copy, media-type: text/plain, relationship: supplement}
            parts: [{id: a, files: [a.md]}]
            """;

        // Act
        var bytes = BuildProject(scratch, Yaml, out var result);
        var off = BuildProject(scratch, Yaml, out _, new CompileOptions { PdfA = PdfALevel.None, AttachSources = false, CompressStreams = false });

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var files = pdf.Document.EmbeddedFiles.ToDictionary(f => f.Name!);
        Assert.Equal(["a.md", "data/results.csv", "extra/readme.md", "printmark.yaml", "t.theme.yaml"], files.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Source", files["a.md"].Relationship?.ToString());
        Assert.Equal("Source", files["printmark.yaml"].Relationship?.ToString());
        Assert.Equal("application/yaml", files["t.theme.yaml"].MediaType);
        Assert.Equal("text/csv", files["data/results.csv"].MediaType);
        Assert.Equal("Supplement", files["data/results.csv"].Relationship?.ToString());
        Assert.Equal("text/plain", files["extra/readme.md"].MediaType);
        Assert.Equal("A copy", files["extra/readme.md"].Description);
        Assert.All(files.Values, f => Assert.Equal(Date, f.ModificationDate));
        Assert.Equal((3, "B"), (pdf.Document.GetXmpInfo()?.PdfA?.Part ?? 0, pdf.Document.GetXmpInfo()?.PdfA?.Conformance));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        using var plain = PdfReadback.Open(off);
        Assert.Null(plain.Document.GetXmpInfo()?.PdfA);
        Assert.DoesNotContain(plain.Document.EmbeddedFiles, f => f.Name == "a.md");
    }

    /// <summary>
    ///     Proves that a missing attachment file and a bad value are reported when the project is loaded, not thrown.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_AttachmentsProject_ProblemsAreReported()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n");
        Write(scratch, "printmark.yaml", "printmark: 1\n" + "pdfa: a4\nattachments: {relationship: owner, files: [missing.bin]}\nparts: [{id: a, files: [a.md]}]\n");
        Write(scratch, "second.yaml", "printmark: 1\nattachments: {files: [missing.bin]}\nparts: [{id: a, files: [a.md]}]\n");

        // Act
        using var scope = Scope.Trusted(scratch.Path);
        var bad = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var missing = PrintMarkProject.Load(scope, "second.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(bad.Diagnostics, d => d.Message.Contains("'pdfa' must be none, a3a, a3b, or a3u", StringComparison.Ordinal));
        Assert.Contains(bad.Diagnostics, d => d.Message.Contains("'relationship' must be", StringComparison.Ordinal));
        Assert.True(missing.HasErrors);
        Assert.Contains(missing.Diagnostics, d => d.Message.Contains("missing.bin", StringComparison.Ordinal) && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that the PDF/A check reports a file without the identification as findings with the PDF/A code: a warning,
    ///     and an error in a strict project.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CheckPdfA_Findings_AreWarningsOrErrorsWhenStrict()
    {
        // Arrange: a plain PDF file with no PDF/A identification
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        var bad = document.ToArray();

        // Act
        var lenient = PrintMarkCompiler.CheckPdfA(bad, false);
        var strict = PrintMarkCompiler.CheckPdfA(bad, true);
        var good = PrintMarkCompiler.CheckPdfA(Compile(new CompileOptions { PdfA = PdfALevel.A3u, CreationDate = Date }, out _), true);

        // Assert
        Assert.NotEmpty(lenient);
        Assert.All(lenient, d => Assert.Equal((DiagnosticSeverity.Warning, "PM0034"), (d.Severity, d.Code)));
        Assert.All(strict, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.StartsWith("PDF/A check:", lenient[0].Message, StringComparison.Ordinal);
        Assert.Empty(good);
        Assert.Throws<ArgumentNullException>(() => PrintMarkCompiler.CheckPdfA(null!, false));
    }
}
