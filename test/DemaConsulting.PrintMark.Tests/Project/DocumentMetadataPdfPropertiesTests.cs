using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the DocumentMetadata unit that concern the templates of the PDF information beyond the title:
///     <c>pdf-author</c>, <c>pdf-subject</c>, and <c>pdf-keywords</c> are expanded like <c>pdf-title</c>.
/// </summary>
public class DocumentMetadataPdfPropertiesTests
{
    private static readonly SourcePlace Place = new("printmark.yaml", 4);

    private static MetaMap Load(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        return DocumentMetadata.FromRoot(YamlReader.Read(yaml, "m.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that a metadata map without the templates gives nothing and no report, so that the information stays as the
    ///     metadata gives it.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ExpandPdfProperties_NoTemplates_GiveNothing()
    {
        // Arrange
        var metadata = Load("title: T\nauthor: A\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var info = DocumentMetadata.ExpandPdfInformation(DocumentMetadata.ToPdfInfo(metadata), metadata, "F", null, false, diagnostics, "p.yaml", Place);

        // Assert
        Assert.Equal((null, null, null, null), (info.PdfTitle, info.PdfAuthor, info.PdfSubject, info.PdfKeywords));
        Assert.Equal("A", info.Author);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the three templates expand against the metadata and the constants like a header cell: paths and
    ///     wildcards, a default, a conditional group, a constant of the theme, and collapsed white space, and that the keywords
    ///     are split at the commas, trimmed, and stripped of empty ones.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ExpandPdfProperties_Templates_ExpandLikeAHeaderCell()
    {
        // Arrange
        var metadata = Load("title: T\nauthor: [{name: Ann, role: Lead}, {name: Bob}]\ntags: [x, y]\n"
            + "pdf-author: \"{author.*.name} ({theme.company})\"\npdf-subject: \"  {title}{? - {subtitle}}  {edition|1st}  \"\npdf-keywords: \"{tags}, , more ,\"\n");
        var constants = new Dictionary<string, string> { ["company"] = "Acme" };
        var diagnostics = new List<Diagnostic>();

        // Act
        var author = DocumentMetadata.ExpandPdfAuthor(metadata, "F", constants, false, diagnostics, null, Place);
        var subject = DocumentMetadata.ExpandPdfSubject(metadata, "F", constants, false, diagnostics, null, Place);
        var keywords = DocumentMetadata.ExpandPdfKeywords(metadata, "F", constants, false, diagnostics, null, Place);

        // Assert
        Assert.Equal("Ann, Bob (Acme)", author);
        Assert.Equal("T 1st", subject);
        Assert.Equal(["x", "y", "more"], keywords);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a template that expands to nothing, a missing field, and a late field are reported as for
    ///     <c>pdf-title</c>: PM0015 information (a warning when strict) located at the place of the metadata, with the
    ///     property named in the message, and PM0016 for a late field; the result is then null.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ExpandPdfProperties_BadTemplates_AreReportedAtThePlaceOfTheMetadata()
    {
        // Arrange
        var metadata = Load("title: T\npdf-author: \"{nothing}\"\npdf-subject: \"{title} {page}\"\npdf-keywords: \", ,\"\n");
        var lenient = new List<Diagnostic>();
        var strict = new List<Diagnostic>();

        // Act
        var author = DocumentMetadata.ExpandPdfAuthor(metadata, "F", null, false, lenient, "p.yaml", Place);
        var subject = DocumentMetadata.ExpandPdfSubject(metadata, "F", null, false, lenient, "p.yaml", Place);
        var keywords = DocumentMetadata.ExpandPdfKeywords(metadata, "F", null, false, lenient, "p.yaml", Place);
        _ = DocumentMetadata.ExpandPdfAuthor(metadata, "F", null, true, strict, "p.yaml", Place);

        // Assert
        Assert.Equal((null, null, null), (author, subject, (object?)keywords));
        Assert.Contains(lenient, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Info } && d.Message.Contains("{nothing}", StringComparison.Ordinal));
        Assert.Contains(lenient, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Info } && d.Message.Contains("'pdf-author' template", StringComparison.Ordinal) && d.Message.Contains("the author is used", StringComparison.Ordinal));
        Assert.Contains(lenient, d => d is { Code: DiagnosticCodes.MissingField } && d.Message.Contains("'pdf-keywords' template", StringComparison.Ordinal) && d.Message.Contains("the keywords are used", StringComparison.Ordinal));
        Assert.Contains(lenient, d => d is { Code: DiagnosticCodes.BadField, Severity: DiagnosticSeverity.Error });
        // The missing field is at the place of the metadata; the note for a template that came out empty is at the key of the template
        Assert.All(lenient.Where(d => d.Code == DiagnosticCodes.MissingField && d.Message.StartsWith("The field", StringComparison.Ordinal)), d => Assert.Equal(("printmark.yaml", 4), (d.Source, d.Line)));
        var authorNote = Assert.Single(lenient, d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("'pdf-author' template", StringComparison.Ordinal));
        var keywordsNote = Assert.Single(lenient, d => d.Code == DiagnosticCodes.MissingField && d.Message.Contains("'pdf-keywords' template", StringComparison.Ordinal));
        Assert.Equal(("m.yaml", 2), (authorNote.Source, authorNote.Line));
        Assert.Equal(("m.yaml", 4), (keywordsNote.Source, keywordsNote.Line));
        Assert.All(strict.Where(d => d.Code == DiagnosticCodes.MissingField), d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
    }

    /// <summary>
    ///     Proves that <see cref="DocumentMetadata.ExpandPdfInformation"/> leaves a property alone when the caller already
    ///     has it (the skip flags), and that the title keeps its rules.
    /// </summary>
    [Fact]
    public void DocumentMetadata_ExpandPdfInformation_SkippedProperties_AreNotExpanded()
    {
        // Arrange
        var metadata = Load("title: T\npdf-title: \"P {title}\"\npdf-author: \"{missing}\"\npdf-subject: S\npdf-keywords: k\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var info = DocumentMetadata.ExpandPdfInformation(
            DocumentMetadata.ToPdfInfo(metadata),
            metadata,
            "F",
            null,
            false,
            diagnostics,
            null,
            Place,
            skipTitle: true,
            skipAuthor: true);

        // Assert
        Assert.Equal((null, null, "S"), (info.PdfTitle, info.PdfAuthor, info.PdfSubject));
        Assert.Equal(["k"], info.PdfKeywords);
        Assert.Empty(diagnostics);
    }
}
