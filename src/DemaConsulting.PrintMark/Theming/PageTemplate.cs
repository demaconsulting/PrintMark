namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     Which side of an open book a page is on.
/// </summary>
internal enum PageSide
{
    /// <summary>The right-hand (odd) page.</summary>
    Recto,

    /// <summary>The left-hand (even) page.</summary>
    Verso
}

/// <summary>
///     The role of a page within its part.
/// </summary>
internal enum PageRole
{
    /// <summary>The first page of a part.</summary>
    First,

    /// <summary>Any other page of a part.</summary>
    Body,

    /// <summary>A page that was inserted by a start rule (a later release).</summary>
    Blank
}

/// <summary>
///     Whether a layer is painted under or over the content of the page.
/// </summary>
internal enum LayerZ
{
    /// <summary>Under the content (header and footer rows are always under).</summary>
    Under,

    /// <summary>Over the content (a later release).</summary>
    Over
}

/// <summary>
///     Where the repeated title of a signatories layer stands on its continuation pages.
/// </summary>
internal enum ContinuationTitlePosition
{
    /// <summary>Inside the box, as the first rows of the block (the default, and where the title of the layer's own page is).</summary>
    Inside,

    /// <summary>Above the box, outside its border and padding, for a theme that draws the label of the box outside of it.</summary>
    Above
}

/// <summary>
///     The border that a signatories layer draws around the rows of a continuation page, when it is not the border of the layer.
/// </summary>
/// <param name="Color">The color of the border, or <see langword="null"/> for no border on the continuation pages.</param>
/// <param name="Width">The width of the border in points.</param>
internal sealed record ContinuationBorder(Rgb? Color, double Width);

/// <summary>
///     The look of a rule.
/// </summary>
internal enum RuleLineStyle
{
    /// <summary>One line.</summary>
    Single,

    /// <summary>Two parallel lines.</summary>
    Double
}

/// <summary>
///     Where content sits in the space it does not fill: flowing content in the frame (a later release honors anything
///     but top), and the cells of a header or footer row.
/// </summary>
internal enum ContentValign
{
    /// <summary>At the top.</summary>
    Top,

    /// <summary>In the middle.</summary>
    Middle,

    /// <summary>At the bottom.</summary>
    Bottom
}

/// <summary>
///     The rectangle that a box is positioned in.
/// </summary>
internal enum BoxReference
{
    /// <summary>The whole page.</summary>
    Page,

    /// <summary>The content frame.</summary>
    Content
}

/// <summary>
///     A point of a rectangle that an anchored box is attached to.
/// </summary>
internal enum Anchor
{
    /// <summary>Top left corner.</summary>
    TopLeft,

    /// <summary>Middle of the top edge.</summary>
    Top,

    /// <summary>Top right corner.</summary>
    TopRight,

    /// <summary>Middle of the left edge.</summary>
    Left,

    /// <summary>The center.</summary>
    Center,

    /// <summary>Middle of the right edge.</summary>
    Right,

    /// <summary>Bottom left corner.</summary>
    BottomLeft,

    /// <summary>Middle of the bottom edge.</summary>
    Bottom,

    /// <summary>Bottom right corner.</summary>
    BottomRight
}

/// <summary>
///     The size of a page in points.
/// </summary>
/// <param name="Width">Page width.</param>
/// <param name="Height">Page height.</param>
internal sealed record PageGeometry(double Width, double Height);

/// <summary>
///     The content frame of a page: where flowing content goes, in points from the top left corner of the page.
/// </summary>
/// <param name="X">Distance of the left edge of the frame from the left edge of the page.</param>
/// <param name="Y">Distance of the top edge of the frame from the top edge of the page.</param>
/// <param name="Width">Width of the frame.</param>
/// <param name="Height">Height of the frame.</param>
internal sealed record PageFrame(double X, double Y, double Width, double Height);

/// <summary>
///     The margins of a page template.
/// </summary>
/// <remarks>
///     <para>
///         Without <paramref name="Mirror"/>, <paramref name="Left"/> and <paramref name="Right"/> are the left and
///         right margins on every page and <paramref name="Gutter"/> is added to the left margin. With
///         <paramref name="Mirror"/>, <paramref name="Left"/> is the inside margin and <paramref name="Right"/> the
///         outside margin: on a recto page the inside is on the left, on a verso page it is on the right, and the gutter
///         is added to the inside. Either way the width of the frame is the same on every page, so a part is broken into
///         lines once; only the position of the frame moves.
///     </para>
/// </remarks>
/// <param name="Top">Top margin.</param>
/// <param name="Right">Right (outside) margin.</param>
/// <param name="Bottom">Bottom margin.</param>
/// <param name="Left">Left (inside) margin.</param>
/// <param name="Gutter">Extra space on the inside edge for binding.</param>
/// <param name="Mirror">Whether inside and outside swap on verso pages.</param>
internal sealed record Margins(Length Top, Length Right, Length Bottom, Length Left, Length Gutter, bool Mirror)
{
    /// <summary>
    ///     Computes the content frame of a page.
    /// </summary>
    /// <param name="geometry">The page size.</param>
    /// <param name="side">The side of the page.</param>
    /// <returns>The frame.</returns>
    public PageFrame Frame(PageGeometry geometry, PageSide side)
    {
        var top = Top.ToPoints(geometry.Height);
        var bottom = Bottom.ToPoints(geometry.Height);
        var inside = Left.ToPoints(geometry.Width) + Gutter.ToPoints(geometry.Width);
        var outside = Right.ToPoints(geometry.Width);

        // Only the position depends on the side; inside + outside is the same on both sides
        var left = Mirror && side == PageSide.Verso ? outside : inside;
        var right = Mirror && side == PageSide.Verso ? inside : outside;
        return new PageFrame(left, top, Math.Max(0, geometry.Width - left - right), Math.Max(0, geometry.Height - top - bottom));
    }
}

