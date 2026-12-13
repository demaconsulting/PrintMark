using System.Text;
using DemaConsulting.PdfKit;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the PdfKit Shared Package that PrintMark relies on and that are not
///     covered by the tests of the bundled fonts: the issue set of the accessibility checker, the refusal to save a
///     document with open structure elements, the stream compression, and reproducible output. The tests use PdfKit
///     directly (not through the PrintMark library) and read the saved files back with PdfKit.
/// </summary>
public class PdfKitTests
{
    /// <summary>
    ///     The text that every test document shows.
    /// </summary>
    private const string Sample = "The quick brown fox jumps over the lazy dog";

    /// <summary>
    ///     Describes how a test document is built, so that each test can introduce exactly one defect into an otherwise
    ///     accessible document.
    /// </summary>
    /// <param name="Tagged">Whether the document has a structure tree with a document element.</param>
    /// <param name="Language">The natural language, or null for none.</param>
    /// <param name="PdfUa">Whether the title and the PDF/UA identification are written.</param>
    /// <param name="Heading">The type of the heading element.</param>
    /// <param name="EmbeddedFont">Whether the text is drawn with an embedded font (otherwise with a standard font).</param>
    /// <param name="LinkInStructure">Whether the link annotation is part of a structure element.</param>
    /// <param name="UntaggedText">Whether a second line of text is drawn outside any tag or artifact.</param>
    /// <param name="Compress">Whether the streams are compressed when the document is saved.</param>
    /// <param name="SecondHeading">The type of a second heading element after the first, or null for none.</param>
    private sealed record Spec(
        bool Tagged = true,
        string? Language = "en-US",
        bool PdfUa = true,
        PdfStandardStructureType Heading = PdfStandardStructureType.H1,
        bool EmbeddedFont = true,
        bool LinkInStructure = true,
        bool UntaggedText = false,
        bool Compress = true,
        PdfStandardStructureType? SecondHeading = null);

    /// <summary>
    ///     The Sans font that the tests draw with; the file is the one the library ships.
    /// </summary>
    private static readonly PdfEmbeddedFont Sans = PdfEmbeddedFont.Load(ReadFont("LiberationSans-Regular"));

