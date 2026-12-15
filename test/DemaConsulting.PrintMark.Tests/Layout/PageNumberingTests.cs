using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="PageNumbering"/>: the written form of a page number in each style of a page run.
/// </summary>
public class PageNumberingTests
{
    /// <summary>
    ///     Proves the number formats of a page run, including the repeated letters of the PDF alpha style.
    /// </summary>
    [Theory]
    [InlineData("Arabic", 12, "12")]
    [InlineData("LowerRoman", 4, "iv")]
    [InlineData("LowerRoman", 1994, "m" + "cm" + "xc" + "iv")]
    [InlineData("UpperRoman", 9, "IX")]
    [InlineData("LowerAlpha", 1, "a")]
    [InlineData("LowerAlpha", 26, "z")]
    [InlineData("LowerAlpha", 27, "aa")]
    [InlineData("LowerAlpha", 28, "bb")]
    [InlineData("LowerAlpha", 52, "zz")]
    [InlineData("LowerAlpha", 53, "aaa")]
    [InlineData("LowerAlpha", 54, "bbb")]
    [InlineData("UpperAlpha", 27, "AA")]
    [InlineData("UpperAlpha", 28, "BB")]
    [InlineData("UpperAlpha", 52, "ZZ")]
    [InlineData("UpperAlpha", 53, "AAA")]
    [InlineData("UpperAlpha", 54, "BBB")]
    public void PageNumbering_Format_UsesTheStyle(string style, int number, string expected)
    {
        // Act
        var text = PageNumbering.Format(Enum.Parse<PageNumberStyle>(style), number);

        // Assert
        Assert.Equal(expected, text);
    }

    /// <summary>
    ///     Proves that a number that a style cannot write (below one, or too large for Roman numerals) is written in
    ///     decimal digits instead of failing.
    /// </summary>
    [Fact]
    public void PageNumbering_Format_NumberOutsideTheStyleRange_UsesDecimalDigits()
    {
        // Act
        var written = new[]
        {
            PageNumbering.Format(PageNumberStyle.LowerRoman, 0),
            PageNumbering.Format(PageNumberStyle.UpperAlpha, -3),
            PageNumbering.Format(PageNumberStyle.UpperRoman, 4000)
        };

        // Assert
        Assert.Equal(["0", "-3", "4000"], written);
    }
}