/// <summary>
///     How flowing content is placed in the frame.
/// </summary>
/// <param name="Valign">The vertical placement (a later release honors anything but top).</param>
/// <param name="None">Whether the template has no flowing content (a cover-like page); the frame is then only a reference for layers.</param>
internal sealed record ContentSpec(ContentValign Valign, bool None = false);

/// <summary>
///     A rule drawn between a header or footer and the content.
/// </summary>
/// <param name="Style">Single or double.</param>
/// <param name="Color">The color of the line or lines.</param>
/// <param name="Thickness">The total thickness in points (for a double rule both lines and the gap).</param>
/// <param name="Gap">The gap between the lines of a double rule in points; ignored for a single rule.</param>
/// <param name="Offset">
///     The distance in points from the edge of the row (the bottom of a header row, the top of a footer row) to the rule, or
///     <see langword="null"/> for the default (3 points for a header or footer rule, 2 points for a cell rule).
/// </param>
/// <param name="ContentGap">
///     The space in points between the rule of a header or footer and the body on the content side, or
///     <see langword="null"/> for the default (3 points, the space that a rule has always left); cell rules and rule
///     layers have none.
/// </param>
internal sealed record RuleSpec(RuleLineStyle Style, Rgb Color, double Thickness, double Gap, double? Offset = null, double? ContentGap = null);

/// <summary>
///     One cell of a header or footer row: lines of field text, and an optional style name.
/// </summary>
/// <param name="Lines">The lines, each a field template; empty lines are dropped when the page is built.</param>
/// <param name="Style">The name of the style of the cell, or <see langword="null"/> for the style of the row.</param>
/// <param name="Box">The box behind the text of the cell (a badge), or <see langword="null"/> for none.</param>
/// <param name="Rule">A line under the text of the cell, or <see langword="null"/> for none.</param>
/// <param name="Valign">
///     Where the cell sits inside the height of its row when other cells are taller, or <see langword="null"/> for the
///     vertical alignment of the row (which is top when it sets none).
/// </param>
/// <param name="Align">
///     How the lines of the cell are aligned inside the width the cell is given (inside the padding of a boxed cell), or
///     <see langword="null"/> for the position of the cell: left for the left cell, centered for the center cell, right
///     for the right cell, and centered for a boxed cell.
/// </param>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="Lines"/> is null.</exception>
internal sealed record SlotCell(
    IReadOnlyList<string> Lines,
    string? Style,
    CellBox? Box = null,
    RuleSpec? Rule = null,
    ContentValign? Valign = null,
    TextAlignment? Align = null)
{
    /// <summary>
    ///     Gets the lines of the cell: a private, read-only copy of the collection that was supplied.
    /// </summary>
    public IReadOnlyList<string> Lines
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Lines), 0);
    } = ThemeCollections.Snapshot(Lines, nameof(Lines), 0);
}

/// <summary>
///     The box around the text of a header or footer cell: a badge.
/// </summary>
/// <param name="Background">The fill behind the text, or <see langword="null"/> for none.</param>
/// <param name="Padding">The space between the text and the edge of the box, in points.</param>
/// <param name="MinWidth">The least width of the box, in points; the text is centered in a wider box.</param>
/// <param name="Width">The fixed width of the box, or <see langword="null"/> to fit the text.</param>
/// <param name="Height">The fixed height of the box, or <see langword="null"/> to fit the text.</param>
/// <param name="Radius">The corner radius, in points.</param>
internal sealed record CellBox(Rgb? Background, Insets Padding, double MinWidth, double? Width, double? Height, double Radius);

/// <summary>
///     A row of three cells.
/// </summary>
/// <param name="Left">The left cell, or null.</param>
/// <param name="Center">The center cell, or null.</param>
/// <param name="Right">The right cell, or null.</param>
/// <param name="Valign">
///     The vertical alignment of the cells of the row that set none themselves, or <see langword="null"/> for top.
/// </param>
internal sealed record SlotRow(SlotCell? Left, SlotCell? Center, SlotCell? Right, ContentValign? Valign = null);

/// <summary>
///     How far a header or footer stands in from the sides of the content frame.
/// </summary>
/// <param name="Left">The distance from the left edge of the frame in points; positive moves the edge inward.</param>
/// <param name="Right">The distance from the right edge of the frame in points; positive moves the edge inward.</param>
internal sealed record SlotInset(double Left, double Right);

