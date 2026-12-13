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

using DemaConsulting.PrintMark.Tool.Utilities;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     Subsystem tests for the Utilities subsystem covering PathHelpers integration workflows.
/// </summary>
[Collection("Sequential")]
public class UtilitiesSubsystemTests
{
    /// <summary>
    ///     Test that utilities subsystem prepares an output file path in a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void UtilitiesSubsystem_OutputFileWorkflow_MissingFolder_CreatesFolderForFile()
    {
        // Arrange: an output path below a folder that does not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"output_{Guid.NewGuid()}");
        var outputFile = Path.Join(rootDir, "reports/result.txt");
        try
        {
            // Act: create the folder of the output file, then write the file
            PathHelpers.CreateParentDirectory(outputFile);
            File.WriteAllText(outputFile, "result");

            // Assert: the file was written into the new folder
            Assert.Equal("result", File.ReadAllText(outputFile));
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that utilities subsystem reports an IOException when a file stands where the output folder must be.
    /// </summary>
    [Fact]
    public void UtilitiesSubsystem_OutputFileWorkflow_FolderBlockedByFile_ThrowsIOException()
    {
        // Arrange: a file that stands where the folder of the output file must be
        using var folder = new TestFolder();
        var blockingFile = folder.Write("blocker.txt", "not a folder");
        var outputFile = Path.Join(blockingFile, "reports/result.txt");

        // Act & Assert: the folder cannot be created, so the caller receives an IOException, and the file is intact
        Assert.ThrowsAny<IOException>(() => PathHelpers.CreateParentDirectory(outputFile));
        Assert.Equal("not a folder", File.ReadAllText(blockingFile));
    }

    /// <summary>
    ///     Test that utilities subsystem rejects output paths that cannot name a folder.
    /// </summary>
    [Fact]
    public void UtilitiesSubsystem_OutputFileWorkflow_InvalidPaths_ThrowsException()
    {
        // Arrange: a path that contains a NUL character, which no file system accepts
        var malformedPath = Path.Join(Path.GetTempPath(), "bad\0folder", "result.txt");

        // Act & Assert: null, empty, blank, and malformed paths are each rejected
        Assert.Throws<ArgumentNullException>(() => PathHelpers.CreateParentDirectory(null!));
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory(string.Empty));
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory("  "));
        Assert.ThrowsAny<ArgumentException>(() => PathHelpers.CreateParentDirectory(malformedPath));
    }
}
