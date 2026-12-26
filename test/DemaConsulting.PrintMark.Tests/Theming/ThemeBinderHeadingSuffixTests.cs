using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the key <c>suffix</c> of <c>heading-numbers</c> as <see cref="ThemeBinder"/> reads it: a list of text
///     with one entry for each level (also a shorter list, an empty list, and unquoted text), a theme that does not set it
///     (no suffix, so that the output of an existing theme cannot change), the shapes that are the project file problem
///     PM0012 (text instead of a list, a map, a nested list, an entry that is not text, more than six entries) with the key
///     ignored, a later layer that replaces the whole list, and the equality of two themes read from the same text.
/// </summary>
public class ThemeBinderHeadingSuffixTests
{
    private static Theme Bind(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    /// <summary>
    ///     Proves that a theme that does not set the key has no suffix for any level, with the numbering on or off.
    /// </summary>
    /// <param name="yaml">The theme text.</param>
    [Theory]
    [InlineData("name: Plain\n")]
    [InlineData("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\"}\n")]
    public void ThemeBinder_HeadingSuffix_NotSet_HasNoSuffix(string yaml)
    {
        // Arrange / Act
        var numbering = Bind(yaml).HeadingNumbers;

        // Assert
        Assert.Null(numbering.Suffix);
        Assert.All(Enumerable.Range(1, 6), level => Assert.Equal(string.Empty, numbering.SuffixFor(level)));
    }

    /// <summary>
    ///     Proves that the list of the issue binds: one entry for each level, with an empty text for the levels without one,
    ///     and that a level beyond the list has an empty text.
    /// </summary>
    [Fact]
    public void ThemeBinder_HeadingSuffix_ListOfThree_BindsEachLevel()
    {
        // Arrange / Act
        var numbering = Bind("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\".\", \"\", \"\"]}\n").HeadingNumbers;

        // Assert
        Assert.Equal([".", string.Empty, string.Empty], numbering.Suffix!.Values);
        Assert.Equal(".", numbering.SuffixFor(1));
        Assert.Equal(string.Empty, numbering.SuffixFor(2));
        Assert.Equal(string.Empty, numbering.SuffixFor(3));
        Assert.Equal(string.Empty, numbering.SuffixFor(4));
        Assert.True(numbering.Enabled);
        Assert.Equal(3, numbering.Depth);
    }

    /// <summary>
    ///     Proves that a shorter list gives no suffix for the levels it does not name, that a suffix may stand at a deeper
    ///     level, that an empty list is no suffix, that six entries are allowed, and that the unquoted forms of text bind.
    /// </summary>
    /// <param name="list">The list in YAML.</param>
    /// <param name="level">The level to read.</param>
    /// <param name="expected">The expected suffix.</param>
    [Theory]
    [InlineData("[\".\"]", 1, ".")]
    [InlineData("[\".\"]", 2, "")]
    [InlineData("[\".\"]", 3, "")]
    [InlineData("[\"\", \"\", \")\"]", 1, "")]
    [InlineData("[\"\", \"\", \")\"]", 3, ")")]
    [InlineData("[\"\", \"\", \")\"]", 4, "")]
    [InlineData("[]", 1, "")]
    [InlineData("[., \"\", \"\"]", 1, ".")]
    [InlineData("[., \"\", \"\"]", 2, "")]
    [InlineData("[\".\", \".\", \".\", \".\", \".\", \".\"]", 6, ".")]
    [InlineData("[\" \u2014\"]", 1, " \u2014")]
    public void ThemeBinder_HeadingSuffix_ShorterListsAndOtherShapes_BindAsWritten(string list, int level, string expected)
    {
        // Arrange / Act
        var numbering = Bind($"heading-numbers: {{enabled: true, suffix: {list}}}\n").HeadingNumbers;

        // Assert
        Assert.Equal(expected, numbering.SuffixFor(level));
    }

    /// <summary>
    ///     Proves that a value that is not a list of text is the project file problem PM0012 that names the key, that the key
    ///     is then ignored (the numbering has no suffix), and that the other keys of the section still bind.
    /// </summary>
    /// <param name="value">The wrong value in YAML.</param>
    [Theory]
    [InlineData("\".\"")]
    [InlineData("{level-1: \".\"}")]
    [InlineData("[[\".\"]]")]
    [InlineData("[\".\", {a: b}]")]
    [InlineData("[\".\", \"\", \"\", \"\", \"\", \"\", \"\"]")]
    public void ThemeBinder_HeadingSuffix_WrongShape_IsPM0012AndIgnoresTheKey(string value)
    {
        // Arrange / Act
        var theme = TableTestSupport.BindTheme($"heading-numbers: {{enabled: true, depth: 2, suffix: {value}}}\n", out var diagnostics);

        // Assert
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("'suffix'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Null(theme.HeadingNumbers.Suffix);
        Assert.True(theme.HeadingNumbers.Enabled);
        Assert.Equal(2, theme.HeadingNumbers.Depth);
    }

    /// <summary>
    ///     Proves that the list of a later layer (a theme that extends another, or an override) replaces the whole list of
    ///     the earlier layer, and that a later layer that does not name the key keeps it.
    /// </summary>
    [Fact]
    public void ThemeBinder_HeadingSuffix_LaterLayer_ReplacesTheWholeListOrKeepsIt()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var first = ThemeLayers.FromText("printmark-theme: 1\nheading-numbers: {enabled: true, suffix: [\".\", \".\", \".\"]}\n", "a.yaml", diagnostics)!;
        var second = ThemeLayers.FromText("printmark-theme: 1\nheading-numbers: {suffix: [\")\"]}\n", "b.yaml", diagnostics)!;
        var third = ThemeLayers.FromText("printmark-theme: 1\nheading-numbers: {depth: 2}\n", "c.yaml", diagnostics)!;

        // Act
        var replaced = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), first, second]), diagnostics);
        var kept = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), first, third]), diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal([")"], replaced.HeadingNumbers.Suffix!.Values);
        Assert.Equal([".", ".", "."], kept.HeadingNumbers.Suffix!.Values);
        Assert.Equal(2, kept.HeadingNumbers.Depth);
    }

    /// <summary>
    ///     Proves that the numbering of two themes read from the same text is equal and that a different suffix makes a
    ///     different numbering.
    /// </summary>
    [Fact]
    public void ThemeBinder_HeadingSuffix_Equality_ComparesTheContent()
    {
        // Arrange / Act
        var one = Bind("heading-numbers: {enabled: true, suffix: [\".\", \"\"]}\n").HeadingNumbers;
        var same = Bind("heading-numbers: {enabled: true, suffix: [\".\", \"\"]}\n").HeadingNumbers;
        var other = Bind("heading-numbers: {enabled: true, suffix: [\".\", \")\"]}\n").HeadingNumbers;
        var none = Bind("heading-numbers: {enabled: true}\n").HeadingNumbers;

        // Assert
        Assert.Equal(one, same);
        Assert.Equal(one.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(one, other);
        Assert.NotEqual(one, none);
    }
}
