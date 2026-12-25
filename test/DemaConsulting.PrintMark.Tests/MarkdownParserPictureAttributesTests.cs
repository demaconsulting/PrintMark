using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests of how the parser sorts the attributes written after a picture (a figure, an inline image, and a diagram
///     fence): the ones that PrintMark reads (<c>width</c>, <c>height</c>, <c>alt</c>, <c>caption</c>, an <c>#id</c>, a
///     <c>.class</c>), the options of the picture that CanvasNet reads (<c>theme</c>, <c>scale</c>, <c>size</c>,
///     <c>background</c>, <c>param-NAME</c>, and the others), and the rest, which is reported as PM0044 (a warning, and an
///     error in a strict project) so that an attribute that does nothing is never silent.
/// </summary>
public class MarkdownParserPictureAttributesTests
{
    private static ParseResult Parse(string text, bool strict = false)
    {
        var sources = new[] { new MarkdownSource("test.md", text) };
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, null, string.Empty, strict));
    }

    /// <summary>
    ///     Proves that the options of a picture are kept in the order and case written, and that none is reported, for each
    ///     name that CanvasNet reads, on a figure.
    /// </summary>
    /// <param name="attributes">The attributes as written between the braces.</param>
    [Theory]
    [InlineData("theme=dark")]
    [InlineData("scale=0.5")]
    [InlineData("size=200x100")]
    [InlineData("background=#ffeecc")]
    [InlineData("param-cutoff=4")]
    [InlineData("define-Width=20")]
    [InlineData("display=block")]
    [InlineData("page=2")]
    [InlineData("slide=2")]
    [InlineData("view=front azimuth=10 elevation=20 projection=ortho")]
    [InlineData("THEME=dark")]
    public void MarkdownParser_Parse_FigureWithPictureOptions_KeepsThemAndReportsNothing(string attributes)
    {
        // Act
        var result = Parse($"![x](a.png){{{attributes}}}\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal(
            attributes.Split(' ').Select(pair => pair.Split('=', 2)).Select(pair => (pair[0], pair[1])),
            figure.Picture.Options!.Select(pair => (pair.Key, pair.Value)));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the attributes of PrintMark (<c>width</c>, <c>height</c>, <c>alt</c>, <c>caption</c>, an id, and a
    ///     class) are not unknown, on a figure, an inline image, and a diagram fence.
    /// </summary>
    /// <param name="markdown">The Markdown with the attributes.</param>
    [Theory]
    [InlineData("![x](a.png){#fig:a width=50% height=2in alt=\"Alt\" caption=\"Cap\" .wide}\n")]
    [InlineData("Text ![x](a.png){width=50% height=2em alt=\"Alt\" .wide} text.\n")]
    [InlineData("```mermaid {#fig:a width=50% height=2in alt=\"Alt\" caption=\"Cap\" .wide}\nA --> B\n```\n")]
    [InlineData("```{.mermaid #fig:a width=50% caption=\"Cap\"}\nA --> B\n```\n")]
    [InlineData("```openscad draw\ncube(10);\n```\n")]
    public void MarkdownParser_Parse_AttributesOfPrintMark_AreNotUnknown(string markdown)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an attribute that nothing reads is PM0044 on a figure, on an inline image, and on a diagram fence in
    ///     both forms, naming the attribute and what it belongs to and listing what a picture takes, as a warning and as an
    ///     error in a strict project, once for the picture however many are unknown, and that the options that are read are
    ///     still kept.
    /// </summary>
    /// <param name="markdown">The Markdown with the attribute <c>foo</c>.</param>
    /// <param name="subject">What the message names the attributes as belonging to.</param>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData("![x](a.png){foo=1 theme=dark}\n", "the image 'a.png'", false)]
    [InlineData("![x](a.png){foo=1 theme=dark}\n", "the image 'a.png'", true)]
    [InlineData("See ![x](a.png){foo=1 theme=dark} here.\n", "the image 'a.png'", false)]
    [InlineData("See ![x](a.png){foo=1 theme=dark} here.\n", "the image 'a.png'", true)]
    [InlineData("```mermaid {foo=1 theme=dark}\nA --> B\n```\n", "a Mermaid diagram", false)]
    [InlineData("```{.mermaid foo=1 theme=dark}\nA --> B\n```\n", "a Mermaid diagram", true)]
    [InlineData("```{.openscad .draw foo=1 theme=dark}\ncube(10);\n```\n", "an OpenSCAD model", false)]
    [InlineData("```{.vl foo=1 theme=dark}\n{}\n```\n", "a Vega-Lite diagram", false)]
    public void MarkdownParser_Parse_UnknownAttribute_IsPM0044(string markdown, string subject, bool strict)
    {
        // Act
        var result = Parse(markdown, strict);

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, problem.Code);
        Assert.Equal("PM0044", problem.Code);
        Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains("'foo'", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'theme'", problem.Message.Split(". ")[0], StringComparison.Ordinal);
        Assert.Contains(subject, problem.Message, StringComparison.Ordinal);
        Assert.Contains("param-NAME", problem.Message, StringComparison.Ordinal);
        Assert.Equal(1, problem.Line);
    }

    /// <summary>
    ///     Proves that several unknown attributes and a bare word are one diagnostic that names each once, in the order written
    ///     and the case written, and that the diagnostic is reported for the line of the picture.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_SeveralUnknownAttributes_AreOneDiagnosticNamingEach()
    {
        // Act
        var result = Parse("Text\n\n![x](a.png){Foo=1 bar sparkle=2 Foo=3}\n");

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, problem.Code);
        Assert.Contains("'Foo', 'bar', 'sparkle' of the image 'a.png' are not picture options", problem.Message, StringComparison.Ordinal);
        Assert.Equal(3, problem.Line);
    }

    /// <summary>
    ///     Proves that the Pandoc-only attributes of a fence (<c>imageClass</c> and <c>format</c>) stay a note of severity
    ///     Info (PM0014), also when an unknown attribute is reported with them, and that <c>background</c> is a picture option
    ///     now (no longer PM0014).
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PandocOnlyAttributesWithAnUnknownOne_KeepTheirNote()
    {
        // Act
        var result = Parse("```{.mermaid imageClass=mermaid format=svg background=white foo=1}\nA --> B\n```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal([("background", "white")], figure.Picture.Options!.Select(pair => (pair.Key, pair.Value)));
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PandocKeyIgnored);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Contains("'imageclass'", note.Message, StringComparison.Ordinal);
        Assert.Contains("'format'", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'background'", note.Message, StringComparison.Ordinal);
        var unknown = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PictureOptionIgnored);
        Assert.Contains("'foo'", unknown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("imageclass", unknown.Message.Split(". ")[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>imageClass</c> and <c>format</c> on an image (not a fence) are unknown, because the Pandoc filter
    ///     reads them on a diagram fence only.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ImageClassOnAnImage_IsUnknown()
    {
        // Act
        var result = Parse("![x](a.png){imageClass=mermaid}\n");

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, problem.Code);
    }

    /// <summary>
    ///     Proves that an image that is written as text because it is remote, empty, or in a place that cannot hold a picture
    ///     is not also reported for its attributes: the one problem that is reported is that the picture is lost.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_RemoteImageWithUnknownAttribute_IsReportedOnceAsTheLostPicture()
    {
        // Act
        var result = Parse("![x](https://example.com/a.png){foo=1}\n");

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedImage, problem.Code);
    }

    /// <summary>
    ///     Proves that the fragment of the address is not an attribute: it is kept for CanvasNet, which reports a parameter
    ///     that the kind does not use, and the parser reports nothing for it.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FragmentParameters_AreLeftToCanvasNet()
    {
        // Act
        var result = Parse("![x](d.mmd#theme=dark&foo=1)\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal("theme=dark&foo=1", figure.Picture.Fragment);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that <c>dpi</c> is a picture option of a PDF page, a slide, and a Visio page (the issue's
    ///     <c>{page=1 dpi=96}</c>), on a figure and an inline image, in any case, kept in the order written, with nothing
    ///     reported even in a strict project, for the edges of the range (36 and 1200) and a fraction.
    /// </summary>
    /// <param name="markdown">The Markdown with the picture.</param>
    /// <param name="options">The options that are kept.</param>
    [Theory]
    [InlineData("![x](f.pdf){page=1 dpi=96}\n", "page=1 dpi=96")]
    [InlineData("![x](f.pdf){dpi=36}\n", "dpi=36")]
    [InlineData("![x](f.pdf){dpi=1200}\n", "dpi=1200")]
    [InlineData("![x](f.pdf){dpi=96.5}\n", "dpi=96.5")]
    [InlineData("![x](f.pdf){DPI=96}\n", "DPI=96")]
    [InlineData("![x](f.pptx){slide=2 dpi=150}\n", "slide=2 dpi=150")]
    [InlineData("![x](f.vsdx){page=1 dpi=150}\n", "page=1 dpi=150")]
    [InlineData("![x](f.vsdm){dpi=150}\n", "dpi=150")]
    [InlineData("![x](f.PDF){dpi=96}\n", "dpi=96")]
    [InlineData("See ![x](f.pdf){page=2 dpi=96} here.\n", "page=2 dpi=96")]
    [InlineData("![x](f.pdf#page=2){dpi=96}\n", "dpi=96")]
    public void MarkdownParser_Parse_DpiOfAPagePicture_IsKeptAndReportsNothing(string markdown, string options)
    {
        // Act
        var strict = Parse(markdown, strict: true);

        // Assert
        Assert.Empty(strict.Diagnostics);
        var picture = Assert.Single(strict.Document.Blocks) switch
        {
            FigureBlock figure => figure.Picture,
            Paragraph paragraph => paragraph.Content.OfType<InlineImage>().Single().Picture,
            var other => throw new InvalidOperationException(other.GetType().Name)
        };
        Assert.Equal(
            options.Split(' ').Select(pair => pair.Split('=', 2)).Select(pair => (pair[0], pair[1])),
            (picture.Options ?? []).Select(pair => (pair.Key, pair.Value)));
    }

    /// <summary>
    ///     Proves that a <c>dpi</c> that is not a number from 36 to 1200 is PM0044 with a message that says what is wrong with
    ///     it and which resolution is used instead, is left out of the options of the picture while the others are kept, and
    ///     is an error in a strict project.
    /// </summary>
    /// <param name="value">The value of <c>dpi</c>.</param>
    /// <param name="strict">Whether the project is strict.</param>
    [Theory]
    [InlineData("35", false)]
    [InlineData("35.9", false)]
    [InlineData("1201", false)]
    [InlineData("0", false)]
    [InlineData("-96", false)]
    [InlineData("abc", false)]
    [InlineData("96dpi", false)]
    [InlineData("1201", true)]
    [InlineData("abc", true)]
    public void MarkdownParser_Parse_DpiOutOfRangeOrNotANumber_IsPM0044(string value, bool strict)
    {
        // Act
        var result = Parse($"![x](f.pdf){{page=1 dpi={value}}}\n", strict);

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, problem.Code);
        Assert.Equal(strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains($"'dpi={value}'", problem.Message, StringComparison.Ordinal);
        Assert.Contains("is not a number from 36 to 1200", problem.Message, StringComparison.Ordinal);
        Assert.Contains("figure style", problem.Message, StringComparison.Ordinal);
        Assert.Contains("the image 'f.pdf'", problem.Message, StringComparison.Ordinal);
        Assert.Equal(1, problem.Line);
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal([new KeyValuePair<string, string>("page", "1")], figure.Picture.Options);
    }

    /// <summary>
    ///     Proves that a <c>dpi</c> on a picture that has no resolution (a raster file, an SVG file, a diagram, an equation,
    ///     a model) is PM0044 that says which kinds take it, on a figure, an inline image, and a diagram fence, and is not
    ///     kept.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <param name="kind">The kind the message names.</param>
    [Theory]
    [InlineData("![x](a.png){dpi=96}\n", "png")]
    [InlineData("![x](a.svg){dpi=96}\n", "svg")]
    [InlineData("See ![x](a.png){dpi=96} here.\n", "png")]
    [InlineData("![x](a.mmd){dpi=96}\n", "mmd")]
    [InlineData("```mermaid {dpi=96}\nA --> B\n```\n", "mmd")]
    [InlineData("```mathml {dpi=96}\n<math><mi>x</mi></math>\n```\n", "mml")]
    public void MarkdownParser_Parse_DpiOnAPictureWithoutResolution_IsPM0044(string markdown, string kind)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, problem.Code);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains("'dpi=96'", problem.Message, StringComparison.Ordinal);
        Assert.Contains($"is not used by a '{kind}' picture", problem.Message, StringComparison.Ordinal);
        Assert.Contains("PDF file, a PowerPoint slide, and a Visio page", problem.Message, StringComparison.Ordinal);
        var options = Assert.Single(result.Document.Blocks) switch
        {
            FigureBlock figure => figure.Picture.Options,
            Paragraph paragraph => paragraph.Content.OfType<InlineImage>().Single().Picture.Options,
            var other => throw new InvalidOperationException(other.GetType().Name)
        };
        Assert.Null(options);
    }

    /// <summary>
    ///     Proves that when <c>dpi</c> is written twice the bad one is reported and the good one is kept, and that the message
    ///     of an unknown attribute now lists <c>dpi</c> among what a picture takes.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_DpiWrittenTwice_ReportsTheBadOneAndKeepsTheGoodOne()
    {
        // Act
        var result = Parse("![x](f.pdf){dpi=abc dpi=96 foo=1}\n");

        // Assert
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("'dpi=abc'", StringComparison.Ordinal));
        var unknown = Assert.Single(result.Diagnostics, d => d.Message.Contains("'foo'", StringComparison.Ordinal));
        Assert.Contains("dpi (a PDF, slide, or Visio page)", unknown.Message, StringComparison.Ordinal);
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal([new KeyValuePair<string, string>("dpi", "96")], figure.Picture.Options);
    }
}
