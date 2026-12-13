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

using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the FileIdentity class.
/// </summary>
/// <remarks>
///     The tests work on real files in a temporary folder. A test that needs a symbolic link is skipped where the
///     file system or the user does not allow one. The expected paths are built on the canonical path of the
///     temporary folder, because the temporary folder can itself lie below a link (for example <c>/var</c> on macOS).
/// </remarks>
[Collection("Sequential")]
public class FileIdentityTests
{
    /// <summary>
    ///     Test that the canonical path of a path with dot segments and a relative form is the plain full path.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_DotSegments_ReturnsNormalizedFullPath()
    {
        // Arrange: an existing file named through a "." and a ".." segment
        using var folder = new TestFolder();
        folder.Write("input.md", "text");
        var root = FileIdentity.GetCanonicalPath(folder.Path);
        var typed = Path.Join(folder.Path, "sub", "..", ".", "input.md");

        // Act: canonicalize it
        var canonical = FileIdentity.GetCanonicalPath(typed);

        // Assert: the segments are resolved and the result is the full path of the file
        Assert.Equal(Path.Join(root, "input.md"), canonical);
        Assert.True(Path.IsPathFullyQualified(canonical));
    }

    /// <summary>
    ///     Test that the part of a path that does not exist is appended as typed.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_MissingFolderAndFile_AppendsTypedNames()
    {
        // Arrange: a path whose last two folders and file do not exist
        using var folder = new TestFolder();
        var root = FileIdentity.GetCanonicalPath(folder.Path);

        // Act: canonicalize it
        var canonical = FileIdentity.GetCanonicalPath(Path.Join(folder.Path, "missing", "deeper", "out.pdf"));

        // Assert: the existing part is canonical and the rest is as typed
        Assert.Equal(Path.Join(root, "missing", "deeper", "out.pdf"), canonical);
    }

    /// <summary>
    ///     Test that a link to a file is replaced by the path of its target.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_LinkToFile_ReturnsTargetPath()
    {
        // Arrange: a file and a symbolic link to it
        using var folder = new TestFolder();
        var target = folder.Write("input.md", "text");
        var link = folder.CreateFileLink("link.pdf", target);

        // Act: canonicalize the link
        var canonical = FileIdentity.GetCanonicalPath(link);

        // Assert: the result is the path of the target
        Assert.Equal(FileIdentity.GetCanonicalPath(target), canonical);
    }

    /// <summary>
    ///     Test that a link on a folder of the path is replaced by its target, also when the file does not exist.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_LinkedParentFolder_ReturnsRealPath()
    {
        // Arrange: a real folder with a file, and a symbolic link to the folder
        using var folder = new TestFolder();
        var realFolder = folder.Combine("real");
        Directory.CreateDirectory(realFolder);
        File.WriteAllText(Path.Join(realFolder, "input.md"), "text");
        var linkFolder = folder.CreateFolderLink("link-to-real", realFolder);
        var root = FileIdentity.GetCanonicalPath(folder.Path);

        // Act: canonicalize a file below the link, and a file that does not exist below it
        var existing = FileIdentity.GetCanonicalPath(Path.Join(linkFolder, "input.md"));
        var missing = FileIdentity.GetCanonicalPath(Path.Join(linkFolder, "out.pdf"));

        // Assert: both are below the real folder
        Assert.Equal(Path.Join(root, "real", "input.md"), existing);
        Assert.Equal(Path.Join(root, "real", "out.pdf"), missing);
    }

    /// <summary>
    ///     Test that the target of a link is itself resolved when it lies below another link.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_TargetBelowLink_ReturnsRealPath()
    {
        // Arrange: a real folder with a subfolder and a file, a link to the real folder, and a second link that
        // points into the subfolder through the first link
        using var folder = new TestFolder();
        var realSub = Path.Join(folder.Combine("real"), "sub");
        Directory.CreateDirectory(realSub);
        File.WriteAllText(Path.Join(realSub, "input.md"), "text");
        var first = folder.CreateFolderLink("first", folder.Combine("real"));
        var second = folder.CreateFolderLink("second", Path.Join(first, "sub"));
        var root = FileIdentity.GetCanonicalPath(folder.Path);

        // Act: canonicalize a file below the second link
        var canonical = FileIdentity.GetCanonicalPath(Path.Join(second, "input.md"));

        // Assert: both links are resolved
        Assert.Equal(Path.Join(root, "real", "sub", "input.md"), canonical);
    }

    /// <summary>
    ///     Test that a loop of links does not hang or throw, and the link is then named by its own path.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_LinkLoop_ReturnsWithoutThrowing()
    {
        // Arrange: two links that point at each other
        using var folder = new TestFolder();
        var first = folder.CreateFileLink("first.md", folder.Combine("second.md"));
        folder.CreateFileLink("second.md", first);

        // Act: canonicalize a path through the loop
        var canonical = FileIdentity.GetCanonicalPath(first);

        // Assert: a full path comes back
        Assert.True(Path.IsPathFullyQualified(canonical));
    }

