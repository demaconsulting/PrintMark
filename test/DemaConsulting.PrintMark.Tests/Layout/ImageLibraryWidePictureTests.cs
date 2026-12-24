using System.Globalization;
using System.Text;
using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the pictures that are far wider or taller than a surface holds (a design view of tens of thousands of user
///     units): they are drawings at any natural size, never dropped for being large; when they have to be pixels (the
///     translator cannot draw them) the pixels are drawn at the placed size and never at the natural size, limited by the
///     style, by 8192 pixels on a side, and by 16 million pixels in all, with a note when the limit lowers the resolution;
///     and only a natural size beyond a sanity bound is refused, without advice that cannot help. Every way of giving the
///     library its files is covered.
/// </summary>
public class ImageLibraryWidePictureTests
{
    /// <summary>
    ///     Appended to the SVG that CanvasNet gives, so that the translator refuses it for an attribute that cannot be drawn as vectors and the picture has to
    ///     be pixels, while CanvasNet still draws the real file.
    /// </summary>
    private const string Poison = "<defs><pattern id=\"poison\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"1\" height=\"1\" fill=\"url(#poison)\"/>";

    private static readonly FigureStyle Style = FigureStyle.Default;

    /// <summary>
    ///     Gets the sizes of the pictures: the one of the issue, the one of a real design view, a tall one, and a square one.
    /// </summary>
    public static TheoryData<int, int> Sizes => new()
    {
        { 12000, 600 },
        { 46446, 3870 },
        { 3870, 46446 },
        { 20000, 20000 }
    };

    /// <summary>
    ///     Gets every way of giving the library the file of the picture.
    /// </summary>
    public static TheoryData<string> Modes => new() { "trusted", "within", "block", "memory", "memory-over-scope" };

    /// <summary>
    ///     Makes the SVG of the issue at a size: a frame, a line with a marker, and a label with a background filter.
    /// </summary>
    /// <param name="width">The width in user units.</param>
    /// <param name="height">The height in user units.</param>
    /// <returns>The SVG text.</returns>
    internal static string WideSvg(int width, int height)
    {
        var w = width.ToString(CultureInfo.InvariantCulture);
        var h = height.ToString(CultureInfo.InvariantCulture);
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w}\" height=\"{h}\" viewBox=\"0 0 {w} {h}\">"
            + "<defs>"
            + "<marker id=\"m\" markerWidth=\"10\" markerHeight=\"7\" refX=\"10\" refY=\"3.5\" orient=\"auto\"><polyline points=\"0 0, 10 3.5, 0 7\" fill=\"none\" stroke=\"#000\"/></marker>"
            + "<filter id=\"bg\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"><feFlood flood-color=\"#ffc\"/><feComposite in=\"SourceGraphic\" operator=\"over\"/></filter>"
            + "</defs>"
            + $"<rect x=\"10\" y=\"10\" width=\"{width - 20}\" height=\"{height - 20}\" fill=\"#fff\" stroke=\"#036\"/>"
            + $"<line x1=\"100\" y1=\"{height / 2}\" x2=\"{width - 1000}\" y2=\"{height / 2}\" stroke=\"#000\" marker-end=\"url(#m)\"/>"
            + $"<text x=\"{width / 2}\" y=\"{(height / 2) - 20}\" text-anchor=\"middle\" font-family=\"Arial\" font-size=\"40\" filter=\"url(#bg)\">Wide diagram</text>"
            + "</svg>";
    }

    private static PictureRef File(string path) =>
        new(path, null, System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static PictureRef Inline(string text, string extension, string? option = null) =>
        new(null, text, extension, null, null, null, null, option is null ? null : [new KeyValuePair<string, string>(option.Split('=')[0], option.Split('=')[1])]);

    private static bool Get(ImageLibrary library, PictureRef source, double? width, out Picture picture, out PictureProblem problem, FigureStyle? style = null) =>
        library.TryGetPicture(source, "doc.md", width, style ?? Style, FontLibrary.Default, out picture, out problem);

    /// <summary>
    ///     Gets the SVG of CanvasNet with a paint server added, which the translator refuses, so that the picture is pixels.
    /// </summary>
    private static ViewerSvg RefusedByTheTranslator(Stream content, ContentLocation location, ViewerRenderOptions options)
    {
        var real = PictureRenderer.Vector(content, location, options);
        return real with { Text = real.Text.Replace("</svg>", Poison + "</svg>", StringComparison.Ordinal) };
    }

    /// <summary>
    ///     Asserts a size that is known to within what halving the size of a picture CanvasNet refuses leaves: the long side is
    ///     known to one part in 8192, and the short side to the same number of units.
    /// </summary>
    private static void AssertSize(int expected, int actual, int longSide)
    {
        var tolerance = (longSide / 8192) + 1;
        Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }

    private sealed class Owner(ScratchDirectory folder, Scope? scope) : IDisposable
    {
        public void Dispose()
        {
            scope?.Dispose();
            folder.Dispose();
        }
    }

    /// <summary>
    ///     Makes a library that holds the file in the way of the mode.
    /// </summary>
    private static (ImageLibrary Library, Owner Owner) Library(string mode, string name, string svg, PictureRenderer.VectorRenderer? renderer = null)
    {
        var folder = ScratchDirectory.Create("printmark_test_");
        var bytes = Encoding.UTF8.GetBytes(svg);
        var memory = new MemoryResources();
        if (mode == "memory")
        {
            memory.Add(name, bytes);
        }
        else
        {
            folder.Write(name, bytes);
        }

        Scope? scope = mode switch
        {
            "trusted" => Scope.Trusted(folder.Path),
            "within" or "memory-over-scope" => Scope.Contained(folder.Path, [folder.Path], LinkMode.Within),
            "block" => Scope.Contained(folder.Path, [folder.Path], LinkMode.Block),
            _ => null
        };
        IResourceResolver resolver = mode switch
        {
            "memory" => memory,
            "memory-over-scope" => new MemoryResources().Overlay(scope!),
            _ => scope!
        };
        return (new ImageLibrary(resolver, [], null, renderer), new Owner(folder, scope));
    }

    // ----- a drawing at any natural size -----

    /// <summary>
    ///     Proves that a wide, a very wide, a tall, and a square picture that the translator can draw are drawings, whatever
    ///     the natural size, with the natural size kept for the layout and nothing refused or reported.
    /// </summary>
    /// <param name="width">The natural width.</param>
    /// <param name="height">The natural height.</param>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void ImageLibrary_TryGetPicture_WideSvg_IsADrawingAtItsNaturalSize(int width, int height)
    {
        // Arrange
        var (library, owner) = Library("trusted", "wide.svg", WideSvg(width, height));
        using (owner)
        {
            // Act: with no placed width, and placed at 450 points
            var natural = Get(library, File("wide.svg"), null, out var unplaced, out var problem);
            var placed = Get(library, File("wide.svg"), 450, out var picture, out var problem2);

            // Assert
            Assert.True(natural, problem?.Message);
            Assert.True(placed, problem2?.Message);
            Assert.NotNull(unplaced.Drawing);
            Assert.NotNull(picture.Drawing);
            Assert.Null(picture.Image);
            Assert.Null(picture.FallbackReason);
            Assert.Empty(picture.Notes);
            Assert.Empty(picture.Problems);
            AssertSize(width, picture.PixelWidth, Math.Max(width, height));
            AssertSize(height, picture.PixelHeight, Math.Max(width, height));
        }
    }

    /// <summary>
    ///     Proves that a picture that CanvasNet draws at its natural size (up to 8192 units a side) has exactly that size.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgWithinTheSurfaceLimit_KeepsItsExactNaturalSize()
    {
        // Arrange
        var (library, owner) = Library("trusted", "ok.svg", WideSvg(8000, 600));
        using (owner)
        {
            // Act
            var found = Get(library, File("ok.svg"), 450, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Equal((8000, 600), (picture.PixelWidth, picture.PixelHeight));
        }
    }

    /// <summary>
    ///     Proves that a picture wider than a surface holds is a drawing under every way of giving the library its files, and that
    ///     the same drawing is made every time.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_WideSvg_EveryFileAccess_IsADrawing(string mode)
    {
        // Arrange
        var (library, owner) = Library(mode, "wide.svg", WideSvg(12000, 600));
        using (owner)
        {
            // Act
            var found = Get(library, File("wide.svg"), 450, out var first, out var problem);
            var again = Get(library.ForCompilation(), File("wide.svg"), 450, out var second, out _);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.True(again);
            Assert.Null(first.FallbackReason);
            Assert.Equal(first.Drawing!.Ops.Count, second.Drawing!.Ops.Count);
            Assert.Equal((first.Drawing.Width, first.Drawing.Height), (second.Drawing.Width, second.Drawing.Height));
        }
    }

    /// <summary>
    ///     Proves that a diagram written in the Markdown (no file is read, so a library without a resolver draws it) that is
    ///     wider than a surface holds is a drawing too.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_WideDiagram_NoResolver_IsADrawing()
    {
        // Arrange: 120 boxes in a row, far wider than 8192 pixels
        var chain = string.Join(" --> ", Enumerable.Range(1, 120).Select(i => string.Create(CultureInfo.InvariantCulture, $"N{i}[Node number {i} with its label]")));
        var library = new ImageLibrary(null, []);

        // Act
        var found = Get(library, Inline("flowchart LR\n  " + chain + "\n", ".mmd"), 450, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.True(picture.PixelWidth > 8192, $"the natural width is {picture.PixelWidth}");
    }

    // ----- pixels at the placed size -----

    /// <summary>
    ///     Proves that a wide picture that the translator refuses is pixels at the placed width times the dpi, never at the
    ///     natural size: the picture without a width is its size alone, and the placed one keeps the natural size for the
    ///     layout.
    /// </summary>
    /// <param name="width">The natural width.</param>
    /// <param name="height">The natural height.</param>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void ImageLibrary_TryGetPicture_WideSvg_RefusedByTheTranslator_PixelsAtThePlacedWidth(int width, int height)
    {
        // Arrange: placed 450 points wide (6.25 inches: 1875 pixels at 300 dpi), or for a tall picture 40 points wide
        var placedWidth = height > width ? 40.0 : 450.0;
        var expected = (int)Math.Round(placedWidth / 72 * 300);
        var (library, owner) = Library("trusted", "wide.svg", WideSvg(width, height), RefusedByTheTranslator);
        using (owner)
        {
            // Act
            var natural = Get(library, File("wide.svg"), null, out var unplaced, out var problem);
            var placed = Get(library, File("wide.svg"), placedWidth, out var picture, out var problem2);

            // Assert
            Assert.True(natural, problem?.Message);
            Assert.True(placed, problem2?.Message);
            Assert.Null(unplaced.Image);
            Assert.Null(unplaced.Drawing);
            Assert.Contains("paint server", unplaced.FallbackReason, StringComparison.Ordinal);
            AssertSize(width, unplaced.PixelWidth, Math.Max(width, height));
            AssertSize(height, unplaced.PixelHeight, Math.Max(width, height));
            Assert.Equal((unplaced.PixelWidth, unplaced.PixelHeight), (picture.PixelWidth, picture.PixelHeight));
            Assert.Null(picture.Drawing);
            Assert.Equal(expected, picture.Image!.Width);
            Assert.InRange(picture.Image.Height, (int)Math.Round((double)expected * height / width) - 1, (int)Math.Round((double)expected * height / width) + 1);
            Assert.Empty(picture.Notes);
        }
    }

    /// <summary>
    ///     Proves that a picture without a drawing is pixels at the placed width under every way of giving the library its
    ///     files, with the same pixels every time.
    /// </summary>
    /// <param name="mode">The way of giving the library its files.</param>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ImageLibrary_TryGetPicture_WideSvg_EveryFileAccess_PixelsWhenTheTranslatorRefuses(string mode)
    {
        // Arrange
        var (library, owner) = Library(mode, "wide.svg", WideSvg(46446, 3870), RefusedByTheTranslator);
        using (owner)
        {
            // Act
            var found = Get(library, File("wide.svg"), 468, out var picture, out var problem);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Equal(1950, picture.Image!.Width);
            Assert.InRange(picture.Image.Height, 1950 * 3870 / 46446 - 1, (1950 * 3870 / 46446) + 1);
        }
    }

    /// <summary>
    ///     Proves that the pixel width is capped by the style, by 8192 pixels, and by 16 million pixels in all, and that a note
    ///     says so when a cap lowers the resolution (and none when it does not).
    /// </summary>
    /// <param name="placed">The placed width in points.</param>
    /// <param name="dpi">The dpi of the style.</param>
    /// <param name="maxPixelWidth">The maximum pixel width of the style.</param>
    /// <param name="expected">The expected pixel width.</param>
    /// <param name="limit">The words of the limit that the note names, or <see langword="null"/> for no note.</param>
    [Theory]
    [InlineData(450.0, 300, 8192, 1875, null)]
    [InlineData(450.0, 144, 8192, 900, null)]
    [InlineData(450.0, 300, 1000, 1000, "'max-pixel-width' of the figure style")]
    [InlineData(10000.0, 300, 8192, 8192, "8192 pixels on a side")]
    [InlineData(10000.0, 72, 100000, 8192, "8192 pixels on a side")]
    [InlineData(10000.0, 300, 3600, 3600, "'max-pixel-width' of the figure style")]
    public void ImageLibrary_TryGetPicture_WideSvg_RefusedByTheTranslator_CapsAndNote(double placed, int dpi, int maxPixelWidth, int expected, string? limit)
    {
        // Arrange
        var style = Style with { Dpi = dpi, MaxPixelWidth = maxPixelWidth };
        var (library, owner) = Library("trusted", "wide.svg", WideSvg(12000, 600), RefusedByTheTranslator);
        using (owner)
        {
            // Act
            var found = Get(library, File("wide.svg"), placed, out var picture, out var problem, style);

            // Assert
            Assert.True(found, problem?.Message);
            Assert.Equal(expected, picture.Image!.Width);
            if (limit is null)
            {
                Assert.Empty(picture.Notes);
                return;
            }

            var note = Assert.Single(picture.Notes);
            Assert.Contains(limit, note, StringComparison.Ordinal);
            Assert.Contains($"{expected} pixels across", note, StringComparison.Ordinal);
            Assert.Contains($"{dpi} dpi asks for", note, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a very tall picture is pixels that are no more than 8192 pixels high and no more than 16 million pixels
    ///     in all, drawn narrower rather than refused, with a note.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_TallSvg_RefusedByTheTranslator_CappedByHeight()
    {
        // Arrange: 3870 by 46446, placed 4000 points wide: far more pixels than a surface holds
        var (library, owner) = Library("trusted", "tall.svg", WideSvg(3870, 46446), RefusedByTheTranslator);
        using (owner)
        {
            // Act
            var found = Get(library, File("tall.svg"), 4000, out var picture, out var problem);

            // Assert: 682 pixels across is the widest that is at most 8192 pixels high
            Assert.True(found, problem?.Message);
            Assert.Equal(682, picture.Image!.Width);
            Assert.InRange(picture.Image.Height, 8000, 8192);
            Assert.True((long)picture.Image.Width * picture.Image.Height <= ImageLibrary.MaxVectorPixels);
            var note = Assert.Single(picture.Notes);
            Assert.Contains("because the picture is tall", note, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the picture is drawn once at the placed size and then served from the cache for the same placed width.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_WideSvg_RefusedByTheTranslator_SamePlacedWidthIsServedFromTheCache()
    {
        // Arrange
        var (library, owner) = Library("trusted", "wide.svg", WideSvg(12000, 600), RefusedByTheTranslator);
        using (owner)
        {
            // Act
            Assert.True(Get(library, File("wide.svg"), 450, out var first, out _));
            Assert.True(Get(library, File("wide.svg"), 450, out var second, out _));

            // Assert
            Assert.Same(first.Image, second.Image);
        }
    }

    // ----- how the natural size is learned -----

    /// <summary>
    ///     Proves that a picture that CanvasNet refuses for its size is asked for again at a fraction of it (the same drawing,
    ///     because the <c>viewBox</c> stays), that the natural size is the reduced size times the divisor, and that the
    ///     <c>scale</c> of the picture is applied to the natural size here and left out of the asks.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SizeLimitOfTheRenderer_IsAskedAgainAtAFraction()
    {
        // Arrange: a renderer that gives an SVG of 12000 by 600 only at a scale (it refuses the natural size)
        var asks = new List<(double? Scale, int Attributes)>();
        var library = new ImageLibrary(null, [], null, (_, _, options) =>
        {
            asks.Add((options.Scale, options.Attributes?.Count ?? 0));
            return options.Scale is { } scale
                ? new ViewerSvg(WideSvg(12000, 600), (int)Math.Round(12000 * scale), (int)Math.Round(600 * scale), "svg", [])
                : throw new ViewerException(ErrorCodes.SizeLimit, "too large");
        });

        // Act: no option, then a scale of one half written as an attribute
        var plain = Get(library, Inline("x", ".mmd"), 450, out var picture, out var problem);
        var scaled = Get(library, Inline("y", ".mmd", "scale=0.5"), 450, out var half, out var problem2);

        // Assert: the first ask is refused, the second is at half; the attribute is not given to the asks that have a scale
        Assert.True(plain, problem?.Message);
        Assert.True(scaled, problem2?.Message);
        Assert.Equal((12000, 600), (picture.PixelWidth, picture.PixelHeight));
        Assert.Equal((6000, 300), (half.PixelWidth, half.PixelHeight));
        Assert.Equal([(null, 0), (0.5, 0), (null, 1), (0.5, 0)], asks);
    }

    /// <summary>
    ///     Proves that a natural size beyond the sanity bound is the one refusal for size, and that it does not advise a smaller
    ///     width (the placed width has no effect on it).
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_NaturalSizeBeyondTheBound_IsRefusedWithoutAdviceOnTheWidth()
    {
        // Arrange
        var library = new ImageLibrary(null, [], null, (_, _, _) => new ViewerSvg(WideSvg(1000, 100), 20_000_000, 600, "svg", []));

        // Act
        var found = Get(library, Inline("x", ".mmd"), 450, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Contains("20000000", problem.Message, StringComparison.Ordinal);
        Assert.Contains("8000000", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("smaller width", problem.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("smaller scale", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that a renderer that refuses every size (the picture is larger than any fraction that is tried) gives the
    ///     same refusal, after asking at each fraction once, and that a scale that CanvasNet does not take is never asked for.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_RendererRefusesEverySize_IsTheSameRefusal()
    {
        // Arrange
        var scales = new List<double?>();
        var library = new ImageLibrary(null, [], null, (_, _, options) =>
        {
            scales.Add(options.Scale);
            throw new ViewerException(ErrorCodes.SizeLimit, "too large");
        });

        // Act
        var found = Get(library, Inline("x", ".mmd"), 450, out _, out var problem);

        // Assert: the natural size and then each of the ten divisors, none below the 0.001 that CanvasNet takes
        Assert.False(found);
        Assert.Equal(11, scales.Count);
        Assert.All(scales.Skip(1), scale => Assert.InRange(scale!.Value, 0.001, 0.5));
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, problem.Code);
        Assert.Contains("more than", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("smaller width", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that a picture of a sane natural size that no drawing and no surface limit touches (a small one) is asked
    ///     for once, as before.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_OrdinarySize_IsAskedForOnce()
    {
        // Arrange
        var asks = 0;
        var library = new ImageLibrary(null, [], null, (_, _, _) =>
        {
            asks++;
            return new ViewerSvg(WideSvg(300, 200), 300, 200, "svg", []);
        });

        // Act
        var found = Get(library, Inline("x", ".mmd"), 450, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal(1, asks);
        Assert.Equal((300, 200), (picture.PixelWidth, picture.PixelHeight));
    }

    /// <summary>
    ///     Proves that the pixel width limit has the same value whichever side is the one that is limited, for a wide, a
    ///     square, and a tall picture, and is never more than 8192 or the area of 16 million pixels.
    /// </summary>
    /// <param name="width">The natural width.</param>
    /// <param name="height">The natural height.</param>
    /// <param name="expected">The expected pixel width when the picture is placed 100 inches wide.</param>
    [Theory]
    [InlineData(12000, 600, 8192)]
    [InlineData(4000, 2000, 5657)]
    [InlineData(1000, 1000, 4000)]
    [InlineData(3870, 46446, 682)]
    [InlineData(10, 2000000, 1)]
    public void ImageLibrary_TargetWidth_WideAndTall_RespectsEveryLimit(int width, int height, int expected)
    {
        // Arrange
        var sample = new Picture(null, width, height, true, []);
        var style = Style with { MaxPixelWidth = 8192 };

        // Act
        var target = ImageLibrary.TargetWidth(sample, 100 * 72, style);

        // Assert
        Assert.Equal(expected, target);
        var targetHeight = Math.Max(1, Math.Round((double)target * height / width));
        Assert.True(targetHeight <= 8192 || target == 1);
    }
}
