using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for the <c>fallback-fonts</c> key of the <c>typography</c> section of a theme: the default, the forms it
///     accepts (a list, a single name, <c>none</c>), how it is checked against the <c>fonts</c> section, how layers of a
///     theme replace it, and how themes that differ in it compare.
/// </summary>
public class ThemeBinderFallbackFontsTests
{
    /// <summary>
    ///     The <c>fonts</c> section that the tests use: two families with a regular face each.
    /// </summary>
    private const string Fonts = "fonts:\n  Cjk: {regular: cjk.ttf}\n  Other: {regular: other.ttf}\n";

    /// <summary>
    ///     Binds a theme from YAML text.
    /// </summary>
    /// <param name="yaml">The YAML of the theme without the version line.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The theme.</returns>
    private static Theme Bind(string yaml, out List<Diagnostic> diagnostics) => TableTestSupport.BindTheme(yaml, out diagnostics);

    /// <summary>
    ///     Binds layers of themes, lowest first, the way a project with several themes does.
    /// </summary>
    /// <param name="layers">The YAML of each layer without the version line.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The theme.</returns>
    private static Theme BindLayers(string[] layers, out List<Diagnostic> diagnostics)
    {
        diagnostics = [];
        var trees = new List<YamlMap?> { ThemeLayers.BuiltIn() };
        foreach (var layer in layers)
        {
            trees.Add(ThemeLayers.FromText("printmark-theme: 1\n" + layer, "layer.yaml", diagnostics));
        }

        return ThemeBinder.Bind(ThemeLayers.Layer(trees), diagnostics);
    }

    /// <summary>
    ///     Proves that a theme without the key has no fallback fonts, with or without a typography section and fonts.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_Default_IsEmpty()
    {
        // Act
        var builtIn = BuiltInTheme.Create(PageSize.Letter);
        var plain = Bind(string.Empty, out var plainDiagnostics);
        var withFonts = Bind(Fonts + "typography: {kerning: false}\n", out var fontsDiagnostics);

        // Assert
        Assert.Empty(plainDiagnostics.Concat(fontsDiagnostics));
        Assert.Empty(Typography.Default.FallbackFonts);
        Assert.Empty(builtIn.Typography.FallbackFonts);
        Assert.Empty(plain.Typography.FallbackFonts);
        Assert.Empty(withFonts.Typography.FallbackFonts);
    }

    /// <summary>
    ///     Proves that a list keeps its order, that a single name is a list of one, that the case of a name does not matter
    ///     (the name of the font is the one the theme gave it), and that the key is known (no unknown-key warning).
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_ListAndSingleName_BindInOrder()
    {
        // Act
        var list = Bind(Fonts + "typography: {fallback-fonts: [Other, Cjk]}\n", out var listDiagnostics);
        var single = Bind(Fonts + "typography: {fallback-fonts: Cjk}\n", out var singleDiagnostics);
        var cased = Bind(Fonts + "typography: {fallback-fonts: [cjk, OTHER]}\n", out var casedDiagnostics);

        // Assert
        Assert.Empty(listDiagnostics.Concat(singleDiagnostics).Concat(casedDiagnostics));
        Assert.Equal(["Other", "Cjk"], list.Typography.FallbackFonts);
        Assert.Equal(["Cjk"], single.Typography.FallbackFonts);
        Assert.Equal(["Cjk", "Other"], cased.Typography.FallbackFonts);
    }

