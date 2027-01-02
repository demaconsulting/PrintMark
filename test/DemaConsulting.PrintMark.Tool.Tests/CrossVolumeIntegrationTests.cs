// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the tool as a process whose working directory is on another volume than the document
///     (FileScope 0.4.1 resolves a rooted path on another volume): the include and the picture of the document must render.
///     The other volume is a <c>subst</c> drive, so the tests skip where that is not available (Linux, macOS, or a Windows
///     machine without the command or a free drive letter). The working directory is set for the child process only, so the
///     tests run in parallel with the others.
/// </summary>
public class CrossVolumeIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    /// <summary>
    ///     Writes the document and what it names into a folder that the other volume will show.
    /// </summary>
    /// <param name="volume">The scratch folder that holds the files.</param>
    private static void WriteFiles(ScratchDirectory volume)
    {
        Directory.CreateDirectory(Path.Join(volume.Path, "docs"));
        File.WriteAllText(
            Path.Join(volume.Path, "docs", "a.md"),
            "# Guide\n\n```text {include=\"inc.txt\"}\n```\n\n![A red square](pic.png)\n");
        File.WriteAllText(Path.Join(volume.Path, "docs", "inc.txt"), "Included on another volume\n");
        File.WriteAllBytes(Path.Join(volume.Path, "docs", "pic.png"), TestImages.Png(40, 40));
    }

    /// <summary>
    ///     Asserts that a run compiled the document with the include and the picture: exit code 0 with <c>--strict</c> (so no
    ///     warning that the include or the picture was refused), and the text of the include and the figure in the file.
    /// </summary>
    /// <param name="exit">The exit code.</param>
    /// <param name="error">The standard error of the run.</param>
    /// <param name="pdfPath">The PDF file that the run wrote.</param>
    private static void AssertRendered(int exit, string error, string pdfPath)
    {
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0053", error, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0024", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        using var document = PdfFile.Open(pdfPath);
        var text = PdfFile.AllText(document).ReplaceLineEndings(" ");
        Assert.Contains("Included on another volume", text, StringComparison.Ordinal);
        Assert.Contains("Figure 1: A red square", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document given by its full path on another drive than the working directory compiles with its include
    ///     and picture, under the default (trusted) file access.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CrossVolume_DocumentOnAnotherDrive_RendersIncludeAndImage()
    {
        // Arrange: the document on the subst drive, and the working directory on the drive of the scratch folder
        using var disk = ScratchDirectory.Create("printmark_test_");
        WriteFiles(disk);
        using var working = ScratchDirectory.Create("printmark_test_");
        using var drive = SubstDrive.CreateOrSkip(disk.Path);

        // Act
        var exit = Runner.RunSeparately(out _, out var error, working.Path, "dotnet", _dllPath, Path.Join(drive.Root, "docs", "a.md"), "-o", "out.pdf", "--strict");

        // Assert
        AssertRendered(exit, error, Path.Join(working.Path, "out.pdf"));
    }

    /// <summary>
    ///     Test that the same document compiles under contained file access, where the document is on another drive than the
    ///     working directory and its folder is an allowed root.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CrossVolume_WithinAndAllowRootOnAnotherDrive_RendersIncludeAndImage()
    {
        // Arrange
        using var disk = ScratchDirectory.Create("printmark_test_");
        WriteFiles(disk);
        using var working = ScratchDirectory.Create("printmark_test_");
        using var drive = SubstDrive.CreateOrSkip(disk.Path);

        // Act
        var exit = Runner.RunSeparately(
            out _,
            out var error,
            working.Path,
            "dotnet",
            _dllPath,
            Path.Join(drive.Root, "docs", "a.md"),
            "-o",
            "out.pdf",
            "--strict",
            "--file-access",
            "within",
            "--allow-root",
            Path.Join(drive.Root, "docs"));

        // Assert
        AssertRendered(exit, error, Path.Join(working.Path, "out.pdf"));
    }

    /// <summary>
    ///     Test that a project file on another drive than the working directory compiles with its Markdown file, include, and
    ///     picture.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CrossVolume_ProjectOnAnotherDrive_RendersIncludeAndImage()
    {
        // Arrange
        using var disk = ScratchDirectory.Create("printmark_test_");
        WriteFiles(disk);
        File.WriteAllText(Path.Join(disk.Path, "docs", "printmark.yaml"), "printmark: 1\nfiles: [a.md]\n");
        using var working = ScratchDirectory.Create("printmark_test_");
        using var drive = SubstDrive.CreateOrSkip(disk.Path);

        // Act
        var exit = Runner.RunSeparately(out _, out var error, working.Path, "dotnet", _dllPath, Path.Join(drive.Root, "docs", "printmark.yaml"), "-o", "out.pdf", "--strict");

        // Assert
        AssertRendered(exit, error, Path.Join(working.Path, "out.pdf"));
    }
}
