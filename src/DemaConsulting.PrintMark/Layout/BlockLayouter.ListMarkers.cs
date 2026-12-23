using System.Globalization;
using System.Text;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     List markers of the block layouter: the text of the marker of an item of a numbered list, for the numberings and
///     delimiters that a list written the Pandoc way can have.
/// </summary>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The largest number that is written as a roman numeral; a greater one is written with digits.
    /// </summary>
    private const int MaxRomanNumber = 3999;

    /// <summary>
    ///     The values and symbols of a roman numeral from the greatest down.
    /// </summary>
    private static readonly (int Value, string Symbol)[] RomanSymbols =
    [
        (1000, "m"), (900, "cm"), (500, "d"), (400, "cd"), (100, "c"), (90, "xc"),
        (50, "l"), (40, "xl"), (10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i")
    ];

    /// <summary>
    ///     Makes the marker of an item of a numbered list: the number in the numbering of the list, with its delimiter.
    /// </summary>
    /// <remarks>
    ///     A number that the numbering cannot write (below 1 for letters and roman numerals, above 3999 for roman numerals)
    ///     is written with digits, so that a marker is never empty.
    /// </remarks>
    /// <param name="list">The numbered list.</param>
    /// <param name="number">The number of the item.</param>
    /// <returns>The marker, such as <c>3.</c>, <c>(b)</c>, <c>iv)</c>, or <c>XII.</c>.</returns>
    internal static string FormatListMarker(ListBlock list, int number)
    {
        var text = list.Numbering switch
        {
            ListNumbering.LowerAlpha when number >= 1 => AlphaNumber(number, 'a'),
            ListNumbering.UpperAlpha when number >= 1 => AlphaNumber(number, 'A'),
            ListNumbering.LowerRoman when number is >= 1 and <= MaxRomanNumber => RomanNumber(number),
            ListNumbering.UpperRoman when number is >= 1 and <= MaxRomanNumber => RomanNumber(number).ToUpperInvariant(),
            _ => number.ToString(CultureInfo.InvariantCulture)
        };

        return list.Delimiter switch
        {
            ListDelimiter.OneParen => text + ")",
            ListDelimiter.TwoParens => "(" + text + ")",
            _ => text + "."
        };
    }

    /// <summary>
    ///     Writes a number as letters: a to z, then aa, ab, and so on (the way the columns of a spreadsheet are named).
    /// </summary>
    /// <param name="number">The number, from 1.</param>
    /// <param name="first">The letter for 1, <c>a</c> or <c>A</c>.</param>
    /// <returns>The letters.</returns>
    private static string AlphaNumber(int number, char first)
    {
        var letters = new StringBuilder();
        for (var rest = number; rest > 0; rest = (rest - 1) / 26)
        {
            letters.Insert(0, (char)(first + ((rest - 1) % 26)));
        }

        return letters.ToString();
    }

    /// <summary>
    ///     Writes a number as a lower-case roman numeral.
    /// </summary>
    /// <param name="number">The number, from 1 to 3999.</param>
    /// <returns>The numeral.</returns>
    private static string RomanNumber(int number)
    {
        var numeral = new StringBuilder();
        var rest = number;
        foreach (var (value, symbol) in RomanSymbols)
        {
            while (rest >= value)
            {
                numeral.Append(symbol);
                rest -= value;
            }
        }

        return numeral.ToString();
    }
}
