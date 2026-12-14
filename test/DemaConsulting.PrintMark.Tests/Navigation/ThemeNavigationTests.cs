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
        var theme = Bind("navigation:\n  bookmarks:\n    depth: 9\n    colour: red\n  toc: {}\n", diagnostics);

        // Assert
        Assert.True(diagnostics.Count >= 3);
        Assert.Contains(diagnostics, d => d.Message.Contains("depth", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("colour", StringComparison.Ordinal));
        Assert.Equal(6, theme.Navigation.Bookmarks.Depth);
    }
}