    /// <summary>
    ///     Test that a null path is rejected with ArgumentNullException and an empty path with ArgumentException.
    /// </summary>
    [Fact]
    public void FileIdentity_GetCanonicalPath_NullOrEmptyPath_Throws()
    {
        // Act & Assert: the paths name no file
        Assert.Throws<ArgumentNullException>(() => FileIdentity.GetCanonicalPath(null!));
        Assert.Throws<ArgumentException>(() => FileIdentity.GetCanonicalPath(string.Empty));
    }

    /// <summary>
    ///     Test that one path, typed in two ways, is the same file, whether or not the file exists.
    /// </summary>
    [Fact]
    public void FileIdentity_IsSameFile_SameFileTypedTwoWays_ReturnsTrue()
    {
        // Arrange: a file that exists, and a name that does not
        using var folder = new TestFolder();
        var existing = folder.Write("input.md", "text");
        var missing = folder.Combine("missing.md");

        // Act & Assert: a path and its dotted form are one file, for an existing and for a missing file
        Assert.True(FileIdentity.IsSameFile(existing, Path.Join(folder.Path, "sub", "..", "input.md")));
        Assert.True(FileIdentity.IsSameFile(missing, Path.Join(folder.Path, ".", "missing.md")));
    }

    /// <summary>
    ///     Test that two different files are not the same file, even when their names are alike.
    /// </summary>
    [Fact]
    public void FileIdentity_IsSameFile_DifferentFiles_ReturnsFalse()
    {
        // Arrange: two files with the same content, and a missing name
        using var folder = new TestFolder();
        var first = folder.Write("input.md", "text");
        var second = folder.Write("input2.md", "text");

        // Act & Assert: they are different files, and so are an existing file and a missing one
        Assert.False(FileIdentity.IsSameFile(first, second));
        Assert.False(FileIdentity.IsSameFile(first, folder.Combine("input.pdf")));
    }

    /// <summary>
    ///     Test that a link to a file and the file are the same file.
    /// </summary>
    [Fact]
    public void FileIdentity_IsSameFile_LinkToFile_ReturnsTrue()
    {
        // Arrange: a file and a symbolic link to it
        using var folder = new TestFolder();
        var target = folder.Write("input.md", "text");
        var link = folder.CreateFileLink("link.pdf", target);

        // Act & Assert: the link and the file are one file, in either order
        Assert.True(FileIdentity.IsSameFile(target, link));
        Assert.True(FileIdentity.IsSameFile(link, target));
    }

    /// <summary>
    ///     Test that the same file reached through a real folder and through a link to that folder is one file.
    /// </summary>
    [Fact]
    public void FileIdentity_IsSameFile_RealAndLinkedParentFolder_ReturnsTrue()
    {
        // Arrange: a file below a real folder, and a symbolic link to the folder
        using var folder = new TestFolder();
        var realFolder = folder.Combine("real");
        Directory.CreateDirectory(realFolder);
        var input = Path.Join(realFolder, "input.md");
        File.WriteAllText(input, "text");
        var linkFolder = folder.CreateFolderLink("link-to-real", realFolder);

        // Act & Assert: the name through the link is the same file, in either order, and so is a name that does not
        // exist below both
        Assert.True(FileIdentity.IsSameFile(input, Path.Join(linkFolder, "input.md")));
        Assert.True(FileIdentity.IsSameFile(Path.Join(linkFolder, "input.md"), input));
        Assert.True(FileIdentity.IsSameFile(Path.Join(realFolder, "out.pdf"), Path.Join(linkFolder, "out.pdf")));
        Assert.False(FileIdentity.IsSameFile(input, Path.Join(linkFolder, "out.pdf")));
    }

    /// <summary>
    ///     Test that two names that differ only in letter case are the same file exactly when the file system treats
    ///     them as one file.
    /// </summary>
    [Fact]
    public void FileIdentity_IsSameFile_NamesDifferInCase_SameOnlyOnCaseInsensitiveVolume()
    {
        // Arrange: a file, and the same name in upper case; the volume decides whether that is the same file, which
        // the existence of the upper-case name shows
        using var folder = new TestFolder();
        var input = folder.Write("guide.md", "text");
        var alias = folder.Combine("GUIDE.MD");
        var sameFile = File.Exists(alias);

        // Act: compare them
        var result = FileIdentity.IsSameFile(input, alias);

        // Assert: the answer follows the volume
        Assert.Equal(sameFile, result);
    }

    /// <summary>
    ///     Test that a null path is rejected with ArgumentNullException and an empty path with ArgumentException.
    /// </summary>
    [Fact]
    public void FileIdentity_IsSameFile_NullOrEmptyPath_Throws()
    {
        // Act & Assert: the paths name no file, whichever argument they are
        Assert.Throws<ArgumentNullException>(() => FileIdentity.IsSameFile(null!, "a.md"));
        Assert.Throws<ArgumentNullException>(() => FileIdentity.IsSameFile("a.md", null!));
        Assert.Throws<ArgumentException>(() => FileIdentity.IsSameFile(string.Empty, "a.md"));
        Assert.Throws<ArgumentException>(() => FileIdentity.IsSameFile("a.md", string.Empty));
    }
}
