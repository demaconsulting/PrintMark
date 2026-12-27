using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the PageTemplate unit: the content frame that the margins leave, mirrored margins, the choice of
///     the header and footer row for a page, the layers of a page master, heading numbers, and the defaults. The values
///     are built by hand so that the tests do not depend on the theme file binder.
/// </summary>
public class PageTemplateTests
{
    /// <summary>
    ///     The size of the test page, in points.
    /// </summary>
    private static readonly PageGeometry Page = new(600, 800);

    /// <summary>
    ///     Creates a row of one left cell so that rows can be told apart by their text.
    /// </summary>
    /// <param name="text">The text of the left cell.</param>
    /// <returns>The row.</returns>
    private static SlotRow Row(string text) => new(new SlotCell([text], null), null, null);

    /// <summary>
    ///     Creates the margins of a page master in points.
    /// </summary>
    /// <param name="top">The top margin.</param>
    /// <param name="right">The right (outside) margin.</param>
    /// <param name="bottom">The bottom margin.</param>
    /// <param name="left">The left (inside) margin.</param>
    /// <param name="gutter">The gutter.</param>
    /// <param name="mirror">Whether inside and outside swap on verso pages.</param>
    /// <returns>The margins.</returns>
    private static Margins Points(double top, double right, double bottom, double left, double gutter = 0, bool mirror = false) =>
        new(Length.Points(top), Length.Points(right), Length.Points(bottom), Length.Points(left), Length.Points(gutter), mirror);

    /// <summary>
    ///     Proves that the frame is the page less the margins, with the gutter added to the left margin, and that it is the
    ///     same on both sides of a leaf when the margins are not mirrored.
    /// </summary>
    [Fact]
    public void PageTemplate_Frame_PlainMargins_IsPageMinusMarginsOnEverySide()
    {
        // Arrange
        var margins = Points(50, 40, 60, 30, 10);

        // Act
        var recto = margins.Frame(Page, PageSide.Recto);
        var verso = margins.Frame(Page, PageSide.Verso);

        // Assert: left 30 + gutter 10, right 40; top 50, bottom 60
        Assert.Equal(new PageFrame(40, 50, 520, 690), recto);
        Assert.Equal(recto, verso);
    }

    /// <summary>
    ///     Proves that margins written as percentages are taken of the page width (left, right, gutter) and the page height
    ///     (top, bottom).
    /// </summary>
    [Fact]
    public void PageTemplate_Frame_PercentMargins_AreTakenOfThePage()
    {
        // Arrange: 10% of the width is 60, 5% of the height is 40, 10% of the height is 80
        var margins = new Margins(
            new Length(5, LengthUnit.Percent),
            new Length(10, LengthUnit.Percent),
            new Length(10, LengthUnit.Percent),
            new Length(10, LengthUnit.Percent),
            Length.Zero,
            false);

        // Act
        var frame = margins.Frame(Page, PageSide.Recto);

        // Assert
        Assert.Equal(new PageFrame(60, 40, 480, 680), frame);
    }

    /// <summary>
    ///     Proves that margins in millimeters and inches are converted to points.
    /// </summary>
    [Fact]
    public void PageTemplate_Frame_PhysicalUnits_AreConvertedToPoints()
    {
        // Arrange: one inch on the left, 25.4 mm at the top, nothing elsewhere
        var margins = new Margins(
            new Length(25.4, LengthUnit.Millimeter),
            Length.Zero,
            Length.Zero,
            new Length(1, LengthUnit.Inch),
            Length.Zero,
            false);

        // Act
        var frame = margins.Frame(Page, PageSide.Recto);

        // Assert
        Assert.Equal(72, frame.X, 0.001);
        Assert.Equal(72, frame.Y, 0.001);
        Assert.Equal(528, frame.Width, 0.001);
        Assert.Equal(728, frame.Height, 0.001);
    }

    /// <summary>
    ///     Proves that margins that are larger than the page leave a frame of no size and not a negative one.
    /// </summary>
    [Fact]
    public void PageTemplate_Frame_MarginsLargerThanPage_LeaveEmptyFrame()
    {
        // Arrange
        var margins = Points(500, 400, 500, 400);

        // Act
        var frame = margins.Frame(Page, PageSide.Recto);

        // Assert
        Assert.Equal(0, frame.Width);
        Assert.Equal(0, frame.Height);
    }

    /// <summary>
    ///     Proves that with mirrored margins the inside (left margin plus gutter) is on the left of a recto page and on the
    ///     right of a verso page, and that the frame keeps its width.
    /// </summary>
    [Fact]
    public void PageTemplate_Frame_MirroredMargins_ShiftFrameOnVersoAndKeepWidth()
    {
        // Arrange: inside 72 + gutter 18 = 90, outside 36
        var margins = Points(72, 36, 72, 72, 18, true);

        // Act
        var recto = margins.Frame(Page, PageSide.Recto);
        var verso = margins.Frame(Page, PageSide.Verso);

        // Assert
        Assert.Equal(90, recto.X);
        Assert.Equal(36, verso.X);
        Assert.Equal(600 - 90 - 36, recto.Width);
        Assert.Equal(recto.Width, verso.Width);
        Assert.Equal(recto.Y, verso.Y);
        Assert.Equal(recto.Height, verso.Height);
    }