/// <summary>
///     The header or footer of a page template: rows for odd, even, and first pages, a style, and a rule.
/// </summary>
/// <param name="Style">The style name for the text of the rows, or <see langword="null"/> for the template style.</param>
/// <param name="Rule">The rule on the content side, or <see langword="null"/> for none.</param>
/// <param name="Odd">The row of odd (recto) pages.</param>
/// <param name="Even">The row of even (verso) pages.</param>
/// <param name="First">The row of the first page of a part; <see langword="null"/> falls back to the odd or even row.</param>
/// <param name="SuppressFirst">Whether the first page of a part has no row at all (<c>first: none</c>).</param>
/// <param name="Inset">
///     How far the row and its rule stand in from (positive) or out of (negative) the left and right edge of the content
///     frame, or <see langword="null"/> for none.
/// </param>
internal sealed record SlotSet(
    string? Style,
    RuleSpec? Rule,
    SlotRow? Odd,
    SlotRow? Even,
    SlotRow? First,
    bool SuppressFirst,
    SlotInset? Inset = null)
{
    /// <summary>
    ///     Chooses the row for a page.
    /// </summary>
    /// <param name="side">The side of the page.</param>
    /// <param name="role">The role of the page.</param>
    /// <returns>The row, or <see langword="null"/> when the page has none.</returns>
    public SlotRow? RowFor(PageSide side, PageRole role)
    {
        if (role == PageRole.First)
        {
            if (SuppressFirst)
            {
                return null;
            }

            if (First is not null)
            {
                return First;
            }
        }

        // 'first' without its own row falls back to the odd row, as the plan says; a verso first page uses the even row
        return side == PageSide.Recto ? Odd : Even;
    }
}

/// <summary>
///     A box on a page, in one of two forms.
/// </summary>
/// <param name="Of">The rectangle the box is positioned in.</param>
internal abstract record Box(BoxReference Of)
{
    /// <summary>
    ///     Gets the least height of the box, or <see langword="null"/> for none (<c>min-height</c>).
    /// </summary>
    public Length? MinHeight { get; init; }

    /// <summary>
    ///     Gets the greatest height of the box, or <see langword="null"/> for none (<c>max-height</c>). On a layer whose
    ///     height is that of its content it replaces the default limit (the content frame).
    /// </summary>
    public Length? MaxHeight { get; init; }
}

/// <summary>
///     A box given by its edges: any two per axis (left, right, width and top, bottom, height).
/// </summary>
/// <param name="Of">The reference rectangle.</param>
/// <param name="Left">Distance from the left edge, or null.</param>
/// <param name="Right">Distance from the right edge, or null.</param>
/// <param name="Top">Distance from the top edge, or null.</param>
/// <param name="Bottom">Distance from the bottom edge, or null.</param>
/// <param name="Width">Width, or null.</param>
/// <param name="Height">Height, or null.</param>
internal sealed record EdgeBox(
    BoxReference Of,
    Length? Left,
    Length? Right,
    Length? Top,
    Length? Bottom,
    Length? Width,
    Length? Height) : Box(Of)
{
    /// <summary>
    ///     Gets the top edge as a position relative to another layer (<c>top: {below: id}</c>), or <see langword="null"/>.
    ///     It stands in for <see cref="Top"/> until the painter has resolved it to a distance.
    /// </summary>
    public LayerEdge? TopEdge { get; init; }

    /// <summary>
    ///     Gets the bottom edge as a position relative to another layer (<c>bottom: {above: id}</c>), or <see langword="null"/>.
    ///     It stands in for <see cref="Bottom"/> until the painter has resolved it to a distance.
    /// </summary>
    public LayerEdge? BottomEdge { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a box with both a top and a bottom (<c>height: auto</c>) takes the height of its
    ///     content, anchored at its bottom edge, with the top edge as the limit, instead of being as tall as the space
    ///     between the edges.
    /// </summary>
    public bool FitHeight { get; init; }
}

/// <summary>
///     An edge of a box that is placed against the actual edge of another layer of the same template.
/// </summary>
/// <param name="Layer">The identifier of the other layer.</param>
/// <param name="Gap">The distance between the two edges; never negative.</param>
internal sealed record LayerEdge(string Layer, Length Gap);

/// <summary>
///     A box given by an anchor point and offsets that move inward from it.
/// </summary>
/// <param name="Of">The reference rectangle.</param>
/// <param name="Anchor">The point of the reference that the box attaches to.</param>
/// <param name="X">Horizontal offset inward.</param>
/// <param name="Y">Vertical offset inward.</param>
/// <param name="Width">Width, or null.</param>
/// <param name="Height">Height, or null.</param>
internal sealed record AnchorBox(BoxReference Of, Anchor Anchor, Length X, Length Y, Length? Width, Length? Height) : Box(Of);

/// <summary>
///     A layer of a page: something painted at a place. The cases of this union are added to, never changed.
/// </summary>
/// <param name="Id">The identifier for overriding the layer in a derived template, or null.</param>
/// <param name="Z">Under or over the content.</param>
/// <param name="On">Restricts the layer to recto or verso pages, or null for both.</param>
/// <param name="When">A field that must be non-empty for the layer to be drawn, or null.</param>
/// <param name="Opacity">Opacity from 0 to 1.</param>
/// <param name="Box">Where the layer is.</param>
internal abstract record Layer(string? Id, LayerZ Z, PageSide? On, string? When, double Opacity, Box Box);

/// <summary>
///     A row of text cells: the lowered form of one header or footer.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box of the row: the content width at the header or footer distance.</param>
/// <param name="Row">The cells.</param>
/// <param name="Style">The name of the text style.</param>
/// <param name="IsFooter">Whether the row hangs from the bottom edge.</param>
internal sealed record RowLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    SlotRow Row,
    string Style,
    bool IsFooter) : Layer(Id, Z, On, When, Opacity, Box);

