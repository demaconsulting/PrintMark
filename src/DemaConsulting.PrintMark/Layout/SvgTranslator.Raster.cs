using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     One element of an SVG that has to be drawn as pixels: the stand-alone SVG text of the element and the size of the image
///     to draw it at.
/// </summary>
/// <param name="Svg">The SVG text: a picture whose <c>viewBox</c> is the region that the filter of the element covers, with the definitions it needs and the element (without its transform, clip, and opacity, which the translator applies to the image).</param>
/// <param name="PixelWidth">The width of the image in pixels, at least 1.</param>
/// <param name="PixelHeight">The height of the image in pixels, at least 1.</param>
/// <param name="Element">The local name of the element, for the note that the picture has an element drawn as pixels.</param>
internal sealed record SvgElementRaster(string Svg, int PixelWidth, int PixelHeight, string Element);

/// <summary>
///     Draws one element of an SVG into pixels (with a transparent background): the way that a picture gets the filter of an
///     element without being drawn as pixels as a whole.
/// </summary>
/// <param name="request">The element to draw and the size of the image.</param>
/// <param name="problem">Receives why the element cannot be drawn, worded to complete "cannot be drawn as pixels: ..." (empty on success).</param>
/// <returns>The image (an RGBA image of the size asked for), or <see langword="null"/> when it cannot be drawn.</returns>
internal delegate PdfImage? SvgElementRasterizer(SvgElementRaster request, out string problem);

