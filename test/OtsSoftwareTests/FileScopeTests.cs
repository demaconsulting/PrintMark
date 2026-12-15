using System.Text;
using DemaConsulting.FileScope;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the FileScope Shared Package that PrintMark relies on. The tests use
///     FileScope directly (not through the PrintMark library or tool): every test works in a scratch workspace, which is
///     itself one of the features under test, and a link that the machine cannot create skips the test (with the
///     reason) unless the run requires it (<c>FILESCOPE_REQUIRE_LINKS=1</c>, as in CI), which fails it.
/// </summary>
public class FileScopeTests
{
    /// <summary>
    ///     The prefix of the names of the scratch folders.
    /// </summary>
    private const string Prefix = "printmark_ots_";

    /// <summary>
    ///     Gets the kind of folder link that needs no privilege: a junction on Windows, a symbolic link elsewhere.
    /// </summary>
    private static LinkKind FolderKind => OperatingSystem.IsWindows() ? LinkKind.Junction : LinkKind.SymbolicLinkFolder;

    /// <summary>
    ///     Creates a link in a scratch folder, skipping the test when the machine cannot create the kind and failing it
    ///     when the run requires the kind.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="kind">The kind of link.</param>
    /// <param name="link">The link, relative to the scratch folder.</param>
    /// <param name="target">The target, relative to the scratch folder.</param>
    /// <returns>The full path of the link.</returns>
    private static string CreateLink(ScratchDirectory scratch, LinkKind kind, string link, string target)
    {
        if (!scratch.CanCreateLink(kind, out var reason))
        {
            if (ScratchDirectory.IsLinkRequired(kind))
            {
                Assert.Fail(reason);
            }

            Assert.Skip(reason);
        }

        Assert.True(scratch.TryCreateLink(kind, link, target, out var fullPath, out reason), reason);
        return fullPath;
    }

    /// <summary>
    ///     Proves that a relative path is resolved against the base folder of the scope that was chosen, whatever the
    ///     working directory of the process is, and that a trusted scope takes the working directory once at creation.
    /// </summary>
    [Fact]
    public void FileScope_Resolve_RelativePath_UsesBaseFolderNotWorkingDirectory()
    {
        // Arrange: a scratch folder with a file, and a trusted scope that has the scratch folder as its base
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("docs/chapter.md", "# Chapter\n");
        using var scoped = Scope.Trusted(scratch.Path);
        using var trusted = Scope.Trusted();

        // Act / Assert: the relative path is found below the base, and the base of a plain trusted scope is the
        // working directory at the moment of its creation
        Assert.Equal("# Chapter\n", scoped.ReadAllText("docs/chapter.md"));
        Assert.Equal(scratch.PathOf("docs/chapter.md"), scoped.Resolve("docs/chapter.md"), PathIdentity.Comparer);
        Assert.Equal(Path.GetFullPath(Environment.CurrentDirectory), trusted.BaseDirectory, PathIdentity.Comparer);
        Assert.Equal(LinkMode.Follow, trusted.LinkMode);
        Assert.Empty(trusted.Roots);
    }

