using System.Globalization;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     How an SVG drawing sits in the size it is given: the size of the picture, and the color behind it.
/// </summary>
/// <param name="Width">The width of the picture in pixels.</param>
/// <param name="Height">The height of the picture in pixels.</param>
/// <param name="Background">The CSS color that is painted behind the drawing, or <see langword="null"/> for none.</param>
internal sealed record SvgPlacement(int Width, int Height, string? Background);

/// <summary>
///     The picture options that PrintMark reads itself: the ones that change the size and the surface of a picture
///     (<c>scale</c>, <c>size</c>, and <c>background</c>) and the resolution of a page picture (<c>dpi</c>), read from the
///     attributes that follow an image.
/// </summary>
/// <remarks>
///     <para>
///         CanvasNet reads and checks every picture option, and applies these three itself to everything it draws: the pixels of
///         a page, a slide, a model, and a raster file, and the SVG text of a diagram, a chart, an equation, and an SVG file
///         (so their natural size is the size that the options give); only the background of an SVG file is left to
///         PrintMark, which paints it behind the drawing (<see cref="SvgPlacement"/>). This type reads the same values again
///         for what PrintMark does itself: the background of an SVG file drawn as a vector, and the size of a PNG or JPEG file
///         that is passed through to the PDF file unchanged (<see cref="Natural"/>). Because CanvasNet has already refused a
///         value that cannot be used, a value that cannot be read here is simply left out.
///     </para>
///     <para>
///         The names are not case sensitive, a later attribute of the same name wins, and the value of <c>size</c> is the
///         width and height in pixels (<c>640x480</c>) that <c>scale</c> cannot be combined with.
///     </para>
/// </remarks>
/// <param name="Scale">The factor of the natural size, or <see langword="null"/> for none.</param>
/// <param name="Size">The width and height of the picture in pixels, or <see langword="null"/> for none.</param>
/// <param name="Background">The CSS color behind the picture, or <see langword="null"/> for none.</param>
/// <param name="Invalid">Whether one of the three was written with a value that cannot be read (CanvasNet refuses such a picture when it draws it).</param>
/// <param name="Dpi">The resolution in pixels per inch that the pixels of a PDF, slide, or Visio page are drawn at, or <see langword="null"/> for the resolution of the figure style; it does not change the size the picture is placed at, and CanvasNet is never given it.</param>
internal sealed record PictureOptions(double? Scale, (int Width, int Height)? Size, string? Background, bool Invalid = false, double? Dpi = null)
{
    /// <summary>
    ///     The largest width or height in pixels that a scaled natural size may have, which keeps the arithmetic of the layout
    ///     finite (the placed size is limited by the page anyway).
    /// </summary>
    private const int MaxSide = 100_000;

    /// <summary>
    ///     The largest width or height in pixels that CanvasNet draws a picture at.
    /// </summary>
    private const int MaxDrawnSide = 8192;

    /// <summary>
    ///     Gets the options that change nothing.
    /// </summary>
    public static PictureOptions None { get; } = new(null, null, null);

    /// <summary>
    ///     Gets a value that says whether the picture has a size or a scale of its own, so that it is not placed at the height
    ///     of a line of text when it is inline.
    /// </summary>
    public bool ChangesSize => Scale is not null || Size is not null;

    /// <summary>
    ///     Gets a value that says whether a PNG or JPEG file can be passed to the PDF file unchanged: the options do not ask for
    ///     a size or a background, which only a picture drawn into pixels can have (a scale only changes its natural size), and
    ///     a value that cannot be read is left to CanvasNet to refuse.
    /// </summary>
    public bool KeepsPixels => Size is null && Background is null && !Invalid;

    /// <summary>
    ///     Reads the options of a picture.
    /// </summary>
    /// <param name="options">The parameters written as attributes, or <see langword="null"/>.</param>
    /// <returns>The options; <see cref="None"/> when there are none.</returns>
    public static PictureOptions Read(IReadOnlyList<KeyValuePair<string, string>>? options)
    {
        if (options is null || options.Count == 0)
        {
            return None;
        }

        double? scale = null;
        (int, int)? size = null;
        string? background = null;
        double? dpi = null;
        var invalid = false;
        foreach (var (name, value) in options)
        {
            var text = value.Trim();
            switch (name.ToLowerInvariant())
            {
                case "scale":
                    scale = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var factor) && double.IsFinite(factor) && factor > 0 ? factor : null;
                    invalid |= scale is null;
                    break;
                case "size":
                    size = TryReadSize(text);
                    invalid |= size is null;
                    break;
                case "background":
                    background = text.Length > 0 ? text : null;
                    break;
                case "dpi":
                    // A value outside the range is reported where the picture is read, and is left out here
                    dpi = PictureRef.TryReadDpi(text, out var resolution) ? resolution : null;
                    break;
            }
        }

