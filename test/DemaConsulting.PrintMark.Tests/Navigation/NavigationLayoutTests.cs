using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests of the navigation layout: the destinations that headings define, the outline (bookmarks), and the nodes of
///     links that go to a destination.
/// </summary>
public class NavigationLayoutTests
{
    private static Heading Head(int level, string text, string anchor) =>
        new(level, [new TextRun(text)], anchor, LayoutTestSupport.Source, 1) { Anchor = anchor, Destination = "s1#" + anchor };

    private static PageLayout Lay(Theme theme, params Block[] blocks) =>
        Paginator.Paginate(LayoutTestSupport.Doc(blocks), theme, FontLibrary.Default, "Test");

    private static Theme Numbered(Func<NavigationStyle, NavigationStyle>? navigation = null)
    {
        var theme = LayoutTestSupport.DefaultTheme() with { NumberHeadings = true };
        return navigation is null ? theme : theme with { Navigation = navigation(theme.Navigation) };
    }

    /// <summary>
    ///     Proves that every heading defines one destination at the top of its row, on the page the heading is on.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Layout_Headings_DefineOneDestinationEach()
    {
        // Arrange: a heading near the end of a long first section, so that the second heading is on a later page
        var blocks = new List<Block> { Head(1, "Intro", "intro"), LayoutTestSupport.Para(LayoutTestSupport.Words(40)) };
        blocks.AddRange(Enumerable.Range(0, 60).Select(i => (Block)LayoutTestSupport.Para(LayoutTestSupport.Words(60), i + 2)));
        blocks.Add(Head(1, "Later", "later"));

        // Act
        var layout = Lay(LayoutTestSupport.DefaultTheme(), [.. blocks]);

        // Assert
        var destinations = layout.Pages
            .SelectMany((page, index) => page.Items.OfType<PlacedDestination>().Select(destination => (Page: index, Destination: destination)))
            .ToList();
        Assert.Equal(["s1#intro", "s1#later"], destinations.Select(entry => entry.Destination.Name));
        Assert.Equal(0, destinations[0].Page);
        Assert.True(destinations[1].Page > 0);

        // The destination is where the heading text is, not somewhere else on the page
        var laterPage = layout.Pages[destinations[1].Page];
        var heading = LayoutTestSupport.ContentOf(laterPage).First(text => text.Text.Contains("Later", StringComparison.Ordinal));
        Assert.Equal(heading.Bounds.Y, destinations[1].Destination.Bounds.Y, 0.01);
    }

    /// <summary>
    ///     Proves that a heading the parser did not make still gets a destination of its own.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Layout_HeadingWithoutAnchor_GetsGeneratedDestination()
    {
        // Act
        var layout = Lay(LayoutTestSupport.DefaultTheme(), LayoutTestSupport.Head(1, "One"), LayoutTestSupport.Head(2, "Two"));

        // Assert
        var names = layout.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Select(destination => destination.Name).ToList();
        Assert.Equal(["heading-1", "heading-2"], names);
    }

    /// <summary>
    ///     Proves that the outline lists the headings in order with their numbers, a gap-free depth, and only the top
    ///     level open.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Layout_NumberedHeadings_OutlineHasNumberAndText()
    {
        // Act
        var layout = Lay(Numbered(), Head(1, "Intro", "intro"), Head(2, "Part", "part"), Head(3, "Deep", "deep"), Head(1, "Next", "next"));

        // Assert
        Assert.Equal(["1 Intro", "1.1 Part", "1.1.1 Deep", "2 Next"], layout.Outline.Select(entry => entry.Title));
        Assert.Equal([1, 2, 3, 1], layout.Outline.Select(entry => entry.Depth));
        Assert.Equal([true, false, false, true], layout.Outline.Select(entry => entry.IsOpen));
        Assert.Equal(["s1#intro", "s1#part", "s1#deep", "s1#next"], layout.Outline.Select(entry => entry.Dest));
    }

    /// <summary>
    ///     Proves that the outline shows the plain text when headings are not numbered.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Layout_UnnumberedHeadings_OutlineHasTextOnly()
    {
        // Act
        var layout = Lay(LayoutTestSupport.DefaultTheme(), Head(1, "Intro", "intro"), Head(2, "Part", "part"));

        // Assert
        Assert.Equal(["Intro", "Part"], layout.Outline.Select(entry => entry.Title));
    }

    /// <summary>
    ///     Proves that the depth limit of the theme drops deeper headings from the outline but not their destinations,
    ///     and that the outline can be turned off.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Layout_BookmarkDepthAndSwitch_LimitTheOutline()
    {
        // Arrange
        Block[] blocks = [Head(1, "A", "a"), Head(2, "B", "b"), Head(3, "C", "c")];

        // Act
        var limited = Lay(Numbered(n => n with { Bookmarks = n.Bookmarks with { Depth = 2, OpenDepth = 2 } }), blocks);
        var off = Lay(Numbered(n => n with { Bookmarks = n.Bookmarks with { Enabled = false } }), blocks);

        // Assert
        Assert.Equal(["1 A", "1.1 B"], limited.Outline.Select(entry => entry.Title));
        Assert.Equal([true, true], limited.Outline.Select(entry => entry.IsOpen));
        Assert.Equal(3, limited.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Count());
        Assert.Empty(off.Outline);
        Assert.Equal(3, off.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).Count());
    }

    /// <summary>
    ///     Proves that a link to a destination becomes a link node with the destination and no address, and a clickable
    ///     area.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Layout_LinkToDestination_HasNodeWithDestination()
    {
        // Arrange
        var link = new Link(string.Empty, [new TextRun("the intro")]) { Destination = "s1#intro" };

        // Act
        var layout = Lay(LayoutTestSupport.DefaultTheme(), Head(1, "Intro", "intro"), LayoutTestSupport.ParaOf(new TextRun("See "), link, new TextRun(".")));

        // Assert
        var area = Assert.Single(layout.Pages.SelectMany(page => page.Items.OfType<PlacedLink>()));
        Assert.Equal("s1#intro", area.Node.Dest);
        Assert.Null(area.Node.Uri);
        Assert.Equal(StructureKind.Link, area.Node.Kind);
    }

    /// <summary>
    ///     Proves that the theme without navigation settings equals itself and one with another bookmark depth does not,
    ///     so the new property takes part in the comparison.
    /// </summary>
    [Fact]
    public void Theme_Equals_NavigationDiffers_AreNotEqual()
    {
        // Arrange
        var theme = LayoutTestSupport.DefaultTheme();
        var changed = theme with { Navigation = theme.Navigation with { Bookmarks = new BookmarkStyle(true, 3, 1) } };

        // Act and assert
        Assert.NotEqual(theme, changed);
        Assert.Equal(theme, LayoutTestSupport.DefaultTheme());
    }
}