    /// <summary>
    ///     Proves that the row for a page follows its side: the odd row for a recto page and the even row for a verso page,
    ///     for every page that is not the first of a part.
    /// </summary>
    [Fact]
    public void PageTemplate_RowFor_BodyPages_FollowTheSide()
    {
        // Arrange
        var slots = new SlotSet(null, null, Row("odd"), Row("even"), null, false);

        // Act / Assert: a blank page that a start rule inserted is chosen like a body page
        Assert.Same(slots.Odd, slots.RowFor(PageSide.Recto, PageRole.Body));
        Assert.Same(slots.Even, slots.RowFor(PageSide.Verso, PageRole.Body));
        Assert.Same(slots.Odd, slots.RowFor(PageSide.Recto, PageRole.Blank));
        Assert.Same(slots.Even, slots.RowFor(PageSide.Verso, PageRole.Blank));
    }

    /// <summary>
    ///     Proves that a row of its own for the first page of a part is used on first pages of both sides and on no other
    ///     page.
    /// </summary>
    [Fact]
    public void PageTemplate_RowFor_FirstRow_IsUsedOnFirstPagesOnly()
    {
        // Arrange
        var slots = new SlotSet(null, null, Row("odd"), Row("even"), Row("first"), false);

        // Act / Assert
        Assert.Same(slots.First, slots.RowFor(PageSide.Recto, PageRole.First));
        Assert.Same(slots.First, slots.RowFor(PageSide.Verso, PageRole.First));
        Assert.Same(slots.Odd, slots.RowFor(PageSide.Recto, PageRole.Body));
        Assert.Same(slots.Even, slots.RowFor(PageSide.Verso, PageRole.Body));
    }

    /// <summary>
    ///     Proves that a first page without a row of its own uses the odd row on a recto page and the even row on a verso
    ///     page.
    /// </summary>
    [Fact]
    public void PageTemplate_RowFor_FirstWithoutOwnRow_FallsBackToTheSideRow()
    {
        // Arrange
        var slots = new SlotSet(null, null, Row("odd"), Row("even"), null, false);

        // Act / Assert
        Assert.Same(slots.Odd, slots.RowFor(PageSide.Recto, PageRole.First));
        Assert.Same(slots.Even, slots.RowFor(PageSide.Verso, PageRole.First));
    }

    /// <summary>
    ///     Proves that suppressing the first page removes the row of first pages of both sides and leaves the other pages
    ///     alone.
    /// </summary>
    [Fact]
    public void PageTemplate_RowFor_SuppressedFirst_HasNoRowOnFirstPagesOnly()
    {
        // Arrange
        var slots = new SlotSet(null, null, Row("odd"), Row("even"), null, true);

        // Act / Assert
        Assert.Null(slots.RowFor(PageSide.Recto, PageRole.First));
        Assert.Null(slots.RowFor(PageSide.Verso, PageRole.First));
        Assert.Same(slots.Odd, slots.RowFor(PageSide.Recto, PageRole.Body));
        Assert.Same(slots.Even, slots.RowFor(PageSide.Verso, PageRole.Body));
    }

    /// <summary>
    ///     Proves that a side without a row has no row at all and does not borrow the row of the other side.
    /// </summary>
    [Fact]
    public void PageTemplate_RowFor_SideWithoutRow_ReturnsNull()
    {
        // Arrange
        var slots = new SlotSet(null, null, null, Row("even"), null, false);

        // Act / Assert
        Assert.Null(slots.RowFor(PageSide.Recto, PageRole.Body));
        Assert.Same(slots.Even, slots.RowFor(PageSide.Verso, PageRole.Body));
    }

    /// <summary>
    ///     Proves that a page master carries its name, size, margins, content placement, header and footer with left,
    ///     center, and right cells, a style, a rule, a badge, and the distances of the header and footer from the edges.
    /// </summary>
    [Fact]
    public void PageTemplate_Master_CarriesGeometrySlotsAndFurniture()
    {
        // Arrange
        var rule = new RuleSpec(RuleLineStyle.Double, new Rgb(10, 20, 30), 4, 1);
        var badge = new CellBox(new Rgb(1, 2, 3), new Insets(2, 4, 2, 4), 30, null, 14, 3);
        var header = new SlotSet(
            "furniture",
            rule,
            new SlotRow(new SlotCell(["{title}", "{version}"], null), new SlotCell(["{section}"], "small", badge), new SlotCell(["{date}"], null, null, rule)),
            null,
            null,
            false);
        var margins = Points(72, 72, 72, 72);

        // Act
        var template = new PageTemplate("body", Page, margins, new ContentSpec(ContentValign.Top), header, null, "body", 30, 36, []);

        // Assert
        Assert.Equal("body", template.Name);
        Assert.Equal(new PageGeometry(600, 800), template.Geometry);
        Assert.Equal(margins, template.Margins);
        Assert.False(template.Content.None);
        Assert.Null(template.Footer);
        Assert.Equal(30, template.HeaderDistance);
        Assert.Equal(36, template.FooterDistance);
        Assert.Equal("furniture", template.Header!.Style);
        Assert.Equal(RuleLineStyle.Double, template.Header.Rule!.Style);
        var row = template.Header.Odd!;
        Assert.Equal(["{title}", "{version}"], row.Left!.Lines);
        Assert.Equal(["{section}"], row.Center!.Lines);
        Assert.Equal("small", row.Center.Style);
        Assert.Equal(30, row.Center.Box!.MinWidth);
        Assert.Equal(14.0, row.Center.Box.Height);
        Assert.Equal(["{date}"], row.Right!.Lines);
        Assert.Equal(rule, row.Right.Rule);
    }

