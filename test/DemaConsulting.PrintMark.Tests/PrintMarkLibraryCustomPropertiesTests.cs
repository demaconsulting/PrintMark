using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the custom properties of the library: the named facts of a document (a document number, a digest)
///     written through the public API from the front matter and from <see cref="CompileOptions.CustomProperties"/>, read back
///     from the finished file exactly as a program would, valid in every PDF/A-3 level, still there after the file is signed,
///     and identical for identical input.
/// </summary>
public class PrintMarkLibraryCustomPropertiesTests
{
    private const string Namespace = CompileOptions.DefaultCustomPropertyNamespace;

    private static readonly DateTimeOffset Date = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    private static readonly MarkdownSource[] Report =
    [
        new("report.md", "---\ntitle: Report\nlang: en-US\ndocnumber: DOC-2026-001\nversion: 1.4\ncustom-properties:\n  values:\n    DocNumber: \"{docnumber}\"\n"
            + "    Revision: \"{version}\"\n    Digest: \"sha256:9f2c5a\"\n---\n\n# Report\n\nThe named facts of this report are in its metadata.\n")
    ];

    /// <summary>
    ///     Proves the scenario of the feature end to end: named facts in the front matter are read back exactly from the XMP
    ///     packet with the PDF library, the file has no other custom entry, and nothing is reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomProperties_FrontMatterFacts_AreReadBackExactlyFromXmp()
    {
        // Act
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(Report, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal("DOC-2026-001", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal("1.4", pdf.Document.FindXmpProperty(Namespace, "Revision"));
        Assert.Equal("sha256:9f2c5a", pdf.Document.FindXmpProperty(Namespace, "Digest"));
        Assert.Equal(3, pdf.Document.GetXmpProperties(Namespace).Count());
        Assert.Empty(pdf.Document.Info.GetCustomEntries());
        Assert.Equal("Report", pdf.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that a host gives literal facts in the options (a digest it computed), that they win over the front matter,
    ///     and that <c>CustomPropertiesInInfo</c> also writes them to the information dictionary, where a reader that knows only
    ///     that dictionary reads them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomProperties_HostFactsAlsoInInfo_AreReadBackFromBothPlaces()
    {
        // Arrange
        var options = new CompileOptions
        {
            CompressStreams = false,
            CustomPropertiesInInfo = true,
            CustomProperties = new Dictionary<string, string> { ["Digest"] = "sha256:0123456789abcdef", ["BuildNumber"] = "4711" }
        };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile(Report, out var result);

        // Assert
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal("sha256:0123456789abcdef", pdf.Document.FindXmpProperty(Namespace, "Digest"));
        Assert.Equal("4711", pdf.Document.FindXmpProperty(Namespace, "BuildNumber"));
        Assert.Equal("DOC-2026-001", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        var info = pdf.Document.Info.GetCustomEntries().ToDictionary(e => e.Key, e => e.Value);
        Assert.Equal(["BuildNumber", "Digest", "DocNumber", "Revision"], info.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("sha256:0123456789abcdef", info["Digest"]);
    }

    /// <summary>
    ///     Proves that each PDF/A-3 level stays valid with the facts, in XMP only and with the copy: the checks that run after
    ///     every compilation report nothing, and the in-process PDF/A and PDF/UA checkers find nothing in the file.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, false)]
    [InlineData(PdfALevel.A3b, false)]
    [InlineData(PdfALevel.A3u, false)]
    [InlineData(PdfALevel.A3a, true)]
    [InlineData(PdfALevel.A3b, true)]
    [InlineData(PdfALevel.A3u, true)]
    public void PrintMarkLibrary_CustomProperties_PdfA3EachLevel_IsValid(PdfALevel level, bool copy)
    {
        // Arrange
        var options = new CompileOptions { PdfA = level, CreationDate = Date, CompressStreams = false, CustomPropertiesInInfo = copy };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile(Report, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal("DOC-2026-001", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal(copy ? 3 : 0, pdf.Document.Info.GetCustomEntries().Count());
    }

    /// <summary>
    ///     Proves that a <c>urn:</c> namespace given by the host round-trips: the fact is read back with the PDF library under
    ///     that namespace and not under the default one, the PDF/A checker finds nothing in the PDF/A-3b file, and the XMP
    ///     packet declares the namespace in its extension schema (which veraPDF validates in CI).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomProperties_UrnNamespace_RoundTripsAndIsDeclaredInTheExtensionSchema()
    {
        // Arrange
        const string urn = "urn:example:acme:facts:";
        var options = new CompileOptions
        {
            PdfA = PdfALevel.A3b,
            CreationDate = Date,
            CompressStreams = false,
            CustomPropertyNamespace = urn,
            CustomPropertyPrefix = "acme",
            CustomProperties = new Dictionary<string, string> { ["contentDigest"] = "sha256:9f2c5a" }
        };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile(Report, out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal("sha256:9f2c5a", pdf.Document.FindXmpProperty(urn, "contentDigest"));
        Assert.Equal("DOC-2026-001", pdf.Document.FindXmpProperty(urn, "DocNumber"));
        Assert.Null(pdf.Document.FindXmpProperty(Namespace, "contentDigest"));
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        var raw = System.Text.Encoding.Latin1.GetString(bytes);
        Assert.Contains("pdfaExtension:schemas", raw, StringComparison.Ordinal);
        Assert.Contains("<pdfaSchema:namespaceURI>" + urn + "</pdfaSchema:namespaceURI>", raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that signed output keeps the facts: a file that the library wrote is signed afterwards with a certificate
    ///     (the library writes facts before any signature), the signature is intact and covers the whole file, and the facts
    ///     read back unchanged from the signed file.
    /// </summary>
    [Fact]
    public async Task PrintMarkLibrary_CustomProperties_SignedOutput_KeepsTheFacts()
    {
        // Arrange
        var options = new CompileOptions { CreationDate = Date, CompressStreams = false, CustomPropertiesInInfo = true };
        var unsigned = new PrintMarkCompiler(options).Compile(Report, out var result);
        Assert.True(result.Success);
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=PrintMark test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        // Act
        var signed = await PdfDocumentSigner.SignAsync(unsigned, new PdfCertificateSigner(certificate), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var verification = PdfSignatureVerifier.Verify(signed);
        Assert.True(verification.AreAllIntact);
        Assert.Empty(verification.Issues);
        Assert.All(verification.Signatures, signature => Assert.True(signature.CoversWholeFile));
        using var pdf = PdfReadback.Open(signed);
        Assert.Equal("DOC-2026-001", pdf.Document.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal("sha256:9f2c5a", pdf.Document.FindXmpProperty(Namespace, "Digest"));
        Assert.Equal("sha256:9f2c5a", pdf.Document.Info.GetCustomEntries().First(e => e.Key == "Digest").Value);
    }

    /// <summary>
    ///     Proves that the output is identical across runs for the same input, and that a document without facts is unchanged
    ///     by the feature: the same bytes as a compile that never names the options.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomProperties_SameInput_GivesIdenticalBytesAndNoFactsChangeNothing()
    {
        // Arrange
        var options = new CompileOptions { CreationDate = Date, CompressStreams = false, CustomPropertiesInInfo = true };
        var plain = new MarkdownSource[] { new("plain.md", "# Plain\n\nText.\n") };

        // Act
        var first = new PrintMarkCompiler(options).Compile(Report, out _);
        var second = new PrintMarkCompiler(options).Compile(Report, out _);
        var without = new PrintMarkCompiler(new CompileOptions { CreationDate = Date, CompressStreams = false }).Compile(plain, out _);
        var withoutFacts = new PrintMarkCompiler(options).Compile(plain, out _);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(without, withoutFacts);
    }

    /// <summary>
    ///     Proves that a fact that is not valid is reported through the public result (an error with the file and line of the
    ///     key), so that a build fails instead of publishing a file that lacks what a verifier looks for, while the PDF file is
    ///     still produced.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CustomProperties_InvalidFact_FailsTheResultWithTheLocation()
    {
        // Arrange
        MarkdownSource[] source = [new("report.md", "---\ncustom-properties:\n  values:\n    Doc Number: D-1\n---\n# Report\n")];

        // Act
        var bytes = new PrintMarkCompiler().Compile(source, out var result);

        // Assert
        Assert.False(result.Success);
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PropertyProblem);
        Assert.Equal(("report.md", 4), (report.Source, report.Line));
        Assert.NotEmpty(bytes);
        Assert.True(DiagnosticCatalog.Contains(DiagnosticCodes.PropertyProblem));
    }
}
