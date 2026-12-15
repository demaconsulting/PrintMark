using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests for how the Markdown parser reads pictures: an image on a line of its own becomes a figure with a caption,
///     Pandoc size attributes are read, diagram code blocks become figures, and an image in running text stays text.
/// </summary>
public class MarkdownParserFigureTests
{
    private static FigureBlock Figure(string markdown) => TableTestSupport.Parse(markdown).Document.Blocks.OfType<FigureBlock>().Single();

    /// <summary>
    ///     Proves that an image alone in a paragraph is a figure whose caption is its alternative text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_StandaloneImage_AltTextIsCaptionAndAlt()
    {
        // Act
        var result = TableTestSupport.Parse("![A cat on a mat](img/cat.png)\n");
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal("img/cat.png", figure.Picture.Path);
        Assert.Null(figure.Picture.Text);
        Assert.Equal(".png", figure.Picture.Extension);
        Assert.Equal("A cat on a mat", figure.Alt);
        Assert.Equal("A cat on a mat", InlineText.ToPlainText(figure.Caption));
        Assert.Null(figure.Fallback);
        Assert.Equal(1, figure.Line);
    }

    /// <summary>
    ///     Proves that an image without alternative text uses its title as caption and alternative text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_NoAlt_TitleIsCaption()
    {
        // Act
        var figure = Figure("![](cat.png \"The cat\")\n");

        // Assert
        Assert.Equal("The cat", figure.Alt);
        Assert.Equal("The cat", InlineText.ToPlainText(figure.Caption));
        Assert.Equal("The cat", figure.Picture.Title);
    }

    /// <summary>
    ///     Proves that an image with neither alternative text nor title is decorative: no alternative text, no caption.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_NoAltNoTitle_IsDecorative()
    {
        // Act
        var figure = Figure("![](cat.png)\n");

        // Assert
        Assert.Equal(string.Empty, figure.Alt);
        Assert.Empty(figure.Caption);
    }

    /// <summary>
    ///     Proves that formatting in the alternative text is kept in the caption while the alternative text is plain.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_FormattedAlt_CaptionKeepsFormatting()
    {
        // Act
        var figure = Figure("![The *big* cat](cat.png)\n");

        // Assert
        Assert.Equal("The big cat", figure.Alt);
        Assert.Contains(figure.Caption, inline => inline is Emphasis);
    }

