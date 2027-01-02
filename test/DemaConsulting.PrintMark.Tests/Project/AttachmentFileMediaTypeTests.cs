using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the media type rule of the Compiler unit (<see cref="AttachmentFile.IsValidMediaType"/> and
///     <see cref="AttachmentFile.NormalizeMediaType"/>): the restricted names of RFC 6838 without parameters, which is
///     what the <c>/Subtype</c> of an embedded file of PDF/A-3 must be.
/// </summary>
public class AttachmentFileMediaTypeTests
{
    /// <summary>
    ///     Proves that the usual media types are valid.
    /// </summary>
    [Theory]
    [InlineData("application/json")]
    [InlineData("application/vnd.api+json")]
    [InlineData("image/svg+xml")]
    [InlineData("text/plain")]
    [InlineData("APPLICATION/JSON")]
    [InlineData("application/x-my_type.v2")]
    [InlineData("a/b")]
    public void AttachmentFile_IsValidMediaType_UsualTypes_AreValid(string mediaType)
    {
        // Act
        var valid = AttachmentFile.IsValidMediaType(mediaType, out var problem);

        // Assert
        Assert.True(valid);
        Assert.Equal(string.Empty, problem);
    }

    /// <summary>
    ///     Proves that text that is not <c>type/subtype</c> is invalid, with a problem that names the rule.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("json")]
    [InlineData("a/b/c")]
    [InlineData("/x")]
    [InlineData("x/")]
    [InlineData("text/plain; charset=utf-8")]
    [InlineData("text /plain")]
    [InlineData("text/pl ain")]
    [InlineData(" text/plain")]
    [InlineData("text/plain ")]
    [InlineData("text/\u00E9")]
    [InlineData("text/pl\u0001ain")]
    [InlineData("-text/plain")]
    [InlineData("text/.plain")]
    [InlineData("te(xt/plain")]
    public void AttachmentFile_IsValidMediaType_BadText_IsInvalidWithAProblem(string mediaType)
    {
        // Act
        var valid = AttachmentFile.IsValidMediaType(mediaType, out var problem);

        // Assert
        Assert.False(valid);
        Assert.NotEqual(string.Empty, problem);
    }

    /// <summary>
    ///     Proves the limit of 127 characters for each part.
    /// </summary>
    [Fact]
    public void AttachmentFile_IsValidMediaType_PartLength_127IsValidAndLongerIsNot()
    {
        // Arrange
        var ok = new string('a', 127);
        var tooLong = new string('a', 128);

        // Act & Assert
        Assert.True(AttachmentFile.IsValidMediaType($"{ok}/{ok}", out _));
        Assert.False(AttachmentFile.IsValidMediaType($"{tooLong}/b", out _));
        Assert.False(AttachmentFile.IsValidMediaType($"a/{tooLong}", out _));
    }

    /// <summary>
    ///     Proves that a null media type is a mistake of the program, as only a null property means "derive it".
    /// </summary>
    [Fact]
    public void AttachmentFile_IsValidMediaType_Null_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => AttachmentFile.IsValidMediaType(null!, out _));
        Assert.Throws<ArgumentNullException>(() => AttachmentFile.NormalizeMediaType(null!));
    }

    /// <summary>
    ///     Proves that the media type is written in lower case, so the bytes do not depend on how the host spelled it.
    /// </summary>
    [Fact]
    public void AttachmentFile_NormalizeMediaType_WritesLowerCase()
    {
        // Act & Assert
        Assert.Equal("application/vnd.api+json", AttachmentFile.NormalizeMediaType("Application/VND.API+JSON"));
    }
}
