using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the pictures whose SVG has a filter on an element, with the real CanvasNet: the picture is a drawing that holds
///     the element as an image (not pixels as a whole), the element is drawn at the resolution the translator asks for with a
///     transparent background, the note says what was drawn as pixels, the rasterizer reads no file, and a filter that cannot be
///     drawn for the element still makes the whole picture pixels with the reason.
/// </summary>
public class ImageLibraryElementRasterTests
{
    private const string IssueFile = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"80\" viewBox=\"0 0 240 80\"><defs><filter id=\"s\"><feDropShadow dx=\"3\" dy=\"3\" stdDeviation=\"2\"/></filter></defs><rect x=\"20\" y=\"10\" width=\"160\" height=\"50\" rx=\"8\" fill=\"#eef\" stroke=\"#336\" filter=\"url(#s)\"/></svg>";

    private static PictureRef File(string path) =>
        new(path, null, System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static bool Get(ImageLibrary library, PictureRef source, out Picture picture, out PictureProblem problem) =>
        library.TryGetPicture(source, "doc.md", null, FigureStyle.Default, FontLibrary.Default, out picture, out problem);

    private static ImageLibrary Library(string svg, out Func<IReadOnlyList<ResourceAccess>> accesses)
    {
        var memory = new MemoryResources().Add("img.svg", Encoding.UTF8.GetBytes(svg));
        var recording = memory.Recording();
        accesses = () => recording.Accesses;
        return new ImageLibrary(recording, [], null, null);
    }

    /// <summary>
    ///     Proves that the file of the issue (a drop shadow on a rectangle) is a drawing with one image that has the size of the
    ///     filter region at four times the resolution of the picture (192 by 60 units, 768 by 240 pixels), placed over that region,
    ///     with no fallback reason, and one note that names the element.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_FilterOnAShape_DrawingWithTheElementAsAnImage()
    {
        // Arrange
        var library = Library(IssueFile, out _);

        // Act
        var found = Get(library, File("img.svg"), out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Null(picture.FallbackReason);
        Assert.Null(picture.Image);
        Assert.NotNull(picture.Drawing);
        var op = Assert.IsType<VectorImage>(Assert.Single(picture.Drawing.Ops));
        Assert.Equal((768, 240), (op.Image.Width, op.Image.Height));
        Assert.Equal([192.0, 0, 0, 60.0, 4.0, 5.0], [op.A, op.B, op.C, op.D, op.E, op.F]);
        var note = Assert.Single(picture.Notes);
        Assert.Contains("'rect'", note, StringComparison.Ordinal);
        Assert.Contains("768 x 240", note, StringComparison.Ordinal);
        Assert.Contains("for that element only", note, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the rest of the picture stays a vector drawing around the image: shapes before it and after it are paths,
    ///     the text is text, and only the filtered element is pixels.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_FilterOnAShape_RestOfThePictureStaysVector()
    {
        // Arrange
        var svg = IssueFile.Replace("<rect x=\"20\"", "<rect width=\"240\" height=\"80\" fill=\"#fff\"/><rect x=\"20\"", StringComparison.Ordinal)
            .Replace("</svg>", "<text x=\"20\" y=\"75\" font-size=\"10\">After</text></svg>", StringComparison.Ordinal);
        var library = Library(svg, out _);

        // Act
        var found = Get(library, File("img.svg"), out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal(["VectorPath", "VectorImage", "VectorText"], picture.Drawing!.Ops.Select(op => op.GetType().Name));
    }

    /// <summary>
    ///     Proves that the element is drawn with a transparent background (the picture behind it shows around the shadow): the
    ///     image has an alpha channel, so the PDF file carries it with a soft mask.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_FilterOnAShape_ImageHasAnAlphaChannel()
    {
        // Arrange
        var library = Library(IssueFile, out _);

        // Act
        Get(library, File("img.svg"), out var picture, out _);

        // Assert
        var op = Assert.IsType<VectorImage>(Assert.Single(picture.Drawing!.Ops));
        Assert.True(op.Image.HasAlpha, "The element must be drawn with a transparent background.");
    }

    /// <summary>
    ///     Proves that drawing the element reads no file: the resolver is asked for the SVG file of the picture and nothing else.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_FilterOnAShape_ReadsNoFileBeyondThePicture()
    {
        // Arrange
        var library = Library(IssueFile, out var accesses);

        // Act
        Get(library, File("img.svg"), out _, out _);

        // Assert
        Assert.All(accesses(), access => Assert.EndsWith("img.svg", access.Reference, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a filter that the translator cannot draw for an element (a filter that is not defined) still makes the
    ///     whole picture pixels with the reason, and that the elements drawn as pixels before it leave no note behind.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_FilterThatCannotBeDrawn_WholePictureIsPixelsAndNoNoteOfTheElementsBefore()
    {
        // Arrange: the good element comes first, the one with the filter that is not defined after it
        var svg = IssueFile.Replace("</svg>", "<rect width=\"9\" height=\"9\" filter=\"url(#nope)\"/></svg>", StringComparison.Ordinal);
        var library = new ImageLibrary(new MemoryResources().Add("img.svg", Encoding.UTF8.GetBytes(svg)), [], null, null);

        // Act
        var found = library.TryGetPicture(File("img.svg"), "doc.md", 450, FigureStyle.Default, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Image);
        Assert.Null(picture.Drawing);
        Assert.Contains("does not define", picture.FallbackReason, StringComparison.Ordinal);
        Assert.DoesNotContain(picture.Notes, note => note.Contains("for that element only", StringComparison.Ordinal));
    }
}
