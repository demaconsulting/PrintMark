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
}
