using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests of the diagram fences that Pandoc writes with attribute braces (<c>```{.mermaid caption="x"}</c>): they
///     are read as the same figure as the plain form, the label and the caption are read, the attributes that only a Pandoc
///     filter uses are reported as information, and a fence that is not a diagram stays code.
/// </summary>
public class MarkdownParserBraceDiagramTests
{
    private static ParseResult Parse(string text) => MarkdownParser.Parse([new MarkdownSource("test.md", text)]);

    /// <summary>
    ///     Proves that the brace form of every diagram language is a figure with the caption, the size, and the source.
    /// </summary>
    [Theory]
    [InlineData("mermaid", ".mmd")]
    [InlineData("plantuml", ".puml")]
    [InlineData("puml", ".puml")]
    [InlineData("vega-lite", ".vl.json")]
    [InlineData("Mermaid", ".mmd")]
    public void MarkdownParser_Parse_BraceDiagramFence_IsAFigure(string language, string extension)
    {
        // Act
        var result = Parse($"```{{.{language} caption=\"Brace form\" width=50%}}\nsource text\n```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(extension, figure.Picture.Extension);
        Assert.Equal("source text", figure.Picture.Text);
        Assert.Equal("Brace form", InlineText.ToPlainText(figure.Caption));
        Assert.NotNull(figure.Picture.Width);
        Assert.Null(figure.Fallback!.Options);
    }

    /// <summary>
    ///     Proves that the brace form and the plain form give the same figure, and that a block with no attribute and a
    ///     block with a class before the diagram class are figures too.
    /// </summary>
    [Theory]
    [InlineData("```{.mermaid}\nA --> B\n```\n")]
    [InlineData("``` {.mermaid}\nA --> B\n```\n")]
    [InlineData("```{ .mermaid }\nA --> B\n```\n")]
    [InlineData("```{.foo .mermaid}\nA --> B\n```\n")]
    [InlineData("```mermaid\nA --> B\n```\n")]
    public void MarkdownParser_Parse_BraceDiagramFence_EqualsThePlainForm(string markdown)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal(".mmd", figure.Picture.Extension);
        Assert.Equal("A --> B", figure.Picture.Text);
        Assert.Equal("Mermaid diagram", figure.Alt);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a label in the braces is the label of the figure, before or after the class, in both forms.
    /// </summary>
    [Theory]
    [InlineData("```{.mermaid #fig:flow caption=\"Flow\"}\nA --> B\n```\n")]
    [InlineData("```{#fig:flow .mermaid caption=\"Flow\"}\nA --> B\n```\n")]
    [InlineData("```mermaid {#fig:flow caption=\"Flow\"}\nA --> B\n```\n")]
    public void MarkdownParser_Parse_BraceDiagramFence_ReadsTheLabel(string markdown)
    {
        // Act
        var figure = Assert.IsType<FigureBlock>(Assert.Single(Parse(markdown).Document.Blocks));

        // Assert
        Assert.Equal("fig:flow", figure.Label);
        Assert.Equal("Flow", InlineText.ToPlainText(figure.Caption));
    }

    /// <summary>
    ///     Proves that the attributes that only a Pandoc filter reads (<c>imageClass</c> and <c>format</c>) are one note of
    ///     severity Info with the names, in the brace form and in the plain form, and that the attributes that PrintMark uses
    ///     (<c>caption</c>, <c>width</c>, and <c>background</c>, which is applied) are not reported.
    /// </summary>
    [Theory]
    [InlineData("```{.mermaid caption=\"x\" width=60% imageClass=mermaid format=svg background=transparent}\nA --> B\n```\n")]
    [InlineData("```mermaid caption=\"x\" width=60% imageClass=mermaid format=svg background=transparent\nA --> B\n```\n")]
    public void MarkdownParser_Parse_PandocOnlyAttributes_AreInfoOnly(string markdown)
    {
        // Act
        var result = Parse(markdown);

        // Assert
        Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        var note = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Equal(DiagnosticCodes.PandocKeyIgnored, note.Code);
        Assert.Equal(1, note.Line);
        Assert.Contains("'imageclass'", note.Message, StringComparison.Ordinal);
        Assert.Contains("'format'", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'background'", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'caption'", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'width'", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a brace fence whose classes name no diagram is still code, and that its language is kept.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_BraceFenceOfCode_StaysCode()
    {
        // Act
        var result = Parse("```{.cs caption=\"Code\"}\nvar x = 1;\n```\n");

        // Assert
        var code = Assert.IsType<CodeBlock>(Assert.Single(result.Document.Blocks));
        Assert.Equal("cs", code.Language);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a diagram in a footnote, which cannot hold a figure, is reported as a diagram that is not drawn
    ///     (PM0026), an error in a strict project and a warning otherwise.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Warning)]
    [InlineData(true, DiagnosticSeverity.Error)]
    public void MarkdownParser_Parse_DiagramInFootnote_IsPM0026(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        var sources = new[] { new MarkdownSource("note.md", "Text[^1].\n\n[^1]: Note.\n\n    ```{.mermaid}\n    A --> B\n    ```\n") };

        // Act
        var result = MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, null, string.Empty, strict), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(severity, problem.Severity);
        Assert.Contains("footnote [1]", problem.Message, StringComparison.Ordinal);
    }

    private const string Equation = "<math><mi>x</mi><mo>=</mo><mn>1</mn></math>";

    /// <summary>
    ///     Proves that a MathML fence, in every spelling of the language and of the class, is a figure with the extension
    ///     <c>.mml</c>, the source, and the default alternative text "MathML equation", and is reported as nothing.
    /// </summary>
    [Theory]
    [InlineData("```mathml\n{0}\n```\n")]
    [InlineData("```MathML\n{0}\n```\n")]
    [InlineData("```mml\n{0}\n```\n")]
    [InlineData("```{.mathml}\n{0}\n```\n")]
    [InlineData("``` {.MathML}\n{0}\n```\n")]
    [InlineData("```{.foo .mml}\n{0}\n```\n")]
    public void MarkdownParser_Parse_MathMlFence_IsAnEquationFigure(string template)
    {
        // Act
        var result = Parse(template.Replace("{0}", Equation, StringComparison.Ordinal));

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(".mml", figure.Picture.Extension);
        Assert.Null(figure.Picture.Path);
        Assert.Equal(Equation, figure.Picture.Text);
        Assert.Equal("MathML equation", figure.Alt);
        Assert.Empty(figure.Caption);
        Assert.Equal(Equation, figure.Fallback!.Text);
    }

    /// <summary>
    ///     Proves that the caption, the width, the alternative text, the label, and the display option of a MathML fence are
    ///     read as for the other diagram fences, in the brace form and in the plain form.
    /// </summary>
    [Theory]
    [InlineData("```{.mathml caption=\"An equation\" width=50% alt=\"x equals one\" #eq:one display=block}\n")]
    [InlineData("```mathml {caption=\"An equation\" width=50% alt=\"x equals one\" #eq:one display=block}\n")]
    [InlineData("```mathml caption=\"An equation\" width=50% alt=\"x equals one\" #eq:one display=block\n")]
    public void MarkdownParser_Parse_MathMlFence_ReadsTheAttributes(string opening)
    {
        // Act
        var result = Parse(opening + Equation + "\n```\n");

        // Assert: nothing is reported (display is an option of an equation), the caption does not replace the alt
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Empty(result.Diagnostics);
        Assert.Equal("An equation", InlineText.ToPlainText(figure.Caption));
        Assert.Equal("x equals one", figure.Alt);
        Assert.Equal("eq:one", figure.Label);
        Assert.NotNull(figure.Picture.Width);
        Assert.Contains(new KeyValuePair<string, string>("display", "block"), figure.Picture.Options!);
    }

    /// <summary>
    ///     Proves that the caption is the alternative text when there is no <c>alt</c>, and that an extra class
    ///     (<c>.draw</c>) is ignored.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MathMlFence_CaptionIsTheAltAndExtraClassesAreIgnored()
    {
        // Act
        var result = Parse("```{.mathml .draw caption=\"An equation\"}\n" + Equation + "\n```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        Assert.Empty(result.Diagnostics);
        Assert.Equal("An equation", figure.Alt);
    }

    /// <summary>
    ///     Proves that an attribute that is not an option of a picture is reported against "a MathML equation".
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MathMlFence_UnknownAttribute_NamesTheEquation()
    {
        // Act
        var result = Parse("```{.mathml bogus=1}\n" + Equation + "\n```\n");

        // Assert
        Assert.IsType<FigureBlock>(Assert.Single(result.Document.Blocks));
        var note = Assert.Single(result.Diagnostics);
        Assert.Contains("a MathML equation", note.Message, StringComparison.Ordinal);
        Assert.Contains("bogus", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an empty MathML fence is still a figure (the renderer reports that it cannot be drawn), and that a
    ///     MathML fence in a list item and in a block quotation is a figure like the other diagram fences.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MathMlFence_EmptyAndNested()
    {
        // Act
        var empty = Parse("```mathml\n```\n");
        var nested = Parse("- Item\n\n  ```mathml\n  " + Equation + "\n  ```\n\n> ```mathml\n> " + Equation + "\n> ```\n");

        // Assert
        var figure = Assert.IsType<FigureBlock>(Assert.Single(empty.Document.Blocks));
        Assert.Equal(string.Empty, figure.Picture.Text);
        Assert.Empty(empty.Diagnostics);
        Assert.Empty(nested.Diagnostics);
        var list = Assert.IsType<ListBlock>(nested.Document.Blocks[0]);
        Assert.IsType<FigureBlock>(list.Items[0].Blocks[1]);
        var quote = Assert.IsType<BlockQuote>(nested.Document.Blocks[1]);
        Assert.IsType<FigureBlock>(Assert.Single(quote.Blocks));
    }
}
