using System.Xml.Linq;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The filter of <see cref="SvgTranslator"/> that is drawn as vectors: a flat color box behind a <c>text</c> element; every other
///     filter is drawn for its element as pixels (see <c>SvgTranslator.Raster.cs</c>) or refused.
/// </summary>
/// <remarks>
///     <para>
///         Diagrams that draw a label on top of a line give the label a background with a filter of exactly two primitives,
///         <c>feFlood</c> (the color) and <c>feComposite in="SourceGraphic" operator="over"</c> (the text over the color). Both
///         together paint the filter region, which is the bounding box of the element enlarged or reduced by fractions, in one
///         color and then the text on top of it, which is what a rectangle filled before the text is. Nothing else about a
///         filter can be reproduced with paths, so every other filter (another primitive, another order, a subregion,
///         <c>userSpaceOnUse</c> units, a filter on anything but text, a rotated or faded text) is drawn for its element as pixels
///         when the caller supplies a rasterizer, and otherwise returns a reason and the whole picture falls back to pixels.
///     </para>
///     <para>
///         The bounding box of text is the one that SVG defines and that browsers use: from the start of the text to the end of
///         its advance, and from the ascent to the descent of its font (the box of the characters, not the ink of the glyphs).
///         CanvasNet draws the same filter with the box of the ink of the glyphs, which is smaller; the vector drawing follows
///         the SVG definition, so that a figure looks as its author designed it in a browser.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The most definitions (markers, filters, gradients, clip paths, and elements that <c>use</c> refers to) that one SVG may
    ///     have.
    /// </summary>
    private const int MaxDefinitions = 256;

    /// <summary>
    ///     The filter of a flat background: the region as fractions of the bounding box, and the color it is filled with.
    /// </summary>
    /// <param name="X">The left edge of the region as a fraction of the width of the bounding box, from its left edge.</param>
    /// <param name="Y">The top edge of the region as a fraction of the height of the bounding box, from its top edge.</param>
    /// <param name="Width">The width of the region as a fraction of the width of the bounding box.</param>
    /// <param name="Height">The height of the region as a fraction of the height of the bounding box.</param>
    /// <param name="Color">The flood color.</param>
    /// <param name="Alpha">The opacity of the flood (the color's own opacity times <c>flood-opacity</c>).</param>
    private sealed record FloodFilter(double X, double Y, double Width, double Height, Rgb Color, double Alpha);

    /// <summary>
    ///     An element that the SVG defines for use by reference, with what its properties inherit from.
    /// </summary>
    /// <param name="Element">A copy of the element with its content.</param>
    /// <param name="AncestorProperties">The properties of the elements that contain it, the root first.</param>
    private sealed record DefinitionElement(XElement Element, IReadOnlyList<Dictionary<string, string>> AncestorProperties);

    /// <summary>
    ///     An element that a <c>use</c> element refers to, with the number of elements in it (what using it once costs).
    /// </summary>
    /// <param name="Element">A copy of the element with its content.</param>
    /// <param name="Elements">The number of elements in the copy, including itself.</param>
    private sealed record UseTarget(XElement Element, int Elements);

    /// <summary>
    ///     Reads the <c>filter</c> property of an element and takes it out of the properties.
    /// </summary>
    /// <remarks>
    ///     Without a rasterizer, or for text whose filter is the flat background, the filter is drawn as vectors or the picture is
    ///     refused. With a rasterizer, any other filter on a group, a shape, text, or an image that is a reference to a filter of
    ///     the SVG (<paramref name="rasterId"/>) is drawn for that element as pixels (see <c>RasterizeElement</c>); a filter that
    ///     is not defined or not a reference (a CSS filter function), and a filter inside a <c>use</c> or a marker, still refuse
    ///     the picture.
    /// </remarks>
    /// <param name="name">The local name of the element.</param>
    /// <param name="props">The properties of the element; its <c>filter</c> property is removed.</param>
    /// <param name="rasterId">Receives the id of the filter when the element is to be drawn as pixels (for text, also when the filter is the flat background and could be vectors: whether it is depends on the transform and the opacity of the element), or <see langword="null"/>.</param>
    /// <returns>The flat background to draw behind the text, or <see langword="null"/> when the element has no filter or is drawn as pixels.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a filter that cannot be drawn.</exception>
    private FloodFilter? TakeFilter(string name, Dictionary<string, string> props, out string? rasterId)
    {
        rasterId = null;
        if (!props.TryGetValue("filter", out var value) || NeutralValues.Contains(value.Trim()))
        {
            return null;
        }

        // The filter has no effect on the shape of what a bounding box is taken of: it is left out while that is measured
        if (_measureDepth > 0)
        {
            props.Remove("filter");
            return null;
        }

        if (_rasterizer is null && name != "text")
        {
            throw new SvgUnsupportedException($"the SVG uses a filter on the element '{name}', not on text");
        }

        props.Remove("filter");
        var id = ParseUrlReference(value, "filter");
        if (!_filterDefinitions.TryGetValue(id, out var definition))
        {
            throw new SvgUnsupportedException($"the SVG refers to the filter '{Shorten(id)}', which it does not define");
        }

        // An element is drawn as pixels only where the translator reads it itself, not inside a use or a marker
        var canRaster = _rasterizer is not null && _useStack.Count == 0 && _markerDepth == 0;
        if (name != "text")
        {
            rasterId = canRaster ? id : throw new SvgUnsupportedException($"the SVG uses a filter on the element '{name}' inside a use or a marker, which cannot be drawn as vectors");
            return null;
        }

        if (_filters.TryGetValue(id, out var known))
        {
            rasterId = canRaster ? id : null;
            return known;
        }

        try
        {
            var filter = ReadFilter(id, definition.Element);
            _filters[id] = filter;
            rasterId = canRaster ? id : null;
            return filter;
        }
        catch (SvgUnsupportedException) when (canRaster)
        {
            // Not the flat background: the text is drawn as pixels
            rasterId = id;
            return null;
        }
    }

    /// <summary>
    ///     Reads the definition of a filter that must be exactly a flood and a composite of the source over it.
    /// </summary>
    /// <param name="id">The id of the filter, for the reason.</param>
    /// <param name="element">The <c>filter</c> element.</param>
    /// <returns>The filter.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the filter is anything else.</exception>
    private FloodFilter ReadFilter(string id, XElement element)
    {
        var props = PropertiesOf(element);
        RejectOtherAttributes(props, $"the filter '{Shorten(id)}'", "id", "x", "y", "width", "height", "filterUnits", "primitiveUnits", "color-interpolation-filters", "style");
        if (props.TryGetValue("filterUnits", out var units) && units.Trim() != "objectBoundingBox")
        {
            throw new SvgUnsupportedException($"the filter '{Shorten(id)}' has the filterUnits '{Shorten(units)}'");
        }

        if (props.TryGetValue("primitiveUnits", out var primitiveUnits) && primitiveUnits.Trim() != "userSpaceOnUse")
        {
            throw new SvgUnsupportedException($"the filter '{Shorten(id)}' has the primitiveUnits '{Shorten(primitiveUnits)}'");
        }

        CheckInterpolation(props);

        // The initial region of SVG is 10 percent beyond the box on each side
        var x = Fraction(props, "x", -0.1);
        var y = Fraction(props, "y", -0.1);
        var width = Fraction(props, "width", 1.2);
        var height = Fraction(props, "height", 1.2);
        if (width <= 0 || height <= 0)
        {
            throw new SvgUnsupportedException($"the filter '{Shorten(id)}' has a region without size");
        }

        var primitives = element.Elements().Where(child => child.Name.LocalName is not ("title" or "desc")).ToList();
        if (primitives.Count != 2
            || primitives[0].Name != XName.Get("feFlood", SvgNamespace)
            || primitives[1].Name != XName.Get("feComposite", SvgNamespace))
        {
            throw new SvgUnsupportedException($"the filter '{Shorten(id)}' is not a flood with the source drawn over it");
        }

        var flood = PropertiesOf(primitives[0]);
        RejectOtherAttributes(flood, "the feFlood", "id", "flood-color", "flood-opacity", "result", "color-interpolation-filters", "style");
        CheckInterpolation(flood);
        var color = new Rgb(0, 0, 0);
        var colorAlpha = 1.0;
        if (flood.TryGetValue("flood-color", out var colorText))
        {
            color = ParsePaint(colorText, out colorAlpha) ?? throw new SvgUnsupportedException("the feFlood has no color");
        }

        var opacity = flood.TryGetValue("flood-opacity", out var opacityText) ? ParseOpacity(opacityText) : 1;

        var composite = PropertiesOf(primitives[1]);
        RejectOtherAttributes(composite, "the feComposite", "id", "in", "in2", "operator", "result", "color-interpolation-filters", "style");
        CheckInterpolation(composite);
        if (!composite.TryGetValue("in", out var source) || source.Trim() != "SourceGraphic")
        {
            throw new SvgUnsupportedException("the feComposite does not take the source graphic as its first input");
        }

        // The second input is the result of the flood, which is the previous result unless it is named
        if (composite.TryGetValue("in2", out var second)
            && (!flood.TryGetValue("result", out var result) || second.Trim() != result.Trim()))
        {
            throw new SvgUnsupportedException("the feComposite does not take the flood as its second input");
        }

        if (composite.TryGetValue("operator", out var op) && op.Trim() != "over")
        {
            throw new SvgUnsupportedException($"the feComposite has the operator '{Shorten(op)}'");
        }

        return new FloodFilter(x, y, width, height, color, colorAlpha * opacity);
    }

    /// <summary>
    ///     Checks the <c>color-interpolation-filters</c> value; any of the three keywords is accepted, because a flat color box and
    ///     opaque text come out the same in either color space (only the soft edge of letters can differ in the last digit).
    /// </summary>
    /// <param name="props">The properties of the element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for another value.</exception>
    private static void CheckInterpolation(Dictionary<string, string> props)
    {
        if (props.TryGetValue("color-interpolation-filters", out var value) && value.Trim() is not ("auto" or "sRGB" or "linearRGB"))
        {
            throw new SvgUnsupportedException($"the filter has the color-interpolation-filters '{Shorten(value)}'");
        }
    }

    /// <summary>
    ///     Throws when an element has an attribute that is not on a list of those that are understood.
    /// </summary>
    /// <param name="props">The properties of the element.</param>
    /// <param name="what">What the element is, for the reason.</param>
    /// <param name="allowed">The names of the attributes that are understood.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for the first attribute that is not on the list.</exception>
    private static void RejectOtherAttributes(Dictionary<string, string> props, string what, params string[] allowed)
    {
        var other = props.Keys.FirstOrDefault(name => !allowed.Contains(name, StringComparer.Ordinal));
        if (other is not null)
        {
            throw new SvgUnsupportedException($"{what} has the attribute '{Shorten(other)}', which cannot be drawn as vectors");
        }
    }

    /// <summary>
    ///     Reads a fraction of the bounding box: a number, or a percentage.
    /// </summary>
    /// <param name="props">The properties of the element.</param>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="fallback">The fraction when the attribute is absent.</param>
    /// <returns>The fraction.</returns>
    private static double Fraction(Dictionary<string, string> props, string name, double fallback)
    {
        if (!props.TryGetValue(name, out var text))
        {
            return fallback;
        }

        var trimmed = text.Trim();
        return trimmed.EndsWith('%')
            ? ParseNumber(trimmed[..^1], $"attribute '{name}'") / 100
            : ParseNumber(trimmed, $"attribute '{name}'");
    }

    /// <summary>
    ///     Reads a reference of the form <c>url(#id)</c> (with or without quotes) and nothing else.
    /// </summary>
    /// <param name="value">The value of the property.</param>
    /// <param name="what">The name of the property, for the reason.</param>
    /// <returns>The id.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for anything else, such as a list, a reference to another file, or a fallback color.</exception>
    private static string ParseUrlReference(string value, string what)
    {
        var text = value.Trim();
        if (text.StartsWith("url(", StringComparison.Ordinal) && text.EndsWith(')'))
        {
            var inner = text[4..^1].Trim().Trim('\'', '"').Trim();
            if (inner.Length > 1 && inner[0] == '#' && !inner.Any(char.IsWhiteSpace) && !inner.Contains(')', StringComparison.Ordinal) && !inner.Contains('(', StringComparison.Ordinal))
            {
                return inner[1..];
            }
        }

        throw new SvgUnsupportedException($"the {what} '{Shorten(value)}' is not a reference to an element of the SVG");
    }

    /// <summary>
    ///     Reads the properties of a copied element (its attributes, and the declarations of its <c>style</c> attribute).
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The properties by name.</returns>
    private Dictionary<string, string> PropertiesOf(XElement element)
    {
        using var reader = element.CreateReader();
        reader.MoveToContent();
        return ReadProperties(reader);
    }

    /// <summary>
    ///     Tells whether a transform keeps the horizontal and vertical directions (no turn and no skew, so a box stays a box).
    /// </summary>
    /// <param name="matrix">The transform.</param>
    /// <returns><see langword="true"/> when the transform only scales and moves.</returns>
    private static bool IsAxisAligned(Matrix matrix)
    {
        var tolerance = 1e-9 * Math.Max(Math.Abs(matrix.A) + Math.Abs(matrix.D), 1e-300);
        return Math.Abs(matrix.B) <= tolerance && Math.Abs(matrix.C) <= tolerance;
    }

    /// <summary>
    ///     Adds the filter box behind the text that was just drawn.
    /// </summary>
    /// <param name="filter">The filter.</param>
    /// <param name="cells">The boxes of the runs of the text in the user units of the element.</param>
    /// <param name="matrix">The transform of the element into the drawing.</param>
    /// <param name="first">The position in the operations where the text begins; the box is put before it.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the transform turns or skews the text (the region is then not a rectangle of the drawing).</exception>
    private void EmitFilterBox(FloodFilter filter, List<(double Left, double Top, double Right, double Bottom)> cells, Matrix matrix, int first)
    {
        // An element without characters has no bounding box, and a filter on it draws nothing
        if (cells.Count == 0)
        {
            return;
        }

        var left = cells.Min(cell => cell.Left);
        var top = cells.Min(cell => cell.Top);
        var width = cells.Max(cell => cell.Right) - left;
        var height = cells.Max(cell => cell.Bottom) - top;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var tolerance = 1e-9 * Math.Max(Math.Abs(matrix.A) + Math.Abs(matrix.D), 1e-300);
        if (Math.Abs(matrix.B) > tolerance || Math.Abs(matrix.C) > tolerance)
        {
            throw new SvgUnsupportedException("the SVG turns or skews text that has a filter");
        }

        var alpha = filter.Alpha;
        if (alpha <= 0)
        {
            return;
        }

        var x0 = left + (filter.X * width);
        var y0 = top + (filter.Y * height);
        var x1 = x0 + (filter.Width * width);
        var y1 = y0 + (filter.Height * height);
        var path = RectanglePath(x0, y0, x1 - x0, y1 - y0, 0, 0);
        var coordinates = new double[path.Coordinates.Count];
        for (var i = 0; i + 1 < coordinates.Length; i += 2)
        {
            coordinates[i] = CheckCoordinate((matrix.A * path.Coordinates[i]) + (matrix.C * path.Coordinates[i + 1]) + matrix.E);
            coordinates[i + 1] = CheckCoordinate((matrix.B * path.Coordinates[i]) + (matrix.D * path.Coordinates[i + 1]) + matrix.F);
        }

        Spend(1);
        _ops.Insert(first, new VectorPath(path.Verbs.ToArray(), coordinates, filter.Color, alpha, false, null, 1, 0, VectorCap.Butt, VectorJoin.Miter, 4, [], 0));
    }
}