    /// <summary>
    ///     Proves that a whole file is read as UTF-8 text with a byte order mark honored (and not part of the text), and
    ///     that a missing file is a distinct <see cref="FileNotFoundException"/> that names the path.
    /// </summary>
    [Fact]
    public void FileScope_ReadAllText_Utf8WithBomAndMissingFile_DecodesAndThrowsFileNotFound()
    {
        // Arrange: a file with a byte order mark and non-ASCII text
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.Write("bom.md", [0xEF, 0xBB, 0xBF, 0x23, 0x20, 0xC3, 0xA9]);

        // Act / Assert: the text is decoded, the bytes are whole, and a missing file is reported by its type
        Assert.Equal("# \u00E9", scratch.Scope.ReadAllText("bom.md"));
        Assert.Equal(7, scratch.Scope.ReadAllBytes("bom.md").Length);
        var missing = Assert.Throws<FileNotFoundException>(() => scratch.Scope.ReadAllText("missing.md"));
        Assert.Contains("missing.md", missing.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an output replaces an existing file in one step with the missing folders created, that a failed
    ///     write leaves the old content and no temporary file, and that a file that already has other content is not
    ///     changed by a failed callback.
    /// </summary>
    [Fact]
    public void FileScope_Write_ExistingFileMissingFolderAndFailure_ReplacesAtomicallyAndKeepsOldContent()
    {
        // Arrange: an existing output
        using var scratch = ScratchDirectory.Create(Prefix);
        var output = scratch.WriteText("out.pdf", "old");

        // Act / Assert: a callback that throws leaves the old content and no temporary file
        Assert.Throws<InvalidOperationException>(() => scratch.Scope.Write(output, stream =>
        {
            stream.Write("partial"u8);
            throw new InvalidOperationException("The write failed.");
        }));
        Assert.Equal("old", File.ReadAllText(output));
        Assert.Equal([output], Directory.GetFileSystemEntries(scratch.Path));

        // Act / Assert: a successful write replaces the file, and one below missing folders creates them
        scratch.Scope.Write(output, stream => stream.Write("new"u8));
        scratch.Scope.WriteAllText("missing/deeper/out.txt", "text");
        Assert.Equal("new", File.ReadAllText(output));
        Assert.Equal("text", File.ReadAllText(scratch.PathOf("missing/deeper/out.txt")));
        Assert.Equal(Encoding.UTF8.GetBytes("text"), File.ReadAllBytes(scratch.PathOf("missing/deeper/out.txt")));
    }

    /// <summary>
    ///     Proves that an output and a log replace a hard link at their path as a name and never write through it, so
    ///     the other name of the file keeps its content.
    /// </summary>
    [Fact]
    public void FileScope_WriteAndCreateOrReplace_HardLinkAtDestination_ReplacesLinkAndKeepsOtherName()
    {
        // Arrange: a file and two hard links to it, one for the output and one for the log
        using var scratch = ScratchDirectory.Create(Prefix);
        var other = scratch.WriteText("other.txt", "precious");
        var output = CreateLink(scratch, LinkKind.HardLink, "out.pdf", "other.txt");
        var log = CreateLink(scratch, LinkKind.HardLink, "run.log", "other.txt");

        // Act: write the output, and write a log entry by entry
        scratch.Scope.WriteAllText(output, "output");
        using (var writer = new StreamWriter(scratch.Scope.CreateOrReplace(log), new UTF8Encoding(false)) { AutoFlush = true })
        {
            writer.WriteLine("entry");

            // Assert: the entry is in the file before the stream is closed (it survives a crash)
            using var reader = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var text = new StreamReader(reader);
            Assert.Contains("entry", text.ReadToEnd(), StringComparison.Ordinal);
        }

        // Assert: both names were replaced, and the third name of the file is unchanged
        Assert.Equal("output", File.ReadAllText(output));
        Assert.Equal("precious", File.ReadAllText(other));
    }

    /// <summary>
    ///     Proves that opening a log that cannot be created reports the failure and keeps the previous log, and that an
    ///     existing log is replaced when the new one is opened.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_ExistingLogAndFolderAtPath_ReplacesLogAndRefusesFolder()
    {
        // Arrange: an old log and a folder
        using var scratch = ScratchDirectory.Create(Prefix);
        var log = scratch.WriteText("run.log", "old entry\n");
        var folder = scratch.CreateFolder("a-folder");

        // Act / Assert: a folder at the path is refused and nothing changes
        Assert.ThrowsAny<Exception>(() => scratch.Scope.CreateOrReplace(folder));
        Assert.True(Directory.Exists(folder));
        Assert.Equal("old entry\n", File.ReadAllText(log));

        // Act / Assert: the old log is replaced when the new one is opened
        using (var stream = scratch.Scope.CreateOrReplace(log))
        {
            Assert.Equal(0, new FileInfo(log).Length);
        }
    }

    /// <summary>
    ///     Proves that two hard links of one file are the same file by identity, that the real path of a file reached
    ///     through a link to its folder is the real path of the file, and that the real path of a file that does not
    ///     exist yet is reported too.
    /// </summary>
    [Fact]
    public void FileScope_IsSameFile_HardLinkAndLinkedFolder_RecognizedAndRealPathsResolved()
    {
        // Arrange: a file, a hard link to it, a different file, and a link to the folder of the file
        using var scratch = ScratchDirectory.Create(Prefix);
        var file = scratch.WriteText("real/input.md", "text");
        var hardLink = CreateLink(scratch, LinkKind.HardLink, "hard.md", "real/input.md");
        var different = scratch.WriteText("different.md", "text");
        var linkFolder = CreateLink(scratch, FolderKind, "link-to-real", "real");
        var scope = scratch.Scope;

        // Act / Assert: identity sees through the hard link, and tells equal content apart
        Assert.True(scope.IsSameFile(file, hardLink));
        Assert.False(scope.IsSameFile(file, different));
        Assert.True(scope.TryIsSameFile(file, hardLink, out var same, out _) && same);

        // Act / Assert: the real path resolves the link to the folder, also for a name that does not exist yet
        Assert.Equal(scope.GetRealPath(file), scope.GetRealPath(Path.Join(linkFolder, "input.md")), PathIdentity.Comparer);
        Assert.Equal(
            scope.GetRealPath(scratch.PathOf("real/future.pdf")),
            scope.GetRealPath(Path.Join(linkFolder, "future.pdf")),
            PathIdentity.Comparer);
    }

    /// <summary>
    ///     Proves the link modes: follow reads through any link, within follows a link whose target is inside a root and
    ///     refuses one that leaves it (also for a write), and block refuses every link; roots are required for the
    ///     contained modes and refused for follow.
    /// </summary>
    [Fact]
    public void FileScope_LinkModes_FollowWithinBlock_DecideLinksAndRoots()
    {
        // Arrange: a root with a link to a folder inside it and a link to a folder outside it
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("root/real/inside.md", "inside");
        scratch.WriteText("outside/secret.md", "secret");
        CreateLink(scratch, FolderKind, "root/to-inside", "root/real");
        CreateLink(scratch, FolderKind, "root/to-outside", "outside");
        var root = scratch.PathOf("root");
        using var follow = Scope.Trusted(root);
        using var within = Scope.Contained(root, ["."], LinkMode.Within);
        using var block = Scope.Contained(root, ["."], LinkMode.Block);

        // Act / Assert: follow reads through both links
        Assert.Equal("inside", follow.ReadAllText("to-inside/inside.md"));
        Assert.Equal("secret", follow.ReadAllText("to-outside/secret.md"));

        // Act / Assert: within follows the link that stays inside, refuses the one that leaves, and refuses a path
        // outside the roots for a write
        Assert.Equal("inside", within.ReadAllText("to-inside/inside.md"));
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => within.ReadAllText("to-outside/secret.md")).Fault);
        Assert.Throws<PathAccessException>(() => within.WriteAllText(scratch.PathOf("outside/new.txt"), "x"));
        Assert.False(File.Exists(scratch.PathOf("outside/new.txt")));

        // Act / Assert: block refuses both links and reads a path without a link
        Assert.Throws<PathAccessException>(() => block.ReadAllText("to-inside/inside.md"));
        Assert.Throws<PathAccessException>(() => block.ReadAllText("to-outside/secret.md"));
        Assert.Equal("inside", block.ReadAllText("real/inside.md"));

        // Act / Assert: the options are validated when the scope is created
        Assert.Equal(PathFault.InvalidOption, Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Follow, Roots = ["."] })).Fault);
        Assert.Equal(PathFault.InvalidOption, Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Within })).Fault);
        Assert.Equal(PathFault.NotFound, Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Within, Roots = ["missing"] })).Fault);
    }

    /// <summary>
    ///     Proves that the existence check answers for a file, a folder, and a missing path, and answers a refused path
    ///     with the decision instead of an exception.
    /// </summary>
    [Fact]
    public void FileScope_TryFileExists_FileFolderMissingAndRefused_AnswersWithoutThrowing()
    {
        // Arrange: a file, a folder, and a contained scope that refuses a path outside its root
        using var scratch = ScratchDirectory.Create(Prefix);
        var file = scratch.WriteText("root/file.md", "text");
        var folder = scratch.CreateFolder("root/folder");
        scratch.WriteText("outside.md", "text");
        using var contained = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Within);

        // Act / Assert: the three ordinary answers
        Assert.True(contained.TryFileExists(file, out var exists, out _) && exists);
        Assert.True(contained.TryFileExists(folder, out exists, out _) && !exists);
        Assert.True(contained.TryFileExists(scratch.PathOf("root/missing.md"), out exists, out _) && !exists);

        // Act / Assert: a refused path is a decision with a message, not an exception
        Assert.False(contained.TryFileExists(scratch.PathOf("outside.md"), out exists, out var decision));
        Assert.False(exists);
        Assert.False(decision.IsAllowed);
        Assert.Equal(PathFault.OutsideRoots, decision.Fault);
        Assert.False(string.IsNullOrWhiteSpace(decision.Message));
    }

    /// <summary>
    ///     Proves that the reads that do not throw return the whole content of a file as bytes or as text (a byte order
    ///     mark honored), and answer a missing file and a path that the scope refuses with a decision that names the
    ///     reason, so that a caller can report the problem as a diagnostic without catching exceptions.
    /// </summary>
    [Fact]
    public void FileScope_TryReadAllBytesAndText_FileMissingAndRefused_ReturnContentOrDecision()
    {
        // Arrange: a file with a byte order mark, and a contained scope that refuses a path outside its root
        using var scratch = ScratchDirectory.Create(Prefix);
        var file = scratch.Write("root/chapter.md", [0xEF, 0xBB, 0xBF, 0x23, 0x20, 0xC3, 0xA9]);
        scratch.WriteText("outside.md", "outside");
        using var contained = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Within);

        // Act / Assert: the content of a file below the root
        Assert.True(contained.TryReadAllBytes(file, out var bytes, out var decision));
        Assert.Equal(7, bytes?.Length);
        Assert.True(decision.IsAllowed);
        Assert.True(contained.TryReadAllText(file, out var text, out _));
        Assert.Equal("# \u00E9", text);

        // Act / Assert: a path outside the root is a decision that names the reason, and no content
        Assert.False(contained.TryReadAllBytes(scratch.PathOf("outside.md"), out bytes, out decision));
        Assert.Null(bytes);
        Assert.Equal(PathFault.OutsideRoots, decision.Fault);
        Assert.False(string.IsNullOrWhiteSpace(decision.Message));
        Assert.False(contained.TryReadAllText(scratch.PathOf("outside.md"), out text, out decision));
        Assert.False(decision.IsAllowed);

        // Act / Assert: a missing file below the root is also answered without an exception
        var missing = Path.Join(scratch.PathOf("root"), "missing.md");
        Assert.False(contained.TryReadAllBytes(missing, out bytes, out decision));
        Assert.Null(bytes);
        Assert.False(string.IsNullOrWhiteSpace(decision.Message));
    }

    /// <summary>
    ///     Proves that a glob pattern lists the files that it matches below the base folder, in a fixed order that does not
    ///     depend on the order in which the files were created, that a pattern that matches nothing gives no match, and that
    ///     a folder that is a link leading out of the roots of a contained scope is not entered.
    /// </summary>
    [Fact]
    public void FileScope_Glob_PatternsBelowTheBase_ListMatchesInAFixedOrderAndDoNotEnterEscapingLinks()
    {
        // Arrange: files created out of order, a text file, a nested file, and a link to a folder outside the root
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("root/chapters/02-second.md", "two");
        scratch.WriteText("root/chapters/01-first.md", "one");
        scratch.WriteText("root/chapters/notes.txt", "notes");
        scratch.WriteText("root/chapters/appendix/03-third.md", "three");
        scratch.WriteText("outside/secret.md", "secret");
        CreateLink(scratch, FolderKind, "root/to-outside", "outside");
        using var root = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Within);
        string Relative(GlobResult result) => string.Join(
            ";", result.Matches.Select(match => Path.GetRelativePath(scratch.PathOf("root"), match.FullPath).Replace('\\', '/')));

        // Act
        var flat = root.Glob(PatternList.Of("chapters/*.md"), GlobOptions.Default);
        var deep = root.Glob(PatternList.Of("**/*.md"), GlobOptions.Default);
        var none = root.Glob(PatternList.Of("chapters/*.rst"), GlobOptions.Default);

        // Assert: a fixed order, nested files for a double star, and nothing for a pattern that matches nothing
        Assert.Equal("chapters/01-first.md;chapters/02-second.md", Relative(flat));
        Assert.Equal("chapters/01-first.md;chapters/02-second.md;chapters/appendix/03-third.md", Relative(deep));
        Assert.Empty(none.Matches);

        // Assert: the link that leaves the roots is not entered, so the file behind it is not matched
        Assert.DoesNotContain(deep.Matches, match => match.FullPath.EndsWith("secret.md", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an invalid path is an <see cref="ArgumentException"/>, a path that the scope refuses is an
    ///     <see cref="UnauthorizedAccessException"/>, and a missing file is an <see cref="IOException"/>, which are the
    ///     base types that the tool reports as expected failures.
    /// </summary>
    [Fact]
    public void FileScope_Exceptions_InvalidRefusedAndMissing_DeriveFromTheBaseTypes()
    {
        // Arrange: a scratch folder with a contained scope
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.CreateFolder("root");
        using var contained = Scope.Contained(scratch.PathOf("root"), ["."], LinkMode.Block);

        // Act
        var invalid = Record.Exception(() => scratch.Scope.ReadAllText("bad\0name"));
        var refused = Record.Exception(() => contained.ReadAllText(scratch.PathOf("outside.md")));
        var missing = Record.Exception(() => scratch.Scope.ReadAllText("missing.md"));

        // Assert
        Assert.IsType<PathException>(invalid);
        Assert.IsAssignableFrom<ArgumentException>(invalid);
        Assert.IsType<PathAccessException>(refused);
        Assert.IsAssignableFrom<UnauthorizedAccessException>(refused);
        Assert.IsType<FileNotFoundException>(missing);
        Assert.IsAssignableFrom<IOException>(missing);
    }

    /// <summary>
    ///     Proves that a scratch workspace is unique, has a trusted scope over it, resolves names below it, refuses a
    ///     name or a link target that leaves it, and is deleted with everything in it, links included, without
    ///     affecting another workspace.
    /// </summary>
    [Fact]
    public void FileScope_ScratchDirectory_DisposeWithLink_DeletesTreeAndLeavesOtherWorkspaces()
    {
        // Arrange: another workspace with a file, and a workspace with a file, a folder link, and a hard link
        using var other = ScratchDirectory.Create(Prefix);
        var precious = other.WriteText("precious.txt", "keep");
        string workspacePath;
        using (var scratch = ScratchDirectory.Create(Prefix))
        {
            workspacePath = scratch.Path;
            scratch.WriteText("real/file.txt", "text");
            CreateLink(scratch, FolderKind, "link-to-real", "real");
            CreateLink(scratch, LinkKind.HardLink, "hard.txt", "real/file.txt");

            // Act / Assert: the workspace is its own, names resolve below it, and a name that leaves it is refused
            Assert.NotEqual(other.Path, scratch.Path);
            Assert.Equal(scratch.PathOf("real/file.txt"), scratch.Scope.Resolve("real/file.txt"), PathIdentity.Comparer);
            Assert.Throws<PathException>(() => scratch.PathOf("../escape.txt"));
            Assert.Throws<PathException>(() => scratch.TryCreateLink(LinkKind.HardLink, "bad.txt", "../outside.txt", out _, out _));
        }

        // Assert: the workspace is gone, and the other workspace is untouched
        Assert.False(Directory.Exists(workspacePath));
        Assert.Equal("keep", File.ReadAllText(precious));
    }
}
