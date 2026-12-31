using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;
using static DemaConsulting.PrintMark.Tests.Layout.SvgTestKit;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the images of the SVG translator: an <c>image</c> with a <c>data:image/png;base64</c> or
///     <c>data:image/jpeg;base64</c> address is an embedded image placed by <c>x</c>, <c>y</c>, <c>width</c>,
///     <c>height</c>, and <c>preserveAspectRatio</c> (meet, slice, and none), decoded with the code that decodes the pictures
///     of a figure; an image that is not embedded, of another type, that is damaged, or too large or too many return a
///     reason and no drawing.
/// </summary>
public class SvgTranslatorImageTests
{
    private static readonly string Png40By20 = DataUri(TestImages.Png(40, 20), "image/png");

    private static string Image(string address, string attributes = "x=\"0\" y=\"0\" width=\"100\" height=\"100\"") =>
        $"<image href=\"{address}\" {attributes}/>";

    private static VectorImage OnlyImage(VectorDrawing drawing) => Assert.IsType<VectorImage>(Assert.Single(drawing.Ops));

    private static double[] Matrix(VectorImage image) => [image.A, image.B, image.C, image.D, image.E, image.F];

    // ----- PNG and JPEG -----

    /// <summary>
    ///     Proves that a PNG in a data address is an image of the size and position of its box, with the default alignment
    ///     (the whole picture inside the box, centered), and that the image is the PDF image of that file.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_PngDataAddress_FitInsideTheBoxCentered()
    {
        // Arrange: 40 by 20 pixels into a box of 100 by 100: scale 2.5, so 100 by 50, centered down
        var svg = Svg(Image(Png40By20, "x=\"10\" y=\"20\" width=\"100\" height=\"100\""));

        // Act
        var image = OnlyImage(Translate(svg));

        // Assert
        AssertNumbers([100, 0, 0, 50, 10, 45], Matrix(image));
        Assert.Equal((40, 20), (image.Image.Width, image.Image.Height));
        Assert.Equal(1, image.Opacity);
    }

    /// <summary>
    ///     Proves that a JPEG in a data address is an image too, and that a PNG with an alpha channel (which the PDF library
    ///     cannot embed as it is, and which is decoded to pixels) is an image with an alpha mask.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_JpegAndPngWithAlpha_AreImages()
    {
        // Arrange
        var svg = Svg(Image(DataUri(TestImages.Jpeg(30, 30), "image/jpeg"), "width=\"30\" height=\"30\"") + Image(DataUri(TestImages.PngTranslucent(8, 8), "image/png"), "x=\"50\" width=\"16\" height=\"16\""));

        // Act
        var drawing = Translate(svg);

        // Assert
        var jpeg = Assert.IsType<VectorImage>(drawing.Ops[0]);
        var alpha = Assert.IsType<VectorImage>(drawing.Ops[1]);
        Assert.Equal((30, 30), (jpeg.Image.Width, jpeg.Image.Height));
        Assert.True(alpha.Image.HasAlpha);
        AssertNumbers([16, 0, 0, 16, 50, 0], Matrix(alpha));
    }

    // ----- preserveAspectRatio -----

