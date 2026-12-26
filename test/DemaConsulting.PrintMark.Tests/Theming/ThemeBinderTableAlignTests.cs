using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the keys <c>header-align</c> and <c>align</c> of the style <c>table</c> as <see cref="ThemeBinder"/>
///     reads them: each of the three words, a theme that sets neither (the alignment stays unset, so that the output of an
///     existing theme cannot change), a wrong word (PM0012, the value keeps its previous state), the page template that
///     scopes the style, and the alignment of a column of the revision table and of the signer table, which is unset
///     unless the theme gives one.
/// </summary>
public class ThemeBinderTableAlignTests
{
    private static Theme Bind(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    /// <summary>
    ///     Proves that a theme that sets neither key, and a theme that sets other table keys, leaves both unset.
    /// </summary>
    /// <param name="yaml">The theme text.</param>
    [Theory]
    [InlineData("name: Plain\n")]
    [InlineData("styles:\n  table: {header-fill: \"#0066C6\", header-color: \"#FFFFFF\", header-bold: true}\n")]
    public void ThemeBinder_TableAlign_NeitherKey_LeavesBothUnset(string yaml)
    {
        // Arrange / Act
        var theme = Bind(yaml);

        // Assert
        Assert.Null(theme.EffectiveTable.HeaderAlign);
        Assert.Null(theme.EffectiveTable.Align);
    }

    /// <summary>
    ///     Proves that each of the three words binds for each of the two keys, independently of the other.
    /// </summary>
    /// <param name="word">The word of the theme.</param>
    [Theory]
    [InlineData("left")]
    [InlineData("center")]
    [InlineData("right")]
    public void ThemeBinder_TableAlign_EachWord_Binds(string word)
    {
        // Arrange / Act
        var header = Bind($"styles:\n  table: {{header-align: {word}}}\n");
        var data = Bind($"styles:\n  table: {{align: {word}}}\n");
        var expected = Enum.Parse<TextAlignment>(word, true);

        // Assert
        Assert.Equal(expected, header.EffectiveTable.HeaderAlign);
        Assert.Null(header.EffectiveTable.Align);
        Assert.Equal(expected, data.EffectiveTable.Align);
        Assert.Null(data.EffectiveTable.HeaderAlign);
    }

    /// <summary>
    ///     Proves that the two keys bind together with other keys of the style and that a style of a later layer that says
    ///     nothing about them keeps them (a table style is read key by key).
    /// </summary>
    [Fact]
    public void ThemeBinder_TableAlign_BothKeys_BindTogetherWithOtherKeys()
    {
        // Arrange / Act
        var theme = Bind("styles:\n  table: {header-align: center, align: right, header-bold: true, border-width: 2}\n");

        // Assert
        Assert.Equal(TextAlignment.Center, theme.EffectiveTable.HeaderAlign);
        Assert.Equal(TextAlignment.Right, theme.EffectiveTable.Align);
        Assert.True(theme.EffectiveTable.HeaderBold);
        Assert.Equal(2, theme.EffectiveTable.BorderWidth);
    }

    /// <summary>
    ///     Proves that a word that is not left, center, or right (including <c>justify</c>, a word with other case, and a
    ///     list) is the project file problem PM0012 that names the key, and that the key keeps its previous state.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The wrong value in YAML.</param>
    [Theory]
    [InlineData("header-align", "justify")]
    [InlineData("header-align", "Center")]
    [InlineData("header-align", "middle")]
    [InlineData("align", "justify")]
    [InlineData("align", "diagonal")]
    [InlineData("align", "[left]")]
    public void ThemeBinder_TableAlign_WrongWord_IsPM0012AndKeepsTheKeyUnset(string key, string value)
    {
        // Arrange / Act
        var theme = TableTestSupport.BindTheme($"styles:\n  table: {{{key}: {value}}}\n", out var diagnostics);

        // Assert
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains($"'{key}'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Null(theme.EffectiveTable.HeaderAlign);
        Assert.Null(theme.EffectiveTable.Align);
    }

    /// <summary>
    ///     Proves that the style <c>table</c> of a page template takes the two keys like the theme: the scoped theme has them,
    ///     and the theme itself does not.
    /// </summary>
    [Fact]
    public void ThemeBinder_TableAlign_PageTemplateStyles_AreScopedToTheTemplate()
    {
        // Arrange / Act
        var theme = Bind("page-templates:\n  wide:\n    styles:\n      table: {header-align: center, align: right}\n");

        // Assert
        var scoped = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.Equal(TextAlignment.Center, scoped.EffectiveTable.HeaderAlign);
        Assert.Equal(TextAlignment.Right, scoped.EffectiveTable.Align);
        Assert.Null(theme.EffectiveTable.HeaderAlign);
        Assert.Null(theme.EffectiveTable.Align);
    }

    /// <summary>
    ///     Proves that the two keys take part in the equality of table styles and of themes.
    /// </summary>
    [Fact]
    public void ThemeBinder_TableAlign_Equality_ComparesTheKeys()
    {
        // Arrange / Act
        var plain = Bind("styles:\n  table: {header-bold: true}\n");
        var aligned = Bind("styles:\n  table: {header-bold: true, align: center}\n");
        var same = Bind("styles:\n  table: {header-bold: true, align: center}\n");

        // Assert: the table styles differ by the key, and a theme that holds the other table style is another theme
        Assert.NotEqual(plain.EffectiveTable, aligned.EffectiveTable);
        Assert.Equal(aligned.EffectiveTable, same.EffectiveTable);
        Assert.Equal(aligned.EffectiveTable.GetHashCode(), same.EffectiveTable.GetHashCode());
        Assert.NotEqual(aligned, aligned with { Table = plain.Table });
        Assert.Equal(aligned, aligned with { Table = same.Table });
    }

    /// <summary>
    ///     Proves that the <c>align</c> of a column of the revision table and of the signer table is unset when the theme
    ///     gives none, so that <c>align</c> of the table style can apply to it, and is the word when the theme gives one.
    /// </summary>
    [Fact]
    public void ThemeBinder_TableAlign_GeneratedColumns_AreUnsetUnlessTheThemeGivesOne()
    {
        // Arrange / Act
        var theme = Bind(
            "revisions:\n  columns: [{field: rev, width: 10, align: right}, {field: what, width: 90}]\n"
            + "signatories:\n  columns: [{field: name, width: 30}, {field: role, width: 30, align: center}]\n");
        var defaults = Bind("name: Plain\n");

        // Assert
        Assert.Equal([TextAlignment.Right, null], theme.Revisions.Columns.Select(column => column.Align));
        Assert.Equal([null, TextAlignment.Center], theme.Signatories.Columns.Select(column => column.Align));
        Assert.All(defaults.Revisions.Columns, column => Assert.Null(column.Align));
        Assert.All(defaults.Signatories.Columns, column => Assert.Null(column.Align));
    }

    /// <summary>
    ///     Proves that a wrong word in the <c>align</c> of a generated column is still PM0012 and leaves the column unset.
    /// </summary>
    [Fact]
    public void ThemeBinder_TableAlign_GeneratedColumnWrongWord_IsPM0012AndUnset()
    {
        // Arrange / Act
        var theme = TableTestSupport.BindTheme("revisions:\n  columns: [{field: rev, width: 10, align: justify}]\n", out var diagnostics);

        // Assert
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostic.Code);
        Assert.Null(Assert.Single(theme.Revisions.Columns).Align);
    }
}
