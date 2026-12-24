namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests of how the parser reads the address and the attributes of a picture of any kind that CanvasNet draws: the
///     fragment after the first <c>#</c> (<c>report.pdf#page=2</c>) is split from the path before it is resolved, the
///     parameters written after the image (<c>{page=2}</c>) are kept in the order and case written, and the fence
///     <c>openscad</c> is a model only when it asks to be drawn.
/// </summary>
public class MarkdownParserPictureFragmentTests
{
    private static ParseResult Parse(string text) => MarkdownParser.Parse([new MarkdownSource("test.md", text)]);

    private static PictureRef Picture(string markdown) =>
        Assert.IsType<FigureBlock>(Assert.Single(Parse(markdown).Document.Blocks)).Picture;

    /// <summary>
    ///     Proves that the fragment is split from the path at the first <c>#</c>, the extension is read from the path alone,
    ///     and the fragment is kept as written, for every kind that has fragments.
    /// </summary>
    /// <param name="address">The address as written in the Markdown.</param>
    /// <param name="path">The expected path.</param>
    /// <param name="extension">The expected extension.</param>
    /// <param name="fragment">The expected fragment.</param>
    [Theory]
    [InlineData("report.pdf#page=2", "report.pdf", ".pdf", "page=2")]
    [InlineData("deck.pptx#slide=3", "deck.pptx", ".pptx", "slide=3")]
    [InlineData("flow.vsdx#page=1", "flow.vsdx", ".vsdx", "page=1")]
    [InlineData("flow.vsdm#page=2", "flow.vsdm", ".vsdm", "page=2")]
    [InlineData("part.scad#view=front", "part.scad", ".scad", "view=front")]
    [InlineData("part.scad#view=top&azimuth=30", "part.scad", ".scad", "view=top&azimuth=30")]
    [InlineData("eq.mml#display=block", "eq.mml", ".mml", "display=block")]
    [InlineData("chart.vl.json#param.cutoff=4", "chart.vl.json", ".vl.json", "param.cutoff=4")]
    [InlineData("img/Report.PDF#page=2", "img/Report.PDF", ".pdf", "page=2")]
    [InlineData("a.pdf#page=2#extra", "a.pdf", ".pdf", "page=2#extra")]
    [InlineData("a.pdf#page=%32", "a.pdf", ".pdf", "page=%32")]
    public void MarkdownParser_Parse_PictureAddress_SplitsTheFragmentAtTheFirstHash(string address, string path, string extension, string fragment)
    {
        // Act
        var picture = Picture($"![x]({address})\n");

        // Assert
        Assert.Equal(path, picture.Path);
        Assert.Equal(extension, picture.Extension);
        Assert.Equal(fragment, picture.Fragment);
        Assert.Null(picture.Options);
    }

    /// <summary>
    ///     Proves that an address without a fragment, or with an empty one, has none, and that the path is percent-decoded but
    ///     the fragment is not (a <c>#</c> in a file name is written <c>%23</c>).
    /// </summary>
    /// <param name="address">The address as written.</param>
    /// <param name="path">The expected path.</param>
    /// <param name="fragment">The expected fragment.</param>
    [Theory]
    [InlineData("img/cat.png", "img/cat.png", null)]
    [InlineData("report.pdf#", "report.pdf", null)]
    [InlineData("my%20report.pdf#page=2", "my report.pdf", "page=2")]
    [InlineData("a%23b.pdf#page=2", "a#b.pdf", "page=2")]
    public void MarkdownParser_Parse_PictureAddress_DecodesThePathButNotTheFragment(string address, string path, string? fragment)
    {
        // Act
        var picture = Picture($"![x]({address})\n");

        // Assert
        Assert.Equal(path, picture.Path);
        Assert.Equal(fragment, picture.Fragment);
    }

    /// <summary>
    ///     Proves that the display text of a message names the address with its fragment.
    /// </summary>
    [Fact]
    public void PictureRef_DisplayPath_NamesThePathAndTheFragment()
    {
        // Act
        var withFragment = Picture("![x](a.pdf#page=2)\n");
        var without = Picture("![x](a.pdf)\n");

        // Assert
        Assert.Equal("a.pdf#page=2", withFragment.DisplayPath);
        Assert.Equal("a.pdf", without.DisplayPath);
    }

    /// <summary>
    ///     Proves that the parameters of the picture written after the image are kept in the order and with the case written
    ///     (the name of a model variable is case sensitive), and that the other attributes are not among them.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PictureAttributes_KeepsTheParametersInOrderAndCase()
    {
        // Act
        var picture = Picture("![x](part.scad){#fig:p width=50% view=top define-Width=20 param-Cutoff=4 page=2 caption=\"No\"}\n");

        // Assert
        Assert.Equal(
            [("view", "top"), ("define-Width", "20"), ("param-Cutoff", "4"), ("page", "2")],
            picture.Options!.Select(pair => (pair.Key, pair.Value)));
        Assert.NotNull(picture.Width);
        Assert.Null(picture.Fragment);
    }

