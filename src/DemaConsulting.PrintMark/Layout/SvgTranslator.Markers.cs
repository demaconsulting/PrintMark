using System.Xml;
using System.Xml.Linq;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The markers of <see cref="SvgTranslator"/>: the arrowheads and other end shapes that <c>marker-start</c>,
///     <c>marker-mid</c>, and <c>marker-end</c> put on a <c>path</c>, <c>line</c>, <c>polyline</c>, or <c>polygon</c>.
/// </summary>
/// <remarks>
///     <para>
///         A marker is read once (its content becomes drawing operations in the coordinates of the marker) and placed at every
///         vertex that refers to it: moved to the vertex, turned by the direction of the path there (<c>orient</c>), scaled by the
///         stroke width of the shape (<c>markerUnits</c>), shifted so that its reference point (<c>refX</c>, <c>refY</c>) sits on
///         the vertex, and mapped from its <c>viewBox</c> to its <c>markerWidth</c> by <c>markerHeight</c> box. Unless the marker
///         says <c>overflow="visible"</c>, everything outside that box is cut off, which is done with a clip that turns and
///         scales with the marker. The direction at a vertex is the one that the SVG definition gives: the direction of the
///         segment at an end, the middle of the directions of the two segments at a corner, and for a closed subpath the middle
///         of the closing segment and the first segment at its start and end.
///     </para>
///     <para>
///         Markers make a picture fall back when they are used in a way that cannot be drawn exactly: a reference to something
///         that is not defined, a marker that uses a marker (which also rules out a marker that refers to itself), a
///         <c>preserveAspectRatio</c> other than the default, an unknown <c>orient</c>, <c>markerUnits</c>, or
///         <c>overflow</c>, and an opacity on a shape that has markers (markers are part of the shape's group). A stroked
///         marker under a transform that scales unevenly or skews is drawn with its strokes under that transform (see
///         <c>EmitPath</c>), and a marker under a transform that has no inverse is not drawn.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     How a marker is turned at a vertex.
    /// </summary>
    private enum MarkerOrient
    {
        /// <summary>The marker is turned by a fixed angle.</summary>
        Fixed,

        /// <summary>The marker is turned along the path.</summary>
        Auto,

        /// <summary>The marker is turned along the path, and the marker at the start is turned around.</summary>
        AutoStartReverse
    }

    /// <summary>
    ///     A marker that was read: its content as operations in its own coordinates, and where and how it is placed.
    /// </summary>
    /// <param name="Ops">The operations of the content in the coordinates of the marker (its <c>viewBox</c>), with no clip.</param>
    /// <param name="Width">The width of the marker box (<c>markerWidth</c>) in marker units.</param>
    /// <param name="Height">The height of the marker box (<c>markerHeight</c>) in marker units.</param>
    /// <param name="ViewBox">The transform from the coordinates of the content to the marker box.</param>
    /// <param name="RefX">The x position of the reference point in the marker box.</param>
    /// <param name="RefY">The y position of the reference point in the marker box.</param>
    /// <param name="Orient">How the marker is turned.</param>
    /// <param name="Angle">The fixed angle in radians (for <see cref="MarkerOrient.Fixed"/>).</param>
    /// <param name="UserSpace">Whether the marker is measured in the user units of the shape (otherwise it is scaled by the stroke width).</param>
    /// <param name="Clip">Whether the content is cut off at the marker box.</param>
    /// <param name="HasStroke">Whether the content has a stroke (which needs a transform that scales evenly).</param>
    private sealed record MarkerTemplate(
        IReadOnlyList<IVectorOp> Ops,
        double Width,
        double Height,
        Matrix ViewBox,
        double RefX,
        double RefY,
        MarkerOrient Orient,
        double Angle,
        bool UserSpace,
        bool Clip,
        bool HasStroke);

    /// <summary>
    ///     A vertex of a path with the direction a marker is turned to.
    /// </summary>
    /// <param name="X">The x coordinate in the coordinates of the shape.</param>
    /// <param name="Y">The y coordinate in the coordinates of the shape.</param>
    /// <param name="Angle">The direction of the path at the vertex in radians (0 points along the x axis).</param>
    private readonly record struct MarkerVertex(double X, double Y, double Angle);

    /// <summary>
    ///     A direction in the coordinates of a shape (not normalized).
    /// </summary>
    /// <param name="X">The x part.</param>
    /// <param name="Y">The y part.</param>
    private readonly record struct Direction(double X, double Y);

    /// <summary>
    ///     A command of a path with the directions at its ends.
    /// </summary>
    /// <param name="Kind">Whether it moves, draws, or closes (every drawing command is <see cref="PathVerb.LineTo"/> here).</param>
    /// <param name="EndX">The x coordinate where it ends.</param>
    /// <param name="EndY">The y coordinate where it ends.</param>
    /// <param name="Start">The direction at its start, or <see langword="null"/> when it has none (a move, or no length).</param>
    /// <param name="End">The direction at its end, or <see langword="null"/> when it has none.</param>
    private sealed record PathCommand(PathVerb Kind, double EndX, double EndY, Direction? Start, Direction? End);

    /// <summary>
    ///     Finds the markers, filters, gradients, clip paths, and the elements that <c>use</c> refers to, before anything is
    ///     drawn.
    /// </summary>
    /// <remarks>
    ///     A shape may refer to a definition that comes further on in the document, so the definitions are all read first, each
    ///     as a copy of its element with the properties of the elements around it (a marker draws with what it inherits from its
    ///     own surroundings, not from the shape). A definition with an id that was used before is ignored, as browsers do. An
    ///     element is copied only when it is a definition or when a <c>use</c> element refers to its id (see
    ///     <see cref="ScanDocument"/>), and the copies together are limited, so a document is never read into memory whole.
    /// </remarks>
    /// <param name="svg">The SVG text.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the SVG is nested too deeply or defines too many definitions or too much content for reuse.</exception>
    private void CollectDefinitions(string svg)
    {
        using var stringReader = new StringReader(svg);
        using var reader = XmlReader.Create(stringReader, CreateReaderSettings());
        var ancestors = new List<Dictionary<string, string>>();
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            var depth = reader.Depth;
            if (depth > MaxDepth)
            {
                throw new SvgUnsupportedException("the SVG is nested too deeply");
            }

            var props = ReadProperties(reader);
            if (ancestors.Count > depth)
            {
                ancestors.RemoveRange(depth, ancestors.Count - depth);
            }

            var isSvg = reader.NamespaceURI == SvgNamespace;
            var hasId = props.TryGetValue("id", out var id) && id.Length > 0;
            if (isSvg && IsDefinition(reader.LocalName))
            {
                var target = DefinitionsOf(reader.LocalName);
                var copy = CopyElement(reader, ref _copyBudget);
                if (hasId && !target.ContainsKey(id!))
                {
                    CountDefinition();
                    target[id!] = new DefinitionElement(copy, ancestors.ToArray());
                }

                continue;
            }

            if (isSvg && hasId && _useIds.Contains(id!) && !_useTargets.ContainsKey(id!))
            {
                var copy = CopyElement(reader, ref _copyBudget);
                CountDefinition();
                _useTargets[id!] = new UseTarget(copy, copy.DescendantsAndSelf().Count());
                RegisterNested(copy, ancestors);
                continue;
            }

            ancestors.Add(props);
        }
    }

    /// <summary>
    ///     Tells whether an element is one of the definitions that are drawn only where something refers to them.
    /// </summary>
    /// <param name="localName">The local name of the element.</param>
    /// <returns><see langword="true"/> for a marker, filter, gradient, or clip path.</returns>
    private static bool IsDefinition(string localName) =>
        localName is "marker" or "filter" or "linearGradient" or "radialGradient" or "clipPath";

    /// <summary>
    ///     Gets the table that the definitions of an element name go into.
    /// </summary>
    /// <param name="localName">The local name of a definition (see <see cref="IsDefinition"/>).</param>
    /// <returns>The table by id.</returns>
    private Dictionary<string, DefinitionElement> DefinitionsOf(string localName) =>
        localName switch
        {
            "marker" => _markerDefinitions,
            "filter" => _filterDefinitions,
            "clipPath" => _clipDefinitions,
            _ => _gradientDefinitions
        };

    /// <summary>
    ///     Counts a definition against the limit of one SVG.
    /// </summary>
    /// <exception cref="SvgUnsupportedException">Thrown when the SVG defines more than <see cref="MaxDefinitions"/>.</exception>
    private void CountDefinition()
    {
        if (++_definitionCount > MaxDefinitions)
        {
            throw new SvgUnsupportedException("the SVG defines too many markers, filters, gradients, clip paths, and reused elements");
        }
    }

    /// <summary>
    ///     Finds the definitions and the elements that <c>use</c> refers to inside a copy of an element that was taken because it
    ///     is used: the walk that found it did not go into it.
    /// </summary>
    /// <param name="root">The copy.</param>
    /// <param name="outer">The properties of the elements around the original, the root first.</param>
    private void RegisterNested(XElement root, List<Dictionary<string, string>> outer)
    {
        foreach (var element in root.Descendants())
        {
            if (element.Name.NamespaceName != SvgNamespace || (string?)element.Attribute("id") is not { Length: > 0 } id)
            {
                continue;
            }

            var local = element.Name.LocalName;
            if (IsDefinition(local))
            {
                var target = DefinitionsOf(local);
                if (!target.ContainsKey(id))
                {
                    CountDefinition();
                    var around = outer.Concat(element.Ancestors().Reverse().Select(PropertiesOf)).ToArray();
                    target[id] = new DefinitionElement(element, around);
                }
            }
            else if (_useIds.Contains(id) && !_useTargets.ContainsKey(id))
            {
                CountDefinition();
                _useTargets[id] = new UseTarget(element, element.DescendantsAndSelf().Count());
            }
        }
    }

    /// <summary>
    ///     Copies the element the reader is on, with its content, into a tree, and leaves the reader on its end tag.
    /// </summary>
    /// <param name="reader">The reader, on a start element.</param>
    /// <param name="budget">The number of elements that may still be copied; reduced by the elements of the copy.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the element is nested too deeply or the copies are more than the limit.</exception>
    private static XElement CopyElement(XmlReader reader, ref int budget)
    {
        using var subtree = reader.ReadSubtree();
        XElement? root = null;
        XElement? current = null;
        while (subtree.Read())
        {
            switch (subtree.NodeType)
            {
                case XmlNodeType.Element:
                    if (subtree.Depth > MaxDepth)
                    {
                        throw new SvgUnsupportedException("the SVG is nested too deeply");
                    }

                    if (--budget < 0)
                    {
                        throw new SvgUnsupportedException("the SVG defines too much content for reuse");
                    }

                    var element = new XElement(XName.Get(subtree.LocalName, subtree.NamespaceURI));
                    if (subtree.MoveToFirstAttribute())
                    {
                        do
                        {
                            if (subtree.NamespaceURI != "http://www.w3.org/2000/xmlns/")
                            {
                                element.Add(new XAttribute(XName.Get(subtree.LocalName, subtree.NamespaceURI), subtree.Value));
                            }
                        }
                        while (subtree.MoveToNextAttribute());
                        subtree.MoveToElement();
                    }

                    current?.Add(element);
                    root ??= element;
                    if (!subtree.IsEmptyElement)
                    {
                        current = element;
                    }

                    break;
                case XmlNodeType.EndElement:
                    current = current?.Parent;
                    break;
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    current?.Add(new XText(subtree.Value));
                    break;
            }
        }

        return root ?? throw new SvgUnsupportedException("the SVG has an element that cannot be read");
    }

    /// <summary>
    ///     Reads the value of a <c>marker-start</c>, <c>marker-mid</c>, <c>marker-end</c>, or <c>marker</c> property.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The id of the marker, or <see langword="null"/> for <c>none</c>.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the value is neither <c>none</c> nor a reference to an element of the SVG.</exception>
    private static string? ParseMarkerReference(string value) =>
        value.Trim() == "none" ? null : ParseUrlReference(value, "marker");

    /// <summary>
    ///     Gets the marker with an id, reading it the first time.
    /// </summary>
    /// <param name="id">The id of the marker.</param>
    /// <returns>The marker.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the marker is not defined or cannot be drawn exactly.</exception>
    private MarkerTemplate GetMarker(string id)
    {
        if (_markerTemplates.TryGetValue(id, out var known))
        {
            return known;
        }

        if (!_markerDefinitions.TryGetValue(id, out var definition))
        {
            throw new SvgUnsupportedException($"the SVG refers to the marker '{Shorten(id)}', which it does not define");
        }

        var marker = ReadMarker(id, definition);
        _markerTemplates[id] = marker;
        return marker;
    }

    /// <summary>
    ///     Reads a marker: its attributes and its content.
    /// </summary>
    /// <param name="id">The id of the marker, for the reason.</param>
    /// <param name="definition">The definition.</param>
    /// <returns>The marker.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the marker cannot be drawn exactly.</exception>
    private MarkerTemplate ReadMarker(string id, DefinitionElement definition)
    {
        var what = $"the marker '{Shorten(id)}'";
        var props = PropertiesOf(definition.Element);
        RejectUnsupported(props);
        if (props.ContainsKey("transform"))
        {
            throw new SvgUnsupportedException($"{what} has a transform");
        }

        if (props.TryGetValue("preserveAspectRatio", out var aspect) && aspect.Trim() is not ("xMidYMid" or "xMidYMid meet" or ""))
        {
            throw new SvgUnsupportedException($"{what} uses the preserveAspectRatio '{Shorten(aspect)}'");
        }

        var userSpace = false;
        if (props.TryGetValue("markerUnits", out var units))
        {
            userSpace = units.Trim() switch
            {
                "userSpaceOnUse" => true,
                "strokeWidth" => false,
                _ => throw new SvgUnsupportedException($"{what} has the markerUnits '{Shorten(units)}'")
            };
        }

        // Without the overflow property a marker is cut off at its box
        var clip = true;
        if (props.TryGetValue("overflow", out var overflow))
        {
            clip = overflow.Trim() switch
            {
                "hidden" or "scroll" => true,
                "visible" or "auto" => false,
                _ => throw new SvgUnsupportedException($"{what} has the overflow '{Shorten(overflow)}'")
            };
        }
        var (orient, angle) = ParseOrient(props, what);
        var width = Length(props, "markerWidth", 3);
        var height = Length(props, "markerHeight", 3);
        var refX = Length(props, "refX", 0);
        var refY = Length(props, "refY", 0);
        var viewBox = ReadViewBox(props, width, height, what);

        // A marker without a box is not drawn
        if (width <= 0 || height <= 0)
        {
            return new MarkerTemplate([], 0, 0, viewBox, 0, 0, orient, angle, userSpace, clip, false);
        }

        // The marker draws with what its own surroundings give it, not with what the shape has
        var style = Style.Initial;
        foreach (var ancestor in definition.AncestorProperties)
        {
            RejectUnsupported(ancestor);
            style = Inherit(style, ancestor);
        }

        style = Inherit(style, props);

        var outer = _ops;
        _ops = [];
        _markerDepth++;
        List<IVectorOp> content;
        try
        {
            using var reader = definition.Element.CreateReader();
            reader.MoveToContent();
            ReadChildren(reader, style, Matrix.Identity, 1);
            content = _ops;
        }
        finally
        {
            _ops = outer;
            _markerDepth--;
        }

        var refPointX = (viewBox.A * refX) + (viewBox.C * refY) + viewBox.E;
        var refPointY = (viewBox.B * refX) + (viewBox.D * refY) + viewBox.F;
        return new MarkerTemplate(
            content,
            width,
            height,
            viewBox,
            refPointX,
            refPointY,
            orient,
            angle,
            userSpace,
            clip,
            content.Any(op => op is VectorPath { Stroke: not null }));
    }

    /// <summary>
    ///     Reads the <c>orient</c> attribute of a marker.
    /// </summary>
    /// <param name="props">The properties of the marker.</param>
    /// <param name="what">What the marker is, for the reason.</param>
    /// <returns>How the marker is turned and, for a fixed angle, the angle in radians.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a value that is not <c>auto</c>, <c>auto-start-reverse</c>, or an angle in degrees.</exception>
    private static (MarkerOrient Orient, double Angle) ParseOrient(Dictionary<string, string> props, string what)
    {
        if (!props.TryGetValue("orient", out var text))
        {
            return (MarkerOrient.Fixed, 0);
        }

        var value = text.Trim();
        if (value == "auto")
        {
            return (MarkerOrient.Auto, 0);
        }

        if (value == "auto-start-reverse")
        {
            return (MarkerOrient.AutoStartReverse, 0);
        }

        var degrees = value.EndsWith("deg", StringComparison.Ordinal) ? value[..^3] : value;
        if (!double.TryParse(degrees, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
        {
            throw new SvgUnsupportedException($"{what} has the orient '{Shorten(text)}'");
        }

        return (MarkerOrient.Fixed, number * Math.PI / 180);
    }

    /// <summary>
    ///     Reads the <c>viewBox</c> of a marker and builds the transform into its box (centered, whole content visible).
    /// </summary>
    /// <param name="props">The properties of the marker.</param>
    /// <param name="width">The width of the marker box.</param>
    /// <param name="height">The height of the marker box.</param>
    /// <param name="what">What the marker is, for the reason.</param>
    /// <returns>The transform; the identity when the marker has no <c>viewBox</c>.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the <c>viewBox</c> is not four numbers with a size.</exception>
    private static Matrix ReadViewBox(Dictionary<string, string> props, double width, double height, string what)
    {
        if (!props.TryGetValue("viewBox", out var text))
        {
            return Matrix.Identity;
        }

        var box = ParseNumberList(text, "viewBox", ViewBoxNumbers);
        if (box.Count != 4 || box[2] <= 0 || box[3] <= 0)
        {
            throw new SvgUnsupportedException($"{what} has a viewBox that is not valid");
        }

        if (width <= 0 || height <= 0)
        {
            return Matrix.Identity;
        }

        var scale = Math.Min(width / box[2], height / box[3]);
        return new Matrix(scale, 0, 0, scale, ((width - (box[2] * scale)) / 2) - (box[0] * scale), ((height - (box[3] * scale)) / 2) - (box[1] * scale));
    }

    /// <summary>
    ///     Draws the markers of a shape: the start marker, the middle markers, and the end marker.
    /// </summary>
    /// <remarks>
    ///     The markers belong to the whole shape, as the SVG definition and the pixel drawing of CanvasNet have it: the start
    ///     marker is at the first vertex of the path, the end marker at its last vertex, and the middle marker at every other
    ///     vertex, including the end of a subpath and the start of the next one. A subpath has no markers of its own.
    /// </remarks>
    /// <param name="path">The path of the shape in its own coordinates.</param>
    /// <param name="style">The style of the shape, which names the markers and gives the stroke width.</param>
    /// <param name="matrix">The transform of the shape.</param>
    /// <param name="opacity">The opacity of the shape.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the markers cannot be drawn exactly.</exception>
    private void DrawMarkers(PathData path, Style style, Matrix matrix, double opacity)
    {
        if (style.MarkerStart is null && style.MarkerMid is null && style.MarkerEnd is null)
        {
            return;
        }

        if (_markerDepth > 0)
        {
            throw new SvgUnsupportedException("the SVG has a marker that uses markers");
        }

        var start = style.MarkerStart is null ? null : GetMarker(style.MarkerStart);
        var mid = style.MarkerMid is null ? null : GetMarker(style.MarkerMid);
        var end = style.MarkerEnd is null ? null : GetMarker(style.MarkerEnd);
        if (opacity < 1)
        {
            throw new SvgUnsupportedException("the SVG has an opacity on a shape that has markers");
        }

        var vertices = ComputeVertices(path);
        if (vertices.Count < 2)
        {
            throw new SvgUnsupportedException("the SVG has markers on a path with a single point");
        }

        if (start is not null)
        {
            Place(start, vertices[0], true, style, matrix);
        }

        if (mid is not null)
        {
            for (var i = 1; i < vertices.Count - 1; i++)
            {
                Place(mid, vertices[i], false, style, matrix);
            }
        }

        if (end is not null)
        {
            Place(end, vertices[^1], false, style, matrix);
        }
    }

    /// <summary>
    ///     Places one marker at a vertex.
    /// </summary>
    /// <param name="marker">The marker.</param>
    /// <param name="vertex">The vertex.</param>
    /// <param name="isStart">Whether this is the start marker (which <c>auto-start-reverse</c> turns around).</param>
    /// <param name="style">The style of the shape.</param>
    /// <param name="matrix">The transform of the shape.</param>
    private void Place(MarkerTemplate marker, MarkerVertex vertex, bool isStart, Style style, Matrix matrix)
    {
        var scale = marker.UserSpace ? 1 : style.StrokeWidth;
        if (marker.Ops.Count == 0 || scale <= 0)
        {
            return;
        }

        var angle = marker.Orient switch
        {
            MarkerOrient.Auto => vertex.Angle,
            MarkerOrient.AutoStartReverse => isStart ? vertex.Angle + Math.PI : vertex.Angle,
            _ => marker.Angle
        };

        // From the marker box: the reference point to the origin, scaled, turned, moved to the vertex, then the shape's own
        // transform; the content has the transform of its view box in front of that
        var (sin, cos) = Math.SinCos(angle);
        var box = matrix
            .Then(new Matrix(1, 0, 0, 1, vertex.X, vertex.Y))
            .Then(new Matrix(cos, sin, -sin, cos, 0, 0))
            .Then(new Matrix(scale, 0, 0, scale, 0, 0))
            .Then(new Matrix(1, 0, 0, 1, -marker.RefX, -marker.RefY));
        var content = box.Then(marker.ViewBox);

        // Under a transform that scales unevenly or skews, the stroke of the marker is drawn under that transform (see
        // EmitPath), and under one that squashes the marker to a line nothing is drawn
        if (marker.HasStroke && content.IsSingular)
        {
            return;
        }

        Spend(marker.Ops.Count + 1);
        if (marker.Clip)
        {
            var rectangle = RectanglePath(0, 0, marker.Width, marker.Height, 0, 0);
            _ops.Add(new VectorClipStart(rectangle.Verbs.ToArray(), TransformCoordinates(rectangle.Coordinates, box)));
        }

        foreach (var op in marker.Ops)
        {
            var placed = Transform(op, content);
            Spend(placed.Count - 1);
            _ops.AddRange(placed);
        }

        if (marker.Clip)
        {
            _ops.Add(new VectorClipEnd());
        }
    }

    /// <summary>
    ///     Applies a transform to coordinate pairs.
    /// </summary>
    /// <param name="coordinates">The coordinate pairs (x then y).</param>
    /// <param name="matrix">The transform.</param>
    /// <returns>The transformed coordinates.</returns>
    private static double[] TransformCoordinates(IReadOnlyList<double> coordinates, Matrix matrix)
    {
        var result = new double[coordinates.Count];
        for (var i = 0; i + 1 < result.Length; i += 2)
        {
            var x = coordinates[i];
            var y = coordinates[i + 1];
            result[i] = CheckCoordinate((matrix.A * x) + (matrix.C * y) + matrix.E);
            result[i + 1] = CheckCoordinate((matrix.B * x) + (matrix.D * y) + matrix.F);
        }

        return result;
    }

    /// <summary>
    ///     Moves an operation of a marker from the coordinates of the marker into the drawing.
    /// </summary>
    /// <param name="op">The operation.</param>
    /// <param name="matrix">The transform from the coordinates of the marker into the drawing.</param>
    /// <returns>
    ///     The operation in the coordinates of the drawing; two operations (the fill, then the stroke under the transform) for a
    ///     path with a fill and a stroke where the transform scales unevenly or skews, which a stroke can follow only under the
    ///     transform itself.
    /// </returns>
    private static List<IVectorOp> Transform(IVectorOp op, Matrix matrix)
    {
        switch (op)
        {
            case VectorPath { Transform: { } own } path:
                // A stroke that is already under a transform of its own (inside the marker) goes under both
                var both = matrix.Then(new Matrix(own.A, own.B, own.C, own.D, own.E, own.F));
                return [path with { Transform = new VectorTransform(CheckCoordinate(both.A), CheckCoordinate(both.B), CheckCoordinate(both.C), CheckCoordinate(both.D), CheckCoordinate(both.E), CheckCoordinate(both.F)) }];
            case VectorPath { Stroke: not null } path when !matrix.IsSimilarity():
                var items = new List<IVectorOp>(2);
                if (path.Fill is not null || path.FillGradient is not null)
                {
                    items.Add(path with
                    {
                        Coordinates = TransformCoordinates(path.Coordinates, matrix),
                        Stroke = null,
                        StrokeAlpha = 1,
                        StrokeWidth = 0,
                        Dash = [],
                        DashPhase = 0
                    });
                }

                items.Add(path with
                {
                    Fill = null,
                    FillAlpha = 1,
                    FillGradient = null,
                    Coordinates = path.Coordinates.Select(CheckCoordinate).ToArray(),
                    Transform = new VectorTransform(CheckCoordinate(matrix.A), CheckCoordinate(matrix.B), CheckCoordinate(matrix.C), CheckCoordinate(matrix.D), CheckCoordinate(matrix.E), CheckCoordinate(matrix.F))
                });
                return items;
            case VectorPath path:
                var scale = matrix.LengthScale;
                return
                [
                    path with
                    {
                        Coordinates = TransformCoordinates(path.Coordinates, matrix),
                        StrokeWidth = path.Stroke is null ? 0 : CheckCoordinate(path.StrokeWidth * scale),
                        Dash = ScaleLengths(path.Dash, scale),
                        DashPhase = CheckCoordinate(path.DashPhase * scale)
                    }
                ];
            case VectorText text:
                var combined = matrix.Then(new Matrix(text.A, text.B, text.C, text.D, text.E, text.F));
                return
                [
                    text with
                    {
                        A = CheckCoordinate(combined.A),
                        B = CheckCoordinate(combined.B),
                        C = CheckCoordinate(combined.C),
                        D = CheckCoordinate(combined.D),
                        E = CheckCoordinate(combined.E),
                        F = CheckCoordinate(combined.F)
                    }
                ];
            default:
                return [op];
        }
    }

    /// <summary>
    ///     Finds the vertices of a path and the direction a marker takes at each.
    /// </summary>
    /// <remarks>
    ///     Every command of the path ends in a vertex, and a move is a vertex as well; the curves an arc was split into are one
    ///     command. A command with no length takes the direction of the nearest one in its subpath that has one. A closed
    ///     subpath has the closing segment in front of its first vertex (and the first segment behind its last).
    /// </remarks>
    /// <param name="path">The path in the coordinates of its shape.</param>
    /// <returns>The vertices in order.</returns>
    private static List<MarkerVertex> ComputeVertices(PathData path)
    {
        var commands = ReadCommands(path);
        var count = commands.Count;

        // Every lookup is one pass over the commands, so that a path of many commands (or of many commands without a length)
        // is not searched again and again: where each subpath starts and ends, and for each command the direction it
        // has, or else the nearest one before it (at its end) and after it (at its start) in the same subpath
        var first = new int[count];
        var last = new int[count];
        var before = new Direction?[count];
        var after = new Direction?[count];
        for (var i = 0; i < count; i++)
        {
            first[i] = commands[i].Kind == PathVerb.MoveTo || i == 0 ? i : first[i - 1];
            if (commands[i].Kind != PathVerb.MoveTo)
            {
                before[i] = commands[i].End;
                if (before[i] is null && i > 0)
                {
                    before[i] = before[i - 1];
                }
            }
        }

        for (var i = count - 1; i >= 0; i--)
        {
            var continues = i + 1 < count && commands[i + 1].Kind != PathVerb.MoveTo;
            last[i] = continues ? last[i + 1] : i;
            after[i] = commands[i].Start ?? (continues ? after[i + 1] : null);
        }

        var vertices = new List<MarkerVertex>(count);
        for (var i = 0; i < count; i++)
        {
            var command = commands[i];
            var closed = commands[last[i]].Kind == PathVerb.Close;
            Direction? incoming;
            Direction? outgoing;
            if (command.Kind == PathVerb.MoveTo)
            {
                // The start of a closed subpath is also where its closing segment arrives
                incoming = closed ? before[last[i]] : null;
                outgoing = after[i];
            }
            else if (command.Kind == PathVerb.Close && i == last[i])
            {
                incoming = before[i];
                outgoing = after[first[i]];
            }
            else
            {
                incoming = before[i];
                outgoing = i < last[i] ? after[i + 1] : null;
            }

            vertices.Add(new MarkerVertex(command.EndX, command.EndY, Bisect(incoming, outgoing)));
        }

        return vertices;
    }

    /// <summary>
    ///     Reads the commands of a path with their end points and the directions at their ends.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The commands in order.</returns>
    private static List<PathCommand> ReadCommands(PathData path)
    {
        var offsets = new int[path.Verbs.Count];
        var offset = 0;
        for (var i = 0; i < offsets.Length; i++)
        {
            offsets[i] = offset;
            offset += path.Verbs[i] switch { PathVerb.MoveTo or PathVerb.LineTo => 2, PathVerb.CurveTo => 6, _ => 0 };
        }

        var c = path.Coordinates;
        var commands = new List<PathCommand>(path.Commands.Count);
        double currentX = 0, currentY = 0, startX = 0, startY = 0;
        foreach (var (firstVerb, verbCount) in path.Commands)
        {
            var verb = path.Verbs[firstVerb];
            if (verb == PathVerb.MoveTo)
            {
                currentX = c[offsets[firstVerb]];
                currentY = c[offsets[firstVerb] + 1];
                startX = currentX;
                startY = currentY;
                commands.Add(new PathCommand(PathVerb.MoveTo, currentX, currentY, null, null));
                continue;
            }

            if (verb == PathVerb.Close)
            {
                var closing = Between(currentX, currentY, startX, startY);
                commands.Add(new PathCommand(PathVerb.Close, startX, startY, closing, closing));
                currentX = startX;
                currentY = startY;
                continue;
            }

            // A command of lines or curves (an arc is several curves): the start direction is the first one that exists, the
            // end direction the last one that exists
            Direction? startDirection = null;
            Direction? endDirection = null;
            for (var k = firstVerb; k < firstVerb + verbCount; k++)
            {
                var at = offsets[k];
                Direction? segmentStart;
                Direction? segmentEnd;
                double endX;
                double endY;
                if (path.Verbs[k] == PathVerb.LineTo)
                {
                    endX = c[at];
                    endY = c[at + 1];
                    segmentStart = segmentEnd = Between(currentX, currentY, endX, endY);
                }
                else
                {
                    endX = c[at + 4];
                    endY = c[at + 5];
                    segmentStart = Between(currentX, currentY, c[at], c[at + 1])
                        ?? Between(currentX, currentY, c[at + 2], c[at + 3])
                        ?? Between(currentX, currentY, endX, endY);
                    segmentEnd = Between(c[at + 2], c[at + 3], endX, endY)
                        ?? Between(c[at], c[at + 1], endX, endY)
                        ?? Between(currentX, currentY, endX, endY);
                }

                startDirection ??= segmentStart;
                endDirection = segmentEnd ?? endDirection;
                currentX = endX;
                currentY = endY;
            }

            commands.Add(new PathCommand(PathVerb.LineTo, currentX, currentY, startDirection, endDirection));
        }

        return commands;
    }

    /// <summary>
    ///     Gets the direction from one point to another.
    /// </summary>
    /// <param name="x0">The x coordinate of the first point.</param>
    /// <param name="y0">The y coordinate of the first point.</param>
    /// <param name="x1">The x coordinate of the second point.</param>
    /// <param name="y1">The y coordinate of the second point.</param>
    /// <returns>The direction, or <see langword="null"/> when the points are the same.</returns>
    private static Direction? Between(double x0, double y0, double x1, double y1) =>
        Math.Abs(x1 - x0) + Math.Abs(y1 - y0) < double.Epsilon ? null : new Direction(x1 - x0, y1 - y0);

    /// <summary>
    ///     Computes the direction of a marker at a vertex from the direction of the path coming in and the one going out: the
    ///     direction of whichever exists, or halfway between the two (on the shorter way around).
    /// </summary>
    /// <param name="incoming">The direction at the end of the segment before the vertex.</param>
    /// <param name="outgoing">The direction at the start of the segment after the vertex.</param>
    /// <returns>The angle in radians; 0 when there is neither.</returns>
    private static double Bisect(Direction? incoming, Direction? outgoing)
    {
        if (incoming is not { } a)
        {
            return outgoing is { } only ? Math.Atan2(only.Y, only.X) : 0;
        }

        if (outgoing is not { } b)
        {
            return Math.Atan2(a.Y, a.X);
        }

        var first = Math.Atan2(a.Y, a.X);
        var difference = Math.Atan2(b.Y, b.X) - first;
        while (difference > Math.PI)
        {
            difference -= 2 * Math.PI;
        }

        while (difference <= -Math.PI)
        {
            difference += 2 * Math.PI;
        }

        return first + (difference / 2);
    }
}
