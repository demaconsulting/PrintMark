using System.Globalization;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the text properties of the SVG translator that used to make a picture pixels and are drawn as vectors now:
///     <c>letter-spacing</c> and <c>word-spacing</c> (the spacing of a run and the width that an anchor works with), and the
///     values of <c>font-size</c> (<c>initial</c>, <c>inherit</c>, <c>unset</c>, the keywords, <c>larger</c> and <c>smaller</c>,
///     <c>em</c>, and percentages), including the exact files of the issue that reported them.
/// </summary>
public class SvgTranslatorSpacingTests
{
    private static readonly FontLibrary Fonts = SvgTestKit.Fonts;

    private static string Svg(string body, string attributes = "") => SvgTestKit.Svg(body, attributes);

    private static VectorText OnlyText(string body) =>
        Assert.IsType<VectorText>(Assert.Single(SvgTestKit.Translate(Svg(body)).Ops));

    private static double Width(string text, double size, bool bold = false) =>
        Fonts.Resolve(BuiltInTheme.SansFamily, bold, false).MeasureUnkerned(text, size);

    // ----- the exact files of the issue -----

    /// <summary>
    ///     Proves that the file of the issue with <c>letter-spacing</c> is a drawing (the frame and one run of text that carries
    ///     the spacing), with no reason that would make it pixels.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_IssueLetterSpacingFile_FrameAndOneSpacedRun()
    {
        // Arrange: ls.svg of the issue
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"36\" font-family=\"sans-serif\" font-size=\"18\" letter-spacing=\"3\">SPACED LABEL</text></svg>";

        // Act
        var drawing = SvgTestKit.Translate(svg, 240, 60);

        // Assert
        Assert.Equal(2, drawing.Ops.Count);
        Assert.IsType<VectorPath>(drawing.Ops[0]);
        var text = Assert.IsType<VectorText>(drawing.Ops[1]);
        Assert.Equal("SPACED LABEL", text.Text);
        Assert.Equal(18, text.Size);
        Assert.Equal(3, text.CharSpacing);
        Assert.Equal(0, text.WordSpacing);
    }

    /// <summary>
    ///     Proves that the file of the issue with <c>font-size:initial</c> is a drawing whose text has the initial size of 16.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_IssueInitialFontSizeFile_TextOfTheInitialSize()
    {
        // Arrange: fi.svg of the issue
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"60\" viewBox=\"0 0 240 60\"><rect x=\"2\" y=\"2\" width=\"236\" height=\"56\" fill=\"#eef\" stroke=\"#336\"/><text x=\"12\" y=\"36\" font-family=\"sans-serif\" style=\"font-size:initial\">INITIAL SIZE</text></svg>";

        // Act
        var drawing = SvgTestKit.Translate(svg, 240, 60);

        // Assert
        Assert.Equal(16, Assert.IsType<VectorText>(drawing.Ops[1]).Size);
    }

    // ----- letter-spacing -----

    /// <summary>
    ///     Proves that every form of a spacing is read: a number, <c>px</c>, <c>pt</c>, an <c>em</c> of the font size of the
    ///     element, a negative one, and the values that mean none (<c>normal</c>, <c>0</c>, <c>initial</c>).
    /// </summary>
    /// <param name="value">The value as written.</param>
    /// <param name="expected">The spacing in user units.</param>
    [Theory]
    [InlineData("3", 3.0)]
    [InlineData("3px", 3.0)]
    [InlineData("2pt", 2.0 * 4 / 3)]
    [InlineData("0.5em", 10.0)]
    [InlineData("-1.5", -1.5)]
    [InlineData("-0.1em", -2.0)]
    [InlineData("normal", 0.0)]
    [InlineData("0", 0.0)]
    [InlineData("initial", 0.0)]
    [InlineData("  4  ", 4.0)]
    [InlineData("1E1", 10.0)]
    public void SvgTranslator_TryTranslate_LetterSpacing_Value_IsTheSpacingInUserUnits(string value, double expected)
    {
        // Act: an em is of the font size of the element itself, 20 here
        var text = OnlyText($"<text x=\"0\" y=\"20\" font-size=\"20\" letter-spacing=\"{value}\">Hi</text>");

        // Assert
        Assert.Equal(expected, text.CharSpacing, 9);
    }