    /// <summary>
    ///     Proves that both forms can be written, that each is kept as it is (CanvasNet gives the fragment the last word), and
    ///     that an image with only the fragment has no options.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PictureFragmentAndAttributes_BothKept()
    {
        // Act
        var picture = Picture("![x](report.pdf#page=1){page=2}\n");

        // Assert
        Assert.Equal("page=1", picture.Fragment);
        Assert.Equal([("page", "2")], picture.Options!.Select(pair => (pair.Key, pair.Value)));
    }

    /// <summary>
    ///     Proves that an image that is part of a line of text keeps its fragment and the attributes that follow it.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_InlinePicture_KeepsTheFragmentAndTheAttributes()
    {
        // Act
        var result = Parse("See ![a](a.pdf#page=3) and ![b](b.vsdx){page=2} here.\n");

        // Assert
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        var images = paragraph.Content.OfType<InlineImage>().ToList();
        Assert.Equal(2, images.Count);
        Assert.Equal(("a.pdf", "page=3"), (images[0].Picture.Path, images[0].Picture.Fragment));
        Assert.Equal(("b.vsdx", (string?)null), (images[1].Picture.Path, images[1].Picture.Fragment));
        Assert.Equal([("page", "2")], images[1].Picture.Options!.Select(pair => (pair.Key, pair.Value)));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a remote address is still never a picture, with or without a fragment.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_RemotePictureWithFragment_StillNeverFetched()
    {
        // Act
        var result = Parse("![x](https://example.com/a.pdf#page=2)\n");

        // Assert
        Assert.IsType<Paragraph>(Assert.Single(result.Document.Blocks));
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedImage);
    }

    /// <summary>
    ///     Proves that the fence <c>openscad</c> is drawn as a model when it has the class <c>draw</c> in the Pandoc form or
    ///     the word <c>draw</c> in the plain form, with the parameters of the picture, and that the aliases and the case of the
    ///     language are accepted.
    /// </summary>
    /// <param name="fence">The opening line of the fence.</param>
    [Theory]
    [InlineData("```{.openscad .draw}")]
    [InlineData("```{.draw .openscad}")]
    [InlineData("```{.OpenSCAD .draw}")]
    [InlineData("```{.scad .draw}")]
    [InlineData("```openscad draw")]
    [InlineData("```scad {.draw}")]
    public void MarkdownParser_Parse_OpenScadFenceWithDraw_IsAModelFigure(string fence)
    {
        // Act
        var result = Parse($"{fence}\ncube(10);\n```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal(".scad", figure.Picture.Extension);
        Assert.Equal("cube(10);", figure.Picture.Text);
        Assert.Equal("OpenSCAD model", figure.Alt);
        Assert.NotNull(figure.Fallback);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an <c>openscad</c> fence without the request to be drawn stays a code block, because it is common in
    ///     documentation as highlighted code.
    /// </summary>
    /// <param name="fence">The opening line of the fence.</param>
    [Theory]
    [InlineData("```openscad")]
    [InlineData("```{.openscad}")]
    [InlineData("```scad")]
    public void MarkdownParser_Parse_OpenScadFenceWithoutDraw_StaysCode(string fence)
    {
        // Act
        var result = Parse($"{fence}\ncube(10);\n```\n");

        // Assert
        Assert.IsType<CodeBlock>(Assert.Single(result.Document.Blocks));
    }

    /// <summary>
    ///     Proves that the parameters of a model, a chart, and a diagram written in the fence are read as the parameters of the
    ///     picture, are not reported as attributes that have no effect, and that the attributes that only a Pandoc filter uses
    ///     still are.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_DiagramFenceParameters_ArePictureOptionsNotIgnored()
    {
        // Act
        var result = Parse("```{.openscad .draw view=front define-Width=20 caption=\"Part\" imageClass=x}\ncube(10);\n```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal([("view", "front"), ("define-Width", "20")], figure.Picture.Options!.Select(pair => (pair.Key, pair.Value)));
        var note = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.PandocKeyIgnored, note.Code);
        Assert.Contains("imageclass", note.Message, StringComparison.Ordinal);
        Assert.Contains("an OpenSCAD model", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("view", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a Mermaid fence with a theme passes it on as a parameter of the picture.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MermaidFenceWithTheme_PassesTheTheme()
    {
        // Act
        var result = Parse("```mermaid {theme=dark}\nflowchart LR\n  A --> B\n```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal([("theme", "dark")], figure.Picture.Options!.Select(pair => (pair.Key, pair.Value)));
        Assert.Empty(result.Diagnostics);
    }
}