    /// <summary>
    ///     Proves that Pandoc attributes after an image give its width and height, and are not left in the text.
    /// </summary>
    [Theory]
    [InlineData("{width=50%}", 50.0, "Percent", null)]
    [InlineData("{width=3in}", 3.0, "Inch", null)]
    [InlineData("{width=\"20mm\"}", 20.0, "Millimeter", null)]
    [InlineData("{width=200px}", 150.0, "Point", null)]
    [InlineData("{width=200}", 150.0, "Point", null)]
    [InlineData("{height=2cm}", null, null, 2.0)]
    public void MarkdownParser_Figure_PandocAttributes_ReadWidthAndHeight(string attributes, double? width, string? widthUnit, double? height)
    {
        // Act
        var result = TableTestSupport.Parse($"![Cap](cat.png){attributes}\n");
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));

        // Assert
        Assert.Empty(result.Diagnostics);
        if (width is { } expected)
        {
            Assert.Equal(new Length(expected, Enum.Parse<LengthUnit>(widthUnit!)), figure.Picture.Width);
        }
        else
        {
            Assert.Null(figure.Picture.Width);
        }

        Assert.Equal(height, figure.Picture.Height?.Value);
        Assert.Equal("Cap", InlineText.ToPlainText(figure.Caption));
    }

    /// <summary>
    ///     Proves that width and height can be given together, and that an invalid value is ignored.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_PandocAttributes_BothAndInvalid()
    {
        // Act
        var both = Figure("![Cap](cat.png){#fig:cat .wide width=40% height=2in}\n");
        var invalid = Figure("![Cap](cat.png){width=wide height=-3in}\n");

        // Assert
        Assert.Equal(new Length(40, LengthUnit.Percent), both.Picture.Width);
        Assert.Equal(new Length(2, LengthUnit.Inch), both.Picture.Height);
        Assert.Null(invalid.Picture.Width);
        Assert.Null(invalid.Picture.Height);
    }

    /// <summary>
    ///     Proves that an image in running text stays text (its alternative text) and is reported once as not placed.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_InlineImage_AltTextAndWarning()
    {
        // Act
        var result = TableTestSupport.Parse("See ![the cat](cat.png) for details.\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal("See the cat for details.", InlineText.ToPlainText(paragraph.Content));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedImage, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("own", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that Pandoc attributes after an image in running text are dropped with the image, not written as text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_InlineImageAttributes_DroppedWithImage()
    {
        // Act
        var result = TableTestSupport.Parse("See ![the cat](cat.png){width=50%} for details.\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal("See the cat for details.", InlineText.ToPlainText(paragraph.Content));
    }

    /// <summary>
    ///     Proves that two images in one paragraph, and text after an image, make no figure.
    /// </summary>
    [Theory]
    [InlineData("![a](a.png) ![b](b.png)")]
    [InlineData("![a](a.png) and more text")]
    [InlineData("text ![a](a.png)")]
    [InlineData("![a](a.png)\nnext line")]
    public void MarkdownParser_Figure_NotAlone_StaysParagraph(string markdown)
    {
        // Act
        var result = TableTestSupport.Parse(markdown);

        // Assert
        Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.NotEmpty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a remote image is never made a figure: its alternative text is written and it is reported.
    /// </summary>
    [Theory]
    [InlineData("https://example.org/cat.png")]
    [InlineData("data:image/png;base64,AAAA")]
    public void MarkdownParser_Figure_RemoteImage_NotFetchedAndReported(string url)
    {
        // Act
        var result = TableTestSupport.Parse($"![A remote cat]({url})\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Equal("A remote cat", InlineText.ToPlainText(paragraph.Content));
        Assert.Equal(DiagnosticCodes.UnsupportedImage, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the kind of a picture comes from the extension in lower case, with <c>.vl.json</c> counted as one
    ///     extension, and that percent escapes in the path are decoded.
    /// </summary>
    [Theory]
    [InlineData("a.PNG", ".png")]
    [InlineData("dir/chart.VL.json", ".vl.json")]
    [InlineData("flow.mmd", ".mmd")]
    [InlineData("plain", "")]
    public void MarkdownParser_Figure_Extension_LowerCase(string path, string extension)
    {
        // Act
        var figure = Figure($"![x]({path})\n");

        // Assert
        Assert.Equal(extension, figure.Picture.Extension);
        Assert.Equal("my pic.png", Figure("![x](my%20pic.png)\n").Picture.Path);
    }

    /// <summary>
    ///     Proves that fenced code blocks of the diagram languages become figures with the source as picture and the code
    ///     block as fallback.
    /// </summary>
    [Theory]
    [InlineData("mermaid", ".mmd")]
    [InlineData("plantuml", ".puml")]
    [InlineData("puml", ".puml")]
    [InlineData("vega-lite", ".vl.json")]
    [InlineData("vl", ".vl.json")]
    public void MarkdownParser_Figure_DiagramFence_BecomesFigure(string language, string extension)
    {
        // Act
        var result = TableTestSupport.Parse($"Intro.\n\n```{language}\nline one\nline two\n```\n");

        // Assert
        Assert.Empty(result.Diagnostics);
        var figure = Assert.IsType<FigureBlock>(result.Document.Blocks[1]);
        Assert.Null(figure.Picture.Path);
        Assert.Equal("line one\nline two", figure.Picture.Text);
        Assert.Equal(extension, figure.Picture.Extension);
        Assert.Equal("line one\nline two", figure.Fallback!.Text);
        Assert.Equal(language, figure.Fallback.Language);
        Assert.Empty(figure.Caption);
        Assert.EndsWith("diagram", figure.Alt, StringComparison.Ordinal);
        Assert.Equal(3, figure.Line);
    }

    /// <summary>
    ///     Proves that the rest of the info string gives the caption and size of a diagram, with or without braces.
    /// </summary>
    [Theory]
    [InlineData("mermaid {caption=\"Release gate\" width=60%}")]
    [InlineData("mermaid caption=\"Release gate\" width=60%")]
    public void MarkdownParser_Figure_DiagramAttributes_CaptionAndWidth(string info)
    {
        // Act
        var figure = Figure($"```{info}\ngraph TD\n```\n");

        // Assert
        Assert.Equal("Release gate", InlineText.ToPlainText(figure.Caption));
        Assert.Equal("Release gate", figure.Alt);
        Assert.Equal(new Length(60, LengthUnit.Percent), figure.Picture.Width);
        Assert.Equal("mermaid", figure.Fallback!.Language);
    }

    /// <summary>
    ///     Proves that an explicit alt attribute of a diagram is the alternative text.
    /// </summary>
    [Fact]
    public void MarkdownParser_Figure_DiagramAltAttribute_UsedAsAlt()
    {
        // Act
        var figure = Figure("```mermaid {caption=\"Flow\" alt=\"A flow from start to end\"}\ngraph TD\n```\n");

        // Assert
        Assert.Equal("A flow from start to end", figure.Alt);
        Assert.Equal("Flow", InlineText.ToPlainText(figure.Caption));
    }

    /// <summary>
    ///     Proves that code blocks of other languages, indented code, and a language that only starts like a diagram
    ///     language stay code blocks.
    /// </summary>
    [Theory]
    [InlineData("```csharp\nvar x = 1;\n```\n")]
    [InlineData("```mermaids\ngraph TD\n```\n")]
    [InlineData("```\nplain\n```\n")]
    [InlineData("    indented code\n")]
    public void MarkdownParser_Figure_OtherCode_Unchanged(string markdown)
    {
        // Act
        var result = TableTestSupport.Parse(markdown);

        // Assert
        Assert.IsType<CodeBlock>(Assert.Single(result.Document.Blocks));
        Assert.Empty(result.Diagnostics);
    }
}
