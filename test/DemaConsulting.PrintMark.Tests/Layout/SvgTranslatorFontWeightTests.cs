using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the <c>font-weight</c> of SVG text in the SVG translator: a number from 1 to 1000 or a keyword
///     (<c>normal</c>, <c>bold</c>, <c>bolder</c>, <c>lighter</c>) selects the face of the family whose weight is nearest to
///     it through the weight request of the font library, so that Montserrat Light, Regular, Bold, and ExtraBold are drawn
///     for 300, 400, 700, and 800, while a family with a regular and a bold face gives the regular face up to 500 and the
///     bold face from 501 up.
/// </summary>
public class SvgTranslatorFontWeightTests
{
    /// <summary>
    ///     Translates a picture with one text and returns the weight of the font that draws it.
    /// </summary>
    /// <param name="family">The <c>font-family</c> list.</param>
    /// <param name="weight">The value of <c>font-weight</c> as written, or <see langword="null"/> for none.</param>
    /// <param name="style">More attributes of the text, each with a space in front.</param>
    /// <returns>The text run.</returns>
    private static VectorText Run(string family, string? weight, string style = "")
    {
        var attribute = weight is null ? string.Empty : $" font-weight=\"{weight}\"";
        var svg = SvgTestKit.Svg($"<text x=\"0\" y=\"50\" font-family=\"{family}\"{attribute}{style}>Weight</text>");
        return Assert.IsType<VectorText>(Assert.Single(SvgTestKit.Translate(svg).Ops));
    }

    /// <summary>
    ///     Proves that numbers from 1 to 1000 select the nearest Montserrat face, for the weights that it has and for the
    ///     others by the rules of CSS: 100 and 200 give Light, 500 Regular, 600 Bold, and 900 and 1000 ExtraBold.
    /// </summary>
    [Theory]
    [InlineData("1", 300)]
    [InlineData("100", 300)]
    [InlineData("200", 300)]
    [InlineData("300", 300)]
    [InlineData("400", 400)]
    [InlineData("500", 400)]
    [InlineData("600", 700)]
    [InlineData("700", 700)]
    [InlineData("800", 800)]
    [InlineData("900", 800)]
    [InlineData("1000", 800)]
    [InlineData("350.4", 300)]
    public void SvgTranslator_TryTranslate_FontWeightNumber_DrawsTheNearestMontserratFace(string weight, int expected)
    {
        // Act
        var run = Run("Montserrat", weight);

        // Assert
        Assert.Equal("Montserrat", run.Face.Family);
        Assert.Equal(expected, run.Face.Font.Weight);
    }

    /// <summary>
    ///     Proves that the keywords select the faces that their weights stand for: <c>normal</c> is Regular and <c>bold</c> is
    ///     Bold, and a text with no <c>font-weight</c> is Regular.
    /// </summary>
    [Theory]
    [InlineData("normal", 400)]
    [InlineData("bold", 700)]
    [InlineData(null, 400)]
    public void SvgTranslator_TryTranslate_FontWeightKeyword_DrawsTheFaceOfItsWeight(string? weight, int expected)
    {
        // Act
        var run = Run("Montserrat", weight);

        // Assert
        Assert.Equal(expected, run.Face.Font.Weight);
    }

    /// <summary>
    ///     Proves that a family with only a regular and a bold face draws the regular face for weights up to 500 and the bold
    ///     face from 501 up, whatever the number: Liberation Sans for the weights of a heading and of a footnote.
    /// </summary>
    [Theory]
    [InlineData("100", 400)]
    [InlineData("300", 400)]
    [InlineData("500", 400)]
    [InlineData("550", 700)]
    [InlineData("600", 700)]
    [InlineData("800", 700)]
    [InlineData("900", 700)]
    public void SvgTranslator_TryTranslate_FontWeightInATwoFaceFamily_DrawsTheNearerOfRegularAndBold(string weight, int expected)
    {
        // Act
        var run = Run("Liberation Sans", weight);

        // Assert
        Assert.Equal(expected, run.Face.Font.Weight);
    }

    /// <summary>
    ///     Proves that a fractional <c>font-weight</c> keeps the side of 400 and 500 on which it lies, so that the face is the
    ///     one that CSS picks for the number as written: 500.1 and 500.4 give the bold face of a family with a regular and a
    ///     bold face (500 gives Regular), and 399.6 and 399.9 give Montserrat Light, where 400 gives Regular.
    /// </summary>
    [Theory]
    [InlineData("Liberation Sans", "500", 400)]
    [InlineData("Liberation Sans", "500.1", 700)]
    [InlineData("Liberation Sans", "500.4", 700)]
    [InlineData("Montserrat", "399.6", 300)]
    [InlineData("Montserrat", "399.9", 300)]
    [InlineData("Montserrat", "400", 400)]
    [InlineData("Montserrat", "500", 400)]
    [InlineData("Montserrat", "500.1", 700)]
    public void SvgTranslator_TryTranslate_FractionalFontWeight_KeepsTheSearchDirectionOfCss(string family, string weight, int expected)
    {
        // Act
        var run = Run(family, weight);

        // Assert
        Assert.Equal(expected, run.Face.Font.Weight);
    }

