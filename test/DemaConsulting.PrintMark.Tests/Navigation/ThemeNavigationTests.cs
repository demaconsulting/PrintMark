using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests of the <c>navigation</c> key of a theme: bookmark settings, defaults, and the diagnostics for bad values.
/// </summary>
public class ThemeNavigationTests
{
    private static Theme Bind(string yaml, List<Diagnostic> diagnostics)
    {
        var layer = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics);
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), layer]), diagnostics);
    }

    /// <summary>
    ///     Proves the defaults: bookmarks on, every level, the top level open, also for the built-in theme file.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_NoNavigationKey_UsesDefaults()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = ThemeBinder.Bind(ThemeLayers.BuiltIn(), diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new BookmarkStyle(true, 6, 1), theme.Navigation.Bookmarks);
    }

    /// <summary>
    ///     Proves that every bookmark key is read.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BookmarkKeys_AreRead()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  bookmarks:\n    enabled: false\n    depth: 3\n    open-depth: 0\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new BookmarkStyle(false, 3, 0), theme.Navigation.Bookmarks);
    }

    /// <summary>
    ///     Proves that an out-of-range value and an unknown key are reported and the defaults stay.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadBookmarkValues_AreReported()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  bookmarks:\n    depth: 9\n    tint: red\n  nonsense: {}\n", diagnostics);

        // Assert
        Assert.True(diagnostics.Count >= 3);
        Assert.Contains(diagnostics, d => d.Message.Contains("depth", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("tint", StringComparison.Ordinal));
        Assert.Equal(6, theme.Navigation.Bookmarks.Depth);
    }

    /// <summary>
    ///     Proves the defaults of the table of contents: depth 3, a dot leader, indent 14, gap 6, and styles that follow the
    ///     body (level 1 in bold, deeper levels regular, a title like a heading).
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_NoTocKeys_UsesDefaults()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = ThemeBinder.Bind(ThemeLayers.BuiltIn(), diagnostics);

        // Assert
        Assert.Equal(new TocStyle(3, ".", 14, 6, null), theme.Navigation.Toc);
        Assert.True(theme.GetTocEntryStyle(1).Text.Bold);
        Assert.False(theme.GetTocEntryStyle(2).Text.Bold);
        Assert.Equal(theme.Body.Text.Size, theme.GetTocEntryStyle(3).Text.Size);
        Assert.Equal(theme.GetHeading(1).Text.Size, theme.TocTitleStyle.Text.Size);
        Assert.False(theme.TocTitleStyle.StartsPage);
    }

    /// <summary>
    ///     Proves that every key of <c>navigation.toc</c> is read.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocKeys_AreRead()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  toc:\n    depth: 2\n    leader: \"_\"\n    indent: 20\n    page-gap: 10\n    title: Overview\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new TocStyle(2, "_", 20, 10, "Overview"), theme.Navigation.Toc);
    }

    /// <summary>
    ///     Proves that a leader of more than one character, a bad depth, and an unknown key are reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadTocValues_AreReported()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  toc:\n    leader: \"..\"\n    depth: 9\n    tint: red\n", diagnostics);

        // Assert
        Assert.True(diagnostics.Count >= 3);
        Assert.Contains(diagnostics, d => d.Message.Contains("leader", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("tint", StringComparison.Ordinal));
        Assert.Equal(TocStyle.Default, theme.Navigation.Toc);
    }

    /// <summary>
    ///     Proves that <c>toc-title</c> and <c>toc-1</c> to <c>toc-6</c> start from the body (not the small furniture text),
    ///     take overrides and palette colors, and make the themes differ.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocStyles_FollowBodyAndTakeOverrides()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(
            "palette: {accent: \"#102030\"}\nstyles:\n  toc-title: {size: 30, color: $accent, space-after: 20}\n  toc-1: {bold: false, size: 12, space-before: 9}\n  toc-3: {italic: true}\n",
            diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var title = theme.TocTitleStyle;
        Assert.Equal((30, new Rgb(0x10, 0x20, 0x30), 20), (title.Text.Size, title.Text.Color, title.SpaceAfter));
        Assert.True(title.Text.Bold);
        var one = theme.GetTocEntryStyle(1);
        Assert.Equal((12, false, 9), (one.Text.Size, one.Text.Bold, one.SpaceBefore));
        Assert.Equal(theme.Body.Text.Family, one.Text.Family);
        var three = theme.GetTocEntryStyle(3);
        Assert.Equal((theme.Body.Text.Size, true), (three.Text.Size, three.Text.Italic));
        Assert.NotEqual(ThemeBinder.Bind(ThemeLayers.BuiltIn(), []), theme);
    }

    /// <summary>
    ///     Proves that a connector with the style line is bound with the width and length of the hairline (0.5 points and the
    ///     entry size when the theme gives none), that the style glyph or none stays the glyph connector it always was, and that
    ///     a wrong member (a glyph with the style line, a width with the style glyph, a width out of range, an unknown style)
    ///     is reported with its file and line and leaves the connector that was in effect.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_ThemeNavigation_TocConnectorStyle_IsBoundAndChecked()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var plainLine = Bind("navigation:\n  toc:\n    connector: {style: line}\n", diagnostics);
        var full = Bind("palette: {rule: \"#102030\"}\nnavigation:\n  toc:\n    connector: {style: line, color: $rule, width: 0.75pt, length: 9pt, levels: [2]}\n", diagnostics);
        var glyph = Bind("navigation:\n  toc:\n    connector: {style: glyph, glyph: \"└\"}\n", diagnostics);
        var restated = Bind("navigation:\n  toc:\n    connector: {glyph: \"└\"}\n", diagnostics);

        // Assert: the bound connectors, and the glyph connector with and without the style key is the same value
        Assert.Empty(diagnostics);
        Assert.Equal(new TocConnector(string.Empty, null, TocConnector.DefaultLevels, TocConnectorStyle.Line, 0.5, null), plainLine.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector(string.Empty, new Rgb(0x10, 0x20, 0x30), [2], TocConnectorStyle.Line, 0.75, 9), full.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector("└", null, TocConnector.DefaultLevels), glyph.Navigation.Toc.Connector);
        Assert.Equal(restated.Navigation.Toc.Connector, glyph.Navigation.Toc.Connector);

        // Act: wrong members, one connector each (the line number of each is the line of its member)
        var wrong = new List<Diagnostic>();
        var withGlyph = Bind("navigation:\n  toc:\n    connector: {style: line, glyph: \"└\"}\n", wrong);
        var widthOnGlyph = Bind("navigation:\n  toc:\n    connector: {glyph: \"└\", width: 1pt}\n", wrong);
        var tooWide = Bind("navigation:\n  toc:\n    connector: {style: line, width: 9pt}\n", wrong);
        var unknown = Bind("navigation:\n  toc:\n    connector: {style: curve, glyph: \"└\"}\n", wrong);

        // Assert
        Assert.Equal([4, 4, 4, 4], wrong.Select(d => d.Line ?? 0));
        Assert.All(wrong, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, "test.yaml"), (d.Severity, d.Code, d.Source)));
        Assert.Contains("glyph", wrong[0].Message, StringComparison.Ordinal);
        Assert.Contains("only for", wrong[1].Message, StringComparison.Ordinal);
        Assert.Contains("width", wrong[2].Message, StringComparison.Ordinal);
        Assert.Contains("glyph or line", wrong[3].Message, StringComparison.Ordinal);
        Assert.All(new[] { withGlyph, widthOnGlyph, tooWide, unknown }, theme => Assert.Null(theme.Navigation.Toc.Connector));
    }

    /// <summary>
    ///     Proves that a leader written as a map is bound with its glyph and spacing (the glyph is a dot and the spacing is
    ///     none when the map leaves them out), that the scalar form keeps the spacing, that a leader and a number gap of 0 are
    ///     bound as written, and that a spacing in a relative unit or out of range is reported and leaves the leader.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_ThemeNavigation_TocLeaderMapAndNumberGap_AreBound()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var map = Bind("navigation:\n  toc:\n    leader: {glyph: \"-\", spacing: 2pt}\n    number-gap: 0\n", diagnostics);
        var glyphOnly = Bind("navigation:\n  toc:\n    leader: {glyph: \"_\"}\n", diagnostics);
        var spacingOnly = Bind("navigation:\n  toc:\n    leader: {spacing: 0}\n", diagnostics);
        var scalar = Bind("navigation:\n  toc:\n    leader: \"~\"\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(("-", 2d), (map.Navigation.Toc.Leader, map.Navigation.Toc.LeaderSpacing ?? -1));
        Assert.Equal(new LevelGaps([0]), map.Navigation.Toc.NumberGap);
        Assert.Equal(("_", (double?)null), (glyphOnly.Navigation.Toc.Leader, glyphOnly.Navigation.Toc.LeaderSpacing));
        Assert.Equal((".", 0d), (spacingOnly.Navigation.Toc.Leader, spacingOnly.Navigation.Toc.LeaderSpacing ?? -1));
        Assert.Equal(("~", (double?)null), (scalar.Navigation.Toc.Leader, scalar.Navigation.Toc.LeaderSpacing));

        // Act: a spacing in a relative unit and one out of range
        var wrong = new List<Diagnostic>();
        var relative = Bind("navigation:\n  toc:\n    leader: {glyph: \".\", spacing: 3em}\n", wrong);
        var large = Bind("navigation:\n  toc:\n    leader: {glyph: \".\", spacing: 80pt}\n", wrong);

        // Assert
        Assert.Equal([4, 4], wrong.Select(d => d.Line ?? 0));
        Assert.All(wrong, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem), (d.Severity, d.Code)));
        Assert.All(wrong, d => Assert.Contains("spacing", d.Message, StringComparison.Ordinal));
        Assert.Equal(TocStyle.Default, relative.Navigation.Toc);
        Assert.Equal(TocStyle.Default, large.Navigation.Toc);
    }
}
