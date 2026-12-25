using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The layer-relative edges of <see cref="PageLayerPainter"/>: a layer whose <c>top</c> is <c>{below: id}</c> or whose
///     <c>bottom</c> is <c>{above: id}</c> is placed against the edge of another layer of the same template where that edge
///     actually is on the page.
/// </summary>
/// <remarks>
///     <para>
///         The edge of the other layer is the one that is laid out: a signatories layer is where its box is after the cut
///         (a box that takes the height of its signers is as tall as the rows it keeps), a text layer is as tall as its
///         wrapped text, and any other layer is its box. A layer that is hidden on the page (<c>on</c> or <c>when</c>), or
///         that has nothing to show, is a box without height at its own anchor edge, so a layer that is placed against it
///         sits where it would sit.
///     </para>
///     <para>
///         The layers are taken in the order of their references (a layer is placed after the layer it is placed
///         against), and the result is a copy of the layers in which every edge is a distance from the reference of the box.
///         Both passes of the layout (the plan of the signers that continue and the painting) call <see cref="ResolveEdges"/>
///         with the same arguments, so they cannot disagree. A template without such an edge is returned as it is.
///     </para>
/// </remarks>
internal static partial class PageLayerPainter
{
    /// <summary>
    ///     Makes the template of the continuation pages of a signatories layer from the template that is chosen for them: the
    ///     signatories layers are removed (a continuation page never rolls over again), and so are the relative edges of the
    ///     other layers that were placed against a layer that is removed.
    /// </summary>
    /// <remarks>
    ///     A layer that was placed <c>{below: id}</c> or <c>{above: id}</c> a signatories layer that the generated page does not
    ///     have is placed as if the edge was not written, at its own box (the same as an edge that is left out), and nothing
    ///     is reported: the target is absent on purpose. An id that no layer of the template ever had is not touched; the
    ///     binder reports it when the theme is read.
    /// </remarks>
    /// <param name="chosen">The template that the continuation pages use.</param>
    /// <returns>The template without the signatories layers and without the edges that pointed at them.</returns>
    internal static PageTemplate ForContinuation(PageTemplate chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);

        var removed = chosen.Layers.Where(layer => layer is SignatoriesLayer).Select(layer => layer.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var kept = new List<Layer>();
        foreach (var layer in chosen.Layers)
        {
            if (layer is SignatoriesLayer)
            {
                continue;
            }

            if (layer.Box is EdgeBox box)
            {
                var top = box.TopEdge is { } above && removed.Contains(above.Layer) ? null : box.TopEdge;
                var bottom = box.BottomEdge is { } below && removed.Contains(below.Layer) ? null : box.BottomEdge;
                if (!ReferenceEquals(top, box.TopEdge) || !ReferenceEquals(bottom, box.BottomEdge))
                {
                    kept.Add(layer with { Box = box with { TopEdge = top, BottomEdge = bottom } });
                    continue;
                }
            }

            kept.Add(layer);
        }

        return chosen with { Layers = kept };
    }

    /// <summary>
    ///     Replaces the layer-relative edges of the layers of a template by distances from the reference of their boxes.
    /// </summary>
    /// <remarks>
    ///     The binder reports an unknown id, a reference to the layer itself, and a cycle when the theme is read; a theme that
    ///     is built by hand gets the same report here (as an error) and the edge is left as if it was not written.
    /// </remarks>
    /// <param name="template">The template of the page.</param>
    /// <param name="page">The page rectangle.</param>
    /// <param name="content">The content frame.</param>
    /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
    /// <param name="side">The side of the page.</param>
    /// <param name="fields">The field values of the page.</param>
    /// <param name="context">The shared context.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The layers in the order of the template, the same list when no layer has such an edge.</returns>
    private static IReadOnlyList<Layer> ResolveEdges(
        PageTemplate template,
        Area page,
        Area content,
        double em,
        PageSide side,
        PageFieldContext fields,
        FurnitureContext context,
        List<Diagnostic> diagnostics)
    {
        var layers = template.Layers;
        if (!layers.Any(layer => layer.Box is EdgeBox { TopEdge: not null } or EdgeBox { BottomEdge: not null }))
        {
            return layers;
        }

        // The measuring of a layer that other layers are placed against is done on the side: its problems are reported
        // when the layer itself is painted or planned
        var scratch = context with { Diagnostics = [] };
        var resolver = new EdgeResolver(template, page, content, em, side, fields, scratch, diagnostics);
        for (var i = 0; i < layers.Count; i++)
        {
            resolver.Visit(i);
        }

        return resolver.Layers;
    }