    /// <summary>
    ///     Proves that <c>bolder</c> and <c>lighter</c> are worked out from the weight of the parent by the table of CSS and
    ///     then select the face: bolder than Light (300) is Regular, than Regular Bold, than Bold ExtraBold (900 takes the
    ///     ExtraBold face); lighter than ExtraBold (800) is Bold, than Bold Regular, than Regular Light (100 takes the Light
    ///     face).
    /// </summary>
    [Theory]
    [InlineData("300", "bolder", 400)]
    [InlineData("400", "bolder", 700)]
    [InlineData("700", "bolder", 800)]
    [InlineData("800", "bolder", 800)]
    [InlineData("800", "lighter", 700)]
    [InlineData("700", "lighter", 400)]
    [InlineData("400", "lighter", 300)]
    [InlineData("300", "lighter", 300)]
    public void SvgTranslator_TryTranslate_BolderAndLighter_FollowTheParentWeight(string parent, string keyword, int expected)
    {
        // Arrange: a group with the weight of the parent around the text
        var svg = SvgTestKit.Svg($"<g font-weight=\"{parent}\"><text x=\"0\" y=\"50\" font-family=\"Montserrat\" font-weight=\"{keyword}\">Weight</text></g>");

        // Act
        var run = Assert.IsType<VectorText>(Assert.Single(SvgTestKit.Translate(svg).Ops));

        // Assert
        Assert.Equal(expected, run.Face.Font.Weight);
    }

    /// <summary>
    ///     Proves that the weight is inherited from the group, and that a style attribute and a style sheet state it too.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_FontWeightInheritedAndInStyle_DrawsTheFace()
    {
        // Arrange: inherited from the group, from a style attribute, and from a style sheet class
        var svg = SvgTestKit.Svg(
            "<style>.heavy{font-weight:800}</style>"
            + "<g font-family=\"Montserrat\" font-weight=\"300\">"
            + "<text x=\"0\" y=\"20\">Inherited</text>"
            + "<text x=\"0\" y=\"40\" style=\"font-weight:700\">Styled</text>"
            + "<text x=\"0\" y=\"60\" class=\"heavy\">Sheet</text>"
            + "</g>");

        // Act
        var runs = SvgTestKit.Translate(svg).Ops.Cast<VectorText>().ToList();

        // Assert
        Assert.Equal([300, 700, 800], runs.Select(run => run.Face.Font.Weight));
    }

    /// <summary>
    ///     Proves that the italic style and the weight go together: an italic Light request draws the Italic face (Montserrat
    ///     has no light italic, so the slant wins), and bold italic draws the Bold Italic face.
    /// </summary>
    [Theory]
    [InlineData("300", 400)]
    [InlineData("700", 700)]
    [InlineData("800", 700)]
    public void SvgTranslator_TryTranslate_ItalicWithWeight_DrawsTheNearestItalicFace(string weight, int expected)
    {
        // Act
        var run = Run("Montserrat", weight, " font-style=\"italic\"");

        // Assert
        Assert.True(run.Face.Italic);
        Assert.Equal(expected, run.Face.Font.Weight);
    }

    /// <summary>
    ///     Proves that the family list is used with the weight: the first family that is found draws it, so a list that
    ///     starts with a family that does not exist gives the Montserrat face of the weight.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_FontWeightWithFamilyList_UsesTheFirstFamilyThatIsFound()
    {
        // Act
        var run = Run("'No Such Family', Montserrat, sans-serif", "800");

        // Assert
        Assert.Equal(("Montserrat", 800), (run.Face.Family, run.Face.Font.Weight));
    }

    /// <summary>
    ///     Proves that a weight outside 1 to 1000 or a word that is not a weight is refused with the reason that names the
    ///     property, as before.
    /// </summary>
    /// <param name="weight">The value.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("1001")]
    [InlineData("heavy")]
    public void SvgTranslator_TryTranslate_UnusableFontWeight_IsRefusedWithTheReason(string weight)
    {
        // Act
        var reason = SvgTestKit.Refused(SvgTestKit.Svg($"<text x=\"0\" y=\"50\" font-weight=\"{weight}\">A</text>"));

        // Assert
        Assert.Contains("font-weight", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the text of a picture asks for its faces as CSS does and is never a finding: weights and slants that
    ///     the family has no face of (300 and Light Italic in Montserrat, 600 in Liberation Mono, a family list with no known
    ///     family) are drawn with the nearest face, and the font library that served the translation reports nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_FontWeightTheFamilyLacks_ReportsNoMissingFace()
    {
        // Arrange: a library of its own, so that nothing else has asked it for a face
        var fonts = new FontLibrary();
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="200" height="100" viewBox="0 0 200 100">
              <text x="0" y="20" font-family="Montserrat" font-weight="300" font-style="italic">One</text>
              <text x="0" y="40" font-family="monospace" font-weight="600">Two</text>
              <text x="0" y="60" font-family="sans-serif" font-weight="600">Three</text>
              <text x="0" y="80" font-family="No Such Family" font-weight="100">Four</text>
            </svg>
            """;

        // Act
        var translated = SvgTranslator.TryTranslate(svg, 200, 100, fonts, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: four runs in the nearest faces, and nothing reported by the library
        Assert.True(translated, reason);
        var runs = drawing!.Ops.OfType<VectorText>().ToArray();
        Assert.Equal(4, runs.Length);
        Assert.Equal(("Montserrat", 400), (runs[0].Face.Family, runs[0].Face.Font.Weight));
        Assert.Equal(("Liberation Mono", 700), (runs[1].Face.Family, runs[1].Face.Font.Weight));
        Assert.Equal(("Liberation Sans", 700), (runs[2].Face.Family, runs[2].Face.Font.Weight));
        Assert.Empty(fonts.FaceFallbackReport());
    }
}