    /// <summary>
    ///     Proves that all nine alignments with meet, slice, and the stretch of <c>none</c> place the picture exactly: where it
    ///     sits in the box along each axis, how large it is, and that slice cuts it off at the box.
    /// </summary>
    /// <param name="aspect">The value of <c>preserveAspectRatio</c>.</param>
    /// <param name="width">The expected width of the picture on the page.</param>
    /// <param name="height">The expected height.</param>
    /// <param name="left">The expected left edge.</param>
    /// <param name="top">The expected top edge.</param>
    /// <param name="clipped">Whether the picture is cut off at the box.</param>
    [Theory]
    [InlineData("xMidYMid", 100, 50, 0, 25, false)]
    [InlineData("xMidYMid meet", 100, 50, 0, 25, false)]
    [InlineData("xMinYMin meet", 100, 50, 0, 0, false)]
    [InlineData("xMaxYMax meet", 100, 50, 0, 50, false)]
    [InlineData("xMinYMid meet", 100, 50, 0, 25, false)]
    [InlineData("xMidYMin meet", 100, 50, 0, 0, false)]
    [InlineData("xMidYMax meet", 100, 50, 0, 50, false)]
    [InlineData("xMaxYMid meet", 100, 50, 0, 25, false)]
    [InlineData("xMinYMax meet", 100, 50, 0, 50, false)]
    [InlineData("xMidYMid slice", 200, 100, -50, 0, true)]
    [InlineData("xMinYMin slice", 200, 100, 0, 0, true)]
    [InlineData("xMaxYMax slice", 200, 100, -100, 0, true)]
    [InlineData("none", 100, 100, 0, 0, false)]
    public void SvgTranslator_TryTranslate_Image_PreserveAspectRatio_PlacesThePictureExactly(string aspect, double width, double height, double left, double top, bool clipped)
    {
        // Arrange: 40 by 20 pixels into a square box of 100
        var svg = Svg(Image(Png40By20, $"width=\"100\" height=\"100\" preserveAspectRatio=\"{aspect}\""));

        // Act
        var drawing = Translate(svg);

        // Assert
        var image = (VectorImage)drawing.Ops.Single(op => op is VectorImage);
        AssertNumbers([width, 0, 0, height, left, top], Matrix(image));
        Assert.Equal(clipped, drawing.Ops.Any(op => op is VectorClipStart));
        if (clipped)
        {
            Assert.IsType<VectorClipStart>(drawing.Ops[0]);
            AssertNumbers([0, 0, 100, 0, 100, 100, 0, 100], ((VectorClipStart)drawing.Ops[0]).Coordinates);
            Assert.IsType<VectorClipEnd>(drawing.Ops[^1]);
        }
    }

    /// <summary>
    ///     Proves that an image without a size has the size of its pixels, and that one size alone keeps the proportions.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_MissingOrAutoSize_FollowsThePictureAndItsProportions()
    {
        // Arrange
        var svg = Svg(
            Image(Png40By20, "x=\"0\" y=\"0\"")
            + Image(Png40By20, "x=\"0\" y=\"30\" width=\"80\"")
            + Image(Png40By20, "x=\"0\" y=\"60\" height=\"10\" width=\"auto\""));

        // Act
        var drawing = Translate(svg);

        // Assert
        AssertNumbers([40, 0, 0, 20, 0, 0], Matrix((VectorImage)drawing.Ops[0]));
        AssertNumbers([80, 0, 0, 40, 0, 30], Matrix((VectorImage)drawing.Ops[1]));
        AssertNumbers([20, 0, 0, 10, 0, 60], Matrix((VectorImage)drawing.Ops[2]));
    }

    /// <summary>
    ///     Proves that the transforms of the element and of its groups and the opacity of the element apply, that an element
    ///     that is not displayed or visible draws nothing, and that an image with no width or height draws nothing.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_TransformOpacityAndHidden()
    {
        // Arrange
        var svg = Svg(
            "<g transform=\"translate(10 20)\">" + Image(Png40By20, "width=\"40\" height=\"20\" transform=\"scale(2)\" opacity=\"0.5\"") + "</g>"
            + Image(Png40By20, "width=\"40\" height=\"20\" display=\"none\"")
            + Image(Png40By20, "width=\"40\" height=\"20\" visibility=\"hidden\"")
            + Image(Png40By20, "width=\"0\" height=\"20\""));

        // Act
        var image = OnlyImage(Translate(svg));

        // Assert
        AssertNumbers([80, 0, 0, 40, 10, 20], Matrix(image));
        Assert.Equal(0.5, image.Opacity, 9);
    }

    /// <summary>
    ///     Proves that an image that is used again (the same address, also through <c>use</c>) is decoded once and is the same
    ///     image object, and that an image inside a clip is clipped.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_SameAddressDecodedOnceAndClippedByAClipPath()
    {
        // Arrange
        var svg = Svg(
            "<defs><clipPath id=\"c\"><rect width=\"50\" height=\"50\"/></clipPath>" + Image(Png40By20, "id=\"p\" width=\"40\" height=\"20\"") + "</defs>"
            + Image(Png40By20, "width=\"40\" height=\"20\" clip-path=\"url(#c)\"") + "<use href=\"#p\" x=\"60\"/>");

        // Act
        var drawing = Translate(svg);

        // Assert
        var images = drawing.Ops.OfType<VectorImage>().ToArray();
        Assert.Equal(2, images.Length);
        Assert.Same(images[0].Image, images[1].Image);
        Assert.IsType<VectorClipStart>(drawing.Ops[0]);
    }

