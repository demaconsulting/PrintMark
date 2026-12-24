using System.Xml;
using System.Xml.Linq;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The <c>use</c> element of <see cref="SvgTranslator"/>: an element of the same picture that is drawn again somewhere
///     else.
/// </summary>
/// <remarks>
///     <para>
///         <c>&lt;use href="#id" x="10" y="20"/&gt;</c> draws the element with that id (and everything in it) as if it were a
///         child of the <c>use</c> element, moved by <c>x</c> and <c>y</c> after the transform of the <c>use</c>: it takes the
///         properties that the <c>use</c> element inherits, not those of the place where the original is. The <c>href</c> (or
///         <c>xlink:href</c> of SVG 1.1) must be a reference to an element of the same picture; a reference to another file or
///         address is refused, because the translator reads nothing but the text it is given.
///     </para>
///     <para>
///         A <c>symbol</c> or <c>svg</c> element that is used draws like a group inside a viewport of the size the <c>use</c>
///         gives it (its <c>width</c> and <c>height</c>, or the ones the <c>svg</c> element has), cut off at the viewport
///         unless the element says <c>overflow: visible</c>, with its <c>viewBox</c> fitted into the viewport (centered, whole
///         picture visible). A <c>use</c> without a size gives the whole viewport of the picture (100 percent), which is known
///         only outside another <c>symbol</c> or <c>svg</c>; a <c>symbol</c> or <c>svg</c> with a transform or with another
///         <c>preserveAspectRatio</c> is refused.
///     </para>
///     <para>
///         A reference that leads back to an element that is being drawn (a cycle, also through several uses) is refused, the
///         nesting of uses is limited by the depth of the drawing, the elements that may be copied for reuse are limited, and
///         the elements that all the uses expand to are limited together (<see cref="MaxUseWork"/>), so a few lines of
///         references cannot ask for a drawing of exponential size.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The most elements that the uses of one picture may expand to, together.
    /// </summary>
    internal const int MaxUseWork = 1_000_000;

    /// <summary>
    ///     The most elements that may be copied for definitions and reused elements.
    /// </summary>
    internal const int MaxCopiedElements = 200_000;

    /// <summary>
    ///     Draws the element that a <c>use</c> element refers to.
    /// </summary>
    /// <param name="props">The properties of the <c>use</c> element.</param>
    /// <param name="style">The style of the <c>use</c> element, which the used element inherits.</param>
    /// <param name="matrix">The transform of the <c>use</c> element (its own transform included, not its position).</param>
    /// <param name="depth">The nesting depth of the <c>use</c> element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for a reference to another file, to an element that is not defined, or back to an element that is being drawn, for too much reuse, for a use inside a marker, and for a <c>symbol</c> or <c>svg</c> that cannot be drawn exactly.</exception>
    private void ExpandUse(Dictionary<string, string> props, Style style, Matrix matrix, int depth)
    {
        var reference = (props.TryGetValue("href", out var plain) ? plain : props.GetValueOrDefault("xlink:href"))?.Trim();
        if (reference is null)
        {
            // A use without a reference draws nothing
            return;
        }

        if (reference.Length < 2 || reference[0] != '#')
        {
            throw new SvgUnsupportedException($"the SVG uses an element from outside the picture ('{Shorten(reference)}')");
        }

        if (_markerDepth > 0)
        {
            throw new SvgUnsupportedException("the SVG has a marker that uses an element");
        }

        var id = reference[1..];
        if (!_useTargets.TryGetValue(id, out var target))
        {
            throw new SvgUnsupportedException($"the SVG uses the element '{Shorten(id)}', which it does not define");
        }

        if (_useStack.Contains(id))
        {
            throw new SvgUnsupportedException($"the SVG uses the element '{Shorten(id)}' from inside itself");
        }

        _useWork -= target.Elements;
        if (_useWork < 0)
        {
            throw new SvgUnsupportedException("the SVG uses elements so often that the drawing would be too large");
        }

        var x = Length(props, "x", 0);
        var y = Length(props, "y", 0);
        _useStack.Add(id);
        try
        {
            using var reader = target.Element.CreateReader();
            reader.MoveToContent();
            if (target.Element.Name.NamespaceName == SvgNamespace && target.Element.Name.LocalName is "symbol" or "svg")
            {
                DrawViewport(reader, target.Element, props, style, matrix, x, y, depth + 1);
            }
            else
            {
                ProcessElement(reader, style, matrix.Then(new Matrix(1, 0, 0, 1, x, y)), depth + 1);
            }
        }
        finally
        {
            _useStack.RemoveAt(_useStack.Count - 1);
        }
    }

    /// <summary>
    ///     Draws a <c>symbol</c> or <c>svg</c> element that is used: its content inside the viewport that the use gives it.
    /// </summary>
    /// <param name="reader">The reader, on the element.</param>
    /// <param name="element">The element.</param>
    /// <param name="useProps">The properties of the <c>use</c> element (the size of the viewport).</param>
    /// <param name="style">The style of the <c>use</c> element.</param>
    /// <param name="matrix">The transform of the <c>use</c> element.</param>
    /// <param name="x">The x position of the viewport.</param>
    /// <param name="y">The y position of the viewport.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the viewport cannot be worked out exactly.</exception>
    private void DrawViewport(XmlReader reader, XElement element, Dictionary<string, string> useProps, Style style, Matrix matrix, double x, double y, int depth)
    {
        var name = element.Name.LocalName;
        var props = ReadProperties(reader);
        if (props.TryGetValue("display", out var display) && display.Trim() == "none")
        {
            return;
        }

        RejectUnsupported(props);
        if (props.ContainsKey("transform"))
        {
            throw new SvgUnsupportedException($"the SVG uses a {name} that has a transform");
        }

        if (props.TryGetValue("preserveAspectRatio", out var aspect) && aspect.Trim() is not ("xMidYMid" or "xMidYMid meet" or ""))
        {
            throw new SvgUnsupportedException($"the SVG uses a {name} with the preserveAspectRatio '{Shorten(aspect)}'");
        }

        // The position of a nested svg element is added to that of the use; a symbol has none
        if (name == "svg")
        {
            x += Length(props, "x", 0);
            y += Length(props, "y", 0);
        }

        // Without a size the viewport is the whole viewport of the picture (100 percent), which is known only outside every other
        // viewport that a symbol or svg makes
        if (!TryViewportSize(useProps, props, name, out var width, out var height))
        {
            if (_viewportDepth > 0)
            {
                throw new SvgUnsupportedException($"the SVG uses a {name} without a size inside another symbol or svg");
            }

            (width, height) = _viewport;
        }

        var clips = true;
        if (props.TryGetValue("overflow", out var overflow))
        {
            clips = overflow.Trim() switch
            {
                "hidden" or "scroll" => true,
                "visible" or "auto" => false,
                _ => throw new SvgUnsupportedException($"the SVG uses a {name} with the overflow '{Shorten(overflow)}'")
            };
        }

        var inner = matrix.Then(new Matrix(1, 0, 0, 1, x, y));
        if (props.ContainsKey("viewBox"))
        {
            inner = inner.Then(ReadViewBox(props, width, height, $"the {name}"));
        }

        var scope = new ClipScope(false, -1);
        if (clips)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            var box = RectanglePath(0, 0, width, height, 0, 0);
            Spend(1);
            var index = _ops.Count;
            _ops.Add(new VectorClipStart(box.Verbs.ToArray(), TransformCoordinates(box.Coordinates, matrix.Then(new Matrix(1, 0, 0, 1, x, y)))));
            scope = new ClipScope(false, index);
        }

        _viewportDepth++;
        try
        {
            ReadChildren(reader, Inherit(style, props), inner, depth);
        }
        finally
        {
            _viewportDepth--;
        }

        EndClip(scope);
    }

    /// <summary>
    ///     Finds the size of the viewport of a used <c>symbol</c> or <c>svg</c>: the <c>width</c> and <c>height</c> of the
    ///     <c>use</c>, or else those of the <c>svg</c> element.
    /// </summary>
    /// <param name="useProps">The properties of the <c>use</c> element.</param>
    /// <param name="props">The properties of the element.</param>
    /// <param name="name">The local name of the element.</param>
    /// <param name="width">Receives the width in user units.</param>
    /// <param name="height">Receives the height in user units.</param>
    /// <returns><see langword="true"/> when both are known.</returns>
    private static bool TryViewportSize(Dictionary<string, string> useProps, Dictionary<string, string> props, string name, out double width, out double height)
    {
        width = height = 0;
        var w = useProps.GetValueOrDefault("width") ?? (name == "svg" ? props.GetValueOrDefault("width") : null);
        var h = useProps.GetValueOrDefault("height") ?? (name == "svg" ? props.GetValueOrDefault("height") : null);
        if (w is null || h is null)
        {
            return false;
        }

        width = ParseLength(w, "attribute 'width'");
        height = ParseLength(h, "attribute 'height'");
        return true;
    }
}
