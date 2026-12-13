using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Subsystem-level tests for Rendering: documents go through layout and then through the whole rendering subsystem,
///     and the resulting PDF files are read back with the PDF library the way a consumer or an accessibility checker
///     would read them.
/// </summary>
public class RenderingSubsystemTests
{
    /// <summary>
    ///     Renders a document with the built-in theme.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="settings">The settings; plain defaults when omitted.</param>
    /// <returns>The file read back.</returns>
    private static PdfReadback Render(Document document, RenderSettings? settings = null)
    {
        var layout = Paginator.Paginate(document, DefaultTheme(), FontLibrary.Default, "Test");
        return PdfReadback.Open(PdfRenderer.Render(layout, settings ?? RenderingTestSupport.Settings()).Bytes);
    }

    /// <summary>
    ///     Builds a document that uses every kind of block and spans several pages.
    /// </summary>
    /// <returns>The document.</returns>
    private static Document MixedDocument() => Doc(
        Head(1, "Chapter"),
        Para(Words(300)),
        Head(2, "Section"),
        ListOf(false, true, Words(20), Words(30)),
        Quote(Para(Words(40)), Para("second")),
        Code(string.Join('\n', Enumerable.Range(1, 30).Select(i => $"code line {i}"))),
        Rule(),
        ListOf(true, false, "one", "two"),
        Para(Words(500)));

