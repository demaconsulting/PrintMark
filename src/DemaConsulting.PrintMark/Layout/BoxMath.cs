using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The arithmetic of page layers: where a box is on a page, and how an image fills its box.
/// </summary>
/// <remarks>
///     <para>
///         A box is resolved against its reference rectangle (the page or the content frame). Lengths in percent are a
///         part of the reference along their own axis (a horizontal length is a part of the width, a vertical length a
///         part of the height). An <see cref="EdgeBox"/> takes any two of left, right, and width (and of top, bottom,
///         and height); a missing size is the automatic size (the height of text) when there is one, otherwise what is
///         left of the reference. An <see cref="AnchorBox"/> attaches a point of the box to the same point of the
///         reference and moves inward from there by the offsets.
///     </para>
///     <para>
///         All members are pure functions.
///     </para>
/// </remarks>
internal static class BoxMath
{
    /// <summary>
    ///     The font size in points that an <c>em</c> is of when the caller gives none: the default size of body text.
    /// </summary>
    public const double DefaultFontSize = 11;

    /// <summary>
    ///     Resolves a box to a rectangle.
    /// </summary>
    /// <remarks>
    ///     Offsets move inward from the edge or anchor they refer to: a negative offset (which would put the box outside
    ///     its reference) counts as zero, and sizes are never negative.
    /// </remarks>
    /// <param name="box">The box.</param>
    /// <param name="page">The rectangle of the page, for boxes that are positioned in the page.</param>
    /// <param name="content">The content frame, for boxes that are positioned in the content.</param>
    /// <param name="autoWidth">The width to use when the box gives none, or <see langword="null"/> for what is left of the reference.</param>
    /// <param name="autoHeight">The height to use when the box gives none, or <see langword="null"/> for what is left of the reference.</param>
    /// <param name="fontSize">The font size in points that a length in <c>em</c> is of; the size of the body text of the theme.</param>
    /// <returns>The rectangle in points from the top-left corner of the page; sizes are never negative.</returns>
    public static Area Resolve(Box box, Area page, Area content, double? autoWidth = null, double? autoHeight = null, double fontSize = DefaultFontSize)
    {
        var reference = box.Of == BoxReference.Content ? content : page;
        return box switch
        {
            EdgeBox edges => ResolveEdges(edges, reference, autoWidth, autoHeight, fontSize),
            AnchorBox anchored => ResolveAnchor(anchored, reference, autoWidth, autoHeight, fontSize),
            _ => reference
        };
    }

    /// <summary>
    ///     Computes the greatest height of a box that takes the height of its content: what the content may grow to before
    ///     it is cut and continued.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A box that is fixed at its top (or that has no vertical edge) is limited by the bottom of the content frame
    ///         and a box that is fixed at its bottom by the top of the content frame, so that the content stays out of the
    ///         margins and, for a bottom edge, out of what is above the frame. A box with both edges and
    ///         <c>height: auto</c> is limited by the space between its edges. An explicit <c>max-height</c> replaces the
    ///         content frame as the limit (the author may let a box leave the frame) but never the space between the edges.
    ///     </para>
    ///     <para>
    ///         The edge that the box is fixed at is not moved: a box whose bottom is in the margin keeps its bottom there
    ///         and grows up from it.
    ///     </para>
    /// </remarks>
    /// <param name="box">The box.</param>
    /// <param name="page">The rectangle of the page.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="fontSize">The font size in points that an <c>em</c> is of.</param>
    /// <returns>The limit in points; never negative (zero when the edge that the box is fixed at is already outside the limit).</returns>
    public static double AutoHeightLimit(Box box, Area page, Area content, double fontSize = DefaultFontSize)
    {
        var reference = box.Of == BoxReference.Content ? content : page;
        double? explicitMax = box.MaxHeight?.ToPoints(reference.Height, fontSize);
        double limit;
        switch (box)
        {
            case EdgeBox { FitHeight: true, Top: { } top, Bottom: { } bottom }:
                var between = Math.Max(0, reference.Height - Math.Max(0, top.ToPoints(reference.Height, fontSize)) - Math.Max(0, bottom.ToPoints(reference.Height, fontSize)));
                return explicitMax is { } cap ? Math.Max(0, Math.Min(between, cap)) : between;
            case EdgeBox { Bottom: { } bottomOnly, Top: null }:
                limit = reference.Bottom - Math.Max(0, bottomOnly.ToPoints(reference.Height, fontSize)) - content.Y;
                break;
            case EdgeBox edges:
                limit = content.Bottom - (reference.Y + Math.Max(0, edges.Top?.ToPoints(reference.Height, fontSize) ?? 0));
                break;
            case AnchorBox anchored:
                var offset = Math.Max(0, anchored.Y.ToPoints(reference.Height, fontSize));
                limit = anchored.Anchor switch
                {
                    Anchor.TopLeft or Anchor.Top or Anchor.TopRight => content.Bottom - (reference.Y + offset),
                    Anchor.BottomLeft or Anchor.Bottom or Anchor.BottomRight => reference.Bottom - offset - content.Y,
                    _ => content.Height
                };
                break;
            default:
                limit = content.Height;
                break;
        }

        return Math.Max(0, explicitMax ?? limit);
    }