/// <summary>
///     A rule between the page furniture and the content.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box of the rule.</param>
/// <param name="Rule">The look of the rule.</param>
/// <param name="IsFooter">Whether the rule belongs to the footer.</param>
internal sealed record RuleLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    RuleSpec Rule,
    bool IsFooter) : Layer(Id, Z, On, When, Opacity, Box);

/// <summary>
///     How an image fills its box.
/// </summary>
internal enum ImageFit
{
    /// <summary>Scaled to cover the box; what overflows is clipped.</summary>
    Cover,

    /// <summary>Scaled to lie inside the box, keeping the proportions.</summary>
    Contain,

    /// <summary>Stretched to the box.</summary>
    Stretch
}

/// <summary>
///     One paragraph of a text layer: field text in a style.
/// </summary>
/// <param name="Style">The name of the style, or <see langword="null"/> for the style of the layer or template.</param>
/// <param name="Text">The field template; a line feed is a forced line break.</param>
/// <param name="Align">The alignment of this paragraph, or <see langword="null"/> for the alignment of the layer.</param>
internal sealed record TextEntry(string? Style, string Text, TextAlignment? Align);

/// <summary>
///     A filled and/or outlined rectangle.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box.</param>
/// <param name="Fill">The fill color, or <see langword="null"/> for none.</param>
/// <param name="Stroke">The outline color, or <see langword="null"/> for none.</param>
/// <param name="StrokeWidth">The outline width in points.</param>
/// <param name="Radius">The corner radius in points.</param>
internal sealed record RectLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    Rgb? Fill,
    Rgb? Stroke,
    double StrokeWidth,
    double Radius) : Layer(Id, Z, On, When, Opacity, Box);

/// <summary>
///     A PNG or JPEG image.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box.</param>
/// <param name="Src">The path of the image (a field template), as a scope path or relative to a resource folder.</param>
/// <param name="Fit">How the image fills the box.</param>
/// <param name="FocusX">Which part of an overflowing image stays visible, horizontally: 0 = left edge, 1 = right edge.</param>
/// <param name="FocusY">The same, vertically: 0 = top, 1 = bottom.</param>
/// <param name="Rotate">The rotation about the center of the box in degrees, counterclockwise.</param>
internal sealed record ImageLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    string Src,
    ImageFit Fit,
    double FocusX,
    double FocusY,
    double Rotate) : Layer(Id, Z, On, When, Opacity, Box);

/// <summary>
///     Styled text in a box, wrapped to its width and clipped to it.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box; a missing height is the height of the text.</param>
/// <param name="Entries">The paragraphs.</param>
/// <param name="Align">The horizontal alignment.</param>
/// <param name="Valign">The vertical alignment in a box that is taller than its text.</param>
/// <param name="Gap">The space between paragraphs in points.</param>
/// <param name="Background">The fill behind the box, or <see langword="null"/> for none.</param>
/// <param name="Padding">The space between the box and the text.</param>
/// <param name="Rotate">The rotation about the center of the box in degrees, counterclockwise.</param>
/// <param name="Artifact">Whether the text is decoration (a watermark) instead of content of the document.</param>
/// <param name="Radius">The corner radius of the background in points.</param>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="Entries"/> is null.</exception>
internal sealed record TextLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    IReadOnlyList<TextEntry> Entries,
    TextAlignment Align,
    ContentValign Valign,
    double Gap,
    Rgb? Background,
    Insets Padding,
    double Rotate,
    bool Artifact,
    double Radius) : Layer(Id, Z, On, When, Opacity, Box)
{
    /// <summary>
    ///     Gets the paragraphs: a private, read-only copy of the collection that was supplied.
    /// </summary>
    public IReadOnlyList<TextEntry> Entries
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Entries), 0);
    } = ThemeCollections.Snapshot(Entries, nameof(Entries), 0);
}

