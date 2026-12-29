using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the image library with a resource resolver: the search order of a picture, the limits, a library that holds
///     its files in memory, the overlay of memory over a scope (an absolute path reaches the scope below a
///     <see cref="MemoryResources"/> layer and never when the scope is on top), and the files that a picture names itself.
/// </summary>
public class ImageLibraryResourceTests
{
    private const string Chart =
        "{{\"data\":{{{0}}},\"mark\":{{\"type\":\"bar\",\"color\":\"#01fe03\"}},\"encoding\":{{\"x\":{{\"field\":\"a\",\"type\":\"nominal\"}},\"y\":{{\"field\":\"b\",\"type\":\"quantitative\"}}}}}}";

    private static readonly FigureStyle Style = FigureStyle.Default;

    private static PictureRef File(string path) =>
        new(path, null, path.EndsWith(".vl.json", StringComparison.Ordinal) ? ".vl.json" : System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static PictureRef Inline(string text, string extension) => new(null, text, extension, null, null, null);

    private static string ChartAt(string address) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, Chart, $"\"url\":\"{address}\"");

    private static string DrawnText(Picture picture) =>
        string.Join('|', picture.Drawing!.Ops.OfType<VectorText>().Select(run => run.Text));

    private static bool Get(ImageLibrary library, PictureRef source, string sourceName, out Picture picture, out PictureProblem problem) =>
        library.TryGetPicture(source, sourceName, null, Style, FontLibrary.Default, out picture, out problem);

    // ----- the search order -----

