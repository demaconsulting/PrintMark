using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the weight rules of <see cref="BlockLayouter"/>: the weight of body text and headings reaches the
///     face of each line, strong text is at least bold and never lighter than the text around it, emphasis keeps the
///     weight, inline code takes the weight class of the text around it, and a character style with a weight replaces it.
///     The theme, fonts, and line breaker are documented dependencies and are used for real.
/// </summary>
public class BlockLayouterWeightTests
{
    /// <summary>
    ///     Makes a theme whose body is Montserrat at a weight and whose first heading is Montserrat at another.
    /// </summary>
    /// <param name="body">The weight of the body.</param>
    /// <param name="heading">The weight of the level 1 heading.</param>
    /// <returns>The theme.</returns>
    private static Theme MontserratTheme(int body, int heading)
    {
        var theme = DefaultTheme();
        var headings = theme.Headings.ToList();
        headings[0] = headings[0] with { Text = headings[0].Text with { Family = "Montserrat", Weight = heading } };
        return theme with
        {
            Body = theme.Body with { Text = theme.Body.Text with { Family = "Montserrat", Weight = body } },
            Headings = headings
        };
    }

    /// <summary>
    ///     Lays out a document and returns the segments of its first text line.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="theme">The theme.</param>
    /// <returns>The segments.</returns>
    private static IReadOnlyList<LineSegment> Segments(Document document, Theme theme) =>
        new BlockLayouter(theme, FontLibrary.Default).Layout(document)
            .SelectMany(row => row.Items).OfType<RowText>().First().Line.Segments;

    /// <summary>
    ///     Proves that the weight of the body style is the weight of the face of its lines, and that the weight of the
    ///     heading style is the weight of the heading.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_StyleWeight_IsTheWeightOfTheFace()
    {
        // Arrange
        var theme = MontserratTheme(300, 800);

        // Act
        var body = Segments(Doc(Para("Plain text")), theme)[0].Style.Face;
        var heading = Segments(Doc(Head(1, "Title")), theme)[0].Style.Face;

        // Assert: the request is kept, and the face drawn is the Light and the ExtraBold of Montserrat
        Assert.Equal((300, 300), (body.Weight, body.Font.Weight));
        Assert.Equal((800, 800), (heading.Weight, heading.Font.Weight));
    }

    /// <summary>
    ///     Proves that strong text in light text is bold (700), and that strong text in a heavier heading keeps the heavier
    ///     weight, so that a switch to bold never lightens.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_StrongText_IsAtLeastBoldAndNeverLighter()
    {
        // Arrange
        var theme = MontserratTheme(300, 800);

        // Act
        var inBody = Segments(ParaDocument(new Strong([new TextRun("firm")])), theme).Single(s => s.Text == "firm").Style.Face;
        var inHeading = Segments(Doc(new Heading(1, [new Strong([new TextRun("firm")])], string.Empty, "test.md", 1)), theme).Single(s => s.Text == "firm").Style.Face;

        // Assert
        Assert.Equal(700, inBody.Weight);
        Assert.Equal(800, inHeading.Weight);
    }

    /// <summary>
    ///     Proves that emphasis keeps the weight and toggles the slant, also in strong text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Emphasis_KeepsTheWeight()
    {
        // Arrange
        var theme = MontserratTheme(300, 800);

        // Act
        var segments = Segments(ParaDocument(new Emphasis([new TextRun("slant")]), new TextRun(" "), new Strong([new Emphasis([new TextRun("both")])])), theme);
        var slant = segments.Single(s => s.Text == "slant").Style.Face;
        var both = segments.Single(s => s.Text == "both").Style.Face;

        // Assert
        Assert.Equal((300, true), (slant.Weight, slant.Italic));
        Assert.Equal((700, true), (both.Weight, both.Italic));
    }

    /// <summary>
    ///     Proves that inline code takes the weight class of the text around it, never a weight that the code family lacks:
    ///     regular in light text and bold in extra-bold text.
    /// </summary>
    [Theory]
    [InlineData(300, 400)]
    [InlineData(400, 400)]
    [InlineData(599, 400)]
    [InlineData(600, 700)]
    [InlineData(800, 700)]
    public void BlockLayouter_Layout_InlineCode_TakesTheWeightClassOfTheText(int body, int expected)
    {
        // Arrange
        var theme = MontserratTheme(body, 700);

        // Act
        var code = Segments(ParaDocument(new CodeSpan("code")), theme).Single(s => s.Text == "code").Style.Face;

        // Assert
        Assert.Equal("Liberation Mono", code.Family);
        Assert.Equal(expected, code.Weight);
    }

    /// <summary>
    ///     Proves that a character style with a weight replaces the weight of the text around it, and one without keeps it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_SpanWeight_ReplacesTheSurroundingWeight()
    {
        // Arrange
        var theme = MontserratTheme(300, 800) with
        {
            Spans = new Dictionary<string, SpanStyle> { ["heavy"] = new(Weight: 800), ["plain"] = new(Color: new Rgb(1, 2, 3)) }
        };

        // Act
        var segments = Segments(ParaDocument(new Span("heavy", [new TextRun("heavy")]), new TextRun(" "), new Span("plain", [new TextRun("plain")])), theme);

        // Assert
        Assert.Equal(800, segments.Single(s => s.Text == "heavy").Style.Face.Weight);
        Assert.Equal(300, segments.Single(s => s.Text == "plain").Style.Face.Weight);
    }

    /// <summary>
    ///     Proves that the weight of a style is applied to a bold flag that agrees with it: a heading with weight 400 is
    ///     regular text, so that the weight and not the built-in bold decides.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HeadingWithRegularWeight_IsNotBold()
    {
        // Arrange
        var theme = MontserratTheme(400, 400);

        // Act
        var face = Segments(Doc(Head(1, "Title")), theme)[0].Style.Face;

        // Assert
        Assert.False(face.Bold);
        Assert.Equal(400, face.Font.Weight);
    }

    /// <summary>
    ///     Makes a document of one paragraph of inlines.
    /// </summary>
    /// <param name="inlines">The inlines.</param>
    /// <returns>The document.</returns>
    private static Document ParaDocument(params IInline[] inlines) => Doc(ParaOf(inlines));
}