/// <summary>
///     The filter on an element of <see cref="SvgTranslator"/>: the element alone is drawn into pixels and placed in the drawing
///     as an image, and everything around it stays vector.
/// </summary>
/// <remarks>
///     <para>
///         A filter (a blur, a shadow, a color change) is a computation on pixels, which paths cannot reproduce. The element that
///         has one is copied out of the picture with the definitions it may refer to (the filters, gradients, clip paths, and
///         markers) and the properties that it inherits, with every property that a style sheet gave it written on the
///         elements themselves (so no style sheet travels with it), made a picture of its own whose <c>viewBox</c> is the filter
///         region in the coordinates of the element, and handed to the rasterizer that the caller supplied (the translator draws
///         no pixels and knows nothing about the program that does). The image comes back with the size that was asked for and
///         is placed over the region by the transform of the element, so a rotated, scaled, or skewed element needs nothing
///         more; the clip path of the element is a vector clip around the image, its opacity is the opacity of the image, and
///         both come after the filter, which is the order of SVG. The element is not drawn as vectors as well, because a filter
///         may change or remove what it is given.
///     </para>
///     <para>
///         The bounding box that a filter region in the units of the box needs is the geometry of the element (not its stroke): the
///         path of a shape, and for a group, text, or an image the boxes of what it draws, which are found by drawing it once
///         without the filter. The image is drawn at four times the resolution of the drawing (384 dpi at the natural size of the
///         picture), reduced so that one element has at most 4 million pixels, a side at most 8192 pixels, and all the elements of
///         a picture at most 16 million; a picture with more than 16 elements that have a filter, or a region that would get
///         less than one pixel for four drawing units, is drawn as pixels as a whole, with the reason, as it was before. So are
///         the filters that this does not draw: one that is not defined, a CSS filter function such as <c>blur()</c>, a filter
///         on an element inside a <c>use</c> or a marker, and a filtered element that contains a <c>use</c>.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The most elements with a filter that one picture may draw as pixels; a picture with more is drawn as pixels as a whole.
    /// </summary>
    internal const int MaxRasterElements = 16;

    /// <summary>
    ///     The most pixels that one element with a filter is drawn with.
    /// </summary>
    internal const long MaxRasterPixelsPerElement = 4_000_000;

    /// <summary>
    ///     The resolution that an element is drawn at, as a multiple of the natural size of the picture (4 is 384 dpi).
    /// </summary>
    internal const double FilterRasterScale = 4;

    /// <summary>
    ///     The smallest number of pixels for a drawing unit that an element is drawn at, after the limits have reduced the
    ///     resolution (one pixel for four units); an element that would get less is not drawn as pixels.
    /// </summary>
    private const double MinRasterDensity = 0.25;

    /// <summary>
    ///     The properties that an element inherits, which the stand-alone picture of a filtered element gets from the elements
    ///     around it.
    /// </summary>
    private static readonly HashSet<string> InheritedNames = new(StringComparer.Ordinal)
    {
        "color", "fill", "fill-opacity", "fill-rule", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
        "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "stroke-opacity", "font-family", "font-style",
        "font-variant", "font-stretch", "text-anchor", "text-rendering", "shape-rendering", "image-rendering", "visibility",
        "marker", "marker-start", "marker-mid", "marker-end", "dominant-baseline", "clip-rule", "color-interpolation",
        "color-interpolation-filters", "direction", "writing-mode", "xml:space", "paint-order", "pointer-events"
    };

    /// <summary>
    ///     The names that an attribute of the copy may have (an ASCII name; a property with a name that is not one, such as a
    ///     custom property of CSS, is left out).
    /// </summary>
    private static readonly Regex AttributeName = new("^[A-Za-z_][A-Za-z0-9_.-]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>
    ///     The names of the elements that a filter may be on besides the shapes: a group, text, and an image.
    /// </summary>
    private static readonly HashSet<string> RasterContainers = new(StringComparer.Ordinal) { "g", "text", "image" };

    /// <summary>
    ///     The draws one element of the SVG into pixels, or <see langword="null"/> when the caller supplied none.
    /// </summary>
    private readonly SvgElementRasterizer? _rasterizer;

    /// <summary>
    ///     How many elements were drawn as pixels so far, and how many pixels they have.
    /// </summary>
    private (int Count, long Pixels) _rasterTotals;

    /// <summary>
    ///     The properties of the elements around the one being read (the root first), which a filtered element inherits from.
    /// </summary>
    private readonly List<Dictionary<string, string>> _ancestors = [];

    /// <summary>
    ///     The definitions that a filtered element may refer to, written as stand-alone elements (found when the first element
    ///     needs them).
    /// </summary>
    private List<XElement>? _rasterDefinitions;

    /// <summary>
    ///     How deep inside the drawing of an element for its bounding box the reading is (0 outside); filters are left out of it.
    /// </summary>
    private int _measureDepth;

    /// <summary>
    ///     Draws a filtered element as pixels: copies it out, finds its filter region, has the rasterizer draw it, and puts the
    ///     image into the drawing. Leaves the reader after the end tag of the element.
    /// </summary>
    /// <param name="r">The reader, on the start element.</param>
    /// <param name="name">The local name of the element.</param>
    /// <param name="props">The properties of the element (without its <c>filter</c> and <c>clip-path</c>).</param>
    /// <param name="filterId">The id of the filter.</param>
    /// <param name="clipId">The id of the clip path of the element, or <see langword="null"/>.</param>
    /// <param name="parent">The style of the parent of the element.</param>
    /// <param name="matrix">The transform of the element into the drawing.</param>
    /// <param name="opacity">The opacity of the element, more than 0.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the element cannot be drawn as pixels (the whole picture is then drawn as pixels).</exception>
    private void RasterizeElement(XmlReader r, string name, Dictionary<string, string> props, string filterId, string? clipId, Style parent, Matrix matrix, double opacity, int depth)
    {
        if (name == "use")
        {
            throw new SvgUnsupportedException("the SVG has a filter on a use element, which cannot be drawn as vectors");
        }

        if (name is not ("rect" or "circle" or "ellipse" or "line" or "polyline" or "polygon" or "path") && !RasterContainers.Contains(name))
        {
            throw new SvgUnsupportedException($"the SVG uses a filter on the element '{name}', which cannot be drawn as vectors");
        }

        var element = CopyElement(r, ref _copyBudget);
        r.Read();
        if (element.DescendantsAndSelf().Any(e => e.Name.NamespaceName == SvgNamespace && e.Name.LocalName == "use"))
        {
            throw new SvgUnsupportedException($"the SVG has a filter on the element '{name}' that uses another element, which cannot be drawn as vectors");
        }

        // The element as it is drawn without its filter, with every property written on it
        var bare = Inline(element, props, true);
        var filter = FilterRegionOf(filterId);
        Box? bounds = null;
        if (!filter.UserSpace || clipId is not null)
        {
            bounds = name is "rect" or "circle" or "ellipse" or "line" or "polyline" or "polygon" or "path"
                ? BoundsOfShape(name, props)
                : BoundsOfContent(bare, parent, depth);
        }

        if (!TryRegion(filter, bounds, out var region))
        {
            // The region has no size, or the bounding box that it is a part of has none: nothing is drawn
            return;
        }

        var raster = Rasterize(name, bare, filterId, parent, matrix, region);
        var clip = BeginClip(clipId, matrix, true, bounds);
        if (clip.Hidden)
        {
            return;
        }

        var placed = matrix.Then(new Matrix(region.Width, 0, 0, region.Height, region.X, region.Y));
        Spend(1);
        _ops.Add(new VectorImage(
            raster,
            CheckCoordinate(placed.A),
            CheckCoordinate(placed.B),
            CheckCoordinate(placed.C),
            CheckCoordinate(placed.D),
            CheckCoordinate(placed.E),
            CheckCoordinate(placed.F),
            opacity));
        EndClip(clip);
    }

    /// <summary>
    ///     Finds the bounding box of a shape in its own coordinates.
    /// </summary>
    /// <param name="name">The local name of the shape.</param>
    /// <param name="props">The properties of the shape.</param>
    /// <returns>The box, or <see langword="null"/> for a shape without a point.</returns>
    private Box? BoundsOfShape(string name, Dictionary<string, string> props)
    {
        var path = BuildShape(name, props, out _);
        return path is null ? null : PathBounds(path);
    }

    /// <summary>
    ///     Finds the bounding box of a group, text, or image by drawing it once, without any filter, in its own coordinates, and
    ///     taking the box of what is drawn (the geometry of the paths, the boxes of the characters from the ascent to the descent
    ///     of the face, and the box of an image).
    /// </summary>
    /// <param name="bare">The element, with the properties written on it and without its transform, clip, opacity, and filter.</param>
    /// <param name="parent">The style of the parent of the element.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    /// <returns>The box, or <see langword="null"/> when nothing is drawn.</returns>
    private Box? BoundsOfContent(XElement bare, Style parent, int depth)
    {
        var (ops, budget, sheet) = (_ops, _budget, _sheet);
        _ops = [];

        // Everything is written on the elements already, so the style sheet must not give them anything again; markers are not
        // part of a bounding box, but a marker is read where it is used, so the shapes of the copy do not draw them here
        _sheet = null;
        _measureDepth++;
        List<IVectorOp> drawn;
        try
        {
            using var reader = bare.CreateReader();
            reader.MoveToContent();
            ProcessElement(reader, parent, Matrix.Identity, depth);
            drawn = _ops;
        }
        finally
        {
            _measureDepth--;
            (_ops, _budget, _sheet) = (ops, budget, sheet);
        }

        double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        void Include(double x, double y)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        foreach (var op in drawn)
        {
            switch (op)
            {
                case VectorPath path:
                    IncludePath(path, Include);
                    break;
                case VectorText text:
                    IncludeText(text, Include);
                    break;
                case VectorImage image:
                    foreach (var (x, y) in new[] { (0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0) })
                    {
                        Include((image.A * x) + (image.C * y) + image.E, (image.B * x) + (image.D * y) + image.F);
                    }

                    break;
            }
        }

        return double.IsFinite(minX) ? new Box(minX, minY, maxX - minX, maxY - minY) : null;
    }

    /// <summary>
    ///     Includes the geometry of a path (the curves by where they turn, not by their control points) in a bounding box.
    /// </summary>
    /// <param name="path">The path as it is drawn (a stroke under a transform of its own is moved through it first).</param>
    /// <param name="include">Adds a point to the box.</param>
    private static void IncludePath(VectorPath path, Action<double, double> include)
    {
        var shape = new PathData();
        var c = path.Coordinates;
        var index = 0;
        foreach (var verb in path.Verbs)
        {
            switch (verb)
            {
                case PathVerb.MoveTo:
                    shape.MoveTo(c[index], c[index + 1]);
                    index += 2;
                    break;
                case PathVerb.LineTo:
                    shape.LineTo(c[index], c[index + 1]);
                    index += 2;
                    break;
                case PathVerb.CurveTo:
                    shape.CurveTo(c[index], c[index + 1], c[index + 2], c[index + 3], c[index + 4], c[index + 5]);
                    index += 6;
                    break;
                default:
                    shape.Close();
                    break;
            }
        }

        if (PathBounds(shape) is not { } box)
        {
            return;
        }

        var t = path.Transform;
        foreach (var (x, y) in new[] { (box.X, box.Y), (box.X + box.Width, box.Y), (box.X + box.Width, box.Y + box.Height), (box.X, box.Y + box.Height) })
        {
            if (t is null)
            {
                include(x, y);
            }
            else
            {
                include((t.A * x) + (t.C * y) + t.E, (t.B * x) + (t.D * y) + t.F);
            }
        }
    }

    /// <summary>
    ///     Includes the box of a run of text (its advance by the ascent and descent of its face) in a bounding box.
    /// </summary>
    /// <param name="text">The run.</param>
    /// <param name="include">Adds a point to the box.</param>
    private static void IncludeText(VectorText text, Action<double, double> include)
    {
        var width = text.Face.MeasureUnkerned(text.Text, text.Size)
            + (text.CharSpacing * text.Text.EnumerateRunes().Count())
            + (text.WordSpacing * text.Text.Count(character => character is ' ' or '\u00A0'));
        var ascent = text.Face.Ascent(text.Size);
        var descent = text.Face.Descent(text.Size);
        foreach (var (x, y) in new[] { (0.0, -ascent), (width, -ascent), (width, descent), (0.0, descent) })
        {
            include((text.A * x) + (text.C * y) + text.E, (text.B * x) + (text.D * y) + text.F);
        }
    }

    /// <summary>
    ///     The region of a filter before it meets the element: its units and the four numbers as written.
    /// </summary>
    /// <param name="UserSpace">Whether the numbers are in the units of the picture (otherwise fractions of the bounding box of the element).</param>
    /// <param name="X">The left edge, or its fraction of the box.</param>
    /// <param name="Y">The top edge, or its fraction of the box.</param>
    /// <param name="Width">The width, or its fraction of the box.</param>
    /// <param name="Height">The height, or its fraction of the box.</param>
    private readonly record struct FilterRegion(bool UserSpace, double X, double Y, double Width, double Height);

    /// <summary>
    ///     Reads the region of a filter: <c>filterUnits</c> and <c>x</c>, <c>y</c>, <c>width</c>, <c>height</c>, with the initial
    ///     region of SVG (10 percent beyond the box on each side) for what is not written.
    /// </summary>
    /// <param name="id">The id of the filter.</param>
    /// <returns>The region.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the filter takes its attributes from another filter, has other units, or has a value that is not a number or a percentage.</exception>
    private FilterRegion FilterRegionOf(string id)
    {
        var props = PropertiesOf(_filterDefinitions[id].Element);
        if (props.ContainsKey("href") || props.ContainsKey("xlink:href"))
        {
            throw new SvgUnsupportedException($"the filter '{Shorten(id)}' refers to another filter, which cannot be drawn as vectors");
        }

        var units = props.TryGetValue("filterUnits", out var unitsText) ? unitsText.Trim() : "objectBoundingBox";
        if (units is not ("objectBoundingBox" or "userSpaceOnUse"))
        {
            throw new SvgUnsupportedException($"the filter '{Shorten(id)}' has the filterUnits '{Shorten(units)}'");
        }

        if (units == "objectBoundingBox")
        {
            return new FilterRegion(false, Fraction(props, "x", -0.1), Fraction(props, "y", -0.1), Fraction(props, "width", 1.2), Fraction(props, "height", 1.2));
        }

        return new FilterRegion(
            true,
            RegionLength(props, "x", -0.1, _viewport.Width),
            RegionLength(props, "y", -0.1, _viewport.Height),
            RegionLength(props, "width", 1.2, _viewport.Width),
            RegionLength(props, "height", 1.2, _viewport.Height));
    }

    /// <summary>
    ///     Reads a length of a filter region in the units of the picture: a number (<c>px</c> allowed) or a percentage of the
    ///     viewport.
    /// </summary>
    /// <param name="props">The properties of the <c>filter</c> element.</param>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="fallback">The fraction of the viewport that an absent attribute is.</param>
    /// <param name="basis">The width or height of the viewport that a percentage is of.</param>
    /// <returns>The length in user units.</returns>
    private static double RegionLength(Dictionary<string, string> props, string name, double fallback, double basis)
    {
        if (!props.TryGetValue(name, out var text))
        {
            return fallback * basis;
        }

        var trimmed = text.Trim();
        return trimmed.EndsWith('%')
            ? ParseNumber(trimmed[..^1], $"attribute '{name}'") / 100 * basis
            : ParseLength(trimmed, $"attribute '{name}'");
    }

    /// <summary>
    ///     Works out the region that the filter covers in the coordinates of the element.
    /// </summary>
    /// <param name="filter">The region as written.</param>
    /// <param name="bounds">The bounding box of the element, or <see langword="null"/> when it has none or was not needed.</param>
    /// <param name="region">Receives the region.</param>
    /// <returns><see langword="false"/> when the region has no size (so nothing is drawn for the element).</returns>
    private static bool TryRegion(FilterRegion filter, Box? bounds, out Box region)
    {
        region = default;
        if (filter.UserSpace)
        {
            region = new Box(filter.X, filter.Y, filter.Width, filter.Height);
        }
        else
        {
            // A box without width or height has nothing to take a fraction of: the element is not drawn
            if (bounds is not { Width: > 0, Height: > 0 } box)
            {
                return false;
            }

            region = new Box(box.X + (filter.X * box.Width), box.Y + (filter.Y * box.Height), filter.Width * box.Width, filter.Height * box.Height);
        }

        if (!double.IsFinite(region.Width) || !double.IsFinite(region.Height) || region.Width <= 0 || region.Height <= 0)
        {
            return false;
        }

        CheckCoordinate(region.X);
        CheckCoordinate(region.Y);
        CheckCoordinate(region.Width);
        CheckCoordinate(region.Height);
        return true;
    }

    /// <summary>
    ///     Has the rasterizer draw the element at the size that the limits allow.
    /// </summary>
    /// <param name="name">The local name of the element.</param>
    /// <param name="bare">The element without its filter, with its properties written on it.</param>
    /// <param name="filterId">The id of the filter.</param>
    /// <param name="parent">The style of the parent of the element.</param>
    /// <param name="matrix">The transform of the element into the drawing.</param>
    /// <param name="region">The region that the filter covers, in the coordinates of the element.</param>
    /// <returns>The image of the region.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when a limit is exceeded or the rasterizer cannot draw the element.</exception>
    private PdfImage Rasterize(string name, XElement bare, string filterId, Style parent, Matrix matrix, Box region)
    {
        if (++_rasterTotals.Count > MaxRasterElements)
        {
            throw new SvgUnsupportedException($"the SVG has more than {MaxRasterElements} elements with a filter, which are drawn as pixels one by one only up to that number");
        }

        // Pixels for a unit of the element: the length of the longer side of the unit square after the transform, at four times
        // the resolution of the drawing, lowered by the limits
        var unit = Math.Max(double.Hypot(matrix.A, matrix.B), double.Hypot(matrix.C, matrix.D));
        if (!double.IsFinite(unit) || unit <= 0)
        {
            throw new SvgUnsupportedException($"the filter on the element '{name}' is under a transform that cannot be drawn");
        }

        var scale = unit * FilterRasterScale;
        var most = Math.Min(MaxRasterPixelsPerElement, ImageLibrary.MaxVectorPixels - _rasterTotals.Pixels);
        if (most < 1)
        {
            throw new SvgUnsupportedException($"the filters of the SVG would need more than {ImageLibrary.MaxVectorPixels / 1_000_000} million pixels together");
        }

        var area = region.Width * region.Height * scale * scale;
        if (area > most)
        {
            scale *= Math.Sqrt(most / area);
        }

        var side = Math.Max(region.Width, region.Height) * scale;
        if (side > ImageLibrary.MaxPixelSide)
        {
            scale *= ImageLibrary.MaxPixelSide / side;
        }

        if (scale < unit * MinRasterDensity)
        {
            throw new SvgUnsupportedException($"the filter on the element '{name}' covers too large a region to be drawn as pixels at a usable resolution");
        }

        var width = (int)Math.Max(1, Math.Floor(region.Width * scale));
        var height = (int)Math.Max(1, Math.Floor(region.Height * scale));
        _rasterTotals.Pixels += (long)width * height;
        var svg = StandAloneSvg(bare, filterId, parent, region, width, height);
        var image = _rasterizer!(new SvgElementRaster(svg, width, height, name), out var problem);
        return image ?? throw new SvgUnsupportedException($"the filter on the element '{name}' cannot be drawn as pixels: {Shorten(problem)}");
    }

    /// <summary>
    ///     Makes the stand-alone SVG of a filtered element: the definitions, the properties that the element inherits, and the
    ///     element with its filter, in a picture whose <c>viewBox</c> is the region of the filter.
    /// </summary>
    /// <param name="bare">The element without its filter, with its properties written on it.</param>
    /// <param name="filterId">The id of the filter.</param>
    /// <param name="parent">The style of the parent of the element, whose font size, weight, and spacing are written as the numbers they were worked out to.</param>
    /// <param name="region">The region of the filter in the coordinates of the element.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <returns>The SVG text.</returns>
    private string StandAloneSvg(XElement bare, string filterId, Style parent, Box region, int width, int height)
    {
        var ns = XNamespace.Get(SvgNamespace);
        var filtered = new XElement(bare);
        filtered.SetAttributeValue("filter", $"url(#{filterId})");

        // What the element inherits from the elements around it; the sizes and the weight are the numbers that were worked out
        // (an em or a percentage of an element above would mean another thing here)
        var inherited = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ancestor in _ancestors)
        {
            foreach (var (key, value) in ancestor)
            {
                if (InheritedNames.Contains(key))
                {
                    inherited[key] = value;
                }
            }
        }

        inherited["font-size"] = Invariant(parent.FontSize);
        inherited["font-weight"] = Invariant(parent.FontWeight);
        inherited["letter-spacing"] = Invariant(parent.LetterSpacing);
        inherited["word-spacing"] = Invariant(parent.WordSpacing);
        var wrapper = new XElement(ns + "g");
        AddAttributes(wrapper, inherited);
        wrapper.Add(filtered);

        var defs = new XElement(ns + "defs");
        foreach (var definition in RasterDefinitions())
        {
            defs.Add(new XElement(definition));
        }

        var svg = new XElement(
            ns + "svg",
            new XAttribute(XNamespace.Xmlns + "xlink", XLinkNamespace),
            new XAttribute("width", width.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("height", height.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("viewBox", $"{Invariant(region.X)} {Invariant(region.Y)} {Invariant(region.Width)} {Invariant(region.Height)}"),
            new XAttribute("preserveAspectRatio", "none"),
            defs,
            wrapper);
        return svg.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>
    ///     Writes a number the way that the SVG that is handed to the rasterizer has it: exact and independent of the culture.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The text of the number.</returns>
    private static string Invariant(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>
    ///     Gets the definitions of the SVG (filters, gradients, clip paths, and markers) as stand-alone elements, with the
    ///     properties that they inherit from where they stand.
    /// </summary>
    /// <returns>The definitions, which are made once.</returns>
    private List<XElement> RasterDefinitions()
    {
        if (_rasterDefinitions is not null)
        {
            return _rasterDefinitions;
        }

        var definitions = new List<XElement>();
        foreach (var table in new[] { _filterDefinitions, _gradientDefinitions, _clipDefinitions, _markerDefinitions })
        {
            foreach (var definition in table.Values)
            {
                var copy = Inline(definition.Element, null, false);
                var around = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var ancestor in definition.AncestorProperties)
                {
                    foreach (var (key, value) in ancestor)
                    {
                        if (InheritedNames.Contains(key) || key is "font-size" or "font-weight" or "letter-spacing" or "word-spacing")
                        {
                            around[key] = value;
                        }
                    }
                }

                // What the definition does not say itself it takes from where it stands (its children inherit it from it)
                foreach (var (key, value) in around)
                {
                    if (AttributeNameOf(key) is { } attribute && copy.Attribute(attribute) is null)
                    {
                        copy.SetAttributeValue(attribute, value);
                    }
                }

                definitions.Add(copy);
            }
        }

        _rasterDefinitions = definitions;
        return definitions;
    }

    /// <summary>
    ///     Copies an element with its content and writes on every element all of its properties (the attributes, the
    ///     declarations of the style sheet, and of its <c>style</c> attribute, as one attribute each), so that the copy needs no
    ///     style sheet. A <c>style</c> element is left out.
    /// </summary>
    /// <param name="source">The element (a copy that was made from the reader).</param>
    /// <param name="given">The properties of the element when they are known (they are the ones that the reader gave), or <see langword="null"/> to work them out.</param>
    /// <param name="isRoot">Whether this is the element that is drawn with the filter, which leaves out what the translator applies itself: its <c>transform</c>, <c>opacity</c>, and <c>style</c>.</param>
    /// <returns>The copy.</returns>
    private XElement Inline(XElement source, Dictionary<string, string>? given, bool isRoot)
    {
        var properties = given ?? PropertiesOf(source);
        var copy = new XElement(source.Name);
        foreach (var (key, value) in properties)
        {
            if (key == "style" || (isRoot && key is "transform" or "opacity" or "clip-path" or "filter"))
            {
                continue;
            }

            AddAttributes(copy, new Dictionary<string, string> { [key] = value });
        }

        foreach (var node in source.Nodes())
        {
            switch (node)
            {
                case XElement child when child.Name.NamespaceName == SvgNamespace && child.Name.LocalName == "style":
                    break;
                case XElement child:
                    copy.Add(Inline(child, null, false));
                    break;
                case XText text:
                    copy.Add(new XText(text.Value));
                    break;
            }
        }

        return copy;
    }

    /// <summary>
    ///     Adds properties to an element as attributes, leaving out the ones that cannot be the name of an attribute.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="properties">The properties by name (<c>xml:space</c> and <c>xlink:href</c> for the attributes of those namespaces).</param>
    private static void AddAttributes(XElement element, Dictionary<string, string> properties)
    {
        foreach (var (key, value) in properties)
        {
            if (AttributeNameOf(key) is { } name)
            {
                element.SetAttributeValue(name, value);
            }
        }
    }

    /// <summary>
    ///     Gets the name of the attribute that a property is written as.
    /// </summary>
    /// <param name="key">The name of the property.</param>
    /// <returns>The name, or <see langword="null"/> for a property that cannot be an attribute.</returns>
    private static XName? AttributeNameOf(string key) =>
        key switch
        {
            "xml:space" => XNamespace.Xml + "space",
            "xlink:href" => XNamespace.Get(XLinkNamespace) + "href",
            _ => AttributeName.IsMatch(key) ? XName.Get(key) : null
        };
}
