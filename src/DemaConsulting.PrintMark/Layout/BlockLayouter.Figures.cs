using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Figure layout of the block layouter: sizes a picture, places it with its caption, and falls back to text when the
///     picture cannot be used.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     How many points a pixel of a picture is when the author gives no size: a CSS pixel at 96 per inch.
    /// </summary>
    private const double PointsPerPixel = 0.75;

    /// <summary>
    ///     The number of numbered figure captions so far; the number of the next one is this plus one.
    /// </summary>
    private int _figureNumber;

    /// <summary>
    ///     The number of figure destinations (<c>pm:figure-n</c>) named so far; the next caption takes this plus one.
    /// </summary>
    private int _figureDestinations;

    /// <summary>
    ///     Lays out a figure: the picture at its natural size (limited by the width of the frame and the maximum height of
    ///     the style, or as the author asked), and its caption above or below.
    /// </summary>
    /// <remarks>
    ///     A picture that cannot be used is reported (<see cref="DiagnosticCodes.ImageNotFound"/>,
    ///     <see cref="DiagnosticCodes.ImageNotDecodable"/>, or <see cref="DiagnosticCodes.DiagramRenderFailed"/>) and
    ///     replaced by the code of a diagram, or by a line of text naming the image, so the document keeps its reading
    ///     order and the author sees what is missing.
    /// </remarks>
    /// <param name="figure">The figure.</param>
    /// <param name="frame">Where the figure is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutFigure(FigureBlock figure, Frame frame, StructureNode? parent)
    {
        var style = _theme.Figure;

        // The natural size first: the size it is placed at decides how sharp a vector picture is drawn
        if (!_images.TryGetPicture(figure.Picture, figure.SourceName, null, style, _fonts, out var natural, out var problem))
        {
            FallBack(figure, frame, parent, problem);
            return;
        }

        var (width, height) = FigureSize(figure.Picture, natural, frame, style);
        if (!_images.TryGetPicture(figure.Picture, figure.SourceName, width, style, _fonts, out var picture, out problem))
        {
            FallBack(figure, frame, parent, problem);
            return;
        }

        if (picture.FallbackReason is { } fallbackReason)
        {
            // A picture that could not be a drawing is complete as pixels, but a vector drawing was lost: a warning
            // (an error in a strict project)
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.VectorFallback,
                $"{Describe(figure)} is drawn as pixels, not as vectors: {fallbackReason}.",
                figure.SourceName,
                figure.Line));
        }

        foreach (var linkProblem in picture.Problems)
        {
            // A file that the picture links was refused by the file access (or is missing), or a parameter of its fragment was
            // not used: the picture is drawn without it, and the reason is a warning (an error in a strict project)
            _diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, linkProblem.Code, $"{Describe(figure)}: {linkProblem.Message}", figure.SourceName, figure.Line));
        }

        foreach (var note in picture.Notes)
        {
            _diagnostics.Add(new Diagnostic(DiagnosticSeverity.Info, DiagnosticCodes.DiagramRenderFailed, $"{Describe(figure)}: {note}", figure.SourceName, figure.Line));
        }

        // A picture without alternative text and without a caption is decoration: drawn as an artifact, not in the structure
        var caption = figure.Caption;
        var alt = figure.Alt;
        if (alt.Length == 0 && caption.Count > 0)
        {
            alt = PlainOf(caption).Trim();
        }

        var decorative = alt.Length == 0;
        var figureNode = decorative ? null : new StructureNode(StructureKind.Figure, parent, alt: alt);
        var captionNode = caption.Count > 0 ? new StructureNode(StructureKind.Caption, parent) : null;
        var captionStyle = _theme.EffectiveCaption;
        var captionBlock = captionStyle.Block with { Alignment = captionStyle.AlignGiven ? captionStyle.Block.Alignment : style.Align };
        var captionLabel = string.Empty;
        var captionItems = captionNode is null ? null : BuildCaption(caption, style.Number, style.Label, captionStyle, captionNode, figure, ref _figureNumber, out captionLabel);
        var captionNav = captionNode is null ? null : CaptionNav(NavKind.Figure, caption, captionLabel, figure);
        RegisterCaptionLabel(figure.Label, LabelKind.Figure, captionNode is not null && style.Number ? _figureNumber : 0, captionNav?.Dest, caption, figure);
        var captionAbove = style.CaptionPosition == CaptionPosition.Above;

        if (captionItems is not null && captionAbove)
        {
            AppendText(captionNode!, captionItems, captionBlock, frame, Math.Max(style.SpaceBefore, captionBlock.SpaceBefore), captionBlock.SpaceAfter, true, nav: captionNav);
        }

        // The picture is one row: it stays with a caption, and it is never split
        var gap = captionItems is not null && captionAbove ? _pending : Math.Max(_pending, style.SpaceBefore);
        var x = frame.X + AlignmentOffset(style.Align, frame.Width, width);
        var captionBelow = captionItems is not null && !captionAbove;
        IRowItem[] items = [new RowImage(x, 0, width, height, picture.Image, figureNode, picture.Drawing)];

        // A caption below the picture: the destination is the picture itself
        _rows.Add(new FlowRow(gap, height, items, captionBelow, 0, 1) { Nav = captionBelow ? captionNav : null });
        _pending = style.SpaceAfter;

        if (captionBelow)
        {
            _pending = 0;
            var captionStart = _rows.Count;
            AppendText(captionNode!, captionItems!, captionBlock, frame, captionBlock.SpaceBefore, captionBlock.SpaceAfter, false);
            KeepRowsTogether(captionStart);
            _pending = Math.Max(_pending, style.SpaceAfter);
        }
    }

    /// <summary>
    ///     Computes the size a picture is placed at: the size the author asked for, or the natural size, never wider than
    ///     the frame and never taller than the style allows; the proportions are kept.
    /// </summary>
    /// <param name="picture">The reference with the requested size.</param>
    /// <param name="natural">The picture at its natural size.</param>
    /// <param name="frame">The frame the figure is placed in.</param>
    /// <param name="style">The figure style.</param>
    /// <returns>The width and height in points.</returns>
    private (double Width, double Height) FigureSize(PictureRef picture, Picture natural, Frame frame, FigureStyle style)
    {
        var naturalWidth = Math.Max(natural.PixelWidth * PointsPerPixel, 1);
        var naturalHeight = Math.Max(natural.PixelHeight * PointsPerPixel, 1);
        var requestedWidth = picture.Width?.ToPoints(frame.Width, _theme.Body.Text.Size);
        var requestedHeight = picture.Height?.ToPoints(_contentHeight, _theme.Body.Text.Size);

        // Both given: the picture fits the box; one given: the other follows from the proportions
        var scale = (requestedWidth, requestedHeight) switch
        {
            ({ } w, { } h) => Math.Min(w / naturalWidth, h / naturalHeight),
            ({ } w, null) => w / naturalWidth,
            (null, { } h) => h / naturalHeight,
            _ => 1.0
        };

        var maxHeight = Math.Max(style.MaxHeight.ToPoints(_contentHeight, _theme.Body.Text.Size), 1);
        scale = Math.Min(scale, Math.Min(frame.Width / naturalWidth, maxHeight / naturalHeight));
        scale = Math.Max(scale, 0.001);
        return (naturalWidth * scale, naturalHeight * scale);
    }

    /// <summary>
    ///     Reports a picture that cannot be used and writes what stands in its place.
    /// </summary>
    private void FallBack(FigureBlock figure, Frame frame, StructureNode? parent, PictureProblem problem)
    {
        _diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Warning,
            problem.Code,
            problem.Message,
            figure.SourceName,
            figure.Line));

        // A diagram shows its source; an image shows a line that names it
        if (figure.Fallback is { } code)
        {
            LayoutCode(code, frame, parent);
            return;
        }

        var name = figure.Alt.Length > 0 ? figure.Alt : figure.Picture.Path ?? "image";
        LayoutParagraph(new Paragraph([new TextRun($"[Image: {name}]")], figure.SourceName, figure.Line), frame, parent);
    }

    /// <summary>
    ///     Names a figure for a message: the image path, or the kind of the diagram.
    /// </summary>
    private static string Describe(FigureBlock figure)
    {
        if (figure.Picture.DisplayPath is { } path)
        {
            return $"The image '{path}'";
        }

        // An equation is a diagram written inline too, but it is named for what it is
        return figure.Picture.Extension == ".mml"
            ? "The equation (.mml)"
            : string.Create(CultureInfo.InvariantCulture, $"The diagram ({figure.Picture.Extension})");
    }
}
