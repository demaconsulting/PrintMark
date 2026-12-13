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
    ///     Proves the Letter and A4 page dimensions and the one-inch margins.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_PageSize_HasPaperDimensionsAndOneInchMargins()
    {
        // Act / Assert: Letter is 8.5 x 11 in and A4 is 210 x 297 mm in points, with 72-point margins on every side
        foreach (var (size, width, height) in new[] { (PageSize.Letter, 612.0, 792.0), (PageSize.A4, 595.28, 841.89) })
        {
            var page = BuiltInTheme.Create(size).Page;
            Assert.Equal(width, page.Width, 2);
            Assert.Equal(height, page.Height, 2);
            Assert.Equal(new Margins(72, 72, 72, 72), page.Margins);
            Assert.Equal(width - 144, page.ContentWidth, 2);
            Assert.Equal(height - 144, page.ContentHeight, 2);
        }
    }

    /// <summary>
    ///     Proves that an undefined page size is rejected.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_UndefinedPageSize_ThrowsArgumentOutOfRangeException()
    {
        // Act / Assert: a value outside the enumeration has no theme
        Assert.Throws<ArgumentOutOfRangeException>(() => BuiltInTheme.Create((PageSize)99));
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
    ///     Proves that the default furniture is the document title as header and "Page N of M" as footer, both inside
    ///     the page margins.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_Furniture_HasTitleHeaderAndPageFooterInsideMargins()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert: the templates use the documented fields and sit within the margin area
        Assert.Equal("{title}", theme.Furniture.Header?.Template);
        Assert.Equal("Page {page} of {pages}", theme.Furniture.Footer?.Template);
        Assert.True(theme.Furniture.HeaderDistance < theme.Page.Margins.Top);
        Assert.True(theme.Furniture.FooterDistance < theme.Page.Margins.Bottom);
    }

    /// <summary>
    ///     Proves that list bullets are provided for nesting and that headings are not numbered by default.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_Defaults_HaveBulletsAndUnnumberedHeadings()
    {
        // Act
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert: at least one bullet, none empty, headings unnumbered, body left aligned
        Assert.NotEmpty(theme.List.Bullets);
        Assert.All(theme.List.Bullets, bullet => Assert.NotEmpty(bullet));
        Assert.False(theme.NumberHeadings);
        Assert.Equal(TextAlignment.Left, theme.Body.Alignment);
    }

    /// <summary>
    ///     Proves that the theme is a pure function of the page size: two calls give equal values and the paper sizes
    ///     differ only in the page.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_SamePageSizeTwice_GivesEqualValues()
    {
        // Act: create the same theme twice and the other paper size once
        var first = BuiltInTheme.Create(PageSize.Letter);
        var second = BuiltInTheme.Create(PageSize.Letter);
        var a4 = BuiltInTheme.Create(PageSize.A4);

        // Assert: identical styles on repeat; the paper size changes only the page
        Assert.Equal(first.Page, second.Page);
        Assert.Equal(first.Body, second.Body);
        Assert.Equal(first.Headings, second.Headings);
        Assert.Equal(first.Furniture, second.Furniture);
        Assert.NotEqual(first.Page, a4.Page);
        Assert.Equal(first.Body, a4.Body);
        Assert.Equal(first.Headings, a4.Headings);
    }
}