/// <summary>
///     The signatory blocks of the document (who signs, with lines to sign and date on) as a layer, for example the approvals
///     block of a cover. The box of a layer with a height is the room on the page of the layer: the signer blocks that do not
///     fit continue on pages that follow it (the continuation pages), so that no signer is left out.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box; its width is fixed, a missing height is the height of the blocks.</param>
/// <param name="Groups">The identifiers of the groups to show, or <see langword="null"/> for all groups of the theme.</param>
/// <param name="Columns">The fields of the columns to show, in order, or <see langword="null"/> for the columns of the theme.</param>
/// <param name="Title">A title above the groups, or <see langword="null"/> for none.</param>
/// <param name="TitleStyle">The name of the style of the title, or <see langword="null"/> for the group heading style.</param>
/// <param name="Anchors">Whether the layer writes the e-signature anchors, or <see langword="null"/> for the setting of the theme.</param>
/// <param name="Padding">The space between the box and the blocks.</param>
/// <param name="BorderColor">The color of a border around the box, or <see langword="null"/> for none.</param>
/// <param name="BorderWidth">The width of the border in points.</param>
/// <param name="Layout">How the signers are arranged in this layer, or <see langword="null"/> for the layout of the theme.</param>
/// <param name="Rows">The row templates of the stacked layout of this layer, or <see langword="null"/> for those of the theme.</param>
/// <param name="ContinuationTemplate">The name of the page template of the continuation pages, or <see langword="null"/> for the template of the theme.</param>
/// <param name="ContinuationTitle">The full text of the heading of the continuation pages, or <see langword="null"/> for the title followed by the continued marker.</param>
/// <param name="ContinuationBorder">The border of the rows of a continuation page, or <see langword="null"/> for the border of the layer.</param>
/// <param name="ContinuationTitlePosition">Whether the repeated title stands inside the box or above it on the continuation pages.</param>
/// <param name="EmptyRows">The row templates of the stacked layout of this layer for a group without signers, or <see langword="null"/> for those of the theme (and with none there, the empty text of the group is one paragraph).</param>
/// <remarks>
///     The continuation pages carry the rows of the layer in the box of the layer: at its width less the padding, at its
///     left edge plus the left padding, inside the border that the rows of the page are drawn in.
/// </remarks>
/// <exception cref="ArgumentException">Thrown when <paramref name="Groups"/>, <paramref name="Columns"/>, <paramref name="Rows"/> or <paramref name="EmptyRows"/> contains null.</exception>
internal sealed record SignatoriesLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    IReadOnlyList<string>? Groups,
    IReadOnlyList<string>? Columns,
    string? Title,
    string? TitleStyle,
    bool? Anchors,
    Insets Padding,
    Rgb? BorderColor,
    double BorderWidth,
    SignatoryLayout? Layout = null,
    IReadOnlyList<string>? Rows = null,
    string? ContinuationTemplate = null,
    string? ContinuationTitle = null,
    ContinuationBorder? ContinuationBorder = null,
    ContinuationTitlePosition ContinuationTitlePosition = ContinuationTitlePosition.Inside,
    IReadOnlyList<string>? EmptyRows = null) : Layer(Id, Z, On, When, Opacity, Box)
{
    /// <summary>
    ///     Gets the row templates of the stacked layout of this layer for a group without signers: a private, read-only copy
    ///     of the collection that was supplied, or <see langword="null"/> for those of the theme.
    /// </summary>
    public IReadOnlyList<string>? EmptyRows
    {
        get;
        init => field = ThemeCollections.SnapshotOrNull(value, nameof(EmptyRows));
    } = ThemeCollections.SnapshotOrNull(EmptyRows, nameof(EmptyRows));

    /// <summary>
    ///     Gets the row templates of the stacked layout of this layer: a private, read-only copy of the collection that was
    ///     supplied, or <see langword="null"/> for the rows of the theme.
    /// </summary>
    public IReadOnlyList<string>? Rows
    {
        get;
        init => field = ThemeCollections.SnapshotOrNull(value, nameof(Rows));
    } = ThemeCollections.SnapshotOrNull(Rows, nameof(Rows));
    /// <summary>
    ///     Gets the identifiers of the groups to show: a private, read-only copy of the collection that was supplied,
    ///     or <see langword="null"/> for all groups of the theme.
    /// </summary>
    public IReadOnlyList<string>? Groups
    {
        get;
        init => field = ThemeCollections.SnapshotOrNull(value, nameof(Groups));
    } = ThemeCollections.SnapshotOrNull(Groups, nameof(Groups));

    /// <summary>
    ///     Gets the fields of the columns to show: a private, read-only copy of the collection that was supplied, or
    ///     <see langword="null"/> for the columns of the theme.
    /// </summary>
    public IReadOnlyList<string>? Columns
    {
        get;
        init => field = ThemeCollections.SnapshotOrNull(value, nameof(Columns));
    } = ThemeCollections.SnapshotOrNull(Columns, nameof(Columns));
}

/// <summary>
///     A line: horizontal when the box is wider than high, otherwise vertical, through the middle of the box.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Z">The layer position.</param>
/// <param name="On">The side restriction.</param>
/// <param name="When">The condition field.</param>
/// <param name="Opacity">The opacity.</param>
/// <param name="Box">The box.</param>
/// <param name="Rule">The look of the line.</param>
internal sealed record LineLayer(
    string? Id,
    LayerZ Z,
    PageSide? On,
    string? When,
    double Opacity,
    Box Box,
    RuleSpec Rule) : Layer(Id, Z, On, When, Opacity, Box);

