using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the title of a signatories layer on the pages that continue it (<see cref="Paginator"/>): the title of the
///     continued layer is the first text of every page after the layer's own page, whether or not group headings are shown
///     or repeated, it is decoration after the first of those pages (the structure has one title), and it takes its room, so
///     that no signer is dropped or pushed off a page. The block layouter, line breaker, theme, and fonts are documented
///     dependencies and are used for real.
/// </summary>
public class PaginatorSignatoryTitleTests
{
    /// <summary>
    ///     Lays out a cover whose signatories layer has a small box, so that the signers go on over the pages that follow it,
    ///     then a content part.
    /// </summary>
    /// <param name="signers">The number of signers of the group (named "Name 01" and so on).</param>
    /// <param name="layerKeys">More keys of the layer, written with a leading comma, or empty.</param>
    /// <param name="signatoryKeys">More keys of the <c>signatories</c> of the theme, as indented lines of the YAML.</param>
    /// <param name="boxHeight">The height of the box of the layer in points.</param>
    /// <param name="title">The title of the layer.</param>
    private static PageLayout LayCover(int signers, string layerKeys = "", string signatoryKeys = "", int boxHeight = 120, string title = "Approvals")
    {
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n  layout: stacked\n  rows: [\"{name}\", \"{signature-line:20ch}\"]\n" + signatoryKeys
            + "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: \"" + title + "\", box: {of: content, left: 0, right: 0, top: 0, height: " + boxHeight + "}" + layerKeys + "}\n",
            out var diagnostics);
        Assert.Empty(diagnostics);
        var people = Enumerable.Range(1, signers).Select(n => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Name {n:00}"))]));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test")).With("g", new MetaList(people));
        PartInput[] parts =
        [
            new("cover", 0, "cover", false, new Document([], [])) { Kind = PartKind.Cover },
            new("body", 1, null, false, Doc(Para("Body text."))) { Start = PartStart.Next, Restart = true }
        ];
        return Paginator.Paginate(parts, theme, FontLibrary.Default, metadata, false, null);
    }

    /// <summary>
    ///     Lists what a page draws of the document (content and decoration, not the running header and footer) from the top down.
    /// </summary>
    private static List<PlacedText> Drawn(Page page) =>
        [.. page.Items.OfType<PlacedText>().Where(text => text.Role is ItemRole.Content or ItemRole.Decoration).OrderBy(text => text.Bounds.Y)];

    /// <summary>
    ///     Lists the indexes of the pages between the cover and the body: the pages that continue the layer.
    /// </summary>
    private static IEnumerable<int> ContinuationPages(PageLayout layout) => Enumerable.Range(1, layout.PageCount - 2);

    /// <summary>
    ///     Proves the reproduction of the issue: with so many signers that the layer continues on three or more pages, every one of
    ///     those pages starts with the title marked as continued, the cover has the plain title, the body page has none, and
    ///     every signer is on exactly one page, in order.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_RepeatsTitleOnEveryContinuationPage()
    {
        // Act
        var layout = LayCover(60);

        // Assert: the cover, at least three continuation pages, and the body
        Assert.True(layout.PageCount >= 5, $"{layout.PageCount} pages");
        Assert.Equal("Approvals", Drawn(layout.Pages[0])[0].Text);
        Assert.All(ContinuationPages(layout), page => Assert.Equal("Approvals (continued)", Drawn(layout.Pages[page])[0].Text));
        Assert.All(ContinuationPages(layout), page => Assert.Single(Drawn(layout.Pages[page]), text => text.Text == "Approvals (continued)"));
        Assert.DoesNotContain(layout.Pages[^1].Items.OfType<PlacedText>(), text => text.Text.Contains("Approvals", StringComparison.Ordinal));
        Assert.Equal(
            Enumerable.Range(1, 60).Select(n => $"Name {n:00}"),
            layout.Pages.SelectMany(ContentOf).Select(text => text.Text).Where(text => text.StartsWith("Name", StringComparison.Ordinal)));
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the title of the layer is repeated whatever the group headings do: with the headings shown the title
    ///     comes first, then the repeated heading; with the headings not repeated the title still stands on every page;
    ///     and with the headings hidden the title is the only heading on the pages (and the only text that says continued).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_HeadingsShownOrHidden_TitleOnEveryContinuationPage()
    {
        // Act
        var shown = LayCover(60);
        var notRepeated = LayCover(60, signatoryKeys: "  repeat-headings: false\n");
        var hidden = LayCover(60, signatoryKeys: "  group-headings: false\n");
        var hiddenRepeated = LayCover(60, signatoryKeys: "  group-headings: false\n  repeat-headings: true\n");

        // Assert: shown, the title then the heading marked as continued
        Assert.All(ContinuationPages(shown), page => Assert.Equal(["Approvals (continued)", "Signers (continued)"], Drawn(shown.Pages[page]).Take(2).Select(text => text.Text)));

        // Assert: the title is on every page; with headings hidden it is the only place that says continued
        foreach (var layout in new[] { notRepeated, hidden, hiddenRepeated })
        {
            Assert.True(layout.PageCount >= 4, $"{layout.PageCount} pages");
            Assert.All(ContinuationPages(layout), page => Assert.Equal("Approvals (continued)", Drawn(layout.Pages[page])[0].Text));
            Assert.All(ContinuationPages(layout), page => Assert.Single(Drawn(layout.Pages[page]), text => text.Text == "Approvals (continued)"));
            Assert.Equal(60, layout.Pages.SelectMany(ContentOf).Count(text => text.Text.StartsWith("Name", StringComparison.Ordinal)));
        }

        // Assert: headings that are not repeated stand on the first continuation page only (the group continues there), and
        // hidden headings leave the title and then the signer, with no group heading and no other "continued" on any page
        Assert.All(ContinuationPages(notRepeated).Skip(1), page => Assert.DoesNotContain(Drawn(notRepeated.Pages[page]), text => text.Text.StartsWith("Signers", StringComparison.Ordinal)));
        foreach (var layout in new[] { hidden, hiddenRepeated })
        {
            Assert.All(ContinuationPages(layout), page => Assert.StartsWith("Name", Drawn(layout.Pages[page])[1].Text, StringComparison.Ordinal));
            Assert.All(ContinuationPages(layout), page => Assert.Single(Drawn(layout.Pages[page]), text => text.Text.Contains("continued", StringComparison.Ordinal)));
            Assert.DoesNotContain(layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()), text => text.Text.StartsWith("Signers", StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Proves that the title that the layer names for its continuation (<c>continuation-title</c>) is the one repeated on
    ///     every page, and that the marker of the theme, a marker that is turned off, and a layer without a title decide the
    ///     text otherwise.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_ContinuationTitleMarkerAndNoTitle_DecideTheRepeatedText()
    {
        // Act
        var named = LayCover(60, layerKeys: ", continuation-title: \"Approvals, more\"");
        var marked = LayCover(60, signatoryKeys: "  continued-marker: \"(cont.)\"\n");
        var plain = LayCover(60, signatoryKeys: "  continued-marker: \"\"\n");
        var untitled = LayCover(60, title: string.Empty);

        // Assert: the override and the marker of the theme are used on every continuation page
        Assert.All(ContinuationPages(named), page => Assert.Equal("Approvals, more", Drawn(named.Pages[page])[0].Text));
        Assert.All(ContinuationPages(marked), page => Assert.Equal("Approvals (cont.)", Drawn(marked.Pages[page])[0].Text));

        // Assert: without a marker the plain title stands on every continuation page, as it does on the first one
        Assert.All(ContinuationPages(plain), page => Assert.Equal("Approvals", Drawn(plain.Pages[page])[0].Text));

        // Assert: a layer with no title repeats nothing (the pages start with the heading)
        Assert.All(ContinuationPages(untitled), page => Assert.Equal("Signers (continued)", Drawn(untitled.Pages[page])[0].Text));
        Assert.DoesNotContain(untitled.Pages.SelectMany(page => page.Items.OfType<PlacedText>()), text => text.Text.Contains("Approvals", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that when the box of the layer holds nothing, the cover has no signers, the first continuation page has the
    ///     plain title (nothing was continued) and every page after it has the title marked as continued.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_NothingPlacedOnLayerPage_FirstPagePlainThenContinuedTitle()
    {
        // Act
        var layout = LayCover(60, boxHeight: 20);

        // Assert
        Assert.DoesNotContain(ContentOf(layout.Pages[0]), text => text.Text.StartsWith("Name", StringComparison.Ordinal));
        Assert.Equal("Approvals", Drawn(layout.Pages[1])[0].Text);
        Assert.All(ContinuationPages(layout).Skip(1), page => Assert.Equal("Approvals (continued)", Drawn(layout.Pages[page])[0].Text));
        Assert.True(layout.PageCount >= 4, $"{layout.PageCount} pages");
        Assert.Equal(60, layout.Pages.SelectMany(ContentOf).Count(text => text.Text.StartsWith("Name", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a layer that continues on one page only is unchanged: that page has the title marked as continued once,
    ///     and the title is not drawn twice.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_OneContinuationPage_HasTheContinuedTitleOnce()
    {
        // Act
        var layout = LayCover(5);

        // Assert
        Assert.Equal(3, layout.PageCount);
        Assert.Equal("Approvals (continued)", Drawn(layout.Pages[1])[0].Text);
        Assert.Single(layout.Pages.SelectMany(Drawn), text => text.Text == "Approvals (continued)");
        Assert.Equal(ItemRole.Content, Drawn(layout.Pages[1])[0].Role);
    }

    /// <summary>
    ///     Proves that the repeated title is decoration and takes its room: the title of the first continuation page is
    ///     tagged content (the structure has it once), the title of every later page is an artifact, no page draws below its
    ///     content area, and every signer appears once.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_RepeatedTitle_IsAnArtifactAndTakesItsRoom()
    {
        // Act
        var layout = LayCover(60);

        // Assert: tagged once, artifact on the pages after it
        var pages = ContinuationPages(layout).ToList();
        Assert.Equal(ItemRole.Content, Drawn(layout.Pages[pages[0]])[0].Role);
        Assert.All(pages.Skip(1), page => Assert.Equal(ItemRole.Decoration, Drawn(layout.Pages[page])[0].Role));
        Assert.Single(layout.Pages.SelectMany(ContentOf), text => text.Text == "Approvals (continued)");

        // Assert: everything stays in the content area (72 points from the page edge), and the title leaves room above the rows
        Assert.All(pages, page => Assert.All(Drawn(layout.Pages[page]), text => Assert.InRange(text.Bounds.Bottom, 72, 792 - 72 + 0.5)));
        Assert.All(pages, page => Assert.True(Drawn(layout.Pages[page])[1].Bounds.Y >= Drawn(layout.Pages[page])[0].Bounds.Bottom - 0.01));
        Assert.Equal(60, layout.Pages.SelectMany(ContentOf).Count(text => text.Text.StartsWith("Name", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that the output does not change between runs and that every page after the first continuation page has the
    ///     same title position (the title does not shift from page to page).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SignatoriesLayerRollover_RepeatedTitle_IsDeterministicAndAtTheSamePlaceOnEveryPage()
    {
        // Act
        var first = LayCover(60);
        var second = LayCover(60);

        // Assert
        Assert.Equal(first.PageCount, second.PageCount);
        Assert.Equal(
            first.Pages.SelectMany(Drawn).Select(text => (text.Text, text.Bounds)),
            second.Pages.SelectMany(Drawn).Select(text => (text.Text, text.Bounds)));
        var tops = ContinuationPages(first).Select(page => Drawn(first.Pages[page])[0].Bounds.Y).Distinct().ToList();
        Assert.Single(tops);
    }
}
