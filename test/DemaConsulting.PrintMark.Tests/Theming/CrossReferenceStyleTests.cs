using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the style of numbered cross-references: the defaults of <see cref="CrossReferenceStyle"/>, the
///     <c>cross-references</c> section that <see cref="ThemeBinder"/> reads (the prefixes of each kind, the separators, the
///     page template, the look), the reports of wrong values, and how the style reaches the text that the layout writes.
/// </summary>
public class CrossReferenceStyleTests
{
    /// <summary>
    ///     Proves the defaults: English words in the singular and plural, linked references, ranges on, the comma and the en
    ///     dash, the page template, and no color or underline of their own; and that a theme without the section has them.
    /// </summary>
    [Fact]
    public void CrossReferenceStyle_Defaults_AreTheDocumentedValues()
    {
        // Act
        var style = CrossReferenceStyle.Default;
        var bound = TableTestSupport.BindTheme("styles: {}\n", out var diagnostics).Markdown.CrossReferences;

        // Assert
        Assert.Equal(new ReferencePrefix("Figure", "Figures"), style.Figure);
        Assert.Equal(new ReferencePrefix("Table", "Tables"), style.Table);
        Assert.Equal(new ReferencePrefix("Section", "Sections"), style.Section);
        Assert.Equal(new ReferencePrefix("Equation", "Equations"), style.Equation);
        Assert.Equal(new ReferencePrefix("Listing", "Listings"), style.Listing);
        Assert.Equal(new ReferencePrefix("Appendix", "Appendices"), style.Appendix);
        Assert.True(style.Link);
        Assert.True(style.Ranges);
        Assert.Equal(", ", style.Delimiter);
        Assert.Equal("\u2013", style.RangeDelimiter);
        Assert.Equal("{reference} on page {page}", style.Page);
        Assert.Null(style.Color);
        Assert.Null(style.Underline);
        Assert.Equal(style, bound);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the style chooses the prefix of each kind, and the appendix prefix only when asked for.
    /// </summary>
    [Fact]
    public void CrossReferenceStyle_PrefixOf_ChoosesByKind()
    {
        // Arrange
        var style = CrossReferenceStyle.Default;

        // Assert
        Assert.Equal("Figure", style.PrefixOf(LabelKind.Figure).Singular);
        Assert.Equal("Tables", style.PrefixOf(LabelKind.Table).Plural);
        Assert.Equal("Section", style.PrefixOf(LabelKind.Section).Singular);
        Assert.Equal("Appendix", style.PrefixOf(LabelKind.Section, appendix: true).Singular);
        Assert.Equal("Equation", style.PrefixOf(LabelKind.Equation, appendix: true).Singular);
        Assert.Equal("Listings", style.PrefixOf(LabelKind.Listing).Plural);
    }

    /// <summary>
    ///     Proves that every key of the section binds, with no report, and that the theme with the keys differs from the
    ///     default theme (the value is part of the theme).
    /// </summary>
    [Fact]
    public void ThemeBinder_CrossReferences_EveryKey_IsBound()
    {
        // Act
        var theme = TableTestSupport.BindTheme(
            "palette: {accent: \"#2F6B3A\"}\n"
            + "cross-references:\n"
            + "  prefixes:\n"
            + "    fig: {singular: Illustration, plural: Illustrations}\n"
            + "    tbl: {singular: Chart, plural: Charts}\n"
            + "    sec: {singular: Chapter, plural: Chapters}\n"
            + "    eq: {singular: Formula, plural: Formulas}\n"
            + "    lst: {singular: Listing, plural: Listings}\n"
            + "    app: {singular: Annex, plural: Annexes}\n"
            + "  link: false\n  ranges: false\n  delimiter: \"; \"\n  range-delimiter: \"-\"\n"
            + "  page: \"{reference}, sheet {page}\"\n  color: $accent\n  underline: true\n",
            out var diagnostics);
        var style = theme.Markdown.CrossReferences;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new ReferencePrefix("Illustration", "Illustrations"), style.Figure);
        Assert.Equal(new ReferencePrefix("Chart", "Charts"), style.Table);
        Assert.Equal(new ReferencePrefix("Chapter", "Chapters"), style.Section);
        Assert.Equal(new ReferencePrefix("Formula", "Formulas"), style.Equation);
        Assert.Equal(new ReferencePrefix("Listing", "Listings"), style.Listing);
        Assert.Equal(new ReferencePrefix("Annex", "Annexes"), style.Appendix);
        Assert.False(style.Link);
        Assert.False(style.Ranges);
        Assert.Equal("; ", style.Delimiter);
        Assert.Equal("-", style.RangeDelimiter);
        Assert.Equal("{reference}, sheet {page}", style.Page);
        Assert.Equal(Rgb.FromHex("#2F6B3A"), style.Color);
        Assert.True(style.Underline);
        Assert.NotEqual(LayoutTestSupport.DefaultTheme(), theme);
    }

