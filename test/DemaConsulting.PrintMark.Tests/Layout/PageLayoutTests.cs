using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the data types of the page layout contract (<see cref="PageLayout"/>, <see cref="Page"/>, the
///     placed items, <see cref="Box"/>, and <see cref="StructureNode"/>): the values and derived properties that the
///     renderer relies on.
/// </summary>
public class PageLayoutTests
{
    /// <summary>
    ///     Proves that a box reports its right and bottom edges from the top-left corner and its size.
    /// </summary>
    [Fact]
    public void PageLayout_Box_Edges_AreOriginPlusSize()
    {
        // Arrange
        var box = new Box(10, 20, 30, 40);

        // Act / Assert: the vertical axis points down, so the bottom is larger than the top
        Assert.Equal(40, box.Right);
        Assert.Equal(60, box.Bottom);
        Assert.Equal(new Box(10, 20, 30, 40), box);
    }

    /// <summary>
    ///     Proves that a structure node reports its kind, parent, heading levels, and link target, and that the
    ///     defaults are 0 and none for elements that are not headings or links.
    /// </summary>
    [Fact]
    public void PageLayout_StructureNode_Properties_ReportKindParentAndDetails()
    {
        // Arrange
        var paragraph = new StructureNode(StructureKind.Paragraph, null);
        var heading = new StructureNode(StructureKind.Heading, null, 3, outlineLevel: 2);
        var link = new StructureNode(StructureKind.Link, paragraph, uri: "https://example.com/");

        // Act / Assert
        Assert.Equal(StructureKind.Paragraph, paragraph.Kind);
        Assert.Null(paragraph.Parent);
        Assert.Equal(0, paragraph.HeadingLevel);
        Assert.Equal(0, paragraph.OutlineLevel);
        Assert.Null(paragraph.Uri);
        Assert.Equal(3, heading.HeadingLevel);
        Assert.Equal(2, heading.OutlineLevel);
        Assert.Same(paragraph, link.Parent);
        Assert.Equal("https://example.com/", link.Uri);
    }

    /// <summary>
    ///     Proves that the path of a node lists its ancestors from the outermost to the node itself, and that the depth
    ///     counts the ancestors.
    /// </summary>
    [Fact]
    public void PageLayout_StructureNode_PathFromRoot_ListsOutermostFirst()
    {
        // Arrange
        var list = new StructureNode(StructureKind.List, null);
        var item = new StructureNode(StructureKind.ListItem, list);
        var body = new StructureNode(StructureKind.ListBody, item);
        var paragraph = new StructureNode(StructureKind.Paragraph, body);

        // Act
        var path = paragraph.PathFromRoot();

        // Assert
        Assert.Equal([list, item, body, paragraph], path);
        Assert.Equal(3, paragraph.Depth);
        Assert.Equal(0, list.Depth);
        Assert.Equal([list], list.PathFromRoot());
    }

    /// <summary>
    ///     Proves that placed text exposes its text (the runs joined) and the number of spaces that justification
    ///     widened, and that header and footer text carry no structure element.
    /// </summary>
    [Fact]
    public void PageLayout_PlacedText_TextAndSpaceCount_ComeFromRuns()
    {
        // Arrange
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var color = new Rgb(0, 0, 0);
        PlacedRun[] runs =
        [
            new("one two ", face, 11, color, 72, 40, false, false, null, null),
            new("three", face, 11, color, 112, 30, false, false, null, null)
        ];

        // Act
        var text = new PlacedText(new Box(72, 100, 70, 16), 112, runs, 1.5, ItemRole.Footer, null);

        // Assert
        Assert.Equal("one two three", text.Text);
        Assert.Equal(2, text.SpaceCount);
        Assert.Equal(1.5, text.ExtraSpace);
        Assert.Null(text.Node);
        Assert.Equal(new Box(72, 100, 70, 16), ((PlacedItem)text).Bounds);
    }

    /// <summary>
    ///     Proves that a link rectangle gives its address through its structure element.
    /// </summary>
    [Fact]
    public void PageLayout_PlacedLink_Target_IsTheUriOfItsElement()
    {
        // Arrange
        var node = new StructureNode(StructureKind.Link, null, uri: "mailto:a@example.com");

        // Act
        var link = new PlacedLink(new Box(1, 2, 3, 4), node);

        // Assert
        Assert.Equal("mailto:a@example.com", link.Node.Uri);
        Assert.Equal(new Box(1, 2, 3, 4), link.Bounds);
    }

    /// <summary>
    ///     Proves that a page layout reports its page count and keeps the setup, pages, and diagnostics it was given.
    /// </summary>
    [Fact]
    public void PageLayout_PageLayout_PagesAndSetup_AreKept()
    {
        // Arrange
        var setup = DefaultTheme().Page;
        Page[] pages = [new Page(1, []), new Page(2, [new PlacedFill(new Box(0, 0, 1, 1), new Rgb(1, 2, 3))])];
        var diagnostic = new Diagnostic(DiagnosticSeverity.Warning, "PM0008", "message", null, null);

        // Act
        var layout = new PageLayout(setup, pages, [diagnostic]);

        // Assert
        Assert.Equal(2, layout.PageCount);
        Assert.Equal(setup, layout.Setup);
        Assert.Equal([1, 2], layout.Pages.Select(page => page.Number));
        Assert.Same(diagnostic, layout.Diagnostics.Single());
        Assert.IsType<PlacedFill>(layout.Pages[1].Items.Single());
    }
}
