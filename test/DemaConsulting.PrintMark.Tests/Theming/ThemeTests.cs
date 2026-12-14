using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the Theme unit: the typed presentation values, which are built by hand here so that the tests do
///     not depend on the built-in theme.
/// </summary>
public class ThemeTests
{
    /// <summary>
    ///     Builds six heading styles whose sizes are 30, 25, 20, 15, 12, and 11 so that levels can be told apart.
    /// </summary>
    /// <returns>A new list of six heading styles that the caller owns and may change.</returns>
    private static List<BlockStyle> MakeHeadings()
    {
        var text = new TextStyle("Family", 10, false, false, new Rgb(0, 0, 0), 1.2);
        return
        [
            new(text with { Size = 30, Bold = true }, 6, 1, TextAlignment.Left),
            new(text with { Size = 25, Bold = true }, 5, 2, TextAlignment.Left),
            new(text with { Size = 20, Bold = true }, 4, 3, TextAlignment.Left),
            new(text with { Size = 15, Bold = true }, 3, 4, TextAlignment.Left),
            new(text with { Size = 12, Bold = true }, 2, 5, TextAlignment.Left),
            new(text with { Size = 11, Bold = true }, 1, 6, TextAlignment.Left)
        ];
    }

    /// <summary>
    ///     Builds a small theme whose heading sizes and spacing are distinct so that reads can be told apart.
    /// </summary>
    /// <param name="headings">The heading styles to use, or null for the six standard test headings.</param>
    /// <param name="bullets">The list bullets to use, or null for a single bullet.</param>
    /// <returns>A complete theme with page 600 by 800 points and margins of 50, 40, 60, and 30.</returns>
    private static Theme MakeTheme(IReadOnlyList<BlockStyle>? headings = null, IReadOnlyList<string>? bullets = null)
    {
        var black = new Rgb(0, 0, 0);
        var text = new TextStyle("Family", 10, false, false, black, 1.2);

        return new Theme(
            Page: new PageSetup(600, 800, new Margins(50, 40, 60, 30)),
            Body: new BlockStyle(text, 0, 8, TextAlignment.Left),
            Headings: headings ?? MakeHeadings(),
            Code: new CodeStyle(text, black, 5, 0, 9),
            InlineCode: new InlineCodeStyle("Mono", 0.9, null),
            Link: new LinkStyle(black, true),
            Quote: new QuoteStyle(black, black, 3, 18, 0, 8),
            List: new ListStyle(20, bullets ?? ["*"], 2, 8, 0, 8),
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
    ///     Proves that a heading level outside 1 through 6 is rejected and that the first and last levels are accepted.
    /// </summary>
    [Fact]
    public void Theme_GetHeading_LevelOutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var theme = MakeTheme();

        // Act / Assert: levels just outside the six defined ones and the extremes are rejected
        foreach (var level in new[] { int.MinValue, -1, 0, 7, 8, int.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => theme.GetHeading(level));
        }

        // Assert: the boundary levels 1 and 6 are accepted
        Assert.Equal(30, theme.GetHeading(1).Text.Size);
        Assert.Equal(11, theme.GetHeading(6).Text.Size);
    }

    /// <summary>
    ///     Proves that a theme must have exactly six heading styles, so that level 7 can never be read from a longer
    ///     list: fewer, more, and none are rejected on creation and when a variant is derived.
    /// </summary>
    [Fact]
    public void Theme_Headings_NotExactlySix_AreRejected()
    {
        // Arrange: lists of 0, 5, and 7 styles
        var six = MakeHeadings();
        var fiveStyles = six.Take(5).ToList();
        var sevenStyles = six.Append(six[0]).ToList();
        var theme = MakeTheme();

        // Act / Assert: creating a theme with a wrong number of heading styles fails
        foreach (var wrong in new[] { new List<BlockStyle>(), fiveStyles, sevenStyles })
        {
            Assert.Throws<ArgumentException>(() => MakeTheme(wrong));

            // A variant is checked the same way, and the original is not affected
            Assert.Throws<ArgumentException>(() => theme with { Headings = wrong });
        }

        Assert.Throws<ArgumentNullException>(() => MakeTheme(null, null) with { Headings = null! });
        Assert.Equal(6, theme.Headings.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => theme.GetHeading(7));
    }

    /// <summary>
    ///     Proves that a theme does not change when the list that was supplied for its headings is changed afterwards, so
    ///     that one theme can be shared by many compilations.
    /// </summary>
    [Fact]
    public void Theme_Headings_SuppliedListChangedAfterwards_ThemeIsUnchanged()
    {
        // Arrange: a heading list that the caller keeps
        var headings = MakeHeadings();
        var theme = MakeTheme(headings);
        var before = Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList();

        // Act: the caller replaces and removes entries of the list it supplied
        headings[0] = headings[5];
        headings.RemoveAt(1);

        // Assert: the theme still has the six styles it was made with
        Assert.Equal(6, theme.Headings.Count);
        Assert.Equal(before, Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList());
    }

    /// <summary>
    ///     Proves that the heading list a theme hands out cannot be used to change it, and that a variant has its own
    ///     list.
    /// </summary>
    [Fact]
    public void Theme_Headings_ReadBack_CannotBeModifiedAndVariantsDoNotShare()
    {
        // Arrange
        var theme = MakeTheme();

        // Act / Assert: the list is read-only even for a caller that treats it as a mutable list
        var asList = Assert.IsAssignableFrom<IList<BlockStyle>>(theme.Headings);
        Assert.Throws<NotSupportedException>(() => asList.Add(theme.Headings[0]));
        Assert.Throws<NotSupportedException>(() => asList[0] = theme.Headings[1]);

        // Assert: a variant with other headings leaves the original headings alone
        var other = MakeHeadings();
        other.Reverse();
        var variant = theme with { Headings = other };
        Assert.Equal(11, variant.GetHeading(1).Text.Size);
        Assert.Equal(30, theme.GetHeading(1).Text.Size);
        other.Clear();
        Assert.Equal(6, variant.Headings.Count);
    }

    /// <summary>
    ///     Proves that the bullets of a list style are copied: changing the supplied list afterwards does not change the
    ///     style, the bullets cannot be modified through the style, and a style needs at least one bullet.
    /// </summary>
    [Fact]
    public void Theme_ListStyle_Bullets_AreCopiedReadOnlyAndNeverEmpty()
    {
        // Arrange: bullets that the caller keeps
        var bullets = new List<string> { "*", "-" };
        var style = new ListStyle(20, bullets, 2, 8, 0, 8);

        // Act: the caller changes the list it supplied
        bullets[0] = "x";
        bullets.Add("+");

        // Assert: the style keeps its own bullets, which cannot be changed through it
        Assert.Equal(["*", "-"], style.Bullets);
        var asList = Assert.IsAssignableFrom<IList<string>>(style.Bullets);
        Assert.Throws<NotSupportedException>(() => asList.Add("+"));

        // Assert: a variant copies too, and an empty or missing list is rejected
        var variant = style with { Bullets = bullets };
        bullets.Clear();
        Assert.Equal(["x", "-", "+"], variant.Bullets);
        Assert.Throws<ArgumentException>(() => style with { Bullets = [] });
        Assert.Throws<ArgumentException>(() => new ListStyle(20, [], 2, 8, 0, 8));
        Assert.Throws<ArgumentNullException>(() => new ListStyle(20, null!, 2, 8, 0, 8));
    }

    /// <summary>
    ///     Proves that two themes made from the same values are equal even though their lists are separate, and that a
    ///     difference in a list entry makes them unequal.
    /// </summary>
    [Fact]
    public void Theme_Equality_SameValuesInSeparateLists_IsEqual()
    {
        // Arrange: two themes from separate but equal lists, and one with a different last heading and one with other bullets
        var first = MakeTheme(MakeHeadings(), ["*", "-"]);
        var second = MakeTheme(MakeHeadings(), ["*", "-"]);
        var otherHeadings = MakeHeadings();
        otherHeadings[5] = otherHeadings[5] with { SpaceAfter = 99 };

        // Act / Assert: equal values are equal with equal hash codes; a difference in either list is a difference
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, MakeTheme(otherHeadings, ["*", "-"]));
        Assert.NotEqual(first, MakeTheme(MakeHeadings(), ["*"]));
        Assert.Equal(first.List, second.List);
        Assert.Equal(first.List.GetHashCode(), second.List.GetHashCode());
    }

