using System.Globalization;
using System.Text;
using System.Xml;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The text of <see cref="SvgTranslator"/>: <c>text</c> and <c>tspan</c> become runs of real text in the bundled faces.
/// </summary>
/// <remarks>
///     The text of a picture stays text (selectable, searchable, extractable) and is drawn with the fonts that the document
///     embeds anyway. A run is positioned by its start point and its anchor, with the widths that the face measures (the same
///     metrics as CanvasNet measures with, since both resolve the family through the Fonts packages), and is never kerned, so a run is as wide as
///     the pixels it replaces; the letter and word spacing that the SVG gives is part of its width and is carried by the run. A character that the face lacks is drawn with the face of the fallback chain that has it, so a
///     symbol in a diagram is text like the rest. A character that no bundled face can show, text that is positioned
///     character by character, text on a path, outlined text, spacing, and decorations make the whole picture fall back to
///     pixels.
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     A piece of text with one style, waiting to be placed.
    /// </summary>
    /// <param name="Text">The text with its white space handled.</param>
    /// <param name="Style">The style of the run.</param>
    /// <param name="Dx">The shift along the baseline before the run.</param>
    /// <param name="Dy">The shift of the baseline before the run (and for all that follow).</param>
    private sealed record TextRun(string Text, Style Style, double Dx, double Dy);

    /// <summary>
    ///     The state while the text of one <c>text</c> element is read: the runs of the current chunk (the stretch of text that an
    ///     anchor applies to as a whole) and the position the next chunk starts at.
    /// </summary>
    private sealed class TextState
    {
        /// <summary>
        ///     Gets the runs of the current chunk.
        /// </summary>
        public List<TextRun> Runs { get; } = [];

        /// <summary>
        ///     Gets or sets the x position where the current chunk starts (before the anchor moves it).
        /// </summary>
        public double X { get; set; }

        /// <summary>
        ///     Gets or sets the y position of the baseline.
        /// </summary>
        public double Y { get; set; }

        /// <summary>
        ///     Gets or sets the shift along the baseline that the next run starts with.
        /// </summary>
        public double PendingDx { get; set; }

        /// <summary>
        ///     Gets or sets the shift of the baseline that the next run starts with.
        /// </summary>
        public double PendingDy { get; set; }

        /// <summary>
        ///     Gets the boxes of the runs placed so far (left, top, right, bottom in the user units of the <c>text</c> element: the
        ///     advance of the run by the ascent and descent of its face), or <see langword="null"/> when no filter needs them.
        /// </summary>
        public List<(double Left, double Top, double Right, double Bottom)>? Cells { get; init; }
    }

    /// <summary>
    ///     Draws a <c>text</c> element: places its chunks and leaves the reader after its end tag.
    /// </summary>
    /// <param name="r">The reader, on the <c>text</c> start element.</param>
    /// <param name="props">The properties of the element.</param>
    /// <param name="style">The style of the element.</param>
    /// <param name="matrix">The transform of the element.</param>
    /// <param name="opacity">The opacity of the element.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    /// <param name="filter">The flat background that the element's filter draws behind the text, or <see langword="null"/> for none.</param>
    private void ReadText(XmlReader r, Dictionary<string, string> props, Style style, Matrix matrix, double opacity, int depth, FloodFilter? filter)
    {
        var state = new TextState
        {
            X = SingleValue(props, "x") ?? 0,
            Y = SingleValue(props, "y") ?? 0,
            PendingDx = SingleValue(props, "dx") ?? 0,
            PendingDy = SingleValue(props, "dy") ?? 0,
            Cells = filter is null ? null : []
        };

        var first = _ops.Count;
        ReadTextContent(r, style, state, matrix, opacity, depth);
        Flush(state, matrix, opacity);
        if (filter is not null && style.Visible)
        {
            EmitFilterBox(filter, state.Cells!, matrix, first);
        }
    }

    /// <summary>
    ///     Reads the text nodes and <c>tspan</c> children of a <c>text</c> or <c>tspan</c> element and leaves the reader after its
    ///     end tag.
    /// </summary>
    /// <param name="r">The reader, on a start element.</param>
    /// <param name="style">The style of the element.</param>
    /// <param name="state">The state of the text.</param>
    /// <param name="matrix">The transform of the <c>text</c> element.</param>
    /// <param name="opacity">The opacity of the <c>text</c> element.</param>
    /// <param name="depth">The nesting depth of the element.</param>
    private void ReadTextContent(XmlReader r, Style style, TextState state, Matrix matrix, double opacity, int depth)
    {
        if (r.IsEmptyElement)
        {
            r.Read();
            return;
        }

        r.Read();
        while (!r.EOF && r.NodeType != XmlNodeType.EndElement)
        {
            switch (r.NodeType)
            {
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    AddText(state, r.Value, style);
                    r.Read();
                    break;
                case XmlNodeType.Element:
                    ReadTextChild(r, style, state, matrix, opacity, depth + 1);
                    break;
                default:
                    r.Read();
                    break;
            }
        }

        r.Read();
    }

    /// <summary>
    ///     Reads one child element of a <c>text</c> element: a <c>tspan</c>, or something that draws nothing.
    /// </summary>
    /// <param name="r">The reader, on the child start element.</param>
    /// <param name="style">The style of the parent.</param>
    /// <param name="state">The state of the text.</param>
    /// <param name="matrix">The transform of the <c>text</c> element.</param>
    /// <param name="opacity">The opacity of the <c>text</c> element.</param>
    /// <param name="depth">The nesting depth of the child.</param>
    private void ReadTextChild(XmlReader r, Style style, TextState state, Matrix matrix, double opacity, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new SvgUnsupportedException("the SVG is nested too deeply");
        }

        if (r.NamespaceURI != SvgNamespace || r.LocalName is "title" or "desc" or "metadata")
        {
            r.Skip();
            return;
        }

        if (r.LocalName != "tspan")
        {
            throw new SvgUnsupportedException($"the text uses the element '{r.LocalName}'");
        }

        var props = ReadProperties(r);
        if (props.TryGetValue("display", out var display) && display.Trim() == "none")
        {
            r.Skip();
            return;
        }

        RejectUnsupported(props);
        var childStyle = Inherit(style, props);

        // A tspan with an absolute position starts a new chunk; one without continues where the text stopped
        var x = SingleValue(props, "x");
        var y = SingleValue(props, "y");
        if (x is not null || y is not null)
        {
            Flush(state, matrix, opacity);
            state.X = x ?? state.X;
            state.Y = y ?? state.Y;
        }

        state.PendingDx += SingleValue(props, "dx") ?? 0;
        state.PendingDy += SingleValue(props, "dy") ?? 0;
        ReadTextContent(r, childStyle, state, matrix, opacity, depth);
    }

    /// <summary>
    ///     Reads a coordinate attribute that must be one number (a list positions single characters, which is not supported).
    /// </summary>
    /// <param name="props">The properties of the element.</param>
    /// <param name="name">The name of the attribute.</param>
    /// <returns>The value, or <see langword="null"/> when the attribute is absent or empty.</returns>
    private static double? SingleValue(Dictionary<string, string> props, string name)
    {
        if (!props.TryGetValue(name, out var text) || text.Trim().Length == 0)
        {
            return null;
        }

        var parts = text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1
            ? ParseLength(parts[0], $"attribute '{name}'")
            : throw new SvgUnsupportedException($"the text positions single characters with a list in '{name}'");
    }

    /// <summary>
    ///     Adds a piece of text to the current chunk with its white space handled (tabs and line ends are spaces; unless the text
    ///     preserves white space, runs of spaces collapse and a chunk does not start with a space).
    /// </summary>
    /// <param name="state">The state of the text.</param>
    /// <param name="raw">The characters as read.</param>
    /// <param name="style">The style of the piece.</param>
    private static void AddText(TextState state, string raw, Style style)
    {
        string text;
        if (style.Preserve)
        {
            text = raw.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
        else
        {
            var builder = new StringBuilder(raw.Length);
            var afterSpace = state.Runs.Count == 0 || state.Runs[^1].Text.EndsWith(' ');
            foreach (var character in raw)
            {
                if (character is ' ' or '\t' or '\r' or '\n')
                {
                    if (!afterSpace)
                    {
                        builder.Append(' ');
                    }

                    afterSpace = true;
                }
                else
                {
                    builder.Append(character);
                    afterSpace = false;
                }
            }

            text = builder.ToString();
        }

        if (text.Length > 0)
        {
            state.Runs.Add(new TextRun(text, style, state.PendingDx, state.PendingDy));
            state.PendingDx = 0;
            state.PendingDy = 0;
        }
    }

    /// <summary>
    ///     Places the runs of the current chunk (moving them by the anchor of the chunk as a whole) and starts a new chunk where
    ///     this one ended.
    /// </summary>
    /// <param name="state">The state of the text.</param>
    /// <param name="matrix">The transform of the <c>text</c> element.</param>
    /// <param name="opacity">The opacity of the <c>text</c> element.</param>
    private void Flush(TextState state, Matrix matrix, double opacity)
    {
        if (state.Runs.Count == 0)
        {
            return;
        }

        // The white space at the end of the text is not drawn unless it is preserved
        var runs = new List<TextRun>(state.Runs);
        if (!runs[^1].Style.Preserve)
        {
            var last = runs[^1];
            runs[^1] = last with { Text = last.Text.TrimEnd(' ') };
        }

        state.Runs.Clear();

        // The anchor is the one of the first run; the width of the chunk includes the shifts along the baseline
        var widths = runs.Select(run => MeasureRun(run)).ToList();
        var total = widths.Sum() + runs.Sum(run => run.Dx);
        var offset = runs[0].Style.Anchor switch { "middle" => -total / 2, "end" => -total, _ => 0.0 };
        var x = state.X + offset;
        var y = state.Y;
        for (var i = 0; i < runs.Count; i++)
        {
            x += runs[i].Dx;
            y += runs[i].Dy;
            EmitText(runs[i], x, y, matrix, opacity);
            if (state.Cells is not null && runs[i].Text.Length > 0)
            {
                var face = ResolveFace(runs[i].Style);
                var baseline = y + BaselineShift(face, runs[i].Style);
                var size = runs[i].Style.FontSize;
                state.Cells.Add((x, baseline - face.Ascent(size), x + widths[i], baseline + face.Descent(size)));
            }

            x += widths[i];
        }

        // The next chunk without a position continues after this one
        state.X = x - offset;
        state.Y = y;
    }

    /// <summary>
    ///     Measures a run with its face, without kerning.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns>The advance width in user units.</returns>
    private double MeasureRun(TextRun run)
    {
        var face = ResolveFace(run.Style);
        CheckShowable(face, run.Text);
        if (run.Text.Length == 0)
        {
            return 0;
        }

        // The spacing is added after every character (the last one included, as browsers do, so that an anchor in the middle
        // or at the end includes it): letter spacing after every code point (every glyph), word spacing after every space
        var width = face.MeasureUnkerned(run.Text, run.Style.FontSize);
        if (run.Style.LetterSpacing != 0)
        {
            CheckSpacedText(run.Text);
            width += run.Style.LetterSpacing * CountCharacters(run.Text);
        }

        if (run.Style.WordSpacing != 0)
        {
            width += run.Style.WordSpacing * run.Text.Count(character => character is ' ' or '\u00A0');
        }

        return width;
    }

    /// <summary>
    ///     Counts the characters of a text that letter spacing is added after: the code points, each of which is one glyph.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number of code points.</returns>
    private static int CountCharacters(string text) => text.EnumerateRunes().Count();

    /// <summary>
    ///     Checks that a text that is spaced has no character that joins with the one before it. Browsers do not put the space
    ///     inside a cluster (a letter with its accent, an emoji with its modifier), and a drawing that spaces glyph by glyph
    ///     would, so the picture is drawn as pixels, exactly, instead.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <exception cref="SvgUnsupportedException">Thrown when the text has a combining mark, a joiner, or a variation selector.</exception>
    private static void CheckSpacedText(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
                || rune.Value is 0x200C or 0x200D)
            {
                throw new SvgUnsupportedException($"the SVG spaces text that has the combining character U+{rune.Value:X4}, which cannot be drawn as vectors exactly");
            }
        }
    }

    /// <summary>
    ///     Adds the drawing operation for a run of text at a position.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="x">The x position of the start of the run in the user units of the <c>text</c> element.</param>
    /// <param name="y">The y position given by the element (see the dominant baseline).</param>
    /// <param name="matrix">The transform of the <c>text</c> element.</param>
    /// <param name="opacity">The opacity of the <c>text</c> element.</param>
    private void EmitText(TextRun run, double x, double y, Matrix matrix, double opacity)
    {
        var style = run.Style;
        if (style.Visible && run.Text.Length > 0 && style.FillPaintId is not null && style.FillOpacity * opacity > 0)
        {
            throw new SvgUnsupportedException("the SVG fills text with a gradient, which cannot be drawn as vectors");
        }

        if (!style.Visible || run.Text.Length == 0 || style.Fill is not { } color)
        {
            return;
        }

        var alpha = style.FillColorAlpha * style.FillOpacity * opacity;
        if (alpha <= 0)
        {
            return;
        }

        if (style.Stroke is not null && style.StrokeWidth > 0 && style.StrokeColorAlpha * style.StrokeOpacity > 0)
        {
            throw new SvgUnsupportedException("the SVG has text with an outline");
        }

        var face = ResolveFace(style);
        var baseline = y + BaselineShift(face, style);
        Spend(1);
        _ops.Add(new VectorText(
            run.Text,
            face,
            style.FontSize,
            CheckCoordinate(matrix.A),
            CheckCoordinate(matrix.B),
            CheckCoordinate(matrix.C),
            CheckCoordinate(matrix.D),
            CheckCoordinate((matrix.A * x) + (matrix.C * baseline) + matrix.E),
            CheckCoordinate((matrix.B * x) + (matrix.D * baseline) + matrix.F),
            color,
            alpha,
            CheckCoordinate(style.LetterSpacing),
            CheckCoordinate(style.WordSpacing)));
    }

    /// <summary>
    ///     Computes how far the alphabetic baseline lies below the y position given for the text, from the dominant baseline.
    /// </summary>
    /// <remarks>
    ///     <c>middle</c> centers the lowercase letters (half the x-height above the baseline), <c>central</c> centers the em box
    ///     (the face's ascent and descent), and <c>hanging</c> puts the top of the letters at the position. The values come from
    ///     the metrics of the face.
    /// </remarks>
    /// <param name="face">The face of the text.</param>
    /// <param name="style">The style of the text.</param>
    /// <returns>The shift in user units; 0 for the alphabetic baseline.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a baseline that is not understood.</exception>
    private static double BaselineShift(FontFace face, Style style)
    {
        var size = style.FontSize;
        return style.Baseline switch
        {
            "auto" or "alphabetic" or "baseline" or "use-script" or "no-change" or "reset-size" => 0,
            "middle" => face.Font.Metrics.XHeight * size / 2000.0,
            "central" => (face.Ascent(size) - face.Descent(size)) / 2,
            "hanging" => face.Ascent(size) * 0.8,
            "text-before-edge" or "text-top" => face.Ascent(size),
            "text-after-edge" or "text-bottom" => -face.Descent(size),
            _ => throw new SvgUnsupportedException($"the dominant-baseline '{Shorten(style.Baseline)}' is not understood")
        };
    }

    /// <summary>
    ///     Chooses the face for a style: the face of the first family of the <c>font-family</c> list that the font resolver
    ///     finds (a bundled family, a custom family of the theme, or a common name such as Arial or Segoe UI that maps to a
    ///     bundled family), else the sans-serif face. The <c>font-weight</c> picks the face of the family whose weight is
    ///     nearest to it (Montserrat Light for 300, ExtraBold for 800; the bold face of a family with only a regular and a
    ///     bold face from 501 up, since CSS looks at the heavier faces first above 500; a fractional weight is rounded so that
    ///     it keeps its side of 400 and 500, see <see cref="FontWeight.Quantize"/>). The characters that the face lacks are
    ///     drawn with the faces of the fallback chain, as in the text of the document.
    /// </summary>
    /// <param name="style">The style of the text.</param>
    /// <returns>The face with the weight and slant of the style.</returns>
    private FontFace ResolveFace(Style style) =>
        _fonts.ResolveList(style.FontFamily, FontWeight.Quantize(style.FontWeight), style.Italic);

    /// <summary>
    ///     Checks that a face, with the fallback chain behind it, has a glyph for every character of a text.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for the first character that no face can show; the whole picture then falls back to pixels.</exception>
    private static void CheckShowable(FontFace face, string text)
    {
        if (face.FindMissing(text) is [var codePoint, ..])
        {
            throw new SvgUnsupportedException($"the text has the character U+{codePoint:X4}, which no font has (not the bundled fonts, the fallback fonts of the theme, or the installed fonts that are on)");
        }
    }
}