    /// <summary>
    ///     Proves that a run with no spacing writes none (the translator's output for text without spacing is as it was).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_NoSpacing_RunHasNone()
    {
        // Act
        var text = OnlyText("<text x=\"0\" y=\"20\">Hi there</text>");

        // Assert
        Assert.Equal(0, text.CharSpacing);
        Assert.Equal(0, text.WordSpacing);
    }

    /// <summary>
    ///     Proves that the spacing is part of the width that an anchor works with: it is added after every character, the last
    ///     one included, as browsers do, so that text in the middle or at the end of its position includes it.
    /// </summary>
    /// <param name="anchor">The <c>text-anchor</c>.</param>
    /// <param name="spacing">The letter spacing.</param>
    [Theory]
    [InlineData("start", 3.0)]
    [InlineData("middle", 3.0)]
    [InlineData("end", 3.0)]
    [InlineData("middle", -1.0)]
    [InlineData("end", -0.5)]
    public void SvgTranslator_TryTranslate_LetterSpacing_Anchor_WidthIncludesTheSpacing(string anchor, double spacing)
    {
        // Arrange
        var width = Width("Spaced", 16) + (spacing * 6);
        var shift = anchor switch { "middle" => -width / 2, "end" => -width, _ => 0 };

        // Act
        var text = OnlyText($"<text x=\"100\" y=\"20\" text-anchor=\"{anchor}\" letter-spacing=\"{spacing.ToString(CultureInfo.InvariantCulture)}\">Spaced</text>");

        // Assert
        Assert.Equal(100 + shift, text.E, 9);
        Assert.Equal(spacing, text.CharSpacing, 9);
    }

    /// <summary>
    ///     Proves that a run after a spaced one starts after the spacing too (the advance of the first run includes it).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterSpacing_FollowingRun_StartsAfterTheSpacing()
    {
        // Act
        var drawing = SvgTestKit.Translate(Svg("<text x=\"10\" y=\"20\" font-size=\"16\"><tspan letter-spacing=\"4\">AB</tspan><tspan>CD</tspan></text>"));

        // Assert
        var first = Assert.IsType<VectorText>(drawing.Ops[0]);
        var second = Assert.IsType<VectorText>(drawing.Ops[1]);
        Assert.Equal(4, first.CharSpacing);
        Assert.Equal(0, second.CharSpacing);
        Assert.Equal(10 + Width("AB", 16) + 8, second.E, 9);
    }

    /// <summary>
    ///     Proves that the spacing is inherited from a group and a <c>text</c> element, replaced by a <c>tspan</c> of its own,
    ///     kept by <c>inherit</c> and <c>unset</c>, and reset by <c>initial</c> and <c>normal</c>.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterSpacing_Inheritance_GroupTextAndTspan()
    {
        // Arrange
        var body = "<g letter-spacing=\"2\"><text x=\"0\" y=\"20\">"
            + "<tspan>A</tspan><tspan letter-spacing=\"5\">B</tspan><tspan letter-spacing=\"inherit\">C</tspan>"
            + "<tspan letter-spacing=\"initial\">D</tspan><tspan letter-spacing=\"unset\">E</tspan><tspan letter-spacing=\"normal\">F</tspan>"
            + "<tspan letter-spacing=\"7\"><tspan>G</tspan></tspan>"
            + "</text></g>";

        // Act
        var spacings = SvgTestKit.Translate(Svg(body)).Ops.Cast<VectorText>().Select(text => text.CharSpacing).ToList();

        // Assert
        Assert.Equal([2.0, 5.0, 2.0, 0.0, 2.0, 0.0, 7.0], spacings);
    }

    /// <summary>
    ///     Proves that an <c>em</c> spacing is worked out once, where it is written, and then inherited as that length (as CSS
    ///     computes it): a child with a smaller font size keeps the length, and one that writes its own em uses its own size.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterSpacing_Em_IsComputedWhereItIsWritten()
    {
        // Arrange
        var body = "<text x=\"0\" y=\"20\" font-size=\"20\" letter-spacing=\"0.5em\"><tspan font-size=\"10\">A</tspan><tspan font-size=\"10\" letter-spacing=\"0.5em\">B</tspan></text>";

        // Act
        var spacings = SvgTestKit.Translate(Svg(body)).Ops.Cast<VectorText>().Select(text => text.CharSpacing).ToList();

        // Assert
        Assert.Equal([10.0, 5.0], spacings);
    }

