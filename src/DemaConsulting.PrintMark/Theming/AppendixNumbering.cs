using System.Globalization;
using System.Text;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     How the number of an appendix is written: the style of its first level and the text before it.
/// </summary>
internal enum AppendixNumberStyle
{
    /// <summary>Capital letters: A, B, ..., Z, AA, AB.</summary>
    UpperAlpha,

    /// <summary>Small letters: a, b, ..., z, aa, ab.</summary>
    LowerAlpha,

    /// <summary>Ordinary numbers: 1, 2, 3 (a separate series from the numbers of the body).</summary>
    Decimal
}

/// <summary>
///     How appendices are numbered when heading numbering is on: <c>heading-numbers.appendix</c> of a theme.
/// </summary>
/// <remarks>
///     The level-1 heading of an appendix shows <see cref="Prefix"/> before its letter ("Appendix A"); the deeper levels show
///     the number the format of the heading numbers gives with the letter in place of the first counter ("A.1", "A.1.1").
/// </remarks>
/// <param name="Prefix">The text before the letter on a level-1 appendix heading, such as <c>Appendix </c>; may be empty.</param>
/// <param name="Style">The style of the first level of the number.</param>
internal sealed record AppendixNumbering(string Prefix, AppendixNumberStyle Style)
{
    /// <summary>
    ///     Gets the defaults: the prefix <c>Appendix </c> and capital letters.
    /// </summary>
    public static AppendixNumbering Default { get; } = new("Appendix ", AppendixNumberStyle.UpperAlpha);

    /// <summary>
    ///     Writes the first-level number of an appendix.
    /// </summary>
    /// <param name="count">The count of the appendix, 1 for the first; a count below 1 is written as 1.</param>
    /// <returns>The text such as <c>A</c>, <c>AA</c> (after <c>Z</c>), <c>a</c>, or <c>1</c>.</returns>
    public string Letter(int count)
    {
        var n = Math.Max(count, 1);
        if (Style == AppendixNumberStyle.Decimal)
        {
            return n.ToString(CultureInfo.InvariantCulture);
        }

        // Spreadsheet columns: Z is followed by AA, not by BA
        var first = Style == AppendixNumberStyle.UpperAlpha ? 'A' : 'a';
        var builder = new StringBuilder();
        while (n > 0)
        {
            n--;
            builder.Insert(0, (char)(first + (n % 26)));
            n /= 26;
        }

        return builder.ToString();
    }
}
