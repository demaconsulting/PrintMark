using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;
using static DemaConsulting.PrintMark.Tests.Rendering.RenderingTestSupport;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Unit tests for the replacement text that <see cref="PdfRenderer"/> writes for the pieces of a long token that a
///     line broke inside: the span around each piece, the whole token as the text of the first piece, and the space at
///     the end of a line, which a piece that does not end its word does not get.
/// </summary>
public class PdfRendererTokenTests
{
    /// <summary>
    ///     Proves that the pieces of a broken token are drawn in spans with replacement text (the whole token for the first
    ///     piece, nothing for the next), that the extracted text is the token without a space inside, that the line-end space
    ///     of the last piece still separates it from the next word, that text without fragments is written as before, and
    ///     that the structure stays free of accessibility findings.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_BrokenToken_PiecesCarryTheWholeTokenAsReplacementText()
    {
        // Arrange: a token over two lines and a word after it, and the same lines without the fragments
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var first = Run("Foo_Ba");
        var second = Run("rBaz");
        var next = Run("next");
        PlacedRun[] Pieces(bool fragments) =>
        [
            fragments ? first with { Fragment = new TokenFragment("Foo_BarBaz", true, false) } : first,
            fragments ? second with { Fragment = new TokenFragment("Foo_BarBaz", false, true) } : second,
            next
        ];

        PlacedItem[] Lines(bool fragments)
        {
            var runs = Pieces(fragments);
            return [Line(paragraph, 100, 0, runs[0]), Line(paragraph, 120, 0, runs[1]), Line(paragraph, 140, 0, runs[2])];
        }

        // Act
        using var broken = Render(RenderingTestSupport.Layout(Lines(true)), out _);
        using var plain = Render(RenderingTestSupport.Layout(Lines(false)), out _);

        // Assert: one span for each piece, written around the text of the piece only
        static int Count(PdfReadback pdf, string name) => pdf.Operators(0).Count(operation => operation == name);
        Assert.Equal(Count(plain, "BDC") + 2, Count(broken, "BDC"));
        Assert.Equal(Count(plain, "EMC") + 2, Count(broken, "EMC"));

        // Assert: the token is whole, the last piece does not run into the next word, and the plain text has the spaces
        Assert.Equal("Foo_BarBaz next", broken.FoldedAllText);
        Assert.Equal("Foo_Ba rBaz next", plain.FoldedAllText);
        Assert.Empty(broken.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a line that ends at a hyphen inside a word, with the mark that the word goes on, gets no space after
    ///     it, so that the word reads whole, and that without the mark the space is written as always.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_WordContinues_AddsNoLineEndSpace()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        PlacedItem[] Lines(bool continues) => [Line(paragraph, 100, 0, Run("alpha-") with { WordContinues = continues }), Line(paragraph, 120, 0, Run("beta"))];

        // Act
        using var joined = Render(RenderingTestSupport.Layout(Lines(true)), out _);
        using var spaced = Render(RenderingTestSupport.Layout(Lines(false)), out _);

        // Assert
        Assert.Equal("alpha-beta", joined.FoldedAllText);
        Assert.Equal("alpha- beta", spaced.FoldedAllText);
    }

    /// <summary>
    ///     Proves that the description of a link whose word a line broke inside is the whole original word, on each line
    ///     that holds a piece of it, and not the piece and the hyphen that a soft hyphen drew at the end of the line: the pieces
    ///     of one word in several runs of a line count once, text around the word stays as it is.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LinkOfABrokenWord_DescribesTheWholeWordWithoutTheDrawnHyphen()
    {
        // Arrange: "see Foo_Ba-" (the hyphen drawn at a soft hyphen, part of the piece) over two lines, the second line holds
        // the rest of the word in two runs (two styles) and a plain word that follows
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var link = new StructureNode(StructureKind.Link, paragraph, uri: "https://example.com/");
        var intro = Run("see ", 72, link);
        var piece = Run("Foo_Ba-", intro.X + intro.Width, link) with { Fragment = new TokenFragment("Foo_BarBaz", true, false) };
        var rest = Run("rB", 72, link) with { Fragment = new TokenFragment("Foo_BarBaz", false, false) };
        var tail = Run("az", rest.X + rest.Width, link) with { Fragment = new TokenFragment("Foo_BarBaz", false, true) };
        var more = Run(" end", tail.X + tail.Width, link);
        var first = Line(paragraph, 100, 0, intro, piece);
        var second = Line(paragraph, 120, 0, rest, tail, more);

        // Act
        using var pdf = Render(RenderingTestSupport.Layout([first, second]), out var rendered);

        // Assert: each line's area describes the whole word once, never the piece or its hyphen
        Assert.Equal(["see Foo_BarBaz", "Foo_BarBaz end"], pdf.Links(0).Select(a => a.Contents));
        Assert.Empty(rendered.Diagnostics);
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
