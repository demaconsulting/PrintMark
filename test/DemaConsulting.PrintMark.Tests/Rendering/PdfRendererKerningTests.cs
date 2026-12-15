using DemaConsulting.PrintMark.Layout;
using static DemaConsulting.PrintMark.Tests.Rendering.RenderingTestSupport;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Tests that kerned text is measured and drawn from the same source, the kerning pairs of PdfKit: the distance that a
///     drawn run advances equals the width that layout measured, for the bundled fonts (with <c>GPOS</c> and <c>kern</c>
///     pairs) and for a CFF OpenType font.
/// </summary>
public class PdfRendererKerningTests
{
    private const double Size = 11;

    private const double Left = 72;

    /// <summary>
    ///     Draws a text with a face on one line and reads back how far the text advances.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="text">The text.</param>
    /// <param name="extraSpace">Points added to each space by justification.</param>
    /// <returns>The distance from the start of the first glyph to the end of the last glyph (its origin plus its advance).</returns>
    private static double DrawnAdvance(FontFace face, string text, double extraSpace = 0)
    {
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var run = new PlacedRun(text, face, Size, Ink, Left, face.Measure(text, Size), false, false, null, null);

        using var pdf = RenderingTestSupport.Render(RenderingTestSupport.Layout([Line(paragraph, 100, extraSpace, run)]), out _);
        var letters = pdf.Letters(0).Where(letter => !string.IsNullOrWhiteSpace(letter.Text)).ToList();
        var last = letters[^1];
        var first = letters[0];

        // The last glyph starts at its origin and advances by its own width; the glyphs before it have added their pairs
        return last.Origin.X + face.Font.MeasureWidth(last.Text!, Size, false) - first.Origin.X;
    }

    /// <summary>
    ///     Proves that the measured width of a word is the width PdfKit measures with kerning, that it is narrower than the
    ///     plain width for pairs with real adjustments, and that the drawn advance equals it.
    /// </summary>
    /// <param name="text">A word with kerning pairs.</param>
    [Theory]
    [InlineData("AVATAR")]
    [InlineData("To")]
    [InlineData("WAVE")]
    [InlineData("Typography")]
    public void PdfRenderer_Render_KernedWord_DrawnAdvanceEqualsMeasuredWidth(string text)
    {
        // Arrange
        var face = new FontLibrary(true).Resolve("Liberation Sans", false, false);

        // Act
        var measured = face.Measure(text, Size);
        var drawn = DrawnAdvance(face, text);

        // Assert
        Assert.Equal(face.Font.MeasureWidth(text, Size, true), measured, 1e-9);
        Assert.True(measured < face.Font.MeasureWidth(text, Size, false) - 0.05, "the word has kerning pairs");
        Assert.Equal(measured, drawn, 0.01);
    }

    /// <summary>
    ///     Proves that kerning never reaches across a space: the width of a text is the sum of its words and spaces, which
    ///     is what line breaking relies on, and what is drawn, also when justification widens the spaces.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_KernedText_NoKerningAcrossSpaces()
    {
        // Arrange: pairs such as "space A" and "A space" are kerned by the font, which PrintMark does not apply
        const string text = "AVATAR To WAVE Ta";
        var face = new FontLibrary(true).Resolve("Liberation Sans", false, false);
        var sum = text.Split(' ').Sum(word => face.Measure(word, Size)) + (3 * face.Measure(" ", Size));

        // Act
        var measured = face.Measure(text, Size);

        // Assert
        Assert.Equal(sum, measured, 1e-9);
        Assert.Equal(measured, DrawnAdvance(face, text), 0.01);
        Assert.Equal(measured + (3 * 4), DrawnAdvance(face, text, 4), 0.01);
    }

    /// <summary>
    ///     Proves that without kerning the measured width is the plain width and equals what is drawn.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_TextWithoutKerning_DrawnAdvanceEqualsPlainWidth()
    {
        // Arrange
        var face = new FontLibrary(false).Resolve("Liberation Sans", false, false);

        // Act
        var measured = face.Measure("AVATAR To WAVE", Size);

        // Assert
        Assert.Equal(face.Font.MeasureWidth("AVATAR To WAVE", Size, false), measured, 1e-9);
        Assert.Equal(measured, DrawnAdvance(face, "AVATAR To WAVE"), 0.01);
    }

    /// <summary>
    ///     Proves that the pieces of a text are its words and each space.
    /// </summary>
    [Fact]
    public void FontFace_Pieces_SplitsWordsAndSpaces()
    {
        // Act
        var pieces = FontFace.Pieces(" ab  cd ");

        // Assert
        Assert.Equal([" ", "ab", " ", " ", "cd", " "], pieces);
        Assert.Empty(FontFace.Pieces(string.Empty));
    }

    /// <summary>
    ///     Proves that a CFF OpenType font with <c>GPOS</c> kerning is subsettable and kerned from the same source: the
    ///     measured width equals the drawn advance.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CffFont_KernedAndSubsettable()
    {
        // Arrange
        var font = DemaConsulting.PdfKit.PdfEmbeddedFont.Load(File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf")));
        var face = new FontFace("PrintMark Test CFF", false, false, font, true);

        // Act
        var measured = face.Measure("AVATAR", Size);

        // Assert
        Assert.Equal(DemaConsulting.PdfKit.PdfFontOutlineFormat.Cff, font.OutlineFormat);
        Assert.True(font.IsSubsettable);
        Assert.True(font.GetKerning('A', 'V', Size) < 0);
        Assert.True(measured < font.MeasureWidth("AVATAR", Size, false) - 0.05);
        Assert.Equal(measured, DrawnAdvance(face, "AVATAR"), 0.01);
    }
}
