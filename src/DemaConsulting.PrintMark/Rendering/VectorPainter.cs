using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Rendering;

/// <summary>
///     Replays a <see cref="VectorDrawing"/> onto the content of a PDF page as paths, gradients, embedded images, and real
///     text: the vector counterpart of drawing an image.
/// </summary>
/// <remarks>
///     <para>
///         The painter knows how to write the operations of a drawing and nothing else: it draws no structure and decides no
///         tagging (the caller wraps the call in the figure's marked content or in an artifact), it reads no layout, and it
///         touches no file. The picture is clipped to the box it is placed in and starts with an opaque white rectangle, which
///         is what the pixels it replaces have, so that a picture looks the same on any page color; a drawing that is marked
///         transparent (an equation, which stands in text on the background of the text) has no such rectangle.
///     </para>
///     <para>
///         One transform maps the drawing (units of 1/96 inch, y growing downward) to the box, so every coordinate of the
///         drawing is written as it is; text is written with the embedded font of its face and a text matrix that undoes the
///         flip of that transform, which keeps it upright and selectable. Opacity uses a graphics state that is set and
///         restored around the one operation it belongs to; the stroke settings are written only when they change. A clip of
///         the drawing (the box of a marker, the clip path of an element) is a saved graphics state with the clip path by the
///         rule that the clip states, restored at its end, with the remembered settings restored with it. A gradient fills its
///         path as a shading painted over the path as a clip, with the transform of the gradient, inside one saved state; an
///         image is drawn into the unit square under its own transform, in a saved state of its own.
///     </para>
///     <para>
///         Output is deterministic: operations are written in the order of the drawing with numbers that PdfKit formats
///         in the invariant culture. The methods are static and hold no state.
///     </para>
/// </remarks>
internal static class VectorPainter
{
    /// <summary>
    ///     Draws a drawing into a box on a page.
    /// </summary>
    /// <param name="content">The content builder of the page; it must be at page level (not inside a path or a text object).</param>
    /// <param name="drawing">The drawing.</param>
    /// <param name="x">The distance of the left edge of the box from the left edge of the page, in points.</param>
    /// <param name="yTop">The distance of the top edge of the box from the top of the page, in points.</param>
    /// <param name="width">The width of the box in points; the drawing is scaled to it.</param>
    /// <param name="height">The height of the box in points; the drawing is scaled to it.</param>
    /// <param name="pageHeight">The height of the page in points, which turns the downward distance into the PDF coordinate.</param>
    public static void Draw(PdfContentBuilder content, VectorDrawing drawing, double x, double yTop, double width, double height, double pageHeight)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(drawing);

        var bottom = pageHeight - yTop - height;
        content.SaveState();

        // Nothing is drawn outside the box, and the box is white where the picture draws nothing (not for an equation, which
        // stands in text on the color of the text's background)
        content.Rectangle(x, bottom, width, height).Clip().EndPath();
        if (!drawing.Transparent)
        {
            content.SetFillColor(PdfColor.White).Rectangle(x, bottom, width, height).Fill();
        }

        // The drawing has y growing downward from its top-left corner: scale it to the box and flip it
        content.Transform(new PdfMatrix(width / drawing.Width, 0, 0, -height / drawing.Height, x, pageHeight - yTop));

        var state = new PenState();
        var saved = new Stack<PenState>();
        foreach (var op in drawing.Ops)
        {
            switch (op)
            {
                case VectorPath path:
                    DrawPath(content, path, ref state);
                    break;
                case VectorText text:
                    DrawText(content, text, ref state);
                    break;
                case VectorImage image:
                    DrawImage(content, image);
                    break;
                case VectorClipStart clip:
                    // The settings that are known now are the ones that come back at the end of the clip
                    saved.Push(state);
                    content.SaveState();
                    AppendSegments(content, clip.Verbs, clip.Coordinates);
                    content.Clip(clip.EvenOdd ? PdfFillRule.EvenOdd : PdfFillRule.NonZeroWinding).EndPath();
                    break;
                case VectorClipEnd when saved.Count > 0:
                    content.RestoreState();
                    state = saved.Pop();
                    break;
            }
        }

        // A drawing that does not close its clips is still written as balanced content
        while (saved.Count > 0)
        {
            content.RestoreState();
            saved.Pop();
        }

