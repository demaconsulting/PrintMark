using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the box of a signatories layer on the pages that continue it (<see cref="Paginator"/> and
///     <see cref="PageLayerPainter"/>): the rows that do not fit the box continue at its width less its padding, at its left
///     edge plus the left padding, with the vertical padding taken out of the room of the page, inside the border that the
///     layer draws (or its <c>continuation-border</c>), with the repeated title inside the box or above it. The block
///     layouter, line breaker, theme, and fonts are documented dependencies and are used for real.
/// </summary>
public class PaginatorSignatoryContinuationBoxTests
{
    /// <summary>
    ///     The left and right of the box of the layer in the content frame, in points.
    /// </summary>
    private const double BoxLeft = 30;

    private const double BoxRight = 50;

    private const double Padding = 16;

    /// <summary>
    ///     The width of the content frame of the page templates of the tests (a letter page with 72-point margins).
    /// </summary>
    private const double FrameWidth = 468;

    private const string BorderKey = "border: {color: \"#cc0000\", width: 2}";

    private static readonly string[] Names = ["Name", "Signature", "Date"];

    /// <summary>
    ///     Lays out a cover whose signatories layer is boxed (left 30, right 50, bottom 0, the height of its signers), padded,
    ///     and bordered, so that its signers go on over the pages that follow it, then a content part.
    /// </summary>
    /// <param name="signers">The number of signers of the group (named "Name 01" and so on).</param>
    /// <param name="layerKeys">The keys of the layer after its kind (a leading comma is added), replacing the defaults when it gives the same key.</param>
    /// <param name="boxKeys">The keys of the box of the layer, without the braces.</param>
    /// <param name="templates">More page templates, as indented lines of the YAML.</param>
    /// <param name="margins">The margins of the default template, without the braces.</param>
    /// <param name="signatoryKeys">More keys of the <c>signatories</c> of the theme, as indented lines of the YAML.</param>
    /// <param name="title">The title of the layer.</param>
    /// <param name="padding">The padding of the layer in points, or <see langword="null"/> for none.</param>
    /// <param name="border">The border key of the layer, or <see langword="null"/> for none.</param>
    /// <param name="diagnostics">Receives the problems of reading the theme.</param>
    private static (PageLayout Layout, Theme Theme) Lay(
        int signers,
        string layerKeys = "",
        string boxKeys = "of: content, left: 30, right: 50, bottom: 0, height: auto",
        string templates = "",
        string margins = "top: 72, bottom: 72, left: 72, right: 72",
        string signatoryKeys = "",
        string title = "Approvals",
        double? padding = Padding,
        string? border = BorderKey,
        List<Diagnostic>? diagnostics = null)
    {
        var paddingKey = padding is { } value ? $", padding: [{value}, {value}]" : string.Empty;
        var borderKey = border is null ? string.Empty : ", " + border;
        var theme = TableTestSupport.BindTheme(
            "signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n  layout: stacked\n  rows: [\"{name}\", \"{signature-line:20ch}\"]\n" + signatoryKeys
            + "page-templates:\n  default:\n    size: letter\n    margins: {" + margins + "}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: \"" + title + "\", box: {" + boxKeys + "}" + paddingKey + borderKey
            + (layerKeys.Length == 0 ? string.Empty : ", " + layerKeys) + "}\n"
            + templates,
            out var found);
        diagnostics?.AddRange(found);
        var people = Enumerable.Range(1, signers).Select(n => (MetaValue)new MetaMap(
        [
            new KeyValuePair<string, MetaValue>("name", new MetaScalar($"Name {n:00}")),
            new KeyValuePair<string, MetaValue>("role", new MetaScalar($"Role {n:00}"))
        ]));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test")).With("g", new MetaList(people));
        PartInput[] parts =
        [
            new("cover", 0, "cover", false, new Document([], [])) { Kind = PartKind.Cover },
            new("body", 1, null, false, Doc(Para("Body text."))) { Start = PartStart.Next, Restart = true }
        ];
        return (Paginator.Paginate(parts, theme, FontLibrary.Default, metadata, false, null), theme);
    }

    /// <summary>
    ///     Lists the indexes of the pages between the cover and the body: the pages that continue the layer.
    /// </summary>
    private static List<int> ContinuationPages(PageLayout layout) => [.. Enumerable.Range(1, layout.PageCount - 2)];

    /// <summary>
    ///     Lists the texts of the document that a page draws (content and decoration, not the running furniture), from the top down.
    /// </summary>
    private static List<PlacedText> Drawn(Page page) =>
        [.. page.Items.OfType<PlacedText>().Where(text => text.Role is ItemRole.Content or ItemRole.Decoration).OrderBy(text => text.Bounds.Y)];

    /// <summary>
    ///     Lists the texts of the signers (not the title or the headings) that a page draws, from the top down.
    /// </summary>
    private static List<PlacedText> Signers(Page page) =>
        [.. Drawn(page).Where(text => text.Text.StartsWith("Name ", StringComparison.Ordinal))];

    /// <summary>
    ///     Lists the borders (stroked shapes) that a page draws.
    /// </summary>
    private static List<PlacedShape> Borders(Page page) => [.. page.Items.OfType<PlacedShape>().Where(shape => shape.Stroke is not null)];

    /// <summary>
    ///     Gets the content frame of the default template on a side.
    /// </summary>
    private static PageFrame FrameOf(Theme theme, PageSide side)
    {
        var template = theme.Templates["default"];
        return template.Margins.Frame(template.Geometry, side);
    }

    /// <summary>
    ///     Proves the reproduction of the issue with the stacked layout: the signers stand at the same left edge on the layer's
    ///     own page and on every continuation page, which is the left edge of the box plus its padding (before the fix the
    ///     continuation pages started at the content frame, the padding to the left).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_StackedLayerContinuation_SignersStandAtTheSameXOnEveryPage()
    {
        // Act
        var (layout, _) = Lay(60);

        // Assert: the layer page and at least two continuation pages
        Assert.True(layout.PageCount >= 4, $"{layout.PageCount} pages");
        var expected = 72 + BoxLeft + Padding;
        Assert.NotEmpty(Signers(layout.Pages[0]));
        foreach (var page in new[] { 0 }.Concat(ContinuationPages(layout)))
        {
            Assert.NotEmpty(Signers(layout.Pages[page]));
            Assert.All(Signers(layout.Pages[page]), text => Assert.Equal(expected, text.Bounds.X, 0.01));
        }

        // Assert: the lines to sign on start at the same place and are as long on every page
        var starts = new[] { 0 }.Concat(ContinuationPages(layout)).Select(page => layout.Pages[page].Items.OfType<PlacedRule>().Select(rule => Math.Round(rule.Bounds.X, 2)).Distinct().ToList());
        Assert.All(starts, xs => Assert.Equal(starts.First(), xs));
        Assert.Equal(60, layout.Pages.SelectMany(page => Signers(page)).Count());
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the table layout keeps the columns of the layer's own page: the columns start at the same x and have the
    ///     same widths on every continuation page, because the rows are laid out at the width of the box less the padding and
    ///     not at the width of the content frame (before the fix the columns were wider and started further left).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_TableLayerContinuation_ColumnsHaveTheSameXAndWidthsOnEveryPage()
    {
        // Act
        var (layout, _) = Lay(80, layerKeys: "layout: table, columns: [name, signature, date]");

        // Assert: the headers of the columns on each page
        Assert.True(layout.PageCount >= 4, $"{layout.PageCount} pages");
        List<double> Columns(int page) =>
        [.. Names.Select(name => Drawn(layout.Pages[page]).First(text => text.Text == name).Bounds.X)];

        var first = Columns(0);
        Assert.InRange(first[0], 72 + BoxLeft + Padding, 72 + BoxLeft + Padding + 12);
        foreach (var page in ContinuationPages(layout))
        {
            var columns = Columns(page);
            Assert.Equal(first.Count, columns.Count);
            for (var i = 0; i < first.Count; i++)
            {
                Assert.Equal(first[i], columns[i], 0.01);
            }

            // The lines to sign on (the signature and date cells) are as wide as on the layer's page
            Assert.Equal(
                layout.Pages[0].Items.OfType<PlacedRule>().Select(rule => Math.Round(rule.Bounds.Width, 1)).Distinct().Order(),
                layout.Pages[page].Items.OfType<PlacedRule>().Select(rule => Math.Round(rule.Bounds.Width, 1)).Distinct().Order());
        }

        // Assert: nothing is wider than the inner width of the box
        var innerRight = 72 + BoxLeft + (FrameWidth - BoxLeft - BoxRight) - Padding;
        Assert.All(layout.Pages.Skip(1).Take(layout.PageCount - 2), page => Assert.All(page.Items.OfType<PlacedRule>(), rule => Assert.True(rule.Bounds.Right <= innerRight + 0.5, $"{rule.Bounds.Right} > {innerRight}")));
        Assert.Equal(80, layout.Pages.SelectMany(page => Signers(page)).Count());
    }

    /// <summary>
    ///     Proves that the border of the layer is drawn on every page of the layer, around the rows that the page carries: at the
    ///     box's left edge and width, as high as its rows plus the vertical padding, and shorter on the last page, which
    ///     carries fewer signers.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_BorderedLayerContinuation_DrawsTheBorderAroundTheRowsOfEachPage()
    {
        // Act: 55 signers, so that the last continuation page carries fewer rows than the first
        var (layout, _) = Lay(55);

        // Assert: one border on the layer's page and one on every continuation page, none on the body page
        var pages = ContinuationPages(layout);
        Assert.True(pages.Count >= 2, $"{pages.Count} continuation pages");
        Assert.Single(Borders(layout.Pages[0]));
        Assert.All(pages, page => Assert.Single(Borders(layout.Pages[page])));
        Assert.Empty(Borders(layout.Pages[^1]));

        // Assert: the box of the layer in x, and the color and width of the layer's border, on every page
        var boxWidth = FrameWidth - BoxLeft - BoxRight;
        foreach (var page in pages)
        {
            var border = Borders(layout.Pages[page]).Single();
            Assert.Equal(72 + BoxLeft, border.Bounds.X, 0.01);
            Assert.Equal(boxWidth, border.Bounds.Width, 0.01);
            Assert.Equal(2, border.StrokeWidth, 0.001);
            Assert.Equal(Borders(layout.Pages[0]).Single().Stroke, border.Stroke);
            Assert.Equal(72, border.Bounds.Y, 0.01);

            // The rows, with the padding above and below them, are inside the border and fill it
            var drawn = Drawn(layout.Pages[page]);
            Assert.True(drawn[0].Bounds.Y >= border.Bounds.Y + Padding - 0.01, $"{drawn[0].Bounds.Y} vs {border.Bounds.Y}");
            Assert.True(drawn[^1].Bounds.Bottom <= border.Bounds.Bottom - Padding + 0.01, $"{drawn[^1].Bounds.Bottom} vs {border.Bounds.Bottom}");
            Assert.True(border.Bounds.Bottom - Padding - drawn[^1].Bounds.Bottom < 40, "the border is as high as the rows it surrounds, not as the page");
            Assert.True(border.Bounds.Bottom <= 720 + 0.01, "the border stays in the content area");
        }

        Assert.True(Borders(layout.Pages[pages[^1]]).Single().Bounds.Height < Borders(layout.Pages[pages[0]]).Single().Bounds.Height, "the last page carries fewer rows");
    }

    /// <summary>
    ///     Proves <c>continuation-border</c>: absent it inherits the border of the layer; <c>none</c> removes the border from the
    ///     continuation pages and keeps the layer's own; a map gives its own color and width; a layer without a border has
    ///     none on the continuation pages and may still give one.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContinuationBorder_InheritsNoneOrOwnColorAndWidth()
    {
        // Act
        var inherited = Lay(60).Layout;
        var none = Lay(60, layerKeys: "continuation-border: none").Layout;
        var own = Lay(60, layerKeys: "continuation-border: {color: \"#0000cc\", width: 0.5}").Layout;
        var ownDefaults = Lay(60, layerKeys: "continuation-border: {color: \"#0000cc\"}").Layout;
        var plain = Lay(60, border: null).Layout;
        var onlyContinued = Lay(60, border: null, layerKeys: "continuation-border: {color: \"#0000cc\", width: 1}").Layout;

        // Assert: inherited, the same color and width as the layer
        var layerBorder = Borders(inherited.Pages[0]).Single();
        Assert.All(ContinuationPages(inherited), page => Assert.Equal((layerBorder.Stroke, layerBorder.StrokeWidth), (Borders(inherited.Pages[page]).Single().Stroke, Borders(inherited.Pages[page]).Single().StrokeWidth)));

        // Assert: none turns it off on the continuation pages only
        Assert.Single(Borders(none.Pages[0]));
        Assert.All(ContinuationPages(none), page => Assert.Empty(Borders(none.Pages[page])));
        Assert.Equal(60, none.Pages.SelectMany(page => Signers(page)).Count());

        // Assert: its own color and width, the layer's own page unchanged
        Assert.Equal((layerBorder.Stroke, layerBorder.StrokeWidth), (Borders(own.Pages[0]).Single().Stroke, Borders(own.Pages[0]).Single().StrokeWidth));
        Assert.All(ContinuationPages(own), page => Assert.Equal((new Rgb(0, 0, 204), 0.5), (Borders(own.Pages[page]).Single().Stroke!.Value, Borders(own.Pages[page]).Single().StrokeWidth)));
        Assert.All(ContinuationPages(ownDefaults), page => Assert.Equal(0.75, Borders(ownDefaults.Pages[page]).Single().StrokeWidth, 0.001));

        // Assert: no border on the layer and none given is none on every page; a border of the continuation pages alone is drawn there only
        Assert.All(plain.Pages, page => Assert.Empty(Borders(page)));
        Assert.Empty(Borders(onlyContinued.Pages[0]));
        Assert.All(ContinuationPages(onlyContinued), page => Assert.Single(Borders(onlyContinued.Pages[page])));
    }

    /// <summary>
    ///     Proves that the border follows the layer: a layer that is drawn over the content has its continuation border over
    ///     the content too, with its opacity, and a layer drawn under it has the border under.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContinuationBorder_FollowsTheLayerPositionAndOpacity()
    {
        // Act
        var under = Lay(60).Layout;
        var over = Lay(60, layerKeys: "z: over, opacity: 0.5").Layout;

        // Assert
        Assert.All(ContinuationPages(under), page => Assert.Equal((false, 1.0), (Borders(under.Pages[page]).Single().Over, Borders(under.Pages[page]).Single().Opacity)));
        Assert.All(ContinuationPages(over), page => Assert.Equal((true, 0.5), (Borders(over.Pages[page]).Single().Over, Borders(over.Pages[page]).Single().Opacity)));
    }

    /// <summary>
    ///     Proves <c>continuation-title-position</c>: <c>inside</c> (the default) draws the repeated title as the first row of
    ///     the box, under the top padding; <c>above</c> draws it above the border, at the left edge of the box, with the rows
    ///     and the border below it and nothing drawn twice.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContinuationTitlePosition_InsideOrAboveTheBox()
    {
        // Act
        var inside = Lay(60).Layout;
        var explicitInside = Lay(60, layerKeys: "continuation-title-position: inside").Layout;
        var above = Lay(60, layerKeys: "continuation-title-position: above").Layout;

        // Assert: inside is the default; the title is the first row of the box
        Assert.Equal(
            ContinuationPages(inside).Select(page => Drawn(inside.Pages[page]).Select(text => (text.Text, text.Bounds.X, text.Bounds.Y))),
            ContinuationPages(explicitInside).Select(page => Drawn(explicitInside.Pages[page]).Select(text => (text.Text, text.Bounds.X, text.Bounds.Y))));
        foreach (var page in ContinuationPages(inside))
        {
            var border = Borders(inside.Pages[page]).Single();
            var title = Drawn(inside.Pages[page])[0];
            Assert.Equal("Approvals (continued)", title.Text);
            Assert.Equal(72 + BoxLeft + Padding, title.Bounds.X, 0.01);
            Assert.True(title.Bounds.Y >= border.Bounds.Y + Padding - 0.01);
        }

        // Assert: above, the title is outside the border, at the box's left edge, and the border starts below it
        foreach (var page in ContinuationPages(above))
        {
            var border = Borders(above.Pages[page]).Single();
            var drawn = Drawn(above.Pages[page]);
            Assert.Equal("Approvals (continued)", drawn[0].Text);
            Assert.Single(drawn, text => text.Text == "Approvals (continued)");
            Assert.Equal(72 + BoxLeft, drawn[0].Bounds.X, 0.01);
            Assert.True(drawn[0].Bounds.Bottom <= border.Bounds.Y + 0.01, $"{drawn[0].Bounds.Bottom} vs {border.Bounds.Y}");
            Assert.All(Signers(above.Pages[page]), text => Assert.Equal(72 + BoxLeft + Padding, text.Bounds.X, 0.01));
            Assert.True(Signers(above.Pages[page])[0].Bounds.Y >= border.Bounds.Y + Padding - 0.01);
            Assert.True(border.Bounds.Bottom <= 720 + 0.01);
        }

        Assert.Equal(60, above.Pages.SelectMany(page => Signers(page)).Count());
        Assert.Equal(60, inside.Pages.SelectMany(page => Signers(page)).Count());
    }

    /// <summary>
    ///     Proves that the title above the box is the title of the layer: with a layer that continues with no <c>continuation-title</c>
    ///     of its own the first continuation page, and with an empty <c>continuation-title</c> a page with no title at all,
    ///     the box then starts at the top of the page whichever position is chosen.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_ContinuationTitlePositionAbove_WithoutTitle_StartsTheBoxAtTheTop()
    {
        // Act
        var untitled = Lay(60, layerKeys: "continuation-title-position: above, continuation-title: \"\"", title: string.Empty).Layout;

        // Assert
        Assert.All(ContinuationPages(untitled), page =>
        {
            Assert.Equal(72, Borders(untitled.Pages[page]).Single().Bounds.Y, 0.01);
            Assert.DoesNotContain(Drawn(untitled.Pages[page]), text => text.Text.Contains("Approvals", StringComparison.Ordinal));
        });
    }

    /// <summary>
    ///     Proves that the vertical padding comes out of the room of a continuation page: with padding the pages carry fewer
    ///     signers than without it, the rows of every page stay inside the content area with the padding above and below,
    ///     and no signer is lost.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LayerContinuation_VerticalPaddingReducesTheRoomOfThePage()
    {
        // Act
        var plain = Lay(60, padding: null, border: null).Layout;
        var padded = Lay(60, padding: 60).Layout;

        // Assert: fewer signers on a full page, so more pages
        var plainPages = ContinuationPages(plain);
        var paddedPages = ContinuationPages(padded);
        Assert.True(Signers(padded.Pages[paddedPages[0]]).Count < Signers(plain.Pages[plainPages[0]]).Count);
        Assert.True(paddedPages.Count > plainPages.Count);
        Assert.Equal(60, padded.Pages.SelectMany(page => Signers(page)).Count());

        // Assert: everything, with the padding, is inside the content area (72 to 720)
        foreach (var page in paddedPages)
        {
            var border = Borders(padded.Pages[page]).Single();
            Assert.True(border.Bounds.Y >= 72 - 0.01 && border.Bounds.Bottom <= 720 + 0.01, $"{border.Bounds.Y}..{border.Bounds.Bottom}");
            Assert.True(Drawn(padded.Pages[page])[0].Bounds.Y >= 72 + 60 - 0.01);
            Assert.True(Drawn(padded.Pages[page])[^1].Bounds.Bottom <= 720 - 60 + 0.01);
        }
    }

    /// <summary>
    ///     Proves that a layer without padding or border whose box is the content frame continues as before: the signers stand
    ///     at the left edge of the content frame, as wide as the frame, and no border is drawn.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LayerContinuation_NoPaddingNoBorderBoxIsTheFrame_IsUnchanged()
    {
        // Act
        var (layout, _) = Lay(60, boxKeys: "of: content, left: 0, right: 0, bottom: 0, height: auto", padding: null, border: null);

        // Assert
        Assert.True(layout.PageCount >= 4, $"{layout.PageCount} pages");
        foreach (var page in new[] { 0 }.Concat(ContinuationPages(layout)))
        {
            Assert.All(Signers(layout.Pages[page]), text => Assert.Equal(72, text.Bounds.X, 0.01));
            Assert.Empty(Borders(layout.Pages[page]));
        }

        Assert.Equal(60, layout.Pages.SelectMany(page => Signers(page)).Count());
        Assert.Equal(72, Drawn(layout.Pages[1])[0].Bounds.Y, 0.5);
    }

    /// <summary>
    ///     Proves that the continuation pages use the content frame of their own side: with mirrored margins the box of the
    ///     layer is at another x on a verso page than on a recto page, and the signers and the border follow it.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LayerContinuation_VersoPageUsesTheVersoFrame()
    {
        // Act
        var (layout, theme) = Lay(60, margins: "top: 72, bottom: 72, left: 90, right: 54, gutter: 0, mirror: true");

        // Assert: the cover is recto (page 1), the first continuation page is verso, the next recto again
        var recto = FrameOf(theme, PageSide.Recto);
        var verso = FrameOf(theme, PageSide.Verso);
        Assert.NotEqual(recto.X, verso.X);
        var pages = ContinuationPages(layout);
        Assert.True(pages.Count >= 2, $"{pages.Count} continuation pages");
        foreach (var page in new[] { 0 }.Concat(pages))
        {
            var frame = layout.Pages[page].Identity!.Side == PageSide.Verso ? verso : recto;
            Assert.All(Signers(layout.Pages[page]), text => Assert.Equal(frame.X + BoxLeft + Padding, text.Bounds.X, 0.01));
            if (page > 0)
            {
                Assert.Equal(frame.X + BoxLeft, Borders(layout.Pages[page]).Single().Bounds.X, 0.01);
            }
        }

        Assert.Contains(pages, page => layout.Pages[page].Identity!.Side == PageSide.Verso);
        Assert.Contains(pages, page => layout.Pages[page].Identity!.Side == PageSide.Recto);
    }

    /// <summary>
    ///     Proves that a continuation template that leaves no room for a signer in the box of the layer is reported (PM0032) and
    ///     the signers continue at the width of the content frame, without the padding and border, so that none is dropped.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LayerContinuation_BoxWithoutRoomOnTheContinuationTemplate_ReportsAndFallsBack()
    {
        // Act: the continuation template has a content frame of 112 points, so the box (30 + 50 less) has no room inside its padding
        var (layout, _) = Lay(
            60,
            layerKeys: "continuation-template: tiny",
            templates: "  tiny:\n    inherits: default\n    margins: {top: 72, bottom: 72, left: 250, right: 250}\n");

        // Assert
        Assert.Contains(layout.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem && d.Severity == DiagnosticSeverity.Error && d.Message.Contains("has no room", StringComparison.Ordinal));
        Assert.Equal(60, layout.Pages.SelectMany(page => Signers(page)).Count());
        Assert.All(ContinuationPages(layout), page => Assert.Empty(Borders(layout.Pages[page])));
    }

    /// <summary>
    ///     Proves that the box of a layer on a continuation page is resolved against the frame of the side of the page: the left
    ///     edge and width of the box in the content frame (and in the page), on a recto and on a verso page.
    /// </summary>
    [Fact]
    public void PageLayerPainter_ContinuationBox_ResolvesTheBoxOnTheSideOfThePage()
    {
        // Arrange
        var (_, theme) = Lay(1, margins: "top: 72, bottom: 72, left: 90, right: 54, gutter: 0, mirror: true");
        var layer = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single();
        var continuation = theme.Templates["default"];
        var onPage = layer with { Box = new EdgeBox(BoxReference.Page, Length.Points(10), Length.Points(20), null, null, null, null) };

        // Act
        var recto = PageLayerPainter.ContinuationBox(layer, continuation, PageSide.Recto, 11);
        var verso = PageLayerPainter.ContinuationBox(layer, continuation, PageSide.Verso, 11);
        var page = PageLayerPainter.ContinuationBox(onPage, continuation, PageSide.Verso, 11);

        // Assert: in the content frame of the side
        Assert.Equal((FrameOf(theme, PageSide.Recto).X + BoxLeft, FrameOf(theme, PageSide.Recto).Width - BoxLeft - BoxRight), (recto.X, recto.Width));
        Assert.Equal((FrameOf(theme, PageSide.Verso).X + BoxLeft, FrameOf(theme, PageSide.Verso).Width - BoxLeft - BoxRight), (verso.X, verso.Width));
        Assert.NotEqual(recto.X, verso.X);

        // Assert: in the page, whatever the margins are
        Assert.Equal((10, 612 - 10 - 20), (page.X, page.Width));
    }

    /// <summary>
    ///     Proves the border of the continuation pages that a layer gives: its own <c>continuation-border</c> when it has one
    ///     (none when its color is unset), else the border of the layer, and none for a width of zero or no color.
    /// </summary>
    [Fact]
    public void PageLayerPainter_ContinuationBorderOf_OwnElseTheBorderOfTheLayer_NoneForNoColorOrWidth()
    {
        // Arrange
        var (_, theme) = Lay(1);
        var layer = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single();

        // Act / Assert
        Assert.Equal((new Rgb(204, 0, 0), 2), PageLayerPainter.ContinuationBorderOf(layer));
        Assert.Equal((new Rgb(0, 0, 204), 0.5), PageLayerPainter.ContinuationBorderOf(layer with { ContinuationBorder = new ContinuationBorder(new Rgb(0, 0, 204), 0.5) }));
        Assert.Null(PageLayerPainter.ContinuationBorderOf(layer with { ContinuationBorder = new ContinuationBorder(null, 1) }));
        Assert.Null(PageLayerPainter.ContinuationBorderOf(layer with { ContinuationBorder = new ContinuationBorder(new Rgb(0, 0, 204), 0) }));
        Assert.Null(PageLayerPainter.ContinuationBorderOf(layer with { BorderColor = null }));
        Assert.Null(PageLayerPainter.ContinuationBorderOf(layer with { BorderWidth = 0 }));
        Assert.Equal((new Rgb(0, 0, 204), 1), PageLayerPainter.ContinuationBorderOf(layer with { BorderColor = null, ContinuationBorder = new ContinuationBorder(new Rgb(0, 0, 204), 1) }));
    }

    /// <summary>
    ///     Proves that the output does not change between runs.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LayerContinuation_IsDeterministic()
    {
        // Act
        var first = Lay(60, layerKeys: "continuation-title-position: above").Layout;
        var second = Lay(60, layerKeys: "continuation-title-position: above").Layout;

        // Assert
        Assert.Equal(first.PageCount, second.PageCount);
        Assert.Equal(
            first.Pages.Select(page => page.Items.Select(item => item.Bounds)),
            second.Pages.Select(page => page.Items.Select(item => item.Bounds)));
    }
}
