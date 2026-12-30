using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the staged output of the Context unit: the content goes to a new temporary file beside the target,
///     the target is replaced only at the commit and only when it is not a file that the run read, and a refused or
///     discarded output leaves the target as it was and no temporary file behind.
/// </summary>
public class StagedOutputTests
{
    /// <summary>
    ///     Finds the temporary files that FileScope names by its stable pattern in a folder.
    /// </summary>
    private static List<string> Temporaries(string folder) =>
        [.. Directory.GetFiles(folder).Where(file => Scope.IsTemporaryName(Path.GetFileName(file)))];

    /// <summary>
    ///     Test that opening a staged output creates a temporary file beside the target, named by the pattern of FileScope,
    ///     and leaves an existing target untouched, also while content is being written.
    /// </summary>
    [Fact]
    public void StagedOutput_Open_CreatesTempBesideTargetNamedByTheFileScopePattern_AndTargetIsUntouched()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var target = scratch.WriteText("out.pdf", "previous");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var staged = StagedOutput.Open(scope, "out.pdf");
        staged.Stream.Write("new"u8);
        staged.Stream.Flush();

        // Assert: the content is in the temporary file, and the target still holds what it held
        var temporary = Assert.Single(Temporaries(scratch.Path));
        Assert.Equal("out.pdf", staged.Path);
        Assert.Equal("previous", File.ReadAllText(target));
        using var reopened = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(reopened);
        Assert.Equal("new", reader.ReadToEnd());
    }

    /// <summary>
    ///     Test that a commit replaces a target that was not read, and leaves no temporary file.
    /// </summary>
    [Fact]
    public void StagedOutput_TryCommit_TargetNotRead_ReplacesTarget()
    {
        // Arrange: a target that exists, and a read set that holds another file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var target = scratch.WriteText("out.pdf", "previous");
        var read = scratch.WriteText("input.md", "text");
        using var scope = Scope.Trusted(scratch.Path);
        var reads = new FileReadLog();
        reads.Add(scope, "input.md");

        // Act
        var staged = StagedOutput.Open(scope, "out.pdf");
        staged.Stream.Write("new"u8);
        var committed = staged.TryCommit(reads);

        // Assert
        Assert.True(committed);
        Assert.Equal("new", File.ReadAllText(target));
        Assert.Equal("text", File.ReadAllText(read));
        Assert.Empty(Temporaries(scratch.Path));
    }

    /// <summary>
    ///     Test that a commit onto a file that the run read is refused, removes the temporary file, and leaves the target
    ///     as it was.
    /// </summary>
    [Fact]
    public void StagedOutput_TryCommit_TargetWasRead_RefusesAndRemovesTemp()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var target = scratch.WriteText("input.md", "text");
        using var scope = Scope.Trusted(scratch.Path);
        var reads = new FileReadLog();
        reads.Add(scope, "input.md");

        // Act
        var staged = StagedOutput.Open(scope, "input.md");
        staged.Stream.Write("new"u8);
        var committed = staged.TryCommit(reads);

        // Assert
        Assert.False(committed);
        Assert.Equal("text", File.ReadAllText(target));
        Assert.Empty(Temporaries(scratch.Path));
    }

    /// <summary>
    ///     Test that a target that is a hard link of a file that the run read is refused (a hard link needs no privilege),
    ///     and that both names keep their content.
    /// </summary>
    [Fact]
    public void StagedOutput_TryCommit_TargetIsHardLinkOfARead_Refused()
    {
        // Arrange: a file that was read, and a hard link to it that is the target
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var read = scratch.WriteText("input.md", "text");
        var link = LinkGate.Create(scratch, LinkKind.HardLink, "out.pdf", "input.md");
        using var scope = Scope.Trusted(scratch.Path);
        var reads = new FileReadLog();
        reads.Add(scope, "input.md");

        // Act
        var staged = StagedOutput.Open(scope, "out.pdf");
        staged.Stream.Write("new"u8);
        var committed = staged.TryCommit(reads);

        // Assert
        Assert.False(committed);
        Assert.Equal("text", File.ReadAllText(link));
        Assert.Equal("text", File.ReadAllText(read));
        Assert.Empty(Temporaries(scratch.Path));
    }

    /// <summary>
    ///     Test that disposing a staged output without a commit removes the temporary file and keeps the target.
    /// </summary>
    [Fact]
    public void StagedOutput_Dispose_WithoutCommit_RemovesTemp()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var target = scratch.WriteText("out.pdf", "previous");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var staged = StagedOutput.Open(scope, "out.pdf");
        staged.Stream.Write("new"u8);
        staged.Dispose();
        staged.Dispose();

        // Assert: nothing is left, the target is whole, and the stream is no longer available
        Assert.Empty(Temporaries(scratch.Path));
        Assert.Equal("previous", File.ReadAllText(target));
        Assert.Throws<ObjectDisposedException>(() => staged.Stream);
    }

    /// <summary>
    ///     Test that a target that does not exist is created by the commit (a new file cannot have been read).
    /// </summary>
    [Fact]
    public void StagedOutput_TryCommit_TargetMissing_Commits()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var staged = StagedOutput.Open(scope, "new.pdf");
        staged.Stream.Write("new"u8);
        var committed = staged.TryCommit(new FileReadLog());

        // Assert
        Assert.True(committed);
        Assert.Equal("new", File.ReadAllText(scratch.PathOf("new.pdf")));
    }

    /// <summary>
    ///     Test that the missing folders of a target are created when the staged output is opened.
    /// </summary>
    [Fact]
    public void StagedOutput_Open_MissingFolder_IsCreated()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var staged = StagedOutput.Open(scope, "a/b/out.pdf");
        staged.Stream.Write("new"u8);
        var committed = staged.TryCommit(new FileReadLog());

        // Assert
        Assert.True(committed);
        Assert.Equal("new", File.ReadAllText(scratch.PathOf("a/b/out.pdf")));
    }

    /// <summary>
    ///     Test that a folder at the target is refused when the staged output is opened, and creates nothing.
    /// </summary>
    [Fact]
    public void StagedOutput_Open_ExistingFolderAsTarget_ThrowsAtOpen()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var folder = scratch.CreateFolder("a-folder");
        using var scope = Scope.Trusted(scratch.Path);

        // Act & Assert
        Assert.ThrowsAny<Exception>(() => StagedOutput.Open(scope, "a-folder"));
        Assert.True(Directory.Exists(folder));
        Assert.Empty(Temporaries(scratch.Path));
    }

    /// <summary>
    ///     Test that a path that the scope refuses (outside its roots) is refused when the staged output is opened and
    ///     creates nothing.
    /// </summary>
    [Fact]
    public void StagedOutput_Open_PathOutsideTheRoots_ThrowsAndCreatesNothing()
    {
        // Arrange: a scope that reaches only the docs folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.CreateFolder("docs");
        using var scope = Scope.Contained(scratch.Path, [scratch.PathOf("docs")], LinkMode.Within);

        // Act & Assert
        Assert.ThrowsAny<UnauthorizedAccessException>(() => StagedOutput.Open(scope, "outside.pdf"));
        Assert.False(File.Exists(scratch.PathOf("outside.pdf")));
        Assert.Empty(Temporaries(scratch.Path));
    }
}
