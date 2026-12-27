using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The continuation pages of a signatories layer in the paginator: where the rows of such a page stand, and the border
///     around them.
/// </summary>
/// <remarks>
///     The rows of a continuation page are the signers that did not fit the box of the layer. They stand in the box of the
///     layer, as they do on the layer's own page: at the left edge of the box plus the left padding, at the width of the box
///     less the padding (the paginator laid them out at that width), with the top and bottom padding taken out of the room of
///     the page, and with the border of the layer (or its <c>continuation-border</c>) around the rows that the page actually
///     carries. The repeated title stands inside the box as the first rows, or above it when the layer asks.
/// </remarks>
internal static partial class Paginator
{
    /// <summary>
    ///     What pass 2 needs to place the rows of one continuation page in the box of the layer.
    /// </summary>
    /// <param name="Layer">The layer that the page continues.</param>
    /// <param name="Em">The font size in points that a length in <c>em</c> is of in the box of the layer.</param>
    /// <param name="TitleRows">The number of rows at the top of the page that are the title of the layer (none when it has no title).</param>
    private sealed record ContinuationFrame(SignatoriesLayer Layer, double Em, int TitleRows);

    /// <summary>
    ///     Places the rows of a continuation page in the box of the layer and makes the border around them.
    /// </summary>
    /// <param name="frame">What the page continues.</param>
    /// <param name="template">The template of the page.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="rows">The rows of the page.</param>
    /// <param name="area">The vertical extent of the content area of the page.</param>
    /// <param name="noteHeight">The height of the footnotes at the bottom of the page.</param>
    /// <param name="under">Receives the border when the layer is drawn under the content.</param>
    /// <param name="over">Receives the border when the layer is drawn over the content.</param>
    /// <returns>The placed rows.</returns>
    private static List<PlacedItem> PlaceContinuation(
        ContinuationFrame frame,
        PageTemplate template,
        PageSide side,
        IReadOnlyList<FlowRow> rows,
        (double Top, double Bottom) area,
        double noteHeight,
        List<PlacedItem> under,
        List<PlacedItem> over)
    {
        var layer = frame.Layer;
        var padding = layer.Padding;
        var box = PageLayerPainter.ContinuationBox(layer, template, side, frame.Em);
        var left = box.X + padding.Left;

        // The vertical padding is taken out of the room; the whole block (the title above the box, the padding, the rows, the
        // padding) is moved down by the valign of the template inside what is left
        var room = (Top: area.Top + padding.Top, Bottom: area.Bottom - noteHeight - padding.Bottom);
        var start = area.Top + ValignOffset(template, rows, room);
        var titleRows = layer.ContinuationTitlePosition == ContinuationTitlePosition.Above ? Math.Min(frame.TitleRows, rows.Count) : 0;
        var title = rows.Take(titleRows).ToList();
        var body = rows.Skip(titleRows).ToList();

        // A title above the box stands at the left edge of the box and leaves the space that it leaves below it; the first row
        // of the box then stands under the top padding
        var items = new List<PlacedItem>();
        var boxTop = start;
        if (title.Count > 0)
        {
            items.AddRange(PlaceRows([.. title], box.X, start));
            boxTop = start + Extent(title) + (body.Count > 0 ? body[0].GapBefore : 0);
        }

        items.AddRange(PlaceRows(body, left, boxTop + padding.Top));
        var height = Extent(body);
        if (height > 0 && PageLayerPainter.ContinuationBorderOf(layer) is { } border)
        {
            (layer.Z == LayerZ.Over ? over : under).Add(PageLayerPainter.BorderShape(
                new Area(box.X, boxTop, box.Width, padding.Top + height + padding.Bottom),
                layer.Z == LayerZ.Over,
                layer.Opacity,
                border.Color,
                border.Width));
        }

        return items;
    }

    /// <summary>
    ///     Measures the height that rows take on a page: their heights and the gaps between them (the space above the first
    ///     row counts only when its style keeps it at the top of a page).
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The height in points.</returns>
    private static double Extent(IReadOnlyList<FlowRow> rows) =>
        rows.Select((row, i) => row.Height + (i == 0 ? row.TopSpace : row.GapBefore)).Sum();
}
