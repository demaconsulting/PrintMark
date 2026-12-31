using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The TeX math of the block layouter: an inline equation is a word of the line breaker that stands on the baseline of its
///     line, and a display equation is a row of its own, centered, with an equation number on the right when it has a label.
/// </summary>
/// <remarks>
///     <para>
///         <b>Inline math</b> (<see cref="InlineMath"/>) is drawn by the <see cref="MathRenderer"/> wherever inline content is
///         laid out as lines of text: a paragraph (also in a list item, a block quote, an admonition, a footnote, and a
///         definition), a heading, a table cell, a caption of a figure or a table, a definition term, link text, emphasis, and
///         the entries of the table of contents and the lists of figures and tables. It is drawn at the size and in the color of
///         the text around it (the size of a heading is the size of the heading) and sits on the baseline: the part of the
///         equation above its baseline is as high as the equation says, and the part below it hangs under the baseline, so the
///         row of a line with a tall equation (a fraction, a sum with limits) grows upward for the height above the text and
///         downward for the depth below it, and no row is drawn over another. A line without math is unchanged. In the structure
///         the equation is a <c>Formula</c> element inside the element of its text (the paragraph, the heading, the cell, the
///         caption, the term, the link), with the TeX text as its alternative text. An equation that is wider than the room it is
///         broken in (the line, the cell, the title of an entry) is scaled to fit it, as a picture is.
///     </para>
///     <para>
///         <b>Display math written inline.</b> A display equation (<c>$$x$$</c>) that cannot be a block of its own (it is in a
///         heading, a table cell, a caption, a term, or link text) is set as inline math, in inline style, on the baseline: the
///         context has no block to center it in. An equation that is alone in its paragraph (also in a list item or a block
///         quote) is a <see cref="MathBlock"/> instead.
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
///         <b>When math is written as source.</b> An equation with a problem (see <see cref="MathRenderer"/>) is written as its
///         TeX source with the dollar signs, so nothing is lost, and reported as <see cref="DiagnosticCodes.MathProblem"/>, in
///         every context. A place that cannot hold a picture is not a problem: the outline, the document title, the page
///         furniture, the alternative text of an element, an anchor, and the title of a cross-reference read the plain text of the
///         math (its source as typed) and report nothing.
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
    private MathRenderer Equations => _equations ??= new MathRenderer(_fonts, _cancellationToken);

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
        // Inline style at the size and in the color of the text around the equation, also for display math written inline
        var rendered = Equations.Render(math.Tex, false, style.Size, style.Color);
        if (!rendered.IsDrawn)
        {
            ReportMath(block.SourceName, math.Line > 0 ? math.Line : block.Line, math.Source, string.Join("; ", rendered.Problems));
            AddText(math.Source, style, block, items);
            return;
        }

        // The equation of link text is inside the link element, so that the link and its text stay one element; a wider
        // equation than the room is scaled where the lines are broken
        var formula = new StructureNode(StructureKind.Formula, style.Link ?? parent, alt: math.Tex);
        items.Add(new InlineImageItem(rendered.Width, new InlinePicture(rendered.Ascent, null, rendered.Drawing, formula, rendered.Descent), style));
    }

    /// <summary>
    ///     Adds the content of a title to the items of an entry of a table of contents or a list: the text as plain text and
    ///     the math drawn, so that the entry shows what the heading or caption shows.
    /// </summary>
    /// <remarks>
    ///     The formatting of the title (emphasis, links, spans) does not carry to the entry, which has the style of its level; a
    ///     cross-reference is the text that it prints. The problems of the math were reported where the heading or caption was
    ///     laid out, so they are not reported again.
    /// </remarks>
    /// <param name="content">The inline content of the heading or caption.</param>
    /// <param name="style">The style of the entry, with the link of the entry.</param>
    /// <param name="parent">The structure element of the entry.</param>
    /// <param name="block">The heading, table, or figure the title is from.</param>
    /// <param name="items">The list that receives the items.</param>
    private void FlattenTitle(IReadOnlyList<IInline> content, RunStyle style, StructureNode parent, Block block, List<IInlineItem> items)
    {
        foreach (var inline in content)
        {
            switch (inline)
            {
                case InlineMath math:
                    var before = _diagnostics.Count;
                    FlattenMath(math, style, parent, block, items);
                    _diagnostics.RemoveRange(before, _diagnostics.Count - before);
                    break;
                case Emphasis emphasis:
                    FlattenTitle(emphasis.Content, style, parent, block, items);
                    break;
                case Strong strong:
                    FlattenTitle(strong.Content, style, parent, block, items);
                    break;
                case Strikethrough strike:
                    FlattenTitle(strike.Content, style, parent, block, items);
                    break;
                case Superscript superscript:
                    FlattenTitle(superscript.Content, style, parent, block, items);
                    break;
                case Subscript subscript:
                    FlattenTitle(subscript.Content, style, parent, block, items);
                    break;
                case Span span:
                    FlattenTitle(span.Content, style, parent, block, items);
                    break;
                case Link link:
                    FlattenTitle(link.Content, style, parent, block, items);
                    break;
                default:
                    AddText(PlainOf([inline]), style, block, items);
                    break;
            }
        }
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