    /// <summary>
    ///     Reads the bytes of one embedded font file.
    /// </summary>
    /// <param name="name">The file name without extension.</param>
    /// <returns>The font file bytes.</returns>
    private static byte[] ReadFont(string name)
    {
        using var stream = typeof(PdfKitTests).Assembly.GetManifestResourceStream($"Fonts.{name}.ttf")
            ?? throw new InvalidOperationException($"The embedded font '{name}' is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Builds a one-page tagged document with a heading and a paragraph that holds a link, as described by a spec.
    /// </summary>
    /// <param name="spec">How to build the document.</param>
    /// <returns>The saved document.</returns>
    private static byte[] Build(Spec spec)
    {
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        if (spec.Language is not null)
        {
            structure.Language = spec.Language;
        }

        if (spec.PdfUa)
        {
            structure.EnablePdfUa("Test document");
        }

        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        PdfFont font = spec.EmbeddedFont ? Sans : PdfStandardFont.Helvetica;
        if (spec.Tagged)
        {
            var root = structure.BeginElement(PdfStandardStructureType.Document);
            var heading = root.BeginChild(spec.Heading);
            using (content.Tag(heading))
            {
                content.BeginText().SetFont(font, 18).MoveText(72, 700).ShowText("Heading").EndText();
            }

            heading.End();

            if (spec.SecondHeading is { } secondType)
            {
                var second = root.BeginChild(secondType);
                using (content.Tag(second))
                {
                    content.BeginText().SetFont(font, 14).MoveText(72, 680).ShowText("Second heading").EndText();
                }

                second.End();
            }

            var paragraph = root.BeginChild(PdfStandardStructureType.P);
            var link = paragraph.BeginChild(PdfStandardStructureType.Link);
            using (content.Tag(link))
            {
                content.BeginText().SetFont(font, 11).MoveText(72, 660).ShowText(Sample).EndText();
            }

            var annotation = page.AddLinkAnnotation(new PdfRectangle(72, 655, 300, 672), "https://example.com/", "the site");
            if (spec.LinkInStructure)
            {
                link.AddAnnotation(page, annotation);
            }

            link.End();
            paragraph.End();
            root.End();
        }
        else
        {
            content.BeginText().SetFont(font, 11).MoveText(72, 660).ShowText(Sample).EndText();
        }

        if (spec.UntaggedText)
        {
            content.BeginText().SetFont(font, 11).MoveText(72, 600).ShowText("Drawn outside any tag").EndText();
        }

        content.Finish();
        return document.ToArray(new PdfSaveOptions { CompressStreams = spec.Compress });
    }

    /// <summary>
    ///     Runs the accessibility checker on a saved document.
    /// </summary>
    /// <param name="bytes">The bytes of the document.</param>
    /// <returns>The kinds of the issues that were found.</returns>
    private static List<PdfUaIssueKind> CheckKinds(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        var issues = PdfUaChecker.Check(document);
        Assert.All(issues, issue => Assert.False(string.IsNullOrWhiteSpace(issue.Message)));
        return issues.Select(issue => issue.Kind).ToList();
    }

    /// <summary>
    ///     Proves that the checker reports nothing for a document that is tagged, titled, in a language, has headings
    ///     that start at level 1, embeds its fonts, and keeps its annotations inside the structure.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_AccessibleDocument_ReportsNothing()
    {
        // Arrange
        var bytes = Build(new Spec());

        // Act
        var kinds = CheckKinds(bytes);

        // Assert
        Assert.Empty(kinds);
    }

    /// <summary>
    ///     Proves that the checker reports a document without structure, title, and language.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_UntaggedDocumentWithoutTitleAndLanguage_ReportsEachProblem()
    {
        // Arrange: no structure tree, no title, no language
        var bytes = Build(new Spec(Tagged: false, Language: null, PdfUa: false));

        // Act
        var kinds = CheckKinds(bytes);

        // Assert
        Assert.Contains(PdfUaIssueKind.NotTagged, kinds);
        Assert.Contains(PdfUaIssueKind.MissingTitle, kinds);
        Assert.Contains(PdfUaIssueKind.MissingLanguage, kinds);
    }

    /// <summary>
    ///     Proves that the checker reports a tagged document that has no language, and one that has no title.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_TaggedDocumentWithoutLanguageOrTitle_ReportsEach()
    {
        // Arrange: tagged, but once without a language and once without a title
        var noLanguage = Build(new Spec(Language: null));
        var noTitle = Build(new Spec(PdfUa: false));

        // Act
        var languageKinds = CheckKinds(noLanguage);
        var titleKinds = CheckKinds(noTitle);

        // Assert: exactly the missing property is reported as missing
        Assert.Contains(PdfUaIssueKind.MissingLanguage, languageKinds);
        Assert.DoesNotContain(PdfUaIssueKind.MissingTitle, languageKinds);
        Assert.Contains(PdfUaIssueKind.MissingTitle, titleKinds);
        Assert.DoesNotContain(PdfUaIssueKind.MissingLanguage, titleKinds);
    }

    /// <summary>
    ///     Proves that the checker reports content that is drawn outside every tag and artifact.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_ContentOutsideTagsAndArtifacts_ReportsUntaggedContent()
    {
        // Arrange: an accessible document plus one line of text outside any tag
        var bytes = Build(new Spec(UntaggedText: true));

        // Act
        var kinds = CheckKinds(bytes);

        // Assert
        Assert.Contains(PdfUaIssueKind.UntaggedContent, kinds);
    }

    /// <summary>
    ///     Proves that the checker reports a first heading that is not level 1.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_FirstHeadingNotLevelOne_ReportsHeadingStructure()
    {
        // Arrange: the only heading is level 3
        var bytes = Build(new Spec(Heading: PdfStandardStructureType.H3));

        // Act
        var kinds = CheckKinds(bytes);

        // Assert
        Assert.Contains(PdfUaIssueKind.HeadingStructure, kinds);
    }

    /// <summary>
    ///     Proves that the checker reports a heading that skips a level below the heading before it, and accepts a
    ///     heading that goes one level deeper.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_SkippedHeadingLevel_ReportsHeadingStructure()
    {
        // Arrange: level 1 followed by level 3, and level 1 followed by level 2
        var skipped = Build(new Spec(SecondHeading: PdfStandardStructureType.H3));
        var next = Build(new Spec(SecondHeading: PdfStandardStructureType.H2));

        // Act
        var skippedKinds = CheckKinds(skipped);
        var nextKinds = CheckKinds(next);

        // Assert: only the skipping sequence is reported
        Assert.Contains(PdfUaIssueKind.HeadingStructure, skippedKinds);
        Assert.Empty(nextKinds);
    }

    /// <summary>
    ///     Proves that the checker reports text drawn with a font that is not embedded.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_FontWithoutEmbedding_ReportsFontNotEmbedded()
    {
        // Arrange: the text is drawn with a standard font, which is not embedded
        var bytes = Build(new Spec(EmbeddedFont: false));

        // Act
        var kinds = CheckKinds(bytes);

        // Assert
        Assert.Contains(PdfUaIssueKind.FontNotEmbedded, kinds);
    }

    /// <summary>
    ///     Proves that the checker reports a link annotation that is not part of the structure.
    /// </summary>
    [Fact]
    public void PdfKit_AccessibilityChecker_AnnotationOutsideStructure_ReportsUnreferencedAnnotation()
    {
        // Arrange: the link annotation is on the page but no structure element holds it
        var bytes = Build(new Spec(LinkInStructure: false));

        // Act
        var kinds = CheckKinds(bytes);

        // Assert
        Assert.Contains(PdfUaIssueKind.UnreferencedAnnotation, kinds);
    }

    /// <summary>
    ///     Proves that a document with a structure element that was not ended cannot be saved, so that a file with an
    ///     unfinished structure tree is never written.
    /// </summary>
    [Fact]
    public void PdfKit_Save_OpenStructureElement_IsRefusedUntilItIsEnded()
    {
        // Arrange: a document with a document element that is still open
        using var document = PdfDocument.Create();
        document.StructureBuilder.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Test document");
        document.AddPage(PdfPageSize.Letter).BeginContent().Finish();
        var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var paragraph = root.BeginChild(PdfStandardStructureType.P);

        // Act: try to save with open elements, then end them and save again
        var refused = Record.Exception(() => document.ToArray());
        var openBefore = document.StructureBuilder.OpenElementCount;
        paragraph.End();
        root.End();
        var saved = Record.Exception(() => document.ToArray());

        // Assert: the first save fails and the second succeeds
        Assert.NotNull(refused);
        Assert.True(openBefore > 0);
        Assert.Equal(0, document.StructureBuilder.OpenElementCount);
        Assert.Null(saved);
    }

    /// <summary>
    ///     Proves that an element that is kept open across pages is one element that has content on both pages.
    /// </summary>
    [Fact]
    public void PdfKit_Structure_ElementOpenAcrossPages_IsOneElementWithContentOnBothPages()
    {
        // Arrange: one paragraph element, tagged on page 1 and on page 2
        using var document = PdfDocument.Create();
        document.StructureBuilder.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Test document");
        var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var paragraph = root.BeginChild(PdfStandardStructureType.P);
        foreach (var text in new[] { "First page", "Second page" })
        {
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            using (content.Tag(paragraph))
            {
                content.BeginText().SetFont(Sans, 11).MoveText(72, 700).ShowText(text).EndText();
            }

            content.Finish();
        }

        paragraph.End();
        root.End();

        // Act
        using var reopened = PdfDocument.Open(document.ToArray());
        var elements = PdfLogicalStructure.Read(reopened, null, TestContext.Current.CancellationToken).EnumerateElements().ToList();

        // Assert: a single paragraph whose content is on two pages
        var paragraphs = elements.Where(element => element.StandardType?.Value == "P").ToList();
        var single = Assert.Single(paragraphs);
        Assert.Equal(2, single.PageIndexes.Count);
        Assert.Contains("First page", single.GetText(), StringComparison.Ordinal);
        Assert.Contains("Second page", single.GetText(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document can be saved with the compression of its streams on or off, that both files hold
    ///     the same content, and that the file without compression is the larger one.
    /// </summary>
    [Fact]
    public void PdfKit_Save_CompressionOnAndOff_GivesSameContentAndLargerFileWhenOff()
    {
        // Arrange: a document with many lines of text, so that compression has something to remove
        static byte[] Save(bool compress)
        {
            using var document = PdfDocument.Create();
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            for (var line = 0; line < 40; line++)
            {
                content.BeginText().SetFont(Sans, 10).MoveText(72, 740 - (line * 14)).ShowText($"{Sample} {line}").EndText();
            }

            content.Finish();
            return document.ToArray(new PdfSaveOptions { CompressStreams = compress });
        }

        // Act
        var compressed = Save(true);
        var plain = Save(false);
        using var compressedDocument = PdfDocument.Open(compressed);
        using var plainDocument = PdfDocument.Open(plain);
        var compressedText = PdfTextExtractor.Extract(compressedDocument.Pages[0], null, TestContext.Current.CancellationToken).Text;
        var plainText = PdfTextExtractor.Extract(plainDocument.Pages[0], null, TestContext.Current.CancellationToken).Text;

        // Assert: the same text in both, and the uncompressed file is larger
        Assert.Contains($"{Sample} 39", compressedText, StringComparison.Ordinal);
        Assert.Equal(compressedText, plainText);
        Assert.True(plain.Length > compressed.Length, "The file without compression must be larger.");
    }

    /// <summary>
    ///     Proves that saving one document twice gives the same bytes, with compression on and off.
    /// </summary>
    [Fact]
    public void PdfKit_Save_SameDocumentTwice_GivesIdenticalBytes()
    {
        foreach (var compress in new[] { true, false })
        {
            // Arrange: one accessible document kept in memory
            using var document = PdfDocument.Create();
            document.StructureBuilder.Language = "en-US";
            document.StructureBuilder.EnablePdfUa("Test document");
            var page = document.AddPage(PdfPageSize.Letter);
            var content = page.BeginContent();
            var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
            var paragraph = root.BeginChild(PdfStandardStructureType.P);
            using (content.Tag(paragraph))
            {
                content.BeginText().SetFont(Sans, 11).MoveText(72, 700).ShowText(Sample).EndText();
            }

            paragraph.End();
            root.End();
            content.Finish();
            var options = new PdfSaveOptions { CompressStreams = compress };

            // Act
            var first = document.ToArray(options);
            var second = document.ToArray(options);

            // Assert
            Assert.Equal(first, second);
        }
    }

    /// <summary>
    ///     Proves that two documents built independently from the same content give the same bytes on the same
    ///     runtime, so nothing random or time-dependent is written.
    /// </summary>
    [Fact]
    public void PdfKit_Save_IndependentBuildsOfSameContent_GiveIdenticalBytes()
    {
        // Arrange / Act: build the same document twice, from scratch each time
        var first = Build(new Spec());
        var second = Build(new Spec());

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that no date is written unless one is set, and that a date that is set is written and does not make
    ///     the output vary.
    /// </summary>
    [Fact]
    public void PdfKit_Save_DatesOnlyWhenSet_AndStillReproducible()
    {
        // Arrange: a document without dates and two documents that carry the same fixed date
        var undated = Build(new Spec());
        static byte[] Dated()
        {
            using var document = PdfDocument.Create();
            document.AddPage(PdfPageSize.Letter);
            document.Info.CreationDate = new DateTimeOffset(2024, 3, 5, 6, 7, 8, TimeSpan.Zero);
            return document.ToArray();
        }

        // Act
        var firstDated = Dated();
        var secondDated = Dated();
        using var undatedDocument = PdfDocument.Open(undated);
        using var datedDocument = PdfDocument.Open(firstDated);

        // Assert: no date without being set; the fixed date is read back; the dated output is reproducible
        Assert.Null(undatedDocument.Info.CreationDate);
        Assert.Null(undatedDocument.Info.ModificationDate);
        Assert.DoesNotContain("/CreationDate", Encoding.Latin1.GetString(undated), StringComparison.Ordinal);
        Assert.Equal(new DateTimeOffset(2024, 3, 5, 6, 7, 8, TimeSpan.Zero), datedDocument.Info.CreationDate);
        Assert.Equal(firstDated, secondDated);
    }
}