/// <summary>
///     A named page master: size, margins, header and footer, and layers.
/// </summary>
/// <param name="Name">The name of the template.</param>
/// <param name="Geometry">The page size.</param>
/// <param name="Margins">The margins.</param>
/// <param name="Content">How flowing content is placed.</param>
/// <param name="Header">The header, or <see langword="null"/> for none.</param>
/// <param name="Footer">The footer, or <see langword="null"/> for none.</param>
/// <param name="Style">The default style name of the furniture text.</param>
/// <param name="HeaderDistance">Distance of the header from the top edge in points.</param>
/// <param name="FooterDistance">Distance of the footer from the bottom edge in points.</param>
/// <param name="Layers">The layers in painting order (the background first).</param>
/// <param name="ScopedTheme">The theme with the <c>styles</c> of the template applied, or <see langword="null"/> when the template has none.</param>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="Layers"/> is null.</exception>
internal sealed record PageTemplate(
    string Name,
    PageGeometry Geometry,
    Margins Margins,
    ContentSpec Content,
    SlotSet? Header,
    SlotSet? Footer,
    string Style,
    double HeaderDistance,
    double FooterDistance,
    IReadOnlyList<Layer> Layers,
    Theme? ScopedTheme = null)
{
    /// <summary>
    ///     Gets the layers in painting order (the background first): a private, read-only copy of the collection that
    ///     was supplied.
    /// </summary>
    public IReadOnlyList<Layer> Layers
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Layers), 0);
    } = ThemeCollections.Snapshot(Layers, nameof(Layers), 0);
}

/// <summary>
///     The typographic switches of a theme.
/// </summary>
/// <param name="Kerning">Whether the pair adjustments of the fonts are applied.</param>
/// <param name="Justify">Whether body text is justified.</param>
/// <param name="Widows">The fewest lines of a paragraph that may move to the top of the next page.</param>
/// <param name="Orphans">The fewest lines of a paragraph that may stay at the bottom of a page.</param>
/// <param name="ScriptScale">The size of superscript and subscript text as a multiple of the size of the text around it.</param>
/// <param name="SuperscriptRise">How far superscript text is raised above the baseline, as a multiple of the size of the text around it.</param>
/// <param name="SubscriptDrop">How far subscript text is lowered below the baseline, as a multiple of the size of the text around it.</param>
/// <param name="BreakTokens">
///     Whether a long unbroken word of ordinary text (an identifier, a path, a URL) that is wider than a line may break at
///     its natural points; off by default (tables and inline code have their own switches that are on by default).
/// </param>
/// <param name="FallbackFonts">
///     The names of the theme fonts (families of the <c>fonts</c> section) that draw the characters that none of the bundled
///     fonts has, in order; empty by default. The first font that has a character draws it.
/// </param>
internal sealed record Typography(
    bool Kerning,
    bool Justify,
    int Widows,
    int Orphans,
    double ScriptScale = Typography.DefaultScriptScale,
    double SuperscriptRise = Typography.DefaultSuperscriptRise,
    double SubscriptDrop = Typography.DefaultSubscriptDrop,
    bool BreakTokens = false,
    IReadOnlyList<string>? FallbackFonts = null)
{
    /// <summary>
    ///     Gets the names of the fallback fonts in order: a private, read-only copy of the collection that was supplied;
    ///     empty when none was.
    /// </summary>
    public IReadOnlyList<string> FallbackFonts
    {
        get;
        init => field = ThemeCollections.Snapshot(value ?? [], nameof(FallbackFonts), 0);
    } = ThemeCollections.Snapshot(FallbackFonts ?? [], nameof(FallbackFonts), 0);

    /// <summary>
    ///     Determines whether another typography has the same values, comparing the fallback fonts by content.
    /// </summary>
    /// <param name="other">The typography to compare with.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(Typography? other) =>
        other is not null
        && (Kerning, Justify, Widows, Orphans, ScriptScale, SuperscriptRise, SubscriptDrop, BreakTokens).Equals(
            (other.Kerning, other.Justify, other.Widows, other.Orphans, other.ScriptScale, other.SuperscriptRise, other.SubscriptDrop, other.BreakTokens))
        && FallbackFonts.SequenceEqual(other.FallbackFonts);

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(Typography?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add((Kerning, Justify, Widows, Orphans, ScriptScale, SuperscriptRise, SubscriptDrop, BreakTokens));
        foreach (var name in FallbackFonts)
        {
            hash.Add(name);
        }

        return hash.ToHashCode();
    }

    /// <summary>
    ///     The default size of superscripts and subscripts: seven tenths of the text around them.
    /// </summary>
    public const double DefaultScriptScale = 0.7;

    /// <summary>
    ///     The default rise of a superscript: a little over a third of the size of the text around it.
    /// </summary>
    public const double DefaultSuperscriptRise = 0.35;

    /// <summary>
    ///     The default drop of a subscript: about a seventh of the size of the text around it.
    /// </summary>
    public const double DefaultSubscriptDrop = 0.15;

    /// <summary>
    ///     Gets the defaults: kerning on, ragged right, two widow and two orphan lines.
    /// </summary>
    public static Typography Default { get; } = new(true, false, 2, 2);
}

