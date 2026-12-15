using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests of the destinations that table and figure captions define, so that the lists of tables and figures (and
///     links) can go to them.
/// </summary>
public class CaptionDestinationTests
{
    private static IReadOnlyList<PlacedDestination> Destinations(PageLayout layout) =>
        layout.Pages.SelectMany(page => page.Items.OfType<PlacedDestination>()).ToList();

    /// <summary>
    ///     Proves that a table caption above the table defines a destination at the caption row, numbered per kind.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Captions_Table_CaptionAbove_DefinesDestinationAtCaption()
    {
        // Arrange
        const string markdown = "Table: First\n\n| a |\n|---|\n| 1 |\n\nTable: Second\n\n| b |\n|---|\n| 2 |\n";

        // Act
        var layout = TableTestSupport.Layout(markdown);

        // Assert: one destination per table, in order, at the caption line
        var destinations = Destinations(layout);
        Assert.Equal(["pm:table-1", "pm:table-2"], destinations.Select(d => d.Name));
        var caption = LayoutTestSupport.ContentOf(layout.Pages[0]).First(text => text.Text.Contains("Table 1", StringComparison.Ordinal));
        Assert.Equal(caption.Bounds.Y, destinations[0].Bounds.Y, 0.01);
    }

    /// <summary>
    ///     Proves that a caption that takes no number still defines a destination, and the counters of tables and figures
    ///     are independent.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Captions_FigureAndTable_AreCountedSeparately()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var layout = workspace.Layout("![One](pic.png)\n\nTable: Data\n\n| a |\n|---|\n| 1 |\n\n![Two](pic.png)\n");

        // Assert
        Assert.Equal(["pm:figure-1", "pm:table-1", "pm:figure-2"], Destinations(layout).Select(d => d.Name));
    }

    /// <summary>
    ///     Proves that the destination of a figure with its caption below is the picture itself, which is one row above.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Captions_Figure_CaptionBelow_DefinesDestinationAtPicture()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));
        var theme = TableTestSupport.BindTheme("styles:\n  figure:\n    caption-position: below\n", out _);

        // Act
        var layout = workspace.Layout("![Cap](pic.png)\n", theme);

        // Assert
        var destination = Assert.Single(Destinations(layout));
        var image = Assert.Single(FigureWorkspace.Images(layout)).Image;
        Assert.Equal(image.Bounds.Y, destination.Bounds.Y, 0.01);
    }

    /// <summary>
    ///     Proves that the navigation marks of captions carry the printed label and the plain caption text.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Captions_Rows_CarryLabelAndText()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var rows = workspace.Rows("Table: The *data*\n\n| a |\n|---|\n| 1 |\n\n![A figure](pic.png)\n");

        // Assert
        var marks = rows.Select(row => row.Nav).Where(nav => nav is not null).ToList();
        Assert.Equal([NavKind.Table, NavKind.Figure], marks.Select(nav => nav!.Kind));
        Assert.Equal(["Table 1:", "Figure 1:"], marks.Select(nav => nav!.Label));
        Assert.Equal(["The data", "A figure"], marks.Select(nav => nav!.Text));
    }
}
