using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the gap under the repeated title of a signatories layer on the pages that continue it
///     (<see cref="Paginator"/>): it is the <c>space-after</c> of the title style on every continuation page, whatever the
///     gap between two signers (<c>signer-gap</c>) and whether the group headings are shown. The block layouter, line
///     breaker, theme, and fonts are documented dependencies and are used for real.
/// </summary>
public class PaginatorSignatoryTitleGapTests
{
    /// <summary>
    ///     Lays out a cover whose signatories layer is boxed, padded, and bordered, with a title in a style of a given
    ///     <c>space-after</c>, so that its signers go on over at least three pages that follow it, then a content part.
    /// </summary>
    /// <param name="spaceAfter">The <c>space-after</c> of the title style in points.</param>
    /// <param name="position">The <c>continuation-title-position</c> of the layer.</param>
    /// <param name="headings">Whether the group heading is shown.</param>
    /// <param name="signerGap">The <c>signer-gap</c> in points.</param>
    private static PageLayout Lay(double spaceAfter, string position = "above", bool headings = false, double signerGap = 14)
    {
        var theme = TableTestSupport.BindTheme(
            "styles:\n  ttl: {size: 14, space-before: 0, space-after: " + spaceAfter + "}\n"
            + "signatories:\n  groups: [{id: g, key: g, heading: Signers" + (headings ? string.Empty : ", show-heading: false") + "}]\n"
            + "  layout: stacked\n  rows: [\"{name}\", \"{signature-line:20ch}\"]\n  signer-gap: " + signerGap + "\n"
            + "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: \"Approvals\", title-style: ttl, continuation-title-position: " + position
            + ", box: {of: content, left: 30, right: 50, bottom: 0, height: auto}, padding: [16, 16], border: {color: \"#cc0000\", width: 2}}\n",
            out _);
        var people = Enumerable.Range(1, 60).Select(n => (MetaValue)new MetaMap(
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

    /// <summary>
    ///     Lists the pages between the cover and the body: the pages that continue the layer.
    /// </summary>
    private static List<Page> ContinuationPages(PageLayout layout) => [.. layout.Pages.Skip(1).Take(layout.PageCount - 2)];

    /// <summary>
    ///     Measures the gap between the repeated title and what stands under it (the box border for the position
    ///     <c>above</c>, the first row for <c>inside</c>) on a continuation page.
    /// </summary>
    private static double GapUnderTitle(Page page, bool border)
    {
        var drawn = page.Items.OfType<PlacedText>().Where(text => text.Role is ItemRole.Content or ItemRole.Decoration).OrderBy(text => text.Bounds.Y).ToList();
        var title = drawn[0];
        Assert.StartsWith("Approvals", title.Text, StringComparison.Ordinal);
        var under = border
            ? page.Items.OfType<PlacedShape>().Single(shape => shape.Stroke is not null).Bounds.Y
            : drawn[1].Bounds.Y;
        return under - title.Bounds.Bottom;
    }

    /// <summary>
    ///     Proves the reproduction of the issue: with the title above the box and a signer gap of 14, the box starts the
    ///     <c>space-after</c> of the title style below the title on every continuation page (before the fix the second and
    ///     later pages gave the larger of the two, 14 for a <c>space-after</c> of 0 and 6).
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(20)]
    public void Paginator_Paginate_TitleAboveTheBox_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage(double spaceAfter)
    {
        // Act
        var layout = Lay(spaceAfter);

        // Assert: at least the first, second, and third continuation pages, and the same gap on each
        var pages = ContinuationPages(layout);
        Assert.True(pages.Count >= 3, $"{pages.Count} continuation pages");
        Assert.All(pages, page => Assert.Equal(spaceAfter, GapUnderTitle(page, border: true), 0.01));
    }

    /// <summary>
    ///     Proves that the gap is the same when the group headings are shown: the first continuation page used the larger
    ///     of the <c>space-after</c> of the title and the <c>space-before</c> of the heading (16 for the default heading
    ///     style), the pages after it the <c>space-after</c>.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(20)]
    public void Paginator_Paginate_TitleAboveTheBoxWithHeadings_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage(double spaceAfter)
    {
        // Act
        var layout = Lay(spaceAfter, headings: true);

        // Assert
        var pages = ContinuationPages(layout);
        Assert.True(pages.Count >= 3, $"{pages.Count} continuation pages");
        Assert.All(pages, page => Assert.Equal(spaceAfter, GapUnderTitle(page, border: true), 0.01));
    }

    /// <summary>
    ///     Proves that the title inside the box (group headings hidden) leaves exactly the <c>space-after</c> of its style
    ///     between the bottom of the title and the top of the first signer on the second, third, and fourth page of the
    ///     layer, whatever the signer gap of 14 (before the fix the pages after the first continuation page gave the larger
    ///     of the two for 0 and 6).
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(20)]
    public void Paginator_Paginate_TitleInsideTheBox_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage(double spaceAfter)
    {
        // Act
        var layout = Lay(spaceAfter, position: "inside");

        // Assert: pages 2, 3, and 4 of the layer, and any that follow, all leave the space after of the title style
        var pages = ContinuationPages(layout);
        Assert.True(pages.Count >= 3, $"{pages.Count} continuation pages");
        Assert.All(pages, page => Assert.Equal(spaceAfter, GapUnderTitle(page, border: false), 0.01));
    }

    /// <summary>
    ///     Proves the same with the group headings shown: the first continuation page used the larger of the
    ///     <c>space-after</c> of the title and the <c>space-before</c> of the heading (16 for the default heading style), the
    ///     pages after it the <c>space-after</c>; now the gap between the title and the heading is the <c>space-after</c> on
    ///     the second, third, and fourth page of the layer.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(20)]
    public void Paginator_Paginate_TitleInsideTheBoxWithHeadings_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage(double spaceAfter)
    {
        // Act
        var layout = Lay(spaceAfter, position: "inside", headings: true);

        // Assert
        var pages = ContinuationPages(layout);
        Assert.True(pages.Count >= 3, $"{pages.Count} continuation pages");
        Assert.All(pages, page => Assert.Equal(spaceAfter, GapUnderTitle(page, border: false), 0.01));
    }

    /// <summary>
    ///     Proves that the gap between two signers is still the signer gap on the continuation pages and that no signer is
    ///     lost: the fix changes only what stands under the title.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_TitleGap_KeepsTheSignerGapBetweenSignersAndAllSigners()
    {
        // Act
        var layout = Lay(6);

        // Assert
        var pages = ContinuationPages(layout);
        var names = pages.SelectMany(page => page.Items.OfType<PlacedText>().Where(text => text.Text.StartsWith("Name ", StringComparison.Ordinal))).ToList();
        Assert.Equal(60, names.Count + layout.Pages[0].Items.OfType<PlacedText>().Count(text => text.Text.StartsWith("Name ", StringComparison.Ordinal)));
        foreach (var page in pages)
        {
            var ys = page.Items.OfType<PlacedText>().Where(text => text.Text.StartsWith("Name ", StringComparison.Ordinal)).OrderBy(text => text.Bounds.Y).Select(text => text.Bounds.Y).ToList();
            var steps = ys.Zip(ys.Skip(1), (a, b) => b - a).Select(step => Math.Round(step, 2)).Distinct().ToList();
            Assert.Single(steps);
        }
    }

    /// <summary>
    ///     Proves that the layout is deterministic.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_TitleGap_IsDeterministic()
    {
        // Act
        var first = Lay(6);
        var second = Lay(6);

        // Assert
        Assert.Equal(
            first.Pages.Select(page => page.Items.OfType<PlacedText>().Select(text => (text.Text, text.Bounds.X, text.Bounds.Y)).ToList()),
            second.Pages.Select(page => page.Items.OfType<PlacedText>().Select(text => (text.Text, text.Bounds.X, text.Bounds.Y)).ToList()));
    }
}