    /// <summary>
    ///     Proves that the spacing set by a style attribute and by a style sheet wins as any property does.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterSpacing_StyleAttributeAndSheet_Win()
    {
        // Arrange
        var body = "<style>text{letter-spacing:6px}</style><text x=\"0\" y=\"20\">A</text><text x=\"0\" y=\"40\" style=\"letter-spacing:1px\">B</text>";

        // Act
        var spacings = SvgTestKit.Translate(Svg(body)).Ops.Cast<VectorText>().Select(text => text.CharSpacing).ToList();

        // Assert
        Assert.Equal([6.0, 1.0], spacings);
    }

    /// <summary>
    ///     Proves that the spacing counts every character of a run that is drawn with more than one face (a symbol that comes
    ///     from the fallback fonts), which is one glyph for each, and that the width is the measured width plus the spacing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterSpacing_RunWithFallbackFace_CountsEveryCharacter()
    {
        // Arrange
        const string text = "A\u2713B";
        var face = Fonts.Resolve(BuiltInTheme.SansFamily, false, false);
        var width = face.MeasureUnkerned(text, 16) + (2 * 3);

        // Act
        var run = OnlyText($"<text x=\"100\" y=\"20\" text-anchor=\"end\" letter-spacing=\"2\">{text}</text>");

        // Assert: three characters, two units each, and the anchor at the end
        Assert.Equal(text, run.Text);
        Assert.Equal(100 - width, run.E, 9);
    }

    /// <summary>
    ///     Proves that text that has a character that joins with the one before it (a combining accent, a joiner, a variation
    ///     selector) is refused when it is spaced, because browsers do not put the space inside a cluster, and that the same
    ///     text without spacing is drawn.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("e\u0301")]
    [InlineData("a\u200Db")]
    [InlineData("a\u200Cb")]
    [InlineData("\u2713\uFE0F")]
    public void SvgTranslator_TryTranslate_LetterSpacing_JoiningCharacter_RefusedOnlyWhenSpaced(string text)
    {
        // Act
        var reason = SvgTestKit.Refused(Svg($"<text x=\"0\" y=\"20\" letter-spacing=\"1\">{text}</text>"));
        var plain = SvgTestKit.Translate(Svg($"<text x=\"0\" y=\"20\">{text}</text>"));

        // Assert
        Assert.Contains("combining", reason, StringComparison.Ordinal);
        Assert.Single(plain.Ops);
    }

    /// <summary>
    ///     Proves that text with no characters, or only spaces that are dropped, draws nothing and has no reason, spaced or not.
    /// </summary>
    [Theory]
    [InlineData("<text x=\"0\" y=\"20\" letter-spacing=\"3\"></text>")]
    [InlineData("<text x=\"0\" y=\"20\" letter-spacing=\"3\">   </text>")]
    [InlineData("<text x=\"0\" y=\"20\" word-spacing=\"3\"> </text>")]
    public void SvgTranslator_TryTranslate_Spacing_EmptyText_DrawsNothing(string body)
    {
        // Act
        var drawing = SvgTestKit.Translate(Svg(body));

        // Assert
        Assert.Empty(drawing.Ops);
    }

    /// <summary>
    ///     Proves that the spacing is in the units of the text, which the transforms scale with the text: it is the same number
    ///     under a scaled group, and the matrix of the run carries the scale.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterSpacing_UnderATransform_StaysInTextUnits()
    {
        // Act
        var run = OnlyText("<g transform=\"scale(2)\"><text x=\"5\" y=\"10\" letter-spacing=\"3\">Hi</text></g>");

        // Assert
        Assert.Equal(3, run.CharSpacing);
        Assert.Equal(2, run.A, 9);
        Assert.Equal(10, run.E, 9);
    }

    /// <summary>
    ///     Proves that a spacing that is out of range is refused instead of drawn.
    /// </summary>
    [Theory]
    [InlineData("20000")]
    [InlineData("-20000px")]
    [InlineData("1e300")]
    public void SvgTranslator_TryTranslate_LetterSpacing_OutOfRange_Refused(string value)
    {
        // Act
        var reason = SvgTestKit.Refused(Svg($"<text x=\"0\" y=\"20\" letter-spacing=\"{value}\">Hi</text>"));

        // Assert
        Assert.Contains("letter-spacing", reason, StringComparison.Ordinal);
    }

