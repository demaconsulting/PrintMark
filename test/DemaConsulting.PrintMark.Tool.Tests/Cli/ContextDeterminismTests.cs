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
///     Unit tests for the <c>--creation-date</c>, <c>--modification-date</c>, and <c>--document-id</c> options of the
///     Context class: the accepted forms, the offset that is kept, and the errors of a bad value.
/// </summary>
[Collection("Sequential")]
public class ContextDeterminismTests
{
    /// <summary>
    ///     Test that without the options the context has no dates and no identifier.
    /// </summary>
    [Fact]
    public void Context_Create_NoDeterminismOptions_HasNoValues()
    {
        // Act
        using var context = Context.Create(["--strict"]);

        // Assert
        Assert.Null(context.CreationDate);
        Assert.Null(context.ModificationDate);
        Assert.Null(context.DocumentId);
    }

    /// <summary>
    ///     Test that the two date options take a date in UTC with Z, a date with an offset (which is kept), or a plain date
    ///     that is midnight UTC, and that surrounding blanks are ignored.
    /// </summary>
    [Theory]
    [InlineData("2026-03-01T12:00:00Z", 2026, 3, 1, 12, 0, 0, 0)]
    [InlineData("2026-03-01T12:00:00+01:00", 2026, 3, 1, 12, 0, 0, 60)]
    [InlineData("2026-03-01T23:59:59-05:30", 2026, 3, 1, 23, 59, 59, -330)]
    [InlineData("2026-03-01", 2026, 3, 1, 0, 0, 0, 0)]
    [InlineData("  2026-12-31T00:00:01Z ", 2026, 12, 31, 0, 0, 1, 0)]
    public void Context_Create_DateOptions_ParseTheFormsAndKeepTheOffset(
        string value, int year, int month, int day, int hour, int minute, int second, int offsetMinutes)
    {
        // Arrange
        var expected = new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.FromMinutes(offsetMinutes));

        // Act
        using var context = Context.Create(["--creation-date", value, "--modification-date", value]);

        // Assert: the same instant with the same offset, not converted to the local time zone
        Assert.Equal(expected, context.CreationDate);
        Assert.Equal(expected.Offset, context.CreationDate!.Value.Offset);
        Assert.Equal(expected, context.ModificationDate);
        Assert.Equal(expected.Offset, context.ModificationDate!.Value.Offset);
    }

    /// <summary>
    ///     Test that a value that is not one of the date forms is refused with the name of the option and the value, for both
    ///     date options: no offset (which would mean the local time zone), a fraction, a number of seconds, a date that does
    ///     not exist, and words.
    /// </summary>
    [Theory]
    [InlineData("--creation-date", "2026-03-01T12:00:00")]
    [InlineData("--creation-date", "2026-03-01T12:00:00.5Z")]
    [InlineData("--creation-date", "1700000000")]
    [InlineData("--creation-date", "2026-02-30")]
    [InlineData("--creation-date", "2026-13-01T00:00:00Z")]
    [InlineData("--creation-date", "2026-03-01 12:00:00Z")]
    [InlineData("--creation-date", "March 1, 2026")]
    [InlineData("--modification-date", "yesterday")]
    [InlineData("--modification-date", "2026-03-01T12:00Z")]
    [InlineData("--modification-date", "")]
    public void Context_Create_BadDate_ThrowsArgumentExceptionNamingTheOptionAndValue(string option, string value)
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([option, value]));

        // Assert
        Assert.StartsWith($"{option} requires a date such as 2026-03-01T12:00:00Z", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith($", not '{value}'", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a date option without its value is refused like any option without a value.
    /// </summary>
    [Theory]
    [InlineData("--creation-date")]
    [InlineData("--modification-date")]
    [InlineData("--document-id")]
    public void Context_Create_DeterminismOptionWithoutValue_ThrowsArgumentException(string option)
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([option]));

        // Assert
        Assert.Contains(option, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --document-id takes exactly 32 hexadecimal digits of either case, ignores surrounding blanks, and keeps
    ///     the digits as written.
    /// </summary>
    [Theory]
    [InlineData("0123456789abcdef0123456789ABCDEF")]
    [InlineData("00000000000000000000000000000000")]
    [InlineData("  FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF  ")]
    public void Context_Create_DocumentId_AcceptsThirtyTwoHexDigits(string value)
    {
        // Act
        using var context = Context.Create(["--document-id", value]);

        // Assert
        Assert.Equal(value.Trim(), context.DocumentId);
    }

    /// <summary>
    ///     Test that a value that is not exactly 32 hexadecimal digits is refused with the name of the option and the value.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    [InlineData("0123456789abcdef0123456789abcde!")]
    [InlineData("{0123456789abcdef0123456789abcde}")]
    [InlineData("01234567-89ab-cdef-0123-456789abcdef")]
    public void Context_Create_BadDocumentId_ThrowsArgumentExceptionNamingTheOptionAndValue(string value)
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--document-id", value]));

        // Assert
        Assert.Equal($"--document-id requires exactly 32 hexadecimal digits, not '{value}'", exception.Message);
    }

    /// <summary>
    ///     Test that a repeated option keeps the last value, as the other single-valued options do.
    /// </summary>
    [Fact]
    public void Context_Create_RepeatedDeterminismOptions_KeepTheLastValue()
    {
        // Act
        using var context = Context.Create(
            ["--creation-date", "2026-01-01", "--creation-date", "2026-02-02", "--document-id", new string('a', 32), "--document-id", new string('B', 32)]);

        // Assert
        Assert.Equal(new DateTimeOffset(2026, 2, 2, 0, 0, 0, TimeSpan.Zero), context.CreationDate);
        Assert.Equal(new string('B', 32), context.DocumentId);
    }
}
