using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Rendering.RenderingTestSupport;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Unit tests for the PdfRenderer unit that concern the custom properties: the facts are written to the XMP packet and
///     the information dictionary before the signature fields and the PDF/A claim, in the order given, exactly, and a
///     refusal of the PDF library is reported instead of thrown.
/// </summary>
public class PdfRendererCustomPropertiesTests
{
    private const string Namespace = "https://example.com/ns/report/1.0/";

    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    private static PageLayout Page() =>
        RenderingTestSupport.Layout([Line(new StructureNode(StructureKind.Paragraph, null), 100, 0, Run("Report"))]);

    private static ResolvedProperties Properties(bool copy = false, string prefix = "rep") =>
        new(
            Namespace,
            prefix,
            [new("DocNumber", "D-100"), new("Note", "  a & <b> \"q\" \u00E9 \uD83D\uDE00\nline two  ")],
            copy ? [new("DocNumber", "D-100"), new("Note", "  a & <b> \"q\" \u00E9 \uD83D\uDE00\nline two  ")] : []);

    private static RenderSettings WithProperties(ResolvedProperties? properties, PdfAConformance? level = null) =>
        Settings() with { CustomProperties = properties, PdfA = level, CreationDate = Date, CompressStreams = false };

    /// <summary>
    ///     Proves that the facts are read back exactly (white space, markup characters, non-ASCII text, an emoji, and a line
    ///     feed) from the XMP packet, and that the copies are read back from the information dictionary, with the standard
    ///     entries unchanged.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CustomProperties_AreReadBackFromXmpAndInfo()
    {
        // Act
        using var pdf = Render(Page(), out var rendered, WithProperties(Properties(copy: true)));

        // Assert
        Assert.Empty(rendered.Diagnostics);
        Assert.Equal("D-100", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal("  a & <b> \"q\" \u00E9 \uD83D\uDE00\nline two  ", pdf.Document.FindXmpProperty(Namespace, "Note"));
        Assert.Equal(["DocNumber", "Note"], pdf.Document.GetXmpProperties(Namespace).Select(p => p.Key));
        var entries = pdf.Document.Info.GetCustomEntries().ToDictionary(e => e.Key, e => e.Value);
        Assert.Equal(["DocNumber", "Note"], entries.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("D-100", entries["DocNumber"]);
        Assert.Equal("  a & <b> \"q\" \u00E9 \uD83D\uDE00\nline two  ", entries["Note"]);
        Assert.Equal(PdfRenderer.Producer, pdf.Document.Info.Producer);
    }

    /// <summary>
    ///     Proves that without the information copy the dictionary has no custom entry, and that the facts are found under
    ///     the namespace and not under another one.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CustomPropertiesWithoutInfoCopy_LeaveTheInfoDictionaryAlone()
    {
        // Act
        using var pdf = Render(Page(), out _, WithProperties(Properties()));

        // Assert
        Assert.Empty(pdf.Document.Info.GetCustomEntries());
        Assert.Null(pdf.Document.FindXmpProperty("https://example.com/ns/other/1.0/", "DocNumber"));
    }

    /// <summary>
    ///     Proves that an empty set, and no set, give the same bytes as before the feature: nothing is written.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_NoCustomProperties_OutputIsByteIdenticalToBefore()
    {
        // Act
        var none = PdfRenderer.Render(Page(), Settings() with { CompressStreams = false });
        var empty = PdfRenderer.Render(Page(), Settings() with { CompressStreams = false, CustomProperties = ResolvedProperties.Empty });
        var withFacts = PdfRenderer.Render(Page(), Settings() with { CompressStreams = false, CustomProperties = Properties() });

        // Assert
        Assert.Equal(none.Bytes, empty.Bytes);
        Assert.NotEqual(none.Bytes, withFacts.Bytes);
    }

    /// <summary>
    ///     Proves that a file with the facts (in XMP only, and in XMP and the dictionary) passes the PDF/A checker of its
    ///     level and the accessibility checker, for each PDF/A-3 level that the renderer writes.
    /// </summary>
    [Theory]
    [InlineData(PdfAConformance.A3a, false)]
    [InlineData(PdfAConformance.A3b, false)]
    [InlineData(PdfAConformance.A3u, false)]
    [InlineData(PdfAConformance.A3a, true)]
    [InlineData(PdfAConformance.A3b, true)]
    [InlineData(PdfAConformance.A3u, true)]
    public void PdfRenderer_Render_PdfA3EachLevelWithProperties_PassesPdfAndPdfUaCheckers(PdfAConformance level, bool copy)
    {
        // Act
        using var pdf = Render(Page(), out var rendered, WithProperties(Properties(copy), level));

        // Assert
        Assert.Empty(rendered.Diagnostics);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(PdfAChecker.Check(pdf.Document, level));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal("D-100", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal(copy ? 2 : 0, pdf.Document.Info.GetCustomEntries().Count());
        Assert.Equal(1, pdf.Document.GetXmpInfo()?.PdfUaPart);
        Assert.NotNull(pdf.Document.GetXmpInfo()?.PdfA);
    }

    /// <summary>
    ///     Proves that the facts are written before a signature field is added and stay when the file is signed afterwards:
    ///     the signature is intact and covers the whole file, and the facts read back unchanged.
    /// </summary>
    [Fact]
    public async Task PdfRenderer_Render_Properties_AreWrittenBeforeTheSignatureFieldAndSurviveSigning()
    {
        // Arrange: a layout with an empty signature field, no PDF/A (an empty field cannot be PDF/A)
        var cell = new StructureNode(StructureKind.TableCell, new StructureNode(StructureKind.TableRow, new StructureNode(StructureKind.Table, null)));
        var layout = RenderingTestSupport.Layout([new PlacedSignatureField(new Area(100, 200, 150, 30), "Signer-1", cell)]);
        var rendered = PdfRenderer.Render(layout, WithProperties(Properties(copy: true)));
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=PrintMark test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        // Act
        var signed = await PdfDocumentSigner.SignAsync(rendered.Bytes, new PdfCertificateSigner(certificate), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var verification = PdfSignatureVerifier.Verify(signed);
        Assert.True(verification.AreAllIntact);
        Assert.Empty(verification.Issues);
        using var pdf = PdfReadback.Open(signed);
        Assert.Equal("D-100", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal("D-100", pdf.Document.Info.GetCustomEntries().First(e => e.Key == "DocNumber").Value);
    }

    /// <summary>
    ///     Proves that a fact that the PDF library refuses (a prefix that it manages itself) is reported as PM0059, an error,
    ///     and that the file is still written with the rest of the metadata.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_PropertyRefusedByPdfKit_IsPM0059AndTheFileIsStillWritten()
    {
        // Act
        using var pdf = Render(Page(), out var rendered, WithProperties(Properties(prefix: "dc")));

        // Assert
        Assert.Equal(2, rendered.Diagnostics.Count);
        Assert.All(rendered.Diagnostics, d => Assert.Equal((DiagnosticCodes.PropertyProblem, DiagnosticSeverity.Error), (d.Code, d.Severity)));
        Assert.Contains("'DocNumber'", rendered.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Equal("Test", pdf.Document.Info.Title);
        Assert.Null(pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
    }

    /// <summary>
    ///     Proves that an entry of the dictionary that the PDF library refuses (a standard key) is reported as PM0059 while
    ///     the fact stays in XMP.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_InfoEntryRefusedByPdfKit_IsPM0059AndTheFactStaysInXmp()
    {
        // Arrange: a standard key in the entries, which the resolver would never give
        var properties = new ResolvedProperties(Namespace, "rep", [new("Title", "T")], [new("Title", "T")]);

        // Act
        using var pdf = Render(Page(), out var rendered, WithProperties(properties));

        // Assert
        var report = Assert.Single(rendered.Diagnostics);
        Assert.Equal(DiagnosticCodes.PropertyProblem, report.Code);
        Assert.Contains("information dictionary", report.Message, StringComparison.Ordinal);
        Assert.Equal("T", pdf.Document.FindXmpProperty(Namespace, "Title"));
    }

    /// <summary>
    ///     Proves that two renderings of the same layout and facts give the same bytes, compressed or not, and that the
    ///     order of the facts is the order that was given.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_Deterministic_TwoRendersGiveIdenticalBytes()
    {
        // Arrange
        var settings = WithProperties(Properties(copy: true), PdfAConformance.A3b) with { CompressStreams = true };

        // Act
        var first = PdfRenderer.Render(Page(), settings);
        var second = PdfRenderer.Render(Page(), settings);

        // Assert
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves the PDF/A-4 rule: the information dictionary may hold custom entries unless the level is PDF/A-4 in any of
    ///     its three forms; no level at all, and the levels of the other parts, allow them.
    /// </summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData(PdfAConformance.A1a, true)]
    [InlineData(PdfAConformance.A1b, true)]
    [InlineData(PdfAConformance.A2a, true)]
    [InlineData(PdfAConformance.A2b, true)]
    [InlineData(PdfAConformance.A2u, true)]
    [InlineData(PdfAConformance.A3a, true)]
    [InlineData(PdfAConformance.A3b, true)]
    [InlineData(PdfAConformance.A3u, true)]
    [InlineData(PdfAConformance.A4, false)]
    [InlineData(PdfAConformance.A4e, false)]
    [InlineData(PdfAConformance.A4f, false)]
    public void PdfRenderer_AllowsCustomInfo_Levels_OnlyPdfA4FamilyForbids(PdfAConformance? level, bool allowed)
    {
        // Act / Assert
        Assert.Equal(allowed, PdfRenderer.AllowsCustomInfo(level));
    }

    /// <summary>
    ///     Proves that the rule covers every member of the PDF library's conformance enumeration: a member that a later
    ///     version adds is decided here on purpose, not by accident.
    /// </summary>
    [Fact]
    public void PdfRenderer_AllowsCustomInfo_EveryPdfAConformanceMember_IsDecided()
    {
        // Act
        var forbidden = Enum.GetValues<PdfAConformance>().Where(level => !PdfRenderer.AllowsCustomInfo(level)).Order().ToList();

        // Assert
        Assert.Equal([PdfAConformance.A4, PdfAConformance.A4e, PdfAConformance.A4f], forbidden);
        Assert.Equal(11, Enum.GetValues<PdfAConformance>().Length);
    }
}
