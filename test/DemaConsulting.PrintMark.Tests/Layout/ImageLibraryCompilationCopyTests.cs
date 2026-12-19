using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the library that a compilation of a loaded project gets from the library of the project: it starts with the
///     images of the layers that were read when the project was loaded, keeps everything else apart from the library of the
///     project and from every other compilation, and so may be used by many threads at once, each with its own.
/// </summary>
public class ImageLibraryCompilationCopyTests
{
    private static readonly FigureStyle Style = FigureStyle.Default;

    private static PictureRef File(string path) =>
        new(path, null, System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    /// <summary>
    ///     Proves that the library of a compilation has the layer images that the library of the project read when the
    ///     project was loaded (and the reason that one could not be used) without reading the files again, and that what a
    ///     compilation reads for a figure is neither in the library of the project nor in the library of another compilation.
    /// </summary>
    [Fact]
    public void ImageLibrary_ForCompilation_StartsWithTheLayerImagesAndKeepsFiguresApart()
    {
        // Arrange: a library of a project that read a layer image and found another missing, counting every read of a file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("logo.png", TestImages.Png(10, 10));
        scratch.Write("figure.png", TestImages.Png(40, 20));
        var reads = 0;
        var library = new ImageLibrary(
            scratch.Scope,
            [],
            (string path, out byte[]? content, out PathDecision decision) =>
            {
                Interlocked.Increment(ref reads);
                return scratch.Scope.TryReadAllBytes(path, out content, out decision);
            });
        Assert.True(library.TryGet("logo.png", out _, out _));
        Assert.False(library.TryGet("missing.png", out _, out var missingReason));
        var readsAtLoad = reads;

        // Act
        var first = library.ForCompilation();
        var second = library.ForCompilation();
        var layerFound = first.TryGet("logo.png", out var layerImage, out _);
        var missingFound = first.TryGet("missing.png", out _, out var missingAgain);
        var readsAfterLayers = reads;
        var figureInFirst = first.TryGetPicture(File("figure.png"), "doc.md", null, Style, FontLibrary.Default, out var firstPicture, out _);
        var readsAfterFirstFigure = reads;
        var figureInFirstAgain = first.TryGetPicture(File("figure.png"), "doc.md", null, Style, FontLibrary.Default, out var firstAgain, out _);
        var readsAfterCached = reads;
        var figureInSecond = second.TryGetPicture(File("figure.png"), "doc.md", null, Style, FontLibrary.Default, out var secondPicture, out _);
        var readsAfterSecond = reads;
        var figureInProject = library.TryGetPicture(File("figure.png"), "doc.md", null, Style, FontLibrary.Default, out _, out _);

        // Assert: the layer images came with the copy (no read), the figure was read by each library that was asked for it, once
        Assert.True(layerFound);
        Assert.NotNull(layerImage);
        Assert.False(missingFound);
        Assert.Equal(missingReason, missingAgain);
        Assert.Equal(readsAtLoad, readsAfterLayers);
        Assert.True(figureInFirst && figureInFirstAgain && figureInSecond && figureInProject);
        Assert.Equal(readsAfterLayers + 1, readsAfterFirstFigure);
        Assert.Equal(readsAfterFirstFigure, readsAfterCached);
        Assert.Same(firstPicture, firstAgain);
        Assert.Equal(readsAfterCached + 1, readsAfterSecond);
        Assert.NotSame(firstPicture, secondPicture);
        Assert.Equal((firstPicture.PixelWidth, firstPicture.PixelHeight), (secondPicture.PixelWidth, secondPicture.PixelHeight));
        Assert.Equal(readsAfterSecond + 1, reads);
    }

    /// <summary>
    ///     Proves that many threads can each use a library of their own from one library of a project at the same time, with
    ///     figures that are pictures, vector drawings, and pixels, and that every one of them gets the same pictures, with no
    ///     exception.
    /// </summary>
    [Fact]
    public void ImageLibrary_ForCompilation_ManyThreadsEachWithItsOwnLibrary_GetTheSamePictures()
    {
        // Arrange: a trusted scope (diagrams are exported as vectors), and the files
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.Write("logo.png", TestImages.Png(10, 10));
        scratch.Write("figure.png", TestImages.Png(40, 20));
        scratch.WriteText("shapes.svg", FigureWorkspace.Svg);
        scratch.WriteText("gradient.svg", FigureWorkspace.GradientSvg);
        var library = new ImageLibrary(scratch.Scope, []);
        Assert.True(library.TryGet("logo.png", out _, out _));
        var diagram = new PictureRef(null, "flowchart LR\n  A[Start] --> B{Check}\n", ".mmd", null, null, null);
        var sources = new[] { File("figure.png"), File("shapes.svg"), File("gradient.svg"), diagram };

        // Act
        var outcomes = new (bool Found, int Width, int Height, bool Drawing)[32][];
        Parallel.For(
            0,
            outcomes.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 16 },
            i =>
            {
                var own = library.ForCompilation();
                outcomes[i] = [.. sources.Select(source =>
                {
                    var found = own.TryGetPicture(source, "doc.md", 200, Style, FontLibrary.Default, out var picture, out _);
                    return (found, found ? picture.PixelWidth : 0, found ? picture.PixelHeight : 0, found && picture.Drawing is not null);
                })];
            });

        // Assert: every thread got the same four pictures, each of which is there, and the vector sources are drawings
        Assert.All(outcomes, outcome => Assert.Equal(outcomes[0], outcome));
        Assert.All(outcomes[0], outcome => Assert.True(outcome.Found));
        Assert.Equal([false, true, false, true], outcomes[0].Select(outcome => outcome.Drawing));
    }
}