    /// <summary>
    ///     Resolves the edges of the layers of one page, one layer after the one it is placed against.
    /// </summary>
    private sealed class EdgeResolver
    {
        /// <summary>The template of the page.</summary>
        private readonly PageTemplate _template;

        /// <summary>The page rectangle.</summary>
        private readonly Area _page;

        /// <summary>The content frame.</summary>
        private readonly Area _content;

        /// <summary>The font size in points that a length in <c>em</c> is of.</summary>
        private readonly double _em;

        /// <summary>The side of the page.</summary>
        private readonly PageSide _side;

        /// <summary>The field values of the page.</summary>
        private readonly PageFieldContext _fields;

        /// <summary>The context that measures the layers without reporting their problems.</summary>
        private readonly FurnitureContext _scratch;

        /// <summary>Receives the problems of the edges.</summary>
        private readonly List<Diagnostic> _diagnostics;

        /// <summary>The state of each layer: 0 not visited, 1 being resolved, 2 resolved.</summary>
        private readonly int[] _state;

        /// <summary>The actual rectangle of each layer that is resolved.</summary>
        private readonly Area[] _rectangles;

        /// <summary>The layers that are visited, from the first to the one that is being resolved, for the message of a cycle.</summary>
        private readonly List<int> _path = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="EdgeResolver"/> class.
        /// </summary>
        /// <param name="template">The template of the page.</param>
        /// <param name="page">The page rectangle.</param>
        /// <param name="content">The content frame.</param>
        /// <param name="em">The font size in points that a length in <c>em</c> is of.</param>
        /// <param name="side">The side of the page.</param>
        /// <param name="fields">The field values of the page.</param>
        /// <param name="scratch">The context that measures the layers without reporting their problems.</param>
        /// <param name="diagnostics">Receives the problems of the edges.</param>
        public EdgeResolver(PageTemplate template, Area page, Area content, double em, PageSide side, PageFieldContext fields, FurnitureContext scratch, List<Diagnostic> diagnostics)
        {
            _template = template;
            _page = page;
            _content = content;
            _em = em;
            _side = side;
            _fields = fields;
            _scratch = scratch;
            _diagnostics = diagnostics;
            _state = new int[template.Layers.Count];
            _rectangles = new Area[template.Layers.Count];
            Layers = [.. template.Layers];
        }

        /// <summary>
        ///     Gets the layers with their edges resolved, in the order of the template.
        /// </summary>
        public Layer[] Layers { get; }

        /// <summary>
        ///     Resolves the edges of a layer, after those of the layers it is placed against, and finds where the layer is.
        /// </summary>
        /// <param name="index">The index of the layer in the template.</param>
        public void Visit(int index)
        {
            if (_state[index] != 0)
            {
                return;
            }

            _state[index] = 1;
            _path.Add(index);
            var layer = Layers[index];
            if (layer.Box is EdgeBox box && (box.TopEdge is not null || box.BottomEdge is not null))
            {
                var reference = ReferenceOf(box, _page, _content);
                if (box.TopEdge is { } top)
                {
                    var target = Target(index, top, "below");
                    box = target is { } above
                        ? box with { Top = Length.Points(_rectangles[above].Bottom + top.Gap.ToPoints(reference.Height, _em) - reference.Y), TopEdge = null }
                        : box with { TopEdge = null };
                }

                if (box.BottomEdge is { } bottom)
                {
                    var target = Target(index, bottom, "above");
                    box = target is { } below
                        ? box with { Bottom = Length.Points(reference.Bottom - (_rectangles[below].Y - bottom.Gap.ToPoints(reference.Height, _em))), BottomEdge = null }
                        : box with { BottomEdge = null };
                }

                Layers[index] = layer with { Box = box };
            }

            _rectangles[index] = Measure(Layers[index]);
            _path.RemoveAt(_path.Count - 1);
            _state[index] = 2;
        }

