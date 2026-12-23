using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the data types of the page layout contract (<see cref="PageLayout"/>, <see cref="Page"/>, the
///     placed items, <see cref="Area"/>, and <see cref="StructureNode"/>): the values and derived properties that the
///     renderer relies on.
/// </summary>
public class PageLayoutTests
{
    /// <summary>
    ///     Proves that an area reports its right and bottom edges from the top-left corner and its size.
    /// </summary>
    [Fact]
    public void PageLayout_Area_Edges_AreOriginPlusSize()
    {
        // Arrange
        var box = new Area(10, 20, 30, 40);

        // Act / Assert: the vertical axis points down, so the bottom is larger than the top
        Assert.Equal(40, box.Right);
        Assert.Equal(60, box.Bottom);
        Assert.Equal(new Area(10, 20, 30, 40), box);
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
    ///     Proves that a placed run has no letter spacing unless one is given, that the spacing is kept with the run, and that
    ///     it takes part in the equality of runs.
    /// </summary>
    [Fact]
    public void PageLayout_PlacedRun_LetterSpacing_DefaultsToZeroAndIsKept()
    {
        // Arrange
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var color = new Rgb(0, 0, 0);
        var plain = new PlacedRun("abc", face, 11, color, 72, 20, false, false, null, null);

        // Act
        var spaced = new PlacedRun("abc", face, 11, color, 72, 22, false, false, null, null, 0.75);

        // Assert
        Assert.Equal(0, plain.LetterSpacing);
        Assert.Equal(0.75, spaced.LetterSpacing);
        Assert.NotEqual(plain, spaced with { Width = 20 });
        Assert.Equal(plain, spaced with { Width = 20, LetterSpacing = 0 });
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
        var text = new PlacedText(new Area(72, 100, 70, 16), 112, runs, 1.5, ItemRole.Footer, null);

        // Assert
        Assert.Equal("one two three", text.Text);
        Assert.Equal(2, text.SpaceCount);
        Assert.Equal(1.5, text.ExtraSpace);
        Assert.Null(text.Node);
        Assert.Equal(ItemRole.Footer, text.Role);
        Assert.Equal(112, text.Baseline);
        Assert.Equal(new Area(72, 100, 70, 16), ((PlacedItem)text).Bounds);

        // Assert: each run keeps its position, width, font, size, and color
        Assert.Equal(2, text.Runs.Count);
        Assert.Equal([72.0, 112.0], text.Runs.Select(run => run.X).ToArray());
        Assert.Equal([40.0, 30.0], text.Runs.Select(run => run.Width).ToArray());
        Assert.All(text.Runs, run => Assert.Same(face, run.Face));
        Assert.All(text.Runs, run => Assert.Equal(11, run.Size));
        Assert.All(text.Runs, run => Assert.Equal(color, run.Color));
    }

    /// <summary>
    ///     Proves that placed text, a page, and a page layout keep a snapshot of the collections they were given, so
    ///     that changing the original collections afterwards does not change them.
    /// </summary>
    [Fact]
    public void PageLayout_Collections_AreSnapshotsOfTheirSources()
    {
        // Arrange
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var runs = new List<PlacedRun> { new("a", face, 11, new Rgb(0, 0, 0), 72, 6, false, false, null, null) };
        var items = new List<PlacedItem> { new PlacedFill(new Area(0, 0, 1, 1), new Rgb(1, 2, 3)) };
        var diagnostics = new List<Diagnostic> { new(DiagnosticSeverity.Warning, "PM0008", "message", null, null) };

        // Act
        var text = new PlacedText(new Area(72, 100, 6, 16), 112, runs, 0, ItemRole.Content, null);
        var page = new Page(1, items);
        var layout = new PageLayout(DefaultTheme().Page, [page], diagnostics);
        runs.Clear();
        items.Clear();
        diagnostics.Clear();

        // Assert: the values still hold what they were given and cannot be modified through the collections
        Assert.Equal("a", text.Text);
        Assert.Single(page.Items);
        Assert.Single(layout.Diagnostics);
        Assert.False(text.Runs is List<PlacedRun>);
        Assert.False(page.Items is List<PlacedItem>);
        Assert.False(layout.Diagnostics is List<Diagnostic>);
    }

    /// <summary>
    ///     Proves that every collection a layout value owns is a snapshot, including the lines of a decoration text block
    ///     and the page labels and outline of a layout: changing the sources, and trying to change the value through its
    ///     own collection type, leaves the layout as it was made, and a layout without labels keeps no labels.
    /// </summary>
    [Fact]
    public void PageLayout_TextBlockLabelsAndOutline_AreSnapshotsOfTheirSources()
    {
        // Arrange
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var run = new PlacedRun("mark", face, 40, new Rgb(0, 0, 0), 72, 90, false, false, null, null);
        var lines = new List<PlacedText> { new(new Area(72, 100, 90, 40), 130, [run], 0, ItemRole.Decoration, null) };
        var labels = new List<PageLabelRange> { new(0, PageNumberStyle.LowerRoman, null, 1) };
        var outline = new List<OutlineEntry> { new("Intro", 1, "pm:h1") };

        // Act
        var block = new PlacedTextBlock(new Area(0, 0, 600, 800), false, 0.2, 45, lines, true);
        var layout = new PageLayout(DefaultTheme().Page, [new Page(1, [])], []) { Labels = labels, Outline = outline };
        var unlabeled = new PageLayout(DefaultTheme().Page, [new Page(1, [])], []) { Labels = null };
        lines.Clear();
        labels.Clear();
        outline.Clear();

        // Assert: the values still hold what they were given, as read-only collections
        Assert.Single(block.Lines);
        Assert.Equal("mark", block.Lines[0].Text);
        Assert.Single(layout.Labels);
        Assert.Equal("Intro", Assert.Single(layout.Outline).Title);
        Assert.False(block.Lines is List<PlacedText>);
        Assert.False(layout.Labels is List<PageLabelRange>);
        Assert.False(layout.Outline is List<OutlineEntry>);
        Assert.Throws<NotSupportedException>(() => ((IList<PlacedText>)block.Lines).Clear());
        Assert.Null(unlabeled.Labels);
        Assert.Empty(unlabeled.Outline);
    }

    /// <summary>
    ///     Proves that a null collection is rejected by the layout values that snapshot it.
    /// </summary>
    [Fact]
    public void PageLayout_Collections_Null_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => new Page(1, null!));
        Assert.Throws<ArgumentNullException>(() => new PageLayout(DefaultTheme().Page, null!, []));
        Assert.Throws<ArgumentNullException>(() => new PageLayout(DefaultTheme().Page, [], null!));
        Assert.Throws<ArgumentNullException>(() => new PlacedText(new Area(0, 0, 0, 0), 0, null!, 0, ItemRole.Content, null));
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
        var link = new PlacedLink(new Area(1, 2, 3, 4), node);

        // Assert
        Assert.Equal("mailto:a@example.com", link.Node.Uri);
        Assert.Equal(new Area(1, 2, 3, 4), link.Bounds);
    }

    /// <summary>
    ///     Proves that a page layout reports its page count and keeps the setup, pages, and diagnostics it was given.
    /// </summary>
    [Fact]
    public void PageLayout_PageLayout_PagesAndSetup_AreKept()
    {
        // Arrange
        var setup = DefaultTheme().Page;
        Page[] pages = [new Page(1, []), new Page(2, [new PlacedFill(new Area(0, 0, 1, 1), new Rgb(1, 2, 3))])];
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

    /// <summary>
    ///     Proves that structure nodes carry the details of tables, figures, and links inside the document, and that
    ///     the kinds for tables, captions, figures, and tables of contents exist.
    /// </summary>
    [Fact]
    public void PageLayout_StructureNode_TableFigureAndDestinationDetails_AreKept()
    {
        // Arrange
        var table = new StructureNode(StructureKind.Table, null);
        var cell = new StructureNode(StructureKind.TableHeaderCell, table, columnSpan: 3);
        var figure = new StructureNode(StructureKind.Figure, null, alt: "A chart of sales");
        var link = new StructureNode(StructureKind.Link, null, dest: "section-1");

        // Act / Assert
        Assert.Equal(3, cell.ColumnSpan);
        Assert.Equal(1, table.ColumnSpan);
        Assert.Equal("A chart of sales", figure.Alt);
        Assert.Null(table.Alt);
        Assert.Equal("section-1", link.Dest);
        Assert.Null(link.Uri);
    }

    /// <summary>
    ///     Proves that a page has no identity and no size of its own and a layout has no page labels and no outline
    ///     unless they are given, and that they are kept when they are.
    /// </summary>
    [Fact]
    public void PageLayout_PageIdentityLabelsAndOutline_DefaultToNoneAndAreKeptWhenGiven()
    {
        // Arrange
        var identity = new PageIdentity(2, PageSide.Verso, "body", 0, PageRole.Body, "main", 2, "ii");
        var geometry = new PageGeometry(792, 612);
        var labels = new List<PageLabelRange> { new(0, PageNumberStyle.LowerRoman, null, 1), new(2, PageNumberStyle.Arabic, "A-", 1) };
        var outline = new List<OutlineEntry> { new("1 Intro", 1, "intro", true), new("1.1 Detail", 2, "detail") };

        // Act
        var bare = new Page(1, []);
        var full = new Page(2, []) { Identity = identity, Geometry = geometry };
        var layout = new PageLayout(DefaultTheme().Page, [bare, full], []) { Labels = labels, Outline = outline };
        var plain = new PageLayout(DefaultTheme().Page, [bare], []);

        // Assert
        Assert.Null(bare.Identity);
        Assert.Null(bare.Geometry);
        Assert.Same(identity, full.Identity);
        Assert.Equal((792.0, 612.0), (full.Geometry.Width, full.Geometry.Height));
        Assert.Null(plain.Labels);
        Assert.Empty(plain.Outline);
        Assert.Equal(2, layout.Labels.Count);
        Assert.Equal("A-", layout.Labels[1].Prefix);
        Assert.Equal(["intro", "detail"], layout.Outline.Select(entry => entry.Dest).ToArray());
        Assert.True(layout.Outline[0].IsOpen);
        Assert.False(layout.Outline[1].IsOpen);
    }

    /// <summary>
    ///     Proves that the decoration of a page layer keeps where it is drawn (behind or in front of the content), its
    ///     opacity and rotation, and that a destination keeps its name and its area.
    /// </summary>
    [Fact]
    public void PageLayout_PlacedDecoration_Records_KeepDrawingOrderOpacityAndRotation()
    {
        // Arrange
        var area = new Area(10, 20, 30, 40);
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var line = new PlacedText(area, 50, [new PlacedRun("DRAFT", face, 40, new Rgb(0, 0, 0), 10, 100, false, false, null, null)], 0, ItemRole.Decoration, null);

        // Act
        var shape = new PlacedShape(area, true, 0.5, 15, new Rgb(1, 2, 3), null, 0, 4);
        var block = new PlacedTextBlock(area, false, 0.2, 45, [line], true);
        var destination = new PlacedDestination(area, "intro");

        // Assert
        Assert.True(shape.Over);
        Assert.Equal((0.5, 15.0, 4.0), (shape.Opacity, shape.Rotate, shape.Radius));
        Assert.Equal(new Rgb(1, 2, 3), shape.Fill);
        Assert.False(block.Over);
        Assert.True(block.Watermark);
        Assert.Equal("DRAFT", Assert.Single(block.Lines).Text);
        Assert.Equal(("intro", area), (destination.Name, destination.Bounds));
    }

    /// <summary>
    ///     Proves that a placed run has no rise unless it is given one, and that the paginator carries the rise of a text
    ///     segment to the placed run.
    /// </summary>
    [Fact]
    public void PageLayout_PlacedRun_Rise_DefaultsToZeroAndTheLayoutCarriesTheRise()
    {
        // Arrange
        var face = FontLibrary.Default.Resolve("Liberation Sans", false, false);
        var color = new Rgb(0, 0, 0);
        var plain = new PlacedRun("abc", face, 11, color, 72, 20, false, false, null, null);
        var raised = new PlacedRun("abc", face, 11, color, 72, 20, false, false, null, null, 0, 3.5);

        // Act
        var layout = Paginator.Paginate(
            new Document(["t.md"], [new Paragraph([new TextRun("m"), new Superscript([new TextRun("2")]), new Subscript([new TextRun("i")])], "t.md", 1)]),
            BuiltInTheme.Create(PageSize.Letter),
            FontLibrary.Default,
            "Test");
        var runs = layout.Pages[0].Items.OfType<PlacedText>().Where(t => t.Role == ItemRole.Content).SelectMany(t => t.Runs).ToList();

        // Assert
        Assert.Equal(0, plain.Rise);
        Assert.Equal(3.5, raised.Rise);
        Assert.NotEqual(plain, raised);
        Assert.Equal(["m", "2", "i"], runs.Select(run => run.Text));
        Assert.Equal(0, runs[0].Rise);
        Assert.True(runs[1].Rise > 0);
        Assert.True(runs[2].Rise < 0);
    }
}
