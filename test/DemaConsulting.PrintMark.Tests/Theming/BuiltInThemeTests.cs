using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the BuiltInTheme unit: the default appearance for each supported page size.
/// </summary>
public class BuiltInThemeTests
{
    /// <summary>
    ///     The families the library bundles; every style of the built-in theme must name one of them.
    /// </summary>
    private static readonly string[] BundledFamilies = ["Liberation Sans", "Liberation Serif", "Liberation Mono"];

    /// <summary>
    ///     Collects every text style of a theme so that a property can be checked for all of them.
    /// </summary>
    /// <param name="theme">The theme to collect from.</param>
    /// <returns>The body, heading, code, and running text styles.</returns>
    private static IEnumerable<TextStyle> AllTextStyles(Theme theme) =>
        new[] { theme.Body.Text, theme.Code.Text, theme.Furniture.Text }.Concat(theme.Headings.Select(h => h.Text));

    /// <summary>
    ///     Proves the Letter and A4 page dimensions and the content area that the margins leave.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_PageSize_HasPaperDimensionsAndContentArea()
    {
        // Act / Assert: Letter is 8.5 x 11 in and A4 is 210 x 297 mm in points; the content area is the page less 144
        foreach (var (size, width, height) in new[] { (PageSize.Letter, 612.0, 792.0), (PageSize.A4, 595.28, 841.89) })
        {
            var page = BuiltInTheme.Create(size).Page;
            Assert.Equal(width, page.Width, 2);
            Assert.Equal(height, page.Height, 2);
            Assert.Equal(width - 144, page.ContentWidth, 2);
            Assert.Equal(height - 144, page.ContentHeight, 2);
        }
    }