    // ----- what is refused -----

    /// <summary>
    ///     Proves that an image that cannot be drawn as a vector drawing returns a reason that names it: an address that is not
    ///     embedded (a file, a web address), another type, data that is not base64 or is damaged or is not the kind that it says,
    ///     a <c>preserveAspectRatio</c> or an <c>image-rendering</c> that is not understood, and an image inside a marker.
    /// </summary>
    /// <param name="body">The content of the picture.</param>
    /// <param name="expected">What the reason names.</param>
    [Theory]
    [InlineData("<image href=\"photo.png\" width=\"9\" height=\"9\"/>", "not embedded in the SVG")]
    [InlineData("<image href=\"https://example.com/a.png\" width=\"9\" height=\"9\"/>", "not embedded in the SVG")]
    [InlineData("<image xlink:href=\"file:///a.png\" width=\"9\" height=\"9\"/>", "not embedded in the SVG")]
    [InlineData("<image href=\"data:image/gif;base64,R0lGOD\" width=\"9\" height=\"9\"/>", "image/gif")]
    [InlineData("<image href=\"data:image/svg+xml;utf8,&lt;svg/&gt;\" width=\"9\" height=\"9\"/>", "image/svg+xml")]
    [InlineData("<image href=\"data:image/png,not-base64\" width=\"9\" height=\"9\"/>", "not base64")]
    [InlineData("<image href=\"data:image/png;charset=utf-8;base64,AAAA\" width=\"9\" height=\"9\"/>", "not base64")]
    [InlineData("<image href=\"data:image/png;base64\" width=\"9\" height=\"9\"/>", "not understood")]
    [InlineData("<image href=\"data:image/png;base64,!!!!\" width=\"9\" height=\"9\"/>", "not valid base64")]
    [InlineData("<image href=\"data:image/png;base64,AAAA\" width=\"9\" height=\"9\"/>", "not a PNG file")]
    [InlineData("<image href=\"data:image/jpeg;base64,AAAA\" width=\"9\" height=\"9\"/>", "not a JPEG file")]
    public void SvgTranslator_TryTranslate_Image_CannotBeDrawnAsVectors_ReasonNamesIt(string body, string expected)
    {
        // Act
        var reason = Refused(Svg(body));

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that data that starts like a PNG file but is damaged returns a reason that says that the image cannot be
    ///     used, and no drawing, and does not throw.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_DamagedPng_ReasonNoDrawing()
    {
        // Arrange: the signature of a PNG file and then nothing that is a chunk
        byte[] damaged = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

        // Act
        var reason = Refused(Svg(Image(DataUri(damaged, "image/png"), "width=\"9\" height=\"9\"")));

        // Assert
        Assert.Contains("cannot be used", reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an alignment that is not understood, a <c>defer</c>, a <c>meet</c> or <c>slice</c> that is not one,
    ///     an <c>image-rendering</c> other than <c>auto</c>, and an image in a marker return a reason.
    /// </summary>
    /// <param name="attributes">The attributes of the image.</param>
    /// <param name="expected">What the reason names.</param>
    [Theory]
    [InlineData("preserveAspectRatio=\"xMidYMid cover\"", "preserveAspectRatio")]
    [InlineData("preserveAspectRatio=\"defer xMidYMid\"", "preserveAspectRatio")]
    [InlineData("preserveAspectRatio=\"xmidymid\"", "preserveAspectRatio")]
    [InlineData("preserveAspectRatio=\"xMidYMid meet slice\"", "preserveAspectRatio")]
    [InlineData("image-rendering=\"pixelated\"", "image-rendering")]
    public void SvgTranslator_TryTranslate_Image_Attributes_NotUnderstood_ReasonNamesIt(string attributes, string expected)
    {
        // Act
        var reason = Refused(Svg(Image(Png40By20, $"width=\"20\" height=\"20\" {attributes}")));

        // Assert
        Assert.Contains(expected, reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an image inside a marker returns a reason (the marker is placed by a transform that images do not follow).
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_InsideAMarker_ReasonNoDrawing()
    {
        // Act
        var reason = Refused(Svg("<defs><marker id=\"m\" markerWidth=\"4\" markerHeight=\"4\">" + Image(Png40By20, "width=\"2\" height=\"2\"") + "</marker></defs><path d=\"M0 0 L9 9\" stroke=\"#000\" marker-end=\"url(#m)\"/>"));

        // Assert
        Assert.Contains("marker", reason, StringComparison.Ordinal);
    }

    // ----- limits -----

    /// <summary>
    ///     Proves that the size of the images is limited: an image of more bytes than one may have is refused before it is
    ///     decoded (and without allocating it), more images than the limit are refused, and the limit itself is read.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_Limits_TooLargeAndTooMany()
    {
        // Arrange: text of base64 for more bytes than the limit; and 257 different pictures
        var huge = Svg(Image("data:image/png;base64," + new string('A', (SvgTranslator.MaxImageBytes / 3 * 4) + 8), "width=\"9\" height=\"9\""));
        var many = new StringBuilder();
        for (var i = 0; i < SvgTranslator.MaxImages + 1; i++)
        {
            many.Append(Image(DataUri(TestImages.Png(1 + (i % 16), 1 + (i / 16), (byte)i, (byte)(i / 2), 7), "image/png"), "width=\"1\" height=\"1\""));
        }

        var atLimit = new StringBuilder();
        for (var i = 0; i < SvgTranslator.MaxImages; i++)
        {
            atLimit.Append(Image(DataUri(TestImages.Png(1 + (i % 16), 1 + (i / 16), (byte)i, (byte)(i / 2), 7), "image/png"), "width=\"1\" height=\"1\""));
        }

        // Act
        var tooLarge = Refused(huge);
        var tooMany = Refused(Svg(many.ToString()));
        var ok = Translate(Svg(atLimit.ToString()));

        // Assert
        Assert.Contains("more than 16 MiB", tooLarge, StringComparison.Ordinal);
        Assert.Contains("more than 256 embedded images", tooMany, StringComparison.Ordinal);
        Assert.Equal(SvgTranslator.MaxImages, ok.Ops.OfType<VectorImage>().Count());
    }

    /// <summary>
    ///     Proves that the same SVG with an image gives drawings whose operations are equal every time.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_Image_SameInput_SameDrawing()
    {
        // Arrange
        var svg = Svg(Image(Png40By20, "x=\"3\" y=\"4\" width=\"50\" height=\"50\" preserveAspectRatio=\"xMaxYMin slice\""));

        // Act
        var first = Translate(svg);
        var second = Translate(svg);

        // Assert
        Assert.Equal(first.Ops.Count, second.Ops.Count);
        Assert.Equal(Matrix(first.Ops.OfType<VectorImage>().Single()), Matrix(second.Ops.OfType<VectorImage>().Single()));
    }

    /// <summary>
    ///     Proves that the translator hands its token to the decoding of an embedded image: a PNG with an alpha channel (which
    ///     CanvasNet decodes to pixels, the work that observes the token) ends the translation with an
    ///     <see cref="OperationCanceledException"/> when the token is cancelled, never with the reason that the SVG cannot be
    ///     drawn as vectors, and is an image of the drawing when the token is not cancelled.
    /// </summary>
    [Fact]
    public void SvgTranslator_TryTranslate_ImageWithACancelledToken_ThrowsInsteadOfReturningAReason()
    {
        // Arrange: an SVG with a PNG that has to be decoded to pixels
        var svg = Svg(Image(DataUri(TestImages.PngWithAlpha(8, 8), "image/png"), "width=\"16\" height=\"16\""));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act
        var live = SvgTranslator.TryTranslate(svg, 200, 100, SvgTestKit.Fonts, SvgTranslator.DefaultMaxOperations, out var drawing, out var reason, cancellationToken: TestContext.Current.CancellationToken);
        var thrown = Record.Exception(() => SvgTranslator.TryTranslate(svg, 200, 100, SvgTestKit.Fonts, SvgTranslator.DefaultMaxOperations, out _, out _, cancellationToken: source.Token));

        // Assert
        Assert.True(live, reason);
        Assert.NotNull(drawing);
        Assert.Single(drawing.Ops.OfType<VectorImage>());
        Assert.IsAssignableFrom<OperationCanceledException>(thrown);
    }
}