    /// <summary>
    ///     Proves that a page master can have no flowing content, as a cover has, and still describes its frame.
    /// </summary>
    [Fact]
    public void PageTemplate_Master_WithoutContent_StillHasFrame()
    {
        // Arrange
        var margins = Points(100, 50, 100, 50);

        // Act
        var template = new PageTemplate("cover", Page, margins, new ContentSpec(ContentValign.Top, true), null, null, "body", 0, 0, []);

        // Assert
        Assert.True(template.Content.None);
        Assert.Null(template.Header);
        Assert.Equal(new PageFrame(50, 100, 500, 600), template.Margins.Frame(template.Geometry, PageSide.Recto));
    }

    /// <summary>
    ///     Proves that the layers of a page master (a background, a logo, a watermark, a signatory block) keep their painting
    ///     order, their place, the side that they are restricted to, the field that they depend on, and their opacity.
    /// </summary>
    [Fact]
    public void PageTemplate_Layers_KeepOrderPlacementConditionAndOpacity()
    {
        // Arrange
        var whole = new EdgeBox(BoxReference.Page, Length.Zero, Length.Zero, Length.Zero, Length.Zero, null, null);
        var corner = new AnchorBox(BoxReference.Content, Anchor.TopRight, Length.Points(5), Length.Points(6), Length.Points(80), null);
        var watermark = new TextEntry(null, "DRAFT", null);
        var layers = new Layer[]
        {
            new RectLayer("background", LayerZ.Under, null, null, 1, whole, new Rgb(250, 250, 250), null, 0, 0),
            new ImageLayer("logo", LayerZ.Under, PageSide.Recto, null, 0.8, corner, "logo.png", ImageFit.Contain, 0.5, 0.5, 0),
            new TextLayer("mark", LayerZ.Under, null, "draft", 0.15, whole, [watermark], TextAlignment.Center, ContentValign.Middle, 0, null, new Insets(0, 0, 0, 0), 45, true, 0),
            new SignatoriesLayer("approvals", LayerZ.Under, null, null, 1, whole, ["authors"], null, "Approvals", null, true, new Insets(4, 4, 4, 4), null, 0)
        };

        // Act
        var template = new PageTemplate("cover", Page, Points(72, 72, 72, 72), new ContentSpec(ContentValign.Top, true), null, null, "body", 0, 0, layers);

        // Assert: the order is the painting order, and each layer keeps what it was created with
        Assert.Equal(new[] { "background", "logo", "mark", "approvals" }, template.Layers.Select(layer => layer.Id!).ToArray());
        var logo = Assert.IsType<ImageLayer>(template.Layers[1]);
        Assert.Equal(PageSide.Recto, logo.On);
        Assert.Equal(0.8, logo.Opacity);
        Assert.Equal(corner, logo.Box);
        Assert.Equal("logo.png", logo.Src);
        var mark = Assert.IsType<TextLayer>(template.Layers[2]);
        Assert.Equal("draft", mark.When);
        Assert.Equal(45, mark.Rotate);
        Assert.True(mark.Artifact);
        Assert.Equal("DRAFT", Assert.Single(mark.Entries).Text);
        var approvals = Assert.IsType<SignatoriesLayer>(template.Layers[3]);
        Assert.Equal(["authors"], approvals.Groups!);
        Assert.Equal("Approvals", approvals.Title);
    }

    /// <summary>
    ///     Proves that a header or footer cell and a row carry their vertical alignment (unset by default), and that the
    ///     alignment does not change which row is chosen.
    /// </summary>
    [Fact]
    public void PageTemplate_Master_CellValign_IsCarriedByCellAndRow()
    {
        // Arrange
        var plain = new SlotCell(["a"], null);
        var bottom = new SlotCell(["b"], null, Valign: ContentValign.Bottom);
        var row = new SlotRow(plain, null, bottom, ContentValign.Middle);
        var footer = new SlotSet(null, null, row, row, null, false);

        // Act
        var template = new PageTemplate("body", Page, Points(72, 72, 72, 72), new ContentSpec(ContentValign.Top), null, footer, "furn", 30, 36, []);

        // Assert
        var chosen = template.Footer!.RowFor(PageSide.Recto, PageRole.Body)!;
        Assert.Same(row, chosen);
        Assert.Equal(ContentValign.Middle, chosen.Valign);
        Assert.Null(chosen.Left!.Valign);
        Assert.Equal(ContentValign.Bottom, chosen.Right!.Valign);
        Assert.Null(new SlotRow(plain, null, null).Valign);
    }

    /// <summary>
    ///     Proves that a rule carries an optional offset from its row that is unset by default, and that a header or footer
    ///     with such a rule keeps it.
    /// </summary>
    [Fact]
    public void PageTemplate_RuleSpec_Offset_DefaultsNull()
    {
        // Arrange
        var plain = new RuleSpec(RuleLineStyle.Single, new Rgb(1, 2, 3), 0.75, 0.25);
        var moved = plain with { Offset = 9 };

        // Act
        var header = new SlotSet(null, moved, null, null, null, false);

        // Assert
        Assert.Null(plain.Offset);
        Assert.Equal(9, header.Rule!.Offset);
        Assert.NotEqual(plain, moved);
        Assert.Equal(plain, moved with { Offset = null });
    }

