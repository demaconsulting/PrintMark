using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the in-memory attachments of the Compiler unit (<see cref="CompileOptions.Attachments"/>): what is
///     embedded and how it is described, the order and the first-name-wins rule against the sources, the files of a
///     project, and the list itself, the diagnostic PM0058 for an entry that cannot be embedded, the document date, and the
///     identical bytes for identical input.
/// </summary>
public class PrintMarkCompilerAttachmentTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    private static readonly MarkdownSource[] Sources = [new("docs/a.md", "# Alpha\n\nAlpha text.\n")];

    private static CompileOptions Options(params AttachmentSource[] attachments) =>
        new() { Attachments = attachments, CreationDate = Date, CompressStreams = false };

    private static byte[] Compile(CompileOptions options, out CompileResult result, MarkdownSource[]? sources = null) =>
        new PrintMarkCompiler(options).Compile(sources ?? Sources, out result);

    private static byte[] Json(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>
    ///     Reads the names of the associated files in the order of the <c>/AF</c> array of the catalog, which is the order
    ///     that they were embedded in (the name tree and <c>EmbeddedFiles</c> are sorted by name). The file is written
    ///     without compressed streams, so its objects can be read as text; the names are plain ASCII.
    /// </summary>
    private static List<string> AssociatedFileOrder(PdfReadback pdf)
    {
        var raw = pdf.Raw;
        var array = Regex.Match(raw, @"/AF\s*\[([^\]]*)\]", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.True(array.Success, "The catalog has no /AF array.");
        return Regex.Matches(array.Groups[1].Value, @"(\d+) 0 R", RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(reference => Regex.Match(raw, $@"\n{reference.Groups[1].Value} 0 obj\s*<<[^\n]*?/UF \(([^)]*)\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups[1].Value)
            .ToList();
    }

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Compiles a project that a scratch folder holds, with the options of the host.
    /// </summary>
    private static byte[] CompileProject(ScratchDirectory scratch, string yaml, CompileOptions options, out CompileResult result)
    {
        Write(scratch, "printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(options).Compile(project, out result);
    }

    /// <summary>
    ///     Proves that each entry is embedded with its name, media type, description, relationship, and bytes (every
    ///     relationship, a name with non-ASCII characters, empty content, and binary content with a NUL byte), with a valid
    ///     checksum and the document date as creation and modification date.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_EmbedsEachWithNameMediaTypeDescriptionRelationshipAndBytes()
    {
        // Arrange: one entry per relationship, plus the odd contents
        byte[] binary = [0, 1, 2, 0, 255, 0];
        AttachmentSource[] list =
        [
            new("rel/unspecified.bin", binary) { Relationship = AttachmentRelationship.Unspecified, Description = "Unspecified one" },
            new("rel/source.txt", Json("source")) { Relationship = AttachmentRelationship.Source, MediaType = "text/plain" },
            new("rel/data.json", Json("{\"id\": 42}")) { Relationship = AttachmentRelationship.Data, MediaType = "application/json", Description = "Data" },
            new("rel/alternative.xml", Json("<a/>")) { Relationship = AttachmentRelationship.Alternative },
            new("rel/supplement.csv", Json("a,b\n")),
            new("data/\u00E9\u00E8.json", Json("{}")),
            new("empty.json", ReadOnlyMemory<byte>.Empty),
        ];

        // Act
        var bytes = Compile(Options(list), out var result);

        // Assert
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        var files = pdf.Document.EmbeddedFiles.ToDictionary(f => f.Name!);
        Assert.Equal(list.Length, files.Count);
        foreach (var source in list)
        {
            var file = files[source.Name];
            Assert.Equal(source.Content.ToArray(), file.GetBytes().ToArray());
            Assert.True(file.VerifyCheckSum());
            Assert.Equal(source.Relationship.ToString(), file.Relationship?.ToString());
            Assert.Equal(source.Description, file.Description);
            Assert.Equal(Date, file.CreationDate);
            Assert.Equal(Date, file.ModificationDate);
        }

        Assert.Equal("application/json", files["rel/data.json"].MediaType);
        Assert.Equal("Supplement", files["rel/supplement.csv"].Relationship?.ToString());
        Assert.Equal("Data", files["rel/data.json"].Relationship?.ToString());
    }

    /// <summary>
    ///     Proves that a missing media type is taken from the extension of the name, as for a file of a project, and that an
    ///     unknown extension gives <c>application/octet-stream</c>.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_MediaTypeFromTheExtensionWhenNotGiven()
    {
        // Act
        var bytes = Compile(Options(new AttachmentSource("record.json", Json("{}")), new AttachmentSource("blob.qqq", Json("x"))), out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        var files = pdf.Document.EmbeddedFiles.ToDictionary(f => f.Name!);
        Assert.Equal("application/json", files["record.json"].MediaType);
        Assert.Equal("application/octet-stream", files["blob.qqq"].MediaType);
    }

    /// <summary>
    ///     Proves that a media type is written in lower case, so the bytes do not depend on how the host spelled it.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_MediaTypeIsWrittenInLowerCase()
    {
        // Arrange
        var mixed = Compile(Options(new AttachmentSource("r.json", Json("{}")) { MediaType = "Application/JSON" }), out _);
        var lower = Compile(Options(new AttachmentSource("r.json", Json("{}")) { MediaType = "application/json" }), out _);

        // Assert: the same bytes, and the lower case type
        Assert.Equal(lower, mixed);
        using var pdf = PdfReadback.Open(mixed);
        Assert.Equal("application/json", pdf.Document.EmbeddedFiles.Single().MediaType);
    }

    /// <summary>
    ///     Proves that an invalid media type leaves the entry out with PM0058 (an error, with the name as the source), and
    ///     that the other attachments and the PDF file are still produced.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("json")]
    [InlineData("text/plain; charset=utf-8")]
    public void PrintMarkCompiler_Compile_Attachments_InvalidMediaType_LeftOutWithPM0058AndTheOthersAreEmbedded(string mediaType)
    {
        // Arrange
        var bad = new AttachmentSource("bad.json", Json("{}")) { MediaType = mediaType };
        var good = new AttachmentSource("good.json", Json("{}"));

        // Act
        var bytes = Compile(Options(bad, good), out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AttachmentProblem);
        Assert.Equal((DiagnosticSeverity.Error, "bad.json"), (problem.Severity, problem.Source));
        Assert.Contains("media type", problem.Message, StringComparison.Ordinal);
        Assert.False(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(["good.json"], pdf.Document.EmbeddedFiles.Select(f => f.Name));
        Assert.Equal(1, pdf.PageCount);
    }

    /// <summary>
    ///     Proves that a name that is not a relative path of names (rooted, a drive, a <c>.</c> or <c>..</c> part, an empty
    ///     part, a colon, or a control character) leaves the entry out with PM0058.
    /// </summary>
    [Theory]
    [InlineData("/etc/record.json")]
    [InlineData("\\share\\record.json")]
    [InlineData("C:/record.json")]
    [InlineData("../record.json")]
    [InlineData("a/../record.json")]
    [InlineData("./record.json")]
    [InlineData("a//record.json")]
    [InlineData("dir/")]
    [InlineData("rec:ord.json")]
    [InlineData("rec\u0001ord.json")]
    public void PrintMarkCompiler_Compile_Attachments_InvalidName_LeftOutWithPM0058(string name)
    {
        // Act
        var bytes = Compile(Options(new AttachmentSource(name, Json("{}")), new AttachmentSource("good.json", Json("{}"))), out var result);

        // Assert: the name as given is the source of the diagnostic
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AttachmentProblem);
        Assert.Equal(name, problem.Source);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(["good.json"], pdf.Document.EmbeddedFiles.Select(f => f.Name));
    }

    /// <summary>
    ///     Proves that a backslash in a name is written as a slash, as it is for a name in a project, so the name does not
    ///     depend on the operating system of the host.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_BackslashInName_BecomesASlash()
    {
        // Act
        var bytes = Compile(Options(new AttachmentSource("a\\b.json", Json("{}"))), out var result);

        // Assert
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(["a/b.json"], pdf.Document.EmbeddedFiles.Select(f => f.Name));
    }

    /// <summary>
    ///     Proves that a second entry with the name of an earlier entry is left out with PM0058 that says what holds the
    ///     name, and that the first one keeps its content (a backslash spelling of the same name is the same name).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_DuplicateNameInTheList_TheSecondIsLeftOut()
    {
        // Arrange
        var first = new AttachmentSource("a/r.json", Json("first"));
        var second = new AttachmentSource("a\\r.json", Json("second"));

        // Act
        var bytes = Compile(Options(first, second), out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AttachmentProblem);
        Assert.Contains("earlier entry", problem.Message, StringComparison.Ordinal);
        Assert.Equal("a\\r.json", problem.Source);
        using var pdf = PdfReadback.Open(bytes);
        var file = Assert.Single(pdf.Document.EmbeddedFiles);
        Assert.Equal(Json("first"), file.GetBytes().ToArray());
    }

    /// <summary>
    ///     Proves that an entry with the name of a Markdown source that is attached is left out with PM0058, so the source
    ///     keeps the name.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_DuplicateOfASource_TheSourceKeepsTheName()
    {
        // Arrange: the name that the source gets is its file name, as it is the only source
        var options = new CompileOptions { AttachSources = true, CreationDate = Date, CompressStreams = false, Attachments = [new AttachmentSource("a.md", Json("mine"))] };

        // Act
        var bytes = Compile(options, out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AttachmentProblem);
        Assert.Contains("Markdown source", problem.Message, StringComparison.Ordinal);
        using var pdf = PdfReadback.Open(bytes);
        var file = Assert.Single(pdf.Document.EmbeddedFiles);
        Assert.Equal(new UTF8Encoding(false).GetBytes(Sources[0].Text), file.GetBytes().ToArray());
    }

    /// <summary>
    ///     Proves that an entry with the name of a file of the project is left out with PM0058, so the project keeps the
    ///     name, and that the entries with other names are embedded after the files of the project.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_DuplicateOfAProjectAttachment_TheProjectKeepsTheName()
    {
        // Arrange: a project that attaches a CSV file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n");
        Write(scratch, "data.csv", "1,2\n");
        const string Yaml = "printmark: 1\nmetadata: {date: 2026-11-30}\nattachments: {files: [data.csv]}\nparts: [{id: a, files: [a.md]}]\n";

        // Act
        var bytes = CompileProject(scratch, Yaml, Options(new AttachmentSource("data.csv", Json("host")), new AttachmentSource("extra.json", Json("{}"))), out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AttachmentProblem);
        Assert.Contains("file of the project", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        using var pdf = PdfReadback.Open(bytes);
        var files = pdf.Document.EmbeddedFiles.ToDictionary(f => f.Name!);
        Assert.Equal(["data.csv", "extra.json"], files.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("1,2\n", Encoding.UTF8.GetString(files["data.csv"].GetBytes().ToArray()));
    }

    /// <summary>
    ///     Proves the order that the file gets its attachments in: the sources, the files of the project, the list, with no
    ///     sorting, read back from the list of associated files of the catalog.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_Order_SourcesThenProjectThenList()
    {
        // Arrange: a project that attaches its source and one file, and a list whose names sort before and after
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "m.md", "# M\n");
        Write(scratch, "n.csv", "1\n");
        const string Yaml = "printmark: 1\nmetadata: {date: 2026-11-30}\nattachments: {sources: true, files: [n.csv]}\nparts: [{id: a, files: [m.md]}]\n";

        // Act
        var bytes = CompileProject(scratch, Yaml, Options(new AttachmentSource("z.json", Json("{}")), new AttachmentSource("a.json", Json("{}"))), out _);

        // Assert: the order of the /AF array of the catalog is the embedding order (the name tree of the file is sorted)
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(["m.md", "n.csv", "z.json", "a.json"], AssociatedFileOrder(pdf));
    }

    /// <summary>
    ///     Proves that <see cref="CompileOptions.AttachSources"/> set to false does not suppress the list, because a
    ///     non-empty list is itself the request.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_AttachSourcesFalse_StillEmbedsTheList()
    {
        // Arrange
        var options = new CompileOptions { AttachSources = false, CreationDate = Date, Attachments = [new AttachmentSource("r.json", Json("{}"))] };

        // Act
        var bytes = Compile(options, out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(["r.json"], pdf.Document.EmbeddedFiles.Select(f => f.Name));
    }

    /// <summary>
    ///     Proves that with no date from the options or the metadata the attachments get 1970-01-01, reported as PM0033, and
    ///     that an empty list changes nothing (no embedded file, no note).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_NoDate_RecordsTheFixedDateWithPM0033()
    {
        // Arrange
        var options = new CompileOptions { CompressStreams = false, Attachments = [new AttachmentSource("r.json", Json("{}"))] };

        // Act
        var bytes = Compile(options, out var result);
        _ = Compile(new CompileOptions { CompressStreams = false }, out var none);

        // Assert
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(DateTimeOffset.UnixEpoch, pdf.Document.EmbeddedFiles.Single().CreationDate);
        Assert.DoesNotContain(none.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
    }

    /// <summary>
    ///     Proves that the date of the metadata of the document is the date of the attachments when the options give none,
    ///     with no note.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_MetadataDate_IsUsed()
    {
        // Arrange: a source whose front matter gives the date
        MarkdownSource[] sources = [new("a.md", "---\ndate: 2026-05-01\n---\n\n# A\n")];
        var options = new CompileOptions { CompressStreams = false, Attachments = [new AttachmentSource("r.json", Json("{}"))] };

        // Act
        var bytes = Compile(options, out var result, sources);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.NoDocumentDate);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), pdf.Document.EmbeddedFiles.Single().CreationDate);
    }

    /// <summary>
    ///     Proves that without PDF/A and without a creation date the attachment is dated but the document records no
    ///     creation date of its own, as for an attached source.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_PdfANone_AttachmentIsDatedAndTheDocumentHasNoCreationDate()
    {
        // Arrange
        var options = new CompileOptions { PdfA = PdfALevel.None, CompressStreams = false, Attachments = [new AttachmentSource("r.json", Json("{}"))] };

        // Act
        var bytes = Compile(options, out _);

        // Assert
        using var pdf = PdfReadback.Open(bytes);
        Assert.Null(pdf.Document.Info.CreationDate);
        Assert.NotNull(pdf.Document.EmbeddedFiles.Single().CreationDate);
    }

    /// <summary>
    ///     Proves that the host can lower PM0058 with a severity override: the result then succeeds, and the entry stays out.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_SeverityOverrideOfPM0058ToWarning_SucceedsAndTheEntryStaysOut()
    {
        // Arrange
        var options = new CompileOptions
        {
            CreationDate = Date,
            CompressStreams = false,
            SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.AttachmentProblem] = DiagnosticSeverity.Warning },
            Attachments = [new AttachmentSource("../bad.json", Json("{}"))]
        };

        // Act
        var bytes = Compile(options, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AttachmentProblem).Severity);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(pdf.Document.EmbeddedFiles);
    }

    /// <summary>
    ///     Proves that the list applies to the compilation of a loaded project too: the options are merged with the
    ///     metadata of the project field by field, and a field that the merge leaves out is silently ignored.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_ProjectCompile_AppliesTheListToo()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n");
        const string Yaml = "printmark: 1\nmetadata: {date: 2026-11-30}\nparts: [{id: a, files: [a.md]}]\n";

        // Act
        var bytes = CompileProject(scratch, Yaml, Options(new AttachmentSource("record.json", Json("{\"a\":1}")) { Relationship = AttachmentRelationship.Data }), out var result);

        // Assert
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        var file = Assert.Single(pdf.Document.EmbeddedFiles);
        Assert.Equal(("record.json", "Data"), (file.Name, file.Relationship?.ToString()));
    }

    /// <summary>
    ///     Proves that equal content from different array instances gives identical bytes, and that no attachments gives
    ///     the bytes of a compilation that never heard of the option.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_IsByteIdenticalForEqualContentFromDifferentArrays()
    {
        // Arrange: the same content in two arrays made at different times
        var first = Json("{\"id\": 42}");
        var second = Json("{\"id\": 42}");

        // Act
        var one = Compile(Options(new AttachmentSource("r.json", first)), out _);
        var two = Compile(Options(new AttachmentSource("r.json", second)), out _);
        var none = Compile(Options(), out _);
        var plain = Compile(new CompileOptions { CreationDate = Date, CompressStreams = false }, out _);

        // Assert
        Assert.Equal(one, two);
        Assert.Equal(plain, none);
        Assert.NotEqual(plain, one);
    }

    /// <summary>
    ///     Proves that compilations that share one compiler and one list, on many threads, give the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Attachments_ParallelCompiles_GiveTheSameBytes()
    {
        // Arrange
        var compiler = new PrintMarkCompiler(Options(new AttachmentSource("a.json", Json("{}")), new AttachmentSource("b.json", Json("[]"))));
        var results = new byte[8][];

        // Act
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = TestContext.Current.CancellationToken }, index =>
            results[index] = compiler.Compile(Sources, out _));

        // Assert
        Assert.All(results, bytes => Assert.Equal(results[0], bytes));
    }
}
