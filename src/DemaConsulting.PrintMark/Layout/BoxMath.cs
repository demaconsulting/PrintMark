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
    ///     Resolves a box to a rectangle.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="page">The rectangle of the page, for boxes that are positioned in the page.</param>
    /// <param name="content">The content frame, for boxes that are positioned in the content.</param>
    /// <param name="autoWidth">The width to use when the box gives none, or <see langword="null"/> for what is left of the reference.</param>
    /// <param name="autoHeight">The height to use when the box gives none, or <see langword="null"/> for what is left of the reference.</param>
    /// <returns>The rectangle in points from the top-left corner of the page; sizes are never negative.</returns>
    public static Area Resolve(Box box, Area page, Area content, double? autoWidth = null, double? autoHeight = null)
    {
        var reference = box.Of == BoxReference.Content ? content : page;
        return box switch
        {
            EdgeBox edges => ResolveEdges(edges, reference, autoWidth, autoHeight),
            AnchorBox anchored => ResolveAnchor(anchored, reference, autoWidth, autoHeight),
            _ => reference
        };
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

    private static Area ResolveEdges(EdgeBox box, Area reference, double? autoWidth, double? autoHeight)
    {
        var (x, width) = Axis(box.Left, box.Right, box.Width, reference.Width, autoWidth);
        var (y, height) = Axis(box.Top, box.Bottom, box.Height, reference.Height, autoHeight);
        return new Area(reference.X + x, reference.Y + y, width, height);
    }

    private static (double Start, double Size) Axis(Length? start, Length? end, Length? size, double extent, double? auto)
    {
        double? s = start?.ToPoints(extent);
        double? e = end?.ToPoints(extent);
        double? z = size?.ToPoints(extent);
        double position;
        double length;
        if (s is not null && e is not null)
        {
            position = s.Value;
            length = extent - s.Value - e.Value;
        }
        else if (s is not null)
        {
            position = s.Value;
            length = z ?? auto ?? (extent - s.Value);
        }
        else if (e is not null)
        {
            length = z ?? auto ?? (extent - e.Value);
            position = extent - e.Value - length;
        }
        else
        {
            length = z ?? auto ?? extent;
            position = 0;
        }

        return (position, Math.Max(0, length));
    }

    private static Area ResolveAnchor(AnchorBox box, Area reference, double? autoWidth, double? autoHeight)
    {
        var width = Math.Max(0, box.Width?.ToPoints(reference.Width) ?? autoWidth ?? reference.Width);
        var height = Math.Max(0, box.Height?.ToPoints(reference.Height) ?? autoHeight ?? reference.Height);
        var dx = box.X.ToPoints(reference.Width);
        var dy = box.Y.ToPoints(reference.Height);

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
