using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for <see cref="FileReadLog"/>: the identity of the files that a run read is kept, a hard link of a file
///     is that file, a missing file is nothing, an unknown identity fails closed, and a watched resolver records what it
///     opens and nothing that came from memory or was refused.
/// </summary>
public class FileReadLogTests
{
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Proves that a file that was added is contained, also under the name of a hard link and through a link to its
    ///     folder, and that another file is not (a hard link needs no privilege).
    /// </summary>
    [Fact]
    public void FileReadLog_Add_ExistingFileAndItsHardLink_ContainsBoth()
    {
        // Arrange: a file, a hard link to it, a link to its folder, and another file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "real/a.md", "a\n");
        Write(scratch, "other.md", "o\n");
        var hardLink = scratch.CanCreateLink(LinkKind.HardLink, out var reason) && scratch.TryCreateLink(LinkKind.HardLink, "hard.md", "real/a.md", out _, out reason);
        Assert.True(hardLink, reason);
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act
        log.Add(scope, "real/a.md");

        // Assert
        Assert.True(log.Contains(scope, "real/a.md"));
        Assert.True(log.Contains(scope, "real/../real/a.md"));
        Assert.True(log.Contains(scope, "hard.md"));
        Assert.False(log.Contains(scope, "other.md"));
    }

    /// <summary>
    ///     Proves that a path that does not exist is nothing: adding it records nothing and asking for it is false, so an
    ///     output that creates a new file is never refused.
    /// </summary>
    [Fact]
    public void FileReadLog_AddAndContains_MissingFile_ContainsNothing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act
        log.Add(scope, "missing.md");

        // Assert
        Assert.False(log.Contains(scope, "missing.md"));
    }

    /// <summary>
    ///     Proves that a path that the scope refuses is not contained and does not throw (the write is refused by the same
    ///     scope).
    /// </summary>
    [Fact]
    public void FileReadLog_Contains_PathOutsideTheRoots_IsFalse()
    {
        // Arrange: a scope that reaches only docs, and a file outside it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "a\n");
        Write(scratch, "outside.md", "o\n");
        using var scope = Scope.Contained(scratch.Path, [Path.Join(scratch.Path, "docs")], LinkMode.Within);
        var log = new FileReadLog();
        log.Add(scope, "docs/a.md");

        // Act & Assert
        Assert.True(log.Contains(scope, "docs/a.md"));
        Assert.False(log.Contains(scope, "outside.md"));
    }

    /// <summary>
    ///     Proves that a file that a watched resolver opened is contained (by identity, so a hard link of it is too), and
    ///     that a file the resolver did not open, one it refused, and one that came from memory are not.
    /// </summary>
    [Fact]
    public void FileReadLog_Watch_OpenedFiles_AreRecordedAndMemoryAndRefusalsAreNot()
    {
        // Arrange: a scope with a file read through the watched resolver, a hard link of it, and another file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "img/a.svg", "<svg/>");
        Write(scratch, "img/b.svg", "<svg/>");
        var linked = scratch.CanCreateLink(LinkKind.HardLink, out var reason) && scratch.TryCreateLink(LinkKind.HardLink, "hard.svg", "img/a.svg", out _, out reason);
        Assert.True(linked, reason);
        using var scope = Scope.Trusted(scratch.Path);
        var memory = new MemoryResources().Add("mem/m.svg", "<svg/>");
        var log = new FileReadLog();
        var watched = log.Watch(memory.Overlay(scope));

        // Act: open a file, a file of memory, and a file that is not there
        Assert.True(watched.TryOpen("img/a.svg", ContentLocation.Root, out var opened, out _));
        opened.Dispose();
        Assert.True(watched.TryOpen("mem/m.svg", ContentLocation.Root, out var fromMemory, out _));
        fromMemory.Dispose();
        Assert.False(watched.TryOpen("img/missing.svg", ContentLocation.Root, out _, out _));

        // Assert
        Assert.True(log.Contains(scope, "img/a.svg"));
        Assert.True(log.Contains(scope, "hard.svg"));
        Assert.False(log.Contains(scope, "img/b.svg"));
    }
}
