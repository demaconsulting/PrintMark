using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Writes page numbers in the styles of a page run: the same forms that the PDF page labels use, so that what a
///     viewer shows in its page list and what the page furniture prints agree.
/// </summary>
internal static class PageNumbering
{
    /// <summary>
    ///     The highest number that is written as a Roman numeral; above it the decimal digits are used.
    /// </summary>
    internal const int MaximumRoman = 3999;

    /// <summary>
    ///     The Roman digits from the largest to the smallest, including the subtractive forms (900 is <c>cm</c>).
    /// </summary>
    private static readonly (int Value, string Text)[] RomanDigits =
    [
        (1000, "m"), (900, "cm"), (500, "d"), (400, "cd"), (100, "c"), (90, "xc"),
        (50, "l"), (40, "xl"), (10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i")
    ];

    /// <summary>
    ///     Writes a number in a style.
    /// </summary>
    /// <remarks>
    ///     A number below one, and a number above 3999 in a Roman style (which has no form for it), is written in
    ///     decimal digits instead of failing, so that a long run never makes the layout fail.
    /// </remarks>
    /// <param name="style">The style.</param>
    /// <param name="number">The number, at least 1; a smaller number is written in decimal digits.</param>
    /// <returns>The number as text, without a prefix.</returns>
    public static string Format(PageNumberStyle style, int number)
    {
        if (number < 1)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        switch (style)
        {
            case PageNumberStyle.LowerRoman:
                return Roman(number);
            case PageNumberStyle.UpperRoman:
                return Roman(number).ToUpperInvariant();
            case PageNumberStyle.LowerAlpha:
                return Letters(number);
            case PageNumberStyle.UpperAlpha:
                return Letters(number).ToUpperInvariant();
            default:
                return number.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    ///     Writes a number as a lower-case Roman numeral.
    /// </summary>
    /// <param name="number">The number, at least 1.</param>
    /// <returns>The numeral, or the decimal digits when the number is above 3999.</returns>
    private static string Roman(int number)
    {
        if (number > MaximumRoman)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        var builder = new StringBuilder();
        foreach (var (value, text) in RomanDigits)
        {
            while (number >= value)
            {
                builder.Append(text);
                number -= value;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Writes a number in the lower-case alpha style of the PDF page labels: a to z, then aa to zz, then aaa to zzz
    ///     (the letter repeats; it does not count in base 26).
    /// </summary>
    /// <param name="number">The number, at least 1.</param>
    /// <returns>The letters.</returns>
    private static string Letters(int number)
    {
        // a to z, then aa to zz, then aaa: the letter repeats, it does not count in base 26
        var letter = (char)('a' + ((number - 1) % 26));
        return new string(letter, ((number - 1) / 26) + 1);
    }
}
