using System.Globalization;
using DemaConsulting.PrintMark.Highlighting;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Code and admonition layout of the block layouter: highlighted code on a shaded panel with optional line numbers,
///     highlighted lines, and a caption, and boxes for notes and warnings.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The smallest size in points that a code block with <c>wrap=false</c> is shrunk to before its lines wrap after all.
    /// </summary>
    internal const double SmallestShrunkSize = 6;

    /// <summary>
    ///     Width in points of the bar along the left side of an admonition box.
    /// </summary>
    private const double AdmonitionBar = 3;

    /// <summary>
    ///     Space in points between the edge of an admonition box and its content.
    /// </summary>
    private const double AdmonitionPadding = 8;

    /// <summary>
    ///     Width in points of the thin border around an admonition box.
    /// </summary>
    private const double AdmonitionBorder = 0.5;

    /// <summary>
    ///     The number of numbered captions of code blocks so far.
    /// </summary>
    private int _listingNumber;

    /// <summary>
    ///     Lays out a block of code: one row per line (more when a line wraps), on a shaded panel, colored by the token kinds of
    ///     its language, with the line numbers, highlighted lines, size, wrapping, and caption that its fence asked for.
    /// </summary>
    /// <remarks>
    ///     Line numbers are decoration, not part of the structure, so reading the code aloud or extracting its text does not
    ///     include them. A line that is too long wraps at the panel width; with <c>wrap=false</c> the text is shrunk so that
    ///     the longest line fits (down to <see cref="SmallestShrunkSize"/> points), and wraps after all, with a warning, when
    ///     even that is not enough.
    /// </remarks>
    /// <param name="code">The code block.</param>
    /// <param name="frame">Where the block is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutCode(CodeBlock code, Frame frame, StructureNode? parent)
    {
        var style = _theme.Code;
        var options = code.Options;
        var node = new StructureNode(StructureKind.CodeBlock, parent);
        var face = _fonts.Resolve(style.Text.Family, style.Text.Weight, style.Text.Italic);
        var size = options?.FontSize ?? style.Text.Size;

        // Everything is made showable before it is colored, so that the tokens and the drawn text are the same characters
        var sourceLines = code.Text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n')
            .Select(line => MakeShowable(face, NormalizeCodeText(line), code.SourceName, code.Line))
            .ToList();
        var tokens = CodeHighlighter.Tokenize(code.Language, string.Join('\n', sourceLines));

        var firstNumber = options?.FirstLine ?? 1;
        var lastNumber = firstNumber + sourceLines.Count - 1;
        var numbered = options?.LineNumbers == true;
        var digits = Math.Max(lastNumber, firstNumber).ToString(CultureInfo.InvariantCulture).Length;

        // The panel width minus the padding is what the text may use; the gutter of line numbers takes its share first
        double Gutter(double fontSize) => numbered ? face.Measure(new string('9', digits), fontSize) + (fontSize * 0.9) : 0;
        double TextWidth(double fontSize) => Math.Max(frame.Width - (2 * style.Padding) - Gutter(fontSize), 1);

        var wrap = options?.Wrap != false;
        if (!wrap)
        {
            size = ShrinkToFit(sourceLines, face, size, TextWidth, code, out wrap);
        }

        var runs = new Dictionary<TokenKind, RunStyle>();
        RunStyle RunOf(TokenKind kind)
        {
            if (!runs.TryGetValue(kind, out var run))
            {
                var color = tokens is null ? null : style.EffectiveTokens.Get(kind);
                run = new RunStyle(face, size, frame.TextColor ?? color ?? style.Text.Color, false, false, null, null);
                runs[kind] = run;
            }

            return run;
        }

        var wrapWidth = TextWidth(size);
        var wrapped = new List<(int Source, bool Continued, TextLine Line, double Hanging)>();
        for (var i = 0; i < sourceLines.Count; i++)
        {
            IReadOnlyList<(string, RunStyle)> pieces = tokens is not null && i < tokens.Count
                ? tokens[i].Select(token => (token.Text, RunOf(token.Kind))).ToList()
                : [(sourceLines[i], RunOf(TokenKind.Plain))];
            // A line that wraps continues under its own indentation, a little further in
            var leading = sourceLines[i].Length - sourceLines[i].TrimStart(' ').Length;
            var hanging = Math.Min((leading + 2) * face.Measure(" ", size), wrapWidth / 2);
            var lines = LineBreaker.WrapStyled(pieces, wrapWidth, wrap, hanging);
            for (var j = 0; j < lines.Count; j++)
            {
                wrapped.Add((i, j > 0, lines[j], j > 0 ? hanging : 0));
            }
        }

        if (options?.Caption is { Length: > 0 } captionText)
        {
            AppendListingCaption(captionText, code, frame, parent);
        }
        else
        {
            // A labeled listing without a caption has no number; a reference to it says so
            RegisterCaptionLabel(options?.Label, LabelKind.Listing, 0, null, null, code);
        }

        var lineHeight = style.Text.LineHeight * size;
        var baseline = face.BaselineOffset(size, lineHeight);
        var numberRun = new RunStyle(face, size, style.EffectiveLineNumberColor, false, false, null, null);
        var gutter = Gutter(size);
        var numberWidth = gutter - (numbered ? size * 0.9 : 0);
        for (var i = 0; i < wrapped.Count; i++)
        {
            // The padding above the first line and below the last one belongs to those rows, so the panel stays whole
            var first = i == 0;
            var last = i == wrapped.Count - 1;
            var top = first ? style.Padding : 0;
            var height = lineHeight + (first ? style.Padding : 0) + (last ? style.Padding : 0);
            var (source, continued, line, indent) = wrapped[i];
            var number = firstNumber + source;
            var highlighted = options?.Highlight.Any(range => number >= range.From && number <= range.To) == true;

            var items = new List<IRowItem>
            {
                new RowFill(frame.X, frame.Width, highlighted ? style.EffectiveHighlight : style.Background, JoinsPrevious: !first)
            };

            if (numbered && !continued)
            {
                var text = number.ToString(CultureInfo.InvariantCulture);
                var width = face.Measure(text, size);
                var numberLine = new TextLine([new LineSegment(text, numberRun, width)], width, 0);
                items.Add(new RowText(frame.X + style.Padding + numberWidth - width, top, lineHeight, baseline, numberLine, node) { Decoration = true });
            }

            items.Add(new RowText(frame.X + style.Padding + gutter + indent, top, lineHeight, baseline, line, node));
            _rows.Add(new FlowRow(first ? Math.Max(_pending, style.SpaceBefore) : 0, height, items, false, i, wrapped.Count));
        }

        _pending = style.SpaceAfter;
    }

    /// <summary>
    ///     Finds the size at which the longest line of a block with <c>wrap=false</c> fits the panel.
    /// </summary>
    /// <param name="lines">The lines of the code.</param>
    /// <param name="face">The font face.</param>
    /// <param name="size">The size asked for.</param>
    /// <param name="textWidth">The width the text may use at a font size.</param>
    /// <param name="code">The code block, for the diagnostic.</param>
    /// <param name="wrap">Receives whether the lines must wrap anyway because even the smallest size is too wide.</param>
    /// <returns>The size to use.</returns>
    private double ShrinkToFit(List<string> lines, FontFace face, double size, Func<double, double> textWidth, CodeBlock code, out bool wrap)
    {
        wrap = false;
        var longest = lines.Max(line => face.Measure(line, size));
        var available = textWidth(size);
        if (longest <= available)
        {
            return size;
        }

        // Fixed-pitch text scales linearly with the size; the small margin absorbs rounding of the width of the gutter
        var shrunk = Math.Floor(size * (available / longest) * 0.995 * 100) / 100;
        if (shrunk >= SmallestShrunkSize)
        {
            return shrunk;
        }

        wrap = true;
        _diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.CodeTooWide,
            $"A code block with wrap=false is too wide for the page even at {SmallestShrunkSize} points; its long lines wrap.",
            code.SourceName,
            code.Line));
        return Math.Min(size, SmallestShrunkSize);
    }

    /// <summary>
    ///     Adds the caption of a code block above it, numbered when the theme numbers listings.
    /// </summary>
    /// <param name="caption">The caption text.</param>
    /// <param name="code">The code block.</param>
    /// <param name="frame">Where the block is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void AppendListingCaption(string caption, CodeBlock code, Frame frame, StructureNode? parent)
    {
        var style = _theme.Code;
        var captionStyle = _theme.EffectiveCaption;
        var captionNode = new StructureNode(StructureKind.Caption, parent);
        var block = captionStyle.Block with { Alignment = captionStyle.AlignGiven ? captionStyle.Block.Alignment : TextAlignment.Left };
        var items = BuildCaption([new TextRun(caption)], style.Number, style.Label, captionStyle, captionNode, code, ref _listingNumber, out _);

        // A listing with a label is a place that references can link to; listings are not in a list, so the place is an anchor
        string? anchor = null;
        if (LabelName(code.Options?.Label, LabelKind.Listing) is not null)
        {
            anchor = "pm:listing-" + (++_listingDestinations).ToString(CultureInfo.InvariantCulture);
            RegisterCaptionLabel(code.Options!.Label, LabelKind.Listing, style.Number ? _listingNumber : 0, anchor, [new TextRun(caption)], code);
        }

        AppendText(captionNode, items, block, frame, Math.Max(style.SpaceBefore, block.SpaceBefore), Math.Min(block.SpaceAfter, 4), true, anchor: anchor);
    }

    /// <summary>
    ///     Lays out an admonition: a box with a bar along its left side and a title, around its blocks.
    /// </summary>
    /// <param name="box">The admonition.</param>
    /// <param name="frame">Where the box is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutAdmonition(Admonition box, Frame frame, StructureNode? parent)
    {
        var title = _theme.FindAdmonition(box.Kind, out var style);
        if (box.Title is { Length: > 0 } given)
        {
            title = given;
        }

        var node = new StructureNode(StructureKind.Division, parent);

        // The content is indented by the bar and the padding, and keeps the padding on its right too, but never at the
        // price of the minimum width and never past the edges of the enclosing frame, however deep boxes are nested
        var inner = Indent(frame, AdmonitionBar + AdmonitionPadding, false, frame.TextColor, frame.ListDepth, out _);
        inner = inner with { Width = inner.Width - Math.Min(AdmonitionPadding, Math.Max(inner.Width - MinimumWidth, 0)) };

        // The first row is the padding above the content; it stays with the title so that a box never starts alone
        var start = _rows.Count;
        _pending = Math.Max(_pending, 6);
        _rows.Add(new FlowRow(_pending, AdmonitionPadding, [], true, 0, 1));
        _pending = 0;

        if (title.Length > 0)
        {
            var text = _theme.Body.Text with { Weight = FontWeight.Strong(_theme.Body.Text.Weight), Color = style.TitleColor };
            var run = CreateRunStyle(text, null);
            var titleNode = new StructureNode(StructureKind.Paragraph, node);
            List<IInlineItem> items = [new TextItem(MakeShowable(run.Face, TextTransforms.Apply(title, run.Transform), box.SourceName, box.Line), run)];
            AppendText(titleNode, items, new BlockStyle(text, 0, 4, TextAlignment.Left), inner, 0, 4, true);
        }

        LayoutBlocks(box.Blocks, inner, node);

        // The padding below the content takes the place of the space after the last block
        _rows.Add(new FlowRow(0, AdmonitionPadding, [], false, 0, 1));
        _pending = 10;

        // The border, the fill, and the bar run along every row and join, so that the box is one shape down the page
        for (var i = start; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var joins = i > start;
            List<IRowItem> decoration =
            [
                new RowFill(frame.X, frame.Width, style.Border, joins),
                new RowFill(frame.X + AdmonitionBorder, frame.Width - (2 * AdmonitionBorder), style.Fill, joins),
                new RowFill(frame.X, AdmonitionBar, style.Bar, joins)
            ];
            if (i == start)
            {
                decoration.Add(new RowBox(frame.X, 0, frame.Width, AdmonitionBorder, style.Border));
            }

            if (i == _rows.Count - 1)
            {
                decoration.Add(new RowBox(frame.X, row.Height - AdmonitionBorder, frame.Width, AdmonitionBorder, style.Border));
            }

            _rows[i] = row with { Items = [.. decoration, .. row.Items] };
        }
    }
}