        content.RestoreState();
    }

    /// <summary>
    ///     Fills the inside of a path with a gradient: the path is the clip, the transform of the gradient makes the system the
    ///     shading is written in, and the shading paints over the clip. Everything is inside one saved graphics state, so
    ///     nothing it sets outlives the fill.
    /// </summary>
    /// <remarks>
    ///     A shading that has stops with an opacity below one is written by PdfKit with a luminosity soft mask, which PDF/A-1
    ///     forbids and PDF/A-2 and later (so the PDF/A-3 that the library writes) allows; the opacity of the filled shape is
    ///     already in the stops, so no other opacity is set.
    /// </remarks>
    /// <param name="content">The content builder.</param>
    /// <param name="path">The path that the gradient fills.</param>
    /// <param name="gradient">The gradient.</param>
    private static void DrawGradientFill(PdfContentBuilder content, VectorPath path, VectorGradient gradient)
    {
        content.SaveState();
        AppendSegments(content, path);
        content.Clip(path.EvenOdd ? PdfFillRule.EvenOdd : PdfFillRule.NonZeroWinding).EndPath();
        content.Transform(new PdfMatrix(gradient.A, gradient.B, gradient.C, gradient.D, gradient.E, gradient.F));
        content.PaintShading(ToShading(gradient));
        content.RestoreState();
    }

    /// <summary>
    ///     Makes the shading of a gradient: the gradient continues with its end colors beyond its ends.
    /// </summary>
    /// <param name="gradient">The gradient, with at least two stops, two different points (or a start circle that differs from the end circle).</param>
    /// <returns>The shading.</returns>
    private static PdfShading ToShading(VectorGradient gradient)
    {
        var stops = gradient.Stops
            .Select(stop => new PdfGradientStop(stop.Offset, ToPdfColor(stop.Color), stop.Opacity))
            .ToArray();
        return gradient.Kind == VectorGradientKind.Axial
            ? PdfShading.Axial(new PdfPoint(gradient.X1, gradient.Y1), new PdfPoint(gradient.X2, gradient.Y2), stops)
            : PdfShading.Radial(new PdfPoint(gradient.X1, gradient.Y1), gradient.R1, new PdfPoint(gradient.X2, gradient.Y2), gradient.R2, stops);
    }

    /// <summary>
    ///     Draws an embedded image: the transform of the image, a turn that makes its top edge the top of the unit square of
    ///     the page content, and the image, all inside one saved graphics state.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="image">The image and its place.</param>
    private static void DrawImage(PdfContentBuilder content, VectorImage image)
    {
        content.SaveState();
        if (image.Opacity < 1)
        {
            content.SetGraphicsState(new PdfExtGState { FillAlpha = image.Opacity });
        }

        // The transform maps the unit square with y growing downward into the drawing; an image of the page content fills the
        // unit square with y growing upward, so it is turned over first
        content.Transform(new PdfMatrix(image.A, image.B, image.C, image.D, image.E, image.F));
        content.Transform(new PdfMatrix(1, 0, 0, -1, 0, 1));
        content.DrawImage(image.Image);
        content.RestoreState();
    }

    /// <summary>
    ///     What the stroke settings and colors of the page are at this point of the drawing, so that a setting that has not
    ///     changed is not written again. A value that is not known yet is <see langword="null"/>. Copying the value
    ///     remembers the state, which is how a saved graphics state is mirrored.
    /// </summary>
    private struct PenState
    {
        /// <summary>
        ///     Gets or sets the fill color that was set last.
        /// </summary>
        public Rgb? Fill { get; set; }

        /// <summary>
        ///     Gets or sets the stroke color that was set last.
        /// </summary>
        public Rgb? Stroke { get; set; }

        /// <summary>
        ///     Gets or sets the line width that was set last.
        /// </summary>
        public double? Width { get; set; }

        /// <summary>
        ///     Gets or sets the line cap that was set last.
        /// </summary>
        public VectorCap? Cap { get; set; }

        /// <summary>
        ///     Gets or sets the line join that was set last.
        /// </summary>
        public VectorJoin? Join { get; set; }

        /// <summary>
        ///     Gets or sets the miter limit that was set last.
        /// </summary>
        public double? MiterLimit { get; set; }

        /// <summary>
        ///     Gets or sets the dash pattern that was set last, or <see langword="null"/> when none is known.
        /// </summary>
        public (double[] Pattern, double Phase)? Dash { get; set; }
    }

    /// <summary>
    ///     Draws a path: its segments, then the fill and/or the stroke.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="path">The path.</param>
    /// <param name="state">The settings written so far.</param>
    private static void DrawPath(PdfContentBuilder content, VectorPath path, ref PenState state)
    {
        // A path without a line or curve draws nothing, and PDF has no operator that paints a lone move
        if (!path.Verbs.Any(verb => verb is PathVerb.LineTo or PathVerb.CurveTo))
        {
            return;
        }

        // A path under a transform of its own (a stroke that an uneven scale distorts) is drawn inside a saved state
        if (path.Transform is { } transform)
        {
            DrawTransformedPath(content, path, transform, ref state);
            return;
        }

        // A gradient fill is painted first, through the shape of the path as a clip; whatever else the path has (its stroke)
        // is then drawn like any other path
        if (path.FillGradient is { } gradient)
        {
            DrawGradientFill(content, path, gradient);
            if (path.Stroke is null)
            {
                return;
            }

            path = path with { FillGradient = null };
        }

        var fillAlpha = path.Fill is null ? 1 : path.FillAlpha;
        var strokeAlpha = path.Stroke is null ? 1 : path.StrokeAlpha;
        var translucent = fillAlpha < 1 || strokeAlpha < 1;

        // What is set inside a saved state is gone after the restore, so the settings that were known before are put back
        var before = state;
        if (translucent)
        {
            content.SaveState();
            content.SetGraphicsState(new PdfExtGState
            {
                FillAlpha = fillAlpha < 1 ? fillAlpha : null,
                StrokeAlpha = strokeAlpha < 1 ? strokeAlpha : null
            });
        }

        if (path.Fill is { } fill && state.Fill != fill)
        {
            content.SetFillColor(ToPdfColor(fill));
            state.Fill = fill;
        }

        if (path.Stroke is { } stroke)
        {
            SetStroke(content, path, stroke, ref state);
        }

        AppendSegments(content, path);
        var rule = path.EvenOdd ? PdfFillRule.EvenOdd : PdfFillRule.NonZeroWinding;
        if (path.Fill is not null && path.Stroke is not null)
        {
            content.FillAndStroke(rule);
        }
        else if (path.Fill is not null)
        {
            content.Fill(rule);
        }
        else
        {
            content.Stroke();
        }

        if (translucent)
        {
            content.RestoreState();
            state = before;
        }
    }

    /// <summary>
    ///     Draws a path under a transform of its own: the stroke width and the dashes are in the coordinates of the path, so the
    ///     transform distorts them as it distorts the path, which is how an uneven scale draws a stroke in SVG.
    /// </summary>
    /// <remarks>
    ///     Everything is inside one saved graphics state, so the transform and the settings of the stroke end with it, and the
    ///     settings that were known before are put back (as after a translucent path).
    /// </remarks>
    /// <param name="content">The content builder.</param>
    /// <param name="path">The path, in its own coordinates.</param>
    /// <param name="transform">The transform from the coordinates of the path into the drawing.</param>
    /// <param name="state">The settings written so far.</param>
    private static void DrawTransformedPath(PdfContentBuilder content, VectorPath path, VectorTransform transform, ref PenState state)
    {
        var fillAlpha = path.Fill is null ? 1 : path.FillAlpha;
        var strokeAlpha = path.Stroke is null ? 1 : path.StrokeAlpha;
        var before = state;
        content.SaveState();
        if (fillAlpha < 1 || strokeAlpha < 1)
        {
            content.SetGraphicsState(new PdfExtGState
            {
                FillAlpha = fillAlpha < 1 ? fillAlpha : null,
                StrokeAlpha = strokeAlpha < 1 ? strokeAlpha : null
            });
        }

        content.Transform(new PdfMatrix(transform.A, transform.B, transform.C, transform.D, transform.E, transform.F));
        if (path.Fill is { } fill && state.Fill != fill)
        {
            content.SetFillColor(ToPdfColor(fill));
            state.Fill = fill;
        }

        if (path.Stroke is { } stroke)
        {
            SetStroke(content, path, stroke, ref state);
        }

        AppendSegments(content, path);
        var rule = path.EvenOdd ? PdfFillRule.EvenOdd : PdfFillRule.NonZeroWinding;
        if (path.Fill is not null && path.Stroke is not null)
        {
            content.FillAndStroke(rule);
        }
        else if (path.Fill is not null)
        {
            content.Fill(rule);
        }
        else
        {
            content.Stroke();
        }

        content.RestoreState();
        state = before;
    }

    /// <summary>
    ///     Writes the stroke color and line settings of a path where they differ from what is set.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="path">The path.</param>
    /// <param name="stroke">The stroke color.</param>
    /// <param name="state">The settings written so far.</param>
    private static void SetStroke(PdfContentBuilder content, VectorPath path, Rgb stroke, ref PenState state)
    {
        if (state.Stroke != stroke)
        {
            content.SetStrokeColor(ToPdfColor(stroke));
            state.Stroke = stroke;
        }

        if (!Same(state.Width, path.StrokeWidth))
        {
            content.SetLineWidth(path.StrokeWidth);
            state.Width = path.StrokeWidth;
        }

        if (state.Cap != path.Cap)
        {
            content.SetLineCap(path.Cap switch
            {
                VectorCap.Round => PdfLineCap.Round,
                VectorCap.Square => PdfLineCap.ProjectingSquare,
                _ => PdfLineCap.Butt
            });
            state.Cap = path.Cap;
        }

        if (state.Join != path.Join)
        {
            content.SetLineJoin(path.Join switch
            {
                VectorJoin.Round => PdfLineJoin.Round,
                VectorJoin.Bevel => PdfLineJoin.Bevel,
                _ => PdfLineJoin.Miter
            });
            state.Join = path.Join;
        }

        if (!Same(state.MiterLimit, path.MiterLimit))
        {
            content.SetMiterLimit(path.MiterLimit);
            state.MiterLimit = path.MiterLimit;
        }

        var dash = path.Dash.ToArray();
        var phase = dash.Length == 0 ? 0 : path.DashPhase;
        if (state.Dash is not { } known || !SameBits(known.Phase, phase) || !known.Pattern.AsSpan().SequenceEqual(dash))
        {
            content.SetDashPattern(dash, phase);
            state.Dash = (dash, phase);
        }
    }

    /// <summary>
    ///     Determines whether a setting that was written last has this value (a setting that is not known yet matches nothing).
    /// </summary>
    /// <param name="known">The value written last, or <see langword="null"/> when it is not known.</param>
    /// <param name="value">The value wanted.</param>
    /// <returns><see langword="true"/> when the setting already has the value.</returns>
    private static bool Same(double? known, double value) => known is { } current && SameBits(current, value);

    /// <summary>
    ///     Compares two numbers by their exact value (the settings are written exactly as the drawing has them, so equal means identical).
    /// </summary>
    /// <param name="a">The first number.</param>
    /// <param name="b">The second number.</param>
    /// <returns><see langword="true"/> when both have the same bits.</returns>
    private static bool SameBits(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);

    /// <summary>
    ///     Writes the segments of a path.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="path">The path.</param>
    private static void AppendSegments(PdfContentBuilder content, VectorPath path) =>
        AppendSegments(content, path.Verbs, path.Coordinates);

    /// <summary>
    ///     Writes the segments of a path given as segments and coordinates.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="verbs">The segments.</param>
    /// <param name="c">The coordinates of the segments.</param>
    private static void AppendSegments(PdfContentBuilder content, IReadOnlyList<PathVerb> verbs, IReadOnlyList<double> c)
    {
        var index = 0;
        foreach (var verb in verbs)
        {
            switch (verb)
            {
                case PathVerb.MoveTo:
                    content.MoveTo(c[index], c[index + 1]);
                    index += 2;
                    break;
                case PathVerb.LineTo:
                    content.LineTo(c[index], c[index + 1]);
                    index += 2;
                    break;
                case PathVerb.CurveTo:
                    content.CurveTo(c[index], c[index + 1], c[index + 2], c[index + 3], c[index + 4], c[index + 5]);
                    index += 6;
                    break;
                default:
                    content.ClosePath();
                    break;
            }
        }
    }

    /// <summary>
    ///     Draws a run of text with the embedded font of its face.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="text">The run.</param>
    /// <param name="state">The settings written so far.</param>
    private static void DrawText(PdfContentBuilder content, VectorText text, ref PenState state)
    {
        var translucent = text.Alpha < 1;
        var before = state;
        if (translucent)
        {
            content.SaveState();
            content.SetGraphicsState(new PdfExtGState { FillAlpha = text.Alpha });
        }

        // The text matrix maps the glyphs (y up) through the drawing (y down) into the flipped coordinates of the box: the
        // flip of the glyph y is part of the matrix, so the third and fourth elements change sign
        if (state.Fill != text.Color)
        {
            content.SetFillColor(ToPdfColor(text.Color));
            state.Fill = text.Color;
        }

        // A text with a character that another face draws is several stretches of one face each, set one after the other
        var stretches = text.Face.Runs(text.Text);
        if (stretches.Count == 0)
        {
            stretches = [new FaceRun(text.Face, text.Text)];
        }

        content.BeginText()
            .SetFont(stretches[0].Face.Font, text.Size)
            .SetTextMatrix(new PdfMatrix(text.A, text.B, -text.C, -text.D, text.E, text.F));

        // The spacing is graphics state that outlives the text object, so it is set for this run only and put back after it; a
        // run without spacing writes nothing, which keeps the output of text without spacing as it was. It is in the units of
        // the text, which the text matrix scales, so it needs no conversion
        if (text.CharSpacing != 0)
        {
            content.SetCharacterSpacing(text.CharSpacing);
        }

        for (var i = 0; i < stretches.Count; i++)
        {
            if (i > 0)
            {
                content.SetFont(stretches[i].Face.Font, text.Size);
            }

            ShowStretch(content, stretches[i].Text, text);
        }

        if (text.CharSpacing != 0)
        {
            content.SetCharacterSpacing(0);
        }

        content.EndText();

        if (translucent)
        {
            content.RestoreState();
            state = before;
        }
    }

    /// <summary>
    ///     Shows the text of one stretch of one face, with the extra space after each space character that the word spacing of
    ///     the run asks for.
    /// </summary>
    /// <remarks>
    ///     The word spacing operator of PDF (<c>Tw</c>) applies only to the single-byte code 32, so it does nothing in an
    ///     embedded font, whose codes have two bytes. The extra space is a position adjustment after each space instead
    ///     (in thousandths of the font size, subtracted from the position, so extra width is negative); the space stays in the
    ///     text, so readers that look at the text and not at the positions still see the word gap.
    /// </remarks>
    /// <param name="content">The content builder, inside a text object with the font of the stretch set.</param>
    /// <param name="stretch">The text of the stretch.</param>
    /// <param name="text">The run the stretch belongs to.</param>
    private static void ShowStretch(PdfContentBuilder content, string stretch, VectorText text)
    {
        if (text.WordSpacing == 0 || stretch.IndexOfAny(WordSeparators) < 0)
        {
            content.ShowText(stretch, false);
            return;
        }

        var adjustment = -text.WordSpacing / text.Size * 1000.0;
        var items = new List<PdfTextItem>();
        var start = 0;
        for (var i = 0; i < stretch.Length; i++)
        {
            if (stretch[i] is ' ' or '\u00A0')
            {
                items.Add(PdfTextItem.FromString(stretch.Substring(start, i + 1 - start)));
                items.Add(PdfTextItem.FromDouble(adjustment));
                start = i + 1;
            }
        }

        if (start < stretch.Length)
        {
            items.Add(PdfTextItem.FromString(stretch[start..]));
        }

        content.ShowText(items.ToArray());
    }

    /// <summary>
    ///     The characters that word spacing is added after (the word separators of CSS that a font draws as a space).
    /// </summary>
    private static readonly char[] WordSeparators = [' ', '\u00A0'];

    /// <summary>
    ///     Converts a color to a PDF color.
    /// </summary>
    /// <param name="color">The color with components 0 through 255.</param>
    /// <returns>The device RGB color with components 0 through 1.</returns>
    private static PdfColor ToPdfColor(Rgb color) =>
        PdfColor.FromRgb(color.Red / 255.0, color.Green / 255.0, color.Blue / 255.0);
}
