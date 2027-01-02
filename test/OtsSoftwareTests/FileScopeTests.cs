using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tests;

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
    ///     Proves that a file on another volume than the base folder of the scope (on Windows, a <c>subst</c> drive) is opened
    ///     by its rooted path under the allowed roots of a contained scope, and refused outside them, and that the resource
    ///     has an anchored location (<c>X:/docs/build.log</c>) that names the file and is never parsed back as a relative one.
    /// </summary>
    [Fact]
    public void FileScope_TryOpen_RootedPathOnAnotherVolume_OpensWithAnAnchoredLocation()
    {
        // Arrange: a file on the other volume, and a scope whose base folder is on this volume and that allows the folder
        using var disk = ScratchDirectory.Create(Prefix);
        disk.WriteText("docs/build.log", "built\n");
        disk.WriteText("other/secret.log", "secret\n");
        using var working = ScratchDirectory.Create(Prefix);
        using var drive = SubstDrive.CreateOrSkip(disk.Path);
        var file = Path.Join(drive.Root, "docs", "build.log");
        using var contained = Scope.Contained(working.Path, [Path.Join(drive.Root, "docs")], LinkMode.Within);
        using var trusted = Scope.Trusted(working.Path);

        // Act: open it through the contained and the trusted scope as a resource, and try a file outside the root
        Assert.True(contained.TryOpen(file, ContentLocation.Root, out var resource, out var decision), decision.Message);
        using var inside = resource;
        Assert.True(trusted.TryOpen(file, ContentLocation.Root, out var trustedResource, out decision), decision.Message);
        using var followed = trustedResource;
        var outside = contained.TryOpen(Path.Join(drive.Root, "other", "secret.log"), ContentLocation.Root, out var refused, out var refusal);
        refused?.Dispose();

        // Assert: the location is anchored and names the file, and the parse of its path is refused as rooted
        Assert.Equal($"{drive.Root[..2]}/docs/build.log", inside.Location.Path);
        Assert.Equal("build.log", inside.Location.Name);
        Assert.Equal(inside.Location, followed.Location);
        Assert.Equal(PathFault.Rooted, Assert.Throws<PathException>(() => ContentLocation.Parse(inside.Location.Path)).Fault);
        Assert.False(ContentLocation.TryParse(inside.Location.Path, out _, out _));
        using var reader = new StreamReader(inside.Stream);
        Assert.Equal("built\n", reader.ReadToEnd());
        Assert.False(outside);
        Assert.Equal(PathFault.OutsideRoots, refusal.Fault);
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
    ///     Proves that a text content, a byte content, and a stream that a callback fills each replace the content of an
    ///     existing file in one step, so that the file holds the new content and nothing else is left in the folder.
    /// </summary>
    [Fact]
    public void FileScope_Write_ExistingFile_ReplacesContentFromTextBytesAndStream()
    {
        // Arrange: an existing output with content that is longer than every replacement
        using var scratch = ScratchDirectory.Create(Prefix);
        var output = scratch.WriteText("out.bin", "a long old content");

        // Act / Assert: the text form replaces the content
        scratch.Scope.WriteAllText(output, "text");
        Assert.Equal("text", File.ReadAllText(output));

        // Act / Assert: the byte form replaces the content
        scratch.Scope.WriteFile(output, [1, 2, 3]);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(output));

        // Act / Assert: the streaming form replaces the content, and the folder holds only the output
        scratch.Scope.Write(output, stream => stream.Write("streamed"u8));
        Assert.Equal("streamed", File.ReadAllText(output));
        Assert.Equal([output], Directory.GetFileSystemEntries(scratch.Path));
    }

    /// <summary>
    ///     Proves that a text content, a byte content, and a stream that a callback fills each create the missing folders
    ///     of a destination that does not exist yet.
    /// </summary>
    [Fact]
    public void FileScope_Write_MissingFolders_AreCreatedForTextBytesAndStream()
    {
        // Arrange: a scratch folder with no subfolder
        using var scratch = ScratchDirectory.Create(Prefix);

        // Act
        scratch.Scope.WriteAllText("one/two/text.txt", "text");
        scratch.Scope.WriteFile("three/bytes.bin", [1, 2, 3]);
        scratch.Scope.Write("four/five/stream.txt", stream => stream.Write("streamed"u8));

        // Assert: each file is below the folders that were created for it
        Assert.Equal("text", File.ReadAllText(scratch.PathOf("one/two/text.txt")));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(scratch.PathOf("three/bytes.bin")));
        Assert.Equal("streamed", File.ReadAllText(scratch.PathOf("four/five/stream.txt")));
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

        // Act / Assert: a folder at the path is refused as not a regular file and nothing changes
        var refusal = Assert.Throws<PathAccessException>(() => scratch.Scope.CreateOrReplace(folder));
        Assert.Equal(PathFault.NotRegularFile, refusal.Fault);
        Assert.True(Directory.Exists(folder));
        Assert.Equal("old entry\n", File.ReadAllText(log));

        // Act / Assert: the old log is replaced when the new one is opened
        using (var stream = scratch.Scope.CreateOrReplace(log))
        {
            Assert.Equal(0, new FileInfo(log).Length);
        }
    }

    /// <summary>
    ///     Proves that an entry that is written and flushed to a log is readable from a new handle after the writer was
    ///     abandoned (never closed or disposed), which is what a crash leaves behind, and that the file holds every entry
    ///     that was flushed before.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_FlushedEntriesWithoutDispose_AreReadableFromANewHandle()
    {
        // Arrange: a log that is opened and written to entry by entry, and never closed by the test body
        using var scratch = ScratchDirectory.Create(Prefix);
        var log = scratch.Path + Path.DirectorySeparatorChar + "run.log";
        var stream = scratch.Scope.CreateOrReplace(log);
        try
        {
            // Act: write two entries and flush each one, then abandon the writer without disposing it
            stream.Write("first entry\n"u8);
            stream.Flush();
            stream.Write("second entry\n"u8);
            stream.Flush();

            // Assert: a new handle on the same file reads both entries while the abandoned writer is still open
            using var reopened = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(reopened, Encoding.UTF8);
            Assert.Equal("first entry\nsecond entry\n", reader.ReadToEnd());
        }
        finally
        {
            // The scratch folder cannot be deleted while the writer is open
            stream.Dispose();
        }
    }

    /// <summary>
    ///     Proves that an atomic write puts its content in a temporary file beside the destination whose name has the stable
    ///     pattern of FileScope, leaves the destination as it was until the commit, removes the temporary file when the
    ///     stream is disposed without a commit, replaces the destination when it is committed, and refuses a folder at the
    ///     destination.
    /// </summary>
    [Fact]
    public void FileScope_OpenWriteAtomic_TempIsRecognizableDiscardedOnDisposeAndFolderIsRefused()
    {
        // Arrange: a destination that exists, and a folder
        using var scratch = ScratchDirectory.Create(Prefix);
        var destination = scratch.WriteText("run.log", "previous\n");
        var folder = scratch.CreateFolder("a-folder");

        // Act: write without committing; the temporary file is beside the destination and the destination is untouched
        using (var stream = scratch.Scope.OpenWriteAtomic(destination))
        {
            stream.Write("entry\n"u8);
            stream.Flush();

            // Assert
            var temporary = Assert.Single(Directory.GetFiles(scratch.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
            using var reopened = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(reopened, Encoding.UTF8);
            Assert.Equal("entry\n", reader.ReadToEnd());
            Assert.Equal("previous\n", File.ReadAllText(destination));
        }

        // Assert: disposing without a commit removed the temporary file and kept the destination
        Assert.DoesNotContain(Directory.GetFiles(scratch.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
        Assert.Equal("previous\n", File.ReadAllText(destination));

        // Act: write and commit
        using (var stream = scratch.Scope.OpenWriteAtomic(destination))
        {
            stream.Write("committed\n"u8);
            stream.Commit();
        }

        // Assert: the destination is replaced, and a folder at the destination is refused when the stream is opened
        Assert.Equal("committed\n", File.ReadAllText(destination));
        Assert.DoesNotContain(Directory.GetFiles(scratch.Path), file => Scope.IsTemporaryName(Path.GetFileName(file)));
        var refusal = Assert.Throws<PathAccessException>(() => scratch.Scope.OpenWriteAtomic(folder));
        Assert.Equal(PathFault.NotRegularFile, refusal.Fault);
    }

    /// <summary>
    ///     Proves that committing an atomic write over a hard link replaces that name and never writes through it, so the
    ///     other name of the file keeps its content.
    /// </summary>
    [Fact]
    public void FileScope_OpenWriteAtomic_CommitOverHardLink_ReplacesNameAndKeepsOtherName()
    {
        // Arrange: a file and a hard link to it that is the destination
        using var scratch = ScratchDirectory.Create(Prefix);
        var other = scratch.WriteText("other.txt", "precious");
        var link = CreateLink(scratch, LinkKind.HardLink, "run.log", "other.txt");

        // Act
        using (var stream = scratch.Scope.OpenWriteAtomic(link))
        {
            stream.Write("new content"u8);
            stream.Commit();
        }

        // Assert: the destination name holds the new content and the other name is unchanged
        Assert.Equal("new content", File.ReadAllText(link));
        Assert.Equal("precious", File.ReadAllText(other));
    }

    /// <summary>
    ///     Proves that the identity of a resource that was read under one name of a hard linked file is the real path of
    ///     that name, and that the file identity of that path is the identity of the other name, while the identity of
    ///     another file differs.
    /// </summary>
    [Fact]
    public void FileScope_ResourceIdentity_HardLinkRead_HasTheFileIdOfTheOtherName()
    {
        // Arrange: a file, a hard link to it, and another file
        using var scratch = ScratchDirectory.Create(Prefix);
        var file = scratch.WriteText("a.txt", "text");
        var hardLink = CreateLink(scratch, LinkKind.HardLink, "b.txt", "a.txt");
        var different = scratch.WriteText("c.txt", "text");

        // Act: read the file under the name of the hard link, and ask for the identity while the resource is open
        Assert.True(scratch.Scope.TryOpen("b.txt", ContentLocation.Root, out var resource, out _));
        using (resource)
        {
            Assert.True(FileId.TryGet(resource.Identity, out var viaResource));
            Assert.True(FileId.TryGet(file, out var original));
            Assert.True(FileId.TryGet(hardLink, out var linked));
            Assert.True(FileId.TryGet(different, out var other));

            // Assert
            Assert.Equal(original, viaResource);
            Assert.Equal(original, linked);
            Assert.NotEqual(original, other);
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
    ///     Proves that the options of a scope are validated when the scope is created: roots are refused for the follow
    ///     mode, at least one root is required for the within and block modes, and a root must be an existing folder.
    /// </summary>
    [Fact]
    public void FileScope_ScopeOptions_InvalidCombinations_AreRefusedWhenTheScopeIsCreated()
    {
        // Arrange: a folder that can be a root
        using var scratch = ScratchDirectory.Create(Prefix);
        var root = scratch.CreateFolder("root");

        // Act
        var followWithRoots = Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Follow, Roots = ["."] }));
        var withinWithoutRoots = Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Within }));
        var blockWithoutRoots = Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Block }));
        var missingRoot = Assert.Throws<PathException>(() =>
            Scope.Create(new ScopeOptions { BaseDirectory = root, LinkMode = LinkMode.Block, Roots = ["missing"] }));

        // Assert: the stable fault of each refusal
        Assert.Equal(PathFault.InvalidOption, followWithRoots.Fault);
        Assert.Equal(PathFault.InvalidOption, withinWithoutRoots.Fault);
        Assert.Equal(PathFault.InvalidOption, blockWithoutRoots.Fault);
        Assert.Equal(PathFault.NotFound, missingRoot.Fault);
    }

    /// <summary>
    ///     Proves that a contained scope (within or block) refuses to read a file that has more than one hard link, unless
    ///     the options allow it, and that a scope that follows links reads it.
    /// </summary>
    [Fact]
    public void FileScope_ContainedModes_FileWithSeveralHardLinks_IsRefusedUnlessAllowed()
    {
        // Arrange: a file inside a root with a second hard link to it
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("root/real.md", "content");
        var link = CreateLink(scratch, LinkKind.HardLink, "root/hard.md", "root/real.md");
        var root = scratch.PathOf("root");

        // Act / Assert: both contained modes refuse the file with the hard-link fault
        foreach (var mode in new[] { LinkMode.Within, LinkMode.Block })
        {
            using var contained = Scope.Contained(root, ["."], mode);
            Assert.Equal(PathFault.HardLinkRefused, Assert.Throws<PathAccessException>(() => contained.ReadAllText(link)).Fault);

            // Act / Assert: the same scope reads the file when the options allow hard links
            using var allowed = Scope.Create(new ScopeOptions
            {
                BaseDirectory = root,
                LinkMode = mode,
                Roots = ["."],
                AllowHardLinks = true
            });
            Assert.Equal("content", allowed.ReadAllText(link));
        }

        // Act / Assert: a scope that follows links reads the file
        using var follow = Scope.Trusted(root);
        Assert.Equal("content", follow.ReadAllText(link));
    }

    /// <summary>
    ///     Proves that a root may be a single file: the scope allows exactly that file, read-only, and a file that replaces
    ///     it is not the file that was granted.
    /// </summary>
    [Fact]
    public void FileScope_Contained_FileRoot_AllowsExactlyThatFileReadOnly()
    {
        // Arrange: a folder with the granted file, a sibling, and a scope whose one root is the file
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("docs/README.md", "granted");
        scratch.WriteText("docs/NOTES.md", "sibling");
        using var scope = Scope.Contained(scratch.PathOf("docs"), ["README.md"], LinkMode.Within);

        // Act / Assert: the file is read, its sibling and its folder are outside the roots
        Assert.Equal("granted", scope.ReadAllText("README.md"));
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => scope.ReadAllText("NOTES.md")).Fault);
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => scope.ReadAllText("README.md/child")).Fault);

        // Act / Assert: the file of a file root is never replaced through the scope
        Assert.Equal(PathFault.Denied, Assert.Throws<PathAccessException>(() => scope.WriteAllText("README.md", "changed")).Fault);
        Assert.Equal("granted", File.ReadAllText(scratch.PathOf("docs/README.md")));

        // Act / Assert: a pattern that names the file selects it (a wildcard needs a folder root to list)
        var literal = scope.Glob(PatternList.Of("README.md"), GlobOptions.Default);
        Assert.Single(literal.Matches);

        // Act / Assert: a file that replaces the granted file is a different file and is refused
        File.Move(scratch.PathOf("docs/README.md"), scratch.PathOf("docs/README.old"));
        File.WriteAllText(scratch.PathOf("docs/README.md"), "replacement");
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => scope.ReadAllText("README.md")).Fault);
    }

    /// <summary>
    ///     Proves that a nested root is placed by the identity of the folder it names, so a root below a link that the
    ///     outer root contains is refused when the scope is created, and a nested root without a link works in either order.
    /// </summary>
    [Fact]
    public void FileScope_Contained_NestedRoot_IsPlacedByIdentityAndRefusedThroughALink()
    {
        // Arrange: an outer root with a nested folder, and a link inside the outer root that leaves it
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("docs/shared/styles/a.css", "a");
        scratch.WriteText("outside/styles/b.css", "b");
        var root = scratch.PathOf(".");

        // Act / Assert: a nested root that is a real folder works, whichever root is named first
        using (var outerFirst = Scope.Contained(root, ["docs", "docs/shared"], LinkMode.Within))
        {
            Assert.Equal("a", outerFirst.ReadAllText("docs/shared/styles/a.css"));
        }

        using (var nestedFirst = Scope.Contained(root, ["docs/shared", "docs"], LinkMode.Within))
        {
            Assert.Equal("a", nestedFirst.ReadAllText("docs/shared/styles/a.css"));
        }

        // Arrange: a link planted inside the outer root that names a folder outside it
        CreateLink(scratch, FolderKind, "docs/vendor", "outside");

        // Act: a nested root reached through that link is refused when the scope is created, for within and for block
        var within = Assert.Throws<PathAccessException>(() => Scope.Contained(root, ["docs", "docs/vendor/styles"], LinkMode.Within));
        var block = Assert.Throws<PathAccessException>(() => Scope.Contained(root, ["docs", "docs/vendor/styles"], LinkMode.Block));

        // Assert: both are the scope's own refusals with their faults (never a scope over the folder), and each message
        // names the root and the link that it is reached through, and tells to name the real path
        Assert.Equal(PathFault.OutsideRoots, within.Fault);
        Assert.Equal(PathFault.LinkRefused, block.Fault);
        foreach (var refused in new[] { within, block })
        {
            Assert.Contains("docs/vendor/styles", refused.Message, StringComparison.Ordinal);
            Assert.Contains("docs/vendor", refused.Message, StringComparison.Ordinal);
            Assert.Contains("name the root by its real path", refused.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves how a write at a hard-linked name is decided: follow replaces the name, and the contained modes refuse it
    ///     unless the options allow hard links, leaving the other name untouched.
    /// </summary>
    [Fact]
    public void FileScope_Write_HardLinkedName_ReplacedWhenFollowingAndRefusedWhenContained()
    {
        // Arrange: two names of one file in a root
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("root/real.md", "original");
        var link = CreateLink(scratch, LinkKind.HardLink, "root/out.md", "root/real.md");
        var root = scratch.PathOf("root");

        // Act / Assert: the contained modes refuse the write and change neither name
        foreach (var mode in new[] { LinkMode.Within, LinkMode.Block })
        {
            using var contained = Scope.Contained(root, ["."], mode);
            Assert.Equal(PathFault.HardLinkRefused, Assert.Throws<PathAccessException>(() => contained.WriteAllText(link, "changed")).Fault);
            Assert.Equal("original", File.ReadAllText(scratch.PathOf("root/real.md")));
            Assert.Equal("original", File.ReadAllText(link));
        }

        // Act / Assert: a scope that follows links replaces the name and keeps the other name's content
        using var follow = Scope.Trusted(root);
        follow.WriteAllText(link, "replaced");
        Assert.Equal("replaced", File.ReadAllText(link));
        Assert.Equal("original", File.ReadAllText(scratch.PathOf("root/real.md")));
    }

    /// <summary>
    ///     Proves how a write at a name that is a symbolic link is decided: block refuses it, within writes through to a
    ///     target that is under a folder root and keeps the link, and a target outside the roots is refused.
    /// </summary>
    [Fact]
    public void FileScope_Write_SymbolicLinkedName_BlockRefusesAndWithinWritesThroughInsideTheRoots()
    {
        // Arrange: a root with a file and a symbolic link to it, and a symbolic link to a file outside the root
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("root/real.md", "original");
        scratch.WriteText("outside/secret.md", "secret");
        var inside = CreateLink(scratch, LinkKind.SymbolicLinkFile, "root/inside.md", "root/real.md");
        var outside = CreateLink(scratch, LinkKind.SymbolicLinkFile, "root/outside.md", "outside/secret.md");
        var root = scratch.PathOf("root");

        // Act / Assert: block refuses the link at the name
        using (var block = Scope.Contained(root, ["."], LinkMode.Block))
        {
            Assert.Equal(PathFault.LinkRefused, Assert.Throws<PathAccessException>(() => block.WriteAllText(inside, "changed")).Fault);
            Assert.Equal("original", File.ReadAllText(scratch.PathOf("root/real.md")));
        }

        using var within = Scope.Contained(root, ["."], LinkMode.Within);

        // Act / Assert: within writes through to the target under the root and the link stays a link
        within.WriteAllText(inside, "through");
        Assert.Equal("through", File.ReadAllText(scratch.PathOf("root/real.md")));
        Assert.NotNull(new FileInfo(inside).LinkTarget);

        // Act / Assert: within refuses a target outside the roots, names the link, and leaves that file alone
        var refusedOutside = Assert.Throws<PathAccessException>(() => within.WriteAllText(outside, "changed"));
        Assert.Equal(PathFault.OutsideRoots, refusedOutside.Fault);
        Assert.Contains("outside.md", refusedOutside.Message, StringComparison.Ordinal);
        Assert.Equal("secret", File.ReadAllText(scratch.PathOf("outside/secret.md")));
    }

    /// <summary>
    ///     Proves that the shared command-line contract of FileScope gives the help lines and the messages of
    ///     <c>--file-access</c> and <c>--allow-root</c>, refuses the legacy values with their replacement, takes the next
    ///     argument as the value, and chooses the default roots of a contained run.
    /// </summary>
    [Fact]
    public void FileScope_FileAccessCommandLine_OptionsMessagesHelpAndDefaultRoots_FollowTheContract()
    {
        // Arrange: a working folder with a document, a second folder with a document, and a file to use as a root
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("work/README.md", "readme");
        scratch.WriteText("other/doc.md", "doc");
        var work = scratch.PathOf("work");
        var other = scratch.PathOf("other");

        // Act / Assert: the options are recognized and the help lines name both of them
        Assert.True(FileAccessCommandLine.IsOption("--file-access"));
        Assert.True(FileAccessCommandLine.IsOption("--allow-root"));
        Assert.False(FileAccessCommandLine.IsOption("--file-access=within"));
        Assert.Contains(FileAccessCommandLine.HelpLines, line => line.Usage.StartsWith("--file-access", StringComparison.Ordinal));
        Assert.Contains(FileAccessCommandLine.HelpLines, line => line.Usage.StartsWith("--allow-root", StringComparison.Ordinal));

        // Act / Assert: the next argument is the value, whatever it looks like, and the end of the list is a missing value
        var line = new FileAccessCommandLine();
        Assert.Equal(2, line.Consume(["--file-access", "block"], 0));
        Assert.Equal(LinkMode.Block, line.Mode);
        Assert.Equal(PathFault.InvalidOption, Assert.Throws<PathException>(() => new FileAccessCommandLine().Consume(["--file-access"], 0)).Fault);
        var looksLikeAnOption = Assert.Throws<PathException>(() => new FileAccessCommandLine().Consume(["--file-access", "--silent"], 0));
        Assert.Equal("Option value '--silent' is not valid; --file-access takes follow, within, or block.", looksLikeAnOption.Message);

        // Act / Assert: every legacy value, in both spellings of the combination, is refused with the replacement and never mapped
        (string Value, string Replacement)[] legacyValues =
        [
            ("any", "write follow instead of any."),
            ("roots", "write within instead of roots."),
            ("no-symlinks", "write block instead of no-symlinks (block also keeps files inside the allowed roots)."),
            ("roots,no-symlinks", "write block instead of roots,no-symlinks."),
            ("no-symlinks,roots", "write block instead of no-symlinks,roots.")
        ];
        foreach (var (value, replacement) in legacyValues)
        {
            var legacy = Assert.Throws<PathException>(() => new FileAccessCommandLine().Accept("--file-access", value));
            Assert.Equal(PathFault.InvalidOption, legacy.Fault);
            Assert.Equal($"Option value '{value}' is not valid; --file-access takes follow, within, or block: {replacement}", legacy.Message);
        }

        // Act / Assert: a root with an explicit follow is a conflict, in either order, found when the scope is created
        const string conflict = "Option value '--allow-root' is not valid; it cannot be used with --file-access follow.";
        var rootThenFollow = new FileAccessCommandLine();
        rootThenFollow.Accept("--allow-root", work);
        rootThenFollow.Accept("--file-access", "follow");
        Assert.Equal(conflict, Assert.Throws<PathException>(() => rootThenFollow.CreateContentScope(work, [])).Message);
        var followThenRoot = new FileAccessCommandLine();
        followThenRoot.Accept("--file-access", "follow");
        followThenRoot.Accept("--allow-root", work);
        Assert.Equal(conflict, Assert.Throws<PathException>(() => followThenRoot.CreateContentScope(work, [])).Message);

        // Act / Assert: without roots a contained run may read the working folder and the folder of each source file
        var within = new FileAccessCommandLine();
        within.Accept("--file-access", "within");
        using (var scope = within.CreateContentScope(work, [Path.Combine(other, "doc.md")]))
        {
            Assert.Equal("readme", scope.ReadAllText("README.md"));
            Assert.Equal("doc", scope.ReadAllText(Path.Combine(other, "doc.md")));
            Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => scope.ReadAllText(scratch.PathOf("secret.md"))).Fault);
        }

        // Act / Assert: a source file in a folder that does not exist is refused up front
        Assert.Equal(PathFault.NotFound, Assert.Throws<PathException>(() =>
            within.CreateContentScope(work, [Path.Combine(scratch.PathOf("missing"), "doc.md")])).Fault);

        // Act / Assert: an explicit root that is a file is accepted and replaces the default roots
        var explicitFile = new FileAccessCommandLine();
        explicitFile.Accept("--allow-root", Path.Combine(other, "doc.md"));
        using var fileScope = explicitFile.CreateContentScope(work, [Path.Combine(work, "README.md")]);
        Assert.Equal("doc", fileScope.ReadAllText(Path.Combine(other, "doc.md")));
        Assert.Equal(PathFault.OutsideRoots, Assert.Throws<PathAccessException>(() => fileScope.ReadAllText("README.md")).Fault);
    }

    /// <summary>
    ///     Proves that a file name is validated at every level: a name component of more than 255 characters is refused
    ///     with <see cref="PathFault.TooLong"/> for a scope that follows links and for a contained scope alike, and a name
    ///     with a character that no file system accepts is refused with <see cref="PathFault.InvalidName"/>.
    /// </summary>
    [Fact]
    public void FileScope_Scope_NameWithMoreThan255Units_IsRefusedAtEveryLevel()
    {
        // Arrange: a root and a name of 256 characters
        using var scratch = ScratchDirectory.Create(Prefix);
        var root = scratch.CreateFolder("root");
        var tooLong = new string('a', 256) + ".pdf";
        using var follow = Scope.Trusted(root);
        using var within = Scope.Contained(root, ["."], LinkMode.Within);

        // Act / Assert: both scopes refuse the write with the same fault and the name in the message, and create nothing
        var followed = Assert.Throws<PathException>(() => follow.WriteAllText(tooLong, "x"));
        var contained = Assert.Throws<PathException>(() => within.WriteAllText(tooLong, "x"));
        Assert.Equal(PathFault.TooLong, followed.Fault);
        Assert.Equal(PathFault.TooLong, contained.Fault);
        Assert.Contains(tooLong, followed.Message, StringComparison.Ordinal);
        Assert.Contains(tooLong, contained.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(root));

        // Act / Assert: a name of exactly 255 characters is accepted
        var longest = new string('a', 251) + ".pdf";
        follow.WriteAllText(longest, "x");
        Assert.True(File.Exists(Path.Combine(root, longest)));

        // Act / Assert: a name with a NUL character is never valid (the message shows the name with the character replaced)
        var invalid = Assert.Throws<PathException>(() => within.WriteAllText("a\0b.pdf", "x"));
        Assert.Equal(PathFault.InvalidName, invalid.Fault);
        Assert.Contains("b.pdf", invalid.Message, StringComparison.Ordinal);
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

        // Act / Assert: a missing file below the root is also answered without an exception, with the stable fault and
        // a decision that is not allowed, for the bytes and for the text
        var missing = Path.Join(scratch.PathOf("root"), "missing.md");
        Assert.False(contained.TryReadAllBytes(missing, out bytes, out decision));
        Assert.Null(bytes);
        Assert.False(decision.IsAllowed);
        Assert.Equal(PathFault.NotFound, decision.Fault);
        Assert.False(string.IsNullOrWhiteSpace(decision.Message));
        Assert.False(contained.TryReadAllText(missing, out text, out decision));
        Assert.Null(text);
        Assert.False(decision.IsAllowed);
        Assert.Equal(PathFault.NotFound, decision.Fault);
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

            // A link target that leaves the workspace is an invalid argument that throws; only a refusal of the machine
            // to create the kind of link is answered with a reason
            Assert.Equal(PathFault.Escapes, Assert.Throws<PathException>(() =>
                scratch.TryCreateLink(LinkKind.HardLink, "bad.txt", "../outside.txt", out _, out _)).Fault);
        }

        // Assert: the workspace is gone, and the other workspace is untouched
        Assert.False(Directory.Exists(workspacePath));
        Assert.Equal("keep", File.ReadAllText(precious));
    }

    /// <summary>
    ///     Proves that a scope is a resource resolver that opens a reference relative to the location of the referring
    ///     file (never the working directory), refuses what is never local (a remote address, a network path) before any read,
    ///     answers a missing file as a miss that a search continues past and a file outside its roots as a refusal that stops
    ///     it, and reads a whole resource within a limit.
    /// </summary>
    [Fact]
    public void FileScope_ResourceResolver_Scope_OpensRelativeToTheReferrerAndRefusesWhatIsNeverLocal()
    {
        // Arrange: a workspace with a file under a folder, and a root folder inside it that confines a scope
        using var scratch = ScratchDirectory.Create(Prefix);
        scratch.WriteText("docs/img/pic.txt", "picture");
        scratch.CreateFolder("docs");
        using var confined = Scope.Contained(scratch.PathOf("docs"), ["."], LinkMode.Within);
        IResourceResolver trusted = scratch.Scope;
        IResourceResolver contained = confined;
        var referrer = ContentLocation.Parse("docs/page.md");

        // Act
        var opened = trusted.TryOpen("img/pic.txt", referrer, out var resource, out var openedDecision);
        var text = opened ? new StreamReader(resource!.Stream).ReadToEnd() : string.Empty;
        var location = resource?.Location;
        resource?.Dispose();
        var missing = trusted.TryOpen("img/none.txt", referrer, out _, out var missingDecision);
        var remote = trusted.TryOpen("https://example.com/a.png", referrer, out _, out var remoteDecision);
        var outside = contained.TryOpen("../docs/../outside.txt", ContentLocation.Parse("page.md"), out _, out var outsideDecision);
        var bounded = trusted.TryReadAllBytes("img/pic.txt", referrer, 3, out _, out var boundedDecision);

        // Assert
        Assert.True(opened, openedDecision.Message);
        Assert.Equal("picture", text);
        Assert.Equal("docs/img/pic.txt", location?.Path);
        Assert.False(missing);
        Assert.True(missingDecision.IsMissing());
        Assert.False(remote);
        Assert.False(remoteDecision.IsMissing());
        Assert.False(outside);
        Assert.False(outsideDecision.IsMissing());
        Assert.False(bounded);
        Assert.Equal(PathFault.TooLarge, boundedDecision.Fault);
    }

    /// <summary>
    ///     Proves that a memory resolver serves the content that a host holds under logical locations, relative to the
    ///     referrer, and that an overlay with memory on top lets a rooted path or a path that leaves the folder fall through to
    ///     the layer below (a trusted scope reads it, a scope that confines file access refuses it), while with the scope on top
    ///     the refusal is final and memory is never asked.
    /// </summary>
    [Fact]
    public void FileScope_MemoryResources_Overlay_RootedAndEscapingFallThroughOnlyFromMemoryOnTop()
    {
        // Arrange: a file outside the folder of the scopes, a file inside, and memory with a file of its own
        using var outside = ScratchDirectory.Create(Prefix);
        outside.WriteText("outside.txt", "outside");
        using var folder = ScratchDirectory.Create(Prefix);
        folder.WriteText("inside.txt", "inside");
        using var confined = Scope.Contained(folder.Path, [folder.Path], LinkMode.Within);
        var memory = new MemoryResources().Add("docs/held.txt", "held");
        var recording = new MemoryResources().Recording();
        var rooted = outside.PathOf("outside.txt").Replace('\\', '/');

        // Act
        var held = Read(memory.Overlay(confined), "held.txt", ContentLocation.Parse("docs/page.md"));
        var inside = Read(memory.Overlay(confined), "inside.txt", default);
        var trustedAbsolute = Read(memory.Overlay(folder.Scope), rooted, default);
        var confinedAbsolute = Read(memory.Overlay(confined), rooted, default);
        var scopeOnTop = Read(confined.Overlay(recording), rooted, default);

        // Assert
        Assert.Equal("held", held.Text);
        Assert.Equal("inside", inside.Text);
        Assert.Equal("outside", trustedAbsolute.Text);
        Assert.Null(confinedAbsolute.Text);
        Assert.False(confinedAbsolute.Decision.IsMissing());
        Assert.Null(scopeOnTop.Text);
        Assert.False(scopeOnTop.Decision.IsMissing());
        Assert.Empty(recording.Accesses);
    }

    /// <summary>
    ///     Proves that the limits of a resolver refuse a resource that is larger than the size limit before it is read, and the
    ///     resource that is over the limit on the number of distinct resources, while a repeat of a counted resource and a
    ///     miss are not counted.
    /// </summary>
    [Fact]
    public void FileScope_ResourceLimits_WithLimits_RefuseTooLargeAndTooManyResources()
    {
        // Arrange
        var memory = new MemoryResources().Add("small.txt", "abc").Add("large.txt", "abcdefghij").Add("other.txt", "x");
        var bySize = memory.WithLimits(new ResourceLimits(MaxBytes: 5));
        var byCount = memory.WithLimits(new ResourceLimits(MaxCount: 1));

        // Act
        var small = bySize.TryOpen("small.txt", out var smallResource, out _);
        smallResource?.Dispose();
        var large = bySize.TryOpen("large.txt", out _, out var largeDecision);
        var first = byCount.TryOpen("small.txt", out var firstResource, out _);
        firstResource?.Dispose();
        var again = byCount.TryOpen("small.txt", out var againResource, out _);
        againResource?.Dispose();
        var miss = byCount.TryOpen("none.txt", out _, out var missDecision);
        var next = byCount.TryOpen("other.txt", out _, out var nextDecision);

        // Assert
        Assert.True(small);
        Assert.False(large);
        Assert.Equal(PathFault.TooLarge, largeDecision.Fault);
        Assert.True(first && again);
        Assert.False(miss);
        Assert.True(missDecision.IsMissing());
        Assert.False(next);
        Assert.Equal(PathFault.TooMany, nextDecision.Fault);
        Assert.Throws<ArgumentOutOfRangeException>(() => memory.WithLimits(new ResourceLimits(-1)));
    }

    /// <summary>
    ///     Reads a text through a resolver, answering the text or the decision that refused it.
    /// </summary>
    private static (string? Text, PathDecision Decision) Read(IResourceResolver resolver, string reference, ContentLocation referrer)
    {
        if (!resolver.TryOpen(reference, referrer, out var resource, out var decision))
        {
            return (null, decision);
        }

        using (resource)
        {
            return (new StreamReader(resource.Stream).ReadToEnd(), decision);
        }
    }
}
