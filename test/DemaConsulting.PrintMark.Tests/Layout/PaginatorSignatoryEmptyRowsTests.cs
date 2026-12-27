using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the <c>empty-rows</c> of a signatories layer (<see cref="Paginator"/> and
///     <see cref="PageLayerPainter"/>, issue 94): the layer's empty rows reach the layout, a group without signers lines up
///     with the signers on the page of the layer and on the pages that continue it, stays in the box of the layer (its
///     padding and border), and moves whole to the next page like a signer. The block layouter, line breaker, theme, and
///     fonts are documented dependencies and are used for real.
/// </summary>
public class PaginatorSignatoryEmptyRowsTests
{
    private const double BoxLeft = 30;

    private const double Padding = 16;

    /// <summary>
    ///     Lays out a cover whose signatories layer is boxed, padded, and bordered, with a group of signers followed by a group
    ///     without signers, then a content part.
    /// </summary>
    /// <param name="signers">The number of signers of the first group.</param>
    /// <param name="layerKeys">More keys of the layer, with a leading comma.</param>
    /// <param name="empty">The empty text of the group without signers.</param>
    private static PageLayout Lay(int signers, string layerKeys = ", empty-rows: [\"{group:99pt:right}{gap:20pt}{empty}\"]", string empty = "N/A: reason")
    {
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  groups: [{id: g, key: g, heading: \"Signer:\"}, {id: e, key: e, heading: \"Approver:\", empty: \"" + empty + "\"}]\n"
            + "  layout: stacked\n  group-headings: false\n  rows: [\"{group:99pt:right}{gap:20pt}{name}\", \"{gap:119pt}{signature-line:20ch}\"]\n"
            + "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: \"Approvals\", box: {of: content, left: 30, right: 50, bottom: 0, height: auto}, padding: [16, 16], border: {color: \"#cc0000\", width: 2}"
            + layerKeys + "}\n",
            out _);
        var people = Enumerable.Range(1, signers).Select(n => (MetaValue)new MetaMap(
        [
            new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Name {n:00}"))
        ]));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test")).With("g", new MetaList(people));
        PartInput[] parts =
        [
            new("cover", 0, "cover", false, new Document([], [])) { Kind = PartKind.Cover },
            new("body", 1, null, false, Doc(Para("Body text."))) { Start = PartStart.Next, Restart = true }
        ];
        return Paginator.Paginate(parts, theme, FontLibrary.Default, metadata, false, null);
    }

    private static List<PlacedText> Drawn(Page page) =>
        [.. page.Items.OfType<PlacedText>().Where(text => text.Role is ItemRole.Content or ItemRole.Decoration).OrderBy(text => text.Bounds.Y)];

    private static IEnumerable<(int Page, PlacedText Text)> Find(PageLayout layout, string text) =>
        layout.Pages.SelectMany((page, index) => Drawn(page).Where(item => item.Text == text).Select(item => (index, item)));

    /// <summary>
    ///     Proves that the empty rows of the layer reach the layout on the page of the layer: the label ends at the right edge of
    ///     the label column, the text starts at the column of the names, inside the padding of the box.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LayerEmptyRows_LineUpOnThePageOfTheLayer()
    {
        // Act
        var layout = Lay(2);

        // Assert
        var label = Assert.Single(Find(layout, "Approver:"));
        var text = Assert.Single(Find(layout, "N/A: reason"));
        var name = Find(layout, "Name 01").Single();
        Assert.Equal((0, 0, 0), (label.Page, text.Page, name.Page));
        Assert.Equal(72 + BoxLeft + Padding + 99, label.Text.Bounds.Right, 0.5);
        Assert.Equal(name.Text.Bounds.X, text.Text.Bounds.X, 0.01);
        Assert.Equal(label.Text.Bounds.Y, text.Text.Bounds.Y, 0.01);
        Assert.Equal(1, layout.Pages.Count(page => page.Items.OfType<PlacedShape>().Any(shape => shape.Stroke is not null)));
    }

    /// <summary>
    ///     Proves that without the key of the layer the empty text stays one paragraph at the left edge of the padded box.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_NoLayerEmptyRows_EmptyTextIsOneParagraph()
    {
        // Act
        var layout = Lay(2, layerKeys: string.Empty);

        // Assert
        Assert.Empty(Find(layout, "Approver:"));
        var text = Assert.Single(Find(layout, "N/A: reason"));
        Assert.Equal(72 + BoxLeft + Padding, text.Text.Bounds.X, 0.01);
    }

    /// <summary>
    ///     Proves that a group without signers whose empty text has no row (blank text, the heading hidden) adds no page that
    ///     holds only the title of the layer, with and without the <c>empty-rows</c> of the layer: when every signer fits
    ///     the box there is nothing to continue (the 0.1.8 layout added such a page when the layer has no <c>empty-rows</c>).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paginator_Paginate_EmptyGroupWithoutRows_AddsNoPageWithOnlyTheTitle(bool emptyRows)
    {
        // Act
        var layout = Lay(2, emptyRows ? ", empty-rows: [\"{empty}\"]" : string.Empty, empty: string.Empty);

        // Assert: the cover and the body, and no page of the layer that holds nothing under its title
        Assert.Equal(2, layout.PageCount);
        Assert.Empty(Find(layout, "Approvals (continued)"));
        Assert.Single(Find(layout, "Approvals"));
        Assert.Equal(0, Find(layout, "Name 02").Single().Page);
    }

    /// <summary>
    ///     Proves that the group without signers that does not fit the box moves whole to a continuation page (the label and
    ///     the text together, never split from each other), where it stands in the box of the layer (the border around it, at
    ///     the padded x) and lines up with the signers of that page.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_EmptyGroupAtTheCut_MovesWholeToTheContinuationPageInTheBox()
    {
        // Act: find a number of signers whose rows fill the layer's page so that the empty group is the first thing that does not fit
        PageLayout? layout = null;
        for (var signers = 1; signers <= 60 && layout is null; signers++)
        {
            var candidate = Lay(signers);
            var label = Find(candidate, "Approver:").Single();
            if (label.Page > 0)
            {
                layout = candidate;
            }
        }

        // Assert
        Assert.NotNull(layout);
        var moved = Find(layout, "Approver:").Single();
        var text = Find(layout, "N/A: reason").Single();
        Assert.True(moved.Page >= 1 && moved.Page <= layout.PageCount - 2, $"page {moved.Page}");
        Assert.Equal(moved.Page, text.Page);
        Assert.Equal(moved.Text.Bounds.Y, text.Text.Bounds.Y, 0.01);
        Assert.Equal(72 + BoxLeft + Padding + 99, moved.Text.Bounds.Right, 0.5);
        var border = layout.Pages[moved.Page].Items.OfType<PlacedShape>().Single(shape => shape.Stroke is not null);
        Assert.Equal(72 + BoxLeft, border.Bounds.X, 0.01);
        Assert.True(text.Text.Bounds.Bottom <= border.Bounds.Bottom - Padding + 0.01);
        var names = Drawn(layout.Pages[moved.Page]).Where(item => item.Text.StartsWith("Name ", StringComparison.Ordinal)).ToList();
        Assert.Equal(72 + BoxLeft + Padding + 119, text.Text.Bounds.X, 0.01);
        Assert.All(names, item => Assert.Equal(text.Text.Bounds.X, item.Bounds.X, 0.01));
    }
}
