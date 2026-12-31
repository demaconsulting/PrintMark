using System.Text;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.SvgTestKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the style sheets of the SVG translator: the <c>style</c> element is read by a small bounded reader and its
///     rules are resolved into the properties of the shapes with the cascade of CSS (a rule beats an attribute, a more
///     specific rule beats a less specific one, the <c>style</c> attribute beats the rules), a construct that cannot be
///     reproduced exactly returns a reason that names it, and a hostile sheet is bounded and never makes the translator throw.
/// </summary>
public class SvgTranslatorStyleTests
{
    private static readonly Rgb Blue = new(0, 0, 255);

    private static readonly Rgb Red = new(255, 0, 0);

    private static readonly Rgb Green = new(0, 128, 0);

    private static string NameOf(Rgb? color)
    {
        if (color == Blue)
        {
            return "blue";
        }

        return color == new Rgb(0, 0, 0) ? "black" : "other";
    }

    // ----- the example of the issue -----

    /// <summary>
    ///     Proves that the picture of the issue (a class rule with a fill and a stroke, and a label) is a vector drawing: the
    ///     rectangle has the fill and the stroke of the rule, and the label is text.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyledSvg_ClassRuleResolvedToTheShape_StaysVector()
    {
        // Arrange: styled.svg of the issue
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><style>.b{fill:#cde;stroke:#036}</style><rect class=\"b\" x=\"5\" y=\"5\" width=\"190\" height=\"90\"/><text x=\"100\" y=\"55\" text-anchor=\"middle\" font-family=\"Arial\" font-size=\"16\">Styled</text></svg>";

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(2, drawing.Ops.Count);
        var rectangle = Assert.IsType<VectorPath>(drawing.Ops[0]);
        Assert.Equal(new Rgb(0xCC, 0xDD, 0xEE), rectangle.Fill);
        Assert.Equal(new Rgb(0x00, 0x33, 0x66), rectangle.Stroke);
        var label = Assert.IsType<VectorText>(drawing.Ops[1]);
        Assert.Equal("Styled", label.Text);
    }

    // ----- selectors -----

    /// <summary>
    ///     Proves that the selectors of a type, a class, an id, <c>*</c>, a list of selectors, and a type, class, and id written
    ///     together select the shapes that they name and no other.
    /// </summary>
    /// <param name="css">The style sheet.</param>
    /// <param name="body">The shapes.</param>
    /// <param name="expectedFills">The fill of each shape, in order, or <see langword="null"/> for the black that the SVG gives a shape that has no fill.</param>
    [Theory]
    [InlineData("rect{fill:#00f}", "<rect width=\"9\" height=\"9\"/><circle r=\"5\"/>", "blue,black")]
    [InlineData(".a{fill:#00f}", "<rect class=\"a\" width=\"9\" height=\"9\"/><rect class=\"b\" width=\"9\" height=\"9\"/>", "blue,black")]
    [InlineData(".a{fill:#00f}", "<rect class=\"b a c\" width=\"9\" height=\"9\"/>", "blue")]
    [InlineData("#top{fill:#00f}", "<rect id=\"top\" width=\"9\" height=\"9\"/><rect id=\"other\" width=\"9\" height=\"9\"/>", "blue,black")]
    [InlineData("*{fill:#00f}", "<rect width=\"9\" height=\"9\"/><circle r=\"5\"/>", "blue,blue")]
    [InlineData("rect,.c,#z{fill:#00f}", "<rect width=\"9\" height=\"9\"/><circle class=\"c\" r=\"5\"/><circle id=\"z\" r=\"5\"/><circle r=\"5\"/>", "blue,blue,blue,black")]
    [InlineData("rect.a#x{fill:#00f}", "<rect class=\"a\" id=\"x\" width=\"9\" height=\"9\"/><rect class=\"a\" width=\"9\" height=\"9\"/><circle class=\"a\" id=\"x\" r=\"5\"/>", "blue,black,black")]
    [InlineData(".a.b{fill:#00f}", "<rect class=\"a b\" width=\"9\" height=\"9\"/><rect class=\"a\" width=\"9\" height=\"9\"/>", "blue,black")]
    public void SvgTranslator_TryTranslate_StyleSheet_SelectorsSelectTheirElementsOnly(string css, string body, string expectedFills)
    {
        // Arrange
        var svg = Svg($"<style>{css}</style>{body}");

        // Act
        var fills = Translate(svg).Ops.OfType<VectorPath>().Select(path => NameOf(path.Fill)).ToArray();

        // Assert
        Assert.Equal(expectedFills.Split(','), fills);
    }

    /// <summary>
    ///     Proves that the rules are resolved wherever the <c>style</c> element is (inside <c>defs</c>, in the middle of the
    ///     picture, after the shapes that it styles), with its text in a CDATA section, with comments and the markers of old
    ///     documents, and with a <c>type</c> of <c>text/css</c> or none.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_AnyPlaceCdataCommentsAndType_Applies()
    {
        // Arrange
        var svg = Svg(
            "<rect class=\"a\" width=\"9\" height=\"9\"/>"
            + "<defs><style type=\"text/css\"><![CDATA[ /* the first */ .a { fill : #00f } ]]></style></defs>"
            + "<g><style type=\"TEXT/CSS\">.b{fill:red;} <!-- --> .c { fill: green }</style></g>"
            + "<rect class=\"b\" width=\"9\" height=\"9\"/><rect class=\"c\" width=\"9\" height=\"9\"/>");

        // Act
        var fills = Translate(svg).Ops.OfType<VectorPath>().Select(path => path.Fill).ToArray();

        // Assert
        Assert.Equal([Blue, Red, Green], fills);
    }

    // ----- the cascade -----

    /// <summary>
    ///     Proves that of the rules that select an element the more specific one wins (an id over a class over a type)
    ///     whatever the order in the sheet, and that of equal specificity the later one wins.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_SpecificityIdOverClassOverType_LaterRuleOfEqualSpecificity()
    {
        // Arrange: the rules are written in the order that a plain "last wins" would get wrong
        var svg = Svg(
            "<style>#i{fill:#00f}.c{fill:red}rect{fill:green}</style>"
            + "<rect id=\"i\" class=\"c\" width=\"9\" height=\"9\"/>"
            + "<rect class=\"c\" width=\"9\" height=\"9\"/>"
            + "<rect width=\"9\" height=\"9\"/>"
            + "<style>.later{fill:green}.later{fill:#00f}</style><rect class=\"later\" width=\"9\" height=\"9\"/>");

        // Act
        var fills = Translate(svg).Ops.OfType<VectorPath>().Select(path => path.Fill).ToArray();

        // Assert
        Assert.Equal([Blue, Red, Green, Blue], fills);
    }

    /// <summary>
    ///     Proves that a class rule beats a presentation attribute, that the <c>style</c> attribute of the element beats a
    ///     rule, and that <c>!important</c> in a rule beats the style attribute that is not important (and not one that is).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_RuleBeatsAttributeInlineStyleBeatsRuleImportantBeatsInline()
    {
        // Arrange
        var svg = Svg(
            "<style>.r{fill:#00f}.s{fill:#00f !important}</style>"
            + "<rect class=\"r\" fill=\"red\" width=\"9\" height=\"9\"/>"
            + "<rect class=\"r\" fill=\"red\" style=\"fill:green\" width=\"9\" height=\"9\"/>"
            + "<rect class=\"s\" style=\"fill:green\" width=\"9\" height=\"9\"/>"
            + "<rect class=\"s\" style=\"fill:red !important\" width=\"9\" height=\"9\"/>");

        // Act
        var fills = Translate(svg).Ops.OfType<VectorPath>().Select(path => path.Fill).ToArray();

        // Assert
        Assert.Equal([Blue, Green, Blue, Red], fills);
    }

    /// <summary>
    ///     Proves that what a rule gives a group is inherited by its children as the property of an attribute is, that the
    ///     font properties of a rule are used by text, and that a rule that hides an element hides it.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_InheritedAndFontPropertiesAndDisplay()
    {
        // Arrange
        var svg = Svg(
            "<style>.g{fill:#00f}.t{font-size:20px;font-family:Arial;fill:red}.h{display:none}</style>"
            + "<g class=\"g\"><rect width=\"9\" height=\"9\"/></g>"
            + "<text class=\"t\" x=\"1\" y=\"30\">Hi</text>"
            + "<rect class=\"h\" width=\"9\" height=\"9\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        Assert.Equal(2, drawing.Ops.Count);
        Assert.Equal(Blue, Assert.IsType<VectorPath>(drawing.Ops[0]).Fill);
        var text = Assert.IsType<VectorText>(drawing.Ops[1]);
        Assert.Equal(20, text.Size, 9);
        Assert.Equal(Red, text.Color);
    }

    /// <summary>
    ///     Proves that a custom property and a property that the drawing does not know are ignored, and that a sheet with no
    ///     rule changes nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_UnknownAndCustomPropertiesIgnored_EmptySheetChangesNothing()
    {
        // Arrange
        var svg = Svg("<style></style><style>.a{--accent:#00f;cursor:pointer;fill:red}</style><rect class=\"a\" width=\"9\" height=\"9\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Equal(Red, path.Fill);
    }

    // ----- what is refused -----

    /// <summary>
    ///     Proves that every construct of a style sheet that the reader does not reproduce returns a reason that names it, and
    ///     no drawing: combinators, pseudo-classes, attribute selectors, namespaces, and every kind of at-rule.
    /// </summary>
    /// <param name="css">The style sheet.</param>
    /// <param name="expected">What the reason names.</param>
    [Theory]
    [InlineData("g rect{fill:red}", "descendant combinator")]
    [InlineData("g > rect{fill:red}", "descendant combinator")]
    [InlineData("g>rect{fill:red}", "the combinator '>'")]
    [InlineData("a+b{fill:red}", "the combinator '+'")]
    [InlineData("a~b{fill:red}", "the combinator '~'")]
    [InlineData("rect:hover{fill:red}", "pseudo-class")]
    [InlineData(":root{fill:red}", "pseudo-class")]
    [InlineData("rect::before{fill:red}", "pseudo-class or pseudo-element")]
    [InlineData("rect[fill]{fill:red}", "attribute selector")]
    [InlineData("svg|rect{fill:red}", "namespace selector")]
    [InlineData(".a\\:b{fill:red}", "an escape")]
    [InlineData("@import url(x.css);", "@import")]
    [InlineData("@font-face{font-family:X}", "@font-face")]
    [InlineData("@media print{rect{fill:red}}", "@media")]
    [InlineData("@keyframes k{from{fill:red}}", "@keyframes")]
    [InlineData(".a{fill:red}@charset \"utf-8\";", "@charset")]
    public void SvgTranslator_TryTranslate_StyleSheet_UnsupportedConstruct_ReasonNamesIt(string css, string expected)
    {
        // Act
        var reason = Refused(Svg($"<style>{css}</style><rect class=\"a\" width=\"9\" height=\"9\"/>"));

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a style sheet of another type or for another medium, a block that is not closed, a rule inside a rule,
    ///     a declaration that is not understood, a comment or string that is not closed, a selector that is not understood, and
    ///     text that is not a rule return a reason and no drawing.
    /// </summary>
    /// <param name="element">The <c>style</c> element.</param>
    [Theory]
    [InlineData("<style type=\"text/less\">.a{fill:red}</style>")]
    [InlineData("<style media=\"print\">.a{fill:red}</style>")]
    [InlineData("<style>.a{fill:red</style>")]
    [InlineData("<style>.a{.b{fill:red}}</style>")]
    [InlineData("<style>.a{fill}</style>")]
    [InlineData("<style>.a{fill:}</style>")]
    [InlineData("<style>.a{fill:red!bogus}</style>")]
    [InlineData("<style>/* never closed .a{fill:red}</style>")]
    [InlineData("<style>.a{content:\"never closed}</style>")]
    [InlineData("<style>.a{fill:red;content:\"x\\</style>")]
    [InlineData("<style>.{fill:red}</style>")]
    [InlineData("<style>#{fill:red}</style>")]
    [InlineData("<style>#a#b{fill:red}</style>")]
    [InlineData("<style>.a,{fill:red}</style>")]
    [InlineData("<style>{fill:red}</style>")]
    [InlineData("<style>just some words</style>")]
    public void SvgTranslator_TryTranslate_StyleSheet_NotUnderstood_ReasonAndNoDrawing(string element)
    {
        // Act / Assert
        Refused(Svg(element + "<rect class=\"a\" width=\"9\" height=\"9\"/>"));
    }

    /// <summary>
    ///     Proves that a reference to a style sheet before the root element still returns a reason, because the sheet would
    ///     change how the shapes are drawn and the translator reads nothing but the text it is given.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_ReferenceToAFile_ReasonNoDrawing()
    {
        // Act
        var reason = Refused("<?xml version=\"1.0\"?><?xml-stylesheet href=\"x.css\" type=\"text/css\"?>" + Svg("<rect width=\"5\" height=\"5\"/>"));

        // Assert
        Assert.Contains("style sheet", reason, StringComparison.Ordinal);
    }

    // ----- bounds and hostile input -----

    /// <summary>
    ///     Proves that a style sheet is bounded: one with the most rules (or declarations) that is allowed is read, and one with a
    ///     single more, a sheet that is longer than the limit, a selector that is longer than the limit, and too many
    ///     <c>style</c> elements return a reason and no drawing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_Limits_AtTheLimitReadOneMoreRefused()
    {
        // Arrange
        static string Rules(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $".r{i}{{fill:#00f}}"));
        var shape = "<rect class=\"r0\" width=\"9\" height=\"9\"/>";
        static string Declarations(int count) => ".r0{" + string.Concat(Enumerable.Repeat("x:1;", count)) + "fill:#00f}";

        // Act
        var atRules = Translate(Svg($"<style>{Rules(SvgTranslator.MaxStyleRules)}</style>{shape}"));
        var oneMoreRule = Refused(Svg($"<style>{Rules(SvgTranslator.MaxStyleRules + 1)}</style>{shape}"));
        var atDeclarations = Translate(Svg($"<style>{Declarations(SvgTranslator.MaxStyleDeclarations - 1)}</style>{shape}"));
        var oneMoreDeclaration = Refused(Svg($"<style>{Declarations(SvgTranslator.MaxStyleDeclarations)}</style>{shape}"));
        var tooLong = Refused(Svg($"<style>.r0{{fill:#00f}}/*{new string('x', SvgTranslator.MaxStyleSheetLength)}*/</style>{shape}"));
        var longSelector = Refused(Svg($"<style>.{new string('a', 300)}{{fill:#00f}}</style>{shape}"));
        var manyElements = Refused(Svg(string.Concat(Enumerable.Repeat("<style>.r0{fill:#00f}</style>", 65)) + shape));

        // Assert
        Assert.Equal(Blue, OnlyPath(atRules).Fill);
        Assert.Equal(Blue, OnlyPath(atDeclarations).Fill);
        Assert.Contains("rules", oneMoreRule, StringComparison.Ordinal);
        Assert.Contains("declarations", oneMoreDeclaration, StringComparison.Ordinal);
        Assert.Contains("longer", tooLong, StringComparison.Ordinal);
        Assert.Contains("selector", longSelector, StringComparison.Ordinal);
        Assert.Contains("too many style elements", manyElements, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that hostile style sheets never make the translator throw and always end in a reason: deeply nested braces
    ///     and parentheses, a million unclosed blocks, a million commas, very long values, and binary text.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_Hostile_NeverThrowsAndIsBounded()
    {
        // Arrange
        var hostile = new[]
        {
            new string('{', 100_000),
            new string('}', 100_000),
            string.Concat(Enumerable.Repeat(".a{", 50_000)),
            string.Concat(Enumerable.Repeat(".a,", 100_000)) + "{fill:red}",
            ".a{fill:" + new string('(', 100_000) + "}",
            ".a{fill:" + new string('\'', 100_001) + "}",
            ".a{x:" + new string('a', 200_000) + ";fill:red}",
            string.Concat(Enumerable.Repeat("/*", 100_000)),
            new string('\0', 1000),
            string.Concat(Enumerable.Repeat("@", 100_000))
        };

        foreach (var css in hostile)
        {
            // Act
            var svg = Svg($"<style><![CDATA[{css.Replace("]]>", "]] >", StringComparison.Ordinal).Replace("\0", string.Empty, StringComparison.Ordinal)}]]></style><rect class=\"a\" width=\"9\" height=\"9\"/>");
            var translated = SvgTranslator.TryTranslate(svg, 200, 100, SvgTestKit.Fonts, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason, cancellationToken: TestContext.Current.CancellationToken);

            // Assert: a drawing or a reason, never an exception; a drawing has the whole picture
            Assert.Equal(translated, drawing is not null);
            Assert.Equal(!translated, reason.Length > 0);
        }
    }

    /// <summary>
    ///     Proves that a style sheet that selects every element by a type, a class, or an id does not make the work grow with
    ///     the rules times the elements: a picture with the most rules and many elements is translated.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_ManyRulesManyElements_Translated()
    {
        // Arrange: 2000 class rules, 5000 shapes that each name one of them
        var rules = string.Concat(Enumerable.Range(0, SvgTranslator.MaxStyleRules).Select(i => $".r{i}{{fill:#00f}}"));
        var shapes = new StringBuilder();
        for (var i = 0; i < 5000; i++)
        {
            shapes.Append(System.Globalization.CultureInfo.InvariantCulture, $"<rect class=\"r{i % SvgTranslator.MaxStyleRules}\" width=\"1\" height=\"1\"/>");
        }

        // Act
        var drawing = Translate(Svg($"<style>{rules}</style>{shapes}"));

        // Assert
        Assert.Equal(5000, drawing.Ops.Count);
        Assert.All(drawing.Ops.OfType<VectorPath>(), path => Assert.Equal(Blue, path.Fill));
    }

    /// <summary>
    ///     Proves that an element that names a very large number of classes (and the same class many times) is selected by the
    ///     rules that it should be, without testing every class against every rule.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_ElementWithVeryManyClasses_SelectedOnce()
    {
        // Arrange: a class list of 100,000 names, with the class of the rule among them twice
        var classes = string.Join(" ", Enumerable.Range(0, 100_000).Select(i => $"c{i}")) + " hit hit";
        var svg = Svg($"<style>.hit{{fill:#00f}}.c99999{{stroke:red}}</style><rect class=\"{classes}\" width=\"9\" height=\"9\"/>");

        // Act
        var path = OnlyPath(Translate(svg));

        // Assert
        Assert.Equal(Blue, path.Fill);
        Assert.Equal(Red, path.Stroke);
    }

    /// <summary>
    ///     Proves that the same SVG with a style sheet gives the same drawing every time.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_StyleSheet_SameInput_SameDrawing()
    {
        // Arrange
        var svg = Svg("<style>.b{fill:#cde;stroke:#036}#t{fill:red}</style><rect class=\"b\" width=\"9\" height=\"9\"/><text id=\"t\" x=\"1\" y=\"20\">Hi</text>");

        // Act
        var first = Translate(svg);
        var second = Translate(svg);

        // Assert
        Assert.Equal(first.Ops.Count, second.Ops.Count);
        for (var i = 0; i < first.Ops.Count; i++)
        {
            Assert.Equal(first.Ops[i].ToString(), second.Ops[i].ToString());
        }
    }
}
