using System.Globalization;
using System.Text;
using DemaConsulting.CanvasNet.MathMl;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="MathRenderer"/>: TeX math drawn as vector paths and text of the bundled math font with the
///     baseline that CanvasNet reports, the same drawing for the same input, and every kind of TeX that cannot be drawn
///     (an unsupported command, a syntax error, a character no font has, a text that is too large or too deep) as a result
///     with no drawing and the reasons, never as an exception.
/// </summary>
public class MathRendererTests
{
    private static readonly Rgb Black = new(0, 0, 0);

    private static RenderedMath Render(string tex, bool display = false, double size = 11) =>
        new MathRenderer(FontLibrary.Default).Render(tex, display, size, Black);

    /// <summary>
    ///     Writes everything that decides a drawing as text, so that two drawings can be compared.
    /// </summary>
    private static string Dump(VectorDrawing drawing)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{drawing.Width}x{drawing.Height}");
        foreach (var op in drawing.Ops)
        {
            switch (op)
            {
                case VectorPath path:
                    text.Append(CultureInfo.InvariantCulture, $"|P {string.Join(',', path.Verbs)} {string.Join(',', path.Coordinates)} {path.Fill}");
                    break;
                case VectorText run:
                    text.Append(CultureInfo.InvariantCulture, $"|T {run.Text} {run.Face.Family} {run.Size} {run.A} {run.B} {run.C} {run.D} {run.E} {run.F} {run.Color}");
                    break;
                default:
                    text.Append("|?").Append(op.GetType().Name);
                    break;
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Proves that math is drawn as vector paths and text of the bundled math font, with no image operation, for the
    ///     plain, scripted, fractional, radical, matrix, and operator forms of TeX, inline and display.
    /// </summary>
    /// <param name="tex">The TeX text.</param>
    /// <param name="display">Whether it is display math.</param>
    [Theory]
    [InlineData("x", false)]
    [InlineData("a_b*c", false)]
    [InlineData("E = mc^2", false)]
    [InlineData("\\alpha + \\beta", false)]
    [InlineData("\\mathbb{R}", false)]
    [InlineData("\\overline{x}", false)]
    [InlineData("\\sqrt[3]{x}", false)]
    [InlineData("\\frac{a}{b}", false)]
    [InlineData("\\frac{a}{b}", true)]
    [InlineData("\\sum_{i=1}^{n} i^2 = \\frac{n(n+1)}{2}", true)]
    [InlineData("\\left( \\frac{a}{b} \\right)", true)]
    [InlineData("\\int_0^\\infty e^{-x^2}\\,dx = \\frac{\\sqrt{\\pi}}{2}", true)]
    [InlineData("\\begin{pmatrix} a & b \\\\ c & d \\end{pmatrix}", true)]
    [InlineData("\\lim_{x\\to 0} \\frac{\\sin x}{x} = 1", true)]
    public void MathRenderer_Render_SupportedTex_IsVectorGraphicsWithNoProblems(string tex, bool display)
    {
        // Act
        var math = Render(tex, display);

        // Assert
        Assert.True(math.IsDrawn, string.Join("; ", math.Problems));
        Assert.Empty(math.Problems);
        var drawing = math.Drawing!;
        Assert.NotEmpty(drawing.Ops);
        Assert.All(drawing.Ops, op => Assert.True(op is VectorPath or VectorText, op.GetType().Name));
        Assert.DoesNotContain(drawing.Ops, op => op is VectorImage);
        Assert.True(math.Width > 0 && math.Ascent > 0 && math.Descent >= 0);
        Assert.Equal(math.Ascent + math.Descent, math.Height, 9);
    }

    /// <summary>
    ///     Proves that the drawing of an equation is transparent (no white background of its own), so that it stands in the text on
    ///     the color of its place (a table header, a box, a panel).
    /// </summary>
    [Fact]
    public void MathRenderer_Render_Drawing_IsTransparent()
    {
        // Act
        var math = Render("\\frac{a}{b}");

        // Assert
        Assert.True(math.Drawing!.Transparent);
    }

    /// <summary>
    ///     Proves that the characters of an equation are text in the math font of the bundled fonts (the letters are the
    ///     mathematical italic letters of Unicode, which is why the layout gives the TeX as replacement text).
    /// </summary>
    [Fact]
    public void MathRenderer_Render_Letters_AreTextInTheBundledMathFont()
    {
        // Act
        var math = Render("E = mc^2");

        // Assert
        var runs = math.Drawing!.Ops.OfType<VectorText>().ToList();
        Assert.Contains(runs, run => run.Text == "=");
        Assert.Contains(runs, run => run.Text == "2");
        Assert.All(runs, run => Assert.Contains("Math", run.Face.Family, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Proves that the baseline of the result is the baseline that CanvasNet reports, in points, and that the width and
    ///     the depth follow from the same picture.
    /// </summary>
    /// <param name="tex">The TeX text.</param>
    /// <param name="display">Whether it is display math.</param>
    [Theory]
    [InlineData("x", false)]
    [InlineData("\\frac{a}{b}", false)]
    [InlineData("\\sum_{i=1}^{n} \\frac{1}{i}", true)]
    [InlineData("x_{1}", false)]
    public void MathRenderer_Render_Baseline_IsTheBaselineOfCanvasNet(string tex, bool display)
    {
        // Arrange: the picture that CanvasNet draws at the size and resolution of the renderer
        var mode = display ? MathMlDisplay.Block : MathMlDisplay.Inline;
        var picture = MathMlDocument.ParseTex(tex, mode).RenderSvg(new MathMlRenderOptions
        {
            FontSize = 11 / MathRenderer.PointsPerPixel,
            Scale = MathRenderer.Resolution,
            Display = mode
        }, TestContext.Current.CancellationToken);
        const double unit = MathRenderer.PointsPerPixel / MathRenderer.Resolution;

        // Act
        var math = Render(tex, display);

        // Assert
        Assert.Equal(picture.Baseline * unit, math.Ascent, 9);
        Assert.Equal((picture.Height - picture.Baseline) * unit, math.Descent, 9);
        Assert.Equal(picture.Width * unit, math.Width, 9);
    }

    /// <summary>
    ///     Proves that a tall equation has more above and below its baseline than a letter, that display style is taller than
    ///     inline style for the same fraction, and that a larger font size gives a larger equation.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_TallMath_HasAscentAndDescentBeyondALetter()
    {
        // Act
        var letter = Render("x");
        var fraction = Render("\\frac{a}{b}");
        var display = Render("\\frac{a}{b}", display: true);
        var big = Render("x", size: 22);

        // Assert
        Assert.True(fraction.Ascent > letter.Ascent && fraction.Descent > letter.Descent + 2);
        Assert.True(display.Height > fraction.Height);
        Assert.True(big.Width > 1.5 * letter.Width && big.Ascent > 1.5 * letter.Ascent && big.Height > 1.5 * letter.Height);
    }

    /// <summary>
    ///     Proves that the same TeX in places of different text sizes (the body, a heading, a table cell) is drawn once for each
    ///     size, and that the drawing grows with the size, so that the equation of a heading is bigger than the one of the body.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_SeveralSizes_AreEachDrawnOnceAndGrowWithTheSize()
    {
        // Arrange
        var renderer = new MathRenderer(FontLibrary.Default);
        const string tex = "\\frac{a}{b} + x^2";

        // Act
        var body = renderer.Render(tex, false, 11, Black);
        var heading = renderer.Render(tex, false, 24, Black);
        var table = renderer.Render(tex, false, 9, Black);

        // Assert
        Assert.Same(body, renderer.Render(tex, false, 11, Black));
        Assert.Same(heading, renderer.Render(tex, false, 24, Black));
        Assert.Same(table, renderer.Render(tex, false, 9, Black));
        Assert.True(heading.Width > body.Width * 2 && heading.Height > body.Height * 2);
        Assert.True(table.Width < body.Width && table.Height < body.Height);
    }

    /// <summary>
    ///     Proves that the same TeX gives the same drawing every time, with one renderer and with two, and that the result is
    ///     kept for the same text, mode, size, and color, but not for another.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_SameInput_GivesTheSameDrawingAndIsCached()
    {
        // Arrange
        var renderer = new MathRenderer(FontLibrary.Default);
        const string tex = "\\sum_{i=1}^{n} \\frac{x_i}{\\sqrt{i}}";

        // Act
        var first = renderer.Render(tex, true, 11, Black);
        var again = renderer.Render(tex, true, 11, Black);
        var other = new MathRenderer(FontLibrary.Default).Render(tex, true, 11, Black);
        var inline = renderer.Render(tex, false, 11, Black);
        var larger = renderer.Render(tex, true, 12, Black);
        var colored = renderer.Render(tex, true, 11, new Rgb(200, 0, 0));

        // Assert
        Assert.Same(first, again);
        Assert.Equal(Dump(first.Drawing!), Dump(other.Drawing!));
        Assert.NotSame(first, inline);
        Assert.NotSame(first, larger);
        Assert.NotEqual(Dump(first.Drawing!), Dump(colored.Drawing!));
    }

    /// <summary>
    ///     Proves that the color of the text around the equation is the color of the equation.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_Color_IsTheColorOfTheText()
    {
        // Act
        var math = new MathRenderer(FontLibrary.Default).Render("x + \\frac{1}{2}", false, 11, new Rgb(10, 20, 30));

        // Assert
        Assert.All(math.Drawing!.Ops.OfType<VectorText>(), run => Assert.Equal(new Rgb(10, 20, 30), run.Color));
        Assert.All(math.Drawing.Ops.OfType<VectorPath>(), path => Assert.Equal(new Rgb(10, 20, 30), path.Fill));
    }

    /// <summary>
    ///     Proves that an unsupported command is reported by name and that the equation is not drawn (it is never dropped
    ///     silently and never drawn with a marker), also when several commands are unsupported.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_UnsupportedCommand_IsAProblemThatNamesIt()
    {
        // Act
        var one = Render("x \\foo y");
        var two = Render("\\foo + \\baz + \\foo");

        // Assert
        Assert.False(one.IsDrawn);
        Assert.Null(one.Drawing);
        Assert.Contains("\\foo", Assert.Single(one.Problems), StringComparison.Ordinal);
        Assert.DoesNotContain("marker", one.Problems[0], StringComparison.Ordinal);
        Assert.Equal(2, two.Problems.Count);
        Assert.Contains(two.Problems, problem => problem.Contains("\\baz", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a syntax error is a problem that says where it is, that a character that no bundled font has is a
    ///     problem, and that an empty equation is one.
    /// </summary>
    /// <param name="tex">The TeX text.</param>
    /// <param name="expected">What the problem says.</param>
    [Theory]
    [InlineData("\\frac{a", "syntax error")]
    [InlineData("x^^2", "syntax error")]
    [InlineData("\\left( x", "syntax error")]
    [InlineData("\\begin{matrix} a \\end{pmatrix}", "syntax error")]
    [InlineData("\\text{\u6F22}", "no glyph")]
    [InlineData("   ", "empty")]
    public void MathRenderer_Render_MalformedOrMissingGlyph_IsAProblemWithNoDrawing(string tex, string expected)
    {
        // Act
        var math = Render(tex);

        // Assert
        Assert.False(math.IsDrawn);
        Assert.Contains(expected, Assert.Single(math.Problems), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that math that is too large (more characters than the limit), too deeply nested, or too heavy to lay out is
    ///     a problem and not an exception, and that hostile TeX of many shapes ends with a result.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_HostileTex_OnlyProducesProblemsAndDrawings()
    {
        // Arrange
        string[] hostile =
        [
            new string('x', MathRenderer.MaxTexLength + 1),
            new string('{', 5_000) + new string('}', 5_000),
            string.Concat(Enumerable.Repeat("\\frac{", 300)) + "x" + new string('}', 300) + new string('}', 300),
            string.Concat(Enumerable.Repeat("x^{", 400)) + "y" + new string('}', 400),
            string.Concat(Enumerable.Repeat("\\sqrt{", 500)) + "x" + new string('}', 500),
            string.Concat(Enumerable.Repeat("\\left(", 500)) + "x",
            "\\begin{matrix}" + string.Concat(Enumerable.Repeat("a & ", 3_000)) + "b\\end{matrix}",
            "\\begin{matrix}" + string.Concat(Enumerable.Repeat("a \\\\ ", 3_000)) + "b\\end{matrix}",
            string.Concat(Enumerable.Repeat("\\text{x}", 3_000)),
            string.Concat(Enumerable.Repeat("\\unknown", 2_000)),
            "\\\\\\\\\\\\\\\\\\",
            "\\",
            "{",
            "}",
            "$",
            "\0",
            "\uD800",
            "\\frac{\\frac{\\frac{\\frac{a}{b}}{c}}{d}}{e}",
            string.Concat(Enumerable.Repeat("x", 15_000))
        ];

        // Act
        var results = hostile.Select(tex => Render(tex, display: true)).ToList();

        // Assert
        Assert.Equal(hostile.Length, results.Count);
        Assert.All(results, math => Assert.True(math.IsDrawn ? math.Problems.Count == 0 : math.Problems.Count > 0));
        Assert.False(results[0].IsDrawn);
        Assert.Contains("too large", results[0].Problems[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an argument that is not usable is a programming mistake: a null text, and a font size that is not a
    ///     positive finite number.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_BadArguments_Throw()
    {
        // Arrange
        var renderer = new MathRenderer(FontLibrary.Default);

        // Act and assert
        Assert.Throws<ArgumentNullException>(() => renderer.Render(null!, false, 11, Black));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Render("x", false, 0, Black));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Render("x", false, -1, Black));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Render("x", false, double.NaN, Black));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Render("x", false, double.PositiveInfinity, Black));
        Assert.Throws<ArgumentNullException>(() => new MathRenderer(null!));
    }
}