    // ----- word-spacing -----

    /// <summary>
    ///     Proves that the word spacing is carried by the run, that every space (and every no-break space) counts in the width,
    ///     and that text without a space has the width it had.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_WordSpacing_WidthCountsEverySpace()
    {
        // Arrange
        var widthWithSpaces = Width("a b\u00A0c", 16) + (2 * 5);
        var widthWithout = Width("abc", 16);

        // Act
        var spaced = OnlyText("<text x=\"100\" y=\"20\" text-anchor=\"end\" word-spacing=\"5\">a b\u00A0c</text>");
        var none = OnlyText("<text x=\"100\" y=\"20\" text-anchor=\"end\" word-spacing=\"5\">abc</text>");

        // Assert
        Assert.Equal(5, spaced.WordSpacing);
        Assert.Equal(100 - widthWithSpaces, spaced.E, 9);
        Assert.Equal(100 - widthWithout, none.E, 9);
    }

    /// <summary>
    ///     Proves that letter spacing and word spacing add up (each space gets both), and that a negative word spacing is read.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_LetterAndWordSpacing_AddUp()
    {
        // Arrange: "a b" is three characters and one space
        var width = Width("a b", 16) + (3 * 1) + (1 * -2);

        // Act
        var run = OnlyText("<text x=\"100\" y=\"20\" text-anchor=\"end\" letter-spacing=\"1\" word-spacing=\"-2\">a b</text>");

        // Assert
        Assert.Equal((1.0, -2.0), (run.CharSpacing, run.WordSpacing));
        Assert.Equal(100 - width, run.E, 9);
    }

    /// <summary>
    ///     Proves that the word spacing is inherited and replaced like the other properties, and that an em is of the font size
    ///     of the element.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_WordSpacing_InheritanceAndEm()
    {
        // Arrange
        var body = "<g word-spacing=\"4\"><text x=\"0\" y=\"20\" font-size=\"10\"><tspan>a</tspan><tspan word-spacing=\"1em\">b</tspan><tspan word-spacing=\"normal\">c</tspan></text></g>";

        // Act
        var spacings = SvgTestKit.Translate(Svg(body)).Ops.Cast<VectorText>().Select(text => text.WordSpacing).ToList();

        // Assert
        Assert.Equal([4.0, 10.0, 0.0], spacings);
    }

    // ----- font-size -----

    /// <summary>
    ///     Proves every keyword of CSS: the sizes of the medium keywords, <c>initial</c> (medium), case of the keyword, and the
    ///     value in a style attribute.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="expected">The size in user units.</param>
    [Theory]
    [InlineData("xx-small", 9.0)]
    [InlineData("x-small", 10.0)]
    [InlineData("small", 13.0)]
    [InlineData("medium", 16.0)]
    [InlineData("large", 18.0)]
    [InlineData("x-large", 24.0)]
    [InlineData("xx-large", 32.0)]
    [InlineData("xxx-large", 48.0)]
    [InlineData("initial", 16.0)]
    [InlineData("INITIAL", 16.0)]
    [InlineData("Large", 18.0)]
    public void SvgTranslator_TryTranslate_FontSize_Keyword_IsTheSizeOfCss(string value, double expected)
    {
        // Act: a parent with another size, which no keyword depends on
        var attribute = OnlyText($"<g font-size=\"40\"><text x=\"0\" y=\"50\" font-size=\"{value}\">A</text></g>");
        var style = OnlyText($"<g font-size=\"40\"><text x=\"0\" y=\"50\" style=\"font-size:{value}\">A</text></g>");

        // Assert
        Assert.Equal(expected, attribute.Size);
        Assert.Equal(expected, style.Size);
    }

