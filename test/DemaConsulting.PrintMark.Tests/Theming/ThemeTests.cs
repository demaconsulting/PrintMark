using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the Theme unit: the typed presentation values, which are built by hand here so that the tests do
///     not depend on the built-in theme.
/// </summary>
public class ThemeTests
{
    /// <summary>
    ///     Builds a small theme whose heading sizes and spacing are distinct so that reads can be told apart.
    /// </summary>
    /// <returns>A complete theme with page 600 by 800 points and margins of 50, 40, 60, and 30.</returns>
    private static Theme MakeTheme()
    {
        var black = new Rgb(0, 0, 0);
        var text = new TextStyle("Family", 10, false, false, black, 1.2);
        BlockStyle[] headings =
        [
            new(text with { Size = 30, Bold = true }, 6, 1, TextAlignment.Left),
            new(text with { Size = 25, Bold = true }, 5, 2, TextAlignment.Left),
            new(text with { Size = 20, Bold = true }, 4, 3, TextAlignment.Left),
            new(text with { Size = 15, Bold = true }, 3, 4, TextAlignment.Left),
            new(text with { Size = 12, Bold = true }, 2, 5, TextAlignment.Left),
            new(text with { Size = 11, Bold = true }, 1, 6, TextAlignment.Left)
        ];

        return new Theme(
            Page: new PageSetup(600, 800, new Margins(50, 40, 60, 30)),
            Body: new BlockStyle(text, 0, 8, TextAlignment.Left),
            Headings: headings,
            Code: new CodeStyle(text, black, 5, 0, 9),
            InlineCode: new InlineCodeStyle("Mono", 0.9, null),
            Link: new LinkStyle(black, true),
            Quote: new QuoteStyle(black, black, 3, 18, 0, 8),
            List: new ListStyle(20, ["*"], 2, 8, 0, 8),
            Rule: new RuleStyle(black, 1, 10, 10),
            Furniture: new PageFurniture(null, null, text, 36, 36),
            NumberHeadings: false);
    }

    /// <summary>
    ///     Proves that the content area is the page minus the margins.
    /// </summary>
    [Fact]
    public void Theme_PageSetup_ContentArea_IsPageMinusMargins()
    {
        // Arrange: a page 600 by 800 with margins top 50, right 40, bottom 60, left 30
        var page = MakeTheme().Page;

        // Act / Assert: width is 600 - 30 - 40 and height is 800 - 50 - 60
        Assert.Equal(530, page.ContentWidth);
        Assert.Equal(690, page.ContentHeight);
    }

    /// <summary>
    ///     Proves that each heading level returns the style that was supplied for that level.
    /// </summary>
    [Fact]
    public void Theme_GetHeading_ValidLevel_ReturnsStyleOfThatLevel()
    {
        // Arrange: a theme whose heading sizes differ per level (30, 25, 20, 15, 12, 11)
        var theme = MakeTheme();

        // Act: read the style of every level
        var sizes = Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList();

        // Assert: each level returned the style supplied for it
        Assert.Equal([30.0, 25.0, 20.0, 15.0, 12.0, 11.0], sizes);
    }

    /// <summary>
    ///     Proves that a heading level outside 1 through 6 is rejected.
    /// </summary>
    [Fact]
    public void Theme_GetHeading_LevelOutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var theme = MakeTheme();

        // Act / Assert: levels outside the six defined ones are rejected
        foreach (var level in new[] { -1, 0, 7 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => theme.GetHeading(level));
        }
    }

    /// <summary>
    ///     Proves that a variant theme can be derived without changing the original.
    /// </summary>
    [Fact]
    public void Theme_WithExpression_ProducesVariantAndLeavesOriginalUnchanged()
    {
        // Arrange: an original theme
        var original = MakeTheme();

        // Act: derive a variant with justified body text and numbered headings
        var variant = original with
        {
            Body = original.Body with { Alignment = TextAlignment.Justify },
            NumberHeadings = true
        };

        // Assert: the variant carries the changes and the original keeps its values
        Assert.Equal(TextAlignment.Justify, variant.Body.Alignment);
        Assert.True(variant.NumberHeadings);
        Assert.Equal(TextAlignment.Left, original.Body.Alignment);
        Assert.False(original.NumberHeadings);
    }

    /// <summary>
    ///     Proves that a valid color text is parsed into its components.
    /// </summary>
    [Fact]
    public void Theme_Rgb_FromHex_ValidText_ReturnsComponents()
    {
        // Act / Assert: black, white, and a lower-case mixed color are parsed into their components
        Assert.Equal(new Rgb(0, 0, 0), Rgb.FromHex("#000000"));
        Assert.Equal(new Rgb(255, 255, 255), Rgb.FromHex("#FFFFFF"));
        Assert.Equal(new Rgb(11, 87, 208), Rgb.FromHex("#0b57d0"));
    }

    /// <summary>
    ///     Proves that color text that is not exactly #RRGGBB is rejected.
    /// </summary>
    [Fact]
    public void Theme_Rgb_FromHex_InvalidText_ThrowsFormatException()
    {
        // Act / Assert: anything but a number sign and six hexadecimal digits is rejected
        foreach (var hex in new[] { string.Empty, "000000", "#00000", "#0000000", "#GGGGGG", "#-00000" })
        {
            Assert.Throws<FormatException>(() => Rgb.FromHex(hex));
        }
    }

    /// <summary>
    ///     Proves that a null color text is rejected with an argument exception.
    /// </summary>
    [Fact]
    public void Theme_Rgb_FromHex_Null_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => Rgb.FromHex(null!));
    }

    /// <summary>
    ///     Proves the contrast ratio at its extremes and its symmetry.
    /// </summary>
    [Fact]
    public void Theme_Rgb_ContrastRatio_ExtremesAndSymmetry()
    {
        // Arrange
        var black = new Rgb(0, 0, 0);
        var grey = Rgb.FromHex("#777777");

        // Act / Assert: black on white is 21, a color against itself is 1, and the order does not matter
        Assert.Equal(21, Rgb.ContrastRatio(black, Rgb.White), 6);
        Assert.Equal(1, Rgb.ContrastRatio(grey, grey), 6);
        Assert.Equal(Rgb.ContrastRatio(grey, Rgb.White), Rgb.ContrastRatio(Rgb.White, grey), 12);
        Assert.InRange(Rgb.ContrastRatio(grey, Rgb.White), 4.4, 4.6);
    }
}
