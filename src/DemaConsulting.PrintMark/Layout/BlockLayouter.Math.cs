using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The TeX math of the block layouter: an inline equation is a word of the line breaker that stands on the baseline of its
///     line, and a display equation is a row of its own, centered, with an equation number on the right when it has a label.
/// </summary>
/// <remarks>
///     <para>
///         <b>Inline math</b> (<see cref="InlineMath"/>) is drawn by the <see cref="MathRenderer"/> at the size of the text
///         around it and sits on the baseline: the part of the equation above its baseline is as high as the equation says,
///         and the part below it hangs under the baseline, so the row of a line with a tall equation (a fraction, a sum with
///         limits) grows upward for the height above the text and downward for the depth below it, and no row is drawn over
///         another. A line without math is unchanged. In the structure the equation is a <c>Formula</c> element inside the
///         paragraph, with the TeX text as its alternative text.
///     </para>
///     <para>
///         <b>Display math</b> (<see cref="MathBlock"/>) is one row that is never split: the equation centered in the frame,
///         and the number <c>(n)</c> against the right edge on the baseline of the equation, in the style of the body text.
///         Only an equation with a label (<c>{#eq:energy}</c>) is numbered; the counter counts the labeled equations of the
///         document, the label is registered with the registry of the cross-references (<see cref="LabelKind.Equation"/>)
///         where the number is printed, and a reference to it (<c>@eq:energy</c>) resolves like any other, forward references
///         included. A paragraph, and with it the structure element, holds the formula and the number.
///     </para>
///     <para>
///         <b>When math is not drawn.</b> An equation with a problem (see <see cref="MathRenderer"/>), and math anywhere but in
///         the text of a paragraph (a heading, a table cell, a caption, a term, a link), is written as its TeX source with
///         the dollar signs, so nothing is lost, and reported as <see cref="DiagnosticCodes.MathProblem"/>.
///     </para>
/// </remarks>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The longest part of the source of an equation that a message quotes.
    /// </summary>
    private const int MaxQuotedMath = 60;

    /// <summary>
    ///     The gap in points kept between a display equation and its number.
    /// </summary>
    private const double EquationNumberGap = 12;

    /// <summary>
    ///     The renderer of the equations, made when the first one is met.
    /// </summary>
    private MathRenderer? _equations;

    /// <summary>
    ///     The number of numbered display equations so far; the number of the next one is this plus one.
    /// </summary>
    private int _equationNumber;

    /// <summary>
    ///     The number of equation destinations (<c>pm:equation-n</c>) named so far.
    /// </summary>
    private int _equationDestinations;

    /// <summary>
    ///     Gets the renderer of the equations of this layout.
    /// </summary>
    private MathRenderer Equations => _equations ??= new MathRenderer(_fonts);

    /// <summary>
    ///     Adds an inline equation to the items of a paragraph, or its TeX source when it cannot be drawn.
    /// </summary>
    /// <param name="math">The equation.</param>
    /// <param name="style">The style of the text around the equation, which gives its size and color.</param>
    /// <param name="parent">The structure element of the paragraph, which holds the formula element.</param>
    /// <param name="block">The block the equation belongs to, for diagnostics.</param>
    /// <param name="items">The list that receives the item.</param>
    private void FlattenMath(InlineMath math, RunStyle style, StructureNode parent, Block block, List<IInlineItem> items)
    {
        // Only the text of a paragraph draws math: a heading, a cell, a caption, and a term are measured and listed as text,
        // and a link cannot hold a picture that is not its own
        if (_inline is not { } context || block is not Paragraph || style.Link is not null)
        {
            ReportMath(block.SourceName, math.Line > 0 ? math.Line : block.Line, math.Source, "math is drawn in the text of a paragraph, not in a heading, a table cell, a caption, a term, or a link");
            AddText(math.Source, style, block, items);
            return;
        }

        var rendered = Equations.Render(math.Tex, math.Display, style.Size, style.Color);
        if (!rendered.IsDrawn)
        {
            ReportMath(block.SourceName, math.Line > 0 ? math.Line : block.Line, math.Source, string.Join("; ", rendered.Problems));
            AddText(math.Source, style, block, items);
            return;
        }

        // An equation wider than the line is made to fit it, as a figure is
        var scale = Math.Min(1, context.Frame.Width / rendered.Width);
        var formula = new StructureNode(StructureKind.Formula, parent, alt: math.Tex);
        items.Add(new InlineImageItem(rendered.Width * scale, new InlinePicture(rendered.Ascent * scale, null, rendered.Drawing, formula, rendered.Descent * scale), style));
    }

    /// <summary>
    ///     Lays out a display equation: one row with the equation centered and, when it has a label, its number on the right.
    /// </summary>
    /// <param name="math">The equation.</param>
    /// <param name="frame">Where the equation is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutMathBlock(MathBlock math, Frame frame, StructureNode? parent)
    {
        var style = _theme.Body;
        if (frame.ListDepth > 0 && _theme.List.LineHeight is { } listLineHeight)
        {
            style = style with { Text = style.Text with { LineHeight = listLineHeight } };
        }

        var node = new StructureNode(StructureKind.Paragraph, parent);
        var run = CreateRunStyle(style.Text, frame.TextColor);
        var before = frame.Tight ? 0 : style.SpaceBefore;
        var after = frame.Tight ? 0 : style.SpaceAfter;

        // Only an equation with a label has a number; the label is registered where the number is printed
        string? numberText = null;
        string? destination = null;
        if (LabelName(math.Label, LabelKind.Equation) is { } name)
        {
            var number = (++_equationNumber).ToString(CultureInfo.InvariantCulture);
            numberText = $"({number})";
            destination = "pm:equation-" + (++_equationDestinations).ToString(CultureInfo.InvariantCulture);
            RegisterLabel(new LabelEntry(LabelKind.Equation, name, number, destination, math.Tex, false, 0, math.SourceName, math.Line));
        }

        var numberWidth = numberText is null ? 0 : run.Measure(numberText);
        var room = frame.Width - (numberText is null ? 0 : numberWidth + EquationNumberGap);
        var rendered = Equations.Render(math.Tex, true, style.Text.Size, run.Color);
        if (!rendered.IsDrawn || room < 1)
        {
            // The source stays visible, centered like the equation would be, with its number after it
            ReportMath(math.SourceName, math.Line, math.Source, rendered.IsDrawn ? "there is no room for it beside its number" : string.Join("; ", rendered.Problems));
            var items = new List<IInlineItem>();
            AddText(numberText is null ? math.Source : $"{math.Source}  {numberText}", run, math.SourceName, math.Line, items);
            AppendText(node, items, style with { Alignment = TextAlignment.Center }, frame, before, after, false, anchor: destination);
            return;
        }

        // The equation is centered in the frame, moved left only as far as the number needs, and made to fit the room
        var scale = Math.Min(1, room / rendered.Width);
        var width = rendered.Width * scale;
        var ascent = rendered.Ascent * scale;
        var descent = rendered.Descent * scale;
        var x = frame.X + Math.Max((frame.Width - width) / 2, 0);
        x = Math.Max(Math.Min(x, frame.X + room - width), frame.X);

        // The number stands on the baseline of the equation; the row is at least as high as a line of text
        var lineHeight = style.Text.LineHeight * style.Text.Size;
        var textBaseline = run.Face.BaselineOffset(style.Text.Size, lineHeight);
        var above = Math.Max(ascent, textBaseline);
        var below = Math.Max(descent, lineHeight - textBaseline);
        var formula = new StructureNode(StructureKind.Formula, node, alt: math.Tex);
        var rowItems = new List<IRowItem>
        {
            new RowImage(x, above - ascent, width, ascent + descent, null, formula, rendered.Drawing, Inline: true)
        };

        if (numberText is not null)
        {
            var line = new TextLine([new LineSegment(numberText, run, numberWidth)], numberWidth, 0);
            rowItems.Add(new RowText(frame.X + frame.Width - numberWidth, above - textBaseline, lineHeight, textBaseline, line, node));
        }

        _rows.Add(new FlowRow(Math.Max(_pending, before), above + below, rowItems, false, 0, 1)
        {
            Anchors = destination is null ? null : [destination]
        });
        _pending = after;
    }

    /// <summary>
    ///     Reports an equation that is written as its source.
    /// </summary>
    /// <param name="source">The name of the source, or <see langword="null"/>.</param>
    /// <param name="line">The line of the equation.</param>
    /// <param name="typed">The math as typed.</param>
    /// <param name="reason">Why it is not drawn.</param>
    private void ReportMath(string? source, int line, string typed, string reason)
    {
        var quoted = typed.Length > MaxQuotedMath ? typed[..MaxQuotedMath] + "..." : typed;
        _diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.MathProblem,
            $"The math '{quoted.ReplaceLineEndings(" ")}' is shown as its TeX source: {reason}.",
            source,
            line > 0 ? line : null));
    }
}