    /// <summary>
    ///     Proves that a header or footer has no inset unless one is given, and that it keeps the left and right distance it
    ///     was created with, also when they are negative.
    /// </summary>
    [Fact]
    public void PageTemplate_SlotSet_Inset_DefaultsNone()
    {
        // Arrange and act
        var plain = new SlotSet(null, null, null, null, null, false);
        var inset = new SlotSet(null, null, null, null, null, false, new SlotInset(-6, 12));

        // Assert
        Assert.Null(plain.Inset);
        Assert.Equal(-6, inset.Inset!.Left);
        Assert.Equal(12, inset.Inset.Right);
        Assert.Equal(new SlotInset(-6, 12), inset.Inset);
    }

    /// <summary>
    ///     Proves that a header or footer cell carries its alignment, which is unset unless a theme gives it, so that the
    ///     painter can tell a cell that chose its alignment from one that follows its position.
    /// </summary>
    [Fact]
    public void PageTemplate_SlotCell_Align_IsCarriedAndDefaultsNull()
    {
        // Arrange and act
        var plain = new SlotCell(["a"], null);
        var right = new SlotCell(["b"], null, Align: TextAlignment.Right);

        // Assert
        Assert.Null(plain.Align);
        Assert.Equal(TextAlignment.Right, right.Align);
        Assert.Null(new SlotCell(["c"], null, Valign: ContentValign.Middle).Align);
    }

    /// <summary>
    ///     Proves the complete slot model of a header or footer: the footer has its own odd, even, and first rows, a
    ///     single row can serve both sides, and a first row can be suppressed, each chosen by side and role.
    /// </summary>
    [Fact]
    public void PageTemplate_Master_FooterSlotModel_ChoosesOddEvenFirstAndBothSides()
    {
        // Arrange: a footer with its own rows for every case, a header whose one row serves both sides and whose
        // first page has no row
        var footer = new SlotSet(null, null, Row("f-odd"), Row("f-even"), Row("f-first"), false);
        var shared = Row("both");
        var header = new SlotSet(null, null, shared, shared, null, true);

        // Act
        var template = new PageTemplate("body", Page, Points(72, 72, 72, 72), new ContentSpec(ContentValign.Top), header, footer, "furn", 30, 36, []);

        // Assert: the footer rows by side and role
        Assert.Equal(["f-odd"], template.Footer!.RowFor(PageSide.Recto, PageRole.Body)!.Left!.Lines);
        Assert.Equal(["f-even"], template.Footer.RowFor(PageSide.Verso, PageRole.Body)!.Left!.Lines);
        Assert.Equal(["f-first"], template.Footer.RowFor(PageSide.Recto, PageRole.First)!.Left!.Lines);
        Assert.Equal(["f-first"], template.Footer.RowFor(PageSide.Verso, PageRole.First)!.Left!.Lines);

        // Assert: a header whose row serves both sides gives the same row on both, and its first page has none
        Assert.Same(shared, template.Header!.RowFor(PageSide.Recto, PageRole.Body));
        Assert.Same(shared, template.Header.RowFor(PageSide.Verso, PageRole.Body));
        Assert.Null(template.Header.RowFor(PageSide.Recto, PageRole.First));
        Assert.Null(template.Header.RowFor(PageSide.Verso, PageRole.First));
    }

    /// <summary>
    ///     Proves that a master keeps the line, row, and rule layers with their placement, side, condition, order, and
    ///     whether they hang from the bottom edge.
    /// </summary>
    [Fact]
    public void PageTemplate_Layers_LineRowAndRuleLayers_KeepPlacementAndOrder()
    {
        // Arrange
        var top = new EdgeBox(BoxReference.Page, Length.Points(36), Length.Points(36), Length.Points(30), null, null, Length.Points(20));
        var line = new LineLayer("divider", LayerZ.Under, PageSide.Verso, "draft", 0.5, top, new RuleSpec(RuleLineStyle.Single, new Rgb(1, 2, 3), 0.75, 0));
        var row = new RowLayer("running-head", LayerZ.Under, null, null, 1, top, Row("x"), "furn", false);
        var rule = new RuleLayer("running-foot", LayerZ.Under, PageSide.Recto, null, 1, top, new RuleSpec(RuleLineStyle.Double, new Rgb(4, 5, 6), 3, 1), true);

        // Act
        var template = new PageTemplate("body", Page, Points(72, 72, 72, 72), new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, [line, row, rule]);

        // Assert: order
        Assert.Equal(["divider", "running-head", "running-foot"], template.Layers.Select(layer => layer.Id!).ToArray());

        // Assert: the line layer
        var lineLayer = Assert.IsType<LineLayer>(template.Layers[0]);
        Assert.Equal((PageSide.Verso, "draft", 0.5), (lineLayer.On, lineLayer.When, lineLayer.Opacity));
        Assert.Equal(top, lineLayer.Box);
        Assert.Equal((RuleLineStyle.Single, 0.75), (lineLayer.Rule.Style, lineLayer.Rule.Thickness));

        // Assert: the row layer
        var rowLayer = Assert.IsType<RowLayer>(template.Layers[1]);
        Assert.Equal(["x"], rowLayer.Row.Left!.Lines);
        Assert.Equal(("furn", false), (rowLayer.Style, rowLayer.IsFooter));

        // Assert: the rule layer
        var ruleLayer = Assert.IsType<RuleLayer>(template.Layers[2]);
        Assert.Equal(PageSide.Recto, ruleLayer.On);
        Assert.True(ruleLayer.IsFooter);
        Assert.Equal((RuleLineStyle.Double, 3.0, 1.0), (ruleLayer.Rule.Style, ruleLayer.Rule.Thickness, ruleLayer.Rule.Gap));
    }