        return scale is null && size is null && background is null && dpi is null && !invalid ? None : new PictureOptions(scale, size, background, invalid, dpi);
    }

    /// <summary>
    ///     Gets the natural size of a picture after the options: the size of <c>size</c>, or the natural size times <c>scale</c>.
    /// </summary>
    /// <param name="width">The natural width in pixels.</param>
    /// <param name="height">The natural height in pixels.</param>
    /// <returns>The width and height in pixels, each at least 1.</returns>
    public (int Width, int Height) Natural(int width, int height)
    {
        if (Size is { } box)
        {
            return box;
        }

        return Scale is { } factor
            ? (Math.Clamp((int)Math.Round(width * factor), 1, MaxSide), Math.Clamp((int)Math.Round(height * factor), 1, MaxSide))
            : (width, height);
    }

    /// <summary>
    ///     Makes the attributes and the size for drawing a picture again at a width: the <c>scale</c> and the <c>size</c> are
    ///     replaced by the width (and the height, for <c>size</c>, so that the box keeps its proportions), because CanvasNet
    ///     refuses a width together with either of them.
    /// </summary>
    /// <param name="attributes">The attributes of the picture, or <see langword="null"/>.</param>
    /// <param name="width">The pixel width to draw at, more than 0.</param>
    /// <param name="remaining">Receives the attributes without <c>scale</c> and <c>size</c>, or <see langword="null"/> when none remain.</param>
    /// <param name="height">Receives the pixel height to draw at, or <see langword="null"/> to keep the proportions of the picture.</param>
    /// <returns>The pixel width to draw at, reduced when the box is so tall that its height would pass the limit.</returns>
    public static int ForRedraw(IReadOnlyList<KeyValuePair<string, string>>? attributes, int width, out IReadOnlyList<KeyValuePair<string, string>>? remaining, out int? height)
    {
        height = null;
        remaining = attributes;
        if (attributes is null || attributes.Count == 0)
        {
            return width;
        }

        var kept = attributes.Where(pair => !pair.Key.Equals("scale", StringComparison.OrdinalIgnoreCase) && !pair.Key.Equals("size", StringComparison.OrdinalIgnoreCase)).ToList();
        remaining = kept.Count == 0 ? null : kept;
        if (Read(attributes).Size is not { } box)
        {
            return width;
        }

        // The picture is fitted into a box with the proportions of the size that was asked for, at the width it is placed at
        var boxHeight = Math.Max(1, (int)Math.Round(width * (double)box.Height / box.Width));
        if (boxHeight > MaxDrawnSide)
        {
            width = Math.Max(1, (int)Math.Round(width * (double)MaxDrawnSide / boxHeight));
            boxHeight = MaxDrawnSide;
        }

        height = boxHeight;
        return width;
    }

    /// <summary>
    ///     Takes <c>dpi</c> out of the attributes that CanvasNet is given: the resolution is PrintMark's (the width the
    ///     pixels of a page are drawn at), and CanvasNet would refuse it together with a width.
    /// </summary>
    /// <param name="attributes">The attributes of the picture, or <see langword="null"/>.</param>
    /// <param name="extension">The kind of the picture as a file extension with the dot; another kind keeps the attribute, which CanvasNet then reports as a parameter that the kind does not use.</param>
    /// <returns>The attributes without <c>dpi</c>, or <see langword="null"/> when none remain.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>>? WithoutDpi(IReadOnlyList<KeyValuePair<string, string>>? attributes, string extension)
    {
        if (attributes is null || !PictureRef.TakesDpi(extension))
        {
            return attributes;
        }

        var kept = attributes.Where(pair => !pair.Key.Equals("dpi", StringComparison.OrdinalIgnoreCase)).ToList();
        return kept.Count == 0 ? null : kept;
    }

    /// <summary>
    ///     Makes the part of the cache key of a picture that the parameters written as attributes give: the same parameters
    ///     in any order and in any case of the fixed names make the same text, and a parameter that was written twice counts
    ///     once (the last one wins, as it does when the picture is drawn), so two sets of options of one file are two pictures
    ///     and one set written two ways is one.
    /// </summary>
    /// <remarks>
    ///     The name of a model variable or chart parameter (<c>define-Width</c>, <c>param-cutoff</c>) keeps the case it was
    ///     written in after its prefix, because the name of a variable has a case; a spelling that only differs there is
    ///     kept apart, which costs one more drawing at the worst and never serves a picture for another.
    /// </remarks>
    /// <param name="options">The parameters written as attributes, or <see langword="null"/>.</param>
    /// <returns>The text; empty when there are no parameters.</returns>
    public static string KeyOf(IReadOnlyList<KeyValuePair<string, string>>? options)
    {
        if (options is null || options.Count == 0)
        {
            return string.Empty;
        }

        var last = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in options)
        {
            var dash = name.IndexOf('-', StringComparison.Ordinal);
            var normalized = dash > 0 ? name[..dash].ToLowerInvariant() + name[dash..] : name.ToLowerInvariant();
            last[normalized] = value.Trim();
        }

        return string.Join('&', last.Select(pair => $"{pair.Key}={pair.Value}"));
    }

    /// <summary>
    ///     Reads a size written as width and height in pixels (<c>640x480</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The size, or <see langword="null"/> when the text is not two whole numbers of 1 or more around an <c>x</c>.</returns>
    private static (int, int)? TryReadSize(string text)
    {
        var parts = text.Split(['x', 'X'], 2);
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            && width > 0
            && height > 0
            ? (width, height)
            : null;
    }
}