/// <summary>
///     How headings are numbered when numbering is on.
/// </summary>
/// <param name="Enabled">Whether headings are numbered.</param>
/// <param name="Format">The format, such as <c>{1}.{2}.{3}</c>; the number of a heading of depth <c>n</c> ends at <c>{n}</c>.</param>
/// <param name="Depth">The deepest heading depth that is numbered.</param>
/// <param name="Gap">
///     The distance from the start of the number to the start of the heading text per outline depth, or
///     <see langword="null"/> for the number followed by one space.
/// </param>
internal sealed record HeadingNumbering(bool Enabled, string Format, int Depth, LevelGaps? Gap = null)
{
    /// <summary>
    ///     Gets the defaults: off, dotted numbers, six levels.
    /// </summary>
    public static HeadingNumbering Default { get; } = new(false, "{1}.{2}.{3}.{4}.{5}.{6}", 6);

    /// <summary>
    ///     Gets the numbering of appendices: <c>heading-numbers.appendix</c>.
    /// </summary>
    public AppendixNumbering Appendix { get; init; } = AppendixNumbering.Default;

    /// <summary>
    ///     Gets the text that is printed after the number of each level (<c>heading-numbers.suffix</c>), or
    ///     <see langword="null"/> for no text after any number.
    /// </summary>
    public LevelSuffixes? Suffix { get; init; }

    /// <summary>
    ///     Gets the text that is printed after the number of a heading of a depth.
    /// </summary>
    /// <param name="depth">The depth of the heading, 1 for the outermost.</param>
    /// <returns>The suffix, or an empty text when the depth has none.</returns>
    public string SuffixFor(int depth) => Suffix?.For(depth) ?? string.Empty;

    /// <summary>
    ///     Formats the number of a heading.
    /// </summary>
    /// <param name="counters">The section counters by depth, outermost first.</param>
    /// <param name="depth">The depth of the heading, 1 for the outermost.</param>
    /// <returns>The number text, or <see langword="null"/> when the depth is not numbered.</returns>
    public string? FormatNumber(IReadOnlyList<int> counters, int depth) => FormatNumber(counters, depth, null);

    /// <summary>
    ///     Formats the number of a heading, with a text in place of the first counter (the letter of an appendix).
    /// </summary>
    /// <param name="counters">The section counters by depth, outermost first.</param>
    /// <param name="depth">The depth of the heading, 1 for the outermost.</param>
    /// <param name="first">The text for the first counter, or <see langword="null"/> for the counter itself.</param>
    /// <returns>The number text, or <see langword="null"/> when the depth is not numbered.</returns>
    public string? FormatNumber(IReadOnlyList<int> counters, int depth, string? first)
    {
        if (!Enabled || depth > Depth)
        {
            return null;
        }

        string Counter(int level) => level == 1 && first is not null
            ? first
            : counters[level - 1].ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Cut the format after the placeholder of this depth, so a shallow heading shows a shallow number
        var marker = "{" + depth.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
        var index = Format.IndexOf(marker, StringComparison.Ordinal);
        var text = index < 0 ? Format : Format[..(index + marker.Length)];
        if (index < 0)
        {
            return string.Join('.', Enumerable.Range(1, depth).Select(Counter));
        }

        for (var level = 1; level <= counters.Count; level++)
        {
            text = text.Replace(
                "{" + level.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}",
                Counter(level),
                StringComparison.Ordinal);
        }

        return text;
    }
}

/// <summary>
///     Distances by level: one length per level of a list (at most six), where a level beyond the list takes the last
///     length.
/// </summary>
/// <remarks>
///     The record keeps its own read-only copy of the lengths and compares by content, so that two themes read from the
///     same text are equal.
/// </remarks>
internal sealed record LevelGaps
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="LevelGaps"/> record.
    /// </summary>
    /// <param name="values">The lengths in points, one to six, for the levels in order. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="values"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="values"/> is empty or has more than six lengths.</exception>
    public LevelGaps(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        if (copy.Length is < 1 or > MaxLevels)
        {
            throw new ArgumentException($"One to {MaxLevels} lengths are needed but {copy.Length} were given.", nameof(values));
        }

        Values = Array.AsReadOnly(copy);
    }

    /// <summary>
    ///     The most levels that a list of distances may name.
    /// </summary>
    public const int MaxLevels = 6;

    /// <summary>
    ///     Gets the lengths in points for the levels in order: a read-only copy of what the record was made with.
    /// </summary>
    public IReadOnlyList<double> Values { get; }

    /// <summary>
    ///     Gets the length of a level.
    /// </summary>
    /// <param name="level">The level, 1 for the outermost; a level beyond the list takes the last length.</param>
    /// <returns>The length in points.</returns>
    public double For(int level) => Values[Math.Clamp(level, 1, Values.Count) - 1];

    /// <summary>
    ///     Determines whether another list has the same lengths in the same order.
    /// </summary>
    /// <param name="other">The list to compare with.</param>
    /// <returns><see langword="true"/> when the lengths are equal.</returns>
    public bool Equals(LevelGaps? other) => other is not null && Values.SequenceEqual(other.Values);

    /// <summary>
    ///     Gets a hash code that agrees with <see cref="Equals(LevelGaps?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => Values.Aggregate(0, (hash, value) => HashCode.Combine(hash, value));
}