    /// <summary>
    ///     Proves the one-inch margins on every side for both paper sizes.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_PageSize_HasOneInchMargins()
    {
        // Act / Assert: 72 points on the top, right, bottom, and left for each size
        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            Assert.Equal(new Margins(72, 72, 72, 72), BuiltInTheme.Create(size).Page.Margins);
        }
    }

    /// <summary>
    ///     Proves that a page size that is not Letter or A4 is rejected, at the boundaries of the enumeration and at
    ///     the extremes of its integer range.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_UndefinedPageSize_ThrowsArgumentOutOfRangeException()
    {
        // Act / Assert: values just outside the enumeration, and the extremes, have no theme
        foreach (var value in new[] { int.MinValue, -1, 2, 99, int.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BuiltInTheme.Create((PageSize)value));
        }
    }

    /// <summary>
    ///     Proves that every text style names a bundled font family and that code uses the fixed-pitch one.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_TextStyles_UseBundledFamilies()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert: every style, plus inline code, names a bundled family; code uses the mono family
        Assert.All(AllTextStyles(theme), style => Assert.Contains(style.Family, BundledFamilies));
        Assert.Contains(theme.InlineCode.Family, BundledFamilies);
        Assert.Equal("Liberation Mono", theme.Code.Text.Family);
        Assert.Equal("Liberation Mono", theme.InlineCode.Family);
        Assert.Equal("Liberation Sans", theme.Body.Text.Family);
    }

    /// <summary>
    ///     Proves that body text is in the sans-serif family and code in the fixed-pitch family, each with a positive
    ///     size and a line height of more than one line.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_BodyAndCode_UseSansAndFixedPitchWithReadableSpacing()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.A4);

        // Act / Assert
        Assert.Equal(BuiltInTheme.SansFamily, theme.Body.Text.Family);
        Assert.Equal(BuiltInTheme.MonoFamily, theme.Code.Text.Family);
        Assert.All(new[] { theme.Body.Text, theme.Code.Text }, style =>
        {
            Assert.True(style.Size > 0);
            Assert.True(style.LineHeight > 1.0);
        });
    }

    /// <summary>
    ///     Proves that there are exactly six heading styles, all bold, with sizes that fall from level 1 to level 6 and
    ///     are never smaller than body text.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_Headings_AreBoldAndShrinkWithLevel()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.A4);

        // Act: read the six levels
        var sizes = Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList();

        // Assert: strictly decreasing, at least body size, and bold
        Assert.Equal(6, theme.Headings.Count);
        Assert.Equal(sizes.OrderByDescending(s => s), sizes);
        Assert.Equal(6, sizes.Distinct().Count());
        Assert.All(sizes, size => Assert.True(size >= theme.Body.Text.Size));
        Assert.All(theme.Headings, heading => Assert.True(heading.Text.Bold));
    }

    /// <summary>
    ///     Proves that every text color reaches the contrast that accessible text needs against its background.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_TextColors_MeetAccessibleContrast()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Act / Assert: text on white paper (body, headings, quote, link, running text) is at least 4.5 to 1
        Assert.All(
            AllTextStyles(theme).Select(s => s.Color).Append(theme.Quote.TextColor).Append(theme.Link.Color),
            color => Assert.True(Rgb.ContrastRatio(color, Rgb.White) >= 4.5));

        // Assert: code text on its own panel color is as readable
        Assert.True(Rgb.ContrastRatio(theme.Code.Text.Color, theme.Code.Background) >= 4.5);
    }

    /// <summary>
    ///     Proves that the default furniture is the document title as header and "Page N of M" as footer.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_Furniture_HasTitleHeaderAndPageFooter()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert: the templates use the documented fields
        Assert.Equal("{title}", theme.Furniture.Header?.Template);
        Assert.Equal("Page {page} of {pages}", theme.Furniture.Footer?.Template);
    }

    /// <summary>
    ///     Proves that the header and footer sit inside the page margins for both paper sizes.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_Furniture_SitsInsideTheMargins()
    {
        // Act / Assert: the distances from the page edge are positive and smaller than the margins
        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            var theme = BuiltInTheme.Create(size);
            Assert.InRange(theme.Furniture.HeaderDistance, 0.001, theme.Page.Margins.Top - 0.001);
            Assert.InRange(theme.Furniture.FooterDistance, 0.001, theme.Page.Margins.Bottom - 0.001);
        }
    }

    /// <summary>
    ///     Proves that three nesting levels have a bullet each and that the bullets differ.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_ListBullets_AreDistinctForThreeLevels()
    {
        // Act
        var bullets = BuiltInTheme.Create(PageSize.Letter).List.Bullets;

        // Assert: at least three bullets, none empty, all different
        Assert.True(bullets.Count >= 3);
        Assert.All(bullets, bullet => Assert.NotEmpty(bullet));
        Assert.Equal(bullets.Count, bullets.Distinct().Count());
    }

    /// <summary>
    ///     Proves that headings are not numbered and body text is left aligned by default.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_Options_AreUnnumberedHeadingsAndLeftAlignedBody()
    {
        // Act
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert
        Assert.False(theme.NumberHeadings);
        Assert.Equal(TextAlignment.Left, theme.Body.Alignment);
    }

    /// <summary>
    ///     Proves that the theme is a pure function of the page size: two calls give equal values in every field.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_SamePageSizeTwice_GivesEqualValues()
    {
        // Act: create the same theme twice for each paper size
        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            var first = BuiltInTheme.Create(size);
            var second = BuiltInTheme.Create(size);

            // Assert: every part is equal (compared one by one so that a failure names the part) and so is the whole
            Assert.Equal(first.Page, second.Page);
            Assert.Equal(first.Body, second.Body);
            Assert.Equal(first.Headings, second.Headings);
            Assert.Equal(first.Code, second.Code);
            Assert.Equal(first.InlineCode, second.InlineCode);
            Assert.Equal(first.Link, second.Link);
            Assert.Equal(first.Quote, second.Quote);
            Assert.Equal(first.List, second.List);
            Assert.Equal(first.Rule, second.Rule);
            Assert.Equal(first.Furniture, second.Furniture);
            Assert.Equal(first.NumberHeadings, second.NumberHeadings);
            Assert.Equal(first, second);
        }
    }

    /// <summary>
    ///     Proves that the two paper sizes differ only in the page: every other value of the Letter theme equals the
    ///     one of the A4 theme.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_PageSizes_DifferOnlyInPage()
    {
        // Act
        var letter = BuiltInTheme.Create(PageSize.Letter);
        var a4 = BuiltInTheme.Create(PageSize.A4);

        // Assert: the pages differ, each remaining field is equal one by one, and the whole themes agree once the page
        // is replaced
        Assert.NotEqual(letter.Page, a4.Page);
        Assert.Equal(letter.Body, a4.Body);
        Assert.Equal(letter.Headings, a4.Headings);
        Assert.Equal(letter.Code, a4.Code);
        Assert.Equal(letter.InlineCode, a4.InlineCode);
        Assert.Equal(letter.Link, a4.Link);
        Assert.Equal(letter.Quote, a4.Quote);
        Assert.Equal(letter.List, a4.List);
        Assert.Equal(letter.Rule, a4.Rule);
        Assert.Equal(letter.Furniture, a4.Furniture);
        Assert.Equal(letter.NumberHeadings, a4.NumberHeadings);
        Assert.Equal(letter, a4 with { Page = letter.Page });
    }
}