    /// <summary>
    ///     Proves that a name that the theme does not define under <c>fonts</c> is an error that names the key and the name
    ///     and is left out, that the defined names stay, and that a theme with no fonts at all reports every name.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_UnknownName_IsReportedAndDropped()
    {
        // Act
        var theme = Bind(Fonts + "typography: {fallback-fonts: [Cjk, Missing, Other]}\n", out var diagnostics);
        var noFonts = Bind("typography: {fallback-fonts: [Cjk]}\n", out var noFontsDiagnostics);

        // Assert
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("'fallback-fonts'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'Missing'", error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.Line);
        Assert.Equal(["Cjk", "Other"], theme.Typography.FallbackFonts);
        Assert.Single(noFontsDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'Cjk'", StringComparison.Ordinal));
        Assert.Empty(noFonts.Typography.FallbackFonts);
    }

    /// <summary>
    ///     Proves that a repeated name (also one that differs in case only) is left out without a report, keeping the first
    ///     place.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_DuplicateName_IsDropped()
    {
        // Act
        var theme = Bind(Fonts + "typography: {fallback-fonts: [Cjk, Other, cjk, Cjk]}\n", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["Cjk", "Other"], theme.Typography.FallbackFonts);
    }

    /// <summary>
    ///     Proves that <c>none</c> and an empty list give no fallback fonts, and that a layer that says <c>none</c> clears
    ///     the list of a lower layer while a layer that does not mention the key keeps it.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_NoneAndEmptyList_ClearTheList()
    {
        // Act
        var none = Bind(Fonts + "typography: {fallback-fonts: none}\n", out var noneDiagnostics);
        var empty = Bind(Fonts + "typography: {fallback-fonts: []}\n", out var emptyDiagnostics);
        var cleared = BindLayers([Fonts + "typography: {fallback-fonts: [Cjk]}\n", "typography: {fallback-fonts: none}\n"], out var clearedDiagnostics);
        var kept = BindLayers([Fonts + "typography: {fallback-fonts: [Cjk]}\n", "typography: {kerning: false}\n"], out var keptDiagnostics);

        // Assert
        Assert.Empty(noneDiagnostics.Concat(emptyDiagnostics).Concat(clearedDiagnostics).Concat(keptDiagnostics));
        Assert.Empty(none.Typography.FallbackFonts);
        Assert.Empty(empty.Typography.FallbackFonts);
        Assert.Empty(cleared.Typography.FallbackFonts);
        Assert.Equal(["Cjk"], kept.Typography.FallbackFonts);
        Assert.False(kept.Typography.Kerning);
    }

    /// <summary>
    ///     Proves that layers of a theme combine: a child layer names the list while a parent layer defines the font, and a
    ///     list of a higher layer replaces (does not extend) the list of a lower one.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_Layers_ChildNamesTheFontOfTheParentAndListsReplace()
    {
        // Act
        var child = BindLayers([Fonts, "typography: {fallback-fonts: [Cjk]}\n"], out var childDiagnostics);
        var replaced = BindLayers([Fonts + "typography: {fallback-fonts: [Cjk, Other]}\n", "typography: {fallback-fonts: [Other]}\n"], out var replacedDiagnostics);

        // Assert
        Assert.Empty(childDiagnostics.Concat(replacedDiagnostics));
        Assert.Equal(["Cjk"], child.Typography.FallbackFonts);
        Assert.Equal(["Other"], replaced.Typography.FallbackFonts);
    }

    /// <summary>
    ///     Proves that a value that is not a name or a list of names (a map, a nested list, a number is a name, an empty
    ///     name) is reported as an error, and that the inherited value stays.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_WrongShape_IsReportedAndKeepsTheInheritedValue()
    {
        // Act
        var map = Bind(Fonts + "typography: {fallback-fonts: {a: b}}\n", out var mapDiagnostics);
        var nested = Bind(Fonts + "typography: {fallback-fonts: [[Cjk]]}\n", out var nestedDiagnostics);
        var blank = Bind(Fonts + "typography: {fallback-fonts: ['']}\n", out var blankDiagnostics);

        // Assert
        Assert.All(new[] { mapDiagnostics, nestedDiagnostics, blankDiagnostics }, list =>
            Assert.Single(list, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'fallback-fonts'", StringComparison.Ordinal)));
        Assert.Empty(map.Typography.FallbackFonts);
        Assert.Empty(nested.Typography.FallbackFonts);
        Assert.Empty(blank.Typography.FallbackFonts);
    }

    /// <summary>
    ///     Proves that the list is copied (changing the list that was supplied does not change the typography) and that no
    ///     list gives an empty one.
    /// </summary>
    [Fact]
    public void ThemeBinder_FallbackFonts_Typography_IsASnapshot()
    {
        // Arrange
        var supplied = new List<string> { "Cjk" };

        // Act
        var typography = Typography.Default with { FallbackFonts = supplied };
        supplied.Add("Other");

        // Assert
        Assert.Equal(["Cjk"], typography.FallbackFonts);
        Assert.Empty(new Typography(true, false, 2, 2, FallbackFonts: null).FallbackFonts);
    }
}