/// <summary>
///     Texts by level: one text per level of a list (at most six), where a level beyond the list has an empty text.
/// </summary>
/// <remarks>
///     The record keeps its own read-only copy of the texts and compares by content, so that two themes read from the
///     same text are equal.
/// </remarks>
internal sealed record LevelSuffixes
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="LevelSuffixes"/> record.
    /// </summary>
    /// <param name="values">The texts for the levels in order, at most six. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="values"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="values"/> has more than six texts.</exception>
    public LevelSuffixes(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        if (copy.Length > MaxLevels)
        {
            throw new ArgumentException($"At most {MaxLevels} texts are allowed but {copy.Length} were given.", nameof(values));
        }

        Values = Array.AsReadOnly(copy);
    }

    /// <summary>
    ///     The most levels that a list of texts may name.
    /// </summary>
    public const int MaxLevels = 6;

    /// <summary>
    ///     Gets the texts for the levels in order: a read-only copy of what the record was made with.
    /// </summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>
    ///     Gets the text of a level.
    /// </summary>
    /// <param name="level">The level, 1 for the outermost.</param>
    /// <returns>The text, or an empty text for a level beyond the list.</returns>
    public string For(int level) => level >= 1 && level <= Values.Count ? Values[level - 1] : string.Empty;

    /// <summary>
    ///     Determines whether another list has the same texts in the same order.
    /// </summary>
    /// <param name="other">The list to compare with.</param>
    /// <returns><see langword="true"/> when the texts are equal.</returns>
    public bool Equals(LevelSuffixes? other) => other is not null && Values.SequenceEqual(other.Values, StringComparer.Ordinal);

    /// <summary>
    ///     Gets a hash code that agrees with <see cref="Equals(LevelSuffixes?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => Values.Aggregate(0, (hash, value) => HashCode.Combine(hash, value));
}

/// <summary>
///     One font file of a custom family beyond its four basic faces: a weight or slant of its own.
/// </summary>
/// <param name="Path">The face file.</param>
/// <param name="Weight">The weight that the slot stands for, 100 to 900.</param>
/// <param name="Italic">Whether the slot is an italic one.</param>
internal sealed record FontFileSpec(string Path, int Weight, bool Italic);

/// <summary>
///     The font files of a custom family, as scope paths.
/// </summary>
/// <param name="Family">The family name as used in styles.</param>
/// <param name="Regular">The regular face file.</param>
/// <param name="Bold">The bold face file, or null.</param>
/// <param name="Italic">The italic face file, or null.</param>
/// <param name="BoldItalic">The bold italic face file, or null.</param>
/// <param name="Others">
///     The files of the other weights (<c>light</c>, <c>extra-bold-italic</c>, and so on), or <see langword="null"/> for
///     none; two specs are equal when these files are the same in the same order.
/// </param>
internal sealed record FontSpec(string Family, string Regular, string? Bold, string? Italic, string? BoldItalic, IReadOnlyList<FontFileSpec>? Others = null)
{
    /// <summary>
    ///     Gets the files of the other weights; empty when there are none.
    /// </summary>
    public IReadOnlyList<FontFileSpec> OtherFaces => Others ?? [];

    /// <summary>
    ///     Determines whether another spec names the same family and files; the files of the other weights compare by value.
    /// </summary>
    /// <param name="other">The spec to compare with.</param>
    /// <returns><see langword="true"/> when the family, the four basic files, and the other files are equal.</returns>
    public bool Equals(FontSpec? other) =>
        other is not null
        && Family == other.Family && Regular == other.Regular && Bold == other.Bold && Italic == other.Italic && BoldItalic == other.BoldItalic
        && OtherFaces.SequenceEqual(other.OtherFaces);

    /// <summary>
    ///     Gets a hash code that agrees with <see cref="Equals(FontSpec?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() =>
        OtherFaces.Aggregate(HashCode.Combine(Family, Regular, Bold, Italic, BoldItalic), (hash, face) => HashCode.Combine(hash, face));
}

/// <summary>
///     The templates that parts use when they name none.
/// </summary>
/// <param name="ContentTemplate">The template of content parts.</param>
/// <param name="CoverTemplate">The template of cover parts.</param>
/// <param name="TocTemplate">The template of table of contents parts.</param>
/// <param name="BlankTemplate">
///     The template of the blank pages that start rules insert, or <see langword="null"/> for the built-in blank page
///     (the geometry of the page before it, no header, no footer).
/// </param>
/// <param name="BackCoverTemplate">The template of back cover parts.</param>
internal sealed record ThemeDefaults(string ContentTemplate, string CoverTemplate, string TocTemplate, string? BlankTemplate = null, string BackCoverTemplate = "back-cover")
{
    /// <summary>
    ///     Gets the built-in defaults.
    /// </summary>
    public static ThemeDefaults Default { get; } = new("body", "cover", "toc");
}
