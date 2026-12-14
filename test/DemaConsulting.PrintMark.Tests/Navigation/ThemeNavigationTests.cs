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
        var theme = Bind("navigation:\n  bookmarks:\n    depth: 9\n    colour: red\n  nonsense: {}\n", diagnostics);

        // Assert
        Assert.True(diagnostics.Count >= 3);
        Assert.Contains(diagnostics, d => d.Message.Contains("depth", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("colour", StringComparison.Ordinal));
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
        var theme = Bind("navigation:\n  toc:\n    depth: 2\n    leader: \"_\"\n    indent: 20\n    page-gap: 10\n    title: Inhalt\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new TocStyle(2, "_", 20, 10, "Inhalt"), theme.Navigation.Toc);
    }

    /// <summary>
    ///     Proves that a leader of more than one character, a bad depth, and an unknown key are reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadTocValues_AreReported()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  toc:\n    leader: \"..\"\n    depth: 9\n    colour: red\n", diagnostics);

        // Assert
        Assert.True(diagnostics.Count >= 3);
        Assert.Contains(diagnostics, d => d.Message.Contains("leader", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("colour", StringComparison.Ordinal));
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
}
