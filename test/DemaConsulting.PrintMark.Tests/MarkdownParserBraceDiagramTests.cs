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
        var result = MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, null, string.Empty, strict));

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DiagramRenderFailed);
        Assert.Equal(severity, problem.Severity);
        Assert.Contains("footnote [1]", problem.Message, StringComparison.Ordinal);
    }
}