    /// <summary>
    ///     Proves that a document with every kind of block is rendered as a tagged file with the matching structure types
    ///     and no finding of the accessibility checker, over several pages.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_MixedDocument_IsTaggedAndAccessibilityClean()
    {
        // Act
        using var pdf = Render(MixedDocument());

        // Assert
        Assert.True(pdf.PageCount > 1);
        var types = pdf.Elements.Select(e => e.Type).ToList();
        foreach (var expected in new[] { "Document", "H1", "H2", "P", "L", "LI", "Lbl", "LBody", "BlockQuote", "Code" })
        {
            Assert.Contains(expected, types);
        }

        Assert.Equal("Document", types[0]);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a paragraph that runs over page breaks is one paragraph element whose content is on several pages,
    ///     and that a code block that does so is one code element.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_ElementsOverPageBreaks_StayOneElement()
    {
        // Arrange: a paragraph and a code block that are each longer than a page
        var document = Doc(Para(Words(1500)), Code(string.Join('\n', Enumerable.Range(1, 120).Select(i => $"line {i}"))));

        // Act
        using var pdf = Render(document);

        // Assert
        Assert.True(pdf.PageCount >= 3);
        var paragraph = Assert.Single(pdf.Elements, e => e.Type == "P");
        var code = Assert.Single(pdf.Elements, e => e.Type == "Code");
        Assert.True(paragraph.PageCount >= 2);
        Assert.True(code.PageCount >= 2);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that heading levels are normalized in the tags (the first heading is level 1 and none is more than one
    ///     level deeper than the one before) while the sizes follow the level as written.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_SkippedHeadingLevels_AreNormalizedInTagsButNotInSize()
    {
        // Arrange: a document that starts at level 3, skips to 5, goes back to 3, and ends at 1
        var document = Doc(Head(3, "Third"), Head(5, "Fifth"), Head(3, "Third again"), Head(1, "First"));

        // Act
        using var pdf = Render(document);

        // Assert: tags H1, H2, H1, H1 and sizes of levels 3, 5, 3, 1
        Assert.Equal(["H1", "H2", "H1", "H1"], pdf.Elements.Where(e => e.Type.Length == 2 && e.Type[0] == 'H').Select(e => e.Type));
        var theme = DefaultTheme();
        var sizes = pdf.Lines(0).Where(l => l.Top > 60 && l.Bottom < 730).Select(l => l.FontSize).ToList();
        Assert.Equal([theme.GetHeading(3).Text.Size, theme.GetHeading(5).Text.Size, theme.GetHeading(3).Text.Size, theme.GetHeading(1).Text.Size], sizes);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a link that wraps over several lines is a single link element with a clickable area on each of
    ///     its lines, and that the paragraph around it keeps its text.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_WrappedLink_IsOneLinkWithAnAreaPerLine()
    {
        // Arrange: a paragraph whose link text is long enough to wrap
        var linkText = string.Join(' ', Enumerable.Repeat("linked words", 25));
        var document = Doc(ParaOf(new TextRun("Before "), new Link("https://example.com/long", [new TextRun(linkText)]), new TextRun(" after.")));

        // Act
        using var pdf = Render(document);

        // Assert
        var links = pdf.Links(0);
        Assert.True(links.Count >= 3);
        Assert.All(links, link => Assert.Equal("URI", link.Action?.Type?.Value));
        var element = Assert.Single(pdf.Elements, e => e.Type == "Link");
        Assert.Equal(linkText, element.Text.Replace("  ", " ", StringComparison.Ordinal));
        Assert.Equal("Before " + linkText + " after.", Assert.Single(pdf.Elements, e => e.Type == "P").Text);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that all text of the document is in the structure or is page decoration: header and footer are on every
    ///     page but not in the structure, and the checker finds no untagged content.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_PageDecoration_IsArtifactNotStructure()
    {
        // Act
        using var pdf = Render(MixedDocument());

        // Assert
        for (var page = 0; page < pdf.PageCount; page++)
        {
            Assert.Contains(pdf.Lines(page), l => l.Text == $"Page {page + 1} of {pdf.PageCount}");
        }

        Assert.DoesNotContain("Page 1 of", pdf.Elements[0].Text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that justified lines are drawn with the widened spaces: every line but the last of a justified paragraph
    ///     ends at the right margin in the file, and the words are unchanged.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_JustifiedParagraph_DrawsFullLines()
    {
        // Arrange: a theme that justifies the body text, and a paragraph of many lines
        var theme = DefaultTheme();
        theme = theme with { Body = theme.Body with { Alignment = TextAlignment.Justify } };
        var text = Words(120);
        var layout = Paginator.Paginate(Doc(Para(text)), theme, FontLibrary.Default, "T");

        // Act
        using var pdf = PdfReadback.Open(PdfRenderer.Render(layout, RenderingTestSupport.Settings()).Bytes);

        // Assert: the lines of the file are the lines of the layout, full except the last
        var lines = pdf.Lines(0).Where(l => l.Top > 71 && l.Bottom < 721).ToList();
        Assert.True(lines.Count > 4);
        Assert.All(lines.Take(lines.Count - 1), l => Assert.Equal(theme.Page.Width - theme.Page.Margins.Right, l.Right, 1.5));
        Assert.True(lines[^1].Right < theme.Page.Width - theme.Page.Margins.Right - 20);
        Assert.Equal(text, string.Join(' ', lines.Select(l => l.Text)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the decorations of a document (a rule, a quotation bar, a code panel, and a strike-through line)
    ///     are drawn as rectangles, and that they are artifacts: the structure holds only the content, and the checker
    ///     finds no untagged content.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Decorations_AreDrawnAsArtifacts()
    {
        // Arrange: one of each decorated block, and a struck-through word
        var document = Doc(
            Para("before"),
            Rule(),
            Quote(Para("quoted")),
            Code("a\nb"),
            ParaOf(new TextRun("kept "), new Strikethrough([new TextRun("struck")])));

        // Act
        using var pdf = Render(document);

        // Assert: a rule across the width, a bar, panels for the code lines, and a thin line through the struck word
        var rectangles = pdf.Rectangles(0);
        var width = DefaultTheme().Page.ContentWidth;
        Assert.Contains(rectangles, r => Math.Abs(r.Width - width) < 0.01 && r.Height < 2);
        Assert.Contains(rectangles, r => r.Width < 5 && r.Height > 10);
        Assert.Single(rectangles, r => Math.Abs(r.Width - width) < 0.01 && r.Height > 10);
        Assert.Contains(rectangles, r => r.Width < width / 2 && r.Height < 2);
        Assert.Contains("BDC", pdf.Operators(0));

        // Assert: none of it is in the structure, and nothing is left untagged
        Assert.DoesNotContain(pdf.Elements, e => e.Type is "Figure" or "Artifact");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the fonts of the document are embedded as subsets (and not the whole font files), with the faces
    ///     the document uses.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_Fonts_AreEmbeddedAsSubsets()
    {
        // Act
        using var pdf = Render(MixedDocument());

        // Assert: every glyph is from a subset of a Liberation face, and several faces are used
        var fonts = Enumerable.Range(0, pdf.PageCount).SelectMany(pdf.Letters).Select(l => l.FontName).Distinct().ToList();
        Assert.True(fonts.Count >= 3);
        Assert.All(fonts, name => Assert.Matches("^[A-Z]{6}\\+Liberation(Sans|Mono)", name));
        Assert.True(pdf.Bytes.Length < 400_000);
    }

    /// <summary>
    ///     Proves that rendering is deterministic: the same layout gives the same bytes, also from separate layouts of the
    ///     same document.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_SameDocumentTwice_GivesIdenticalBytes()
    {
        // Arrange
        var theme = DefaultTheme();

        // Act: lay out twice and render each
        var first = PdfRenderer.Render(Paginator.Paginate(MixedDocument(), theme, FontLibrary.Default, "T"), RenderingTestSupport.Settings());
        var second = PdfRenderer.Render(Paginator.Paginate(MixedDocument(), theme, FontLibrary.Default, "T"), RenderingTestSupport.Settings());

        // Assert
        Assert.Equal(first.Bytes, second.Bytes);
    }

    /// <summary>
    ///     Proves that the title, language, and metadata reach the file for a document that went through layout, and that a
    ///     theme with a different page size gives pages of that size.
    /// </summary>
    [Fact]
    public void RenderingSubsystem_Render_MetadataAndPageSize_ReachTheFile()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.A4);
        var layout = Paginator.Paginate(Doc(Para("text")), theme, FontLibrary.Default, "Doc");
        var settings = new RenderSettings("Doc", "Me", null, ["x"], "nl-NL", null);

        // Act
        using var pdf = PdfReadback.Open(PdfRenderer.Render(layout, settings).Bytes);

        // Assert
        Assert.Equal(595.28, pdf.Document.Pages[0].MediaBox.Width, 0.01);
        Assert.Equal("Doc", pdf.Document.Info.Title);
        Assert.Equal("Me", pdf.Document.Info.Author);
        Assert.Equal("nl-NL", pdf.Document.Language);
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
