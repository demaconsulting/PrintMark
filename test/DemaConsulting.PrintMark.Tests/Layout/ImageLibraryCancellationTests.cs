using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the cancellation of the image library: the token reaches CanvasNet through the options of every render, a
///     cancelled render is an <see cref="OperationCanceledException"/> and never a problem of the picture, the library checks
///     the token between two pictures and two layer images, and an aborted attempt leaves nothing in the caches.
/// </summary>
public class ImageLibraryCancellationTests
{
    private const string Flowchart = "flowchart LR\n  A[Start] --> B{Check}\n  B -->|yes| C(Done)\n";

    private const string Sequence = "sequenceDiagram\n  A->>B: Hi\n  B-->>A: Hello\n";

    private static readonly FigureStyle Style = FigureStyle.Default;

    private static PictureRef Text(string text, string extension) => new(null, text, extension, null, null, null);

    /// <summary>
    ///     Proves that a render that CanvasNet stops because the token is cancelled (a real Mermaid diagram through the real
    ///     CanvasNet, with the token cancelled just before it is drawn) ends the call with an
    ///     <see cref="OperationCanceledException"/> and is not turned into a problem of the diagram (no PM0026), which a
    ///     catch for the failures of the renderer would do.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_CancelledInsideCanvasNet_ThrowsAndIsNotAProblem()
    {
        // Arrange: a renderer that cancels and then lets the real CanvasNet draw with the options that the library made
        using var source = new CancellationTokenSource();
        var library = new ImageLibrary(null, [], null, (content, location, options) =>
        {
            source.Cancel();
            return PictureRenderer.Vector(content, location, options);
        })
        {
            Cancellation = source.Token
        };

        // Act / Assert: the cancellation passes out of the library as it is
        Assert.ThrowsAny<OperationCanceledException>(() => library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out _, out _));
    }

    /// <summary>
    ///     Proves that the token of the library is the token in the options of every render that CanvasNet is given (so that it
    ///     can stop inside a long render), and that the library checks it between two pictures: after the first diagram cancels
    ///     the token, the second is not drawn and the renderer ran once.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_CancelledBetweenDiagrams_DrawsNoMoreAndHandsTheTokenToTheRenderer()
    {
        // Arrange: a renderer that records the token it is given, draws, and cancels after the first diagram
        using var source = new CancellationTokenSource();
        var tokens = new List<CancellationToken>();
        var library = new ImageLibrary(null, [], null, (content, location, options) =>
        {
            tokens.Add(options.CancellationToken);
            var svg = PictureRenderer.Vector(content, location, options);
            source.Cancel();
            return svg;
        })
        {
            Cancellation = source.Token
        };

        // Act: the first diagram is drawn, the second is refused
        var first = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);
        Assert.ThrowsAny<OperationCanceledException>(() => library.TryGetPicture(Text(Sequence, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out _, out _));

        // Assert: the first was a drawing, CanvasNet had the token of the library, and the renderer did not run for the second
        Assert.True(first, problem?.Message);
        Assert.NotNull(picture);
        Assert.Equal([source.Token], tokens);
    }

    /// <summary>
    ///     Proves that nothing is remembered from an attempt that was cancelled while it drew: the same diagram, asked for again
    ///     with a live token, is drawn (the renderer ran again) rather than answered with a problem or a picture of the aborted
    ///     attempt.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_AfterACancelledDraw_DrawsAgainAndCachesNothingOfTheAbortedAttempt()
    {
        // Arrange: a renderer that is cancelled in its first call (as CanvasNet is, from inside) and works afterwards
        var calls = 0;
        var library = new ImageLibrary(null, [], null, (content, location, options) =>
        {
            calls++;
            return calls == 1 ? throw new OperationCanceledException() : PictureRenderer.Vector(content, location, options);
        });

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out _, out _));
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.Equal(2, calls);
    }

    /// <summary>
    ///     Proves that a library whose token is cancelled reads no file for a layer image and answers with an
    ///     <see cref="OperationCanceledException"/>, not with the reason that the image cannot be used.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGet_CancelledToken_ThrowsWithoutReadingAFile()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(new MemoryResources(), source);
        source.Cancel();
        var library = new ImageLibrary(resolver, []) { Cancellation = source.Token };

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => library.TryGet("logo.png", out _, out _));
        Assert.Empty(resolver.Opened);
    }

    /// <summary>
    ///     Proves that the library of a compilation that is made from the library of a project has the token of that
    ///     compilation: a cancelled token makes it refuse a picture, while the library of the project is not affected.
    /// </summary>
    [Fact]
    public void ImageLibrary_ForCompilation_TakesTheTokenOfTheCompilation()
    {
        // Arrange
        var project = new ImageLibrary(null, []);
        using var source = new CancellationTokenSource();
        source.Cancel();
        var copy = project.ForCompilation(source.Token);

        // Act / Assert: the copy refuses, the library of the project still draws
        Assert.ThrowsAny<OperationCanceledException>(() => copy.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out _, out _));
        Assert.True(project.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out _, out _));
    }

    /// <summary>
    ///     Proves that the options of every render carry the token of the request, which is how CanvasNet is told to stop.
    /// </summary>
    [Fact]
    public void PictureRenderer_Options_CarryTheTokenOfTheRequest()
    {
        // Arrange
        using var source = new CancellationTokenSource();

        // Act
        var options = PictureRenderer.Options(new PictureRequest(NoResources.Instance, null, null, 1, source.Token), 0);

        // Assert
        Assert.Equal(source.Token, options.CancellationToken);
    }

    /// <summary>
    ///     Proves that a TeX equation that is drawn with a cancelled token is an <see cref="OperationCanceledException"/> (not
    ///     a problem of the equation, with the TeX written in its place) and that nothing is kept for it: a renderer with a
    ///     live token draws the same equation.
    /// </summary>
    [Fact]
    public void MathRenderer_Render_CancelledToken_ThrowsAndIsNotAProblemOfTheEquation()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        source.Cancel();
        var cancelled = new MathRenderer(FontLibrary.Default, source.Token);
        var live = new MathRenderer(FontLibrary.Default, TestContext.Current.CancellationToken);

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => cancelled.Render("\\frac{a}{b}", false, 11, new Rgb(0, 0, 0)));
        Assert.True(live.Render("\\frac{a}{b}", false, 11, new Rgb(0, 0, 0)).IsDrawn);
    }

    /// <summary>
    ///     Makes an SVG that draws one embedded PNG (as a data address), the way a diagram tool or a hand-written SVG embeds a
    ///     picture.
    /// </summary>
    /// <param name="png">The bytes of the PNG file.</param>
    /// <returns>The text of the SVG.</returns>
    private static string EmbeddedImageSvg(byte[] png) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\" viewBox=\"0 0 40 20\"><image href=\"data:image/png;base64,{Convert.ToBase64String(png)}\" x=\"0\" y=\"0\" width=\"40\" height=\"20\"/></svg>";

    /// <summary>
    ///     Makes a PNG that the PDF library cannot embed as it is, so that CanvasNet decodes its pixels (the work that observes the
    ///     token).
    /// </summary>
    /// <param name="kind">Which kind: <c>alpha</c> (an alpha channel) or <c>interlaced</c> (Adam7).</param>
    /// <returns>The bytes of the file.</returns>
    private static byte[] PixelDecodedPng(string kind) =>
        kind == "alpha" ? TestImages.PngWithAlpha(40, 20) : TestImages.PngInterlaced(40, 20);

    /// <summary>
    ///     Proves that the token of the compilation reaches the decoding of an image that an SVG embeds: the SVG is drawn by the
    ///     renderer, the token is cancelled just after it returns (before the translator reaches the embedded PNG), and the call
    ///     ends with an <see cref="OperationCanceledException"/> in the decoding of the pixels (a token that was dropped there
    ///     would let the image decode and the picture be drawn), not with a reason that the SVG cannot be drawn as vectors. The
    ///     same SVG is drawn as a vector drawing with the image when the token is not cancelled.
    /// </summary>
    /// <param name="kind">The kind of PNG that is embedded.</param>
    [Theory]
    [InlineData("alpha")]
    [InlineData("interlaced")]
    public void ImageLibrary_TryGetPicture_CancelledBeforeAnEmbeddedImageIsDecoded_ThrowsInsteadOfDrawing(string kind)
    {
        // Arrange: the SVG with the embedded PNG, a library that draws it as it is (the control), and a library whose renderer
        // cancels the token after the SVG text is made, which is the moment before the translator decodes the image
        var svg = EmbeddedImageSvg(PixelDecodedPng(kind));
        var control = new ImageLibrary(null, []);
        using var source = new CancellationTokenSource();
        var renders = 0;
        var library = new ImageLibrary(null, [], null, (content, location, options) =>
        {
            renders++;
            var rendered = PictureRenderer.Vector(content, location, options);
            source.Cancel();
            return rendered;
        })
        {
            Cancellation = source.Token
        };

        // Act
        var drawn = control.TryGetPicture(Text(svg, ".svg"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);
        var thrown = Record.Exception(() => library.TryGetPicture(Text(svg, ".svg"), "doc.md", null, Style, FontLibrary.Default, out _, out _));

        // Assert: the control is a drawing that holds the decoded image; the cancelled one threw after one render, as a cancellation
        Assert.True(drawn, problem?.Message);
        Assert.Contains(picture.Drawing!.Ops, operation => operation is VectorImage);
        Assert.IsAssignableFrom<OperationCanceledException>(thrown);
        Assert.Equal(1, renders);
    }

    /// <summary>
    ///     Proves that the decoding of a PNG that an SVG embeds is cancelled by the token that it is given, and is decoded when
    ///     the token is not cancelled: the cancellation is an <see cref="OperationCanceledException"/>, never the reason that the
    ///     image cannot be used.
    /// </summary>
    [Fact]
    public void ImageLibrary_DecodeEmbedded_CancelledToken_ThrowsWhereALiveTokenDecodes()
    {
        // Arrange
        var png = TestImages.PngWithAlpha(40, 20);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act
        var decoded = ImageLibrary.DecodeEmbedded(png, ".png", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(decoded.Image);
        Assert.ThrowsAny<OperationCanceledException>(() => ImageLibrary.DecodeEmbedded(png, ".png", source.Token));
    }
}
