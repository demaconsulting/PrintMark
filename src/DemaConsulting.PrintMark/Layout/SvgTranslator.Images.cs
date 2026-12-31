using System.Text;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The <c>image</c> element of <see cref="SvgTranslator"/>: a PNG or JPEG picture that is embedded in the SVG in a data
///     address.
/// </summary>
/// <remarks>
///     <para>
///         CanvasNet writes the SVG of a composition (an SVG file that links a page of a PDF file, a slide, a model, a picture)
///         as one self-contained SVG in which every linked file that is not itself SVG is an <c>image</c> with a
///         <c>data:image/png;base64</c> (or JPEG) address, and hand-written SVG embeds pictures the same way. The translator
///         draws such an image as an image of the PDF file, decoded with the same code that decodes the pictures of a figure
///         (a PNG or JPEG file that the PDF library can embed stays exact and small, a PNG with an alpha channel or
///         interlacing is decoded to pixels), placed by the <c>x</c>, <c>y</c>, <c>width</c>, and <c>height</c> of the
///         element and its <c>preserveAspectRatio</c> (all nine alignments with <c>meet</c> or <c>slice</c>, and
///         <c>none</c>), and cut off at the box of the element when <c>slice</c> makes it larger than the box.
///     </para>
///     <para>
///         An image that is not embedded (a file or a web address in <c>href</c>) is refused with a reason, because the
///         translator reads nothing but the text it is given; so is a data address of another type or that is not base64, data
///         that is not the kind it says, data that cannot be decoded, and <c>image-rendering</c> other than <c>auto</c> and
///         <c>optimizeQuality</c> (the PDF file smooths the image). The images are limited in the bytes of one, the bytes of
///         all, and their number, and an image that is used again is decoded once.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The most bytes of decoded data that one embedded image may have.
    /// </summary>
    internal const int MaxImageBytes = 16 * 1024 * 1024;

    /// <summary>
    ///     The most bytes of decoded data that all the embedded images of one picture may have together.
    /// </summary>
    internal const long MaxTotalImageBytes = 64L * 1024 * 1024;

    /// <summary>
    ///     The most embedded images that one picture may have.
    /// </summary>
    internal const int MaxImages = 256;

    /// <summary>
    ///     Draws an <c>image</c> element.
    /// </summary>
    /// <param name="props">The properties of the element.</param>
    /// <param name="style">The style of the element (an image that is not visible draws nothing).</param>
    /// <param name="matrix">The transform of the element into the drawing.</param>
    /// <param name="opacity">The opacity of the element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for an image that is not embedded as PNG or JPEG data, that is too large, that cannot be decoded, or that cannot be placed exactly, and inside a marker.</exception>
    private void DrawImage(Dictionary<string, string> props, Style style, Matrix matrix, double opacity)
    {
        var reference = (props.TryGetValue("href", out var plain) ? plain : props.GetValueOrDefault("xlink:href"))?.Trim();
        if (reference is null || reference.Length == 0)
        {
            // An image without an address draws nothing
            return;
        }

        if (_markerDepth > 0)
        {
            throw new SvgUnsupportedException("the SVG has a marker with an image");
        }

        if (props.TryGetValue("image-rendering", out var rendering) && rendering.Trim() is not ("auto" or "optimizeQuality"))
        {
            throw new SvgUnsupportedException($"the SVG has an image with the image-rendering '{Shorten(rendering)}', which cannot be drawn as vectors");
        }

        var image = LoadImage(reference);
        if (!style.Visible)
        {
            return;
        }

        // The box of the image: absent sizes follow the size of the picture (one absent size keeps its proportions)
        var x = Length(props, "x", 0);
        var y = Length(props, "y", 0);
        var hasWidth = props.TryGetValue("width", out var widthText) && widthText.Trim() != "auto";
        var hasHeight = props.TryGetValue("height", out var heightText) && heightText.Trim() != "auto";
        double width = hasWidth ? ParseLength(widthText!, "attribute 'width'") : image.Width;
        double height = hasHeight ? ParseLength(heightText!, "attribute 'height'") : image.Height;
        if (hasWidth && !hasHeight)
        {
            height = width * image.Height / image.Width;
        }
        else if (hasHeight && !hasWidth)
        {
            width = height * image.Width / image.Height;
        }

        if (width <= 0 || height <= 0)
        {
            return;
        }

        // How the picture sits in the box: meet fits it in, slice covers the box (and is cut off at it), none stretches it
        var (alignX, alignY, slice, stretch) = ParseAspectRatio(props.GetValueOrDefault("preserveAspectRatio"));
        double drawnWidth = width;
        double drawnHeight = height;
        if (!stretch)
        {
            var scale = slice
                ? Math.Max(width / image.Width, height / image.Height)
                : Math.Min(width / image.Width, height / image.Height);
            drawnWidth = image.Width * scale;
            drawnHeight = image.Height * scale;
        }

        var left = x + ((width - drawnWidth) * alignX);
        var top = y + ((height - drawnHeight) * alignY);
        var placed = matrix.Then(new Matrix(drawnWidth, 0, 0, drawnHeight, left, top));

        Spend(1);
        var cut = slice && !stretch;
        if (cut)
        {
            var box = RectanglePath(x, y, width, height, 0, 0);
            Spend(1);
            _ops.Add(new VectorClipStart(box.Verbs.ToArray(), TransformCoordinates(box.Coordinates, matrix)));
        }

        _ops.Add(new VectorImage(
            image,
            CheckCoordinate(placed.A),
            CheckCoordinate(placed.B),
            CheckCoordinate(placed.C),
            CheckCoordinate(placed.D),
            CheckCoordinate(placed.E),
            CheckCoordinate(placed.F),
            opacity));
        if (cut)
        {
            _ops.Add(new VectorClipEnd());
        }
    }

    /// <summary>
    ///     The alignments of <c>preserveAspectRatio</c>: where the picture sits in the box along x and along y (0 is the start, 1 is the end).
    /// </summary>
    private static readonly Dictionary<string, (double X, double Y)> Alignments = new(StringComparer.Ordinal)
    {
        ["xMinYMin"] = (0, 0),
        ["xMidYMin"] = (0.5, 0),
        ["xMaxYMin"] = (1, 0),
        ["xMinYMid"] = (0, 0.5),
        ["xMidYMid"] = (0.5, 0.5),
        ["xMaxYMid"] = (1, 0.5),
        ["xMinYMax"] = (0, 1),
        ["xMidYMax"] = (0.5, 1),
        ["xMaxYMax"] = (1, 1)
    };

    /// <summary>
    ///     Reads the <c>preserveAspectRatio</c> of an image or of the root element.
    /// </summary>
    /// <param name="value">The value, or <see langword="null"/> for the default (<c>xMidYMid meet</c>).</param>
    /// <param name="owner">The start of the reason for a value that is not understood, which the words <c>the preserveAspectRatio</c> and the value follow.</param>
    /// <returns>Where the picture sits in the box (0, 0.5, or 1 along x and along y), whether it covers the box (<c>slice</c>), and whether it is stretched to the box (<c>none</c>).</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a value that is not an alignment with <c>meet</c> or <c>slice</c>, or <c>none</c>.</exception>
    private static (double AlignX, double AlignY, bool Slice, bool Stretch) ParseAspectRatio(string? value, string owner = "the SVG has an image with")
    {
        var parts = (value ?? string.Empty).Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var align = parts.Length > 0 ? parts[0] : "xMidYMid";
        if (parts.Length > 2 || (parts.Length == 2 && parts[1] is not ("meet" or "slice")))
        {
            throw new SvgUnsupportedException($"{owner} the preserveAspectRatio '{Shorten(value ?? string.Empty)}'");
        }

        var slice = parts.Length == 2 && parts[1] == "slice";
        if (align == "none")
        {
            return (0, 0, false, true);
        }

        if (!Alignments.TryGetValue(align, out var place))
        {
            throw new SvgUnsupportedException($"{owner} the preserveAspectRatio '{Shorten(value ?? string.Empty)}'");
        }

        return (place.X, place.Y, slice, false);
    }

    /// <summary>
    ///     Decodes the image of a data address, once for each address.
    /// </summary>
    /// <param name="reference">The address (the value of <c>href</c>).</param>
    /// <returns>The image.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the address is not a base64 data address of a PNG or JPEG file, when the data are too large or too many, or when the file cannot be decoded.</exception>
    private DemaConsulting.PdfKit.PdfImage LoadImage(string reference)
    {
        if (_images.TryGetValue(reference, out var known))
        {
            return known;
        }

        if (!reference.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            throw new SvgUnsupportedException($"the SVG has an image that is not embedded in the SVG ('{Shorten(reference)}'), and only data addresses can be drawn as vectors");
        }

        var comma = reference.IndexOf(',', StringComparison.Ordinal);
        if (comma < 0)
        {
            throw new SvgUnsupportedException("the SVG has an image with a data address that is not understood");
        }

        var header = reference[5..comma].Split(';', StringSplitOptions.TrimEntries);
        var type = header[0].ToLowerInvariant();
        if (type is not ("image/png" or "image/jpeg"))
        {
            throw new SvgUnsupportedException($"the SVG has an embedded image of the type '{Shorten(type)}', and only image/png and image/jpeg can be drawn as vectors");
        }

        if (header.Length != 2 || !header[1].Equals("base64", StringComparison.OrdinalIgnoreCase))
        {
            throw new SvgUnsupportedException("the SVG has an embedded image whose data is not base64");
        }

        if (++_imageTotals.Count > MaxImages)
        {
            throw new SvgUnsupportedException($"the SVG has more than {MaxImages} embedded images");
        }

        var bytes = DecodeBase64(reference.AsSpan(comma + 1));
        _imageTotals.Bytes += bytes.Length;
        if (_imageTotals.Bytes > MaxTotalImageBytes)
        {
            throw new SvgUnsupportedException("the embedded images of the SVG are too large together");
        }

        var isPng = type == "image/png";
        var signature = isPng
            ? bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            : bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;
        if (!signature)
        {
            throw new SvgUnsupportedException($"the SVG has an embedded image that is not a {(isPng ? "PNG" : "JPEG")} file as it says");
        }

        var (image, problem) = ImageLibrary.DecodeEmbedded(bytes, isPng ? ".png" : ".jpg", _cancellationToken);
        if (image is null)
        {
            throw new SvgUnsupportedException($"the SVG has an embedded image that cannot be used ({FirstLine(problem)})");
        }

        _images[reference] = image;
        return image;
    }

    /// <summary>
    ///     Decodes the base64 text of a data address (white space in it is ignored).
    /// </summary>
    /// <param name="text">The text after the comma of the address.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the data would be more than <see cref="MaxImageBytes"/> or is not base64.</exception>
    private static byte[] DecodeBase64(ReadOnlySpan<char> text)
    {
        // An upper bound of the decoded size from the text, before anything is allocated
        if ((long)text.Length / 4 * 3 > MaxImageBytes + 3)
        {
            throw new SvgUnsupportedException($"the SVG has an embedded image of more than {MaxImageBytes / (1024 * 1024)} MiB");
        }

        var clean = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (!char.IsWhiteSpace(character))
            {
                clean.Append(character);
            }
        }

        var buffer = new byte[(clean.Length / 4 * 3) + 3];
        if (!Convert.TryFromBase64String(clean.ToString(), buffer, out var written))
        {
            throw new SvgUnsupportedException("the SVG has an embedded image whose data is not valid base64");
        }

        if (written > MaxImageBytes)
        {
            throw new SvgUnsupportedException($"the SVG has an embedded image of more than {MaxImageBytes / (1024 * 1024)} MiB");
        }

        return buffer[..written];
    }
}
