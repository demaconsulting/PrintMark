using System.Xml.Linq;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The clip paths of <see cref="SvgTranslator"/>: <c>clip-path="url(#id)"</c> on a group, shape, text, <c>use</c>, or image.
/// </summary>
/// <remarks>
///     <para>
///         A clip path limits what an element draws to the inside of a shape. It is drawn as a clip of the drawing around the
///         element (a clip of the page content, restored after the element), so nothing outside the shape is painted, also
///         from the children of a group. The <c>clipPath</c> may hold one <c>rect</c>, <c>circle</c>, <c>ellipse</c>,
///         <c>path</c>, <c>polygon</c>, or <c>polyline</c>, with its own <c>transform</c> and its <c>clip-rule</c>
///         (<c>nonzero</c> or <c>evenodd</c>); <c>clipPathUnits</c> is <c>userSpaceOnUse</c> (the user space of the element that
///         is clipped, after its own transform) or <c>objectBoundingBox</c> (fractions of the bounding box of the element,
///         which is known for a shape and is not computed for a group, text, <c>use</c>, or image).
///     </para>
///     <para>
///         Everything else returns a reason: a clip path with several shapes (the union of shapes that may wind in opposite
///         directions is not one path that a clip rule reproduces), with text or <c>use</c> in it, that is itself clipped, a
///         reference to something that is not a clip path, a clip path of a CSS shape (<c>inset(...)</c>), and a clip path
///         inside a marker. The <c>clip-rule</c> is read from the <c>clipPath</c> and the shape, not from the elements around
///         the <c>clipPath</c>.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     A clip path as the SVG defines it.
    /// </summary>
    /// <param name="ObjectBoundingBox">Whether the shape is in fractions of the bounding box of the element that is clipped.</param>
    /// <param name="ClipTransform">The <c>transform</c> of the <c>clipPath</c>.</param>
    /// <param name="Path">The shape, or <see langword="null"/> when the clip path has none (it clips everything away).</param>
    /// <param name="ChildTransform">The <c>transform</c> of the shape.</param>
    /// <param name="EvenOdd">Whether the inside of the shape follows the even-odd rule.</param>
    private sealed record ClipTemplate(bool ObjectBoundingBox, Matrix ClipTransform, PathData? Path, Matrix ChildTransform, bool EvenOdd);

    /// <summary>
    ///     The clip that was opened for an element, so that it can be closed.
    /// </summary>
    /// <param name="Hidden">Whether the clip leaves nothing of the element, which is then not drawn.</param>
    /// <param name="Index">The position of the start of the clip in the operations, or -1 when no clip was opened.</param>
    private readonly record struct ClipScope(bool Hidden, int Index);

    /// <summary>
    ///     Reads the <c>clip-path</c> property of an element and takes it out of the properties.
    /// </summary>
    /// <param name="props">The properties of the element; its <c>clip-path</c> is removed.</param>
    /// <returns>The id of the clip path, or <see langword="null"/> when the element has none.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the value is not a reference to an element of the SVG.</exception>
    private static string? TakeClipReference(Dictionary<string, string> props)
    {
        if (!props.Remove("clip-path", out var value) || NeutralValues.Contains(value.Trim()))
        {
            return null;
        }

        return ParseUrlReference(value, "clip-path");
    }

    /// <summary>
    ///     Opens the clip of an element: everything that is drawn until <see cref="EndClip"/> is limited to the inside of the clip
    ///     path.
    /// </summary>
    /// <param name="id">The id of the clip path, or <see langword="null"/> for an element without one (nothing is opened).</param>
    /// <param name="matrix">The transform of the element into the drawing (its own transform included).</param>
    /// <param name="hasBounds">Whether the bounding box of the element is known (it is for a shape, not for a group, text, use, or image).</param>
    /// <param name="bounds">The bounding box of the element in its own coordinates when <paramref name="hasBounds"/>, or <see langword="null"/> for a shape that has no point.</param>
    /// <returns>The scope to close afterwards; hidden when the clip leaves nothing, so that the caller draws nothing.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the clip path is not defined, cannot be drawn exactly, or is used inside a marker, or when its units need a bounding box that is not known.</exception>
    private ClipScope BeginClip(string? id, Matrix matrix, bool hasBounds, Box? bounds)
    {
        if (id is null)
        {
            return new ClipScope(false, -1);
        }

        if (_markerDepth > 0)
        {
            throw new SvgUnsupportedException("the SVG has a marker with a clip path");
        }

        var clip = GetClip(id);
        if (clip.Path is null)
        {
            return new ClipScope(true, -1);
        }

        var toDrawing = matrix.Then(clip.ClipTransform);
        if (clip.ObjectBoundingBox)
        {
            if (!hasBounds)
            {
                throw new SvgUnsupportedException($"the clip path '{Shorten(id)}' is in the units of the bounding box of a group, text, use, or image, which is not worked out");
            }

            // A shape without width or height has no bounding box to measure by, and what it clips is nothing
            if (bounds is not { Width: > 0, Height: > 0 } box)
            {
                return new ClipScope(true, -1);
            }

            toDrawing = toDrawing.Then(new Matrix(box.Width, 0, 0, box.Height, box.X, box.Y));
        }

        toDrawing = toDrawing.Then(clip.ChildTransform);
        Spend(1);
        var index = _ops.Count;
        _ops.Add(new VectorClipStart(clip.Path.Verbs.ToArray(), TransformCoordinates(clip.Path.Coordinates, toDrawing), clip.EvenOdd));
        return new ClipScope(false, index);
    }

    /// <summary>
    ///     Closes the clip that <see cref="BeginClip"/> opened. A clip around nothing that was drawn is taken out again.
    /// </summary>
    /// <param name="scope">The scope that <see cref="BeginClip"/> returned.</param>
    private void EndClip(ClipScope scope)
    {
        if (scope.Index < 0)
        {
            return;
        }

        if (_ops.Count == scope.Index + 1)
        {
            _ops.RemoveAt(scope.Index);
        }
        else
        {
            _ops.Add(new VectorClipEnd());
        }
    }

    /// <summary>
    ///     Gets the clip path with an id, reading it the first time.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>The clip path.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the id names no clip path or the clip path cannot be drawn exactly.</exception>
    private ClipTemplate GetClip(string id)
    {
        if (_clips.TryGetValue(id, out var known))
        {
            return known;
        }

        if (!_clipDefinitions.TryGetValue(id, out var definition))
        {
            throw new SvgUnsupportedException($"the SVG refers to the clip path '{Shorten(id)}', which it does not define");
        }

        var clip = ReadClip(id, definition.Element);
        _clips[id] = clip;
        return clip;
    }

    /// <summary>
    ///     Reads a clip path: its units and transform and its one shape.
    /// </summary>
    /// <param name="id">The id of the clip path, for the reason.</param>
    /// <param name="element">The <c>clipPath</c> element.</param>
    /// <returns>The clip path.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a clip path that cannot be drawn exactly.</exception>
    private ClipTemplate ReadClip(string id, XElement element)
    {
        var what = $"the clip path '{Shorten(id)}'";
        var props = PropertiesOf(element);
        if (props.TryGetValue("clip-path", out var nested) && !NeutralValues.Contains(nested.Trim()))
        {
            throw new SvgUnsupportedException($"{what} is itself clipped");
        }

        var units = props.TryGetValue("clipPathUnits", out var unitsText) ? unitsText.Trim() : "userSpaceOnUse";
        if (units is not ("userSpaceOnUse" or "objectBoundingBox"))
        {
            throw new SvgUnsupportedException($"{what} has the clipPathUnits '{Shorten(units)}'");
        }

        var transform = props.TryGetValue("transform", out var transformText) ? ParseTransform(transformText) : Matrix.Identity;
        var clipRule = props.TryGetValue("clip-rule", out var inherited) ? inherited.Trim() : "nonzero";

        // The shape of the clip path: the one child that has an extent and is displayed
        PathData? shape = null;
        var childTransform = Matrix.Identity;
        var evenOdd = false;
        foreach (var child in element.Elements())
        {
            var local = child.Name.LocalName;
            if (child.Name.NamespaceName != SvgNamespace || local is "title" or "desc" or "metadata")
            {
                continue;
            }

            if (local is not ("rect" or "circle" or "ellipse" or "path" or "polygon" or "polyline"))
            {
                throw new SvgUnsupportedException($"{what} has the element '{Shorten(local)}', which cannot be drawn as vectors");
            }

            var childProps = PropertiesOf(child);
            if (childProps.TryGetValue("clip-path", out var childClip) && !NeutralValues.Contains(childClip.Trim()))
            {
                throw new SvgUnsupportedException($"{what} has a shape that is itself clipped");
            }

            // A shape that is not displayed adds nothing to the clip
            if ((childProps.TryGetValue("display", out var display) && display.Trim() == "none")
                || (childProps.TryGetValue("visibility", out var visibility) && visibility.Trim() is "hidden" or "collapse"))
            {
                continue;
            }

            var path = BuildShape(local, childProps, out _);
            if (path is null)
            {
                continue;
            }

            if (shape is not null)
            {
                throw new SvgUnsupportedException($"{what} has more than one shape");
            }

            shape = path;
            childTransform = childProps.TryGetValue("transform", out var childTransformText) ? ParseTransform(childTransformText) : Matrix.Identity;
            var rule = childProps.TryGetValue("clip-rule", out var childRule) ? childRule.Trim() : clipRule;
            evenOdd = rule switch
            {
                "nonzero" => false,
                "evenodd" => true,
                _ => throw new SvgUnsupportedException($"{what} has the clip-rule '{Shorten(rule)}'")
            };
        }

        return new ClipTemplate(units == "objectBoundingBox", transform, shape, childTransform, evenOdd);
    }
}