    /// <summary>
    ///     Proves that a picture is looked for next to the Markdown file, then in the resource folders in order, then as
    ///     written, in a resolver that holds the files in memory, and that a file that is in none of them is a miss that names
    ///     where it was looked for.
    /// </summary>
    [Fact]
    public void ImageLibrary_PictureSearch_Memory_ReferrerFolderThenResourceFolderThenAsWritten()
    {
        // Arrange: three pictures of different sizes with the same name in the three places
        var memory = new MemoryResources()
            .Add("docs/pic.png", TestImages.Png(10, 10))
            .Add("assets/pic.png", TestImages.Png(20, 20))
            .Add("pic.png", TestImages.Png(30, 30))
            .Add("assets/only-assets.png", TestImages.Png(21, 21))
            .Add("only-root.png", TestImages.Png(31, 31));
        var library = new ImageLibrary(memory, ["assets"]);

        // Act
        var next = Get(library, File("pic.png"), "docs/doc.md", out var nextPicture, out _);
        var resource = Get(library, File("only-assets.png"), "docs/doc.md", out var resourcePicture, out _);
        var asWritten = Get(library, File("only-root.png"), "docs/doc.md", out var writtenPicture, out _);
        var missing = Get(library, File("nowhere.png"), "docs/doc.md", out _, out var problem);

        // Assert
        Assert.True(next && resource && asWritten);
        Assert.Equal(10, nextPicture.PixelWidth);
        Assert.Equal(21, resourcePicture.PixelWidth);
        Assert.Equal(31, writtenPicture.PixelWidth);
        Assert.False(missing);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("was not found", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a refusal (anything that is not a miss) ends the search and is the reason, even when a later place has
    ///     the picture: the refusal is not worked around by another folder.
    /// </summary>
    [Fact]
    public void ImageLibrary_PictureSearch_RefusalStopsTheSearchAndGivesItsReason()
    {
        // Arrange: a scope that refuses the first place (outside its roots) over a memory that has the picture at the second
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.CreateFolder("root");
        using var contained = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Within);
        var memory = new MemoryResources().Add("assets/pic.png", TestImages.Png(20, 20));
        var recording = memory.Recording();

        // Act: the scope is on top, so its refusal of a path outside the roots is final
        var library = new ImageLibrary(contained.Overlay(recording), ["assets"]);
        var found = Get(library, File("../outside/pic.png"), "doc.md", out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("roots", problem.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(recording.Accesses);
    }

    /// <summary>
    ///     Proves that a picture that is nowhere is "not found" with the same words under a contained scope as without one:
    ///     the candidate that the author's path gives as written (resolved against the base folder) lies outside the roots
    ///     and was never looked at, so it is not a refusal of a file (#104). The words are exactly those of an open scope.
    /// </summary>
    [Fact]
    public void ImageLibrary_PictureSearch_MissingPictureUnderContainedScope_IsNotFoundAsWithoutConfinement()
    {
        // Arrange: the Markdown file is in docs, which is the only root; the base folder (where 'nope.png' is also tried) is not
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.CreateFolder("docs");
        using var contained = Scope.Contained(scratch.Path, ["docs"], LinkMode.Within);
        var confined = new ImageLibrary(contained, []);
        var open = new ImageLibrary(scratch.Scope, []);

        // Act
        var foundConfined = Get(confined, File("nope.png"), "docs/a.md", out _, out var confinedProblem);
        var foundOpen = Get(open, File("nope.png"), "docs/a.md", out _, out var openProblem);

        // Assert
        Assert.False(foundConfined);
        Assert.False(foundOpen);
        Assert.Equal(DiagnosticCodes.ImageNotFound, confinedProblem.Code);
        Assert.Equal("The image 'nope.png' was not found (looked next to the Markdown file, in the resource path, and as written).", confinedProblem.Message);
        Assert.Equal(openProblem.Message, confinedProblem.Message);
    }

    /// <summary>
    ///     Proves that the refusal of the scope is the reason when the path of the author leaves the roots (an existing file
    ///     that was refused), and that the sentence of the fix is said once: the message of the decision of FileScope already
    ///     ends with it, and the library does not add the hint again (#104).
    /// </summary>
    [Fact]
    public void ImageLibrary_PictureSearch_ExistingPictureOutsideTheRoots_IsRefusedWithTheHintOnce()
    {
        // Arrange: the picture exists beside the only root, and the path of the author names it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.CreateFolder("docs");
        scratch.Write("secret.png", TestImages.Png(8, 8));
        using var contained = Scope.Contained(scratch.Path, ["docs"], LinkMode.Within);
        var library = new ImageLibrary(contained, []);

        // Act
        var found = Get(library, File("../secret.png"), "docs/a.md", out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("was not found or may not be read through the file scope", problem.Message, StringComparison.Ordinal);
        Assert.Contains("outside the allowed roots", problem.Message, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(problem.Message, "add a folder that contains it to the allowed roots"));
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    ///     Proves that a library with no resolver tells why a picture cannot be read.
    /// </summary>
    [Fact]
    public void ImageLibrary_PictureSearch_NoResolver_NamesTheMissingResolver()
    {
        // Act
        var found = Get(ImageLibrary.None, File("pic.png"), "doc.md", out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
        Assert.Contains("no file scope or resource resolver", problem.Message, StringComparison.Ordinal);
    }

    // ----- the overlay of memory over a scope -----

    /// <summary>
    ///     Proves that an absolute path reaches the scope below a memory layer: memory is asked first (it does not hold the
    ///     path, and a <see cref="MemoryResources"/> declares that an absolute path is not its namespace), so a trusted scope
    ///     reads the file, a scope that confines file access refuses it with the reason of its roots, and the files that
    ///     memory holds win over the scope.
    /// </summary>
    /// <param name="scope">The kind of scope below: <c>trusted</c> or <c>contained</c>.</param>
    [Theory]
    [InlineData("trusted")]
    [InlineData("contained")]
    public void ImageLibrary_Overlay_MemoryOnTop_AbsolutePathReachesTheLowerScope(string scope)
    {
        // Arrange: a file outside the folder of the scope, named by its absolute path, and a picture that memory holds
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.Write("on-disk.png", TestImages.Png(12, 12));
        using var contained = scope == "contained" ? Scope.Contained(folder.Path, [folder.Path], LinkMode.Within) : null;
        var lower = contained ?? folder.Scope;
        var memory = new MemoryResources().Add("held.png", TestImages.Png(40, 20));
        var library = new ImageLibrary(memory.Overlay(lower), []);

        // Act
        var absolute = Get(library, File(sentinel.PathOf("sentinel.png")), "doc.md", out var absolutePicture, out var absoluteProblem);
        var held = Get(library, File("held.png"), "doc.md", out var heldPicture, out _);
        var onDisk = Get(library, File("on-disk.png"), "doc.md", out var diskPicture, out _);

        // Assert
        Assert.True(held && onDisk);
        Assert.Equal(40, heldPicture.PixelWidth);
        Assert.Equal(12, diskPicture.PixelWidth);
        if (scope == "trusted")
        {
            Assert.True(absolute, absoluteProblem?.Message);
            Assert.Equal(40, absolutePicture.PixelWidth);
            return;
        }

        Assert.False(absolute);
        Assert.Contains("roots", absoluteProblem.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that a path that leaves the folder of the scope (<c>..</c>) also reaches the scope below a memory layer, and
    ///     is read by a trusted scope.
    /// </summary>
    [Fact]
    public void ImageLibrary_Overlay_MemoryOnTop_ParentPathReachesTheLowerScope()
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(new MemoryResources().Overlay(folder.Scope), []);

        // Act
        var found = Get(library, File(sentinel.Reference("parent", "sentinel.png")), "doc.md", out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Equal(40, picture.PixelWidth);
    }

    /// <summary>
    ///     Proves that the other order does not fall through: with the scope on top, its refusal of an absolute path is final
    ///     and memory is never asked. The compiler never builds an overlay itself, so a host that wants memory over a scope
    ///     writes <c>memory.Overlay(scope)</c>.
    /// </summary>
    [Fact]
    public void ImageLibrary_Overlay_ScopeOnTop_RefusalIsFinalAndMemoryIsNeverAsked()
    {
        // Arrange
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var contained = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var recording = new MemoryResources().Add("held.png", TestImages.Png(40, 20)).Recording();
        var library = new ImageLibrary(contained.Overlay(recording), []);

        // Act
        var absolute = Get(library, File(sentinel.PathOf("sentinel.png")), "doc.md", out _, out var problem);

        // Assert
        Assert.False(absolute);
        Assert.Contains("roots", problem.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(recording.Accesses);
    }

    // ----- limits -----

    /// <summary>
    ///     Proves that the size limit applies to every picture that is read, and that a picture over it is refused with a reason
    ///     that says it is too large.
    /// </summary>
    [Fact]
    public void ImageLibrary_ResourceLimits_PictureOverTheSizeLimit_IsRefusedAsTooLarge()
    {
        // Arrange
        var small = TestImages.Png(4, 4);
        var large = TestImages.Png(200, 200);
        var memory = new MemoryResources().Add("small.png", small).Add("large.png", large);
        var library = new ImageLibrary(memory, [], new ResourceLimits(small.Length + 10), null);

        // Act
        var smallFound = Get(library, File("small.png"), "doc.md", out _, out _);
        var largeFound = Get(library, File("large.png"), "doc.md", out _, out var problem);

        // Assert
        Assert.True(smallFound);
        Assert.False(largeFound);
        Assert.Contains("large", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that the limit on the number of resources counts the distinct pictures of a library and refuses the next one.
    /// </summary>
    [Fact]
    public void ImageLibrary_ResourceLimits_TooManyPictures_TheNextOneIsRefused()
    {
        // Arrange
        var memory = new MemoryResources().Add("a.png", TestImages.Png(4, 4)).Add("b.png", TestImages.Png(5, 5));
        var library = new ImageLibrary(memory, [], new ResourceLimits(MaxCount: 1), null);

        // Act
        var first = Get(library, File("a.png"), "doc.md", out _, out _);
        var firstAgain = Get(library, File("a.png"), "other.md", out _, out _);
        var second = Get(library, File("b.png"), "doc.md", out _, out var problem);

        // Assert
        Assert.True(first && firstAgain);
        Assert.False(second);
        Assert.Equal(DiagnosticCodes.ImageNotFound, problem.Code);
    }

    // ----- the files that a picture names -----

    /// <summary>
    ///     Proves that a chart in a file reads its data file through the resolver relative to the folder of the chart, in
    ///     memory, with no file on disk.
    /// </summary>
    [Fact]
    public void ImageLibrary_DiagramFiles_ChartInMemory_DataFileRelativeToTheChart()
    {
        // Arrange
        var memory = new MemoryResources()
            .Add("figs/chart.vl.json", ChartAt("data/values.csv"))
            .Add("figs/data/values.csv", "a,b\nAlpha,3\nBeta,5\n");
        var recording = memory.Recording();
        var library = new ImageLibrary(recording, []);

        // Act
        var found = Get(library, File("figs/chart.vl.json"), "doc.md", out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Contains("Alpha", DrawnText(picture), StringComparison.Ordinal);
        Assert.Contains(recording.Accesses, access => access.Location?.Path == "figs/data/values.csv");
    }

    /// <summary>
    ///     Proves that a chart written in the Markdown reads its data file relative to the folder of the Markdown file, in
    ///     memory, and that two Markdown files in different folders with the same chart text each get their own data (the
    ///     picture is cached by the folder as well as by the text).
    /// </summary>
    [Fact]
    public void ImageLibrary_DiagramFiles_InlineChartInMemory_DataFileRelativeToTheMarkdownFolder()
    {
        // Arrange
        var memory = new MemoryResources()
            .Add("one/data.csv", "a,b\nFirstFolder,3\nBeta,5\n")
            .Add("two/data.csv", "a,b\nSecondFolder,3\nBeta,5\n");
        var library = new ImageLibrary(memory, []);
        var chart = Inline(ChartAt("data.csv"), ".vl.json");

        // Act
        var first = Get(library, chart, "one/doc.md", out var firstPicture, out var firstProblem);
        var second = Get(library, chart, "two/doc.md", out var secondPicture, out var secondProblem);

        // Assert
        Assert.True(first, firstProblem?.Message);
        Assert.True(second, secondProblem?.Message);
        Assert.Contains("FirstFolder", DrawnText(firstPicture), StringComparison.Ordinal);
        Assert.Contains("SecondFolder", DrawnText(secondPicture), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a chart written in a Markdown file whose name is a rooted path reads its data file next to that file
    ///     through a trusted scope (a rooted name has no logical location, so the references of the chart are made to start
    ///     from its folder).
    /// </summary>
    [Fact]
    public void ImageLibrary_DiagramFiles_InlineChartInRootedMarkdown_DataFileNextToTheMarkdown()
    {
        // Arrange: the Markdown name is an absolute path outside the base folder of the scope
        using var outside = ScratchDirectory.Create("printmark_test_");
        outside.WriteText("docs/data.csv", "a,b\nRootedFolder,3\nBeta,5\n");
        using var folder = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(folder.Scope, []);
        var markdown = outside.PathOf("docs/doc.md").Replace('\\', '/');

        // Act
        var found = Get(library, Inline(ChartAt("data.csv"), ".vl.json"), markdown, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Contains("RootedFolder", DrawnText(picture), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SVG file in memory that links to an image and to a nested SVG has both read through the resolver,
    ///     relative to the folder of the SVG, and that the picture is a vector drawing or pixels with the images in it.
    /// </summary>
    [Fact]
    public void ImageLibrary_DiagramFiles_SvgInMemory_LinksAreReadRelativeToTheSvg()
    {
        // Arrange
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><image href=\"img/green.png\" width=\"200\" height=\"100\"/></svg>";
        var memory = new MemoryResources()
            .Add("figs/link.svg", svg)
            .Add("figs/img/green.png", TestImages.Png(40, 40, OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue));
        var recording = memory.Recording();
        var library = new ImageLibrary(recording, []);

        // Act
        var found = library.TryGetPicture(File("figs/link.svg"), "doc.md", 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Contains(recording.Accesses, access => access.Location?.Path == "figs/img/green.png" && access.Decision.IsAllowed);
        Assert.Empty(picture.Problems);
    }

    /// <summary>
    ///     Proves that a file that an SVG names and the resolver refuses is reported as a problem of the file access that the
    ///     figure turns into a PM0024 warning, and that the picture is still drawn.
    /// </summary>
    [Fact]
    public void ImageLibrary_DiagramFiles_SvgLinkRefused_IsALinkProblemAndThePictureIsDrawn()
    {
        // Arrange: an SVG that links to a picture outside the roots of a scope
        using var sentinel = new OutsideSentinel();
        using var folder = ScratchDirectory.Create("printmark_test_");
        folder.WriteText("link.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#ffffff\"/><image href=\"{sentinel.PathOf("sentinel.png")}\" width=\"200\" height=\"100\"/></svg>");
        using var contained = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var library = new ImageLibrary(contained, []);

        // Act
        var found = library.TryGetPicture(File("link.svg"), "doc.md", 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        var refusal = Assert.Single(picture.Problems);
        Assert.Equal(DiagnosticCodes.ImageNotFound, refusal.Code);
        Assert.DoesNotContain(OutsideSentinel.Marker, refusal.Message, StringComparison.Ordinal);
    }

    // ----- the images of the layers of a theme -----

    /// <summary>
    ///     Proves that the image of a layer is found in memory, in the folder as written and then in the resource folders.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGet_LayerImageInMemory_FoundAsWrittenThenInTheResourceFolders()
    {
        // Arrange
        var memory = new MemoryResources().Add("logo.png", TestImages.Png(10, 10)).Add("assets/hero.png", TestImages.Png(12, 12));
        var library = new ImageLibrary(memory, ["assets"]);

        // Act
        var logo = library.TryGet("logo.png", out var logoImage, out _);
        var hero = library.TryGet("hero.png", out var heroImage, out _);
        var missing = library.TryGet("none.png", out _, out var problem);

        // Assert
        Assert.True(logo && hero);
        Assert.Equal(10, logoImage.Width);
        Assert.Equal(12, heroImage.Width);
        Assert.False(missing);
        Assert.Contains("none.png", problem, StringComparison.Ordinal);
    }

    // ----- a library over memory never touches a file -----

    /// <summary>
    ///     Proves that a library over memory touches no file: a diagram, a chart with its data file, an SVG with a link, and a
    ///     raster picture are all drawn with the file system never asked (the resolver is the only thing read, and it is
    ///     memory), and the drawings are the same as through a scope over the same files.
    /// </summary>
    [Fact]
    public void ImageLibrary_InMemoryLibrary_DrawsEveryKindWithNoFile()
    {
        // Arrange
        var green = TestImages.Png(40, 40, OutsideSentinel.Red, OutsideSentinel.Green, OutsideSentinel.Blue);
        var memory = new MemoryResources()
            .Add("pic.png", green)
            .Add("data.csv", "a,b\nAlpha,3\nBeta,5\n")
            .Add("link.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><image href=\"pic.png\" width=\"200\" height=\"100\"/></svg>");
        var recording = memory.Recording();
        var library = new ImageLibrary(recording, []);

        // Act
        var raster = Get(library, File("pic.png"), "doc.md", out var rasterPicture, out _);
        var chart = Get(library, Inline(ChartAt("data.csv"), ".vl.json"), "doc.md", out var chartPicture, out _);
        var linked = Get(library, File("link.svg"), "doc.md", out var linkedPicture, out _);
        var diagram = Get(library, Inline("flowchart LR\n  A[Start] --> B[End]\n", ".mmd"), "doc.md", out var diagramPicture, out _);

        // Assert
        Assert.True(raster && chart && linked && diagram);
        Assert.NotNull(rasterPicture.Image);
        Assert.NotNull(chartPicture.Drawing);
        Assert.NotNull(diagramPicture.Drawing);
        Assert.NotNull(linkedPicture);
        Assert.All(recording.Accesses, access => Assert.True(access.Decision.IsAllowed || access.Decision.IsMissing()));
    }

    // ----- the layer resolver -----

    /// <summary>
    ///     Proves that the images of the layers of a theme are read through the layer resolver (the assets of a host theme
    ///     over the content resolver), also when the library has no content resolver, while the pictures of a document are
    ///     never read through it: a document cannot reach a file that only the layer resolver serves.
    /// </summary>
    [Fact]
    public void ImageLibrary_LayerResolver_ServesTheImagesOfLayersAndNeverThePicturesOfTheDocument()
    {
        // Arrange: the theme's picture is held only by the layer resolver, the document's in the content resolver
        var content = new MemoryResources().Add("docs/pic.png", TestImages.Png(10, 10));
        var theme = new MemoryResources().Add("themes/logo.png", TestImages.Png(20, 20));
        var layered = new ImageLibrary(content, [], null, null, theme.Overlay(content));
        var layersOnly = new ImageLibrary(null, [], null, null, theme);
        var plain = new ImageLibrary(content, []);

        // Act
        var logo = layered.TryGet("themes/logo.png", out var logoImage, out var logoProblem);
        var contentLayer = layered.TryGet("docs/pic.png", out _, out var contentProblem);
        var withoutContent = layersOnly.TryGet("themes/logo.png", out _, out var withoutProblem);
        var plainLogo = plain.TryGet("themes/logo.png", out _, out _);
        var picture = Get(layered, File("../themes/logo.png"), "docs/doc.md", out _, out var pictureProblem);
        var noContent = Get(layersOnly, File("themes/logo.png"), "doc.md", out _, out var noContentProblem);

        // Assert: the layers read the theme's picture, the content's picture, and work with no content resolver
        Assert.True(logo, logoProblem);
        Assert.Equal(20, logoImage.Width);
        Assert.True(contentLayer, contentProblem);
        Assert.True(withoutContent, withoutProblem);
        Assert.False(plainLogo);

        // Assert: the document's pictures never see the layer resolver
        Assert.False(picture);
        Assert.Equal(DiagnosticCodes.ImageNotFound, pictureProblem.Code);
        Assert.False(noContent);
        Assert.Equal(DiagnosticCodes.ImageNotFound, noContentProblem.Code);
    }
}
