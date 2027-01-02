using System.Text;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the in-memory attachments of the library (<see cref="CompileOptions.Attachments"/>): the
///     machine-readable record that a host holds in memory travels next to the document as a PDF/A-3 associated file, the
///     file passes the checks for PDF/A-3 (levels a, b, and u) and PDF/UA that the library runs, and the output is
///     identical for identical input.
/// </summary>
public class PrintMarkLibraryAttachmentsTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    private static readonly byte[] Record = Encoding.UTF8.GetBytes("{\"id\": 42, \"status\": \"approved\"}");

    private static readonly MarkdownSource[] Report =
        [new("report.md", "---\ntitle: Report\nlang: en-US\n---\n\n# Report\n\nThe machine-readable record of this report is attached.\n")];

    /// <summary>
    ///     Proves that a JSON record held in memory is embedded beside the document as an associated file with the
    ///     relationship Data and named in the associated files of the catalog, that the file is PDF/A-3 and PDF/UA clean at
    ///     every level (neither the PDF/A check nor the accessibility check finds anything, no diagnostic is raised), and
    ///     that the bytes of the record come back unchanged.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_InMemoryAttachments_JsonRecordBesideThePdf_IsPdfA3AndPdfUaValid(PdfALevel level)
    {
        // Arrange: the record, as a host would hold it
        var attachment = new AttachmentSource("record.json", Record)
        {
            MediaType = "application/json",
            Description = "Machine-readable record",
            Relationship = AttachmentRelationship.Data
        };
        var options = new CompileOptions { PdfA = level, CreationDate = Date, CompressStreams = false, Attachments = [attachment] };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile(Report, out var result);

        // Assert: no problem of any kind was reported by the checks that run after every compilation
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);

        // Assert: what a reader of the file sees
        using var pdf = PdfReadback.Open(bytes);
        var claim = pdf.Document.GetXmpInfo()?.PdfA;
        Assert.Equal((3, level.ToString()[2..].ToUpperInvariant()), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        var file = Assert.Single(pdf.Document.EmbeddedFiles);
        Assert.Equal(("record.json", "application/json", "Machine-readable record"), (file.Name, file.MediaType, file.Description));
        Assert.Equal("Data", file.Relationship?.ToString());
        Assert.Equal(Record, file.GetBytes().ToArray());
        Assert.True(file.VerifyCheckSum());
        Assert.Equal(Date, file.ModificationDate);
        Assert.Contains("/AF", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains("/AFRelationship", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the output is identical across runs: the same record and options give the same bytes, with the
    ///     streams not compressed so that the runtime does not matter, and with the date of the document fixed.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InMemoryAttachments_OutputIsByteIdenticalAcrossRuns()
    {
        // Arrange: two records of equal content, made apart
        static CompileOptions Make(byte[] bytes) => new()
        {
            PdfA = PdfALevel.A3u,
            CreationDate = Date,
            CompressStreams = false,
            Attachments = [new AttachmentSource("record.json", bytes) { Relationship = AttachmentRelationship.Data }]
        };

        // Act
        var first = new PrintMarkCompiler(Make(Encoding.UTF8.GetBytes("{\"id\": 42, \"status\": \"approved\"}"))).Compile(Report, out _);
        var second = new PrintMarkCompiler(Make((byte[])Record.Clone())).Compile(Report, out _);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a compilation without the option is the compilation that never had the option: the list is empty by
    ///     default and an empty list changes no byte.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InMemoryAttachments_NoAttachments_OutputIsUnchanged()
    {
        // Arrange
        var plain = new CompileOptions { PdfA = PdfALevel.A3b, CreationDate = Date, CompressStreams = false };
        var empty = new CompileOptions { PdfA = PdfALevel.A3b, CreationDate = Date, CompressStreams = false, Attachments = [] };

        // Act
        var without = new PrintMarkCompiler(plain).Compile(Report, out _);
        var with = new PrintMarkCompiler(empty).Compile(Report, out _);

        // Assert
        Assert.Equal(without, with);
        using var pdf = PdfReadback.Open(with);
        Assert.Empty(pdf.Document.EmbeddedFiles);
    }

    /// <summary>
    ///     Proves that an entry that cannot be embedded is reported, and that the PDF/A file that is still produced has no
    ///     finding, so the host decides by the severity of PM0058 and not by a broken file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_InMemoryAttachments_BadEntry_IsReportedAndTheFileStaysValid()
    {
        // Arrange
        var options = new CompileOptions
        {
            PdfA = PdfALevel.A3b,
            CreationDate = Date,
            CompressStreams = false,
            Attachments = [new AttachmentSource("record.json", Record), new AttachmentSource("record.json", Record), new AttachmentSource("/root.json", Record)]
        };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile(Report, out var result);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.AttachmentProblem));
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(["record.json"], pdf.Document.EmbeddedFiles.Select(f => f.Name));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