        /// <summary>
        ///     Finds and resolves the layer that an edge is placed against.
        /// </summary>
        /// <param name="index">The index of the layer that has the edge.</param>
        /// <param name="edge">The edge.</param>
        /// <param name="relation">The word of the edge for the message: below or above.</param>
        /// <returns>The index of the other layer, resolved, or <see langword="null"/> after a problem was reported.</returns>
        private int? Target(int index, LayerEdge edge, string relation)
        {
            var name = _template.Layers[index].Id is { } id ? $"The layer '{id}'" : "A layer";
            var target = -1;
            for (var i = 0; i < _template.Layers.Count && target < 0; i++)
            {
                if (string.Equals(_template.Layers[i].Id, edge.Layer, StringComparison.Ordinal))
                {
                    target = i;
                }
            }

            if (target < 0)
            {
                Report($"{name} of the page template '{_template.Name}' is placed {relation} the layer '{edge.Layer}', which is not a layer of the template.");
                return null;
            }

            if (target == index)
            {
                Report($"{name} of the page template '{_template.Name}' is placed against itself.");
                return null;
            }

            if (_state[target] == 1)
            {
                var circle = _path.Skip(_path.IndexOf(target)).Append(target).Select(i => _template.Layers[i].Id);
                Report($"The layers of the page template '{_template.Name}' are placed against each other in a circle: {string.Join(" -> ", circle)}.");
                return null;
            }

            Visit(target);
            return target;
        }

        /// <summary>
        ///     Reports a problem of an edge as an error.
        /// </summary>
        /// <param name="message">The message.</param>
        private void Report(string message) =>
            _diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, message, null, null));

        /// <summary>
        ///     Finds where a layer actually is on the page.
        /// </summary>
        /// <param name="layer">The layer, with its edges resolved.</param>
        /// <returns>The rectangle; a box without height at the anchor edge of the layer when it is hidden or has nothing to show.</returns>
        private Area Measure(Layer layer)
        {
            var hidden = !IsVisible(layer, _side, _fields, _scratch.Diagnostics);
            switch (layer)
            {
                case TextLayer text when !hidden:
                    var (area, blocks, _) = MeasureText(text, _template, _page, _content, _em, _fields, _scratch);
                    return blocks.Count == 0 ? Collapse(layer.Box, area) : area;
                case SignatoriesLayer signatories when !hidden:
                    return PlanSignatories(signatories, _template, _page, _content, _em, _fields, _scratch, _scratch.Diagnostics) is { Kept.Count: > 0 } plan
                        ? plan.Box
                        : Collapse(layer.Box, BoxMath.Resolve(layer.Box, _page, _content, null, 0, _em));
                case LineLayer when !hidden:
                    return BoxMath.Resolve(layer.Box, _page, _content, 0, 0, _em);
                default:
                    var resolved = BoxMath.Resolve(layer.Box, _page, _content, null, hidden ? 0 : null, _em);
                    return hidden ? Collapse(layer.Box, resolved) : resolved;
            }
        }

        /// <summary>
        ///     Takes the height of a box away, at the edge that the box is fixed at.
        /// </summary>
        /// <param name="box">The box.</param>
        /// <param name="area">The rectangle of the box.</param>
        /// <returns>A rectangle without height at the bottom edge of a box that is fixed at its bottom, otherwise at its top.</returns>
        private static Area Collapse(Box box, Area area)
        {
            var atBottom = box switch
            {
                EdgeBox { Bottom: not null, Top: null } => true,
                AnchorBox { Anchor: Anchor.BottomLeft or Anchor.Bottom or Anchor.BottomRight } => true,
                _ => false
            };
            return new Area(area.X, atBottom ? area.Bottom : area.Y, area.Width, 0);
        }
    }
}
