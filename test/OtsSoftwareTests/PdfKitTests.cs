using System.Text;
using DemaConsulting.Fonts.Liberation;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the PdfKit Shared Package that PrintMark relies on and that are not
///     covered by the tests of the fonts: the issue set of the accessibility checker, the refusal to save a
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
    ///     The Sans font that the tests draw with; the file is the Liberation Sans of the Fonts Shared Package.
    /// </summary>
    private static readonly PdfEmbeddedFont Sans = PdfEmbeddedFont.Load(LiberationFonts.SansRegular.ReadAllBytes());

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
            document.Language = spec.Language;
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

            var annotation = page.AddLinkAnnotation(new PdfRectangle(72, 655, 300, 672), new Uri("https://example.com/"), "the site");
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
        document.Language = "en-US";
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
        document.Language = "en-US";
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
            document.Language = "en-US";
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

    /// <summary>
    ///     Proves the page content features: pages have the media box of the size that was asked for, text is drawn at the
    ///     position given, an explicit position adjustment between two parts of a text moves the following letters by the
    ///     adjustment, and a filled rectangle is written with its color at the given position.
    /// </summary>
    [Fact]
    public void PdfKit_PageContent_PagesTextAdjustmentsAndRectangles_AreWrittenAsDrawn()
    {
        // Arrange: an A4 page and a Letter page; on the Letter page one line without and one line with an adjustment of
        // one em (1000 thousandths of the font size) after the first word, and a red rectangle
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var letter = document.AddPage(PdfPageSize.Letter);
        var content = letter.BeginContent();
        content.BeginText().SetFont(Sans, 12).MoveText(72, 700).ShowText("one two").EndText();
        content.BeginText().SetFont(Sans, 12).MoveText(72, 650)
            .ShowText(PdfTextItem.FromString("one "), PdfTextItem.FromDouble(-1000), PdfTextItem.FromString("two")).EndText();
        content.SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(100, 100, 50, 20).Fill();
        content.Finish();

        // Act
        using var reopened = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CompressStreams = false }));
        var letters = PdfTextExtractor.Extract(reopened.Pages[1], null, TestContext.Current.CancellationToken).Letters;
        var operations = reopened.Pages[1].GetContentOperations().ToList();

        // Assert: the sizes of the pages in points
        Assert.Equal((595.28, 841.89), (Math.Round(reopened.Pages[0].MediaBox.Width, 2), Math.Round(reopened.Pages[0].MediaBox.Height, 2)));
        Assert.Equal((612.0, 792.0), (reopened.Pages[1].MediaBox.Width, reopened.Pages[1].MediaBox.Height));

        // Assert: the first letter of each line starts at the left position given, and the lines are 50 points apart
        var plain = letters.Where(letter => Math.Abs(letter.Bounds.Bottom - 700) < 5).ToList();
        var adjusted = letters.Where(letter => Math.Abs(letter.Bounds.Bottom - 650) < 5).ToList();
        Assert.Equal("one two", string.Concat(plain.Select(letter => letter.Text)));
        Assert.Equal("one two", string.Concat(adjusted.Select(letter => letter.Text)));
        Assert.InRange(plain[0].Bounds.Left, 71, 74);
        Assert.InRange(adjusted[0].Bounds.Left, 71, 74);

        // Assert: the adjustment moves the second word to the right by exactly one em (12 points)
        var shift = adjusted[^1].Bounds.Left - plain[^1].Bounds.Left;
        Assert.Equal(12.0, shift, 0.1);

        // Assert: the filled rectangle is written with its position, its size, and its fill color
        var rectangle = Assert.Single(operations, operation => operation.Operator == "re");
        Assert.Contains("100 100 50 20", rectangle.ToString(), StringComparison.Ordinal);
        Assert.Contains(operations, operation => operation.Operator == "rg" && operation.ToString().StartsWith("1 0 0", StringComparison.Ordinal));
        Assert.Contains(operations, operation => operation.Operator == "f");
    }

    /// <summary>
    ///     Proves that the content builder writes vector graphics the way PrintMark draws a diagram: a clip, a flipping
    ///     transform, filled, stroked, dashed, and translucent paths, and text in an embedded font, all inside the marked
    ///     content of a Figure element with alternative text, and that the file has no image, no accessibility finding, and
    ///     no PDF/A-3 finding.
    /// </summary>
    [Fact]
    public void PdfKit_ContentBuilder_VectorOperations_WriteTaggedPathsAndEmbeddedText()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Vector figure");
        document.Info.CreationDate = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
        var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var figure = root.BeginChild(PdfStandardStructureType.Figure);
        figure.AlternateDescription = "A box with a label";
        figure.BoundingBox = new PdfRectangle(72, 592, 272, 692);
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();

        // Act: the drawing of a box, a dashed line, a translucent circle, and a label, in a flipped coordinate system
        using (content.Tag(figure))
        {
            content.SaveState();
            content.Rectangle(72, 592, 200, 100).Clip().EndPath();
            content.Transform(new PdfMatrix(1, 0, 0, -1, 72, 692));
            content.SetFillColor(PdfColor.FromRgb(0.9, 0.9, 1)).SetStrokeColor(PdfColor.FromRgb(0.5, 0.4, 0.8)).SetLineWidth(2)
                .Rectangle(10, 10, 80, 40).FillAndStroke(PdfFillRule.NonZeroWinding);
            content.SetDashPattern([4, 2], 0).SetLineCap(PdfLineCap.Round).MoveTo(10, 70).LineTo(150, 70).Stroke();
            content.SaveState();
            content.SetGraphicsState(new PdfExtGState { FillAlpha = 0.5 });
            content.SetFillColor(PdfColor.FromRgb(1, 0, 0)).Circle(150, 40, 20).Fill();
            content.RestoreState();
            content.SetFillColor(PdfColor.Black).BeginText().SetFont(Sans, 12).SetTextMatrix(new PdfMatrix(1, 0, 0, -1, 20, 35)).ShowText("Label", false).EndText();
            content.RestoreState();
        }

        content.Finish();
        figure.End();
        root.End();
        document.EnablePdfA(PdfAConformance.A3u);

        // Act: save and read back
        using var reopened = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CompressStreams = false }));
        var operations = reopened.Pages[0].GetContentOperations().Select(operation => operation.Operator).ToList();
        var letters = PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken).Letters;

        // Assert: path, clip, dash, alpha, and text operators, and no image
        Assert.Contains("W", operations);
        Assert.Contains("B", operations);
        Assert.Contains("d", operations);
        Assert.Contains("c", operations);
        Assert.Contains("gs", operations);
        Assert.Contains("BT", operations);
        Assert.DoesNotContain("Do", operations);
        Assert.Contains("BDC", operations);

        // Assert: the text is real text, in the structure element, and nothing is found by the checkers
        Assert.Equal("Label", string.Concat(letters.Select(letter => letter.Text)));
        Assert.Empty(PdfUaChecker.Check(reopened));
        Assert.Empty(PdfAChecker.Check(reopened));
    }

    /// <summary>
    ///     Proves that a link annotation opens its address, carries its description, lies at the rectangle that it was
    ///     given, and is part of the link element of the logical structure, so that the checker has nothing to report.
    /// </summary>
    [Fact]
    public void PdfKit_LinkAnnotations_UriLinkInsideLinkElement_IsReadBackWithAddressDescriptionAndRectangle()
    {
        // Arrange: a document with a link element that holds one annotation
        var bytes = Build(new Spec());

        // Act
        using var reopened = PdfDocument.Open(bytes);
        var link = Assert.Single(reopened.Pages[0].GetAnnotations().OfType<PdfLinkAnnotation>());
        var element = Assert.Single(
            PdfLogicalStructure.Read(reopened, null, TestContext.Current.CancellationToken).EnumerateElements(),
            candidate => candidate.StandardType?.Value == "Link");

        // Assert: the address, the description, and the rectangle
        Assert.Equal("https://example.com/", Assert.IsType<PdfUriAction>(link.Action).Uri);
        Assert.Equal("the site", link.Contents);
        Assert.Equal((72, 655, 300, 672), (link.Rectangle.Left, link.Rectangle.Bottom, link.Rectangle.Right, link.Rectangle.Top));

        // Assert: the annotation is part of the link element, which holds the text of the link, so nothing is reported
        Assert.Contains(Sample, element.GetText(), StringComparison.Ordinal);
        Assert.DoesNotContain(PdfUaIssueKind.UnreferencedAnnotation, CheckKinds(bytes));
    }

    /// <summary>
    ///     Proves that the document information (title, author, subject, keywords, producer, and both dates), the language,
    ///     and the XMP metadata with the PDF/UA identification and the title are written and read back as given, and that
    ///     the preference to show the title is set.
    /// </summary>
    [Fact]
    public void PdfKit_DocumentMetadata_InformationLanguageAndXmp_AreReadBackAsGiven()
    {
        // Arrange: a document with every field of the information dictionary, a language, and PDF/UA
        var date = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        using var document = PdfDocument.Create();
        document.Info.Title = "The title";
        document.Info.Author = "The author";
        document.Info.Subject = "The subject";
        document.Info.Keywords = "alpha, beta";
        document.Info.Producer = "PrintMark OTS tests";
        document.Info.CreationDate = date;
        document.Info.ModificationDate = date;
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("The title");
        document.StructureBuilder.BeginElement(PdfStandardStructureType.Document).End();
        document.AddPage(PdfPageSize.Letter);

        // Act
        var bytes = document.ToArray();
        using var reopened = PdfDocument.Open(bytes);
        var xmp = reopened.GetXmpInfo();

        // Assert: the information dictionary and the language
        Assert.Equal(
            ["The title", "The author", "The subject", "alpha, beta", "PrintMark OTS tests"],
            [reopened.Info.Title, reopened.Info.Author, reopened.Info.Subject, reopened.Info.Keywords, reopened.Info.Producer]);
        Assert.Equal((date, date), (reopened.Info.CreationDate, reopened.Info.ModificationDate));
        Assert.Equal("en-US", reopened.Language);

        // Assert: the XMP metadata carries the title and the PDF/UA identification
        Assert.NotNull(xmp);
        Assert.Equal("The title", xmp.Title);
        Assert.Equal(1, xmp.PdfUaPart);

        // Assert: the preference to show the title is set, so the checker does not report it
        Assert.DoesNotContain(PdfUaIssueKind.DisplayTitleNotSet, CheckKinds(bytes));
        Assert.DoesNotContain(PdfUaIssueKind.MissingTitle, CheckKinds(bytes));
    }

    /// <summary>
    ///     Reads one embedded font file of the test assembly.
    /// </summary>
    /// <param name="fileName">The file name with its extension.</param>
    /// <returns>The font file bytes.</returns>
    private static byte[] ReadFontFile(string fileName)
    {
        using var stream = typeof(PdfKitTests).Assembly.GetManifestResourceStream($"Fonts.{fileName}")
            ?? throw new InvalidOperationException($"The embedded font '{fileName}' is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Draws one line of text with a font at a position of a new one-page document, and reads the glyphs back.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="text">The text.</param>
    /// <param name="kerning">Whether the text is drawn with the kerning pairs of the font.</param>
    /// <returns>The advance from the start of the first glyph to the end of the last glyph.</returns>
    private static double DrawnAdvance(PdfEmbeddedFont font, string text, bool kerning)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        content.BeginText().SetFont(font, 11).MoveText(72, 700).ShowText(text, kerning).EndText();
        content.Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var letters = PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken).Letters;
        var first = letters[0];
        var last = letters[^1];
        return last.Origin.X + font.MeasureWidth(last.Text!, 11, false) - first.Origin.X;
    }

    /// <summary>
    ///     Proves that text can be measured with the pair kerning of a font or without it, that the pairs narrow a word
    ///     that has them and leave a word without pairs alone, and that text drawn with kerning advances by exactly the
    ///     width measured with kerning (so layout and drawing agree), and text drawn without by the plain width.
    /// </summary>
    [Fact]
    public void PdfKit_Kerning_MeasuredAndDrawnText_PairsNarrowWordsAndDrawingMatchesMeasure()
    {
        // Arrange
        const string kerned = "AVATAR";
        const string plain = "mmm";

        // Act
        var withPairs = Sans.MeasureWidth(kerned, 11, true);
        var withoutPairs = Sans.MeasureWidth(kerned, 11, false);

        // Assert: the pair A-V is kerned, the word is narrower, and a word without pairs does not change
        Assert.True(Sans.GetKerning('A', 'V', 11) < 0);
        Assert.True(withPairs < withoutPairs - 0.05);
        Assert.Equal(Sans.MeasureWidth(plain, 11, false), Sans.MeasureWidth(plain, 11, true), 9);

        // Assert: the drawn advance equals the measured width, with and without kerning
        Assert.Equal(withPairs, DrawnAdvance(Sans, kerned, true), 0.01);
        Assert.Equal(withoutPairs, DrawnAdvance(Sans, kerned, false), 0.01);
    }

    /// <summary>
    ///     Proves that an OpenType font with CFF outlines (and <c>GPOS</c> kerning) is loaded, is reported as subsettable,
    ///     kerns like a TrueType font, and is embedded as a subset of its CFF program, which is much smaller than the file.
    /// </summary>
    [Fact]
    public void PdfKit_FontSubsets_OpenTypeFontWithCffOutlines_IsKernedAndEmbeddedAsSubset()
    {
        // Arrange
        var file = ReadFontFile("PrintMarkTestCff-Regular.otf");
        var font = PdfEmbeddedFont.Load(file);
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        content.BeginText().SetFont(font, 11).MoveText(72, 700).ShowText("AVATAR", true).EndText();
        content.Finish();

        // Act
        var bytes = document.ToArray(new PdfSaveOptions { CompressStreams = false });
        var raw = Encoding.Latin1.GetString(bytes);

        // Assert: the outline format, subsetting, and kerning
        Assert.Equal(PdfFontOutlineFormat.Cff, font.OutlineFormat);
        Assert.True(font.IsSubsettable);
        Assert.True(font.GetKerning('A', 'V', 11) < 0);
        Assert.True(font.MeasureWidth("AVATAR", 11, true) < font.MeasureWidth("AVATAR", 11, false) - 0.05);

        // Assert: a CFF subset is embedded, and the whole document is far smaller than the font file
        Assert.Contains("/CIDFontType0C", raw, StringComparison.Ordinal);
        Assert.True(bytes.Length < file.Length / 2, $"The document of {bytes.Length} bytes is not smaller than half of the font.");
    }

    /// <summary>
    ///     Proves that a plain PNG file is accepted with its size, that the kinds of PNG file that PdfKit does not embed as
    ///     they are are refused with the error code of their reason (an alpha channel, interlacing, and a palette with
    ///     partly transparent entries), that a damaged file is refused as malformed, and that pixels that were decoded
    ///     elsewhere can be made an image.
    /// </summary>
    [Fact]
    public void PdfKit_Image_PngFiles_AcceptsPlainPngAndRefusesTheRestWithErrorCodes()
    {
        // Arrange
        var plain = TestPictures.Png(10, 6, TestPictures.PngColor.Rgb);
        var translucent = TestPictures.Png(10, 6, TestPictures.PngColor.Rgba, 128);
        var interlaced = TestPictures.Png(10, 6, TestPictures.PngColor.Rgb, interlaced: true);
        var partlyTransparentPalette = TestPictures.PngPalette(10, 6, [128, 255]);
        var damaged = TestPictures.WithBadChecksum(plain);

        // Act
        var image = PdfImage.FromPng(plain);
        var alpha = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(translucent));
        var adam7 = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(interlaced));
        var palette = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(partlyTransparentPalette));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(damaged));
        var pixels = new byte[10 * 6 * 4];
        var fromPixels = PdfImage.FromPixels(pixels, 10, 6, PdfPixelFormat.Rgba32);

        // Assert
        Assert.Equal((10, 6), (image.Width, image.Height));
        Assert.Equal(PdfErrorCodes.ImagePngAlpha, alpha.Code);
        Assert.Equal(PdfErrorCodes.ImagePngInterlaced, adam7.Code);
        Assert.Equal(PdfErrorCodes.ImagePngPaletteTransparency, palette.Code);
        Assert.Equal((10, 6), (fromPixels.Width, fromPixels.Height));
    }

    /// <summary>
    ///     Proves that a plain PNG file and a palette PNG file are embedded as they are: after the document is saved and
    ///     read back, each image has the size, the bit depth, and the color space of its file (RGB, or an indexed palette),
    ///     the compression filter, and the encoded data of the file byte for byte, and a palette whose entry 0 is fully
    ///     transparent carries a color key mask for that entry.
    /// </summary>
    [Fact]
    public void PdfKit_Image_PngFiles_AreEmbeddedAsTheyAreAndReadBackFromTheSavedDocument()
    {
        // Arrange: a plain RGB file, a palette file, and a palette file whose entry 0 is fully transparent
        var files = new (byte[] Png, int Width, int Height, string ColorSpace, bool ColorKey)[]
        {
            (TestPictures.Png(10, 6, TestPictures.PngColor.Rgb), 10, 6, "DeviceRGB", false),
            (TestPictures.PngPalette(8, 4), 8, 4, "Indexed", false),
            (TestPictures.PngPalette(6, 5, [0, 255]), 6, 5, "Indexed", true)
        };
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        for (var i = 0; i < files.Length; i++)
        {
            content.DrawImage(PdfImage.FromPng(files[i].Png), 72, 100 + (i * 100), 100, 60);
        }

        content.Finish();

        // Act: save, read back, and list the images of the page
        using var reopened = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CompressStreams = false }));
        var images = PdfImageExtractor.Extract(reopened.Pages[0], new PdfImageExtractionOptions(), TestContext.Current.CancellationToken);

        // Assert: one image for each file, each with the properties of its file and the encoded data of the file
        Assert.Equal(files.Length, images.Count);
        foreach (var file in files)
        {
            var image = Assert.Single(images, candidate => candidate.Width == file.Width && candidate.Height == file.Height);
            Assert.Equal(8, image.BitsPerComponent);
            Assert.Equal(file.ColorSpace, image.ColorSpaceName?.Value);
            Assert.Single(image.Filters);
            Assert.Equal(TestPictures.ImageData(file.Png), image.EncodedData.ToArray());
            Assert.Equal(file.ColorKey, image.ColorKeyMask is not null);
        }
    }

    /// <summary>
    ///     Proves that named destinations and an outline can be written and are read back: each name leads to its page,
    ///     the outline items nest, an item that is created with a name resolves through the name, and an item shows open
    ///     only when it is asked to and has children.
    /// </summary>
    [Fact]
    public void PdfKit_Navigation_OutlineAndNamedDestinations_AreWrittenAndResolvedOnReadBack()
    {
        // Arrange: three pages with a destination on the second and third
        using var document = PdfDocument.Create();
        var first = document.AddPage(PdfPageSize.Letter);
        var second = document.AddPage(PdfPageSize.Letter);
        var third = document.AddPage(PdfPageSize.Letter);
        document.NamedDestinationBuilder.Set("chapter-two", PdfDestinationTarget.Position(second, 0, 700));
        document.NamedDestinationBuilder.Set("appendix", PdfDestinationTarget.Position(third, 0, 650));
        var chapter = document.OutlineBuilder.Add("One", PdfDestinationTarget.Position(first, 0, 700), true);
        chapter.Add("One point one", PdfDestinationTarget.Named("chapter-two"), false);
        document.OutlineBuilder.Add("Appendix", PdfDestinationTarget.Named("appendix"), false);

        // Act
        using var reopened = PdfDocument.Open(document.ToArray());
        var items = reopened.Outline.Descendants().ToList();

        // Assert: titles, nesting, open state, and the pages that the items lead to (the named ones through their names)
        Assert.Equal(["One", "One point one", "Appendix"], items.Select(item => item.Title));
        Assert.Equal([0, 1, 0], items.Select(item => item.Level));
        Assert.Equal([true, false, false], items.Select(item => item.IsOpen));
        Assert.Equal([0, 1, 2], items.Select(item => item.PageIndex));
        Assert.Equal("chapter-two", items[1].Destination?.Name);
        Assert.All(items, item => Assert.True(item.Destination?.IsResolved));
    }

    /// <summary>
    ///     Proves that page label ranges are written and read back: a roman range followed by an arabic range that
    ///     restarts at one, and a range with a prefix, each page getting the label of its range.
    /// </summary>
    [Fact]
    public void PdfKit_PageLabels_RangesWithStylesPrefixAndStart_GiveEachPageItsLabel()
    {
        // Arrange: pages 0-1 roman, pages 2-4 arabic from one, pages 5-6 arabic with a prefix
        using var document = PdfDocument.Create();
        for (var i = 0; i < 7; i++)
        {
            document.AddPage(PdfPageSize.Letter);
        }

        document.SetPageLabels(
        [
            new PdfPageLabelRange(0, PdfPageLabelStyle.LowerRoman, null, 1),
            new PdfPageLabelRange(2, PdfPageLabelStyle.DecimalArabic, null, 1),
            new PdfPageLabelRange(5, PdfPageLabelStyle.DecimalArabic, "A-", 1)
        ]);

        // Act
        using var reopened = PdfDocument.Open(document.ToArray());
        var labels = reopened.PageLabels;

        // Assert
        Assert.NotNull(labels);
        Assert.Equal(3, labels.Count);
        Assert.Equal(["i", "ii", "1", "2", "3", "A-1", "A-2"], Enumerable.Range(0, 7).Select(labels.GetLabel));
    }

    /// <summary>
    ///     Proves that a file is embedded as an associated file with its name, media type, description, relationship, and
    ///     fixed dates, that the bytes read back are the bytes that were embedded, and that a document that is identified as
    ///     PDF/A-3 (with its XMP information synchronized) passes the PDF/A checker and carries the claim.
    /// </summary>
    [Fact]
    public void PdfKit_Attachments_EmbeddedFileAndPdfA3_AreReadBackAndPassTheChecker()
    {
        // Arrange
        var date = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var payload = Encoding.UTF8.GetBytes("# Source\n\nText of the source file.\n");
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Archive");
        document.Info.CreationDate = date;
        document.Info.ModificationDate = date;
        document.AddPage(PdfPageSize.Letter);
        document.EmbeddedFileBuilder.Add(
            "docs/source.md",
            payload,
            new PdfEmbeddedFileOptions
            {
                MediaType = "text/markdown",
                Description = "The source",
                CreationDate = date,
                ModificationDate = date,
                Relationship = PdfAssociatedFileRelationship.Source
            });
        document.EnablePdfA(PdfAConformance.A3u);

        // Act
        using var reopened = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CompressStreams = false }));
        var file = Assert.Single(reopened.EmbeddedFiles);

        // Assert: the file and its properties
        Assert.Equal("docs/source.md", file.Name);
        Assert.Equal("text/markdown", file.MediaType);
        Assert.Equal("The source", file.Description);
        Assert.Equal("Source", file.Relationship?.ToString());
        Assert.Equal(date, file.CreationDate);
        Assert.Equal(date, file.ModificationDate);
        Assert.True(file.VerifyCheckSum());
        Assert.Equal(payload, file.GetBytes().ToArray());

        // Assert: the identification and the checker
        var claim = reopened.GetXmpInfo()?.PdfA;
        Assert.Equal((3, "U"), (claim?.Part ?? 0, claim?.Conformance));
        Assert.Equal(1, reopened.GetXmpInfo()?.PdfUaPart);
        Assert.Empty(PdfAChecker.Check(reopened));
    }

    /// <summary>
    ///     Proves that the PDF/A checker reports a deliberately non-conformant document: a document that claims PDF/A-3
    ///     but draws text with a standard font that is not embedded is reported as a font that is not embedded, and a
    ///     document that has no PDF/A identification at all is reported as a missing identification.
    /// </summary>
    [Fact]
    public void PdfKit_PdfA3_NonConformantDocuments_AreReportedByTheChecker()
    {
        // Arrange: a document that claims PDF/A-3 with a standard font, and a document with no identification
        using var claimed = PdfDocument.Create();
        claimed.Language = "en-US";
        var claimedContent = claimed.AddPage(PdfPageSize.Letter).BeginContent();
        claimedContent.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 700).ShowText("text").EndText();
        claimedContent.Finish();
        claimed.EnablePdfA(PdfAConformance.A3u);
        using var unidentified = PdfDocument.Create();
        unidentified.AddPage(PdfPageSize.Letter);

        // Act
        using var claimedReopened = PdfDocument.Open(claimed.ToArray());
        using var unidentifiedReopened = PdfDocument.Open(unidentified.ToArray());
        var claimedIssues = PdfAChecker.Check(claimedReopened);
        var unidentifiedIssues = PdfAChecker.Check(unidentifiedReopened);

        // Assert: the checker names each problem with a kind and a message
        var font = Assert.Single(claimedIssues, issue => issue.Kind == PdfAIssueKind.FontNotEmbedded);
        Assert.Contains("Helvetica", font.Message, StringComparison.Ordinal);
        Assert.Contains(unidentifiedIssues, issue => issue.Kind == PdfAIssueKind.MissingIdentification);
        Assert.All(claimedIssues.Concat(unidentifiedIssues), issue => Assert.False(string.IsNullOrWhiteSpace(issue.Message)));
    }

    /// <summary>
    ///     Proves that an empty signature field can be added to a page with a name and a rectangle, that it is a widget
    ///     annotation of a signature field on that page (so that a later signer can sign it), and that a second field of the
    ///     same name is refused.
    /// </summary>
    [Fact]
    public void PdfKit_Signing_EmptySignatureField_IsAWidgetOnThePageAndNamesAreUnique()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        document.AddPage(PdfPageSize.Letter);

        // Act
        PdfDocumentSigner.AddEmptySignatureField(document, "Sig-1", 1, new PdfRectangle(72, 100, 272, 130));
        var duplicate = Record.Exception(() =>
            PdfDocumentSigner.AddEmptySignatureField(document, "Sig-1", 1, new PdfRectangle(72, 200, 272, 230)));
        var bytes = document.ToArray(new PdfSaveOptions { CompressStreams = false });
        using var reopened = PdfDocument.Open(bytes);

        // Assert: one widget, on the second page only, at the given rectangle (all four sides), and the field is a
        // signature field with its name
        Assert.Empty(reopened.Pages[0].GetAnnotations());
        var widget = Assert.Single(reopened.Pages[1].GetAnnotations());
        Assert.Equal("Widget", widget.Subtype?.Value);
        Assert.Equal(72, widget.Rectangle.Left, 0.01);
        Assert.Equal(100, widget.Rectangle.Bottom, 0.01);
        Assert.Equal(272, widget.Rectangle.Right, 0.01);
        Assert.Equal(130, widget.Rectangle.Top, 0.01);
        var raw = Encoding.Latin1.GetString(bytes);
        Assert.Contains("/FT /Sig", raw, StringComparison.Ordinal);
        Assert.Contains("(Sig-1)", raw, StringComparison.Ordinal);

        // Assert: the second field of the same name is refused by one of the exceptions of the packages
        Assert.True(duplicate is ArgumentException or PdfSigningException, duplicate?.GetType().Name);
    }

    /// <summary>
    ///     Proves that custom document properties are written and read back exactly: text properties in the XMP metadata
    ///     under a namespace the caller names (white space, markup characters, non-ASCII text, and an emoji kept as given, in
    ///     the order of the packet), and custom entries of the information dictionary, with the standard entries unchanged.
    /// </summary>
    [Fact]
    public void PdfKit_CustomProperties_XmpAndInfo_AreWrittenAndReadBack()
    {
        // Arrange
        const string Namespace = "https://example.com/ns/report/1.0/";
        const string Note = "  a & <b> \"q\" \u00E9 \uD83D\uDE00\nline two  ";
        using var document = PdfDocument.Create();
        document.Info.Title = "The title";
        document.AddPage(PdfPageSize.Letter);

        // Act
        document.SetXmpProperty(Namespace, "rep", "DocNumber", "D-100");
        document.SetXmpProperty(Namespace, "rep", "Note", Note);
        document.Info.SetCustomEntry("DocNumber", "D-100");
        document.Info.SetCustomEntry("Note", Note);
        using var reopened = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CompressStreams = false }));

        // Assert
        Assert.Equal("D-100", reopened.FindXmpProperty(Namespace, "DocNumber"));
        Assert.Equal(Note, reopened.FindXmpProperty(Namespace, "Note"));
        Assert.Equal(["DocNumber", "Note"], reopened.GetXmpProperties(Namespace).Select(p => p.Key));
        Assert.Null(reopened.FindXmpProperty("https://example.com/ns/other/1.0/", "DocNumber"));
        var entries = reopened.Info.GetCustomEntries().ToDictionary(e => e.Key, e => e.Value);
        Assert.Equal(Note, entries["Note"]);
        Assert.Equal("D-100", entries["DocNumber"]);
        Assert.Equal("The title", reopened.Info.Title);
    }

    /// <summary>
    ///     Proves that a document with custom XMP properties, a custom information entry, and the PDF/UA identification
    ///     passes the PDF/A checker at the PDF/A-3 levels b and u (level a also needs a tagged document, which this test does not build), and that the extension schema
    ///     description of the property travels with it.
    /// </summary>
    [Theory]
    [InlineData(PdfAConformance.A3b)]
    [InlineData(PdfAConformance.A3u)]
    public void PdfKit_CustomProperties_PdfA3_PassTheCheckerWithTheExtensionSchema(PdfAConformance level)
    {
        // Arrange
        var date = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        document.StructureBuilder.EnablePdfUa("Archive");
        document.Info.CreationDate = date;
        document.Info.ModificationDate = date;
        document.AddPage(PdfPageSize.Letter);

        // Act: the order of the two calls is free
        document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "sha256:9f2c");
        document.Info.SetCustomEntry("Digest", "sha256:9f2c");
        document.EnablePdfA(level);
        using var reopened = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CompressStreams = false }));

        // Assert
        Assert.Empty(PdfAChecker.Check(reopened));
        Assert.Equal("sha256:9f2c", reopened.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest"));
        var raw = Encoding.Latin1.GetString(document.ToArray(new PdfSaveOptions { CompressStreams = false }));
        Assert.Contains("pdfaExtension:schemas", raw, StringComparison.Ordinal);
        Assert.Contains("Digest", raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves where the PDF/A checker objects to a custom property: against PDF/A-1b, PDF/A-2b, and PDF/A-3b neither the
    ///     XMP property nor the information entry is a finding, and against PDF/A-4 the information entry (the custom key) is reported as a forbidden
    ///     feature while the XMP property alone is not.
    /// </summary>
    [Fact]
    public void PdfKit_CustomProperties_InfoEntriesAreFlaggedAtPdfA4OnlyAndXmpIsNot()
    {
        // Arrange
        using var withInfo = PdfDocument.Create();
        using var xmpOnly = PdfDocument.Create();
        foreach (var document in new[] { withInfo, xmpOnly })
        {
            document.Language = "en-US";
            document.StructureBuilder.EnablePdfUa("Archive");
            document.AddPage(PdfPageSize.Letter);
            document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "sha256:9f2c");
        }

        withInfo.Info.SetCustomEntry("Digest", "sha256:9f2c");
        using var withInfoReopened = PdfDocument.Open(withInfo.ToArray());
        using var xmpOnlyReopened = PdfDocument.Open(xmpOnly.ToArray());

        // Act
        static int PropertyFindings(PdfDocument document, PdfAConformance level) =>
            PdfAChecker.Check(document, level).Count(issue => issue.Message.Contains("Digest", StringComparison.Ordinal));

        // Assert: no level of parts 1 to 3 has a finding about the property
        foreach (var level in new[] { PdfAConformance.A1b, PdfAConformance.A2b, PdfAConformance.A3b })
        {
            Assert.Equal(0, PropertyFindings(withInfoReopened, level));
            Assert.Equal(0, PropertyFindings(xmpOnlyReopened, level));
        }

        // Assert: PDF/A-4 forbids the entry of the information dictionary and has nothing against the XMP property
        Assert.Contains(PdfAChecker.Check(withInfoReopened, PdfAConformance.A4), issue => issue.Message.Contains("/Digest", StringComparison.Ordinal));
        Assert.DoesNotContain(PdfAChecker.Check(xmpOnlyReopened, PdfAConformance.A4), issue => issue.Message.Contains("Digest", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that custom properties written before signing are kept and intact: the signature verifies, covers the whole
    ///     file, and both places read back unchanged from the signed file.
    /// </summary>
    [Fact]
    public async Task PdfKit_CustomProperties_BeforeSigning_AreKeptAndIntact()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "sha256:9f2c");
        document.Info.SetCustomEntry("Digest", "sha256:9f2c");
        var unsigned = document.ToArray(new PdfSaveOptions { CompressStreams = false });
        using var key = System.Security.Cryptography.RSA.Create(2048);
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest(
            "CN=PrintMark test",
            key,
            System.Security.Cryptography.HashAlgorithmName.SHA256,
            System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        // Act
        var signed = await PdfDocumentSigner.SignAsync(unsigned, new PdfCertificateSigner(certificate), cancellationToken: TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(signed);
        using var reopened = PdfDocument.Open(signed);

        // Assert
        Assert.True(verification.AreAllIntact);
        Assert.Empty(verification.Issues);
        Assert.Equal("sha256:9f2c", reopened.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest"));
        Assert.Equal("sha256:9f2c", reopened.Info.GetCustomEntries().Single().Value);
    }

    /// <summary>
    ///     Proves what the PDF library refuses, which PrintMark checks before it asks: a name that is not an XML name without a
    ///     colon, a prefix that the library manages, a namespace that is not absolute or is managed, a value with a carriage
    ///     return or a control character, and a standard key of the information dictionary are an
    ///     <see cref="ArgumentException"/>; a key that is not a valid PDF name is not refused by the information entry.
    /// </summary>
    [Fact]
    public void PdfKit_CustomProperties_InvalidNamesAndValues_AreRefusedWithArgumentException()
    {
        // Arrange
        const string Namespace = "https://example.com/ns/report/1.0/";
        using var document = PdfDocument.Create();

        // Act / Assert: names, prefixes, namespaces, and values of the XMP property
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", "1a", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", "a b", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", "a:b", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", string.Empty, "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "dc", "Name", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "xml-a", "Name", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty("docs/ns", "rep", "Name", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty("http://purl.org/dc/elements/1.1/", "rep", "Name", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", "Name", "a\rb"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", "Name", "a\u0001b"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Namespace, "rep", "Name", "a" + (char)0xD800));

        // Act / Assert: the nine standard keys of the information dictionary
        foreach (var key in new[] { "Title", "Author", "Subject", "Keywords", "Creator", "Producer", "CreationDate", "ModDate", "Trapped" })
        {
            Assert.Throws<ArgumentException>(() => document.Info.SetCustomEntry(key, "v"));
        }

        // Act / Assert: valid values, including a tab, a line feed, an empty text, and a surrogate pair
        document.SetXmpProperty(Namespace, "rep", "Tab", "a\tb\nc");
        document.SetXmpProperty(Namespace, "rep", "Empty", string.Empty);
        document.SetXmpProperty(Namespace, "rep", "Emoji", "\uD83D\uDE00");
        Assert.Equal("a\tb\nc", document.FindXmpProperty(Namespace, "Tab"));
        Assert.Equal(string.Empty, document.FindXmpProperty(Namespace, "Empty"));
        Assert.Equal("\uD83D\uDE00", document.FindXmpProperty(Namespace, "Emoji"));
    }

    /// <summary>
    ///     Proves that a document with custom properties saves to the same bytes every time, and that setting the same value
    ///     again changes nothing.
    /// </summary>
    [Fact]
    public void PdfKit_CustomProperties_Save_IsDeterministic()
    {
        // Arrange
        static byte[] Build()
        {
            using var document = PdfDocument.Create();
            document.AddPage(PdfPageSize.Letter);
            document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "B", "2");
            document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "A", "1");
            document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "A", "1");
            document.Info.SetCustomEntry("A", "1");
            return document.ToArray();
        }

        // Act / Assert
        Assert.Equal(Build(), Build());
    }
}