    /// <summary>
    ///     Proves that <c>larger</c> and <c>smaller</c> are one step of 1.2 from the size of the parent, that a percentage and an
    ///     <c>em</c> are of the size of the parent, and that <c>inherit</c> and <c>unset</c> keep that size.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="expected">The size in user units, for a parent of 20.</param>
    [Theory]
    [InlineData("larger", 24.0)]
    [InlineData("smaller", 20.0 / 1.2)]
    [InlineData("1.5em", 30.0)]
    [InlineData("0.5em", 10.0)]
    [InlineData("150%", 30.0)]
    [InlineData("50%", 10.0)]
    [InlineData("inherit", 20.0)]
    [InlineData("unset", 20.0)]
    [InlineData("15pt", 20.0)]
    [InlineData("12px", 12.0)]
    [InlineData("12", 12.0)]
    public void SvgTranslator_TryTranslate_FontSize_RelativeValue_IsOfTheParent(string value, double expected)
    {
        // Act
        var run = OnlyText($"<g font-size=\"20\"><text x=\"0\" y=\"50\" font-size=\"{value}\">A</text></g>");

        // Assert
        Assert.Equal(expected, run.Size, 9);
    }

    /// <summary>
    ///     Proves that the relative sizes follow the nesting: a <c>tspan</c> with <c>initial</c> inside larger text goes back to
    ///     16, and <c>em</c> of em compounds.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_FontSize_NestedTspan_FollowTheNesting()
    {
        // Arrange
        var body = "<text x=\"0\" y=\"50\" font-size=\"30\">A<tspan font-size=\"initial\">B</tspan><tspan font-size=\"0.5em\">C<tspan font-size=\"0.5em\">D</tspan></tspan></text>";

        // Act
        var sizes = SvgTestKit.Translate(Svg(body)).Ops.Cast<VectorText>().Select(text => text.Size).ToList();

        // Assert
        Assert.Equal([30.0, 16.0, 15.0, 7.5], sizes);
    }

    /// <summary>
    ///     Proves that a size that a style sheet sets is read as one that the element sets.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_FontSize_StyleSheetKeyword()
    {
        // Act
        var run = OnlyText("<style>.big{font-size:x-large}</style><text class=\"big\" x=\"0\" y=\"50\">A</text>");

        // Assert
        Assert.Equal(24, run.Size);
    }

    /// <summary>
    ///     Proves that <c>initial</c> and <c>unset</c> of the other inherited properties of text work: the initial weight, style,
    ///     family, and anchor, and the inherited value for <c>unset</c>.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_TextProperties_InitialAndUnset()
    {
        // Arrange: a group that makes the text bold, italic, serif, and anchored in the middle
        var group = "font-weight=\"bold\" font-style=\"italic\" font-family=\"Liberation Serif\" text-anchor=\"middle\"";
        var body = $"<g {group}><text x=\"100\" y=\"20\" font-weight=\"initial\" font-style=\"initial\" font-family=\"initial\" text-anchor=\"initial\">A</text>"
            + "<text x=\"100\" y=\"40\" font-weight=\"unset\" font-style=\"unset\" font-family=\"unset\" text-anchor=\"unset\">B</text></g>";

        // Act
        var runs = SvgTestKit.Translate(Svg(body)).Ops.Cast<VectorText>().ToList();

        // Assert: the first is regular upright sans-serif at its x; the second keeps what the group gives, anchored in the middle
        Assert.Equal((BuiltInTheme.SansFamily, false, false), (runs[0].Face.Family, runs[0].Face.Bold, runs[0].Face.Italic));
        Assert.Equal(100, runs[0].E, 9);
        Assert.True(runs[1].Face.Bold);
        Assert.True(runs[1].Face.Italic);
        Assert.Equal(100 - (runs[1].Face.MeasureUnkerned("B", 16) / 2), runs[1].E, 9);
    }

    /// <summary>
    ///     Proves that a keyword that is not a size, a size with a unit that is not worked out, and a size that is zero or out of
    ///     range still return a reason that names the property and no drawing.
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("huge")]
    [InlineData("2rem")]
    [InlineData("3ex")]
    [InlineData("10mm")]
    [InlineData("0")]
    [InlineData("0%")]
    [InlineData("-5")]
    [InlineData("20000")]
    [InlineData("calc(1px)")]
    public void SvgTranslator_TryTranslate_FontSize_NotUsable_Refused(string value)
    {
        // Act
        var reason = SvgTestKit.Refused(Svg($"<text x=\"0\" y=\"20\" font-size=\"{value}\">A</text>"));

        // Assert
        Assert.Contains("font-size", reason, StringComparison.Ordinal);
    }
}
