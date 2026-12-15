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
            Assert.Equal(new Insets(72, 72, 72, 72), BuiltInTheme.Create(size).Page.Margins);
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

    /// <summary>
    ///     Proves that the content styles that need no configuration follow the body text, use bundled families, and
    ///     have readable colors: tables, captions, figures, navigation, signatories, revisions, and admonitions.
    /// </summary>
    [Fact]
    public void BuiltInTheme_Create_ContentStyles_ProvideReadableDefaultsForEveryKindOfContent()
    {
        // Arrange
        var theme = BuiltInTheme.Create(PageSize.Letter);
        var table = theme.EffectiveTable;
        var caption = theme.EffectiveCaption;

        // Assert: table and caption text follow the body family, and the text is readable on its fills and on paper
        Assert.Equal(theme.Body.Text.Family, table.Text.Family);
        Assert.Contains(caption.Block.Text.Family, BundledFamilies);
        Assert.True(Rgb.ContrastRatio(table.Text.Color, table.HeaderFill ?? Rgb.White) >= 4.5);
        Assert.True(Rgb.ContrastRatio(table.Text.Color, table.StripeFill ?? Rgb.White) >= 4.5);
        Assert.True(Rgb.ContrastRatio(caption.Block.Text.Color, Rgb.White) >= 4.5);

        // Assert: figures are centered with a numbered caption below, and the typography is the standard one
        Assert.Equal((TextAlignment.Center, CaptionPosition.Below, true), (theme.Figure.Align, theme.Figure.CaptionPosition, theme.Figure.Number));
        Assert.Equal(Typography.Default, theme.Typography);
        Assert.True(theme.Typography.Kerning);
        Assert.False(theme.Typography.Justify);

        // Assert: bookmarks are on, and the signatory and revision tables have their standard content
        Assert.True(theme.Navigation.Bookmarks.Enabled);
        Assert.Equal(["authors", "reviewers", "approvers"], theme.Signatories.Groups.Select(group => group.Id));
        Assert.Equal(["version", "date", "description", "author"], theme.Revisions.Columns.Select(column => column.Field));

        // Assert: the five kinds of admonition are styled with a title that is readable on the fill of the box
        Assert.Equal(["caution", "important", "note", "tip", "warning"], theme.Admonitions.Keys.OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(theme.Admonitions.Values, style => Assert.True(Rgb.ContrastRatio(style.TitleColor, style.Fill) >= 4.5));
    }

    /// <summary>
    ///     Proves that the built-in theme written as a theme file describes exactly the look of the theme that is made
    ///     in code, so that either gives the same output.
    /// </summary>
    [Fact]
    public void BuiltInTheme_ThemeFile_BoundAsTheme_EqualsCodeBuiltTheme()
    {
        // Arrange: the theme file bound on its own, as the bottom layer of every theme is
        var diagnostics = new List<Diagnostic>();
        var expected = BuiltInTheme.Create(PageSize.Letter);

        // Act
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn()]), diagnostics);

        // Assert: no problem, and every part of the look is equal
        Assert.Empty(diagnostics);
        Assert.Equal(expected.Body, theme.Body);
        Assert.Equal(expected.Headings, theme.Headings);
        Assert.Equal(expected.Code, theme.Code);
        Assert.Equal(expected.InlineCode, theme.InlineCode);
        Assert.Equal(expected.Link, theme.Link);
        Assert.Equal(expected.Quote, theme.Quote);
        Assert.Equal(expected.List, theme.List);
        Assert.Equal(expected.Rule, theme.Rule);
        Assert.Equal(expected.Furniture.Text, theme.Furniture.Text);
        Assert.Equal(expected.Furniture.HeaderDistance, theme.Furniture.HeaderDistance);
        Assert.Equal(expected.Furniture.FooterDistance, theme.Furniture.FooterDistance);
        Assert.Equal(expected.Page, theme.Page);
        Assert.Equal(expected.NumberHeadings, theme.NumberHeadings);
        Assert.Equal(expected.Typography, theme.Typography);
    }

    /// <summary>
    ///     Proves that the theme file of the built-in theme is a valid theme file that a theme can extend by the name
    ///     <c>default</c>.
    /// </summary>
    [Fact]
    public void BuiltInTheme_ThemeFile_Text_IsAValidThemeFileNamedDefault()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act: read the text the way any theme text is read
        var tree = ThemeLayers.FromText(BuiltInThemeYaml.Text, "built-in", diagnostics);

        // Assert: no problem, the name is the one that a theme writes to extend it, and the tree has the styles
        Assert.Empty(diagnostics);
        Assert.Equal("default", BuiltInThemeYaml.Name);
        Assert.NotNull(tree);
        Assert.NotNull(tree.Find("styles"));
        Assert.NotNull(tree.Find("page-templates"));
    }

    /// <summary>
    ///     Proves that the page templates of the theme file put the running title and the page number on body pages and
    ///     leave them off the cover and the table of contents, and that parts use those templates by default.
    /// </summary>
    [Fact]
    public void BuiltInTheme_ThemeFile_PageTemplates_PutFurnitureOnBodyPagesOnly()
    {
        // Arrange / Act
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn()]), []);
        var templates = theme.Templates;

        // Assert: the default and body templates have the title as header and "Page N of M" as footer
        Assert.Equal(["{title}"], templates["default"].Header?.Odd?.Left?.Lines);
        Assert.Equal(["Page {page} of {pages}"], templates["default"].Footer?.Odd?.Center?.Lines);
        Assert.NotNull(templates["body"].Header);
        Assert.NotNull(templates["body"].Footer);

        // Assert: the cover and the table of contents have neither header nor footer
        Assert.Null(templates["cover"].Header);
        Assert.Null(templates["cover"].Footer);
        Assert.Null(templates["toc"].Header);
        Assert.Null(templates["toc"].Footer);

        // Assert: the templates that parts use when they name none, and the page of the default template
        Assert.Equal(("body", "cover", "toc"), (theme.Defaults.ContentTemplate, theme.Defaults.CoverTemplate, theme.Defaults.TocTemplate));
        Assert.Equal((612.0, 792.0), (templates["default"].Geometry.Width, templates["default"].Geometry.Height));
    }
}
