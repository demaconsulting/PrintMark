using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Inline images of the block layouter: a picture inside the text of a paragraph is a word of the line breaker with the
///     width of the picture, and the line that holds it is cut into pieces of text and the picture.
/// </summary>
/// <remarks>
///     The picture is loaded and sized as the picture of a figure is (same library, same limits, same diagnostics). Its
///     bottom edge stands on the baseline of the line, and a line that holds a picture taller than the room above the
///     baseline grows upward, with the text moved down by the same amount, so that no row is drawn over the one above it.
///     The pieces of text and the pictures of a line are items of one row, drawn in the order of the sentence, so that the
///     structure tree reads text, figure, text.
/// </remarks>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     What an inline image needs to know about the paragraph it is in.
    /// </summary>
    /// <param name="Frame">Where the paragraph is placed; the picture is never wider than its width.</param>
    /// <param name="LineHeight">The line height of the paragraph in points, which is the height of a picture without a size.</param>
    private sealed record InlineContext(Frame Frame, double LineHeight);

    /// <summary>
    ///     The paragraph whose content is being flattened, or <see langword="null"/> outside a paragraph (an image anywhere
    ///     else is written as its alternative text).
    /// </summary>
    private InlineContext? _inline;

    /// <summary>
    ///     Adds an inline image to the items of a paragraph, or its alternative text when the picture cannot be used.
    /// </summary>
    /// <param name="image">The inline image.</param>
    /// <param name="style">The style of the text around the image.</param>
    /// <param name="parent">The structure element of the paragraph, which holds the figure element of the picture.</param>
    /// <param name="block">The block the image belongs to, for diagnostics.</param>
    /// <param name="items">The list that receives the item.</param>
    private void FlattenImage(InlineImage image, RunStyle style, StructureNode parent, Block block, List<IInlineItem> items)
    {
        var path = image.Picture.Path ?? "image";
        if (_inline is not { } context || block is not Paragraph)
        {
            AddText(image.Alt.Length > 0 ? image.Alt : $"[Image: {path}]", style, block, items);
            return;
        }

        // A picture without a size is as high as a line of text, unless the author gave it a scale or a size of its own
        var figureStyle = _theme.Figure;
        var picture = image.Picture.Width is null && image.Picture.Height is null && !PictureOptions.Read(image.Picture.Options).ChangesSize
            ? image.Picture with { Height = Length.Points(context.LineHeight) }
            : image.Picture;
        if (!_images.TryGetPicture(picture, block.SourceName, null, figureStyle, _fonts, out var natural, out var problem))
        {
            ReportInlineProblem(block, problem);
            AddText($"[Image: {(image.Alt.Length > 0 ? image.Alt : path)}]", style, block, items);
            return;
        }

        var (width, height) = FigureSize(picture, natural, context.Frame, figureStyle);
        if (!_images.TryGetPicture(picture, block.SourceName, width, figureStyle, _fonts, out var drawn, out problem))
        {
            ReportInlineProblem(block, problem);
            AddText($"[Image: {(image.Alt.Length > 0 ? image.Alt : path)}]", style, block, items);
            return;
        }

        var description = $"The image '{image.Picture.DisplayPath ?? path}'";
        if (drawn.FallbackReason is { } fallbackReason)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.VectorFallback,
                $"{description} is drawn as pixels, not as vectors: {fallbackReason}.",
                block.SourceName,
                block.Line));
        }

        foreach (var issue in drawn.Problems)
        {
            // A linked file that was refused, or a parameter that was not used: a warning (an error in a strict project)
            _diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, issue.Code, $"{description}: {issue.Message}", block.SourceName, block.Line));
        }

        foreach (var note in drawn.Notes)
        {
            _diagnostics.Add(new Diagnostic(DiagnosticSeverity.Info, DiagnosticCodes.DiagramRenderFailed, $"{description}: {note}", block.SourceName, block.Line));
        }

        // A picture without alternative text is decoration: drawn as an artifact, not in the structure
        var node = image.Alt.Length == 0 ? null : new StructureNode(StructureKind.Figure, parent, alt: image.Alt);
        items.Add(new InlineImageItem(width, new InlinePicture(height, drawn.Image, drawn.Drawing, node), style));
    }

    /// <summary>
    ///     Reports a picture inside a paragraph that cannot be used.
    /// </summary>
    /// <param name="block">The paragraph.</param>
    /// <param name="problem">The problem with its diagnostic code.</param>
    private void ReportInlineProblem(Block block, PictureProblem problem) =>
        _diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, problem.Code, problem.Message, block.SourceName, block.Line));

    /// <summary>
    ///     Measures how far the pictures of a line reach above and below the line of text that holds them.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="lineHeight">The height of a line of text.</param>
    /// <param name="baseline">The distance of the baseline from the top of a line of text.</param>
    /// <returns>How far the line grows above the line of text, and how far below it; both 0 for a line without pictures.</returns>
    private static (double Up, double Down) PictureGrowth(TextLine line, double lineHeight, double baseline)
    {
        var up = 0.0;
        var down = 0.0;
        foreach (var picture in line.Segments.Where(segment => segment.Picture is not null).Select(segment => segment.Picture!))
        {
            up = Math.Max(up, picture.Height - baseline);
            down = Math.Max(down, picture.Descent - (lineHeight - baseline));
        }

        return (up, down);
    }

    /// <summary>
    ///     Makes the pictures of a text fit a width: a picture that is wider is scaled down, with its proportions, to the width.
    /// </summary>
    /// <remarks>
    ///     The width is known where the text is broken into lines (a paragraph, a heading, the cell of a table, the entry of a
    ///     table of contents), which is why the pictures stand in the items at their natural size until then.
    /// </remarks>
    /// <param name="items">The flat inline content.</param>
    /// <param name="width">The width the lines are broken at.</param>
    /// <returns>The same list when every picture fits; otherwise a copy with the wide pictures scaled.</returns>
    private static List<IInlineItem> FitPictures(List<IInlineItem> items, double width)
    {
        var room = Math.Max(width, 1);
        if (!items.Any(item => item is InlineImageItem picture && picture.Width > room + 0.001))
        {
            return items;
        }

        var fitted = new List<IInlineItem>(items.Count);
        foreach (var item in items)
        {
            if (item is InlineImageItem { } wide && wide.Width > room + 0.001)
            {
                var scale = room / wide.Width;
                fitted.Add(wide with
                {
                    Width = room,
                    Picture = wide.Picture with { Height = wide.Picture.Height * scale, Descent = wide.Picture.Descent * scale }
                });
            }
            else
            {
                fitted.Add(item);
            }
        }

        return fitted;
    }

    /// <summary>
    ///     Cuts a line that holds pictures into the pieces of text and the pictures, in the order of the line.
    /// </summary>
    /// <param name="line">The line, with at least one picture segment.</param>
    /// <param name="x">Distance of the left edge of the line from the left edge of the content area (alignment included).</param>
    /// <param name="lineHeight">The height of a line of text.</param>
    /// <param name="baseline">The distance of the baseline from the top of a line of text.</param>
    /// <param name="node">The structure element of the paragraph.</param>
    /// <param name="grow">Receives how far the row grows above the line of text; the text is moved down by it.</param>
    /// <param name="growDown">Receives how far the row grows below the line of text, for a picture that hangs under the baseline (an equation); the text does not move.</param>
    /// <param name="top">The distance of the line from the top of the row before any growth (the padding above a table cell).</param>
    /// <param name="minGrow">How far the text is moved down at least: the growth of the tallest line that shares the row (the cells of a table row), so that all their baselines agree.</param>
    /// <returns>The row items in drawing order.</returns>
    private static IRowItem[] ImageLineItems(TextLine line, double x, double lineHeight, double baseline, StructureNode node, out double grow, out double growDown, double top = 0, double minGrow = 0)
    {
        (grow, growDown) = PictureGrowth(line, lineHeight, baseline);
        grow = Math.Max(0, grow);
        growDown = Math.Max(0, growDown);
        var topOfText = top + Math.Max(grow, minGrow);
        var items = new List<IRowItem>();
        var piece = new List<LineSegment>();
        var pieceStart = x;
        var cursor = x;

        void EndPiece()
        {
            if (piece.Count > 0)
            {
                items.Add(new RowText(pieceStart, topOfText, lineHeight, baseline, new TextLine([.. piece], piece.Sum(segment => segment.Width), line.ExtraSpace), node));
                piece.Clear();
            }
        }

        foreach (var segment in line.Segments)
        {
            if (segment.Picture is { } picture)
            {
                EndPiece();
                // An equation inside link text is part of the link: its element is a child of the link element, and the
                // clickable area of the link covers it
                var link = picture.Node is { Parent: { } holder } && ReferenceEquals(holder, segment.Style.Link) ? segment.Style.Link : null;
                items.Add(new RowImage(cursor, topOfText + baseline - picture.Height, segment.Width, picture.Height + picture.Descent, picture.Image, picture.Node, picture.Drawing, Inline: true, Link: link));
                cursor += segment.Width;
                continue;
            }

            if (piece.Count == 0)
            {
                pieceStart = cursor;
            }

            piece.Add(segment);
            cursor += segment.Width + (line.ExtraSpace * segment.Text.Count(c => c == ' '));
        }

        EndPiece();
        return [.. items];
    }
}