    /// <summary>
    ///     Computes where an image is drawn in its box.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="imageWidth">The width of the image in pixels; must be positive.</param>
    /// <param name="imageHeight">The height of the image in pixels; must be positive.</param>
    /// <param name="fit">How the image fills the box.</param>
    /// <param name="focusX">The horizontal focus from 0 (left edge) to 1 (right edge); the part of an overflowing image that stays visible.</param>
    /// <param name="focusY">The vertical focus from 0 (top) to 1 (bottom).</param>
    /// <returns>
    ///     The rectangle that the whole image is drawn in: larger than the box for <see cref="ImageFit.Cover"/> (the
    ///     caller clips to the box), inside it for <see cref="ImageFit.Contain"/>, equal to it for
    ///     <see cref="ImageFit.Stretch"/>.
    /// </returns>
    public static Area FitImage(Area box, double imageWidth, double imageHeight, ImageFit fit, double focusX, double focusY)
    {
        if (fit == ImageFit.Stretch || imageWidth <= 0 || imageHeight <= 0)
        {
            return box;
        }

        var scaleX = box.Width / imageWidth;
        var scaleY = box.Height / imageHeight;
        var scale = fit == ImageFit.Cover ? Math.Max(scaleX, scaleY) : Math.Min(scaleX, scaleY);
        var width = imageWidth * scale;
        var height = imageHeight * scale;

        // The free room (negative for cover) is shared by the focus: 0.5 centers the image
        var fx = Math.Clamp(focusX, 0, 1);
        var fy = Math.Clamp(focusY, 0, 1);
        return new Area(box.X + ((box.Width - width) * fx), box.Y + ((box.Height - height) * fy), width, height);
    }

    /// <summary>
    ///     Resolves a box given by its edges.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="reference">The rectangle the box is positioned in.</param>
    /// <param name="autoWidth">The width when the box gives none, or <see langword="null"/>.</param>
    /// <param name="autoHeight">The height when the box gives none, or <see langword="null"/>.</param>
    /// <param name="fontSize">The font size in points that an <c>em</c> is of.</param>
    /// <returns>The rectangle.</returns>
    private static Area ResolveEdges(EdgeBox box, Area reference, double? autoWidth, double? autoHeight, double fontSize)
    {
        var (x, width) = Axis(box.Left, box.Right, box.Width, reference.Width, autoWidth, fontSize);
        var (y, height) = Axis(box.Top, box.Bottom, box.Height, reference.Height, autoHeight, fontSize, box.MinHeight, box.MaxHeight, box.FitHeight);
        return new Area(reference.X + x, reference.Y + y, width, height);
    }

