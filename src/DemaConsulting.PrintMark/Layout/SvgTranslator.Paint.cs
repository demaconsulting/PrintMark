using System.Xml.Linq;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The gradients of <see cref="SvgTranslator"/>: <c>linearGradient</c> and <c>radialGradient</c> as the fill of a shape.
/// </summary>
/// <remarks>
///     <para>
///         A gradient is read once, with the stops and attributes that it takes over from the gradients it refers to by
///         <c>href</c>, and is drawn as a shading of the PDF file (a color that changes along a line or between two circles,
///         in a coordinate system of its own that is carried into the drawing by one transform, so that the units, the
///         <c>gradientTransform</c>, and the transform of the shape are all exact, also when they stretch or skew). The
///         gradient continues with the colors of its end stops beyond its ends, which is the spread method <c>pad</c>, the only
///         one that is drawn; <c>reflect</c> and <c>repeat</c> return a reason, as does a radial gradient whose focal circle
///         is not inside its circle, a stop color that is not a color, and a gradient used as a stroke or as the fill of text.
///     </para>
///     <para>
///         The opacity of a stop (its <c>stop-opacity</c> and the opacity of its color), the <c>fill-opacity</c> of the shape,
///         and its <c>opacity</c> are all carried by the stops, which the PDF file draws with a soft mask under PDF/A-3 (soft
///         masks are not allowed in PDF/A-1, which the library never writes). A gradient with no stop paints nothing, with
///         one stop paints that color, and a gradient whose line has no length or whose circle has no radius paints the color of
///         its last stop, as the SVG definition says.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The most stops that a gradient may have.
    /// </summary>
    internal const int MaxGradientStops = 256;

    /// <summary>
    ///     The most gradients that one gradient may be chained to by <c>href</c>.
    /// </summary>
    private const int MaxGradientChain = 16;

    /// <summary>
    ///     One stop of a gradient as the SVG states it.
    /// </summary>
    /// <param name="Offset">The offset, 0 through 1, never less than the offset before it.</param>
    /// <param name="Color">The color.</param>
    /// <param name="Alpha">The opacity of the stop (that of its color and its <c>stop-opacity</c> together).</param>
    private sealed record GradientStop(double Offset, Rgb Color, double Alpha);

    /// <summary>
    ///     A gradient as the SVG defines it, with the units already applied to the numbers of its line or circle.
    /// </summary>
    /// <param name="Radial">Whether the gradient is radial (otherwise linear).</param>
    /// <param name="ObjectBoundingBox">Whether the numbers are fractions of the bounding box of the shape (otherwise they are in the user space of the shape).</param>
    /// <param name="GradientTransform">The <c>gradientTransform</c>.</param>
    /// <param name="Stops">The stops.</param>
    /// <param name="X1">The x of the start of a linear gradient.</param>
    /// <param name="Y1">The y of the start of a linear gradient.</param>
    /// <param name="X2">The x of the end of a linear gradient.</param>
    /// <param name="Y2">The y of the end of a linear gradient.</param>
    /// <param name="Cx">The x of the center of a radial gradient.</param>
    /// <param name="Cy">The y of the center of a radial gradient.</param>
    /// <param name="R">The radius of a radial gradient.</param>
    /// <param name="Fx">The x of the focal point of a radial gradient.</param>
    /// <param name="Fy">The y of the focal point of a radial gradient.</param>
    /// <param name="Fr">The radius of the focal circle of a radial gradient.</param>
    private sealed record GradientTemplate(
        bool Radial,
        bool ObjectBoundingBox,
        Matrix GradientTransform,
        IReadOnlyList<GradientStop> Stops,
        double X1,
        double Y1,
        double X2,
        double Y2,
        double Cx,
        double Cy,
        double R,
        double Fx,
        double Fy,
        double Fr);

    /// <summary>
    ///     The box of a shape in its own coordinates (its bounding box).
    /// </summary>
    /// <param name="X">The left edge.</param>
    /// <param name="Y">The top edge.</param>
    /// <param name="Width">The width.</param>
    /// <param name="Height">The height.</param>
    private readonly record struct Box(double X, double Y, double Width, double Height);

    /// <summary>
    ///     Works out what a fill that refers to a gradient paints on a shape.
    /// </summary>
    /// <param name="id">The id of the gradient.</param>
    /// <param name="path">The path of the shape in its own coordinates.</param>
    /// <param name="matrix">The transform of the shape into the drawing.</param>
    /// <param name="opacity">The opacity of the fill: the <c>fill-opacity</c> and the opacity of the shape together.</param>
    /// <returns>The color and its opacity when the fill is one color (a gradient of one stop, or of no extent), the gradient when it is a gradient, and neither when nothing is painted.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the gradient is not defined or cannot be drawn exactly, or is used inside a marker.</exception>
    private (Rgb? Color, double Alpha, VectorGradient? Gradient) ResolveGradientFill(string id, PathData path, Matrix matrix, double opacity)
    {
        if (_markerDepth > 0)
        {
            throw new SvgUnsupportedException("the SVG has a marker that is filled with a gradient");
        }

        var template = GetGradient(id);
        var stops = template.Stops;
        if (stops.Count == 0)
        {
            return (null, 1, null);
        }

        // Without a line or a circle that has an extent the area is painted with the color of the last stop
        var last = stops[^1];
        var solid = (Rgb?)last.Color;
        var solidAlpha = last.Alpha * opacity;
        if (stops.Count == 1
            || (!template.Radial && Coincide(template.X1, template.X2) && Coincide(template.Y1, template.Y2))
            || (template.Radial && template.R <= 0))
        {
            return (solid, solidAlpha, null);
        }

        // The numbers of a gradient in the units of the bounding box are fractions of the box of the shape, which a shape
        // without width or height does not have: nothing is painted
        var gradientToUser = template.GradientTransform;
        if (template.ObjectBoundingBox)
        {
            if (PathBounds(path) is not { Width: > 0, Height: > 0 } box)
            {
                return (null, 1, null);
            }

            gradientToUser = new Matrix(box.Width, 0, 0, box.Height, box.X, box.Y).Then(template.GradientTransform);
        }

        var toDrawing = matrix.Then(gradientToUser);
        if (!double.IsFinite(toDrawing.Determinant) || Math.Abs(toDrawing.Determinant) < 1e-12)
        {
            throw new SvgUnsupportedException($"the gradient '{Shorten(id)}' has a transform that cannot be inverted");
        }

        var colorStops = stops
            .Select(stop => new VectorGradientStop(stop.Offset, stop.Color, Math.Clamp(stop.Alpha * opacity, 0, 1)))
            .ToArray();
        var gradient = template.Radial
            ? new VectorGradient(
                VectorGradientKind.Radial,
                CheckCoordinate(template.Fx),
                CheckCoordinate(template.Fy),
                CheckCoordinate(template.Fr),
                CheckCoordinate(template.Cx),
                CheckCoordinate(template.Cy),
                CheckCoordinate(template.R),
                CheckCoordinate(toDrawing.A),
                CheckCoordinate(toDrawing.B),
                CheckCoordinate(toDrawing.C),
                CheckCoordinate(toDrawing.D),
                CheckCoordinate(toDrawing.E),
                CheckCoordinate(toDrawing.F),
                colorStops)
            : new VectorGradient(
                VectorGradientKind.Axial,
                CheckCoordinate(template.X1),
                CheckCoordinate(template.Y1),
                0,
                CheckCoordinate(template.X2),
                CheckCoordinate(template.Y2),
                0,
                CheckCoordinate(toDrawing.A),
                CheckCoordinate(toDrawing.B),
                CheckCoordinate(toDrawing.C),
                CheckCoordinate(toDrawing.D),
                CheckCoordinate(toDrawing.E),
                CheckCoordinate(toDrawing.F),
                colorStops);
        return (null, 1, gradient);
    }

    /// <summary>
    ///     Gets the gradient with an id, reading it the first time.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>The gradient.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the id names no gradient (it is undefined, or a pattern or another paint server) or the gradient cannot be drawn exactly.</exception>
    private GradientTemplate GetGradient(string id)
    {
        if (_gradients.TryGetValue(id, out var known))
        {
            return known;
        }

        if (!_gradientDefinitions.TryGetValue(id, out var definition))
        {
            throw new SvgUnsupportedException($"the SVG paints with '{Shorten(id)}', which is not a linear or radial gradient that it defines (a pattern, another paint server, or nothing)");
        }

        var gradient = ReadGradient(id, definition.Element);
        _gradients[id] = gradient;
        return gradient;
    }

    /// <summary>
    ///     Reads a gradient with everything that it takes over from the gradients it refers to.
    /// </summary>
    /// <param name="id">The id of the gradient, for the reason.</param>
    /// <param name="element">The <c>linearGradient</c> or <c>radialGradient</c> element.</param>
    /// <returns>The gradient.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a spread method other than <c>pad</c>, units that are not understood, a chain that leads back to itself or to another file or to something that is not a gradient, a stop that cannot be read, and the other things that cannot be drawn exactly.</exception>
    private GradientTemplate ReadGradient(string id, XElement element)
    {
        var what = $"the gradient '{Shorten(id)}'";
        var radial = element.Name.LocalName == "radialGradient";

        // The gradients that it refers to by href, in order; an attribute or the stops that it lacks come from the first of
        // them that has one
        var chain = new List<(XElement Element, Dictionary<string, string> Props)> { (element, PropertiesOf(element)) };
        var visited = new HashSet<XElement> { element };
        while (true)
        {
            var props = chain[^1].Props;
            var reference = props.TryGetValue("href", out var plain) ? plain : props.GetValueOrDefault("xlink:href");
            if (reference is null)
            {
                break;
            }

            var target = reference.Trim();
            if (target.Length < 2 || target[0] != '#')
            {
                throw new SvgUnsupportedException($"{what} refers to something that is not an element of the SVG");
            }

            if (!_gradientDefinitions.TryGetValue(target[1..], out var next))
            {
                throw new SvgUnsupportedException($"{what} refers to the gradient '{Shorten(target[1..])}', which it does not define");
            }

            if (!visited.Add(next.Element) || chain.Count >= MaxGradientChain)
            {
                throw new SvgUnsupportedException($"{what} refers to itself or to too many gradients");
            }

            chain.Add((next.Element, PropertiesOf(next.Element)));
        }

        string? Attribute(string name, bool geometry = false)
        {
            foreach (var (candidate, props) in chain)
            {
                // The numbers of a line or a circle are taken from a gradient of the same kind only
                if (geometry && (candidate.Name.LocalName == "radialGradient") != radial)
                {
                    continue;
                }

                if (props.TryGetValue(name, out var value))
                {
                    return value;
                }
            }

            return null;
        }

        if (chain.Any(link => link.Props.TryGetValue("color-interpolation", out var space) && space.Trim() == "linearRGB"))
        {
            throw new SvgUnsupportedException($"{what} blends its colors in linearRGB");
        }

        var spread = Attribute("spreadMethod")?.Trim();
        if (!string.IsNullOrEmpty(spread) && spread != "pad")
        {
            throw new SvgUnsupportedException($"{what} has the spreadMethod '{Shorten(spread)}', and only 'pad' can be drawn as vectors");
        }

        var units = Attribute("gradientUnits")?.Trim();
        if (!string.IsNullOrEmpty(units) && units is not ("objectBoundingBox" or "userSpaceOnUse"))
        {
            throw new SvgUnsupportedException($"{what} has the gradientUnits '{Shorten(units)}'");
        }

        var boundingBox = units != "userSpaceOnUse";
        var transform = Attribute("gradientTransform") is { } transformText ? ParseTransform(transformText) : Matrix.Identity;
        var stops = ReadStops(chain.Select(link => link.Element).FirstOrDefault(link => link.Elements().Any(child => child.Name.LocalName == "stop")), what);

        double Along(string name, string fallback, double size) =>
            GradientNumber(Attribute(name, true) ?? fallback, boundingBox, size, what);

        if (radial)
        {
            var diagonal = Math.Sqrt(((_viewport.Width * _viewport.Width) + (_viewport.Height * _viewport.Height)) / 2);
            var cx = Along("cx", "50%", _viewport.Width);
            var cy = Along("cy", "50%", _viewport.Height);
            var r = Along("r", "50%", diagonal);
            var fx = Attribute("fx", true) is null ? cx : Along("fx", "50%", _viewport.Width);
            var fy = Attribute("fy", true) is null ? cy : Along("fy", "50%", _viewport.Height);
            var fr = Along("fr", "0", diagonal);
            if (r < 0 || fr < 0)
            {
                throw new SvgUnsupportedException($"{what} has a radius that is less than 0");
            }

            // A focal circle outside the circle is a cone, which SVG 1.1 and SVG 2 and the pixel drawing do not agree on
            var distance = Math.Sqrt(((fx - cx) * (fx - cx)) + ((fy - cy) * (fy - cy)));
            if (r > 0 && (distance + fr > r * (1 + 1e-9) || fr >= r))
            {
                throw new SvgUnsupportedException($"{what} has a focal circle that is not inside its circle");
            }

            return new GradientTemplate(true, boundingBox, transform, stops, 0, 0, 0, 0, cx, cy, r, fx, fy, fr);
        }

        return new GradientTemplate(
            false,
            boundingBox,
            transform,
            stops,
            Along("x1", "0%", _viewport.Width),
            Along("y1", "0%", _viewport.Height),
            Along("x2", "100%", _viewport.Width),
            Along("y2", "0%", _viewport.Height),
            0,
            0,
            0,
            0,
            0,
            0);
    }

    /// <summary>
    ///     Reads a number of a gradient: a number, or a percentage.
    /// </summary>
    /// <param name="text">The text of the number.</param>
    /// <param name="boundingBox">Whether the gradient is in the units of the bounding box (a percentage is then a fraction of 1) or in user space (a percentage is a part of the viewport).</param>
    /// <param name="size">The size of the viewport that a percentage in user space is a part of.</param>
    /// <param name="what">What the gradient is, for the reason.</param>
    /// <returns>The number in the units of the gradient.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the text is not a number, or a percentage, or a length in pixels.</exception>
    private static double GradientNumber(string text, bool boundingBox, double size, string what)
    {
        var trimmed = text.Trim();
        if (trimmed.EndsWith('%'))
        {
            var percent = ParseNumber(trimmed[..^1], $"{what} number") / 100;
            return boundingBox ? percent : percent * size;
        }

        return ParseLength(trimmed, $"{what} number");
    }

    /// <summary>
    ///     Reads the stops of a gradient.
    /// </summary>
    /// <param name="element">The gradient that has the stops, or <see langword="null"/> when none of the gradients has.</param>
    /// <param name="what">What the gradient is, for the reason.</param>
    /// <returns>The stops in order, with offsets that never decrease.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a stop whose color or opacity cannot be read, another element among the stops, or more stops than the limit.</exception>
    private List<GradientStop> ReadStops(XElement? element, string what)
    {
        var stops = new List<GradientStop>();
        if (element is null)
        {
            return stops;
        }

        var previous = 0.0;
        foreach (var child in element.Elements())
        {
            var local = child.Name.LocalName;
            if (child.Name.NamespaceName != SvgNamespace || local is "title" or "desc" or "metadata")
            {
                continue;
            }

            if (local != "stop")
            {
                throw new SvgUnsupportedException($"{what} has the element '{Shorten(local)}' among its stops");
            }

            if (stops.Count >= MaxGradientStops)
            {
                throw new SvgUnsupportedException($"{what} has more than {MaxGradientStops} stops");
            }

            var props = PropertiesOf(child);
            var offset = props.TryGetValue("offset", out var offsetText) ? ParseOpacity(offsetText) : 0;
            offset = Math.Max(offset, previous);
            previous = offset;

            // A stop color that is transparent or none has no color of its own: it is black with no opacity
            var color = new Rgb(0, 0, 0);
            var alpha = 1.0;
            if (props.TryGetValue("stop-color", out var colorText))
            {
                var parsed = ParsePaint(colorText, out alpha);
                if (parsed is { } value)
                {
                    color = value;
                }
                else
                {
                    alpha = 0;
                }
            }

            if (props.TryGetValue("stop-opacity", out var opacityText))
            {
                alpha *= ParseOpacity(opacityText);
            }

            stops.Add(new GradientStop(offset, color, alpha));
        }

        return stops;
    }

    /// <summary>
    ///     Tells whether two numbers are the same for the purpose of a line or a circle that has no extent.
    /// </summary>
    /// <param name="a">The first number.</param>
    /// <param name="b">The second number.</param>
    /// <returns><see langword="true"/> when they differ by less than a part in a trillion of the larger.</returns>
    private static bool Coincide(double a, double b) =>
        Math.Abs(a - b) <= 1e-12 * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)));

    /// <summary>
    ///     Finds the bounding box of a path: the smallest box that holds the whole path, curves included (not the stroke).
    /// </summary>
    /// <param name="path">The path in its own coordinates.</param>
    /// <returns>The box, or <see langword="null"/> for a path without a point.</returns>
    private static Box? PathBounds(PathData path)
    {
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;

        void Include(double x, double y)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        var index = 0;
        double currentX = 0, currentY = 0, startX = 0, startY = 0;
        foreach (var verb in path.Verbs)
        {
            switch (verb)
            {
                case PathVerb.MoveTo:
                    currentX = startX = path.Coordinates[index];
                    currentY = startY = path.Coordinates[index + 1];
                    Include(currentX, currentY);
                    index += 2;
                    break;
                case PathVerb.LineTo:
                    currentX = path.Coordinates[index];
                    currentY = path.Coordinates[index + 1];
                    Include(currentX, currentY);
                    index += 2;
                    break;
                case PathVerb.CurveTo:
                    var c = path.Coordinates;
                    Include(c[index + 4], c[index + 5]);

                    // The curve leaves the box of its end points only where it turns around: where the derivative is zero
                    foreach (var t in CurveExtrema(currentX, c[index], c[index + 2], c[index + 4]))
                    {
                        Include(CubicAt(currentX, c[index], c[index + 2], c[index + 4], t), CubicAt(currentY, c[index + 1], c[index + 3], c[index + 5], t));
                    }

                    foreach (var t in CurveExtrema(currentY, c[index + 1], c[index + 3], c[index + 5]))
                    {
                        Include(CubicAt(currentX, c[index], c[index + 2], c[index + 4], t), CubicAt(currentY, c[index + 1], c[index + 3], c[index + 5], t));
                    }

                    currentX = c[index + 4];
                    currentY = c[index + 5];
                    index += 6;
                    break;
                default:
                    currentX = startX;
                    currentY = startY;
                    break;
            }
        }

        return double.IsFinite(minX) ? new Box(minX, minY, maxX - minX, maxY - minY) : null;
    }

    /// <summary>
    ///     Finds where a cubic Bézier curve turns around along one axis.
    /// </summary>
    /// <param name="p0">The coordinate of the start.</param>
    /// <param name="p1">The coordinate of the first control point.</param>
    /// <param name="p2">The coordinate of the second control point.</param>
    /// <param name="p3">The coordinate of the end.</param>
    /// <returns>The parameters strictly between 0 and 1 where the derivative is zero (none, one, or two).</returns>
    private static IEnumerable<double> CurveExtrema(double p0, double p1, double p2, double p3)
    {
        // The derivative is a quadratic a t^2 + b t + c
        var a = (p1 - p0) - (2 * (p2 - p1)) + (p3 - p2);
        var b = 2 * ((p2 - p1) - (p1 - p0));
        var c = p1 - p0;
        if (Math.Abs(a) < 1e-12)
        {
            if (Math.Abs(b) > 1e-12 && -c / b is > 0 and < 1 and var only)
            {
                yield return only;
            }

            yield break;
        }

        var discriminant = (b * b) - (4 * a * c);
        if (discriminant < 0)
        {
            yield break;
        }

        var root = Math.Sqrt(discriminant);
        foreach (var t in new[] { (-b + root) / (2 * a), (-b - root) / (2 * a) }.Where(t => t is > 0 and < 1))
        {
            yield return t;
        }
    }

    /// <summary>
    ///     Evaluates a cubic Bézier curve along one axis.
    /// </summary>
    /// <param name="p0">The coordinate of the start.</param>
    /// <param name="p1">The coordinate of the first control point.</param>
    /// <param name="p2">The coordinate of the second control point.</param>
    /// <param name="p3">The coordinate of the end.</param>
    /// <param name="t">The parameter, 0 through 1.</param>
    /// <returns>The coordinate at <paramref name="t"/>.</returns>
    private static double CubicAt(double p0, double p1, double p2, double p3, double t)
    {
        var u = 1 - t;
        return (u * u * u * p0) + (3 * u * u * t * p1) + (3 * u * t * t * p2) + (t * t * t * p3);
    }
}