    /// <summary>
    ///     Proves that a key that is left out keeps the default, and that a prefix with only the singular word uses it for the
    ///     plural too.
    /// </summary>
    [Fact]
    public void ThemeBinder_CrossReferences_PartialSection_KeepsDefaultsAndSingularStandsForPlural()
    {
        // Act
        var style = TableTestSupport.BindTheme("cross-references:\n  prefixes:\n    sec: {singular: Chapter}\n    fig: {plural: Pictures}\n  delimiter: \" and \"\n", out var diagnostics).Markdown.CrossReferences;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new ReferencePrefix("Chapter", "Chapter"), style.Section);
        Assert.Equal(new ReferencePrefix("Figure", "Pictures"), style.Figure);
        Assert.Equal(CrossReferenceStyle.Default.Table, style.Table);
        Assert.Equal(" and ", style.Delimiter);
        Assert.True(style.Link);
        Assert.Equal(CrossReferenceStyle.Default.Page, style.Page);
    }

    /// <summary>
    ///     Proves the reports of wrong values: a page template without the reference, a value of the wrong type, an unknown
    ///     key, and a section that is not a map; each leaves the default and names the place.
    /// </summary>
    [Fact]
    public void ThemeBinder_CrossReferences_WrongValues_AreReportedAndKeepTheDefaults()
    {
        // Act
        var noReference = TableTestSupport.BindTheme("cross-references: {page: \"on page {page}\"}\n", out var first).Markdown.CrossReferences;
        _ = TableTestSupport.BindTheme("cross-references: {link: maybe}\n", out var second);
        _ = TableTestSupport.BindTheme("cross-references: {zz-unknown: 1, prefixes: {zz-kind: 1}}\n", out var third);
        var notMap = TableTestSupport.BindTheme("cross-references: [a]\n", out var fourth).Markdown.CrossReferences;
        _ = TableTestSupport.BindTheme("cross-references: {prefixes: {fig: {zz-word: 1}}}\n", out var fifth);

        // Assert
        Assert.Equal(CrossReferenceStyle.Default.Page, noReference.Page);
        Assert.Contains(first, d => d.Message.Contains("{reference}", StringComparison.Ordinal));
        Assert.Contains(second, d => d.Message.Contains("'link'", StringComparison.Ordinal));
        Assert.Contains(third, d => d.Message.Contains("zz-unknown", StringComparison.Ordinal));
        Assert.Contains(third, d => d.Message.Contains("zz-kind", StringComparison.Ordinal));
        Assert.Equal(CrossReferenceStyle.Default, notMap);
        Assert.NotEmpty(fourth);
        Assert.Contains(fifth, d => d.Message.Contains("zz-word", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that two styles that differ in any one value are different, and that equal styles are equal and hash the
    ///     same, so that a theme with another style is another theme.
    /// </summary>
    [Fact]
    public void CrossReferenceStyle_Equality_DiffersInEveryValueAndHashesTheSame()
    {
        // Arrange
        var style = CrossReferenceStyle.Default;
        var variants = new[]
        {
            style with { Figure = new ReferencePrefix("Fig.", "Figs.") },
            style with { Table = new ReferencePrefix("Tab.", "Tabs.") },
            style with { Section = new ReferencePrefix("Sec.", "Secs.") },
            style with { Equation = new ReferencePrefix("Eq.", "Eqs.") },
            style with { Listing = new ReferencePrefix("List.", "Lists.") },
            style with { Appendix = new ReferencePrefix("App.", "Apps.") },
            style with { Link = false },
            style with { Ranges = false },
            style with { Delimiter = "; " },
            style with { RangeDelimiter = "-" },
            style with { Page = "{reference} p. {page}" },
            style with { Color = Rgb.FromHex("#112233") },
            style with { Underline = true }
        };

        // Assert
        Assert.All(variants, variant => Assert.NotEqual(style, variant));
        Assert.Equal(style, style with { });
        Assert.Equal(style.GetHashCode(), (style with { }).GetHashCode());
        Assert.NotEqual(MarkdownStyle.Default, MarkdownStyle.Default with { CrossReferences = variants[0] });
        Assert.Equal(CrossReferenceStyle.Default, MarkdownStyle.Default.CrossReferences);
    }

    /// <summary>
    ///     Proves that the style of the theme reaches the text that the layout writes: the words, the page template, the
    ///     delimiter, and that a reference with the color of the theme is drawn in it.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_FollowTheStyleOfTheTheme()
    {
        // Arrange
        var theme = TableTestSupport.BindTheme(
            "heading-numbers: {enabled: true}\n"
            + "cross-references: {prefixes: {tbl: {singular: Chart, plural: Charts}}, delimiter: \" / \", color: \"#AA0000\"}\n",
            out _);
        var layouter = new BlockLayouter(theme, FontLibrary.Default);
        var markdown = "Table: A {#tbl:a}\n\n| a |\n|---|\n| 1 |\n\nTable: B {#tbl:b}\n\n| a |\n|---|\n| 1 |\n\nSee [@tbl:a; @tbl:b] and @fig:none.\n";

        // Act
        var rows = layouter.Continue(TableTestSupport.Parse(markdown).Document, 400);
        var line = rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line).Single(candidate => candidate.Text.StartsWith("See", StringComparison.Ordinal));

        // Assert
        Assert.Equal("See Charts 1 / 2 and Figure ??.", line.Text);
        Assert.Equal(Rgb.FromHex("#AA0000"), line.Segments.Single(segment => segment.Text == "1").Style.Color);
    }
}
