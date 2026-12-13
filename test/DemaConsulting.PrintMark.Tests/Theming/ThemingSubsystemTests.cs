using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests for Theming: the typed theme values and the built-in theme working together, as layout
///     and rendering consume them.
/// </summary>
public class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that the built-in theme for each supported page size is complete: a positive content area and a
    ///     style for every kind of block that a document can contain.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_EachPageSize_ProvidesCompleteTheme()
    {
        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            // Act: create the default theme
            var theme = BuiltInTheme.Create(size);

            // Assert: a usable page, a style for every heading level, and every other block style are present
            Assert.True(theme.Page.ContentWidth > 0);
            Assert.True(theme.Page.ContentHeight > 0);
            Assert.All(Enumerable.Range(1, 6), level => Assert.True(theme.GetHeading(level).Text.Size > 0));
            Assert.True(theme.Body.Text.Size > 0);
            Assert.True(theme.Code.Text.Size > 0);
            Assert.True(theme.InlineCode.SizeScale > 0);
            Assert.True(theme.Quote.Indent > 0);
            Assert.True(theme.List.Indent > 0);
            Assert.True(theme.Rule.Thickness > 0);
            Assert.NotNull(theme.Furniture.Footer);
        }
    }

    /// <summary>
    ///     Proves that every style of the built-in theme names a family that the library bundles, so the default
    ///     appearance never depends on installed fonts.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_AllStyles_NameBundledFamilies()
    {
        // Arrange: the families the library bundles
        string[] bundled = ["Liberation Sans", "Liberation Serif", "Liberation Mono"];

        foreach (var size in new[] { PageSize.Letter, PageSize.A4 })
        {
            // Act: collect every family named by the theme
            var theme = BuiltInTheme.Create(size);
            var families = theme.Headings.Select(h => h.Text.Family)
                .Append(theme.Body.Text.Family)
                .Append(theme.Code.Text.Family)
                .Append(theme.InlineCode.Family)
                .Append(theme.Furniture.Text.Family);

            // Assert: all are bundled
            Assert.All(families, family => Assert.Contains(family, bundled));
        }
    }

    /// <summary>
    ///     Proves that the paper size changes only the page, so a document laid out for either size uses the same type
    ///     and spacing.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_PageSizes_DifferOnlyInPage()
    {
        // Act
        var letter = BuiltInTheme.Create(PageSize.Letter);
        var a4 = BuiltInTheme.Create(PageSize.A4);

        // Assert: Letter is wider and shorter than A4; every style is the same
        Assert.True(letter.Page.Width > a4.Page.Width);
        Assert.True(letter.Page.Height < a4.Page.Height);
        Assert.Equal(letter.Body, a4.Body);
        Assert.Equal(letter.Code, a4.Code);
        Assert.Equal(letter.Quote, a4.Quote);
        Assert.Equal(letter.Rule, a4.Rule);
        Assert.Equal(letter.Headings, a4.Headings);
    }

    /// <summary>
    ///     Proves that an option such as justification or heading numbers can be applied to the built-in theme
    ///     as a variant without altering the default for later compilations.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_VariantWithOptions_DoesNotAffectDefault()
    {
        // Arrange: apply options to one theme
        var optioned = BuiltInTheme.Create(PageSize.Letter);
        var variant = optioned with
        {
            Body = optioned.Body with { Alignment = TextAlignment.Justify },
            NumberHeadings = true
        };

        // Act: create the default again
        var fresh = BuiltInTheme.Create(PageSize.Letter);

        // Assert: the variant has the options and the default does not
        Assert.Equal(TextAlignment.Justify, variant.Body.Alignment);
        Assert.True(variant.NumberHeadings);
        Assert.Equal(TextAlignment.Left, fresh.Body.Alignment);
        Assert.False(fresh.NumberHeadings);
        Assert.Equal(TextAlignment.Left, optioned.Body.Alignment);
    }
}