    /// <summary>
    ///     Proves that a cell, a text layer, a signatories layer, and a master keep their own read-only copy of the
    ///     collections they were given: changing the source list afterwards, or through the property, does not reach them.
    /// </summary>
    [Fact]
    public void PageTemplate_Collections_SourceListsChangedAfterwards_DoNotReachTheValues()
    {
        // Arrange
        var lines = new List<string> { "a" };
        var entries = new List<TextEntry> { new(null, "t", null) };
        var groups = new List<string> { "authors" };
        var columns = new List<string> { "name" };
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var rect = new RectLayer("r", LayerZ.Under, null, null, 1, box, null, null, 0, 0);
        var layers = new List<Layer> { rect };

        // Act
        var cell = new SlotCell(lines, null);
        var text = new TextLayer("t", LayerZ.Under, null, null, 1, box, entries, TextAlignment.Left, ContentValign.Top, 0, null, new Insets(0, 0, 0, 0), 0, false, 0);
        var signatories = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, groups, columns, null, null, null, new Insets(0, 0, 0, 0), null, 0);
        var template = new PageTemplate("body", Page, Points(72, 72, 72, 72), new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, layers);
        lines.Add("b");
        entries.Add(new TextEntry(null, "u", null));
        groups.Add("reviewers");
        columns.Add("date");
        layers.Clear();

        // Assert: the values still have what they were created with
        Assert.Equal(["a"], cell.Lines);
        Assert.Single(text.Entries);
        Assert.Equal(["authors"], signatories.Groups!);
        Assert.Equal(["name"], signatories.Columns!);
        Assert.Same(rect, Assert.Single(template.Layers));

