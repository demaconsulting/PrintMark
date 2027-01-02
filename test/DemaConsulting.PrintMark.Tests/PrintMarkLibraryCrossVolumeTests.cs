using System.Text.RegularExpressions;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System-level tests of a document on another volume than the base folder of the file scope (on Windows, another
///     drive), which FileScope 0.4.1 resolves through the scope as an anchored location: the include and the picture of the
///     document, found next to it, must render. The other volume is a <c>subst</c> drive, so the tests skip where that is not
///     available (they do not run on Linux and macOS, where every path has a location below the base folder).
/// </summary>
public class PrintMarkLibraryCrossVolumeTests
{
    /// <summary>
    ///     The Markdown of the document: an include, two pictures, and a chart whose data is a file next to it.
    /// </summary>
    private const string Document = "# Guide\n\n```text {include=\"inc.txt\"}\n```\n\n![A red square](pic.png)\n\n![A badge](sub/badge.svg)\n\n```vega-lite {caption=\"The chart\"}\n{\"data\":{\"url\":\"values.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    /// <summary>
    ///     Writes the files of the document into the folder that the other volume will show.
    /// </summary>
    /// <param name="volume">The scratch folder that holds the files.</param>
    private static void WriteFiles(ScratchDirectory volume)
    {
        volume.WriteText("docs/a.md", Document);
        volume.WriteText("docs/inc.txt", "Included on another volume\n");
        volume.WriteText("docs/values.csv", "a,b\nAlphaItem,3\nBetaItem,5\n");
        volume.WriteText("docs/sub/badge.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\" viewBox=\"0 0 40 20\"><rect width=\"40\" height=\"20\" fill=\"#336699\"/></svg>");
        File.WriteAllBytes(volume.PathOf("docs/pic.png"), TestImages.Png(40, 40));
    }

    /// <summary>
    ///     Proves that a document read through a scope whose base folder is on another volume renders its include and its
    ///     pictures, with no diagnostic that the include or a picture is refused or missing.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossVolume_DocumentOnAnotherVolume_RendersIncludeAndImages()
    {
        // Arrange: the document and what it names are on one volume, and the base folder of the scope is on another
        using var disk = ScratchDirectory.Create("printmark_test_");
        WriteFiles(disk);
        using var working = ScratchDirectory.Create("printmark_test_");
        using var drive = SubstDrive.CreateOrSkip(disk.PathOf("."));
        var document = Path.Join(drive.Root, "docs", "a.md");
        using var scope = Scope.Contained(working.Path, [Path.Join(drive.Root, "docs")], LinkMode.Within);

        // Act: read the document by its full path and compile it with the scope as the resolver
        var source = MarkdownSource.FromFile(scope, document);
        var bytes = new PrintMarkCompiler(new CompileOptions { Resources = scope, CompressStreams = false }).Compile([source], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: the include and both pictures are in the PDF, and nothing was refused
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Contains("Included on another volume", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Equal(3, pdf.Elements.Count(e => e.Type == "Figure"));
        Assert.Contains("Figure 1: A red square", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("Figure 2: A badge", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Contains("AlphaItem", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(pdf.Raw, @"/Subtype\s*/Image", RegexOptions.None, TimeSpan.FromSeconds(5)));
    }

    /// <summary>
    ///     Proves that a project file on another volume than the base folder of the scope loads and compiles with its
    ///     Markdown file, include, and picture.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossVolume_ProjectOnAnotherVolume_RendersIncludeAndImages()
    {
        // Arrange: a project file beside the document, on the other volume
        using var disk = ScratchDirectory.Create("printmark_test_");
        WriteFiles(disk);
        disk.WriteText("docs/printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        using var working = ScratchDirectory.Create("printmark_test_");
        using var drive = SubstDrive.CreateOrSkip(disk.PathOf("."));
        using var scope = Scope.Contained(working.Path, [Path.Join(drive.Root, "docs")], LinkMode.Within);

        // Act
        var project = PrintMarkProject.Load(scope, Path.Join(drive.Root, "docs", "printmark.yaml"), null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Contains("Included on another volume", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Equal(3, pdf.Elements.Count(e => e.Type == "Figure"));
    }

    /// <summary>
    ///     Proves that a document read as a resource of a scope (<see cref="MarkdownSource.FromResource"/>), whose location
    ///     is then an anchored one that names the drive, is named after it, and that a compilation with the same scope finds
    ///     the include and the pictures next to it (the location is never parsed again as a relative one).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_CrossVolume_FromResource_AnchoredLocationNamesTheSourceAndRendersIncludeAndImages()
    {
        // Arrange
        using var disk = ScratchDirectory.Create("printmark_test_");
        WriteFiles(disk);
        using var working = ScratchDirectory.Create("printmark_test_");
        using var drive = SubstDrive.CreateOrSkip(disk.PathOf("."));
        using var scope = Scope.Contained(working.Path, [Path.Join(drive.Root, "docs")], LinkMode.Within);

        // Act: read the document as a resource; the scope gives the resource an anchored location
        var source = MarkdownSource.FromResource(scope, Path.Join(drive.Root, "docs", "a.md"));
        var bytes = new PrintMarkCompiler(new CompileOptions { Resources = scope, CompressStreams = false }).Compile([source], out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert: the name is the anchored path with the drive, and everything that the document names is read
        Assert.Equal($"{drive.Root[..2]}/docs/a.md", source.Name);
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Contains("Included on another volume", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Equal(3, pdf.Elements.Count(e => e.Type == "Figure"));
        Assert.Contains("AlphaItem", pdf.FoldedAllText, StringComparison.Ordinal);
    }
}