    /// <summary>
    ///     Resolves one axis of a box given by its edges: any two of start, end, and size.
    /// </summary>
    /// <param name="start">The distance from the start edge, or <see langword="null"/>.</param>
    /// <param name="end">The distance from the end edge, or <see langword="null"/>.</param>
    /// <param name="size">The size, or <see langword="null"/>.</param>
    /// <param name="extent">The size of the reference on this axis in points.</param>
    /// <param name="auto">The size to use when none is given, or <see langword="null"/> for what is left.</param>
    /// <param name="fontSize">The font size in points that an <c>em</c> is of.</param>
    /// <param name="least">The least size, or <see langword="null"/>.</param>
    /// <param name="most">The greatest size, or <see langword="null"/>; it wins when it is smaller than the least size.</param>
    /// <param name="fit">Whether a box with both a start and an end takes the automatic size, anchored at its end, within the space between the edges.</param>
    /// <returns>The position from the start of the reference and the size; the size is never negative and the offsets are never negative.</returns>
    private static (double Start, double Size) Axis(Length? start, Length? end, Length? size, double extent, double? auto, double fontSize, Length? least = null, Length? most = null, bool fit = false)
    {
        // An offset moves inward from its edge: a negative one would put the box outside the reference
        double? s = start is { } startLength ? Math.Max(0, startLength.ToPoints(extent, fontSize)) : null;
        double? e = end is { } endLength ? Math.Max(0, endLength.ToPoints(extent, fontSize)) : null;
        double? z = size?.ToPoints(extent, fontSize);
        double? lo = least?.ToPoints(extent, fontSize);
        double? hi = most?.ToPoints(extent, fontSize);

        // The least size raises a size and the greatest size lowers it; the greatest wins when they disagree
        double Clamp(double value)
        {
            var raised = lo is { } floor ? Math.Max(value, floor) : value;
            return hi is { } ceiling ? Math.Min(raised, ceiling) : raised;
        }

        double position;
        double length;
        if (s is not null && e is not null)
        {
            var between = Math.Max(0, extent - s.Value - e.Value);
            if (fit)
            {
                // The edges are the limit: the box takes the size of its content, at its end edge
                length = Math.Min(Clamp(auto ?? between), between);
                position = extent - e.Value - length;
            }
            else
            {
                position = s.Value;
                length = Clamp(extent - s.Value - e.Value);
            }
        }
        else if (s is not null)
        {
            position = s.Value;
            length = Clamp(z ?? auto ?? (extent - s.Value));
        }
        else if (e is not null)
        {
            length = Clamp(z ?? auto ?? (extent - e.Value));
            position = extent - e.Value - length;
        }
        else
        {
            length = Clamp(z ?? auto ?? extent);
            position = 0;
        }

        return (position, Math.Max(0, length));
    }

    /// <summary>
    ///     Resolves a box attached to a point of its reference.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="reference">The rectangle the box is positioned in.</param>
    /// <param name="autoWidth">The width when the box gives none, or <see langword="null"/>.</param>
    /// <param name="autoHeight">The height when the box gives none, or <see langword="null"/>.</param>
    /// <param name="fontSize">The font size in points that an <c>em</c> is of.</param>
    /// <returns>The rectangle; the offsets move inward and are never negative.</returns>
    private static Area ResolveAnchor(AnchorBox box, Area reference, double? autoWidth, double? autoHeight, double fontSize)
    {
        var width = Math.Max(0, box.Width?.ToPoints(reference.Width, fontSize) ?? autoWidth ?? reference.Width);
        var height = Math.Max(0, box.Height?.ToPoints(reference.Height, fontSize) ?? autoHeight ?? reference.Height);
        if (box.MinHeight is { } least)
        {
            height = Math.Max(height, least.ToPoints(reference.Height, fontSize));
        }

        if (box.MaxHeight is { } most)
        {
            height = Math.Max(0, Math.Min(height, most.ToPoints(reference.Height, fontSize)));
        }

        // Offsets move inward from the anchor; a negative offset would leave the reference and counts as zero
        var dx = Math.Max(0, box.X.ToPoints(reference.Width, fontSize));
        var dy = Math.Max(0, box.Y.ToPoints(reference.Height, fontSize));

        var horizontal = box.Anchor switch
        {
            Anchor.TopLeft or Anchor.Left or Anchor.BottomLeft => -1,
            Anchor.TopRight or Anchor.Right or Anchor.BottomRight => 1,
            _ => 0
        };
        var vertical = box.Anchor switch
        {
            Anchor.TopLeft or Anchor.Top or Anchor.TopRight => -1,
            Anchor.BottomLeft or Anchor.Bottom or Anchor.BottomRight => 1,
            _ => 0
        };

        // Offsets always move inward: right from the left edge, left from the right edge; at the center they shift right/down
        var x = horizontal switch
        {
            -1 => reference.X + dx,
            1 => reference.Right - dx - width,
            _ => reference.X + ((reference.Width - width) / 2) + dx
        };
        var y = vertical switch
        {
            -1 => reference.Y + dy,
            1 => reference.Bottom - dy - height,
            _ => reference.Y + ((reference.Height - height) / 2) + dy
        };
        return new Area(x, y, width, height);
    }
}
