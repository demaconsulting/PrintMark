using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for <see cref="FontSource"/> and <see cref="CompileOptions.FallbackFonts"/> of the Compiler unit: the
///     checks of the constructor, the private copy of the bytes, the eager factories that read a stream or a file through
///     a scope, the identity of a file that was read, and the validated copy of the list of the options.
/// </summary>
public class FontSourceTests
{
    /// <summary>
    ///     Proves that a name that is null, empty, or white space is refused by the constructor, because it would make every
    ///     diagnostic about the font ambiguous.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void FontSource_Constructor_EmptyOrWhiteSpaceName_ThrowsArgumentException(string name)
    {
        // Act & Assert: the name is a mistake of the program
        Assert.Throws<ArgumentException>(() => new FontSource(name, new byte[] { 1 }));
    }

    /// <summary>
    ///     Proves that a null name is reported against the name parameter.
    /// </summary>
    [Fact]
    public void FontSource_Constructor_NullName_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => new FontSource(null!, new byte[] { 1 }));
        Assert.Equal("name", exception.ParamName);
    }

    /// <summary>
    ///     Proves that the constructor copies the bytes, so that changing the array afterwards has no effect, also when the
    ///     bytes are a segment of a larger array, and that empty content is accepted (the compilation reports it).
    /// </summary>
    [Fact]
    public void FontSource_Constructor_CopiesTheBytes_ChangingTheArrayAfterwardsHasNoEffect()
    {
        // Arrange
        var whole = new byte[] { 1, 2, 3 };
        var larger = new byte[] { 9, 4, 5, 6, 9 };

        // Act
        var source = new FontSource("whole.ttf", whole);
        var segment = new FontSource("segment.ttf", new ArraySegment<byte>(larger, 1, 3));
        whole[0] = 99;
        larger[2] = 99;

        // Assert
        Assert.Equal("whole.ttf", source.Name);
        Assert.Equal(new byte[] { 1, 2, 3 }, source.Content.ToArray());
        Assert.Equal(new byte[] { 4, 5, 6 }, segment.Content.ToArray());
        Assert.Equal(0, new FontSource("empty.ttf", ReadOnlyMemory<byte>.Empty).Content.Length);
    }

    /// <summary>
    ///     Proves that a stream is read to its end from its current position and stays open for the caller.
    /// </summary>
    [Fact]
    public void FontSource_FromStream_ReadsToTheEndFromTheCurrentPositionAndLeavesTheStreamOpen()
    {
        // Arrange
        using var stream = new MemoryStream([10, 20, 30, 40]);
        stream.Position = 1;

        // Act
        var source = FontSource.FromStream("font.ttf", stream);

        // Assert
        Assert.Equal(new byte[] { 20, 30, 40 }, source.Content.ToArray());
        Assert.True(stream.CanRead);
        Assert.Equal(4, stream.Position);
        Assert.Equal("font.ttf", source.Name);
    }

    /// <summary>
    ///     Proves that a stream that cannot be read is refused and that null arguments are reported.
    /// </summary>
    [Fact]
    public void FontSource_FromStream_UnreadableStreamOrNullArguments_Throw()
    {
        // Arrange
        using var writeOnly = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        using var readable = new MemoryStream();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => FontSource.FromStream("a.ttf", writeOnly));
        Assert.Throws<ArgumentNullException>(() => FontSource.FromStream("a.ttf", null!));
        Assert.Throws<ArgumentNullException>(() => FontSource.FromStream(null!, readable));
        Assert.Throws<ArgumentException>(() => FontSource.FromStream(" ", readable));
    }

    /// <summary>
    ///     Proves that a file is read through a scope, that the name is the path as given, and that the bytes are those of the
    ///     file.
    /// </summary>
    [Fact]
    public void FontSource_FromFile_ReadsThroughTheScope_NameIsThePath()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "fonts"));
        File.WriteAllBytes(Path.Join(scratch.Path, "fonts", "Cjk.ttf"), [1, 2, 3]);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var source = FontSource.FromFile(scope, "fonts/Cjk.ttf");

        // Assert
        Assert.Equal("fonts/Cjk.ttf", source.Name);
        Assert.Equal(new byte[] { 1, 2, 3 }, source.Content.ToArray());
    }

    /// <summary>
    ///     Proves that a path that the scope refuses propagates as UnauthorizedAccessException, and that a missing file or a
    ///     bad argument is reported instead of a source.
    /// </summary>
    [Fact]
    public void FontSource_FromFile_RefusedPathMissingFileOrBadArguments_Throw()
    {
        // Arrange: a scope whose root is a folder, and a file outside of it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var outside = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "root"));
        File.WriteAllBytes(Path.Join(outside.Path, "out.ttf"), [1]);
        using var scope = Scope.Contained(Path.Join(scratch.Path, "root"), ["."], LinkMode.Within);

        // Act & Assert
        Assert.ThrowsAny<UnauthorizedAccessException>(() => FontSource.FromFile(scope, Path.Join(outside.Path, "out.ttf")));
        Assert.ThrowsAny<IOException>(() => FontSource.FromFile(scope, "missing.ttf"));
        Assert.Throws<ArgumentNullException>(() => FontSource.FromFile(null!, "in.ttf"));
        Assert.Throws<ArgumentNullException>(() => FontSource.FromFile(scope, null!));
        Assert.Throws<ArgumentException>(() => FontSource.FromFile(scope, " "));
    }

    /// <summary>
    ///     Proves that a source made from a file keeps its identity, so a compilation that uses it refuses an output path that
    ///     is the file.
    /// </summary>
    [Fact]
    public void FontSource_FromFile_KeepsTheIdentityOfTheFile_SoAnOutputCannotReplaceIt()
    {
        // Arrange: a font file read into a host font, and a compiler that holds it
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# A\n");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCjk-Regular.ttf"), Path.Join(scratch.Path, "cjk.ttf"));
        var before = File.ReadAllBytes(Path.Join(scratch.Path, "cjk.ttf"));
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler(new CompileOptions { FallbackFonts = [FontSource.FromFile(scope, "cjk.ttf")] });

        // Act & Assert: the output path is the font file, so nothing is written
        Assert.Throws<ArgumentException>(() => compiler.Compile([MarkdownSource.FromFile(scope, "a.md")], scope, "cjk.ttf"));
        Assert.Equal(before, File.ReadAllBytes(Path.Join(scratch.Path, "cjk.ttf")));
    }

    /// <summary>
    ///     Proves that a null list, and a list with a null entry, are refused by the options, that the list is copied so that
    ///     changing it afterwards has no effect, and that the default is empty.
    /// </summary>
    [Fact]
    public void CompileOptions_FallbackFonts_NullListNullEntryAndCopy_AreChecked()
    {
        // Arrange
        var list = new List<FontSource> { new("a.ttf", new byte[] { 1 }) };

        // Act
        var options = new CompileOptions { FallbackFonts = list };
        list.Add(new FontSource("b.ttf", new byte[] { 2 }));

        // Assert
        Assert.Throws<ArgumentNullException>(() => new CompileOptions { FallbackFonts = null! });
        Assert.Throws<ArgumentException>(() => new CompileOptions { FallbackFonts = [null!] });
        Assert.Empty(new CompileOptions().FallbackFonts);
        Assert.Equal(["a.ttf"], options.FallbackFonts.Select(f => f.Name));
    }
}
