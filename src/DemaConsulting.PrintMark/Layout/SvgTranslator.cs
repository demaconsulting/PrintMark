using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Thrown inside <see cref="SvgTranslator"/> when a picture uses something that cannot be drawn as vectors exactly; it is
///     caught by the translator and becomes the reason that the picture is drawn as pixels.
/// </summary>
#pragma warning disable S3871 // Exception types should be public: this one is an internal control-flow signal
internal sealed class SvgUnsupportedException : Exception
#pragma warning restore S3871
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SvgUnsupportedException"/> class.
    /// </summary>
    /// <param name="reason">Why the picture cannot be drawn as vectors, worded to complete the sentence "is drawn as pixels, not as vectors: ...".</param>
    public SvgUnsupportedException(string reason)
        : base(reason)
    {
    }
}

/// <summary>
///     Translates the SVG of a picture into a <see cref="VectorDrawing"/>: the paths, the real text, the gradients, the clips,
///     and the embedded images that the SVG draws, or the reason that it cannot be done exactly.
/// </summary>
/// <remarks>
///     <para>
///         The translator exists so that diagrams and SVG pictures can be written into the PDF file as vector graphics (sharp
///         at every zoom and print resolution, with selectable text) instead of pixels. It understands the SVG that CanvasNet
///         writes for Mermaid, PlantUML, and Vega-Lite and the common shapes of hand-written SVG: <c>g</c>, <c>rect</c>,
///         <c>circle</c>, <c>ellipse</c>, <c>line</c>, <c>polyline</c>, <c>polygon</c>, <c>path</c> (all commands), and
///         <c>text</c> with <c>tspan</c>; the <c>transform</c> functions, <c>viewBox</c>, colors (all the color names of CSS and
///         <c>currentColor</c>) with opacity, stroke width, caps, the joins miter, round, and bevel, miter limit and dashes, and
///         the fonts by their family list (resolved by the font library: a bundled family, a custom family of the theme, or a
///         common name such as Arial that maps to a bundled family, with the fallback chain for symbols). It also
///         draws the markers of shapes (arrowheads and other end shapes, see the markers part of this class) and the one filter
///         that diagrams use for the background of a label (a flat color box behind text, see the filters part), and any other filter
///         of a shape, group, text, or image as one image of that element alone (see the raster part). The look
///         that tools write into a <c>style</c> element is resolved first (see the styles part), and the translator draws
///         <c>linearGradient</c> and <c>radialGradient</c> fills (the paint part), <c>clip-path</c> (the clip part),
///         <c>use</c> with the <c>symbol</c> and <c>svg</c> that it uses (the use part), and <c>image</c> elements with PNG
///         or JPEG data addresses, which is what CanvasNet writes for a composition of other pictures (the images part).
///     </para>
///     <para>
///         The rule is translate or fall back: whatever the translator cannot draw exactly (a pattern, a mask, a filter that
///         cannot be drawn for its element, a gradient used as a stroke or as the fill of text, a spread method other than pad, a clip path with several
///         shapes, a marker used in a way that cannot be drawn exactly, an image that is not embedded, a style sheet with a
///         combinator, a pseudo-class, or an at-rule, a <c>use</c> of another file, a line join of SVG 2, a number that is out of range after the transforms, a
///         character that no bundled font has, or a picture with more operations than the limit) returns a reason and
///         no drawing at all, so that the caller draws the whole picture as pixels. A picture is never drawn in part or by a guess:
///         the one thing that is pixels inside a drawing is the result of a filter on an element, drawn by a rasterizer that the
///         caller supplies and placed as an image. The input
///         is never trusted: the XML is read with no DTD and no resolver, nesting, size, and operation counts are limited, and
///         no content makes the translator throw.
///     </para>
///     <para>
///         The reference for what is drawn exactly is the SVG definition (what browsers draw), not what a particular pixel
///         renderer does: CanvasNet's pixel drawing leaves out <c>dominant-baseline</c> and measures the background of a label
///         by the ink of the letters, so a drawing can differ from its pixels in those two places, and follows the SVG
///         definition.
///     </para>
///     <para>
///         Translation is deterministic (no clock, no machine fonts) and an instance lives for one call. The static entry point
///         is safe to call concurrently.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The default limit for the operations (shapes, path segments, and text runs) of one drawing.
    /// </summary>
    internal const int DefaultMaxOperations = 200_000;

    /// <summary>
    ///     The most characters of SVG text that are read.
    /// </summary>
    internal const int MaxSvgLength = 32_000_000;

    /// <summary>
    ///     The deepest nesting of elements that is read.
    /// </summary>
    internal const int MaxDepth = 64;

    /// <summary>
    ///     The most attributes one element may have.
    /// </summary>
    private const int MaxAttributes = 128;

    /// <summary>
    ///     The most entries a <c>stroke-dasharray</c> may have (every path of a picture carries a copy of it).
    /// </summary>
    private const int MaxDashEntries = 128;

    /// <summary>
    ///     The numbers of a <c>viewBox</c>: the origin and the size.
    /// </summary>
    private const int ViewBoxNumbers = 4;

    /// <summary>
    ///     The largest absolute coordinate (in drawing units) that is drawn; larger numbers are from hostile or broken input.
    /// </summary>
    private const double MaxCoordinate = 1e7;

    /// <summary>
    ///     The largest absolute letter or word spacing (in user units) that is drawn.
    /// </summary>
    private const double MaxSpacing = 10_000;

    /// <summary>
    ///     The namespace of SVG elements.
    /// </summary>
    private const string SvgNamespace = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     The namespace of the <c>xml:space</c> attribute.
    /// </summary>
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>
    ///     The namespace of the <c>xlink:href</c> attribute of SVG 1.1.
    /// </summary>
    private const string XLinkNamespace = "http://www.w3.org/1999/xlink";

    /// <summary>
    ///     The properties whose use means that the picture cannot be drawn exactly (unless the value says "nothing"). The
    ///     <c>clip-path</c> of a group, shape, text, use, or image is taken out of the properties before this check and drawn;
    ///     on any other element (the root, a part of a text, a marker and what it sits in) it is listed here.
    /// </summary>
    private static readonly string[] UnsupportedProperties =
    [
        "filter", "mask", "clip-path", "text-decoration",
        "textLength", "lengthAdjust", "writing-mode", "vector-effect", "paint-order",
        "rotate", "direction", "mix-blend-mode", "font", "text-overflow", "clip", "isolation"
    ];

    /// <summary>
    ///     The values of an unsupported property that mean no effect.
    /// </summary>
    private static readonly HashSet<string> NeutralValues = new(StringComparer.Ordinal)
    {
        "none", "normal", "0", "0px", "ltr", "lr-tb", "horizontal-tb", "lr", "auto", "inherit", "visible", "clip", "isolate"
    };

    /// <summary>
    ///     The fonts the text is drawn with.
    /// </summary>
    private readonly FontLibrary _fonts;

    /// <summary>
    ///     The operations drawn so far (while a marker is read, the operations of that marker).
    /// </summary>
    private List<IVectorOp> _ops = [];

    /// <summary>
    ///     The markers that the SVG defines, by id, found before anything is drawn (a reference may come before its marker).
    /// </summary>
    private readonly Dictionary<string, DefinitionElement> _markerDefinitions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The filters that the SVG defines, by id.
    /// </summary>
    private readonly Dictionary<string, DefinitionElement> _filterDefinitions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The markers that were read, by id: a marker is read once and then placed as often as it is used.
    /// </summary>
    private readonly Dictionary<string, MarkerTemplate> _markerTemplates = new(StringComparer.Ordinal);

    /// <summary>
    ///     The filters that were read, by id.
    /// </summary>
    private readonly Dictionary<string, FloodFilter> _filters = new(StringComparer.Ordinal);

    /// <summary>
    ///     The style sheet of the SVG (all its <c>style</c> elements), or <see langword="null"/> when it has none.
    /// </summary>
    private StyleSheet? _sheet;

    /// <summary>
    ///     The gradients that the SVG defines, by id.
    /// </summary>
    private readonly Dictionary<string, DefinitionElement> _gradientDefinitions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The gradients that were read, by id: a gradient is read once and then used as often as it is referred to.
    /// </summary>
    private readonly Dictionary<string, GradientTemplate> _gradients = new(StringComparer.Ordinal);

    /// <summary>
    ///     The clip paths that the SVG defines, by id.
    /// </summary>
    private readonly Dictionary<string, DefinitionElement> _clipDefinitions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The clip paths that were read, by id.
    /// </summary>
    private readonly Dictionary<string, ClipTemplate> _clips = new(StringComparer.Ordinal);

    /// <summary>
    ///     The ids that <c>use</c> elements refer to, found before anything is defined.
    /// </summary>
    private readonly HashSet<string> _useIds = new(StringComparer.Ordinal);

    /// <summary>
    ///     The elements that <c>use</c> elements refer to, by id.
    /// </summary>
    private readonly Dictionary<string, UseTarget> _useTargets = new(StringComparer.Ordinal);

    /// <summary>
    ///     The ids of the elements that are being used at this point of the drawing, outermost first, which is how a reference
    ///     that leads back to itself is found.
    /// </summary>
    private readonly List<string> _useStack = [];

    /// <summary>
    ///     How many more elements the uses may expand before the drawing asks for too much.
    /// </summary>
    private int _useWork = MaxUseWork;

    /// <summary>
    ///     How many more elements may be copied for definitions and reused elements.
    /// </summary>
    private int _copyBudget = MaxCopiedElements;

    /// <summary>
    ///     How many definitions (markers, filters, gradients, clip paths, and reused elements) were found.
    /// </summary>
    private int _definitionCount;

    /// <summary>
    ///     The images that were decoded, by the text of their address, so that an image that is drawn again is decoded once.
    /// </summary>
    private readonly Dictionary<string, DemaConsulting.PdfKit.PdfImage> _images = new(StringComparer.Ordinal);

    /// <summary>
    ///     How many images were read and how many bytes they have, against the limits of an SVG.
    /// </summary>
    private (int Count, long Bytes) _imageTotals;

    /// <summary>
    ///     The size of the viewport of the picture in user units (what a percentage of a gradient in user space is of).
    /// </summary>
    private (double Width, double Height) _viewport;

    /// <summary>
    ///     How many used <c>symbol</c> and <c>svg</c> viewports the drawing is inside (0 at the top).
    /// </summary>
    private int _viewportDepth;

    /// <summary>
    ///     How deep inside a marker the reading is (0 outside every marker); a marker may not use a marker.
    /// </summary>
    private int _markerDepth;

    /// <summary>
    ///     How many more operations may be added before the drawing is too complex.
    /// </summary>
    private int _budget;

    /// <summary>
    ///     The token of the compilation, which the decoding of an embedded image honors (CanvasNet decodes the pixels of some
    ///     files).
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SvgTranslator"/> class.
    /// </summary>
    /// <param name="fonts">The fonts the text is drawn with.</param>
    /// <param name="maxOperations">The most operations the drawing may have.</param>
    /// <param name="rasterizer">Draws one element with a filter into pixels, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">The token of the compilation, handed to the decoding of an embedded image.</param>
    private SvgTranslator(FontLibrary fonts, int maxOperations, SvgElementRasterizer? rasterizer, CancellationToken cancellationToken)
    {
        _fonts = fonts;
        _budget = maxOperations;
        _rasterizer = rasterizer;
        _cancellationToken = cancellationToken;
    }

    /// <summary>
    ///     The inherited properties that decide how a shape or a run of text is drawn.
    /// </summary>
    /// <param name="Fill">The fill color, or <see langword="null"/> for none.</param>
    /// <param name="FillColorAlpha">The opacity that the fill color itself carries.</param>
    /// <param name="FillOpacity">The <c>fill-opacity</c>.</param>
    /// <param name="Stroke">The stroke color, or <see langword="null"/> for none.</param>
    /// <param name="StrokeColorAlpha">The opacity that the stroke color itself carries.</param>
    /// <param name="StrokeOpacity">The <c>stroke-opacity</c>.</param>
    /// <param name="StrokeWidth">The stroke width in user units.</param>
    /// <param name="Cap">The line cap.</param>
    /// <param name="Join">The line join.</param>
    /// <param name="MiterLimit">The miter limit.</param>
    /// <param name="Dash">The dash pattern in user units (empty for a solid line), with an even count.</param>
    /// <param name="DashOffset">The dash offset in user units.</param>
    /// <param name="EvenOdd">Whether the fill rule is even-odd.</param>
    /// <param name="FontFamily">The font family chain as written.</param>
    /// <param name="FontSize">The font size in user units.</param>
    /// <param name="FontWeight">The font weight, 1 through 1000.</param>
    /// <param name="Italic">Whether the style is italic or oblique.</param>
    /// <param name="Anchor">The text anchor: <c>start</c>, <c>middle</c>, or <c>end</c>.</param>
    /// <param name="Baseline">The dominant baseline as written.</param>
    /// <param name="Preserve">Whether white space is preserved (<c>xml:space="preserve"</c>).</param>
    /// <param name="Visible">Whether shapes and text are drawn.</param>
    /// <param name="MarkerStart">The id of the marker that starts a path, line, polyline, or polygon, or <see langword="null"/> for none.</param>
    /// <param name="MarkerMid">The id of the marker at every vertex between the ends, or <see langword="null"/> for none.</param>
    /// <param name="MarkerEnd">The id of the marker that ends a path, line, polyline, or polygon, or <see langword="null"/> for none.</param>
    /// <param name="Color">The <c>color</c> property, which <c>currentColor</c> stands for.</param>
    /// <param name="ColorAlpha">The opacity that the <c>color</c> itself carries.</param>
    /// <param name="FillIsCurrent">Whether the fill is <c>currentColor</c> (inherited as that keyword, so that it follows the <c>color</c> of the element that is painted).</param>
    /// <param name="StrokeIsCurrent">Whether the stroke is <c>currentColor</c>.</param>
    /// <param name="FillPaintId">The id of the gradient that fills (when the fill is <c>url(#id)</c>, in which case <paramref name="Fill"/> is <see langword="null"/>), or <see langword="null"/>.</param>
    /// <param name="LetterSpacing">The space added after every character in user units (<c>letter-spacing</c>; 0 for <c>normal</c>).</param>
    /// <param name="WordSpacing">The space added after every space character in user units (<c>word-spacing</c>; 0 for <c>normal</c>).</param>
    private sealed record Style(
        Rgb? Fill,
        double FillColorAlpha,
        double FillOpacity,
        Rgb? Stroke,
        double StrokeColorAlpha,
        double StrokeOpacity,
        double StrokeWidth,
        VectorCap Cap,
        VectorJoin Join,
        double MiterLimit,
        double[] Dash,
        double DashOffset,
        bool EvenOdd,
        string FontFamily,
        double FontSize,
        double FontWeight,
        bool Italic,
        string Anchor,
        string Baseline,
        bool Preserve,
        bool Visible,
        string? MarkerStart,
        string? MarkerMid,
        string? MarkerEnd,
        Rgb Color,
        double ColorAlpha,
        bool FillIsCurrent,
        bool StrokeIsCurrent,
        string? FillPaintId = null,
        double LetterSpacing = 0,
        double WordSpacing = 0)
    {
        /// <summary>
        ///     Gets the initial values that SVG defines (black fill, no stroke, 16 unit sans-serif text, no markers).
        /// </summary>
        public static Style Initial { get; } = new(
            new Rgb(0, 0, 0), 1, 1, null, 1, 1, 1, VectorCap.Butt, VectorJoin.Miter, 4, [], 0, false,
            "sans-serif", 16, 400, false, "start", "auto", false, true, null, null, null, new Rgb(0, 0, 0), 1, false, false);
    }

    /// <summary>
    ///     Translates the SVG of a picture.
    /// </summary>
    /// <remarks>
    ///     The drawing has the natural size of the picture: the <c>viewBox</c> is mapped into it with the default alignment
    ///     (centered, whole picture visible), so a picture that is placed at any size keeps its proportions exactly as the
    ///     pixels did. The method never throws for the content of <paramref name="svg"/>.
    /// </remarks>
    /// <param name="svg">The SVG text.</param>
    /// <param name="naturalWidth">The natural width of the picture in pixels (what the pixel drawing of the same picture has), more than 0.</param>
    /// <param name="naturalHeight">The natural height of the picture in pixels, more than 0.</param>
    /// <param name="fonts">The fonts that text is drawn with.</param>
    /// <param name="maxOperations">The most operations (shapes, path segments, text runs) that the drawing may have; a larger picture returns no drawing.</param>
    /// <param name="drawing">Receives the drawing when the translation is exact.</param>
    /// <param name="reason">Receives why no drawing could be made, worded to complete "is drawn as pixels, not as vectors: ..." (empty on success).</param>
    /// <param name="placement">How the picture sits in the size it is given (the <c>background</c> of an SVG file, which CanvasNet does not apply to the text of a drawing), or <see langword="null"/> to draw it at its natural size on no background.</param>
    /// <param name="rasterizer">Draws one element into pixels, for an element that has a filter (the rest of the picture stays vector), or <see langword="null"/> when the caller has none: a filter on anything but text then returns a reason, and the whole picture is pixels.</param>
    /// <param name="cancellationToken">The token of the compilation: the decoding of an embedded PNG or JPEG file observes it, and a cancellation is never a reason (<see cref="OperationCanceledException"/> passes through).</param>
    /// <returns><see langword="true"/> when <paramref name="drawing"/> is set.</returns>
    public static bool TryTranslate(
        string svg,
        int naturalWidth,
        int naturalHeight,
        FontLibrary fonts,
        int maxOperations,
        [NotNullWhen(true)] out VectorDrawing? drawing,
        out string reason,
        SvgPlacement? placement = null,
        SvgElementRasterizer? rasterizer = null,
        CancellationToken cancellationToken = default)
    {
        drawing = null;
        reason = string.Empty;
        ArgumentNullException.ThrowIfNull(svg);
        ArgumentNullException.ThrowIfNull(fonts);
        if (naturalWidth <= 0 || naturalHeight <= 0)
        {
            reason = "the picture has no size";
            return false;
        }

        if (svg.Length > MaxSvgLength)
        {
            reason = "the SVG is too large";
            return false;
        }

        try
        {
            drawing = new SvgTranslator(fonts, maxOperations, rasterizer, cancellationToken).Run(svg, naturalWidth, naturalHeight, placement);
            return true;
        }
        catch (SvgUnsupportedException ex)
        {
            reason = ex.Message;
        }
        catch (XmlException ex)
        {
            // DTDs are prohibited, so a DOCTYPE lands here too; the message names the line and position of the text
            reason = $"the SVG cannot be read as XML ({FirstLine(ex.Message)})";
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException or InvalidOperationException)
        {
            // Defensive: a value that no check above anticipated must still not end the document
            reason = $"the SVG has a value that cannot be read ({FirstLine(ex.Message)})";
        }

        return false;
    }

    /// <summary>
    ///     Reads the SVG and builds the drawing.
    /// </summary>
    /// <param name="svg">The SVG text.</param>
    /// <param name="naturalWidth">The natural width in pixels.</param>
    /// <param name="naturalHeight">The natural height in pixels.</param>
    /// <param name="placement">How the picture sits in the size it is given, or <see langword="null"/> for none.</param>
    /// <returns>The drawing.</returns>
    private VectorDrawing Run(string svg, int naturalWidth, int naturalHeight, SvgPlacement? placement)
    {
        // The drawing is the size of the placement when there is one: the picture is fitted into it, centered, and the
        // background (if any) is the first thing drawn, so everything else shows over it
        var width = placement?.Width ?? naturalWidth;
        var height = placement?.Height ?? naturalHeight;
        var backgroundAlpha = 1.0;
        var background = placement?.Background is { } color ? ParsePaint(color, out backgroundAlpha) : null;
        if (background is { } fill)
        {
            Spend(1);
            _ops.Add(new VectorPath(
                [PathVerb.MoveTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.LineTo, PathVerb.Close],
                [0, 0, width, 0, width, height, 0, height],
                fill,
                backgroundAlpha,
                false,
                null,
                1,
                0,
                VectorCap.Butt,
                VectorJoin.Miter,
                4,
                [],
                0));
        }

        // The style sheets (which change how every element is drawn) and the ids that use elements refer to are found first, then
        // markers, filters, gradients, clip paths, and reused elements, because a shape may refer to one that is defined further on
        var hasStyle = svg.Contains("<style", StringComparison.Ordinal) || svg.Contains(":style", StringComparison.Ordinal);
        var hasUse = svg.Contains("<use", StringComparison.Ordinal) || svg.Contains(":use", StringComparison.Ordinal);
        if (hasStyle || hasUse)
        {
            ScanDocument(svg, hasStyle, hasUse);
        }

        if (svg.Contains("marker", StringComparison.Ordinal)
            || svg.Contains("filter", StringComparison.Ordinal)
            || svg.Contains("Gradient", StringComparison.Ordinal)
            || svg.Contains("clipPath", StringComparison.Ordinal)
            || _useIds.Count > 0)
        {
            CollectDefinitions(svg);
        }

        using var stringReader = new StringReader(svg);
        using var reader = XmlReader.Create(stringReader, CreateReaderSettings());
        // Everything before the root element is skipped, except a reference to a style sheet, which would change the drawing
        while (reader.Read() && reader.NodeType != XmlNodeType.Element)
        {
            if (reader.NodeType == XmlNodeType.ProcessingInstruction && reader.Name == "xml-stylesheet")
            {
                throw new SvgUnsupportedException("the SVG refers to a style sheet");
            }
        }

        if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "svg" || reader.NamespaceURI != SvgNamespace)
        {
            throw new SvgUnsupportedException("the document is not an SVG picture");
        }

        // The root: its size and viewBox give the transform from the user units of the picture to its natural size
        var props = ReadProperties(reader);
        if (props.TryGetValue("display", out var rootDisplay) && rootDisplay.Trim() == "none")
        {
            // A root that is not displayed draws nothing, whatever it holds; a style sheet in it could display it, though
            SkipDefinitions(reader);
            return new VectorDrawing(width, height, _ops);
        }

        RejectUnsupported(props);
        if (props.ContainsKey("transform"))
        {
            throw new SvgUnsupportedException("the SVG has a transform on the root element");
        }
        var matrix = RootMatrix(props, naturalWidth, naturalHeight, out var slice);
        _viewport = ViewportSize(props, naturalWidth, naturalHeight);

        // A placement size that differs from the natural size fits the natural picture into it (centered, the whole picture
        // visible, with the proportions kept), which is what CanvasNet does for the other kinds of picture
        var cutAtPicture = false;
        if (width != naturalWidth || height != naturalHeight)
        {
            var fitScale = Math.Min(width / (double)naturalWidth, height / (double)naturalHeight);
            var fit = new Matrix(fitScale, 0, 0, fitScale, (width - (naturalWidth * fitScale)) / 2, (height - (naturalHeight * fitScale)) / 2);
            matrix = fit.Then(matrix);

            // A viewBox that covers the picture (slice) reaches beyond it, and the picture is smaller than the drawing here, so
            // the cut at the edge of the picture is made by a clip (otherwise the edge of the drawing would make it)
            if (slice)
            {
                var edge = RectanglePath(0, 0, naturalWidth, naturalHeight, 0, 0);
                Spend(1);
                _ops.Add(new VectorClipStart(edge.Verbs.ToArray(), TransformCoordinates(edge.Coordinates, fit)));
                cutAtPicture = true;
            }
        }

        var style = Inherit(Style.Initial, props);
        if (props.TryGetValue("opacity", out var rootOpacity) && ParseOpacity(rootOpacity) < 1)
        {
            throw new SvgUnsupportedException("the SVG has an opacity on the whole picture");
        }

        _ancestors.Add(props);
        ReadChildren(reader, style, matrix, 1);
        if (cutAtPicture)
        {
            _ops.Add(new VectorClipEnd());
        }

        return new VectorDrawing(width, height, _ops);
    }

    /// <summary>
    ///     Creates the settings that every read of the SVG text uses: no DTD, no resolver, and a limit on the size.
    /// </summary>
    /// <returns>The settings.</returns>
    private static XmlReaderSettings CreateReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxSvgLength,
        IgnoreComments = true,
        CloseInput = false
    };

    /// <summary>
    ///     Computes the transform from the user units of the root element to the natural size of the picture.
    /// </summary>
    /// <remarks>
    ///     The <c>viewBox</c> is mapped into the picture by its <c>preserveAspectRatio</c>: <c>meet</c> (the default) fits the
    ///     whole box, <c>slice</c> covers the picture (the rest is cut off at its edge), and <c>none</c> scales the two axes
    ///     separately, so that a stroke is drawn wider in one direction than in the other, as SVG renderers do.
    /// </remarks>
    /// <param name="props">The properties of the root element.</param>
    /// <param name="naturalWidth">The natural width in pixels.</param>
    /// <param name="naturalHeight">The natural height in pixels.</param>
    /// <param name="slice">Receives whether the <c>viewBox</c> covers the picture and is cut off at its edge.</param>
    /// <returns>The transform.</returns>
    private static Matrix RootMatrix(Dictionary<string, string> props, int naturalWidth, int naturalHeight, out bool slice)
    {
        var (alignX, alignY, sliced, stretch) = ParseAspectRatio(props.GetValueOrDefault("preserveAspectRatio"), "the SVG uses");
        slice = false;
        if (!props.TryGetValue("viewBox", out var viewBox))
        {
            // Without a viewBox the user units are pixels and the drawing is the size that the width and height give
            if (!props.ContainsKey("width") || !props.ContainsKey("height"))
            {
                throw new SvgUnsupportedException("the SVG has neither a viewBox nor a width and height");
            }

            var width = Length(props, "width", 0);
            var height = Length(props, "height", 0);
            if (Math.Abs(width - naturalWidth) > 0.5 || Math.Abs(height - naturalHeight) > 0.5)
            {
                throw new SvgUnsupportedException("the size of the SVG differs from the size it is drawn at");
            }

            return Matrix.Identity;
        }

        var box = ParseNumberList(viewBox, "viewBox", ViewBoxNumbers);
        if (box.Count != 4 || box[2] <= 0 || box[3] <= 0)
        {
            throw new SvgUnsupportedException("the viewBox of the SVG is not valid");
        }

        // none: each axis has a scale of its own
        if (stretch)
        {
            var scaleX = naturalWidth / box[2];
            var scaleY = naturalHeight / box[3];
            return new Matrix(scaleX, 0, 0, scaleY, -box[0] * scaleX, -box[1] * scaleY);
        }

        // Scaled to fit (or to cover) and placed by the alignment, which is centered by default
        var fit = Math.Min(naturalWidth / box[2], naturalHeight / box[3]);
        var cover = Math.Max(naturalWidth / box[2], naturalHeight / box[3]);
        var scale = sliced ? cover : fit;
        slice = sliced && cover > fit;
        var tx = ((naturalWidth - (box[2] * scale)) * alignX) - (box[0] * scale);
        var ty = ((naturalHeight - (box[3] * scale)) * alignY) - (box[1] * scale);
        return new Matrix(scale, 0, 0, scale, tx, ty);
    }

    /// <summary>
    ///     Finds the size of the viewport of the picture in its user units: the size of its <c>viewBox</c>, or the natural size
    ///     when it has none. A percentage of a gradient in user space is a part of it.
    /// </summary>
    /// <param name="props">The properties of the root element (already checked by <see cref="RootMatrix"/>).</param>
    /// <param name="naturalWidth">The natural width in pixels.</param>
    /// <param name="naturalHeight">The natural height in pixels.</param>
    /// <returns>The width and height in user units.</returns>
    private static (double Width, double Height) ViewportSize(Dictionary<string, string> props, int naturalWidth, int naturalHeight)
    {
        if (props.TryGetValue("viewBox", out var viewBox))
        {
            var box = ParseNumberList(viewBox, "viewBox", ViewBoxNumbers);
            return (box[2], box[3]);
        }

        return (naturalWidth, naturalHeight);
    }

    /// <summary>
    ///     Reads the content of the element the reader is on, element by element, and leaves the reader after its end tag.
    /// </summary>
    /// <param name="r">The reader, on a start element.</param>
    /// <param name="style">The inherited style for the children.</param>
    /// <param name="matrix">The transform of the element.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    private void ReadChildren(XmlReader r, Style style, Matrix matrix, int depth)
    {
        if (r.IsEmptyElement)
        {
            r.Read();
            return;
        }

        r.Read();
        while (!r.EOF && r.NodeType != XmlNodeType.EndElement)
        {
            if (r.NodeType == XmlNodeType.Element)
            {
                ProcessElement(r, style, matrix, depth + 1);
            }
            else
            {
                r.Read();
            }
        }

        r.Read();
    }

    /// <summary>
    ///     Draws one element (and its children) and leaves the reader after its end tag.
    /// </summary>
    /// <param name="r">The reader, on a start element.</param>
    /// <param name="parent">The style of the parent.</param>
    /// <param name="parentMatrix">The transform of the parent.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    private void ProcessElement(XmlReader r, Style parent, Matrix parentMatrix, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new SvgUnsupportedException("the SVG is nested too deeply");
        }

        // Elements of other namespaces (editor data) and the elements that draw nothing are skipped with their content
        var name = r.LocalName;
        if (r.NamespaceURI == SvgNamespace && name is "defs" or "marker" or "filter" or "linearGradient" or "radialGradient" or "clipPath" or "symbol")
        {
            // Nothing in definitions is drawn unless it is used: markers, filters, gradients, clip paths, and the elements that a
            // use refers to were found before the drawing began, and are drawn where a shape, a paint, or a use refers to them.
            // The style sheets were read before as well
            SkipDefinitions(r);
            return;
        }

        if (r.NamespaceURI != SvgNamespace || name is "title" or "desc" or "metadata" or "style")
        {
            r.Skip();
            return;
        }

        var props = ReadProperties(r);
        if (props.TryGetValue("display", out var display) && display.Trim() == "none")
        {
            r.Skip();
            return;
        }

        var filter = TakeFilter(name, props, out var filterId);
        var clipId = TakeClipReference(props);
        RejectUnsupported(props);
        var style = Inherit(parent, props);
        var matrix = props.TryGetValue("transform", out var transform) ? parentMatrix.Then(ParseTransform(transform)) : parentMatrix;
        var opacity = props.TryGetValue("opacity", out var opacityText) ? ParseOpacity(opacityText) : 1;
        if (opacity <= 0)
        {
            r.Skip();
            return;
        }

        // A filter that is not the flat background of text is drawn for this element alone as pixels (as is that one when its
        // text is turned or has an opacity, which a box behind it cannot show exactly); everything else stays vector
        if (filterId is not null && (filter is null || (name == "text" && (opacity < 1 || !IsAxisAligned(matrix)))))
        {
            if (matrix.IsSingular)
            {
                r.Skip();
                return;
            }

            RasterizeElement(r, name, props, filterId, clipId, parent, matrix, opacity, depth);
            return;
        }

        ClipScope clip;
        switch (name)
        {
            case "g":
                if (opacity < 1)
                {
                    throw new SvgUnsupportedException("the SVG has an opacity on a group");
                }

                clip = BeginClip(clipId, matrix, false, null);
                if (clip.Hidden)
                {
                    r.Skip();
                    return;
                }

                _ancestors.Add(props);
                ReadChildren(r, style, matrix, depth);
                _ancestors.RemoveAt(_ancestors.Count - 1);
                EndClip(clip);
                return;
            case "text":
                if (filter is not null && opacity < 1)
                {
                    throw new SvgUnsupportedException("the SVG has an opacity on text with a filter");
                }

                clip = BeginClip(clipId, matrix, false, null);
                if (clip.Hidden)
                {
                    r.Skip();
                    return;
                }

                ReadText(r, props, style, matrix, opacity, depth, filter);
                EndClip(clip);
                return;
            case "use":
                if (opacity < 1)
                {
                    throw new SvgUnsupportedException("the SVG has an opacity on a use");
                }

                clip = BeginClip(clipId, matrix, false, null);
                if (!clip.Hidden)
                {
                    ExpandUse(props, style, matrix, depth);
                    EndClip(clip);
                }

                r.Skip();
                return;
            case "image":
                clip = BeginClip(clipId, matrix, false, null);
                if (!clip.Hidden)
                {
                    DrawImage(props, style, matrix, opacity);
                    EndClip(clip);
                }

                r.Skip();
                return;
            default:
                var shape = BuildShape(name, props, out var fillable);
                clip = BeginClip(clipId, matrix, true, clipId is null || shape is null ? null : PathBounds(shape));
                if (!clip.Hidden)
                {
                    DrawShape(name, shape, fillable, style, matrix, opacity);
                    EndClip(clip);
                }

                r.Skip();
                return;
        }
    }

    /// <summary>
    ///     Skips an element with its content, after checking that it is not nested too deeply: a <c>defs</c> element, a
    ///     definition that is drawn only where it is used, or a root element that is not displayed.
    /// </summary>
    /// <param name="r">The reader, on the start element; it is after the end tag afterwards.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the element is nested too deeply.</exception>
    private static void SkipDefinitions(XmlReader r)
    {
        using (var subtree = r.ReadSubtree())
        {
            var depth = 0;
            while (subtree.Read())
            {
                depth = Math.Max(depth, subtree.Depth);
                if (depth > MaxDepth)
                {
                    throw new SvgUnsupportedException("the SVG is nested too deeply");
                }
            }
        }

        // ReadSubtree leaves the reader on the end tag of the element
        r.Read();
    }

    /// <summary>
    ///     Builds the path of a shape element of the given name in the coordinates of the element.
    /// </summary>
    /// <param name="name">The local name of the element.</param>
    /// <param name="props">The attributes and style properties of the element.</param>
    /// <param name="fillable">Receives whether the element has an area that a fill paints (not a line).</param>
    /// <returns>The path, or <see langword="null"/> when the shape has no extent or no data.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for an element that is not a supported shape.</exception>
    private PathData? BuildShape(string name, Dictionary<string, string> props, out bool fillable)
    {
        PathData? path;
        fillable = true;
        switch (name)
        {
            case "rect":
                {
                    var width = Length(props, "width", 0);
                    var height = Length(props, "height", 0);
                    var (rx, ry) = RectangleRadii(props, width, height);
                    path = width > 0 && height > 0 ? RectanglePath(Length(props, "x", 0), Length(props, "y", 0), width, height, rx, ry) : null;
                    break;
                }

            case "circle":
                {
                    var radius = Length(props, "r", 0);
                    path = radius > 0 ? EllipsePath(Length(props, "cx", 0), Length(props, "cy", 0), radius, radius) : null;
                    break;
                }

            case "ellipse":
                {
                    var rx = Length(props, "rx", 0);
                    var ry = Length(props, "ry", 0);
                    path = rx > 0 && ry > 0 ? EllipsePath(Length(props, "cx", 0), Length(props, "cy", 0), rx, ry) : null;
                    break;
                }

            case "line":
                path = new PathData();
                path.MoveTo(Length(props, "x1", 0), Length(props, "y1", 0));
                path.LineTo(Length(props, "x2", 0), Length(props, "y2", 0));
                fillable = false;
                break;
            case "polyline":
            case "polygon":
                path = props.TryGetValue("points", out var points) ? PolyPath(points, name == "polygon", ref _budget) : null;
                break;
            case "path":
                path = props.TryGetValue("d", out var data) ? ParsePathData(data, ref _budget) : null;
                break;
            default:
                throw new SvgUnsupportedException($"the SVG uses the element '{name}'");
        }

        return path;
    }

    /// <summary>
    ///     Draws a shape element: its path with its fill and stroke, and its markers.
    /// </summary>
    /// <param name="name">The local name of the element.</param>
    /// <param name="path">The path that <see cref="BuildShape"/> made, or <see langword="null"/> for a shape that draws nothing.</param>
    /// <param name="fillable">Whether the element has an area that a fill paints (not a line).</param>
    /// <param name="style">The style of the element.</param>
    /// <param name="matrix">The transform of the element.</param>
    /// <param name="opacity">The opacity of the element.</param>
    private void DrawShape(string name, PathData? path, bool fillable, Style style, Matrix matrix, double opacity)
    {
        if (path is not null)
        {
            EmitPath(path, style, matrix, opacity, fillable);
            if (_measureDepth == 0 && name is "path" or "line" or "polyline" or "polygon")
            {
                DrawMarkers(path, style, matrix, opacity);
            }
        }
    }

    /// <summary>
    ///     Computes the corner radii of a rectangle: a missing one follows the other, and each is at most half the side.
    /// </summary>
    /// <param name="props">The attributes of the rectangle.</param>
    /// <param name="width">The width of the rectangle.</param>
    /// <param name="height">The height of the rectangle.</param>
    /// <returns>The horizontal and vertical radius.</returns>
    private static (double Rx, double Ry) RectangleRadii(Dictionary<string, string> props, double width, double height)
    {
        var hasX = props.ContainsKey("rx");
        var hasY = props.ContainsKey("ry");
        var rx = hasX ? Length(props, "rx", 0) : 0;
        var ry = hasY ? Length(props, "ry", 0) : 0;
        if (hasX && !hasY)
        {
            ry = rx;
        }
        else if (hasY && !hasX)
        {
            rx = ry;
        }

        return (Math.Clamp(rx, 0, width / 2), Math.Clamp(ry, 0, height / 2));
    }

    /// <summary>
    ///     Adds the drawing operation for a path: its coordinates transformed into the drawing, with fill and stroke.
    /// </summary>
    /// <param name="path">The path in the coordinates of its element.</param>
    /// <param name="style">The style of the element.</param>
    /// <param name="matrix">The transform of the element into the drawing.</param>
    /// <param name="opacity">The opacity of the element.</param>
    /// <param name="fillable">Whether the element has an area that a fill paints (not a line).</param>
    private void EmitPath(PathData path, Style style, Matrix matrix, double opacity, bool fillable)
    {
        var fill = fillable ? style.Fill : null;
        var stroke = style.Stroke is not null && style.StrokeWidth > 0 ? style.Stroke : null;
        var fillAlpha = style.FillColorAlpha * style.FillOpacity * opacity;
        var strokeAlpha = style.StrokeColorAlpha * style.StrokeOpacity * opacity;

        // A fill that refers to a gradient is a color (a gradient of one stop), a gradient, or nothing
        VectorGradient? gradient = null;
        if (fillable && style.FillPaintId is { } paintId && style.Visible && style.FillOpacity * opacity > 0)
        {
            (fill, fillAlpha, gradient) = ResolveGradientFill(paintId, path, matrix, style.FillOpacity * opacity);
        }

        if (fillAlpha <= 0)
        {
            fill = null;
        }

        if (strokeAlpha <= 0)
        {
            stroke = null;
        }

        if (!style.Visible || path.Verbs.Count == 0 || (fill is null && gradient is null && stroke is null))
        {
            return;
        }

        // The opacity of a shape is applied to fill and stroke alike, which is exact only when only one of them is painted
        if (opacity < 1 && (fill is not null || gradient is not null) && stroke is not null)
        {
            throw new SvgUnsupportedException("the SVG has an opacity on a shape that has a fill and a stroke");
        }

        // A stroke is as wide as the transform makes it in each direction, which one scale factor gives only for a similarity
        // transform. Under any other (an uneven scale, a skew) the fill is drawn as usual, and the stroke is drawn under the
        // transform itself, in the coordinates of the element, so that it is distorted as SVG renderers distort it. An element
        // under a transform that squashes it to a line or a point is not drawn at all
        if (stroke is not null && matrix.IsSingular)
        {
            return;
        }

        var distorted = stroke is not null && !matrix.IsSimilarity();
        var hasFill = fill is not null || gradient is not null;
        Spend(distorted && hasFill ? 2 : 1);
        var coordinates = new double[path.Coordinates.Count];
        for (var i = 0; i + 1 < coordinates.Length; i += 2)
        {
            var x = path.Coordinates[i];
            var y = path.Coordinates[i + 1];
            coordinates[i] = CheckCoordinate((matrix.A * x) + (matrix.C * y) + matrix.E);
            coordinates[i + 1] = CheckCoordinate((matrix.B * x) + (matrix.D * y) + matrix.F);
        }

        if (distorted)
        {
            if (hasFill)
            {
                _ops.Add(new VectorPath(path.Verbs.ToArray(), coordinates, fill, fillAlpha, style.EvenOdd, null, 1, 0, VectorCap.Butt, VectorJoin.Miter, 4, [], 0, gradient));
            }

            _ops.Add(new VectorPath(
                path.Verbs.ToArray(),
                path.Coordinates.Select(CheckCoordinate).ToArray(),
                null,
                1,
                style.EvenOdd,
                stroke,
                strokeAlpha,
                CheckCoordinate(style.StrokeWidth),
                style.Cap,
                style.Join,
                CheckCoordinate(style.MiterLimit),
                ScaleLengths(style.Dash, 1),
                style.Dash.Length == 0 ? 0 : CheckCoordinate(style.DashOffset),
                null,
                new VectorTransform(
                    CheckCoordinate(matrix.A),
                    CheckCoordinate(matrix.B),
                    CheckCoordinate(matrix.C),
                    CheckCoordinate(matrix.D),
                    CheckCoordinate(matrix.E),
                    CheckCoordinate(matrix.F))));
            return;
        }

        var scale = matrix.LengthScale;
        var dash = stroke is null ? [] : ScaleLengths(style.Dash, scale);
        _ops.Add(new VectorPath(
            path.Verbs.ToArray(),
            coordinates,
            fill,
            fillAlpha,
            style.EvenOdd,
            stroke,
            strokeAlpha,
            stroke is null ? 0 : CheckCoordinate(style.StrokeWidth * scale),
            style.Cap,
            style.Join,
            CheckCoordinate(style.MiterLimit),
            dash,
            stroke is null || dash.Length == 0 ? 0 : CheckCoordinate(style.DashOffset * scale),
            gradient));
    }

    /// <summary>
    ///     Counts operations against the limit.
    /// </summary>
    /// <param name="count">The number of operations added.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the limit is exceeded.</exception>
    private void Spend(int count) => Charge(ref _budget, count);

    /// <summary>
    ///     Takes operations from a budget.
    /// </summary>
    /// <param name="budget">The number of operations that may still be added; reduced by <paramref name="count"/>.</param>
    /// <param name="count">The number of operations added.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the budget is used up.</exception>
    private static void Charge(ref int budget, int count)
    {
        budget -= count;
        if (budget < 0)
        {
            throw new SvgUnsupportedException("the drawing has too many operations");
        }
    }

    /// <summary>
    ///     Checks that a number that is put into the drawing (a coordinate, a length, or a factor of a matrix, after every
    ///     transform is applied) is of reasonable size.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The same number.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the number is not finite or is far outside any picture.</exception>
    private static double CheckCoordinate(double value) =>
        double.IsFinite(value) && Math.Abs(value) <= MaxCoordinate
            ? value
            : throw new SvgUnsupportedException("the SVG has numbers that are out of range");

    /// <summary>
    ///     Scales lengths (the dashes of a stroke) and checks each result.
    /// </summary>
    /// <param name="lengths">The lengths in user units.</param>
    /// <param name="scale">The factor to the drawing.</param>
    /// <returns>The lengths in the drawing.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when a result is out of range.</exception>
    private static double[] ScaleLengths(IEnumerable<double> lengths, double scale) =>
        lengths.Select(length => CheckCoordinate(length * scale)).ToArray();

    /// <summary>
    ///     Reads the properties of the element the reader is on: its attributes, then the declarations of the rules of the style
    ///     sheet that select it, then the declarations of its <c>style</c> attribute, which win.
    /// </summary>
    /// <remarks>
    ///     The order is the cascade of CSS for what an SVG can state: a presentation attribute is the weakest, a rule of the
    ///     style sheet beats it (the more specific rule, and of equal specificity the later one, wins), the <c>style</c>
    ///     attribute beats the rules, and a declaration marked <c>!important</c> beats every declaration that is not (an
    ///     important declaration of the style attribute beats an important rule).
    /// </remarks>
    /// <param name="r">The reader, on a start element; it is back on the element afterwards.</param>
    /// <returns>The properties by name (<c>xml:space</c> for the white space attribute, <c>xlink:href</c> for the link attribute of the old namespace).</returns>
    private Dictionary<string, string> ReadProperties(XmlReader r)
    {
        if (r.AttributeCount > MaxAttributes)
        {
            throw new SvgUnsupportedException("an element of the SVG has too many attributes");
        }

        var props = new Dictionary<string, string>(StringComparer.Ordinal);
        if (r.MoveToFirstAttribute())
        {
            do
            {
                if (r.NamespaceURI.Length == 0)
                {
                    props[r.LocalName] = r.Value;
                }
                else if (r.NamespaceURI == XmlNamespace && r.LocalName == "space")
                {
                    props["xml:space"] = r.Value;
                }
                else if (r.NamespaceURI == XLinkNamespace && r.LocalName == "href")
                {
                    props["xlink:href"] = r.Value;
                }
            }
            while (r.MoveToNextAttribute());
            r.MoveToElement();
        }

        var rules = _sheet?.Select(r.LocalName, props);
        var inline = props.TryGetValue("style", out var declarations) ? ParseStyleAttribute(declarations) : null;
        if (rules is null && inline is null)
        {
            return props;
        }

        // Of equal importance the later declaration wins, and every important declaration wins over the others
        for (var pass = 0; pass < 2; pass++)
        {
            var important = pass == 1;
            if (rules is not null)
            {
                foreach (var rule in rules)
                {
                    foreach (var (name, value, isImportant) in rule.Declarations)
                    {
                        if (isImportant == important)
                        {
                            props[name] = value;
                        }
                    }
                }
            }

            if (inline is not null)
            {
                foreach (var (name, value, isImportant) in inline)
                {
                    if (isImportant == important)
                    {
                        props[name] = value;
                    }
                }
            }
        }

        return props;
    }

    /// <summary>
    ///     Throws for a property that makes the picture impossible to draw exactly.
    /// </summary>
    /// <param name="props">The properties of an element.</param>
    private static void RejectUnsupported(Dictionary<string, string> props)
    {
        foreach (var name in UnsupportedProperties)
        {
            if (props.TryGetValue(name, out var value) && !NeutralValues.Contains(value.Trim()))
            {
                throw new SvgUnsupportedException($"the SVG uses '{name}', which cannot be drawn as vectors");
            }
        }
    }

    /// <summary>
    ///     Applies the inherited properties of an element to the style of its parent.
    /// </summary>
    /// <param name="parent">The style of the parent.</param>
    /// <param name="props">The properties of the element.</param>
    /// <returns>The style of the element.</returns>
    private static Style Inherit(Style parent, Dictionary<string, string> props)
    {
        var style = parent;

        // The font size is applied before the other properties: it is what an em of the spacing is of, and an em or a percentage
        // of the font size itself is of the size that the parent has
        if (props.TryGetValue("font-size", out var sizeText) && sizeText.Trim() != "inherit")
        {
            style = style with { FontSize = ParseFontSize(sizeText.Trim(), parent.FontSize) };
        }

        foreach (var (name, raw) in props)
        {
            var value = raw.Trim();
            if (value == "inherit")
            {
                continue;
            }

            // The keywords of CSS that reset a property: the initial value, or (for these inherited properties) what the parent has
            if (name is "font-weight" or "font-style" or "font-family" or "text-anchor"
                && (value.Equals("initial", StringComparison.OrdinalIgnoreCase) || value.Equals("unset", StringComparison.OrdinalIgnoreCase)))
            {
                style = value.Equals("initial", StringComparison.OrdinalIgnoreCase) ? WithInitial(style, name) : style;
                continue;
            }

            switch (name)
            {
                case "color":
                    style = WithColor(style, value);
                    break;
                case "fill":
                    style = WithFill(style, value);
                    break;
                case "stroke":
                    style = WithStroke(style, value);
                    break;
                case "fill-opacity":
                    style = style with { FillOpacity = ParseOpacity(value) };
                    break;
                case "stroke-opacity":
                    style = style with { StrokeOpacity = ParseOpacity(value) };
                    break;
                case "stroke-width":
                    style = style with { StrokeWidth = Math.Max(ParseLength(value, "stroke-width"), 0) };
                    break;
                case "stroke-linecap":
                    style = style with { Cap = ParseCap(value) };
                    break;
                case "stroke-linejoin":
                    style = style with { Join = ParseJoin(value) };
                    break;
                case "stroke-miterlimit":
                    style = style with { MiterLimit = Math.Max(ParseNumber(value, "stroke-miterlimit"), 1) };
                    break;
                case "stroke-dasharray":
                    style = style with { Dash = ParseDashArray(value) };
                    break;
                case "stroke-dashoffset":
                    style = style with { DashOffset = ParseLength(value, "stroke-dashoffset") };
                    break;
                case "fill-rule" or "font-style" or "text-anchor" or "xml:space" or "visibility":
                    style = WithKeyword(style, name, value);
                    break;
                case "font-family":
                    style = style with { FontFamily = value };
                    break;
                case "font-size":
                    // Applied before the loop
                    break;
                case "font-weight":
                    style = style with { FontWeight = ParseFontWeight(value, style.FontWeight) };
                    break;
                case "dominant-baseline":
                    style = style with { Baseline = value };
                    break;
                case "marker":
                    // The shorthand sets all three markers
                    var all = ParseMarkerReference(value);
                    style = style with { MarkerStart = all, MarkerMid = all, MarkerEnd = all };
                    break;
                case "marker-start":
                    style = style with { MarkerStart = ParseMarkerReference(value) };
                    break;
                case "marker-mid":
                    style = style with { MarkerMid = ParseMarkerReference(value) };
                    break;
                case "marker-end":
                    style = style with { MarkerEnd = ParseMarkerReference(value) };
                    break;
            }
        }

        // The spacing comes after the loop because an em of it is of the font size of the element itself
        if (props.TryGetValue("letter-spacing", out var letterText) && letterText.Trim() != "inherit")
        {
            style = style with { LetterSpacing = ParseSpacing(letterText.Trim(), style.FontSize, parent.LetterSpacing, "letter-spacing") };
        }

        if (props.TryGetValue("word-spacing", out var wordText) && wordText.Trim() != "inherit")
        {
            style = style with { WordSpacing = ParseSpacing(wordText.Trim(), style.FontSize, parent.WordSpacing, "word-spacing") };
        }

        return ResolveCurrentColors(style);
    }

    /// <summary>
    ///     Gives an inherited property of the text its initial value, which is what the CSS keyword <c>initial</c> means.
    /// </summary>
    /// <param name="style">The style so far.</param>
    /// <param name="name">The name of the property: <c>font-weight</c>, <c>font-style</c>, <c>font-family</c>, or <c>text-anchor</c>.</param>
    /// <returns>The style with the initial value of the property.</returns>
    private static Style WithInitial(Style style, string name) =>
        name switch
        {
            "font-weight" => style with { FontWeight = Style.Initial.FontWeight },
            "font-style" => style with { Italic = Style.Initial.Italic },
            "font-family" => style with { FontFamily = Style.Initial.FontFamily },
            _ => style with { Anchor = Style.Initial.Anchor }
        };

    /// <summary>
    ///     Parses a <c>letter-spacing</c> or <c>word-spacing</c>: <c>normal</c> (no extra space), a length (a number, <c>px</c>,
    ///     <c>pt</c>, or <c>em</c> of the font size of the element), <c>initial</c>, or <c>unset</c>.
    /// </summary>
    /// <param name="value">The trimmed value.</param>
    /// <param name="fontSize">The font size of the element in user units, which an <c>em</c> is of.</param>
    /// <param name="inherited">The spacing of the parent, which <c>unset</c> keeps (both properties are inherited).</param>
    /// <param name="what">The name of the property, for the reason.</param>
    /// <returns>The space in user units.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a percentage, a unit that is not worked out, or a value that is not a length.</exception>
    private static double ParseSpacing(string value, double fontSize, double inherited, string what)
    {
        var text = value.ToLowerInvariant();
        switch (text)
        {
            case "normal" or "initial":
                return 0;
            case "unset":
                return inherited;
        }

        double spacing;
        if (text.EndsWith('%'))
        {
            throw new SvgUnsupportedException($"the {what} '{Shorten(value)}' is a percentage, which cannot be drawn as vectors");
        }

        if (text.EndsWith("em", StringComparison.Ordinal) && !text.EndsWith("rem", StringComparison.Ordinal))
        {
            spacing = ParseNumber(text[..^2], what) * fontSize;
        }
        else if (text.EndsWith("pt", StringComparison.Ordinal))
        {
            spacing = ParseNumber(text[..^2], what) * 4 / 3;
        }
        else
        {
            spacing = ParseLength(text, what);
        }

        return Math.Abs(spacing) <= MaxSpacing ? spacing : throw new SvgUnsupportedException($"the {what} '{Shorten(value)}' is not usable");
    }

    /// <summary>
    ///     Applies a property whose value is one of a few keywords. A value that is not one of them is invalid, and CSS
    ///     ignores an invalid value, so the property keeps the value that it inherits (it is not reset to its initial value).
    /// </summary>
    /// <param name="style">The style so far, with the inherited values.</param>
    /// <param name="name">The name of the property: <c>fill-rule</c>, <c>font-style</c>, <c>text-anchor</c>, <c>xml:space</c>, or <c>visibility</c>.</param>
    /// <param name="value">The trimmed value.</param>
    /// <returns>The style with the keyword applied; the same style for an invalid value.</returns>
    private static Style WithKeyword(Style style, string name, string value)
    {
        switch (name)
        {
            case "fill-rule":
                return KeywordOf(value, "nonzero", "evenodd") is { } rule ? style with { EvenOdd = rule == "evenodd" } : style;
            case "font-style":
                return KeywordOf(value, "normal", "italic", "oblique") is { } fontStyle ? style with { Italic = fontStyle != "normal" } : style;
            case "text-anchor":
                return KeywordOf(value, "start", "middle", "end") is { } anchor ? style with { Anchor = anchor } : style;
            case "visibility":
                return KeywordOf(value, "visible", "hidden", "collapse") is { } visibility ? style with { Visible = visibility == "visible" } : style;
            default:
                // xml:space is an XML attribute, whose values are case-sensitive
                return value is "default" or "preserve" ? style with { Preserve = value == "preserve" } : style;
        }
    }

    /// <summary>
    ///     Finds the keyword that a value is (a CSS keyword is matched without regard to the case of ASCII letters).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="keywords">The valid keywords, in lower case.</param>
    /// <returns>The keyword in lower case, or <see langword="null"/> when the value is none of them.</returns>
    private static string? KeywordOf(string value, params string[] keywords) =>
        keywords.FirstOrDefault(keyword => keyword.Equals(value, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Applies the <c>color</c> property.
    /// </summary>
    /// <param name="style">The style so far.</param>
    /// <param name="value">The value of the property.</param>
    /// <returns>The style with the color; unchanged for <c>currentColor</c>, which keeps the color that is inherited.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a value that is not a color.</exception>
    private static Style WithColor(Style style, string value)
    {
        if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
        {
            return style;
        }

        // A color that is "transparent" has no opacity, which paints nothing
        if (value.Equals("transparent", StringComparison.OrdinalIgnoreCase))
        {
            return style with { Color = new Rgb(0, 0, 0), ColorAlpha = 0 };
        }

        var color = ParsePaint(value, out var alpha) ?? throw new SvgUnsupportedException($"the color '{Shorten(value)}' is not understood");
        return style with { Color = color, ColorAlpha = alpha };
    }

    /// <summary>
    ///     Applies the <c>fill</c> property.
    /// </summary>
    /// <param name="style">The style so far.</param>
    /// <param name="value">The value of the property.</param>
    /// <returns>The style with the fill; <c>currentColor</c> is kept as that keyword and resolved with the color of the element, and a reference to a paint server (a gradient) is kept as the id to resolve where the shape is drawn.</returns>
    private static Style WithFill(Style style, string value)
    {
        if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
        {
            return style with { FillIsCurrent = true, FillPaintId = null };
        }

        if (value.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
        {
            return style with { Fill = null, FillColorAlpha = 1, FillIsCurrent = false, FillPaintId = ParseUrlReference(value, "fill") };
        }

        return style with { Fill = ParsePaint(value, out var alpha), FillColorAlpha = alpha, FillIsCurrent = false, FillPaintId = null };
    }

    /// <summary>
    ///     Applies the <c>stroke</c> property.
    /// </summary>
    /// <param name="style">The style so far.</param>
    /// <param name="value">The value of the property.</param>
    /// <returns>The style with the stroke; <c>currentColor</c> is kept as that keyword and resolved with the color of the element.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a stroke that is a gradient or another paint server, which cannot be drawn as vectors.</exception>
    private static Style WithStroke(Style style, string value)
    {
        if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
        {
            return style with { StrokeIsCurrent = true };
        }

        if (value.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
        {
            throw new SvgUnsupportedException("the SVG strokes with a gradient or other paint server, which cannot be drawn as vectors");
        }

        return style with { Stroke = ParsePaint(value, out var alpha), StrokeColorAlpha = alpha, StrokeIsCurrent = false };
    }

    /// <summary>
    ///     Gives a fill or stroke of <c>currentColor</c> the color of the element that it belongs to, which is how CSS inherits
    ///     the keyword: a child with its own <c>color</c> is painted with that, not with the color of its parent.
    /// </summary>
    /// <param name="style">The style of an element with all of its properties applied.</param>
    /// <returns>The style with the colors that <c>currentColor</c> stands for.</returns>
    private static Style ResolveCurrentColors(Style style)
    {
        if (style.FillIsCurrent)
        {
            style = style with { Fill = style.Color, FillColorAlpha = style.ColorAlpha };
        }

        return style.StrokeIsCurrent ? style with { Stroke = style.Color, StrokeColorAlpha = style.ColorAlpha } : style;
    }

    /// <summary>
    ///     Parses a <c>stroke-linecap</c>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The cap.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for another value.</exception>
    private static VectorCap ParseCap(string value) =>
        value switch
        {
            "round" => VectorCap.Round,
            "square" => VectorCap.Square,
            "butt" => VectorCap.Butt,
            _ => throw new SvgUnsupportedException($"the stroke-linecap '{Shorten(value)}' is not understood")
        };

    /// <summary>
    ///     Parses a <c>stroke-linejoin</c>: the three joins that the drawing has. The joins of SVG 2 that differ from them
    ///     (<c>miter-clip</c> cuts a miter that is too long instead of making it a bevel, <c>arcs</c> rounds the corner with an arc
    ///     of the curvature of the lines) cannot be drawn exactly, so the whole picture is drawn as pixels.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The join.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for <c>miter-clip</c>, <c>arcs</c>, and any other value.</exception>
    private static VectorJoin ParseJoin(string value) =>
        value switch
        {
            "round" => VectorJoin.Round,
            "bevel" => VectorJoin.Bevel,
            "miter" => VectorJoin.Miter,
            "miter-clip" or "arcs" => throw new SvgUnsupportedException($"the stroke-linejoin '{value}' cannot be drawn as vectors"),
            _ => throw new SvgUnsupportedException($"the stroke-linejoin '{Shorten(value)}' is not understood")
        };

    /// <summary>
    ///     Parses a <c>stroke-dasharray</c>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The lengths of dashes and gaps with an even count (an odd list is repeated), or an empty list for a solid line.</returns>
    private static double[] ParseDashArray(string value)
    {
        if (value == "none")
        {
            return [];
        }

        var lengths = ParseNumberList(value, "dash length", MaxDashEntries);
        if (lengths.Count == 0 || lengths.Any(length => length < 0) || lengths.Sum() <= 0)
        {
            // A list that is empty, negative, or all zero draws a solid line
            return [];
        }

        return lengths.Count % 2 == 0 ? [.. lengths] : [.. lengths, .. lengths];
    }

    /// <summary>
    ///     The size of text in user units that <c>font-size: medium</c> (and <c>initial</c>) means, and the sizes that the other
    ///     keywords of CSS stand for, which are the sizes that browsers use at that medium size.
    /// </summary>
    private static readonly Dictionary<string, double> FontSizeKeywords = new(StringComparer.Ordinal)
    {
        ["xx-small"] = 9,
        ["x-small"] = 10,
        ["small"] = 13,
        ["medium"] = 16,
        ["large"] = 18,
        ["x-large"] = 24,
        ["xx-large"] = 32,
        ["xxx-large"] = 48
    };

    /// <summary>
    ///     The factor between one size and the next that <c>larger</c> and <c>smaller</c> step by.
    /// </summary>
    private const double FontSizeStep = 1.2;

    /// <summary>
    ///     Parses a font size in user units: a number, <c>px</c>, <c>pt</c>, <c>em</c> or a percentage (of the size of the parent),
    ///     a size keyword (<c>xx-small</c> through <c>xxx-large</c>, <c>medium</c>), <c>larger</c> or <c>smaller</c> (one step
    ///     of 1.2 from the size of the parent), <c>initial</c> (the medium size), or <c>unset</c> (the size of the parent).
    /// </summary>
    /// <param name="value">The trimmed value.</param>
    /// <param name="inherited">The font size of the parent in user units.</param>
    /// <returns>The size in user units, more than 0 and at most 10000.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a unit that is not worked out, a value that is not a size, or a size that is not usable.</exception>
    private static double ParseFontSize(string value, double inherited)
    {
        var text = value.ToLowerInvariant();
        double size;
        if (text == "initial")
        {
            size = FontSizeKeywords["medium"];
        }
        else if (text == "unset")
        {
            size = inherited;
        }
        else if (text == "larger")
        {
            size = inherited * FontSizeStep;
        }
        else if (text == "smaller")
        {
            size = inherited / FontSizeStep;
        }
        else if (FontSizeKeywords.TryGetValue(text, out var keyword))
        {
            size = keyword;
        }
        else if (text.EndsWith('%'))
        {
            size = ParseNumber(text[..^1], "font-size") * inherited / 100;
        }
        else if (text.EndsWith("em", StringComparison.Ordinal) && !text.EndsWith("rem", StringComparison.Ordinal))
        {
            size = ParseNumber(text[..^2], "font-size") * inherited;
        }
        else if (text.EndsWith("pt", StringComparison.Ordinal))
        {
            size = ParseNumber(text[..^2], "font-size") * 4 / 3;
        }
        else
        {
            size = ParseLength(text, "font-size");
        }

        return size is > 0 and <= 10_000 ? size : throw new SvgUnsupportedException($"the font-size '{Shorten(value)}' is not usable");
    }

    /// <summary>
    ///     Parses a <c>font-weight</c>: a keyword, or a number from 1 through 1000; <c>bolder</c> and <c>lighter</c> are worked out
    ///     from the weight of the parent by the table of CSS.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="inherited">The weight of the parent.</param>
    /// <returns>The weight.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the value is not a keyword or a number from 1 through 1000.</exception>
    private static double ParseFontWeight(string value, double inherited)
    {
        switch (value)
        {
            case "normal":
                return 400;
            case "bold":
                return 700;
            case "bolder":
                if (inherited < 350)
                {
                    return 400;
                }

                return inherited < 550 ? 700 : 900;
            case "lighter":
                if (inherited < 550)
                {
                    return 100;
                }

                return inherited < 750 ? 400 : 700;
            default:
                var weight = ParseNumber(value, "font-weight");
                return weight is >= 1 and <= 1000 ? weight : throw new SvgUnsupportedException($"the font-weight '{Shorten(value)}' is not usable");
        }
    }

    /// <summary>
    ///     Takes the first line of a message and cuts it.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The first line, at most 120 characters.</returns>
    private static string FirstLine(string message)
    {
        var line = message.Split('\n', 2)[0].Trim();
        return line.Length <= 120 ? line : line[..120] + "...";
    }
}
