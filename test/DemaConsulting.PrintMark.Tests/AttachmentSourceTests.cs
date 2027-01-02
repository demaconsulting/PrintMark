using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for <see cref="AttachmentSource"/> and <see cref="CompileOptions.Attachments"/> of the Compiler unit:
///     the checks of the constructor, the private copy of the bytes, the defaults, the eager factories that read a
///     stream or a file, and the validated copy of the list of the options.
/// </summary>
public class AttachmentSourceTests
{
    /// <summary>
    ///     Proves that a name that is null, empty, or white space is refused by the constructor, because it would make every
    ///     diagnostic about the attachment ambiguous.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void AttachmentSource_Constructor_EmptyOrWhiteSpaceName_ThrowsArgumentException(string name)
    {
        // Act & Assert: the name is a mistake of the program
        Assert.Throws<ArgumentException>(() => new AttachmentSource(name, new byte[] { 1 }));
    }

    /// <summary>
    ///     Proves that a null name is reported against the name parameter.
    /// </summary>
    [Fact]
    public void AttachmentSource_Constructor_NullName_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => new AttachmentSource(null!, new byte[] { 1 }));
        Assert.Equal("name", exception.ParamName);
    }

    /// <summary>
    ///     Proves that the constructor copies the bytes, so that changing the array afterwards has no effect, also when
    ///     the bytes are a segment of a larger array.
    /// </summary>
    [Fact]
    public void AttachmentSource_Constructor_CopiesTheBytes_ChangingTheArrayAfterwardsHasNoEffect()
    {
        // Arrange: a whole array and a segment of another array
        var whole = new byte[] { 1, 2, 3 };
        var larger = new byte[] { 9, 4, 5, 6, 9 };

        // Act
        var source = new AttachmentSource("whole.bin", whole);
        var segment = new AttachmentSource("segment.bin", new ArraySegment<byte>(larger, 1, 3));
        whole[0] = 99;
        larger[2] = 99;

        // Assert: the sources hold what the arrays held when they were made
        Assert.Equal(new byte[] { 1, 2, 3 }, source.Content.ToArray());
        Assert.Equal(new byte[] { 4, 5, 6 }, segment.Content.ToArray());
    }

    /// <summary>
    ///     Proves the defaults: the media type and description are unset, and the relationship is Supplement.
    /// </summary>
    [Fact]
    public void AttachmentSource_Constructor_Defaults_MediaTypeAndDescriptionUnsetRelationshipSupplement()
    {
        // Act
        var source = new AttachmentSource("a.json", ReadOnlyMemory<byte>.Empty);

        // Assert
        Assert.Equal("a.json", source.Name);
        Assert.Null(source.MediaType);
        Assert.Null(source.Description);
        Assert.Equal(AttachmentRelationship.Supplement, source.Relationship);
        Assert.Equal(0, source.Content.Length);
    }

    /// <summary>
    ///     Proves that a relationship that is not a defined value is refused with ArgumentOutOfRangeException.
    /// </summary>
    [Fact]
    public void AttachmentSource_Relationship_UndefinedValue_ThrowsArgumentOutOfRangeException()
    {
        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new AttachmentSource("a.json", new byte[] { 1 }) { Relationship = (AttachmentRelationship)99 });
    }

    /// <summary>
    ///     Proves that every defined relationship can be set and is kept.
    /// </summary>
    [Theory]
    [InlineData(AttachmentRelationship.Unspecified)]
    [InlineData(AttachmentRelationship.Source)]
    [InlineData(AttachmentRelationship.Data)]
    [InlineData(AttachmentRelationship.Alternative)]
    [InlineData(AttachmentRelationship.Supplement)]
    public void AttachmentSource_Relationship_DefinedValue_IsKept(AttachmentRelationship relationship)
    {
        // Act
        var source = new AttachmentSource("a.json", new byte[] { 1 }) { Relationship = relationship };

        // Assert
        Assert.Equal(relationship, source.Relationship);
    }

    /// <summary>
    ///     Proves that a stream is read to its end from its current position and stays open for the caller.
    /// </summary>
    [Fact]
    public void AttachmentSource_FromStream_ReadsToTheEndFromTheCurrentPositionAndLeavesTheStreamOpen()
    {
        // Arrange: a stream that is positioned after its first byte
        using var stream = new MemoryStream([10, 20, 30, 40]);
        stream.Position = 1;

        // Act
        var source = AttachmentSource.FromStream("data.bin", stream);

        // Assert
        Assert.Equal(new byte[] { 20, 30, 40 }, source.Content.ToArray());
        Assert.True(stream.CanRead);
        Assert.Equal(4, stream.Position);
        Assert.Equal("data.bin", source.Name);
    }

    /// <summary>
    ///     Proves that a stream that cannot be read is refused and that null arguments are reported.
    /// </summary>
    [Fact]
    public void AttachmentSource_FromStream_UnreadableStreamOrNullArguments_Throw()
    {
        // Arrange: a stream that is write-only
        using var writeOnly = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        using var readable = new MemoryStream();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => AttachmentSource.FromStream("a.bin", writeOnly));
        Assert.Throws<ArgumentNullException>(() => AttachmentSource.FromStream("a.bin", null!));
        Assert.Throws<ArgumentNullException>(() => AttachmentSource.FromStream(null!, readable));
        Assert.Throws<ArgumentException>(() => AttachmentSource.FromStream(" ", readable));
    }

    /// <summary>
    ///     Proves that a file is read through a scope, that the name is the file name of the path unless one is given, and
    ///     that the bytes are those of the file.
    /// </summary>
    [Fact]
    public void AttachmentSource_FromFile_ReadsThroughTheScope_NameDefaultsToTheFileName()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "data"));
        File.WriteAllBytes(Path.Join(scratch.Path, "data", "measurements.json"), [0x7B, 0x7D]);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var byDefault = AttachmentSource.FromFile(scope, "data/measurements.json");
        var named = AttachmentSource.FromFile(scope, "data/measurements.json", "record.json");

        // Assert
        Assert.Equal("measurements.json", byDefault.Name);
        Assert.Equal("record.json", named.Name);
        Assert.Equal(new byte[] { 0x7B, 0x7D }, byDefault.Content.ToArray());
    }

    /// <summary>
    ///     Proves that a path that the scope refuses propagates as UnauthorizedAccessException, and that a missing file,
    ///     a null argument, or a white-space name are reported before or instead of a source.
    /// </summary>
    [Fact]
    public void AttachmentSource_FromFile_RefusedPathMissingFileOrBadArguments_Throw()
    {
        // Arrange: a scope whose root is a folder, and a file outside of it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var outside = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "root"));
        File.WriteAllText(Path.Join(scratch.Path, "root", "in.json"), "{}");
        File.WriteAllText(Path.Join(outside.Path, "out.json"), "{}");
        using var scope = Scope.Contained(Path.Join(scratch.Path, "root"), ["."], LinkMode.Within);

        // Act & Assert
        Assert.ThrowsAny<UnauthorizedAccessException>(() => AttachmentSource.FromFile(scope, Path.Join(outside.Path, "out.json")));
        Assert.ThrowsAny<IOException>(() => AttachmentSource.FromFile(scope, "missing.json"));
        Assert.Throws<ArgumentNullException>(() => AttachmentSource.FromFile(null!, "in.json"));
        Assert.Throws<ArgumentNullException>(() => AttachmentSource.FromFile(scope, null!));
        Assert.Throws<ArgumentException>(() => AttachmentSource.FromFile(scope, " "));
        Assert.Throws<ArgumentException>(() => AttachmentSource.FromFile(scope, "in.json", " "));
    }

    /// <summary>
    ///     Proves that a source made from a file keeps its identity, so a compilation that uses it refuses an output path
    ///     that is the file.
    /// </summary>
    [Fact]
    public void AttachmentSource_FromFile_KeepsTheIdentityOfTheFile_SoAnOutputCannotReplaceIt()
    {
        // Arrange: a file read into an attachment, and a compiler that holds it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# A\n");
        File.WriteAllText(Path.Join(scratch.Path, "record.json"), "{}");
        var before = File.ReadAllBytes(Path.Join(scratch.Path, "record.json"));
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler(new CompileOptions { Attachments = [AttachmentSource.FromFile(scope, "record.json")] });

        // Act & Assert: the output path is the attached file, so nothing is written
        Assert.Throws<ArgumentException>(() => compiler.Compile([MarkdownSource.FromFile(scope, "a.md")], scope, "record.json"));
        Assert.Equal(before, File.ReadAllBytes(Path.Join(scratch.Path, "record.json")));
    }

    /// <summary>
    ///     Proves that a null list, and a list with a null entry, are refused by the options, and that the list is copied so
    ///     that changing it afterwards has no effect.
    /// </summary>
    [Fact]
    public void CompileOptions_Attachments_NullListNullEntryAndCopy_AreChecked()
    {
        // Arrange
        var list = new List<AttachmentSource> { new("a.json", new byte[] { 1 }) };

        // Act
        var options = new CompileOptions { Attachments = list };
        list.Add(new AttachmentSource("b.json", new byte[] { 2 }));

        // Assert
        Assert.Throws<ArgumentNullException>(() => new CompileOptions { Attachments = null! });
        Assert.Throws<ArgumentException>(() => new CompileOptions { Attachments = [null!] });
        Assert.Empty(new CompileOptions().Attachments);
        Assert.Equal(["a.json"], options.Attachments.Select(a => a.Name));
    }
}
