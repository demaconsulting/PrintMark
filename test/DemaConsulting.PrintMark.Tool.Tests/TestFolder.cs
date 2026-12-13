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

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     A unique temporary folder for one test, deleted with everything in it when disposed.
/// </summary>
internal sealed class TestFolder : IDisposable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="TestFolder"/> class and creates the folder.
    /// </summary>
    public TestFolder()
    {
        Path = System.IO.Path.Join(System.IO.Path.GetTempPath(), $"printmark_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(Path);
    }

    /// <summary>
    ///     Gets the full path of the folder.
    /// </summary>
    public string Path { get; }

    /// <summary>
    ///     Gets the full path of a file or folder below the folder.
    /// </summary>
    /// <param name="name">The relative name.</param>
    /// <returns>The full path; the file or folder need not exist.</returns>
    public string Combine(string name) => System.IO.Path.Join(Path, name);

    /// <summary>
    ///     Creates a symbolic link to a file below the folder; the test is skipped where that is not allowed.
    /// </summary>
    /// <param name="name">The relative name of the link.</param>
    /// <param name="target">The path that the link points to.</param>
    /// <returns>The full path of the link.</returns>
    public string CreateFileLink(string name, string target)
    {
        var link = Combine(name);
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("The file system or the user does not allow symbolic links.");
        }

        return link;
    }

    /// <summary>
    ///     Creates a symbolic link to a folder below the folder; the test is skipped where that is not allowed.
    /// </summary>
    /// <param name="name">The relative name of the link.</param>
    /// <param name="target">The path of the folder that the link points to.</param>
    /// <returns>The full path of the link.</returns>
    public string CreateFolderLink(string name, string target)
    {
        var link = Combine(name);
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("The file system or the user does not allow symbolic links.");
        }

        return link;
    }

    /// <summary>
    ///     Writes a UTF-8 text file below the folder.
    /// </summary>
    /// <param name="name">The relative name of the file.</param>
    /// <param name="text">The content of the file.</param>
    /// <returns>The full path of the file.</returns>
    public string Write(string name, string text)
    {
        var path = Combine(name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>
    ///     Deletes the folder and everything in it.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, true);
        }
    }
}