        // Assert: the exposed collections cannot be changed through their list interface
        Assert.Throws<NotSupportedException>(() => ((IList<string>)cell.Lines).Add("c"));
        Assert.Throws<NotSupportedException>(() => ((IList<TextEntry>)text.Entries).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<string>)signatories.Groups!)[0] = "x");
        Assert.Throws<NotSupportedException>(() => ((IList<Layer>)template.Layers).Clear());
    }

    /// <summary>
    ///     Proves that a collection given through a <c>with</c> expression is copied as well, that an absent group or
    ///     column list stays absent, and that a missing collection is rejected.
    /// </summary>
    [Fact]
    public void PageTemplate_Collections_WithExpressionAndNull_AreCopiedOrRejected()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var signatories = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0);
        var source = new List<string> { "x" };

        // Act
        var changed = signatories with { Groups = source };
        source.Add("y");

        // Assert
        Assert.Null(signatories.Groups);
        Assert.Null(signatories.Columns);
        Assert.Equal(["x"], changed.Groups);
        Assert.Throws<ArgumentNullException>(() => new SlotCell(null!, null));
        Assert.Throws<ArgumentNullException>(() => new PageTemplate("n", Page, Points(1, 1, 1, 1), new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, null!));
    }

    /// <summary>
    ///     Proves that a signatories layer asks for no layout and no rows unless it is given some, that the rows it is given are
    ///     copied and cannot be changed, that an absent list stays absent through a <c>with</c> expression, and that a list that
    ///     holds nothing usable is rejected.
    /// </summary>
    [Fact]
    public void PageTemplate_SignatoriesLayer_LayoutAndRows_DefaultToNullAndAreCopied()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var plain = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0);
        var rows = new List<string> { "{name}" };

        // Act
        var stacked = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0, SignatoryLayout.Stacked, rows);
        rows.Add("{role}");
        var changed = stacked with { Rows = ["{signature-line}"] };

        // Assert
        Assert.Null(plain.Layout);
        Assert.Null(plain.Rows);
        Assert.Equal(SignatoryLayout.Stacked, stacked.Layout);
        Assert.Equal(["{name}"], stacked.Rows);
        Assert.Equal(["{signature-line}"], changed.Rows);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)stacked.Rows!)[0] = "x");
        Assert.Throws<ArgumentException>(() => stacked with { Rows = [null!] });
    }

    /// <summary>
    ///     Proves that a signatories layer asks for no empty rows unless it is given some, that the rows it is given are
    ///     copied and cannot be changed, that an absent list stays absent through a <c>with</c> expression, that a list that
    ///     holds a null row is rejected, and that two layers that differ in the rows are not equal.
    /// </summary>
    [Fact]
    public void PageTemplate_SignatoriesLayer_EmptyRows_DefaultToNullAndAreCopied()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var plain = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0);
        var rows = new List<string> { "{empty}" };

        // Act
        var given = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0, EmptyRows: rows);
        rows.Add("{group}");

        // Assert
        Assert.Null(plain.EmptyRows);
        Assert.Equal(["{empty}"], given.EmptyRows);
        Assert.Null((given with { EmptyRows = null }).EmptyRows);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)given.EmptyRows!)[0] = "x");
        Assert.Throws<ArgumentException>(() => given with { EmptyRows = [null!] });
        Assert.NotEqual(plain, given);
        Assert.Equal(given, given with { EmptyRows = ["{empty}"] });
    }

    /// <summary>
    ///     Proves that a signatories layer carries the template and the title of its continuation pages, unset unless a
    ///     theme gives them, and that the pair takes part in the equality of the layer.
    /// </summary>
    [Fact]
    public void PageTemplate_SignatoriesLayer_Continuation_DefaultsToNullAndTakesPartInEquality()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var plain = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0);

        // Act
        var named = plain with { ContinuationTemplate = "extra", ContinuationTitle = "More" };

        // Assert
        Assert.Equal((null, null), (plain.ContinuationTemplate, plain.ContinuationTitle));
        Assert.Equal(("extra", "More"), (named.ContinuationTemplate, named.ContinuationTitle));
        Assert.NotEqual(plain, named);
        Assert.NotEqual(named, named with { ContinuationTitle = "Other" });
        Assert.Equal(named, named with { });
    }

    /// <summary>
    ///     Proves that a signatories layer carries the border of its continuation pages (unset, so that the border of the layer
    ///     is used) and the place of the repeated title (inside the box), unless a theme gives them, and that the two values
    ///     a theme gives are kept as given.
    /// </summary>
    [Fact]
    public void PageTemplate_SignatoriesLayer_ContinuationBox_DefaultToInheritAndInsideAndAreKept()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var plain = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0);

        // Act
        var own = plain with { ContinuationBorder = new ContinuationBorder(new Rgb(1, 2, 3), 0.5), ContinuationTitlePosition = ContinuationTitlePosition.Above };
        var none = plain with { ContinuationBorder = new ContinuationBorder(null, 0) };

        // Assert
        Assert.Null(plain.ContinuationBorder);
        Assert.Equal(ContinuationTitlePosition.Inside, plain.ContinuationTitlePosition);
        Assert.Equal((new Rgb(1, 2, 3), 0.5), (own.ContinuationBorder.Color.GetValueOrDefault(), own.ContinuationBorder.Width));
        Assert.Equal(ContinuationTitlePosition.Above, own.ContinuationTitlePosition);
        Assert.Equal((null, 0.0), (none.ContinuationBorder.Color, none.ContinuationBorder.Width));
        Assert.Equal(ContinuationTitlePosition.Inside, none.ContinuationTitlePosition);
    }

    /// <summary>
    ///     Proves that the border of the continuation pages and the place of the repeated title take part in the equality of
    ///     the layer (a regression test of the value type; no requirement depends on it).
    /// </summary>
    [Fact]
    public void PageTemplate_SignatoriesLayer_ContinuationBox_TakePartInEquality()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var plain = new SignatoriesLayer("s", LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0);

        // Act
        var own = plain with { ContinuationBorder = new ContinuationBorder(new Rgb(1, 2, 3), 0.5), ContinuationTitlePosition = ContinuationTitlePosition.Above };

        // Assert
        Assert.NotEqual(plain, own);
        Assert.NotEqual(own, own with { ContinuationBorder = new ContinuationBorder(null, 0) });
        Assert.NotEqual(own, own with { ContinuationTitlePosition = ContinuationTitlePosition.Inside });
        Assert.Equal(own, own with { });
    }

    /// <summary>
    ///     Proves that heading numbers follow the format up to the depth of the heading and that deeper headings are not
    ///     numbered.
    /// </summary>
    [Fact]
    public void PageTemplate_HeadingNumbers_FormatAndDepth_AreHonored()
    {
        // Arrange
        var numbering = new HeadingNumbering(true, "{1}.{2}", 2);

        // Act / Assert
        Assert.Equal("3", numbering.FormatNumber([3, 0, 0, 0, 0, 0], 1));
        Assert.Equal("3.2", numbering.FormatNumber([3, 2, 0, 0, 0, 0], 2));
        Assert.Null(numbering.FormatNumber([3, 2, 1, 0, 0, 0], 3));
    }

    /// <summary>
    ///     Proves that text around the placeholders of a format is kept and that nothing after the placeholder of the depth of
    ///     the heading is shown.
    /// </summary>
    [Fact]
    public void PageTemplate_HeadingNumbers_FormatText_IsKeptUpToTheDepthOfTheHeading()
    {
        // Arrange
        var numbering = new HeadingNumbering(true, "Part {1}, Section {2}.", 6);

        // Act / Assert
        Assert.Equal("Part 3", numbering.FormatNumber([3, 2, 0, 0, 0, 0], 1));
        Assert.Equal("Part 3, Section 2", numbering.FormatNumber([3, 2, 0, 0, 0, 0], 2));
    }

    /// <summary>
    ///     Proves that a format without the placeholder of a depth still numbers a heading of that depth, with dotted
    ///     numbers.
    /// </summary>
    [Fact]
    public void PageTemplate_HeadingNumbers_FormatWithoutPlaceholderOfDepth_FallsBackToDottedNumber()
    {
        // Arrange
        var numbering = new HeadingNumbering(true, "{1})", 6);

        // Act
        var number = numbering.FormatNumber([3, 2, 0, 0, 0, 0], 2);

        // Assert
        Assert.Equal("3.2", number);
    }

    /// <summary>
    ///     Proves that headings have no number while numbering is off, and that the default is off with dotted numbers six
    ///     levels deep.
    /// </summary>
    [Fact]
    public void PageTemplate_HeadingNumbers_Default_IsOffAndDottedSixLevels()
    {
        // Arrange
        var off = HeadingNumbering.Default;
        var on = HeadingNumbering.Default with { Enabled = true };

        // Act / Assert
        Assert.False(off.Enabled);
        Assert.Null(off.FormatNumber([3, 2, 1, 0, 0, 0], 3));
        Assert.Equal(6, on.Depth);
        Assert.Equal("3.2.1", on.FormatNumber([3, 2, 1, 0, 0, 0], 3));
        Assert.Equal("3.2.1.4.5.6", on.FormatNumber([3, 2, 1, 4, 5, 6], 6));
    }

    /// <summary>
    ///     Proves that a heading numbering has no gap unless one is given, that a gap is a distance for each level whose last
    ///     entry serves the deeper levels, that gaps compare by content, and that the number format is unchanged by a gap.
    /// </summary>
    [Fact]
    public void PageTemplate_HeadingNumbering_Gap_DefaultsToNullAndComparesByContent()
    {
        // Arrange
        var gaps = new LevelGaps([28, 36]);
        var source = new List<double> { 28, 36 };
        var copy = new LevelGaps(source);
        source[0] = 99;

        // Assert: no gap by default; the number format is the same with and without
        Assert.Null(HeadingNumbering.Default.Gap);
        var spaced = HeadingNumbering.Default with { Enabled = true, Gap = gaps };
        Assert.Equal("1.2", spaced.FormatNumber([1, 2, 0, 0, 0, 0], 2));
        Assert.Equal((HeadingNumbering.Default with { Enabled = true }).FormatNumber([1, 2, 0, 0, 0, 0], 2), spaced.FormatNumber([1, 2, 0, 0, 0, 0], 2));

        // Assert: one distance per level, the last one for the deeper levels, and a private copy of the lengths
        Assert.Equal([28d, 36d, 36d, 36d, 36d, 36d, 36d], Enumerable.Range(1, 7).Select(gaps.For));
        Assert.Equal(28, gaps.For(0));
        Assert.Equal([28d, 36d], copy.Values);
        Assert.Equal(gaps, copy);
        Assert.Equal(gaps.GetHashCode(), copy.GetHashCode());
        Assert.NotEqual(gaps, new LevelGaps([28]));
        Assert.NotEqual(HeadingNumbering.Default, HeadingNumbering.Default with { Gap = gaps });
        Assert.Equal(HeadingNumbering.Default with { Gap = gaps }, HeadingNumbering.Default with { Gap = new LevelGaps([28, 36]) });
        Assert.Throws<ArgumentException>(() => new LevelGaps([]));
        Assert.Throws<ArgumentNullException>(() => new LevelGaps(null!));
    }

    /// <summary>
    ///     Proves that a heading numbering has no suffix unless one is given, that the suffix of a level is the entry of the
    ///     list for that level and an empty text beyond the list, that the bare number is unchanged by a suffix, that the
    ///     suffixes compare by content with a private copy of the texts, and that the list holds at most six texts.
    /// </summary>
    [Fact]
    public void PageTemplate_HeadingNumbering_Suffix_DefaultsToNullAndComparesByContent()
    {
        // Arrange
        var suffixes = new LevelSuffixes([".", string.Empty, ")"]);
        var source = new List<string> { ".", string.Empty, ")" };
        var copy = new LevelSuffixes(source);
        source[0] = "!";

        // Assert: no suffix by default; the bare number is the same with and without
        Assert.Null(HeadingNumbering.Default.Suffix);
        Assert.Equal(string.Empty, HeadingNumbering.Default.SuffixFor(1));
        var suffixed = HeadingNumbering.Default with { Enabled = true, Suffix = suffixes };
        Assert.Equal("1.2.3", suffixed.FormatNumber([1, 2, 3, 0, 0, 0], 3));
        Assert.Equal([".", string.Empty, ")", string.Empty, string.Empty], Enumerable.Range(1, 5).Select(suffixed.SuffixFor));
        Assert.Equal(string.Empty, suffixed.SuffixFor(0));

        // Assert: a private copy, equality by content
        Assert.Equal([".", string.Empty, ")"], copy.Values);
        Assert.Equal(suffixes, copy);
        Assert.Equal(suffixes.GetHashCode(), copy.GetHashCode());
        Assert.NotEqual(suffixes, new LevelSuffixes(["."]));
        Assert.NotEqual(HeadingNumbering.Default, HeadingNumbering.Default with { Suffix = suffixes });
        Assert.Equal(HeadingNumbering.Default with { Suffix = suffixes }, HeadingNumbering.Default with { Suffix = new LevelSuffixes([".", string.Empty, ")"]) });
    }

    /// <summary>
    ///     Proves that a list of level suffixes holds at most six texts: none and six are accepted, seven and a missing list
    ///     are rejected.
    /// </summary>
    [Fact]
    public void PageTemplate_LevelSuffixes_AtMostSixTexts_AreAcceptedAndMoreRejected()
    {
        // Act
        var none = new LevelSuffixes([]);
        var six = new LevelSuffixes([".", ".", ".", ".", ".", "."]);

        // Assert
        Assert.Equal(6, LevelSuffixes.MaxLevels);
        Assert.Empty(none.Values);
        Assert.Equal(string.Empty, none.For(1));
        Assert.Equal(".", six.For(6));
        Assert.Equal(string.Empty, six.For(7));
        var seven = Assert.Throws<ArgumentException>(() => new LevelSuffixes(Enumerable.Repeat(".", 7)));
        Assert.Equal("values", seven.ParamName);
        Assert.Throws<ArgumentNullException>(() => new LevelSuffixes(null!));
    }

    /// <summary>
    ///     Proves that a list of level gaps holds one to six lengths: six are accepted (and the last serves a seventh level),
    ///     seven are rejected, and an empty list is rejected.
    /// </summary>
    [Fact]
    public void PageTemplate_LevelGaps_OneToSixLengths_AreAcceptedAndOtherCountsRejected()
    {
        // Act
        var one = new LevelGaps([10]);
        var six = new LevelGaps([1, 2, 3, 4, 5, 6]);

        // Assert
        Assert.Equal(6, LevelGaps.MaxLevels);
        Assert.Equal([10d], one.Values);
        Assert.Equal([1d, 2d, 3d, 4d, 5d, 6d], six.Values);
        Assert.Equal(6, six.For(7));
        var seven = Assert.Throws<ArgumentException>(() => new LevelGaps([1, 2, 3, 4, 5, 6, 7]));
        Assert.Equal("values", seven.ParamName);
        Assert.Throws<ArgumentException>(() => new LevelGaps(Enumerable.Repeat(1d, 20)));
        Assert.Throws<ArgumentException>(() => new LevelGaps([]));
    }

    /// <summary>
    ///     Proves that a rule has no gap to the content unless one is given, so that the space of the rule that layout has
    ///     always left stays the default, and that a gap of zero is a gap.
    /// </summary>
    [Fact]
    public void PageTemplate_RuleSpec_ContentGap_DefaultsToNull()
    {
        // Arrange
        var rule = new RuleSpec(RuleLineStyle.Single, new Rgb(1, 2, 3), 0.75, 0.25);

        // Assert
        Assert.Null(rule.ContentGap);
        Assert.Null(rule.Offset);
        Assert.Equal(0, (rule with { ContentGap = 0 }).ContentGap);
        Assert.NotEqual(rule, rule with { ContentGap = 0 });
        Assert.Equal(rule, new RuleSpec(RuleLineStyle.Single, new Rgb(1, 2, 3), 0.75, 0.25, null, null));
    }

    /// <summary>
    ///     Proves the defaults of the typographic switches: kerning on, ragged right, two widow and two orphan lines.
    /// </summary>
    [Fact]
    public void PageTemplate_Defaults_Typography_IsKerningRaggedRightAndTwoLineControl()
    {
        // Act
        var typography = Typography.Default;

        // Assert
        Assert.True(typography.Kerning);
        Assert.False(typography.Justify);
        Assert.Equal(2, typography.Widows);
        Assert.Equal(2, typography.Orphans);
    }

    /// <summary>
    ///     Proves the templates that parts use when they name none: body, cover, table of contents, and back cover, and no
    ///     template of its own for the blank pages that start rules insert.
    /// </summary>
    [Fact]
    public void PageTemplate_Defaults_PartTemplates_NameTheBuiltInMasters()
    {
        // Act
        var defaults = ThemeDefaults.Default;

        // Assert
        Assert.Equal("body", defaults.ContentTemplate);
        Assert.Equal("cover", defaults.CoverTemplate);
        Assert.Equal("toc", defaults.TocTemplate);
        Assert.Equal("back-cover", defaults.BackCoverTemplate);
        Assert.Null(defaults.BlankTemplate);
    }

    /// <summary>
    ///     Proves that a layer box carries the limits and the layer-relative edges as values: a box without them has none,
    ///     boxes that give the same limits and edges are equal, and a box with another gap, limit, or fit is not.
    /// </summary>
    [Fact]
    public void PageTemplate_Box_LimitsAndLayerEdges_AreValues()
    {
        // Arrange
        var plain = new EdgeBox(BoxReference.Page, null, null, null, Length.Points(66), null, null);
        var limited = plain with { MinHeight = Length.Points(20), MaxHeight = Length.Points(200), BottomEdge = new LayerEdge("title", Length.Points(6)) };
        var same = plain with { MinHeight = Length.Points(20), MaxHeight = Length.Points(200), BottomEdge = new LayerEdge("title", Length.Points(6)) };

        // Act / Assert
        Assert.Null(plain.MinHeight);
        Assert.Null(plain.MaxHeight);
        Assert.Null(plain.TopEdge);
        Assert.Null(plain.BottomEdge);
        Assert.False(plain.FitHeight);
        Assert.Equal(limited, same);
        Assert.NotEqual(plain, limited);
        Assert.NotEqual(limited, limited with { BottomEdge = new LayerEdge("title", Length.Points(7)) });
        Assert.NotEqual(limited, limited with { MaxHeight = Length.Points(201) });
        Assert.NotEqual(limited, limited with { FitHeight = true });
        Assert.Equal(Length.Points(150), (new AnchorBox(BoxReference.Page, Anchor.Top, Length.Zero, Length.Zero, null, null) { MaxHeight = Length.Points(150) }).MaxHeight);
    }
}