    /// <summary>
    ///     Proves that every style family of a theme returns the values that it was created with.
    /// </summary>
    [Fact]
    public void Theme_Styles_EveryStyleFamily_ReturnsTheValuesSupplied()
    {
        // Arrange / Act: a theme built by hand from distinct values
        var theme = MakeTheme(bullets: ["*", "-"]);

        // Assert: body text, code, inline code, link, quotation, list, rule, and furniture carry their values
        Assert.Equal(("Family", 10.0, 1.2, 8.0), (theme.Body.Text.Family, theme.Body.Text.Size, theme.Body.Text.LineHeight, theme.Body.SpaceAfter));
        Assert.Equal((5.0, 9.0), (theme.Code.Padding, theme.Code.SpaceAfter));
        Assert.Equal(("Mono", 0.9, (Rgb?)null), (theme.InlineCode.Family, theme.InlineCode.SizeScale, theme.InlineCode.Background));
        Assert.True(theme.Link.Underline);
        Assert.Equal((3.0, 18.0, 8.0), (theme.Quote.BarWidth, theme.Quote.Indent, theme.Quote.SpaceAfter));
        Assert.Equal((20.0, 2.0, 8.0), (theme.List.Indent, theme.List.TightItemSpacing, theme.List.LooseItemSpacing));
        Assert.Equal(["*", "-"], theme.List.Bullets);
        Assert.Equal((1.0, 10.0, 10.0), (theme.Rule.Thickness, theme.Rule.SpaceBefore, theme.Rule.SpaceAfter));
        Assert.Equal((null, null, 36.0, 36.0), (theme.Furniture.Header, theme.Furniture.Footer, theme.Furniture.HeaderDistance, theme.Furniture.FooterDistance));
        Assert.False(theme.NumberHeadings);
    }

    /// <summary>
    ///     Proves that a variant derived from a theme can be changed in several places without changing the theme it came
    ///     from.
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
