using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the styles of the titles of the generated parts (<c>revisions-title</c>, <c>signatories-title</c>,
///     <c>list-title</c>, <c>list-of-figures-title</c>, and <c>list-of-tables-title</c>) as <see cref="ThemeBinder"/> reads
///     them and <see cref="Theme"/> resolves them: each name binds, a style that a theme sets starts from the style it falls
///     back to, every fallback chain, an unknown key, a page template, and a theme that sets none of them.
/// </summary>
public class ThemeBinderTitleStyleTests
{
    private const string Headings = "styles:\n  h1: {size: 20, color: \"#0858A8\", align: left, space-before: 7}\n";

    private static Theme Bind(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    /// <summary>
    ///     Proves that each of the five names is a style that binds: the theme keeps it under its name, with the keys that were
    ///     set, and nothing is reported.
    /// </summary>
    /// <param name="name">The name of the style.</param>
    [Theory]
    [InlineData("revisions-title")]
    [InlineData("signatories-title")]
    [InlineData("list-title")]
    [InlineData("list-of-figures-title")]
    [InlineData("list-of-tables-title")]
    public void ThemeBinder_TitleStyles_EachName_Binds(string name)
    {
        // Arrange / Act
        var theme = Bind(Headings + $"  {name}: {{align: center, size: 13, bold: true, color: \"#112233\"}}\n");

        // Assert
        var style = theme.Styles[name];
        Assert.Equal(TextAlignment.Center, style.Alignment);
        Assert.Equal(13, style.Text.Size);
        Assert.Equal(FontWeight.Bold, style.Text.Weight);
        Assert.Equal(Rgb.FromHex("#112233"), style.Text.Color);
        Assert.Equal(style, theme.GetTitleStyle(name));
    }

    /// <summary>
    ///     Proves that <c>revisions-title</c> and <c>signatories-title</c> start from the final level-1 heading, whatever the
    ///     order of the keys: what the theme does not state is what <c>h1</c> says (including its room above).
    /// </summary>
    /// <param name="name">The name of the style.</param>
    [Theory]
    [InlineData("revisions-title")]
    [InlineData("signatories-title")]
    public void ThemeBinder_TitleStyles_RevisionsAndSignatories_StartFromH1(string name)
    {
        // Arrange / Act: the title is written before h1
        var theme = Bind($"styles:\n  {name}: {{align: center}}\n  h1: {{size: 20, color: \"#0858A8\", align: left, space-before: 7}}\n");

        // Assert
        var h1 = theme.GetHeading(1);
        var style = theme.Styles[name];
        Assert.Equal(TextAlignment.Center, style.Alignment);
        Assert.Equal(h1 with { Alignment = TextAlignment.Center }, style);
        Assert.Equal(20, style.Text.Size);
        Assert.Equal(7, style.SpaceBefore);
    }

    /// <summary>
    ///     Proves that <c>list-title</c> starts from the effective <c>toc-title</c> (the style that the lists are drawn with
    ///     today), and that a per-list title starts from the effective <c>list-title</c>.
    /// </summary>
    [Fact]
    public void ThemeBinder_TitleStyles_ListTitles_StartFromTheStyleTheyFallBackTo()
    {
        // Arrange / Act
        var theme = Bind(
            Headings
            + "  list-of-tables-title: {italic: true}\n  list-title: {size: 12}\n  toc-title: {align: center, bold: true, space-after: 3}\n");

        // Assert: list-title is toc-title with the size
        var toc = theme.TocTitleStyle;
        var list = theme.Styles["list-title"];
        Assert.Equal(toc with { Text = toc.Text with { Size = 12 } }, list);

        // Assert: the per-list title is the list-title with italic; the figures title is the list-title itself
        var tables = theme.Styles["list-of-tables-title"];
        Assert.Equal(list with { Text = list.Text with { Italic = true } }, tables);
        Assert.Equal(list, theme.GetTitleStyle("list-of-figures-title"));
        Assert.Equal(tables, theme.GetTitleStyle("list-of-tables-title"));
    }

    /// <summary>
    ///     Proves every fallback chain of a theme that sets none of the five names: nothing is stored for them, the title of
    ///     the revisions and of the signatories is the level-1 heading, and the titles of the lists are the style of the
    ///     contents title (the default one and a stated one).
    /// </summary>
    /// <param name="yaml">The styles of the theme.</param>
    [Theory]
    [InlineData("")]
    [InlineData("styles:\n  h1: {size: 20, color: \"#0858A8\", align: left}\n")]
    [InlineData("styles:\n  h1: {size: 20, color: \"#0858A8\", align: left}\n  toc-title: {size: 14, bold: true, align: center}\n")]
    public void ThemeBinder_TitleStyles_NoneSet_FallBackToH1AndTocTitle(string yaml)
    {
        // Arrange / Act
        var theme = Bind(yaml);

        // Assert: nothing is stored, so the output of an existing theme cannot change
        foreach (var name in ThemeKeys.TitleStyleNames)
        {
            Assert.False(theme.Styles.ContainsKey(name), name);
        }

        // Assert: the chains
        Assert.Equal(theme.GetHeading(1), theme.GetTitleStyle("revisions-title"));
        Assert.Equal(theme.GetHeading(1), theme.GetTitleStyle("signatories-title"));
        Assert.Equal(theme.TocTitleStyle, theme.GetTitleStyle("list-title"));
        Assert.Equal(theme.TocTitleStyle, theme.GetTitleStyle("list-of-figures-title"));
        Assert.Equal(theme.TocTitleStyle, theme.GetTitleStyle("list-of-tables-title"));
        Assert.Equal(theme.TocTitleStyle, theme.GetTitleStyle("toc-title"));
    }

    /// <summary>
    ///     Proves the chain of the per-list titles when some of the names are set: <c>list-title</c> wins over
    ///     <c>toc-title</c> for both lists, and a per-list title wins for its own list only.
    /// </summary>
    [Fact]
    public void ThemeBinder_TitleStyles_ListChain_PerListThenListTitleThenTocTitle()
    {
        // Arrange / Act
        var onlyToc = Bind("styles:\n  toc-title: {size: 31}\n");
        var withList = Bind("styles:\n  toc-title: {size: 31}\n  list-title: {size: 22}\n");
        var withTables = Bind("styles:\n  toc-title: {size: 31}\n  list-title: {size: 22}\n  list-of-tables-title: {size: 15}\n");

        // Assert
        Assert.Equal([31.0, 31.0], [onlyToc.GetTitleStyle("list-of-figures-title").Text.Size, onlyToc.GetTitleStyle("list-of-tables-title").Text.Size]);
        Assert.Equal([22.0, 22.0], [withList.GetTitleStyle("list-of-figures-title").Text.Size, withList.GetTitleStyle("list-of-tables-title").Text.Size]);
        Assert.Equal([22.0, 15.0], [withTables.GetTitleStyle("list-of-figures-title").Text.Size, withTables.GetTitleStyle("list-of-tables-title").Text.Size]);
        Assert.Equal(31, withTables.TocTitleStyle.Text.Size);
        Assert.Equal(withTables.GetHeading(1), withTables.GetTitleStyle("revisions-title"));
    }

    /// <summary>
    ///     Proves that a key that a block style does not take is the unknown-key warning (PM0013) in a title style too, and
    ///     that the keys of the style are still read.
    /// </summary>
    [Fact]
    public void ThemeBinder_TitleStyles_UnknownKey_IsReportedAsPM0013()
    {
        // Arrange / Act
        var theme = TableTestSupport.BindTheme(Headings + "  revisions-title: {align: center, bogus: 1}\n", out var diagnostics);

        // Assert
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.UnknownKey, diagnostic.Code);
        Assert.Contains("bogus", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(TextAlignment.Center, theme.Styles["revisions-title"].Alignment);
    }

    /// <summary>
    ///     Proves that a page template takes the styles in its own <c>styles</c> section the same way: its scoped theme has
    ///     the title style that the template states, and the theme itself does not.
    /// </summary>
    [Fact]
    public void ThemeBinder_TitleStyles_PageTemplateStyles_AreScopedToTheTemplate()
    {
        // Arrange / Act
        var theme = Bind(Headings + "page-templates:\n  wide:\n    styles:\n      revisions-title: {align: center}\n      list-title: {size: 9}\n");

        // Assert
        var scoped = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.Equal(TextAlignment.Center, scoped.GetTitleStyle("revisions-title").Alignment);
        Assert.Equal(9, scoped.GetTitleStyle("list-of-figures-title").Text.Size);
        Assert.False(theme.Styles.ContainsKey("revisions-title"));
        Assert.Equal(theme.GetHeading(1), theme.GetTitleStyle("revisions-title"));
    }

    /// <summary>
    ///     Proves that the styles take part in the equality of themes: a theme with a title style is not equal to the same
    ///     theme without it, and is equal to a copy that has the same styles.
    /// </summary>
    [Fact]
    public void ThemeBinder_TitleStyles_ThemeEquality_ComparesTheStyles()
    {
        // Arrange / Act
        var plain = Bind(Headings);
        var titled = Bind(Headings + "  revisions-title: {align: center}\n");
        var copy = titled with { Styles = new Dictionary<string, BlockStyle>(titled.Styles) };
        var without = titled with { Styles = plain.Styles };

        // Assert
        Assert.Equal(titled, copy);
        Assert.Equal(titled.GetHashCode(), copy.GetHashCode());
        Assert.NotEqual(titled, without);
    }
}
